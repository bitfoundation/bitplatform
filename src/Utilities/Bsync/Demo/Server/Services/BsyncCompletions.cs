using ModelContextProtocol.Protocol;

namespace Bit.Bsync.Demo.Server.Services;

/// <summary>
/// Answers <c>completion/complete</c>: the values a client offers while someone fills in a prompt argument or a
/// resource template's placeholder.
/// <para>
/// The protocol allows this for two things only - a prompt's arguments and a resource template's placeholders - and
/// both of those are, on this server, keys into a closed set that nothing on the wire spells out: a document name, a
/// public type name, an embedded source path. Without completions a person picking <c>bsync://api/{typeName}</c> in a
/// client has to go and call a listing tool first, just to learn what a type name looks like.
/// </para>
/// </summary>
public static class BsyncCompletions
{
    /// <summary>The protocol caps one response at 100 values; anything past that is reported through <c>hasMore</c>.</summary>
    private const int MaxValues = 100;

    // Freeform arguments cannot be completed, only started off: these are the phrasings the matching prompt was written
    // for, so picking one lands in the workflow it was designed around instead of in a sentence the tools have nothing to
    // say about.
    private static readonly string[] _symptoms =
    [
        "changes saved offline never reach the server",
        "the sync routes answer 401",
        "a prerendered page throws because IndexedDB is not available",
        "another device's edit overwrote mine",
        "a push is rejected with an error code",
        "the replica was reset after the server was restored",
        "the EF Core authority refuses to start: its tables are missing",
        "a second browser tab does not sync",
        "a document is missing from the server's feed after a plain SaveChangesAsync",
        "the app's own JSON options are not used",
    ];

    private static readonly string[] _features =
    [
        "a notes list that works offline in the browser",
        "show conflicts and let the user keep theirs or mine",
        "last-writer-wins for a collection",
        "user-scoped and tenant-scoped collections in one app",
        "a server that keeps the feed in our EF Core database",
        "publish the server's own changes to replicas",
        "sign out on a shared device without leaking data",
        "show whether everything is synced",
        "attach photos to a document offline",
    ];

    /// <summary>
    /// The values matching what has been typed so far. The argument's name is enough to identify the set - no two
    /// arguments on this server mean different things by the same name - so one table serves a prompt argument and a
    /// resource template placeholder alike, and an argument it has nothing for is answered with an empty list.
    /// </summary>
    public static Completion Complete(string? argumentName, string? typed)
    {
        var candidates = CandidatesFor(argumentName);
        if (candidates.Length == 0) return new Completion { Values = [] };

        var prefix = (typed ?? string.Empty).Trim();

        var matches = prefix.Length == 0
            ? candidates
            : [.. candidates
                .Where(value => value.Contains(prefix, StringComparison.OrdinalIgnoreCase))
                // What was typed is a prefix far more often than it is a substring, so the values it starts stay above
                // the ones it merely appears inside.
                .OrderByDescending(value => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .ThenBy(value => value, StringComparer.OrdinalIgnoreCase)];

        return new Completion
        {
            Values = [.. matches.Take(MaxValues)],
            Total = matches.Length,
            HasMore = matches.Length > MaxValues
        };
    }

    // "hostingModel" is deliberately missing here: its values are declared with [AllowedValues], which the SDK completes from
    // on its own, and anything this returned would be merged with that rather than replace it.
    private static string[] CandidatesFor(string? argumentName) => argumentName switch
    {
        "name" => [.. BsyncSourceCatalog.Documents.Select(document => document.Name)],
        "section" => [.. BsyncSourceCatalog.Sections.Select(section => section.Key).Distinct(StringComparer.Ordinal)],
        "typeName" => [.. BsyncApiCatalog.Types.Select(type => type.Name)],
        "path" => [.. BsyncSourceCatalog.SourceFiles.Select(file => file.Path)],
        "symptom" => _symptoms,
        "feature" => _features,
        _ => []
    };
}
