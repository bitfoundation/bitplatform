namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Utilities.LazyLoad;

public partial class BitLazyLoadDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "Assemblies",
            Type = "IEnumerable<string>?",
            DefaultValue = "null",
            Description = "The names of the assemblies to load before the content is rendered, with or without their extension (Bit.BlazorUI.Extras.Chart or Bit.BlazorUI.Extras.Chart.wasm). They are downloaded together.",
        },
        new()
        {
            Name = "Assembly",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the one assembly to load before the content is rendered, loaded along with Assemblies where both are set.",
        },
        new()
        {
            Name = "ChildContent",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content that is rendered once the assemblies are loaded.",
        },
        new()
        {
            Name = "ErrorTemplate",
            Type = "RenderFragment<BitLazyLoadError>?",
            DefaultValue = "null",
            Description = "The content shown when an assembly could not be loaded, given what failed and a way to try again. Without it nothing is shown; either way the failure is logged and OnError is raised.",
            LinkType = LinkType.Link,
            Href = "#lazy-load-error",
        },
        new()
        {
            Name = "LoadingTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content shown while the assemblies are downloaded. Give it the size the content will have, so nothing under it moves when the content takes its place.",
        },
        new()
        {
            Name = "OnError",
            Type = "EventCallback<Exception>",
            DefaultValue = "",
            Description = "The callback for when an assembly could not be loaded.",
        },
        new()
        {
            Name = "OnLoaded",
            Type = "EventCallback",
            DefaultValue = "",
            Description = "The callback for when the assemblies are loaded and the content is about to be rendered, raised right away where there was nothing to download.",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "LoadAsync",
            Type = "static Task LoadAsync(IServiceProvider services, params string[] assemblies)",
            DefaultValue = "",
            Description = "Loads assemblies outside of any component, the way this one does. A WebAssembly app whose pages are prerendered awaits it in Program.cs, before RunAsync, for the page it was opened at, so it takes the prerendered page over with its content rather than with the loading template.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "lazy-load-error",
            Title = "BitLazyLoadError",
            Description = "What went wrong while the assemblies were loaded.",
            Parameters =
            [
                new()
                {
                    Name = "Exception",
                    Type = "Exception",
                    DefaultValue = "",
                    Description = "What the load failed with, such as the network error of the download.",
                },
                new()
                {
                    Name = "RetryAsync",
                    Type = "Task RetryAsync()",
                    DefaultValue = "",
                    Description = "Loads the assemblies again, showing the loading template meanwhile.",
                },
            ],
        },
    ];



    private bool loaded;
    private bool showGrid;
}
