using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Trace;

namespace Agent.Observability;

/// <summary>
/// Helper for instrumenting single operations consistently (span + structured log).
/// Useful for batch operations and reducing copy/paste in decorators.
/// </summary>
public static class AgentOperation
{
    public static async Task<T> TraceAsync<T>(
        string spanName,
        AgentContext ctx,
        string eventType,
        Func<Activity?, CancellationToken, Task<T>> operation,
        ILogger? logger = null,
        object? arguments = null,
        Func<T, object?>? responseProjection = null,
        IEnumerable<KeyValuePair<string, object?>>? tags = null,
        CancellationToken ct = default)
    {
        using var span = AgentTelemetry.StartSpan(spanName, ctx, ActivityKind.Internal, tags);
        span?.SetTag(AgentTags.EventType, eventType);

        var sw = Stopwatch.StartNew();
        try
        {
            logger?.LogInformation("{@event}", AgentLogEvent.Create(
                ctx,
                eventType: eventType,
                status: "in_progress",
                level: "info",
                arguments: arguments));

            var result = await operation(span, ct);

            span?.SetTag(AgentTags.Status, "success");
            logger?.LogInformation("{@event}", AgentLogEvent.Create(
                ctx,
                eventType: eventType,
                status: "success",
                level: "info",
                durationMs: sw.Elapsed.TotalMilliseconds,
                arguments: arguments,
                response: responseProjection is null ? null : responseProjection(result)));

            return result;
        }
        catch (Exception ex)
        {
            span?.SetTag(AgentTags.Status, "error");
            span?.AddException(ex);
            logger?.LogError(ex, "{@event}", AgentLogEvent.Create(
                ctx,
                eventType: eventType,
                status: "error",
                level: "error",
                durationMs: sw.Elapsed.TotalMilliseconds,
                arguments: arguments,
                exception: ex));
            throw;
        }
    }

    public static Task<IReadOnlyList<T>> TraceBatchAsync<T>(
        string spanName,
        AgentContext ctx,
        string eventType,
        int itemCount,
        Func<Activity?, CancellationToken, Task<IReadOnlyList<T>>> operation,
        ILogger? logger = null,
        object? arguments = null,
        CancellationToken ct = default)
    {
        return TraceAsync(
            spanName,
            ctx,
            eventType,
            operation,
            logger,
            arguments: arguments ?? new { itemCount },
            responseProjection: r => new { itemCount, resultCount = r.Count },
            tags: new[] { new KeyValuePair<string, object?>("agent.batch.count", itemCount) },
            ct: ct
        );
    }
}

