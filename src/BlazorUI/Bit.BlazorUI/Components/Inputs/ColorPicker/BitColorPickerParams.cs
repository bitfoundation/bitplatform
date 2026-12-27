using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for <see cref="BitColorPicker"/> component.
/// </summary>
/// <remarks>
/// It carries the shape of the picker - which controls it shows, how it is laid out, which palette it offers -
/// and not the color it is on: <see cref="BitInputBase{TValue}.Value"/> and <see cref="BitColorPicker.Alpha"/> are
/// the value of one picker rather than a setting shared by every picker under a <see cref="BitParams"/>. The change
/// callbacks are left off for the same reason, since what a page does with a new color is the one thing that
/// belongs to the picker it came from. The form-wide <c>ReadOnly</c> and <c>Required</c> come from
/// <see cref="BitInputBaseParams{TValue}"/>.
/// </remarks>
public partial class BitColorPickerParams : BitInputBaseParams<string?>, IBitComponentParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitColorPicker"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// This constant is typically used when referencing or accessing the BitColorPicker value in
    /// parameterized APIs or configuration settings. Using this constant helps ensure consistency and reduces the risk
    /// of typographical errors.
    /// </remarks>
    public const string ParamName = $"{nameof(BitParams)}.{nameof(BitColorPicker)}";



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitColorPickerParams))]
    public BitColorPickerParams() { }



    public string Name => ParamName;



    /// <summary>
    /// Whether the picker takes the focus on the first render, landing on the saturation-brightness area - or, on
    /// a picker built without it, on whichever of its controls comes first.
    /// </summary>
    public bool? AutoFocus { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitColorPicker.
    /// </summary>
    public BitColorPickerClassStyles? Classes { get; set; }

    /// <summary>
    /// The color the contrast readout measures the picked color against - the background it is going to be
    /// read on. It accepts any of the notations the Value parameter does, and defaults to white.
    /// </summary>
    public string? ContrastColor { get; set; }

    /// <summary>
    /// The set of channels the text fields start in. It decides how the color is typed, not how it is
    /// published - a picker edited in HSL still answers in whatever <see cref="Format"/> says. Only the
    /// starting mode is cascaded, so the inputs mode switch keeps whatever the user moves it to.
    /// </summary>
    public BitColorInputsMode? DefaultInputsMode { get; set; }

    /// <summary>
    /// A line at the foot of the picker saying why its color was rejected, which marks the picker invalid in the same
    /// way <see cref="Invalid"/> does and is announced the moment it shows up.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// What a screen reader is given for a rejection with no text of its own - an error message template, or the
    /// forced invalid state - in place of the default "Invalid input".
    /// </summary>
    /// <remarks>
    /// It reaches every picker the params do, whatever its template says, so set here it is only a generic
    /// replacement for "Invalid input" in the language of the page, and it makes the forced invalid state of those
    /// pickers announce it too. A reason that fits one picker alone belongs on that picker.
    /// </remarks>
    public string? ErrorMessageAriaLabel { get; set; }

    /// <summary>
    /// Custom content of the error message, replacing the plain <see cref="ErrorMessage"/> text and marking the
    /// picker invalid in the same way.
    /// </summary>
    public RenderFragment? ErrorMessageTemplate { get; set; }

    /// <summary>
    /// Gets or sets the icon of the eye dropper button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="EyeDropperIconName"/> when both are set.
    /// </summary>
    public BitIconInfo? EyeDropperIcon { get; set; }

    /// <summary>
    /// Custom icon name for the eye dropper button. If unset, default will be the Eyedropper icon.
    /// </summary>
    public string? EyeDropperIconName { get; set; }

    /// <summary>
    /// The CSS notation the color value is written in. When left unset the picker answers in the same
    /// notation the Value arrived in.
    /// </summary>
    public BitColorFormat? Format { get; set; }

    /// <summary>
    /// Gets or sets the icon of the inputs mode switch button using custom CSS classes for external icon
    /// libraries. Takes precedence over <see cref="InputsModeSwitchIconName"/> when both are set.
    /// </summary>
    public BitIconInfo? InputsModeSwitchIcon { get; set; }

    /// <summary>
    /// Custom icon name for the inputs mode switch button. If unset, default will be the Sort icon.
    /// </summary>
    public string? InputsModeSwitchIconName { get; set; }

    /// <summary>
    /// Marks the color of the picker as invalid, giving it the same look and the same <c>aria-invalid</c> attribute,
    /// on every control that holds the color, that a failing data annotation gives it.
    /// </summary>
    public bool? Invalid { get; set; }

    /// <summary>
    /// The text that names the picker.
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// Custom markup in place of the plain <see cref="Label"/> text, for when the name needs more than a
    /// string - an icon beside it, a required marker, a link.
    /// </summary>
    public RenderFragment? LabelTemplate { get; set; }

    /// <summary>
    /// The colors offered as a row of one-click swatches under the picker, in any of the notations the
    /// Value parameter accepts. This is the parameter a brand palette is usually cascaded through, so that
    /// every picker on a page offers the same colors without repeating the list.
    /// </summary>
    public IEnumerable<string>? Presets { get; set; }

    /// <summary>
    /// How many preset swatches are laid out per row. Left unset they simply wrap; setting it lays them out
    /// on a grid instead.
    /// </summary>
    public int? PresetsPerRow { get; set; }

    /// <summary>
    /// Whether to show a slider for editing alpha value.
    /// </summary>
    public bool? ShowAlphaSlider { get; set; }

    /// <summary>
    /// Whether to show the contrast readout: how far the picked color stands from the
    /// <see cref="ContrastColor"/> it will be read on, and whether that clears the WCAG bar for text.
    /// </summary>
    public bool? ShowContrast { get; set; }

    /// <summary>
    /// Whether to show the button that opens the browser's eyedropper to sample a color from anywhere on
    /// the screen.
    /// </summary>
    public bool? ShowEyeDropper { get; set; }

    /// <summary>
    /// Whether to show the hue slider. It is on by default; turning it off pins the picker to one hue.
    /// </summary>
    public bool? ShowHueSlider { get; set; }

    /// <summary>
    /// Whether to show the hexadecimal and Red-Green-Blue text fields.
    /// </summary>
    public bool? ShowInputs { get; set; }

    /// <summary>
    /// Whether to show the button that moves the text fields from one set of channels to the next.
    /// </summary>
    public bool? ShowInputsModeSwitch { get; set; }

    /// <summary>
    /// Whether to show color preview box.
    /// </summary>
    public bool? ShowPreview { get; set; }

    /// <summary>
    /// Whether to show the saturation-brightness area. It is on by default; turning it off is what makes a
    /// palette picker out of the presets, the text fields, or both.
    /// </summary>
    public bool? ShowSaturationArea { get; set; }

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field at the foot of the picker, where
    /// <see cref="ErrorMessage"/> goes, so an <c>EditForm</c> needs no <c>ValidationMessage</c> component beside it.
    /// An error message of the app's own wins the place while it is set.
    /// </summary>
    public bool? ShowValidationMessage { get; set; }

    /// <summary>
    /// The size of the color picker.
    /// </summary>
    public BitSize? Size { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitColorPicker.
    /// </summary>
    public BitColorPickerClassStyles? Styles { get; set; }

    /// <summary>
    /// Every piece of text the picker writes for itself. This is the parameter that translates the
    /// component, and the one most worth cascading: a translation belongs to the application rather than
    /// to one picker in it.
    /// </summary>
    public BitColorPickerStrings? Strings { get; set; }



    /// <summary>
    /// Updates the properties of the specified <see cref="BitColorPicker"/> instance with any values that have been set on
    /// this object, if those properties have not already been set on the <see cref="BitColorPicker"/>.
    /// </summary>
    /// <remarks>
    /// Only properties that have a value set and have not already been set on the <paramref name="bitColorPicker"/> will be updated.
    /// This method does not overwrite existing values on <paramref name="bitColorPicker"/>.
    /// </remarks>
    /// <param name="bitColorPicker">
    /// The <see cref="BitColorPicker"/> instance whose properties will be updated. Cannot be null.
    /// </param>
    public void UpdateParameters(BitColorPicker bitColorPicker)
    {
        if (bitColorPicker is null) return;

        UpdateInputBaseParameters(bitColorPicker);

        if (AutoFocus.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(AutoFocus), AutoFocus.Value, static c => c.AutoFocus, static (c, v) => c.AutoFocus = v);
        }

        if (Classes is not null)
        {
            bitColorPicker.TakeFromCascade(nameof(Classes), Classes, static c => c.Classes, static (c, v) => c.Classes = v);
        }

        if (ContrastColor.HasValue())
        {
            bitColorPicker.TakeFromCascade(nameof(ContrastColor), ContrastColor, static c => c.ContrastColor, static (c, v) => c.ContrastColor = v);
        }

        if (DefaultInputsMode.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(DefaultInputsMode), DefaultInputsMode.Value, static c => c.DefaultInputsMode, static (c, v) => c.DefaultInputsMode = v);
        }

        if (ErrorMessage.HasValue())
        {
            bitColorPicker.TakeFromCascade(nameof(ErrorMessage), ErrorMessage, static c => c.ErrorMessage, static (c, v) => c.ErrorMessage = v);
        }

        if (ErrorMessageAriaLabel.HasValue())
        {
            bitColorPicker.TakeFromCascade(nameof(ErrorMessageAriaLabel), ErrorMessageAriaLabel, static c => c.ErrorMessageAriaLabel, static (c, v) => c.ErrorMessageAriaLabel = v);
        }

        if (ErrorMessageTemplate is not null)
        {
            bitColorPicker.TakeFromCascade(nameof(ErrorMessageTemplate), ErrorMessageTemplate, static c => c.ErrorMessageTemplate, static (c, v) => c.ErrorMessageTemplate = v);
        }


        if (EyeDropperIcon is not null)
        {
            bitColorPicker.TakeFromCascade(nameof(EyeDropperIcon), EyeDropperIcon, static c => c.EyeDropperIcon, static (c, v) => c.EyeDropperIcon = v);
        }

        if (EyeDropperIconName.HasValue())
        {
            bitColorPicker.TakeFromCascade(nameof(EyeDropperIconName), EyeDropperIconName, static c => c.EyeDropperIconName, static (c, v) => c.EyeDropperIconName = v);
        }

        if (Format.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(Format), Format.Value, static c => c.Format, static (c, v) => c.Format = v);
        }


        if (InputsModeSwitchIcon is not null)
        {
            bitColorPicker.TakeFromCascade(nameof(InputsModeSwitchIcon), InputsModeSwitchIcon, static c => c.InputsModeSwitchIcon, static (c, v) => c.InputsModeSwitchIcon = v);
        }

        if (InputsModeSwitchIconName.HasValue())
        {
            bitColorPicker.TakeFromCascade(nameof(InputsModeSwitchIconName), InputsModeSwitchIconName, static c => c.InputsModeSwitchIconName, static (c, v) => c.InputsModeSwitchIconName = v);
        }

        if (Invalid.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(Invalid), Invalid.Value, static c => c.Invalid, static (c, v) => c.Invalid = v);
        }

        if (Label.HasValue())
        {
            bitColorPicker.TakeFromCascade(nameof(Label), Label, static c => c.Label, static (c, v) => c.Label = v);
        }

        if (LabelTemplate is not null)
        {
            bitColorPicker.TakeFromCascade(nameof(LabelTemplate), LabelTemplate, static c => c.LabelTemplate, static (c, v) => c.LabelTemplate = v);
        }

        if (Presets is not null)
        {
            bitColorPicker.TakeFromCascade(nameof(Presets), Presets, static c => c.Presets, static (c, v) => c.Presets = v);
        }

        if (PresetsPerRow.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(PresetsPerRow), PresetsPerRow.Value, static c => c.PresetsPerRow, static (c, v) => c.PresetsPerRow = v);
        }

        if (ShowAlphaSlider.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(ShowAlphaSlider), ShowAlphaSlider.Value, static c => c.ShowAlphaSlider, static (c, v) => c.ShowAlphaSlider = v);
        }

        if (ShowContrast.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(ShowContrast), ShowContrast.Value, static c => c.ShowContrast, static (c, v) => c.ShowContrast = v);
        }

        if (ShowEyeDropper.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(ShowEyeDropper), ShowEyeDropper.Value, static c => c.ShowEyeDropper, static (c, v) => c.ShowEyeDropper = v);
        }

        if (ShowHueSlider.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(ShowHueSlider), ShowHueSlider.Value, static c => c.ShowHueSlider, static (c, v) => c.ShowHueSlider = v);
        }

        if (ShowInputs.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(ShowInputs), ShowInputs.Value, static c => c.ShowInputs, static (c, v) => c.ShowInputs = v);
        }

        if (ShowInputsModeSwitch.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(ShowInputsModeSwitch), ShowInputsModeSwitch.Value, static c => c.ShowInputsModeSwitch, static (c, v) => c.ShowInputsModeSwitch = v);
        }

        if (ShowPreview.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(ShowPreview), ShowPreview.Value, static c => c.ShowPreview, static (c, v) => c.ShowPreview = v);
        }

        if (ShowSaturationArea.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(ShowSaturationArea), ShowSaturationArea.Value, static c => c.ShowSaturationArea, static (c, v) => c.ShowSaturationArea = v);
        }

        if (ShowValidationMessage.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(ShowValidationMessage), ShowValidationMessage.Value, static c => c.ShowValidationMessage, static (c, v) => c.ShowValidationMessage = v);
        }

        if (Size.HasValue)
        {
            bitColorPicker.TakeFromCascade(nameof(Size), Size.Value, static c => c.Size, static (c, v) => c.Size = v);
        }

        if (Styles is not null)
        {
            bitColorPicker.TakeFromCascade(nameof(Styles), Styles, static c => c.Styles, static (c, v) => c.Styles = v);
        }

        if (Strings is not null)
        {
            bitColorPicker.TakeFromCascade(nameof(Strings), Strings, static c => c.Strings, static (c, v) => c.Strings = v);
        }
    }
}
