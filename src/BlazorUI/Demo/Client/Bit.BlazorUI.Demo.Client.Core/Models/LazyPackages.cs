namespace Bit.BlazorUI.Demo.Client.Core.Models;

/// <summary>
/// The packages split out of Bit.BlazorUI.Extras, whose assemblies the WebAssembly client downloads with the pages showing
/// their components rather than as it starts.
/// </summary>
public static class LazyPackages
{
    public const string DataGrid = "Bit.BlazorUI.Extras.DataGrid";

    public const string Editors = "Bit.BlazorUI.Extras.Editors";

    public const string Pdf = "Bit.BlazorUI.Extras.Pdf";

    public const string Scheduling = "Bit.BlazorUI.Extras.Scheduling";

    /// <summary>The package the component page at an address needs, or null where it needs none of them.</summary>
    public static string? Of(string? url)
        => ComponentCatalog.Find(url)?.Package is { } package && package.StartsWith("Bit.BlazorUI.Extras.", StringComparison.Ordinal) ? package : null;

    /// <summary>
    /// The package the page the app is opened at shows right away: its component's, or the data grid's on the home page,
    /// whose showcase opens on it.
    /// </summary>
    public static string? OfFirstPage(string uri) => Of(uri) ?? (new Uri(uri).AbsolutePath is "/" ? DataGrid : null);
}
