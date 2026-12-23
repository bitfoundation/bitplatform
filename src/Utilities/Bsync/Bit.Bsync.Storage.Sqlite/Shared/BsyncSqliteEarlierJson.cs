using System.Text;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// The <c>conflict_earlier</c> column (schema 6): the undecided local changes of earlier conflicts of a record
/// (<see cref="BsyncConflict{TDocument}.Earlier"/>), stored as one JSON array of the documents' JSON, or NULL when there
/// are none. Compiled into <c>Bit.Bsync.Storage.Sqlite</c> and, as a linked source file, into <c>Bit.Bsync.Storage.Bsqlite</c>.
/// </summary>
internal static class BsyncSqliteEarlierJson
{
    public static string? Write<TDocument>(IReadOnlyList<TDocument> documents, Func<TDocument, string> json) =>
        documents.Count == 0 ? null : $"[{string.Join(',', documents.Select(json))}]";

    public static byte[]? Write<TDocument>(IReadOnlyList<TDocument> documents, Func<TDocument, byte[]> json)
    {
        if (documents.Count == 0)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        buffer.WriteByte((byte)'[');
        for (var i = 0; i < documents.Count; i++)
        {
            if (i > 0)
            {
                buffer.WriteByte((byte)',');
            }

            buffer.Write(json(documents[i]));
        }

        buffer.WriteByte((byte)']');
        return buffer.ToArray();
    }

    public static IReadOnlyList<TDocument> Read<TDocument>(string? text, Func<string, TDocument> deserialize)
    {
        if (text is null)
        {
            return [];
        }

        using var array = JsonDocument.Parse(text);
        return [.. array.RootElement.EnumerateArray().Select(element => deserialize(element.GetRawText()))];
    }

    public static IReadOnlyList<TDocument> Read<TDocument>(ReadOnlySpan<byte> utf8, Func<byte[], TDocument> deserialize) =>
        utf8.IsEmpty ? [] : Read(Encoding.UTF8.GetString(utf8), text => deserialize(Encoding.UTF8.GetBytes(text)));
}
