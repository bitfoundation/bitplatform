namespace Bit.BlazorUI;

/// <summary>
/// A part of the tree a <see cref="BitFilterBuilder"/> edits. The builder edits these rather than the filter it is given:
/// a part keeps its identity while its field, operator and value change (a <see cref="BitDataGridFilterDescriptor"/> names
/// its field for good), so its controls and the focus in them stay, and the app's filter is never changed under it.
/// </summary>
internal abstract class _BitFilterBuilderNode
{
    /// <summary>The group the part is in; null for the outermost one, and for one taken out of its group.</summary>
    public _BitFilterBuilderGroup? Parent { get; set; }

    /// <summary>The outermost part around it: the tree's own while the part is in the tree.</summary>
    public _BitFilterBuilderNode Root => Parent?.Root ?? this;

    /// <summary>What the part is called for screen readers, which follows its place among the others.</summary>
    public string? Label { get; set; }

    /// <summary>Whether what is wrong with the part is shown: not while it is still being filled in.</summary>
    public bool ShowIssue { get; set; }

    /// <summary>Raised by every change of the part and of anything in it, which draws it again (see <see cref="_BitFilterBuilderGate"/>).</summary>
    public long Version { get; private set; }

    /// <summary>Has the part and every group around it drawn again.</summary>
    public void Changed()
    {
        for (var node = this; node is not null; node = node.Parent) node.Version++;
    }
}

/// <summary>A group of the tree a <see cref="BitFilterBuilder"/> edits.</summary>
internal sealed class _BitFilterBuilderGroup : _BitFilterBuilderNode
{
    public List<_BitFilterBuilderNode> Children { get; } = [];
    public BitDataGridFilterLogic Logic { get; set; }
    public bool Negated { get; set; }

    /// <summary>How deep the group is, 1 for the outermost one.</summary>
    public int Depth => Parent is null ? 1 : Parent.Depth + 1;

    public BitButton? AddButton { get; set; }
    public BitDropdown<BitDropdownItem<string>, string>? LogicPicker { get; set; }
    public (string Key, List<BitDropdownItem<string>> Items)? LogicItems { get; set; }

    public void Add(_BitFilterBuilderNode node)
    {
        node.Parent = this;
        Children.Add(node);
    }

    /// <summary>The group and everything in it, in the order it is drawn.</summary>
    public IEnumerable<_BitFilterBuilderNode> All()
    {
        yield return this;
        foreach (var child in Children)
        {
            if (child is _BitFilterBuilderGroup group)
            {
                foreach (var node in group.All()) yield return node;
            }
            else
            {
                yield return child;
            }
        }
    }
}

/// <summary>A condition of the tree a <see cref="BitFilterBuilder"/> edits.</summary>
internal sealed class _BitFilterBuilderCondition : _BitFilterBuilderNode
{
    public string FieldId { get; set; } = string.Empty;
    public BitDataGridFilterOperator Operator { get; set; }

    /// <summary>The value, a list of values or a list of two bounds, as the operator takes it. A list is replaced by
    /// another one, never changed.</summary>
    public object? Value { get; set; }

    public BitDropdown<BitDropdownItem<string>, string>? FieldPicker { get; set; }
    public BitDropdown<BitDropdownItem<string>, string>? OperatorPicker { get; set; }
    public (string Key, List<BitDropdownItem<string>> Items)? FieldItems { get; set; }
    public (string Key, List<BitDropdownItem<string>> Items)? OperatorItems { get; set; }

    /// <summary>The editors of the value: one, or one for each bound of a range. New ones once the field or the operator
    /// changed.</summary>
    public _BitFilterBuilderEditor[] Editors { get; private set; } = [new(), new()];

    /// <summary>Whether the list or the calendar of one of its controls is open: the focus is there, not gone.</summary>
    public bool PopupOpen { get; set; }

    /// <summary>Raised as the focus comes to the condition and as it leaves one of its controls.</summary>
    public int FocusToken { get; set; }

    public void ResetEditors()
    {
        Editors = [new(), new()];
        PopupOpen = false;
        ShowIssue = false;
    }
}

/// <summary>What one editor of a condition's value keeps between renders: the lists it hands its control, which reads a
/// new list as a new value, and how to focus it.</summary>
internal sealed class _BitFilterBuilderEditor
{
    public Func<ValueTask>? Focus { get; private set; }

    public BitDatePicker? Date { set => Focus = value is null ? null : value.FocusAsync; }
    public BitDropdown<BitDropdownItem<string>, string>? Dropdown { set => Focus = value is null ? null : value.FocusAsync; }
    public BitNumberField<decimal?>? Decimal { set => Focus = value is null ? null : value.FocusAsync; }
    public BitNumberField<double?>? Double { set => Focus = value is null ? null : value.FocusAsync; }
    public BitNumberField<long?>? Long { set => Focus = value is null ? null : value.FocusAsync; }
    public BitTagsInput? Tags { set => Focus = value is null ? null : value.FocusAsync; }
    public BitTextField? Text { set => Focus = value is null ? null : value.FocusAsync; }
    public BitTimePicker? Time { set => Focus = value is null ? null : value.FocusAsync; }

    // The options the dropdown lists, with the value each stands for, made for one version of the fields and one value.
    public (string Key, object? For, List<BitDropdownItem<string>> Items, List<object?> Values, List<string> Selected)? Options { get; set; }

    // The members of a list of values that are shown as tags, and the text of each, made for one list of values.
    public (string Key, object? For, List<object?> Members, List<string> Texts)? TagTexts { get; set; }
}
