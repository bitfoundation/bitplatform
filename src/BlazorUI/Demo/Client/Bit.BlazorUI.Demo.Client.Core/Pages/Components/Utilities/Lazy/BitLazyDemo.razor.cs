namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Utilities.Lazy;

public partial class BitLazyDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "ChildContent",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content that is rendered once the component comes into, or near, the viewport.",
        },
        new()
        {
            Name = "Classes",
            Type = "BitLazyClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for the different parts of the lazy.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "OnVisible",
            Type = "EventCallback",
            DefaultValue = "",
            Description = "The callback for when the content is rendered: once, as the component comes within RootMargin of the viewport, or right away where there is no observer to wait on.",
        },
        new()
        {
            Name = "PlaceholderTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content shown in place of the content until it is rendered. Give it, or the placeholder element (Styles.Placeholder), the size the content will have, so nothing under it moves when the content takes its place.",
        },
        new()
        {
            Name = "Prerender",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the content during prerendering too, so it is in the HTML the server sends. The interactive render that replaces that prerender keeps the content and raises OnVisible after its first render; on a page the app navigates to afterwards, which was not prerendered, the content waits for the viewport as usual. A page rendered by static SSR, which never becomes interactive, always renders the content.",
        },
        new()
        {
            Name = "RootMargin",
            Type = "string?",
            DefaultValue = "null",
            Description = "How far outside the viewport the content is rendered, as a CSS margin (e.g. \"200px\", \"50%\" or \"100px 0px\"). Defaults to 200px. It grows the viewport only, so inside an element that scrolls its own content the content is rendered as it comes into view of that element. A value the browser refuses renders the content right away.",
        },
        new()
        {
            Name = "Styles",
            Type = "BitLazyClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for the different parts of the lazy.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "class-styles",
            Title = "BitLazyClassStyles",
            Parameters =
            [
                new() { Name = "Root", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the root element of the BitLazy, which the content is rendered in." },
                new() { Name = "Placeholder", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the placeholder element of the BitLazy, which its PlaceholderTemplate is rendered in until the content takes its place. A min-height (or an aspect-ratio) here reserves the room of the content." },
            ]
        },
    ];



    private readonly List<string> visibleLog = [];

    private void HandleSectionVisible(int section) => visibleLog.Add($"Section {section} rendered");

    private string? marginLog;

    private void HandleMarginVisible() => marginLog = DateTime.Now.ToString("HH:mm:ss");
}
