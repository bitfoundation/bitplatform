namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.TransferList;

public partial class BitTransferListDemo
{
    private readonly string example1RazorCode = @"
<BitTransferList Items=""people"" @bind-Value=""basicValue"" />
<br />
<div>Value: @(basicValue is null ? ""null"" : string.Join("", "", basicValue))</div>";
    private readonly string example1CsharpCode = @"
private ICollection<int>? basicValue = [6, 1];

private readonly List<BitListBoxItem<int>> people =
[
    new() { Text = ""Ada Lovelace"", Value = 1 },
    new() { Text = ""Alan Turing"", Value = 2 },
    new() { Text = ""Barbara Liskov"", Value = 3 },
    new() { Text = ""Dennis Ritchie"", Value = 4 },
    new() { Text = ""Edsger Dijkstra"", Value = 5 },
    new() { Text = ""Grace Hopper"", Value = 6 },
    new() { Text = ""Ken Thompson"", Value = 7 },
    new() { Text = ""Margaret Hamilton"", Value = 8 }
];";

    private readonly string example2RazorCode = @"
<BitTransferList Label=""Team members""
                 SourceTitle=""Everyone""
                 TargetTitle=""On the team""
                 Items=""people""
                 DefaultValue=""@([2, 3])"" />";
    private readonly string example2CsharpCode = @"
private readonly List<BitListBoxItem<int>> people =
[
    new() { Text = ""Ada Lovelace"", Value = 1 },
    new() { Text = ""Alan Turing"", Value = 2 },
    new() { Text = ""Barbara Liskov"", Value = 3 },
    new() { Text = ""Dennis Ritchie"", Value = 4 },
    new() { Text = ""Edsger Dijkstra"", Value = 5 },
    new() { Text = ""Grace Hopper"", Value = 6 },
    new() { Text = ""Ken Thompson"", Value = 7 },
    new() { Text = ""Margaret Hamilton"", Value = 8 }
];";

    private readonly string example3RazorCode = @"
<BitTransferList Label=""Columns"" Items=""columns"" DefaultValue=""@([""name""])"" />
<br /><br />
<BitTransferList Label=""ItemTemplate"" Items=""columns"" DefaultValue=""@([""name""])"">
    <ItemTemplate Context=""column"">
        <div style=""display: flex; gap: 1rem; justify-content: space-between;"">
            <b>@column.Text</b>
            <span>@column.Description</span>
        </div>
    </ItemTemplate>
</BitTransferList>";
    private readonly string example3CsharpCode = @"
private readonly List<BitListBoxItem<string>> columns =
[
    new() { Text = ""Name"", Description = ""Text"", IconName = BitIconName.TextField, Value = ""name"" },
    new() { Text = ""Price"", Description = ""Number"", IconName = BitIconName.NumberField, Value = ""price"" },
    new() { Text = ""Released"", Description = ""Date"", IconName = BitIconName.Calendar, Value = ""released"" },
    new() { Text = ""Rating"", Description = ""Number"", IconName = BitIconName.FavoriteStar, Value = ""rating"" },
    new() { Text = ""Category"", Description = ""Text"", IconName = BitIconName.Tag, Value = ""category"" }
];";

    private readonly string example4RazorCode = @"
<BitTransferList Label=""Languages""
                 Items=""languages""
                 NameSelectors=""languageSelectors""
                 @bind-Value=""languageCodes"" />";
    private readonly string example4CsharpCode = @"
public class Language
{
    public string Code { get; set; } = """";
    public string Name { get; set; } = """";
    public int Speakers { get; set; }
}

private ICollection<string>? languageCodes = [""fa""];

private readonly BitListBoxNameSelectors<Language, string> languageSelectors = new()
{
    Text = { Name = nameof(Language.Name) },
    Value = { Name = nameof(Language.Code) },
    Description = { Selector = l => $""{l.Speakers} million speakers"" }
};

private readonly List<Language> languages =
[
    new() { Code = ""nl"", Name = ""Dutch"", Speakers = 25 },
    new() { Code = ""en"", Name = ""English"", Speakers = 1500 },
    new() { Code = ""de"", Name = ""German"", Speakers = 130 },
    new() { Code = ""fa"", Name = ""Persian"", Speakers = 110 },
    new() { Code = ""es"", Name = ""Spanish"", Speakers = 560 }
];";

    private readonly string example5RazorCode = @"
<BitTransferList Label=""Disabled items"" Items=""membersWithOwner"" DefaultValue=""@([1, 3])"" />
<br /><br />
<BitTransferList Label=""ReadOnly"" ReadOnly Items=""people"" DefaultValue=""@([1, 3])"" />
<br /><br />
<BitTransferList Label=""Disabled"" Disabled Items=""people"" DefaultValue=""@([1, 3])"" />";
    private readonly string example5CsharpCode = @"
private readonly List<BitListBoxItem<int>> membersWithOwner =
[
    new() { Text = ""Ada Lovelace"", Description = ""Owner"", Value = 1, IsDisabled = true },
    new() { Text = ""Alan Turing"", Value = 2 },
    new() { Text = ""Barbara Liskov"", Value = 3 },
    new() { Text = ""Dennis Ritchie"", Description = ""On leave"", Value = 4, IsDisabled = true },
    new() { Text = ""Grace Hopper"", Value = 6 }
];

private readonly List<BitListBoxItem<int>> people =
[
    new() { Text = ""Ada Lovelace"", Value = 1 },
    new() { Text = ""Alan Turing"", Value = 2 },
    new() { Text = ""Barbara Liskov"", Value = 3 },
    new() { Text = ""Dennis Ritchie"", Value = 4 },
    new() { Text = ""Edsger Dijkstra"", Value = 5 },
    new() { Text = ""Grace Hopper"", Value = 6 },
    new() { Text = ""Ken Thompson"", Value = 7 },
    new() { Text = ""Margaret Hamilton"", Value = 8 }
];";

    private readonly string example6RazorCode = @"
<BitTransferList Label=""Without them"" ShowMoveAll=""false"" NoSelectAll Items=""people"" DefaultValue=""@([1, 3])"" />";
    private readonly string example6CsharpCode = @"
private readonly List<BitListBoxItem<int>> people =
[
    new() { Text = ""Ada Lovelace"", Value = 1 },
    new() { Text = ""Alan Turing"", Value = 2 },
    new() { Text = ""Barbara Liskov"", Value = 3 },
    new() { Text = ""Dennis Ritchie"", Value = 4 },
    new() { Text = ""Edsger Dijkstra"", Value = 5 },
    new() { Text = ""Grace Hopper"", Value = 6 },
    new() { Text = ""Ken Thompson"", Value = 7 },
    new() { Text = ""Margaret Hamilton"", Value = 8 }
];";

    private readonly string example7RazorCode = @"
<BitTransferList Label=""Team members"" ShowSearchBox Items=""people"" DefaultValue=""@([2, 3])"" NoResultsText=""Nobody by that name"" />

<BitTransferList Label=""SearchFunction: the start of a name""
                 TItem=""BitListBoxItem<int>""
                 TValue=""int""
                 ShowSearchBox
                 Items=""people""
                 SearchFunction=""FindByStart""
                 OnSearch=""HandleOnSearch"" />
<br />
<div>@searchText</div>";
    private readonly string example7CsharpCode = @"
private string? searchText;

private ICollection<BitListBoxItem<int>> FindByStart(ICollection<BitListBoxItem<int>> items, string text)
{
    return [.. items.Where(i => i.Text!.StartsWith(text, StringComparison.OrdinalIgnoreCase))];
}

private void HandleOnSearch(BitTransferListSearchArgs args)
{
    searchText = $""{args.Side} is searched for '{args.Text}'."";
}

private readonly List<BitListBoxItem<int>> people =
[
    new() { Text = ""Ada Lovelace"", Value = 1 },
    new() { Text = ""Alan Turing"", Value = 2 },
    new() { Text = ""Barbara Liskov"", Value = 3 },
    new() { Text = ""Dennis Ritchie"", Value = 4 },
    new() { Text = ""Edsger Dijkstra"", Value = 5 },
    new() { Text = ""Grace Hopper"", Value = 6 },
    new() { Text = ""Ken Thompson"", Value = 7 },
    new() { Text = ""Margaret Hamilton"", Value = 8 }
];";

    private readonly string example8RazorCode = @"
<BitTransferList Label=""Columns of the report"" Reorderable Items=""columns"" @bind-Value=""orderedColumns"" />
<br />
<div>Value: @(orderedColumns is null ? ""null"" : string.Join("", "", orderedColumns))</div>";
    private readonly string example8CsharpCode = @"
private ICollection<string>? orderedColumns = [""name"", ""price"", ""rating""];

private readonly List<BitListBoxItem<string>> columns =
[
    new() { Text = ""Name"", Description = ""Text"", IconName = BitIconName.TextField, Value = ""name"" },
    new() { Text = ""Price"", Description = ""Number"", IconName = BitIconName.NumberField, Value = ""price"" },
    new() { Text = ""Released"", Description = ""Date"", IconName = BitIconName.Calendar, Value = ""released"" },
    new() { Text = ""Rating"", Description = ""Number"", IconName = BitIconName.FavoriteStar, Value = ""rating"" },
    new() { Text = ""Category"", Description = ""Text"", IconName = BitIconName.Tag, Value = ""category"" }
];";

    private readonly string example9RazorCode = @"
<BitTransferList Label=""Up to three""
                 TItem=""BitListBoxItem<int>""
                 TValue=""int""
                 Items=""people""
                 @bind-Value=""limitedValue""
                 OnBeforeMove=""HandleOnBeforeMove""
                 OnMove=""HandleOnMove"" />
<br />
<div>@eventText</div>";
    private readonly string example9CsharpCode = @"
private string? eventText;
private ICollection<int>? limitedValue = [1];

private void HandleOnBeforeMove(BitTransferListBeforeMoveArgs<BitListBoxItem<int>> args)
{
    if (args.To is BitTransferListSide.Source) return;

    args.Cancel = (limitedValue?.Count ?? 0) + args.Items.Count > 3;

    if (args.Cancel) eventText = ""No more than three can be chosen."";
}

private void HandleOnMove(BitTransferListMoveArgs<BitListBoxItem<int>> args)
{
    eventText = $""{string.Join("", "", args.Items.Select(i => i.Text))} moved to {args.To}."";
}

private readonly List<BitListBoxItem<int>> people =
[
    new() { Text = ""Ada Lovelace"", Value = 1 },
    new() { Text = ""Alan Turing"", Value = 2 },
    new() { Text = ""Barbara Liskov"", Value = 3 },
    new() { Text = ""Dennis Ritchie"", Value = 4 },
    new() { Text = ""Edsger Dijkstra"", Value = 5 },
    new() { Text = ""Grace Hopper"", Value = 6 },
    new() { Text = ""Ken Thompson"", Value = 7 },
    new() { Text = ""Margaret Hamilton"", Value = 8 }
];";

    private readonly string example10RazorCode = @"
<BitTransferList Label=""Numbers"" Height=""10rem"" Items=""numbers"" @bind-Value=""numbersValue"">
    <SourceFooterTemplate>Choose the ones you like.</SourceFooterTemplate>
    <TargetFooterTemplate>
        <BitButton Variant=""BitVariant.Text"" Size=""BitSize.Small"" OnClick=""() => numbersValue = null"">Clear</BitButton>
    </TargetFooterTemplate>
</BitTransferList>";
    private readonly string example10CsharpCode = @"
private ICollection<int>? numbersValue = [7, 13];

private readonly List<BitListBoxItem<int>> numbers =
    [.. Enumerable.Range(1, 60).Select(i => new BitListBoxItem<int> { Text = $""Number {i}"", Value = i })];";

    private readonly string example11RazorCode = @"
<BitTransferList Label=""EmptyText"" Height=""6rem"" Items=""people"" TItem=""BitListBoxItem<int>"" TValue=""int"" EmptyText=""Nobody here"" />
<br /><br />
<BitTransferList Label=""EmptyTemplate"" Height=""6rem"" Items=""people"" TItem=""BitListBoxItem<int>"" TValue=""int"">
    <EmptyTemplate>
        <BitIcon IconName=""@BitIconName.People"" /> Nobody here yet
    </EmptyTemplate>
</BitTransferList>";
    private readonly string example11CsharpCode = @"
private readonly List<BitListBoxItem<int>> people =
[
    new() { Text = ""Ada Lovelace"", Value = 1 },
    new() { Text = ""Alan Turing"", Value = 2 },
    new() { Text = ""Barbara Liskov"", Value = 3 },
    new() { Text = ""Dennis Ritchie"", Value = 4 },
    new() { Text = ""Edsger Dijkstra"", Value = 5 },
    new() { Text = ""Grace Hopper"", Value = 6 },
    new() { Text = ""Ken Thompson"", Value = 7 },
    new() { Text = ""Margaret Hamilton"", Value = 8 }
];";

    private readonly string example12RazorCode = @"
<EditForm Model=""validationModel"" OnValidSubmit=""() => submitted = true"" OnInvalidSubmit=""() => submitted = false"">
    <DataAnnotationsValidator />
    <BitTransferList Label=""Team members""
                     Required
                     ShowValidationMessage
                     Name=""members""
                     Items=""people""
                     @bind-Value=""validationModel.MemberIds"" />
    <br />
    <BitButton ButtonType=""BitButtonType.Submit"">Submit</BitButton>
</EditForm>
<br />
<div>@(submitted ? ""Submitted."" : null)</div>";
    private readonly string example12CsharpCode = @"
public class TeamModel
{
    [Required(ErrorMessage = ""Choose at least one member."")]
    [MaxLength(3, ErrorMessage = ""A team has no more than three members."")]
    public ICollection<int>? MemberIds { get; set; }
}

private bool submitted;
private readonly TeamModel validationModel = new();

private readonly List<BitListBoxItem<int>> people =
[
    new() { Text = ""Ada Lovelace"", Value = 1 },
    new() { Text = ""Alan Turing"", Value = 2 },
    new() { Text = ""Barbara Liskov"", Value = 3 },
    new() { Text = ""Dennis Ritchie"", Value = 4 },
    new() { Text = ""Edsger Dijkstra"", Value = 5 },
    new() { Text = ""Grace Hopper"", Value = 6 },
    new() { Text = ""Ken Thompson"", Value = 7 },
    new() { Text = ""Margaret Hamilton"", Value = 8 }
];";

    private readonly string example13RazorCode = @"
<div style=""max-width: 20rem;"">
    <BitTransferList Label=""Team members"" Height=""10rem"" Items=""people"" DefaultValue=""@([1, 3])"" />
</div>";
    private readonly string example13CsharpCode = @"
private readonly List<BitListBoxItem<int>> people =
[
    new() { Text = ""Ada Lovelace"", Value = 1 },
    new() { Text = ""Alan Turing"", Value = 2 },
    new() { Text = ""Barbara Liskov"", Value = 3 },
    new() { Text = ""Dennis Ritchie"", Value = 4 },
    new() { Text = ""Edsger Dijkstra"", Value = 5 },
    new() { Text = ""Grace Hopper"", Value = 6 },
    new() { Text = ""Ken Thompson"", Value = 7 },
    new() { Text = ""Margaret Hamilton"", Value = 8 }
];";

    private readonly string example14RazorCode = @"
<BitTransferList Label=""Équipe"" ShowSearchBox Reorderable Items=""people"" DefaultValue=""@([1, 3])"" Strings=""frenchStrings"" EmptyText=""Aucun élément"" NoResultsText=""Aucun résultat"" />";
    private readonly string example14CsharpCode = @"
private readonly BitTransferListStrings frenchStrings = new()
{
    SourceTitle = ""Disponibles"",
    TargetTitle = ""Choisis"",
    ItemText = ""1 élément"",
    ItemsFormat = ""{0} éléments"",
    SelectedFormat = ""{0} sur {1} sélectionnés"",
    SelectAllFormat = ""Tout sélectionner dans {0}"",
    MoveFormat = ""Déplacer vers {0}"",
    MoveAllFormat = ""Tout déplacer vers {0}"",
    ItemMovedFormat = ""{0} déplacé vers {1}. {2} choisis."",
    ItemsMovedFormat = ""{0} éléments déplacés vers {1}. {2} choisis."",
    ItemReorderedFormat = ""{0} déplacé en position {1} sur {2}."",
    ItemsReorderedFormat = ""{0} éléments déplacés, le premier en position {1} sur {2}."",
    MoveToTopText = ""Déplacer au début"",
    MoveUpText = ""Monter"",
    MoveDownText = ""Descendre"",
    MoveToBottomText = ""Déplacer à la fin"",
    SearchFormat = ""Rechercher dans {0}"",
    ClearSearchText = ""Effacer la recherche"",
    SearchResultText = ""1 résultat"",
    SearchResultsFormat = ""{0} résultats"",
    SelectedHiddenFormat = ""{0} sur {1} sélectionnés, {2} masqués""
};

private readonly List<BitListBoxItem<int>> people =
[
    new() { Text = ""Ada Lovelace"", Value = 1 },
    new() { Text = ""Alan Turing"", Value = 2 },
    new() { Text = ""Barbara Liskov"", Value = 3 },
    new() { Text = ""Dennis Ritchie"", Value = 4 },
    new() { Text = ""Edsger Dijkstra"", Value = 5 },
    new() { Text = ""Grace Hopper"", Value = 6 },
    new() { Text = ""Ken Thompson"", Value = 7 },
    new() { Text = ""Margaret Hamilton"", Value = 8 }
];";

    private readonly string example15RazorCode = @"
<BitTransferList Label=""Orders to ship"" Virtualize ShowSearchBox Reorderable Items=""orders"" @bind-Value=""ordersValue"" />

<div>Chosen: @(ordersValue?.Count ?? 0)</div>";
    private readonly string example15CsharpCode = @"
private ICollection<int>? ordersValue = [3, 5_000];

private readonly List<BitListBoxItem<int>> orders =
    [.. Enumerable.Range(1, 10_000).Select(i => new BitListBoxItem<int> { Text = $""Order {i}"", Value = i })];";

    private readonly string example16RazorCode = @"
<BitParams Parameters=""transferParams"">
    <BitTransferList Label=""Reviewers"" Items=""people"" DefaultValue=""@([1, 3])"" />
    <br /><br />
    <BitTransferList Label=""Approvers"" Items=""people"" DefaultValue=""@([2])"" ShowMoveAll />
</BitParams>";
    private readonly string example16CsharpCode = @"
private readonly BitTransferListParams[] transferParams =
[
    new() { Height = ""10rem"", ShowMoveAll = false, ShowSearchBox = true }
];

private readonly List<BitListBoxItem<int>> people =
[
    new() { Text = ""Ada Lovelace"", Value = 1 },
    new() { Text = ""Alan Turing"", Value = 2 },
    new() { Text = ""Barbara Liskov"", Value = 3 },
    new() { Text = ""Dennis Ritchie"", Value = 4 },
    new() { Text = ""Edsger Dijkstra"", Value = 5 },
    new() { Text = ""Grace Hopper"", Value = 6 },
    new() { Text = ""Ken Thompson"", Value = 7 },
    new() { Text = ""Margaret Hamilton"", Value = 8 }
];";

    private readonly string example17RazorCode = @"
<style>
    .custom-class {
        padding: 1rem;
        border-radius: 0.5rem;
        border: 1px dashed gray;
    }

    .custom-count {
        font-style: italic;
    }
</style>

<BitTransferList Label=""Style"" Items=""people"" DefaultValue=""@([1, 3])"" Style=""--bit-TransferList-title-color: tomato; --bit-TransferList-list-height: 12rem;"" />
<br /><br />
<BitTransferList Label=""Class"" Items=""people"" DefaultValue=""@([1, 3])"" Class=""custom-class"" />
<br /><br />
<BitTransferList Label=""Styles & Classes""
                 Items=""people""
                 DefaultValue=""@([1, 3])""
                 Styles=""@(new() { Title = ""text-transform: uppercase;"", ListBox = new() { List = ""border-radius: 0.75rem;"" } })""
                 Classes=""@(new() { Count = ""custom-count"" })"" />";
    private readonly string example17CsharpCode = @"
private readonly List<BitListBoxItem<int>> people =
[
    new() { Text = ""Ada Lovelace"", Value = 1 },
    new() { Text = ""Alan Turing"", Value = 2 },
    new() { Text = ""Barbara Liskov"", Value = 3 },
    new() { Text = ""Dennis Ritchie"", Value = 4 },
    new() { Text = ""Edsger Dijkstra"", Value = 5 },
    new() { Text = ""Grace Hopper"", Value = 6 },
    new() { Text = ""Ken Thompson"", Value = 7 },
    new() { Text = ""Margaret Hamilton"", Value = 8 }
];";

    private readonly string example18RazorCode = @"
<div dir=""rtl"">
    <BitTransferList Dir=""BitDir.Rtl"" Label=""اعضای تیم"" ShowSearchBox Reorderable Items=""rtlPeople"" DefaultValue=""@([2])"" Strings=""rtlStrings"" />
</div>";
    private readonly string example18CsharpCode = @"
private readonly BitTransferListStrings rtlStrings = new()
{
    SourceTitle = ""موجود"",
    TargetTitle = ""انتخاب‌شده"",
    ItemText = ""۱ مورد"",
    ItemsFormat = ""{0} مورد"",
    SelectedFormat = ""{0} از {1} علامت‌خورده"",
    SelectAllFormat = ""علامت‌زدن همه در {0}"",
    MoveFormat = ""انتقال به {0}"",
    MoveAllFormat = ""انتقال همه به {0}"",
    ItemMovedFormat = ""{0} به {1} منتقل شد. {2} مورد انتخاب شده است."",
    ItemsMovedFormat = ""{0} مورد به {1} منتقل شد. {2} مورد انتخاب شده است."",
    ItemReorderedFormat = ""{0} به جایگاه {1} از {2} رفت."",
    ItemsReorderedFormat = ""{0} مورد جابه‌جا شد، اولین آن‌ها به جایگاه {1} از {2}."",
    MoveToTopText = ""انتقال به ابتدا"",
    MoveUpText = ""یک جایگاه بالاتر"",
    MoveDownText = ""یک جایگاه پایین‌تر"",
    MoveToBottomText = ""انتقال به انتها"",
    SearchFormat = ""جستجو در {0}"",
    ClearSearchText = ""پاک کردن جستجو"",
    SearchResultText = ""۱ نتیجه"",
    SearchResultsFormat = ""{0} نتیجه"",
    SelectedHiddenFormat = ""{0} از {1} علامت‌خورده، {2} پنهان""
};

private readonly List<BitListBoxItem<int>> rtlPeople =
[
    new() { Text = ""آرش"", Value = 1 },
    new() { Text = ""بهار"", Value = 2 },
    new() { Text = ""پویا"", Value = 3 },
    new() { Text = ""سارا"", Value = 4 },
    new() { Text = ""نیما"", Value = 5 }
];";
}
