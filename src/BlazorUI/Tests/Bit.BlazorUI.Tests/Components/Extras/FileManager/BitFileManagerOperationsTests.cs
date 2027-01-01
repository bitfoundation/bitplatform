using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FileManager;

/// <summary>
/// BitFileManager's operations (BL-56 stage 4) over the in-memory provider: the toolbar's actions and what offers them,
/// renaming and new folders, deleting with and without asking, cutting, copying and pasting, Move to and Copy to, conflicts,
/// the jobs in the status bar, the context menu, the app's commands, OnBeforeOperation and OnOperationCompleted, and the
/// provider's changes.
/// </summary>
[TestClass]
public class BitFileManagerOperationsTests : BunitTestContext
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
        provider.AddFile("readme.md", 7, When);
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
        manager.FindAll(".bit-flm-row").Single(r => r.QuerySelector(".bit-flm-nam")?.TextContent == name);

    private static IElement Node(IRenderedComponent<BitFileManager> manager, string name) =>
        manager.FindAll("[role=treeitem]").Single(n => n.QuerySelector(".bit-flm-tnn")?.TextContent == name);

    private static int IndexOf(IRenderedComponent<BitFileManager> manager, string name) =>
        int.Parse(Row(manager, name).GetAttribute("data-bit-vir-index")!, System.Globalization.CultureInfo.InvariantCulture);

    private static bool IsDisabled(IElement button) => button.HasAttribute("disabled") || button.GetAttribute("aria-disabled") == "true";

    private static IElement Button(IRenderedComponent<BitFileManager> manager, string cls) => manager.Find($".bit-flm-tbr button.{cls}, .bit-flm-tbr .{cls} button, .bit-flm-tbr .{cls}");

    private static List<string> Keys(IRenderedComponent<BitFileManager> manager) => manager.Instance.MenuEntries.Select(e => e.Key).ToList();

    private static Task OpenMenu(IRenderedComponent<BitFileManager> manager, string area, int index) =>
        manager.InvokeAsync(() => manager.Instance._ContextMenu(area, index, 10, 10));

    private static Task Choose(IRenderedComponent<BitFileManager> manager, string key) =>
        manager.InvokeAsync(() => manager.Instance.ChooseMenuItemAsync(key));

    private static void Eventually(Func<bool> condition)
    {
        var until = DateTime.UtcNow + Wait;
        while (condition() is false && DateTime.UtcNow < until) System.Threading.Thread.Sleep(20);
    }



    [TestMethod]
    public void TheToolbarShowsTheActionsTheProviderOffers_DisabledUntilTheyApply()
    {
        var manager = RenderManager(Seed());

        Assert.IsFalse(IsDisabled(Button(manager, "bit-flm-nfb")), "A folder can be created in the folder shown.");
        foreach (var cls in new[] { "bit-flm-cub", "bit-flm-cpb", "bit-flm-psb", "bit-flm-rnb", "bit-flm-dlb" })
        {
            Assert.IsTrue(IsDisabled(Button(manager, cls)), $"{cls} has nothing to act on.");
        }

        Row(manager, "readme.md").Click();

        foreach (var cls in new[] { "bit-flm-cub", "bit-flm-cpb", "bit-flm-rnb", "bit-flm-dlb" })
        {
            Assert.IsFalse(IsDisabled(Button(manager, cls)), $"{cls} acts on the selection.");
        }
        Assert.IsTrue(IsDisabled(Button(manager, "bit-flm-psb")), "Nothing is cut or copied.");
        Assert.AreEqual("Control+X", Button(manager, "bit-flm-cub").GetAttribute("aria-keyshortcuts"));
    }

    [TestMethod]
    public void WhatTheAppOrTheProviderDoesNotOfferIsNotShown()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.Actions, BitFileManagerActions.Rename));

        Assert.HasCount(1, manager.FindAll(".bit-flm-rnb"));
        Assert.IsEmpty(manager.FindAll(".bit-flm-nfb"));
        Assert.IsEmpty(manager.FindAll(".bit-flm-dlb"));
        Assert.IsEmpty(manager.FindAll(".bit-flm-cub"));

        var reader = RenderManager(new ReadOnlyProvider());
        Assert.IsEmpty(reader.FindAll(".bit-flm-top"), "A provider that only reads offers nothing to do.");
        Assert.IsEmpty(reader.FindAll(".bit-flm-ovf"));
    }

    [TestMethod]
    public void AnItemTheUserMayNotChangeIsNotOfferedForIt()
    {
        var provider = Seed();
        provider.SetReadOnly(provider.Find("readme.md")!.Id);
        var manager = RenderManager(provider);

        Row(manager, "readme.md").Click();

        Assert.IsTrue(IsDisabled(Button(manager, "bit-flm-rnb")));
        Assert.IsTrue(IsDisabled(Button(manager, "bit-flm-dlb")));
        Assert.IsFalse(IsDisabled(Button(manager, "bit-flm-cpb")), "A read-only file can still be copied.");
    }

    [TestMethod]
    public void F2RenamesInPlace_AndEnterAsksTheProvider()
    {
        var provider = Seed();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p => p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r));

        manager.InvokeAsync(() => Row(manager, "readme.md").Click()).Wait();
        manager.InvokeAsync(() => Row(manager, "readme.md").KeyDown(Key.F2)).Wait();

        var input = manager.Find(".bit-flm-rni");
        Assert.AreEqual("readme.md", input.GetAttribute("value"));
        Assert.AreEqual("Rename", input.GetAttribute("aria-label"));
        Assert.AreEqual("claim", input.GetAttribute("data-bit-esc"), "Escape gives up the name typed.");
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.FileManager.editName"));
        Assert.AreEqual(6, Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.FileManager.editName").Arguments[1], "The name is selected up to its extension.");

        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("guide.md")).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Enter)).Wait();

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "guide.md" }, Names(manager)), Wait);
        Assert.IsEmpty(manager.FindAll(".bit-flm-rni"));
        Assert.IsNotNull(provider.Find("guide.md"));
        Assert.AreEqual(BitFileManagerOperationKind.Rename, result!.Operation);
        Assert.AreEqual("guide.md", result.Done.Single().Name);
        CollectionAssert.AreEqual(new[] { provider.Find("guide.md")!.Id }, manager.Instance.Selection.ToArray(), "The item keeps its id, and its selection.");
    }

    [TestMethod]
    public void WhatIsWrongWithANameShowsAsItIsTyped_AndEnterWaitsForANameThatCanBeUsed()
    {
        var manager = RenderManager(Seed());

        manager.InvokeAsync(() => Row(manager, "readme.md").Click()).Wait();
        manager.InvokeAsync(() => Row(manager, "readme.md").KeyDown(Key.F2)).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("a/b")).Wait();
        Assert.AreEqual("true", manager.Find(".bit-flm-rni").GetAttribute("aria-invalid"));
        Assert.AreEqual("A name can't hold / or \\.", manager.Find(".bit-flm-rnw").TextContent);
        Assert.AreEqual(manager.Find(".bit-flm-rnw").Id, manager.Find(".bit-flm-rni").GetAttribute("aria-describedby"));

        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Enter)).Wait();
        Assert.HasCount(1, manager.FindAll(".bit-flm-rni"), "A name that cannot be used keeps the field open.");

        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("PICTURES")).Wait();
        Assert.AreEqual("There's already an item named Pictures here.", manager.Find(".bit-flm-rnw").TextContent);

        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input(" ")).Wait();
        Assert.AreEqual("Type a name.", manager.Find(".bit-flm-rnw").TextContent);

        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("notes.md")).Wait();
        Assert.IsEmpty(manager.FindAll(".bit-flm-rnw"));
        Assert.IsNull(manager.Find(".bit-flm-rni").GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void EscapeGivesUpTheName_AndLeavingTheFieldKeepsIt()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        manager.InvokeAsync(() => Row(manager, "readme.md").Click()).Wait();
        manager.InvokeAsync(() => Row(manager, "readme.md").KeyDown(Key.F2)).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("other.md")).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Escape)).Wait();

        Assert.IsEmpty(manager.FindAll(".bit-flm-rni"));
        Assert.IsNotNull(provider.Find("readme.md"));

        manager.InvokeAsync(() => Row(manager, "readme.md").KeyDown(Key.F2)).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("kept.md")).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Blur()).Wait();

        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "kept.md"), Wait);
        Assert.IsNotNull(provider.Find("kept.md"));
    }

    [TestMethod]
    public void TheProvidersRefusalShowsInTheFieldsPlace()
    {
        var provider = Seed();
        provider.FailWith = (kind, _) => kind == BitFileManagerOperationKind.Rename ? new BitFileManagerException(BitFileManagerErrorKind.Denied) : null;
        BitFileManagerErrorEventArgs? error = null;
        var manager = RenderManager(provider, p => p.Add(c => c.OnError, (BitFileManagerErrorEventArgs e) => error = e));

        manager.InvokeAsync(() => Row(manager, "readme.md").Click()).Wait();
        manager.InvokeAsync(() => Row(manager, "readme.md").KeyDown(Key.F2)).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("other.md")).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Enter)).Wait();

        manager.WaitForAssertion(() => Assert.AreEqual("You don't have permission to do that.", manager.Find(".bit-flm-rnw").TextContent), Wait);
        Assert.HasCount(1, manager.FindAll(".bit-flm-rni"), "The field stays open after Enter.");
        Assert.AreEqual(BitFileManagerOperationKind.Rename, error!.Operation);
        Assert.IsNotNull(provider.Find("readme.md"));
    }

    [TestMethod]
    public void NewFolderCreatesAFolderNamedNewFolder_SelectsItAndOpensItForRenaming()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        manager.InvokeAsync(() => Button(manager, "bit-flm-nfb").Click()).Wait();

        manager.WaitForAssertion(() => Assert.AreEqual("New folder", manager.Instance.Renaming?.Name), Wait);
        Assert.IsNotNull(provider.Find("New folder"));
        CollectionAssert.AreEqual(new[] { provider.Find("New folder")!.Id }, manager.Instance.Selection.ToArray());
        Assert.AreEqual("New folder", manager.Find(".bit-flm-rni").GetAttribute("value"));
        Assert.AreEqual(-1, Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.FileManager.editName").Arguments[1], "A folder's whole name is selected.");

        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Escape)).Wait();
        Assert.IsTrue(manager.InvokeAsync(() => manager.Instance.CreateFolderAsync()).Result);

        manager.WaitForAssertion(() => Assert.IsNotNull(provider.Find("New folder (2)")), Wait);
    }

    [TestMethod]
    public void DeleteAsksFirst_AndDeletesOnceTheUserSaysSo()
    {
        var provider = Seed();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p => p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r));

        Row(manager, "readme.md").Click();
        Row(manager, "readme.md").KeyDown(Key.Delete);

        var dialog = manager.Find(".bit-flm-dld");
        StringAssert.Contains(dialog.TextContent, "Delete readme.md?");
        StringAssert.Contains(dialog.TextContent, "This can't be undone.");
        Assert.IsNotNull(provider.Find("readme.md"), "Nothing is deleted before the user says so.");

        manager.Find(".bit-flm-dld .bit-dlg-okb").Click();

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Documents", "Pictures" }, Names(manager)), Wait);
        Assert.IsNull(provider.Find("readme.md"));
        Assert.IsEmpty(manager.FindAll(".bit-flm-dld"));
        Assert.AreEqual("1 item deleted", manager.Instance.JobSummary);
        StringAssert.Contains(manager.Find(".bit-flm-sts").TextContent, "1 item deleted");
        Assert.AreEqual(BitFileManagerOperationKind.Delete, result!.Operation);
        Assert.AreEqual("readme.md", result.Done.Single().Name);
        Assert.AreEqual(provider.RootId, result.FolderId);
    }

    [TestMethod]
    public void CancelInTheDeleteDialogDeletesNothing()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        Row(manager, "readme.md").Click();
        Button(manager, "bit-flm-dlb").Click();
        manager.Find(".bit-flm-dld .bit-dlg-cnb").Click();

        Assert.IsEmpty(manager.FindAll(".bit-flm-dld"));
        Assert.IsNotNull(provider.Find("readme.md"));
    }

    [TestMethod]
    public void ConfirmDeleteOff_OrAProviderWithATrash_DeletesWithoutAsking()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.ConfirmDelete, false));

        Row(manager, "readme.md").Click();
        Row(manager, "readme.md").KeyDown(Key.Delete);

        Assert.IsEmpty(manager.FindAll(".bit-flm-dld"));
        manager.WaitForAssertion(() => Assert.IsNull(provider.Find("readme.md")), Wait);

        var trash = new TrashProvider();
        trash.AddFile("draft.txt", 3, When);
        var bin = RenderManager(trash);

        Row(bin, "draft.txt").Click();
        Assert.AreEqual("Move to trash", Button(bin, "bit-flm-dlb").GetAttribute("aria-label"));
        Row(bin, "draft.txt").KeyDown(Key.Delete);

        Assert.IsEmpty(bin.FindAll(".bit-flm-dld"));
        bin.WaitForAssertion(() => Assert.AreEqual("1 item moved to trash", bin.Instance.JobSummary), Wait);
    }

    [TestMethod]
    public void CutDimsTheItems_AndPasteMovesThemIntoTheFolderShown()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        Row(manager, "readme.md").Click();
        Row(manager, "readme.md").KeyDown(Key.Get('x') + Key.Control);

        StringAssert.Contains(Row(manager, "readme.md").GetAttribute("class"), "bit-flm-cut");
        Assert.AreEqual("readme.md cut", manager.Instance.Announcement);

        manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Documents")!.Id)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "notes.txt"), Wait);

        Row(manager, "notes.txt").KeyDown(Key.Get('v') + Key.Control);

        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "readme.md"), Wait);
        Assert.IsNotNull(provider.Find("Documents/readme.md"));
        Assert.IsNull(provider.Find("readme.md"));
        Assert.AreEqual("1 item moved to Documents", manager.Instance.JobSummary);
        Assert.DoesNotContain("bit-flm-cut", Row(manager, "readme.md").GetAttribute("class") ?? string.Empty, "A cut is let go of once it is pasted.");
        Assert.IsTrue(IsDisabled(Button(manager, "bit-flm-psb")));
    }

    [TestMethod]
    public void CopyAndPasteCopiesTheItems_AndKeepsThemForAnotherPaste()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        Row(manager, "readme.md").Click();
        Row(manager, "readme.md").KeyDown(Key.Get('c') + Key.Control);
        Assert.AreEqual("readme.md copied", manager.Instance.Announcement);

        manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Pictures")!.Id)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "cat.png"), Wait);

        Button(manager, "bit-flm-psb").Click();

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "cat.png", "readme.md" }, Names(manager)), Wait);
        Assert.IsNotNull(provider.Find("readme.md"), "The original stays.");
        Assert.IsNotNull(provider.Find("Pictures/readme.md"));
        Assert.IsFalse(IsDisabled(Button(manager, "bit-flm-psb")), "A copy can be pasted again.");
    }

    [TestMethod]
    public void AFolderCannotGoIntoItself_WhichFailsWithoutAskingTheProvider_AndRetryIsOffered()
    {
        var provider = Seed();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p => p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r));

        Row(manager, "Documents").Click();
        Row(manager, "Documents").KeyDown(Key.Get('x') + Key.Control);

        manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Documents/Reports")!.Id)).Wait();
        manager.WaitForAssertion(() => Assert.AreEqual("Reports", manager.Instance.Folder?.Name), Wait);

        manager.InvokeAsync(() => manager.Instance._ContextMenu("list", -1, 5, 5)).Wait();
        Choose(manager, "paste").Wait();

        manager.WaitForAssertion(() => Assert.AreEqual("0 items moved to Reports, 1 item failed", manager.Instance.JobSummary), Wait);
        Assert.AreEqual(BitFileManagerErrorKind.InvalidTarget, ((BitFileManagerException)result!.Failed.Single().Exception).Kind);
        Assert.AreEqual("The items can't go there.", manager.Find(".bit-flm-jfm").TextContent);
        Assert.AreEqual("Documents", manager.Find(".bit-flm-jfn").TextContent);
        Assert.HasCount(1, manager.FindAll(".bit-flm-jry"), "Retry is offered for the items it failed for.");
        Assert.IsNotNull(provider.Find("Documents/Reports"), "Nothing moved.");
    }

    [TestMethod]
    public void AConflictAsksTheUser_AndKeepBothKeepsTheItemInTheWay()
    {
        var provider = Seed();
        provider.AddFile("Documents/readme.md", 3, When);
        var manager = RenderManager(provider);

        Row(manager, "readme.md").Click();
        Row(manager, "readme.md").KeyDown(Key.Get('c') + Key.Control);
        manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Documents")!.Id)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "notes.txt"), Wait);

        Row(manager, "notes.txt").KeyDown(Key.Get('v') + Key.Control);

        manager.WaitForAssertion(() => Assert.HasCount(1, manager.FindAll(".bit-flm-cfd")), Wait);
        StringAssert.Contains(manager.Find(".bit-flm-cfd").TextContent, "Documents already has an item named readme.md.");
        Assert.IsEmpty(manager.FindAll(".bit-flm-cfn"), "No item is left to answer for.");
        Assert.IsTrue(manager.Instance.Working);

        manager.Find(".bit-flm-cfk").Click();

        manager.WaitForAssertion(() => Assert.AreEqual("1 item copied to Documents", manager.Instance.JobSummary), Wait);
        Assert.IsEmpty(manager.FindAll(".bit-flm-cfd"));
        Assert.IsNotNull(provider.Find("Documents/readme.md"));
        Assert.IsNotNull(provider.Find("Documents/readme (2).md"));
    }

    [TestMethod]
    public void AChangeWhileAConflictIsAsked_IsDrawnWithoutWaitingForTheJob()
    {
        // A job leaves the changes raised while it runs to its own drawing of the list - but not while it waits for the
        // user's answer, which can be a long time.
        var provider = Seed();
        provider.AddFile("Documents/readme.md", 3, When);
        var manager = RenderManager(provider);

        Row(manager, "readme.md").Click();
        Row(manager, "readme.md").KeyDown(Key.Get('c') + Key.Control);
        manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Documents")!.Id)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "notes.txt"), Wait);

        Row(manager, "notes.txt").KeyDown(Key.Get('v') + Key.Control);
        manager.WaitForAssertion(() => Assert.HasCount(1, manager.FindAll(".bit-flm-cfd")), Wait);

        manager.InvokeAsync(async () => await provider.CreateFolderAsync(provider.Find("Documents")!.Id, "Later")).Wait();

        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "Later"), Wait);
        Assert.IsTrue(manager.Instance.Working, "The job still waits for the answer.");
    }

    [TestMethod]
    public void ADeleteOfManyItems_DrawsTheListAsItGoes_NotOncePerItem()
    {
        // Each delete raises a change of the provider's, which the job applies with the rest when it next draws the list,
        // rather than build and draw the rows once per item.
        var provider = new BitFileManagerMemoryProvider();
        for (var i = 1; i <= 200; i++) provider.AddFile(FormattableString.Invariant($"file-{i:000}.txt"), i, When);
        var manager = RenderManager(provider, p => p.Add(c => c.ConfirmDelete, false));

        Row(manager, "file-001.txt").Click();
        Row(manager, "file-001.txt").KeyDown(Key.Get('a') + Key.Control);
        var renders = manager.RenderCount;
        Row(manager, "file-001.txt").KeyDown(Key.Delete);

        manager.WaitForAssertion(() => Assert.AreEqual("200 items deleted", manager.Instance.JobSummary), Wait);
        Assert.IsEmpty(manager.FindAll(".bit-flm-row"));
        Assert.IsLessThan(40, manager.RenderCount - renders, $"The file manager drew {manager.RenderCount - renders} times for 200 deletes.");
    }

    [TestMethod]
    public void AnItemAddedAfterTheNamesWereRanked_TakesItsPlaceInEverySort()
    {
        // The rows' places in name order are kept between sorts; a row of a new item - created, or renamed into a new
        // instance - ranks them all again. The provider lists report10 before report2, which the ranking sorts.
        var provider = Seed();
        provider.AddFile("Documents/report10.pdf", 10, When);
        provider.AddFile("Documents/report2.pdf", 2, When);
        var manager = RenderManager(provider);
        manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Documents")!.Id)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Reports", "notes.txt", "report2.pdf", "report10.pdf" }, Names(manager)), Wait);

        manager.Find(".bit-flm-hdr .bit-flm-cnm .bit-flm-srt").Click();
        CollectionAssert.AreEqual(new[] { "Reports", "report10.pdf", "report2.pdf", "notes.txt" }, Names(manager));

        manager.InvokeAsync(async () => await provider.CreateFolderAsync(provider.Find("Documents")!.Id, "Archive")).Wait();
        manager.InvokeAsync(async () => await provider.RenameAsync(provider.Find("Documents/notes.txt")!.Id, "report3.pdf")).Wait();

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Reports", "Archive", "report10.pdf", "report3.pdf", "report2.pdf" }, Names(manager)), Wait);

        manager.Find(".bit-flm-hdr .bit-flm-cnm .bit-flm-srt").Click();
        CollectionAssert.AreEqual(new[] { "Archive", "Reports", "report2.pdf", "report3.pdf", "report10.pdf" }, Names(manager));

        // By size: report3 is the 12 bytes notes.txt was; the folders, which have none, by their names.
        manager.Find(".bit-flm-hdr .bit-flm-csz .bit-flm-srt").Click();
        CollectionAssert.AreEqual(new[] { "Archive", "Reports", "report2.pdf", "report10.pdf", "report3.pdf" }, Names(manager));
    }

    [TestMethod]
    public void TheAnswerToAConflictCanBeGivenForTheNextOnes_AndClosingTheDialogCancels()
    {
        var provider = Seed();
        provider.AddFile("Pictures/a.txt", 1, When);
        provider.AddFile("Pictures/b.txt", 1, When);
        provider.AddFile("Pictures/c.txt", 1, When);
        provider.AddFile("a.txt", 2, When);
        provider.AddFile("b.txt", 2, When);
        provider.AddFile("c.txt", 2, When);
        var manager = RenderManager(provider);

        Row(manager, "a.txt").Click();
        Row(manager, "b.txt").Click(new MouseEventArgs { CtrlKey = true });
        Row(manager, "b.txt").KeyDown(Key.Get('c') + Key.Control);

        manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Pictures")!.Id)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "cat.png"), Wait);
        Button(manager, "bit-flm-psb").Click();

        manager.WaitForAssertion(() => Assert.HasCount(1, manager.FindAll(".bit-flm-cfd")), Wait);
        StringAssert.Contains(manager.Find(".bit-flm-cfn").TextContent, "Do this for the next conflict");
        manager.Find(".bit-flm-cfn input").Click();
        manager.Find(".bit-flm-cfs").Click();

        manager.WaitForAssertion(() => Assert.AreEqual("0 items copied to Pictures, 2 items skipped", manager.Instance.JobSummary), Wait);

        // Another paste, whose dialog is closed: the job is canceled.
        manager.InvokeAsync(() => manager.Instance.NavigateAsync(null)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "c.txt"), Wait);
        Row(manager, "c.txt").Click();
        Row(manager, "c.txt").KeyDown(Key.Get('c') + Key.Control);
        manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Pictures")!.Id)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "cat.png"), Wait);
        Button(manager, "bit-flm-psb").Click();

        manager.WaitForAssertion(() => Assert.HasCount(1, manager.FindAll(".bit-flm-cfd")), Wait);
        manager.Find(".bit-flm-cfd .bit-dlg-cls").Click();

        manager.WaitForAssertion(() => Assert.AreEqual("0 items copied to Pictures, canceled", manager.Instance.JobSummary), Wait);
    }

    [TestMethod]
    public void ConflictBehaviorAnswersWithoutAsking()
    {
        var provider = Seed();
        provider.AddFile("Documents/readme.md", 3, When);
        var manager = RenderManager(provider, p => p.Add(c => c.ConflictBehavior, BitFileManagerConflict.Replace));

        Row(manager, "readme.md").Click();
        manager.InvokeAsync(() => manager.Instance._ContextMenu("item", IndexOf(manager, "readme.md"), 5, 5)).Wait();
        Choose(manager, "cut").Wait();
        manager.InvokeAsync(() => manager.Instance._ContextMenu("item", IndexOf(manager, "Documents"), 5, 5)).Wait();
        Choose(manager, "paste").Wait();

        manager.WaitForAssertion(() => Assert.AreEqual("1 item moved to Documents", manager.Instance.JobSummary), Wait);
        Assert.IsEmpty(manager.FindAll(".bit-flm-cfd"));
        Assert.AreEqual(7, provider.Find("Documents/readme.md")!.Size, "The moved file took the place of the one in the way.");
        CollectionAssert.DoesNotContain(Names(manager), "readme.md");
    }

    [TestMethod]
    public void AJobShowsItsProgressAndCancel_AndSaysWhatItDid()
    {
        var provider = Seed();
        provider.AddFile("one.txt", 1, When);
        provider.AddFile("two.txt", 1, When);
        provider.AddFile("three.txt", 1, When);
        var manager = RenderManager(provider, p => p.Add(c => c.ConfirmDelete, false));

        Row(manager, "one.txt").Click();
        Row(manager, "two.txt").Click(new MouseEventArgs { CtrlKey = true });
        Row(manager, "three.txt").Click(new MouseEventArgs { CtrlKey = true });
        provider.Latency = TimeSpan.FromMilliseconds(300);

        Row(manager, "three.txt").KeyDown(Key.Delete);

        manager.WaitForAssertion(() => Assert.HasCount(1, manager.FindAll(".bit-flm-jpb")), Wait);
        var bar = manager.Find(".bit-flm-jpb");
        Assert.AreEqual("progressbar", bar.GetAttribute("role"));
        Assert.AreEqual("3", bar.GetAttribute("aria-valuemax"));
        StringAssert.StartsWith(manager.Find(".bit-flm-job .bit-flm-jbt").TextContent, "Deleting 1 of 3");

        manager.Find(".bit-flm-jbc").Click();

        manager.WaitForAssertion(() => StringAssert.EndsWith(manager.Instance.JobSummary ?? string.Empty, "canceled"), Wait);
        Assert.IsTrue(manager.Instance.JobSummary!.StartsWith("1 item deleted") || manager.Instance.JobSummary.StartsWith("0 items deleted"), manager.Instance.JobSummary);
        Assert.HasCount(1, manager.FindAll(".bit-flm-jbd"), "What it did stays until it is dismissed, or for a few seconds.");
        manager.Find(".bit-flm-jbd").Click();
        Assert.IsEmpty(manager.FindAll(".bit-flm-job"));
    }

    [TestMethod]
    public void TheContextMenuOfAnItemSelectsItFirst_AndOffersWhatCanBeDoneWithIt()
    {
        var manager = RenderManager(Seed());

        OpenMenu(manager, "item", IndexOf(manager, "readme.md")).Wait();

        CollectionAssert.AreEqual(new[] { "open", "download", "cut", "copy", "rename", "delete", "moveto", "copyto", "properties" }, Keys(manager));
        Assert.AreEqual("true", Row(manager, "readme.md").GetAttribute("aria-selected"));
        Assert.IsTrue(manager.Instance.MenuEntries.All(e => e.Disabled is false));

        // Drawn as the menu of a menu button opened at the point.
        manager.WaitForAssertion(() => CollectionAssert.Contains(manager.FindAll("[role=menuitem]").Select(m => m.TextContent.Trim()).ToList(), "Rename"), Wait);
        manager.FindAll("[role=menuitem]").Single(m => m.TextContent.Trim() == "Rename").Click();

        manager.WaitForAssertion(() => Assert.AreEqual("readme.md", manager.Instance.Renaming?.Name), Wait);
    }

    [TestMethod]
    public void TheContextMenuOfMoreThanOneItem_HasNoOpenOrRename()
    {
        var manager = RenderManager(Seed());

        Row(manager, "Pictures").Click();
        Row(manager, "readme.md").Click(new MouseEventArgs { CtrlKey = true });
        OpenMenu(manager, "item", IndexOf(manager, "readme.md")).Wait();

        CollectionAssert.AreEqual(new[] { "cut", "copy", "rename", "delete", "moveto", "copyto" }, Keys(manager));
        Assert.IsTrue(manager.Instance.MenuEntries.Single(e => e.Key == "rename").Disabled, "One item is renamed at a time.");
        Assert.HasCount(2, manager.Instance.Selection, "Right-clicking a selected item keeps the selection.");
    }

    [TestMethod]
    public void TheContextMenuOfTheEmptySpace_LetsGoOfTheSelection_AndSortsAndSwitchesTheView()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.View, BitFileManagerView.Tiles).Add(c => c.ViewChanged, (BitFileManagerView _) => { }));

        manager.Find(".bit-flm-til").Click();
        OpenMenu(manager, "list", -1).Wait();

        CollectionAssert.AreEqual(new[] { "newfolder", "upload:files", "upload:folder", "refresh", "view", "sort" }, Keys(manager));
        Assert.IsEmpty(manager.Instance.Selection);

        // Tiles have no column headers: the Sort by menu sorts them.
        Choose(manager, "dir:desc").Wait();
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Pictures", "Documents", "readme.md" }, manager.FindAll(".bit-flm-til").Select(t => t.GetAttribute("aria-label")).ToList()), Wait);

        OpenMenu(manager, "list", -1).Wait();
        Choose(manager, "sort:3").Wait();
        Choose(manager, "view:details").Wait();

        manager.WaitForAssertion(() => Assert.AreEqual("descending", manager.Find(".bit-flm-hdr .bit-flm-csz").GetAttribute("aria-sort")), Wait);
    }

    [TestMethod]
    public void TheContextMenuOfAFolderOfTheTree_CreatesAFolderInIt_AndPastesIntoIt()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        var row = int.Parse(Node(manager, "Pictures").GetAttribute("data-bit-flm-tix")!, System.Globalization.CultureInfo.InvariantCulture);
        OpenMenu(manager, "tree", row).Wait();

        CollectionAssert.AreEqual(new[] { "open", "newfolder", "upload:files", "upload:folder", "cut", "copy", "rename", "delete", "moveto", "copyto" }, Keys(manager));

        Choose(manager, "newfolder").Wait();

        manager.WaitForAssertion(() => Assert.IsNotNull(provider.Find("Pictures/New folder")), Wait);
        manager.WaitForAssertion(() => Assert.HasCount(1, manager.FindAll(".bit-flm-tni .bit-flm-rni")), Wait);
        Assert.AreEqual("New folder", manager.Instance.Renaming?.Name);
    }

    [TestMethod]
    public void TheTreesKeysRename_Delete_AndCopyAFolder()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        manager.InvokeAsync(() => Node(manager, "Pictures").KeyDown(Key.F2)).Wait();
        Assert.HasCount(1, manager.FindAll(".bit-flm-tni .bit-flm-rni"));
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("Photos")).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Enter)).Wait();

        manager.WaitForAssertion(() => Assert.IsNotNull(Node(manager, "Photos")), Wait);
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "Photos"), Wait);
        Assert.IsNotNull(provider.Find("Photos"));

        manager.InvokeAsync(() => Node(manager, "Photos").KeyDown(Key.Delete)).Wait();
        StringAssert.Contains(manager.Find(".bit-flm-dld").TextContent, "Delete Photos?");
        manager.InvokeAsync(() => manager.Find(".bit-flm-dld .bit-dlg-cnb").Click()).Wait();

        manager.InvokeAsync(() => Node(manager, "Photos").KeyDown(Key.Get('c') + Key.Control)).Wait();
        Assert.AreEqual("Photos copied", manager.Instance.Announcement);
    }

    [TestMethod]
    public void MoveToPicksAFolderInADialog()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        OpenMenu(manager, "item", IndexOf(manager, "readme.md")).Wait();
        Choose(manager, "moveto").Wait();

        manager.WaitForAssertion(() => Assert.HasCount(2, manager.FindAll(".bit-flm-pko")), Wait);
        var dialog = manager.Find(".bit-flm-pkd");
        StringAssert.Contains(dialog.TextContent, "Move to");
        StringAssert.Contains(dialog.TextContent, "readme.md");
        Assert.AreEqual("listbox", manager.Find(".bit-flm-pkl").GetAttribute("role"));
        Assert.AreEqual(manager.FindAll(".bit-flm-pko")[0].Id, manager.Find(".bit-flm-pkl").GetAttribute("aria-activedescendant"));
        Assert.IsTrue(IsDisabled(manager.Find(".bit-flm-pkd .bit-dlg-okb")), "The item is in the folder shown already.");

        manager.Find(".bit-flm-pkl").KeyDown(Key.Down);
        Assert.AreEqual(manager.FindAll(".bit-flm-pko")[1].Id, manager.Find(".bit-flm-pkl").GetAttribute("aria-activedescendant"));
        manager.Find(".bit-flm-pkl").KeyDown(Key.Enter);

        manager.WaitForAssertion(() => Assert.AreEqual("Files / Pictures", manager.Find(".bit-flm-pkp").TextContent), Wait);
        manager.Find(".bit-flm-pkd .bit-dlg-okb").Click();

        manager.WaitForAssertion(() => Assert.IsNotNull(provider.Find("Pictures/readme.md")), Wait);
        manager.WaitForAssertion(() => CollectionAssert.DoesNotContain(Names(manager), "readme.md"), Wait);
        Assert.IsEmpty(manager.FindAll(".bit-flm-pkd"));
    }

    [TestMethod]
    public void ThePickerRefusesAFolderIntoItself()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        OpenMenu(manager, "item", IndexOf(manager, "Documents")).Wait();
        Choose(manager, "copyto").Wait();

        manager.WaitForAssertion(() => Assert.HasCount(2, manager.FindAll(".bit-flm-pko")), Wait);
        Assert.IsFalse(IsDisabled(manager.Find(".bit-flm-pkd .bit-dlg-okb")), "A copy can go beside the folder.");

        manager.FindAll(".bit-flm-pko")[0].Click();

        manager.WaitForAssertion(() => Assert.AreEqual("Files / Documents", manager.Find(".bit-flm-pkp").TextContent), Wait);
        Assert.IsTrue(IsDisabled(manager.Find(".bit-flm-pkd .bit-dlg-okb")), "Not into itself.");

        manager.Find(".bit-flm-pkl").KeyDown(Key.Backspace);
        manager.WaitForAssertion(() => Assert.AreEqual("Files", manager.Find(".bit-flm-pkp").TextContent), Wait);
        Assert.AreEqual(manager.FindAll(".bit-flm-pko")[0].Id, manager.Find(".bit-flm-pkl").GetAttribute("aria-activedescendant"), "Up comes back to the folder it left.");
    }

    [TestMethod]
    public void TheAppsCommandsAreHandedTheItems_InTheMenuAndTheToolbar()
    {
        IReadOnlyList<BitFileManagerItem>? clicked = null;
        var share = new BitFileManagerCommand
        {
            Text = "Share",
            ShowInToolbar = true,
            IsVisible = items => items.Count > 0,
            OnClick = items => { clicked = items; return Task.CompletedTask; }
        };
        var manager = RenderManager(Seed(), p => p.Add(c => c.Commands, new[] { share }));

        Assert.IsEmpty(manager.FindAll(".bit-flm-cmb"), "Not shown while nothing is selected.");

        Row(manager, "readme.md").Click();
        var button = manager.Find(".bit-flm-cmb");
        Assert.AreEqual("Share", button.TextContent.Trim());
        button.Click();
        Assert.AreEqual("readme.md", clicked!.Single().Name);

        clicked = null;
        OpenMenu(manager, "item", IndexOf(manager, "Pictures")).Wait();
        CollectionAssert.Contains(Keys(manager), "cmd:0");
        Choose(manager, "cmd:0").Wait();
        Assert.AreEqual("Pictures", clicked!.Single().Name);

        OpenMenu(manager, "list", -1).Wait();
        CollectionAssert.DoesNotContain(Keys(manager), "cmd:0", "Its IsVisible hides it for no items.");
    }

    [TestMethod]
    public void OnBeforeOperationCanCallAnOperationOff()
    {
        var provider = Seed();
        BitFileManagerOperationEventArgs? asked = null;
        var manager = RenderManager(provider, p =>
        {
            p.Add(c => c.ConfirmDelete, false);
            p.Add(c => c.OnBeforeOperation, (BitFileManagerOperationEventArgs e) => { asked = e; e.Cancel = true; });
        });

        manager.InvokeAsync(() => Row(manager, "readme.md").Click()).Wait();
        manager.InvokeAsync(() => Row(manager, "readme.md").KeyDown(Key.Delete)).Wait();

        Assert.AreEqual(BitFileManagerOperationKind.Delete, asked!.Operation);
        Assert.AreEqual("readme.md", asked.Items.Single().Name);
        Assert.AreEqual(provider.RootId, asked.FolderId);
        Assert.IsNotNull(provider.Find("readme.md"));
        Assert.IsNull(manager.Instance.JobSummary);

        manager.InvokeAsync(() => Row(manager, "readme.md").KeyDown(Key.F2)).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").Input("other.md")).Wait();
        manager.InvokeAsync(() => manager.Find(".bit-flm-rni").KeyDown(Key.Enter)).Wait();

        Assert.AreEqual(BitFileManagerOperationKind.Rename, asked.Operation);
        Assert.AreEqual("other.md", asked.Name);
        Assert.IsNotNull(provider.Find("readme.md"));
    }

    [TestMethod]
    public void WhatTheProviderSaysChangedShows()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        manager.InvokeAsync(() => provider.CreateFolderAsync(provider.RootId, "Music").AsTask()).Wait();
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Documents", "Music", "Pictures", "readme.md" }, Names(manager)), Wait);
        manager.WaitForAssertion(() => CollectionAssert.Contains(manager.FindAll("[role=treeitem] .bit-flm-tnn").Select(n => n.TextContent).ToList(), "Music"), Wait);

        manager.InvokeAsync(() => provider.RenameAsync(provider.Find("readme.md")!.Id, "intro.md").AsTask()).Wait();
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Documents", "Music", "Pictures", "intro.md" }, Names(manager)), Wait);

        manager.InvokeAsync(() => provider.MoveAsync(provider.Find("intro.md")!.Id, provider.Find("Pictures")!.Id, BitFileManagerConflict.Fail).AsTask()).Wait();
        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Documents", "Music", "Pictures" }, Names(manager)), Wait);

        manager.InvokeAsync(() => provider.DeleteAsync(provider.Find("Music")!.Id).AsTask()).Wait();
        manager.WaitForAssertion(() => CollectionAssert.DoesNotContain(manager.FindAll("[role=treeitem] .bit-flm-tnn").Select(n => n.TextContent).ToList(), "Music"), Wait);
        CollectionAssert.AreEqual(new[] { "Documents", "Pictures" }, Names(manager));
    }

    [TestMethod]
    public void AJobDrawsTheChangesItsProviderRaisesTogether_NotEachOnItsOwn()
    {
        const int count = 300;
        var provider = new BitFileManagerMemoryProvider();
        for (var i = 0; i < count; i++) provider.AddFile(FormattableString.Invariant($"file-{i:000}.txt"), 1, When);
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p =>
        {
            p.Add(c => c.ConfirmDelete, false);
            p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r);
        });

        Row(manager, "file-000.txt").Click();
        Row(manager, "file-000.txt").KeyDown(Key.Get('a') + Key.Control);
        var renders = manager.RenderCount;
        Row(manager, "file-000.txt").KeyDown(Key.Delete);

        manager.WaitForAssertion(() => Assert.AreEqual(count, result?.Done.Count), Wait);
        manager.WaitForAssertion(() => Assert.IsEmpty(Names(manager)), Wait);
        Assert.IsLessThan(count / 2, manager.RenderCount - renders, "The provider raises a change for each file, and each is not a render.");
    }

    [TestMethod]
    public void WhatChangesWhileAJobWaitsOnItsProvider_ShowsMeanwhile()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.ConfirmDelete, false));

        Row(manager, "readme.md").Click();
        provider.Latency = TimeSpan.FromMinutes(1);
        Row(manager, "readme.md").KeyDown(Key.Delete);
        manager.WaitForAssertion(() => Assert.IsTrue(manager.Instance.Working), Wait);

        provider.AddFile("intro.md", 1, When);
        provider.AddFile("notes.md", 1, When);

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Documents", "Pictures", "intro.md", "notes.md", "readme.md" }, Names(manager)), Wait);
        Assert.IsTrue(manager.Instance.Working, "The job still waits.");

        manager.Find(".bit-flm-jbc").Click();
        manager.WaitForAssertion(() => Assert.IsFalse(manager.Instance.Working), Wait);
    }

    [TestMethod]
    public async Task TheFolderShownGoneWhileAJobRuns_IsLeftAtOnce_AndNotTheOneOpenedNext()
    {
        var provider = Seed();
        var manager = RenderManager(provider, p => p.Add(c => c.ConfirmDelete, false));
        await manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Documents")!.Id));

        Row(manager, "notes.txt").Click();
        provider.Latency = TimeSpan.FromMinutes(1);
        Row(manager, "notes.txt").KeyDown(Key.Delete);
        manager.WaitForAssertion(() => Assert.IsTrue(manager.Instance.Working), Wait);
        provider.Latency = TimeSpan.Zero;

        await provider.DeleteAsync(provider.Find("Documents")!.Id);
        await manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Pictures")!.Id));
        CollectionAssert.AreEqual(new[] { "cat.png" }, Names(manager));

        // Longer than the changes of a job are gathered for.
        await Task.Delay(400);
        CollectionAssert.AreEqual(new[] { "cat.png" }, Names(manager), "The folder opened since stays open.");
        Assert.IsTrue(manager.Instance.Working, "The job still waits.");

        manager.Find(".bit-flm-jbc").Click();
        manager.WaitForAssertion(() => Assert.IsFalse(manager.Instance.Working), Wait);
    }

    [TestMethod]
    public void TheMoreButtonOpensTheItemsMenu()
    {
        var manager = RenderManager(Seed());

        var more = Row(manager, "readme.md").QuerySelector(".bit-flm-mor")!;
        Assert.AreEqual("true", more.GetAttribute("aria-hidden"), "A keyboard opens the same menu with Shift+F10 or the Menu key.");
        more.Click();

        manager.WaitForAssertion(() => CollectionAssert.Contains(Keys(manager), "properties"), Wait);
        Assert.AreEqual("true", Row(manager, "readme.md").GetAttribute("aria-selected"));

        Choose(manager, "properties").Wait();
        Assert.HasCount(1, manager.FindAll(".bit-flm-pan"), "Properties shows the details pane.");
    }

    [TestMethod]
    public void ADisabledFileManagerOffersNoOperation()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.Disabled, true));

        Assert.IsEmpty(manager.FindAll(".bit-flm-mor"));
        Assert.IsTrue(IsDisabled(Button(manager, "bit-flm-nfb")));

        OpenMenu(manager, "item", 0).Wait();
        Assert.IsEmpty(manager.Instance.MenuEntries);
    }

    [TestMethod]
    public void ANarrowToolbarHasAMoreMenuOfTheSameActions()
    {
        var manager = RenderManager(Seed());

        var more = manager.Find("button.bit-flm-ovf");
        Assert.AreEqual("More options", more.GetAttribute("aria-label"));
        Assert.AreEqual("menu", more.GetAttribute("aria-haspopup"));
        Assert.AreEqual("false", more.GetAttribute("aria-expanded"));
        Assert.AreEqual("-1", more.GetAttribute("tabindex"), "The toolbar stays one tab stop.");
        Assert.HasCount(8, manager.FindAll(".bit-flm-tbr button.bit-flm-top"), "New folder, Upload, Cut, Copy, Paste, Rename, Delete and Download, which a narrow toolbar hides.");
    }



    // A provider that only reads.
    private sealed class ReadOnlyProvider : BitFileManagerProvider
    {
        private static readonly BitFileManagerItem Root = new() { Id = "root", Name = "Root", IsFolder = true };

        public override ValueTask<BitFileManagerItem> GetRootAsync(System.Threading.CancellationToken cancellationToken = default) => ValueTask.FromResult(Root);

        public override ValueTask<BitFileManagerItem?> GetItemAsync(string id, System.Threading.CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<BitFileManagerItem?>(id == Root.Id ? Root : null);

#pragma warning disable CS1998
        public override async IAsyncEnumerable<BitFileManagerItem> ListAsync(string folderId, [System.Runtime.CompilerServices.EnumeratorCancellation] System.Threading.CancellationToken cancellationToken = default)
        {
            yield break;
        }
#pragma warning restore CS1998
    }

    // The in-memory provider, whose deletes are taken to go to a trash.
    private sealed class TrashProvider : BitFileManagerMemoryProvider
    {
        public override BitFileManagerCapabilities Capabilities => base.Capabilities | BitFileManagerCapabilities.Trash;
    }
}
