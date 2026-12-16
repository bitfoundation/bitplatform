namespace Bit.BlazorUI.Demo.Client.Core.Pages.Iconography;

/// <summary>
/// One icon set of Bit.BlazorUI.Icons: Fabric MDL2's, which every BitIconName is drawn with, or one re-drawing those names
/// under <c>bit-icons="Id"</c> from a stylesheet and a font of its own.
/// </summary>
public sealed record IconSetInfo(string? Id, string Title, string DesignSystem, string Source, string License, string Stylesheet, string Section)
{
    /// <summary>The value of the bit-icons attribute that turns the set on, or null for Fabric MDL2's.</summary>
    public string? Attribute => Id;

    public bool IsFabric => Id is null;
}

/// <summary>
/// The icon sets of Bit.BlazorUI.Icons and which BitIconName names each one re-draws - the generated half reads that out of
/// the sets' stylesheets at build time (MSBuild/DemoIconSets.targets).
/// </summary>
public static partial class IconSetCatalog
{
    public static IReadOnlyList<IconSetInfo> Sets { get; } =
    [
        new(null, "Fabric MDL2", "Fluent (Office)", "Microsoft's Fabric MDL2 font", "Microsoft", "bit.blazorui.icons.css", "browse"),
        new("fluent", "Fluent 2", "Fluent 2", "Fluent UI System Icons", "MIT", "bit.blazorui.icons.fluent.css", "fluent"),
        new("material", "Material", "Material 3", "Material Symbols, Outlined", "Apache 2.0", "bit.blazorui.icons.material.css", "material"),
        new("phosphor", "Phosphor", "Apple-like", "Phosphor Icons, Regular", "MIT", "bit.blazorui.icons.phosphor.css", "phosphor"),
        new("fontawesome", "Font Awesome", "Font Awesome", "Font Awesome Free, Solid", "CC BY 4.0 / SIL OFL 1.1", "bit.blazorui.icons.fontawesome.css", "fontawesome"),
        new("bootstrap", "Bootstrap", "Bootstrap", "Bootstrap Icons", "MIT", "bit.blazorui.icons.bootstrap.css", "bootstrap"),
    ];

    /// <summary>The sets re-drawing the names, without Fabric MDL2's.</summary>
    public static IReadOnlyList<IconSetInfo> OtherSets { get; } = [.. Sets.Where(s => s.IsFabric is false)];

    private static readonly Dictionary<string, HashSet<string>> _mapped = OtherSets.ToDictionary(s => s.Id!, s => Split(MappedNames(s.Id!)));

    private static readonly Dictionary<string, HashSet<string>> _filled = OtherSets.ToDictionary(s => s.Id!, s => Split(FilledNames(s.Id!)));

    public static IconSetInfo Find(string? id) => Sets.FirstOrDefault(s => s.Id == id) ?? Sets[0];

    /// <summary>Whether the set draws the name with a glyph of its own, rather than leaving it to Fabric MDL2.</summary>
    public static bool Draws(string? set, string name) => set is null || (_mapped.TryGetValue(set, out var names) && names.Contains(name));

    /// <summary>Whether the set has a filled glyph for the name, which <c>bit-icon-filled</c> draws.</summary>
    public static bool HasFilled(string? set, string name) => set is not null && _filled.TryGetValue(set, out var names) && names.Contains(name);

    /// <summary>How many names the set re-draws, and how many of those with a filled glyph.</summary>
    public static (int Drawn, int Filled) Count(string? set)
        => set is null ? (IconCatalog.Items.Count, 0) : (_mapped.GetValueOrDefault(set)?.Count ?? 0, _filled.GetValueOrDefault(set)?.Count ?? 0);

    private static HashSet<string> Split(string names) => new(names.Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);

    private static partial string MappedNames(string set);

    private static partial string FilledNames(string set);
}
