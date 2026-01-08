using AgentTracing.Core.Models;
using System.Diagnostics;

namespace AgentTracing.Core.Extensions;

/// <summary>
/// Extension methods for working with activities
/// </summary>
public static class ActivityExtensions
{
    /// <summary>
    /// Converts a System.Diagnostics.Activity to an AgentActivity
    /// </summary>
    public static AgentActivity ToAgentActivity(this Activity activity, ActivityType eventType, FeatureType feature)
    {
        var agentActivity = new AgentActivity
        {
            Id = activity.Id ?? Guid.NewGuid().ToString(),
            TraceId = activity.TraceId.ToString(),
            SpanId = activity.SpanId.ToString(),
            ParentSpanId = activity.ParentSpanId.ToString(),
            Name = activity.DisplayName ?? activity.OperationName,
            EventType = eventType,
            Feature = feature,
            StartTime = new DateTimeOffset(activity.StartTimeUtc, TimeSpan.Zero),
            Level = ActivityLevel.Info
        };

        // Copy tags
        foreach (var tag in activity.Tags)
        {
            agentActivity.Tags[tag.Key] = tag.Value ?? string.Empty;
        }

        return agentActivity;
    }

    /// <summary>
    /// Sets standard agent tags on an Activity
    /// </summary>
    public static Activity SetAgentTags(this Activity activity, AgentActivity agentActivity)
    {
        activity.SetTag("agent.session_id", agentActivity.SessionId);
        activity.SetTag("agent.feature", agentActivity.Feature.ToString());
        activity.SetTag("agent.event_type", agentActivity.EventType.ToString());
        activity.SetTag("agent.status", agentActivity.Status.ToString());
        activity.SetTag("agent.level", agentActivity.Level.ToString());

        if (agentActivity.UserContext != null)
        {
            activity.SetTag("user.id", agentActivity.UserContext.UserId);
            if (agentActivity.UserContext.TenantId != null)
                activity.SetTag("user.tenant_id", agentActivity.UserContext.TenantId);
        }

        return activity;
    }

    /// <summary>
    /// Sets error information on an Activity
    /// </summary>
    public static Activity SetError(this Activity activity, Exception exception)
    {
        activity.SetStatus(ActivityStatusCode.Error, exception.Message);
        activity.SetTag("error", true);
        activity.SetTag("error.type", exception.GetType().Name);
        activity.SetTag("error.message", exception.Message);
        activity.SetTag("error.stack_trace", exception.StackTrace);

        // Record the exception as an event
        var tags = new ActivityTagsCollection
        {
            { "exception.type", exception.GetType().FullName },
            { "exception.message", exception.Message },
            { "exception.stacktrace", exception.StackTrace }
        };
        activity.AddEvent(new ActivityEvent("exception", tags: tags));

        return activity;
    }

    /// <summary>
    /// Sets LLM operation information on an Activity
    /// </summary>
    public static Activity SetLLMTags(this Activity activity, LLMOperationInfo info)
    {
        activity.SetTag("llm.model", info.ModelName);
        activity.SetTag("llm.provider", info.Provider);
        activity.SetTag("llm.input_tokens", info.InputTokens);
        activity.SetTag("llm.output_tokens", info.OutputTokens);
        activity.SetTag("llm.total_tokens", info.TotalTokens);
        activity.SetTag("llm.temperature", info.Temperature);
        activity.SetTag("llm.max_tokens", info.MaxTokens);
        activity.SetTag("llm.streaming", info.IsStreaming);
        activity.SetTag("llm.finish_reason", info.FinishReason);
        activity.SetTag("llm.generation_time_ms", info.GenerationTimeMs);

        if (info.EstimatedCostUsd.HasValue)
            activity.SetTag("llm.estimated_cost_usd", info.EstimatedCostUsd.Value);

        return activity;
    }

    /// <summary>
    /// Sets embedding operation information on an Activity
    /// </summary>
    public static Activity SetEmbeddingTags(this Activity activity, EmbeddingOperationInfo info)
    {
        activity.SetTag("embedding.model", info.ModelName);
        activity.SetTag("embedding.provider", info.Provider);
        activity.SetTag("embedding.dimensions", info.Dimensions);
        activity.SetTag("embedding.text_count", info.TextCount);
        activity.SetTag("embedding.total_characters", info.TotalCharacters);
        activity.SetTag("embedding.tokens_used", info.TokensUsed);
        activity.SetTag("embedding.processing_time_ms", info.ProcessingTimeMs);
        activity.SetTag("embedding.is_batch", info.IsBatchOperation);

        return activity;
    }

    /// <summary>
    /// Sets tool execution information on an Activity
    /// </summary>
    public static Activity SetToolTags(this Activity activity, ToolExecutionInfo info)
    {
        activity.SetTag("tool.name", info.ToolName);
        activity.SetTag("tool.type", info.ToolType.ToString());
        activity.SetTag("tool.status", info.Status.ToString());
        activity.SetTag("tool.iteration", info.IterationNumber);
        activity.SetTag("tool.max_iterations", info.MaxIterations);
        activity.SetTag("tool.supports_streaming", info.SupportsStreaming);

        if (info.DurationMs.HasValue)
            activity.SetTag("tool.duration_ms", info.DurationMs.Value);

        return activity;
    }

    /// <summary>
    /// Sets knowledge base operation information on an Activity
    /// </summary>
    public static Activity SetKnowledgeBaseTags(this Activity activity, KnowledgeBaseOperationInfo info)
    {
        activity.SetTag("kb.name", info.KnowledgeBaseName);
        activity.SetTag("kb.vector_store_type", info.VectorStoreType);
        activity.SetTag("kb.operation_type", info.OperationType.ToString());
        activity.SetTag("kb.top_k", info.TopK);
        activity.SetTag("kb.result_count", info.ResultCount);
        activity.SetTag("kb.min_relevance_score", info.MinRelevanceScore);
        activity.SetTag("kb.max_relevance_score", info.MaxRelevanceScore);
        activity.SetTag("kb.avg_relevance_score", info.AverageRelevanceScore);
        activity.SetTag("kb.is_hybrid_search", info.IsHybridSearch);
        activity.SetTag("kb.processing_time_ms", info.ProcessingTimeMs);

        return activity;
    }

    /// <summary>
    /// Sets memory operation information on an Activity
    /// </summary>
    public static Activity SetMemoryTags(this Activity activity, MemoryOperationInfo info)
    {
        activity.SetTag("memory.session_id", info.SessionId);
        activity.SetTag("memory.operation_type", info.OperationType.ToString());
        activity.SetTag("memory.store_type", info.MemoryStoreType);
        activity.SetTag("memory.messages_retrieved", info.MessagesRetrieved);
        activity.SetTag("memory.messages_stored", info.MessagesStored);
        activity.SetTag("memory.total_session_messages", info.TotalSessionMessages);
        activity.SetTag("memory.window_size", info.WindowSize);
        activity.SetTag("memory.was_truncated", info.WasTruncated);
        activity.SetTag("memory.context_tokens", info.ContextTokens);
        activity.SetTag("memory.used_cache", info.UsedCache);
        activity.SetTag("memory.processing_time_ms", info.ProcessingTimeMs);

        return activity;
    }
}
