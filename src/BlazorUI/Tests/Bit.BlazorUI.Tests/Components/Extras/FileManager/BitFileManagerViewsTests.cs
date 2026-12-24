using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FileManager;

/// <summary>
/// BitFileManager's views and panes (BL-56 stage 3) over the in-memory provider: the folder tree and its keys, the tiles,
/// the details pane and its previews, the app's columns, the icon and type selectors, and the handles that resize the tree
/// and the pane.
/// </summary>
[TestClass]
public class BitFileManagerViewsTests : BunitTestContext
{
    private static readonly DateTimeOffset When = new(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    // Files/{Documents/{Reports/, notes.txt}, Pictures/{cat.png}, readme.md}
    private static BitFileManagerMemoryProvider Seed()
    {
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFolder("Documents/Reports");
        provider.AddFile("Documents/notes.txt", 12, When.AddDays(-2));
        provider.AddFile("Pictures/cat.png", 5 * 1024 * 1024, When);
        provider.AddFile("readme.md", 7, When, content: Encoding.UTF8.GetBytes("# Hello"));
        return provider;
    }

    private IRenderedComponent<BitFileManager> RenderManager(BitFileManagerProvider? provider,
                                                            Action<ComponentParameterCollectionBuilder<BitFileManager>>? extra = null)
    {
        return RenderComponent<BitFileManager>(p =>
        {
            p.Add(c => c.Provider, provider);
            extra?.Invoke(p);
        });
    }

    private static List<string> TreeNames(IRenderedComponent<BitFileManager> manager) =>
        manager.FindAll("[role=treeitem] .bit-flm-tnn").Select(e => e.TextContent).ToList();

    private static IElement Node(IRenderedComponent<BitFileManager> manager, string name) =>
        manager.FindAll("[role=treeitem]").Single(n => n.QuerySelector(".bit-flm-tnn")!.TextContent == name);

    private static string? TreeTabStop(IRenderedComponent<BitFileManager> manager) =>
        manager.FindAll("[role=treeitem]").SingleOrDefault(n => n.GetAttribute("tabindex") == "0")?.QuerySelector(".bit-flm-tnn")?.TextContent;

    private static List<string> Names(IRenderedComponent<BitFileManager> manager) =>
        manager.FindAll(".bit-flm-row .bit-flm-nam").Select(e => e.TextContent).ToList();

    private static IElement Row(IRenderedComponent<BitFileManager> manager, string name) =>
        manager.FindAll(".bit-flm-row").Single(r => r.QuerySelector(".bit-flm-nam")!.TextContent == name);

    private static IElement Tile(IRenderedComponent<BitFileManager> manager, string name) =>
        manager.FindAll(".bit-flm-til").Single(t => t.GetAttribute("aria-label") == name);

    private static IElement Handle(IRenderedComponent<BitFileManager> manager, string which) =>
        manager.Find($".bit-flm-spl[data-bit-flm-split={which}]");

    // Waits for what no render follows (WaitForAssertion checks again on a render alone).
    private static void Eventually(Func<bool> condition)
    {
        var until = DateTime.UtcNow + Wait;
        while (condition() is false && DateTime.UtcNow < until) System.Threading.Thread.Sleep(20);
    }

    [TestMethod]
    public void TheTreeShowsTheRootsFolders_WithTheFolderShownCurrent()
    {
        var manager = RenderManager(Seed());

        var tree = manager.Find("[role=tree]");
        Assert.AreEqual("Folder tree", tree.GetAttribute("aria-label"));
        CollectionAssert.AreEqual(new[] { "Files", "Documents", "Pictures" }, TreeNames(manager));

        var root = Node(manager, "Files");
        Assert.AreEqual("1", root.GetAttribute("aria-level"));
        Assert.AreEqual("true", root.GetAttribute("aria-expanded"));
        Assert.AreEqual("true", root.GetAttribute("aria-selected"));
        Assert.AreEqual("Files", TreeTabStop(manager));

        var documents = Node(manager, "Documents");
        Assert.AreEqual("2", documents.GetAttribute("aria-level"));
        Assert.AreEqual("2", documents.GetAttribute("aria-setsize"));
        Assert.AreEqual("1", documents.GetAttribute("aria-posinset"));
        Assert.AreEqual("false", documents.GetAttribute("aria-expanded"), "It has a subfolder.");
        Assert.AreEqual("false", documents.GetAttribute("aria-selected"));

        Assert.IsNull(Node(manager, "Pictures").GetAttribute("aria-expanded"), "It has no subfolder, and so no expander.");
        Assert.AreEqual(0, Node(manager, "Pictures").QuerySelectorAll(".bit-flm-txi").Length);
    }

    [TestMethod]
    public void TheTreeFollowsTheFolderShown_ExpandingItsAncestors()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Documents/Reports")!.Id));

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Files", "Documents", "Reports", "Pictures" }, TreeNames(manager)), Wait);

        Assert.AreEqual("true", Node(manager, "Documents").GetAttribute("aria-expanded"));
        Assert.AreEqual("3", Node(manager, "Reports").GetAttribute("aria-level"));
        Assert.AreEqual("true", Node(manager, "Reports").GetAttribute("aria-selected"));
        Assert.AreEqual("Reports", TreeTabStop(manager));
    }

    [TestMethod]
    public void TheArrowKeysMoveThroughTheTree_RightExpandsAndLeftCollapses_EnterShowsTheFolder()
    {
        var manager = RenderManager(Seed());

        Node(manager, "Files").KeyDown(Key.Down);
        Assert.AreEqual("Documents", TreeTabStop(manager));

        Node(manager, "Documents").KeyDown(Key.Right);
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Files", "Documents", "Reports", "Pictures" }, TreeNames(manager)), Wait);
        Assert.AreEqual("true", Node(manager, "Documents").GetAttribute("aria-expanded"));
        Assert.AreEqual("Documents", TreeTabStop(manager), "Right expands first, and stays.");

        Node(manager, "Documents").KeyDown(Key.Right);
        Assert.AreEqual("Reports", TreeTabStop(manager));

        Node(manager, "Reports").KeyDown(Key.Left);
        Assert.AreEqual("Documents", TreeTabStop(manager), "Left goes to the folder it is in.");

        Node(manager, "Documents").KeyDown(Key.Left);
        CollectionAssert.AreEqual(new[] { "Files", "Documents", "Pictures" }, TreeNames(manager));
        Assert.AreEqual("false", Node(manager, "Documents").GetAttribute("aria-expanded"));

        Node(manager, "Documents").KeyDown(Key.End);
        Assert.AreEqual("Pictures", TreeTabStop(manager));
        Node(manager, "Pictures").KeyDown(Key.Home);
        Assert.AreEqual("Files", TreeTabStop(manager));

        Node(manager, "Files").KeyDown(Key.Get('p'));
        Assert.AreEqual("Pictures", TreeTabStop(manager), "Typing jumps to a folder.");

        Node(manager, "Pictures").KeyDown(Key.Enter);
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "cat.png" }, Names(manager)), Wait);
        Assert.AreEqual("Pictures", manager.Instance.Folder!.Name);
        Assert.AreEqual("true", Node(manager, "Pictures").GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void RightAndLeftSwapInALayoutReadRightToLeft()
    {
        Context.JSInterop.UseRtl();
        var manager = RenderManager(Seed());

        Node(manager, "Documents").KeyDown(Key.Left);
        manager.WaitForAssertion(() => Assert.AreEqual("true", Node(manager, "Documents").GetAttribute("aria-expanded")), Wait);

        Node(manager, "Documents").KeyDown(Key.Right);
        Assert.AreEqual("false", Node(manager, "Documents").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void AClickShowsAFolder_AndItsExpanderExpandsItWithoutShowingIt()
    {
        var manager = RenderManager(Seed());

        Node(manager, "Documents").QuerySelector(".bit-flm-tex")!.Click();
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Files", "Documents", "Reports", "Pictures" }, TreeNames(manager)), Wait);
        Assert.AreEqual("Files", manager.Instance.Folder!.Name, "The expander does not show the folder.");

        Node(manager, "Reports").Click();
        manager.WaitForAssertion(() => Assert.AreEqual("Reports", manager.Instance.Folder!.Name), Wait);
        Assert.AreEqual("Reports", TreeTabStop(manager));
    }

    [TestMethod]
    public void AFolderWhoseListingFails_Collapses_AndTheFailureGoesToOnError()
    {
        var errors = new List<BitFileManagerErrorEventArgs>();
        var provider = Seed();
        var documents = provider.Find("Documents")!.Id;
        var manager = RenderManager(provider, p => p.Add(c => c.OnError, (BitFileManagerErrorEventArgs e) => errors.Add(e)));

        provider.FailWith = (operation, id) => operation == BitFileManagerOperationKind.List && id == documents
                                                ? new BitFileManagerException(BitFileManagerErrorKind.Denied)
                                                : null;
        Node(manager, "Documents").KeyDown(Key.Right);

        manager.WaitForAssertion(() => Assert.HasCount(1, errors), Wait);
        Assert.AreEqual(BitFileManagerOperationKind.List, errors[0].Operation);
        Assert.AreEqual(documents, errors[0].Id);
        Assert.AreEqual("false", Node(manager, "Documents").GetAttribute("aria-expanded"));
        Assert.AreEqual("You don't have permission to do that.", manager.Instance.Announcement);
    }

    [TestMethod]
    public void WithoutShowTree_ThereIsNoTree_AndShowingItAgainFindsTheFolderShown()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.ShowTree, false).Add(c => c.FolderId, provider.Find("Documents")!.Id));

        Assert.AreEqual(0, manager.FindAll("[role=tree]").Count);
        Assert.AreEqual(0, manager.FindAll(".bit-flm-spl").Count);

        manager.Render(p => p.Add(c => c.ShowTree, true));

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Files", "Documents", "Pictures" }, TreeNames(manager)), Wait);
        Assert.AreEqual("Documents", TreeTabStop(manager));
    }

    [TestMethod]
    public void TilesAreAListboxOfOptions_NamedAndDescribed()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.View, BitFileManagerView.Tiles));

        var list = manager.Find("[role=listbox]");
        Assert.AreEqual("true", list.GetAttribute("aria-multiselectable"));
        Assert.AreEqual(0, manager.FindAll("[role=grid]").Count);

        var tiles = manager.FindAll(".bit-flm-til");
        CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "readme.md" }, tiles.Select(t => t.GetAttribute("aria-label")).ToList());
        Assert.IsTrue(tiles.All(t => t.GetAttribute("role") == "option" && t.GetAttribute("aria-selected") == "false" && t.GetAttribute("aria-rowindex") is null));

        var readme = Tile(manager, "readme.md");
        var description = manager.Find($"#{readme.GetAttribute("aria-describedby")}");
        Assert.AreEqual("Text document, 7 bytes", description.TextContent);
        StringAssert.Contains(readme.QuerySelector(".bit-flm-tic")!.ClassName, "bit-icon--TextDocument");
        Assert.AreEqual("Folder", manager.Find($"#{Tile(manager, "Documents").GetAttribute("aria-describedby")}").TextContent);
    }

    [TestMethod]
    public void InTiles_LeftAndRightMoveAlongARow_TheOtherWayRoundRightToLeft()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.View, BitFileManagerView.Tiles));

        Tile(manager, "Documents").KeyDown(Key.Right);
        Assert.HasCount(1, manager.Instance.Selection);
        Assert.AreEqual("true", Tile(manager, "Pictures").GetAttribute("aria-selected"));
        Assert.Contains("bit-flm-tsl", Tile(manager, "Pictures").ClassName);

        Context.JSInterop.UseRtl();
        Tile(manager, "Pictures").KeyDown(Key.Left);
        Assert.AreEqual("true", Tile(manager, "readme.md").GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void TheToolbarSwitchesTheView_AndSaysWhichIsOn()
    {
        var views = new List<BitFileManagerView>();
        var manager = RenderManager(Seed(), p => p.Add(c => c.ViewChanged, (BitFileManagerView v) => views.Add(v)));

        Assert.AreEqual("true", manager.Find(".bit-flm-vdt").GetAttribute("aria-pressed"));
        Assert.AreEqual("false", manager.Find(".bit-flm-vtl").GetAttribute("aria-pressed"));
        StringAssert.Contains(manager.Find(".bit-flm-vtl i").ClassName, "bit-icon-ex--Tiles");

        manager.Find(".bit-flm-vtl").Click();

        CollectionAssert.AreEqual(new[] { BitFileManagerView.Tiles }, views);
        Assert.AreEqual(1, manager.FindAll("[role=listbox]").Count);
        Assert.AreEqual("true", manager.Find(".bit-flm-vtl").GetAttribute("aria-pressed"));

        manager.Find(".bit-flm-vdt").Click();
        Assert.AreEqual(1, manager.FindAll("[role=grid]").Count);
    }

    [TestMethod]
    public void AThumbnailIsDrawnOnlyFromAnAddressAnImageMayLoad()
    {
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFile("a.png", 1, thumbnailUrl: "https://example.com/a.png");
        provider.AddFile("b.png", 1, thumbnailUrl: "javascript:alert(1)");
        provider.AddFile("c.png", 1, thumbnailUrl: "java\tscript:alert(1)");
        var manager = RenderManager(provider, p => p.Add(c => c.View, BitFileManagerView.Tiles));

        var image = Tile(manager, "a.png").QuerySelector("img")!;
        Assert.AreEqual("https://example.com/a.png", image.GetAttribute("src"));
        Assert.AreEqual("lazy", image.GetAttribute("loading"));
        Assert.AreEqual("", image.GetAttribute("alt"));
        Assert.IsNull(Tile(manager, "b.png").QuerySelector("img"));
        Assert.IsNull(Tile(manager, "c.png").QuerySelector("img"));
    }

    [TestMethod]
    public void TheDetailsPaneDescribesTheCurrentItem_OrTheFolderShownWhenNoneIs()
    {
        var manager = RenderManager(new BitFileManagerMemoryProvider(), p => p.Add(c => c.ShowDetails, true));

        var pane = manager.Find(".bit-flm-pan");
        Assert.AreEqual("region", pane.GetAttribute("role"));
        Assert.AreEqual("Details pane", pane.GetAttribute("aria-label"));
        Assert.AreEqual("0", pane.GetAttribute("tabindex"));
        Assert.AreEqual("Files", manager.Find(".bit-flm-pnm").TextContent, "An empty root: the folder shown.");

        var provider = Seed();
        manager.Render(p => p.Add(c => c.Provider, provider));
        Row(manager, "readme.md").Click();

        Assert.AreEqual("readme.md", manager.Find(".bit-flm-pnm").TextContent);
        var properties = manager.FindAll(".bit-flm-prp > div").ToDictionary(d => d.QuerySelector("dt")!.TextContent, d => d.QuerySelector("dd")!.TextContent);
        Assert.AreEqual("Text document", properties["Type"]);
        Assert.AreEqual("7 bytes", properties["Size"]);
        Assert.AreEqual("Files", properties["Location"]);
        Assert.IsTrue(properties.ContainsKey("Date modified"));
    }

    [TestMethod]
    public void TheDetailsPaneSummarisesASelectionOfMoreThanOneItem()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.ShowDetails, true));

        Row(manager, "Documents").KeyDown(Key.Get('a') + Key.Control);

        Assert.AreEqual("3 selected (7 bytes)", manager.Find(".bit-flm-pnm").TextContent);
        Assert.AreEqual(0, manager.FindAll(".bit-flm-prp").Count);
    }

    [TestMethod]
    public void TextIsPreviewedInACodeBlock_ReadThroughTheProvider()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.ShowDetails, true));

        Row(manager, "readme.md").Click();

        manager.WaitForAssertion(() => StringAssert.Contains(manager.Find(".bit-flm-pvw .bit-cdb").TextContent, "Hello"), Wait);
    }

    [TestMethod]
    public void AnImageAtAnAddressIsPreviewed_AndAScriptsAddressIsNot()
    {
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFile("a.png", 1, contentUrl: "https://example.com/a.png");
        provider.AddFile("b.png", 1, contentUrl: "javascript:alert(1)");
        var manager = RenderManager(provider, p => p.Add(c => c.ShowDetails, true));

        Row(manager, "a.png").Click();
        manager.WaitForAssertion(() => Assert.AreEqual("https://example.com/a.png", manager.Find(".bit-flm-pvw .bit-imv img").GetAttribute("src")), Wait);

        Row(manager, "b.png").Click();
        manager.WaitForAssertion(() => Assert.AreEqual(1, manager.FindAll(".bit-flm-pvw .bit-flm-pic").Count), Wait);
        System.Threading.Thread.Sleep(300);
        manager.Render();
        Assert.AreEqual(0, manager.FindAll(".bit-flm-pvw .bit-imv").Count);
    }

    [TestMethod]
    public void AnImageSentAsAStreamIsPreviewedFromAnAddressTheBrowserMakes_LetGoOfAfterward()
    {
        Context.JSInterop.Setup<string?>("BitBlazorUI.FileManager.objectUrl", _ => true).SetResult("blob:https://example.com/1");
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFile("a.png", 3, content: [1, 2, 3]);
        provider.AddFile("b.txt", 1, content: [65]);
        var manager = RenderManager(provider, p => p.Add(c => c.ShowDetails, true));

        Row(manager, "a.png").Click();
        manager.WaitForAssertion(() => Assert.AreEqual("blob:https://example.com/1", manager.Find(".bit-flm-pvw .bit-imv img").GetAttribute("src")), Wait);

        Row(manager, "b.txt").Click();
        manager.WaitForAssertion(() => Assert.IsTrue(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.FileManager.revokeUrl" &&
                                                                                           (string?)i.Arguments[0] == "blob:https://example.com/1")), Wait);
    }

    [TestMethod]
    public void APreviewThatFails_ShowsTheIcon_AndGoesToOnError()
    {
        var errors = new List<BitFileManagerErrorEventArgs>();
        var provider = Seed();
        provider.FailWith = (operation, _) => operation == BitFileManagerOperationKind.Open ? new BitFileManagerException(BitFileManagerErrorKind.Unavailable) : null;
        var manager = RenderManager(provider, p => p.Add(c => c.ShowDetails, true).Add(c => c.OnError, (BitFileManagerErrorEventArgs e) => errors.Add(e)));

        Row(manager, "readme.md").Click();

        // A failed preview draws nothing new, so nothing renders to check again on.
        Eventually(() => errors.Count > 0);
        Assert.HasCount(1, errors);
        Assert.AreEqual(BitFileManagerOperationKind.Open, errors[0].Operation);
        Assert.AreEqual(1, manager.FindAll(".bit-flm-pvw .bit-flm-pic").Count);
    }

    [TestMethod]
    public void ThePreviewAndDetailsTemplatesReplaceTheirParts_AndReadNothing()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.ShowDetails, true)
                                                  .Add(c => c.PreviewTemplate, item => b => b.AddMarkupContent(0, $"<b class=\"pt\">{item.Name}</b>"))
                                                  .Add(c => c.DetailsTemplate, item => b => b.AddMarkupContent(0, $"<i class=\"dt\">{item.Name}</i>")));

        Row(manager, "readme.md").Click();

        Assert.AreEqual("readme.md", manager.Find(".bit-flm-pvw .pt").TextContent);
        Assert.AreEqual("readme.md", manager.Find(".bit-flm-pan .dt").TextContent);
        Assert.AreEqual(0, manager.FindAll(".bit-flm-prp").Count);
        System.Threading.Thread.Sleep(300);
        Assert.AreEqual(0, manager.FindAll(".bit-cdb").Count, "A preview template reads nothing.");
    }

    [TestMethod]
    public void TheToolbarShowsAndHidesTheDetailsPane()
    {
        var shown = new List<bool>();
        var manager = RenderManager(Seed(), p => p.Add(c => c.ShowDetailsChanged, (bool v) => shown.Add(v)));

        Assert.AreEqual(0, manager.FindAll(".bit-flm-pan").Count);
        Assert.AreEqual("false", manager.Find(".bit-flm-dpb").GetAttribute("aria-pressed"));

        manager.Find(".bit-flm-dpb").Click();

        CollectionAssert.AreEqual(new[] { true }, shown);
        Assert.AreEqual(1, manager.FindAll(".bit-flm-pan").Count);
        Assert.AreEqual("true", manager.Find(".bit-flm-dpb").GetAttribute("aria-pressed"));
        Assert.AreEqual(manager.Find(".bit-flm-pan").Id, manager.Find(".bit-flm-dpb").GetAttribute("aria-controls"));
    }

    [TestMethod]
    public void TheAppsColumnsAreDrawnInTheirOrder_WithTheirTracks()
    {
        var owner = new BitFileManagerColumn { Title = "Owner", Value = item => item.IsFolder ? null : "me", Class = "own" };
        var manager = RenderManager(Seed(), p => p.Add(c => c.Columns, new[] { BitFileManagerColumn.Name, owner, BitFileManagerColumn.Size }));

        CollectionAssert.AreEqual(new[] { "Name", "Owner", "Size" },
                                  manager.FindAll(".bit-flm-hdr [role=columnheader]").Skip(1).Select(h => h.TextContent.Trim()).ToList());
        Assert.AreEqual("me", Row(manager, "readme.md").QuerySelector(".bit-flm-ccu.own")!.TextContent);
        Assert.AreEqual(0, Row(manager, "readme.md").QuerySelectorAll(".bit-flm-cmd").Length);

        var style = manager.Find(".bit-flm").GetAttribute("style")!;
        StringAssert.Contains(style, "--bit-flm-cols:minmax(0, 1fr) minmax(6rem, 10rem) minmax(4.5rem, 6rem)");
        StringAssert.Contains(style, "--bit-flm-ncols:minmax(0, 1fr) minmax(6rem, 10rem) minmax(4.5rem, 6rem)");
    }

    [TestMethod]
    public void AnAppsColumnSortsByItsValue_AndTheSortCarriesItsKey()
    {
        var sorts = new List<BitFileManagerSort?>();
        var length = new BitFileManagerColumn { Key = "length", Title = "Length", SortValue = item => item.Name.Length, Value = item => item.Name.Length.ToString() };
        var manager = RenderManager(Seed(), p => p.Add(c => c.Columns, new[] { BitFileManagerColumn.Name, length })
                                                  .Add(c => c.SortChanged, (BitFileManagerSort? s) => sorts.Add(s)));

        var header = manager.FindAll(".bit-flm-hdr [role=columnheader]")[2];
        header.QuerySelector("button")!.Click();

        Assert.AreEqual("length", sorts.Single()!.Value.Key);
        Assert.AreEqual("ascending", manager.FindAll(".bit-flm-hdr [role=columnheader]")[2].GetAttribute("aria-sort"));
        CollectionAssert.AreEqual(new[] { "Pictures", "Documents", "readme.md" }, Names(manager), "Folders first, each by its length.");

        manager.FindAll(".bit-flm-hdr [role=columnheader]")[2].QuerySelector("button")!.Click();
        Assert.IsTrue(sorts[1]!.Value.Descending);
        CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "readme.md" }, Names(manager));
    }

    [TestMethod]
    public void AColumnWithATemplateAlone_DoesNotSort_AndItsCellsFollowTheParameters()
    {
        var suffix = "!";
        var tagged = new BitFileManagerColumn
        {
            Title = "Tag",
            Template = item => b =>
            {
                b.OpenComponent<BitText>(0);
                b.AddAttribute(1, nameof(BitText.ChildContent), (RenderFragment)(c => c.AddContent(0, item.Name + suffix)));
                b.CloseComponent();
            }
        };
        var manager = RenderManager(Seed(), p => p.Add(c => c.Columns, new[] { BitFileManagerColumn.Name, tagged }));

        Assert.AreEqual(0, manager.FindAll(".bit-flm-hdr [role=columnheader]")[2].QuerySelectorAll("button").Length);
        Assert.AreEqual("Tag", manager.FindAll(".bit-flm-hdr .bit-flm-hdt").Single().TextContent);
        StringAssert.Contains(Row(manager, "readme.md").QuerySelector(".bit-flm-ccu")!.TextContent, "readme.md!");

        suffix = "?";
        manager.Render(p => p.Add(c => c.EmptyText, "None"));
        StringAssert.Contains(Row(manager, "readme.md").QuerySelector(".bit-flm-ccu")!.TextContent, "readme.md?");
    }

    [TestMethod]
    public void AWidthThatWouldBreakTheStyle_IsNotWritten()
    {
        var bad = new BitFileManagerColumn { Title = "Bad", Value = _ => "x", Width = "1fr; color: red" };
        var manager = RenderManager(Seed(), p => p.Add(c => c.Columns, new[] { BitFileManagerColumn.Name, bad }));

        var style = manager.Find(".bit-flm").GetAttribute("style")!;
        StringAssert.Contains(style, "--bit-flm-cols:minmax(0, 1fr) minmax(6rem, 10rem)");
        Assert.IsFalse(style.Contains("color: red"));
    }

    [TestMethod]
    public void TheIconAndTypeSelectorsReplaceTheKindsOwn()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.ShowDetails, true)
                                                  .Add(c => c.IconSelector, item => item.Name == "readme.md" ? BitIconInfo.Bit("Contact") : null)
                                                  .Add(c => c.TypeSelector, item => item.Name == "readme.md" ? "Read me" : null));

        var readme = Row(manager, "readme.md");
        StringAssert.Contains(readme.QuerySelector(".bit-flm-ico")!.ClassName, "bit-icon--Contact");
        Assert.AreEqual("Read me", readme.QuerySelector(".bit-flm-cty")!.TextContent);
        Assert.AreEqual("Folder", Row(manager, "Documents").QuerySelector(".bit-flm-cty")!.TextContent);

        readme.Click();
        var properties = manager.FindAll(".bit-flm-prp > div").ToDictionary(d => d.QuerySelector("dt")!.TextContent, d => d.QuerySelector("dd")!.TextContent);
        Assert.AreEqual("Read me", properties["Type"]);
    }

    [TestMethod]
    public void TheHandlesResizeWithTheArrowKeys_HomeAndEnd()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.ShowDetails, true));

        var tree = Handle(manager, "tree");
        Assert.AreEqual("separator", tree.GetAttribute("role"));
        Assert.AreEqual("vertical", tree.GetAttribute("aria-orientation"));
        Assert.AreEqual("0", tree.GetAttribute("tabindex"));
        Assert.AreEqual("224", tree.GetAttribute("aria-valuenow"));
        Assert.AreEqual("128", tree.GetAttribute("aria-valuemin"));
        Assert.AreEqual("480", tree.GetAttribute("aria-valuemax"));
        Assert.AreEqual(manager.Find("[role=tree]").Id, tree.GetAttribute("aria-controls"));

        Handle(manager, "tree").KeyDown(Key.Right);
        Assert.AreEqual("240", Handle(manager, "tree").GetAttribute("aria-valuenow"));
        StringAssert.Contains(manager.Find("[role=tree]").GetAttribute("style"), "inline-size:240px");

        Handle(manager, "tree").KeyDown(Key.Right + Key.Shift);
        Assert.AreEqual("304", Handle(manager, "tree").GetAttribute("aria-valuenow"));
        Handle(manager, "tree").KeyDown(Key.Home);
        Assert.AreEqual("128", Handle(manager, "tree").GetAttribute("aria-valuenow"));
        Handle(manager, "tree").KeyDown(Key.End);
        Assert.AreEqual("480", Handle(manager, "tree").GetAttribute("aria-valuenow"));

        Assert.AreEqual("288", Handle(manager, "details").GetAttribute("aria-valuenow"));
        Handle(manager, "details").KeyDown(Key.Right);
        Assert.AreEqual("272", Handle(manager, "details").GetAttribute("aria-valuenow"), "The pane is at the end of the line: Right narrows it.");
        Handle(manager, "details").KeyDown(Key.Left);
        Assert.AreEqual("288", Handle(manager, "details").GetAttribute("aria-valuenow"));
    }

    [TestMethod]
    public void TheHandlesArrowsSwapRightToLeft_AndADraggedWidthIsKeptWithinItsBounds()
    {
        Context.JSInterop.UseRtl();
        var manager = RenderManager(Seed());

        Handle(manager, "tree").KeyDown(Key.Left);
        Assert.AreEqual("240", Handle(manager, "tree").GetAttribute("aria-valuenow"), "Left is toward the list in a layout read right to left.");

        manager.InvokeAsync(() => manager.Instance._Resized("tree", 300));
        Assert.AreEqual("300", Handle(manager, "tree").GetAttribute("aria-valuenow"));

        manager.InvokeAsync(() => manager.Instance._Resized("tree", 5000));
        Assert.AreEqual("480", Handle(manager, "tree").GetAttribute("aria-valuenow"));
    }

    [TestMethod]
    public void ADisabledFileManagersTreeAndHandlesDoNothing()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.Disabled, true));

        Assert.AreEqual("true", manager.Find("[role=tree]").GetAttribute("aria-disabled"));
        Node(manager, "Documents").KeyDown(Key.Right);
        Assert.AreEqual("false", Node(manager, "Documents").GetAttribute("aria-expanded"));

        Node(manager, "Pictures").Click();
        Assert.AreEqual("Files", manager.Instance.Folder!.Name);

        Handle(manager, "tree").KeyDown(Key.Right);
        Assert.AreEqual("224", Handle(manager, "tree").GetAttribute("aria-valuenow"));
    }
}
