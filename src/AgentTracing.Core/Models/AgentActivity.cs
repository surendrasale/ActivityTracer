using System.Text.Json;
using System.Text.Json.Serialization;

namespace AgentTracing.Core.Models;

/// <summary>
/// Represents a single activity/span in the agent tracing system.
/// This is the primary model for logging agent operations.
/// </summary>
public class AgentActivity
{
    /// <summary>
    /// Unique identifier for this activity
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Session identifier - groups related activities within a user session
    /// </summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>
    /// Distributed trace identifier - correlates activities across services
    /// </summary>
    public string TraceId { get; set; } = string.Empty;

    /// <summary>
    /// Span identifier - unique identifier for this operation within the trace
    /// </summary>
    public string SpanId { get; set; } = string.Empty;

    /// <summary>
    /// Parent span identifier - links this activity to its parent operation
    /// </summary>
    public string? ParentSpanId { get; set; }

    /// <summary>
    /// The type of feature being used (Agent/Copilot)
    /// </summary>
    public FeatureType Feature { get; set; }

    /// <summary>
    /// The type of activity being performed
    /// </summary>
    public ActivityType EventType { get; set; }

    /// <summary>
    /// Human-readable name for the activity
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Current status of the activity
    /// </summary>
    public ActivityStatus Status { get; set; } = ActivityStatus.Pending;

    /// <summary>
    /// Log level for this activity
    /// </summary>
    public ActivityLevel Level { get; set; } = ActivityLevel.Info;

    /// <summary>
    /// When the activity started
    /// </summary>
    public DateTimeOffset StartTime { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// When the activity ended (null if still in progress)
    /// </summary>
    public DateTimeOffset? EndTime { get; set; }

    /// <summary>
    /// Duration in milliseconds
    /// </summary>
    public long? DurationMs => EndTime.HasValue 
        ? (long)(EndTime.Value - StartTime).TotalMilliseconds 
        : null;

    /// <summary>
    /// User context information
    /// </summary>
    public UserContext? UserContext { get; set; }

    /// <summary>
    /// Input arguments/parameters for the activity
    /// </summary>
    [JsonConverter(typeof(JsonElementConverter))]
    public object? Arguments { get; set; }

    /// <summary>
    /// Output/response from the activity
    /// </summary>
    [JsonConverter(typeof(JsonElementConverter))]
    public object? Response { get; set; }

    /// <summary>
    /// Error information if the activity failed
    /// </summary>
    public ErrorInfo? Error { get; set; }

    /// <summary>
    /// Custom tags/attributes for this activity
    /// </summary>
    public Dictionary<string, string> Tags { get; set; } = new();

    /// <summary>
    /// Custom metrics for this activity
    /// </summary>
    public Dictionary<string, double> Metrics { get; set; } = new();

    /// <summary>
    /// Additional metadata
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();

    /// <summary>
    /// Marks the activity as completed successfully
    /// </summary>
    public void Complete(object? response = null)
    {
        EndTime = DateTimeOffset.UtcNow;
        Status = ActivityStatus.Success;
        if (response != null)
        {
            Response = response;
        }
    }

    /// <summary>
    /// Marks the activity as failed
    /// </summary>
    public void Fail(Exception exception)
    {
        EndTime = DateTimeOffset.UtcNow;
        Status = ActivityStatus.Error;
        Level = ActivityLevel.Error;
        Error = ErrorInfo.FromException(exception);
    }

    /// <summary>
    /// Marks the activity as failed with error info
    /// </summary>
    public void Fail(string errorMessage, string? errorCode = null)
    {
        EndTime = DateTimeOffset.UtcNow;
        Status = ActivityStatus.Error;
        Level = ActivityLevel.Error;
        Error = new ErrorInfo
        {
            Message = errorMessage,
            Code = errorCode
        };
    }

    /// <summary>
    /// Adds a tag to the activity
    /// </summary>
    public AgentActivity WithTag(string key, string value)
    {
        Tags[key] = value;
        return this;
    }

    /// <summary>
    /// Adds a metric to the activity
    /// </summary>
    public AgentActivity WithMetric(string key, double value)
    {
        Metrics[key] = value;
        return this;
    }

    /// <summary>
    /// Adds metadata to the activity
    /// </summary>
    public AgentActivity WithMetadata(string key, object value)
    {
        Metadata[key] = value;
        return this;
    }
}

/// <summary>
/// JSON converter for handling object serialization
/// </summary>
public class JsonElementConverter : JsonConverter<object>
{
    public override object? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return JsonDocument.ParseValue(ref reader).RootElement.Clone();
    }

    public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
    {
        JsonSerializer.Serialize(writer, value, value.GetType(), options);
    }
}
