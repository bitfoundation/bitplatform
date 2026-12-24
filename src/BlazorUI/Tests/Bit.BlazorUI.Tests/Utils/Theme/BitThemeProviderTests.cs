using System;
using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils.Theme;

[TestClass]
public sealed class BitThemeProviderTests : BunitTestContext
{
    [TestMethod]
    public void RendersChildContentDirectlyWhenNoThemeAndNoParent()
    {
        var component = RenderComponent<BitThemeProvider>(parameters =>
        {
            parameters.AddChildContent("<p>hi</p>");
        });

        // No Theme + no ParentTheme: the provider should not introduce any wrapping element.
        component.MarkupMatches("<p>hi</p>");
    }

    [TestMethod]
    public void EmitsRootElementAndStyleWhenThemeProvided()
    {
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#ABCDEF";

        var component = RenderComponent<BitThemeProvider>(parameters =>
        {
            parameters.Add(p => p.Theme, theme);
            parameters.Add(p => p.RootElement, "section");
            parameters.AddChildContent<ThemeProbeConsumer>();
        });

        var root = component.Find("section");
        var style = root.GetAttribute("style") ?? string.Empty;

        Assert.IsTrue(style.Contains("--bit-clr-pri:#ABCDEF", StringComparison.Ordinal),
            $"Inline style missing primary token. Actual: {style}");

        var probe = component.Find("span");
        Assert.AreEqual("#ABCDEF", probe.GetAttribute("data-primary"));
    }

    [TestMethod]
    public void SplatsAdditionalAttributesOntoRootElement()
    {
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#111";

        var component = RenderComponent<BitThemeProviderHtmlAttributesTest>(parameters =>
        {
            parameters.Add(p => p.Theme, theme);
        });

        var root = component.Find("div");
        Assert.AreEqual("branded", root.GetAttribute("class"));
        Assert.AreEqual("bit", root.GetAttribute("data-val-test"));
        // Provider's own inline style is still emitted alongside the splatted attributes.
        Assert.IsTrue((root.GetAttribute("style") ?? string.Empty).Contains("--bit-clr-pri", StringComparison.Ordinal));
    }

    [TestMethod]
    public void WrapperIsLayoutNeutralByDefault()
    {
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#ABCDEF";

        var component = RenderComponent<BitThemeProvider>(parameters =>
        {
            parameters.Add(p => p.Theme, theme);
            parameters.Add(p => p.RootElement, "section");
            parameters.AddChildContent<ThemeProbeConsumer>();
        });

        var style = component.Find("section").GetAttribute("style") ?? string.Empty;

        // The wrapper must not introduce a layout box of its own; display:contents keeps it
        // transparent to the surrounding layout while the CSS vars still cascade to descendants.
        StringAssert.StartsWith(style, "display:contents", StringComparison.Ordinal);
        Assert.IsTrue(style.Contains("--bit-clr-pri:#ABCDEF", StringComparison.Ordinal),
            $"CSS vars must still be emitted after the layout-neutral display. Actual: {style}");
    }

    [TestMethod]
    public void UserSuppliedDisplayOverridesLayoutNeutralDefault()
    {
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#ABCDEF";

        var component = RenderComponent<BitThemeProvider>(parameters =>
        {
            parameters.Add(p => p.Theme, theme);
            parameters.Add(p => p.RootElement, "section");
            parameters.AddUnmatched("style", "display:flex;gap:8px");
            parameters.AddChildContent<ThemeProbeConsumer>();
        });

        var style = component.Find("section").GetAttribute("style") ?? string.Empty;

        // The user's style is appended last, so on the conflicting `display` property it wins
        // (last declaration in an inline style block takes effect).
        StringAssert.StartsWith(style, "display:contents", StringComparison.Ordinal);
        StringAssert.EndsWith(style, "display:flex;gap:8px", StringComparison.Ordinal);
        Assert.IsTrue(style.Contains("--bit-clr-pri:#ABCDEF", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ReCascadesParentThemeWhenLocalThemeIsNull()
    {
        // Render <Outer Theme=parent> -> <Inner Theme=null> -> probe.
        // Previously, Inner with Theme=null broke the cascade entirely; the probe should still
        // see the parent theme.
        const string ParentPrimary = "#AABBCC";

        var parent = new BitTheme();
        parent.Color.Primary.Main = ParentPrimary;

        var component = RenderComponent<BitThemeProviderTestHost>(parameters =>
        {
            parameters.Add(p => p.OuterTheme, parent);
            parameters.Add(p => p.InnerTheme, null);
        });

        var probe = component.Find("span");
        Assert.AreEqual(ParentPrimary, probe.GetAttribute("data-primary"));
    }

    [TestMethod]
    public void InnerProviderWithoutThemeOrThemeNameAddsNoWrapperElement()
    {
        const string ParentPrimary = "#AABBCC";

        var parent = new BitTheme();
        parent.Color.Primary.Main = ParentPrimary;

        var component = RenderComponent<BitThemeProviderTestHost>(parameters =>
        {
            parameters.Add(p => p.OuterTheme, parent);
            parameters.Add(p => p.InnerTheme, null);
        });

        // The outer provider applies a Theme so it renders exactly one wrapper element. The inner
        // provider (Theme null, no ThemeName) must NOT add a second wrapper - it relies on the
        // ancestor's existing unnamed cascade - while the probe still resolves the parent theme.
        Assert.AreEqual(1, component.FindAll("div").Count);
        Assert.AreEqual(ParentPrimary, component.Find("span").GetAttribute("data-primary"));
    }

    [TestMethod]
    public void UpdatesCascadeWhenThemeReferenceChanges()
    {
        var first = new BitTheme();
        first.Color.Primary.Main = "#111111";

        var component = RenderComponent<BitThemeProvider>(parameters =>
        {
            parameters.Add(p => p.Theme, first);
            parameters.AddChildContent<ThemeProbeConsumer>();
        });

        Assert.AreEqual("#111111", component.Find("span").GetAttribute("data-primary"));

        // Assigning a new BitTheme reference recomputes the cascade and propagates the new value
        // to consumers (CascadingValue<BitTheme> change detection is reference-based).
        var second = new BitTheme();
        second.Color.Primary.Main = "#222222";
        component.Render(parameters => parameters.Add(p => p.Theme, second));

        Assert.AreEqual("#222222", component.Find("span").GetAttribute("data-primary"));
    }

    [TestMethod]
    public void InPlaceThemeMutationUpdatesInlineCssVariablesOnReRender()
    {
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#111111";

        var component = RenderComponent<BitThemeProvider>(parameters =>
        {
            parameters.Add(p => p.Theme, theme);
            parameters.Add(p => p.RootElement, "section");
            parameters.AddChildContent<ThemeProbeConsumer>();
        });

        StringAssert.Contains(component.Find("section").GetAttribute("style"), "--bit-clr-pri:#111111");

        // Mutating the held BitTheme instance in place is reflected in the emitted CSS variables on
        // the next render: the provider rebuilds its inline style from the current token values
        // every parameters update (it does not rely on the Theme reference changing).
        theme.Color.Primary.Main = "#222222";
        component.Render(parameters =>
        {
            parameters.Add(p => p.Theme, theme);
            parameters.Add(p => p.RootElement, "section");
            parameters.AddChildContent<ThemeProbeConsumer>();
        });

        StringAssert.Contains(component.Find("section").GetAttribute("style"), "--bit-clr-pri:#222222");
    }

    [TestMethod]
    public void InnerThemeMergesOverParentTheme()
    {
        const string ParentPrimary = "#AABBCC";
        const string ParentSecondary = "#DDEEFF";
        const string InnerPrimary = "#112233";

        var parent = new BitTheme();
        parent.Color.Primary.Main = ParentPrimary;
        parent.Color.Secondary.Main = ParentSecondary;

        var inner = new BitTheme();
        inner.Color.Primary.Main = InnerPrimary;

        var component = RenderComponent<BitThemeProviderTestHost>(parameters =>
        {
            parameters.Add(p => p.OuterTheme, parent);
            parameters.Add(p => p.InnerTheme, inner);
        });

        var probe = component.Find("span");
        // Inner Theme's Primary.Main should win.
        Assert.AreEqual(InnerPrimary, probe.GetAttribute("data-primary"));
        // Parent's Secondary.Main is preserved because the inner theme does not override it.
        Assert.AreEqual(ParentSecondary, probe.GetAttribute("data-secondary"));
    }

    [TestMethod]
    public void FrozenSkipsRebuildButReCascadeStillReflectsReferenceChange()
    {
        var first = new BitTheme();
        first.Color.Primary.Main = "#111111";

        var component = RenderComponent<BitThemeProvider>(parameters =>
        {
            parameters.Add(p => p.Frozen, true);
            parameters.Add(p => p.Theme, first);
            parameters.AddChildContent<ThemeProbeConsumer>();
        });

        Assert.AreEqual("#111111", component.Find("span").GetAttribute("data-primary"));
        // The inline CSS variables (the other propagation surface) must reflect the first theme too.
        StringAssert.Contains(component.Find("div").GetAttribute("style"), "--bit-clr-pri:#111111");

        // A new reference is a real change even when Frozen: the provider must rebuild and propagate.
        var second = new BitTheme();
        second.Color.Primary.Main = "#222222";
        component.Render(parameters =>
        {
            parameters.Add(p => p.Frozen, true);
            parameters.Add(p => p.Theme, second);
        });

        Assert.AreEqual("#222222", component.Find("span").GetAttribute("data-primary"));
        // Both surfaces must update on the reference change, not just the cascade.
        StringAssert.Contains(component.Find("div").GetAttribute("style"), "--bit-clr-pri:#222222");
    }

    [TestMethod]
    public void FrozenIgnoresInPlaceMutationOfTheSameThemeReference()
    {
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#111111";

        var component = RenderComponent<BitThemeProvider>(parameters =>
        {
            parameters.Add(p => p.Frozen, true);
            parameters.Add(p => p.Theme, theme);
            parameters.Add(p => p.RootElement, "section");
            parameters.AddChildContent<ThemeProbeConsumer>();
        });

        StringAssert.Contains(component.Find("section").GetAttribute("style"), "--bit-clr-pri:#111111");
        // The cascade (the other propagation surface) must also reflect the first value.
        Assert.AreEqual("#111111", component.Find("span").GetAttribute("data-primary"));

        // With Frozen, mutating the held instance in place is intentionally NOT detected: the
        // reference is unchanged so the cached merge + CSS string are reused. Callers opting into
        // Frozen must assign a new BitTheme instance to apply changes.
        theme.Color.Primary.Main = "#222222";
        component.Render(parameters =>
        {
            parameters.Add(p => p.Frozen, true);
            parameters.Add(p => p.Theme, theme);
            parameters.Add(p => p.RootElement, "section");
            parameters.AddChildContent<ThemeProbeConsumer>();
        });

        var style = component.Find("section").GetAttribute("style") ?? string.Empty;
        StringAssert.Contains(style, "--bit-clr-pri:#111111");
        Assert.IsFalse(style.Contains("--bit-clr-pri:#222222", StringComparison.Ordinal),
            $"Frozen provider should not pick up in-place mutations. Actual: {style}");
        // The cascade must likewise keep serving the original value; the frozen reference is unchanged
        // so descendants are never re-cascaded with the mutated token.
        Assert.AreEqual("#111111", component.Find("span").GetAttribute("data-primary"));
    }

    [TestMethod]
    public void EveryTokenChangedInPlaceIsNoticed()
    {
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#111111";
        var component = RenderComponent<BitThemeProvider>(parameters => parameters.Add(p => p.Theme, theme));

        var missed = new List<string>();
        var tokens = Tokens(theme, nameof(BitTheme)).ToList();
        foreach (var (name, set) in tokens)
        {
            var before = component.Find("div").GetAttribute("style");
            set("12px");
            component.Render(parameters => parameters.Add(p => p.Theme, theme));
            if (component.Find("div").GetAttribute("style") == before) missed.Add(name);
        }

        Assert.IsGreaterThan(200, tokens.Count);
        Assert.IsEmpty(missed, $"Changed in place and not noticed: {string.Join(", ", missed)}");
    }

    [TestMethod]
    public void AParentThemeChangedInPlaceIsNoticed_AndSoIsOneThatComesOrGoes()
    {
        var parent = new BitTheme();
        parent.Color.Secondary.Main = "#222222";
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#111111";

        var component = RenderComponent<BitThemeProviderParentHost>(parameters => parameters.Add(p => p.Theme, theme));
        Assert.AreEqual("(none)", component.Find("span").GetAttribute("data-secondary"));

        component.Render(parameters => parameters.Add(p => p.Parent, parent));
        Assert.AreEqual("#222222", component.Find("span").GetAttribute("data-secondary"));

        parent.Color.Secondary.Main = "#333333";
        component.Render(parameters => parameters.Add(p => p.Parent, parent));
        Assert.AreEqual("#333333", component.Find("span").GetAttribute("data-secondary"));
        StringAssert.Contains(component.Find("div").GetAttribute("style"), "--bit-clr-sec:#333333");

        component.Render(parameters => parameters.Add(p => p.Parent, (BitTheme?)null));
        Assert.AreEqual("(none)", component.Find("span").GetAttribute("data-secondary"));
        Assert.DoesNotContain("--bit-clr-sec:", component.Find("div").GetAttribute("style")!);
    }

    [TestMethod]
    public void BothThemesChangedAtOnceAreBothRead()
    {
        var parent = new BitTheme();
        parent.Color.Secondary.Main = "#222222";
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#111111";
        var component = RenderComponent<BitThemeProviderParentHost>(parameters => parameters
            .Add(p => p.Fixed, true)
            .Add(p => p.Theme, theme)
            .Add(p => p.Parent, parent));

        // A pass that changes nothing reads both.
        component.Render(parameters => parameters.Add(p => p.Theme, theme));

        theme.Color.Primary.Main = "#444444";
        parent.Color.Secondary.Main = "#555555";
        component.Render(parameters => parameters.Add(p => p.Theme, theme));

        // Back to what the parent's was: found only if the pass above took both themes' values.
        parent.Color.Secondary.Main = "#222222";
        component.Render(parameters => parameters.Add(p => p.Theme, theme));

        StringAssert.Contains(component.Find("div").GetAttribute("style"), "--bit-clr-sec:#222222");
    }

    [TestMethod]
    public void AValuePutBackIsNoticed()
    {
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#111111";
        var component = RenderComponent<BitThemeProvider>(parameters => parameters.Add(p => p.Theme, theme));

        foreach (var color in new[] { "#222222", "#111111", "#222222" })
        {
            theme.Color.Primary.Main = color;
            component.Render(parameters => parameters.Add(p => p.Theme, theme));

            StringAssert.Contains(component.Find("div").GetAttribute("style"), $"--bit-clr-pri:{color}");
        }
    }

    [TestMethod]
    public void AThemeMissingAnyOneBranchIsReadLikeAnEmptyBranch()
    {
        var branches = Branches(new BitTheme(), nameof(BitTheme)).ToList();
        Assert.IsGreaterThan(50, branches.Count);

        for (var i = 0; i < branches.Count; i++)
        {
            var theme = new BitTheme();
            var (name, clear) = Branches(theme, nameof(BitTheme)).ElementAt(i);
            clear();

            var component = Context.Render<BitThemeProvider>(parameters => parameters.Add(p => p.Theme, theme));
            Assert.AreEqual("display:contents;", component.Find("div").GetAttribute("style"), name);
        }
    }

    [TestMethod]
    public void AnUnchangedThemeCostsAboutWhatAFrozenOneDoes()
    {
        var theme = BitThemeFactory.CreateLightThemeFromSeed("#0066ff");

        var frozen = BytesOfRenders(true);
        var read = BytesOfRenders(false);

        // It was about 145 KB a render when every one of them merged the theme and built its variables.
        Assert.IsLessThan(frozen + 2048, read);

        long BytesOfRenders(bool isFrozen)
        {
            var component = Context.Render<BitThemeProvider>(parameters => parameters.Add(p => p.Theme, theme).Add(p => p.Frozen, isFrozen));
            const int renders = 20;
            var bytes = long.MaxValue;

            // The least of a few runs: a first one also pays for what is made once.
            for (var run = 0; run < 3; run++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (var i = 0; i < renders; i++) component.Render(parameters => parameters.Add(p => p.Theme, theme));
                bytes = Math.Min(bytes, (GC.GetAllocatedBytesForCurrentThread() - before) / renders);
            }

            return bytes;
        }
    }

    [TestMethod]
    public void ABranchTakenOutInPlaceIsNoticed()
    {
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#111111";
        theme.Color.Secondary.Main = "#222222";
        var component = RenderComponent<BitThemeProvider>(parameters => parameters.Add(p => p.Theme, theme));

        theme.Color.Primary = null!;
        component.Render(parameters => parameters.Add(p => p.Theme, theme));

        var style = component.Find("div").GetAttribute("style")!;
        Assert.DoesNotContain("--bit-clr-pri:", style);
        StringAssert.Contains(style, "--bit-clr-sec:#222222");
        Assert.IsNull(theme.Color.Primary, "The caller's theme was filled in.");
    }

    [TestMethod]
    public void AChangeMadeWhileFrozenIsNoticedOnceItIsNot()
    {
        var first = new BitTheme();
        first.Color.Primary.Main = "#111111";
        var second = new BitTheme();
        second.Color.Primary.Main = "#222222";

        var component = RenderComponent<BitThemeProvider>(parameters => parameters.Add(p => p.Theme, first));
        component.Render(parameters => parameters.Add(p => p.Frozen, true).Add(p => p.Theme, second));

        // The values the provider last looked at are the first theme's: the second takes them on, and is what is shown now.
        second.Color.Primary.Main = "#111111";
        component.Render(parameters => parameters.Add(p => p.Frozen, false).Add(p => p.Theme, second));

        StringAssert.Contains(component.Find("div").GetAttribute("style"), "--bit-clr-pri:#111111");
    }

    [TestMethod]
    public void AnUnchangedThemeKeepsWhatItCascades()
    {
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#111111";
        var component = RenderComponent<BitThemeProvider>(parameters => parameters.Add(p => p.Theme, theme).AddChildContent<ThemeProbeConsumer>());
        var cascaded = component.FindComponent<ThemeProbeConsumer>().Instance.Theme;

        component.Render(parameters => parameters.Add(p => p.Theme, theme));
        Assert.AreSame(cascaded, component.FindComponent<ThemeProbeConsumer>().Instance.Theme);

        theme.Color.Primary.Main = "#222222";
        component.Render(parameters => parameters.Add(p => p.Theme, theme));
        Assert.AreNotSame(cascaded, component.FindComponent<ThemeProbeConsumer>().Instance.Theme);
    }

    [TestMethod]
    public void TheUsersStyleAndAttributesFollowEveryRender()
    {
        var theme = new BitTheme();
        theme.Opacity.Disabled = "0.1";
        var component = RenderComponent<BitThemeProvider>(parameters => parameters.Add(p => p.Theme, theme));
        Assert.AreEqual("display:contents;--bit-opa-dis:0.1", component.Find("div").GetAttribute("style"));

        component.Render(parameters => parameters.AddUnmatched("STYLE", "color:red").AddUnmatched("class", "one"));
        Assert.AreEqual("display:contents;--bit-opa-dis:0.1;color:red", component.Find("div").GetAttribute("style"));
        Assert.AreEqual("one", component.Find("div").GetAttribute("class"));

        component.Render(parameters => parameters.AddUnmatched("style", "color:blue"));
        Assert.AreEqual("display:contents;--bit-opa-dis:0.1;color:blue", component.Find("div").GetAttribute("style"));

        theme.Opacity.Disabled = "0.2";
        component.Render(parameters => parameters.AddUnmatched("style", "color:blue"));
        Assert.AreEqual("display:contents;--bit-opa-dis:0.2;color:blue", component.Find("div").GetAttribute("style"));
    }

    [TestMethod]
    public void TheContentFollowsEveryRender()
    {
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#111111";
        var component = RenderComponent<BitThemeProvider>(parameters => parameters.Add(p => p.Theme, theme).AddChildContent("<p>one</p>"));

        component.Render(parameters => parameters.AddChildContent("<p>two</p>"));

        Assert.AreEqual("two", component.Find("p").TextContent);
    }

    [TestMethod]
    public void EveryTokenUnsetInPlaceIsNoticed()
    {
        var theme = new BitTheme();
        var component = RenderComponent<BitThemeProvider>(parameters => parameters.Add(p => p.Theme, theme));

        // Alone, each is the last one that was set; with others around it, it is one missing among them.
        foreach (var others in new[] { false, true })
        {
            theme.Color.Primary.Main = others ? "#111111" : null;
            theme.Opacity.Disabled = others ? "0.1" : null;
            component.Render(parameters => parameters.Add(p => p.Theme, theme));
            var before = component.Find("div").GetAttribute("style");

            var missed = new List<string>();
            foreach (var (name, set) in Tokens(theme, nameof(BitTheme)).Skip(1).SkipLast(1))
            {
                set("12px");
                component.Render(parameters => parameters.Add(p => p.Theme, theme));
                set(null);
                component.Render(parameters => parameters.Add(p => p.Theme, theme));
                if (component.Find("div").GetAttribute("style") != before) missed.Add(name);
            }

            Assert.IsEmpty(missed, $"Unset in place and not noticed: {string.Join(", ", missed)}");
        }
    }

    [TestMethod]
    public void AParentThemeIsReExposedUnderAThemeName_BeforeAndAfterALocalTheme()
    {
        var parent = new BitTheme();
        parent.Color.Secondary.Main = "#222222";
        var theme = new BitTheme();
        theme.Color.Primary.Main = "#111111";

        var component = RenderComponent<BitThemeProviderParentHost>(parameters => parameters.Add(p => p.Parent, parent).Add(p => p.ThemeName, "app"));
        AssertReExposed(parent);

        component.Render(parameters => parameters.Add(p => p.Theme, theme));
        StringAssert.Contains(component.Find("div").GetAttribute("style"), "--bit-clr-pri:#111111");
        Assert.AreEqual("#222222", component.FindComponent<CascadingValue<BitTheme?>>().FindComponents<CascadingValue<BitTheme?>>().Single().Instance.Value!.Color.Secondary.Main);

        component.Render(parameters => parameters.Add(p => p.Theme, (BitTheme?)null));
        AssertReExposed(parent);

        var other = new BitTheme();
        component.Render(parameters => parameters.Add(p => p.Parent, other));
        AssertReExposed(other);

        component.Render(parameters => parameters.Add(p => p.Theme, theme));
        StringAssert.Contains(component.Find("div").GetAttribute("style"), "--bit-clr-pri:#111111");

        void AssertReExposed(BitTheme expected)
        {
            Assert.AreEqual("display:contents", component.Find("div").GetAttribute("style"));
            Assert.AreSame(expected, component.FindComponent<CascadingValue<BitTheme?>>().FindComponents<CascadingValue<BitTheme?>>().Single().Instance.Value);
        }
    }

    [TestMethod]
    public void TheUsersStyleCanGoAgain()
    {
        var theme = new BitTheme();
        theme.Opacity.Disabled = "0.1";
        var component = RenderComponent<BitThemeProvider>(parameters => parameters.Add(p => p.Theme, theme).AddUnmatched("style", "color:red"));
        Assert.AreEqual("display:contents;--bit-opa-dis:0.1;color:red", component.Find("div").GetAttribute("style"));

        // Both change in one render: the variables, and there being a style of the user's.
        theme.Opacity.Disabled = "0.25";
        component.Render(parameters => parameters.Add(p => p.Theme, theme).Add(p => p.AdditionalAttributes, null));
        Assert.AreEqual("display:contents;--bit-opa-dis:0.25", component.Find("div").GetAttribute("style"));
    }

    [TestMethod]
    public void AProviderWithNoThemeCostsOneReferenceBesideItsParameters()
    {
        // Every provider pays for a field, and one with no theme to apply has no use for any.
        Assert.IsLessThanOrEqualTo(BytesOf<ParametersAlone>() + IntPtr.Size, BytesOf<BitThemeProvider>());

        static long BytesOf<T>() where T : new()
        {
            _ = new T();
            var bytes = long.MaxValue;
            for (var run = 0; run < 3; run++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (var i = 0; i < 100; i++) GC.KeepAlive(new T());
                bytes = Math.Min(bytes, (GC.GetAllocatedBytesForCurrentThread() - before) / 100);
            }

            return bytes;
        }
    }

    private static IEnumerable<(string Name, Action Clear)> Branches(object node, string path)
    {
        foreach (var property in node.GetType().GetProperties().Where(p => p.PropertyType.Namespace == "Bit.BlazorUI"))
        {
            var name = $"{path}.{property.Name}";
            yield return (name, () => property.SetValue(node, null));

            if (property.GetValue(node) is not { } branch) continue;
            foreach (var inner in Branches(branch, name)) yield return inner;
        }
    }

    private static IEnumerable<(string Name, Action<string?> Set)> Tokens(object node, string path)
    {
        foreach (var property in node.GetType().GetProperties())
        {
            var name = $"{path}.{property.Name}";
            if (property.PropertyType == typeof(string))
            {
                yield return (name, value => property.SetValue(node, value));
            }
            else if (property.GetValue(node) is { } branch && property.PropertyType.Namespace == "Bit.BlazorUI")
            {
                foreach (var token in Tokens(branch, name)) yield return token;
            }
        }
    }

    /// <summary>
    /// Test host that nests two providers without depending on a shared bunit fixture builder for
    /// CascadingParameter wiring. The outer provider casts its theme; the inner provider receives
    /// it via [CascadingParameter] and either layers an InnerTheme or re-cascades the parent.
    /// </summary>
    public sealed class BitThemeProviderTestHost : ComponentBase
    {
        [Parameter] public BitTheme? OuterTheme { get; set; }
        [Parameter] public BitTheme? InnerTheme { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitThemeProvider>(0);
            builder.AddAttribute(1, nameof(BitThemeProvider.Theme), OuterTheme);
            builder.AddAttribute(2, nameof(BitThemeProvider.ChildContent), (RenderFragment)(b1 =>
            {
                b1.OpenComponent<BitThemeProvider>(0);
                b1.AddAttribute(1, nameof(BitThemeProvider.Theme), InnerTheme);
                b1.AddAttribute(2, nameof(BitThemeProvider.ChildContent), (RenderFragment)(b2 =>
                {
                    b2.OpenComponent<ThemeProbeConsumer>(0);
                    b2.CloseComponent();
                }));
                b1.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    /// <summary>A provider under a theme an app cascades itself: the very instance it holds, and may change in place.</summary>
    public sealed class BitThemeProviderParentHost : ComponentBase
    {
        /// <summary>A fixed cascade does not tell the provider of the parent a second time in a pass.</summary>
        [Parameter] public bool Fixed { get; set; }
        [Parameter] public BitTheme? Parent { get; set; }
        [Parameter] public BitTheme? Theme { get; set; }
        [Parameter] public string? ThemeName { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CascadingValue<BitTheme?>>(0);
            builder.AddAttribute(1, nameof(CascadingValue<BitTheme?>.Value), Parent);
            builder.AddAttribute(2, nameof(CascadingValue<BitTheme?>.IsFixed), Fixed);
            builder.AddAttribute(3, nameof(CascadingValue<BitTheme?>.ChildContent), (RenderFragment)(b1 =>
            {
                b1.OpenComponent<BitThemeProvider>(0);
                b1.AddAttribute(1, nameof(BitThemeProvider.Theme), Theme);
                b1.AddAttribute(2, nameof(BitThemeProvider.ThemeName), ThemeName);
                b1.AddAttribute(3, nameof(BitThemeProvider.ChildContent), (RenderFragment)(b2 =>
                {
                    b2.OpenComponent<ThemeProbeConsumer>(0);
                    b2.CloseComponent();
                }));
                b1.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    /// <summary>The fields the parameters of <see cref="BitThemeProvider"/> take, and no other.</summary>
    private sealed class ParametersAlone : ComponentBase
    {
        public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }
        public RenderFragment? ChildContent { get; set; }
        public bool Frozen { get; set; }
        public string? RootElement { get; set; }
        public BitTheme? Theme { get; set; }
        public string? ThemeName { get; set; }
        public BitTheme? ParentTheme { get; set; }
    }
}
