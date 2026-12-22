using System.Runtime.InteropServices;

namespace Bit.BlazorUI;

public class ElementStyleBuilder : ElementAttributeBuilder
{
    protected override char Separator { get => ';'; }

    private protected override void AddShared(BitComponentBase component, BitCssParts parts) => component.BuildSharedStyle(parts);
}

public class ElementClassBuilder : ElementAttributeBuilder
{
    protected override char Separator { get => ' '; }

    private protected override void AddShared(BitComponentBase component, BitCssParts parts) => component.BuildSharedClasses(parts);
}

public abstract class ElementAttributeBuilder
{
    // The parts of a build are gathered in one list per thread, taken out while a build uses it, so a build that a
    // registrar starts (reading another builder's Value) gets a list of its own instead of writing into this one.
    [ThreadStatic] private static List<string?>? _sharedParts;

    private bool _dirty = true;
    private string? _value;
    // What gives the parts, in the order it was registered: a function returning its part, one adding its parts through
    // BitCssParts, or the component itself, for the parts every component shares. A component has two or three, kept right
    // here, so its two builders need no list of them; only more than that makes one.
    private object? _firstRegistrar;
    private object? _secondRegistrar;
    private object? _thirdRegistrar;
    private List<object>? _moreRegistrars;
    // Actioned registrars are rarely used, so the list is created with the first one registered.
    private List<Func<Action<string?>, string?>>? _actionedRegistrars;

    protected abstract char Separator { get; }

    public string? Value
    {
        get
        {
            if (_dirty)
            {
                Build();
            }
            return _value;
        }
    }

    public ElementAttributeBuilder Register(Func<string?> registrar)
    {
        AddRegistrar(registrar);
        return this;
    }

    // A registrar adding several parts writes them straight into the list the build joins, so a build still makes only
    // the final string however many parts the registrar has.
    internal ElementAttributeBuilder Register(BitCssPartsRegistrar registrar)
    {
        AddRegistrar(registrar);
        return this;
    }

    // The parts every component shares, asked of the component itself at this place among the registrars.
    internal void RegisterShared(BitComponentBase component) => AddRegistrar(component);

    public ElementAttributeBuilder Register(Func<Action<string?>, string?> actionedRegistrar)
    {
        (_actionedRegistrars ??= new()).Add(actionedRegistrar);
        return this;
    }

    public void Reset()
    {
        _dirty = true;
    }

    // Every component builds its strings here, on its first render and again after each change that resets them, so the
    // only allocation is the string itself: the parts go into the shared list and are joined straight off its span, a single
    // part is the value as it is and none is null. The order is what the actioned registrars push, then what each registrar
    // returns, then what each actioned registrar returns, with the actioned registrars run first.
    private void Build()
    {
        var parts = _sharedParts ?? new(16);
        _sharedParts = null;

        string?[]? actionedResults = null;

        if (_actionedRegistrars is { Count: > 0 } actionedRegistrars)
        {
            List<string?> pushed = [];
            actionedResults = new string?[actionedRegistrars.Count];

            for (var i = 0; i < actionedRegistrars.Count; i++)
            {
                actionedResults[i] = actionedRegistrars[i](pushed.Add);
            }

            AddParts(parts, CollectionsMarshal.AsSpan(pushed));
        }

        Run(_firstRegistrar, parts);
        Run(_secondRegistrar, parts);
        Run(_thirdRegistrar, parts);

        if (_moreRegistrars is not null)
        {
            foreach (var registrar in _moreRegistrars) Run(registrar, parts);
        }

        if (actionedResults is not null)
        {
            AddParts(parts, actionedResults);
        }

        _value = parts.Count switch
        {
            0 => null,
            1 => parts[0],
            _ => string.Join(Separator, CollectionsMarshal.AsSpan(parts))
        };
        _dirty = false;

        parts.Clear();
        _sharedParts = parts;
    }

    private void AddRegistrar(object registrar)
    {
        if (_firstRegistrar is null) _firstRegistrar = registrar;
        else if (_secondRegistrar is null) _secondRegistrar = registrar;
        else if (_thirdRegistrar is null) _thirdRegistrar = registrar;
        else (_moreRegistrars ??= []).Add(registrar);
    }

    private void Run(object? registrar, List<string?> parts)
    {
        switch (registrar)
        {
            case null:
                break;

            case BitCssPartsRegistrar addParts:
                addParts(new BitCssParts(parts));
                break;

            case BitComponentBase component:
                AddShared(component, new BitCssParts(parts));
                break;

            default:
                var part = ((Func<string?>)registrar)();
                if (part.HasValue())
                {
                    parts.Add(part);
                }
                break;
        }
    }

    private protected virtual void AddShared(BitComponentBase component, BitCssParts parts) { }

    private static void AddParts(List<string?> parts, ReadOnlySpan<string?> values)
    {
        foreach (var value in values)
        {
            if (value.HasValue())
            {
                parts.Add(value);
            }
        }
    }
}
