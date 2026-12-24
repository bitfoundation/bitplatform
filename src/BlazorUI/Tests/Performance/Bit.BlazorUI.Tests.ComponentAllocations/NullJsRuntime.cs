using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>
/// Answers every interop call at once with the default value, so no component waits on a browser. A call for a JavaScript
/// object gets one that answers the same way, as the components that ask for one go on to call it.
/// </summary>
internal sealed class NullJsRuntime : IJSRuntime
{
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => Answer<TValue>();

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        => Answer<TValue>();

    private static ValueTask<TValue> Answer<TValue>()
        => ValueTask.FromResult(typeof(TValue) == typeof(IJSObjectReference) ? (TValue)(object)NullJsObject.Instance : default!);

    private sealed class NullJsObject : IJSObjectReference
    {
        public static readonly NullJsObject Instance = new();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => Answer<TValue>();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => Answer<TValue>();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>What an error boundary needs to be created. A scenario that throws still ends the run.</summary>
internal sealed class BenchErrorBoundaryLogger : IErrorBoundaryLogger
{
    public ValueTask LogErrorAsync(Exception exception)
        => throw new InvalidOperationException("A component threw inside an error boundary.", exception);
}

internal sealed class BenchNavigationManager : NavigationManager
{
    public BenchNavigationManager() => Initialize("http://localhost/", "http://localhost/");

    protected override void NavigateToCore(string uri, bool forceLoad) => Uri = ToAbsoluteUri(uri).ToString();
}
