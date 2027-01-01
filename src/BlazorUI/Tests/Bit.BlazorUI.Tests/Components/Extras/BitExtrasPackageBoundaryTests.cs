using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras;

/// <summary>
/// Pins what a package split out of Bit.BlazorUI.Extras (<c>Bit.BlazorUI.Extras.*</c>) may lean on, which is what lets a
/// WebAssembly app lazy-load it with the pages that use it: the core package alone - never Extras, whose assembly the app
/// would load at startup to reach it, nor another split - and nothing of its own registered in the app's services, since
/// a registration at startup would load the assembly there.
/// </summary>
/// <remarks>
/// Read off the compiled assemblies the test run loads: a new reference compiles in the package's own project and fails
/// here.
/// </remarks>
[TestClass]
public class BitExtrasPackageBoundaryTests : BunitTestContext
{
    public static IEnumerable<object[]> Splits => BitPackages.Rows(BitPackages.ExtrasSplits);

    [TestMethod]
    [DynamicData(nameof(Splits))]
    public void ASplitShouldReferenceTheCorePackageAlone(string package)
    {
        var references = Assembly.Load(package).GetReferencedAssemblies()
                                 .Select(r => r.Name!)
                                 .Where(r => r.StartsWith("Bit.", StringComparison.Ordinal))
                                 .Order(StringComparer.Ordinal)
                                 .ToArray();

        CollectionAssert.AreEqual(new[] { BitPackages.Core }, references, $"{package} references {string.Join(", ", references)}.");
    }

    [TestMethod]
    public void NoPackageShouldReferenceASplit()
    {
        var offenders = BitPackages.ComponentAssembliesAndLegacy
                                   .SelectMany(a => a.GetReferencedAssemblies().Select(r => (Assembly: a.GetName().Name, Reference: r.Name!)))
                                   .Where(x => BitPackages.ExtrasSplits.Contains(x.Reference, StringComparer.Ordinal))
                                   .Select(x => $"{x.Assembly} -> {x.Reference}")
                                   .ToArray();

        Assert.AreEqual(0, offenders.Length, $"A package referencing a split pins it at startup: {string.Join(", ", offenders)}.");
    }

    [TestMethod]
    [DynamicData(nameof(Splits))]
    public void NoComponentOfASplitShouldInjectAServiceOfItsOwn(string package)
    {
        var assembly = Assembly.Load(package);

        var offenders = LoadableTypes.Of(assembly)
                                     .Where(t => typeof(IComponent).IsAssignableFrom(t))
                                     .SelectMany(t => t.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                                                       .Where(p => p.IsDefined(typeof(InjectAttribute)) && p.PropertyType.Assembly == assembly)
                                                       .Select(p => $"{t.Name}.{p.Name} ({p.PropertyType.Name})"))
                                     .ToArray();

        Assert.AreEqual(0, offenders.Length, $"An app that lazy-loads {package} cannot register these: {string.Join(", ", offenders)}.");
    }

    [TestMethod]
    public void TheSchedulingComponentsShouldRenderWithTheCoreServicesAlone()
    {
        Context.Services.AddBitBlazorUIServices();

        var calendar = RenderComponent<BitFullCalendar>(p => p.Add(c => c.Events, [new BitFullCalendarEvent { Title = "Standup", StartDate = DateTime.Today.AddHours(9), EndDate = DateTime.Today.AddHours(10) }]));
        Assert.IsNotNull(calendar.Find(".bit-bfc"));

        var timeline = RenderComponent<BitResourceTimeline>();
        Assert.IsNotNull(timeline.Find(".bit-rtm"));
    }

    [TestMethod]
    public void ThePdfViewerShouldRenderWithTheCoreServicesAlone()
    {
        // Its HttpClient, for a source at an address, is optional: read off the services when there is one.
        Context.Services.AddBitBlazorUIServices();

        var viewer = RenderComponent<BitPdfViewer>();
        Assert.IsNotNull(viewer.Find(".bit-pdv"));
    }

    [TestMethod]
    public void TheChartShouldRenderWithTheCoreServicesAlone()
    {
        Context.Services.AddBitBlazorUIServices();

        Assert.IsNotNull(RenderComponent<BitChart>().Find(".bit-cht"));
    }

    [TestMethod]
    public void TheDataGridShouldRenderWithTheCoreServicesAlone()
    {
        Context.Services.AddBitBlazorUIServices();

        Assert.IsNotNull(RenderComponent<BitDataGrid<string>>(p => p.Add(c => c.Items, ["one"])).Find(".bit-dtg"));
        Assert.IsNotNull(RenderComponent<BitFilterBuilder>().Find(".bit-flb"));
    }

    [TestMethod]
    public void TheFileManagerShouldRenderWithTheCoreServicesAlone()
    {
        Context.Services.AddBitBlazorUIServices();

        Assert.IsNotNull(RenderComponent<BitFileManager>(p => p.Add(c => c.Provider, new BitFileManagerMemoryProvider())).Find(".bit-flm"));
    }

    [TestMethod]
    public void TheEditorsShouldRenderWithTheCoreServicesAlone()
    {
        Context.Services.AddBitBlazorUIServices();

        Assert.IsNotNull(RenderComponent<BitRichTextEditor>().Find(".bit-rte"));
        Assert.IsNotNull(RenderComponent<BitBlockEditor>().Find(".bit-bke"));
        Assert.IsNotNull(RenderComponent<BitMarkdownEditor>().Find(".bit-mde"));
        Assert.IsNotNull(RenderComponent<BitMarkdownViewer>(p => p.Add(c => c.Markdown, "# Title")).Find(".bit-mdv"));
    }
}
