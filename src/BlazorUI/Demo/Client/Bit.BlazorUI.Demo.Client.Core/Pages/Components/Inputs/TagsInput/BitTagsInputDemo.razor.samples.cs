namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Inputs.TagsInput;

public partial class BitTagsInputDemo
{
    private readonly string example1RazorCode = @"
<BitTagsInput Placeholder=""Type a tag and press Enter"" />

<BitTagsInput Placeholder=""Type a tag and press Enter""
              TagsPlaceholder=""add another...""
              DefaultValue=""@(new List<string> { ""blazor"" })"" />

<BitTagsInput AriaLabel=""ReadOnly"" Placeholder=""ReadOnly"" ReadOnly DefaultValue=""@(new List<string> { ""Tag 1"", ""Tag 2"" })"" />

<BitTagsInput AriaLabel=""Disabled"" Placeholder=""Disabled"" Disabled DefaultValue=""@(new List<string> { ""Tag 1"", ""Tag 2"" })"" />";

    private readonly string example2RazorCode = @"
<BitTagsInput Label=""Tags"" Required Placeholder=""Add tag..."" />

<BitTagsInput Label=""Skills""
              Placeholder=""Add a skill...""
              Description=""Press Enter after each skill. Up to 5 of them."" />

<BitTagsInput Placeholder=""Add an address..."">
    <LabelTemplate>
        <BitStack Horizontal Gap=""0.5rem"" VerticalAlign=""BitAlignment.Center"">
            <BitIcon IconName=""@BitIconName.Tag"" />
            <BitText Typography=""BitTypography.Body1"">Custom label</BitText>
        </BitStack>
    </LabelTemplate>
    <DescriptionTemplate>
        <BitStack Horizontal Gap=""0.25rem"" VerticalAlign=""BitAlignment.Center"">
            <BitIcon IconName=""@BitIconName.Info"" Style=""font-size:0.75rem;"" />
            <span>Separate the addresses with a comma or a semicolon.</span>
        </BitStack>
    </DescriptionTemplate>
</BitTagsInput>";

    private readonly string example3RazorCode = @"
<BitTagsInput Label=""Outline field, Fill tags""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"" />

<BitTagsInput Label=""Fill field, Outline tags""
              Variant=""BitVariant.Fill""
              TagVariant=""BitVariant.Outline""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"" />

<BitTagsInput Label=""Text field, Text tags""
              Variant=""BitVariant.Text""
              TagVariant=""BitVariant.Text""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"" />

<BitTagsInput Label=""NoBorder"" NoBorder DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"" />";

    private readonly string example4RazorCode = @"
<BitTagsInput Label=""Comma or semicolon""
              Separators=""@(["","", "";""])""
              Placeholder=""a, b; c""
              Description=""Try pasting: red,green;blue - or a column copied out of a spreadsheet."" />

<BitTagsInput Label=""Space separated""
              Separators=""@(["" ""])""
              Placeholder=""Type words separated by spaces"" />";

    private readonly string example5RazorCode = @"
<BitTagsInput Label=""Free text with suggestions""
              Suggestions=""frameworkSuggestions""
              Placeholder=""Start typing: bl, re, vu...""
              Description=""Type a letter or two to see the list."" />

<BitTagsInput Label=""Suggestions as the only accepted values""
              Suggestions=""frameworkSuggestions""
              RestrictToSuggestions
              Comparison=""StringComparison.OrdinalIgnoreCase""
              ShowInvalidMessage
              Placeholder=""Try 'BLAZOR'""
              Description=""Anything else is refused, and BLAZOR is stored as blazor."" />

<BitTagsInput Label=""A long catalogue, 5 offers at a time""
              Suggestions=""countrySuggestions""
              MaxSuggestions=""5""
              Placeholder=""Start typing a country...""
              Description=""Only the five best matches are ever written into the page."" />

<BitTagsInput Label=""Fetched while you type""
              Suggestions=""asyncSuggestions""
              Loading=""asyncLoading""
              DebounceTime=""300""
              OnInput=""HandleAsyncInput""
              Placeholder=""Start typing a country...""
              Description=""Nothing is fetched until the typing stops for 300ms; the spinner says so meanwhile."" />";
    private readonly string example5CsharpCode = @"
private readonly string[] frameworkSuggestions = [""blazor"", ""react"", ""vue"", ""angular"", ""svelte""];
private readonly string[] countrySuggestions = [""Argentina"", ""Australia"", ""Austria"", ""Belgium"", ""Brazil"",
                                                ""Canada"", ""Chile"", ""China"", ""Denmark"", ""Egypt"", ""Finland"",
                                                ""France"", ""Germany"", ""Greece"", ""India"", ""Indonesia"",
                                                ""Iran"", ""Ireland"", ""Italy"", ""Japan"", ""Mexico"", ""Morocco"",
                                                ""Netherlands"", ""New Zealand"", ""Norway"", ""Poland"", ""Portugal"",
                                                ""Spain"", ""Sweden"", ""Switzerland"", ""Turkey"", ""Ukraine""];

private bool asyncLoading;
private int asyncRequestId;
private string[] asyncSuggestions = [];

private async Task HandleAsyncInput(string text)
{
    // Only the answer to the last keystroke is kept: an earlier fetch coming back late
    // would otherwise replace a newer list and turn the spinner off over a newer wait.
    var id = ++asyncRequestId;

    if (string.IsNullOrEmpty(text))
    {
        asyncLoading = false;
        asyncSuggestions = [];
        return;
    }

    asyncLoading = true;
    StateHasChanged();

    await Task.Delay(500);

    if (id != asyncRequestId) return;

    asyncSuggestions = [.. countrySuggestions.Where(c => c.Contains(text, StringComparison.OrdinalIgnoreCase))];
    asyncLoading = false;
    StateHasChanged();
}";

    private readonly string example6RazorCode = @"
<BitTagsInput Label=""Up to 3 tags""
              MaxTags=""3""
              ShowCounter
              ShowInvalidMessage
              Separators=""@(["",""])""
              Placeholder=""Add up to 3 tags""
              @bind-Value=""maxTagsValue"" />

<BitTagsInput Label=""Between 3 and 10 characters""
              MinLength=""3""
              MaxLength=""10""
              ShowCounter
              ShowInvalidMessage
              Placeholder=""Add tag...""
              Description=""Typing beyond the tenth character does nothing; shorter than three is refused."" />";
    private readonly string example6CsharpCode = @"
private ICollection<string>? maxTagsValue = [""blazor""];";

    private readonly string example7RazorCode = @"
<BitTagsInput Label=""Hashtags""
              ShowInvalidMessage
              Transformer=""NormalizeHashtag""
              Separators=""@(["",""])""
              Placeholder=""#Blazor, #WEB, # dot net""
              Description=""Lower cased, stripped of a leading # and of the whitespace inside - so the second spelling is a duplicate. Add one twice to see the chip it collided with marked."" />

<BitTagsInput Label=""Email addresses""
              ShowInvalidMessage
              GetInvalidMessage=""GetEmailInvalidMessage""
              Placeholder=""name@example.com""
              Separators=""@(["","", "";"", "" ""])""
              Pattern=""@emailPattern""
              Description=""Only well formed addresses are accepted, and the refusal is worded here rather than built."" />

<BitTagsInput Label=""Known frameworks, duplicates allowed""
              Duplicates
              ShowInvalidMessage
              Validator=""ValidateFramework""
              Placeholder=""blazor, react, vue, angular""
              Description=""Only those four, and each of them as often as you like."" />";
    private readonly string example7CsharpCode = @"
private const string emailPattern = @""^[^@\s]+@[^@\s]+\.[^@\s]+$"";

private static string NormalizeHashtag(string tag)
{
    return string.Concat(tag.TrimStart('#').Where(c => char.IsWhiteSpace(c) is false)).ToLowerInvariant();
}

// null leaves the built-in sentence in place, so only the pattern is worded here.
private static string? GetEmailInvalidMessage(BitTagsInputInvalidArgs args)
{
    return args.Reason == BitTagsInputInvalidReason.Pattern
        ? $""'{args.Tag}' is not an email address.""
        : null;
}

private static bool ValidateFramework(string tag)
{
    return tag is ""blazor"" or ""react"" or ""vue"" or ""angular"";
}";

    private readonly string example8RazorCode = @"
<BitTagsInput Label=""Double click a tag to correct it""
              EditableTags
              MinLength=""3""
              ShowInvalidMessage
              Placeholder=""Add tag...""
              Description=""Correct one to a single letter: the refusal says why and hands the text back.""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"", ""web"" })""
              OnEdit=""HandleEdit"" />
@if (editMessage.HasValue())
{
    <div>@editMessage</div>
}";
    private readonly string example8CsharpCode = @"
private string? editMessage;

private void HandleEdit(BitTagsInputEditArgs args)
{
    editMessage = $""'{args.Tag}' became '{args.NewTag}'."";

    // args.Cancel = true; would leave the tag as it was,
    // and args.NewTag can be corrected on its way in.
}";

    private readonly string example9RazorCode = @"
<BitTagsInput Label=""Drag a tag, tap its handle, or move it with Alt + arrows""
              AllowReorder
              Placeholder=""Add tag...""
              Description=""Drag a chip onto another one; or tap a handle and then the tag whose place it should take; or focus one with Tab and hold Alt while pressing the arrow keys.""
              DefaultValue=""@(new List<string> { ""first"", ""second"", ""third"", ""fourth"" })""
              OnReorder=""HandleReorder"" />
@if (reorderMessage.HasValue())
{
    <div>@reorderMessage</div>
}";
    private readonly string example9CsharpCode = @"
private string? reorderMessage;

private void HandleReorder(BitTagsInputReorderArgs args)
{
    reorderMessage = $""'{args.Tag}' moved from position {args.OldIndex + 1} to {args.NewIndex + 1}."";
}";

    private readonly string example10RazorCode = @"
<BitTagsInput Label=""Three at a time""
              MaxDisplayedTags=""3""
              ShowCounter
              Placeholder=""Add tag...""
              Description=""The rest of the tags are one click away.""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"", ""web"", ""ui"", ""wasm"", ""razor"" })"" />

<BitTagsInput Label=""Custom labels""
              MaxDisplayedTags=""2""
              MoreTagsFormat=""{0} more...""
              LessTagsText=""Fold back""
              Placeholder=""Add tag...""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"", ""web"", ""ui"" })"" />";

    private readonly string example11RazorCode = @"
<BitTagsInput Label=""Clearable""
              ShowClearButton
              Placeholder=""Add a few tags, then clear them""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"", ""web"" })""
              OnClear=""HandleClear"" />
@if (clearedMessage.HasValue())
{
    <div>@clearedMessage</div>
}

<BitTagsInput Label=""Guarded by OnBeforeClear""
              ShowClearButton
              Placeholder=""Add tag...""
              Description=""Clearing is refused while there are more than two tags.""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"", ""web"" })""
              OnBeforeClear=""HandleBeforeClear"" />
@if (beforeClearMessage.HasValue())
{
    <div>@beforeClearMessage</div>
}";
    private readonly string example11CsharpCode = @"
private string? clearedMessage;
private string? beforeClearMessage;

private void HandleClear(IReadOnlyList<string> tags)
{
    clearedMessage = $""Cleared {tags.Count} tag(s)."";
}

private void HandleBeforeClear(BitTagsInputClearArgs args)
{
    if (args.Tags.Count > 2)
    {
        args.Cancel = true;
        beforeClearMessage = $""Clearing {args.Tags.Count} tags was refused. Remove a few of them first."";
    }
    else
    {
        beforeClearMessage = $""Cleared {args.Tags.Count} tag(s)."";
    }
}";

    private readonly string example12RazorCode = @"
<BitTagsInput Label=""Editors""
              EditableTags
              ShowClearButton
              Placeholder=""Add an editor...""
              Description=""ada@example.com is the owner: no dismiss button, no Delete, and the clear button leaves it behind.""
              CanRemoveTag=""@(t => t != ""ada@example.com"")""
              @bind-Value=""fixedTags"" />

<div>Tags: @(fixedTags is not null ? string.Join("", "", fixedTags) : ""null"")</div>";
    private readonly string example12CsharpCode = @"
private ICollection<string>? fixedTags = [""ada@example.com"", ""grace@example.com""];";

    private readonly string example13RazorCode = @"
<BitTagsInput Label=""Full keyboard support""
              Placeholder=""Add a few tags, then walk them with the arrow keys""
              DefaultValue=""@(new List<string> { ""one"", ""two"", ""three"" })"" />

<BitTagsInput Label=""NoAddOnBlur & NoAddOnTab & NoBackspaceRemove""
              NoAddOnBlur
              NoAddOnTab
              NoBackspaceRemove
              Placeholder=""Only Enter adds a tag here""
              DefaultValue=""@(new List<string> { ""one"", ""two"" })"" />

<BitTagsInput Label=""BackspaceEditsLastTag & ClearOnBlur""
              BackspaceEditsLastTag
              ClearOnBlur
              NoAddOnBlur
              Placeholder=""Add tag...""
              Description=""Backspace on the empty input takes the last tag back for correction; leaving the field throws away what was still being typed.""
              DefaultValue=""@(new List<string> { ""one"", ""two"" })"" />

<BitTagsInput Label=""Recipients on a phone""
              Separators=""@(["","", "";""])""
              InputMode=""BitInputMode.Email""
              EnterKeyHint=""BitEnterKeyHint.Done""
              AutoComplete=""email""
              Placeholder=""Add an address...""
              Description=""An email keyboard with a Done return key."" />";

    private readonly string example14RazorCode = @"
<BitTagsInput Label=""Announcements of your own""
              EditableTags
              AllowReorder
              ShowClearButton
              Placeholder=""Add tag...""
              AddedAnnouncementFormat=""{0} was added to the list.""
              AddedManyAnnouncementFormat=""{0} tags were added to the list.""
              RemovedAnnouncementFormat=""{0} was taken off the list.""
              ClearedAnnouncementFormat=""The list of {0} tags was emptied.""
              EditedAnnouncementFormat=""{0} is the new text of the tag.""
              MovedAnnouncementFormat=""{0} is now number {1} out of {2}.""
              InvalidAnnouncementFormat=""{0} was refused.""
              MinLength=""3""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"" />

<BitTagsInput Label=""Names of your own""
              EditableTags
              ShowClearButton
              Placeholder=""Add tag...""
              TagsAriaLabel=""Selected skills""
              TagAriaDescription=""Press Enter to rename this skill, or Delete to drop it.""
              DismissAriaLabelFormat=""Drop {0}""
              DismissTitle=""Drop""
              EditAriaLabelFormat=""Rename {0}""
              ClearButtonAriaLabel=""Drop every skill""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"" />";

    private readonly string example15RazorCode = @"
<BitTagsInput Label=""Recipients""
              Prefix=""To:""
              Separators=""@(["","", "";""])""
              Placeholder=""Add an address...""
              DefaultValue=""@(new List<string> { ""ada@example.com"" })"" />

<BitTagsInput Label=""Lengths in centimetres""
              Suffix=""cm""
              Pattern=""^[0-9]+$""
              Placeholder=""Add a number...""
              DefaultValue=""@(new List<string> { ""12"", ""34"" })"" />

<BitTagsInput Label=""Templates""
              ShowClearButton
              Placeholder=""Add tag...""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"">
    <PrefixTemplate>
        <BitIcon IconName=""@BitIconName.Tag"" />
    </PrefixTemplate>
    <SuffixTemplate>
        <BitIcon IconName=""@BitIconName.Filter"" />
    </SuffixTemplate>
</BitTagsInput>";

    private readonly string example16RazorCode = @"
<BitTagsInput Label=""TagTemplate"" Placeholder=""Add tag..."" DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"">
    <TagTemplate Context=""tag"">
        <BitIcon IconName=""@BitIconName.Tag"" Style=""font-size: 0.75rem;"" />
        <span style=""font-weight: 600;"">@tag</span>
    </TagTemplate>
</BitTagsInput>

<BitTagsInput Label=""A template drawing something else, named by GetTagName""
              Placeholder=""Add an address...""
              Description=""The chips read as people; the value keeps the addresses, and so does the form.""
              GetTagName=""GetPersonName""
              DefaultValue=""@(new List<string> { ""ada@example.com"", ""grace@example.com"" })"">
    <TagTemplate Context=""tag"">
        <span>@GetPersonName(tag)</span>
    </TagTemplate>
</BitTagsInput>

<BitTagsInput Label=""Recipients""
              Separators=""@(["","", "";"", "" ""])""
              Placeholder=""Add an address...""
              Description=""An address that is not well formed is drawn in red.""
              GetTagStyle=""GetRecipientStyle""
              DefaultValue=""@(new List<string> { ""ada@example.com"", ""not-an-address"" })"" />

<BitTagsInput Label=""Priorities""
              Placeholder=""Add: low, medium or high...""
              Description=""Each level carries a color of its own.""
              GetTagClass=""GetPriorityClass""
              DefaultValue=""@(new List<string> { ""low"", ""medium"", ""high"" })"" />";
    private readonly string example16CsharpCode = @"
private const string emailPattern = @""^[^@\s]+@[^@\s]+\.[^@\s]+$"";

private static string? GetRecipientStyle(string tag)
{
    return Regex.IsMatch(tag, emailPattern) ? null : ""background: #fde7e9; color: #a4262c; border-color: #a4262c;"";
}

private static string? GetPriorityClass(string tag) => tag.ToLowerInvariant() switch
{
    ""high"" => ""priority-high"",
    ""medium"" => ""priority-medium"",
    ""low"" => ""priority-low"",
    _ => null
};

// A template draws the person rather than the address, so the chip is named the same way -
// otherwise it is announced by neither the markup nor the value behind it.
private static string GetPersonName(string tag) => tag switch
{
    ""ada@example.com"" => ""Ada Lovelace"",
    ""grace@example.com"" => ""Grace Hopper"",
    _ => tag
};";

    private readonly string example17RazorCode = @"
<BitTagsInput Label=""Two-way bound"" Placeholder=""Add tag..."" @bind-Value=""boundTags"" />
<div>Tags: @(boundTags is not null ? string.Join("", "", boundTags) : ""null"")</div>

<BitTagsInput Label=""Left out"" Placeholder=""Add one of the tags above...""
              Description=""Tags to leave out.""
              ErrorMessage=""@ExcludedTagsError""
              @bind-Value=""excludedTags"" />

<BitTagsInput Label=""Uncontrolled (DefaultValue + OnChange)""
              Placeholder=""Add tag...""
              DefaultValue=""@(new List<string> { ""blazor"" })""
              OnChange=""v => changedTags = v"" />
<div>Tags: @(changedTags is not null ? string.Join("", "", changedTags) : ""null"")</div>

<EditForm Model=""validationModel"" OnValidSubmit=""HandleValidSubmit"">
    <DataAnnotationsValidator />
    <BitTagsInput Label=""Tags""
                  Name=""tags""
                  Required
                  CancelConfirmKeysOnEmpty
                  Placeholder=""Add at least one tag, then press Enter on the empty input""
                  Description=""Used to find the article later.""
                  ShowValidationMessage
                  @bind-Value=""validationModel.Tags"" />

    <BitButton ButtonType=""BitButtonType.Submit"">Submit</BitButton>

    <div>Form submitted: @formSubmitted</div>
</EditForm>";
    private readonly string example17CsharpCode = @"
public class ValidationTagsInputModel
{
    [Required(ErrorMessage = ""At least one tag is required."")]
    public ICollection<string>? Tags { get; set; }
}

private ICollection<string>? boundTags;
private ICollection<string>? changedTags;
private ICollection<string>? excludedTags;

private string? ExcludedTagsError
    => boundTags?.FirstOrDefault(tag => excludedTags?.Contains(tag) is true) is { } tag
        ? $""\""{tag}\"" is both added and left out.""
        : null;

private bool formSubmitted;
private readonly ValidationTagsInputModel validationModel = new();

private void HandleValidSubmit() => formSubmitted = true;";

    private readonly string example18RazorCode = @"
<BitTagsInput Label=""Try adding 'block', or 'me' to see the tag corrected on its way in""
              Placeholder=""Type 'block' to see OnBeforeAdd cancel the add""
              DefaultValue=""@(new List<string> { ""blazor"" })""
              OnBeforeAdd=""HandleBeforeAdd""
              OnBeforeRemove=""HandleBeforeRemove""
              OnAdd=""HandleAdd""
              OnRemove=""HandleRemove""
              OnInvalid=""HandleInvalid""
              OnTagClick=""HandleTagClick""
              OnInput=""text => typedText = text"" />

<div>Typing: @typedText</div>
<div>Last event: @eventsLog</div>";
    private readonly string example18CsharpCode = @"
private string? typedText;
private string? eventsLog;

private void HandleBeforeAdd(BitTagsInputBeforeArgs args)
{
    if (args.Tag.Equals(""block"", StringComparison.OrdinalIgnoreCase))
    {
        args.Cancel = true;
        eventsLog = $""Adding '{args.Tag}' was cancelled by OnBeforeAdd."";
        return;
    }

    // An alias the server knows the real spelling of: what the handler leaves in
    // args.Tag is what the list is given.
    if (args.Tag.Equals(""me"", StringComparison.OrdinalIgnoreCase))
    {
        args.Tag = ""ada@example.com"";
        eventsLog = ""OnBeforeAdd resolved 'me' to ada@example.com."";
    }
}

private void HandleBeforeRemove(BitTagsInputBeforeArgs args)
{
    eventsLog = $""Removing '{args.Tag}'..."";
}

private void HandleAdd(IReadOnlyList<string> tags)
{
    eventsLog = $""Added: {string.Join("", "", tags)}"";
}

private void HandleRemove(string tag)
{
    eventsLog = $""Removed: {tag}"";
}

private void HandleInvalid(BitTagsInputInvalidArgs args)
{
    eventsLog = $""Rejected '{args.Tag}' ({args.Reason})"";
}

private void HandleTagClick(string tag)
{
    eventsLog = $""Clicked: {tag}"";
}";

    private readonly string example19RazorCode = @"
<BitTagsInput @ref=""apiTagsInput""
              Label=""Driven from the outside""
              MaxTags=""6""
              EditableTags
              Placeholder=""Add tag...""
              DefaultValue=""@(new List<string> { ""blazor"" })"" />

<BitStack Horizontal Wrap Gap=""0.5rem"">
    <BitButton OnClick=""ApiAddTag"">Add ""dotnet""</BitButton>
    <BitButton OnClick=""ApiAddTags"">Add ""web"" & ""ui""</BitButton>
    <BitButton OnClick=""ApiRemoveTag"">Remove ""dotnet""</BitButton>
    <BitButton OnClick=""ApiRemoveFirst"">Remove first</BitButton>
    <BitButton OnClick=""ApiMoveFirstToEnd"">Move first to the end</BitButton>
    <BitButton OnClick=""ApiEditFirst"">Edit first</BitButton>
    <BitButton OnClick=""ApiSetInputText"">Type ""razor"" into the input</BitButton>
    <BitButton OnClick=""ApiClear"">Clear</BitButton>
    <BitButton OnClick=""ApiFocus"">Focus</BitButton>
</BitStack>";
    private readonly string example19CsharpCode = @"
private BitTagsInput apiTagsInput = default!;

private Task ApiAddTag() => apiTagsInput.AddTagAsync(""dotnet"");

private Task ApiAddTags() => apiTagsInput.AddTagsAsync([""web"", ""ui""]);

private Task ApiRemoveTag() => apiTagsInput.RemoveTagAsync(""dotnet"");

private Task ApiRemoveFirst() => apiTagsInput.RemoveTagAtAsync(0);

private Task ApiMoveFirstToEnd() => apiTagsInput.MoveTagAsync(0, (apiTagsInput.Value?.Count ?? 1) - 1);

private Task ApiEditFirst() => apiTagsInput.EditTagAsync(0);

private Task ApiSetInputText() => apiTagsInput.SetInputTextAsync(""razor"");

private Task ApiClear() => apiTagsInput.Clear();

private async Task ApiFocus() => await apiTagsInput.FocusAsync();";

    private readonly string example20RazorCode = @"
<BitParams Parameters=""@tagsInputParams"">
    <BitTagsInput Label=""Takes its size, variant, color, separator and transformer from the cascade"" />

    <BitTagsInput Label=""So does this one, without repeating any of it""
                  DefaultValue=""@(new List<string> { ""blazor"" })"" />

    <BitTagsInput Label=""Its own Color, the cascaded rest""
                  Color=""BitColor.Success""
                  DefaultValue=""@(new List<string> { ""dotnet"" })"" />
</BitParams>

<BitTagsInput Label=""Outside the cascade, and back to the defaults"" Placeholder=""Add tag..."" />";
    private readonly string example20CsharpCode = @"
private readonly List<IBitComponentParams> tagsInputParams =
[
    new BitTagsInputParams
    {
        Size = BitSize.Small,
        Variant = BitVariant.Fill,
        TagVariant = BitVariant.Outline,
        Color = BitColor.Info,
        Separators = ["",""],
        ShowClearButton = true,
        Placeholder = ""Add tag..."",
        Transformer = t => t.ToLowerInvariant()
    }
];";

    private readonly string example21RazorCode = @"
<BitTagsInput Label=""Primary"" Color=""BitColor.Primary"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""Secondary"" Color=""BitColor.Secondary"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""Tertiary"" Color=""BitColor.Tertiary"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""Info"" Color=""BitColor.Info"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""Success"" Color=""BitColor.Success"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""Warning"" Color=""BitColor.Warning"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""SevereWarning"" Color=""BitColor.SevereWarning"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""Error"" Color=""BitColor.Error"" DefaultValue=""@(new List<string> { ""tag"" })"" />

<BitTagsInput Label=""PrimaryBackground"" Color=""BitColor.PrimaryBackground"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""SecondaryBackground"" Color=""BitColor.SecondaryBackground"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""TertiaryBackground"" Color=""BitColor.TertiaryBackground"" DefaultValue=""@(new List<string> { ""tag"" })"" />

<BitTagsInput Label=""PrimaryForeground"" Color=""BitColor.PrimaryForeground"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""SecondaryForeground"" Color=""BitColor.SecondaryForeground"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""TertiaryForeground"" Color=""BitColor.TertiaryForeground"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""PrimaryBorder"" Color=""BitColor.PrimaryBorder"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""SecondaryBorder"" Color=""BitColor.SecondaryBorder"" DefaultValue=""@(new List<string> { ""tag"" })"" />
<BitTagsInput Label=""TertiaryBorder"" Color=""BitColor.TertiaryBorder"" DefaultValue=""@(new List<string> { ""tag"" })"" />";

    private readonly string example22RazorCode = @"
<BitTagsInput Label=""Built-in icon names""
              ShowClearButton
              DismissIconName=""@BitIconName.ChromeClose""
              ClearButtonIconName=""@BitIconName.Delete""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"" />

<link rel=""stylesheet"" href=""https://cdnjs.cloudflare.com/ajax/libs/font-awesome/7.0.1/css/all.min.css"" />
<BitTagsInput Label=""FontAwesome""
              ShowClearButton
              DismissIcon=""@BitIconInfo.Fa(""solid xmark"")""
              ClearButtonIcon=""@BitIconInfo.Fa(""solid trash"")""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"" />

<link rel=""stylesheet"" href=""https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/bootstrap-icons.min.css"" />
<BitTagsInput Label=""Bootstrap Icons""
              ShowClearButton
              DismissIcon=""@BitIconInfo.Bi(""x-lg"")""
              ClearButtonIcon=""@BitIconInfo.Bi(""trash"")""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"" />";

    private readonly string example23RazorCode = @"
<BitTagsInput Label=""Small"" Size=""BitSize.Small"" ShowClearButton DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"" />
<BitTagsInput Label=""Medium"" Size=""BitSize.Medium"" ShowClearButton DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"" />
<BitTagsInput Label=""Large"" Size=""BitSize.Large"" ShowClearButton DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })"" />";

    private readonly string example24RazorCode = @"
<style>
    .custom-class {
        border-radius: 1rem;
        padding-inline: 0.5rem;
        border: 1px solid #1e90ff;
        box-shadow: #1e90ff 0 0 1rem;
    }

    .custom-root {
        padding: 0.5rem;
        border-radius: 0.5rem;
        background-color: #f5f0ff;
    }

    .custom-label {
        color: #8a2be2;
        font-weight: bold;
    }

    .custom-description {
        color: #8a2be2;
    }

    .custom-container {
        border-color: #8a2be2;
        background-color: transparent;
    }

    .custom-tag {
        color: #fff;
        border-radius: 1rem;
        border-color: #8a2be2;
        background-color: #8a2be2;
    }

    .custom-dismiss {
        color: #fff;
    }

    .custom-dismiss:hover {
        color: #ffd700;
    }

    .custom-input {
        color: #8a2be2;
    }

    .custom-clear {
        color: #8a2be2;
    }
</style>


<BitTagsInput AriaLabel=""Styled tags"" Style=""box-shadow: aqua 0 0 0.5rem;"" DefaultValue=""@(new List<string> { ""blazor"" })"" />
<BitTagsInput AriaLabel=""Classed tags"" Class=""custom-class"" DefaultValue=""@(new List<string> { ""blazor"" })"" />

<BitTagsInput Label=""Styles""
              ShowClearButton
              Description=""Every part of the component has a slot of its own.""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })""
              Styles=""@(new() { Label = ""color: blueviolet; letter-spacing: 0.1rem;"",
                                Description = ""color: blueviolet;"",
                                InputContainer = ""border-color: blueviolet;"",
                                Tag = ""background: blueviolet; color: white; border-radius: 1rem;"",
                                FocusedTag = ""background: darkviolet;"",
                                Input = ""color: blueviolet;"",
                                ClearButton = ""color: blueviolet;"" })"" />

<BitTagsInput Label=""Classes""
              ShowClearButton
              Description=""Every part of the component has a slot of its own.""
              DefaultValue=""@(new List<string> { ""blazor"", ""dotnet"" })""
              Classes=""@(new() { Root = ""custom-root"",
                                 Label = ""custom-label"",
                                 Description = ""custom-description"",
                                 InputContainer = ""custom-container"",
                                 Tag = ""custom-tag"",
                                 DismissButton = ""custom-dismiss"",
                                 Input = ""custom-input"",
                                 ClearButton = ""custom-clear"" })"" />


@* CSS variables *@

<BitTagsInput Label=""Pill chips that never outgrow a third of the field""
              ShowClearButton
              DefaultValue=""@(new List<string> { ""blazor"", ""a-very-long-tag-that-does-not-fit"", ""dotnet"" })""
              Style=""--bit-TagsInput-tag-radius: 999px; --bit-TagsInput-tag-max-width: 33%;"" />

<BitTagsInput Label=""Chips painted apart from the field""
              DefaultValue=""@(new List<string> { ""design"", ""system"" })""
              Style=""--bit-TagsInput-radius: 1rem;
                     --bit-TagsInput-background: var(--bit-clr-bg-sec);
                     --bit-TagsInput-border-color: transparent;
                     --bit-TagsInput-tag-background: var(--bit-clr-bg-pri);
                     --bit-TagsInput-tag-color: var(--bit-clr-fg-pri);
                     --bit-TagsInput-tag-border-color: var(--bit-clr-brd-pri);
                     --bit-TagsInput-tag-focus-color: var(--bit-clr-pri);"" />

<BitTagsInput Label=""A roomier field""
              DefaultValue=""@(new List<string> { ""blazor"" })""
              Style=""--bit-TagsInput-min-height: 4rem; --bit-TagsInput-padding: 0.75rem; --bit-TagsInput-gap: 0.75rem;"" />


@* Set once on an ancestor, inherited by every field inside it *@

<div style=""--bit-TagsInput-tag-radius: 999px;
            --bit-TagsInput-label-color: var(--bit-clr-pri);
            --bit-TagsInput-focus-color: var(--bit-clr-suc);"">
    <BitTagsInput Label=""Tags"" DefaultValue=""@(new List<string> { ""blazor"" })"" />
    <BitTagsInput Label=""Skills"" DefaultValue=""@(new List<string> { ""dotnet"" })"" />
</div>";

    private readonly string example25RazorCode = @"
<BitTagsInput Dir=""BitDir.Rtl""
              Label=""برچسب‌ها""
              Placeholder=""برچسب جدید...""
              Description=""با کلید Enter برچسب را ثبت کنید.""
              DefaultValue=""@(new List<string> { ""بلیزر"", ""دات‌نت"" })"" />

<BitTagsInput Dir=""BitDir.Rtl""
              Label=""با دکمه پاک کردن""
              ShowClearButton
              Separators=""@([""،""])""
              Placeholder=""برچسب‌ها را با ویرگول جدا کنید""
              DefaultValue=""@(new List<string> { ""بلیزر"", ""دات‌نت"" })"" />";
}
