using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Bit.BlazorUI;

/// <summary>
/// What a <see cref="BitParams"/> hands down to everything under it: the params objects in effect there, its own
/// merged over the ones its ancestors carry. A component takes the params object it reads from it, which is merged
/// only then, the first time one asks.
/// </summary>
/// <remarks>
/// The components of the packages take their own. A params object of a type of an app's own reaches the cascading
/// parameter a component of the app reads it by, as it always did. A component of an app's own reading a params object
/// of the packages, or one handed in a <see cref="BitDeferredParams"/>, takes the scope as a cascading parameter and
/// asks it for its params object:
/// <code>
/// [CascadingParameter] public BitParamsScope? ParamsScope { get; set; }
///
/// private BitButtonParams? ButtonParams => ParamsScope?.Get&lt;BitButtonParams&gt;(BitButtonParams.ParamName);
/// </code>
/// A new scope is cascaded whenever what a <see cref="BitParams"/> carries changes, so such a component renders again
/// with it, and the params object a scope hands out stays the very same object for as long as nothing it carries has
/// changed.
/// </remarks>
public sealed class BitParamsScope
{
    // How deep a value is taken apart for its snapshot; anything deeper is compared as it is.
    internal const int MaxSnapshotDepth = 16;

    private static readonly ConcurrentDictionary<Type, PropertyInfo[]?> _copyablePropertiesCache = new();
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]?> _snapshotPropertiesCache = new();

    // What TypedKeysOfTheChain answers for a chain that lists no params object of an app's own type, which is read only.
    private static readonly List<BitParamsKey> _noTypedKeys = [];

    // Every merged copy a scope has made. Nothing but a scope ever holds one to change it, so the same copy always
    // carries the same values - down into its nested objects, since a change made to one of those in place makes
    // the next scope take a new copy. A component that is handed one can tell a change by the reference alone.
    // What the copy supplies is kept with it (BitCascadeMap.SuppliedBy).
    private static readonly ConditionalWeakTable<IBitComponentParams, BitParamsCopy> _copies = new();

    // The scope of the nearest BitParams ancestor, unless this one is isolated from it: the one params objects are
    // merged over and taken from.
    private readonly BitParamsScope? _parent;

    // The scope of the nearest BitParams ancestor, isolated or not, which an isolated one still reads the names off
    // that it hides from its content. An isolated scope takes nothing else from it, so it is kept, and pointed at the
    // new one, when its ancestors create another scope that lists the very same (see IsCreatedFrom).
    private BitParamsScope? _ancestor;

    // What each params object the scope was created from held then, in the order they were listed. A merged copy is
    // only shallow, so a nested object - a ClassStyles, an icon, a list - is the very one the markup holds, and a
    // change made to it in place shows in the copy too. What every params object held is therefore taken apart now,
    // while it can still be told apart from what it holds later.
    private readonly List<object?> _inputs;

    // What each params object the scope was created from is, in the order they were listed: its name, and its type - or,
    // for a deferred one, the very object, as its type is not known before it is made. It is all an isolated scope below
    // reads off this one: which names and types it hides.
    private readonly List<(string? Name, object Kind)> _shape;

    // The params objects the scope lists, by the name they are read by.
    private readonly Dictionary<string, NameGroup> _named;

    // The params objects the scope lists that have no name, which are read by their type.
    private readonly NameGroup? _unnamed;



    private BitParamsScope(BitParamsScope? ancestor,
                           List<object?> inputs,
                           List<(string? Name, object Kind)> shape,
                           Dictionary<string, NameGroup> named,
                           NameGroup? unnamed,
                           List<BitParamsKey> ownTypedKeys,
                           bool isIsolated)
    {
        _ancestor = ancestor;
        _parent = isIsolated ? null : ancestor;
        _inputs = inputs;
        _shape = shape;
        _named = named;
        _unnamed = unnamed;
        OwnTypedKeys = ownTypedKeys;
        IsIsolated = isIsolated;
    }



    /// <summary>
    /// Whether the <see cref="BitParams"/> ignores the params objects its ancestors provide.
    /// </summary>
    internal bool IsIsolated { get; }

    /// <summary>
    /// The params objects of an app's own type the scope lists as they are - not in a <see cref="BitDeferredParams"/> -
    /// one key a type and name, in the order each was last listed. A type is an app's own when the source generator
    /// of the packages did not write its snapshot: a type of the app, or one it derived from a type of the packages.
    /// Each reaches the components reading it through a CascadingValue of its own type, as every params object once did,
    /// so a component of the app reads it by its cascading parameter whatever it derives from.
    /// </summary>
    internal List<BitParamsKey> OwnTypedKeys { get; }



    /// <summary>
    /// The params object in effect under the <see cref="BitParams"/> for a component reading a
    /// <typeparamref name="TParams"/> by the given name, or null when there is none.
    /// </summary>
    /// <remarks>
    /// As a CascadingValue matches a cascading parameter, a params object is found by its name and by a type the
    /// component can read it as: a params object of another type under the same name - a
    /// <c>BitDropdownParams&lt;TItem, TValue&gt;</c> of other type arguments - is not. The nearest
    /// <see cref="BitParams"/> holding one is the one it comes from, merged over the one of the same type its
    /// ancestors hold; of several of one <see cref="BitParams"/>, the one listed last. A params object for every type
    /// argument - a <see cref="BitDropdownParams"/> - is a type of its own here, asked for by that type; the components of
    /// the packages take it along with theirs.
    /// </remarks>
    /// <typeparam name="TParams">The type the component reads the params object as.</typeparam>
    /// <param name="name">
    /// The name the params object is read by, its Name: the ParamName of a params type of the packages. Null finds a
    /// params object that has no name by its type alone.
    /// </param>
    public TParams? Get<TParams>(string? name) where TParams : class, IBitComponentParams
    {
        return (TParams?)Get(name, static p => p is TParams);
    }

    /// <summary>
    /// <see cref="Get{TParams}(string?)"/> for a component telling the params objects it can read by the given test, which
    /// the components of the packages ask through. It names no params type and no interface one implements: a method
    /// naming its params type in a typeof or a type argument, or along with an interface the type implements, keeps
    /// members of that params type in a trimmed app that never creates one.
    /// </summary>
    internal object? Get(string? name, Func<object, bool> canRead)
    {
        TryGet(name, canRead, out var value);

        return value;
    }

    /// <summary>
    /// The params object a component reading the given name, and the params objects the given test accepts, takes from
    /// the <see cref="BitParams"/> chain this scope ends, the way a CascadingValue of each type and name the chain lists
    /// would reach it: false when none of the <see cref="BitParams"/> lists one it can read, so a CascadingValue of the
    /// app's own farther up is what reaches it; true with null when one does but an isolated <see cref="BitParams"/>
    /// between hides it - and a deferred params object beyond it, which is never made for it, counts as one it can read
    /// unless it is made already.
    /// </summary>
    internal bool TryGet(string? name, Func<object, bool> canRead, out object? value) => TryGet(name, canRead, null, out value);

    /// <summary>
    /// <see cref="TryGet(string?, Func{object, bool}, out object?)"/> for a component of a generic type, which also reads
    /// the params object that fits every type argument (<see cref="IBitGeneralParams"/>): where the chain lists one, what
    /// it takes is every params object it can read merged into one of its own type, level by level, so that the nearest
    /// <see cref="BitParams"/> setting a parameter wins and, of one <see cref="BitParams"/>, a params object of the
    /// component's own type arguments wins over a general one, and of either kind the one listed last.
    /// </summary>
    /// <param name="name">The name the component reads its params object by.</param>
    /// <param name="canRead">Which params objects the component can read, the general one included.</param>
    /// <param name="specialize">
    /// Makes a params object of the component's own type out of a general one, and answers null for any other; null for a
    /// component that reads no general one.
    /// </param>
    /// <param name="value">The params object.</param>
    internal bool TryGet(string? name, Func<object, bool> canRead, Func<object, IBitComponentParams?>? specialize, out object? value)
    {
        name = string.IsNullOrWhiteSpace(name) ? null : name;

        var isHidden = false;

        for (var scope = this; scope is not null; scope = scope._ancestor)
        {
            var group = name is null ? scope._unnamed : scope._named.GetValueOrDefault(name);

            if (isHidden)
            {
                // Beyond an isolated BitParams nothing is taken, so a factory there is never run just to tell what it hides.
                if (group?.MayHide(canRead) is true)
                {
                    value = null;
                    return true;
                }
            }
            else if (group?.Find(canRead) is { } entry)
            {
                value = specialize is not null && scope.ListsGeneral(name!) ? scope.GetSpecialized(name!, canRead, specialize) : entry.GetValue();
                return true;
            }

            isHidden |= scope.IsIsolated;
        }

        value = null;
        return false;
    }

    // Whether this scope, or one it takes params objects from, lists a general params object under the name.
    private bool ListsGeneral(string name)
    {
        for (var scope = this; scope is not null; scope = scope._parent)
        {
            if (scope._named.GetValueOrDefault(name)?.ListsGeneral() is true) return true;
        }

        return false;
    }

    private IBitComponentParams? GetSpecialized(string name, Func<object, bool> canRead, Func<object, IBitComponentParams?> specialize)
    {
        for (var scope = this; scope is not null; scope = scope._parent)
        {
            if (scope._named.GetValueOrDefault(name) is { } group) return group.GetSpecialized(canRead, specialize);
        }

        return null;
    }

    /// <summary>
    /// The params object in effect under the <see cref="BitParams"/> for the type and the name of a params object of an
    /// app's own type, which reaches the components reading it through a CascadingValue of that type: of the
    /// <see cref="BitParams"/> chain, the one of the nearest that lists that very type, unless an isolated one between
    /// hides it.
    /// </summary>
    internal IBitComponentParams? GetTyped(BitParamsKey key)
    {
        var type = key.Type;

        TryGet(key.Name, p => p.GetType() == type, out var value);

        return (IBitComponentParams?)value;
    }

    /// <summary>
    /// The keys of the params objects of an app's own type this scope and the scopes of its ancestors list, isolated
    /// from them or not, in the order their CascadingValues are nested in, the outermost first: the farthest
    /// <see cref="BitParams"/> first, and of one <see cref="BitParams"/> the one listed last innermost. A key more than
    /// one of them lists goes where the nearest one puts it. A component of the app reading a type that more than one
    /// key's type can be read as then gets the CascadingValue of the nearest <see cref="BitParams"/>, and of its keys the
    /// one listed last - the very one the scope would hand it.
    /// </summary>
    internal List<BitParamsKey> TypedKeysOfTheChain()
    {
        List<BitParamsKey>? keys = null;
        List<BitParamsScope>? scopes = null;

        for (var scope = this; scope is not null; scope = scope._ancestor)
        {
            if (scope.OwnTypedKeys.Count > 0) (scopes ??= []).Add(scope);
        }

        if (scopes is null) return _noTypedKeys;

        for (var i = scopes.Count - 1; i >= 0; i--)
        {
            foreach (var key in scopes[i].OwnTypedKeys)
            {
                keys ??= [];
                keys.Remove(key);
                keys.Add(key);
            }
        }

        return keys!;
    }

    /// <summary>
    /// Whether the given scope is this one or the scope of one of its <see cref="BitParams"/> ancestors, isolated from
    /// them or not.
    /// </summary>
    internal bool Reaches(BitParamsScope scope)
    {
        for (var current = this; current is not null; current = current._ancestor)
        {
            if (ReferenceEquals(current, scope)) return true;
        }

        return false;
    }

    /// <summary>
    /// The names this scope and the scopes of its ancestors list, isolated from them or not.
    /// </summary>
    internal IEnumerable<string> NamesOfTheChain()
    {
        for (var scope = this; scope is not null; scope = scope._ancestor)
        {
            foreach (var name in scope._named.Keys)
            {
                yield return name;
            }
        }
    }



    /// <summary>
    /// Creates the scope of the given ancestors' scope and params objects.
    /// </summary>
    /// <param name="parent">The scope of the nearest <see cref="BitParams"/> ancestor, if any.</param>
    /// <param name="parameters">The params objects the <see cref="BitParams"/> lists.</param>
    /// <param name="isolated">Whether the <see cref="BitParams"/> ignores what its ancestors carry.</param>
    /// <param name="previous">
    /// The scope the same <see cref="BitParams"/> created before, if any. A params object merged from exactly what
    /// one of it was merged from is taken over from it as the very same object, so that the components reading it
    /// can tell it has not changed: changing one params object under a <see cref="BitParams"/> hands a new object
    /// to the components reading that one alone, and not to the readers of every other one it carries.
    /// </param>
    internal static BitParamsScope Create(BitParamsScope? parent,
                                          IEnumerable<IBitComponentParams>? parameters,
                                          bool isolated,
                                          BitParamsScope? previous = null)
    {
        var basisScope = isolated ? null : parent;
        var inputs = new List<object?>();
        var shape = new List<(string? Name, object Kind)>();
        var named = new Dictionary<string, NameGroup>(StringComparer.OrdinalIgnoreCase);
        var typedKeys = new List<BitParamsKey>();
        NameGroup? unnamed = null;

        foreach (var item in parameters ?? [])
        {
            if (item is null) continue;

            var snapshot = TakeSnapshot(item, out var isGenerated);
            var index = inputs.Count;

            inputs.Add(snapshot);

            var name = item.Name;

            name = string.IsNullOrWhiteSpace(name) ? null : name;

            shape.Add((name, item is BitDeferredParams ? item : item.GetType()));

            if (isGenerated is false && item is not BitDeferredParams)
            {
                var key = new BitParamsKey(item.GetType(), name);

                // The one listed last is the one the scope hands out of the types a component can read, so it goes last.
                typedKeys.Remove(key);
                typedKeys.Add(key);
            }

            NameGroup group;

            if (name is null)
            {
                group = unnamed ??= new(null, basisScope);
            }
            else if (named.TryGetValue(name, out group!) is false)
            {
                named.Add(name, group = new(name, basisScope));
            }

            group.Add(index, item, snapshot);
        }

        if (previous is not null)
        {
            unnamed?.TakeOver(previous._unnamed);

            foreach (var (name, group) in named)
            {
                group.TakeOver(previous._named.GetValueOrDefault(name));
            }
        }

        return new(parent, inputs, shape, named, unnamed, typedKeys, isolated);
    }

    /// <summary>
    /// Whether the params object is a copy a scope merged, which only ever changes by being replaced with another
    /// one, rather than one cascaded as it was given - by a CascadingValue of the app's own, or by a BitParams for a
    /// type that cannot be copied - which can change in place without anything telling the components reading it.
    /// </summary>
    internal static bool IsCopy(IBitComponentParams parameters) => _copies.TryGetValue(parameters, out _);

    /// <summary>
    /// Marks a params object made for the components reading it, which nothing else holds to change, as such a copy.
    /// </summary>
    internal static IBitComponentParams AsCopy(IBitComponentParams parameters)
    {
        _copies.Add(parameters, new());

        return parameters;
    }

    /// <summary>
    /// What is kept with a copy a scope merged (see <see cref="IsCopy"/>), or null for any other params object.
    /// </summary>
    internal static BitParamsCopy? CopyOf(IBitComponentParams parameters) => _copies.TryGetValue(parameters, out var copy) ? copy : null;

    /// <summary>
    /// Whether a scope created from the given ancestors' scope and params objects would carry exactly what this one
    /// does, parameter by parameter and down into every nested object, so that nothing would change for the
    /// components under it. Only the params objects listed are taken apart for it, and nothing is merged: the
    /// ancestors' scope stays the very same object for as long as what it carries stays the same.
    /// </summary>
    /// <remarks>
    /// An isolated scope takes no params object from its ancestors, only the names and the types they list, which it
    /// hides from its content. Another ancestors' scope listing the very same names and types therefore changes nothing
    /// under it: the scope is kept, and points at that one from then on, so that a change farther up - which an
    /// isolated <see cref="BitParams"/> is there to keep out - renders nothing under it again.
    /// </remarks>
    internal bool IsCreatedFrom(BitParamsScope? parent, IEnumerable<IBitComponentParams>? parameters, bool isolated)
    {
        if (isolated != IsIsolated) return false;

        var isSameAncestor = ReferenceEquals(parent, _ancestor);

        if (isSameAncestor is false && (isolated is false || ListTheSame(parent, _ancestor) is false)) return false;

        var index = 0;

        foreach (var item in parameters ?? [])
        {
            if (item is null) continue;

            if (index == _inputs.Count) return false;

            // A deferred params object is compared by its reference alone, which needs no snapshot of it made anew on
            // every render of the BitParams.
            var isSame = item is BitDeferredParams deferred
                             ? _inputs[index] is DeferredSnapshot listed && ReferenceEquals(listed.Item, deferred)
                             : AreEqual(TakeSnapshot(item, out _), _inputs[index]);

            if (isSame is false) return false;

            index++;
        }

        if (index != _inputs.Count) return false;

        if (isSameAncestor is false) _ancestor = parent;

        return true;
    }

    /// <summary>
    /// Whether two chains of <see cref="BitParams"/> scopes list the very same names and types, level by level, and
    /// isolate at the same levels: all an isolated scope below either of them reads off it.
    /// </summary>
    private static bool ListTheSame(BitParamsScope? first, BitParamsScope? second)
    {
        while (first is not null && second is not null)
        {
            if (ReferenceEquals(first, second)) return true;

            if (first.IsIsolated != second.IsIsolated || first._shape.Count != second._shape.Count) return false;

            for (var i = 0; i < first._shape.Count; i++)
            {
                var (firstName, firstKind) = first._shape[i];
                var (secondName, secondKind) = second._shape[i];

                if (string.Equals(firstName, secondName, StringComparison.OrdinalIgnoreCase) is false) return false;

                // A type, or a deferred params object, which stands for whatever it makes and is the same only as itself.
                if (ReferenceEquals(firstKind, secondKind) is false) return false;
            }

            first = first._ancestor;
            second = second._ancestor;
        }

        return first is null && second is null;
    }



    /// <summary>
    /// Creates a copy of <paramref name="overlay"/> in which every parameter it leaves unset is taken from
    /// <paramref name="basis"/>, a params object of the same type, if there is one. A type that cannot be copied -
    /// one without a public parameterless constructor - is used as is. The parameters that take one icon are one setting
    /// (<see cref="BitCascadeMap.SettingOf"/>): with any of them set on the overlay, none is taken from the basis.
    /// </summary>
    /// <param name="basis">What the overlay leaves unset is taken from.</param>
    /// <param name="overlay">The params object to copy.</param>
    /// <param name="type">The type of the copy when it is not the overlay's own: one the overlay derives from.</param>
    private static IBitComponentParams Merge(IBitComponentParams? basis, IBitComponentParams overlay, Type? type = null)
    {
        // The params types of the packages have their merge generated, which is what a WebAssembly app's start goes
        // through: the reflection below is for the types of an app's own, and the ones derived from those of the packages.
        var result = (overlay as IBitGeneratedParams)?.MergeOver(basis) ?? MergeByReflectionAs(type ?? overlay.GetType(), basis, overlay);

        if (ReferenceEquals(result, overlay) is false)
        {
            _copies.Add(result, new());
        }

        return result;
    }

    /// <summary>
    /// <see cref="Merge"/> read off the type by reflection, for a params type the source generator has not written it for.
    /// </summary>
    internal static IBitComponentParams MergeByReflection(IBitComponentParams? basis, IBitComponentParams overlay) => MergeByReflectionAs(overlay.GetType(), basis, overlay);

    [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = "A params object is of a type an app created, which the DynamicDependency of its constructor preserves.")]
    private static IBitComponentParams MergeByReflectionAs(Type type, IBitComponentParams? basis, IBitComponentParams overlay)
    {
        var properties = GetCopyableProperties(type);

        if (properties is null) return overlay;

        if (basis is not null && basis.GetType() != type)
        {
            basis = null;
        }

        var result = (IBitComponentParams)Activator.CreateInstance(type)!;

        foreach (var property in properties)
        {
            var value = property.GetValue(overlay);
            var basisValue = basis is null || IsPickedOtherwise(property) ? null : property.GetValue(basis);

            // A dictionary is merged entry by entry, so that a nested params object only adds to the attributes of
            // the one around it.
            value = property.PropertyType.IsAssignableFrom(typeof(Dictionary<string, object>))
                        ? MergeAttributes(value, basisValue)
                        : value ?? basisValue;

            property.SetValue(result, value);
        }

        return result;

        // Whether the overlay sets the setting the property is part of through another one: an XIconName of its own is not
        // joined by the XIcon of the basis, which the component would draw in its place.
        bool IsPickedOtherwise(PropertyInfo property)
        {
            var setting = BitCascadeMap.SettingOf(property.Name);

            foreach (var other in properties)
            {
                if (ReferenceEquals(other, property) is false
                    && BitCascadeMap.SettingOf(other.Name) == setting
                    && BitCascadeExtensions.IsSupplied(other.GetValue(overlay))) return true;
            }

            return false;
        }
    }

    /// <summary>
    /// What a merged copy carries for a parameter of a type a dictionary of attributes can be assigned to: a new
    /// dictionary holding the attributes of the basis and then those of the value, so that a nested params object only
    /// adds to the attributes of the one around it, when the value holds a dictionary; otherwise the value, or the
    /// basis' where it is unset.
    /// </summary>
    internal static object? MergeAttributes(object? value, object? basisValue)
    {
        if (value is not IDictionary<string, object> dictionary) return value ?? basisValue;

        var merged = basisValue is IDictionary<string, object> basisDictionary
                        ? new Dictionary<string, object>(basisDictionary)
                        : new Dictionary<string, object>(dictionary.Count);

        foreach (var (name, entry) in dictionary)
        {
            merged[name] = entry;
        }

        return merged;
    }

    /// <summary>
    /// The snapshot of a params object listed by a <see cref="BitParams"/>: the one its generated code takes, for the
    /// params types of the packages, and otherwise the one reflection takes (see <see cref="TakeSnapshot(object?, int)"/>).
    /// </summary>
    /// <param name="item">The params object.</param>
    /// <param name="isGenerated">
    /// Whether the snapshot is the one the generated code of a params type of the packages took, rather than one taken by
    /// reflection of a type of an app's own, or of one derived from a type of the packages.
    /// </param>
    internal static object? TakeSnapshot(IBitComponentParams item, out bool isGenerated)
    {
        isGenerated = false;

        // A deferred params object stands for whatever its factory makes, so it is compared as the very same object -
        // by its reference, whatever Equals a type derived from it says.
        if (item is BitDeferredParams deferred) return new DeferredSnapshot(deferred);

        if ((item as IBitGeneratedParams)?.TakeSnapshot() is { } generated)
        {
            isGenerated = true;
            return generated;
        }

        return TakeSnapshot(item, 0);
    }

    /// <summary>
    /// Takes a value apart down to its leaves, so that it can be compared with what it holds later even when it is
    /// changed in place: an object with public properties and a public parameterless constructor - a params object,
    /// a ClassStyles, an icon - property by property, a dictionary entry by entry and a collection that already
    /// holds its items item by item. Everything else - a string, a value type, a delegate, a sequence that is only
    /// produced as it is enumerated, an object of any other kind, or one nested too deep - is a leaf, compared as it
    /// is. A params type that cannot be copied is cascaded as is, so it is a leaf too, and the same only when it is
    /// the same object.
    /// </summary>
    internal static object? TakeSnapshot(object? value, int depth)
    {
        if (value is null or string or Delegate or Type || value.GetType().IsValueType) return value;

        if (depth >= MaxSnapshotDepth) return value;

        if (value is IDictionary dictionary)
        {
            var entries = new List<KeyValuePair<object, object?>>(dictionary.Count);

            foreach (DictionaryEntry entry in dictionary)
            {
                entries.Add(new(entry.Key, TakeSnapshot(entry.Value, depth + 1)));
            }

            return new DictionarySnapshot(entries);
        }

        if (value is IEnumerable sequence)
        {
            // A LINQ query or an iterator runs again on every enumeration - reading a file or a database again, or
            // using up a sequence that can only be read once - so only a collection that holds its items is read.
            if (IsMaterialized(value) is false) return value;

            var items = new List<object?>();

            foreach (var item in sequence)
            {
                items.Add(TakeSnapshot(item, depth + 1));
            }

            return new SequenceSnapshot(items);
        }

        var type = value.GetType();
        var properties = GetSnapshotProperties(type);

        if (properties is null || properties.Length == 0) return value;

        var values = new object?[properties.Length];

        for (int i = 0; i < properties.Length; i++)
        {
            values[i] = TakeSnapshot(properties[i].GetValue(value), depth + 1);
        }

        return new ObjectSnapshot(type, values);
    }

    private static bool IsMaterialized(object sequence)
    {
        return sequence is Array or ICollection
            || sequence.GetType().Namespace?.StartsWith("System.Collections", StringComparison.Ordinal) is true;
    }

    internal static bool AreEqual(object? first, object? second)
    {
        if (BitCascadeExtensions.AreSame(first, second)) return true;

        switch (first, second)
        {
            case (DeferredSnapshot firstDeferred, DeferredSnapshot secondDeferred):
                return ReferenceEquals(firstDeferred.Item, secondDeferred.Item);

            case (ObjectSnapshot firstObject, ObjectSnapshot secondObject):
                return firstObject.Type == secondObject.Type && AreAllEqual(firstObject.Values, secondObject.Values);

            case (SequenceSnapshot firstSequence, SequenceSnapshot secondSequence):
                return AreAllEqual(firstSequence.Items, secondSequence.Items);

            case (DictionarySnapshot firstDictionary, DictionarySnapshot secondDictionary):
                if (firstDictionary.Entries.Count != secondDictionary.Entries.Count) return false;

                foreach (var (key, entry) in firstDictionary.Entries)
                {
                    var index = secondDictionary.Entries.FindIndex(e => Equals(e.Key, key));

                    if (index < 0) return false;
                    if (AreEqual(entry, secondDictionary.Entries[index].Value) is false) return false;
                }

                return true;

            default:
                return false;
        }
    }

    private static bool AreAllEqual(IReadOnlyList<object?> first, IReadOnlyList<object?> second)
    {
        if (first.Count != second.Count) return false;

        for (int i = 0; i < first.Count; i++)
        {
            if (AreEqual(first[i], second[i]) is false) return false;
        }

        return true;
    }

    /// <summary>
    /// The public read-write properties of a params type, or null when the type cannot be copied.
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "A params object is of a type an app created, which the DynamicDependency of its constructor preserves.")]
    internal static PropertyInfo[]? GetCopyableProperties(Type type)
    {
        return _copyablePropertiesCache.GetOrAdd(type, static t =>
        {
            if (t.IsAbstract || t.GetConstructor(Type.EmptyTypes) is null) return null;

            return t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(p => p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0
                             && p.GetMethod!.IsPublic && p.SetMethod!.IsPublic)
                    .ToArray();
        });
    }

    /// <summary>
    /// The properties a value of a type that can be copied is taken apart by: the read-write ones, and the read-only
    /// ones holding a collection, which is changed through what it holds rather than by being assigned.
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "A params object is of a type an app created, which the DynamicDependency of its constructor preserves.")]
    internal static PropertyInfo[]? GetSnapshotProperties(Type type)
    {
        return _snapshotPropertiesCache.GetOrAdd(type, static t =>
        {
            var copyable = GetCopyableProperties(t);

            if (copyable is null) return null;

            var collections = t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                               .Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && p.GetMethod!.IsPublic
                                        && (p.CanWrite is false || p.SetMethod!.IsPublic is false)
                                        && IsCollectionType(p.PropertyType));

            return [.. copyable, .. collections];
        });

        [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Only the interfaces of a property type are read, which the trimmer keeps.")]
        static bool IsCollectionType(Type type)
        {
            if (type.IsArray || typeof(ICollection).IsAssignableFrom(type)) return true;

            return type.GetInterfaces()
                       .Append(type)
                       .Any(i => i.IsGenericType && (i.GetGenericTypeDefinition() == typeof(ICollection<>)
                                                  || i.GetGenericTypeDefinition() == typeof(IReadOnlyCollection<>)));
        }
    }



    // The type of the packages a params type of an app's own derives from, or the type itself.
    private static Type PackageTypeOf(Type type)
    {
        while (typeof(IBitGeneratedParams).IsAssignableFrom(type.BaseType)) type = type.BaseType!;

        return type;
    }



    /// <summary>
    /// The params objects a scope lists under one name, or under none: an entry for each type they are of. A
    /// <see cref="BitDeferredParams"/> joins the entry of the type it makes once a component reads that name, as its
    /// type is not known before it is made.
    /// </summary>
    private sealed class NameGroup(string? name, BitParamsScope? basisScope)
    {
        private readonly List<OwnEntry> _entries = [];

        private List<(int Index, BitDeferredParams Item, object? Snapshot)>? _pending;

        // What the components reading a general params object beside their own were handed, by the test of what each can
        // read, along with what the ancestors handed them: merged again only once that is another object.
        private Dictionary<Func<object, bool>, (IBitComponentParams? Basis, IBitComponentParams Value)>? _specialized;

        public void Add(int index, IBitComponentParams item, object? snapshot)
        {
            if (item is not BitDeferredParams deferred)
            {
                EntryOf(item).Add(index, item, snapshot);
            }
            else if (deferred.IsMade)
            {
                EntryOf(deferred.Make()).Add(index, item, snapshot);
            }
            else
            {
                (_pending ??= []).Add((index, deferred, snapshot));
            }
        }

        /// <summary>
        /// The entry a component reading params objects the given test accepts takes its params object from: of the
        /// types it can read, the one listed last.
        /// </summary>
        public OwnEntry? Find(Func<object, bool> canRead)
        {
            MakePending();

            OwnEntry? found = null;

            foreach (var entry in _entries)
            {
                if ((found is null || entry.LastIndex > found.LastIndex) && canRead(entry.Sample)) found = entry;
            }

            return found;
        }

        public bool ListsGeneral()
        {
            MakePending();

            return _entries.Exists(e => e.Sample is IBitGeneralParams);
        }

        /// <summary>
        /// The params object of the component's own type a component reading both that type and a general one takes: what
        /// the ancestors hand the component, under every general one the group lists, under every one of the component's
        /// own type it lists - each kind in the order listed.
        /// </summary>
        public IBitComponentParams? GetSpecialized(Func<object, bool> canRead, Func<object, IBitComponentParams?> specialize)
        {
            MakePending();

            var basis = BasisScope?.GetSpecialized(name!, canRead, specialize);

            if (_specialized?.TryGetValue(canRead, out var known) is true && ReferenceEquals(known.Basis, basis)) return known.Value;

            var listed = ListedFor(canRead);

            if (listed.Count == 0) return basis;

            var value = basis;
            var isFixed = true;

            foreach (var (_, item, _) in listed)
            {
                if (item is IBitGeneralParams) value = Merge(value, specialize(item)!);

                isFixed &= CanBeCopied(item.GetType());
            }

            foreach (var (_, item, _) in listed)
            {
                // One of a type the app derived is merged as the type of the packages it derives from, the one the
                // component reads, or it would be no basis of the others nor they of it.
                if (item is not IBitGeneralParams) value = Merge(value, item, PackageTypeOf(item.GetType()));
            }

            // One that cannot be copied can change in place without its snapshot telling, so what is merged from it is
            // merged anew each time it is asked for.
            if (isFixed) (_specialized ??= [])[canRead] = (basis, value!);

            return value;
        }

        /// <summary>
        /// Whether an isolated <see cref="BitParams"/> below hides a params object of the group from a component reading
        /// params objects the given test accepts, told without making any: a deferred one not made yet stands for
        /// whatever it makes, so it counts as one the component could read - the name is listed, and that is what the
        /// isolated one cascades a scope under.
        /// </summary>
        public bool MayHide(Func<object, bool> canRead)
        {
            foreach (var entry in _entries)
            {
                if (canRead(entry.Sample)) return true;
            }

            foreach (var (_, item, _) in _pending ?? [])
            {
                if (item.IsMade is false || canRead(item.Make())) return true;
            }

            return false;
        }

        /// <summary>
        /// Makes each entry hand down the very object the entry of the previous scope merged, or merges, from the same
        /// things, so the components reading it can tell it has not changed.
        /// </summary>
        public void TakeOver(NameGroup? previous)
        {
            if (previous is null || ReferenceEquals(previous.BasisScope, BasisScope) is false || HasThePendingOf(previous) is false) return;

            // Only what was merged from the very params objects still listed, so nothing keeps one that no longer is.
            foreach (var (canRead, known) in previous._specialized ?? [])
            {
                if (ListsTheSameFor(canRead, previous)) (_specialized ??= [])[canRead] = known;
            }

            foreach (var entry in _entries)
            {
                var previousEntry = previous._entries.Find(e => e.Type == entry.Type);

                if (previousEntry is not null && AreAllEqual(previousEntry.Snapshots, entry.Snapshots))
                {
                    entry.TakeOver(previousEntry);
                }
            }
        }



        private BitParamsScope? BasisScope { get; } = basisScope;

        // A type of the packages always can, which is told without the reflection the others take.
        private static bool CanBeCopied(Type type) => PackageTypeOf(type) == type || GetCopyableProperties(type) is not null;

        // Every params object of the group the given test accepts, whatever its type, in the order they were listed.
        private List<(int Index, IBitComponentParams Item, object? Snapshot)> ListedFor(Func<object, bool> canRead)
        {
            var listed = new List<(int Index, IBitComponentParams Item, object? Snapshot)>();

            foreach (var entry in _entries)
            {
                if (canRead(entry.Sample)) entry.AddListedTo(listed);
            }

            listed.Sort(static (first, second) => first.Index.CompareTo(second.Index));

            return listed;
        }

        private bool ListsTheSameFor(Func<object, bool> canRead, NameGroup previous)
        {
            var listed = ListedFor(canRead);
            var previouslyListed = previous.ListedFor(canRead);

            if (listed.Count != previouslyListed.Count) return false;

            for (var i = 0; i < listed.Count; i++)
            {
                if (listed[i].Item.GetType() != previouslyListed[i].Item.GetType()) return false;
                if (AreEqual(listed[i].Snapshot, previouslyListed[i].Snapshot) is false) return false;
            }

            return true;
        }

        // The entry of the type a params object is merged as: the one it is of, or for a deferred one the one it made.
        private OwnEntry EntryOf(IBitComponentParams instance)
        {
            var type = instance.GetType();
            var entry = _entries.Find(e => e.Type == type);

            if (entry is null) _entries.Add(entry = new(instance, name, BasisScope));

            return entry;
        }

        private void MakePending()
        {
            if (_pending is null) return;

            while (_pending.Count > 0)
            {
                var (index, item, snapshot) = _pending[0];

                // Left pending when its factory throws, so the next component asking reports it again.
                var made = item.Make();

                _pending.RemoveAt(0);

                EntryOf(made).Insert(index, item, snapshot);

                _specialized = null;
            }

            _pending = null;
        }

        private bool HasThePendingOf(NameGroup previous)
        {
            var count = _pending?.Count ?? 0;

            if ((previous._pending?.Count ?? 0) != count) return false;

            for (var i = 0; i < count; i++)
            {
                if (_pending![i].Index != previous._pending![i].Index || ReferenceEquals(_pending[i].Item, previous._pending[i].Item) is false) return false;
            }

            return true;
        }
    }

    private sealed class OwnEntry(IBitComponentParams sample, string? name, BitParamsScope? basisScope)
    {
        // Where each listed object stands in the BitParams' list, in that order.
        private readonly List<int> _indexes = [];
        private readonly List<IBitComponentParams> _items = [];

        // The listed objects are only needed to merge them, and are not kept beyond it - except where a component may still
        // merge them with those of other entries (NameGroup.GetSpecialized): the general ones and the generic ones beside.
        private readonly bool _keepsItems = sample is IBitGeneralParams || PackageTypeOf(sample.GetType()).IsGenericType;

        private IBitComponentParams? _value;
        private OwnEntry? _takenOver;

        public Type Type { get; } = sample.GetType();

        // A params object of the entry's type, which a component's test of what it can read is run on.
        public IBitComponentParams Sample { get; } = sample;

        public List<object?> Snapshots { get; } = [];

        public int LastIndex => _indexes[^1];

        public void Add(int index, IBitComponentParams item, object? snapshot)
        {
            _indexes.Add(index);
            _items.Add(item);
            Snapshots.Add(snapshot);
        }

        /// <summary>
        /// Puts a deferred params object made only now where it was listed, before anything is merged from the entry.
        /// </summary>
        public void Insert(int index, IBitComponentParams item, object? snapshot)
        {
            var at = _indexes.FindIndex(i => i > index);

            if (at < 0) at = _indexes.Count;

            _indexes.Insert(at, index);
            _items.Insert(at, item);
            Snapshots.Insert(at, snapshot);

            _takenOver = null;
        }

        public void AddListedTo(List<(int Index, IBitComponentParams Item, object? Snapshot)> listed)
        {
            for (var i = 0; i < _items.Count; i++)
            {
                listed.Add((_indexes[i], _items[i] is BitDeferredParams deferred ? deferred.Make() : _items[i], Snapshots[i]));
            }
        }

        public void TakeOver(OwnEntry previous)
        {
            if (previous._value is not null)
            {
                _value = previous._value;
            }
            else
            {
                _takenOver = previous._takenOver ?? previous;
            }
        }

        /// <summary>
        /// The merged params object handed out for the entry, merged on the first call over the one in effect for its
        /// type under the ancestors.
        /// </summary>
        public IBitComponentParams GetValue()
        {
            if (_value is not null) return _value;

            if (_takenOver is not null)
            {
                _value = _takenOver.GetValue();
                _takenOver = null;
                ReleaseItems();
                return _value;
            }

            return _value = MergeItems();
        }



        // Apart from GetValue, which every render of every component reading the entry calls: a lambda capturing a local
        // makes the compiler allocate its closure as the method that declares the local starts, before the early returns.
        private IBitComponentParams MergeItems()
        {
            // The basis is the params object of this very type the ancestors carry, as it always was: one of a type derived
            // from it, or of a type it derives from, is no basis of it.
            var type = Type;
            var value = (IBitComponentParams?)basisScope?.Get(name, p => p.GetType() == type);

            foreach (var item in _items)
            {
                value = Merge(value, item is BitDeferredParams deferred ? deferred.Make() : item);
            }

            ReleaseItems();

            return value!;
        }

        private void ReleaseItems()
        {
            if (_keepsItems is false) _items.Clear();
        }
    }



    internal sealed record ObjectSnapshot(Type Type, object?[] Values);

    // A class rather than a record, so that it compares by reference, as the deferred params object it stands for does.
    private sealed class DeferredSnapshot(BitDeferredParams item)
    {
        public BitDeferredParams Item { get; } = item;
    }

    private sealed record SequenceSnapshot(List<object?> Items);

    private sealed record DictionarySnapshot(List<KeyValuePair<object, object?>> Entries);
}



/// <summary>
/// What is known of a merged copy of a params object, which never changes: the parameters it supplies, read off it once
/// for all the components it is cascaded to rather than by each of them.
/// </summary>
internal sealed class BitParamsCopy
{
    // The map the parameters are of along with them, in one object, since circuits may share a copy: the components of
    // one params type are nearly always of one type, and those of another one (a generic component of another item type)
    // read theirs again.
    private Tuple<BitCascadeMap, BitCascadeMap.BitCascadeParameter[]>? _supplied;

    public BitCascadeMap.BitCascadeParameter[]? GetSupplied(BitCascadeMap map) => _supplied is { } supplied && ReferenceEquals(supplied.Item1, map) ? supplied.Item2 : null;

    public void SetSupplied(BitCascadeMap map, BitCascadeMap.BitCascadeParameter[] supplied) => _supplied = new(map, supplied);
}



/// <summary>
/// Identifies a params object of an app's own type the way the cascading parameter a component reads it by does: by
/// its type and by its name, which the CascadingValue component matches case-insensitively.
/// </summary>
internal readonly record struct BitParamsKey(Type Type, string? Name)
{
    public bool Equals(BitParamsKey other)
        => Type == other.Type && string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode()
        => HashCode.Combine(Type, Name is null ? 0 : StringComparer.OrdinalIgnoreCase.GetHashCode(Name));
}
