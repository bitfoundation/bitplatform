namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Lists.BasicList;

public partial class BitBasicListDemo
{
    private readonly string example1RazorCode = @"
<BitBasicList Items=""fewPeople"" TabIndex=""0"" AriaLabel=""People"" Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px;"">
    <RowTemplate Context=""person"">
        <div role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
            Name: <strong>@person.FirstName</strong>
        </div>
    </RowTemplate>
</BitBasicList>
<br />
<BitBasicList Items=""fruits"" TabIndex=""0"" AriaLabel=""Fruits"" Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px; height: 150px;"" />";
    private readonly string example1CsharpCode = @"
private readonly List<Person> fewPeople = [.. Enumerable.Range(0, 100).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""Person {i + 1}"",
    LastName = $""Person Family {i + 1}"",
    Job = $""Programmer {i + 1}""
})];

private readonly List<string> fruits = [""Apple"", ""Apricot"", ""Banana"", ""Cherry"", ""Fig"",
                                        ""Grape"", ""Lemon"", ""Mango"", ""Orange"", ""Peach""];

public class Person
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Job { get; set; }
}";

    private readonly string example2RazorCode = @"
<BitBasicList Items=""emptyPeople"" Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px; height: 150px;"">
    <RowTemplate Context=""person"">
        <div role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
            Name: <strong>@person.FirstName</strong>
        </div>
    </RowTemplate>
    <EmptyTemplate>
        <BitStack Alignment=""BitAlignment.Center"" Style=""height: 150px;"">
            <BitIcon IconName=""@BitIconName.SearchIssue"" Size=""BitSize.Large"" />
            <BitText Typography=""BitTypography.Body1"">Nobody to show here yet.</BitText>
        </BitStack>
    </EmptyTemplate>
</BitBasicList>";
    private readonly string example2CsharpCode = @"
private readonly List<Person> emptyPeople = [];

public class Person
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Job { get; set; }
}";

    private readonly string example3RazorCode = @"
<BitBasicList Items=""fewPeople"" StickyHeader TabIndex=""0"" AriaLabel=""People"" Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px; height: 300px;"">
    <HeaderTemplate>
        <BitStack Horizontal HorizontalAlign=""BitAlignment.SpaceBetween""
                  Style=""padding: 0.5rem 1rem; background: var(--bit-clr-bg-sec);"">
            <BitText Typography=""BitTypography.Subtitle1"">People</BitText>
            <BitTag Color=""BitColor.Info"">@fewPeople.Count</BitTag>
        </BitStack>
    </HeaderTemplate>
    <RowTemplate Context=""person"">
        <div role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
            Name: <strong>@person.FirstName</strong>
        </div>
    </RowTemplate>
    <FooterTemplate>
        <BitStack Alignment=""BitAlignment.Center"" Style=""padding: 0.5rem;"">
            <BitText Typography=""BitTypography.Caption1"">- end of the list -</BitText>
        </BitStack>
    </FooterTemplate>
</BitBasicList>";
    private readonly string example3CsharpCode = @"
private readonly List<Person> fewPeople = [.. Enumerable.Range(0, 100).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""Person {i + 1}"",
    LastName = $""Person Family {i + 1}"",
    Job = $""Programmer {i + 1}""
})];

public class Person
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Job { get; set; }
}";

    private readonly string example4RazorCode = @"
<BitToggleButton @bind-Checked=""isLoading"" Text=""@(isLoading ? ""Stop loading"" : ""Start loading"")"" />
<br /><br />
<BitStack Horizontal Wrap>
    <BitBasicList Items=""fewPeople"" Loading=""isLoading"" LoadingLabel=""Fetching people..."" TabIndex=""0"" AriaLabel=""People""
                  Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px; height: 200px; flex: 1 1 250px;"">
        <RowTemplate Context=""person"">
            <div role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
                Name: <strong>@person.FirstName</strong>
            </div>
        </RowTemplate>
    </BitBasicList>
    <BitBasicList Items=""fewPeople"" Loading=""isLoading"" TabIndex=""0"" AriaLabel=""People""
                  Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px; height: 200px; flex: 1 1 250px;"">
        <RowTemplate Context=""person"">
            <div role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
                Name: <strong>@person.FirstName</strong>
            </div>
        </RowTemplate>
        <LoadingTemplate>
            <BitStack Horizontal Alignment=""BitAlignment.Center"">
                <BitRollingSquareLoading />
                <BitText>Custom loading template</BitText>
            </BitStack>
        </LoadingTemplate>
    </BitBasicList>
</BitStack>";
    private readonly string example4CsharpCode = @"
private bool isLoading;

private readonly List<Person> fewPeople = [.. Enumerable.Range(0, 100).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""Person {i + 1}"",
    LastName = $""Person Family {i + 1}"",
    Job = $""Programmer {i + 1}""
})];

public class Person
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Job { get; set; }
}";

    private readonly string example5RazorCode = @"
<BitBasicList Virtualize
              TabIndex=""0""
              AriaLabel=""People""
              ItemSize=""140""
              OverscanCount=""5""
              Items=""lotsOfPeople""
              Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px;"">
    <RowTemplate Context=""person"">
        <div @key=""person.Id"" role=""listitem""
             style=""height: 140px; box-sizing: border-box; display: flex; align-items: center; gap: 1rem; padding: 0 20px; border-bottom: 1px solid var(--bit-clr-brd-sec);"">
            <img width=""100"" height=""100"" alt="""" src=""https://picsum.photos/100/100?random=@(person.Id)"">
            <div>
                <div>Id: <strong>@person.Id</strong></div>
                <div>Full Name: <strong>@person.FirstName @person.LastName</strong></div>
                <div>Job: <strong>@person.Job</strong></div>
            </div>
        </div>
    </RowTemplate>
</BitBasicList>";
    private readonly string example5CsharpCode = @"
private readonly List<Person> lotsOfPeople = [.. Enumerable.Range(0, 8000).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""Person {i + 1}"",
    LastName = $""Person Family {i + 1}"",
    Job = $""Programmer {i + 1}""
})];

public class Person
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Job { get; set; }
}";

    private readonly string example6RazorCode = @"
<BitBasicList Virtualize
              TabIndex=""0""
              AriaLabel=""Products""
              ItemSize=""83""
              TItem=""ProductDto""
              ItemsProvider=""productsProvider""
              Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px;"">
    <RowTemplate Context=""product"">
        <div @key=""product.Id"" role=""listitem"" style=""border-bottom: 1px solid var(--bit-clr-brd-sec); padding: 5px 20px;"">
            <div>Id: <strong>@product.Id</strong></div>
            <div>Name: <strong>@product.Name</strong></div>
            <div>Price: <strong>@product.Price</strong></div>
        </div>
    </RowTemplate>
    <VirtualizePlaceholder>
        <div role=""listitem"" style=""border-bottom: 1px solid var(--bit-clr-brd-sec); padding: 5px 20px;"">
            <div>Id: <strong>Loading...</strong></div>
            <div>Name: <strong>Loading...</strong></div>
            <div>Price: <strong>Loading...</strong></div>
        </div>
    </VirtualizePlaceholder>
</BitBasicList>";
    private readonly string example6CsharpCode = @"
[Inject] private HttpClient HttpClient { get; set; } = default!;
[Inject] private NavigationManager NavManager { get; set; } = default!;

private BitBasicListItemsProvider<ProductDto> productsProvider;

protected override void OnInitialized()
{
    productsProvider = async req =>
    {
        try
        {
            var query = new Dictionary<string, object>()
            {
                 { ""$top"", req.Count},
                 { ""$skip"", req.StartIndex }
            };

            var url = NavManager.GetUriWithQueryParameters(""api/Products/GetProducts"", query);

            var data = await HttpClient.GetFromJsonAsync(url, AppJsonContext.Default.PagedResultProductDto);

            return BitBasicListItemsProviderResult.From(data!.Items, data!.TotalCount);
        }
        catch
        {
            return BitBasicListItemsProviderResult.Empty<ProductDto>();
        }
    };

    base.OnInitialized();
}

public class ProductDto
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public decimal Price { get; set; }
    public int CategoryId { get; set; }
}

[JsonSerializable(typeof(PagedResult<ProductDto>))]
public partial class AppJsonContext : JsonSerializerContext { }";

    private readonly string example7RazorCode = @"
<BitBasicList Virtualize
              TabIndex=""0""
              AriaLabel=""Products by category""
              ItemSize=""32""
              TItem=""CategoryOrProductDto""
              ItemsProvider=""categoriesAndProductsProvider""
              Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px;"">
    @* Every row and the placeholder are 32px tall on purpose: the virtualization sizes its scroll
       region by a single item size, so rows of differing heights keep it correcting that size on
       every render and never let the list settle. *@
    <RowTemplate Context=""catOrProd"">
        @if (catOrProd.IsProduct)
        {
            <div @key=""@($""{catOrProd.CategoryId}-{catOrProd.ProductId}"")"" role=""listitem""
                 style=""height: 32px; box-sizing: border-box; border-bottom: 1px solid var(--bit-clr-brd-sec); padding: 5px 10px; display: flex; flex-flow: row; align-items: center; white-space: nowrap; overflow: hidden;"">
                <div style=""width: 240px; overflow: hidden; text-overflow: ellipsis;"">Name: <strong>@catOrProd.Name</strong></div>
                <div>Price: <strong>@catOrProd.Price</strong></div>
            </div>
        }
        else
        {
            <div @key=""catOrProd.CategoryId"" role=""listitem""
                 style=""height: 32px; box-sizing: border-box; border-bottom: 1px solid var(--bit-clr-brd-sec); padding: 5px 20px; display: flex; align-items: center; white-space: nowrap; overflow: hidden; background-color: var(--bit-clr-bg-sec);"">
                <strong>@catOrProd.Name</strong>
            </div>
        }
    </RowTemplate>
    <VirtualizePlaceholder>
        <div role=""listitem"" style=""height: 32px; box-sizing: border-box; border-bottom: 1px solid var(--bit-clr-brd-sec); padding: 5px 20px; display: flex; align-items: center;"">
            Loading...
        </div>
    </VirtualizePlaceholder>
</BitBasicList>";
    private readonly string example7CsharpCode = @"
[Inject] private HttpClient HttpClient { get; set; } = default!;
[Inject] private NavigationManager NavManager { get; set; } = default!;

private BitBasicListItemsProvider<CategoryOrProductDto> categoriesAndProductsProvider;

protected override void OnInitialized()
{
    categoriesAndProductsProvider = async req =>
    {
        try
        {
            var query = new Dictionary<string, object>()
            {
                { ""$top"", req.Count},
                { ""$skip"", req.StartIndex }
            };

            var url = NavManager.GetUriWithQueryParameters(""api/Products/GetCategoriesAndProducts"", query);

            var data = await HttpClient.GetFromJsonAsync(url, AppJsonContext.Default.PagedResultCategoryOrProductDto);

            return BitBasicListItemsProviderResult.From(data!.Items, data!.TotalCount);
        }
        catch
        {
            return BitBasicListItemsProviderResult.Empty<CategoryOrProductDto>();
        }
    };

    base.OnInitialized();
}

public class CategoryOrProductDto
{
    public int? ProductId { get; set; }
    public int? CategoryId { get; set; }
    public bool IsProduct => ProductId is not null;
    public string? Name { get; set; }
    public decimal? Price { get; set; }
}

[JsonSerializable(typeof(PagedResult<CategoryOrProductDto>))]
public partial class AppJsonContext : JsonSerializerContext { }";

    private readonly string example8RazorCode = @"
<BitStack Horizontal Wrap>
    <BitBasicList LoadMore
                  LoadMoreSize=""10""
                  Items=""fewPeople""
                  LoadMoreText=""Show 10 more""
                  Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px; height: 250px; flex: 1 1 250px;"">
        <RowTemplate Context=""person"">
            <div role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
                Name: <strong>@person.FirstName</strong>
            </div>
        </RowTemplate>
    </BitBasicList>

    <BitBasicList LoadMore
                  ItemsProvider=""loadMoreProvider""
                  OnLoadMore=""c => loadedCount = c""
                  Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px; height: 250px; flex: 1 1 250px;"">
        <RowTemplate Context=""person"">
            <div @key=""person.Id"" role=""listitem"" style=""border-bottom: 1px solid var(--bit-clr-brd-sec); padding: 5px 20px; margin: 10px;"">
                Full Name: <b>@person.FirstName @person.LastName</b>
            </div>
        </RowTemplate>
        <LoadMoreTemplate Context=""isLoadingMore"">
            <BitStack FitHeight Horizontal Alignment=""BitAlignment.Center"" Style=""padding: 1rem;"">
                @if (isLoadingMore)
                {
                    <BitRollingSquareLoading />
                    <BitText>Loading...</BitText>
                }
                else
                {
                    <BitIcon IconName=""@BitIconName.Download"" />
                    <BitText>Load more people</BitText>
                }
            </BitStack>
        </LoadMoreTemplate>
    </BitBasicList>

    <BitBasicList LoadMore
                  Virtualize
                  ItemsProvider=""loadMoreVirtualizeProvider""
                  Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px; height: 250px; flex: 1 1 250px;"">
        <RowTemplate Context=""person"">
            <div @key=""person.Id"" role=""listitem"" style=""border-bottom: 1px solid var(--bit-clr-brd-sec); padding: 5px 20px; margin: 10px;"">
                Full Name: <b>@person.FirstName @person.LastName</b>
            </div>
        </RowTemplate>
    </BitBasicList>
</BitStack>
<br />
<div>Loaded so far (second list): <b>@loadedCount</b></div>";
    private readonly string example8CsharpCode = @"
private int loadedCount;

private readonly List<Person> fewPeople = [.. Enumerable.Range(0, 100).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""Person {i + 1}"",
    LastName = $""Person Family {i + 1}"",
    Job = $""Programmer {i + 1}""
})];

private readonly List<Person> lotsOfPeople = [.. Enumerable.Range(0, 8000).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""Person {i + 1}"",
    LastName = $""Person Family {i + 1}"",
    Job = $""Programmer {i + 1}""
})];

private BitBasicListItemsProvider<Person> loadMoreProvider = default!;
private BitBasicListItemsProvider<Person> loadMoreVirtualizeProvider = default!;

protected override void OnInitialized()
{
    loadMoreProvider = async req =>
    {
        await Task.Delay(1000);

        return BitBasicListItemsProviderResult.From([.. fewPeople.Skip(req.StartIndex).Take(req.Count)], fewPeople.Count);
    };

    loadMoreVirtualizeProvider = async req =>
    {
        await Task.Delay(500);

        return BitBasicListItemsProviderResult.From([.. lotsOfPeople.Skip(req.StartIndex).Take(req.Count)], lotsOfPeople.Count);
    };

    base.OnInitialized();
}

public class Person
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Job { get; set; }
}";

    private readonly string example9RazorCode = @"
<BitBasicList LoadMore
              AutoLoad
              AutoLoadThreshold=""150""
              ItemsProvider=""autoLoadProvider""
              Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px; height: 300px;"">
    <RowTemplate Context=""person"">
        <div @key=""person.Id"" role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
            Full Name: <b>@person.FirstName @person.LastName</b>
        </div>
    </RowTemplate>
    <LoadMoreTemplate>
        <BitStack FitHeight Horizontal Alignment=""BitAlignment.Center"" Style=""padding: 1rem;"">
            <BitRollingSquareLoading />
            <BitText>Loading more people...</BitText>
        </BitStack>
    </LoadMoreTemplate>
</BitBasicList>";
    private readonly string example9CsharpCode = @"
private readonly List<Person> lotsOfPeople = [.. Enumerable.Range(0, 8000).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""Person {i + 1}"",
    LastName = $""Person Family {i + 1}"",
    Job = $""Programmer {i + 1}""
})];

private BitBasicListItemsProvider<Person> autoLoadProvider = default!;

protected override void OnInitialized()
{
    autoLoadProvider = async req =>
    {
        await Task.Delay(700);

        return BitBasicListItemsProviderResult.From([.. lotsOfPeople.Skip(req.StartIndex).Take(req.Count)], lotsOfPeople.Count);
    };

    base.OnInitialized();
}

public class Person
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Job { get; set; }
}";

    private readonly string example10RazorCode = @"
<BitBasicList Horizontal Items=""fewPeople"" TabIndex=""0"" AriaLabel=""People"" Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px;"">
    <RowTemplate Context=""person"">
        <div role=""listitem"" style=""width: 150px; margin: 10px; padding: 10px; text-align: center; background-color: var(--bit-clr-bg-sec);"">
            <div><strong>@person.FirstName</strong></div>
            <div>@person.Job</div>
        </div>
    </RowTemplate>
</BitBasicList>

<BitBasicList Items=""fewPeople""
              TabIndex=""0""
              AriaLabel=""People""
              Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px; height: 300px;""
              Styles=""@(new() { Items = ""display: grid; gap: 10px; padding: 10px; grid-template-columns: repeat(auto-fill, minmax(150px, 1fr));"" })"">
    <RowTemplate Context=""person"">
        <div role=""listitem"" style=""padding: 10px; text-align: center; background-color: var(--bit-clr-bg-sec);"">
            <div><strong>@person.FirstName</strong></div>
            <div>@person.Job</div>
        </div>
    </RowTemplate>
</BitBasicList>";
    private readonly string example10CsharpCode = @"
private readonly List<Person> fewPeople = [.. Enumerable.Range(0, 100).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""Person {i + 1}"",
    LastName = $""Person Family {i + 1}"",
    Job = $""Programmer {i + 1}""
})];

public class Person
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Job { get; set; }
}";

    private readonly string example11RazorCode = @"
<BitStack Horizontal Wrap>
    <BitButton OnClick=""() => listRef?.ScrollToStartAsync(true) ?? Task.CompletedTask"">Scroll to start</BitButton>
    <BitButton OnClick=""() => listRef?.ScrollToEndAsync(true) ?? Task.CompletedTask"">Scroll to end</BitButton>
    <BitButton OnClick=""() => listRef?.ScrollToIndexAsync(50, true) ?? Task.CompletedTask"">Scroll to #51</BitButton>
    <BitButton OnClick=""AddPerson"">Add a person</BitButton>
</BitStack>
<br />
<BitBasicList @ref=""listRef"" Items=""mutablePeople"" TabIndex=""0"" AriaLabel=""People"" Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px; height: 250px;"">
    <RowTemplate Context=""person"">
        <div role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
            <strong>@person.Id</strong> - @person.FirstName
        </div>
    </RowTemplate>
</BitBasicList>";
    private readonly string example11CsharpCode = @"
private bool scrollToEndPending;
private BitBasicList<Person>? listRef;

private readonly List<Person> mutablePeople = [.. Enumerable.Range(0, 100).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""Person {i + 1}"",
    LastName = $""Person Family {i + 1}"",
    Job = $""Programmer {i + 1}""
})];

private async Task AddPerson()
{
    var id = mutablePeople.Count + 1;

    mutablePeople.Add(new Person
    {
        Id = id,
        FirstName = $""Person {id}"",
        LastName = $""Person Family {id}"",
        Job = $""Programmer {id}""
    });

    // The collection instance itself did not change, so the list is told to pick up its new contents.
    if (listRef is not null)
    {
        await listRef.RefreshDataAsync();

        // The new row is only scrollable to once it has been rendered, so the scrolling waits for that render.
        scrollToEndPending = true;
    }
}

protected override async Task OnAfterRenderAsync(bool firstRender)
{
    if (scrollToEndPending && listRef is not null)
    {
        scrollToEndPending = false;

        await listRef.ScrollToEndAsync(true);
    }

    await base.OnAfterRenderAsync(firstRender);
}

public class Person
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Job { get; set; }
}";

    private readonly string example12RazorCode = @"
<BitBasicList LoadMore
              TabIndex=""0""
              LoadMoreSize=""10""
              AriaLabel=""Team members""
              LoadingLabel=""Loading more team members...""
              ItemsProvider=""accessibleProvider""
              Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px; height: 250px;"">
    <RowTemplate Context=""person"">
        <div @key=""person.Id"" role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
            @person.FirstName, @person.Job
        </div>
    </RowTemplate>
</BitBasicList>";
    private readonly string example12CsharpCode = @"
private readonly List<Person> teamMembers = [.. Enumerable.Range(0, 25).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""Member {i + 1}"",
    LastName = $""Member Family {i + 1}"",
    Job = $""Engineer {i + 1}""
})];

private BitBasicListItemsProvider<Person> accessibleProvider = default!;

protected override void OnInitialized()
{
    accessibleProvider = async req =>
    {
        await Task.Delay(800);

        return BitBasicListItemsProviderResult.From([.. teamMembers.Skip(req.StartIndex).Take(req.Count)], teamMembers.Count);
    };

    base.OnInitialized();
}

public class Person
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Job { get; set; }
}";

    private readonly string example13RazorCode = @"
<BitParams Parameters=""@basicListParams"">
    <div style=""display: grid; gap: 1rem; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));"">
        <BitBasicList Items=""fewPeople"">
            <RowTemplate Context=""person"">
                <div role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
                    @person.FirstName
                </div>
            </RowTemplate>
        </BitBasicList>

        <BitBasicList Items=""fruits"" />

        <BitBasicList Items=""fewPeople"" LoadMoreText=""Its own text"">
            <RowTemplate Context=""person"">
                <div role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
                    @person.Job
                </div>
            </RowTemplate>
        </BitBasicList>
    </div>
</BitParams>";
    private readonly string example13CsharpCode = @"
private readonly BitBasicListParams[] basicListParams =
[
    new()
    {
        LoadMore = true,
        LoadMoreSize = 5,
        LoadMoreText = ""Show more"",
        Style = ""height: 200px; border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px;"",
    }
];

private readonly List<Person> fewPeople = [.. Enumerable.Range(0, 100).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""Person {i + 1}"",
    LastName = $""Person Family {i + 1}"",
    Job = $""Programmer {i + 1}""
})];

private readonly List<string> fruits = [""Apple"", ""Apricot"", ""Banana"", ""Cherry"", ""Fig"",
                                        ""Grape"", ""Lemon"", ""Mango"", ""Orange"", ""Peach""];

public class Person
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Job { get; set; }
}";

    private readonly string example14RazorCode = @"
<div>Class:</div><br />
<BitBasicList Virtualize
              TabIndex=""0""
              AriaLabel=""People""
              Items=""lotsOfPeople""
              Class=""custom-class""
              Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px;"">
    <RowTemplate Context=""person"">
        <div @key=""person.Id"" role=""listitem"" class=""list-item"">
            <span>Id: <strong>@person.Id</strong></span>
            <span>Full Name: <strong>@person.FirstName</strong></span>
            <span>Job: <strong>@person.Job</strong></span>
        </div>
    </RowTemplate>
</BitBasicList>
<br /><br />
<div>Styles:</div><br />
<BitBasicList LoadMore
              Items=""fewPeople""
              Styles=""@(new() { Root = ""border: 1px solid #b33a1a; border-radius: 4px; height: 250px;"",
                                Header = ""padding: 0.5rem 1rem; font-weight: bold; background: #b33a1a; color: white;"",
                                LoadMoreText = ""color: #b33a1a; font-weight: bold;"" })"">
    <HeaderTemplate>People</HeaderTemplate>
    <RowTemplate Context=""person"">
        <div role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
            Name: <strong>@person.FirstName</strong>
        </div>
    </RowTemplate>
</BitBasicList>
<br /><br />
<div>CSS variables:</div><br />
<BitBasicList LoadMore
              Items=""fewPeople""
              Style=""--bit-BasicList-height: 200px;
                     --bit-BasicList-load-more-color: white;
                     --bit-BasicList-load-more-hover-color: white;
                     --bit-BasicList-load-more-background: seagreen;
                     --bit-BasicList-load-more-hover-background: darkgreen;
                     --bit-BasicList-focus-color: seagreen;
                     border: 1px solid seagreen; border-radius: 4px;"">
    <RowTemplate Context=""person"">
        <div role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
            Name: <strong>@person.FirstName</strong>
        </div>
    </RowTemplate>
</BitBasicList>";
    private readonly string example14CsharpCode = @"
private readonly List<Person> lotsOfPeople = [.. Enumerable.Range(0, 8000).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""Person {i + 1}"",
    LastName = $""Person Family {i + 1}"",
    Job = $""Programmer {i + 1}""
})];

private readonly List<Person> fewPeople = [.. Enumerable.Range(0, 100).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""Person {i + 1}"",
    LastName = $""Person Family {i + 1}"",
    Job = $""Programmer {i + 1}""
})];

public class Person
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Job { get; set; }
}";
    private const string example14ScssCode = @"
.custom-class {
    .list-item {
        gap: 0.5rem;
        color: white;
        display: flex;
        padding: 1rem;
        margin: 0.5rem;
        flex-wrap: wrap;
        border-radius: 0.25rem;
        background-color: #b33a1a;
    }
}";

    private readonly DemoCodeFile[] example14CodeFiles =
    [
        new("BitBasicListDemo.razor.scss", example14ScssCode),
    ];

    private readonly string example15RazorCode = @"
<BitBasicList Dir=""BitDir.Rtl"" Items=""fewPeopleRtl"" TabIndex=""0"" AriaLabel=""افراد"" Style=""border: 1px solid var(--bit-clr-brd-sec); border-radius: 4px;"">
    <RowTemplate Context=""person"">
        <div role=""listitem"" style=""padding: 5px 20px; margin: 10px; background-color: var(--bit-clr-bg-sec);"">
            <p>شناسه: <strong>@person.Id</strong></p>
            <p>نام کامل: <strong>@person.FirstName @person.LastName</strong></p>
            <p>شغل: <strong>@person.Job</strong></p>
        </div>
    </RowTemplate>
</BitBasicList>";
    private readonly string example15CsharpCode = @"
private readonly List<Person> fewPeopleRtl = [.. Enumerable.Range(0, 100).Select(i => new Person
{
    Id = i + 1,
    FirstName = $""شخص {i + 1}"",
    LastName = $""نام خانواگی شخص {i + 1}"",
    Job = $""برنامه نویس {i + 1}""
})];

public class Person
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Job { get; set; }
}";
}
