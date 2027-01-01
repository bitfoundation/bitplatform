using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Bit.BlazorUI.Tests;

/// <summary>
/// The bit BlazorUI packages the contract tests read, named once: a test that walks the packages' sources or assemblies
/// takes its list from here rather than writing one of its own.
/// </summary>
/// <remarks>
/// A contract test reads the packages it lists and nothing else, so a package missing from a hand-written list is one
/// whose components escape the contract without anything failing. A package split out of Extras goes into
/// <see cref="ExtrasSplits"/> - its folder, beside Bit.BlazorUI.Extras, is what <see cref="SourceFiles"/> reads - and
/// every list below takes it from there; <c>BitPackagesTests</c> fails on a <c>Bit.BlazorUI.Extras.*</c> folder that is
/// not in it, and on a name here the test project cannot load.
/// </remarks>
internal static class BitPackages
{
    public const string Core = "Bit.BlazorUI";

    public const string Extras = "Bit.BlazorUI.Extras";

    public const string AI = "Bit.BlazorUI.AI";

    public const string Legacy = "Bit.BlazorUI.Legacy";

    public const string Assets = "Bit.BlazorUI.Assets";

    /// <summary>
    /// The packages split out of Bit.BlazorUI.Extras (<c>Bit.BlazorUI.Extras.*</c>): each references the core alone, as the
    /// AI package does, so a WebAssembly app can lazy-load it with the pages that use it.
    /// </summary>
    public static readonly string[] ExtrasSplits = ["Bit.BlazorUI.Extras.Chart", "Bit.BlazorUI.Extras.DataGrid", "Bit.BlazorUI.Extras.Editors",
                                                  "Bit.BlazorUI.Extras.FileManager", "Bit.BlazorUI.Extras.Pdf", "Bit.BlazorUI.Extras.Scheduling"];

    /// <summary>Bit.BlazorUI.Extras and the packages split out of it.</summary>
    public static readonly string[] ExtrasFamily = [Extras, .. ExtrasSplits];

    /// <summary>The packages built over the core one, whose scripts call the core's through a declaration of their own.</summary>
    public static readonly string[] OverCore = [.. ExtrasFamily, AI];

    /// <summary>Every maintained package of components: the core, Extras and the packages split out of it, and AI.</summary>
    public static readonly string[] Components = [Core, .. ExtrasFamily, AI];

    /// <summary><see cref="Components"/> and the Legacy package, for a contract Legacy still keeps.</summary>
    public static readonly string[] ComponentsAndLegacy = [Core, .. ExtrasFamily, Legacy, AI];

    /// <summary>The assemblies of <see cref="Components"/>.</summary>
    public static Assembly[] ComponentAssemblies => [.. Components.Select(Assembly.Load)];

    /// <summary>The assemblies of <see cref="ComponentsAndLegacy"/>.</summary>
    public static Assembly[] ComponentAssembliesAndLegacy => [.. ComponentsAndLegacy.Select(Assembly.Load)];

    /// <summary>The assemblies of <see cref="ExtrasFamily"/>.</summary>
    public static Assembly[] ExtrasFamilyAssemblies => [.. ExtrasFamily.Select(Assembly.Load)];

    /// <summary>A list of names as the rows of a <c>[DynamicData]</c> test, one package per row.</summary>
    public static IEnumerable<object[]> Rows(IEnumerable<string> packages) => packages.Select(package => new object[] { package });
}
