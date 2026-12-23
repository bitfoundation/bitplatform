using System.Text.Json.Nodes;

namespace Bit.Bsync;

/// <summary>
/// The schema history of one collection (C5): the current schema id and the steps that lead to it from older ones. A
/// server serves older clients by projecting documents through it (<c>BsyncEndpointOptions.Migrations</c>); stored
/// documents are always in the <see cref="Current"/> shape.
/// </summary>
public sealed class BsyncSchemaMigrations
{
    private readonly Dictionary<string, BsyncSchemaMigration> _byFrom;

    /// <summary>Creates the history. The steps must form one chain ending at <paramref name="current"/>.</summary>
    public BsyncSchemaMigrations(string current, IEnumerable<BsyncSchemaMigration> steps)
    {
        ArgumentException.ThrowIfNullOrEmpty(current);
        ArgumentNullException.ThrowIfNull(steps);
        Current = current;
        _byFrom = new Dictionary<string, BsyncSchemaMigration>(StringComparer.Ordinal);
        foreach (var step in steps)
        {
            if (!_byFrom.TryAdd(step.From, step))
            {
                throw new ArgumentException($"Two steps start at '{step.From}'.", nameof(steps));
            }
        }

        var schemas = new HashSet<string>(StringComparer.Ordinal) { current };
        foreach (var from in _byFrom.Keys)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var at = from;
            while (at != current)
            {
                if (!seen.Add(at) || !_byFrom.TryGetValue(at, out var step))
                {
                    throw new ArgumentException($"The steps from '{from}' do not lead to '{current}'.", nameof(steps));
                }

                at = step.To;
            }

            schemas.Add(from);
        }

        Schemas = schemas;
    }

    /// <summary>The schema id stored documents have.</summary>
    public string Current { get; }

    /// <summary>Every schema id this history can serve, the current one included.</summary>
    public IReadOnlySet<string> Schemas { get; }

    /// <summary>Whether <paramref name="schema"/> is older and has a path to <see cref="Current"/>.</summary>
    public bool NeedsProjection(string schema) => schema != Current && _byFrom.ContainsKey(schema);

    /// <summary>
    /// Brings a document from <paramref name="schema"/> to <see cref="Current"/>. <paramref name="stored"/> is the stored
    /// document (current shape) or <see langword="null"/>; each step receives it in its own newer shape.
    /// </summary>
    public JsonObject Up(string schema, JsonObject document, JsonObject? stored)
    {
        ArgumentNullException.ThrowIfNull(document);
        var path = Path(schema);
        for (var i = 0; i < path.Count; i++)
        {
            // The stored document in this step's newer shape: down from current through the later steps.
            JsonObject? storedHere = stored;
            for (var j = path.Count - 1; j > i && storedHere is not null; j--)
            {
                storedHere = path[j].Down(storedHere);
            }

            document = path[i].Up(document, storedHere);
        }

        return document;
    }

    /// <summary>Brings a document from <see cref="Current"/> down to <paramref name="schema"/>.</summary>
    public JsonObject Down(string schema, JsonObject document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var path = Path(schema);
        for (var i = path.Count - 1; i >= 0; i--)
        {
            document = path[i].Down(document);
        }

        return document;
    }

    private List<BsyncSchemaMigration> Path(string schema)
    {
        var path = new List<BsyncSchemaMigration>();
        var at = schema;
        while (at != Current)
        {
            var step = _byFrom.TryGetValue(at, out var found) ? found : throw new ArgumentException($"No path from '{schema}' to '{Current}'.", nameof(schema));
            path.Add(step);
            at = step.To;
        }

        return path;
    }
}
