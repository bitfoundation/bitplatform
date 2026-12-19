using System.Reflection;

namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>
/// The params objects of an app's global <see cref="BitParams"/>: one of every params type of the core package that can
/// be made as it is, so every component of a page finds its own among them. Two of them can be changed: the one the
/// measured component reads, and one no component of the page reads.
/// </summary>
internal static class ParamsSet
{
    /// <summary>
    /// Every non-generic params type of the core package with a public parameterless constructor and a Style.
    /// </summary>
    public static IReadOnlyList<Type> Types { get; } = typeof(BitButton).Assembly.GetTypes()
        .Where(t => t.IsClass && t.IsAbstract is false && t.IsGenericTypeDefinition is false && t.IsPublic
                 && typeof(IBitComponentParams).IsAssignableFrom(t)
                 && t.GetConstructor(Type.EmptyTypes) is not null
                 && StyleOf(t) is not null)
        .OrderBy(t => t.FullName, StringComparer.Ordinal)
        .ToList();

    /// <summary>
    /// The params type the component reads: the type of its CascadingParameters, which a family's components share
    /// (BitCircleLoading reads BitLoadingParams). A component reading none of the set is refused, since changing its own
    /// params object would measure nothing.
    /// </summary>
    public static Type OwnTypeOf(Type componentType)
    {
        var type = componentType.GetProperty("CascadingParameters", BindingFlags.Public | BindingFlags.Instance)?.PropertyType;

        if (type is null || Types.Contains(type) is false)
        {
            throw new InvalidOperationException($"{componentType.Name} reads no params type of the set ({type?.Name ?? "no CascadingParameters"}), so its own params object cannot be changed.");
        }

        return type;
    }

    /// <summary>
    /// The params type of the page no measured component reads.
    /// </summary>
    public static Type OtherTypeOf(Type componentType)
    {
        var own = OwnTypeOf(componentType);

        return Types.First(t => t != own);
    }

    /// <summary>
    /// One params object of every type, the own one's and the other one's Style set from their versions.
    /// </summary>
    public static IReadOnlyList<IBitComponentParams> Build(Type componentType, int ownVersion, int otherVersion)
    {
        var own = OwnTypeOf(componentType);
        var other = OtherTypeOf(componentType);
        var list = new List<IBitComponentParams>(Types.Count);

        foreach (var type in Types)
        {
            var item = (IBitComponentParams)Activator.CreateInstance(type)!;

            if (type == own) StyleOf(type)!.SetValue(item, $"--own:{ownVersion}");
            if (type == other) StyleOf(type)!.SetValue(item, $"--other:{otherVersion}");

            list.Add(item);
        }

        return list;
    }

    private static PropertyInfo? StyleOf(Type type)
    {
        var property = type.GetProperty("Style", BindingFlags.Public | BindingFlags.Instance);

        return property is { CanWrite: true } && property.PropertyType == typeof(string) ? property : null;
    }
}
