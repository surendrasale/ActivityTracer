using System.Diagnostics;
using Agent.Observability;
using Agent.SampleApi.Agent;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Trace;

namespace Agent.SampleApi.Telemetry;

public sealed class TelemetryToolRunnerDecorator : IToolRunner
{
    private readonly IToolRunner _inner;
    private readonly IAgentContextAccessor _ctxAccessor;
    private readonly ILogger<TelemetryToolRunnerDecorator> _logger;

    public TelemetryToolRunnerDecorator(IToolRunner inner, IAgentContextAccessor ctxAccessor, ILogger<TelemetryToolRunnerDecorator> logger)
    {
        _inner = inner;
        _ctxAccessor = ctxAccessor;
        _logger = logger;
    }

    public async Task<ToolResult> RunAsync(ToolCall call, CancellationToken ct)
    {
        var ctx = _ctxAccessor.GetRequired();
        using var span = AgentTelemetry.StartSpan("agent.tool.call", ctx, ActivityKind.Internal, new[]
        {
            new KeyValuePair<string, object?>(AgentTags.EventType, "tool.call"),
            new KeyValuePair<string, object?>(AgentTags.ToolName, call.Name),
        });

        var sw = Stopwatch.StartNew();
        try
        {
            // Note: arguments may contain secrets/PII; in production, redact.
            span?.SetTag(AgentTags.ToolArguments, call.Arguments);
            _logger.LogInformation("{@event}", AgentLogEvent.Create(ctx,
                eventType: "tool.call",
                status: "in_progress",
                level: "info",
                arguments: new { call.Name, call.Arguments }));

            var res = await _inner.RunAsync(call, ct);
            span?.SetTag(AgentTags.Status, "success");
            span?.SetTag(AgentTags.ToolResult, res.Output);

            _logger.LogInformation("{@event}", AgentLogEvent.Create(ctx,
                eventType: "tool.result",
                status: "success",
                level: "info",
                durationMs: sw.Elapsed.TotalMilliseconds,
                response: new { res.Name, res.Output }));

            return res;
        }
        catch (Exception ex)
        {
            span?.SetTag(AgentTags.Status, "error");
            span?.AddException(ex);
            _logger.LogError(ex, "{@event}", AgentLogEvent.Create(ctx,
                eventType: "tool.call",
                status: "error",
                level: "error",
                durationMs: sw.Elapsed.TotalMilliseconds,
                exception: ex));
            throw;
        }
    }
}

