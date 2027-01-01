using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Bit.BlazorUI;

/// <summary>
/// Loads assemblies by their names, downloading the ones a WebAssembly app marked with <c>BlazorWebAssemblyLazyLoad</c>.
/// </summary>
internal static class BitLazyAssemblies
{
    // The assemblies known to be loaded, which are never unloaded: a name found once is not looked for again.
    private static readonly ConcurrentDictionary<string, bool> _loaded = new(StringComparer.OrdinalIgnoreCase);

    // The downloads under way, in the browser alone: two components asking for one assembly share its download, since the
    // runtime would load what a second one brings once more.
    private static readonly Dictionary<string, Task> _downloads = new(StringComparer.OrdinalIgnoreCase);

    // The assemblies whose last download failed, which the runtime answers with that failure until it is made to forget it.
    private static readonly HashSet<string> _failed = new(StringComparer.OrdinalIgnoreCase);



    /// <summary>The names without their extension, empty and repeated ones left out.</summary>
    internal static string[] GetNames(string? name, IEnumerable<string>? names)
    {
        var all = name.HasValue() ? (names ?? []).Prepend(name!) : names ?? [];

        return [.. all.Where(n => n.HasValue()).Select(GetName).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Loads the assemblies, completing synchronously where none of them has to be downloaded.</summary>
    internal static Task LoadAsync(IServiceProvider services, string[] names)
        => LoadAsync(names, OperatingSystem.IsBrowser() ? name => DownloadAsync(services, name) : null);

    /// <summary>The same with the download given, or none where there is nothing to download from.</summary>
    internal static async Task LoadAsync(string[] names, Func<string, Task>? download)
    {
        List<Task>? downloads = null;

        foreach (var name in names)
        {
            if (IsLoaded(name)) continue;

            if (download is null)
            {
                Load(name);
                continue;
            }

            if (_downloads.TryGetValue(name, out var running) is false)
            {
                // One that is not marked as a lazy one, as none is in an AOT build, came with the app though nothing has used
                // it yet: it is loaded by its name right here, where the download would only be refused, and later.
                if (TryLoad(name)) continue;

                running = DownloadOnceAsync(name, download);
                if (running.IsCompleted is false) _downloads[name] = running;
            }

            (downloads ??= []).Add(running);
        }

        if (downloads is not null) await Task.WhenAll(downloads);
    }



    private static async Task DownloadOnceAsync(string name, Func<string, Task> download)
    {
        try
        {
            await download(name);
            _loaded[name] = true;
        }
        finally
        {
            _downloads.Remove(name);
        }
    }

    private static bool TryLoad(string name)
    {
        try
        {
            Load(name);
            return true;
        }
        catch
        {
            // Not there: it has to be downloaded, and what that says is the failure worth telling.
            return false;
        }
    }

    private static void Load(string name)
    {
        Assembly.Load(name);
        _loaded[name] = true;
    }

    private static bool IsLoaded(string name)
    {
        if (_loaded.ContainsKey(name)) return true;

        if (AppDomain.CurrentDomain.GetAssemblies().Any(a => string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase)) is false) return false;

        _loaded[name] = true;

        return true;
    }

    private static string GetName(string name)
    {
        name = name.Trim();

        return name.EndsWith(".wasm", StringComparison.OrdinalIgnoreCase) ? name[..^5]
             : name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? name[..^4]
             : name;
    }

    // The framework's own loader, which every WebAssembly app has registered. It is reached by its name because the package it
    // is in is a WebAssembly app's alone, and this library runs in the others too. Both names are constants, so the trimmer
    // follows them and keeps the type and the method in an app that renders a BitLazyLoad.
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The assemblies are the app's own, trimmed with it: LoadAssembliesAsync warns of types only the loaded assembly names, and what the content uses is named by the content.")]
    private static async Task DownloadAsync(IServiceProvider services, string name)
    {
        var type = Type.GetType("Microsoft.AspNetCore.Components.WebAssembly.Services.LazyAssemblyLoader, Microsoft.AspNetCore.Components.WebAssembly", throwOnError: false);
        var loader = type is null ? null : services.GetService(type);

        if (loader is null) throw new InvalidOperationException("The app has no LazyAssemblyLoader registered to download an assembly with.");

        if (_failed.Remove(name) && services.GetService(typeof(IJSRuntime)) is IJSRuntime js)
        {
            try
            {
                await js.BitLazyLoadForget(name);
            }
            catch (JSException)
            {
                // The script itself could not be downloaded: the load is tried all the same, and says what is wrong.
            }
        }

        try
        {
            await (Task)type!.GetMethod("LoadAssembliesAsync")!.Invoke(loader, [new[] { name + ".wasm" }])!;
        }
        catch
        {
            _failed.Add(name);
            throw;
        }
    }
}
