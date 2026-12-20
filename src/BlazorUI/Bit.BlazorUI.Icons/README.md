### bit BlazorUI Icons

The full Fabric MDL2 icon font behind every `BitIconName`, and five more icon sets that re-draw the same names - the icons an app names and the ones the components draw themselves (chevrons, checkmarks, close) - for an app on another design system.

```
dotnet add package Bit.BlazorUI.Icons
```

```html
<link href="_content/Bit.BlazorUI.Icons/styles/bit.blazorui.icons.css" rel="stylesheet" />
```

#### Another icon set

Link the set's stylesheet after `bit.blazorui.icons.css` and name it in a `bit-icons` attribute, on `<html>` for the whole page or on any element for one region:

```html
<link href="_content/Bit.BlazorUI.Icons/styles/bit.blazorui.icons.css" rel="stylesheet" />
<link href="_content/Bit.BlazorUI.Icons/styles/bit.blazorui.icons.fluent.css" rel="stylesheet" />

<html bit-icons="fluent">
```

| `bit-icons` | Stylesheet | Set | License |
| --- | --- | --- | --- |
| `fluent` | `bit.blazorui.icons.fluent.css` | [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons), the icons of Fluent 2 | MIT |
| `material` | `bit.blazorui.icons.material.css` | [Material Symbols](https://github.com/google/material-design-icons) Outlined, the icons of Material 3 | Apache 2.0 |
| `phosphor` | `bit.blazorui.icons.phosphor.css` | [Phosphor Icons](https://github.com/phosphor-icons/web) Regular, a line close to SF Symbols on every platform | MIT |
| `fontawesome` | `bit.blazorui.icons.fontawesome.css` | [Font Awesome Free](https://fontawesome.com) Solid, by Fonticons, Inc. | Icons CC BY 4.0, font SIL OFL 1.1 |
| `bootstrap` | `bit.blazorui.icons.bootstrap.css` | [Bootstrap Icons](https://icons.getbootstrap.com), by The Bootstrap Authors | MIT |

A name with no counterpart in the set keeps its Fabric MDL2 glyph, and every icon bit BlazorUI's components draw on their own has one in each set. The `bit-icon-filled` class on an icon, or on an element around it, draws the set's filled glyph, as a selected item does:

```razor
<BitIcon IconName="@BitIconName.Home" Class="bit-icon-filled" />
```

Font Awesome Free draws every icon Solid, so a screen never mixes its two styles: Regular draws only where the outline is what the name says (`FavoriteStar`, `Like`, `Dislike`, `CircleRing`, `Checkbox`), which `bit-icon-filled` turns Solid. Its font is changed - its glyphs scaled, centred and merged into one font - and named bit FA Free, since "Font Awesome" is the font's Reserved Font Name.

Each set's stylesheet and font are written from an upstream release by its script under `update-icons/`, and each set's license is in the package's `THIRD-PARTY-NOTICES.txt`.

#### Trimming

A publish leaves out every stylesheet the app links none of, with its font, so a PWA that works offline never downloads a set it does not draw (`BitBlazorUITrimVendorAssets`, on wherever `BitBlazorUITrimAssets` is - by default in a WebAssembly app). An app that puts the link together at run time names the stylesheet in a `<BitBlazorUIAsset Include="bit.blazorui.icons.fluent.css" />` item. With `BitBlazorUITrimIcons` on, a publish also keeps only the icons the app uses in each stylesheet it keeps, and cuts each font down to them: https://blazorui.bitplatform.dev/trimming
