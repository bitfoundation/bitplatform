namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Inputs.Dropdown;

public partial class _BitDropdownCustomDemo
{
    [Inject] private HttpClient HttpClient { get; set; } = default!;
    [Inject] private NavigationManager NavManager { get; set; } = default!;


    private readonly IBitComponentParams[] dropdownParams =
    [
        new BitDropdownParams
        {
            ShowClearButton = true,
            ShowSearchBox = true,
            SearchBoxPlaceholder = "Search the list",
        },
        new BitDropdownParams<Product, string>
        {
            NameSelectors = new()
            {
                Id = { Selector = c => c.Key },
                ItemType = { Selector = c => c.Type },
                Text = { Selector = c => c.Text },
                Value = { Selector = c => c.Value },
            },
            Placeholder = "Select an item",
        }
    ];

    private BitDropdownNameSelectors<Product, string> nameSelectors = new()
    {
        AriaLabel = { Selector = c => c.Label },
        Class = { Selector = c => c.CssClass },
        Id = { Selector = c => c.Key },
        Data = { Selector = c => c.Payload },
        IsDisabled = { Selector = c => c.Disabled },
        IsHidden = { Selector = c => c.Visible is false },
        ItemType = { Selector = c => c.Type },
        Style = { Selector = c => c.CssStyle },
        Text = { Selector = c => c.Text },
        Title = { Selector = c => c.Title },
        Value = { Selector = c => c.Value },
        Icon = { Selector = c => c.Icon },
        IconName = { Selector = c => c.IconName },
    };

    private BitDropdownNameSelectors<Product, string> comboBoxNameSelectors = new()
    {
        AriaLabel = { Selector = c => c.Label },
        Class = { Selector = c => c.CssClass },
        Id = { Selector = c => c.Key },
        Data = { Selector = c => c.Payload },
        IsDisabled = { Selector = c => c.Disabled },
        IsHidden = { Selector = c => c.Visible is false },
        ItemType = { Selector = c => c.Type },
        Style = { Selector = c => c.CssStyle },
        Text = { Selector = c => c.Text },
        Title = { Selector = c => c.Title },
        Value = { Selector = c => c.Value },
        Icon = { Selector = c => c.Icon },
        IconName = { Selector = c => c.IconName },
        ValueSetter = (Product item, string value) => item.Value = value,
        TextSetter = (string text, Product item) => item.Text = text
    };


    private List<Product> GetBasicCustoms() =>
    [
        new() { Text = "Fruits", Type = BitDropdownItemType.Header },
        new() { Text = "Apple", Value = "f-app" },
        new() { Text = "Banana", Value = "f-ban" },
        new() { Text = "Orange", Value = "f-ora", Disabled = true },
        new() { Text = "Grape", Value = "f-gra" },
        new() { Type = BitDropdownItemType.Divider },
        new() { Text = "Vegetables", Type = BitDropdownItemType.Header },
        new() { Text = "Broccoli", Value = "v-bro" },
        new() { Text = "Carrot", Value = "v-car" },
        new() { Text = "Lettuce", Value = "v-let" }
    ];

    private List<Product> GetAccentedCustoms() =>
    [
        new() { Text = "José", Value = "n-jos" },
        new() { Text = "Renée", Value = "n-ren" },
        new() { Text = "Müller", Value = "n-mul" },
        new() { Text = "Ångström", Value = "n-ang" },
        new() { Text = "Zoë", Value = "n-zoe" },
        new() { Text = "Smith", Value = "n-smi" }
    ];

    private List<Product> GetDataCustoms() =>
    [
        new() { Type = BitDropdownItemType.Header, Text = "Items", Payload = new DropdownItemData { IconName = "BulletedList2" } },
        new() { Text = "Item a", Value = "A", Payload = new DropdownItemData { IconName = "Memo" } },
        new() { Text = "Item b", Value = "B", Payload = new DropdownItemData { IconName = "Print" } },
        new() { Text = "Item c", Value = "C", Payload = new DropdownItemData { IconName = "ShoppingCart" } },
        new() { Type = BitDropdownItemType.Divider },
        new() { Type = BitDropdownItemType.Header, Text = "More Items", Payload = new DropdownItemData { IconName = "BulletedTreeList" } },
        new() { Text = "Item d", Value = "D", Payload = new DropdownItemData { IconName = "Train" } },
        new() { Text = "Item e", Value = "E", Payload = new DropdownItemData { IconName = "Repair" } },
        new() { Text = "Item f", Value = "F", Payload = new DropdownItemData { IconName = "Running" } }
    ];

    private ICollection<Product>? virtualizeCustoms1;
    private ICollection<Product>? virtualizeCustoms2;
    private ICollection<Product>? virtualizeCustoms3;

    private List<Product> GetExternalIconCustoms() =>
    [
        new() { Type = BitDropdownItemType.Header, Text = "Fruits" },
        new() { Text = "Apple", Value = "f-app", IconName = nameof(BitIconName.AllApps) },
        new() { Text = "Banana", Value = "f-ban", IconName = nameof(BitIconName.Calculator) },
        new() { Text = "Orange", Value = "f-ora", IconName = nameof(BitIconName.FavoriteStar), Disabled = true },
        new() { Text = "Grape", Value = "f-gra", IconName = nameof(BitIconName.Edit) },
        new() { Type = BitDropdownItemType.Divider },
        new() { Type = BitDropdownItemType.Header, Text = "Vegetables" },
        new() { Text = "Broccoli", Value = "v-bro", IconName = nameof(BitIconName.Health) },
        new() { Text = "Carrot", Value = "v-car", IconName = nameof(BitIconName.Add) },
        new() { Text = "Lettuce", Value = "v-let", IconName = nameof(BitIconName.ChevronDown) }
    ];

    private List<Product> GetExternalIconFaCustoms() =>
    [
        new() { Type = BitDropdownItemType.Header, Text = "Fruits" },
        new() { Text = "Apple", Value = "f-app", Icon = BitIconInfo.Css("fa-solid fa-apple-whole") },
        new() { Text = "Banana", Value = "f-ban", Icon = BitIconInfo.Css("fa-solid fa-moon") },
        new() { Text = "Orange", Value = "f-ora", Icon = BitIconInfo.Fa("solid lemon"), Disabled = true },
        new() { Text = "Grape", Value = "f-gra", Icon = BitIconInfo.Css("fa-solid fa-droplet") },
        new() { Type = BitDropdownItemType.Divider },
        new() { Type = BitDropdownItemType.Header, Text = "Vegetables" },
        new() { Text = "Broccoli", Value = "v-bro", Icon = BitIconInfo.Css("fa-solid fa-seedling") },
        new() { Text = "Carrot", Value = "v-car", Icon = BitIconInfo.Css("fa-solid fa-carrot") },
        new() { Text = "Lettuce", Value = "v-let", Icon = BitIconInfo.Css("fa-solid fa-leaf") }
    ];

    private List<Product> GetExternalIconBiCustoms() =>
    [
        new() { Type = BitDropdownItemType.Header, Text = "Fruits" },
        new() { Text = "Apple", Value = "f-app", Icon = BitIconInfo.Bi("apple") },
        new() { Text = "Banana", Value = "f-ban", Icon = BitIconInfo.Bi("flower1") },
        new() { Text = "Orange", Value = "f-ora", Icon = BitIconInfo.Css("bi bi-sun"), Disabled = true },
        new() { Text = "Grape", Value = "f-gra", Icon = BitIconInfo.Bi("droplet-fill") },
        new() { Type = BitDropdownItemType.Divider },
        new() { Type = BitDropdownItemType.Header, Text = "Vegetables" },
        new() { Text = "Broccoli", Value = "v-bro", Icon = BitIconInfo.Bi("tree-fill") },
        new() { Text = "Carrot", Value = "v-car", Icon = BitIconInfo.Bi("egg") },
        new() { Text = "Lettuce", Value = "v-let", Icon = BitIconInfo.Bi("flower2") }
    ];

    private List<Product> GetRtlCustoms() =>
    [
        new() { Type = BitDropdownItemType.Header, Text = "میوه ها" },
        new() { Text = "سیب", Value = "f-app" },
        new() { Text = "موز", Value = "f-ban" },
        new() { Text = "پرتقال", Value = "f-ora", Disabled = true },
        new() { Text = "انگور", Value = "f-gra" },
        new() { Type = BitDropdownItemType.Divider },
        new() { Type = BitDropdownItemType.Header, Text = "سیزیجات" },
        new() { Text = "کلم بروكلی", Value = "v-bro" },
        new() { Text = "هویج", Value = "v-car" },
        new() { Text = "کاهو", Value = "v-let" }
    ];
    private ICollection<Product>? dropDirectionCustoms;
    private List<Product> GetStyleClassCustoms() => new()
    {
        new() { Type = BitDropdownItemType.Header, Text = "Fruits", CssStyle = "text-align: center;" },
        new() { Text = "Apple", Value = "f-app", CssClass = "custom-fruit" },
        new() { Text = "Banana", Value = "f-ban", CssClass = "custom-fruit" },
        new() { Text = "Orange", Value = "f-ora", Disabled = true, CssClass = "custom-fruit" },
        new() { Text = "Grape", Value = "f-gra", CssClass = "custom-fruit" },
        new() { Type = BitDropdownItemType.Divider, CssStyle = "padding: 0 0.25rem;" },
        new() { Type = BitDropdownItemType.Header, Text = "Vegetables", CssStyle = "text-align: center;" },
        new() { Text = "Broccoli", Value = "v-bro", CssClass = "custom-veg" },
        new() { Text = "Carrot", Value = "v-car", CssClass = "custom-veg" },
        new() { Text = "Lettuce", Value = "v-let", CssClass = "custom-veg" }
    };
    private List<Product> comboBoxCustoms = new()
    {
        new() { Text = "Fruits", Type = BitDropdownItemType.Header },
        new() { Text = "Apple", Value = "f-app" },
        new() { Text = "Banana", Value = "f-ban" },
        new() { Text = "Orange", Value = "f-ora", Disabled = true },
        new() { Text = "Grape", Value = "f-gra" },
        new() { Type = BitDropdownItemType.Divider },
        new() { Text = "Vegetables", Type = BitDropdownItemType.Header },
        new() { Text = "Broccoli", Value = "v-bro" },
        new() { Text = "Carrot", Value = "v-car" },
        new() { Text = "Lettuce", Value = "v-let" }
    };



    private readonly List<Product> emptyCustoms = [];

    private List<Product> GetGroupedCustoms() =>
    [
        new() { Text = "Fruits", Type = BitDropdownItemType.Header },
        new() { Text = "Apple", Value = "f-app" },
        new() { Text = "Banana", Value = "f-ban" },
        new() { Text = "Orange", Value = "f-ora" },
        new() { Text = "Grape", Value = "f-gra" },
        new() { Text = "Mango", Value = "f-man" },
        new() { Text = "Peach", Value = "f-pea" },
        new() { Type = BitDropdownItemType.Divider },
        new() { Text = "Vegetables", Type = BitDropdownItemType.Header },
        new() { Text = "Broccoli", Value = "v-bro" },
        new() { Text = "Carrot", Value = "v-car" },
        new() { Text = "Lettuce", Value = "v-let" },
        new() { Text = "Potato", Value = "v-pot" },
        new() { Text = "Tomato", Value = "v-tom" },
        new() { Type = BitDropdownItemType.Divider },
        new() { Text = "Grains", Type = BitDropdownItemType.Header },
        new() { Text = "Barley", Value = "g-bar" },
        new() { Text = "Oat", Value = "g-oat" },
        new() { Text = "Rice", Value = "g-ric" },
        new() { Text = "Wheat", Value = "g-whe" },
        new() { Type = BitDropdownItemType.Divider },
        new() { Text = "Nuts", Type = BitDropdownItemType.Header },
        new() { Text = "Almond", Value = "n-alm" },
        new() { Text = "Cashew", Value = "n-cas" },
        new() { Text = "Walnut", Value = "n-wal" }
    ];

    private List<Product> GetLocalizedCustoms() =>
    [
        new() { Text = "Früchte", Type = BitDropdownItemType.Header },
        new() { Text = "Apfel", Value = "f-app" },
        new() { Text = "Banane", Value = "f-ban" },
        new() { Text = "Orange", Value = "f-ora" },
        new() { Text = "Traube", Value = "f-gra" },
        new() { Type = BitDropdownItemType.Divider },
        new() { Text = "Gemüse", Type = BitDropdownItemType.Header },
        new() { Text = "Brokkoli", Value = "v-bro" },
        new() { Text = "Karotte", Value = "v-car" }
    ];

    private IEnumerable<string?> localizationValues = ["f-app", "f-ban", "v-bro"];

    private IEnumerable<string?> selectAllValues = [];
    private IEnumerable<string?> maxSelectedValues = [];

    private bool isDropdownOpen;
    private int selectItemCounter;

    private string controlledValue = "f-app";
    private IEnumerable<string?> controlledValues = ["f-app", "f-ban"];

    private string? changedValue;
    private IEnumerable<string> changedValues = [];

    private Product? selectedItem1;
    private Product? selectedItem2;
    private Product? pickedItem;
    private Product? deselectedItem;

    private string? clearValue = "f-app";
    private IEnumerable<string?> clearValues = ["f-app", "f-ban"];
    private int clearCounter;
    private string? clearOnEscapeValue = "f-app";

    private string calloutState = "closed";
    private string focusState = "blurred";

    private string? comparerValue = "F-APP";

    private bool isLoadingItems;
    private ICollection<Product> delayedCustoms = [];

    private string? immediateSearchValue;
    private string? debouncedSearchValue;

    private string successMessage = string.Empty;
    private FormValidationDropdownModel validationModel = new();

    private string? stockValue;
    // A rule no EditContext knows about: what is in stock is only known once the item has been picked.
    private string? StockError => stockValue?.StartsWith("v-") is true ? "Vegetables are out of stock right now." : null;

    private string? closeOnSelectValue;
    private IEnumerable<string?> closeOnSelectValues = [];

    private char[] tokenSeparators = [',', ';'];
    private IEnumerable<string?> tokenSeparatorValues = [];

    private string? openOnFocusValue;

    private string? autoSelectValue;
    private string? selectTextOnFocusValue;

    private string comboBoxValueSample1 = default!;
    private string comboBoxValueSample2 = default!;
    private string comboBoxValueSample3 = default!;
    private string comboBoxValueSample4 = default!;
    private IEnumerable<string?> comboBoxValues1 = [];
    private IEnumerable<string?> comboBoxValues2 = [];
    private IEnumerable<string?> comboBoxValues3 = [];
    private IEnumerable<string?> comboBoxValues4 = [];

    private IEnumerable<Product> initialSelectedItem = [
        new()
        {
            Text = "Product 100",
            Value = "100",
            Payload = new ProductDto {
                Id = 100,
                Price = 60,
                Name = "Product 100"
            },
            Label = "Product 100",
            Type = BitDropdownItemType.Normal
        }
    ];

    private IEnumerable<Product> initialSelectedItems = [
        new()
        {
            Text = "Product 100",
            Value = "100",
            Payload = new ProductDto {
                Id = 100,
                Price = 60,
                Name = "Product 100"
            },
            Label = "Product 100",
            Type = BitDropdownItemType.Normal
        },
        new()
        {
            Text = "Product 99",
            Value = "99",
            Payload = new ProductDto {
                Id = 99,
                Price = 75,
                Name = "Product 99"
            },
            Label = "Product 99",
            Type = BitDropdownItemType.Normal
        }
    ];

    protected override void OnInitialized()
    {
        // A list of its own per example: the items carry the selected state the dropdown writes back to
        // them, so sharing one list would let each of these dropdowns overwrite the state of the others.
        virtualizeCustoms1 = Enumerable.Range(1, 10_000)
                                       .Select(p => new Product { Text = $"Produce {p}", Value = p.ToString() })
                                       .ToArray();

        virtualizeCustoms2 = Enumerable.Range(1, 10_000)
                                       .Select(p => new Product { Text = $"Produce {p}", Value = p.ToString() })
                                       .ToArray();

        virtualizeCustoms3 = Enumerable.Range(1, 10_000)
                                       .Select(p => new Product { Text = $"Produce {p}", Value = p.ToString() })
                                       .ToArray();

        dropDirectionCustoms = Enumerable.Range(1, 15)
                                         .Select(p => new Product { Text = $"Produce {p}", Value = p.ToString() })
                                         .ToArray();

        base.OnInitialized();
    }


    private async Task HandleValidSubmit()
    {
        successMessage = "Form Submitted Successfully!";
        await Task.Delay(3000);
        successMessage = string.Empty;
        validationModel = new();
        StateHasChanged();
    }

    private void HandleInvalidSubmit()
    {
        successMessage = string.Empty;
    }

    private void HandleOnDynamicAdd(Product item)
    {
        comboBoxCustoms.Add(item);
    }

    private void HandleOnCalloutOpen() => calloutState = "opened";

    private void HandleOnCalloutClose() => calloutState = "closed";

    private void HandleOnFocusIn() => focusState = "focused";

    private void HandleOnFocusOut() => focusState = "blurred";

    private async Task LoadDelayedCustoms()
    {
        isLoadingItems = true;
        delayedCustoms = [];

        await Task.Delay(2000);

        delayedCustoms = GetBasicCustoms();
        isLoadingItems = false;
    }

    private async ValueTask<BitDropdownItemsProviderResult<Product>> LoadItems(
        BitDropdownItemsProviderRequest<Product> request)
    {
        try
        {
            // https://docs.microsoft.com/en-us/odata/concepts/queryoptions-overview

            var query = new Dictionary<string, object?>()
            {
                { "$top", request.Count == 0 ? 50 : request.Count },
                { "$skip", request.StartIndex }
            };

            if (string.IsNullOrEmpty(request.Search) is false)
            {
                query.Add("$filter", $"contains(Name,'{request.Search}')");
            }

            var url = NavManager.GetUriWithQueryParameters("api/Products/GetProducts", query);

            var data = await HttpClient.GetFromJsonAsync(url, AppJsonContext.Default.PagedResultProductDto);

            var items = data!.Items!.Select(i => new Product
            {
                Text = i.Name,
                Value = i.Id.ToString(),
                Payload = i,
                Label = i.Name,
                Disabled = false,
                Type = BitDropdownItemType.Normal
            }).ToList();

            return BitDropdownItemsProviderResult.From(items, data!.TotalCount);
        }
        catch
        {
            return BitDropdownItemsProviderResult.From(new List<Product>(), 0);
        }
    }
}
