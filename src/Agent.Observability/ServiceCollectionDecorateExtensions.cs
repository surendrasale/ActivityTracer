using Microsoft.Extensions.DependencyInjection;

namespace Agent.Observability;

/// <summary>
/// Minimal DI decorator helper for Microsoft.Extensions.DependencyInjection.
/// Lets you wrap existing services without changing call sites.
/// </summary>
public static class ServiceCollectionDecorateExtensions
{
    public static IServiceCollection Decorate<TService>(
        this IServiceCollection services,
        Func<IServiceProvider, TService, TService> decorator)
        where TService : class
    {
        // Find the last registration of TService (common DI behavior).
        var descriptor = services.LastOrDefault(s => s.ServiceType == typeof(TService));
        if (descriptor is null)
            throw new InvalidOperationException($"Service type {typeof(TService).FullName} is not registered and cannot be decorated.");

        // Replace existing registration with a factory that creates the original implementation ("inner")
        // and then wraps it in a decorator.
        services.Remove(descriptor);
        services.Add(new ServiceDescriptor(typeof(TService), sp =>
        {
            var inner = CreateInner<TService>(sp, descriptor);
            return decorator(sp, inner);
        }, descriptor.Lifetime));

        return services;
    }

    private static TService CreateInner<TService>(IServiceProvider sp, ServiceDescriptor descriptor)
        where TService : class
    {
        if (descriptor.ImplementationInstance is not null)
        {
            return (TService)descriptor.ImplementationInstance;
        }

        if (descriptor.ImplementationFactory is not null)
        {
            return (TService)descriptor.ImplementationFactory(sp)!;
        }

        if (descriptor.ImplementationType is not null)
        {
            return (TService)ActivatorUtilities.CreateInstance(sp, descriptor.ImplementationType);
        }

        throw new InvalidOperationException("Unsupported ServiceDescriptor; no implementation was found.");
    }
}

