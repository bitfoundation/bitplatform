using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.Bheadless;

/// <summary>
/// Registers a global keyboard shortcut while rendered. <c>mod</c> means ⌘ on Apple
/// platforms and Ctrl elsewhere. Renders an empty, never shown
/// <c>&lt;template hidden data-bit-bh-hotkey&gt;</c> (in interactive renders only): it takes a place among its
/// siblings (<c>:first-child</c>, <c>+</c> / <c>~</c>), while the <c>hidden</c> keeps it out of utilities that skip
/// hidden children, such as Tailwind's <c>space-y-*</c> / <c>divide-*</c>.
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
/// <remarks>
/// The JS runtime listens for the shortcuts of every marker on the page from startup, so a
/// shortcut works from the render that shows it: nothing has to be registered over interop first.
/// </remarks>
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
        // A static render has no one to tell: its marker would only swallow the keys.
        if (Enabled is false || string.IsNullOrWhiteSpace(Keys) || IsInteractive() is false) return;

        builder.OpenElement(0, "template");
        builder.AddAttribute(1, "hidden", true);
        builder.AddAttribute(2, "data-bit-bh-hotkey", Keys);
        builder.AddAttribute(3, "data-bit-bh-hotkey-inputs", AllowInInputs);
        builder.AddAttribute(4, BitBhEventHandlers.Hotkey, EventCallback.Factory.Create(this, OnHotkey));
        builder.CloseElement();
    }

    /// <summary>
    /// Invoked when the JS runtime reports one of the shortcuts pressed, as the marker's DOM event handler: an
    /// exception of <see cref="OnTriggered"/> is reported like any event handler's.
    /// </summary>
    public Task OnHotkey() => OnTriggered.InvokeAsync();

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
