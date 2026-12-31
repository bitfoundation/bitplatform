using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components;

/// <summary>
/// What every params class owes its component, whatever the two carry: a name of its own, every parameter that is not
/// one instance's own business and none that is, every property reaching the component, the component's own values
/// winning over them, and all of them leaving with the cascade.
/// </summary>
/// <remarks>
/// A params class differs from the next one only in what it carries, so these run against each of them rather than being
/// copied beside each. What a cascaded value does to what the component shows is each component's own test.
/// </remarks>
public abstract class BitParamsTestsBase<TComponent, TParams> : BunitTestContext
    where TComponent : BitComponentBase, new()
    where TParams : class, IBitComponentParams, new()
{
    private static readonly string[] _merged = ["Classes", "Styles"];

    /// <summary>The parameters the component declares that stay on each instance, and so are not on the params object.</summary>
    protected abstract string[] NotCascaded { get; }

    /// <summary>What an instance is given in markup in these tests: its data, never a parameter the params object carries.</summary>
    protected virtual Dictionary<string, object> Own => [];

    private static IEnumerable<PropertyInfo> Carried
        => typeof(TParams).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Where(p => p.CanWrite);

    private static object? ValueOf(TComponent component, string name) => typeof(TComponent).GetProperty(name)!.GetValue(component);

    protected static TComponent Instance(IRenderedComponent<IComponent> component) => component.FindComponent<TComponent>().Instance;

    /// <summary>The component under a cascade of <paramref name="cascaded"/>, with its own data and what is set on it.</summary>
    protected IRenderedComponent<BitParams> RenderCascaded(IBitComponentParams cascaded, Dictionary<string, object?>? set = null)
        => RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { cascaded });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<TComponent>(0);
                builder.AddMultipleAttributes(1, Own!);
                builder.AddMultipleAttributes(2, set!);
                builder.CloseComponent();
            });
        });



    [TestMethod]
    public void TheParamsShouldBeNamedAfterTheComponent()
    {
        var name = typeof(TComponent).Name.Split('`')[0];

        Assert.AreEqual($"BitParams.{name}", new TParams().Name);
        Assert.AreEqual($"{name}Params", typeof(TParams).Name);
    }

    [TestMethod]
    public void TheParamsShouldCarryEveryParameterButTheOnesOfOneInstance()
    {
        var declared = typeof(TComponent).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                                         .Where(p => p.IsDefined(typeof(ParameterAttribute), true))
                                         .Select(p => p.Name).ToList();
        var carried = Carried.Select(p => p.Name).ToHashSet();

        CollectionAssert.AreEquivalent(declared.Except(carried).ToList(), NotCascaded,
            $"A parameter of {typeof(TComponent).Name} is either on {typeof(TParams).Name} or listed as one that stays on the instance.");
    }

    [TestMethod]
    public void EveryPropertyOfTheParamsShouldReachTheComponent()
    {
        var (cascaded, values) = Samples();

        var component = Instance(RenderCascaded(cascaded));

        foreach (var (name, value) in values)
        {
            Assert.AreEqual(value, ValueOf(component, name), $"{name} is not applied by the cascade.");
        }
    }

    [TestMethod]
    public void AValueSetOnTheComponentShouldWinOverTheCascadedOne()
    {
        var (cascaded, values) = Samples();
        var defaults = new TComponent();

        // Set in markup, even to what the parameter is without it. The parts of Classes and Styles are merged instead.
        var set = values.Keys.Except(_merged).ToDictionary(name => name, name => ValueOf(defaults, name));
        var component = Instance(RenderCascaded(cascaded, set));

        foreach (var (name, value) in set)
        {
            Assert.AreEqual(value, ValueOf(component, name), $"{name} of the component gave way to the cascade.");
        }
    }

    [TestMethod]
    public void TheCascadedValuesShouldLeaveWithTheCascade()
    {
        var (cascaded, values) = Samples();
        var defaults = new TComponent();

        var rendered = RenderCascaded(cascaded);
        var component = Instance(rendered);
        rendered.Render(parameters => parameters.Add(p => p.Parameters, new List<IBitComponentParams>()));

        Assert.AreSame(component, Instance(rendered));
        foreach (var name in values.Keys)
        {
            Assert.AreEqual(ValueOf(defaults, name), ValueOf(component, name), $"{name} stayed after the cascade was gone.");
        }
    }

    [TestMethod]
    public void AnEmptyParamsObjectShouldChangeNothing()
    {
        var defaults = new TComponent();

        var component = Instance(RenderCascaded(new TParams()));

        foreach (var property in Carried)
        {
            Assert.AreEqual(ValueOf(defaults, property.Name), ValueOf(component, property.Name), $"{property.Name} was changed.");
        }
    }



    // A params object with every property set to something the component does not have by default, so one left unapplied
    // cannot pass for an applied one.
    private static (TParams Params, Dictionary<string, object> Values) Samples()
    {
        var defaults = new TComponent();
        var cascaded = new TParams();
        var values = new Dictionary<string, object>();

        foreach (var property in Carried)
        {
            var parameter = typeof(TComponent).GetProperty(property.Name);

            Assert.IsNotNull(parameter, $"{property.Name} is not a property of {typeof(TComponent).Name}.");
            Assert.IsTrue(parameter.IsDefined(typeof(ParameterAttribute), true), $"{property.Name} is not a parameter of {typeof(TComponent).Name}.");

            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            var value = Sample(type, parameter.GetValue(defaults));

            property.SetValue(cascaded, value);
            values.Add(property.Name, value);
        }

        return (cascaded, values);
    }

    private static object Sample(Type type, object? defaultValue)
    {
        if (type == typeof(bool)) return defaultValue is not true;
        if (type == typeof(int)) return (defaultValue as int? ?? 0) + 3;
        if (type == typeof(long)) return (defaultValue as long? ?? 0) + 3;
        if (type == typeof(float)) return (defaultValue as float? ?? 0) + 4;
        if (type == typeof(string)) return "10rem";
        if (type.IsEnum) return Enum.GetValues(type).Cast<object>().First(v => v.Equals(defaultValue) is false);

        // A template or a callback that has nothing to say.
        if (typeof(Delegate).IsAssignableFrom(type))
        {
            var invoke = type.GetMethod("Invoke")!;
            return Expression.Lambda(type, Expression.Default(invoke.ReturnType),
                                     invoke.GetParameters().Select(p => Expression.Parameter(p.ParameterType))).Compile();
        }

        if (type.IsInterface && type.IsGenericType)
        {
            var arguments = type.GetGenericArguments();
            return arguments.Length == 2
                ? Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(arguments))!
                : Array.CreateInstance(arguments[0], 0);
        }

        return Activator.CreateInstance(type)!;
    }
}
