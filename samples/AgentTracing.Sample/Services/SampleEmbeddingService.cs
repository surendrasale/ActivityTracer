using AgentTracing.Decorators.ServiceDecorators;

namespace AgentTracing.Sample.Services;

/// <summary>
/// Sample embedding service implementation for demonstration
/// </summary>
public class SampleEmbeddingService : IEmbeddingService
{
    private readonly ILogger<SampleEmbeddingService> _logger;
    private const int EmbeddingDimensions = 1536;

    public SampleEmbeddingService(ILogger<SampleEmbeddingService> logger)
    {
        _logger = logger;
    }

    public async Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Generating embedding for text of length {Length}", text.Length);

        // Simulate embedding generation time
        await Task.Delay(Random.Shared.Next(50, 200), cancellationToken);

        // Generate a deterministic pseudo-random embedding based on text hash
        return GeneratePseudoEmbedding(text);
    }

    public async Task<IReadOnlyList<float[]>> GenerateEmbeddingsBatchAsync(
        IReadOnlyList<string> texts,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Generating embeddings for batch of {Count} texts", texts.Count);

        // Simulate batch processing time
        await Task.Delay(Random.Shared.Next(100, 500), cancellationToken);

        return texts.Select(GeneratePseudoEmbedding).ToList();
    }

    private static float[] GeneratePseudoEmbedding(string text)
    {
        var embedding = new float[EmbeddingDimensions];
        var hash = text.GetHashCode();
        var random = new Random(hash);

        for (int i = 0; i < EmbeddingDimensions; i++)
        {
            embedding[i] = (float)(random.NextDouble() * 2 - 1);
        }

        // Normalize the embedding
        var magnitude = MathF.Sqrt(embedding.Sum(x => x * x));
        for (int i = 0; i < embedding.Length; i++)
        {
            embedding[i] /= magnitude;
        }

        return embedding;
    }
}
