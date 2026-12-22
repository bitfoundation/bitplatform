using System.Text.RegularExpressions;

namespace Bit.Bmotion.Tests.Mcp.Services;

/// <summary>
/// The XML documentation reader. It is the only source of prose in the API reference, and it is
/// deliberately forgiving - a missing or malformed file degrades to no documentation rather than
/// taking the tools down. These tests hold it to both halves of that: it finds the documentation
/// when it is there, and it flattens the markup into something an agent can read as a sentence.
/// </summary>
[TestClass]
public class XmlDocsTests
{
    [TestMethod]
    public void GetSummary_FindsTheDocumentationOfAKnownType()
    {
        var summary = BmotionXmlDocs.GetSummary($"T:{typeof(BmotionSpring).FullName}");

        Assert.IsFalse(string.IsNullOrWhiteSpace(summary), "BmotionSpring has no summary, so the XML file was not loaded.");
    }

    [TestMethod]
    public void GetSummary_FindsTheDocumentationOfAMember()
    {
        var summary = BmotionXmlDocs.GetSummary($"P:{typeof(BmotionSpring).FullName}.{nameof(BmotionSpring.Stiffness)}");

        Assert.IsFalse(string.IsNullOrWhiteSpace(summary));
    }

    [TestMethod]
    [DataRow("T:Bit.Bmotion.NoSuchType")]
    [DataRow("P:Bit.Bmotion.BmotionSpring.NoSuchMember")]
    [DataRow("")]
    [DataRow("nonsense")]
    public void GetSummary_AnUnknownId_IsNullRatherThanAThrow(string id)
    {
        Assert.IsNull(BmotionXmlDocs.GetSummary(id));
        Assert.IsNull(BmotionXmlDocs.GetRemarks(id));
    }

    /// <summary>
    /// A cref is a fully qualified id in the file and a name in the sentence: "BmotionSpring", not
    /// "T:Bit.Bmotion.BmotionSpring".
    /// </summary>
    [TestMethod]
    public void GetSummary_CrefReferences_ReadAsNames()
    {
        var texts = BmotionApiCatalog.Types
            .Select(type => BmotionApiCatalog.GetTypeDetails(type.Name)!)
            .SelectMany(details => details.Members.Select(member => member.Summary).Append(details.Summary))
            .Where(text => text is not null)
            .ToArray();

        Assert.AreNotEqual(0, texts.Length);

        foreach (var text in texts)
        {
            foreach (var prefix in new[] { "T:Bit.Bmotion", "P:Bit.Bmotion", "M:Bit.Bmotion", "F:Bit.Bmotion" })
            {
                Assert.IsFalse(text!.Contains(prefix, StringComparison.Ordinal),
                               $"A documentation id leaked into prose: {text}");
            }
        }
    }

    /// <summary>
    /// A paramref reads as the parameter's bare name, so a sentence that leans on it the way IntelliSense's
    /// styling lets it - "Grows in from <c>&lt;paramref name="from"/&gt;</c> of its size" - comes out as
    /// "Grows in from from of its size". No sentence of the reference says a word twice in a row.
    /// </summary>
    [TestMethod]
    public void GetSummary_NoSentenceRepeatsAWord()
    {
        var texts = BmotionApiCatalog.Types
            .Select(type => BmotionApiCatalog.GetTypeDetails(type.Name)!)
            .SelectMany(details => details.Members.SelectMany(member => new[] { member.Summary, member.Remarks }).Append(details.Summary).Append(details.Remarks))
            .Where(text => text is not null)
            .ToArray();

        Assert.AreNotEqual(0, texts.Length);

        var repeats = texts.Where(text => Regex.IsMatch(text!, @"\b(\w+)\s+\1\b", RegexOptions.IgnoreCase)).ToArray();

        Assert.IsEmpty(repeats, string.Join(Environment.NewLine, repeats));
    }

    /// <summary>
    /// A cref to a member of a generic type carries the type's arity marker in its middle
    /// ("P:Bit.Bmotion.BmotionPresenceGroup`1.ChildContent"); the reference still names the member.
    /// </summary>
    [TestMethod]
    public void GetSummary_ACrefToAMemberOfAGenericType_KeepsTheMember()
    {
        var summary = BmotionXmlDocs.GetSummary($"T:{typeof(BmotionPresenceGroup<>).FullName}")!;

        StringAssert.Contains(summary, "BmotionPresenceGroup.ChildContent");
        StringAssert.Contains(summary, "BmotionPresenceGroup.Items");
        Assert.IsFalse(summary.Contains("`1", StringComparison.Ordinal), $"An arity marker reached the reader: {summary}");
    }

    /// <summary>
    /// While the prose is unwrapped, a code sample is parked under a U+0001 placeholder so its own
    /// line breaks survive the whitespace passes. The placeholder itself must always be put back.
    /// </summary>
    [TestMethod]
    public void GetSummary_TheCodeSamplePlaceholder_IsNeverLeftInTheText()
    {
        var texts = BmotionApiCatalog.Types
            .Select(type => BmotionApiCatalog.GetTypeDetails(type.Name)!)
            .SelectMany(details => details.Members.SelectMany(member => new[] { member.Summary, member.Remarks })
                                                  .Concat([details.Summary, details.Remarks]))
            .Where(text => text is not null)
            .ToArray();

        Assert.AreNotEqual(0, texts.Length, "Nothing in the library is documented, so the XML file was not loaded.");

        foreach (var text in texts)
        {
            Assert.IsFalse(text!.Contains((char)1), $"A code-sample placeholder was left in the text: {text}");
        }
    }

    /// <summary>
    /// A &lt;para&gt; is the only marker of a paragraph in a doc comment, and the pass that unwraps the
    /// source's line breaks turns a single newline back into a space. This pins the outcome: the break
    /// the author wrote is still a break by the time an agent reads it.
    /// </summary>
    [TestMethod]
    public void GetSummary_AParagraphAfterProse_KeepsTheBreak()
    {
        // Bmotion.Inherit is documented as prose followed by a <para>, and has no <code> sample that
        // would produce a blank line of its own.
        var summary = BmotionXmlDocs.GetSummary($"P:{typeof(Bit.Bmotion.Bmotion).FullName}.{nameof(Bit.Bmotion.Bmotion.Inherit)}");

        Assert.IsNotNull(summary);
        StringAssert.Contains(summary, "\n\n", $"The paragraph break was flattened away:\n{summary}");
    }

    [TestMethod]
    public void GetSummary_TheProseIsUnwrapped_NotLeftAtTheSourcesLineWidth()
    {
        var summary = BmotionXmlDocs.GetSummary($"T:{typeof(BmotionSpring).FullName}")!;

        // Source comments wrap at around a hundred columns; a summary that still has single newlines
        // in the middle of sentences was not unwrapped.
        var brokenSentences = summary.Split('\n')
            .Where((line, index) => index > 0 && line.Length > 0 && char.IsLower(line[0]))
            .ToArray();

        Assert.AreEqual(0, brokenSentences.Length, $"The summary is still wrapped:\n{summary}");
    }
}
