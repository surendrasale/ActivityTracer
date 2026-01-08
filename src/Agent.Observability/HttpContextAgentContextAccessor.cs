using Microsoft.AspNetCore.Http;

namespace Agent.Observability;

public sealed class HttpContextAgentContextAccessor : IAgentContextAccessor
{
    private readonly IHttpContextAccessor _http;

    public HttpContextAgentContextAccessor(IHttpContextAccessor http)
    {
        _http = http;
    }

    public bool TryGet(out AgentContext context)
    {
        var items = _http.HttpContext?.Items;
        if (items is not null &&
            items.TryGetValue(CorrelationMiddleware.HttpContextItemKey, out var value) &&
            value is AgentContext ctx)
        {
            context = ctx;
            return true;
        }

        context = default!;
        return false;
    }

    public AgentContext GetRequired()
    {
        if (TryGet(out var ctx)) return ctx;
        throw new InvalidOperationException("No AgentContext is available. Ensure CorrelationMiddleware is registered and executed.");
    }
}

