using System.Diagnostics;
using Agent.Observability;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Trace;

namespace Agent.SampleApi.Agent;

public sealed class AgentRunner : IAgentRunner
{
    private readonly IMemoryStore _memory;
    private readonly IEmbeddingService _embeddings;
    private readonly IKnowledgeBase _kb;
    private readonly ILlmClient _llm;
    private readonly IToolRunner _tools;
    private readonly IAgentContextAccessor _ctxAccessor;
    private readonly ILogger<AgentRunner> _logger;

    public AgentRunner(
        IMemoryStore memory,
        IEmbeddingService embeddings,
        IKnowledgeBase kb,
        ILlmClient llm,
        IToolRunner tools,
        IAgentContextAccessor ctxAccessor,
        ILogger<AgentRunner> logger)
    {
        _memory = memory;
        _embeddings = embeddings;
        _kb = kb;
        _llm = llm;
        _tools = tools;
        _ctxAccessor = ctxAccessor;
        _logger = logger;
    }

    public async Task<RunResponse> RunAsync(RunRequest request, CancellationToken ct)
    {
        var ctx = _ctxAccessor.GetRequired();

        using var run = AgentTelemetry.StartSpan("agent.run", ctx, ActivityKind.Internal, new[]
        {
            new KeyValuePair<string, object?>(AgentTags.EventType, "agent.process.start"),
            new KeyValuePair<string, object?>(AgentTags.Input, request.Message),
        });

        var sw = Stopwatch.StartNew();
        try
        {
            _logger.LogInformation("{@event}", AgentLogEvent.Create(ctx,
                eventType: "agent.process.start",
                status: "in_progress",
                level: "info",
                arguments: new { request.UseTool }));

            // 1) Memory: retrieve prior messages
            var prior = await _memory.GetMessagesAsync(ctx.SessionId, ct);

            // 2) Memory: append new user message
            var userMsg = new ChatMessage("user", request.Message, DateTimeOffset.UtcNow);
            await _memory.AppendAsync(ctx.SessionId, userMsg, ct);

            // 3) Query processing (standalone)
            var standaloneQuery = request.Message.Trim();
            AgentTelemetry.AddEvent("agent.query.prepared", ctx, new[]
            {
                new KeyValuePair<string, object?>(AgentTags.EventType, "query.processing"),
                new KeyValuePair<string, object?>(AgentTags.Input, standaloneQuery),
            });

            // 4) Embeddings
            var embed = await _embeddings.EmbedAsync(standaloneQuery, ct);

            // 5) Retrieval
            var docs = await _kb.RetrieveAsync(embed.Vector, topK: 3, ct);

            // 6) Optional tool flow (with iteration count)
            var iterations = 0;
            string? toolOutput = null;
            if (request.UseTool)
            {
                iterations = 1;
                using var toolSpan = AgentTelemetry.StartSpan("agent.tool.execute", ctx, ActivityKind.Internal, new[]
                {
                    new KeyValuePair<string, object?>(AgentTags.EventType, "tool.execution"),
                    new KeyValuePair<string, object?>(AgentTags.ToolIteration, iterations),
                    new KeyValuePair<string, object?>(AgentTags.ToolName, "weather.lookup"),
                });

                // "Thinking" phase (represented as an event)
                AgentTelemetry.AddEvent("agent.tool.think", ctx, new[]
                {
                    new KeyValuePair<string, object?>(AgentTags.EventType, "tool.thinking"),
                    new KeyValuePair<string, object?>("agent.reasoning.summary", "User asked for weather; selecting weather.lookup tool."),
                });

                var call = new ToolCall("weather.lookup", new Dictionary<string, object?> { ["city"] = "Bengaluru" });
                var toolRes = await _tools.RunAsync(call, ct);
                toolOutput = toolRes.Output;
                toolSpan?.SetTag(AgentTags.ToolResult, toolOutput);
                toolSpan?.SetTag(AgentTags.Status, "success");
            }

            // 7) LLM generation (prompt includes memory + docs + optional tool output)
            var prompt = BuildPrompt(prior, request.Message, docs, toolOutput);
            var llm = await _llm.GenerateAsync(prompt, ct);

            // 8) Memory: append assistant message
            await _memory.AppendAsync(ctx.SessionId, new ChatMessage("assistant", llm.Text, DateTimeOffset.UtcNow), ct);

            run?.SetTag(AgentTags.Status, "success");
            _logger.LogInformation("{@event}", AgentLogEvent.Create(ctx,
                eventType: "agent.process.end",
                status: "success",
                level: "info",
                durationMs: sw.Elapsed.TotalMilliseconds,
                response: new { llm.Model, llm.InputTokens, llm.OutputTokens, iterations }));

            return new RunResponse(
                SessionId: ctx.SessionId,
                Feature: ctx.Feature,
                Response: llm.Text,
                Iterations: iterations,
                RetrievedDocs: docs
            );
        }
        catch (Exception ex)
        {
            run?.SetTag(AgentTags.Status, "error");
            run?.AddException(ex);

            _logger.LogError(ex, "{@event}", AgentLogEvent.Create(ctx,
                eventType: "agent.process.end",
                status: "error",
                level: "error",
                durationMs: sw.Elapsed.TotalMilliseconds,
                message: "Agent run failed.",
                exception: ex));
            throw;
        }
    }

    private static string BuildPrompt(
        IReadOnlyList<ChatMessage> prior,
        string userMessage,
        IReadOnlyList<RetrievedDoc> docs,
        string? toolOutput)
    {
        var history = string.Join("\n", prior.TakeLast(6).Select(m => $"{m.Role}: {m.Content}"));
        var ctx = string.Join("\n", docs.Select(d => $"- ({d.Score:0.00}) {d.Title}: {d.Snippet}"));
        var tool = toolOutput is null ? "" : $"\n\nTool output:\n{toolOutput}";

        return $"""
You are an AI agent.

Conversation history:
{history}

User: {userMessage}

Retrieved context:
{ctx}
{tool}
""";
    }
}

