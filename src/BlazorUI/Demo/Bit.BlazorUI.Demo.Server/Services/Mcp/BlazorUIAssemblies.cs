using System.Reflection;

namespace Bit.BlazorUI.Demo.Server.Services.Mcp;

/// <summary>One shipped NuGet package: the assembly it carries and the wiring it needs.</summary>
/// <param name="PackageId">The NuGet package id, which is also the <c>_content/</c> folder its static assets are served from.</param>
/// <param name="Assembly">The assembly loaded in this process - what every answer here is read out of.</param>
/// <param name="Registration">The service-registration call the package needs, or null when it registers nothing.</param>
/// <param name="Stylesheet">The one stylesheet the package's components need, or null.</param>
/// <param name="Script">The one script the package's components need, or null.</param>
/// <param name="Required">Whether an app that uses bit BlazorUI at all needs this package.</param>
/// <param name="Summary">What the package is for, in one line.</param>
public sealed record BlazorUIPackage(
    string PackageId,
    Assembly Assembly,
    string? Registration,
    string? Stylesheet,
    string? Script,
    bool Required,
    string Summary)
{
    public string StylesheetTag => $"<link rel=\"stylesheet\" href=\"_content/{PackageId}/styles/{Stylesheet}\" />";

    public string ScriptTag => $"<script src=\"_content/{PackageId}/scripts/{Script}\"></script>";
}

/// <summary>
/// The packages bit BlazorUI ships as, in the order an app adds them.
/// <para>
/// Which package a component comes from is the single most consequential fact about it that its
/// own signature does not carry: a <c>BitDataGrid</c> that will not compile, or a
/// <c>BitIconName</c> that renders an empty box, is nearly always a missing package reference or a
/// missing asset tag rather than a misuse of the component. So the package is resolved from the
/// assembly the type is actually loaded from, and travels with every component this server
/// describes.
/// </para>
/// </summary>
public static class BlazorUIAssemblies
{
    public static BlazorUIPackage Core { get; } = new(
        "Bit.BlazorUI", typeof(BitButton).Assembly,
        "AddBitBlazorUIServices()", "bit.blazorui.css", "bit.blazorui.js", Required: true,
        "Every component under Buttons, Inputs, Layouts, Lists, Navs, Notifications, Progress, Surfaces and Utilities, plus the theming engine.");

    public static BlazorUIPackage Extras { get; } = new(
        "Bit.BlazorUI.Extras", typeof(BitCommandPalette).Assembly,
        "AddBitBlazorUIExtrasServices()", "bit.blazorui.extras.css", "bit.blazorui.extras.js", Required: false,
        "The heavier components - map, code editor and diff viewer, kanban, dashboard, the command palette, the country, phone and time zone pickers - and the Fluent 2, Material and Cupertino theme presets. AddBitBlazorUIExtrasServices() also registers BitCommandPalette's registry, open state and history, and takes its app-wide options (commandPalette: options => ...); in both projects of a Blazor Web App.");

    public static BlazorUIPackage ExtrasChart { get; } = new(
        "Bit.BlazorUI.Extras.Chart", typeof(BitChart).Assembly,
        null, "bit.blazorui.extras.chart.css", "bit.blazorui.extras.chart.js", Required: false,
        "BitChart and the engine it draws with (its data, dataset, scale and option types), split out of Bit.BlazorUI.Extras in 12.0 so an app pays for them only where it uses them: a WebAssembly app can lazy-load the assembly with the pages that draw a chart. It references the core package alone and registers nothing.");

    public static BlazorUIPackage ExtrasDataGrid { get; } = new(
        "Bit.BlazorUI.Extras.DataGrid", typeof(BitDataGrid<>).Assembly,
        null, "bit.blazorui.extras.datagrid.css", "bit.blazorui.extras.datagrid.js", Required: false,
        "BitDataGrid and BitFilterBuilder - the filter tree they share (BitDataGridFilter) included - split out of Bit.BlazorUI.Extras in 12.0 so an app pays for them only where it uses them: a WebAssembly app can lazy-load the assembly with the pages that show a grid. It references the core package alone and registers nothing.");

    public static BlazorUIPackage ExtrasEditors { get; } = new(
        "Bit.BlazorUI.Extras.Editors", typeof(BitRichTextEditor).Assembly,
        null, "bit.blazorui.extras.editors.css", "bit.blazorui.extras.editors.js", Required: false,
        "The editors - BitRichTextEditor, BitBlockEditor, BitMarkdownEditor, BitMarkdownViewer - and the Markdown engine they share (BitMarkdownPipeline, BitMarkdownRenderer, the BitMarkdown* nodes and extensions), split out of Bit.BlazorUI.Extras in 12.0 so an app pays for them only where it uses them: a WebAssembly app can lazy-load the assembly with the pages that edit or show rich text and Markdown. It references the core package alone and registers nothing.");

    public static BlazorUIPackage ExtrasFileManager { get; } = new(
        "Bit.BlazorUI.Extras.FileManager", typeof(BitFileManager).Assembly,
        null, "bit.blazorui.extras.filemanager.css", "bit.blazorui.extras.filemanager.js", Required: false,
        "BitFileManager and its providers (BitFileManagerProvider, BitFileManagerMemoryProvider), split out of Bit.BlazorUI.Extras in 12.0 so an app pays for them only where it uses them: a WebAssembly app can lazy-load the assembly with the pages that show files. It references the core package alone and registers nothing.");

    public static BlazorUIPackage ExtrasPdf { get; } = new(
        "Bit.BlazorUI.Extras.Pdf", typeof(BitPdfViewer).Assembly,
        null, "bit.blazorui.extras.pdf.css", "bit.blazorui.extras.pdf.js", Required: false,
        "BitPdfViewer and the PDF engine it renders with (BitPdfSource, BitPdfDocument, ...), split out of Bit.BlazorUI.Extras in 12.0 so an app pays for them only where it uses them: a WebAssembly app can lazy-load the assembly with the pages that show a PDF. BitFileManager previews a PDF in it through its PdfPreviewTemplate. It references the core package alone and registers nothing.");

    public static BlazorUIPackage ExtrasScheduling { get; } = new(
        "Bit.BlazorUI.Extras.Scheduling", typeof(BitFullCalendar).Assembly,
        null, "bit.blazorui.extras.scheduling.css", "bit.blazorui.extras.scheduling.js", Required: false,
        "The scheduling components - BitFullCalendar and BitResourceTimeline - split out of Bit.BlazorUI.Extras in 12.0 so an app pays for them only where it uses them: a WebAssembly app can lazy-load the assembly with the pages that schedule. It references the core package alone and registers nothing.");

    public static BlazorUIPackage AI { get; } = new(
        "Bit.BlazorUI.AI", typeof(BitAiChat).Assembly,
        "AddBitBlazorUIAIServices(ai => ai.UseTransport<TTransport>())", "bit.blazorui.ai.css", "bit.blazorui.ai.js", Required: false,
        "The components of AI apps - chat, prompt input, streaming Markdown, tool calls and approvals, agent runs, citations, artifacts, structured output and generative UI - over one transport interface an app implements for its model provider.");

    public static BlazorUIPackage AICore { get; } = new(
        "Bit.BlazorUI.AI.Core", typeof(BitAiChatSession).Assembly,
        null, null, null, Required: false,
        "What the AI packages share and the only one of them a server needs: the transport contract, the events and their versioned wire format, the conversation model, the chat session and the SSE and WebSocket client transports. Bit.BlazorUI.AI brings it along.");

    public static BlazorUIPackage AIServer { get; } = new(
        "Bit.BlazorUI.AI.Server", typeof(BitAiHub).Assembly,
        null, null, null, Required: false,
        "The ASP.NET Core ends of the AI transports - MapBitAiSse, MapBitAiWebSocket, BitAiHub - and BitAiApprovalBroker, for the server an app streams its model's replies from. No UI.");

    public static BlazorUIPackage AISignalR { get; } = new(
        "Bit.BlazorUI.AI.SignalR", typeof(BitAiSignalRTransport).Assembly,
        "AddBitBlazorUIAIServices(ai => ai.UseSignalRTransport(...))", null, null, Required: false,
        "The SignalR client transport of the AI components, streaming from a BitAiHub over the app's own connection.");

    public static BlazorUIPackage AIChatClient { get; } = new(
        "Bit.BlazorUI.AI.ChatClient", typeof(BitAiChatClientTransport).Assembly,
        "AddBitBlazorUIAIServices(ai => ai.UseChatClient())", null, null, Required: false,
        "The Microsoft.Extensions.AI adapter: an IChatClient's reply as BitAiEvents (StreamBitAiEventsAsync), on a server or as the transport of a Blazor Server or Hybrid app.");

    public static BlazorUIPackage Icons { get; } = new(
        "Bit.BlazorUI.Icons", typeof(BitIconName).Assembly,
        null, "bit.blazorui.icons.css", null, Required: false,
        "The Fabric (MDL2) icon font and the BitIconName constants that name its glyphs.");

    public static BlazorUIPackage Assets { get; } = new(
        "Bit.BlazorUI.Assets", typeof(BitFileVersionProvider).Assembly,
        null, "bit.blazorui.assets.css", null, Required: false,
        "The Segoe UI and Roboto web fonts behind the Fluent and Material type ramps, and the <Script>/<Link> components that fingerprint an asset URL by its content.");

    public static BlazorUIPackage Legacy { get; } = new(
        "Bit.BlazorUI.Legacy", typeof(Bit.BlazorUI.Legacy._Imports).Assembly,
        "AddBitBlazorUILegacyServices()", "bit.blazorui.legacy.css", "bit.blazorui.legacy.js", Required: false,
        "The previous implementations of chart, data grid, the editors and the PDF reader, kept under their own namespace so both generations can live in one app.");

    /// <summary>Every package, in the order an app adds them.</summary>
    public static BlazorUIPackage[] Packages { get; } = [Core, Extras, ExtrasChart, ExtrasDataGrid, ExtrasEditors, ExtrasFileManager, ExtrasPdf, ExtrasScheduling, AI, AICore, AIServer, AISignalR, AIChatClient, Icons, Assets, Legacy];

    /// <summary>The assemblies the type and component catalogs read from.</summary>
    public static Assembly[] All { get; } = [.. Packages.Select(p => p.Assembly).Distinct()];

    /// <summary>The version the packages ship as - read from the library rather than written down.</summary>
    public static string Version => Info.Version;

    /// <summary>The package a type is loaded from, or <see cref="Core"/> when it is from none of them.</summary>
    public static BlazorUIPackage Of(Type type) => Packages.FirstOrDefault(p => p.Assembly == type.Assembly) ?? Core;
}
