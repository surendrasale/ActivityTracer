using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Enrichers.Span;

namespace Agent.Observability;

public static class AgentObservabilityExtensions
{
    public static WebApplicationBuilder AddAgentObservability(this WebApplicationBuilder builder)
    {
        var options = new AgentObservabilityOptions();
        builder.Configuration.GetSection("AgentObservability").Bind(options);
        options.Environment = builder.Environment.EnvironmentName;

        // Structured logs (stdout) + correlation with trace/span.
        builder.Host.UseSerilog((ctx, services, cfg) =>
        {
            cfg
                .ReadFrom.Configuration(ctx.Configuration)
                .Enrich.FromLogContext()
                // Adds trace/span correlation fields to each log line.
                .Enrich.WithSpan()
                .WriteTo.Console();
        });

        // Tracing (distributed).
        builder.Services.AddHttpContextAccessor();
        builder.Services
            .AddOpenTelemetry()
            .WithTracing(tracing =>
            {
                var resource = ResourceBuilder
                    .CreateDefault()
                    .AddService(serviceName: options.ServiceName, serviceVersion: GetServiceVersion())
                    .AddAttributes(new[]
                    {
                        new KeyValuePair<string, object>("deployment.environment", options.Environment),
                    });

                tracing
                    .SetResourceBuilder(resource)
                    .AddAspNetCoreInstrumentation(o =>
                    {
                        o.RecordException = true;
                        o.EnrichWithHttpRequest = (activity, request) =>
                        {
                            // If you have auth, populate enduser/tenant here too.
                            if (request.Headers.TryGetValue(CorrelationMiddleware.SessionHeader, out var sid))
                                activity.SetTag(AgentTags.SessionId, sid.ToString());
                            if (request.Headers.TryGetValue(CorrelationMiddleware.FeatureHeader, out var feature))
                                activity.SetTag(AgentTags.Feature, feature.ToString());
                            if (request.Headers.TryGetValue(CorrelationMiddleware.UserHeader, out var uid))
                                activity.SetTag(AgentTags.UserId, uid.ToString());
                            if (request.Headers.TryGetValue(CorrelationMiddleware.TenantHeader, out var tid))
                                activity.SetTag(AgentTags.TenantId, tid.ToString());
                        };
                    })
                    .AddHttpClientInstrumentation(o => o.RecordException = true)
                    .AddSource(AgentTelemetry.ActivitySourceName)
                    .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(options.TraceSamplingRatio)));

                if (options.EnableConsoleExporter)
                {
                    tracing.AddConsoleExporter();
                }

                if (!string.IsNullOrWhiteSpace(options.OtlpEndpoint))
                {
                    tracing.AddOtlpExporter(otlp =>
                    {
                        otlp.Endpoint = new Uri(options.OtlpEndpoint);
                    });
                }
            });

        // Middleware to ensure session + logging scope correlation even when upstream is missing headers.
        builder.Services.AddSingleton<CorrelationMiddleware>();
        builder.Services.AddSingleton<IAgentContextAccessor, HttpContextAgentContextAccessor>();

        return builder;
    }

    public static IApplicationBuilder UseAgentObservability(this IApplicationBuilder app)
    {
        return app.UseMiddleware<CorrelationMiddleware>();
    }

    private static string GetServiceVersion()
    {
        var asm = typeof(AssemblyMarker).Assembly;
        return asm.GetName().Version?.ToString() ?? "0.0.0";
    }
}

