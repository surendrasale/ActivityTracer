using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Agent.Observability;

/// <summary>
/// Ensures session/user/feature correlation is present for every request,
/// and pushes these fields into the logging scope + current Activity tags.
/// </summary>
public sealed class CorrelationMiddleware : IMiddleware
{
    public const string HttpContextItemKey = "agent.context";

    public const string SessionHeader = "x-session-id";
    public const string UserHeader = "x-user-id";
    public const string TenantHeader = "x-tenant-id";
    public const string FeatureHeader = "x-feature";

    private readonly ILogger<CorrelationMiddleware> _logger;

    public CorrelationMiddleware(ILogger<CorrelationMiddleware> logger)
    {
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var sessionId = context.Request.Headers.TryGetValue(SessionHeader, out var sid) && !string.IsNullOrWhiteSpace(sid)
            ? sid.ToString()
            : Guid.NewGuid().ToString("n");

        var userId = context.Request.Headers.TryGetValue(UserHeader, out var uid) && !string.IsNullOrWhiteSpace(uid)
            ? uid.ToString()
            : null;

        var tenantId = context.Request.Headers.TryGetValue(TenantHeader, out var tid) && !string.IsNullOrWhiteSpace(tid)
            ? tid.ToString()
            : null;

        var feature = context.Request.Headers.TryGetValue(FeatureHeader, out var f) && !string.IsNullOrWhiteSpace(f)
            ? f.ToString()
            : "agent";

        context.Items[HttpContextItemKey] = new AgentContext(
            SessionId: sessionId,
            Feature: feature,
            UserId: userId,
            TenantId: tenantId
        );

        // Echo back (helpful for clients).
        context.Response.Headers[SessionHeader] = sessionId;

        // Attach to current request span (created by AspNetCore instrumentation).
        Activity.Current?.SetTag(AgentTags.SessionId, sessionId);
        Activity.Current?.SetTag(AgentTags.Feature, feature);
        if (!string.IsNullOrWhiteSpace(userId)) Activity.Current?.SetTag(AgentTags.UserId, userId);
        if (!string.IsNullOrWhiteSpace(tenantId)) Activity.Current?.SetTag(AgentTags.TenantId, tenantId);

        using (_logger.BeginScope(new Dictionary<string, object?>
               {
                   [AgentTags.SessionId] = sessionId,
                   [AgentTags.Feature] = feature,
                   [AgentTags.UserId] = userId,
                   [AgentTags.TenantId] = tenantId,
               }))
        {
            await next(context);
        }
    }
}

