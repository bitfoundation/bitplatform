using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Surfaces.Collapse;

[TestClass]
public class BitCollapseTests : BunitTestContext
{
    // The transition callbacks are raised on a timer and hand their value to a plain delegate rather than to a
    // component, so nothing re-renders when they land and WaitForAssertion - which only re-checks on a render -
    // would never look again. This polls the value itself instead, yielding between the looks.
    private static void WaitUntil(Func<bool> condition, int timeoutInMs = 3000) => SpinWait.SpinUntil(condition, timeoutInMs);



    [TestMethod]
    public void BitCollapseShouldRenderRootElement()
    {
        var component = RenderComponent<BitCollapse>();

        var root = component.Find(".bit-col");

        Assert.IsNotNull(root);
        Assert.AreEqual("div", root.TagName.ToLowerInvariant());
    }

    [TestMethod]
    public void BitCollapseShouldRenderChildContent()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.AddChildContent("<div class=\"content\">Hello Collapse</div>");
        });

        var collapse = component.Find(".bit-col");

        Assert.IsNotNull(collapse);
        Assert.IsTrue(collapse.OuterHtml.Contains("Hello Collapse"));
    }

    [TestMethod]
    public void BitCollapseShouldRenderTheContentInsideTheWrapper()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.AddChildContent("<div class=\"content\">Hello Collapse</div>");
        });

        var wrapper = component.Find(".bit-col-con > .bit-col-wrp");

        Assert.IsTrue(wrapper.InnerHtml.Contains("Hello Collapse"));
    }

    [TestMethod]
    public void BitCollapseShouldRenderTheBodyAlias()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Body, "<div>from body</div>");
        });

        Assert.IsTrue(component.Find(".bit-col-wrp").InnerHtml.Contains("from body"));
    }

    [TestMethod]
    public void BitCollapseChildContentShouldWinOverBody()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Body, "<div>from body</div>");
            parameters.AddChildContent("<div>from child content</div>");
        });

        var wrapper = component.Find(".bit-col-wrp");

        Assert.IsTrue(wrapper.InnerHtml.Contains("from child content"));
        Assert.IsFalse(wrapper.InnerHtml.Contains("from body"));
    }

    [TestMethod]
    public void BitCollapseShouldRenderTheUniqueIdOnTheRootOnlyWhenAutoIdAsksForIt()
    {
        // Only the content region's id is read (ContentId); the root's is not, so it renders none of its own.
        var component = RenderComponent<BitCollapse>();

        Assert.IsFalse(component.Find(".bit-col").HasAttribute("id"));

        component.Render(parameters => parameters.Add(p => p.AutoId, true));

        Assert.AreEqual(component.Instance.UniqueId, component.Find(".bit-col").GetAttribute("id"));
    }

    [TestMethod]
    public void BitCollapseShouldRespectId()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Id, "custom-id"));

        Assert.AreEqual("custom-id", component.Find(".bit-col").GetAttribute("id"));
    }

    [TestMethod]
    public void BitCollapseShouldNotNameTheGenericRoot()
    {
        // The root is a div with no role, which ARIA prohibits naming; the name belongs to the content region.
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.AriaLabel, "More details"));

        Assert.IsNull(component.Find(".bit-col").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCollapseShouldDropTheNameAlongWithTheRole()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Role, string.Empty);
            parameters.Add(p => p.AriaLabel, "Shipping details");
            parameters.Add(p => p.LabelledBy, "trigger-id");
        });

        var content = component.Find(".bit-col-con");

        Assert.IsNull(content.GetAttribute("role"));
        Assert.IsNull(content.GetAttribute("aria-label"));
        Assert.IsNull(content.GetAttribute("aria-labelledby"));
    }

    [TestMethod,
        DataRow("none"),
        DataRow("presentation"),
        DataRow("generic"),
        DataRow(" Presentation "),
        DataRow("none region")
    ]
    public void BitCollapseShouldDropTheNameUnderARoleThatProhibitsIt(string role)
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Role, role);
            parameters.Add(p => p.AriaLabel, "Shipping details");
            parameters.Add(p => p.LabelledBy, "trigger-id");
        });

        var content = component.Find(".bit-col-con");

        Assert.AreEqual(role, content.GetAttribute("role"));
        Assert.IsNull(content.GetAttribute("aria-label"));
        Assert.IsNull(content.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCollapseShouldKeepTheNameUnderARoleThatAllowsIt()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Role, "group");
            parameters.Add(p => p.AriaLabel, "Shipping details");
        });

        Assert.AreEqual("Shipping details", component.Find(".bit-col-con").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCollapseShouldNameTheContentRegionWithTheAriaLabel()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.AriaLabel, "Shipping details"));

        Assert.AreEqual("Shipping details", component.Find(".bit-col-con").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCollapseShouldRenderNoAriaLabelOnTheContentRegionByDefault()
    {
        var component = RenderComponent<BitCollapse>();

        Assert.IsNull(component.Find(".bit-col-con").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCollapseShouldRespectHtmlAttributes()
    {
        var component = RenderComponent<BitCollapseHtmlAttributesTest>();

        var root = component.Find(".bit-col");

        Assert.AreEqual("bit", root.GetAttribute("data-val-test"));
        Assert.AreEqual("test-collapse", root.GetAttribute("id"));
        Assert.AreEqual("test-collapse-content", component.Find(".bit-col-con").GetAttribute("id"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitCollapseExpandedStateShouldApplyCorrectClasses(bool expanded)
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Expanded, expanded);
            parameters.AddChildContent("<div>content</div>");
        });

        var content = component.Find(".bit-col-con");
        var root = component.Find(".bit-col");

        if (expanded)
        {
            Assert.IsTrue(content.ClassList.Contains("bit-col-cex"));
            Assert.IsFalse(content.ClassList.Contains("bit-col-cco"));
            Assert.IsTrue(root.ClassList.Contains("bit-col-exp"));
            Assert.IsFalse(root.ClassList.Contains("bit-col-col"));
        }
        else
        {
            Assert.IsTrue(content.ClassList.Contains("bit-col-cco"));
            Assert.IsFalse(content.ClassList.Contains("bit-col-cex"));
            Assert.IsTrue(root.ClassList.Contains("bit-col-col"));
            Assert.IsFalse(root.ClassList.Contains("bit-col-exp"));
        }
    }

    [TestMethod]
    public void BitCollapseShouldSwapTheStateClassesWhenExpandedChanges()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Expanded, false));

        Assert.IsTrue(component.Find(".bit-col-con").ClassList.Contains("bit-col-cco"));

        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        Assert.IsTrue(component.Find(".bit-col-con").ClassList.Contains("bit-col-cex"));
        Assert.IsFalse(component.Find(".bit-col-con").ClassList.Contains("bit-col-cco"));
    }

    [TestMethod]
    public void BitCollapseShouldRespectStylesAndClassesParameters()
    {
        var classes = new BitCollapseClassStyles { Root = "root-class", Content = "content-class", Expanded = "expanded-class", Wrapper = "wrapper-class" };
        var styles = new BitCollapseClassStyles { Root = "width:1px", Content = "width:2px", Expanded = "width:3px", Wrapper = "width:4px" };

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Classes, classes);
            parameters.Add(p => p.Styles, styles);
            parameters.Add(p => p.Expanded, true);
            parameters.AddChildContent("<div>content</div>");
        });

        var root = component.Find(".bit-col");
        var content = component.Find(".bit-col-con");
        var wrapper = component.Find(".bit-col-wrp");

        Assert.IsTrue(root.ClassList.Contains("root-class"));
        Assert.IsTrue(root.ClassList.Contains("expanded-class"));
        Assert.IsTrue(content.ClassList.Contains("content-class"));
        Assert.IsTrue(wrapper.ClassList.Contains("wrapper-class"));

        Assert.IsTrue(root.GetAttribute("style").Contains("width:1px"));
        Assert.IsTrue(root.GetAttribute("style").Contains("width:3px"));
        Assert.IsTrue(content.GetAttribute("style").Contains("width:2px"));
        Assert.IsTrue(wrapper.GetAttribute("style").Contains("width:4px"));
    }

    [TestMethod]
    public void BitCollapseShouldRespectTheCollapsedClassAndStyle()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Classes, new BitCollapseClassStyles { Collapsed = "collapsed-class", Expanded = "expanded-class" });
            parameters.Add(p => p.Styles, new BitCollapseClassStyles { Collapsed = "width:5px", Expanded = "width:6px" });
            parameters.Add(p => p.Expanded, false);
        });

        var root = component.Find(".bit-col");

        Assert.IsTrue(root.ClassList.Contains("collapsed-class"));
        Assert.IsFalse(root.ClassList.Contains("expanded-class"));
        Assert.IsTrue(root.GetAttribute("style").Contains("width:5px"));
        Assert.IsFalse(root.GetAttribute("style").Contains("width:6px"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitCollapseShouldRespectHorizontal(bool horizontal)
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Horizontal, horizontal));

        Assert.AreEqual(horizontal, component.Find(".bit-col").ClassList.Contains("bit-col-hor"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitCollapseShouldRespectNoAnimation(bool noAnimation)
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.NoAnimation, noAnimation));

        Assert.AreEqual(noAnimation, component.Find(".bit-col").ClassList.Contains("bit-col-nan"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitCollapseShouldRespectNoFade(bool noFade)
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.NoFade, noFade));

        Assert.AreEqual(noFade, component.Find(".bit-col").ClassList.Contains("bit-col-nfd"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitCollapseShouldRespectNoPadding(bool noPadding)
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.NoPadding, noPadding));

        Assert.AreEqual(noPadding, component.Find(".bit-col").ClassList.Contains("bit-col-npd"));
    }

    [TestMethod]
    public void BitCollapseShouldRespectCollapsedSize()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.CollapsedSize, "3rem"));

        var root = component.Find(".bit-col");

        Assert.IsTrue(root.ClassList.Contains("bit-col-pek"));
        Assert.IsTrue(root.GetAttribute("style").Contains("--bit-col-csz:3rem"));
    }

    [TestMethod]
    public void BitCollapseWithCollapsedSizeShouldNeverFade()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.CollapsedSize, "3rem"));

        Assert.IsTrue(component.Find(".bit-col").ClassList.Contains("bit-col-nfd"));
    }

    [TestMethod]
    public void BitCollapseWithNoCollapsedSizeShouldNotBeAPeek()
    {
        var component = RenderComponent<BitCollapse>();

        var root = component.Find(".bit-col");

        Assert.IsFalse(root.ClassList.Contains("bit-col-pek"));
        Assert.IsFalse((root.GetAttribute("style") ?? string.Empty).Contains("--bit-col-csz"));
    }

    [TestMethod]
    public void BitCollapseShouldRespectDurationDelayAndEasing()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Duration, 750);
            parameters.Add(p => p.Delay, 120);
            parameters.Add(p => p.Easing, "linear");
        });

        var style = component.Find(".bit-col").GetAttribute("style");

        Assert.IsTrue(style.Contains("--bit-col-dur-full:750ms"));
        Assert.IsTrue(style.Contains("--bit-col-del-full:120ms"));
        Assert.IsTrue(style.Contains("--bit-col-eas:linear"));
    }

    [TestMethod]
    public void BitCollapseShouldClampNegativeDurationAndDelay()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Duration, -100);
            parameters.Add(p => p.Delay, -50);
        });

        var style = component.Find(".bit-col").GetAttribute("style");

        Assert.IsTrue(style.Contains("--bit-col-dur-full:0ms"));
        Assert.IsTrue(style.Contains("--bit-col-del-full:0ms"));
    }

    [TestMethod]
    public void BitCollapseShouldRenderNoTransitionVariablesByDefault()
    {
        var component = RenderComponent<BitCollapse>();

        var style = component.Find(".bit-col").GetAttribute("style") ?? string.Empty;

        Assert.IsFalse(style.Contains("--bit-col-dur-full"));
        Assert.IsFalse(style.Contains("--bit-col-del-full"));
        Assert.IsFalse(style.Contains("--bit-col-eas"));
    }

    [TestMethod]
    [DataRow(BitColorKind.Primary, "bit-col-pbg")]
    [DataRow(BitColorKind.Secondary, "bit-col-sbg")]
    [DataRow(BitColorKind.Tertiary, "bit-col-tbg")]
    [DataRow(BitColorKind.Transparent, "bit-col-rbg")]
    public void BitCollapseShouldRespectBackground(BitColorKind background, string expectedClass)
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Background, background));

        Assert.IsTrue(component.Find(".bit-col").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitCollapseShouldRenderNoBackgroundClassByDefault()
    {
        var component = RenderComponent<BitCollapse>();

        var classList = component.Find(".bit-col").ClassList;

        Assert.IsFalse(classList.Contains("bit-col-pbg"));
        Assert.IsFalse(classList.Contains("bit-col-sbg"));
        Assert.IsFalse(classList.Contains("bit-col-tbg"));
        Assert.IsFalse(classList.Contains("bit-col-rbg"));
    }

    [TestMethod]
    public void BitCollapseShouldRenderTheRegionRoleByDefault()
    {
        var component = RenderComponent<BitCollapse>();

        Assert.AreEqual("region", component.Find(".bit-col-con").GetAttribute("role"));
    }

    [TestMethod]
    public void BitCollapseShouldRespectRole()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Role, "group"));

        Assert.AreEqual("group", component.Find(".bit-col-con").GetAttribute("role"));
    }

    [TestMethod]
    public void BitCollapseShouldRenderNoRoleForAnEmptyRole()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Role, string.Empty));

        Assert.IsNull(component.Find(".bit-col-con").GetAttribute("role"));
    }

    [TestMethod]
    public void BitCollapseShouldRespectLabelledBy()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.LabelledBy, "trigger-id"));

        Assert.AreEqual("trigger-id", component.Find(".bit-col-con").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCollapseShouldRenderNoAriaLabelledByByDefault()
    {
        var component = RenderComponent<BitCollapse>();

        Assert.IsNull(component.Find(".bit-col-con").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCollapseShouldMakeTheCollapsedContentInert()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Expanded, false));

        Assert.IsTrue(component.Find(".bit-col-con").HasAttribute("inert"));
    }

    [TestMethod]
    public void BitCollapseShouldNotMakeTheExpandedContentInert()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Expanded, true));

        Assert.IsFalse(component.Find(".bit-col-con").HasAttribute("inert"));
    }

    [TestMethod]
    public void BitCollapseShouldNotMakeAPeekInert()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Expanded, false);
            parameters.Add(p => p.CollapsedSize, "3rem");
        });

        Assert.IsFalse(component.Find(".bit-col-con").HasAttribute("inert"));
    }

    [TestMethod]
    public void BitCollapseShouldTakeTheCollapsedContentOutOfTheTabOrder()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Expanded, false));

        Assert.AreEqual("-1", component.Find(".bit-col-con").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCollapseShouldKeepTheExpandedContentInTheTabOrder()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Expanded, true));

        Assert.AreEqual("0", component.Find(".bit-col-con").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCollapseShouldKeepAPeekInTheTabOrder()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Expanded, false);
            parameters.Add(p => p.CollapsedSize, "3rem");
        });

        Assert.AreEqual("0", component.Find(".bit-col-con").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCollapseShouldTakeTheExpandedContentOutOfTheTabOrderWithANegativeTabIndex()
    {
        // -1 takes the region out of the tab order and still lets FocusAsync move the focus into it.
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Expanded, true);
            parameters.Add(p => p.TabIndex, "-1");
        });

        Assert.AreEqual("-1", component.Find(".bit-col-con").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCollapseShouldTakeADisabledContentOutOfTheTabOrder()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Expanded, true);
            parameters.Add(p => p.Disabled, true);
        });

        Assert.AreEqual("-1", component.Find(".bit-col-con").GetAttribute("tabindex"));
        Assert.IsTrue(component.Find(".bit-col").ClassList.Contains("bit-dis"));
    }

    [TestMethod]
    public void BitCollapseShouldRenderTheContentIdOnTheContentElement()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Id, "my-collapse"));

        Assert.AreEqual("my-collapse-content", component.Instance.ContentId);
        Assert.AreEqual("my-collapse-content", component.Find(".bit-col-con").GetAttribute("id"));
    }

    [TestMethod]
    public void BitCollapseShouldDeriveTheContentIdFromTheGeneratedId()
    {
        var component = RenderComponent<BitCollapse>();

        Assert.AreEqual($"{component.Instance.UniqueId}-content", component.Instance.ContentId);
        Assert.AreEqual(component.Instance.ContentId, component.Find(".bit-col-con").GetAttribute("id"));
    }

    [TestMethod]
    public void BitCollapseShouldRespectDefaultExpanded()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.DefaultExpanded, true));

        Assert.IsTrue(component.Instance.Expanded);
        Assert.IsTrue(component.Find(".bit-col-con").ClassList.Contains("bit-col-cex"));
    }

    [TestMethod]
    public void BitCollapseShouldIgnoreDefaultExpandedWhenExpandedIsSet()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.DefaultExpanded, true);
            parameters.Add(p => p.Expanded, false);
        });

        Assert.IsFalse(component.Instance.Expanded);
        Assert.IsTrue(component.Find(".bit-col-con").ClassList.Contains("bit-col-cco"));
    }

    [TestMethod]
    public async Task BitCollapseToggleAsyncShouldFlipTheState()
    {
        var component = RenderComponent<BitCollapse>();

        await component.InvokeAsync(() => component.Instance.ToggleAsync());

        Assert.IsTrue(component.Instance.Expanded);

        await component.InvokeAsync(() => component.Instance.ToggleAsync());

        Assert.IsFalse(component.Instance.Expanded);
    }

    [TestMethod]
    public async Task BitCollapseExpandAsyncAndCollapseAsyncShouldSetTheState()
    {
        var component = RenderComponent<BitCollapse>();

        await component.InvokeAsync(() => component.Instance.ExpandAsync());

        Assert.IsTrue(component.Instance.Expanded);

        await component.InvokeAsync(() => component.Instance.ExpandAsync());

        Assert.IsTrue(component.Instance.Expanded);

        await component.InvokeAsync(() => component.Instance.CollapseAsync());

        Assert.IsFalse(component.Instance.Expanded);
    }

    [TestMethod]
    public async Task BitCollapseShouldWriteBackToTheBoundValue()
    {
        var expanded = false;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Bind(p => p.Expanded, expanded, v => expanded = v);
        });

        await component.InvokeAsync(() => component.Instance.ToggleAsync());

        Assert.IsTrue(expanded);
    }

    [TestMethod]
    public async Task BitCollapseShouldCallOnChange()
    {
        var changes = new List<bool>();

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.OnChange, (bool v) => changes.Add(v));
        });

        await component.InvokeAsync(() => component.Instance.ToggleAsync());
        await component.InvokeAsync(() => component.Instance.ToggleAsync());

        Assert.AreEqual(2, changes.Count);
        Assert.IsTrue(changes[0]);
        Assert.IsFalse(changes[1]);
    }

    [TestMethod]
    public async Task BitCollapseShouldNotCallOnChangeWhenTheStateDoesNotChange()
    {
        var changes = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.OnChange, (bool _) => changes++);
        });

        await component.InvokeAsync(() => component.Instance.CollapseAsync());

        Assert.AreEqual(0, changes);
    }

    [TestMethod]
    public async Task BitCollapseShouldNotToggleAnUnboundExpanded()
    {
        var changes = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Expanded, false);
            parameters.Add(p => p.OnChange, (bool _) => changes++);
        });

        await component.InvokeAsync(() => component.Instance.ToggleAsync());

        Assert.IsFalse(component.Instance.Expanded);
        Assert.AreEqual(0, changes);
    }

    [TestMethod]
    public async Task BitCollapseShouldNotToggleWhenDisabled()
    {
        var changes = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.OnChange, (bool _) => changes++);
        });

        await component.InvokeAsync(() => component.Instance.ToggleAsync());

        Assert.IsFalse(component.Instance.Expanded);
        Assert.AreEqual(0, changes);
    }

    [TestMethod]
    public void BitCollapseShouldNotRenderTheContentOfALazyCollapseUntilItIsExpanded()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.Expanded, false);
            parameters.AddChildContent("<div>lazy content</div>");
        });

        Assert.IsFalse(component.Markup.Contains("lazy content"));

        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        Assert.IsTrue(component.Markup.Contains("lazy content"));
    }

    [TestMethod]
    public void BitCollapseShouldKeepTheContentOfALazyCollapseAfterItIsCollapsedAgain()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.Expanded, true);
            parameters.AddChildContent("<div>lazy content</div>");
        });

        Assert.IsTrue(component.Markup.Contains("lazy content"));

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        Assert.IsTrue(component.Markup.Contains("lazy content"));
    }

    [TestMethod]
    public void BitCollapseShouldRenderTheContentOfANonLazyCollapseWhileItIsCollapsed()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Expanded, false);
            parameters.AddChildContent("<div>eager content</div>");
        });

        Assert.IsTrue(component.Markup.Contains("eager content"));
    }

    [TestMethod]
    public void BitCollapseShouldUnmountTheContentAfterItIsCollapsed()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.UnmountOnCollapse, true);
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.Expanded, true);
            parameters.AddChildContent("<div>unmounted content</div>");
        });

        Assert.IsTrue(component.Markup.Contains("unmounted content"));

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        component.WaitForAssertion(() => Assert.IsFalse(component.Markup.Contains("unmounted content")),
                                   TimeSpan.FromSeconds(2));
    }

    [TestMethod]
    public void BitCollapseShouldMountTheContentAgainAfterItIsExpanded()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.UnmountOnCollapse, true);
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.Expanded, true);
            parameters.AddChildContent("<div>unmounted content</div>");
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        component.WaitForAssertion(() => Assert.IsFalse(component.Markup.Contains("unmounted content")),
                                   TimeSpan.FromSeconds(2));

        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        Assert.IsTrue(component.Markup.Contains("unmounted content"));
    }

    [TestMethod]
    public void BitCollapseShouldNotUnmountTheContentOfACollapseThatWasNeverExpanded()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.UnmountOnCollapse, true);
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.Expanded, false);
            parameters.AddChildContent("<div>never expanded</div>");
        });

        Assert.IsTrue(component.Markup.Contains("never expanded"));
    }

    [TestMethod]
    public void BitCollapseShouldNotUnmountTheContentOfAPeek()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.UnmountOnCollapse, true);
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.CollapsedSize, "3rem");
            parameters.Add(p => p.Expanded, true);
            parameters.AddChildContent("<div>peeked content</div>");
        });

        component.Render(parameters =>
        {
            parameters.Add(p => p.UnmountOnCollapse, true);
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.CollapsedSize, "3rem");
            parameters.Add(p => p.Expanded, false);
        });

        // NoAnimation ends the close within the render that started it, so what the end does has been done.
        component.Render();

        Assert.IsTrue(component.Markup.Contains("peeked content"));
    }

    [TestMethod]
    public void BitCollapseShouldRenderTheContentOfALazyPeekBeforeItIsEverExpanded()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.CollapsedSize, "3rem");
            parameters.Add(p => p.Expanded, false);
            parameters.AddChildContent("<div>peeked content</div>");
        });

        Assert.IsTrue(component.Markup.Contains("peeked content"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitCollapseShouldRespectNoClip(bool noClip)
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.NoClip, noClip);
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.Expanded, true);
        });

        Assert.AreEqual(noClip, component.Find(".bit-col").ClassList.Contains("bit-col-ncl"));
    }

    [TestMethod]
    public void BitCollapseShouldNotStopClippingWhileItIsCollapsed()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.NoClip, true);
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.Expanded, false);
        });

        Assert.IsFalse(component.Find(".bit-col").ClassList.Contains("bit-col-ncl"));
    }

    [TestMethod]
    public void BitCollapseShouldStopClippingOnlyOnceTheExpandTransitionHasFinished()
    {
        // NoClip waits for the end of the open the browser plays; the answer is held back here, so the clipping is
        // observed to stay on for as long as the open is playing.
        var invocation = Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true);

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.NoClip, true);
            parameters.Add(p => p.Expanded, false);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        Assert.AreEqual(1, invocation.Invocations.Count);
        Assert.IsFalse(component.Find(".bit-col").ClassList.Contains("bit-col-ncl"));

        invocation.SetResult(0);

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-col").ClassList.Contains("bit-col-ncl")),
                                   TimeSpan.FromSeconds(2));
    }

    [TestMethod]
    public void BitCollapseShouldStartClippingAgainWhenItStartsClosing()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.NoClip, true);
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.Expanded, true);
        });

        Assert.IsTrue(component.Find(".bit-col").ClassList.Contains("bit-col-ncl"));

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        Assert.IsFalse(component.Find(".bit-col").ClassList.Contains("bit-col-ncl"));
    }

    [TestMethod]
    public void BitCollapseShouldCallOnExpandedWhenTheExpandTransitionHasFinished()
    {
        var expandedCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.OnExpanded, () => expandedCount++);
            parameters.Add(p => p.Expanded, false);
        });

        Assert.AreEqual(0, expandedCount);

        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        WaitUntil(() => expandedCount == 1);

        Assert.AreEqual(1, expandedCount);
    }

    [TestMethod]
    public void BitCollapseShouldCallOnCollapsedWhenTheCollapseTransitionHasFinished()
    {
        var collapsedCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.OnCollapsed, () => collapsedCount++);
            parameters.Add(p => p.Expanded, true);
        });

        Assert.AreEqual(0, collapsedCount);

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        WaitUntil(() => collapsedCount == 1);

        Assert.AreEqual(1, collapsedCount);
    }

    [TestMethod]
    public void BitCollapseShouldNotCallTheTransitionCallbacksForTheStateItStartsIn()
    {
        var expandedCount = 0;
        var collapsedCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.OnExpanded, () => expandedCount++);
            parameters.Add(p => p.OnCollapsed, () => collapsedCount++);
            parameters.Add(p => p.Expanded, true);
        });

        // Nothing was drawn before the state it starts in, so no transition was ever scheduled to end.
        component.Render();

        Assert.AreEqual(0, expandedCount);
        Assert.AreEqual(0, collapsedCount);
    }

    [TestMethod]
    public async Task BitCollapseShouldCallTheTransitionCallbacksOfTheComponentDrivenChanges()
    {
        var expandedCount = 0;
        var collapsedCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.OnExpanded, () => expandedCount++);
            parameters.Add(p => p.OnCollapsed, () => collapsedCount++);
        });

        await component.InvokeAsync(() => component.Instance.ExpandAsync());

        WaitUntil(() => expandedCount == 1);

        Assert.AreEqual(1, expandedCount);

        await component.InvokeAsync(() => component.Instance.CollapseAsync());

        WaitUntil(() => collapsedCount == 1);

        Assert.AreEqual(1, collapsedCount);
    }

    [TestMethod]
    public void BitCollapseShouldReportOnlyTheLastOfSeveralTransitionsInARow()
    {
        // Every end waits on the browser's answer, which is held back here so the three transitions overlap
        // whatever the speed of the machine: each change calls off the end of the one before it.
        var invocation = Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true);

        var expandedCount = 0;
        var collapsedCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.OnExpanded, () => expandedCount++);
            parameters.Add(p => p.OnCollapsed, () => collapsedCount++);
            parameters.Add(p => p.Expanded, false);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, true));
        component.Render(parameters => parameters.Add(p => p.Expanded, false));
        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        Assert.AreEqual(3, invocation.Invocations.Count);

        invocation.SetResult(0);

        WaitUntil(() => expandedCount == 1);

        Assert.AreEqual(1, expandedCount);
        Assert.AreEqual(0, collapsedCount);
    }

    [TestMethod]
    public void BitCollapseShouldNotUnmountTheContentOfACollapseThatWasReopenedDuringTheTransition()
    {
        // The close asks the browser how long it has left and waits on the answer, which is held back here; the
        // open that lands meanwhile calls the close off, so the answer finds nothing left to unmount.
        var invocation = Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true);

        var collapsedCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.UnmountOnCollapse, true);
            parameters.Add(p => p.OnCollapsed, () => collapsedCount++);
            parameters.Add(p => p.Expanded, true);
            parameters.AddChildContent("<div>unmounted content</div>");
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        Assert.AreEqual(1, invocation.Invocations.Count);

        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        invocation.SetResult(0);

        // The close the answer was asked for has been called off, so nothing it would have done is done, and
        // nothing is reported for it; the open asks nothing, since nothing waits for its end.
        Assert.AreEqual(1, invocation.Invocations.Count);

        component.Render();

        Assert.IsTrue(component.Markup.Contains("unmounted content"));
        Assert.AreEqual(0, collapsedCount);
    }

    [TestMethod]
    [DataRow(BitDir.Rtl, true)]
    [DataRow(BitDir.Ltr, false)]
    public void BitCollapseShouldRespectDir(BitDir dir, bool isRtl)
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Dir, dir));

        var root = component.Find(".bit-col");

        Assert.AreEqual(isRtl, root.ClassList.Contains("bit-rtl"));
        Assert.AreEqual(dir.ToString().ToLowerInvariant(), root.GetAttribute("dir"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitCollapseShouldRespectForceAnimation(bool forceAnimation)
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.ForceAnimation, forceAnimation));

        Assert.AreEqual(forceAnimation, component.Find(".bit-col").ClassList.Contains("bit-fam"));
    }

    [TestMethod]
    [DataRow(BitVisibility.Visible, "")]
    [DataRow(BitVisibility.Hidden, "visibility:hidden")]
    [DataRow(BitVisibility.Collapsed, "display:none")]
    public void BitCollapseShouldRespectVisibility(BitVisibility visibility, string expectedStyle)
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Visibility, visibility));

        var style = component.Find(".bit-col").GetAttribute("style") ?? string.Empty;

        if (string.IsNullOrEmpty(expectedStyle) is false)
        {
            Assert.IsTrue(style.Contains(expectedStyle));
        }
        else
        {
            Assert.IsFalse(style.Contains("visibility:hidden"));
            Assert.IsFalse(style.Contains("display:none"));
        }
    }

    [TestMethod]
    public void BitCollapseShouldRespectStyleAndClass()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Style, "color:red");
            parameters.Add(p => p.Class, "custom-class");
        });

        var root = component.Find(".bit-col");

        Assert.IsTrue(root.GetAttribute("style").Contains("color:red"));
        Assert.IsTrue(root.ClassList.Contains("custom-class"));
    }

    [TestMethod]
    public void BitCollapseShouldRespectExpandDurationWhileItIsExpanded()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Duration, 500);
            parameters.Add(p => p.ExpandDuration, 900);
            parameters.Add(p => p.CollapseDuration, 200);
            parameters.Add(p => p.Expanded, true);
        });

        Assert.IsTrue(component.Find(".bit-col").GetAttribute("style").Contains("--bit-col-dur-full:900ms"));
    }

    [TestMethod]
    public void BitCollapseShouldRespectCollapseDurationWhileItIsCollapsed()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Duration, 500);
            parameters.Add(p => p.ExpandDuration, 900);
            parameters.Add(p => p.CollapseDuration, 200);
            parameters.Add(p => p.Expanded, false);
        });

        Assert.IsTrue(component.Find(".bit-col").GetAttribute("style").Contains("--bit-col-dur-full:200ms"));
    }

    [TestMethod]
    public void BitCollapseShouldSwapTheDurationWhenTheStateChanges()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.ExpandDuration, 900);
            parameters.Add(p => p.CollapseDuration, 200);
            parameters.Add(p => p.Expanded, false);
        });

        Assert.IsTrue(component.Find(".bit-col").GetAttribute("style").Contains("--bit-col-dur-full:200ms"));

        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        Assert.IsTrue(component.Find(".bit-col").GetAttribute("style").Contains("--bit-col-dur-full:900ms"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitCollapseShouldFallBackToDurationForTheDirectionThatHasNoneOfItsOwn(bool expanded)
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Duration, 500);
            parameters.Add(p => p.ExpandDuration, expanded ? null : 900);
            parameters.Add(p => p.CollapseDuration, expanded ? 200 : null);
            parameters.Add(p => p.Expanded, expanded);
        });

        Assert.IsTrue(component.Find(".bit-col").GetAttribute("style").Contains("--bit-col-dur-full:500ms"));
    }

    [TestMethod]
    public void BitCollapseShouldClampNegativeDirectionalDurations()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.ExpandDuration, -100);
            parameters.Add(p => p.Expanded, true);
        });

        Assert.IsTrue(component.Find(".bit-col").GetAttribute("style").Contains("--bit-col-dur-full:0ms"));
    }

    [TestMethod]
    public void BitCollapseShouldCallOnExpandingWhenTheExpandTransitionStarts()
    {
        var expandingCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Duration, 3000);
            parameters.Add(p => p.OnExpanding, () => expandingCount++);
            parameters.Add(p => p.Expanded, false);
        });

        Assert.AreEqual(0, expandingCount);

        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        Assert.AreEqual(1, expandingCount);
    }

    [TestMethod]
    public void BitCollapseShouldCallOnCollapsingWhenTheCollapseTransitionStarts()
    {
        var collapsingCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Duration, 3000);
            parameters.Add(p => p.OnCollapsing, () => collapsingCount++);
            parameters.Add(p => p.Expanded, true);
        });

        Assert.AreEqual(0, collapsingCount);

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        Assert.AreEqual(1, collapsingCount);
    }

    // OnCollapsing is where a page moves the focus out of a section that is closed from inside, which only
    // works while the content can still hold it: the callback has to run before the render that makes it inert.
    [TestMethod]
    public void BitCollapseShouldCallOnCollapsingWhileTheContentIsStillFocusable()
    {
        bool? inertWhileCollapsing = null;

        IRenderedComponent<BitCollapse>? component = null;

        component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Duration, 3000);
            parameters.Add(p => p.OnCollapsing, () => inertWhileCollapsing = component!.Find(".bit-col-con").HasAttribute("inert"));
            parameters.Add(p => p.Expanded, true);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        Assert.IsFalse(inertWhileCollapsing);
        Assert.IsTrue(component.Find(".bit-col-con").HasAttribute("inert"));
    }

    [TestMethod]
    public void BitCollapseShouldNotCallTheStartCallbacksForTheStateItStartsIn()
    {
        var expandingCount = 0;
        var collapsingCount = 0;

        RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.OnExpanding, () => expandingCount++);
            parameters.Add(p => p.OnCollapsing, () => collapsingCount++);
            parameters.Add(p => p.Expanded, true);
        });

        Assert.AreEqual(0, expandingCount);
        Assert.AreEqual(0, collapsingCount);
    }

    [TestMethod]
    public void BitCollapseShouldNotCallOnCollapsingForACollapseThatWasNeverExpanded()
    {
        var collapsingCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.OnCollapsing, () => collapsingCount++);
            parameters.Add(p => p.Expanded, false);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, true));
        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        Assert.AreEqual(1, collapsingCount);
    }

    [TestMethod]
    public void BitCollapseShouldCallTheStartCallbackBeforeTheEndCallback()
    {
        var log = new List<string>();

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Duration, 100);
            parameters.Add(p => p.OnExpanding, () => log.Add("expanding"));
            parameters.Add(p => p.OnExpanded, () => log.Add("expanded"));
            parameters.Add(p => p.Expanded, false);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        WaitUntil(() => log.Count == 2);

        CollectionAssert.AreEqual(new[] { "expanding", "expanded" }, log);
    }

    [TestMethod]
    public async Task BitCollapseShouldCallTheStartCallbacksOfTheComponentDrivenChanges()
    {
        var expandingCount = 0;
        var collapsingCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.OnExpanding, () => expandingCount++);
            parameters.Add(p => p.OnCollapsing, () => collapsingCount++);
        });

        await component.InvokeAsync(() => component.Instance.ExpandAsync());

        Assert.AreEqual(1, expandingCount);

        await component.InvokeAsync(() => component.Instance.CollapseAsync());

        Assert.AreEqual(1, collapsingCount);
    }

    [TestMethod]
    public void BitCollapseShouldRespectTabIndexWhileItIsOnTheScreen()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Expanded, true);
            parameters.Add(p => p.TabIndex, "3");
        });

        Assert.AreEqual("3", component.Find(".bit-col-con").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCollapseShouldNotLetTabIndexTakeAClosedSectionBackIntoTheTabOrder()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Expanded, false);
            parameters.Add(p => p.TabIndex, "3");
        });

        Assert.AreEqual("-1", component.Find(".bit-col-con").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCollapseShouldRespectTabIndexOnAPeek()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Expanded, false);
            parameters.Add(p => p.CollapsedSize, "3rem");
            parameters.Add(p => p.TabIndex, "2");
        });

        Assert.AreEqual("2", component.Find(".bit-col-con").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCollapseShouldHideAClosedSearchableSectionUntilItIsFound()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.HiddenUntilFound, true);
            parameters.Add(p => p.Expanded, false);
        });

        Assert.AreEqual("until-found", component.Find(".bit-col-con").GetAttribute("hidden"));
    }

    [TestMethod]
    public void BitCollapseShouldNotHideAnOpenSearchableSection()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.HiddenUntilFound, true);
            parameters.Add(p => p.Expanded, true);
        });

        Assert.IsFalse(component.Find(".bit-col-con").HasAttribute("hidden"));
    }

    [TestMethod]
    public void BitCollapseShouldRenderNoHiddenAttributeByDefault()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Expanded, false));

        Assert.IsFalse(component.Find(".bit-col-con").HasAttribute("hidden"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitCollapseShouldRespectHiddenUntilFound(bool hiddenUntilFound)
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.HiddenUntilFound, hiddenUntilFound));

        Assert.AreEqual(hiddenUntilFound, component.Find(".bit-col").ClassList.Contains("bit-col-huf"));
    }

    [TestMethod]
    public void BitCollapseShouldNotMakeAPeekSearchable()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.HiddenUntilFound, true);
            parameters.Add(p => p.CollapsedSize, "3rem");
            parameters.Add(p => p.Expanded, false);
        });

        Assert.IsFalse(component.Find(".bit-col").ClassList.Contains("bit-col-huf"));

        Assert.IsFalse(component.Find(".bit-col-con").HasAttribute("hidden"));
    }

    [TestMethod]
    public void BitCollapseShouldNotMakeASearchableSectionInert()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.HiddenUntilFound, true);
            parameters.Add(p => p.Expanded, false);
        });

        Assert.IsFalse(component.Find(".bit-col-con").HasAttribute("inert"));
    }

    [TestMethod]
    public void BitCollapseShouldHideASearchableSectionOnlyOnceTheCloseTheBrowserPlaysHasFinished()
    {
        // hidden="until-found" stops the content from being drawn, so it goes on at the end of the close the browser
        // plays - whatever set its pace - and the content is inert meanwhile, out of reach of a Tab, a click and a
        // screen reader. The browser's answer is held back here, so nothing depends on the speed of the machine.
        var invocation = Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true);

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.HiddenUntilFound, true);
            parameters.Add(p => p.Duration, 5000);
            parameters.Add(p => p.Expanded, true);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        Assert.AreEqual(1, invocation.Invocations.Count);

        Assert.IsFalse(component.Find(".bit-col-con").HasAttribute("hidden"));

        Assert.IsTrue(component.Find(".bit-col-con").HasAttribute("inert"));

        invocation.SetResult(0);

        component.WaitForAssertion(() => Assert.IsFalse(component.Find(".bit-col-con").HasAttribute("inert")),
                                   TimeSpan.FromSeconds(3));

        Assert.AreEqual("until-found", component.Find(".bit-col-con").GetAttribute("hidden"));
    }

    [TestMethod]
    public void BitCollapseShouldRevealASearchableSectionAsTheOpenStarts()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.HiddenUntilFound, true);
            parameters.Add(p => p.Duration, 5000);
            parameters.Add(p => p.Expanded, false);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        Assert.IsFalse(component.Find(".bit-col-con").HasAttribute("hidden"));
    }

    [TestMethod]
    public void BitCollapseShouldRenderTheContentOfALazySearchableCollapseBeforeItIsEverExpanded()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.HiddenUntilFound, true);
            parameters.Add(p => p.Expanded, false);
            parameters.AddChildContent("<div>searchable content</div>");
        });

        Assert.IsTrue(component.Markup.Contains("searchable content"));
    }

    [TestMethod]
    public void BitCollapseShouldNotUnmountTheContentOfASearchableCollapse()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.UnmountOnCollapse, true);
            parameters.Add(p => p.HiddenUntilFound, true);
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.Expanded, true);
            parameters.AddChildContent("<div>searchable content</div>");
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        // NoAnimation ends the close at once; the content it would have taken out stays, to be found.
        component.WaitForAssertion(() => Assert.AreEqual("until-found", component.Find(".bit-col-con").GetAttribute("hidden")));

        Assert.IsTrue(component.Markup.Contains("searchable content"));
    }

    [TestMethod]
    public void BitCollapseShouldExpandWhenTheBrowserIsAboutToRevealTheContent()
    {
        var changeCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.HiddenUntilFound, true);
            parameters.Add(p => p.ExpandedChanged, _ => { });
            parameters.Add(p => p.OnChange, _ => changeCount++);
            parameters.Add(p => p.Expanded, false);
        });

        component.Find(".bit-col-con").TriggerEvent("onbeforematch", EventArgs.Empty);

        Assert.IsTrue(component.Instance.Expanded);

        Assert.AreEqual(1, changeCount);
    }

    [TestMethod]
    public void BitCollapseShouldListenForABeforeMatchOnlyWhileItIsSearchable()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Expanded, false));

        Assert.IsFalse(component.Markup.Contains("onbeforematch"));

        component.Render(parameters => parameters.Add(p => p.HiddenUntilFound, true));

        Assert.IsTrue(component.Markup.Contains("onbeforematch"));
    }

    [TestMethod]
    public void BitCollapseShouldNotOfferADisabledSectionToFindInPage()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.HiddenUntilFound, true);
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.ExpandedChanged, _ => { });
            parameters.Add(p => p.Expanded, false);
        });

        Assert.IsFalse(component.Markup.Contains("onbeforematch"));

        Assert.IsFalse(component.Find(".bit-col-con").HasAttribute("hidden"));

        Assert.IsTrue(component.Find(".bit-col-con").HasAttribute("inert"));

        Assert.IsFalse(component.Find(".bit-col").ClassList.Contains("bit-col-huf"));
    }

    [TestMethod]
    public void BitCollapseShouldStopBeingSearchableWhenTheRevealIsRefused()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.HiddenUntilFound, true);
            parameters.Add(p => p.Expanded, false);
        });

        Assert.AreEqual("until-found", component.Find(".bit-col-con").GetAttribute("hidden"));

        component.Find(".bit-col-con").TriggerEvent("onbeforematch", EventArgs.Empty);

        Assert.IsFalse(component.Instance.Expanded);

        Assert.IsFalse(component.Find(".bit-col-con").HasAttribute("hidden"));

        Assert.IsTrue(component.Find(".bit-col-con").HasAttribute("inert"));

        Assert.IsFalse(component.Find(".bit-col").ClassList.Contains("bit-col-huf"));
    }

    [TestMethod]
    public void BitCollapseShouldBeSearchableAgainAfterTheStateChangesForReal()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.HiddenUntilFound, true);
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.Expanded, false);
        });

        component.Find(".bit-col-con").TriggerEvent("onbeforematch", EventArgs.Empty);

        Assert.IsFalse(component.Find(".bit-col-con").HasAttribute("hidden"));

        component.Render(parameters => parameters.Add(p => p.Expanded, true));
        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        component.WaitForAssertion(() => Assert.AreEqual("until-found", component.Find(".bit-col-con").GetAttribute("hidden")),
                                   TimeSpan.FromSeconds(2));
    }

    [TestMethod]
    public void BitCollapseShouldRespectExpandOnPrint()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.ExpandOnPrint, true));

        Assert.IsTrue(component.Find(".bit-col").ClassList.Contains("bit-col-eop"));
    }

    [TestMethod]
    public void BitCollapseShouldNotExpandOnPrintByDefault()
    {
        var component = RenderComponent<BitCollapse>();

        Assert.IsFalse(component.Find(".bit-col").ClassList.Contains("bit-col-eop"));
    }

    [TestMethod]
    public void BitCollapseShouldKeepTheContentToPrintDespiteLazyRender()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.ExpandOnPrint, true);
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.Expanded, false);
            parameters.AddChildContent("<div>printable</div>");
        });

        Assert.IsTrue(component.Find(".bit-col-wrp").InnerHtml.Contains("printable"));
    }

    [TestMethod]
    public void BitCollapseShouldKeepTheContentToPrintDespiteUnmountOnCollapse()
    {
        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.ExpandOnPrint, true);
            parameters.Add(p => p.UnmountOnCollapse, true);
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.Expanded, true);
            parameters.AddChildContent("<div>printable</div>");
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        // NoAnimation ends the close within the render that started it, so what the end does has been done.
        component.Render();

        Assert.IsTrue(component.Find(".bit-col-wrp").InnerHtml.Contains("printable"));
    }

    [TestMethod]
    public void BitCollapseShouldTimeTheEndOfTheTransitionOffWhatTheBrowserPlays()
    {
        // The browser reports the transition it resolved - here a reduced motion preference or a theme preset that
        // is far quicker than the Duration - and the end is reported after that rather than after the parameter.
        Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true).SetResult(10);

        var expandedCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Duration, 5000);
            parameters.Add(p => p.OnExpanded, () => expandedCount++);
            parameters.Add(p => p.Expanded, false);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        WaitUntil(() => expandedCount == 1, 2000);

        Assert.AreEqual(1, expandedCount);
    }

    [TestMethod]
    public void BitCollapseShouldWaitForTheTransitionTheBrowserPlays()
    {
        // A theme preset with a longer motion token than the default: the end waits for what the browser says is
        // left rather than for the estimate, so nothing is unmounted while the close is still playing. The answer
        // is held back here, so nothing depends on the speed of the machine.
        var invocation = Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true);

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.UnmountOnCollapse, true);
            parameters.Add(p => p.Duration, 0);
            parameters.Add(p => p.Expanded, true);
            parameters.AddChildContent("<div>content</div>");
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        // The estimate is over, and the content is still there: the browser has not said the close is.
        Assert.AreEqual(1, invocation.Invocations.Count);
        Assert.IsTrue(component.Find(".bit-col-wrp").InnerHtml.Contains("content"));

        invocation.SetResult(0);

        component.WaitForAssertion(() => Assert.IsFalse(component.Find(".bit-col-wrp").InnerHtml.Contains("content")),
                                   TimeSpan.FromSeconds(3));
    }

    [TestMethod]
    public void BitCollapseShouldAskTheBrowserOnlyOncePerTransition()
    {
        var invocation = Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true);
        invocation.SetResult(0);

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.OnExpanded, () => { });
            parameters.Add(p => p.Expanded, false);
        });

        Assert.AreEqual(0, invocation.Invocations.Count);

        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        Assert.AreEqual(1, invocation.Invocations.Count);

        // A render that changes nothing about the state starts no transition, so it asks nothing.
        component.Render(parameters => parameters.Add(p => p.NoPadding, true));

        Assert.AreEqual(1, invocation.Invocations.Count);
    }

    [TestMethod]
    public void BitCollapseShouldNotAskTheBrowserWhenNothingWaitsForTheEnd()
    {
        // Without NoClip, UnmountOnCollapse, HiddenUntilFound, OnExpanded or OnCollapsed the end of the transition
        // has nothing to do that is worth a round trip, so it is timed off the estimate.
        var invocation = Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true);

        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Expanded, false));

        component.Render(parameters => parameters.Add(p => p.Expanded, true));
        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        Assert.AreEqual(0, invocation.Invocations.Count);
    }

    [TestMethod,
        DataRow(true, false, false, false),
        DataRow(false, true, false, false),
        DataRow(false, false, true, false),
        DataRow(false, false, false, true)
    ]
    public void BitCollapseShouldAskTheBrowserOnlyWhenSomethingWaitsForTheEndOfTheClose(bool unmountOnCollapse,
                                                                                        bool hiddenUntilFound,
                                                                                        bool onCollapsed,
                                                                                        bool onExpanded)
    {
        var invocation = Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true);
        invocation.SetResult(0);

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.UnmountOnCollapse, unmountOnCollapse);
            parameters.Add(p => p.HiddenUntilFound, hiddenUntilFound);
            parameters.Add(p => p.ExpandedChanged, _ => { });
            if (onCollapsed) parameters.Add(p => p.OnCollapsed, () => { });
            if (onExpanded) parameters.Add(p => p.OnExpanded, () => { });
            parameters.Add(p => p.Expanded, true);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        // OnExpanded waits for the end of an open, not of a close.
        Assert.AreEqual(onExpanded ? 0 : 1, invocation.Invocations.Count);
    }

    [TestMethod]
    public void BitCollapseShouldAskTheBrowserWhenSomethingStartsWaitingPartWayThroughTheTransition()
    {
        // Nothing waited for the close when it started, so it was timed off the estimate; an OnCollapsed handed
        // down mid-close has the browser asked what is left of it once the estimate runs out, and the callback
        // waits for that answer rather than trusting the guess. The answer is held back here, so nothing about
        // the order depends on how fast the machine running the test is.
        var invocation = Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true);

        var collapsedCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Duration, 1000);
            parameters.Add(p => p.Expanded, true);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, false));
        component.Render(parameters => parameters.Add(p => p.OnCollapsed, () => collapsedCount++));

        Assert.AreEqual(0, invocation.Invocations.Count);

        WaitUntil(() => invocation.Invocations.Count == 1, 5000);

        Assert.AreEqual(0, collapsedCount);

        invocation.SetResult(0);

        WaitUntil(() => collapsedCount == 1, 5000);

        Assert.AreEqual(1, collapsedCount);
        Assert.AreEqual(1, invocation.Invocations.Count);
    }

    [TestMethod]
    public void BitCollapseShouldEndATransitionTheBrowserCannotTimeAtTheEstimate()
    {
        // The browser has nothing to say (null), so the estimate the end was timed off stands.
        var invocation = Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true);
        invocation.SetResult(null);

        var collapsedCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.Duration, 1000);
            parameters.Add(p => p.Expanded, true);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, false));
        component.Render(parameters => parameters.Add(p => p.OnCollapsed, () => collapsedCount++));

        Assert.AreEqual(0, collapsedCount);

        WaitUntil(() => collapsedCount == 1, 5000);

        Assert.AreEqual(1, collapsedCount);
        Assert.AreEqual(1, invocation.Invocations.Count);
    }

    [TestMethod]
    public void BitCollapseShouldNotAskTheBrowserAgainForATransitionItHasTimed()
    {
        var invocation = Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true);
        invocation.SetResult(0);

        var collapsedCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.OnCollapsed, () => collapsedCount++);
            parameters.Add(p => p.Expanded, true);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        WaitUntil(() => collapsedCount == 1, 5000);

        Assert.AreEqual(1, invocation.Invocations.Count);
    }

    [TestMethod]
    public void BitCollapseShouldNotAskTheBrowserWithoutAnimation()
    {
        var invocation = Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true);

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.NoAnimation, true);
            parameters.Add(p => p.Expanded, false);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, true));

        Assert.AreEqual(0, invocation.Invocations.Count);
    }

    [TestMethod]
    public async Task BitCollapseFocusAsyncShouldFocusTheContentRegion()
    {
        var component = RenderComponent<BitCollapse>(parameters => parameters.Add(p => p.Expanded, true));

        await component.InvokeAsync(async () => await component.Instance.FocusAsync());

        Assert.AreEqual(1, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public async Task BitCollapseShouldCallOffThePendingEndOfATransitionWhenItIsDisposed()
    {
        // The close asks the browser how long it has left; a page that navigates away meanwhile disposes the
        // collapse, and the answer landing afterwards must neither unmount nor report anything.
        var invocation = Context.JSInterop.Setup<double?>("BitBlazorUI.Collapse.getRemainingTransitionTime", _ => true);

        var collapsedCount = 0;

        var component = RenderComponent<BitCollapse>(parameters =>
        {
            parameters.Add(p => p.OnCollapsed, () => collapsedCount++);
            parameters.Add(p => p.Expanded, true);
        });

        component.Render(parameters => parameters.Add(p => p.Expanded, false));

        Assert.AreEqual(1, invocation.Invocations.Count);

        await Context.DisposeComponentsAsync();

        invocation.SetResult(0);

        await Task.Yield();

        Assert.AreEqual(0, collapsedCount);
    }
}
