using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;
using Microsoft.Extensions.Logging;

namespace AgentTracing.Decorators.ServiceDecorators;

/// <summary>
/// Interface for embedding services that can be decorated with tracing
/// </summary>
public interface IEmbeddingService
{
    Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<float[]>> GenerateEmbeddingsBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default);
}

/// <summary>
/// Decorator that adds tracing to embedding services
/// </summary>
public class TracedEmbeddingService : IEmbeddingService
{
    private readonly IEmbeddingService _inner;
    private readonly IAgentTracer _tracer;
    private readonly ILogger<TracedEmbeddingService> _logger;
    private readonly EmbeddingTracingOptions _options;

    public TracedEmbeddingService(
        IEmbeddingService inner,
        IAgentTracer tracer,
        ILogger<TracedEmbeddingService> logger,
        EmbeddingTracingOptions? options = null)
    {
        _inner = inner;
        _tracer = tracer;
        _logger = logger;
        _options = options ?? new EmbeddingTracingOptions();
    }

    public async Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken = default)
    {
        var info = new EmbeddingOperationInfo
        {
            ModelName = _options.ModelName,
            Provider = _options.Provider,
            Dimensions = _options.Dimensions,
            TextCount = 1,
            TotalCharacters = text.Length,
            IsBatchOperation = false
        };

        if (_options.CaptureInputText)
        {
            info.InputText = text.Length > _options.MaxInputLength
                ? text[.._options.MaxInputLength] + "..."
                : text;
        }

        using var scope = _tracer.RecordEmbeddingOperation(info);

        try
        {
            var startTime = DateTimeOffset.UtcNow;
            var embedding = await _inner.GenerateEmbeddingAsync(text, cancellationToken);
            var endTime = DateTimeOffset.UtcNow;

            var processingTime = (long)(endTime - startTime).TotalMilliseconds;
            scope.AddMetric("embedding.processing_time_ms", processingTime);
            scope.AddMetric("embedding.dimensions", embedding.Length);

            // Estimate tokens (rough approximation)
            var estimatedTokens = text.Length / 4;
            scope.AddMetric("embedding.estimated_tokens", estimatedTokens);

            scope.SetResponse(new
            {
                dimensions = embedding.Length,
                processingTimeMs = processingTime,
                // Include first few values as sample
                sample = embedding.Take(5).ToArray()
            });

            scope.Complete();
            return embedding;
        }
        catch (Exception ex)
        {
            scope.Fail(ex);
            _logger.LogError(ex, "Embedding generation failed");
            throw;
        }
    }

    public async Task<IReadOnlyList<float[]>> GenerateEmbeddingsBatchAsync(
        IReadOnlyList<string> texts,
        CancellationToken cancellationToken = default)
    {
        var info = new EmbeddingOperationInfo
        {
            ModelName = _options.ModelName,
            Provider = _options.Provider,
            Dimensions = _options.Dimensions,
            TextCount = texts.Count,
            TotalCharacters = texts.Sum(t => t.Length),
            IsBatchOperation = true,
            BatchSize = texts.Count
        };

        if (_options.CaptureInputText)
        {
            info.InputTexts = texts.Select(t =>
                t.Length > _options.MaxInputLength ? t[.._options.MaxInputLength] + "..." : t
            ).ToList();
        }

        using var scope = _tracer.RecordEmbeddingOperation(info);

        try
        {
            var startTime = DateTimeOffset.UtcNow;
            var embeddings = await _inner.GenerateEmbeddingsBatchAsync(texts, cancellationToken);
            var endTime = DateTimeOffset.UtcNow;

            var processingTime = (long)(endTime - startTime).TotalMilliseconds;
            scope.AddMetric("embedding.processing_time_ms", processingTime);
            scope.AddMetric("embedding.batch_size", texts.Count);
            scope.AddMetric("embedding.avg_time_per_text_ms", processingTime / (double)texts.Count);

            if (embeddings.Any())
            {
                scope.AddMetric("embedding.dimensions", embeddings[0].Length);
            }

            scope.SetResponse(new
            {
                count = embeddings.Count,
                dimensions = embeddings.FirstOrDefault()?.Length ?? 0,
                processingTimeMs = processingTime
            });

            scope.Complete();
            return embeddings;
        }
        catch (Exception ex)
        {
            scope.Fail(ex);
            _logger.LogError(ex, "Batch embedding generation failed for {Count} texts", texts.Count);
            throw;
        }
    }
}

/// <summary>
/// Options for embedding tracing
/// </summary>
public class EmbeddingTracingOptions
{
    public string ModelName { get; set; } = "text-embedding-ada-002";
    public string Provider { get; set; } = "OpenAI";
    public int Dimensions { get; set; } = 1536;
    public bool CaptureInputText { get; set; } = false;
    public int MaxInputLength { get; set; } = 500;
}
