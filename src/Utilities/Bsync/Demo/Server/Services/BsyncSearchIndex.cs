using Bit.Bsync.Demo.Server.Dtos;
using Bit.Utilities.Mcp;

namespace Bit.Bsync.Demo.Server.Services;

/// <summary>
/// One searchable index over everything this MCP server knows: every section of the README and the guides, every
/// public type and member, the setup guides and the demo's source files.
/// <para>
/// Without it an agent has to guess which corpus holds the answer and what it is called there - "keep working
/// offline in the browser" is a README section, a registration method, a setup guide and a demo page all at once.
/// Each hit therefore carries the exact follow-up tool call that returns the full text, so one search is enough to
/// know what to ask for next. The ranking itself is <see cref="McpSearch"/>.
/// </para>
/// </summary>
public static class BsyncSearchIndex
{
    /// <summary>
    /// The sections that are about the documents or the repository rather than about the library: a table of contents
    /// names every topic and so matches every query, and the build and layout notes answer no question about using Bsync.
    /// </summary>
    private static readonly HashSet<string> _metaSections = new(StringComparer.OrdinalIgnoreCase)
    {
        "Table of Contents", "Tests", "Documentation", "License", "Building and testing", "Project layout", "Next steps",
        "Release process", "Validating packages locally", "Dependency policy"
    };

    /// <summary>
    /// The words a caller uses for what a section is about without the section using them: someone who wants to
    /// "sign out" or "encrypt the replica" is asking for "Accounts on a shared device" and "Encryption at rest". They
    /// count as the section's name (<see cref="McpSearchEntry.Aliases"/>), so they rank it where its heading would.
    /// </summary>
    private static readonly Dictionary<string, string> _aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Conflicts"] = "conflict concurrent overwrite merge resolve policy",
        ["Conflict handlers"] = "conflict concurrent overwrite merge resolve",
        ["Accounts on a shared device"] = "sign out logout signout user switch wipe",
        ["Signing out on a shared device"] = "sign out logout signout user switch wipe",
        ["Encryption at rest"] = "encrypt encrypted sqlcipher key password",
        ["Entity Framework Core"] = "ef efcore dbcontext migration migrations",
        ["Trimming and AOT"] = "trim trimmed trimming aot reflection",
        ["Where it runs"] = "host hosting render mode pwa",
        ["Hybrid Logical Clock"] = "clock hlc timestamp skew ordering",
        ["Durable storage in the browser (IndexedDB)"] = "browser indexeddb offline reload",
        ["Durable storage on native hosts (SQLite)"] = "sqlite native file desktop",
        ["Inside an application's HTTP pipeline"] = "authorization cors policy httpclient handler refresh token prefix",
        ["Upgrading"] = "upgrade rename renamed migrate 0.x",
        ["What changes"] = "datasync communitytoolkit",
    };

    private static readonly McpSearch _search = new(Build, ambientWords: ["bsync", "bit", "blazor", "library"]);

    public static BsyncSearchResultDto Search(string? query, int limit)
    {
        var result = _search.Search(query, limit);

        if (result.Terms.Length == 0)
        {
            // Nothing was left to search by, which is a different failure from "searched and found nothing" - and
            // the fix is on the caller's side, so it has to be said rather than returned as an empty list the agent
            // would read as "Bsync cannot do this".
            return new BsyncSearchResultDto
            {
                Terms = [],
                Hits = [],
                Message = "The query held nothing but filler words and words too short to search by, so there was " +
                          "nothing to rank by. Search for the thing itself - 'conflict', 'indexeddb', 'ef core' - " +
                          "rather than for a sentence."
            };
        }

        if (result.Hits.Length > 0)
        {
            return new BsyncSearchResultDto
            {
                Hits = [.. result.Hits.Select(hit => new BsyncSearchHitDto
                {
                    Kind = hit.Entry.Kind,
                    Title = hit.Entry.Title,
                    Context = hit.Entry.Context,
                    Tool = hit.Entry.Tool,
                    Snippet = hit.Snippet
                })],
                HasMore = result.HasMore
            };
        }

        var words = result.Terms;

        return new BsyncSearchResultDto
        {
            Terms = words,
            Hits = [],
            Message = result.DidYouMean.Length > 0
                ? $"Nothing matched {string.Join(" + ", words)}. The closest names are listed in didYouMean - " +
                   "search for one of those, or for a single word out of this query."
                : $"Nothing matched {string.Join(" + ", words)}. Try one word rather than several, or call " +
                   "GetBsyncDocument or GetBsyncApi with no argument at all for the index of what there is. " +
                   "A concept Bsync does not name is often the same idea under another word - 'offline' is a replica " +
                   "(IndexedDB, SQLite), 'upload' is push, 'download' is pull, 'server database' is an authority, a " +
                   "'table' or 'row' is a collection and its documents, 'last write wins' is a conflict handler.",
            DidYouMean = result.DidYouMean.Length > 0 ? result.DidYouMean : null
        };
    }

    private static IEnumerable<McpSearchEntry> Build()
    {
        // Each document as a whole, by its title and the prose it opens with, for the question that names the document
        // itself ("migrate from datasync") rather than one of its sections.
        foreach (var document in BsyncSourceCatalog.Documents)
        {
            yield return new McpSearchEntry("Document", document.Title, null,
                $"GetBsyncDocument(name: \"{document.Name}\")", BsyncSourceCatalog.GetPreamble(document.Name) ?? string.Empty, document.Name.Replace('-', ' '));
        }

        foreach (var section in BsyncSourceCatalog.Sections)
        {
            // The sections about the documents and the repository stay readable through GetBsyncDocument; they are
            // only kept out of the ranking.
            if (_metaSections.Contains(section.Heading)) continue;

            var body = BsyncSourceCatalog.GetDocumentSection(section.Document, section.Key) ?? string.Empty;
            var document = BsyncSourceCatalog.Documents.First(d => d.Name == section.Document);

            yield return new McpSearchEntry("Docs section", section.Heading, document.Title,
                $"GetBsyncDocument(name: \"{section.Document}\", section: \"{section.Key}\")", body, string.Empty,
                Aliases: _aliases.GetValueOrDefault(section.Heading));
        }

        foreach (var type in BsyncApiCatalog.Types)
        {
            yield return new McpSearchEntry($"API {type.Kind.ToLowerInvariant()}", type.Name, type.Package,
                $"GetBsyncApi(typeName: \"{type.Name}\")", type.Summary ?? string.Empty, string.Empty);

            var details = BsyncApiCatalog.GetTypeDetails(type.Name);
            if (details is null) continue;

            // One entry per member NAME, not per member: two overloads of AddCollection are two members and one thing
            // to know about, and both are read by the same call anyway.
            foreach (var overloads in details.Members.GroupBy(member => member.Name, StringComparer.Ordinal))
            {
                var member = overloads.First();

                yield return new McpSearchEntry($"API {member.Kind.ToLowerInvariant()}", $"{type.Name}.{member.Name}", type.Name,
                    $"GetBsyncApi(typeName: \"{type.Name}\")",
                    string.Join(' ', overloads.Select(o => $"{o.Summary} {o.Remarks}".Trim())).Trim(),
                    string.Join(' ', overloads.Select(o => $"{o.Type} {o.Signature}".Trim())).Trim(),
                    Name: member.Name);
            }
        }

        foreach (var host in BsyncSetupGuide.Hosts)
        {
            yield return new McpSearchEntry("Setup guide", $"Setup: {host}", null,
                $"GetBsyncSetupGuide(hostingModel: \"{host}\")", BsyncSetupGuide.Summary(host),
                $"setup install wiring register hosting model {host.Replace('-', ' ')}{(host == "web-app" ? " wasm webassembly auto" : null)}");
        }

        foreach (var file in BsyncSourceCatalog.SourceFiles)
        {
            yield return new McpSearchEntry("Source file", file.Path, file.Kind,
                $"GetBsyncSourceFile(path: \"{file.Path}\")", file.Description ?? string.Empty, string.Empty, McpSearch.ExampleWeight);
        }
    }
}
