### bit BlazorUI Icons Bootstrap

Draws bit BlazorUI's icons with [Bootstrap Icons](https://icons.getbootstrap.com), the icon set of Bootstrap: the `BitIconName` icons an app names and the ones the components draw themselves (chevrons, checkmarks, close) take their Bootstrap glyph, outlined or filled. A name with no Bootstrap counterpart keeps its Fabric MDL2 glyph.

```
dotnet add package Bit.BlazorUI.Icons.Bootstrap
```

```html
<link href="_content/Bit.BlazorUI.Icons.Bootstrap/styles/bit.blazorui.icons.bootstrap.css" rel="stylesheet" />

<html bit-icons="bootstrap">
```

The `bit-icons="bootstrap"` attribute turns it on for the element and everything inside it - the whole page on `<html>`, or one region. The `bit-icon-filled` class on an icon, or on an element around it, draws its `-fill` glyph, as a selected item does:

```razor
<BitIcon IconName="@BitIconName.Home" Class="bit-icon-filled" />
```

The glyphs are the outlined icons, and the `-fill` ones where they fill the outline in; a line icon, such as a checkmark or a chevron, stays as it is. With `BitBlazorUITrimIcons` on, a publish keeps only the icons the app uses, and cuts the font down to them: https://blazorui.bitplatform.dev/trimming

Bootstrap Icons is by The Bootstrap Authors (https://github.com/twbs/icons), under the MIT License in `THIRD-PARTY-NOTICES.txt`.
