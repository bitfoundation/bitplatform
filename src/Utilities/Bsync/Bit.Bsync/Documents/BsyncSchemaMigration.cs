using System.Text.Json.Nodes;

namespace Bit.Bsync;

/// <summary>
/// One step between two schema ids of a collection (C5), as JSON transforms: <see cref="Up"/> turns a document written by
/// an older client into the newer shape, given the stored document in the newer shape (or <see langword="null"/> for a
/// new document) so members the older client does not know are kept, not erased (I17); <see cref="Down"/> turns a newer
/// document into the older shape for older clients' pulls and outcomes.
/// </summary>
/// <param name="From">The older schema id (for example <c>notes-v1</c>).</param>
/// <param name="To">The newer schema id (for example <c>notes-v2</c>).</param>
public sealed record BsyncSchemaMigration(string From, string To)
{
    /// <summary>Older shape to newer: (submitted document, stored document in the newer shape or null) → newer document.</summary>
    public required Func<JsonObject, JsonObject?, JsonObject> Up { get; init; }

    /// <summary>Newer shape to older.</summary>
    public required Func<JsonObject, JsonObject> Down { get; init; }

    /// <summary>
    /// A step that copies every member of the stored document the older client does not send, then applies
    /// <paramref name="up"/> (rename or compute members) and <paramref name="down"/>; the usual case when a version only adds
    /// or renames members.
    /// </summary>
    public static BsyncSchemaMigration KeepingUnknown(string from, string to, Action<JsonObject>? up = null, Action<JsonObject>? down = null) =>
        new(from, to)
        {
            Up = (submitted, stored) =>
            {
                var result = (JsonObject)submitted.DeepClone();
                up?.Invoke(result);
                if (stored is not null)
                {
                    foreach (var (name, value) in stored)
                    {
                        if (!result.ContainsKey(name))
                        {
                            result[name] = value?.DeepClone();
                        }
                    }
                }

                return result;
            },
            Down = document =>
            {
                var result = (JsonObject)document.DeepClone();
                down?.Invoke(result);
                return result;
            },
        };
}
