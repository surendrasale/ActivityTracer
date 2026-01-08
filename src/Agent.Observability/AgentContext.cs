namespace Agent.Observability;

/// <summary>
/// Per-request (or per agent-run) context that should be attached to every span/log.
/// In production, populate this from auth/session middleware.
/// </summary>
public sealed record AgentContext(
    string SessionId,
    string Feature,
    string? UserId = null,
    string? TenantId = null
);

