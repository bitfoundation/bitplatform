using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.DataGrid;

/// <summary>
/// How often a grid works its view out: once for a render, however many columns register or change in it
/// (BitDataGrid.UpdateStaleView), since for a queryable source each time is a round trip to its provider.
/// </summary>
[TestClass]
public class BitDataGridViewProcessingTests : BunitTestContext
{
    // The count of the rows and the page of them.
    private const int QueriesOfOneView = 2;

    [TestMethod]
    [DataRow(1)]
    [DataRow(12)]
    public void AQueryableIsReadOnceToMountHoweverManyColumnsThereAre(int columns)
    {
        var source = new CountingQueryable<Row>(Rows(100).AsQueryable());

        var component = RenderComponent<BitDataGrid<Row>>(p =>
        {
            p.Add(x => x.Items, source);
            p.Add(x => x.Pageable, true);
            p.Add(x => x.PageSize, 10);
            p.Add(x => x.ChildContent, Columns(columns));
        });

        Assert.AreEqual(QueriesOfOneView, source.Executions);
        Assert.AreEqual(10, component.FindComponents<_BitDataGridRow<Row>>().Count);
    }

    [TestMethod]
    public void AQueryableIsReadOnceMoreForAnyNumberOfColumnsChangedByOneRender()
    {
        var source = new CountingQueryable<Row>(Rows(100).AsQueryable());
        var component = RenderComponent<BitDataGrid<Row>>(p =>
        {
            p.Add(x => x.Items, source);
            p.Add(x => x.ChildContent, Columns(8, nameof(Row.Id)));
        });
        source.Executions = 0;

        component.Render(p => p.Add(x => x.ChildContent, Columns(8, nameof(Row.Id), format: "0000")));

        Assert.AreEqual(QueriesOfOneView, source.Executions);
        StringAssert.Contains(component.Markup, "0000");
    }

    [TestMethod]
    public void AGridWithoutAnyColumnRegisteredStillWorksItsViewOut()
    {
        RenderFragment noColumns = _ => { };

        var component = RenderComponent<BitDataGrid<Row>>(p =>
        {
            p.Add(x => x.Items, Rows(3));
            p.Add(x => x.ChildContent, noColumns);
        });

        Assert.AreEqual(3, component.Instance.TotalCount);
        Assert.IsNotNull(component.Find(".bit-dtg"));
    }

    [TestMethod]
    public void AnEmptyTemplateIsNotRenderedWhileTheColumnsOfAFilledGridRegister()
    {
        var rendered = 0;
        RenderFragment empty = _ => rendered++;

        RenderComponent<BitDataGrid<Row>>(p =>
        {
            p.Add(x => x.Items, Rows(3));
            p.Add(x => x.EmptyTemplate, empty);
            p.Add(x => x.ChildContent, Columns(2));
        });

        Assert.AreEqual(0, rendered);
    }

    [TestMethod]
    public void AFooterCountsTheRowsWhenItsColumnRegisters()
    {
        var component = RenderComponent<BitDataGrid<Row>>(p =>
        {
            p.Add(x => x.Items, Rows(7));
            p.Add(x => x.ShowFooter, true);
            p.Add(x => x.ChildContent, Columns(3, aggregate: BitDataGridAggregateType.Count));
        });

        Assert.AreEqual(3, component.Instance.FooterAggregates.Count);
        Assert.IsTrue(component.Instance.FooterAggregates.All(a => Equals(a.Value, 7)));
    }

    [TestMethod]
    public void ASelectedRowTakenOutOfTheSameListLeavesTheSelectionWithTheNextColumnChange()
    {
        var rows = Rows(3);
        IReadOnlyList<Row>? selected = null;
        var component = RenderComponent<BitDataGrid<Row>>(p =>
        {
            p.Add(x => x.Items, rows);
            p.Add(x => x.SelectionMode, BitSelectionMode.Multiple);
            p.Add(x => x.SelectedItemsChanged, EventCallback.Factory.Create<IReadOnlyList<Row>>(this, items => selected = items.ToList()));
            p.Add(x => x.ChildContent, Columns(1));
        });
        component.InvokeAsync(() => component.Instance.SelectAllAsync());
        Assert.AreEqual(3, selected!.Count);

        rows.RemoveAt(0);
        component.Render(p => p.Add(x => x.ChildContent, Columns(1, format: "0000")));

        Assert.AreEqual(2, selected!.Count);
    }

    [TestMethod]
    public async Task ABatchAppendedToAnInfiniteGridRendersItsOwnRowsAlone()
    {
        var component = RenderComponent<BitDataGrid<Row>>(p =>
        {
            p.Add(x => x.LoadMoreBatchSize, 20);
            p.Add(x => x.OnLoadMore, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<Row>>>)(read => Task.FromResult(new BitDataGridReadResult<Row>(Rows(read.Take ?? 0, read.Skip), 100))));
            p.Add(x => x.ChildContent, Columns(1));
        });
        var rows = component.FindComponents<_BitDataGridRow<Row>>();
        Assert.AreEqual(20, rows.Count);
        var before = rows.Select(r => r.RenderCount).ToList();

        await component.InvokeAsync(() => component.Instance.OnInfiniteScrollNearEndAsync(measuredAfterLoad: true));

        Assert.AreEqual(40, component.FindComponents<_BitDataGridRow<Row>>().Count);
        CollectionAssert.AreEqual(before, rows.Select(r => r.RenderCount).ToList());
    }

    private static List<Row> Rows(int count, int from = 0) => Enumerable.Range(from, count).Select(i => new Row { Id = i, Name = $"row-{i}" }).ToList();

    private static RenderFragment Columns(int count, string field = nameof(Row.Name), string? format = null, BitDataGridAggregateType aggregate = BitDataGridAggregateType.None) => builder =>
    {
        for (var i = 0; i < count; i++)
        {
            builder.OpenComponent<BitDataGridColumn<Row>>(0);
            builder.AddComponentParameter(1, nameof(BitDataGridColumn<Row>.ColumnId), $"c{i}");
            builder.AddComponentParameter(2, nameof(BitDataGridColumn<Row>.Field), field);
            builder.AddComponentParameter(3, nameof(BitDataGridColumn<Row>.Format), format);
            builder.AddComponentParameter(4, nameof(BitDataGridColumn<Row>.Aggregate), aggregate);
            builder.CloseComponent();
        }
    };

    public class Row
    {
        public int Id { get; set; }

        public string? Name { get; set; }
    }

    // A queryable of the app's own provider, which counts the queries it runs.
    private sealed class CountingQueryable<T>(IQueryable<T> inner, CountingQueryable<T>.Counter? counter = null) : IOrderedQueryable<T>, IQueryProvider
    {
        internal sealed class Counter
        {
            public int Executions;
        }

        private readonly Counter _counter = counter ?? new();

        public int Executions { get => _counter.Executions; set => _counter.Executions = value; }

        public Type ElementType => inner.ElementType;

        public Expression Expression => inner.Expression;

        public IQueryProvider Provider => this;

        public IQueryable CreateQuery(Expression expression) => throw new NotSupportedException();

        public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
            => (IQueryable<TElement>)(object)new CountingQueryable<T>((IQueryable<T>)inner.Provider.CreateQuery<TElement>(expression), _counter);

        public object? Execute(Expression expression) => throw new NotSupportedException();

        public TResult Execute<TResult>(Expression expression)
        {
            _counter.Executions++;
            return inner.Provider.Execute<TResult>(expression);
        }

        public IEnumerator<T> GetEnumerator()
        {
            _counter.Executions++;
            return inner.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
