using System.Diagnostics;
using Agent.Observability;
using Agent.SampleApi.Agent;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Trace;

namespace Agent.SampleApi.Telemetry;

public sealed class TelemetryLlmClientDecorator : ILlmClient
{
    private readonly ILlmClient _inner;
    private readonly IAgentContextAccessor _ctxAccessor;
    private readonly ILogger<TelemetryLlmClientDecorator> _logger;

    public TelemetryLlmClientDecorator(ILlmClient inner, IAgentContextAccessor ctxAccessor, ILogger<TelemetryLlmClientDecorator> logger)
    {
        _inner = inner;
        _ctxAccessor = ctxAccessor;
        _logger = logger;
    }

    public async Task<LlmResult> GenerateAsync(string prompt, CancellationToken ct)
    {
        var ctx = _ctxAccessor.GetRequired();
        using var span = AgentTelemetry.StartSpan("agent.llm.generate", ctx, ActivityKind.Internal, new[]
        {
            new KeyValuePair<string, object?>(AgentTags.EventType, "llm.generate"),
        });

        var sw = Stopwatch.StartNew();
        try
        {
            var res = await _inner.GenerateAsync(prompt, ct);
            span?.SetTag(AgentTags.LlmModel, res.Model);
            span?.SetTag(AgentTags.LlmTokensInput, res.InputTokens);
            span?.SetTag(AgentTags.LlmTokensOutput, res.OutputTokens);
            span?.SetTag(AgentTags.Status, "success");

            _logger.LogInformation("{@event}", AgentLogEvent.Create(ctx,
                eventType: "llm.generate",
                status: "success",
                level: "info",
                durationMs: sw.Elapsed.TotalMilliseconds,
                response: new { res.Model, res.InputTokens, res.OutputTokens }));

            return res;
        }
        catch (Exception ex)
        {
            span?.SetTag(AgentTags.Status, "error");
            span?.AddException(ex);
            _logger.LogError(ex, "{@event}", AgentLogEvent.Create(ctx,
                eventType: "llm.generate",
                status: "error",
                level: "error",
                durationMs: sw.Elapsed.TotalMilliseconds,
                exception: ex));
            throw;
        }
    }
}

