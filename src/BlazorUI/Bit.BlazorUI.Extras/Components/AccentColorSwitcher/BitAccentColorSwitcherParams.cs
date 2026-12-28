using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for <see cref="BitAccentColorSwitcher"/> component.
/// </summary>
/// <remarks>
/// <para>
/// What belongs here is what the accent color switchers of an application agree on: the look of their parts, the texts
/// of their swatches and the app-wide <see cref="Config"/> - which the switcher's documentation asks to be stated once
/// and handed to every switcher alike, and which one BitParams around them does in one place. The
/// <see cref="BitAccentColorSwitcher.OnChange"/> callback is deliberately not here: it is what makes one switcher the
/// one it is.
/// </para>
/// <para>
/// The BitParams has to be inside the interactive part of the app. A cascading value does not cross into a component
/// that a statically rendered page or layout gives a <c>@rendermode</c>, so under a BitParams in a static layout, or
/// around the Routes of App.razor, the switchers are prerendered with all of this and lose it, without an error, once
/// they are interactive. Put the BitParams in an interactive component there, and register the
/// <see cref="BitAccentColorConfig"/> in DI.
/// </para>
/// </remarks>
public partial class BitAccentColorSwitcherParams : BitComponentBaseParams, IBitComponentParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitAccentColorSwitcher"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// This constant is typically used when referencing or accessing the BitAccentColorSwitcher value in
    /// parameterized APIs or configuration settings. Using this constant helps ensure consistency and reduces the risk
    /// of typographical errors.
    /// </remarks>
    public const string ParamName = $"{nameof(BitParams)}.{nameof(BitAccentColorSwitcher)}";



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitAccentColorSwitcherParams))]
    public BitAccentColorSwitcherParams() { }



    public string Name => ParamName;



    /// <summary>
    /// Custom CSS classes for different parts of the switcher.
    /// </summary>
    public BitAccentColorSwitcherClassStyles? Classes { get; set; }

    /// <summary>
    /// The app-wide accent configuration: the accents offered as swatches, the stores the picked one is persisted to,
    /// and the first-paint strategy to maintain when applying it.
    /// </summary>
    public BitAccentColorConfig? Config { get; set; }

    /// <summary>
    /// The accessible label of a swatch, as a composite format string whose <c>{0}</c> is the name of its accent color
    /// (the default value is "Apply the {0} accent color").
    /// </summary>
    public string? ItemAriaLabelFormat { get; set; }

    /// <summary>
    /// The name of an accent color as the switcher shows it: the tooltip of its swatch, and the name in its accessible label.
    /// </summary>
    /// <remarks>
    /// A <see cref="BitParams"/> renders the switchers under it again only when what it carries changes, which an equal
    /// delegate does not, even one written inline and made anew on every render. Where the language can change without a
    /// page reload, change the <see cref="ItemAriaLabelFormat"/> along with it, or set the delegate on the switcher
    /// itself, in a component that renders again when the language changes.
    /// </remarks>
    public Func<BitAccentColorItem, string?>? ItemLabel { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the switcher.
    /// </summary>
    public BitAccentColorSwitcherClassStyles? Styles { get; set; }



    /// <summary>
    /// Updates the properties of the specified <see cref="BitAccentColorSwitcher"/> instance with any values that have been set on
    /// this object, if those properties have not already been set on the <see cref="BitAccentColorSwitcher"/> itself.
    /// </summary>
    /// <remarks>
    /// Only properties that have a value set and have not already been set on the <paramref name="bitAccentColorSwitcher"/> will be updated.
    /// This method does not overwrite existing values on <paramref name="bitAccentColorSwitcher"/>.
    /// </remarks>
    /// <param name="bitAccentColorSwitcher">
    /// The <see cref="BitAccentColorSwitcher"/> instance whose properties will be updated. Cannot be null.
    /// </param>
    public void UpdateParameters(BitAccentColorSwitcher bitAccentColorSwitcher)
    {
        if (bitAccentColorSwitcher is null) return;

        UpdateBaseParameters(bitAccentColorSwitcher);

        if (Classes is not null)
        {
            bitAccentColorSwitcher.TakeFromCascade(nameof(Classes), Classes, static s => s.Classes, static (s, v) => s.Classes = v);
        }

        if (Config is not null)
        {
            bitAccentColorSwitcher.TakeFromCascade(nameof(Config), Config, static s => s.Config, static (s, v) => s.Config = v);
        }

        if (ItemAriaLabelFormat.HasValue())
        {
            bitAccentColorSwitcher.TakeFromCascade(nameof(ItemAriaLabelFormat), ItemAriaLabelFormat, static s => s.ItemAriaLabelFormat, static (s, v) => s.ItemAriaLabelFormat = v);
        }

        if (ItemLabel is not null)
        {
            bitAccentColorSwitcher.TakeFromCascade(nameof(ItemLabel), ItemLabel, static s => s.ItemLabel, static (s, v) => s.ItemLabel = v);
        }

        if (Styles is not null)
        {
            bitAccentColorSwitcher.TakeFromCascade(nameof(Styles), Styles, static s => s.Styles, static (s, v) => s.Styles = v);
        }
    }
}
