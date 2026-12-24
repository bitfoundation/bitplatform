using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bit.BlazorUI.Tests.Utils;

namespace Bit.BlazorUI.Tests.Components;

/// <summary>
/// BitComponentBase runs the lifecycle ComponentBase.SetParametersAsync runs - OnInitialized, OnInitializedAsync,
/// OnParametersSet, OnParametersSetAsync and the renders between them - itself rather than through that method, which
/// would build a setter of every parameter of the type through reflection for nothing, and so do the classes right on
/// ComponentBase the component generator writes a parameter pass into (the items and options). These hold both to what a
/// ComponentBase does, call for call and render for render, whatever the hooks return.
/// </summary>
[TestClass]
public class BitComponentBaseLifecycleTests : BunitTestContext
{
    [TestMethod]
    public async Task SynchronousHooksRunAndRenderAsComponentBaseDoes()
    {
        var log = await AssertSameLifecycle(_ => { }, async drive => await drive.SetValue(2));

        CollectionAssert.AreEqual(new[]
        {
            "init", "init-async", "params 1", "params-async", "render 1",
            "params 2", "params-async", "render 2",
        }, log);
    }

    [TestMethod]
    public async Task AnInitializationThatAwaitsRendersBeforeAndAfterItAsComponentBaseDoes()
    {
        var log = await AssertSameLifecycle(script => script.InitializedAsync = script.Pending, drive => drive.Complete());

        CollectionAssert.AreEqual(new[]
        {
            "init", "init-async", "render 1",
            "params 1", "params-async", "render 1",
        }, log);
    }

    [TestMethod]
    public async Task ACanceledInitializationGoesOnToTheParametersAsComponentBaseDoes()
    {
        var log = await AssertSameLifecycle(script => script.InitializedAsync = script.Pending, drive => drive.Cancel());

        CollectionAssert.AreEqual(new[]
        {
            "init", "init-async", "render 1",
            "params 1", "params-async", "render 1",
        }, log);
    }

    [TestMethod]
    public async Task AnInitializationThatFailsAtOnceNeitherRendersNorSetsTheParametersAsComponentBaseDoes()
    {
        var log = await AssertSameLifecycle(script => script.InitializedAsync = () => Task.FromException(new InvalidOperationException()),
                                            _ => Task.CompletedTask);

        CollectionAssert.AreEqual(new[] { "init", "init-async", "threw" }, log);
    }

    [TestMethod]
    public async Task AnInitializationThatFailsLaterStopsAsComponentBaseDoes()
    {
        var log = await AssertSameLifecycle(script => script.InitializedAsync = script.Pending, drive => drive.Fail());

        CollectionAssert.AreEqual(new[] { "init", "init-async", "render 1", "threw" }, log);
    }

    [TestMethod]
    public async Task ParametersSetThatAwaitRenderBeforeAndAfterItAsComponentBaseDoes()
    {
        var log = await AssertSameLifecycle(script => script.ParametersSetAsync = script.Pending, drive => drive.Complete());

        CollectionAssert.AreEqual(new[]
        {
            "init", "init-async", "params 1", "params-async", "render 1",
            "render 1",
        }, log);
    }

    [TestMethod]
    public async Task CanceledParametersSetRenderNoMoreAsComponentBaseDoes()
    {
        var log = await AssertSameLifecycle(script => script.ParametersSetAsync = script.Pending, drive => drive.Cancel());

        CollectionAssert.AreEqual(new[] { "init", "init-async", "params 1", "params-async", "render 1" }, log);
    }

    [TestMethod]
    public async Task ParametersSetThatFailAtOnceDoNotRenderAsComponentBaseDoes()
    {
        var log = await AssertSameLifecycle(script => script.ParametersSetAsync = () => Task.FromException(new InvalidOperationException()),
                                            _ => Task.CompletedTask);

        CollectionAssert.AreEqual(new[] { "init", "init-async", "params 1", "params-async", "threw" }, log);
    }

    // A later pass runs outside a render batch, so a render the pass asks for is drawn at once rather than queued for a
    // batch its failure would drop - the passes below are where a render before the failure shows.
    [TestMethod]
    public async Task ALaterPassWhoseParametersSetFailAtOnceRendersAsComponentBaseDoes()
    {
        var log = await AssertSameLifecycle(script => script.ParametersSetAsync = FirstPassCompletes(() => Task.FromException(new InvalidOperationException())),
                                            async drive => await drive.SetValue(2));

        Assert.AreEqual("threw", log[^1]);
    }

    [TestMethod]
    public async Task ALaterPassWhoseParametersSetFailLaterRendersAsComponentBaseDoes()
    {
        var log = await AssertSameLifecycle(script => script.ParametersSetAsync = FirstPassCompletes(script.Pending), async drive =>
        {
            var pass = drive.SetValue(2);
            await drive.Fail();
            await pass;
        });

        Assert.AreEqual("threw", log[^1]);
    }

    [TestMethod]
    public async Task ALaterPassWhoseParametersSetAwaitRendersBeforeAndAfterItAsComponentBaseDoes()
    {
        var log = await AssertSameLifecycle(script => script.ParametersSetAsync = FirstPassCompletes(script.Pending), async drive =>
        {
            var pass = drive.SetValue(2);
            await drive.Complete();
            await pass;
        });

        CollectionAssert.AreEqual(new[]
        {
            "init", "init-async", "params 1", "params-async", "render 1",
            "params 2", "params-async", "render 2", "render 2",
        }, log);
    }

    [TestMethod]
    public async Task ALaterPassOnlySetsTheParametersAsComponentBaseDoes()
    {
        var log = await AssertSameLifecycle(_ => { }, async drive =>
        {
            await drive.SetValue(2);
            await drive.SetValue(3);
        });

        Assert.AreEqual(1, log.Count(entry => entry == "init"));
        Assert.AreEqual(1, log.Count(entry => entry == "init-async"));
        Assert.AreEqual("render 3", log[^1]);
    }

    // BitComponentBase never calls ComponentBase.SetParametersAsync, so whatever a framework release adds to it reaches
    // a ComponentBase and not a Bit component. The probes above only see what their cases drive, so this pins the code
    // itself: the opcodes and callees of the lifecycle methods of the framework the tests run on. A change fails here
    // with the new listing - compare it with BitComponentBase.RunLifecycleAsync and the methods after it, follow what
    // changed, add a case above for it, and pin the new fingerprint.
    [TestMethod]
    public void ComponentBaseRunsTheLifecycleBitComponentBaseCopies()
    {
        var expected = new Dictionary<int, string>
        {
            [10] = "2CD9C72623C5A751",
            [11] = "2CD9C72623C5A751",
        };

        var listing = ComponentBaseLifecycleListing();
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(listing)))[..16];
        var major = Environment.Version.Major;

        Assert.IsTrue(expected.TryGetValue(major, out var pinned), $"No fingerprint pinned for .NET {major}: {fingerprint}{Environment.NewLine}{listing}");
        Assert.AreEqual(pinned, fingerprint, $"ComponentBase's lifecycle changed in .NET {major}:{Environment.NewLine}{listing}");
    }



    private static string ComponentBaseLifecycleListing()
    {
        var type = typeof(ComponentBase);
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        var listing = new StringBuilder();

        foreach (var name in new[] { "SetParametersAsync", "RunInitAndSetParametersAsync", "CallOnParametersSetAsync", "CallStateHasChangedOnAsyncCompletion" })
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
    // which a rebuild of unchanged code may move.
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

    private static Func<Task> FirstPassCompletes(Func<Task> later)
    {
        var passes = 0;

        return () => ++passes == 1 ? Task.CompletedTask : later();
    }

    private async Task<List<string>> AssertSameLifecycle(Action<LifecycleScript> setup, Func<LifecycleDriver, Task> drive)
    {
        var expected = await RunLifecycle<ComponentBaseProbe>(setup, drive);
        var actual = await RunLifecycle<BitComponentBaseProbe>(setup, drive);
        var generated = await RunLifecycle(_generatedProbe.Value, script => (Func<string, int, Task>)script.Run, setup, drive);

        CollectionAssert.AreEqual(expected, actual, $"ComponentBase: {string.Join(", ", expected)}{Environment.NewLine}BitComponentBase: {string.Join(", ", actual)}");
        CollectionAssert.AreEqual(expected, generated, $"ComponentBase: {string.Join(", ", expected)}{Environment.NewLine}Generated: {string.Join(", ", generated)}");

        return actual;
    }

    private static Task<List<string>> RunLifecycle<TProbe>(Action<LifecycleScript> setup, Func<LifecycleDriver, Task> drive)
        where TProbe : IComponent
        => RunLifecycle(typeof(TProbe), script => script, setup, drive);

    private static async Task<List<string>> RunLifecycle(Type probe, Func<LifecycleScript, object> scriptParameter, Action<LifecycleScript> setup, Func<LifecycleDriver, Task> drive)
    {
        var script = new LifecycleScript();
        setup(script);

        IComponent instance = null!;

        // A context of its own, so that a failure one probe hands its renderer is not read as the other one's.
        await using var context = new Bunit.BunitContext();

        try
        {
            context.Render(builder =>
            {
                builder.OpenComponent(0, probe);
                builder.AddAttribute(1, nameof(ComponentBaseProbe.Script), scriptParameter(script));
                builder.AddAttribute(2, nameof(ComponentBaseProbe.Value), 1);
                builder.AddComponentReferenceCapture(3, component => instance = (IComponent)component);
                builder.CloseComponent();
            });

            await drive(new LifecycleDriver(script, context.Renderer.Dispatcher, value => context.Renderer.Dispatcher.InvokeAsync(() => instance.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                { nameof(ComponentBaseProbe.Script), scriptParameter(script) },
                { nameof(ComponentBaseProbe.Value), value },
            })))));
        }
        catch (InvalidOperationException)
        {
            script.Log.Add("threw");
        }

        // A failure the renderer meets after the first render reaches it as an unhandled exception of its own.
        if (script.Log[^1] is not "threw" && context.Renderer.UnhandledException.IsCompleted)
        {
            script.Log.Add("threw");
        }

        return script.Log;
    }



    internal sealed class LifecycleScript
    {
        private TaskCompletionSource? _pending;

        public List<string> Log { get; } = [];

        public Func<Task> InitializedAsync { get; set; } = () => Task.CompletedTask;

        public Func<Task> ParametersSetAsync { get; set; } = () => Task.CompletedTask;

        public Task Pending() => (_pending = new()).Task;

        // The script as the generated probe takes it, which is compiled into an assembly that does not see this type.
        public Task Run(string hook, int value)
        {
            Log.Add(hook is "params" or "render" ? $"{hook} {value}" : hook);

            return hook switch
            {
                "init-async" => InitializedAsync(),
                "params-async" => ParametersSetAsync(),
                _ => Task.CompletedTask
            };
        }

        public TaskCompletionSource PendingSource => _pending ?? throw new InvalidOperationException("Nothing is pending.");
    }

    internal sealed class LifecycleDriver(LifecycleScript script, Dispatcher dispatcher, Func<int, Task> setValue)
    {
        public Task SetValue(int value) => setValue(value);

        public Task Complete() => Settle(source => source.SetResult());

        public Task Cancel() => Settle(source => source.SetCanceled());

        public Task Fail() => Settle(source => source.SetException(new InvalidOperationException()));

        private async Task Settle(Action<TaskCompletionSource> settle)
        {
            await dispatcher.InvokeAsync(() => settle(script.PendingSource));

            // Each continuation the settled task sets off - the rest of the hook, the renderer taking the failure of
            // the pass - is queued on the dispatcher, so it has run once a work item queued after it has.
            for (var i = 0; i < 5; i++) await dispatcher.InvokeAsync(() => { });
        }
    }

    // A class right on ComponentBase whose parameter pass, and with it the lifecycle, the component generator writes.
    private static readonly Lazy<Type> _generatedProbe = new(() =>
    {
        var assembly = ComponentGeneratorCompiler.Compile("""
            using System;
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Components;
            using Microsoft.AspNetCore.Components.Rendering;

            namespace Bit.BlazorUI.LifecycleTests;

            public partial class GeneratedProbe : ComponentBase
            {
                [Parameter] public Func<string, int, Task> Script { get; set; } = default!;

                [Parameter] public int Value { get; set; }

                protected override void OnInitialized() => Script("init", Value);

                protected override Task OnInitializedAsync() => Script("init-async", Value);

                protected override void OnParametersSet() => Script("params", Value);

                protected override Task OnParametersSetAsync() => Script("params-async", Value);

                protected override void BuildRenderTree(RenderTreeBuilder builder)
                {
                    Script("render", Value);
                    builder.AddContent(0, Value);
                }
            }
            """, out var source, new("GeneratedLifecycleProbe"));

        StringAssert.Contains(source, "return __RunLifecycleAsync();", "The generator no longer writes the lifecycle into a class right on ComponentBase.");

        return assembly.GetType("Bit.BlazorUI.LifecycleTests.GeneratedProbe", throwOnError: true)!;
    });

    internal interface ILifecycleProbe
    {
        LifecycleScript Script { get; }

        int Value { get; }
    }

    private static void Hook(ILifecycleProbe probe, string entry) => probe.Script.Log.Add(entry);

    internal sealed class ComponentBaseProbe : ComponentBase, ILifecycleProbe
    {
        [Parameter] public LifecycleScript Script { get; set; } = default!;

        [Parameter] public int Value { get; set; }

        protected override void OnInitialized() => Hook(this, "init");

        protected override Task OnInitializedAsync()
        {
            Hook(this, "init-async");
            return Script.InitializedAsync();
        }

        protected override void OnParametersSet() => Hook(this, $"params {Value}");

        protected override Task OnParametersSetAsync()
        {
            Hook(this, "params-async");
            return Script.ParametersSetAsync();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Hook(this, $"render {Value}");
            builder.AddContent(0, Value);
        }
    }

    internal sealed class BitComponentBaseProbe : BitComponentBase, ILifecycleProbe
    {
        public LifecycleScript Script { get; set; } = default!;

        public int Value { get; set; }

        protected override string RootElementClass => "bit-lifecycle-probe";

        // The class has no generated SetParametersAsync, so it takes its two values itself and hands the base nothing.
        public override Task SetParametersAsync(ParameterView parameters)
        {
            Script = parameters.GetValueOrDefault<LifecycleScript>(nameof(Script))!;
            Value = parameters.GetValueOrDefault<int>(nameof(Value));

            return base.SetParametersAsync(ParameterView.Empty);
        }

        protected override void OnInitialized()
        {
            base.OnInitialized();
            Hook(this, "init");
        }

        protected override Task OnInitializedAsync()
        {
            Hook(this, "init-async");
            return Script.InitializedAsync();
        }

        protected override void OnParametersSet() => Hook(this, $"params {Value}");

        protected override Task OnParametersSetAsync()
        {
            Hook(this, "params-async");
            return Script.ParametersSetAsync();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Hook(this, $"render {Value}");
            builder.AddContent(0, Value);
        }
    }
}
