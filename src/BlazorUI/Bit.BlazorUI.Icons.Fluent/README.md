### bit BlazorUI Icons Fluent

Draws bit BlazorUI's icons with the [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons), the icon set of Fluent 2: the `BitIconName` icons an app names and the ones the components draw themselves (chevrons, checkmarks, dismiss) take their Fluent glyph, regular or filled. A name with no Fluent counterpart keeps its Fabric MDL2 glyph.

```
dotnet add package Bit.BlazorUI.Icons.Fluent
```

```html
<link href="_content/Bit.BlazorUI.Icons.Fluent/styles/bit.blazorui.icons.fluent.css" rel="stylesheet" />

<html bit-icons="fluent">
```

The `bit-icons="fluent"` attribute turns it on for the element and everything inside it - the whole page on `<html>`, or one region. The `bit-icon-filled` class on an icon, or on an element around it, draws the filled glyph, as a selected item does:

```razor
<BitIcon IconName="@BitIconName.Home" Class="bit-icon-filled" />
```

With `BitBlazorUITrimIcons` on, a publish keeps only the icons the app uses, and cuts the font down to them: https://blazorui.bitplatform.dev/trimming

The font is Microsoft's, under the MIT license in `THIRD-PARTY-NOTICES.txt`.
