using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.Bheadless;

/// <summary>
/// Registers a global keyboard shortcut while rendered. <c>mod</c> means ⌘ on Apple
/// platforms and Ctrl elsewhere. Renders only an empty <c>&lt;template&gt;</c> the runtime
/// reads the shortcut from, and nothing while prerendering.
///
/// <code>
/// &lt;BitBhHotkey Keys="mod+k" OnTriggered="() => paletteOpen = true" /&gt;
/// &lt;BitBhHotkey Keys="shift+?" OnTriggered="ShowShortcuts" /&gt;
/// </code>
///
/// <para>Shortcuts without Ctrl / ⌘ are ignored while typing in a text field unless
/// <see cref="AllowInInputs"/> is set. Remember to document shortcuts for your users
/// and avoid overriding common browser / assistive-technology keys.</para>
/// </summary>
public sealed class BitBhHotkey : ComponentBase
{
    /// <summary>One or more comma-separated shortcuts, e.g. <c>"mod+k"</c> or <c>"mod+k, /"</c>.</summary>
    [Parameter, EditorRequired]
    public string Keys { get; set; } = string.Empty;

    /// <summary>Invoked when the shortcut is pressed.</summary>
    [Parameter]
    public EventCallback OnTriggered { get; set; }

    /// <summary>Whether the shortcut is active. Default: true.</summary>
    [Parameter]
    public bool Enabled { get; set; } = true;

    /// <summary>Also trigger while focus is in a text field.</summary>
    [Parameter]
    public bool AllowInInputs { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (Enabled is false || string.IsNullOrWhiteSpace(Keys) || IsInteractive() is false) return;

        builder.OpenElement(0, "template");
        builder.AddAttribute(1, "data-bit-bh-hotkey", Keys);
        builder.AddAttribute(2, "data-bit-bh-hotkey-inputs", AllowInInputs);
        builder.AddAttribute(3, BitBhEventHandlers.Hotkey, EventCallback.Factory.Create(this, () => OnTriggered.InvokeAsync()));
        builder.CloseElement();
    }

    /// <summary>Whether this render runs in the browser. A renderer that does not say (a test renderer) counts as one.</summary>
    private bool IsInteractive()
    {
        try
        {
            return RendererInfo.IsInteractive;
        }
        catch (Exception)
        {
            return true;
        }
    }
}
