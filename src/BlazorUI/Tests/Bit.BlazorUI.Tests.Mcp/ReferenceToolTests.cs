using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bit.BlazorUI.Tests.Mcp.Infrastructure;

namespace Bit.BlazorUI.Tests.Mcp;

/// <summary>
/// The three reference tools that are not about a component: the type lookup, the setup guide and
/// the theming reference.
/// <para>
/// Each answers from a different source - reflection over the loaded assemblies, hand-written
/// prose, and a page rendered by the real components - so each has its own way of going quietly
/// blank. The assertions are on the facts that would be wrong if it had.
/// </para>
/// </summary>
[TestClass]
public class ReferenceToolTests : McpTestBase
{
    [TestMethod]
    public async Task An_enum_answers_with_every_value_and_what_it_means()
    {
        var answer = await CallAsync("GetBitBlazorUIType", new { typeName = "BitColor" });

        var values = TableRows(answer, "| Name | Value | Description |");

        using var scope = Assert.Scope();

        StringAssert.StartsWith(answer, "# BitColor");
        Assert.IsGreaterThan(10, values.Length, "BitColor lost most of its values.");

        foreach (var row in values)
        {
            Assert.IsNotEmpty(row[0], "An enum value has no name.");
            Assert.IsNotEmpty(row[2], $"BitColor.{row[0]} has no description, so the XML documentation is not being read.");
        }
    }

    [TestMethod]
    public async Task A_type_resolves_with_or_without_its_prefix_and_its_generic_arguments()
    {
        using var scope = Assert.Scope();

        foreach (var typed in new[] { "BitVariant", "Variant", "BitDropdownItem<TValue>", "BitModalService" })
        {
            var answer = await CallAsync("GetBitBlazorUIType", new { typeName = typed });

            Assert.DoesNotContain("has no public type called", answer, $"'{typed}' did not resolve.");
        }
    }

    /// <summary>
    /// A method is written the way C# declares it - with its parameter names, the <c>?</c> on a reference
    /// it accepts null for, and each default as it is typed (<c>false</c>, not <c>False</c>) - because that
    /// is what decides which of its arguments a call can leave out.
    /// </summary>
    [TestMethod]
    public async Task A_method_is_written_with_its_parameter_names_and_defaults()
    {
        var answer = await CallAsync("GetBitBlazorUIType", new { typeName = "BitCascadingValueList" });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "void Add(object? value, Type valueType, string? name = null, bool isFixed = false, bool enabled = true)");
        Assert.DoesNotContain("= False", answer, "A bool default is written as .NET prints it rather than as C# declares it.");
        Assert.DoesNotContain("= True", answer, "A bool default is written as .NET prints it rather than as C# declares it.");
    }

    [TestMethod]
    public async Task A_dotted_name_reaches_a_nested_token_catalog()
    {
        var answer = await CallAsync("GetBitBlazorUIType", new { typeName = "BitCss.Var.Color.Primary" });

        using var scope = Assert.Scope();

        StringAssert.StartsWith(answer, "# BitCss.Var.Color.Primary");
        StringAssert.Contains(answer, "--bit-clr-pri", "The CSS custom property the constant holds is missing, and it is the value the whole type exists for.");
    }

    [TestMethod]
    public async Task A_token_catalog_names_the_branches_it_is_organised_into()
    {
        // BitCss holds no constants of its own - it is nothing but nested static classes - so an
        // answer that only listed them beside a constants table left the whole tree unreachable.
        var root = await CallAsync("GetBitBlazorUIType", new { typeName = "BitCss" });

        using var scope = Assert.Scope();

        StringAssert.Contains(root, "`BitCss.Var`", "BitCss does not name the branches it is organised into.");
        StringAssert.Contains(root, "`BitCss.Class`");

        // And every branch it names is a name the same tool resolves: the path is the full dotted
        // one and not the CLR simple name, which would send a caller to a different type entirely.
        var branch = await CallAsync("GetBitBlazorUIType", new { typeName = "BitCss.Var.Color" });

        StringAssert.Contains(branch, "`BitCss.Var.Color.Primary`", "A nested branch is named by its simple name, which does not resolve.");

        var leaf = await CallAsync("GetBitBlazorUIType", new { typeName = "BitCss.Var.Color.Primary" });

        Assert.DoesNotContain("has no public type called", leaf, "A path the answer above printed does not resolve.");
    }

    [TestMethod]
    public async Task A_short_dotted_name_answers_under_the_path_that_resolves()
    {
        // The Bit prefix is optional on the way in, but what comes back is what a caller pastes
        // into the next call, so it carries the name the type actually has.
        var answer = await CallAsync("GetBitBlazorUIType", new { typeName = "Css.Var.Color" });

        StringAssert.StartsWith(answer, "# BitCss.Var.Color");
    }

    [TestMethod]
    public async Task The_type_listing_leaves_out_what_a_component_documents_and_says_so()
    {
        var listing = await CallAsync("GetBitBlazorUIType");

        using var scope = Assert.Scope();

        StringAssert.Contains(listing, "## enum");
        StringAssert.Contains(listing, "`BitColor`");

        // A type named after a component is read in that component's context, and the listing says
        // where rather than repeating it - it names one as an example, so the assertion is about the
        // list rather than about the prose above it.
        Assert.DoesNotContain("- `BitButtonClassStyles`", listing);
        StringAssert.Contains(listing, "GetBitBlazorUIComponent");

        // Anything it leaves out is counted, not silently dropped.
        StringAssert.Contains(listing, "not listed here");

        // "Referenced by a component" is a test on the name, not on the characters: BitLink names
        // no Link parameter, and a substring test listed the Assets component under it.
        Assert.DoesNotContain("- `Link`", listing,
            "A component nothing takes as a parameter is listed because its name sits inside another one.");
    }

    [TestMethod]
    public async Task A_two_thousand_name_catalog_is_summarised_rather_than_dumped()
    {
        var answer = await CallAsync("GetBitBlazorUIType", new { typeName = "BitIconName" });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "FindBitBlazorUIIcons", "BitIconName does not point at the tool that searches it.");
        Assert.IsLessThan(20_000, answer.Length, "BitIconName answered with something close to all two thousand names.");
    }

    [TestMethod]
    [DataRow("web-app")]
    [DataRow("standalone-wasm")]
    [DataRow("server")]
    [DataRow("hybrid")]
    public async Task Every_hosting_model_has_a_guide_with_the_four_things_that_fail_silently(string hostingModel)
    {
        var answer = await CallAsync("GetBitBlazorUISetupGuide", new { hostingModel });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "dotnet add package Bit.BlazorUI");
        StringAssert.Contains(answer, "@using Bit.BlazorUI");
        StringAssert.Contains(answer, "AddBitBlazorUIServices");
        StringAssert.Contains(answer, "_content/Bit.BlazorUI/styles/bit.blazorui.css");
        StringAssert.Contains(answer, "_content/Bit.BlazorUI/scripts/bit.blazorui.js");

        // The optional packages, with the whole of what each one takes rather than a mention.
        StringAssert.Contains(answer, "Bit.BlazorUI.Extras");
        StringAssert.Contains(answer, "Bit.BlazorUI.AI");
        StringAssert.Contains(answer, "Bit.BlazorUI.Icons");
        StringAssert.Contains(answer, "Bit.BlazorUI.Legacy");

        // And the check that proves it worked.
        StringAssert.Contains(answer, "## Verify");
    }

    /// <summary>
    /// 'wasm' is a Blazor Web App on InteractiveWebAssembly in every bit library's setup guide, so an agent that sets up
    /// two of them with that value must not get the files of a standalone app from this one.
    /// </summary>
    [TestMethod]
    [DataRow("wasm", "web-app")]
    [DataRow("InteractiveWebAssembly", "web-app")]
    [DataRow("blazorwasm", "standalone-wasm")]
    [DataRow("standalone", "standalone-wasm")]
    [DataRow("Blazor WebAssembly", "standalone-wasm")]
    [DataRow("Blazor Web App", "web-app")]
    [DataRow("InteractiveServer", "server")]
    [DataRow("Blazor Hybrid", "hybrid")]
    public async Task The_setup_guide_reads_wasm_as_a_web_app(string spelling, string hostingModel)
    {
        var expected = await CallAsync("GetBitBlazorUISetupGuide", new { hostingModel });
        var answer = await CallAsync("GetBitBlazorUISetupGuide", new { hostingModel = spelling });

        Assert.AreEqual(expected, answer);
    }

    [TestMethod]
    public async Task The_setup_guide_says_which_hosting_models_may_use_singletons()
    {
        using var scope = Assert.Scope();

        var server = await CallAsync("GetBitBlazorUISetupGuide", new { hostingModel = "server" });
        StringAssert.Contains(server, "trySingleton", "The Blazor Server guide does not warn about singleton services leaking across circuits.");

        var wasm = await CallAsync("GetBitBlazorUISetupGuide", new { hostingModel = "standalone-wasm" });
        StringAssert.Contains(wasm, "trySingleton: true");

        var webApp = await CallAsync("GetBitBlazorUISetupGuide", new { hostingModel = "web-app" });
        StringAssert.Contains(webApp, "both", "The Blazor Web App guide does not say the services go in both containers.");
    }

    [TestMethod]
    public async Task The_theming_index_lists_the_chapters_it_can_return()
    {
        var index = await CallAsync("GetBitBlazorUIThemingGuide");

        using var scope = Assert.Scope();

        // Rendered from the site's own page, so a failure to render answers as prose saying where
        // the page is - which is a pass for the tool and a fail for this assertion.
        Assert.DoesNotContain("could not be rendered", index, "The theming page did not render on the server.");

        StringAssert.StartsWith(index, "# Theming");
        StringAssert.Contains(index, "--bit-*");

        foreach (var chapter in new[] { "Design tokens", "Presets", "The C# API", "Server-side rendering" })
        {
            StringAssert.Contains(index, $"**{chapter}**", $"The theming index has no '{chapter}' chapter.");
        }

        // The closing block every page carries is not part of the reference.
        Assert.DoesNotContain("**Feedback**", index);
    }

    [TestMethod]
    public async Task A_theming_chapter_answers_with_that_chapter_and_a_sub_heading_resolves_too()
    {
        using var scope = Assert.Scope();

        var chapter = await CallAsync("GetBitBlazorUIThemingGuide", new { section = "Design tokens" });

        StringAssert.StartsWith(chapter, "## Design tokens");
        StringAssert.Contains(chapter, "--bit-clr-");
        Assert.DoesNotContain("\n## Presets", chapter, "The chapter brought its neighbour with it.");

        // Matching ignores case and punctuation, and reaches the sub-headings the index advertises.
        var sub = await CallAsync("GetBitBlazorUIThemingGuide", new { section = "overriding a token" });

        // A sub-heading answers with its own part, not with the chapter around it.
        StringAssert.StartsWith(sub, "### Overriding a token");
        StringAssert.Contains(chapter, sub);
        Assert.DoesNotContain("\n### ", sub, "The part brought its neighbour with it.");
        Assert.IsLessThan(chapter.Length / 5, sub.Length, "The part is nearly the whole chapter.");
    }

    [TestMethod]
    public async Task Icons_are_searched_by_what_they_show()
    {
        using var scope = Assert.Scope();

        var cart = await CallAsync("FindBitBlazorUIIcons", new { query = "shopping cart" });
        StringAssert.Contains(cart, "ShoppingCart");

        // Names are matched word by word, so a two-word query finds the Pascal-case name.
        var friend = await CallAsync("FindBitBlazorUIIcons", new { query = "add friend" });
        StringAssert.Contains(friend, "AddFriend");

        // The answer says what the glyph needs to render at all, because a missing package is an
        // empty box rather than an error.
        StringAssert.Contains(cart, "Bit.BlazorUI.Icons");
    }

    [TestMethod]
    public async Task A_glyph_is_found_by_a_word_the_set_does_not_use()
    {
        using var scope = Assert.Scope();

        // MDL2's names are its own, and an agent's are everyone else's. A word the set does not use
        // is read through the alias table the iconography page's search box reads through, so the
        // two can never disagree about whether the library has a home icon.
        var house = await CallAsync("FindBitBlazorUIIcons", new { query = "house" });

        StringAssert.Contains(house, "Home", "'house' found nothing, so the alias table is not reaching the tool.");
        StringAssert.Contains(house, "no 'house'", "'house' was answered without saying what it was read as.");

        // A misspelling is one edit from a word of a name, which is close enough to answer rather
        // than refuse - a tool that answers a typo with nothing is a tool that gets called twice.
        var typo = await CallAsync("FindBitBlazorUIIcons", new { query = "calender" });
        StringAssert.Contains(typo, "Calendar");

        // And an alias table entry is written best first: "spinner" is a ProgressRing before it is
        // a Sync, and there are twenty Sync glyphs to bury it under.
        var spinner = await CallAsync("FindBitBlazorUIIcons", new { query = "spinner", limit = 3 });
        StringAssert.Contains(spinner, "ProgressRing");
    }

    [TestMethod]
    public async Task A_glyph_is_named_as_the_member_that_compiles()
    {
        // The handful of glyphs whose name starts with a digit are declared with a leading
        // underscore, because `BitIconName.12PointStar` is not an identifier. Answering with the
        // glyph name rather than the member name is a miss that only shows up at build time.
        var star = await CallAsync("FindBitBlazorUIIcons", new { query = "12 point star" });

        StringAssert.Contains(star, "_12PointStar");
    }

    /// <summary>
    /// A name one package adds to another package's type is compiled into the container that
    /// declares it, not into the type it is written on - so reflection over that type answers with
    /// the members its own assembly declares and none of the contributed ones. An agent reading
    /// that concludes <c>BitThemePresets.MaterialDark</c> does not exist, which is backwards: being
    /// reached from the core type is the whole point of the design.
    /// </summary>
    [TestMethod]
    [DataRow("BitThemePresets", "material-dark")]
    [DataRow("BitThemeName", "material-dark")]
    public async Task A_type_answers_with_what_another_package_adds_to_it(string typeName, string value)
    {
        var answer = await CallAsync("GetBitBlazorUIType", new { typeName });

        using var scope = Assert.Scope();

        // The members the type's own assembly declares are still there, under the contributed ones.
        StringAssert.Contains(answer, "FluentDark", $"{typeName} lost the presets the core package declares.");

        StringAssert.Contains(answer, "MaterialDark", $"{typeName} does not name what Bit.BlazorUI.Extras adds to it.");
        StringAssert.Contains(answer, value, $"{typeName}'s contributed members answer without the token each one is.");
        StringAssert.Contains(answer, "Bit.BlazorUI.Extras", "The package a contributed member needs is not named.");

        // The two ways a contributed name is not a const, which is where markup that compiles
        // against one version stops compiling against another.
        StringAssert.Contains(answer, "`case` label", "The answer does not say a contributed name cannot be a case label.");
    }

    /// <summary>
    /// The container an extension block is declared in is a name nobody writes - what reflection
    /// finds on it is the compiler's implementation of members written on another type. So it is
    /// answered as a pointer to that type, and left out of the listing rather than offered as
    /// something to call.
    /// </summary>
    [TestMethod]
    public async Task An_extension_container_answers_with_the_type_its_members_are_read_off()
    {
        var answer = await CallAsync("GetBitBlazorUIType", new { typeName = "BitThemePresetsExtensions" });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "GetBitBlazorUIType(typeName: \"BitThemePresets\")", "The container does not point at the type its members are read off.");
        StringAssert.Contains(answer, "MaterialDark");

        // The compiler's own implementation of those members is not an API anyone calls.
        Assert.DoesNotContain("get_MaterialDark", answer, "The container answers with the compiler-generated accessors.");

        var listing = await CallAsync("GetBitBlazorUIType");

        Assert.DoesNotContain("- `BitThemePresetsExtensions`", listing, "A container nobody names is listed as a type to look up.");
    }
}
