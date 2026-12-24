using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// Counts renders of the components under a rendered root - "how many items rendered". A component type is either a
/// closed type, or an open generic one (<c>typeof(_BitDropdownItem&lt;,&gt;)</c>) that matches every closed form of it, or a
/// base type (<c>typeof(BitInputBase&lt;&gt;)</c>) that matches what derives from it.
/// </summary>
/// <remarks>
/// bUnit's <c>RenderCount</c> is not a component's own renders: bUnit raises it for the component's own render and
/// again for every render of a component under it, unless the component itself rendered with changes in the same batch
/// (<c>BunitRenderer.UpdateDisplayAsync</c> / <c>UpdateParents</c>). A dropdown whose 200 items render once each counts
/// 201. So <see cref="Sum{TComponent}"/> - the plain sum of the <c>RenderCount</c>s - is exact only for components that
/// render no component of their own (the leaves: a field, an item, a cell), and <see cref="RenderLog"/> is what counts
/// the own renders of any component.
/// </remarks>
internal static class RenderCounts
{
    /// <summary>The bUnit <c>RenderCount</c>s of every <typeparamref name="TComponent"/> under the root, summed (exact for leaves only, see the remarks).</summary>
    public static int Sum<TComponent>(IRenderedComponent<IComponent> root) where TComponent : IComponent
        => root.FindComponents<TComponent>().Sum(c => c.RenderCount);

    /// <summary>The instances of <paramref name="componentType"/> under the root.</summary>
    public static IReadOnlyList<IRenderedComponent<IComponent>> Find(IRenderedComponent<IComponent> root, Type componentType)
        => [.. root.FindComponents<IComponent>().Where(c => Matches(c.Instance.GetType(), componentType))];

    internal static bool Matches(Type type, Type componentType)
    {
        if (componentType.IsGenericTypeDefinition is false) return componentType.IsAssignableFrom(type);

        for (var t = type; t is not null; t = t.BaseType)
        {
            if (t.IsGenericType && t.GetGenericTypeDefinition() == componentType) return true;
        }

        return false;
    }

    /// <summary>
    /// Raises an event the way a browser does: on an element that has no handler bound for it nothing reaches .NET, so
    /// nothing renders. bUnit throws for it instead, which would turn a binding a fix removes into a failing scenario
    /// rather than a lower count. Returns whether a handler took it.
    /// </summary>
    public static bool Raise(IElement element, string eventName, EventArgs args)
    {
        try
        {
            element.TriggerEvent(eventName, args);
            return true;
        }
        catch (MissingEventHandlerException)
        {
            return false;
        }
    }
}

/// <summary>
/// The own renders of every component under a root (and of the root) from the moment it is started: the snapshot-then-
/// delta form of <see cref="RenderCounts"/>. Start it, act, and ask it.
/// </summary>
/// <remarks>
/// bUnit reports a component's own render, and passes it up as a report of its ancestors (see <see cref="RenderCounts"/>),
/// so a report alone does not say whose render it was. The render batch does: it holds one diff per render. So the first
/// report of a batch reads the batch the renderer is handing out - the framework's <c>Renderer._batchBuilder</c>,
/// internal and read by reflection here (the first batch fails loudly if a .NET version renames it) - counts a render for
/// each of its diffs, and works out how many reports bUnit raises for that batch the way
/// <c>BunitRenderer.UpdateDisplayAsync</c> does, which says where the next batch starts. Components that appear after
/// the start are not counted (<see cref="Appeared"/> lists them).
/// </remarks>
internal sealed class RenderLog : IDisposable
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly FieldInfo? _batchBuilder = typeof(Renderer).GetField("_batchBuilder", Members);
    private static readonly MethodInfo? _getComponentState = typeof(Renderer).GetMethod("GetComponentState", Members, [typeof(int)]);

    private readonly object _gate = new();
    private readonly Renderer _renderer;
    private readonly IRenderedComponent<IComponent> _root;
    private readonly List<(IRenderedComponent<IComponent> Component, EventHandler Handler)> _subscriptions = [];
    private readonly Dictionary<int, IComponent> _counted = [];
    private readonly Dictionary<IComponent, int> _own = new(ReferenceEqualityComparer.Instance);
    private int _reportsLeftInBatch;

    private RenderLog(Renderer renderer, IRenderedComponent<IComponent> root)
    {
        _renderer = renderer;
        _root = root;

        foreach (var component in root.FindComponents<IComponent>().Prepend(root))
        {
            var instance = component.Instance;
            if (_own.ContainsKey(instance)) continue;

            _own[instance] = 0;
            _counted[((ComponentState)component).ComponentId] = instance;

            EventHandler handler = (_, _) => Record();
            component.OnAfterRender += handler;
            _subscriptions.Add((component, handler));
        }
    }

    /// <summary>Starts counting the own renders of the root and of every component under it.</summary>
    public static RenderLog Start(Renderer renderer, IRenderedComponent<IComponent> root) => new(renderer, root);

    /// <summary>The own renders of the root since the start.</summary>
    public int Root => OwnRenders(_root.Instance);

    /// <summary>The own renders of <typeparamref name="TComponent"/>'s instances since the start, summed.</summary>
    public int Of<TComponent>() where TComponent : IComponent => Of(typeof(TComponent));

    /// <summary>The own renders of <paramref name="componentType"/>'s instances since the start, summed.</summary>
    public int Of(Type componentType) => PerInstance(componentType).Sum(i => i.Renders);

    /// <summary>How many instances of <paramref name="componentType"/> it counts.</summary>
    public int Instances(Type componentType) => PerInstance(componentType).Count;

    /// <summary>The own renders since the start of one instance.</summary>
    public int OwnRenders(IComponent instance)
    {
        lock (_gate) return _own[instance];
    }

    /// <summary>The own renders of <paramref name="componentType"/>'s instances since the start, per instance, in render tree order.</summary>
    public IReadOnlyList<(IComponent Instance, int Renders)> PerInstance(Type componentType)
    {
        lock (_gate)
        {
            return [.. _own.Where(p => RenderCounts.Matches(p.Key.GetType(), componentType)).Select(p => (p.Key, p.Value))];
        }
    }

    /// <summary>The instances of <paramref name="componentType"/> under the root that it does not count, having appeared since the start.</summary>
    public IReadOnlyList<IRenderedComponent<IComponent>> Appeared(Type componentType)
    {
        lock (_gate)
        {
            return [.. RenderCounts.Find(_root, componentType).Where(c => _own.ContainsKey(c.Instance) is false)];
        }
    }

    // Called for every report bUnit raises on a counted component, from inside BunitRenderer.UpdateDisplayAsync.
    private void Record()
    {
        lock (_gate)
        {
            if (_reportsLeftInBatch == 0) ReadBatch();

            _reportsLeftInBatch--;
        }
    }

    private void ReadBatch()
    {
        var builder = Require(_batchBuilder, "Renderer._batchBuilder").GetValue(_renderer)!;
        var diffs = ReadArrayBuilder<RenderTreeDiff>(builder, "UpdatedComponentDiffs");
        var disposed = ReadArrayBuilder<int>(builder, "DisposedComponentIds").ToHashSet();
        var firstEdits = new Dictionary<int, int>();
        foreach (var diff in diffs)
        {
            firstEdits.TryAdd(diff.ComponentId, diff.Edits.Count);
        }

        // bUnit's loop: a report for every diff's component, then one for each ancestor, up to the first that has edits in
        // the first diff the batch holds of it.
        var reports = 0;
        foreach (var diff in diffs)
        {
            if (disposed.Contains(diff.ComponentId)) continue;

            if (_counted.TryGetValue(diff.ComponentId, out var instance))
            {
                _own[instance]++;
                reports++;
            }

            for (var parent = State(diff.ComponentId).ParentComponentState; parent is not null; parent = parent.ParentComponentState)
            {
                if (firstEdits.TryGetValue(parent.ComponentId, out var edits) && edits > 0) break;

                if (_counted.ContainsKey(parent.ComponentId)) reports++;
            }
        }

        _reportsLeftInBatch = reports;
    }

    private ComponentState State(int componentId)
        => (ComponentState)Require(_getComponentState, "Renderer.GetComponentState(int)").Invoke(_renderer, [componentId])!;

    private static List<T> ReadArrayBuilder<T>(object builder, string property)
    {
        var arrayBuilder = Require(builder.GetType().GetProperty(property, Members), $"RenderBatchBuilder.{property}").GetValue(builder)!;
        var type = arrayBuilder.GetType();
        var count = (int)Require(type.GetProperty("Count", Members), "ArrayBuilder.Count").GetValue(arrayBuilder)!;
        var buffer = (T[])Require(type.GetProperty("Buffer", Members), "ArrayBuilder.Buffer").GetValue(arrayBuilder)!;
        return [.. buffer.Take(count)];
    }

    private static TMember Require<TMember>(TMember? member, string name) where TMember : MemberInfo
        => member ?? throw new InvalidOperationException($"{name} is gone: RenderLog cannot read the render batches any more.");

    public void Dispose()
    {
        foreach (var (component, handler) in _subscriptions)
        {
            component.OnAfterRender -= handler;
        }
    }
}
