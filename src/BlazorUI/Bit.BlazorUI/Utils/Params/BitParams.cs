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
/// A dropdown reads two params objects: a <see cref="BitDropdownParams{TItem, TValue}"/> of its own type arguments, and a
/// <see cref="BitDropdownParams"/>, which has none and reaches every dropdown. Of one <see cref="BitParams"/>, what the
/// first sets wins wherever each is listed; what either of a nested one sets wins over both of the outer one.
/// <br />
/// The parameters that take one icon - an XIcon, its XIconName, its XIconUrl, ... - are one setting between params objects
/// too: a nested one setting any of them takes none of the others from the outer one.
/// <br />
/// A params object is merged only when the first component reading it asks for it, and a <see cref="BitDeferredParams"/>
/// is made only then, so of the params of many components a <see cref="BitParams"/> builds only the ones the components
/// it renders read. A <see cref="BitDeferredParams"/> also lets it hold the params of a component whose assembly is
/// loaded lazily. Only a <see cref="BitDeferredParams{TParams}"/> of a params type without a ParamName is made as the
/// <see cref="BitParams"/> renders, since its name has to be read off what it makes.
/// <br />
/// What it hands down is its <see cref="BitParamsScope"/>, once under every name of the params objects it lists, so the
/// nearest of it and a CascadingValue of the app's own named after a params object is the one a component takes that
/// params object from, as with any cascading value. The components reading a name it does not list do not render again
/// when what it carries changes. A params object of an app's own type is also cascaded as its own type, merged, and
/// reaches a component of the app through its cascading parameter; a component of an app's own reading a params
/// object of the packages, or one handed in a <see cref="BitDeferredParams"/>, asks the scope for it (see
/// <see cref="BitParamsScope"/>).
/// <br />
/// A component is matched with the cascading values around it once, as it is created, so a name of the packages this
/// one starts listing after its content has rendered gets no CascadingValue of its own, which would build all of that
/// content again: the components reading it take it from this one all the same, and a CascadingValue of the app's own
/// named after it reaches them ahead of it, wherever it is, until the content is built again. A params object of an
/// app's own type does reach its components only through a CascadingValue of its type, so listing a type and name of
/// that kind no <see cref="BitParams"/> around listed before, or no longer listing one, builds the content again.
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
    private readonly BitParamsHost _host = new();
    private readonly List<BitCascadingValue> _values = [];

    // Every value cascaded besides the host and the unnamed scope, as they were last rendered: the type and name of a
    // params object of an app's own type, and, in the order each was first cascaded, a name the scope is cascaded under.
    private readonly List<BitParamsKey> _cascadedTypedKeys = [];
    private readonly List<string> _cascadedNames = [];
    private readonly HashSet<string> _cascadedNameSet = new(StringComparer.OrdinalIgnoreCase);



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
                    Isolated = parameter.Value is true;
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

        // Ahead of the render, so a component reading a name no CascadingValue of this one carries, which the host tells
        // here, reads the new scope - as does any rendered with the content before the CascadingValues are.
        _host.Update(_scope);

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

        // The host never changes, so it is cascaded fixed, at no cost to the components reading it: it is where a
        // component reading a name no CascadingValue of this one carries takes its params object from (see BitParamsHost).
        _values.Add(new(_host, null, true, typeof(BitParamsHost)));

        // The unnamed scope is what a nested BitParams refines, and what a component of an app's own asks.
        _values.Add(new(_scope, null, false, typeof(BitParamsScope)));

        // The scope again under every name it lists, which the components reading that name take their params object
        // from (see BitComponentBase.TakeParamsFromScope): being a cascading value of that name, it is matched against a
        // CascadingValue of the app's own of the same name by which of the two is nearer, and only the components
        // reading one of the names subscribe to it. A params object of an app's own type is cascaded as its own type too,
        // merged, for the cascading parameter of the app's component reading it. What its ancestors carry is cascaded
        // again here, isolated or not, so that becoming isolated, or no longer, changes what the chain carries and never
        // its shape - and so that the nearest BitParams carrying a name is the one a component asks, as it always was.
        //
        // The provider renders its content at the end of the chain, so a chain that gains, loses or reorders a value
        // tears down and builds again every component under it, with all the state they hold. A params object of an
        // app's own type reaches a component only through a CascadingValue of its type, which has to be there when the
        // component is created, so the keys follow the chain all the same - nested so that the nearest BitParams, and of
        // its keys the one listed last, is the one a component of the app gets, and dropped once no BitParams lists them,
        // so a CascadingValue of the app's own farther up reaches it again - and a change of them builds the content
        // again. A name is only ever added, and only then, or before the first render: a name listed at any other time
        // reaches the components through the host instead, with no CascadingValue of its own.
        var typedKeys = _scope.TypedKeysOfTheChain();

        if (_contentHost is null || typedKeys.SequenceEqual(_cascadedTypedKeys) is false)
        {
            _cascadedTypedKeys.Clear();
            _cascadedTypedKeys.AddRange(typedKeys);

            foreach (var name in _scope.NamesOfTheChain())
            {
                if (_cascadedNameSet.Add(name)) _cascadedNames.Add(name);
            }
        }

        // The names come last, so that under a name this one lists, the scope is nearer than a params object of an app's
        // type it lists under it: the scope then hands a component of the packages the one of the types it can read
        // listed last.
        foreach (var key in _cascadedTypedKeys)
        {
            _values.Add(new(_scope.GetTyped(key), key.Name, false, key.Type));
        }

        foreach (var name in _cascadedNames)
        {
            _values.Add(new(_scope, name, false, typeof(BitParamsScope)));
        }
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
