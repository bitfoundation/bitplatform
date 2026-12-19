using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils.Params;

/// <summary>
/// Which params object a component takes when a <see cref="BitParams"/> and a CascadingValue of the app's own named after
/// a params object both reach it - the nearer of the two, as between any two cascading values - and which components
/// render again when what a <see cref="BitParams"/> carries changes.
/// </summary>
[TestClass]
public class BitParamsCascadeOrderTests : BunitTestContext
{
    [TestMethod]
    public void ABitParamsInsideACascadingValueOfTheAppsOwnShouldWin()
    {
        var own = new BitButtonParams { Size = BitSize.Small };

        var component = RenderComponent<CascadingValue<BitButtonParams>>(value =>
        {
            value.Add(p => p.Name, BitButtonParams.ParamName);
            value.Add(p => p.Value, own);
            value.AddChildContent<BitParams>(bitParams =>
            {
                bitParams.Add(p => p.Parameters, [new BitButtonParams { Size = BitSize.Large }]);
                bitParams.AddChildContent<StaticButtonHost>();
            });
        });

        var button = component.FindComponent<BitButton>().Instance;

        Assert.AreEqual(BitSize.Large, button.CascadingParameters?.Size);
        Assert.IsTrue(component.Find("button").ClassList.Contains("bit-btn-lg"));
    }

    [TestMethod]
    public void ACascadingValueOfTheAppsOwnInsideABitParamsShouldWin()
    {
        var own = new BitButtonParams { Size = BitSize.Small };

        var component = RenderComponent<BitParams>(bitParams =>
        {
            bitParams.Add(p => p.Parameters, [new BitButtonParams { Size = BitSize.Large }]);
            bitParams.AddChildContent<CascadingValue<BitButtonParams>>(value =>
            {
                value.Add(p => p.Name, BitButtonParams.ParamName);
                value.Add(p => p.Value, own);
                value.AddChildContent<StaticButtonHost>();
            });
        });

        Assert.AreSame(own, component.FindComponent<BitButton>().Instance.CascadingParameters);
        Assert.IsTrue(component.Find("button").ClassList.Contains("bit-btn-sm"));
    }

    [TestMethod]
    public void TheNearestBitParamsShouldWinOverACascadingValueBetweenItAndAnOuterOne()
    {
        // The inner BitParams lists no button params, but carries the outer one's again, as it always did: the nearest
        // BitParams is the one a component asks.
        var component = RenderComponent<BitParams>(outer =>
        {
            outer.Add(p => p.Parameters, [new BitButtonParams { Size = BitSize.Large }]);
            outer.AddChildContent<CascadingValue<BitButtonParams>>(value =>
            {
                value.Add(p => p.Name, BitButtonParams.ParamName);
                value.Add(p => p.Value, new BitButtonParams { Size = BitSize.Small });
                value.AddChildContent<BitParams>(inner =>
                {
                    inner.Add(p => p.Parameters, [new BitTagParams { Color = BitColor.Error }]);
                    inner.AddChildContent<StaticButtonHost>();
                });
            });
        });

        Assert.IsTrue(component.Find("button").ClassList.Contains("bit-btn-lg"));
    }

    [TestMethod]
    public void AnIsolatedBitParamsShouldHideWhatItsAncestorsCarryFromACascadingValueBetweenThem()
    {
        var component = RenderComponent<BitParams>(outer =>
        {
            outer.Add(p => p.Parameters, [new BitButtonParams { Size = BitSize.Large }]);
            outer.AddChildContent<CascadingValue<BitButtonParams>>(value =>
            {
                value.Add(p => p.Name, BitButtonParams.ParamName);
                value.Add(p => p.Value, new BitButtonParams { Size = BitSize.Small });
                value.AddChildContent<BitParams>(inner =>
                {
                    inner.Add(p => p.Isolated, true);
                    inner.AddChildContent<StaticButtonHost>();
                });
            });
        });

        var button = component.Find("button");

        Assert.IsNull(component.FindComponent<BitButton>().Instance.CascadingParameters);
        Assert.IsFalse(button.ClassList.Contains("bit-btn-lg"));
        Assert.IsFalse(button.ClassList.Contains("bit-btn-sm"));
    }

    [TestMethod]
    public void ABitParamsListingNoTypeTheComponentReadsUnderItsNameShouldLetAnOuterCascadingValueThrough()
    {
        var own = new BitButtonParams { Size = BitSize.Small };

        var component = RenderComponent<CascadingValue<BitButtonParams>>(value =>
        {
            value.Add(p => p.Name, BitButtonParams.ParamName);
            value.Add(p => p.Value, own);
            value.AddChildContent<BitParams>(bitParams =>
            {
                bitParams.Add(p => p.Parameters, [new SameNamedParams()]);
                bitParams.AddChildContent<StaticButtonHost>();
            });
        });

        Assert.AreSame(own, component.FindComponent<BitButton>().Instance.CascadingParameters);
    }

    [TestMethod]
    public void TheOrderShouldFollowTheTreeWhenTheBitParamsChanges()
    {
        var own = new BitButtonParams { Size = BitSize.Small };

        var component = RenderComponent<CascadingValue<BitButtonParams>>(value =>
        {
            value.Add(p => p.Name, BitButtonParams.ParamName);
            value.Add(p => p.Value, own);
            value.AddChildContent<ParamsSwitch>(parameters => parameters.Add(p => p.Initial, [new BitButtonParams { Size = BitSize.Large }]));
        });

        var host = component.FindComponent<ParamsSwitch>();

        Assert.AreEqual(BitSize.Large, component.FindComponent<BitButton>().Instance.CascadingParameters?.Size);

        // A params object no longer listed leaves the CascadingValue farther up in effect again.
        host.Instance.Set([]);

        Assert.AreSame(own, component.FindComponent<BitButton>().Instance.CascadingParameters);

        host.Instance.Set([new BitButtonParams { Size = BitSize.Small }]);

        Assert.AreEqual(BitSize.Small, component.FindComponent<BitButton>().Instance.CascadingParameters?.Size);
    }

    [TestMethod]
    public void ACascadingValueOfTheAppsOwnShouldWinForANameListedAfterTheFirstRender()
    {
        // A name listed after the content rendered gets no CascadingValue of its own, which would build the content
        // again, so a CascadingValue of the app's own named after it reaches the components ahead of the BitParams.
        var own = new BitButtonParams { Size = BitSize.Small };

        var component = RenderComponent<CascadingValue<BitButtonParams>>(value =>
        {
            value.Add(p => p.Name, BitButtonParams.ParamName);
            value.Add(p => p.Value, own);
            value.AddChildContent<ParamsSwitch>();
        });

        var button = component.FindComponent<BitButton>().Instance;

        component.FindComponent<ParamsSwitch>().Instance.Set([new BitButtonParams { Size = BitSize.Large }]);

        Assert.AreSame(button, component.FindComponent<BitButton>().Instance);
        Assert.AreSame(own, button.CascadingParameters);
    }

    [TestMethod]
    public void ALoadingComponentShouldTakeTheNearerOfABitParamsAndACascadingValue()
    {
        var own = new BitLoadingParams { Color = BitColor.Error };

        var outside = RenderComponent<CascadingValue<BitLoadingParams>>(value =>
        {
            value.Add(p => p.Name, BitLoadingParams.ParamName);
            value.Add(p => p.Value, own);
            value.AddChildContent<BitParams>(bitParams =>
            {
                bitParams.Add(p => p.Parameters, [new BitLoadingParams { Color = BitColor.Success }]);
                bitParams.AddChildContent<BitCircleLoading>();
            });
        });

        Assert.AreEqual(BitColor.Success, outside.FindComponent<BitCircleLoading>().Instance.CascadingParameters?.Color);

        var inside = RenderComponent<BitParams>(bitParams =>
        {
            bitParams.Add(p => p.Parameters, [new BitLoadingParams { Color = BitColor.Success }]);
            bitParams.AddChildContent<CascadingValue<BitLoadingParams>>(value =>
            {
                value.Add(p => p.Name, BitLoadingParams.ParamName);
                value.Add(p => p.Value, own);
                value.AddChildContent<BitCircleLoading>();
            });
        });

        Assert.AreSame(own, inside.FindComponent<BitCircleLoading>().Instance.CascadingParameters);
    }

    [TestMethod]
    public void AnErrorBoundaryShouldTakeTheNearerOfABitParamsAndACascadingValue()
    {
        var own = new BitErrorBoundaryParams { Class = "own" };

        var outside = RenderComponent<CascadingValue<BitErrorBoundaryParams>>(value =>
        {
            value.Add(p => p.Name, BitErrorBoundaryParams.ParamName);
            value.Add(p => p.Value, own);
            value.AddChildContent<BitParams>(bitParams =>
            {
                bitParams.Add(p => p.Parameters, [new BitErrorBoundaryParams { Class = "scope" }]);
                bitParams.AddChildContent<BitErrorBoundary>(boundary => boundary.AddChildContent("<p>ok</p>"));
            });
        });

        Assert.AreEqual("scope", outside.FindComponent<BitErrorBoundary>().Instance.CascadingParameters?.Class);

        var inside = RenderComponent<BitParams>(bitParams =>
        {
            bitParams.Add(p => p.Parameters, [new BitErrorBoundaryParams { Class = "scope" }]);
            bitParams.AddChildContent<CascadingValue<BitErrorBoundaryParams>>(value =>
            {
                value.Add(p => p.Name, BitErrorBoundaryParams.ParamName);
                value.Add(p => p.Value, own);
                value.AddChildContent<BitErrorBoundary>(boundary => boundary.AddChildContent("<p>ok</p>"));
            });
        });

        Assert.AreSame(own, inside.FindComponent<BitErrorBoundary>().Instance.CascadingParameters);
    }

    [TestMethod]
    public void AComponentOfTheAppsOwnShouldTakeTheNearerOfABitParamsAndACascadingValueOfItsType()
    {
        // OwnParamsReader derives from BitComponentBase and reads a params type of the app's own by its cascading
        // parameter, which the BitParams cascades as that type.
        var component = RenderComponent<CascadingValue<FakeMergeParams>>(value =>
        {
            value.Add(p => p.Name, "M");
            value.Add(p => p.Value, new FakeMergeParams { Text = "own" });
            value.AddChildContent<BitParams>(bitParams =>
            {
                bitParams.Add(p => p.Parameters, [new FakeMergeParams { Text = "scope" }]);
                bitParams.AddChildContent<BitParamsTests.OwnParamsReader>();
            });
        });

        component.MarkupMatches("<div class=\"own-reader\">scope</div>");
    }

    [TestMethod]
    public void AComponentOfTheAppsOwnNotDerivedFromBitComponentBaseShouldTakeAParamsObjectOfItsTypeByItsCascadingParameter()
    {
        var component = RenderComponent<BitParams>(outer =>
        {
            outer.Add(p => p.Parameters, [new FakeMergeParams { Number = 1, Text = "outer" }]);
            outer.AddChildContent<BitParams>(inner =>
            {
                inner.Add(p => p.Parameters, [new FakeMergeParams { Text = "inner" }]);
                inner.AddChildContent<NamedMergeReader>();
            });
        });

        // Merged over the outer one, as a component of the packages gets it.
        component.MarkupMatches("1|inner");
    }

    [TestMethod]
    public void AComponentReadingANameTheBitParamsDoesNotListShouldNotRenderAgainWhenItChanges()
    {
        var component = RenderComponent<ParamsSwitch>(parameters => parameters.Add(p => p.WithTag, true));

        component.Instance.Set([new BitButtonParams { Size = BitSize.Small }]);

        var button = component.FindComponent<BitButton>();
        var tag = component.FindComponent<BitTag>();
        var buttonRenders = button.RenderCount;
        var tagRenders = tag.RenderCount;

        component.Instance.Set([new BitButtonParams { Size = BitSize.Large }]);

        Assert.AreEqual(buttonRenders + 1, button.RenderCount);
        Assert.AreEqual(tagRenders, tag.RenderCount);
        Assert.IsTrue(component.Find("button").ClassList.Contains("bit-btn-lg"));
    }

    [TestMethod]
    public void ANewParamsObjectOfTheSameValuesShouldRenderNothingAgain()
    {
        var component = RenderComponent<ParamsSwitch>(parameters => parameters.Add(p => p.WithTag, true));

        component.Instance.Set([new BitButtonParams { Size = BitSize.Small }, new BitTagParams { Color = BitColor.Error }]);

        var button = component.FindComponent<BitButton>();
        var tag = component.FindComponent<BitTag>();
        var buttonRenders = button.RenderCount;
        var tagRenders = tag.RenderCount;

        component.Instance.Set([new BitButtonParams { Size = BitSize.Small }, new BitTagParams { Color = BitColor.Error }]);

        Assert.AreEqual(buttonRenders, button.RenderCount);
        Assert.AreEqual(tagRenders, tag.RenderCount);
    }

    [TestMethod]
    public void ChangingWhatTheParamsObjectsHoldShouldKeepTheComponentsUnderIt()
    {
        var component = RenderComponent<ParamsSwitch>(parameters => parameters.Add(p => p.WithTag, true));

        component.Instance.Set([new BitButtonParams { Size = BitSize.Small }, new BitTagParams { Color = BitColor.Error }]);

        var button = component.FindComponent<BitButton>().Instance;
        var tag = component.FindComponent<BitTag>().Instance;

        component.Instance.Set([new BitButtonParams { Size = BitSize.Large }]);
        component.Instance.Set([new BitTagParams { Color = BitColor.Info }, new BitButtonParams()]);
        component.Instance.Set([]);

        Assert.AreSame(button, component.FindComponent<BitButton>().Instance);
        Assert.AreSame(tag, component.FindComponent<BitTag>().Instance);
    }

    [TestMethod]
    public void ListingANewNameAfterTheFirstRenderShouldKeepTheComponentsUnderItAndReachThem()
    {
        var component = RenderComponent<ParamsSwitch>(parameters => parameters.Add(p => p.WithTag, true));

        component.Instance.Set([new BitButtonParams { Size = BitSize.Small }]);

        var button = component.FindComponent<BitButton>().Instance;
        var tag = component.FindComponent<BitTag>().Instance;

        Assert.IsNull(tag.CascadingParameters);

        component.Instance.Set([new BitButtonParams { Size = BitSize.Small }, new BitTagParams { Color = BitColor.Error }]);

        Assert.AreSame(button, component.FindComponent<BitButton>().Instance);
        Assert.AreSame(tag, component.FindComponent<BitTag>().Instance);
        Assert.AreEqual(BitColor.Error, tag.CascadingParameters?.Color);

        component.Instance.Set([new BitButtonParams { Size = BitSize.Small }, new BitTagParams { Color = BitColor.Info }]);

        Assert.AreEqual(BitColor.Info, tag.CascadingParameters?.Color);

        component.Instance.Set([new BitButtonParams { Size = BitSize.Small }]);

        Assert.AreSame(tag, component.FindComponent<BitTag>().Instance);
        Assert.IsNull(tag.CascadingParameters);
    }

    [TestMethod]
    public void ANameListedAfterTheFirstRenderShouldRenderOnlyItsOwnReadersAgain()
    {
        var component = RenderComponent<ParamsSwitch>(parameters => parameters.Add(p => p.WithTag, true));

        component.Instance.Set([]);
        component.Instance.Set([new BitTagParams { Color = BitColor.Error }]);

        var button = component.FindComponent<BitButton>();
        var tag = component.FindComponent<BitTag>();
        var buttonRenders = button.RenderCount;
        var tagRenders = tag.RenderCount;

        component.Instance.Set([new BitTagParams { Color = BitColor.Info }]);

        Assert.AreEqual(buttonRenders, button.RenderCount);
        Assert.AreEqual(tagRenders + 1, tag.RenderCount);
        Assert.AreEqual(BitColor.Info, tag.Instance.CascadingParameters?.Color);
    }

    [TestMethod]
    public void ANameAnOuterBitParamsListsAfterTheFirstRenderShouldReachTheComponentsUnderAnInnerOne()
    {
        var component = RenderComponent<ContentSwitch>(parameters => parameters.Add(p => p.ChildContent, (RenderFragment)(content =>
        {
            content.OpenComponent<BitParams>(0);
            content.AddComponentParameter(1, nameof(BitParams.Parameters), new IBitComponentParams[] { new BitButtonParams { Size = BitSize.Small } });
            content.AddComponentParameter(2, nameof(BitParams.ChildContent), (RenderFragment)(inner =>
            {
                inner.OpenComponent<StaticTagHost>(0);
                inner.CloseComponent();
            }));
            content.CloseComponent();
        })));

        var tag = component.FindComponent<BitTag>().Instance;

        component.Instance.Set([new BitTagParams { Color = BitColor.Error }]);

        Assert.AreSame(tag, component.FindComponent<BitTag>().Instance);
        Assert.AreEqual(BitColor.Error, tag.CascadingParameters?.Color);

        component.Instance.Set([]);

        Assert.IsNull(tag.CascadingParameters);
    }

    [TestMethod]
    public void AParamsObjectOfTheAppsOwnTypeNoLongerListedShouldLetTheCascadingValueFartherUpThroughAgain()
    {
        var component = RenderComponent<CascadingValue<FakeMergeParams>>(value =>
        {
            value.Add(p => p.Name, "M");
            value.Add(p => p.Value, new FakeMergeParams { Text = "own" });
            value.AddChildContent<ContentSwitch>(parameters => parameters.Add(p => p.ChildContent, (RenderFragment)(content =>
            {
                content.OpenComponent<BitParamsTests.OwnParamsReader>(0);
                content.CloseComponent();
            })));
        });

        var host = component.FindComponent<ContentSwitch>();

        host.Instance.Set([new FakeMergeParams { Text = "scope" }]);

        component.MarkupMatches("<div class=\"own-reader\">scope</div>");

        host.Instance.Set([]);

        component.MarkupMatches("<div class=\"own-reader\">own</div>");
    }

    [TestMethod]
    public void AnIsolatedBitParamsShouldRenderNothingUnderItAgainWhenWhatItsAncestorsCarryChanges()
    {
        var component = RenderComponent<ContentSwitch>(parameters => parameters.Add(p => p.ChildContent, (RenderFragment)(content =>
        {
            content.OpenComponent<BitParams>(0);
            content.AddComponentParameter(1, nameof(BitParams.Isolated), true);
            content.AddComponentParameter(2, nameof(BitParams.ChildContent), (RenderFragment)(inner =>
            {
                inner.OpenComponent<StaticButtonHost>(0);
                inner.CloseComponent();
            }));
            content.CloseComponent();
        })));

        component.Instance.Set([new BitButtonParams { Size = BitSize.Small }]);

        var button = component.FindComponent<BitButton>();
        var renders = button.RenderCount;

        component.Instance.Set([new BitButtonParams { Size = BitSize.Large }]);
        component.Instance.Set([new BitButtonParams { Size = BitSize.Medium }]);

        Assert.AreEqual(renders, button.RenderCount);
        Assert.IsNull(button.Instance.CascadingParameters);

        // Listing another type changes what the isolated one hides, which it still hides.
        component.Instance.Set([new BitButtonParams { Size = BitSize.Medium }, new BitParamsTests.WideButtonParams { Size = BitSize.Small }]);

        Assert.IsNull(component.FindComponent<BitButton>().Instance.CascadingParameters);
    }

    [TestMethod]
    public void AComponentOfTheAppsOwnShouldTakeTheNearerBitParamsObjectOfABaseTypeOverAFartherOneOfADerivedType()
    {
        var component = RenderComponent<BitParams>(outer =>
        {
            outer.Add(p => p.Parameters, [new DerivedNamedParams { Text = "outer" }]);
            outer.AddChildContent<BitParams>(inner =>
            {
                inner.Add(p => p.Parameters, [new BaseNamedParams { Text = "inner" }]);
                inner.AddChildContent<BaseNamedReader>();
            });
        });

        component.MarkupMatches("inner");
    }

    [TestMethod]
    public void AComponentOfTheAppsOwnShouldTakeTheParamsObjectListedLastWhenTheListIsReordered()
    {
        var component = RenderComponent<ContentSwitch>(parameters => parameters.Add(p => p.ChildContent, (RenderFragment)(content =>
        {
            content.OpenComponent<BaseNamedReader>(0);
            content.CloseComponent();
        })));

        component.Instance.Set([new DerivedNamedParams { Text = "derived" }, new BaseNamedParams { Text = "base" }]);

        component.MarkupMatches("base");

        component.Instance.Set([new BaseNamedParams { Text = "base" }, new DerivedNamedParams { Text = "derived" }]);

        component.MarkupMatches("derived");
    }

    [TestMethod]
    public void ANestedParamsObjectShouldBeMergedOverTheOuterOneOfItsVeryType()
    {
        // The outer BitParams lists a params object of a type derived from BitButtonParams after its BitButtonParams:
        // the inner BitButtonParams is merged over the outer BitButtonParams, never over the derived one.
        var component = RenderComponent<BitParams>(outer =>
        {
            outer.Add(p => p.Parameters, [new BitButtonParams { Color = BitColor.Error }, new BitParamsTests.WideButtonParams { Size = BitSize.Small }]);
            outer.AddChildContent<BitParams>(inner =>
            {
                inner.Add(p => p.Parameters, [new BitButtonParams { Variant = BitVariant.Text }]);
                inner.AddChildContent<ScopeReader>();
            });
        });

        var scope = component.FindComponent<ScopeReader>().Instance.ParamsScope!;
        var merged = scope.Get<BitButtonParams>(BitButtonParams.ParamName)!;

        Assert.AreEqual(typeof(BitButtonParams), merged.GetType());
        Assert.AreEqual(BitColor.Error, merged.Color);
        Assert.AreEqual(BitVariant.Text, merged.Variant);
        Assert.IsNull(merged.Size);

        var wide = scope.Get<BitParamsTests.WideButtonParams>(BitButtonParams.ParamName)!;

        Assert.AreEqual(BitSize.Small, wide.Size);
        Assert.IsNull(wide.Variant);
    }

    [TestMethod]
    public void ANestedParamsObjectOfADerivedTypeShouldNotBeMergedOverTheOuterOneOfItsBaseType()
    {
        var component = RenderComponent<BitParams>(outer =>
        {
            outer.Add(p => p.Parameters, [new BitButtonParams { Color = BitColor.Error }]);
            outer.AddChildContent<BitParams>(inner =>
            {
                inner.Add(p => p.Parameters, [new BitParamsTests.WideButtonParams { Size = BitSize.Small }]);
                inner.AddChildContent<ScopeReader>();
            });
        });

        var wide = component.FindComponent<ScopeReader>().Instance.ParamsScope!.Get<BitParamsTests.WideButtonParams>(BitButtonParams.ParamName)!;

        Assert.AreEqual(BitSize.Small, wide.Size);
        Assert.IsNull(wide.Color);
    }



    private sealed class StaticButtonHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitButton>(0);
            builder.AddComponentParameter(1, nameof(BitButton.Title), "Save");
            builder.CloseComponent();
        }
    }

    private sealed class StaticTagHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitTag>(0);
            builder.AddComponentParameter(1, nameof(BitTag.Text), "Tag");
            builder.CloseComponent();
        }
    }

    /// <summary>
    /// Renders a BitParams over a button - and a tag, given <see cref="WithTag"/> - each inside a host of no parameters,
    /// so changing what the BitParams lists reaches them only through what it cascades.
    /// </summary>
    private sealed class ParamsSwitch : ComponentBase
    {
        private IBitComponentParams[] _params = [];

        [Parameter] public IBitComponentParams[] Initial { get; set; } = [];

        [Parameter] public bool WithTag { get; set; }

        protected override void OnInitialized()
        {
            _params = Initial;
        }

        public void Set(IBitComponentParams[] parameters)
        {
            _params = parameters;

            InvokeAsync(StateHasChanged);
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitParams>(0);
            builder.AddComponentParameter(1, nameof(BitParams.Parameters), _params);
            builder.AddComponentParameter(2, nameof(BitParams.ChildContent), (RenderFragment)(content =>
            {
                content.OpenComponent<StaticButtonHost>(0);
                content.CloseComponent();

                if (WithTag)
                {
                    content.OpenComponent<StaticTagHost>(1);
                    content.CloseComponent();
                }
            }));
            builder.CloseComponent();
        }
    }

    /// <summary>
    /// A component of an app's own, not derived from BitComponentBase, reading a params type of its own by its
    /// cascading parameter, the way every params object was read before the scope.
    /// </summary>
    private sealed class NamedMergeReader : ComponentBase
    {
        [CascadingParameter(Name = "M")] public FakeMergeParams? Params { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, $"{Params?.Number}|{Params?.Text}");
        }
    }

    private sealed class ScopeReader : ComponentBase
    {
        [CascadingParameter] public BitParamsScope? ParamsScope { get; set; }
    }

    /// <summary>
    /// Renders a BitParams over the given content, so changing what the BitParams lists reaches the content only
    /// through what it cascades.
    /// </summary>
    private sealed class ContentSwitch : ComponentBase
    {
        private IBitComponentParams[] _params = [];

        [Parameter] public RenderFragment? ChildContent { get; set; }

        public void Set(IBitComponentParams[] parameters)
        {
            _params = parameters;

            InvokeAsync(StateHasChanged);
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitParams>(0);
            builder.AddComponentParameter(1, nameof(BitParams.Parameters), _params);
            builder.AddComponentParameter(2, nameof(BitParams.ChildContent), ChildContent);
            builder.CloseComponent();
        }
    }

    public class BaseNamedParams : IBitComponentParams
    {
        public string Name => "X";

        public string? Text { get; set; }
    }

    public sealed class DerivedNamedParams : BaseNamedParams;

    private sealed class BaseNamedReader : ComponentBase
    {
        [CascadingParameter(Name = "X")] public BaseNamedParams? Params { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, Params?.Text);
        }
    }

    private sealed class SameNamedParams : IBitComponentParams
    {
        public string Name => BitButtonParams.ParamName;
    }
}
