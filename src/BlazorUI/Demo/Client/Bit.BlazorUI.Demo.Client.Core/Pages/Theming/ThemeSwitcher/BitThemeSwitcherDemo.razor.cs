namespace Bit.BlazorUI.Demo.Client.Core.Pages.Theming.ThemeSwitcher;

public partial class BitThemeSwitcherDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "Classes",
            Type = "BitThemeSwitcherClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the switcher.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "DarkSchemeIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the button that switches to the dark scheme - the one shown while the light scheme is active - using custom CSS classes for external icon libraries. It takes precedence over DarkSchemeIconName and DarkSchemeIconUrl.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "DarkSchemeIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon of the button that switches to the dark scheme - the one shown while the light scheme is active. A Fluent UI (Fabric MDL2) icon name, rendered through the Bit.BlazorUI.Icons stylesheet. It takes precedence over DarkSchemeIconUrl. With neither of them nor DarkSchemeIcon set, the button shows the ClearNight icon.",
        },
        new()
        {
            Name = "DarkSchemeIconUrl",
            Type = "string?",
            DefaultValue = "null",
            Description = "The url of a custom image to show as the icon of the button that switches to the dark scheme - the one shown while the light scheme is active. It is decorative (an empty alt text), since the button is named by DarkSchemeTitle. In forced-colors (high contrast) mode the button keeps its own background behind the image, so give it colors that read on the primary color.",
        },
        new()
        {
            Name = "DarkSchemeTitle",
            Type = "string?",
            DefaultValue = "Turn off light",
            Description = "The title and aria-label of the button that switches to the dark scheme.",
        },
        new()
        {
            Name = "DesignSystems",
            Type = "IEnumerable<BitThemeSwitcherItem>?",
            DefaultValue = "null",
            Description = "The design systems offered by the picker. Defaults to the four that ship with the library (DefaultDesignSystems). The first item is also the fallback the picker shows for an applied theme that no item claims.",
            LinkType = LinkType.Link,
            Href = "#theme-switcher-item",
        },
        new()
        {
            Name = "DesignSystemTitle",
            Type = "string?",
            DefaultValue = "Design system",
            Description = "The title and aria-label of the design system picker.",
        },
        new()
        {
            Name = "InitialTheme",
            Type = "string?",
            DefaultValue = "null",
            Description = "The theme to reflect until the applied one can be read back, which takes JS interop and therefore a first interactive render. Hand it the theme the app persisted (the bit-theme-preference cookie, which the client mirrors the choice into when the host page opts in with the bit-theme-persist-cookie attribute) so prerendered markup shows the visitor's own design system instead of showing the first item until hydration. A visitor who follows the OS has system stored there, and one who picked a design system and no theme has nothing; neither names a design system - InitialThemePair does.",
        },
        new()
        {
            Name = "InitialThemePair",
            Type = "string?",
            DefaultValue = "null",
            Description = "The light / dark pair to reflect until the applied theme can be read back, for when InitialTheme names no design system (a visitor following the OS, or one who picked a design system and no theme). Hand it the bit-theme-pair cookie, which the client mirrors a picked design system into beside the preference cookie; anything but a \"<light> <dark>\" pair is ignored.",
        },
        new()
        {
            Name = "LightSchemeIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the button that switches to the light scheme - the one shown while the dark scheme is active - using custom CSS classes for external icon libraries. It takes precedence over LightSchemeIconName and LightSchemeIconUrl.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "LightSchemeIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon of the button that switches to the light scheme - the one shown while the dark scheme is active. A Fluent UI (Fabric MDL2) icon name, rendered through the Bit.BlazorUI.Icons stylesheet. It takes precedence over LightSchemeIconUrl. With neither of them nor LightSchemeIcon set, the button shows the Sunny icon.",
        },
        new()
        {
            Name = "LightSchemeIconUrl",
            Type = "string?",
            DefaultValue = "null",
            Description = "The url of a custom image to show as the icon of the button that switches to the light scheme - the one shown while the dark scheme is active. It is decorative (an empty alt text), since the button is named by LightSchemeTitle. In forced-colors (high contrast) mode the button keeps its own background behind the image, so give it colors that read on the primary color.",
        },
        new()
        {
            Name = "LightSchemeTitle",
            Type = "string?",
            DefaultValue = "Turn on light",
            Description = "The title and aria-label of the button that switches to the light scheme.",
        },
        new()
        {
            Name = "NoColorScheme",
            Type = "bool",
            DefaultValue = "false",
            Description = "Hides the light/dark toggle, leaving only the design system picker.",
        },
        new()
        {
            Name = "NoDesignSystem",
            Type = "bool",
            DefaultValue = "false",
            Description = "Hides the design system picker, leaving only the light/dark toggle.",
        },
        new()
        {
            Name = "OnChange",
            Type = "EventCallback<string>",
            DefaultValue = "",
            Description = "The callback that is called when the theme changes, receiving the applied theme name.",
        },
        new()
        {
            Name = "Styles",
            Type = "BitThemeSwitcherClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the switcher.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "theme-switcher-item",
            Title = "BitThemeSwitcherItem",
            Description = "A design system offered by the BitThemeSwitcher: a name to show, and the two theme names its light and dark schemes are spelled with.",
            Parameters =
            [
                new()
                {
                    Name = "AriaLabel",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "The aria-label of this item in the picker. Falls back to Text.",
                },
                new()
                {
                    Name = "DarkTheme",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "The theme name applied for this design system's dark scheme. Defaults to \"{Value}-dark\".",
                },
                new()
                {
                    Name = "IsDisabled",
                    Type = "bool",
                    DefaultValue = "false",
                    Description = "Whether this design system is disabled and cannot be selected.",
                },
                new()
                {
                    Name = "LightTheme",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "The theme name applied for this design system's light scheme. Defaults to \"{Value}-light\".",
                },
                new()
                {
                    Name = "Text",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "The text shown for this design system in the picker. Falls back to Value.",
                },
                new()
                {
                    Name = "Value",
                    Type = "string",
                    DefaultValue = "string.Empty",
                    Description = "The design system this item selects - the stem its two theme names share, e.g. \"material\" for the material-light / material-dark pair. It is also what identifies the item, so it has to be unique within one switcher, and it is matched against the applied theme name to decide which item is the selected one.",
                },
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitThemeSwitcherClassStyles",
            Description = "Custom CSS classes/styles for different parts of the BitThemeSwitcher.",
            Parameters =
            [
                new()
                {
                    Name = "Root",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the root element of the BitThemeSwitcher.",
                },
                new()
                {
                    Name = "DesignSystem",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the design system picker of the BitThemeSwitcher.",
                },
                new()
                {
                    Name = "ColorSchemeButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for both color scheme buttons of the BitThemeSwitcher.",
                },
                new()
                {
                    Name = "DarkSchemeButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the color scheme button that is shown while the dark scheme is active (the one that switches to light) of the BitThemeSwitcher.",
                },
                new()
                {
                    Name = "LightSchemeButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the color scheme button that is shown while the light scheme is active (the one that switches to dark) of the BitThemeSwitcher.",
                },
                new()
                {
                    Name = "Icon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the icon of each color scheme button of the BitThemeSwitcher (the glyph, or the image rendered for an icon url).",
                },
            ]
        },
        new()
        {
            Id = "bit-icon-info",
            Title = "BitIconInfo",
            Parameters =
            [
               new()
               {
                   Name = "Name",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The name of the icon. For an external set this can be the complete CSS class list when BaseClass and Prefix are empty."
               },
               new()
               {
                   Name = "BaseClass",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The base CSS class of the icon set - BitIconInfo.Bit(...) sets \"bit-icon\" for the built-in set, BitIconInfo.Bi(...) \"bi\" for Bootstrap Icons, BitIconInfo.Ms(...) \"material-symbols-outlined\" for Material Symbols. Leave it empty for a set that needs none."
               },
               new()
               {
                   Name = "Prefix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The CSS class prefix written before the icon name - BitIconInfo.Bit(...) sets \"bit-icon--\" for the built-in set, BitIconInfo.Bi(...) \"bi-\" for Bootstrap Icons. Leave it empty for a set that uses none."
               },
               new()
               {
                   Name = "Content",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The text rendered inside the icon element - the ligature of a ligature-based icon set such as Material Icons or Material Symbols. Class-based sets leave it null. The theme switcher writes it as the text of its icon."
               },
            ]
        },
    ];



    private string? changedTheme;

    private readonly List<BitThemeSwitcherItem> customDesignSystems =
    [
        new() { Text = "Fluent", Value = "fluent", LightTheme = BitThemePresets.Light, DarkTheme = BitThemePresets.Dark },
        new() { Text = "Cupertino", Value = BitThemePresets.Cupertino },
    ];



    private readonly string example1RazorCode = @"
<BitThemeSwitcher />";

    private readonly string example2RazorCode = @"
<BitThemeSwitcher DesignSystems=""customDesignSystems"" />

@code {
    private readonly List<BitThemeSwitcherItem> customDesignSystems =
    [
        new() { Text = ""Fluent"", Value = ""fluent"", LightTheme = BitThemePresets.Light, DarkTheme = BitThemePresets.Dark },
        new() { Text = ""Cupertino"", Value = BitThemePresets.Cupertino },
    ];
}";

    private readonly string example3RazorCode = @"
<BitThemeSwitcher NoColorScheme />

<BitThemeSwitcher NoDesignSystem />";

    private readonly string example4RazorCode = @"
<BitThemeSwitcher DesignSystemTitle=""Skin""
                  DarkSchemeTitle=""Go dark""
                  LightSchemeTitle=""Go light""
                  DarkSchemeIconName=""@BitIconName.Brightness""
                  LightSchemeIconName=""@BitIconName.Sunny"" />

<BitThemeSwitcher NoDesignSystem
                  DarkSchemeIconUrl=""/_content/Bit.BlazorUI.Demo.Client.Core/images/theme/moon.svg""
                  LightSchemeIconUrl=""/_content/Bit.BlazorUI.Demo.Client.Core/images/theme/sun.svg"" />";

    private readonly string example5RazorCode = @"
<BitThemeSwitcher OnChange=""t => changedTheme = t"" />

<div>Applied theme: @changedTheme</div>

@code {
    private string? changedTheme;
}";

    private readonly string example6RazorCode = @"
<BitThemeSwitcher />";

    private readonly string example7RazorCode = @"
<link rel=""stylesheet"" href=""https://cdnjs.cloudflare.com/ajax/libs/font-awesome/7.0.1/css/all.min.css"" />
<link rel=""stylesheet"" href=""https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/bootstrap-icons.min.css"" />

<BitThemeSwitcher NoDesignSystem
                  DarkSchemeIcon=""@BitIconInfo.Fa(""solid moon"")""
                  LightSchemeIcon=""@BitIconInfo.Fa(""solid sun"")"" />

<BitThemeSwitcher NoDesignSystem
                  DarkSchemeIcon=""@BitIconInfo.Bi(""moon-stars-fill"")""
                  LightSchemeIcon=""@BitIconInfo.Bi(""sun-fill"")"" />";

    private readonly string example8RazorCode = @"
<style>
    .custom-scheme-btn {
        border-radius: 0.25rem;
    }
</style>

<BitThemeSwitcher Style=""padding:0.5rem;border:1px dashed gray;border-radius:0.5rem"" />

<BitThemeSwitcher Classes=""@(new() { ColorSchemeButton = ""custom-scheme-btn"" })"" />

<BitThemeSwitcher Styles=""@(new() { Root = ""gap:1.5rem"", ColorSchemeButton = ""border-radius:0.25rem"" })"" />";

    private readonly string example9RazorCode = @"
<BitThemeSwitcher Dir=""BitDir.Rtl"" />";
}
