using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FileManager;

/// <summary>
/// BitFileManager's search box (BL-56 stage 6): a search of the folder shown and every folder in it through the provider,
/// whose results come with a Location column, cancel the search before them and end with a navigation elsewhere; the
/// no-results state, kept apart from an empty folder's; Open file location; the changes and the operations over the results;
/// and, where the provider cannot search, a filter of the folder's items by name.
/// </summary>
[TestClass]
public class BitFileManagerSearchTests : BunitTestContext
{
    private static readonly DateTimeOffset When = new(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    // Files/{Documents/{Reports/{annual report.pdf}, notes.txt, report2.pdf}, Empty/, Pictures/{cat.png}, readme.md, Résumé.docx}
    private static T Seed<T>(T provider) where T : BitFileManagerMemoryProvider
    {
        provider.AddFile("Documents/Reports/annual report.pdf", 4096, When.AddDays(-30));
        provider.AddFile("Documents/notes.txt", 12, When.AddDays(-2));
        provider.AddFile("Documents/report2.pdf", 1024, When.AddDays(-3));
        provider.AddFolder("Empty");
        provider.AddFile("Pictures/cat.png", 5 * 1024 * 1024, When);
        provider.AddFile("readme.md", 7, When);
        provider.AddFile("Résumé.docx", 9_000, When);
        return provider;
    }

    private static CountingProvider Seed() => Seed(new CountingProvider());

    private IRenderedComponent<BitFileManager> RenderManager(BitFileManagerProvider? provider,
                                                            Action<ComponentParameterCollectionBuilder<BitFileManager>>? extra = null)
    {
        var manager = RenderComponent<BitFileManager>(p =>
        {
            p.Add(c => c.Provider, provider);
            extra?.Invoke(p);
        });

        if (provider is not null) manager.WaitForAssertion(() => Assert.IsNotNull(manager.Instance.Folder), Wait);
        return manager;
    }

    private static void Search(IRenderedComponent<BitFileManager> manager, string? text) =>
        manager.Render(p => p.Add(c => c.SearchText, text));

    private static List<string> Names(IRenderedComponent<BitFileManager> manager) =>
        manager.FindAll(".bit-flm-row .bit-flm-nam").Select(e => e.TextContent).ToList();

    private static IElement Row(IRenderedComponent<BitFileManager> manager, string name) =>
        manager.FindAll(".bit-flm-row").Single(r => r.QuerySelector(".bit-flm-nam")?.TextContent == name);

    private static int IndexOf(IRenderedComponent<BitFileManager> manager, string name) =>
        int.Parse(Row(manager, name).GetAttribute("data-bit-vir-index")!, System.Globalization.CultureInfo.InvariantCulture);

    private static bool IsDisabled(IElement button) => button.HasAttribute("disabled") || button.GetAttribute("aria-disabled") == "true";

    private static List<string> Keys(IRenderedComponent<BitFileManager> manager) => manager.Instance.MenuEntries.Select(e => e.Key).ToList();

    private static void Eventually(Func<bool> condition)
    {
        var until = DateTime.UtcNow + Wait;
        while (condition() is false && DateTime.UtcNow < until) Thread.Sleep(20);
    }



    [TestMethod]
    public void TheSearchBoxSaysWhatItDoesAndWhere_AndIsLeftOutWhereItIsNotOffered()
    {
        var manager = RenderManager(Seed());
        var input = manager.Find(".bit-flm-sch input");
        Assert.AreEqual("Search Files", input.GetAttribute("placeholder"));
        Assert.AreEqual("Search Files", input.GetAttribute("aria-label"));

        var filtering = RenderManager(Seed(new FilterOnlyProvider()));
        Assert.AreEqual("Filter Files", filtering.Find(".bit-flm-sch input").GetAttribute("placeholder"));

        var without = RenderManager(Seed(), p => p.Add(c => c.Actions, BitFileManagerActions.All & ~BitFileManagerActions.Search));
        Assert.IsEmpty(without.FindAll(".bit-flm-sch"));

        var none = RenderComponent<BitFileManager>();
        Assert.IsEmpty(none.FindAll(".bit-flm-sch"), "Nothing to search without a provider.");
    }

    [TestMethod]
    public void ASearchFindsInTheFolderAndBelow_WithWhereEachIs()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        Search(manager, "report");

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Reports", "annual report.pdf", "report2.pdf" }, Names(manager)), Wait);
        Assert.AreEqual(1, provider.Searches);
        Assert.AreEqual("report", provider.LastSearch);

        // The location follows the name, and each result says where it is: from the root down to its folder.
        var headers = manager.FindAll(".bit-flm-hdr [role=columnheader]").Select(h => h.TextContent.Trim()).ToList();
        CollectionAssert.AreEqual(new[] { "", "Name", "Location", "Date modified", "Type", "Size" }, headers);
        Assert.AreEqual("Files / Documents", Row(manager, "Reports").QuerySelector(".bit-flm-clc")!.TextContent);
        Assert.AreEqual("Files / Documents / Reports", Row(manager, "annual report.pdf").QuerySelector(".bit-flm-clc")!.TextContent);
        Assert.AreEqual("Files / Documents", Row(manager, "report2.pdf").QuerySelector(".bit-flm-clc")!.GetAttribute("title"));
        StringAssert.Contains(manager.Find(".bit-flm").GetAttribute("style"), "--bit-flm-cols:", "The tracks take the location's.");

        Assert.AreEqual("3 items", manager.Find(".bit-flm-stt").TextContent);
        Assert.AreEqual("3 items found in Files", manager.Instance.Announcement);
        Assert.AreEqual("Files", manager.Instance.Folder!.Name, "A search stays in the folder shown.");
    }

    [TestMethod]
    public async Task TypingSearchesOnceTheTypingRests_AndEnterSearchesAtOnce()
    {
        var provider = Seed();
        string? bound = null;
        var manager = RenderManager(provider, p => p.Add(c => c.SearchTextChanged, (string? text) => bound = text));

        // The listing, and a search once its rows are in, render on their own: the box is found and typed in on the dispatcher,
        // where no render between the two can replace the handler found.
        await manager.InvokeAsync(() => manager.Find(".bit-flm-sch input").Input("r"));
        await manager.InvokeAsync(() => manager.Find(".bit-flm-sch input").Input("re"));
        await manager.InvokeAsync(() => manager.Find(".bit-flm-sch input").Input("rep"));

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Reports", "annual report.pdf", "report2.pdf" }, Names(manager)), Wait);
        Assert.AreEqual(1, provider.Searches, "A burst of keys is one search.");
        Assert.AreEqual("rep", bound);

        // Enter reads what the field holds and searches without waiting.
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult("notes");
        await manager.InvokeAsync(() => manager.Find(".bit-flm-sch input").Input("notes"));
        await manager.InvokeAsync(() => manager.Find(".bit-flm-sch input").KeyDown(Key.Enter));

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "notes.txt" }, Names(manager)), TimeSpan.FromMilliseconds(250));
        Thread.Sleep(450);
        Assert.AreEqual(2, provider.Searches, "The debounce Enter cut short searches nothing more.");
        Assert.AreEqual("notes", bound);
    }

    [TestMethod]
    public void EachSearchCancelsTheOneBeforeIt_WhoseResultsAreDropped()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        provider.Gate = new TaskCompletionSource();
        Search(manager, "notes");
        manager.WaitForAssertion(() => Assert.HasCount(1, provider.Tokens), Wait);
        manager.WaitForAssertion(() => Assert.AreEqual("Searching...", manager.Find(".bit-flm-stt").TextContent), Wait);

        provider.Gate = null;
        Search(manager, "report");

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Reports", "annual report.pdf", "report2.pdf" }, Names(manager)), Wait);
        Assert.IsTrue(provider.Tokens[0].IsCancellationRequested, "The search before was canceled.");
    }

    [TestMethod]
    public void ASearchThatIgnoresItsCancellation_DoesNotReplaceTheResultsOfTheOneAfterIt()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        var held = provider.HoldNextResults();
        Search(manager, "notes");
        manager.WaitForAssertion(() => Assert.HasCount(1, provider.Tokens), Wait);

        Search(manager, "report");
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Reports", "annual report.pdf", "report2.pdf" }, Names(manager)), Wait);
        manager.WaitForAssertion(() => Assert.AreEqual("3 items found in Files", manager.Instance.Announcement), Wait);
        Assert.IsTrue(provider.Tokens[0].IsCancellationRequested);
        Assert.AreEqual(1, provider.EndedSearches, "The search before is still held.");

        held.SetResult();
        Eventually(() => provider.EndedSearches == 2);

        Assert.AreEqual(2, provider.EndedSearches);
        manager.Render();
        CollectionAssert.AreEqual(new[] { "Reports", "annual report.pdf", "report2.pdf" }, Names(manager));
        Assert.AreEqual("3 items found in Files", manager.Instance.Announcement);
        Assert.IsEmpty(manager.FindAll(".bit-flm-erm"));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(30)]
    public void ATextSetAlongWithAnotherFolder_IsSearchedForThere(int latency)
    {
        var provider = Seed();
        var bound = new List<string?>();
        var manager = RenderManager(provider, p => p.Add(c => c.SearchTextChanged, (string? text) => bound.Add(text)));
        Search(manager, "report");
        manager.WaitForAssertion(() => Assert.HasCount(3, Names(manager)), Wait);

        provider.Latency = TimeSpan.FromMilliseconds(latency);
        manager.Render(p => p.Add(c => c.FolderId, provider.Find("Documents")!.Id).Add(c => c.SearchText, "notes"));

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "notes.txt" }, Names(manager)), Wait);
        Assert.AreEqual("Documents", manager.Instance.Folder!.Name);
        Assert.AreEqual("notes", provider.LastSearch);
        Assert.AreEqual("notes", manager.Find(".bit-flm-sch input").GetAttribute("value"));
        Assert.IsEmpty(bound, "The app's own text is not taken back from it.");
    }

    [TestMethod]
    public void AResultDeletedWhileTheLocationsAreRead_GoesAlone()
    {
        var provider = Seed();
        provider.AddFile("Documents/Reports/annual plan.pdf", 1, When);
        var manager = RenderManager(provider);

        var held = provider.HoldNextAncestors();
        Search(manager, "annual");
        manager.WaitForAssertion(() => Assert.HasCount(2, Names(manager)), Wait);
        manager.WaitForAssertion(() => Assert.AreEqual(1, provider.AncestorReads), Wait);

        manager.InvokeAsync(async () => await provider.DeleteAsync(provider.Find("Documents/Reports/annual plan.pdf")!.Id)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "annual report.pdf" }, Names(manager)), Wait);
        held.SetResult();

        manager.WaitForAssertion(() => Assert.AreEqual("1 item found in Files", manager.Instance.Announcement), Wait);
        Assert.IsEmpty(manager.FindAll(".bit-flm-erm"), "A result that goes is no failure of the search.");
        CollectionAssert.AreEqual(new[] { "annual report.pdf" }, Names(manager));
        Assert.AreEqual("Files / Documents / Reports", Row(manager, "annual report.pdf").QuerySelector(".bit-flm-clc")!.TextContent);
        Assert.AreEqual(1, provider.Searches);
    }

    [TestMethod]
    public void AFolderRenamedWhileTheLocationsAreRead_IsWrittenByItsNewName()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        // The path is read before the folder, which is no result, is renamed, and comes after.
        var held = provider.HoldNextAncestors();
        Search(manager, "annual");
        manager.WaitForAssertion(() => Assert.AreEqual(1, provider.AncestorReads), Wait);

        manager.InvokeAsync(async () => await provider.RenameAsync(provider.Find("Documents/Reports")!.Id, "Archive")).Wait();
        held.SetResult();

        manager.WaitForAssertion(() => Assert.AreEqual("Files / Documents / Archive", Row(manager, "annual report.pdf").QuerySelector(".bit-flm-clc")!.TextContent), Wait);
    }

    [TestMethod]
    public void AFolderDeleted_TakesTheResultsInItAndTheirSelection()
    {
        var provider = Seed();
        var manager = RenderManager(provider);
        Search(manager, "re");
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Pictures", "Reports", "annual report.pdf", "readme.md", "report2.pdf", "Résumé.docx" }, Names(manager)), Wait);
        Row(manager, "annual report.pdf").Click();
        Assert.HasCount(1, manager.Instance.Selection);

        // The folder is no result, and the provider says nothing of what was in it.
        manager.InvokeAsync(async () => await provider.DeleteAsync(provider.Find("Documents")!.Id)).Wait();

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Pictures", "readme.md", "Résumé.docx" }, Names(manager)), Wait);
        Assert.IsEmpty(manager.Instance.Selection);
        Assert.AreEqual(1, provider.Searches, "The folders of the results are known: nothing is searched again.");
    }

    [TestMethod]
    public void AFolderDeletedWhileASearchRuns_TakesTheResultsInItThatComeAfter_ButNotOneMovedOutOfIt()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        var held = provider.HoldNextResults();
        Search(manager, "report");
        manager.WaitForAssertion(() => Assert.HasCount(1, provider.Tokens), Wait);

        manager.InvokeAsync(async () =>
        {
            await provider.MoveAsync(provider.Find("Documents/report2.pdf")!.Id, provider.Find("Pictures")!.Id, BitFileManagerConflict.Fail);
            await provider.DeleteAsync(provider.Find("Documents")!.Id);
        }).Wait();
        held.SetResult();

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "report2.pdf" }, Names(manager)), Wait);
        Assert.AreEqual("Files / Pictures", Row(manager, "report2.pdf").QuerySelector(".bit-flm-clc")!.TextContent);
        Assert.AreEqual(1, provider.Searches);
    }

    [TestMethod]
    public void AFolderDeleted_ThatTheResultsMayBeIn_IsSearchedAgain()
    {
        var provider = Seed();
        provider.AddFile("Documents/Reports/Old/plan.txt", 1, When);
        provider.FailAncestors = true;
        var manager = RenderManager(provider);
        Search(manager, "plan");
        manager.WaitForAssertion(() => Assert.AreEqual("1 item found in Files", manager.Instance.Announcement), Wait);

        manager.InvokeAsync(async () => await provider.DeleteAsync(provider.Find("Documents/Reports")!.Id)).Wait();

        manager.WaitForAssertion(() => Assert.HasCount(1, manager.FindAll(".bit-flm-nor")), Wait);
        Assert.AreEqual(2, provider.Searches);
    }

    [TestMethod]
    public void AResetOfAFolderTheSearchLooksIn_SearchesAgain()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.FolderId, provider.Find("Documents")!.Id));
        Search(manager, "report");
        manager.WaitForAssertion(() => Assert.HasCount(3, Names(manager)), Wait);

        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Reset(provider.Find("Pictures")!.Id))).Wait();
        Assert.AreEqual(1, provider.Searches, "A folder beside the one searched is none of the search's.");

        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Reset(provider.Find("Documents/Reports")!.Id))).Wait();
        manager.WaitForAssertion(() => Assert.AreEqual(2, provider.Searches), Wait);

        // One that comes while it searches has it search again once it is over.
        var held = provider.HoldNextResults();
        var refresh = manager.InvokeAsync(manager.Instance.RefreshAsync);
        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Reset(provider.Find("Documents/Reports")!.Id))).Wait();
        Assert.AreEqual(3, provider.Searches);
        held.SetResult();
        Assert.IsTrue(refresh.WaitAsync(Wait).Result);
        manager.WaitForAssertion(() => Assert.AreEqual(4, provider.Searches), Wait);
        manager.WaitForAssertion(() => Assert.HasCount(3, Names(manager)), Wait);
    }

    [TestMethod]
    public void ADeleteOfResultsFromMoreThanOneFolder_IsOfNoOneFolder()
    {
        var provider = Seed();
        var asked = new List<BitFileManagerOperationEventArgs>();
        var done = new List<BitFileManagerOperationResult>();
        var manager = RenderManager(provider, p => p.Add(c => c.ConfirmDelete, false)
                                                    .Add(c => c.OnBeforeOperation, (BitFileManagerOperationEventArgs e) => asked.Add(e))
                                                    .Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => done.Add(r)));
        var documents = provider.Find("Documents")!.Id;
        Search(manager, "t");
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "notes.txt"), Wait);

        // Two of one folder, then two of two.
        Row(manager, "notes.txt").Click();
        Row(manager, "report2.pdf").Click(new MouseEventArgs { CtrlKey = true });
        Row(manager, "report2.pdf").KeyDown(Key.Delete);
        manager.WaitForAssertion(() => Assert.HasCount(1, done), Wait);
        Assert.AreEqual(documents, asked[0].FolderId);
        Assert.AreEqual(documents, done[0].FolderId);

        Row(manager, "cat.png").Click();
        Row(manager, "annual report.pdf").Click(new MouseEventArgs { CtrlKey = true });
        Row(manager, "annual report.pdf").KeyDown(Key.Delete);
        manager.WaitForAssertion(() => Assert.HasCount(2, done), Wait);
        Assert.HasCount(2, asked[1].Items);
        Assert.IsNull(asked[1].FolderId);
        Assert.IsNull(done[1].FolderId);
        Assert.AreEqual(1, provider.Searches, "Files that go need no search again.");
    }

    [TestMethod]
    public void ClearingTheTextShowsTheFolderAgain_WithoutTheLocation()
    {
        var manager = RenderManager(Seed());
        Search(manager, "report");
        manager.WaitForAssertion(() => Assert.HasCount(3, Names(manager)), Wait);

        Search(manager, "  ");

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Documents", "Empty", "Pictures", "readme.md", "Résumé.docx" }, Names(manager)), Wait);
        Assert.IsEmpty(manager.FindAll(".bit-flm-clc"));
        Assert.AreEqual("Files, 5 items", manager.Instance.Announcement);
    }

    [TestMethod]
    public void ASearchThatFindsNothingSaysSo_AnEmptyFolderSearchedStaysEmpty()
    {
        var manager = RenderManager(Seed());

        Search(manager, "zebra");
        manager.WaitForAssertion(() => Assert.AreEqual(BitStrings.Current.NoResultsFound, manager.Find(".bit-flm-nor").TextContent.Trim()), Wait);
        Assert.IsEmpty(manager.FindAll(".bit-flm-emp"));
        Assert.IsEmpty(manager.FindAll("[role=grid]"));
        Assert.AreEqual(BitStrings.Current.NoResultsFound, manager.Instance.Announcement);

        manager.Render(p => p.Add(c => c.NoResultsText, "Nothing matches"));
        Assert.AreEqual("Nothing matches", manager.Find(".bit-flm-nor").TextContent.Trim());

        manager.Render(p => p.Add(c => c.NoResultsTemplate, (RenderFragment)(b => b.AddMarkupContent(0, "<b class=\"mine\">None</b>"))));
        Assert.AreEqual("None", manager.Find(".bit-flm-nor .mine").TextContent);

        // A folder with no items searched is empty, not without results.
        var empty = RenderManager(Seed());
        var emptyId = ((BitFileManagerMemoryProvider)empty.Instance.Provider!).Find("Empty")!.Id;
        empty.InvokeAsync(() => empty.Instance.NavigateAsync(emptyId)).Wait();
        Search(empty, "zebra");
        empty.WaitForAssertion(() => Assert.HasCount(1, empty.FindAll(".bit-flm-emp")), Wait);
        Assert.IsEmpty(empty.FindAll(".bit-flm-nor"));
    }

    [TestMethod]
    public void GoingElsewhereEndsTheSearch_AndClearsTheBox()
    {
        string? bound = "x";
        var manager = RenderManager(Seed(), p => p.Add(c => c.SearchTextChanged, (string? text) => bound = text));
        Search(manager, "report");
        manager.WaitForAssertion(() => Assert.HasCount(3, Names(manager)), Wait);

        // A folder found is gone into.
        Row(manager, "Reports").DoubleClick();

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "annual report.pdf" }, Names(manager)), Wait);
        Assert.AreEqual("Reports", manager.Instance.Folder!.Name);
        Assert.IsNull(bound);
        Assert.AreEqual(string.Empty, manager.Find(".bit-flm-sch input").GetAttribute("value") ?? string.Empty);
        Assert.IsEmpty(manager.FindAll(".bit-flm-clc"));
        Assert.AreEqual("Search Reports", manager.Find(".bit-flm-sch input").GetAttribute("placeholder"));
    }

    [TestMethod]
    public async Task OpenFileLocation_GoesToTheFolderOfAResult_WithItCurrent()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.ShowDetails, true));
        Search(manager, "report");
        manager.WaitForAssertion(() => Assert.HasCount(3, Names(manager)), Wait);

        await manager.InvokeAsync(() => manager.Instance._ContextMenu("item", IndexOf(manager, "report2.pdf"), 10, 10));
        var keys = Keys(manager);
        Assert.AreEqual("locate", keys[1], "Open file location follows Open.");

        await manager.InvokeAsync(() => manager.Instance.ChooseMenuItemAsync("locate"));

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Reports", "notes.txt", "report2.pdf" }, Names(manager)), Wait);
        Assert.AreEqual("Documents", manager.Instance.Folder!.Name);
        Assert.IsEmpty(manager.FindAll(".bit-flm-clc"), "The search ended with the navigation.");

        // The result is the current item there, which the details pane shows.
        Assert.AreEqual("report2.pdf", manager.Find(".bit-flm-pnm").TextContent);

        // Outside a search, the menu has no such item.
        await manager.InvokeAsync(() => manager.Instance._ContextMenu("item", IndexOf(manager, "notes.txt"), 10, 10));
        CollectionAssert.DoesNotContain(Keys(manager), "locate");
    }

    [TestMethod]
    public void AResultsFolderTheFileManagerDoesNotKnow_IsReadForItsLocation()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        Search(manager, "annual");

        manager.WaitForAssertion(() => Assert.AreEqual("Files / Documents / Reports", Row(manager, "annual report.pdf").QuerySelector(".bit-flm-clc")!.TextContent), Wait);
        Assert.AreEqual(1, provider.AncestorReads, "One read for the one folder it did not know.");
    }

    [TestMethod]
    public void TheResultsSortByLocation_AndTheTilesAndThePaneSayWhereAResultIs()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.ShowDetails, true));
        Search(manager, "report");
        manager.WaitForAssertion(() => Assert.HasCount(3, Names(manager)), Wait);

        manager.Find(".bit-flm-hdr .bit-flm-clc .bit-flm-srt").Click();
        CollectionAssert.AreEqual(new[] { "Reports", "report2.pdf", "annual report.pdf" }, Names(manager));
        Assert.AreEqual("ascending", manager.Find(".bit-flm-hdr .bit-flm-clc").GetAttribute("aria-sort"));

        // The pane shows the current item, the first found.
        manager.WaitForAssertion(() => StringAssert.Contains(manager.Find(".bit-flm-prp").TextContent, "Files / Documents"), Wait);

        manager.Render(p => p.Add(c => c.View, BitFileManagerView.Tiles));
        var description = manager.FindAll(".bit-flm-til").Single(t => t.GetAttribute("aria-label") == "annual report.pdf").QuerySelector(".bit-flm-tds")!.TextContent;
        Assert.AreEqual("PDF document, 4 KB, Files / Documents / Reports", description);
    }

    [TestMethod]
    public void OutsideASearch_ASortByLocationSortsByName()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.Sort, new BitFileManagerSort(BitFileManagerSortColumn.Location, true)));

        CollectionAssert.AreEqual(new[] { "Pictures", "Empty", "Documents", "Résumé.docx", "readme.md" }, Names(manager));
        Assert.AreEqual("descending", manager.Find(".bit-flm-hdr .bit-flm-cnm").GetAttribute("aria-sort"));
    }

    [TestMethod]
    public void TheResultsTakeTheChangesByIdAlone_AndANewFolderIsNotMadeAmongThem()
    {
        var provider = Seed();
        var manager = RenderManager(provider);
        Search(manager, "report");
        manager.WaitForAssertion(() => Assert.HasCount(3, Names(manager)), Wait);

        var newFolder = manager.Find(".bit-flm-tbr .bit-flm-nfb");
        Assert.IsTrue(IsDisabled(newFolder), "A folder made would not be among the results.");
        Assert.IsFalse(manager.InvokeAsync(() => manager.Instance.CreateFolderAsync()).Result);

        // Renamed, it stays; gone, it goes; made, it is not put in.
        var report2 = provider.Find("Documents/report2.pdf")!.Id;
        manager.InvokeAsync(async () => await provider.RenameAsync(report2, "summary.pdf")).Wait();
        manager.InvokeAsync(async () => await provider.DeleteAsync(provider.Find("Documents/Reports/annual report.pdf")!.Id)).Wait();
        provider.AddFile("Documents/report9.pdf", 1, When);

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Reports", "summary.pdf" }, Names(manager)), Wait);

        // A folder the locations are written from renamed: they follow it.
        manager.InvokeAsync(async () => await provider.RenameAsync(provider.Find("Documents")!.Id, "Docs")).Wait();
        manager.WaitForAssertion(() => Assert.AreEqual("Files / Docs", Row(manager, "summary.pdf").QuerySelector(".bit-flm-clc")!.TextContent), Wait);
    }

    [TestMethod]
    public void AFailedSearchShowsWhyWithRetry_WhichSearchesAgain()
    {
        var provider = Seed();
        var failing = true;
        provider.FailWith = (operation, _) => failing && operation == BitFileManagerOperationKind.Search ? new BitFileManagerException(BitFileManagerErrorKind.Unavailable) : null;
        BitFileManagerErrorEventArgs? error = null;
        var manager = RenderManager(provider, p => p.Add(c => c.OnError, (BitFileManagerErrorEventArgs e) => error = e));

        Search(manager, "report");

        manager.WaitForAssertion(() => Assert.AreEqual("The storage can't be reached right now.", manager.Find(".bit-flm-erm").TextContent), Wait);
        Assert.AreEqual(BitFileManagerOperationKind.Search, error!.Operation);

        failing = false;
        manager.Find(".bit-flm-rty").Click();

        manager.WaitForAssertion(() => Assert.HasCount(3, Names(manager)), Wait);
        Assert.HasCount(1, manager.FindAll(".bit-flm-hdr .bit-flm-clc"), "Retry searched again rather than list the folder.");
    }

    [TestMethod]
    public void RefreshSearchesAgain_AndATextSetBeforeTheFolderIsListedSearchesOnceItIs()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.SearchText, "report"));

        manager.WaitForAssertion(() => Assert.HasCount(3, Names(manager)), Wait);
        Assert.AreEqual(1, provider.Searches);

        manager.InvokeAsync(() => manager.Instance.RefreshAsync()).Wait();
        manager.WaitForAssertion(() => Assert.AreEqual(2, provider.Searches), Wait);
        Assert.HasCount(3, Names(manager));
    }

    [TestMethod]
    public void WithoutTheProvidersSearch_TheBoxFiltersTheFolderByName()
    {
        var provider = Seed(new FilterOnlyProvider());
        IReadOnlyCollection<string>? selected = null;
        var manager = RenderManager(provider, p => p.Add(c => c.SelectedIdsChanged, (IReadOnlyCollection<string>? ids) => selected = ids));

        Row(manager, "readme.md").Click();
        Row(manager, "Pictures").Click(new MouseEventArgs { CtrlKey = true });
        Assert.HasCount(2, manager.Instance.Selection);

        // Its case and its diacritics ignored; what it hides drops out of the selection.
        Search(manager, "RESUME");
        CollectionAssert.AreEqual(new[] { "Résumé.docx" }, Names(manager));
        Assert.IsEmpty(manager.Instance.Selection);
        Assert.IsEmpty(selected!);
        Assert.AreEqual("1 item found in Files", manager.Instance.Announcement);
        Assert.IsEmpty(manager.FindAll(".bit-flm-clc"), "A filter shows the folder's own items.");

        Search(manager, "re");
        CollectionAssert.AreEqual(new[] { "Pictures", "readme.md", "Résumé.docx" }, Names(manager));
        Assert.AreEqual("3 items", manager.Find(".bit-flm-stt").TextContent);

        Search(manager, "zebra");
        Assert.HasCount(1, manager.FindAll(".bit-flm-nor"));

        // Refresh keeps it; another folder clears it.
        Search(manager, "re");
        manager.InvokeAsync(() => manager.Instance.RefreshAsync()).Wait();
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Pictures", "readme.md", "Résumé.docx" }, Names(manager)), Wait);

        manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Documents")!.Id)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Reports", "notes.txt", "report2.pdf" }, Names(manager)), Wait);
    }

    [TestMethod]
    public void AFilterOfAnEmptyFolderStaysEmpty()
    {
        var provider = Seed(new FilterOnlyProvider());
        var manager = RenderManager(provider, p => p.Add(c => c.Filter, (BitFileManagerItem _) => false));

        Search(manager, "re");

        Assert.HasCount(1, manager.FindAll(".bit-flm-emp"));
        Assert.IsEmpty(manager.FindAll(".bit-flm-nor"));
    }



    // The in-memory provider, counting its searches and its reads of paths, and holding a search back until its gate opens -
    // or what a search or a read of a path found, whatever is asked of it or changes meanwhile.
    private sealed class CountingProvider : BitFileManagerMemoryProvider
    {
        private TaskCompletionSource? _results;
        private TaskCompletionSource? _ancestors;

        public CountingProvider() : base("Files") { }

        public int Searches { get; private set; }

        public string? LastSearch { get; private set; }

        public int EndedSearches { get; private set; }

        public int AncestorReads { get; private set; }

        public bool FailAncestors { get; set; }

        public TaskCompletionSource? Gate { get; set; }

        public List<CancellationToken> Tokens { get; } = [];

        public TaskCompletionSource HoldNextResults() => _results = new();

        public TaskCompletionSource HoldNextAncestors() => _ancestors = new();

        public void Raise(BitFileManagerChange change) => OnChanged(change);

        public override async IAsyncEnumerable<BitFileManagerItem> SearchAsync(string folderId, BitFileManagerSearch search, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Searches++;
            LastSearch = search.Text;
            Tokens.Add(cancellationToken);

            if (Gate is { } gate) await gate.Task.WaitAsync(cancellationToken);

            var hold = Interlocked.Exchange(ref _results, null);
            var items = new List<BitFileManagerItem>();
            await foreach (var item in base.SearchAsync(folderId, search, hold is null ? cancellationToken : CancellationToken.None)) items.Add(item);

            try
            {
                if (hold is not null) await hold.Task;
                foreach (var item in items) yield return item;
            }
            finally
            {
                EndedSearches++;
            }
        }

        public override async ValueTask<IReadOnlyList<BitFileManagerItem>> GetAncestorsAsync(string id, CancellationToken cancellationToken = default)
        {
            AncestorReads++;
            if (FailAncestors) throw new BitFileManagerException(BitFileManagerErrorKind.Unavailable);

            var hold = Interlocked.Exchange(ref _ancestors, null);
            var ancestors = await base.GetAncestorsAsync(id, cancellationToken);
            if (hold is not null) await hold.Task;
            return ancestors;
        }
    }

    // The in-memory provider, taken to have no search of its own.
    private sealed class FilterOnlyProvider : BitFileManagerMemoryProvider
    {
        public FilterOnlyProvider() : base("Files") { }

        public override BitFileManagerCapabilities Capabilities => base.Capabilities & ~BitFileManagerCapabilities.Search;
    }
}
