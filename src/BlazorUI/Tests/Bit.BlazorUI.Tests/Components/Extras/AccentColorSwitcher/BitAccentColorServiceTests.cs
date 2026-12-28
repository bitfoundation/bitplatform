using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.AccentColorSwitcher;

[TestClass]
public class BitAccentColorServiceTests : BunitTestContext
{
    private BitAccentColorService GetService()
    {
        // The same registration an app gets from AddBitBlazorUIExtrasServices; the service is scoped
        // and pulls the core theme services from there.
        Context.Services.AddBitBlazorUIExtrasServices();

        return Context.Services.GetRequiredService<BitAccentColorService>();
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldStillApplyAfterDisposal()
    {
        var service = GetService();

        service.Dispose();

        // A circuit is torn down while a pick is in flight far more often than not, and the
        // transition gate is what the pick is parked on. Disposing it under the pick would turn an
        // orderly teardown into an ObjectDisposedException surfacing from the click handler that
        // started it, where nothing can handle it - so the gate outlives the service.
        await service.ApplyAsync(BitAccentColorPresets.Purple);

        Assert.AreEqual(BitAccentColorPresets.Purple, service.ActiveAccent);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldStillRestoreAfterDisposal()
    {
        // With something to restore, the restore takes the same transition gate a pick does - the
        // empty-store path returns before reaching it and would prove nothing.
        Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getPersisted", _ => true)
               .SetResult(BitAccentColorPresets.Purple.TrimStart('#'));

        var service = GetService();

        service.Dispose();

        await service.InitializeAsync(new BitAccentColorConfig { Persistence = BitAccentColorPersistence.All });

        Assert.AreEqual(BitAccentColorPresets.Purple, service.ActiveAccent);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldMakeEveryInitializeAwaitTheRestoreInFlight()
    {
        // Left unanswered on purpose: this is the window between one switcher starting the restore
        // and the stores answering it.
        var getPersisted = Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getPersisted", _ => true);

        var service = GetService();
        var config = new BitAccentColorConfig { Persistence = BitAccentColorPersistence.All };

        var first = service.InitializeAsync(config);
        // The second switcher of the app chrome, initializing from its own first render while the
        // restore above is still in flight. Returning to it here - with ActiveAccent still the
        // packaged primary - is what made it mark the default swatch active next to the one the
        // first-paint CSS had already marked from the visitor's stores.
        var second = service.InitializeAsync(config);

        Assert.IsFalse(first.IsCompleted);
        Assert.IsFalse(second.IsCompleted);

        getPersisted.SetResult(BitAccentColorPresets.Purple.TrimStart('#'));

        await Task.WhenAll(first, second);

        Assert.AreEqual(BitAccentColorPresets.Purple, service.ActiveAccent);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldRestoreAnAccentOutsideTheOfferedOnes()
    {
        // What ApplyAsync persists for an accent the app applies programmatically without offering
        // it as a swatch - and what the first-paint machinery has already painted by the time the
        // restore runs. Dropped here, the service would report the packaged primary instead, and the
        // switchers would mark its swatch active on a page painted in this accent.
        Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getPersisted", _ => true)
               .SetResult("123456");

        var service = GetService();

        await service.InitializeAsync(new BitAccentColorConfig { Persistence = BitAccentColorPersistence.All });

        Assert.AreEqual("#123456", service.ActiveAccent);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldIgnoreAPersistedValueThatIsNotHex()
    {
        // The stores are visitor-editable, so this is the tampered / stale-format case: nothing to
        // restore, and nothing that could reach BitThemeFactory.
        Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getPersisted", _ => true)
               .SetResult("not-a-color");

        var service = GetService();

        await service.InitializeAsync(new BitAccentColorConfig { Persistence = BitAccentColorPersistence.All });

        Assert.AreEqual(BitAccentColorPresets.Blue, service.ActiveAccent);
    }

    [TestMethod]
    public void BitAccentColorServiceShouldTolerateRepeatedDisposal()
    {
        var service = GetService();

        service.Dispose();
        service.Dispose();
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldIgnoreAnAppliedValueThatIsNotHex()
    {
        var service = GetService();

        await service.ApplyAsync("rebeccapurple");

        Assert.AreEqual(BitAccentColorPresets.Blue, service.ActiveAccent);
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.AccentColor.apply"),
            "A value that is not hex never reaches BitThemeFactory, nor the stores.");
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldReturnAnOfferedAccentInItsOwnSpelling()
    {
        var service = GetService();

        // A hand-edited store or a bare token resolves to the item, whose own casing keeps ActiveAccent comparable
        // by ordinal equality.
        await service.ApplyAsync(BitAccentColorPresets.Purple.TrimStart('#').ToUpperInvariant());

        Assert.AreEqual(BitAccentColorPresets.Purple, service.ActiveAccent);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldCanonicalizeAnAccentOutsideTheOfferedOnes()
    {
        var service = GetService();

        await service.ApplyAsync("ABCDEF");

        // The #-prefixed lower-case form is what BitThemeFactory requires.
        Assert.AreEqual("#abcdef", service.ActiveAccent);

        var apply = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.AccentColor.apply");
        Assert.AreEqual("abcdef", apply.Arguments[0]);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldRaiseAccentChangedOncePerApply()
    {
        var service = GetService();

        var raised = 0;
        service.AccentChanged += (_, _) => raised++;

        await service.ApplyAsync(BitAccentColorPresets.Purple);
        await service.ApplyAsync(BitAccentColorPresets.Green);

        Assert.AreEqual(2, raised);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldClearRatherThanApplyTheNeutralAccent()
    {
        var service = GetService();

        await service.ApplyAsync(BitAccentColorPresets.Purple);
        await service.ApplyAsync(BitAccentColorPresets.Blue);

        Assert.AreEqual(BitAccentColorPresets.Blue, service.ActiveAccent);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.AccentColor.apply"));
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.AccentColor.clear"),
            "The packaged primary reproduces the packaged palette, so the overrides, the attribute and the stores are cleared instead of ~280 properties being pushed across interop.");
    }

    [TestMethod,
        DataRow(BitAccentColorFirstPaintStrategy.None, false, false),
        DataRow(BitAccentColorFirstPaintStrategy.StaticCss, true, false),
        DataRow(BitAccentColorFirstPaintStrategy.StoredCss, true, true)]
    public async Task BitAccentColorServiceShouldApplyPerTheConfiguredFirstPaintStrategy(BitAccentColorFirstPaintStrategy strategy, bool setsAttribute, bool keepsSnapshot)
    {
        var service = GetService();

        await service.InitializeAsync(new BitAccentColorConfig { FirstPaintStrategy = strategy, Persistence = BitAccentColorPersistence.All });
        await service.ApplyAsync(BitAccentColorPresets.Purple);

        var apply = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.AccentColor.apply");

        Assert.AreEqual(BitAccentColorPresets.Purple.TrimStart('#').ToLowerInvariant(), apply.Arguments[0]);
        Assert.AreEqual(setsAttribute, apply.Arguments[3], "Only a CSS strategy keys the first paint on the bit-accent root attribute.");
        Assert.AreEqual(BitAccentColorSsr.Version, apply.Arguments[2]);
        Assert.AreEqual((int)BitAccentColorPersistence.All, apply.Arguments[4]);

        if (keepsSnapshot)
        {
            var css = apply.Arguments[1] as string;
            Assert.IsNotNull(css, "StoredCss keeps a snapshot of the generated palette for the inline head script to inject pre-paint.");
            StringAssert.Contains(css, "--bit-clr-pri:");
        }
        else
        {
            Assert.IsNull(apply.Arguments[1], $"{strategy} keeps no palette snapshot.");
        }
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldFixTheConfigurationWithTheFirstInitialize()
    {
        var service = GetService();

        await service.InitializeAsync(new BitAccentColorConfig { FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StaticCss, Persistence = BitAccentColorPersistence.Cookie });
        // A second, differently configured caller must not tear down what the first one set up.
        await service.InitializeAsync(new BitAccentColorConfig { FirstPaintStrategy = BitAccentColorFirstPaintStrategy.None, Persistence = BitAccentColorPersistence.None });

        await service.ApplyAsync(BitAccentColorPresets.Purple);

        var apply = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.AccentColor.apply");
        Assert.AreEqual(true, apply.Arguments[3]);
        Assert.AreEqual((int)BitAccentColorPersistence.Cookie, apply.Arguments[4]);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldReadThePersistedAccentWithTheConfiguredStores()
    {
        var service = GetService();

        await service.InitializeAsync(new BitAccentColorConfig { Persistence = BitAccentColorPersistence.LocalStorage });

        var read = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.AccentColor.getPersisted");
        Assert.AreEqual((int)BitAccentColorPersistence.LocalStorage, read.Arguments[0],
            "Only the stores the persistence flags enable are read, so a cookie left by an earlier configuration cannot restore an accent.");
    }

    [TestMethod]
    public void BitAccentColorServiceShouldSeedTheAccentFromThePrerender()
    {
        var service = GetService();

        var raised = 0;
        service.AccentChanged += (_, _) => raised++;

        service.SeedFromPrerender(BitAccentColorPresets.Purple.TrimStart('#'));

        Assert.AreEqual(BitAccentColorPresets.Purple, service.ActiveAccent);
        Assert.AreEqual(1, raised);
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count, "Seeding marks the swatch; painting is the first-paint machinery's.");

        // Seeding the accent already active changes nothing and announces nothing.
        service.SeedFromPrerender(BitAccentColorPresets.Purple);
        Assert.AreEqual(1, raised);
    }

    [TestMethod,
        DataRow(null),
        DataRow(""),
        DataRow("not-a-color"),
        DataRow("12345")]
    public void BitAccentColorServiceShouldIgnoreASeedThatIsNotHex(string? seed)
    {
        var service = GetService();

        var raised = 0;
        service.AccentChanged += (_, _) => raised++;

        service.SeedFromPrerender(seed);

        Assert.AreEqual(BitAccentColorPresets.Blue, service.ActiveAccent);
        Assert.AreEqual(0, raised);
    }

    [TestMethod]
    public void BitAccentColorServiceShouldSeedAnAccentOutsideTheOfferedOnes()
    {
        // A layout seeds before any switcher installs its accent list, so the seed is validated as hex only.
        var service = GetService();

        service.SeedFromPrerender("#ABCDEF");

        Assert.AreEqual("#abcdef", service.ActiveAccent);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldIgnoreASeedOnceTheStoresHaveBeenRead()
    {
        var service = GetService();

        await service.InitializeAsync();

        // A (possibly stale) cascaded value arriving after the interactive restore must not undo it.
        service.SeedFromPrerender(BitAccentColorPresets.Purple);

        Assert.AreEqual(BitAccentColorPresets.Blue, service.ActiveAccent);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldRestoreFromTheCustomStoreAheadOfTheWebStores()
    {
        var store = new FakeStore { Accent = BitAccentColorPresets.Green };
        Context.Services.AddSingleton<IBitAccentColorStore>(store);
        Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getPersisted", _ => true).SetResult(BitAccentColorPresets.Purple);

        var service = GetService();

        await service.InitializeAsync(new BitAccentColorConfig { Persistence = BitAccentColorPersistence.All });

        Assert.AreEqual(BitAccentColorPresets.Green, service.ActiveAccent);
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.AccentColor.getPersisted"),
            "The app-owned copy outranks the web stores, which may lag behind it; they are not even read.");
    }

    [TestMethod,
        DataRow(null),
        DataRow("")]
    public async Task BitAccentColorServiceShouldFallBackToTheWebStoresWhenTheCustomStoreHasNothing(string? stored)
    {
        Context.Services.AddSingleton<IBitAccentColorStore>(new FakeStore { Accent = stored });
        Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getPersisted", _ => true).SetResult(BitAccentColorPresets.Purple);

        var service = GetService();

        await service.InitializeAsync(new BitAccentColorConfig { Persistence = BitAccentColorPersistence.All });

        Assert.AreEqual(BitAccentColorPresets.Purple, service.ActiveAccent);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldFallBackToTheWebStoresWhenTheCustomStoreThrows()
    {
        Context.Services.AddSingleton<IBitAccentColorStore>(new FakeStore { Throws = true });
        Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getPersisted", _ => true).SetResult(BitAccentColorPresets.Purple);

        var service = GetService();

        await service.InitializeAsync(new BitAccentColorConfig { Persistence = BitAccentColorPersistence.All });

        Assert.AreEqual(BitAccentColorPresets.Purple, service.ActiveAccent, "Losing the app's copy is never an error the app sees.");
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldMirrorEveryApplyIntoTheCustomStore()
    {
        var store = new FakeStore();
        Context.Services.AddSingleton<IBitAccentColorStore>(store);

        var service = GetService();

        // Written independently of the persistence flags: None here, and the store still takes it.
        await service.InitializeAsync(new BitAccentColorConfig { Persistence = BitAccentColorPersistence.None });

        await service.ApplyAsync(BitAccentColorPresets.Purple);
        Assert.AreEqual(BitAccentColorPresets.Purple, store.Accent);
        Assert.AreEqual(0, store.Removals);

        // The packaged primary is stored as "no preference" rather than as a value.
        await service.ApplyAsync(BitAccentColorPresets.Blue);
        Assert.IsNull(store.Accent);
        Assert.AreEqual(1, store.Removals);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldStillApplyWhenTheCustomStoreFailsToWrite()
    {
        Context.Services.AddSingleton<IBitAccentColorStore>(new FakeStore { Throws = true });

        var service = GetService();

        await service.ApplyAsync(BitAccentColorPresets.Purple);

        Assert.AreEqual(BitAccentColorPresets.Purple, service.ActiveAccent);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.AccentColor.apply"));
    }

    [TestMethod,
        DataRow("fluent-light", false),
        DataRow("fluent-dark", true)]
    public async Task BitAccentColorServiceShouldApplyTheTokensTheAppDerives(string themeName, bool expectedDark)
    {
        Context.JSInterop.Setup<string?>("BitBlazorUI.Theme.get").SetResult(themeName);

        var calls = new List<(string Seed, bool IsDark)>();
        var tokens = new Dictionary<string, string> { ["--bit-clr-pri"] = "#65558f", ["--app-role"] = "#e8def8" };

        var service = GetService();
        await service.InitializeAsync(new BitAccentColorConfig
        {
            DeriveTokens = context =>
            {
                calls.Add((context.Seed, context.IsDark));
                return tokens;
            }
        });

        await service.ApplyAsync(BitAccentColorPresets.Purple);

        Assert.AreEqual((BitAccentColorPresets.Purple.ToLowerInvariant(), expectedDark), calls.Single());

        var applied = GetAppliedTokens();
        Assert.AreEqual("#65558f", applied["--bit-clr-pri"]);
        Assert.AreEqual("#e8def8", applied["--app-role"]);
        Assert.IsFalse(applied.ContainsKey("--bit-clr-bg-pri"), "The derived tokens replace the generated palette, so a token left out keeps the stylesheet's value.");
        // Applied below :root, so an alias of a re-valued token has to be re-declared next to it.
        Assert.AreEqual("var(--bit-clr-pri)", applied[BitCss.Var.Semantic.AccentPrimary]);

        Assert.AreEqual(2, tokens.Count, "The app's own dictionary is never written to.");
    }

    [TestMethod,
        DataRow("abc", "#aabbcc"),
        DataRow("ABCDEF", "#abcdef")]
    public async Task BitAccentColorServiceShouldHandTheDerivationASixDigitHex(string accent, string expected)
    {
        string? received = null;

        var service = GetService();
        await service.InitializeAsync(new BitAccentColorConfig
        {
            DeriveTokens = context =>
            {
                received = context.Seed;
                return new Dictionary<string, string>();
            }
        });

        await service.ApplyAsync(accent);

        Assert.AreEqual(expected, received);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldSnapshotTheTokensTheAppDerives()
    {
        var service = GetService();
        await service.InitializeAsync(new BitAccentColorConfig
        {
            FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StoredCss,
            Persistence = BitAccentColorPersistence.All,
            DeriveTokens = static context => new Dictionary<string, string> { ["--bit-clr-pri"] = context.IsDark ? "#cfbdfe" : "#65558f" }
        });

        await service.ApplyAsync(BitAccentColorPresets.Purple);

        var apply = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.AccentColor.apply");
        Assert.AreEqual(
            $":root:root[{BitThemeAttributeNames.Theme}$=dark]{{--bit-clr-pri:#cfbdfe;}}:root:root:not([{BitThemeAttributeNames.Theme}$=dark]){{--bit-clr-pri:#65558f;}}",
            apply.Arguments[1],
            "The snapshot paints the next load, so it has to carry what the runtime applies.");
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldNotDeriveTheNeutralAccent()
    {
        var calls = 0;

        var service = GetService();
        await service.InitializeAsync(new BitAccentColorConfig
        {
            DeriveTokens = _ =>
            {
                calls++;
                return new Dictionary<string, string>();
            }
        });

        await service.ApplyAsync(BitAccentColorPresets.Blue);

        Assert.AreEqual(0, calls);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.AccentColor.clear"));
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldApplyTheRegisteredDerivationBeforeInitialization()
    {
        Context.Services.AddBitBlazorUIExtrasServices(accentColor: options =>
            options.DeriveTokens = static _ => new Dictionary<string, string> { ["--bit-clr-pri"] = "#65558f" });

        // An app with a color picker of its own and no switcher on the page never initializes the service.
        await Context.Services.GetRequiredService<BitAccentColorService>().ApplyAsync(BitAccentColorPresets.Purple);

        var applied = GetAppliedTokens();
        Assert.AreEqual("#65558f", applied["--bit-clr-pri"]);
        Assert.IsFalse(applied.ContainsKey("--bit-clr-bg-pri"));
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldNotKeepTheRegisteredDerivationUnderAnExplicitConfig()
    {
        Context.Services.AddBitBlazorUIExtrasServices(accentColor: options =>
            options.DeriveTokens = static _ => new Dictionary<string, string> { ["--bit-clr-pri"] = "#65558f" });

        var service = Context.Services.GetRequiredService<BitAccentColorService>();
        await service.InitializeAsync(new BitAccentColorConfig());
        await service.ApplyAsync(BitAccentColorPresets.Purple);

        Assert.IsTrue(GetAppliedTokens().ContainsKey("--bit-clr-bg-pri"), "An explicit config outranks the registered one as a whole.");
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldApplyTheFactoryPaletteForADerivationThatReturnsNull()
    {
        var service = GetService();
        await service.InitializeAsync(new BitAccentColorConfig { DeriveTokens = static _ => null });

        await service.ApplyAsync(BitAccentColorPresets.Purple);

        var applied = GetAppliedTokens();
        foreach (var (name, value) in BitThemeUtilities.ToCssVariables(BitThemeFactory.CreateLightThemeFromSeed(BitAccentColorPresets.Purple)))
        {
            Assert.AreEqual(value, applied[name], name);
        }
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldApplyNothingForADerivationThatReturnsNoTokens()
    {
        var service = GetService();
        await service.InitializeAsync(new BitAccentColorConfig { DeriveTokens = static _ => new Dictionary<string, string>() });

        await service.ApplyAsync(BitAccentColorPresets.Purple);

        Assert.AreEqual(BitAccentColorPresets.Purple, service.ActiveAccent);
        Assert.AreEqual(0, GetAppliedTokens().Count);
    }

    [TestMethod,
        DataRow("material", "material"),
        DataRow("glass", "glass"),
        DataRow("Material", null),
        DataRow("fluent2", null),
        DataRow(null, null)]
    public async Task BitAccentColorServiceShouldDeriveForTheDesignSystemOfThePage(string? attributeValue, string? expected)
    {
        Context.JSInterop.Setup<string?>("BitBlazorUI.Theme.get").SetResult("fluent2-dark");
        Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getRootAttribute", "data-design-system").SetResult(attributeValue);

        var contexts = new List<BitAccentColorDerivationContext>();

        var service = GetService();
        await service.InitializeAsync(new BitAccentColorConfig
        {
            DesignSystemAttribute = "data-design-system",
            DesignSystems = ["material", "glass"],
            DeriveTokens = context =>
            {
                contexts.Add(context);
                return null;
            }
        });

        await service.ApplyAsync(BitAccentColorPresets.Purple);

        var context = contexts.Single();
        Assert.AreEqual(expected, context.DesignSystem, "The first-paint CSS has no rules of its own for a value that is not listed, so the runtime cannot either.");
        Assert.AreEqual("fluent2-dark", context.ThemeName);
        Assert.IsTrue(context.IsDark);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldNotReadTheDesignSystemWhenNoneAreToldApart()
    {
        var service = GetService();
        await service.InitializeAsync(new BitAccentColorConfig { DesignSystemAttribute = "data-design-system", DeriveTokens = static _ => null });

        await service.ApplyAsync(BitAccentColorPresets.Purple);

        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.AccentColor.getRootAttribute"));
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldSnapshotEveryDesignSystem()
    {
        Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getRootAttribute", "data-design-system").SetResult("glass");

        var service = GetService();
        await service.InitializeAsync(new BitAccentColorConfig
        {
            FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StoredCss,
            Persistence = BitAccentColorPersistence.All,
            DesignSystemAttribute = "data-design-system",
            DesignSystems = ["material", "glass"],
            DeriveTokens = static context => new Dictionary<string, string> { ["--ds"] = context.DesignSystem ?? "none" }
        });

        await service.ApplyAsync(BitAccentColorPresets.Purple);

        var css = (string)Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.AccentColor.apply").Arguments[1]!;
        foreach (var name in new[] { "material", "glass", "none" })
        {
            StringAssert.Contains(css, $"{{--ds:{name};}}", "The pages of every design system share the one snapshot of their origin.");
        }
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldStampTheSnapshotWithTheVersionOfTheDerivation()
    {
        var service = GetService();
        await service.InitializeAsync(new BitAccentColorConfig
        {
            FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StoredCss,
            Persistence = BitAccentColorPersistence.All,
            DeriveTokens = static _ => new Dictionary<string, string> { ["--bit-clr-pri"] = "#65558f" },
            DeriveTokensVersion = "shop-2",
        });

        await service.ApplyAsync(BitAccentColorPresets.Purple);

        var apply = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.AccentColor.apply");
        Assert.AreEqual($"{BitAccentColorSsr.Version}+shop-2", apply.Arguments[2]);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldDeriveAgainForTheOtherScheme()
    {
        var calls = new List<(string Seed, bool IsDark)>();

        var service = GetService();
        await service.InitializeAsync(RecordingConfig(calls));
        await service.ApplyAsync(BitAccentColorPresets.Purple);

        RaiseThemeChanged("fluent-dark", "fluent-light");

        var seed = BitAccentColorPresets.Purple.ToLowerInvariant();
        CollectionAssert.AreEqual(new[] { (seed, false), (seed, true) }, calls);
        Assert.AreEqual(2, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Theme.applyTheme"));
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldNotDeriveTheNeutralAccentPickedWhileASchemeSwitchWaits()
    {
        var calls = new List<(string Seed, bool IsDark)>();
        // Left unanswered on purpose: the first pick holds the transition gate until the browser answers it.
        var applyTheme = Context.JSInterop.SetupVoid("BitBlazorUI.Theme.applyTheme", _ => true);

        var service = GetService();
        await service.InitializeAsync(RecordingConfig(calls));

        var purple = service.ApplyAsync(BitAccentColorPresets.Purple);
        RaiseThemeChanged("fluent-dark", "fluent-light");
        var blue = service.ApplyAsync(BitAccentColorPresets.Blue);

        applyTheme.SetVoidResult();
        await Task.WhenAll(purple, blue);

        Assert.AreEqual((BitAccentColorPresets.Purple.ToLowerInvariant(), false), calls.Single(),
            "The scheme switch finds the neutral accent once it gets the gate, and has nothing to derive for it.");
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.AccentColor.clear"));
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldDeriveAgainWhenThePageChangesItsDesignSystemMeanwhile()
    {
        var designSystem = Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getRootAttribute", "data-design-system").SetResult("material");

        var derived = new List<string?>();
        var service = GetService();
        await service.InitializeAsync(DesignSystemsConfig(derived, () => designSystem.SetResult("glass")));

        await service.ApplyAsync(BitAccentColorPresets.Purple);

        CollectionAssert.AreEqual(new[] { "material", "glass" }, derived, "The tokens painted last have to be those of the page's own design system.");
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldNotWaitForTheDesignSystemOnASchemeSwitch()
    {
        Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getRootAttribute", "data-design-system").SetResult("material");

        var derived = new List<string?>();
        var service = GetService();
        await service.InitializeAsync(DesignSystemsConfig(derived));
        await service.ApplyAsync(BitAccentColorPresets.Purple);

        // Left unanswered on purpose: the round trip the old scheme's colors would stay on screen for.
        var read = Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getRootAttribute", "data-design-system");
        RaiseThemeChanged("fluent-dark", "fluent-light");
        CollectionAssert.AreEqual(new[] { "material", "material" }, derived);

        read.SetResult("glass");
        // Queued behind the reapply, which nothing hands out: the answer above resumes it on another thread.
        await service.ReapplyAsync();
        CollectionAssert.AreEqual(new[] { "material", "material", "glass", "glass" }, derived);
        Assert.AreEqual(4, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Theme.applyTheme"));
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldReapplyForAnotherDesignSystemWithoutTouchingTheStores()
    {
        var designSystem = Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getRootAttribute", "data-design-system").SetResult("material");

        var derived = new List<string?>();
        var service = GetService();
        await service.InitializeAsync(DesignSystemsConfig(derived));
        await service.ApplyAsync(BitAccentColorPresets.Purple);

        var changes = 0;
        service.AccentChanged += (_, _) => changes++;
        designSystem.SetResult("glass");
        await service.ReapplyAsync();

        Assert.AreEqual("glass", derived[^1]);
        Assert.AreEqual(0, changes);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.AccentColor.apply"), "Only the pick writes the stores.");
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldNotClearTheStoredAccentWhenReappliedBeforeTheRestore()
    {
        var service = GetService();

        await service.ReapplyAsync();

        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier is "BitBlazorUI.AccentColor.clear" or "BitBlazorUI.AccentColor.apply" or "BitBlazorUI.Theme.applyTheme"));
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldReapplyOnlyOnceTheRestoreInFlightIsDone()
    {
        var getPersisted = Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getPersisted", _ => true);

        var service = GetService();
        _ = service.InitializeAsync(new BitAccentColorConfig { Persistence = BitAccentColorPersistence.All });

        var reapply = service.ReapplyAsync();
        Assert.IsFalse(reapply.IsCompleted);

        getPersisted.SetResult(BitAccentColorPresets.Purple.TrimStart('#'));
        await reapply;

        Assert.AreEqual(2, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Theme.applyTheme"));
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldApplyAgainAfterAnEnhancedNavigation()
    {
        var designSystem = Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getRootAttribute", "data-design-system").SetResult("material");

        var derived = new List<string?>();
        var service = GetService();
        await service.InitializeAsync(DesignSystemsConfig(derived));
        await service.ApplyAsync(BitAccentColorPresets.Purple);
        await service.ApplyAsync(BitAccentColorPresets.Green);

        // Plays the part of the client script, which is handed the one receiver.
        var reference = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.AccentColor.registerDotNetNotifier").Arguments[0]!;
        var receiver = reference.GetType().GetProperty("Value")!.GetValue(reference)!;
        designSystem.SetResult("glass");
        await (Task)receiver.GetType().GetMethod("NotifyEnhancedLoad")!.Invoke(receiver, null)!;

        Assert.AreEqual("glass", derived[^1]);
        Assert.AreEqual(2, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.AccentColor.apply"));
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldNotHandADerivationTheDesignSystemOfAnother()
    {
        var read = Context.JSInterop.Setup<string?>("BitBlazorUI.AccentColor.getRootAttribute", "data-design-system");

        var registered = new List<string?>();
        var explicitly = new List<string?>();
        Context.Services.AddBitBlazorUIExtrasServices(accentColor: options =>
        {
            options.DesignSystemAttribute = "data-design-system";
            options.DesignSystems = ["material"];
            options.DeriveTokens = context => { registered.Add(context.DesignSystem); return null; };
        });
        var service = Context.Services.GetRequiredService<BitAccentColorService>();

        var apply = service.ApplyAsync(BitAccentColorPresets.Purple);
        var initialize = service.InitializeAsync(new BitAccentColorConfig
        {
            DesignSystemAttribute = "data-design-system",
            DesignSystems = ["glass"],
            DeriveTokens = context => { explicitly.Add(context.DesignSystem); return null; }
        });

        read.SetResult("material");
        await Task.WhenAll(apply, initialize);

        Assert.IsTrue(registered.Concat(explicitly).Any());
        Assert.IsTrue(registered.All(d => d is "material"));
        Assert.IsTrue(explicitly.All(d => d is null), "It never listed the design system of the page.");
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldReportAMalformedDesignSystemAttributeRatherThanThrow()
    {
        var log = TestMisuseLog.AddTo(Context.Services);

        var derived = new List<string?>();
        var config = DesignSystemsConfig(derived);
        config.DesignSystemAttribute = "data:ds";

        var service = GetService();
        await service.InitializeAsync(config);
        await service.ApplyAsync(BitAccentColorPresets.Purple);

        Assert.IsNull(derived.Single());
        StringAssert.Contains(log.Warnings.Single(), "data:ds");
    }

    private static BitAccentColorConfig DesignSystemsConfig(List<string?> derived, Action? whileDeriving = null) => new()
    {
        DesignSystemAttribute = "data-design-system",
        DesignSystems = ["material", "glass"],
        DeriveTokens = context =>
        {
            derived.Add(context.DesignSystem);
            whileDeriving?.Invoke();
            return new Dictionary<string, string> { ["--ds"] = context.DesignSystem ?? "none" };
        }
    };

    private static BitAccentColorConfig RecordingConfig(List<(string Seed, bool IsDark)> calls) => new()
    {
        DeriveTokens = context =>
        {
            calls.Add((context.Seed, context.IsDark));
            return new Dictionary<string, string> { ["--bit-clr-pri"] = context.IsDark ? "#cfbdfe" : "#65558f" };
        }
    };

    /// <summary>Plays the part of the theme script reporting a change of the document's theme.</summary>
    private void RaiseThemeChanged(string newTheme, string oldTheme)
    {
        typeof(BitThemeNotifications).GetMethod("Raise", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(Context.Services.GetRequiredService<BitThemeNotifications>(), [newTheme, oldTheme]);
    }

    [TestMethod]
    public async Task BitAccentColorServiceShouldApplyTheFactoryPaletteWithoutADerivation()
    {
        var service = GetService();

        await service.ApplyAsync(BitAccentColorPresets.Purple);

        var applied = GetAppliedTokens();
        foreach (var (name, value) in BitThemeUtilities.ToCssVariables(BitThemeFactory.CreateLightThemeFromSeed(BitAccentColorPresets.Purple)))
        {
            Assert.AreEqual(value, applied[name], name);
        }
    }

    private IReadOnlyDictionary<string, string> GetAppliedTokens()
    {
        var invocation = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.Theme.applyTheme");

        return (IReadOnlyDictionary<string, string>)invocation.Arguments[0]!;
    }

    private sealed class FakeStore : IBitAccentColorStore
    {
        public string? Accent { get; set; }
        public bool Throws { get; set; }
        public int Removals { get; private set; }

        public Task<string?> GetAccentAsync()
        {
            if (Throws) throw new System.InvalidOperationException("store down");
            return Task.FromResult(Accent);
        }

        public Task SetAccentAsync(string accent)
        {
            if (Throws) throw new System.InvalidOperationException("store down");
            Accent = accent;
            return Task.CompletedTask;
        }

        public Task RemoveAccentAsync()
        {
            if (Throws) throw new System.InvalidOperationException("store down");
            Accent = null;
            Removals++;
            return Task.CompletedTask;
        }
    }
}
