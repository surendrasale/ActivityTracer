using AgentTracing.Core.Models;

namespace AgentTracing.Core.Abstractions;

/// <summary>
/// Configuration options for the tracing framework
/// </summary>
public class AgentTracingOptions
{
    /// <summary>
    /// Service name for tracing
    /// </summary>
    public string ServiceName { get; set; } = "AgentService";

    /// <summary>
    /// Service version
    /// </summary>
    public string? ServiceVersion { get; set; }

    /// <summary>
    /// Environment name (Development, Staging, Production)
    /// </summary>
    public string Environment { get; set; } = "Development";

    /// <summary>
    /// Whether tracing is enabled
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Minimum activity level to trace
    /// </summary>
    public ActivityLevel MinimumLevel { get; set; } = ActivityLevel.Info;

    /// <summary>
    /// Sampling configuration
    /// </summary>
    public SamplingOptions Sampling { get; set; } = new();

    /// <summary>
    /// Privacy/PII handling options
    /// </summary>
    public PrivacyOptions Privacy { get; set; } = new();

    /// <summary>
    /// Performance options
    /// </summary>
    public PerformanceOptions Performance { get; set; } = new();

    /// <summary>
    /// Export/sink options
    /// </summary>
    public ExportOptions Export { get; set; } = new();

    /// <summary>
    /// Storage options
    /// </summary>
    public StorageOptions Storage { get; set; } = new();

    /// <summary>
    /// Custom tags to add to all activities
    /// </summary>
    public Dictionary<string, string> GlobalTags { get; set; } = new();
}

/// <summary>
/// Sampling configuration for high-volume scenarios
/// </summary>
public class SamplingOptions
{
    /// <summary>
    /// Whether sampling is enabled
    /// </summary>
    public bool IsEnabled { get; set; } = false;

    /// <summary>
    /// Sampling rate (0.0 to 1.0)
    /// </summary>
    public double SamplingRate { get; set; } = 1.0;

    /// <summary>
    /// Always sample errors
    /// </summary>
    public bool AlwaysSampleErrors { get; set; } = true;

    /// <summary>
    /// Always sample slow requests (above threshold)
    /// </summary>
    public bool AlwaysSampleSlowRequests { get; set; } = true;

    /// <summary>
    /// Slow request threshold in milliseconds
    /// </summary>
    public long SlowRequestThresholdMs { get; set; } = 5000;

    /// <summary>
    /// Per-user sampling (useful for debugging specific users)
    /// </summary>
    public Dictionary<string, double> UserSamplingOverrides { get; set; } = new();

    /// <summary>
    /// Per-feature sampling rates
    /// </summary>
    public Dictionary<FeatureType, double> FeatureSamplingRates { get; set; } = new();
}

/// <summary>
/// Privacy and PII handling options
/// </summary>
public class PrivacyOptions
{
    /// <summary>
    /// Whether to anonymize user data
    /// </summary>
    public bool AnonymizeUserData { get; set; } = false;

    /// <summary>
    /// Whether to hash PII fields
    /// </summary>
    public bool HashPiiFields { get; set; } = false;

    /// <summary>
    /// Whether to include request/response content in logs
    /// </summary>
    public bool IncludeContentInLogs { get; set; } = true;

    /// <summary>
    /// Maximum content length to log (truncate if longer)
    /// </summary>
    public int MaxContentLength { get; set; } = 10000;

    /// <summary>
    /// Whether to include stack traces in error logs
    /// </summary>
    public bool IncludeStackTraces { get; set; } = true;

    /// <summary>
    /// Fields to redact from logs
    /// </summary>
    public List<string> RedactedFields { get; set; } = new()
    {
        "password", "secret", "token", "apikey", "api_key", "authorization"
    };

    /// <summary>
    /// Whether to mask IP addresses
    /// </summary>
    public bool MaskIpAddresses { get; set; } = false;
}

/// <summary>
/// Performance tuning options
/// </summary>
public class PerformanceOptions
{
    /// <summary>
    /// Whether to use async logging
    /// </summary>
    public bool UseAsyncLogging { get; set; } = true;

    /// <summary>
    /// Buffer size for batching
    /// </summary>
    public int BufferSize { get; set; } = 1000;

    /// <summary>
    /// Flush interval in milliseconds
    /// </summary>
    public int FlushIntervalMs { get; set; } = 5000;

    /// <summary>
    /// Maximum batch size for exports
    /// </summary>
    public int MaxBatchSize { get; set; } = 100;

    /// <summary>
    /// Timeout for export operations in milliseconds
    /// </summary>
    public int ExportTimeoutMs { get; set; } = 30000;

    /// <summary>
    /// Whether to use compression for exports
    /// </summary>
    public bool UseCompression { get; set; } = true;

    /// <summary>
    /// Maximum concurrent export operations
    /// </summary>
    public int MaxConcurrentExports { get; set; } = 4;
}

/// <summary>
/// Export/sink configuration options
/// </summary>
public class ExportOptions
{
    /// <summary>
    /// Whether to export to console
    /// </summary>
    public bool ExportToConsole { get; set; } = true;

    /// <summary>
    /// Whether to export to OTLP
    /// </summary>
    public bool ExportToOtlp { get; set; } = false;

    /// <summary>
    /// OTLP endpoint URL
    /// </summary>
    public string? OtlpEndpoint { get; set; }

    /// <summary>
    /// OTLP headers
    /// </summary>
    public Dictionary<string, string> OtlpHeaders { get; set; } = new();

    /// <summary>
    /// Whether to export to Zipkin
    /// </summary>
    public bool ExportToZipkin { get; set; } = false;

    /// <summary>
    /// Zipkin endpoint URL
    /// </summary>
    public string? ZipkinEndpoint { get; set; }

    /// <summary>
    /// Whether to export to custom database
    /// </summary>
    public bool ExportToDatabase { get; set; } = false;

    /// <summary>
    /// Whether to export to Elasticsearch
    /// </summary>
    public bool ExportToElasticsearch { get; set; } = false;

    /// <summary>
    /// Elasticsearch URLs
    /// </summary>
    public List<string> ElasticsearchUrls { get; set; } = new();

    /// <summary>
    /// Elasticsearch index prefix
    /// </summary>
    public string ElasticsearchIndexPrefix { get; set; } = "agent-traces";
}

/// <summary>
/// Storage configuration options
/// </summary>
public class StorageOptions
{
    /// <summary>
    /// Storage type (PostgreSQL, Elasticsearch, etc.)
    /// </summary>
    public string StorageType { get; set; } = "PostgreSQL";

    /// <summary>
    /// Connection string
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// Data retention days
    /// </summary>
    public int RetentionDays { get; set; } = 30;

    /// <summary>
    /// Whether to enable automatic cleanup
    /// </summary>
    public bool EnableAutoCleanup { get; set; } = true;

    /// <summary>
    /// Cleanup interval in hours
    /// </summary>
    public int CleanupIntervalHours { get; set; } = 24;

    /// <summary>
    /// Redis connection string for caching
    /// </summary>
    public string? RedisConnectionString { get; set; }

    /// <summary>
    /// Cache TTL in minutes
    /// </summary>
    public int CacheTtlMinutes { get; set; } = 60;
}
