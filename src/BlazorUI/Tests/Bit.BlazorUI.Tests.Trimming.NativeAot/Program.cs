using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.BlazorUI.Tests.Trimming.NativeAot;

internal static class Program
{
    private static void Main() => new Components().Render(new RenderTreeBuilder());
}

internal sealed class Row
{
    public string Name { get; set; } = "";

    public int Age { get; set; }

    public Row? Parent { get; set; }
}

// Opening a component the way markup does keeps everything of its type a Native AOT app keeps of it, through the
// DynamicallyAccessedMembers.All of OpenComponent, so a warning that brings lands here, in the app's own code.
internal sealed class Components : ComponentBase
{
    public void Render(RenderTreeBuilder builder) => BuildRenderTree(builder);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<BitDatePicker>(0);
        builder.CloseComponent();
        builder.OpenComponent<BitTimePicker>(1);
        builder.CloseComponent();
        builder.OpenComponent<BitDropMenu>(2);
        builder.CloseComponent();
        builder.OpenComponent<BitMenuButton<Row>>(3);
        builder.CloseComponent();
        builder.OpenComponent<BitSlider>(4);
        builder.CloseComponent();
        builder.OpenComponent<BitPagination>(5);
        builder.CloseComponent();
        builder.OpenComponent<BitGridItem>(6);
        builder.CloseComponent();
        builder.OpenComponent<BitDropdown<Row, string>>(7);
        builder.CloseComponent();
        builder.OpenComponent<BitBasicList<Row>>(8);
        builder.CloseComponent();
        builder.OpenComponent<BitBasicList<int>>(9);
        builder.CloseComponent();
        builder.OpenComponent<BitCascadingValueProvider>(10);
        builder.CloseComponent();
        builder.OpenComponent<BitParams>(11);
        builder.CloseComponent();
        builder.OpenComponent<BitAppShell>(12);
        builder.CloseComponent();
        builder.OpenComponent<BitCommandPalette>(13);
        builder.CloseComponent();
        builder.OpenComponent<BitContextMenu<Row>>(14);
        builder.CloseComponent();
        builder.OpenComponent<BitDataGrid<Row>>(15);
        builder.CloseComponent();
        builder.OpenComponent<BitDataGrid<int>>(16);
        builder.CloseComponent();
        builder.OpenComponent<BitFullCalendar>(17);
        builder.CloseComponent();
        builder.OpenComponent<BitNotificationCenter>(18);
        builder.CloseComponent();
        builder.OpenComponent<BitVirtualize<Row>>(19);
        builder.CloseComponent();
        builder.OpenComponent<BitAiChat>(20);
        builder.CloseComponent();
        builder.OpenComponent<BitAiContextMeter>(21);
        builder.CloseComponent();
        builder.OpenComponent<BitAiForm>(22);
        builder.CloseComponent();
        builder.OpenComponent<BitAiPromptInput>(23);
        builder.CloseComponent();
        builder.OpenComponent<BitAiVoiceInput>(24);
        builder.CloseComponent();
    }
}
