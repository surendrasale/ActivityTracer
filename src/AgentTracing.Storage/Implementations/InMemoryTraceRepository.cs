using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;
using AgentTracing.Storage.Abstractions;
using System.Collections.Concurrent;

namespace AgentTracing.Storage.Implementations;

/// <summary>
/// In-memory implementation of trace repository for testing/development
/// </summary>
public class InMemoryTraceRepository : ITraceRepository, ITraceStore
{
    private readonly ConcurrentDictionary<string, AgentTrace> _traces = new();
    private readonly ConcurrentDictionary<string, AgentActivity> _activities = new();
    private readonly ConcurrentDictionary<string, List<string>> _traceActivities = new();
    private readonly ConcurrentDictionary<string, List<string>> _sessionActivities = new();
    private readonly ConcurrentDictionary<string, List<string>> _userTraces = new();

    public Task SaveActivityAsync(AgentActivity activity, CancellationToken cancellationToken = default)
    {
        _activities[activity.Id] = activity;

        // Index by trace
        _traceActivities.AddOrUpdate(
            activity.TraceId,
            _ => new List<string> { activity.Id },
            (_, list) => { lock (list) { list.Add(activity.Id); } return list; });

        // Index by session
        _sessionActivities.AddOrUpdate(
            activity.SessionId,
            _ => new List<string> { activity.Id },
            (_, list) => { lock (list) { list.Add(activity.Id); } return list; });

        return Task.CompletedTask;
    }

    public Task SaveActivitiesBatchAsync(IEnumerable<AgentActivity> activities, CancellationToken cancellationToken = default)
    {
        foreach (var activity in activities)
        {
            SaveActivityAsync(activity, cancellationToken);
        }
        return Task.CompletedTask;
    }

    public Task SaveTraceAsync(AgentTrace trace, CancellationToken cancellationToken = default)
    {
        _traces[trace.TraceId] = trace;

        // Index by user
        if (trace.UserContext?.UserId != null)
        {
            _userTraces.AddOrUpdate(
                trace.UserContext.UserId,
                _ => new List<string> { trace.TraceId },
                (_, list) => { lock (list) { list.Add(trace.TraceId); } return list; });
        }

        return Task.CompletedTask;
    }

    public Task<AgentTrace?> GetTraceAsync(string traceId, CancellationToken cancellationToken = default)
    {
        _traces.TryGetValue(traceId, out var trace);
        return Task.FromResult(trace);
    }

    public Task<IReadOnlyList<AgentActivity>> GetActivitiesByTraceAsync(string traceId, CancellationToken cancellationToken = default)
    {
        if (!_traceActivities.TryGetValue(traceId, out var activityIds))
        {
            return Task.FromResult<IReadOnlyList<AgentActivity>>(Array.Empty<AgentActivity>());
        }

        lock (activityIds)
        {
            var activities = activityIds
                .Where(id => _activities.ContainsKey(id))
                .Select(id => _activities[id])
                .OrderBy(a => a.StartTime)
                .ToList();

            return Task.FromResult<IReadOnlyList<AgentActivity>>(activities);
        }
    }

    public Task<IReadOnlyList<AgentActivity>> GetActivitiesBySessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (!_sessionActivities.TryGetValue(sessionId, out var activityIds))
        {
            return Task.FromResult<IReadOnlyList<AgentActivity>>(Array.Empty<AgentActivity>());
        }

        lock (activityIds)
        {
            var activities = activityIds
                .Where(id => _activities.ContainsKey(id))
                .Select(id => _activities[id])
                .OrderBy(a => a.StartTime)
                .ToList();

            return Task.FromResult<IReadOnlyList<AgentActivity>>(activities);
        }
    }

    public Task<IReadOnlyList<AgentTrace>> GetTracesByUserAsync(string userId, int limit = 100, CancellationToken cancellationToken = default)
    {
        if (!_userTraces.TryGetValue(userId, out var traceIds))
        {
            return Task.FromResult<IReadOnlyList<AgentTrace>>(Array.Empty<AgentTrace>());
        }

        lock (traceIds)
        {
            var traces = traceIds
                .Where(id => _traces.ContainsKey(id))
                .Select(id => _traces[id])
                .OrderByDescending(t => t.StartTime)
                .Take(limit)
                .ToList();

            return Task.FromResult<IReadOnlyList<AgentTrace>>(traces);
        }
    }

    public Task<TraceSearchResult> SearchTracesAsync(TraceSearchQuery query, CancellationToken cancellationToken = default)
    {
        var traces = _traces.Values.AsEnumerable();

        // Apply filters
        if (!string.IsNullOrEmpty(query.SessionId))
            traces = traces.Where(t => t.SessionId == query.SessionId);

        if (!string.IsNullOrEmpty(query.UserId))
            traces = traces.Where(t => t.UserContext?.UserId == query.UserId);

        if (!string.IsNullOrEmpty(query.TenantId))
            traces = traces.Where(t => t.UserContext?.TenantId == query.TenantId);

        if (query.Feature.HasValue)
            traces = traces.Where(t => t.Feature == query.Feature.Value);

        if (query.Status.HasValue)
            traces = traces.Where(t => t.Status == query.Status.Value);

        if (query.FromTime.HasValue)
            traces = traces.Where(t => t.StartTime >= query.FromTime.Value);

        if (query.ToTime.HasValue)
            traces = traces.Where(t => t.StartTime <= query.ToTime.Value);

        if (query.MinDurationMs.HasValue)
            traces = traces.Where(t => t.TotalDurationMs >= query.MinDurationMs.Value);

        if (query.MaxDurationMs.HasValue)
            traces = traces.Where(t => t.TotalDurationMs <= query.MaxDurationMs.Value);

        if (!string.IsNullOrEmpty(query.SearchText))
        {
            traces = traces.Where(t =>
                (t.UserInput?.Contains(query.SearchText, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (t.FinalResponse?.Contains(query.SearchText, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (query.Tags?.Any() == true)
        {
            foreach (var tag in query.Tags)
            {
                traces = traces.Where(t =>
                    t.Tags.TryGetValue(tag.Key, out var value) && value == tag.Value);
            }
        }

        var totalCount = traces.Count();

        // Apply sorting
        traces = query.SortDescending
            ? traces.OrderByDescending(t => t.StartTime)
            : traces.OrderBy(t => t.StartTime);

        // Apply pagination
        var skip = (query.Page - 1) * query.PageSize;
        var results = traces.Skip(skip).Take(query.PageSize).ToList();

        return Task.FromResult(new TraceSearchResult
        {
            Traces = results,
            TotalCount = totalCount,
            Page = query.Page,
            PageSize = query.PageSize
        });
    }

    public Task<TraceStatistics> GetStatisticsAsync(TraceStatisticsQuery query, CancellationToken cancellationToken = default)
    {
        var traces = _traces.Values
            .Where(t => t.StartTime >= query.FromTime && t.StartTime <= query.ToTime)
            .ToList();

        if (query.Feature.HasValue)
            traces = traces.Where(t => t.Feature == query.Feature.Value).ToList();

        if (!string.IsNullOrEmpty(query.TenantId))
            traces = traces.Where(t => t.UserContext?.TenantId == query.TenantId).ToList();

        var stats = new TraceStatistics
        {
            TotalTraces = traces.Count,
            SuccessfulTraces = traces.Count(t => t.Status == ActivityStatus.Success),
            FailedTraces = traces.Count(t => t.Status == ActivityStatus.Error),
            TotalTokensUsed = traces.Sum(t => t.Summary?.TotalTokensUsed ?? 0),
            TotalEstimatedCost = traces.Sum(t => t.Summary?.EstimatedCostUsd ?? 0)
        };

        if (traces.Any())
        {
            var durations = traces
                .Where(t => t.TotalDurationMs.HasValue)
                .Select(t => t.TotalDurationMs!.Value)
                .OrderBy(d => d)
                .ToList();

            if (durations.Any())
            {
                stats.AverageDurationMs = durations.Average();
                stats.P50DurationMs = GetPercentile(durations, 50);
                stats.P95DurationMs = GetPercentile(durations, 95);
                stats.P99DurationMs = GetPercentile(durations, 99);
            }

            stats.FeatureBreakdown = traces
                .GroupBy(t => t.Feature)
                .ToDictionary(g => g.Key, g => (long)g.Count());
        }

        // Activity type breakdown
        var activities = _activities.Values
            .Where(a => a.StartTime >= query.FromTime && a.StartTime <= query.ToTime)
            .ToList();

        stats.ActivityTypeBreakdown = activities
            .GroupBy(a => a.EventType)
            .ToDictionary(g => g.Key, g => (long)g.Count());

        return Task.FromResult(stats);
    }

    public Task<int> DeleteOldTracesAsync(DateTimeOffset olderThan, CancellationToken cancellationToken = default)
    {
        var count = 0;
        var traceIdsToDelete = _traces.Values
            .Where(t => t.StartTime < olderThan)
            .Select(t => t.TraceId)
            .ToList();

        foreach (var traceId in traceIdsToDelete)
        {
            if (_traces.TryRemove(traceId, out _))
            {
                count++;

                // Remove activities
                if (_traceActivities.TryRemove(traceId, out var activityIds))
                {
                    foreach (var activityId in activityIds)
                    {
                        _activities.TryRemove(activityId, out _);
                    }
                }
            }
        }

        return Task.FromResult(count);
    }

    private static double GetPercentile(List<long> sortedData, int percentile)
    {
        if (!sortedData.Any()) return 0;

        var index = (percentile / 100.0) * (sortedData.Count - 1);
        var lower = (int)Math.Floor(index);
        var upper = (int)Math.Ceiling(index);

        if (lower == upper) return sortedData[lower];

        return sortedData[lower] + (index - lower) * (sortedData[upper] - sortedData[lower]);
    }

    /// <summary>
    /// Clears all data (useful for testing)
    /// </summary>
    public void Clear()
    {
        _traces.Clear();
        _activities.Clear();
        _traceActivities.Clear();
        _sessionActivities.Clear();
        _userTraces.Clear();
    }
}
