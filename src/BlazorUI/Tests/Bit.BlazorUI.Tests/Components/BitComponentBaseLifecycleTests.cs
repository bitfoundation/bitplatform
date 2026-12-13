using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components;

/// <summary>
/// BitComponentBase runs the lifecycle ComponentBase.SetParametersAsync runs - OnInitialized, OnInitializedAsync,
/// OnParametersSet, OnParametersSetAsync and the renders between them - itself rather than through that method, which
/// would build a setter of every parameter of the type through reflection for nothing. These hold it to what a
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



    private async Task<List<string>> AssertSameLifecycle(Action<LifecycleScript> setup, Func<LifecycleDriver, Task> drive)
    {
        var expected = await RunLifecycle<ComponentBaseProbe>(setup, drive);
        var actual = await RunLifecycle<BitComponentBaseProbe>(setup, drive);

        CollectionAssert.AreEqual(expected, actual, $"ComponentBase: {string.Join(", ", expected)}{Environment.NewLine}BitComponentBase: {string.Join(", ", actual)}");

        return actual;
    }

    private static async Task<List<string>> RunLifecycle<TProbe>(Action<LifecycleScript> setup, Func<LifecycleDriver, Task> drive)
        where TProbe : IComponent
    {
        var script = new LifecycleScript();
        setup(script);

        // A context of its own, so that a failure one probe hands its renderer is not read as the other one's.
        await using var context = new Bunit.BunitContext();

        try
        {
            var rendered = context.Render(builder =>
            {
                builder.OpenComponent<TProbe>(0);
                builder.AddAttribute(1, nameof(ComponentBaseProbe.Script), script);
                builder.AddAttribute(2, nameof(ComponentBaseProbe.Value), 1);
                builder.CloseComponent();
            });

            var instance = Bunit.RenderedComponentExtensions.FindComponent<TProbe>(rendered).Instance;

            await drive(new LifecycleDriver(script, context.Renderer.Dispatcher, value => context.Renderer.Dispatcher.InvokeAsync(() => instance.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                { nameof(ComponentBaseProbe.Script), script },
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
