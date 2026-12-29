using ModelContextProtocol.Server;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Bit.Bsync.Demo.Server.Dtos;
using Bit.Bsync.Demo.Server.Services;

namespace Bit.Bsync.Demo.Server.Controllers;

/// <summary>
/// The Bsync MCP server: the tools an AI agent calls to add local-first replication to an app with Bit.Bsync
/// without guessing at its API, its wiring or what it guarantees.
/// <para>
/// Every tool answers from the shipped library or from this site's own content - the XML documentation compiled
/// into the packages, the README and the guides, and the demo's source files - so an agent gets what the current
/// version actually does rather than a snapshot someone wrote down. The same methods are exposed as plain HTTP GET
/// endpoints under /api/mcp/..., which makes each of them inspectable from a browser.
/// </para>
/// <para>
/// One rule holds across the reference tools: a tool takes the key of the thing you want and answers with that
/// thing; leave the key out and it answers with the index of what there is. That is what a listing tool used to be -
/// and a listing tool costs a name, a description and a schema in every request an agent makes, forever, to say what
/// an optional argument says for nothing.
/// </para>
/// <para>
/// Each tool carries the two annotations that mean something for a tool which only reads: <c>ReadOnly</c>, which is
/// what lets a client run it without stopping to ask a person, and <c>OpenWorld = false</c>, which says the answers
/// come from a closed, known body of material rather than from the internet. Only the search answers with an object
/// (a ranked hit carrying its own follow-up call); the rest answer in Markdown, which is smaller than the same
/// answer sent as an object and again as its JSON text.
/// </para>
/// </summary>
[ApiController]
[McpServerToolType]
[Route("api/[controller]/[action]")]
public class McpController : ControllerBase
{
    // The guide is the longest document (well over a thousand lines) and lands above the cap when read whole; its
    // sections land below it. The cap is there so a pathological answer cannot dominate a client's context window.
    private const int MaxDocumentLength = 40_000;

    [HttpGet]
    [McpServerTool(Name = nameof(SearchBsync), Title = "Search everything about Bit.Bsync", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Searches everything known about Bit.Bsync at once - the README, the guides (getting started, concepts, guide, protocol, migrating from Datasync), every public type and member of its packages, the setup guides and the demo's source files - and returns the best matches, each with the exact follow-up call that returns its full text. Call it first whenever you do not already know which document or type holds the answer, then call the hit's tool verbatim. Example queries: 'conflict handler', 'indexeddb replica', 'ef core authority', 'sign out shared device', 'restore server backup', 'tenant scope'.")]
    public BsyncSearchResultDto SearchBsync(
        [Description("What you are looking for, in the words you would use for it - a feature, a symptom, or a member name. A few words rank better than a whole sentence.")] string query,
        [Description("How many hits to return. Clamped to 1..50.")] int limit = 12)
    {
        return BsyncSearchIndex.Search(query, limit);
    }

    [HttpGet]
    [McpServerTool(Name = nameof(GetBsyncSetupGuide), Title = "Setup guide for one hosting model", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Gets the complete wiring for Bit.Bsync in one hosting model: 'web-app' (a Blazor Web App: an IndexedDB replica in the browser and the server-connected collection for prerendering - how this demo is built, with its real files), 'standalone-wasm' (standalone Blazor WebAssembly or a PWA), 'server' (Blazor Server and static SSR: no replica, the authority in-process), 'hybrid' (MAUI, WPF, WinForms, Avalonia or a console app: a SQLite replica), or where the server keeps the feed: 'postgresql', 'sqlserver' or 'efcore' (the EF Core authority on the app's own DbContext). Omit it for the index of guides. Call this before writing setup code - which container registers which IBsyncCollection<T>, the four protocol types in the JSON context and the tables an EF Core migration must create are the mistakes that compile.")]
    public string GetBsyncSetupGuide(
        // Declared rather than merely described: the values then sit in the JSON schema itself, where a model cannot
        // pass another one past them, and a client offers them as completions.
        [AllowedValues("web-app", "standalone-wasm", "server", "hybrid", "postgresql", "sqlserver", "efcore", ErrorMessage = "Use one of these hosting models: web-app, standalone-wasm, server, hybrid, postgresql, sqlserver, efcore.")]
        [Description("The app's hosting model, or where the server keeps the feed. Omit it for the index of guides.")] string? hostingModel = null)
    {
        if (string.IsNullOrWhiteSpace(hostingModel)) return BsyncSetupGuide.RenderIndex();

        var guide = BsyncSetupGuide.Get(hostingModel);

        return guide is null
            ? $"'{hostingModel}' is not a known hosting model. Use one of: {string.Join(", ", BsyncSetupGuide.Hosts)}."
            : Truncate(guide);
    }

    [HttpGet]
    [McpServerTool(Name = nameof(GetBsyncDocument), Title = "Read a document or one of its sections", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Gets one Bit.Bsync document as Markdown, or one section of it, with its code samples: the README ('readme'), or a guide ('getting-started', 'concepts', 'guide', 'protocol', 'migrating-from-datasync', 'extending'). Sub-sections are included, and name and heading matching ignore case and punctuation. Omit the name for the index of documents with their sections and sizes; omit the section for the whole document (the guide is long: read it a section at a time).")]
    public string GetBsyncDocument(
        [Description("The document's name, e.g. 'concepts', 'readme' or 'migrating-from-datasync'. Omit it for the index of documents.")] string? name = null,
        [Description("One heading of that document, e.g. 'Conflict handlers' or 'Entity Framework Core'; a heading a document uses twice is told apart as 'Parent > Heading', as the index shows. Omit it for the whole document.")] string? section = null)
    {
        if (string.IsNullOrWhiteSpace(name)) return BsyncSourceCatalog.RenderDocumentIndex();

        var resolved = BsyncSourceCatalog.ResolveDocumentName(name);

        if (resolved is null)
        {
            return $"There is no Bit.Bsync document called '{name}'. The documents are: " +
                   $"{string.Join(", ", BsyncSourceCatalog.Documents.Select(document => $"'{document.Name}'"))}.";
        }

        if (string.IsNullOrWhiteSpace(section)) return Truncate(BsyncSourceCatalog.GetDocument(resolved)!);

        var text = BsyncSourceCatalog.GetDocumentSection(resolved, section);

        if (text is not null) return Truncate(text);

        var sections = BsyncSourceCatalog.GetSections(resolved);
        var candidates = sections
            .Where(s => s.Heading.Contains(section, StringComparison.OrdinalIgnoreCase) || section.Contains(s.Heading, StringComparison.OrdinalIgnoreCase))
            .Select(s => $"'{s.Key}'")
            .Distinct(StringComparer.Ordinal)
            .Take(10)
            .ToArray();

        return candidates.Length > 0
            ? $"The '{resolved}' document has no section called '{section}'. Did you mean: {string.Join(", ", candidates)}?"
            : $"The '{resolved}' document has no section called '{section}'. Its sections are: {string.Join(", ", sections.Select(s => $"'{s.Key}'"))}.";
    }

    [HttpGet]
    [McpServerTool(Name = nameof(GetBsyncApi), Title = "Public API reference", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Gets the public API of Bit.Bsync as Markdown, read out of the shipped assemblies (every package but Bit.Bsync.Maui): one type with its constructors, properties, methods, events or enum values - each with its C# type, its real default value and its documentation. Omit the type name for the index of every public type, by package. Call it before using a member you are unsure about, e.g. 'BsyncClientBuilder', 'BsyncServerBuilder', 'IBsyncCollection', 'BsyncSession', 'IBsyncEntity', 'BsyncSessionOptions', 'BsyncEndpointOptions', 'BsyncServerCollection', 'BitBsyncServerEntityFrameworkCore', 'BsyncEntitySet'.")]
    public string GetBsyncApi(
        [Description("The type's name without its namespace, e.g. 'IBsyncCollection' or 'BsyncSessionOptions'. Omit it for the index of types.")] string? typeName = null)
    {
        if (string.IsNullOrWhiteSpace(typeName)) return BsyncApiCatalog.RenderIndex();

        var rendered = BsyncApiCatalog.RenderType(typeName);

        if (rendered is not null) return Truncate(rendered);

        var candidates = BsyncApiCatalog.Types
            .Where(t => t.Name.Contains(typeName, StringComparison.OrdinalIgnoreCase))
            .Select(t => t.Name)
            .Take(10)
            .ToArray();

        return candidates.Length > 0
            ? $"Bit.Bsync has no public type called '{typeName}'. Did you mean: {string.Join(", ", candidates)}?"
            : $"Bit.Bsync has no public type called '{typeName}'. Every public type is prefixed 'Bsync' (e.g. 'BsyncSession' rather than 'SyncSession', 'IBsyncCollection' rather than 'ISyncCollection'); call GetBsyncApi with no type name for the index.";
    }

    [HttpGet]
    [McpServerTool(Name = nameof(GetBsyncSourceFile), Title = "Read a source file", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Gets one working Bit.Bsync demo file verbatim - e.g. 'Demo/Client/Pages/Live.razor' (a real IndexedDB replica replicating over HTTP, through IBsyncCollection<T>), 'Demo/Server/Program.cs' (the EF Core authority on SQLite, MapBitBsync and the server-connected collection for prerendering), 'Demo/Client/Program.cs' (AddBitBsyncServices with UseHttp and UseIndexedDb), 'Demo/Client/Models/LiveNotesJson.cs' (the JSON context with the four protocol types), 'Demo/Client/Services/DeviceContext.cs' (the engine without dependency injection) or 'Demo/Client/Services/SwitchableConflictHandler.cs' (conflict handlers, including a three-way field merge). Omit the path for the index of files. These are worked examples - for what a member means, GetBsyncApi answers in a fraction of the characters.")]
    public string GetBsyncSourceFile(
        [Description("The file's path as the index lists it, e.g. 'Demo/Server/Program.cs'. Omit it for the index of files.")] string? path = null)
    {
        if (string.IsNullOrWhiteSpace(path)) return BsyncSourceCatalog.RenderSourceIndex();

        var content = BsyncSourceCatalog.GetSourceFile(path);

        if (content is null)
        {
            var candidates = BsyncSourceCatalog.SourceFiles
                .Where(f => f.Path.Contains(path, StringComparison.OrdinalIgnoreCase))
                .Select(f => f.Path)
                .Take(10)
                .ToArray();

            return candidates.Length > 0
                ? $"No source file at '{path}'. Did you mean: {string.Join(", ", candidates)}?"
                : $"No source file at '{path}'. Call GetBsyncSourceFile with no path for the index of files.";
        }

        return Truncate(content);
    }

    internal static string Truncate(string text)
    {
        if (text.Length <= MaxDocumentLength) return text;

        // Never between the two halves of a surrogate pair: half a pair is not text, and a client that re-encodes the
        // answer turns it into a replacement character or rejects it outright.
        var cut = char.IsHighSurrogate(text[MaxDocumentLength - 1]) ? MaxDocumentLength - 1 : MaxDocumentLength;

        return $"{text[..cut]}\n\n[truncated - the full text is longer than {MaxDocumentLength} characters; read it a section at a time]";
    }
}
