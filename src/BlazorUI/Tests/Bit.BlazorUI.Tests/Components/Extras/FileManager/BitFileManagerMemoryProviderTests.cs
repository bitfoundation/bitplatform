using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FileManager;

/// <summary>
/// What is the in-memory provider's own (BL-56 §3), beyond the contract every provider keeps
/// (<see cref="BitFileManagerMemoryProviderContractTests"/>): ids that are never paths, the tree filled by path, the
/// permissions of the root, folders, files and read-only items, the failures and the waits it simulates, the search, the
/// names a kept copy takes, and when its changes are raised.
/// </summary>
[TestClass]
public sealed class BitFileManagerMemoryProviderTests
{
    [TestMethod]
    public void TheIds_AreGenerated_NeverPaths()
    {
        var provider = new BitFileManagerMemoryProvider("Files");

        var report = provider.AddFile("Documents/report.pdf");
        var documents = provider.Find("Documents")!;

        foreach (var id in new[] { provider.RootId, documents.Id, report.Id })
        {
            Assert.DoesNotContain("/", id);
            Assert.DoesNotContain("Files", id);
            Assert.DoesNotContain("Documents", id);
            Assert.DoesNotContain("report", id);
        }

        Assert.AreEqual(3, new[] { provider.RootId, documents.Id, report.Id }.Distinct().Count());
    }

    [TestMethod]
    public async Task AddingAFile_MakesTheFoldersOfItsPath_WhichFindReadsBack()
    {
        var provider = new BitFileManagerMemoryProvider();

        var file = provider.AddFile("A/B\\c.txt", size: 12);
        var b = provider.Find("A/B")!;

        Assert.AreEqual(b.Id, file.ParentId);
        Assert.AreEqual(12, file.Size);
        Assert.AreEqual(file.Id, provider.Find("/A//B/c.txt")?.Id);
        Assert.AreEqual(provider.RootId, provider.Find("")?.Id);
        Assert.IsNull(provider.Find("A/none"));
        Assert.IsNull(provider.Find("A/B/c.txt/deeper"));

        // A folder added again is the one already there.
        Assert.AreEqual(b.Id, provider.AddFolder("A/B").Id);
        CollectionAssert.AreEqual(new[] { "Files", "A", "B" }, (await provider.GetAncestorsAsync(file.Id)).Select(i => i.Name).ToArray());
    }

    [TestMethod]
    public void FillingTheTree_RefusesWhatTheTreeCannotTake()
    {
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFile("A/c.txt");

        Assert.ThrowsExactly<ArgumentException>(() => provider.AddFile("A/c.txt"));
        Assert.ThrowsExactly<ArgumentException>(() => provider.AddFile("A/c.txt/d.txt"));
        Assert.ThrowsExactly<ArgumentException>(() => provider.AddFolder("A/c.txt"));
        Assert.ThrowsExactly<ArgumentException>(() => provider.AddFile(""));
        Assert.ThrowsExactly<ArgumentException>(() => provider.AddFile("A/../x.txt"));
        Assert.ThrowsExactly<ArgumentException>(() => provider.AddFile("A/ x.txt"));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => provider.AddFile("A/y.txt", size: -1));
        Assert.ThrowsExactly<ArgumentException>(() => new BitFileManagerMemoryProvider(" "));
        Assert.ThrowsExactly<ArgumentException>(() => provider.SetReadOnly("no-such-id"));
    }

    [TestMethod]
    public async Task AFilesContent_IsWhatItWasGiven_OrTheAddressItWasGiven()
    {
        var provider = new BitFileManagerMemoryProvider();
        var text = provider.AddFile("a.txt", size: 999, contentType: "text/plain", content: Encoding.UTF8.GetBytes("hello"));
        var image = provider.AddFile("b.png", size: 2048, contentUrl: "https://store.test/b.png", thumbnailUrl: "https://store.test/b-small.png");
        var empty = provider.AddFile("c.bin");

        Assert.AreEqual(5, text.Size);
        await using (var content = await provider.OpenAsync(text.Id))
        {
            Assert.AreEqual("text/plain", content.ContentType);
            Assert.AreEqual("hello", await new StreamReader(content.Stream!).ReadToEndAsync());
            Assert.IsFalse(content.Stream!.CanWrite);
        }

        Assert.AreEqual(2048, image.Size);
        Assert.AreEqual("https://store.test/b-small.png", image.ThumbnailUrl);
        await using (var content = await provider.OpenAsync(image.Id))
        {
            Assert.AreEqual("https://store.test/b.png", content.Url);
            Assert.IsNull(content.Stream);
        }

        await using (var content = await provider.OpenAsync(empty.Id))
        {
            Assert.AreEqual(0, content.Stream!.Length);
        }

        var folder = await Assert.ThrowsExactlyAsync<BitFileManagerException>(async () => await provider.OpenAsync(provider.RootId));
        Assert.AreEqual(BitFileManagerErrorKind.NotSupported, folder.Kind);
    }

    [TestMethod]
    public async Task ThePermissions_SayWhatTheRootFoldersAndFilesTake()
    {
        var provider = new BitFileManagerMemoryProvider();
        var file = provider.AddFile("A/c.txt");
        var folder = provider.Find("A")!;
        var root = await provider.GetRootAsync();

        Assert.AreEqual(BitFileManagerPermissions.Read | BitFileManagerPermissions.Write, root.Permissions);
        Assert.AreEqual(BitFileManagerPermissions.All & ~BitFileManagerPermissions.Download, folder.Permissions);
        Assert.AreEqual(BitFileManagerPermissions.All & ~BitFileManagerPermissions.Write, file.Permissions);
    }

    [TestMethod]
    public async Task TheRoot_IsRenamedMovedDeletedAndCopiedByNobody()
    {
        var provider = new BitFileManagerMemoryProvider();
        var folder = provider.AddFolder("A");

        await AssertFailsAsync(BitFileManagerErrorKind.Denied, async () => await provider.RenameAsync(provider.RootId, "Other"));
        await AssertFailsAsync(BitFileManagerErrorKind.Denied, async () => await provider.DeleteAsync(provider.RootId));
        await AssertFailsAsync(BitFileManagerErrorKind.Denied, async () => await provider.MoveAsync(provider.RootId, folder.Id, BitFileManagerConflict.Fail));
        await AssertFailsAsync(BitFileManagerErrorKind.InvalidTarget, async () => await provider.CopyAsync(provider.RootId, folder.Id, BitFileManagerConflict.Fail));
    }

    [TestMethod]
    public async Task AReadOnlyFolder_AndEverythingInIt_CanBeReadAndCopied_ButNotChanged()
    {
        var provider = new BitFileManagerMemoryProvider();
        var file = provider.AddFile("Locked/Inner/c.txt", content: [1, 2, 3]);
        var locked = provider.Find("Locked")!;
        var inner = provider.Find("Locked/Inner")!;
        var open = provider.AddFolder("Open");
        var loose = provider.AddFile("loose.txt");

        provider.SetReadOnly(locked.Id);

        var lockedNow = (await provider.GetItemAsync(locked.Id))!;
        var fileNow = (await provider.GetItemAsync(file.Id))!;
        Assert.IsFalse(lockedNow.Allows(BitFileManagerPermissions.Write));
        Assert.IsFalse(lockedNow.Allows(BitFileManagerPermissions.Rename));
        Assert.IsTrue(fileNow.Allows(BitFileManagerPermissions.Read | BitFileManagerPermissions.Download | BitFileManagerPermissions.Copy));
        Assert.IsFalse(fileNow.Allows(BitFileManagerPermissions.Delete));
        Assert.IsFalse(fileNow.Allows(BitFileManagerPermissions.Move));

        await AssertFailsAsync(BitFileManagerErrorKind.Denied, async () => await provider.RenameAsync(file.Id, "d.txt"));
        await AssertFailsAsync(BitFileManagerErrorKind.Denied, async () => await provider.DeleteAsync(inner.Id));
        await AssertFailsAsync(BitFileManagerErrorKind.Denied, async () => await provider.MoveAsync(file.Id, open.Id, BitFileManagerConflict.Fail));
        await AssertFailsAsync(BitFileManagerErrorKind.Denied, async () => await provider.MoveAsync(loose.Id, inner.Id, BitFileManagerConflict.Fail));
        await AssertFailsAsync(BitFileManagerErrorKind.Denied, async () => await provider.CreateFolderAsync(inner.Id, "New"));
        await AssertFailsAsync(BitFileManagerErrorKind.Denied, async () => await provider.UploadAsync(new BitFileManagerUpload { FolderId = locked.Id, Name = "u.txt", Content = new MemoryStream() }));

        // A copy taken out of it is the copy's own folder's: writable.
        var copy = await provider.CopyAsync(file.Id, open.Id, BitFileManagerConflict.Fail);
        Assert.IsTrue(copy.Allows(BitFileManagerPermissions.Rename | BitFileManagerPermissions.Delete));

        provider.SetReadOnly(locked.Id, false);

        Assert.AreEqual("d.txt", (await provider.RenameAsync(file.Id, "d.txt")).Name);
        Assert.IsTrue((await provider.GetItemAsync(inner.Id))!.Allows(BitFileManagerPermissions.Delete | BitFileManagerPermissions.Write));
    }

    [TestMethod]
    public async Task AFolderHoldingAReadOnlyItem_IsNeitherDeletedNorReplaced()
    {
        var provider = new BitFileManagerMemoryProvider();
        var kept = provider.AddFile("Docs/Inner/kept.txt");
        provider.AddFile("Docs/loose.txt");
        var docs = provider.Find("Docs")!;
        var other = provider.AddFolder("Other/Docs");
        provider.SetReadOnly(kept.Id);
        var changes = new List<BitFileManagerChange>();
        provider.Changed += changes.Add;

        await AssertFailsAsync(BitFileManagerErrorKind.Denied, async () => await provider.DeleteAsync(docs.Id));
        await AssertFailsAsync(BitFileManagerErrorKind.Denied, async () => await provider.MoveAsync(other.Id, provider.RootId, BitFileManagerConflict.Replace));
        await AssertFailsAsync(BitFileManagerErrorKind.Denied, async () => await provider.CopyAsync(other.Id, provider.RootId, BitFileManagerConflict.Replace));

        Assert.IsEmpty(changes);
        Assert.AreEqual(kept.Id, provider.Find("Docs/Inner/kept.txt")?.Id);
        Assert.IsNotNull(provider.Find("Docs/loose.txt"));
        Assert.AreEqual(other.Id, provider.Find("Other/Docs")?.Id);

        provider.SetReadOnly(kept.Id, false);
        await provider.DeleteAsync(docs.Id);
        Assert.IsNull(provider.Find("Docs"));
    }

    [TestMethod]
    public void FillingTheTree_AddsNothingToAReadOnlyFolder()
    {
        var provider = new BitFileManagerMemoryProvider();
        var inner = provider.AddFolder("Locked/Inner");
        provider.SetReadOnly(provider.Find("Locked")!.Id);

        foreach (var add in new Action[]
        {
            () => provider.AddFile("Locked/a.txt"),
            () => provider.AddFile("Locked/Inner/a.txt"),
            () => provider.AddFile("Locked/New/a.txt"),
            () => provider.AddFolder("Locked/Inner/New"),
        })
        {
            Assert.AreEqual(BitFileManagerErrorKind.Denied, Assert.ThrowsExactly<BitFileManagerException>(add).Kind);
        }

        Assert.IsNull(provider.Find("Locked/New"));

        // A path that is there already adds nothing, so it is only read.
        Assert.AreEqual(inner.Id, provider.AddFolder("Locked/Inner").Id);
    }

    [TestMethod]
    public void MarkingAFolderReadOnly_ReportsItAndResetsWhatIsInIt_AndKeepsTheItemsItDidNotChange()
    {
        var provider = new BitFileManagerMemoryProvider();
        var folder = provider.AddFolder("A");
        var file = provider.AddFile("A/c.txt");
        var other = provider.AddFile("other.txt");
        var changes = new List<BitFileManagerChange>();
        provider.Changed += changes.Add;

        provider.SetReadOnly(folder.Id);
        provider.SetReadOnly(folder.Id);

        Assert.HasCount(2, changes);
        Assert.AreEqual(BitFileManagerChangeKind.Updated, changes[0].Kind);
        Assert.AreEqual(folder.Id, changes[0].ItemId);
        Assert.AreEqual(BitFileManagerChangeKind.Reset, changes[1].Kind);
        Assert.AreEqual(folder.Id, changes[1].FolderId);

        // An item whose permissions did not change is the very instance it was.
        Assert.AreSame(other, provider.Find("other.txt"));
        Assert.AreNotSame(file, provider.Find("A/c.txt"));
    }

    [TestMethod]
    public void HasFolders_FollowsTheFirstFolderInAndTheLastOneOut()
    {
        var provider = new BitFileManagerMemoryProvider();
        var folder = provider.AddFolder("A");
        provider.AddFile("A/c.txt");

        Assert.IsFalse(provider.Find("A")!.HasFolders);
        Assert.IsNull(provider.Find("A/c.txt")!.HasFolders);

        var changes = new List<BitFileManagerChange>();
        provider.Changed += changes.Add;

        provider.AddFolder("A/B");
        Assert.IsTrue(provider.Find("A")!.HasFolders);
        Assert.IsTrue(changes.Any(c => c.Kind == BitFileManagerChangeKind.Updated && c.ItemId == folder.Id && c.Item!.HasFolders == true));

        provider.AddFolder("A/C");
        Assert.AreEqual(1, changes.Count(c => c.ItemId == folder.Id));
    }

    [TestMethod]
    public async Task HasFolders_TurnsFalse_WhenTheLastFolderIsDeletedOrMovedOut()
    {
        var provider = new BitFileManagerMemoryProvider();
        var a = provider.AddFolder("A");
        var b = provider.AddFolder("A/B");
        var c = provider.AddFolder("A/C");

        await provider.DeleteAsync(b.Id);
        Assert.IsTrue((await provider.GetItemAsync(a.Id))!.HasFolders);

        await provider.MoveAsync(c.Id, provider.RootId, BitFileManagerConflict.Fail);
        Assert.IsFalse((await provider.GetItemAsync(a.Id))!.HasFolders);
    }

    [TestMethod]
    public async Task FailWith_MakesTheCallsItNamesThrowWhatItReturns()
    {
        var provider = new BitFileManagerMemoryProvider();
        var file = provider.AddFile("a.txt");
        var offline = new BitFileManagerException(BitFileManagerErrorKind.Unavailable, "The store is offline.");
        var asked = new List<(BitFileManagerOperationKind, string)>();
        provider.FailWith = (kind, id) =>
        {
            asked.Add((kind, id));
            return kind is BitFileManagerOperationKind.Rename or BitFileManagerOperationKind.List ? offline : null;
        };

        Assert.AreSame(offline, await Assert.ThrowsExactlyAsync<BitFileManagerException>(async () => await provider.RenameAsync(file.Id, "b.txt")));
        Assert.AreSame(offline, await Assert.ThrowsExactlyAsync<BitFileManagerException>(async () => { await foreach (var _ in provider.ListAsync(provider.RootId)) { } }));
        Assert.AreEqual("a.txt", (await provider.GetItemAsync(file.Id))?.Name);

        CollectionAssert.Contains(asked, (BitFileManagerOperationKind.Rename, file.Id));
        CollectionAssert.Contains(asked, (BitFileManagerOperationKind.List, provider.RootId));
        CollectionAssert.Contains(asked, (BitFileManagerOperationKind.Read, file.Id));
    }

    [TestMethod]
    public async Task TheLatency_IsWaitedBeforeEachCall_AndCanceledWithIt()
    {
        var provider = new BitFileManagerMemoryProvider { Latency = TimeSpan.FromHours(1) };
        provider.AddFolder("A");
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await provider.CreateFolderAsync(provider.RootId, "B", cancellation.Token));

        provider.Latency = TimeSpan.Zero;
        Assert.IsNull(provider.Find("B"));
        Assert.IsNotNull(await provider.GetItemAsync(provider.Find("A")!.Id));
    }

    [TestMethod]
    public async Task AFileLargerThanTheLimit_IsRefused_BeforeItIsReadWhenItSaysSo_AndAsItIsReadWhenItDoesNot()
    {
        var provider = new BitFileManagerMemoryProvider { MaxFileSize = 10 };

        var honest = new BitFileManagerUpload { FolderId = provider.RootId, Name = "big.bin", Size = 11, Content = new UnreadableStream() };
        await AssertFailsAsync(BitFileManagerErrorKind.TooLarge, async () => await provider.UploadAsync(honest));

        var lying = new BitFileManagerUpload { FolderId = provider.RootId, Name = "big.bin", Size = 1, Content = new MemoryStream(new byte[11]) };
        await AssertFailsAsync(BitFileManagerErrorKind.TooLarge, async () => await provider.UploadAsync(lying));

        Assert.IsNull(provider.Find("big.bin"));

        var fits = await provider.UploadAsync(new BitFileManagerUpload { FolderId = provider.RootId, Name = "ok.bin", Size = 10, Content = new MemoryStream(new byte[10]) });
        Assert.AreEqual(10, fits.Size);
    }

    [TestMethod]
    public async Task AnUploadRefusedOnItsFace_IsNeverRead()
    {
        var provider = new BitFileManagerMemoryProvider();
        var existing = provider.AddFile("a.txt");
        provider.AddFolder("Locked");
        provider.SetReadOnly(provider.Find("Locked")!.Id);

        await AssertFailsAsync(BitFileManagerErrorKind.Conflict, async () => await provider.UploadAsync(Unreadable(provider.RootId, "a.txt")));
        Assert.AreSame(existing, await provider.UploadAsync(Unreadable(provider.RootId, "a.txt", BitFileManagerConflict.Skip)));
        await AssertFailsAsync(BitFileManagerErrorKind.InvalidName, async () => await provider.UploadAsync(Unreadable(provider.RootId, "a/b.txt")));
        await AssertFailsAsync(BitFileManagerErrorKind.Denied, async () => await provider.UploadAsync(Unreadable(provider.Find("Locked")!.Id, "b.txt")));
        await AssertFailsAsync(BitFileManagerErrorKind.NotFound, async () => await provider.UploadAsync(Unreadable("no-such-id", "b.txt")));
        await AssertFailsAsync(BitFileManagerErrorKind.InvalidTarget, async () => await provider.UploadAsync(Unreadable(existing.Id, "b.txt")));

        await Assert.ThrowsExactlyAsync<ArgumentException>(async () => await provider.UploadAsync(new BitFileManagerUpload { FolderId = provider.RootId, Name = "x.txt" }));
    }

    [TestMethod]
    public async Task AnUpload_TakesTheDateAndTypeTheBrowserReported()
    {
        var clock = new Clock(new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero));
        var provider = new BitFileManagerMemoryProvider(timeProvider: clock);
        var modified = new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);

        var file = await provider.UploadAsync(new BitFileManagerUpload
        {
            FolderId = provider.RootId,
            Name = "photo.jpg",
            ContentType = "image/jpeg",
            Modified = modified,
            Content = new MemoryStream([1, 2]),
        });

        Assert.AreEqual(modified, file.Modified);
        Assert.AreEqual(clock.Now, file.Created);
        Assert.AreEqual("image/jpeg", file.ContentType);
    }

    [TestMethod]
    public async Task ACopy_IsCreatedNow_ButKeepsWhenItsContentWasLastChanged()
    {
        var clock = new Clock(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var provider = new BitFileManagerMemoryProvider(timeProvider: clock);
        var modified = new DateTimeOffset(2020, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var file = provider.AddFile("A/c.txt", modified: modified);
        var target = provider.AddFolder("B");

        clock.Now = clock.Now.AddDays(3);
        var copy = await provider.CopyAsync(provider.Find("A")!.Id, target.Id, BitFileManagerConflict.Fail);
        var copiedFile = provider.Find("B/A/c.txt")!;

        Assert.AreEqual(clock.Now, copy.Created);
        Assert.AreEqual(clock.Now, copiedFile.Created);
        Assert.AreEqual(modified, copiedFile.Modified);
        Assert.AreNotEqual(file.Id, copiedFile.Id);
    }

    [TestMethod]
    public async Task ACopyOfAFolder_IsReportedOnce_AsTheFolderItIs()
    {
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFile("A/B/c.txt");
        provider.AddFile("A/d.txt");
        var target = provider.AddFolder("T");
        var changes = new List<BitFileManagerChange>();
        provider.Changed += changes.Add;

        var copy = await provider.CopyAsync(provider.Find("A")!.Id, target.Id, BitFileManagerConflict.Fail);

        var created = changes.Where(c => c.Kind == BitFileManagerChangeKind.Created).ToList();
        Assert.HasCount(1, created);
        Assert.AreEqual(copy.Id, created[0].ItemId);
        Assert.IsTrue(created[0].Item!.HasFolders);
        Assert.IsTrue(changes.Any(c => c.Kind == BitFileManagerChangeKind.Updated && c.ItemId == target.Id && c.Item!.HasFolders == true));
    }

    [TestMethod]
    public async Task KeepingBoth_NumbersTheNameBeforeTheExtension_UpToTheFirstFreeNumber()
    {
        var provider = new BitFileManagerMemoryProvider();
        var a = provider.AddFile("Docs/a.txt");
        provider.AddFile("Docs/a (2).txt");
        var photos = provider.AddFolder("Docs/Photos");

        var copy = await provider.CopyAsync(a.Id, provider.Find("Docs")!.Id, BitFileManagerConflict.KeepBoth);
        var folderCopy = await provider.CopyAsync(photos.Id, provider.Find("Docs")!.Id, BitFileManagerConflict.KeepBoth);

        Assert.AreEqual("a (3).txt", copy.Name);
        Assert.AreEqual("Photos (2)", folderCopy.Name);
    }

    [TestMethod]
    public async Task KeepingBoth_OfTheLongestName_CutsItToFitTheNumber()
    {
        var provider = new BitFileManagerMemoryProvider();
        var name = new string('a', 251) + ".txt";
        var file = provider.AddFile("Docs/" + name);
        var other = provider.AddFolder("Other");

        var copy = await provider.CopyAsync(file.Id, file.ParentId!, BitFileManagerConflict.KeepBoth);
        var upload = await provider.UploadAsync(new BitFileManagerUpload { FolderId = file.ParentId!, Name = name, Content = new MemoryStream(), Conflict = BitFileManagerConflict.KeepBoth });
        provider.AddFile("Other/" + name);
        var moved = await provider.MoveAsync(file.Id, other.Id, BitFileManagerConflict.KeepBoth);

        Assert.AreEqual(new string('a', 247) + " (2).txt", copy.Name);
        Assert.AreEqual(new string('a', 247) + " (3).txt", upload.Name);
        Assert.AreEqual(new string('a', 247) + " (2).txt", moved.Name);
    }

    [TestMethod]
    public async Task AnUploadReplacingTheItemItNames_LeavesOneThatCameWhileItWasRead()
    {
        var provider = new BitFileManagerMemoryProvider();
        var shown = provider.AddFile("a.txt", content: [1]);
        BitFileManagerItem? newcomer = null;
        var content = new CallbackStream(() =>
        {
            provider.DeleteAsync(shown.Id).AsTask().GetAwaiter().GetResult();
            newcomer = provider.AddFile("a.txt", content: [2]);
        });

        var conflict = await AssertFailsAsync(BitFileManagerErrorKind.Conflict, async () => await provider.UploadAsync(new BitFileManagerUpload
        {
            FolderId = provider.RootId,
            Name = "a.txt",
            Content = content,
            Conflict = BitFileManagerConflict.Replace,
            Existing = shown,
        }));

        Assert.IsNotNull(newcomer);
        Assert.AreSame(newcomer, conflict.Existing);
        Assert.AreSame(newcomer, provider.Find("a.txt"));

        // One no longer the item agreed to is refused before the content is read.
        await AssertFailsAsync(BitFileManagerErrorKind.Conflict, async () => await provider.UploadAsync(new BitFileManagerUpload
        {
            FolderId = provider.RootId,
            Name = "a.txt",
            Content = new UnreadableStream(),
            Conflict = BitFileManagerConflict.Replace,
            Existing = shown,
        }));
    }

    [TestMethod]
    public async Task ACopyReplacingItself_LeavesItAsItIs()
    {
        var provider = new BitFileManagerMemoryProvider();
        var a = provider.AddFile("Docs/a.txt", content: [1]);

        var same = await provider.CopyAsync(a.Id, a.ParentId!, BitFileManagerConflict.Replace);

        Assert.AreSame(a, same);
        Assert.AreSame(a, provider.Find("Docs/a.txt"));
    }

    [TestMethod]
    public async Task Replacing_NeverPutsAFileForAFolder_NorAFolderForOneItIsInside()
    {
        var provider = new BitFileManagerMemoryProvider();
        var file = provider.AddFile("Other/Sub");
        var sub = provider.AddFolder("Docs/Sub");
        var nested = provider.AddFolder("Docs/Inner/Docs");

        var kind = await AssertFailsAsync(BitFileManagerErrorKind.Conflict, async () => await provider.MoveAsync(sub.Id, file.ParentId!, BitFileManagerConflict.Replace));
        Assert.AreEqual(file.Id, kind.Existing?.Id);

        // Docs/Inner/Docs into the root would replace the Docs it is inside of.
        await AssertFailsAsync(BitFileManagerErrorKind.Conflict, async () => await provider.MoveAsync(nested.Id, provider.RootId, BitFileManagerConflict.Replace));

        Assert.IsNotNull(provider.Find("Other/Sub"));
        Assert.IsNotNull(provider.Find("Docs/Inner/Docs"));
    }

    [TestMethod]
    public async Task AMoveIntoTheFolderItIsIn_ChangesNothing()
    {
        var provider = new BitFileManagerMemoryProvider();
        var a = provider.AddFile("Docs/a.txt");
        var changes = new List<BitFileManagerChange>();
        provider.Changed += changes.Add;

        Assert.AreSame(a, await provider.MoveAsync(a.Id, a.ParentId!, BitFileManagerConflict.Fail));
        Assert.AreSame(a, await provider.RenameAsync(a.Id, "a.txt"));
        Assert.IsEmpty(changes);
    }

    [TestMethod]
    public async Task TheSearch_IgnoresCaseAndDiacritics_AndGoesDownOnlyWhenAskedTo()
    {
        var provider = new BitFileManagerMemoryProvider();
        var resume = provider.AddFile("Docs/Résumé.pdf");
        var deep = provider.AddFile("Docs/Old/resume-2019.pdf");
        provider.AddFile("Docs/notes.txt");
        var folder = provider.AddFolder("Resumes");
        var docs = provider.Find("Docs")!;

        CollectionAssert.AreEquivalent(new[] { resume.Id, deep.Id, folder.Id }, await SearchAsync(provider, provider.RootId, "RESUME"));
        CollectionAssert.AreEquivalent(new[] { resume.Id }, await SearchAsync(provider, docs.Id, "résumé", recursive: false));
        CollectionAssert.AreEquivalent(new[] { resume.Id, deep.Id }, await SearchAsync(provider, docs.Id, "  resume "));
        Assert.IsEmpty(await SearchAsync(provider, provider.RootId, "   "));
        Assert.IsEmpty(await SearchAsync(provider, docs.Id, "Docs"));
    }

    [TestMethod]
    public async Task TheSearch_FindsAnAccentedName_WhicheverWayItsAccentsAreWritten()
    {
        var provider = new BitFileManagerMemoryProvider();
        var composed = provider.AddFile("R\u00E9sum\u00E9.pdf");
        var decomposed = provider.AddFile("Old/Re\u0301sume\u0301.pdf");
        var korean = provider.AddFile("\u1112\u1161\u11AB.txt");
        // Half an emoji, which no form of the text can be made of.
        provider.AddFile("broken\uD83D.txt");

        foreach (var text in new[] { "resume", "r\u00E9sum\u00E9", "re\u0301sume\u0301" })
        {
            CollectionAssert.AreEquivalent(new[] { composed.Id, decomposed.Id }, await SearchAsync(provider, provider.RootId, text));
        }

        CollectionAssert.AreEqual(new[] { korean.Id }, await SearchAsync(provider, provider.RootId, "\uD55C"));
        // An accent alone is no text to look for, rather than one every name holds.
        Assert.IsEmpty(await SearchAsync(provider, provider.RootId, "\u0301"));
    }

    [TestMethod]
    public void FillingTheTree_ReportsEachItemMade()
    {
        var provider = new BitFileManagerMemoryProvider();
        var changes = new List<BitFileManagerChange>();
        provider.Changed += changes.Add;

        var file = provider.AddFile("A/B/c.txt");

        var created = changes.Where(c => c.Kind == BitFileManagerChangeKind.Created).Select(c => c.Item!.Name).ToArray();
        CollectionAssert.AreEqual(new[] { "A", "B", "c.txt" }, created);
        Assert.AreEqual(file.Id, changes.Last().ItemId);
    }

    [TestMethod]
    public void AChange_IsRaisedOnceTheTreeIsLetGo()
    {
        var provider = new BitFileManagerMemoryProvider();
        var readFromAnotherThread = false;
        provider.Changed += change =>
        {
            // Another thread reading the tree would wait for good while the lock is held.
            readFromAnotherThread = Task.Run(() => provider.Find("a.txt")).Wait(TimeSpan.FromSeconds(10));
        };

        provider.AddFile("a.txt");

        Assert.IsTrue(readFromAnotherThread);
    }

    [TestMethod]
    public async Task ChangesMadeAtOnce_AreRaisedInTheOrderTheyWereMade()
    {
        var provider = new BitFileManagerMemoryProvider();
        var file = provider.AddFile("a.txt");
        var names = new List<string>();
        using var raising = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        provider.Changed += change =>
        {
            if (change.Item!.Name == "b.txt")
            {
                raising.Set();
                release.Wait(TimeSpan.FromSeconds(10));
            }

            lock (names) names.Add(change.Item.Name);
        };

        // The first rename is held in the middle of being raised while the second one is made.
        var first = Task.Run(async () => await provider.RenameAsync(file.Id, "b.txt"));
        Assert.IsTrue(raising.Wait(TimeSpan.FromSeconds(10)));
        await provider.RenameAsync(file.Id, "c.txt");
        release.Set();
        await first;

        CollectionAssert.AreEqual(new[] { "b.txt", "c.txt" }, names);
    }

    [TestMethod]
    public async Task AChangeAHandlerMakes_IsRaisedAfterTheOneItIsHandling_ToEveryHandler()
    {
        var provider = new BitFileManagerMemoryProvider();
        var file = provider.AddFile("a.txt");
        var names = new List<string>();
        provider.Changed += change =>
        {
            if (change.Item!.Name == "b.txt") provider.AddFile("made-by-a-handler.txt");
        };
        provider.Changed += change => names.Add(change.Item!.Name);

        await provider.RenameAsync(file.Id, "b.txt");

        CollectionAssert.AreEqual(new[] { "b.txt", "made-by-a-handler.txt" }, names);
    }

    [TestMethod]
    public async Task AHandlerThatThrows_FailsNoCall()
    {
        var provider = new BitFileManagerMemoryProvider();
        var file = provider.AddFile("a.txt");
        var seen = new List<BitFileManagerChangeKind>();
        provider.Changed += _ => throw new InvalidOperationException("The view is gone.");
        provider.Changed += change => seen.Add(change.Kind);

        await provider.RenameAsync(file.Id, "b.txt");
        await provider.DeleteAsync(file.Id);

        CollectionAssert.AreEqual(new[] { BitFileManagerChangeKind.Updated, BitFileManagerChangeKind.Deleted }, seen);
    }

    [TestMethod]
    public void ACaseSensitiveStore_TakesNamesThatDifferInCaseAlone()
    {
        var provider = new BitFileManagerMemoryProvider(nameComparer: StringComparer.Ordinal);

        provider.AddFile("a.txt");
        provider.AddFile("A.txt");

        Assert.AreSame(StringComparer.Ordinal, provider.NameComparer);
        Assert.AreNotEqual(provider.Find("a.txt")!.Id, provider.Find("A.txt")!.Id);
    }



    private static async Task<string[]> SearchAsync(BitFileManagerMemoryProvider provider, string folderId, string text, bool recursive = true)
    {
        var ids = new List<string>();
        await foreach (var item in provider.SearchAsync(folderId, new BitFileManagerSearch { Text = text, Recursive = recursive }))
        {
            ids.Add(item.Id);
        }

        return [.. ids];
    }

    private static BitFileManagerUpload Unreadable(string folderId, string name, BitFileManagerConflict conflict = BitFileManagerConflict.Fail)
        => new() { FolderId = folderId, Name = name, Size = 1, Content = new UnreadableStream(), Conflict = conflict };

    private static async Task<BitFileManagerException> AssertFailsAsync(BitFileManagerErrorKind kind, Func<Task> call)
    {
        var exception = await Assert.ThrowsExactlyAsync<BitFileManagerException>(call);
        Assert.AreEqual(kind, exception.Kind, exception.Message);

        return exception;
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    // An empty content that does something of the test's as it is read.
    private sealed class CallbackStream(Action onRead) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            onRead();

            return ValueTask.FromResult(0);
        }
    }

    // A file's content that fails the test the moment anything reads it.
    private sealed class UnreadableStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new AssertFailedException("The content was read.");
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => throw new AssertFailedException("The content was read.");
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
