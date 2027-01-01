using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.PdfViewer;

/// <summary>
/// The PNG an image of the document is drawn as: every pixel is the color its sample stands for, whichever form of PNG
/// holds it, and an image of one sample a pixel - a scan above all - or of plain RGB goes out in the samples it already
/// has rather than four bytes for each pixel.
/// </summary>
[TestClass]
public class BitPdfImageEncodingTests
{
    private const uint White = 0xFFFFFFFF;
    private const uint Black = 0xFF000000;

    [TestMethod]
    public void AOneBitScanShouldKeepItsSamplesAndItsPixels()
    {
        // 10 pixels a row, so the second byte of a row is padded.
        var png = Encode(10, 2, "/ColorSpace /DeviceGray /BitsPerComponent 1", [0b10110000, 0b01000000, 0b00000001, 0b10000000]);

        Assert.AreEqual((1, 3), (png.BitDepth, png.ColorType));
        CollectionAssert.AreEqual(Bits("1011000001" + "0000000110").Select(b => b ? White : Black).ToArray(), png.Pixels);
    }

    [TestMethod]
    public void AGreyScanShouldKeepItsSamplesAndADecodeShouldTurnThemAround()
    {
        byte[] samples = [0, 51, 255, 128];
        var plain = Encode(2, 2, "/ColorSpace /DeviceGray /BitsPerComponent 8", samples);
        var inverted = Encode(2, 2, "/ColorSpace /DeviceGray /BitsPerComponent 8 /Decode [1 0]", samples);

        Assert.AreEqual((8, 3), (plain.BitDepth, plain.ColorType));
        CollectionAssert.AreEqual(samples.Select(Grey).ToArray(), plain.Pixels);
        CollectionAssert.AreEqual(samples.Select(s => Grey((byte)(255 - s))).ToArray(), inverted.Pixels);
    }

    [TestMethod]
    public void AnIndexedImageShouldDrawItsPaletteAndAColorKeyShouldClearASample()
    {
        const string space = "/ColorSpace [/Indexed /DeviceRGB 3 <FF000000FF000000FF102030>] /BitsPerComponent 2";
        byte[] samples = [0b00011011];

        CollectionAssert.AreEqual(new[] { Rgb(255, 0, 0), Rgb(0, 255, 0), Rgb(0, 0, 255), Rgb(16, 32, 48) }, Encode(4, 1, space, samples).Pixels);
        CollectionAssert.AreEqual(new[] { Rgb(255, 0, 0), Rgb(0, 255, 0) & 0x00FFFFFF, Rgb(0, 0, 255), Rgb(16, 32, 48) },
                                  Encode(4, 1, space + " /Mask [1 1]", samples).Pixels);
    }

    [TestMethod]
    [DataRow("", "0101")]
    [DataRow("/Decode [1 0]", "1010")]
    public void AStencilShouldPaintItsSamplesInTheFillColorAndLeaveTheRestClear(string decode, string painted)
    {
        var png = Encode(4, 1, $"/ImageMask true {decode}", [0b10100000], "1 0 0 rg");

        CollectionAssert.AreEqual(Bits(painted).Select(p => p ? Rgb(255, 0, 0) : Rgb(255, 0, 0) & 0x00FFFFFF).ToArray(), png.Pixels);
    }

    [TestMethod]
    public void ATruncatedImageShouldReadItsMissingSamplesAsZero()
    {
        var grey = Encode(2, 3, "/ColorSpace /DeviceGray /BitsPerComponent 8", [255, 255, 255]);
        var rgb = Encode(1, 3, "/ColorSpace /DeviceRGB /BitsPerComponent 8", [9, 8, 7, 6]);

        CollectionAssert.AreEqual(new[] { White, White, White, Black, Black, Black }, grey.Pixels);
        CollectionAssert.AreEqual(new[] { Rgb(9, 8, 7), Rgb(6, 0, 0), Black }, rgb.Pixels);
    }

    [TestMethod]
    public void APlainRgbImageShouldKeepItsSamplesAndOneWithADecodeStillDraw()
    {
        byte[] samples = [255, 0, 0, 1, 2, 3];
        var plain = Encode(2, 1, "/ColorSpace /DeviceRGB /BitsPerComponent 8", samples);
        var decoded = Encode(2, 1, "/ColorSpace /DeviceRGB /BitsPerComponent 8 /Decode [1 0 1 0 1 0]", samples);

        Assert.AreEqual((8, 2), (plain.BitDepth, plain.ColorType));
        CollectionAssert.AreEqual(new[] { Rgb(255, 0, 0), Rgb(1, 2, 3) }, plain.Pixels);
        Assert.AreEqual(6, decoded.ColorType);
        CollectionAssert.AreEqual(new[] { Rgb(0, 255, 255), Rgb(254, 253, 252) }, decoded.Pixels);
    }

    [TestMethod]
    public void AnImageUnderASoftMaskShouldTakeItsAlpha()
    {
        var png = Encode(2, 1, "/ColorSpace /DeviceGray /BitsPerComponent 8 /SMask 6 0 R", [0, 255], extra: file =>
            file.Stream(6, [128, 255], "/Type /XObject /Subtype /Image /Width 2 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8"));

        Assert.AreEqual(6, png.ColorType);
        CollectionAssert.AreEqual(new uint[] { 0x80000000, White }, png.Pixels);
    }

    private static uint Rgb(byte r, byte g, byte b) => (uint)(r | (g << 8) | (b << 16)) | 0xFF000000;

    private static uint Grey(byte v) => Rgb(v, v, v);

    private static IEnumerable<bool> Bits(string bits) => bits.Select(b => b == '1');

    private static Png Encode(int width, int height, string entries, byte[] samples, string fill = "", Action<BitPdfEngineTestFile>? extra = null)
    {
        var file = new BitPdfEngineTestFile()
            .Obj(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Obj(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Obj(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Contents 4 0 R /Resources << /XObject << /I 5 0 R >> >> >>")
            .Stream(4, $"{fill} q 100 0 0 100 0 0 cm /I Do Q")
            .Stream(5, samples, $"/Type /XObject /Subtype /Image /Width {width} /Height {height} {entries}");
        extra?.Invoke(file);
        file.XRefTable($"/Size {(extra is null ? 6 : 7)} /Root 1 0 R", Enumerable.Range(1, extra is null ? 5 : 6), [0]);

        var document = BitPdfDocument.Load(file.ToArray());
        var html = new BitPdfHtmlRenderer(document.Pages[0], document.XRef).Render();
        return Png.Read(Convert.FromBase64String(Regex.Match(html, "data:image/png;base64,([A-Za-z0-9+/=]+)").Groups[1].Value));
    }

    /// <summary>Reads back what the encoder writes: unfiltered rows, indexed, RGB or RGBA.</summary>
    private sealed record Png(int BitDepth, int ColorType, uint[] Pixels)
    {
        public static Png Read(byte[] bytes)
        {
            var chunks = new Dictionary<string, byte[]>();
            for (var at = 8; at < bytes.Length;)
            {
                var length = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(at));
                chunks[Encoding.ASCII.GetString(bytes, at + 4, 4)] = bytes[(at + 8)..(at + 8 + length)];
                at += length + 12;
            }

            var header = chunks["IHDR"];
            int width = BinaryPrimitives.ReadInt32BigEndian(header), height = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(4));
            int depth = header[8], type = header[9], channels = type switch { 2 => 3, 6 => 4, _ => 1 };
            using var zlib = new ZLibStream(new MemoryStream(chunks["IDAT"]), CompressionMode.Decompress);
            using var raw = new MemoryStream();
            zlib.CopyTo(raw);
            var rows = raw.ToArray();
            var stride = ((width * depth * channels) + 7) / 8 + 1;
            Assert.AreEqual(height * stride, rows.Length);

            var pixels = new uint[width * height];
            for (var i = 0; i < pixels.Length; i++)
            {
                int row = i / width * stride, x = i % width;
                Assert.AreEqual(0, rows[row]);
                if (type is 3)
                {
                    var bit = x * depth;
                    var index = (rows[row + 1 + (bit / 8)] >> (8 - depth - (bit % 8))) & ((1 << depth) - 1);
                    var alpha = chunks.TryGetValue("tRNS", out var alphas) ? alphas[index] : (byte)255;
                    pixels[i] = (Rgb(chunks["PLTE"][index * 3], chunks["PLTE"][(index * 3) + 1], chunks["PLTE"][(index * 3) + 2]) & 0x00FFFFFF) | ((uint)alpha << 24);
                }
                else
                {
                    var at = row + 1 + (x * channels);
                    pixels[i] = (Rgb(rows[at], rows[at + 1], rows[at + 2]) & 0x00FFFFFF) | ((uint)(type is 6 ? rows[at + 3] : 255) << 24);
                }
            }

            return new(depth, type, pixels);
        }
    }
}
