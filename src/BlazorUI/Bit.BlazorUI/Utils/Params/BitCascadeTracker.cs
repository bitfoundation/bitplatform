namespace Bit.BlazorUI;

/// <summary>
/// What one component remembers of the params object it takes its defaults from: the object itself, and the value
/// each parameter that object supplies held before it first did.
/// </summary>
/// <remarks>
/// A value written by the params object is not one the markup passes again on the next render, so Blazor never
/// overwrites it: once the params object stops supplying it - the property cleared, the object removed, an isolated
/// BitParams put in between - it is put back from here. Applying what the params object supplies stays the job of
/// its own <c>UpdateParameters</c>; this only undoes it.
/// </remarks>
internal sealed class BitCascadeTracker
{
    private IBitComponentParams? _cascadedParams;
    private Dictionary<string, object?>? _cascadeOriginals;

    /// <summary>
    /// Whether the params object is a copy a BitParams merged (<see cref="BitParamsScope.IsCopy"/>), asked once per params
    /// object rather than on every render under it.
    /// </summary>
    public bool IsCascadedCopy { get; private set; }

    // The parameters the params object supplies while the markup sets them, so that there is no value of the
    // component's own to record for them yet: the moment the markup lets go of one, the value it leaves behind is.
    private HashSet<string>? _cascadeSetByMarkup;

    // The class-style objects (a Classes, a Styles) the markup set and the params object supplied too, by parameter:
    // the markup's own, the params object's, and the one merged from both that was written in place of the markup's.
    private Dictionary<string, (object? Own, object Cascaded, object Merged)>? _merges;



    /// <summary>
    /// Puts back every parameter the params object supplied before and no longer does, and remembers the value each
    /// newly supplied one replaces. Called once every parameter is assigned and before the params object is applied,
    /// which is when a parameter still holds the value it had before the cascade.
    /// </summary>
    /// <param name="component">The component the params object is cascaded to.</param>
    /// <param name="map">The parameters the params object can supply to the component.</param>
    /// <param name="current">The params object cascaded to the component on this render, if any.</param>
    /// <param name="paramsChanged">Whether that is another params object than the one cascaded on the last render.</param>
    /// <returns>The parameters put back, or null when there were none.</returns>
    public List<BitCascadeMap.BitCascadeParameter>? RestoreDropped(IBitCascadeTarget component, BitCascadeMap map, IBitComponentParams? current, out bool paramsChanged)
    {
        paramsChanged = false;

        // Nothing supplied now and nothing before, which is where a component stays once a params object has gone.
        if (current is null && _cascadedParams is null) return null;

        // A merged object goes back to the markup's own once the markup lets go of it, which is the value the markup
        // left behind and so the one recorded, and put back, from here on.
        var restored = ReleaseMerges(component, map, current);

        // BitParams hands down a new object whenever what it carries changes, so the same object supplies the same
        // parameters, and only what the markup took over or let go of since is left to keep track of.
        if (ReferenceEquals(current, _cascadedParams) is false)
        {
            paramsChanged = true;

            _cascadedParams = current;
            IsCascadedCopy = current is not null && BitParamsScope.IsCopy(current);

            var supplied = current is null ? [] : map.SuppliedBy(current);

            if (_cascadeOriginals is { Count: > 0 })
            {
                List<string>? dropped = null;

                foreach (var name in _cascadeOriginals.Keys)
                {
                    if (IsSupplied(supplied, name)) continue;

                    (dropped ??= []).Add(name);
                }

                foreach (var name in dropped ?? [])
                {
                    var original = _cascadeOriginals[name];

                    _cascadeOriginals.Remove(name);

                    if (component.IsSetByMarkup(name)) continue;

                    var parameter = map.Parameters[name];

                    if (parameter.SetOnComponent(component, original) is false) continue;

                    (restored ??= []).Add(parameter);
                }
            }

            if (_cascadeSetByMarkup is { Count: > 0 })
            {
                RemoveUnsupplied(_cascadeSetByMarkup, supplied);
            }

            foreach (var parameter in supplied)
            {
                var name = parameter.Name;

                if (_cascadeOriginals?.ContainsKey(name) is true) continue;
                if (_cascadeSetByMarkup?.Contains(name) is true) continue;

                if (component.IsSetByMarkup(name))
                {
                    (_cascadeSetByMarkup ??= []).Add(name);
                }
                else
                {
                    (_cascadeOriginals ??= []).Add(name, parameter.GetFromComponent(component));
                }
            }
        }

        TrackMarkupChanges(component, map);

        return restored;
    }

    /// <summary>
    /// Puts back the value a parameter held before the params object first supplied it, while the params object still
    /// supplies it but the component has made its own choice of the setting it is part of
    /// (<see cref="BitCascadeMap.BitCascadeParameter.IsOutrankedOn"/>): a value written on an earlier render would
    /// otherwise go on outranking that choice for as long as the params object supplies it. The value stays recorded,
    /// so the parameter is put back again once the params object stops supplying it.
    /// </summary>
    /// <returns>Whether that changed what the component held.</returns>
    public bool Release(IBitCascadeTarget component, BitCascadeMap.BitCascadeParameter parameter)
    {
        if (component.IsSetByMarkup(parameter.Name)) return false;

        if (_cascadeOriginals?.TryGetValue(parameter.Name, out var original) is not true) return false;

        return parameter.SetOnComponent(component, original);
    }

    /// <summary>
    /// The class-style object to write for a parameter the markup set while the params object supplies it too - a
    /// Classes, a Styles - merged from both part by part (<see cref="IBitGeneratedParams.MergeClassStyles"/>), or null
    /// when there is nothing to write: a parameter of another kind, or one already merged from these very objects.
    /// </summary>
    /// <remarks>
    /// The parameter holds the markup's own object on the first call of a render. A later call of the same render - a
    /// component that applies its params object as it initializes and again once its parameters are set - finds the
    /// merged one there instead, and merges again from the markup's own rather than over the merged one, which would
    /// add the params object's classes a second time.
    /// </remarks>
    public object? MergeWithOwn(string name, IBitComponentParams parameters, object cascaded, object? current)
    {
        if (parameters is not IBitGeneratedParams generated) return null;

        var own = current;

        if (_merges is not null && _merges.TryGetValue(name, out var merge) && ReferenceEquals(current, merge.Merged))
        {
            if (ReferenceEquals(cascaded, merge.Cascaded)) return null;

            own = merge.Own;
        }

        var merged = generated.MergeClassStyles(name, cascaded, own);

        if (merged is null) return null;

        (_merges ??= [])[name] = (own, cascaded, merged);

        return merged;
    }

    /// <summary>
    /// Runs the setup hooks of the parameters <see cref="RestoreDropped"/> put back, which keep the state derived
    /// from a parameter in step with it exactly as they do when the markup or the params object sets one.
    /// </summary>
    /// <returns>The hooks that run asynchronously, or a completed task when there are none.</returns>
    public static Task RunSetupHooks(IBitCascadeTarget component, List<BitCascadeMap.BitCascadeParameter> restored)
    {
        List<Task>? pending = null;

        foreach (var parameter in restored)
        {
            var task = parameter.RunSetupHooks(component);

            if (task.IsCompletedSuccessfully) continue;

            (pending ??= []).Add(task);
        }

        return pending is null ? Task.CompletedTask : Task.WhenAll(pending);
    }



    /// <summary>
    /// Forgets the merge of every class-style object the markup no longer sets, or that no params object is cascaded
    /// for any more, and puts back the markup's own object where the merged one is still what the parameter holds.
    /// </summary>
    /// <returns>The parameters put back, or null when there were none.</returns>
    private List<BitCascadeMap.BitCascadeParameter>? ReleaseMerges(IBitCascadeTarget component, BitCascadeMap map, IBitComponentParams? current)
    {
        if (_merges is not { Count: > 0 }) return null;

        List<string>? released = null;

        foreach (var name in _merges.Keys)
        {
            if (current is null || component.IsSetByMarkup(name) is false) (released ??= []).Add(name);
        }

        List<BitCascadeMap.BitCascadeParameter>? restored = null;

        foreach (var name in released ?? [])
        {
            var merge = _merges[name];

            _merges.Remove(name);

            if (map.Parameters.TryGetValue(name, out var parameter) is false) continue;
            if (ReferenceEquals(parameter.GetFromComponent(component), merge.Merged) is false) continue;
            if (parameter.SetOnComponent(component, merge.Own) is false) continue;

            (restored ??= []).Add(parameter);
        }

        return restored;
    }

    private static bool IsSupplied(BitCascadeMap.BitCascadeParameter[] supplied, string name)
    {
        foreach (var parameter in supplied)
        {
            if (parameter.Name == name) return true;
        }

        return false;
    }

    /// <summary>
    /// Moves a supplied parameter the markup has started to set out of the recorded ones, since what the markup
    /// gives it is what it holds of its own now, and records one the markup has stopped setting with the value it
    /// left behind, which is what goes back once the params object stops supplying it too.
    /// </summary>
    private void TrackMarkupChanges(IBitCascadeTarget component, BitCascadeMap map)
    {
        if (_cascadeOriginals is { Count: > 0 })
        {
            List<string>? takenOver = null;

            foreach (var name in _cascadeOriginals.Keys)
            {
                if (component.IsSetByMarkup(name)) (takenOver ??= []).Add(name);
            }

            foreach (var name in takenOver ?? [])
            {
                _cascadeOriginals.Remove(name);

                (_cascadeSetByMarkup ??= []).Add(name);
            }
        }

        if (_cascadeSetByMarkup is { Count: > 0 })
        {
            List<string>? letGo = null;

            foreach (var name in _cascadeSetByMarkup)
            {
                if (component.IsSetByMarkup(name) is false) (letGo ??= []).Add(name);
            }

            foreach (var name in letGo ?? [])
            {
                _cascadeSetByMarkup.Remove(name);

                (_cascadeOriginals ??= []).Add(name, map.Parameters[name].GetFromComponent(component));
            }
        }
    }

    // Apart from RestoreDropped, which runs on every render of every component under a BitParams: a lambda capturing its
    // parameters would make the compiler allocate the closure as that method starts, whether this ever runs or not.
    private static void RemoveUnsupplied(HashSet<string> names, BitCascadeMap.BitCascadeParameter[] supplied)
    {
        names.RemoveWhere(name => IsSupplied(supplied, name) is false);
    }
}
