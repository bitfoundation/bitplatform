using System.IO;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.PdfViewer;

/// <summary>
/// When a new Source parameter opens the document again (BitPdfSource.SameDocument): markup building its source as it
/// renders - <c>BitPdfSource.FromBytes(context.Bytes, ...)</c> in a BitFileManager's PdfPreviewTemplate - hands the viewer
/// a new source on every render, which must not reload what it shows.
/// </summary>
[TestClass]
public class BitPdfSourceSameDocumentTests
{
    [TestMethod]
    public void TwoInMemorySourcesOverTheSameBufferAreTheSameDocument()
    {
        byte[] bytes = [1, 2, 3];

        Assert.IsTrue(BitPdfSource.SameDocument(BitPdfSource.FromBytes(bytes, "a.pdf"), BitPdfSource.FromBytes(bytes, "a.pdf")));
        Assert.IsTrue(BitPdfSource.SameDocument(null, null));
    }

    [TestMethod]
    public void AnotherBufferANameOrAKindOfSourceIsAnotherDocument()
    {
        byte[] bytes = [1, 2, 3];
        var source = BitPdfSource.FromBytes(bytes, "a.pdf");

        // The same bytes in another buffer: compared by reference, the buffer is never read.
        Assert.IsFalse(BitPdfSource.SameDocument(source, BitPdfSource.FromBytes([1, 2, 3], "a.pdf")));
        Assert.IsFalse(BitPdfSource.SameDocument(source, BitPdfSource.FromBytes(bytes, "b.pdf")));
        Assert.IsFalse(BitPdfSource.SameDocument(source, null));
        Assert.IsFalse(BitPdfSource.SameDocument(null, source));
        Assert.IsFalse(BitPdfSource.SameDocument(BitPdfSource.FromUrl("/a.pdf"), BitPdfSource.FromUrl("/a.pdf")));
        Assert.IsFalse(BitPdfSource.SameDocument(
            BitPdfSource.FromStreamFactory(_ => Task.FromResult<Stream>(new MemoryStream(bytes))),
            BitPdfSource.FromStreamFactory(_ => Task.FromResult<Stream>(new MemoryStream(bytes)))));
    }
}
