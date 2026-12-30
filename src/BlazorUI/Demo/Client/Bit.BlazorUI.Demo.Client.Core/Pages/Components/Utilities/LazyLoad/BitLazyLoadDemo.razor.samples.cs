namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Utilities.LazyLoad;

public partial class BitLazyLoadDemo
{
    private readonly string example1RazorCode = @"
<!-- The app's project: downloaded only when asked for, but in an AOT build, which starts with every assembly. -->
<ItemGroup Condition="" '$(RunAOTCompilation)' != 'true' "">
    <BlazorWebAssemblyLazyLoad Include=""Bit.BlazorUI.Extras.Chart.wasm"" />
</ItemGroup>


@* The page: it names no type of the package itself. *@
<BitLazyLoad Assembly=""Bit.BlazorUI.Extras.Chart"">
    <SalesChart />
</BitLazyLoad>


@* SalesChart.razor *@
<BitChart Type=""BitChartType.Bar"" Data=""data"" Style=""height:260px"" />

@code {
    private readonly BitChartData data = new()
    {
        Labels = [""Q1"", ""Q2"", ""Q3"", ""Q4""],
        Datasets = [new() { Label = ""Sales"", Data = [12, 19, 9, 24] }]
    };
}";

    private readonly string example2RazorCode = @"
<BitLazyLoad Assembly=""MyApp.Missing"">
    <LoadingTemplate>
        <BitShimmer Height=""4rem"" Width=""100%"" />
    </LoadingTemplate>
    <ErrorTemplate Context=""error"">
        <BitText>The reports could not be downloaded.</BitText>
        <br />
        <BitButton OnClick=""error.RetryAsync"">Try again</BitButton>
    </ErrorTemplate>
    <ChildContent>
        <BitText>Never rendered.</BitText>
    </ChildContent>
</BitLazyLoad>";

    private readonly string example3RazorCode = @"
<BitToggle @bind-Value=""showGrid"" Label=""Show the data grid"" Inline />

@if (showGrid)
{
    <BitLazyLoad Assembly=""Bit.BlazorUI.Extras.DataGrid"" OnLoaded=""() => loaded = true"">
        <ProductsGrid />
    </BitLazyLoad>
    <BitText>Loaded: @loaded</BitText>
}";
    private readonly string example3CsharpCode = @"
private bool loaded;
private bool showGrid;";
}
