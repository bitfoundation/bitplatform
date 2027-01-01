namespace Bit.BlazorUI;

// A name being typed over an item of a BitFileManager (BL-56 §7): an item renamed, or a folder just created, in the list or
// in the folder tree. What is typed is checked as it is typed; Enter or leaving the field asks the provider, Escape gives up.
internal sealed class _BitFileManagerRename
{
    public _BitFileManagerRename(BitFileManagerItem item, bool inTree)
    {
        Item = item;
        InTree = inTree;
        Text = item.Name;
    }

    public BitFileManagerItem Item { get; set; }

    // Whether the field is over the folder's node of the tree rather than its row or tile in the list.
    public bool InTree { get; }

    public string Text { get; set; }

    // What is wrong with the name typed, as the file manager sees it, or what the provider said of it.
    public string? Problem { get; set; }

    // Whether the provider is being asked, which a second Enter or the field's blur leaves alone.
    public bool Busy { get; set; }

    // Whether the field is to take the focus, with the name selected up to its extension, once it is drawn.
    public bool FocusPending { get; set; } = true;

    // Its handlers, made once, so a render hands the very same values to the field.
    public EventCallback<ChangeEventArgs> OnInput { get; set; }

    public EventCallback<KeyboardEventArgs> OnKeyDown { get; set; }

    public EventCallback<FocusEventArgs> OnBlur { get; set; }
}
