using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// BitFilterBuilder is a query builder: a person puts a filter together out of conditions (a field, an operator, a value)
/// and groups of them that match all or any of their parts, nested as deep as the app allows.
/// </summary>
/// <remarks>
/// What it edits is a <see cref="BitDataGridFilterGroup"/>, a plain model that <see cref="BitDataGridFilter"/> applies to a
/// list or an <see cref="IQueryable{T}"/>, checks, describes in words and stores as JSON, with or without the builder.
/// A condition still missing its field, operator or value is part of the filter and is left out as it is applied, so a
/// filter can be applied while it is being put together.
/// </remarks>
public partial class BitFilterBuilder : BitComponentBase
{
    // How long the focus may be on its way from one control of a condition to another before it counts as gone.
    private const int LeaveDelay = 150;

    // How long typing has to pause before what was typed is taken as the value.
    private const int TypingDelay = 300;

    // The tree being edited, and the filter it was last read from or written to: a Value that is another instance is read
    // again, and one that is this very instance is what the builder shows already.
    private _BitFilterBuilderGroup _root = new();
    private BitDataGridFilterGroup? _current;

    // The filters raised by ValueChanged whose callbacks are still running, the one before them included. A page rendered
    // in the middle of such a callback still hands the builder one of those, which is no change of the page's own.
    private readonly List<BitDataGridFilterGroup?> _raised = [];
    private int _raising;

    // The filter before the last change, which a page that does not take the change keeps.
    private BitDataGridFilterGroup? _before;

    private List<BitDataGridFilterField> _fields = [];
    private Dictionary<string, BitDataGridFilterField> _fieldsById = new(StringComparer.Ordinal);

    // The presets that can be picked, and the menu items they are listed as, in the same order.
    private List<BitFilterBuilderPreset> _presets = [];
    private List<BitMenuButtonItem> _presetItems = [];

    // What the parts are drawn with, besides their own state: raised when any of it changes, which draws them all again.
    private long _renderKey;
    private RenderOptions? _options;

    private RenderFragment<_BitFilterBuilderNode>? _nodeContent;
    private int _count = 1;
    private string? _announcement;
    // What is said of the last change once the page has taken it, and never of one it did not take.
    private string? _pendingAnnouncement;
    private bool _announceTick;
    private Func<ValueTask>? _focusAfterRender;
    private readonly HashSet<string> _unknownEditors = new(StringComparer.Ordinal);

    // The sentence of the filter, and what it was written for: the tree and the versions of it and of the options.
    private (_BitFilterBuilderGroup Root, long Version, long Key, string Text)? _description;

    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// The default values of the parameters of the filter builder, cascaded through a <see cref="BitParams"/>. A value set
    /// on the filter builder itself wins over it.
    /// </summary>
    [CascadingParameter(Name = BitFilterBuilderParams.ParamName)]
    public BitFilterBuilderParams? CascadingParameters { get; set; }



    /// <summary>
    /// Custom CSS classes for different parts of the filter builder.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitFilterBuilderClassStyles? Classes { get; set; }

    /// <summary>
    /// The filter the builder starts with when <see cref="Value"/> is not set.
    /// </summary>
    [Parameter] public BitDataGridFilterGroup? DefaultValue { get; set; }

    /// <summary>
    /// What a builder with no conditions shows, in place of <see cref="EmptyText"/>.
    /// </summary>
    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// What a builder with no conditions says. Defaults to the EmptyText of <see cref="Strings"/>, and without one to
    /// BitStrings' NoItemsFound.
    /// </summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>
    /// What a condition can be about. The type of a field picks its operators and the editor of its values, unless the field
    /// names its own; <see cref="BitDataGridFilterField.From{TItem}"/> lists the properties of a type. Without any, no
    /// condition can be made.
    /// </summary>
    [Parameter] public IEnumerable<BitDataGridFilterField>? Fields { get; set; }

    /// <summary>
    /// How deep groups can nest, the outermost one being the first: 3 by default, and 1 for a list of conditions with no
    /// groups in it. A deeper filter handed to the builder is shown whole; only adding a group stops here.
    /// </summary>
    [Parameter] public int MaxDepth { get; set; } = 3;

    /// <summary>
    /// Ready-made filters, listed in a menu in the header of the outermost group: picking one replaces the whole filter with
    /// a copy of it. Saving the filter being shown as another one is the app's to do, which has it and its JSON
    /// (<see cref="BitDataGridFilter.ToJson"/>).
    /// </summary>
    [Parameter] public IEnumerable<BitFilterBuilderPreset>? Presets { get; set; }

    /// <summary>
    /// Whether the filter can be read and not changed: its controls are read-only, and there are no buttons to add or remove
    /// anything, nor <see cref="Presets"/>. Unlike in a disabled builder, the controls can still be focused and read.
    /// </summary>
    [Parameter] public bool ReadOnly { get; set; }

    /// <summary>
    /// Whether every group can be negated: its picker offers <i>None</i> and <i>Not all</i> besides <i>All</i> and <i>Any</i>.
    /// A group that is negated already offers them either way.
    /// </summary>
    [Parameter] public bool ShowNegate { get; set; }

    /// <summary>
    /// Whether the filter is written out as a sentence under the builder, as <see cref="BitDataGridFilter.Describe"/> writes
    /// it: the conditions still missing something are left out, and there is no sentence when none is left. Screen readers
    /// are given the sentence either way, as the description of the outermost group.
    /// </summary>
    [Parameter] public bool ShowSummary { get; set; }

    /// <summary>
    /// The words of the builder, to translate or reword them. To change them on a builder already shown, give it another
    /// instance.
    /// </summary>
    [Parameter] public BitFilterBuilderStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the filter builder.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitFilterBuilderClassStyles? Styles { get; set; }

    /// <summary>
    /// The filter. The builder never changes the one it is given: every change - a pick, a part added or removed, a value
    /// once typing pauses - raises <c>ValueChanged</c> with a new one. To have it show a filter changed in place, give it
    /// another instance (<see cref="BitDataGridFilter.Clone"/>).
    /// </summary>
    [Parameter, TwoWayBound] public BitDataGridFilterGroup? Value { get; set; }

    /// <summary>
    /// The app's own value editors by key, beside the built-in ones and in place of those they share a key with: a field
    /// uses the one its <see cref="BitDataGridFilterField.Editor"/> names. The built-in keys are <c>text</c>, <c>number</c>,
    /// <c>date</c>, <c>datetime</c>, <c>datetimeoffset</c>, <c>time</c>, <c>boolean</c> and <c>options</c>.
    /// </summary>
    [Parameter] public IReadOnlyDictionary<string, RenderFragment<BitFilterBuilderValueContext>>? ValueEditors { get; set; }



    /// <summary>
    /// Adds a condition at the end of the outermost group and moves the focus to its field picker, as the group's own button
    /// does. It does nothing while the builder is disabled or read-only, or once the filter holds as many parts as one may
    /// (<see cref="BitDataGridFilter.MaxNodes"/>).
    /// </summary>
    public Task AddConditionAsync() => InvokeAsync(() => AddConditionAsync(_root));

    /// <summary>
    /// Removes every condition and group, leaving an empty filter that matches all of its parts. It does nothing while the
    /// builder is disabled or read-only, or there is nothing to remove.
    /// </summary>
    public Task ClearAsync() => InvokeAsync(async () =>
    {
        if (Locked || (_root.Children.Count == 0 && _root is { Logic: BitDataGridFilterLogic.And, Negated: false })) return;

        foreach (var child in _root.Children) child.Parent = null;
        _root.Children.Clear();
        _root.Logic = BitDataGridFilterLogic.And;
        _root.Negated = false;
        await CommitAsync(_root, Words.Cleared);
    });

    /// <summary>
    /// Moves the focus to the first condition's field picker, or to the button that adds one when there is none (in a
    /// read-only builder, which has no such button, to the picker of how the outermost group matches).
    /// </summary>
    public ValueTask FocusAsync()
        => FocusSafelyAsync(_root.All().OfType<_BitFilterBuilderCondition>().FirstOrDefault() is { } first
            ? () => FocusFieldAsync(first)
            : () => FocusAddButtonAsync(_root));

    /// <summary>
    /// Shows everything that is wrong with the filter as far as <see cref="Fields"/> say, the conditions still being filled
    /// in included, and moves the focus to the first of them. Use
    /// <see cref="BitDataGridFilter.Validate(BitDataGridFilterNode?, IEnumerable{BitDataGridFilterField})"/> for the list of
    /// what is wrong. The builder does not know the rows, so a field whose path names no property of theirs goes unnoticed,
    /// and its conditions are left out as the filter is applied:
    /// <see cref="BitDataGridFilter.Validate{TItem}(BitDataGridFilterNode?, IEnumerable{BitDataGridFilterField})"/> checks
    /// the filter against them.
    /// </summary>
    /// <returns><see langword="true"/> when nothing is wrong with the filter as far as its fields say.</returns>
    public async Task<bool> ValidateAsync()
    {
        var problems = 0;
        await InvokeAsync(() =>
        {
            _BitFilterBuilderNode? first = null;
            foreach (var node in _root.All())
            {
                if (node.ShowIssue is false)
                {
                    node.ShowIssue = true;
                    node.Changed();
                }

                if (IssueOf(node) is null) continue;
                first ??= node;
                problems++;
            }

            Announce(problems switch { 0 => Words.NoProblems, 1 => Words.ProblemText, _ => Format(w => w.ProblemsFormat, problems) });
            if (first is not null) _focusAfterRender = () => FocusIssueAsync(first);
            StateHasChanged();
        });

        return problems == 0;
    }



    protected override string RootElementClass => "bit-flb";

    protected override void RegisterCssClasses()
    {
        ClassBuilder.Register(() => Classes?.Root);
    }

    protected override void RegisterCssStyles()
    {
        StyleBuilder.Register(() => Styles?.Root);
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();

        Load(ValueHasBeenSet ? Value : Value ?? DefaultValue);
    }

    protected override void OnParametersSet()
    {
        // Before anything below reads the parameters a BitParams may fill in.
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();

        // The fields before the filter, whose values are read as theirs.
        ReadOptions();

        if (ValueHasBeenSet && ReferenceEquals(Value, _current) is false && (_raising == 0 || _raised.Exists(f => ReferenceEquals(f, Value)) is false))
        {
            // A page that answers at once is rendered only after the change was said: what it did not take is not said.
            if (ReferenceEquals(Value, _before)) _announcement = null;
            Load(Value);
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (_focusAfterRender is { } focus)
        {
            _focusAfterRender = null;
            await FocusSafelyAsync(focus);
        }
    }



    private BitFilterBuilderStrings Words => Strings ?? BitFilterBuilderStrings.Default;

    private int EffectiveMaxDepth => Math.Clamp(MaxDepth, 1, BitDataGridFilter.MaxDepth);

    /// <summary>Whether nothing can be changed by the person using the builder.</summary>
    private bool Locked => Disabled || ReadOnly;

    private bool CanAdd => Locked is false && _count < BitDataGridFilter.MaxNodes;

    private bool CanAddGroup => Locked is false && _count < BitDataGridFilter.MaxNodes - 1;

    private string Description
    {
        get
        {
            if (_description is { } cached && ReferenceEquals(cached.Root, _root) && cached.Version == _root.Version && cached.Key == _renderKey) return cached.Text;

            var text = BitDataGridFilter.Describe(ToFilter(), _fields, Words);
            _description = (_root, _root.Version, _renderKey, text);
            return text;
        }
    }
    private string IssueId(_BitFilterBuilderNode node) => FormattableString.Invariant($"{_Id}-iss-{NodeId(node)}");

    // A short number for a part, which its message is found by: the same for as long as the part is there.
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<_BitFilterBuilderNode, object> _nodeIds = [];
    private int _lastNodeId;
    private object NodeId(_BitFilterBuilderNode node) => _nodeIds.GetValue(node, _ => ++_lastNodeId);

    private string Format(Func<BitFilterBuilderStrings, string> format, params object?[] args) => Words.Format(CultureInfo.CurrentCulture, format, args);

    private void Announce(string text)
    {
        // The same words said twice are two changes only when the text differs, by a space nobody hears.
        _announceTick = _announceTick is false;
        _announcement = text + (_announceTick ? "\u00A0" : "");
    }

    /// <summary>
    /// Reads what the parts are drawn with, and has them all drawn again when any of it is not what it was. The fields are
    /// compared one by one, so a list written inline, a new one on every render of the page, changes nothing, and a field
    /// given its options once they are loaded does.
    /// </summary>
    private void ReadOptions()
    {
        var fields = Fields?.Where(f => f?.Id is { Length: > 0 }).ToList() ?? [];
        // The filter of a preset is read as it is picked, so only what the menu shows of one is compared.
        _presets = Presets?.Where(p => string.IsNullOrWhiteSpace(p?.Name) is false).ToList() ?? [];
        var options = new RenderOptions(_Id, Classes, Styles, Strings, ValueEditors, (Disabled, ReadOnly, ShowNegate), MaxDepth, EmptyTemplate is null ? EmptyText ?? Words.EmptyText : null, CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture,
            [.. _presets.Select(p => p.Name!)],
            [.. fields.Select(f => new FieldState(f.Id, f.DataType, f.Editor, f.Group, f.Operators, f.Options, f.Path, f.Title, f.ValueType))]);

        // An editor or an empty state of the app's own may show anything of the page, so there each of the page's renders is
        // a change.
        var drawsPage = ValueEditors is { Count: > 0 } || (EmptyTemplate is not null && _root.Children.Count == 0);
        if (options.IsSame(_options) && drawsPage is false) return;

        _options = options;
        _fields = fields;
        _fieldsById = BitDataGridFilterField.ById(fields);
        _presetItems = [.. _presets.Select(p => new BitMenuButtonItem { Text = p.Name })];
        foreach (var condition in _root.All().OfType<_BitFilterBuilderCondition>()) TypeValue(condition);
        _renderKey++;
    }

    private sealed record FieldState(string Id, BitDataGridColumnDataType DataType, string? Editor, string? Group,
        IReadOnlyList<BitDataGridFilterOperator>? Operators, IReadOnlyList<BitDataGridFilterOption>? Options, string? Path, string? Title, Type? ValueType);

    private sealed class RenderOptions(string id, BitFilterBuilderClassStyles? classes, BitFilterBuilderClassStyles? styles, BitFilterBuilderStrings? strings,
        object? editors, (bool Disabled, bool ReadOnly, bool ShowNegate) flags, int maxDepth, string? emptyText, CultureInfo culture, CultureInfo uiCulture, string[] presets, FieldState[] fields)
    {
        private readonly object?[] _parts = [classes, styles, strings, editors, culture, uiCulture];
        private readonly string[] _presets = presets;
        private readonly FieldState[] _fields = fields;
        private readonly (string, (bool, bool, bool), int, string?) _values = (id, flags, maxDepth, emptyText);

        public bool IsSame(RenderOptions? other)
        {
            if (other is null || _values != other._values || _fields.AsSpan().SequenceEqual(other._fields) is false || _presets.AsSpan().SequenceEqual(other._presets) is false) return false;

            for (var i = 0; i < _parts.Length; i++)
            {
                if (ReferenceEquals(_parts[i], other._parts[i]) is false) return false;
            }

            return true;
        }
    }

    // Parts of the tree, each behind a gate that draws it through ContentOf only when it changed. Built by hand rather than
    // written as a tag: the gate is a bare internal IComponent, which Razor writes out as an HTML element. All in one
    // fragment, so their keys are compared with each other and the ones after a removed part stay as they are.
    private RenderFragment NodesFragment(IEnumerable<_BitFilterBuilderNode> nodes) => builder =>
    {
        // Named here, where the place of each among the others is known without looking for it.
        var (place, conditions) = (0, nodes.Count(n => n is _BitFilterBuilderCondition));
        foreach (var node in nodes)
        {
            node.Label = node is _BitFilterBuilderGroup group ? GroupLabel(group) : Format(w => w.ConditionLabelFormat, ++place, conditions);
            builder.OpenComponent<_BitFilterBuilderGate>(0);
            builder.SetKey(node);
            builder.AddComponentParameter(1, nameof(_BitFilterBuilderGate.Node), node);
            builder.AddComponentParameter(2, nameof(_BitFilterBuilderGate.Label), node.Label);
            builder.AddComponentParameter(3, nameof(_BitFilterBuilderGate.Version), node.Version);
            builder.AddComponentParameter(4, nameof(_BitFilterBuilderGate.RenderKey), _renderKey);
            builder.AddComponentParameter(5, nameof(_BitFilterBuilderGate.Content), _nodeContent ??= ContentOf);
            builder.CloseComponent();
        }
    };

    private string GroupLabel(_BitFilterBuilderGroup group)
    {
        if (group.Parent is null && AriaLabel.HasValue()) return AriaLabel!;

        var label = LogicOf(group) switch
        {
            LogicAny => Words.AnyLabel,
            LogicNone => Words.NoneLabel,
            LogicNotAll => Words.NotAllLabel,
            _ => Words.AllLabel,
        };

        return group.Parent is null ? label : Format(w => w.NestedGroupLabelFormat, label, group.Depth);
    }

    // ---------------------------------------------------------------------------------- The filter in and out

    /// <summary>Shows <paramref name="filter"/>, every part of it a new one, its controls included.</summary>
    private void Load(BitDataGridFilterGroup? filter)
    {
        _current = filter;
        _root = ReadTree(filter);
        _count = _root.All().Count();
    }

    /// <summary>The filter as a tree of new parts that share nothing with it.</summary>
    private _BitFilterBuilderGroup ReadTree(BitDataGridFilterGroup? filter)
    {
        var count = 0;
        return Read(filter, 1);

        _BitFilterBuilderGroup Read(BitDataGridFilterGroup? group, int depth)
        {
            count++;
            var read = new _BitFilterBuilderGroup { Logic = group?.Logic ?? BitDataGridFilterLogic.And, Negated = group?.Negated ?? false };
            foreach (var child in group?.Children ?? [])
            {
                // Past the limits a filter may have nothing is applied, stored or copied, so nothing is shown there either.
                if (count >= BitDataGridFilter.MaxNodes) break;
                switch (child)
                {
                    case BitDataGridFilterGroup g when depth < BitDataGridFilter.MaxDepth:
                        read.Add(Read(g, depth + 1));
                        break;
                    case BitDataGridFilterDescriptor d:
                        count++;
                        var condition = new _BitFilterBuilderCondition
                        {
                            FieldId = d.ColumnId ?? string.Empty,
                            Operator = d.Operator,
                            Value = BitDataGridFilterCondition.Unwrap(d.Value) is System.Collections.IEnumerable items and not string
                                ? items.Cast<object?>().Select(BitDataGridFilterCondition.Unwrap).ToList()
                                : BitDataGridFilterCondition.Unwrap(d.Value),
                        };
                        TypeValue(condition);
                        read.Add(condition);
                        break;
                }
            }

            return read;
        }
    }

    /// <summary>The tree as a filter that shares nothing with it.</summary>
    private BitDataGridFilterGroup ToFilter()
    {
        return Write(_root);

        BitDataGridFilterGroup Write(_BitFilterBuilderGroup group) => new()
        {
            Logic = group.Logic,
            Negated = group.Negated,
            Children = [.. group.Children.Select(child => child is _BitFilterBuilderGroup g ? Write(g) : (BitDataGridFilterNode)ToDescriptor((_BitFilterBuilderCondition)child))],
        };
    }

    private BitDataGridFilterDescriptor ToDescriptor(_BitFilterBuilderCondition condition)
    {
        var field = FieldOf(condition);
        return new()
        {
            ColumnId = condition.FieldId,
            Operator = condition.Operator,
            Value = condition.Value is List<object?> items ? items.ConvertAll(v => Typed(field, v)) : Typed(field, condition.Value),
        };
    }

    /// <summary>Takes a change made to <paramref name="node"/>: draws it, raises it as a new filter, and says
    /// <paramref name="announcement"/> once the page has taken it.</summary>
    private async Task CommitAsync(_BitFilterBuilderNode node, string? announcement = null)
    {
        node.Changed();

        // A Value given with no way to hear of its changes is what the page wants shown, so the change is taken back.
        if (ValueHasBeenSet && ValueChanged.HasDelegate is false)
        {
            Load(Value);
            StateHasChanged();
            return;
        }

        _pendingAnnouncement = announcement ?? _pendingAnnouncement;
        var (couldAdd, couldAddGroup) = (CanAdd, CanAddGroup);
        _count = _root.All().Count();
        if (couldAdd != CanAdd || couldAddGroup != CanAddGroup)
        {
            // The room for more parts is the whole filter's, so the buttons of every group follow it.
            foreach (var group in _root.All().OfType<_BitFilterBuilderGroup>()) group.Changed();
        }

        var filter = ToFilter();
        if (_raising++ == 0) _raised.Add(_current);
        _raised.Add(filter);
        _current = filter;
        StateHasChanged();
        try
        {
            await AssignValue(filter);
        }
        finally
        {
            if (--_raising == 0)
            {
                _before = _raised[0];
                _raised.Clear();
                // The page's last word: a filter it did not take, or another it put in its place.
                if (ValueHasBeenSet && ReferenceEquals(Value, _current) is false && IsDisposed is false)
                {
                    Load(Value);
                    StateHasChanged();
                }

                if (_pendingAnnouncement is { } text)
                {
                    _pendingAnnouncement = null;
                    if (ReferenceEquals(_current, _before) is false)
                    {
                        Announce(text);
                        StateHasChanged();
                    }
                }
            }
        }
    }

    // ---------------------------------------------------------------------------------- Changing the tree

    private async Task AddConditionAsync(_BitFilterBuilderGroup group)
    {
        if (CanAdd is false) return;

        var condition = new _BitFilterBuilderCondition();
        group.Add(condition);
        group.ShowIssue = false;
        _focusAfterRender = () => FocusFieldAsync(condition);
        await CommitAsync(group, Words.ConditionAdded);
    }

    private async Task AddGroupAsync(_BitFilterBuilderGroup parent)
    {
        if (CanAddGroup is false || parent.Depth >= EffectiveMaxDepth) return;

        // With a condition in it, since a group of nothing filters nothing. It matches any of its parts where the group
        // around it matches all, which is what a group is nested for.
        var condition = new _BitFilterBuilderCondition();
        var group = new _BitFilterBuilderGroup
        {
            Logic = parent.Logic is BitDataGridFilterLogic.And ? BitDataGridFilterLogic.Or : BitDataGridFilterLogic.And,
        };
        group.Add(condition);
        parent.Add(group);
        parent.ShowIssue = false;
        _focusAfterRender = () => FocusFieldAsync(condition);
        await CommitAsync(parent, Words.GroupAdded);
    }

    /// <summary>Replaces the whole filter with a copy of the picked preset's. The outermost group stays the one it is, and
    /// the menu in its header with it, which has the focus.</summary>
    private async Task ApplyPresetAsync(BitMenuButtonItem? item)
    {
        if (Locked || item is null) return;

        var index = _presetItems.IndexOf(item);
        if (index < 0)
        {
            // The page listed other presets while the menu was closing: the one picked is the one of that name, if it is
            // still there and the only one.
            if (_presets.Count(p => p.Name == item.Text) != 1) return;
            index = _presets.FindIndex(p => p.Name == item.Text);
        }

        var preset = _presets[index];
        var read = ReadTree(preset.Filter);
        foreach (var child in _root.Children) child.Parent = null;
        _root.Children.Clear();
        foreach (var child in read.Children) _root.Add(child);
        _root.Logic = read.Logic;
        _root.Negated = read.Negated;
        await CommitAsync(_root, Format(w => w.PresetAppliedFormat, preset.Name));
    }

    private async Task RemoveAsync(_BitFilterBuilderNode node)
    {
        if (Locked || node.Parent is not { } parent) return;

        var index = parent.Children.IndexOf(node);
        if (index < 0) return;

        parent.Children.RemoveAt(index);
        node.Parent = null;
        if (node is _BitFilterBuilderGroup)
        {
            _focusAfterRender = () => parent.LogicPicker?.FocusAsync() ?? ValueTask.CompletedTask;
        }
        else
        {
            var next = parent.Children.Skip(index).OfType<_BitFilterBuilderCondition>().FirstOrDefault()
                       ?? parent.Children.Take(index).OfType<_BitFilterBuilderCondition>().LastOrDefault();
            _focusAfterRender = next is null ? () => FocusAddButtonAsync(parent) : () => FocusFieldAsync(next);
        }

        await CommitAsync(parent, node is _BitFilterBuilderGroup ? Words.GroupRemoved : Words.ConditionRemoved);
    }

    private async Task SetLogicAsync(_BitFilterBuilderGroup group, string? value)
    {
        if (Locked || value is null || value == LogicOf(group)) return;

        group.Logic = value is LogicAny or LogicNone ? BitDataGridFilterLogic.Or : BitDataGridFilterLogic.And;
        group.Negated = value is LogicNone or LogicNotAll;
        await CommitAsync(group);
    }

    private async Task SetFieldAsync(_BitFilterBuilderCondition condition, string? id)
    {
        if (Locked || string.IsNullOrEmpty(id) || id == condition.FieldId || _fieldsById.TryGetValue(id, out var field) is false) return;

        condition.FieldId = id;
        // The operator stays when the new field has it too, and the value when it can be one of the new field's.
        var op = condition.Operator;
        if (field.EffectiveOperators.Contains(op) is false) op = field.EffectiveOperators.FirstOrDefault();
        condition.Value = Fits(field, condition.Value) ? Reshape(condition.Value, condition.Operator, op) : null;
        condition.Operator = op;
        condition.ResetEditors();
        await CommitAsync(condition);
    }

    private async Task SetOperatorAsync(_BitFilterBuilderCondition condition, string? name)
    {
        if (Locked || Enum.TryParse<BitDataGridFilterOperator>(name, out var op) is false || op == condition.Operator) return;

        condition.Value = Reshape(condition.Value, condition.Operator, op);
        condition.Operator = op;
        condition.ResetEditors();
        await CommitAsync(condition);
    }

    /// <summary>
    /// Takes a value from one of <paramref name="editors"/>, those the condition had when it was drawn. An editor may send it
    /// late, one of the app's own that waits for something first: by then the condition may be about another field or
    /// operator, which has editors of its own, or gone, and the value is no answer to it any more.
    /// </summary>
    private async Task SetValueAsync(_BitFilterBuilderCondition condition, _BitFilterBuilderEditor[] editors, object? value)
    {
        if (Locked || ReferenceEquals(editors, condition.Editors) is false || ReferenceEquals(condition.Root, _root) is false) return;

        var field = FieldOf(condition);
        value = value is System.Collections.IEnumerable items and not string
            ? items.Cast<object?>().Select(v => Typed(field, v)).ToList()
            : Typed(field, value);
        if (value is List<object?> { Count: 0 } or "") value = null;
        if (SameValue(condition.Value, value)) return;

        condition.Value = value;
        await CommitAsync(condition);
    }

    private Task SetBoundAsync(_BitFilterBuilderCondition condition, _BitFilterBuilderEditor[] editors, int index, object? value)
    {
        BitDataGridFilterCondition.TryGetRange(condition.Value, out var from, out var to);
        if (index == 0) from = value;
        else to = value;

        if (from is "") from = null;
        if (to is "") to = null;
        return SetValueAsync(condition, editors, from is null && to is null ? null : new List<object?> { from, to });
    }

    // ---------------------------------------------------------------------------------- What is wrong

    private BitDataGridFilterIssueKind? IssueOf(_BitFilterBuilderNode node) => node switch
    {
        _BitFilterBuilderCondition condition => BitDataGridFilter.CheckCondition(ToDescriptor(condition), _fieldsById),
        _BitFilterBuilderGroup { Parent: not null, Children.Count: 0 } => BitDataGridFilterIssueKind.EmptyGroup,
        _ => null,
    };

    private string IssueText(BitDataGridFilterIssueKind kind) => kind switch
    {
        BitDataGridFilterIssueKind.MissingField => Words.IssueMissingField,
        BitDataGridFilterIssueKind.UnknownField or BitDataGridFilterIssueKind.UnknownProperty => Words.IssueUnknownField,
        BitDataGridFilterIssueKind.MissingOperator => Words.IssueMissingOperator,
        BitDataGridFilterIssueKind.OperatorNotAllowed => Words.IssueOperatorNotAllowed,
        BitDataGridFilterIssueKind.MissingValue => Words.IssueMissingValue,
        BitDataGridFilterIssueKind.EmptySet => Words.IssueEmptySet,
        BitDataGridFilterIssueKind.EmptyGroup => Words.IssueEmptyGroup,
        _ => Words.IssueInvalidValue,
    };

    private Dictionary<string, object> IssueAttributes(_BitFilterBuilderCondition condition)
        => new() { ["aria-invalid"] = "true", ["aria-describedby"] = IssueId(condition) };

    private void HandleFocusIn(_BitFilterBuilderCondition condition) => condition.FocusToken++;

    private void HandleFocusOut(_BitFilterBuilderCondition condition) => _ = CheckLeftAsync(condition);

    private void HandlePopupOpen(_BitFilterBuilderCondition condition) => condition.PopupOpen = true;

    private void HandlePopupClose(_BitFilterBuilderCondition condition)
    {
        condition.PopupOpen = false;
        _ = CheckLeftAsync(condition);
    }

    /// <summary>
    /// Shows what is wrong with a condition once the focus is gone from it, never while it goes from one of its controls to
    /// the next or sits in the list one of them opened, which is outside the condition in the page. Whoever only reads the
    /// filter has nothing to put right, so there only ValidateAsync shows it.
    /// </summary>
    private async Task CheckLeftAsync(_BitFilterBuilderCondition condition)
    {
        if (ReadOnly || condition.ShowIssue) return;

        var token = ++condition.FocusToken;
        await Task.Delay(LeaveDelay);

        try
        {
            await InvokeAsync(() =>
            {
                if (token != condition.FocusToken || condition.PopupOpen || condition.ShowIssue || ReadOnly || IsDisposed) return;

                condition.ShowIssue = true;
                condition.Changed();
                StateHasChanged();
            });
        }
        catch (ObjectDisposedException) { } // the circuit went away while the focus did
    }

    // ---------------------------------------------------------------------------------- The focus

    private static ValueTask FocusSafelyAsync(Func<ValueTask> focus) => ElementReferenceExtensions.FocusSafelyAsync(focus);

    private static ValueTask FocusFieldAsync(_BitFilterBuilderCondition condition) => condition.FieldPicker?.FocusAsync() ?? ValueTask.CompletedTask;

    // A read-only builder has no buttons that add: how the group matches is what is left of its header.
    private ValueTask FocusAddButtonAsync(_BitFilterBuilderGroup group)
        => (ReadOnly ? group.LogicPicker?.FocusAsync() : group.AddButton?.FocusAsync()) ?? ValueTask.CompletedTask;

    private ValueTask FocusIssueAsync(_BitFilterBuilderNode node)
    {
        if (node is _BitFilterBuilderGroup group) return FocusAddButtonAsync(group);
        if (node is not _BitFilterBuilderCondition condition) return ValueTask.CompletedTask;

        return IssueOf(condition) switch
        {
            BitDataGridFilterIssueKind.MissingField or BitDataGridFilterIssueKind.UnknownField => FocusFieldAsync(condition),
            BitDataGridFilterIssueKind.MissingOperator or BitDataGridFilterIssueKind.OperatorNotAllowed => FocusOperator(),
            // An editor of the app's own is not one the builder can focus: the operator is the nearest it can.
            _ => condition.Editors[0].Focus is { } focus ? focus() : FocusOperator(),
        };

        ValueTask FocusOperator() => condition.OperatorPicker?.FocusAsync() ?? ValueTask.CompletedTask;
    }
}
