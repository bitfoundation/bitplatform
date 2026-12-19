using Bit.Bmotion.Tests.TestInfra;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Bit.Bmotion.Tests.Services;

/// <summary>
/// Pins what <see cref="BitBmotion.AddBitBmotionServices(IServiceCollection)"/> registers and with
/// which lifetime. The lifetimes are load-bearing: the engine, bridge and registries are per-scope
/// singletons every component shares, while <see cref="BmotionScrollTracker"/> must be transient -
/// it is owned and disposed by its consumer, so a shared instance would be torn down by the first
/// component to unmount.
/// </summary>
[TestClass]
public class ServiceRegistrationTests
{
    private static ServiceLifetime LifetimeOf<T>(IServiceCollection services)
        => services.Single(d => d.ServiceType == typeof(T)).Lifetime;

    [TestMethod]
    public void AddBitBmotionServices_RegistersEveryServiceWithItsLifetime()
    {
        var services = new ServiceCollection();
        services.AddBitBmotionServices();

        Assert.AreEqual(ServiceLifetime.Singleton, LifetimeOf<BmotionOptions>(services));
        Assert.AreEqual(ServiceLifetime.Scoped, LifetimeOf<IBmotionInterop>(services));
        Assert.AreEqual(ServiceLifetime.Scoped, LifetimeOf<BmotionAnimationEngine>(services));
        Assert.AreEqual(ServiceLifetime.Scoped, LifetimeOf<BmotionCapabilities>(services));
        Assert.AreEqual(ServiceLifetime.Scoped, LifetimeOf<BmotionLayoutRegistry>(services));
        Assert.AreEqual(ServiceLifetime.Scoped, LifetimeOf<BmotionPrerenderState>(services));
        Assert.AreEqual(ServiceLifetime.Scoped, LifetimeOf<BmotionAnimateService>(services));
        Assert.AreEqual(ServiceLifetime.Scoped, LifetimeOf<BmotionViewTransition>(services));
        Assert.AreEqual(ServiceLifetime.Transient, LifetimeOf<BmotionScrollTracker>(services));
    }

    [TestMethod]
    public async Task AddBitBmotionServices_UsesTheRealBridge()
    {
        await using var app = new ServiceCollection().AddSingleton<IJSRuntime>(new NoJSRuntime()).AddBitBmotionServices().BuildServiceProvider();
        await using var scope = app.CreateAsyncScope();

        Assert.IsInstanceOfType<BmotionInterop>(scope.ServiceProvider.GetRequiredService<IBmotionInterop>());
    }

    [TestMethod]
    public void AddBitBmotionServices_AppliesTheConfigureCallback()
    {
        var services = new ServiceCollection();
        services.AddBitBmotionServices(o =>
        {
            o.ReducedMotion = BmotionReducedMotionMode.User;
            o.CssSafeMode = BmotionCssSafeMode.Warn;
        });

        var options = (BmotionOptions)services.Single(d => d.ServiceType == typeof(BmotionOptions)).ImplementationInstance!;
        Assert.AreEqual(BmotionReducedMotionMode.User, options.ReducedMotion);
        Assert.AreEqual(BmotionCssSafeMode.Warn, options.CssSafeMode);
    }

    [TestMethod]
    public void TestContext_MatchesProductionDi_ExceptForTheBridge()
    {
        using var ctx = new BmotionTestContext();

        // Same registrations as an app, the bridge swapped for the fake...
        Assert.AreSame(ctx.Interop, ctx.Services.GetRequiredService<IBmotionInterop>());
        Assert.AreSame(ctx.Options, ctx.Services.GetRequiredService<BmotionOptions>());
        // ...and every service resolves (and shares one engine) through it.
        var engine = ctx.Services.GetRequiredService<BmotionAnimationEngine>();
        Assert.AreSame(engine, ctx.Engine);
        Assert.IsNotNull(ctx.Services.GetRequiredService<BmotionAnimateService>());
        Assert.IsNotNull(ctx.Services.GetRequiredService<BmotionViewTransition>());
        Assert.IsNotNull(ctx.Services.GetRequiredService<BmotionLayoutRegistry>());
        Assert.IsNotNull(ctx.Services.GetRequiredService<BmotionPrerenderState>());
        Assert.IsTrue(ctx.Services.GetRequiredService<BmotionCapabilities>().SupportsFrameLoop, "capabilities read the fake bridge");
    }

    private sealed class NoJSRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw new NotSupportedException();
    }
}
