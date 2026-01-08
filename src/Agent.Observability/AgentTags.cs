namespace Agent.Observability;

/// <summary>
/// Standard tag keys for agent/copilot telemetry.
/// Keep these stable for analytics (dashboards/queries).
/// </summary>
public static class AgentTags
{
    public const string SessionId = "agent.session.id";
    public const string Feature = "agent.feature"; // "agent" | "copilot"
    public const string UserId = "enduser.id";
    public const string TenantId = "tenant.id";

    public const string EventType = "agent.event.type";
    public const string Status = "agent.status"; // "success" | "error" | "in_progress"

    public const string Input = "agent.input"; // be careful with PII; prefer redaction
    public const string Output = "agent.output"; // be careful with PII; prefer redaction

    public const string DbSystem = "db.system";
    public const string DbOperation = "db.operation";
    public const string DbStatement = "db.statement";

    public const string EmbeddingModel = "agent.embedding.model";
    public const string EmbeddingDimensions = "agent.embedding.dimensions";

    public const string RetrievalTopK = "agent.retrieval.top_k";
    public const string RetrievalRetrievedCount = "agent.retrieval.retrieved_count";
    public const string RetrievalScores = "agent.retrieval.scores";

    public const string LlmModel = "agent.llm.model";
    public const string LlmTokensInput = "agent.llm.tokens.input";
    public const string LlmTokensOutput = "agent.llm.tokens.output";

    public const string ToolName = "agent.tool.name";
    public const string ToolArguments = "agent.tool.arguments"; // be careful with PII/secrets
    public const string ToolResult = "agent.tool.result"; // be careful with PII
    public const string ToolIteration = "agent.tool.iteration";
}

