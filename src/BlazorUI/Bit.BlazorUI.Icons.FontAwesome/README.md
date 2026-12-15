### bit BlazorUI Icons Font Awesome

Draws bit BlazorUI's icons with [Font Awesome Free](https://fontawesome.com): the `BitIconName` icons an app names and the ones the components draw themselves (chevrons, checkmarks, close) take their Font Awesome glyph. A name with no Font Awesome counterpart keeps its Fabric MDL2 glyph.

```
dotnet add package Bit.BlazorUI.Icons.FontAwesome
```

```html
<link href="_content/Bit.BlazorUI.Icons.FontAwesome/styles/bit.blazorui.icons.fontawesome.css" rel="stylesheet" />

<html bit-icons="fontawesome">
```

The `bit-icons="fontawesome"` attribute turns it on for the element and everything inside it - the whole page on `<html>`, or one region.

The glyphs are Free's Solid style, the one that draws every icon, so a screen never mixes Solid and Regular icons. Regular draws only where the outline is what the name says: an unselected rating star (`FavoriteStar`), the AI feedback's `Like` and `Dislike` before they are pressed, `CircleRing` and an empty `Checkbox`. The `bit-icon-filled` class on one of those, or on an element around it, draws its Solid glyph; on any other icon it changes nothing. A few names that are a brand's logo, such as `WindowsLogo`, take Free's logo of that brand.

With `BitBlazorUITrimIcons` on, a publish keeps only the icons the app uses, and cuts the font down to them: https://blazorui.bitplatform.dev/trimming

Font Awesome Free is by Fonticons, Inc. (https://fontawesome.com): its icons are under CC BY 4.0 and its fonts under the SIL OFL 1.1. This package's font is changed - its glyphs scaled and centred, merged into one font cut down to the icons it draws - and is named bit FA Free, since "Font Awesome" is the font's Reserved Font Name. The license texts are in `THIRD-PARTY-NOTICES.txt`.
