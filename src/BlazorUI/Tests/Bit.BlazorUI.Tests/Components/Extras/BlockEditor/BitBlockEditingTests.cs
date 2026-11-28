using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.BlockEditor;

/// <summary>
/// The structure edits of BitBlockEditor (BitBlockEditing) and its .NET history (BitBlockEditorHistory), on documents
/// built in code: what each edit leaves, where it puts the caret, which hosts it rewrites, and that it shares the blocks
/// it did not touch.
/// </summary>
[TestClass]
public class BitBlockEditingTests
{
    private static readonly Dictionary<string, BitBlockType> Registry = BitBlockTypes.Resolve(null);

    private static BitBlock P(string id, string text = "") => new() { Id = id, Type = "paragraph", Text = text };

    private static BitBlock H(string id, string text, int level = 2)
        => new() { Id = id, Type = "heading", Text = text, Props = new Dictionary<string, string> { ["level"] = level.ToString(System.Globalization.CultureInfo.InvariantCulture) } };

    private static BitBlock Li(string id, string text, string? style = null, params BitBlock[] children)
        => new()
        {
            Id = id,
            Type = "listItem",
            Text = text,
            Props = style is null ? null! : new Dictionary<string, string> { ["style"] = style },
            Children = children
        };

    private static BitBlock Code(string id, string text) => new() { Id = id, Type = "code", Text = text };

    private static BitBlock Hr(string id) => new() { Id = id, Type = "divider" };

    // The document as type:text pairs, nested in brackets, for comparing shapes at a glance.
    private static string Shape(IReadOnlyList<BitBlock> blocks)
        => string.Join(" | ", blocks.Select(b => $"{b.Type}:{b.Text}" + (b.Children.Count > 0 ? $" [{Shape(b.Children)}]" : "")));

    [TestMethod]
    public void SplitShouldKeepTheFirstHalfAndPutTheCaretAtTheStartOfTheSecond()
    {
        var blocks = new[] { P("a", "one"), P("b", "<b>hello</b> world") };

        var edit = BitBlockEditing.Split(blocks, Registry, "b", "<b>hel</b>", "<b>lo</b> world");

        Assert.AreEqual("paragraph:one | paragraph:<b>hel</b> | paragraph:<b>lo</b> world", Shape(edit.Blocks));
        Assert.AreEqual("b", edit.Blocks[1].Id);
        Assert.AreEqual(new BitBlockCaret(edit.Blocks[2].Id, 0), edit.Caret);
        Assert.AreSame(blocks[0], edit.Blocks[0], "A block the edit did not touch is the same instance.");
        Assert.AreEqual(0, edit.Rewritten.Count, "The host already shows the first half; nothing is written into it again.");
    }

    [TestMethod]
    public void SplitAtTheEndOfAHeadingShouldOpenAParagraph()
    {
        var edit = BitBlockEditing.Split([H("h", "Title", 1)], Registry, "h", "Title", "");

        Assert.AreEqual("heading:Title | paragraph:", Shape(edit.Blocks));
        Assert.AreEqual(0, edit.Blocks[1].Props.Count);
    }

    [TestMethod]
    public void SplitInTheMiddleOfAHeadingShouldKeepTheLevel()
    {
        var edit = BitBlockEditing.Split([H("h", "TwoWords", 3)], Registry, "h", "Two", "Words");

        Assert.AreEqual("heading:Two | heading:Words", Shape(edit.Blocks));
        Assert.AreEqual("3", edit.Blocks[1].GetProp("level"));
    }

    [TestMethod]
    public void SplitOfATaskShouldMakeAnUncheckedTaskThatTakesTheChildren()
    {
        var task = Li("t", "parent", "task", Li("c", "child", "task")).WithProp("checked", "true");

        var edit = BitBlockEditing.Split([task], Registry, "t", "parent", "");

        Assert.AreEqual("listItem:parent | listItem: [listItem:child]", Shape(edit.Blocks));
        Assert.AreEqual("true", edit.Blocks[0].GetProp("checked"));
        Assert.IsNull(edit.Blocks[1].GetProp("checked"));
        Assert.AreEqual("task", edit.Blocks[1].GetProp("style"));
    }

    [TestMethod]
    public void EnterOnAnEmptyTopLevelItemShouldTurnItIntoAParagraph()
    {
        var edit = BitBlockEditing.Split([Li("a", "one"), Li("b", "")], Registry, "b", "", "");

        Assert.AreEqual("listItem:one | paragraph:", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret("b", 0), edit.Caret);
    }

    [TestMethod]
    public void EnterOnAnEmptyNestedItemShouldBringItOutOneLevel()
    {
        var blocks = new[] { Li("a", "one", null, Li("b", "two"), Li("c", ""), Li("d", "four")) };

        var edit = BitBlockEditing.Split(blocks, Registry, "c", "", "");

        Assert.AreEqual("listItem:one [listItem:two] | listItem: [listItem:four]", Shape(edit.Blocks),
                        "The item comes out after its parent and the items after it stay under it.");
    }

    [TestMethod]
    public void EnterOnAnEmptyQuoteShouldTurnItIntoAParagraph()
    {
        var quote = new BitBlock { Id = "q", Type = "quote" };

        var edit = BitBlockEditing.Split([quote], Registry, "q", "", "");

        Assert.AreEqual("paragraph:", Shape(edit.Blocks));
    }

    [TestMethod]
    public void BackspaceShouldJoinAParagraphToTheBlockBeforeIt()
    {
        var edit = BitBlockEditing.MergeBackward([P("a", "<b>one</b>"), P("b", "<b>two</b> three")], Registry, "b");

        Assert.AreEqual("paragraph:<b>onetwo</b> three", Shape(edit.Blocks), "The marks that meet are merged into one.");
        Assert.AreEqual(new BitBlockCaret("a", 3), edit.Caret);
        CollectionAssert.AreEqual(new[] { "a" }, edit.Rewritten.ToArray());
    }

    [TestMethod]
    public void BackspaceShouldJoinAParagraphToTheLastItemOfANestedListBeforeIt()
    {
        var blocks = new BitBlock[] { Li("a", "one", null, Li("b", "two")), P("p", "three") };

        var edit = BitBlockEditing.MergeBackward(blocks, Registry, "p");

        Assert.AreEqual("listItem:one [listItem:twothree]", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret("b", 3), edit.Caret);
    }

    [TestMethod]
    public void BackspaceShouldTurnAHeadingQuoteOrTopLevelItemIntoAParagraph()
    {
        foreach (var block in new[] { H("x", "t"), new BitBlock { Id = "x", Type = "quote", Text = "t" }, Li("x", "t") })
        {
            var edit = BitBlockEditing.MergeBackward([P("a", "before"), block], Registry, "x");

            Assert.AreEqual("paragraph:before | paragraph:t", Shape(edit.Blocks), block.Type);
            Assert.AreEqual(new BitBlockCaret("x", 0), edit.Caret);
            Assert.AreEqual(0, edit.Rewritten.Count, "The text keeps its form, so the host is left as the user sees it.");
        }
    }

    [TestMethod]
    public void BackspaceOnAnItemWithChildrenTurnedIntoAParagraphShouldLiftTheChildren()
    {
        var edit = BitBlockEditing.MergeBackward([Li("a", "one", null, Li("b", "two"))], Registry, "a");

        Assert.AreEqual("paragraph:one | listItem:two", Shape(edit.Blocks));
    }

    [TestMethod]
    public void BackspaceAfterADividerShouldRemoveTheDivider()
    {
        var edit = BitBlockEditing.MergeBackward([P("a", "one"), Hr("d"), P("b", "two")], Registry, "b");

        Assert.AreEqual("paragraph:one | paragraph:two", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret("b", 0), edit.Caret);
    }

    [TestMethod]
    public void BackspaceAtTheStartOfTheDocumentShouldChangeNothing()
    {
        var blocks = new[] { P("a", "one") };

        var edit = BitBlockEditing.MergeBackward(blocks, Registry, "a");

        Assert.AreSame(blocks, edit.Blocks);
        Assert.AreEqual(new BitBlockCaret("a", 0), edit.Caret);
    }

    [TestMethod]
    public void BackspaceShouldNeverJoinIntoABlockOfAnUnknownType()
    {
        var unknown = new BitBlock { Id = "u", Type = "callout", Text = "kept" };
        var blocks = new[] { unknown, P("b", "two") };

        var edit = BitBlockEditing.MergeBackward(blocks, Registry, "b");

        Assert.AreSame(blocks, edit.Blocks);
    }

    [TestMethod]
    public void BackspaceShouldJoinAParagraphIntoCodeAsPlainText()
    {
        var edit = BitBlockEditing.MergeBackward([Code("c", "let x "), P("p", "= <b>1</b>")], Registry, "p");

        Assert.AreEqual("code:let x = 1", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret("c", 6), edit.Caret);
    }

    [TestMethod]
    public void DeleteAtTheEndShouldJoinTheNextBlockAndLiftItsChildren()
    {
        var blocks = new BitBlock[] { P("a", "one"), Li("b", "two", null, Li("c", "three")) };

        var edit = BitBlockEditing.MergeForward(blocks, Registry, "a");

        Assert.AreEqual("paragraph:onetwo | listItem:three", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret("a", 3), edit.Caret);
    }

    [TestMethod]
    public void DeleteAtTheEndShouldRemoveADividerAfterIt()
    {
        var edit = BitBlockEditing.MergeForward([P("a", "one"), Hr("d"), P("b", "two")], Registry, "a");

        Assert.AreEqual("paragraph:one | paragraph:two", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret("a", 3), edit.Caret);
    }

    [TestMethod]
    public void DeleteAtTheEndOfAnItemShouldJoinItsFirstChild()
    {
        var edit = BitBlockEditing.MergeForward([Li("a", "one", null, Li("b", "two", null, Li("c", "three")))], Registry, "a");

        Assert.AreEqual("listItem:onetwo [listItem:three]", Shape(edit.Blocks));
    }

    [TestMethod]
    [DataRow("heading:1", "heading", "level", "1")]
    [DataRow("heading:7", "heading", "level", "2")]
    [DataRow("listItem:ordered", "listItem", "style", "ordered")]
    [DataRow("listItem:task", "listItem", "style", "task")]
    [DataRow("code:c#", "code", "language", "c#")]
    public void ParseTargetShouldReadTheTypeAndItsProp(string target, string type, string prop, string value)
    {
        var (parsedType, props) = BitBlockEditing.ParseTarget(target);

        Assert.AreEqual(type, parsedType);
        Assert.AreEqual(value, props![prop]);
    }

    [TestMethod]
    public void ParseTargetShouldReadACheckedTaskAndATypeWithNoArgument()
    {
        var (_, task) = BitBlockEditing.ParseTarget("listItem:task-checked");
        var (type, props) = BitBlockEditing.ParseTarget("quote");

        Assert.AreEqual("true", task!["checked"]);
        Assert.AreEqual("quote", type);
        Assert.IsNull(props);
    }

    [TestMethod]
    public void TurnIntoAHeadingShouldKeepTheTextAfterTheShortcut()
    {
        var (type, props) = BitBlockEditing.ParseTarget("heading:1");

        var edit = BitBlockEditing.TurnInto([P("a", "# Title")], Registry, "a", type, props, "Title");

        Assert.AreEqual("heading:Title", Shape(edit.Blocks));
        Assert.AreEqual("1", edit.Blocks[0].GetProp("level"));
        Assert.AreEqual("a", edit.Blocks[0].Id, "The block keeps its id.");
        Assert.AreEqual(new BitBlockCaret("a", 0), edit.Caret);
        Assert.AreEqual(0, edit.Rewritten.Count, "The script already left the rest in the host; writing it again would drop what is typed meanwhile.");
    }

    [TestMethod]
    public void TurnIntoCodeShouldKeepThePlainTextAndBackShouldKeepTheLines()
    {
        var toCode = BitBlockEditing.TurnInto([P("a", "<b>x</b><br>y &amp; z")], Registry, "a", "code", null, null);
        var back = BitBlockEditing.TurnInto(toCode.Blocks, Registry, "a", "paragraph", null, null);

        Assert.AreEqual("code:x\ny & z", Shape(toCode.Blocks));
        Assert.AreEqual("paragraph:x<br>y &amp; z", Shape(back.Blocks));
    }

    [TestMethod]
    public void TurnIntoADividerShouldPutTheRestIntoAParagraphAfterIt()
    {
        var edit = BitBlockEditing.TurnInto([P("a", "---after")], Registry, "a", "divider", null, "after");

        Assert.AreEqual("divider: | paragraph:after", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret(edit.Blocks[1].Id, 0), edit.Caret);
    }

    [TestMethod]
    public void OutdentShouldKeepTheLaterSiblingsUnderTheBlock()
    {
        var blocks = new[] { Li("a", "a", null, Li("b", "b"), Li("c", "c", null, Li("c1", "c1")), Li("d", "d")) };

        var edit = BitBlockEditing.Outdent(blocks, Registry, "c");

        Assert.AreEqual("listItem:a [listItem:b] | listItem:c [listItem:c1 | listItem:d]", Shape(edit.Blocks));
    }

    [TestMethod]
    public void InsertShouldPutTheBlockAfterTheOneGivenOrAtTheEnd()
    {
        var blocks = new[] { P("a", "a"), P("b", "b") };

        var after = BitBlockEditing.Insert(blocks, "a", P("n", "new"));
        var atEnd = BitBlockEditing.Insert(blocks, null, P("n", "new"));

        Assert.AreEqual("paragraph:a | paragraph:new | paragraph:b", Shape(after.Blocks));
        Assert.AreEqual("paragraph:a | paragraph:b | paragraph:new", Shape(atEnd.Blocks));
        Assert.AreEqual(new BitBlockCaret("n", 0), after.Caret);
    }

    [TestMethod]
    public void PasteOfOneParagraphShouldGoIntoTheText()
    {
        var pasted = BitBlockDocument.FromHtml("<p><b>big</b> deal</p>").Blocks;

        var edit = BitBlockEditing.Paste([P("a", "a  b")], Registry, "a", "a ", " b", pasted);

        Assert.AreEqual("paragraph:a <b>big</b> deal b", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret("a", 10), edit.Caret);
    }

    [TestMethod]
    public void PasteOfBlocksShouldSplitTheTextAroundThem()
    {
        var pasted = BitBlockDocument.FromMarkdown("first\n\n## Second\n\nthird").Blocks;

        var edit = BitBlockEditing.Paste([P("a", "beforeafter")], Registry, "a", "before", "after", pasted);

        Assert.AreEqual("paragraph:beforefirst | heading:Second | paragraph:thirdafter", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret(edit.Blocks[2].Id, 5), edit.Caret);
    }

    [TestMethod]
    public void PasteOfBlocksIntoAnEmptyParagraphShouldTakeItsPlace()
    {
        var pasted = BitBlockDocument.FromMarkdown("## One\n\n- two").Blocks;

        var edit = BitBlockEditing.Paste([P("a", "")], Registry, "a", "", "", pasted);

        Assert.AreEqual("heading:One | listItem:two", Shape(edit.Blocks));
    }

    [TestMethod]
    public void TheTextAfterAPasteOfBlocksIntoCodeShouldFollowAsAParagraph()
    {
        var pasted = BitBlockDocument.FromMarkdown("## One\n\n---").Blocks;

        var edit = BitBlockEditing.Paste([Code("c", "a<b")], Registry, "c", "a", "<b", pasted);

        Assert.AreEqual("code:a | heading:One | divider: | paragraph:&lt;b", Shape(edit.Blocks));
        Assert.AreEqual(0, edit.Blocks[3].Props.Count);
        Assert.AreEqual(new BitBlockCaret(edit.Blocks[3].Id, 0), edit.Caret);
    }

    [TestMethod]
    public void APasteOfBlocksEndingInAnAtomShouldOpenAParagraphAfterIt()
    {
        var pasted = BitBlockDocument.FromMarkdown("## One\n\n---").Blocks;

        var edit = BitBlockEditing.Paste([P("a", "x")], Registry, "a", "x", "", pasted);

        Assert.AreEqual("paragraph:x | heading:One | divider: | paragraph:", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret(edit.Blocks[3].Id, 0), edit.Caret);
    }

    [TestMethod]
    public void ExitCodeShouldTrimTheEmptyLinesAndOpenAParagraph()
    {
        var edit = BitBlockEditing.ExitCode([Code("c", "x")], Registry, "c", "x\n\n");

        Assert.AreEqual("code:x | paragraph:", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret(edit.Blocks[1].Id, 0), edit.Caret);
        Assert.IsTrue(edit.Rewritten.Contains("c"));
    }

    [TestMethod]
    public void SetTextShouldNormalizeFormattedTextAndKeepCode()
    {
        var blocks = new[] { P("a"), Code("c", "") };

        var text = BitBlockEditing.SetText(blocks, Registry, "a", "<strong>x</strong> <span style=\"color:red\">y</span>");
        var code = BitBlockEditing.SetText(text, Registry, "c", "<b>not markup</b>");

        Assert.AreEqual("paragraph:<b>x</b> y | code:<b>not markup</b>", Shape(code));
    }

    [TestMethod]
    public void SetTextThatChangesNothingShouldReturnTheSameBlocks()
    {
        var blocks = new[] { P("a", "<b>x</b>") };

        Assert.AreSame(blocks, BitBlockEditing.SetText(blocks, Registry, "a", "<strong>x</strong>"));
    }

    [TestMethod]
    public void LengthShouldCountALineBreakAsOneCharacter()
    {
        Assert.AreEqual(5, BitBlockEditing.Length(BitBlockKind.Text, "ab<br><b>c</b>&amp;"));
        Assert.AreEqual(4, BitBlockEditing.Length(BitBlockKind.Code, "a\nbc"));
    }

    // ---- the history ----

    private static BitBlockEditorHistoryState State(string text, int offset = 0)
        => new(new BitBlockDocument([P("a", text)]), new BitBlockCaret("a", offset));

    [TestMethod]
    public void HistoryShouldUndoARunOfTypingAsOneStep()
    {
        var history = new BitBlockEditorHistory(State(""));

        history.Capture(State("h", 1));
        history.Capture(State("he", 2));
        history.Capture(State("hey", 3));

        Assert.IsTrue(history.CanUndo);
        Assert.AreEqual("", history.Undo()!.Document.Blocks[0].Text);
        Assert.AreEqual("hey", history.Redo()!.Document.Blocks[0].Text);
    }

    [TestMethod]
    public void HistoryShouldKeepEachCommittedRunAStep()
    {
        var history = new BitBlockEditorHistory(State(""));

        history.Capture(State("one "));
        history.Commit();
        history.Capture(State("one two"));

        Assert.AreEqual("one ", history.Undo()!.Document.Blocks[0].Text);
        Assert.AreEqual("", history.Undo()!.Document.Blocks[0].Text);
        Assert.IsNull(history.Undo());
    }

    [TestMethod]
    public void HistoryShouldDropTheRedoStepsOnANewChange()
    {
        var history = new BitBlockEditorHistory(State(""));
        history.Record(State("a"));
        history.Undo();

        history.Capture(State("b"));

        Assert.IsFalse(history.CanRedo);
    }

    [TestMethod]
    public void HistoryShouldMakeNoStepOfACommitThatChangedNothing()
    {
        var history = new BitBlockEditorHistory(State("x"));

        Assert.IsFalse(history.Record(State("x", 1)));
        Assert.IsFalse(history.CanUndo);
        Assert.IsFalse(history.Touched);
    }

    [TestMethod]
    public void HistoryShouldKeepAtMostItsStepsAndItsSize()
    {
        var steps = new BitBlockEditorHistory(State(""), maxSteps: 3);
        for (var i = 1; i <= 10; i++) steps.Record(State(new string('x', i)));

        Assert.AreEqual(3, steps.UndoDepth);

        var size = new BitBlockEditorHistory(State(""), maxSize: 25);
        for (var i = 1; i <= 10; i++) size.Record(State(new string('x', 10)  + i));

        Assert.IsTrue(size.Size <= size.MaxSize, $"The history holds {size.Size} characters.");
        Assert.IsTrue(size.UndoDepth >= 1);
    }

    [TestMethod]
    public void HistoryResetShouldForgetEverything()
    {
        var history = new BitBlockEditorHistory(State(""));
        history.Record(State("a"));

        history.Reset(State("b"));

        Assert.IsFalse(history.CanUndo);
        Assert.IsFalse(history.CanRedo);
        Assert.IsFalse(history.Touched);
        Assert.AreEqual("b", history.Current.Document.Blocks[0].Text);
    }
}
