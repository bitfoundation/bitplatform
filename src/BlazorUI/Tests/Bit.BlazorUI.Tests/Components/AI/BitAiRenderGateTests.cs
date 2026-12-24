using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Bit.BlazorUI.Tests.Performance;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI;

/// <summary>
/// The views that render only when something they draw from changed: a pass that changes nothing draws nothing, and
/// every input still draws when it changes - the base's parameters and the attributes splatted on the view included,
/// which the base copies into one dictionary on every pass.
/// </summary>
[TestClass]
public class BitAiRenderGateTests : BitAiTestBase
{
    [TestMethod]
    public void ACodeBlockHandedWhatItDrewDrawsNothing()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "var x = 1;")
            .Add(c => c.Language, "csharp"));

        var renders = component.RenderCount;

        component.Render(p => p
            .Add(c => c.Code, "var x = 1;")
            .Add(c => c.Language, "csharp"));

        Assert.AreEqual(renders, component.RenderCount);
    }

    [TestMethod]
    public void ACodeBlockDrawsEachOfItsInputsAsItChanges()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "var x = 1;")
            .Add(c => c.Language, "csharp"));

        component.Render(p => p.Add(c => c.Code, "var y = 2;"));
        Assert.AreEqual("var y = 2;", component.Find("code").TextContent);

        component.Render(p => p.Add(c => c.Language, "js"));
        Assert.IsTrue(component.Find("code").ClassList.Contains("language-js"));

        component.Render(p => p.Add(c => c.FileName, "a.js"));
        Assert.AreEqual("a.js", component.Find(".bit-aicbv-lng").TextContent);

        component.Render(p => p.Add(c => c.ShowHeader, false));
        Assert.IsEmpty(component.FindAll(".bit-aicbv-hdr"));

        component.Render(p => p.Add(c => c.Classes, new BitAiCodeBlockViewClassStyles { Body = "my-body" }));
        Assert.IsTrue(component.Find(".bit-aicbv-bdy").ClassList.Contains("my-body"));
    }

    [TestMethod]
    public void ACodeBlockDrawsItsHighlightingAsItsStreamEnds()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "var x = 1;")
            .Add(c => c.Language, "csharp")
            .Add(c => c.Streaming, true));

        Assert.IsEmpty(component.FindAll("code span"));

        component.Render(p => p.Add(c => c.Streaming, false));

        Assert.IsNotEmpty(component.FindAll("code span"));
    }

    [TestMethod]
    public void ACodeBlockDrawsTheParametersOfTheBaseAsTheyChange()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p.Add(c => c.Code, "x"));

        component.Render(p => p.Add(c => c.Visibility, BitVisibility.Collapsed));
        StringAssert.Contains(component.Find(".bit-aicbv").GetAttribute("style"), "display:none");

        component.Render(p => p.Add(c => c.Class, "mine"));
        Assert.IsTrue(component.Find(".bit-aicbv").ClassList.Contains("mine"));

        component.Render(p => p.Add(c => c.Id, "the-block"));
        Assert.AreEqual("the-block", component.Find(".bit-aicbv").Id);

        component.Render(p => p.Add(c => c.Dir, BitDir.Rtl));
        Assert.AreEqual("rtl", component.Find(".bit-aicbv").GetAttribute("dir"));
    }

    [TestMethod]
    public void ACodeBlockDrawsAnAttributeSplattedOnItAsItChanges()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "x")
            .Add(c => c.HtmlAttributes, Attributes(("data-step", "1"))));

        var renders = component.RenderCount;

        component.Render(p => p.Add(c => c.Code, "x").Add(c => c.HtmlAttributes, Attributes(("data-step", "1"))));
        Assert.AreEqual(renders, component.RenderCount, "The same attribute, copied in again, draws nothing.");

        component.Render(p => p.Add(c => c.Code, "x").Add(c => c.HtmlAttributes, Attributes(("data-step", "2"))));
        Assert.AreEqual("2", component.Find(".bit-aicbv").GetAttribute("data-step"));

        component.Render(p => p.Add(c => c.Code, "x").Add(c => c.HtmlAttributes, Attributes(("data-step", "2"), ("title", "t"))));
        Assert.AreEqual("t", component.Find(".bit-aicbv").GetAttribute("title"));

        component.Render(p => p.Add(c => c.Code, "x").Add(c => c.HtmlAttributes, Attributes()));
        Assert.IsFalse(component.Find(".bit-aicbv").HasAttribute("data-step"));
    }

    [TestMethod]
    public void AMarkdownViewDrawsTheBaseAndItsAttributesAsTheyChange()
    {
        var document = BitAiMarkdownParser.Parse("hello");
        var component = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, document)
            .Add(c => c.HtmlAttributes, Attributes(("data-step", "1"))));

        var renders = component.RenderCount;

        component.Render(p => p.Add(c => c.Document, document).Add(c => c.HtmlAttributes, Attributes(("data-step", "1"))));
        Assert.AreEqual(renders, component.RenderCount);

        component.Render(p => p.Add(c => c.Document, document).Add(c => c.HtmlAttributes, Attributes(("data-step", "2"))));
        Assert.AreEqual("2", component.Find(".bit-aimdv").GetAttribute("data-step"));

        component.Render(p => p.Add(c => c.Document, document).Add(c => c.HtmlAttributes, Attributes(("data-step", "2"))).Add(c => c.Visibility, BitVisibility.Hidden));
        StringAssert.Contains(component.Find(".bit-aimdv").GetAttribute("style"), "visibility:hidden");

        component.Render(p => p.Add(c => c.Document, document).Add(c => c.HtmlAttributes, Attributes(("data-step", "2"))).Add(c => c.Class, "mine"));
        Assert.IsTrue(component.Find(".bit-aimdv").ClassList.Contains("mine"));
    }

    [TestMethod]
    public void AMessageDrawsTheBaseAndItsAttributesAsTheyChange()
    {
        var message = Assistant(new BitAiTextPart("hi"));
        var component = RenderComponent<BitAiChatMessage>(p => p
            .Add(c => c.Message, message)
            .Add(c => c.HtmlAttributes, Attributes(("data-step", "1"))));

        var renders = component.RenderCount;

        component.Render(p => p.Add(c => c.Message, message).Add(c => c.HtmlAttributes, Attributes(("data-step", "1"))));
        Assert.AreEqual(renders, component.RenderCount);

        component.Render(p => p.Add(c => c.Message, message).Add(c => c.HtmlAttributes, Attributes(("data-step", "2"))));
        Assert.AreEqual("2", component.Find("article.bit-aicms").GetAttribute("data-step"));

        component.Render(p => p.Add(c => c.Message, message).Add(c => c.HtmlAttributes, Attributes(("data-step", "2"))).Add(c => c.Visibility, BitVisibility.Collapsed));
        StringAssert.Contains(component.Find("article.bit-aicms").GetAttribute("style"), "display:none");
    }

    [TestMethod]
    public async Task ScrollingAwayFromTheNewestMessageAndBackDrawsTheButtonAlone()
    {
        Interactive();
        var session = new BitAiChatSession(new SilentTransport(), options: new BitAiChatSessionOptions { Pacing = null });

        for (var i = 0; i < 3; i++)
        {
            session.Conversation.AddMessage(BitAiRole.User, $"Question {i}");
            session.Conversation.AddMessage(BitAiRole.Assistant, $"Answer **{i}**");
        }

        var chat = RenderComponent<BitAiChat>(p => p.Add(c => c.Session, session));
        var list = chat.FindComponent<BitAiMessageList>();

        using var log = RenderLog.Start(Renderer, chat);

        await list.InvokeAsync(() => list.Instance._OnPinnedChange(false));
        chat.WaitForAssertion(() => Assert.IsNotNull(chat.Find(".bit-aicht-ftr > .bit-aistl")));

        await list.InvokeAsync(() => list.Instance._OnPinnedChange(true));
        chat.WaitForAssertion(() => Assert.IsEmpty(chat.FindAll(".bit-aistl")));

        Assert.AreEqual(0, log.Root, "The chat is not drawn for the pin.");
        Assert.AreEqual(0, log.Of<BitAiMessageList>(), "Nor is the list.");
        Assert.AreEqual(0, log.Of<BitAiChatMessage>(), "Nor is any message.");
        Assert.AreEqual(2, log.PerInstance(typeof(BitAiScrollToLatest)).Single().Renders, "The button is drawn as it shows and as it goes.");

        // The next render of the chat hands the button what it shows already.
        chat.Render(p => p.Add(c => c.Placeholder, "Ask"));
        Assert.IsEmpty(chat.FindAll(".bit-aistl"));

        await session.DisposeAsync();
    }

    [TestMethod]
    public void ACodeBlockDrawsTheOptionsAsTheyChange()
    {
        var host = RenderComponent<BitAiOptionsProvider>(p => p
            .Add(c => c.UiOptions, BitAiUiOptions.Default)
            .AddChildContent<BitAiCodeBlockView>(c => c.Add(b => b.Code, "a\nb")));

        Assert.IsEmpty(host.FindAll(".bit-aicbv-lin"));
        Assert.IsNotEmpty(host.FindAll(".bit-aicbv-hdr button"));

        host.Render(p => p.Add(c => c.UiOptions, BitAiUiOptions.Default with { ShowLineNumbers = true, ShowCodeCopy = false }));

        Assert.HasCount(2, host.FindAll(".bit-aicbv-lin"));
        Assert.IsEmpty(host.FindAll(".bit-aicbv-hdr button"));
    }

    // The blocks of a streamed document are drawn each by a host of its own, which draws it again only when its block
    // changed. The caret follows the text from block to block, leaving the one it was in, and goes once the text is
    // done.
    [TestMethod]
    public void TheCaretLeavesABlockForTheNextAndGoesWhenTheTextIsDone()
    {
        var parser = new BitAiIncrementalMarkdownParser();
        var component = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, parser.Parse("First words"))
            .Add(c => c.ShowCaret, true));

        Assert.HasCount(1, component.FindAll(".bit-aimdv-par > .bit-aimdv-crt"));

        component.Render(p => p.Add(c => c.Document, parser.Parse("First words\n\nSecond")).Add(c => c.ShowCaret, true));

        var paragraphs = component.FindAll(".bit-aimdv-par");
        Assert.HasCount(2, paragraphs);
        Assert.IsEmpty(paragraphs[0].QuerySelectorAll(".bit-aimdv-crt"));
        Assert.HasCount(1, paragraphs[1].QuerySelectorAll(".bit-aimdv-crt"));

        component.Render(p => p.Add(c => c.Document, parser.Parse("First words\n\nSecond\n\nThird", isComplete: true)).Add(c => c.ShowCaret, false));

        Assert.HasCount(3, component.FindAll(".bit-aimdv-par"));
        Assert.IsEmpty(component.FindAll(".bit-aimdv-crt"));
    }

    // Each task checkbox is named by an id numbered through the whole document, so a block drawn on its own goes on
    // from the items of the blocks before it, which are not drawn again.
    [TestMethod]
    public void TheTaskItemsOfAStreamedBlockGoOnFromTheBlocksBeforeIt()
    {
        var parser = new BitAiIncrementalMarkdownParser();
        const string finished = "- [ ] one\n- [x] two\n\nBetween them.\n\n";

        var component = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, parser.Parse(finished + "- [ ] three"))
            .Add(c => c.ShowCaret, true));

        component.Render(p => p.Add(c => c.Document, parser.Parse(finished + "- [ ] three\n- [ ] four")).Add(c => c.ShowCaret, true));

        var ids = component.FindAll(".bit-aimdv-chk").Select(c => c.GetAttribute("aria-labelledby")!).ToList();
        var id = ids[0][..^"-tk-0".Length];

        CollectionAssert.AreEqual(new[] { $"{id}-tk-0", $"{id}-tk-1", $"{id}-tk-2", $"{id}-tk-3" }, ids);
        Assert.IsTrue(ids.All(i => component.FindAll($"[id='{i}']").Count == 1));
    }

    // What every block reads beside its own content - the parts' classes, the citations, the options - reaches the blocks
    // the document kept, which are not drawn again for the text that follows them.
    [TestMethod]
    public void AKeptBlockDrawsWhatTheViewHandsEveryBlockAsItChanges()
    {
        var parser = new BitAiIncrementalMarkdownParser();
        const string finished = "Cited [1] here.\n\nAnd [1] there.\n\n";
        var one = new BitAiCitation("c1", new BitAiCitationSource("s1", "One")) { Number = 1 };
        var other = new BitAiCitation("c9", new BitAiCitationSource("s9", "Other")) { Number = 1 };

        var component = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, parser.Parse(finished + "Tail"))
            .Add(c => c.ShowCaret, true)
            .Add(c => c.Citations, new[] { one }));

        var kept = parser.Parse(finished + "Tail more");
        Assert.AreEqual(2, parser.StableBlockCount, "The finished paragraphs are kept as they were.");

        component.Render(p => p.Add(c => c.Document, kept).Add(c => c.ShowCaret, true).Add(c => c.Citations, new[] { one })
                               .Add(c => c.Classes, new BitAiMarkdownViewClassStyles { Paragraph = "mine" }));

        Assert.IsTrue(component.FindAll(".bit-aimdv-par").All(p => p.ClassList.Contains("mine")));

        component.Render(p => p.Add(c => c.Document, kept).Add(c => c.ShowCaret, true).Add(c => c.Citations, new[] { other })
                               .Add(c => c.Classes, (BitAiMarkdownViewClassStyles?)null));

        Assert.IsTrue(component.FindComponents<BitAiCitationMarker>().All(m => ReferenceEquals(m.Instance.Citation, other)));
        Assert.IsFalse(component.FindAll(".bit-aimdv-par").Any(p => p.ClassList.Contains("mine")));
    }

    [TestMethod]
    public void AKeptBlockDrawsTheOptionsAsTheyChange()
    {
        var parser = new BitAiIncrementalMarkdownParser();
        const string finished = "Cited [1] here.\n\nAnd [1] there.\n\n";
        var citations = new[] { new BitAiCitation("c1", new BitAiCitationSource("s1", "One")) { Number = 1 } };
        var first = parser.Parse(finished + "Tail");
        var kept = parser.Parse(finished + "Tail more");

        var host = RenderComponent<BitAiOptionsProvider>(p => p
            .Add(c => c.UiOptions, BitAiUiOptions.Default)
            .AddChildContent<BitAiMarkdownView>(v => v.Add(c => c.Document, first).Add(c => c.ShowCaret, true).Add(c => c.Citations, citations)));

        host.Render(p => p
            .Add(c => c.UiOptions, BitAiUiOptions.Default)
            .AddChildContent<BitAiMarkdownView>(v => v.Add(c => c.Document, kept).Add(c => c.ShowCaret, true).Add(c => c.Citations, citations)));

        Assert.HasCount(2, host.FindComponents<BitAiCitationMarker>());

        host.Render(p => p
            .Add(c => c.UiOptions, BitAiUiOptions.Default with { InlineCitations = false })
            .AddChildContent<BitAiMarkdownView>(v => v.Add(c => c.Document, kept).Add(c => c.ShowCaret, true).Add(c => c.Citations, citations)));

        Assert.IsEmpty(host.FindComponents<BitAiCitationMarker>());
        StringAssert.Contains(host.FindAll(".bit-aimdv-par")[0].TextContent, "[1]");
    }

    // The block still being written is parsed again on every frame, into new nodes, but a formula or a chip of it is
    // handed to the app's renderer again only when what the renderer is handed changed.
    [TestMethod]
    public void TheRenderersOfTheBlockBeingWrittenDrawWhatTheyAreHandedOnce()
    {
        var drawn = new List<string>();
        Renderers.MathRenderer = context => builder =>
        {
            drawn.Add(context.Expression);
            builder.AddContent(0, context.Expression);
        };
        Renderers.CitationRenderer = context => builder =>
        {
            drawn.Add($"[{context.Citation.Number}]");
            builder.AddContent(0, $"<{context.Citation.Number}>");
        };

        var citations = new[] { new BitAiCitation("c1", new BitAiCitationSource("s1", "One")) { Number = 1 } };
        var parser = new BitAiIncrementalMarkdownParser();
        var text = "So $a$ and $b$, as [1] says";

        var component = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, parser.Parse(text))
            .Add(c => c.ShowCaret, true)
            .Add(c => c.Citations, citations));

        CollectionAssert.AreEqual(new[] { "a", "b", "[1]" }, drawn);

        for (var i = 0; i < 5; i++)
        {
            text += $" more{i}";
            component.Render(p => p.Add(c => c.Document, parser.Parse(text)).Add(c => c.ShowCaret, true).Add(c => c.Citations, citations));
        }

        StringAssert.Contains(component.Markup, "more4");
        CollectionAssert.AreEqual(new[] { "a", "b", "[1]" }, drawn, "Nothing a renderer was handed changed.");

        text += " and $c$";
        component.Render(p => p.Add(c => c.Document, parser.Parse(text)).Add(c => c.ShowCaret, true).Add(c => c.Citations, citations));

        CollectionAssert.AreEqual(new[] { "a", "b", "[1]", "c" }, drawn, "Only the new formula is drawn.");
    }

    // The renderer is part of what is compared: a registry changed in place reaches the block being written on its next
    // frame, though the formula it is handed is the same.
    [TestMethod]
    public void TheBlockBeingWrittenDrawsARendererThatReplacedTheOneBefore()
    {
        Renderers.MathRenderer = context => builder => builder.AddContent(0, $"first:{context.Expression}");

        var parser = new BitAiIncrementalMarkdownParser();
        var component = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, parser.Parse("So $a$"))
            .Add(c => c.ShowCaret, true));

        StringAssert.Contains(component.Markup, "first:a");

        Renderers.MathRenderer = context => builder => builder.AddContent(0, $"second:{context.Expression}");
        component.Render(p => p.Add(c => c.Document, parser.Parse("So $a$ again")).Add(c => c.ShowCaret, true));

        StringAssert.Contains(component.Markup, "second:a");
        Assert.DoesNotContain("first:a", component.Markup);
    }

    // What a renderer is handed changing is also what tries a renderer that failed on a partial value again: an open
    // fence it cannot draw yet leaves the notice, which the closed fence replaces.
    [TestMethod]
    public void ARendererThatFailedOnAPartialValueDrawsOnceTheValueIsComplete()
    {
        Renderers.RegisterCodeLanguage("chart", context => builder =>
        {
            if (context.IsStreaming) throw new InvalidOperationException("not yet");

            builder.AddContent(0, $"chart of {context.Code.Trim()}");
        });

        var parser = new BitAiIncrementalMarkdownParser();
        var component = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, parser.Parse("```chart\n1 2"))
            .Add(c => c.ShowCaret, true));

        Assert.HasCount(1, component.FindAll(".bit-airbd"));

        component.Render(p => p.Add(c => c.Document, parser.Parse("```chart\n1 2 3")).Add(c => c.ShowCaret, true));
        Assert.HasCount(1, component.FindAll(".bit-airbd"));

        component.Render(p => p.Add(c => c.Document, parser.Parse("```chart\n1 2 3\n```", isComplete: true)).Add(c => c.ShowCaret, false));

        Assert.IsEmpty(component.FindAll(".bit-airbd"));
        StringAssert.Contains(component.Markup, "chart of 1 2 3");
    }

    // Each item of a list is drawn by a host of its own, and the items the text has moved past are not drawn again. The
    // caret still moves on to the item being written, and the checkboxes - nested ones included - are still numbered
    // through the whole document.
    [TestMethod]
    public void TheCaretAndTheTaskIdsFollowTheItemsOfAStreamedList()
    {
        var parser = new BitAiIncrementalMarkdownParser();
        const string start = "- [ ] one\n- [x] two\n  - [ ] two a\n- [ ] thr";

        var component = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, parser.Parse(start))
            .Add(c => c.ShowCaret, true));

        component.Render(p => p.Add(c => c.Document, parser.Parse(start + "ee\n- [ ] four\n\n- [ ] fi")).Add(c => c.ShowCaret, true));

        var ids = component.FindAll(".bit-aimdv-chk").Select(c => c.GetAttribute("aria-labelledby")!).ToList();
        var id = ids[0][..^"-tk-0".Length];

        CollectionAssert.AreEqual(Enumerable.Range(0, 6).Select(i => $"{id}-tk-{i}").ToList(), ids);
        Assert.IsTrue(ids.All(i => component.FindAll($"[id='{i}']").Count == 1));

        var caret = component.Find(".bit-aimdv-crt");
        StringAssert.Contains(caret.ParentElement!.TextContent, "fi");
        Assert.HasCount(1, component.FindAll(".bit-aimdv-crt"));
    }

    [TestMethod]
    public void AKeptListItemDrawsTheClassesOfItsPartAsTheyChange()
    {
        var parser = new BitAiIncrementalMarkdownParser();

        var component = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, parser.Parse("1. one\n2. two\n3. th"))
            .Add(c => c.ShowCaret, true));

        component.Render(p => p.Add(c => c.Document, parser.Parse("1. one\n2. two\n3. three")).Add(c => c.ShowCaret, true)
                               .Add(c => c.Classes, new BitAiMarkdownViewClassStyles { ListItem = "mine" }));

        Assert.IsTrue(component.FindAll("li").All(li => li.ClassList.Contains("mine")));
    }

    // Each block of a quote is drawn by a host of its own, as each list item is. The caret still moves on to the block
    // being written, the checkboxes are still numbered through the whole document, and the markup is what a view
    // drawing the document at once draws.
    [TestMethod]
    public void TheCaretAndTheTaskIdsFollowTheBlocksOfAStreamedQuote()
    {
        var parser = new BitAiIncrementalMarkdownParser();
        const string start = "- [ ] before\n\n> - [ ] one\n> - [x] two\n>\n> Middle.\n>\n> - [ ] thr";

        var component = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, parser.Parse(start))
            .Add(c => c.ShowCaret, true));

        var text = start + "ee\n>\n> > - [ ] four\n>\n> Last wo";
        var document = parser.Parse(text);
        component.Render(p => p.Add(c => c.Document, document).Add(c => c.ShowCaret, true));

        var ids = component.FindAll(".bit-aimdv-chk").Select(c => c.GetAttribute("aria-labelledby")!).ToList();
        var id = ids[0][..^"-tk-0".Length];

        CollectionAssert.AreEqual(Enumerable.Range(0, 5).Select(i => $"{id}-tk-{i}").ToList(), ids);
        Assert.IsTrue(ids.All(i => component.FindAll($"[id='{i}']").Count == 1));

        var caret = component.Find(".bit-aimdv-crt");
        StringAssert.Contains(caret.ParentElement!.TextContent, "Last wo");
        Assert.HasCount(1, component.FindAll(".bit-aimdv-crt"));

        var once = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, BitAiMarkdownParser.Parse(text, isComplete: false))
            .Add(c => c.ShowCaret, true));
        Assert.AreEqual(Comparable(once), Comparable(component));
    }

    // Each row of a table is drawn by a host of its own: the rows the text has moved past - their chips here - are not
    // drawn again, and the table is what a view drawing the document at once draws.
    [TestMethod]
    public void TheRowsOfAStreamedTableTheTextHasMovedPastAreNotDrawnAgain()
    {
        var citations = new[] { new BitAiCitation("c1", new BitAiCitationSource("s1", "One")) { Number = 1 } };
        var parser = new BitAiIncrementalMarkdownParser();
        var text = "| a | b |\n|:-:|--:|\n" + string.Concat(Enumerable.Range(1, 5).Select(i => $"| {i} | see [1] |\n")) + "| 6 | x";

        var component = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, parser.Parse(text))
            .Add(c => c.ShowCaret, true)
            .Add(c => c.Citations, citations));

        var chips = component.FindComponents<BitAiCitationMarker>();
        Assert.HasCount(5, chips);
        var renders = chips.Select(c => c.RenderCount).ToList();

        for (var i = 0; i < 3; i++)
        {
            text += $" more{i}";
            component.Render(p => p.Add(c => c.Document, parser.Parse(text)).Add(c => c.ShowCaret, true).Add(c => c.Citations, citations));
        }

        CollectionAssert.AreEqual(renders, chips.Select(c => c.RenderCount).ToList(), "The finished rows were drawn again.");
        StringAssert.Contains(component.Markup, "more2");

        var once = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, BitAiMarkdownParser.Parse(text, isComplete: false))
            .Add(c => c.ShowCaret, true)
            .Add(c => c.Citations, citations));
        Assert.AreEqual(Comparable(once), Comparable(component));
    }

    // What every row reads beside its own cells - the classes of the view, the direction of its text - reaches the rows the
    // document kept, which are not drawn again for the text that follows them.
    [TestMethod]
    public void AKeptRowAndAKeptBlockOfAQuoteDrawWhatTheViewHandsThemAsItChanges()
    {
        var parser = new BitAiIncrementalMarkdownParser();
        const string text = "> one\n>\n> two\n\n| a |\n|---|\n| 1 |\n| 2";

        var component = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, parser.Parse(text))
            .Add(c => c.ShowCaret, true));

        var kept = parser.Parse(text + " |\n| 3");

        component.Render(p => p.Add(c => c.Document, kept).Add(c => c.ShowCaret, true)
                               .Add(c => c.Classes, new BitAiMarkdownViewClassStyles { Paragraph = "mine" }));

        Assert.IsTrue(component.FindAll(".bit-aimdv-quo .bit-aimdv-par").All(p => p.ClassList.Contains("mine")));

        component.Render(p => p.Add(c => c.Document, kept).Add(c => c.ShowCaret, true).Add(c => c.Dir, BitDir.Rtl).Add(c => c.Classes, (BitAiMarkdownViewClassStyles?)null));

        Assert.IsTrue(component.FindAll(".bit-aimdv-tdc").All(td => td.GetAttribute("dir") is null), "An explicit Dir is inherited by every cell.");
        Assert.IsFalse(component.FindAll(".bit-aimdv-par").Any(p => p.ClassList.Contains("mine")));
    }

    private const string EveryBlock =
        "# Title\n\nSome *text* with [1] and a note[^1].\n\n- [ ] one\n- [x] two\n  - [ ] two a\n\n> - [ ] quoted\n>\n> > deeper\n\n" +
        "| a | b |\n|:-:|--:|\n| 1 | [1] |\n| 2 | y |\n\n```csharp\nvar x = 1;\n```\n\n1. first\n2. second\n\nLast [1].\n\n[^1]: The note.\n";

    private static readonly System.Type BlockHost = typeof(BitAiMarkdownView).Assembly.GetType("Bit.BlazorUI.BitAiMarkdownBlockHost")!;

    private static int Hosts(IRenderedComponent<BitAiMarkdownView> view) =>
        view.FindComponents<IComponent>().Count(c => c.Instance.GetType() == BlockHost);

    // A host is a component, and one per block, list item and table row costs more than what it draws, so a document that
    // is complete as the view is first handed it has none - and shows what a view that streamed it to its end does.
    [TestMethod]
    public void ADocumentThatWasCompleteFromTheStartIsDrawnWithoutHosts()
    {
        var citations = new[] { new BitAiCitation("c1", new BitAiCitationSource("s1", "One")) { Number = 1 } };
        var once = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, BitAiMarkdownParser.Parse(EveryBlock))
            .Add(c => c.Citations, citations));

        Assert.AreEqual(0, Hosts(once));

        var parser = new BitAiIncrementalMarkdownParser();
        var streamed = RenderComponent<BitAiMarkdownView>(p => p
            .Add(c => c.Document, parser.Parse(EveryBlock[..40]))
            .Add(c => c.ShowCaret, true)
            .Add(c => c.Citations, citations));

        for (var length = 50; length < EveryBlock.Length; length += 10)
        {
            streamed.Render(p => p.Add(c => c.Document, parser.Parse(EveryBlock[..length])).Add(c => c.ShowCaret, true).Add(c => c.Citations, citations));
        }

        var chip = streamed.FindComponents<BitAiCitationMarker>()[0].Instance;
        streamed.Render(p => p.Add(c => c.Document, parser.Parse(EveryBlock, isComplete: true)).Add(c => c.ShowCaret, false).Add(c => c.Citations, citations));

        Assert.IsGreaterThan(0, Hosts(streamed), "The hosts stay once the text is done, or every element would be replaced.");
        Assert.AreSame(chip, streamed.FindComponents<BitAiCitationMarker>()[0].Instance);
        Assert.AreEqual(Comparable(once), Comparable(streamed));
        Assert.HasCount(4, once.FindAll(".bit-aimdv-chk"));
        Assert.HasCount(4, once.FindAll(".bit-aimdv-chk").Select(c => c.GetAttribute("aria-labelledby")).Distinct().ToList());
    }

    // A view of a complete document that is handed one being written (a reply generated again) has hosts from then on.
    [TestMethod]
    public void AViewOfACompleteDocumentHandedOneBeingWrittenDrawsItAsAStreamedOne()
    {
        var view = RenderComponent<BitAiMarkdownView>(p => p.Add(c => c.Document, BitAiMarkdownParser.Parse(EveryBlock)));
        var parser = new BitAiIncrementalMarkdownParser();

        view.Render(p => p.Add(c => c.Document, parser.Parse("- [ ] one\n- tw")).Add(c => c.ShowCaret, true));

        Assert.AreEqual(3, Hosts(view), "The list and its two items.");
        Assert.HasCount(1, view.FindAll(".bit-aimdv-crt"));
        Assert.HasCount(1, view.FindAll(".bit-aimdv-chk"));
        Assert.IsEmpty(view.FindAll("table"));

        view.Render(p => p.Add(c => c.Document, parser.Parse("- [ ] one\n- two", isComplete: true)).Add(c => c.ShowCaret, false));

        var once = RenderComponent<BitAiMarkdownView>(p => p.Add(c => c.Document, BitAiMarkdownParser.Parse("- [ ] one\n- two")));
        Assert.AreEqual(Comparable(once), Comparable(view));
    }

    // While a code block streams, its code is drawn a line at a time; what it shows is the code all the same.
    [TestMethod]
    public void AStreamedCodeBlockShowsItsCodeAsItGrows()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "let a;\nlet")
            .Add(c => c.Streaming, true));

        Assert.AreEqual("let a;\nlet", component.Find("code").TextContent);

        component.Render(p => p.Add(c => c.Code, "let a;\nlet b;\nlet c").Add(c => c.Streaming, true));
        Assert.AreEqual("let a;\nlet b;\nlet c", component.Find("code").TextContent);

        component.Render(p => p.Add(c => c.Code, "other\n").Add(c => c.Streaming, true));
        Assert.AreEqual("other\n", component.Find("code").TextContent);

        component.Render(p => p.Add(c => c.Code, "other\r\nend").Add(c => c.Streaming, false));
        Assert.AreEqual("other\nend", component.Find("code").TextContent);
    }

    // The markup of a view, with what tells two views apart - their ids, and those of their handlers and element references - taken out.
    private static string Comparable(IRenderedComponent<BitAiMarkdownView> view) =>
        System.Text.RegularExpressions.Regex.Replace(view.Markup.Replace(view.Instance.UniqueId, "id"), "blazor:[A-Za-z:]+=\"[^\"]*\"", string.Empty);

    private static Dictionary<string, object> Attributes(params (string Name, object Value)[] attributes) =>
        attributes.ToDictionary(a => a.Name, a => a.Value);

    private sealed class SilentTransport : IBitAiTransport
    {
        public async IAsyncEnumerable<BitAiEvent> StreamAsync(BitAiRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            yield return new BitAiMessageStartedEvent();
            yield return new BitAiMessageCompletedEvent();
            await Task.CompletedTask;
        }
    }
}
