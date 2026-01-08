# Agent Activity Logging and Tracing Framework

A comprehensive activity logging and distributed tracing framework for AI Agent/Copilot systems in C#/.NET, inspired by platforms like Lyzr and Azure Phoenix (OpenInference).

## Features

- **Complete Activity Logging**: Capture detailed telemetry for every user interaction
- **Distributed Tracing**: Full OpenTelemetry integration with W3C Trace Context support
- **Multiple Storage Backends**: PostgreSQL, Elasticsearch, In-Memory (for testing), Redis caching
- **Decorator Pattern**: Non-invasive integration with existing services
- **ASP.NET Core Integration**: Middleware and API endpoints for trace management
- **Privacy Controls**: PII anonymization, data redaction, configurable content capture
- **Performance Optimized**: Async processing, batching, sampling, minimal overhead

## Architecture

```
┌─────────────────────────────────────────────────────────────────┐
│                        ASP.NET Core App                          │
├─────────────────────────────────────────────────────────────────┤
│   AgentTracingMiddleware (Request/Response Tracing)             │
├─────────────────────────────────────────────────────────────────┤
│                     Service Layer                                │
│  ┌──────────────┐ ┌──────────────┐ ┌──────────────────────────┐ │
│  │  LLM Service │ │ Embedding    │ │ Knowledge Base Service   │ │
│  │  (Decorated) │ │ Service      │ │ (Decorated)              │ │
│  └──────────────┘ └──────────────┘ └──────────────────────────┘ │
│  ┌──────────────┐ ┌──────────────┐ ┌──────────────────────────┐ │
│  │ Tool Service │ │ Memory       │ │ Custom Services          │ │
│  │ (Decorated)  │ │ Service      │ │ (Auto-traced)            │ │
│  └──────────────┘ └──────────────┘ └──────────────────────────┘ │
├─────────────────────────────────────────────────────────────────┤
│                    AgentTracer (Core)                            │
│  ┌──────────────────────────────────────────────────────────┐   │
│  │ Activity Sources │ Span Management │ Context Propagation │   │
│  └──────────────────────────────────────────────────────────┘   │
├─────────────────────────────────────────────────────────────────┤
│                    Activity Sinks                                │
│  ┌──────────────┐ ┌──────────────┐ ┌──────────────────────────┐ │
│  │ Console Sink │ │ Database Sink│ │ OTLP Exporter            │ │
│  └──────────────┘ └──────────────┘ └──────────────────────────┘ │
├─────────────────────────────────────────────────────────────────┤
│                    Storage Layer                                 │
│  ┌──────────────┐ ┌──────────────┐ ┌──────────────────────────┐ │
│  │ PostgreSQL   │ │ Elasticsearch│ │ Redis Cache              │ │
│  └──────────────┘ └──────────────┘ └──────────────────────────┘ │
└─────────────────────────────────────────────────────────────────┘
```

## Quick Start

### 1. Install NuGet Packages

```bash
dotnet add package AgentTracing.Core
dotnet add package AgentTracing.OpenTelemetry
dotnet add package AgentTracing.Storage
dotnet add package AgentTracing.Decorators
dotnet add package AgentTracing.AspNetCore
```

### 2. Configure Services (Program.cs)

```csharp
using AgentTracing.AspNetCore.Extensions;

var builder = WebApplication.CreateBuilder(args);

// Add agent tracing infrastructure
builder.Services.AddAgentTracingInfrastructure(tracing =>
{
    tracing
        .ConfigureOptions(options =>
        {
            options.ServiceName = "MyAgentService";
            options.Environment = builder.Environment.EnvironmentName;
            options.IsEnabled = true;
        })
        .AddOpenTelemetry()
        .AddConsoleSink()
        .UsePostgreSql(builder.Configuration.GetConnectionString("Tracing"))
        .AddCleanupService(retentionDays: 30);
});

var app = builder.Build();

// Add tracing middleware
app.UseAgentTracing();

// Map tracing API endpoints
app.MapAgentTracingEndpoints("/api/tracing");
```

### 3. Use the Tracer in Your Services

```csharp
public class MyAgentService
{
    private readonly IAgentTracer _tracer;
    
    public MyAgentService(IAgentTracer tracer)
    {
        _tracer = tracer;
    }
    
    public async Task<string> ProcessAsync(string userInput, string sessionId)
    {
        // Start a trace for the entire request
        using var traceScope = _tracer.StartTrace(
            sessionId: sessionId,
            feature: FeatureType.Agent,
            userInput: userInput);
        
        // Memory retrieval
        using (var memScope = _tracer.StartActivity(
            ActivityType.MemoryRetrieve, 
            "Retrieve conversation history"))
        {
            var history = await _memoryService.GetHistoryAsync(sessionId);
            memScope.AddMetric("messages_retrieved", history.Count);
            memScope.Complete();
        }
        
        // LLM generation
        using (var llmScope = _tracer.StartActivity(
            ActivityType.LLMGeneration, 
            "Generate response"))
        {
            var response = await _llmService.GenerateAsync(prompt);
            llmScope.AddMetric("tokens_used", response.TokensUsed);
            llmScope.SetResponse(response);
            llmScope.Complete();
            return response.Content;
        }
    }
}
```

## Activity Flow Logging

The framework logs the following activities automatically:

### Main Flow
1. **Agent Process Start**: Session ID, Trace ID, User ID, Timestamp, Input message
2. **Memory Operations**: Message retrieval, storage, context window management
3. **Query Processing**: Query transformation, standalone query generation
4. **Embedding Generation**: Model, dimensions, processing time
5. **Knowledge Base Operations**: Document retrieval, relevance scores
6. **LLM Generation**: Model, tokens, generation time, cost estimation
7. **Agent Process End**: Total duration, final status

### Tool Execution Flow
1. **Thinking/Reasoning Phase**: Agent reasoning captured
2. **Tool Selection**: Which tool and why
3. **Tool Calling**: Parameters, execution details
4. **Tool Output Capture**: Results from tool
5. **Tool Response Processing**: How results are used
6. **Iteration Count**: For multi-attempt scenarios

## Configuration

### Full Configuration Example

```csharp
services.Configure<AgentTracingOptions>(options =>
{
    // Service identification
    options.ServiceName = "MyAgentService";
    options.ServiceVersion = "1.0.0";
    options.Environment = "Production";
    
    // Enable/disable
    options.IsEnabled = true;
    options.MinimumLevel = ActivityLevel.Info;
    
    // Sampling (for high-volume)
    options.Sampling.IsEnabled = true;
    options.Sampling.SamplingRate = 0.1; // 10%
    options.Sampling.AlwaysSampleErrors = true;
    options.Sampling.SlowRequestThresholdMs = 5000;
    
    // Privacy
    options.Privacy.AnonymizeUserData = true;
    options.Privacy.HashPiiFields = true;
    options.Privacy.IncludeContentInLogs = false;
    options.Privacy.MaxContentLength = 1000;
    options.Privacy.RedactedFields.Add("api_key");
    
    // Performance
    options.Performance.UseAsyncLogging = true;
    options.Performance.BufferSize = 1000;
    options.Performance.FlushIntervalMs = 5000;
    options.Performance.MaxBatchSize = 100;
    
    // Export
    options.Export.ExportToConsole = false;
    options.Export.ExportToOtlp = true;
    options.Export.OtlpEndpoint = "http://otel-collector:4317";
    
    // Storage
    options.Storage.StorageType = "PostgreSQL";
    options.Storage.RetentionDays = 30;
    options.Storage.EnableAutoCleanup = true;
});
```

## Service Decorators

### Automatic Tracing with Decorators

```csharp
// Register your LLM service with automatic tracing
services.AddScoped<ILLMService>(sp =>
{
    var inner = new OpenAILLMService(configuration);
    var tracer = sp.GetRequiredService<IAgentTracer>();
    var logger = sp.GetRequiredService<ILogger<TracedLLMService>>();
    return new TracedLLMService(inner, tracer, logger, new LLMTracingOptions
    {
        CapturePrompts = true,
        CaptureResponses = true,
        MaxResponseLength = 2000
    });
});

// Or use the fluent API
services.DecorateWithTracedLLMService(new LLMTracingOptions
{
    CapturePrompts = false // Don't capture prompts in production
});
```

### Dynamic Proxy Tracing

For services without explicit decorators:

```csharp
services.AddScoped<IMyService, MyService>();
services.DecorateWithTracing<IMyService>(new TracingInterceptorOptions
{
    CaptureArguments = true,
    CaptureReturnValue = true,
    RedactedParameters = { "password", "token" }
});
```

## Database Schema

### PostgreSQL

```sql
-- Run the migration script
psql -d your_database -f src/AgentTracing.Storage/Schemas/PostgreSqlMigration.sql
```

Key tables:
- `traces`: Complete trace records
- `activities`: Individual spans within traces
- `trace_tags`: Key-value tags for traces
- `activity_tags`: Key-value tags for activities
- `activity_metrics`: Numeric metrics for activities

### Indexes Optimized For:
- Trace lookup by ID
- Time-range queries
- User/tenant filtering
- Status filtering
- Full-text search on input/response

## API Endpoints

When you map `MapAgentTracingEndpoints()`, the following endpoints are available:

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/tracing/traces/{traceId}` | Get trace by ID |
| GET | `/api/tracing/traces/{traceId}/activities` | Get activities for trace |
| POST | `/api/tracing/traces/search` | Search traces with filters |
| GET | `/api/tracing/sessions/{sessionId}/activities` | Get session activities |
| GET | `/api/tracing/users/{userId}/traces` | Get user's traces |
| POST | `/api/tracing/statistics` | Get aggregated statistics |
| GET | `/api/tracing/statistics/realtime` | Get last 24h statistics |

## Visualization & Monitoring

### Jaeger Integration

```csharp
services.AddOpenTelemetry()
    .WithTracing(tracing =>
    {
        tracing.AddOtlpExporter(otlp =>
        {
            otlp.Endpoint = new Uri("http://jaeger:4317");
        });
    });
```

### Grafana Dashboard

The framework exposes metrics compatible with Prometheus/Grafana:
- Request count by feature type
- Average duration by operation type
- Token usage over time
- Error rates
- P50/P95/P99 latencies

## Best Practices

### 1. Performance Optimization
- Enable sampling for high-volume scenarios
- Use async logging with appropriate buffer sizes
- Batch database writes
- Use Redis caching for frequently accessed traces

### 2. Security & Privacy
- Enable PII anonymization in production
- Use redacted fields for sensitive parameters
- Consider not capturing prompts/responses in production
- Implement data retention policies

### 3. Production Deployment
- Use PostgreSQL with proper indexing
- Enable automatic cleanup service
- Configure appropriate sampling rates
- Set up alerting on error rates

### 4. Testing
- Use in-memory repository for unit tests
- Mock the tracer for testing business logic
- Use the sample application as a reference

## Project Structure

```
/src
  /AgentTracing.Core           # Core models and abstractions
  /AgentTracing.OpenTelemetry  # OpenTelemetry integration
  /AgentTracing.Storage        # Storage implementations
  /AgentTracing.Decorators     # Service decorators
  /AgentTracing.AspNetCore     # ASP.NET Core integration
/samples
  /AgentTracing.Sample         # Sample application
/tests
  /AgentTracing.Tests          # Unit and integration tests
/docs
  /architecture.md             # Architecture documentation
  /database-schema.md          # Database schema documentation
```

## Requirements

- .NET 8.0 or later
- PostgreSQL 14+ (for storage)
- Redis 6+ (optional, for caching)
- OpenTelemetry Collector (optional, for distributed tracing)

## License

MIT License

## Contributing

Contributions are welcome! Please read our contributing guidelines before submitting pull requests.
