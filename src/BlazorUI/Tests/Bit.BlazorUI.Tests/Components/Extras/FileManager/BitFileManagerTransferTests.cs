using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FileManager;

/// <summary>
/// BitFileManager's uploads, downloads and dragging (BL-56 stage 5) over the in-memory provider: the toolbar's Upload menu and
/// Download, files picked, dropped and pasted into the folder shown or onto a folder, folder uploads, the limits, conflicts,
/// direct upload targets, downloads by address and by stream, and items dragged onto a folder.
/// </summary>
[TestClass]
public class BitFileManagerTransferTests : BunitTestContext
{
    private static readonly DateTimeOffset When = new(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    // Files/{Documents/{Reports/, notes.txt}, Pictures/{cat.png}, readme.md}
    private static BitFileManagerMemoryProvider Seed()
    {
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFolder("Documents/Reports");
        provider.AddFile("Documents/notes.txt", 12, When.AddDays(-2), content: [1, 2, 3]);
        provider.AddFile("Pictures/cat.png", 3, When, contentType: "image/png", contentUrl: "https://example.com/cat.png");
        provider.AddFile("readme.md", 7, When, content: [7, 7, 7, 7, 7, 7, 7]);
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

    private static int TreeRowOf(IRenderedComponent<BitFileManager> manager, string name) =>
        int.Parse(Node(manager, name).GetAttribute("data-bit-flm-tix")!, System.Globalization.CultureInfo.InvariantCulture);

    private static bool IsDisabled(IElement button) => button.HasAttribute("disabled") || button.GetAttribute("aria-disabled") == "true";

    private static IElement Button(IRenderedComponent<BitFileManager> manager, string cls) => manager.Find($".bit-flm-tbr button.{cls}, .bit-flm-tbr .{cls} button, .bit-flm-tbr .{cls}");

    private static List<string> Keys(IRenderedComponent<BitFileManager> manager) => manager.Instance.MenuEntries.Select(e => e.Key).ToList();

    // The hidden inputs: the files' picker, then the folder's, which takes the drops and the pastes.
    private static IElement FilesInput(IRenderedComponent<BitFileManager> manager) => manager.FindAll("input.bit-fin-fi")[0];

    private static IElement FolderInput(IRenderedComponent<BitFileManager> manager) => manager.FindAll("input.bit-fin-fi")[1];

    // Files the browser hands over, each with its bytes; the ones of a drop with the key the drop was told by.
    private void SetupFiles(params (string Path, byte[] Bytes, string? Type)[] files) => SetupDrop(0, files);

    private void SetupDrop(int key, params (string Path, byte[] Bytes, string? Type)[] files)
    {
        // Read off JSON, as the script's answer is, which is the only way the key gets in.
        var infos = files.Select((f, i) =>
        {
            var info = System.Text.Json.JsonSerializer.Deserialize<BitFileInputInfo>($"{{\"dropKey\":{key}}}")!;
            info.Name = f.Path[(f.Path.LastIndexOf('/') + 1)..];
            info.RelativePath = f.Path.Contains('/') ? f.Path : string.Empty;
            info.Size = f.Bytes.Length;
            info.ContentType = f.Type ?? string.Empty;
            info.FileId = $"f{i}";
            info.Index = i;
            info.LastModified = When.ToUnixTimeMilliseconds();
            return info;
        }).ToArray();

        Context.JSInterop.Setup<BitFileInputInfo[]>("BitBlazorUI.FileInput.setup", _ => true).SetResult(infos);

        for (var i = 0; i < files.Length; i++)
        {
            var id = $"f{i}";
            var bytes = files[i].Bytes;
            Context.JSInterop.Setup<IJSStreamReference>("BitBlazorUI.FileInput.openReadStream", inv => (string?)inv.Arguments[1] == id)
                             .SetResult(new FakeStreamReference(bytes));
        }
    }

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
    public void UploadAndDownloadAreInTheToolbar_UploadOpeningAMenuOfFilesOrAFolder()
    {
        var manager = RenderManager(Seed());

        var upload = Button(manager, "bit-flm-ulb");
        Assert.IsFalse(IsDisabled(upload), "Files can go into the folder shown.");
        Assert.AreEqual("menu", upload.GetAttribute("aria-haspopup"));
        Assert.IsTrue(IsDisabled(Button(manager, "bit-flm-dnb")), "Nothing is selected to download.");

        Row(manager, "readme.md").Click();
        Assert.IsFalse(IsDisabled(Button(manager, "bit-flm-dnb")));

        // A folder is no file to download.
        Row(manager, "Pictures").Click();
        Assert.IsTrue(IsDisabled(Button(manager, "bit-flm-dnb")));

        Context.JSInterop.Setup<System.Text.Json.JsonElement>("BitBlazorUI.FileManager.menuPoint", _ => true)
                         .SetResult(System.Text.Json.JsonSerializer.SerializeToElement(new double[] { 40, 60 }));
        upload.Click();

        manager.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "upload:files", "upload:folder" }, Keys(manager)), Wait);
        manager.WaitForAssertion(() => Assert.AreEqual("true", Button(manager, "bit-flm-ulb").GetAttribute("aria-expanded")), Wait);
        Assert.AreEqual("bit-flm-ulb", Context.JSInterop.Invocations["BitBlazorUI.FileManager.menuPoint"].Last().Arguments[1]);

        // Each opens the browser's dialog of its input.
        Choose(manager, "upload:folder").Wait();
        Assert.HasCount(1, Context.JSInterop.Invocations["BitBlazorUI.FileInput.browse"]);
    }

    [TestMethod]
    public void WhatTheProviderOrTheAppDoesNotOfferIsNotShown()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.Actions, BitFileManagerActions.All & ~BitFileManagerActions.Upload & ~BitFileManagerActions.Download));

        Assert.IsEmpty(manager.FindAll(".bit-flm-ulb"));
        Assert.IsEmpty(manager.FindAll(".bit-flm-dnb"));
        Assert.IsEmpty(manager.FindAll("input.bit-fin-fi"), "No input picks files that are not uploaded.");
        Assert.IsNull(manager.Find(".bit-flm").GetAttribute("data-bit-flm-up"));
        Assert.IsNull(manager.Find(".bit-flm-bdy").GetAttribute("data-bit-flm-zone"));
    }

    [TestMethod]
    public async Task UploadAsyncAndDownloadAsync_AreNoOpsWhereTheyCannotRun()
    {
        var manager = RenderManager(Seed(), p => p.Add(c => c.Actions, BitFileManagerActions.Rename));

        Assert.IsFalse(await manager.InvokeAsync(() => manager.Instance.UploadAsync()));
        Assert.IsFalse(await manager.InvokeAsync(() => manager.Instance.DownloadAsync(["nope"])));

        var all = RenderManager(Seed());
        Assert.IsFalse(await all.InvokeAsync(() => all.Instance.DownloadAsync(null)));
        Assert.IsFalse(await all.InvokeAsync(() => all.Instance.DownloadAsync([all.Instance.Folder!.Id])), "A folder is not downloaded.");
        Assert.IsTrue(await all.InvokeAsync(() => all.Instance.UploadAsync(folder: true)));
    }

    [TestMethod]
    public void FilesPickedAreUploadedIntoTheFolderShown_AndSaySo()
    {
        var provider = Seed();
        BitFileManagerOperationResult? result = null;
        BitFileManagerOperationEventArgs? before = null;
        var manager = RenderManager(provider, p =>
        {
            p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r);
            p.Add(c => c.OnBeforeOperation, (BitFileManagerOperationEventArgs a) => before = a);
        });

        SetupFiles(("a.txt", [1, 2, 3], "text/plain"), ("b.bin", [9], null));
        FilesInput(manager).Change(string.Empty);

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);

        Assert.AreEqual(BitFileManagerOperationKind.Upload, before!.Operation);
        CollectionAssert.AreEqual(new[] { "a.txt", "b.bin" }, before.Items.Select(i => i.Name).ToList());
        Assert.AreEqual(manager.Instance.Folder!.Id, before.FolderId);

        Assert.AreEqual(BitFileManagerOperationKind.Upload, result!.Operation);
        CollectionAssert.AreEquivalent(new[] { "a.txt", "b.bin" }, result.Done.Select(i => i.Name).ToList());
        Assert.AreEqual(3, provider.Find("a.txt")!.Size);
        Assert.AreEqual("text/plain", provider.Find("a.txt")!.ContentType);
        Assert.AreEqual(When, provider.Find("a.txt")!.Modified);

        manager.WaitForAssertion(() => CollectionAssert.IsSubsetOf(new[] { "a.txt", "b.bin" }, Names(manager)), Wait);
        manager.WaitForAssertion(() => Assert.AreEqual("2 items uploaded to Files", manager.Instance.Announcement), Wait);
    }

    [TestMethod]
    public void AFolderUploadMakesItsFolders_FindingTheOnesThereAlready()
    {
        var provider = Seed();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p => p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r));

        SetupFiles(("Documents/new.txt", [1], null), ("Documents/Reports/q1.pdf", [2, 2], null), ("Photos/2026/sea.jpg", [3, 3, 3], null));
        FolderInput(manager).Change(string.Empty);

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);

        Assert.HasCount(3, result!.Done);
        Assert.IsEmpty(result.Failed);
        Assert.IsNotNull(provider.Find("Documents/new.txt"), "Into the folder of the name there already.");
        Assert.IsNotNull(provider.Find("Documents/Reports/q1.pdf"));
        Assert.IsNotNull(provider.Find("Photos/2026/sea.jpg"), "The folders that are not there are made.");

        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "Photos"), Wait);
        manager.WaitForAssertion(() => Assert.HasCount(1, manager.FindAll("[role=treeitem]").Where(n => n.TextContent.Contains("Photos")).ToList()), Wait);
    }

    [TestMethod]
    public void FilesDroppedOntoAFolderGoIntoIt()
    {
        var provider = Seed();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p => p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r));

        Assert.AreEqual("true", Row(manager, "Pictures").GetAttribute("data-bit-flm-fld"), "A folder takes a drop.");
        Assert.IsNull(Row(manager, "readme.md").GetAttribute("data-bit-flm-fld"));

        manager.InvokeAsync(() => manager.Instance._FileDrop("item", IndexOf(manager, "Pictures"), 1)).Wait();
        SetupDrop(1, ("dog.png", [1, 2], "image/png"));
        FolderInput(manager).Change(string.Empty);

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);

        Assert.IsNotNull(provider.Find("Pictures/dog.png"));
        Assert.AreEqual(provider.Find("Pictures")!.Id, result!.FolderId);
        Assert.IsFalse(Names(manager).Contains("dog.png"), "It went into the folder, not the one shown.");

        // A file dropped onto a file goes into the folder shown, as one dropped onto the list does.
        result = null;
        manager.InvokeAsync(() => manager.Instance._FileDrop("item", IndexOf(manager, "readme.md"), 2)).Wait();
        SetupDrop(2, ("cat.txt", [1], null));
        FolderInput(manager).Change(string.Empty);

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);
        Assert.IsNotNull(provider.Find("cat.txt"));
    }

    [TestMethod]
    public void FilesPastedIntoAFolderOfTheTreeGoIntoIt()
    {
        var provider = Seed();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p => p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r));

        manager.InvokeAsync(() => manager.Instance._FileDrop("tree", TreeRowOf(manager, "Documents"), 1)).Wait();
        SetupDrop(1, ("pasted.png", [1], null));
        FolderInput(manager).Change(string.Empty);

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);
        Assert.IsNotNull(provider.Find("Documents/pasted.png"));
    }

    [TestMethod]
    public void FilesOfTwoDropsGoWhereEachWasDropped_WhicheverIsReadFirst()
    {
        var provider = Seed();
        var results = new List<BitFileManagerOperationResult>();
        var manager = RenderManager(provider, p => p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => results.Add(r)));

        // A folder dropped onto Pictures is still read when a file is dropped onto Documents.
        manager.InvokeAsync(() => manager.Instance._FileDrop("item", IndexOf(manager, "Pictures"), 1)).Wait();
        manager.InvokeAsync(() => manager.Instance._FileDrop("item", IndexOf(manager, "Documents"), 2)).Wait();

        SetupDrop(2, ("quick.txt", [1], null));
        FolderInput(manager).Change(string.Empty);
        manager.WaitForAssertion(() => Assert.HasCount(1, results), Wait);

        SetupDrop(1, ("Trip/slow.txt", [1], null));
        FolderInput(manager).Change(string.Empty);
        manager.WaitForAssertion(() => Assert.HasCount(2, results), Wait);

        Assert.IsNotNull(provider.Find("Documents/quick.txt"));
        Assert.IsNotNull(provider.Find("Pictures/Trip/slow.txt"));
    }

    [TestMethod]
    public void FilesDroppedOntoAnotherProvidersFolderGoNowhere()
    {
        var second = Seed();
        var manager = RenderManager(Seed());

        manager.InvokeAsync(() => manager.Instance._FileDrop("item", IndexOf(manager, "Pictures"), 1)).Wait();
        manager.Render(p => p.Add(c => c.Provider, second));
        SetupDrop(1, ("late.txt", [1], null));
        FolderInput(manager).Change(string.Empty);

        Assert.IsNull(manager.Instance.JobSummary);
        Assert.IsNull(second.Find("late.txt"));
        Assert.IsNull(second.Find("Pictures/late.txt"));
    }

    [TestMethod]
    public void TheInputsTakeNoOtherFiles_FromWhenAnUploadIsAskedAboutUntilItIsOver()
    {
        var provider = Seed();
        var asked = new TaskCompletionSource();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p =>
        {
            p.Add(c => c.OnBeforeOperation, (BitFileManagerOperationEventArgs _) => asked.Task);
            p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r);
        });

        SetupFiles(("a.txt", [1], null));
        FilesInput(manager).Change(string.Empty);
        manager.WaitForAssertion(() => Assert.IsTrue(FilesInput(manager).HasAttribute("disabled")), Wait);
        Assert.IsTrue(FolderInput(manager).HasAttribute("disabled"));

        // A selection that gets there all the same does not reach the files the upload holds.
        var setups = Context.JSInterop.Invocations["BitBlazorUI.FileInput.setup"].Count;
        FilesInput(manager).Change(string.Empty);
        Assert.HasCount(setups, Context.JSInterop.Invocations["BitBlazorUI.FileInput.setup"]);

        manager.InvokeAsync(() => manager.Instance._FileDrop("list", -1, 1)).Wait();
        Assert.AreEqual("Wait for the operation under way to end, then try again.", manager.Instance.Announcement);

        manager.InvokeAsync(asked.SetResult).Wait();
        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);
        Assert.IsNotNull(provider.Find("a.txt"));
        manager.WaitForAssertion(() => Assert.IsFalse(FilesInput(manager).HasAttribute("disabled")), Wait);
        Assert.IsFalse(FolderInput(manager).HasAttribute("disabled"));
    }

    [TestMethod]
    public void AReplaceOfAFileATargetRefuses_NamesTheFileInTheWay_AndReplacesNothingWhereThereIsNone()
    {
        var provider = new TargetProvider();
        provider.AddFile("movie.mp4");
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p =>
        {
            p.Add(c => c.ConflictBehavior, BitFileManagerConflict.Replace);
            p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r);
        });

        Context.JSInterop.Setup<bool>("BitBlazorUI.FileManager.send", _ => true).SetResult(true);
        SetupFiles(("movie.mp4", [1, 2, 3, 4], null), ("ghost.mp4", [1], null));
        FilesInput(manager).Change(string.Empty);

        IReadOnlyList<JSRuntimeInvocation> Sends() => [.. Context.JSInterop.Invocations["BitBlazorUI.FileManager.send"]];
        void End(JSRuntimeInvocation send, int status) => manager.InvokeAsync(() => manager.Instance._UploadDone((int)send.Arguments[2]!, status)).Wait();

        manager.WaitForAssertion(() => Assert.HasCount(2, Sends()), Wait);
        foreach (var send in Sends()) End(send, 409);

        manager.WaitForAssertion(() => Assert.HasCount(3, Sends()), Wait);
        End(Sends()[2], 201);
        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);

        Assert.AreEqual("movie.mp4", result!.Done.Single().Name);
        Assert.AreEqual("ghost.mp4", result.Failed.Single().Item.Name);
        var replace = provider.Asked.Single(u => u.Conflict == BitFileManagerConflict.Replace);
        Assert.AreEqual("movie.mp4", replace.Existing?.Name);
        Assert.AreEqual(4, provider.Find("movie.mp4")!.Size);
        Assert.IsFalse(provider.CompletedWith.CanBeCanceled, "The store has the file: a cancel does not leave it there unfinished.");
    }

    [TestMethod]
    public void AFileOverTheLimitsIsTurnedAwayBeforeItIsSent()
    {
        var provider = Seed();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p =>
        {
            p.Add(c => c.MaxUploadSize, 2);
            p.Add(c => c.Accept, ".txt, image/*");
            p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r);
        });

        Assert.AreEqual(".txt, image/*", FilesInput(manager).GetAttribute("accept"), "The picker offers what is taken.");

        SetupFiles(("small.txt", [1], null), ("large.txt", [1, 2, 3], null), ("photo.png", [1], "image/png"), ("song.mp3", [1], "audio/mpeg"));
        FolderInput(manager).Change(string.Empty);

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);

        CollectionAssert.AreEquivalent(new[] { "small.txt", "photo.png" }, result!.Done.Select(i => i.Name).ToList());
        var failed = result.Failed.ToDictionary(f => f.Item.Name, f => f.Message);
        Assert.AreEqual("The file is larger than 2 bytes, the most that can be uploaded.", failed["large.txt"]);
        Assert.AreEqual("Files of this type can't be uploaded here.", failed["song.mp3"]);
        Assert.IsNull(provider.Find("large.txt"));
        Assert.IsNull(provider.Find("song.mp3"));

        // The failures stay listed, with Retry.
        manager.WaitForAssertion(() => Assert.HasCount(2, manager.FindAll(".bit-flm-jfl li")), Wait);
        Assert.HasCount(1, manager.FindAll(".bit-flm-jry"));
    }

    [TestMethod]
    public void AFileOfANameTakenAsksWhatToDo_AndKeepBothKeepsBoth()
    {
        var provider = Seed();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p => p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r));

        SetupFiles(("readme.md", [1], null));
        FilesInput(manager).Change(string.Empty);

        manager.WaitForAssertion(() => Assert.HasCount(1, manager.FindAll(".bit-flm-cfk")), Wait);
        manager.Find(".bit-flm-cfk").Click();

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);
        Assert.AreEqual("readme (2).md", result!.Done.Single().Name);
        Assert.AreEqual(7, provider.Find("readme.md")!.Size, "The file in the way stays.");
    }

    [TestMethod]
    public void ConflictBehaviorAnswersForEveryFile()
    {
        var provider = Seed();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p =>
        {
            p.Add(c => c.ConflictBehavior, BitFileManagerConflict.Replace);
            p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r);
        });

        SetupFiles(("readme.md", [1, 2], null));
        FilesInput(manager).Change(string.Empty);

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);
        Assert.IsEmpty(manager.FindAll(".bit-flm-cfd"));
        Assert.AreEqual(2, provider.Find("readme.md")!.Size);
    }

    [TestMethod]
    public void AFileWithAnUploadTargetGoesStraightFromTheBrowser_ThenIsCompleted()
    {
        var provider = new TargetProvider();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p => p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r));

        Context.JSInterop.Setup<bool>("BitBlazorUI.FileManager.send", _ => true).SetResult(true);
        SetupFiles(("movie.mp4", [1, 2, 3, 4], "video/mp4"), ("bad.mp4", [1], "video/mp4"));
        FilesInput(manager).Change(string.Empty);

        manager.WaitForAssertion(() => Assert.HasCount(2, Context.JSInterop.Invocations["BitBlazorUI.FileManager.send"]), Wait);
        var sends = Context.JSInterop.Invocations["BitBlazorUI.FileManager.send"];
        var movie = sends.Single(i => (string?)i.Arguments[4] == "f0");
        Assert.AreEqual("https://store.example.com/up/movie.mp4", movie.Arguments[5]);
        Assert.AreEqual("PUT", movie.Arguments[6]);
        CollectionAssert.AreEqual(new[] { "x-ms-blob-type", "BlockBlob" }, (string[])movie.Arguments[7]!);

        // The progress the browser reports moves the job's bar.
        var movieKey = (int)movie.Arguments[2]!;
        var badKey = (int)sends.Single(i => (string?)i.Arguments[4] == "f1").Arguments[2]!;
        manager.InvokeAsync(() => manager.Instance._UploadProgress(movieKey, 2)).Wait();
        manager.WaitForAssertion(() => Assert.AreEqual("40", manager.Find(".bit-flm-jpb").GetAttribute("aria-valuenow")), Wait);

        manager.InvokeAsync(() => manager.Instance._UploadDone(movieKey, 201)).Wait();
        manager.InvokeAsync(() => manager.Instance._UploadDone(badKey, 503)).Wait();

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);
        Assert.AreEqual("movie.mp4", result!.Done.Single().Name);
        Assert.AreEqual("bad.mp4", result.Failed.Single().Item.Name);
        Assert.AreEqual("The storage can't be reached right now.", result.Failed.Single().Message);
        Assert.IsNotNull(provider.Find("movie.mp4"));
    }

    [TestMethod]
    public void CancelingAnUploadAbortsWhatTheBrowserSends()
    {
        var provider = new TargetProvider();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p => p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r));

        Context.JSInterop.Setup<bool>("BitBlazorUI.FileManager.send", _ => true).SetResult(true);
        SetupFiles(("movie.mp4", [1, 2, 3, 4], "video/mp4"));
        FilesInput(manager).Change(string.Empty);

        manager.WaitForAssertion(() => Assert.HasCount(1, Context.JSInterop.Invocations["BitBlazorUI.FileManager.send"]), Wait);
        manager.Find(".bit-flm-jbc").Click();

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);
        Assert.AreEqual("movie.mp4", result!.Canceled.Single().Name);
        Assert.HasCount(1, Context.JSInterop.Invocations["BitBlazorUI.FileManager.abortSend"]);
        Assert.IsNull(provider.Find("movie.mp4"));
    }

    [TestMethod]
    public void FilesDownloadFromTheirAddress_OrFromTheirStream()
    {
        var provider = Seed();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p => p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r));

        Row(manager, "readme.md").Click();
        Button(manager, "bit-flm-dnb").Click();

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);
        Assert.AreEqual(BitFileManagerOperationKind.Open, result!.Operation);
        var save = Context.JSInterop.Invocations["BitBlazorUI.FileManager.save"].Single();
        Assert.IsInstanceOfType<DotNetStreamReference>(save.Arguments[0]);
        Assert.AreEqual("readme.md", save.Arguments[1]);
        Assert.AreEqual("1 item downloaded", manager.Instance.Announcement);

        // The one at an address is downloaded from there, by the browser.
        result = null;
        manager.InvokeAsync(() => manager.Instance.NavigateAsync(provider.Find("Pictures")!.Id)).Wait();
        manager.WaitForAssertion(() => CollectionAssert.Contains(Names(manager), "cat.png"), Wait);
        OpenMenu(manager, "item", IndexOf(manager, "cat.png")).Wait();
        CollectionAssert.Contains(Keys(manager), "download");
        Choose(manager, "download").Wait();

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);
        var download = Context.JSInterop.Invocations["BitBlazorUI.FileManager.download"].Single();
        Assert.AreEqual("https://example.com/cat.png", download.Arguments[0]);
        Assert.AreEqual("cat.png", download.Arguments[1]);
    }

    [TestMethod]
    public async Task DownloadAsyncDownloadsTheFilesOfTheIdsGiven()
    {
        var provider = Seed();
        var manager = RenderManager(provider);

        Assert.IsTrue(await manager.InvokeAsync(() => manager.Instance.DownloadAsync([provider.Find("Documents/notes.txt")!.Id, provider.Find("readme.md")!.Id])));

        CollectionAssert.AreEqual(new[] { "notes.txt", "readme.md" }, Context.JSInterop.Invocations["BitBlazorUI.FileManager.save"].Select(i => i.Arguments[1]).ToList());
    }

    [TestMethod]
    public void ItemsAreDraggable_AndTheRootSaysWhatADragDoes()
    {
        var provider = Seed();
        provider.SetReadOnly(provider.Find("Documents")!.Id);
        var manager = RenderManager(provider);

        var root = manager.Find(".bit-flm");
        Assert.AreEqual("mc", root.GetAttribute("data-bit-flm-dnd"));
        Assert.AreEqual("true", root.GetAttribute("data-bit-flm-up"));
        Assert.AreEqual("true", root.GetAttribute("data-bit-flm-acc"));
        Assert.AreEqual(manager.Instance.UniqueId, manager.Find(".bit-flm-bdy").GetAttribute("data-bit-flm-zone"));

        Assert.AreEqual("true", Row(manager, "readme.md").GetAttribute("draggable"));
        Assert.AreEqual("true", Row(manager, "Pictures").GetAttribute("data-bit-flm-fld"));
        Assert.IsNull(Row(manager, "Documents").GetAttribute("data-bit-flm-fld"), "A folder the user may not write into takes no drop.");
        Assert.AreEqual("true", Node(manager, "Pictures").GetAttribute("draggable"));
        Assert.IsNull(manager.FindAll("[role=treeitem]")[0].GetAttribute("draggable"), "The root is not dragged.");

        var copies = RenderManager(Seed(), p => p.Add(c => c.Actions, BitFileManagerActions.Copy));
        Assert.AreEqual("c", copies.Find(".bit-flm").GetAttribute("data-bit-flm-dnd"));

        var neither = RenderManager(Seed(), p => p.Add(c => c.Actions, BitFileManagerActions.Rename));
        Assert.IsNull(neither.Find(".bit-flm").GetAttribute("data-bit-flm-dnd"));
        Assert.IsNull(Row(neither, "readme.md").GetAttribute("draggable"));
        Assert.IsNull(Row(neither, "Pictures").GetAttribute("data-bit-flm-fld"));
    }

    [TestMethod]
    public void ItemsDraggedOntoAFolderMoveThere_OrAreCopiedWithCtrl()
    {
        var provider = Seed();
        BitFileManagerOperationResult? result = null;
        var manager = RenderManager(provider, p =>
        {
            p.Add(c => c.ConflictBehavior, BitFileManagerConflict.KeepBoth);
            p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => result = r);
        });

        // An item not selected is dragged alone, and selected.
        manager.InvokeAsync(() => manager.Instance._DragStart("item", IndexOf(manager, "readme.md"))).Wait();
        CollectionAssert.AreEqual(new[] { provider.Find("readme.md")!.Id }, manager.Instance.Selection.ToList());
        manager.InvokeAsync(() => manager.Instance._DropItems("item", IndexOf(manager, "Pictures"), false)).Wait();

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);
        Assert.AreEqual(BitFileManagerOperationKind.Move, result!.Operation);
        Assert.IsNotNull(provider.Find("Pictures/readme.md"));
        manager.WaitForAssertion(() => Assert.IsFalse(Names(manager).Contains("readme.md")), Wait);

        // A selected item brings the selection along; Ctrl copies, here onto the folder they are in, the root of the tree.
        result = null;
        Row(manager, "Pictures").Click();
        Row(manager, "Documents").Click(new Microsoft.AspNetCore.Components.Web.MouseEventArgs { CtrlKey = true });
        manager.InvokeAsync(() => manager.Instance._DragStart("item", IndexOf(manager, "Documents"))).Wait();
        manager.InvokeAsync(() => manager.Instance._DropItems("tree", 0, true)).Wait();

        manager.WaitForAssertion(() => Assert.IsNotNull(result), Wait);
        Assert.AreEqual(BitFileManagerOperationKind.Copy, result!.Operation);
        CollectionAssert.AreEquivalent(new[] { "Pictures (2)", "Documents (2)" }, result.Done.Select(i => i.Name).ToList());
    }

    [TestMethod]
    public void ADragOfAFolderOfTheTreeMovesIt_AndNothingMovesIntoTheFolderItIsIn()
    {
        var provider = Seed();
        var results = new List<BitFileManagerOperationResult>();
        var manager = RenderManager(provider, p => p.Add(c => c.OnOperationCompleted, (BitFileManagerOperationResult r) => results.Add(r)));

        // The list's empty space is the folder shown, which readme.md is in already.
        manager.InvokeAsync(() => manager.Instance._DragStart("item", IndexOf(manager, "readme.md"))).Wait();
        manager.InvokeAsync(() => manager.Instance._DropItems("list", -1, false)).Wait();
        Assert.IsEmpty(results, "Nothing to move, and nothing said.");

        manager.InvokeAsync(() => manager.Instance._DragStart("tree", TreeRowOf(manager, "Pictures"))).Wait();
        manager.InvokeAsync(() => manager.Instance._DropItems("tree", TreeRowOf(manager, "Documents"), false)).Wait();

        manager.WaitForAssertion(() => Assert.HasCount(1, results), Wait);
        Assert.IsNotNull(provider.Find("Documents/Pictures"));

        // A drop without a drag of the file manager's own carries nothing.
        manager.InvokeAsync(() => manager.Instance._DropItems("list", -1, false)).Wait();
        Assert.HasCount(1, results);
    }

    [TestMethod]
    public void ADragRestingOnACollapsedFolderOfTheTreeExpandsIt()
    {
        var manager = RenderManager(Seed());

        Assert.AreEqual("false", Node(manager, "Documents").GetAttribute("aria-expanded"));
        manager.InvokeAsync(() => manager.Instance._DragExpand(TreeRowOf(manager, "Documents"))).Wait();

        manager.WaitForAssertion(() => Assert.AreEqual("true", Node(manager, "Documents").GetAttribute("aria-expanded")), Wait);
        manager.WaitForAssertion(() => Assert.HasCount(1, manager.FindAll("[role=treeitem]").Where(n => n.TextContent.Contains("Reports")).ToList()), Wait);
    }

    [TestMethod]
    public void FilesDroppedWhileAnOperationRunsAreNotUploaded_AndThatIsSaid()
    {
        var provider = Seed();
        provider.Latency = TimeSpan.FromMilliseconds(400);
        var manager = RenderManager(provider);
        manager.WaitForAssertion(() => Assert.HasCount(3, Names(manager)), Wait);

        Row(manager, "readme.md").Click();
        Button(manager, "bit-flm-dnb").Click();
        manager.WaitForAssertion(() => Assert.IsTrue(manager.Instance.Working), Wait);

        SetupFiles(("late.txt", [1], null));
        FolderInput(manager).Change(string.Empty);

        manager.WaitForAssertion(() => Assert.AreEqual("Wait for the operation under way to end, then try again.", manager.Instance.Announcement), Wait);
        Assert.IsNull(provider.Find("late.txt"));
    }

    [TestMethod,
        DataRow(null, "a.exe", null, true),
        DataRow("", "a.exe", null, true),
        DataRow(".pdf, .TXT", "notes.txt", null, true),
        DataRow(".pdf", "notes.txt", "text/plain", false),
        DataRow(".tar.gz", "backup.TAR.gz", null, true),
        DataRow(".tar.gz", "backup.gz", null, false),
        DataRow("image/*", "photo", "image/webp", true),
        DataRow("image/*", "photo.png", null, false),
        DataRow("application/pdf", "x", "application/PDF", true)
    ]
    public void AcceptReadsAsAnInputsAcceptDoes(string? accept, string name, string? type, bool accepted)
    {
        Assert.AreEqual(accepted, BitFileManager.Accepts(accept, name, type));
    }



    // The bytes the browser hands over.
    private sealed class FakeStreamReference(byte[] bytes) : IJSStreamReference
    {
        public long Length => bytes.Length;

        public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<Stream>(new MemoryStream(bytes));

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    // An in-memory store whose videos go straight from the browser to an address of its own, and are stored once they are
    // there.
    private sealed class TargetProvider : BitFileManagerProvider
    {
        private readonly BitFileManagerMemoryProvider _store = new();

        public override BitFileManagerCapabilities Capabilities => _store.Capabilities;

        public List<BitFileManagerUpload> Asked { get; } = [];

        public CancellationToken CompletedWith { get; private set; }

        public void AddFile(string path) => _store.AddFile(path, 1);

        public BitFileManagerItem? Find(string path) => _store.Find(path);

        public override ValueTask<BitFileManagerItem> GetRootAsync(CancellationToken cancellationToken = default) => _store.GetRootAsync(cancellationToken);

        public override ValueTask<BitFileManagerItem?> GetItemAsync(string id, CancellationToken cancellationToken = default) => _store.GetItemAsync(id, cancellationToken);

        public override IAsyncEnumerable<BitFileManagerItem> ListAsync(string folderId, CancellationToken cancellationToken = default) => _store.ListAsync(folderId, cancellationToken);

        public override ValueTask<BitFileManagerUploadTarget?> GetUploadTargetAsync(BitFileManagerUpload upload, CancellationToken cancellationToken = default)
        {
            Asked.Add(upload);
            return ValueTask.FromResult<BitFileManagerUploadTarget?>(new BitFileManagerUploadTarget
            {
                Url = $"https://store.example.com/up/{upload.Name}",
                Headers = new Dictionary<string, string> { ["x-ms-blob-type"] = "BlockBlob" },
                State = upload
            });
        }

        public override ValueTask<BitFileManagerItem> CompleteUploadAsync(BitFileManagerUploadTarget target, CancellationToken cancellationToken = default)
        {
            CompletedWith = cancellationToken;
            var upload = (BitFileManagerUpload)target.State!;
            return _store.UploadAsync(new BitFileManagerUpload
            {
                FolderId = upload.FolderId,
                Name = upload.Name,
                Size = upload.Size,
                Conflict = upload.Conflict,
                Existing = upload.Existing,
                Content = new MemoryStream(new byte[upload.Size])
            }, cancellationToken);
        }
    }
}
