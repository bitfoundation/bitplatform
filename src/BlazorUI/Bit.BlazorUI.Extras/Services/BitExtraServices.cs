namespace Bit.BlazorUI;

public class BitExtraServices(IJSRuntime js)
{
    /// <summary>
    /// Adds a class to the root element of the page for the system the app's .NET code runs on: bit-browser (WebAssembly),
    /// bit-windows, bit-macos (Mac Catalyst included), bit-ios or bit-android, and none on any other system.
    /// </summary>
    /// <remarks>
    /// In a Blazor Hybrid app that is the device of the user. In a Blazor Server app it is the server, so every visitor gets
    /// the class of the server's system whatever they browse with: do not style for the visitor's device by it there.
    /// </remarks>
    public async Task AddRootCssClasses()
    {
        var cssClasses = new List<string>();

        if (OperatingSystem.IsBrowser())
        {
            cssClasses.Add("bit-browser");
        }
        else if (OperatingSystem.IsWindows())
        {
            cssClasses.Add("bit-windows");
        }
        else if (OperatingSystem.IsMacOS() || OperatingSystem.IsMacCatalyst())
        {
            cssClasses.Add("bit-macos");
        }
        else if (OperatingSystem.IsIOS() && OperatingSystem.IsMacCatalyst() is false)
        {
            cssClasses.Add("bit-ios");
        }
        else if (OperatingSystem.IsAndroid())
        {
            cssClasses.Add("bit-android");
        }

        var cssVariables = new Dictionary<string, string>();

        await js.BitExtrasApplyRootClasses(cssClasses, cssVariables);
    }
}
