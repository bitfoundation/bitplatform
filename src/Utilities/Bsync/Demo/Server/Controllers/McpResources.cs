using ModelContextProtocol.Server;
using ModelContextProtocol.Protocol;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Bit.Bsync.Demo.Server.Services;

namespace Bit.Bsync.Demo.Server.Controllers;

/// <summary>
/// The same body of knowledge the tools serve, exposed as MCP resources.
/// <para>
/// Tools are for an agent that has decided what it needs; resources are for a client that wants to attach
/// documentation to a conversation up front, or let a person browse and pin it. Both read the same catalogs, so
/// neither can go stale relative to the other - and where a tool and a resource take the same argument, they resolve
/// it through the same method, so a key that works in one cannot fail in the other.
/// </para>
/// <para>
/// A client showing <c>bsync://docs/{name}</c> in a picker cannot fill it in, because nothing on the wire says which
/// documents exist. Two things close that gap - the documents and the setup guides are also listed as concrete
/// resources (see <c>ListDocuments</c>, wired up in Program.cs), and every placeholder here is completable through
/// <c>completion/complete</c>.
/// </para>
/// </summary>
[McpServerResourceType]
public static class McpResources
{
    [McpServerResource(UriTemplate = "bsync://guide", Name = "bsync-guide", Title = "Bit.Bsync README", MimeType = "text/markdown")]
    [Description("The Bit.Bsync README: packages, installation, collections and scopes, EF Core, conflicts, accounts, hosts, trimming and upgrading.")]
    public static string Guide() => BsyncSourceCatalog.Readme;

    [McpServerResource(UriTemplate = "bsync://docs/{name}", Name = "bsync-document", Title = "Document", MimeType = "text/markdown")]
    [Description("One Bit.Bsync document in full by name, e.g. bsync://docs/concepts or bsync://docs/migrating-from-datasync.")]
    public static string Document(string name)
        => BsyncSourceCatalog.GetDocument(name) ?? $"There is no Bit.Bsync document called '{name}'.";

    [McpServerResource(UriTemplate = "bsync://api", Name = "bsync-api", Title = "Bit.Bsync public API", MimeType = "text/markdown")]
    [Description("Every public type of the Bit.Bsync packages with its kind and summary, by package.")]
    public static string ApiList() => BsyncApiCatalog.RenderIndex();

    [McpServerResource(UriTemplate = "bsync://api/{typeName}", Name = "bsync-api-type", Title = "Type reference", MimeType = "text/markdown")]
    [Description("The full reference of one Bit.Bsync type, e.g. bsync://api/BsyncClientBuilder.")]
    public static string ApiType(string typeName)
        => BsyncApiCatalog.RenderType(typeName) ?? $"Bit.Bsync has no public type called '{typeName}'.";

    [McpServerResource(UriTemplate = "bsync://setup/{hostingModel}", Name = "bsync-setup", Title = "Setup guide", MimeType = "text/markdown")]
    [Description("The complete wiring for one hosting model, e.g. bsync://setup/web-app or bsync://setup/efcore.")]
    public static string Setup(
        // Where the SDK completes the placeholder from - see BsyncCompletions.
        [AllowedValues("web-app", "standalone-wasm", "server", "hybrid", "postgresql", "sqlserver", "efcore")] string hostingModel)
        => BsyncSetupGuide.Get(hostingModel) ?? $"'{hostingModel}' is not a known hosting model. Use one of: {string.Join(", ", BsyncSetupGuide.Hosts)}.";

    [McpServerResource(UriTemplate = "bsync://source/{path}", Name = "bsync-source", Title = "Source file", MimeType = "text/plain")]
    [Description("One source file of the demo, e.g. bsync://source/Demo%2FServer%2FProgram.cs.")]
    public static string Source(string path)
        => BsyncSourceCatalog.GetSourceFile(path) ?? $"No source file at '{path}'.";

    /// <summary>
    /// The documents and the setup guides as resources a client can list, show and pin, rather than as placeholders
    /// someone has to already know how to fill in.
    /// <para>
    /// These sit alongside the attributed resources above rather than replacing the templates: the template is what
    /// actually serves a read - the exact URI is looked for first and the templates are matched afterwards - while
    /// these give <c>resources/list</c> something a person can choose from. The API types and the source files stay
    /// templated, because listing every one of them would bury the handful anyone browses to.
    /// </para>
    /// </summary>
    public static IEnumerable<Resource> ListDocuments()
    {
        var documents = BsyncSourceCatalog.Documents.Select(document => new Resource
        {
            Uri = $"bsync://docs/{Uri.EscapeDataString(document.Name)}",
            Name = $"bsync-docs-{Slug(document.Name)}",
            Title = $"Docs: {document.Title}",
            Description = document.Summary is null
                ? $"The '{document.Name}' document ({document.Lines} lines)."
                : $"{document.Summary} ({document.Lines} lines)",
            MimeType = "text/markdown"
        });

        var guides = BsyncSetupGuide.Hosts.Select(host => new Resource
        {
            Uri = $"bsync://setup/{host}",
            Name = $"bsync-setup-{host}",
            Title = $"Setup: {BsyncSetupGuide.Title(host)}",
            Description = $"The complete wiring for {BsyncSetupGuide.Title(host)}.",
            MimeType = "text/markdown"
        });

        return documents.Concat(guides);
    }

    private static string Slug(string name)
        => string.Join('-', name.ToLowerInvariant().Split(name.Where(c => char.IsLetterOrDigit(c) is false).Distinct().ToArray(), StringSplitOptions.RemoveEmptyEntries));
}
