namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Utilities.Lazy;

public partial class BitLazyDemo
{
    private readonly string example1RazorCode = @"
<style>
    .scroll-box {
        height: 16rem;
        overflow: auto;
        border: 1px solid var(--bit-clr-brd-pri);
    }

    .spacer {
        height: 24rem;
        padding: 1rem;
    }

    .lazy-box {
        padding: 1rem;
        min-height: 8rem;
        box-sizing: border-box;
        background-color: var(--bit-clr-bg-sec);
    }
</style>

<div class=""scroll-box"" tabindex=""0"" role=""region"" aria-label=""Lazy content"">
    <div class=""spacer"">Scroll down</div>
    <BitLazy>
        <div class=""lazy-box"">Rendered once it came into view</div>
    </BitLazy>
</div>";

    private readonly string example2RazorCode = @"
<style>
    .scroll-box {
        height: 16rem;
        overflow: auto;
        border: 1px solid var(--bit-clr-brd-pri);
    }

    .spacer {
        height: 24rem;
        padding: 1rem;
    }

    .lazy-placeholder {
        padding: 1rem;
        color: var(--bit-clr-fg-sec);
    }

    .lazy-box {
        padding: 1rem;
        min-height: 8rem;
        box-sizing: border-box;
        background-color: var(--bit-clr-bg-sec);
    }
</style>

<div class=""scroll-box"" tabindex=""0"" role=""region"" aria-label=""Lazy content with a placeholder"">
    <div class=""spacer"">Scroll down</div>
    <BitLazy Styles=""@(new() { Placeholder = ""min-height: 8rem"" })"">
        <PlaceholderTemplate>
            <div class=""lazy-placeholder"">Waiting to be scrolled to...</div>
        </PlaceholderTemplate>
        <ChildContent>
            <div class=""lazy-box"">The content, in the room the placeholder kept for it</div>
        </ChildContent>
    </BitLazy>
</div>";

    private readonly string example3RazorCode = @"
<style>
    .scroll-box {
        height: 16rem;
        overflow: auto;
        border: 1px solid var(--bit-clr-brd-pri);
    }

    .spacer {
        height: 24rem;
        padding: 1rem;
    }

    .lazy-box {
        padding: 1rem;
        min-height: 8rem;
        box-sizing: border-box;
        background-color: var(--bit-clr-bg-sec);
    }
</style>

<div class=""scroll-box"" tabindex=""0"" role=""region"" aria-label=""Lazy sections"">
    <div class=""spacer"">Scroll down</div>
    @for (var i = 1; i <= 3; i++)
    {
        var section = i;
        <BitLazy Styles=""@(new() { Placeholder = ""min-height: 8rem"" })""
                 OnVisible=""() => HandleSectionVisible(section)"">
            <div class=""lazy-box"">Section @section</div>
        </BitLazy>
    }
</div>

@foreach (var line in visibleLog)
{
    <div>@line</div>
}";
    private readonly string example3CsharpCode = @"
private readonly List<string> visibleLog = [];

private void HandleSectionVisible(int section) => visibleLog.Add($""Section {section} rendered"");";

    private readonly string example4RazorCode = @"
<style>
    .lazy-placeholder {
        padding: 1rem;
        color: var(--bit-clr-fg-sec);
    }

    .lazy-box {
        padding: 1rem;
        min-height: 8rem;
        box-sizing: border-box;
        background-color: var(--bit-clr-bg-sec);
    }
</style>

<BitLazy RootMargin=""0px 0px -50% 0px""
         Styles=""@(new() { Placeholder = ""min-height: 8rem"" })""
         OnVisible=""HandleMarginVisible"">
    <PlaceholderTemplate>
        <div class=""lazy-placeholder"">Scroll this into the upper half of the window</div>
    </PlaceholderTemplate>
    <ChildContent>
        <div class=""lazy-box"">Rendered at the middle of the window</div>
    </ChildContent>
</BitLazy>

<div>Rendered at: <b>@marginLog</b></div>";
    private readonly string example4CsharpCode = @"
private string? marginLog;

private void HandleMarginVisible() => marginLog = DateTime.Now.ToString(""HH:mm:ss"");";

    private readonly string example5RazorCode = @"
<style>
    .scroll-box {
        height: 16rem;
        overflow: auto;
        border: 1px solid var(--bit-clr-brd-pri);
    }

    .spacer {
        height: 24rem;
        padding: 1rem;
    }

    .image {
        width: 100%;
        display: block;
        aspect-ratio: 16 / 9;
        object-fit: cover;
    }
</style>

<div class=""scroll-box"" tabindex=""0"" role=""region"" aria-label=""Lazy carousel"">
    <div class=""spacer"">Scroll down</div>
    <BitLazy Styles=""@(new() { Placeholder = ""aspect-ratio: 16 / 9"" })"">
        <BitCarousel AutoPlay AutoPlayInterval=""4000"" InfiniteScrolling AriaLabel=""Landscape photos"">
            <BitCarouselItem>
                <img class=""image"" alt=""Aurora"" src=""_content/Bit.BlazorUI.Demo.Client.Core/images/carousel/img1.jpg"" />
            </BitCarouselItem>
            <BitCarouselItem>
                <img class=""image"" alt=""Beautiful mountain"" src=""_content/Bit.BlazorUI.Demo.Client.Core/images/carousel/img2.jpg"" />
            </BitCarouselItem>
            <BitCarouselItem>
                <img class=""image"" alt=""Forest in the valley"" src=""_content/Bit.BlazorUI.Demo.Client.Core/images/carousel/img3.jpg"" />
            </BitCarouselItem>
        </BitCarousel>
    </BitLazy>
</div>";

    private readonly string example6RazorCode = @"
<style>
    .lazy-box {
        padding: 1rem;
        min-height: 8rem;
        box-sizing: border-box;
        background-color: var(--bit-clr-bg-sec);
    }
</style>

<BitLazy Prerender Styles=""@(new() { Placeholder = ""min-height: 4rem"" })"">
    <div class=""lazy-box"">Also in the prerendered HTML</div>
</BitLazy>";

    private readonly string example7RazorCode = @"
<style>
    .scroll-box {
        height: 16rem;
        overflow: auto;
        border: 1px solid var(--bit-clr-brd-pri);
    }

    .spacer {
        height: 24rem;
        padding: 1rem;
    }

    .lazy-box {
        padding: 1rem;
        min-height: 8rem;
        box-sizing: border-box;
        background-color: var(--bit-clr-bg-sec);
    }

    .custom-lazy {
        border-radius: 0.5rem;
        border: 2px solid var(--bit-clr-pri);
    }

    .custom-placeholder {
        background: repeating-linear-gradient(45deg, var(--bit-clr-bg-sec), var(--bit-clr-bg-sec) 10px, transparent 10px, transparent 20px);
    }
</style>

<div class=""scroll-box"" tabindex=""0"" role=""region"" aria-label=""Styled lazy content"">
    <div class=""spacer"">Scroll down</div>
    <BitLazy Class=""custom-lazy""
             Style=""padding: 0.5rem;""
             Classes=""@(new() { Placeholder = ""custom-placeholder"" })""
             Styles=""@(new() { Placeholder = ""min-height: 6rem"" })"">
        <div class=""lazy-box"">Styled</div>
    </BitLazy>
</div>";
}
