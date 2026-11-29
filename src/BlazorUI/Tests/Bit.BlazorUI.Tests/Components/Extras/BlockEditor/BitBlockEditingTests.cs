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

    // ---- whole blocks (BL-49 §6, §8, §11) ----

    [TestMethod]
    public void RangeShouldRunInDocumentOrderEitherWayAndTakeWhatABlockHolds()
    {
        var blocks = new[] { P("a"), Li("b", "", null, Li("b1", ""), Li("b2", "")), P("c") };

        CollectionAssert.AreEqual(new[] { "a", "b", "b1", "b2" }, BitBlockEditing.Range(blocks, "a", "b"), "A block is selected with the blocks nested in it.");
        CollectionAssert.AreEqual(new[] { "b1", "b2", "c" }, BitBlockEditing.Range(blocks, "c", "b1"));
        CollectionAssert.AreEqual(new[] { "b2" }, BitBlockEditing.Range(blocks, "b2", "b2"));
        Assert.AreEqual(0, BitBlockEditing.Range(blocks, "a", "gone").Count);
    }

    [TestMethod]
    public void RootsShouldLeaveOutTheBlocksASelectedBlockHolds()
    {
        var blocks = new[] { P("a"), Li("b", "", null, Li("b1", "")), P("c") };

        CollectionAssert.AreEqual(new[] { "b", "c" }, BitBlockEditing.Roots(blocks, ["c", "b1", "b"]).Select(b => b.Id).ToArray());
    }

    [TestMethod]
    public void IndentShouldNestTheBlocksUnderTheItemBeforeThemAfterItsChildren()
    {
        var blocks = new[] { Li("a", "a", null, Li("a1", "a1")), Li("b", "b", null, Li("b1", "b1")), Li("c", "c"), P("d", "d") };

        var edit = BitBlockEditing.Indent(blocks, Registry, ["b", "c"], new("b", 1))!;

        Assert.AreEqual("listItem:a [listItem:a1 | listItem:b [listItem:b1] | listItem:c] | paragraph:d", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret("b", 1), edit.Caret);
        Assert.AreSame(blocks[3], edit.Blocks[1]);
    }

    [TestMethod]
    public void IndentShouldDoNothingWithNothingToNestUnder()
    {
        Assert.IsNull(BitBlockEditing.Indent([Li("a", "a"), Li("b", "b")], Registry, ["a"], null), "The first block has no block before it.");
        Assert.IsNull(BitBlockEditing.Indent([P("a", "a"), Li("b", "b")], Registry, ["b"], null), "A paragraph does not nest.");
        Assert.IsNull(BitBlockEditing.Indent([Li("a", "a"), Li("b", "b"), Li("c", "c")], Registry, ["a", "c"], null), "Blocks that are not a run of siblings are not nested.");
    }

    [TestMethod]
    public void OutdentShouldBringARunOutKeepingTheLaterSiblingsUnderItsLastBlock()
    {
        var blocks = new[] { Li("a", "a", null, Li("a1", "a1"), Li("a2", "a2"), Li("a3", "a3")), P("z", "z") };

        var edit = BitBlockEditing.Outdent(blocks, Registry, ["a1", "a2"], null)!;

        Assert.AreEqual("listItem:a | listItem:a1 | listItem:a2 [listItem:a3] | paragraph:z", Shape(edit.Blocks));
        Assert.IsNull(BitBlockEditing.Outdent(blocks, Registry, ["a"], null), "A top-level block has no parent to come out of.");
    }

    [TestMethod]
    public void MoveShouldSwapWithASiblingCarryingTheChildren()
    {
        var blocks = new[] { P("a", "a"), Li("b", "b", null, Li("b1", "b1")), P("c", "c") };

        var up = BitBlockEditing.Move(blocks, Registry, ["c"], up: true, new("c", 1))!;
        Assert.AreEqual("paragraph:a | listItem:b [listItem:b1 | paragraph:c]", Shape(up.Blocks), "Moving c up past b, which holds a block, goes into b.");
        Assert.AreEqual(new BitBlockCaret("c", 1), up.Caret);

        var down = BitBlockEditing.Move(blocks, Registry, ["a"], up: false, null)!;
        Assert.AreEqual("listItem:b [paragraph:a | listItem:b1] | paragraph:c", Shape(down.Blocks), "Down past a nesting block that holds blocks goes in before them.");

        var swap = BitBlockEditing.Move([P("a", "a"), Li("b", "b", null, Li("b1", "b1")), P("c", "c")], Registry, ["b"], up: true, null)!;
        Assert.AreEqual("listItem:b [listItem:b1] | paragraph:a | paragraph:c", Shape(swap.Blocks), "A block moves with its children.");
    }

    [TestMethod]
    public void MoveUpPastANestingBlockShouldGoInAfterItsChildren()
    {
        var blocks = new[] { Li("a", "a", null, Li("a1", "a1")), P("c", "c") };

        var edit = BitBlockEditing.Move(blocks, Registry, ["c"], up: true, null)!;

        Assert.AreEqual("listItem:a [listItem:a1 | paragraph:c]", Shape(edit.Blocks));
    }

    [TestMethod]
    public void MoveShouldStepOutOfTheParentAtTheEndsAndBeUndoneByTheMoveBack()
    {
        var blocks = new[] { Li("a", "a", null, Li("a1", "a1"), Li("a2", "a2")), P("z", "z") };

        var first = BitBlockEditing.Move(blocks, Registry, ["a1"], up: true, null)!;
        Assert.AreEqual("listItem:a1 | listItem:a [listItem:a2] | paragraph:z", Shape(first.Blocks), "The first child steps out before its parent.");

        var back = BitBlockEditing.Move(first.Blocks, Registry, ["a1"], up: false, null)!;
        Assert.AreEqual(Shape(blocks), Shape(back.Blocks), "Down past the parent goes back in before its children.");

        var last = BitBlockEditing.Move(blocks, Registry, ["a2"], up: false, null)!;
        Assert.AreEqual("listItem:a [listItem:a1] | listItem:a2 | paragraph:z", Shape(last.Blocks), "The last child steps out after its parent.");

        var again = BitBlockEditing.Move(last.Blocks, Registry, ["a2"], up: true, null)!;
        Assert.AreEqual(Shape(blocks), Shape(again.Blocks));
    }

    [TestMethod]
    public void MoveShouldDoNothingAtTheEdgesOfTheDocument()
    {
        var blocks = new[] { P("a", "a"), P("b", "b") };

        Assert.IsNull(BitBlockEditing.Move(blocks, Registry, ["a"], up: true, null));
        Assert.IsNull(BitBlockEditing.Move(blocks, Registry, ["b"], up: false, null));
    }

    [TestMethod]
    public void MoveShouldTakeARunOfSiblingsTogether()
    {
        var blocks = new[] { P("a", "a"), P("b", "b"), P("c", "c"), P("d", "d") };

        var edit = BitBlockEditing.Move(blocks, Registry, ["b", "c"], up: false, null)!;

        Assert.AreEqual("paragraph:a | paragraph:d | paragraph:b | paragraph:c", Shape(edit.Blocks));
    }

    [TestMethod]
    public void MoveToShouldReadTheIndexWithTheDraggedBlockInItsOwnList()
    {
        var blocks = new[] { P("a", "a"), P("b", "b"), P("c", "c"), P("d", "d") };

        Assert.AreEqual("paragraph:b | paragraph:c | paragraph:a | paragraph:d", Shape(BitBlockEditing.MoveTo(blocks, "a", null, 3)!),
            "Down its own list, the block goes before the block at the index, counted with it still in the list.");
        Assert.AreEqual("paragraph:b | paragraph:c | paragraph:d | paragraph:a", Shape(BitBlockEditing.MoveTo(blocks, "a", null, 4)!), "The index past the last block is the end.");
        Assert.AreEqual("paragraph:d | paragraph:a | paragraph:b | paragraph:c", Shape(BitBlockEditing.MoveTo(blocks, "d", null, 0)!));
        Assert.AreEqual("paragraph:b | paragraph:c | paragraph:d | paragraph:a", Shape(BitBlockEditing.MoveTo(blocks, "a", null, 99)!), "An index past the end is the end.");
    }

    [TestMethod]
    public void MoveToWhereTheBlockIsShouldDoNothing()
    {
        var blocks = new[] { P("a", "a"), P("b", "b"), P("c", "c") };

        Assert.IsNull(BitBlockEditing.MoveTo(blocks, "b", null, 1), "Before itself.");
        Assert.IsNull(BitBlockEditing.MoveTo(blocks, "b", null, 2), "Before the block after it, which is where it is.");
        Assert.IsNull(BitBlockEditing.MoveTo(blocks, "gone", null, 0));
        Assert.IsNull(BitBlockEditing.MoveTo(blocks, "a", "gone", 0));
    }

    [TestMethod]
    public void MoveToShouldCarryTheBlockWithItsChildrenIntoAndOutOfAListOfChildren()
    {
        var blocks = new[] { P("a", "a"), Li("b", "b", null, Li("b1", "b1"), Li("b2", "b2")), Li("c", "c", null, Li("c1", "c1")) };

        var into = BitBlockEditing.MoveTo(blocks, "c", "b", 1)!;
        Assert.AreEqual("paragraph:a | listItem:b [listItem:b1 | listItem:c [listItem:c1] | listItem:b2]", Shape(into));

        var outOf = BitBlockEditing.MoveTo(blocks, "b1", null, 0)!;
        Assert.AreEqual("listItem:b1 | paragraph:a | listItem:b [listItem:b2] | listItem:c [listItem:c1]", Shape(outOf));

        var across = BitBlockEditing.MoveTo(blocks, "b2", "c", 1)!;
        Assert.AreEqual("paragraph:a | listItem:b [listItem:b1] | listItem:c [listItem:c1 | listItem:b2]", Shape(across));

        var last = BitBlockEditing.MoveTo([Li("x", "x", null, Li("x1", "x1")), P("y", "y")], "x1", null, 2)!;
        Assert.AreEqual("listItem:x | paragraph:y | listItem:x1", Shape(last), "The parent of the only child it had holds nothing after it.");
        Assert.AreEqual(0, last[0].Children.Count);
    }

    [TestMethod]
    public void MoveToAListAfterTheBlockShouldFindTheListWhereTheBlockLeftIt()
    {
        var blocks = new[] { P("a", "a"), Li("b", "b", null, Li("b1", "b1")) };

        var moved = BitBlockEditing.MoveTo(blocks, "a", "b", 1)!;

        Assert.AreEqual("listItem:b [listItem:b1 | paragraph:a]", Shape(moved), "Taking a out moves b up a place.");
    }

    [TestMethod]
    public void MoveToShouldNeverPutABlockInsideItself()
    {
        var blocks = new[] { Li("a", "a", null, Li("a1", "a1", null, Li("a2", "a2"))), P("z", "z") };

        Assert.IsNull(BitBlockEditing.MoveTo(blocks, "a", "a", 0));
        Assert.IsNull(BitBlockEditing.MoveTo(blocks, "a", "a1", 0));
        Assert.IsNotNull(BitBlockEditing.MoveTo(blocks, "a2", "a", 0), "A block goes into a list around it.");
    }

    [TestMethod]
    public void MoveToShouldShareTheBlocksItDidNotTouch()
    {
        var blocks = new[] { P("a", "a"), Li("b", "b", null, Li("b1", "b1")), P("c", "c") };

        var moved = BitBlockEditing.MoveTo(blocks, "c", null, 0)!;

        Assert.AreSame(blocks[0], moved[1]);
        Assert.AreSame(blocks[1], moved[2]);
        Assert.AreSame(blocks[2], moved[0]);
    }

    [TestMethod]
    public void DeleteShouldTakeTheBlocksWithWhatTheyHoldAndPutTheCaretAtTheEndOfTheTextBefore()
    {
        var blocks = new[] { P("a", "<b>ab</b>"), Hr("hr"), Li("b", "b", null, Li("b1", "b1")), P("c", "c") };

        var edit = BitBlockEditing.Delete(blocks, Registry, ["b"])!;

        Assert.AreEqual("paragraph:<b>ab</b> | divider: | paragraph:c", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret("a", 2), edit.Caret, "The divider has no text, so the caret goes past it to the paragraph.");
        Assert.AreSame(blocks[0], edit.Blocks[0]);
    }

    [TestMethod]
    public void DeleteAtTheStartShouldPutTheCaretAtTheStartOfTheTextAfter()
    {
        var edit = BitBlockEditing.Delete([P("a", "a"), P("b", "b")], Registry, ["a"])!;

        Assert.AreEqual(new BitBlockCaret("b", 0), edit.Caret);
        Assert.IsNull(BitBlockEditing.Delete([P("a", "a")], Registry, ["a"])!.Caret, "With no text left there is no caret; the editor adds a paragraph.");
        Assert.IsNull(BitBlockEditing.Delete([P("a", "a")], Registry, []));
    }

    [TestMethod]
    public void DuplicateShouldCopyTheBlocksUnderNewIdsAfterTheLastOfThem()
    {
        var blocks = new[] { P("a", "a"), Li("b", "b", null, Li("b1", "b1")), P("c", "c") };

        var (edit, copies) = BitBlockEditing.Duplicate(blocks, ["a", "b"], null)!.Value;

        Assert.AreEqual("paragraph:a | listItem:b [listItem:b1] | paragraph:a | listItem:b [listItem:b1] | paragraph:c", Shape(edit.Blocks));
        Assert.AreEqual(2, copies.Count);
        var ids = BitBlockEditing.Flatten(edit.Blocks).Select(b => b.Id).ToList();
        Assert.AreEqual(ids.Count, ids.Distinct().Count(), "Every copy, nested ones included, has an id of its own.");
    }

    [TestMethod]
    public void WithTailShouldAddAParagraphAfterABlockWithNoText()
    {
        Assert.AreEqual("paragraph:", Shape(BitBlockEditing.WithTail([], Registry)));
        Assert.AreEqual("divider: | paragraph:", Shape(BitBlockEditing.WithTail([Hr("hr")], Registry)));

        IReadOnlyList<BitBlock> text = [P("a", "a")];
        Assert.AreSame(text, BitBlockEditing.WithTail(text, Registry));
    }

    [TestMethod]
    public void ASlashPickOfATextTypeShouldTurnTheBlockWithoutTheSlash()
    {
        var blocks = new[] { P("a", "a"), P("b", "<b>bold</b> /") };

        var (edit, atom) = BitBlockEditing.Slash(blocks, Registry, "b", "<b>bold</b> ", 5, "heading", new Dictionary<string, string> { ["level"] = "1" });

        Assert.IsNull(atom);
        Assert.AreEqual("paragraph:a | heading:<b>bold</b>", Shape(edit.Blocks));
        Assert.AreEqual("1", edit.Blocks[1].GetProp("level"));
        Assert.AreEqual(new BitBlockCaret("b", 4), edit.Caret, "The caret goes where the slash was, within the text the block has now.");
        CollectionAssert.AreEquivalent(new[] { "b" }, edit.Rewritten.ToArray(), "The host still shows the slash, so it is written again.");
        Assert.AreSame(blocks[0], edit.Blocks[0]);
    }

    [TestMethod]
    public void ASlashPickOfCodeShouldKeepTheTextAsPlainText()
    {
        var (edit, _) = BitBlockEditing.Slash([P("a", "x <b>y</b> /")], Registry, "a", "x <b>y</b> ", 4, "code", null);

        Assert.AreEqual("code:x y", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret("a", 3), edit.Caret);
    }

    [TestMethod]
    public void ASlashPickOfAnAtomShouldTakeTheBlockLeftEmptyAndOpenAParagraphAfterIt()
    {
        var blocks = new[] { P("a", "a"), P("b", "/"), P("c", "c") };

        var (edit, atom) = BitBlockEditing.Slash(blocks, Registry, "b", "", 0, "divider", null);

        Assert.IsNotNull(atom);
        Assert.AreEqual("paragraph:a | divider: | paragraph: | paragraph:c", Shape(edit.Blocks));
        Assert.AreEqual(atom.Id, edit.Blocks[1].Id);
        Assert.AreEqual(new BitBlockCaret(edit.Blocks[2].Id, 0), edit.Caret);
        Assert.AreEqual(0, edit.Rewritten.Count, "The block that held the slash is gone.");
    }

    [TestMethod]
    public void ASlashPickOfAnAtomAfterTextShouldGoAfterTheBlock()
    {
        var blocks = new[] { Li("a", "one /", null, Li("a1", "nested")) };

        var (edit, atom) = BitBlockEditing.Slash(blocks, Registry, "a", "one ", 4, "image", null);

        Assert.AreEqual("listItem:one [listItem:nested] | image: | paragraph:", Shape(edit.Blocks));
        Assert.AreEqual(atom!.Id, edit.Blocks[1].Id);
        Assert.AreEqual(new BitBlockCaret(edit.Blocks[2].Id, 0), edit.Caret);
        CollectionAssert.AreEquivalent(new[] { "a" }, edit.Rewritten.ToArray());
    }

    [TestMethod]
    public void ASlashPickInABlockThatIsGoneShouldChangeNothing()
    {
        IReadOnlyList<BitBlock> blocks = [P("a", "a")];

        var (edit, atom) = BitBlockEditing.Slash(blocks, Registry, "gone", "", 0, "divider", null);

        Assert.AreSame(blocks, edit.Blocks);
        Assert.IsNull(atom);
    }

    [TestMethod]
    public void AnInsertedAtomShouldGoAfterItsBlockWithTextAfterIt()
    {
        var image = new BitBlock { Id = "img", Type = "image" };

        var beforeText = BitBlockEditing.InsertAtom([P("a", "a"), P("b", "b")], Registry, "a", image);
        Assert.AreEqual("paragraph:a | image: | paragraph:b", Shape(beforeText.Blocks), "Text already follows it.");
        Assert.IsNull(beforeText.Caret, "The caret stays in the text it was in.");

        var atTheEnd = BitBlockEditing.InsertAtom([P("a", "a"), Hr("hr")], Registry, "hr", image);
        Assert.AreEqual("paragraph:a | divider: | image: | paragraph:", Shape(atTheEnd.Blocks), "A paragraph follows it to type on in.");

        var nowhere = BitBlockEditing.InsertAtom([P("a", "a")], Registry, null, image);
        Assert.AreEqual("paragraph:a | image: | paragraph:", Shape(nowhere.Blocks));
    }

    [TestMethod]
    public void AnInsertedAtomShouldTakeThePlaceOfAnEmptyText()
    {
        var image = new BitBlock { Id = "img", Type = "image" };

        var edit = BitBlockEditing.InsertAtom([P("a", "a"), P("e"), P("b", "b")], Registry, "e", image);

        Assert.AreEqual("paragraph:a | image: | paragraph:b", Shape(edit.Blocks));
        Assert.AreEqual(new BitBlockCaret("b", 0), edit.Caret, "The caret was in the block that went: it goes on after the image.");

        var nested = BitBlockEditing.InsertAtom([Li("l", "one", null, Li("e", ""))], Registry, "e", image);
        Assert.AreEqual("listItem:one [image: | paragraph:]", Shape(nested.Blocks), "It stays at the level of the block it took the place of.");
    }
}
