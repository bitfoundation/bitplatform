namespace Bit.Websites.Platform.Client.Pages;

public partial class AboutUsPage
{
    /// <summary>The co-founders, in the order bitfabric.co's Trust page lists their profiles.</summary>
    private static readonly Member[] team =
    [
        new("Yas Moradi", "/images/about-us/team/yaser-moradi.webp", "https://github.com/yasmoradi", "https://www.linkedin.com/in/yasmoradi/"),
        new("Saleh Yusefnejad", "/images/about-us/team/saleh-yousefnejad.webp", "https://github.com/msynk", "https://www.linkedin.com/in/msynk"),
        new("Mohammad Aminsafaei", "/images/about-us/team/mohammad-aminsafaei.webp", "https://github.com/Cyrus-Sushiant", "https://www.linkedin.com/in/maminsafaei/"),
    ];

    /// <summary>bitfabric.co's Trust page, row by row: what of a customer's never reaches bit Fabric, and where it stays.</summary>
    private static readonly (string Topic, string Where)[] neverReaches =
    [
        ("Your hosting", "your app and its database run on a server you choose, in your own account"),
        ("Your database's rows and your files", "in your database and on your server"),
        ("Your users and their data", "they sign in to your app, on your server, never to bit Fabric"),
        ("Your prompts and your conversations with your AI", "between your computer and the AI you pick"),
        ("Your code and its Git history", "on your computer and in your own GitHub account"),
        ("Your project's keys and secrets", "made on your computer, and kept there and in your own GitHub account"),
    ];

    private sealed record Member(string Name, string Image, string GitHub, string LinkedIn);
}
