using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Utilities.LazyLoad;

[TestClass]
public class BitLazyLoadTests : BunitTestContext
{
    private const string Chart = "Bit.BlazorUI.Extras.Chart";

    [TestMethod]
    [DataRow(Chart)]
    [DataRow(Chart + ".wasm")]
    [DataRow(Chart + ".dll")]
    [DataRow(" bit.blazorui.extras.chart ")]
    [DataRow(null)]
    public void ItRendersItsContentRightAwayWhereThereIsNothingToDownload(string? assembly)
    {
        var loaded = 0;

        var component = RenderComponent<BitLazyLoad>(p => p.Add(c => c.Assembly, assembly)
                                                           .Add(c => c.OnLoaded, () => loaded++)
                                                           .Add(c => c.LoadingTemplate, "<i>loading</i>")
                                                           .AddChildContent("<b>content</b>"));

        // In the first render, so a prerender writes it out, and with no element around it.
        Assert.AreEqual(1, component.RenderCount);
        component.MarkupMatches("<b>content</b>");
        Assert.AreEqual(1, loaded);
    }

    [TestMethod]
    public void TheSameNamesHandedOverAgainLoadNothingAgain()
    {
        var loaded = 0;

        var component = RenderComponent<BitLazyLoad>(p => p.Add(c => c.Assemblies, [Chart]).Add(c => c.OnLoaded, () => loaded++).AddChildContent("one"));
        component.Render(p => p.Add(c => c.Assemblies, new List<string> { Chart }).AddChildContent("two"));

        component.MarkupMatches("two");
        Assert.AreEqual(1, loaded);
    }

    [TestMethod]
    public async Task AFailedLoadIsReportedAndCanBeRetried()
    {
        var errors = new List<Exception>();
        BitLazyLoadError? error = null;

        var component = RenderComponent<BitLazyLoad>(p => p.Add(c => c.Assembly, "Bit.BlazorUI.Tests.Missing")
                                                           .Add(c => c.OnError, (Exception e) => errors.Add(e))
                                                           .Add(c => c.ErrorTemplate, e => builder => { error = e; builder.AddContent(0, "failed"); })
                                                           .AddChildContent("content"));

        component.MarkupMatches("failed");
        Assert.HasCount(1, errors);
        Assert.AreSame(errors[0], error!.Exception);

        await component.InvokeAsync(error.RetryAsync);

        component.MarkupMatches("failed");
        Assert.HasCount(2, errors);
    }

    [TestMethod]
    public void AFailedLoadWithoutATemplateShowsNothing()
    {
        var component = RenderComponent<BitLazyLoad>(p => p.Add(c => c.Assembly, "Bit.BlazorUI.Tests.Missing").AddChildContent("content"));

        component.MarkupMatches("");
    }

    [TestMethod]
    public void AnotherAssemblyAfterAFailedOneRendersTheContent()
    {
        var component = RenderComponent<BitLazyLoad>(p => p.Add(c => c.Assembly, "Bit.BlazorUI.Tests.Missing").AddChildContent("content"));

        component.Render(p => p.Add(c => c.Assembly, Chart));

        component.MarkupMatches("content");
    }

    [TestMethod]
    public void TheNamesAreReadWithoutTheirExtensionsAndOnce()
        => CollectionAssert.AreEqual(new[] { "A", "B.C" }, BitLazyAssemblies.GetNames("A.wasm", ["a.dll", "", " B.C ", null!, "B.C"]));

    [TestMethod]
    public async Task ADownloadIsSharedByWhoeverAsksForItMeanwhile()
    {
        var name = $"Tests.{Guid.NewGuid():N}";
        var requested = new List<string>();
        var download = new TaskCompletionSource();
        Task Download(string n) { requested.Add(n); return download.Task; }

        var first = BitLazyAssemblies.LoadAsync([name], Download);
        var second = BitLazyAssemblies.LoadAsync([name], Download);
        Assert.IsFalse(first.IsCompleted);

        download.SetResult();
        await Task.WhenAll(first, second);

        // And whoever asks once it is there has nothing to wait for.
        Assert.IsTrue(BitLazyAssemblies.LoadAsync([name], Download).IsCompletedSuccessfully);
        CollectionAssert.AreEqual(new[] { name }, requested);
    }

    [TestMethod]
    public void AnAssemblyThatCameWithTheAppIsLoadedRightAwayWithoutADownload()
    {
        // One that is not marked as a lazy one, as none is in an AOT build, though nothing has used it yet: any assembly of
        // the shared framework this process has not loaded stands in for it.
        var loaded = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).ToHashSet();
        var name = new[] { "System.IO.Pipes.AccessControl", "System.Net.Ping", "System.Web.HttpUtility", "Microsoft.VisualBasic" }.First(n => loaded.Contains(n) is false);

        var requested = 0;

        // Completed as it returns, so a BitLazyLoad renders its content in its first pass rather than its LoadingTemplate.
        Assert.IsTrue(BitLazyAssemblies.LoadAsync([name], _ => { requested++; return Task.CompletedTask; }).IsCompletedSuccessfully);

        Assert.AreEqual(0, requested);
        Assert.IsTrue(AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == name));
    }

    [TestMethod]
    public async Task AFailedDownloadTellsItsOwnErrorAndIsTriedAgain()
    {
        var name = $"Tests.{Guid.NewGuid():N}";
        var failure = new InvalidOperationException("offline");

        var thrown = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => BitLazyAssemblies.LoadAsync([name], _ => Task.FromException(failure)));
        Assert.AreSame(failure, thrown);

        await BitLazyAssemblies.LoadAsync([name], _ => Task.CompletedTask);
    }
}
