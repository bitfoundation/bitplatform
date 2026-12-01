using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Brouter.Tests;

/// <summary>
/// Disposing BrouterService must never wait on a JS call that may never be answered. A BlazorWebView
/// that loads a new page leaves the calls of the page it left unanswered, and gives the new page its
/// root components only after disposing the old page's scope: a dispose waiting on the old page's
/// module import keeps the new page on its loading screen.
/// </summary>
[TestClass]
public class BrouterServiceDisposalTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    [TestMethod]
    public async Task DisposeAsync_does_not_wait_for_a_module_import_still_in_flight()
    {
        var js = new ImportJSRuntime();
        var service = new BrouterService(Options.Create(new BrouterOptions()), js);
        var import = service.GetModuleAsync().AsTask();

        await service.DisposeAsync().AsTask().WaitAsync(Patience);

        Assert.IsFalse(import.IsCompleted);
    }

    [TestMethod]
    public async Task A_module_imported_after_DisposeAsync_is_disposed_when_it_lands()
    {
        var js = new ImportJSRuntime();
        var service = new BrouterService(Options.Create(new BrouterOptions()), js);
        var import = service.GetModuleAsync().AsTask();
        await service.DisposeAsync().AsTask().WaitAsync(Patience);

        var module = new ModuleProbe();
        js.Import.SetResult(module);
        await import.WaitAsync(Patience);

        await module.Disposed.Task.WaitAsync(Patience);
    }

    [TestMethod]
    public async Task DisposeAsync_disposes_a_module_already_imported()
    {
        var js = new ImportJSRuntime();
        var service = new BrouterService(Options.Create(new BrouterOptions()), js);
        var module = new ModuleProbe();
        js.Import.SetResult(module);
        await service.GetModuleAsync().AsTask().WaitAsync(Patience);

        await service.DisposeAsync().AsTask().WaitAsync(Patience);

        Assert.IsTrue(module.Disposed.Task.IsCompleted);
    }

    // Answers the module import only when the test says so, the way a page answers it once the script
    // has loaded - or never, when the page is gone first.
    private sealed class ImportJSRuntime : IJSRuntime
    {
        public TaskCompletionSource<IJSObjectReference> Import { get; } = new();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => ImportAsync<TValue>(identifier);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => ImportAsync<TValue>(identifier);

        private async ValueTask<TValue> ImportAsync<TValue>(string identifier)
        {
            Assert.AreEqual("import", identifier);
            return (TValue)await Import.Task;
        }
    }

    private sealed class ModuleProbe : IJSObjectReference
    {
        public TaskCompletionSource Disposed { get; } = new();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => throw new NotSupportedException();

        public ValueTask DisposeAsync()
        {
            Disposed.TrySetResult();
            return ValueTask.CompletedTask;
        }
    }
}
