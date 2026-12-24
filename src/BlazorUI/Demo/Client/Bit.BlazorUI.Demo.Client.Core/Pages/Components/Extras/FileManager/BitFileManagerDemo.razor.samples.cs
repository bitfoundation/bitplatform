namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.FileManager;

public partial class BitFileManagerDemo
{
    private const string CreateFilesCode = @"
private static readonly DateTimeOffset Day = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

private readonly BitFileManagerMemoryProvider files = CreateFiles();

private static BitFileManagerMemoryProvider CreateFiles()
{
    var files = new BitFileManagerMemoryProvider(""My files"");

    files.AddFile(""Documents/Reports/Annual report 2025.pdf"", 2_457_600, Day.AddDays(-40));
    files.AddFile(""Documents/Reports/Q1 summary.docx"", 48_200, Day.AddDays(-30));
    files.AddFile(""Documents/Reports/Q2 summary.docx"", 51_900, Day.AddDays(-20));
    files.AddFile(""Documents/Invoices/Invoice 2.pdf"", 182_000, Day.AddDays(-12));
    files.AddFile(""Documents/Invoices/Invoice 10.pdf"", 176_400, Day.AddDays(-2));
    files.AddFile(""Documents/Budget.xlsx"", 96_300, Day.AddDays(-5));
    files.AddFile(""Documents/Pitch.pptx"", 4_200_000, Day.AddDays(-8));
    files.AddFile(""Pictures/Vacation/Beach.jpg"", 3_145_728, Day.AddDays(-60));
    files.AddFile(""Pictures/Vacation/Mountains.png"", 5_242_880, Day.AddDays(-58));
    files.AddFile(""Pictures/Profile.png"", 204_800, Day.AddDays(-90));
    files.AddFile(""Music/Song.mp3"", 6_291_456, Day.AddDays(-120));
    files.AddFile(""Videos/Intro.mp4"", 52_428_800, Day.AddDays(-15));
    files.AddFile(""Projects/App/Program.cs"", 1_240, Day.AddDays(-1));
    files.AddFile(""Projects/App/App.csproj"", 640, Day.AddDays(-1));
    files.AddFile(""Projects/Archive.zip"", 10_485_760, Day.AddDays(-200));
    files.AddFile(""Notes.txt"", 2_048, Day.AddDays(-3));
    files.AddFile(""README.md"", 4_096, Day);

    return files;
}";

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
    private readonly string example10CsharpCode = CreateFilesCode + @"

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

    private readonly string example11RazorCode = @"
<div dir=""rtl"">
    <BitFileManager Provider=""files"" Dir=""BitDir.Rtl"" />
</div>";
    private readonly string example11CsharpCode = CreateFilesCode;
}
