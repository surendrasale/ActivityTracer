namespace Agent.SampleApi.Agent;

public sealed record ChatMessage(
    string Role,
    string Content,
    DateTimeOffset TimestampUtc
);

public sealed record RunRequest(
    string Message,
    string Feature = "agent",
    string? SessionId = null,
    string? UserId = null,
    string? TenantId = null,
    bool UseTool = false
);

public sealed record RunResponse(
    string SessionId,
    string Feature,
    string Response,
    int Iterations,
    IReadOnlyList<RetrievedDoc> RetrievedDocs
);

public sealed record EmbeddingResult(
    string Model,
    int Dimensions,
    float[] Vector
);

public sealed record RetrievedDoc(
    string DocumentId,
    string Title,
    string Snippet,
    double Score
);

public sealed record LlmResult(
    string Model,
    int InputTokens,
    int OutputTokens,
    string Text
);

public sealed record ToolCall(
    string Name,
    IReadOnlyDictionary<string, object?> Arguments
);

public sealed record ToolResult(
    string Name,
    string Output
);

