using AgentTracing.Core.Abstractions;
using AgentTracing.OpenTelemetry.ActivitySources;
using AgentTracing.OpenTelemetry.Exporters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace AgentTracing.OpenTelemetry;

/// <summary>
/// Extension methods for registering agent tracing services
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds agent tracing services to the service collection
    /// </summary>
    public static IServiceCollection AddAgentTracing(
        this IServiceCollection services,
        Action<AgentTracingOptions>? configureOptions = null)
    {
        // Configure options
        if (configureOptions != null)
        {
            services.Configure(configureOptions);
        }
        else
        {
            services.Configure<AgentTracingOptions>(_ => { });
        }

        // Register core tracer
        services.TryAddSingleton<IAgentTracer, AgentTracer>();

        return services;
    }

    /// <summary>
    /// Adds OpenTelemetry tracing with agent-specific configuration
    /// </summary>
    public static IServiceCollection AddAgentOpenTelemetry(
        this IServiceCollection services,
        Action<AgentTracingOptions>? configureOptions = null,
        Action<TracerProviderBuilder>? configureTracing = null)
    {
        var options = new AgentTracingOptions();
        configureOptions?.Invoke(options);

        services.Configure<AgentTracingOptions>(opt =>
        {
            opt.ServiceName = options.ServiceName;
            opt.ServiceVersion = options.ServiceVersion;
            opt.Environment = options.Environment;
            opt.IsEnabled = options.IsEnabled;
            opt.MinimumLevel = options.MinimumLevel;
            opt.Sampling = options.Sampling;
            opt.Privacy = options.Privacy;
            opt.Performance = options.Performance;
            opt.Export = options.Export;
            opt.Storage = options.Storage;
            opt.GlobalTags = options.GlobalTags;
        });

        services.AddOpenTelemetry()
            .ConfigureResource(resource =>
            {
                resource.AddService(
                    serviceName: options.ServiceName,
                    serviceVersion: options.ServiceVersion,
                    serviceInstanceId: Environment.MachineName);

                resource.AddAttributes(new Dictionary<string, object>
                {
                    ["deployment.environment"] = options.Environment,
                    ["service.namespace"] = "AgentTracing"
                });
            })
            .WithTracing(tracing =>
            {
                // Add all agent activity sources
                foreach (var sourceName in AgentActivitySources.AllSourceNames)
                {
                    tracing.AddSource(sourceName);
                }

                // Configure sampling
                if (options.Sampling.IsEnabled)
                {
                    tracing.SetSampler(new AgentSampler(options.Sampling));
                }

                // Add exporters based on configuration
                if (options.Export.ExportToConsole)
                {
                    tracing.AddConsoleExporter();
                }

                if (options.Export.ExportToOtlp && !string.IsNullOrEmpty(options.Export.OtlpEndpoint))
                {
                    tracing.AddOtlpExporter(otlp =>
                    {
                        otlp.Endpoint = new Uri(options.Export.OtlpEndpoint);
                        foreach (var header in options.Export.OtlpHeaders)
                        {
                            otlp.Headers = string.Join(",", 
                                options.Export.OtlpHeaders.Select(h => $"{h.Key}={h.Value}"));
                        }
                    });
                }

                if (options.Export.ExportToZipkin && !string.IsNullOrEmpty(options.Export.ZipkinEndpoint))
                {
                    tracing.AddZipkinExporter(zipkin =>
                    {
                        zipkin.Endpoint = new Uri(options.Export.ZipkinEndpoint);
                    });
                }

                // Allow additional configuration
                configureTracing?.Invoke(tracing);
            });

        // Register core tracer
        services.TryAddSingleton<IAgentTracer, AgentTracer>();

        return services;
    }

    /// <summary>
    /// Adds console activity sink
    /// </summary>
    public static IServiceCollection AddConsoleActivitySink(
        this IServiceCollection services,
        bool useStructuredOutput = false)
    {
        services.AddSingleton<IActivitySink>(sp =>
        {
            var logger = sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ConsoleActivitySink>>();
            return new ConsoleActivitySink(logger, useStructuredOutput);
        });

        return services;
    }

    /// <summary>
    /// Adds database activity sink
    /// </summary>
    public static IServiceCollection AddDatabaseActivitySink(this IServiceCollection services)
    {
        services.AddSingleton<IActivitySink, DatabaseActivitySink>();
        return services;
    }

    /// <summary>
    /// Adds custom activity sink
    /// </summary>
    public static IServiceCollection AddActivitySink<TSink>(this IServiceCollection services)
        where TSink : class, IActivitySink
    {
        services.AddSingleton<IActivitySink, TSink>();
        return services;
    }

    /// <summary>
    /// Adds custom activity sink with factory
    /// </summary>
    public static IServiceCollection AddActivitySink(
        this IServiceCollection services,
        Func<IServiceProvider, IActivitySink> factory)
    {
        services.AddSingleton<IActivitySink>(factory);
        return services;
    }
}

/// <summary>
/// Custom sampler for agent tracing
/// </summary>
public class AgentSampler : Sampler
{
    private readonly SamplingOptions _options;
    private readonly Random _random = new();

    public AgentSampler(SamplingOptions options)
    {
        _options = options;
    }

    public override SamplingResult ShouldSample(in SamplingParameters samplingParameters)
    {
        // Always sample if sampling is disabled
        if (!_options.IsEnabled)
        {
            return new SamplingResult(SamplingDecision.RecordAndSample);
        }

        // Check for user-specific sampling
        var userId = samplingParameters.Tags?
            .FirstOrDefault(t => t.Key == AgentSemanticConventions.UserId).Value?.ToString();

        if (!string.IsNullOrEmpty(userId) && 
            _options.UserSamplingOverrides.TryGetValue(userId, out var userRate))
        {
            return ShouldSampleWithRate(userRate);
        }

        // Check for feature-specific sampling
        var featureTag = samplingParameters.Tags?
            .FirstOrDefault(t => t.Key == AgentSemanticConventions.FeatureType).Value?.ToString();

        if (!string.IsNullOrEmpty(featureTag) && 
            Enum.TryParse<Core.Models.FeatureType>(featureTag, out var feature) &&
            _options.FeatureSamplingRates.TryGetValue(feature, out var featureRate))
        {
            return ShouldSampleWithRate(featureRate);
        }

        // Use default sampling rate
        return ShouldSampleWithRate(_options.SamplingRate);
    }

    private SamplingResult ShouldSampleWithRate(double rate)
    {
        if (rate >= 1.0 || _random.NextDouble() < rate)
        {
            return new SamplingResult(SamplingDecision.RecordAndSample);
        }

        return new SamplingResult(SamplingDecision.Drop);
    }
}
