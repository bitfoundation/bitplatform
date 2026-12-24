using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FileManager;

/// <summary>
/// The provider contract's own parts (BL-56 §3, §4): what BitFileManagerProvider does for a provider that implements
/// reading alone, the item and the small types around it, and the rules a name is held to.
/// </summary>
[TestClass]
public sealed class BitFileManagerProviderTests
{
    [TestMethod]
    public void AProviderThatOnlyReads_DeclaresNoCapabilities_AndComparesNamesWithoutCase()
    {
        var provider = Tree();

        Assert.AreEqual(BitFileManagerCapabilities.None, provider.Capabilities);
        Assert.AreSame(StringComparer.OrdinalIgnoreCase, provider.NameComparer);
    }

    [TestMethod]
    public async Task EachChangeAProviderDoesNotOverride_FailsAsNotSupported_NamingItsCapability()
    {
        var provider = Tree();
        var upload = new BitFileManagerUpload { FolderId = "r", Name = "x.txt", Content = new MemoryStream() };

        var calls = new (BitFileManagerCapabilities Capability, Func<Task> Call)[]
        {
            (BitFileManagerCapabilities.CreateFolder, async () => await provider.CreateFolderAsync("r", "x")),
            (BitFileManagerCapabilities.Rename, async () => await provider.RenameAsync("g", "x")),
            (BitFileManagerCapabilities.Delete, async () => await provider.DeleteAsync("g")),
            (BitFileManagerCapabilities.Move, async () => await provider.MoveAsync("g", "r", BitFileManagerConflict.Fail)),
            (BitFileManagerCapabilities.Copy, async () => await provider.CopyAsync("g", "r", BitFileManagerConflict.Fail)),
            (BitFileManagerCapabilities.Upload, async () => await provider.UploadAsync(upload)),
            (BitFileManagerCapabilities.Upload, async () => await provider.CompleteUploadAsync(new BitFileManagerUploadTarget { Url = "https://store.test/x" })),
            (BitFileManagerCapabilities.Download, async () => await provider.OpenAsync("g")),
        };

        foreach (var (capability, call) in calls)
        {
            var exception = await Assert.ThrowsExactlyAsync<NotSupportedException>(call);
            StringAssert.Contains(exception.Message, capability.ToString());
        }

        var search = Assert.ThrowsExactly<NotSupportedException>(() => provider.SearchAsync("r", new BitFileManagerSearch { Text = "x" }));
        StringAssert.Contains(search.Message, nameof(BitFileManagerCapabilities.Search));
    }

    [TestMethod]
    public async Task AProviderGivesNoUploadTarget_ByDefault_SoFilesAreStreamedThroughIt()
    {
        var target = await Tree().GetUploadTargetAsync(new BitFileManagerUpload { FolderId = "r", Name = "x.txt" });

        Assert.IsNull(target);
    }

    [TestMethod]
    public async Task TheAncestors_AreReadFromTheRootDown_ThroughTheParents()
    {
        var provider = Tree();

        CollectionAssert.AreEqual(new[] { "r", "a", "b" }, (await provider.GetAncestorsAsync("f")).Select(i => i.Id).ToArray());
        CollectionAssert.AreEqual(new[] { "r" }, (await provider.GetAncestorsAsync("a")).Select(i => i.Id).ToArray());
        Assert.IsEmpty(await provider.GetAncestorsAsync("r"));
    }

    [TestMethod]
    public async Task TheAncestorsOfAnUnknownItem_FailAsNotFound()
    {
        var exception = await Assert.ThrowsExactlyAsync<BitFileManagerException>(async () => await Tree().GetAncestorsAsync("nowhere"));

        Assert.AreEqual(BitFileManagerErrorKind.NotFound, exception.Kind);
    }

    [TestMethod]
    public async Task TheAncestors_StopAtAFolderTheProviderCannotRead_AndAtAFolderSeenBefore()
    {
        // An orphan: its folder is gone, or the user may not see it.
        var orphaned = new ReadingProvider(FolderItem("r", null), FileItem("o", "gone"));
        Assert.IsEmpty(await orphaned.GetAncestorsAsync("o"));

        // A broken store whose folders are each other's parents: the walk ends instead of going round.
        var circular = new ReadingProvider(FolderItem("r", null), FolderItem("x", "y"), FolderItem("y", "x"));
        CollectionAssert.AreEqual(new[] { "y" }, (await circular.GetAncestorsAsync("x")).Select(i => i.Id).ToArray());
    }

    [TestMethod]
    public async Task TheFoldersOfAFolder_AreItsListingLessItsFiles()
    {
        var folders = new List<string>();
        await foreach (var item in Tree().ListFoldersAsync("a"))
        {
            folders.Add(item.Id);
        }

        CollectionAssert.AreEqual(new[] { "b" }, folders);
    }

    [TestMethod]
    public void OnChanged_RaisesChanged_WithTheChangeItWasGiven()
    {
        var provider = Tree();
        var raised = new List<BitFileManagerChange>();
        provider.Changed += raised.Add;

        var change = BitFileManagerChange.Reset("a");
        provider.Raise(change);

        Assert.HasCount(1, raised);
        Assert.AreSame(change, raised[0]);
    }

    [TestMethod]
    public void AHandlerThatThrows_FailsNobodyElse_AndIsToldToListAgain()
    {
        var provider = Tree();
        var failing = new List<BitFileManagerChange>();
        var next = new List<BitFileManagerChange>();
        provider.Changed += change =>
        {
            failing.Add(change);
            throw new InvalidOperationException("The view is gone.");
        };
        provider.Changed += next.Add;

        var change = BitFileManagerChange.Created(FileItem("n", "r"));
        provider.Raise(change);

        Assert.HasCount(2, failing);
        Assert.AreSame(change, failing[0]);
        Assert.AreEqual(BitFileManagerChangeKind.Reset, failing[1].Kind);
        Assert.IsNull(failing[1].FolderId);
        Assert.HasCount(1, next);
        Assert.AreSame(change, next[0]);
    }

    [TestMethod]
    public void AnItem_AllowsEverything_UnlessItsPermissionsSayOtherwise()
    {
        var item = FileItem("f", "r");
        Assert.AreEqual(BitFileManagerPermissions.All, item.Permissions);
        Assert.IsTrue(item.Allows(BitFileManagerPermissions.Rename | BitFileManagerPermissions.Delete));

        var readOnly = item with { Permissions = BitFileManagerPermissions.Read | BitFileManagerPermissions.Download };
        Assert.IsTrue(readOnly.Allows(BitFileManagerPermissions.Download));
        Assert.IsFalse(readOnly.Allows(BitFileManagerPermissions.Download | BitFileManagerPermissions.Delete));
        Assert.AreEqual("f", readOnly.Id);
        Assert.AreNotEqual(item, readOnly);
    }

    [TestMethod]
    public void AnException_ShowsTheUserOnlyWhatTheProviderWroteForThem()
    {
        var plain = new BitFileManagerException(BitFileManagerErrorKind.Denied);
        Assert.AreEqual(BitFileManagerErrorKind.Denied, plain.Kind);
        Assert.IsNull(plain.UserMessage);
        Assert.IsFalse(string.IsNullOrWhiteSpace(plain.Message));

        var existing = FileItem("f", "r");
        var inner = new IOException("disk full");
        var written = new BitFileManagerException(BitFileManagerErrorKind.Conflict, "Pick another name.", existing, inner);
        Assert.AreEqual("Pick another name.", written.UserMessage);
        Assert.AreEqual("Pick another name.", written.Message);
        Assert.AreSame(existing, written.Existing);
        Assert.AreSame(inner, written.InnerException);
    }

    [TestMethod]
    public async Task Content_IsAnAddressOrAStream_AndDisposingItDisposesTheStream()
    {
        var url = BitFileManagerContent.FromUrl("https://store.test/f", "text/plain", "f.txt");
        Assert.AreEqual("https://store.test/f", url.Url);
        Assert.IsNull(url.Stream);
        Assert.AreEqual("text/plain", url.ContentType);
        Assert.AreEqual("f.txt", url.FileName);
        await url.DisposeAsync();

        var stream = new MemoryStream([1, 2, 3]);
        var content = BitFileManagerContent.FromStream(stream);
        Assert.IsNull(content.Url);
        Assert.AreSame(stream, content.Stream);
        await content.DisposeAsync();
        Assert.IsFalse(stream.CanRead);

        Assert.ThrowsExactly<ArgumentException>(() => BitFileManagerContent.FromUrl(" "));
        Assert.ThrowsExactly<ArgumentNullException>(() => BitFileManagerContent.FromStream(null!));
    }

    [TestMethod]
    public void AChange_SaysWhichFolderItTouched()
    {
        var item = FileItem("f", "b");

        var created = BitFileManagerChange.Created(item);
        Assert.AreEqual(BitFileManagerChangeKind.Created, created.Kind);
        Assert.AreEqual("b", created.FolderId);
        Assert.AreEqual("f", created.ItemId);
        Assert.AreSame(item, created.Item);
        Assert.IsNull(created.OldFolderId);

        var moved = BitFileManagerChange.Updated(item, "a");
        Assert.AreEqual(BitFileManagerChangeKind.Updated, moved.Kind);
        Assert.AreEqual("b", moved.FolderId);
        Assert.AreEqual("a", moved.OldFolderId);

        var deleted = BitFileManagerChange.Deleted("f", "b");
        Assert.AreEqual(BitFileManagerChangeKind.Deleted, deleted.Kind);
        Assert.AreEqual("f", deleted.ItemId);
        Assert.AreEqual("b", deleted.FolderId);
        Assert.IsNull(deleted.Item);

        var reset = BitFileManagerChange.Reset();
        Assert.AreEqual(BitFileManagerChangeKind.Reset, reset.Kind);
        Assert.IsNull(reset.FolderId);
        Assert.IsNull(reset.ItemId);
    }

    [TestMethod,
        DataRow(null, nameof(BitFileManagerNameProblem.Empty)),
        DataRow("", nameof(BitFileManagerNameProblem.Empty)),
        DataRow("   ", nameof(BitFileManagerNameProblem.Empty)),
        DataRow(".", nameof(BitFileManagerNameProblem.Dots)),
        DataRow("..", nameof(BitFileManagerNameProblem.Dots)),
        DataRow(" lead", nameof(BitFileManagerNameProblem.Spaces)),
        DataRow("trail ", nameof(BitFileManagerNameProblem.Spaces)),
        DataRow("a/b", nameof(BitFileManagerNameProblem.Separator)),
        DataRow("a\\b", nameof(BitFileManagerNameProblem.Separator)),
        DataRow("a\u0001b", nameof(BitFileManagerNameProblem.Control)),
        DataRow("a\tb", nameof(BitFileManagerNameProblem.Control))]
    public void ANameBreakingARule_IsRefused_ForThatRule(string? name, string problem)
    {
        // The rules are internal, so a row names the one it expects.
        Assert.AreEqual(problem, BitFileManagerNames.Check(name)?.ToString());
    }

    [TestMethod,
        DataRow("report.pdf"),
        DataRow(".gitignore"),
        DataRow("..."),
        DataRow("two words"),
        DataRow("Résumé.pdf"),
        DataRow("گزارش.txt")]
    public void ANameBreakingNoRule_IsTaken(string name)
    {
        Assert.IsNull(BitFileManagerNames.Check(name));
        Assert.IsNull(BitFileManagerNames.Check(new string('a', BitFileManagerNames.MaxLength)));
        Assert.AreEqual(BitFileManagerNameProblem.TooLong, BitFileManagerNames.Check(new string('a', BitFileManagerNames.MaxLength + 1)));
    }

    [TestMethod,
        DataRow("report.pdf", 2, false, "report (2).pdf"),
        DataRow("archive.tar.gz", 3, false, "archive.tar (3).gz"),
        DataRow("notes", 2, false, "notes (2)"),
        DataRow(".gitignore", 2, false, ".gitignore (2)"),
        DataRow("v1.2", 2, true, "v1.2 (2)"),
        DataRow("Photos", 10, true, "Photos (10)")]
    public void ANumberedName_PutsTheNumberBeforeAFilesExtension(string name, int number, bool isFolder, string expected)
    {
        Assert.AreEqual(expected, BitFileManagerNames.Numbered(name, number, isFolder));
    }

    [TestMethod]
    public void ANumberedName_IsCutToTheLongestNameThereCanBe()
    {
        const int max = BitFileManagerNames.MaxLength;
        var file = new string('a', max - 4) + ".txt";

        Assert.AreEqual(new string('a', max - 8) + " (2).txt", BitFileManagerNames.Numbered(file, 2, false));
        Assert.AreEqual(new string('a', max - 10) + " (100).txt", BitFileManagerNames.Numbered(file, 100, false));
        Assert.AreEqual(new string('a', max - 4) + " (2)", BitFileManagerNames.Numbered(new string('a', max), 2, true));

        // One that just fits is not cut.
        var fits = new string('a', max - 8);
        Assert.AreEqual(fits + " (2).txt", BitFileManagerNames.Numbered(fits + ".txt", 2, false));

        // An extension with no room beside it is cut with the rest.
        var extension = "a." + new string('b', max - 2);
        Assert.AreEqual(extension[..(max - 4)] + " (2)", BitFileManagerNames.Numbered(extension, 2, false));

        // The two halves of an emoji go together: here the cut falls between them.
        var emoji = new string('a', max - 9) + "\U0001F600" + "aaa.txt";
        Assert.AreEqual(new string('a', max - 9) + " (2).txt", BitFileManagerNames.Numbered(emoji, 2, false));
    }



    private static BitFileManagerItem FolderItem(string id, string? parentId) => new() { Id = id, ParentId = parentId, Name = id, IsFolder = true };

    private static BitFileManagerItem FileItem(string id, string parentId) => new() { Id = id, ParentId = parentId, Name = id + ".txt", Size = 1 };

    // r / a / b / f, and a / g.
    private static ReadingProvider Tree() => new(FolderItem("r", null), FolderItem("a", "r"), FolderItem("b", "a"), FileItem("f", "b"), FileItem("g", "a"));

    // A provider of reading alone, over the items it is given.
    private sealed class ReadingProvider(params BitFileManagerItem[] items) : BitFileManagerProvider
    {
        private readonly Dictionary<string, BitFileManagerItem> _items = items.ToDictionary(i => i.Id);

        public override ValueTask<BitFileManagerItem> GetRootAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(_items.Values.First(i => i.ParentId is null));

        public override ValueTask<BitFileManagerItem?> GetItemAsync(string id, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(_items.GetValueOrDefault(id));

        public override async IAsyncEnumerable<BitFileManagerItem> ListAsync(string folderId, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var item in _items.Values.Where(i => i.ParentId == folderId))
            {
                await Task.Yield();
                yield return item;
            }
        }

        public void Raise(BitFileManagerChange change) => OnChanged(change);
    }
}
