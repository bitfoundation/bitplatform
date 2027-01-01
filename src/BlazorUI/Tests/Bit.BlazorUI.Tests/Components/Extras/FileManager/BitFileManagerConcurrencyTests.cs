using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FileManager;

/// <summary>
/// What happens to a BitFileManager while something else is under way: the storage changing while a folder is listed or an
/// operation runs, another provider taking the place of the one a menu or a late change is of, a picker gone out of before
/// its listing ended, a paste that did not move everything - and the keys and the field of a rename in the app's own columns.
/// </summary>
[TestClass]
public class BitFileManagerConcurrencyTests : BunitTestContext
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    // Files/{Documents/{Reports/, notes.txt}, Pictures/{cat.png}, readme.md}: the same ids from every call.
    private static HeldProvider Seed()
    {
        var provider = new HeldProvider();
        provider.AddFolder("Documents/Reports/Old");
        provider.AddFile("Documents/notes.txt", 12);
        provider.AddFile("Pictures/cat.png", 5);
        provider.AddFile("readme.md", 7);
        return provider;
    }

    private IRenderedComponent<BitFileManager> RenderManager(BitFileManagerProvider provider, Action<ComponentParameterCollectionBuilder<BitFileManager>>? extra = null) =>
        RenderComponent<BitFileManager>(p =>
        {
            p.Add(c => c.Provider, provider);
            extra?.Invoke(p);
        });

    private static List<string> Names(IRenderedComponent<BitFileManager> manager) =>
        manager.FindAll(".bit-flm-row .bit-flm-nam").Select(e => e.TextContent).ToList();

    private static IElement Row(IRenderedComponent<BitFileManager> manager, string name) =>
        manager.FindAll(".bit-flm-row").Single(r => r.QuerySelector(".bit-flm-nam")?.TextContent == name);

    private static List<string> Folders(IRenderedComponent<BitFileManager> manager) =>
        manager.FindAll("[role=treeitem] .bit-flm-tnn").Select(n => n.TextContent).ToList();

    private static void Toggle(IRenderedComponent<BitFileManager> manager, string folder) =>
        manager.FindAll("[role=treeitem]").Single(n => n.QuerySelector(".bit-flm-tnn")?.TextContent == folder).QuerySelector(".bit-flm-tex")!.Click();

    private static bool PasteDisabled(IRenderedComponent<BitFileManager> manager) =>
        manager.Find(".bit-flm-tbr button.bit-flm-psb") is var b && (b.HasAttribute("disabled") || b.GetAttribute("aria-disabled") == "true");

    private static Task OpenMenu(IRenderedComponent<BitFileManager> manager, string area, int index) =>
        manager.InvokeAsync(() => manager.Instance._ContextMenu(area, index, 10, 10));

    private static Task Choose(IRenderedComponent<BitFileManager> manager, string key) =>
        manager.InvokeAsync(() => manager.Instance.ChooseMenuItemAsync(key));

    private static int IndexOf(IRenderedComponent<BitFileManager> manager, string name) =>
        int.Parse(Row(manager, name).GetAttribute("data-bit-vir-index")!, System.Globalization.CultureInfo.InvariantCulture);

    private static void Cut(IRenderedComponent<BitFileManager> manager, params string[] names)
    {
        Row(manager, names[0]).Click();
        foreach (var name in names.Skip(1)) Row(manager, name).Click(new MouseEventArgs { CtrlKey = true });
        Row(manager, names[^1]).KeyDown(Key.Get('x') + Key.Control);
    }

    private static void GoTo(IRenderedComponent<BitFileManager> manager, BitFileManagerItem folder)
    {
        manager.InvokeAsync(() => manager.Instance.NavigateAsync(folder.Id)).Wait();
        manager.WaitForAssertion(() => Assert.AreEqual(folder.Id, manager.Instance.Folder?.Id), Wait);
    }



    [TestMethod]
    public void WhatChangesWhileAFolderIsListed_IsNotLostToTheListing()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        // The listing has read its page before anything below happens, and returns it after.
        var hold = provider.HoldNextList();
        var refresh = manager.InvokeAsync(manager.Instance.RefreshAsync);
        var listings = provider.Lists.Count;

        provider.AddFolder("Music");
        provider.RenameAsync(provider.Find("readme.md")!.Id, "intro.md").AsTask().Wait();
        provider.DeleteAsync(provider.Find("Pictures")!.Id).AsTask().Wait();
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Documents", "Music", "intro.md" }, Names(manager)), Wait);

        hold.SetResult();
        Assert.IsTrue(refresh.WaitAsync(Wait).Result);

        CollectionAssert.AreEqual(new[] { "Documents", "Music", "intro.md" }, Names(manager));
        CollectionAssert.AreEqual(new[] { "Files", "Documents", "Music" }, Folders(manager));
        Assert.HasCount(listings, provider.Lists, "What changed is put over the listing, which is not made again.");
    }

    [TestMethod]
    public void AResetWhileTheFolderIsListed_HasItListedAgain()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        var hold = provider.HoldNextList();
        var refresh = manager.InvokeAsync(manager.Instance.RefreshAsync);
        var listings = provider.Lists.Count(id => id == provider.RootId);

        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Reset(provider.RootId))).Wait();
        Assert.AreEqual(listings, provider.Lists.Count(id => id == provider.RootId), "Not while it is listed.");

        hold.SetResult();
        refresh.WaitAsync(Wait).Wait();

        manager.WaitForAssertion(() => Assert.AreEqual(listings + 1, provider.Lists.Count(id => id == provider.RootId)), Wait);

        // One of a folder it is not in leaves it as it is.
        hold = provider.HoldNextList();
        refresh = manager.InvokeAsync(manager.Instance.RefreshAsync);
        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Reset(provider.Find("Pictures")!.Id))).Wait();
        hold.SetResult();
        refresh.WaitAsync(Wait).Wait();
        Assert.AreEqual(listings + 2, provider.Lists.Count(id => id == provider.RootId));
    }

    [TestMethod]
    public void AResetHasTheCollapsedFoldersOfTheTreeListedAgain_OnceTheyAreExpanded()
    {
        var provider = Seed();
        var manager = RenderManager(provider);
        var documents = provider.Find("Documents")!.Id;
        var reports = provider.Find("Documents/Reports")!.Id;
        int Listed(string id) => provider.FolderLists.Count(l => l == id);

        Toggle(manager, "Documents");
        Toggle(manager, "Reports");
        CollectionAssert.AreEqual(new[] { "Files", "Documents", "Reports", "Old", "Pictures" }, Folders(manager));
        Toggle(manager, "Documents");
        Assert.AreEqual(1, Listed(documents));
        Assert.AreEqual(1, Listed(reports));

        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Reset())).Wait();
        Assert.AreEqual(1, Listed(documents), "A collapsed folder waits until it is expanded.");

        Toggle(manager, "Documents");
        Assert.AreEqual(2, Listed(documents));
        CollectionAssert.AreEqual(new[] { "Files", "Documents", "Reports", "Pictures" }, Folders(manager));

        Toggle(manager, "Reports");
        Assert.AreEqual(2, Listed(reports), "Nor is what was under it kept.");
        CollectionAssert.AreEqual(new[] { "Files", "Documents", "Reports", "Old", "Pictures" }, Folders(manager));
    }

    [TestMethod]
    public void AChangeOfTheProviderLetGoOf_IsNotTakenForOneOfTheNewOne()
    {
        var first = Seed();
        var second = Seed();
        IRenderedComponent<BitFileManager>? manager = null;

        // Heard ahead of the file manager, whose handler the event under way still calls after it was let go of.
        first.Changed += _ => manager?.Render(p => p.Add(c => c.Provider, second));
        manager = RenderManager(first);

        manager.InvokeAsync(() => first.Raise(BitFileManagerChange.Deleted(second.Find("readme.md")!.Id, second.RootId))).Wait();

        CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "readme.md" }, Names(manager));

        manager.InvokeAsync(() => second.Raise(BitFileManagerChange.Deleted(second.Find("readme.md")!.Id, second.RootId))).Wait();
        CollectionAssert.AreEqual(new[] { "Documents", "Pictures" }, Names(manager), "The new one's are heard.");
    }

    [TestMethod]
    public void AnAnswerOlderThanAChange_DoesNotTakeItsPlace()
    {
        var provider = Seed();
        var manager = RenderManager(provider);
        var readme = provider.Find("readme.md")!.Id;

        // Renamed by the user, and by someone else before the answer arrives.
        var hold = provider.HoldNextResult();
        manager.InvokeAsync(() => Row(manager, "readme.md").Click()).Wait();
        manager.InvokeAsync(() => Row(manager, "readme.md").KeyDown(Key.F2)).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("mine.md")).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Enter)).Wait();
        provider.RenameAsync(readme, "theirs.md").AsTask().Wait();
        hold.SetResult();

        manager.WaitForAssertion(() => Assert.IsNull(manager.Instance.Renaming), Wait);
        CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "theirs.md" }, Names(manager));

        // Created, and deleted before the answer arrives.
        hold = provider.HoldNextResult();
        var created = manager.InvokeAsync(manager.Instance.CreateFolderAsync);
        provider.DeleteAsync(provider.Find("New folder")!.Id).AsTask().Wait();
        hold.SetResult();

        Assert.IsTrue(created.WaitAsync(Wait).Result);
        CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "theirs.md" }, Names(manager));
        Assert.IsNull(manager.Instance.Renaming, "There is nothing to rename.");
        Assert.IsEmpty(manager.FindAll(".bit-flm-rni"));
    }

    [TestMethod]
    public void AnAnswerStands_WhereTheProviderRaisesNoChanges()
    {
        var provider = Seed();
        provider.Quiet = true;
        var manager = RenderManager(provider);

        manager.InvokeAsync(() => Row(manager, "readme.md").Click()).Wait();
        manager.InvokeAsync(() => Row(manager, "readme.md").KeyDown(Key.F2)).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("mine.md")).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Enter)).Wait();

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "mine.md" }, Names(manager)), Wait);
        manager.InvokeAsync(manager.Instance.CreateFolderAsync).Wait();
        Assert.AreEqual("New folder", manager.Instance.Renaming?.Name);
    }

    [TestMethod]
    public void ANameIsCommittedOnce_AndCannotBeTypedWhileItIs()
    {
        var provider = Seed();
        var asked = new TaskCompletionSource();
        var questions = 0;
        var manager = RenderManager(provider, p => p.Add(c => c.OnBeforeOperation, async (BitFileManagerOperationEventArgs _) =>
        {
            questions++;
            await asked.Task;
        }));

        manager.InvokeAsync(() => Row(manager, "readme.md").Click()).Wait();
        manager.InvokeAsync(() => Row(manager, "readme.md").KeyDown(Key.F2)).Wait();
        Assert.IsFalse(manager.Find(".bit-flm-rni").HasAttribute("readonly"));
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("once.md")).Wait();
        Task enter = null!;
        manager.InvokeAsync(() => { enter = manager.Find(".bit-flm-rni").KeyDownAsync(Key.Enter); }).Wait();
        Assert.IsTrue(manager.Find(".bit-flm-rni").HasAttribute("readonly"));

        // The question of the app takes the focus.
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Blur()).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Enter)).Wait();
        Assert.AreEqual(1, questions);

        // The provider refuses it, and the field can be typed in again.
        provider.FailWith = (kind, _) => kind == BitFileManagerOperationKind.Rename ? new BitFileManagerException(BitFileManagerErrorKind.Denied) : null;
        manager.InvokeAsync(asked.SetResult).Wait();
        enter.WaitAsync(Wait).Wait();
        Assert.HasCount(1, manager.FindAll(".bit-flm-rnw"));
        Assert.IsFalse(manager.Find(".bit-flm-rni").HasAttribute("readonly"));

        provider.FailWith = null;
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Enter)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "once.md"), Wait);
        Assert.AreEqual(2, questions);
    }

    [TestMethod]
    public void WithoutAColumnOfTheNames_TheNameIsTypedInTheAppsOwn()
    {
        var provider = Seed();
        var columns = new[] { BitFileManagerColumn.Size, new BitFileManagerColumn { Title = "File", Template = item => b => b.AddContent(0, $"* {item.Name}") } };
        var manager = RenderManager(provider, p => p.Add(c => c.Columns, columns));

        manager.InvokeAsync(() => manager.FindAll(".bit-flm-row").Single(r => r.TextContent.Contains("readme.md")).Click()).Wait();
        manager.InvokeAsync(() => manager.FindAll(".bit-flm-row").Single(r => r.TextContent.Contains("readme.md")).KeyDown(Key.F2)).Wait();

        var input = manager.Find(".bit-flm-row .bit-flm-ccu .bit-flm-rni");
        Assert.AreEqual("readme.md", input.GetAttribute("value"));
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("guide.md")).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Enter)).Wait();

        manager.WaitForAssertion(() => Assert.IsTrue(manager.FindAll(".bit-flm-row .bit-flm-ccu").Any(c => c.TextContent == "* guide.md")), Wait);
        Assert.IsEmpty(manager.FindAll(".bit-flm-rni"));
    }

    [TestMethod]
    public void AKeyPressedInAFieldOfAColumnsTemplate_IsTheFields()
    {
        var provider = Seed();
        var columns = new[]
        {
            BitFileManagerColumn.Name,
            new BitFileManagerColumn { Title = "Tag", Template = _ => b => { b.OpenElement(0, "input"); b.AddAttribute(1, "class", "tag"); b.CloseElement(); } }
        };
        var manager = RenderManager(provider, p => p.Add(c => c.Columns, columns));
        IElement Field() => Row(manager, "readme.md").QuerySelector("input.tag")!;
        Row(manager, "readme.md").Click();

        foreach (var key in new[] { Key.Delete, Key.F2, Key.Get('x') + Key.Control, Key.Get('c') + Key.Control, Key.Backspace, Key.Enter, Key.Get('d') }) Field().KeyDown(key);

        Assert.IsEmpty(manager.FindAll(".bit-flm-dld"));
        Assert.IsNull(manager.Instance.Renaming);
        Assert.IsTrue(PasteDisabled(manager), "Nothing is cut or copied.");
        CollectionAssert.AreEqual(new[] { provider.Find("readme.md")!.Id }, manager.Instance.Selection.ToArray(), "Typing jumps to no other item.");

        // The row claims Escape wherever it is pressed in it, so it acts on it.
        Field().KeyDown(Key.Escape);
        Assert.IsEmpty(manager.Instance.Selection);

        Row(manager, "readme.md").Click();
        Row(manager, "readme.md").KeyDown(Key.Delete);
        Assert.HasCount(1, manager.FindAll(".bit-flm-dld"), "The row's own keys are heard.");
    }

    [TestMethod]
    public void TheDirectionOfTheSortByMenu_KeepsWhatIsSortedBy()
    {
        BitFileManagerSort? sort = null;
        var manager = RenderManager(Seed(), p =>
        {
            p.Add(c => c.Columns, new[] { BitFileManagerColumn.Name });
            p.Add(c => c.Sort, new BitFileManagerSort(BitFileManagerSortColumn.Size));
            p.Add(c => c.SortChanged, (BitFileManagerSort? s) => sort = s);
        });

        OpenMenu(manager, "list", -1).Wait();
        Choose(manager, "dir:desc").Wait();
        Assert.AreEqual(new BitFileManagerSort(BitFileManagerSortColumn.Size, true), sort, "A column that is not shown stays the one sorted by.");

        manager.Render(p => p.Add(c => c.Sort, BitFileManagerSort.ByKey("owner")));
        OpenMenu(manager, "list", -1).Wait();
        Choose(manager, "dir:desc").Wait();
        Assert.AreEqual(BitFileManagerSort.ByKey("owner", true), sort, "So does a key no column has.");
    }

    [TestMethod]
    public void PasteOfTheToolbarsMoreMenu_GoesIntoTheFolderShown_AndOfAFoldersMenuIntoThatFolder()
    {
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.FileManager.menuPoint", _ => true).SetResult(JsonSerializer.SerializeToElement(new double[] { 5, 5 }));
        var provider = Seed();
        provider.AddFile("Pictures/a.txt", 1);
        var manager = RenderManager(provider);

        GoTo(manager, provider.Find("Pictures")!);
        Row(manager, "a.txt").Click();
        Row(manager, "a.txt").KeyDown(Key.Get('c') + Key.Control);
        GoTo(manager, provider.Find("")!);

        Row(manager, "Documents").Click();
        manager.Find("button.bit-flm-ovf").Click();
        Choose(manager, "paste").Wait();
        manager.WaitForAssertion(() => Assert.IsNotNull(provider.Find("a.txt")), Wait);
        Assert.IsNull(provider.Find("Documents/a.txt"));

        OpenMenu(manager, "item", IndexOf(manager, "Documents")).Wait();
        Choose(manager, "paste").Wait();
        manager.WaitForAssertion(() => Assert.IsNotNull(provider.Find("Documents/a.txt")), Wait);
    }

    [TestMethod]
    public void AMenuOpenedOnOneProvidersItems_DoesNothingToAnothers()
    {
        var first = Seed();
        var second = Seed();
        var manager = RenderManager(first, p => p.Add(c => c.ConfirmDelete, false));
        Assert.AreEqual(first.Find("readme.md")!.Id, second.Find("readme.md")!.Id);

        OpenMenu(manager, "item", IndexOf(manager, "readme.md")).Wait();
        var menu = manager.FindComponent<BitMenuButton<BitMenuButtonItem>>();
        Assert.IsTrue(menu.Instance.IsOpen);

        manager.Render(p => p.Add(c => c.Provider, second));
        Assert.IsFalse(menu.Instance.IsOpen, "It closes.");
        Choose(manager, "delete").Wait();

        Assert.IsNull(manager.Instance.JobSummary);
        Assert.IsNotNull(first.Find("readme.md"));
        Assert.IsNotNull(second.Find("readme.md"));

        OpenMenu(manager, "item", IndexOf(manager, "readme.md")).Wait();
        Choose(manager, "delete").Wait();
        manager.WaitForAssertion(() => Assert.IsNull(second.Find("readme.md")), Wait);
    }

    [TestMethod]
    public void AListingThePickerLeft_DoesNotTakeThePlaceOfTheFoldersShown()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        OpenMenu(manager, "item", IndexOf(manager, "readme.md")).Wait();
        Choose(manager, "moveto").Wait();
        manager.WaitForAssertion(() => Assert.HasCount(2, manager.FindAll(".bit-flm-pko")), Wait);

        // Pictures, which has no folder in it: its listing ends without an item to stop at.
        var hold = provider.HoldNextFolders();
        manager.FindAll(".bit-flm-pko")[1].Click();
        manager.Find(".bit-flm-pkl").KeyDown(Key.Backspace);
        manager.WaitForAssertion(() => Assert.HasCount(2, manager.FindAll(".bit-flm-pko")), Wait);

        manager.InvokeAsync(hold.SetResult).Wait();
        provider.FoldersEnded.Task.WaitAsync(Wait).Wait();
        manager.InvokeAsync(() => { }).Wait();

        Assert.AreEqual("Files", manager.Find(".bit-flm-pkp").TextContent);
        Assert.HasCount(2, manager.FindAll(".bit-flm-pko"));
    }

    [TestMethod]
    public void ACutKeepsWhatAPasteDidNotMove_UntilARetryMovesIt()
    {
        var provider = Seed();
        provider.AddFile("a.txt", 1);
        var a = provider.Find("a.txt")!.Id;
        provider.FailWith = (kind, id) => kind == BitFileManagerOperationKind.Move && id == a ? new BitFileManagerException(BitFileManagerErrorKind.Unavailable) : null;
        var manager = RenderManager(provider);

        Cut(manager, "a.txt", "readme.md");
        GoTo(manager, provider.Find("Pictures")!);
        manager.Find(".bit-flm-tbr button.bit-flm-psb").Click();

        manager.WaitForAssertion(() => Assert.AreEqual("1 item moved to Pictures, 1 item failed", manager.Instance.JobSummary), Wait);
        Assert.DoesNotContain("bit-flm-cut", Row(manager, "readme.md").GetAttribute("class") ?? string.Empty);
        Assert.IsFalse(PasteDisabled(manager), "The one that failed can be pasted again.");

        provider.FailWith = null;
        manager.Find(".bit-flm-jry").Click();
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "a.txt"), Wait);
        manager.WaitForAssertion(() => Assert.IsTrue(PasteDisabled(manager), "Nothing is left of the cut."), Wait);
        Assert.DoesNotContain("bit-flm-cut", Row(manager, "a.txt").GetAttribute("class") ?? string.Empty);
    }

    [TestMethod]
    public void ACanceledPasteKeepsWhatItDidNotMove_AndWhatWasMovedAllTheSameIsDone()
    {
        var provider = Seed();
        provider.AddFile("a.txt", 1);
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p => p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r));

        Cut(manager, "a.txt", "readme.md");
        GoTo(manager, provider.Find("Pictures")!);

        var hold = provider.HoldNextResult();
        manager.Find(".bit-flm-tbr button.bit-flm-psb").Click();
        manager.WaitForAssertion(() => Assert.IsNotNull(provider.Find("Pictures/a.txt")), Wait);
        manager.Find(".bit-flm-jbc").Click();
        hold.SetResult();

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);
        CollectionAssert.AreEqual(new[] { "a.txt" }, result!.Done.Select(i => i.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "readme.md" }, result.Canceled.Select(i => i.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "a.txt", "cat.png" }, Names(manager));
        Assert.IsFalse(PasteDisabled(manager));

        manager.Find(".bit-flm-tbr button.bit-flm-psb").Click();
        manager.WaitForAssertion(() => Assert.IsNotNull(provider.Find("Pictures/readme.md")), Wait);
        manager.WaitForAssertion(() => Assert.IsTrue(PasteDisabled(manager)), Wait);
    }

    [TestMethod]
    public void KeepBothLeavesTheItemInTheWayInTheList()
    {
        var provider = Seed();
        provider.AddFile("Pictures/readme.md", 3);
        var manager = RenderManager(provider, p => p.Add(c => c.ConflictBehavior, BitFileManagerConflict.KeepBoth));

        Row(manager, "readme.md").Click();
        Row(manager, "readme.md").KeyDown(Key.Get('c') + Key.Control);
        GoTo(manager, provider.Find("Pictures")!);
        manager.Find(".bit-flm-tbr button.bit-flm-psb").Click();

        manager.WaitForAssertion(() => Assert.AreEqual("1 item copied to Pictures", manager.Instance.JobSummary), Wait);
        CollectionAssert.AreEquivalent(new[] { "cat.png", "readme (2).md", "readme.md" }, Names(manager));
    }

    [TestMethod]
    public void AListingOfTheTreeANewerOneTookThePlaceOf_LeavesTheFolderLoading()
    {
        var provider = Seed();
        var manager = RenderManager(provider);
        IElement Documents() => manager.FindAll("[role=treeitem]").Single(n => n.QuerySelector(".bit-flm-tnn")?.TextContent == "Documents");

        var first = provider.HoldNextFolders();
        Toggle(manager, "Documents");
        Assert.AreEqual("true", Documents().GetAttribute("aria-busy"));

        var second = provider.HoldNextFolders();
        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Reset(provider.Find("Documents")!.Id))).Wait();
        manager.InvokeAsync(first.SetResult).Wait();
        manager.InvokeAsync(() => { }).Wait();
        Assert.AreEqual("true", Documents().GetAttribute("aria-busy"), "The newer listing still runs.");

        manager.InvokeAsync(second.SetResult).Wait();
        manager.WaitForAssertion(() => Assert.IsNull(Documents().GetAttribute("aria-busy")), Wait);
        CollectionAssert.AreEqual(new[] { "Files", "Documents", "Reports", "Pictures" }, Folders(manager));
    }

    [TestMethod]
    public void AResetOfACollapsedFolderSaidToHaveNoFolders_LetsItBeExpandedAgain()
    {
        var provider = Seed();
        var manager = RenderManager(provider);
        IElement Pictures() => manager.FindAll("[role=treeitem]").Single(n => n.QuerySelector(".bit-flm-tnn")?.TextContent == "Pictures");
        var pictures = provider.Find("Pictures")! with { HasFolders = false };

        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Updated(pictures))).Wait();
        Assert.IsNull(Pictures().GetAttribute("aria-expanded"));

        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Reset(pictures.Id))).Wait();
        Assert.AreEqual("false", Pictures().GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void AChangeWhileAnItemIsReadAgain_StandsWhereTheReadFails()
    {
        var provider = Seed();
        var manager = RenderManager(provider);
        var readme = provider.Find("readme.md")!;

        var result = provider.HoldNextResult();
        manager.InvokeAsync(() => Row(manager, "readme.md").Click()).Wait();
        manager.InvokeAsync(() => Row(manager, "readme.md").KeyDown(Key.F2)).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("mine.md")).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Enter)).Wait();
        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Updated(readme with { Name = "older.md" }))).Wait();

        var read = provider.HoldNextItem();
        manager.InvokeAsync(result.SetResult).Wait();
        manager.WaitForAssertion(() => Assert.IsTrue(provider.ItemAsked), Wait);
        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Updated(readme with { Name = "newer.md" }))).Wait();
        manager.InvokeAsync(() => read.SetException(new InvalidOperationException())).Wait();

        manager.WaitForAssertion(() => Assert.IsNull(manager.Instance.Renaming), Wait);
        CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "newer.md" }, Names(manager));
    }

    [TestMethod]
    public void TheRootRenamed_KeepsItsNewNameOnTheWayBackToIt()
    {
        var provider = Seed();
        var manager = RenderManager(provider);
        var root = manager.Instance.Folder!;

        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Updated(root with { Name = "Store" }))).Wait();
        GoTo(manager, provider.Find("Pictures")!);
        GoTo(manager, root);

        Assert.AreEqual("Store", manager.Instance.Folder!.Name);
    }

    [TestMethod]
    public void AFolderRenamedWhileItIsListed_KeepsItsNewNameInTheTree()
    {
        var provider = Seed();
        var manager = RenderManager(provider);
        var documents = provider.Find("Documents")!;

        var hold = provider.HoldNextList();
        var navigation = manager.InvokeAsync(() => manager.Instance.NavigateAsync(documents.Id));
        manager.WaitForAssertion(() => Assert.AreEqual(documents.Id, manager.Instance.Folder?.Id), Wait);
        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Updated(documents with { Name = "Papers" }))).Wait();
        hold.SetResult();
        navigation.WaitAsync(Wait).Wait();

        CollectionAssert.Contains(Folders(manager), "Papers");
        CollectionAssert.DoesNotContain(Folders(manager), "Documents");
    }

    [TestMethod]
    public void ADeleteThatEndsAfterAnotherProviderTookOver_TouchesNothingOfTheNewOne()
    {
        var first = Seed();
        var second = Seed();
        var results = new List<BitFileManagerOperationResult>();
        var manager = RenderManager(first, p =>
        {
            p.Add(c => c.ConfirmDelete, false);
            p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => results.Add(r));
        });

        var hold = first.HoldNextDelete();
        Row(manager, "readme.md").Click();
        Row(manager, "readme.md").KeyDown(Key.Delete);
        manager.WaitForAssertion(() => Assert.IsTrue(manager.Instance.Working), Wait);

        manager.Render(p => p.Add(c => c.Provider, second));
        var said = manager.Instance.Announcement;
        manager.InvokeAsync(hold.SetResult).Wait();
        manager.InvokeAsync(() => { }).Wait();

        CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "readme.md" }, Names(manager));
        Assert.AreEqual(said, manager.Instance.Announcement);
        Assert.IsNull(manager.Instance.JobSummary);
        Assert.IsEmpty(results);
    }

    [TestMethod]
    public void ACutIsLetGoOf_BeforeTheAppHearsOfTheSelection()
    {
        // Quiet, so that the selection changes as the operation ends, not with an event of the provider's while it runs.
        var provider = Seed();
        provider.Quiet = true;
        IRenderedComponent<BitFileManager>? manager = null;
        var moving = false;
        var downloaded = false;
        manager = RenderManager(provider, p => p.Add(c => c.SelectedIdsChanged, async (IReadOnlyCollection<string>? _) =>
        {
            if (moving) downloaded = await manager!.Instance.DownloadAsync([provider.Find("Documents/notes.txt")!.Id]);
        }));

        Cut(manager, "readme.md");
        OpenMenu(manager, "tree", 1).Wait();
        moving = true;
        Choose(manager, "paste").Wait();

        manager.WaitForAssertion(() => Assert.IsNotNull(provider.Find("Documents/readme.md")), Wait);
        manager.WaitForAssertion(() => Assert.IsTrue(downloaded), Wait);
        manager.WaitForAssertion(() => Assert.IsTrue(PasteDisabled(manager), "What was moved cannot be pasted again."), Wait);
    }

    [TestMethod]
    public void TheSummaryOfACanceledOperationGoesByItself_AsAnyOtherDoes()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.ConfirmDelete, false));

        var hold = provider.HoldNextDelete();
        Row(manager, "readme.md").Click();
        Row(manager, "readme.md").KeyDown(Key.Delete);
        manager.WaitForAssertion(() => Assert.HasCount(1, manager.FindAll(".bit-flm-jbc")), Wait);
        manager.Find(".bit-flm-jbc").Click();
        manager.InvokeAsync(hold.SetResult).Wait();

        manager.WaitForAssertion(() => Assert.IsNotNull(manager.Instance.JobSummary), Wait);
        manager.WaitForAssertion(() => Assert.IsNull(manager.Instance.JobSummary), TimeSpan.FromSeconds(15));
    }

    [TestMethod]
    public void AFolderAskedForOnOneProvider_IsNotMadeOnceAnotherTookOver()
    {
        var first = Seed();
        var second = Seed();
        var asked = new TaskCompletionSource();
        var manager = RenderManager(first, p => p.Add(c => c.OnBeforeOperation, (BitFileManagerOperationEventArgs _) => asked.Task));

        var created = manager.InvokeAsync(manager.Instance.CreateFolderAsync);
        manager.Render(p => p.Add(c => c.Provider, second));
        manager.InvokeAsync(asked.SetResult).Wait();

        Assert.IsFalse(created.WaitAsync(Wait).Result);
        Assert.IsNull(first.Find("New folder"));
        Assert.IsNull(second.Find("New folder"));
    }

    [TestMethod]
    public void AFolderMadeAsAnotherProviderTakesOver_IsNotOpenedForRenamingInIt()
    {
        var first = Seed();
        var second = Seed();
        IRenderedComponent<BitFileManager>? manager = null;
        var switched = false;
        manager = RenderManager(first, p => p.Add(c => c.SelectedIdsChanged, (IReadOnlyCollection<string>? _) =>
        {
            if (switched) return;
            switched = true;
            manager!.Render(q => q.Add(c => c.Provider, second));
        }));

        manager.InvokeAsync(manager.Instance.CreateFolderAsync).WaitAsync(Wait).Wait();

        Assert.IsTrue(switched);
        Assert.IsNull(manager.Instance.Renaming);
        CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "readme.md" }, Names(manager));
    }

    [TestMethod]
    public void AMenuOfAToolbarButtonStillPlaced_DoesNotTakeThePlaceOfAMenuOpenedSince()
    {
        var point = Context.JSInterop.Setup<JsonElement>("BitBlazorUI.FileManager.menuPoint", _ => true);
        var provider = Seed();
        var manager = RenderManager(provider);

        manager.Find("button.bit-flm-ulb").Click();
        Assert.IsEmpty(manager.Instance.MenuEntries);
        OpenMenu(manager, "item", IndexOf(manager, "readme.md")).Wait();
        var entries = manager.Instance.MenuEntries.ToList();
        CollectionAssert.Contains(entries.Select(e => e.Key).ToList(), "delete");

        manager.InvokeAsync(() => point.SetResult(JsonSerializer.SerializeToElement(new double[] { 5, 5 }))).Wait();
        manager.InvokeAsync(() => { }).Wait();
        CollectionAssert.AreEqual(entries, manager.Instance.MenuEntries.ToList());
    }

    [TestMethod]
    public void ShiftAndEscapeLeavesTheNameTyped()
    {
        var manager = RenderManager(Seed());

        manager.InvokeAsync(() => Row(manager, "readme.md").Click()).Wait();
        manager.InvokeAsync(() => Row(manager, "readme.md").KeyDown(Key.F2)).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Escape + Key.Shift)).Wait();
        Assert.IsNotNull(manager.Instance.Renaming);

        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Escape)).Wait();
        Assert.IsNull(manager.Instance.Renaming);
    }

    [TestMethod]
    public void Disabled_TheDialogsOpenTakeNoAnswer()
    {
        var provider = Seed();
        provider.AddFile("Pictures/readme.md", 3);
        var manager = RenderManager(provider);

        OpenMenu(manager, "item", IndexOf(manager, "Documents")).Wait();
        Choose(manager, "moveto").Wait();
        manager.WaitForAssertion(() => Assert.HasCount(2, manager.FindAll(".bit-flm-pko")), Wait);
        manager.FindAll(".bit-flm-pko")[1].Click();
        manager.WaitForAssertion(() => Assert.AreEqual("Files / Pictures", manager.Find(".bit-flm-pkp").TextContent), Wait);

        manager.Render(p => p.Add(c => c.Disabled, true));
        Assert.AreEqual("true", manager.Find(".bit-flm-pku").GetAttribute("aria-disabled"));
        manager.Find(".bit-flm-pkl").KeyDown(Key.Backspace);
        Assert.AreEqual("Files / Pictures", manager.Find(".bit-flm-pkp").TextContent);

        manager.Render(p => p.Add(c => c.Disabled, false));
        manager.Find(".bit-flm-pkl").KeyDown(Key.Backspace);
        manager.WaitForAssertion(() => Assert.AreEqual("Files", manager.Find(".bit-flm-pkp").TextContent), Wait);

        var asking = RenderManager(provider);
        Cut(asking, "readme.md");
        GoTo(asking, provider.Find("Pictures")!);
        asking.Find(".bit-flm-tbr button.bit-flm-psb").Click();
        asking.WaitForAssertion(() => Assert.HasCount(1, asking.FindAll(".bit-flm-cfr")), Wait);

        asking.Render(p => p.Add(c => c.Disabled, true));
        foreach (var button in new[] { ".bit-flm-cfr", ".bit-flm-cfk", ".bit-flm-cfs" }) Assert.AreEqual("true", asking.Find(button).GetAttribute("aria-disabled"), button);
        Assert.IsTrue(asking.Instance.Working);
    }



    [TestMethod]
    public void AChangeWhileOneItemOfAJobTakesLong_IsDrawnBeforeTheItemIsOver()
    {
        // A job draws the changes left to it between its items: while one takes long - a large file, a slow storage - what
        // others do is still shown.
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.ConfirmDelete, false));
        var held = provider.HoldNextDelete();

        Row(manager, "readme.md").Click();
        Row(manager, "readme.md").KeyDown(Key.Delete);
        manager.WaitForAssertion(() => Assert.IsTrue(manager.Instance.Working), Wait);

        manager.InvokeAsync(async () => await provider.CreateFolderAsync(provider.RootId, "First")).Wait();
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "First"), Wait);

        // And again: the wait for the job starts over with the next change.
        manager.InvokeAsync(async () => await provider.CreateFolderAsync(provider.RootId, "Second")).Wait();
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "Second"), Wait);
        Assert.IsTrue(manager.Instance.Working, "The delete is still under way.");

        held.SetResult();
        manager.WaitForAssertion(() => Assert.IsFalse(manager.Instance.Working), Wait);
        CollectionAssert.AreEquivalent(new[] { "Documents", "First", "Pictures", "Second" }, Names(manager));
    }

    [TestMethod]
    public void AFolderGoneWhileAJobRuns_DoesNotSendAnotherProviderToTheFolderItWasIn()
    {
        // What a change leaves to do - here, leaving the folder shown, which went - is done at once, and is of its provider:
        // another one taking its place while the job still runs stays in the same folder of its own, which it still has.
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.ConfirmDelete, false));
        manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Documents")!.Id)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "notes.txt"), Wait);

        var held = provider.HoldNextDelete();
        Row(manager, "notes.txt").Click();
        Row(manager, "notes.txt").KeyDown(Key.Delete);
        manager.WaitForAssertion(() => Assert.IsTrue(manager.Instance.Working), Wait);

        var other = Seed();
        manager.InvokeAsync(() => provider.Raise(BitFileManagerChange.Deleted(provider.Find("Documents")!.Id, provider.RootId))).Wait();
        manager.WaitForAssertion(() => Assert.AreEqual(provider.RootId, manager.Instance.Folder?.Id), Wait);
        Assert.IsTrue(manager.Instance.Working, "The folder was left without waiting for the job.");

        manager.Render(p => p.Add(c => c.Provider, other));
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "readme.md" }, Names(manager)), Wait);
        manager.InvokeAsync(() => manager.Instance.NavigateAsync(other.Find("Documents")!.Id)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Reports", "notes.txt" }, Names(manager)), Wait);

        manager.InvokeAsync(async () => await other.CreateFolderAsync(other.Find("Documents")!.Id, "Later")).Wait();
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Later", "Reports", "notes.txt" }, Names(manager)), Wait);
        Assert.AreEqual("Documents", manager.Instance.Folder?.Name, "The other provider was sent out of a folder it still has.");
        held.SetResult();
    }



    // The in-memory provider, whose answers are held back once they are made: what it reads or does is of the moment it was
    // asked, and arrives when the test says so. It ignores the token meanwhile, as a provider may.
    private sealed class HeldProvider : BitFileManagerMemoryProvider
    {
        private TaskCompletionSource? _list;
        private TaskCompletionSource? _folders;
        private TaskCompletionSource? _result;
        private TaskCompletionSource? _delete;
        private TaskCompletionSource? _item;

        public List<string> Lists { get; } = [];

        public List<string> FolderLists { get; } = [];

        public TaskCompletionSource FoldersEnded { get; } = new();

        public bool Quiet { get; set; }

        public override BitFileManagerCapabilities Capabilities => Quiet ? base.Capabilities & ~BitFileManagerCapabilities.Changes : base.Capabilities;

        public TaskCompletionSource HoldNextList() => _list = new();

        public TaskCompletionSource HoldNextFolders() => _folders = new();

        public TaskCompletionSource HoldNextResult() => _result = new();

        public TaskCompletionSource HoldNextDelete() => _delete = new();

        public TaskCompletionSource HoldNextItem() => _item = new();

        // Whether the item held by HoldNextItem has been asked for.
        public bool ItemAsked { get; private set; }

        public void Raise(BitFileManagerChange change) => OnChanged(change);

        public override async IAsyncEnumerable<BitFileManagerItem> ListAsync(string folderId, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Lists.Add(folderId);
            var hold = Interlocked.Exchange(ref _list, null);
            var items = new List<BitFileManagerItem>();
            await foreach (var item in base.ListAsync(folderId, CancellationToken.None)) items.Add(item);
            if (hold is not null) await hold.Task;
            foreach (var item in items) yield return item;
        }

        public override async IAsyncEnumerable<BitFileManagerItem> ListFoldersAsync(string folderId, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            FolderLists.Add(folderId);
            var hold = Interlocked.Exchange(ref _folders, null);
            var items = new List<BitFileManagerItem>();
            await foreach (var item in base.ListFoldersAsync(folderId, CancellationToken.None)) items.Add(item);
            if (hold is not null) await hold.Task;
            foreach (var item in items) yield return item;
            if (hold is not null) FoldersEnded.TrySetResult();
        }

        public override async ValueTask DeleteAsync(string id, CancellationToken cancellationToken = default)
        {
            var hold = Interlocked.Exchange(ref _delete, null);
            await base.DeleteAsync(id, cancellationToken);
            if (hold is not null) await hold.Task;
        }

        public override async ValueTask<BitFileManagerItem?> GetItemAsync(string id, CancellationToken cancellationToken = default)
        {
            var hold = Interlocked.Exchange(ref _item, null);
            if (hold is not null)
            {
                ItemAsked = true;
                await hold.Task;
            }

            return await base.GetItemAsync(id, cancellationToken);
        }

        public override ValueTask<BitFileManagerItem> RenameAsync(string id, string name, CancellationToken cancellationToken = default) =>
            HeldAsync(base.RenameAsync(id, name, cancellationToken));

        public override ValueTask<BitFileManagerItem> CreateFolderAsync(string parentId, string name, CancellationToken cancellationToken = default) =>
            HeldAsync(base.CreateFolderAsync(parentId, name, cancellationToken));

        public override ValueTask<BitFileManagerItem> MoveAsync(string id, string folderId, BitFileManagerConflict conflict, BitFileManagerItem? existing = null, CancellationToken cancellationToken = default) =>
            HeldAsync(base.MoveAsync(id, folderId, conflict, existing, cancellationToken));

        private async ValueTask<BitFileManagerItem> HeldAsync(ValueTask<BitFileManagerItem> call)
        {
            var hold = Interlocked.Exchange(ref _result, null);
            var result = await call;
            if (hold is not null) await hold.Task;
            return result;
        }
    }
}
