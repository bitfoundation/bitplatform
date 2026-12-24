using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.Chart;

/// <summary>
/// Covers a BitChart removed while it registers with its script (a chart swapped for another state right after it was
/// drawn): the script reports the size of the plot as it registers, so the chart's reference has to outlive the
/// registration, and the listeners it brings back have to be detached although the disposal had no handle for them yet.
/// The gestures registered for options that changed while that registration (or its detaching) was out are covered too.
/// </summary>
[TestClass]
public class BitChartDisposalTests : BunitTestContext
{
    private const string Observe = "BitBlazorUI.BitChart.observe";
    private const string Register = "BitBlazorUI.BitChart.register";

    private ChartJSRuntime _js = default!;

    private IRenderedComponent<BitChart> RenderChart()
    {
        _js = new ChartJSRuntime();
        Services.AddSingleton<IJSRuntime>(_js);

        return RenderComponent<BitChart>(p =>
        {
            p.Add(c => c.Type, BitChartType.Bar);
            p.Add(c => c.Data, new BitChartData { Labels = { "Jan", "Feb" }, Datasets = { new BitChartDataset { Label = "Alpha", Data = { 1, 2 } } } });
            p.Add(c => c.Options, ZoomOptions());
        });
    }

    [TestMethod]
    public async Task AChartRemovedWhileItRegistersShouldKeepItsReferenceUntilTheScriptAnswers()
    {
        var component = RenderChart();
        var chart = component.Instance;
        var observe = _js.Calls(Observe).Single();

        await component.InvokeAsync(() => chart.DisposeAsync().AsTask());

        // The size the script reports as it registers finds the chart gone, rather than a reference .NET does not track.
        Assert.AreSame(chart, observe.Reference.Value);
        await component.InvokeAsync(() => observe.Reference.Value.OnResize(500, 250));

        var handle = new RecordingReference();
        observe.Answer.SetResult(handle);

        await WaitUntilAsync(() => IsReleased(observe.Reference));
        Assert.AreSequenceEqual(["dispose", "DisposeAsync"], handle.Calls.ToList());
        Assert.IsEmpty(_js.Calls(Register), "The gestures are not attached to a plot that is gone.");
    }

    [TestMethod]
    public async Task AChartRemovedWhileItsGesturesRegisterShouldDetachThem()
    {
        var component = RenderChart();
        var size = new RecordingReference();
        _js.Calls(Observe).Single().Answer.SetResult(size);
        await WaitUntilAsync(() => _js.Calls(Register).Count == 1);
        var register = _js.Calls(Register).Single();

        await component.InvokeAsync(() => component.Instance.DisposeAsync().AsTask());

        Assert.AreSequenceEqual(["dispose", "DisposeAsync"], size.Calls.ToList());
        Assert.IsFalse(IsReleased(register.Reference));

        var zoom = new RecordingReference();
        register.Answer.SetResult(zoom);

        await WaitUntilAsync(() => IsReleased(register.Reference));
        Assert.AreSequenceEqual(["dispose", "DisposeAsync"], zoom.Calls.ToList());
    }

    [TestMethod]
    public async Task AChartRemovedWhileItRegistersShouldReleaseItsReferenceWhenTheRegistrationFails()
    {
        var component = RenderChart();
        var observe = _js.Calls(Observe).Single();

        await component.InvokeAsync(() => component.Instance.DisposeAsync().AsTask());
        Assert.IsFalse(IsReleased(observe.Reference));

        observe.Answer.SetException(new JSDisconnectedException("gone"));

        await WaitUntilAsync(() => IsReleased(observe.Reference));
        Assert.IsEmpty(_js.Calls(Register));
    }

    [TestMethod]
    public async Task ARegisteredChartShouldDetachItsListenersBeforeItReleasesItsReference()
    {
        var component = RenderChart();
        var observe = _js.Calls(Observe).Single();
        var releasedAtDetach = new List<bool>();
        var size = new RecordingReference(() => releasedAtDetach.Add(IsReleased(observe.Reference)));
        var zoom = new RecordingReference(() => releasedAtDetach.Add(IsReleased(observe.Reference)));

        observe.Answer.SetResult(size);
        await WaitUntilAsync(() => _js.Calls(Register).Count == 1);
        await AnswerAsync(component, _js.Calls(Register).Single(), zoom);

        await component.InvokeAsync(() => component.Instance.DisposeAsync().AsTask());

        Assert.AreSequenceEqual(["dispose", "DisposeAsync"], size.Calls.ToList());
        Assert.AreSequenceEqual(["dispose", "DisposeAsync"], zoom.Calls.ToList());
        Assert.IsTrue(releasedAtDetach.All(released => released is false));
        Assert.IsTrue(IsReleased(observe.Reference));
    }

    [TestMethod]
    public async Task GesturesChangedWhileTheyRegisterShouldReplaceTheOnesThatComeBack()
    {
        var component = RenderChart();
        await AnswerAsync(component, _js.Calls(Observe).Single(), new RecordingReference());
        var pan = new RecordingReference();
        var drag = new RecordingReference();

        component.Render(p => p.Add(c => c.Options, ZoomOptions(dragZoom: true)));
        Assert.HasCount(1, _js.Calls(Register), "One registration of the gestures is out at a time.");

        await AnswerAsync(component, _js.Calls(Register)[0], pan);
        Assert.AreSequenceEqual(["dispose", "DisposeAsync"], pan.Calls.ToList());
        Assert.HasCount(2, _js.Calls(Register));

        await AnswerAsync(component, _js.Calls(Register)[1], drag);
        Assert.IsEmpty(drag.Calls);

        await component.InvokeAsync(() => component.Instance.DisposeAsync().AsTask());
        Assert.AreSequenceEqual(["dispose", "DisposeAsync"], drag.Calls.ToList());
    }

    [TestMethod]
    public async Task GesturesTurnedOffWhileTheyRegisterShouldBeDetached()
    {
        var component = RenderChart();
        await AnswerAsync(component, _js.Calls(Observe).Single(), new RecordingReference());
        var zoom = new RecordingReference();

        component.Render(p => p.Add(c => c.Options, new BitChartOptions()));
        await AnswerAsync(component, _js.Calls(Register).Single(), zoom);

        Assert.AreSequenceEqual(["dispose", "DisposeAsync"], zoom.Calls.ToList());
        Assert.HasCount(1, _js.Calls(Register));
    }

    [TestMethod]
    public async Task GesturesWantedAgainWhileTheyDetachShouldBeRegisteredAgain()
    {
        var component = RenderChart();
        await AnswerAsync(component, _js.Calls(Observe).Single(), new RecordingReference());
        var detached = new TaskCompletionSource();
        await AnswerAsync(component, _js.Calls(Register).Single(), new RecordingReference(answer: detached.Task));

        component.Render(p => p.Add(c => c.Loading, true));
        component.Render(p => p.Add(c => c.Loading, false));
        await component.InvokeAsync(() => detached.SetResult());

        Assert.HasCount(2, _js.Calls(Register));
    }

    [TestMethod]
    public async Task AChartRemovedWhileItsGesturesDetachShouldNotRegisterThemAgain()
    {
        var component = RenderChart();
        await AnswerAsync(component, _js.Calls(Observe).Single(), new RecordingReference());
        var detached = new TaskCompletionSource();
        var register = _js.Calls(Register).Single();
        await AnswerAsync(component, register, new RecordingReference(answer: detached.Task));

        component.Render(p => p.Add(c => c.Options, ZoomOptions(dragZoom: true)));
        var disposal = component.InvokeAsync(() => component.Instance.DisposeAsync().AsTask());
        await component.InvokeAsync(() => detached.SetResult());
        await disposal;

        Assert.HasCount(1, _js.Calls(Register));
        Assert.IsTrue(IsReleased(register.Reference));
    }

    private static BitChartOptions ZoomOptions(bool dragZoom = false)
    {
        var options = new BitChartOptions();
        options.Zoom.Enabled = true;
        options.Zoom.DragZoom = dragZoom;
        return options;
    }

    // Answers on the dispatcher, where the chart takes the answer in before the call returns.
    private static Task AnswerAsync(IRenderedComponent<BitChart> component, Registration registration, IJSObjectReference handle)
        => component.InvokeAsync(() => registration.Answer.SetResult(handle));

    private static bool IsReleased(DotNetObjectReference<BitChart> reference)
    {
        try
        {
            _ = reference.Value;
            return false;
        }
        catch (ObjectDisposedException)
        {
            return true;
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && condition() is false; i++)
        {
            await Task.Delay(10);
        }

        Assert.IsTrue(condition());
    }

    private sealed record Registration(string Identifier, DotNetObjectReference<BitChart> Reference, TaskCompletionSource<IJSObjectReference> Answer);

    /// <summary>
    /// A JS runtime whose registrations of the chart (<c>observe</c>, <c>register</c>) answer only when the test says so;
    /// every other call answers with a default value.
    /// </summary>
    private sealed class ChartJSRuntime : IJSRuntime
    {
        private readonly List<Registration> _registrations = [];

        public IReadOnlyList<Registration> Calls(string identifier)
        {
            lock (_registrations) return [.. _registrations.Where(r => r.Identifier == identifier)];
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            if (identifier is not (Observe or Register)) return ValueTask.FromResult(default(TValue)!);

            var registration = new Registration(identifier, (DotNetObjectReference<BitChart>)args![1]!, new());
            lock (_registrations) _registrations.Add(registration);
            return Answer<TValue>(registration.Answer.Task);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);

        private static async ValueTask<TValue> Answer<TValue>(Task<IJSObjectReference> answer) => (TValue)(object)await answer;
    }

    /// <summary>A browser-side object that records what .NET asks of it, and answers each call with a default value (once <paramref name="answer"/> is done).</summary>
    private sealed class RecordingReference(Action? onCall = null, Task? answer = null) : IJSObjectReference
    {
        private readonly List<string> _calls = [];

        public IReadOnlyList<string> Calls
        {
            get
            {
                lock (_calls) return [.. _calls];
            }
        }

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Record(identifier);
            if (answer is not null) await answer;
            return default!;
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);

        public ValueTask DisposeAsync()
        {
            Record("DisposeAsync");
            return ValueTask.CompletedTask;
        }

        private void Record(string call)
        {
            onCall?.Invoke();
            lock (_calls) _calls.Add(call);
        }
    }
}
