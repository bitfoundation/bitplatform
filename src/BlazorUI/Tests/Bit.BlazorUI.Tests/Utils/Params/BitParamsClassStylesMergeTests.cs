using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils.Params;

/// <summary>
/// Pins how a Classes or a Styles a component sets for itself meets the one its params object supplies: the two are
/// merged part by part, the params' class or style first and the component's own after, rather than the component's
/// own replacing every part the params object sets.
/// </summary>
[TestClass]
public class BitParamsClassStylesMergeTests : BunitTestContext
{
    private static readonly Assembly[] Libraries = [typeof(BitButton).Assembly, typeof(BitMessageBox).Assembly, typeof(BitAiChat).Assembly];



    [TestMethod]
    public void APartOnlyTheParamsSetShouldBeKeptBesideThePartsTheComponentSets()
    {
        var component = RenderPanel(new BitPanelParams { Classes = new() { Container = "app-sheet" } },
                                    new BitPanelClassStyles { Body = "chat-body" });

        Assert.IsTrue(component.Find(".bit-pnl-cnt").ClassList.Contains("app-sheet"));
        Assert.IsTrue(component.Find(".bit-pnl-bdy").ClassList.Contains("chat-body"));
    }

    [TestMethod]
    public void APartBothSetShouldHoldTheParamsClassFirstAndTheComponentsAfter()
    {
        var component = RenderPanel(new BitPanelParams { Classes = new() { Body = "app-body" } },
                                    new BitPanelClassStyles { Body = "chat-body" });

        Assert.AreEqual("bit-pnl-bdy app-body chat-body", component.Find(".bit-pnl-bdy").GetAttribute("class"));
    }

    [TestMethod]
    public void APartBothStyleShouldHoldTheParamsStyleFirstAndTheComponentsAfterASemicolon()
    {
        var component = RenderPanel(new BitPanelParams { Styles = new() { Body = "color:red", Header = "margin:0;" } },
                                    ownStyles: new BitPanelClassStyles { Body = "padding:1px", Header = "padding:2px" });

        Assert.AreEqual("color:red;padding:1px", component.Find(".bit-pnl-bdy").GetAttribute("style"));
        Assert.AreEqual("margin:0; padding:2px", component.Find(".bit-pnl-hdr").GetAttribute("style"));
    }

    [TestMethod]
    public void ANestedClassStylesShouldMergePartByPartToo()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitCopyButtonParams
                {
                    Classes = new() { Button = new() { Root = "app-button", Container = "app-container" } },
                    Styles = new() { Button = new() { Root = "color:red" } },
                }
            });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCopyButton>(0);
                builder.AddComponentParameter(1, nameof(BitCopyButton.Value), "hello");
                builder.AddComponentParameter(2, nameof(BitCopyButton.Text), "Copy");
                builder.AddComponentParameter(3, nameof(BitCopyButton.Classes), new BitCopyButtonClassStyles { Root = "own-root", Button = new() { Root = "own-button" } });
                builder.AddComponentParameter(4, nameof(BitCopyButton.Styles), new BitCopyButtonClassStyles { Button = new() { Root = "margin:1px" } });
                builder.CloseComponent();
            });
        });

        var button = component.Find(".bit-btn");

        Assert.IsTrue(component.Find(".bit-cpb").ClassList.Contains("own-root"));
        StringAssert.Contains(button.GetAttribute("class"), "app-button own-button");
        Assert.IsTrue(component.Find(".bit-btn-tcn").ClassList.Contains("app-container"));
        StringAssert.Contains(button.GetAttribute("style"), "color:red;margin:1px");
    }

    [TestMethod]
    public void RenderingAgainShouldNotAddTheParamsClassesTwice()
    {
        var component = RenderPanel(new BitPanelParams { Classes = new() { Body = "app-body" } },
                                    new BitPanelClassStyles { Body = "chat-body" });

        component.Render();
        component.Render();

        Assert.AreEqual("bit-pnl-bdy app-body chat-body", component.Find(".bit-pnl-bdy").GetAttribute("class"));
    }

    [TestMethod]
    public void AComponentThatTakesItsParamsTwiceOnItsFirstRenderShouldNotAddTheParamsClassesTwice()
    {
        // The toggle button applies its params object as it initializes and again once its parameters are set.
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitToggleButtonParams { Classes = new() { Root = "app-root" }, Styles = new() { Root = "color:red" } }
            });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitToggleButton>(0);
                builder.AddComponentParameter(1, nameof(BitToggleButton.Classes), new BitToggleButtonClassStyles { Root = "own-root" });
                builder.AddComponentParameter(2, nameof(BitToggleButton.Styles), new BitToggleButtonClassStyles { Root = "margin:1px" });
                builder.CloseComponent();
            });
        });

        var root = component.Find(".bit-tgb");

        Assert.AreEqual(1, root.GetAttribute("class")!.Split(' ').Count(c => c == "app-root"));
        StringAssert.Contains(root.GetAttribute("class"), "app-root own-root");
        StringAssert.Contains(root.GetAttribute("style"), "color:red;margin:1px");
        Assert.AreEqual(1, root.GetAttribute("style")!.Split("color:red").Length - 1);
    }

    [TestMethod]
    public void TheMergeShouldFollowAComponentThatChangesItsOwnClasses()
    {
        var own = new BitPanelClassStyles { Body = "chat-body" };
        var component = RenderPanel(new BitPanelParams { Classes = new() { Body = "app-body" } }, () => true, () => own);

        own = new BitPanelClassStyles { Body = "other-body" };
        component.Render();

        Assert.AreEqual("bit-pnl-bdy app-body other-body", component.Find(".bit-pnl-bdy").GetAttribute("class"));
    }

    [TestMethod]
    public void AComponentWithoutClassesOfItsOwnShouldHoldTheParamsOnesAsTheyAre()
    {
        var cascaded = new BitPanelClassStyles { Body = "app-body" };
        var component = RenderPanel(new BitPanelParams { Classes = cascaded }, ownClasses: null);

        Assert.AreSame(cascaded, component.FindComponent<BitPanel>().Instance.Classes);
        Assert.AreEqual("bit-pnl-bdy app-body", component.Find(".bit-pnl-bdy").GetAttribute("class"));
    }

    [TestMethod]
    public void AComponentThatSetsItsClassesToNullShouldHoldTheParamsOnes()
    {
        var component = RenderPanel(new BitPanelParams { Classes = new() { Body = "app-body" } }, () => true, () => null);

        Assert.AreEqual("bit-pnl-bdy app-body", component.Find(".bit-pnl-bdy").GetAttribute("class"));
    }

    [TestMethod]
    public void TheComponentsOwnClassesShouldBeAllThatIsLeftOnceTheParamsStopSupplyingThem()
    {
        var own = new BitPanelClassStyles { Body = "chat-body" };
        var component = RenderPanel(new BitPanelParams { Classes = new() { Body = "app-body" } }, own);

        SetPanelParams(component, new BitPanelParams());

        Assert.AreSame(own, component.FindComponent<BitPanel>().Instance.Classes);
        Assert.AreEqual("bit-pnl-bdy chat-body", component.Find(".bit-pnl-bdy").GetAttribute("class"));
    }

    [TestMethod]
    public void AComponentThatStopsSettingItsClassesShouldHoldTheParamsOnesAndThenItsOwnAgain()
    {
        var cascaded = new BitPanelClassStyles { Body = "app-body" };
        var own = new BitPanelClassStyles { Body = "chat-body" };
        var setOwn = true;
        var component = RenderPanel(new BitPanelParams { Classes = cascaded }, () => setOwn, () => own);

        setOwn = false;
        component.Render();

        Assert.AreSame(cascaded, component.FindComponent<BitPanel>().Instance.Classes);
        Assert.AreEqual("bit-pnl-bdy app-body", component.Find(".bit-pnl-bdy").GetAttribute("class"));

        // What the markup left behind once it let go is its own object, not the merged one, so that is what comes back.
        SetPanelParams(component, new BitPanelParams());

        Assert.AreSame(own, component.FindComponent<BitPanel>().Instance.Classes);
        Assert.AreEqual("bit-pnl-bdy chat-body", component.Find(".bit-pnl-bdy").GetAttribute("class"));
    }

    [TestMethod]
    public void AComponentRenderedByAnotherShouldMergeTheParamsOfItsKindWithTheClassesItIsHanded()
    {
        // A copy button hands its BitButton classes of its own (its Classes.Button with its icon's), which counts as
        // the markup setting them: an app-wide BitButtonParams reaches that button all the same, as it reaches one the
        // app renders itself.
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitButtonParams { Classes = new() { Root = "app-button" }, Styles = new() { Root = "color:red" } }
            });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCopyButton>(0);
                builder.AddComponentParameter(1, nameof(BitCopyButton.Value), "hello");
                builder.AddComponentParameter(2, nameof(BitCopyButton.Text), "Copy");
                builder.CloseComponent();

                builder.OpenComponent<BitCopyButton>(3);
                builder.AddComponentParameter(4, nameof(BitCopyButton.Value), "hello");
                builder.AddComponentParameter(5, nameof(BitCopyButton.Text), "Copy");
                builder.AddComponentParameter(6, nameof(BitCopyButton.Classes), new BitCopyButtonClassStyles { Button = new() { Root = "own-button" } });
                builder.AddComponentParameter(7, nameof(BitCopyButton.Styles), new BitCopyButtonClassStyles { Button = new() { Root = "margin:1px" } });
                builder.CloseComponent();
            });
        });

        var buttons = component.FindAll(".bit-btn");

        Assert.IsTrue(buttons[0].ClassList.Contains("app-button"));
        StringAssert.Contains(buttons[0].GetAttribute("style"), "color:red");
        StringAssert.Contains(buttons[1].GetAttribute("class"), "app-button own-button");
        StringAssert.Contains(buttons[1].GetAttribute("style"), "color:red;margin:1px");
    }

    [TestMethod]
    public void TheRootClassAndStyleShouldStillReplaceTheParamsOnes()
    {
        // Only the class-style objects merge: Class and Style are parameters like any other, which the markup outranks.
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitButtonParams { Class = "app-class", Style = "color:red", Classes = new() { Root = "app-root" } }
            });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitButton>(0);
                builder.AddComponentParameter(1, nameof(BitButton.Class), "own-class");
                builder.AddComponentParameter(2, nameof(BitButton.Style), "margin:1px");
                builder.AddComponentParameter(3, nameof(BitButton.Classes), new BitButtonClassStyles { Root = "own-root" });
                builder.CloseComponent();
            });
        });

        var root = component.Find(".bit-btn");

        Assert.IsTrue(root.ClassList.Contains("own-class"));
        Assert.IsFalse(root.ClassList.Contains("app-class"));
        StringAssert.Contains(root.GetAttribute("class"), "app-root own-root");
        StringAssert.Contains(root.GetAttribute("style"), "margin:1px");
        Assert.DoesNotContain("color:red", root.GetAttribute("style") ?? "");
    }

    [TestMethod]
    public void ANestedBitParamsShouldLetAComponentStepOutOfTheOuterParamsClasses()
    {
        // The one way out of a merge for a part of the page: a nested params object of the same type replaces the
        // outer one's Classes as a whole, here with none of its parts set.
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { new BitPanelParams { Classes = new() { Body = "app-body" } } });
            parameters.AddChildContent<BitParams>(inner =>
            {
                inner.Add(p => p.Parameters, new List<IBitComponentParams> { new BitPanelParams { Classes = new() } });
                inner.AddChildContent(builder =>
                {
                    builder.OpenComponent<BitPanel>(0);
                    builder.AddComponentParameter(1, nameof(BitPanel.IsOpen), true);
                    builder.AddComponentParameter(2, nameof(BitPanel.HeaderText), "Title");
                    builder.AddComponentParameter(3, nameof(BitPanel.Classes), new BitPanelClassStyles { Body = "chat-body" });
                    builder.CloseComponent();
                });
            });
        });

        Assert.AreEqual("bit-pnl-bdy chat-body", component.Find(".bit-pnl-bdy").GetAttribute("class"));
    }

    [TestMethod]
    public void EveryClassesAndStylesOfAParamsTypeShouldMergeEveryPart()
    {
        var failures = new List<string>();
        var tested = 0;

        foreach (var type in ParamsTypes())
        {
            var item = (IBitComponentParams)Activator.CreateInstance(type)!;

            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var isStyle = property.Name.EndsWith("Styles", StringComparison.Ordinal);
                var isClass = property.Name.EndsWith("Classes", StringComparison.Ordinal);

                if (IsClassStyles(property.PropertyType) is false || (isStyle || isClass) is false)
                {
                    if (MergeClassStyles(item, property.Name, new object(), new object()) is not null)
                    {
                        failures.Add($"{type.Name}.{property.Name}: merged, though it is no Classes or Styles");
                    }

                    continue;
                }

                tested++;

                var cascaded = Fill(property.PropertyType, "c");
                var own = Fill(property.PropertyType, "o");
                var merged = MergeClassStyles(item, property.Name, cascaded, own);

                if (merged is null)
                {
                    failures.Add($"{type.Name}.{property.Name}: not merged");
                    continue;
                }

                foreach (var (path, value) in Parts(merged, ""))
                {
                    var expected = isStyle ? $"c{path};o{path}" : $"c{path} o{path}";

                    if (value != expected) failures.Add($"{type.Name}.{property.Name}{path}: '{value}' for '{expected}'");
                }

                if (Parts(merged, "").Count() != Parts(cascaded, "").Count())
                {
                    failures.Add($"{type.Name}.{property.Name}: not every part merged");
                }

                // A part only one of them sets is the one it sets.
                var empty = Activator.CreateInstance(property.PropertyType)!;

                if (Parts(MergeClassStyles(item, property.Name, cascaded, empty)!, "").Any(p => p.Value != $"c{p.Path}"))
                {
                    failures.Add($"{type.Name}.{property.Name}: a part only the params set is not kept as it is");
                }

                if (Parts(MergeClassStyles(item, property.Name, empty, own)!, "").Any(p => p.Value != $"o{p.Path}"))
                {
                    failures.Add($"{type.Name}.{property.Name}: a part only the component sets is not kept as it is");
                }
            }
        }

        // Every params type of the packages carries a Classes and a Styles: a discovery that found few tested nothing.
        Assert.IsTrue(tested > 250, $"Only {tested} class-style parameters were found.");
        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
    }



    private IRenderedComponent<BitParams> RenderPanel(BitPanelParams panelParams,
                                                      BitPanelClassStyles? ownClasses = null,
                                                      BitPanelClassStyles? ownStyles = null)
    {
        return RenderPanel(panelParams, () => ownClasses is not null, () => ownClasses, ownStyles);
    }

    // The markup sets Classes only while setOwn says so, to whatever ownClasses gives on that render. The header text
    // gives the panel the sections its body is rendered in.
    private IRenderedComponent<BitParams> RenderPanel(BitPanelParams panelParams,
                                                      Func<bool> setOwn,
                                                      Func<BitPanelClassStyles?> ownClasses,
                                                      BitPanelClassStyles? ownStyles = null)
    {
        return RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { panelParams });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitPanel>(0);
                builder.AddComponentParameter(1, nameof(BitPanel.IsOpen), true);
                builder.AddComponentParameter(2, nameof(BitPanel.HeaderText), "Title");
                if (setOwn()) builder.AddComponentParameter(3, nameof(BitPanel.Classes), ownClasses());
                if (ownStyles is not null) builder.AddComponentParameter(4, nameof(BitPanel.Styles), ownStyles);
                builder.CloseComponent();
            });
        });
    }

    private static void SetPanelParams(IRenderedComponent<BitParams> component, BitPanelParams panelParams)
    {
        component.Render(parameters => parameters.Add(p => p.Parameters, new List<IBitComponentParams> { panelParams }));
    }

    private static object? MergeClassStyles(IBitComponentParams item, string name, object cascaded, object? own)
    {
        var generated = typeof(BitButton).Assembly.GetType("Bit.BlazorUI.IBitGeneratedParams", throwOnError: true)!;

        return generated.GetMethod("MergeClassStyles")!.Invoke(item, [name, cascaded, own]);
    }

    private static bool IsClassStyles(Type type)
    {
        return type.IsClass && type.Name.EndsWith("ClassStyles", StringComparison.Ordinal) && type.GetConstructor(Type.EmptyTypes) is not null;
    }

    // An object of a class-style type with every part, nested ones too, set to the prefix and the path to the part.
    private static object Fill(Type type, string prefix, string path = "")
    {
        var value = Activator.CreateInstance(type)!;

        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var partPath = $"{path}.{property.Name}";

            if (property.PropertyType == typeof(string))
            {
                property.SetValue(value, prefix + partPath);
            }
            else if (IsClassStyles(property.PropertyType))
            {
                property.SetValue(value, Fill(property.PropertyType, prefix, partPath));
            }
        }

        return value;
    }

    private static IEnumerable<(string Path, string? Value)> Parts(object value, string path)
    {
        foreach (var property in value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var partPath = $"{path}.{property.Name}";

            if (property.PropertyType == typeof(string))
            {
                yield return (partPath, (string?)property.GetValue(value));
            }
            else if (IsClassStyles(property.PropertyType) && property.GetValue(value) is { } nested)
            {
                foreach (var part in Parts(nested, partPath)) yield return part;
            }
        }
    }

    private static IEnumerable<Type> ParamsTypes()
    {
        // A BitDeferredParams stands for the params object its factory makes, and is no params type of a component.
        return Libraries.SelectMany(a => a.GetTypes())
                        .Where(t => t.IsClass && t.IsAbstract is false && t.IsNested is false && typeof(IBitComponentParams).IsAssignableFrom(t))
                        .Where(t => typeof(BitDeferredParams).IsAssignableFrom(t) is false)
                        .Select(t => t.IsGenericTypeDefinition ? Close(t) : t);

        static Type Close(Type definition)
        {
            if (definition == typeof(BitDropdownParams<,>)) return typeof(BitDropdownParams<BitDropdownItem<string>, string>);

            throw new InvalidOperationException($"{definition.Name} is generic: name the type arguments to test it with here.");
        }
    }
}
