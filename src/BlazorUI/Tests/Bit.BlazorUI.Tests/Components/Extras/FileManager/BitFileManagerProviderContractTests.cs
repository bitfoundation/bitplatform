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
/// What every BitFileManagerProvider promises a file manager (BL-56 §3), checked through the contract alone, so any
/// provider can be held to it by a test class deriving from this one: ids that hold, names checked, refusals typed,
/// conflicts settled as asked, changes reported, and calls at once all landing. A provider is filled through its own
/// CreateFolderAsync and UploadAsync, and a test of a capability it does not declare is inconclusive rather than failed.
/// Nothing here cancels a call: a provider that ignores the token is still correct, only slower to stop.
/// </summary>
public abstract class BitFileManagerProviderContractTests
{
    /// <summary>A new, empty provider.</summary>
    protected abstract BitFileManagerProvider CreateProvider();

    [TestMethod]
    public async Task TheRoot_IsAFolderWithNoParent_ReadTheSameWayById()
    {
        var provider = CreateProvider();

        var root = await provider.GetRootAsync();

        Assert.IsTrue(root.IsFolder);
        Assert.IsNull(root.ParentId);
        Assert.AreEqual(root.Id, (await provider.GetItemAsync(root.Id))?.Id);
        Assert.IsEmpty(await provider.GetAncestorsAsync(root.Id));
    }

    [TestMethod]
    public async Task AnUnknownId_ReadsAsNull_AndFailsAsNotFoundWhereAnItemIsNeeded()
    {
        var provider = CreateProvider();

        Assert.IsNull(await provider.GetItemAsync("no-such-id"));
        await AssertFailsAsync(BitFileManagerErrorKind.NotFound, async () => await provider.GetAncestorsAsync("no-such-id"));
        await AssertFailsAsync(BitFileManagerErrorKind.NotFound, async () => await ListAsync(provider, "no-such-id"));
    }

    [TestMethod]
    public async Task AFolderCreated_IsListedInItsParent_WhichNoLongerSaysItHasNoFolders()
    {
        var tree = await SeedAsync();

        Assert.AreEqual(tree.Root.Id, tree.Docs.ParentId);
        Assert.IsTrue(tree.Docs.IsFolder);
        CollectionAssert.AreEquivalent(new[] { "Docs", "Other" }, await NamesAsync(tree.Provider, tree.Root.Id));

        var root = await tree.Provider.GetRootAsync();
        Assert.AreNotEqual(false, root.HasFolders);
    }

    [TestMethod]
    public async Task AnItem_ReadsTheSame_WhereverItIsReadFrom()
    {
        var tree = await SeedAsync();

        var listed = (await ListAsync(tree.Provider, tree.Sub.Id)).Single();
        var read = await tree.Provider.GetItemAsync(listed.Id);

        Assert.AreEqual("c.txt", listed.Name);
        Assert.AreEqual(listed.Id, read?.Id);
        Assert.AreEqual(listed.Name, read?.Name);
        Assert.AreEqual(tree.Sub.Id, read?.ParentId);
        Assert.IsFalse(listed.IsFolder);
        // The size is null where the provider does not know it.
        if (listed.Size is { } size) Assert.AreEqual(3, size);
        CollectionAssert.AreEqual(new[] { tree.Root.Id, tree.Docs.Id, tree.Sub.Id },
                                  (await tree.Provider.GetAncestorsAsync(listed.Id)).Select(i => i.Id).ToArray());
    }

    [TestMethod]
    public async Task TheFoldersOfAFolder_AreItsFoldersAlone()
    {
        var tree = await SeedAsync();

        var folders = new List<string>();
        await foreach (var folder in tree.Provider.ListFoldersAsync(tree.Docs.Id))
        {
            folders.Add(folder.Name);
        }

        CollectionAssert.AreEqual(new[] { "Sub" }, folders);
    }

    [TestMethod,
        DataRow(""),
        DataRow(" "),
        DataRow("."),
        DataRow(".."),
        DataRow("a/b"),
        DataRow("a\\b"),
        DataRow("a\u0001b"),
        DataRow(" lead"),
        DataRow("trail ")]
    public async Task ANameNoStoreTakes_IsRefused_AndNothingChanges(string name)
    {
        var tree = await SeedAsync();
        Require(tree.Provider, BitFileManagerCapabilities.Rename);
        var a = await ItemAsync(tree.Provider, tree.Docs.Id, "a.txt");

        await AssertFailsAsync(BitFileManagerErrorKind.InvalidName, async () => await tree.Provider.CreateFolderAsync(tree.Root.Id, name));
        await AssertFailsAsync(BitFileManagerErrorKind.InvalidName, async () => await tree.Provider.RenameAsync(a.Id, name));

        CollectionAssert.AreEquivalent(new[] { "Docs", "Other" }, await NamesAsync(tree.Provider, tree.Root.Id));
        Assert.AreEqual("a.txt", (await tree.Provider.GetItemAsync(a.Id))?.Name);
    }

    [TestMethod]
    public async Task ANameTaken_IsAConflict_ThatNamesTheItemInTheWay()
    {
        var tree = await SeedAsync();
        var taken = tree.Provider.NameComparer.Equals("Docs", "DOCS") ? "DOCS" : "Docs";

        var conflict = await AssertFailsAsync(BitFileManagerErrorKind.Conflict, async () => await tree.Provider.CreateFolderAsync(tree.Root.Id, taken));

        Assert.AreEqual(tree.Docs.Id, conflict.Existing?.Id);
        CollectionAssert.AreEquivalent(new[] { "Docs", "Other" }, await NamesAsync(tree.Provider, tree.Root.Id));
    }

    [TestMethod]
    public async Task ARename_KeepsTheId_AndRefusesASiblingsName()
    {
        var tree = await SeedAsync();
        Require(tree.Provider, BitFileManagerCapabilities.Rename);
        var a = await ItemAsync(tree.Provider, tree.Docs.Id, "a.txt");

        var renamed = await tree.Provider.RenameAsync(a.Id, "z.txt");
        Assert.AreEqual(a.Id, renamed.Id);
        Assert.AreEqual("z.txt", renamed.Name);
        CollectionAssert.AreEquivalent(new[] { "z.txt", "b.txt", "Sub" }, await NamesAsync(tree.Provider, tree.Docs.Id));

        var conflict = await AssertFailsAsync(BitFileManagerErrorKind.Conflict, async () => await tree.Provider.RenameAsync(a.Id, "b.txt"));
        Assert.AreEqual("b.txt", conflict.Existing?.Name);
        Assert.AreEqual("z.txt", (await tree.Provider.GetItemAsync(a.Id))?.Name);

        if (tree.Provider.NameComparer.Equals("z.txt", "Z.TXT"))
        {
            // A rename of the case alone is the item's own name, which is no conflict.
            Assert.AreEqual("Z.TXT", (await tree.Provider.RenameAsync(a.Id, "Z.TXT")).Name);
        }
    }

    [TestMethod]
    public async Task ADelete_TakesAFolderAway_WithEverythingInIt()
    {
        var tree = await SeedAsync();
        Require(tree.Provider, BitFileManagerCapabilities.Delete);
        var c = await ItemAsync(tree.Provider, tree.Sub.Id, "c.txt");

        await tree.Provider.DeleteAsync(tree.Docs.Id);

        CollectionAssert.AreEqual(new[] { "Other" }, await NamesAsync(tree.Provider, tree.Root.Id));
        Assert.IsNull(await tree.Provider.GetItemAsync(tree.Docs.Id));
        Assert.IsNull(await tree.Provider.GetItemAsync(tree.Sub.Id));
        Assert.IsNull(await tree.Provider.GetItemAsync(c.Id));
    }

    [TestMethod]
    public async Task AMove_KeepsTheId_AndPutsTheItemInItsNewFolder()
    {
        var tree = await SeedAsync();
        Require(tree.Provider, BitFileManagerCapabilities.Move);

        var moved = await tree.Provider.MoveAsync(tree.Sub.Id, tree.Other.Id, BitFileManagerConflict.Fail);

        Assert.AreEqual(tree.Sub.Id, moved.Id);
        Assert.AreEqual(tree.Other.Id, moved.ParentId);
        CollectionAssert.AreEquivalent(new[] { "a.txt", "b.txt" }, await NamesAsync(tree.Provider, tree.Docs.Id));
        CollectionAssert.AreEqual(new[] { "Sub" }, await NamesAsync(tree.Provider, tree.Other.Id));
        CollectionAssert.AreEqual(new[] { "c.txt" }, await NamesAsync(tree.Provider, tree.Sub.Id));
    }

    [TestMethod]
    public async Task AFolder_CannotBeMovedOrCopiedIntoItselfOrAFolderInsideIt()
    {
        var tree = await SeedAsync();
        Require(tree.Provider, BitFileManagerCapabilities.Move | BitFileManagerCapabilities.Copy);

        foreach (var target in new[] { tree.Docs.Id, tree.Sub.Id })
        {
            await AssertFailsAsync(BitFileManagerErrorKind.InvalidTarget, async () => await tree.Provider.MoveAsync(tree.Docs.Id, target, BitFileManagerConflict.Fail));
            await AssertFailsAsync(BitFileManagerErrorKind.InvalidTarget, async () => await tree.Provider.CopyAsync(tree.Docs.Id, target, BitFileManagerConflict.Fail));
        }

        CollectionAssert.AreEquivalent(new[] { "Docs", "Other" }, await NamesAsync(tree.Provider, tree.Root.Id));
        CollectionAssert.AreEqual(new[] { "c.txt" }, await NamesAsync(tree.Provider, tree.Sub.Id));
    }

    [TestMethod]
    public async Task AMoveOntoANameTaken_IsSettledTheWayItWasAskedFor()
    {
        var tree = await SeedAsync();
        Require(tree.Provider, BitFileManagerCapabilities.Move | BitFileManagerCapabilities.Rename | BitFileManagerCapabilities.Download);
        var a = await ItemAsync(tree.Provider, tree.Docs.Id, "a.txt");
        var inOther = await UploadTextAsync(tree.Provider, tree.Other.Id, "a.txt", "other");

        var conflict = await AssertFailsAsync(BitFileManagerErrorKind.Conflict, async () => await tree.Provider.MoveAsync(a.Id, tree.Other.Id, BitFileManagerConflict.Fail));
        Assert.AreEqual(inOther.Id, conflict.Existing?.Id);
        Assert.AreEqual(tree.Docs.Id, (await tree.Provider.GetItemAsync(a.Id))?.ParentId);

        var skipped = await tree.Provider.MoveAsync(a.Id, tree.Other.Id, BitFileManagerConflict.Skip);
        Assert.AreEqual(inOther.Id, skipped.Id);
        Assert.AreEqual(tree.Docs.Id, (await tree.Provider.GetItemAsync(a.Id))?.ParentId);

        var kept = await tree.Provider.MoveAsync(a.Id, tree.Other.Id, BitFileManagerConflict.KeepBoth);
        Assert.AreEqual(a.Id, kept.Id);
        Assert.AreNotEqual("a.txt", kept.Name);
        CollectionAssert.AreEquivalent(new[] { "a.txt", kept.Name }, await NamesAsync(tree.Provider, tree.Other.Id));

        var b = await ItemAsync(tree.Provider, tree.Docs.Id, "b.txt");
        await tree.Provider.RenameAsync(b.Id, "a.txt");
        var replaced = await tree.Provider.MoveAsync(b.Id, tree.Other.Id, BitFileManagerConflict.Replace);
        Assert.AreEqual(b.Id, replaced.Id);
        Assert.AreEqual("a.txt", replaced.Name);
        Assert.IsNull(await tree.Provider.GetItemAsync(inOther.Id));
        Assert.AreEqual("b", await ReadTextAsync(tree.Provider, replaced.Id));
    }

    [TestMethod]
    public async Task ACopy_IsANewItemOfTheSameContent_AFolderWithEverythingInIt()
    {
        var tree = await SeedAsync();
        Require(tree.Provider, BitFileManagerCapabilities.Copy | BitFileManagerCapabilities.Download);
        var a = await ItemAsync(tree.Provider, tree.Docs.Id, "a.txt");

        var copy = await tree.Provider.CopyAsync(a.Id, tree.Other.Id, BitFileManagerConflict.Fail);
        Assert.AreNotEqual(a.Id, copy.Id);
        Assert.AreEqual("a.txt", copy.Name);
        Assert.AreEqual(tree.Other.Id, copy.ParentId);
        Assert.AreEqual("a", await ReadTextAsync(tree.Provider, copy.Id));
        Assert.AreEqual(tree.Docs.Id, (await tree.Provider.GetItemAsync(a.Id))?.ParentId);

        var folderCopy = await tree.Provider.CopyAsync(tree.Sub.Id, tree.Other.Id, BitFileManagerConflict.Fail);
        Assert.AreNotEqual(tree.Sub.Id, folderCopy.Id);
        var c = await ItemAsync(tree.Provider, tree.Sub.Id, "c.txt");
        var cCopy = await ItemAsync(tree.Provider, folderCopy.Id, "c.txt");
        Assert.AreNotEqual(c.Id, cCopy.Id);
        Assert.AreEqual("c-c", await ReadTextAsync(tree.Provider, cCopy.Id));
        CollectionAssert.AreEqual(new[] { "c.txt" }, await NamesAsync(tree.Provider, tree.Sub.Id));
    }

    [TestMethod]
    public async Task ACopyIntoItsOwnFolder_KeepsBoth_WhenAskedTo()
    {
        var tree = await SeedAsync();
        Require(tree.Provider, BitFileManagerCapabilities.Copy);
        var a = await ItemAsync(tree.Provider, tree.Docs.Id, "a.txt");

        await AssertFailsAsync(BitFileManagerErrorKind.Conflict, async () => await tree.Provider.CopyAsync(a.Id, tree.Docs.Id, BitFileManagerConflict.Fail));
        var copy = await tree.Provider.CopyAsync(a.Id, tree.Docs.Id, BitFileManagerConflict.KeepBoth);

        Assert.AreNotEqual(a.Id, copy.Id);
        Assert.AreNotEqual("a.txt", copy.Name);
        CollectionAssert.AreEquivalent(new[] { "a.txt", copy.Name, "b.txt", "Sub" }, await NamesAsync(tree.Provider, tree.Docs.Id));
    }

    [TestMethod]
    public async Task AnUpload_StoresWhatWasSent_AndReportsItsProgress()
    {
        var tree = await SeedAsync();
        Require(tree.Provider, BitFileManagerCapabilities.Download);
        var bytes = Encoding.UTF8.GetBytes(new string('x', 200_000));
        var progress = new Recorded();

        var file = await tree.Provider.UploadAsync(new BitFileManagerUpload
        {
            FolderId = tree.Other.Id,
            Name = "big.txt",
            Size = bytes.Length,
            ContentType = "text/plain",
            Content = new MemoryStream(bytes),
            Progress = progress,
        });

        Assert.AreEqual("big.txt", file.Name);
        Assert.AreEqual(tree.Other.Id, file.ParentId);
        if (file.Size is { } size) Assert.AreEqual(bytes.Length, size);
        Assert.AreEqual(new string('x', 200_000), await ReadTextAsync(tree.Provider, file.Id));

        // Progress is optional, but what is reported only grows, up to the whole file.
        if (progress.Values.Count > 0)
        {
            CollectionAssert.AreEqual(progress.Values.OrderBy(v => v).ToArray(), progress.Values.ToArray());
            Assert.AreEqual(bytes.Length, progress.Values[^1]);
        }
    }

    [TestMethod]
    public async Task AnUploadOntoANameTaken_IsSettledTheWayItWasAskedFor()
    {
        var tree = await SeedAsync();
        Require(tree.Provider, BitFileManagerCapabilities.Download);
        var a = await ItemAsync(tree.Provider, tree.Docs.Id, "a.txt");

        var conflict = await AssertFailsAsync(BitFileManagerErrorKind.Conflict, async () => await UploadTextAsync(tree.Provider, tree.Docs.Id, "a.txt", "new"));
        Assert.AreEqual(a.Id, conflict.Existing?.Id);

        var skipped = await UploadTextAsync(tree.Provider, tree.Docs.Id, "a.txt", "new", BitFileManagerConflict.Skip);
        Assert.AreEqual(a.Id, skipped.Id);
        Assert.AreEqual("a", await ReadTextAsync(tree.Provider, a.Id));

        var kept = await UploadTextAsync(tree.Provider, tree.Docs.Id, "a.txt", "kept", BitFileManagerConflict.KeepBoth);
        Assert.AreNotEqual("a.txt", kept.Name);
        Assert.AreEqual("kept", await ReadTextAsync(tree.Provider, kept.Id));

        var replaced = await UploadTextAsync(tree.Provider, tree.Docs.Id, "a.txt", "replaced", BitFileManagerConflict.Replace);
        Assert.AreEqual("a.txt", replaced.Name);
        Assert.AreEqual("replaced", await ReadTextAsync(tree.Provider, replaced.Id));
        Assert.AreEqual(1, (await NamesAsync(tree.Provider, tree.Docs.Id)).Count(n => n == "a.txt"));
    }

    [TestMethod]
    public async Task AnUploadReplacingTheItemItNames_LeavesAnotherOneInItsPlaceAlone()
    {
        var tree = await SeedAsync();
        var shown = await ItemAsync(tree.Provider, tree.Docs.Id, "a.txt");
        var newcomer = await UploadTextAsync(tree.Provider, tree.Docs.Id, "a.txt", "newcomer", BitFileManagerConflict.Replace);

        var conflict = await AssertFailsAsync(BitFileManagerErrorKind.Conflict, async () => await UploadTextAsync(tree.Provider, tree.Docs.Id, "a.txt", "mine", BitFileManagerConflict.Replace, shown));
        Assert.AreEqual(newcomer.Id, conflict.Existing?.Id);

        // Asked again about the one there now, the user may agree to that.
        var replaced = await UploadTextAsync(tree.Provider, tree.Docs.Id, "a.txt", "mine", BitFileManagerConflict.Replace, conflict.Existing);
        Assert.AreEqual("a.txt", replaced.Name);
        Assert.AreEqual(1, (await NamesAsync(tree.Provider, tree.Docs.Id)).Count(n => n == "a.txt"));
    }

    [TestMethod]
    public async Task AMoveOrACopyReplacingTheItemItNames_LeavesAnotherOneInItsPlaceAlone()
    {
        var tree = await SeedAsync();
        Require(tree.Provider, BitFileManagerCapabilities.Move | BitFileManagerCapabilities.Copy);
        var a = await ItemAsync(tree.Provider, tree.Docs.Id, "a.txt");
        var shown = await UploadTextAsync(tree.Provider, tree.Other.Id, "a.txt", "shown");
        var newcomer = await UploadTextAsync(tree.Provider, tree.Other.Id, "a.txt", "newcomer", BitFileManagerConflict.Replace);

        var move = await AssertFailsAsync(BitFileManagerErrorKind.Conflict, async () => await tree.Provider.MoveAsync(a.Id, tree.Other.Id, BitFileManagerConflict.Replace, shown));
        var copy = await AssertFailsAsync(BitFileManagerErrorKind.Conflict, async () => await tree.Provider.CopyAsync(a.Id, tree.Other.Id, BitFileManagerConflict.Replace, shown));
        Assert.AreEqual(newcomer.Id, move.Existing?.Id);
        Assert.AreEqual(newcomer.Id, copy.Existing?.Id);
        Assert.AreEqual(tree.Docs.Id, (await tree.Provider.GetItemAsync(a.Id))?.ParentId);

        var copied = await tree.Provider.CopyAsync(a.Id, tree.Other.Id, BitFileManagerConflict.Replace, copy.Existing);
        await tree.Provider.MoveAsync(a.Id, tree.Other.Id, BitFileManagerConflict.Replace, copied);
        CollectionAssert.AreEqual(new[] { "a.txt" }, await NamesAsync(tree.Provider, tree.Other.Id));
    }

    [TestMethod]
    public async Task EveryChange_IsReported_ByAProviderThatReportsChanges()
    {
        var tree = await SeedAsync();
        Require(tree.Provider, BitFileManagerCapabilities.Changes | BitFileManagerCapabilities.Rename | BitFileManagerCapabilities.Move | BitFileManagerCapabilities.Delete);

        var changes = new List<BitFileManagerChange>();
        tree.Provider.Changed += changes.Add;
        var a = await ItemAsync(tree.Provider, tree.Docs.Id, "a.txt");

        var created = await tree.Provider.CreateFolderAsync(tree.Other.Id, "New");
        Assert.IsTrue(changes.Any(c => c.Kind == BitFileManagerChangeKind.Created && c.ItemId == created.Id && c.FolderId == tree.Other.Id));

        await tree.Provider.RenameAsync(a.Id, "z.txt");
        Assert.IsTrue(changes.Any(c => c.Kind == BitFileManagerChangeKind.Updated && c.ItemId == a.Id && c.Item?.Name == "z.txt"));

        await tree.Provider.MoveAsync(a.Id, tree.Other.Id, BitFileManagerConflict.Fail);
        Assert.IsTrue(changes.Any(c => c.Kind == BitFileManagerChangeKind.Updated && c.ItemId == a.Id && c.FolderId == tree.Other.Id && c.OldFolderId == tree.Docs.Id));

        await tree.Provider.DeleteAsync(a.Id);
        Assert.IsTrue(changes.Any(c => c.Kind == BitFileManagerChangeKind.Deleted && c.ItemId == a.Id && c.FolderId == tree.Other.Id));
    }

    [TestMethod]
    public async Task CallsMadeAtOnce_AllLand()
    {
        var tree = await SeedAsync();
        Require(tree.Provider, BitFileManagerCapabilities.Download);

        await Task.WhenAll(Enumerable.Range(0, 50).Select(i => Task.Run(async () =>
        {
            await tree.Provider.CreateFolderAsync(tree.Other.Id, $"f{i}");
            await UploadTextAsync(tree.Provider, tree.Other.Id, $"u{i}.txt", $"{i}");
        })));

        var names = await NamesAsync(tree.Provider, tree.Other.Id);
        Assert.HasCount(100, names);
        Assert.AreEqual("7", await ReadTextAsync(tree.Provider, (await ItemAsync(tree.Provider, tree.Other.Id, "u7.txt")).Id));
    }



    /// <summary>
    /// A fresh provider filled through the contract: Docs (a.txt "a", b.txt "b", Sub (c.txt "c-c")) and an empty Other.
    /// </summary>
    protected async Task<Seeded> SeedAsync()
    {
        var provider = CreateProvider();
        var needed = BitFileManagerCapabilities.CreateFolder | BitFileManagerCapabilities.Upload;
        if ((provider.Capabilities & needed) != needed) Assert.Inconclusive("The provider cannot be filled through the contract.");

        var root = await provider.GetRootAsync();
        var docs = await provider.CreateFolderAsync(root.Id, "Docs");
        var other = await provider.CreateFolderAsync(root.Id, "Other");
        var sub = await provider.CreateFolderAsync(docs.Id, "Sub");
        await UploadTextAsync(provider, docs.Id, "a.txt", "a");
        await UploadTextAsync(provider, docs.Id, "b.txt", "b");
        await UploadTextAsync(provider, sub.Id, "c.txt", "c-c");

        return new(provider, root, docs, sub, other);
    }

    /// <summary>
    /// Leaves a test inconclusive when the provider does not declare every capability its calls need.
    /// </summary>
    protected static void Require(BitFileManagerProvider provider, BitFileManagerCapabilities needed)
    {
        var missing = needed & ~provider.Capabilities;
        if (missing != BitFileManagerCapabilities.None) Assert.Inconclusive($"The provider does not declare {missing}.");
    }

    protected sealed record Seeded(BitFileManagerProvider Provider, BitFileManagerItem Root, BitFileManagerItem Docs, BitFileManagerItem Sub, BitFileManagerItem Other);

    protected static async Task<List<BitFileManagerItem>> ListAsync(BitFileManagerProvider provider, string folderId, CancellationToken cancellationToken = default)
    {
        var items = new List<BitFileManagerItem>();
        await foreach (var item in provider.ListAsync(folderId, cancellationToken))
        {
            items.Add(item);
        }

        return items;
    }

    protected static async Task<List<string>> NamesAsync(BitFileManagerProvider provider, string folderId)
        => [.. (await ListAsync(provider, folderId)).Select(i => i.Name)];

    protected static async Task<BitFileManagerItem> ItemAsync(BitFileManagerProvider provider, string folderId, string name)
        => (await ListAsync(provider, folderId)).Single(i => i.Name == name);

    protected static ValueTask<BitFileManagerItem> UploadTextAsync(BitFileManagerProvider provider,
                                                                   string folderId,
                                                                   string name,
                                                                   string text,
                                                                   BitFileManagerConflict conflict = BitFileManagerConflict.Fail,
                                                                   BitFileManagerItem? existing = null,
                                                                   CancellationToken cancellationToken = default)
    {
        var bytes = Encoding.UTF8.GetBytes(text);

        return provider.UploadAsync(new BitFileManagerUpload
        {
            FolderId = folderId,
            Name = name,
            Size = bytes.Length,
            Content = new MemoryStream(bytes),
            Conflict = conflict,
            Existing = existing,
        }, cancellationToken);
    }

    protected async Task<string> ReadTextAsync(BitFileManagerProvider provider, string id)
    {
        await using var content = await provider.OpenAsync(id);

        return await ReadContentAsync(content);
    }

    /// <summary>
    /// The text of a file's content, read from its stream. A provider that hands an address instead overrides it to read
    /// the content from there, the way its store is reached in the tests.
    /// </summary>
    protected virtual async Task<string> ReadContentAsync(BitFileManagerContent content)
    {
        if (content.Stream is null) Assert.Fail($"The content is at an address: override {nameof(ReadContentAsync)} to read it.");

        using var reader = new StreamReader(content.Stream!, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }

    protected static async Task<BitFileManagerException> AssertFailsAsync(BitFileManagerErrorKind kind, Func<Task> call)
    {
        var exception = await Assert.ThrowsExactlyAsync<BitFileManagerException>(call);
        Assert.AreEqual(kind, exception.Kind, exception.Message);

        return exception;
    }

    // Records what is reported where it is reported, unlike Progress<T>, which posts it to a context of its own.
    private sealed class Recorded : IProgress<long>
    {
        public List<long> Values { get; } = [];

        public void Report(long value)
        {
            lock (Values) Values.Add(value);
        }
    }
}

/// <summary>
/// The in-memory provider held to the contract every provider is held to, and to what it promises beyond it over the same
/// tree: a canceled call changes nothing, and a size is always known.
/// </summary>
[TestClass]
public sealed class BitFileManagerMemoryProviderContractTests : BitFileManagerProviderContractTests
{
    protected override BitFileManagerProvider CreateProvider() => new BitFileManagerMemoryProvider();

    [TestMethod]
    public async Task TheSizeOfAFile_IsWhatWasUploaded()
    {
        var tree = await SeedAsync();

        Assert.AreEqual(3, (await ItemAsync(tree.Provider, tree.Sub.Id, "c.txt")).Size);
        Assert.AreEqual(5, (await UploadTextAsync(tree.Provider, tree.Other.Id, "five.txt", "12345")).Size);
    }

    [TestMethod]
    public async Task ACallCanceledBeforehand_FailsAsCanceled_AndChangesNothing()
    {
        var tree = await SeedAsync();
        var a = await ItemAsync(tree.Provider, tree.Docs.Id, "a.txt");
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var token = canceled.Token;
        var p = tree.Provider;

        var calls = new List<Func<Task>>
        {
            async () => await p.GetRootAsync(token),
            async () => await p.GetItemAsync(a.Id, token),
            async () => await p.GetAncestorsAsync(a.Id, token),
            async () => await ListAsync(p, tree.Docs.Id, token),
            async () => { await foreach (var _ in p.ListFoldersAsync(tree.Docs.Id, token)) { } },
            async () => await p.CreateFolderAsync(tree.Root.Id, "New", token),
            async () => await p.RenameAsync(a.Id, "renamed.txt", token),
            async () => await p.DeleteAsync(a.Id, token),
            async () => await p.MoveAsync(a.Id, tree.Other.Id, BitFileManagerConflict.Fail, cancellationToken: token),
            async () => await p.CopyAsync(a.Id, tree.Other.Id, BitFileManagerConflict.Fail, cancellationToken: token),
            async () => await UploadTextAsync(p, tree.Other.Id, "u.txt", "u", cancellationToken: token),
            async () => await p.OpenAsync(a.Id, token),
        };
        if (p.Capabilities.HasFlag(BitFileManagerCapabilities.Search))
        {
            calls.Add(async () => { await foreach (var _ in p.SearchAsync(tree.Root.Id, new BitFileManagerSearch { Text = "a" }, token)) { } });
        }

        foreach (var call in calls)
        {
            await Assert.ThrowsAsync<OperationCanceledException>(call);
        }

        CollectionAssert.AreEquivalent(new[] { "Docs", "Other" }, await NamesAsync(p, tree.Root.Id));
        CollectionAssert.AreEquivalent(new[] { "a.txt", "b.txt", "Sub" }, await NamesAsync(p, tree.Docs.Id));
        Assert.IsEmpty(await NamesAsync(p, tree.Other.Id));
    }
}
