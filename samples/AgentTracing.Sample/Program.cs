using AgentTracing.AspNetCore.Extensions;
using AgentTracing.AspNetCore.Middleware;
using AgentTracing.Core.Abstractions;
using AgentTracing.Decorators;
using AgentTracing.Decorators.ServiceDecorators;
using AgentTracing.OpenTelemetry;
using AgentTracing.Sample.Services;
using AgentTracing.Storage;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Agent Tracing Sample API", Version = "v1" });
});

// ============================================
// Configure Agent Tracing Infrastructure
// ============================================

// Option 1: Using the fluent builder
builder.Services.AddAgentTracingInfrastructure(tracing =>
{
    tracing
        // Configure core options
        .ConfigureOptions(options =>
        {
            options.ServiceName = "AgentTracing.Sample";
            options.ServiceVersion = "1.0.0";
            options.Environment = builder.Environment.EnvironmentName;
            options.IsEnabled = true;
            
            // Sampling configuration for production
            options.Sampling.IsEnabled = false; // Disable for demo
            options.Sampling.SamplingRate = 1.0; // 100% sampling
            options.Sampling.AlwaysSampleErrors = true;
            
            // Privacy settings
            options.Privacy.AnonymizeUserData = false;
            options.Privacy.IncludeContentInLogs = true;
            options.Privacy.MaxContentLength = 5000;
            
            // Export configuration
            options.Export.ExportToConsole = true;
            options.Export.ExportToOtlp = false; // Enable if you have OTLP collector
            // options.Export.OtlpEndpoint = "http://localhost:4317";
            
            // Global tags
            options.GlobalTags["environment"] = builder.Environment.EnvironmentName;
            options.GlobalTags["service"] = "AgentTracing.Sample";
        })
        
        // Configure middleware
        .ConfigureMiddleware(options =>
        {
            options.OnlyTraceAgentPaths = false;
            options.CaptureRequestBody = true;
            options.CaptureResponse = false;
            options.ExcludedPaths.Add("/swagger");
        })
        
        // Add OpenTelemetry (optional - for distributed tracing)
        .AddOpenTelemetry()
        
        // Add console sink for development
        .AddConsoleSink(structured: false)
        
        // Use in-memory storage for demo (use PostgreSQL in production)
        .UseInMemoryStorage()
        
        // Add core services
        .AddCoreServices();
});

// ============================================
// Register Sample Services with Tracing
// ============================================

// Register the sample services (these would be your actual implementations)
builder.Services.AddScoped<SampleLLMService>();
builder.Services.AddScoped<SampleEmbeddingService>();
builder.Services.AddScoped<SampleKnowledgeBaseService>();
builder.Services.AddScoped<SampleToolService>();
builder.Services.AddScoped<SampleMemoryService>();

// Register traced versions using decorators
builder.Services.AddScoped<ILLMService>(sp =>
{
    var inner = sp.GetRequiredService<SampleLLMService>();
    var tracer = sp.GetRequiredService<IAgentTracer>();
    var logger = sp.GetRequiredService<ILogger<TracedLLMService>>();
    return new TracedLLMService(inner, tracer, logger, new LLMTracingOptions
    {
        CapturePrompts = true,
        CaptureResponses = true,
        MaxResponseLength = 2000
    });
});

builder.Services.AddScoped<IEmbeddingService>(sp =>
{
    var inner = sp.GetRequiredService<SampleEmbeddingService>();
    var tracer = sp.GetRequiredService<IAgentTracer>();
    var logger = sp.GetRequiredService<ILogger<TracedEmbeddingService>>();
    return new TracedEmbeddingService(inner, tracer, logger, new EmbeddingTracingOptions
    {
        ModelName = "text-embedding-3-small",
        Dimensions = 1536
    });
});

builder.Services.AddScoped<IKnowledgeBaseService>(sp =>
{
    var inner = sp.GetRequiredService<SampleKnowledgeBaseService>();
    var tracer = sp.GetRequiredService<IAgentTracer>();
    var logger = sp.GetRequiredService<ILogger<TracedKnowledgeBaseService>>();
    return new TracedKnowledgeBaseService(inner, tracer, logger, new KnowledgeBaseTracingOptions
    {
        KnowledgeBaseName = "sample-kb",
        VectorStoreType = "InMemory"
    });
});

builder.Services.AddScoped<IToolService>(sp =>
{
    var inner = sp.GetRequiredService<SampleToolService>();
    var tracer = sp.GetRequiredService<IAgentTracer>();
    var logger = sp.GetRequiredService<ILogger<TracedToolService>>();
    return new TracedToolService(inner, tracer, logger, new ToolTracingOptions
    {
        CaptureParameters = true,
        CaptureOutput = true
    });
});

// Register the main agent service
builder.Services.AddScoped<IAgentService, AgentService>();

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Add agent tracing middleware
app.UseAgentTracing();

app.UseHttpsRedirection();
app.UseAuthorization();

app.MapControllers();

// Map tracing API endpoints for querying traces
app.MapAgentTracingEndpoints("/api/tracing");

// Map health endpoint
app.MapTracingHealthEndpoint("/health/tracing");

app.Run();
