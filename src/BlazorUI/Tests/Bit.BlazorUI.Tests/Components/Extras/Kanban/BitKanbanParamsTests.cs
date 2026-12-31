using System;
using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.Kanban;

/// <summary>
/// The BitParams cascade of the board: its cards, its columns, everything typed over its cards and its callbacks stay on each
/// board, and one params object reaches boards of any card type.
/// </summary>
[TestClass]
public class BitKanbanParamsTests : BitParamsTestsBase<BitKanban<BitKanbanParamsTests.Card>, BitKanbanParams>
{
    public sealed record Card(string Title, string Status);

    protected override string[] NotCascaded =>
    [
        nameof(BitKanban<BitKanbanParamsTests.Card>.ColumnKey),
        nameof(BitKanban<BitKanbanParamsTests.Card>.Columns),
        nameof(BitKanban<BitKanbanParamsTests.Card>.ColumnsChanged),
        nameof(BitKanban<BitKanbanParamsTests.Card>.Filter),
        nameof(BitKanban<BitKanbanParamsTests.Card>.ItemKey),
        nameof(BitKanban<BitKanbanParamsTests.Card>.ItemLabel),
        nameof(BitKanban<BitKanbanParamsTests.Card>.Items),
        nameof(BitKanban<BitKanbanParamsTests.Card>.ItemsChanged),
        nameof(BitKanban<BitKanbanParamsTests.Card>.ItemTemplate),
        nameof(BitKanban<BitKanbanParamsTests.Card>.OnColumnMove),
        nameof(BitKanban<BitKanbanParamsTests.Card>.OnColumnToggle),
        nameof(BitKanban<BitKanbanParamsTests.Card>.OnMove),
        nameof(BitKanban<BitKanbanParamsTests.Card>.OnSwimlaneToggle),
        nameof(BitKanban<BitKanbanParamsTests.Card>.SearchText),
        nameof(BitKanban<BitKanbanParamsTests.Card>.SearchTextChanged),
        nameof(BitKanban<BitKanbanParamsTests.Card>.SelectedItems),
        nameof(BitKanban<BitKanbanParamsTests.Card>.SelectedItemsChanged),
        nameof(BitKanban<BitKanbanParamsTests.Card>.SetColumnKey),
        nameof(BitKanban<BitKanbanParamsTests.Card>.SetSwimlaneKey),
        nameof(BitKanban<BitKanbanParamsTests.Card>.SwimlaneKey),
        nameof(BitKanban<BitKanbanParamsTests.Card>.Swimlanes),
    ];

    protected override Dictionary<string, object> Own => new()
    {
        [nameof(BitKanban<BitKanbanParamsTests.Card>.Items)] = new List<Card> { new("A", "todo"), new("B", "todo"), new("C", "todo") },
        [nameof(BitKanban<BitKanbanParamsTests.Card>.Columns)] = new BitKanbanColumn[] { new() { Key = "todo", Title = "To do" }, new() { Key = "done", Title = "Done" } },
        [nameof(BitKanban<BitKanbanParamsTests.Card>.ColumnKey)] = (Func<Card, string?>)(c => c.Status),
    };

    [TestMethod]
    public void TheCascadedValuesShouldShow()
    {
        var component = RenderCascaded(new BitKanbanParams
        {
            Collapsible = true,
            ColumnFooterTemplate = column => builder => builder.AddMarkupContent(0, $"<i class=\"foot\">{column.Key}</i>"),
            EmptyText = "Drop a card here",
            ItemsPerColumn = 2,
            ShowSearchBox = true,
            Classes = new() { Column = "cascaded" },
        });

        Assert.AreEqual(2, component.FindAll(".bit-kbn-col.cascaded").Count);
        Assert.AreEqual(2, component.FindAll(".bit-kbn-tgl").Count);
        Assert.IsNotNull(component.Find(".bit-kbn-mor"));
        Assert.IsNotNull(component.Find(".bit-kbn-sch input"));
        StringAssert.Contains(component.FindAll(".bit-kbn-col")[1].TextContent, "Drop a card here");
        CollectionAssert.AreEqual(new[] { "todo", "done" }, component.FindAll(".foot").Select(f => f.TextContent).ToArray());
    }

    [TestMethod]
    public void OneParamsObjectShouldReachBoardsOfAnyCardType()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { new BitKanbanParams { ShowSearchBox = true } });
            parameters.AddChildContent<BitKanban<Card>>();
            parameters.AddChildContent<BitKanban<string>>();
        });

        Assert.AreEqual(2, component.FindAll(".bit-kbn-sch").Count);
    }
}
