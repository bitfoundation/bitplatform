using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FileManager;

/// <summary>
/// BitFileManager (BL-56 stage 2) over the in-memory provider: the details list and its columns, sorting, navigation (open,
/// up, back and forward, the path, FolderId), selection by the pointer and the keyboard, the empty, loading and error
/// states, a folder that is gone, the bindings, the words announced, and the misuse of no provider.
/// </summary>
[TestClass]
public class BitFileManagerTests : BunitTestContext
{
    private static readonly DateTimeOffset When = new(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);

    // Files/{Documents/{Reports/, notes.txt, report10.pdf, report2.pdf}, Pictures/{cat.png}, readme.md}
    private static BitFileManagerMemoryProvider Seed(bool changes = true)
    {
        var provider = changes ? new BitFileManagerMemoryProvider() : new QuietProvider();
        provider.AddFolder("Documents/Reports");
        provider.AddFile("Documents/report10.pdf", 2048, When.AddDays(-1));
        provider.AddFile("Documents/report2.pdf", 1024, When.AddDays(-3));
        provider.AddFile("Documents/notes.txt", 12, When.AddDays(-2));
        provider.AddFile("Pictures/cat.png", 5 * 1024 * 1024, When);
        provider.AddFile("readme.md", 100, When);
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

    private static List<string> Names(IRenderedComponent<BitFileManager> manager) =>
        manager.FindAll(".bit-flm-row .bit-flm-nam").Select(e => e.TextContent).ToList();

    private static IElement Row(IRenderedComponent<BitFileManager> manager, string name) =>
        manager.FindAll(".bit-flm-row").Single(r => r.QuerySelector(".bit-flm-nam")!.TextContent == name);

    private static List<string> Crumbs(IRenderedComponent<BitFileManager> manager) =>
        manager.FindAll(".bit-flm-adr .bit-brc-itm, .bit-flm-adr [aria-current]")
               .Select(e => e.TextContent.Trim())
               .Where(t => t.Length > 0)
               .Distinct()
               .ToList();

    private static string? ActiveName(IRenderedComponent<BitFileManager> manager) =>
        manager.FindAll(".bit-flm-row").SingleOrDefault(r => r.GetAttribute("tabindex") == "0")?.QuerySelector(".bit-flm-nam")?.TextContent;

    [TestMethod]
    public void TheRootIsListed_FoldersFirst_InAGridOfRows()
    {
        var manager = RenderManager(Seed());

        CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "readme.md" }, Names(manager));

        var grid = manager.Find("[role=grid]");
        Assert.AreEqual("Files", grid.GetAttribute("aria-label"));
        Assert.AreEqual("4", grid.GetAttribute("aria-rowcount"));
        Assert.AreEqual("true", grid.GetAttribute("aria-multiselectable"));
        Assert.IsNull(grid.GetAttribute("aria-busy"));

        var header = manager.Find(".bit-flm-hdr");
        Assert.AreEqual("row", header.GetAttribute("role"));
        Assert.AreEqual("1", header.GetAttribute("aria-rowindex"));
        CollectionAssert.AreEqual(new[] { "Name", "Date modified", "Type", "Size" },
                                  header.QuerySelectorAll(".bit-flm-srl").Select(e => e.TextContent).ToList());

        var rows = manager.FindAll(".bit-flm-row");
        CollectionAssert.AreEqual(new[] { "2", "3", "4" }, rows.Select(r => r.GetAttribute("aria-rowindex")).ToList());
        Assert.IsTrue(rows.All(r => r.GetAttribute("role") == "row" && r.GetAttribute("aria-selected") == "false"));
        Assert.AreEqual(5, rows[0].QuerySelectorAll("[role=gridcell]").Length, "The checkbox, the name, the date, the type and the size.");

        Assert.AreEqual("region", manager.Find(".bit-flm").GetAttribute("role"));
        Assert.AreEqual("File manager", manager.Find(".bit-flm").GetAttribute("aria-label"));
        Assert.AreEqual("3 items", manager.Find(".bit-flm-sts").TextContent);
    }

    [TestMethod]
    public void ACellSaysTheTypeTheSizeAndTheDate_AndAFolderHasNoSize()
    {
        var manager = RenderManager(Seed());

        var readme = Row(manager, "readme.md");
        Assert.AreEqual("Text document", readme.QuerySelector(".bit-flm-cty")!.TextContent);
        Assert.AreEqual("100 bytes", readme.QuerySelector(".bit-flm-csz")!.TextContent);
        Assert.AreEqual(When.ToLocalTime().ToString("g", CultureInfo.CurrentCulture), readme.QuerySelector(".bit-flm-cmd")!.TextContent);
        StringAssert.Contains(readme.QuerySelector(".bit-flm-ico")!.ClassName, "bit-icon--TextDocument");

        var documents = Row(manager, "Documents");
        Assert.AreEqual("Folder", documents.QuerySelector(".bit-flm-cty")!.TextContent);
        Assert.AreEqual("", documents.QuerySelector(".bit-flm-csz")!.TextContent);
        StringAssert.Contains(documents.QuerySelector(".bit-flm-ico")!.ClassName, "bit-icon-ex--FabricFolder");
        Assert.AreEqual("true", documents.QuerySelector(".bit-flm-ico")!.GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void TheNamesAreSortedInNaturalOrder_AndAColumnHeaderSortsByItsColumn()
    {
        var sorts = new List<BitFileManagerSort?>();
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Documents")!.Id)
                                                    .Add(c => c.SortChanged, (BitFileManagerSort? s) => sorts.Add(s)));

        CollectionAssert.AreEqual(new[] { "Reports", "notes.txt", "report2.pdf", "report10.pdf" }, Names(manager));
        Assert.AreEqual("ascending", manager.FindAll(".bit-flm-hdr [role=columnheader]")[1].GetAttribute("aria-sort"));

        manager.Find(".bit-flm-hdr .bit-flm-csz .bit-flm-srt").Click();
        CollectionAssert.AreEqual(new[] { "Reports", "notes.txt", "report2.pdf", "report10.pdf" }, Names(manager));
        Assert.AreEqual("ascending", manager.Find(".bit-flm-hdr .bit-flm-csz").GetAttribute("aria-sort"));
        Assert.IsNull(manager.Find(".bit-flm-hdr .bit-flm-cnm").GetAttribute("aria-sort"));

        // The same column again turns around; the folder still comes first.
        manager.Find(".bit-flm-hdr .bit-flm-csz .bit-flm-srt").Click();
        CollectionAssert.AreEqual(new[] { "Reports", "report10.pdf", "report2.pdf", "notes.txt" }, Names(manager));
        Assert.AreEqual("descending", manager.Find(".bit-flm-hdr .bit-flm-csz").GetAttribute("aria-sort"));

        manager.Find(".bit-flm-hdr .bit-flm-cmd .bit-flm-srt").Click();
        CollectionAssert.AreEqual(new[] { "Reports", "report2.pdf", "notes.txt", "report10.pdf" }, Names(manager));

        CollectionAssert.AreEqual(new BitFileManagerSort?[]
        {
            new(BitFileManagerSortColumn.Size),
            new(BitFileManagerSortColumn.Size, Descending: true),
            new(BitFileManagerSortColumn.Modified),
        }, sorts);
    }

    [TestMethod]
    public void TheSortParameterSortsTheList()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.Sort, new BitFileManagerSort(BitFileManagerSortColumn.Name, Descending: true)));

        CollectionAssert.AreEqual(new[] { "Pictures", "Documents", "readme.md" }, Names(manager));
        Assert.AreEqual("descending", manager.Find(".bit-flm-hdr .bit-flm-cnm").GetAttribute("aria-sort"));
    }

    [TestMethod]
    public void ADoubleClickOpensAFolder_WhichTheBindingAndThePathFollow_AndTheLiveRegionSays()
    {
        var folders = new List<string?>();
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.FolderIdChanged, (string? id) => folders.Add(id)));

        Row(manager, "Documents").DoubleClick();

        CollectionAssert.AreEqual(new[] { "Reports", "notes.txt", "report2.pdf", "report10.pdf" }, Names(manager));
        CollectionAssert.AreEqual(new[] { provider.Find("Documents")!.Id }, folders);
        Assert.AreEqual("Documents, 4 items", manager.Instance.Announcement);
        Assert.AreEqual("Documents", manager.Find("[role=grid]").GetAttribute("aria-label"));
        Assert.AreEqual("4 items", manager.Find(".bit-flm-sts").TextContent);
        Assert.AreEqual("Reports", ActiveName(manager), "Opening a folder makes its first item current.");

        var crumbs = manager.FindComponent<BitBreadcrumb<BitBreadcrumbItem>>().Instance.Items;
        CollectionAssert.AreEqual(new[] { "Files", "Documents" }, crumbs.Select(c => c.Text).ToList());
        Assert.IsTrue(crumbs[^1].IsSelected);
    }

    [TestMethod]
    public void UpGoesToTheParent_WithTheFolderLeftCurrent_AndTheRootIsNullToTheBinding()
    {
        var folders = new List<string?>();
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Documents/Reports")!.Id)
                                                    .Add(c => c.FolderIdChanged, (string? id) => folders.Add(id)));

        Assert.AreEqual("Reports", manager.Instance.Folder!.Name);

        manager.Find(".bit-flm-upb").Click();
        Assert.AreEqual("Documents", manager.Instance.Folder!.Name);
        Assert.AreEqual("Reports", ActiveName(manager));

        // Backspace on a row goes up too.
        Row(manager, "notes.txt").KeyDown(Key.Backspace);
        Assert.AreEqual("Files", manager.Instance.Folder!.Name);
        Assert.AreEqual("Documents", ActiveName(manager));

        CollectionAssert.AreEqual(new[] { provider.Find("Documents")!.Id, null }, folders);
        Assert.AreEqual("true", manager.Find(".bit-flm-upb").GetAttribute("aria-disabled"), "The root has nowhere up to go.");
    }

    [TestMethod]
    public async Task BackAndForwardMoveAlongTheFoldersGoneTo_AndANewFolderDropsTheOnesAfter()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        Assert.AreEqual("true", manager.Find(".bit-flm-bck").GetAttribute("aria-disabled"));
        Assert.AreEqual("true", manager.Find(".bit-flm-fwd").GetAttribute("aria-disabled"));

        Row(manager, "Documents").DoubleClick();
        Row(manager, "Reports").DoubleClick();
        Assert.AreEqual("Reports", manager.Instance.Folder!.Name);

        manager.Find(".bit-flm-bck").Click();
        Assert.AreEqual("Documents", manager.Instance.Folder!.Name);
        Assert.AreEqual("Reports", ActiveName(manager), "Back to the parent puts the focus on the folder left.");

        Assert.IsTrue(await manager.InvokeAsync(() => manager.Instance.GoBackAsync()));
        Assert.AreEqual("Files", manager.Instance.Folder!.Name);
        Assert.IsFalse(await manager.InvokeAsync(() => manager.Instance.GoBackAsync()));

        manager.Find(".bit-flm-fwd").Click();
        Assert.AreEqual("Documents", manager.Instance.Folder!.Name);
        Assert.IsNull(manager.Find(".bit-flm-fwd").GetAttribute("aria-disabled"));

        // A new folder from here drops Reports from what Forward goes to.
        Assert.IsTrue(await manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Pictures")!.Id)));
        Assert.IsFalse(await manager.InvokeAsync(() => manager.Instance.GoForwardAsync()));
        Assert.IsTrue(await manager.InvokeAsync(() => manager.Instance.GoBackAsync()));
        Assert.AreEqual("Documents", manager.Instance.Folder!.Name);
    }

    [TestMethod]
    public async Task AltLeftRightAndUpGoBackForwardAndUp_FromTheScript()
    {
        var provider = Seed();
        var manager = RenderManager(provider);
        Row(manager, "Documents").DoubleClick();

        await manager.InvokeAsync(() => manager.Instance._Shortcut("ArrowLeft", inList: true));
        Assert.AreEqual("Files", manager.Instance.Folder!.Name);

        await manager.InvokeAsync(() => manager.Instance._Shortcut("ArrowRight", inList: true));
        Assert.AreEqual("Documents", manager.Instance.Folder!.Name);

        await manager.InvokeAsync(() => manager.Instance._Shortcut("ArrowUp", inList: false));
        Assert.AreEqual("Files", manager.Instance.Folder!.Name);
    }

    [TestMethod]
    public void TheParentSendsTheFileManagerToAFolder_AndAFileIdShowsItsFolderWithTheFileCurrent()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        manager.Render(p => p.Add(c => c.Provider, provider).Add(c => c.FolderId, provider.Find("Pictures")!.Id));
        CollectionAssert.AreEqual(new[] { "cat.png" }, Names(manager));

        manager.Render(p => p.Add(c => c.Provider, provider).Add(c => c.FolderId, provider.Find("Documents/report2.pdf")!.Id));
        Assert.AreEqual("Documents", manager.Instance.Folder!.Name);
        Assert.AreEqual("report2.pdf", ActiveName(manager));

        manager.Render(p => p.Add(c => c.Provider, provider).Add(c => c.FolderId, (string?)null));
        Assert.AreEqual("Files", manager.Instance.Folder!.Name);
    }

    [TestMethod]
    public void APathCrumbGoesToThatFolder()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Documents/Reports")!.Id));

        var crumbs = manager.FindComponent<BitBreadcrumb<BitBreadcrumbItem>>();
        CollectionAssert.AreEqual(new[] { "Files", "Documents", "Reports" }, crumbs.Instance.Items.Select(c => c.Text).ToList());

        crumbs.InvokeAsync(() => crumbs.Instance.OnItemClick.InvokeAsync(crumbs.Instance.Items[0]));

        Assert.AreEqual("Files", manager.Instance.Folder!.Name);
        Assert.AreEqual("Documents", ActiveName(manager), "The crumb's folder has the folder the user came from current.");
    }

    [TestMethod]
    public void AClickSelectsOne_CtrlClickToggles_ShiftClickSelectsARange_AndTheBindingHearsEachInRowOrder()
    {
        var selections = new List<string>();
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Documents")!.Id)
                                                    .Add(c => c.SelectedIdsChanged, (IReadOnlyCollection<string>? ids) => selections.Add(string.Join(",", ids!.Select(id => Name(provider, id))))));

        Row(manager, "notes.txt").Click();
        Row(manager, "report10.pdf").Click(new MouseEventArgs { CtrlKey = true });
        Row(manager, "notes.txt").Click(new MouseEventArgs { CtrlKey = true });

        // The anchor is the item clicked last: a Shift+click selects from there.
        Row(manager, "Reports").Click(new MouseEventArgs { ShiftKey = true });
        Row(manager, "Reports").Click();
        Row(manager, "report10.pdf").Click(new MouseEventArgs { ShiftKey = true });

        string[] expected = ["notes.txt", "notes.txt,report10.pdf", "report10.pdf", "Reports,notes.txt", "Reports", "Reports,notes.txt,report2.pdf,report10.pdf"];
        CollectionAssert.AreEqual(expected, selections, string.Join(" | ", selections));

        Assert.AreEqual("true", Row(manager, "report2.pdf").GetAttribute("aria-selected"));
        StringAssert.Contains(Row(manager, "report2.pdf").ClassName, "bit-flm-sel");
        Assert.AreEqual("4 items, 4 selected (3 KB)", manager.Find(".bit-flm-sts").TextContent);
        Assert.AreEqual("true", manager.Find(".bit-flm-hdr .bit-flm-chk").GetAttribute("aria-checked"));
    }

    [TestMethod]
    public void TheCheckboxOfARowTogglesIt_AndTheHeadersSelectsEverythingOrNothing()
    {
        var manager = RenderManager(Seed());

        Row(manager, "Pictures").QuerySelector(".bit-flm-chk")!.Click();
        Row(manager, "readme.md").QuerySelector(".bit-flm-chk")!.Click();
        Assert.AreEqual(2, manager.Instance.Selection.Count);
        Assert.AreEqual("mixed", manager.Find(".bit-flm-hdr .bit-flm-chk").GetAttribute("aria-checked"));
        Assert.IsTrue(manager.Find(".bit-flm-bdy").ClassList.Contains("bit-flm-sma"));

        manager.Find(".bit-flm-hdr .bit-flm-chk").Click();
        Assert.AreEqual(3, manager.Instance.Selection.Count);
        Assert.AreEqual("3 selected", manager.Instance.Announcement);

        manager.Find(".bit-flm-hdr .bit-flm-chk").Click();
        Assert.AreEqual(0, manager.Instance.Selection.Count);
        Assert.AreEqual("false", manager.Find(".bit-flm-hdr .bit-flm-chk").GetAttribute("aria-checked"));
    }

    [TestMethod]
    public void TheArrowsMoveTheFocusAndTheSelection_ShiftExtends_CtrlMovesTheFocusAlone_AndSpaceSelects()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Documents")!.Id));

        Row(manager, "Reports").KeyDown(Key.Down);
        CollectionAssert.AreEqual(new[] { Id(provider, "Documents/notes.txt") }, manager.Instance.Selection.ToList());
        Assert.AreEqual("notes.txt", ActiveName(manager));

        Row(manager, "notes.txt").KeyDown(Key.Down + Key.Shift);
        Row(manager, "report2.pdf").KeyDown(Key.Down + Key.Shift);
        Assert.AreEqual(3, manager.Instance.Selection.Count);
        Assert.AreEqual("3 selected", manager.Instance.Announcement);

        // Back up with Shift: the range shrinks toward its anchor.
        Row(manager, "report10.pdf").KeyDown(Key.Up + Key.Shift);
        CollectionAssert.AreEqual(new[] { Id(provider, "Documents/notes.txt"), Id(provider, "Documents/report2.pdf") }, manager.Instance.Selection.ToList());

        Row(manager, "report2.pdf").KeyDown(Key.Home + Key.Control);
        Assert.AreEqual("Reports", ActiveName(manager));
        Assert.AreEqual(2, manager.Instance.Selection.Count, "Ctrl moves the focus alone.");

        Row(manager, "Reports").KeyDown(Key.Space + Key.Control);
        Assert.AreEqual(3, manager.Instance.Selection.Count);

        Row(manager, "Reports").KeyDown(Key.Space);
        CollectionAssert.AreEqual(new[] { Id(provider, "Documents/Reports") }, manager.Instance.Selection.ToList());

        Row(manager, "Reports").KeyDown(Key.End);
        Assert.AreEqual("report10.pdf", ActiveName(manager));
        CollectionAssert.AreEqual(new[] { Id(provider, "Documents/report10.pdf") }, manager.Instance.Selection.ToList());
    }

    [TestMethod]
    public void AKeyPressedBeforeTheFocusArrived_GoesOnFromWhereTheLastKeySentIt()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Documents")!.Id));

        // Both presses are heard by Reports: the second before the focus the first sent reached notes.txt.
        Row(manager, "Reports").KeyDown(Key.Down + Key.Shift);
        Row(manager, "Reports").KeyDown(Key.Down + Key.Shift);
        Assert.AreEqual(3, manager.Instance.Selection.Count);
        Assert.AreEqual("report2.pdf", ActiveName(manager));

        // A key from where the focus went says it arrived; a click elsewhere is the user's own.
        Row(manager, "report2.pdf").KeyDown(Key.Up);
        Assert.AreEqual("notes.txt", ActiveName(manager));
        Row(manager, "report10.pdf").Click();
        Row(manager, "report10.pdf").KeyDown(Key.Up);
        Assert.AreEqual("report2.pdf", ActiveName(manager));
    }

    [TestMethod]
    public void AColumnTurnsAround_ButTheNamesBreakingItsTiesStayFromAToZ()
    {
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFolder("Beta");
        provider.AddFolder("Alpha");
        provider.AddFile("small.txt", 1);
        provider.AddFile("large.txt", 9);

        var manager = RenderManager(provider, p => p.Add(c => c.Sort, new BitFileManagerSort(BitFileManagerSortColumn.Size, Descending: true)));

        CollectionAssert.AreEqual(new[] { "Alpha", "Beta", "large.txt", "small.txt" }, Names(manager));
    }

    [TestMethod]
    public void CtrlASelectsEverything_AndEscapeClearsTheSelection_ClaimingTheKeyOnlyWhileThereIsOne()
    {
        var manager = RenderManager(Seed());

        Assert.IsNull(Row(manager, "Pictures").GetAttribute("data-bit-esc"));

        Row(manager, "Pictures").KeyDown(Key.Get('a') + Key.Control);
        Assert.AreEqual(3, manager.Instance.Selection.Count);
        Assert.AreEqual("3 selected", manager.Instance.Announcement);
        Assert.IsTrue(manager.FindAll(".bit-flm-row").All(r => r.GetAttribute("data-bit-esc") == "claim"));

        Row(manager, "Pictures").KeyDown(Key.Escape);
        Assert.AreEqual(0, manager.Instance.Selection.Count);
        Assert.IsTrue(manager.FindAll(".bit-flm-row").All(r => r.GetAttribute("data-bit-esc") is null));
    }

    [TestMethod]
    public void TypingJumpsToTheNextNameThatStartsWithIt()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Documents")!.Id));

        Row(manager, "Reports").KeyDown(Key.Get('n'));
        Assert.AreEqual("notes.txt", ActiveName(manager));

        // The letters typed within a second of each other are one name.
        Row(manager, "notes.txt").KeyDown(Key.Get('o'));
        Assert.AreEqual("notes.txt", ActiveName(manager));

        // The same letter again and again goes on from one name with it to the next.
        var again = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Documents")!.Id));
        Row(again, "Reports").KeyDown(Key.Get('r'));
        Assert.AreEqual("report2.pdf", ActiveName(again));
        Row(again, "report2.pdf").KeyDown(Key.Get('r'));
        Assert.AreEqual("report10.pdf", ActiveName(again));
        Row(again, "report10.pdf").KeyDown(Key.Get('r'));
        Assert.AreEqual("Reports", ActiveName(again));
        CollectionAssert.AreEqual(new[] { Id(provider, "Documents/Reports") }, again.Instance.Selection.ToList());

        // A name that is not there moves nothing.
        Row(again, "Reports").KeyDown(Key.Get('x'));
        Assert.AreEqual("Reports", ActiveName(again));
    }

    [TestMethod]
    public void EnterOpensAFolder_AndAFileRaisesOnOpen_AsADoubleClickDoes()
    {
        var opened = new List<string>();
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.OnOpen, (BitFileManagerItem item) => opened.Add(item.Name)));

        Row(manager, "readme.md").KeyDown(Key.Enter);
        Row(manager, "readme.md").DoubleClick();
        CollectionAssert.AreEqual(new[] { "readme.md", "readme.md" }, opened);

        Row(manager, "Pictures").KeyDown(Key.Enter);
        Assert.AreEqual("Pictures", manager.Instance.Folder!.Name);
    }

    [TestMethod]
    public void OnATouchScreenATapOpens_AndWhileSomethingIsSelectedItTogglesInstead()
    {
        var opened = new List<string>();
        var manager = RenderManager(Seed(), p => p.Add(c => c.OnOpen, (BitFileManagerItem item) => opened.Add(item.Name)));

        Tap(Row(manager, "readme.md"));
        CollectionAssert.AreEqual(new[] { "readme.md" }, opened);
        Assert.AreEqual(0, manager.Instance.Selection.Count);

        Row(manager, "readme.md").QuerySelector(".bit-flm-chk")!.Click();
        Tap(Row(manager, "Pictures"));
        Assert.AreEqual(2, manager.Instance.Selection.Count);
        Assert.AreEqual("Files", manager.Instance.Folder!.Name, "A tap while selecting selects; it does not open.");

        void Tap(IElement row)
        {
            row.PointerDown(new PointerEventArgs { PointerType = "touch" });
            manager.FindAll(".bit-flm-row").Single(r => r.QuerySelector(".bit-flm-nam")!.TextContent == row.QuerySelector(".bit-flm-nam")!.TextContent).Click();
        }
    }

    [TestMethod]
    public void GoingToAnotherFolderClearsTheSelection_AndARefreshKeepsWhatIsStillThere()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Documents")!.Id));

        Row(manager, "notes.txt").Click();
        Row(manager, "report2.pdf").Click(new MouseEventArgs { CtrlKey = true });

        manager.InvokeAsync(() => provider.DeleteAsync(Id(provider, "Documents/notes.txt")).AsTask()).Wait();
        Assert.IsTrue(manager.InvokeAsync(() => manager.Instance.RefreshAsync()).Result);

        CollectionAssert.AreEqual(new[] { "Reports", "report2.pdf", "report10.pdf" }, Names(manager));
        CollectionAssert.AreEqual(new[] { Id(provider, "Documents/report2.pdf") }, manager.Instance.Selection.ToList());
        Assert.AreEqual("report2.pdf", ActiveName(manager), "A refresh keeps the current item.");

        Row(manager, "Reports").DoubleClick();
        Assert.AreEqual(0, manager.Instance.Selection.Count);
    }

    [TestMethod]
    public void TheAppsSelectionIsTakenAndWhatIsNotThereDropsOut()
    {
        var provider = Seed();
        IReadOnlyCollection<string>? bound = null;
        var manager = RenderManager(provider, p => p.Add(c => c.SelectedIds, new[] { Id(provider, "readme.md"), "missing" })
                                                    .Add(c => c.SelectedIdsChanged, (IReadOnlyCollection<string>? ids) => bound = ids));

        CollectionAssert.AreEqual(new[] { Id(provider, "readme.md") }, manager.Instance.Selection.ToList());
        CollectionAssert.AreEqual(new[] { Id(provider, "readme.md") }, bound!.ToList());
        Assert.AreEqual("true", Row(manager, "readme.md").GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void SingleKeepsOneItem_AndNoneSelectsNothing_DrawingNoCheckboxes()
    {
        var single = RenderManager(Seed(), p => p.Add(c => c.SelectionMode, BitSelectionMode.Single));

        Row(single, "Pictures").Click();
        Row(single, "readme.md").Click(new MouseEventArgs { CtrlKey = true });
        Row(single, "Documents").Click(new MouseEventArgs { ShiftKey = true });
        Assert.AreEqual(1, single.Instance.Selection.Count);
        Assert.IsNull(single.Find("[role=grid]").GetAttribute("aria-multiselectable"));
        Assert.AreEqual(0, single.FindAll(".bit-flm-chk").Count);
        Assert.IsTrue(single.Find(".bit-flm").ClassList.Contains("bit-flm-nck"));

        var none = RenderManager(Seed(), p => p.Add(c => c.SelectionMode, BitSelectionMode.None));
        Row(none, "Pictures").Click();
        Row(none, "Pictures").KeyDown(Key.Down);
        Assert.AreEqual(0, none.Instance.Selection.Count);
        Assert.IsTrue(none.FindAll(".bit-flm-row").All(r => r.GetAttribute("aria-selected") is null));
        Assert.AreEqual("readme.md", ActiveName(none), "The keys still move the focus.");
    }

    [TestMethod]
    public void AnEmptyFolderSaysSo_InItsOwnWrapper_WithTheTextOrTheTemplate()
    {
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFolder("Empty");

        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Empty")!.Id));
        Assert.AreEqual(BitStrings.Current.NoItemsFound, manager.Find(".bit-flm-emp").TextContent.Trim());
        Assert.AreEqual(0, manager.FindAll("[role=grid]").Count);
        Assert.AreEqual("0 items", manager.Find(".bit-flm-sts").TextContent);

        manager.Render(p => p.Add(c => c.Provider, provider).Add(c => c.FolderId, provider.Find("Empty")!.Id).Add(c => c.EmptyText, "Nothing here"));
        Assert.AreEqual("Nothing here", manager.Find(".bit-flm-emp").TextContent.Trim());

        manager.Render(p => p.Add(c => c.Provider, provider).Add(c => c.FolderId, provider.Find("Empty")!.Id)
                             .Add(c => c.EmptyTemplate, (RenderFragment)(b => b.AddMarkupContent(0, "<b class=\"own\">Drop files here</b>"))));
        Assert.AreEqual("Drop files here", manager.Find(".bit-flm-emp .own").TextContent);
    }

    [TestMethod]
    public void TheFilterKeepsSomeItems_AndAFolderItLeavesNothingOfIsEmpty()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.Filter, (Func<BitFileManagerItem, bool>)(i => i.IsFolder)));
        CollectionAssert.AreEqual(new[] { "Documents", "Pictures" }, Names(manager));

        manager.Render(p => p.Add(c => c.Provider, manager.Instance.Provider).Add(c => c.Filter, (Func<BitFileManagerItem, bool>)(i => i.Name.EndsWith(".zip"))));
        Assert.AreEqual(1, manager.FindAll(".bit-flm-emp").Count);
    }

    [TestMethod]
    public void AFailedListingShowsTheKindsWords_TheAppHearsTheError_AndRetryListsAgain()
    {
        var errors = new List<BitFileManagerErrorEventArgs>();
        var provider = Seed();
        provider.FailWith = (operation, id) => operation == BitFileManagerOperationKind.List ? new BitFileManagerException(BitFileManagerErrorKind.Denied) : null;

        var manager = RenderManager(provider, p => p.Add(c => c.OnError, (BitFileManagerErrorEventArgs e) => errors.Add(e)));

        Assert.AreEqual("You don't have permission to do that.", manager.Find(".bit-flm-erm").TextContent);
        Assert.AreEqual(0, manager.FindAll("[role=grid]").Count);
        Assert.HasCount(1, errors);
        Assert.AreEqual(BitFileManagerOperationKind.List, errors[0].Operation);
        Assert.AreEqual(provider.RootId, errors[0].Id);
        Assert.AreEqual(BitFileManagerErrorKind.Denied, ((BitFileManagerException)errors[0].Exception).Kind);

        provider.FailWith = null;
        manager.Find(".bit-flm-rty").Click();

        CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "readme.md" }, Names(manager));
        Assert.AreEqual(0, manager.FindAll(".bit-flm-err").Count);
    }

    [TestMethod]
    public void TheProvidersOwnWordsAreShown_ButAnotherExceptionsMessageNeverIs()
    {
        var errors = new List<BitFileManagerErrorEventArgs>();
        var provider = new ThrowingProvider(new InvalidOperationException("Server=db01;Password=secret"));

        var manager = RenderManager(provider, p => p.Add(c => c.OnError, (BitFileManagerErrorEventArgs e) => errors.Add(e)));

        Assert.AreEqual("Something went wrong.", manager.Find(".bit-flm-erm").TextContent);
        Assert.IsFalse(manager.Markup.Contains("secret", StringComparison.Ordinal));
        Assert.IsInstanceOfType<InvalidOperationException>(errors.Single().Exception);
        Assert.AreEqual("Something went wrong.", errors.Single().Message);

        var own = RenderManager(new ThrowingProvider(new BitFileManagerException(BitFileManagerErrorKind.Unavailable, "The archive is offline until 6 PM.")));
        Assert.AreEqual("The archive is offline until 6 PM.", own.Find(".bit-flm-erm").TextContent);
    }

    [TestMethod]
    public void AFolderThatIsGoneSendsTheFileManagerToItsNearestAncestor_AndSaysSo()
    {
        // A provider that does not say what changed: the file manager finds the folder gone when it lists it again.
        var provider = Seed(changes: false);
        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Documents/Reports")!.Id));

        manager.InvokeAsync(() => provider.DeleteAsync(Id(provider, "Documents")).AsTask()).Wait();
        Assert.IsFalse(manager.InvokeAsync(() => manager.Instance.RefreshAsync()).Result);

        Assert.AreEqual("Files", manager.Instance.Folder!.Name);
        Assert.AreEqual("Reports is no longer there. Showing Files.", manager.Instance.Announcement);
        CollectionAssert.AreEqual(new[] { "Pictures", "readme.md" }, Names(manager));
    }

    [TestMethod]
    public void AFolderTheProviderSaysIsGoneSendsTheFileManagerToTheFolderItWasIn_AndSaysSo()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Documents/Reports")!.Id));

        manager.InvokeAsync(() => provider.DeleteAsync(Id(provider, "Documents")).AsTask()).Wait();

        manager.WaitForAssertion(() => Assert.AreEqual("Files", manager.Instance.Folder!.Name), TimeSpan.FromSeconds(5));
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Pictures", "readme.md" }, Names(manager)), TimeSpan.FromSeconds(5));
        Assert.AreEqual("Reports is no longer there. Showing Files.", manager.Instance.Announcement);
    }

    [TestMethod]
    public async Task AnIdThatIsNotThereLeavesTheFileManagerWhereItIs()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Pictures")!.Id));

        Assert.IsFalse(await manager.InvokeAsync(() => manager.Instance.NavigateAsync("no-such-id")));

        Assert.AreEqual("Pictures", manager.Instance.Folder!.Name);
        Assert.AreEqual("no-such-id is no longer there. Showing Pictures.", manager.Instance.Announcement);
        CollectionAssert.AreEqual(new[] { "cat.png" }, Names(manager));
    }

    [TestMethod]
    public async Task ASlowListingIsDrawnWhenItArrives_AndANewerNavigationDropsAnOlderOne()
    {
        var provider = Seed();
        provider.Latency = TimeSpan.FromMilliseconds(30);

        var manager = RenderManager(provider);

        Assert.IsTrue(manager.Find(".bit-flm-prg").ClassList.Contains("bit-flm-prb"));
        Assert.AreEqual("Loading...", manager.Find(".bit-flm-ldg").TextContent);

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "readme.md" }, Names(manager)), TimeSpan.FromSeconds(5));
        Assert.IsFalse(manager.Find(".bit-flm-prg").ClassList.Contains("bit-flm-prb"));

        var documents = manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Documents")!.Id));
        var pictures = manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Pictures")!.Id));

        Assert.IsFalse(await documents);
        Assert.IsTrue(await pictures);
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "cat.png" }, Names(manager)), TimeSpan.FromSeconds(5));
        Assert.AreEqual("Pictures", manager.Instance.Folder!.Name);
    }

    [TestMethod]
    public async Task TheRowsOfTheFolderLeftStayDimmedUntilTheNewOnesArrive()
    {
        var provider = Seed();
        var manager = RenderManager(provider);
        provider.Latency = TimeSpan.FromMilliseconds(100);

        var going = manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Pictures")!.Id));

        manager.WaitForAssertion(() => Assert.IsTrue(manager.Find("[role=grid]").ClassList.Contains("bit-flm-stl")), TimeSpan.FromSeconds(5));
        CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "readme.md" }, Names(manager));
        Assert.AreEqual("Loading...", manager.Find(".bit-flm-sts").TextContent);
        Assert.AreEqual("true", manager.Find("[role=grid]").GetAttribute("aria-busy"));

        Assert.IsTrue(await going);
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "cat.png" }, Names(manager)), TimeSpan.FromSeconds(5));
        Assert.IsFalse(manager.Find("[role=grid]").ClassList.Contains("bit-flm-stl"));
        Assert.AreEqual("1 item", manager.Find(".bit-flm-sts").TextContent);
    }

    [TestMethod]
    public void WithoutAProviderTheFileManagerIsEmpty_AndSaysWhyOnce()
    {
        var log = TestMisuseLog.AddTo(Services);

        var manager = RenderManager(null);
        manager.Render(p => p.Add(c => c.Provider, null));

        Assert.AreEqual(BitStrings.Current.NoItemsFound, manager.Find(".bit-flm-emp").TextContent.Trim());
        Assert.HasCount(1, log.Warnings.Where(w => w.StartsWith("BitFileManager:", StringComparison.Ordinal)));
        Assert.AreEqual("true", manager.Find(".bit-flm-rfb").GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void AStaticRenderCallsNothing_AndDrawsTheFrameLoading()
    {
        Context.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var provider = new CountingProvider(Seed());

        var manager = RenderManager(provider);

        Assert.AreEqual(0, provider.Calls);
        Assert.AreEqual("Loading...", manager.Find(".bit-flm-ldg").TextContent);
        Assert.IsTrue(manager.Find(".bit-flm-prg").ClassList.Contains("bit-flm-prb"));
    }

    [TestMethod]
    public void ADisabledFileManagerSelectsAndOpensNothing()
    {
        var opened = 0;
        var manager = RenderManager(Seed(), p => p.Add(c => c.Disabled, true).Add(c => c.OnOpen, (BitFileManagerItem _) => opened++));

        Assert.IsTrue(manager.Find(".bit-flm").ClassList.Contains("bit-dis"));
        Assert.AreEqual("true", manager.Find("[role=grid]").GetAttribute("aria-disabled"));

        var row = Row(manager, "readme.md");
        Assert.IsFalse(row.HasAttribute("onclick") || row.HasAttribute("blazor:onclick"));
        Assert.AreEqual(0, manager.Instance.Selection.Count);
        Assert.AreEqual(0, opened);
    }

    [TestMethod]
    public void TheWordsAndTheSizeFormatterAreTheApps()
    {
        var strings = new BitFileManagerStrings { Name = "Nom", ItemCount = "{0} éléments", KindFolder = "Dossier" };
        var manager = RenderManager(Seed(), p => p.Add(c => c.Strings, strings)
                                                 .Add(c => c.FileSizeFormatter, (Func<long, string>)(size => $"{size}B")));

        Assert.AreEqual("Nom", manager.Find(".bit-flm-hdr .bit-flm-cnm .bit-flm-srl").TextContent);
        Assert.AreEqual("3 éléments", manager.Find(".bit-flm-sts").TextContent);
        Assert.AreEqual("Dossier", Row(manager, "Pictures").QuerySelector(".bit-flm-cty")!.TextContent);
        Assert.AreEqual("100B", Row(manager, "readme.md").QuerySelector(".bit-flm-csz")!.TextContent);
    }

    [TestMethod]
    [DataRow(0L, "0 bytes")]
    [DataRow(1L, "1 byte")]
    [DataRow(1023L, "1023 bytes")]
    [DataRow(1024L, "1 KB")]
    [DataRow(2560L, "2.5 KB")]
    [DataRow(5L * 1024 * 1024, "5 MB")]
    [DataRow(150L * 1024 * 1024, "150 MB")]
    [DataRow(3L * 1024 * 1024 * 1024 * 1024, "3 TB")]
    public void ASizeIsWrittenInTheLargestUnitUnderIt(long size, string expected)
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        try
        {
            var provider = new BitFileManagerMemoryProvider();
            provider.AddFile("file.bin", size);

            var manager = RenderManager(provider);
            Assert.AreEqual(expected, Row(manager, "file.bin").QuerySelector(".bit-flm-csz")!.TextContent);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    [DataRow("photo.JPG", null, "Image", "Photo2")]
    [DataRow("clip", "video/mp4", "Video", "Video")]
    [DataRow("song.flac", null, "Audio", "MusicInCollection")]
    [DataRow("paper.pdf", null, "PDF document", "PDF")]
    [DataRow("Program.cs", null, "Source code", "FileCode")]
    [DataRow("notes", "text/plain", "Text document", "TextDocument")]
    [DataRow("backup.7z", null, "Archive", "ZipFolder")]
    [DataRow("letter.docx", "application/zip", "Document", "WordDocument")]
    [DataRow("budget.csv", "text/csv", "Spreadsheet", "ExcelDocument")]
    [DataRow("deck.pptx", null, "Presentation", "PowerPointDocument")]
    [DataRow("design.psd", null, "PSD file", "Page")]
    [DataRow(".gitignore", null, "File", "Page")]
    [DataRow("Makefile", null, "File", "Page")]
    public void TheKindOfAFileIsReadOffItsExtensionAndItsContentType(string name, string? contentType, string type, string icon)
    {
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFile(name, 1, contentType: contentType);

        var manager = RenderManager(provider);
        var row = Row(manager, name);

        Assert.AreEqual(type, row.QuerySelector(".bit-flm-cty")!.TextContent);
        // The icon of an icon set, and the Extras' own glyph, which draws it without Bit.BlazorUI.Icons.
        var classes = row.QuerySelector(".bit-flm-ico")!.ClassList;
        Assert.IsTrue(classes.Contains($"bit-icon--{icon}") && classes.Contains("bit-icon-ex") && classes.Contains($"bit-icon-ex--{icon}"), classes.ToString());
        StringAssert.Contains(SourceFiles.Read("Bit.BlazorUI.Extras.FileManager", "Styles", "fabric.mdl2.bit.blazoui.extras.filemanager.scss"), $".bit-icon-ex--{icon}::before");
    }

    [TestMethod]
    [DataRow(BitFileManagerSortColumn.Name)]
    [DataRow(BitFileManagerSortColumn.Modified)]
    public void AnotherCultureSortsTheNamesItsOwnWay(BitFileManagerSortColumn column)
    {
        var culture = CultureInfo.CurrentCulture;

        try
        {
            var provider = new BitFileManagerMemoryProvider();
            provider.AddFile("z.txt", 1, When);
            provider.AddFile("ä.txt", 1, When);

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var manager = RenderManager(provider, p => p.Add(c => c.Sort, new BitFileManagerSort(column)));
            CollectionAssert.AreEqual(new[] { "ä.txt", "z.txt" }, Names(manager));

            // Swedish has it after z.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
            manager.Render(p => p.Add(c => c.Provider, provider));
            CollectionAssert.AreEqual(new[] { "z.txt", "ä.txt" }, Names(manager));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    public void WordsRewordedInPlaceReachTheRows_AndSortThemByType()
    {
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFile("a.png", 1);
        provider.AddFile("b.pdf", 1);
        var strings = new BitFileManagerStrings();
        var manager = RenderManager(provider, p => p.Add(c => c.Strings, strings).Add(c => c.Sort, new BitFileManagerSort(BitFileManagerSortColumn.Type)));
        CollectionAssert.AreEqual(new[] { "a.png", "b.pdf" }, Names(manager));

        strings.KindImage = "Zeichnung";
        strings.SizeOneByte = "1 Byte";
        manager.Render(p => p.Add(c => c.Strings, strings));

        Assert.AreEqual("Zeichnung", Row(manager, "a.png").QuerySelector(".bit-flm-cty")!.TextContent);
        Assert.AreEqual("1 Byte", Row(manager, "a.png").QuerySelector(".bit-flm-csz")!.TextContent);
        CollectionAssert.AreEqual(new[] { "b.pdf", "a.png" }, Names(manager));
    }

    [TestMethod]
    public void ASelectionSetOnAListedFolderDropsWhatIsNotThere_AndTheBindingHearsIt()
    {
        var provider = Seed();
        var heard = new List<string>();
        var manager = RenderManager(provider, p => p.Add(c => c.SelectedIdsChanged, (IReadOnlyCollection<string>? ids) => heard.Add(string.Join(",", ids!))));
        var readme = Id(provider, "readme.md");

        manager.Render(p => p.Add(c => c.SelectedIds, new[] { "missing", readme }));
        CollectionAssert.AreEqual(new[] { readme }, manager.Instance.Selection.ToList());
        CollectionAssert.AreEqual(new[] { readme }, heard);

        // One that holds is not answered.
        manager.Render(p => p.Add(c => c.SelectedIds, new[] { readme }));
        CollectionAssert.AreEqual(new[] { readme }, heard);
    }

    [TestMethod]
    public void AParentThatKeepsSettingWhatDoesNotHoldIsNotAnsweredForever()
    {
        var provider = Seed();
        var host = RenderComponent<StubbornHost>(p => p.Add(c => c.Provider, provider).Add(c => c.Ids, new[] { Id(provider, "readme.md"), "missing" }));

        Assert.AreEqual(1, host.Instance.Heard);

        host.Render(p => p.Add(c => c.Provider, provider));
        Assert.AreEqual(1, host.Instance.Heard);
        CollectionAssert.AreEqual(new[] { Id(provider, "readme.md") }, host.FindComponent<BitFileManager>().Instance.Selection.ToList());
    }

    [TestMethod]
    public async Task ASelectionSetWhileTheFolderIsListedWaitsForIt()
    {
        var provider = Seed();
        provider.Latency = TimeSpan.FromMilliseconds(50);
        var readme = Id(provider, "readme.md");
        var heard = new List<string>();
        var manager = RenderManager(provider, p => p.Add(c => c.SelectedIdsChanged, (IReadOnlyCollection<string>? ids) => heard.Add(string.Join(",", ids!))));

        manager.Render(p => p.Add(c => c.SelectedIds, new[] { readme, "missing" }));
        Assert.HasCount(0, heard);

        Assert.IsTrue(await manager.Instance.Running);
        CollectionAssert.AreEqual(new[] { readme }, heard);
        CollectionAssert.AreEqual(new[] { readme }, manager.Instance.Selection.ToList());
    }

    [TestMethod]
    public void AnotherSelectionModeKeepsWhatItAllows_AndTheBindingHearsIt()
    {
        var provider = Seed();
        var heard = new List<string>();
        string[] both = [Id(provider, "Pictures"), Id(provider, "readme.md")];
        var manager = RenderManager(provider, p => p.Add(c => c.SelectedIds, both)
                                                    .Add(c => c.SelectedIdsChanged, (IReadOnlyCollection<string>? ids) => heard.Add(string.Join(",", ids!))));
        Assert.HasCount(0, heard);

        manager.Render(p => p.Add(c => c.SelectionMode, BitSelectionMode.Single));
        CollectionAssert.AreEqual(new[] { both[0] }, heard);
        Assert.AreEqual(1, manager.FindAll(".bit-flm-sel").Count);

        manager.Render(p => p.Add(c => c.SelectionMode, BitSelectionMode.None));
        CollectionAssert.AreEqual(new[] { both[0], "" }, heard);
        Assert.AreEqual(0, manager.Instance.Selection.Count);
        Assert.AreEqual("3 items", manager.Find(".bit-flm-sts").TextContent);
    }

    [TestMethod]
    public void AnotherProviderClearsTheSelection_UnlessTheAppSetsOneWithIt()
    {
        // Two providers made alike hand out the same ids.
        var first = Seed();
        var second = Seed();
        var readme = Id(first, "readme.md");
        Assert.AreEqual(readme, Id(second, "readme.md"));

        var heard = new List<string>();
        var manager = RenderManager(first, p => p.Add(c => c.SelectedIdsChanged, (IReadOnlyCollection<string>? ids) => heard.Add(string.Join(",", ids!))));
        Row(manager, "readme.md").Click();

        manager.Render(p => p.Add(c => c.Provider, second));
        Assert.AreEqual(0, manager.Instance.Selection.Count);
        CollectionAssert.AreEqual(new[] { readme, "" }, heard);

        manager.Render(p => p.Add(c => c.Provider, first).Add(c => c.SelectedIds, new[] { readme }));
        CollectionAssert.AreEqual(new[] { readme }, manager.Instance.Selection.ToList());
        Assert.HasCount(2, heard);
    }

    [TestMethod]
    public async Task TheRootOfAReplacedProviderIsDropped_ThoughItComesLate()
    {
        var old = new HeldProvider("Old") { HoldRoot = new() };
        var manager = RenderManager(old);

        var current = new HeldProvider("New");
        manager.Render(p => p.Add(c => c.Provider, current));
        Assert.AreEqual("New", manager.Instance.Folder!.Name);

        await manager.InvokeAsync(() => old.HoldRoot.SetResult());
        Assert.IsTrue(await manager.InvokeAsync(() => manager.Instance.NavigateAsync(null)));
        Assert.AreEqual("New", manager.Instance.Folder!.Name);

        // The new provider's own root still on its way when the old one's arrives: neither takes the other's place.
        old = new HeldProvider("Old") { HoldRoot = new() };
        current = new HeldProvider("New") { HoldRoot = new() };
        manager.Render(p => p.Add(c => c.Provider, old));
        manager.Render(p => p.Add(c => c.Provider, current));
        await manager.InvokeAsync(() => old.HoldRoot!.SetResult());
        var going = manager.InvokeAsync(() => manager.Instance.NavigateAsync("folder"));
        await manager.InvokeAsync(() => current.HoldRoot!.SetResult());
        Assert.IsTrue(await going);
        Assert.AreEqual("New", manager.FindComponent<BitBreadcrumb<BitBreadcrumbItem>>().Instance.Items[0].Text);
    }

    [TestMethod]
    [DataRow("folder", false)]
    [DataRow("gone", true)]
    public async Task AFailureOfANavigationLeftBehindIsDropped(string id, bool inFallback)
    {
        var errors = 0;
        var provider = new HeldProvider("Root");
        var manager = RenderManager(provider, p => p.Add(c => c.OnError, (BitFileManagerErrorEventArgs _) => errors++));
        Assert.IsTrue(await manager.InvokeAsync(() => manager.Instance.NavigateAsync("folder")));

        // The folder asked for is read (or, for one that is gone, the folder to go to instead), and fails once left.
        var hold = new TaskCompletionSource();
        provider.HoldItem = (inFallback ? "folder" : id, hold);
        var left = manager.InvokeAsync(() => manager.Instance.NavigateAsync(id));
        Assert.IsFalse(left.IsCompleted);

        provider.HoldItem = null;
        Assert.IsTrue(await manager.InvokeAsync(() => manager.Instance.NavigateAsync(null)));
        await manager.InvokeAsync(() => hold.SetException(new InvalidOperationException("late")));

        Assert.IsFalse(await left);
        Assert.AreEqual(0, errors);
        Assert.AreEqual(0, manager.FindAll(".bit-flm-err").Count);
        Assert.AreEqual("Root", manager.Instance.Folder!.Name);
    }

    [TestMethod]
    [DataRow("file2", "file10", -1)]
    [DataRow("file10", "file9", 1)]
    [DataRow("file02", "file2", -1)]
    [DataRow("File", "file", -1)]
    [DataRow("a", "a1", -1)]
    [DataRow("report 2", "report 10", -1)]
    [DataRow("abc", "abd", -1)]
    [DataRow("12", "abc", -1)]
    [DataRow("v1.10", "v1.9", 1)]
    [DataRow("same", "same", 0)]
    public void NamesCompareInNaturalOrder(string a, string b, int expected)
    {
        var compare = CultureInfo.InvariantCulture.CompareInfo;

        Assert.AreEqual(expected, Math.Sign(_BitFileManagerSorter.CompareNames(a, b, compare)));
        Assert.AreEqual(-expected, Math.Sign(_BitFileManagerSorter.CompareNames(b, a, compare)));
    }

    [TestMethod]
    public void AThousandItemsAreListed_AndOnlyTheRowsInViewAreDrawn()
    {
        var provider = new BitFileManagerMemoryProvider();
        for (var i = 1; i <= 1000; i++) provider.AddFile($"file{i}.txt", i);

        var manager = RenderManager(provider);

        Assert.AreEqual("1001", manager.Find("[role=grid]").GetAttribute("aria-rowcount"));
        Assert.AreEqual("1000 items", manager.Find(".bit-flm-sts").TextContent);

        var drawn = Names(manager);
        Assert.IsTrue(drawn.Count is > 0 and < 200, $"{drawn.Count} rows were drawn.");
        CollectionAssert.AreEqual(new[] { "file1.txt", "file2.txt", "file3.txt" }, drawn.Take(3).ToList());
    }

    [TestMethod]
    public void TheToolbarAndTheHeaderAreOneTabStopEach()
    {
        var manager = RenderManager(Seed());

        // Back, Forward, Up, Refresh, New folder, Upload, Cut, Copy, Paste, Rename, Delete, Download, More, the two views and
        // the details pane.
        var stops = manager.FindAll(".bit-flm-tbr button").Select(b => b.GetAttribute("tabindex")).ToList();
        Assert.HasCount(16, stops);
        Assert.AreEqual("0", stops[0]);
        Assert.IsTrue(stops.Skip(1).All(s => s == "-1"), string.Join(", ", stops));
        Assert.AreEqual("toolbar", manager.Find(".bit-flm-tbr").GetAttribute("role"));
        Assert.IsTrue(manager.Find(".bit-flm-tbr").HasAttribute("data-bit-flm-rove"));

        CollectionAssert.AreEqual(new[] { "0", "-1", "-1", "-1", "-1" }, manager.FindAll(".bit-flm-hdr button").Select(b => b.GetAttribute("tabindex")).ToList());
        Assert.AreEqual("Alt+ArrowLeft", manager.Find(".bit-flm-bck").GetAttribute("aria-keyshortcuts"));
    }

    [TestMethod]
    public void TheScriptIsSetUpOnce_AndDisposedWithTheFileManager()
    {
        var manager = RenderManager(Seed());

        Assert.HasCount(1, Context.JSInterop.Invocations.Where(i => i.Identifier == "BitBlazorUI.FileManager.setup"));

        manager.Instance.DisposeAsync().AsTask().Wait();
        Assert.HasCount(1, Context.JSInterop.Invocations.Where(i => i.Identifier == "BitBlazorUI.FileManager.dispose"));
    }

    private static string Id(BitFileManagerMemoryProvider provider, string path) => provider.Find(path)!.Id;

    private static string Name(BitFileManagerMemoryProvider provider, string id) => provider.GetItemAsync(id).AsTask().Result!.Name;

    // The in-memory provider, but one that does not say what changed in it.
    private sealed class QuietProvider : BitFileManagerMemoryProvider
    {
        public override BitFileManagerCapabilities Capabilities => base.Capabilities & ~BitFileManagerCapabilities.Changes;
    }

    // A provider whose root reads, and whose listing throws what it is given.
    private sealed class ThrowingProvider(Exception exception) : BitFileManagerProvider
    {
        private static readonly BitFileManagerItem Root = new() { Id = "root", Name = "Root", IsFolder = true };

        public override ValueTask<BitFileManagerItem> GetRootAsync(System.Threading.CancellationToken cancellationToken = default) => ValueTask.FromResult(Root);

        public override ValueTask<BitFileManagerItem?> GetItemAsync(string id, System.Threading.CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<BitFileManagerItem?>(id == Root.Id ? Root : null);

        public override IAsyncEnumerable<BitFileManagerItem> ListAsync(string folderId, System.Threading.CancellationToken cancellationToken = default) => Throw();

        private async IAsyncEnumerable<BitFileManagerItem> Throw()
        {
            await Task.CompletedTask;
            throw exception;
#pragma warning disable CS0162 // An iterator needs a yield, which the throw never reaches.
            yield break;
#pragma warning restore CS0162
        }
    }

    // A parent that hears the selection and keeps setting its own.
    private sealed class StubbornHost : ComponentBase
    {
        [Parameter] public IReadOnlyCollection<string>? Ids { get; set; }

        [Parameter] public BitFileManagerProvider? Provider { get; set; }

        public int Heard { get; private set; }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            // Bounded, so a loop fails the test rather than the run.
            if (Heard > 20) return;

            builder.OpenComponent<BitFileManager>(0);
            builder.AddComponentParameter(1, nameof(BitFileManager.Provider), Provider);
            builder.AddComponentParameter(2, nameof(BitFileManager.SelectedIds), Ids);
            builder.AddComponentParameter(3, nameof(BitFileManager.SelectedIdsChanged), EventCallback.Factory.Create<IReadOnlyCollection<string>?>(this, _ => Heard++));
            builder.CloseComponent();
        }
    }

    // A root of the given name with a folder in it ("folder"), over a provider that ignores the token and answers, or fails,
    // when it is let to.
    private sealed class HeldProvider(string name) : BitFileManagerProvider
    {
        private readonly BitFileManagerItem _root = new() { Id = "root", Name = name, IsFolder = true };
        private readonly BitFileManagerItem _folder = new() { Id = "folder", ParentId = "root", Name = "Folder", IsFolder = true };

        public TaskCompletionSource? HoldRoot { get; init; }

        public (string Id, TaskCompletionSource Until)? HoldItem { get; set; }

        public override async ValueTask<BitFileManagerItem> GetRootAsync(System.Threading.CancellationToken cancellationToken = default)
        {
            if (HoldRoot is not null) await HoldRoot.Task;
            return _root;
        }

        public override async ValueTask<BitFileManagerItem?> GetItemAsync(string id, System.Threading.CancellationToken cancellationToken = default)
        {
            if (HoldItem is { } hold && hold.Id == id) await hold.Until.Task;
            return id == _root.Id ? _root : id == _folder.Id ? _folder : null;
        }

        public override async IAsyncEnumerable<BitFileManagerItem> ListAsync(string folderId, [System.Runtime.CompilerServices.EnumeratorCancellation] System.Threading.CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            if (folderId == _root.Id) yield return _folder;
        }
    }

    // A provider that counts the calls made to it.
    private sealed class CountingProvider(BitFileManagerProvider inner) : BitFileManagerProvider
    {
        public int Calls { get; private set; }

        public override ValueTask<BitFileManagerItem> GetRootAsync(System.Threading.CancellationToken cancellationToken = default)
        {
            Calls++;
            return inner.GetRootAsync(cancellationToken);
        }

        public override ValueTask<BitFileManagerItem?> GetItemAsync(string id, System.Threading.CancellationToken cancellationToken = default)
        {
            Calls++;
            return inner.GetItemAsync(id, cancellationToken);
        }

        public override IAsyncEnumerable<BitFileManagerItem> ListAsync(string folderId, System.Threading.CancellationToken cancellationToken = default)
        {
            Calls++;
            return inner.ListAsync(folderId, cancellationToken);
        }
    }
}
