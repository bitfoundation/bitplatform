using Microsoft.Extensions.DependencyInjection;

namespace Bit.BevTools;

public sealed class BevToolsServiceInfo
{
    public required int Index { get; init; }

    public required Type ServiceType { get; init; }

    public required string ServiceTypeName { get; init; }

    public required ServiceLifetime Lifetime { get; init; }

    public Type? ImplementationType { get; init; }

    public required string ImplementationName { get; init; }

    /// <summary>"Type", "Factory" or "Instance".</summary>
    public required string RegistrationKind { get; init; }

    /// <summary>
    /// A factory Bit.SourceGenerators wrote for a registration by type, which calls the one public constructor of
    /// <see cref="ImplementationType"/>: its dependencies are read from that constructor, as for a "Type" registration.
    /// </summary>
    public bool IsGeneratedFactory { get; init; }

    /// <summary>
    /// The constructor the container calls takes a keyed service (<see cref="FromKeyedServicesAttribute"/>), which the graph
    /// can't tell from an unkeyed registration of the same type: its dependencies are left unknown.
    /// </summary>
    public bool HasKeyedConstructorParameters { get; internal set; }

    /// <summary>Whether <see cref="Dependencies"/> come from the constructor the container calls, rather than being unknown.</summary>
    public bool HasInspectableConstructor => (RegistrationKind == "Type" || IsGeneratedFactory) && HasKeyedConstructorParameters is false;

    public bool IsKeyed { get; init; }

    public string? Namespace { get; init; }

    public bool IsFramework { get; init; }

    /// <summary>Constructor dependencies of the implementation type (only resolvable when <see cref="HasInspectableConstructor"/>).</summary>
    public List<BevToolsServiceInfo> Dependencies { get; } = [];

    public List<string> UnresolvedDependencies { get; } = [];

    /// <summary>The constructor's parameters that <see cref="Dependencies"/> come from: an <c>IEnumerable&lt;T&gt;</c> is one, however many registrations it is.</summary>
    internal int DependencyParameterCount { get; set; }

    public List<BevToolsServiceInfo> Consumers { get; } = [];

    /// <summary>True when this registration is shadowed by a later registration of the same service type.</summary>
    public bool IsShadowed { get; set; }

    public int SubtreeSize { get; set; }
}
