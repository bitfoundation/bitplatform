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
    private readonly List<Func<string?>> _registrars = new();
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
        _registrars.Add(registrar);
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
            var part = registrar();
            if (part.HasValue())
            {
                parts.Add(part);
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
