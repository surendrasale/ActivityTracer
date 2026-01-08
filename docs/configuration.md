# Configuration Guide

## Overview

The Agent Tracing framework supports multiple configuration methods:
- Code-based configuration (fluent API)
- JSON configuration files
- Environment variables
- Azure App Configuration / AWS Parameter Store

## Quick Configuration

### Minimal Setup

```csharp
builder.Services.AddAgentTracingInfrastructure(tracing =>
{
    tracing
        .ConfigureOptions(o => o.ServiceName = "MyService")
        .AddConsoleSink()
        .UseInMemoryStorage();
});

app.UseAgentTracing();
```

### Production Setup

```csharp
builder.Services.AddAgentTracingInfrastructure(tracing =>
{
    tracing
        .ConfigureOptions(options =>
        {
            options.ServiceName = "ProductionAgentService";
            options.ServiceVersion = "1.0.0";
            options.Environment = "Production";
            options.IsEnabled = true;
            
            // Enable sampling for high volume
            options.Sampling.IsEnabled = true;
            options.Sampling.SamplingRate = 0.1; // 10%
            
            // Privacy for production
            options.Privacy.AnonymizeUserData = true;
            options.Privacy.IncludeContentInLogs = false;
        })
        .AddOpenTelemetry()
        .UsePostgreSql(connectionString)
        .UseRedisCache(redisConnectionString)
        .AddCleanupService(retentionDays: 30);
});
```

## Configuration Options

### AgentTracingOptions

```csharp
public class AgentTracingOptions
{
    // Service identification
    string ServiceName = "AgentService";
    string? ServiceVersion;
    string Environment = "Development";
    
    // Enable/disable
    bool IsEnabled = true;
    ActivityLevel MinimumLevel = ActivityLevel.Info;
    
    // Global tags added to all activities
    Dictionary<string, string> GlobalTags = new();
    
    // Nested options
    SamplingOptions Sampling;
    PrivacyOptions Privacy;
    PerformanceOptions Performance;
    ExportOptions Export;
    StorageOptions Storage;
}
```

### Sampling Options

```csharp
public class SamplingOptions
{
    bool IsEnabled = false;
    double SamplingRate = 1.0;              // 0.0 to 1.0
    bool AlwaysSampleErrors = true;
    bool AlwaysSampleSlowRequests = true;
    long SlowRequestThresholdMs = 5000;
    
    // Per-user sampling overrides (for debugging)
    Dictionary<string, double> UserSamplingOverrides = new();
    
    // Per-feature sampling rates
    Dictionary<FeatureType, double> FeatureSamplingRates = new();
}
```

### Privacy Options

```csharp
public class PrivacyOptions
{
    bool AnonymizeUserData = false;
    bool HashPiiFields = false;
    bool IncludeContentInLogs = true;
    int MaxContentLength = 10000;
    bool IncludeStackTraces = true;
    bool MaskIpAddresses = false;
    
    // Fields to redact from logs
    List<string> RedactedFields = new()
    {
        "password", "secret", "token", "apikey"
    };
}
```

### Performance Options

```csharp
public class PerformanceOptions
{
    bool UseAsyncLogging = true;
    int BufferSize = 1000;
    int FlushIntervalMs = 5000;
    int MaxBatchSize = 100;
    int ExportTimeoutMs = 30000;
    bool UseCompression = true;
    int MaxConcurrentExports = 4;
}
```

### Export Options

```csharp
public class ExportOptions
{
    bool ExportToConsole = true;
    bool ExportToOtlp = false;
    string? OtlpEndpoint;
    Dictionary<string, string> OtlpHeaders = new();
    bool ExportToZipkin = false;
    string? ZipkinEndpoint;
    bool ExportToDatabase = false;
    bool ExportToElasticsearch = false;
    List<string> ElasticsearchUrls = new();
    string ElasticsearchIndexPrefix = "agent-traces";
}
```

### Storage Options

```csharp
public class StorageOptions
{
    string StorageType = "PostgreSQL";
    string? ConnectionString;
    int RetentionDays = 30;
    bool EnableAutoCleanup = true;
    int CleanupIntervalHours = 24;
    string? RedisConnectionString;
    int CacheTtlMinutes = 60;
}
```

## JSON Configuration

### appsettings.json

```json
{
  "AgentTracing": {
    "ServiceName": "MyAgentService",
    "ServiceVersion": "1.0.0",
    "Environment": "Production",
    "IsEnabled": true,
    "MinimumLevel": "Info",
    
    "Sampling": {
      "IsEnabled": true,
      "SamplingRate": 0.1,
      "AlwaysSampleErrors": true,
      "SlowRequestThresholdMs": 5000
    },
    
    "Privacy": {
      "AnonymizeUserData": true,
      "IncludeContentInLogs": false,
      "MaxContentLength": 1000,
      "RedactedFields": ["password", "secret", "token"]
    },
    
    "Performance": {
      "UseAsyncLogging": true,
      "BufferSize": 1000,
      "FlushIntervalMs": 5000,
      "MaxBatchSize": 100
    },
    
    "Export": {
      "ExportToConsole": false,
      "ExportToOtlp": true,
      "OtlpEndpoint": "http://otel-collector:4317"
    },
    
    "Storage": {
      "StorageType": "PostgreSQL",
      "RetentionDays": 30,
      "EnableAutoCleanup": true
    },
    
    "GlobalTags": {
      "environment": "production",
      "region": "us-east-1"
    }
  },
  
  "ConnectionStrings": {
    "Tracing": "Host=localhost;Database=tracing;Username=app;Password=secret",
    "Redis": "localhost:6379"
  }
}
```

### Loading from Configuration

```csharp
builder.Services.Configure<AgentTracingOptions>(
    builder.Configuration.GetSection("AgentTracing"));

builder.Services.AddAgentTracingInfrastructure(tracing =>
{
    tracing
        .UsePostgreSql(builder.Configuration.GetConnectionString("Tracing")!)
        .UseRedisCache(builder.Configuration.GetConnectionString("Redis")!);
});
```

## Environment Variables

```bash
# Service identification
AGENTTRACING__SERVICENAME=MyService
AGENTTRACING__SERVICEVERSION=1.0.0
AGENTTRACING__ENVIRONMENT=Production

# Enable/disable
AGENTTRACING__ISENABLED=true
AGENTTRACING__MINIMUMLEVEL=Info

# Sampling
AGENTTRACING__SAMPLING__ISENABLED=true
AGENTTRACING__SAMPLING__SAMPLINGRATE=0.1

# Privacy
AGENTTRACING__PRIVACY__ANONYMIZEUSERDATA=true
AGENTTRACING__PRIVACY__INCLUDECONTENTINLOGS=false

# Export
AGENTTRACING__EXPORT__EXPORTTOOTLP=true
AGENTTRACING__EXPORT__OTLPENDPOINT=http://collector:4317

# Connection strings
CONNECTIONSTRINGS__TRACING=Host=db;Database=tracing;...
CONNECTIONSTRINGS__REDIS=redis:6379
```

## Middleware Configuration

### AgentTracingMiddlewareOptions

```csharp
public class AgentTracingMiddlewareOptions
{
    // Paths to skip tracing
    HashSet<string> ExcludedPaths = new()
    {
        "/health", "/healthz", "/metrics", "/swagger"
    };
    
    // Only trace these paths
    bool OnlyTraceAgentPaths = false;
    HashSet<string> AgentPaths = new()
    {
        "/api/agent", "/api/copilot", "/api/chat"
    };
    
    // Context extraction
    string SessionIdHeader = "X-Session-Id";
    string SessionIdCookie = "agent_session_id";
    string FeatureTypeHeader = "X-Feature-Type";
    FeatureType DefaultFeatureType = FeatureType.Agent;
    
    // User context claims
    string UserIdClaimType = "sub";
    string TenantIdClaimType = "tenant_id";
    string RoleClaimType = "role";
    
    // Content capture
    bool CaptureIpAddress = true;
    bool CaptureRequestBody = true;
    int MaxRequestBodyLength = 10000;
    int MaxUserInputLength = 2000;
    bool CaptureResponse = false;
    int MaxResponseLength = 5000;
}
```

### Configure Middleware

```csharp
builder.Services.Configure<AgentTracingMiddlewareOptions>(options =>
{
    options.ExcludedPaths.Add("/internal");
    options.OnlyTraceAgentPaths = true;
    options.AgentPaths.Add("/api/v2/chat");
    options.CaptureRequestBody = false;
});

// Or inline
app.UseAgentTracing(options =>
{
    options.ExcludedPaths.Add("/internal");
    options.CaptureRequestBody = false;
});
```

## OpenTelemetry Configuration

### OTLP Exporter

```csharp
builder.Services.AddAgentOpenTelemetry(
    configureOptions: options =>
    {
        options.ServiceName = "MyService";
        options.Export.ExportToOtlp = true;
        options.Export.OtlpEndpoint = "http://localhost:4317";
        options.Export.OtlpHeaders["Authorization"] = "Bearer token";
    },
    configureTracing: tracing =>
    {
        tracing.AddHttpClientInstrumentation();
        tracing.AddSqlClientInstrumentation();
    });
```

### Jaeger

```csharp
services.AddOpenTelemetry()
    .WithTracing(tracing =>
    {
        foreach (var source in AgentActivitySources.AllSourceNames)
            tracing.AddSource(source);
            
        tracing.AddOtlpExporter(o =>
        {
            o.Endpoint = new Uri("http://jaeger:4317");
        });
    });
```

### Zipkin

```csharp
builder.Services.Configure<AgentTracingOptions>(options =>
{
    options.Export.ExportToZipkin = true;
    options.Export.ZipkinEndpoint = "http://zipkin:9411/api/v2/spans";
});
```

## Per-Environment Configuration

### appsettings.Development.json

```json
{
  "AgentTracing": {
    "Environment": "Development",
    "MinimumLevel": "Debug",
    "Sampling": {
      "IsEnabled": false
    },
    "Privacy": {
      "IncludeContentInLogs": true,
      "IncludeStackTraces": true
    },
    "Export": {
      "ExportToConsole": true
    }
  }
}
```

### appsettings.Production.json

```json
{
  "AgentTracing": {
    "Environment": "Production",
    "MinimumLevel": "Info",
    "Sampling": {
      "IsEnabled": true,
      "SamplingRate": 0.1
    },
    "Privacy": {
      "AnonymizeUserData": true,
      "IncludeContentInLogs": false,
      "IncludeStackTraces": false
    },
    "Export": {
      "ExportToConsole": false,
      "ExportToOtlp": true
    }
  }
}
```

## Service Decorator Configuration

### LLM Service

```csharp
var llmOptions = new LLMTracingOptions
{
    CapturePrompts = true,      // Capture input prompts
    CaptureResponses = true,    // Capture LLM responses
    MaxResponseLength = 2000    // Truncate long responses
};

services.AddScoped<ILLMService>(sp =>
    new TracedLLMService(
        sp.GetRequiredService<OpenAIService>(),
        sp.GetRequiredService<IAgentTracer>(),
        sp.GetRequiredService<ILogger<TracedLLMService>>(),
        llmOptions));
```

### Knowledge Base Service

```csharp
var kbOptions = new KnowledgeBaseTracingOptions
{
    KnowledgeBaseName = "product-docs",
    VectorStoreType = "Pinecone",
    CaptureQueryText = true,
    CaptureDocumentPreviews = true,
    CaptureEmbeddingSample = false,
    MaxContentPreviewLength = 200
};
```

### Tool Service

```csharp
var toolOptions = new ToolTracingOptions
{
    CaptureParameters = true,
    CaptureOutput = true,
    CaptureRawInput = false,
    MaxOutputLength = 5000
};
```

## Dynamic Configuration

### Runtime Configuration Updates

```csharp
// Inject IOptionsMonitor for runtime updates
public class MyService
{
    private readonly IOptionsMonitor<AgentTracingOptions> _options;
    
    public MyService(IOptionsMonitor<AgentTracingOptions> options)
    {
        _options = options;
        
        // React to configuration changes
        _options.OnChange(newOptions =>
        {
            _logger.LogInformation(
                "Tracing config changed, sampling rate: {Rate}",
                newOptions.Sampling.SamplingRate);
        });
    }
}
```

### Feature Flags Integration

```csharp
builder.Services.Configure<AgentTracingOptions>(options =>
{
    options.IsEnabled = featureFlags.IsEnabled("Tracing");
    options.Sampling.SamplingRate = featureFlags.GetDouble("TracingSampleRate");
});
```

## Troubleshooting Configuration

### Validate Configuration

```csharp
public static class ConfigurationValidator
{
    public static void Validate(AgentTracingOptions options)
    {
        if (string.IsNullOrEmpty(options.ServiceName))
            throw new ConfigurationException("ServiceName is required");
            
        if (options.Sampling.SamplingRate < 0 || options.Sampling.SamplingRate > 1)
            throw new ConfigurationException("SamplingRate must be between 0 and 1");
            
        if (options.Export.ExportToOtlp && string.IsNullOrEmpty(options.Export.OtlpEndpoint))
            throw new ConfigurationException("OtlpEndpoint required when ExportToOtlp is true");
    }
}
```

### Configuration Diagnostics

```csharp
// Add diagnostic endpoint
app.MapGet("/debug/tracing-config", (IOptions<AgentTracingOptions> options) =>
{
    return Results.Ok(new
    {
        options.Value.ServiceName,
        options.Value.Environment,
        options.Value.IsEnabled,
        SamplingEnabled = options.Value.Sampling.IsEnabled,
        SamplingRate = options.Value.Sampling.SamplingRate
    });
}).RequireAuthorization("AdminOnly");
```
