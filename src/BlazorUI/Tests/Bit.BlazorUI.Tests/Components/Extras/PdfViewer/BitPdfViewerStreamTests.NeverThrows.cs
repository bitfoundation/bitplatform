using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.PdfViewer;

// The viewer never throws an exception of its own (see "A component never throws" in src/BlazorUI/CLAUDE.md): a helper
// it cannot serve returns nothing, and a failure it meets is reported through OnError or the app's logger instead.
public partial class BitPdfViewerStreamTests
{
    [TestMethod]
    public void SyncHelpersShouldReturnNothingForANonBufferedDocumentAndReportTheMisuseOnce()
    {
        var log = TestMisuseLog.AddTo(Services);
        var component = RenderComponent<BitPdfViewer>(p => p.Add(v => v.Source,
            BitPdfSource.FromStreamFactory(_ => Task.FromResult<Stream>(new PdfTrackingStream(TestPdf.HelloWorld())))));
        component.WaitForPages(1);

        Assert.AreEqual(string.Empty, component.Instance.RenderPageHtml(1));
        Assert.AreEqual(string.Empty, component.Instance.ExtractPageText(1));
        Assert.AreEqual(string.Empty, component.Instance.ExtractText());
        Assert.AreEqual(string.Empty, component.Instance.ExtractText());

        Assert.AreEqual(1, log.Warnings.Count, string.Join("; ", log.Warnings));
        StringAssert.Contains(log.Warnings[0], nameof(BitPdfViewer.RenderPageHtmlAsync));
        StringAssert.Contains(component.Markup, "Hello");
    }

    [TestMethod]
    public async Task AsyncHelpersShouldReportASourceFailureInsteadOfThrowingIt()
    {
        var input = new PdfTrackingStream(PdfWithUncachedPageContent());
        var errors = new List<string>();
        var component = RenderComponent<BitPdfViewer>(p => p
            .Add(v => v.Source, BitPdfSource.FromStreamFactory(_ => Task.FromResult<Stream>(input)))
            .Add(v => v.OnError, EventCallback.Factory.Create<string>(this, errors.Add)));
        component.WaitForPages(3);
        input.FailRead = true;

        string? text = null;
        byte[]? bytes = [];
        await component.InvokeAsync(async () =>
        {
            text = await component.Instance.ExtractTextAsync();
            bytes = await component.Instance.GetBytesAsync();
        });

        Assert.AreEqual(string.Empty, text);
        Assert.IsNull(bytes);
        Assert.AreEqual(2, errors.Count, string.Join("; ", errors));
        Assert.IsNotNull(component.Instance.Document);
        Assert.AreEqual(0, component.Instance.FailedPages.Count);

        input.FailRead = false;
        await component.InvokeAsync(async () => text = await component.Instance.ExtractTextAsync());
        StringAssert.Contains(text!, "Page");
        Assert.AreEqual(2, errors.Count);
    }

    [TestMethod]
    public void DamagedDocumentDetailsShouldReadAsEmptyRatherThanThrow()
    {
        var component = RenderComponent<BitPdfViewer>(p => p.Add(v => v.Source, BitPdfSource.FromBytes(TestPdf.HelloWorld())));
        component.WaitForPages(1);
        var document = component.Instance.Document!;
        document.Catalog.Set("AcroForm", new BitPdfRef(12345, 0));
        document.Catalog.XRef = new ThrowingXRef(new BitPdfFormatException("Malformed form."));

        Assert.AreEqual(0, component.Instance.FormFields.Count);
    }

    [TestMethod]
    public async Task AttachmentDownloadFailureShouldBeReportedNotThrown()
    {
        var errors = new List<string>();
        var failure = new JSException("Browser download failed.");
        Context.JSInterop.SetupVoid("BitBlazorUI.PdfViewer.download", _ => true).SetException(failure);
        var component = RenderComponent<BitPdfViewer>(p => p
            .Add(v => v.Source, BitPdfSource.FromBytes(TestPdf.HelloWorld()))
            .Add(v => v.OnError, EventCallback.Factory.Create<string>(this, errors.Add)));
        component.WaitForPages(1);

        await component.InvokeAsync(() => component.Instance.DownloadAttachment(new BitPdfAttachment { Name = "notes.txt", Content = [1, 2, 3] }));

        CollectionAssert.AreEqual(new[] { failure.Message }, errors);
    }
}
