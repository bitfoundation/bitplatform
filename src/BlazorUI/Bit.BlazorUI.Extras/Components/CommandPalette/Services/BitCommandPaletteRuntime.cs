using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Bit.BlazorUI;

/// <summary>
/// The services a palette and its trigger work with: the ones <see cref="IBlazorUIExtrasServiceCollectionExtensions.AddBitBlazorUIExtrasServices"/> registered,
/// otherwise - when none of them is registered - ones BitCommandPalette creates itself, once per browser connection.
/// </summary>
/// <remarks>
/// The second case is what lets a WebAssembly app lazy load Bit.BlazorUI.Extras: the assembly is not there yet when
/// <c>Program.cs</c> runs, so nothing can be registered. The choice is made once for every service rather than per
/// service, so a partial registration never mixes the application's services with BitCommandPalette's defaults; a registered
/// <see cref="BitCommandPaletteOptions"/> and the application's logging are still honoured. The application's own services - the
/// ones a handler or a source reaches through its context, and the sources registered with
/// <see cref="BitCommandPaletteServiceCollectionExtensions.AddBitCommandPaletteSource"/> - still come from the application's container.
/// A registration the container cannot resolve (registered in part, or missing a dependency) is not taken as none: the app's
/// <see cref="IBitCommandPaletteService"/> would then be one registry and the palette's another. The palette goes inert instead -
/// an empty registry and a history kept nowhere - and the error is logged.
/// </remarks>
internal sealed class BitCommandPaletteRuntime
{
    // Keyed weakly by the connection's IJSRuntime, so a closed Blazor Server circuit takes its services with it. Plain
    // objects rather than a service provider: nothing in them is disposable, and nothing outlives the connection.
    private static readonly ConditionalWeakTable<IJSRuntime, BitCommandPaletteRuntime> _own = new();

    // The logger factories already told that the services are not registered: one warning per application rather than
    // one per circuit.
    private static readonly ConditionalWeakTable<ILoggerFactory, object?> _warned = new();

    // The stand-ins for services that are registered but cannot be resolved, keyed like _own; and the logger factories
    // already told why.
    private static readonly ConditionalWeakTable<object, BitCommandPaletteRuntime> _inert = new();
    private static readonly ConditionalWeakTable<ILoggerFactory, object?> _warnedUnresolvable = new();

    private BitCommandPaletteRuntime(BitCommandPaletteService service, BitCommandPaletteOptions options, BitCommandPaletteRanker ranker, BitCommandPaletteHistory history)
    {
        Service = service;
        Options = options;
        Ranker = ranker;
        History = history;
    }

    public BitCommandPaletteService Service { get; }

    public BitCommandPaletteOptions Options { get; }

    public BitCommandPaletteRanker Ranker { get; }

    public BitCommandPaletteHistory History { get; }

    /// <summary>
    /// The services are registered but cannot be resolved: these are stand-ins that show none of the registered commands and
    /// keep no history, rather than a second set that would split the app's registry from the palette's.
    /// </summary>
    public bool IsInert { get; private init; }

    /// <summary>The services of the circuit or WebAssembly runtime that <paramref name="services"/> belongs to.</summary>
    /// <param name="services">The services of the component asking, as injected through <see cref="IServiceProvider"/>.</param>
    public static BitCommandPaletteRuntime Of(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var (registered, failed, error) = TryResolveRegistered(services);
        if (registered is not null) return registered;

        // Registered, but the container cannot hand the services out. Creating our own here would split the app in two -
        // its IBitCommandPaletteService and BitCommandPaletteCommands on the registered registry, the palette on another one
        // persisting history of its own - so the palette goes inert instead, and the log says why.
        if (failed) return Inert(services, error);

        var js = services.GetService<IJSRuntime>() ?? throw new InvalidOperationException(
            "The command palette's services are not registered: call builder.Services.AddBitBlazorUIExtrasServices() in Program.cs. " +
            "Without them BitCommandPalette creates its own for each browser connection, which needs the IJSRuntime of a Blazor app, and this container has none.");

        return _own.TryGetValue(js, out var own) ? own : Create(services, js);
    }

    /// <summary>
    /// The registered services; or, when nothing of them is registered, neither of the two (the palette creates its own); or,
    /// when they are registered but cannot all be resolved, the failure - with what the container threw, if it threw.
    /// </summary>
    private static (BitCommandPaletteRuntime? Registered, bool Failed, Exception? Error) TryResolveRegistered(IServiceProvider services)
    {
        // A BitCommandPaletteOptions registered alone is no registration of the services: the palette creates its own over it.
        // Where the container can say what is registered without activating it, ask it; otherwise resolving tells it.
        bool? declared = services.GetService<IServiceProviderIsService>() is { } isService
            ? isService.IsService(typeof(BitCommandPaletteService)) || isService.IsService(typeof(BitCommandPaletteRanker)) || isService.IsService(typeof(BitCommandPaletteHistory))
            : null;

        if (declared is false) return (null, false, null);

        try
        {
            var options = services.GetService<BitCommandPaletteOptions>();
            var service = services.GetService<BitCommandPaletteService>();
            var ranker = services.GetService<BitCommandPaletteRanker>();
            var history = services.GetService<BitCommandPaletteHistory>();

            if (options is not null && service is not null && ranker is not null && history is not null)
            {
                return (new(service, options, ranker, history), false, null);
            }

            if (declared is null && service is null && ranker is null && history is null) return (null, false, null);

            // Registered in part: the rest is not there to resolve.
            return (null, true, null);
        }
        catch (InvalidOperationException ex)
        {
            // A dependency of one of them registered by type is missing (the options, the history's store, say): the
            // container reports it by throwing as it activates the service.
            return (null, true, ex);
        }
    }

    private static BitCommandPaletteRuntime Inert(IServiceProvider services, Exception? error)
    {
        var loggers = services.GetService<ILoggerFactory>();
        if (loggers is not null && _warnedUnresolvable.TryAdd(loggers, null))
        {
            BitCommandPaletteLog.ServicesUnresolvable(loggers.CreateLogger(typeof(BitCommandPaletteServiceCollectionExtensions).FullName!), error);
        }

        // One per connection (or per container without a Blazor app), so the palette and its trigger still find each other.
        object key = services.GetService<IJSRuntime>() is { } js ? js : services;
        if (_inert.TryGetValue(key, out var inert)) return inert;

        BitCommandPaletteOptions options;
        try
        {
            options = services.GetService<BitCommandPaletteOptions>() ?? new BitCommandPaletteOptions();
        }
        catch (InvalidOperationException)
        {
            options = new BitCommandPaletteOptions();
        }

        // An empty registry of its own and a history that is never written anywhere: nothing the app registers shows up, and
        // nothing is persisted behind the registration's back.
        var history = new BitCommandPaletteHistory(new BitCommandPaletteInMemoryHistoryStore(), options, TimeProvider.System, null);
        var created = new BitCommandPaletteRuntime(new BitCommandPaletteService(options, null), options, new BitCommandPaletteRanker(options), history) { IsInert = true };

        return _inert.GetOrAdd(key, created);
    }

    private static BitCommandPaletteRuntime Create(IServiceProvider services, IJSRuntime js)
    {
        if (services.GetService<ILoggerFactory>() is { } loggers && _warned.TryAdd(loggers, null))
        {
            BitCommandPaletteLog.ServicesNotRegistered(loggers.CreateLogger(typeof(BitCommandPaletteServiceCollectionExtensions).FullName!));
        }

        var options = services.GetService<BitCommandPaletteOptions>() ?? new BitCommandPaletteOptions();
        var history = new BitCommandPaletteHistory(new BitCommandPaletteBrowserStorageHistoryStore(js, options), options, TimeProvider.System, services.GetService<ILogger<BitCommandPaletteHistory>>());
        var created = new BitCommandPaletteRuntime(new BitCommandPaletteService(options, services.GetService<ILogger<BitCommandPaletteService>>()), options, new BitCommandPaletteRanker(options), history);

        // Two components of one connection that get here together end up with the same services: the first one added.
        return _own.GetOrAdd(js, created);
    }
}
