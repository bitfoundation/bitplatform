using System;
using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FileManager;

/// <summary>
/// The BitParams cascade of the file manager: its provider, what it shows of it and its callbacks stay on each file manager,
/// while what may be done in it, its columns and its commands are shared.
/// </summary>
[TestClass]
public class BitFileManagerParamsTests : BitParamsTestsBase<BitFileManager, BitFileManagerParams>
{
    private static BitFileManagerMemoryProvider Files()
    {
        var provider = new BitFileManagerMemoryProvider();
        provider.AddFile("readme.md", 2048, new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.Zero));
        return provider;
    }

    protected override string[] NotCascaded =>
    [
        nameof(BitFileManager.Filter),
        nameof(BitFileManager.FolderId),
        nameof(BitFileManager.FolderIdChanged),
        nameof(BitFileManager.OnBeforeOperation),
        nameof(BitFileManager.OnError),
        nameof(BitFileManager.OnOpen),
        nameof(BitFileManager.OnOperationCompleted),
        nameof(BitFileManager.Provider),
        nameof(BitFileManager.SearchText),
        nameof(BitFileManager.SearchTextChanged),
        nameof(BitFileManager.SelectedIds),
        nameof(BitFileManager.SelectedIdsChanged),
        nameof(BitFileManager.SelectionMode),
        nameof(BitFileManager.ShowDetails),
        nameof(BitFileManager.ShowDetailsChanged),
        nameof(BitFileManager.Sort),
        nameof(BitFileManager.SortChanged),
        nameof(BitFileManager.View),
        nameof(BitFileManager.ViewChanged),
    ];

    protected override Dictionary<string, object> Own => new()
    {
        [nameof(BitFileManager.Provider)] = Files(),
    };

    [TestMethod]
    public void TheCascadedValuesShouldShow()
    {
        var component = RenderCascaded(new BitFileManagerParams
        {
            Columns = [BitFileManagerColumn.Name, BitFileManagerColumn.Size],
            Commands = [new() { Text = "Share", ShowInToolbar = true }],
            FileSizeFormatter = size => $"{size} bytes",
            ShowTree = false,
            Classes = new() { Toolbar = "cascaded" },
        });

        Assert.AreEqual(0, component.FindAll(".bit-flm-tre").Count);
        CollectionAssert.AreEqual(new[] { "Name", "Size" }, component.FindAll(".bit-flm-srl").Select(c => c.TextContent.Trim()).ToArray());
        StringAssert.Contains(component.Find(".bit-flm-row").TextContent, "2048 bytes");
        StringAssert.Contains(component.Find(".bit-flm-tbr.cascaded").TextContent, "Share");
    }

    [TestMethod]
    public void ACommandAddedToTheCascadedListInPlaceShouldShow()
    {
        var commands = new List<BitFileManagerCommand> { new() { Text = "Share", ShowInToolbar = true } };
        var cascaded = new BitFileManagerParams { Commands = commands };
        var component = RenderCascaded(cascaded);

        commands.Add(new() { Text = "Zip", ShowInToolbar = true });
        component.Render(parameters => parameters.Add(p => p.Parameters, new List<IBitComponentParams> { cascaded }));

        var toolbar = component.Find(".bit-flm-tbr").TextContent;
        StringAssert.Contains(toolbar, "Share");
        StringAssert.Contains(toolbar, "Zip");
    }

    [TestMethod]
    public void TheCascadedActionsShouldBeTheOnlyOnesOffered()
    {
        var all = RenderCascaded(new BitFileManagerParams()).FindAll(".bit-flm-tbr button").Count;
        var none = RenderCascaded(new BitFileManagerParams { Actions = BitFileManagerActions.None }).FindAll(".bit-flm-tbr button").Count;

        Assert.IsLessThan(all, none);
    }
}
