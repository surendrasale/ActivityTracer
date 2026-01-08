using AgentTracing.Core.Abstractions;
using AgentTracing.Decorators.ServiceDecorators;
using Castle.DynamicProxy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace AgentTracing.Decorators;

/// <summary>
/// Extension methods for registering traced service decorators
/// </summary>
public static class DecoratorServiceCollectionExtensions
{
    private static readonly ProxyGenerator _proxyGenerator = new();

    /// <summary>
    /// Decorates a service with automatic tracing using Castle DynamicProxy
    /// </summary>
    public static IServiceCollection DecorateWithTracing<TService>(
        this IServiceCollection services,
        TracingInterceptorOptions? options = null)
        where TService : class
    {
        // Find existing registration
        var descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(TService));
        if (descriptor == null)
        {
            throw new InvalidOperationException(
                $"Service {typeof(TService).Name} must be registered before decorating with tracing");
        }

        // Remove original registration
        services.Remove(descriptor);

        // Add decorated registration
        services.Add(new ServiceDescriptor(
            typeof(TService),
            sp =>
            {
                var inner = CreateInstance<TService>(sp, descriptor);
                var tracer = sp.GetRequiredService<IAgentTracer>();
                var logger = sp.GetRequiredService<ILogger<TracingInterceptor>>();
                var interceptor = new TracingInterceptor(tracer, logger, options);

                if (typeof(TService).IsInterface)
                {
                    return _proxyGenerator.CreateInterfaceProxyWithTarget<TService>(inner, interceptor);
                }
                else
                {
                    return _proxyGenerator.CreateClassProxyWithTarget<TService>(inner, interceptor);
                }
            },
            descriptor.Lifetime));

        return services;
    }

    /// <summary>
    /// Adds traced LLM service decorator
    /// </summary>
    public static IServiceCollection AddTracedLLMService<TImplementation>(
        this IServiceCollection services,
        LLMTracingOptions? options = null,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TImplementation : class, ILLMService
    {
        services.Add(new ServiceDescriptor(typeof(TImplementation), typeof(TImplementation), lifetime));

        services.Add(new ServiceDescriptor(
            typeof(ILLMService),
            sp =>
            {
                var inner = sp.GetRequiredService<TImplementation>();
                var tracer = sp.GetRequiredService<IAgentTracer>();
                var logger = sp.GetRequiredService<ILogger<TracedLLMService>>();
                return new TracedLLMService(inner, tracer, logger, options);
            },
            lifetime));

        return services;
    }

    /// <summary>
    /// Decorates an existing LLM service with tracing
    /// </summary>
    public static IServiceCollection DecorateWithTracedLLMService(
        this IServiceCollection services,
        LLMTracingOptions? options = null)
    {
        var descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(ILLMService));
        if (descriptor == null)
        {
            throw new InvalidOperationException(
                "ILLMService must be registered before decorating with tracing");
        }

        services.Remove(descriptor);

        services.Add(new ServiceDescriptor(
            typeof(ILLMService),
            sp =>
            {
                var inner = CreateInstance<ILLMService>(sp, descriptor);
                var tracer = sp.GetRequiredService<IAgentTracer>();
                var logger = sp.GetRequiredService<ILogger<TracedLLMService>>();
                return new TracedLLMService(inner, tracer, logger, options);
            },
            descriptor.Lifetime));

        return services;
    }

    /// <summary>
    /// Adds traced embedding service decorator
    /// </summary>
    public static IServiceCollection AddTracedEmbeddingService<TImplementation>(
        this IServiceCollection services,
        EmbeddingTracingOptions? options = null,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TImplementation : class, IEmbeddingService
    {
        services.Add(new ServiceDescriptor(typeof(TImplementation), typeof(TImplementation), lifetime));

        services.Add(new ServiceDescriptor(
            typeof(IEmbeddingService),
            sp =>
            {
                var inner = sp.GetRequiredService<TImplementation>();
                var tracer = sp.GetRequiredService<IAgentTracer>();
                var logger = sp.GetRequiredService<ILogger<TracedEmbeddingService>>();
                return new TracedEmbeddingService(inner, tracer, logger, options);
            },
            lifetime));

        return services;
    }

    /// <summary>
    /// Decorates an existing embedding service with tracing
    /// </summary>
    public static IServiceCollection DecorateWithTracedEmbeddingService(
        this IServiceCollection services,
        EmbeddingTracingOptions? options = null)
    {
        var descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(IEmbeddingService));
        if (descriptor == null)
        {
            throw new InvalidOperationException(
                "IEmbeddingService must be registered before decorating with tracing");
        }

        services.Remove(descriptor);

        services.Add(new ServiceDescriptor(
            typeof(IEmbeddingService),
            sp =>
            {
                var inner = CreateInstance<IEmbeddingService>(sp, descriptor);
                var tracer = sp.GetRequiredService<IAgentTracer>();
                var logger = sp.GetRequiredService<ILogger<TracedEmbeddingService>>();
                return new TracedEmbeddingService(inner, tracer, logger, options);
            },
            descriptor.Lifetime));

        return services;
    }

    /// <summary>
    /// Adds traced knowledge base service decorator
    /// </summary>
    public static IServiceCollection AddTracedKnowledgeBaseService<TImplementation>(
        this IServiceCollection services,
        KnowledgeBaseTracingOptions? options = null,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TImplementation : class, IKnowledgeBaseService
    {
        services.Add(new ServiceDescriptor(typeof(TImplementation), typeof(TImplementation), lifetime));

        services.Add(new ServiceDescriptor(
            typeof(IKnowledgeBaseService),
            sp =>
            {
                var inner = sp.GetRequiredService<TImplementation>();
                var tracer = sp.GetRequiredService<IAgentTracer>();
                var logger = sp.GetRequiredService<ILogger<TracedKnowledgeBaseService>>();
                return new TracedKnowledgeBaseService(inner, tracer, logger, options);
            },
            lifetime));

        return services;
    }

    /// <summary>
    /// Adds traced tool service decorator
    /// </summary>
    public static IServiceCollection AddTracedToolService<TImplementation>(
        this IServiceCollection services,
        ToolTracingOptions? options = null,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TImplementation : class, IToolService
    {
        services.Add(new ServiceDescriptor(typeof(TImplementation), typeof(TImplementation), lifetime));

        services.Add(new ServiceDescriptor(
            typeof(IToolService),
            sp =>
            {
                var inner = sp.GetRequiredService<TImplementation>();
                var tracer = sp.GetRequiredService<IAgentTracer>();
                var logger = sp.GetRequiredService<ILogger<TracedToolService>>();
                return new TracedToolService(inner, tracer, logger, options);
            },
            lifetime));

        return services;
    }

    private static T CreateInstance<T>(IServiceProvider sp, ServiceDescriptor descriptor)
        where T : class
    {
        if (descriptor.ImplementationInstance != null)
        {
            return (T)descriptor.ImplementationInstance;
        }

        if (descriptor.ImplementationFactory != null)
        {
            return (T)descriptor.ImplementationFactory(sp);
        }

        if (descriptor.ImplementationType != null)
        {
            return (T)ActivatorUtilities.CreateInstance(sp, descriptor.ImplementationType);
        }

        throw new InvalidOperationException($"Cannot create instance of {typeof(T).Name}");
    }
}
