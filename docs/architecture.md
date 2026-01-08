# Architecture Documentation

## Overview

The Agent Activity Logging and Tracing Framework is designed to provide comprehensive observability for AI Agent/Copilot systems. It follows industry-standard patterns from OpenTelemetry while adding specialized support for AI-specific operations.

## Design Principles

1. **Non-Invasive Integration**: Use decorator patterns and middleware to add tracing without modifying existing code
2. **OpenTelemetry Compatibility**: Full compatibility with OpenTelemetry for distributed tracing
3. **Extensibility**: Easy to add new activity types, sinks, and storage backends
4. **Performance First**: Minimal overhead through async processing, batching, and sampling
5. **Privacy by Design**: Built-in support for PII handling and data anonymization

## Component Architecture

### Core Layer (`AgentTracing.Core`)

The foundation layer containing:

- **Models**: `AgentActivity`, `AgentTrace`, `ToolExecutionInfo`, `LLMOperationInfo`, etc.
- **Abstractions**: `IAgentTracer`, `IActivitySink`, `ITraceRepository`
- **Extensions**: Context propagation, activity extensions

```
AgentTracing.Core/
├── Models/
│   ├── AgentActivity.cs       # Main activity model
│   ├── AgentTrace.cs          # Aggregated trace model
│   ├── Enums.cs               # ActivityType, Status, Level
│   ├── UserContext.cs         # User information
│   ├── ErrorInfo.cs           # Error details
│   ├── LLMOperationInfo.cs    # LLM-specific metadata
│   ├── EmbeddingOperationInfo.cs
│   ├── KnowledgeBaseOperationInfo.cs
│   ├── MemoryOperationInfo.cs
│   ├── QueryOperationInfo.cs
│   └── ToolExecutionInfo.cs
├── Abstractions/
│   ├── IAgentTracer.cs        # Main tracer interface
│   ├── IActivitySink.cs       # Activity output sink
│   ├── ITraceRepository.cs    # Storage interface
│   └── ITracingConfiguration.cs
└── Extensions/
    ├── ActivityExtensions.cs
    └── TracingContextExtensions.cs
```

### OpenTelemetry Layer (`AgentTracing.OpenTelemetry`)

OpenTelemetry integration providing:

- **Activity Sources**: One per operation category (LLM, Memory, Tools, etc.)
- **AgentTracer**: Main implementation using System.Diagnostics.Activity
- **Exporters**: Console, OTLP, Zipkin support
- **Sampling**: Configurable sampling strategies

```
AgentTracing.OpenTelemetry/
├── ActivitySources/
│   └── AgentActivitySources.cs  # Semantic conventions
├── Exporters/
│   ├── ConsoleActivitySink.cs   # Dev/debug output
│   └── DatabaseActivitySink.cs  # Batched DB export
├── AgentTracer.cs               # Main implementation
└── ServiceCollectionExtensions.cs
```

### Storage Layer (`AgentTracing.Storage`)

Persistent storage implementations:

- **PostgreSQL**: Production-ready with proper indexing
- **In-Memory**: For testing and development
- **Redis**: Caching layer for hot data
- **Elasticsearch**: (Optional) For advanced search

```
AgentTracing.Storage/
├── Abstractions/
│   └── ITraceStore.cs
├── Implementations/
│   ├── TracingDbContext.cs        # EF Core context
│   ├── PostgreSqlTraceRepository.cs
│   ├── InMemoryTraceRepository.cs
│   └── RedisTraceCache.cs
├── Schemas/
│   └── PostgreSqlMigration.sql
└── StorageServiceCollectionExtensions.cs
```

### Decorator Layer (`AgentTracing.Decorators`)

Non-invasive tracing integration:

- **TracingInterceptor**: Castle DynamicProxy-based interception
- **Service Decorators**: Pre-built decorators for common service types
- **Attributes**: `[TracedActivity]`, `[ExcludeFromTracing]`, `[Redacted]`

```
AgentTracing.Decorators/
├── TracingInterceptor.cs
├── ServiceDecorators/
│   ├── LLMServiceDecorator.cs
│   ├── EmbeddingServiceDecorator.cs
│   ├── KnowledgeBaseServiceDecorator.cs
│   └── ToolServiceDecorator.cs
└── DecoratorServiceCollectionExtensions.cs
```

### ASP.NET Core Layer (`AgentTracing.AspNetCore`)

Web framework integration:

- **Middleware**: Automatic request/response tracing
- **Endpoints**: REST API for querying traces
- **Health Checks**: Tracing infrastructure health

```
AgentTracing.AspNetCore/
├── Middleware/
│   └── AgentTracingMiddleware.cs
└── Extensions/
    ├── ApplicationBuilderExtensions.cs
    └── EndpointRouteBuilderExtensions.cs
```

## Data Flow

```
┌──────────────┐    ┌──────────────┐    ┌──────────────┐
│   Request    │───▶│  Middleware  │───▶│   Service    │
└──────────────┘    └──────────────┘    └──────────────┘
                           │                   │
                           ▼                   ▼
                    ┌──────────────┐    ┌──────────────┐
                    │ AgentTracer  │◀───│  Decorator   │
                    └──────────────┘    └──────────────┘
                           │
            ┌──────────────┼──────────────┐
            ▼              ▼              ▼
     ┌──────────┐   ┌──────────┐   ┌──────────┐
     │ Console  │   │ Database │   │   OTLP   │
     │  Sink    │   │  Sink    │   │ Exporter │
     └──────────┘   └──────────┘   └──────────┘
            │              │              │
            │              ▼              ▼
            │       ┌──────────┐   ┌──────────┐
            │       │PostgreSQL│   │  Jaeger  │
            │       └──────────┘   │  Zipkin  │
            │              │       └──────────┘
            ▼              ▼
       [Terminal]    [Storage DB]
```

## Activity Hierarchy

Activities form a hierarchical tree within each trace:

```
Trace (trace_id)
├── AgentProcessStart (root span)
│   ├── Memory.RetrieveHistory
│   ├── Memory.StoreMessage
│   ├── Query.Preparation
│   ├── Embedding.Generate
│   ├── KnowledgeBase.Search
│   │   └── Embedding.BatchGenerate
│   ├── Tool.Execute
│   │   ├── Tool.Think
│   │   ├── Tool.Select
│   │   ├── Tool.Call.Iteration1
│   │   ├── Tool.Call.Iteration2 (retry)
│   │   └── Tool.Output
│   ├── LLM.Generate
│   └── Memory.StoreResponse
└── AgentProcessEnd
```

## Context Propagation

The framework uses W3C Trace Context format for distributed tracing:

```
traceparent: 00-{trace-id}-{parent-span-id}-{flags}
tracestate: {vendor-specific data}
baggage: {key}={value},{key}={value}
```

Custom headers for agent-specific context:
- `X-Session-Id`: Conversation session identifier
- `X-Feature-Type`: Agent/Copilot/Chat mode
- `X-User-Id`: Authenticated user identifier
- `X-Tenant-Id`: Multi-tenant identifier

## Sampling Strategy

For high-volume deployments, the framework supports multiple sampling strategies:

1. **Probabilistic**: Sample N% of all requests
2. **Rate Limiting**: Sample max N requests per second
3. **Adaptive**: Adjust rate based on system load
4. **Always Sample**:
   - Errors (configurable)
   - Slow requests (above threshold)
   - Specific users (for debugging)

## Error Handling

Errors are captured at multiple levels:

1. **Activity Level**: Individual operation failures
2. **Trace Level**: Overall request failure
3. **Infrastructure Level**: Storage/export failures

Error information includes:
- Error code
- Error message
- Exception type
- Stack trace (configurable)
- Inner errors
- Custom data

## Performance Considerations

### Async Processing
All I/O operations are async to avoid blocking:
```csharp
public async Task OnActivityCompleted(AgentActivity activity, CancellationToken ct)
{
    await _channel.Writer.WriteAsync(activity, ct);
}
```

### Batching
Activities are batched before database writes:
```csharp
var batch = new List<AgentActivity>();
while (batch.Count < _options.MaxBatchSize)
{
    if (_channel.Reader.TryRead(out var activity))
        batch.Add(activity);
    else
        break;
}
await _repository.SaveActivitiesBatchAsync(batch, ct);
```

### Buffering
Bounded channels provide backpressure:
```csharp
_channel = Channel.CreateBounded<AgentActivity>(
    new BoundedChannelOptions(bufferSize)
    {
        FullMode = BoundedChannelFullMode.DropOldest
    });
```

## Security Model

### Authentication Integration
The middleware extracts user context from ASP.NET Core claims:
- `sub` claim → User ID
- `tenant_id` claim → Tenant ID
- `role` claims → User roles

### Data Protection
- PII anonymization (configurable)
- Field-level redaction
- Content length limits
- IP address masking

### Access Control
API endpoints should be protected:
```csharp
app.MapAgentTracingEndpoints("/api/tracing")
   .RequireAuthorization("AdminPolicy");
```

## Extensibility Points

### Custom Activity Types
Add new activity types by extending the enum and creating helper methods:
```csharp
public enum ActivityType
{
    // ... existing types
    Custom,
    MyCustomOperation // Add new types
}
```

### Custom Sinks
Implement `IActivitySink` for custom output:
```csharp
public class MyCustomSink : IActivitySink
{
    public Task OnActivityCompleted(AgentActivity activity, CancellationToken ct)
    {
        // Send to custom destination
    }
}
```

### Custom Storage
Implement `ITraceRepository` for custom storage:
```csharp
public class MongoDbTraceRepository : ITraceRepository
{
    // MongoDB-specific implementation
}
```

## Future Considerations

1. **Real-time Streaming**: WebSocket support for live trace viewing
2. **ML-based Anomaly Detection**: Automatic detection of unusual patterns
3. **Cost Optimization**: Automatic tiered storage based on age
4. **Multi-Region**: Geo-distributed storage with replication
5. **Advanced Analytics**: Pre-computed aggregations and dashboards
