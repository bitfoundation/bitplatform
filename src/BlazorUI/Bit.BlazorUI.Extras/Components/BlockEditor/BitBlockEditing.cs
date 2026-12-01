namespace Bit.BlazorUI;

/// <summary>Where the caret goes after an edit: a block and a text offset in it.</summary>
/// <remarks>
/// The offset counts the characters of the block's text with a line break as one, which is how the editor's script
/// counts them in the block's text host.
/// </remarks>
internal readonly record struct BitBlockCaret(string Id, int Offset);

/// <summary>What a structure edit did: the blocks it left, where the caret goes, and the blocks whose text it rewrote.</summary>
/// <remarks>
/// A text host keeps what the user typed until the editor writes the block's text into it again, which it does only
/// for the blocks <see cref="Rewritten"/> names: a host the edit left as the user sees it keeps its caret and its
/// composition.
/// </remarks>
internal sealed record BitBlockEdit(IReadOnlyList<BitBlock> Blocks, BitBlockCaret? Caret, IReadOnlySet<string> Rewritten)
{
    public static BitBlockEdit None(IReadOnlyList<BitBlock> blocks, BitBlockCaret? caret)
        => new(blocks, caret, new HashSet<string>(StringComparer.Ordinal));
}

/// <summary>
/// The structure edits of <see cref="BitBlockEditor"/> as operations on a document's blocks: splitting a block, joining
/// two, turning a block into another type, bringing one out of its parent, inserting, pasting. Each takes the blocks
/// as they stand and returns new ones, sharing every block it did not touch, so the editor's history keeps a snapshot
/// per step at no cost.
/// </summary>
internal static class BitBlockEditing
{
    private const string Paragraph = "paragraph";
    private const string ListItem = "listItem";

    // ---- reading the tree ----

    /// <summary>The indexes leading to the block of <paramref name="id"/>, or null when there is none.</summary>
    public static int[]? PathOf(IReadOnlyList<BitBlock> blocks, string id)
    {
        for (var i = 0; i < blocks.Count; i++)
        {
            if (blocks[i].Id == id) return [i];

            if (PathOf(blocks[i].Children, id) is { } inner) return [i, .. inner];
        }

        return null;
    }

    public static BitBlock At(IReadOnlyList<BitBlock> blocks, ReadOnlySpan<int> path)
    {
        var block = blocks[path[0]];
        for (var i = 1; i < path.Length; i++) block = block.Children[path[i]];
        return block;
    }

    public static BitBlock? Find(IReadOnlyList<BitBlock> blocks, string id)
        => PathOf(blocks, id) is { } path ? At(blocks, path) : null;

    /// <summary>Every block in document order: a block, then its children, then its next sibling.</summary>
    public static IEnumerable<BitBlock> Flatten(IReadOnlyList<BitBlock> blocks)
    {
        foreach (var block in blocks)
        {
            yield return block;

            foreach (var child in Flatten(block.Children)) yield return child;
        }
    }

    // The block before or after the one of id in document order, the way they are seen on the page.
    private static BitBlock? Neighbor(IReadOnlyList<BitBlock> blocks, string id, bool next)
    {
        BitBlock? previous = null;
        var found = false;
        foreach (var block in Flatten(blocks))
        {
            if (found) return block;

            if (block.Id == id)
            {
                if (next is false) return previous;
                found = true;
            }

            previous = block;
        }

        return null;
    }

    // ---- rebuilding the tree ----

    /// <summary>
    /// Rebuilds the list of blocks that <paramref name="parent"/> leads to (the top level for an empty path) through
    /// <paramref name="edit"/>, and every ancestor of it, sharing everything else.
    /// </summary>
    private static IReadOnlyList<BitBlock> EditList(IReadOnlyList<BitBlock> blocks, ReadOnlySpan<int> parent, Func<List<BitBlock>, List<BitBlock>> edit)
    {
        if (parent.Length == 0) return edit([.. blocks]);

        var index = parent[0];
        var block = blocks[index];
        var children = EditList(block.Children, parent[1..], edit);

        List<BitBlock> result = [.. blocks];
        result[index] = block with { Children = children };
        return result;
    }

    private static IReadOnlyList<BitBlock> Replace(IReadOnlyList<BitBlock> blocks, ReadOnlySpan<int> path, Func<BitBlock, IEnumerable<BitBlock>> replace)
    {
        var index = path[^1];
        return EditList(blocks, path[..^1], list =>
        {
            var replacement = replace(list[index]).ToList();
            list.RemoveAt(index);
            list.InsertRange(index, replacement);
            return list;
        });
    }

    // Changes one block; the same list when there is no such block or the change gives the same block back.
    private static IReadOnlyList<BitBlock> Update(IReadOnlyList<BitBlock> blocks, string id, Func<BitBlock, BitBlock> update)
    {
        if (PathOf(blocks, id) is not { } path) return blocks;

        var block = At(blocks, path);
        var updated = update(block);
        return ReferenceEquals(updated, block) ? blocks : Replace(blocks, path, _ => [updated]);
    }

    // ---- text ----

    /// <summary>
    /// The text a block of <paramref name="kind"/> holds for what its host reported: the vocabulary's canonical form for
    /// formatted text, the text as it is for code.
    /// </summary>
    public static string TextOf(BitBlockKind kind, string? reported)
        => kind == BitBlockKind.Text ? BitBlockInline.Normalize(reported) : (reported ?? "");

    /// <summary>How long a block's text is as the caret counts it: its characters, with a line break as one.</summary>
    public static int Length(BitBlockKind kind, string text)
        => kind == BitBlockKind.Text ? BitBlockInline.PlainText(BitBlockInline.Parse(text)).Length : text.Length;

    // Moves text from a block of one kind into a block of another: formatted text keeps its marks, and code becomes
    // formatted text as it reads.
    private static string Convert(string text, BitBlockKind from, BitBlockKind to) => (from, to) switch
    {
        (BitBlockKind.Text, BitBlockKind.Code) => BitBlockInline.PlainText(BitBlockInline.Parse(text)),
        (BitBlockKind.Code, BitBlockKind.Text) => BitBlockInline.Normalize(BitBlockInline.Encode(text).Replace("\n", "<br>", StringComparison.Ordinal)),
        (_, BitBlockKind.Atom) => "",
        _ => text
    };

    private static BitBlockKind KindOf(Dictionary<string, BitBlockType> registry, BitBlock block)
        => registry.TryGetValue(block.Type, out var type) ? type.Kind : BitBlockKind.Atom;

    private static bool Nests(Dictionary<string, BitBlockType> registry, string type)
        => registry.TryGetValue(type, out var t) && t.Nests;

    /// <summary>Sets the text of a block, as its host reported it.</summary>
    public static IReadOnlyList<BitBlock> SetText(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, string id, string? reported)
        => Update(blocks, id, b =>
        {
            var text = TextOf(KindOf(registry, b), reported);
            return text == b.Text ? b : b with { Text = text };
        });

    // ---- structure edits ----

    /// <summary>
    /// Enter: splits a block at the caret into the text before it, which stays the block, and the text after it, which
    /// becomes a new block after it and takes the caret. An empty list item comes out of its list instead (§8), and an
    /// empty quote becomes a paragraph.
    /// </summary>
    public static BitBlockEdit Split(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, string id, string? before, string? after)
    {
        if (PathOf(blocks, id) is not { } path) return BitBlockEdit.None(blocks, null);

        var block = At(blocks, path);
        var kind = KindOf(registry, block);
        var head = TextOf(kind, before);
        var tail = TextOf(kind, after);

        if (head.Length == 0 && tail.Length == 0)
        {
            if (block.Type == ListItem)
            {
                return path.Length > 1
                    ? Outdent(blocks, registry, id)
                    : TurnInto(blocks, registry, id, Paragraph, null, null);
            }

            if (block.Type == "quote") return TurnInto(blocks, registry, id, Paragraph, null, null);
        }

        // A heading or a quote ends where Enter is pressed at its end: what follows is a paragraph.
        var (type, props) = block.Type switch
        {
            "heading" or "quote" when tail.Length == 0 => (Paragraph, null),
            ListItem => (ListItem, block.Props.Where(p => p.Key != "checked").ToDictionary(p => p.Key, p => p.Value)),
            _ => (block.Type, (IReadOnlyDictionary<string, string>?)block.Props)
        };

        // The children go with the second half when it can hold them, so they stay right under the text they were
        // under: Enter at the end of an item with a nested list opens a new item above that list.
        var moveChildren = block.Children.Count > 0 && Nests(registry, type);

        var first = block with { Text = head, Children = moveChildren ? [] : block.Children };
        var second = new BitBlock { Type = type, Props = props!, Text = tail, Children = moveChildren ? block.Children : [] };

        var result = Replace(blocks, path, _ => [first, second]);
        return BitBlockEdit.None(result, new(second.Id, 0));
    }

    /// <summary>
    /// Backspace at the start of a block: a list item comes out of its list one level (§8), a heading, a quote or a
    /// top-level list item becomes a paragraph, and a paragraph joins the block before it - or takes the place of an
    /// atom (a divider, an image) before it, which goes.
    /// </summary>
    public static BitBlockEdit MergeBackward(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, string id)
    {
        if (PathOf(blocks, id) is not { } path) return BitBlockEdit.None(blocks, null);

        var block = At(blocks, path);

        if (block.Type == ListItem && path.Length > 1) return Outdent(blocks, registry, id);

        if (block.Type is ListItem or "heading" or "quote") return TurnInto(blocks, registry, id, Paragraph, null, null);

        var kind = KindOf(registry, block);
        if (kind == BitBlockKind.Atom || Neighbor(blocks, id, next: false) is not { } previous)
        {
            return BitBlockEdit.None(blocks, new(id, 0));
        }

        return Join(blocks, registry, previous, block) ?? BitBlockEdit.None(blocks, new(id, 0));
    }

    /// <summary>
    /// Delete at the end of a block: the block after it joins it, or goes when it is an atom.
    /// </summary>
    public static BitBlockEdit MergeForward(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, string id)
    {
        if (Find(blocks, id) is not { } block) return BitBlockEdit.None(blocks, null);

        var kind = KindOf(registry, block);
        var end = new BitBlockCaret(id, Length(kind, block.Text));

        if (kind == BitBlockKind.Atom || Neighbor(blocks, id, next: true) is not { } next) return BitBlockEdit.None(blocks, end);

        return Join(blocks, registry, block, next) ?? BitBlockEdit.None(blocks, end);
    }

    // Joins the second block into the first, which comes before it in document order: the second's text is added to the
    // first's and the second goes, its children taking its place. When the first is an atom, it goes instead and the
    // caret stays at the start of the second. A block of a type nobody registered is never joined or removed: what it
    // holds is not the editor's to change. Null when nothing can be done.
    private static BitBlockEdit? Join(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, BitBlock first, BitBlock second)
    {
        if (registry.ContainsKey(first.Type) is false || registry.ContainsKey(second.Type) is false) return null;

        var firstKind = KindOf(registry, first);
        var secondKind = KindOf(registry, second);

        if (firstKind == BitBlockKind.Atom)
        {
            var withoutAtom = Remove(blocks, first.Id);
            return BitBlockEdit.None(withoutAtom, new(second.Id, 0));
        }

        if (secondKind == BitBlockKind.Atom)
        {
            var withoutAtom = Remove(blocks, second.Id);
            return BitBlockEdit.None(withoutAtom, new(first.Id, Length(firstKind, first.Text)));
        }

        var offset = Length(firstKind, first.Text);
        var joined = firstKind == BitBlockKind.Text
            ? BitBlockInline.Normalize(first.Text + Convert(second.Text, secondKind, firstKind))
            : first.Text + Convert(second.Text, secondKind, firstKind);

        // The second goes first - it comes later in document order, so the path of the first holds - and then the first
        // takes the text.
        var result = Remove(blocks, second.Id);
        result = Update(result, first.Id, b => b with { Text = joined });

        return new(result, new(first.Id, offset), new HashSet<string>(StringComparer.Ordinal) { first.Id });
    }

    // Removes a block, its children taking its place.
    private static IReadOnlyList<BitBlock> Remove(IReadOnlyList<BitBlock> blocks, string id)
        => PathOf(blocks, id) is { } path ? Replace(blocks, path, b => b.Children) : blocks;

    /// <summary>
    /// Turns a block into another type, keeping its text (as plain text going into code, and nothing going into an
    /// atom). Children a type that does not nest cannot hold come out after it. A block turned into an atom is followed
    /// by a paragraph holding <paramref name="rest"/>, which takes the caret.
    /// </summary>
    /// <remarks>
    /// <paramref name="props"/> are the props of the new type, or null for none. <paramref name="rest"/> is, for an input
    /// rule, the text after the rule's marker, which the block keeps; null for a command, which keeps the block's text.
    /// </remarks>
    public static BitBlockEdit TurnInto(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, string id, string type, IReadOnlyDictionary<string, string>? props, string? rest)
    {
        if (PathOf(blocks, id) is not { } path) return BitBlockEdit.None(blocks, null);

        var block = At(blocks, path);
        var from = KindOf(registry, block);
        var to = registry.TryGetValue(type, out var target) ? target.Kind : BitBlockKind.Atom;

        var text = rest is null ? Convert(block.Text, from, to) : TextOf(to == BitBlockKind.Atom ? from : to, rest);
        var nests = target?.Nests ?? false;

        var turned = block with
        {
            Type = type,
            Props = props ?? new Dictionary<string, string>(),
            Text = to == BitBlockKind.Atom ? "" : text,
            Children = nests ? block.Children : []
        };

        // The host is written again only when its text changes form (formatted text into code, or back): the same text
        // stays as the user sees it, and an input rule's script already left the rest in the host. Either way the user may
        // be typing on in it while the edit makes its round trip.
        var rewritten = new HashSet<string>(StringComparer.Ordinal);
        if (rest is null && from != to && to != BitBlockKind.Atom) rewritten.Add(id);

        if (to == BitBlockKind.Atom)
        {
            // An atom has no text to put the caret in, so what was typed after the marker goes into a paragraph after it.
            var after = new BitBlock { Type = Paragraph, Text = from == BitBlockKind.Atom ? "" : (rest is null ? "" : TextOf(BitBlockKind.Text, rest)) };
            var atomResult = Replace(blocks, path, _ => [turned, .. (nests ? [] : block.Children), after]);
            return new(atomResult, new(after.Id, 0), rewritten);
        }

        var result = Replace(blocks, path, _ => nests ? [turned] : [turned, .. block.Children]);
        return new(result, new(id, 0), rewritten);
    }

    /// <summary>
    /// Brings a nested block out of its parent, to right after it. The siblings that came after it stay under it when
    /// it nests (the RichTextEditor's outdent, BL-48), so the order the page shows does not change.
    /// </summary>
    public static BitBlockEdit Outdent(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, string id)
    {
        if (PathOf(blocks, id) is not { } path || path.Length < 2) return BitBlockEdit.None(blocks, null);

        return BitBlockEdit.None(OutdentRun(blocks, registry, path[..^1], path[^1], path[^1]), new(id, 0));
    }

    // Brings a run of siblings out of their parent, to right after it. The siblings after the run stay under its last
    // block when that one nests, and stay in the parent otherwise.
    private static IReadOnlyList<BitBlock> OutdentRun(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, int[] parentPath, int first, int last)
    {
        var parent = At(blocks, parentPath);
        var run = parent.Children.Skip(first).Take(last - first + 1).ToList();
        var later = parent.Children.Skip(last + 1).ToList();
        var nests = Nests(registry, run[^1].Type);

        var newParent = parent with { Children = nests ? [.. parent.Children.Take(first)] : [.. parent.Children.Take(first), .. later] };
        if (nests) run[^1] = run[^1] with { Children = [.. run[^1].Children, .. later] };

        return Replace(blocks, parentPath, _ => [newParent, .. run]);
    }

    // ---- block selection ----

    /// <summary>
    /// The ids of the blocks from <paramref name="anchor"/> to <paramref name="cursor"/> in document order, both included,
    /// with every block nested in one of them: a block is selected with what it holds. Empty when either is gone.
    /// </summary>
    public static List<string> Range(IReadOnlyList<BitBlock> blocks, string anchor, string cursor)
    {
        var flat = Flatten(blocks).ToList();
        var a = flat.FindIndex(b => b.Id == anchor);
        var c = flat.FindIndex(b => b.Id == cursor);
        if (a < 0 || c < 0) return [];

        var (from, to) = a <= c ? (a, c) : (c, a);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = from; i <= to; i++)
        {
            foreach (var block in Flatten([flat[i]])) ids.Add(block.Id);
        }

        return flat.Where(b => ids.Contains(b.Id)).Select(b => b.Id).ToList();
    }

    /// <summary>
    /// The blocks of <paramref name="ids"/> that no other block of them holds, in document order: what an edit of a
    /// selection moves, copies or deletes, each with its children.
    /// </summary>
    public static List<BitBlock> Roots(IReadOnlyList<BitBlock> blocks, IEnumerable<string> ids)
    {
        var set = new HashSet<string>(ids, StringComparer.Ordinal);
        var roots = new List<BitBlock>();
        Collect(blocks);
        return roots;

        void Collect(IReadOnlyList<BitBlock> list)
        {
            foreach (var block in list)
            {
                if (set.Contains(block.Id)) roots.Add(block);
                else Collect(block.Children);
            }
        }
    }

    // The list a path leads to: the top level for an empty one, else the children of the block it leads to.
    private static IReadOnlyList<BitBlock> ListAt(IReadOnlyList<BitBlock> blocks, int[] parent)
        => parent.Length == 0 ? blocks : At(blocks, parent).Children;

    // Where a run of blocks sits: the path of the list holding them and the indexes of the first and the last. Null when
    // they are not consecutive siblings of one list.
    private static (int[] Parent, int First, int Last)? RunOf(IReadOnlyList<BitBlock> blocks, List<BitBlock> run)
    {
        if (run.Count == 0 || PathOf(blocks, run[0].Id) is not { } path) return null;

        var parent = path[..^1];
        var first = path[^1];
        var list = ListAt(blocks, parent);
        for (var i = 0; i < run.Count; i++)
        {
            if (first + i >= list.Count || list[first + i].Id != run[i].Id) return null;
        }

        return (parent, first, first + run.Count - 1);
    }

    /// <summary>
    /// Tab (§8): nests the blocks under the block before them, after its children, when that one nests. The blocks are
    /// the roots of <paramref name="ids"/>, which must be consecutive siblings. Null when nothing can be done.
    /// </summary>
    public static BitBlockEdit? Indent(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, IEnumerable<string> ids, BitBlockCaret? caret)
    {
        if (RunOf(blocks, Roots(blocks, ids)) is not var (parent, first, last) || first == 0) return null;

        var target = ListAt(blocks, parent)[first - 1];
        if (Nests(registry, target.Type) is false) return null;

        var result = EditList(blocks, parent, list =>
        {
            var run = list.GetRange(first, last - first + 1);
            list.RemoveRange(first, run.Count);
            list[first - 1] = target with { Children = [.. target.Children, .. run] };
            return list;
        });

        return BitBlockEdit.None(result, caret);
    }

    /// <summary>
    /// Shift+Tab (§8): brings the blocks out of their parent one level, to right after it; the siblings after them stay
    /// under the last one when it nests. The blocks are the roots of <paramref name="ids"/>, which must be consecutive
    /// siblings inside a block. Null when nothing can be done.
    /// </summary>
    public static BitBlockEdit? Outdent(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, IEnumerable<string> ids, BitBlockCaret? caret)
    {
        if (RunOf(blocks, Roots(blocks, ids)) is not var (parent, first, last) || parent.Length == 0) return null;

        return BitBlockEdit.None(OutdentRun(blocks, registry, parent, first, last), caret);
    }

    /// <summary>
    /// Alt+Shift+Up / Down (§11): moves the blocks, with their children, past the sibling before or after them. A sibling
    /// that nests and holds blocks is gone into: up, after its children; down, before them. At the end of their list they
    /// step out of their parent, to just before or after it. So every move is undone by the move the other way. The blocks
    /// are the roots of <paramref name="ids"/>, which must be consecutive siblings. Null when nothing can be done.
    /// </summary>
    public static BitBlockEdit? Move(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, IEnumerable<string> ids, bool up, BitBlockCaret? caret)
    {
        if (RunOf(blocks, Roots(blocks, ids)) is not var (parent, first, last)) return null;

        var list = ListAt(blocks, parent);
        var count = last - first + 1;
        var neighborIndex = up ? first - 1 : last + 1;

        IReadOnlyList<BitBlock> result;
        if (neighborIndex >= 0 && neighborIndex < list.Count)
        {
            var neighbor = list[neighborIndex];
            var into = Nests(registry, neighbor.Type) && neighbor.Children.Count > 0;

            result = EditList(blocks, parent, l =>
            {
                var run = l.GetRange(first, count);
                l.RemoveRange(first, count);

                if (into)
                {
                    var at = up ? first - 1 : first;
                    l[at] = neighbor with { Children = up ? [.. neighbor.Children, .. run] : [.. run, .. neighbor.Children] };
                }
                else
                {
                    l.InsertRange(up ? first - 1 : first + 1, run);
                }

                return l;
            });
        }
        else if (parent.Length > 0)
        {
            // Out of the parent, into the list holding it.
            var holder = At(blocks, parent);
            var run = holder.Children.Skip(first).Take(count).ToList();
            var emptied = holder with { Children = [.. holder.Children.Take(first), .. holder.Children.Skip(last + 1)] };

            result = Replace(blocks, parent, _ => up ? [.. run, emptied] : [emptied, .. run]);
        }
        else
        {
            return null;
        }

        return BitBlockEdit.None(result, caret);
    }

    /// <summary>
    /// A pointer drag (§11): puts the block of <paramref name="id"/>, with its children, at <paramref name="index"/> of the
    /// list of <paramref name="parentId"/>'s children (the top level for null). The index counts the list's blocks as they
    /// stand, the dragged one included when it is in that list, so a block moved down its own list goes before the block
    /// at the index once it is taken out. Null when nothing moves, when either block is gone, or when the list is inside
    /// the block itself.
    /// </summary>
    public static IReadOnlyList<BitBlock>? MoveTo(IReadOnlyList<BitBlock> blocks, string id, string? parentId, int index)
    {
        if (PathOf(blocks, id) is not { } path) return null;

        int[] target = [];
        if (parentId is not null)
        {
            if (PathOf(blocks, parentId) is not { } parentPath) return null;
            if (parentPath.AsSpan().StartsWith(path)) return null;
            target = parentPath;
        }

        var from = path[^1];
        if (path[..^1].AsSpan().SequenceEqual(target))
        {
            var count = ListAt(blocks, target).Count;
            var at = Math.Clamp(index > from ? index - 1 : index, 0, count - 1);
            if (at == from) return null;

            return EditList(blocks, target, list =>
            {
                var block = list[from];
                list.RemoveAt(from);
                list.Insert(at, block);
                return list;
            });
        }

        var moving = At(blocks, path);
        var without = Replace(blocks, path, _ => []);
        // Taking the block out may shift the path of the list it goes into.
        if (parentId is not null && PathOf(without, parentId) is { } shifted) target = shifted;

        var into = Math.Clamp(index, 0, ListAt(without, target).Count);
        return EditList(without, target, list =>
        {
            list.Insert(into, moving);
            return list;
        });
    }

    /// <summary>
    /// Deletes the blocks of <paramref name="ids"/> with what they hold. The caret goes to the end of the text before
    /// them, or to the start of the text after them; with none left, it is null.
    /// </summary>
    public static BitBlockEdit? Delete(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, IEnumerable<string> ids)
    {
        var set = new HashSet<string>(Roots(blocks, ids).SelectMany(b => Flatten([b])).Select(b => b.Id), StringComparer.Ordinal);
        if (set.Count == 0) return null;

        var flat = Flatten(blocks).ToList();
        var firstGone = flat.FindIndex(b => set.Contains(b.Id));
        var lastGone = flat.FindLastIndex(b => set.Contains(b.Id));

        BitBlockCaret? caret = null;
        for (var i = firstGone - 1; i >= 0 && caret is null; i--)
        {
            var kind = KindOf(registry, flat[i]);
            if (kind != BitBlockKind.Atom && set.Contains(flat[i].Id) is false) caret = new(flat[i].Id, Length(kind, flat[i].Text));
        }

        for (var i = lastGone + 1; i < flat.Count && caret is null; i++)
        {
            if (KindOf(registry, flat[i]) != BitBlockKind.Atom) caret = new(flat[i].Id, 0);
        }

        return BitBlockEdit.None(Prune(blocks, set), caret);
    }

    private static IReadOnlyList<BitBlock> Prune(IReadOnlyList<BitBlock> blocks, HashSet<string> gone)
    {
        List<BitBlock>? result = null;
        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            if (gone.Contains(block.Id))
            {
                result ??= [.. blocks.Take(i)];
                continue;
            }

            var children = Prune(block.Children, gone);
            if (ReferenceEquals(children, block.Children) is false)
            {
                result ??= [.. blocks.Take(i)];
                result.Add(block with { Children = children });
            }
            else
            {
                result?.Add(block);
            }
        }

        return result ?? blocks;
    }

    /// <summary>
    /// Copies the blocks of <paramref name="ids"/> with what they hold, under new ids, to right after the last of them.
    /// Returns the copies too. Null when there is nothing to copy.
    /// </summary>
    public static (BitBlockEdit Edit, List<BitBlock> Copies)? Duplicate(IReadOnlyList<BitBlock> blocks, IEnumerable<string> ids, BitBlockCaret? caret)
    {
        var roots = Roots(blocks, ids);
        if (roots.Count == 0 || PathOf(blocks, roots[^1].Id) is not { } path) return null;

        var copies = roots.Select(Copy).ToList();
        var result = Replace(blocks, path, b => [b, .. copies]);
        return (BitBlockEdit.None(result, caret), copies);

        static BitBlock Copy(BitBlock block) => block with { Id = BitBlock.NewId(), Children = [.. block.Children.Select(Copy)] };
    }

    /// <summary>Inserts blocks after the one of <paramref name="afterId"/>, at its level, or at the end when there is none.</summary>
    public static IReadOnlyList<BitBlock> InsertAfter(IReadOnlyList<BitBlock> blocks, string? afterId, IReadOnlyList<BitBlock> inserted)
    {
        var path = afterId is null ? null : PathOf(blocks, afterId);
        return path is null ? [.. blocks, .. inserted] : Replace(blocks, path, b => [b, .. inserted]);
    }

    /// <summary>
    /// The blocks with a paragraph to type in at the end, when they are empty or end with a block that holds no text (an
    /// atom, or a type nobody registered).
    /// </summary>
    public static IReadOnlyList<BitBlock> WithTail(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry)
    {
        var last = blocks.Count > 0 ? blocks[^1] : null;
        return last is null || KindOf(registry, last) == BitBlockKind.Atom || registry.ContainsKey(last.Type) is false
            ? [.. blocks, new BitBlock { Type = Paragraph }]
            : blocks;
    }

    /// <summary>
    /// Inserts a block after the one of <paramref name="afterId"/>, at the same level, or at the end of the document when
    /// there is none.
    /// </summary>
    public static BitBlockEdit Insert(IReadOnlyList<BitBlock> blocks, string? afterId, BitBlock block)
    {
        var path = afterId is null ? null : PathOf(blocks, afterId);

        var result = path is null
            ? [.. blocks, block]
            : Replace(blocks, path, b => [b, block]);

        return BitBlockEdit.None(result, new(block.Id, 0));
    }

    /// <summary>
    /// Pastes blocks into a block at the caret, between the text before it and the text after it. One paragraph is
    /// pasted into the text; several blocks follow the block, the first one's text joining it when it is a paragraph, and
    /// the text after the caret joins the last one, or follows as a paragraph of its own. Blocks ending in an atom with no
    /// text after the caret are followed by an empty paragraph, which takes the caret.
    /// </summary>
    public static BitBlockEdit Paste(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, string id, string? before, string? after, IReadOnlyList<BitBlock> pasted)
    {
        if (PathOf(blocks, id) is not { } path) return BitBlockEdit.None(blocks, null);

        var block = At(blocks, path);
        var kind = KindOf(registry, block);
        var rewritten = new HashSet<string>(StringComparer.Ordinal) { id };

        // The halves are joined as they were reported and put into the canonical form together, so the space on either
        // side of the caret is kept: each half alone would lose it at its edge.
        var rawHead = before ?? "";
        var rawTail = after ?? "";
        var tail = TextOf(kind, rawTail);

        if (pasted.Count == 0)
        {
            var unchanged = Update(blocks, id, b => b with { Text = TextOf(kind, rawHead + rawTail) });
            return new(unchanged, new(id, Length(kind, TextOf(kind, rawHead))), rewritten);
        }

        var queue = pasted.ToList();

        // The first pasted paragraph is pasted into the text of the block.
        var joinsFirst = queue[0] is { Type: Paragraph, Children.Count: 0 } && kind != BitBlockKind.Atom;
        if (joinsFirst)
        {
            rawHead += Convert(queue[0].Text, BitBlockKind.Text, kind);
            queue.RemoveAt(0);
        }

        var newHead = TextOf(kind, rawHead);

        if (queue.Count == 0)
        {
            var single = Update(blocks, id, b => b with { Text = TextOf(kind, rawHead + rawTail) });
            return new(single, new(id, Length(kind, newHead)), rewritten);
        }

        // The text after the caret joins the last pasted block when it is a paragraph, or follows as one.
        var last = queue[^1];
        BitBlockCaret caret;
        if (tail.Length > 0 && last is { Type: Paragraph, Children.Count: 0 })
        {
            caret = new(last.Id, Length(BitBlockKind.Text, last.Text));
            var joined = kind == BitBlockKind.Text ? rawTail : Convert(tail, kind, BitBlockKind.Text);
            queue[^1] = last with { Text = BitBlockInline.Normalize(last.Text + joined) };
        }
        else if (tail.Length > 0)
        {
            var rest = new BitBlock { Type = Paragraph, Text = kind == BitBlockKind.Text ? tail : Convert(tail, kind, BitBlockKind.Text) };
            queue.Add(rest);
            caret = new(rest.Id, 0);
        }
        else if (KindOf(registry, last) == BitBlockKind.Atom)
        {
            // An atom has no text for the caret, so a paragraph follows it to type on in.
            var rest = new BitBlock { Type = Paragraph };
            queue.Add(rest);
            caret = new(rest.Id, 0);
        }
        else
        {
            caret = new(last.Id, Length(KindOf(registry, last), last.Text));
        }

        // A block left empty by a paste of blocks that did not join it gives its place to them.
        var dropsBlock = newHead.Length == 0 && block.Children.Count == 0 && kind != BitBlockKind.Atom;
        var kept = block with { Text = newHead };

        var result = Replace(blocks, path, _ => dropsBlock ? queue : [kept, .. queue]);
        return new(result, caret, rewritten);
    }

    /// <summary>
    /// Leaves a code block from its end: the newlines the user pressed to get out are taken off, and a paragraph after
    /// it takes the caret.
    /// </summary>
    public static BitBlockEdit ExitCode(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, string id, string? text)
    {
        if (PathOf(blocks, id) is not { } path) return BitBlockEdit.None(blocks, null);

        var block = At(blocks, path);
        var trimmed = (text ?? "").TrimEnd('\n');
        var paragraph = new BitBlock { Type = Paragraph };

        var result = Replace(blocks, path, b => [b with { Text = trimmed }, paragraph]);
        var rewritten = new HashSet<string>(StringComparer.Ordinal);
        if (trimmed != (text ?? "")) rewritten.Add(id);

        return new(result, new(paragraph.Id, 0), rewritten);
    }

    /// <summary>Sets one prop of a block (a task's <c>checked</c>), or removes it for a null value.</summary>
    public static IReadOnlyList<BitBlock> SetProp(IReadOnlyList<BitBlock> blocks, string id, string name, string? value)
        => Update(blocks, id, b => b.WithProp(name, value));

    /// <summary>Replaces a block with one of the same id (what an atom's view writes back).</summary>
    public static IReadOnlyList<BitBlock> ReplaceBlock(IReadOnlyList<BitBlock> blocks, BitBlock block)
        => Update(blocks, block.Id, _ => block);

    /// <summary>
    /// A pick of the slash menu (§12): the block's text loses the slash that opened the menu (<paramref name="without"/>
    /// is the text with it taken out, and <paramref name="at"/> where it was), and the block turns into the type picked,
    /// with the caret where the slash was. An atom goes after the block instead, or in its place when nothing else is
    /// left in it, and a paragraph after the atom takes the caret. Returns the edit and the atom inserted, if any.
    /// </summary>
    /// <remarks>The host still shows the slash, so the block is always written again.</remarks>
    public static (BitBlockEdit Edit, BitBlock? Atom) Slash(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, string id, string? without, int at, string type, IReadOnlyDictionary<string, string>? props)
    {
        if (PathOf(blocks, id) is not { } path) return (BitBlockEdit.None(blocks, null), null);

        var block = At(blocks, path);
        var kind = KindOf(registry, block);
        var to = registry.TryGetValue(type, out var target) ? target.Kind : BitBlockKind.Atom;
        var rewritten = new HashSet<string>(StringComparer.Ordinal) { id };

        if (to != BitBlockKind.Atom)
        {
            // The host's markup goes into code as the text it reads as.
            var rest = to == BitBlockKind.Code && kind == BitBlockKind.Text ? BitBlockInline.PlainText(BitBlockInline.Parse(without)) : without ?? "";
            var turned = TurnInto(blocks, registry, id, type, props, rest);
            rewritten.UnionWith(turned.Rewritten);
            // The canonical text may be shorter than what the host showed (a space before the slash, at the end, goes).
            var length = Find(turned.Blocks, id) is { } now ? Length(to, now.Text) : 0;
            return (new(turned.Blocks, new(id, Math.Clamp(at, 0, length)), rewritten), null);
        }

        var text = TextOf(kind, without);
        var atom = new BitBlock { Type = type, Props = props ?? new Dictionary<string, string>() };
        var paragraph = new BitBlock { Type = Paragraph };

        // A block that held only the slash gives its place to the atom.
        if (text.Length == 0 && block.Children.Count == 0 && kind != BitBlockKind.Atom)
        {
            var replaced = Replace(blocks, path, _ => [atom, paragraph]);
            return (new(replaced, new(paragraph.Id, 0), new HashSet<string>(StringComparer.Ordinal)), atom);
        }

        var result = Replace(blocks, path, b => [b with { Text = text }, atom, paragraph]);
        return (new(result, new(paragraph.Id, 0), rewritten), atom);
    }

    /// <summary>
    /// Inserts an atom (a pasted or dropped image) after the block of <paramref name="afterId"/>, at its level, or at the
    /// end when there is none; a block of text or code that holds nothing gives its place to it instead. A block of text
    /// always follows the atom, a new paragraph when the block after it holds none. Returns the edit, whose caret is
    /// that block's when the atom took the place of the one the caret was in, and null otherwise.
    /// </summary>
    public static BitBlockEdit InsertAtom(IReadOnlyList<BitBlock> blocks, Dictionary<string, BitBlockType> registry, string? afterId, BitBlock atom)
    {
        var path = afterId is null ? null : PathOf(blocks, afterId);
        var replaces = false;
        IReadOnlyList<BitBlock> result;

        if (path is null)
        {
            result = [.. blocks, atom];
        }
        else
        {
            var block = At(blocks, path);
            replaces = KindOf(registry, block) != BitBlockKind.Atom && registry.ContainsKey(block.Type)
                       && block.Text.Length == 0 && block.Children.Count == 0;
            result = Replace(blocks, path, b => replaces ? [atom] : [b, atom]);
        }

        // The block after the atom, at its level: the one the caret can go on in.
        var atomPath = PathOf(result, atom.Id)!;
        var siblings = atomPath.Length == 1 ? result : At(result, atomPath.AsSpan(0, atomPath.Length - 1)).Children;
        var next = atomPath[^1] + 1 < siblings.Count ? siblings[atomPath[^1] + 1] : null;

        if (next is null || KindOf(registry, next) == BitBlockKind.Atom || registry.ContainsKey(next.Type) is false)
        {
            next = new BitBlock { Type = Paragraph };
            var after = next;
            result = Replace(result, atomPath, a => [a, after]);
        }

        return BitBlockEdit.None(result, replaces ? new(next.Id, 0) : null);
    }

    /// <summary>
    /// Reads an input rule's or a command's target, <c>type</c> or <c>type:argument</c>, into a type and its props:
    /// <c>heading:2</c>, <c>listItem:ordered</c>, <c>listItem:task</c>, <c>listItem:task-checked</c>,
    /// <c>code:csharp</c>. A type with no argument takes its default (a level-2 heading, a bullet item).
    /// </summary>
    public static (string Type, Dictionary<string, string>? Props) ParseTarget(string target)
    {
        var colon = target.IndexOf(':', StringComparison.Ordinal);
        var type = colon < 0 ? target : target[..colon];
        var argument = colon < 0 ? null : target[(colon + 1)..];

        Dictionary<string, string>? props = type switch
        {
            "heading" => new() { ["level"] = argument is ['1' or '2' or '3' or '4' or '5' or '6'] ? argument : "2" },
            ListItem => argument switch
            {
                "ordered" => new() { ["style"] = "ordered" },
                "task" => new() { ["style"] = "task" },
                "task-checked" => new() { ["style"] = "task", ["checked"] = "true" },
                _ => null
            },
            "code" => BitBlockHtmlConverter.Language(argument) is { } language ? new() { ["language"] = language } : null,
            _ => null
        };

        return (type, props);
    }
}
