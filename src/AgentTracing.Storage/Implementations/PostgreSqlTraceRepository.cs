using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;
using AgentTracing.Storage.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace AgentTracing.Storage.Implementations;

/// <summary>
/// PostgreSQL implementation of the trace repository
/// </summary>
public class PostgreSqlTraceRepository : ITraceRepository, ITraceStore
{
    private readonly IDbContextFactory<TracingDbContext> _contextFactory;
    private readonly ILogger<PostgreSqlTraceRepository> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    public PostgreSqlTraceRepository(
        IDbContextFactory<TracingDbContext> contextFactory,
        ILogger<PostgreSqlTraceRepository> logger)
    {
        _contextFactory = contextFactory;
        _logger = logger;
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    public async Task SaveActivityAsync(AgentActivity activity, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        
        var entity = MapToEntity(activity);
        context.Activities.Add(entity);
        
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveActivitiesBatchAsync(IEnumerable<AgentActivity> activities, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var entities = activities.Select(MapToEntity).ToList();
        
        context.Activities.AddRange(entities);
        await context.SaveChangesAsync(cancellationToken);

        _logger.LogDebug("Saved batch of {Count} activities", entities.Count);
    }

    public async Task SaveTraceAsync(AgentTrace trace, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var entity = new TraceEntity
        {
            TraceId = trace.TraceId,
            SessionId = trace.SessionId,
            RootSpanId = trace.RootSpanId,
            Feature = trace.Feature,
            Status = trace.Status,
            StartTime = trace.StartTime,
            EndTime = trace.EndTime,
            TotalDurationMs = trace.TotalDurationMs,
            UserId = trace.UserContext?.UserId,
            TenantId = trace.UserContext?.TenantId,
            UserInput = trace.UserInput,
            FinalResponse = trace.FinalResponse,
            TotalActivities = trace.Summary?.TotalActivities ?? 0,
            SuccessfulActivities = trace.Summary?.SuccessfulActivities ?? 0,
            FailedActivities = trace.Summary?.FailedActivities ?? 0,
            TotalTokensUsed = trace.Summary?.TotalTokensUsed ?? 0,
            EstimatedCostUsd = trace.Summary?.EstimatedCostUsd ?? 0,
            SummaryJson = trace.Summary != null 
                ? JsonSerializer.Serialize(trace.Summary, _jsonOptions) 
                : null,
            ErrorJson = trace.Error != null 
                ? JsonSerializer.Serialize(trace.Error, _jsonOptions) 
                : null,
            MetadataJson = trace.Metadata.Any() 
                ? JsonSerializer.Serialize(trace.Metadata, _jsonOptions) 
                : null,
            CreatedAt = DateTimeOffset.UtcNow,
            Tags = trace.Tags.Select(t => new TraceTagEntity
            {
                TraceId = trace.TraceId,
                Key = t.Key,
                Value = t.Value
            }).ToList()
        };

        // Use upsert for traces
        var existingTrace = await context.Traces.FindAsync(new object[] { trace.TraceId }, cancellationToken);
        if (existingTrace != null)
        {
            context.Entry(existingTrace).CurrentValues.SetValues(entity);
            
            // Update tags
            context.TraceTags.RemoveRange(
                context.TraceTags.Where(t => t.TraceId == trace.TraceId));
            context.TraceTags.AddRange(entity.Tags);
        }
        else
        {
            context.Traces.Add(entity);
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<AgentTrace?> GetTraceAsync(string traceId, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await context.Traces
            .Include(t => t.Tags)
            .FirstOrDefaultAsync(t => t.TraceId == traceId, cancellationToken);

        if (entity == null) return null;

        return MapToModel(entity);
    }

    public async Task<IReadOnlyList<AgentActivity>> GetActivitiesByTraceAsync(string traceId, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var entities = await context.Activities
            .Include(a => a.Tags)
            .Include(a => a.Metrics)
            .Where(a => a.TraceId == traceId)
            .OrderBy(a => a.StartTime)
            .ToListAsync(cancellationToken);

        return entities.Select(MapToModel).ToList();
    }

    public async Task<IReadOnlyList<AgentActivity>> GetActivitiesBySessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var entities = await context.Activities
            .Include(a => a.Tags)
            .Include(a => a.Metrics)
            .Where(a => a.SessionId == sessionId)
            .OrderBy(a => a.StartTime)
            .ToListAsync(cancellationToken);

        return entities.Select(MapToModel).ToList();
    }

    public async Task<IReadOnlyList<AgentTrace>> GetTracesByUserAsync(string userId, int limit = 100, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var entities = await context.Traces
            .Include(t => t.Tags)
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.StartTime)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return entities.Select(MapToModel).ToList();
    }

    public async Task<TraceSearchResult> SearchTracesAsync(TraceSearchQuery query, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var dbQuery = context.Traces
            .Include(t => t.Tags)
            .AsQueryable();

        // Apply filters
        if (!string.IsNullOrEmpty(query.SessionId))
            dbQuery = dbQuery.Where(t => t.SessionId == query.SessionId);

        if (!string.IsNullOrEmpty(query.UserId))
            dbQuery = dbQuery.Where(t => t.UserId == query.UserId);

        if (!string.IsNullOrEmpty(query.TenantId))
            dbQuery = dbQuery.Where(t => t.TenantId == query.TenantId);

        if (query.Feature.HasValue)
            dbQuery = dbQuery.Where(t => t.Feature == query.Feature.Value);

        if (query.Status.HasValue)
            dbQuery = dbQuery.Where(t => t.Status == query.Status.Value);

        if (query.FromTime.HasValue)
            dbQuery = dbQuery.Where(t => t.StartTime >= query.FromTime.Value);

        if (query.ToTime.HasValue)
            dbQuery = dbQuery.Where(t => t.StartTime <= query.ToTime.Value);

        if (query.MinDurationMs.HasValue)
            dbQuery = dbQuery.Where(t => t.TotalDurationMs >= query.MinDurationMs.Value);

        if (query.MaxDurationMs.HasValue)
            dbQuery = dbQuery.Where(t => t.TotalDurationMs <= query.MaxDurationMs.Value);

        if (!string.IsNullOrEmpty(query.SearchText))
        {
            dbQuery = dbQuery.Where(t => 
                (t.UserInput != null && t.UserInput.Contains(query.SearchText)) ||
                (t.FinalResponse != null && t.FinalResponse.Contains(query.SearchText)));
        }

        // Apply tag filters
        if (query.Tags?.Any() == true)
        {
            foreach (var tag in query.Tags)
            {
                dbQuery = dbQuery.Where(t => 
                    t.Tags.Any(tt => tt.Key == tag.Key && tt.Value == tag.Value));
            }
        }

        // Get total count
        var totalCount = await dbQuery.LongCountAsync(cancellationToken);

        // Apply sorting
        dbQuery = query.SortDescending
            ? dbQuery.OrderByDescending(t => EF.Property<object>(t, query.SortBy))
            : dbQuery.OrderBy(t => EF.Property<object>(t, query.SortBy));

        // Apply pagination
        var skip = (query.Page - 1) * query.PageSize;
        var entities = await dbQuery
            .Skip(skip)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new TraceSearchResult
        {
            Traces = entities.Select(MapToModel).ToList(),
            TotalCount = totalCount,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    public async Task<TraceStatistics> GetStatisticsAsync(TraceStatisticsQuery query, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var dbQuery = context.Traces.AsQueryable();

        // Apply filters
        dbQuery = dbQuery.Where(t => t.StartTime >= query.FromTime && t.StartTime <= query.ToTime);

        if (query.Feature.HasValue)
            dbQuery = dbQuery.Where(t => t.Feature == query.Feature.Value);

        if (!string.IsNullOrEmpty(query.TenantId))
            dbQuery = dbQuery.Where(t => t.TenantId == query.TenantId);

        var traces = await dbQuery.ToListAsync(cancellationToken);

        var stats = new TraceStatistics
        {
            TotalTraces = traces.Count,
            SuccessfulTraces = traces.Count(t => t.Status == ActivityStatus.Success),
            FailedTraces = traces.Count(t => t.Status == ActivityStatus.Error),
            TotalTokensUsed = traces.Sum(t => t.TotalTokensUsed),
            TotalEstimatedCost = traces.Sum(t => t.EstimatedCostUsd)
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

            // Feature breakdown
            stats.FeatureBreakdown = traces
                .GroupBy(t => t.Feature)
                .ToDictionary(g => g.Key, g => (long)g.Count());
        }

        // Get activity type breakdown from activities table
        var activityStats = await context.Activities
            .Where(a => a.StartTime >= query.FromTime && a.StartTime <= query.ToTime)
            .GroupBy(a => a.EventType)
            .Select(g => new { EventType = g.Key, Count = g.LongCount() })
            .ToListAsync(cancellationToken);

        stats.ActivityTypeBreakdown = activityStats.ToDictionary(x => x.EventType, x => x.Count);

        // Get time series data
        stats.TimeSeries = await GetTimeSeriesDataAsync(context, query, cancellationToken);

        // Get top errors
        stats.TopErrors = await GetTopErrorsAsync(context, query, cancellationToken);

        return stats;
    }

    public async Task<int> DeleteOldTracesAsync(DateTimeOffset olderThan, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        // Delete old traces (cascade will handle related records)
        var count = await context.Traces
            .Where(t => t.StartTime < olderThan)
            .ExecuteDeleteAsync(cancellationToken);

        // Also delete orphaned activities
        await context.Activities
            .Where(a => a.StartTime < olderThan)
            .ExecuteDeleteAsync(cancellationToken);

        _logger.LogInformation("Deleted {Count} traces older than {Date}", count, olderThan);

        return count;
    }

    private async Task<List<TimeSeriesDataPoint>> GetTimeSeriesDataAsync(
        TracingDbContext context,
        TraceStatisticsQuery query,
        CancellationToken cancellationToken)
    {
        // This is a simplified version - in production you'd use proper time bucketing
        var traces = await context.Traces
            .Where(t => t.StartTime >= query.FromTime && t.StartTime <= query.ToTime)
            .ToListAsync(cancellationToken);

        var grouped = query.Granularity switch
        {
            TimeGranularity.Minute => traces.GroupBy(t => new DateTime(
                t.StartTime.Year, t.StartTime.Month, t.StartTime.Day,
                t.StartTime.Hour, t.StartTime.Minute, 0)),
            TimeGranularity.Hour => traces.GroupBy(t => new DateTime(
                t.StartTime.Year, t.StartTime.Month, t.StartTime.Day,
                t.StartTime.Hour, 0, 0)),
            TimeGranularity.Day => traces.GroupBy(t => new DateTime(
                t.StartTime.Year, t.StartTime.Month, t.StartTime.Day)),
            TimeGranularity.Week => traces.GroupBy(t => 
                t.StartTime.DateTime.Date.AddDays(-(int)t.StartTime.DayOfWeek)),
            TimeGranularity.Month => traces.GroupBy(t => new DateTime(
                t.StartTime.Year, t.StartTime.Month, 1)),
            _ => traces.GroupBy(t => new DateTime(
                t.StartTime.Year, t.StartTime.Month, t.StartTime.Day,
                t.StartTime.Hour, 0, 0))
        };

        return grouped
            .Select(g => new TimeSeriesDataPoint
            {
                Timestamp = new DateTimeOffset(g.Key, TimeSpan.Zero),
                Count = g.Count(),
                AverageDurationMs = g.Where(t => t.TotalDurationMs.HasValue)
                    .Select(t => t.TotalDurationMs!.Value)
                    .DefaultIfEmpty(0)
                    .Average(),
                ErrorCount = g.Count(t => t.Status == ActivityStatus.Error)
            })
            .OrderBy(p => p.Timestamp)
            .ToList();
    }

    private async Task<List<ErrorBreakdown>> GetTopErrorsAsync(
        TracingDbContext context,
        TraceStatisticsQuery query,
        CancellationToken cancellationToken)
    {
        var errors = await context.Traces
            .Where(t => t.StartTime >= query.FromTime && 
                       t.StartTime <= query.ToTime &&
                       t.Status == ActivityStatus.Error &&
                       t.ErrorJson != null)
            .Select(t => new { t.ErrorJson, t.StartTime })
            .ToListAsync(cancellationToken);

        return errors
            .Select(e =>
            {
                try
                {
                    var error = JsonSerializer.Deserialize<ErrorInfo>(e.ErrorJson!, _jsonOptions);
                    return new { Error = error, e.StartTime };
                }
                catch
                {
                    return null;
                }
            })
            .Where(x => x != null)
            .GroupBy(x => x!.Error?.Code ?? x!.Error?.Message ?? "Unknown")
            .Select(g => new ErrorBreakdown
            {
                ErrorCode = g.First()?.Error?.Code,
                ErrorMessage = g.First()?.Error?.Message ?? "Unknown",
                Count = g.Count(),
                LastOccurrence = g.Max(x => x!.StartTime)
            })
            .OrderByDescending(e => e.Count)
            .Take(10)
            .ToList();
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

    private ActivityEntity MapToEntity(AgentActivity activity)
    {
        return new ActivityEntity
        {
            Id = activity.Id,
            TraceId = activity.TraceId,
            SpanId = activity.SpanId,
            ParentSpanId = activity.ParentSpanId,
            SessionId = activity.SessionId,
            Name = activity.Name,
            Feature = activity.Feature,
            EventType = activity.EventType,
            Status = activity.Status,
            Level = activity.Level,
            StartTime = activity.StartTime,
            EndTime = activity.EndTime,
            DurationMs = activity.DurationMs,
            UserId = activity.UserContext?.UserId,
            TenantId = activity.UserContext?.TenantId,
            ArgumentsJson = activity.Arguments != null 
                ? JsonSerializer.Serialize(activity.Arguments, _jsonOptions) 
                : null,
            ResponseJson = activity.Response != null 
                ? JsonSerializer.Serialize(activity.Response, _jsonOptions) 
                : null,
            MetadataJson = activity.Metadata.Any() 
                ? JsonSerializer.Serialize(activity.Metadata, _jsonOptions) 
                : null,
            ErrorJson = activity.Error != null 
                ? JsonSerializer.Serialize(activity.Error, _jsonOptions) 
                : null,
            CreatedAt = DateTimeOffset.UtcNow,
            Tags = activity.Tags.Select(t => new ActivityTagEntity
            {
                ActivityId = activity.Id,
                Key = t.Key,
                Value = t.Value
            }).ToList(),
            Metrics = activity.Metrics.Select(m => new ActivityMetricEntity
            {
                ActivityId = activity.Id,
                Key = m.Key,
                Value = m.Value
            }).ToList()
        };
    }

    private AgentActivity MapToModel(ActivityEntity entity)
    {
        var activity = new AgentActivity
        {
            Id = entity.Id,
            TraceId = entity.TraceId,
            SpanId = entity.SpanId,
            ParentSpanId = entity.ParentSpanId,
            SessionId = entity.SessionId,
            Name = entity.Name,
            Feature = entity.Feature,
            EventType = entity.EventType,
            Status = entity.Status,
            Level = entity.Level,
            StartTime = entity.StartTime,
            EndTime = entity.EndTime
        };

        if (entity.UserId != null)
        {
            activity.UserContext = new UserContext
            {
                UserId = entity.UserId,
                TenantId = entity.TenantId
            };
        }

        if (entity.ArgumentsJson != null)
            activity.Arguments = JsonSerializer.Deserialize<object>(entity.ArgumentsJson, _jsonOptions);

        if (entity.ResponseJson != null)
            activity.Response = JsonSerializer.Deserialize<object>(entity.ResponseJson, _jsonOptions);

        if (entity.MetadataJson != null)
            activity.Metadata = JsonSerializer.Deserialize<Dictionary<string, object>>(entity.MetadataJson, _jsonOptions) 
                ?? new Dictionary<string, object>();

        if (entity.ErrorJson != null)
            activity.Error = JsonSerializer.Deserialize<ErrorInfo>(entity.ErrorJson, _jsonOptions);

        foreach (var tag in entity.Tags)
            activity.Tags[tag.Key] = tag.Value;

        foreach (var metric in entity.Metrics)
            activity.Metrics[metric.Key] = metric.Value;

        return activity;
    }

    private AgentTrace MapToModel(TraceEntity entity)
    {
        var trace = new AgentTrace
        {
            TraceId = entity.TraceId,
            SessionId = entity.SessionId,
            RootSpanId = entity.RootSpanId,
            Feature = entity.Feature,
            Status = entity.Status,
            StartTime = entity.StartTime,
            EndTime = entity.EndTime,
            UserInput = entity.UserInput,
            FinalResponse = entity.FinalResponse
        };

        if (entity.UserId != null)
        {
            trace.UserContext = new UserContext
            {
                UserId = entity.UserId,
                TenantId = entity.TenantId
            };
        }

        if (entity.SummaryJson != null)
            trace.Summary = JsonSerializer.Deserialize<TraceSummary>(entity.SummaryJson, _jsonOptions);

        if (entity.ErrorJson != null)
            trace.Error = JsonSerializer.Deserialize<ErrorInfo>(entity.ErrorJson, _jsonOptions);

        if (entity.MetadataJson != null)
            trace.Metadata = JsonSerializer.Deserialize<Dictionary<string, object>>(entity.MetadataJson, _jsonOptions)
                ?? new Dictionary<string, object>();

        foreach (var tag in entity.Tags)
            trace.Tags[tag.Key] = tag.Value;

        return trace;
    }
}
