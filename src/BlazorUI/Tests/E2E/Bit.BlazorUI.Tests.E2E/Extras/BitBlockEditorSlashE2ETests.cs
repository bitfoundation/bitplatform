using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of the slash menu and the image block of BitBlockEditor on <c>/e2e/block-editor</c> (BL-49 §4, §12):
/// a slash typed in a text opening the menu, typing straight on into its filter, the arrows, Enter and Escape, a pick
/// turning the block or inserting an atom, the image panel asking for an address and giving the focus back, an upload
/// through OnImageUpload, an image file dropped or pasted, the block menu editing a selected image, and an axe scan of the
/// menu and of the panel.
/// </summary>
[TestClass]
[E2ERetry]
public class BitBlockEditorSlashE2ETests : E2ETestBase
{
    private const string Route = "/e2e/block-editor";

    // The first bytes of a PNG: enough for the editor, which reads the type the browser gives the file.
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D];

    private ILocator Hosts => Page.Locator("#bke-sls .bit-bke-txt");

    private ILocator Blocks => Page.Locator("#bke-sls .bit-bke-blk");

    private ILocator Markdown => Page.Locator("#bke-sls-md");

    private ILocator Json => Page.Locator("#bke-sls-json");

    private ILocator Uploads => Page.Locator("#bke-sls-uploads");

    private ILocator SlashMenu => Page.Locator("#bke-sls .bit-bke-sls");

    private ILocator Filter => SlashMenu.Locator(".bit-bke-sin");

    private ILocator Items => SlashMenu.Locator(".bit-bke-sli");

    private ILocator Panel => Page.Locator("#bke-sls .bit-bke-ipn");

    private ILocator PanelFields => Panel.Locator(".bit-bke-ipi");

    private ILocator Announcement => Page.Locator("#bke-sls .bit-bke-ann");

    // Puts the caret at an offset of a host.
    private static Task CaretAsync(ILocator host, int offset) => host.EvaluateAsync(@"(h, offset) => {
        h.focus();
        const w = document.createTreeWalker(h, NodeFilter.SHOW_TEXT);
        let seen = 0, n, node = h, at = h.childNodes.length;
        while ((n = w.nextNode())) {
            if (offset <= seen + n.length) { node = n; at = offset - seen; break; }
            seen += n.length;
        }
        const r = document.createRange();
        r.setStart(node, at);
        getSelection().removeAllRanges();
        getSelection().addRange(r);
    }", offset);

    // An image the test host serves, told apart by its query, so the browser never reaches out of it or misses one.
    private string LocalImage(string name) => new Uri(new Uri(Page.Url), $"/samples/fileinput-photo.png?{name}").ToString();

    // Types a slash after the first block's text and picks the image, which opens the panel.
    private async Task InsertImageAsync()
    {
        await CaretAsync(Hosts.First, 5);
        await Page.Keyboard.TypeAsync(" /image");
        await Expect(Items).ToHaveCountAsync(1);
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Panel).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task ASlash_OpensTheMenu_WhatIsTypedFiltersIt_AndEnterPicks()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.First, 5);
        // Typed in one go: what follows the slash reaches the filter even before the menu is there.
        await Page.Keyboard.TypeAsync(" /h1");

        await Expect(SlashMenu).ToBeVisibleAsync();
        await Expect(Filter).ToBeFocusedAsync();
        await Expect(Filter).ToHaveValueAsync("h1");
        await Expect(Items).ToHaveCountAsync(1);
        await Expect(Items.First).ToHaveTextAsync("Heading 1");

        await Page.Keyboard.PressAsync("Enter");

        await Expect(SlashMenu).ToHaveCountAsync(0);
        await Expect(Markdown).ToHaveTextAsync("# hello\n\nlast");
        await Expect(Announcement).ToHaveTextAsync(new Regex("^Turned into Heading 1"));
        await Expect(Hosts.First).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("!");
        await Expect(Markdown).ToHaveTextAsync("# hello!\n\nlast");
    }

    [TestMethod]
    public async Task TheArrowsMoveTheHighlight_AndEscapeKeepsTheSlash()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.First, 5);
        await Page.Keyboard.TypeAsync(" /");
        await Expect(Filter).ToBeFocusedAsync();
        await Expect(Filter).ToHaveAttributeAsync("aria-activedescendant", new Regex("-item-0$"));

        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Items.Nth(1)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Filter).ToHaveAttributeAsync("aria-activedescendant", new Regex("-item-1$"));

        await Page.Keyboard.PressAsync("Escape");

        await Expect(SlashMenu).ToHaveCountAsync(0);
        await Expect(Hosts.First).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("x");
        await Expect(Markdown).ToHaveTextAsync("hello /x\n\nlast");
    }

    [TestMethod]
    public async Task ADivider_TakesThePlaceOfABlockThatHeldOnlyTheSlash()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Nth(1), 4);
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Hosts).ToHaveCountAsync(3);
        // Typing that comes before the new block has the focus is held for it as text (the split's own hold).
        await Expect(Hosts.Nth(2)).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("/hr");
        await Expect(Items).ToHaveCountAsync(1);
        await Page.Keyboard.PressAsync("Enter");

        await Expect(Markdown).ToHaveTextAsync("hello\n\nlast\n\n---");
        await Expect(Announcement).ToHaveTextAsync(new Regex("^Inserted Divider"));
        await Expect(Hosts.Nth(2)).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("after");
        await Expect(Markdown).ToHaveTextAsync("hello\n\nlast\n\n---\n\nafter");
    }

    [TestMethod]
    public async Task TheImage_AsksForItsAddress_ThenGivesTheCaretBack()
    {
        await OpenAsync(Route);

        await InsertImageAsync();
        await Expect(PanelFields.First).ToBeFocusedAsync();

        var address = LocalImage("a.png");
        await Page.Keyboard.TypeAsync(address);
        await PanelFields.Nth(1).FillAsync("A cat");
        await PanelFields.Nth(1).PressAsync("Enter");

        await Expect(Panel).ToHaveCountAsync(0);
        await Expect(Json).ToContainTextAsync($"\"src\":\"{address}\"");
        await Expect(Json).ToContainTextAsync("\"alt\":\"A cat\"");
        await Expect(Page.Locator("#bke-sls .bit-bke-img img")).ToHaveAttributeAsync("alt", "A cat");

        // The caret goes to the paragraph after the image, which the pick made.
        await Expect(Hosts.Nth(1)).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("z");
        await Expect(Markdown).ToHaveTextAsync($"hello\n\n![A cat]({address})\n\nz\n\nlast");
    }

    [TestMethod]
    public async Task AnImageLeftWithNoAddress_OffersToAddOne()
    {
        await OpenAsync(Route);

        await InsertImageAsync();
        await Page.Keyboard.PressAsync("Escape");

        await Expect(Panel).ToHaveCountAsync(0);
        var add = Page.Locator("#bke-sls .bit-bke-iad");
        await Expect(add).ToHaveTextAsync("Add an image");

        await add.ClickAsync();

        await Expect(Panel).ToBeVisibleAsync();
        await Expect(PanelFields.First).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task AnUploadInThePanel_GoesThroughOnImageUpload()
    {
        await OpenAsync(Route);

        await InsertImageAsync();
        // Blazor's InputFile hears a picked file only once its script has set the input up, which on Server is a round
        // trip after the panel shows: a person never picks a file that fast.
        var file = Panel.Locator("input[type='file']");
        await file.EvaluateAsync("el => new Promise(done => { const ready = () => el._blazorInputFileNextFileId !== undefined ? done() : setTimeout(ready, 20); ready(); })");
        await file.SetInputFilesAsync(new FilePayload { Name = "x.png", MimeType = "image/png", Buffer = Png });

        await Expect(Uploads).ToHaveTextAsync("1");
        await Expect(Json).ToContainTextAsync("\"src\":\"/samples/fileinput-photo.png?file=x.png\"");
        await Expect(Panel).ToBeVisibleAsync();
        await Expect(PanelFields.First).ToHaveValueAsync("/samples/fileinput-photo.png?file=x.png");

        // The panel stays for the alternative text, and keeps the address an upload handed back.
        await PanelFields.Nth(1).FillAsync("Uploaded");
        await Panel.GetByRole(AriaRole.Button, new() { Name = "Apply" }).ClickAsync();

        await Expect(Panel).ToHaveCountAsync(0);
        await Expect(Json).ToContainTextAsync("\"src\":\"/samples/fileinput-photo.png?file=x.png\"");
        await Expect(Json).ToContainTextAsync("\"alt\":\"Uploaded\"");
    }

    [TestMethod]
    public async Task AnImageFileDropped_GoesInAfterTheBlockItLandedOn()
    {
        await OpenAsync(Route);

        var dropped = await Blocks.First.EvaluateAsync<bool>(@"(shell, bytes) => {
            const dt = new DataTransfer();
            dt.items.add(new File([new Uint8Array(bytes)], 'drop.png', { type: 'image/png' }));
            const over = new DragEvent('dragover', { bubbles: true, cancelable: true, dataTransfer: dt });
            if (!over.dataTransfer) return false;
            shell.dispatchEvent(over);
            shell.dispatchEvent(new DragEvent('drop', { bubbles: true, cancelable: true, dataTransfer: dt }));
            return over.defaultPrevented;
        }", Png.Select(b => (int)b).ToArray());

        if (dropped is false && IsWebKit) Assert.Inconclusive("This WebKit builds no drag event that carries files.");
        Assert.IsTrue(dropped, "Files dragged over the document are the editor's to take.");

        await Expect(Uploads).ToHaveTextAsync("1");
        await Expect(Blocks.Nth(1)).ToHaveAttributeAsync("data-type", "image");
        await Expect(Json).ToContainTextAsync("/samples/fileinput-photo.png?file=drop.png");
        await Expect(Announcement).ToHaveTextAsync(new Regex("^Image added"));
        await Expect(Hosts).ToHaveCountAsync(2);
    }

    [TestMethod]
    public async Task AnImageFilePasted_GoesInAfterItsText()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.First, 5);
        var pasted = await Hosts.First.EvaluateAsync<bool>(@"(host, bytes) => {
            const dt = new DataTransfer();
            dt.items.add(new File([new Uint8Array(bytes)], 'paste.png', { type: 'image/png' }));
            const paste = new ClipboardEvent('paste', { bubbles: true, cancelable: true, clipboardData: dt });
            if (!paste.clipboardData || paste.clipboardData.files.length === 0) return false;
            host.dispatchEvent(paste);
            return true;
        }", Png.Select(b => (int)b).ToArray());

        if (pasted is false) Assert.Inconclusive("This engine builds no paste event that carries files.");

        await Expect(Uploads).ToHaveTextAsync("1");
        await Expect(Blocks.Nth(1)).ToHaveAttributeAsync("data-type", "image");
        await Expect(Json).ToContainTextAsync("/samples/fileinput-photo.png?file=paste.png");
    }

    [TestMethod]
    public async Task TheBlockMenuAndEnter_EditASelectedImage()
    {
        await OpenAsync(Route);

        await InsertImageAsync();
        await Page.Keyboard.TypeAsync(LocalImage("b.png"));
        await PanelFields.First.PressAsync("Enter");
        await Expect(Panel).ToHaveCountAsync(0);

        var image = Blocks.Nth(1);
        await image.HoverAsync();
        await image.Locator("> .bit-bke-hdl").ClickAsync();
        await Page.Locator("#bke-sls .bit-bke-mni", new() { HasText = "Edit image" }).ClickAsync();

        await Expect(Panel).ToBeVisibleAsync();
        // The panel takes the focus into its first field as it opens, which would take the text along.
        await Expect(PanelFields.First).ToBeFocusedAsync();
        await PanelFields.Nth(2).FillAsync("A caption");
        await PanelFields.Nth(2).PressAsync("Enter");

        await Expect(Json).ToContainTextAsync("\"caption\":\"A caption\"");
        await Expect(Page.Locator("#bke-sls .bit-bke-img figcaption")).ToHaveTextAsync("A caption");
        // Opened on the image, the panel gives the focus back to it, selected.
        await Expect(image).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Page.Locator("#bke-sls .bit-bke-doc")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Enter");
        await Expect(Panel).ToBeVisibleAsync();
        await Expect(PanelFields.Nth(2)).ToHaveValueAsync("A caption");

        await Page.Keyboard.PressAsync("Escape");
        await Expect(Panel).ToHaveCountAsync(0);
        await Expect(image).ToHaveAttributeAsync("aria-selected", "true");
    }

    [TestMethod]
    public async Task AClickOutside_ClosesTheSlashMenu()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.First, 5);
        await Page.Keyboard.TypeAsync(" /");
        await Expect(SlashMenu).ToBeVisibleAsync();

        await Markdown.ClickAsync();

        await Expect(SlashMenu).ToHaveCountAsync(0);
        await Expect(Markdown).ToHaveTextAsync("hello /\n\nlast");
    }

    [TestMethod]
    public async Task Axe_TheSlashMenuAndTheImagePanelHaveNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.First, 5);
        await Page.Keyboard.TypeAsync(" /");
        await Expect(SlashMenu).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync("#slash");

        await Page.Keyboard.TypeAsync("image");
        await Expect(Items).ToHaveCountAsync(1);
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Panel).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync("#slash");
    }
}
