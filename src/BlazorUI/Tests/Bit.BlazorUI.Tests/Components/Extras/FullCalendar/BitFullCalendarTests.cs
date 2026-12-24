using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FullCalendar;

/// <summary>
/// Covers the rendered surface of the ReadOnly and Views parameters: which affordances reach the
/// DOM, and which ones stay out of reach of the pointer and the keyboard.
/// </summary>
[TestClass]
public class BitFullCalendarTests : BunitTestContext
{
    [TestMethod]
    public void BitFullCalendarEventTemplateHostShouldRenderNothingWithoutAnEventOrATemplate()
    {
        // Only a calendar renders the host, always with both; written without them it draws nothing rather than throw.
        var bare = RenderComponent<_BitFcEventTemplateHost>();
        var noEvent = RenderComponent<_BitFcEventTemplateHost>(parameters =>
            parameters.Add(p => p.Template, (RenderFragment<BitFullCalendarEvent>)(e => builder => builder.AddContent(0, "drawn"))));

        Assert.AreEqual("", bare.Markup.Trim());
        Assert.AreEqual("", noEvent.Markup.Trim());
    }

    private const string AddButtonSelector = ".bit-bfc-header-right .bit-bfc-btn-primary";

    // "Today" is read once per test, and every calendar the test renders reads the same day off a clock pinned to its
    // noon. A test reading DateTime.Today and a calendar reading it again could otherwise fall on two sides of midnight,
    // opening the calendar on another day than the one the test put its events on and asserts. A clock standing on a
    // whole minute also keeps the now indicator's timer, which ticks on the next minute, from re-rendering mid-test.
    private DateTime Today { get; } = DateTime.Today;

    [TestInitialize]
    public void PinTheClock()
    {
        // Handed down the way an app hands its users' clock to every calendar, so no render below has to carry it.
        Context.RenderTree.Add<CascadingValue<BitFullCalendarParams>>(parameters => parameters
            .Add(p => p.Name, BitFullCalendarParams.ParamName)
            .Add(p => p.IsFixed, true)
            .Add(p => p.Value, new BitFullCalendarParams { TimeProvider = new FixedTimeProvider(Today.AddHours(12)) }));
    }

    private List<BitFullCalendarEvent> Events()
    {
        var today = Today;
        return
        [
            new() { Id = "1", Title = "Standup", Description = "Daily sync", StartDate = today.AddHours(9), EndDate = today.AddHours(10) }
        ];
    }

    private static List<BitFullCalendarResource> Resources() =>
    [
        new() { Id = "r1", Title = "Room 1" }
    ];

    /// <summary>
    /// Renders a calendar over the shared event, carrying only the parameters the caller asks for so
    /// each test reads as the configuration it is about. Tests that bind a parameter or hook a
    /// callback build their own parameter set instead.
    /// </summary>
    private IRenderedComponent<BitFullCalendar> RenderCalendar(bool readOnly = false,
                                                               BitFullCalendarView? defaultView = null,
                                                               IReadOnlyList<BitFullCalendarView>? views = null,
                                                               bool resources = false,
                                                               BitFullCalendarMode? defaultMode = null)
    {
        return RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());

            if (readOnly)
            {
                parameters.Add(p => p.ReadOnly, true);
            }

            if (defaultView is not null)
            {
                parameters.Add(p => p.DefaultView, defaultView);
            }

            if (views is not null)
            {
                parameters.Add(p => p.Views, views);
            }

            if (resources)
            {
                parameters.Add(p => p.Resources, Resources());
            }

            if (defaultMode is not null)
            {
                parameters.Add(p => p.DefaultMode, defaultMode);
            }
        });
    }

    #region ReadOnly

    [TestMethod]
    public void BitFullCalendarShouldRenderTheAddAffordancesByDefault()
    {
        var component = RenderCalendar();

        Assert.IsFalse(component.Find(".bit-bfc").ClassList.Contains("bit-bfc-readonly"));
        Assert.AreEqual(1, component.FindAll(AddButtonSelector).Count);
        Assert.IsTrue(component.FindAll(".bit-bfc-cell-add-hint").Count > 0);
    }

    [TestMethod]
    public void BitFullCalendarReadOnlyShouldHideTheAddButtonAndCellHints()
    {
        var component = RenderCalendar(readOnly: true);

        Assert.IsTrue(component.Find(".bit-bfc").ClassList.Contains("bit-bfc-readonly"));
        Assert.AreEqual(0, component.FindAll(AddButtonSelector).Count);
        Assert.AreEqual(0, component.FindAll(".bit-bfc-cell-add-hint").Count);
    }

    [TestMethod]
    public void BitFullCalendarReadOnlyShouldKeepNavigationAndFiltering()
    {
        var component = RenderCalendar(readOnly: true);

        // Everything that does not modify events has to survive read-only.
        Assert.AreEqual(5, component.FindAll(".bit-bfc-view-tab").Count);
        Assert.IsNotNull(component.Find(".bit-bfc-header-left"));
        Assert.IsTrue(component.FindAll(".bit-bfc-header-right .bit-bfc-dropdown").Count > 0);
    }

    [TestMethod]
    public void BitFullCalendarReadOnlyShouldMakeMonthEventsNonDraggable()
    {
        var editable = RenderCalendar();
        Assert.AreEqual("true", editable.Find(".bit-bfc-event-badge").GetAttribute("draggable"));

        var readOnly = RenderCalendar(readOnly: true);

        Assert.AreEqual("false", readOnly.Find(".bit-bfc-event-badge").GetAttribute("draggable"));
    }

    [TestMethod]
    public void BitFullCalendarReadOnlyShouldNotOpenTheAddDialogFromAMonthCell()
    {
        var component = RenderCalendar(readOnly: true);

        component.Find(".bit-bfc-month-cell").Click();

        // The add/edit dialog is the only one carrying form fields.
        Assert.AreEqual(0, component.FindAll(".bit-bfc-field").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldOpenTheAddDialogFromAMonthCellWhenEditable()
    {
        var component = RenderCalendar();

        component.Find(".bit-bfc-month-cell").Click();

        Assert.IsTrue(component.FindAll(".bit-bfc-field").Count > 0);
    }

    [TestMethod]
    public void BitFullCalendarReadOnlyShouldNotRaiseOnAddClick()
    {
        var editableClicks = 0;
        var editable = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.OnAddClick, EventCallback.Factory.Create<BitFullCalendarEvent?>(this, _ => editableClicks++));
        });
        editable.Find(".bit-bfc-month-cell").Click();
        Assert.AreEqual(1, editableClicks);

        var readOnlyClicks = 0;
        var readOnly = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.OnAddClick, EventCallback.Factory.Create<BitFullCalendarEvent?>(this, _ => readOnlyClicks++));
        });
        readOnly.Find(".bit-bfc-month-cell").Click();

        Assert.AreEqual(0, readOnlyClicks);
    }

    [TestMethod]
    public void BitFullCalendarReadOnlyShouldDropEditAndDeleteFromTheEventDetails()
    {
        var editable = RenderCalendar();
        editable.Find(".bit-bfc-event-badge").Click();
        Assert.AreEqual(1, editable.FindAll(".bit-bfc-dialog-footer .bit-bfc-btn-danger").Count);
        Assert.AreEqual(3, editable.FindAll(".bit-bfc-dialog-footer button").Count);

        var readOnly = RenderCalendar(readOnly: true);
        readOnly.Find(".bit-bfc-event-badge").Click();

        // The details stay readable; only the mutating actions go, leaving Close on its own.
        Assert.IsNotNull(readOnly.Find(".bit-bfc-dialog"));
        Assert.AreEqual(0, readOnly.FindAll(".bit-bfc-dialog-footer .bit-bfc-btn-danger").Count);
        Assert.AreEqual(1, readOnly.FindAll(".bit-bfc-dialog-footer button").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldCloseAnOpenEditDialogWhenReadOnlyIsTurnedOn()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
        });

        component.Find(".bit-bfc-event-badge").Click();
        // Details footer while editable: Edit, Delete, Close.
        component.FindAll(".bit-bfc-dialog-footer button")[0].Click();
        // The edit dialog opens on top of the details dialog, and it owns the only Save button.
        Assert.AreEqual(2, component.FindAll(".bit-bfc-dialog").Count);
        Assert.AreEqual(1, component.FindAll(".bit-bfc-dialog-footer .bit-bfc-btn-primary").Count);

        // Read-only arrives while the form is open: every entry point only checks read-only when it
        // opens the dialog, so the open form has to close itself instead of staying live.
        component.Render(parameters => parameters.Add(p => p.ReadOnly, true));

        Assert.AreEqual(1, component.FindAll(".bit-bfc-dialog").Count);
        Assert.AreEqual(0, component.FindAll(".bit-bfc-dialog-footer .bit-bfc-btn-primary").Count);
        Assert.AreEqual(0, changes.Count);
    }

    [TestMethod]
    public void BitFullCalendarReadOnlyShouldStripTheHourSlotButtonSemantics()
    {
        var editable = RenderCalendar(defaultView: BitFullCalendarView.Day);
        var editableSlot = editable.Find(".bit-bfc-hour-slot");
        Assert.AreEqual("button", editableSlot.GetAttribute("role"));
        Assert.AreEqual("0", editableSlot.GetAttribute("tabindex"));

        var readOnly = RenderCalendar(readOnly: true, defaultView: BitFullCalendarView.Day);

        // An inert slot must not be announced or reachable by keyboard.
        var readOnlySlot = readOnly.Find(".bit-bfc-hour-slot");
        Assert.IsNull(readOnlySlot.GetAttribute("role"));
        Assert.IsNull(readOnlySlot.GetAttribute("tabindex"));
        Assert.IsNull(readOnlySlot.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitFullCalendarReadOnlyShouldRemoveTheResizeHandles()
    {
        var editable = RenderCalendar(defaultView: BitFullCalendarView.Day);
        Assert.AreEqual(2, editable.FindAll(".bit-bfc-resize-handle").Count);

        var readOnly = RenderCalendar(readOnly: true, defaultView: BitFullCalendarView.Day);

        Assert.AreEqual(0, readOnly.FindAll(".bit-bfc-resize-handle").Count);
        Assert.AreEqual("false", readOnly.Find(".bit-bfc-event-block").GetAttribute("draggable"));
    }

    [TestMethod]
    public async Task BitFullCalendarShouldNotResumeADayResizeThatCrossedAReadOnlySwitch()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
        });

        var block = component.FindComponent<_BitFcEventBlock>().Instance;
        await component.InvokeAsync(() => block.OnResizeStart("bottom"));
        await component.InvokeAsync(() => block.OnResizeMove("bottom", 60));
        Assert.AreEqual(1, component.FindAll(".bit-bfc-resize-preview").Count);

        // Read-only lands mid-gesture: the preview goes away and the gesture is cancelled outright.
        component.Render(parameters => parameters.Add(p => p.ReadOnly, true));
        Assert.AreSame(block, component.FindComponent<_BitFcEventBlock>().Instance);
        await component.InvokeAsync(() => block.OnResizeMove("bottom", 90));
        Assert.AreEqual(0, component.FindAll(".bit-bfc-resize-preview").Count);

        // Read-only switched back off before the pointer is released: the cancelled gesture must not
        // pick up again, so neither the remaining moves nor the release may change the event.
        component.Render(parameters => parameters.Add(p => p.ReadOnly, false));
        await component.InvokeAsync(() => block.OnResizeMove("bottom", 120));
        await component.InvokeAsync(block.OnResizeEnd);

        Assert.AreEqual(0, changes.Count);
        Assert.AreEqual(0, component.FindAll(".bit-bfc-resize-preview").Count);

        // A brand new gesture still resizes: cancelling must not wedge the block.
        await component.InvokeAsync(() => block.OnResizeStart("bottom"));
        await component.InvokeAsync(() => block.OnResizeMove("bottom", 60));
        await component.InvokeAsync(block.OnResizeEnd);

        Assert.AreEqual(1, changes.Count);
        Assert.AreEqual(BitFullCalendarChangeSource.Resize, changes[0].Source);
    }

    [TestMethod]
    public void BitFullCalendarShouldShowTheFirstOfADuplicateResourceIdInsteadOfThrowing()
    {
        // Resource ids key the timeline rows, so a later resource of an id is left out - and reported once, not on every
        // parameter pass - rather than thrown on out of the calendar's lifecycle.
        var log = TestMisuseLog.AddTo(Services);
        var resources = new List<BitFullCalendarResource>
        {
            new() { Id = "r1", Title = "Room 1" },
            new() { Id = "r1", Title = "Room 1 again" },
            null!,
            new() { Id = "r2", Title = "Room 2" },
        };

        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Resources, resources);
            parameters.Add(p => p.DefaultMode, BitFullCalendarMode.Timeline);
        });

        CollectionAssert.AreEqual(new[] { "Room 1", "Room 2" }, component.Instance.State.Resources.Select(r => r.Title).ToArray());

        component.Render(parameters => parameters.Add(p => p.ReadOnly, true));

        Assert.AreEqual(1, log.Warnings.Count(w => w.Contains(nameof(BitFullCalendar.Resources), StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task BitFullCalendarShouldNotResumeATimelineResizeThatCrossedAReadOnlySwitch()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Resources, Resources());
            parameters.Add(p => p.DefaultMode, BitFullCalendarMode.Timeline);
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
        });

        var block = component.FindComponent<_BitFcTimelineEventBlock>().Instance;
        await component.InvokeAsync(() => block.OnResizeStart("end"));
        await component.InvokeAsync(() => block.OnResizeMove("end", 200));
        Assert.AreEqual(1, component.FindAll(".bit-bfc-resize-preview").Count);

        component.Render(parameters => parameters.Add(p => p.ReadOnly, true));
        Assert.AreSame(block, component.FindComponent<_BitFcTimelineEventBlock>().Instance);
        await component.InvokeAsync(() => block.OnResizeMove("end", 240));
        Assert.AreEqual(0, component.FindAll(".bit-bfc-resize-preview").Count);

        component.Render(parameters => parameters.Add(p => p.ReadOnly, false));
        await component.InvokeAsync(() => block.OnResizeMove("end", 280));
        await component.InvokeAsync(block.OnResizeEnd);

        Assert.AreEqual(0, changes.Count);
        Assert.AreEqual(0, component.FindAll(".bit-bfc-resize-preview").Count);

        await component.InvokeAsync(() => block.OnResizeStart("end"));
        await component.InvokeAsync(() => block.OnResizeMove("end", 200));
        await component.InvokeAsync(block.OnResizeEnd);

        Assert.AreEqual(1, changes.Count);
        Assert.AreEqual(BitFullCalendarChangeSource.Resize, changes[0].Source);
    }

    [TestMethod]
    public void BitFullCalendarReadOnlyShouldStripTheTimelineSlotButtonSemantics()
    {
        var editable = RenderCalendar(defaultView: BitFullCalendarView.Day, resources: true, defaultMode: BitFullCalendarMode.Timeline);
        Assert.AreEqual("button", editable.Find(".bit-bfc-tl-cell-slot").GetAttribute("role"));
        Assert.IsTrue(editable.FindAll(".bit-bfc-cell-add-hint").Count > 0);

        var readOnly = RenderCalendar(readOnly: true, defaultView: BitFullCalendarView.Day, resources: true, defaultMode: BitFullCalendarMode.Timeline);

        var slot = readOnly.Find(".bit-bfc-tl-cell-slot");
        Assert.IsNull(slot.GetAttribute("role"));
        Assert.IsNull(slot.GetAttribute("tabindex"));
        Assert.AreEqual(0, readOnly.FindAll(".bit-bfc-cell-add-hint").Count);
        Assert.AreEqual("false", readOnly.Find(".bit-bfc-timeline-event").GetAttribute("draggable"));
    }

    [TestMethod]
    public void BitFullCalendarShouldRestoreTheAffordancesWhenReadOnlyIsTurnedOff()
    {
        var component = RenderCalendar(readOnly: true);
        Assert.AreEqual(0, component.FindAll(AddButtonSelector).Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.ReadOnly, false);
        });

        Assert.AreEqual(1, component.FindAll(AddButtonSelector).Count);
        Assert.AreEqual("true", component.Find(".bit-bfc-event-badge").GetAttribute("draggable"));
        Assert.IsFalse(component.Find(".bit-bfc").ClassList.Contains("bit-bfc-readonly"));
    }

    #endregion

    #region Views

    [TestMethod]
    public void BitFullCalendarShouldRenderEveryViewTabByDefault()
    {
        var component = RenderCalendar();

        var labels = component.FindAll(".bit-bfc-view-tab").Select(t => t.TextContent.Trim()).ToArray();

        CollectionAssert.AreEqual(new[] { "Day", "Week", "Month", "Year", "Agenda" }, labels);
    }

    [TestMethod]
    public void BitFullCalendarViewsShouldRestrictAndOrderTheTabs()
    {
        var component = RenderCalendar(views: [BitFullCalendarView.Agenda, BitFullCalendarView.Week]);

        var labels = component.FindAll(".bit-bfc-view-tab").Select(t => t.TextContent.Trim()).ToArray();

        CollectionAssert.AreEqual(new[] { "Agenda", "Week" }, labels);
    }

    [TestMethod]
    public void BitFullCalendarViewsShouldCollapseTheTabStripForASingleView()
    {
        var component = RenderCalendar(views: [BitFullCalendarView.Month]);

        Assert.AreEqual(0, component.FindAll(".bit-bfc-view-tabs").Count);
        Assert.IsNotNull(component.Find(".bit-bfc-month"));
    }

    [TestMethod]
    public void BitFullCalendarViewsShouldClampTheActiveViewIntoTheAllowedSet()
    {
        var component = RenderCalendar(views: [BitFullCalendarView.Agenda, BitFullCalendarView.Week]);

        // Month is the component default and is excluded here, so the first allowed view renders.
        Assert.AreEqual(BitFullCalendarView.Agenda, component.Instance.View);
        Assert.IsNotNull(component.Find(".bit-bfc-agenda"));
    }

    [TestMethod]
    public void BitFullCalendarViewsShouldClampAnExcludedDefaultView()
    {
        var component = RenderCalendar(defaultView: BitFullCalendarView.Year,
                                       views: [BitFullCalendarView.Week, BitFullCalendarView.Day]);

        Assert.AreEqual(BitFullCalendarView.Week, component.Instance.View);
    }

    [TestMethod]
    public void BitFullCalendarViewsShouldClampAndPushBackAnExcludedBoundView()
    {
        var view = BitFullCalendarView.Year;

        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Views, [BitFullCalendarView.Week, BitFullCalendarView.Day]);
            parameters.Bind(p => p.View, view, v => view = v);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(BitFullCalendarView.Week, view);
            Assert.AreEqual(BitFullCalendarView.Week, component.Instance.View);
        });
    }

    [TestMethod]
    public void BitFullCalendarViewsShouldPushBackAnExcludedBoundViewThatClampsToTheActiveView()
    {
        var view = BitFullCalendarView.Agenda;

        // Month is both the active view and the clamp target here, so the state reports no change at
        // all - the excluded bound value still has to be corrected.
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Views, [BitFullCalendarView.Month, BitFullCalendarView.Week]);
            parameters.Bind(p => p.View, view, v => view = v);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(BitFullCalendarView.Month, view);
            Assert.AreEqual(BitFullCalendarView.Month, component.Instance.View);
            Assert.IsNotNull(component.Find(".bit-bfc-month"));
        });
    }

    [TestMethod]
    public void BitFullCalendarViewsShouldPushBackARefusedBoundTimelineMode()
    {
        var mode = BitFullCalendarMode.Timeline;

        // No allowed view supports the timeline layout, so the refused mode resolves to the Event mode
        // that is already active and the binding has to be corrected without a state change to react to.
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Resources, Resources());
            parameters.Add(p => p.Views, [BitFullCalendarView.Year, BitFullCalendarView.Agenda]);
            parameters.Bind(p => p.Mode, mode, m => mode = m);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(BitFullCalendarMode.Event, mode);
            Assert.AreEqual(BitFullCalendarMode.Event, component.Instance.Mode);
        });
    }

    [TestMethod]
    public void BitFullCalendarViewTabShouldSwitchTheRenderedView()
    {
        var component = RenderCalendar(views: [BitFullCalendarView.Month, BitFullCalendarView.Agenda]);
        Assert.IsNotNull(component.Find(".bit-bfc-month"));

        component.FindAll(".bit-bfc-view-tab")[1].Click();

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(BitFullCalendarView.Agenda, component.Instance.View);
            Assert.IsNotNull(component.Find(".bit-bfc-agenda"));
        });
    }

    [TestMethod]
    public void BitFullCalendarViewsShouldMakeTheYearDrillDownStayPutWhenMonthIsExcluded()
    {
        var component = RenderCalendar(views: [BitFullCalendarView.Year, BitFullCalendarView.Day]);
        Assert.AreEqual(BitFullCalendarView.Year, component.Instance.View);

        component.Find(".bit-bfc-year-month-title").Click();

        // Month is excluded, so drilling into it must not land on some other allowed view either.
        component.WaitForAssertion(() => Assert.AreEqual(BitFullCalendarView.Year, component.Instance.View));
    }

    [TestMethod]
    public void BitFullCalendarViewsShouldStillDrillIntoTheMonthWhenItIsAllowed()
    {
        var component = RenderCalendar(defaultView: BitFullCalendarView.Year);

        component.Find(".bit-bfc-year-month-title").Click();

        component.WaitForAssertion(() => Assert.AreEqual(BitFullCalendarView.Month, component.Instance.View));
    }

    [TestMethod]
    public void BitFullCalendarViewsShouldHideTheModeTabsWhenNoViewSupportsTheTimeline()
    {
        var withTimeline = RenderCalendar(resources: true);
        Assert.AreEqual(1, withTimeline.FindAll(".bit-bfc-mode-tabs").Count);

        var withoutTimeline = RenderCalendar(views: [BitFullCalendarView.Year, BitFullCalendarView.Agenda], resources: true);

        Assert.AreEqual(0, withoutTimeline.FindAll(".bit-bfc-mode-tabs").Count);
    }

    [TestMethod]
    public void BitFullCalendarViewsShouldIgnoreAnExcludedTimelineModeDefault()
    {
        var component = RenderCalendar(views: [BitFullCalendarView.Year, BitFullCalendarView.Agenda],
                                       resources: true,
                                       defaultMode: BitFullCalendarMode.Timeline);

        Assert.AreEqual(BitFullCalendarMode.Event, component.Instance.Mode);
        Assert.AreEqual(BitFullCalendarView.Year, component.Instance.View);
    }

    [TestMethod]
    public void BitFullCalendarViewsShouldIntersectWithTheTimelineLayouts()
    {
        var component = RenderCalendar(views: [BitFullCalendarView.Agenda, BitFullCalendarView.Week, BitFullCalendarView.Day],
                                       resources: true,
                                       defaultMode: BitFullCalendarMode.Timeline);

        var labels = component.FindAll(".bit-bfc-view-tab").Select(t => t.TextContent.Trim()).ToArray();

        // Agenda is allowed but the timeline cannot lay it out, so only the supported ones remain.
        CollectionAssert.AreEqual(new[] { "Week", "Day" }, labels);
    }

    [TestMethod]
    public void BitFullCalendarViewsShouldReactToALaterChange()
    {
        var component = RenderCalendar();
        Assert.AreEqual(5, component.FindAll(".bit-bfc-view-tab").Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Views, [BitFullCalendarView.Day, BitFullCalendarView.Week]);
        });

        Assert.AreEqual(2, component.FindAll(".bit-bfc-view-tab").Count);
        Assert.AreEqual(BitFullCalendarView.Day, component.Instance.View);
    }

    // Syncing the views, the resources or the read-only flag changes the state ahead of the bound
    // values; the reconciliation that change raises must not write the state's defaults back over them.

    [TestMethod]
    public void BitFullCalendarShouldOpenOnABoundViewTheViewsAllow()
    {
        var view = BitFullCalendarView.Week;

        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Views, [BitFullCalendarView.Day, BitFullCalendarView.Week, BitFullCalendarView.Month]);
            parameters.Bind(p => p.View, view, v => view = v);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(BitFullCalendarView.Week, component.Instance.State.View);
            Assert.AreEqual(BitFullCalendarView.Week, view, "the binding keeps its starting value");
        });
    }

    [TestMethod]
    public void BitFullCalendarShouldOpenOnABoundTimelineMode()
    {
        var mode = BitFullCalendarMode.Timeline;

        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Resources, Resources());
            parameters.Bind(p => p.Mode, mode, m => mode = m);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(BitFullCalendarMode.Timeline, component.Instance.State.Mode);
            Assert.AreEqual(BitFullCalendarMode.Timeline, mode, "the binding keeps its starting value");
        });
    }

    [TestMethod]
    public void BitFullCalendarShouldOpenOnABoundDateTheViewsAllow()
    {
        // Captured once, so a run crossing midnight still compares against the date it bound.
        var expected = Today.AddDays(40);
        var date = expected;

        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Views, [BitFullCalendarView.Day, BitFullCalendarView.Week]);
            parameters.Bind(p => p.Date, date, d => date = d);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(expected, component.Instance.State.SelectedDate);
            Assert.AreEqual(expected, date, "the binding keeps its starting value");
        });
    }

    [TestMethod]
    public void BitFullCalendarShouldOpenAReadOnlyCalendarOnItsBoundView()
    {
        var view = BitFullCalendarView.Week;

        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Bind(p => p.View, view, v => view = v);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(BitFullCalendarView.Week, component.Instance.State.View);
            Assert.AreEqual(BitFullCalendarView.Week, view, "the binding keeps its starting value");
        });
    }

    [TestMethod]
    public void BitFullCalendarShouldApplyABoundViewThatChangesWithTheEvents()
    {
        var view = BitFullCalendarView.Month;

        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Bind(p => p.View, view, v => view = v);
        });

        // A parent replacing its events and moving the bound view in the same render.
        view = BitFullCalendarView.Week;
        component.Render(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Bind(p => p.View, view, v => view = v);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(BitFullCalendarView.Week, component.Instance.State.View);
            Assert.AreEqual(BitFullCalendarView.Week, view, "the binding keeps the new value");
        });
    }

    [TestMethod]
    public void BitFullCalendarShouldNotReportAChangeForABoundViewItOpensOn()
    {
        var view = BitFullCalendarView.Week;
        var pushed = new List<BitFullCalendarView>();
        var raised = 0;

        RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Views, [BitFullCalendarView.Day, BitFullCalendarView.Week, BitFullCalendarView.Month]);
            parameters.Bind(p => p.View, view, v =>
            {
                pushed.Add(v);
                view = v;
            });
            parameters.Add(p => p.OnViewChange, (BitFullCalendarView _) => raised++);
        });

        // Not even for a moment: the views synced ahead of the bound view must not hand the binding
        // the view the state started on.
        CollectionAssert.AreEqual(new List<BitFullCalendarView>(), pushed, "the binding was handed a view it never asked for");
        Assert.AreEqual(0, raised, "applying the bound value is not a change the user made");
    }

    [TestMethod]
    public void BitFullCalendarShouldAnnounceAParameterPassOnce()
    {
        var view = BitFullCalendarView.Month;

        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Bind(p => p.View, view, v => view = v);
        });

        var announced = 0;
        component.Instance.State.OnStateChanged += () => announced++;

        // Events, resources, views, read-only and the view itself all change in one pass.
        view = BitFullCalendarView.Week;
        component.Render(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Resources, Resources());
            parameters.Add(p => p.Views, [BitFullCalendarView.Day, BitFullCalendarView.Week]);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Bind(p => p.View, view, v => view = v);
        });

        Assert.AreEqual(1, announced, "a subscriber sees the intermediate states of one parameter pass");
        Assert.AreEqual(BitFullCalendarView.Week, component.Instance.State.View);
    }

    [TestMethod]
    public void BitFullCalendarShouldSurfaceAFailureOfTheBindingItReconcilesWith()
    {
        // A bound view the views exclude is corrected back into the binding by the reconciliation of
        // the pass, so a handler that fails there fails the render instead of vanishing.
        var failure = Assert.ThrowsExactly<InvalidOperationException>(() => RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Views, [BitFullCalendarView.Day, BitFullCalendarView.Week]);
            parameters.Add(p => p.View, BitFullCalendarView.Month);
            parameters.Add(p => p.ViewChanged, EventCallback.Factory.Create<BitFullCalendarView>(this, (BitFullCalendarView _) => throw new InvalidOperationException("binding")));
        }));

        Assert.AreEqual("binding", failure.Message);
    }

    #endregion

    #region Settings round-trip

    private IRenderedComponent<BitFullCalendar> RenderWithSettings(BitFullCalendarSettings settings,
                                                                   BitFullCalendarView? defaultView = null)
    {
        return RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Settings, settings);
            if (defaultView is not null)
            {
                parameters.Add(p => p.DefaultView, defaultView);
            }
        });
    }

    /// <summary>The toggle buttons of the settings panel, in the order the panel renders them.</summary>
    private static IReadOnlyList<AngleSharp.Dom.IElement> OpenSettingsMenu(IRenderedComponent<BitFullCalendar> component)
    {
        component.Find(".bit-bfc-dropdown > button").Click();
        return component.FindAll(".bit-bfc-dropdown-menu button.bit-bfc-dropdown-item");
    }

    [TestMethod]
    public void BitFullCalendarShouldNotRevertAUserSettingOnTheNextParameterPass()
    {
        // The regression this guards: re-applying every Settings value on each parameter pass would
        // undo whatever the user had just picked in the panel as soon as the parent re-rendered.
        var settings = new BitFullCalendarSettings();
        var component = RenderWithSettings(settings);
        Assert.IsTrue(component.Instance.State.Use24HourFormat);

        OpenSettingsMenu(component)[1].Click();
        Assert.IsFalse(component.Instance.State.Use24HourFormat);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Settings, settings);
        });

        Assert.IsFalse(component.Instance.State.Use24HourFormat, "a parent re-render must not revert the user's choice");
    }

    [TestMethod]
    public void BitFullCalendarShouldWriteAUserSettingBackOntoTheSettingsInstance()
    {
        var settings = new BitFullCalendarSettings();
        var component = RenderWithSettings(settings);

        OpenSettingsMenu(component)[4].Click();

        Assert.IsTrue(component.Instance.State.ShowWeekNumbers);
        Assert.IsTrue(settings.ShowWeekNumbers, "the panel's choice belongs on the consumer's own object");
    }

    [TestMethod]
    public void BitFullCalendarShouldApplyAConsumerSettingChangeMadeInPlace()
    {
        var settings = new BitFullCalendarSettings();
        var component = RenderWithSettings(settings);
        Assert.AreEqual(30, component.Instance.State.SlotDurationMinutes);

        settings.SlotDurationMinutes = 15;
        component.Render(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Settings, settings);
        });

        Assert.AreEqual(15, component.Instance.State.SlotDurationMinutes);
    }

    #endregion

    #region Time grid shape

    [TestMethod]
    public void BitFullCalendarShouldRenderOnlyTheVisibleHours()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 18 },
            BitFullCalendarView.Day);

        Assert.AreEqual(10, component.FindAll(".bit-bfc-hour-row").Count);
        Assert.AreEqual(10, component.FindAll(".bit-bfc-time-slot-label").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldRenderEveryHourByDefault()
    {
        var component = RenderCalendar(defaultView: BitFullCalendarView.Day);

        Assert.AreEqual(24, component.FindAll(".bit-bfc-hour-row").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldSplitEachHourIntoTheConfiguredSlots()
    {
        var half = RenderWithSettings(
            new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 10 },
            BitFullCalendarView.Day);
        // Two hours × (one leading slot + one trailing slot).
        Assert.AreEqual(2, half.FindAll(".bit-bfc-hour-slot").Count);
        Assert.AreEqual(2, half.FindAll(".bit-bfc-hour-row-half").Count);

        var quarter = RenderWithSettings(
            new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 10, SlotDurationMinutes = 15 },
            BitFullCalendarView.Day);

        Assert.AreEqual(2, quarter.FindAll(".bit-bfc-hour-slot").Count);
        Assert.AreEqual(6, quarter.FindAll(".bit-bfc-hour-row-half").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldRenderOneHourSlotForAHourLongSlotDuration()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 12, SlotDurationMinutes = 60 },
            BitFullCalendarView.Day);

        Assert.AreEqual(4, component.FindAll(".bit-bfc-hour-slot").Count);
        Assert.AreEqual(0, component.FindAll(".bit-bfc-hour-row-half").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldNotRenderTheNowIndicatorOnAnotherDay()
    {
        var today = RenderCalendar(defaultView: BitFullCalendarView.Day);
        Assert.AreEqual(1, today.FindAll(".bit-bfc-timeline").Count);

        var otherDay = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.DefaultDate, Today.AddDays(3));
        });

        Assert.AreEqual(0, otherDay.FindAll(".bit-bfc-timeline").Count, "\"now\" only exists on today's column");
    }

    [TestMethod]
    public void BitFullCalendarShouldDropTheNowIndicatorWhenItIsTurnedOff()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { ShowCurrentTimeIndicator = false },
            BitFullCalendarView.Day);

        Assert.AreEqual(0, component.FindAll(".bit-bfc-timeline").Count);
    }

    #endregion

    #region Work week and week numbers

    [TestMethod]
    public void BitFullCalendarHiddenDaysShouldNarrowTheMonthGrid()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { HiddenDays = [DayOfWeek.Saturday, DayOfWeek.Sunday] });

        Assert.AreEqual(5, component.FindAll(".bit-bfc-month-header-cell").Count);
        Assert.AreEqual(0, component.FindAll(".bit-bfc-month-cell").Count % 5);
    }

    [TestMethod]
    public void BitFullCalendarHiddenDaysShouldNarrowTheWeekGrid()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { HiddenDays = [DayOfWeek.Saturday, DayOfWeek.Sunday] },
            BitFullCalendarView.Week);

        Assert.AreEqual(5, component.FindAll(".bit-bfc-week-header-day").Count);
        Assert.AreEqual(5, component.FindAll(".bit-bfc-week-day-col").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldKeepSevenColumnsByDefault()
    {
        var component = RenderCalendar();

        Assert.AreEqual(7, component.FindAll(".bit-bfc-month-header-cell").Count);
    }

    [TestMethod]
    public void BitFullCalendarFirstDayOfWeekShouldOverrideTheCulture()
    {
        var component = RenderWithSettings(new BitFullCalendarSettings { FirstDayOfWeek = DayOfWeek.Wednesday });

        Assert.AreEqual(DayOfWeek.Wednesday, component.Instance.State.FirstDayOfWeek);
    }

    [TestMethod]
    public void BitFullCalendarShouldRenderWeekNumbersOnlyWhenAskedTo()
    {
        var without = RenderCalendar();
        Assert.AreEqual(0, without.FindAll(".bit-bfc-weeknum-cell").Count);

        var with = RenderWithSettings(new BitFullCalendarSettings { ShowWeekNumbers = true });

        // One rail cell per rendered week row.
        Assert.IsTrue(with.FindAll(".bit-bfc-weeknum-cell").Count >= 4);
    }

    [TestMethod]
    public void BitFullCalendarShouldRenderTheWeekNumberInTheWeekViewGutter()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { ShowWeekNumbers = true },
            BitFullCalendarView.Week);

        var weekNumber = BitFullCalendarHelpers.GetWeekNumberForRow(Today, component.Instance.State.Culture);
        var cell = component.Find(".bit-bfc-week-header-time .bit-bfc-weeknum-cell");

        // The short form is what is seen; the spoken form travels as hidden text, since a role-less span's name is not read.
        Assert.AreEqual($"W{weekNumber}", cell.QuerySelector("[aria-hidden='true']")!.TextContent.Trim());
        Assert.AreEqual($"Week {weekNumber}", cell.QuerySelector(".bit-bfc-sr-only")!.TextContent.Trim());
        Assert.IsNull(cell.GetAttribute("aria-label"));
    }

    #endregion

    #region All-day events

    private List<BitFullCalendarEvent> AllDayEvents()
    {
        var today = Today;
        return
        [
            new() { Id = "timed", Title = "Standup", StartDate = today.AddHours(9), EndDate = today.AddHours(10) },
            new() { Id = "allday", Title = "Holiday", StartDate = today, EndDate = today.AddDays(1), IsAllDay = true }
        ];
    }

    [TestMethod]
    public void BitFullCalendarShouldRenderAnAllDayEventInTheAllDayRow()
    {
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, AllDayEvents());
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
        });

        // The timed event owns the only block on the hour grid; the all-day one sits above it.
        Assert.AreEqual(1, component.FindAll(".bit-bfc-event-block").Count);
        Assert.AreEqual(1, component.FindAll(".bit-bfc-multiday-row .bit-bfc-event-badge").Count);
        Assert.IsTrue(component.Find(".bit-bfc-multiday-row .bit-bfc-event-badge").ClassList.Contains("bit-bfc-event-allday"));
    }

    [TestMethod]
    public void BitFullCalendarShouldLabelAnAllDayBadgeWithTheAllDayText()
    {
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, AllDayEvents());
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
        });

        var badge = component.Find(".bit-bfc-multiday-row .bit-bfc-event-badge");
        Assert.AreEqual("All day", badge.QuerySelector(".bit-bfc-event-badge-time")!.TextContent.Trim());
        StringAssert.Contains(badge.GetAttribute("aria-label"), "All day");
    }

    [TestMethod]
    public void BitFullCalendarShouldCarryTheEventCssClassOntoItsBadge()
    {
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Standup", StartDate = today.AddHours(9), EndDate = today.AddHours(10), CssClass = "tentative" }
            ]);
        });

        Assert.IsTrue(component.Find(".bit-bfc-event-badge").ClassList.Contains("tentative"));
    }

    #endregion

    #region Per-event lock

    [TestMethod]
    public void BitFullCalendarShouldLockASingleEventWithoutLockingTheCalendar()
    {
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Payroll", StartDate = today.AddHours(9), EndDate = today.AddHours(10), IsReadOnly = true }
            ]);
        });

        // The calendar itself stays editable...
        Assert.AreEqual(1, component.FindAll(AddButtonSelector).Count);
        // ...but this event cannot be dragged or acted on.
        Assert.AreEqual("false", component.Find(".bit-bfc-event-badge").GetAttribute("draggable"));

        component.Find(".bit-bfc-event-badge").Click();
        Assert.AreEqual(0, component.FindAll(".bit-bfc-dialog-footer .bit-bfc-btn-danger").Count);
        Assert.AreEqual(1, component.FindAll(".bit-bfc-dialog-footer button").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldRemoveTheResizeHandlesOfALockedEvent()
    {
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Payroll", StartDate = today.AddHours(9), EndDate = today.AddHours(10), IsReadOnly = true }
            ]);
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
        });

        Assert.AreEqual(0, component.FindAll(".bit-bfc-resize-handle").Count);
    }

    #endregion

    #region Date bounds

    [TestMethod]
    public void BitFullCalendarShouldDisableNavigationAtTheBounds()
    {
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.MinDate, Today);
            parameters.Add(p => p.MaxDate, Today.AddDays(1));
        });

        // aria-disabled rather than disabled, so the press that reaches the edge keeps the focus on the button.
        var navButtons = component.FindAll(".bit-bfc-btn-nav");
        Assert.AreEqual("true", navButtons[0].GetAttribute("aria-disabled"), "there is nothing before MinDate to navigate to");
        Assert.IsFalse(navButtons[0].HasAttribute("disabled"));
        Assert.IsFalse(navButtons[1].HasAttribute("aria-disabled"));

        var before = component.Instance.State.SelectedDate;
        navButtons[0].Click();
        Assert.AreEqual(before, component.Instance.State.SelectedDate, "an aria-disabled step does nothing");
    }

    [TestMethod]
    public void BitFullCalendarShouldPullABoundDateIntoTheAllowedWindow()
    {
        var bound = Today.AddDays(40);
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.MinDate, Today);
            parameters.Add(p => p.MaxDate, Today.AddDays(5));
            parameters.Add(p => p.Date, bound);
            parameters.Add(p => p.DateChanged, EventCallback.Factory.Create<DateTime>(this, d => bound = d));
        });

        Assert.AreEqual(Today.AddDays(5), component.Instance.State.SelectedDate);
        Assert.AreEqual(Today.AddDays(5), bound, "the corrected value is pushed back into the binding");
    }

    [TestMethod]
    public void BitFullCalendarShouldMakeAnOutOfRangeMonthCellInert()
    {
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.MinDate, Today);
            parameters.Add(p => p.MaxDate, Today.AddDays(2));
        });

        Assert.IsTrue(component.FindAll(".bit-bfc-month-cell.bit-bfc-out-of-range").Count > 0);
        // The unavailable day says so, as the timeline's out-of-range days do; a day in range says nothing.
        Assert.IsTrue(component.FindAll(".bit-bfc-month-cell.bit-bfc-out-of-range").All(c => c.GetAttribute("aria-disabled") == "true"));
        Assert.IsTrue(component.FindAll(".bit-bfc-month-cell:not(.bit-bfc-out-of-range)").All(c => c.HasAttribute("aria-disabled") is false));
    }

    #endregion

    #region Month cell capacity

    [TestMethod]
    public void BitFullCalendarShouldRenderTheConfiguredNumberOfMonthEventSlots()
    {
        var today = Today;
        var events = Enumerable.Range(0, 5)
            .Select(i => new BitFullCalendarEvent
            {
                Id = $"e{i}",
                Title = $"Event {i}",
                StartDate = today.AddHours(9 + i),
                EndDate = today.AddHours(10 + i)
            })
            .ToList();

        var threeSlots = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, events);
        });
        var fiveSlots = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, events);
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { MaxEventsPerDayCell = 5 });
        });

        var cellCount = threeSlots.FindAll(".bit-bfc-month-cell").Count;
        Assert.AreEqual(cellCount * 3, threeSlots.FindAll(".bit-bfc-month-event-slot").Count);
        Assert.AreEqual(cellCount * 5, fiveSlots.FindAll(".bit-bfc-month-event-slot").Count);
        // Three of five shown leaves a "+2 more" affordance; all five leaves none.
        Assert.AreEqual(1, threeSlots.FindAll(".bit-bfc-month-more").Count);
        Assert.AreEqual(0, fiveSlots.FindAll(".bit-bfc-month-more").Count);
    }

    #endregion

    #region Component base surface

    [TestMethod]
    public void BitFullCalendarShouldRenderTheStandardRootAttributes()
    {
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Id, "my-calendar");
            parameters.Add(p => p.Class, "custom-class");
            parameters.Add(p => p.Style, "--bit-bfc-height:400px");
        });

        var root = component.Find(".bit-bfc");
        Assert.AreEqual("my-calendar", root.Id);
        Assert.IsTrue(root.ClassList.Contains("custom-class"));
        StringAssert.Contains(root.GetAttribute("style"), "--bit-bfc-height:400px");
    }

    [TestMethod]
    public void BitFullCalendarShouldHonourVisibility()
    {
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Visibility, BitVisibility.Collapsed);
        });

        StringAssert.Contains(component.Find(".bit-bfc").GetAttribute("style"), "display:none");
    }

    [TestMethod]
    public void BitFullCalendarShouldFollowTheExplicitDirection()
    {
        var ltr = RenderCalendar();
        Assert.AreEqual("ltr", ltr.Find(".bit-bfc").GetAttribute("dir"));

        var rtl = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        Assert.AreEqual("rtl", rtl.Find(".bit-bfc").GetAttribute("dir"));
    }

    [TestMethod]
    public void BitFullCalendarShouldFollowARightToLeftCultureWithoutBeingTold()
    {
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.CultureName, "fa-IR");
        });

        Assert.AreEqual("rtl", component.Find(".bit-bfc").GetAttribute("dir"));
    }

    [TestMethod]
    public void BitFullCalendarShouldFollowACalendarSwitchedOnACultureOfTheSameName()
    {
        // DateTimeFormat.Calendar is the documented way of switching the calendar of a culture: the name stays, and so
        // does CultureInfo.Calendar (the culture's default), so only the calendar the format reads tells the two apart.
        var hijri = TestCultures.ArSaUmAlQura;
        var gregorian = (CultureInfo)hijri.Clone();
        gregorian.DateTimeFormat.Calendar = new GregorianCalendar();
        var anchor = new DateTime(2026, 3, 18);

        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Culture, hijri);
            parameters.Add(p => p.DefaultDate, anchor);
        });

        Assert.IsInstanceOfType<UmAlQuraCalendar>(component.Instance.State.Culture.DateTimeFormat.Calendar);
        Assert.AreEqual(anchor.ToString("Y", hijri), component.Find(".bit-bfc-header-title").TextContent.Trim());

        component.Render(parameters => parameters.Add(p => p.Culture, gregorian));

        // The state took the switched culture, and the month grid is laid out in its calendar: March 2026, 31 days.
        Assert.IsInstanceOfType<GregorianCalendar>(component.Instance.State.Culture.DateTimeFormat.Calendar);
        Assert.AreEqual(anchor.ToString("Y", gregorian), component.Find(".bit-bfc-header-title").TextContent.Trim());
        Assert.AreNotEqual(anchor.ToString("Y", hijri), component.Find(".bit-bfc-header-title").TextContent.Trim());
        Assert.AreEqual(31, component.FindAll(".bit-bfc-month-cell:not(.other-month)").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldTreatADisabledCalendarAsReadOnly()
    {
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Disabled, true);
        });

        Assert.IsTrue(component.Instance.State.ReadOnly);
        Assert.AreEqual(0, component.FindAll(AddButtonSelector).Count);
    }

    #endregion

    #region Public navigation API and callbacks

    [TestMethod]
    public void BitFullCalendarShouldRaiseTheInitialDateRangeOnFirstRender()
    {
        var ranges = new List<BitFullCalendarDateChangeEventArgs>();
        RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.OnDateChange, EventCallback.Factory.Create<BitFullCalendarDateChangeEventArgs>(this, ranges.Add));
        });

        Assert.AreEqual(1, ranges.Count, "consumers need the first range to fetch the events for it");
        Assert.AreEqual(BitFullCalendarView.Month, ranges[0].View);
        // The month grid's range starts on the first day of its first row, which can be a day of the previous month.
        Assert.IsTrue(ranges[0].Start <= new DateTime(Today.Year, Today.Month, 1) && ranges[0].Start > new DateTime(Today.Year, Today.Month, 1).AddDays(-7));
    }

    [TestMethod]
    public void BitFullCalendarNavigationMethodsShouldMoveTheCalendar()
    {
        var component = RenderCalendar(defaultView: BitFullCalendarView.Day);
        var start = component.Instance.State.SelectedDate;

        component.InvokeAsync(() => component.Instance.NavigateNext()).GetAwaiter().GetResult();
        Assert.AreEqual(start.AddDays(1), component.Instance.State.SelectedDate);

        component.InvokeAsync(() => component.Instance.NavigatePrevious()).GetAwaiter().GetResult();
        Assert.AreEqual(start, component.Instance.State.SelectedDate);

        component.InvokeAsync(() => component.Instance.GoToDate(start.AddDays(10))).GetAwaiter().GetResult();
        Assert.AreEqual(start.AddDays(10), component.Instance.State.SelectedDate);

        component.InvokeAsync(() => component.Instance.GoToToday()).GetAwaiter().GetResult();
        Assert.AreEqual(Today, component.Instance.State.SelectedDate);
    }

    [TestMethod]
    public void BitFullCalendarChangeViewShouldClampIntoTheAllowedSet()
    {
        var component = RenderCalendar(views: [BitFullCalendarView.Week, BitFullCalendarView.Day]);

        component.InvokeAsync(() => component.Instance.ChangeView(BitFullCalendarView.Day)).GetAwaiter().GetResult();
        Assert.AreEqual(BitFullCalendarView.Day, component.Instance.State.View);

        component.InvokeAsync(() => component.Instance.ChangeView(BitFullCalendarView.Year)).GetAwaiter().GetResult();
        Assert.AreEqual(BitFullCalendarView.Week, component.Instance.State.View, "an excluded view falls back into the set");
    }

    [TestMethod]
    public void BitFullCalendarGetVisibleRangeShouldReportWhatIsOnScreen()
    {
        var component = RenderCalendar(defaultView: BitFullCalendarView.Day);

        var (start, end) = component.Instance.GetVisibleRange();

        Assert.AreEqual(Today, start);
        Assert.AreEqual(Today, end);
    }

    #endregion

    #region Dialogs

    [TestMethod]
    public void BitFullCalendarShouldCloseTheDetailsDialogOnEscape()
    {
        var component = RenderCalendar();
        component.Find(".bit-bfc-event-badge").Click();
        Assert.AreEqual(1, component.FindAll(".bit-bfc-dialog").Count);

        component.Find(".bit-bfc-dialog").KeyDown(Key.Escape);

        Assert.AreEqual(0, component.FindAll(".bit-bfc-dialog").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldCloseTheAddDialogOnEscape()
    {
        var component = RenderCalendar();
        component.Find(".bit-bfc-month-cell").Click();
        Assert.IsTrue(component.FindAll(".bit-bfc-field").Count > 0);

        component.Find(".bit-bfc-dialog").KeyDown(Key.Escape);

        Assert.AreEqual(0, component.FindAll(".bit-bfc-field").Count);
    }

    // The dialogs claim the Escape they close on (data-bit-esc, read by Utils.claimEscape), so a surface the calendar
    // sits in does not close on the same press - and go on claiming it while a save or a delete is in flight, when
    // the press does nothing, so that surface does not take the dialog away mid-commit either.

    [TestMethod]
    public async Task BitFullCalendarAddDialogShouldKeepClaimingEscapeWhileASaveIsInFlight()
    {
        var gate = new TaskCompletionSource();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.OnChanging, async (BitFullCalendarChangingEventArgs args) =>
            {
                await gate.Task;
                args.Cancel = true;
            });
        });

        component.Find(AddButtonSelector).Click();
        Assert.AreEqual("claim", component.Find(".bit-bfc-dialog").GetAttribute("data-bit-esc"));

        component.Find("input[id^='bfc-title-']").Change("Pending");
        var save = component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-primary").ClickAsync(new MouseEventArgs());

        // A save in flight keeps the dialog open on Escape, and the press stays claimed from the surface around it.
        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-primary").HasAttribute("disabled")));
        Assert.AreEqual("claim", component.Find(".bit-bfc-dialog").GetAttribute("data-bit-esc"));
        component.Find(".bit-bfc-dialog").KeyDown(Key.Escape);
        Assert.AreEqual(1, component.FindAll(".bit-bfc-dialog").Count);

        gate.SetResult();
        await save;

        component.WaitForAssertion(() => Assert.AreEqual("claim", component.Find(".bit-bfc-dialog").GetAttribute("data-bit-esc")));
    }

    [TestMethod]
    public void BitFullCalendarDetailsDialogShouldLeaveEscapeToItsEditOverlay()
    {
        var component = RenderCalendar();
        component.Find(".bit-bfc-event-badge").Click();
        Assert.AreEqual("claim", component.Find(".bit-bfc-dialog").GetAttribute("data-bit-esc"));

        component.FindAll(".bit-bfc-dialog-footer .bit-bfc-btn")[0].Click();

        var dialogs = component.FindAll(".bit-bfc-dialog");
        Assert.AreEqual(2, dialogs.Count);
        Assert.IsNull(dialogs[0].GetAttribute("data-bit-esc"), "the details dialog leaves the key to the edit overlay");
        Assert.AreEqual("claim", dialogs[1].GetAttribute("data-bit-esc"), "the edit overlay claims the key it closes on");
    }

    [TestMethod]
    public void BitFullCalendarDetailsDialogShouldLeaveEscapeToTheScopePrompt()
    {
        var component = RenderSeries();
        component.FindAll(".bit-bfc-event-badge")[1].Click();
        component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-danger").Click();

        Assert.AreEqual("claim", component.Find(".bit-bfc-scope-dialog").GetAttribute("data-bit-esc"));
        Assert.IsNull(component.Find(".bit-bfc-dialog:not(.bit-bfc-scope-dialog)").GetAttribute("data-bit-esc"));

        component.Find(".bit-bfc-scope-dialog").KeyDown(Key.Escape);

        Assert.AreEqual(0, component.FindAll(".bit-bfc-scope-dialog").Count);
        Assert.AreEqual("claim", component.Find(".bit-bfc-dialog").GetAttribute("data-bit-esc"));
    }

    [TestMethod]
    public async Task BitFullCalendarDetailsDialogShouldKeepClaimingEscapeWhileADeleteIsInFlight()
    {
        var gate = new TaskCompletionSource();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.OnChanging, async (BitFullCalendarChangingEventArgs args) =>
            {
                await gate.Task;
                args.Cancel = true;
            });
        });

        component.Find(".bit-bfc-event-badge").Click();
        var delete = component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-danger").ClickAsync(new MouseEventArgs());

        // A delete in flight keeps the dialog open on Escape, and the press stays claimed from the surface around it.
        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-danger").HasAttribute("disabled")));
        Assert.AreEqual("claim", component.Find(".bit-bfc-dialog").GetAttribute("data-bit-esc"));
        component.Find(".bit-bfc-dialog").KeyDown(Key.Escape);
        Assert.AreEqual(1, component.FindAll(".bit-bfc-dialog").Count);

        gate.SetResult();
        await delete;

        component.WaitForAssertion(() => Assert.AreEqual("claim", component.Find(".bit-bfc-dialog").GetAttribute("data-bit-esc")));
    }

    [TestMethod]
    public void BitFullCalendarEventListDialogShouldLeaveEscapeToItsDetailsOverlay()
    {
        var component = RenderCalendar(defaultView: BitFullCalendarView.Year);
        component.FindAll(".bit-bfc-year-day.has-events")[0].Click();
        Assert.AreEqual("claim", component.Find(".bit-bfc-dialog").GetAttribute("data-bit-esc"));

        component.Find(".bit-bfc-dialog .bit-bfc-agenda-item").Click();

        var dialogs = component.FindAll(".bit-bfc-dialog");
        Assert.AreEqual(2, dialogs.Count);
        Assert.IsNull(dialogs[0].GetAttribute("data-bit-esc"), "the event list leaves the key to the details overlay");
        Assert.AreEqual("claim", dialogs[1].GetAttribute("data-bit-esc"), "the details overlay claims the key it closes on");
    }

    [TestMethod]
    public void BitFullCalendarDateTimePickerShouldClaimEscapeOnlyWhileOpen()
    {
        var component = RenderCalendar();
        component.Find(AddButtonSelector).Click();
        Assert.IsTrue(component.FindAll(".bit-bfc-dtp").All(p => p.GetAttribute("data-bit-esc") is null));

        component.FindAll(".bit-bfc-dtp-trigger")[0].Click();

        // Both the picker and its panel: the panel is a dialog, where Utils.claimEscape stops looking.
        var pickers = component.FindAll(".bit-bfc-dtp");
        Assert.AreEqual("claim", pickers[0].GetAttribute("data-bit-esc"));
        Assert.AreEqual("claim", component.Find(".bit-bfc-dtp-panel").GetAttribute("data-bit-esc"));
        Assert.IsNull(pickers[1].GetAttribute("data-bit-esc"), "a closed picker leaves the key to the dialog");

        component.FindAll(".bit-bfc-dtp")[0].KeyDown(Key.Escape);

        Assert.AreEqual(0, component.FindAll(".bit-bfc-dtp-panel").Count);
        Assert.IsNull(component.FindAll(".bit-bfc-dtp")[0].GetAttribute("data-bit-esc"));
        Assert.AreEqual("claim", component.Find(".bit-bfc-dialog").GetAttribute("data-bit-esc"), "the dialog is still open and claims the next press");
    }

    [TestMethod]
    public void BitFullCalendarAddDialogShouldOfferAResourcePickerOnlyWithResources()
    {
        var without = RenderCalendar();
        without.Find(".bit-bfc-month-cell").Click();
        Assert.AreEqual(0, without.FindAll("select[id^='bfc-resource-']").Count);

        var with = RenderCalendar(resources: true);
        with.Find(".bit-bfc-month-cell").Click();

        var picker = with.Find("select[id^='bfc-resource-']");
        // The "(none)" option plus one per resource.
        Assert.AreEqual(2, picker.QuerySelectorAll("option").Length);
    }

    [TestMethod]
    public void BitFullCalendarAddDialogShouldNotRequireADescriptionByDefault()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
        });

        component.Find(".bit-bfc-month-cell").Click();
        component.Find("input[id^='bfc-title-']").Change("Planning");
        component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-primary").Click();

        Assert.AreEqual(1, changes.Count);
        Assert.AreEqual(BitFullCalendarChangeKind.Add, changes[0].Kind);
        Assert.AreEqual("Planning", changes[0].Event.Title);
    }

    [TestMethod]
    public void BitFullCalendarAddDialogShouldRequireADescriptionWhenAskedTo()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { RequireEventDescription = true });
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
        });

        component.Find(".bit-bfc-month-cell").Click();
        component.Find("input[id^='bfc-title-']").Change("Planning");
        component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-primary").Click();

        Assert.AreEqual(0, changes.Count);
        Assert.IsTrue(component.FindAll(".bit-bfc-field-error").Count > 0);
    }

    #endregion

    #region Keyboard navigation

    [TestMethod]
    public void BitFullCalendarDayGridShouldBeASingleTabStop()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 12 },
            BitFullCalendarView.Day);

        var slots = component.FindAll(".bit-bfc-hour-slot, .bit-bfc-hour-row-half");
        Assert.AreEqual(8, slots.Count);
        Assert.AreEqual(1, slots.Count(s => s.GetAttribute("tabindex") == "0"), "a grid must not flood the tab order");
        Assert.AreEqual(7, slots.Count(s => s.GetAttribute("tabindex") == "-1"));
    }

    [TestMethod]
    public void BitFullCalendarDayGridArrowKeysShouldMoveTheTabbableSlot()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 12 },
            BitFullCalendarView.Day);

        var first = component.FindAll(".bit-bfc-hour-slot, .bit-bfc-hour-row-half")[0];
        Assert.AreEqual("0", first.GetAttribute("tabindex"));

        first.KeyDown(Key.Down);

        var slots = component.FindAll(".bit-bfc-hour-slot, .bit-bfc-hour-row-half");
        Assert.AreEqual("-1", slots[0].GetAttribute("tabindex"));
        Assert.AreEqual("0", slots[1].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitFullCalendarDayGridHomeAndEndShouldJumpToTheGridEdges()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 12 },
            BitFullCalendarView.Day);

        component.FindAll(".bit-bfc-hour-slot, .bit-bfc-hour-row-half")[0].KeyDown(Key.End);
        var slots = component.FindAll(".bit-bfc-hour-slot, .bit-bfc-hour-row-half");
        Assert.AreEqual("0", slots[^1].GetAttribute("tabindex"));

        slots[^1].KeyDown(Key.Home);
        slots = component.FindAll(".bit-bfc-hour-slot, .bit-bfc-hour-row-half");
        Assert.AreEqual("0", slots[0].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitFullCalendarDayGridArrowKeysShouldStopAtTheGridEdge()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 12 },
            BitFullCalendarView.Day);

        component.FindAll(".bit-bfc-hour-slot, .bit-bfc-hour-row-half")[0].KeyDown(Key.Up);

        var slots = component.FindAll(".bit-bfc-hour-slot, .bit-bfc-hour-row-half");
        Assert.AreEqual("0", slots[0].GetAttribute("tabindex"), "the first slot stays the tab stop");
    }

    [TestMethod]
    public void BitFullCalendarWeekGridShouldBeASingleTabStop()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 10 },
            BitFullCalendarView.Week);

        var slots = component.FindAll(".bit-bfc-hour-slot, .bit-bfc-hour-row-half");
        Assert.AreEqual(7 * 4, slots.Count);
        Assert.AreEqual(1, slots.Count(s => s.GetAttribute("tabindex") == "0"));
    }

    [TestMethod]
    public void BitFullCalendarWeekGridArrowKeysShouldMoveAcrossDays()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 10 },
            BitFullCalendarView.Week);

        var firstColumn = component.FindAll(".bit-bfc-week-day-col")[0];
        firstColumn.QuerySelector(".bit-bfc-hour-slot")!.KeyDown(Key.Right);

        // Only the slots carry the roving tab stop; an event block in a column is a tab stop of its own
        // (the shared event sits on today, so whichever column today is also holds one).
        const string rovingSlot = ".bit-bfc-hour-slot[tabindex='0'], .bit-bfc-hour-row-half[tabindex='0']";
        var columns = component.FindAll(".bit-bfc-week-day-col");
        Assert.AreEqual(0, columns[0].QuerySelectorAll(rovingSlot).Length);
        Assert.AreEqual(1, columns[1].QuerySelectorAll(rovingSlot).Length);
    }

    [TestMethod]
    public void BitFullCalendarMonthGridShouldBeASingleTabStop()
    {
        var component = RenderCalendar();

        var hints = component.FindAll(".bit-bfc-cell-add-hint-month");
        Assert.IsTrue(hints.Count > 20);
        Assert.AreEqual(1, hints.Count(h => h.GetAttribute("tabindex") == "0"));
    }

    [TestMethod]
    public void BitFullCalendarMonthGridArrowKeysShouldMoveTheTabbableCell()
    {
        var component = RenderCalendar();
        var hints = component.FindAll(".bit-bfc-cell-add-hint-month");
        var startIndex = hints.ToList().FindIndex(h => h.GetAttribute("tabindex") == "0");

        hints[startIndex].KeyDown(Key.Right);

        hints = component.FindAll(".bit-bfc-cell-add-hint-month");
        Assert.AreEqual("-1", hints[startIndex].GetAttribute("tabindex"));
        Assert.AreEqual("0", hints[startIndex + 1].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitFullCalendarMonthGridArrowDownShouldMoveAWholeWeek()
    {
        var component = RenderCalendar();
        var hints = component.FindAll(".bit-bfc-cell-add-hint-month");
        var startIndex = hints.ToList().FindIndex(h => h.GetAttribute("tabindex") == "0");

        hints[startIndex].KeyDown(Key.Down);

        hints = component.FindAll(".bit-bfc-cell-add-hint-month");
        Assert.AreEqual("0", hints[startIndex + 7].GetAttribute("tabindex"));
    }

    #endregion

    #region Keyboard move and resize

    private static IRenderedComponent<BitFullCalendar> RenderOneEventCalendar(
        List<BitFullCalendarChangeEventArgs> changes,
        BitFullCalendarTests owner,
        BitFullCalendarView view = BitFullCalendarView.Day,
        BitFullCalendarSettings? settings = null)
    {
        var today = owner.Today;
        return owner.RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Standup", StartDate = today.AddHours(9), EndDate = today.AddHours(10) }
            ]);
            parameters.Add(p => p.DefaultView, view);
            parameters.Add(p => p.Settings, settings ?? new BitFullCalendarSettings());
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(owner, changes.Add));
        });
    }

    [TestMethod]
    public void BitFullCalendarAltArrowShouldMoveAnEventBlockByOneSlot()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderOneEventCalendar(changes, this);

        component.Find(".bit-bfc-event-block").KeyDown(Key.Down + Key.Alt);

        Assert.AreEqual(1, changes.Count);
        Assert.AreEqual(BitFullCalendarChangeSource.Drag, changes[0].Source);
        Assert.AreEqual(Today.AddHours(9).AddMinutes(30), changes[0].Event.StartDate);
        Assert.AreEqual(Today.AddHours(10).AddMinutes(30), changes[0].Event.EndDate);
    }

    [TestMethod]
    public void BitFullCalendarShiftArrowShouldResizeAnEventBlockByOneSlot()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderOneEventCalendar(changes, this);

        component.Find(".bit-bfc-event-block").KeyDown(Key.Down + Key.Shift);

        Assert.AreEqual(1, changes.Count);
        Assert.AreEqual(BitFullCalendarChangeSource.Resize, changes[0].Source);
        Assert.AreEqual(Today.AddHours(9), changes[0].Event.StartDate, "a resize leaves the start alone");
        Assert.AreEqual(Today.AddHours(10).AddMinutes(30), changes[0].Event.EndDate);
    }

    [TestMethod]
    public void BitFullCalendarShiftArrowShouldNotShrinkAnEventBelowOneSlot()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Standup", StartDate = today.AddHours(9), EndDate = today.AddHours(9).AddMinutes(30) }
            ]);
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
        });

        component.Find(".bit-bfc-event-block").KeyDown(Key.Up + Key.Shift);

        Assert.AreEqual(0, changes.Count, "one slot is already the minimum length");
    }

    [TestMethod]
    public void BitFullCalendarKeyboardEditShouldObeyTheOverlapRule()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var refusals = new List<BitFullCalendarChangeRefusal>();
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Standup", StartDate = today.AddHours(9), EndDate = today.AddHours(10) },
                new BitFullCalendarEvent { Id = "2", Title = "Retro", StartDate = today.AddHours(10), EndDate = today.AddHours(11) }
            ]);
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { AllowEventOverlap = false });
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
            parameters.Add(p => p.OnRefused, EventCallback.Factory.Create<BitFullCalendarChangeRefusal>(this, refusals.Add));
        });

        // Sliding the 09:00-10:00 event down a slot would run it into the 10:00 one; the two merely
        // touching today is exactly what makes the move the first real conflict.
        component.FindAll(".bit-bfc-event-block")[0].KeyDown(Key.Down + Key.Alt);

        Assert.AreEqual(0, changes.Count);
        CollectionAssert.AreEqual(new[] { BitFullCalendarChangeRefusal.Overlap }, refusals.ToArray());
    }

    // A save of the built-in dialog passes through the same rules a drop does, and is reported the same way: the
    // reason is shown in the dialog, next to its actions, rather than as the calendar's notice behind it, and
    // OnRefused is raised all the same.

    private IRenderedComponent<BitFullCalendar> RenderTwoOverlappingEvents(List<BitFullCalendarChangeEventArgs> changes, List<BitFullCalendarChangeRefusal> refusals, bool allowOverlap)
    {
        var today = Today;
        return RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Standup", StartDate = today.AddHours(9), EndDate = today.AddHours(10) },
                new BitFullCalendarEvent { Id = "2", Title = "Retro", StartDate = today.AddHours(9).AddMinutes(30), EndDate = today.AddHours(11) }
            ]);
            parameters.Add(p => p.CultureName, "en-US");
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { AllowEventOverlap = allowOverlap });
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
            parameters.Add(p => p.OnRefused, EventCallback.Factory.Create<BitFullCalendarChangeRefusal>(this, refusals.Add));
        });
    }

    private static void SaveEventOneThroughTheDialog(IRenderedComponent<BitFullCalendar> component)
    {
        component.Find("[data-bit-bfc-event='1']").Click();
        component.FindAll(".bit-bfc-dialog-footer .bit-bfc-btn").First(b => b.TextContent.Trim() == "Edit").Click();
        SaveChangesButton(component).Click();
    }

    private static AngleSharp.Dom.IElement SaveChangesButton(IRenderedComponent<BitFullCalendar> component)
        => component.FindAll(".bit-bfc-dialog-footer .bit-bfc-btn-primary").Single(b => b.TextContent.Trim() == "Save Changes");

    [TestMethod]
    public void BitFullCalendarDialogSaveTheRulesRefuseShouldRaiseOnRefusedAndSayWhyInTheDialog()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var refusals = new List<BitFullCalendarChangeRefusal>();
        var component = RenderTwoOverlappingEvents(changes, refusals, allowOverlap: false);

        SaveEventOneThroughTheDialog(component);

        Assert.AreEqual(0, changes.Count);
        Assert.AreEqual("This time range is already taken on that resource.", component.Find(".bit-bfc-dialog-footer [role=alert]").TextContent.Trim());
        CollectionAssert.AreEqual(new[] { BitFullCalendarChangeRefusal.Overlap }, refusals.ToArray());
        // the reason is shown once, where the user is looking - not again as the calendar's notice behind the dialog
        Assert.AreEqual(string.Empty, component.Find(".bit-bfc-toast-region").TextContent.Trim());
    }

    [TestMethod]
    public void BitFullCalendarDialogSaveTheRulesAllowShouldRaiseNoRefusal()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var refusals = new List<BitFullCalendarChangeRefusal>();
        var component = RenderTwoOverlappingEvents(changes, refusals, allowOverlap: true);

        SaveEventOneThroughTheDialog(component);

        Assert.AreEqual(1, changes.Count);
        Assert.AreEqual(0, refusals.Count);
    }

    [TestMethod]
    public void BitFullCalendarDialogSaveOnChangingCancelsShouldRaiseNoRefusal()
    {
        var refusals = new List<BitFullCalendarChangeRefusal>();
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Standup", StartDate = today.AddHours(9), EndDate = today.AddHours(10) }
            ]);
            parameters.Add(p => p.CultureName, "en-US");
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.OnChanging, (BitFullCalendarChangingEventArgs args) => args.Cancel = true);
            parameters.Add(p => p.OnRefused, EventCallback.Factory.Create<BitFullCalendarChangeRefusal>(this, refusals.Add));
        });

        SaveEventOneThroughTheDialog(component);

        Assert.AreEqual(0, refusals.Count, "the app refused it itself, through OnChanging");
        Assert.IsNotNull(SaveChangesButton(component), "the dialog stays open on what was typed");
    }

    [TestMethod]
    public void BitFullCalendarKeyboardEditShouldDoNothingOnALockedEvent()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Payroll", StartDate = today.AddHours(9), EndDate = today.AddHours(10), IsReadOnly = true }
            ]);
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
        });

        component.Find(".bit-bfc-event-block").KeyDown(Key.Down + Key.Alt);

        Assert.AreEqual(0, changes.Count);
    }

    [TestMethod]
    public void BitFullCalendarAltArrowShouldMoveAMonthBadgeByADay()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderOneEventCalendar(changes, this, BitFullCalendarView.Month);

        component.Find(".bit-bfc-event-badge").KeyDown(Key.Right + Key.Alt);

        Assert.AreEqual(1, changes.Count);
        Assert.AreEqual(Today.AddDays(1).AddHours(9), changes[0].Event.StartDate);
    }

    [TestMethod]
    public void BitFullCalendarPlainArrowOnAnEventShouldChangeNothing()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderOneEventCalendar(changes, this);

        component.Find(".bit-bfc-event-block").KeyDown(Key.Down);

        Assert.AreEqual(0, changes.Count, "the modifier is what turns an arrow into an edit");
    }

    #endregion

    #region Range selection

    /// <summary>
    /// Every slot of the rendered time grid, re-queried on each call: running a handler re-renders
    /// the component, which invalidates the handler ids an earlier query captured.
    /// </summary>
    private static IReadOnlyList<AngleSharp.Dom.IElement>Slots(IRenderedComponent<BitFullCalendar> component)
        => component.FindAll(".bit-bfc-hour-slot, .bit-bfc-hour-row-half");

    /// <summary>The slots of one week-view day column, re-queried for the same reason.</summary>
    private static IReadOnlyList<AngleSharp.Dom.IElement>ColumnSlots(IRenderedComponent<BitFullCalendar> component, int columnIndex)
        => component.FindAll($".bit-bfc-week-day-col:nth-of-type({columnIndex + 1}) .bit-bfc-hour-slot, .bit-bfc-week-day-col:nth-of-type({columnIndex + 1}) .bit-bfc-hour-row-half");

    [TestMethod]
    public void BitFullCalendarShouldHighlightADraggedRangeOfSlots()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 12 },
            BitFullCalendarView.Day);

        Slots(component)[0].MouseDown();
        Slots(component)[2].MouseEnter();

        var slots = Slots(component);
        Assert.AreEqual(3, slots.Count(s => s.ClassList.Contains("bit-bfc-slot-selected")));
        Assert.IsTrue(slots[0].ClassList.Contains("bit-bfc-slot-selected"));
        Assert.IsTrue(slots[2].ClassList.Contains("bit-bfc-slot-selected"));
        Assert.IsFalse(slots[3].ClassList.Contains("bit-bfc-slot-selected"));
    }

    [TestMethod]
    public void BitFullCalendarShouldOpenTheDraftSpanningTheSelectedRange()
    {
        var drafts = new List<BitFullCalendarEvent?>();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 12 });
            parameters.Add(p => p.OnAddClick, EventCallback.Factory.Create<BitFullCalendarEvent?>(this, drafts.Add));
        });

        // 08:00 through 09:30, four half-hour slots.
        Slots(component)[0].MouseDown();
        Slots(component)[3].MouseEnter();
        Slots(component)[3].MouseUp();

        Assert.AreEqual(1, drafts.Count);
        Assert.AreEqual(Today.AddHours(8), drafts[0]!.StartDate);
        Assert.AreEqual(Today.AddHours(10), drafts[0]!.EndDate);
    }

    [TestMethod]
    public void BitFullCalendarShouldSelectUpwardsToo()
    {
        var drafts = new List<BitFullCalendarEvent?>();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 12 });
            parameters.Add(p => p.OnAddClick, EventCallback.Factory.Create<BitFullCalendarEvent?>(this, drafts.Add));
        });

        Slots(component)[3].MouseDown();
        Slots(component)[1].MouseEnter();
        Slots(component)[1].MouseUp();

        Assert.AreEqual(1, drafts.Count);
        Assert.AreEqual(Today.AddHours(8).AddMinutes(30), drafts[0]!.StartDate);
        Assert.AreEqual(Today.AddHours(10), drafts[0]!.EndDate);
    }

    [TestMethod]
    public void BitFullCalendarShouldLeaveASingleSlotPressToTheClickHandler()
    {
        var drafts = new List<BitFullCalendarEvent?>();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 12 });
            parameters.Add(p => p.OnAddClick, EventCallback.Factory.Create<BitFullCalendarEvent?>(this, drafts.Add));
        });

        Slots(component)[0].MouseDown();
        Slots(component)[0].MouseUp();

        Assert.AreEqual(0, drafts.Count, "a press and release on one slot is a click, not a range");

        Slots(component)[0].Click();

        Assert.AreEqual(1, drafts.Count);
        Assert.AreEqual(Today.AddHours(8).AddMinutes(30), drafts[0]!.EndDate, "a click still covers one slot");
    }

    [TestMethod]
    public void BitFullCalendarShouldNotSelectARangeWhenTheFeatureIsOff()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 12, AllowRangeSelection = false },
            BitFullCalendarView.Day);

        Slots(component)[0].MouseDown();
        Assert.IsFalse(Slots(component)[2].HasAttribute("blazor:onmouseenter"), "The press started no range, so nothing listens for the pointer.");

        Assert.AreEqual(0, component.FindAll(".bit-bfc-slot-selected").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldNotSelectARangeWhileReadOnly()
    {
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.ReadOnly, true);
        });

        Slots(component)[0].MouseDown();
        Assert.IsFalse(Slots(component)[2].HasAttribute("blazor:onmouseenter"), "The press started no range, so nothing listens for the pointer.");

        Assert.AreEqual(0, component.FindAll(".bit-bfc-slot-selected").Count);
    }

    [TestMethod]
    public void BitFullCalendarWeekRangeSelectionShouldStayInsideOneDayColumn()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 10 },
            BitFullCalendarView.Week);

        ColumnSlots(component, 0)[0].MouseDown();
        ColumnSlots(component, 1)[2].MouseEnter();

        var columns = component.FindAll(".bit-bfc-week-day-col");
        Assert.AreEqual(1, columns[0].QuerySelectorAll(".bit-bfc-slot-selected").Length, "the anchor slot stays selected on its own");
        Assert.AreEqual(0, columns[1].QuerySelectorAll(".bit-bfc-slot-selected").Length);
    }

    #endregion

    #region Agenda

    [TestMethod]
    public void BitFullCalendarAgendaSearchShouldMatchAnAttendeeName()
    {
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent
                {
                    Id = "1",
                    Title = "Standup",
                    StartDate = today.AddHours(9),
                    EndDate = today.AddHours(10),
                    Attendees = [new BitFullCalendarAttendee { FirstName = "Zainab", LastName = "Khan" }]
                },
                new BitFullCalendarEvent { Id = "2", Title = "Retro", StartDate = today.AddHours(11), EndDate = today.AddHours(12) }
            ]);
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Agenda);
        });

        Assert.AreEqual(2, component.FindAll(".bit-bfc-agenda-item").Count);

        component.Find(".bit-bfc-agenda-search input").Input("Zainab");

        var items = component.FindAll(".bit-bfc-agenda-item");
        Assert.AreEqual(1, items.Count);
        StringAssert.Contains(items[0].TextContent, "Standup");
    }

    [TestMethod]
    public void BitFullCalendarAgendaShouldLabelAnAllDayEvent()
    {
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Holiday", StartDate = today, EndDate = today.AddDays(1), IsAllDay = true }
            ]);
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Agenda);
        });

        Assert.AreEqual("All day", component.Find(".bit-bfc-agenda-time").TextContent.Trim());
    }

    #endregion

    #region Recurrence

    [TestMethod]
    public void BitFullCalendarShouldRenderARecurringSeriesAcrossTheMonth()
    {
        // One fixed mid-month date drives both the calendar and the series: on the real today the
        // month grid can run out of cells after the start date, leaving fewer occurrences than this
        // asserts.
        var start = new DateTime(2024, 6, 10);
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.DefaultDate, start);
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent
                {
                    Id = "series",
                    Title = "Standup",
                    StartDate = start.AddHours(9),
                    EndDate = start.AddHours(10),
                    Recurrence = new BitFullCalendarRecurrence { Frequency = BitFullCalendarRecurrenceFrequency.Daily }
                }
            ]);
        });

        // One badge per day of the visible month grid from the start date onwards.
        Assert.IsTrue(component.FindAll(".bit-bfc-event-badge").Count > 5);
        Assert.IsTrue(component.Instance.State.Events.All(e => e.IsOccurrence));
    }

    /// <summary>
    /// Renders a month calendar on a fixed mid-month date over one daily series of three occurrences
    /// starting that date at 09:00, so the occurrences always land in the rendered grid and the
    /// second badge is the day after the start.
    /// </summary>
    private IRenderedComponent<BitFullCalendar> RenderSeries(List<BitFullCalendarChangeEventArgs>? changes = null, bool readOnlyMaster = false)
    {
        var start = new DateTime(2024, 6, 10);
        return RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.DefaultDate, start);
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent
                {
                    Id = "series",
                    Title = "Standup",
                    StartDate = start.AddHours(9),
                    EndDate = start.AddHours(10),
                    IsReadOnly = readOnlyMaster,
                    Recurrence = new BitFullCalendarRecurrence { Frequency = BitFullCalendarRecurrenceFrequency.Daily, Count = 3 }
                }
            ]);

            if (changes is not null)
            {
                parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
            }
        });
    }

    [TestMethod]
    public void BitFullCalendarShouldLetARecurringOccurrenceBeDraggedAndOfferItsActions()
    {
        var component = RenderSeries();

        var badge = component.Find(".bit-bfc-event-badge");
        Assert.AreEqual("true", badge.GetAttribute("draggable"), "an occurrence moves on its own");

        badge.Click();

        // Edit and Delete ask which part of the series they mean, so they are offered next to Close.
        Assert.AreEqual(3, component.FindAll(".bit-bfc-dialog-footer button").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldLockTheOccurrencesOfAReadOnlySeries()
    {
        var component = RenderSeries(readOnlyMaster: true);

        Assert.AreEqual("false", component.Find(".bit-bfc-event-badge").GetAttribute("draggable"));
        component.Find(".bit-bfc-event-badge").Click();

        Assert.AreEqual(1, component.FindAll(".bit-bfc-dialog-footer button").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldDetachAnOccurrenceMovedByKeyboard()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderSeries(changes);

        // Alt+Right moves the second occurrence (June 11) a day later, on its own.
        component.FindAll(".bit-bfc-event-badge")[1].KeyDown(Key.Right + Key.Alt);

        var state = component.Instance.State;
        var master = state.AllEvents.Single(e => e.Id == "series");
        CollectionAssert.AreEqual(new[] { new DateTime(2024, 6, 11) }, master.Recurrence!.ExceptionDates!.ToArray());
        var detached = state.AllEvents.Single(e => e.Id != "series");
        Assert.AreEqual(new DateTime(2024, 6, 12, 9, 0, 0), detached.StartDate);
        Assert.IsNull(detached.Recurrence);
        Assert.IsNull(detached.SeriesId);

        Assert.AreEqual(2, changes.Count, "the master's skipped date and the new one-off");
        Assert.AreEqual(BitFullCalendarChangeKind.Edit, changes[0].Kind);
        Assert.AreEqual(BitFullCalendarChangeKind.Add, changes[1].Kind);
        Assert.IsTrue(changes.All(c => c.Source == BitFullCalendarChangeSource.Drag));
    }

    [TestMethod]
    public void BitFullCalendarShouldDetachAnOccurrenceDroppedElsewhere()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderSeries(changes);
        var state = component.Instance.State;

        var occurrence = state.Events.Single(e => e.OccurrenceDate == new DateTime(2024, 6, 12));
        state.StartDrag(occurrence);
        component.InvokeAsync(() => Notifier(component).HandleDropAsync(new DateTime(2024, 6, 20))).Wait();

        Assert.IsFalse(state.IsDragging);
        Assert.AreEqual(3, state.Events.Count, "two occurrences left in the series and the one moved out of it");
        Assert.IsTrue(state.Events.Any(e => e.StartDate == new DateTime(2024, 6, 20, 9, 0, 0) && e.IsOccurrence is false));
        Assert.AreEqual(2, changes.Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldPutBothHalvesBackWhenOnChangingRefusesAnOccurrenceMove()
    {
        var start = new DateTime(2024, 6, 10);
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.DefaultDate, start);
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent
                {
                    Id = "series",
                    Title = "Standup",
                    StartDate = start.AddHours(9),
                    EndDate = start.AddHours(10),
                    Recurrence = new BitFullCalendarRecurrence { Frequency = BitFullCalendarRecurrenceFrequency.Daily, Count = 3 }
                }
            ]);
            parameters.Add(p => p.OnChanging, (BitFullCalendarChangingEventArgs args) => args.Cancel = args.Kind == BitFullCalendarChangeKind.Add);
        });

        component.FindAll(".bit-bfc-event-badge")[1].KeyDown(Key.Right + Key.Alt);

        var state = component.Instance.State;
        Assert.AreEqual(1, state.AllEvents.Count);
        Assert.IsNull(state.AllEvents[0].Recurrence!.ExceptionDates, "the skipped date is taken back");
        Assert.IsFalse(component.Find(".bit-bfc-body").HasAttribute("data-bit-bfc-moved-from"), "a move that never happened hands no focus on");
    }

    private static BitFullCalendarChangeNotifier Notifier(IRenderedComponent<BitFullCalendar> component)
        => (BitFullCalendarChangeNotifier)typeof(BitFullCalendar)
            .GetField("_changeNotifier", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .GetValue(component.Instance)!;

    [TestMethod]
    public void BitFullCalendarShouldSkipTheDateWhenOnlyThisOccurrenceIsDeleted()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderSeries(changes);

        component.FindAll(".bit-bfc-event-badge")[1].Click();
        component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-danger").Click();
        // "This event" is the preselected choice.
        component.Find(".bit-bfc-scope-dialog .bit-bfc-btn-primary").Click();

        var master = component.Instance.State.AllEvents.Single();
        CollectionAssert.AreEqual(new[] { new DateTime(2024, 6, 11) }, master.Recurrence!.ExceptionDates!.ToArray());
        Assert.AreEqual(2, component.FindAll(".bit-bfc-event-badge").Count);

        Assert.AreEqual(1, changes.Count);
        Assert.AreEqual(BitFullCalendarChangeKind.Edit, changes[0].Kind);
        Assert.AreEqual("series", changes[0].Event.Id);
        Assert.IsNull(changes[0].OldEvent!.Recurrence!.ExceptionDates, "the snapshot keeps the rule as it was");
    }

    [TestMethod]
    public void BitFullCalendarShouldRemoveTheSeriesWhenAllOccurrencesAreDeleted()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderSeries(changes);

        component.FindAll(".bit-bfc-event-badge")[1].Click();
        component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-danger").Click();
        component.FindAll(".bit-bfc-scope-dialog input[type=radio]")[^1].Change(true);
        component.Find(".bit-bfc-scope-dialog .bit-bfc-btn-primary").Click();

        Assert.AreEqual(0, component.Instance.State.AllEvents.Count);
        Assert.AreEqual(0, component.FindAll(".bit-bfc-event-badge").Count);
        Assert.AreEqual(1, changes.Count);
        Assert.AreEqual(BitFullCalendarChangeKind.Delete, changes[0].Kind);
        Assert.AreEqual("series", changes[0].Event.Id);
    }

    [TestMethod]
    public void BitFullCalendarShouldLeaveEverythingAsItWasWhenTheScopePromptIsCancelled()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderSeries(changes);

        component.FindAll(".bit-bfc-event-badge")[1].Click();
        component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-danger").Click();
        component.Find(".bit-bfc-scope-dialog .bit-bfc-dialog-footer .bit-bfc-btn:not(.bit-bfc-btn-primary)").Click();

        Assert.AreEqual(0, component.FindAll(".bit-bfc-scope-dialog").Count);
        Assert.AreEqual(1, component.FindAll(".bit-bfc-dialog").Count, "the details dialog stays open");
        Assert.AreEqual(0, changes.Count);
        Assert.AreEqual(3, component.FindAll(".bit-bfc-event-badge").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldDetachAnOccurrenceEditedOnItsOwn()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderSeries(changes);

        component.FindAll(".bit-bfc-event-badge")[1].Click();
        component.FindAll(".bit-bfc-dialog-footer .bit-bfc-btn")[0].Click();
        component.Find(".bit-bfc-scope-dialog .bit-bfc-btn-primary").Click();

        // The one-off it becomes has no rule to edit.
        Assert.AreEqual(0, component.FindAll("select[id^='bfc-repeat-']").Count);

        component.Find("input[id^='bfc-title-']").Change("Moved standup");
        component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-primary").Click();

        var events = component.Instance.State.AllEvents;
        Assert.AreEqual(2, events.Count);

        var master = events.Single(e => e.Id == "series");
        CollectionAssert.AreEqual(new[] { new DateTime(2024, 6, 11) }, master.Recurrence!.ExceptionDates!.ToArray());

        var detached = events.Single(e => e.Id != "series");
        Assert.AreEqual("Moved standup", detached.Title);
        Assert.AreEqual(new DateTime(2024, 6, 11, 9, 0, 0), detached.StartDate);
        Assert.IsNull(detached.Recurrence);
        Assert.IsNull(detached.SeriesId);
        Assert.IsFalse(detached.IsReadOnly);

        CollectionAssert.AreEqual(
            new[] { BitFullCalendarChangeKind.Edit, BitFullCalendarChangeKind.Add },
            changes.Select(c => c.Kind).ToArray());
        Assert.AreEqual(3, component.FindAll(".bit-bfc-event-badge").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldEditTheRuleWhenAllOccurrencesAreEdited()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderSeries(changes);

        component.FindAll(".bit-bfc-event-badge")[1].Click();
        component.FindAll(".bit-bfc-dialog-footer .bit-bfc-btn")[0].Click();
        component.FindAll(".bit-bfc-scope-dialog input[type=radio]")[^1].Change(true);
        component.Find(".bit-bfc-scope-dialog .bit-bfc-btn-primary").Click();

        // The series master is what opens, rule and all.
        Assert.AreEqual("Daily", component.Find("select[id^='bfc-repeat-']").GetAttribute("value"));

        component.Find("input[id^='bfc-interval-']").Change("2");
        // The exception picker opens on the series start, which the button then skips.
        component.Find(".bit-bfc-repeat-skip-btn").Click();
        component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-primary").Click();

        var master = component.Instance.State.AllEvents.Single();
        Assert.AreEqual(new DateTime(2024, 6, 10, 9, 0, 0), master.StartDate);
        Assert.AreEqual(BitFullCalendarRecurrenceFrequency.Daily, master.Recurrence!.Frequency);
        Assert.AreEqual(2, master.Recurrence.Interval);
        Assert.AreEqual(3, master.Recurrence.Count);
        CollectionAssert.AreEqual(new[] { new DateTime(2024, 6, 10) }, master.Recurrence.ExceptionDates!.ToArray());

        Assert.AreEqual(1, changes.Count);
        Assert.AreEqual(BitFullCalendarChangeKind.Edit, changes[0].Kind);
    }

    [TestMethod]
    public void BitFullCalendarAddDialogShouldCreateAMonthlySeriesOnAWeekdayOfTheMonth()
    {
        // 2024-06-10 is a Monday; the third Tuesday of June 2024 is the 18th.
        var start = new DateTime(2024, 6, 10);
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.DefaultDate, start);
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
        });
        var dayNames = component.Instance.State.Culture.DateTimeFormat;

        component.Find(AddButtonSelector).Click();
        component.Find("input[id^='bfc-title-']").Change("Board meeting");
        component.Find("select[id^='bfc-repeat-']").Change("Monthly");
        component.Find("select[id^='bfc-position-']").Change("Third");

        // Picking a week of the month starts from the start date's own weekday.
        var pressed = component.FindAll(".bit-bfc-repeat-day[aria-pressed='true']");
        Assert.AreEqual(1, pressed.Count);
        Assert.AreEqual(dayNames.GetDayName(DayOfWeek.Monday), pressed[0].GetAttribute("aria-label"));

        component.FindAll(".bit-bfc-repeat-day").Single(b => b.GetAttribute("aria-label") == dayNames.GetDayName(DayOfWeek.Tuesday)).Click();
        component.FindAll(".bit-bfc-repeat-day").Single(b => b.GetAttribute("aria-label") == dayNames.GetDayName(DayOfWeek.Monday)).Click();
        component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-primary").Click();

        Assert.AreEqual(1, changes.Count);
        var rule = changes[0].Event.Recurrence;
        Assert.IsNotNull(rule);
        Assert.AreEqual(BitFullCalendarRecurrenceFrequency.Monthly, rule.Frequency);
        Assert.AreEqual(BitFullCalendarWeekOfMonth.Third, rule.WeekOfMonth);
        CollectionAssert.AreEqual(new[] { DayOfWeek.Tuesday }, rule.DaysOfWeek!.ToArray());
        Assert.IsNull(rule.Count);
        Assert.IsNull(rule.Until);

        Assert.IsTrue(component.Instance.State.Events.Any(e => e.IsOccurrence && e.StartDate.Date == new DateTime(2024, 6, 18)));
    }

    [TestMethod]
    public void BitFullCalendarAddDialogShouldRefuseASeriesOfNoOccurrences()
    {
        var start = new DateTime(2024, 6, 10);
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.DefaultDate, start);
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
        });

        component.Find(AddButtonSelector).Click();
        component.Find("input[id^='bfc-title-']").Change("Countdown");
        component.Find("select[id^='bfc-repeat-']").Change("Weekly");
        component.Find("select[id^='bfc-ends-']").Change("AfterCount");
        component.Find("input[id^='bfc-count-']").Change("0");
        component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-primary").Click();

        Assert.AreEqual(0, changes.Count);
        Assert.IsTrue(component.FindAll(".bit-bfc-field-error").Count > 0);
    }

    [TestMethod]
    public void BitFullCalendarShouldHandOnTheSeriesIdentityOnClick()
    {
        // A fixed mid-month date, so the three occurrences always land in the rendered grid and the
        // second badge is the day after the start.
        var start = new DateTime(2024, 6, 10);
        var clicked = new List<BitFullCalendarEvent>();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.DefaultDate, start);
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent
                {
                    Id = "series",
                    Title = "Standup",
                    StartDate = start.AddHours(9),
                    EndDate = start.AddHours(10),
                    Recurrence = new BitFullCalendarRecurrence { Frequency = BitFullCalendarRecurrenceFrequency.Daily, Count = 3 }
                }
            ]);
            parameters.Add(p => p.OnEventClick, EventCallback.Factory.Create<BitFullCalendarEvent>(this, clicked.Add));
        });

        component.FindAll(".bit-bfc-event-badge")[1].Click();

        Assert.AreEqual(1, clicked.Count);
        Assert.AreEqual("series", clicked[0].SeriesId);
        Assert.AreEqual(start.AddDays(1), clicked[0].OccurrenceDate);
    }

    #endregion

    #region More dialogs

    [TestMethod]
    public void BitFullCalendarAddDialogShouldRefuseAnOverlappingSaveWhenOverlapsAreDisallowed()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Standup", StartDate = today.AddHours(8), EndDate = today.AddHours(10) }
            ]);
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { AllowEventOverlap = false, StartOfDayHour = 8 });
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
        });

        // The toolbar's add button seeds the draft on the selected date at the start-of-day hour,
        // which the existing event already covers.
        component.Find(AddButtonSelector).Click();
        component.Find("input[id^='bfc-title-']").Change("Conflicting");
        component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-primary").Click();

        Assert.AreEqual(0, changes.Count);
        Assert.IsTrue(component.FindAll(".bit-bfc-field-error").Count > 0);
    }

    [TestMethod]
    public void BitFullCalendarAddDialogShouldRefuseASaveOutsideTheBusinessHours()
    {
        var changes = new List<BitFullCalendarChangeEventArgs>();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            // The draft opens at the start-of-day hour, which sits before the business day.
            parameters.Add(p => p.Settings, new BitFullCalendarSettings
            {
                StartOfDayHour = 6,
                BusinessStartHour = 9,
                BusinessEndHour = 17,
                RestrictToBusinessHours = true
            });
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<BitFullCalendarChangeEventArgs>(this, changes.Add));
        });

        component.Find(AddButtonSelector).Click();
        component.Find("input[id^='bfc-title-']").Change("Too early");
        component.Find(".bit-bfc-dialog-footer .bit-bfc-btn-primary").Click();

        Assert.AreEqual(0, changes.Count);
        Assert.IsTrue(component.FindAll(".bit-bfc-field-error").Count > 0);
    }

    [TestMethod]
    public void BitFullCalendarAddDialogShouldCarryTheEndWhenTheStartMoves()
    {
        var component = RenderCalendar();

        component.Find(AddButtonSelector).Click();

        // Both pickers report the range through their trigger button, so the rendered text is what
        // the form is holding. Moving the start has to take the end with it, not shorten the event.
        var triggersBefore = component.FindAll(".bit-bfc-dtp-trigger");
        Assert.AreEqual(2, triggersBefore.Count);

        // Open the start picker and pick the first day of the rendered grid that is not the start
        // itself: on a day the grid opens with (a Sunday that is the 1st), that one would move nothing.
        triggersBefore[0].Click();
        component.FindAll(".bit-bfc-dtp-panel .bit-bfc-dtp-day:not(.bit-bfc-dtp-day-selected)")[0].Click();

        var triggers = component.FindAll(".bit-bfc-dtp-trigger");
        Assert.AreNotEqual(
            triggersBefore[1].TextContent.Trim(),
            triggers[1].TextContent.Trim(),
            "the end followed the start instead of staying put");
    }

    #endregion

    #region Toolbar

    [TestMethod]
    public void BitFullCalendarShouldRenderTheToolbarByDefault()
    {
        var component = RenderCalendar();

        Assert.AreEqual(1, component.FindAll(".bit-bfc-header").Count);
    }

    [TestMethod]
    public void BitFullCalendarHideHeaderShouldRemoveTheWholeToolbar()
    {
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.HideHeader, true);
        });

        Assert.AreEqual(0, component.FindAll(".bit-bfc-header").Count);
        Assert.AreEqual(0, component.FindAll(".bit-bfc-view-tabs").Count);
        Assert.AreEqual(0, component.FindAll(AddButtonSelector).Count);
        // The grid itself is untouched.
        Assert.AreEqual(1, component.FindAll(".bit-bfc-month").Count);
    }

    [TestMethod]
    public void BitFullCalendarViewTabsShouldBeASingleTabStop()
    {
        var component = RenderCalendar();

        var tabs = component.FindAll(".bit-bfc-view-tab");
        Assert.AreEqual(5, tabs.Count);
        Assert.AreEqual(1, tabs.Count(t => t.GetAttribute("tabindex") == "0"));
        Assert.AreEqual("true", tabs.Single(t => t.GetAttribute("tabindex") == "0").GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitFullCalendarViewTabsArrowKeysShouldMoveTheSelection()
    {
        var component = RenderCalendar(defaultView: BitFullCalendarView.Day);

        // Day is first in the strip, so the right arrow lands on Week.
        component.FindAll(".bit-bfc-view-tab")[0].KeyDown(Key.Right);

        Assert.AreEqual(BitFullCalendarView.Week, component.Instance.State.View);

        component.FindAll(".bit-bfc-view-tab")[1].KeyDown(Key.End);

        Assert.AreEqual(BitFullCalendarView.Agenda, component.Instance.State.View);
    }

    [TestMethod]
    public void BitFullCalendarViewTabsArrowKeysShouldStopAtTheStripEdge()
    {
        var component = RenderCalendar(defaultView: BitFullCalendarView.Day);

        component.FindAll(".bit-bfc-view-tab")[0].KeyDown(Key.Left);

        Assert.AreEqual(BitFullCalendarView.Day, component.Instance.State.View);
    }

    #endregion

    #region Business hours

    [TestMethod]
    public void BitFullCalendarShouldNotShadeAnyHourByDefault()
    {
        var component = RenderCalendar(defaultView: BitFullCalendarView.Day);

        Assert.AreEqual(0, component.FindAll(".bit-bfc-slot-off").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldShadeTheHoursOutsideTheBusinessWindow()
    {
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            // A Monday, so the day itself is a business day and only the hours decide.
            parameters.Add(p => p.DefaultDate, new DateTime(2025, 5, 12));
            parameters.Add(p => p.Settings, new BitFullCalendarSettings
            {
                HighlightBusinessHours = true,
                BusinessStartHour = 9,
                BusinessEndHour = 17,
                VisibleStartHour = 8,
                VisibleEndHour = 18,
                SlotDurationMinutes = 60
            });
        });

        var slots = component.FindAll(".bit-bfc-hour-slot");
        Assert.AreEqual(10, slots.Count);
        // 08:00 and 17:00 fall outside the 09:00-17:00 window; the eight hours between them do not.
        Assert.AreEqual(2, slots.Count(s => s.ClassList.Contains("bit-bfc-slot-off")));
    }

    [TestMethod]
    public void BitFullCalendarShouldShadeAWholeNonBusinessDay()
    {
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            // A Saturday: no hour of it is a business hour.
            parameters.Add(p => p.DefaultDate, new DateTime(2025, 5, 17));
            parameters.Add(p => p.Settings, new BitFullCalendarSettings
            {
                HighlightBusinessHours = true,
                VisibleStartHour = 8,
                VisibleEndHour = 18,
                SlotDurationMinutes = 60
            });
        });

        var slots = component.FindAll(".bit-bfc-hour-slot");
        Assert.AreEqual(10, slots.Count);
        Assert.AreEqual(10, slots.Count(s => s.ClassList.Contains("bit-bfc-slot-off")));
    }

    [TestMethod]
    public void BitFullCalendarShouldShadeTheNonBusinessMonthCells()
    {
        var component = RenderWithSettings(new BitFullCalendarSettings { HighlightBusinessHours = true });

        // Every rendered week contributes its Saturday and Sunday.
        var cells = component.FindAll(".bit-bfc-month-cell");
        Assert.IsTrue(cells.Count(c => c.ClassList.Contains("bit-bfc-day-off")) >= 8);
    }

    [TestMethod]
    public void BitFullCalendarShouldExposeTheBusinessHoursToggleInTheSettingsPanel()
    {
        var component = RenderCalendar();

        var toggles = OpenSettingsMenu(component);
        var businessToggle = toggles.Single(t => t.TextContent.Contains("business hours", StringComparison.OrdinalIgnoreCase));

        Assert.AreEqual("switch", businessToggle.GetAttribute("role"));
        Assert.AreEqual("false", businessToggle.GetAttribute("aria-checked"));

        businessToggle.Click();

        Assert.IsTrue(component.Instance.State.HighlightBusinessHours);
    }

    #endregion

    #region Month grid shape

    [TestMethod]
    public void BitFullCalendarShouldRenderSixWeekRowsWhenAskedTo()
    {
        // February 2026 starts on a Sunday and is 28 days long, so it otherwise fits in four rows.
        var february = new DateTime(2026, 2, 10);

        var natural = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, []);
            parameters.Add(p => p.DefaultDate, february);
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { FirstDayOfWeek = DayOfWeek.Sunday });
        });

        var padded = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, []);
            parameters.Add(p => p.DefaultDate, february);
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { FirstDayOfWeek = DayOfWeek.Sunday, FixedWeekCount = true });
        });

        Assert.AreEqual(28, natural.FindAll(".bit-bfc-month-cell").Count);
        Assert.AreEqual(42, padded.FindAll(".bit-bfc-month-cell").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldBlankTheNeighbouringMonthDaysWhenAskedTo()
    {
        var may = new DateTime(2025, 5, 12);

        var shown = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, []);
            parameters.Add(p => p.DefaultDate, may);
        });

        var blanked = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, []);
            parameters.Add(p => p.DefaultDate, may);
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { ShowNonCurrentDates = false });
        });

        Assert.AreEqual(0, shown.FindAll(".bit-bfc-month-cell-blank").Count);
        // The blanked cells hold their columns open, so the grid keeps its shape.
        Assert.AreEqual(
            shown.FindAll(".bit-bfc-month-cell").Count,
            blanked.FindAll(".bit-bfc-month-cell").Count);
        Assert.IsTrue(blanked.FindAll(".bit-bfc-month-cell-blank").Count > 0);
        // A blanked cell offers neither the add affordance nor a day number.
        Assert.AreEqual(
            blanked.FindAll(".bit-bfc-month-cell").Count - blanked.FindAll(".bit-bfc-month-cell-blank").Count,
            blanked.FindAll(".bit-bfc-month-cell-day").Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldMarkTheTrailingColumnOfEveryMonthRow()
    {
        // The separator between columns is dropped on the trailing one, and the grid is not always
        // seven wide - a work week narrows it - so the marker has to follow the real column count.
        var full = RenderCalendar();
        var workWeek = RenderWithSettings(
            new BitFullCalendarSettings { HiddenDays = [DayOfWeek.Saturday, DayOfWeek.Sunday] });

        Assert.AreEqual(
            full.FindAll(".bit-bfc-month-cell").Count / 7,
            full.FindAll(".bit-bfc-month-cell-last-col").Count);

        Assert.AreEqual(
            workWeek.FindAll(".bit-bfc-month-cell").Count / 5,
            workWeek.FindAll(".bit-bfc-month-cell-last-col").Count);
    }

    #endregion

    #region Navigation links

    [TestMethod]
    public void BitFullCalendarShouldNotRenderNavLinksByDefault()
    {
        var component = RenderCalendar();

        Assert.AreEqual(0, component.FindAll(".bit-bfc-navlink").Count);
    }

    [TestMethod]
    public void BitFullCalendarNavLinkShouldOpenTheClickedDay()
    {
        var component = RenderWithSettings(new BitFullCalendarSettings { NavLinks = true });

        var dayLinks = component.FindAll(".bit-bfc-month-cell-day.bit-bfc-navlink");
        Assert.IsTrue(dayLinks.Count > 0);

        dayLinks[10].Click();

        Assert.AreEqual(BitFullCalendarView.Day, component.Instance.State.View);
    }

    [TestMethod]
    public void BitFullCalendarNavLinkShouldOnlyMoveTheDateWhenTheDayViewIsExcluded()
    {
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { NavLinks = true });
            parameters.Add(p => p.Views, new[] { BitFullCalendarView.Month, BitFullCalendarView.Agenda });
        });

        var dayLinks = component.FindAll(".bit-bfc-month-cell-day.bit-bfc-navlink");
        var clicked = int.Parse(dayLinks[10].TextContent.Trim());
        dayLinks[10].Click();

        // The view stays put because Day was excluded, but the date still followed the link.
        Assert.AreEqual(BitFullCalendarView.Month, component.Instance.State.View);
        Assert.AreEqual(clicked, component.Instance.State.SelectedDate.Day);
    }

    [TestMethod]
    public void BitFullCalendarNavLinkShouldOpenTheClickedWeek()
    {
        var component = RenderWithSettings(new BitFullCalendarSettings { NavLinks = true, ShowWeekNumbers = true });

        var weekLinks = component.FindAll(".bit-bfc-weeknum-cell.bit-bfc-navlink");
        Assert.IsTrue(weekLinks.Count > 0);

        weekLinks[1].Click();

        Assert.AreEqual(BitFullCalendarView.Week, component.Instance.State.View);
    }

    [TestMethod]
    public void BitFullCalendarNavLinkShouldOpenADayFromTheWeekViewHeader()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { NavLinks = true },
            BitFullCalendarView.Week);

        var headers = component.FindAll(".bit-bfc-week-header-day-link");
        Assert.AreEqual(7, headers.Count);

        headers[3].Click();

        Assert.AreEqual(BitFullCalendarView.Day, component.Instance.State.View);
    }

    // A nav link is named by the text it shows first, then by where it goes: a name leaving the shown text out fails
    // Label in Name (WCAG 2.5.3), and neither "W27" nor an abbreviated "Mon" is a word of the spoken form.
    [TestMethod]
    public void BitFullCalendarNavLinksShouldBeNamedByTheTextTheyShowFirst()
    {
        var component = RenderWithSettings(
            new BitFullCalendarSettings { NavLinks = true, ShowWeekNumbers = true },
            BitFullCalendarView.Month);

        foreach (var link in component.FindAll(".bit-bfc-weeknum-cell.bit-bfc-navlink"))
        {
            var shown = link.TextContent.Trim();
            StringAssert.Matches(shown, new System.Text.RegularExpressions.Regex(@"^W\d+$"));
            Assert.AreEqual($"{shown}, Go to week {shown[1..]}", link.GetAttribute("aria-label"));
        }

        component = RenderWithSettings(
            new BitFullCalendarSettings { NavLinks = true },
            BitFullCalendarView.Week);

        foreach (var header in component.FindAll(".bit-bfc-week-header-day-link"))
        {
            // The two parts are set apart by a space in the text as well, rather than read as "Mon5".
            var shown = header.TextContent.Trim();
            StringAssert.Matches(shown, new System.Text.RegularExpressions.Regex(@"^\S+ \S+$"));
            StringAssert.StartsWith(header.GetAttribute("aria-label"), $"{shown}, Go to ");
        }
    }

    #endregion

    #region Event surface

    [TestMethod]
    public void BitFullCalendarShouldGiveAMonthBadgeATooltip()
    {
        var component = RenderCalendar();

        var badge = component.Find(".bit-bfc-event-badge");
        var tooltip = badge.GetAttribute("title");

        Assert.IsFalse(string.IsNullOrWhiteSpace(tooltip));
        StringAssert.Contains(tooltip!, "Standup");
    }

    [TestMethod]
    public void BitFullCalendarShouldNotPutAClockRangeOnAnAllDayTooltip()
    {
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Holiday", StartDate = today, EndDate = today.AddDays(1), IsAllDay = true }
            ]);
        });

        var tooltip = component.Find(".bit-bfc-event-badge").GetAttribute("title")!;

        StringAssert.Contains(tooltip, "All day");
        Assert.IsFalse(tooltip.Contains("00:00 - 00:00"));
    }

    [TestMethod]
    public void BitFullCalendarAgendaShouldListADayInClockOrder()
    {
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            // Supplied out of order, and with an all-day event that heads the date it covers.
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Afternoon", StartDate = today.AddHours(15), EndDate = today.AddHours(16) },
                new BitFullCalendarEvent { Id = "2", Title = "Morning", StartDate = today.AddHours(9), EndDate = today.AddHours(10) },
                new BitFullCalendarEvent { Id = "3", Title = "Holiday", StartDate = today, EndDate = today.AddDays(1), IsAllDay = true }
            ]);
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Agenda);
        });

        var titles = component.FindAll(".bit-bfc-agenda-item .bit-bfc-agenda-title")
            .Select(t => t.TextContent.Trim())
            .ToList();

        CollectionAssert.AreEqual(new[] { "Holiday", "Morning", "Afternoon" }, titles);
    }

    [TestMethod]
    public void BitFullCalendarShouldPlaceAnEventBlockAgainstTheHourHeightVariable()
    {
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent { Id = "1", Title = "Standup", StartDate = today.AddHours(9), EndDate = today.AddHours(10) }
            ]);
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
        });

        // Both the offset and the height read the custom property the hour rows are sized from, so a
        // consumer who re-scales the grid keeps the block aligned with the hour it sits on.
        var anchor = component.Find(".bit-bfc-event-stack-item").GetAttribute("style")!;
        var block = component.Find(".bit-bfc-event-block").GetAttribute("style")!;

        StringAssert.Contains(anchor, BitFullCalendarHelpers.HourHeightVariableName);
        StringAssert.Contains(block, BitFullCalendarHelpers.HourHeightVariableName);
    }

    [TestMethod]
    public void BitFullCalendarShouldReportTheVisibleRangeOnlyWhenItMoves()
    {
        var ranges = new List<BitFullCalendarDateChangeEventArgs>();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.OnDateChange, EventCallback.Factory.Create<BitFullCalendarDateChangeEventArgs>(this, ranges.Add));
        });

        // The initial range is reported once, so a consumer can fetch the events it needs.
        Assert.AreEqual(1, ranges.Count);

        // "Today" while today is already on screen lands on the range that was just reported.
        component.Instance.GoToToday();
        Assert.AreEqual(1, ranges.Count);

        component.Instance.NavigateNext();
        Assert.AreEqual(2, ranges.Count);
    }

    [TestMethod]
    public void BitFullCalendarShouldTintTodaysWeekColumn()
    {
        var thisWeek = RenderCalendar(defaultView: BitFullCalendarView.Week);
        Assert.AreEqual(1, thisWeek.FindAll(".bit-bfc-week-day-col.bit-bfc-today-col").Count);

        var anotherWeek = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Week);
            parameters.Add(p => p.DefaultDate, Today.AddDays(30));
        });

        Assert.AreEqual(0, anotherWeek.FindAll(".bit-bfc-today-col").Count);
    }

    [TestMethod]
    public void BitFullCalendarDetailsDialogShouldDescribeTheRepeatRuleOfAnOccurrence()
    {
        var today = Today;
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new BitFullCalendarEvent
                {
                    Id = "series",
                    Title = "Standup",
                    StartDate = today.AddHours(9),
                    EndDate = today.AddHours(10),
                    Recurrence = new BitFullCalendarRecurrence
                    {
                        Frequency = BitFullCalendarRecurrenceFrequency.Weekly,
                        Interval = 2,
                        Count = 6
                    }
                }
            ]);
        });

        // An occurrence carries no rule of its own, so the dialog has to look it up through the
        // series it was expanded from - otherwise nothing would say it is part of one.
        component.Find(".bit-bfc-event-badge").Click();

        var labels = component.FindAll(".bit-bfc-event-detail-label").Select(l => l.TextContent.Trim()).ToList();
        CollectionAssert.Contains(labels, "Repeats");

        var summary = component.FindAll(".bit-bfc-event-detail-value")
            .Select(v => v.TextContent.Trim())
            .Single(v => v.StartsWith("Weekly", StringComparison.Ordinal));

        StringAssert.Contains(summary, "every 2");
        StringAssert.Contains(summary, "6 times");
    }

    [TestMethod]
    public void BitFullCalendarDetailsDialogShouldStaySilentAboutAOneOffEvent()
    {
        var component = RenderCalendar();

        component.Find(".bit-bfc-event-badge").Click();

        var labels = component.FindAll(".bit-bfc-event-detail-label").Select(l => l.TextContent.Trim()).ToList();
        CollectionAssert.DoesNotContain(labels, "Repeats");
    }

    [TestMethod]
    public void BitFullCalendarShouldMakeAnOutOfRangeWeekColumnInert()
    {
        // A midweek anchor, so whatever day the culture starts the week on, some days come before it.
        var anchor = new DateTime(2024, 6, 12);
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Week);
            parameters.Add(p => p.DefaultDate, anchor);
            // Only the anchor onwards is reachable, so the days before it are inert columns.
            parameters.Add(p => p.MinDate, anchor);
        });

        var columns = component.FindAll(".bit-bfc-week-day-col");
        var inert = columns.Where(c => c.ClassList.Contains("bit-bfc-out-of-range")).ToList();
        Assert.IsTrue(inert.Count > 0, "the week has to contain at least one unreachable day for this test");

        foreach (var column in inert)
        {
            foreach (var slot in column.QuerySelectorAll(".bit-bfc-hour-slot, .bit-bfc-hour-row-half"))
            {
                Assert.IsNull(slot.GetAttribute("role"), "an inert slot is not a button");
                Assert.IsNull(slot.GetAttribute("tabindex"), "an inert slot is not in the tab order");
                Assert.IsNull(slot.GetAttribute("aria-label"));
            }
        }
    }

    #endregion

    private sealed class FixedTimeProvider(DateTime localNow) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(localNow, DateTimeKind.Utc));
    }
}
