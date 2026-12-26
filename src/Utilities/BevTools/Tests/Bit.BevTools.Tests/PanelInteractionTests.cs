using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.AspNetCore.Components;

namespace Bit.BevTools.Tests;

/// <summary>
/// The BevTools UI is itself a Blazor application, and nothing else in the suite clicks its controls. A panel whose
/// buttons quietly do nothing looks exactly like a panel that works.
/// </summary>
[TestClass]
public class PanelInteractionTests : BunitContext
{
    public PanelInteractionTests()
    {
        Services.AddBitBevToolsServices(o =>
        {
            o.Enabled = true;
            o.Ui.OpenByDefault = true;
        });
        JSInterop.Mode = JSRuntimeMode.Loose;
        this.UseRenderer("Server");
    }

    private BevToolsSession Session => Services.GetRequiredService<BevToolsSession>();

    private IRenderedComponent<BevToolsPanel> RenderPanel(string? prefs = null)
    {
        var module = JSInterop.SetupModule("./_content/Bit.BevTools/bit-bevtools.js");
        module.Setup<BevToolsBrowserSnapshot>("attach", _ => true).SetResult(new BevToolsBrowserSnapshot { Online = true, Visibility = "visible" });
        module.Setup<string?>("loadPrefs", _ => true).SetResult(prefs);
        module.SetupVoid("savePrefs", _ => true).SetVoidResult();
        module.Setup<BevToolsStorageEntry[]>("getStorage", _ => true)
            .SetResult([new BevToolsStorageEntry("demo:auth_token", 42, "«redacted»", true), new BevToolsStorageEntry("theme", 4, "dark")]);
        module.Setup<BevToolsBrowserSnapshot>("refresh", _ => true).SetResult(new BevToolsBrowserSnapshot { Online = true });
        return Render<BevToolsPanel>();
    }

    [TestMethod]
    public async Task Every_built_in_panel_can_be_opened_from_its_tab()
    {
        var cut = RenderPanel();
        var tabs = cut.FindAll(".bev-tab").Select(t => t.TextContent.Trim().Split('\n')[0].Trim()).ToList();
        Assert.Contains("Components", tabs);

        foreach (var tab in tabs)
        {
            await cut.InvokeAsync(() => cut.FindAll(".bev-tab").First(t => t.TextContent.Trim().StartsWith(tab, StringComparison.Ordinal)).Click());
            Assert.IsNotEmpty(cut.FindAll(".bev-body"));
            Assert.DoesNotContain(e => e.TextContent.Contains("Unknown panel", StringComparison.Ordinal), cut.FindAll(".bev-empty"));
        }
    }

    [TestMethod]
    public void The_browser_panel_reads_storage_when_its_button_is_clicked()
    {
        var cut = RenderPanel();
        cut.FindAll(".bev-tab").First(t => t.TextContent.Contains("Browser", StringComparison.Ordinal)).Click();

        var button = cut.FindAll(".bev-body button").First(b => b.TextContent.Contains("Read storage", StringComparison.Ordinal));
        button.Click();

        Assert.IsNotNull(Session.Browser.LocalStorage);
        Assert.IsNull(Session.Browser.StorageError);
        Assert.Contains(e => e.Key == "demo:auth_token" && e.Redacted, Session.Browser.LocalStorage!);
        Assert.Contains("demo:auth_token", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("«redacted»", cut.Markup, StringComparison.Ordinal);
    }

    [TestMethod]
    public void The_panel_can_be_closed_and_reopened_from_the_badge()
    {
        var cut = RenderPanel();
        cut.FindAll(".bev-tools button").Last().Click();

        var badge = cut.Find(".bev-badge");
        Assert.IsEmpty(cut.FindAll(".bev-panel"));

        badge.Click();
        Assert.IsNotEmpty(cut.FindAll(".bev-panel"));
    }

    [TestMethod]
    public void The_panel_renders_while_the_bridge_attaches_and_its_lists_scroll_without_the_stylesheet()
    {
        // Never answered: the browser bridge, the saved preferences and the stylesheet are all still on their way.
        var module = JSInterop.SetupModule("./_content/Bit.BevTools/bit-bevtools.js");
        module.Setup<BevToolsBrowserSnapshot>("attach", _ => true);

        var cut = Render<BevToolsPanel>();

        Assert.IsNotEmpty(cut.FindAll(".bev-panel"));
        // Virtualize takes the closest scrollable ancestor as its scroll root when it first renders.
        StringAssert.Contains(cut.Find(".bev-tree").GetAttribute("style"), "overflow:auto");
    }

    [TestMethod]
    public void Opening_from_code_before_the_saved_preferences_are_read_keeps_them()
    {
        var module = JSInterop.SetupModule("./_content/Bit.BevTools/bit-bevtools.js");
        module.Setup<BevToolsBrowserSnapshot>("attach", _ => true).SetResult(new BevToolsBrowserSnapshot { Online = true, Visibility = "visible" });
        var prefs = module.Setup<string?>("loadPrefs", _ => true);
        module.SetupVoid("savePrefs", _ => true).SetVoidResult();
        var cut = Render<BevToolsPanel>();

        cut.InvokeAsync(Session.Ui.Open);
        Assert.IsEmpty(module.Invocations["savePrefs"], "the defaults would overwrite the preferences that are still being read");

        prefs.SetResult("""{"open":false,"dock":"Right","theme":"Dark"}""");

        cut.WaitForAssertion(() => Assert.HasCount(1, module.Invocations["savePrefs"]));
        var saved = (string)module.Invocations["savePrefs"][0].Arguments[0]!;
        StringAssert.Contains(saved, "\"open\":true");
        StringAssert.Contains(saved, "\"dock\":\"Right\"");
        StringAssert.Contains(saved, "\"theme\":\"Dark\"");
    }

    [TestMethod]
    public void Opening_the_panel_from_code_wins_over_the_saved_preference_to_keep_it_closed()
    {
        Session.Ui.Open();

        var cut = RenderPanel("""{"open":false}""");

        Assert.IsTrue(Session.Ui.IsOpen);
        Assert.IsNotEmpty(cut.FindAll(".bev-panel"));
    }

    [TestMethod]
    public void The_saved_preference_to_keep_the_panel_closed_is_applied_otherwise()
    {
        RenderPanel("""{"open":false}""");

        Assert.IsFalse(Session.Ui.IsOpen);
    }

    [TestMethod]
    public void Opening_from_code_shows_a_rendered_closed_panel_at_once_instead_of_on_its_next_poll()
    {
        var cut = RenderPanel("""{"open":false}""");
        Assert.IsEmpty(cut.FindAll(".bev-panel"));

        cut.InvokeAsync(Session.Ui.Open);

        Assert.IsNotEmpty(cut.FindAll(".bev-panel"));
        Assert.IsFalse(Session.Ui.OpenRequested, "a rendered panel has already applied the saved preferences, so there is nothing left to reconcile");
    }

    [TestMethod]
    public void An_open_request_is_settled_even_when_no_preferences_were_saved()
    {
        Session.Ui.Open();
        var first = RenderPanel(prefs: null);
        Assert.IsFalse(Session.Ui.OpenRequested);

        // The user closes it, which is saved, and a panel rendered later (another layout) reads that.
        first.InvokeAsync(first.Instance.Toggle);
        first.Dispose();
        RenderPanel("""{"open":false}""");

        Assert.IsFalse(Session.Ui.IsOpen);
    }

    [TestMethod]
    public void An_unavailable_saved_panel_is_ignored()
    {
        var cut = RenderPanel("""{"panel":"circuit","open":true}""");

        Assert.AreEqual("components", Session.Ui.ActivePanelId);
        Assert.DoesNotContain("Unknown panel", cut.Markup, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Refresh_updates_the_open_tab_without_switching_panels()
    {
        var cut = RenderPanel();
        cut.FindAll(".bev-tab").First(t => t.TextContent.Contains("Network", StringComparison.Ordinal)).Click();
        Assert.Contains("No HTTP requests captured", cut.Markup, StringComparison.Ordinal);

        Session.Http.Add(new BevToolsHttpRecord
        {
            Id = Session.Http.NextId(),
            StartedAt = DateTimeOffset.UtcNow,
            Method = "GET",
            Url = "https://example.test/live-refresh",
            StatusCode = 200,
        });
        Assert.DoesNotContain("live-refresh", cut.Markup, StringComparison.Ordinal);

        cut.Find("button[aria-label='Refresh captured data']").Click();
        Assert.Contains("live-refresh", cut.Markup, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Live_updates_can_be_turned_off_and_the_open_tab_stays_stale_until_refresh()
    {
        var cut = RenderPanel();
        cut.FindAll(".bev-tab").First(t => t.TextContent.Contains("Network", StringComparison.Ordinal)).Click();
        cut.Find("input[aria-label='Live updates']").Change(false);
        Assert.IsFalse(Session.Ui.LiveUpdates);

        Session.Http.Add(new BevToolsHttpRecord
        {
            Id = Session.Http.NextId(),
            StartedAt = DateTimeOffset.UtcNow,
            Method = "GET",
            Url = "https://example.test/live-off",
            StatusCode = 204,
        });
        cut.Render();
        Assert.DoesNotContain("live-off", cut.Markup, StringComparison.Ordinal);

        cut.Find("button[aria-label='Refresh captured data']").Click();
        Assert.Contains("live-off", cut.Markup, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Live_preference_is_restored()
    {
        var cut = RenderPanel("""{"open":true,"live":false}""");
        Assert.IsFalse(Session.Ui.LiveUpdates);
        Assert.IsFalse(cut.Find("input[aria-label='Live updates']").HasAttribute("checked"));
    }

    /// <summary>
    /// The panels render framework components an application renders too — <c>Virtualize</c>, <c>CascadingValue</c>,
    /// <c>DynamicComponent</c> — so nothing about their type says they are BevTools'. Before ownership was inherited
    /// from the parent, opening a tab wrote its own renders, render batches and <c>Virtualize.init</c> interop calls
    /// into the very panels the developer was reading.
    /// </summary>
    [TestMethod]
    public void BevTools_own_ui_never_appears_as_application_activity()
    {
        var cut = RenderPanel();
        Session.Http.Add(new BevToolsHttpRecord
        {
            Id = Session.Http.NextId(),
            StartedAt = DateTimeOffset.UtcNow,
            Method = "GET",
            Url = "https://example.test/thing",
            StatusCode = 200,
        });

        foreach (var tab in new[] { "Network", "Timeline", "Profiler", "Components" })
        {
            cut.FindAll(".bev-tab").First(t => t.TextContent.Contains(tab, StringComparison.Ordinal)).Click();
        }

        cut.Find("button[aria-label='Refresh captured data']").Click();

        foreach (var record in Session.Components.All)
        {
            Assert.IsTrue(record.IsBevTools, $"{record.TypeName} is rendered by the BevTools panel but is tracked as application activity.");
        }
        Assert.IsEmpty(Session.Timeline.Snapshot());
        Assert.IsEmpty(Session.Interop.Snapshot());
        Assert.IsEmpty(Session.Components.BuildTree(includeHidden: true));
    }

    /// <summary>
    /// The framework's update_parameters meter names a component type, never an instance. The profiler's lifecycle
    /// table once listed BevTools' own panels and the framework components only they render (the component tree's
    /// Virtualize), whose parameters change on every refresh, as if the application had spent that time.
    /// </summary>
    [TestMethod]
    public void The_lifecycle_cost_per_type_lists_no_type_only_BevTools_renders()
    {
        var cut = RenderPanel();
        Render<ParentComponent>();
        foreach (var tab in new[] { "Components", "Timeline", "Components", "Profiler" })
        {
            cut.FindAll(".bev-tab").First(t => t.TextContent.Contains(tab, StringComparison.Ordinal)).Click();
            cut.Find("button[aria-label='Refresh captured data']").Click();
        }

        var types = cut.FindAll(".bev-section")
            .Single(s => s.TextContent.StartsWith("Lifecycle cost per type", StringComparison.Ordinal))
            .QuerySelectorAll("tbody tr td:first-child")
            .Select(td => td.TextContent.Trim())
            .ToList();
        Assert.Contains("ParentComponent", types, "the application's own component is measured");
        Assert.DoesNotContain(t => t.StartsWith("Bev", StringComparison.Ordinal) || t.StartsWith("Virtualize", StringComparison.Ordinal), types, string.Join(", ", types));
    }

    /// <summary>The inverse: the propagation must not swallow the application's own use of the same framework components.</summary>
    [TestMethod]
    public void Application_components_under_a_cascading_value_are_still_application_activity()
    {
        RenderPanel();
        var cut = Render<AppHost>();

        var child = Assert.ContainsSingle(r => r.Type == typeof(ChildComponent), Session.Components.All);
        Assert.IsFalse(child.IsBevTools);
        Assert.Contains(e => e.ComponentName == child.DisplayName, Session.Timeline.Snapshot());
        Assert.IsNotNull(cut);
    }

    [TestMethod]
    public void Inspector_section_reacts_when_collapsed_parameter_changes()
    {
        var cut = Render<BevToolsInspectorSection>(parameters => parameters
            .Add(p => p.Title, "Errors")
            .Add(p => p.Collapsed, true)
            .AddChildContent("details"));

        Assert.DoesNotContain("details", cut.Markup, StringComparison.Ordinal);
        cut.Render(parameters => parameters
            .Add(p => p.Title, "Errors")
            .Add(p => p.Collapsed, false)
            .AddChildContent("details"));

        Assert.Contains("details", cut.Markup, StringComparison.Ordinal);
        Assert.AreEqual("true", cut.Find(".bev-section-title").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void A_part_left_without_what_it_shows_renders_nothing()
    {
        Assert.AreEqual(string.Empty, Render<BevToolsSourceLink>().Markup.Trim());
        Assert.AreEqual(string.Empty, Render<BevToolsValueTree>(parameters => parameters.Add(p => p.Root, new SnapshotSample())).Markup.Trim());
        Assert.AreEqual(string.Empty, Render<BevToolsComponentInspector>().Markup.Trim());
    }

    [TestMethod]
    public void A_panel_part_rendered_outside_a_panel_renders_nothing()
    {
        Assert.AreEqual(string.Empty, Render<BevToolsCommandPalette>().Markup.Trim());

        var tabs = typeof(BevToolsTab).Assembly.GetTypes()
            .Where(t => t.IsPublic && !t.IsAbstract && t.IsSubclassOf(typeof(BevToolsTab)))
            .ToList();
        Assert.IsNotEmpty(tabs);

        foreach (var tab in tabs)
        {
            var cut = Render(builder =>
            {
                builder.OpenComponent(0, tab);
                builder.CloseComponent();
            });

            Assert.AreEqual(string.Empty, cut.Markup.Trim(), tab.Name);
        }
    }

    [TestMethod]
    public void A_panel_part_whose_panel_is_taken_away_renders_nothing()
    {
        var host = RenderPanel().Instance;

        // An application's own cascade, unlike the panel's fixed one, can take the panel away again.
        // A CascadingValue drops the content it is not given again, so each render hands it the same content.
        var palette = Render<CascadingValue<BevToolsPanel>>(parameters => parameters.Add(p => p.Value, host).AddChildContent<BevToolsCommandPalette>());
        Assert.IsNotEmpty(palette.FindAll(".bev-palette"));
        palette.Render(parameters => parameters.Add(p => p.Value, (BevToolsPanel?)null).AddChildContent<BevToolsCommandPalette>());
        Assert.AreEqual(string.Empty, palette.Markup.Trim());

        var tabs = typeof(BevToolsTab).Assembly.GetTypes()
            .Where(t => t.IsPublic && !t.IsAbstract && t.IsSubclassOf(typeof(BevToolsTab)))
            .ToList();
        Assert.IsNotEmpty(tabs);

        foreach (var tab in tabs)
        {
            RenderFragment content = builder =>
            {
                builder.OpenComponent(0, tab);
                builder.CloseComponent();
            };
            var cut = Render<CascadingValue<BevToolsPanel>>(parameters => parameters.Add(p => p.Value, host).Add(p => p.ChildContent, content));
            Assert.AreNotEqual(string.Empty, cut.Markup.Trim(), tab.Name);

            cut.Render(parameters => parameters.Add(p => p.Value, (BevToolsPanel?)null).Add(p => p.ChildContent, content));

            Assert.AreEqual(string.Empty, cut.Markup.Trim(), tab.Name);
        }
    }

    [TestMethod]
    public void A_children_only_value_tree_shows_the_root_members_and_indents_nested_ones()
    {
        var cut = Render<BevToolsValueTree>(parameters => parameters
            .Add(p => p.Root, new SnapshotSample())
            .Add(p => p.Name, "SnapshotSample")
            .Add(p => p.Inspector, Session.Inspector)
            .Add(p => p.ChildrenOnly, true));

        var rows = cut.FindAll(".bev-vt-row");
        Assert.Contains(r => r.TextContent.Contains("Theme:", StringComparison.Ordinal) && r.GetAttribute("style")!.Contains("padding-left:calc(0 * var(--bev-indent))", StringComparison.Ordinal), rows);
        Assert.DoesNotContain(r => r.TextContent.Contains("SnapshotSample:", StringComparison.Ordinal), rows);

        rows.First(r => r.TextContent.Contains("Nested:", StringComparison.Ordinal)).QuerySelector(".bev-caret")!.Click();

        var depth = cut.FindAll(".bev-vt-row").First(r => r.TextContent.Contains("Depth:", StringComparison.Ordinal));
        Assert.Contains("padding-left:calc(1 * var(--bev-indent))", depth.GetAttribute("style")!, StringComparison.Ordinal);
    }

    private sealed class SnapshotSample
    {
        public string Theme { get; } = "dark";

        public NestedSample Nested { get; } = new();
    }

    private sealed class NestedSample
    {
        public int Depth { get; } = 2;
    }

    [TestMethod]
    public void Selecting_a_component_through_the_host_stops_capturing_the_previous_one()
    {
        var cut = RenderPanel();
        var first = Session.Components.Register(new ChildComponent(), typeof(ChildComponent), isBevTools: false, isHidden: false)!;
        var second = Session.Components.Register(new ChildComponent(), typeof(ChildComponent), isBevTools: false, isHidden: false)!;

        cut.InvokeAsync(() => cut.Instance.SelectComponent(first.InstanceId));
        Assert.IsTrue(first.CaptureState);
        cut.InvokeAsync(() => cut.Instance.SelectComponent(second.InstanceId));

        Assert.IsFalse(first.CaptureState);
        Assert.IsTrue(second.CaptureState);
    }

    [TestMethod]
    public void Browser_bridge_can_be_disabled_without_preventing_the_panel_from_rendering()
    {
        using var context = new BunitContext();
        context.Services.AddBitBevToolsServices(options =>
        {
            options.Enabled = true;
            options.EnableBrowserBridge = false;
            options.Ui.OpenByDefault = true;
        });
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var module = context.JSInterop.SetupModule("./_content/Bit.BevTools/bit-bevtools.js");
        module.Setup<string?>("loadPrefs", _ => true).SetResult("""{"theme":"Dark"}""");
        context.UseRenderer("WebAssembly");

        var cut = context.Render<BevToolsPanel>();
        var session = context.Services.GetRequiredService<BevToolsSession>();

        Assert.IsNotEmpty(cut.FindAll(".bev-panel"));
        Assert.IsFalse(session.Browser.BridgeAttached);
        Assert.AreEqual(BevToolsTheme.Dark, session.Ui.Theme);
        Assert.DoesNotContain(invocation => invocation.Identifier == "attach", module.Invocations);
        cut.InvokeAsync(cut.Instance.Toggle);
        Assert.Contains(invocation => invocation.Identifier == "savePrefs", module.Invocations);
    }

    [TestMethod]
    public void Interop_filter_treats_colon_identifiers_as_search_text()
    {
        var cut = RenderPanel();
        var record = new BevToolsJsInteropRecord
        {
            Id = Session.Interop.NextId(),
            At = DateTimeOffset.UtcNow,
            Direction = BevToolsJsInteropDirection.DotNetToJs,
            Identifier = "module:invoke",
            ComponentName = "CartWidget",
        };
        Session.Interop.Add(record);
        Session.Interop.Complete(record, 1, succeeded: true, error: null);
        cut.FindAll(".bev-tab").Single(tab => tab.TextContent.Trim() == "JS Interop").Click();

        cut.Find("input[aria-label='Filter JS interop calls']").Input("module:invoke");

        Assert.Contains("module:invoke", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("No JS interop calls captured", cut.Markup, StringComparison.Ordinal);
        cut.Find("input[aria-label='Filter JS interop calls']").Input("CartWidget");
        Assert.Contains("module:invoke", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>An application component nested in the framework components the panels also use.</summary>
    private sealed class AppHost : ComponentBase
    {
        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenComponent<CascadingValue<int>>(0);
            builder.AddComponentParameter(1, nameof(CascadingValue<int>.Value), 7);
            builder.AddComponentParameter(2, nameof(CascadingValue<int>.ChildContent), (RenderFragment)(b =>
            {
                b.OpenComponent<ChildComponent>(0);
                b.AddComponentParameter(1, nameof(ChildComponent.Text), "app");
                b.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    [TestMethod]
    public void Programmatic_navigation_is_not_parented_to_an_old_ui_event()
    {
        RenderPanel();
        Session.LastUiEventId = Session.Timeline.Record(new BevToolsEvent
        {
            Kind = BevToolsEventKind.UiEvent,
            Title = "old click",
        });

        Services.GetRequiredService<NavigationManager>().NavigateTo("/later");

        var navigation = Session.Timeline.Snapshot().Last(e => e.Kind == BevToolsEventKind.Navigation);
        Assert.IsNull(navigation.ParentEventId);
    }

    [TestMethod]
    public void Notifications_are_announced_and_leave_by_themselves()
    {
        var cut = RenderPanel();
        var region = cut.Find(".bev-notification");
        Assert.AreEqual("status", region.GetAttribute("role"), "the live region exists before anything is said in it");
        Assert.AreEqual("", region.TextContent);

        cut.InvokeAsync(() => cut.Instance.Notify("Session exported"));
        Assert.AreEqual("Session exported", cut.Find(".bev-notification").TextContent);

        Session.Ui.NotificationAt = DateTimeOffset.UtcNow - BevToolsUiState.NotificationLifetime - TimeSpan.FromSeconds(1);
        cut.WaitForAssertion(() => Assert.AreEqual("", cut.Find(".bev-notification").TextContent), TimeSpan.FromSeconds(3));
    }

    [TestMethod]
    public void A_navigation_to_a_path_contained_in_the_previous_one_is_recorded()
    {
        RenderPanel();
        var navigation = Services.GetRequiredService<NavigationManager>();

        navigation.NavigateTo("/products/1");
        navigation.NavigateTo("/products");
        navigation.NavigateTo("/");

        var titles = Session.Timeline.Snapshot().Where(e => e.Kind == BevToolsEventKind.Navigation).Select(e => e.Title).ToList();
        CollectionAssert.AreEqual(new[] { "Navigate to /products/1", "Navigate to /products", "Navigate to /" }, titles);
    }

    [TestMethod]
    public void A_navigation_the_framework_activity_recorded_absorbs_exactly_one_location_change()
    {
        RenderPanel();
        var navigation = Services.GetRequiredService<NavigationManager>();

        // What BevToolsActivityObserver records when the router's Navigate activity starts (.NET 10), before LocationChanged
        // reaches the panel.
        Session.LastNavigationEventId = Session.Timeline.Record(new BevToolsEvent { Kind = BevToolsEventKind.Navigation, Category = "navigation", Title = "Navigate to /products/{id}" });
        navigation.NavigateTo("/products/1");
        navigation.NavigateTo("/products/1#reviews");

        var titles = Session.Timeline.Snapshot().Where(e => e.Kind == BevToolsEventKind.Navigation).Select(e => e.Title).ToList();
        CollectionAssert.AreEqual(new[] { "Navigate to /products/{id}", "Navigate to /products/1#reviews" }, titles);
    }

    [TestMethod]
    public void Navigation_urls_are_redacted_at_capture_time()
    {
        RenderPanel();

        Services.GetRequiredService<NavigationManager>().NavigateTo("/reset-password?token=abc123&step=2");

        var navigation = Session.Timeline.Snapshot().Last(e => e.Kind == BevToolsEventKind.Navigation);
        Assert.AreEqual("Navigate to /reset-password?token=" + BevToolsRedactor.RedactedValue + "&step=2", navigation.Title);
        Assert.DoesNotContain("abc123", BevToolsSessionExporter.ToJson(Session), StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task A_panel_removed_while_its_module_is_imported_never_attaches()
    {
        var module = new RecordingModule();
        var import = new TaskCompletionSource<IJSObjectReference>();
        using var context = new BunitContext();
        context.Services.AddBitBevToolsServices(options => options.Enabled = true);
        context.Services.AddSingleton<IJSRuntime>(new DelayedImportRuntime(import.Task));
        context.UseRenderer("Server");
        var cut = context.Render<BevToolsPanel>();

        await cut.InvokeAsync(async () => await cut.Instance.DisposeAsync());
        await cut.InvokeAsync(() => import.SetResult(module));

        cut.WaitForAssertion(() => Assert.IsTrue(module.Disposed));
        Assert.IsEmpty(module.Calls);
        Assert.IsNull(context.Services.GetRequiredService<BevToolsSession>().Browser.BridgeError);
    }

    [TestMethod]
    public async Task A_panel_detaches_by_the_key_it_attached_with()
    {
        var module = JSInterop.SetupModule("./_content/Bit.BevTools/bit-bevtools.js");
        // Never answered: the panel goes away while attaching, when it has no target id to name yet.
        module.Setup<BevToolsBrowserSnapshot>("attach", _ => true);
        module.SetupVoid("detach", _ => true).SetVoidResult();
        var cut = Render<BevToolsPanel>();
        var options = module.Invocations["attach"].Single().Arguments[1]!;
        var key = (string)options.GetType().GetProperty("key")!.GetValue(options)!;

        await cut.InvokeAsync(async () => await cut.Instance.DisposeAsync());

        Assert.AreNotEqual("", key);
        CollectionAssert.AreEqual(new object[] { key }, module.Invocations["detach"].Single().Arguments.ToArray());
    }

    [TestMethod]
    public void The_badge_of_a_second_runtime_on_the_page_sits_above_the_first_ones()
    {
        var module = JSInterop.SetupModule("./_content/Bit.BevTools/bit-bevtools.js");
        module.Setup<BevToolsBrowserSnapshot>("attach", _ => true).SetResult(new BevToolsBrowserSnapshot { TargetId = "t2" });
        module.Setup<string?>("loadPrefs", _ => true).SetResult("""{"open":false}""");
        var cut = Render<BevToolsPanel>();
        cut.WaitForAssertion(() => Assert.IsNull(cut.Find(".bev-badge").GetAttribute("style")));

        Session.Browser.Targets = [new BevToolsTargetInfo { Id = "t1" }, new BevToolsTargetInfo { Id = "t2" }];
        cut.Render();
        Assert.AreEqual("--bev-badge-slot: 1", cut.Find(".bev-badge").GetAttribute("style"));

        // The first one left: its place is free.
        Session.Browser.Targets = [new BevToolsTargetInfo { Id = "t2" }];
        cut.Render();
        Assert.IsNull(cut.Find(".bev-badge").GetAttribute("style"));
    }

    private sealed class DelayedImportRuntime(Task<IJSObjectReference> import) : IJSRuntime
    {
        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => identifier == "import" ? (TValue)await import : default!;

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
    }

    private sealed class RecordingModule : IJSObjectReference
    {
        public List<string> Calls { get; } = [];

        public bool Disposed { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Calls.Add(identifier);
            return default;
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return default;
        }
    }

    [TestMethod]
    public void A_bridge_that_times_out_while_attaching_leaves_the_panel_working()
    {
        // An interop call that exceeds the timeout (the tab throttled, or paused in the browser's debugger) must not
        // escape OnAfterRenderAsync: on Blazor Server that would terminate the circuit.
        var module = JSInterop.SetupModule("./_content/Bit.BevTools/bit-bevtools.js");
        module.Setup<BevToolsBrowserSnapshot>("attach", _ => true).SetException(new TaskCanceledException("interop timed out"));

        var cut = Render<BevToolsPanel>();

        Assert.IsNotEmpty(cut.FindAll(".bev-panel"));
        Assert.AreEqual("interop timed out", Session.Browser.BridgeError);
        Assert.IsFalse(Session.Browser.BridgeAttached);
    }
}
