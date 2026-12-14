### bit BlazorUI Icons Material

Draws bit BlazorUI's icons with [Material Symbols](https://github.com/google/material-design-icons), the icon set of Material 3: the `BitIconName` icons an app names and the ones the components draw themselves (chevrons, checkmarks, close) take their Material Symbols glyph, unfilled or filled. A name with no Material counterpart keeps its Fabric MDL2 glyph.

```
dotnet add package Bit.BlazorUI.Icons.Material
```

```html
<link href="_content/Bit.BlazorUI.Icons.Material/styles/bit.blazorui.icons.material.css" rel="stylesheet" />

<html bit-icons="material">
```

The `bit-icons="material"` attribute turns it on for the element and everything inside it - the whole page on `<html>`, or one region. The `bit-icon-filled` class on an icon, or on an element around it, draws the filled glyph, as a selected item does:

```razor
<BitIcon IconName="@BitIconName.Home" Class="bit-icon-filled" />
```

The glyphs are the Outlined style at weight 400, grade 0 and optical size 20. With `BitBlazorUITrimIcons` on, a publish keeps only the icons the app uses, and cuts the font down to them: https://blazorui.bitplatform.dev/trimming

The font is Google's, under the Apache License 2.0 in `THIRD-PARTY-NOTICES.txt`.
