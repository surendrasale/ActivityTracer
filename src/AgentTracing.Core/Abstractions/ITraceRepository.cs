using AgentTracing.Core.Models;

namespace AgentTracing.Core.Abstractions;

/// <summary>
/// Repository interface for storing and retrieving traces
/// </summary>
public interface ITraceRepository
{
    /// <summary>
    /// Saves an activity
    /// </summary>
    Task SaveActivityAsync(AgentActivity activity, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves multiple activities in batch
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
    /// Gets all activities for a trace
    /// </summary>
    Task<IReadOnlyList<AgentActivity>> GetActivitiesByTraceAsync(string traceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets activities by session ID
    /// </summary>
    Task<IReadOnlyList<AgentActivity>> GetActivitiesBySessionAsync(string sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets traces by user ID
    /// </summary>
    Task<IReadOnlyList<AgentTrace>> GetTracesByUserAsync(string userId, int limit = 100, CancellationToken cancellationToken = default);

    /// <summary>
    /// Searches traces with filters
    /// </summary>
    Task<TraceSearchResult> SearchTracesAsync(TraceSearchQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets aggregated statistics
    /// </summary>
    Task<TraceStatistics> GetStatisticsAsync(TraceStatisticsQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes traces older than the specified date
    /// </summary>
    Task<int> DeleteOldTracesAsync(DateTimeOffset olderThan, CancellationToken cancellationToken = default);
}

/// <summary>
/// Query for searching traces
/// </summary>
public class TraceSearchQuery
{
    /// <summary>
    /// Session ID filter
    /// </summary>
    public string? SessionId { get; set; }

    /// <summary>
    /// User ID filter
    /// </summary>
    public string? UserId { get; set; }

    /// <summary>
    /// Tenant ID filter
    /// </summary>
    public string? TenantId { get; set; }

    /// <summary>
    /// Feature type filter
    /// </summary>
    public FeatureType? Feature { get; set; }

    /// <summary>
    /// Status filter
    /// </summary>
    public ActivityStatus? Status { get; set; }

    /// <summary>
    /// Minimum level filter
    /// </summary>
    public ActivityLevel? MinLevel { get; set; }

    /// <summary>
    /// Start time range
    /// </summary>
    public DateTimeOffset? FromTime { get; set; }

    /// <summary>
    /// End time range
    /// </summary>
    public DateTimeOffset? ToTime { get; set; }

    /// <summary>
    /// Minimum duration in milliseconds
    /// </summary>
    public long? MinDurationMs { get; set; }

    /// <summary>
    /// Maximum duration in milliseconds
    /// </summary>
    public long? MaxDurationMs { get; set; }

    /// <summary>
    /// Search text (searches in input/response)
    /// </summary>
    public string? SearchText { get; set; }

    /// <summary>
    /// Tag filters
    /// </summary>
    public Dictionary<string, string>? Tags { get; set; }

    /// <summary>
    /// Page number (1-based)
    /// </summary>
    public int Page { get; set; } = 1;

    /// <summary>
    /// Page size
    /// </summary>
    public int PageSize { get; set; } = 50;

    /// <summary>
    /// Sort field
    /// </summary>
    public string SortBy { get; set; } = "StartTime";

    /// <summary>
    /// Sort descending
    /// </summary>
    public bool SortDescending { get; set; } = true;
}

/// <summary>
/// Result of a trace search
/// </summary>
public class TraceSearchResult
{
    /// <summary>
    /// Matching traces
    /// </summary>
    public List<AgentTrace> Traces { get; set; } = new();

    /// <summary>
    /// Total count of matching traces
    /// </summary>
    public long TotalCount { get; set; }

    /// <summary>
    /// Current page
    /// </summary>
    public int Page { get; set; }

    /// <summary>
    /// Page size
    /// </summary>
    public int PageSize { get; set; }

    /// <summary>
    /// Total pages
    /// </summary>
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);

    /// <summary>
    /// Has more pages
    /// </summary>
    public bool HasMore => Page < TotalPages;
}

/// <summary>
/// Query for getting trace statistics
/// </summary>
public class TraceStatisticsQuery
{
    /// <summary>
    /// Start time range
    /// </summary>
    public DateTimeOffset FromTime { get; set; }

    /// <summary>
    /// End time range
    /// </summary>
    public DateTimeOffset ToTime { get; set; }

    /// <summary>
    /// Granularity for time-series data
    /// </summary>
    public TimeGranularity Granularity { get; set; } = TimeGranularity.Hour;

    /// <summary>
    /// Feature filter
    /// </summary>
    public FeatureType? Feature { get; set; }

    /// <summary>
    /// Tenant filter
    /// </summary>
    public string? TenantId { get; set; }

    /// <summary>
    /// Group by field
    /// </summary>
    public string? GroupBy { get; set; }
}

/// <summary>
/// Time granularity for statistics
/// </summary>
public enum TimeGranularity
{
    Minute,
    Hour,
    Day,
    Week,
    Month
}

/// <summary>
/// Statistics about traces
/// </summary>
public class TraceStatistics
{
    /// <summary>
    /// Total number of traces
    /// </summary>
    public long TotalTraces { get; set; }

    /// <summary>
    /// Successful traces
    /// </summary>
    public long SuccessfulTraces { get; set; }

    /// <summary>
    /// Failed traces
    /// </summary>
    public long FailedTraces { get; set; }

    /// <summary>
    /// Success rate
    /// </summary>
    public double SuccessRate => TotalTraces > 0 ? (double)SuccessfulTraces / TotalTraces * 100 : 0;

    /// <summary>
    /// Average duration in milliseconds
    /// </summary>
    public double AverageDurationMs { get; set; }

    /// <summary>
    /// P50 duration
    /// </summary>
    public double P50DurationMs { get; set; }

    /// <summary>
    /// P95 duration
    /// </summary>
    public double P95DurationMs { get; set; }

    /// <summary>
    /// P99 duration
    /// </summary>
    public double P99DurationMs { get; set; }

    /// <summary>
    /// Total tokens used
    /// </summary>
    public long TotalTokensUsed { get; set; }

    /// <summary>
    /// Average tokens per trace
    /// </summary>
    public double AverageTokensPerTrace => TotalTraces > 0 ? (double)TotalTokensUsed / TotalTraces : 0;

    /// <summary>
    /// Total estimated cost
    /// </summary>
    public decimal TotalEstimatedCost { get; set; }

    /// <summary>
    /// Breakdown by activity type
    /// </summary>
    public Dictionary<ActivityType, long> ActivityTypeBreakdown { get; set; } = new();

    /// <summary>
    /// Breakdown by feature type
    /// </summary>
    public Dictionary<FeatureType, long> FeatureBreakdown { get; set; } = new();

    /// <summary>
    /// Time series data
    /// </summary>
    public List<TimeSeriesDataPoint> TimeSeries { get; set; } = new();

    /// <summary>
    /// Top errors
    /// </summary>
    public List<ErrorBreakdown> TopErrors { get; set; } = new();
}

/// <summary>
/// Time series data point
/// </summary>
public class TimeSeriesDataPoint
{
    /// <summary>
    /// Timestamp
    /// </summary>
    public DateTimeOffset Timestamp { get; set; }

    /// <summary>
    /// Count of traces
    /// </summary>
    public long Count { get; set; }

    /// <summary>
    /// Average duration
    /// </summary>
    public double AverageDurationMs { get; set; }

    /// <summary>
    /// Error count
    /// </summary>
    public long ErrorCount { get; set; }
}

/// <summary>
/// Error breakdown information
/// </summary>
public class ErrorBreakdown
{
    /// <summary>
    /// Error code
    /// </summary>
    public string? ErrorCode { get; set; }

    /// <summary>
    /// Error message
    /// </summary>
    public string ErrorMessage { get; set; } = string.Empty;

    /// <summary>
    /// Count of occurrences
    /// </summary>
    public long Count { get; set; }

    /// <summary>
    /// Last occurrence
    /// </summary>
    public DateTimeOffset LastOccurrence { get; set; }
}
