namespace Bit.BlazorUI;

// Toolbar render pipeline. Groups are rendered in a computed order (default = the original
// order). Custom items and host-specified ordering are layered over this seam.
public partial class BitRichTextEditor
{
    private ElementReference _toolbarRef = default!;

    // The custom toolbar items that can be drawn, as ValidateCustomItems last found them: the ones of ToolbarConfig that
    // are left out are reported rather than thrown on, and the rest of the toolbar renders.
    private IReadOnlyList<BitRichTextEditorToolbarItem> _customItems = [];

    // What has been reported about the custom toolbar items, so a parameter set that keeps a bad item does not log it
    // again every time.
    private readonly HashSet<string> _reportedToolbarMisuses = new(StringComparer.Ordinal);

    /// <summary>Custom toolbar items and ordering. Null uses the default group order.</summary>
    [Parameter] public BitRichTextEditorToolbarConfig? ToolbarConfig { get; set; }

    // Stable identifiers for the built-in groups, in default display order. The ids are sourced
    // from BitRichTextEditorToolbarConfig.GroupIds so callers and this table never drift apart.
    private static readonly (string Id, BitRichTextEditorToolbar Flag)[] DefaultGroupOrder =
    [
        (BitRichTextEditorToolbarConfig.GroupIds.History, BitRichTextEditorToolbar.History),
        (BitRichTextEditorToolbarConfig.GroupIds.BlockFormat, BitRichTextEditorToolbar.BlockFormat),
        (BitRichTextEditorToolbarConfig.GroupIds.Font, BitRichTextEditorToolbar.Font),
        (BitRichTextEditorToolbarConfig.GroupIds.Inline, BitRichTextEditorToolbar.Inline),
        (BitRichTextEditorToolbarConfig.GroupIds.Color, BitRichTextEditorToolbar.Color),
        (BitRichTextEditorToolbarConfig.GroupIds.Script, BitRichTextEditorToolbar.Script),
        (BitRichTextEditorToolbarConfig.GroupIds.Lists, BitRichTextEditorToolbar.Lists),
        (BitRichTextEditorToolbarConfig.GroupIds.Indent, BitRichTextEditorToolbar.Indent),
        (BitRichTextEditorToolbarConfig.GroupIds.Blocks, BitRichTextEditorToolbar.Blocks),
        (BitRichTextEditorToolbarConfig.GroupIds.Link, BitRichTextEditorToolbar.Link),
        (BitRichTextEditorToolbarConfig.GroupIds.Media, BitRichTextEditorToolbar.Media),
        (BitRichTextEditorToolbarConfig.GroupIds.Image, BitRichTextEditorToolbar.Image),
        (BitRichTextEditorToolbarConfig.GroupIds.Table, BitRichTextEditorToolbar.Table),
        (BitRichTextEditorToolbarConfig.GroupIds.Rule, BitRichTextEditorToolbar.Rule),
        (BitRichTextEditorToolbarConfig.GroupIds.Alignment, BitRichTextEditorToolbar.Alignment),
        (BitRichTextEditorToolbarConfig.GroupIds.Direction, BitRichTextEditorToolbar.Direction),
        (BitRichTextEditorToolbarConfig.GroupIds.Emoji, BitRichTextEditorToolbar.Emoji),
        (BitRichTextEditorToolbarConfig.GroupIds.Find, BitRichTextEditorToolbar.Find),
        (BitRichTextEditorToolbarConfig.GroupIds.Source, BitRichTextEditorToolbar.Source),
        (BitRichTextEditorToolbarConfig.GroupIds.FullScreen, BitRichTextEditorToolbar.FullScreen),
        (BitRichTextEditorToolbarConfig.GroupIds.Clear, BitRichTextEditorToolbar.Clear),
        (BitRichTextEditorToolbarConfig.GroupIds.Help, BitRichTextEditorToolbar.Help),
    ];

    /// <summary>
    /// The ordered list of toolbar entry ids to render. Built-in group ids are included only
    /// when their flag is enabled; custom item ids are interleaved per ToolbarConfig.
    /// </summary>
    private IEnumerable<string> OrderedToolbarIds()
    {
        var enabledGroups = DefaultGroupOrder.Where(g => Has(g.Flag)).Select(g => g.Id).ToList();
        var customIds = _customItems.Take(50).Select(i => i.Id).ToList();

        if (ToolbarConfig?.Order is { Count: > 0 } order)
        {
            var known = new HashSet<string>(enabledGroups.Concat(customIds), StringComparer.OrdinalIgnoreCase);
            var emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // Ordered entries first (skip unknown ids).
            foreach (var id in order)
                if (known.Contains(id) && emitted.Add(id))
                    yield return id;
            // Append omitted entries in default order.
            foreach (var id in enabledGroups.Concat(customIds))
                if (emitted.Add(id))
                    yield return id;
            yield break;
        }

        foreach (var id in enabledGroups) yield return id;
        foreach (var id in customIds) yield return id;
    }

    /// <summary>
    /// Validates custom toolbar items before they are used for ordering, lookup, title, or
    /// aria-label. <c>required</c> only guarantees the members are assigned, not that they are
    /// meaningful, so an item with a null/empty/whitespace id or no accessible name is left off
    /// the toolbar - and reported once with a clear message, since a component never throws (see
    /// "A component never throws" in src/BlazorUI/CLAUDE.md) - while the rest of it renders.
    /// </summary>
    private void ValidateCustomItems()
    {
        if (ToolbarConfig?.CustomItems is not { } items)
        {
            _customItems = [];
            return;
        }

        // Track ids case-insensitively: OrderedToolbarIds() de-duplicates ids the same way and
        // RenderCustomItem() resolves by the first case-insensitive match, so a duplicate id
        // would silently hide every later item that shares it.
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var valid = new List<BitRichTextEditorToolbarItem>(items.Count);

        foreach (var item in items)
        {
            if (Rejected(item)) continue;

            valid.Add(item);
        }

        _customItems = valid;

        bool Rejected(BitRichTextEditorToolbarItem? item)
        {
            if (item is null)
                return Report("A BitRichTextEditor custom toolbar item is null.");

            if (string.IsNullOrWhiteSpace(item.Id))
                return Report("A BitRichTextEditor custom toolbar item has a blank Id.");

            if (seenIds.Add(item.Id) is false)
                return Report($"BitRichTextEditor has duplicate custom toolbar item Id '{item.Id}'.");

            // Custom ids share the namespace used by OrderedToolbarIds()/RenderGroup() to resolve
            // built-in groups; a collision with a reserved id (e.g. history, image) would shadow
            // or be shadowed by a built-in group, so it is left out.
            if (DefaultGroupOrder.Any(g => string.Equals(g.Id, item.Id, StringComparison.OrdinalIgnoreCase)))
                return Report($"BitRichTextEditor custom toolbar item Id '{item.Id}' collides with a built-in toolbar group id.");

            // RenderCustomItem() resolves the accessible name as AriaLabel ?? Label ?? Id, so a
            // label-only item is fine; only leave it out when neither AriaLabel nor Label provides a
            // meaningful name (the raw Id fallback is not a usable accessible name).
            if (string.IsNullOrWhiteSpace(item.AriaLabel) && string.IsNullOrWhiteSpace(item.Label))
                return Report($"BitRichTextEditor custom toolbar item '{item.Id}' must specify an AriaLabel or a Label.");

            // A custom item must render something visible: require either a Label or an Icon so a
            // bare item (which would otherwise fall back to showing its raw Id) is left out.
            if (item.Icon is null && string.IsNullOrWhiteSpace(item.Label))
                return Report($"BitRichTextEditor custom toolbar item '{item.Id}' must specify a Label or an Icon.");

            return false;
        }

        bool Report(string message)
        {
            if (_reportedToolbarMisuses.Add(message))
            {
                BitDiagnostics.ReportMisuse(_serviceProvider, typeof(BitRichTextEditor), $"{message} The item is left off the toolbar.");
            }

            return true;
        }
    }

    private void RenderCustomItem(RenderTreeBuilder builder, string id)
    {
        var item = _customItems.FirstOrDefault(i =>
            string.Equals(i.Id, id, StringComparison.OrdinalIgnoreCase));
        if (item is null) return;

        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", $"bit-rte-grp {Classes?.Group}");
        builder.AddAttribute(2, "style", Styles?.Group);
        // A toggle reports its state the way the built-in ones do: the pressed look and aria-pressed.
        var active = item.IsActive?.Invoke(_state);

        builder.OpenElement(3, "button");
        builder.AddAttribute(4, "type", "button");
        builder.AddAttribute(5, "class", $"bit-rte-btn {Classes?.Button}{(active is true ? " bit-rte-act" : null)}");
        builder.AddAttribute(6, "style", Styles?.Button);
        // Icon-only items may omit a visible label; fall back through Label then Id so the
        // button always exposes a usable accessible name and tooltip. Treat whitespace-only
        // AriaLabel/Label as missing (matching ValidateCustomItems) so a blank AriaLabel does
        // not produce an empty accessible name when a real Label is present.
        var accessibleName = !string.IsNullOrWhiteSpace(item.AriaLabel) ? item.AriaLabel
            : !string.IsNullOrWhiteSpace(item.Label) ? item.Label
            : item.Id;
        builder.AddAttribute(7, "title", accessibleName);
        builder.AddAttribute(8, "aria-label", accessibleName);
        builder.AddAttribute(9, "disabled", ControlsDisabled);
        builder.AddAttribute(10, "aria-disabled", ControlsDisabled ? "true" : null);
        if (active.HasValue) builder.AddAttribute(11, "aria-pressed", active.Value ? "true" : "false");
        // Like every built-in button, a press leaves the focus and the selection in the text the action works on.
        builder.AddEventPreventDefaultAttribute(12, "onmousedown", true);
        builder.AddAttribute(13, "onclick", EventCallback.Factory.Create(this, () => InvokeCustomItemAsync(item)));
        if (item.Icon is not null) builder.AddContent(14, item.Icon);
        else builder.AddContent(15, item.Label ?? item.Id);
        builder.CloseElement();
        builder.CloseElement();
    }

    private async Task InvokeCustomItemAsync(BitRichTextEditorToolbarItem item)
    {
        try
        {
            // Clear any stale banner (e.g. a previous custom-action-failed) before retrying so a
            // now-succeeding action doesn't leave the old error visible; the catch below still
            // sets the latest error if this attempt fails.
            ClearInlineError();
            await item.OnActivate(this);
        }
        catch (Exception ex)
        {
            // Keep host callback internals out of the user-facing error; log them for telemetry.
            // Use Trace (not Debug) so the failure is still recorded in Release builds.
            System.Diagnostics.Trace.TraceError($"BitRichTextEditor toolbar action '{item.Id}' failed: {ex}");
            await RaiseErrorAsync(new BitRichTextEditorError("custom-action-failed",
                string.Format(Loc("custom-action-failed", "Toolbar action '{0}' failed."), item.Id)));
        }
    }
}
