using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Bit.BevTools;

/// <summary>
/// Recognizes a factory Bit.SourceGenerators wrote for a registration by type (<c>AddScoped&lt;TService, TImplementation&gt;()</c>
/// in a project that references it, where the container builds services through reflection): a static method of its
/// generated <c>ServiceFactoryInterceptors</c> class that calls the implementation's one public constructor and resolves
/// each parameter the way the container would. Its dependencies are that constructor's, so the graph reads them from it as
/// it does for the registration the factory stands in for; any other factory stays opaque.
/// </summary>
internal static class BevToolsGeneratedServiceFactory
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
            // Native AOT without the method's metadata: the factory stays opaque
            return null;
        }

        // Told by the namespace and the class the generator writes it in, which trimming keeps as they are, unlike
        // the class's [GeneratedCode]. The constructor it calls is read through reflection, which Native AOT may have no
        // metadata for: without the one public constructor in sight, the factory stays opaque rather than show none.
        return method is { IsStatic: true, DeclaringType: { Namespace: "Bit.SourceGenerators.Generated" } declaringType }
               && declaringType.Name.EndsWith("ServiceFactoryInterceptors", StringComparison.Ordinal)
               && HasOnePublicConstructor(method.ReturnType)
            ? method.ReturnType
            : null;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Reads the constructors a generated factory calls, which are kept because it calls them; one that isn't in sight makes the factory opaque.")]
    private static bool HasOnePublicConstructor(Type type)
        => type.GetConstructors(BindingFlags.Public | BindingFlags.Instance).Length == 1;
}
