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

    public sealed class KeyedCaptor([FromKeyedServices("primary")] IRepo repo)
    {
        public IRepo Repo { get; } = repo;
    }

    public sealed class RepoHost(IEnumerable<IRepo> repos)
    {
        public IEnumerable<IRepo> Repos { get; } = repos;
    }

    public interface IStore<T> { }

    public sealed class Store<T> : IStore<T> { }

    public sealed class IntStore : IStore<int> { }

    public sealed class StoreHost(IEnumerable<IStore<int>> stores)
    {
        public IEnumerable<IStore<int>> Stores { get; } = stores;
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
    [DataRow(true)]
    [DataRow(false)]
    public void A_constructor_that_takes_a_keyed_service_is_left_unknown_rather_than_linked_by_type(bool generatedFactory)
    {
        var services = new ServiceCollection();
        services.AddKeyedSingleton<IRepo, Repo>("primary");
        services.AddScoped<IRepo, Repo>();
        if (generatedFactory)
        {
            services.AddSingleton<KeyedCaptor>(Bit.SourceGenerators.Generated.FakeServiceFactoryInterceptors.Create_1);
        }
        else
        {
            services.AddSingleton<KeyedCaptor>();
        }

        var graph = BevToolsServiceGraph.Build(services);

        // the keyed singleton is what the constructor gets, not the unkeyed scoped IRepo: no captive dependency to report
        var captor = graph.Services.Single(s => s.ServiceType == typeof(KeyedCaptor));
        Assert.AreEqual(generatedFactory, captor.IsGeneratedFactory);
        Assert.IsTrue(captor.HasKeyedConstructorParameters);
        Assert.IsFalse(captor.HasInspectableConstructor);
        Assert.IsEmpty(captor.Dependencies);
        Assert.IsEmpty(graph.Services.Single(s => s.ServiceType == typeof(IRepo) && s.IsKeyed is false).Consumers);
        Assert.DoesNotContain(f => f.RuleId == "di.captive", graph.Analyze().ToList());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void A_collection_parameter_depends_on_every_registration_of_its_item(bool generatedFactory)
    {
        var services = new ServiceCollection();
        services.AddScoped<IRepo, Repo>();
        services.AddSingleton<IRepo, Repo>();
        services.AddKeyedScoped<IRepo, Repo>("primary");
        if (generatedFactory)
        {
            services.AddSingleton<RepoHost>(Bit.SourceGenerators.Generated.FakeServiceFactoryInterceptors.Create_2);
        }
        else
        {
            services.AddSingleton<RepoHost>();
        }

        var graph = BevToolsServiceGraph.Build(services);

        // the container hands the singleton both unkeyed repos, the scoped one too, though a single IRepo would be the last
        var host = graph.Services.Single(s => s.ServiceType == typeof(RepoHost));
        var repos = graph.Services.Where(s => s.ServiceType == typeof(IRepo) && s.IsKeyed is false).ToList();
        Assert.AreEqual(generatedFactory, host.IsGeneratedFactory);
        CollectionAssert.AreEquivalent(repos, host.Dependencies);
        Assert.IsTrue(repos.All(r => r.Consumers.Contains(host)));
        Assert.AreEqual(2, host.SubtreeSize);

        var captive = Assert.ContainsSingle(f => f.RuleId == "di.captive", graph.Analyze());
        Assert.Contains("RepoHost captures scoped IRepo", captive.Title);
    }

    [TestMethod]
    public void A_collection_of_many_registrations_is_one_constructor_dependency()
    {
        var services = new ServiceCollection();
        for (var i = 0; i < 10; i++)
        {
            services.AddSingleton<IRepo, Repo>();
        }

        services.AddSingleton<RepoHost>();
        var graph = BevToolsServiceGraph.Build(services);

        Assert.HasCount(10, graph.Services.Single(s => s.ServiceType == typeof(RepoHost)).Dependencies);
        Assert.DoesNotContain(f => f.RuleId == "di.large-graph", graph.Analyze().ToList());
    }

    [TestMethod]
    public void A_collection_parameter_without_registrations_is_empty_rather_than_unregistered()
    {
        var services = new ServiceCollection();
        services.AddSingleton<RepoHost>();
        var graph = BevToolsServiceGraph.Build(services);

        var host = graph.Services.Single(s => s.ServiceType == typeof(RepoHost));
        Assert.IsEmpty(host.Dependencies);
        Assert.IsEmpty(host.UnresolvedDependencies);
    }

    [TestMethod]
    public void A_collection_parameter_takes_closed_and_open_generic_registrations()
    {
        var services = new ServiceCollection();
        services.AddScoped(typeof(IStore<>), typeof(Store<>));
        services.AddScoped<IStore<int>, IntStore>();
        services.AddScoped<IStore<string>, Store<string>>();
        services.AddScoped<StoreHost>();
        var graph = BevToolsServiceGraph.Build(services);

        var host = graph.Services.Single(s => s.ServiceType == typeof(StoreHost));
        CollectionAssert.AreEquivalent(
            graph.Services.Where(s => s.ServiceType == typeof(IStore<>) || s.ServiceType == typeof(IStore<int>)).ToList(),
            host.Dependencies);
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
