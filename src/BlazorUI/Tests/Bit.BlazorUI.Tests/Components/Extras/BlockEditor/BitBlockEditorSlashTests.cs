using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.BlockEditor;

/// <summary>
/// The slash menu and the image block of BitBlockEditor (BL-49 §4, §12) as bUnit renders them: the menu a slash opens,
/// what it offers and how it filters, what a pick does, the image panel and where it comes from, uploads through
/// OnImageUpload or as data URLs, and the image files a paste or a drop hands over.
/// </summary>
[TestClass]
public class BitBlockEditorSlashTests : BunitTestContext
{
    private const string Sync = "BitBlazorUI.BlockEditor.sync";

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D];

    [TestInitialize]
    public void SetupJsInterop()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.setup");
        Context.JSInterop.SetupVoid(Sync);
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.focus");
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.dispose");
        Context.JSInterop.SetupVoid("BitBlazorUI.EditorMenu.bindKeys");
    }

    private IRenderedComponent<BitBlockEditor> Render(string markdown, System.Action<ComponentParameterCollectionBuilder<BitBlockEditor>>? more = null)
        => Render(BitBlockDocument.FromMarkdown(markdown), more);

    private IRenderedComponent<BitBlockEditor> Render(BitBlockDocument document, System.Action<ComponentParameterCollectionBuilder<BitBlockEditor>>? more = null)
        => RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Value, document);
            parameters.Add(p => p.ValueChanged, (BitBlockDocument? _) => { });
            more?.Invoke(parameters);
        });

    private static BitBlock[] Blocks(IRenderedComponent<BitBlockEditor> component) => [.. BitBlockEditing.Flatten(component.Instance.Document.Blocks)];

    private static string Shape(IRenderedComponent<BitBlockEditor> component)
        => string.Join(" | ", Blocks(component).Select(b => $"{b.Type}:{b.Text}"));

    private static string Id(IRenderedComponent<BitBlockEditor> component, string text)
        => Blocks(component).First(b => b.Text.StartsWith(text, System.StringComparison.Ordinal)).Id;

    // A slash typed at the end of a block's text, as the script reports it.
    private static Task Slash(IRenderedComponent<BitBlockEditor> component, string id, string before)
        => component.InvokeAsync(() => component.Instance._OnSlash(id, before + "/", before.Length + 1, before, 30, 40));

    private static string[] Items(IRenderedComponent<BitBlockEditor> component)
        => [.. component.FindAll(".bit-bke-slt").Select(i => i.TextContent)];

    private static void Pick(IRenderedComponent<BitBlockEditor> component, string label)
        => component.FindAll(".bit-bke-sli").First(i => i.QuerySelector(".bit-bke-slt")!.TextContent == label).Click();

    private static string Announced(IRenderedComponent<BitBlockEditor> component) => component.Find(".bit-bke-ann").TextContent.TrimEnd(' ', ' ');

    private object?[] LastSync() => [.. Context.JSInterop.Invocations[Sync].Last().Arguments];

    private static BitBlock Image(string id, string? src = null)
        => new() { Id = id, Type = "image", Props = src is null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["src"] = src } };

    private static void Fill(IRenderedComponent<BitBlockEditor> component, int field, string value)
        => component.FindAll(".bit-bke-ipn .bit-bke-ipi")[field].Input(value);

    [TestMethod]
    public async Task ASlashShouldOpenTheMenuOfBlockTypesUnderIt()
    {
        var component = Render("hello");

        await Slash(component, Id(component, "hello"), "hello ");

        var menu = component.Find(".bit-bke-sls");
        StringAssert.StartsWith(menu.GetAttribute("style"), "top:44px;left:30px;");
        CollectionAssert.AreEqual(new[] { "Paragraph", "Heading 1", "Heading 2", "Heading 3", "Bulleted list", "Numbered list", "Task list", "Quote", "Code", "Image", "Divider" }, Items(component));
        Assert.IsTrue(component.FindAll(".bit-bke-sli").All(i => i.QuerySelector(".bit-bke-sic svg") is not null), "Every built-in type has its icon.");

        var input = component.Find(".bit-bke-sin");
        Assert.AreEqual("combobox", input.GetAttribute("role"));
        Assert.AreEqual("Block types", input.GetAttribute("aria-label"));
        Assert.AreEqual("Filter block types…", input.GetAttribute("placeholder"));
        Assert.AreEqual("claim", input.GetAttribute("data-bit-esc"));

        Assert.AreEqual("paragraph:hello /", Shape(component), "The slash is taken in as typed.");
        Assert.IsTrue(component.Instance.CanUndo);
        Assert.AreEqual(0, component.FindAll(".bit-bke-tbr").Count);
    }

    [TestMethod,
        DataRow("hr", new[] { "Divider" }),
        DataRow("todo", new[] { "Task list" }),
        DataRow("h2", new[] { "Heading 2" }),
        DataRow("LIST", new[] { "Bulleted list", "Numbered list", "Task list" })
    ]
    public async Task TheFilterShouldFindATypeByItsLabelOrItsWords(string filter, string[] expected)
    {
        var component = Render("hello");
        await Slash(component, Id(component, "hello"), "");

        component.Find(".bit-bke-sin").Input(filter);

        CollectionAssert.AreEqual(expected, Items(component));
    }

    [TestMethod]
    public async Task AFilterMatchingNothingShouldSaySo()
    {
        var component = Render("hello");
        await Slash(component, Id(component, "hello"), "");

        component.Find(".bit-bke-sin").Input("zzz");

        Assert.AreEqual(0, Items(component).Length);
        Assert.AreEqual("No matching block type", component.Find(".bit-bke-sle").TextContent);
    }

    [TestMethod]
    public async Task PickingATextTypeShouldTurnTheBlockWithoutTheSlash()
    {
        var component = Render("intro\n\nhello");
        var id = Id(component, "hello");
        await Slash(component, id, "hello ");

        Pick(component, "Heading 1");

        Assert.AreEqual(0, component.FindAll(".bit-bke-sls").Count);
        Assert.AreEqual("paragraph:intro | heading:hello", Shape(component));
        Assert.AreEqual("1", Blocks(component)[1].GetProp("level"));
        Assert.AreEqual("Turned into Heading 1", Announced(component));
        Assert.AreEqual(id, LastSync()[1]);
        Assert.AreEqual(5, LastSync()[2], "The caret goes where the slash was.");

        var host = component.Find($"[data-bke-host='{id}']");
        Assert.AreEqual("hello", host.GetAttribute("data-bke-text"));
        Assert.AreEqual("0.1", host.GetAttribute("data-bke-rev"), "The host still shows the slash, so it is written again.");

        await component.InvokeAsync(() => component.Instance.UndoAsync());
        Assert.AreEqual("paragraph:intro | paragraph:hello /", Shape(component), "One undo gives the slash back.");
    }

    [TestMethod]
    public async Task PickingAnAtomInABlockOfOnlyTheSlashShouldPutItInTheBlocksPlace()
    {
        var component = Render(new BitBlockDocument([new BitBlock { Id = "a", Type = "paragraph", Text = "a" }, new BitBlock { Id = "s", Type = "paragraph" }]));
        await Slash(component, "s", "");

        Pick(component, "Divider");

        Assert.AreEqual("paragraph:a | divider: | paragraph:", Shape(component));
        Assert.AreEqual("Inserted Divider", Announced(component));
        Assert.AreEqual(Blocks(component)[2].Id, LastSync()[1], "The caret goes on in the paragraph after it.");
    }

    [TestMethod]
    public async Task PickingTheImageShouldOpenTheImagePanelAndGiveTheCaretBackAfterIt()
    {
        var component = Render("hello");
        await Slash(component, Id(component, "hello"), "hello ");

        Pick(component, "Image");

        Assert.AreEqual("paragraph:hello | image: | paragraph:", Shape(component));
        var image = Blocks(component)[1];
        var panel = component.Find(".bit-bke-ipn");
        Assert.AreEqual(image.Id, panel.GetAttribute("data-bke-for"));
        Assert.AreEqual("group", panel.GetAttribute("role"));
        Assert.AreEqual("Image", panel.GetAttribute("aria-label"));
        Assert.AreEqual("claim", panel.GetAttribute("data-bit-esc"));

        component.FindAll(".bit-bke-ipn .bit-bke-lnb")[1].Click();

        Assert.AreEqual(0, component.FindAll(".bit-bke-ipn").Count);
        Assert.AreEqual(Blocks(component)[2].Id, LastSync()[1], "Cancel goes back to the paragraph after the image.");
    }

    [TestMethod]
    public async Task EscapeShouldCloseTheMenuAndKeepTheSlash()
    {
        var component = Render("hello");
        var id = Id(component, "hello");
        await Slash(component, id, "hello ");

        component.Find(".bit-bke-sin").KeyDown(Key.Escape);

        Assert.AreEqual(0, component.FindAll(".bit-bke-sls").Count);
        Assert.AreEqual("paragraph:hello /", Shape(component));
        Assert.AreEqual(id, LastSync()[1]);
        Assert.AreEqual(7, LastSync()[2], "The caret goes back right after the slash.");
    }

    [TestMethod]
    public async Task TheFocusLeavingTheMenuShouldCloseIt()
    {
        var component = Render("hello");
        await Slash(component, Id(component, "hello"), "hello ");

        await component.InvokeAsync(() => component.Instance._OnSlashDismissed());

        Assert.AreEqual(0, component.FindAll(".bit-bke-sls").Count);
        Assert.AreEqual("paragraph:hello /", Shape(component));
    }

    [TestMethod]
    public async Task TheMenuShouldOfferAnAppsTypesByTheirOwnLabelAndIcon()
    {
        BitBlockType[] types =
        [
            new() { Name = "callout", Kind = BitBlockKind.Text, SlashLabel = "Callout", SlashKeywords = "note", Icon = b => b.AddMarkupContent(0, "<i class=\"app-icon\"></i>") },
            new() { Name = "hidden", Kind = BitBlockKind.Atom },
            new() { Name = "heading", Kind = BitBlockKind.Text, SlashLabel = "Title" }
        ];
        var component = Render("hello", p => p.Add(x => x.BlockTypes, types));
        await Slash(component, Id(component, "hello"), "");

        var items = Items(component);
        CollectionAssert.Contains(items, "Callout");
        CollectionAssert.Contains(items, "Title", "An app's type under a built-in's name is offered by its own label...");
        CollectionAssert.DoesNotContain(items, "Heading 1", "...in place of the built-in's.");
        Assert.AreEqual(1, component.FindAll(".bit-bke-sic .app-icon").Count);
        Assert.AreEqual(items.Length, items.Distinct().Count(), "A type with no SlashLabel is left out.");

        component.Find(".bit-bke-sin").Input("note");
        CollectionAssert.AreEqual(new[] { "Callout" }, Items(component));
    }

    [TestMethod]
    public async Task ASlashShouldOpenNothingInCodeOrInALockedEditor()
    {
        var code = Render("```\nx\n```");
        await code.InvokeAsync(() => code.Instance._OnSlash(Blocks(code)[0].Id, "x/", 2, "x", 0, 0));
        Assert.AreEqual(0, code.FindAll(".bit-bke-sls").Count);

        var locked = Render("hello", p => p.Add(x => x.ReadOnly, true));
        await Slash(locked, Id(locked, "hello"), "");
        Assert.AreEqual(0, locked.FindAll(".bit-bke-sls").Count);
    }

    [TestMethod]
    public void EveryBuiltInTypeShouldHaveAnIcon()
    {
        Assert.IsTrue(BitBlockTypes.All.All(t => t.Icon is not null));
    }

    [TestMethod]
    public void AnImageWithNoAddressShouldOfferToAddOne()
    {
        var component = Render(new BitBlockDocument([Image("img")]));

        var button = component.Find(".bit-bke-iad");
        Assert.AreEqual("button", button.GetAttribute("type"));
        Assert.AreEqual("Add an image", button.TextContent);

        var locked = Render(new BitBlockDocument([Image("img")]), p => p.Add(x => x.ReadOnly, true));
        Assert.AreEqual(0, locked.FindAll(".bit-bke-iad").Count);
    }

    [TestMethod]
    public void ThePanelShouldWriteTheImageAsOneStepAndSelectIt()
    {
        var component = Render(new BitBlockDocument([Image("img"), new BitBlock { Type = "paragraph" }]));
        component.Find(".bit-bke-iad").Click();

        Fill(component, 0, "https://example.com/a.png");
        Fill(component, 1, " A cat ");
        Fill(component, 2, "On a mat");
        Fill(component, 3, "120");
        component.FindAll(".bit-bke-ipn .bit-bke-lnb")[0].Click();

        var image = Blocks(component)[0];
        Assert.AreEqual("https://example.com/a.png", image.GetProp("src"));
        Assert.AreEqual("A cat", image.GetProp("alt"));
        Assert.AreEqual("On a mat", image.GetProp("caption"));
        Assert.AreEqual("120", image.GetProp("width"));
        Assert.AreEqual(0, component.FindAll(".bit-bke-ipn").Count);
        Assert.AreEqual("Image updated", Announced(component));
        Assert.AreEqual("true", component.Find("[data-block-id='img']").GetAttribute("aria-selected"), "Opened from the image, the panel gives the focus back to it, selected.");
        Assert.AreEqual("doc", LastSync()[3]);

        Assert.AreEqual("A cat", component.Find(".bit-bke-img img").GetAttribute("alt"));
        Assert.AreEqual("On a mat", component.Find(".bit-bke-img figcaption").TextContent);
    }

    [TestMethod]
    public void EnterInAFieldShouldApplyThePanel()
    {
        var component = Render(new BitBlockDocument([Image("img")]));
        component.Find(".bit-bke-iad").Click();

        Fill(component, 0, "https://example.com/a.png");
        component.FindAll(".bit-bke-ipn .bit-bke-ipi")[0].KeyDown(Key.Enter);

        Assert.AreEqual("https://example.com/a.png", Blocks(component)[0].GetProp("src"));
    }

    [TestMethod,
        DataRow("javascript:alert(1)"),
        DataRow("example.com/a.png"),
        DataRow("")
    ]
    public void ThePanelShouldRefuseAnAddressThatIsNotAWebOne(string address)
    {
        var component = Render(new BitBlockDocument([Image("img")]));
        component.Find(".bit-bke-iad").Click();

        Fill(component, 0, address);
        component.FindAll(".bit-bke-ipn .bit-bke-lnb")[0].Click();

        var input = component.FindAll(".bit-bke-ipn .bit-bke-ipi")[0];
        Assert.AreEqual("true", input.GetAttribute("aria-invalid"));
        var error = component.Find(".bit-bke-ipn [role='alert']");
        Assert.AreEqual("Enter the web address of an image, or upload one.", error.TextContent);
        Assert.AreEqual(error.Id, input.GetAttribute("aria-describedby"));
        Assert.IsNull(Blocks(component)[0].GetProp("src"));
    }

    [TestMethod]
    public async Task ThePanelShouldKeepAnAddressTheImageAlreadyHas()
    {
        var component = Render(new BitBlockDocument([Image("img", "/uploads/a.png")]));
        await component.InvokeAsync(() => component.Instance._OnSelectBlocks(null, null, 0, "img", "img"));

        await component.InvokeAsync(() => component.Instance._OnBlockKey("edit"));
        Assert.AreEqual("/uploads/a.png", component.FindAll(".bit-bke-ipn .bit-bke-ipi")[0].GetAttribute("value"), "Enter on a selected image opens the panel on it.");

        Fill(component, 1, "Alt");
        component.FindAll(".bit-bke-ipn .bit-bke-lnb")[0].Click();

        Assert.AreEqual("/uploads/a.png", Blocks(component)[0].GetProp("src"), "An app's upload may hand back a relative address; it stays.");
        Assert.AreEqual("Alt", Blocks(component)[0].GetProp("alt"));
    }

    [TestMethod]
    public async Task TheBlockMenuShouldOfferToEditASelectedImageOnly()
    {
        var component = Render(new BitBlockDocument([Image("img", "https://example.com/a.png") with { Props = new Dictionary<string, string> { ["src"] = "https://example.com/a.png", ["alt"] = "A" } }, new BitBlock { Id = "p", Type = "paragraph", Text = "p" }]));

        await component.InvokeAsync(() => component.Instance._OnSelectBlocks(null, null, 0, "p", "p"));
        await component.InvokeAsync(() => component.Instance._OnBlockKey("menu"));
        Assert.IsFalse(component.FindAll(".bit-bke-mni").Any(i => i.TextContent == "Edit image"));

        await component.InvokeAsync(() => component.Instance._OnSelectBlocks(null, null, 0, "img", "img"));
        await component.InvokeAsync(() => component.Instance._OnBlockKey("menu"));
        component.FindAll(".bit-bke-mni").First(i => i.TextContent == "Edit image").Click();

        Assert.AreEqual(0, component.FindAll(".bit-bke-mnu").Count);
        Assert.AreEqual("img", component.Find(".bit-bke-ipn").GetAttribute("data-bke-for"));
        Assert.AreEqual("A", component.FindAll(".bit-bke-ipn .bit-bke-ipi")[1].GetAttribute("value"));
        Assert.AreEqual(0, component.FindAll("[aria-selected='true']").Count, "The selection gives way to the panel.");

        component.Find(".bit-bke-ipn").KeyDown(Key.Escape);

        Assert.AreEqual(0, component.FindAll(".bit-bke-ipn").Count);
        Assert.AreEqual("true", component.Find("[data-block-id='img']").GetAttribute("aria-selected"), "Escape gives the focus back to the image, selected.");
    }

    [TestMethod]
    public void AnUploadShouldGoThroughOnImageUploadAndKeepThePanelOpen()
    {
        BitRichTextEditorImageUpload? uploaded = null;
        var component = Render(new BitBlockDocument([Image("img")]), p => p.Add(x => x.OnImageUpload, upload =>
        {
            uploaded = upload;
            return Task.FromResult<string?>("https://cdn.example.com/x.png");
        }));
        component.Find(".bit-bke-iad").Click();

        component.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(Png, "x.png", contentType: "image/png"));

        component.WaitForAssertion(() => Assert.AreEqual("https://cdn.example.com/x.png", Blocks(component)[0].GetProp("src")));
        Assert.AreEqual("x.png", uploaded!.FileName);
        Assert.AreEqual("image/png", uploaded.ContentType);
        CollectionAssert.AreEqual(Png, uploaded.Content);
        Assert.AreEqual(1, component.FindAll(".bit-bke-ipn").Count, "The panel stays open for the alternative text and the caption.");
        Assert.AreEqual("https://cdn.example.com/x.png", component.FindAll(".bit-bke-ipn .bit-bke-ipi")[0].GetAttribute("value"));
        Assert.AreEqual("Image added", Announced(component));
    }

    [TestMethod]
    public void WithoutOnImageUploadAnUploadShouldGoInAsADataUrl()
    {
        var component = Render(new BitBlockDocument([Image("img")]));
        component.Find(".bit-bke-iad").Click();

        component.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(Png, "x.png", contentType: "image/png"));

        component.WaitForAssertion(() => Assert.AreEqual("data:image/png;base64,iVBORw0=", Blocks(component)[0].GetProp("src")));
        Assert.AreEqual("", component.FindAll(".bit-bke-ipn .bit-bke-ipi")[0].GetAttribute("value"), "The address field does not show a data URL...");

        Fill(component, 1, "Alt");
        component.FindAll(".bit-bke-ipn .bit-bke-lnb")[0].Click();

        Assert.AreEqual("data:image/png;base64,iVBORw0=", Blocks(component)[0].GetProp("src"), "...and applying the panel keeps it.");
        Assert.IsNotNull(component.Find(".bit-bke-img img[src^='data:image/png']"));
    }

    [TestMethod,
        DataRow("x.png", "image/png", 4, "\"x.png\" is larger than 1 KB."),
        DataRow("x.txt", "text/plain", 0, "\"x.txt\" is not a PNG, JPEG, GIF, WebP or SVG image.")
    ]
    public void AFileTheEditorDoesNotTakeShouldBeRefusedInThePanel(string name, string type, long max, string message)
    {
        var uploads = 0;
        var component = Render(new BitBlockDocument([Image("img")]), p =>
        {
            if (max > 0) p.Add(x => x.MaxImageSize, max);
            p.Add(x => x.OnImageUpload, _ => { uploads++; return Task.FromResult<string?>("https://x"); });
        });
        component.Find(".bit-bke-iad").Click();

        component.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(Png, name, contentType: type));

        component.WaitForAssertion(() => Assert.AreEqual(message, component.Find(".bit-bke-ipn [role='alert']").TextContent));
        Assert.AreEqual(0, uploads);
        Assert.IsNull(Blocks(component)[0].GetProp("src"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void AFailedUploadShouldSaySo(bool throws)
    {
        var component = Render(new BitBlockDocument([Image("img")]), p => p.Add(x => x.OnImageUpload, _ =>
            throws ? throw new IOException("the server said no") : Task.FromResult<string?>(" ")));
        component.Find(".bit-bke-iad").Click();

        component.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(Png, "x.png", contentType: "image/png"));

        component.WaitForAssertion(() => Assert.AreEqual("Uploading \"x.png\" failed.", component.Find(".bit-bke-ipn [role='alert']").TextContent));
        Assert.IsNull(Blocks(component)[0].GetProp("src"));
    }

    [TestMethod]
    public void MaxImageSizeShouldFallBackToItsDefault()
    {
        var component = Render("x", p => p.Add(x => x.MaxImageSize, -1));

        Assert.AreEqual(10 * 1024 * 1024, component.Instance.MaxImageSize);
    }

    [TestMethod]
    public async Task APastedImageShouldGoInAfterItsTextAsOneStep()
    {
        var component = Render("hello\n\nlast");
        var id = Id(component, "hello");
        var file = new FakeFile(Png);

        var made = await component.InvokeAsync(() => component.Instance._OnImageFile(id, "hello there", 5, "x.png", "image/png", Png.Length, file));

        Assert.AreEqual("paragraph:hello there | image: | paragraph:last", Shape(component), "The text is taken in first, and text already follows the image.");
        var image = Blocks(component)[1];
        Assert.AreEqual(image.Id, made, "The next file goes after this one.");
        Assert.AreEqual("data:image/png;base64,iVBORw0=", image.GetProp("src"));
        Assert.AreEqual("Image added", Announced(component));
        Assert.IsTrue(file.Disposed);

        await component.InvokeAsync(() => component.Instance.UndoAsync());
        Assert.AreEqual("paragraph:hello there | paragraph:last", Shape(component));
    }

    [TestMethod]
    public async Task ADroppedImageShouldTakeThePlaceOfAnEmptyText()
    {
        var component = Render(new BitBlockDocument([new BitBlock { Id = "a", Type = "paragraph", Text = "a" }, new BitBlock { Id = "e", Type = "paragraph" }, new BitBlock { Id = "b", Type = "paragraph", Text = "b" }]));

        await component.InvokeAsync(() => component.Instance._OnImageFile("e", null, 0, "x.png", "image/png", Png.Length, new FakeFile(Png)));

        Assert.AreEqual("paragraph:a | image: | paragraph:b", Shape(component));
        Assert.AreEqual("b", LastSync()[1], "The caret goes on after the image.");
    }

    [TestMethod]
    public async Task ARefusedFileShouldSayWhyUnderTheDocumentUntilTheTextChanges()
    {
        var component = Render("hello", p => p.Add(x => x.MaxImageSize, 2));
        var id = Id(component, "hello");
        var file = new FakeFile(Png);

        var made = await component.InvokeAsync(() => component.Instance._OnImageFile(id, null, 0, "big.png", "image/png", Png.Length, file));

        Assert.IsNull(made);
        Assert.AreEqual("paragraph:hello", Shape(component));
        Assert.AreEqual("\"big.png\" is larger than 1 KB.", component.Find(".bit-bke-err").TextContent);
        Assert.AreEqual("alert", component.Find(".bit-bke-err").GetAttribute("role"));
        Assert.IsTrue(file.Disposed, "The script's file is released, refused or not.");

        await component.InvokeAsync(() => component.Instance._OnText(id, "hello!", 6, false));

        Assert.AreEqual(0, component.FindAll(".bit-bke-err").Count);
    }

    [TestMethod]
    public async Task ALockedEditorShouldTakeNoImageFile()
    {
        var component = Render("hello", p => p.Add(x => x.Disabled, true));

        var made = await component.InvokeAsync(() => component.Instance._OnImageFile(null, null, 0, "x.png", "image/png", Png.Length, new FakeFile(Png)));

        Assert.IsNull(made);
        Assert.AreEqual("paragraph:hello", Shape(component));
    }

    // A file the script hands over, as .NET reads it.
    private sealed class FakeFile(byte[] content) : IJSStreamReference
    {
        public bool Disposed { get; private set; }

        public long Length => content.Length;

        public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
            => ValueTask.FromResult<Stream>(new MemoryStream(content));

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
