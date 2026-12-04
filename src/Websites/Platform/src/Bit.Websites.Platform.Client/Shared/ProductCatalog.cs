namespace Bit.Websites.Platform.Client.Shared;

public sealed record ProductLink(string Title, string Description, string Url, bool External = false, bool Disabled = false);

/// <summary>
/// What the header's Products menu lists, in its order: bit Fabric and its Workbench first, written for the people who
/// come from bitfabric.co, then BlazorUI, then the toolings for developers in a submenu of their own.
/// </summary>
public static class ProductCatalog
{
    public static readonly ProductLink BitFabric = new("bit Fabric", "Build with AI. Own everything.", Urls.BitFabric, External: true);

    /// <summary>The Workbench every bit Fabric project gets, its three parts in its demo, with bitfabric.co's own lines.</summary>
    public static readonly ProductLink[] Workbench =
    [
        new("Pages", "Your AI designs with real components before it builds the rest", Urls.WorkbenchPages, External: true),
        new("Progress", "Not a black-and-white chat: see each step and give feedback", Urls.WorkbenchProgress, External: true),
        new("Boards (Artifacts)", "Interactive product docs for your decisions", Urls.WorkbenchBoards, External: true),
    ];

    public static readonly ProductLink BlazorUI = new("BlazorUI", "Polished, ready-made screens on every device", Urls.BlazorUI, External: true);

    public static readonly ProductLink[] Toolings =
    [
        new("Butil", "Blazor utils for browser APIs", Urls.Butil, External: true),
        new("Bswup", "Blazor PWA on steroids", Urls.Bswup, External: true),
        new("Brouter", "Modern declarative Blazor router", Urls.Brouter, External: true),
        new("Minifier", "Smaller Blazor WebAssembly downloads", Urls.Minifier),
        new("BlazorES2019", "Blazor apps on older browsers", Urls.BlazorES2019),
        new("Code Analyzers", "Best practices checked as you type", Urls.CodeAnalyzers),
        new("Source Generators", "Less code to write and review", Urls.SourceGenerators),
    ];
}
