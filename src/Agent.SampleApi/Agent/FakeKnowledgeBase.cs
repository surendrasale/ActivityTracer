namespace Agent.SampleApi.Agent;

public sealed class FakeKnowledgeBase : IKnowledgeBase
{
    private static readonly RetrievedDoc[] Docs =
    [
        new("doc-1", "Session IDs and Tracing", "Use consistent session IDs and W3C tracecontext.", 0.92),
        new("doc-2", "OpenTelemetry in .NET", "AddAspNetCoreInstrumentation + AddSource for custom spans.", 0.88),
        new("doc-3", "RAG Retrieval", "Record topK, retrieved_count, and relevance scores.", 0.81),
        new("doc-4", "Tool Calls", "Trace tool selection + arguments + outputs (redacted).", 0.75),
    ];

    public async Task<IReadOnlyList<RetrievedDoc>> RetrieveAsync(float[] embedding, int topK, CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(15), ct);
        // Dummy scoring: rotate based on embedding[0].
        var shift = (int)(Math.Abs(embedding[0]) * 10) % Docs.Length;
        var ordered = Docs.Skip(shift).Concat(Docs.Take(shift)).Take(Math.Clamp(topK, 1, Docs.Length)).ToList();
        return ordered;
    }
}

