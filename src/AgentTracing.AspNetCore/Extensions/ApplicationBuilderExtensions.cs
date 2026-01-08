using AgentTracing.AspNetCore.Middleware;
using AgentTracing.Core.Abstractions;
using AgentTracing.Decorators;
using AgentTracing.OpenTelemetry;
using AgentTracing.Storage;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;

namespace AgentTracing.AspNetCore.Extensions;

/// <summary>
/// Extension methods for configuring agent tracing in ASP.NET Core applications
/// </summary>
public static class ApplicationBuilderExtensions
{
    /// <summary>
    /// Adds the agent tracing middleware to the pipeline
    /// </summary>
    public static IApplicationBuilder UseAgentTracing(this IApplicationBuilder app)
    {
        return app.UseMiddleware<AgentTracingMiddleware>();
    }

    /// <summary>
    /// Adds the agent tracing middleware with custom options
    /// </summary>
    public static IApplicationBuilder UseAgentTracing(
        this IApplicationBuilder app,
        Action<AgentTracingMiddlewareOptions> configureOptions)
    {
        var options = new AgentTracingMiddlewareOptions();
        configureOptions(options);

        app.ApplicationServices
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<AgentTracingMiddlewareOptions>>()
            .Value.ExcludedPaths = options.ExcludedPaths;

        return app.UseMiddleware<AgentTracingMiddleware>();
    }
}

/// <summary>
/// Extension methods for configuring agent tracing services
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds complete agent tracing infrastructure
    /// </summary>
    public static IServiceCollection AddAgentTracingInfrastructure(
        this IServiceCollection services,
        Action<AgentTracingBuilder> configure)
    {
        var builder = new AgentTracingBuilder(services);
        configure(builder);
        return services;
    }
}

/// <summary>
/// Builder for configuring agent tracing
/// </summary>
public class AgentTracingBuilder
{
    private readonly IServiceCollection _services;

    public AgentTracingBuilder(IServiceCollection services)
    {
        _services = services;
    }

    /// <summary>
    /// Configures core tracing options
    /// </summary>
    public AgentTracingBuilder ConfigureOptions(Action<AgentTracingOptions> configure)
    {
        _services.Configure(configure);
        return this;
    }

    /// <summary>
    /// Configures middleware options
    /// </summary>
    public AgentTracingBuilder ConfigureMiddleware(Action<AgentTracingMiddlewareOptions> configure)
    {
        _services.Configure(configure);
        return this;
    }

    /// <summary>
    /// Adds OpenTelemetry tracing
    /// </summary>
    public AgentTracingBuilder AddOpenTelemetry(Action<TracerProviderBuilder>? configureTracing = null)
    {
        _services.AddAgentOpenTelemetry(configureTracing: configureTracing);
        return this;
    }

    /// <summary>
    /// Adds console activity sink
    /// </summary>
    public AgentTracingBuilder AddConsoleSink(bool structured = false)
    {
        _services.AddConsoleActivitySink(structured);
        return this;
    }

    /// <summary>
    /// Adds database activity sink
    /// </summary>
    public AgentTracingBuilder AddDatabaseSink()
    {
        _services.AddDatabaseActivitySink();
        return this;
    }

    /// <summary>
    /// Adds PostgreSQL storage
    /// </summary>
    public AgentTracingBuilder UsePostgreSql(string connectionString)
    {
        _services.AddPostgreSqlTraceStorage(connectionString);
        return this;
    }

    /// <summary>
    /// Adds in-memory storage (for development/testing)
    /// </summary>
    public AgentTracingBuilder UseInMemoryStorage()
    {
        _services.AddInMemoryTraceStorage();
        return this;
    }

    /// <summary>
    /// Adds Redis caching
    /// </summary>
    public AgentTracingBuilder UseRedisCache(string connectionString)
    {
        _services.AddRedisTraceCache(connectionString);
        return this;
    }

    /// <summary>
    /// Adds automatic cleanup service
    /// </summary>
    public AgentTracingBuilder AddCleanupService(int retentionDays = 30)
    {
        _services.AddTraceCleanupService(retentionDays);
        return this;
    }

    /// <summary>
    /// Registers core tracing services
    /// </summary>
    public AgentTracingBuilder AddCoreServices()
    {
        _services.AddAgentTracing();
        return this;
    }
}
