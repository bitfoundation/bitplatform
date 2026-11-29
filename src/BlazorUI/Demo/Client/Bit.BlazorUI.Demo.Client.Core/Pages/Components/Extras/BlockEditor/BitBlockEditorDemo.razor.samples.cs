namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.BlockEditor;

public partial class BitBlockEditorDemo
{
    private readonly string example1RazorCode = @"
<BitBlockEditor @bind-Value=""basicDocument"" Placeholder=""Write something..."" />
<div>Blocks: @(basicDocument?.Blocks.Count ?? 0)</div>";
    private readonly string example1CsharpCode = @"
private BitBlockDocument? basicDocument;";

    private readonly string example2RazorCode = @"
<BitBlockEditor Label=""Shortcuts"" Placeholder=""Type # and a space..."" />";

    private readonly string example3RazorCode = @"
<BitBlockEditor @bind-Value=""markdownDocument"" />
<pre>@markdownDocument?.ToMarkdown()</pre>";
    private readonly string example3CsharpCode = @"
private BitBlockDocument? markdownDocument = BitBlockDocument.FromMarkdown(
    ""## Release notes\n\nThe editor reads **Markdown**, ~~HTML~~ and JSON.\n\n- Blocks\n  - nested\n- [x] Shortcuts\n- [ ] Slash menu\n\n> One block at a time.\n\n```csharp\nvar doc = BitBlockDocument.FromMarkdown(text);\n```"");";

    private readonly string example4RazorCode = @"
<BitButton OnClick=""() => commandsEditor.UndoAsync()"" Variant=""BitVariant.Outline"">Undo</BitButton>
<BitButton OnClick=""() => commandsEditor.RedoAsync()"" Variant=""BitVariant.Outline"">Redo</BitButton>
<BitButton OnClick=""@(() => commandsEditor.ExecuteCommandAsync(BitBlockEditorCommand.TurnInto, ""heading:2""))"" Variant=""BitVariant.Outline"">Heading</BitButton>
<BitButton OnClick=""@(() => commandsEditor.ExecuteCommandAsync(BitBlockEditorCommand.TurnInto, ""listItem:task""))"" Variant=""BitVariant.Outline"">Task</BitButton>
<BitButton OnClick=""@(() => commandsEditor.ExecuteCommandAsync(BitBlockEditorCommand.InsertBlock, ""divider""))"" Variant=""BitVariant.Outline"">Divider</BitButton>

<BitBlockEditor @ref=""commandsEditor"" @bind-Value=""commandsDocument"" />";
    private readonly string example4CsharpCode = @"
private BitBlockEditor commandsEditor = default!;
private BitBlockDocument? commandsDocument = BitBlockDocument.FromMarkdown(""Put the caret in a block, then press a button."");";

    private readonly string example5RazorCode = @"
<BitButton OnClick=""() => formatEditor.ExecuteCommandAsync(BitBlockEditorCommand.Bold)"" Variant=""BitVariant.Outline"">Bold</BitButton>
<BitButton OnClick=""() => formatEditor.ExecuteCommandAsync(BitBlockEditorCommand.Highlight)"" Variant=""BitVariant.Outline"">Highlight</BitButton>
<BitButton OnClick=""@(() => formatEditor.ExecuteCommandAsync(BitBlockEditorCommand.CreateLink, ""bitplatform.dev""))"" Variant=""BitVariant.Outline"">Link to bitplatform.dev</BitButton>
<BitButton OnClick=""() => formatEditor.ExecuteCommandAsync(BitBlockEditorCommand.RemoveFormat)"" Variant=""BitVariant.Outline"">Clear formatting</BitButton>

<BitBlockEditor @ref=""formatEditor"" @bind-Value=""formatDocument"" />
<pre>@formatDocument?.ToMarkdown()</pre>";
    private readonly string example5CsharpCode = @"
private BitBlockEditor formatEditor = default!;
private BitBlockDocument? formatDocument = BitBlockDocument.FromMarkdown(
    ""Select some of this text to **format** it, or type **bold** with its asterisks.\n\nA [link](https://bitplatform.dev), some `code`, ==a highlight==, ++underline++, H~2~O and x^2^."");";

    private readonly string example6RazorCode = @"
<BitBlockEditor @bind-Value=""customDocument"" BlockTypes=""customTypes"" />

@code {
    private static readonly string[] statuses = [""Todo"", ""Doing"", ""Done""];

    // An atom type of the app's own: a status the reader moves on with a click, stored as a prop. Built on first use,
    // since its view handles a click of the page's.
    private BitBlockType[]? _customTypes;
    private BitBlockType[] customTypes => _customTypes ??=
    [
        new()
        {
            Name = ""status"",
            Kind = BitBlockKind.Atom,
            SlashLabel = ""Status"",
            View = context =>
                @<div class=""status-block"">
                    <span>Status:</span>
                    <BitButton Size=""BitSize.Small""
                               Variant=""BitVariant.Outline""
                               Disabled=""context.ReadOnly""
                               OnClick=""@(() => context.UpdateAsync(context.Block.WithProp(""value"", NextStatus(context.Block.GetProp(""value"")))))"">
                        @(context.Block.GetProp(""value"") ?? ""Todo"")
                    </BitButton>
                </div>,
            ToMarkdown = (block, _) => $""**Status:** {block.GetProp(""value"") ?? ""Todo""}"",
            ToHtml = (block, _) => $""<p><b>Status:</b> {System.Net.WebUtility.HtmlEncode(block.GetProp(""value"") ?? ""Todo"")}</p>""
        }
    ];

    private static string NextStatus(string? status)
        => statuses[(Array.IndexOf(statuses, status ?? ""Todo"") + 1) % statuses.Length];
}";
    private readonly string example6CsharpCode = @"
private BitBlockDocument? customDocument = new(
[
    new BitBlock { Type = ""heading"", Text = ""Sprint board"", Props = new Dictionary<string, string> { [""level""] = ""3"" } },
    new BitBlock { Type = ""status"", Props = new Dictionary<string, string> { [""value""] = ""Doing"" } },
    new BitBlock { Type = ""paragraph"", Text = ""Click the status to move it on."" },
    new BitBlock { Type = ""poll"", Text = ""No app registered this type."" },
]);";

    private readonly string example7RazorCode = @"
<BitBlockEditor Value=""readOnlyDocument"" ReadOnly />
<BitBlockEditor Value=""readOnlyDocument"" Disabled />";
    private readonly string example7CsharpCode = @"
private readonly BitBlockDocument readOnlyDocument = BitBlockDocument.FromMarkdown(""# Read me\n\nThis document cannot be changed here.\n\n- [x] Checked\n- [ ] Not checked"");";

    private readonly string example8RazorCode = @"
<style>
    .custom-document {
        border-style: dashed;
    }

    .custom-text {
        font-style: italic;
    }
</style>

<BitBlockEditor Value=""styleDocument""
                Style=""--bit-BlockEditor-background:var(--bit-clr-bg-sec);--bit-BlockEditor-border-radius:1rem;--bit-BlockEditor-quote-border-color:var(--bit-clr-pri)"" />
<BitBlockEditor Value=""styleDocument""
                Classes=""@(new() { Document = ""custom-document"", Text = ""custom-text"" })"" />";
    private readonly string example8CsharpCode = @"
private readonly BitBlockDocument styleDocument = BitBlockDocument.FromMarkdown(""### Styled\n\n> A quote with its own bar."");";

    private readonly string example9RazorCode = @"
<div dir=""rtl"">
    <BitBlockEditor Dir=""BitDir.Rtl"" Value=""rtlDocument"" Placeholder=""چیزی بنویسید..."" />
</div>";
    private readonly string example9CsharpCode = @"
private readonly BitBlockDocument rtlDocument = BitBlockDocument.FromMarkdown(""## سلام\n\n- یک\n- دو"");";
}
