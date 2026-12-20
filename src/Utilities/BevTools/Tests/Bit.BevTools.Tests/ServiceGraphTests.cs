using Microsoft.Extensions.DependencyInjection;

namespace Bit.BevTools.Tests;

[TestClass]
public class ServiceGraphTests
{
    public interface IRepo { }

    public sealed class Repo : IRepo { }

    public sealed class ScopedThing(IRepo repo)
    {
        public IRepo Repo { get; } = repo;
    }

    public sealed class Captor(ScopedThing thing)
    {
        public ScopedThing Thing { get; } = thing;
    }

    public sealed class A(B b)
    {
        public B B { get; } = b;
    }

    public sealed class B(A a)
    {
        public A A { get; } = a;
    }

    private static class LookalikeServiceFactoryInterceptors
    {
        public static Repo Create_0(IServiceProvider sp) => new();
    }

    [TestMethod]
    public void A_generated_factory_is_read_from_the_constructor_it_calls_and_any_other_factory_stays_unknown()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IRepo, Repo>();
        services.AddScoped<ScopedThing>(Bit.SourceGenerators.Generated.FakeServiceFactoryInterceptors.Create_0);
        services.AddScoped<Repo>(LookalikeServiceFactoryInterceptors.Create_0);
        services.AddSingleton<Captor>(sp => new Captor(sp.GetRequiredService<ScopedThing>()));
        var graph = BevToolsServiceGraph.Build(services);

        var thing = graph.Services.Single(s => s.ServiceType == typeof(ScopedThing));
        Assert.IsTrue(thing.IsGeneratedFactory);
        Assert.IsTrue(thing.HasInspectableConstructor);
        Assert.AreEqual(typeof(ScopedThing), thing.ImplementationType);
        Assert.AreEqual("ScopedThing (generated factory)", thing.ImplementationName);
        Assert.ContainsSingle(d => d.ServiceType == typeof(IRepo), thing.Dependencies);

        // the same shape in an application's own namespace is the application's factory, not looked into
        Assert.IsFalse(graph.Services.Single(s => s.ServiceType == typeof(Repo)).IsGeneratedFactory);

        var captor = graph.Services.Single(s => s.ServiceType == typeof(Captor));
        Assert.IsFalse(captor.IsGeneratedFactory);
        Assert.IsFalse(captor.HasInspectableConstructor);
        Assert.IsEmpty(captor.Dependencies);
    }

    [TestMethod]
    public void Builds_dependencies_and_consumers_from_constructors()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IRepo, Repo>();
        services.AddScoped<ScopedThing>();
        var graph = BevToolsServiceGraph.Build(services);

        var thing = graph.Services.Single(s => s.ServiceType == typeof(ScopedThing));
        var repo = graph.Services.Single(s => s.ServiceType == typeof(IRepo));
        Assert.ContainsSingle(d => d == repo, thing.Dependencies);
        Assert.ContainsSingle(c => c == thing, repo.Consumers);
        Assert.AreEqual(ServiceLifetime.Scoped, thing.Lifetime);
        Assert.AreEqual("Repo", repo.ImplementationName);
        Assert.AreEqual(1, thing.SubtreeSize);
    }

    [TestMethod]
    public void Captive_dependency_is_reported_as_error()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IRepo, Repo>();
        services.AddScoped<ScopedThing>();
        services.AddSingleton<Captor>();
        var findings = BevToolsServiceGraph.Build(services).Analyze().ToList();

        var captive = Assert.ContainsSingle(f => f.RuleId == "di.captive", findings);
        Assert.Contains("Captor captures scoped ScopedThing", captive.Title);
        Assert.AreEqual(BevToolsDiagnosticSeverity.Error, captive.Severity);
    }

    [TestMethod]
    public void Circular_dependencies_are_detected_once()
    {
        var services = new ServiceCollection();
        services.AddScoped<A>();
        services.AddScoped<B>();
        var graph = BevToolsServiceGraph.Build(services);

        var cycle = Assert.ContainsSingle(graph.FindCycles());
        Assert.AreEqual(2, cycle.Count);
        var finding = Assert.ContainsSingle(f => f.RuleId == "di.cycle", graph.Analyze());
        Assert.Contains("A → B → A", finding.Title);
    }

    [TestMethod]
    public void Shadowed_registrations_are_flagged_and_unresolved_dependencies_listed()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedThing>(); // IRepo not registered
        services.AddSingleton<IRepo, Repo>();
        services.AddSingleton<IRepo>(new Repo());
        var graph = BevToolsServiceGraph.Build(services);

        var repos = graph.Services.Where(s => s.ServiceType == typeof(IRepo)).ToList();
        Assert.IsTrue(repos[0].IsShadowed);
        Assert.IsFalse(repos[1].IsShadowed);
        Assert.AreEqual("Instance", repos[1].RegistrationKind);
        Assert.IsEmpty(graph.Services.Single(s => s.ServiceType == typeof(ScopedThing)).UnresolvedDependencies);
    }

    [TestMethod]
    public void Registry_captures_the_collection_passed_to_AddBitBevToolsServices()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedThing>();
        services.AddBitBevToolsServices(o => o.Enabled = true);
        services.AddSingleton<IRepo, Repo>(); // registered after: still visible because the collection is enumerated lazily
        using var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<BevToolsRegistry>();
        Assert.IsNotNull(registry.ServiceGraph);
        Assert.Contains(s => s.ServiceType == typeof(IRepo), registry.ServiceGraph!.Services);
    }
}
