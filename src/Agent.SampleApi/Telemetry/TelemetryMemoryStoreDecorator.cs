using System.Diagnostics;
using Agent.Observability;
using Agent.SampleApi.Agent;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Trace;

namespace Agent.SampleApi.Telemetry;

public sealed class TelemetryMemoryStoreDecorator : IMemoryStore
{
    private readonly IMemoryStore _inner;
    private readonly IAgentContextAccessor _ctxAccessor;
    private readonly ILogger<TelemetryMemoryStoreDecorator> _logger;

    public TelemetryMemoryStoreDecorator(IMemoryStore inner, IAgentContextAccessor ctxAccessor, ILogger<TelemetryMemoryStoreDecorator> logger)
    {
        _inner = inner;
        _ctxAccessor = ctxAccessor;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ChatMessage>> GetMessagesAsync(string sessionId, CancellationToken ct)
    {
        var ctx = _ctxAccessor.GetRequired();
        using var span = AgentTelemetry.StartSpan("agent.memory.get", ctx, ActivityKind.Internal, new[]
        {
            new KeyValuePair<string, object?>(AgentTags.EventType, "memory.retrieve"),
            new KeyValuePair<string, object?>(AgentTags.DbSystem, "inmemory"),
            new KeyValuePair<string, object?>(AgentTags.DbOperation, "select"),
        });

        var sw = Stopwatch.StartNew();
        try
        {
            var messages = await _inner.GetMessagesAsync(sessionId, ct);
            span?.SetTag(AgentTags.Status, "success");
            span?.SetTag("agent.memory.count", messages.Count);

            _logger.LogInformation("{@event}", AgentLogEvent.Create(ctx,
                eventType: "memory.retrieve",
                status: "success",
                level: "info",
                durationMs: sw.Elapsed.TotalMilliseconds,
                response: new { count = messages.Count }));

            return messages;
        }
        catch (Exception ex)
        {
            span?.SetTag(AgentTags.Status, "error");
            span?.AddException(ex);
            _logger.LogError(ex, "{@event}", AgentLogEvent.Create(ctx,
                eventType: "memory.retrieve",
                status: "error",
                level: "error",
                durationMs: sw.Elapsed.TotalMilliseconds,
                exception: ex));
            throw;
        }
    }

    public async Task AppendAsync(string sessionId, ChatMessage message, CancellationToken ct)
    {
        var ctx = _ctxAccessor.GetRequired();
        using var span = AgentTelemetry.StartSpan("agent.memory.append", ctx, ActivityKind.Internal, new[]
        {
            new KeyValuePair<string, object?>(AgentTags.EventType, "memory.append"),
            new KeyValuePair<string, object?>(AgentTags.DbSystem, "inmemory"),
            new KeyValuePair<string, object?>(AgentTags.DbOperation, "insert"),
        });

        var sw = Stopwatch.StartNew();
        try
        {
            await _inner.AppendAsync(sessionId, message, ct);
            span?.SetTag(AgentTags.Status, "success");

            _logger.LogInformation("{@event}", AgentLogEvent.Create(ctx,
                eventType: "memory.append",
                status: "success",
                level: "info",
                durationMs: sw.Elapsed.TotalMilliseconds,
                arguments: new { message.Role, content_len = message.Content.Length }));
        }
        catch (Exception ex)
        {
            span?.SetTag(AgentTags.Status, "error");
            span?.AddException(ex);
            _logger.LogError(ex, "{@event}", AgentLogEvent.Create(ctx,
                eventType: "memory.append",
                status: "error",
                level: "error",
                durationMs: sw.Elapsed.TotalMilliseconds,
                exception: ex));
            throw;
        }
    }
}

