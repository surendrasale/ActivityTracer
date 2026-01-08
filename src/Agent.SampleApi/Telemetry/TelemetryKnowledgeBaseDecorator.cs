using System.Diagnostics;
using Agent.Observability;
using Agent.SampleApi.Agent;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Trace;

namespace Agent.SampleApi.Telemetry;

public sealed class TelemetryKnowledgeBaseDecorator : IKnowledgeBase
{
    private readonly IKnowledgeBase _inner;
    private readonly IAgentContextAccessor _ctxAccessor;
    private readonly ILogger<TelemetryKnowledgeBaseDecorator> _logger;

    public TelemetryKnowledgeBaseDecorator(IKnowledgeBase inner, IAgentContextAccessor ctxAccessor, ILogger<TelemetryKnowledgeBaseDecorator> logger)
    {
        _inner = inner;
        _ctxAccessor = ctxAccessor;
        _logger = logger;
    }

    public async Task<IReadOnlyList<RetrievedDoc>> RetrieveAsync(float[] embedding, int topK, CancellationToken ct)
    {
        var ctx = _ctxAccessor.GetRequired();
        using var span = AgentTelemetry.StartSpan("agent.kb.retrieve", ctx, ActivityKind.Internal, new[]
        {
            new KeyValuePair<string, object?>(AgentTags.EventType, "kb.retrieve"),
            new KeyValuePair<string, object?>(AgentTags.RetrievalTopK, topK),
        });

        var sw = Stopwatch.StartNew();
        try
        {
            var docs = await _inner.RetrieveAsync(embedding, topK, ct);
            span?.SetTag(AgentTags.RetrievalRetrievedCount, docs.Count);
            span?.SetTag(AgentTags.RetrievalScores, string.Join(",", docs.Select(d => d.Score.ToString("0.000"))));
            span?.SetTag(AgentTags.Status, "success");

            _logger.LogInformation("{@event}", AgentLogEvent.Create(ctx,
                eventType: "kb.retrieve",
                status: "success",
                level: "info",
                durationMs: sw.Elapsed.TotalMilliseconds,
                response: new { topK, retrieved = docs.Count, scores = docs.Select(d => d.Score).ToArray() }));

            return docs;
        }
        catch (Exception ex)
        {
            span?.SetTag(AgentTags.Status, "error");
            span?.AddException(ex);
            _logger.LogError(ex, "{@event}", AgentLogEvent.Create(ctx,
                eventType: "kb.retrieve",
                status: "error",
                level: "error",
                durationMs: sw.Elapsed.TotalMilliseconds,
                exception: ex));
            throw;
        }
    }
}

