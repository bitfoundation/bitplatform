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

    /// <summary>
    /// What the viewer reads a PDF's compressed streams with, downloaded with the Pdf package: nothing the site starts with
    /// uses it.
    /// </summary>
    public static readonly string[] PdfAssemblies = [Pdf, Compression];

    private const string Compression = "System.IO.Compression";

    /// <summary>
    /// The assemblies the component page at an address needs, none where it shows nothing of these packages: the package's,
    /// with the one of .NET the grid's Excel export and the PDF viewer alone use.
    /// </summary>
    public static string[] Of(string? url)
        => ComponentCatalog.Find(url)?.Package is { } package && package.StartsWith("Bit.BlazorUI.Extras.", StringComparison.Ordinal)
            ? package is DataGrid or Pdf ? [package, Compression] : [package]
            : [];

    /// <summary>
    /// The assemblies the page the app is opened at shows right away: its component's, or the data grid's on the home page,
    /// whose showcase opens on it - a grid that exports nothing, so the package alone.
    /// </summary>
    public static string[] OfFirstPage(string uri) => new Uri(uri).AbsolutePath is "/" ? [DataGrid] : Of(uri);
}
