namespace Bit.BlazorUI;

/// <summary>
/// A button that opens the <see cref="BitCommandPalette"/> - optionally with a query (a mode prefix) or on a command's
/// page - and shows the palette's toggle shortcut in the platform's own symbols once the palette has detected it.
/// </summary>
public partial class BitCommandPaletteTrigger : BitComponentBase
{
    // Resolved rather than injected, so the trigger also works when the app never called AddBitBlazorUIExtrasServices.
    // Null until first used: the disposal leaves alone what was never resolved.
    private BitCommandPaletteRuntime? _runtime;



    [Inject] private IServiceProvider _services { get; set; } = default!;



    /// <summary>
    /// Replaces the button's content (icon, label and shortcut hint). Without a <see cref="Label"/> the button is named by
    /// what the content shows, followed by ", Open command palette"; content that shows only an icon sets
    /// <c>Label=""</c>, so the name does not start with the separator. The key caps of a
    /// <see cref="BitCommandPaletteShortcutHint"/> in the content are hidden from screen readers, so they are not in a name
    /// taken from the content: content that shows one sets <see cref="Label"/> to all the text it shows, caps included
    /// (<c>Label="Find Ctrl K"</c>), so the name holds them (WCAG 2.5.3, label in name).
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for the different parts of the trigger.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitCommandPaletteTriggerClassStyles? Classes { get; set; }

    /// <summary>
    /// The label. Default: "Search"; an empty one shows the icon alone. The button's accessible name starts with it. With
    /// <see cref="ChildContent"/> it is not shown, only named: set it to the text the content shows, or to an empty string
    /// for content that shows only an icon, and the button is named as the default one is.
    /// </summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>
    /// Forces the macOS key symbols on or off. Default: the platform the palette detected.
    /// </summary>
    [Parameter] public bool? MacKeys { get; set; }

    /// <summary>
    /// Opens the palette directly inside the page of the command with this id.
    /// </summary>
    [Parameter] public string? PageCommandId { get; set; }

    /// <summary>
    /// Opens the palette with this query (e.g. a mode prefix).
    /// </summary>
    [Parameter] public string? Query { get; set; }

    /// <summary>
    /// Shows the toggle shortcut of the palette. Default: true.
    /// </summary>
    [Parameter] public bool ShowShortcut { get; set; } = true;

    /// <summary>
    /// Custom CSS styles for the different parts of the trigger.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitCommandPaletteTriggerClassStyles? Styles { get; set; }



    protected override string RootElementClass => "bit-cpt";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override void OnInitialized()
    {
        Palette.PlatformDetected += OnPaletteChanged;
        Palette.ModalPaletteChanged += OnPaletteChanged;

        base.OnInitialized();
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        if (_runtime is not null)
        {
            _runtime.Service.PlatformDetected -= OnPaletteChanged;
            _runtime.Service.ModalPaletteChanged -= OnPaletteChanged;
        }

        await base.DisposeAsync(disposing);
    }



    private BitCommandPaletteRuntime Runtime => _runtime ??= BitCommandPaletteRuntime.Of(_services);

    private BitCommandPaletteService Palette => Runtime.Service;

    private bool EffectiveMacKeys => MacKeys ?? Palette.IsMac;

    // What the modal palette answers to - its ToggleShortcut and Strings parameters override the options.
    private BitCommandPaletteKeyboardShortcut? Shortcut => Palette.ModalPalette is { } palette ? palette.ToggleShortcut : Runtime.Options.ToggleShortcut;

    private BitCommandPaletteStrings S => Palette.ModalPalette?.Strings ?? Runtime.Options.Strings;

    /// <summary>
    /// The button's name starts with the text it shows - its label, then the key caps of its shortcut hint (WCAG 2.5.3,
    /// label in name) - so someone who says "click Search" reaches it, and goes on to say what it does. The component
    /// cannot read the text of content an app puts in the label's place, so unless the app names that text through
    /// <see cref="Label"/> the button has no <c>aria-label</c>: the browser names it from the content and the visually
    /// hidden string after it. An AriaLabel wins over both.
    /// </summary>
    private string? AccessibleName
    {
        get
        {
            if (AriaLabel is not null)
            {
                return AriaLabel;
            }

            if (ChildContent is not null && Label is null)
            {
                return null;
            }

            var label = (Label ?? S.Search).Trim();
            var caps = ShownKeyCaps;
            var shown = caps is null ? label : label.Length == 0 ? caps : label + " " + caps;
            var action = S.OpenPalette;
            if (shown.Length == 0 || action.Contains(shown, StringComparison.CurrentCultureIgnoreCase))
            {
                // Nothing shown to start with, or a whole name - "Search commands" for "Search" - that already holds it.
                return action;
            }

            if (caps is not null && label.Length > 0 && action.Contains(label, StringComparison.CurrentCultureIgnoreCase))
            {
                // A whole name that holds the label but not the caps after it: the caps end it, rather than the label
                // being said twice ("Search commands Ctrl K", not "Search Ctrl K, Search commands").
                return action + " " + caps;
            }

            return shown.Contains(action, StringComparison.CurrentCultureIgnoreCase) ? shown : shown + S.TriggerNameSeparator + action;
        }
    }

    /// <summary>
    /// The text the key caps of the shortcut hint show, in the order and the words they show it - "Ctrl K", "G then S" -
    /// or null when the trigger shows none. The caps are hidden from screen readers, so the name is where their text is
    /// said. A cap that shows a symbol rather than text (⌘ ⇧ ⌥ ⌃ ↩ and the arrows) is named by its key's name - "Command
    /// K" for ⌘ K - since a screen reader reads the glyph as a character name, if at all, and label in name covers the
    /// text a control shows, not its symbols.
    /// </summary>
    private string? ShownKeyCaps => ChildContent is null && ShowShortcut && Shortcut is { } shortcut
        ? string.Join($" {S.ShortcutThen ?? "then"} ", shortcut.DisplayTokens(EffectiveMacKeys).Select(chord => string.Join(" ", chord.Select(SpokenKey))))
        : null;

    /// <summary>The name of the key a symbolic key cap stands for; a cap that shows text is said as it shows.</summary>
    private static string SpokenKey(string cap) => cap switch
    {
        "⌘" => "Command",
        "⌃" => "Control",
        "⌥" => "Option",
        "⇧" => "Shift",
        "↩" => "Return",
        "⌫" => "Delete",
        "⌦" => "Forward Delete",
        "⇥" => "Tab",
        "↑" => "Up",
        "↓" => "Down",
        "←" => "Left",
        "→" => "Right",
        _ => cap,
    };

    /// <summary>Value for <c>aria-keyshortcuts</c>, which uses DOM key names (Control, Meta, Shift, Alt).</summary>
    private string? ShortcutText => Shortcut is null ? null : string.Join(" ", Shortcut.Chords.Select(AriaChord));

    private string AriaChord(BitCommandPaletteKeyChord c)
    {
        var parts = new List<string>(5);
        if (c.Mod) parts.Add(EffectiveMacKeys ? "Meta" : "Control");
        if (c.Ctrl) parts.Add("Control");
        if (c.Alt) parts.Add("Alt");
        if (c.Shift) parts.Add("Shift");
        if (c.Meta) parts.Add("Meta");
        parts.Add(c.Key.Length == 1 ? c.Key.ToUpperInvariant() : char.ToUpperInvariant(c.Key[0]) + c.Key[1..]);
        return string.Join("+", parts);
    }

    private void OnPaletteChanged() => _ = InvokeAsync(StateHasChanged);

    private Task OnClick()
    {
        if (Disabled) return Task.CompletedTask;

        return Palette.OpenAsync(Query, PageCommandId);
    }
}
