using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// Provides cascading parameter values for the bit BlazorUI components.
/// </summary>
/// <remarks>
/// Every component under it takes each parameter it did not set for itself from the params object of its
/// type, so what a <see cref="BitParams"/> carries is a default and never an override.
/// <br />
/// A Classes or a Styles - any parameter of a ClassStyles type - the component sets for itself is merged with the
/// params object's part by part instead: for a part both set, the params' class or style comes first and the
/// component's own after, and a part only one of them sets is taken as it is. That holds for a component another one
/// renders too (the button of a BitCopyButton), whatever classes the outer one hands it. The root Class and Style are
/// not class-style objects: the component's own replaces the params object's, as for every other parameter. A part of
/// the page that must not take the params object's classes sets its own Classes on a nested <see cref="BitParams"/>.
/// <br />
/// A nested <see cref="BitParams"/> refines the one around it: a params object of a type the outer one carries
/// too only replaces the parameters it sets, and the rest are still taken from the outer one, unless
/// <see cref="Isolated"/> is set.
/// <br />
/// A params object is merged only when the first component reading it asks for it, and a <see cref="BitDeferredParams"/>
/// is made only then, so of the params of many components a <see cref="BitParams"/> builds only the ones the components
/// it renders read. A <see cref="BitDeferredParams"/> also lets it hold the params of a component whose assembly is
/// loaded lazily. What it hands down is one <see cref="BitParamsScope"/>, which each component takes its params object
/// from; a component of an app's own that does not derive from <see cref="BitComponentBase"/> asks it for its own.
/// <br />
/// The params objects are read on every render of this component, so assigning a new list or changing a
/// property of one of its objects reaches every component under it once the component that owns them
/// re-renders - and only then, since a render that changes nothing is not passed on to them. A parameter a params
/// object stops setting - cleared, removed with its object, or hidden by an <see cref="Isolated"/> one - goes back
/// to the value the component held before.
/// </remarks>
public class BitParams : ComponentBase
{
    private BitParamsScope? _scope;
    private ContentHost? _contentHost;
    private readonly RenderFragment _renderContent;
    private readonly List<BitCascadingValue> _values = [];



    public BitParams()
    {
        _renderContent = RenderContent;
    }



    [CascadingParameter] private BitParamsScope? ParentScope { get; set; }



    /// <summary>
    /// The content to which the values should be provided.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Ignores the params objects the <see cref="BitParams"/> ancestors provide, so the components under this one
    /// take their defaults from this one alone, and their own defaults for everything else.
    /// </summary>
    [Parameter] public bool Isolated { get; set; }

    /// <summary>
    /// List of parameters to provide for the children components: params objects such as a <see cref="BitButtonParams"/>,
    /// and <see cref="BitDeferredParams"/> that make theirs only when a component asks for them.
    /// Of two params objects of the same type, the later one only replaces the parameters it sets.
    /// </summary>
    [Parameter] public IEnumerable<IBitComponentParams>? Parameters { get; set; }



    public override Task SetParametersAsync(ParameterView parameters)
    {
        foreach (var parameter in parameters)
        {
            switch (parameter.Name)
            {
                case nameof(ChildContent):
                    ChildContent = (RenderFragment?)parameter.Value;
                    break;

                case nameof(Isolated):
                    Isolated = (bool)parameter.Value;
                    break;

                case nameof(Parameters):
                    Parameters = (IEnumerable<IBitComponentParams>?)parameter.Value;
                    break;

                case nameof(ParentScope):
                    ParentScope = (BitParamsScope?)parameter.Value;
                    break;
            }
        }

        // What the params objects carry has not changed, so there is nothing to tell the components under this
        // one: only the content is refreshed, and the cascading values keep the instances they already hold.
        // Rendering them again would make every consumer re-render, since a cascaded object always counts as a
        // possible change.
        if (_contentHost is not null && _scope is not null && _scope.IsCreatedFrom(ParentScope, Parameters, Isolated))
        {
            _contentHost.Refresh(ChildContent);

            return Task.CompletedTask;
        }

        _scope = BitParamsScope.Create(ParentScope, Parameters, Isolated, _scope);

        UpdateValues();

        return base.SetParametersAsync(ParameterView.Empty);
    }



    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(IBitComponentParams))]
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
#pragma warning disable ASP0006
        builder.OpenComponent<BitCascadingValueProvider>(0);
        builder.AddComponentParameter(1, nameof(BitCascadingValueProvider.Values), _values);
        builder.AddComponentParameter(2, nameof(BitCascadingValueProvider.ChildContent), _renderContent);
        builder.CloseComponent();
#pragma warning restore ASP0006
    }



    private void UpdateValues()
    {
        _values.Clear();

        if (_scope is null) return;

        // Only the scope is cascaded: each component takes its own params object from it (see
        // BitComponentBase.TakeParamsFromScope), and the scope merges that object the first time one asks for it.
        _values.Add(new(_scope, null, false, typeof(BitParamsScope)));
    }

    private void RenderContent(RenderTreeBuilder builder)
    {
        builder.OpenComponent<ContentHost>(0);
        builder.AddComponentParameter(1, nameof(ContentHost.ChildContent), ChildContent);
        builder.AddComponentReferenceCapture(2, host => _contentHost = (ContentHost)host);
        builder.CloseComponent();
    }



    /// <summary>
    /// Renders the content of a <see cref="BitParams"/>, so it can be refreshed on its own whenever the params
    /// objects stay the same and the cascading values around it need not be rendered again.
    /// </summary>
    private sealed class ContentHost : ComponentBase
    {
        [Parameter] public RenderFragment? ChildContent { get; set; }

        public void Refresh(RenderFragment? childContent)
        {
            ChildContent = childContent;

            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, ChildContent);
        }
    }
}
