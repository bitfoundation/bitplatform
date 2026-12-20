namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Utilities.Params;

public partial class BitParamsDemo
{
    private readonly string example1RazorCode = @"
<BitParams Parameters=""basicParams"">
    <BitStack Horizontal Wrap VerticalAlign=""BitAlignment.Center"">
        <BitButton IconName=""@BitIconName.Save"">Save</BitButton>
        <BitButton IconName=""@BitIconName.Share"">Share</BitButton>
        <BitButton IconName=""@BitIconName.Delete"" Variant=""BitVariant.Text"">Delete</BitButton>
    </BitStack>
    <br />
    <BitStack Horizontal Wrap>
        <BitTag Text=""Draft"" />
        <BitTag Text=""Internal"" />
    </BitStack>
</BitParams>";
    private readonly string example1CsharpCode = @"
private readonly List<IBitComponentParams> basicParams =
[
    new BitButtonParams { Variant = BitVariant.Outline, Color = BitColor.Tertiary, Size = BitSize.Small },
    new BitTagParams { Variant = BitVariant.Fill, Color = BitColor.Tertiary, Size = BitSize.Small },
];";

    private readonly string example2RazorCode = @"
<BitToggle @bind-Value=""isCompact"" Label=""Compact"" Inline />

<BitParams Parameters=""@([new BitButtonParams { Size = isCompact ? BitSize.Small : null },
                         new BitTagParams { Size = isCompact ? BitSize.Small : null }])"">
    <BitStack Horizontal Wrap VerticalAlign=""BitAlignment.Center"">
        <BitButton>Accept</BitButton>
        <BitButton Variant=""BitVariant.Outline"">Decline</BitButton>
        <BitTag Text=""Pending"" Color=""BitColor.Warning"" />
    </BitStack>
</BitParams>";
    private readonly string example2CsharpCode = @"
private bool isCompact = true;";

    private readonly string example3RazorCode = @"
<BitParams Parameters=""outerParams"">
    <BitStack Gap=""1rem"">
        <BitStack Horizontal Wrap VerticalAlign=""BitAlignment.Center"">
            <BitText>Outer:</BitText>
            <BitButton>Edit</BitButton>
            <BitButton>Copy</BitButton>
        </BitStack>

        <BitParams Parameters=""dangerParams"">
            <BitStack Horizontal Wrap VerticalAlign=""BitAlignment.Center"">
                <BitText>Nested (Color only):</BitText>
                <BitButton>Delete</BitButton>
                <BitButton>Purge</BitButton>
            </BitStack>
        </BitParams>

        <BitParams Isolated>
            <BitStack Horizontal Wrap VerticalAlign=""BitAlignment.Center"">
                <BitText>Isolated:</BitText>
                <BitButton>Defaults</BitButton>
            </BitStack>
        </BitParams>
    </BitStack>
</BitParams>";
    private readonly string example3CsharpCode = @"
private readonly List<IBitComponentParams> outerParams =
[
    new BitButtonParams { Variant = BitVariant.Outline, Size = BitSize.Small },
];

private readonly List<IBitComponentParams> dangerParams =
[
    new BitButtonParams { Color = BitColor.Error },
];";

    private readonly string example4RazorCode = @"
<BitToggle @bind-Value=""showDeferred"" Label=""Show the section"" Inline />

<BitParams Parameters=""deferredParams"">
    @if (showDeferred)
    {
        <BitStack Gap=""1rem"">
            <BitStack Horizontal Wrap VerticalAlign=""BitAlignment.Center"">
                <BitButton>Publish</BitButton>
                <BitButton>Schedule</BitButton>
            </BitStack>
            <BitMarkdownViewer Markdown=""@(""**Release notes** take their look from a params object made only now."")"" />
        </BitStack>
    }
</BitParams>";
    private readonly string example4CsharpCode = @"
private bool showDeferred;

private readonly List<IBitComponentParams> deferredParams =
[
    new BitDeferredParams<BitButtonParams>(() => new() { Variant = BitVariant.Outline, Color = BitColor.Secondary }),
    // Named by its ParamName alone: the assembly of BitMarkdownViewerParams is needed only once a viewer renders.
    new BitDeferredParams(BitMarkdownViewerParams.ParamName, () => new BitMarkdownViewerParams
    {
        Style = ""border-inline-start: 3px solid var(--bit-clr-pri); padding-inline-start: 0.5rem""
    }),
];";
}
