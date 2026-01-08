namespace Agent.Observability;

public sealed class AgentObservabilityOptions
{
    /// <summary>
    /// service.name (Resource attribute). Example: "agent-api".
    /// </summary>
    public string ServiceName { get; set; } = "agent-system";

    /// <summary>
    /// Environment name (Resource attribute). Example: "dev", "staging", "prod".
    /// </summary>
    public string Environment { get; set; } = "dev";

    /// <summary>
    /// OTLP endpoint for traces (and optionally logs/metrics if you add them).
    /// Example: "http://localhost:4317" (gRPC) or "http://localhost:4318" (HTTP).
    /// </summary>
    public string? OtlpEndpoint { get; set; } = "http://localhost:4317";

    /// <summary>
    /// 0..1 ratio (ParentBased + TraceIdRatio). Keep low for high-volume.
    /// </summary>
    public double TraceSamplingRatio { get; set; } = 0.1;

    /// <summary>
    /// When true, emits Console exporter (useful for local dev).
    /// </summary>
    public bool EnableConsoleExporter { get; set; } = true;
}

