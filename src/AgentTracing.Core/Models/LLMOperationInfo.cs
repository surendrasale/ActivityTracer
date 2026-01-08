namespace AgentTracing.Core.Models;

/// <summary>
/// Represents information about LLM generation operations
/// </summary>
public class LLMOperationInfo
{
    /// <summary>
    /// Unique identifier for this LLM operation
    /// </summary>
    public string OperationId { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Model used for generation
    /// </summary>
    public string ModelName { get; set; } = string.Empty;

    /// <summary>
    /// Model type enum
    /// </summary>
    public LLMModelType ModelType { get; set; }

    /// <summary>
    /// Model version if applicable
    /// </summary>
    public string? ModelVersion { get; set; }

    /// <summary>
    /// Provider of the model (OpenAI, Anthropic, etc.)
    /// </summary>
    public string? Provider { get; set; }

    /// <summary>
    /// The system prompt used
    /// </summary>
    public string? SystemPrompt { get; set; }

    /// <summary>
    /// The user prompt/message
    /// </summary>
    public string? UserPrompt { get; set; }

    /// <summary>
    /// Full prompt text (combined)
    /// </summary>
    public string? FullPrompt { get; set; }

    /// <summary>
    /// Number of messages in context
    /// </summary>
    public int? MessageCount { get; set; }

    /// <summary>
    /// Generated response text
    /// </summary>
    public string? ResponseText { get; set; }

    /// <summary>
    /// Number of input tokens
    /// </summary>
    public int? InputTokens { get; set; }

    /// <summary>
    /// Number of output tokens
    /// </summary>
    public int? OutputTokens { get; set; }

    /// <summary>
    /// Total tokens used
    /// </summary>
    public int? TotalTokens => (InputTokens ?? 0) + (OutputTokens ?? 0);

    /// <summary>
    /// Estimated cost in USD
    /// </summary>
    public decimal? EstimatedCostUsd { get; set; }

    /// <summary>
    /// Temperature setting used
    /// </summary>
    public double? Temperature { get; set; }

    /// <summary>
    /// Max tokens setting
    /// </summary>
    public int? MaxTokens { get; set; }

    /// <summary>
    /// Top P setting
    /// </summary>
    public double? TopP { get; set; }

    /// <summary>
    /// Frequency penalty setting
    /// </summary>
    public double? FrequencyPenalty { get; set; }

    /// <summary>
    /// Presence penalty setting
    /// </summary>
    public double? PresencePenalty { get; set; }

    /// <summary>
    /// Stop sequences used
    /// </summary>
    public List<string>? StopSequences { get; set; }

    /// <summary>
    /// Whether streaming was used
    /// </summary>
    public bool IsStreaming { get; set; }

    /// <summary>
    /// Finish reason from the model
    /// </summary>
    public string? FinishReason { get; set; }

    /// <summary>
    /// Time to first token (for streaming)
    /// </summary>
    public long? TimeToFirstTokenMs { get; set; }

    /// <summary>
    /// Total generation time
    /// </summary>
    public long? GenerationTimeMs { get; set; }

    /// <summary>
    /// Tokens per second rate
    /// </summary>
    public double? TokensPerSecond => OutputTokens.HasValue && GenerationTimeMs.HasValue && GenerationTimeMs > 0
        ? OutputTokens.Value / (GenerationTimeMs.Value / 1000.0)
        : null;

    /// <summary>
    /// Tool calls made during this generation
    /// </summary>
    public List<ToolCall>? ToolCalls { get; set; }

    /// <summary>
    /// Function call information (legacy)
    /// </summary>
    public FunctionCallInfo? FunctionCall { get; set; }

    /// <summary>
    /// Request ID from the provider
    /// </summary>
    public string? ProviderRequestId { get; set; }

    /// <summary>
    /// Additional model-specific metadata
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Represents function call information (legacy OpenAI format)
/// </summary>
public class FunctionCallInfo
{
    /// <summary>
    /// Name of the function
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Arguments as JSON string
    /// </summary>
    public string Arguments { get; set; } = string.Empty;
}

/// <summary>
/// Represents token usage information
/// </summary>
public class TokenUsage
{
    /// <summary>
    /// Number of prompt/input tokens
    /// </summary>
    public int PromptTokens { get; set; }

    /// <summary>
    /// Number of completion/output tokens
    /// </summary>
    public int CompletionTokens { get; set; }

    /// <summary>
    /// Total tokens
    /// </summary>
    public int TotalTokens => PromptTokens + CompletionTokens;

    /// <summary>
    /// Cached tokens (if applicable)
    /// </summary>
    public int? CachedTokens { get; set; }

    /// <summary>
    /// Cost per 1K prompt tokens
    /// </summary>
    public decimal? PromptCostPer1K { get; set; }

    /// <summary>
    /// Cost per 1K completion tokens
    /// </summary>
    public decimal? CompletionCostPer1K { get; set; }

    /// <summary>
    /// Calculates estimated cost
    /// </summary>
    public decimal? CalculateCost()
    {
        if (!PromptCostPer1K.HasValue || !CompletionCostPer1K.HasValue)
            return null;

        return (PromptTokens / 1000m * PromptCostPer1K.Value) +
               (CompletionTokens / 1000m * CompletionCostPer1K.Value);
    }
}
