using System;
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
    public async Task AsyncTextAndHtmlHelpersShouldReadADamagedPageAsEmptyAsTheSyncOnesDo()
    {
        var errors = new List<string>();
        var component = RenderComponent<BitPdfViewer>(p => p
            .Add(v => v.Source, BitPdfSource.FromStreamFactory(_ => Task.FromResult<Stream>(new MemoryStream(TestPdf.MultiPage(3)))))
            .Add(v => v.OnError, EventCallback.Factory.Create<string>(this, errors.Add)));
        component.WaitForPages(3);
        // A malformed font resource is damage the text extractor does not contain itself (a malformed content
        // stream it does): reading page 2's text throws.
        var damaged = component.Instance.Document!.Pages[1].Resources!;
        damaged.Set("Font", new BitPdfRef(12345, 0));
        damaged.XRef = new ThrowingXRef(new BitPdfFormatException("Malformed page."));

        string text = "", pageText = "unset", html = "unset", intactHtml = "";
        await component.InvokeAsync(async () =>
        {
            text = await component.Instance.ExtractTextAsync("|");
            pageText = await component.Instance.ExtractPageTextAsync(2);
            html = await component.Instance.RenderPageHtmlAsync(2);
            intactHtml = await component.Instance.RenderPageHtmlAsync(3);
        });

        // One damaged page costs its own text only, as ExtractText and the find box read it - never the whole call.
        var pages = text.Split('|');
        Assert.AreEqual(3, pages.Length, text);
        StringAssert.Contains(pages[0], "Page 1");
        Assert.AreEqual(string.Empty, pages[1]);
        StringAssert.Contains(pages[2], "Page 3");
        Assert.AreEqual(string.Empty, pageText);
        // The HTML renderer draws a damaged content stream as an empty page of its own.
        Assert.IsFalse(html.Contains("Page"), html);
        StringAssert.Contains(intactHtml, "Page 3");
        Assert.AreEqual(0, errors.Count, string.Join("; ", errors));
        Assert.IsNotNull(component.Instance.Document);
    }

    [TestMethod]
    public async Task SearchAbandonedByAnUnexpectedSourceFailureShouldClearItsBusyState()
    {
        var input = new PdfTrackingStream(PdfWithUncachedPageContent());
        var component = RenderComponent<BitPdfViewer>(p => p
            .Add(v => v.Source, BitPdfSource.FromStreamFactory(_ => Task.FromResult<Stream>(input))));
        component.WaitForPages(3);
        // Neither a provider IO failure nor damaged content: the search is abandoned rather than reported.
        input.OnRead = () => throw new ObjectDisposedException("provider");

        await component.InvokeAsync(() => component.Instance.Search("Page"));

        Assert.AreEqual("false", component.Find(".bit-pdv-surface").GetAttribute("aria-busy"));
        Assert.AreEqual(0, component.Instance.SearchMatchCount);
        Assert.IsNotNull(component.Instance.Document);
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
