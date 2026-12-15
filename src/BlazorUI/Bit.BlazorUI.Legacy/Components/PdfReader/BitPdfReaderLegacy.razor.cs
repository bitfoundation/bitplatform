using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI.Legacy;

/// <summary>
/// BitPdfReaderLegacy is a simple pdf renderer utilizing the pdfjs library to bring pdf reading feature into Blazor world.
/// </summary>
public partial class BitPdfReaderLegacy : BitComponentBase
{
    private bool _allPageRendered;
    private const int MaxRenderedPages = 10_000;

    private int _numberOfPages = 1;
    private int RenderedPageCount => Math.Clamp(_numberOfPages, 0, MaxRenderedPages);
    private int _currentPageNumber = 1;
    private bool _parametersInitialized;



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// The CSS class of the canvas element(s).
    /// </summary>
    [Parameter] public string? CanvasClass { get; set; }

    /// <summary>
    /// The CSS style of the canvas element(s).
    /// </summary>
    [Parameter] public string? CanvasStyle { get; set; }

    /// <summary>
    /// The configuration of the pdf reader (<see cref="BitPdfReaderLegacyConfig"/>).
    /// </summary>
    [Parameter] public BitPdfReaderLegacyConfig Config { get; set; } = new();

    /// <summary>
    /// Renders the pages horizontally.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Horizontal { get; set; }

    /// <summary>
    /// The page number to render initially.
    /// </summary>
    [Parameter] public int InitialPageNumber { get; set; } = 1;

    /// <summary>
    /// The callback for when the pdf document is done loading and processing.
    /// </summary>
    [Parameter] public EventCallback OnPdfLoaded { get; set; }

    /// <summary>
    /// The callback for when the pdf page is done rendering.
    /// </summary>
    [Parameter] public EventCallback OnPdfPageRendered { get; set; }

    /// <summary>
    /// Whether render all pages at start.
    /// </summary>
    [Parameter] public bool RenderAllPages { get; set; }



    /// <summary>
    /// Re-renders the provided page number or the current page.
    /// </summary>
    public ValueTask Refresh(int pageNumber = 0)
    {
        pageNumber = pageNumber == 0 ? _currentPageNumber : pageNumber;

        if (pageNumber > _numberOfPages) return ValueTask.CompletedTask;

        return RefreshPage(pageNumber);
    }

    /// <summary>
    /// Re-renders all of the pages.
    /// </summary>
    public Task RefreshAll()
    {
        return RefreshAllPages();
    }

    /// <summary>
    /// Renders the first page.
    /// </summary>
    public Task First()
    {
        return Go(1);
    }

    /// <summary>
    /// Renders the previous page.
    /// </summary>
    public Task Prev()
    {
        return Go(_currentPageNumber - 1);
    }

    /// <summary>
    /// Renders the next page.
    /// </summary>
    public Task Next()
    {
        return Go(_currentPageNumber + 1);
    }

    /// <summary>
    /// Renders the last page.
    /// </summary>
    public Task Last()
    {
        return Go(_numberOfPages);
    }

    /// <summary>
    /// Renders the provided page number.
    /// </summary>
    public async Task Go(int pageNumber)
    {
        if (pageNumber < 1) return;
        if (pageNumber > _numberOfPages) return;

        _currentPageNumber = pageNumber;

        if (RenderAllPages)
        {
            //TODO: implement scroll to the page
        }
        else
        {
            await _js.BitPdfReaderRenderPage(Config.Id, _currentPageNumber);
        }
    }

    /// <summary>
    /// The current page number that is currently rendered.
    /// </summary>
    public int CurrentPageNumber => _currentPageNumber;

    /// <summary>
    /// Number of total pages of the current pdf document.
    /// </summary>
    public int NumberOfPages => _numberOfPages;



    protected override string RootElementClass => "bit-pdr";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Horizontal, "bit-pdr-hor");
    }

    protected override Task OnParametersSetAsync()
    {
        if (_parametersInitialized is false)
        {
            _currentPageNumber = InitialPageNumber;
            _parametersInitialized = true;
        }

        return base.OnParametersSetAsync();
    }

    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(BitPdfReaderLegacyConfig))]
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            string[] scripts = [
                "_content/Bit.BlazorUI.Legacy/pdf.js/pdfjs-4.7.76.js",
                "_content/Bit.BlazorUI.Legacy/pdf.js/pdfjs-4.7.76-worker.js"
            ];

            await _js.BitLegacyInitScripts(scripts, true);

            _numberOfPages = await _js.BitPdfReaderSetup(Config);

            await OnPdfLoaded.InvokeAsync();

            if (RenderAllPages is false)
            {
                await Render(InitialPageNumber);
            }

            StateHasChanged();
        }
        else
        {
            if (RenderAllPages && _allPageRendered is false)
            {
                await RenderAll();

                _allPageRendered = true;
            }
        }
    }



    private async ValueTask Render(int pageNumber)
    {
        await _js.BitPdfReaderRenderPage(Config.Id, pageNumber);

        await OnPdfPageRendered.InvokeAsync();
    }

    private async Task RenderAll()
    {
        if (RenderAllPages is false) return;

        List<Task> tasks = [];

        for (int i = 0; i < RenderedPageCount; i++)
        {
            tasks.Add(_js.BitPdfReaderRenderPage(Config.Id, i + 1).AsTask());
        }

        await Task.WhenAll(tasks);

        await OnPdfPageRendered.InvokeAsync();
    }

    private async ValueTask RefreshPage(int pageNumber)
    {
        await _js.BitPdfReaderRefreshPage(Config, pageNumber);

        await OnPdfPageRendered.InvokeAsync();
    }

    private async Task RefreshAllPages()
    {
        if (RenderAllPages is false) return;

        List<Task> tasks = [];

        for (int i = 0; i < RenderedPageCount; i++)
        {
            tasks.Add(_js.BitPdfReaderRefreshPage(Config, i + 1).AsTask());
        }

        await Task.WhenAll(tasks);

        await OnPdfPageRendered.InvokeAsync();
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        try
        {
            await _js.BitPdfReaderDispose(Config.Id);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here

        await base.DisposeAsync(disposing);
    }
}
