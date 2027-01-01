using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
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
    public void ColumnsChangedInTheirList_ChangeTheTracksToo()
    {
        var columns = new List<BitFileManagerColumn> { BitFileManagerColumn.Name, BitFileManagerColumn.Size };
        var manager = RenderManager(Seed(), p => p.Add(c => c.Columns, columns));
        StringAssert.Contains(manager.Find(".bit-flm").GetAttribute("style")!, "--bit-flm-cols:minmax(0, 1fr) minmax(4.5rem, 6rem)");

        columns[1] = new BitFileManagerColumn { Title = "Owner", Value = _ => "me", Width = "9rem" };
        manager.Render(p => p.Add(c => c.Columns, columns));

        StringAssert.Contains(manager.Find(".bit-flm").GetAttribute("style")!, "--bit-flm-cols:minmax(0, 1fr) 9rem");

        columns.Clear();
        manager.Render(p => p.Add(c => c.Columns, columns));
        Assert.IsFalse((manager.Find(".bit-flm").GetAttribute("style") ?? "").Contains("--bit-flm-cols"), "The built-in columns' tracks are the stylesheet's.");
    }

    [TestMethod]
    public void NameClickedWhileTheSortsKeyIsNoColumns_SortsByNameAndDropsTheKey()
    {
        var sorts = new List<BitFileManagerSort?>();
        var manager = RenderManager(Seed(), p => p.Add(c => c.Sort, BitFileManagerSort.ByKey("gone"))
                                                  .Add(c => c.SortChanged, (BitFileManagerSort? s) => sorts.Add(s)));

        Assert.AreEqual("ascending", manager.Find(".bit-flm-hdr .bit-flm-cnm").GetAttribute("aria-sort"));
        manager.Find(".bit-flm-hdr .bit-flm-cnm button").Click();

        Assert.AreEqual(new BitFileManagerSort(BitFileManagerSortColumn.Name, true), sorts.Single());
        CollectionAssert.AreEqual(new[] { "Pictures", "Documents", "readme.md" }, Names(manager));
    }

    [TestMethod]
    public void WhatTheSelectorsReadChanged_TheRowsSayItAfterTheNextParameters()
    {
        var state = "old";
        BitIconInfo? Icon(BitFileManagerItem _) => BitIconInfo.Bit(state == "old" ? "Contact" : "Mail");
        string? Type(BitFileManagerItem item) => $"{state} {item.Name}";
        string Size(long size) => $"{state} {size}";
        void Parameters(ComponentParameterCollectionBuilder<BitFileManager> p) =>
            p.Add(c => c.IconSelector, Icon).Add(c => c.TypeSelector, Type).Add(c => c.FileSizeFormatter, Size);

        var manager = RenderManager(Seed(), Parameters);
        Assert.AreEqual("old readme.md", Row(manager, "readme.md").QuerySelector(".bit-flm-cty")!.TextContent);

        state = "new";
        manager.Render(Parameters);

        var row = Row(manager, "readme.md");
        Assert.AreEqual("new readme.md", row.QuerySelector(".bit-flm-cty")!.TextContent);
        Assert.AreEqual("new 7", row.QuerySelector(".bit-flm-csz")!.TextContent);
        StringAssert.Contains(row.QuerySelector(".bit-flm-ico")!.ClassName, "bit-icon--Mail");
    }

    [TestMethod]
    public void WhatTheActiveSortReadsChanged_TheRowsAreSortedAgain()
    {
        var order = new Dictionary<string, int> { ["Documents"] = 1, ["Pictures"] = 2 };
        int Rank(BitFileManagerItem item) => order.GetValueOrDefault(item.Name);
        var rank = new BitFileManagerColumn { Key = "rank", SortValue = item => Rank(item), Value = item => Rank(item).ToString() };
        var columns = new[] { BitFileManagerColumn.Name, rank };

        var byKey = RenderManager(Seed(), p => p.Add(c => c.Columns, columns).Add(c => c.Sort, BitFileManagerSort.ByKey("rank")));
        var byType = RenderManager(Seed(), p => p.Add(c => c.TypeSelector, item => Rank(item).ToString()).Add(c => c.Sort, new BitFileManagerSort(BitFileManagerSortColumn.Type)));
        CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "readme.md" }, Names(byKey));
        CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "readme.md" }, Names(byType));

        order["Documents"] = 3;
        byKey.Render(p => p.Add(c => c.EmptyText, "None"));
        byType.Render(p => p.Add(c => c.EmptyText, "None"));

        CollectionAssert.AreEqual(new[] { "Pictures", "Documents", "readme.md" }, Names(byKey));
        CollectionAssert.AreEqual(new[] { "Pictures", "Documents", "readme.md" }, Names(byType));
    }

    [TestMethod]
    [DataRow(true, true)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    public void TextIsReadInTheEncodingItsMarkNames_AndAZeroByteWithoutOneIsNoText(bool bigEndian, bool marked)
    {
        var encoding = new UTF32Encoding(bigEndian, byteOrderMark: true);
        var bytes = encoding.GetBytes("Hello");
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFile("a.txt", 0, content: marked ? [.. encoding.GetPreamble(), .. bytes] : bytes);
        var manager = RenderManager(provider, p => p.Add(c => c.ShowDetails, true));

        Row(manager, "a.txt").Click();

        if (marked)
        {
            manager.WaitForAssertion(() => StringAssert.Contains(manager.Find(".bit-flm-pvw .bit-cdb").TextContent, "Hello"), Wait);
            return;
        }

        Thread.Sleep(400);
        manager.Render();
        Assert.AreEqual(0, manager.FindAll(".bit-flm-pvw .bit-cdb").Count);
    }

    [TestMethod]
    public void APdfAtAnAddressIsReadByTheBrowser_AndHandedToThePdfPreviewTemplateAsBytes()
    {
        byte[] bytes = [1, 2, 3];
        var reference = new FakeStreamReference(bytes);
        var read = Context.JSInterop.Setup<IJSStreamReference?>("BitBlazorUI.FileManager.readUrl", _ => true);
        read.SetResult(reference);
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFile("a.pdf", 3, contentUrl: "/files/a.pdf");
        var previews = new List<BitFileManagerPdfPreview>();
        var manager = RenderManager(provider, p => p.Add(c => c.ShowDetails, true).Add(c => c.PdfPreviewTemplate, PdfTemplate(previews)));

        Row(manager, "a.pdf").Click();

        manager.WaitForAssertion(() => manager.Find(".bit-flm-pvw .bit-flm-ppd .pdf"), Wait);
        var preview = previews.Last();
        CollectionAssert.AreEqual(bytes, preview.Bytes, "A viewer handed the address would read it with the app's HttpClient: the server's, on Blazor Server.");
        Assert.AreEqual("a.pdf", preview.Item.Name);
        Assert.AreEqual("/files/a.pdf", read.Invocations.Single().Arguments[0]);
        Assert.IsTrue(reference.Disposed);
    }

    [TestMethod]
    public void WithoutAPdfPreviewTemplate_APdfIsNotRead_AndShowsTheIconOfItsKind()
    {
        // BitPdfViewer ships in Bit.BlazorUI.Extras.Pdf, which Extras does not reference: without a template to show it in,
        // reading the PDF would be bytes downloaded for nothing.
        var read = Context.JSInterop.Setup<IJSStreamReference?>("BitBlazorUI.FileManager.readUrl", _ => true);
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFile("a.pdf", 3, contentUrl: "/files/a.pdf");
        var manager = RenderManager(provider, p => p.Add(c => c.ShowDetails, true));

        Row(manager, "a.pdf").Click();

        Thread.Sleep(400);
        manager.Render();
        Assert.AreEqual(0, read.Invocations.Count);
        Assert.AreEqual(0, manager.FindAll(".bit-flm-ppd").Count);
        StringAssert.Contains(manager.Find(".bit-flm-pvw .bit-flm-pic").ClassName, "bit-icon--PDF");
    }

    [TestMethod]
    public void APdfPreviewTemplateGivenOnceThePdfIsCurrent_ShowsIt()
    {
        // A page that lazy-loads the package of its viewer has the template only once that is loaded.
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFile("a.pdf", 3, content: [1, 2, 3]);
        var previews = new List<BitFileManagerPdfPreview>();
        var manager = RenderManager(provider, p => p.Add(c => c.ShowDetails, true));

        Row(manager, "a.pdf").Click();
        manager.WaitForAssertion(() => StringAssert.Contains(manager.Find(".bit-flm-pvw .bit-flm-pic").ClassName, "bit-icon--PDF"), Wait);

        manager.Render(p => p.Add(c => c.PdfPreviewTemplate, PdfTemplate(previews)));
        manager.WaitForAssertion(() => manager.Find(".bit-flm-pvw .bit-flm-ppd .pdf"), Wait);

        // Taken away, the PDF shows its icon again; given back, it is read again.
        manager.Render(p => p.Add(c => c.PdfPreviewTemplate, (RenderFragment<BitFileManagerPdfPreview>?)null));
        Assert.AreEqual(0, manager.FindAll(".bit-flm-ppd").Count);
        manager.Render(p => p.Add(c => c.PdfPreviewTemplate, PdfTemplate(previews)));
        manager.WaitForAssertion(() => manager.Find(".bit-flm-pvw .bit-flm-ppd .pdf"), Wait);
    }

    [TestMethod]
    public void APdfPreviewTemplateIsHandedTheSamePreviewOnEveryRender_SoItsViewerKeepsTheDocument()
    {
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFile("a.pdf", 3, content: [1, 2, 3]);
        var previews = new List<BitFileManagerPdfPreview>();
        var manager = RenderManager(provider, p => p.Add(c => c.ShowDetails, true).Add(c => c.PdfPreviewTemplate, PdfTemplate(previews)));

        Row(manager, "a.pdf").Click();
        manager.WaitForAssertion(() => manager.Find(".bit-flm-pvw .bit-flm-ppd .pdf"), Wait);
        var count = previews.Count;

        manager.Render(p => p.Add(c => c.EmptyText, "None"));
        manager.Render(p => p.Add(c => c.EmptyText, "Nothing"));

        Assert.IsTrue(previews.Count > count, "The pane rendered again.");
        Assert.IsTrue(previews.All(preview => ReferenceEquals(preview, previews[0])));
    }

    private static RenderFragment<BitFileManagerPdfPreview> PdfTemplate(List<BitFileManagerPdfPreview> previews) => preview => builder =>
    {
        previews.Add(preview);
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, "class", "pdf");
        builder.AddContent(2, preview.Bytes.Length);
        builder.CloseElement();
    };

    [TestMethod]
    public void TwoArrowsPressedBeforeTheDirectionIsKnown_EachMoveTheHandle()
    {
        var rtl = Context.JSInterop.SetupIsRtl();
        var manager = RenderManager(Seed());

        var first = Handle(manager, "tree").KeyDownAsync(Key.Right);
        var second = Handle(manager, "tree").KeyDownAsync(Key.Right);
        rtl.SetResult(false);

        manager.WaitForAssertion(() => Assert.AreEqual("256", Handle(manager, "tree").GetAttribute("aria-valuenow")), Wait);
        Assert.IsTrue(Task.WaitAll([first, second], Wait));
    }

    [TestMethod]
    public void TheHandlesGoAsFarAsTheRoomLets_AndSayTheWidthDrawn()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.ShowDetails, true));
        void Is(string which, string now, string max)
        {
            Assert.AreEqual(now, Handle(manager, which).GetAttribute("aria-valuenow"));
            Assert.AreEqual(max, Handle(manager, which).GetAttribute("aria-valuemax"));
        }

        manager.InvokeAsync(() => manager.Instance._Measured(700));
        Is("tree", "224", "280");
        Is("details", "288", "315");

        Handle(manager, "tree").KeyDown(Key.End);
        Is("tree", "280", "280");
        Handle(manager, "tree").KeyDown(Key.Left);
        Is("tree", "264", "280");
        manager.InvokeAsync(() => manager.Instance._Resized("details", 600));
        Is("details", "315", "315");

        // Less room draws them narrower, and a key goes on from what is drawn; more room gives them back.
        manager.InvokeAsync(() => manager.Instance._Measured(600));
        Is("tree", "240", "240");
        Is("details", "270", "270");
        Handle(manager, "tree").KeyDown(Key.Left);
        Is("tree", "224", "240");

        manager.InvokeAsync(() => manager.Instance._Measured(2000));
        Is("tree", "224", "480");
        Is("details", "315", "640");
    }

    [TestMethod]
    public void AFolderThatHadNoFolders_AndSaysItHasSome_ExpandsAgain()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        Node(manager, "Pictures").Click();
        manager.WaitForAssertion(() => Assert.AreEqual("Pictures", manager.Instance.Folder!.Name), Wait);
        Node(manager, "Files").Click();
        manager.WaitForAssertion(() => Assert.AreEqual("Files", manager.Instance.Folder!.Name), Wait);
        Assert.IsNull(Node(manager, "Pictures").GetAttribute("aria-expanded"));

        provider.AddFolder("Pictures/Vacation");
        manager.InvokeAsync(() => manager.Instance.RefreshAsync());

        manager.WaitForAssertion(() => Assert.AreEqual("false", Node(manager, "Pictures").GetAttribute("aria-expanded")), Wait);
        Node(manager, "Pictures").KeyDown(Key.Right);
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Files", "Documents", "Pictures", "Vacation" }, TreeNames(manager)), Wait);
    }

    [TestMethod]
    public void AnotherFilter_FiltersTheTree_AndRevealsTheFolderShown()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.Filter, item => item.Name != "Documents")
                                                    .Add(c => c.FolderId, provider.Find("Documents/Reports")!.Id));
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Files", "Pictures" }, TreeNames(manager)), Wait);

        manager.Render(p => p.Add(c => c.Filter, null));
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Files", "Documents", "Reports", "Pictures" }, TreeNames(manager)), Wait);
        Assert.AreEqual("Reports", TreeTabStop(manager));

        manager.Render(p => p.Add(c => c.Filter, item => item.Name != "Pictures"));
        CollectionAssert.AreEqual(new[] { "Files", "Documents", "Reports" }, TreeNames(manager));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ATreeListingTheListOvertook_DrawsAndFailsNothing(bool fails)
    {
        var errors = new List<BitFileManagerErrorEventArgs>();
        var provider = new HeldFoldersProvider(fails);
        var manager = RenderManager(provider, p => p.Add(c => c.OnError, (BitFileManagerErrorEventArgs e) => errors.Add(e)));

        // The tree's own listing of the folder waits, while the list goes into it and lists what is there now.
        Node(manager, "Folder").KeyDown(Key.Right);
        Row(manager, "Folder").DoubleClick();
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Root", "Folder", "New" }, TreeNames(manager)), Wait);

        manager.InvokeAsync(() => provider.Hold.SetResult());

        manager.WaitForAssertion(() => Assert.IsNull(Node(manager, "Folder").GetAttribute("aria-busy")), Wait);
        CollectionAssert.AreEqual(new[] { "Root", "Folder", "New" }, TreeNames(manager));
        Assert.AreEqual("true", Node(manager, "Folder").GetAttribute("aria-expanded"));
        Assert.HasCount(0, errors);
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

    // The bytes the browser hands over.
    private sealed class FakeStreamReference(byte[] bytes) : IJSStreamReference
    {
        public bool Disposed { get; private set; }

        public long Length => bytes.Length;

        public ValueTask<System.IO.Stream> OpenReadStreamAsync(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<System.IO.Stream>(new System.IO.MemoryStream(bytes));

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    // Root/Folder, whose folder is New to the list, and Old (or a failure) to the tree, which hears of it once it is let to.
    private sealed class HeldFoldersProvider(bool fails) : BitFileManagerProvider
    {
        private static readonly BitFileManagerItem Root = new() { Id = "root", Name = "Root", IsFolder = true };
        private static readonly BitFileManagerItem Folder = new() { Id = "folder", ParentId = "root", Name = "Folder", IsFolder = true };

        public TaskCompletionSource Hold { get; } = new();

        public override ValueTask<BitFileManagerItem> GetRootAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(Root);

        public override ValueTask<BitFileManagerItem?> GetItemAsync(string id, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<BitFileManagerItem?>(id == Root.Id ? Root : id == Folder.Id ? Folder : null);

        public override async IAsyncEnumerable<BitFileManagerItem> ListAsync(string folderId, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield return folderId == Root.Id ? Folder : new() { Id = "new", ParentId = folderId, Name = "New", IsFolder = true, HasFolders = false };
        }

        public override async IAsyncEnumerable<BitFileManagerItem> ListFoldersAsync(string folderId, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Hold.Task;
            if (fails) throw new BitFileManagerException(BitFileManagerErrorKind.Unavailable);
            yield return new() { Id = "old", ParentId = folderId, Name = "Old", IsFolder = true, HasFolders = false };
        }
    }
}
