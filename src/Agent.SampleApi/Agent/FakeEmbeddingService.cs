namespace Agent.SampleApi.Agent;

public sealed class FakeEmbeddingService : IEmbeddingService
{
    public async Task<EmbeddingResult> EmbedAsync(string text, CancellationToken ct)
    {
        // Simulate compute time.
        await Task.Delay(TimeSpan.FromMilliseconds(20), ct);

        const int dims = 8;
        var vec = new float[dims];
        for (var i = 0; i < dims; i++)
        {
            vec[i] = (float)((text.GetHashCode() + i) % 997) / 997f;
        }

        return new EmbeddingResult(
            Model: "fake-embeddings-001",
            Dimensions: dims,
            Vector: vec
        );
    }
}

