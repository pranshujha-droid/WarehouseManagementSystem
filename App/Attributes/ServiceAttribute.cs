namespace PharmaWms.Domain.Attributes;

public enum ServiceLifetimeKind
{
    Scoped = 0,
    Singleton = 1,
    Transient = 2
}

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ServiceAttribute(ServiceLifetimeKind lifetime = ServiceLifetimeKind.Scoped) : Attribute
{
    public ServiceLifetimeKind Lifetime { get; } = lifetime;
}
