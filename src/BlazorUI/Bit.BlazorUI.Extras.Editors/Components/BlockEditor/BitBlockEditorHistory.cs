namespace Bit.BlazorUI;

/// <summary>One state of a <see cref="BitBlockEditor"/>'s history: the document and where the caret was.</summary>
internal sealed record BitBlockEditorHistoryState(BitBlockDocument Document, BitBlockCaret? Caret)
{
    // What the state holds, for the history's size limit: the text and the props of every block.
    public long Size { get; } = Measure(Document.Blocks);

    private static long Measure(IReadOnlyList<BitBlock> blocks)
    {
        long size = 0;
        foreach (var block in blocks)
        {
            size += block.Text.Length;
            foreach (var prop in block.Props) size += prop.Key.Length + prop.Value.Length;
            size += Measure(block.Children);
        }

        return size;
    }
}

/// <summary>
/// The undo history of <see cref="BitBlockEditor"/>, kept in .NET (BL-49 §9): a step is a document - immutable, so a
/// snapshot shares every block it did not change - with the caret. Its policy is the RichTextEditor's
/// (<c>BitRichTextEditorHistory.ts</c>): <see cref="Capture"/> follows the typing and <see cref="Commit"/> makes a step
/// of it when a run ends (a word, a pause, another kind of input, which the script decides and says), and every command
/// is a step of its own (<see cref="Record"/>).
/// </summary>
internal sealed class BitBlockEditorHistory
{
    private readonly List<BitBlockEditorHistoryState> _undo = [];
    private readonly List<BitBlockEditorHistoryState> _redo = [];
    private BitBlockEditorHistoryState _baseline;
    private BitBlockEditorHistoryState _latest;
    private long _size;

    public BitBlockEditorHistory(BitBlockEditorHistoryState initial, int maxSteps = 200, long maxSize = 25_000_000)
    {
        MaxSteps = maxSteps;
        MaxSize = maxSize;
        _baseline = _latest = initial;
        _size = initial.Size;
    }

    public int MaxSteps { get; }

    public long MaxSize { get; }

    public bool CanUndo => _undo.Count > 0 || HasPending;

    public bool CanRedo => _redo.Count > 0;

    /// <summary>Whether anything was ever recorded: until then, a document set from outside is the starting point.</summary>
    public bool Touched { get; private set; }

    public int UndoDepth => _undo.Count;

    public int RedoDepth => _redo.Count;

    /// <summary>How much the committed states hold, for the size limit.</summary>
    public long Size => _size;

    /// <summary>The state the history is at: the last one captured.</summary>
    public BitBlockEditorHistoryState Current => _latest;

    // Whether the last state captured differs from the last one committed: typing not yet made a step.
    private bool HasPending => _latest.Document.Equals(_baseline.Document) is false;

    /// <summary>Starts over from a state, with nothing to undo or redo.</summary>
    public void Reset(BitBlockEditorHistoryState state)
    {
        _undo.Clear();
        _redo.Clear();
        _baseline = _latest = state;
        _size = state.Size;
        Touched = false;
    }

    /// <summary>Records the state the editor now shows, without making it a step yet (typing in progress).</summary>
    public void Capture(BitBlockEditorHistoryState state)
    {
        if (state.Document.Equals(_latest.Document) is false) Touched = true;

        // The document moved on from what an undo left it at, so the undone steps no longer follow from it.
        if (state.Document.Equals(_baseline.Document) is false) ClearRedo();

        _latest = state;
    }

    /// <summary>Makes what was captured since the last step a step of its own. Returns whether a step was made.</summary>
    public bool Commit()
    {
        if (HasPending is false)
        {
            // The same document: keep the newer caret, so undoing back to it puts the caret where it was last.
            _baseline = _latest;
            return false;
        }

        _undo.Add(_baseline);
        _size += _latest.Size;
        _baseline = _latest;
        ClearRedo();
        Trim();
        Touched = true;
        return true;
    }

    /// <summary>Captures a state and commits it at once: what a command, a paste or an input rule does.</summary>
    public bool Record(BitBlockEditorHistoryState state)
    {
        Commit();
        Capture(state);
        return Commit();
    }

    /// <summary>Steps back: returns the state to show, or null when there is nothing to undo.</summary>
    public BitBlockEditorHistoryState? Undo()
    {
        Commit();
        if (_undo.Count == 0) return null;

        var previous = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add(_baseline);
        _baseline = _latest = previous;
        return previous;
    }

    /// <summary>Steps forward again: returns the state to show, or null when there is nothing to redo.</summary>
    public BitBlockEditorHistoryState? Redo()
    {
        Commit();
        if (_redo.Count == 0) return null;

        var next = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add(_baseline);
        _baseline = _latest = next;
        return next;
    }

    private void ClearRedo()
    {
        foreach (var state in _redo) _size -= state.Size;
        _redo.Clear();
    }

    // Drops the oldest steps past either limit. The newest state is always kept, however large.
    private void Trim()
    {
        while (_undo.Count > MaxSteps || (_size > MaxSize && _undo.Count > 0))
        {
            _size -= _undo[0].Size;
            _undo.RemoveAt(0);
        }
    }
}
