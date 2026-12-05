using Bit.Butil;

namespace Bit.Websites.Platform.Client.Pages.Home;

public partial class HomePage
{
    private const string WORKBENCH_SECTION_ID = "workbench";
    private const string HERO_INTRO_STATE_KEY = "home-hero-intro";

    private bool animateHeroIntro = true;

    private ElementReference workbenchRef = default!;

    /// <summary>The Workbench's three parts, each with what bitfabric.co's features page says of it.</summary>
    private static readonly WorkbenchPart[] workbenchParts =
    [
        new(ProductCatalog.Workbench[0], "Pages are drawn with the components the app ships, so there is less trial and error."),
        new(ProductCatalog.Workbench[1], "A long task's steps as your AI works through them, and the questions only you can answer, with a click or a few words."),
        new(ProductCatalog.Workbench[2], "What your AI shows you as a page instead of a long answer: a flow drawn, options side by side, numbers to try."),
    ];

    protected override async Task OnInitAsync()
    {
        // The prerendered markup plays the hero intro the moment it paints, and then the wasm app comes up,
        // throws that DOM away and rebuilds it - which replayed the animation from the start.
        // Prerender state is handed back to the client exactly once, on that boot render, so getting a value
        // out of it is the signal that the intro has already been seen and this render has to skip it.
        // Later client-side navigations back to the home page find nothing stored and animate as usual.
        var restoredFromPrerenderState = true;
        await PrerenderStateService.GetValue(HERO_INTRO_STATE_KEY, () =>
        {
            restoredFromPrerenderState = false;
            return Task.FromResult(true);
        });

        animateHeroIntro = restoredFromPrerenderState is false;
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        if (NavigationManager.Uri.Contains($"#{WORKBENCH_SECTION_ID}"))
        {
            await workbenchRef.ScrollIntoView();
        }
    }

    private sealed record WorkbenchPart(ProductLink Link, string More);
}
