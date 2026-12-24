using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components;

/// <summary>
/// BitComponentBase handles the events of its handlers itself (IHandleEvent) rather than through
/// ComponentBase.HandleEventAsync, so a handler can skip the render that follows it (SkipEventRender) and a component can
/// turn those renders off (RendersAfterEvents). These hold it to what a ComponentBase does when neither is used - render
/// for render, whatever the handler returns - and pin what each of the two changes.
/// </summary>
[TestClass]
public class BitComponentBaseEventTests : BunitTestContext
{
    [TestMethod]
    public async Task ASynchronousHandlerRendersOnceAsComponentBaseDoes()
    {
        var log = await AssertSameEvent(_ => Task.CompletedTask, _ => Task.CompletedTask);

        CollectionAssert.AreEqual(new[] { "render 1", "handle", "render 2" }, log);
    }

    [TestMethod]
    public async Task AHandlerThatAwaitsRendersBeforeAndAfterItAsComponentBaseDoes()
    {
        var log = await AssertSameEvent(script => script.Pending(), drive => drive.Complete());

        CollectionAssert.AreEqual(new[] { "render 1", "handle", "render 2", "render 3" }, log);
    }

    [TestMethod]
    public async Task AHandlerCanceledLaterRendersNoMoreAsComponentBaseDoes()
    {
        var log = await AssertSameEvent(script => script.Pending(), drive => drive.Cancel());

        CollectionAssert.AreEqual(new[] { "render 1", "handle", "render 2" }, log);
    }

    [TestMethod]
    public async Task AHandlerCanceledAtOnceRendersOnceAsComponentBaseDoes()
    {
        var log = await AssertSameEvent(_ => Task.FromCanceled(new System.Threading.CancellationToken(true)), _ => Task.CompletedTask);

        CollectionAssert.AreEqual(new[] { "render 1", "handle", "render 2" }, log);
    }

    [TestMethod]
    public async Task AHandlerThatFailsAtOnceRendersAsComponentBaseDoes()
    {
        var log = await AssertSameEvent(_ => Task.FromException(new InvalidOperationException()), _ => Task.CompletedTask);

        // Unlike a lifecycle hook that fails at once, a failed handler still renders before the failure surfaces.
        CollectionAssert.AreEqual(new[] { "render 1", "handle", "render 2", "threw" }, log);
    }

    [TestMethod]
    public async Task AHandlerThatFailsLaterRendersAsComponentBaseDoes()
    {
        var log = await AssertSameEvent(script => script.Pending(), drive => drive.Fail());

        CollectionAssert.AreEqual(new[] { "render 1", "handle", "render 2", "threw" }, log);
    }



    [TestMethod]
    public async Task ASynchronousHandlerThatSkipsRendersNothing()
    {
        var log = await RunEvent<BitComponentBaseProbe>(script => { script.Probe!.Skip(); return Task.CompletedTask; }, _ => Task.CompletedTask);

        CollectionAssert.AreEqual(new[] { "render 1", "handle" }, log);
    }

    [TestMethod]
    public async Task ASkipBeforeTheFirstAwaitSkipsOnlyTheRenderAfterTheSynchronousPart()
    {
        var log = await RunEvent<BitComponentBaseProbe>(async script =>
        {
            script.Probe!.Skip();
            await script.Pending();
        }, drive => drive.Complete());

        CollectionAssert.AreEqual(new[] { "render 1", "handle", "render 2" }, log);
    }

    [TestMethod]
    public async Task ASkipAfterTheLastAwaitSkipsOnlyTheRenderAfterTheCompletion()
    {
        var log = await RunEvent<BitComponentBaseProbe>(async script =>
        {
            await script.Pending();
            script.Probe!.Skip();
        }, drive => drive.Complete());

        CollectionAssert.AreEqual(new[] { "render 1", "handle", "render 2" }, log);
    }

    [TestMethod]
    public async Task ASkipOnBothSidesOfTheAwaitSkipsBothRenders()
    {
        var log = await RunEvent<BitComponentBaseProbe>(async script =>
        {
            script.Probe!.Skip();
            await script.Pending();
            script.Probe!.Skip();
        }, drive => drive.Complete());

        CollectionAssert.AreEqual(new[] { "render 1", "handle" }, log);
    }

    [TestMethod]
    public async Task ASkippingHandlerStillRendersWhereItAsksTo()
    {
        var log = await RunEvent<BitComponentBaseProbe>(script =>
        {
            script.Probe!.Render();
            script.Probe!.Skip();
            return Task.CompletedTask;
        }, _ => Task.CompletedTask);

        CollectionAssert.AreEqual(new[] { "render 1", "handle", "render 2" }, log);
    }

    [TestMethod]
    public async Task ASkipAskedForOutsideAHandlerIsNoSkipOfTheNextEvent()
    {
        var script = new EventScript { Handler = _ => Task.CompletedTask };
        await using var context = new BunitContext();
        var rendered = RenderProbe<BitComponentBaseProbe>(context, script);

        await rendered.InvokeAsync(() => script.Probe!.Skip());
        await rendered.Find("button").ClickAsync(new MouseEventArgs());

        CollectionAssert.AreEqual(new[] { "render 1", "handle", "render 2" }, script.Log);
    }

    [TestMethod]
    public async Task OneEventsSkipIsNoSkipOfTheNext()
    {
        var clicks = 0;
        var script = new EventScript
        {
            Handler = s =>
            {
                if (++clicks == 1) s.Probe!.Skip();
                return Task.CompletedTask;
            }
        };
        await using var context = new BunitContext();
        var rendered = RenderProbe<BitComponentBaseProbe>(context, script);

        await rendered.Find("button").ClickAsync(new MouseEventArgs());
        await rendered.Find("button").ClickAsync(new MouseEventArgs());

        CollectionAssert.AreEqual(new[] { "render 1", "handle", "handle", "render 2" }, script.Log);
    }



    // ComponentBase's event handling, as the IL of its two methods: when the framework changes it, this fails with the new
    // listing - compare it with BitComponentBase's IHandleEvent.HandleEventAsync and the methods after it, follow what
    // changed, add a case above for it, and pin the new fingerprint. (CallStateHasChangedOnAsyncCompletion is the
    // lifecycle's too, so BitComponentBaseLifecycleTests pins it as well.)
    [TestMethod]
    public void ComponentBaseHandlesEventsTheWayBitComponentBaseCopies()
    {
        var expected = new Dictionary<int, string>
        {
            [10] = "60555D4F460773FF",
            [11] = "60555D4F460773FF",
        };

        var listing = ComponentBaseEventListing();
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(listing)))[..16];
        var major = Environment.Version.Major;

        Assert.IsTrue(expected.TryGetValue(major, out var pinned), $"No fingerprint pinned for .NET {major}: {fingerprint}{Environment.NewLine}{listing}");
        Assert.AreEqual(pinned, fingerprint, $"ComponentBase's event handling changed in .NET {major}:{Environment.NewLine}{listing}");
    }



    private static string ComponentBaseEventListing()
    {
        var type = typeof(ComponentBase);
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        var listing = new StringBuilder();

        foreach (var name in new[] { "Microsoft.AspNetCore.Components.IHandleEvent.HandleEventAsync", "CallStateHasChangedOnAsyncCompletion" })
        {
            var method = type.GetMethod(name, all);
            Assert.IsNotNull(method, $"ComponentBase has no {name} any more: {string.Join(", ", type.GetMethods(all).Select(m => m.Name))}");

            // An async method's body is in the MoveNext of its state machine.
            var body = method.GetCustomAttribute<System.Runtime.CompilerServices.AsyncStateMachineAttribute>() is { } async
                ? async.StateMachineType.GetMethod("MoveNext", all)!
                : method;

            // '\n' rather than AppendLine, whose Environment.NewLine would hash the same IL apart on Windows and Linux.
            listing.Append(name).Append(":\n");
            AppendInstructions(listing, body);
        }

        return listing.ToString();
    }

    private static readonly Dictionary<short, OpCode> _opCodes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
                                                                                 .Select(field => (OpCode)field.GetValue(null)!)
                                                                                 .ToDictionary(op => op.Value);

    // The opcodes of a body, each with the member or the constant it takes; never a branch offset or a metadata token,
    // which a rebuild of unchanged code may move. (The same reading as BitComponentBaseLifecycleTests'.)
    private static void AppendInstructions(StringBuilder listing, MethodInfo method)
    {
        var il = method.GetMethodBody()!.GetILAsByteArray()!;
        var module = method.Module;
        var position = 0;

        while (position < il.Length)
        {
            short value = il[position++];
            if (value == 0xFE) value = (short)(0xFE00 | il[position++]);

            var op = _opCodes[value];
            listing.Append("  ").Append(op.Name);

            switch (op.OperandType)
            {
                case OperandType.InlineMethod:
                case OperandType.InlineField:
                case OperandType.InlineType:
                case OperandType.InlineTok:
                    var member = module.ResolveMember(BitConverter.ToInt32(il, position),
                                                      method.DeclaringType!.GetGenericArguments(), null);
                    // A state machine's name counts the methods before it, which an unrelated method added would move.
                    var owner = Regex.Replace(member?.DeclaringType?.Name ?? "", @"d__\d+$", "d__N");
                    listing.Append(' ').Append(owner).Append('.').Append(member?.Name);
                    position += 4;
                    break;
                case OperandType.InlineString:
                    listing.Append(" \"").Append(module.ResolveString(BitConverter.ToInt32(il, position))).Append('"');
                    position += 4;
                    break;
                case OperandType.InlineI:
                    listing.Append(' ').Append(BitConverter.ToInt32(il, position));
                    position += 4;
                    break;
                case OperandType.ShortInlineI:
                    listing.Append(' ').Append((sbyte)il[position]);
                    position += 1;
                    break;
                case OperandType.ShortInlineVar:
                    listing.Append(' ').Append(il[position]);
                    position += 1;
                    break;
                case OperandType.InlineVar:
                    listing.Append(' ').Append(BitConverter.ToInt16(il, position));
                    position += 2;
                    break;
                case OperandType.InlineSwitch:
                    position += 4 + 4 * BitConverter.ToInt32(il, position);
                    break;
                case OperandType.InlineBrTarget:
                case OperandType.InlineSig:
                case OperandType.ShortInlineR:
                    position += 4;
                    break;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    position += 8;
                    break;
                case OperandType.ShortInlineBrTarget:
                    position += 1;
                    break;
            }

            listing.Append('\n');
        }
    }

    private static async Task<List<string>> AssertSameEvent(Func<EventScript, Task> handler, Func<EventDriver, Task> drive)
    {
        var expected = await RunEvent<ComponentBaseProbe>(handler, drive);
        var actual = await RunEvent<BitComponentBaseProbe>(handler, drive);

        CollectionAssert.AreEqual(expected, actual, $"ComponentBase: {string.Join(", ", expected)}{Environment.NewLine}BitComponentBase: {string.Join(", ", actual)}");

        return actual;
    }

    private static IRenderedComponent<IComponent> RenderProbe<TProbe>(BunitContext context, EventScript script) where TProbe : IComponent
        => context.Render(builder =>
        {
            builder.OpenComponent<TProbe>(0);
            builder.AddAttribute(1, nameof(ComponentBaseProbe.Script), script);
            builder.CloseComponent();
        });

    // Renders the probe, clicks its button - whose handler is the script's - and drives what the handler awaits.
    private static async Task<List<string>> RunEvent<TProbe>(Func<EventScript, Task> handler, Func<EventDriver, Task> drive)
        where TProbe : IComponent
    {
        var script = new EventScript { Handler = handler };

        // A context of its own, so that a failure one probe hands its renderer is not read as the other one's.
        await using var context = new BunitContext();
        var rendered = RenderProbe<TProbe>(context, script);

        // A handler that fails at once fails the click as it is dispatched; one that fails later, the task it returned.
        try
        {
            var click = rendered.Find("button").ClickAsync(new MouseEventArgs());
            await drive(new EventDriver(script, context.Renderer.Dispatcher));
            await click;
        }
        catch (InvalidOperationException)
        {
            script.Log.Add("threw");
        }

        // A failure the renderer meets after the click returned reaches it as an unhandled exception of its own.
        if (script.Log[^1] is not "threw" && context.Renderer.UnhandledException.IsCompleted)
        {
            script.Log.Add("threw");
        }

        return script.Log;
    }



    internal sealed class EventScript
    {
        private TaskCompletionSource? _pending;

        public List<string> Log { get; } = [];

        public Func<EventScript, Task> Handler { get; set; } = _ => Task.CompletedTask;

        public IEventProbe? Probe { get; set; }

        public Task Pending() => (_pending = new()).Task;

        public TaskCompletionSource PendingSource => _pending ?? throw new InvalidOperationException("Nothing is pending.");
    }

    internal sealed class EventDriver(EventScript script, Dispatcher dispatcher)
    {
        public Task Complete() => Settle(source => source.SetResult());

        public Task Cancel() => Settle(source => source.SetCanceled());

        public Task Fail() => Settle(source => source.SetException(new InvalidOperationException()));

        private async Task Settle(Action<TaskCompletionSource> settle)
        {
            await dispatcher.InvokeAsync(() => settle(script.PendingSource));

            // Each continuation the settled task sets off - the rest of the handler, the render after it, the renderer
            // taking its failure - is queued on the dispatcher, so it has run once a work item queued after it has.
            for (var i = 0; i < 5; i++) await dispatcher.InvokeAsync(() => { });
        }
    }

    internal interface IEventProbe
    {
        void Skip();

        void Render();
    }

    internal sealed class ComponentBaseProbe : ComponentBase, IEventProbe
    {
        private int _renders;

        [Parameter] public EventScript Script { get; set; } = default!;

        protected override void OnInitialized() => Script.Probe = this;

        public void Skip() => throw new NotSupportedException("A ComponentBase has no way to skip the render after an event.");

        public void Render() => StateHasChanged();

        private Task Handle()
        {
            Script.Log.Add("handle");
            return Script.Handler(Script);
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Script.Log.Add($"render {++_renders}");
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, Handle));
            builder.CloseElement();
        }
    }

    internal sealed class BitComponentBaseProbe : BitComponentBase, IEventProbe
    {
        // SkipEventRender is private protected, which a component of this assembly cannot call: it is called the way a
        // component of the packages would, through its MethodInfo.
        private static readonly MethodInfo _skipEventRender = typeof(BitComponentBase).GetMethod("SkipEventRender", BindingFlags.Instance | BindingFlags.NonPublic)!;

        private int _renders;

        public EventScript Script { get; set; } = default!;

        protected override string RootElementClass => "bit-event-probe";

        // The class has no generated SetParametersAsync, so it takes its value itself and hands the base nothing.
        public override Task SetParametersAsync(ParameterView parameters)
        {
            Script = parameters.GetValueOrDefault<EventScript>(nameof(Script))!;

            return base.SetParametersAsync(ParameterView.Empty);
        }

        protected override void OnInitialized()
        {
            base.OnInitialized();
            Script.Probe = this;
        }

        public void Skip() => _skipEventRender.Invoke(this, null);

        public void Render() => StateHasChanged();

        private Task Handle()
        {
            Script.Log.Add("handle");
            return Script.Handler(Script);
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Script.Log.Add($"render {++_renders}");
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, Handle));
            builder.CloseElement();
        }
    }
}
