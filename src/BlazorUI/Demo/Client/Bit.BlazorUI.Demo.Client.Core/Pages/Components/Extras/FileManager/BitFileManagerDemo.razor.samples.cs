namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.FileManager;

public partial class BitFileManagerDemo
{
    private const string CreateFilesCode = @"
private const string assets = ""/_content/Bit.BlazorUI.Demo.Client.Core"";

private static readonly DateTimeOffset Day = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

private readonly BitFileManagerMemoryProvider files = CreateFiles();

private static BitFileManagerMemoryProvider CreateFiles(BitFileManagerMemoryProvider? files = null)
{
    files ??= new BitFileManagerMemoryProvider(""My files"");

    files.AddFile(""Documents/Reports/Annual report 2025.pdf"", 2_457_600, Day.AddDays(-40), contentUrl: $""{assets}/samples/sample-pdf.pdf"");
    files.AddFile(""Documents/Reports/Q1 summary.docx"", 48_200, Day.AddDays(-30));
    files.AddFile(""Documents/Reports/Q2 summary.docx"", 51_900, Day.AddDays(-20));
    files.AddFile(""Documents/Invoices/Invoice 2.pdf"", 182_000, Day.AddDays(-12));
    files.AddFile(""Documents/Invoices/Invoice 10.pdf"", 176_400, Day.AddDays(-2));
    files.AddFile(""Documents/Budget.xlsx"", 96_300, Day.AddDays(-5));
    files.AddFile(""Documents/Pitch.pptx"", 4_200_000, Day.AddDays(-8));
    files.AddFile(""Pictures/Vacation/Beach.jpg"", 3_145_728, Day.AddDays(-60), contentUrl: $""{assets}/images/carousel/img1.jpg"", thumbnailUrl: $""{assets}/images/carousel/img1.jpg"");
    files.AddFile(""Pictures/Vacation/Mountains.jpg"", 5_242_880, Day.AddDays(-58), contentUrl: $""{assets}/images/carousel/img4.jpg"", thumbnailUrl: $""{assets}/images/carousel/img4.jpg"");
    files.AddFile(""Pictures/Forest.jpg"", 2_516_582, Day.AddDays(-45), contentUrl: $""{assets}/images/carousel/img3.jpg"", thumbnailUrl: $""{assets}/images/carousel/img3.jpg"");
    files.AddFile(""Pictures/Profile.png"", 204_800, Day.AddDays(-90), contentUrl: $""{assets}/images/persona/persona-female.png"", thumbnailUrl: $""{assets}/images/persona/persona-female.png"");
    files.AddFile(""Music/Song.mp3"", 6_291_456, Day.AddDays(-120));
    files.AddFile(""Videos/Intro.mp4"", 52_428_800, Day.AddDays(-15));
    files.AddFile(""Projects/App/Program.cs"", 0, Day.AddDays(-1), content: System.Text.Encoding.UTF8.GetBytes(ProgramCs));
    files.AddFile(""Projects/App/App.csproj"", 0, Day.AddDays(-1), content: System.Text.Encoding.UTF8.GetBytes(AppCsproj));
    files.AddFile(""Projects/Archive.zip"", 10_485_760, Day.AddDays(-200));
    files.AddFile(""Notes.txt"", 0, Day.AddDays(-3), content: System.Text.Encoding.UTF8.GetBytes(""Call the printer.\nRenew the domain before the 15th.\nBack up the photos.""));
    files.AddFile(""README.md"", 0, Day, content: System.Text.Encoding.UTF8.GetBytes(""# My files\n\nWhat is kept here, and where.""));

    return files;
}

private const string ProgramCs = ""var builder = WebApplication.CreateBuilder(args);\nvar app = builder.Build();\n\napp.MapGet(\""/\"", () => \""Hello!\"");\n\napp.Run();"";

private const string AppCsproj = ""<Project Sdk=\""Microsoft.NET.Sdk.Web\"">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n</Project>"";";

    private readonly string example1RazorCode = @"
<BitFileManager Provider=""files"" />";
    private readonly string example1CsharpCode = CreateFilesCode;

    private readonly string example2RazorCode = @"
<BitStack Horizontal Wrap Gap=""0.5rem"">
    <BitButton Variant=""BitVariant.Outline"" OnClick=""() => folderId = null"">Root</BitButton>
    <BitButton Variant=""BitVariant.Outline"" OnClick=""() => folderId = files.Find(picturesPath)?.Id"">Pictures</BitButton>
    <BitButton Variant=""BitVariant.Outline"" OnClick=""() => navigationManager.GoUpAsync()"">Up</BitButton>
    <BitButton Variant=""BitVariant.Outline"" OnClick=""() => navigationManager.RefreshAsync()"">Refresh</BitButton>
</BitStack>

<BitFileManager @ref=""navigationManager"" Provider=""files"" @bind-FolderId=""folderId"" />

<div>FolderId: @(folderId ?? ""null (the root)"")</div>";
    private readonly string example2CsharpCode = CreateFilesCode + @"

private const string picturesPath = ""Pictures"";

private BitFileManager navigationManager = default!;
private string? folderId;";

    private readonly string example3RazorCode = @"
<BitFileManager Provider=""files"" @bind-SelectedIds=""selectedIds"" />

<div>SelectedIds: @(selectedIds is { Count: > 0 } ? string.Join("", "", selectedIds) : ""none"")</div>

<BitFileManager Provider=""files"" SelectionMode=""BitSelectionMode.Single"" @bind-SelectedIds=""singleSelectedIds"" />

<div>Single: @(singleSelectedIds is { Count: > 0 } ? string.Join("", "", singleSelectedIds) : ""none"")</div>";
    private readonly string example3CsharpCode = CreateFilesCode + @"

private IReadOnlyCollection<string>? selectedIds;
private IReadOnlyCollection<string>? singleSelectedIds;";

    private readonly string example4RazorCode = @"
<BitFileManager Provider=""files"" OnOpen=""item => openedFile = item"" />

<div>Opened: @(openedFile is null ? ""nothing yet"" : $""{openedFile.Name} ({openedFile.ContentType ?? ""no content type""})"")</div>";
    private readonly string example4CsharpCode = CreateFilesCode + @"

private BitFileManagerItem? openedFile;";

    private readonly string example5RazorCode = @"
<BitFileManager Provider=""files"" @bind-Sort=""sort"" />

<div>Sort: @(sort is { } s ? $""{s.Column}{(s.Descending ? "", descending"" : """")}"" : ""null (by name)"")</div>";
    private readonly string example5CsharpCode = CreateFilesCode + @"

private BitFileManagerSort? sort;";

    private readonly string example6RazorCode = @"
<BitFileManager Provider=""files"" Filter=""IsFolderOrPicture"" />";
    private readonly string example6CsharpCode = CreateFilesCode + @"

private static bool IsFolderOrPicture(BitFileManagerItem item) =>
    item.IsFolder || item.Name.EndsWith("".png"", StringComparison.OrdinalIgnoreCase) || item.Name.EndsWith("".jpg"", StringComparison.OrdinalIgnoreCase);";

    private readonly string example7RazorCode = @"
<BitFileManager Provider=""emptyFiles"" EmptyText=""This folder is empty."" />

<BitFileManager Provider=""emptyFiles"">
    <EmptyTemplate>
        <BitStack HorizontalAlign=""BitAlignment.Center"" Gap=""0.5rem"">
            <BitIcon IconName=""@BitIconName.FabricFolder"" Size=""BitSize.Large"" />
            <BitText>Nothing here yet.</BitText>
        </BitStack>
    </EmptyTemplate>
</BitFileManager>";
    private readonly string example7CsharpCode = @"
private readonly BitFileManagerMemoryProvider emptyFiles = new(""Empty"");";

    private readonly string example8RazorCode = @"
<BitToggle @bind-Value=""failListing"" Label=""Fail the next listings"" />

<BitFileManager Provider=""slowFiles"" OnError=""e => lastError = e.Message"" />

<div>Last error: @(lastError ?? ""none"")</div>";
    private readonly string example8CsharpCode = CreateFilesCode + @"

private BitFileManagerMemoryProvider slowFiles = default!;
private bool failListing;
private string? lastError;

protected override void OnInitialized()
{
    slowFiles = CreateFiles();
    slowFiles.Latency = TimeSpan.FromMilliseconds(600);
    slowFiles.FailWith = (operation, id) => failListing && operation == BitFileManagerOperationKind.List
        ? new BitFileManagerException(BitFileManagerErrorKind.Unavailable, ""The storage is offline for maintenance."")
        : null;
}";

    private readonly string example9RazorCode = @"
<BitFileManager Provider=""largeFiles"" />";
    private readonly string example9CsharpCode = @"
private const string assets = ""/_content/Bit.BlazorUI.Demo.Client.Core"";

private static readonly DateTimeOffset Day = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

private BitFileManagerMemoryProvider largeFiles = default!;

protected override void OnInitialized()
{
    largeFiles = new BitFileManagerMemoryProvider(""Logs"");
    for (var i = 1; i <= 10_000; i++)
    {
        largeFiles.AddFile($""log-{i:00000}.txt"", 1_024 + i * 7, Day.AddMinutes(-i));
    }
}";

    private readonly string example10RazorCode = @"
<BitToggle @bind-Value=""showTree"" Label=""ShowTree"" />

<BitFileManager Provider=""files"" ShowTree=""showTree"" />";
    private readonly string example10CsharpCode = CreateFilesCode + @"

private bool showTree = true;";

    private readonly string example11RazorCode = @"
<BitFileManager Provider=""files"" @bind-View=""view"" />

<div>View: @view</div>";
    private readonly string example11CsharpCode = CreateFilesCode + @"

private BitFileManagerView view = BitFileManagerView.Tiles;";

    private readonly string example12RazorCode = @"
<BitFileManager Provider=""files"" @bind-ShowDetails=""showDetails"">
    @* BitPdfViewer ships in the Bit.BlazorUI.Extras.Pdf package. *@
    <PdfPreviewTemplate>
        <BitPdfViewer Source=""BitPdfSource.FromBytes(context.Bytes, context.Item.Name)"" ShowToolbar=""false"" />
    </PdfPreviewTemplate>
</BitFileManager>

<BitFileManager Provider=""files"" ShowDetails>
    <DetailsTemplate Context=""item"">
        <BitStack Gap=""0.25rem"">
            <BitText Typography=""BitTypography.Subtitle1"">@item.Name</BitText>
            <BitText Typography=""BitTypography.Caption1"">Id: @item.Id</BitText>
        </BitStack>
    </DetailsTemplate>
</BitFileManager>";
    private readonly string example12CsharpCode = CreateFilesCode + @"

private bool showDetails = true;";

    private readonly string example13RazorCode = @"
<BitFileManager Provider=""files"" Columns=""columns"" @bind-Sort=""columnSort"" />

<div>Sort: @(columnSort is { } s ? $""{s.Key ?? s.Column.ToString()}{(s.Descending ? "", descending"" : """")}"" : ""null (by name)"")</div>

@code {
    private readonly BitFileManagerColumn[] columns =
    [
        BitFileManagerColumn.Name,
        new()
        {
            Key = ""extension"",
            Title = ""Extension"",
            Width = ""7rem"",
            Value = item => item.IsFolder ? null : Path.GetExtension(item.Name).TrimStart('.').ToUpperInvariant(),
        },
        new()
        {
            Title = ""Sharing"",
            Width = ""7rem"",
            Template = item => @<text>@if (sharedNames.Contains(item.Name)) { <BitTag Text=""Shared"" Size=""BitSize.Small"" Variant=""BitVariant.Outline"" Color=""BitColor.Info"" /> }</text>,
        },
        BitFileManagerColumn.Size,
    ];
}";
    private readonly string example13CsharpCode = CreateFilesCode + @"

private BitFileManagerSort? columnSort;

private static readonly HashSet<string> sharedNames = [""Pictures"", ""Budget.xlsx"", ""README.md""];";

    private readonly string example14RazorCode = @"
<BitFileManager Provider=""files"" IconSelector=""IconOf"" TypeSelector=""TypeOf"" />";
    private readonly string example14CsharpCode = CreateFilesCode + @"

private static BitIconInfo? IconOf(BitFileManagerItem item) => item.Name switch
{
    ""Music"" when item.IsFolder => BitIconInfo.Bit(BitIconName.MusicInCollection),
    ""Pictures"" when item.IsFolder => BitIconInfo.Bit(BitIconName.Photo2),
    ""Videos"" when item.IsFolder => BitIconInfo.Bit(BitIconName.Video),
    _ when item.Name.EndsWith("".md"", StringComparison.OrdinalIgnoreCase) => BitIconInfo.Bit(BitIconName.MarkDownLanguage),
    _ => null
};

private static string? TypeOf(BitFileManagerItem item) =>
    item.Name.EndsWith("".md"", StringComparison.OrdinalIgnoreCase) ? ""Markdown document"" :
    item.Name.EndsWith("".csproj"", StringComparison.OrdinalIgnoreCase) ? ""C# project"" : null;";
    private readonly string example15RazorCode = @"
<BitFileManager Provider=""operationFiles"" OnOperationCompleted=""r => lastOperation = Describe(r)"" />

<div>Last operation: @(lastOperation ?? ""none"")</div>";
    private readonly string example15CsharpCode = CreateFilesCode + @"

private BitFileManagerMemoryProvider operationFiles = default!;
private string? lastOperation;

protected override void OnInitialized()
{
    operationFiles = CreateFiles();
    operationFiles.Latency = TimeSpan.FromMilliseconds(300);
}

private static string Describe(BitFileManagerOperationResult result)
{
    var text = $""{result.Operation}: {result.Done.Count} done"";
    if (result.Failed.Count > 0) text += $"", {result.Failed.Count} failed ({result.Failed[0].Message})"";
    if (result.Skipped.Count > 0) text += $"", {result.Skipped.Count} skipped"";
    if (result.Canceled.Count > 0) text += $"", {result.Canceled.Count} canceled"";
    return text;
}";

    private readonly string example16RazorCode = @"
<BitFileManager Provider=""files""
                Commands=""commands""
                ConfirmDelete=""false""
                ConflictBehavior=""BitFileManagerConflict.KeepBoth""
                OnBeforeOperation=""KeepReadme"" />

<div>@commandMessage</div>

<BitFileManager Provider=""files"" Actions=""BitFileManagerActions.Copy"" />";
    private readonly string example16CsharpCode = CreateFilesCode + @"

private string? commandMessage;

private BitFileManagerCommand[] commands = [];

protected override void OnInitialized()
{
    commands =
    [
        new()
        {
            Text = ""Share"",
            Icon = BitIconInfo.Bit(BitIconName.Share),
            ShowInToolbar = true,
            IsVisible = items => items.Count > 0,
            OnClick = items =>
            {
                commandMessage = $""Shared {string.Join("", "", items.Select(i => i.Name))}."";
                StateHasChanged();
                return Task.CompletedTask;
            }
        },
        new()
        {
            Text = ""Open in editor"",
            IsVisible = items => items is [{ IsFolder: false }],
            OnClick = items =>
            {
                commandMessage = $""Opened {items[0].Name} in the editor."";
                StateHasChanged();
                return Task.CompletedTask;
            }
        }
    ];
}

private void KeepReadme(BitFileManagerOperationEventArgs args)
{
    if (args.Operation != BitFileManagerOperationKind.Delete || args.Items.Any(i => i.Name == ""README.md"") is false) return;

    args.Cancel = true;
    commandMessage = ""README.md is kept: OnBeforeOperation called the delete off."";
}";
    private readonly string example17RazorCode = @"
<BitFileManager Provider=""transferFiles""
                Accept=""image/*, .pdf, .txt, .md""
                MaxUploadSize=""5 * 1024 * 1024""
                OnOperationCompleted=""r => lastTransfer = Describe(r)"" />

<div>Last operation: @(lastTransfer ?? ""none"")</div>";
    private readonly string example17CsharpCode = CreateFilesCode + @"

private BitFileManagerMemoryProvider transferFiles = default!;
private string? lastTransfer;

protected override void OnInitialized()
{
    transferFiles = CreateFiles();
    transferFiles.MaxFileSize = 50 * 1024 * 1024;
}

private static string Describe(BitFileManagerOperationResult result)
{
    var text = $""{result.Operation}: {result.Done.Count} done"";
    if (result.Failed.Count > 0) text += $"", {result.Failed.Count} failed ({result.Failed[0].Message})"";
    if (result.Skipped.Count > 0) text += $"", {result.Skipped.Count} skipped"";
    if (result.Canceled.Count > 0) text += $"", {result.Canceled.Count} canceled"";
    return text;
}";

    private readonly string example18RazorCode = @"
<BitFileManager Provider=""files"" @bind-SearchText=""searchText"" NoResultsText=""Nothing here matches that."" />

<div>Searched for: @(searchText ?? ""nothing"")</div>

<BitFileManager Provider=""filterFiles"" ShowTree=""false"" Style=""--bit-FileManager-height: 16rem"" />";
    private readonly string example18CsharpCode = CreateFilesCode + @"

private readonly BitFileManagerMemoryProvider filterFiles = CreateFiles(new FilterOnlyProvider(""My files""));
private string? searchText;

// The in-memory provider, taken to have no search of its own: the file manager's box filters the folder instead.
private sealed class FilterOnlyProvider(string rootName) : BitFileManagerMemoryProvider(rootName)
{
    public override BitFileManagerCapabilities Capabilities => base.Capabilities & ~BitFileManagerCapabilities.Search;
}";

    private readonly string example19RazorCode = @"
<BitParams Parameters=""managerParams"">
    <BitFileManager Provider=""files"" />
    <br />
    <BitFileManager Provider=""files"" ShowTree />
</BitParams>";
    private readonly string example19CsharpCode = CreateFilesCode + @"

private readonly BitFileManagerParams[] managerParams =
[
    new()
    {
        Columns = [BitFileManagerColumn.Name, BitFileManagerColumn.Size],
        FileSizeFormatter = size => $""{size:N0} bytes"",
        ShowTree = false,
        Style = ""--bit-FileManager-height: 18rem;"",
    }
];";

    private readonly string example20RazorCode = @"
<style>
    .custom-selected {
        color: white;
        background-color: #0f6cbd;
    }
</style>

<BitFileManager Provider=""files""
                Style=""--bit-FileManager-height: 20rem; --bit-FileManager-folder-color: #0f6cbd;""
                Classes=""@(new() { SelectedRow = ""custom-selected"" })""
                Styles=""@(new() { StatusBar = ""font-style: italic;"" })"" />

<BitFileManager Provider=""files""
                Strings=""frenchStrings""
                FileSizeFormatter=""@(size => $""{size:N0} o"")"" />";
    private readonly string example20CsharpCode = CreateFilesCode + @"

private readonly BitFileManagerStrings frenchStrings = new()
{
    Name = ""Nom"",
    Modified = ""Modifié le"",
    Type = ""Type"",
    Size = ""Taille"",
    ItemCount = ""{0} éléments"",
    OneItem = ""1 élément"",
    Selected = ""{0} sélectionné(s)"",
    SelectedWithSize = ""{0} sélectionné(s) ({1})"",
    KindFolder = ""Dossier"",
    Back = ""Précédent"",
    Forward = ""Suivant"",
    Up = ""Dossier parent"",
    Refresh = ""Actualiser"",
};";

    private readonly string example21RazorCode = @"
<div dir=""rtl"">
    <BitFileManager Provider=""files"" Dir=""BitDir.Rtl"" />
</div>";
    private readonly string example21CsharpCode = CreateFilesCode;
}
