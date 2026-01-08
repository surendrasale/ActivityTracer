using AgentTracing.Core.Models;

namespace AgentTracing.Core.Abstractions;

/// <summary>
/// Main interface for agent tracing operations
/// Provides methods to create, manage, and record agent activities
/// </summary>
public interface IAgentTracer
{
    /// <summary>
    /// Starts a new trace for an agent interaction
    /// </summary>
    IAgentActivityScope StartTrace(
        string sessionId,
        FeatureType feature,
        string? userInput = null,
        UserContext? userContext = null);

    /// <summary>
    /// Starts a new activity/span within the current trace
    /// </summary>
    IAgentActivityScope StartActivity(
        ActivityType eventType,
        string name,
        ActivityLevel level = ActivityLevel.Info);

    /// <summary>
    /// Starts a new child activity under a parent
    /// </summary>
    IAgentActivityScope StartChildActivity(
        string parentSpanId,
        ActivityType eventType,
        string name,
        ActivityLevel level = ActivityLevel.Info);

    /// <summary>
    /// Gets the current trace context
    /// </summary>
    TraceContext? CurrentContext { get; }

    /// <summary>
    /// Gets the current trace ID
    /// </summary>
    string? CurrentTraceId { get; }

    /// <summary>
    /// Gets the current span ID
    /// </summary>
    string? CurrentSpanId { get; }

    /// <summary>
    /// Records an activity without creating a scope
    /// </summary>
    void RecordActivity(AgentActivity activity);

    /// <summary>
    /// Records a memory operation
    /// </summary>
    IAgentActivityScope RecordMemoryOperation(MemoryOperationInfo info);

    /// <summary>
    /// Records an LLM operation
    /// </summary>
    IAgentActivityScope RecordLLMOperation(LLMOperationInfo info);

    /// <summary>
    /// Records an embedding operation
    /// </summary>
    IAgentActivityScope RecordEmbeddingOperation(EmbeddingOperationInfo info);

    /// <summary>
    /// Records a knowledge base operation
    /// </summary>
    IAgentActivityScope RecordKnowledgeBaseOperation(KnowledgeBaseOperationInfo info);

    /// <summary>
    /// Records a tool execution
    /// </summary>
    IAgentActivityScope RecordToolExecution(ToolExecutionInfo info);

    /// <summary>
    /// Records a query operation
    /// </summary>
    IAgentActivityScope RecordQueryOperation(QueryOperationInfo info);

    /// <summary>
    /// Adds a tag to the current activity
    /// </summary>
    void AddTag(string key, string value);

    /// <summary>
    /// Adds a metric to the current activity
    /// </summary>
    void AddMetric(string key, double value);

    /// <summary>
    /// Adds metadata to the current activity
    /// </summary>
    void AddMetadata(string key, object value);

    /// <summary>
    /// Records an error on the current activity
    /// </summary>
    void RecordError(Exception exception);

    /// <summary>
    /// Records an error on the current activity
    /// </summary>
    void RecordError(string errorMessage, string? errorCode = null);
}

/// <summary>
/// Represents a disposable activity scope that automatically completes when disposed
/// </summary>
public interface IAgentActivityScope : IDisposable, IAsyncDisposable
{
    /// <summary>
    /// The underlying activity
    /// </summary>
    AgentActivity Activity { get; }

    /// <summary>
    /// Span ID for this activity
    /// </summary>
    string SpanId { get; }

    /// <summary>
    /// Trace ID for this activity
    /// </summary>
    string TraceId { get; }

    /// <summary>
    /// Sets the response/result for this activity
    /// </summary>
    IAgentActivityScope SetResponse(object response);

    /// <summary>
    /// Sets the arguments for this activity
    /// </summary>
    IAgentActivityScope SetArguments(object arguments);

    /// <summary>
    /// Adds a tag to this activity
    /// </summary>
    IAgentActivityScope AddTag(string key, string value);

    /// <summary>
    /// Adds a metric to this activity
    /// </summary>
    IAgentActivityScope AddMetric(string key, double value);

    /// <summary>
    /// Adds metadata to this activity
    /// </summary>
    IAgentActivityScope AddMetadata(string key, object value);

    /// <summary>
    /// Marks the activity as successful
    /// </summary>
    void Complete(object? response = null);

    /// <summary>
    /// Marks the activity as failed
    /// </summary>
    void Fail(Exception exception);

    /// <summary>
    /// Marks the activity as failed
    /// </summary>
    void Fail(string errorMessage, string? errorCode = null);

    /// <summary>
    /// Creates a child activity scope
    /// </summary>
    IAgentActivityScope StartChild(
        ActivityType eventType,
        string name,
        ActivityLevel level = ActivityLevel.Info);
}

/// <summary>
/// Represents the current trace context
/// </summary>
public class TraceContext
{
    /// <summary>
    /// Current trace ID
    /// </summary>
    public string TraceId { get; set; } = string.Empty;

    /// <summary>
    /// Current span ID
    /// </summary>
    public string SpanId { get; set; } = string.Empty;

    /// <summary>
    /// Parent span ID
    /// </summary>
    public string? ParentSpanId { get; set; }

    /// <summary>
    /// Session ID
    /// </summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>
    /// User context
    /// </summary>
    public UserContext? UserContext { get; set; }

    /// <summary>
    /// Feature type
    /// </summary>
    public FeatureType Feature { get; set; }

    /// <summary>
    /// Baggage items (propagated context)
    /// </summary>
    public Dictionary<string, string> Baggage { get; set; } = new();

    /// <summary>
    /// Creates a child context
    /// </summary>
    public TraceContext CreateChild(string newSpanId)
    {
        return new TraceContext
        {
            TraceId = TraceId,
            SpanId = newSpanId,
            ParentSpanId = SpanId,
            SessionId = SessionId,
            UserContext = UserContext,
            Feature = Feature,
            Baggage = new Dictionary<string, string>(Baggage)
        };
    }
}
