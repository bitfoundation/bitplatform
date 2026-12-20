using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.SourceGenerators.Tests;

/// <summary>
/// The package runs every generator in any project that references it: one that lacks what a generator looks for
/// (IAppController, AutoInjectAttribute, ASP.NET Core) builds as it did without the package.
/// </summary>
[TestClass]
public class GeneratorSafetyTests
{
    private static IIncrementalGenerator[] AllGenerators =>
    [
        new AutoInjectSourceGenerator(),
        new BlazorSetParametersSourceGenerator(),
        new HttpClientProxySourceGenerator(),
        new ServiceFactorySourceGenerator()
    ];

    private const string Library = """
        using System;
        using System.Collections.Generic;

        namespace Library
        {
            public interface IRepository<T> : IDisposable { T? Find(int id); }

            public abstract class EntityBase { public int Id { get; set; } }

            public partial class Customer : EntityBase, IComparable<Customer>
            {
                public string? Name { get; set; }
                public int CompareTo(Customer? other) => Id.CompareTo(other?.Id);
            }

            public partial record Order(int Id, IReadOnlyList<Customer> Customers);

            public sealed class ParameterAttribute : Attribute { }

            public partial class Settings
            {
                [Parameter] public string? Title { get; set; }
            }
        }
        """;

    [TestMethod]
    public void Library_without_aspnetcore_builds_and_gets_nothing()
    {
        var run = GeneratorTestHarness.Run(AllGenerators, [Library], aspNetCore: false).AssertSucceeded();

        Assert.IsEmpty(run.GeneratedSources);
    }

    [TestMethod]
    public void Aspnetcore_project_without_controllers_injection_or_components_builds_and_gets_nothing()
    {
        var run = GeneratorTestHarness.Run(AllGenerators, [Library, """
            using Microsoft.AspNetCore.Components;
            using Microsoft.Extensions.DependencyInjection;

            namespace App
            {
                public interface IAppService { }

                public interface IOrdersService : IAppService { }

                // a [Parameter] on a class that isn't a component
                public partial class Filter
                {
                    [Parameter] public string? Text { get; set; }
                    [CascadingParameter] public string? Theme { get; set; }
                }

                public partial class AdvancedFilter : Filter
                {
                    [Parameter] public int Depth { get; set; }
                }

                public static class Setup
                {
                    public static void Configure(IServiceCollection services)
                    {
                        services.AddRouting();
                    }
                }
            }
            """]).AssertSucceeded();

        Assert.IsEmpty(run.GeneratedSources);
    }
}
