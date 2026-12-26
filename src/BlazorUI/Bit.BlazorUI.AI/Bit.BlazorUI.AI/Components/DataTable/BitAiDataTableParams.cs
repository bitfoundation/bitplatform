using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for <see cref="BitAiDataTable"/> component.
/// </summary>
/// <remarks>
/// What belongs here is what every data table of an app or a section of it agrees on - the classes and styles of its
/// parts, how many rows it draws before it is cut - rather than the rows a single table shows.
/// </remarks>
public partial class BitAiDataTableParams : BitComponentBaseParams, IBitComponentParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitAiDataTable"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// This constant is typically used when referencing or accessing the BitAiDataTable value in
    /// parameterized APIs or configuration settings. Using this constant helps ensure consistency and reduces the risk
    /// of typographical errors.
    /// </remarks>
    public const string ParamName = $"{nameof(BitParams)}.{nameof(BitAiDataTable)}";



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitAiDataTableParams))]
    public BitAiDataTableParams() { }



    public string Name => ParamName;



    /// <summary>
    /// Custom CSS classes for different parts of the data table.
    /// </summary>
    public BitAiDataTableClassStyles? Classes { get; set; }

    /// <summary>
    /// The most rows a data table draws until the user asks for all of them.
    /// </summary>
    public int? MaxRows { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the data table.
    /// </summary>
    public BitAiDataTableClassStyles? Styles { get; set; }



    /// <summary>
    /// Updates the properties of the specified <see cref="BitAiDataTable"/> instance with any values that have been set on
    /// this object, if those properties have not already been set on the <see cref="BitAiDataTable"/>.
    /// </summary>
    /// <remarks>
    /// Only properties that have a value set and have not already been set on the <paramref name="bitAiDataTable"/> will be updated.
    /// This method does not overwrite existing values on <paramref name="bitAiDataTable"/>.
    /// </remarks>
    /// <param name="bitAiDataTable">
    /// The <see cref="BitAiDataTable"/> instance whose properties will be updated. Cannot be null.
    /// </param>
    public void UpdateParameters(BitAiDataTable bitAiDataTable)
    {
        if (bitAiDataTable is null) return;

        UpdateBaseParameters(bitAiDataTable);

        if (Classes is not null)
        {
            bitAiDataTable.TakeFromCascade(nameof(Classes), Classes, static c => c.Classes, static (c, v) => c.Classes = v);
        }

        if (MaxRows.HasValue)
        {
            bitAiDataTable.TakeFromCascade(nameof(MaxRows), MaxRows, static c => c.MaxRows, static (c, v) => c.MaxRows = v);
        }

        if (Styles is not null)
        {
            bitAiDataTable.TakeFromCascade(nameof(Styles), Styles, static c => c.Styles, static (c, v) => c.Styles = v);
        }
    }
}
