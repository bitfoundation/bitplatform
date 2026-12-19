namespace Bit.BlazorUI;

public abstract partial class BitComponentBase : IBitCascadeTarget
{
    // The map of this component's type, looked up once rather than on every render.
    private BitCascadeMap? _cascadeMap;
    private bool _isCascadeMapResolved;

    // What this component remembers of the params object it takes its defaults from, created with the first one.
    private BitCascadeTracker? _cascadeTracker;

    // Whether the params object cascaded on the last render is another one than the one before it.
    private bool _isCascadeRenewed;



    /// <summary>
    /// Whether the params object cascaded on the last render is another one than the one cascaded before it, which
    /// BitParams only hands down when something that params object carries has changed - possibly in place, inside
    /// an object the component already holds.
    /// </summary>
    internal bool IsCascadeRenewed => _isCascadeRenewed;



    /// <summary>
    /// Whether the markup set the named parameter on this render. Each class that tracks its own parameters adds
    /// them, so the answer covers the whole hierarchy; <see cref="HasNotBeenSet"/> is its public negation.
    /// </summary>
    private protected virtual bool IsSetByMarkup(string name)
    {
        var parameter = AssignedParameterOf(name);

        return parameter is not BitComponentBaseParameter.None && (_assignedParameters & parameter) == parameter;
    }

    /// <summary>
    /// The params object cascaded to this component, if it reads one. The generated code of a component reads its
    /// cascading parameter directly; any other one is read through reflection.
    /// </summary>
    private protected virtual IBitComponentParams? CascadedParams => GetCascadeMap()?.GetParams(this);

    /// <summary>
    /// The scope of the nearest <see cref="BitParams"/>, which the component takes its params object from.
    /// </summary>
    [CascadingParameter] private protected BitParamsScope? CascadingParamsScope { get; set; }

    /// <summary>
    /// Takes the component's params object from the scope of the nearest <see cref="BitParams"/>, unless one reached
    /// it through a CascadingValue of the app's own. The source generator writes it for each component of the
    /// packages; a component of an app's own has its cascading parameter of a params type read and written through
    /// reflection here.
    /// </summary>
    private protected virtual void TakeParamsFromScope(BitParamsScope? scope)
    {
        if (BitCascadeMap.CascadeOf(GetType()) is not { } cascade) return;

        var taken = _cascadeTracker?.TakenFromScope;
        var current = cascade.Get(this);

        // Only the object taken from a scope before is replaced: any other one came through a CascadingValue of the
        // app's own, which Blazor assigns again on every render it reaches the component.
        if (current is not null && ReferenceEquals(current, taken) is false) return;

        var next = (IBitComponentParams?)scope?.Get(cascade.Name, cascade.CanRead);

        if (ReferenceEquals(next, current) is false) cascade.Set(this, next);

        if (next is not null || taken is not null) (_cascadeTracker ??= new()).TakenFromScope = next;
    }

    // Asked through HasNotBeenSet, not IsSetByMarkup: a class outside the assemblies that see IsSetByMarkup adds its
    // own parameters by overriding HasNotBeenSet, so only that answer covers them too.
    bool IBitCascadeTarget.IsSetByMarkup(string name) => HasNotBeenSet(name) is false;

    BitDir? IBitCascadeTarget.OwnDir
    {
        get => _dir;
        set => _dir = value;
    }



    /// <summary>
    /// Puts back every parameter the params object of this component supplied before and no longer does, and
    /// remembers the value each newly supplied one replaces. Runs once every parameter is assigned and before the
    /// params object is applied, which is when a parameter still holds the value it had before the cascade.
    /// </summary>
    /// <returns>
    /// The setup hooks of the restored parameters that run asynchronously, or a completed task when there are none.
    /// </returns>
    /// <summary>
    /// Brings up to date what the component derives from a parameter the params object has just written: rebuilds
    /// the strings its [ResetClassBuilder] and [ResetStyleBuilder] name and runs its [CallOnSet] hook, exactly as
    /// the generated code does when the markup changes it, so that no params object has to remember to.
    /// </summary>
    internal void OnTakenFromCascade(string name)
    {
        var parameter = GetCascadeMap()?.Parameters.GetValueOrDefault(name);

        // A parameter the map does not know is one nothing is known about, so both strings are rebuilt.
        if (parameter?.ResetsClass ?? true) ClassBuilder.Reset();
        if (parameter?.ResetsStyle ?? true) StyleBuilder.Reset();

        parameter?.RunSetupHook(this);
    }

    /// <summary>
    /// Whether the params object may write the named parameter on this render: the markup has set neither it nor any
    /// parameter it is one setting with (<see cref="BitCascadeMap.BitCascadeParameter.IsOutrankedOn"/>). A value the
    /// params object wrote on an earlier render, before the component made its own choice of that setting, is put
    /// back here, since it would otherwise go on outranking that choice.
    /// </summary>
    internal bool MayTakeFromCascade(string name)
    {
        if (HasNotBeenSet(name) is false) return false;

        var parameter = GetCascadeMap()?.Parameters.GetValueOrDefault(name);

        if (parameter is null || parameter.IsOutrankedOn(this) is false) return true;

        ReleaseCascadeParameter(parameter);

        return false;
    }

    /// <summary>
    /// The class-style object (a Classes, a Styles) to write for a parameter the markup set while the params object
    /// supplies it too: the two merged part by part, the params' class or style first and the component's own after,
    /// so a component that adds a class or a style of its own keeps the ones the params object gives every component
    /// of its kind. Null when there is nothing to write - the markup left the parameter unset, or it is of any other
    /// kind, which the markup's own value outranks as a whole.
    /// </summary>
    internal object? MergeWithCascade(string name, object cascaded, object? current)
    {
        if (HasNotBeenSet(name)) return null;

        var parameters = CascadedParams;

        if (parameters is null) return null;

        return (_cascadeTracker ??= new()).MergeWithOwn(name, parameters, cascaded, current);
    }

    /// <summary>
    /// Puts back the value the named parameter held before the params object wrote it, while the params object
    /// still supplies it but the component has set something that outranks it in a way no name tells - a size class
    /// of its own beside a cascaded custom size. The value stays recorded, so the parameter is restored again once
    /// the params object stops supplying it.
    /// </summary>
    internal void ReleaseCascadeParameter(string name)
    {
        var parameter = GetCascadeMap()?.Parameters.GetValueOrDefault(name);

        if (parameter is null) return;

        ReleaseCascadeParameter(parameter);
    }



    private void ReleaseCascadeParameter(BitCascadeMap.BitCascadeParameter parameter)
    {
        if (_cascadeTracker?.Release(this, parameter) is not true) return;

        if (parameter.ResetsClass) ClassBuilder.Reset();
        if (parameter.ResetsStyle) StyleBuilder.Reset();

        parameter.RunSetupHook(this);
    }



    private Task RestoreDroppedCascadeParameters()
    {
        _isCascadeRenewed = false;

        var current = CascadedParams;

        // Nothing supplied now and nothing before, which is where every component outside a BitParams stays.
        if (current is null && _cascadeTracker is null) return Task.CompletedTask;

        var map = GetCascadeMap();

        if (map is null) return Task.CompletedTask;

        var restored = (_cascadeTracker ??= new()).RestoreDropped(this, map, current, out var paramsChanged);

        // A params object supplied again unchanged writes nothing (TakeFromCascade compares every value), so neither
        // does it rebuild anything. A new one - which BitParams only hands down when something that params object
        // carries has changed - writes every object it supplies again, since one changed in place reaches the
        // component as the very object it already holds.
        _isCascadeRenewed = paramsChanged;

        // A params object cascaded as it was given - through a CascadingValue of the app's own - is not handed down
        // anew when what it carries changes, so a nested object changed in place - a ClassStyles, an icon - cannot be
        // told apart from one left as it was. The strings are rebuilt on every render under it, as they always were.
        if (current is not null && BitParamsScope.IsCopy(current) is false)
        {
            ClassBuilder.Reset();
            StyleBuilder.Reset();
        }

        if (restored is null) return Task.CompletedTask;

        foreach (var parameter in restored)
        {
            if (parameter.ResetsClass) ClassBuilder.Reset();
            if (parameter.ResetsStyle) StyleBuilder.Reset();
        }

        return BitCascadeTracker.RunSetupHooks(this, restored);
    }

    private BitCascadeMap? GetCascadeMap()
    {
        if (_isCascadeMapResolved) return _cascadeMap;

        _cascadeMap = BitCascadeMap.For(GetType());
        _isCascadeMapResolved = true;

        return _cascadeMap;
    }
}
