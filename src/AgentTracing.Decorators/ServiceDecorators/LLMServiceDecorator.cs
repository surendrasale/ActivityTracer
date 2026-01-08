using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;
using Microsoft.Extensions.Logging;

namespace AgentTracing.Decorators.ServiceDecorators;

/// <summary>
/// Interface for LLM services that can be decorated with tracing
/// </summary>
public interface ILLMService
{
    Task<LLMResponse> GenerateAsync(LLMRequest request, CancellationToken cancellationToken = default);
    IAsyncEnumerable<string> GenerateStreamingAsync(LLMRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// LLM request model
/// </summary>
public class LLMRequest
{
    public string? SystemPrompt { get; set; }
    public string UserPrompt { get; set; } = string.Empty;
    public List<ChatMessage>? Messages { get; set; }
    public string ModelName { get; set; } = string.Empty;
    public double Temperature { get; set; } = 0.7;
    public int? MaxTokens { get; set; }
    public List<ToolDefinition>? Tools { get; set; }
    public bool Stream { get; set; }
}

/// <summary>
/// Chat message model
/// </summary>
public class ChatMessage
{
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
}

/// <summary>
/// LLM response model
/// </summary>
public class LLMResponse
{
    public string Content { get; set; } = string.Empty;
    public string? FinishReason { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public List<ToolCall>? ToolCalls { get; set; }
    public string? RequestId { get; set; }
}

/// <summary>
/// Decorator that adds tracing to LLM services
/// </summary>
public class TracedLLMService : ILLMService
{
    private readonly ILLMService _inner;
    private readonly IAgentTracer _tracer;
    private readonly ILogger<TracedLLMService> _logger;
    private readonly LLMTracingOptions _options;

    public TracedLLMService(
        ILLMService inner,
        IAgentTracer tracer,
        ILogger<TracedLLMService> logger,
        LLMTracingOptions? options = null)
    {
        _inner = inner;
        _tracer = tracer;
        _logger = logger;
        _options = options ?? new LLMTracingOptions();
    }

    public async Task<LLMResponse> GenerateAsync(LLMRequest request, CancellationToken cancellationToken = default)
    {
        var llmInfo = new LLMOperationInfo
        {
            ModelName = request.ModelName,
            SystemPrompt = _options.CapturePrompts ? request.SystemPrompt : null,
            UserPrompt = _options.CapturePrompts ? request.UserPrompt : null,
            MessageCount = request.Messages?.Count,
            Temperature = request.Temperature,
            MaxTokens = request.MaxTokens,
            IsStreaming = false
        };

        using var scope = _tracer.RecordLLMOperation(llmInfo);

        try
        {
            var startTime = DateTimeOffset.UtcNow;
            var response = await _inner.GenerateAsync(request, cancellationToken);
            var endTime = DateTimeOffset.UtcNow;

            // Update with response information
            scope.AddMetric("llm.input_tokens", response.InputTokens);
            scope.AddMetric("llm.output_tokens", response.OutputTokens);
            scope.AddMetric("llm.total_tokens", response.InputTokens + response.OutputTokens);
            scope.AddMetric("llm.generation_time_ms", (endTime - startTime).TotalMilliseconds);
            scope.AddTag("llm.finish_reason", response.FinishReason ?? "unknown");

            if (response.ToolCalls?.Any() == true)
            {
                scope.AddMetric("llm.tool_call_count", response.ToolCalls.Count);
            }

            // Calculate estimated cost
            var cost = CalculateCost(request.ModelName, response.InputTokens, response.OutputTokens);
            if (cost.HasValue)
            {
                scope.AddMetric("llm.estimated_cost_usd", (double)cost.Value);
            }

            // Capture response content if configured
            if (_options.CaptureResponses)
            {
                var responseContent = response.Content;
                if (_options.MaxResponseLength > 0 && responseContent.Length > _options.MaxResponseLength)
                {
                    responseContent = responseContent[.._options.MaxResponseLength] + "...";
                }
                scope.SetResponse(new { content = responseContent, toolCalls = response.ToolCalls?.Count ?? 0 });
            }

            scope.Complete();
            return response;
        }
        catch (Exception ex)
        {
            scope.Fail(ex);
            _logger.LogError(ex, "LLM generation failed for model {Model}", request.ModelName);
            throw;
        }
    }

    public async IAsyncEnumerable<string> GenerateStreamingAsync(
        LLMRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var llmInfo = new LLMOperationInfo
        {
            ModelName = request.ModelName,
            SystemPrompt = _options.CapturePrompts ? request.SystemPrompt : null,
            UserPrompt = _options.CapturePrompts ? request.UserPrompt : null,
            MessageCount = request.Messages?.Count,
            Temperature = request.Temperature,
            MaxTokens = request.MaxTokens,
            IsStreaming = true
        };

        var scope = _tracer.RecordLLMOperation(llmInfo);
        scope.AddTag("llm.streaming", "true");

        var startTime = DateTimeOffset.UtcNow;
        var firstTokenTime = default(DateTimeOffset?);
        var tokenCount = 0;
        var fullResponse = new System.Text.StringBuilder();
        Exception? caughtException = null;

        IAsyncEnumerator<string>? enumerator = null;
        try
        {
            enumerator = _inner.GenerateStreamingAsync(request, cancellationToken).GetAsyncEnumerator(cancellationToken);
        }
        catch (Exception ex)
        {
            scope.Fail(ex);
            scope.Dispose();
            _logger.LogError(ex, "Failed to start streaming LLM generation for model {Model}", request.ModelName);
            throw;
        }

        try
        {
            while (true)
            {
                string chunk;
                try
                {
                    if (!await enumerator.MoveNextAsync())
                        break;
                    chunk = enumerator.Current;
                }
                catch (Exception ex)
                {
                    caughtException = ex;
                    break;
                }

                if (!firstTokenTime.HasValue)
                {
                    firstTokenTime = DateTimeOffset.UtcNow;
                    scope.AddMetric("llm.time_to_first_token_ms", (firstTokenTime.Value - startTime).TotalMilliseconds);
                }

                tokenCount++;
                fullResponse.Append(chunk);

                yield return chunk;
            }
        }
        finally
        {
            if (enumerator != null)
            {
                await enumerator.DisposeAsync();
            }

            if (caughtException != null)
            {
                scope.Fail(caughtException);
                _logger.LogError(caughtException, "Streaming LLM generation failed for model {Model}", request.ModelName);
            }
            else
            {
                var endTime = DateTimeOffset.UtcNow;
                var totalTime = (endTime - startTime).TotalMilliseconds;

                scope.AddMetric("llm.output_tokens", tokenCount);
                scope.AddMetric("llm.generation_time_ms", totalTime);
                if (totalTime > 0)
                {
                    scope.AddMetric("llm.tokens_per_second", tokenCount / (totalTime / 1000.0));
                }

                if (_options.CaptureResponses)
                {
                    var response = fullResponse.ToString();
                    if (_options.MaxResponseLength > 0 && response.Length > _options.MaxResponseLength)
                    {
                        response = response[.._options.MaxResponseLength] + "...";
                    }
                    scope.SetResponse(new { content = response, streaming = true });
                }

                scope.Complete();
            }

            scope.Dispose();
        }

        if (caughtException != null)
        {
            throw caughtException;
        }
    }

    private decimal? CalculateCost(string modelName, int inputTokens, int outputTokens)
    {
        // Example pricing (should be configurable)
        var pricing = modelName.ToLowerInvariant() switch
        {
            var m when m.Contains("gpt-4") => (0.03m, 0.06m),
            var m when m.Contains("gpt-3.5") => (0.0015m, 0.002m),
            var m when m.Contains("claude-3-opus") => (0.015m, 0.075m),
            var m when m.Contains("claude-3-sonnet") => (0.003m, 0.015m),
            _ => default((decimal, decimal)?)
        };

        if (!pricing.HasValue) return null;

        return (inputTokens / 1000m * pricing.Value.Item1) +
               (outputTokens / 1000m * pricing.Value.Item2);
    }
}

/// <summary>
/// Options for LLM tracing
/// </summary>
public class LLMTracingOptions
{
    /// <summary>
    /// Whether to capture prompts in traces
    /// </summary>
    public bool CapturePrompts { get; set; } = true;

    /// <summary>
    /// Whether to capture responses in traces
    /// </summary>
    public bool CaptureResponses { get; set; } = true;

    /// <summary>
    /// Maximum response length to capture (0 = no limit)
    /// </summary>
    public int MaxResponseLength { get; set; } = 2000;
}
