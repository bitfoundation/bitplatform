// Minimal PNG encoder used to emit decoded raster images as HTML <img> data
// URIs. Original C# implementation following the PNG specification (RFC 2083).

using System.IO.Compression;

namespace Bit.BlazorUI;

/// <summary>
/// Encodes 8-bit RGBA pixel buffers, and images whose samples a PNG can hold as they
/// are, into PNG byte streams. Used so that images decoded by the C# engine can be
/// embedded directly in the HTML output.
/// </summary>
internal static class BitPdfPngEncoder
{
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];

    public static byte[] EncodeRgba(int width, int height, byte[] rgba)
    {
        using var output = new MemoryStream();
        output.Write(Signature);
        WriteHeader(output, width, height, bitDepth: 8, colorType: 6); // RGBA

        // Filtered scanlines (filter type 0 = None) then zlib-compress.
        int stride = width * 4;
        var raw = new byte[height * (stride + 1)];
        for (int y = 0; y < height; y++)
        {
            int src = y * stride;
            int dst = y * (stride + 1);
            raw[dst] = 0; // filter: None
            Array.Copy(rgba, src, raw, dst + 1, stride);
        }

        WriteImageData(output, raw);
        return output.ToArray();
    }

    /// <summary>
    /// Encodes an image whose pixels are samples of <paramref name="bitDepth"/> bits, or 8-bit R, G, B triplets, packed
    /// high bits first in rows of whole bytes - the layout a PDF image and a PNG share, so the rows go across as they are.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="bitDepth">The bits of a sample: 1, 2, 4 or 8 (8 for triplets).</param>
    /// <param name="samples">The rows. The bytes a truncated image lacks are read as <paramref name="missing"/>.</param>
    /// <param name="colors">The color of each sample value, packed as R | G&lt;&lt;8 | B&lt;&lt;16 | A&lt;&lt;24, or empty for triplets.</param>
    /// <param name="missing">The byte standing for each one missing from <paramref name="samples"/>.</param>
    public static byte[] EncodeSamples(int width, int height, int bitDepth, ReadOnlySpan<byte> samples, ReadOnlySpan<uint> colors, byte missing = 0)
    {
        bool indexed = colors.Length > 0;
        using var output = new MemoryStream();
        output.Write(Signature);
        WriteHeader(output, width, height, bitDepth, colorType: indexed ? 3 : 2); // indexed or RGB

        var palette = new byte[colors.Length * 3];
        var alphas = new byte[colors.Length];
        bool translucent = false;
        for (int i = 0; i < colors.Length; i++)
        {
            palette[i * 3] = (byte)colors[i];
            palette[i * 3 + 1] = (byte)(colors[i] >> 8);
            palette[i * 3 + 2] = (byte)(colors[i] >> 16);
            alphas[i] = (byte)(colors[i] >> 24);
            translucent |= alphas[i] != 255;
        }
        if (indexed)
        {
            WriteChunk(output, "PLTE", palette);
        }
        if (translucent)
        {
            WriteChunk(output, "tRNS", alphas);
        }

        int stride = checked((int)(((long)width * bitDepth * (indexed ? 1 : 3) + 7) / 8));
        var raw = new byte[checked(height * (stride + 1))];
        for (int y = 0; y < height; y++)
        {
            var row = raw.AsSpan(y * (stride + 1) + 1, stride); // behind the filter byte: 0 = None
            var source = samples[(int)Math.Min((long)y * stride, samples.Length)..];
            source = source[..Math.Min(stride, source.Length)];
            source.CopyTo(row);
            row[source.Length..].Fill(missing);
        }

        WriteImageData(output, raw);
        return output.ToArray();
    }

    private static void WriteHeader(Stream output, int width, int height, int bitDepth, int colorType)
    {
        var ihdr = new byte[13];
        WriteBe(ihdr, 0, width);
        WriteBe(ihdr, 4, height);
        ihdr[8] = (byte)bitDepth;
        ihdr[9] = (byte)colorType;
        ihdr[10] = 0;  // compression
        ihdr[11] = 0;  // filter
        ihdr[12] = 0;  // interlace
        WriteChunk(output, "IHDR", ihdr);
    }

    private static void WriteImageData(Stream output, byte[] raw)
    {
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            zlib.Write(raw, 0, raw.Length);
        }
        WriteChunk(output, "IDAT", compressed.ToArray());
        WriteChunk(output, "IEND", []);
    }

    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        var lengthBytes = new byte[4];
        WriteBe(lengthBytes, 0, data.Length);
        output.Write(lengthBytes);

        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        output.Write(typeBytes);
        output.Write(data);

        uint crc = Crc32(typeBytes, data);
        var crcBytes = new byte[4];
        WriteBe(crcBytes, 0, (int)crc);
        output.Write(crcBytes);
    }

    private static void WriteBe(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private static readonly uint[] CrcTable = BuildCrcTable();

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            }
            table[n] = c;
        }
        return table;
    }

    private static uint Crc32(byte[] type, byte[] data)
    {
        uint c = 0xFFFFFFFF;
        foreach (byte b in type)
        {
            c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        }
        foreach (byte b in data)
        {
            c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        }
        return c ^ 0xFFFFFFFF;
    }
}
