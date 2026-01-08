using System.Diagnostics;
using Agent.Observability;
using Agent.SampleApi.Agent;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Trace;

namespace Agent.SampleApi.Telemetry;

public sealed class TelemetryEmbeddingServiceDecorator : IEmbeddingService
{
    private readonly IEmbeddingService _inner;
    private readonly IAgentContextAccessor _ctxAccessor;
    private readonly ILogger<TelemetryEmbeddingServiceDecorator> _logger;

    public TelemetryEmbeddingServiceDecorator(IEmbeddingService inner, IAgentContextAccessor ctxAccessor, ILogger<TelemetryEmbeddingServiceDecorator> logger)
    {
        _inner = inner;
        _ctxAccessor = ctxAccessor;
        _logger = logger;
    }

    public async Task<EmbeddingResult> EmbedAsync(string text, CancellationToken ct)
    {
        var ctx = _ctxAccessor.GetRequired();
        using var span = AgentTelemetry.StartSpan("agent.embeddings.generate", ctx, ActivityKind.Internal, new[]
        {
            new KeyValuePair<string, object?>(AgentTags.EventType, "embeddings.generate"),
            new KeyValuePair<string, object?>(AgentTags.Input, text),
        });

        var sw = Stopwatch.StartNew();
        try
        {
            var res = await _inner.EmbedAsync(text, ct);
            span?.SetTag(AgentTags.EmbeddingModel, res.Model);
            span?.SetTag(AgentTags.EmbeddingDimensions, res.Dimensions);
            span?.SetTag(AgentTags.Status, "success");

            _logger.LogInformation("{@event}", AgentLogEvent.Create(ctx,
                eventType: "embeddings.generate",
                status: "success",
                level: "info",
                durationMs: sw.Elapsed.TotalMilliseconds,
                response: new { res.Model, res.Dimensions }));

            return res;
        }
        catch (Exception ex)
        {
            span?.SetTag(AgentTags.Status, "error");
            span?.AddException(ex);
            _logger.LogError(ex, "{@event}", AgentLogEvent.Create(ctx,
                eventType: "embeddings.generate",
                status: "error",
                level: "error",
                durationMs: sw.Elapsed.TotalMilliseconds,
                exception: ex));
            throw;
        }
    }
}

