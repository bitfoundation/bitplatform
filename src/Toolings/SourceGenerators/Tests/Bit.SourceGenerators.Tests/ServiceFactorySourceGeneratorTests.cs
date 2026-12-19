using System.Collections;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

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

    private static ServiceCollection Register(Assembly assembly, string typeName = "TestApp.Registrations")
    {
        var services = new ServiceCollection();
        assembly.GetType(typeName, throwOnError: true)!.GetMethod("Register")!.Invoke(null, [services]);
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
