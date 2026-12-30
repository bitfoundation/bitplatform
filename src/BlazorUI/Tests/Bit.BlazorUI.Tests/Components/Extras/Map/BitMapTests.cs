using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Bit.BlazorUI;
using Bunit;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.Map;

[TestClass]
public class BitMapTests : BunitTestContext
{
    private const string INIT = "BitBlazorUI.BitMapLeaflet.init";
    private const string SYNC = "BitBlazorUI.BitMapLeaflet.sync";
    private const string DISPOSE = "BitBlazorUI.BitMapLeaflet.dispose";
    private const string INIT_SCRIPTS = "BitBlazorUI.Extras.initScripts";
    private const string INIT_STYLESHEETS = "BitBlazorUI.Extras.initStylesheets";
    private const string ZOOM_BY = "BitBlazorUI.BitMapLeaflet.zoomBy";
    private const string PAN_BY = "BitBlazorUI.BitMapLeaflet.panBy";
    private const string SET_VIEW = "BitBlazorUI.BitMapLeaflet.setView";
    private const string FLY_TO = "BitBlazorUI.BitMapLeaflet.flyTo";
    private const string ADD_MARKER = "BitBlazorUI.BitMapLeaflet.addMarker";
    private const string ADD_POLYLINE = "BitBlazorUI.BitMapLeaflet.addPolyline";
    private const string REMOVE_MARKER = "BitBlazorUI.BitMapLeaflet.removeMarker";
    private const string SYNC_MARKERS = "BitBlazorUI.BitMapLeaflet.syncMarkers";
    private const string APPLY_MARKERS = "BitBlazorUI.BitMapChrome.applyMarkers";
    private const string CLUSTER_CONFIGURE = "BitBlazorUI.BitMapCluster.configure";
    private const string CLUSTER_DISABLE = "BitBlazorUI.BitMapCluster.disable";
    private const string CLUSTER_DISCARD = "BitBlazorUI.BitMapCluster.discard";
    private const string CLUSTER_SET_MARKERS = "BitBlazorUI.BitMapCluster.setMarkers";
    private const string CLUSTER_RENDER = "BitBlazorUI.BitMapCluster.render";
    private const string CLUSTER_EXPAND = "BitBlazorUI.BitMapCluster.expand";
    private const string CLUSTER_ID = "__bitmap_cluster_4:7";
    private const string REMOVE_LAYER = "BitBlazorUI.BitMapLeaflet.removeLayer";
    private const string ADD_TILE_OVERLAY = "BitBlazorUI.BitMapLeaflet.addTileOverlay";
    private const string REMOVE_TILE_OVERLAY = "BitBlazorUI.BitMapLeaflet.removeTileOverlay";
    private const string REQUEST_FULLSCREEN = "BitBlazorUI.BitMapChrome.requestFullscreen";
    private const string TRACK_ANCHOR = "BitBlazorUI.BitMapChrome.trackAnchor";
    private const string UNTRACK_ANCHOR = "BitBlazorUI.BitMapChrome.untrackAnchor";
    private const string CHROME_ATTACH = "BitBlazorUI.BitMapChrome.attach";
    private const string CHROME_DETACH = "BitBlazorUI.BitMapChrome.detach";
    private const string CHROME_WAIT_VISIBLE = "BitBlazorUI.BitMapChrome.waitForVisible";
    private const string CHROME_HAS_WEBGL = "BitBlazorUI.BitMapChrome.hasWebGl";
    private const string CHROME_REDUCED_MOTION = "BitBlazorUI.BitMapChrome.prefersReducedMotion";
    private const string CHROME_LOCATE = "BitBlazorUI.BitMapChrome.locate";
    private const string CHROME_CANCEL_WAIT_VISIBLE = "BitBlazorUI.BitMapChrome.cancelWaitForVisible";
    private const string FIT_BOUNDS = "BitBlazorUI.BitMapLeaflet.fitBounds";
    private const string FIT_BOUNDS_TO_MARKERS = "BitBlazorUI.BitMapLeaflet.fitBoundsToMarkers";
    private const string GET_VIEW = "BitBlazorUI.BitMapLeaflet.getView";
    private const string PROJECT = "BitBlazorUI.BitMapLeaflet.project";

    /// <summary>
    /// Sets up the two capability probes a mount makes, so the map reaches its Ready state.
    /// <para>
    /// Nothing else needs declaring: the context runs in Loose mode, so every other call resolves
    /// to a default immediately. Only these two need real answers, and both are invoked without
    /// arguments - which is what lets a bare identifier setup match them. Any setup for a call
    /// that <em>does</em> carry arguments needs an invocation matcher (<c>_ =&gt; true</c>), and a
    /// void handler registered that way stays pending until it is completed, so declare one only
    /// when the test needs it to fail.
    /// </para>
    /// </summary>
    private void SetupSuccessfulMount()
    {
        Context.JSInterop.Setup<bool>(CHROME_HAS_WEBGL, _ => true).SetResult(true);
        Context.JSInterop.Setup<bool>(CHROME_REDUCED_MOTION).SetResult(false);
    }

    [TestMethod]
    public void BitMapShouldCallJsInitOnFirstRender()
    {
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(INIT);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        var initCalls = Context.JSInterop.Invocations
            .Where(i => i.Identifier == INIT)
            .ToList();

        Assert.AreEqual(1, initCalls.Count);
    }

    [TestMethod]
    public void BitMapShouldLoadStylesheetsAndScriptsBeforeInit()
    {
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(INIT);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        var allCalls = Context.JSInterop.Invocations.Select(i => i.Identifier).ToList();

        var stylesheetIndex = allCalls.IndexOf(INIT_STYLESHEETS);
        var scriptIndex = allCalls.IndexOf(INIT_SCRIPTS);
        var initIndex = allCalls.IndexOf(INIT);

        Assert.IsTrue(stylesheetIndex >= 0, "Stylesheets should be loaded");
        Assert.IsTrue(scriptIndex >= 0, "Scripts should be loaded");
        Assert.IsTrue(initIndex > stylesheetIndex, "Init should come after stylesheets");
        Assert.IsTrue(initIndex > scriptIndex, "Init should come after scripts");
    }

    [TestMethod]
    public void BitMapShouldRequestAssetsOnEveryMount()
    {
        // Dedup belongs to the JS side, which caches per document. A .NET-side cache would
        // be process-wide, and on Blazor Server one process serves many documents: the
        // second document would be told its provider scripts were already injected and fail
        // on a global that was never defined there. So every mount asks.
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(INIT);

        RenderComponent<BitMap<BitLeafletMapProvider>>();
        var firstStylesheetCalls = Context.JSInterop.Invocations.Count(i => i.Identifier == INIT_STYLESHEETS);
        var firstScriptCalls = Context.JSInterop.Invocations.Count(i => i.Identifier == INIT_SCRIPTS);

        Assert.IsTrue(firstStylesheetCalls >= 1, "First mount should request stylesheets");
        Assert.IsTrue(firstScriptCalls >= 1, "First mount should request scripts");

        RenderComponent<BitMap<BitLeafletMapProvider>>();

        Assert.AreEqual(firstStylesheetCalls * 2,
            Context.JSInterop.Invocations.Count(i => i.Identifier == INIT_STYLESHEETS),
            "Second mount must request stylesheets again");
        Assert.AreEqual(firstScriptCalls * 2,
            Context.JSInterop.Invocations.Count(i => i.Identifier == INIT_SCRIPTS),
            "Second mount must request scripts again");
    }

    [TestMethod]
    public void BitMapShouldFireOnReadyAfterInit()
    {
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(INIT);

        var readyFired = false;

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.OnReady, Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, () => readyFired = true));
        });

        Assert.IsTrue(readyFired, "OnReady should fire after JS init completes");
    }

    [TestMethod]
    public void BitMapShouldSetIsReadyAfterInit()
    {
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(INIT);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        Assert.IsTrue(component.Instance.IsReady);
    }

    [TestMethod]
    public void BitMapShouldCallSyncWhenProviderOptionsChange()
    {
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(INIT);
        Context.JSInterop.SetupVoid(SYNC);

        var provider = new BitLeafletMapProvider { Zoom = 10 };

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Provider, provider);
        });

        // Update provider with new options (same JsObjectName)
        var updatedProvider = new BitLeafletMapProvider { Zoom = 15 };
        component.Render(parameters =>
        {
            parameters.Add(p => p.Provider, updatedProvider);
        });

        var syncCalls = Context.JSInterop.Invocations
            .Where(i => i.Identifier == SYNC)
            .ToList();

        Assert.AreEqual(1, syncCalls.Count, "Sync should be called once when provider options change");
    }

    [TestMethod]
    public void BitMapShouldNotSyncWhenProviderResetToNull()
    {
        // Setting Provider back to null on a live component should be a no-op (the alternative
        // - silently swapping to a default-constructed provider - would surprise consumers).
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(INIT);
        Context.JSInterop.SetupVoid(SYNC);
        Context.JSInterop.SetupVoid(DISPOSE);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Provider, new BitLeafletMapProvider { Zoom = 10 });
        });

        component.Render(parameters =>
        {
            parameters.Add<BitLeafletMapProvider?>(p => p.Provider, null);
        });

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == SYNC),
            "Resetting Provider to null on a live component must not trigger sync");
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == DISPOSE),
            "Resetting Provider to null on a live component must not dispose the active map");
    }

    [TestMethod]
    public async Task BitMapShouldCallJsDisposeOnComponentDisposal()
    {
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(INIT);
        Context.JSInterop.SetupVoid(DISPOSE);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.DisposeAsync();

        var disposeCalls = Context.JSInterop.Invocations
            .Where(i => i.Identifier == DISPOSE)
            .ToList();

        Assert.AreEqual(1, disposeCalls.Count, "JS dispose should be called during component disposal");
    }

    [TestMethod]
    public void BitMapShouldRenderRootElementWithCorrectClass()
    {
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(INIT);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        var root = component.Find(".bit-map");
        Assert.IsNotNull(root);

        var canvas = component.Find(".bit-map-canvas");
        Assert.IsNotNull(canvas);
    }

    [TestMethod]
    public void BitMapShouldUseDefaultProviderWhenNoneSupplied()
    {
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(INIT);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        // Init should still be called with the default provider's JsObjectName
        var initCalls = Context.JSInterop.Invocations
            .Where(i => i.Identifier == INIT)
            .ToList();

        Assert.AreEqual(1, initCalls.Count);
    }

    [TestMethod]
    public void BitMapShouldReInitializeWhenJsObjectNameChanges()
    {
        // Two test providers that share TMapProvider but expose different JsObjectName
        // values so swapping Provider drives the re-init branch in OnProviderSet
        // (dispose old + init new) instead of the sync branch.
        const string A_INIT = "BitBlazorUI.TestProviderA.init";
        const string A_DISPOSE = "BitBlazorUI.TestProviderA.dispose";
        const string B_INIT = "BitBlazorUI.TestProviderB.init";

        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(A_INIT);
        Context.JSInterop.SetupVoid(A_DISPOSE);
        Context.JSInterop.SetupVoid(B_INIT);

        // Start with provider A
        var component = RenderComponent<BitMap<TestMapProviderA>>(parameters =>
        {
            parameters.Add(p => p.Provider, new TestMapProviderA());
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == A_INIT),
            "Provider A should be initialized on first render");

        // Swap to a derived provider with a different JsObjectName
        component.Render(parameters =>
        {
            parameters.Add(p => p.Provider, new TestMapProviderB());
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == A_DISPOSE),
            "Provider A should be disposed when JsObjectName changes");
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == B_INIT),
            "Provider B should be initialized when JsObjectName changes");
    }

    [TestMethod]
    public void BitMapShouldReplayImperativeStateOnProviderSwap()
    {
        // When ReplayStateOnProviderSwap is true, markers/vector layers/tile overlays added
        // imperatively before the swap must be re-applied to the new provider's JS instance.
        const string A_INIT = "BitBlazorUI.TestProviderA.init";
        const string A_DISPOSE = "BitBlazorUI.TestProviderA.dispose";
        const string B_INIT = "BitBlazorUI.TestProviderB.init";
        const string A_ADD_MARKER = "BitBlazorUI.TestProviderA.addMarker";
        const string B_ADD_MARKER = "BitBlazorUI.TestProviderB.addMarker";

        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(A_INIT);
        Context.JSInterop.SetupVoid(A_DISPOSE);
        Context.JSInterop.SetupVoid(B_INIT);
        Context.JSInterop.SetupVoid(A_ADD_MARKER);
        Context.JSInterop.SetupVoid(B_ADD_MARKER);

        var component = RenderComponent<BitMap<TestMapProviderA>>(parameters =>
        {
            parameters.Add(p => p.Provider, new TestMapProviderA());
            parameters.Add(p => p.ReplayStateOnProviderSwap, true);
        });

        // Add a marker against provider A.
        var addMarkerTask = component.Instance.AddMarker(new BitMapMarker { Id = "x", Position = new(0, 0) });
        Assert.IsTrue(addMarkerTask.IsCompleted);

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == A_ADD_MARKER));

        // Swap to provider B - the marker should be re-applied via B's JS object.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Provider, new TestMapProviderB());
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == B_ADD_MARKER),
            "Imperatively-added marker must be replayed on the new provider");
    }

    [TestMethod]
    public async Task BitMapShouldReplayItsMarkersOnAnotherProviderInOneCall()
    {
        SetupSuccessfulMount();
        var component = RenderComponent<BitMap<TestMapProviderA>>(p =>
        {
            p.Add(c => c.Provider, new TestMapProviderA());
            p.Add(c => c.ReplayStateOnProviderSwap, true);
        });
        foreach (var pin in Pins(20)) await component.Instance.AddMarker(pin);

        component.Render(p => p.Add(c => c.Provider, new TestMapProviderB()));

        var replay = Context.JSInterop.Invocations.Single(i => i.Identifier == APPLY_MARKERS);
        Assert.AreEqual("TestProviderB", replay.Arguments[0]);
        CollectionAssert.AreEqual(Pins(20).Select(m => m.Id).ToArray(), (string[])replay.Arguments[3]!);
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.TestProviderB.addMarker"));
    }

    [TestMethod]
    public void BitMapShouldRejectInvalidJsObjectName()
    {
        // A provider whose JsObjectName breaks out of the JS identifier shape would be a
        // potential injection vector. The map is never built from it - it shows its error state
        // before any interop call, rather than throwing.
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);

        var component = RenderComponent<BitMap<MaliciousJsObjectNameProvider>>();

        Assert.AreEqual(BitMapLoadState.Failed, component.Instance.LoadState);
        Assert.IsInstanceOfType<InvalidOperationException>(component.Instance.LoadError);
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier.EndsWith(".init", StringComparison.Ordinal)
                                                              && i.Identifier.Contains("malicious", StringComparison.Ordinal)));
        Assert.IsFalse(component.Instance.IsReady);
    }

    [TestMethod]
    public void BitMapShouldShowItsErrorStateForAProviderWhoseOptionsDoNotValidate()
    {
        // A provider is a plain C# type and rejects a bad option the .NET way; the map that builds
        // from it catches that and fails to load, rather than letting it escape its first render.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Provider, new BitLeafletMapProvider { TileUrl = "https://example.com/no-placeholders.png" });
        });

        Assert.AreEqual(BitMapLoadState.Failed, component.Instance.LoadState);
        Assert.IsInstanceOfType<ArgumentException>(component.Instance.LoadError);
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == INIT));
    }

    [TestMethod]
    public void BitMapShouldReportTheSameRejectedProviderOptionsOnce()
    {
        // A parent that builds its provider inline hands over a new instance on every render, and one that handles
        // OnInteropError is re-rendered by it: reporting the same bad options again each time would never end. The same
        // failure is reported once, until a provider is applied again.
        SetupSuccessfulMount();
        var log = TestMisuseLog.AddTo(Services);
        var errors = new List<BitMapInteropErrorArgs>();
        var onError = Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapInteropErrorArgs>(this, e => errors.Add(e));

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Provider, new BitLeafletMapProvider { Zoom = 10 });
            parameters.Add(p => p.OnInteropError, onError);
        });

        Assert.IsTrue(component.Instance.IsReady);

        for (var i = 0; i < 3; i++)
        {
            component.Render(parameters =>
            {
                parameters.Add(p => p.Provider, new BitLeafletMapProvider { TileUrl = "https://example.com/no-placeholders.png" });
                parameters.Add(p => p.OnInteropError, onError);
            });
        }

        Assert.HasCount(1, errors);
        Assert.HasCount(1, log.Warnings.Where(w => w.Contains("Provider:")));

        // A valid provider applied clears it, so the same bad options handed over again are news again.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Provider, new BitLeafletMapProvider { Zoom = 12 });
            parameters.Add(p => p.OnInteropError, onError);
        });
        component.Render(parameters =>
        {
            parameters.Add(p => p.Provider, new BitLeafletMapProvider { TileUrl = "https://example.com/no-placeholders.png" });
            parameters.Add(p => p.OnInteropError, onError);
        });

        Assert.HasCount(2, errors);
        Assert.HasCount(2, log.Warnings.Where(w => w.Contains("Provider:")));
    }

    [TestMethod]
    public void BitMapShouldLeaveOutADeclarativeMarkerItCannotDraw()
    {
        // A null marker, or one with a blank id, is skipped; the rest of the set still lands.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "a", Position = new(0, 0) },
                null!,
                new BitMapMarker { Id = "  ", Position = new(2, 2) },
                new BitMapMarker { Id = "b", Position = new(1, 1) },
            ]);
        });

        CollectionAssert.AreEquivalent(new[] { "a", "b" }, component.Instance.MarkerIds.ToArray());
    }

    [TestMethod]
    public void BitMapLatLngBoundsShouldRejectInvertedLatitudes()
    {
        Assert.Throws<ArgumentException>(() =>
        {
            _ = new BitMapLatLngBounds(new BitMapLatLng(50, 0), new BitMapLatLng(40, 1));
        });
    }

    [TestMethod]
    public void BitMapLatLngBoundsShouldAllowAntimeridianLongitudes()
    {
        // SouthWest.Longitude > NorthEast.Longitude is intentionally allowed: it expresses
        // a bounding box that crosses the antimeridian (e.g. 170°W → 170°E).
        var b = new BitMapLatLngBounds(new BitMapLatLng(0, 170), new BitMapLatLng(10, -170));
        Assert.AreEqual(170, b.SouthWest.Longitude);
        Assert.AreEqual(-170, b.NorthEast.Longitude);
    }

    [TestMethod]
    public void BitMapVectorPathStyleShouldClampNonFiniteOpacityToZero()
    {
        var s = new BitMapVectorPathStyle { Opacity = double.NaN };
        Assert.AreEqual(0d, s.Opacity);

        s.FillOpacity = double.PositiveInfinity;
        Assert.AreEqual(0d, s.FillOpacity);

        s.Weight = double.NaN;
        Assert.AreEqual(0d, s.Weight);
    }

    [TestMethod]
    public void BitMapMarkerShouldClampIconSizeToOne()
    {
        var m = new BitMapMarker { Id = "i", Position = new(0, 0), IconWidth = -5, IconHeight = 0 };
        Assert.AreEqual(1, m.IconWidth);
        Assert.AreEqual(1, m.IconHeight);
    }

    [TestMethod]
    public async Task BitMapShouldNotPropagateJsExceptionFromImperativeCalls()
    {
        // The component must never propagate JSException out of an imperative call (which
        // would tear down the page in Blazor Server). Instead the failure must be swallowed
        // and surfaced through OnInteropError. This test verifies the swallow-and-continue
        // contract; the OnInteropError plumbing is exercised by integration tests rather
        // than unit tests because bUnit's renderer dispatches event callbacks asynchronously.
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(INIT);
        Context.JSInterop.SetupVoid("BitBlazorUI.BitMapLeaflet.invalidateSize", _ => true)
            .SetException(new Microsoft.JSInterop.JSException("boom"));

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        // Must not throw - the JSException is caught inside SafeInvokeAsync.
        await component.Instance.InvalidateSize();
    }

    [TestMethod]
    public async Task BitMapDisposeShouldBeIdempotent()
    {
        // bUnit always triggers OnAfterRender, so the component is always initialized
        // by the time we get here. Verify that disposing twice is safe and that the
        // underlying JS dispose is invoked exactly once.
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(INIT);
        Context.JSInterop.SetupVoid(DISPOSE);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        // First dispose
        await component.Instance.DisposeAsync();

        // Second dispose should not throw
        await component.Instance.DisposeAsync();

        // Only one dispose call should have been made
        var disposeCalls = Context.JSInterop.Invocations
            .Where(i => i.Identifier == DISPOSE)
            .ToList();

        Assert.AreEqual(1, disposeCalls.Count);
    }


    [TestMethod]
    public void BitMapShouldReportLoadStateTransitions()
    {
        // The consumer needs to tell "still downloading the library" apart from "the library
        // failed" and from "this browser cannot render it at all", so every transition is
        // reported rather than a single boolean flipping at the end.
        SetupSuccessfulMount();

        var states = new List<BitMapLoadState>();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.OnLoadStateChanged,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapLoadState>(this, s => states.Add(s)));
        });

        CollectionAssert.Contains(states, BitMapLoadState.Loading);
        CollectionAssert.Contains(states, BitMapLoadState.Ready);
        Assert.AreEqual(BitMapLoadState.Ready, component.Instance.LoadState);
        Assert.IsNull(component.Instance.LoadError);
    }

    [TestMethod]
    public void BitMapShouldReportUnsupportedWhenWebGlIsUnavailableForAGlProvider()
    {
        // A WebGL-backed provider on a browser without WebGL paints a permanently blank canvas.
        // The component has to check up front, or the user just sees an empty box.
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.Setup<bool>(CHROME_HAS_WEBGL, _ => true).SetResult(false);

        var component = RenderComponent<BitMap<WebGlTestProvider>>();

        Assert.AreEqual(BitMapLoadState.Unsupported, component.Instance.LoadState);
        Assert.IsFalse(component.Instance.IsReady);
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.WebGlTestProvider.init"),
            "A provider that needs WebGL must not be initialized when the browser has none");
        Assert.IsNotNull(component.Find(".bit-map-status"), "The unsupported state must be visible, not a blank canvas");
    }

    [TestMethod]
    public void BitMapShouldInitializeGlProviderWhenWebGlIsAvailable()
    {
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid("BitBlazorUI.WebGlTestProvider.init");
        Context.JSInterop.SetupVoid(CHROME_ATTACH);
        Context.JSInterop.Setup<bool>(CHROME_HAS_WEBGL, _ => true).SetResult(true);
        Context.JSInterop.Setup<bool>(CHROME_REDUCED_MOTION).SetResult(false);

        var component = RenderComponent<BitMap<WebGlTestProvider>>();

        Assert.AreEqual(BitMapLoadState.Ready, component.Instance.LoadState);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.WebGlTestProvider.init"));
    }

    [TestMethod]
    public void BitMapShouldReportFailedStateWhenInitThrows()
    {
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        // The matcher is required: bUnit routes an invocation that carries arguments only to a
        // handler registered with one, so a bare SetupVoid(INIT) would never fire this exception.
        Context.JSInterop.SetupVoid(INIT, _ => true).SetException(new Microsoft.JSInterop.JSException("boom"));

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        Assert.AreEqual(BitMapLoadState.Failed, component.Instance.LoadState);
        Assert.IsFalse(component.Instance.IsReady);
        Assert.IsNotNull(component.Instance.LoadError);
        Assert.IsNotNull(component.Find(".bit-map-status"), "A failed init must render the error state");
    }

    [TestMethod]
    public async Task BitMapShouldDoNothingWhenAMethodIsCalledBeforeItIsReady()
    {
        // The map loads on its own schedule, and a page's click or lifecycle method can always run ahead of it - or, as
        // here, the map never gets there at all. A call made then must not throw: from an event handler of a Blazor
        // Server page an exception tears the whole circuit down.
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(INIT, _ => true).SetException(new Microsoft.JSInterop.JSException("boom"));

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        var map = component.Instance;
        Assert.IsFalse(map.IsReady);
        var invocations = Context.JSInterop.Invocations.Count;

        await map.SetView(new BitMapLatLng(1, 2), 5);
        await map.FlyTo(new BitMapLatLng(1, 2));
        await map.SetZoom(4);
        await map.ZoomIn();
        await map.PanBy(10, 10);
        await map.FitBounds(new BitMapLatLngBounds(new BitMapLatLng(0, 0), new BitMapLatLng(1, 1)));
        await map.FitBoundsToMarkers();
        await map.AddMarker(new BitMapMarker { Id = "m", Position = new BitMapLatLng(1, 2) });
        await map.SetMarkerPosition("m", new BitMapLatLng(3, 4));
        await map.OpenPopup("m");
        await map.OpenMarkerPopup("m");
        await map.RemoveMarker("m");
        await map.ClearMarkers();
        await map.SyncMarkers([]);
        await map.AddPolyline("l", [new BitMapLatLng(0, 0), new BitMapLatLng(1, 1)]);
        await map.SetLayerVisible("l", false);
        await map.SetLayerStyle("l", null);
        await map.RemoveLayer("l");
        await map.ClearVectorLayers();
        await map.SetTileOverlayVisible("o", false);
        await map.SetTileOverlayOpacity("o", 0.5);
        await map.RemoveTileOverlay("o");
        await map.ClearTileOverlays();
        Assert.IsNull(await map.Locate());
        Assert.IsFalse(await map.CloseMarkerPopup());
        Assert.IsFalse(await map.RequestFullscreen());

        Assert.AreEqual(invocations, Context.JSInterop.Invocations.Count, "Nothing reaches the browser before the map is ready");
        Assert.IsEmpty(map.MarkerIds);

        // The read with no answer returns none.
        Assert.IsNull(await map.GetView());
        Assert.AreEqual(invocations, Context.JSInterop.Invocations.Count);
    }

    [TestMethod]
    public async Task BitMapShouldReportAMisusedCallOnAReadyMapAndChangeNothing()
    {
        // A call that is wrong whenever it is made is not held back by a map that is not ready yet: on a ready one it
        // still reaches nothing, and the developer is told what was wrong with it.
        SetupSuccessfulMount();
        var log = TestMisuseLog.AddTo(Services);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        var map = component.Instance;
        Assert.IsTrue(map.IsReady);
        var invocations = Context.JSInterop.Invocations.Count;

        await map.AddMarker(null!);
        await map.SetZoom(double.NaN);

        Assert.AreEqual(invocations, Context.JSInterop.Invocations.Count, "A rejected call reaches nothing");
        Assert.IsEmpty(map.MarkerIds);
        Assert.HasCount(1, log.Warnings.Where(w => w.Contains("AddMarker:")));
        Assert.HasCount(1, log.Warnings.Where(w => w.Contains("SetZoom:")));
    }

    [TestMethod]
    public void BitMapShouldAnswerFalseForTheVisibilityOfANullLayerOrOverlayId()
    {
        // Unknown ids report false, and a null one is as unknown as any.
        SetupSuccessfulMount();

        var map = RenderComponent<BitMap<BitLeafletMapProvider>>().Instance;

        Assert.IsFalse(map.IsLayerVisible(null!));
        Assert.IsFalse(map.IsTileOverlayVisible(null!));
    }

    [TestMethod]
    public void BitMapShouldReportFailedStateWhenTheProviderScriptCannotBeLoaded()
    {
        // A CDN outage must surface as the component's error state. Letting it propagate out of
        // OnAfterRenderAsync would tear down the Blazor Server circuit - the whole page - over a
        // single failed script tag.
        // Only the failing call is set up explicitly. A void handler registered with a matcher
        // stays pending until it is completed, so setting up the calls that are meant to succeed
        // would stall the mount instead of letting Loose mode resolve them immediately.
        Context.JSInterop.SetupVoid(INIT_SCRIPTS, _ => true)
            .SetException(new Microsoft.JSInterop.JSException("Failed to fetch"));

        var errors = new List<BitMapInteropErrorArgs>();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.OnInteropError,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapInteropErrorArgs>(this, e => errors.Add(e)));
        });

        Assert.AreEqual(BitMapLoadState.Failed, component.Instance.LoadState);
        Assert.IsFalse(component.Instance.IsReady);
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == INIT),
            "The map must not be initialized when its library failed to load");
        Assert.IsTrue(errors.Any(e => e.Source == BitMapInteropErrorSource.ScriptLoad));
    }

    [TestMethod]
    public void BitMapShouldKeepAWorkingMapShownWhenANewProviderScriptCannotBeLoaded()
    {
        // The old map is left running when the new provider's library fails to load, so covering it with the error
        // state would hide a map that still works. The failure is reported, and the map stays as it is.
        SetupSuccessfulMount();
        var errors = new List<BitMapInteropErrorArgs>();
        var onError = Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapInteropErrorArgs>(this, e => errors.Add(e));

        var component = RenderComponent<BitMap<SharedAssetProviderA>>(parameters =>
        {
            parameters.Add(p => p.Provider, new SharedAssetProviderA());
            parameters.Add(p => p.OnInteropError, onError);
        });
        Assert.AreEqual(BitMapLoadState.Ready, component.Instance.LoadState);

        // Registered later, so it wins over Loose mode's default for the swap's load.
        Context.JSInterop.SetupVoid(INIT_SCRIPTS, _ => true).SetException(new Microsoft.JSInterop.JSException("Failed to fetch"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Provider, new SharedAssetProviderB());
            parameters.Add(p => p.OnInteropError, onError);
        });

        Assert.AreEqual(BitMapLoadState.Ready, component.Instance.LoadState);
        Assert.IsTrue(component.Instance.IsReady);
        Assert.IsEmpty(component.FindAll(".bit-map-status"), "The working map is not covered by the error state");
        Assert.IsTrue(errors.Any(e => e.Source == BitMapInteropErrorSource.ScriptLoad));
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.SharedAssetProviderA.dispose"));
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.SharedAssetProviderB.init"));
    }

    [TestMethod]
    public void BitMapShouldKeepAWorkingMapShownWhenANewProviderNeedsWebGlTheBrowserLacks()
    {
        // The swap is refused before the working map is torn down, so the Unsupported state - for a map with nothing
        // to show - would cover one that still runs. It is reported like any other provider the live map cannot take.
        SetupSuccessfulMount();
        var log = TestMisuseLog.AddTo(Services);
        var errors = new List<BitMapInteropErrorArgs>();
        var onError = Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapInteropErrorArgs>(this, e => errors.Add(e));

        var component = RenderComponent<BitMap<SwitchableWebGlProvider>>(parameters =>
        {
            parameters.Add(p => p.Provider, new SwitchableWebGlProvider { Name = "PlainProvider" });
            parameters.Add(p => p.OnInteropError, onError);
        });
        Assert.AreEqual(BitMapLoadState.Ready, component.Instance.LoadState);

        // Registered later, so it wins over the mount's answer.
        Context.JSInterop.Setup<bool>(CHROME_HAS_WEBGL, _ => true).SetResult(false);

        for (var i = 0; i < 2; i++)
        {
            component.Render(parameters =>
            {
                parameters.Add(p => p.Provider, new SwitchableWebGlProvider { Name = "GlProvider", Requirement = BitMapWebGlRequirement.WebGl });
                parameters.Add(p => p.OnInteropError, onError);
            });
        }

        Assert.AreEqual(BitMapLoadState.Ready, component.Instance.LoadState);
        Assert.IsTrue(component.Instance.IsReady);
        Assert.IsEmpty(component.FindAll(".bit-map-status"), "The working map is not covered by the Unsupported state");
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.PlainProvider.dispose"));
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.GlProvider.init"));
        Assert.IsInstanceOfType<NotSupportedException>(errors.Single().Exception);
        Assert.HasCount(1, log.Warnings.Where(w => w.Contains("Provider:")));
    }

    [TestMethod]
    public void BitMapShouldAttachChromeWithTheConfiguredOptions()
    {
        SetupSuccessfulMount();

        RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.CooperativeGestures, true);
            parameters.Add(p => p.AutoResize, false);
            parameters.Add(p => p.EscapeToExit, false);
            parameters.Add(p => p.CooperativeGesturesWheelHint, "ctrl + scroll");
        });

        var attach = Context.JSInterop.Invocations.Single(i => i.Identifier == CHROME_ATTACH);
        var options = (Dictionary<string, object?>)attach.Arguments[4]!;

        Assert.AreEqual("BitMapLeaflet", options["jsObjectName"]);
        Assert.AreEqual(false, options["autoResize"]);
        Assert.AreEqual(true, options["cooperativeGestures"]);
        Assert.AreEqual(false, options["escapeToExit"]);
        Assert.AreEqual("ctrl + scroll", options["wheelHint"]);
        Assert.IsNotNull(options["hintId"], "The hint element id must be sent when cooperative gestures are on");
    }

    [TestMethod]
    public void BitMapShouldNotSendHintIdsWhenCooperativeGesturesAreOff()
    {
        SetupSuccessfulMount();

        RenderComponent<BitMap<BitLeafletMapProvider>>();

        var attach = Context.JSInterop.Invocations.Single(i => i.Identifier == CHROME_ATTACH);
        var options = (Dictionary<string, object?>)attach.Arguments[4]!;

        Assert.AreEqual(false, options["cooperativeGestures"]);
        Assert.IsNull(options["hintId"]);
    }

    [TestMethod]
    public void BitMapShouldHandTheKeyboardSettingsToTheChrome()
    {
        // The chrome pans and zooms from the keyboard on the backends whose own handler never sees the focused
        // canvas, so it has to honour the provider's KeyboardNavigation and the map's reduced-motion settings.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        var options = (Dictionary<string, object?>)Context.JSInterop.Invocations.Single(i => i.Identifier == CHROME_ATTACH).Arguments[4]!;
        Assert.AreEqual(true, options["keyboardNavigation"]);
        Assert.AreEqual(true, options["respectReducedMotion"]);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Provider, new BitLeafletMapProvider { KeyboardNavigation = false });
            parameters.Add(p => p.ForceAnimation, true);
        });

        var attaches = Context.JSInterop.Invocations.Where(i => i.Identifier == CHROME_ATTACH).ToList();
        Assert.AreEqual(2, attaches.Count, "A change to either setting re-attaches the chrome");
        options = (Dictionary<string, object?>)attaches[1].Arguments[4]!;
        Assert.AreEqual(false, options["keyboardNavigation"]);
        Assert.AreEqual(false, options["respectReducedMotion"], "ForceAnimation opts the keyboard moves back into animating");
    }

    // The popup's auto-pan favours its start edge when it cannot fit, so the chrome is handed the direction Dir names and
    // reads the one the map is laid out in only when Dir names none (#13592).
    [TestMethod]
    public void BitMapShouldHandTheDirectionToTheChrome()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        var options = (Dictionary<string, object?>)Context.JSInterop.Invocations.Single(i => i.Identifier == CHROME_ATTACH).Arguments[4]!;
        Assert.IsNull(options["explicitRtl"], "An unset Dir leaves the direction to the page");

        component.Render(parameters => parameters.Add(p => p.Dir, BitDir.Rtl));

        var attaches = Context.JSInterop.Invocations.Where(i => i.Identifier == CHROME_ATTACH).ToList();
        Assert.AreEqual(2, attaches.Count, "A change of Dir re-attaches the chrome");
        Assert.AreEqual(true, ((Dictionary<string, object?>)attaches[1].Arguments[4]!)["explicitRtl"]);

        component.Render(parameters => parameters.Add(p => p.Dir, BitDir.Auto));

        attaches = Context.JSInterop.Invocations.Where(i => i.Identifier == CHROME_ATTACH).ToList();
        Assert.AreEqual(3, attaches.Count);
        Assert.IsNull(((Dictionary<string, object?>)attaches[2].Arguments[4]!)["explicitRtl"], "Auto takes the direction of the content");
    }

    // The chrome lays the overlay out around the provider's controls, which costs it observers of the canvas, so it is
    // told whether there is an overlay at all and attached again when one comes (#14317).
    [TestMethod]
    public void BitMapShouldTellTheChromeWhetherItHasAnOverlay()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        var options = (Dictionary<string, object?>)Context.JSInterop.Invocations.Single(i => i.Identifier == CHROME_ATTACH).Arguments[4]!;
        Assert.AreEqual(false, options["overlay"]);

        component.Render(parameters => parameters.AddChildContent("<div>legend</div>"));

        var attaches = Context.JSInterop.Invocations.Where(i => i.Identifier == CHROME_ATTACH).ToList();
        Assert.AreEqual(2, attaches.Count, "An overlay coming re-attaches the chrome");
        Assert.AreEqual(true, ((Dictionary<string, object?>)attaches[1].Arguments[4]!)["overlay"]);
    }

    // Attaching the chrome again drops the anchor of an open popup with the rest of its state, so the popup is
    // anchored again right after - without re-arming the pan its open spent.
    [TestMethod]
    public async Task BitMapShouldAnchorAnOpenPopupAgainWhenTheChromeIsAttachedAgain()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(50.45, 30.52) });
        await component.Instance._OnMarkerClick("a");

        var anchorsBefore = Context.JSInterop.Invocations.Count(i => i.Identifier == TRACK_ANCHOR);

        component.Render(parameters => parameters.AddChildContent("<div>legend</div>"));

        var invocations = Context.JSInterop.Invocations.ToList();
        var anchors = invocations.Where(i => i.Identifier == TRACK_ANCHOR).ToList();
        Assert.AreEqual(anchorsBefore + 1, anchors.Count, "The open popup is anchored again");
        Assert.IsTrue(invocations.IndexOf(anchors[^1]) > invocations.FindLastIndex(i => i.Identifier == CHROME_ATTACH),
                      "Anchored after the attach that dropped it");
        Assert.AreEqual(50.45, anchors[^1].Arguments[2]);
        Assert.AreEqual(30.52, anchors[^1].Arguments[3]);
        Assert.AreEqual(false, anchors[^1].Arguments[4], "A re-attach does not pan the map to the popup");
    }

    [TestMethod]
    public void BitMapShouldNotAnchorAPopupWhenTheChromeIsAttachedAgainWithNoneOpen()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
        });

        component.Render(parameters => parameters.AddChildContent("<div>legend</div>"));

        Assert.AreEqual(2, Context.JSInterop.Invocations.Count(i => i.Identifier == CHROME_ATTACH));
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == TRACK_ANCHOR));
    }

    [TestMethod]
    public void BitMapShouldTranslateTheRoleDescription()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.RoleDescription, "نقشه تعاملی");
        });

        Assert.AreEqual("نقشه تعاملی", component.Find(".bit-map-canvas").GetAttribute("aria-roledescription"));
    }

    [TestMethod]
    public async Task BitMapShouldDetachChromeOnDisposal()
    {
        // The chrome owns observers and DOM listeners of its own. They have to come off before
        // the provider tears the container down, or they outlive the map.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        await component.Instance.DisposeAsync();

        var identifiers = Context.JSInterop.Invocations.Select(i => i.Identifier).ToList();
        Assert.AreEqual(1, identifiers.Count(i => i == CHROME_DETACH));
        Assert.IsTrue(identifiers.LastIndexOf(CHROME_DETACH) < identifiers.LastIndexOf(DISPOSE),
            "The chrome must be detached before the provider disposes the map");
    }

    [TestMethod]
    public async Task BitMapDisposeShouldKeepItsDotNetReferenceUntilTheProviderIsDisposed()
    {
        // The script answers later, the way it does in a browser: until the provider is disposed its listeners still
        // call back through the reference the map was set up with.
        SetupSuccessfulMount();
        var dispose = Context.JSInterop.SetupVoid(DISPOSE, _ => true);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        var init = Context.JSInterop.Invocations.Single(i => i.Identifier == INIT);
        var reference = (DotNetObjectReference<BitMap<BitLeafletMapProvider>>)init.Arguments[3]!;
        var map = component.Instance;

        var disposal = Context.DisposeComponentsAsync();

        component.WaitForAssertion(() => Assert.HasCount(1, dispose.Invocations));
        Assert.AreSame(map, reference.Value);

        dispose.SetVoidResult();
        await disposal;

        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = reference.Value);
    }

    [TestMethod]
    public async Task BitMapShouldIgnoreWhatItsScriptSendsWhileItIsBeingDisposed()
    {
        // The chrome and the provider go on reporting until the teardown has detached them, through the reference
        // that is alive until then - about a map that is going away.
        SetupSuccessfulMount();
        var dispose = Context.JSInterop.SetupVoid(DISPOSE, _ => true);
        var views = 0;
        var fullscreens = 0;
        var lost = 0;
        BitMapLatLng? boundCenter = new(0, 0);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Bind(p => p.Center, boundCenter, v => boundCenter = v);
            parameters.Add(p => p.OnViewChanged, Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapViewState>(this, _ => views++));
            parameters.Add(p => p.OnFullscreenChanged, Microsoft.AspNetCore.Components.EventCallback.Factory.Create<bool>(this, _ => fullscreens++));
            parameters.Add(p => p.OnRenderContextLost, Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, () => lost++));
        });

        var map = component.Instance;

        var disposal = Context.DisposeComponentsAsync();

        component.WaitForAssertion(() => Assert.HasCount(1, dispose.Invocations));

        await component.InvokeAsync(() => map._OnViewChanged(ViewPayload(51.5, -0.12, 13)));
        await component.InvokeAsync(() => map._OnFullscreenChanged(true));
        await component.InvokeAsync(() => map._OnRenderContextLost());

        dispose.SetVoidResult();
        await disposal;

        Assert.AreEqual(0, views);
        Assert.AreEqual(0, fullscreens);
        Assert.AreEqual(0, lost);
        Assert.AreEqual(0d, boundCenter!.Value.Latitude);
    }

    [TestMethod]
    public void BitMapShouldWaitForVisibilityBeforeInitWhenLazyLoadIsEnabled()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(CHROME_WAIT_VISIBLE);

        RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.LazyLoad, true);
            parameters.Add(p => p.LazyLoadRootMargin, "400px");
        });

        var identifiers = Context.JSInterop.Invocations.Select(i => i.Identifier).ToList();
        var waitIndex = identifiers.IndexOf(CHROME_WAIT_VISIBLE);
        Assert.IsTrue(waitIndex >= 0, "LazyLoad must wait for the container to become visible");
        Assert.IsTrue(waitIndex < identifiers.IndexOf(INIT), "The map must not be created before it is visible");

        var wait = Context.JSInterop.Invocations.First(i => i.Identifier == CHROME_WAIT_VISIBLE);
        Assert.AreEqual("400px", wait.Arguments[2]);
    }

    [TestMethod]
    public void BitMapShouldNotWaitForVisibilityWhenLazyLoadIsDisabled()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(CHROME_WAIT_VISIBLE);

        RenderComponent<BitMap<BitLeafletMapProvider>>();

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == CHROME_WAIT_VISIBLE));
    }

    [TestMethod]
    public void BitMapShouldAskForTheSameUrlFromEveryProviderType()
    {
        // Two provider types sharing a script URL both ask for it, each with the URL itself as
        // the request. That is what lets the JS side collapse them: it keys its cache on the URL
        // list and scans what the document already holds, so nothing about the dedup depends on
        // which closed generic asked, or on a .NET static outliving the document.
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid("BitBlazorUI.SharedAssetProviderA.init");
        Context.JSInterop.SetupVoid("BitBlazorUI.SharedAssetProviderB.init");
        Context.JSInterop.SetupVoid(CHROME_ATTACH);
        Context.JSInterop.Setup<bool>(CHROME_HAS_WEBGL, _ => true).SetResult(true);
        Context.JSInterop.Setup<bool>(CHROME_REDUCED_MOTION).SetResult(false);

        RenderComponent<BitMap<SharedAssetProviderA>>();
        RenderComponent<BitMap<SharedAssetProviderB>>();

        var scriptCalls = Context.JSInterop.Invocations.Where(i => i.Identifier == INIT_SCRIPTS).ToList();

        Assert.AreEqual(2, scriptCalls.Count, "Each provider type must request its scripts");
        CollectionAssert.AreEqual(
            new[] { "https://cdn.example.com/shared-map.js" },
            ((IEnumerable<string>)scriptCalls[0].Arguments[0]!).ToArray());
        CollectionAssert.AreEqual(
            ((IEnumerable<string>)scriptCalls[0].Arguments[0]!).ToArray(),
            ((IEnumerable<string>)scriptCalls[1].Arguments[0]!).ToArray(),
            "Both must ask under the same URL, which is the key the JS side dedupes on");
    }

    [TestMethod]
    public void BitMapShouldRenderAccessibilityLandmarks()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Map of Berlin");
            parameters.Add(p => p.KeyboardInstructions, "Arrows pan, plus/minus zoom, Escape leaves.");
        });

        // One named region, and it is the focusable canvas: a second one wrapped around it would be a
        // duplicate landmark, and a name on the plain root div is one ARIA prohibits.
        var root = component.Find(".bit-map");
        Assert.IsNull(root.GetAttribute("role"));
        Assert.IsNull(root.GetAttribute("aria-label"));
        Assert.IsNull(root.GetAttribute("aria-roledescription"));

        var canvas = component.Find(".bit-map-canvas");
        Assert.AreEqual("region", canvas.GetAttribute("role"));
        Assert.AreEqual("interactive map", canvas.GetAttribute("aria-roledescription"));
        Assert.AreEqual("0", canvas.GetAttribute("tabindex"));
        Assert.AreEqual("Map of Berlin", canvas.GetAttribute("aria-label"));

        // The instructions element must be the one aria-describedby points at, or the association
        // is silently broken and screen-reader users get no keyboard help at all.
        var describedBy = canvas.GetAttribute("aria-describedby");
        Assert.IsFalse(string.IsNullOrEmpty(describedBy));
        var help = component.Find($"[id=\"{describedBy}\"]");
        Assert.AreEqual("Arrows pan, plus/minus zoom, Escape leaves.", help.TextContent.Trim());

        var live = component.Find(".bit-map-live");
        Assert.AreEqual("polite", live.GetAttribute("aria-live"));
        Assert.AreEqual("true", live.GetAttribute("aria-atomic"));
    }

    [TestMethod]
    public void BitMapShouldRenderTheGestureHintOnlyWhenCooperativeGesturesAreEnabled()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        Assert.AreEqual(0, component.FindAll(".bit-map-gesture-hint").Count);

        component.Render(parameters => parameters.Add(p => p.CooperativeGestures, true));
        Assert.AreEqual(1, component.FindAll(".bit-map-gesture-hint").Count);
        Assert.AreEqual("true", component.Find(".bit-map-gesture-hint").GetAttribute("aria-hidden"),
            "The hint duplicates what the keyboard instructions already say, so it stays out of the a11y tree");
    }

    [TestMethod]
    public async Task BitMapZoomHelpersShouldCallZoomByWithTheRightDelta()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(ZOOM_BY);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.ZoomIn();
        await component.Instance.ZoomOut(2);

        var calls = Context.JSInterop.Invocations.Where(i => i.Identifier == ZOOM_BY).ToList();
        Assert.AreEqual(2, calls.Count);
        Assert.AreEqual(1d, calls[0].Arguments[1]);
        Assert.AreEqual(-2d, calls[1].Arguments[1]);
    }

    [TestMethod]
    public async Task BitMapPanByShouldForwardThePixelOffset()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(PAN_BY);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.PanBy(-120, 40);

        var call = Context.JSInterop.Invocations.Single(i => i.Identifier == PAN_BY);
        Assert.AreEqual(-120d, call.Arguments[1]);
        Assert.AreEqual(40d, call.Arguments[2]);
    }

    [TestMethod]
    public async Task BitMapShouldJumpInsteadOfFlyingUnderReducedMotion()
    {
        // Under a reduced-motion preference the destination matters and the journey does not, so
        // FlyTo degrades to an instant move rather than a shorter animation.
        SetupSuccessfulMount();
        Context.JSInterop.Setup<bool>(CHROME_REDUCED_MOTION).SetResult(true);
        Context.JSInterop.SetupVoid(SET_VIEW);
        Context.JSInterop.SetupVoid(FLY_TO);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.FlyTo(new(10, 20), 8);

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == FLY_TO));
        var call = Context.JSInterop.Invocations.Single(i => i.Identifier == SET_VIEW);
        Assert.AreEqual(false, call.Arguments[4], "The jump must not animate");
    }

    [TestMethod]
    public async Task BitMapShouldStillAnimateAnEssentialFlightUnderReducedMotion()
    {
        SetupSuccessfulMount();
        Context.JSInterop.Setup<bool>(CHROME_REDUCED_MOTION).SetResult(true);
        Context.JSInterop.SetupVoid(FLY_TO);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.FlyTo(new(10, 20), 8, essential: true);

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == FLY_TO));
    }

    [TestMethod]
    public async Task BitMapShouldAnimateFlyToWhenReducedMotionIsNotRequested()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(FLY_TO);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.FlyTo(new(10, 20), 8);

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == FLY_TO));
    }

    [TestMethod]
    public async Task BitMapLocateShouldReturnThePositionAndRecentreTheMap()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(SET_VIEW);
        Context.JSInterop.Setup<JsonElement>(CHROME_LOCATE, _ => true)
            .SetResult(JsonSerializer.Deserialize<JsonElement>("""{"lat":48.8566,"lng":2.3522,"accuracy":25}"""));

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        var result = await component.Instance.Locate();

        Assert.IsNotNull(result);
        Assert.AreEqual(48.8566, result.Position.Latitude);
        Assert.AreEqual(2.3522, result.Position.Longitude);
        Assert.AreEqual(25d, result.AccuracyMeters);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == SET_VIEW));
    }

    [TestMethod]
    public async Task BitMapLocateShouldReturnNullWhenTheBrowserRefuses()
    {
        // A denied permission prompt is an ordinary outcome, not an exception - the caller gets a
        // null and can carry on.
        SetupSuccessfulMount();
        Context.JSInterop.Setup<JsonElement>(CHROME_LOCATE, _ => true)
            .SetException(new Microsoft.JSInterop.JSException("User denied Geolocation"));

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        var result = await component.Instance.Locate();

        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task BitMapShouldSendMarkerAccessibilityAndAppearanceFields()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(ADD_MARKER);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddMarker(new BitMapMarker
        {
            Id = "hq",
            Position = new(1, 2),
            Alt = "Head office",
            Opacity = 0.5,
            RiseOnHover = true,
        });

        var payload = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Single(i => i.Identifier == ADD_MARKER).Arguments[2]!;

        Assert.AreEqual("Head office", payload["alt"]);
        Assert.AreEqual(0.5d, payload["opacity"]);
        Assert.AreEqual(true, payload["riseOnHover"]);
    }

    [TestMethod]
    public async Task BitMapShouldSendTheExtendedPathStyleFields()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(ADD_POLYLINE);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddPolyline("route", [new(0, 0), new(1, 1)], new BitMapVectorPathStyle
        {
            DashArray = "4 2",
            DashOffset = "3",
            LineCap = BitMapLineCap.Square,
            LineJoin = BitMapLineJoin.Bevel,
            Fill = false,
        });

        var style = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Single(i => i.Identifier == ADD_POLYLINE).Arguments[3]!;

        Assert.AreEqual("4 2", style["dashArray"]);
        Assert.AreEqual("3", style["dashOffset"]);
        Assert.AreEqual("square", style["lineCap"]);
        Assert.AreEqual("bevel", style["lineJoin"]);
        Assert.AreEqual(false, style["fill"]);
    }

    // A color is handed to the script as written - a theme variable included - and resolved there, on the map's probe;
    // a missing one is null, which is what makes the script take the theme's --bit-Map-* color instead.
    [TestMethod]
    public async Task BitMapShouldSendTheColorsOfMarkersAndShapesAsWritten()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(ADD_MARKER);
        Context.JSInterop.SetupVoid(ADD_POLYLINE);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(1, 2), Color = "var(--bit-clr-sec)" });
        await component.Instance.AddMarker(new BitMapMarker { Id = "b", Position = new(1, 2) });
        await component.Instance.AddPolyline("themed", [new(0, 0), new(1, 1)], new BitMapVectorPathStyle { Weight = 5 });
        await component.Instance.AddPolyline("red", [new(0, 0), new(1, 1)], new BitMapVectorPathStyle { Color = "red" });

        var markers = Context.JSInterop.Invocations.Where(i => i.Identifier == ADD_MARKER)
            .Select(i => (Dictionary<string, object?>)i.Arguments[2]!).ToList();
        var styles = Context.JSInterop.Invocations.Where(i => i.Identifier == ADD_POLYLINE)
            .Select(i => (Dictionary<string, object?>)i.Arguments[3]!).ToList();

        Assert.AreEqual("var(--bit-clr-sec)", markers[0]["color"]);
        Assert.IsNull(markers[1]["color"]);
        Assert.IsNull(styles[0]["color"]);
        Assert.AreEqual("red", styles[1]["color"]);
    }

    [TestMethod]
    public async Task BitMapShouldRedrawWhatFollowsTheThemeWhenTheThemeChanges()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(ADD_MARKER);
        Context.JSInterop.SetupVoid(ADD_POLYLINE);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddMarker(new BitMapMarker { Id = "themed", Position = new(1, 2) });
        await component.Instance.AddMarker(new BitMapMarker { Id = "variable", Position = new(1, 2), Color = "var(--bit-clr-sec)" });
        await component.Instance.AddMarker(new BitMapMarker { Id = "red", Position = new(1, 2), Color = "red" });
        await component.Instance.AddMarker(new BitMapMarker { Id = "icon", Position = new(1, 2), IconUrl = "pin.png" });
        await component.Instance.AddPolyline("themed", [new(0, 0), new(1, 1)]);
        await component.Instance.AddPolyline("weighted", [new(0, 0), new(1, 1)], new BitMapVectorPathStyle { Weight = 5 });
        await component.Instance.AddPolyline("red", [new(0, 0), new(1, 1)], new BitMapVectorPathStyle { Color = "red" });
        await component.Instance.AddPolyline("fill", [new(0, 0), new(1, 1)], new BitMapVectorPathStyle { Color = "red", FillColor = "var(--bit-clr-pri)" });

        var polylinesBefore = Context.JSInterop.Invocations.Count(i => i.Identifier == ADD_POLYLINE);

        await component.Instance._OnThemeChanged();

        // Both in the one call.
        var markers = (string[])Context.JSInterop.Invocations.Single(i => i.Identifier == APPLY_MARKERS).Arguments[3]!;
        var polylines = Context.JSInterop.Invocations.Where(i => i.Identifier == ADD_POLYLINE).Skip(polylinesBefore)
            .Select(i => (string)i.Arguments[1]!).ToList();

        CollectionAssert.AreEquivalent(new[] { "themed", "variable" }, markers);
        CollectionAssert.AreEquivalent(new[] { "themed", "weighted", "fill" }, polylines);
    }

    [TestMethod]
    public void BitMapMarkersShouldDifferByColor()
    {
        var plain = new BitMapMarker { Id = "a", Position = new(1, 2) };

        Assert.AreNotEqual(plain, plain with { Color = "red" }, "A recolored marker must be redrawn by the Markers reconciliation.");
    }

    [TestMethod]
    public async Task BitMapShouldExposeTheIdsOfWhatIsOnTheMap()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(ADD_MARKER);
        Context.JSInterop.SetupVoid(ADD_POLYLINE);
        Context.JSInterop.SetupVoid("BitBlazorUI.BitMapLeaflet.addTileOverlay");
        Context.JSInterop.SetupVoid("BitBlazorUI.BitMapLeaflet.removeMarker");

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance.AddMarker(new BitMapMarker { Id = "b", Position = new(1, 1) });
        await component.Instance.AddPolyline("route", [new(0, 0), new(1, 1)]);
        await component.Instance.AddTileOverlay(new BitMapTileOverlay
        {
            Id = "labels",
            UrlTemplate = "https://example.com/{z}/{x}/{y}.png",
        });

        CollectionAssert.AreEqual(new[] { "a", "b" }, component.Instance.MarkerIds.ToArray());
        CollectionAssert.AreEqual(new[] { "route" }, component.Instance.LayerIds.ToArray());
        CollectionAssert.AreEqual(new[] { "labels" }, component.Instance.TileOverlayIds.ToArray());

        await component.Instance.RemoveMarker("a");
        CollectionAssert.AreEqual(new[] { "b" }, component.Instance.MarkerIds.ToArray());
    }

    [TestMethod]
    public async Task BitMapShouldRejectAMarkerWithABlankId()
    {
        // A whitespace id looks distinct in source but is indistinguishable at runtime, so it
        // silently overwrites whatever else used it.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddMarker(new BitMapMarker { Id = "  ", Position = new(0, 0) });

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == ADD_MARKER));
        Assert.IsEmpty(component.Instance.MarkerIds);
    }

    [TestMethod]
    public async Task BitMapShouldRejectANonFiniteOrNegativeCircleRadius()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddCircle("c", new(0, 0), double.NaN);
        await component.Instance.AddCircle("c", new(0, 0), -1);

        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier.EndsWith(".addCircle", StringComparison.Ordinal)));
        Assert.IsEmpty(component.Instance.LayerIds);
    }

    [TestMethod]
    public async Task BitMapShouldRejectGeometriesWithTooFewPoints()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddPolyline("l", [new(0, 0)]);
        await component.Instance.AddPolygon("p", [new(0, 0), new(1, 1)]);

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == ADD_POLYLINE));
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier.EndsWith(".addPolygon", StringComparison.Ordinal)));
        Assert.IsEmpty(component.Instance.LayerIds);
    }

    [TestMethod]
    public async Task BitMapShouldRejectAnOutOfRangeZoom()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.SetView(new(0, 0), double.NaN);
        await component.Instance.SetView(new(0, 0), 99);

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == SET_VIEW));
    }

    [TestMethod]
    public async Task BitMapShouldRejectNegativePadding()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.FitBoundsToMarkers(-1);

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == FIT_BOUNDS_TO_MARKERS));
    }

    [TestMethod]
    public void BitMapMarkerShouldClampOpacityAndFallBackOnNonFiniteValues()
    {
        Assert.AreEqual(1d, new BitMapMarker { Id = "a", Position = new(0, 0) }.Opacity);
        Assert.AreEqual(1d, new BitMapMarker { Id = "a", Position = new(0, 0), Opacity = 5 }.Opacity);
        Assert.AreEqual(0d, new BitMapMarker { Id = "a", Position = new(0, 0), Opacity = -1 }.Opacity);
        // A NaN opacity is a bug in the caller's maths, not a request to hide the marker.
        Assert.AreEqual(1d, new BitMapMarker { Id = "a", Position = new(0, 0), Opacity = double.NaN }.Opacity);
    }

    [TestMethod]
    public void BitMapVectorPathStyleShouldDefaultToRoundCapsAndAFilledShape()
    {
        var style = new BitMapVectorPathStyle();

        Assert.AreEqual(BitMapLineCap.Round, style.LineCap);
        Assert.AreEqual(BitMapLineJoin.Round, style.LineJoin);
        Assert.IsTrue(style.Fill);
        Assert.IsNull(style.DashOffset);
    }

    [TestMethod]
    public void BitMapShouldApplyABoundCameraOnceTheMapIsReady()
    {
        // Center/Zoom are assigned before the map exists, so they have to be replayed after init
        // rather than dropped.
        SetupSuccessfulMount();

        RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Bind(p => p.Center, new BitMapLatLng(48.8566, 2.3522), _ => { });
            parameters.Bind(p => p.Zoom, 9d, _ => { });
        });

        var call = Context.JSInterop.Invocations.Single(i => i.Identifier == SET_VIEW);
        Assert.AreEqual(48.8566, call.Arguments[1]);
        Assert.AreEqual(2.3522, call.Arguments[2]);
        Assert.AreEqual(9d, call.Arguments[3]);
        Assert.AreEqual(false, call.Arguments[4], "A bound camera jumps rather than animating");
    }

    [TestMethod]
    public void BitMapShouldMoveTheMapWhenABoundCameraChanges()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Bind(p => p.Center, new BitMapLatLng(0, 0), _ => { });
        });

        var before = Context.JSInterop.Invocations.Count(i => i.Identifier == SET_VIEW);

        component.Render(parameters => parameters.Bind(p => p.Center, new BitMapLatLng(10, 20), _ => { }));

        var calls = Context.JSInterop.Invocations.Where(i => i.Identifier == SET_VIEW).ToList();
        Assert.AreEqual(before + 1, calls.Count);
        Assert.AreEqual(10d, calls[^1].Arguments[1]);
        Assert.AreEqual(20d, calls[^1].Arguments[2]);
    }

    [TestMethod]
    public void BitMapShouldApplyBothHalvesOfTheCameraInOneCall()
    {
        // Center and Zoom changing in the same render must cost one interop round-trip, not two.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Bind(p => p.Center, new BitMapLatLng(0, 0), _ => { });
            parameters.Bind(p => p.Zoom, 4d, _ => { });
        });

        var before = Context.JSInterop.Invocations.Count(i => i.Identifier == SET_VIEW);

        component.Render(parameters =>
        {
            parameters.Bind(p => p.Center, new BitMapLatLng(10, 20), _ => { });
            parameters.Bind(p => p.Zoom, 11d, _ => { });
        });

        Assert.AreEqual(before + 1, Context.JSInterop.Invocations.Count(i => i.Identifier == SET_VIEW));
    }

    [TestMethod]
    public async Task BitMapShouldWriteTheMapsCameraBackToTheBoundParameters()
    {
        SetupSuccessfulMount();

        BitMapLatLng? boundCenter = new(0, 0);
        double? boundZoom = 4;

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Bind(p => p.Center, boundCenter, v => boundCenter = v);
            parameters.Bind(p => p.Zoom, boundZoom, v => boundZoom = v);
        });

        await component.Instance._OnViewChanged(ViewPayload(51.5, -0.12, 13));

        Assert.AreEqual(51.5, boundCenter!.Value.Latitude);
        Assert.AreEqual(-0.12, boundCenter!.Value.Longitude);
        Assert.AreEqual(13d, boundZoom);
    }

    [TestMethod]
    public async Task BitMapShouldNotMoveTheMapAgainAfterWritingTheCameraBack()
    {
        // The loop that has to be broken: the map moves, that writes Center back, the parent
        // re-renders with the new Center, and a naive implementation moves the map again.
        SetupSuccessfulMount();

        BitMapLatLng? boundCenter = new(0, 0);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Bind(p => p.Center, boundCenter, v => boundCenter = v);
        });

        var before = Context.JSInterop.Invocations.Count(i => i.Identifier == SET_VIEW);

        await component.Instance._OnViewChanged(ViewPayload(51.5, -0.12, 13));

        // Re-render with exactly what the map reported, as the parent's binding would.
        component.Render(parameters => parameters.Bind(p => p.Center, boundCenter, v => boundCenter = v));

        Assert.AreEqual(before, Context.JSInterop.Invocations.Count(i => i.Identifier == SET_VIEW),
            "Echoing the map's own camera back at it must not trigger another move");
    }

    [TestMethod]
    public void BitMapShouldNotTouchAnUnboundZoomWhenTheCameraIsWrittenBack()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Bind(p => p.Center, new BitMapLatLng(0, 0), _ => { });
        });

        component.Instance._OnViewChanged(ViewPayload(51.5, -0.12, 13)).GetAwaiter().GetResult();

        Assert.IsNull(component.Instance.Zoom,
            "An unbound Zoom must stay null rather than silently becoming a requested camera");
    }

    [TestMethod]
    public void BitMapShouldRenderTheDeclarativeMarkerCollection()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "a", Position = new(0, 0) },
                new BitMapMarker { Id = "b", Position = new(1, 1) },
            ]);
        });

        CollectionAssert.AreEqual(new[] { "a", "b" }, component.Instance.MarkerIds.ToArray());
    }

    [TestMethod]
    public void BitMapShouldOnlyTouchTheMarkersThatActuallyChanged()
    {
        // Re-adding an unchanged marker is not just wasted work: it closes any popup that marker
        // has open and drops its keyboard focus.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "a", Position = new(0, 0) },
                new BitMapMarker { Id = "b", Position = new(1, 1) },
                new BitMapMarker { Id = "c", Position = new(2, 2) },
                new BitMapMarker { Id = "d", Position = new(3, 3) },
            ]);
        });

        // The first application of a collection is itself a wholesale change, so it batches.
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == SYNC_MARKERS));

        var before = Context.JSInterop.Invocations.Count(i => i.Identifier == ADD_MARKER);
        var syncsBefore = Context.JSInterop.Invocations.Count(i => i.Identifier == SYNC_MARKERS);

        // Same collection contents, one marker moved.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "a", Position = new(0, 0) },
                new BitMapMarker { Id = "b", Position = new(9, 9) },
                new BitMapMarker { Id = "c", Position = new(2, 2) },
                new BitMapMarker { Id = "d", Position = new(3, 3) },
            ]);
        });

        var added = Context.JSInterop.Invocations.Where(i => i.Identifier == ADD_MARKER).Skip(before).ToList();
        Assert.AreEqual(1, added.Count, "Only the moved marker should be re-sent");
        Assert.AreEqual("b", added[0].Arguments[1]);
        Assert.AreEqual(syncsBefore, Context.JSInterop.Invocations.Count(i => i.Identifier == SYNC_MARKERS),
            "A single moved marker is not enough to justify replacing the whole set");
    }

    [TestMethod]
    public void BitMapShouldRemoveMarkersDroppedFromTheCollection()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "a", Position = new(0, 0) },
                new BitMapMarker { Id = "b", Position = new(1, 1) },
                new BitMapMarker { Id = "c", Position = new(2, 2) },
                new BitMapMarker { Id = "d", Position = new(3, 3) },
            ]);
        });

        component.Render(parameters =>
        {
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "a", Position = new(0, 0) },
                new BitMapMarker { Id = "b", Position = new(1, 1) },
                new BitMapMarker { Id = "c", Position = new(2, 2) },
            ]);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == REMOVE_MARKER));
        CollectionAssert.AreEqual(new[] { "a", "b", "c" }, component.Instance.MarkerIds.ToArray());
    }

    private static BitMapMarker[] Pins(int count) => [.. Enumerable.Range(0, count).Select(i => new BitMapMarker { Id = $"m{i}", Position = new(i % 90, 0) })];

    [TestMethod]
    public void BitMapShouldSendAChangeOfSeveralMarkersInOneCall()
    {
        SetupSuccessfulMount();
        var pins = Pins(1000);
        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(p =>
        {
            p.Add(c => c.Markers, pins);
            p.Add(c => c.MarkerListMode, BitMapMarkerListMode.Visible);
        });
        var before = Context.JSInterop.Invocations.Count;
        var renders = component.RenderCount;

        // 400 of a thousand move, the last one goes and one is new.
        BitMapMarker[] next =
        [
            .. pins.Take(400).Select(m => new BitMapMarker { Id = m.Id, Position = new(m.Position.Latitude, 10) }),
            .. pins.Skip(400).Take(599),
            new BitMapMarker { Id = "new", Position = new(1, 1) },
        ];
        component.Render(p => p.Add(c => c.Markers, next));

        var calls = Context.JSInterop.Invocations.Skip(before).ToList();
        Assert.AreEqual(1, calls.Count, string.Join(", ", calls.Select(c => c.Identifier).Distinct()));
        Assert.AreEqual(APPLY_MARKERS, calls[0].Identifier);
        Assert.AreEqual("BitMapLeaflet", calls[0].Arguments[0]);
        CollectionAssert.AreEqual(new[] { "m999" }, (string[])calls[0].Arguments[2]!);
        CollectionAssert.AreEqual((string[])[.. pins.Take(400).Select(m => m.Id), "new"], (string[])calls[0].Arguments[3]!);
        Assert.AreEqual(10d, ((Dictionary<string, object?>)((object[])calls[0].Arguments[4]!)[0])["lng"]);
        CollectionAssert.AreEquivalent(next.Select(m => m.Id).ToArray(), component.Instance.MarkerIds.ToArray());
        Assert.IsTrue(component.RenderCount - renders <= 3, $"{component.RenderCount - renders} renders for one change");
    }

    [TestMethod]
    public void BitMapShouldKeepTheRestOfABatchWhenAMarkerIsRefused()
    {
        SetupSuccessfulMount();
        Context.JSInterop.Setup<string[]?>(APPLY_MARKERS, _ => true).SetResult(["m1", "no such icon"]);
        var errors = new List<BitMapInteropErrorArgs>();
        var pins = Pins(10);
        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(p =>
        {
            p.Add(c => c.Markers, pins);
            p.Add(c => c.OnInteropError, errors.Add);
        });

        BitMapMarker[] next = [.. pins.Select((m, i) => i < 3 ? new BitMapMarker { Id = m.Id, Position = new(50, 50) } : m)];
        component.Render(p => p.Add(c => c.Markers, next));

        Assert.AreEqual(1, errors.Count);
        Assert.AreEqual("AddMarker", errors[0].Context);
        Assert.AreEqual("no such icon", errors[0].Exception.Message);
        var live = component.Instance.OrderedMarkers.ToDictionary(m => m.Id);
        Assert.AreEqual(50, live["m0"].Position.Latitude);
        Assert.AreEqual(1, live["m1"].Position.Latitude, "The refused marker is still where the map shows it.");
        Assert.AreEqual(50, live["m2"].Position.Latitude);

        // What was refused is still a difference, so the next pass offers it again - alone, through the provider's own call.
        component.Render(p => p.Add(c => c.Markers, [.. next]));
        Assert.AreEqual("m1", Context.JSInterop.Invocations.Single(i => i.Identifier == ADD_MARKER).Arguments[1]);
    }

    [TestMethod]
    public void BitMapShouldSettleOnTheLastMarkerOfADuplicateId()
    {
        SetupSuccessfulMount();
        BitMapMarker[] markers = [.. Pins(5), new BitMapMarker { Id = "m0", Position = new(70, 70) }];
        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(p => p.Add(c => c.Markers, markers));
        var before = Context.JSInterop.Invocations.Count;

        component.Render(p => p.Add(c => c.Markers, [.. markers]));

        Assert.AreEqual(before, Context.JSInterop.Invocations.Count);
        Assert.AreEqual(70, component.Instance.OrderedMarkers.Single(m => m.Id == "m0").Position.Latitude);
    }

    [TestMethod]
    public void BitMapShouldBatchAWholesaleMarkerReplacement()
    {
        // Past roughly half the set, one batched replace beats a stream of individual calls.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "a", Position = new(0, 0) },
                new BitMapMarker { Id = "b", Position = new(1, 1) },
                new BitMapMarker { Id = "c", Position = new(2, 2) },
            ]);
        });

        var syncsBefore = Context.JSInterop.Invocations.Count(i => i.Identifier == SYNC_MARKERS);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "x", Position = new(4, 4) },
                new BitMapMarker { Id = "y", Position = new(5, 5) },
                new BitMapMarker { Id = "z", Position = new(6, 6) },
            ]);
        });

        Assert.AreEqual(syncsBefore + 1, Context.JSInterop.Invocations.Count(i => i.Identifier == SYNC_MARKERS));
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == REMOVE_MARKER),
            "A wholesale replacement is one batched call, not three removes plus three adds");
        CollectionAssert.AreEqual(new[] { "x", "y", "z" }, component.Instance.MarkerIds.ToArray());
    }

    [TestMethod]
    public void BitMapShouldNotCallIntoJsWhenTheMarkerCollectionIsUnchanged()
    {
        SetupSuccessfulMount();

        BitMapMarker[] markers =
        [
            new BitMapMarker { Id = "a", Position = new(0, 0) },
            new BitMapMarker { Id = "b", Position = new(1, 1) },
        ];

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Markers, markers);
        });

        var before = Context.JSInterop.Invocations.Count;

        // A new collection instance holding equal markers - the common case when a parent
        // re-projects its data on every render.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "a", Position = new(0, 0) },
                new BitMapMarker { Id = "b", Position = new(1, 1) },
            ]);
        });

        Assert.AreEqual(before, Context.JSInterop.Invocations.Count,
            "Markers that compare equal must not be re-sent");
    }

    [TestMethod]
    public async Task BitMapShouldSendTheFocusableFlagWithEachMarker()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance.AddMarker(new BitMapMarker { Id = "b", Position = new(1, 1), Focusable = false });

        var calls = Context.JSInterop.Invocations.Where(i => i.Identifier == ADD_MARKER).ToList();
        Assert.AreEqual(true, ((Dictionary<string, object?>)calls[0].Arguments[2]!)["focusable"],
            "Markers are keyboard-reachable by default");
        Assert.AreEqual(false, ((Dictionary<string, object?>)calls[1].Arguments[2]!)["focusable"]);
    }

    [TestMethod]
    public void BitMapMarkerShouldCompareByValue()
    {
        var a = new BitMapMarker { Id = "x", Position = new(1, 2), Title = "T" };
        var b = new BitMapMarker { Id = "x", Position = new(1, 2), Title = "T" };
        var c = b with { Position = new(3, 4) };

        Assert.AreEqual(a, b);
        Assert.AreNotEqual(a, c);
        Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        // `with` has to carry every property across, or a dragged marker silently loses its popup.
        Assert.AreEqual("T", c.Title);
    }

    [TestMethod]
    public void BitMapShouldConfigureTheClusteringLayerWithTheGivenOptions()
    {
        SetupSuccessfulMount();

        RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering
            {
                RadiusPixels = 90,
                MaxZoom = 12,
                MinPoints = 5,
                Color = "#ff0000",
                CullOffscreen = false,
            });
        });

        var call = Context.JSInterop.Invocations.Single(i => i.Identifier == CLUSTER_CONFIGURE);
        Assert.AreEqual("BitMapLeaflet", call.Arguments[1]);

        var options = (Dictionary<string, object?>)call.Arguments[2]!;
        Assert.AreEqual(90, options["radius"]);
        Assert.AreEqual(12d, options["maxZoom"]);
        Assert.AreEqual(5, options["minPoints"]);
        Assert.AreEqual("#ff0000", options["color"]);
        Assert.AreEqual(false, options["cullOffscreen"]);
    }

    [TestMethod]
    public async Task BitMapShouldRouteMarkersThroughTheClusteringLayerRatherThanTheProvider()
    {
        // While clustering is on, what the provider draws is decided by the clustering layer, so
        // the component must not also push markers straight at it - that would double-render them.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering());
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance.AddMarker(new BitMapMarker { Id = "b", Position = new(1, 1) });

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == ADD_MARKER));
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == SYNC_MARKERS));

        var pushes = Context.JSInterop.Invocations.Where(i => i.Identifier == CLUSTER_SET_MARKERS).ToList();
        var lastIds = (string[])pushes[^1].Arguments[1]!;
        CollectionAssert.AreEqual(new[] { "a", "b" }, lastIds);
        CollectionAssert.AreEqual(new[] { "a", "b" }, component.Instance.MarkerIds.ToArray());
    }

    [TestMethod]
    public void BitMapShouldPushTheChangesOfAClusteredSetOnce()
    {
        SetupSuccessfulMount();

        BitMapMarker[] Markers(int from, double latitude) => [.. Enumerable.Range(from, 20).Select(i => new BitMapMarker { Id = $"m{i}", Position = new(i < 4 ? latitude : 0, i) })];

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering());
            parameters.Add(p => p.MarkerListMode, BitMapMarkerListMode.Visible);
            parameters.Add(p => p.Markers, Markers(0, 0));
        });
        var pushed = Context.JSInterop.Invocations.Count(i => i.Identifier == CLUSTER_SET_MARKERS);

        // Three of twenty gone, four moved and three new: the layer is handed the whole set, one time.
        component.Render(p => p.Add(c => c.Markers, Markers(3, 5)));

        var pushes = Context.JSInterop.Invocations.Where(i => i.Identifier == CLUSTER_SET_MARKERS).ToList();
        Assert.AreEqual(pushed + 1, pushes.Count);
        CollectionAssert.AreEqual(Enumerable.Range(3, 20).Select(i => $"m{i}").ToArray(), (string[])pushes[^1].Arguments[1]!);
        CollectionAssert.AreEquivalent(Enumerable.Range(3, 20).Select(i => $"m{i}").ToArray(), component.Instance.MarkerIds.ToArray());
        Assert.HasCount(20, component.FindAll(".bit-map-marker-table tbody tr"));

        component.Render(p => p.Add(c => c.Markers, []));
        Assert.IsEmpty(component.Instance.MarkerIds);
        Assert.IsEmpty(component.FindAll(".bit-map-marker-table tbody tr"));
    }

    [TestMethod]
    public async Task BitMapShouldPushTheRemainingSetWhenAClusteredMarkerIsRemoved()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering());
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance.AddMarker(new BitMapMarker { Id = "b", Position = new(1, 1) });
        await component.Instance.RemoveMarker("a");

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == REMOVE_MARKER));
        var pushes = Context.JSInterop.Invocations.Where(i => i.Identifier == CLUSTER_SET_MARKERS).ToList();
        CollectionAssert.AreEqual(new[] { "b" }, (string[])pushes[^1].Arguments[1]!);
    }

    [TestMethod]
    public async Task BitMapShouldRaiseClusterClickInsteadOfMarkerClickForABubble()
    {
        // A cluster bubble is drawn as a marker, so its click arrives on the marker channel. It is
        // not one of the caller's markers, and reporting it as one would hand them an id that
        // matches nothing in their data.
        SetupSuccessfulMount();

        var markerClicks = new List<string>();
        var clusterClicks = new List<BitMapClusterClickArgs>();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering());
            parameters.Add(p => p.OnMarkerClick,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<string>(this, id => markerClicks.Add(id)));
            parameters.Add(p => p.OnClusterClick,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapClusterClickArgs>(this, e => clusterClicks.Add(e)));
        });

        await component.Instance._OnMarkerClick(CLUSTER_ID);

        Assert.AreEqual(0, markerClicks.Count);
        Assert.AreEqual(1, clusterClicks.Count);
        Assert.AreEqual(CLUSTER_ID, clusterClicks[0].ClusterId);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == CLUSTER_EXPAND));
    }

    [TestMethod]
    public async Task BitMapShouldStillRaiseMarkerClickForARealMarkerWhileClustering()
    {
        SetupSuccessfulMount();

        var markerClicks = new List<string>();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering());
            parameters.Add(p => p.OnMarkerClick,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<string>(this, id => markerClicks.Add(id)));
        });

        await component.Instance._OnMarkerClick("a");

        CollectionAssert.AreEqual(new[] { "a" }, markerClicks);
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == CLUSTER_EXPAND));
    }

    [TestMethod]
    public async Task BitMapShouldRaiseOnMarkerDoubleClickWithTheMarkerId()
    {
        SetupSuccessfulMount();

        var doubleClicks = new List<string>();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.OnMarkerDoubleClick,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<string>(this, id => doubleClicks.Add(id)));
        });

        await component.Instance._OnMarkerDoubleClick("a");

        CollectionAssert.AreEqual(new[] { "a" }, doubleClicks);
    }

    [TestMethod]
    public async Task BitMapShouldNotReportADoubleClickOnAClusterBubbleAsAMarker()
    {
        // A bubble is not one of the caller's markers, and the click of the pair that expands it
        // has already been reported - so its double-click is nobody's.
        SetupSuccessfulMount();

        var doubleClicks = new List<string>();
        var clusterClicks = 0;

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering());
            parameters.Add(p => p.OnMarkerDoubleClick,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<string>(this, id => doubleClicks.Add(id)));
            parameters.Add(p => p.OnClusterClick,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapClusterClickArgs>(this, _ => clusterClicks++));
        });

        await component.Instance._OnMarkerDoubleClick(CLUSTER_ID);

        Assert.AreEqual(0, doubleClicks.Count);
        Assert.AreEqual(0, clusterClicks);
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == CLUSTER_EXPAND));
    }

    [TestMethod]
    public async Task BitMapShouldSurviveAThrowingOnMarkerDoubleClick()
    {
        // The handler runs inside a [JSInvokable] callback, so letting it throw would come back as
        // an unhandled interop exception - on Blazor Server, a torn-down circuit.
        SetupSuccessfulMount();

        var errors = new List<BitMapInteropErrorArgs>();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.OnMarkerDoubleClick,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<string>(this, (Action<string>)(_ => throw new InvalidOperationException("boom"))));
            parameters.Add(p => p.OnInteropError,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapInteropErrorArgs>(this, e => errors.Add(e)));
        });

        await component.Instance._OnMarkerDoubleClick("a");

        Assert.IsTrue(errors.Any(e => e.Source == BitMapInteropErrorSource.Callback
                                   && e.Context == nameof(BitMap<BitLeafletMapProvider>.OnMarkerDoubleClick)));
    }

    private const string LEAFLET_SET_MARKER_DOUBLE_CLICK = "BitBlazorUI.BitMapLeaflet.setMarkerDoubleClick";

    [TestMethod]
    public void BitMapShouldGiveAMarkersDoubleClickToTheMarkerOnlyWhileOnMarkerDoubleClickHasAHandler()
    {
        // Taking the double-click from the map costs it its OnDoubleClick and its zoom over every marker, so a map that
        // does not listen for the marker's keeps them - and pays no round trip to say so, since a map is built with it off.
        SetupSuccessfulMount();

        RenderComponent<BitMap<BitLeafletMapProvider>>();
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == LEAFLET_SET_MARKER_DOUBLE_CLICK));

        RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.OnMarkerDoubleClick, Microsoft.AspNetCore.Components.EventCallback.Factory.Create<string>(this, _ => { }));
        });
        var calls = Context.JSInterop.Invocations.Where(i => i.Identifier == LEAFLET_SET_MARKER_DOUBLE_CLICK).ToList();
        Assert.AreEqual(1, calls.Count);
        Assert.AreEqual(true, calls[0].Arguments[1]);
    }

    [TestMethod]
    public void BitMapShouldTellTheProviderWhenOnMarkerDoubleClickGainsOrLosesItsHandler()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        component.Render(parameters =>
            parameters.Add(p => p.OnMarkerDoubleClick, Microsoft.AspNetCore.Components.EventCallback.Factory.Create<string>(this, _ => { })));
        // A re-render that changes nothing about it sends nothing.
        component.Render(parameters => parameters.Add(p => p.AriaLabel, "Map"));
        component.Render(parameters =>
            parameters.Add(p => p.OnMarkerDoubleClick, default(Microsoft.AspNetCore.Components.EventCallback<string>)));

        var calls = Context.JSInterop.Invocations.Where(i => i.Identifier == LEAFLET_SET_MARKER_DOUBLE_CLICK).ToList();
        Assert.AreEqual(2, calls.Count);
        Assert.AreEqual(true, calls[0].Arguments[1]);
        Assert.AreEqual(false, calls[1].Arguments[1]);
    }

    [TestMethod]
    public void BitMapShouldTellTheNewProviderAboutOnMarkerDoubleClickAfterAProviderSwap()
    {
        // A swap builds a new map, which starts with a marker's double-click the map's again.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<TestMapProviderA>>(parameters =>
        {
            parameters.Add(p => p.Provider, new TestMapProviderA());
            parameters.Add(p => p.OnMarkerDoubleClick, Microsoft.AspNetCore.Components.EventCallback.Factory.Create<string>(this, _ => { }));
        });

        component.Render(parameters => parameters.Add(p => p.Provider, new TestMapProviderB()));

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.TestProviderA.setMarkerDoubleClick"));
        var calls = Context.JSInterop.Invocations.Where(i => i.Identifier == "BitBlazorUI.TestProviderB.setMarkerDoubleClick").ToList();
        Assert.AreEqual(1, calls.Count);
        Assert.AreEqual(true, calls[0].Arguments[1]);
    }

    // BitMap calls a provider's script through the JsObjectName the provider names (BitMapJsRuntimeExtensions), which
    // nothing resolves before run time - so a built-in provider without the call would only show as an OnInteropError
    // in an app that handles OnMarkerDoubleClick. What the providers do with it is for the E2E suite, which double-clicks
    // their markers.
    [TestMethod,
        DataRow(typeof(BitLeafletMapProvider)),
        DataRow(typeof(BitMapLibreMapProvider)),
        DataRow(typeof(BitMapboxMapProvider)),
        DataRow(typeof(BitOpenLayersMapProvider)),
        DataRow(typeof(BitArcGisMapProvider)),
        DataRow(typeof(BitAzureMapsMapProvider)),
        DataRow(typeof(BitCesiumMapProvider))]
    public void BitMapProvidersShouldTakeTheMarkerDoubleClickSwitch(Type providerType)
    {
        var jsObjectName = ((IBitMapProvider)Activator.CreateInstance(providerType)!).JsObjectName;
        var script = SourceFiles.Read("Bit.BlazorUI.Extras", "Components", "Map", "Providers", $"{jsObjectName}.ts");

        // Without its comments, so that one merely naming the method cannot stand in for it.
        var code = Regex.Replace(script, @"/\*.*?\*/|//[^\n]*", "", RegexOptions.Singleline);
        Assert.IsTrue(Regex.IsMatch(code, $@"\bexport\s+class\s+{jsObjectName}\b"), $"{jsObjectName}.ts does not export {jsObjectName}.");
        Assert.IsTrue(Regex.IsMatch(code, @"\bpublic\s+static\s+setMarkerDoubleClick\s*\(\s*id\s*:\s*string\s*,\s*enabled\s*:\s*boolean\s*\)"),
                      $"{jsObjectName} has no setMarkerDoubleClick(id, enabled).");
    }

    [TestMethod]
    public async Task BitMapShouldNotZoomOnAClusterClickWhenZoomOnClickIsOff()
    {
        // The layer is still asked to resolve the bubble - that is where the member count comes
        // from, and a consumer handling the click themselves still needs it - but it is told not
        // to move the camera.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering { ZoomOnClick = false });
        });

        await component.Instance._OnMarkerClick(CLUSTER_ID);

        var expand = Context.JSInterop.Invocations.Single(i => i.Identifier == CLUSTER_EXPAND);
        Assert.AreEqual(false, expand.Arguments[3]);
    }

    [TestMethod]
    public async Task BitMapShouldAskTheClusterLayerToZoomWhenZoomOnClickIsOn()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering { ZoomOnClick = true, ExpandPaddingPixels = 24 });
        });

        await component.Instance._OnMarkerClick(CLUSTER_ID);

        var expand = Context.JSInterop.Invocations.Single(i => i.Identifier == CLUSTER_EXPAND);
        Assert.AreEqual(24, expand.Arguments[2]);
        Assert.AreEqual(true, expand.Arguments[3]);
        Assert.AreEqual(true, expand.Arguments[4], "Without a reduced-motion preference the zoom into a bubble animates.");
    }

    [TestMethod]
    public async Task BitMapShouldJumpIntoAClusterUnderReducedMotion()
    {
        SetupSuccessfulMount();
        Context.JSInterop.Setup<bool>(CHROME_REDUCED_MOTION).SetResult(true);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering());
        });

        await component.Instance._OnMarkerClick(CLUSTER_ID);

        Assert.AreEqual(false, Context.JSInterop.Invocations.Single(i => i.Identifier == CLUSTER_EXPAND).Arguments[4]);
    }

    [TestMethod]
    public async Task BitMapShouldReportTheClusterCountEvenWhenItDoesNotZoom()
    {
        // The count is what the callback is for. Losing it because the consumer turned the zoom
        // off would leave them with an id and nothing to do with it.
        SetupSuccessfulMount();

        Context.JSInterop.Setup<int>(CLUSTER_EXPAND, _ => true).SetResult(7);

        BitMapClusterClickArgs? clicked = null;
        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering { ZoomOnClick = false });
            parameters.Add(p => p.OnClusterClick, Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapClusterClickArgs>(this, a => clicked = a));
        });

        await component.Instance._OnMarkerClick(CLUSTER_ID);

        Assert.IsNotNull(clicked);
        Assert.AreEqual(CLUSTER_ID, clicked.ClusterId);
        Assert.AreEqual(7, clicked.Count);
    }

    [TestMethod]
    public async Task BitMapShouldRecomputeClustersWhenTheViewSettles()
    {
        // Clusters are grouped in screen space, so they are only correct for the zoom they were
        // computed at.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering());
        });

        await component.Instance._OnViewChanged(ViewPayload(10, 20, 8));

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == CLUSTER_RENDER));
    }

    [TestMethod]
    public async Task BitMapShouldNotRecomputeClustersWhenClusteringIsOff()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance._OnViewChanged(ViewPayload(10, 20, 8));

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == CLUSTER_RENDER));
    }

    [TestMethod]
    public void BitMapShouldHandTheMarkersBackToTheProviderWhenClusteringIsTurnedOff()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering());
        });

        component.Render(parameters => parameters.Add<BitMapClustering?>(p => p.Clustering, null));

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == CLUSTER_DISABLE));
    }

    [TestMethod]
    public void BitMapShouldRepointTheClusteringLayerAfterAProviderSwap()
    {
        // The clustering layer renders through a named JS object, so a swap to a different backend
        // has to re-point it - otherwise it keeps syncing markers into the disposed one.
        Context.JSInterop.Setup<bool>(CHROME_HAS_WEBGL, _ => true).SetResult(true);
        Context.JSInterop.Setup<bool>(CHROME_REDUCED_MOTION).SetResult(false);

        var component = RenderComponent<BitMap<TestMapProviderA>>(parameters =>
        {
            parameters.Add(p => p.Provider, new TestMapProviderA());
            parameters.Add(p => p.Clustering, new BitMapClustering());
        });

        component.Render(parameters => parameters.Add(p => p.Provider, new TestMapProviderB()));

        var configures = Context.JSInterop.Invocations.Where(i => i.Identifier == CLUSTER_CONFIGURE).ToList();
        Assert.AreEqual(2, configures.Count);
        Assert.AreEqual("TestProviderA", configures[0].Arguments[1]);
        Assert.AreEqual("TestProviderB", configures[1].Arguments[1]);
    }

    [TestMethod]
    public async Task BitMapShouldReleaseTheClusteringLayerOnDisposal()
    {
        // The layer holds the whole marker set, so leaving it behind leaks it for the lifetime of
        // the page. Teardown discards it rather than disabling it: disable hands the full
        // unclustered set back to a provider that is about to be destroyed.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering());
        });

        await component.Instance.DisposeAsync();

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == CLUSTER_DISCARD));
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == CLUSTER_DISABLE));
    }

    [TestMethod]
    public async Task BitMapShouldHideAndRestoreAVectorLayerWithoutLosingIt()
    {
        // Hiding keeps the definition, so showing again costs no re-declaration - and unlike a
        // zero opacity, a hidden layer stops hit-testing rather than swallowing clicks.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        await component.Instance.AddPolyline("route", [new(0, 0), new(1, 1)]);

        Assert.IsTrue(component.Instance.IsLayerVisible("route"));

        await component.Instance.SetLayerVisible("route", false);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == REMOVE_LAYER));
        Assert.IsFalse(component.Instance.IsLayerVisible("route"));
        CollectionAssert.Contains(component.Instance.LayerIds.ToArray(), "route",
            "A hidden layer is still part of the map's definition");

        var addsBefore = Context.JSInterop.Invocations.Count(i => i.Identifier == ADD_POLYLINE);
        await component.Instance.SetLayerVisible("route", true);

        Assert.AreEqual(addsBefore + 1, Context.JSInterop.Invocations.Count(i => i.Identifier == ADD_POLYLINE));
        Assert.IsTrue(component.Instance.IsLayerVisible("route"));
    }

    [TestMethod]
    public async Task BitMapShouldIgnoreARedundantVisibilityChange()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        await component.Instance.AddPolyline("route", [new(0, 0), new(1, 1)]);

        await component.Instance.SetLayerVisible("route", true);

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == REMOVE_LAYER));
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == ADD_POLYLINE),
            "Showing an already-visible layer must not redraw it");
    }

    [TestMethod]
    public async Task BitMapShouldRestyleALayerWithoutRestatingItsGeometry()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        await component.Instance.AddPolyline("route", [new(0, 0), new(1, 1)]);

        await component.Instance.SetLayerStyle("route", new BitMapVectorPathStyle { Color = "#ff0000", Weight = 8 });

        var calls = Context.JSInterop.Invocations.Where(i => i.Identifier == ADD_POLYLINE).ToList();
        Assert.AreEqual(2, calls.Count);

        var path = (object[])calls[^1].Arguments[2]!;
        Assert.AreEqual(2, path.Length, "The geometry has to survive a restyle");

        var style = (Dictionary<string, object?>)calls[^1].Arguments[3]!;
        Assert.AreEqual("#ff0000", style["color"]);
        Assert.AreEqual(8d, style["weight"]);
    }

    [TestMethod]
    public async Task BitMapShouldNotDrawARestyledLayerThatIsHidden()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        await component.Instance.AddPolyline("route", [new(0, 0), new(1, 1)]);
        await component.Instance.SetLayerVisible("route", false);

        var before = Context.JSInterop.Invocations.Count(i => i.Identifier == ADD_POLYLINE);
        await component.Instance.SetLayerStyle("route", new BitMapVectorPathStyle { Color = "#00ff00" });

        Assert.AreEqual(before, Context.JSInterop.Invocations.Count(i => i.Identifier == ADD_POLYLINE),
            "A hidden layer keeps the new style for when it is shown, but is not drawn now");

        // ...and the style it was given while hidden is the one it comes back with.
        await component.Instance.SetLayerVisible("route", true);
        var style = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Last(i => i.Identifier == ADD_POLYLINE).Arguments[3]!;
        Assert.AreEqual("#00ff00", style["color"]);
    }

    [TestMethod]
    public async Task BitMapShouldRejectVisibilityAndStyleChangesForAnUnknownLayer()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        var invocations = Context.JSInterop.Invocations.Count;

        await component.Instance.SetLayerVisible("nope", false);
        await component.Instance.SetLayerStyle("nope", null);

        Assert.AreEqual(invocations, Context.JSInterop.Invocations.Count);
        Assert.IsFalse(component.Instance.IsLayerVisible("nope"));
        Assert.IsEmpty(component.Instance.LayerIds);
    }

    [TestMethod]
    public void BitMapShouldNotReplayAHiddenLayerOnAProviderSwap()
    {
        // Replaying a hidden layer visible would silently undo the caller's choice.
        Context.JSInterop.Setup<bool>(CHROME_HAS_WEBGL, _ => true).SetResult(true);
        Context.JSInterop.Setup<bool>(CHROME_REDUCED_MOTION).SetResult(false);

        var component = RenderComponent<BitMap<TestMapProviderA>>(parameters =>
        {
            parameters.Add(p => p.Provider, new TestMapProviderA());
            parameters.Add(p => p.ReplayStateOnProviderSwap, true);
        });

        component.Instance.AddPolyline("visible", [new(0, 0), new(1, 1)]).GetAwaiter().GetResult();
        component.Instance.AddPolyline("hidden", [new(2, 2), new(3, 3)]).GetAwaiter().GetResult();
        component.Instance.SetLayerVisible("hidden", false).GetAwaiter().GetResult();

        component.Render(parameters => parameters.Add(p => p.Provider, new TestMapProviderB()));

        var replayed = Context.JSInterop.Invocations
            .Where(i => i.Identifier == "BitBlazorUI.TestProviderB.addPolyline")
            .Select(i => (string)i.Arguments[1]!)
            .ToList();

        CollectionAssert.AreEqual(new[] { "visible" }, replayed);
    }

    [TestMethod]
    public async Task BitMapShouldHideAndRestoreATileOverlay()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        await component.Instance.AddTileOverlay(new BitMapTileOverlay
        {
            Id = "labels",
            UrlTemplate = "https://example.com/{z}/{x}/{y}.png",
        });

        await component.Instance.SetTileOverlayVisible("labels", false);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == REMOVE_TILE_OVERLAY));
        Assert.IsFalse(component.Instance.IsTileOverlayVisible("labels"));

        await component.Instance.SetTileOverlayVisible("labels", true);
        Assert.AreEqual(2, Context.JSInterop.Invocations.Count(i => i.Identifier == ADD_TILE_OVERLAY));
        Assert.IsTrue(component.Instance.IsTileOverlayVisible("labels"));
    }

    [TestMethod]
    public async Task BitMapShouldChangeATileOverlaysOpacity()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        await component.Instance.AddTileOverlay(new BitMapTileOverlay
        {
            Id = "radar",
            UrlTemplate = "https://example.com/{z}/{x}/{y}.png",
        });

        await component.Instance.SetTileOverlayOpacity("radar", 0.35);

        var payload = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Last(i => i.Identifier == ADD_TILE_OVERLAY).Arguments[1]!;
        Assert.AreEqual(0.35, payload["opacity"]);
    }

    [TestMethod]
    public async Task BitMapShouldSendTheTileOverlaysZoomWindowAndSubdomains()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        await component.Instance.AddTileOverlay(new BitMapTileOverlay
        {
            Id = "radar",
            UrlTemplate = "https://{s}.example.com/{z}/{x}/{y}.png",
            MinZoom = 4,
            MaxZoom = 12,
            Subdomains = "abcd",
        });

        var payload = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Single(i => i.Identifier == ADD_TILE_OVERLAY).Arguments[1]!;
        Assert.AreEqual(4, payload["minZoom"]);
        Assert.AreEqual(12, payload["maxZoom"]);
        Assert.AreEqual("abcd", payload["subdomains"]);
    }

    [TestMethod]
    public void BitMapTileOverlayShouldRejectAnInvertedZoomWindow()
    {
        var overlay = new BitMapTileOverlay
        {
            Id = "x",
            UrlTemplate = "https://example.com/{z}/{x}/{y}.png",
            MinZoom = 12,
            MaxZoom = 4,
        };

        Assert.Throws<ArgumentException>(overlay.Validate);
    }

    [TestMethod]
    public void BitMapTileOverlayShouldRejectAnEmptySubdomainListWhenTheUrlNeedsOne()
    {
        // A {s} placeholder with nothing to substitute produces a URL that 404s on every tile.
        var overlay = new BitMapTileOverlay
        {
            Id = "x",
            UrlTemplate = "https://{s}.example.com/{z}/{x}/{y}.png",
            Subdomains = "   ",
        };

        Assert.Throws<ArgumentException>(overlay.Validate);
    }

    [TestMethod]
    public async Task BitMapShouldRequestFullscreenOnItsOwnContainer()
    {
        SetupSuccessfulMount();
        Context.JSInterop.Setup<bool>(REQUEST_FULLSCREEN, _ => true).SetResult(true);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        Assert.IsTrue(await component.Instance.RequestFullscreen());
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == REQUEST_FULLSCREEN));
    }

    [TestMethod]
    public async Task BitMapShouldTrackFullscreenChangesTheUserMakesThemselves()
    {
        // Escape and the browser's own control never go through our API, so the state has to come
        // from the fullscreenchange event rather than from what we asked for.
        SetupSuccessfulMount();

        var reported = new List<bool>();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.OnFullscreenChanged,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<bool>(this, v => reported.Add(v)));
        });

        Assert.IsFalse(component.Instance.IsFullscreen);

        await component.Instance._OnFullscreenChanged(true);
        Assert.IsTrue(component.Instance.IsFullscreen);

        await component.Instance._OnFullscreenChanged(false);
        Assert.IsFalse(component.Instance.IsFullscreen);

        CollectionAssert.AreEqual(new[] { true, false }, reported);
    }

    [TestMethod]
    public async Task BitMapShouldRenderATextAlternativeForItsMarkers()
    {
        // A map is a picture: its markers are drawn, not written, so no amount of labelling the
        // canvas makes them reachable. The table is the non-visual equivalent.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerListMode, BitMapMarkerListMode.Visible);
            parameters.Add(p => p.MarkerListCaption, "Our offices");
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "kyiv", Position = new(50.45, 30.52), Alt = "Kyiv office" });
        await component.Instance.AddMarker(new BitMapMarker { Id = "lviv", Position = new(49.84, 24.03), Alt = "Lviv office" });

        Assert.AreEqual("Our offices", component.Find(".bit-map-marker-table caption").TextContent.Trim());

        var rows = component.FindAll(".bit-map-marker-table tbody tr");
        Assert.AreEqual(2, rows.Count);
        StringAssert.Contains(rows[0].TextContent, "Kyiv office");
        // The component formats coordinates in the current culture, so the expectation has to too.
        StringAssert.Contains(rows[0].TextContent, 50.45.ToString("F5"));
        StringAssert.Contains(rows[1].TextContent, "Lviv office");
    }

    [TestMethod]
    public void BitMapShouldNotRenderTheMarkerListByDefault()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        Assert.AreEqual(0, component.FindAll(".bit-map-marker-list").Count);
    }

    [TestMethod]
    public async Task BitMapShouldHideTheMarkerListVisuallyInScreenReaderOnlyMode()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerListMode, BitMapMarkerListMode.ScreenReaderOnly);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });

        var list = component.Find(".bit-map-marker-list");
        // bit-map-help clips it out of sight while leaving it in the accessibility tree - unlike
        // display:none, which would remove it from both.
        StringAssert.Contains(list.GetAttribute("class"), "bit-map-help");
        Assert.IsNull(list.GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public async Task BitMapShouldNameEachMarkerListRowByWhatTheMarkerIsCalled()
    {
        // Falling back to the id would announce a database key; the button label has to name the
        // place, and has to differ per row or the buttons are indistinguishable out of context.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerListMode, BitMapMarkerListMode.Visible);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a1", Position = new(0, 0), Alt = "Alt name" });
        await component.Instance.AddMarker(new BitMapMarker { Id = "b2", Position = new(1, 1), Title = "Title name" });
        await component.Instance.AddMarker(new BitMapMarker { Id = "c3", Position = new(2, 2), PopupText = "Popup name" });
        await component.Instance.AddMarker(new BitMapMarker { Id = "d4", Position = new(3, 3) });

        var names = component.FindAll(".bit-map-marker-table tbody th").Select(e => e.TextContent.Trim()).ToArray();
        CollectionAssert.AreEqual(new[] { "Alt name", "Title name", "Popup name", "d4" }, names);

        var actionLabel = component.FindAll(".bit-map-marker-table-action")[0].GetAttribute("aria-label");
        StringAssert.Contains(actionLabel, "Alt name");
    }

    [TestMethod]
    public async Task BitMapShouldBringAMarkerIntoViewFromItsListRow()
    {
        SetupSuccessfulMount();

        var clicked = new List<string>();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerListMode, BitMapMarkerListMode.Visible);
            parameters.Add(p => p.MarkerListZoom, 14d);
            parameters.Add(p => p.OnMarkerClick,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<string>(this, id => clicked.Add(id)));
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "kyiv", Position = new(50.45, 30.52), Alt = "Kyiv" });

        component.Find(".bit-map-marker-table-action").Click();

        var setView = Context.JSInterop.Invocations.Single(i => i.Identifier == SET_VIEW);
        Assert.AreEqual(50.45, setView.Arguments[1]);
        Assert.AreEqual(14d, setView.Arguments[3]);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.BitMapLeaflet.openMarkerPopup"));
        // A keyboard user reaching the marker through the list gets the same event a mouse user
        // gets by clicking the pin.
        CollectionAssert.AreEqual(new[] { "kyiv" }, clicked);
    }

    [TestMethod]
    public async Task BitMapShouldKeepTheMarkerListInStepWithImperativeChanges()
    {
        // Imperative calls mutate the snapshot without touching a parameter, so nothing else would
        // tell Blazor the table is stale.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerListMode, BitMapMarkerListMode.Visible);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance.AddMarker(new BitMapMarker { Id = "b", Position = new(1, 1) });
        Assert.AreEqual(2, component.FindAll(".bit-map-marker-table tbody tr").Count);

        await component.Instance.RemoveMarker("a");
        Assert.AreEqual(1, component.FindAll(".bit-map-marker-table tbody tr").Count);

        await component.Instance.ClearMarkers();
        Assert.AreEqual(0, component.FindAll(".bit-map-marker-table tbody tr").Count);
    }

    [TestMethod]
    public async Task BitMapShouldRenderACustomMarkerListTemplate()
    {
        SetupSuccessfulMount();

        Microsoft.AspNetCore.Components.RenderFragment<IReadOnlyList<BitMapMarker>> template = markers => builder =>
        {
            builder.OpenElement(0, "ul");
            builder.AddAttribute(1, "class", "custom-list");
            foreach (var marker in markers)
            {
                builder.OpenElement(2, "li");
                builder.AddContent(3, marker.Id);
                builder.CloseElement();
            }
            builder.CloseElement();
        };

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerListMode, BitMapMarkerListMode.Visible);
            parameters.Add(p => p.MarkerListTemplate, template);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "only", Position = new(0, 0) });

        Assert.AreEqual(0, component.FindAll(".bit-map-marker-table").Count);
        Assert.AreEqual("only", component.Find(".custom-list li").TextContent.Trim());
    }

    [TestMethod]
    public void BitMapShouldForwardProviderAdditionalOptionsToTheLibrary()
    {
        // No wrapper models every option of seven libraries; without an escape hatch the only
        // remedy for a missing one is a new release.
        SetupSuccessfulMount();

        var provider = new BitLeafletMapProvider();
        provider.AdditionalOptions["zoomAnimation"] = false;
        provider.AdditionalOptions["wheelPxPerZoomLevel"] = 120;

        RenderComponent<BitMap<BitLeafletMapProvider>>(parameters => parameters.Add(p => p.Provider, provider));

        var options = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Single(i => i.Identifier == INIT).Arguments[4]!;
        var additional = (Dictionary<string, object?>)options["additionalOptions"]!;

        Assert.AreEqual(false, additional["zoomAnimation"]);
        Assert.AreEqual(120, additional["wheelPxPerZoomLevel"]);
    }

    [TestMethod]
    public void BitMapShouldOmitAdditionalOptionsWhenNoneWereGiven()
    {
        SetupSuccessfulMount();

        RenderComponent<BitMap<BitLeafletMapProvider>>();

        var options = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Single(i => i.Identifier == INIT).Arguments[4]!;
        Assert.IsFalse(options.ContainsKey("additionalOptions"));
    }

    [TestMethod]
    public async Task BitMapShouldTreatReAddingAHiddenLayerAsShowingIt()
    {
        // Adding under an id that was hidden draws it, so the hidden flag has to go with it -
        // otherwise IsLayerVisible reports false for a layer that is plainly on screen, and a
        // later provider swap would skip replaying it.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        await component.Instance.AddPolyline("route", [new(0, 0), new(1, 1)]);
        await component.Instance.SetLayerVisible("route", false);
        Assert.IsFalse(component.Instance.IsLayerVisible("route"));

        await component.Instance.AddPolyline("route", [new(2, 2), new(3, 3)]);

        Assert.IsTrue(component.Instance.IsLayerVisible("route"));
    }

    [TestMethod]
    public async Task BitMapShouldTreatReAddingAHiddenTileOverlayAsShowingIt()
    {
        SetupSuccessfulMount();

        var overlay = new BitMapTileOverlay { Id = "labels", UrlTemplate = "https://example.com/{z}/{x}/{y}.png" };

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        await component.Instance.AddTileOverlay(overlay);
        await component.Instance.SetTileOverlayVisible("labels", false);
        Assert.IsFalse(component.Instance.IsTileOverlayVisible("labels"));

        await component.Instance.AddTileOverlay(overlay);

        Assert.IsTrue(component.Instance.IsTileOverlayVisible("labels"));
    }

    [TestMethod]
    public async Task BitMapSetZoomShouldReuseTheLastReportedCentreRatherThanReadingItBack()
    {
        // Reading the centre back over interop would double the cost of a single camera command.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        await component.Instance._OnViewChanged(ViewPayload(12, 34, 5));

        var getViewsBefore = Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.BitMapLeaflet.getView");

        await component.Instance.SetZoom(9);

        Assert.AreEqual(getViewsBefore, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.BitMapLeaflet.getView"));
        var call = Context.JSInterop.Invocations.Single(i => i.Identifier == SET_VIEW);
        Assert.AreEqual(12d, call.Arguments[1]);
        Assert.AreEqual(34d, call.Arguments[2]);
        Assert.AreEqual(9d, call.Arguments[3]);
    }

    [TestMethod]
    public async Task BitMapShouldSurviveAThrowingViewAnnouncementFormatter()
    {
        // The formatter runs inside a [JSInvokable] callback, so letting it throw would come back
        // as an unhandled interop exception - on Blazor Server, a torn-down circuit.
        SetupSuccessfulMount();

        var errors = new List<BitMapInteropErrorArgs>();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.AnnounceViewChanges, true);
            parameters.Add<Func<BitMapViewState, string>?>(p => p.ViewAnnouncementFormatter,
                _ => throw new InvalidOperationException("boom"));
            parameters.Add(p => p.OnInteropError,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapInteropErrorArgs>(this, e => errors.Add(e)));
        });

        await component.Instance._OnViewChanged(ViewPayload(12, 34, 5));

        Assert.IsTrue(errors.Any(e => e.Source == BitMapInteropErrorSource.Callback
                                   && e.Context == nameof(BitMap<BitLeafletMapProvider>.ViewAnnouncementFormatter)));
        // The built-in wording stands in, so the move is still announced.
        StringAssert.Contains(component.Find(".bit-map-live").TextContent, "zoom level 5");
    }

    [TestMethod]
    public async Task BitMapShouldReportARightClickWithItsCoordinate()
    {
        SetupSuccessfulMount();

        var positions = new List<BitMapLatLng>();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.OnContextMenu,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapLatLng>(this, p => positions.Add(p)));
        });

        await component.Instance._OnContextMenu(
            JsonSerializer.Deserialize<JsonElement>("""{"lat":51.5,"lng":-0.12}"""));

        Assert.AreEqual(1, positions.Count);
        Assert.AreEqual(51.5, positions[0].Latitude);
        Assert.AreEqual(-0.12, positions[0].Longitude);
    }

    [TestMethod]
    public void BitMapShouldLeaveTheBrowserContextMenuAloneByDefault()
    {
        // Suppressing it costs the user "open in new tab", "copy image" and their assistive-tech
        // equivalents, so it is opt-in rather than a side effect of handling the event.
        SetupSuccessfulMount();

        RenderComponent<BitMap<BitLeafletMapProvider>>();

        var options = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Single(i => i.Identifier == INIT).Arguments[4]!;
        Assert.AreEqual(false, options["suppressBrowserContextMenu"]);
    }

    [TestMethod]
    public void BitMapShouldForwardTheContextMenuSuppressionOption()
    {
        SetupSuccessfulMount();

        RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Provider, new BitLeafletMapProvider { SuppressBrowserContextMenu = true });
        });

        var options = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Single(i => i.Identifier == INIT).Arguments[4]!;
        Assert.AreEqual(true, options["suppressBrowserContextMenu"]);
    }

    [TestMethod]
    public async Task BitMapShouldSendTooltipFieldsWithEachMarker()
    {
        // Tooltips are rendered by five of the seven providers, so the payload carries them
        // unconditionally and each backend decides what it can do with them.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddMarker(new BitMapMarker
        {
            Id = "a",
            Position = new(0, 0),
            TooltipText = "Plain text",
            TooltipPermanent = true,
            TooltipPlacement = BitPlacement.Right,
        });

        var payload = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Single(i => i.Identifier == ADD_MARKER).Arguments[2]!;

        Assert.AreEqual("Plain text", payload["tooltipText"]);
        Assert.AreEqual(true, payload["tooltipPermanent"]);
        Assert.AreEqual("right", payload["tooltipDirection"]);
    }

    [TestMethod]
    public async Task BitMapShouldKeepMarkupAndPlainTextTooltipsApart()
    {
        // The two travel in separate fields on purpose: the providers write text through
        // textContent and markup through innerHTML, so collapsing them would silently turn
        // user-supplied text into an injection point.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddMarker(new BitMapMarker
        {
            Id = "a",
            Position = new(0, 0),
            TooltipHtml = (Microsoft.AspNetCore.Components.MarkupString)"<b>Bold</b>",
            TooltipText = "<script>alert(1)</script>",
        });

        var payload = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Single(i => i.Identifier == ADD_MARKER).Arguments[2]!;

        Assert.AreEqual("<b>Bold</b>", payload["tooltipHtml"]);
        Assert.AreEqual("<script>alert(1)</script>", payload["tooltipText"]);
    }

    [TestMethod]
    public async Task BitMapShouldOpenABlazorRenderedPopupWhenAMarkerIsClicked()
    {
        // The popup's content is ordinary Blazor markup, which is the whole point: Blazor escapes
        // what it renders, so a popup built from user data cannot become an injection point the
        // way an HTML string can.
        SetupSuccessfulMount();

        Microsoft.AspNetCore.Components.RenderFragment<BitMapMarker> template = marker => builder =>
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "class", "popup-name");
            builder.AddContent(2, marker.Alt);
            builder.CloseElement();
        };

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, template);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "kyiv", Position = new(50.45, 30.52), Alt = "Kyiv <b>office</b>" });

        Assert.AreEqual(0, component.FindAll(".bit-map-popup").Count);

        await component.Instance._OnMarkerClick("kyiv");

        Assert.AreEqual(1, component.FindAll(".bit-map-popup").Count);
        // Rendered as text, not markup: the angle brackets survive as characters.
        Assert.AreEqual("Kyiv <b>office</b>", component.Find(".popup-name").TextContent);
        Assert.AreEqual("kyiv", component.Instance.OpenPopupMarker?.Id);

        var anchor = Context.JSInterop.Invocations.Single(i => i.Identifier == TRACK_ANCHOR);
        Assert.AreEqual(50.45, anchor.Arguments[2]);
        Assert.AreEqual(30.52, anchor.Arguments[3]);
    }

    [TestMethod]
    public async Task BitMapShouldNotOpenAPopupWithoutATemplate()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });

        await component.Instance._OnMarkerClick("a");

        Assert.AreEqual(0, component.FindAll(".bit-map-popup").Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == TRACK_ANCHOR));
    }

    [TestMethod]
    public async Task BitMapShouldCloseThePopupWhenTheMapIsClicked()
    {
        SetupSuccessfulMount();

        var closed = 0;

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
            parameters.Add(p => p.OnPopupClosed,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, () => closed++));
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance._OnMarkerClick("a");
        Assert.AreEqual(1, component.FindAll(".bit-map-popup").Count);

        await component.Instance._OnClick(JsonSerializer.Deserialize<JsonElement>("""{"lat":1,"lng":1}"""));

        Assert.AreEqual(0, component.FindAll(".bit-map-popup").Count);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == UNTRACK_ANCHOR));
        Assert.AreEqual(1, closed);
    }

    [TestMethod]
    public async Task BitMapPopupShouldClaimTheEscapeThatClosesIt()
    {
        // The popup is a dialog of its own: the Escape that closes it is claimed on it, so a dialog the map sits in
        // stays open for the next press.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance._OnMarkerClick("a");

        Assert.AreEqual("claim", component.Find(".bit-map-popup").GetAttribute("data-bit-esc"));

        component.Find(".bit-map-popup").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

        Assert.IsNull(component.Instance.OpenPopupMarker);
        Assert.AreEqual(0, component.FindAll(".bit-map-popup").Count);
        Assert.AreEqual(0, component.FindAll("[data-bit-esc]").Count, "with the popup closed nothing in the map claims the key");
    }

    [TestMethod]
    public async Task BitMapPopupShouldStayOpenOnAModifiedEscape()
    {
        // Only the plain key is claimed, so only the plain key acts: one with a modifier is the surrounding surface's.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance._OnMarkerClick("a");

        component.Find(".bit-map-popup").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape", CtrlKey = true });

        Assert.AreEqual("a", component.Instance.OpenPopupMarker?.Id);
        Assert.AreEqual(1, component.FindAll(".bit-map-popup").Count);
    }

    [TestMethod]
    public async Task BitMapShouldCloseThePopupWhenItsMarkerIsRemoved()
    {
        // A popup for a marker that is no longer on the map would hang in space.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance._OnMarkerClick("a");

        await component.Instance.RemoveMarker("a");

        Assert.IsNull(component.Instance.OpenPopupMarker);
        Assert.AreEqual(0, component.FindAll(".bit-map-popup").Count);
    }

    [TestMethod]
    public async Task BitMapShouldCloseThePopupWhenSyncMarkersDropsItsMarker()
    {
        // SyncMarkers replaces the whole set in one call, which is exactly the case where the
        // marker a popup belongs to is most likely to disappear.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance._OnMarkerClick("a");
        Assert.IsNotNull(component.Instance.OpenPopupMarker);

        await component.Instance.SyncMarkers([new BitMapMarker { Id = "b", Position = new(1, 1) }]);

        Assert.IsNull(component.Instance.OpenPopupMarker);
        Assert.AreEqual(0, component.FindAll(".bit-map-popup").Count);
    }

    [TestMethod]
    public async Task BitMapShouldReAnchorAnOpenPopupWhenSyncMarkersMovesItsMarker()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance._OnMarkerClick("a");
        var anchorsBefore = Context.JSInterop.Invocations.Count(i => i.Identifier == TRACK_ANCHOR);

        await component.Instance.SyncMarkers([new BitMapMarker { Id = "a", Position = new(10, 20) }]);

        var anchors = Context.JSInterop.Invocations.Where(i => i.Identifier == TRACK_ANCHOR).ToList();
        Assert.AreEqual(anchorsBefore + 1, anchors.Count);
        Assert.AreEqual(10d, anchors[^1].Arguments[2]);
        Assert.AreEqual(20d, anchors[^1].Arguments[3]);
    }

    [TestMethod]
    public void BitMapShouldReAnchorAnOpenPopupWhenItsMarkerMoves()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
            parameters.Add(p => p.Markers, [new BitMapMarker { Id = "a", Position = new(0, 0) }]);
        });

        component.Instance._OnMarkerClick("a").GetAwaiter().GetResult();
        var anchorsBefore = Context.JSInterop.Invocations.Count(i => i.Identifier == TRACK_ANCHOR);

        component.Render(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
            parameters.Add(p => p.Markers, [new BitMapMarker { Id = "a", Position = new(10, 20) }]);
        });

        var anchors = Context.JSInterop.Invocations.Where(i => i.Identifier == TRACK_ANCHOR).ToList();
        Assert.AreEqual(anchorsBefore + 1, anchors.Count, "The popup has to follow its marker");
        Assert.AreEqual(10d, anchors[^1].Arguments[2]);
        Assert.AreEqual(20d, anchors[^1].Arguments[3]);
        Assert.AreEqual(false, anchors[^1].Arguments[4], "Auto-pan is spent as the popup opens, not re-armed by every move");
    }

    [TestMethod]
    public void BitMapShouldCloseThePopupWhenItsMarkerLeavesTheBoundCollection()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "a", Position = new(0, 0) },
                new BitMapMarker { Id = "b", Position = new(1, 1) },
                new BitMapMarker { Id = "c", Position = new(2, 2) },
            ]);
        });

        component.Instance._OnMarkerClick("a").GetAwaiter().GetResult();
        Assert.IsNotNull(component.Instance.OpenPopupMarker);

        component.Render(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "b", Position = new(1, 1) },
                new BitMapMarker { Id = "c", Position = new(2, 2) },
            ]);
        });

        Assert.IsNull(component.Instance.OpenPopupMarker);
    }

    [TestMethod]
    public async Task BitMapPopupShouldBeADialogWithACloseButtonAndAnAccessibleName()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
            parameters.Add(p => p.PopupCloseLabel, "Dismiss");
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0), Alt = "Kyiv office" });
        await component.Instance._OnMarkerClick("a");

        var popup = component.Find(".bit-map-popup");
        Assert.AreEqual("dialog", popup.GetAttribute("role"));
        // Named after the place rather than "popup", so a screen reader announces which one opened.
        Assert.AreEqual("Kyiv office", popup.GetAttribute("aria-label"));

        var close = component.Find(".bit-map-popup-close");
        Assert.AreEqual("Dismiss", close.GetAttribute("aria-label"));

        close.Click();
        Assert.AreEqual(0, component.FindAll(".bit-map-popup").Count);
    }

    [TestMethod]
    public async Task BitMapPopupShouldCloseOnEscape()
    {
        // WCAG 2.1.2: a popup you can open with the keyboard has to be closable with it.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance._OnMarkerClick("a");

        component.Find(".bit-map-popup").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual(0, component.FindAll(".bit-map-popup").Count);
    }

    [TestMethod]
    public async Task BitMapMarkerListShouldOpenTheTemplatePopupWhenOneIsConfigured()
    {
        // A row in the list should reach the same popup a click on the pin reaches - the
        // provider's own popup would be a different, emptier thing.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerListMode, BitMapMarkerListMode.Visible);
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(1, 2), Alt = "Somewhere" });

        component.Find(".bit-map-marker-table-action").Click();

        Assert.AreEqual("a", component.Instance.OpenPopupMarker?.Id);
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.BitMapLeaflet.openMarkerPopup"),
            "With a template configured the provider's own popup is not the one to open");
    }

    [TestMethod]
    public async Task BitMapMarkerListShouldFallBackToTheProviderPopupWithoutATemplate()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerListMode, BitMapMarkerListMode.Visible);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(1, 2) });

        component.Find(".bit-map-marker-table-action").Click();

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.BitMapLeaflet.openMarkerPopup"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public async Task BitMapCloseMarkerPopupShouldReportWhetherAPopupWasOpen(bool wasOpen)
    {
        SetupSuccessfulMount();
        Context.JSInterop.Setup<bool>("BitBlazorUI.BitMapLeaflet.closeMarkerPopup", _ => true).SetResult(wasOpen);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        var closed = await component.Instance.CloseMarkerPopup();

        Assert.AreEqual(wasOpen, closed);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.BitMapLeaflet.closeMarkerPopup"));
    }

    [TestMethod]
    public async Task BitMapCloseMarkerPopupShouldReportAFailingProviderAsNothingClosed()
    {
        SetupSuccessfulMount();
        Context.JSInterop.Setup<bool>("BitBlazorUI.BitMapLeaflet.closeMarkerPopup", _ => true).SetException(new Microsoft.JSInterop.JSException("boom"));

        var errors = new List<BitMapInteropErrorArgs>();
        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.OnInteropError,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapInteropErrorArgs>(this, e => errors.Add(e)));
        });

        Assert.IsFalse(await component.Instance.CloseMarkerPopup());
        Assert.AreEqual(nameof(BitMap<BitLeafletMapProvider>.CloseMarkerPopup), errors.Single().Context);
    }

    // A screen reader entering the region while the map is being built waits for it rather than reading a half-built one.
    [TestMethod]
    public void BitMapShouldMarkTheCanvasBusyOnlyWhileLoading()
    {
        Context.JSInterop.Setup<bool>(CHROME_HAS_WEBGL, _ => true).SetResult(true);
        Context.JSInterop.Setup<bool>(CHROME_REDUCED_MOTION).SetResult(false);
        var init = Context.JSInterop.SetupVoid(INIT, _ => true);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        Assert.AreEqual(BitMapLoadState.Loading, component.Instance.LoadState);
        Assert.AreEqual("true", component.Find(".bit-map-canvas").GetAttribute("aria-busy"));

        init.SetVoidResult();

        // The rest of the mount resumes on the renderer's dispatcher, which sets LoadState a moment before it renders the
        // markup without aria-busy - so the markup is waited for together with the state, not read once the state is seen.
        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(BitMapLoadState.Ready, component.Instance.LoadState);
            Assert.IsFalse(component.Find(".bit-map-canvas").HasAttribute("aria-busy"));
        });
    }

    // ---------------------------------------------------------------- geographic helpers

    [TestMethod]
    public void BitMapLatLngShouldMeasureGreatCircleDistance()
    {
        // London to Paris, which every mapping library agrees is a hair under 344 km.
        var london = new BitMapLatLng(51.5074, -0.1278);
        var paris = new BitMapLatLng(48.8566, 2.3522);

        Assert.AreEqual(343_500, london.DistanceTo(paris), 2_000);
        // Symmetric, and zero against itself.
        Assert.AreEqual(london.DistanceTo(paris), paris.DistanceTo(london), 1e-6);
        Assert.AreEqual(0, london.DistanceTo(london), 1e-9);
    }

    [TestMethod]
    public void BitMapLatLngShouldTravelAlongABearing()
    {
        // One degree of latitude is the radius times one degree in radians, by definition.
        var moved = new BitMapLatLng(0, 0).Offset(BitMapLatLng.EarthRadiusMeters * Math.PI / 180, 0);

        Assert.AreEqual(1, moved.Latitude, 1e-9);
        Assert.AreEqual(0, moved.Longitude, 1e-9);
        // And the trip back measures what it cost.
        Assert.AreEqual(BitMapLatLng.EarthRadiusMeters * Math.PI / 180, new BitMapLatLng(0, 0).DistanceTo(moved), 1e-3);
    }

    [TestMethod]
    public void BitMapLatLngShouldWrapPastTheAntimeridian()
    {
        // Travelling east from just short of 180 lands just past -180, not at an out-of-range
        // longitude the constructor would reject.
        var moved = new BitMapLatLng(0, 179.9).Offset(50_000, 90);

        Assert.IsTrue(moved.Longitude < 0, $"expected a wrapped longitude, got {moved.Longitude}");
        Assert.IsTrue(moved.Longitude > -180);
    }

    [TestMethod]
    public void BitMapLatLngShouldCompareWithATolerance()
    {
        var a = new BitMapLatLng(51.5074, -0.1278);
        var b = new BitMapLatLng(51.50740000001, -0.12780000001);

        Assert.IsFalse(a == b, "an exact comparison should still see two different values");
        Assert.IsTrue(a.IsCloseTo(b, 1e-6));
        Assert.IsFalse(a.IsCloseTo(new BitMapLatLng(51.6, -0.1278), 1e-6));
    }

    [TestMethod]
    public void BitMapLatLngShouldBuildABoxAroundARadius()
    {
        var center = new BitMapLatLng(51.5074, -0.1278);
        var bounds = center.ToBounds(1_000);

        Assert.IsTrue(bounds.Contains(center));
        Assert.IsTrue(bounds.Center.IsCloseTo(center, 1e-6));
        Assert.IsTrue(bounds.Contains(center.Offset(900, 0)));
        Assert.IsFalse(bounds.Contains(center.Offset(2_000, 0)));
    }

    [TestMethod]
    public void BitMapLatLngBoundsShouldExposeItsCornersAndCentre()
    {
        var bounds = new BitMapLatLngBounds(new(0, 0), new(10, 20));

        Assert.AreEqual(new BitMapLatLng(10, 0), bounds.NorthWest);
        Assert.AreEqual(new BitMapLatLng(0, 20), bounds.SouthEast);
        Assert.AreEqual(new BitMapLatLng(5, 10), bounds.Center);
        Assert.AreEqual(10, bounds.LatitudeSpan, 1e-9);
        Assert.AreEqual(20, bounds.LongitudeSpan, 1e-9);
        Assert.IsFalse(bounds.IsPoint);
        Assert.IsFalse(bounds.CrossesAntimeridian);
    }

    [TestMethod]
    public void BitMapLatLngBoundsShouldMeasureABoxThatCrossesTheAntimeridian()
    {
        // 170E to 170W: twenty degrees the short way round, and a centre on the antimeridian
        // itself rather than at Greenwich.
        var bounds = new BitMapLatLngBounds(new(0, 170), new(10, -170));

        Assert.IsTrue(bounds.CrossesAntimeridian);
        Assert.AreEqual(20, bounds.LongitudeSpan, 1e-9);
        Assert.AreEqual(180, Math.Abs(bounds.Center.Longitude), 1e-9);
    }

    [TestMethod]
    public void BitMapLatLngBoundsShouldTestContainment()
    {
        var bounds = new BitMapLatLngBounds(new(0, 0), new(10, 20));

        Assert.IsTrue(bounds.Contains(new BitMapLatLng(5, 10)));
        Assert.IsTrue(bounds.Contains(new BitMapLatLng(0, 0)), "edges count as inside");
        Assert.IsFalse(bounds.Contains(new BitMapLatLng(5, 30)));
        Assert.IsFalse(bounds.Contains(new BitMapLatLng(-1, 10)));

        Assert.IsTrue(bounds.Contains(new BitMapLatLngBounds(new(1, 1), new(9, 19))));
        Assert.IsFalse(bounds.Contains(new BitMapLatLngBounds(new(1, 1), new(9, 21))));
    }

    [TestMethod]
    public void BitMapLatLngBoundsShouldTestContainmentAcrossTheAntimeridian()
    {
        var bounds = new BitMapLatLngBounds(new(0, 170), new(10, -170));

        Assert.IsTrue(bounds.Contains(new BitMapLatLng(5, 175)));
        Assert.IsTrue(bounds.Contains(new BitMapLatLng(5, -175)));
        // The complement - almost the whole globe - is outside, which is the whole point of
        // treating an inverted longitude pair as a crossing rather than an error.
        Assert.IsFalse(bounds.Contains(new BitMapLatLng(5, 0)));

        Assert.IsTrue(bounds.Contains(new BitMapLatLngBounds(new(1, 175), new(9, -175))));
        // Both corners of this one land in the narrow box, but the box between them wraps the
        // long way round the globe - so testing the corners alone would call it contained.
        Assert.IsFalse(bounds.Contains(new BitMapLatLngBounds(new(1, -179), new(9, 179))));
        // A run that starts inside and leaves through the east edge is not contained either.
        Assert.IsFalse(bounds.Contains(new BitMapLatLngBounds(new(1, 175), new(9, -160))));
        Assert.IsTrue(BitMapLatLngBounds.World.Contains(bounds), "everything is inside the world");
    }

    [TestMethod]
    public void BitMapLatLngBoundsShouldTestIntersection()
    {
        var bounds = new BitMapLatLngBounds(new(0, 0), new(10, 10));

        Assert.IsTrue(bounds.Intersects(new BitMapLatLngBounds(new(5, 5), new(15, 15))));
        Assert.IsTrue(bounds.Intersects(new BitMapLatLngBounds(new(-5, -5), new(5, 5))));
        Assert.IsTrue(bounds.Intersects(bounds));
        Assert.IsFalse(bounds.Intersects(new BitMapLatLngBounds(new(20, 20), new(30, 30))));
        Assert.IsFalse(bounds.Intersects(new BitMapLatLngBounds(new(0, 20), new(10, 30))),
            "overlapping latitudes alone are not an intersection");
    }

    [TestMethod]
    public void BitMapLatLngBoundsShouldGrowToIncludeAPoint()
    {
        var bounds = new BitMapLatLngBounds(new(0, 0), new(10, 10));

        var extended = bounds.Extend(new BitMapLatLng(20, -5));
        Assert.AreEqual(new BitMapLatLng(0, -5), extended.SouthWest);
        Assert.AreEqual(new BitMapLatLng(20, 10), extended.NorthEast);

        // A point already inside changes nothing at all.
        Assert.AreEqual(bounds, bounds.Extend(new BitMapLatLng(5, 5)));
    }

    [TestMethod]
    public void BitMapLatLngBoundsShouldKeepItsCrossingWhenExtended()
    {
        // Widening a Pacific box must not flip it into the complementary box that wraps the long
        // way round the globe - which is exactly what a naive min/max would do.
        var bounds = new BitMapLatLngBounds(new(0, 170), new(10, -170));

        var extended = bounds.Extend(new BitMapLatLng(5, 165));

        Assert.IsTrue(extended.CrossesAntimeridian);
        Assert.AreEqual(165, extended.SouthWest.Longitude, 1e-9);
        Assert.AreEqual(-170, extended.NorthEast.Longitude, 1e-9);
        Assert.IsTrue(extended.Contains(new BitMapLatLng(5, 165)));
        Assert.IsFalse(extended.Contains(new BitMapLatLng(5, 0)));
    }

    [TestMethod]
    public void BitMapLatLngBoundsShouldPadItself()
    {
        var padded = new BitMapLatLngBounds(new(0, 0), new(10, 10)).Pad(0.1);

        Assert.AreEqual(-1, padded.SouthWest.Latitude, 1e-9);
        Assert.AreEqual(-1, padded.SouthWest.Longitude, 1e-9);
        Assert.AreEqual(11, padded.NorthEast.Latitude, 1e-9);
        Assert.AreEqual(11, padded.NorthEast.Longitude, 1e-9);

        // Latitudes clamp at the poles rather than throwing on the way out.
        var clamped = new BitMapLatLngBounds(new(-80, 0), new(80, 10)).Pad(1);
        Assert.AreEqual(-90, clamped.SouthWest.Latitude, 1e-9);
        Assert.AreEqual(90, clamped.NorthEast.Latitude, 1e-9);
    }

    [TestMethod]
    public void BitMapLatLngBoundsShouldBeBuiltFromCoordinatesAndMarkers()
    {
        var bounds = BitMapLatLngBounds.FromCoordinates([new(1, 2), new(3, 4), new(-5, 6)]);
        Assert.AreEqual(new BitMapLatLng(-5, 2), bounds.SouthWest);
        Assert.AreEqual(new BitMapLatLng(3, 6), bounds.NorthEast);

        var fromMarkers = BitMapLatLngBounds.FromMarkers([
            new BitMapMarker { Id = "a", Position = new(1, 2) },
            new BitMapMarker { Id = "b", Position = new(3, 4) },
        ]);
        Assert.AreEqual(new BitMapLatLng(1, 2), fromMarkers.SouthWest);
        Assert.AreEqual(new BitMapLatLng(3, 4), fromMarkers.NorthEast);

        Assert.ThrowsExactly<ArgumentException>(() => BitMapLatLngBounds.FromCoordinates([]));
        Assert.ThrowsExactly<ArgumentNullException>(() => BitMapLatLngBounds.FromCoordinates(null!));
    }

    [TestMethod]
    public void BitMapLatLngBoundsShouldExposeTheWholeWorld()
    {
        Assert.IsTrue(BitMapLatLngBounds.World.Contains(new BitMapLatLng(0, 0)));
        Assert.IsTrue(BitMapLatLngBounds.World.Contains(new BitMapLatLng(-90, -180)));
        Assert.IsTrue(BitMapLatLngBounds.World.Contains(new BitMapLatLng(90, 180)));
    }

    // ---------------------------------------------------------------- camera additions

    [TestMethod]
    public async Task BitMapFitBoundsShouldForwardThePaddingAndTheZoomCeiling()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(FIT_BOUNDS);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.FitBounds(new BitMapLatLngBounds(new(0, 0), new(10, 10)), 24, 12);

        var call = Context.JSInterop.Invocations.Single(i => i.Identifier == FIT_BOUNDS);
        Assert.AreEqual(24, call.Arguments[5]);
        Assert.AreEqual(12d, call.Arguments[6]);
    }

    [TestMethod]
    public async Task BitMapFitBoundsToMarkersShouldForwardTheZoomCeiling()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(FIT_BOUNDS_TO_MARKERS);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.FitBoundsToMarkers(16, 9);

        var call = Context.JSInterop.Invocations.Single(i => i.Identifier == FIT_BOUNDS_TO_MARKERS);
        Assert.AreEqual(16, call.Arguments[1]);
        Assert.AreEqual(9d, call.Arguments[2]);
    }

    // A fit is a camera move like any other: under reduced motion it jumps, unless the move is marked essential.
    [TestMethod,
        DataRow(false, false, false, true),
        DataRow(true, false, false, false),
        DataRow(true, true, false, true),
        DataRow(false, false, true, false)]
    public async Task BitMapFitBoundsShouldHonourReducedMotion(bool reduced, bool essential, bool jump, bool animates)
    {
        SetupSuccessfulMount();
        Context.JSInterop.Setup<bool>(CHROME_REDUCED_MOTION).SetResult(reduced);
        Context.JSInterop.SetupVoid(FIT_BOUNDS);
        Context.JSInterop.SetupVoid(FIT_BOUNDS_TO_MARKERS);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.FitBounds(new BitMapLatLngBounds(new(0, 0), new(10, 10)), animate: jump is false, essential: essential);
        await component.Instance.FitBoundsToMarkers(animate: jump is false, essential: essential);

        Assert.AreEqual(animates, Context.JSInterop.Invocations.Single(i => i.Identifier == FIT_BOUNDS).Arguments[7]);
        Assert.AreEqual(animates, Context.JSInterop.Invocations.Single(i => i.Identifier == FIT_BOUNDS_TO_MARKERS).Arguments[3]);
    }

    [TestMethod]
    public async Task BitMapFitBoundsShouldRejectAnOutOfRangeZoomCeiling()
    {
        SetupSuccessfulMount();
        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.FitBounds(BitMapLatLngBounds.World, 0, 99);

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == FIT_BOUNDS));
    }

    [TestMethod]
    public async Task BitMapPanToShouldKeepTheCurrentZoom()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(SET_VIEW);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.PanTo(new BitMapLatLng(1, 2));

        var call = Context.JSInterop.Invocations.Single(i => i.Identifier == SET_VIEW);
        Assert.AreEqual(1d, call.Arguments[1]);
        Assert.AreEqual(2d, call.Arguments[2]);
        Assert.IsNull(call.Arguments[3], "no zoom means keep the one the map already has");
    }

    [TestMethod]
    public async Task BitMapProjectShouldReturnThePixelPositionOfACoordinate()
    {
        SetupSuccessfulMount();
        Context.JSInterop.Setup<JsonElement>(PROJECT, _ => true)
            .SetResult(JsonSerializer.Deserialize<JsonElement>("""{ "x": 12.5, "y": 34 }"""));

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        var point = await component.Instance.Project(new BitMapLatLng(1, 2));

        Assert.IsNotNull(point);
        Assert.AreEqual(12.5, point.Value.X);
        Assert.AreEqual(34, point.Value.Y);
    }

    [TestMethod]
    public async Task BitMapProjectShouldReturnNullForACoordinateThatIsNotOnScreen()
    {
        // The providers answer null for a coordinate outside the viewport - or, on the 3D
        // backend, behind the globe. That is an answer, not a failure.
        SetupSuccessfulMount();
        Context.JSInterop.Setup<JsonElement>(PROJECT, _ => true)
            .SetResult(JsonSerializer.Deserialize<JsonElement>("null"));

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        Assert.IsNull(await component.Instance.Project(new BitMapLatLng(1, 2)));
    }

    [TestMethod]
    public async Task BitMapShouldApplyABoundZoomEvenWithNoBoundCentre()
    {
        // Zoom alone is a legitimate binding, and before the map has reported a viewport there is
        // no centre to restate - so the zoom has to be pushed on its own rather than dropped.
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(SET_VIEW);
        Context.JSInterop.Setup<JsonElement>(GET_VIEW, _ => true).SetResult(ViewPayload(0, 0, 3));

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Bind(p => p.Zoom, (double?)9, v => { });
        });

        await Task.Yield();

        var call = Context.JSInterop.Invocations.Last(i => i.Identifier == SET_VIEW);
        Assert.AreEqual(9d, call.Arguments[3]);
    }

    [TestMethod]
    public void BitMapShouldReportAnOutOfRangeBoundZoomOnceAndStillApplyTheBoundCentre()
    {
        // A bound Zoom no backend accepts is told to the developer - through the log and OnInteropError, like a
        // rejected provider configuration - once, and is no reason to drop the valid Center bound beside it.
        SetupSuccessfulMount();
        var log = TestMisuseLog.AddTo(Services);
        var errors = new List<BitMapInteropErrorArgs>();
        var onError = Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapInteropErrorArgs>(this, e => errors.Add(e));

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Bind(p => p.Center, new BitMapLatLng(48.8566, 2.3522), _ => { });
            parameters.Bind(p => p.Zoom, 40d, _ => { });
            parameters.Add(p => p.OnInteropError, onError);
        });

        var call = Context.JSInterop.Invocations.Single(i => i.Identifier == SET_VIEW);
        Assert.AreEqual(48.8566, call.Arguments[1]);
        Assert.IsNull(call.Arguments[3], "The bad zoom is left out and the current one kept");

        Assert.HasCount(1, log.Warnings.Where(w => w.Contains("Zoom:")));
        Assert.IsFalse(log.Warnings.Any(w => w.Contains("SetView:")), "The warning names the parameter, not the method it reached");
        var error = errors.Single();
        Assert.AreEqual(nameof(BitMap<BitLeafletMapProvider>.Zoom), error.Context);
        Assert.IsInstanceOfType<ArgumentOutOfRangeException>(error.Exception);

        // The same bad zoom on the next move is not news.
        component.Render(parameters =>
        {
            parameters.Bind(p => p.Center, new BitMapLatLng(10, 20), _ => { });
            parameters.Bind(p => p.Zoom, 40d, _ => { });
            parameters.Add(p => p.OnInteropError, onError);
        });

        Assert.AreEqual(10d, Context.JSInterop.Invocations.Last(i => i.Identifier == SET_VIEW).Arguments[1]);
        Assert.HasCount(1, log.Warnings);
        Assert.HasCount(1, errors);
    }

    [TestMethod]
    public async Task BitMapShouldStillPanFromAMarkerRowWithAnOutOfRangeMarkerListZoomAndReportItOnce()
    {
        SetupSuccessfulMount();
        var log = TestMisuseLog.AddTo(Services);
        var errors = new List<BitMapInteropErrorArgs>();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerListMode, BitMapMarkerListMode.Visible);
            parameters.Add(p => p.MarkerListZoom, 40d);
            parameters.Add(p => p.OnInteropError,
                Microsoft.AspNetCore.Components.EventCallback.Factory.Create<BitMapInteropErrorArgs>(this, e => errors.Add(e)));
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "kyiv", Position = new(50.45, 30.52), Alt = "Kyiv" });

        component.Find(".bit-map-marker-table-action").Click();
        component.Find(".bit-map-marker-table-action").Click();

        var setViews = Context.JSInterop.Invocations.Where(i => i.Identifier == SET_VIEW).ToList();
        Assert.HasCount(2, setViews, "Every row click still brings the marker into view");
        Assert.AreEqual(50.45, setViews[0].Arguments[1]);
        Assert.IsNull(setViews[0].Arguments[3], "At the current zoom, in place of the bad one");

        Assert.HasCount(1, log.Warnings.Where(w => w.Contains("MarkerListZoom:")));
        Assert.HasCount(1, log.Warnings);
        Assert.AreEqual(nameof(BitMap<BitLeafletMapProvider>.MarkerListZoom), errors.Single().Context);
    }

    // ---------------------------------------------------------------- tile overlays

    [TestMethod]
    public async Task BitMapShouldClearEveryTileOverlay()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(ADD_TILE_OVERLAY);
        Context.JSInterop.SetupVoid(REMOVE_TILE_OVERLAY);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddTileOverlay(new BitMapTileOverlay { Id = "radar", UrlTemplate = "https://t/{z}/{x}/{y}.png" });
        await component.Instance.AddTileOverlay(new BitMapTileOverlay { Id = "labels", UrlTemplate = "https://t/{z}/{x}/{y}.png" });

        await component.Instance.ClearTileOverlays();

        Assert.AreEqual(2, Context.JSInterop.Invocations.Count(i => i.Identifier == REMOVE_TILE_OVERLAY));
        Assert.AreEqual(0, component.Instance.TileOverlayIds.Count);
    }

    [TestMethod]
    public async Task BitMapShouldNotRemoveAnAlreadyHiddenOverlayWhenClearing()
    {
        // A hidden overlay is not on the map, so removing it again would be a wasted round-trip -
        // but it still has to leave the snapshot.
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(ADD_TILE_OVERLAY);
        Context.JSInterop.SetupVoid(REMOVE_TILE_OVERLAY);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddTileOverlay(new BitMapTileOverlay { Id = "radar", UrlTemplate = "https://t/{z}/{x}/{y}.png" });
        await component.Instance.SetTileOverlayVisible("radar", false);

        var before = Context.JSInterop.Invocations.Count(i => i.Identifier == REMOVE_TILE_OVERLAY);
        await component.Instance.ClearTileOverlays();

        Assert.AreEqual(before, Context.JSInterop.Invocations.Count(i => i.Identifier == REMOVE_TILE_OVERLAY));
        Assert.AreEqual(0, component.Instance.TileOverlayIds.Count);
        Assert.IsFalse(component.Instance.IsTileOverlayVisible("radar"));
    }

    // ---------------------------------------------------------------- marker icon anchor

    [TestMethod]
    public async Task BitMapShouldSendTheMarkersIconAnchor()
    {
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(ADD_MARKER);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddMarker(new BitMapMarker
        {
            Id = "dot",
            Position = new(1, 2),
            IconUrl = "https://example.com/dot.png",
            IconWidth = 24,
            IconHeight = 24,
            IconAnchorX = 12,
            IconAnchorY = 12,
        });

        var payload = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Single(i => i.Identifier == ADD_MARKER).Arguments[2]!;

        Assert.AreEqual(12, payload["iconAnchorX"]);
        Assert.AreEqual(12, payload["iconAnchorY"]);
    }

    [TestMethod]
    public async Task BitMapShouldLeaveTheIconAnchorUnsetWhenItIsNotGiven()
    {
        // Unset means "the library's own default", which is a pin's tip - not a zero offset.
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(ADD_MARKER);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance.AddMarker(new BitMapMarker { Id = "pin", Position = new(1, 2) });

        var payload = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Single(i => i.Identifier == ADD_MARKER).Arguments[2]!;

        Assert.IsNull(payload["iconAnchorX"]);
        Assert.IsNull(payload["iconAnchorY"]);
    }

    // ---------------------------------------------------------------- clustering

    [TestMethod]
    public void BitMapShouldSendTheClusterBubbleLabelFormatToTheClusteringLayer()
    {
        // The bubble is a keyboard-reachable marker, so its accessible name is user-facing text -
        // and has to be translatable like every other label on the component.
        SetupSuccessfulMount();

        RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering { AriaLabelFormat = "{0} Orte" });
        });

        var options = (Dictionary<string, object?>)Context.JSInterop.Invocations
            .Single(i => i.Identifier == CLUSTER_CONFIGURE).Arguments[2]!;

        Assert.AreEqual("{0} Orte", options["ariaLabelFormat"]);
    }

    [TestMethod]
    public async Task BitMapShouldCloseThePopupWhenAClusteredMarkerIsRemoved()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
            parameters.Add(p => p.Clustering, new BitMapClustering());
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance.OpenPopup("a");
        Assert.IsNotNull(component.Instance.OpenPopupMarker);

        await component.Instance.RemoveMarker("a");

        Assert.IsNull(component.Instance.OpenPopupMarker, "a popup for a marker that is gone would hang in space");
    }

    [TestMethod]
    public async Task BitMapShouldCloseThePopupWhenClusteredMarkersAreCleared()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
            parameters.Add(p => p.Clustering, new BitMapClustering());
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance.OpenPopup("a");

        await component.Instance.ClearMarkers();

        Assert.IsNull(component.Instance.OpenPopupMarker);
    }

    [TestMethod]
    public void BitMapShouldNotDoubleDrawMarkersWhenAClusteredProviderIsSwapped()
    {
        // The clustering layer is re-pointed at the new backend and handed the whole set, so
        // replaying each marker on top of it would draw every one twice.
        const string A_INIT = "BitBlazorUI.TestProviderA.init";
        const string A_DISPOSE = "BitBlazorUI.TestProviderA.dispose";
        const string B_INIT = "BitBlazorUI.TestProviderB.init";
        const string B_ADD_MARKER = "BitBlazorUI.TestProviderB.addMarker";

        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(A_INIT);
        Context.JSInterop.SetupVoid(A_DISPOSE);
        Context.JSInterop.SetupVoid(B_INIT);
        Context.JSInterop.SetupVoid(B_ADD_MARKER);

        var component = RenderComponent<BitMap<TestMapProviderA>>(parameters =>
        {
            parameters.Add(p => p.Provider, new TestMapProviderA());
            parameters.Add(p => p.ReplayStateOnProviderSwap, true);
            parameters.Add(p => p.Clustering, new BitMapClustering());
        });

        component.Instance.AddMarker(new BitMapMarker { Id = "x", Position = new(0, 0) }).GetAwaiter().GetResult();

        component.Render(parameters =>
        {
            parameters.Add(p => p.Provider, new TestMapProviderB());
            parameters.Add(p => p.ReplayStateOnProviderSwap, true);
            parameters.Add(p => p.Clustering, new BitMapClustering());
        });

        // No add on B only means something once B was actually initialized and the clustering layer was re-pointed at it.
        // The recorded invocations are grouped by identifier rather than kept in call order, so it is the last configure
        // naming B, and the last snapshot holding the marker, that show the swap handed the set over.
        var invocations = Context.JSInterop.Invocations;
        Assert.AreEqual(1, invocations.Count(i => i.Identifier == B_INIT), "the swap has to reach provider B");
        Assert.AreEqual(0, invocations.Count(i => i.Identifier == B_ADD_MARKER),
            "the clustering layer owns what the provider draws");
        Assert.AreEqual("TestProviderB", invocations.Last(i => i.Identifier == CLUSTER_CONFIGURE).Arguments[1],
            "the clustering layer is re-pointed at B");
        CollectionAssert.AreEqual(new[] { "x" }, (string[])invocations.Last(i => i.Identifier == CLUSTER_SET_MARKERS).Arguments[1]!);
    }

    // ---------------------------------------------------------------- provider swap

    [TestMethod]
    public void BitMapShouldReapplyTheDeclarativeMarkersAfterAProviderSwap()
    {
        // Markers passed as a collection are the component's own state, not something the
        // consumer applied imperatively - so they come back whether or not the replay opt-in is
        // set. Without this a swap silently empties the map.
        const string A_INIT = "BitBlazorUI.TestProviderA.init";
        const string A_DISPOSE = "BitBlazorUI.TestProviderA.dispose";
        const string B_INIT = "BitBlazorUI.TestProviderB.init";
        const string B_SYNC_MARKERS = "BitBlazorUI.TestProviderB.syncMarkers";
        const string A_ADD_MARKER = "BitBlazorUI.TestProviderA.addMarker";
        const string A_SYNC_MARKERS = "BitBlazorUI.TestProviderA.syncMarkers";

        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(A_INIT);
        Context.JSInterop.SetupVoid(A_DISPOSE);
        Context.JSInterop.SetupVoid(B_INIT);
        Context.JSInterop.SetupVoid(A_ADD_MARKER);
        Context.JSInterop.SetupVoid(A_SYNC_MARKERS);
        Context.JSInterop.SetupVoid(B_SYNC_MARKERS);

        var markers = new List<BitMapMarker>
        {
            new() { Id = "a", Position = new(0, 0) },
            new() { Id = "b", Position = new(1, 1) },
        };

        var component = RenderComponent<BitMap<TestMapProviderA>>(parameters =>
        {
            parameters.Add(p => p.Provider, new TestMapProviderA());
            parameters.Add(p => p.Markers, markers);
        });

        component.Render(parameters =>
        {
            parameters.Add(p => p.Provider, new TestMapProviderB());
            parameters.Add(p => p.Markers, markers);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == B_SYNC_MARKERS),
            "the bound collection must be pushed to the new backend");
        CollectionAssert.AreEqual(new[] { "a", "b" }, component.Instance.MarkerIds.ToArray());
    }

    // ---------------------------------------------------------------- popup

    [TestMethod]
    public async Task BitMapPopupShouldBeFocusableWithoutBeingATabStop()
    {
        // A dialog nobody is standing in is a dialog whose Escape handler never fires. It is
        // focused on open, which needs a tabindex - but it must not add a tab stop of its own.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance._OnMarkerClick("a");

        Assert.AreEqual("-1", component.Find(".bit-map-popup").GetAttribute("tabindex"));
    }

    [TestMethod]
    public async Task BitMapShouldKeepAnOpenPopupInStepAcrossAWholesaleMarkerReplacement()
    {
        // A replacement large enough to take the batched path is exactly when an open popup is
        // most likely to be pointing at a marker that is gone.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "a", Position = new(0, 0) },
                new BitMapMarker { Id = "b", Position = new(1, 1) },
            ]);
        });

        await component.Instance._OnMarkerClick("a");
        Assert.IsNotNull(component.Instance.OpenPopupMarker);

        var batchesBefore = Context.JSInterop.Invocations.Count(i => i.Identifier == SYNC_MARKERS);

        // Everything changes, so the reconciler takes the single batched replace.
        component.Render(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "x", Position = new(5, 5) },
                new BitMapMarker { Id = "y", Position = new(6, 6) },
            ]);
        });

        Assert.AreEqual(batchesBefore + 1, Context.JSInterop.Invocations.Count(i => i.Identifier == SYNC_MARKERS));
        Assert.IsNull(component.Instance.OpenPopupMarker);
    }

    [TestMethod]
    public async Task BitMapShouldReAnchorAnOpenPopupAcrossAWholesaleMarkerReplacement()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "a", Position = new(0, 0) },
                new BitMapMarker { Id = "b", Position = new(1, 1) },
            ]);
        });

        await component.Instance._OnMarkerClick("a");
        var anchorsBefore = Context.JSInterop.Invocations.Count(i => i.Identifier == TRACK_ANCHOR);

        component.Render(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
            parameters.Add(p => p.Markers,
            [
                new BitMapMarker { Id = "a", Position = new(9, 9) },
                new BitMapMarker { Id = "c", Position = new(2, 2) },
            ]);
        });

        Assert.IsNotNull(component.Instance.OpenPopupMarker);
        Assert.AreEqual(9d, component.Instance.OpenPopupMarker.Position.Latitude);
        Assert.IsTrue(Context.JSInterop.Invocations.Count(i => i.Identifier == TRACK_ANCHOR) > anchorsBefore,
            "the popup has to follow its marker to its new position");
    }

    // ---------------------------------------------------------------- lazy load teardown

    [TestMethod]
    public async Task BitMapShouldStopWatchingForVisibilityWhenDisposedBeforeItEverAppears()
    {
        // The visibility observer is the only thing holding the map's container while it waits
        // below the fold. Nothing else would ever take it down.
        Context.JSInterop.SetupVoid(INIT_STYLESHEETS);
        Context.JSInterop.SetupVoid(INIT_SCRIPTS);
        Context.JSInterop.SetupVoid(CHROME_CANCEL_WAIT_VISIBLE);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.LazyLoad, true);
        });

        await component.Instance.DisposeAsync();

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == CHROME_CANCEL_WAIT_VISIBLE));
    }

    // ---------------------------------------------------------------- view announcements

    [TestMethod]
    public async Task BitMapShouldNotAnnounceAViewChangeUnlessAskedTo()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();

        await component.Instance._OnViewChanged(ViewPayload(12, 34, 5));

        // The live region is always there, so a later announcement has a region to land in, but it stays empty.
        Assert.AreEqual(string.Empty, component.Find(".bit-map-live").TextContent);
    }

    [TestMethod]
    public async Task BitMapShouldAnnounceASettledViewInTheBuiltInWording()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.AnnounceViewChanges, true);
        });

        await component.Instance._OnViewChanged(ViewPayload(12.34567, -5.5, 5.4));

        // Four decimals of the centre and a whole zoom level, in the page's own number format.
        Assert.AreEqual($"Map centred at {12.34567:F4}, {-5.5:F4}, zoom level {5.4:F0}.", component.Find(".bit-map-live").TextContent);
    }

    [TestMethod]
    public async Task BitMapShouldNudgeARepeatedAnnouncementSoItIsSpokenAgain()
    {
        // A screen reader ignores a live region whose text did not change, so the same view twice is announced
        // through a trailing zero-width space - a change of text, not of what is spoken.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.AnnounceViewChanges, true);
            parameters.Add(p => p.ViewAnnouncementThrottle, TimeSpan.Zero);
            parameters.Add<Func<BitMapViewState, string>?>(p => p.ViewAnnouncementFormatter, v => $"zoom {v.Zoom:F0}");
        });

        await component.Instance._OnViewChanged(ViewPayload(12, 34, 5));
        Assert.AreEqual("zoom 5", component.Find(".bit-map-live").TextContent);

        await component.Instance._OnViewChanged(ViewPayload(12, 34, 5));
        Assert.AreEqual("zoom 5​", component.Find(".bit-map-live").TextContent);

        await component.Instance._OnViewChanged(ViewPayload(12, 34, 5));
        Assert.AreEqual("zoom 5", component.Find(".bit-map-live").TextContent, "the nudge alternates rather than piling up");
    }

    [TestMethod]
    public async Task BitMapShouldHoldBackAViewInsideTheThrottleWindow()
    {
        SetupSuccessfulMount();

        var formatted = new List<double>();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.AnnounceViewChanges, true);
            parameters.Add(p => p.ViewAnnouncementThrottle, TimeSpan.FromHours(1));
            parameters.Add<Func<BitMapViewState, string>?>(p => p.ViewAnnouncementFormatter, v =>
            {
                formatted.Add(v.Zoom);
                return $"zoom {v.Zoom:F0}";
            });
        });

        await component.Instance._OnViewChanged(ViewPayload(12, 34, 5));
        await component.Instance._OnViewChanged(ViewPayload(12, 34, 6));

        // The second view is kept for the end of the window rather than spoken over the first or dropped.
        Assert.AreEqual("zoom 5", component.Find(".bit-map-live").TextContent);
        CollectionAssert.AreEqual(new[] { 5d }, formatted);

        // Disposal takes the held-back announcement with it rather than leaving a timer behind.
        await component.Instance.DisposeAsync();
    }

    [TestMethod]
    public async Task BitMapShouldSpeakTheLastHeldBackViewOnTheRenderersDispatcher()
    {
        // The trailing announcement ends in the consumer's formatter and a render, so it runs on the renderer's
        // dispatcher rather than on a thread-pool thread (Task.Run), which could render concurrently.
        SetupSuccessfulMount();

        var formatted = new List<(double Zoom, bool OnDispatcher)>();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.AnnounceViewChanges, true);
            // The window is real time measured from the first view, and the two after it have to land inside it: with a
            // window of 100 ms, a runner stalled that long between the calls closed it early, so the second view was
            // spoken too, or the third one was spoken at once from the test thread rather than held back.
            parameters.Add(p => p.ViewAnnouncementThrottle, TimeSpan.FromSeconds(1));
            parameters.Add<Func<BitMapViewState, string>?>(p => p.ViewAnnouncementFormatter, v =>
            {
                formatted.Add((v.Zoom, Renderer.Dispatcher.CheckAccess()));
                return $"zoom {v.Zoom:F0}";
            });
        });

        await component.Instance._OnViewChanged(ViewPayload(12, 34, 5));
        await component.Instance._OnViewChanged(ViewPayload(12, 34, 6));
        await component.Instance._OnViewChanged(ViewPayload(12, 34, 7));

        component.WaitForAssertion(() => Assert.AreEqual("zoom 7", component.Find(".bit-map-live").TextContent), TimeSpan.FromSeconds(10));

        // The view superseded inside the window is never spoken; the last one is, from the dispatcher.
        CollectionAssert.AreEqual(new[] { 5d, 7d }, formatted.Select(f => f.Zoom).ToArray());
        Assert.IsTrue(formatted[^1].OnDispatcher);
    }

    /// <summary>A popup body with no content of its own, for tests that only care about the shell.</summary>
    private static readonly Microsoft.AspNetCore.Components.RenderFragment<BitMapMarker> EmptyPopupTemplate =
        _ => builder => builder.AddContent(0, string.Empty);

    /// <summary>Builds the payload shape the providers send to <c>OnViewChanged</c>.</summary>
    private static JsonElement ViewPayload(double lat, double lng, double zoom)
        // Invariant, not the current culture: a comma-decimal culture would format 51.5 as "51,5"
        // and hand JsonSerializer a payload that is no longer valid JSON.
        => JsonSerializer.Deserialize<JsonElement>(FormattableString.Invariant($$"""
            {
              "center": { "lat": {{lat}}, "lng": {{lng}} },
              "zoom": {{zoom}},
              "bounds": {
                "southWest": { "lat": {{lat - 1}}, "lng": {{lng - 1}} },
                "northEast": { "lat": {{lat + 1}}, "lng": {{lng + 1}} }
              }
            }
            """));

    [TestMethod]
    public async Task BitMapShouldAskTheChromeToPanAnOpeningPopupIntoView()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(1, 2) });
        await component.Instance.OpenPopup("a");

        var anchor = Context.JSInterop.Invocations.Last(i => i.Identifier == TRACK_ANCHOR);
        Assert.AreEqual(true, anchor.Arguments[4], "PopupAutoPan is on by default");
        Assert.AreEqual(true, anchor.Arguments[5], "the pan animates without a reduced-motion preference");

        await component.Instance.ClosePopup();
        component.Render(parameters => parameters.Add(p => p.PopupAutoPan, false));
        await component.Instance.OpenPopup("a");

        Assert.AreEqual(false, Context.JSInterop.Invocations.Last(i => i.Identifier == TRACK_ANCHOR).Arguments[4]);
    }

    [TestMethod]
    public void BitMapShouldPutItsTabIndexOnTheCanvas()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>();
        Assert.AreEqual("0", component.Find(".bit-map-canvas").GetAttribute("tabindex"));

        // -1 takes a decorative map out of the tab order while leaving it focusable from code.
        component.Render(parameters => parameters.Add(p => p.TabIndex, "-1"));
        Assert.AreEqual("-1", component.Find(".bit-map-canvas").GetAttribute("tabindex"));
    }

    [TestMethod]
    public async Task BitMapShouldApplyClassesAndStylesToEachPart()
    {
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.CooperativeGestures, true);
            parameters.Add(p => p.MarkerListMode, BitMapMarkerListMode.Visible);
            parameters.Add(p => p.MarkerPopupTemplate, EmptyPopupTemplate);
            parameters.Add(p => p.ChildContent, (Microsoft.AspNetCore.Components.RenderFragment)(b => b.AddContent(0, "overlay")));
            parameters.Add(p => p.Classes, new BitMapClassStyles
            {
                Root = "c-root", Canvas = "c-canvas", Overlay = "c-overlay", Instructions = "c-help", GestureHint = "c-hint",
                Popup = "c-popup", PopupCloseButton = "c-close", PopupBody = "c-body", MarkerList = "c-list", MarkerListButton = "c-btn",
            });
            parameters.Add(p => p.Styles, new BitMapClassStyles
            {
                Root = "--s-root: 1", Canvas = "--s-canvas: 1", Popup = "--s-popup: 1", MarkerListButton = "--s-btn: 1",
            });
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0) });
        await component.Instance._OnMarkerClick("a");

        var root = component.Find(".bit-map");
        Assert.IsTrue(root.ClassList.Contains("c-root"));
        StringAssert.Contains(root.GetAttribute("style"), "--s-root: 1");

        Assert.IsTrue(component.Find(".bit-map-canvas").ClassList.Contains("c-canvas"));
        StringAssert.Contains(component.Find(".bit-map-canvas").GetAttribute("style"), "--s-canvas: 1");
        Assert.IsTrue(component.Find(".bit-map-overlay").ClassList.Contains("c-overlay"));
        Assert.IsTrue(component.Find(".bit-map > .bit-map-help").ClassList.Contains("c-help"));
        Assert.IsTrue(component.Find(".bit-map-gesture-hint").ClassList.Contains("c-hint"));
        Assert.IsTrue(component.Find(".bit-map-popup").ClassList.Contains("c-popup"));
        StringAssert.Contains(component.Find(".bit-map-popup").GetAttribute("style"), "--s-popup: 1");
        Assert.IsTrue(component.Find(".bit-map-popup-close").ClassList.Contains("c-close"));
        Assert.IsTrue(component.Find(".bit-map-popup-body").ClassList.Contains("c-body"));
        Assert.IsTrue(component.Find(".bit-map-marker-list").ClassList.Contains("c-list"));
        Assert.IsTrue(component.Find(".bit-map-marker-table-action").ClassList.Contains("c-btn"));
        StringAssert.Contains(component.Find(".bit-map-marker-table-action").GetAttribute("style"), "--s-btn: 1");
    }

    [TestMethod]
    public async Task BitMapShouldMakeADisabledMapInert()
    {
        // A disabled map takes neither the focus nor the pointer: inert on the canvas reaches the provider's markers
        // and controls inside it too, which a tabindex on the canvas alone would not.
        SetupSuccessfulMount();
        Context.JSInterop.SetupVoid(SET_VIEW);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.MarkerListMode, BitMapMarkerListMode.Visible);
        });

        await component.Instance.AddMarker(new BitMapMarker { Id = "a", Position = new(0, 0), Alt = "A" });

        var root = component.Find(".bit-map");
        Assert.IsTrue(root.ClassList.Contains("bit-dis"));
        Assert.IsTrue(component.Find(".bit-map-canvas").HasAttribute("inert"));

        var button = component.Find(".bit-map-marker-table-action");
        Assert.IsTrue(button.HasAttribute("disabled"));

        component.Render(parameters => parameters.Add(p => p.Disabled, false));

        Assert.IsFalse(component.Find(".bit-map").ClassList.Contains("bit-dis"));
        Assert.IsFalse(component.Find(".bit-map-canvas").HasAttribute("inert"));
        Assert.IsFalse(component.Find(".bit-map-marker-table-action").HasAttribute("disabled"));
    }

    [TestMethod]
    public async Task BitMapShouldStillFlyUnderReducedMotionWhenForceAnimationIsSet()
    {
        SetupSuccessfulMount();
        Context.JSInterop.Setup<bool>(CHROME_REDUCED_MOTION).SetResult(true);
        Context.JSInterop.SetupVoid(FLY_TO);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.ForceAnimation, true);
        });

        await component.Instance.FlyTo(new(10, 20), 8);

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == FLY_TO));
    }

    [TestMethod]
    public async Task BitMapShouldHonourReducedMotionTurnedOnAfterTheFirstRender()
    {
        // The preference is read once whatever RespectReducedMotion is at mount, so turning it on later still works.
        SetupSuccessfulMount();
        Context.JSInterop.Setup<bool>(CHROME_REDUCED_MOTION).SetResult(true);
        Context.JSInterop.SetupVoid(SET_VIEW);
        Context.JSInterop.SetupVoid(FLY_TO);

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.RespectReducedMotion, false);
        });

        component.Render(parameters => parameters.Add(p => p.RespectReducedMotion, true));

        await component.Instance.FlyTo(new(10, 20), 8);

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == FLY_TO));
    }

    [TestMethod]
    public void BitMapShouldLeaveTheClusterColorsToTheThemeByDefault()
    {
        // Null colors make the clustering layer read the --bit-Map-cluster-* variables off the probe, so the bubbles
        // follow the theme and the scheme.
        SetupSuccessfulMount();

        var component = RenderComponent<BitMap<BitLeafletMapProvider>>(parameters =>
        {
            parameters.Add(p => p.Clustering, new BitMapClustering());
        });

        var options = (Dictionary<string, object?>)Context.JSInterop.Invocations.Single(i => i.Identifier == CLUSTER_CONFIGURE).Arguments[2]!;
        Assert.IsNull(options["color"]);
        Assert.IsNull(options["textColor"]);

        var probe = component.Find(".bit-map > .bit-map-probe");
        Assert.AreEqual("true", probe.GetAttribute("aria-hidden"));
    }


    private sealed class WebGlTestProvider : BitMapProviderBase
    {
        public override string Key => "webgl-test";
        public override string JsObjectName => "WebGlTestProvider";
        public override BitMapWebGlRequirement WebGlRequirement => BitMapWebGlRequirement.WebGl;
        public override object BuildOptionsPayload() => GetCommonOptions();
    }

    private sealed class SwitchableWebGlProvider : BitMapProviderBase
    {
        public string Name { get; init; } = "PlainProvider";
        public BitMapWebGlRequirement Requirement { get; init; }
        public override string Key => "switchable-webgl";
        public override string JsObjectName => Name;
        public override BitMapWebGlRequirement WebGlRequirement => Requirement;
        public override object BuildOptionsPayload() => GetCommonOptions();
    }

    private class SharedAssetProviderA : BitMapProviderBase
    {
        public override string Key => "shared-a";
        public override string JsObjectName => "SharedAssetProviderA";
        public override IReadOnlyList<string> Scripts => ["https://cdn.example.com/shared-map.js"];
        public override object BuildOptionsPayload() => GetCommonOptions();
    }

    private sealed class SharedAssetProviderB : SharedAssetProviderA
    {
        public override string Key => "shared-b";
        public override string JsObjectName => "SharedAssetProviderB";
    }


    private class TestMapProviderA : BitMapProviderBase
    {
        public override string Key => "test-a";
        public override string JsObjectName => "TestProviderA";
        public override object BuildOptionsPayload() => GetCommonOptions();
    }

    private sealed class TestMapProviderB : TestMapProviderA
    {
        public override string Key => "test-b";
        public override string JsObjectName => "TestProviderB";
    }

    private sealed class MaliciousJsObjectNameProvider : BitMapProviderBase
    {
        public override string Key => "evil";
        public override string JsObjectName => "BitMapLeaflet'].malicious(['x";
        public override object BuildOptionsPayload() => GetCommonOptions();
    }
}
