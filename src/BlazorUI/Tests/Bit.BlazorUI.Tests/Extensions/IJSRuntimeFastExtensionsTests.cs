using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Extensions;

/// <summary>
/// The timeout overloads of <see cref="IJSRuntimeFastExtensions"/> over a runtime that calls JavaScript asynchronously (a
/// Server or Hybrid one): a call that never answers is cancelled once the timeout has passed. Returned without being
/// awaited, the call outlived the token source the overload disposed, and the timeout never fired.
/// </summary>
[TestClass]
public class IJSRuntimeFastExtensionsTests
{
    // A call that answers only by being cancelled, as JSRuntime does with the token it is handed.
    private sealed class SilentJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            var answer = new TaskCompletionSource<TValue>(TaskCreationOptions.RunContinuationsAsynchronously);
            cancellationToken.Register(() => answer.TrySetCanceled(cancellationToken));
            return new(answer.Task);
        }
    }

    [TestMethod]
    public async Task FastInvokeVoidShouldBeCancelledOnceItsTimeoutHasPassed()
    {
        var call = new SilentJsRuntime().FastInvokeVoid("app.neverAnswers", TimeSpan.FromMilliseconds(50)).AsTask();

        var finished = await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(10)));

        Assert.AreSame(call, finished, "The call is still waiting after ten seconds.");
        await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => call);
    }

    [TestMethod]
    public async Task FastInvokeShouldBeCancelledOnceItsTimeoutHasPassed()
    {
        var call = new SilentJsRuntime().FastInvoke<string>("app.neverAnswers", TimeSpan.FromMilliseconds(50)).AsTask();

        var finished = await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(10)));

        Assert.AreSame(call, finished, "The call is still waiting after ten seconds.");
        await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => call);
    }

    [TestMethod]
    public async Task AnInfiniteTimeoutShouldLeaveTheCallWaiting()
    {
        var call = new SilentJsRuntime().FastInvokeVoid("app.neverAnswers", Timeout.InfiniteTimeSpan).AsTask();

        var finished = await Task.WhenAny(call, Task.Delay(TimeSpan.FromMilliseconds(200)));

        Assert.AreNotSame(call, finished);
    }
}
