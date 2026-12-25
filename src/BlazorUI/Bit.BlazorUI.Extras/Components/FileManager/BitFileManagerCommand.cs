namespace Bit.BlazorUI;

/// <summary>
/// An action of the app's own in a <see cref="BitFileManager"/> (its <see cref="BitFileManager.Commands"/>): zipping the
/// selection, sharing it, opening a file in an editor. It is shown in the context menu, in the toolbar, or in both, for the
/// items it is about: the selection, or the item the context menu was opened on.
/// </summary>
public class BitFileManagerCommand
{
    /// <summary>
    /// The icon of the command, beside its text in the context menu and in place of it in the toolbar: a glyph of an icon
    /// set (<c>BitIconInfo.Bit("Share")</c>). Without one, the toolbar shows the text.
    /// </summary>
    public BitIconInfo? Icon { get; set; }

    /// <summary>
    /// Whether the command is shown for the given items: the selected ones, or none when nothing is selected. Without it,
    /// the command is shown whatever is selected.
    /// </summary>
    public Func<IReadOnlyList<BitFileManagerItem>, bool>? IsVisible { get; set; }

    /// <summary>
    /// What the command does with the given items: the selected ones, or the item the context menu was opened on.
    /// </summary>
    public Func<IReadOnlyList<BitFileManagerItem>, Task>? OnClick { get; set; }

    /// <summary>
    /// Whether the command is in the context menu of an item, and of the list's empty space.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    public bool ShowInContextMenu { get; set; } = true;

    /// <summary>
    /// Whether the command is in the toolbar, after the file manager's own actions.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    public bool ShowInToolbar { get; set; }

    /// <summary>
    /// The name of the command, in the context menu, and in the toolbar (as the title of its icon when it has one).
    /// </summary>
    public string? Text { get; set; }
}
