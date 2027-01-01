using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for <see cref="BitBlockEditor"/> component.
/// </summary>
/// <remarks>
/// What belongs here is what the editors of an application agree on: their strings (which is where a localized app sets
/// them once), the block types of its own, how the images are stored and how large they may be, the placeholder, whether
/// the messages of a form are shown under them and their look, with the read-only and required states every input carries
/// (<see cref="BitInputBaseParams{TValue}"/>). The value and its events, the label, the name and what is wrong with one
/// document (its ErrorMessage, its Invalid) are left out on purpose: they are what makes one editor the one it is.
/// </remarks>
public partial class BitBlockEditorParams : BitInputBaseParams<BitBlockDocument?>, IBitComponentParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitBlockEditor"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// This constant is typically used when referencing or accessing the BitBlockEditor value in
    /// parameterized APIs or configuration settings. Using this constant helps ensure consistency and reduces the risk
    /// of typographical errors.
    /// </remarks>
    public const string ParamName = $"{nameof(BitParams)}.{nameof(BitBlockEditor)}";



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitBlockEditorParams))]
    public BitBlockEditorParams() { }



    public string Name => ParamName;



    /// <summary>
    /// The app's own block types, added to the built-in ones (<see cref="BitBlockTypes"/>). A type named as a built-in
    /// replaces it.
    /// </summary>
    public IEnumerable<BitBlockType>? BlockTypes { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the editor.
    /// </summary>
    public BitBlockEditorClassStyles? Classes { get; set; }

    /// <summary>
    /// The largest image file, in bytes, the editor takes from an upload, a paste or a drop (10 MB by default).
    /// </summary>
    public long? MaxImageSize { get; set; }

    /// <summary>
    /// Stores an image file the user uploads, pastes or drops, and returns the address the image block shows it from.
    /// Without one, the image goes into the document itself as a data URL.
    /// </summary>
    public Func<BitRichTextEditorImageUpload, Task<string?>>? OnImageUpload { get; set; }

    /// <summary>
    /// The text shown in an empty document's first block, until something is typed into it.
    /// </summary>
    public string? Placeholder { get; set; }

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations or
    /// those of any other validator of the form - under the editor, where <c>ErrorMessage</c> goes, so an
    /// <c>EditForm</c> needs no <c>ValidationMessage</c> component beside it.
    /// </summary>
    public bool? ShowValidationMessage { get; set; }

    /// <summary>
    /// The words of the editor that screen readers read out, in English by default.
    /// </summary>
    public BitBlockEditorStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the editor.
    /// </summary>
    public BitBlockEditorClassStyles? Styles { get; set; }



    /// <summary>
    /// Updates the properties of the specified <see cref="BitBlockEditor"/> instance with any values that have been set on
    /// this object, if those properties have not already been set on the <see cref="BitBlockEditor"/> itself.
    /// </summary>
    /// <remarks>
    /// Only properties that have a value set and have not already been set on the <paramref name="bitBlockEditor"/> will be updated.
    /// This method does not overwrite existing values on <paramref name="bitBlockEditor"/>.
    /// </remarks>
    /// <param name="bitBlockEditor">
    /// The <see cref="BitBlockEditor"/> instance whose properties will be updated. Cannot be null.
    /// </param>
    public void UpdateParameters(BitBlockEditor bitBlockEditor)
    {
        if (bitBlockEditor is null) return;

        UpdateInputBaseParameters(bitBlockEditor);

        if (BlockTypes is not null)
        {
            bitBlockEditor.TakeFromCascade(nameof(BlockTypes), BlockTypes, static b => b.BlockTypes, static (b, v) => b.BlockTypes = v);
        }

        if (Classes is not null)
        {
            bitBlockEditor.TakeFromCascade(nameof(Classes), Classes, static b => b.Classes, static (b, v) => b.Classes = v);
        }

        if (MaxImageSize.HasValue)
        {
            bitBlockEditor.TakeFromCascade(nameof(MaxImageSize), MaxImageSize.Value, static b => b.MaxImageSize, static (b, v) => b.MaxImageSize = v);
        }

        if (OnImageUpload is not null)
        {
            bitBlockEditor.TakeFromCascade(nameof(OnImageUpload), OnImageUpload, static b => b.OnImageUpload, static (b, v) => b.OnImageUpload = v);
        }

        if (Placeholder.HasValue())
        {
            bitBlockEditor.TakeFromCascade(nameof(Placeholder), Placeholder, static b => b.Placeholder, static (b, v) => b.Placeholder = v);
        }

        if (ShowValidationMessage.HasValue)
        {
            bitBlockEditor.TakeFromCascade(nameof(ShowValidationMessage), ShowValidationMessage.Value, static b => b.ShowValidationMessage, static (b, v) => b.ShowValidationMessage = v);
        }

        if (Strings is not null)
        {
            bitBlockEditor.TakeFromCascade(nameof(Strings), Strings, static b => b.Strings, static (b, v) => b.Strings = v);
        }

        if (Styles is not null)
        {
            bitBlockEditor.TakeFromCascade(nameof(Styles), Styles, static b => b.Styles, static (b, v) => b.Styles = v);
        }
    }
}
