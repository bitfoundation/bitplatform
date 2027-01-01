namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.FilterBuilder;

public partial class BitFilterBuilderDemo
{
    private const string Model = @"
public enum Availability
{
    [Display(Name = ""In stock"")] InStock,
    [Display(Name = ""On order"")] OnOrder,
    Discontinued,
}

public class Product
{
    public string Name { get; set; } = """";
    public string Category { get; set; } = """";
    public decimal Price { get; set; }
    public int? Rating { get; set; }
    public DateOnly Released { get; set; }
    public Availability Availability { get; set; }
    public bool Featured { get; set; }
}

// A field for each property a filter can be about, with its type.
private static readonly List<BitDataGridFilterField> fields = BitDataGridFilterField.From<Product>();";

    private readonly string example1RazorCode = @"
<BitFilterBuilder @bind-Value=""basicFilter"" Fields=""fields"" />
<br />
<div>@BitDataGridFilter.Describe(basicFilter, fields)</div>";
    private readonly string example1CsharpCode = Model + @"

private BitDataGridFilterGroup? basicFilter = new()
{
    Children =
    [
        new BitDataGridFilterDescriptor { ColumnId = ""Price"", Operator = BitDataGridFilterOperator.LessThan, Value = 100m },
        new BitDataGridFilterGroup
        {
            Logic = BitDataGridFilterLogic.Or,
            Children =
            [
                new BitDataGridFilterDescriptor { ColumnId = ""Featured"", Operator = BitDataGridFilterOperator.Equals, Value = true },
                new BitDataGridFilterDescriptor { ColumnId = ""Rating"", Operator = BitDataGridFilterOperator.GreaterThanOrEqual, Value = 4 },
            ],
        },
    ],
};";

    private readonly string example2RazorCode = @"
<BitFilterBuilder @bind-Value=""appliedFilter"" Fields=""fields"" />
<ul>
    @foreach (var product in BitDataGridFilter.Apply(products, appliedFilter, fields))
    {
        <li>@product.Name (@product.Category, @product.Price.ToString(""C0""))</li>
    }
</ul>";
    private readonly string example2CsharpCode = Model + @"

private static readonly Product[] products =
[
    new() { Name = ""Desk lamp"", Category = ""Lighting"", Price = 45, Rating = 4, Released = new(2024, 3, 12), Featured = true },
    new() { Name = ""Floor lamp"", Category = ""Lighting"", Price = 120, Rating = 5, Released = new(2025, 9, 1) },
    new() { Name = ""Office chair"", Category = ""Seating"", Price = 260, Rating = 3, Released = new(2023, 1, 20), Availability = Availability.OnOrder },
    new() { Name = ""Stool"", Category = ""Seating"", Price = 60, Released = new(2025, 5, 5), Featured = true },
    new() { Name = ""Bookcase"", Category = ""Storage"", Price = 180, Rating = 4, Released = new(2022, 11, 30), Availability = Availability.Discontinued },
];

private BitDataGridFilterGroup? appliedFilter = new()
{
    Children = [new BitDataGridFilterDescriptor { ColumnId = ""Name"", Operator = BitDataGridFilterOperator.Contains, Value = ""lamp"" }],
};";

    private readonly string example3RazorCode = @"
<BitFilterBuilder @bind-Value=""fieldsFilter"" Fields=""orderFields"" />";
    private readonly string example3CsharpCode = @"
private static readonly BitDataGridFilterField[] orderFields =
[
    new() { Id = ""number"", Title = ""Order number"", ValueType = typeof(int), Path = ""Number"" },
    new() { Id = ""placed"", Title = ""Placed on"", ValueType = typeof(DateTime), Path = ""PlacedAt"" },
    new() { Id = ""customer"", Title = ""Name"", Group = ""Customer"", ValueType = typeof(string), Path = ""Customer.Name"" },
    new()
    {
        Id = ""country"", Title = ""Country"", Group = ""Customer"", ValueType = typeof(string), Path = ""Customer.CountryCode"",
        Operators = [BitDataGridFilterOperator.In, BitDataGridFilterOperator.NotIn],
        Options = [new() { Text = ""France"", Value = ""FR"" }, new() { Text = ""Italy"", Value = ""IT"" }, new() { Text = ""Japan"", Value = ""JP"" }],
    },
];

private BitDataGridFilterGroup? fieldsFilter = new()
{
    Children =
    [
        new BitDataGridFilterDescriptor { ColumnId = ""country"", Operator = BitDataGridFilterOperator.In, Value = new[] { ""FR"", ""JP"" } },
        new BitDataGridFilterDescriptor { ColumnId = ""placed"", Operator = BitDataGridFilterOperator.GreaterThanOrEqual, Value = new DateTime(2026, 1, 1) },
    ],
};";

    private readonly string example4RazorCode = @"
<BitFilterBuilder @bind-Value=""editorsFilter"" Fields=""ratedFields"" ValueEditors=""valueEditors"" />

@code {
    private Dictionary<string, RenderFragment<BitFilterBuilderValueContext>> valueEditors = [];

    protected override void OnInitialized()
    {
        valueEditors = new()
        {
            [""stars""] = context =>
                @<BitRating Max=""5""
                            AllowZeroStars
                            AriaLabel=""@context.AriaLabel""
                            ReadOnly=""context.ReadOnly""
                            Disabled=""context.Disabled""
                            Value=""@Convert.ToDouble(context.Value)""
                            ValueChanged=""(double stars) => context.SetValueAsync(stars == 0 ? null : (int)stars)"" />,
        };
    }
}";
    private readonly string example4CsharpCode = @"
private static readonly BitDataGridFilterField[] ratedFields =
[
    new() { Id = ""Name"", ValueType = typeof(string) },
    new()
    {
        Id = ""Rating"",
        ValueType = typeof(int?),
        Editor = ""stars"",
        // The stars show one value, so the operators that take a list of them are left out.
        Operators = [BitDataGridFilterOperator.Equals, BitDataGridFilterOperator.GreaterThanOrEqual, BitDataGridFilterOperator.LessThanOrEqual, BitDataGridFilterOperator.Between, BitDataGridFilterOperator.IsEmpty],
    },
];

private BitDataGridFilterGroup? editorsFilter = new()
{
    Children = [new BitDataGridFilterDescriptor { ColumnId = ""Rating"", Operator = BitDataGridFilterOperator.GreaterThanOrEqual, Value = 3 }],
};";

    private readonly string example5RazorCode = @"
<BitFilterBuilder Fields=""fields"" DefaultValue=""flatFilter"" MaxDepth=""1"" />";
    private readonly string example5CsharpCode = Model + @"

private readonly BitDataGridFilterGroup flatFilter = new()
{
    Children = [new BitDataGridFilterDescriptor { ColumnId = ""Category"", Operator = BitDataGridFilterOperator.Equals, Value = ""Seating"" }],
};";

    private readonly string example6RazorCode = @"
<BitFilterBuilder Fields=""fields"" DefaultValue=""negatedFilter"" ShowNegate />";
    private readonly string example6CsharpCode = Model + @"

private readonly BitDataGridFilterGroup negatedFilter = new()
{
    Children =
    [
        new BitDataGridFilterDescriptor { ColumnId = ""Price"", Operator = BitDataGridFilterOperator.LessThan, Value = 200m },
        new BitDataGridFilterGroup
        {
            Logic = BitDataGridFilterLogic.Or,
            Negated = true,
            Children =
            [
                new BitDataGridFilterDescriptor { ColumnId = ""Category"", Operator = BitDataGridFilterOperator.Equals, Value = ""Storage"" },
                new BitDataGridFilterDescriptor { ColumnId = ""Rating"", Operator = BitDataGridFilterOperator.IsEmpty },
            ],
        },
    ],
};";

    private readonly string example7RazorCode = @"
<BitFilterBuilder @bind-Value=""presetFilter"" Fields=""fields"" Presets=""presets"" />
<br />
<BitTextField Label=""Preset name"" @bind-Value=""presetName"" Immediate />
<br />
<BitButton OnClick=""SavePreset"" Disabled=""string.IsNullOrWhiteSpace(presetName)"">Save as a preset</BitButton>";
    private readonly string example7CsharpCode = Model + @"

private BitDataGridFilterGroup? presetFilter;
private string? presetName;

private List<BitFilterBuilderPreset> presets =
[
    new() { Name = ""Every product"" },
    new()
    {
        Name = ""Featured under 100"",
        Filter = new()
        {
            Children =
            [
                new BitDataGridFilterDescriptor { ColumnId = ""Featured"", Operator = BitDataGridFilterOperator.Equals, Value = true },
                new BitDataGridFilterDescriptor { ColumnId = ""Price"", Operator = BitDataGridFilterOperator.LessThan, Value = 100m },
            ],
        },
    },
    new()
    {
        Name = ""Lamps or well rated"",
        Filter = new()
        {
            Logic = BitDataGridFilterLogic.Or,
            Children =
            [
                new BitDataGridFilterDescriptor { ColumnId = ""Name"", Operator = BitDataGridFilterOperator.Contains, Value = ""lamp"" },
                new BitDataGridFilterDescriptor { ColumnId = ""Rating"", Operator = BitDataGridFilterOperator.GreaterThanOrEqual, Value = 4 },
            ],
        },
    },
];

private void SavePreset()
{
    presets = [.. presets, new() { Name = presetName, Filter = BitDataGridFilter.Clone(presetFilter) }];
    presetName = null;
}";

    private readonly string example8RazorCode = @"
<BitFilterBuilder Fields=""fields"" DefaultValue=""summaryFilter"" ShowSummary />";
    private readonly string example8CsharpCode = Model + @"

private readonly BitDataGridFilterGroup summaryFilter = new()
{
    Children =
    [
        new BitDataGridFilterDescriptor { ColumnId = ""Released"", Operator = BitDataGridFilterOperator.GreaterThanOrEqual, Value = new DateOnly(2025, 1, 1) },
        new BitDataGridFilterGroup
        {
            Logic = BitDataGridFilterLogic.Or,
            Children =
            [
                new BitDataGridFilterDescriptor { ColumnId = ""Availability"", Operator = BitDataGridFilterOperator.In, Value = new[] { Availability.InStock, Availability.OnOrder } },
                new BitDataGridFilterDescriptor { ColumnId = ""Featured"", Operator = BitDataGridFilterOperator.Equals, Value = true },
            ],
        },
    ],
};";

    private readonly string example9RazorCode = @"
<BitFilterBuilder @ref=""validatedBuilder"" @bind-Value=""validatedFilter"" Fields=""fields"" />
<br />
<BitButton OnClick=""Validate"">Validate</BitButton>
<div>@validationMessage</div>";
    private readonly string example9CsharpCode = Model + @"

private BitFilterBuilder validatedBuilder = default!;
private string? validationMessage;

private BitDataGridFilterGroup? validatedFilter = new()
{
    Children =
    [
        new BitDataGridFilterDescriptor { ColumnId = ""Name"", Operator = BitDataGridFilterOperator.StartsWith },
        new BitDataGridFilterDescriptor { ColumnId = """", Operator = BitDataGridFilterOperator.Unspecified },
    ],
};

private async Task Validate()
{
    validationMessage = await validatedBuilder.ValidateAsync() ? ""The filter is ready."" : ""Some conditions need attention."";
}";

    private readonly string example10RazorCode = @"
<BitFilterBuilder @bind-Value=""savedFilter"" Fields=""fields"" />
<br />
<BitButton OnClick=""Save"">Save</BitButton>
<BitButton Variant=""BitVariant.Outline"" OnClick=""Load"">Load</BitButton>
<br />
<BitTextField Label=""Filter JSON"" Multiline Rows=""4"" @bind-Value=""json"" />
<div>@loadMessage</div>";
    private readonly string example10CsharpCode = Model + @"

private string? json;
private string? loadMessage;

private BitDataGridFilterGroup? savedFilter = new()
{
    Children = [new BitDataGridFilterDescriptor { ColumnId = ""Price"", Operator = BitDataGridFilterOperator.Between, Value = new[] { 50m, 200m } }],
};

private void Save() => json = BitDataGridFilter.ToJson(savedFilter);

private void Load()
{
    if (BitDataGridFilter.TryFromJson(json, fields, out var filter))
    {
        savedFilter = filter;
        loadMessage = ""Loaded."";
    }
    else
    {
        loadMessage = ""This is not a filter."";
    }
}";

    private readonly string example11RazorCode = @"
<BitFilterBuilder @ref=""serverBuilder"" @bind-Value=""serverFilter"" Fields=""serverFields"" />
<br />
<BitButton OnClick=""Search"" AutoLoading>Search</BitButton>
<div role=""status"">@serverMessage</div>
<ul>
    @foreach (var product in serverProducts)
    {
        <li>@product.Name (@product.Price.ToString(""C0""))</li>
    }
</ul>";
    private readonly string example11CsharpCode = @"
[Inject] private HttpClient HttpClient { get; set; } = default!;

private static readonly BitDataGridFilterField[] serverFields =
[
    new() { Id = ""Id"", Title = ""Number"", ValueType = typeof(int) },
    new() { Id = ""Name"", ValueType = typeof(string) },
    new() { Id = ""Price"", ValueType = typeof(decimal) },
];

private BitFilterBuilder serverBuilder = default!;
private IList<ProductDto> serverProducts = [];
private string? serverMessage;

private BitDataGridFilterGroup? serverFilter = new()
{
    Children =
    [
        new BitDataGridFilterDescriptor { ColumnId = ""Name"", Operator = BitDataGridFilterOperator.EndsWith, Value = ""7"" },
        new BitDataGridFilterDescriptor { ColumnId = ""Price"", Operator = BitDataGridFilterOperator.Between, Value = new[] { 10m, 20m } },
    ],
};

private async Task Search()
{
    // Shows what is still missing, which the server would refuse.
    if (await serverBuilder.ValidateAsync() is false) return;

    try
    {
        using var content = new StringContent(BitDataGridFilter.ToJson(serverFilter), Encoding.UTF8, ""application/json"");
        using var response = await HttpClient.PostAsync(""api/Products/FilterProducts"", content);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync(AppJsonContext.Default.PagedResultProductDto);
        serverProducts = result?.Items ?? [];
        serverMessage = $""{result?.TotalCount:N0} products match; the first {serverProducts.Count}:"";
    }
    catch
    {
        serverProducts = [];
        serverMessage = ""The server did not answer."";
    }
}

// The server, an ASP.NET Core controller. What a filter may name is said here, whatever the page lists.
private static readonly BitDataGridFilterField[] _filterFields =
[
    new() { Id = ""Id"", ValueType = typeof(int) },
    new() { Id = ""Name"", ValueType = typeof(string) },
    new() { Id = ""Price"", ValueType = typeof(decimal) },
];

[HttpPost]
[RequestSizeLimit(4 * 1024)]
public async Task<ActionResult<PagedResult<ProductDto>>> FilterProducts(BitDataGridFilterGroup? filter)
{
    if (BitDataGridFilter.Validate<ProductDto>(filter, _filterFields).Count > 0) return BadRequest();

    // One WHERE in the database.
    var query = BitDataGridFilter.Apply(_dbContext.Products, filter, _filterFields);

    return new PagedResult<ProductDto>(await query.OrderBy(p => p.Id).Take(5).ToArrayAsync(), await query.CountAsync());
}";

    private readonly string example12RazorCode = @"
<BitFilterBuilder @bind-Value=""viewFilter"" Fields=""fields"" Presets=""views"" Strings=""viewStrings"" />
<br />
<BitTextField Label=""View name"" @bind-Value=""viewName"" Immediate />
<br />
<BitButton OnClick=""SaveView"" Disabled=""string.IsNullOrWhiteSpace(viewName)"">Save the view</BitButton>
<BitButton Variant=""BitVariant.Outline"" OnClick=""DeleteView"" Disabled=""@(views.Exists(v => v.Name == viewName) is false)"">Delete the view</BitButton>
<div role=""status"">@viewMessage</div>";
    private readonly string example12CsharpCode = Model + @"

[Inject] private IJSRuntime JSRuntime { get; set; } = default!;

private const string ViewsKey = ""my-app.product-views"";

private readonly BitFilterBuilderStrings viewStrings = new() { Presets = ""Saved views"" };
private List<BitFilterBuilderPreset> views = [];
private string? viewName;
private string? viewMessage;

private BitDataGridFilterGroup? viewFilter = new()
{
    Children = [new BitDataGridFilterDescriptor { ColumnId = ""Category"", Operator = BitDataGridFilterOperator.Equals, Value = ""Lighting"" }],
};

protected override async Task OnAfterRenderAsync(bool firstRender)
{
    if (firstRender is false) return;

    try
    {
        var read = new List<BitFilterBuilderPreset>();
        foreach (var (name, view) in await ReadStoredViews())
        {
            if (BitDataGridFilter.TryFromJson(view?.ToJsonString(), fields, out var filter)) read.Add(new() { Name = name, Filter = filter });
        }

        views = read;
        StateHasChanged();
    }
    catch (JSException) { } // no storage
}

private async Task<JsonObject> ReadStoredViews()
{
    var stored = await JSRuntime.InvokeAsync<string?>(""localStorage.getItem"", ViewsKey);

    try
    {
        return JsonNode.Parse(stored ?? ""{}"") as JsonObject ?? [];
    }
    catch (JsonException)
    {
        return []; // not what was saved
    }
}

private Task SaveView()
{
    // A view of the same name is replaced.
    views = [.. views.Where(v => v.Name != viewName), new() { Name = viewName, Filter = BitDataGridFilter.Clone(viewFilter) }];
    return StoreView(viewName!, BitDataGridFilter.ToJson(viewFilter), $""{viewName} is saved."");
}

private Task DeleteView()
{
    views = [.. views.Where(v => v.Name != viewName)];
    return StoreView(viewName!, null, $""{viewName} is deleted."");
}

// Changes this one view in what is stored now: another tab may have saved or deleted others since this page read them.
private async Task StoreView(string name, string? filterJson, string message)
{
    try
    {
        var stored = await ReadStoredViews();
        if (filterJson is null) stored.Remove(name);
        else stored[name] = JsonNode.Parse(filterJson);

        await JSRuntime.InvokeVoidAsync(""localStorage.setItem"", ViewsKey, stored.ToJsonString());
        viewMessage = message;
        viewName = null;
    }
    catch (JSException)
    {
        viewMessage = ""This browser stores nothing, so the views last until the page is left."";
    }
}";

    private readonly string example13RazorCode = @"
<BitFilterBuilder Fields=""fields"" EmptyText=""No conditions yet: every product is shown."" />";
    private readonly string example13CsharpCode = Model;

    private readonly string example14RazorCode = @"
<BitFilterBuilder Fields=""fields"" DefaultValue=""summaryFilter"" ReadOnly ShowSummary />";
    private readonly string example14CsharpCode = Model + @"

private readonly BitDataGridFilterGroup summaryFilter = new()
{
    Children =
    [
        new BitDataGridFilterDescriptor { ColumnId = ""Released"", Operator = BitDataGridFilterOperator.GreaterThanOrEqual, Value = new DateOnly(2025, 1, 1) },
        new BitDataGridFilterGroup
        {
            Logic = BitDataGridFilterLogic.Or,
            Children =
            [
                new BitDataGridFilterDescriptor { ColumnId = ""Availability"", Operator = BitDataGridFilterOperator.In, Value = new[] { Availability.InStock, Availability.OnOrder } },
                new BitDataGridFilterDescriptor { ColumnId = ""Featured"", Operator = BitDataGridFilterOperator.Equals, Value = true },
            ],
        },
    ],
};";

    private readonly string example15RazorCode = @"
<BitFilterBuilder Fields=""fields"" DefaultValue=""flatFilter"" Disabled />";
    private readonly string example15CsharpCode = Model + @"

private readonly BitDataGridFilterGroup flatFilter = new()
{
    Children = [new BitDataGridFilterDescriptor { ColumnId = ""Category"", Operator = BitDataGridFilterOperator.Equals, Value = ""Seating"" }],
};";

    private readonly string example16RazorCode = @"
<BitParams Parameters=""builderParams"">
    <BitFilterBuilder Fields=""fields"" DefaultValue=""paramsFilter"" />
    <br />
    <BitFilterBuilder Fields=""fields"" DefaultValue=""paramsFilter"" ShowSummary=""false"" />
</BitParams>";
    private readonly string example16CsharpCode = Model + @"

private readonly BitFilterBuilderParams[] builderParams =
[
    new() { MaxDepth = 2, ShowSummary = true }
];

private readonly BitDataGridFilterGroup paramsFilter = new()
{
    Children = [new BitDataGridFilterDescriptor { ColumnId = ""Price"", Operator = BitDataGridFilterOperator.LessThan, Value = 100m }],
};";

    private readonly string example17RazorCode = @"
<style>
    .custom-group {
        border-style: dashed;
    }

    .custom-logic {
        font-weight: 600;
    }
</style>

<BitFilterBuilder Fields=""fields""
                  DefaultValue=""styledFilter""
                  Style=""--bit-FilterBuilder-guide-color: var(--bit-clr-pri); --bit-FilterBuilder-nested-group-background: var(--bit-clr-pri-light);"" />
<br />
<BitFilterBuilder Fields=""fields""
                  DefaultValue=""styledFilter""
                  Classes=""@(new() { Group = ""custom-group"", Logic = ""custom-logic"" })"" />";
    private readonly string example17CsharpCode = Model + @"

private readonly BitDataGridFilterGroup styledFilter = new()
{
    Children =
    [
        new BitDataGridFilterDescriptor { ColumnId = ""Name"", Operator = BitDataGridFilterOperator.IsNotEmpty },
        new BitDataGridFilterGroup
        {
            Logic = BitDataGridFilterLogic.Or,
            Children = [new BitDataGridFilterDescriptor { ColumnId = ""Featured"", Operator = BitDataGridFilterOperator.Equals, Value = true }],
        },
    ],
};";

    private readonly string example18RazorCode = @"
<BitFilterBuilder Fields=""rtlFields"" DefaultValue=""rtlFilter"" Strings=""persianStrings"" Dir=""BitDir.Rtl"" />";
    private readonly string example18CsharpCode = @"
private static readonly BitDataGridFilterField[] rtlFields =
[
    new() { Id = ""Name"", Title = ""نام"", ValueType = typeof(string) },
    new() { Id = ""Price"", Title = ""قیمت"", ValueType = typeof(decimal) },
];

private readonly BitDataGridFilterGroup rtlFilter = new()
{
    Children =
    [
        new BitDataGridFilterDescriptor { ColumnId = ""Name"", Operator = BitDataGridFilterOperator.Contains, Value = ""چراغ"" },
        new BitDataGridFilterGroup
        {
            Logic = BitDataGridFilterLogic.Or,
            Children = [new BitDataGridFilterDescriptor { ColumnId = ""Price"", Operator = BitDataGridFilterOperator.LessThan, Value = 100m }],
        },
    ],
};

private readonly BitFilterBuilderStrings persianStrings = new()
{
    LogicPrefix = ""مطابق با"",
    LogicSuffix = ""شرط‌های زیر"",
    All = ""همه"",
    Any = ""هر یک از"",
    AllLabel = ""همه شرط‌های زیر"",
    AnyLabel = ""هر یک از شرط‌های زیر"",
    AddCondition = ""افزودن شرط"",
    AddGroup = ""افزودن گروه"",
    RemoveCondition = ""حذف شرط"",
    RemoveGroup = ""حذف گروه"",
    FieldPlaceholder = ""انتخاب فیلد"",
    OperatorContains = ""شامل"",
    OperatorLessThan = ""کمتر از"",
};";
}
