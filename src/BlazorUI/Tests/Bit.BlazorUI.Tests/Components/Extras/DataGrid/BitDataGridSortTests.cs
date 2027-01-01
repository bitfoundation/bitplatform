using System;
using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.DataGrid;

/// <summary>
/// The order a client-side sort gives (BitDataGridDataProcessor.SortByLevels), which is that of OrderBy and ThenBy, and
/// the positions of the rows the grid keeps through it (BitDataGrid.RowDataIndex).
/// </summary>
[TestClass]
public class BitDataGridSortTests : BunitTestContext
{
    // Puts the longer text first, and gives results whose sign alone can be relied on: int.MinValue has no negative.
    private sealed class LongestFirst : IComparer<object?>
    {
        public int Compare(object? x, object? y)
        {
            var (a, b) = (((string?)x)?.Length ?? 0, ((string?)y)?.Length ?? 0);
            return a == b ? 0 : a > b ? int.MinValue : int.MaxValue;
        }
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(17)]
    [DataRow(1000)]
    public void SortsAsOrderByAndThenByDo(int count)
    {
        var random = new Random(16175);
        // Few distinct values, so most rows are equal by a level, and some have no value at all.
        var rows = Enumerable.Range(0, count)
                             .Select(i => new Row(i, random.Next(6) is var n and > 0 ? n : null, random.Next(5) is var t and > 0 ? new string((char)('a' + t), t) : null))
                             .ToList();

        Func<Row, object?>[] keys = [r => r.Number, r => r.Text];
        IComparer<object?>?[] comparers = [null, new LongestFirst()];

        foreach (var order in new int[][] { [0], [1], [0, 1], [1, 0] })
        foreach (var comparer in comparers)
        foreach (var descending in new bool[][] { [false, false], [false, true], [true, false], [true, true] })
        {
            var levels = order.Select((k, l) => new BitDataGridSortLevel<Row>($"{k}", descending[l], keys[k], k == 1 ? comparer : null, [.. rows.Select(keys[k])])).ToList();

            IOrderedEnumerable<Row>? expected = null;
            foreach (var level in levels)
            {
                var by = level.ColumnComparer ?? BitDataGridValueComparer.Instance;
                expected = (expected, level.Descending) switch
                {
                    (null, false) => rows.OrderBy(level.Key, by),
                    (null, true) => rows.OrderByDescending(level.Key, by),
                    (_, false) => expected.ThenBy(level.Key, by),
                    (_, true) => expected.ThenByDescending(level.Key, by),
                };
            }

            CollectionAssert.AreEqual(expected!.ToList(), BitDataGridDataProcessor.SortByLevels(rows, levels),
                                      $"levels {string.Join(",", order)}, descending {string.Join(",", descending)}, comparer {comparer is not null}");
        }
    }

    [TestMethod]
    public void NoLevelKeepsTheOrderOfTheRows()
    {
        List<Row> rows = [new(2, 1, null), new(1, 2, null)];

        CollectionAssert.AreEqual(rows, BitDataGridDataProcessor.SortByLevels(rows, []));
    }

    [TestMethod]
    [DataRow(9)] // about as many rows as before, whose positions take the place of the ones before them
    [DataRow(2)] // far fewer
    [DataRow(40)] // more
    public void ThePositionsOfTheRowsAreThoseOfTheRowsShownNow(int count)
    {
        var before = Enumerable.Range(0, 10).Select(i => new Row(i, i, null)).ToList();
        var after = Enumerable.Range(100, count).Select(i => new Row(i, i, null)).ToList();
        var component = RenderComponent<BitDataGrid<Row>>(p =>
        {
            p.Add(x => x.Items, before);
            p.Add(x => x.ChildContent, NumberColumn);
        });

        component.InvokeAsync(() => component.Instance.SortByAsync(nameof(Row.Number), BitDataGridSortDirection.Descending)).GetAwaiter().GetResult();

        for (var i = 0; i < before.Count; i++) Assert.AreEqual(before.Count - 1 - i, component.Instance.RowDataIndex(before[i]));

        component.Render(p => p.Add(x => x.Items, after));

        for (var i = 0; i < after.Count; i++) Assert.AreEqual(after.Count - 1 - i, component.Instance.RowDataIndex(after[i]));
        foreach (var row in before) Assert.IsNull(component.Instance.RowDataIndex(row));
    }

    private static readonly RenderFragment NumberColumn = builder =>
    {
        builder.OpenComponent<BitDataGridColumn<Row>>(0);
        builder.AddComponentParameter(1, nameof(BitDataGridColumn<Row>.Field), nameof(Row.Number));
        builder.CloseComponent();
    };

    public sealed record Row(int Id, int? Number, string? Text);
}
