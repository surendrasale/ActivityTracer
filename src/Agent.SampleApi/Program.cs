using System.Diagnostics;
using Agent.Observability;
using Agent.SampleApi.Agent;
using Agent.SampleApi.Telemetry;

var builder = WebApplication.CreateBuilder(args);

builder.AddAgentObservability();

// Add services to the container.
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Core agent services (your real app will register real implementations).
builder.Services.AddSingleton<IMemoryStore, InMemoryMemoryStore>();
builder.Services.AddSingleton<IEmbeddingService, FakeEmbeddingService>();
builder.Services.AddSingleton<IKnowledgeBase, FakeKnowledgeBase>();
builder.Services.AddSingleton<ILlmClient, FakeLlmClient>();
builder.Services.AddSingleton<IToolRunner, FakeToolRunner>();
builder.Services.AddScoped<IAgentRunner, AgentRunner>();

// Decorate without changing call sites.
builder.Services.Decorate<IMemoryStore>((sp, inner) =>
    new TelemetryMemoryStoreDecorator(inner, sp.GetRequiredService<IAgentContextAccessor>(), sp.GetRequiredService<ILogger<TelemetryMemoryStoreDecorator>>()));
builder.Services.Decorate<IEmbeddingService>((sp, inner) =>
    new TelemetryEmbeddingServiceDecorator(inner, sp.GetRequiredService<IAgentContextAccessor>(), sp.GetRequiredService<ILogger<TelemetryEmbeddingServiceDecorator>>()));
builder.Services.Decorate<IKnowledgeBase>((sp, inner) =>
    new TelemetryKnowledgeBaseDecorator(inner, sp.GetRequiredService<IAgentContextAccessor>(), sp.GetRequiredService<ILogger<TelemetryKnowledgeBaseDecorator>>()));
builder.Services.Decorate<ILlmClient>((sp, inner) =>
    new TelemetryLlmClientDecorator(inner, sp.GetRequiredService<IAgentContextAccessor>(), sp.GetRequiredService<ILogger<TelemetryLlmClientDecorator>>()));
builder.Services.Decorate<IToolRunner>((sp, inner) =>
    new TelemetryToolRunnerDecorator(inner, sp.GetRequiredService<IAgentContextAccessor>(), sp.GetRequiredService<ILogger<TelemetryToolRunnerDecorator>>()));

var app = builder.Build();

app.UseAgentObservability();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapPost("/agent/run", async (
        RunRequest request,
        HttpContext http,
        IAgentRunner runner,
        CancellationToken ct) =>
    {
        // Allow session/user/feature to come from body or headers.
        var sessionId = !string.IsNullOrWhiteSpace(request.SessionId)
            ? request.SessionId!
            : (http.Request.Headers.TryGetValue(CorrelationMiddleware.SessionHeader, out var sid) ? sid.ToString() : Guid.NewGuid().ToString("n"));

        var feature = !string.IsNullOrWhiteSpace(request.Feature)
            ? request.Feature
            : (http.Request.Headers.TryGetValue(CorrelationMiddleware.FeatureHeader, out var f) ? f.ToString() : "agent");

        var userId = !string.IsNullOrWhiteSpace(request.UserId)
            ? request.UserId
            : (http.Request.Headers.TryGetValue(CorrelationMiddleware.UserHeader, out var uid) ? uid.ToString() : null);

        var tenantId = !string.IsNullOrWhiteSpace(request.TenantId)
            ? request.TenantId
            : (http.Request.Headers.TryGetValue(CorrelationMiddleware.TenantHeader, out var tid) ? tid.ToString() : null);

        var ctx = new AgentContext(sessionId, feature, userId, tenantId);
        http.Items[CorrelationMiddleware.HttpContextItemKey] = ctx;

        // Keep current server span tags in sync.
        Activity.Current?.SetTag(AgentTags.SessionId, ctx.SessionId);
        Activity.Current?.SetTag(AgentTags.Feature, ctx.Feature);
        if (!string.IsNullOrWhiteSpace(ctx.UserId)) Activity.Current?.SetTag(AgentTags.UserId, ctx.UserId);
        if (!string.IsNullOrWhiteSpace(ctx.TenantId)) Activity.Current?.SetTag(AgentTags.TenantId, ctx.TenantId);

        http.Response.Headers[CorrelationMiddleware.SessionHeader] = ctx.SessionId;

        return await runner.RunAsync(request with { SessionId = ctx.SessionId, Feature = ctx.Feature, UserId = ctx.UserId, TenantId = ctx.TenantId }, ct);
    })
    .WithName("AgentRun")
    .WithOpenApi();

app.Run();
