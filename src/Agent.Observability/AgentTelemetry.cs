using System.Diagnostics;

namespace Agent.Observability;

/// <summary>
/// Shared ActivitySource for all agent/copilot spans.
/// </summary>
public static class AgentTelemetry
{
    public const string ActivitySourceName = "AgentSystem.Agent";

    public static readonly ActivitySource ActivitySource = new(ActivitySourceName);

    public static Activity? StartSpan(
        string spanName,
        AgentContext ctx,
        ActivityKind kind = ActivityKind.Internal,
        IEnumerable<KeyValuePair<string, object?>>? tags = null)
    {
        var activity = ActivitySource.StartActivity(spanName, kind);
        if (activity is null) return null;

        activity.SetTag(AgentTags.SessionId, ctx.SessionId);
        activity.SetTag(AgentTags.Feature, ctx.Feature);
        if (!string.IsNullOrWhiteSpace(ctx.UserId)) activity.SetTag(AgentTags.UserId, ctx.UserId);
        if (!string.IsNullOrWhiteSpace(ctx.TenantId)) activity.SetTag(AgentTags.TenantId, ctx.TenantId);

        if (tags is not null)
        {
            foreach (var (k, v) in tags) activity.SetTag(k, v);
        }

        return activity;
    }

    public static void AddEvent(
        string name,
        AgentContext ctx,
        IEnumerable<KeyValuePair<string, object?>>? tags = null)
    {
        var current = Activity.Current;
        if (current is null) return;

        var collection = new ActivityTagsCollection
        {
            { AgentTags.SessionId, ctx.SessionId },
            { AgentTags.Feature, ctx.Feature },
        };

        if (!string.IsNullOrWhiteSpace(ctx.UserId)) collection.Add(AgentTags.UserId, ctx.UserId);
        if (!string.IsNullOrWhiteSpace(ctx.TenantId)) collection.Add(AgentTags.TenantId, ctx.TenantId);
        if (tags is not null)
        {
            foreach (var (k, v) in tags) collection.Add(k, v);
        }

        current.AddEvent(new ActivityEvent(name, tags: collection));
    }
}

