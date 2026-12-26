using System.Diagnostics.CodeAnalysis;
using Autofac;

public sealed class Entity(object value)
{
    public object Value { get; } = value;
}

static class Factories
{
    public static IContainer Create()
    {
        var builder = new ContainerBuilder();
        Register<Entity>(builder);
        return builder.Build();
    }

    static void Register<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>(
        ContainerBuilder builder) where T : class
    {
        builder.RegisterType<T>();
    }

    public static Entity Spawn(ILifetimeScope scope)
    {
        var value = new object();
        var entity = scope.Resolve<Func<object, Entity>>()(value);
        if (!ReferenceEquals(entity.Value, value))
            throw new InvalidOperationException("Autofac did not pass the factory argument to Entity.");
        return entity;
    }
}
