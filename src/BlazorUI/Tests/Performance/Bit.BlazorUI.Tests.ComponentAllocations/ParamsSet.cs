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
    /// The params type the component reads, by the convention of the packages (BitButton reads BitButtonParams).
    /// </summary>
    public static Type? OwnTypeOf(Type componentType) => Types.FirstOrDefault(t => t.Name == componentType.Name + "Params");

    /// <summary>
    /// The params type of the page no measured component reads.
    /// </summary>
    public static Type OtherTypeOf(Type componentType) => Types.First(t => t != OwnTypeOf(componentType));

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
