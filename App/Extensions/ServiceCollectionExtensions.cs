using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using PharmaWms.Domain.Attributes;

namespace PharmaWms.Infrastructure.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAnnotatedServices(
        this IServiceCollection services,
        params Assembly[] assemblies)
    {
        foreach (var assembly in assemblies.Distinct())
        {
            var types = assembly.GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false } &&
                            t.GetCustomAttribute<ServiceAttribute>() is not null);

            foreach (var implType in types)
            {
                var attr = implType.GetCustomAttribute<ServiceAttribute>()!;
                var lifetime = attr.Lifetime switch
                {
                    ServiceLifetimeKind.Singleton => ServiceLifetime.Singleton,
                    ServiceLifetimeKind.Transient => ServiceLifetime.Transient,
                    _ => ServiceLifetime.Scoped
                };

                var interfaces = implType.GetInterfaces()
                    .Where(i => i != typeof(IDisposable) && i != typeof(IAsyncDisposable))
                    .ToList();

                if (interfaces.Count == 0)
                {
                    services.Add(new ServiceDescriptor(implType, implType, lifetime));
                    continue;
                }

                foreach (var iface in interfaces)
                {
                    services.Add(new ServiceDescriptor(iface, implType, lifetime));
                }
            }
        }

        return services;
    }
}
