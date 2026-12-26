using System.Text.Json;
using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

public static class IJSRuntimeFastExtensions
{
    public const DynamicallyAccessedMemberTypes JsonSerialized = DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicProperties;



    /// <summary>
    /// Invokes the specified JavaScript function with the fastest speed possible.
    /// </summary>
    /// <param name="identifier">An identifier for the function to invoke. For example, the value <c>"someScope.someFunction"</c> will invoke the function <c>window.someScope.someFunction</c>.</param>
    /// <param name="args">JSON-serializable arguments.</param>
    public static ValueTask FastInvokeVoid(this IJSRuntime jsRuntime, string identifier, params object?[]? args)
    {
        return FastInvokeVoid(jsRuntime, identifier, CancellationToken.None, args);
    }

    /// <summary>
    /// Invokes the specified JavaScript function with the fastest speed possible.
    /// </summary>
    /// <param name="identifier">An identifier for the function to invoke. For example, the value <c>"someScope.someFunction"</c> will invoke the function <c>window.someScope.someFunction</c>.</param>
    /// <param name="timeout">The duration after which to cancel the async operation. Overrides default timeouts (<see cref="JSRuntime.DefaultAsyncTimeout"/>).</param>
    /// <param name="args">JSON-serializable arguments.</param>
    public static async ValueTask FastInvokeVoid(this IJSRuntime jsRuntime, string identifier, TimeSpan timeout, params object?[]? args)
    {
        // Awaited inside the using: returned as it is, the call outlived its source, disposed - and its timer with it -
        // before the call ended, so the timeout never fired, while the token it handed on still turned the runtime's own
        // default timeout off.
        using var cancellationTokenSource = timeout == Timeout.InfiniteTimeSpan ? null : new CancellationTokenSource(timeout);
        var cancellationToken = cancellationTokenSource?.Token ?? CancellationToken.None;

        await FastInvokeVoid(jsRuntime, identifier, cancellationToken, args);
    }

    /// <summary>
    /// Invokes the specified JavaScript function with the fastest speed possible.
    /// </summary>
    /// <param name="identifier">An identifier for the function to invoke. For example, the value <c>"someScope.someFunction"</c> will invoke the function <c>window.someScope.someFunction</c>.</param>
    /// <param name="cancellationToken">
    /// A cancellation token to signal the cancellation of the operation. Specifying this parameter will override any default cancellations such as due to timeouts
    /// (<see cref="JSRuntime.DefaultAsyncTimeout"/>) from being applied.
    /// </param>
    /// <param name="args">JSON-serializable arguments.</param>
    public static ValueTask FastInvokeVoid(this IJSRuntime jsRuntime, string identifier, CancellationToken cancellationToken, params object?[]? args)
    {
        if (jsRuntime is IJSInProcessRuntime jsInProcessRuntime)
        {
            // The call itself is synchronous, so a script the lazy scripts have not imported yet is imported first.
            var loading = BitScriptLoader.EnsureLoaded(jsRuntime, identifier, cancellationToken);
            if (loading.IsCompletedSuccessfully is false) return InvokeVoidAfter(loading, jsInProcessRuntime, identifier, args);
            if (loading.Result) InvokeVoidInProcess(jsInProcessRuntime, identifier, args);
            return ValueTask.CompletedTask;
        }
        else
        {
            return jsRuntime.InvokeVoid(identifier, cancellationToken, args);
        }

        static async ValueTask InvokeVoidAfter(ValueTask<bool> loading, IJSInProcessRuntime jsInProcessRuntime, string identifier, object?[]? args)
        {
            if (await loading is false) return;

            try
            {
                InvokeVoidInProcess(jsInProcessRuntime, identifier, args);
            }
            catch (ObjectDisposedException) { } // disposed while the script was loading (see IJSRuntimeExtensions)
        }
    }

    private static void InvokeVoidInProcess(IJSInProcessRuntime jsInProcessRuntime, string identifier, object?[]? args)
    {
        try
        {
            JSInProcessRuntimeExtensions.InvokeVoid(jsInProcessRuntime, identifier, args);
        }
        catch (JsonException ex)
        {
            System.Console.Error.WriteLine($"Error invoking '{identifier}' using {nameof(IJSInProcessRuntime)}. A JSON-related issue occurred: {ex.Message}.");
        }
    }



    /// <summary>
    /// Invokes the specified JavaScript function with the fastest speed possible.
    /// Note: In Blazor WebAssembly mode, use this method only for synchronous JavaScript functions.
    /// </summary>
    /// <typeparam name="TValue">The JSON-serializable return type.</typeparam>
    /// <param name="identifier">An identifier for the function to invoke. For example, the value <c>"someScope.someFunction"</c> will invoke the function <c>window.someScope.someFunction</c>.</param>
    /// <param name="args">JSON-serializable arguments.</param>
    /// <returns>An instance of <typeparamref name="TValue"/> obtained by JSON-deserializing the return value.</returns>
    public static ValueTask<TValue> FastInvoke<[DynamicallyAccessedMembers(JsonSerialized)] TValue>(this IJSRuntime jsRuntime, string identifier, params object?[]? args)
    {
        return FastInvoke<TValue>(jsRuntime, identifier, CancellationToken.None, args);
    }

    /// <summary>
    /// Invokes the specified JavaScript function with the fastest speed possible.
    /// Note: In Blazor WebAssembly mode, use this method only for synchronous JavaScript functions.
    /// </summary>
    /// <typeparam name="TValue">The JSON-serializable return type.</typeparam>
    /// <param name="identifier">An identifier for the function to invoke. For example, the value <c>"someScope.someFunction"</c> will invoke the function <c>window.someScope.someFunction</c>.</param>
    /// <param name="timeout">The duration after which to cancel the async operation. Overrides default timeouts (<see cref="JSRuntime.DefaultAsyncTimeout"/>).</param>
    /// <param name="args">JSON-serializable arguments.</param>
    /// <returns>An instance of <typeparamref name="TValue"/> obtained by JSON-deserializing the return value.</returns>
    public static async ValueTask<TValue> FastInvoke<[DynamicallyAccessedMembers(JsonSerialized)] TValue>(this IJSRuntime jsRuntime, string identifier, TimeSpan timeout, params object?[]? args)
    {
        // Awaited inside the using, for the reason FastInvokeVoid gives.
        using var cancellationTokenSource = timeout == Timeout.InfiniteTimeSpan ? null : new CancellationTokenSource(timeout);
        var cancellationToken = cancellationTokenSource?.Token ?? CancellationToken.None;

        return await FastInvoke<TValue>(jsRuntime, identifier, cancellationToken, args);
    }

    /// <summary>
    /// Invokes the specified JavaScript function with the fastest speed possible.
    /// Note: In Blazor WebAssembly mode, use this method only for synchronous JavaScript functions.
    /// </summary>
    /// <typeparam name="TValue">The JSON-serializable return type.</typeparam>
    /// <param name="identifier">An identifier for the function to invoke. For example, the value <c>"someScope.someFunction"</c> will invoke the function <c>window.someScope.someFunction</c>.</param>
    /// <param name="cancellationToken">
    /// A cancellation token to signal the cancellation of the operation. Specifying this parameter will override any default cancellations such as due to timeouts
    /// (<see cref="JSRuntime.DefaultAsyncTimeout"/>) from being applied.
    /// </param>
    /// <param name="args">JSON-serializable arguments.</param>
    /// <returns>An instance of <typeparamref name="TValue"/> obtained by JSON-deserializing the return value.</returns>
    public static ValueTask<TValue> FastInvoke<[DynamicallyAccessedMembers(JsonSerialized)] TValue>(this IJSRuntime jsRuntime, string identifier, CancellationToken cancellationToken, params object?[]? args)
    {
        if (jsRuntime is IJSInProcessRuntime jsInProcessRuntime)
        {
            // The call itself is synchronous, so a script the lazy scripts have not imported yet is imported first.
            var loading = BitScriptLoader.EnsureLoaded(jsRuntime, identifier, cancellationToken);
            if (loading.IsCompletedSuccessfully is false) return InvokeAfter(loading, jsInProcessRuntime, identifier, args);
            return ValueTask.FromResult(loading.Result ? InvokeInProcess<TValue>(jsInProcessRuntime, identifier, args) : default!);
        }
        else
        {
            return jsRuntime.Invoke<TValue>(identifier, cancellationToken, args);
        }

        static async ValueTask<TValue> InvokeAfter(ValueTask<bool> loading, IJSInProcessRuntime jsInProcessRuntime, string identifier, object?[]? args)
        {
            if (await loading is false) return default!;

            try
            {
                return InvokeInProcess<TValue>(jsInProcessRuntime, identifier, args);
            }
            catch (ObjectDisposedException) { return default!; } // disposed while the script was loading (see IJSRuntimeExtensions)
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode", Justification = "TValue keeps the same DynamicallyAccessedMembers that IJSRuntime.InvokeAsync relies on, which the asynchronous path takes without this warning.")]
    private static TValue InvokeInProcess<[DynamicallyAccessedMembers(JsonSerialized)] TValue>(IJSInProcessRuntime jsInProcessRuntime, string identifier, object?[]? args)
    {
        try
        {
            return jsInProcessRuntime.Invoke<TValue>(identifier, args);
        }
        catch (JsonException ex)
        {
            System.Console.Error.WriteLine($"Error invoking '{identifier}' using {nameof(IJSInProcessRuntime)}. A JSON-related issue occurred: {ex.Message}.");
            return default!;
        }
    }
}
