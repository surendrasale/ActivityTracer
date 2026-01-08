namespace AgentTracing.Core.Models;

/// <summary>
/// Represents information about memory/session operations
/// </summary>
public class MemoryOperationInfo
{
    /// <summary>
    /// Unique identifier for this operation
    /// </summary>
    public string OperationId { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Session ID for memory operations
    /// </summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>
    /// Conversation ID if applicable
    /// </summary>
    public string? ConversationId { get; set; }

    /// <summary>
    /// Type of memory operation
    /// </summary>
    public MemoryOperationType OperationType { get; set; }

    /// <summary>
    /// Memory store type (Redis, Database, InMemory, etc.)
    /// </summary>
    public string MemoryStoreType { get; set; } = string.Empty;

    /// <summary>
    /// Number of messages retrieved
    /// </summary>
    public int? MessagesRetrieved { get; set; }

    /// <summary>
    /// Number of messages stored
    /// </summary>
    public int? MessagesStored { get; set; }

    /// <summary>
    /// Total messages in session after operation
    /// </summary>
    public int? TotalSessionMessages { get; set; }

    /// <summary>
    /// Messages involved in the operation (preview)
    /// </summary>
    public List<MessagePreview>? Messages { get; set; }

    /// <summary>
    /// Memory window size (max messages to retrieve)
    /// </summary>
    public int? WindowSize { get; set; }

    /// <summary>
    /// Whether memory was truncated
    /// </summary>
    public bool WasTruncated { get; set; }

    /// <summary>
    /// Token count of retrieved context
    /// </summary>
    public int? ContextTokens { get; set; }

    /// <summary>
    /// Maximum context tokens allowed
    /// </summary>
    public int? MaxContextTokens { get; set; }

    /// <summary>
    /// Processing time in milliseconds
    /// </summary>
    public long ProcessingTimeMs { get; set; }

    /// <summary>
    /// Whether operation used caching
    /// </summary>
    public bool UsedCache { get; set; }

    /// <summary>
    /// Cache hit/miss status
    /// </summary>
    public CacheStatus? CacheStatus { get; set; }

    /// <summary>
    /// Summary strategy used if any
    /// </summary>
    public string? SummaryStrategy { get; set; }

    /// <summary>
    /// Additional metadata
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Types of memory operations
/// </summary>
public enum MemoryOperationType
{
    Retrieve,
    Store,
    Update,
    Delete,
    Clear,
    Summarize,
    Compress
}

/// <summary>
/// Cache status for memory operations
/// </summary>
public enum CacheStatus
{
    Hit,
    Miss,
    Stale,
    Bypass
}

/// <summary>
/// Preview of a message for logging
/// </summary>
public class MessagePreview
{
    /// <summary>
    /// Message identifier
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// Role (user, assistant, system, tool)
    /// </summary>
    public string Role { get; set; } = string.Empty;

    /// <summary>
    /// Content preview (truncated)
    /// </summary>
    public string ContentPreview { get; set; } = string.Empty;

    /// <summary>
    /// Full content length
    /// </summary>
    public int ContentLength { get; set; }

    /// <summary>
    /// Timestamp of the message
    /// </summary>
    public DateTimeOffset? Timestamp { get; set; }

    /// <summary>
    /// Token count estimate
    /// </summary>
    public int? TokenCount { get; set; }

    /// <summary>
    /// Whether message has tool calls
    /// </summary>
    public bool HasToolCalls { get; set; }

    /// <summary>
    /// Number of tool calls in message
    /// </summary>
    public int? ToolCallCount { get; set; }
}

/// <summary>
/// Represents a conversation message for storage
/// </summary>
public class ConversationMessage
{
    /// <summary>
    /// Unique message identifier
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Session identifier
    /// </summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>
    /// Conversation identifier
    /// </summary>
    public string? ConversationId { get; set; }

    /// <summary>
    /// Message role
    /// </summary>
    public string Role { get; set; } = string.Empty;

    /// <summary>
    /// Message content
    /// </summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// Tool calls in this message
    /// </summary>
    public List<ToolCall>? ToolCalls { get; set; }

    /// <summary>
    /// Tool call ID this message responds to
    /// </summary>
    public string? ToolCallId { get; set; }

    /// <summary>
    /// Message timestamp
    /// </summary>
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Token count estimate
    /// </summary>
    public int? TokenCount { get; set; }

    /// <summary>
    /// Additional metadata
    /// </summary>
    public Dictionary<string, object>? Metadata { get; set; }

    /// <summary>
    /// Creates a preview for logging
    /// </summary>
    public MessagePreview ToPreview(int maxLength = 100)
    {
        return new MessagePreview
        {
            Id = Id,
            Role = Role,
            ContentPreview = Content.Length > maxLength
                ? Content[..maxLength] + "..."
                : Content,
            ContentLength = Content.Length,
            Timestamp = Timestamp,
            TokenCount = TokenCount,
            HasToolCalls = ToolCalls?.Any() == true,
            ToolCallCount = ToolCalls?.Count
        };
    }
}
