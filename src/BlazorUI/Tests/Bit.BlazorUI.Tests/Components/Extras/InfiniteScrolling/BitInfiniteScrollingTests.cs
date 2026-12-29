using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.InfiniteScrolling;

[TestClass]
public class BitInfiniteScrollingTests : BunitTestContext
{
    private static ValueTask<IEnumerable<int>> Provider(BitInfiniteScrollingItemsProviderRequest request)
    {
        var items = new List<int>();

        for (var i = request.Skip; i < request.Skip + 3; i++)
        {
            items.Add(i);
        }

        return ValueTask.FromResult<IEnumerable<int>>(items);
    }

    private static RenderFragment<int> ItemTemplate() => item => builder => builder.AddContent(0, $"Item {item}");

    // A provider over a fixed-size source that honors the requested page size, which is what the
    // component needs to detect the end of the data without an extra empty round trip.
    private static BitInfiniteScrollingItemsProvider<int> PagedProvider(int total, Action<BitInfiniteScrollingItemsProviderRequest>? onRequest = null)
    {
        return request =>
        {
            onRequest?.Invoke(request);

            var count = Math.Clamp(total - request.Skip, 0, request.Count);

            return ValueTask.FromResult<IEnumerable<int>>(Enumerable.Range(request.Skip, count).ToList());
        };
    }

    // A provider that answers with the result type, which states the end of the data and the size of the
    // source instead of leaving both to be inferred from the size of the page.
    private static BitInfiniteScrollingItemsProvider<int> ResultProvider(int total, bool? hasMore = null, int? totalCount = null)
    {
        return request =>
        {
            var count = Math.Clamp(total - request.Skip, 0, request.Count);

            var result = new BitInfiniteScrollingItemsProviderResult<int>(Enumerable.Range(request.Skip, count).ToList(), hasMore, totalCount);

            return ValueTask.FromResult<IEnumerable<int>>(result);
        };
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRenderItemsFromProviderOnPreload()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.InfiniteScrolling.setup");

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            Assert.IsTrue(component.Markup.Contains("Item 0"));
            Assert.IsTrue(component.Markup.Contains("Item 1"));
            Assert.IsTrue(component.Markup.Contains("Item 2"));
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldShowEmptyTemplateWhenNoItems()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.InfiniteScrolling.setup");

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, emptyProvider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.EmptyTemplate, builder => builder.AddContent(0, "No data"));
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Markup.Contains("No data")));

        ValueTask<IEnumerable<int>> emptyProvider(BitInfiniteScrollingItemsProviderRequest _)
        {
            return ValueTask.FromResult<IEnumerable<int>>(new List<int>());
        }
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldShowCustomEmptyTextWhenNoItems()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => ValueTask.FromResult<IEnumerable<int>>(new List<int>()));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.EmptyText, "Nothing here");
        });

        component.WaitForAssertion(() =>
        {
            Assert.IsTrue(component.Markup.Contains("Nothing here"));
            Assert.IsFalse(component.Instance.HasMore);
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldNotShowEmptyTextBeforeTheFirstLoad()
    {
        // Nothing is loaded yet, so the list is not empty - it is unknown. Rendering the empty state here
        // would flash "there is no item" on every first paint.
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
        });

        Assert.IsFalse(component.Markup.Contains("No items found"));
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldUseCustomLoadingTemplate()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.InfiniteScrolling.setup");

        var tcs = new TaskCompletionSource<IEnumerable<int>>();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => new ValueTask<IEnumerable<int>>(tcs.Task));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.LoadingTemplate, builder => builder.AddContent(0, "Custom Loading"));
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Markup.Contains("Custom Loading")));

        tcs.TrySetResult(new List<int>());
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRenderCustomLoadingMessageAndAriaBusy()
    {
        var tcs = new TaskCompletionSource<IEnumerable<int>>();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => new ValueTask<IEnumerable<int>>(tcs.Task));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.LoadingMessage, "Fetching...");
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            Assert.IsTrue(component.Markup.Contains("Fetching..."));
            Assert.AreEqual("true", component.Find(".bit-isc").GetAttribute("aria-busy"));
            Assert.IsTrue(component.Instance.IsLoading);
        });

        tcs.TrySetResult(new List<int> { 1 });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual("false", component.Find(".bit-isc").GetAttribute("aria-busy"));
            Assert.IsFalse(component.Instance.IsLoading);
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldSendPageSizeAsTheRequestCount()
    {
        var counts = new List<int>();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100, r => counts.Add(r.Count)));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 7);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, counts.Count);
            Assert.AreEqual(7, counts[0]);
            Assert.AreEqual(7, component.Instance.Items.Count);
        });
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldEndWhenPageIsShorterThanPageSize()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(8));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.EndMessage, "That is all");
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(5, component.Instance.Items.Count));

        await component.InvokeAsync(() => component.Instance.LoadMoreAsync());

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(8, component.Instance.Items.Count);
            Assert.IsFalse(component.Instance.HasMore);
            Assert.IsTrue(component.Markup.Contains("That is all"));
        });
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldEndWhenProviderReturnsNoItem()
    {
        var calls = 0;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ =>
            {
                calls++;
                return ValueTask.FromResult<IEnumerable<int>>(calls == 1 ? new List<int> { 1, 2 } : new List<int>());
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        await component.InvokeAsync(() => component.Instance.LoadMoreAsync());

        component.WaitForAssertion(() => Assert.IsFalse(component.Instance.HasMore));

        // Once the end is known, no further request is made even when a load is asked for explicitly.
        await component.InvokeAsync(() => component.Instance.LoadMoreAsync());

        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldRespectMaxItems()
    {
        var counts = new List<int>();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100, r => counts.Add(r.Count)));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.MaxItems, 8);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(5, component.Instance.Items.Count));

        await component.InvokeAsync(() => component.Instance.LoadMoreAsync());

        component.WaitForAssertion(() =>
        {
            // The second page is narrowed down to the three items that are still allowed.
            CollectionAssert.AreEqual(new List<int> { 5, 3 }, counts);
            Assert.AreEqual(8, component.Instance.Items.Count);
            Assert.IsFalse(component.Instance.HasMore);
        });

        await component.InvokeAsync(() => component.Instance.LoadMoreAsync());

        Assert.AreEqual(8, component.Instance.Items.Count);
        Assert.AreEqual(2, counts.Count);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldTrimAPageThatOvershootsMaxItems()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            // A provider that ignores the requested count and always returns ten items.
            parameters.Add(p => p.ItemsProvider, _ => ValueTask.FromResult<IEnumerable<int>>(Enumerable.Range(0, 10).ToList()));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.MaxItems, 4);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            CollectionAssert.AreEqual(new List<int> { 0, 1, 2, 3 }, component.Instance.Items.ToList());
            Assert.IsFalse(component.Instance.HasMore);
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRenderErrorMessageAndRetryButton()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => throw new InvalidOperationException("boom"));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.ErrorMessage, "It failed");
            parameters.Add(p => p.RetryText, "Try again");
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            Assert.IsTrue(component.Markup.Contains("It failed"));
            Assert.AreEqual("Try again", component.Find(".bit-isc-btn").TextContent.Trim());
            Assert.IsNotNull(component.Instance.Error);
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingRetryShouldReloadTheFailedPage()
    {
        var calls = 0;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ =>
            {
                calls++;
                if (calls == 1) throw new InvalidOperationException("boom");
                return ValueTask.FromResult<IEnumerable<int>>(new List<int> { 1, 2, 3 });
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsNotNull(component.Instance.Error));

        component.Find(".bit-isc-btn").Click();

        component.WaitForAssertion(() =>
        {
            Assert.IsNull(component.Instance.Error);
            Assert.AreEqual(3, component.Instance.Items.Count);
            Assert.IsTrue(component.Markup.Contains("Item 1"));
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRenderErrorTemplate()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => throw new InvalidOperationException("kaboom"));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.ErrorTemplate, (RenderFragment<Exception>)(ex => builder => builder.AddContent(0, $"Error: {ex.Message}")));
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            Assert.IsTrue(component.Markup.Contains("Error: kaboom"));
            Assert.AreEqual(0, component.FindAll(".bit-isc-btn").Count);
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldInvokeOnErrorCallback()
    {
        Exception? handled = null;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => throw new InvalidOperationException("nope"));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<Exception>(this, ex => handled = ex));
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual("nope", handled?.Message));
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldInvokeOnItemsLoadedAndOnEndCallbacks()
    {
        var pages = new List<int>();
        var ended = false;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(8));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.OnItemsLoaded, EventCallback.Factory.Create<IReadOnlyList<int>>(this, items => pages.Add(items.Count)));
            parameters.Add(p => p.OnEnd, EventCallback.Factory.Create(this, () => ended = true));
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, pages.Count));

        await component.InvokeAsync(() => component.Instance.LoadMoreAsync());

        component.WaitForAssertion(() =>
        {
            CollectionAssert.AreEqual(new List<int> { 5, 3 }, pages);
            Assert.IsTrue(ended);
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingManualModeShouldLoadTheFirstPageAndRenderTheButton()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Manual, true);
            parameters.Add(p => p.LoadMoreText, "More please");
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(5, component.Instance.Items.Count);
            Assert.AreEqual("More please", component.Find(".bit-isc-btn").TextContent.Trim());
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingManualButtonShouldLoadTheNextPage()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Manual, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(5, component.Instance.Items.Count));

        component.Find(".bit-isc-btn").Click();

        component.WaitForAssertion(() => Assert.AreEqual(10, component.Instance.Items.Count));
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldNotRenderTheButtonInTheAutomaticMode()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(5, component.Instance.Items.Count));

        Assert.AreEqual(0, component.FindAll(".bit-isc-btn").Count);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldWatchTheSentinelAgainAfterAPageThatRendersWithinTheLoad()
    {
        // A provider that answers at once lets the renderer put the page on the screen inside the load itself - the
        // way a WebAssembly renderer always does, and this one too - so the render that is to re-observe the sentinel
        // runs before the load returns. It has to know by then that it is to: otherwise the list stops after a page.
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 10);
        });

        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.InfiniteScrolling.reobserve"));

        await component.InvokeAsync(() => component.Instance._LoadMoreItems());

        Assert.AreEqual(10, component.Instance.Items.Count);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.InfiniteScrolling.reobserve"));

        await component.InvokeAsync(() => component.Instance._LoadMoreItems());

        Assert.AreEqual(20, component.Instance.Items.Count);
        Assert.AreEqual(2, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.InfiniteScrolling.reobserve"));
    }

    [TestMethod]
    public async Task BitInfiniteScrollingAutoLoadLimitShouldSwitchToTheButtonAfterItsPages()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.AutoLoadLimit, 2);
        });

        component.WaitForAssertion(() => Assert.AreEqual(5, component.Instance.Items.Count));

        // One page in, the list still loads on its own.
        Assert.AreEqual(0, component.FindAll(".bit-isc-btn").Count);
        Assert.AreNotEqual("display:none", component.Find(".bit-isc-lst").GetAttribute("style"));

        await component.InvokeAsync(() => component.Instance._LoadMoreItems());

        // Two pages in, the sentinel is retired and the button takes over.
        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(10, component.Instance.Items.Count);
            Assert.AreEqual("Load more", component.Find(".bit-isc-btn").TextContent.Trim());
            Assert.AreEqual("display:none", component.Find(".bit-isc-lst").GetAttribute("style"));
        });

        Assert.AreEqual(false, Context.JSInterop.Invocations["BitBlazorUI.InfiniteScrolling.setup"].Last().Arguments[7]);

        component.Find(".bit-isc-btn").Click();

        component.WaitForAssertion(() => Assert.AreEqual(15, component.Instance.Items.Count));
    }

    [TestMethod]
    public async Task BitInfiniteScrollingAutoLoadLimitShouldStartOverWithARefresh()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.AutoLoadLimit, 1);
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, component.FindAll(".bit-isc-btn").Count));

        await component.InvokeAsync(() => component.Instance.RefreshDataAsync());

        // The refresh loads one page again, which uses up the limit again - the count did not carry over.
        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(5, component.Instance.Items.Count);
            Assert.AreEqual(1, component.FindAll(".bit-isc-btn").Count);
        });

        component.Render(parameters => parameters.Add(p => p.AutoLoadLimit, 3));

        // A higher limit hands the loading back to the sentinel.
        Assert.AreEqual(0, component.FindAll(".bit-isc-btn").Count);
        Assert.AreEqual(true, Context.JSInterop.Invocations["BitBlazorUI.InfiniteScrolling.setup"].Last().Arguments[7]);
    }

    [TestMethod]
    public void BitInfiniteScrollingAutoLoadLimitOfZeroShouldBehaveAsTheManualMode()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.AutoLoadLimit, 0);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(5, component.Instance.Items.Count);
            Assert.AreEqual(1, component.FindAll(".bit-isc-btn").Count);
        });
    }

    [TestMethod]
    public async Task BitInfiniteScrollingRefreshDataAsyncShouldReloadFromScratch()
    {
        var calls = 0;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, request =>
            {
                calls++;
                return ValueTask.FromResult<IEnumerable<int>>(new List<int> { request.Skip, request.Skip + 1 });
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));

        await component.InvokeAsync(() => component.Instance.LoadMoreAsync());

        component.WaitForAssertion(() => Assert.AreEqual(4, component.Instance.Items.Count));

        await component.InvokeAsync(() => component.Instance.RefreshDataAsync());

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(2, component.Instance.Items.Count);
            Assert.AreEqual(0, component.Instance.Items[0]);
            Assert.AreEqual(3, calls);
        });
    }

    [TestMethod]
    public async Task BitInfiniteScrollingRefreshDataAsyncShouldDropTheInFlightPage()
    {
        var first = new TaskCompletionSource<IEnumerable<int>>();
        var calls = 0;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ =>
            {
                calls++;
                return calls == 1
                    ? new ValueTask<IEnumerable<int>>(first.Task)
                    : ValueTask.FromResult<IEnumerable<int>>(new List<int> { 7, 8 });
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Instance.IsLoading));

        await component.InvokeAsync(() => component.Instance.RefreshDataAsync());

        // The first request completes after the refresh already installed the new page: its result is stale
        // and must neither be rendered nor clear the state of the load that replaced it.
        first.TrySetResult(new List<int> { 1, 2, 3 });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(2, component.Instance.Items.Count);
            Assert.AreEqual(7, component.Instance.Items[0]);
            Assert.IsFalse(component.Instance.IsLoading);
        });
    }

    [TestMethod]
    public async Task BitInfiniteScrollingAppendItemsAsyncShouldAppendWithoutTheProvider()
    {
        var calls = 0;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, request =>
            {
                calls++;
                return ValueTask.FromResult<IEnumerable<int>>(new List<int> { 1, 2 });
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));

        await component.InvokeAsync(() => component.Instance.AppendItemsAsync(new[] { 9 }));

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(3, component.Instance.Items.Count);
            Assert.AreEqual(9, component.Instance.Items[2]);
            Assert.AreEqual(1, calls);
        });
    }

    [TestMethod]
    public async Task BitInfiniteScrollingItemEditsShouldLeaveTheListAloneWhenGivenNoItems()
    {
        // A public method of a component is a no-op on input it cannot use, never an ArgumentNullException.
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, request => ValueTask.FromResult<IEnumerable<int>>(new List<int> { 1, 2 }));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));

        await component.InvokeAsync(() => component.Instance.AppendItemsAsync(null!));
        await component.InvokeAsync(() => component.Instance.PrependItemsAsync(null!));
        await component.InvokeAsync(() => component.Instance.SetItemsAsync(null!));

        CollectionAssert.AreEqual(new[] { 1, 2 }, component.Instance.Items.ToArray());
    }

    [TestMethod]
    public async Task BitInfiniteScrollingMisuseReportShouldNameTheComponentAsWrittenInMarkup()
    {
        // A generic component is named the way the page writes it (BitInfiniteScrolling), never by its CLR type name
        // (BitInfiniteScrolling`1).
        var log = TestMisuseLog.AddTo(Services);
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, request => ValueTask.FromResult<IEnumerable<int>>(new List<int> { 1, 2 }));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
        });

        await component.InvokeAsync(() => component.Instance.AppendItemsAsync(null!));

        var warning = log.Warnings.Single();
        StringAssert.StartsWith(warning, "BitInfiniteScrolling: ");
        Assert.IsFalse(warning.Contains('`'), warning);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingItemEditsShouldWorkWhenCalledOffTheDispatcher()
    {
        // A page pushing items in from a timer or a hub's handler calls them off the renderer's dispatcher; the list
        // changes and renders on it rather than throw out of StateHasChanged.
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, request => ValueTask.FromResult<IEnumerable<int>>(new List<int> { 1, 2 }));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));

        await Task.Run(() => component.Instance.AppendItemsAsync([9]));
        await Task.Run(() => component.Instance.PrependItemsAsync([0]));
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 9 }, component.Instance.Items.ToArray());

        await Task.Run(() => component.Instance.SetItemsAsync([5]));
        CollectionAssert.AreEqual(new[] { 5 }, component.Instance.Items.ToArray());
    }

    [TestMethod]
    public async Task BitInfiniteScrollingPrependItemsAsyncShouldPrependWithoutTheProvider()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => ValueTask.FromResult<IEnumerable<int>>(new List<int> { 5, 6 }));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));

        await component.InvokeAsync(() => component.Instance.PrependItemsAsync(new[] { 4 }));

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(3, component.Instance.Items.Count);
            Assert.AreEqual(4, component.Instance.Items[0]);
        });
    }

    [TestMethod]
    public async Task BitInfiniteScrollingReversedShouldPrependEachPage()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, request =>
                ValueTask.FromResult<IEnumerable<int>>(new List<int> { request.Skip, request.Skip + 1 }));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Reversed, true);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));

        await component.InvokeAsync(() => component.Instance.LoadMoreAsync());

        component.WaitForAssertion(() =>
        {
            CollectionAssert.AreEqual(new List<int> { 2, 3, 0, 1 }, component.Instance.Items.ToList());
            Assert.IsTrue(component.Find(".bit-isc").ClassList.Contains("bit-isc-rev"));
        });
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldNotLoadWhenItIsNotEnabled()
    {
        var calls = 0;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ =>
            {
                calls++;
                return ValueTask.FromResult<IEnumerable<int>>(new List<int> { 1 });
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.Preload, true);
        });

        await component.InvokeAsync(() => component.Instance.LoadMoreAsync());

        Assert.AreEqual(0, calls);
        Assert.AreEqual(0, component.Instance.Items.Count);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldKeepItsItemsWhenTheProviderDelegateIsRecreated()
    {
        // A parent that writes its provider as a lambda hands over a new delegate instance on every render.
        // Only a change of the underlying method is a new data source; anything else would wipe the list.
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, MakeProvider(1));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));

        var first = MakeProvider(1);
        var second = MakeProvider(1);
        Assert.IsFalse(ReferenceEquals(first, second), "The two delegates have to be distinct instances for this test to mean anything.");

        component.Render(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, second);
        });

        Assert.AreEqual(2, component.Instance.Items.Count);

        // A new delegate instance over the very same method, the way a lambda written in a parent's markup
        // is handed over again on every render of that parent.
        static BitInfiniteScrollingItemsProvider<int> MakeProvider(int seed)
            => _ => ValueTask.FromResult<IEnumerable<int>>(new List<int> { seed, seed + 1 });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldReloadWhenTheProviderChanges()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, FirstProvider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Items[0]));

        component.Render(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, SecondProvider);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(2, component.Instance.Items.Count);
            Assert.AreEqual(11, component.Instance.Items[0]);
        });

        ValueTask<IEnumerable<int>> FirstProvider(BitInfiniteScrollingItemsProviderRequest _)
            => ValueTask.FromResult<IEnumerable<int>>(new List<int> { 1, 2 });

        ValueTask<IEnumerable<int>> SecondProvider(BitInfiniteScrollingItemsProviderRequest _)
            => ValueTask.FromResult<IEnumerable<int>>(new List<int> { 11, 12 });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldApplyClassesAndStyles()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(3));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.EndMessage, "The end");
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.Classes, new BitInfiniteScrollingClassStyles { Root = "custom-root", End = "custom-end", LastElement = "custom-last" });
            parameters.Add(p => p.Styles, new BitInfiniteScrollingClassStyles { Root = "color:red", End = "color:blue" });
        });

        component.WaitForAssertion(() =>
        {
            var root = component.Find(".bit-isc");
            Assert.IsTrue(root.ClassList.Contains("custom-root"));
            Assert.IsTrue(root.GetAttribute("style")!.Contains("color:red"));

            var end = component.Find(".bit-isc-end");
            Assert.IsTrue(end.ClassList.Contains("custom-end"));
            Assert.IsTrue(end.GetAttribute("style")!.Contains("color:blue"));

            Assert.IsTrue(component.Find(".bit-isc-lst").ClassList.Contains("custom-last"));
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldHideTheSentinelWhenThereIsNoMoreItem()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(3));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            Assert.IsFalse(component.Instance.HasMore);
            Assert.AreEqual("display:none", component.Find(".bit-isc-lst").GetAttribute("style"));
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldApplyTheLastElementParameters()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.LastElementClass, "sentinel");
            parameters.Add(p => p.LastElementHeight, "64px");
            parameters.Add(p => p.LastElementStyle, "opacity:0.5");
        });

        component.WaitForAssertion(() =>
        {
            var last = component.Find(".bit-isc-lst");
            Assert.IsTrue(last.ClassList.Contains("sentinel"));

            var style = last.GetAttribute("style")!;
            Assert.IsTrue(style.Contains("height:64px"));
            Assert.IsTrue(style.Contains("opacity:0.5"));
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRenderTheBaseClassAttributesOnItsRoot()
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitInfiniteScrolling<int>>(0);
            builder.AddAttribute(1, nameof(BitInfiniteScrolling<int>.ItemsProvider), PagedProvider(3));
            builder.AddAttribute(2, nameof(BitInfiniteScrolling<int>.ItemTemplate), ItemTemplate());
            builder.AddAttribute(3, nameof(BitComponentBase.Id), "the-list");
            builder.AddAttribute(4, nameof(BitComponentBase.Class), "custom-class");
            builder.AddAttribute(5, nameof(BitComponentBase.Style), "margin: 1px");
            builder.AddAttribute(6, "data-test", "list");
            builder.CloseComponent();
        });

        var root = component.Find(".bit-isc");

        Assert.AreEqual("the-list", root.Id);
        Assert.IsTrue(root.ClassList.Contains("custom-class"));
        StringAssert.Contains(root.GetAttribute("style"), "margin: 1px");
        Assert.AreEqual("list", root.GetAttribute("data-test"));
    }

    [TestMethod]
    [DataRow(BitVisibility.Visible, null)]
    [DataRow(BitVisibility.Hidden, "visibility:hidden")]
    [DataRow(BitVisibility.Collapsed, "display:none")]
    public void BitInfiniteScrollingShouldFollowItsVisibility(BitVisibility visibility, string? expectedStyle)
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(3));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Visibility, visibility);
        });

        var style = component.Find(".bit-isc").GetAttribute("style") ?? string.Empty;

        if (expectedStyle is null)
        {
            Assert.IsFalse(style.Contains("visibility:hidden") || style.Contains("display:none"));
        }
        else
        {
            StringAssert.Contains(style, expectedStyle);
        }
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldSayItIsDisabledAndOfferNothingToLoad()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Manual, true);
            parameters.Add(p => p.Disabled, true);
        });

        // The root carries the one hook for "this component is disabled", the sentinel is out of the layout, the
        // manual mode's button is not offered, and the observer is set up without anything to watch.
        Assert.IsTrue(component.Find(".bit-isc").ClassList.Contains("bit-dis"));
        Assert.AreEqual("display:none", component.Find(".bit-isc-lst").GetAttribute("style"));
        Assert.AreEqual(0, component.FindAll(".bit-isc-btn").Count);
        Assert.AreEqual(false, Context.JSInterop.VerifyInvoke("BitBlazorUI.InfiniteScrolling.setup").Arguments[7]);
        Assert.AreEqual(0, component.Instance.Items.Count);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRenderTheLoadMoreTemplateInItsButton()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Manual, true);
            parameters.Add(p => p.LoadMoreText, "Load more");
            parameters.Add(p => p.LoadMoreTemplate, builder => builder.AddMarkupContent(0, "<span class=\"own-more\">Fetch the rest</span>"));
        });

        component.WaitForAssertion(() => Assert.AreEqual(5, component.Instance.Items.Count));

        var button = component.Find(".bit-isc-btn");

        Assert.IsNotNull(button.QuerySelector(".own-more"));
        Assert.IsFalse(button.TextContent.Contains("Load more", StringComparison.Ordinal), "the template replaces the text");
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRenderEachItemThroughChildContent()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(3));
            parameters.Add(p => p.ChildContent, (RenderFragment<int>)(item => builder => builder.AddMarkupContent(0, $"<span class=\"own-item\">Child {item}</span>")));
            parameters.Add(p => p.PageSize, 3);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".own-item").Count));

        Assert.AreEqual("Child 2", component.FindAll(".own-item")[2].TextContent);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRenderNoEndBlockWithoutAnEndMessageOrTemplate()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(3));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsFalse(component.Instance.HasMore));

        Assert.AreEqual(0, component.FindAll(".bit-isc-end").Count);

        component.Render(parameters => parameters.Add(p => p.EndTemplate, builder => builder.AddMarkupContent(0, "<span class=\"own-end\">Fin</span>")));

        Assert.IsNotNull(component.Find(".bit-isc-end .own-end"));
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRenderRtlDirection()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.Preload, true);
        });

        var root = component.Find(".bit-isc");
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        Assert.IsTrue(root.ClassList.Contains("bit-rtl"));
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldNotStartASecondLoadWhileOneIsInFlight()
    {
        var tcs = new TaskCompletionSource<IEnumerable<int>>();
        var calls = 0;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ =>
            {
                calls++;
                return new ValueTask<IEnumerable<int>>(tcs.Task);
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Instance.IsLoading));

        var second = component.InvokeAsync(() => component.Instance.LoadMoreAsync());

        // It is not over before the page is there: a page's own loop over it (load until there are enough items) would
        // otherwise go round without ever letting that page land.
        Assert.IsFalse(second.IsCompleted);

        await component.InvokeAsync(() => tcs.SetResult(new List<int> { 1 }));
        await second;

        Assert.AreEqual(1, calls);
        Assert.AreEqual(1, component.Instance.Items.Count);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldKeepALiveRegionThatFollowsTheState()
    {
        var tcs = new TaskCompletionSource<IEnumerable<int>>();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => new ValueTask<IEnumerable<int>>(tcs.Task));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.LoadingMessage, "Loading the next page");
            parameters.Add(p => p.EmptyText, "Nothing here");
            parameters.Add(p => p.Preload, true);
        });

        // The region exists from the first render on, which is what makes its later changes announceable.
        var status = component.Find(".bit-isc-sts");
        Assert.AreEqual("status", status.GetAttribute("role"));

        component.WaitForAssertion(() => Assert.AreEqual("Loading the next page", component.Find(".bit-isc-sts").TextContent.Trim()));

        tcs.TrySetResult(new List<int>());

        component.WaitForAssertion(() => Assert.AreEqual("Nothing here", component.Find(".bit-isc-sts").TextContent.Trim()));
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRenderTheTabIndex()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.TabIndex, "-1");
        });

        Assert.AreEqual("-1", component.Find(".bit-isc").GetAttribute("tabindex"));
    }

    [TestMethod,
        DataRow(false, null, "auto"),
        DataRow(true, null, "none"),
        DataRow(false, "window", "none"),
        DataRow(false, "#outer", "none")]
    public void BitInfiniteScrollingShouldLeaveItsTabStopToTheScriptWhileItScrollsItsOwnContent(bool feed, string? scrollerSelector, string expected)
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.InfiniteScrolling.setup");

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Feed, feed);
            parameters.Add(p => p.ScrollerSelector, scrollerSelector);
        });

        // A keyboard can only scroll the box it is in, so a list scrolling its own content is a tab stop while that
        // content overflows it - which only the script can measure: a list of no height, scrolled by the page, scrolls
        // nothing. A feed's articles and an outer scroller need no stop of the list.
        Assert.IsFalse(component.Find(".bit-isc").HasAttribute("tabindex"));
        Assert.AreEqual(expected, Context.JSInterop.VerifyInvoke("BitBlazorUI.InfiniteScrolling.setup").Arguments[9]);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldKeepATabIndexThePageWritesAsAnAttribute()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.InfiniteScrolling.setup");

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object> { ["tabindex"] = "-1" });
        });

        // The page's own tab index is the page's: rendered as it is, and never touched by the script.
        Assert.AreEqual("-1", component.Find(".bit-isc").GetAttribute("tabindex"));
        Assert.AreEqual("page", Context.JSInterop.VerifyInvoke("BitBlazorUI.InfiniteScrolling.setup").Arguments[9]);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldPassTheObserverOptionsToJs()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.ScrollerSelector, "window");
            parameters.Add(p => p.RootMargin, "200px");
            parameters.Add(p => p.Threshold, 0.5m);
        });

        var invocation = Context.JSInterop.VerifyInvoke("BitBlazorUI.InfiniteScrolling.setup");

        Assert.AreEqual(component.Instance.UniqueId, invocation.Arguments[0]);
        Assert.AreEqual("window", invocation.Arguments[1]);
        Assert.AreEqual(0.5m, invocation.Arguments[4]);
        Assert.AreEqual("200px", invocation.Arguments[5]);
        Assert.AreEqual(false, invocation.Arguments[6]);
        Assert.AreEqual(true, invocation.Arguments[7]);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRebuildTheObserverWhenItsOptionsChange()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.RootMargin, "100px");
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.InfiniteScrolling.setup"].Count);

        component.Render(parameters => parameters.Add(p => p.RootMargin, "300px"));

        var invocations = Context.JSInterop.Invocations["BitBlazorUI.InfiniteScrolling.setup"];
        Assert.AreEqual(2, invocations.Count);
        Assert.AreEqual("300px", invocations.Last().Arguments[5]);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldNotObserveWithoutAProvider()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
        });

        var invocation = Context.JSInterop.VerifyInvoke("BitBlazorUI.InfiniteScrolling.setup");

        Assert.AreEqual(false, invocation.Arguments[7]);
        Assert.AreEqual("display:none", component.Find(".bit-isc-lst").GetAttribute("style"));
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldLoadWhenTheProviderArrivesAfterTheFirstRender()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Manual, true);
            parameters.Add(p => p.PageSize, 5);
        });

        Assert.AreEqual(0, component.Instance.Items.Count);

        component.Render(parameters => parameters.Add(p => p.ItemsProvider, PagedProvider(20)));

        component.WaitForAssertion(() => Assert.AreEqual(5, component.Instance.Items.Count));
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldInvokeTheScrollJsInterop()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
        });

        await component.InvokeAsync(() => component.Instance.ScrollToTopAsync());
        await component.InvokeAsync(() => component.Instance.ScrollToBottomAsync(true));

        var invocations = Context.JSInterop.Invocations["BitBlazorUI.InfiniteScrolling.scrollTo"];

        Assert.AreEqual(2, invocations.Count);
        Assert.AreEqual(false, invocations.First().Arguments[1]);
        Assert.AreEqual(true, invocations.Last().Arguments[1]);
        Assert.AreEqual(true, invocations.Last().Arguments[2]);
    }

    [TestMethod]
    public void BitInfiniteScrollingReversedShouldAnchorTheScrollAroundThePrepend()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, request =>
                ValueTask.FromResult<IEnumerable<int>>(new List<int> { request.Skip, request.Skip + 1 }));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Reversed, true);
            parameters.Add(p => p.Preload, true);
        });

        // The first page lands the viewport on the newest items instead of leaving it at the top, where the
        // sentinel would immediately ask for the next page.
        component.WaitForAssertion(() => Context.JSInterop.VerifyInvoke("BitBlazorUI.InfiniteScrolling.scrollTo"));

        component.InvokeAsync(() => component.Instance.LoadMoreAsync()).GetAwaiter().GetResult();

        component.WaitForAssertion(() =>
        {
            Context.JSInterop.VerifyInvoke("BitBlazorUI.InfiniteScrolling.prepareScroll");
            Context.JSInterop.VerifyInvoke("BitBlazorUI.InfiniteScrolling.restoreScroll");
        });
    }

    [TestMethod]
    public async Task BitInfiniteScrollingReversedShouldAnchorTheScrollBeforeTheAutoLoadLimitRebuildsTheObserver()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Reversed, true);
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.AutoLoadLimit, 2);
        });

        component.WaitForAssertion(() => Context.JSInterop.VerifyInvoke("BitBlazorUI.InfiniteScrolling.scrollTo"));

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.InfiniteScrolling.setup"].Count);

        // Held open, so what has run by the time the scroll is restored can be told apart from what runs after.
        var restore = Context.JSInterop.SetupVoid("BitBlazorUI.InfiniteScrolling.restoreScroll", _ => true);

        // The page that uses up the limit is prepended AND switches the list to its button, which rebuilds the
        // JS instance - the one holding the geometry recorded before the prepend.
        _ = component.InvokeAsync(() => component.Instance._LoadMoreItems());

        component.WaitForAssertion(() => Assert.AreEqual(1, restore.Invocations.Count));

        Context.JSInterop.VerifyInvoke("BitBlazorUI.InfiniteScrolling.prepareScroll");
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.InfiniteScrolling.setup"].Count,
                        "The rebuild drops the geometry before the scroll is restored from it.");

        await component.InvokeAsync(() => restore.SetVoidResult());

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(10, component.Instance.Items.Count);
            Assert.AreEqual(2, Context.JSInterop.Invocations["BitBlazorUI.InfiniteScrolling.setup"].Count);
        });

        // The rebuilt instance does not watch the sentinel of a list that now waits for its button.
        Assert.AreEqual(false, Context.JSInterop.Invocations["BitBlazorUI.InfiniteScrolling.setup"].Last().Arguments[7]);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldKeepLoadingWhenTheProviderResultSaysThereIsMore()
    {
        // The page is shorter than the requested count, which would end the list on its own; the result says
        // otherwise and the result wins.
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, ResultProvider(3, hasMore: true));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(3, component.Instance.Items.Count);
            Assert.IsTrue(component.Instance.HasMore);
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldEndWhenTheProviderResultSaysThereIsNoMore()
    {
        // A full page would keep the list going; the result ends it after the very first one.
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, ResultProvider(100, hasMore: false));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.EndMessage, "That is all");
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(5, component.Instance.Items.Count);
            Assert.IsFalse(component.Instance.HasMore);
            Assert.IsTrue(component.Markup.Contains("That is all"));
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldEndOnAnEmptyPageEvenWhenTheProviderResultSaysThereIsMore()
    {
        // The Skip of the next request is the number of the loaded items, so a page that carries none cannot
        // move the paging window along and would be requested again and again; it ends the list whatever the
        // result says about the data that is left.
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, ResultProvider(0, hasMore: true));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(0, component.Instance.Items.Count);
            Assert.IsFalse(component.Instance.HasMore);
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldExposeTheTotalCountOfTheProviderResult()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, ResultProvider(42, totalCount: 42));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(42, component.Instance.TotalCount));
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldHaveNoTotalCountWithoutAProviderResult()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(5, component.Instance.Items.Count));

        Assert.IsNull(component.Instance.TotalCount);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldReloadWhenTheResetKeyChanges()
    {
        var requests = 0;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20, _ => requests++));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.ResetKey, "even");
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, requests));

        component.Render(parameters => parameters.Add(p => p.ResetKey, "odd"));

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(2, requests);
            Assert.AreEqual(5, component.Instance.Items.Count);
        });
    }

    [TestMethod]
    [DataRow(true, false, DisplayName = "Preload")]
    [DataRow(false, true, DisplayName = "Manual")]
    [DataRow(false, false, DisplayName = "Automatic")]
    public async Task BitInfiniteScrollingShouldDropTheFirstLoadWhenTheResetKeyChangesDuringIt(bool preload, bool manual)
    {
        // The filter changes before the first page of the previous one has arrived, so there is neither an item
        // nor a finished load yet: the running load is still the one of the previous filter, though.
        var filter = "old";
        var requests = new List<string>();
        var oldToken = CancellationToken.None;
        var oldPage = new TaskCompletionSource<IEnumerable<int>>();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, request =>
            {
                requests.Add(filter);

                if (filter != "old") return ValueTask.FromResult<IEnumerable<int>>(new List<int> { 7, 8 });

                oldToken = request.CancellationToken;
                return new ValueTask<IEnumerable<int>>(oldPage.Task);
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Manual, manual);
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, preload);
            parameters.Add(p => p.ResetKey, "old");
        });

        // The observer is what starts the first load of the automatic mode.
        var observed = preload || manual ? Task.CompletedTask : component.InvokeAsync(() => component.Instance._LoadMoreItems());

        component.WaitForAssertion(() => Assert.IsTrue(component.Instance.IsLoading));

        filter = "new";
        component.Render(parameters => parameters.Add(p => p.ResetKey, "new"));

        Assert.IsTrue(oldToken.IsCancellationRequested);

        oldPage.SetResult(new List<int> { 1, 2, 3 });
        await observed;

        component.WaitForAssertion(() =>
        {
            Assert.IsFalse(component.Instance.IsLoading);
            CollectionAssert.AreEqual(new[] { "old", "new" }, requests);
            CollectionAssert.AreEqual(new[] { 7, 8 }, component.Instance.Items.ToArray());
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldKeepTheFirstLoadWhileTheResetKeyIsUnchanged()
    {
        var requests = 0;
        var page = new TaskCompletionSource<IEnumerable<int>>();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ =>
            {
                requests++;
                return new ValueTask<IEnumerable<int>>(page.Task);
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.ResetKey, "even");
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Instance.IsLoading));

        component.Render(parameters => parameters.Add(p => p.LoadingMessage, "Working..."));

        page.SetResult(new List<int> { 1, 2 });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));

        Assert.AreEqual(1, requests);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldDropTheFirstLoadWhenTheProviderChangesDuringIt()
    {
        var firstPage = new TaskCompletionSource<IEnumerable<int>>();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, FirstProvider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Instance.IsLoading));

        component.Render(parameters => parameters.Add(p => p.ItemsProvider, SecondProvider));

        firstPage.SetResult(new List<int> { 1, 2, 3 });

        component.WaitForAssertion(() =>
        {
            Assert.IsFalse(component.Instance.IsLoading);
            CollectionAssert.AreEqual(new[] { 11, 12 }, component.Instance.Items.ToArray());
        });

        ValueTask<IEnumerable<int>> FirstProvider(BitInfiniteScrollingItemsProviderRequest _) => new(firstPage.Task);

        ValueTask<IEnumerable<int>> SecondProvider(BitInfiniteScrollingItemsProviderRequest _)
            => ValueTask.FromResult<IEnumerable<int>>(new List<int> { 11, 12 });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldNotReloadWhileTheResetKeyIsUnchanged()
    {
        var requests = 0;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20, _ => requests++));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.ResetKey, "even");
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, requests));

        component.Render(parameters => parameters.Add(p => p.ResetKey, "even"));
        component.Render(parameters => parameters.Add(p => p.LoadingMessage, "Working..."));

        Assert.AreEqual(1, requests);
        Assert.AreEqual(5, component.Instance.Items.Count);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldNotReloadForTheFirstResetKey()
    {
        // The first value is what the component starts with, not a change of it.
        var requests = 0;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20, _ => requests++));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.ResetKey, "even");
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(5, component.Instance.Items.Count));

        Assert.AreEqual(1, requests);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingSetItemsAsyncShouldReplaceTheLoadedItems()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(5, component.Instance.Items.Count));

        await component.InvokeAsync(() => component.Instance.SetItemsAsync([100, 200]));

        CollectionAssert.AreEqual(new List<int> { 100, 200 }, component.Instance.Items.ToList());
        Assert.IsTrue(component.Markup.Contains("Item 100"));
        Assert.IsFalse(component.Markup.Contains("Item 0"));
    }

    [TestMethod]
    public async Task BitInfiniteScrollingRemoveItemAsyncShouldRemoveTheItem()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(20));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 3);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.Instance.Items.Count));

        var removed = false;
        await component.InvokeAsync(async () => removed = await component.Instance.RemoveItemAsync(1));

        Assert.IsTrue(removed);
        CollectionAssert.AreEqual(new List<int> { 0, 2 }, component.Instance.Items.ToList());

        var missing = true;
        await component.InvokeAsync(async () => missing = await component.Instance.RemoveItemAsync(99));

        Assert.IsFalse(missing);
        Assert.AreEqual(2, component.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingRemoveItemAsyncShouldReopenAListThatOnlyTheCapHadClosed()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 3);
            parameters.Add(p => p.MaxItems, 3);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsFalse(component.Instance.HasMore));

        await component.InvokeAsync(() => component.Instance.RemoveItemAsync(0));

        Assert.IsTrue(component.Instance.HasMore);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingRemoveItemAsyncShouldNotReopenAListThatRanOutOfData()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(3));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.MaxItems, 10);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsFalse(component.Instance.HasMore));

        await component.InvokeAsync(() => component.Instance.RemoveItemAsync(0));

        Assert.IsFalse(component.Instance.HasMore);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingAppendItemsAsyncShouldRespectMaxItems()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.MaxItems, 3);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));

        await component.InvokeAsync(() => component.Instance.AppendItemsAsync([7, 8, 9]));

        CollectionAssert.AreEqual(new List<int> { 0, 1, 7 }, component.Instance.Items.ToList());
        Assert.IsFalse(component.Instance.HasMore);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingPrependItemsAsyncShouldRespectMaxItems()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.MaxItems, 3);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));

        await component.InvokeAsync(() => component.Instance.PrependItemsAsync([7, 8, 9]));

        // The surplus goes from the start of what was just written, so the items that were on screen stay.
        CollectionAssert.AreEqual(new List<int> { 9, 0, 1 }, component.Instance.Items.ToList());
        Assert.IsFalse(component.Instance.HasMore);
    }

    [TestMethod]
    public void BitInfiniteScrollingReversedShouldTrimAnOvershootingPageFromItsStart()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            // A provider that ignores the requested count and always returns five items.
            parameters.Add(p => p.ItemsProvider, _ => ValueTask.FromResult<IEnumerable<int>>(Enumerable.Range(0, 5).ToList()));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Reversed, true);
            parameters.Add(p => p.MaxItems, 3);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            // The newest end of a reversed list is its bottom, so the oldest of the page is what is dropped.
            CollectionAssert.AreEqual(new List<int> { 2, 3, 4 }, component.Instance.Items.ToList());
            Assert.IsFalse(component.Instance.HasMore);
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRenderTheHorizontalMode()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Horizontal, true);
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            Assert.IsTrue(component.Find(".bit-isc").ClassList.Contains("bit-isc-hor"));

            // The sentinel is thin along the scroll axis and spans the cross axis, which is the other way
            // around in the horizontal mode - and there the flex line is what stretches it.
            var style = component.Find(".bit-isc-lst").GetAttribute("style")!;
            Assert.IsTrue(style.Contains("width:1px"));
            Assert.IsTrue(style.Contains("height:auto"));
        });
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldApplyTheLastElementWidth()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Horizontal, true);
            parameters.Add(p => p.LastElementWidth, "48px");
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-isc-lst").GetAttribute("style")!.Contains("width:48px")));
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldPassTheHorizontalFlagToJs()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Horizontal, true);
        });

        Assert.AreEqual(true, Context.JSInterop.VerifyInvoke("BitBlazorUI.InfiniteScrolling.setup").Arguments[6]);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRebuildTheObserverWhenTheAxisChanges()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.InfiniteScrolling.setup"].Count);

        component.Render(parameters => parameters.Add(p => p.Horizontal, true));

        var invocations = Context.JSInterop.Invocations["BitBlazorUI.InfiniteScrolling.setup"];
        Assert.AreEqual(2, invocations.Count);
        Assert.AreEqual(true, invocations.Last().Arguments[6]);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldStopScrollingItselfWhenItHandsTheScrollerOver()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
        });

        Assert.IsFalse(component.Find(".bit-isc").ClassList.Contains("bit-isc-ext"));

        component.Render(parameters => parameters.Add(p => p.ScrollerSelector, "window"));

        Assert.IsTrue(component.Find(".bit-isc").ClassList.Contains("bit-isc-ext"));
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldWrapTheItemsOnlyWhenTheyAreKeyed()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(3));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 3);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.Instance.Items.Count));

        Assert.AreEqual(0, component.FindAll(".bit-isc-itm").Count);

        component.Render(parameters => parameters.Add(p => p.ItemKey, (Func<int, object>)(item => item)));

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(3, component.FindAll(".bit-isc-itm").Count);
            Assert.IsTrue(component.Markup.Contains("Item 2"));
        });
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public async Task BitInfiniteScrollingShouldRenderAnItemThatComesTwice(bool feed)
    {
        // An item added at the top moves the others down by one, so the second page starts with the last one of the first.
        List<string> source = ["mug", "plate", "knife", "spoon"];

        var component = RenderComponent<BitInfiniteScrolling<string>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, request => ValueTask.FromResult<IEnumerable<string>>(source.Skip(request.Skip).Take(request.Count).ToList()));
            parameters.Add(p => p.ItemTemplate, item => builder => builder.AddContent(0, item));
            parameters.Add(p => p.ItemKey, item => item);
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.Feed, feed);
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));

        source.Insert(0, "bowl");
        await component.InvokeAsync(() => component.Instance.LoadMoreAsync());

        var rows = feed ? "article" : ".bit-isc-itm";
        CollectionAssert.AreEqual(new[] { "mug", "plate", "plate", "knife" }, component.FindAll(rows).Select(row => row.TextContent.Trim()).ToArray());

        // The list goes on from there as any other.
        await component.InvokeAsync(() => component.Instance.LoadMoreAsync());
        CollectionAssert.AreEqual(new[] { "mug", "plate", "plate", "knife", "spoon" }, component.FindAll(rows).Select(row => row.TextContent.Trim()).ToArray());
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldKeepTheLiveRegionOutOfTheBusyState()
    {
        // The live region sits inside the root, and a busy root would tell assistive technology to hold back
        // the very announcement it carries.
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
        });

        var status = component.Find(".bit-isc-sts");

        Assert.AreEqual("status", status.GetAttribute("role"));
        Assert.AreEqual("false", status.GetAttribute("aria-busy"));
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldInvokeTheScrollOffsetJsInterop()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
        });

        Context.JSInterop.Setup<double>("BitBlazorUI.InfiniteScrolling.getScrollOffset", component.Instance.UniqueId).SetResult(120);

        await component.InvokeAsync(() => component.Instance.ScrollToOffsetAsync(120, true));

        var invocation = Context.JSInterop.VerifyInvoke("BitBlazorUI.InfiniteScrolling.scrollToOffset");
        Assert.AreEqual(120d, invocation.Arguments[1]);
        Assert.AreEqual(true, invocation.Arguments[2]);

        var offset = 0d;
        await component.InvokeAsync(async () => offset = await component.Instance.GetScrollOffsetAsync());

        Assert.AreEqual(120d, offset);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingRefreshShouldLeaveTheTokenOfTheRunningLoadUsable()
    {
        // The refresh cancels the load that is in flight, but the provider is still inside it: a cancellation
        // source that was disposed along the way makes its own token throw instead of reporting the cancel.
        var checks = 0;
        Exception? providerException = null;
        var started = new TaskCompletionSource();
        var release = new TaskCompletionSource();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, async request =>
            {
                started.TrySetResult();

                await release.Task;

                try
                {
                    using var registration = request.CancellationToken.Register(() => { });
                }
                catch (Exception ex)
                {
                    providerException = ex;
                }

                Interlocked.Increment(ref checks);

                return (IEnumerable<int>)new List<int>();
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        await started.Task;

        var refresh = component.InvokeAsync(() => component.Instance.RefreshDataAsync());

        release.SetResult();

        await refresh;

        component.WaitForAssertion(() => Assert.AreEqual(2, Volatile.Read(ref checks)));

        Assert.IsNull(providerException);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingManualButtonShouldStayDisabledInPlaceWhileItsLoadRuns()
    {
        // A button that is taken out of the DOM while its own load runs drops the keyboard focus that pressed
        // it back to the top of the page.
        var calls = 0;
        var release = new TaskCompletionSource();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, async request =>
            {
                if (Interlocked.Increment(ref calls) > 1)
                {
                    await release.Task;
                }

                return (IEnumerable<int>)Enumerable.Range(request.Skip, request.Count).ToList();
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Manual, true);
            parameters.Add(p => p.PageSize, 3);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.Instance.Items.Count));

        var load = component.InvokeAsync(() => component.Instance.LoadMoreAsync());

        component.WaitForAssertion(() =>
        {
            Assert.IsTrue(component.Instance.IsLoading);
            var button = component.Find(".bit-isc-btn");
            Assert.AreEqual("true", button.GetAttribute("aria-disabled"));
            Assert.IsFalse(button.HasAttribute("disabled"), "A disabled button drops the focus that pressed it.");
        });

        release.SetResult();

        await load;

        component.WaitForAssertion(() => Assert.IsFalse(component.Find(".bit-isc-btn").HasAttribute("aria-disabled")));
    }

    [TestMethod]
    public async Task BitInfiniteScrollingRetryButtonShouldKeepSayingRetryWhileTheRetryRuns()
    {
        var calls = 0;
        var release = new TaskCompletionSource();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, async request =>
            {
                if (Interlocked.Increment(ref calls) == 1) throw new InvalidOperationException("boom");

                await release.Task;

                return (IEnumerable<int>)Enumerable.Range(request.Skip, request.Count).ToList();
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.LoadMoreText, "Load more");
            parameters.Add(p => p.RetryText, "Retry");
            parameters.Add(p => p.PageSize, 3);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual("Retry", component.Find(".bit-isc-btn").TextContent.Trim()));

        var click = Task.Run(() => component.Find(".bit-isc-btn").Click());

        // The error is cleared as soon as the retry starts, but the button that started it keeps its place
        // and its label until that retry is over.
        component.WaitForAssertion(() =>
        {
            Assert.IsTrue(component.Instance.IsLoading);

            var button = component.Find(".bit-isc-btn");
            Assert.AreEqual("true", button.GetAttribute("aria-disabled"));
            Assert.AreEqual("Retry", button.TextContent.Trim());
        });

        release.SetResult();

        await click;

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(3, component.Instance.Items.Count);
            Assert.AreEqual(0, component.FindAll(".bit-isc-btn").Count);
        });
    }

    [TestMethod]
    public async Task BitInfiniteScrollingButtonClickedWhileItsRetryRunsShouldBeIgnored()
    {
        var calls = 0;
        var release = new TaskCompletionSource();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, async request =>
            {
                if (Interlocked.Increment(ref calls) == 1) throw new InvalidOperationException("boom");

                await release.Task;

                return (IEnumerable<int>)Enumerable.Range(request.Skip, request.Count).ToList();
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.RetryText, "Retry");
            parameters.Add(p => p.PageSize, 3);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual("Retry", component.Find(".bit-isc-btn").TextContent.Trim()));

        var click = Task.Run(() => component.Find(".bit-isc-btn").Click());

        component.WaitForAssertion(() => Assert.IsTrue(component.Instance.IsLoading));

        // The button is only marked disabled, so it still takes a click: one that lands mid-retry changes nothing.
        await component.InvokeAsync(() => component.Find(".bit-isc-btn").Click());

        var button = component.Find(".bit-isc-btn");
        Assert.AreEqual("Retry", button.TextContent.Trim());
        Assert.AreEqual(2, calls);

        release.SetResult();

        await click;

        component.WaitForAssertion(() => Assert.AreEqual(3, component.Instance.Items.Count));
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldInvokeOnEndWhenAppendedItemsFillTheCap()
    {
        var ends = 0;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.MaxItems, 3);
            parameters.Add(p => p.OnEnd, () => ends++);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));

        Assert.AreEqual(0, ends);

        await component.InvokeAsync(() => component.Instance.AppendItemsAsync([9]));

        Assert.AreEqual(3, component.Instance.Items.Count);
        Assert.AreEqual(1, ends);
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldRenderTheEmptyStateWhenTheCapLeavesNoRoom()
    {
        // Nothing can ever be loaded, which still counts as a list that has been through its loading.
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.MaxItems, 0);
            parameters.Add(p => p.EmptyText, "Nothing here");
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(0, component.Instance.Items.Count);
            Assert.IsFalse(component.Instance.HasMore);
            Assert.IsTrue(component.Markup.Contains("Nothing here"));
        });
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldTreatANegativeCapAsZero()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.MaxItems, -5);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(0, component.Instance.Items.Count);
            Assert.IsFalse(component.Instance.HasMore);
        });

        // The surplus of a negative cap over an empty list comes out positive, which would hand the trimming
        // a range that does not exist.
        await component.InvokeAsync(() => component.Instance.AppendItemsAsync([1, 2]));

        Assert.AreEqual(0, component.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingSetItemsAsyncShouldDropTheInFlightPage()
    {
        var release = new TaskCompletionSource();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, async request =>
            {
                await release.Task;

                return (IEnumerable<int>)new List<int> { 1, 2, 3 };
            });
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Instance.IsLoading));

        await component.InvokeAsync(() => component.Instance.SetItemsAsync([50, 60]));

        Assert.IsFalse(component.Instance.IsLoading);

        // Released on the renderer's dispatcher, where the dropped page's load resumes, so it has run by the time this
        // returns. Released from the test, the items would still read [50, 60] while that load was waiting its turn, and
        // the check below would pass before what it guards against (the late page landing) could happen.
        await component.InvokeAsync(release.SetResult);

        component.WaitForAssertion(() => CollectionAssert.AreEqual(new List<int> { 50, 60 }, component.Instance.Items.ToList()));
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldDisposeJsInterop()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.InfiniteScrolling.setup");
        Context.JSInterop.SetupVoid("BitBlazorUI.InfiniteScrolling.dispose");

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
        });

        await component.Instance.DisposeAsync();

        Context.JSInterop.VerifyInvoke("BitBlazorUI.InfiniteScrolling.dispose");
    }

    [TestMethod]
    public async Task BitInfiniteScrollingDisposeShouldKeepItsDotNetReferenceUntilTheObserverIsDisconnected()
    {
        // The script answers later, the way it does in a browser: until the observer is disconnected it still asks for
        // the next page through the reference it was set up with.
        var dispose = Context.JSInterop.SetupVoid("BitBlazorUI.InfiniteScrolling.dispose", _ => true);

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
        });

        var setup = Context.JSInterop.Invocations.First(i => i.Identifier == "BitBlazorUI.InfiniteScrolling.setup");
        var reference = (DotNetObjectReference<BitInfiniteScrolling<int>>)setup.Arguments[10]!;
        var infiniteScrolling = component.Instance;

        var disposal = Context.DisposeComponentsAsync();

        Assert.HasCount(1, dispose.Invocations);
        Assert.AreSame(infiniteScrolling, reference.Value);

        dispose.SetVoidResult();
        await disposal;

        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = reference.Value);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingDisposeShouldNotThrow()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.InfiniteScrolling.setup");
        Context.JSInterop.SetupVoid("BitBlazorUI.InfiniteScrolling.dispose");

        var component = RenderComponent<BitInfiniteScrolling<int>>(p =>
        {
            p.Add(x => x.ItemsProvider, _ =>
                ValueTask.FromResult<IEnumerable<int>>(new List<int> { 1, 2, 3 }));
            p.Add(x => x.ItemTemplate, ItemTemplate());
        });

        await component.Instance.DisposeAsync();
    }

    [TestMethod]
    public async Task BitInfiniteScrollingDisposeDuringLoadShouldNotThrow()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.InfiniteScrolling.setup");
        Context.JSInterop.SetupVoid("BitBlazorUI.InfiniteScrolling.dispose");

        var tcs = new TaskCompletionSource<IEnumerable<int>>();

        var component = RenderComponent<BitInfiniteScrolling<int>>(p =>
        {
            p.Add(x => x.ItemsProvider, _ => new ValueTask<IEnumerable<int>>(tcs.Task));
            p.Add(x => x.ItemTemplate, ItemTemplate());
            p.Add(x => x.Preload, true);
        });

        await component.Instance.DisposeAsync();

        tcs.TrySetCanceled();
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldCancelTheInFlightRequestOnDispose()
    {
        var cancelled = false;

        var component = RenderComponent<BitInfiniteScrolling<int>>(p =>
        {
            p.Add(x => x.ItemsProvider, async request =>
            {
                request.CancellationToken.Register(() => cancelled = true);
                await Task.Delay(Timeout.Infinite, request.CancellationToken);
                return new List<int>();
            });
            p.Add(x => x.ItemTemplate, ItemTemplate());
            p.Add(x => x.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Instance.IsLoading));

        await component.Instance.DisposeAsync();

        Assert.IsTrue(cancelled);
    }
    [TestMethod]
    public async Task BitInfiniteScrollingShouldNotEndOnAShortPageWhenOnlyMaxItemsNarrowsTheRequest()
    {
        // Without a PageSize there is no expected page size to compare against, so a page that is shorter
        // than the room the cap still has says nothing about the end of the data. Reading the cap-derived
        // count as one would stop this list after its very first page.
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, Provider);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.MaxItems, 100);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.Instance.Items.Count));

        Assert.IsTrue(component.Instance.HasMore);

        await component.InvokeAsync(() => component.Instance.LoadMoreAsync());

        Assert.AreEqual(6, component.Instance.Items.Count);
        Assert.IsTrue(component.Instance.HasMore);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldRenderTheEmptyStateOfAListTheCapNeverLetsLoad()
    {
        // The load ends before it starts, and its caller may be the JS callback, which renders nothing of
        // its own: the empty state has to be rendered from inside the load.
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.MaxItems, 0);
            parameters.Add(p => p.EmptyText, "Nothing here");
        });

        Assert.IsFalse(component.Markup.Contains("Nothing here"));

        await component.InvokeAsync(() => component.Instance.RefreshDataAsync());

        Assert.IsTrue(component.Markup.Contains("Nothing here"));
    }

    [TestMethod]
    public async Task BitInfiniteScrollingSetItemsAsyncShouldReopenAListThatOnlyTheCapHadClosed()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 3);
            parameters.Add(p => p.MaxItems, 3);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsFalse(component.Instance.HasMore));

        await component.InvokeAsync(() => component.Instance.SetItemsAsync([100]));

        Assert.IsTrue(component.Instance.HasMore);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingRemoveItemAsyncShouldReopenAListThatOnlyTheCapHadClosedFromTheProvider()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.MaxItems, 3);
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));

        // The list is filled to its cap by hand, and then taken back below it by hand as well.
        await component.InvokeAsync(() => component.Instance.AppendItemsAsync([7]));

        Assert.IsFalse(component.Instance.HasMore);

        await component.InvokeAsync(() => component.Instance.RemoveItemAsync(7));

        Assert.IsTrue(component.Instance.HasMore);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingSetItemsAsyncShouldClearAFailedLoad()
    {
        // A stale error block (and the retry button with it) must not survive on top of items that were
        // handed over afterwards, and the sentinel has to be watched again once it is gone.
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => throw new InvalidOperationException("boom"));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.ErrorMessage, "It failed");
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsNotNull(component.Instance.Error));

        await component.InvokeAsync(() => component.Instance.SetItemsAsync([1, 2]));

        Assert.IsNull(component.Instance.Error);
        Assert.IsFalse(component.Markup.Contains("It failed"));
        Assert.IsFalse(component.Markup.Contains("bit-isc-btn"));
        Assert.IsTrue(component.Markup.Contains("Item 1"));
    }

    [TestMethod]
    public async Task BitInfiniteScrollingAppendItemsAsyncShouldClearAFailedLoad()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => throw new InvalidOperationException("boom"));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.ErrorMessage, "It failed");
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsNotNull(component.Instance.Error));

        await component.InvokeAsync(() => component.Instance.AppendItemsAsync([1]));

        Assert.IsNull(component.Instance.Error);
        Assert.IsFalse(component.Markup.Contains("It failed"));
    }

    [TestMethod]
    public async Task BitInfiniteScrollingPrependItemsAsyncShouldClearAFailedLoad()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => throw new InvalidOperationException("boom"));
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.ErrorMessage, "It failed");
            parameters.Add(p => p.Preload, true);
        });

        component.WaitForAssertion(() => Assert.IsNotNull(component.Instance.Error));

        await component.InvokeAsync(() => component.Instance.PrependItemsAsync([1]));

        Assert.IsNull(component.Instance.Error);
        Assert.IsFalse(component.Markup.Contains("It failed"));
    }

    private const string JS = "BitBlazorUI.InfiniteScrolling.";

    [TestMethod]
    public void BitInfiniteScrollingShouldCompareACollectionResetKeyByItsElements()
    {
        var requests = 0;
        var page = new TaskCompletionSource<IEnumerable<int>>();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ =>
            {
                requests++;
                return new ValueTask<IEnumerable<int>>(page.Task);
            });
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.ResetKey, new object[] { "books", new List<int> { 1, 2 } });
        });

        component.Render(parameters => parameters.Add(p => p.ResetKey, new object[] { "books", new List<int> { 1, 2 } }));

        Assert.AreEqual(1, requests);

        page.SetResult([1]);
        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Items.Count));

        component.Render(parameters => parameters.Add(p => p.ResetKey, new object[] { "books", new List<int> { 1, 2 } }));
        Assert.AreEqual(1, requests);

        component.Render(parameters => parameters.Add(p => p.ResetKey, new object[] { "books", new List<int> { 1, 3 } }));
        Assert.AreEqual(2, requests);

        component.Render(parameters => parameters.Add(p => p.ResetKey, ("books", new[] { 1 })));
        Assert.AreEqual(3, requests);

        component.Render(parameters => parameters.Add(p => p.ResetKey, ("books", new[] { 1 })));
        Assert.AreEqual(3, requests);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task BitInfiniteScrollingShouldShowItsItemsWhenEachRenderBringsAnotherResetKey(bool rendersAtOnce)
    {
        // The provider renders the page (a busy flag of its own), and each render of the page creates the key anew.
        var requests = 0;
        IRenderedComponent<BitInfiniteScrolling<int>> component = default!;

        component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, async _ =>
            {
                requests++;
                if (rendersAtOnce) RenderPage();
                await Task.Delay(1);
                if (rendersAtOnce is false) RenderPage();
                return [1, 2];
            });
            parameters.Add(p => p.ResetKey, new object());
        });

        await component.InvokeAsync(() => component.Instance._LoadMoreItems());

        component.WaitForAssertion(() =>
        {
            Assert.IsFalse(component.Instance.IsLoading);
            Assert.AreEqual(2, component.Instance.Items.Count);
        });

        Assert.AreEqual(1, requests);

        // Nor does a key that did change start a chain of them.
        RenderPage();

        component.WaitForAssertion(() =>
        {
            Assert.IsFalse(component.Instance.IsLoading);
            Assert.AreEqual(2, component.Instance.Items.Count);
        });

        Assert.AreEqual(2, requests);

        void RenderPage()
        {
            // Not without a limit, which would overflow the stack instead of failing the test.
            if (requests < 50) component.Render(parameters => parameters.Add(p => p.ResetKey, new object()));
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task BitInfiniteScrollingShouldNotLoopWhenTheProviderRendersThePageDuringARender(bool sync)
    {
        // Preload calls the provider in the middle of a render, so the render it asks for runs once the call has returned.
        var requests = 0;
        RenderedPage page = default!;
        BitInfiniteScrolling<int> list = default!;
        using var renderer = new LateRenderer(Services);

        await renderer.Dispatcher.InvokeAsync(() => renderer.AddPage(builder =>
        {
            builder.OpenComponent<BitInfiniteScrolling<int>>(0);
            builder.AddComponentParameter(1, "ItemsProvider", (BitInfiniteScrollingItemsProvider<int>)(async _ =>
            {
                // Not without a limit, which would hang the test instead of failing it.
                if (++requests < 100) page.Render();
                if (sync is false) await Task.Delay(1);
                return [1, 2];
            }));
            builder.AddComponentParameter(2, "Preload", true);
            builder.AddComponentParameter(3, "ResetKey", new object());
            builder.AddComponentReferenceCapture(4, instance => list = (BitInfiniteScrolling<int>)instance);
            builder.CloseComponent();
        }, created => page = created));

        for (var i = 0; i < 50 && list.IsLoading; i++) await Task.Delay(10);

        Assert.IsTrue(requests <= 20, $"The provider was called {requests} times.");
        Assert.AreEqual(2, list.Items.Count);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingLoadMoreAsyncShouldNotWaitForThePageOfTheProviderThatCallsIt()
    {
        BitInfiniteScrolling<int> list = default!;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters => parameters.Add(p => p.ItemsProvider, async _ =>
        {
            await Task.Yield();
            await list.LoadMoreAsync();
            return [1];
        }));
        list = component.Instance;

        await component.InvokeAsync(() => list._LoadMoreItems()).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.AreEqual(1, list.Items.Count);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingRefreshDataAsyncShouldWaitForTheLoadThatReplacedIt()
    {
        var pages = new List<TaskCompletionSource<IEnumerable<int>>>();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, request =>
            {
                var page = new TaskCompletionSource<IEnumerable<int>>();
                request.CancellationToken.Register(() => page.TrySetCanceled());
                pages.Add(page);
                return new ValueTask<IEnumerable<int>>(page.Task);
            });
            parameters.Add(p => p.ResetKey, "old");
        });

        var refresh = component.InvokeAsync(() => component.Instance.RefreshDataAsync());

        component.Render(parameters => parameters.Add(p => p.ResetKey, "new"));

        Assert.AreEqual(2, pages.Count);
        Assert.IsFalse(refresh.IsCompleted);

        await component.InvokeAsync(() => pages[1].SetResult([7, 8]));
        await refresh;

        CollectionAssert.AreEqual(new[] { 7, 8 }, component.Instance.Items.ToArray());
        Assert.IsFalse(component.Instance.IsLoading);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldAnswerTheScriptAsSoonAsItsLoadIsDropped()
    {
        // The script asks for no other page until its call returns, and this provider ignores the token.
        var never = new TaskCompletionSource<IEnumerable<int>>();
        var requests = 0;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => ++requests == 1 ? new(never.Task) : ValueTask.FromResult<IEnumerable<int>>([7, 8]));
            parameters.Add(p => p.ResetKey, "old");
        });

        var load = component.InvokeAsync(() => component.Instance._LoadMoreItems());

        component.Render(parameters => parameters.Add(p => p.ResetKey, "new"));

        await load.WaitAsync(TimeSpan.FromSeconds(5));

        // Nor does the new page wait for the old call longer than for a moment.
        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public void BitInfiniteScrollingShouldNotCallTheProviderWhileACanceledCallIsStillEnding()
    {
        var running = 0;
        var overlapped = false;
        var filter = "old";

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, async request =>
            {
                overlapped |= ++running > 1;
                try
                {
                    if (filter == "old") await Task.Delay(Timeout.Infinite, request.CancellationToken);
                    return [7, 8];
                }
                finally
                {
                    // The unwinding of a canceled query.
                    if (filter == "new") await Task.Delay(20, CancellationToken.None);
                    running--;
                }
            });
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.ResetKey, "old");
        });

        filter = "new";
        component.Render(parameters => parameters.Add(p => p.ResetKey, "new"));

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count), TimeSpan.FromSeconds(5));

        Assert.IsFalse(overlapped);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldReportTheErrorOfALoadThatIsRefreshedMeanwhile()
    {
        var errors = new List<Exception?>();
        var requests = 0;
        var unobserve = Context.JSInterop.SetupVoid(JS + "unobserve", _ => true);

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => ++requests == 1 ? throw new InvalidOperationException("boom") : ValueTask.FromResult<IEnumerable<int>>([7]));
            parameters.Add(p => p.OnError, ex => errors.Add(ex));
            parameters.Add(p => p.ResetKey, "old");
        });

        var load = component.InvokeAsync(() => component.Instance._LoadMoreItems());
        Assert.HasCount(1, unobserve.Invocations);

        component.Render(parameters => parameters.Add(p => p.ResetKey, "new"));

        await component.InvokeAsync(() => unobserve.SetVoidResult());
        await load;

        Assert.HasCount(1, errors);
        Assert.AreEqual("boom", errors[0]?.Message);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task BitInfiniteScrollingShouldMakeUpForALoadDeclinedWhileDisabled(bool manual)
    {
        // The browser acknowledges a render later on a Blazor Server circuit, so the list is enabled again by the time
        // OnAfterRenderAsync runs for the render that disabled it.
        var requests = new List<string>();
        var filter = "old";
        using var renderer = new LateRenderer(Services);

        var page = await renderer.Dispatcher.InvokeAsync(() => renderer.AddPage(builder =>
        {
            builder.OpenComponent<BitInfiniteScrolling<int>>(0);
            builder.AddComponentParameter(1, "ItemsProvider", (BitInfiniteScrollingItemsProvider<int>)(_ =>
            {
                requests.Add(filter);
                return ValueTask.FromResult<IEnumerable<int>>([1, 2]);
            }));
            builder.AddComponentParameter(2, "Disabled", renderer.Disabled);
            builder.AddComponentParameter(3, "Manual", manual);
            builder.AddComponentParameter(4, "Preload", true);
            builder.AddComponentParameter(5, "ResetKey", filter);
            builder.CloseComponent();
        }));

        var observed = Context.JSInterop.Invocations[JS + "reobserve"].Count;

        await renderer.Dispatcher.InvokeAsync(() =>
        {
            renderer.Acknowledgement = new TaskCompletionSource();

            (renderer.Disabled, filter) = (true, "new");
            page.Render();

            renderer.Disabled = false;
            page.Render();

            renderer.Acknowledgement.SetResult();
        });

        // Goes behind what the acknowledgement has queued.
        for (var i = 0; i < 5; i++) await renderer.Dispatcher.InvokeAsync(async () => await Task.Delay(1));

        // The observer is what loads the page in the automatic mode, so it has to be watching for it.
        CollectionAssert.AreEqual(manual ? new[] { "old", "new" } : new[] { "old" }, requests);
        if (manual is false) Assert.AreEqual(observed + 1, Context.JSInterop.Invocations[JS + "reobserve"].Count);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task BitInfiniteScrollingShouldNotInsertThePageOfAPreviousListAfterItsScrollIsPrepared(bool prepends)
    {
        var room = 0;

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, request => ValueTask.FromResult<IEnumerable<int>>([room + request.Skip, room + request.Skip + 1]));
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.Reversed, true);
            parameters.Add(p => p.ResetKey, 0);
        });

        var prepare = Context.JSInterop.SetupVoid(JS + "prepareScroll", _ => true);

        var late = component.InvokeAsync(() => prepends ? component.Instance.PrependItemsAsync([777]) : component.Instance._LoadMoreItems());
        Assert.HasCount(1, prepare.Invocations);

        room = 1000;
        component.Render(parameters => parameters.Add(p => p.ResetKey, 1000));

        await component.InvokeAsync(() => prepare.SetVoidResult());
        await late;

        CollectionAssert.AreEqual(new[] { 1000, 1001 }, component.Instance.Items.ToArray());
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldWatchTheSentinelAfterAPageThatLandsDuringAnInteropCall()
    {
        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(100));
            parameters.Add(p => p.PageSize, 10);
        });

        var reobserve = Context.JSInterop.SetupVoid(JS + "reobserve", _ => true);

        await component.InvokeAsync(() => component.Instance._LoadMoreItems());
        Assert.HasCount(1, reobserve.Invocations);

        // Lands while the render of the page before it still waits for its own call.
        await component.InvokeAsync(() => component.Instance._LoadMoreItems());
        Assert.HasCount(2, reobserve.Invocations);

        await component.InvokeAsync(() => reobserve.SetVoidResult());
        Assert.AreEqual(20, component.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingReversedShouldNotLoadASecondPageBeforeItsScrollIsCorrected()
    {
        var requests = new List<int>();
        var page = new TaskCompletionSource<IEnumerable<int>>();
        var scroll = Context.JSInterop.SetupVoid(JS + "scrollTo", _ => true);

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, request =>
            {
                requests.Add(request.Skip);
                return new ValueTask<IEnumerable<int>>(page.Task);
            });
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.Reversed, true);
            parameters.Add(p => p.ResetKey, "a");
        });

        // Not watched while the first page is on its way.
        Assert.AreEqual(false, Context.JSInterop.Invocations[JS + "setup"].Single().Arguments[7]);

        await component.InvokeAsync(() => page.SetResult([1, 2]));
        component.WaitForAssertion(() => Assert.HasCount(1, scroll.Invocations));

        // The page was drawn with the sentinel in view, and the script reports it.
        await component.InvokeAsync(() => component.Instance._LoadMoreItems());
        Assert.HasCount(1, requests);
        Assert.HasCount(0, Context.JSInterop.Invocations[JS + "reobserve"]);

        await component.InvokeAsync(() => scroll.SetVoidResult());
        component.WaitForAssertion(() => Assert.HasCount(1, Context.JSInterop.Invocations[JS + "reobserve"]));

        // A refresh stops watching it ahead of its first page.
        component.Render(parameters => parameters.Add(p => p.ResetKey, "b"));
        Assert.HasCount(1, Context.JSInterop.Invocations[JS + "unobserve"]);
        component.WaitForAssertion(() => Assert.HasCount(2, Context.JSInterop.Invocations[JS + "reobserve"]));

        await component.InvokeAsync(() => component.Instance._LoadMoreItems());
        CollectionAssert.AreEqual(new[] { 0, 0, 2 }, requests);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldNotLoadOnceItsDisposalHasStarted()
    {
        var requests = 0;
        var setup = Context.JSInterop.SetupVoid(JS + "setup", _ => true);
        var dispose = Context.JSInterop.SetupVoid(JS + "dispose", _ => true);

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ =>
            {
                requests++;
                return ValueTask.FromResult<IEnumerable<int>>([1]);
            });
            parameters.Add(p => p.Manual, true);
        });

        var disposal = component.InvokeAsync(() => component.Instance.DisposeAsync().AsTask());

        // The first render goes on from its setup while the script is still being disposed.
        await component.InvokeAsync(() => setup.SetVoidResult());
        await component.InvokeAsync(() => dispose.SetVoidResult());
        await disposal;

        Assert.AreEqual(0, requests);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingManualShouldNotCallTheProviderInAPrerenderWithoutPreload()
    {
        var requests = 0;

        await using var renderer = new HtmlRenderer(Services, NullLoggerFactory.Instance);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<LateFilterPage>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(LateFilterPage.Provider)] = (BitInfiniteScrollingItemsProvider<int>)(_ =>
                {
                    requests++;
                    return ValueTask.FromResult<IEnumerable<int>>([1]);
                })
            }));

            Assert.Contains("bit-isc", output.ToHtmlString());
        });

        Assert.AreEqual(0, requests);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingCodeResumedByTheCancellationShouldFindTheNewList()
    {
        // The task of this provider ends inside the cancellation, and so does the wait of the page's own loop for it.
        var filter = "old";
        var requests = new List<string>();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, request =>
            {
                requests.Add($"{filter}@{request.Skip}");

                if (filter == "new" || request.Skip == 0) return ValueTask.FromResult<IEnumerable<int>>([request.Skip, request.Skip + 1]);

                var page = new TaskCompletionSource<IEnumerable<int>>();
                request.CancellationToken.Register(() => page.TrySetCanceled());
                return new ValueTask<IEnumerable<int>>(page.Task);
            });
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.ResetKey, "old");
        });

        var loop = component.InvokeAsync(async () =>
        {
            while (component.Instance.Items.Count < 6) await component.Instance.LoadMoreAsync();
        });

        filter = "new";
        component.Render(parameters => parameters.Add(p => p.ResetKey, "new"));

        await loop.WaitAsync(TimeSpan.FromSeconds(5));

        CollectionAssert.AreEqual(new[] { "old@0", "old@2", "new@0", "new@2", "new@4" }, requests);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, component.Instance.Items.ToArray());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task BitInfiniteScrollingShouldRaiseOnEndOnceWhenAPageLandsDuringOnItemsLoaded(bool refreshes)
    {
        var ends = 0;
        var handlers = 0;
        var release = new TaskCompletionSource();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(refreshes ? 3 : 7));
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.OnItemsLoaded, () => ++handlers == 1 ? release.Task : Task.CompletedTask);
            parameters.Add(p => p.OnEnd, () => ends++);
        });

        var first = component.InvokeAsync(() => component.Instance._LoadMoreItems());
        await component.InvokeAsync(() => refreshes ? component.Instance.RefreshDataAsync() : component.Instance._LoadMoreItems());

        await component.InvokeAsync(release.SetResult);
        await first;

        Assert.AreEqual(2, handlers);
        Assert.AreEqual(1, ends);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingShouldRaiseOnEndWhenOnItemsLoadedReplacesTheItems()
    {
        var ends = 0;
        IRenderedComponent<BitInfiniteScrolling<int>> component = default!;

        component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, PagedProvider(3));
            parameters.Add(p => p.PageSize, 5);
            parameters.Add(p => p.OnItemsLoaded, () => component.Instance.SetItemsAsync([0, 1]));
            parameters.Add(p => p.OnEnd, () => ends++);
        });

        await component.InvokeAsync(() => component.Instance._LoadMoreItems());

        Assert.AreEqual(1, ends);
    }

    [TestMethod]
    public async Task BitInfiniteScrollingRetryShouldLeaveTheFocusAndTheButtonToARefreshInTheMeantime()
    {
        var requests = 0;
        var retry = new TaskCompletionSource<IEnumerable<int>>();
        var refreshed = new TaskCompletionSource<IEnumerable<int>>();

        var component = RenderComponent<BitInfiniteScrolling<int>>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ => ++requests switch
            {
                1 => throw new InvalidOperationException("boom"),
                2 => new(retry.Task),
                _ => new(refreshed.Task)
            });
            parameters.Add(p => p.Feed, true);
            parameters.Add(p => p.ItemTemplate, ItemTemplate());
            parameters.Add(p => p.Preload, true);
            parameters.Add(p => p.ResetKey, "old");
        });

        var click = component.Find(".bit-isc-btn").ClickAsync(new());

        component.Render(parameters => parameters.Add(p => p.ResetKey, "new"));

        Assert.HasCount(0, component.FindAll(".bit-isc-btn"));

        await component.InvokeAsync(() => retry.SetResult([1, 2]));
        await component.InvokeAsync(() => refreshed.SetResult([7, 8]));
        await click;

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Items.Count));
        Assert.HasCount(0, Context.JSInterop.Invocations[JS + "focusItem"]);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitInfiniteScrollingShouldNotTakeTheKeyADerivedListSetsForAChange(bool preload)
    {
        var requests = 0;

        var component = RenderComponent<KeyedList>(parameters =>
        {
            parameters.Add(p => p.ItemsProvider, _ =>
            {
                requests++;
                return ValueTask.FromResult<IEnumerable<int>>([1]);
            });
            parameters.Add(p => p.AriaLabel, "a");
            parameters.Add(p => p.Manual, true);
            parameters.Add(p => p.Preload, preload);
        });

        Assert.AreEqual(1, requests);

        component.Render(parameters => parameters.Add(p => p.AriaLabel, "b"));

        Assert.AreEqual(2, requests);
    }

    public class KeyedList : BitInfiniteScrolling<int>
    {
        // Off a parameter of the library's own, since one declared here would be splatted as an attribute.
        protected override void OnParametersSet()
        {
            ResetKey = AriaLabel;
            base.OnParametersSet();
        }
    }

    // A page that knows its filter only after an await, so the list is given another key before anything is interactive.
    public class LateFilterPage : ComponentBase
    {
        private string? _filter;

        [Parameter] public BitInfiniteScrollingItemsProvider<int>? Provider { get; set; }

        protected override async Task OnInitializedAsync()
        {
            await Task.Yield();
            _filter = "saved";
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitInfiniteScrolling<int>>(0);
            builder.AddComponentParameter(1, nameof(BitInfiniteScrolling<int>.ItemsProvider), Provider);
            builder.AddComponentParameter(2, nameof(BitInfiniteScrolling<int>.Manual), true);
            builder.AddComponentParameter(3, nameof(BitInfiniteScrolling<int>.ResetKey), _filter);
            builder.CloseComponent();
        }
    }

    public class RenderedPage : ComponentBase
    {
        [Parameter] public RenderFragment? Body { get; set; }

        public void Render() => StateHasChanged();

        protected override void BuildRenderTree(RenderTreeBuilder builder) => Body?.Invoke(builder);
    }

    // A renderer whose renders are acknowledged when the test says so.
    private sealed class LateRenderer(IServiceProvider services) : Renderer(services, NullLoggerFactory.Instance)
    {
        public bool Disabled { get; set; }

        public TaskCompletionSource? Acknowledgement { get; set; }

        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public async Task<RenderedPage> AddPage(RenderFragment body, Action<RenderedPage>? created = null)
        {
            var page = (RenderedPage)InstantiateComponent(typeof(RenderedPage));
            created?.Invoke(page);

            await RenderRootComponentAsync(AssignRootComponentId(page), ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(RenderedPage.Body)] = body }));

            return page;
        }

        protected override void HandleException(Exception exception) => ExceptionDispatchInfo.Capture(exception).Throw();

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Acknowledgement?.Task ?? Task.CompletedTask;
    }
}
