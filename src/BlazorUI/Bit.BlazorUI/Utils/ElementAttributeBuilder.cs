using System.Runtime.InteropServices;

namespace Bit.BlazorUI;

public class ElementStyleBuilder : ElementAttributeBuilder
{
    protected override char Separator { get => ';'; }
}

public class ElementClassBuilder : ElementAttributeBuilder
{
    protected override char Separator { get => ' '; }
}

public abstract class ElementAttributeBuilder
{
    // The parts of a build are gathered in one list per thread, taken out while a build uses it, so a build that a
    // registrar starts (reading another builder's Value) gets a list of its own instead of writing into this one.
    [ThreadStatic] private static List<string?>? _sharedParts;

    private bool _dirty = true;
    private string? _value;
    // A registrar either returns its part or adds its parts through BitCssParts; both kinds share one list, so they run
    // in the order they were registered.
    private readonly List<Registrar> _registrars = new();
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
        _registrars.Add(new(registrar, null));
        return this;
    }

    // A registrar adding several parts writes them straight into the list the build joins, so a build still makes only
    // the final string however many parts the registrar has.
    internal ElementAttributeBuilder Register(BitCssPartsRegistrar registrar)
    {
        _registrars.Add(new(null, registrar));
        return this;
    }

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

        foreach (var registrar in _registrars)
        {
            if (registrar.Value is { } value)
            {
                var part = value();
                if (part.HasValue())
                {
                    parts.Add(part);
                }
            }
            else
            {
                registrar.Parts!(new BitCssParts(parts));
            }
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

    private readonly record struct Registrar(Func<string?>? Value, BitCssPartsRegistrar? Parts);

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
