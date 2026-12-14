using System.Globalization;

namespace Bit.Bmail.Tests;

[TestClass]
public class BmailDisposableTests
{
    [TestMethod]
    public void TheEmbeddedList_Should_HoldTheWholeList()
    {
        Assert.IsGreaterThan(1000, BmailDisposableDomains.Domains.Count);
    }

    [TestMethod]
    [DataRow("someone@mailinator.com", DisplayName = "A listed domain")]
    [DataRow("Someone@MAILINATOR.COM", DisplayName = "Upper case")]
    [DataRow("someone@mailinator.com.", DisplayName = "A trailing dot")]
    [DataRow("someone@mailinator.com\u3002", DisplayName = "A trailing ideographic full stop")]
    [DataRow("someone@mailinator.com\uFF0E", DisplayName = "A trailing full-width full stop")]
    [DataRow("someone@ mailinator.com ", DisplayName = "Spaces around the domain")]
    [DataRow("someone@inbox.mailinator.com", DisplayName = "A subdomain of a listed domain")]
    [DataRow("someone@a.b.mailinator.com", DisplayName = "A deeper subdomain")]
    [DataRow("some@one@mailinator.com", DisplayName = "The domain after the last @")]
    public void AnAddressAtAListedDomain_Should_BeDisposable(string email)
    {
        Assert.IsTrue(BmailAddress.IsDisposable(email));
    }

    [TestMethod]
    [DataRow("someone@gmail.com", DisplayName = "Gmail")]
    [DataRow("someone@bitplatform.dev", DisplayName = "A company's domain")]
    [DataRow("someone@bitplatformmailinator.com", DisplayName = "A listed domain's name inside another")]
    [DataRow("someone@mailinator.com.example", DisplayName = "A listed domain under another")]
    [DataRow("someone@com", DisplayName = "A bare top-level domain")]
    [DataRow("someone@", DisplayName = "Nothing after the @")]
    [DataRow("someone@.", DisplayName = "Only a dot after the @")]
    [DataRow("mailinator.com", DisplayName = "No @")]
    [DataRow("", DisplayName = "Empty")]
    [DataRow("   ", DisplayName = "Spaces")]
    [DataRow(null, DisplayName = "Null")]
    public void AnyOtherValue_Should_NotBeDisposable(string? email)
    {
        Assert.IsFalse(BmailAddress.IsDisposable(email));
    }

    [TestMethod]
    public void AListedDomainWrittenInUnicode_Should_BeDisposable()
    {
        var punycode = BmailDisposableDomains.Domains.First(domain => domain.StartsWith("xn--", StringComparison.Ordinal));
        var unicode = new IdnMapping().GetUnicode(punycode);

        Assert.AreNotEqual(punycode, unicode);
        Assert.IsTrue(BmailAddress.IsDisposable($"someone@{unicode}"));
    }

    [TestMethod]
    public void AVeryLongDomain_Should_BeCheckedInLinearTime()
    {
        var labels = string.Concat(Enumerable.Repeat("a.", 200_000));
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        Assert.IsTrue(BmailAddress.IsDisposable($"someone@{labels}mailinator.com"));
        Assert.IsFalse(BmailAddress.IsDisposable($"someone@{labels}bitplatform.dev"));

        Assert.IsLessThan(TimeSpan.FromSeconds(1), stopwatch.Elapsed);
    }

    [TestMethod]
    public void AMailboxProvidersDomain_Should_NeverBeDisposable()
    {
        var providers = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "mailbox-providers.txt"))
                            .Select(line => line.Trim())
                            .Where(line => line.Length > 0 && line.StartsWith('#') is false)
                            .ToArray();

        Assert.IsNotEmpty(providers);

        foreach (var provider in providers)
        {
            Assert.IsFalse(BmailAddress.IsDisposable($"someone@{provider}"), provider);
        }
    }
}
