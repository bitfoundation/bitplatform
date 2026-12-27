# bit BlazorES2019

While .NET can run on the followings:

**Browsers**:
- Safari 15+
- Firefox 100+
- Chrome/Edge 95+

**OS**:

- iOS 15+
- Windows 7 SP1+
- macOS (Monterey) 12+
- Android 8+ & [WebView](https://play.google.com/store/apps/details?id=com.google.android.webview) 84+

The TypeScript project responsible for generating `blazor.web.js`, `blazor.webassembly.js`, `blazor.webview.js`, and `blazor.server.js` targets `ES2022+`, leading to the following updates in the compatibility table.

**Browsers**:
- Safari 16.4+

**OS**:

- iOS 16.4+
- macOS (Monterey) 13.3+
- Android 8+ & [WebView](https://play.google.com/store/apps/details?id=com.google.android.webview) 94+

Therefore, this package ships the same scripts converted to `ES2019`. Its build takes them from the official NuGet packages of ASP.NET Core
(`Microsoft.AspNetCore.App.Internal.Assets`, `Microsoft.AspNetCore.Components.WebAssembly` and `Microsoft.AspNetCore.Components.WebView`)
and runs each through [esbuild](https://esbuild.github.io/):

```shell
esbuild blazor.web.js --minify --target=es2019 --outfile=bit.blazor.web.es2019.js
```

The ASP.NET Core releases it converts are set in [Bit.BlazorES2019.csproj](https://github.com/bitfoundation/bitplatform/blob/develop/src/Toolings/BlazorES2019/Bit.BlazorES2019/Bit.BlazorES2019.csproj),
and any `dotnet build` of the project generates the scripts. They are published in [nuget.org](https://www.nuget.org/packages/Bit.BlazorES2019/).

To ensure compatibility with older browsers in Blazor WebAssembly, add the following configuration to your client web project:

```csproj
<PropertyGroup>
     <WasmEnableSIMD>false</WasmEnableSIMD>
</PropertyGroup>
```