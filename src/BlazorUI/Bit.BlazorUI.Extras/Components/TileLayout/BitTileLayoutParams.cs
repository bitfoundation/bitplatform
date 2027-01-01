using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for <see cref="BitTileLayout{TItem}"/> component.
/// </summary>
/// <remarks>
/// The layout is generic over its items, but the parameters worth sharing between the layouts of an app are not, so one object
/// fits every layout under it: the grid, whether the tiles can be moved and resized, the empty state, the strings and the
/// look. The items, the functions that read or change one, the templates typed over them and the callbacks stay on the
/// layout. A BitDashboard draws its widgets in a layout too, and says all of these itself but the look, which is added to its
/// own.
/// </remarks>
public partial class BitTileLayoutParams : BitComponentBaseParams, IBitComponentParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitTileLayout{TItem}"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// This constant is typically used when referencing or accessing the BitTileLayout value in
    /// parameterized APIs or configuration settings. Using this constant helps ensure consistency and reduces the risk
    /// of typographical errors.
    /// <br />
    /// The name is the bare name of the component, so a single cascade reaches every tile layout whatever it is generic over.
    /// </remarks>
    public const string ParamName = $"{nameof(BitParams)}.{nameof(BitTileLayout<object>)}";



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitTileLayoutParams))]
    public BitTileLayoutParams() { }



    public string Name => ParamName;



    /// <summary>
    /// Custom CSS classes for different parts of the layout.
    /// </summary>
    public BitTileLayoutClassStyles? Classes { get; set; }

    /// <summary>
    /// How many columns the grid has; a tile spans some of them.
    /// </summary>
    public int? Columns { get; set; }

    /// <summary>
    /// Whether a tile fills the first hole it fits in, even one before the tile ahead of it in the order.
    /// </summary>
    public bool? Dense { get; set; }

    /// <summary>
    /// What an empty layout shows, in place of <see cref="EmptyText"/>.
    /// </summary>
    public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// What an empty layout says.
    /// </summary>
    public string? EmptyText { get; set; }

    /// <summary>
    /// Whether the tiles can be moved: a tile is dragged by its header, by the mouse, a finger or a pen, and moved from
    /// the keyboard (Space on the tile, the arrows, Space).
    /// </summary>
    public bool? Reorderable { get; set; }

    /// <summary>
    /// Whether the tiles can be resized: a handle at each tile's corner is dragged by the mouse, a finger or a pen, the
    /// tile snapping to whole cells as it goes (Escape puts it back), and its arrow keys add or take a column or a row.
    /// </summary>
    public bool? Resizable { get; set; }

    /// <summary>
    /// The layout's own words, to translate or reword them.
    /// </summary>
    public BitTileLayoutStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the layout.
    /// </summary>
    public BitTileLayoutClassStyles? Styles { get; set; }



    /// <summary>
    /// Updates the properties of the specified <see cref="BitTileLayout{TItem}"/> instance with any values that have been set on
    /// this object, if those properties have not already been set on the <see cref="BitTileLayout{TItem}"/> itself.
    /// </summary>
    /// <remarks>
    /// Only properties that have a value set and have not already been set on the <paramref name="bitTileLayout"/> will be updated.
    /// This method does not overwrite existing values on <paramref name="bitTileLayout"/>.
    /// </remarks>
    /// <param name="bitTileLayout">
    /// The <see cref="BitTileLayout{TItem}"/> instance whose properties will be updated. Cannot be null.
    /// </param>
    public void UpdateParameters<TItem>(BitTileLayout<TItem> bitTileLayout)
    {
        if (bitTileLayout is null) return;

        UpdateBaseParameters(bitTileLayout);

        if (Classes is not null)
        {
            bitTileLayout.TakeFromCascade(nameof(Classes), Classes, static t => t.Classes, static (t, v) => t.Classes = v);
        }

        if (Columns.HasValue)
        {
            bitTileLayout.TakeFromCascade(nameof(Columns), Columns.Value, static t => t.Columns, static (t, v) => t.Columns = v);
        }

        if (Dense.HasValue)
        {
            bitTileLayout.TakeFromCascade(nameof(Dense), Dense.Value, static t => t.Dense, static (t, v) => t.Dense = v);
        }

        if (EmptyTemplate is not null)
        {
            bitTileLayout.TakeFromCascade(nameof(EmptyTemplate), EmptyTemplate, static t => t.EmptyTemplate, static (t, v) => t.EmptyTemplate = v);
        }

        if (EmptyText.HasValue())
        {
            bitTileLayout.TakeFromCascade(nameof(EmptyText), EmptyText, static t => t.EmptyText, static (t, v) => t.EmptyText = v);
        }

        if (Reorderable.HasValue)
        {
            bitTileLayout.TakeFromCascade(nameof(Reorderable), Reorderable.Value, static t => t.Reorderable, static (t, v) => t.Reorderable = v);
        }

        if (Resizable.HasValue)
        {
            bitTileLayout.TakeFromCascade(nameof(Resizable), Resizable.Value, static t => t.Resizable, static (t, v) => t.Resizable = v);
        }

        if (Strings is not null)
        {
            bitTileLayout.TakeFromCascade(nameof(Strings), Strings, static t => t.Strings, static (t, v) => t.Strings = v);
        }

        if (Styles is not null)
        {
            bitTileLayout.TakeFromCascade(nameof(Styles), Styles, static t => t.Styles, static (t, v) => t.Styles = v);
        }
    }
}
