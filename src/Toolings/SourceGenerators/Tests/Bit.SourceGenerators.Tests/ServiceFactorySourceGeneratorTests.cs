using System.Collections;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

// ServiceFactorySourceGeneratorTests sets an AppContext switch the generated code reads, process wide.
[assembly: DoNotParallelize]

namespace Bit.SourceGenerators.Tests;

[TestClass]
public class ServiceFactorySourceGeneratorTests
{
    private const string Usings = """
        global using System;
        global using System.Collections.Generic;
        global using System.Threading;
        global using Microsoft.Extensions.DependencyInjection;
        global using Microsoft.Extensions.DependencyInjection.Extensions;
        """;

    private const string Services = """
        namespace TestApp
        {
            public interface IClock { }
            public sealed class Clock : IClock { }
            public sealed class OtherClock : IClock { }

            public interface ILog { IClock Clock { get; } }
            public sealed class Log(IClock clock) : ILog, IDisposable
            {
                public IClock Clock { get; } = clock;
                public bool Disposed { get; private set; }
                public void Dispose() => Disposed = true;
            }

            public interface IPlugin { }
            public sealed class PluginA : IPlugin { }
            public sealed class PluginB : IPlugin { }

            public sealed class Report(ILog log, IClock clock, IEnumerable<IPlugin> plugins, IServiceProvider services)
            {
                public ILog Log { get; } = log;
                public IClock Clock { get; } = clock;
                public IEnumerable<IPlugin> Plugins { get; } = plugins;
                public bool HasServices { get; } = services is not null;
            }

            public interface IMissing { }
            public enum Mode { Fast = 1, Slow = 2 }
            public struct Size { public int Value; }

            public sealed class Settings(IMissing? missing = null, int retries = 3, string name = "n\"ame", Mode mode = Mode.Slow,
                CancellationToken token = default, int? limit = 5, Mode? preferred = Mode.Fast, double ratio = 0.5, decimal price = 1.25m,
                long big = -9000000000, Size size = default, IClock? clock = null)
            {
                public IMissing? Missing { get; } = missing;
                public int Retries { get; } = retries;
                public string Name { get; } = name;
                public Mode Mode { get; } = mode;
                public bool CanBeCanceled { get; } = token.CanBeCanceled;
                public int? Limit { get; } = limit;
                public Mode? Preferred { get; } = preferred;
                public double Ratio { get; } = ratio;
                public decimal Price { get; } = price;
                public long Big { get; } = big;
                public int SizeValue { get; } = size.Value;
                public IClock? Clock { get; } = clock;
            }

            public enum Region { East, West }

            public sealed class KeyedUser([FromKeyedServices("primary")] IClock primary, [FromKeyedServices(null)] IClock plain,
                [FromKeyedServices(Region.West)] IClock west, [FromKeyedServices("missing")] IClock? none = null,
                [FromKeyedServices(typeof(Report))] IClock? byType = null)
            {
                public IClock Primary { get; } = primary;
                public IClock Plain { get; } = plain;
                public IClock West { get; } = west;
                public IClock? None { get; } = none;
                public IClock? ByType { get; } = byType;
            }

            public sealed class Static { }

            public sealed class Required
            {
                [System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
                public Required(IClock clock) => Clock = clock;

                public required IClock Clock { get; init; }
            }

            public sealed class Old
            {
                [Obsolete("Use another")]
                public Old(IClock clock) => Clock = clock;

                public IClock Clock { get; }
            }
        }
        """;

    private const string Registrations = """
        namespace TestApp
        {
            public static class Registrations
            {
                public static void Register(IServiceCollection services)
                {
                    services.AddSingleton<IClock, Clock>();
                    services.AddKeyedSingleton<IClock, Clock>("primary");
                    services.AddKeyedSingleton<IClock, OtherClock>(Region.West);
                    services.AddScoped<ILog, Log>();
                    services.AddTransient<Report>();
                    services.AddSingleton<IPlugin, PluginA>();
                    services.AddSingleton<IPlugin, PluginB>();
                    services.TryAddScoped<Settings>();
                    services.TryAddSingleton<IClock, OtherClock>();
                    services.TryAddTransient<KeyedUser>();
                    services.TryAddTransient<KeyedUser>();
                    services.AddScoped<Required>();
                    services.AddScoped<Old>();
                    ServiceCollectionServiceExtensions.AddScoped<Static>(services);
                    services.TryAddEnumerable(ServiceDescriptor.Singleton<IPlugin, PluginA>());
                    services?.AddSingleton<IPlugin, PluginA>();
                }
            }
        }
        """;

    private static GeneratorRun Run(params string[] sources)
    {
        return GeneratorTestHarness.Run([new ServiceFactorySourceGenerator()], [Usings, .. sources]);
    }

    // the same project without the generator: the container builds each service through reflection
    private static Assembly LoadWithoutGenerator(params string[] sources)
    {
        var compilation = GeneratorTestHarness.CreateCompilation([Usings, .. sources]);
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        Assert.IsTrue(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        return Assembly.Load(stream.ToArray());
    }

    private const string DisableDynamicEngine = "Microsoft.Extensions.DependencyInjection.DisableDynamicEngine";

    /// <summary>
    /// Runs the project's registrations. The generated code registers factories only where the container builds services
    /// through reflection, which on this runtime takes the switch that turns its compiling engine off - as on Blazor
    /// WebAssembly, where nothing is compiled. The tests run one at a time, so the switch is theirs while it is set.
    /// </summary>
    internal static ServiceCollection Register(Assembly assembly, string typeName = "TestApp.Registrations", bool reflectionEngine = true)
    {
        var services = new ServiceCollection();

        AppContext.SetSwitch(DisableDynamicEngine, reflectionEngine);
        try
        {
            assembly.GetType(typeName, throwOnError: true)!.GetMethod("Register")!.Invoke(null, [services]);
        }
        finally
        {
            AppContext.SetSwitch(DisableDynamicEngine, false);
        }

        return services;
    }

    [TestMethod]
    public void Registrations_by_type_become_factories()
    {
        var run = Run(Services, Registrations).AssertSucceeded();
        var services = Register(run.Load());

        var intercepted = new[] { "ILog", "Report", "Settings", "KeyedUser", "Required", "Old", "Static" };
        foreach (var name in intercepted)
        {
            var descriptor = services.First(d => d.ServiceType.Name == name);
            Assert.IsNotNull(descriptor.ImplementationFactory, name);
            Assert.IsNull(descriptor.ImplementationType, name);
        }

        Assert.IsTrue(services.Where(d => d.ServiceType.Name == "IPlugin").All(d => d.ImplementationFactory is not null));
        Assert.IsTrue(services.Where(d => d.IsKeyedService).All(d => d.KeyedImplementationType is not null), "A keyed registration is left alone.");
    }

    [TestMethod]
    public void Factories_register_the_same_descriptors_as_the_types()
    {
        var generated = Register(Run(Services, Registrations).AssertSucceeded().Load());
        var reflected = Register(LoadWithoutGenerator(Services, Registrations));

        Assert.AreEqual(string.Join(Environment.NewLine, reflected.Select(DescribeDescriptor)), string.Join(Environment.NewLine, generated.Select(DescribeDescriptor)));
    }

    [TestMethod]
    public void Factories_resolve_the_same_graph_with_the_same_lifetimes_as_the_types()
    {
        var generated = Register(Run(Services, Registrations).AssertSucceeded().Load());
        var reflected = Register(LoadWithoutGenerator(Services, Registrations));

        using var generatedProvider = generated.BuildServiceProvider();
        using var reflectedProvider = reflected.BuildServiceProvider();

        foreach (var (generatedDescriptor, reflectedDescriptor) in generated.Zip(reflected).Where(p => p.First.IsKeyedService is false))
        {
            Assert.AreEqual(
                DescribeResolution(reflectedProvider, reflectedDescriptor.ServiceType),
                DescribeResolution(generatedProvider, generatedDescriptor.ServiceType),
                reflectedDescriptor.ServiceType.Name);
        }
    }

    [TestMethod]
    public void Parameters_are_resolved_like_the_container_resolves_them()
    {
        var registrations = """
            namespace TestApp
            {
                public static class WithValues
                {
                    public static void Register(IServiceCollection services)
                    {
                        Registrations.Register(services);
                        services.AddSingleton(typeof(int), 7);
                        services.AddSingleton(typeof(string), "registered");
                        services.AddSingleton<IMissing, Missing>();
                    }
                }

                public sealed class Missing : IMissing { }
            }
            """;

        var generated = Register(Run(Services, Registrations, registrations).AssertSucceeded().Load(), "TestApp.WithValues");
        var reflected = Register(LoadWithoutGenerator(Services, Registrations, registrations), "TestApp.WithValues");

        using var generatedProvider = generated.BuildServiceProvider();
        using var reflectedProvider = reflected.BuildServiceProvider();

        foreach (var name in new[] { "Settings", "KeyedUser", "Report" })
        {
            var generatedType = generated.First(d => d.ServiceType.Name == name).ServiceType;
            var reflectedType = reflected.First(d => d.ServiceType.Name == name).ServiceType;
            Assert.AreEqual(DescribeResolution(reflectedProvider, reflectedType), DescribeResolution(generatedProvider, generatedType), name);
        }

        // and with nothing registered for them, each parameter with a default value gets it
        var bareServices = Register(Run(Services, Registrations).AssertSucceeded().Load());
        using var bare = bareServices.BuildServiceProvider();
        using var scope = bare.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService(bareServices.First(d => d.ServiceType.Name == "Settings").ServiceType);
        Assert.AreEqual("Missing=,Retries=3,Name=n\"ame,Mode=Slow,CanBeCanceled=False,Limit=5,Preferred=Fast,Ratio=0.5,Price=1.25,Big=-9000000000,SizeValue=0,Clock=Clock", Properties(settings));
    }

    [TestMethod]
    public void Scoped_service_is_disposed_with_its_scope()
    {
        var services = Register(Run(Services, Registrations).AssertSucceeded().Load());
        var logType = services.First(d => d.ServiceType.Name == "ILog").ServiceType;
        using var provider = services.BuildServiceProvider();

        object log;
        using (var scope = provider.CreateScope())
        {
            log = scope.ServiceProvider.GetRequiredService(logType);
            Assert.AreEqual(false, log.GetType().GetProperty("Disposed")!.GetValue(log));
        }

        Assert.AreEqual(true, log.GetType().GetProperty("Disposed")!.GetValue(log));
    }

    [TestMethod]
    public void TryAdd_keeps_the_first_registration_of_a_service()
    {
        var services = Register(Run(Services, Registrations).AssertSucceeded().Load());

        Assert.HasCount(1, services.Where(d => d.ServiceType.Name == "KeyedUser"));
        Assert.HasCount(1, services.Where(d => d.ServiceType.Name == "IClock" && d.IsKeyedService is false));
        // TryAddEnumerable reads the implementation type off the factory, which is PluginA as the type registration says
        Assert.HasCount(3, services.Where(d => d.ServiceType.Name == "IPlugin"));
        Assert.AreEqual("PluginA,PluginB,PluginA", string.Join(",", services.Where(d => d.ServiceType.Name == "IPlugin").Select(d => d.ImplementationFactory!.GetType().GenericTypeArguments[^1].Name)));
    }

    private const string Skipped = """
        namespace TestApp
        {
            public sealed class TwoConstructors
            {
                public TwoConstructors() { }
                public TwoConstructors(IClock clock) { }
            }

            public sealed class Marked
            {
                public Marked() { }
                [ActivatorUtilitiesConstructor] public Marked(IClock clock) { }
            }

            public sealed class NoPublicConstructor { internal NoPublicConstructor() { } }
            public abstract class Abstract { }
            public sealed class WithServiceKey([ServiceKey] string key) { public string Key { get; } = key; }
            public sealed class WithRef { public WithRef(ref int value) { } }
            public sealed class WithRequired { public required string Name { get; init; } }
            public sealed class WithOptional { public WithOptional([System.Runtime.InteropServices.Optional] IClock clock) { } }
            public sealed class Unreferenced { [System.Diagnostics.CodeAnalysis.RequiresUnreferencedCode("Reflects")] public Unreferenced() { } }
            public partial class PartialService { }
            public sealed class InExpression { }
            public sealed class Generic<T> { }
            public sealed class ByFactory { }

            public static class Outer
            {
                private sealed class Hidden { }

                public static void Register(IServiceCollection services) => services.AddScoped<Hidden>();
            }

            public static class SkippedRegistrations
            {
                public static void Register(IServiceCollection services)
                {
                    services.AddSingleton<IClock, Clock>();
                    services.AddScoped<TwoConstructors>();
                    services.AddScoped<Marked>();
                    services.AddScoped<NoPublicConstructor>();
                    services.AddScoped<Abstract>();
                    services.AddScoped<WithServiceKey>();
                    services.AddScoped<WithRef>();
                    services.AddScoped<WithRequired>();
                    services.AddScoped<WithOptional>();
                    services.AddScoped<Unreferenced>();
                    services.AddScoped<PartialService>();
                    services.AddKeyedScoped<Clock>("key");
                    services.TryAddEnumerable(ServiceDescriptor.Scoped<IClock, Clock>());
                    services.AddScoped<ByFactory>(sp => new ByFactory());
                    services.AddSingleton(new Clock());
                    Add<Generic<int>>(services);
                    Outer.Register(services);
                    System.Linq.Expressions.Expression<Func<IServiceCollection, IServiceCollection>> expression = s => s.AddScoped<InExpression>();
                    expression.Compile()(services);
                }

                private static void Add<T>(IServiceCollection services) where T : class => services.AddScoped<T>();
            }
        }
        """;

    [TestMethod]
    public void Registrations_the_container_could_build_differently_are_left_alone()
    {
        var run = Run(Services, Skipped).AssertSucceeded();
        var services = Register(run.Load(), "TestApp.SkippedRegistrations");

        foreach (var descriptor in services.Skip(1).Where(d => d.ServiceType.Name != "ByFactory" && (d.IsKeyedService || d.ImplementationInstance is null)))
        {
            Assert.IsNotNull(descriptor.IsKeyedService ? descriptor.KeyedImplementationType : descriptor.ImplementationType, descriptor.ToString());
        }

        Assert.IsNotNull(services[0].ImplementationFactory, "The plain registration next to them is intercepted.");
        Assert.HasCount(1, run.Source("ServiceFactories").Split("InterceptsLocation(").Skip(1).ToArray());
    }

    [TestMethod]
    public void AutoInject_class_is_built_with_the_constructor_AutoInject_writes()
    {
        var run = GeneratorTestHarness.Run([new AutoInjectSourceGenerator(), new ServiceFactorySourceGenerator()], [Usings, Services, """
            namespace Microsoft.Extensions.DependencyInjection
            {
                [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
                public sealed class AutoInjectAttribute : Attribute { }
            }

            namespace TestApp
            {
                public partial class Greeter
                {
                    [AutoInject] private IClock clock = default!;
                    [AutoInject] private ILog log = default!;
                    [AutoInject] private IMissing? missing;

                    public string Describe() => $"{clock.GetType().Name},{log.GetType().Name},{missing is null}";
                }

                public partial class LoudGreeter : Greeter { }

                public static class AutoInjectRegistrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddSingleton<IClock, Clock>();
                        services.AddScoped<ILog, Log>();
                        services.AddScoped<Greeter>();
                        services.AddScoped<LoudGreeter>();
                    }
                }
            }
            """]).AssertSucceeded();

        var services = Register(run.Load(), "TestApp.AutoInjectRegistrations");
        Assert.IsTrue(services.All(d => d.ImplementationFactory is not null));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        foreach (var name in new[] { "Greeter", "LoudGreeter" })
        {
            var greeter = scope.ServiceProvider.GetRequiredService(services.First(d => d.ServiceType.Name == name).ServiceType);
            Assert.AreEqual("Clock,Log,True", greeter.GetType().GetMethod("Describe")!.Invoke(greeter, null));
        }
    }

    [TestMethod]
    public void Nothing_is_written_when_the_project_has_not_turned_interceptors_on()
    {
        var run = GeneratorTestHarness.Run([new ServiceFactorySourceGenerator()], [Usings, Services, Registrations], parseOptions: GeneratorTestHarness.ParseOptionsWithoutInterceptors).AssertSucceeded();

        Assert.IsEmpty(run.GeneratedSources);
    }

    [TestMethod]
    public void Project_without_registrations_builds_and_gets_nothing()
    {
        var run = Run(Services).AssertSucceeded();

        Assert.IsEmpty(run.GeneratedSources);
    }

    [TestMethod]
    public void Unrelated_edit_keeps_the_generated_output_cached()
    {
        var first = Run(Services, Registrations).AssertSucceeded();

        var second = first.RunAgain(first.OutputCompilation.RemoveSyntaxTrees(first.GeneratedSources.Select(s => s.SyntaxTree))
            .AddSyntaxTrees(GeneratorTestHarness.ParseSource("namespace TestApp { public class Unrelated { } }", "Unrelated.cs")));

        var reasons = second.Result.TrackedOutputSteps.SelectMany(step => step.Value).SelectMany(step => step.Outputs).Select(output => output.Reason).ToArray();
        Assert.IsNotEmpty(reasons);
        Assert.IsTrue(reasons.All(reason => reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged), string.Join(", ", reasons));
    }

    [TestMethod]
    public void Registrations_stay_by_type_where_the_container_compiles_its_services()
    {
        var generated = Register(Run(Services, Registrations).AssertSucceeded().Load(), reflectionEngine: false);
        var reflected = Register(LoadWithoutGenerator(Services, Registrations), reflectionEngine: false);

        Assert.IsTrue(generated.All(d => d.ImplementationFactory is null), "Nothing is turned into a factory where it brings nothing.");
        Assert.AreEqual(string.Join(Environment.NewLine, reflected.Select(d => d.ToString())), string.Join(Environment.NewLine, generated.Select(d => d.ToString())));
    }

    [TestMethod]
    public void Registrations_stay_by_type_where_ValidateOnBuild_and_ValidateScopes_can_see_them()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public interface IAbsent { }
                public sealed class NeedsAbsent(IAbsent absent) { }
                public sealed class Scoped { }
                public sealed class Captive(Scoped scoped) { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<NeedsAbsent>();
                        services.AddScoped<Scoped>();
                        services.AddSingleton<Captive>();
                    }
                }
            }
            """;

        var services = Register(Run(source).AssertSucceeded().Load(), reflectionEngine: false);

        var exception = Assert.ThrowsExactly<AggregateException>(() => services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }));
        Assert.HasCount(2, exception.InnerExceptions);
    }

    [TestMethod]
    [DataRow("AddSingleton")]
    [DataRow("AddScoped")]
    [DataRow("AddTransient")]
    [DataRow("TryAddScoped")]
    public void Circular_dependency_throws_the_containers_exception_instead_of_recursing(string method)
    {
        var source = $$"""
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public interface IA { }
                public sealed class A(IB b) : IA { }
                public interface IB { }
                public sealed class B(IA a) : IB { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.{{method}}<IA, A>();
                        services.{{method}}<IB, B>();
                    }
                }
            }
            """;

        string Resolve(Assembly assembly)
        {
            var services = Register(assembly);
            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();

            var resolution = Task.Run(() =>
            {
                try
                {
                    scope.ServiceProvider.GetRequiredService(assembly.GetType("TestApp.IA")!);
                    return "resolved";
                }
                catch (InvalidOperationException exception)
                {
                    return exception.Message.Split(Environment.NewLine)[0];
                }
            });

            Assert.IsTrue(resolution.Wait(TimeSpan.FromSeconds(30)), "The resolution never ended.");
            return resolution.Result;
        }

        var generated = Run(source).AssertSucceeded();
        Assert.IsTrue(Register(generated.Load()).All(d => d.ImplementationFactory is not null));

        Assert.AreEqual("A circular dependency was detected for the service of type 'TestApp.IA'.", Resolve(generated.Load()));
        Assert.AreEqual(Resolve(LoadWithoutGenerator(source)), Resolve(generated.Load()));
    }

    [TestMethod]
    public void Circular_dependency_message_names_the_cycle()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public sealed class A(B b) { }
                public sealed class B(C c) { }
                public sealed class C(A a) { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<A>();
                        services.AddScoped<B>();
                        services.AddScoped<C>();
                    }
                }
            }
            """;

        var assembly = Run(source).AssertSucceeded().Load();
        using var provider = Register(assembly).BuildServiceProvider();
        using var scope = provider.CreateScope();

        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService(assembly.GetType("TestApp.B")!));

        Assert.AreEqual($"A circular dependency was detected for the service of type 'TestApp.B'.{Environment.NewLine}TestApp.B -> TestApp.C -> TestApp.A -> TestApp.B", exception.Message);

        // the guard unwinds with the exception: a later resolution on the same thread starts afresh
        Assert.ThrowsExactly<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService(assembly.GetType("TestApp.A")!));
    }

    [TestMethod]
    public void Circular_dependency_message_is_the_containers()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public interface IA { }
                public sealed class A(IBox<int> box) : IA { }
                public interface IBox<T> { }
                public sealed class Box(IA a) : IBox<int> { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<IA, A>();
                        services.AddScoped<IBox<int>, Box>();
                    }
                }
            }
            """;

        string Resolve(Assembly assembly)
        {
            using var provider = Register(assembly).BuildServiceProvider();
            using var scope = provider.CreateScope();
            return Assert.ThrowsExactly<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService(assembly.GetType("TestApp.IA")!)).Message;
        }

        Assert.AreEqual(Resolve(LoadWithoutGenerator(source)), Resolve(Run(source).AssertSucceeded().Load()));
    }

    [TestMethod]
    public void Circular_dependency_message_is_the_containers_from_the_outermost_service_with_nested_generic_and_array_types()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public static class Outer
                {
                    public sealed class X(A a) { }
                    public sealed class A(IBox<int[,]> box) { }
                    public interface IBox<T> { }
                    public sealed class Box(Holder<string>.IInner inner) : IBox<int[,]> { }
                }

                public class Holder<T> { public interface IInner { } }
                public sealed class Inner(Outer.A a) : Holder<string>.IInner { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<Outer.X>();
                        services.AddScoped<Outer.A>();
                        services.AddScoped<Outer.IBox<int[,]>, Outer.Box>();
                        services.AddScoped<Holder<string>.IInner, Inner>();
                    }
                }
            }
            """;

        string Resolve(Assembly assembly)
        {
            using var provider = Register(assembly).BuildServiceProvider();
            using var scope = provider.CreateScope();
            return Assert.ThrowsExactly<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService(assembly.GetType("TestApp.Outer+X")!)).Message;
        }

        var generated = Run(source).AssertSucceeded().Load();
        Assert.IsTrue(Register(generated).All(d => d.ImplementationFactory is not null));
        Assert.AreEqual(Resolve(LoadWithoutGenerator(source)), Resolve(generated));
    }

    [TestMethod]
    public void Parameter_of_an_interface_with_static_abstract_members_is_left_alone()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public interface INamed { static abstract string Name { get; } }
                public sealed class Named : INamed { public static string Name => "n"; }
                public sealed class Consumer(INamed named) { }
                public sealed class Parser(IParsable<int> parsable) { }
                public sealed class Plain { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped(typeof(INamed), typeof(Named));
                        services.AddScoped<Consumer>();
                        services.AddScoped<Parser>();
                        services.AddScoped<Plain>();
                    }
                }
            }
            """;

        var services = Register(Run(source).AssertSucceeded().Load());

        Assert.AreEqual("Consumer, Named, Parser", string.Join(", ", services.Where(d => d.ImplementationType is not null).Select(d => d.ImplementationType!.Name).Order()));
        Assert.IsNotNull(services.Single(d => d.ServiceType.Name == "Plain").ImplementationFactory);
    }

    [TestMethod]
    public void Default_value_given_by_an_attribute_alone_is_left_to_the_container()
    {
        var source = """
            namespace TestApp
            {
                public sealed class Counted([System.Runtime.InteropServices.DefaultParameterValue(5)] int count) { public int Count => count; }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<Counted>();
                    }
                }
            }
            """;

        var assembly = Run(source).AssertSucceeded().Load();
        var services = Register(assembly);
        Assert.IsNotNull(services.Single().ImplementationType);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var counted = scope.ServiceProvider.GetRequiredService(assembly.GetType("TestApp.Counted")!);
        Assert.AreEqual(5, counted.GetType().GetProperty("Count")!.GetValue(counted));
    }

    [TestMethod]
    public void Scoped_services_of_an_enumerable_under_a_singleton_fail_with_the_containers_message()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public sealed class Scoped { }
                public sealed class Captive(IEnumerable<Scoped> scoped) { }
                public sealed class Transient(IEnumerable<Scoped> scoped) { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<Scoped>();
                        services.AddSingleton<Captive>();
                        services.AddTransient<Transient>();
                    }
                }
            }
            """;

        string Resolve(Assembly assembly, string type, bool inScope)
        {
            using var provider = Register(assembly).BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            using var scope = provider.CreateScope();
            var services = inScope ? scope.ServiceProvider : provider;
            return Assert.ThrowsExactly<InvalidOperationException>(() => services.GetRequiredService(assembly.GetType(type)!)).Message;
        }

        var generated = Run(source).AssertSucceeded().Load();

        foreach (var (type, inScope) in new[] { ("TestApp.Captive", false), ("TestApp.Captive", true), ("TestApp.Transient", false) })
        {
            Assert.AreEqual(Resolve(LoadWithoutGenerator(source), type, inScope), Resolve(generated, type, inScope), $"{type} {inScope}");
        }
    }

    [TestMethod]
    public void Scoped_service_a_constructor_body_resolves_from_the_root_fails_as_the_container_reports_it()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public interface IStamp { }
                public sealed class Stamp : IStamp { }
                public sealed class ResolvesInBody { public ResolvesInBody(IServiceProvider services) => services.GetService(typeof(IStamp)); }
                public sealed class TransientResolvesInBody { public TransientResolvesInBody(IServiceProvider services) => services.GetService(typeof(IStamp)); }
                public sealed class TakesSingleton(ResolvesInBody body) { }
                public sealed class SingletonTakesTransient(TransientResolvesInBody body) { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<IStamp, Stamp>();
                        services.AddSingleton<ResolvesInBody>();
                        services.AddTransient<TransientResolvesInBody>();
                        services.AddTransient<TakesSingleton>();
                        services.AddSingleton<SingletonTakesTransient>();
                    }
                }
            }
            """;

        string Resolve(Assembly assembly, string type, bool inScope)
        {
            using var provider = Register(assembly).BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            using var scope = provider.CreateScope();
            var services = inScope ? scope.ServiceProvider : provider;
            return Assert.ThrowsExactly<InvalidOperationException>(() => services.GetRequiredService(assembly.GetType(type)!)).Message;
        }

        var generated = Run(source).AssertSucceeded().Load();
        Assert.IsTrue(Register(generated).Where(d => d.ServiceType.Name != "IStamp").All(d => d.ImplementationFactory is not null));

        foreach (var (type, inScope) in new[] { ("TestApp.TakesSingleton", true), ("TestApp.SingletonTakesTransient", false), ("TestApp.SingletonTakesTransient", true) })
        {
            Assert.AreEqual(Resolve(LoadWithoutGenerator(source), type, inScope), Resolve(generated, type, inScope), $"{type} {inScope}");
        }
    }

    [TestMethod]
    public void Service_a_constructor_body_resolves_again_is_no_cycle()
    {
        var source = """
            namespace TestApp
            {
                public sealed class A(B b) { public string Name => b.Name; }

                public sealed class B
                {
                    private static int depth;

                    public B(IServiceProvider services)
                    {
                        if (depth > 0)
                        {
                            Name = "inner";
                            return;
                        }

                        depth++;
                        try
                        {
                            // the service whose argument this is, built again while this one is built: the container
                            // calls the constructor once its arguments are resolved, and sees no cycle in what it does
                            Name = "outer>" + ((A)services.GetRequiredService(typeof(A))).Name;
                        }
                        finally
                        {
                            depth--;
                        }
                    }

                    public string Name { get; }
                }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddTransient<A>();
                        services.AddTransient<B>();
                    }
                }
            }
            """;

        string Resolve(Assembly assembly)
        {
            using var provider = Register(assembly).BuildServiceProvider();
            using var scope = provider.CreateScope();
            var a = scope.ServiceProvider.GetRequiredService(assembly.GetType("TestApp.A")!);
            return (string)a.GetType().GetProperty("Name")!.GetValue(a)!;
        }

        var generated = Run(source).AssertSucceeded().Load();
        Assert.IsTrue(Register(generated).All(d => d.ImplementationFactory is not null));

        Assert.AreEqual("outer>inner", Resolve(generated));
        Assert.AreEqual(Resolve(LoadWithoutGenerator(source)), Resolve(generated));
    }

    [TestMethod]
    public void Scoped_service_a_factory_resolves_again_in_a_scope_of_its_own_is_no_cycle()
    {
        var source = """
            namespace TestApp
            {
                public sealed class A(X x) { public string Name => x.Name; }

                public sealed class X(string name)
                {
                    private static int depth;

                    public string Name => name;

                    public static X Create(IServiceProvider services)
                    {
                        if (depth > 0) return new X("inner");

                        depth++;
                        try
                        {
                            // a factory of the application's that builds the service being built again, in a scope it opens
                            using var scope = ((IServiceScopeFactory)services.GetRequiredService(typeof(IServiceScopeFactory))).CreateScope();
                            return new X("outer>" + ((A)scope.ServiceProvider.GetRequiredService(typeof(A))).Name);
                        }
                        finally
                        {
                            depth--;
                        }
                    }
                }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<A>();
                        services.AddScoped(X.Create);
                    }
                }
            }
            """;

        string Resolve(Assembly assembly)
        {
            using var provider = Register(assembly).BuildServiceProvider();
            using var scope = provider.CreateScope();
            var a = scope.ServiceProvider.GetRequiredService(assembly.GetType("TestApp.A")!);
            return (string)a.GetType().GetProperty("Name")!.GetValue(a)!;
        }

        var generated = Run(source).AssertSucceeded().Load();
        Assert.IsNotNull(Register(generated).Single(d => d.ServiceType.Name == "A").ImplementationFactory);

        // twice: a failed attempt would leave nothing behind to make the second one pass
        Assert.AreEqual("outer>inner", Resolve(generated));
        Assert.AreEqual("outer>inner", Resolve(generated));
        Assert.AreEqual(Resolve(LoadWithoutGenerator(source)), Resolve(generated));
    }

    [TestMethod]
    public void Service_resolved_again_from_another_container_is_no_cycle()
    {
        var source = """
            namespace TestApp
            {
                public sealed class Marker { }
                public sealed class Host(Builder builder) { public string Name => builder.Name; }

                public sealed class Builder
                {
                    public Builder(IServiceProvider services)
                    {
                        if (services.GetService(typeof(Marker)) is not null)
                        {
                            Name = "inner";
                            return;
                        }

                        // a container of its own, which builds the same service the outer one is building
                        var inner = new ServiceCollection();
                        inner.AddSingleton(new Marker());
                        Registrations.Register(inner);
                        using var provider = inner.BuildServiceProvider();
                        Name = "outer>" + ((Host)provider.GetRequiredService(typeof(Host))).Name;
                    }

                    public string Name { get; }
                }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddTransient<Host>();
                        services.AddTransient<Builder>();
                    }
                }
            }
            """;

        var assembly = Run(source).AssertSucceeded().Load();
        var hostType = assembly.GetType("TestApp.Host")!;

        // the inner container registers while the outer one resolves: both through the factories
        AppContext.SetSwitch(DisableDynamicEngine, true);
        try
        {
            var services = new ServiceCollection();
            assembly.GetType("TestApp.Registrations")!.GetMethod("Register")!.Invoke(null, [services]);
            Assert.IsTrue(services.All(d => d.ImplementationFactory is not null));

            using var provider = services.BuildServiceProvider();
            var host = provider.GetRequiredService(hostType);
            Assert.AreEqual("outer>inner", hostType.GetProperty("Name")!.GetValue(host));
        }
        finally
        {
            AppContext.SetSwitch(DisableDynamicEngine, false);
        }
    }

    [TestMethod]
    public void Native_integer_parameter_with_a_default_value_is_left_to_the_container()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public sealed class Native(nint handle = 5) { }
                public sealed class NativeUnsigned(nuint handle = default) { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<Native>();
                        services.AddScoped<NativeUnsigned>();
                    }
                }
            }
            """;

        Assert.IsTrue(Register(Run(source).AssertSucceeded().Load()).All(d => d.ImplementationType is not null));
    }

    [TestMethod]
    public void Decorator_that_takes_another_registration_of_its_own_service_is_no_cycle()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public interface IHandler { string Describe(); }
                public sealed class Outer(IHandler next) : IHandler { public string Describe() => "Outer>" + next.Describe(); }
                public sealed class Inner(IServiceProvider services) : IHandler { public string Describe() => "Inner"; }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddTransient<IHandler, Outer>();
                        services.AddTransient<IHandler, Inner>();
                    }
                }
            }
            """;

        string Resolve(Assembly assembly)
        {
            using var provider = Register(assembly).BuildServiceProvider();
            var handlerType = assembly.GetType("TestApp.IHandler")!;
            var describe = handlerType.GetMethod("Describe")!;
            var single = provider.GetRequiredService(handlerType);
            var all = ((System.Collections.IEnumerable)provider.GetRequiredService(typeof(IEnumerable<>).MakeGenericType(handlerType))).Cast<object>();
            return $"{describe.Invoke(single, null)}|{string.Join(",", all.Select(h => describe.Invoke(h, null)))}";
        }

        var generated = Run(source).AssertSucceeded();
        Assert.AreEqual("Inner|Outer>Inner,Inner", Resolve(generated.Load()));
        Assert.AreEqual(Resolve(LoadWithoutGenerator(source)), Resolve(generated.Load()));
    }

    [TestMethod]
    public void Scoped_service_under_a_singleton_or_from_the_root_fails_with_the_containers_message()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public sealed class Scoped { }
                public sealed class Transient(Scoped scoped) { }
                public sealed class Captive(Scoped scoped) { }
                public sealed class CaptiveThroughTransient(Transient transient) { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<Scoped>();
                        services.AddTransient<Transient>();
                        services.AddSingleton<Captive>();
                        services.TryAddSingleton<CaptiveThroughTransient>();
                    }
                }
            }
            """;

        string Resolve(Assembly assembly, string type)
        {
            using var provider = Register(assembly).BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            return Assert.ThrowsExactly<InvalidOperationException>(() => provider.GetRequiredService(assembly.GetType(type)!)).Message;
        }

        var generated = Run(source).AssertSucceeded();
        Assert.IsTrue(Register(generated.Load()).Where(d => d.ServiceType.Name != "Scoped").All(d => d.ImplementationFactory is not null));

        foreach (var type in new[] { "TestApp.Captive", "TestApp.CaptiveThroughTransient", "TestApp.Transient" })
        {
            Assert.AreEqual(Resolve(LoadWithoutGenerator(source), type), Resolve(generated.Load(), type), type);
        }

        // in a scope a transient takes the scope's service, as it does by type
        var assembly = generated.Load();
        using var inScope = Register(assembly).BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = inScope.CreateScope();
        Assert.IsNotNull(scope.ServiceProvider.GetRequiredService(assembly.GetType("TestApp.Transient")!));
    }

    [TestMethod]
    public void Constructor_body_that_resolves_its_own_service_is_no_cycle()
    {
        var source = """
            namespace TestApp
            {
                public sealed class Leaf { }

                public sealed class Node
                {
                    private static int depth;

                    public Node(IServiceProvider services, Leaf leaf)
                    {
                        // what the constructor's body resolves is its own business, as when the container calls it
                        if (depth++ < 1) Child = services.GetService<Node>();
                    }

                    public Node? Child { get; }
                }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddTransient<Leaf>();
                        services.AddTransient<Node>();
                    }
                }
            }
            """;

        string Resolve(Assembly assembly)
        {
            using var provider = Register(assembly).BuildServiceProvider();
            var node = provider.GetRequiredService(assembly.GetType("TestApp.Node")!);
            return node.GetType().GetProperty("Child")!.GetValue(node) is null ? "no child" : "child";
        }

        var generated = Run(source).AssertSucceeded();
        Assert.IsTrue(Register(generated.Load()).All(d => d.ImplementationFactory is not null));
        Assert.AreEqual(Resolve(LoadWithoutGenerator(source)), Resolve(generated.Load()));
        Assert.AreEqual("child", Resolve(generated.Load()));
    }

    [TestMethod]
    public void Same_service_resolved_twice_on_one_thread_is_no_cycle()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public sealed class Leaf { }
                public sealed class Left(Leaf leaf) { }
                public sealed class Right(Leaf leaf) { }
                public sealed class Root(Left left, Right right, IEnumerable<Leaf> leaves) { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddTransient<Leaf>();
                        services.AddTransient<Left>();
                        services.AddTransient<Right>();
                        services.AddTransient<Root>();
                    }
                }
            }
            """;

        var assembly = Run(source).AssertSucceeded().Load();
        using var provider = Register(assembly).BuildServiceProvider();

        Assert.IsNotNull(provider.GetRequiredService(assembly.GetType("TestApp.Root")!));
        Assert.IsNotNull(provider.GetRequiredService(assembly.GetType("TestApp.Root")!));
    }

    [TestMethod]
    public void Missing_dependency_fails_with_the_containers_message()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public interface IAbsent { }
                public sealed class NeedsAbsent(IAbsent absent) { }
                public sealed class NeedsAbsentKeyed([FromKeyedServices("k")] IAbsent absent) { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<NeedsAbsent>();
                        services.AddScoped<NeedsAbsentKeyed>();
                    }
                }
            }
            """;

        string Resolve(Assembly assembly, string type)
        {
            using var provider = Register(assembly).BuildServiceProvider();
            using var scope = provider.CreateScope();
            return Assert.ThrowsExactly<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService(assembly.GetType(type)!)).Message;
        }

        var generated = Run(source).AssertSucceeded().Load();
        var reflected = LoadWithoutGenerator(source);

        foreach (var type in new[] { "TestApp.NeedsAbsent", "TestApp.NeedsAbsentKeyed" })
        {
            Assert.AreEqual(Resolve(reflected, type), Resolve(generated, type), type);
        }
    }

    [TestMethod]
    public void Keyed_parameter_of_a_service_the_container_provides_itself_leaves_the_registration_to_the_container()
    {
        // Before version 11, IServiceProviderIsKeyedService says these are registered under any key, though nothing is and
        // the container refuses the parameter: a factory would take that for a registered factory that returned null and
        // pass null on. This runtime's container answers right, so what is checked is that no factory is written for them.
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public sealed class NeedsKeyedProvider([FromKeyedServices("k")] IServiceProvider services) { }
                public sealed class NeedsKeyedScopeFactory([FromKeyedServices("k")] IServiceScopeFactory? scopes = null) { }
                public sealed class NeedsKeyedIsService([FromKeyedServices("k")] IServiceProviderIsService isService) { }
                public sealed class NeedsKeyedIsKeyedService([FromKeyedServices("k")] IServiceProviderIsKeyedService isKeyedService) { }

                // the same services without a key, and a keyed one the container doesn't provide itself, still get factories
                public sealed class NeedsProvider(IServiceProvider services, IServiceScopeFactory scopes) { }
                public sealed class NeedsKeyedProviderOfItsOwn([FromKeyedServices("k")] IKeyedServiceProvider services) { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<NeedsKeyedProvider>();
                        services.AddScoped<NeedsKeyedScopeFactory>();
                        services.AddScoped<NeedsKeyedIsService>();
                        services.AddScoped<NeedsKeyedIsKeyedService>();
                        services.AddScoped<NeedsProvider>();
                        services.AddScoped<NeedsKeyedProviderOfItsOwn>();
                    }
                }
            }
            """;

        string Resolve(Assembly assembly, string type)
        {
            using var provider = Register(assembly).BuildServiceProvider();
            using var scope = provider.CreateScope();
            try
            {
                return scope.ServiceProvider.GetRequiredService(assembly.GetType(type)!).GetType().Name;
            }
            catch (InvalidOperationException e)
            {
                return e.Message;
            }
        }

        var generated = Run(source).AssertSucceeded().Load();
        var registrations = Register(generated);

        foreach (var name in new[] { "NeedsKeyedProvider", "NeedsKeyedScopeFactory", "NeedsKeyedIsService", "NeedsKeyedIsKeyedService" })
        {
            Assert.IsNull(registrations.Single(d => d.ServiceType.Name == name).ImplementationFactory, name);
        }

        foreach (var name in new[] { "NeedsProvider", "NeedsKeyedProviderOfItsOwn" })
        {
            Assert.IsNotNull(registrations.Single(d => d.ServiceType.Name == name).ImplementationFactory, name);
        }

        var reflected = LoadWithoutGenerator(source);
        foreach (var name in new[] { "NeedsKeyedProvider", "NeedsKeyedScopeFactory", "NeedsKeyedIsService", "NeedsKeyedIsKeyedService", "NeedsProvider", "NeedsKeyedProviderOfItsOwn" })
        {
            Assert.AreEqual(Resolve(reflected, $"TestApp.{name}"), Resolve(generated, $"TestApp.{name}"), name);
        }
    }

    [TestMethod]
    public void Service_registered_with_a_factory_that_returns_null_reaches_the_constructor_as_null()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public interface IDep { }
                public interface IOther { }
                public sealed class Other : IOther { }
                public struct Counter { public int Value; }

                public sealed class Consumer(IDep required, IOther? optional = null, [FromKeyedServices("k")] IDep? keyed = null,
                    [FromKeyedServices("k")] IDep keyedRequired = null!, string name = "fallback", Counter counter = default)
                {
                    public string Describe() => $"{required is null},{optional is null},{keyed is null},{keyedRequired is null},{name ?? "null"},{counter.Value}";
                }

                public sealed class RequiredKeyed([FromKeyedServices("k")] IDep dep, Counter counter)
                {
                    public string Describe() => $"{dep is null},{counter.Value}";
                }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<IDep>(_ => null!);
                        services.AddScoped<IOther>(_ => null!);
                        services.AddKeyedScoped<IDep>("k", (_, _) => null!);
                        services.AddScoped<string>(_ => null!);
                        services.AddScoped(typeof(Counter), _ => null!);
                        services.AddScoped<Consumer>();
                        services.AddScoped<RequiredKeyed>();
                    }
                }
            }
            """;

        string Describe(Assembly assembly, string type)
        {
            using var provider = Register(assembly).BuildServiceProvider();
            using var scope = provider.CreateScope();
            var consumer = scope.ServiceProvider.GetRequiredService(assembly.GetType(type)!);
            return (string)consumer.GetType().GetMethod("Describe")!.Invoke(consumer, null)!;
        }

        var generated = Run(source).AssertSucceeded();
        Assert.IsTrue(Register(generated.Load()).Where(d => d.ServiceType.Name is "Consumer" or "RequiredKeyed").All(d => d.ImplementationFactory is not null));

        foreach (var type in new[] { "TestApp.Consumer", "TestApp.RequiredKeyed" })
        {
            Assert.AreEqual(Describe(LoadWithoutGenerator(source), type), Describe(generated.Load(), type), type);
        }
    }

    [TestMethod]
    public void Open_generic_service_whose_closed_form_breaks_a_constraint_fails_as_the_container_does_and_is_never_handed_as_null()
    {
        // IServiceProviderIsService says yes for IRepo<int> as IRepo<> is registered, though Repo<int> cannot be made;
        // the container's GetService throws for it rather than returning null, so a factory never takes it for a
        // registration whose factory returned null
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public interface IRepo<T> { }
                public sealed class Repo<T> : IRepo<T> where T : class { }

                public sealed class Consumer(IRepo<int> repo)
                {
                    public string Describe() => $"{repo is null}";
                }

                public sealed class KeyedConsumer([FromKeyedServices("k")] IRepo<int> repo)
                {
                    public string Describe() => $"{repo is null}";
                }

                public sealed class OptionalConsumer(IRepo<int>? repo = null)
                {
                    public string Describe() => $"{repo is null}";
                }

                public sealed class DefaultedConsumer(IRepo<int>? repo = null, Counter counter = default, IRepo<long>? other = null, string name = "fallback")
                {
                    public string Describe() => $"{repo is null},{counter.Value},{other is null},{name}";
                }

                public sealed class OptionalKeyedConsumer([FromKeyedServices("k")] IRepo<int>? repo = null)
                {
                    public string Describe() => $"{repo is null}";
                }

                public struct Counter { public int Value; }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped(typeof(IRepo<>), typeof(Repo<>));
                        services.AddKeyedScoped(typeof(IRepo<>), "k", typeof(Repo<>));
                        services.AddScoped<Consumer>();
                        services.AddScoped<KeyedConsumer>();
                        services.AddScoped<OptionalConsumer>();
                        services.AddScoped<DefaultedConsumer>();
                        services.AddScoped<OptionalKeyedConsumer>();
                    }
                }
            }
            """;

        string Resolve(Assembly assembly, string type)
        {
            using var provider = Register(assembly).BuildServiceProvider();
            using var scope = provider.CreateScope();
            try
            {
                var consumer = scope.ServiceProvider.GetRequiredService(assembly.GetType(type)!);
                return (string)consumer.GetType().GetMethod("Describe")!.Invoke(consumer, null)!;
            }
            catch (Exception exception)
            {
                return $"{exception.GetType().Name}: {exception.Message}";
            }
        }

        var generated = Run(source).AssertSucceeded();
        Assert.IsTrue(Register(generated.Load()).Where(d => d.ServiceType.Name.EndsWith("Consumer", StringComparison.Ordinal)).All(d => d.ImplementationFactory is not null));

        foreach (var type in new[] { "TestApp.Consumer", "TestApp.KeyedConsumer", "TestApp.OptionalConsumer", "TestApp.DefaultedConsumer", "TestApp.OptionalKeyedConsumer" })
        {
            var reflected = Resolve(LoadWithoutGenerator(source), type);
            StringAssert.StartsWith(reflected, nameof(ArgumentException), type);
            Assert.AreEqual(reflected, Resolve(generated.Load(), type), type);
        }
    }

    [TestMethod]
    public void Type_nested_in_an_open_generic_type_is_left_alone_and_a_closed_one_is_intercepted()
    {
        var source = """
            #pragma warning disable CS9113 // a constructor here only says what it takes
            namespace TestApp
            {
                public class Owner<T>
                {
                    public sealed class Service { }

                    public static void RegisterOwn(IServiceCollection services) => services.AddScoped<Service>();
                }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        Owner<int>.RegisterOwn(services);
                        services.AddSingleton<Owner<string>.Service>();
                    }
                }
            }
            """;

        var run = Run(source).AssertSucceeded();
        var services = Register(run.Load());

        Assert.IsNotNull(services.Single(d => d.Lifetime == ServiceLifetime.Scoped).ImplementationType);
        Assert.IsNotNull(services.Single(d => d.Lifetime == ServiceLifetime.Singleton).ImplementationFactory);
    }

    [TestMethod]
    public void Obsolete_with_a_diagnostic_id_of_its_own_is_left_alone()
    {
        var source = """
            #pragma warning disable CS9113, LIB001, LIB002 // the project silences them where it uses them; generated code must not bring them back
            namespace TestApp
            {
                public sealed class OldConstructor
                {
                    [Obsolete("Use another", DiagnosticId = "LIB001")]
                    public OldConstructor() { }
                }

                [Obsolete("Use another", DiagnosticId = "LIB002")]
                public sealed class OldType { }

                public interface IOld { }

                public sealed class TakesOld(OldType old) { }

                public static class Registrations
                {
                    public static void Register(IServiceCollection services)
                    {
                        services.AddScoped<OldConstructor>();
                        services.AddScoped<OldType>();
                        services.AddScoped<TakesOld>();
                    }
                }
            }
            """;

        var run = Run(source).AssertSucceeded();

        Assert.IsEmpty(run.GeneratedSources, run.AllSources);
    }

    [TestMethod]
    public void BitServiceFactories_false_turns_the_generator_off()
    {
        foreach (var value in new[] { "false", "False", " false " })
        {
            var run = GeneratorTestHarness.Run([new ServiceFactorySourceGenerator()], [Usings, Services, Registrations],
                globalOptions: new Dictionary<string, string> { ["build_property.BitServiceFactories"] = value }).AssertSucceeded();

            Assert.IsEmpty(run.GeneratedSources, value);
        }

        var on = GeneratorTestHarness.Run([new ServiceFactorySourceGenerator()], [Usings, Services, Registrations],
            globalOptions: new Dictionary<string, string> { ["build_property.BitServiceFactories"] = "true" }).AssertSucceeded();

        Assert.IsNotEmpty(on.GeneratedSources);
    }

    [TestMethod]
    public void Adding_a_registration_keeps_the_names_of_the_others()
    {
        static string[] Names(GeneratorRun run) => [.. System.Text.RegularExpressions.Regex.Matches(run.Source("ServiceFactories"), @"(?:public static \S+|private static \S+) ((?:Add|TryAdd|Create)\w+)\(")
            .Select(m => m.Groups[1].Value)];

        var before = Names(Run(Services, Registrations).AssertSucceeded());
        var after = Names(Run(Services, Registrations, """
            namespace TestApp
            {
                public sealed class Added { }
                public static class More { public static void Register(IServiceCollection services) => services.AddScoped<Added>(); }
            }
            """).AssertSucceeded());

        Assert.IsNotEmpty(before);
        CollectionAssert.IsSubsetOf(before, after);
        Assert.HasCount(before.Length + 2, after);
    }

    private static string DescribeDescriptor(ServiceDescriptor descriptor)
    {
        var implementationType = descriptor.IsKeyedService
            ? descriptor.KeyedImplementationType ?? descriptor.KeyedImplementationFactory?.GetType().GenericTypeArguments[^1]
            : descriptor.ImplementationType ?? descriptor.ImplementationInstance?.GetType() ?? descriptor.ImplementationFactory?.GetType().GenericTypeArguments[^1];

        return $"{descriptor.ServiceType.FullName} {descriptor.Lifetime} key:{descriptor.ServiceKey} implementation:{implementationType?.FullName}";
    }

    private static string DescribeResolution(ServiceProvider provider, Type serviceType)
    {
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        var a = first.ServiceProvider.GetService(serviceType);
        var b = first.ServiceProvider.GetService(serviceType);
        var c = second.ServiceProvider.GetService(serviceType);

        return $"{Describe(a, depth: 0)} sameInScope:{ReferenceEquals(a, b)} sameAcrossScopes:{ReferenceEquals(a, c)}";
    }

    private static string Describe(object? value, int depth)
    {
        return value switch
        {
            null => "null",
            string or ValueType => value.ToString()!,
            IEnumerable items => $"[{string.Join(",", items.Cast<object>().Select(i => Describe(i, depth + 1)))}]",
            _ when depth > 1 => value.GetType().Name,
            _ => $"{value.GetType().Name}{{{string.Join(",", value.GetType().GetProperties().Select(p => $"{p.Name}={Describe(p.GetValue(value), depth + 1)}"))}}}"
        };
    }

    private static string Properties(object value)
    {
        return string.Join(",", value.GetType().GetProperties().Select(p => p.GetValue(value) switch
        {
            null => $"{p.Name}=",
            IFormattable formattable => $"{p.Name}={formattable.ToString(null, System.Globalization.CultureInfo.InvariantCulture)}",
            string or bool => $"{p.Name}={p.GetValue(value)}",
            var other => $"{p.Name}={other.GetType().Name}"
        }));
    }
}
