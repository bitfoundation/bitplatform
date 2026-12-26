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
            if (await loading) InvokeVoidInProcess(jsInProcessRuntime, identifier, args);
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
            => await loading ? InvokeInProcess<TValue>(jsInProcessRuntime, identifier, args) : default!;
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



    // The packages' own calls of a script function that is synchronous (InvokeSyncContractTests holds it to that): made
    // in-process on WebAssembly, where the asynchronous call costs a promise and a second crossing for the answer, and
    // the way the method each is named after makes them everywhere else. Such a call never yields on WebAssembly, where a
    // render asked for before it, and a call the script makes back into .NET, wait for the caller to yield. So a function
    // that calls .NET back before it returns, itself or by an event it raises (moving the focus), is called asynchronously,
    // and so is one whose caller needs an earlier render in the page.

    /// <summary><see cref="IJSRuntimeExtensions.InvokeVoid(IJSRuntime, string, object?[])"/> for a synchronous function.</summary>
    internal static ValueTask InvokeVoidSync(this IJSRuntime jsRuntime, string identifier, params object?[]? args)
        => OperatingSystem.IsBrowser() ? InvokeVoidInBrowser(jsRuntime, identifier, args) : jsRuntime.InvokeVoid(identifier, args);

    /// <summary><see cref="IJSRuntimeExtensions.Invoke{TValue}(IJSRuntime, string, object?[])"/> for a synchronous function.</summary>
    internal static ValueTask<TValue> InvokeSync<[DynamicallyAccessedMembers(JsonSerialized)] TValue>(this IJSRuntime jsRuntime, string identifier, params object?[]? args)
        => OperatingSystem.IsBrowser() ? InvokeInBrowser<TValue>(jsRuntime, identifier, args) : jsRuntime.Invoke<TValue>(identifier, args);

    /// <summary><see cref="IJSRuntimeExtensions.InvokeScriptVoidAsync(IJSRuntime, string, object?[])"/> for a synchronous function.</summary>
    internal static ValueTask InvokeScriptVoidSync(this IJSRuntime jsRuntime, string identifier, params object?[]? args)
        => OperatingSystem.IsBrowser() ? InvokeVoidInBrowser(jsRuntime, identifier, args) : jsRuntime.InvokeScriptVoidAsync(identifier, args);

    /// <summary><see cref="IJSRuntimeExtensions.InvokeScriptAsync{TValue}(IJSRuntime, string, object?[])"/> for a synchronous function.</summary>
    internal static ValueTask<TValue> InvokeScriptSync<[DynamicallyAccessedMembers(JsonSerialized)] TValue>(this IJSRuntime jsRuntime, string identifier, params object?[]? args)
        => OperatingSystem.IsBrowser() ? InvokeInBrowser<TValue>(jsRuntime, identifier, args) : jsRuntime.InvokeScriptAsync<TValue>(identifier, args);

    // A failure is handed back in the task, as the asynchronous call does, so a caller that keeps the task and awaits it
    // later meets it there.
    private static ValueTask InvokeVoidInBrowser(IJSRuntime jsRuntime, string identifier, object?[]? args)
    {
        try
        {
            return jsRuntime.FastInvokeVoid(identifier, args);
        }
        catch (Exception ex)
        {
            return ValueTask.FromException(ex);
        }
    }

    private static ValueTask<TValue> InvokeInBrowser<[DynamicallyAccessedMembers(JsonSerialized)] TValue>(IJSRuntime jsRuntime, string identifier, object?[]? args)
    {
        try
        {
            return jsRuntime.FastInvoke<TValue>(identifier, args);
        }
        catch (Exception ex)
        {
            return ValueTask.FromException<TValue>(ex);
        }
    }
}
