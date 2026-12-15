### bit BlazorUI Icons Phosphor

Draws bit BlazorUI's icons with [Phosphor Icons](https://github.com/phosphor-icons/web), a set whose line sits close to SF Symbols and ships on every platform: the `BitIconName` icons an app names and the ones the components draw themselves (chevrons, checkmarks, close) take their Phosphor glyph, regular or filled. A name with no Phosphor counterpart keeps its Fabric MDL2 glyph.

```
dotnet add package Bit.BlazorUI.Icons.Phosphor
```

```html
<link href="_content/Bit.BlazorUI.Icons.Phosphor/styles/bit.blazorui.icons.phosphor.css" rel="stylesheet" />

<html bit-icons="phosphor">
```

The `bit-icons="phosphor"` attribute turns it on for the element and everything inside it - the whole page on `<html>`, or one region. The `bit-icon-filled` class on an icon, or on an element around it, draws the filled glyph, as a selected item does:

```razor
<BitIcon IconName="@BitIconName.Home" Class="bit-icon-filled" />
```

The glyphs are the Regular weight, and the Fill weight's where it fills the icon in. With `BitBlazorUITrimIcons` on, a publish keeps only the icons the app uses, and cuts the font down to them: https://blazorui.bitplatform.dev/trimming

The font is Phosphor Icons', under the MIT License in `THIRD-PARTY-NOTICES.txt`.
