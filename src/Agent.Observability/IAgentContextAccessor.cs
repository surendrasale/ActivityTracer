namespace Agent.Observability;

/// <summary>
/// Provides access to the current agent context (session/user/feature) for logging/tracing.
/// </summary>
public interface IAgentContextAccessor
{
    bool TryGet(out AgentContext context);
    AgentContext GetRequired();
}

