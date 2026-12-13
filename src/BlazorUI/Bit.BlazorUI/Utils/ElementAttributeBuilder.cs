using System.Text;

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

    // Every component builds its strings here, on its first render and again after each change that resets them, so it is
    // written as plain loops: the LINQ chain it was (two Selects, two Concats, a Where and a ToArray behind a string.Join)
    // allocated an iterator and a delegate per step, which the WebAssembly interpreter makes the most expensive part of a
    // BitText's first render. The order is the one that chain gave: what the actioned registrars push, then what each
    // registrar returns, then what each actioned registrar returns, with the actioned registrars run first.
    private void Build()
    {
        var separator = Separator;
        StringBuilder? builder = null;
        string? single = null;

        void Append(string? part)
        {
            if (part.HasValue() is false) return;

            if (single is null && builder is null)
            {
                single = part;
                return;
            }

            if (builder is null)
            {
                builder = new StringBuilder(single);
                single = null;
            }

            builder.Append(separator).Append(part);
        }

        string?[]? actionedResults = null;

        if (_actionedRegistrars is { Count: > 0 } actionedRegistrars)
        {
            List<string?> pushed = [];
            actionedResults = new string?[actionedRegistrars.Count];

            for (var i = 0; i < actionedRegistrars.Count; i++)
            {
                actionedResults[i] = actionedRegistrars[i](pushed.Add);
            }

            foreach (var part in pushed)
            {
                Append(part);
            }
        }

        foreach (var registrar in _registrars)
        {
            Append(registrar());
        }

        if (actionedResults is not null)
        {
            foreach (var part in actionedResults)
            {
                Append(part);
            }
        }

        _value = builder?.ToString() ?? single;
        _dirty = false;
    }
}
