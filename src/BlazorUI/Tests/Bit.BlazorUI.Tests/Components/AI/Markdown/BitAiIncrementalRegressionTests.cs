using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI.Markdown;

[TestClass]
public class BitAiIncrementalRegressionTests
{
    private static void AssertMatchesOneShotAtEveryPrefix(string source, BitAiMarkdownOptions? options = null)
    {
        var parser = new BitAiIncrementalMarkdownParser(options);

        for (var length = 1; length <= source.Length; length++)
        {
            var prefix = source[..length];
            Assert.IsTrue(
                BitAiMarkdownTreeDump.Of(BitAiMarkdownParser.Parse(prefix, options, isComplete: false)) == BitAiMarkdownTreeDump.Of(parser.Parse(prefix, isComplete: false)),
                $"Mismatch at prefix {length}: {prefix}");
        }

        Assert.AreEqual(BitAiMarkdownTreeDump.Of(BitAiMarkdownParser.Parse(source, options)), BitAiMarkdownTreeDump.Of(parser.Parse(source, isComplete: true)));
    }

    [TestMethod]
    [DataRow("Intro.\n\n$$\na\n\nb\n$$\n\nafter\n\nend")]
    [DataRow("```a```\n```\ncode\n\nx\n```\n\nafter\n\nend")]
    [DataRow("```\ncode\n```  \n\nmiddle\n\n```\nmore\n\nstill code\n```\n\nend")]
    [DataRow("- a *b\n\nnext *c\n\n- d\n\n  e\n\nlast")]
    [DataRow("# Title\n\nSome **bold** text.\n\n> quote\n> more\n\n1. one\n2. two\n\n| a | b |\n|---|---|\n| 1 | 2 |\n\nFinal.")]
    // A fence left open inside a list item ends with the item, so the column-zero fence after it
    // opens a new block rather than closing the first.
    [DataRow("- item\n  ```\n  code\n\ntext\n\n```\ninside\n\nstill inside\n```\n\nafter\n\nend")]
    [DataRow("1. step\n   ```bash\n   npm i\n\nNext.\n\n```\nnot closed by the list\n\nmore\n```\n\nend")]
    // A "$$" line in the middle of a paragraph is text, so the "$$" after it opens display math.
    [DataRow("text\n$$ not math\n\npara\n\n$$\nreal\n\nmath\n$$\n\nafter\n\nend")]
    [DataRow("- a\n* b\n\n+ c\n\n1. d\n2) e\n\nend")]
    public void TheDocumentMatchesAOneShotParseExactlyAtEveryPrefix(string source) =>
        AssertMatchesOneShotAtEveryPrefix(source);

    [TestMethod]
    public void AFenceHiddenInsideRawHtmlDoesNotConfuseTheBoundaries() =>
        AssertMatchesOneShotAtEveryPrefix(
            "<div>\n```\n</div>\n\ntext\n\n```\ncode\n\nmore code\n```\n\nend",
            new BitAiMarkdownOptions { AllowRawHtml = true });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void RandomDocumentsMatchAOneShotParseAtEveryPrefix(bool allowRawHtml)
    {
        string[] fragments =
        [
            "Plain *text* here.", "Two\nlines", "# Heading", "Setext\n---", "***", "- a\n- b", "- a\n\n- b",
            "1. one\n2. two", "10) ten", "- a\n\n  continued", "> quote\n> more", "> lazy\nline",
            "```js\nlet a;\n\nlet b;\n```", "~~~\ntilde\n\n~~~", "```inline``` text", "$$\nx\n\ny\n$$", "$$x$$",
            "Text:\n$$\nz\n$$", "| a | b |\n|---|---|\n| 1 | 2 |", "  indented", "-", "1.", "**bold", "- [x] done",
            // Fences left open inside list items, and column-zero fences that may or may not close them.
            "- a\n  ```\n  code", "- a\n  ```js\n  x\n\n  y", "1. step\n   ```bash\n   npm i\n\n   more", "```",
            "```\nz\n\nw\n```", "  ```\n  indented fence\n\n  body", "- a\n  ~~~\n  t", "- a\n```\nb",
            // "$$" lines inside paragraphs, at block starts, and inside list items.
            "text\n$$ not math\nmore", "para\n$$ x", "$$ x", "$$", "- item\n  $$\n  m", "end $$", "$$ a\n\nb $$",
            // Lists whose bullet or delimiter changes, and fences or math hidden inside other blocks.
            "* star\n+ plus\n- dash", "1. one\n2) two", "- a\n\n* b", "<div>\n```\n</div>", "<p>\n$$\n</p>", "> ```\n> q",
        ];

        var options = new BitAiMarkdownOptions { AllowRawHtml = allowRawHtml };
        var random = new Random(1234);
        for (var round = 0; round < 300; round++)
        {
            var parts = Enumerable.Range(0, random.Next(2, 7)).Select(_ => fragments[random.Next(fragments.Length)]);
            var source = string.Join(random.Next(3) == 0 ? "\n" : "\n\n", parts) + (random.Next(2) == 0 ? "\n" : string.Empty);
            AssertMatchesOneShotAtEveryPrefix(source, options);
        }
    }

    [TestMethod]
    public void BlocksAfterACodeBlockInsideAListStillBecomeStable()
    {
        const string source = "1. Install:\n   ```bash\n   npm i\n   ```\n\nFirst.\n\nSecond.\n\nThird.\n";
        var parser = new BitAiIncrementalMarkdownParser();

        for (var length = 1; length <= source.Length; length++) parser.Parse(source[..length]);

        Assert.AreEqual(3, parser.StableBlockCount);
    }

    [TestMethod]
    public void BoundariesAreFoundWhenTextArrivesACharacterAtATime()
    {
        var source = string.Concat(Enumerable.Range(0, 50).Select(i => $"Paragraph {i}.\n\n"));
        var parser = new BitAiIncrementalMarkdownParser();

        for (var length = 1; length <= source.Length; length++) parser.Parse(source[..length]);

        Assert.IsTrue(parser.StableBlockCount >= 49, $"Only {parser.StableBlockCount} blocks became stable.");
    }

    // A4: the items of a long list the text has moved past are taken again from the parse before, and an open fence reads
    // only the text that arrived. At every prefix the document is still exactly a one-shot parse of it - the items that
    // hold a heading, a nested list, a fence or a lazy line, a blank line that makes the list loose, and line endings of
    // either kind included.
    [TestMethod]
    [DataRow("\n")]
    [DataRow("\r\n")]
    public void ALongListMatchesAOneShotParseAtEveryPrefix(string newline)
    {
        var lines = new List<string> { "## Title", "", "Intro.", "" };
        for (var i = 1; i <= 30; i++)
        {
            lines.AddRange(i switch
            {
                4 => [$"{i}. ## Title"],
                9 => [$"{i}. With a sub-list:", "   - [x] done", "   - [ ] not yet"],
                13 => [$"{i}. A lazy", "line after it"],
                17 => [$"{i}. With code:", "   ```js", "   let a;", "", "   let b;", "   ```"],
                21 => ["", $"{i}. After a blank line"],
                _ => [$"{i}. Step {i} with **bold**, `code` and [a link](https://example.com/{i})."],
            });
        }
        lines.AddRange(["", "After the list.", "", "## Title", "", "- [ ] a task", "- [x] another"]);

        AssertMatchesOneShotAtEveryPrefix(string.Join(newline, lines));
    }

    [TestMethod]
    [DataRow("\n")]
    [DataRow("\r\n")]
    public void ALongFenceMatchesAOneShotParseAtEveryPrefix(string newline)
    {
        string[] lines =
        [
            "Here:", "", "```csharp title", "", "var a = 1;", "  ``", "~~~", "    ```js", "   ```   x", "", "", "Text at column zero",
            "- not a list", "# not a heading", "``` ", "", "After.", "", "~~~~", "tilde code", "~~~", "```", "~~~~", "", "Then:",
            "````", "```", "still code", "````", "", "End.",
        ];

        AssertMatchesOneShotAtEveryPrefix(string.Join(newline, lines));
    }

    [TestMethod]
    public void TheItemsTheTextHasMovedPastAreKeptAsTheSameInstances()
    {
        var parser = new BitAiIncrementalMarkdownParser();

        var first = (BitAiListBlock)parser.Parse("1. one\n2. two\n3. thr").Blocks[^1];
        var second = (BitAiListBlock)parser.Parse("1. one\n2. two\n3. three\n4. f").Blocks[^1];
        var third = (BitAiListBlock)parser.Parse("1. one\n2. two\n3. three\n4. four").Blocks[^1];

        Assert.AreSame(first.Items[0], second.Items[0]);
        Assert.AreSame(first.Items[1], second.Items[1]);
        Assert.AreNotSame(first.Items[2], second.Items[2], "The item the text was still in is built again.");
        Assert.AreSame(second.Items[2], third.Items[2]);
        Assert.AreNotSame(second.Items[3], third.Items[3]);
    }

    // A heading claims its identifier in the order of the document, so an item holding one is built again every time,
    // and claims it as a one-shot parse would.
    [TestMethod]
    public void AnItemHoldingAHeadingIsBuiltAgain()
    {
        var parser = new BitAiIncrementalMarkdownParser();

        var first = (BitAiListBlock)parser.Parse("- # A\n- b\n- c").Blocks[^1];
        var second = (BitAiListBlock)parser.Parse("- # A\n- b\n- c\n- d").Blocks[^1];

        Assert.AreNotSame(first.Items[0], second.Items[0]);
        Assert.AreSame(first.Items[1], second.Items[1]);
    }

    // A4: the rows of a long table the text has moved past are taken again from the parse before, and a quote the text ends
    // inside is read by a parser of its own. At every prefix the document is still exactly a one-shot parse of it: the
    // delimiter row as it is typed, an escaped pipe, rows of fewer or more cells, a row that ends the table, a table inside
    // a list item (whose lines are not the document's own), and line endings of either kind.
    [TestMethod]
    [DataRow("\n")]
    [DataRow("\r\n")]
    public void ALongTableMatchesAOneShotParseAtEveryPrefix(string newline)
    {
        var lines = new List<string> { "Results:", "", "| Name | Kind | Score |", "|:---|:---:|---:|" };
        for (var i = 1; i <= 25; i++)
        {
            lines.Add(i switch
            {
                5 => "| short |",
                9 => "| a \\| b | **c** | d | extra |",
                13 => "no leading pipe | `code` | [link](https://example.com)",
                17 => "| *open emphasis | x | y |",
                _ => $"| Item {i} | **kind {i % 3}** | {i * 3} |",
            });
        }
        lines.AddRange(["text after", "", "| a | b |", "|---|---|", "| 1 | 2 |", "", "- In a list:", "  | x | y |", "  |---|---|", "  | 1 | 2 |", "  | 3 | 4 |", "", "End."]);

        AssertMatchesOneShotAtEveryPrefix(string.Join(newline, lines));
    }

    // The content of a quote: its paragraphs, a heading whose identifier the heading before the quote took, a list with
    // task items, a fence with blank lines, a table, a nested quote, a lazy line, a line that ends the quote, and the
    // quote after it - with line endings of either kind.
    [TestMethod]
    [DataRow("\n")]
    [DataRow("\r\n")]
    public void ALongQuoteMatchesAOneShotParseAtEveryPrefix(string newline)
    {
        var lines = new List<string> { "## Title", "", "As written:", "" };
        for (var i = 1; i <= 12; i++)
        {
            lines.AddRange(i switch
            {
                2 => ["> ## Title", ">"],
                4 => ["> - [x] done", "> - [ ] not yet", ">"],
                6 => ["> ```js", "> let a;", ">", "> let b;", "> ```", ">"],
                8 => ["> | a | b |", "> |---|---|", "> | 1 | 2 |", ">"],
                9 => ["> > nested", "> > more", ">"],
                10 => ["> A lazy", "line after it", ">"],
                _ => [$"> Paragraph {i} with *emphasis* and `code`.", ">"],
            });
        }
        lines.AddRange(["> Last.", "", "After the quote.", "", ">quote without a space", "> ## Title", "", "End."]);

        AssertMatchesOneShotAtEveryPrefix(string.Join(newline, lines));
    }

    [TestMethod]
    // A definition inside the quote: the document is parsed whole from then on.
    [DataRow("> See [a] and the note[^1].\n>\n> [a]: https://example.com\n> [^1]: The note.\n>\n> More [a].\n\nEnd [a].")]
    // ...which the text before the quote cites too, so the document has to learn of it.
    [DataRow("Before [a] and [^n].\n\n> quoted\n>\n> [a]: https://example.com\n> [^n]: A note.\n> after")]
    // A line of the quote that keeps a carriage return, which joining the lines would lose.
    [DataRow("> one\r\r\n> two\r\r\n>\n> three\n\nEnd.")]
    // A quote that ends and starts again, one inside a list item, and one at the end of a longer document.
    [DataRow("> a\n> b\n\npara\n\n> c\n>\n> d\n\n- > in an item\n  > more\n\n# H\n\n> # H\n> # H\n>\n> x")]
    // Lines that may yet become a list, a rule or a fence, lazily continuing the quote or ending it.
    [DataRow("> a\n-\n> b\n- c\n\n> d\n---\n> e\n```\nf\n```\n\n> g\n1.\n> h\n1. i")]
    public void AQuoteMatchesAOneShotParseAtEveryPrefix(string source) =>
        AssertMatchesOneShotAtEveryPrefix(source);

    // The content of a quote read on its own is parsed at the quote's depth, so the nesting stops where it would have.
    [TestMethod]
    public void AQuoteReadOnItsOwnStopsNestingWhereTheDocumentWould() =>
        AssertMatchesOneShotAtEveryPrefix("> a\n>\n> > b\n> >\n> > > c\n> > >\n> > > - d\n> > >   - e", new BitAiMarkdownOptions { MaxNestingDepth = 2 });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void RandomQuotesAndTablesMatchAOneShotParseAtEveryPrefix(bool crlf)
    {
        string[] fragments =
        [
            "> a", "> b\n> c", ">", "> # H", "> - x\n> - y", "> 1. one", "> ```\n> code\n>\n> more", "> > deep", "> lazy\ntext",
            "> | a | b |\n> |---|---|\n> | 1 | 2 |", "| a | b |\n|---|---|\n| 1 | 2 |\n| 3 | 4 |", "| x |\n|:-:|", "a | b\n--|--\n1 | 2",
            "# H", "text", "- item", "- > quoted item", "> [^n]: note", "***", "> $$\n> m\n> $$",
        ];

        var random = new Random(4321);
        for (var round = 0; round < 200; round++)
        {
            var parts = Enumerable.Range(0, random.Next(2, 8)).Select(_ => fragments[random.Next(fragments.Length)]);
            var source = string.Join(random.Next(3) == 0 ? "\n" : random.Next(2) == 0 ? "\n>\n" : "\n\n", parts) + (random.Next(2) == 0 ? "\n" : string.Empty);
            AssertMatchesOneShotAtEveryPrefix(crlf ? source.Replace("\n", "\r\n") : source);
        }
    }

    [TestMethod]
    public void TheRowsTheTextHasMovedPastAreKeptAsTheSameInstances()
    {
        var parser = new BitAiIncrementalMarkdownParser();

        var first = (BitAiTableBlock)parser.Parse("| a | b |\n|---|---|\n| 1 | 2 |\n| 3 | 4").Blocks[^1];
        var second = (BitAiTableBlock)parser.Parse("| a | b |\n|---|---|\n| 1 | 2 |\n| 3 | 4 |\n| 5").Blocks[^1];
        var third = (BitAiTableBlock)parser.Parse("| a | b |\n|---|---|\n| 1 | 2 |\n| 3 | 4 |\n| 5 | 6 |").Blocks[^1];

        Assert.AreSame(first.Header[0], second.Header[0]);
        Assert.AreSame(first.Rows[0], second.Rows[0]);
        Assert.AreNotSame(first.Rows[1], second.Rows[1], "The row the text was still in is built again.");
        Assert.AreSame(second.Rows[1], third.Rows[1]);
        Assert.AreNotSame(second.Rows[2], third.Rows[2]);
    }

    [TestMethod]
    public void TheBlocksOfAQuoteTheTextHasMovedPastAreKeptAsTheSameInstances()
    {
        var parser = new BitAiIncrementalMarkdownParser();

        var first = (BitAiQuoteBlock)parser.Parse("Intro.\n\n> one\n>\n> two\n>\n> thr").Blocks[^1];
        var second = (BitAiQuoteBlock)parser.Parse("Intro.\n\n> one\n>\n> two\n>\n> three\n>\n> f").Blocks[^1];

        Assert.HasCount(3, first.Blocks);
        Assert.AreSame(first.Blocks[0], second.Blocks[0]);
        Assert.AreSame(first.Blocks[1], second.Blocks[1]);
        Assert.AreNotSame(first.Blocks[2], second.Blocks[2], "The paragraph the text was still in is built again.");
    }

    // A table inside a list item, or a quote inside one, is the item's text rather than the document's: nothing of it is
    // taken again, and the item being written is built again as before.
    [TestMethod]
    public void TheRowsOfATableInsideAListItemAreBuiltAgain()
    {
        var parser = new BitAiIncrementalMarkdownParser();

        var first = (BitAiListBlock)parser.Parse("- | a | b |\n  |---|---|\n  | 1 | 2 |\n  | 3").Blocks[^1];
        var second = (BitAiListBlock)parser.Parse("- | a | b |\n  |---|---|\n  | 1 | 2 |\n  | 3 | 4 |").Blocks[^1];

        Assert.AreNotSame(((BitAiTableBlock)first.Items[0].Blocks[0]).Rows[0], ((BitAiTableBlock)second.Items[0].Blocks[0]).Rows[0]);
    }

    // The text is not what was parsed before it: nothing is taken again.
    [TestMethod]
    public void TextThatIsNotTheTextBeforeItGrownLongerIsParsedAfresh()
    {
        var parser = new BitAiIncrementalMarkdownParser();

        var first = (BitAiListBlock)parser.Parse("1. one\n2. two\n3. thr").Blocks[^1];
        var second = (BitAiListBlock)parser.Parse("1. one\n2. TWO\n3. three").Blocks[^1];

        Assert.AreNotSame(first.Items[0], second.Items[0]);
        Assert.AreEqual(BitAiMarkdownTreeDump.Of(BitAiMarkdownParser.Parse("1. one\n2. TWO\n3. three", isComplete: false)), BitAiMarkdownTreeDump.Of(parser.Parse("1. one\n2. TWO\n3. three")));

        parser.Parse("```js\nlet a;\nlet");
        var fenced = parser.Parse("```py\nx = 1\n");
        Assert.AreEqual("py", ((BitAiCodeBlock)fenced.Blocks[0]).Language);
        Assert.AreEqual("x = 1\n", ((BitAiCodeBlock)fenced.Blocks[0]).Code);
    }
}
