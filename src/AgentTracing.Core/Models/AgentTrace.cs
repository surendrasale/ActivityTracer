namespace AgentTracing.Core.Models;

/// <summary>
/// Represents a complete trace of an agent interaction
/// This aggregates all activities for a single request
/// </summary>
public class AgentTrace
{
    /// <summary>
    /// Unique trace identifier
    /// </summary>
    public string TraceId { get; set; } = string.Empty;

    /// <summary>
    /// Session identifier
    /// </summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>
    /// User context
    /// </summary>
    public UserContext? UserContext { get; set; }

    /// <summary>
    /// Session context
    /// </summary>
    public SessionContext? SessionContext { get; set; }

    /// <summary>
    /// Feature type (Agent/Copilot)
    /// </summary>
    public FeatureType Feature { get; set; }

    /// <summary>
    /// Original user input
    /// </summary>
    public string? UserInput { get; set; }

    /// <summary>
    /// Final response to user
    /// </summary>
    public string? FinalResponse { get; set; }

    /// <summary>
    /// Trace start time
    /// </summary>
    public DateTimeOffset StartTime { get; set; }

    /// <summary>
    /// Trace end time
    /// </summary>
    public DateTimeOffset? EndTime { get; set; }

    /// <summary>
    /// Total duration in milliseconds
    /// </summary>
    public long? TotalDurationMs => EndTime.HasValue
        ? (long)(EndTime.Value - StartTime).TotalMilliseconds
        : null;

    /// <summary>
    /// Overall status of the trace
    /// </summary>
    public ActivityStatus Status { get; set; } = ActivityStatus.InProgress;

    /// <summary>
    /// Root span ID
    /// </summary>
    public string? RootSpanId { get; set; }

    /// <summary>
    /// All activities/spans in this trace
    /// </summary>
    public List<AgentActivity> Activities { get; set; } = new();

    /// <summary>
    /// Summary statistics for the trace
    /// </summary>
    public TraceSummary? Summary { get; set; }

    /// <summary>
    /// Error information if trace failed
    /// </summary>
    public ErrorInfo? Error { get; set; }

    /// <summary>
    /// Custom tags for the entire trace
    /// </summary>
    public Dictionary<string, string> Tags { get; set; } = new();

    /// <summary>
    /// Additional metadata
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();

    /// <summary>
    /// Calculates and updates the summary statistics
    /// </summary>
    public void CalculateSummary()
    {
        Summary = new TraceSummary
        {
            TotalActivities = Activities.Count,
            SuccessfulActivities = Activities.Count(a => a.Status == ActivityStatus.Success),
            FailedActivities = Activities.Count(a => a.Status == ActivityStatus.Error),
            TotalDurationMs = TotalDurationMs,
            
            MemoryOperationCount = Activities.Count(a => 
                a.EventType is ActivityType.MemoryRetrieve or ActivityType.MemoryStore 
                or ActivityType.MemoryUpdate or ActivityType.MessagesRetrieved 
                or ActivityType.MessageProcessing),
            
            LLMOperationCount = Activities.Count(a => 
                a.EventType is ActivityType.LLMGeneration or ActivityType.LLMPromptPreparation),
            
            ToolExecutionCount = Activities.Count(a => 
                a.EventType is ActivityType.ToolCalling or ActivityType.ToolResult),
            
            EmbeddingOperationCount = Activities.Count(a => 
                a.EventType is ActivityType.EmbeddingGeneration),
            
            KnowledgeBaseQueryCount = Activities.Count(a => 
                a.EventType is ActivityType.KnowledgeBaseQuery or ActivityType.DocumentRetrieval),
            
            TotalTokensUsed = CalculateTotalTokens(),
            EstimatedCostUsd = CalculateTotalCost()
        };

        // Calculate time breakdown
        Summary.TimeBreakdown = CalculateTimeBreakdown();
    }

    private int CalculateTotalTokens()
    {
        return Activities
            .Where(a => a.Metadata.ContainsKey("TotalTokens"))
            .Sum(a => Convert.ToInt32(a.Metadata["TotalTokens"]));
    }

    private decimal CalculateTotalCost()
    {
        return Activities
            .Where(a => a.Metadata.ContainsKey("EstimatedCostUsd"))
            .Sum(a => Convert.ToDecimal(a.Metadata["EstimatedCostUsd"]));
    }

    private Dictionary<string, long> CalculateTimeBreakdown()
    {
        var breakdown = new Dictionary<string, long>();
        
        foreach (var activity in Activities.Where(a => a.DurationMs.HasValue))
        {
            var category = GetActivityCategory(activity.EventType);
            if (!breakdown.ContainsKey(category))
                breakdown[category] = 0;
            breakdown[category] += activity.DurationMs!.Value;
        }

        return breakdown;
    }

    private static string GetActivityCategory(ActivityType eventType)
    {
        return eventType switch
        {
            ActivityType.MemoryRetrieve or ActivityType.MemoryStore 
                or ActivityType.MemoryUpdate or ActivityType.MemoryDelete 
                or ActivityType.MessagesRetrieved or ActivityType.MessageProcessing 
                => "Memory",
            
            ActivityType.LLMGeneration or ActivityType.LLMPromptPreparation 
                or ActivityType.LLMStreamingStart or ActivityType.LLMStreamingEnd 
                => "LLM",
            
            ActivityType.ToolThinking or ActivityType.ToolSelection 
                or ActivityType.ToolCalling or ActivityType.ToolOutputCapture 
                or ActivityType.ToolResponseProcessing or ActivityType.ToolIteration 
                or ActivityType.ToolResult 
                => "Tools",
            
            ActivityType.EmbeddingGeneration or ActivityType.EmbeddingRetrieval 
                => "Embeddings",
            
            ActivityType.KnowledgeBaseQuery or ActivityType.DocumentRetrieval 
                or ActivityType.DocumentIndexing 
                => "KnowledgeBase",
            
            ActivityType.QueryPreparation or ActivityType.QueryTransformation 
                or ActivityType.QueryExecution 
                => "Query",
            
            _ => "Other"
        };
    }
}

/// <summary>
/// Summary statistics for a trace
/// </summary>
public class TraceSummary
{
    /// <summary>
    /// Total number of activities
    /// </summary>
    public int TotalActivities { get; set; }

    /// <summary>
    /// Number of successful activities
    /// </summary>
    public int SuccessfulActivities { get; set; }

    /// <summary>
    /// Number of failed activities
    /// </summary>
    public int FailedActivities { get; set; }

    /// <summary>
    /// Total duration in milliseconds
    /// </summary>
    public long? TotalDurationMs { get; set; }

    /// <summary>
    /// Number of memory operations
    /// </summary>
    public int MemoryOperationCount { get; set; }

    /// <summary>
    /// Number of LLM operations
    /// </summary>
    public int LLMOperationCount { get; set; }

    /// <summary>
    /// Number of tool executions
    /// </summary>
    public int ToolExecutionCount { get; set; }

    /// <summary>
    /// Number of embedding operations
    /// </summary>
    public int EmbeddingOperationCount { get; set; }

    /// <summary>
    /// Number of knowledge base queries
    /// </summary>
    public int KnowledgeBaseQueryCount { get; set; }

    /// <summary>
    /// Total tokens used
    /// </summary>
    public int TotalTokensUsed { get; set; }

    /// <summary>
    /// Estimated total cost in USD
    /// </summary>
    public decimal EstimatedCostUsd { get; set; }

    /// <summary>
    /// Time breakdown by category
    /// </summary>
    public Dictionary<string, long> TimeBreakdown { get; set; } = new();
}
