namespace Bit.Bmail.Tests;

/// <summary>
/// Two addresses that differ only in a +tag, or in Gmail's dots and googlemail.com, have one canonical form, and any
/// other two never do.
/// </summary>
[TestClass]
public class BmailCanonicalFormTests
{
    [TestMethod]
    [DataRow("ysmoradi@gmail.com", "ysmoradi@gmail.com", DisplayName = "Gmail as it is")]
    [DataRow("y.s.moradi@gmail.com", "ysmoradi@gmail.com", DisplayName = "Gmail's dots")]
    [DataRow("ysmoradi+1@gmail.com", "ysmoradi@gmail.com", DisplayName = "Gmail's +tag")]
    [DataRow("Y.SMoradi+news@GoogleMail.com", "YSMoradi@gmail.com", DisplayName = "googlemail.com, dots, a tag and case")]
    [DataRow("me+test@outlook.com", "me@outlook.com", DisplayName = "Outlook's +tag")]
    [DataRow("sales+eu@company.com", "sales@company.com", DisplayName = "A company's +tag")]
    [DataRow("a+b+c@company.com", "a@company.com", DisplayName = "Everything from the first plus")]
    [DataRow("first.last@company.com", "first.last@company.com", DisplayName = "A company's dots count")]
    [DataRow("first.last@mail.gmail.com", "first.last@mail.gmail.com", DisplayName = "Dots count under another domain")]
    [DataRow("+news@company.com", "+news@company.com", DisplayName = "A plus with nothing before it stays")]
    [DataRow("é@company.com", "é@company.com", DisplayName = "Unicode normalization form C")]
    [DataRow("not-an-email", "not-an-email", DisplayName = "No @")]
    [DataRow("someone+x@", "someone+x@", DisplayName = "Nothing after the @")]
    [DataRow("@company.com", "@company.com", DisplayName = "Nothing before the @")]
    public void AnEmail_Should_HaveTheFormOfTheInboxItReaches(string email, string expected)
    {
        Assert.AreEqual(expected, BmailAddress.GetCanonicalForm(email));
    }

    [TestMethod]
    public void Null_Should_StayNull()
    {
        Assert.IsNull(BmailAddress.GetCanonicalForm(null));
    }
}
