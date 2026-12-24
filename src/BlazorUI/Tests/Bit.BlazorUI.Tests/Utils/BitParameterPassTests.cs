using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// Pins what a parameter pass of a component leaves behind for the next one: nothing. The passes of a component fill one
/// dictionary of its own in turn and mark the parameters the markup set by their index, so a parameter or an attribute of
/// one pass must not be read as set, or splatted, by a pass that left it out.
/// </summary>
[TestClass]
public class BitParameterPassTests : BunitTestContext
{
    [TestMethod]
    public void WhatTheMarkupSet_ShouldBeAnsweredForTheCurrentPassAlone()
    {
        var component = RenderComponent<BitText>(parameters =>
        {
            parameters.Add(p => p.Typography, BitTypography.H1);
            parameters.Add(p => p.Class, "first");
        });

        var text = component.Instance;

        // One of the class's own, generated parameters, and one of BitComponentBase's
        Assert.IsFalse(text.HasNotBeenSet(nameof(BitText.Typography)));
        Assert.IsFalse(text.HasNotBeenSet(nameof(BitText.Class)));
        Assert.IsTrue(text.HasNotBeenSet(nameof(BitText.Dir)));
        Assert.IsTrue(text.HasNotBeenSet(nameof(BitText.Italic)));

        component.Render(parameters => parameters.Add(p => p.Dir, BitDir.Rtl));

        Assert.IsTrue(text.HasNotBeenSet(nameof(BitText.Typography)));
        Assert.IsTrue(text.HasNotBeenSet(nameof(BitText.Class)));
        Assert.IsFalse(text.HasNotBeenSet(nameof(BitText.Dir)));
        Assert.IsTrue(text.HasNotBeenSet("NotAParameter"));
    }

    [TestMethod]
    public void AnAttributeOfOnePass_ShouldNotBeSplattedByThePassesAfterIt()
    {
        var host = RenderComponent<SplattingHost>(parameters => parameters.Add(p => p.AttributeName, "data-first"));

        var root = host.Find(".bit-txt");
        Assert.AreEqual("on", root.GetAttribute("data-first"));

        host.Render(parameters => parameters.Add(p => p.AttributeName, "data-second"));

        root = host.Find(".bit-txt");
        Assert.IsFalse(root.HasAttribute("data-first"));
        Assert.AreEqual("on", root.GetAttribute("data-second"));

        host.Render(parameters => parameters.Add(p => p.AttributeName, null));

        root = host.Find(".bit-txt");
        Assert.IsFalse(root.HasAttribute("data-first"));
        Assert.IsFalse(root.HasAttribute("data-second"));
    }

    [TestMethod]
    public async Task APassThatThrows_ShouldGiveTheComponentsDictionaryBackEmptied()
    {
        var component = RenderComponent<BitText>(parameters => parameters.Add(p => p.Class, "first"));

        var text = component.Instance;

        // A value of the wrong type fails its cast in the generated code of BitText, after the pass took the dictionary.
        var failing = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(BitText.Class)] = "second",
            [nameof(BitText.Typography)] = "not a typography",
        });

        await Assert.ThrowsExactlyAsync<InvalidCastException>(() => component.InvokeAsync(() => text.SetParametersAsync(failing)));

        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var held = typeof(BitComponentBase).GetField("_passParameters", flags)!.GetValue(text);

        // Read where the pass ran, whose thread the dictionary went back to.
        var spare = await component.InvokeAsync(() => (Dictionary<string, object?>?)typeof(BitComponentBase)
            .GetField("_spareParameters", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null));

        Assert.IsNull(held);
        Assert.IsNotNull(spare);
        Assert.AreEqual(0, spare.Count);
    }

    [TestMethod]
    public void EveryParameterOfAClassWithMoreOfThemThanOneFieldOfBitsHolds_ShouldBeAnsweredForItself()
    {
        const int count = 130;
        var source = $$"""
            using Microsoft.AspNetCore.Components;

            namespace Bit.BlazorUI.PassTests;

            public partial class ManyParameters : BitComponentBase
            {
                {{string.Join("\n", Enumerable.Range(0, count).Select(i => $"[Parameter] public int P{i} {{ get; set; }}"))}}

                protected override string RootElementClass => "bit-pmn";
            }
            """;

        var loadContext = new AssemblyLoadContext(nameof(EveryParameterOfAClassWithMoreOfThemThanOneFieldOfBitsHolds_ShouldBeAnsweredForItself), isCollectible: true);
        try
        {
            var type = ComponentGeneratorCompiler.Compile(source, out _, loadContext).GetType("Bit.BlazorUI.PassTests.ManyParameters", throwOnError: true)!;

            // A pass that sets every third one, then one that sets the others.
            foreach (var isSet in new Func<int, bool>[] { i => i % 3 == 0, i => i % 3 != 0 })
            {
                var component = Render(type, Enumerable.Range(0, count).Where(isSet).ToDictionary(i => $"P{i}", i => (object?)i));

                for (var i = 0; i < count; i++) Assert.AreEqual(isSet(i), IsSetByMarkup(component, $"P{i}"), $"P{i}");
            }
        }
        finally
        {
            loadContext.Unload();
        }
    }

    [TestMethod]
    [DataRow(typeof(BitTextField), typeof(BitInputBase<string>))]
    [DataRow(typeof(BitTextField), typeof(BitTextInputBase<string>))]
    [DataRow(typeof(BitCircleLoading), typeof(BitLoadingBase))]
    public async Task EveryParameterOfABaseClass_ShouldBeAnsweredForItself_AndForTheCurrentPassAlone(Type type, Type baseClass)
    {
        var names = baseClass.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                             .Where(p => p.IsDefined(typeof(ParameterAttribute)))
                             .ToDictionary(p => p.Name);

        Assert.IsNotEmpty(names);

        var component = Render(type, []);

        foreach (var (name, property) in names)
        {
            var value = property.GetValue(component);

            await Renderer.Dispatcher.InvokeAsync(() => ((IComponent)component).SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { [name] = value })));

            foreach (var other in names.Keys) Assert.AreEqual(other == name, IsSetByMarkup(component, other), $"{other} while {name} is set");
        }
    }

    private object Render(Type type, Dictionary<string, object?> parameters)
    {
        object component = null!;
        Context.Render(builder =>
        {
            builder.OpenComponent(0, type);
            builder.AddMultipleAttributes(1, parameters!);
            builder.AddComponentReferenceCapture(2, instance => component = instance);
            builder.CloseComponent();
        });

        return component;
    }

    private static bool IsSetByMarkup(object component, string name)
        => (bool)typeof(BitComponentBase).GetMethod("IsSetByMarkup", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(component, [name])!;

    [TestMethod]
    public async Task APassAwaitingInABaseClass_ShouldStopOnceANewerPassStartedInADerivedOne()
    {
        // The generated code of a library's own components counts the passes on the one counter of BitComponentBase, so
        // the hierarchy is compiled with the real generator into an assembly that sees its internals as the packages do.
        var loadContext = new AssemblyLoadContext(nameof(APassAwaitingInABaseClass_ShouldStopOnceANewerPassStartedInADerivedOne), isCollectible: true);
        try
        {
            var assembly = ComponentGeneratorCompiler.Compile(PassHierarchySource, out var generatedSource, loadContext);
            StringAssert.Contains(generatedSource, "++SetParametersPass", "The generated code does not count its passes on the counter of BitComponentBase.");

            var derivedType = assembly.GetType("Bit.BlazorUI.PassTests.PassDerived", throwOnError: true)!;

            IComponent component = null!;
            Context.Render(builder =>
            {
                builder.OpenComponent(0, derivedType);
                builder.AddAttribute(1, "Class", "initial");
                builder.AddAttribute(2, "BaseValue", 1);
                builder.AddAttribute(3, "DerivedValue", 1);
                builder.AddComponentReferenceCapture(4, reference => component = (IComponent)reference);
                builder.CloseComponent();
            });

            var baseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var derivedGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            derivedType.GetProperty("BaseGate")!.SetValue(component, baseGate);
            derivedType.GetProperty("DerivedGate")!.SetValue(component, derivedGate);
            var appliedClasses = (IList)derivedType.GetProperty("AppliedClasses")!.GetValue(component)!;

            // The older pass changes the base class's parameter alone, so it goes through the derived class and awaits in
            // the base one; the newer one changes the derived class's parameter and awaits there, before the base sees it.
            var olderPass = Renderer.Dispatcher.InvokeAsync(() => component.SetParametersAsync(PassParameters("older", baseValue: 2, derivedValue: 1)));
            var newerPass = Renderer.Dispatcher.InvokeAsync(() => component.SetParametersAsync(PassParameters("newer", baseValue: 2, derivedValue: 2)));

            await Renderer.Dispatcher.InvokeAsync(baseGate.SetResult);
            await olderPass;

            CollectionAssert.AreEqual(new[] { "initial" }, appliedClasses.Cast<string?>().ToArray(),
                                      "The older pass went on to apply its stale values after a newer pass had started.");

            await Renderer.Dispatcher.InvokeAsync(derivedGate.SetResult);
            await newerPass;

            CollectionAssert.AreEqual(new[] { "initial", "newer" }, appliedClasses.Cast<string?>().ToArray());
        }
        finally
        {
            loadContext.Unload();
        }
    }

    [TestMethod]
    public async Task APassAwaitingInOneComponent_ShouldKeepItsDictionaryFromThePassesOfTheOthers()
    {
        var loadContext = new AssemblyLoadContext(nameof(APassAwaitingInOneComponent_ShouldKeepItsDictionaryFromThePassesOfTheOthers), isCollectible: true);
        try
        {
            var type = ComponentGeneratorCompiler.Compile(PassHierarchySource, out _, loadContext).GetType("Bit.BlazorUI.PassTests.PassBase", throwOnError: true)!;

            var component = (IComponent)Render(type, []);
            var other = RenderComponent<BitText>(parameters => parameters.Add(p => p.Class, "other"));

            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            type.GetProperty("BaseGate")!.SetValue(component, gate);
            var appliedClasses = (IList)type.GetProperty("AppliedClasses")!.GetValue(component)!;

            // The passes of a circuit run on one thread between their awaits, whose one spare dictionary the first holds.
            Task pass = null!;
            await Renderer.Dispatcher.InvokeAsync(async () =>
            {
                pass = component.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["BaseValue"] = 2, ["Class"] = "awaited" }));

                await ((IComponent)other.Instance).SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Class"] = "changed", ["title"] = "t" }));
            });
            gate.SetResult();
            await pass;

            Assert.AreEqual("awaited", appliedClasses[^1]);
            Assert.AreEqual("changed", other.Instance.Class);
        }
        finally
        {
            loadContext.Unload();
        }
    }

    private static ParameterView PassParameters(string @class, int baseValue, int derivedValue)
        => ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Class"] = @class,
            ["BaseValue"] = baseValue,
            ["DerivedValue"] = derivedValue,
        });

    // Two levels of a component, each awaiting a hook its test opens, and a record of every pass that reached
    // BitComponentBase and so applied its values.
    private const string PassHierarchySource = """
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using Microsoft.AspNetCore.Components;

        namespace Bit.BlazorUI.PassTests;

        public partial class PassBase : BitComponentBase
        {
            [Parameter, CallOnSetAsync(nameof(OnBaseValueSet))]
            public int BaseValue { get; set; }

            public TaskCompletionSource? BaseGate { get; set; }

            public List<string?> AppliedClasses { get; } = [];

            protected override string RootElementClass => "bit-pst";

            protected override void OnParametersSet()
            {
                AppliedClasses.Add(Class);

                base.OnParametersSet();
            }

            private async Task OnBaseValueSet()
            {
                if (BaseGate is not null) await BaseGate.Task;
            }
        }

        public partial class PassDerived : PassBase
        {
            [Parameter, CallOnSetAsync(nameof(OnDerivedValueSet))]
            public int DerivedValue { get; set; }

            public TaskCompletionSource? DerivedGate { get; set; }

            private async Task OnDerivedValueSet()
            {
                if (DerivedGate is not null) await DerivedGate.Task;
            }
        }
        """;

    // Writes the attribute it is given on a BitText through the render tree, as markup would: BitText takes the
    // attributes it has no parameter for as splatted ones, which bUnit cannot hand it directly.
    private sealed class SplattingHost : ComponentBase
    {
        [Parameter] public string? AttributeName { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitText>(0);
            if (AttributeName is not null) builder.AddAttribute(1, AttributeName, "on");
            builder.CloseComponent();
        }
    }
}
