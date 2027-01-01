using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for <see cref="BitFileManager"/> component.
/// </summary>
/// <remarks>
/// What belongs here is what the file managers of an application agree on: what they offer the user to do, the types and the
/// size of the files they take, the columns, the commands and the icons of its own, how a conflict is settled, their
/// templates, their strings and their look. The provider, the filter, the selection mode, the callbacks and everything the
/// user changes in one of them (its folder, its search, its selection, its sort, its view and its details pane) stay on
/// the file manager.
/// </remarks>
public partial class BitFileManagerParams : BitComponentBaseParams, IBitComponentParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitFileManager"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// This constant is typically used when referencing or accessing the BitFileManager value in
    /// parameterized APIs or configuration settings. Using this constant helps ensure consistency and reduces the risk
    /// of typographical errors.
    /// </remarks>
    public const string ParamName = $"{nameof(BitParams)}.{nameof(BitFileManager)}";



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitFileManagerParams))]
    public BitFileManagerParams() { }



    public string Name => ParamName;



    /// <summary>
    /// The types of file the file manager uploads, written as an input's accept attribute: extensions and media types,
    /// with a wildcard subtype (<c>.pdf, image/*</c>).
    /// </summary>
    public string? Accept { get; set; }

    /// <summary>
    /// What the file manager offers the user to do with the items: creating folders, renaming, deleting, moving and
    /// copying (by the keys, the menus and dragging), uploading and downloading.
    /// </summary>
    public BitFileManagerActions? Actions { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the file manager.
    /// </summary>
    public BitFileManagerClassStyles? Classes { get; set; }

    /// <summary>
    /// The columns of the details view, in their order: the built-in ones (<see cref="BitFileManagerColumn.Name"/>,
    /// <see cref="BitFileManagerColumn.Modified"/>, <see cref="BitFileManagerColumn.Type"/>,
    /// <see cref="BitFileManagerColumn.Size"/>) and the app's own. Keep the list in a field: columns made anew on every
    /// render are taken for new ones.
    /// </summary>
    public IEnumerable<BitFileManagerColumn>? Columns { get; set; }

    /// <summary>
    /// The app's own actions (zipping, sharing, opening in an editor), in the context menu, the toolbar, or both, for
    /// the items they are about. Keep the list in a field: commands made anew on every render are taken for new ones.
    /// </summary>
    public IEnumerable<BitFileManagerCommand>? Commands { get; set; }

    /// <summary>
    /// Whether the file manager asks before it deletes items.
    /// </summary>
    public bool? ConfirmDelete { get; set; }

    /// <summary>
    /// What to do, without asking, with an item moved or copied into a folder that already has an item of its name: put
    /// it in that one's place, keep both (the provider names the new one), skip it, or fail for it.
    /// </summary>
    public BitFileManagerConflict? ConflictBehavior { get; set; }

    /// <summary>
    /// What the details pane shows of the current item in place of its name and its properties (type, size, dates and
    /// location).
    /// </summary>
    public RenderFragment<BitFileManagerItem>? DetailsTemplate { get; set; }

    /// <summary>
    /// What the file manager shows in place of the list for a folder with no items (none the <c>Filter</c> keeps), in
    /// place of <see cref="EmptyText"/>.
    /// </summary>
    public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// What the file manager says in place of the list for a folder with no items.
    /// </summary>
    public string? EmptyText { get; set; }

    /// <summary>
    /// Writes a size, in bytes, for the Size column and the status bar.
    /// </summary>
    public Func<long, string>? FileSizeFormatter { get; set; }

    /// <summary>
    /// The icon of an item, in place of the one of its kind, in the list, the tiles, the tree and the details pane: a
    /// glyph of an icon set (<c>BitIconInfo.Bit("Contact")</c>, <c>BitIconInfo.Bi("person")</c>).
    /// </summary>
    public Func<BitFileManagerItem, BitIconInfo?>? IconSelector { get; set; }

    /// <summary>
    /// The largest file, in bytes, the file manager uploads: a larger one is turned away before it is sent.
    /// </summary>
    public long? MaxUploadSize { get; set; }

    /// <summary>
    /// What the file manager shows in place of the list when a search or a filter matched none of the items there are,
    /// in place of <see cref="NoResultsText"/>.
    /// </summary>
    public RenderFragment? NoResultsTemplate { get; set; }

    /// <summary>
    /// What the file manager says in place of the list when a search or a filter matched none of the items there are.
    /// </summary>
    public string? NoResultsText { get; set; }

    /// <summary>
    /// What the details pane shows of a PDF, given the bytes the file manager read of it.
    /// </summary>
    public RenderFragment<BitFileManagerPdfPreview>? PdfPreviewTemplate { get; set; }

    /// <summary>
    /// What the details pane shows of the current item in place of its preview.
    /// </summary>
    public RenderFragment<BitFileManagerItem>? PreviewTemplate { get; set; }

    /// <summary>
    /// Whether the folder tree is shown beside the list.
    /// </summary>
    public bool? ShowTree { get; set; }

    /// <summary>
    /// The words of the file manager, to translate or reword them.
    /// </summary>
    public BitFileManagerStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the file manager.
    /// </summary>
    public BitFileManagerClassStyles? Styles { get; set; }

    /// <summary>
    /// The type of an item, in place of the one of its kind ("Image", "PSD file"), in the Type column and the details
    /// pane, and what a sort by type compares.
    /// </summary>
    public Func<BitFileManagerItem, string?>? TypeSelector { get; set; }



    /// <summary>
    /// Updates the properties of the specified <see cref="BitFileManager"/> instance with any values that have been set on
    /// this object, if those properties have not already been set on the <see cref="BitFileManager"/> itself.
    /// </summary>
    /// <remarks>
    /// Only properties that have a value set and have not already been set on the <paramref name="bitFileManager"/> will be updated.
    /// This method does not overwrite existing values on <paramref name="bitFileManager"/>.
    /// </remarks>
    /// <param name="bitFileManager">
    /// The <see cref="BitFileManager"/> instance whose properties will be updated. Cannot be null.
    /// </param>
    public void UpdateParameters(BitFileManager bitFileManager)
    {
        if (bitFileManager is null) return;

        UpdateBaseParameters(bitFileManager);

        if (Accept.HasValue())
        {
            bitFileManager.TakeFromCascade(nameof(Accept), Accept, static f => f.Accept, static (f, v) => f.Accept = v);
        }

        if (Actions.HasValue)
        {
            bitFileManager.TakeFromCascade(nameof(Actions), Actions.Value, static f => f.Actions, static (f, v) => f.Actions = v);
        }

        if (Classes is not null)
        {
            bitFileManager.TakeFromCascade(nameof(Classes), Classes, static f => f.Classes, static (f, v) => f.Classes = v);
        }

        if (Columns is not null)
        {
            bitFileManager.TakeFromCascade(nameof(Columns), Columns, static f => f.Columns, static (f, v) => f.Columns = v);
        }

        if (Commands is not null)
        {
            bitFileManager.TakeFromCascade(nameof(Commands), Commands, static f => f.Commands, static (f, v) => f.Commands = v);
        }

        if (ConfirmDelete.HasValue)
        {
            bitFileManager.TakeFromCascade(nameof(ConfirmDelete), ConfirmDelete.Value, static f => f.ConfirmDelete, static (f, v) => f.ConfirmDelete = v);
        }

        if (ConflictBehavior.HasValue)
        {
            bitFileManager.TakeFromCascade(nameof(ConflictBehavior), ConflictBehavior.Value, static f => f.ConflictBehavior, static (f, v) => f.ConflictBehavior = v);
        }

        if (DetailsTemplate is not null)
        {
            bitFileManager.TakeFromCascade(nameof(DetailsTemplate), DetailsTemplate, static f => f.DetailsTemplate, static (f, v) => f.DetailsTemplate = v);
        }

        if (EmptyTemplate is not null)
        {
            bitFileManager.TakeFromCascade(nameof(EmptyTemplate), EmptyTemplate, static f => f.EmptyTemplate, static (f, v) => f.EmptyTemplate = v);
        }

        if (EmptyText.HasValue())
        {
            bitFileManager.TakeFromCascade(nameof(EmptyText), EmptyText, static f => f.EmptyText, static (f, v) => f.EmptyText = v);
        }

        if (FileSizeFormatter is not null)
        {
            bitFileManager.TakeFromCascade(nameof(FileSizeFormatter), FileSizeFormatter, static f => f.FileSizeFormatter, static (f, v) => f.FileSizeFormatter = v);
        }

        if (IconSelector is not null)
        {
            bitFileManager.TakeFromCascade(nameof(IconSelector), IconSelector, static f => f.IconSelector, static (f, v) => f.IconSelector = v);
        }

        if (MaxUploadSize.HasValue)
        {
            bitFileManager.TakeFromCascade(nameof(MaxUploadSize), MaxUploadSize.Value, static f => f.MaxUploadSize, static (f, v) => f.MaxUploadSize = v);
        }

        if (NoResultsTemplate is not null)
        {
            bitFileManager.TakeFromCascade(nameof(NoResultsTemplate), NoResultsTemplate, static f => f.NoResultsTemplate, static (f, v) => f.NoResultsTemplate = v);
        }

        if (NoResultsText.HasValue())
        {
            bitFileManager.TakeFromCascade(nameof(NoResultsText), NoResultsText, static f => f.NoResultsText, static (f, v) => f.NoResultsText = v);
        }

        if (PdfPreviewTemplate is not null)
        {
            bitFileManager.TakeFromCascade(nameof(PdfPreviewTemplate), PdfPreviewTemplate, static f => f.PdfPreviewTemplate, static (f, v) => f.PdfPreviewTemplate = v);
        }

        if (PreviewTemplate is not null)
        {
            bitFileManager.TakeFromCascade(nameof(PreviewTemplate), PreviewTemplate, static f => f.PreviewTemplate, static (f, v) => f.PreviewTemplate = v);
        }

        if (ShowTree.HasValue)
        {
            bitFileManager.TakeFromCascade(nameof(ShowTree), ShowTree.Value, static f => f.ShowTree, static (f, v) => f.ShowTree = v);
        }

        if (Strings is not null)
        {
            bitFileManager.TakeFromCascade(nameof(Strings), Strings, static f => f.Strings, static (f, v) => f.Strings = v);
        }

        if (Styles is not null)
        {
            bitFileManager.TakeFromCascade(nameof(Styles), Styles, static f => f.Styles, static (f, v) => f.Styles = v);
        }

        if (TypeSelector is not null)
        {
            bitFileManager.TakeFromCascade(nameof(TypeSelector), TypeSelector, static f => f.TypeSelector, static (f, v) => f.TypeSelector = v);
        }
    }
}
