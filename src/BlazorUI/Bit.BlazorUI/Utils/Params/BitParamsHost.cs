namespace Bit.BlazorUI;

/// <summary>
/// What a <see cref="BitParams"/> cascades once, unnamed and fixed, beside its scope: the scope in effect under it right
/// now, and the components reading a name it cascades no scope under, which it tells itself when what they read changes.
/// </summary>
/// <remarks>
/// A component is matched with the cascading values it reads once, as it is created, and never again. A name a
/// <see cref="BitParams"/> starts listing only after its content has rendered can therefore reach the components already
/// there through no new CascadingValue: putting one in around them would tear them all down and build them again, with
/// all the state they hold. So such a name is never cascaded on its own; a component that reads it finds this host
/// instead - fixed, so cascading it costs no subscription - takes its params object from the scope it holds, and is told
/// here when that changes. It is told only when what it reads changes, so a component reading a name no
/// <see cref="BitParams"/> lists does not render again when something else changes.
/// </remarks>
internal sealed class BitParamsHost
{
    private readonly HashSet<BitParamsHostReader> _readers = [];



    /// <summary>
    /// The scope of the <see cref="BitParams"/> as it is now.
    /// </summary>
    public BitParamsScope? Scope { get; private set; }



    /// <summary>
    /// Takes the scope the <see cref="BitParams"/> has just created in place of the one before it, and tells every
    /// component reading a name of it that the change reaches.
    /// </summary>
    public void Update(BitParamsScope scope)
    {
        var previous = Scope;

        Scope = scope;

        if (previous is null || ReferenceEquals(previous, scope) || _readers.Count == 0) return;

        // A reader refreshed here can leave the host, so the readers are copied first.
        var readers = _readers.ToArray();
        Dictionary<(string Name, Func<object, bool> CanRead), bool>? changes = null;

        foreach (var reader in readers)
        {
            if (reader.IsIn(this) is false) continue;

            // A component that came by the scope of a BitParams farther up, under its name, is told by that CascadingValue
            // once that BitParams creates a new scope - which then is no longer the one the chain of this new one ends at.
            if (reader.Cascade is BitParamsScope bound && scope.Reaches(bound) is false) continue;

            var key = (reader.Name, reader.CanRead);

            changes ??= [];

            if (changes.TryGetValue(key, out var changed) is false)
            {
                var wasFound = previous.TryGet(reader.Name, reader.CanRead, reader.Specialize, out var before);
                var isFound = scope.TryGet(reader.Name, reader.CanRead, reader.Specialize, out var after);

                // A params object a scope merged from exactly what the one before it merged it from is the very same
                // object, so a reference that stayed the same is a params object that did not change.
                changed = wasFound != isFound || ReferenceEquals(before, after) is false;

                changes.Add(key, changed);
            }

            if (changed) reader.Refresh();
        }
    }



    internal void Add(BitParamsHostReader reader) => _readers.Add(reader);

    internal void Remove(BitParamsHostReader reader) => _readers.Remove(reader);
}



/// <summary>
/// A component that reads a params object by its name and can take it from a <see cref="BitParamsHost"/>, which tells it
/// when what it reads changes.
/// </summary>
internal interface IBitParamsHostReader
{
    /// <summary>
    /// Takes the params object anew, as a pass of the component's parameters would, and renders again with it: the
    /// parameters keep what the markup last set.
    /// </summary>
    void RefreshParamsFromHost();
}



/// <summary>
/// What a component reading a params object by its name remembers of the <see cref="BitParamsHost"/> it reads it from:
/// one per component, made the first time one reaches it.
/// </summary>
internal sealed class BitParamsHostReader(IBitParamsHostReader owner)
{
    private BitParamsHost? _host;

    // The params object the component's own cascading parameter held on its latest pass - a CascadingValue of the app's
    // own farther up, or nothing - which is what it reads again once no BitParams lists one it can read.
    private object? _own;

    // What was last made out of a general params object of a CascadingValue of the app's own, and the snapshot of what that
    // held then: handed out again for as long as it holds the same, rather than made anew on every pass.
    private IBitComponentParams? _specialized;
    private object? _specializedSnapshot;



    public string Name { get; private set; } = string.Empty;

    public Func<object, bool> CanRead { get; private set; } = static _ => false;

    public Func<object, IBitComponentParams?>? Specialize { get; private set; }

    /// <summary>
    /// What the component got under the name on its latest pass: nothing, or the scope of a <see cref="BitParams"/>
    /// farther up that cascades one under it.
    /// </summary>
    public object? Cascade { get; private set; }

    /// <summary>
    /// Whether the component is taking its params object anew outside a pass of its parameters, when what its
    /// cascading parameter holds is the params object taken last time rather than its own.
    /// </summary>
    public bool IsRefreshing { get; private set; }



    /// <summary>
    /// The params object a component takes on a pass of its parameters, or on a refresh: of what is cascaded under its
    /// name, the scope of the nearest <see cref="BitParams"/> listing it, or a CascadingValue of the app's own when that
    /// is nearer - and, for a name the nearest <see cref="BitParams"/> cascades no scope under, the params object in
    /// effect in the scope the host holds.
    /// </summary>
    /// <param name="reader">The reader the component holds, made here the first time one is needed.</param>
    /// <param name="owner">The component.</param>
    /// <param name="host">The host the component got, if any.</param>
    /// <param name="cascade">What the component got under the name: a scope, a params object of the app's own, or nothing.</param>
    /// <param name="current">What the component's own cascading parameter holds.</param>
    /// <param name="name">The name the component reads its params object by.</param>
    /// <param name="canRead">Which params objects the component can read.</param>
    public static object? Take(ref BitParamsHostReader? reader,
                               IBitParamsHostReader owner,
                               BitParamsHost? host,
                               object? cascade,
                               object? current,
                               string name,
                               Func<object, bool> canRead)
    {
        return Take(ref reader, owner, host, cascade, current, null, name, canRead, null);
    }

    /// <summary>
    /// <see cref="Take(ref BitParamsHostReader?, IBitParamsHostReader, BitParamsHost?, object?, object?, string, Func{object, bool})"/>
    /// for a component of a generic type, which also reads the params object for every type argument.
    /// </summary>
    /// <param name="reader">The reader the component holds, made here the first time one is needed.</param>
    /// <param name="owner">The component.</param>
    /// <param name="host">The host the component got, if any.</param>
    /// <param name="cascade">What the component got under the name: a scope, a params object of the app's own, or nothing.</param>
    /// <param name="current">What the component's own cascading parameter holds.</param>
    /// <param name="general">
    /// The general params object of the nearest CascadingValue of the app's own holding one, which the component takes
    /// where nothing nearer is one it can read. One of the component's own type goes ahead of it: which of the two is the
    /// nearer is not known then.
    /// </param>
    /// <param name="name">The name the component reads its params object by.</param>
    /// <param name="canRead">Which params objects the component can read.</param>
    /// <param name="specialize">
    /// Makes a params object of the component's own type out of a general one (<see cref="IBitGeneralParams"/>), for a
    /// component that reads one.
    /// </param>
    public static object? Take(ref BitParamsHostReader? reader,
                               IBitParamsHostReader owner,
                               BitParamsHost? host,
                               object? cascade,
                               object? current,
                               object? general,
                               string name,
                               Func<object, bool> canRead,
                               Func<object, IBitComponentParams?>? specialize)
    {
        var own = reader is { IsRefreshing: true } ? reader._own : current;

        // A CascadingValue of the app's own is nearer than any BitParams cascading a scope under the name.
        if (cascade is not (null or BitParamsScope))
        {
            reader?.Leave();
            return cascade is IBitGeneralParams ? MakeSpecialized(ref reader, owner, cascade, specialize) ?? own : OwnOrGeneral(ref reader);
        }

        if (host?.Scope is not { } scope)
        {
            reader?.Leave();
            return cascade is BitParamsScope bound && bound.TryGet(name, canRead, specialize, out var boundValue) ? boundValue : OwnOrGeneral(ref reader);
        }

        // The scope of the nearest BitParams, under the name: its CascadingValue tells the component of every change.
        if (ReferenceEquals(cascade, scope))
        {
            reader?.Leave();
        }
        else
        {
            // Nothing under the name, or the scope of a BitParams farther up: the nearest BitParams may list the name now,
            // or start to, without a CascadingValue of it the component could read it by. No CascadingValue of the app's
            // own lies between the two, or the component would have got that.
            (reader ??= new(owner)).Join(host, cascade, own, name, canRead, specialize);
        }

        return scope.TryGet(name, canRead, specialize, out var value) ? value : OwnOrGeneral(ref reader);

        object? OwnOrGeneral(ref BitParamsHostReader? reader) => own ?? (general is null ? null : MakeSpecialized(ref reader, owner, general, specialize));
    }



    public bool IsIn(BitParamsHost host) => ReferenceEquals(_host, host);

    public void Refresh()
    {
        IsRefreshing = true;

        try
        {
            owner.RefreshParamsFromHost();
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    /// <summary>
    /// Stops being told of the changes of the host, as the component no longer reads its params object from it, or is
    /// going away.
    /// </summary>
    public void Leave()
    {
        _host?.Remove(this);
        _host = null;
        _own = null;
        Cascade = null;
    }



    private static IBitComponentParams? MakeSpecialized(ref BitParamsHostReader? reader, IBitParamsHostReader owner, object general, Func<object, IBitComponentParams?>? specialize)
    {
        if (specialize is null) return null;

        reader ??= new(owner);

        var snapshot = BitParamsScope.TakeSnapshot((IBitComponentParams)general, out _);
        IBitComponentParams? made = null;

        // One of an app's own type that cannot be copied is no snapshot but itself, so what is made of it is taken apart.
        if (ReferenceEquals(snapshot, general))
        {
            if ((made = specialize(general)) is null) return null;

            snapshot = BitParamsScope.TakeSnapshot(made, out _);
        }

        if (reader._specialized is not null && BitParamsScope.AreEqual(snapshot, reader._specializedSnapshot)) return reader._specialized;

        if ((made ??= specialize(general)) is null) return null;

        reader._specializedSnapshot = snapshot;

        return reader._specialized = BitParamsScope.AsCopy(made);
    }

    private void Join(BitParamsHost host, object? cascade, object? own, string name, Func<object, bool> canRead, Func<object, IBitComponentParams?>? specialize)
    {
        if (ReferenceEquals(_host, host) is false)
        {
            _host?.Remove(this);
            _host = host;
            host.Add(this);
        }

        _own = own;
        Cascade = cascade;
        Name = name;
        CanRead = canRead;
        Specialize = specialize;
    }
}
