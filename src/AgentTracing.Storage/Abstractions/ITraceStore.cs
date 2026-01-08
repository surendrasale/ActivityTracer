using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;

namespace AgentTracing.Storage.Abstractions;

/// <summary>
/// Interface for trace storage operations
/// </summary>
public interface ITraceStore
{
    /// <summary>
    /// Saves a single activity
    /// </summary>
    Task SaveActivityAsync(AgentActivity activity, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves a batch of activities
    /// </summary>
    Task SaveActivitiesBatchAsync(IEnumerable<AgentActivity> activities, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves a complete trace
    /// </summary>
    Task SaveTraceAsync(AgentTrace trace, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a trace by ID
    /// </summary>
    Task<AgentTrace?> GetTraceAsync(string traceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets activities by trace ID
    /// </summary>
    Task<IReadOnlyList<AgentActivity>> GetActivitiesByTraceAsync(string traceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Searches traces
    /// </summary>
    Task<TraceSearchResult> SearchTracesAsync(TraceSearchQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets statistics
    /// </summary>
    Task<TraceStatistics> GetStatisticsAsync(TraceStatisticsQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes old traces
    /// </summary>
    Task<int> DeleteOldTracesAsync(DateTimeOffset olderThan, CancellationToken cancellationToken = default);
}

/// <summary>
/// Interface for caching trace data
/// </summary>
public interface ITraceCache
{
    /// <summary>
    /// Gets a cached trace
    /// </summary>
    Task<AgentTrace?> GetTraceAsync(string traceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets a trace in cache
    /// </summary>
    Task SetTraceAsync(AgentTrace trace, TimeSpan? expiry = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a trace from cache
    /// </summary>
    Task RemoveTraceAsync(string traceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets recent activities for a session
    /// </summary>
    Task<IReadOnlyList<AgentActivity>> GetRecentActivitiesAsync(string sessionId, int count = 100, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds an activity to the session cache
    /// </summary>
    Task AddActivityToSessionAsync(string sessionId, AgentActivity activity, CancellationToken cancellationToken = default);
}
