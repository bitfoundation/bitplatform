using System;
using System.Linq;
using Bit.BlazorUI.Build;

namespace Bit.BlazorUI.Tests.Utils.Trimming;

/// <summary>
/// The icon stylesheets of Bit.BlazorUI.Icons, as its manifest names them: Fabric MDL2's, and one per icon set re-drawing
/// the same BitIconName names under bit-icons="&lt;set&gt;", each with a font of its own.
/// </summary>
internal static class BitIconStylesheets
{
    public const string Package = "Bit.BlazorUI.Icons";

    public const string Fabric = "styles/bit.blazorui.icons.css";

    /// <summary>The icon sets re-drawing BitIconName, as the bit-icons attribute names them.</summary>
    public static readonly string[] Sets = ["fluent", "material", "phosphor", "fontawesome", "bootstrap"];

    private static readonly Lazy<PackageAssets> _assets = new(() => PackageAssets.Load(SourceFiles.GetPath(Package, "obj", "bit-assets")));

    public static PackageAssets Assets => _assets.Value;

    /// <summary>The stylesheet of an icon set ("styles/bit.blazorui.icons.fluent.css").</summary>
    public static string Of(string set) => $"styles/bit.blazorui.icons.{set}.css";

    public static IconSet Set(string bundle) => Assets.IconSets.Single(s => s.Bundle == bundle);

    /// <summary>The section of THIRD-PARTY-NOTICES.txt an icon set's update script writes.</summary>
    public static string Notice(string set)
    {
        var notices = SourceFiles.Read(Package, "THIRD-PARTY-NOTICES.txt").Replace("\r\n", "\n");
        var begin = $"==== BEGIN {set} ====\n";
        var from = notices.IndexOf(begin, StringComparison.Ordinal);
        var to = notices.IndexOf($"\n==== END {set} ====", StringComparison.Ordinal);
        if (from < 0 || to < from) throw new InvalidOperationException($"THIRD-PARTY-NOTICES.txt has no section of the {set} icon set.");
        return notices.Substring(from + begin.Length, to - from - begin.Length);
    }
}
