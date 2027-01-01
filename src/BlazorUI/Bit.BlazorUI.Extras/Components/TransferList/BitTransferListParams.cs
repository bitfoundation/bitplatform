using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for <see cref="BitTransferList{TItem, TValue}"/> component.
/// </summary>
/// <remarks>
/// It carries the parameters that say nothing about the item and value types or about what a single transfer list holds, so one
/// object fits every transfer list under it: its buttons, its search boxes, its height, how it draws long lists, its strings
/// and its look, with the read-only and required states every input carries. The items, the value, the label, the titles
/// and the footers of the lists, what is wrong with the value and the callbacks stay on the transfer list.
/// </remarks>
public partial class BitTransferListParams : BitComponentBaseParams, IBitComponentParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitTransferList{TItem, TValue}"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// This constant is typically used when referencing or accessing the BitTransferList value in
    /// parameterized APIs or configuration settings. Using this constant helps ensure consistency and reduces the risk
    /// of typographical errors.
    /// <br />
    /// The name is the bare name of the component, so a single cascade reaches every transfer list whatever it is generic over.
    /// </remarks>
    public const string ParamName = $"{nameof(BitParams)}.BitTransferList";



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitTransferListParams))]
    public BitTransferListParams() { }



    public string Name => ParamName;



    /// <summary>
    /// Custom CSS classes for the different parts of the transfer list.
    /// </summary>
    public BitTransferListClassStyles? Classes { get; set; }

    /// <summary>
    /// The content a list shows when it has no item, instead of <see cref="EmptyText"/>.
    /// </summary>
    public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// The text a list shows when it has no item.
    /// </summary>
    public string? EmptyText { get; set; }

    /// <summary>
    /// The height (any CSS length) of the two lists, past which they scroll.
    /// </summary>
    public string? Height { get; set; }

    /// <summary>
    /// The height of an item in pixels, which <see cref="Virtualize"/> reserves for the ones it leaves out.
    /// </summary>
    public float? ItemSize { get; set; }

    /// <summary>
    /// The content a list shows when a search matched none of its items, instead of <see cref="NoResultsText"/>.
    /// </summary>
    public RenderFragment? NoResultsTemplate { get; set; }

    /// <summary>
    /// The text a list shows when a search matched none of its items.
    /// </summary>
    public string? NoResultsText { get; set; }

    /// <summary>
    /// Leaves out the check box in the header of each list that selects all of its items.
    /// </summary>
    public bool? NoSelectAll { get; set; }

    /// <summary>
    /// How many items <see cref="Virtualize"/> draws beyond each end of the ones in view.
    /// </summary>
    public int? OverscanCount { get; set; }

    /// <summary>
    /// Makes the transfer list read-only.
    /// </summary>
    public bool? ReadOnly { get; set; }

    /// <summary>
    /// Lets the user order the chosen items, with buttons beside their list and Alt with the up and down arrows in it.
    /// </summary>
    public bool? Reorderable { get; set; }

    /// <summary>
    /// Makes the transfer list required.
    /// </summary>
    public bool? Required { get; set; }

    /// <summary>
    /// Shows the buttons that move every item of a list at once.
    /// </summary>
    public bool? ShowMoveAll { get; set; }

    /// <summary>
    /// Shows a search box over each list, which leaves only the items that match in it.
    /// </summary>
    public bool? ShowSearchBox { get; set; }

    /// <summary>
    /// Shows the validation messages of the cascading EditContext for the transfer list under it, where
    /// <c>ErrorMessage</c> goes, while there is no ErrorMessage of the app's own.
    /// </summary>
    public bool? ShowValidationMessage { get; set; }

    /// <summary>
    /// The words of the transfer list, to translate or reword them.
    /// </summary>
    public BitTransferListStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for the different parts of the transfer list.
    /// </summary>
    public BitTransferListClassStyles? Styles { get; set; }

    /// <summary>
    /// Draws only the items in view, for lists of thousands.
    /// </summary>
    public bool? Virtualize { get; set; }



    /// <summary>
    /// Updates the properties of the specified <see cref="BitTransferList{TItem, TValue}"/> instance with any values that have been set on
    /// this object, if those properties have not already been set on the <see cref="BitTransferList{TItem, TValue}"/> itself.
    /// </summary>
    /// <remarks>
    /// Only properties that have a value set and have not already been set on the <paramref name="bitTransferList"/> will be updated.
    /// This method does not overwrite existing values on <paramref name="bitTransferList"/>.
    /// </remarks>
    /// <param name="bitTransferList">
    /// The <see cref="BitTransferList{TItem, TValue}"/> instance whose properties will be updated. Cannot be null.
    /// </param>
    public void UpdateParameters<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem, TValue>(BitTransferList<TItem, TValue> bitTransferList) where TItem : class
    {
        if (bitTransferList is null) return;

        UpdateBaseParameters(bitTransferList);

        if (Classes is not null)
        {
            bitTransferList.TakeFromCascade(nameof(Classes), Classes, static t => t.Classes, static (t, v) => t.Classes = v);
        }

        if (EmptyTemplate is not null)
        {
            bitTransferList.TakeFromCascade(nameof(EmptyTemplate), EmptyTemplate, static t => t.EmptyTemplate, static (t, v) => t.EmptyTemplate = v);
        }

        if (EmptyText.HasValue())
        {
            bitTransferList.TakeFromCascade(nameof(EmptyText), EmptyText, static t => t.EmptyText, static (t, v) => t.EmptyText = v);
        }

        if (Height.HasValue())
        {
            bitTransferList.TakeFromCascade(nameof(Height), Height, static t => t.Height, static (t, v) => t.Height = v);
        }

        if (ItemSize.HasValue)
        {
            bitTransferList.TakeFromCascade(nameof(ItemSize), ItemSize.Value, static t => t.ItemSize, static (t, v) => t.ItemSize = v);
        }

        if (NoResultsTemplate is not null)
        {
            bitTransferList.TakeFromCascade(nameof(NoResultsTemplate), NoResultsTemplate, static t => t.NoResultsTemplate, static (t, v) => t.NoResultsTemplate = v);
        }

        if (NoResultsText.HasValue())
        {
            bitTransferList.TakeFromCascade(nameof(NoResultsText), NoResultsText, static t => t.NoResultsText, static (t, v) => t.NoResultsText = v);
        }

        if (NoSelectAll.HasValue)
        {
            bitTransferList.TakeFromCascade(nameof(NoSelectAll), NoSelectAll.Value, static t => t.NoSelectAll, static (t, v) => t.NoSelectAll = v);
        }

        if (OverscanCount.HasValue)
        {
            bitTransferList.TakeFromCascade(nameof(OverscanCount), OverscanCount.Value, static t => t.OverscanCount, static (t, v) => t.OverscanCount = v);
        }

        if (ReadOnly.HasValue)
        {
            bitTransferList.TakeFromCascade(nameof(ReadOnly), ReadOnly.Value, static t => t.ReadOnly, static (t, v) => t.ReadOnly = v);
        }

        if (Reorderable.HasValue)
        {
            bitTransferList.TakeFromCascade(nameof(Reorderable), Reorderable.Value, static t => t.Reorderable, static (t, v) => t.Reorderable = v);
        }

        if (Required.HasValue)
        {
            bitTransferList.TakeFromCascade(nameof(Required), Required.Value, static t => t.Required, static (t, v) => t.Required = v);
        }

        if (ShowMoveAll.HasValue)
        {
            bitTransferList.TakeFromCascade(nameof(ShowMoveAll), ShowMoveAll.Value, static t => t.ShowMoveAll, static (t, v) => t.ShowMoveAll = v);
        }

        if (ShowSearchBox.HasValue)
        {
            bitTransferList.TakeFromCascade(nameof(ShowSearchBox), ShowSearchBox.Value, static t => t.ShowSearchBox, static (t, v) => t.ShowSearchBox = v);
        }

        if (ShowValidationMessage.HasValue)
        {
            bitTransferList.TakeFromCascade(nameof(ShowValidationMessage), ShowValidationMessage.Value, static t => t.ShowValidationMessage, static (t, v) => t.ShowValidationMessage = v);
        }

        if (Strings is not null)
        {
            bitTransferList.TakeFromCascade(nameof(Strings), Strings, static t => t.Strings, static (t, v) => t.Strings = v);
        }

        if (Styles is not null)
        {
            bitTransferList.TakeFromCascade(nameof(Styles), Styles, static t => t.Styles, static (t, v) => t.Styles = v);
        }

        if (Virtualize.HasValue)
        {
            bitTransferList.TakeFromCascade(nameof(Virtualize), Virtualize.Value, static t => t.Virtualize, static (t, v) => t.Virtualize = v);
        }
    }
}
