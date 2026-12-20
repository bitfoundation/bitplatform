using System.Reflection;

namespace Bit.Bsqlite;

/// <summary>
/// Recognizes a factory Bit.SourceGenerators wrote for a registration by type: in an app that references it, and where
/// the container builds services through reflection (a Blazor Hybrid app on iOS, Native AOT),
/// <c>AddScoped&lt;IBsqliteStorageProvider, BsqliteFileSystemStorageProvider&gt;()</c> registers a static method of the
/// generated <c>ServiceFactoryInterceptors</c> class, which calls the implementation's constructor, instead of the type.
/// It is the registration by type all the same.
/// </summary>
internal static class BsqliteGeneratedServiceFactory
{
    public static Type? ImplementationOf(Func<IServiceProvider, object>? factory)
    {
        if (factory is null || factory.Target is not null)
        {
            return null;
        }

        MethodInfo method;
        try
        {
            method = factory.Method;
        }
        catch (NotSupportedException)
        {
            // Native AOT without the method's metadata
            return null;
        }

        // Told by the namespace and the class the generator writes it in, which trimming keeps as they are, unlike
        // the class's [GeneratedCode].
        return method is { IsStatic: true, DeclaringType: { Namespace: "Bit.SourceGenerators.Generated" } declaringType }
               && declaringType.Name.EndsWith("ServiceFactoryInterceptors", StringComparison.Ordinal)
            ? method.ReturnType
            : null;
    }
}
