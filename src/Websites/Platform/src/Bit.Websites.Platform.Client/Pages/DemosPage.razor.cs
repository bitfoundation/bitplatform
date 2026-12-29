namespace Bit.Websites.Platform.Client.Pages;

public partial class DemosPage
{
    /// <summary>What a visitor can try, each a part of bitfabric.co's features page or a BlazorUI component at work.</summary>
    private static readonly (string Text, string Url)[] features =
    [
        ("Web, Android, iOS, Windows, macOS and Linux", $"{Urls.BitFabricFeatures}#platforms"),
        ("A complete identity solution", $"{Urls.BitFabricFeatures}#identity"),
        ("An AI assistant", $"{Urls.BitFabricFeatures}#assistant"),
        ("Every language", $"{Urls.BitFabricFeatures}#languages"),
        ("Workbench", $"{Urls.BitFabricFeatures}#workbench"),
        ("Payments and push notifications", $"{Urls.BitFabricFeatures}#growth"),
        ("Admin panel", $"{Urls.BitFabricFeatures}#admin"),
        ("Works offline", $"{Urls.BitFabricFeatures}#platforms"),
        ("GDPR friendly", $"{Urls.BitFabricFeatures}#platforms"),
        ("Image editor", $"{Urls.BitFabricFeatures}#batteries"),
        ("Barcode scanner", $"{Urls.BitFabricFeatures}#batteries"),
        ("Data grid", "https://blazorui.bitplatform.dev/components/datagrid#example8"),
        ("Scheduler", "https://blazorui.bitplatform.dev/components/fullcalendar#example1"),
        ("Charts", "https://blazorui.bitplatform.dev/components/chart#line-filled"),
        ("Map", "https://blazorui.bitplatform.dev/components/map#example1"),
        ("PDF viewer", "https://blazorui.bitplatform.dev/components/pdfviewer#example1"),
    ];

    /// <summary>bit Fabric itself first, then the team's demos made from the same project template, then BlazorUI's own app.</summary>
    private static readonly Demo[] demos =
    [
        new("bitfabric", "bit Fabric", "bitfabric", "bit Fabric itself is built with bit Fabric, on the same foundation as every product on this page.",
            [new("Web", "https://bitfabric.co", null)]),
        new("adminpanel", "Admin panel", "admin", "A back office built on the same template: a live dashboard, products and their categories, and, for a company's admins, its users and what each may do.",
            [new("Web", Urls.AdminPanelDemo, null), new("Android", Urls.AdminPanelGooglePlay, "google-play"), new("iOS - macOS", Urls.AdminPanelAppleStore, "apple-store"), new("Windows", Urls.AdminPanelWindows, "windows"), new("Linux", Urls.AdminPanelLinux, "linux")],
            "To sign in, choose \"Use Password\", then use willow-user@bitfabric.co or summit-user@bitfabric.co, both with the password 12345678: on the Products and Categories pages, each sees only what their own company has. The Windows app opens in kiosk mode, locked to the screen: to leave it, press \"Exit the app\" on its home page."),
        new("sales", "Sales", "sales", "A shop built on the same template: product pages that open at once, and that Google reads. One app can serve many companies, each with its own logo, color and products: open these two sample stores and compare.",
            [new("Willow Home", Urls.WillowStoreDemo, null), new("Summit Outdoor", Urls.SummitStoreDemo, null)],
            "To sign in, choose \"Use Password\", then use willow-user@bitfabric.co in Willow Home and summit-user@bitfabric.co in Summit Outdoor, both with the password 12345678."),
        new("blazorui", "BlazorUI", "blazorui", "100+ ready-made building blocks, from a data grid, a scheduler and charts to a rich text editor, so an app looks finished on every device.",
            [new("Web", Urls.BlazorUiPwa, null), new("Android", Urls.BlazorUiGooglePlay, "google-play"), new("iOS - macOS", Urls.BlazorUiAppleStore, "apple-store"), new("Windows", Urls.BlazorUiWindows, "windows")]),
    ];

    private sealed record Demo(string Id, string Title, string Image, string Text, DemoLink[] Links, string? SignIn = null);

    private sealed record DemoLink(string Text, string Url, string? Icon);
}
