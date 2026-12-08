namespace Bit.Websites.Platform.Client.Shared;

public sealed record ProductLink(string Title, string Description, string Url, bool External = false, bool Disabled = false);

/// <summary>
/// What the header's Products menu lists, in its order: bit Fabric and its Workbench first, written for the people who
/// come from bitfabric.co, then the tech behind bit Fabric for curious developers: BlazorUI, Butil, Brouter and Bswup, then the
/// utilities and the toolings, each in a submenu.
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

    /// <summary>The libraries the tech behind bit Fabric starts with, ahead of the utilities and the toolings.</summary>
    public static readonly ProductLink[] Core =
    [
        new("BlazorUI", "Polished, ready-made screens on every device", Urls.BlazorUI, External: true),
        new("Butil", "130+ device and browser features, from the camera to the clipboard", Urls.Butil, External: true),
        new("Brouter", "Makes even the most advanced navigation between pages possible", Urls.Brouter, External: true),
        new("Bswup", "An app users install from the browser, that updates itself", Urls.Bswup, External: true),
    ];

    /// <summary>
    /// The libraries under src/Utilities, each with what it gives an app's business.
    /// Ordered by how much their own sites show someone who isn't a developer: an image editor before state management.
    /// </summary>
    public static readonly ProductLink[] Utilities =
    [
        new("Bmage", "An image editor in your app: crop, resize and annotate on the user's device", Urls.Bmage, External: true),
        new("BbScanner", "Scan QR codes and barcodes with the camera, with no paid SDK", Urls.BbScanner, External: true),
        new("Bink", "Signatures, sketches and notes, drawn right in your app", Urls.Bink, External: true),
        new("Bcrdt", "Edit together in real time, even after time offline", Urls.Bcrdt, External: true),
        new("Bonboarding", "Product tours that turn new users into active ones", Urls.Bonboarding, External: true),
        new("Bmotion", "Smooth animations that make your app feel premium", Urls.Bmotion, External: true),
        new("Borm", "Forms built from one description, and checked for you", Urls.Borm, External: true),
        new("Blow", "Flowcharts, diagrams and visual editors in your app", Urls.Blow, External: true),
        new("Bdnd", "Drag and drop that feels natural on every screen", Urls.Bdnd, External: true),
        new("Bsqlite", "Your data on the device, so the app keeps working offline", Urls.Bsqlite, External: true),
        new("Bsync", "Local-first sync: save offline, catch up online, never lose a change", Urls.Bsync, External: true),
        new("BlazeDb", "A fast database on the device, for apps that work offline", Urls.BlazeDb, External: true),
        new("Belemetry", "See errors and slow pages before your users report them", Urls.Belemetry, External: true),
        new("Bheadless", "Your own design system, accessible from day one", Urls.Bheadless, External: true),
        new("Blex", "App data that stays predictable as your app grows", Urls.Blex, External: true),
    ];

    /// <summary>The tools a bit Fabric app is built and shipped with, in the same order of appeal.</summary>
    public static readonly ProductLink[] Toolings =
    [
        new("BlazorES2019", "Runs on Windows 7+, Android 8+ and iOS 15+, not just the newest devices", Urls.BlazorES2019),
        new("Minifier", "About 400 KB less to download, so your web app opens faster", Urls.Minifier),
        new("Code Analyzers", "Mistakes caught while the code is written, not after you ship", Urls.CodeAnalyzers),
        new("Source Generators", "Less code to write and review, so your AI costs less", Urls.SourceGenerators),
    ];
}
