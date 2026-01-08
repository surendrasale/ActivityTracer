using System.Diagnostics;

namespace AgentTracing.OpenTelemetry.ActivitySources;

/// <summary>
/// Centralized activity sources for agent tracing
/// Each source represents a different category of operations
/// </summary>
public static class AgentActivitySources
{
    /// <summary>
    /// Source name prefix
    /// </summary>
    public const string SourcePrefix = "AgentTracing";

    /// <summary>
    /// Main agent activity source - for overall agent operations
    /// </summary>
    public static readonly ActivitySource Agent = new($"{SourcePrefix}.Agent", "1.0.0");

    /// <summary>
    /// Memory operations activity source
    /// </summary>
    public static readonly ActivitySource Memory = new($"{SourcePrefix}.Memory", "1.0.0");

    /// <summary>
    /// LLM operations activity source
    /// </summary>
    public static readonly ActivitySource LLM = new($"{SourcePrefix}.LLM", "1.0.0");

    /// <summary>
    /// Embedding operations activity source
    /// </summary>
    public static readonly ActivitySource Embedding = new($"{SourcePrefix}.Embedding", "1.0.0");

    /// <summary>
    /// Knowledge base operations activity source
    /// </summary>
    public static readonly ActivitySource KnowledgeBase = new($"{SourcePrefix}.KnowledgeBase", "1.0.0");

    /// <summary>
    /// Tool execution activity source
    /// </summary>
    public static readonly ActivitySource Tool = new($"{SourcePrefix}.Tool", "1.0.0");

    /// <summary>
    /// Query processing activity source
    /// </summary>
    public static readonly ActivitySource Query = new($"{SourcePrefix}.Query", "1.0.0");

    /// <summary>
    /// Response generation activity source
    /// </summary>
    public static readonly ActivitySource Response = new($"{SourcePrefix}.Response", "1.0.0");

    /// <summary>
    /// All activity source names for registration
    /// </summary>
    public static readonly string[] AllSourceNames = new[]
    {
        $"{SourcePrefix}.Agent",
        $"{SourcePrefix}.Memory",
        $"{SourcePrefix}.LLM",
        $"{SourcePrefix}.Embedding",
        $"{SourcePrefix}.KnowledgeBase",
        $"{SourcePrefix}.Tool",
        $"{SourcePrefix}.Query",
        $"{SourcePrefix}.Response"
    };

    /// <summary>
    /// Gets the appropriate activity source for an activity type
    /// </summary>
    public static ActivitySource GetSourceForActivityType(Core.Models.ActivityType activityType)
    {
        return activityType switch
        {
            Core.Models.ActivityType.AgentProcessStart or
            Core.Models.ActivityType.AgentProcessEnd => Agent,

            Core.Models.ActivityType.MemoryRetrieve or
            Core.Models.ActivityType.MemoryStore or
            Core.Models.ActivityType.MemoryUpdate or
            Core.Models.ActivityType.MemoryDelete or
            Core.Models.ActivityType.MessagesRetrieved or
            Core.Models.ActivityType.MessageProcessing => Memory,

            Core.Models.ActivityType.LLMPromptPreparation or
            Core.Models.ActivityType.LLMGeneration or
            Core.Models.ActivityType.LLMStreamingStart or
            Core.Models.ActivityType.LLMStreamingEnd => LLM,

            Core.Models.ActivityType.EmbeddingGeneration or
            Core.Models.ActivityType.EmbeddingRetrieval => Embedding,

            Core.Models.ActivityType.KnowledgeBaseQuery or
            Core.Models.ActivityType.DocumentRetrieval or
            Core.Models.ActivityType.DocumentIndexing => KnowledgeBase,

            Core.Models.ActivityType.ToolThinking or
            Core.Models.ActivityType.ToolSelection or
            Core.Models.ActivityType.ToolCalling or
            Core.Models.ActivityType.ToolOutputCapture or
            Core.Models.ActivityType.ToolResponseProcessing or
            Core.Models.ActivityType.ToolIteration or
            Core.Models.ActivityType.ToolResult => Tool,

            Core.Models.ActivityType.QueryPreparation or
            Core.Models.ActivityType.QueryTransformation or
            Core.Models.ActivityType.QueryExecution => Query,

            Core.Models.ActivityType.ResponseGeneration or
            Core.Models.ActivityType.ResponseStreaming or
            Core.Models.ActivityType.ResponseComplete => Response,

            _ => Agent
        };
    }
}

/// <summary>
/// Semantic conventions for agent tracing tags
/// Following OpenTelemetry semantic conventions patterns
/// </summary>
public static class AgentSemanticConventions
{
    // Session attributes
    public const string SessionId = "agent.session.id";
    public const string ConversationId = "agent.conversation.id";
    public const string TurnNumber = "agent.turn.number";

    // User attributes
    public const string UserId = "user.id";
    public const string UserTenantId = "user.tenant_id";
    public const string UserOrganizationId = "user.organization_id";

    // Feature attributes
    public const string FeatureType = "agent.feature.type";
    public const string EventType = "agent.event.type";

    // LLM attributes
    public const string LlmModel = "llm.model";
    public const string LlmProvider = "llm.provider";
    public const string LlmInputTokens = "llm.input_tokens";
    public const string LlmOutputTokens = "llm.output_tokens";
    public const string LlmTotalTokens = "llm.total_tokens";
    public const string LlmTemperature = "llm.temperature";
    public const string LlmMaxTokens = "llm.max_tokens";
    public const string LlmStreaming = "llm.streaming";
    public const string LlmFinishReason = "llm.finish_reason";
    public const string LlmEstimatedCost = "llm.estimated_cost_usd";
    public const string LlmGenerationTimeMs = "llm.generation_time_ms";
    public const string LlmTimeToFirstToken = "llm.time_to_first_token_ms";
    public const string LlmTokensPerSecond = "llm.tokens_per_second";

    // Embedding attributes
    public const string EmbeddingModel = "embedding.model";
    public const string EmbeddingProvider = "embedding.provider";
    public const string EmbeddingDimensions = "embedding.dimensions";
    public const string EmbeddingTextCount = "embedding.text_count";
    public const string EmbeddingTokensUsed = "embedding.tokens_used";

    // Tool attributes
    public const string ToolName = "tool.name";
    public const string ToolType = "tool.type";
    public const string ToolIteration = "tool.iteration";
    public const string ToolMaxIterations = "tool.max_iterations";
    public const string ToolStatus = "tool.status";

    // Knowledge base attributes
    public const string KbName = "kb.name";
    public const string KbVectorStoreType = "kb.vector_store_type";
    public const string KbOperationType = "kb.operation_type";
    public const string KbTopK = "kb.top_k";
    public const string KbResultCount = "kb.result_count";
    public const string KbMaxRelevanceScore = "kb.max_relevance_score";
    public const string KbAvgRelevanceScore = "kb.avg_relevance_score";

    // Memory attributes
    public const string MemoryOperationType = "memory.operation_type";
    public const string MemoryStoreType = "memory.store_type";
    public const string MemoryMessagesRetrieved = "memory.messages_retrieved";
    public const string MemoryMessagesStored = "memory.messages_stored";
    public const string MemoryWindowSize = "memory.window_size";
    public const string MemoryContextTokens = "memory.context_tokens";
    public const string MemoryUsedCache = "memory.used_cache";

    // Query attributes
    public const string QueryOperationType = "query.operation_type";
    public const string QueryWasTransformed = "query.was_transformed";
    public const string QueryDetectedIntent = "query.detected_intent";
    public const string QueryIntentConfidence = "query.intent_confidence";

    // Error attributes
    public const string ErrorType = "error.type";
    public const string ErrorMessage = "error.message";
    public const string ErrorCode = "error.code";
}
