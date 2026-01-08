namespace Agent.SampleApi.Agent;

public interface IMemoryStore
{
    Task<IReadOnlyList<ChatMessage>> GetMessagesAsync(string sessionId, CancellationToken ct);
    Task AppendAsync(string sessionId, ChatMessage message, CancellationToken ct);
}

public interface IEmbeddingService
{
    Task<EmbeddingResult> EmbedAsync(string text, CancellationToken ct);
}

public interface IKnowledgeBase
{
    Task<IReadOnlyList<RetrievedDoc>> RetrieveAsync(float[] embedding, int topK, CancellationToken ct);
}

public interface ILlmClient
{
    Task<LlmResult> GenerateAsync(string prompt, CancellationToken ct);
}

public interface IToolRunner
{
    Task<ToolResult> RunAsync(ToolCall call, CancellationToken ct);
}

public interface IAgentRunner
{
    Task<RunResponse> RunAsync(RunRequest request, CancellationToken ct);
}

