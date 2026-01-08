namespace AgentTracing.Core.Models;

/// <summary>
/// Represents information about tool execution
/// </summary>
public class ToolExecutionInfo
{
    /// <summary>
    /// Unique identifier for this tool execution
    /// </summary>
    public string ExecutionId { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Name of the tool being executed
    /// </summary>
    public string ToolName { get; set; } = string.Empty;

    /// <summary>
    /// Type of tool
    /// </summary>
    public ToolType ToolType { get; set; }

    /// <summary>
    /// Description of what the tool does
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Input parameters for the tool
    /// </summary>
    public Dictionary<string, object> Parameters { get; set; } = new();

    /// <summary>
    /// Raw input string if applicable
    /// </summary>
    public string? RawInput { get; set; }

    /// <summary>
    /// Output from the tool execution
    /// </summary>
    public object? Output { get; set; }

    /// <summary>
    /// Raw output string if applicable
    /// </summary>
    public string? RawOutput { get; set; }

    /// <summary>
    /// Status of the tool execution
    /// </summary>
    public ActivityStatus Status { get; set; } = ActivityStatus.Pending;

    /// <summary>
    /// Error information if execution failed
    /// </summary>
    public ErrorInfo? Error { get; set; }

    /// <summary>
    /// Iteration number (for retry scenarios)
    /// </summary>
    public int IterationNumber { get; set; } = 1;

    /// <summary>
    /// Maximum iterations allowed
    /// </summary>
    public int MaxIterations { get; set; } = 3;

    /// <summary>
    /// Thinking/reasoning before tool selection
    /// </summary>
    public string? ThinkingContent { get; set; }

    /// <summary>
    /// Why this tool was selected
    /// </summary>
    public string? SelectionReason { get; set; }

    /// <summary>
    /// Start time of execution
    /// </summary>
    public DateTimeOffset StartTime { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// End time of execution
    /// </summary>
    public DateTimeOffset? EndTime { get; set; }

    /// <summary>
    /// Duration in milliseconds
    /// </summary>
    public long? DurationMs => EndTime.HasValue 
        ? (long)(EndTime.Value - StartTime).TotalMilliseconds 
        : null;

    /// <summary>
    /// Whether the tool supports streaming output
    /// </summary>
    public bool SupportsStreaming { get; set; }

    /// <summary>
    /// Additional metadata
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Represents a tool call made by the agent
/// </summary>
public class ToolCall
{
    /// <summary>
    /// Unique identifier for this call
    /// </summary>
    public string CallId { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Name of the tool
    /// </summary>
    public string ToolName { get; set; } = string.Empty;

    /// <summary>
    /// Arguments passed to the tool
    /// </summary>
    public string Arguments { get; set; } = string.Empty;

    /// <summary>
    /// Parsed arguments as dictionary
    /// </summary>
    public Dictionary<string, object>? ParsedArguments { get; set; }

    /// <summary>
    /// Result from the tool call
    /// </summary>
    public string? Result { get; set; }

    /// <summary>
    /// Whether the call was successful
    /// </summary>
    public bool IsSuccess { get; set; }

    /// <summary>
    /// Error message if failed
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Timestamp of the call
    /// </summary>
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Represents a tool definition available to the agent
/// </summary>
public class ToolDefinition
{
    /// <summary>
    /// Unique name of the tool
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Description of what the tool does
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Type of tool
    /// </summary>
    public ToolType Type { get; set; }

    /// <summary>
    /// JSON schema for the tool's parameters
    /// </summary>
    public string? ParameterSchema { get; set; }

    /// <summary>
    /// Whether the tool requires confirmation before execution
    /// </summary>
    public bool RequiresConfirmation { get; set; }

    /// <summary>
    /// Whether the tool is enabled
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Rate limit for this tool (calls per minute)
    /// </summary>
    public int? RateLimitPerMinute { get; set; }
}
