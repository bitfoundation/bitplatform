using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Bit.Bsync;

/// <summary>A JSON buffer and writer reused per thread (D9).</summary>
internal static class BsyncScratchJson
{
    [ThreadStatic]
    private static ArrayBufferWriter<byte>? t_buffer;

    [ThreadStatic]
    private static Utf8JsonWriter? t_writer;

    /// <summary>Serializes into the thread's buffer. Call <see cref="Release"/> when done with the bytes.</summary>
    public static ArrayBufferWriter<byte> Write<T>(T document, JsonTypeInfo<T> typeInfo)
    {
        // Taken while in use, so a nested use on the same thread (a converter that clones) gets its own buffer.
        var buffer = t_buffer ?? new ArrayBufferWriter<byte>(4096);
        var writer = t_writer ?? new Utf8JsonWriter(buffer);
        t_buffer = null;
        t_writer = null;
        buffer.ResetWrittenCount();
        writer.Reset(buffer);
        JsonSerializer.Serialize(writer, document, typeInfo);
        writer.Reset(); // detaches nothing, but leaves no pending state behind
        t_writer = writer;
        return buffer;
    }

    /// <summary>Returns the buffer for reuse, unless it grew unusually large.</summary>
    public static void Release(ArrayBufferWriter<byte> buffer)
    {
        if (buffer.Capacity <= 1024 * 1024)
        {
            t_buffer = buffer;
        }
    }
}
