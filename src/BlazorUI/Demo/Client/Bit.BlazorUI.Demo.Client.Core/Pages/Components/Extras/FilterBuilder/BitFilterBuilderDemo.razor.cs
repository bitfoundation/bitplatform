using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.FilterBuilder;

public partial class BitFilterBuilderDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "Classes",
            Type = "BitFilterBuilderClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the filter builder.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "DefaultValue",
            Type = "BitDataGridFilterGroup?",
            DefaultValue = "null",
            Description = "The filter the builder starts with when Value is not set.",
            LinkType = LinkType.Link,
            Href = "#filter-group",
        },
        new()
        {
            Name = "EmptyTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "What a builder with no conditions shows, in place of EmptyText.",
        },
        new()
        {
            Name = "EmptyText",
            Type = "string?",
            DefaultValue = "null",
            Description = "What a builder with no conditions says. Defaults to the EmptyText of Strings, and without one to BitStrings' NoItemsFound.",
        },
        new()
        {
            Name = "Fields",
            Type = "IEnumerable<BitDataGridFilterField>?",
            DefaultValue = "null",
            Description = "What a condition can be about. The type of a field picks its operators and the editor of its values, unless the field names its own; BitDataGridFilterField.From lists the properties of a type. Without any, no condition can be made.",
            LinkType = LinkType.Link,
            Href = "#filter-field",
        },
        new()
        {
            Name = "MaxDepth",
            Type = "int",
            DefaultValue = "3",
            Description = "How deep groups can nest, the outermost one being the first; 1 is a list of conditions with no groups in it. A deeper filter handed to the builder is shown whole; only adding a group stops here.",
        },
        new()
        {
            Name = "Presets",
            Type = "IEnumerable<BitFilterBuilderPreset>?",
            DefaultValue = "null",
            Description = "Ready-made filters, listed in a menu in the header of the outermost group: picking one replaces the whole filter with a copy of it.",
            LinkType = LinkType.Link,
            Href = "#preset",
        },
        new()
        {
            Name = "ReadOnly",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the filter can be read and not changed: its controls are read-only, and there are no buttons to add or remove anything, nor Presets. Unlike in a disabled builder, the controls can still be focused and read.",
        },
        new()
        {
            Name = "ShowNegate",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether every group can be negated: its picker offers None and Not all besides All and Any. A group that is negated already offers them either way.",
        },
        new()
        {
            Name = "ShowSummary",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the filter is written out as a sentence under the builder, as BitDataGridFilter.Describe writes it. Screen readers are given the sentence either way.",
        },
        new()
        {
            Name = "Strings",
            Type = "BitFilterBuilderStrings?",
            DefaultValue = "null",
            Description = "The words of the builder, to translate or reword them. To change them on a builder already shown, give it another instance.",
            LinkType = LinkType.Link,
            Href = "#strings",
        },
        new()
        {
            Name = "Styles",
            Type = "BitFilterBuilderClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the filter builder.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "Value",
            Type = "BitDataGridFilterGroup?",
            DefaultValue = "null",
            Description = "The filter. The builder never changes the one it is given: every change - a pick, a part added or removed, a value once typing pauses - raises ValueChanged with a new one. To have it show a filter changed in place, give it another instance (BitDataGridFilter.Clone).",
            LinkType = LinkType.Link,
            Href = "#filter-group",
        },
        new()
        {
            Name = "ValueChanged",
            Type = "EventCallback<BitDataGridFilterGroup?>",
            DefaultValue = "",
            Description = "The callback for when the filter was changed, with the new one.",
            LinkType = LinkType.Link,
            Href = "#filter-group",
        },
        new()
        {
            Name = "ValueEditors",
            Type = "IReadOnlyDictionary<string, RenderFragment<BitFilterBuilderValueContext>>?",
            DefaultValue = "null",
            Description = "The app's own value editors by key, beside the built-in ones and in place of those they share a key with: a field uses the one its Editor names. The built-in keys are text, number, date, datetime, datetimeoffset, time, boolean and options.",
            LinkType = LinkType.Link,
            Href = "#value-context",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new() { Name = "AddConditionAsync", Type = "Task", DefaultValue = "", Description = "Adds a condition at the end of the outermost group and moves the focus to its field picker. It does nothing while the builder is disabled or read-only." },
        new() { Name = "ClearAsync", Type = "Task", DefaultValue = "", Description = "Removes every condition and group, leaving an empty filter. It does nothing while the builder is disabled or read-only." },
        new() { Name = "FocusAsync", Type = "ValueTask", DefaultValue = "", Description = "Moves the focus to the first condition's field picker, or to the button that adds one when there is none." },
        new() { Name = "ValidateAsync", Type = "Task<bool>", DefaultValue = "", Description = "Shows everything that is wrong with the filter, the conditions still being filled in included, and moves the focus to the first of them. Answers true when nothing is wrong as far as the fields say. BitDataGridFilter.Validate lists what is wrong, and BitDataGridFilter.Validate<TItem> also checks the fields against the rows, which the builder does not know." },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "filter-group",
            Title = "BitDataGridFilterGroup",
            Description = "A group of a filter: its parts, conditions and other groups, and whether a row has to match all or any of them. A filter is the group that holds the rest. Conditions still missing something are left out as it is applied.",
            Parameters =
            [
                new() { Name = "Children", Type = "List<BitDataGridFilterNode>", DefaultValue = "[]", Description = "The parts of the group: conditions (BitDataGridFilterDescriptor) and groups (BitDataGridFilterGroup).", LinkType = LinkType.Link, Href = "#filter-descriptor" },
                new() { Name = "Logic", Type = "BitDataGridFilterLogic", DefaultValue = "BitDataGridFilterLogic.And", Description = "Whether a row has to match all of the parts or any of them.", LinkType = LinkType.Link, Href = "#filter-logic-enum" },
                new() { Name = "Negated", Type = "bool", DefaultValue = "false", Description = "Whether the group keeps the rows that do not match it." },
            ]
        },
        new()
        {
            Id = "filter-descriptor",
            Title = "BitDataGridFilterDescriptor",
            Description = "A condition of a filter, the one the DataGrid filters its columns by.",
            Parameters =
            [
                new() { Name = "ColumnId", Type = "string", DefaultValue = "", Description = "The Id of the field the condition is about; empty while it is still to be picked." },
                new() { Name = "Operator", Type = "BitDataGridFilterOperator", DefaultValue = "BitDataGridFilterOperator.Unspecified", Description = "How the field is compared with the value.", LinkType = LinkType.Link, Href = "#filter-operator-enum" },
                new() { Name = "Value", Type = "object?", DefaultValue = "null", Description = "The value: one of the field's type, a list of them for In and NotIn, or a list of the two bounds (a null one is open) for Between and NotBetween." },
            ]
        },
        new()
        {
            Id = "filter-field",
            Title = "BitDataGridFilterField",
            Description = "What a condition can be about. The fields handed to BitDataGridFilter are the only properties a filter can read.",
            Parameters =
            [
                new() { Name = "Id", Type = "string", DefaultValue = "", Description = "How a condition names the field: what its ColumnId holds." },
                new() { Name = "DataType", Type = "BitDataGridColumnDataType", DefaultValue = "BitDataGridColumnDataType.Auto", Description = "The data type that picks the operators and the editor of the field; worked out from ValueType when Auto." },
                new() { Name = "Editor", Type = "string?", DefaultValue = "null", Description = "The key of the editor of the field's values: one of ValueEditors, or a built-in one." },
                new() { Name = "Group", Type = "string?", DefaultValue = "null", Description = "A heading the field is listed under in the field picker." },
                new() { Name = "Operators", Type = "IReadOnlyList<BitDataGridFilterOperator>?", DefaultValue = "null", Description = "The only operators a condition on the field can use; the ones of its data type when null.", LinkType = LinkType.Link, Href = "#filter-operator-enum" },
                new() { Name = "Options", Type = "IReadOnlyList<BitDataGridFilterOption>?", DefaultValue = "null", Description = "The values of the field, each a Value and the Text it is shown by, when they come from a closed list. An enum lists its members." },
                new() { Name = "Path", Type = "string?", DefaultValue = "null", Description = "The property of the rows the field reads, as a dotted path (Customer.City); Id when null." },
                new() { Name = "Title", Type = "string?", DefaultValue = "null", Description = "What the field is shown by; Id when null." },
                new() { Name = "ValueType", Type = "Type?", DefaultValue = "null", Description = "The type of the field's values." },
                new() { Name = "From", Type = "List<BitDataGridFilterField>", DefaultValue = "", Description = "static From<TItem>() - a field for each public readable property of a simple type, titled by its [Display] name." },
            ]
        },
        new()
        {
            Id = "filter-api",
            Title = "BitDataGridFilter",
            Description = "What an app does with a filter, with or without the builder. All of its members are static.",
            Parameters =
            [
                new() { Name = "Apply", Type = "IEnumerable<TItem> / IQueryable<TItem>", DefaultValue = "", Description = "Apply(source, filter, fields) - the rows the filter keeps: over a list in memory, or composed onto an IQueryable as one Where a provider such as EF Core runs at the source." },
                new() { Name = "ToPredicate", Type = "Func<TItem, bool>", DefaultValue = "", Description = "ToPredicate<TItem>(filter, fields) - the filter as a test of one row." },
                new() { Name = "ToExpression", Type = "Expression<Func<TItem, bool>>?", DefaultValue = "", Description = "ToExpression<TItem>(filter, fields) - the filter as an expression for a provider to translate." },
                new() { Name = "Validate", Type = "IReadOnlyList<BitDataGridFilterIssue>", DefaultValue = "", Description = "Validate(filter, fields) - what keeps parts of the filter from being applied, each a Node and a Kind." },
                new() { Name = "Describe", Type = "string", DefaultValue = "", Description = "Describe(filter, fields, strings, culture) - the filter as a sentence for people." },
                new() { Name = "ToJson", Type = "string", DefaultValue = "", Description = "ToJson(filter) - the filter as JSON." },
                new() { Name = "TryFromJson", Type = "bool", DefaultValue = "", Description = "TryFromJson(json, fields, out filter) - reads a filter ToJson wrote, its values turned into those of the fields; false for anything else. FromJson throws instead." },
                new() { Name = "Clone", Type = "BitDataGridFilterGroup?", DefaultValue = "", Description = "Clone(filter) - a copy that shares nothing with the filter.", LinkType = LinkType.Link, Href = "#filter-group" },
            ]
        },
        new()
        {
            Id = "preset",
            Title = "BitFilterBuilderPreset",
            Description = "A ready-made filter the builder offers.",
            Parameters =
            [
                new() { Name = "Filter", Type = "BitDataGridFilterGroup?", DefaultValue = "null", Description = "The filter the builder shows a copy of once the preset is picked; null for one with no conditions, which matches everything.", LinkType = LinkType.Link, Href = "#filter-group" },
                new() { Name = "Name", Type = "string?", DefaultValue = "null", Description = "What the preset is listed by. One without a name is not listed." },
            ]
        },
        new()
        {
            Id = "value-context",
            Title = "BitFilterBuilderValueContext",
            Description = "What a value editor of the builder is given. For In and NotIn the value is the list of all of them; for Between and NotBetween the editor is drawn once for each bound.",
            Parameters =
            [
                new() { Name = "AriaLabel", Type = "string", DefaultValue = "", Description = "What to name the editor by for screen readers." },
                new() { Name = "Disabled", Type = "bool", DefaultValue = "false", Description = "Whether the builder is disabled, and the editor with it." },
                new() { Name = "Field", Type = "BitDataGridFilterField", DefaultValue = "", Description = "The field the condition is about.", LinkType = LinkType.Link, Href = "#filter-field" },
                new() { Name = "Issue", Type = "string?", DefaultValue = "null", Description = "The message of what is wrong with the value, once the builder shows it." },
                new() { Name = "Operator", Type = "BitDataGridFilterOperator", DefaultValue = "", Description = "The operator of the condition.", LinkType = LinkType.Link, Href = "#filter-operator-enum" },
                new() { Name = "ReadOnly", Type = "bool", DefaultValue = "false", Description = "Whether the builder is read-only, and the editor with it: a value it sets is not taken." },
                new() { Name = "Value", Type = "object?", DefaultValue = "null", Description = "The value to show, or null when there is none yet." },
                new() { Name = "SetValueAsync", Type = "Task", DefaultValue = "", Description = "SetValueAsync(value) - sets the value, which is turned into one of the field's type; null leaves the condition without one." },
            ]
        },
        new()
        {
            Id = "strings",
            Title = "BitFilterBuilderStrings",
            Description = "The words of the builder and of the sentence BitDataGridFilter.Describe writes. Every property defaults to the English text.",
            Parameters =
            [
                new() { Name = "AddCondition", Type = "string", DefaultValue = "\"Add condition\"", Description = "The button that adds a condition to a group." },
                new() { Name = "AddGroup", Type = "string", DefaultValue = "\"Add group\"", Description = "The button that adds a group inside a group." },
                new() { Name = "AfterFormat", Type = "string", DefaultValue = "\"{0} is after {1}\"", Description = "A GreaterThan condition on a date, and a NotBetween with no lower bound." },
                new() { Name = "All", Type = "string", DefaultValue = "\"All\"", Description = "The choice of a group that matches when all of its parts do." },
                new() { Name = "AllLabel", Type = "string", DefaultValue = "\"All of the following conditions\"", Description = "What screen readers call a group that matches when all of its parts do." },
                new() { Name = "And", Type = "string", DefaultValue = "\"and\"", Description = "The word that joins the parts of a group that matches all of them." },
                new() { Name = "Any", Type = "string", DefaultValue = "\"Any\"", Description = "The choice of a group that matches when any of its parts does." },
                new() { Name = "AnyLabel", Type = "string", DefaultValue = "\"Any of the following conditions\"", Description = "What screen readers call a group that matches when any of its parts does." },
                new() { Name = "BeforeFormat", Type = "string", DefaultValue = "\"{0} is before {1}\"", Description = "A LessThan condition on a date, and a NotBetween with no upper bound." },
                new() { Name = "BetweenFormat", Type = "string", DefaultValue = "\"{0} is between {1} and {2}\"", Description = "A condition of Between." },
                new() { Name = "BlankValue", Type = "string", DefaultValue = "\"blank\"", Description = "The missing (null) value, as one of the values of a list." },
                new() { Name = "Cleared", Type = "string", DefaultValue = "\"All conditions removed\"", Description = "Said when every condition was removed at once." },
                new() { Name = "ConditionAdded", Type = "string", DefaultValue = "\"Condition added\"", Description = "Said when a condition was added." },
                new() { Name = "ConditionLabelFormat", Type = "string", DefaultValue = "\"Condition {0} of {1}\"", Description = "What screen readers call a condition: its place ({0}) among its group's conditions ({1})." },
                new() { Name = "ConditionRemoved", Type = "string", DefaultValue = "\"Condition removed\"", Description = "Said when a condition was removed." },
                new() { Name = "ContainsFormat", Type = "string", DefaultValue = "\"{0} contains {1}\"", Description = "A condition of Contains." },
                new() { Name = "DoesNotContainFormat", Type = "string", DefaultValue = "\"{0} doesn't contain {1}\"", Description = "A condition of DoesNotContain." },
                new() { Name = "EmptyText", Type = "string", DefaultValue = "BitStrings.Current.NoItemsFound", Description = "Shown when there are no conditions, unless the builder has an EmptyText or an EmptyTemplate. Defaults to BitStrings.NoItemsFound, read from BitStrings.Current each time it is shown until a text of its own is set." },
                new() { Name = "EndsWithFormat", Type = "string", DefaultValue = "\"{0} ends with {1}\"", Description = "A condition of EndsWith." },
                new() { Name = "EqualsFormat", Type = "string", DefaultValue = "\"{0} is {1}\"", Description = "A condition of Equals." },
                new() { Name = "False", Type = "string", DefaultValue = "\"No\"", Description = "The false value of a yes-or-no field." },
                new() { Name = "FieldLabel", Type = "string", DefaultValue = "\"Field\"", Description = "What screen readers call the field picker of a condition." },
                new() { Name = "FieldPlaceholder", Type = "string", DefaultValue = "\"Choose a field\"", Description = "The field picker of a condition that has no field yet." },
                new() { Name = "FieldSearchPlaceholder", Type = "string", DefaultValue = "\"Search fields\"", Description = "The search box of the field picker, shown when there are many fields." },
                new() { Name = "FromLabel", Type = "string", DefaultValue = "\"From\"", Description = "What screen readers call the editor of the lower bound of a range." },
                new() { Name = "GreaterThanFormat", Type = "string", DefaultValue = "\"{0} is greater than {1}\"", Description = "A condition of GreaterThan, and a NotBetween with no lower bound." },
                new() { Name = "GreaterThanOrEqualFormat", Type = "string", DefaultValue = "\"{0} is at least {1}\"", Description = "A condition of GreaterThanOrEqual, and a Between with no upper bound." },
                new() { Name = "GroupAdded", Type = "string", DefaultValue = "\"Group added\"", Description = "Said when a group was added." },
                new() { Name = "GroupFormat", Type = "string", DefaultValue = "\"({0})\"", Description = "A group of more than one part inside another ({0}, its parts)." },
                new() { Name = "GroupRemoved", Type = "string", DefaultValue = "\"Group removed\"", Description = "Said when a group was removed." },
                new() { Name = "InFormat", Type = "string", DefaultValue = "\"{0} is any of {1}\"", Description = "A condition of In." },
                new() { Name = "IsEmptyFormat", Type = "string", DefaultValue = "\"{0} is blank\"", Description = "A condition of IsEmpty." },
                new() { Name = "IsNotEmptyFormat", Type = "string", DefaultValue = "\"{0} is not blank\"", Description = "A condition of IsNotEmpty." },
                new() { Name = "IssueEmptyGroup", Type = "string", DefaultValue = "\"Add a condition to this group, or remove it.\"", Description = "Shown at a group that holds nothing." },
                new() { Name = "IssueEmptySet", Type = "string", DefaultValue = "\"Add at least one value.\"", Description = "Shown at a condition whose list of values is empty." },
                new() { Name = "IssueInvalidValue", Type = "string", DefaultValue = "\"This value can't be used with the field.\"", Description = "Shown at a condition whose value cannot be one of its field." },
                new() { Name = "IssueMissingField", Type = "string", DefaultValue = "\"Choose a field.\"", Description = "Shown at a condition with no field." },
                new() { Name = "IssueMissingOperator", Type = "string", DefaultValue = "\"Choose an operator.\"", Description = "Shown at a condition with no operator." },
                new() { Name = "IssueMissingValue", Type = "string", DefaultValue = "\"Enter a value.\"", Description = "Shown at a condition with no value." },
                new() { Name = "IssueOperatorNotAllowed", Type = "string", DefaultValue = "\"This operator can't be used with the field.\"", Description = "Shown at a condition whose operator its field cannot be compared by." },
                new() { Name = "IssueUnknownField", Type = "string", DefaultValue = "\"This field is no longer available.\"", Description = "Shown at a condition on a field the builder does not have." },
                new() { Name = "LessThanFormat", Type = "string", DefaultValue = "\"{0} is less than {1}\"", Description = "A condition of LessThan, and a NotBetween with no upper bound." },
                new() { Name = "LessThanOrEqualFormat", Type = "string", DefaultValue = "\"{0} is at most {1}\"", Description = "A condition of LessThanOrEqual, and a Between with no lower bound." },
                new() { Name = "ListSeparator", Type = "string", DefaultValue = "\", \"", Description = "What separates the values of a list." },
                new() { Name = "LogicLabel", Type = "string", DefaultValue = "\"Match\"", Description = "What screen readers call the picker of whether a group matches all or any of its parts." },
                new() { Name = "LogicPrefix", Type = "string", DefaultValue = "\"Match\"", Description = "The words before the picker of whether a group matches all or any of its parts." },
                new() { Name = "LogicSuffix", Type = "string", DefaultValue = "\"of the following\"", Description = "The words after the picker of whether a group matches all or any of its parts." },
                new() { Name = "NestedGroupLabelFormat", Type = "string", DefaultValue = "\"Group at level {1}: {0}\"", Description = "What screen readers call a group inside another: what it matches ({0}) and how deep it is ({1}, 2 for a group right inside the outermost one)." },
                new() { Name = "None", Type = "string", DefaultValue = "\"None\"", Description = "The choice of a negated group that matches when none of its parts does." },
                new() { Name = "NoneLabel", Type = "string", DefaultValue = "\"None of the following conditions\"", Description = "What screen readers call a group that matches when none of its parts does." },
                new() { Name = "NoProblems", Type = "string", DefaultValue = "\"No problems\"", Description = "Said when the filter was checked and nothing is wrong with it." },
                new() { Name = "NotAll", Type = "string", DefaultValue = "\"Not all\"", Description = "The choice of a negated group that matches when at least one of its parts does not." },
                new() { Name = "NotAllLabel", Type = "string", DefaultValue = "\"Not all of the following conditions\"", Description = "What screen readers call a group that matches when at least one of its parts does not." },
                new() { Name = "NotBetweenFormat", Type = "string", DefaultValue = "\"{0} is not between {1} and {2}\"", Description = "A condition of NotBetween." },
                new() { Name = "NotEqualsFormat", Type = "string", DefaultValue = "\"{0} is not {1}\"", Description = "A condition of NotEquals." },
                new() { Name = "NotFormat", Type = "string", DefaultValue = "\"not ({0})\"", Description = "A negated group ({0}, its parts)." },
                new() { Name = "NotInFormat", Type = "string", DefaultValue = "\"{0} is none of {1}\"", Description = "A condition of NotIn." },
                new() { Name = "OnOrAfterFormat", Type = "string", DefaultValue = "\"{0} is on or after {1}\"", Description = "A GreaterThanOrEqual condition on a date, and a Between with no upper bound." },
                new() { Name = "OnOrBeforeFormat", Type = "string", DefaultValue = "\"{0} is on or before {1}\"", Description = "A LessThanOrEqual condition on a date, and a Between with no lower bound." },
                new() { Name = "OperatorAfter", Type = "string", DefaultValue = "\"is after\"", Description = "GreaterThan on a date, as a choice of the operator picker." },
                new() { Name = "OperatorBefore", Type = "string", DefaultValue = "\"is before\"", Description = "LessThan on a date, as a choice of the operator picker." },
                new() { Name = "OperatorBetween", Type = "string", DefaultValue = "\"is between\"", Description = "Between, as a choice of the operator picker." },
                new() { Name = "OperatorContains", Type = "string", DefaultValue = "\"contains\"", Description = "Contains, as a choice of the operator picker." },
                new() { Name = "OperatorDoesNotContain", Type = "string", DefaultValue = "\"doesn't contain\"", Description = "DoesNotContain, as a choice of the operator picker." },
                new() { Name = "OperatorEndsWith", Type = "string", DefaultValue = "\"ends with\"", Description = "EndsWith, as a choice of the operator picker." },
                new() { Name = "OperatorEquals", Type = "string", DefaultValue = "\"is\"", Description = "Equals, as a choice of the operator picker." },
                new() { Name = "OperatorGreaterThan", Type = "string", DefaultValue = "\"is greater than\"", Description = "GreaterThan, as a choice of the operator picker." },
                new() { Name = "OperatorGreaterThanOrEqual", Type = "string", DefaultValue = "\"is at least\"", Description = "GreaterThanOrEqual, as a choice of the operator picker." },
                new() { Name = "OperatorIn", Type = "string", DefaultValue = "\"is any of\"", Description = "In, as a choice of the operator picker." },
                new() { Name = "OperatorIsEmpty", Type = "string", DefaultValue = "\"is blank\"", Description = "IsEmpty, as a choice of the operator picker." },
                new() { Name = "OperatorIsNotEmpty", Type = "string", DefaultValue = "\"is not blank\"", Description = "IsNotEmpty, as a choice of the operator picker." },
                new() { Name = "OperatorLabel", Type = "string", DefaultValue = "\"Operator\"", Description = "What screen readers call the operator picker of a condition." },
                new() { Name = "OperatorLessThan", Type = "string", DefaultValue = "\"is less than\"", Description = "LessThan, as a choice of the operator picker." },
                new() { Name = "OperatorLessThanOrEqual", Type = "string", DefaultValue = "\"is at most\"", Description = "LessThanOrEqual, as a choice of the operator picker." },
                new() { Name = "OperatorNotBetween", Type = "string", DefaultValue = "\"is not between\"", Description = "NotBetween, as a choice of the operator picker." },
                new() { Name = "OperatorNotEquals", Type = "string", DefaultValue = "\"is not\"", Description = "NotEquals, as a choice of the operator picker." },
                new() { Name = "OperatorNotIn", Type = "string", DefaultValue = "\"is none of\"", Description = "NotIn, as a choice of the operator picker." },
                new() { Name = "OperatorOnOrAfter", Type = "string", DefaultValue = "\"is on or after\"", Description = "GreaterThanOrEqual on a date, as a choice of the operator picker." },
                new() { Name = "OperatorOnOrBefore", Type = "string", DefaultValue = "\"is on or before\"", Description = "LessThanOrEqual on a date, as a choice of the operator picker." },
                new() { Name = "OperatorPlaceholder", Type = "string", DefaultValue = "\"Choose an operator\"", Description = "The operator picker of a condition that has no operator yet." },
                new() { Name = "OperatorStartsWith", Type = "string", DefaultValue = "\"starts with\"", Description = "StartsWith, as a choice of the operator picker." },
                new() { Name = "Or", Type = "string", DefaultValue = "\"or\"", Description = "The word that joins the parts of a group that matches any of them." },
                new() { Name = "PresetAppliedFormat", Type = "string", DefaultValue = "\"{0} applied\"", Description = "Said when a preset ({0}, its name) replaced the filter." },
                new() { Name = "Presets", Type = "string", DefaultValue = "\"Presets\"", Description = "The button that opens the menu of the ready-made filters." },
                new() { Name = "ProblemsFormat", Type = "string", DefaultValue = "\"{0} problems\"", Description = "Said when the filter was checked and several things ({0}) are wrong with it." },
                new() { Name = "ProblemText", Type = "string", DefaultValue = "\"1 problem\"", Description = "Said when the filter was checked and one thing is wrong with it." },
                new() { Name = "RangeSeparator", Type = "string", DefaultValue = "\"and\"", Description = "The word between the two bounds of a range." },
                new() { Name = "RemoveCondition", Type = "string", DefaultValue = "\"Remove condition\"", Description = "The button that removes a condition." },
                new() { Name = "RemoveGroup", Type = "string", DefaultValue = "\"Remove group\"", Description = "The button that removes a group with everything in it." },
                new() { Name = "StartsWithFormat", Type = "string", DefaultValue = "\"{0} starts with {1}\"", Description = "A condition of StartsWith." },
                new() { Name = "TextValueFormat", Type = "string", DefaultValue = "\"\\u201C{0}\\u201D\"", Description = "A text value ({0}), set apart from the words around it." },
                new() { Name = "TimeLabelFormat", Type = "string", DefaultValue = "\"{0}, time\"", Description = "What screen readers call the editor of the time of a date; {0} is what the editor of its day is called." },
                new() { Name = "ToLabel", Type = "string", DefaultValue = "\"To\"", Description = "What screen readers call the editor of the upper bound of a range." },
                new() { Name = "True", Type = "string", DefaultValue = "\"Yes\"", Description = "The true value of a yes-or-no field." },
                new() { Name = "ValueLabel", Type = "string", DefaultValue = "\"Value\"", Description = "What screen readers call the editor of the value of a condition." },
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitFilterBuilderClassStyles",
            Parameters =
            [
                new() { Name = "Root", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the root element of the BitFilterBuilder." },
                new() { Name = "Group", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every group of the BitFilterBuilder, the outermost one included." },
                new() { Name = "GroupHeader", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the header of every group of the BitFilterBuilder: its logic picker and its buttons." },
                new() { Name = "Logic", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the picker of whether a group matches all or any of its parts, with the words around it." },
                new() { Name = "Presets", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the button of the BitFilterBuilder that opens the menu of its presets." },
                new() { Name = "Condition", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every condition of the BitFilterBuilder." },
                new() { Name = "Field", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the field picker of every condition of the BitFilterBuilder." },
                new() { Name = "Operator", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the operator picker of every condition of the BitFilterBuilder." },
                new() { Name = "Value", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the part of every condition of the BitFilterBuilder that holds its value's editors." },
                new() { Name = "AddButton", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the buttons of the BitFilterBuilder that add a condition or a group." },
                new() { Name = "RemoveButton", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the buttons of the BitFilterBuilder that remove a condition or a group." },
                new() { Name = "Empty", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for what a BitFilterBuilder with no conditions shows." },
                new() { Name = "Summary", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the sentence of the filter under the BitFilterBuilder." },
                new() { Name = "Issue", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the message of a problem of the BitFilterBuilder." },
            ]
        },
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        new()
        {
            Id = "filter-logic-enum",
            Name = "BitDataGridFilterLogic",
            Description = "How the parts of a group are combined.",
            Items =
            [
                new() { Name = "And", Value = "0", Description = "A row has to match all of the parts." },
                new() { Name = "Or", Value = "1", Description = "A row has to match any of the parts." },
            ]
        },
        new()
        {
            Id = "filter-operator-enum",
            Name = "BitDataGridFilterOperator",
            Description = "How a condition compares its field with its value.",
            Items =
            [
                new() { Name = "Unspecified", Value = "0", Description = "No operator selected. The default value; such a filter is treated as omitted/invalid." },
                new() { Name = "Contains", Value = "1", Description = "The text of the value contains the term, ignoring case." },
                new() { Name = "DoesNotContain", Value = "2", Description = "The text of the value does not contain the term, ignoring case." },
                new() { Name = "StartsWith", Value = "3", Description = "The text of the value starts with the term, ignoring case." },
                new() { Name = "EndsWith", Value = "4", Description = "The text of the value ends with the term, ignoring case." },
                new() { Name = "Equals", Value = "5", Description = "The value equals the operand. A null operand matches the rows whose value is null." },
                new() { Name = "NotEquals", Value = "6", Description = "The value does not equal the operand." },
                new() { Name = "GreaterThan", Value = "7", Description = "The value is greater than the operand. A null value never matches." },
                new() { Name = "GreaterThanOrEqual", Value = "8", Description = "The value is greater than or equal to the operand. A null value never matches." },
                new() { Name = "LessThan", Value = "9", Description = "The value is less than the operand. A null value never matches." },
                new() { Name = "LessThanOrEqual", Value = "10", Description = "The value is less than or equal to the operand. A null value never matches." },
                new() { Name = "IsEmpty", Value = "11", Description = "The value is null or its text is empty. Takes no operand." },
                new() { Name = "IsNotEmpty", Value = "12", Description = "The value is neither null nor empty text. Takes no operand." },
                new() { Name = "In", Value = "13", Description = "The value equals any member of a set. Value is a collection (any IEnumerable other than a string); an empty set carries no criteria and applies no filter. A null member matches rows whose value is null." },
                new() { Name = "NotIn", Value = "14", Description = "The value equals no member of a set - the negation of In." },
                new() { Name = "Between", Value = "15", Description = "The value lies between two bounds, both included. Value is a collection of two members, [from, to]; a missing (null or blank) bound leaves that side open, and with neither the filter carries no criteria. A date bound at midnight stands for its whole day, so [1 Jan, 31 Jan] includes all of 31 January. A null value never matches. The grid's filter row does not offer it." },
                new() { Name = "NotBetween", Value = "16", Description = "The value lies outside the two bounds - the negation of Between, except that a null value never matches either." },
            ]
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new() { Name = "--bit-FilterBuilder-gap", DefaultValue = "spacing(1)", Description = "Space between the parts of a group." },
        new() { Name = "--bit-FilterBuilder-group-background", DefaultValue = "transparent", Description = "The background of the outermost group." },
        new() { Name = "--bit-FilterBuilder-group-border-color", DefaultValue = "--bit-clr-brd-sec", Description = "The border of every group." },
        new() { Name = "--bit-FilterBuilder-group-padding", DefaultValue = "spacing(1.5)", Description = "Space inside the border of a group." },
        new() { Name = "--bit-FilterBuilder-guide-color", DefaultValue = "--bit-clr-brd-pri", Description = "The line at the start of a group inside another." },
        new() { Name = "--bit-FilterBuilder-issue-color", DefaultValue = "--bit-clr-err-fg", Description = "The message of a problem." },
        new() { Name = "--bit-FilterBuilder-nested-group-background", DefaultValue = "--bit-clr-bg-sec", Description = "The background of a group inside another." },
        new() { Name = "--bit-FilterBuilder-summary-color", DefaultValue = "--bit-clr-fg-sec", Description = "The sentence under the builder." },
    ];



    public enum Availability
    {
        [Display(Name = "In stock")] InStock,
        [Display(Name = "On order")] OnOrder,
        Discontinued,
    }

    public class Product
    {
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        public decimal Price { get; set; }
        public int? Rating { get; set; }
        public DateOnly Released { get; set; }
        public Availability Availability { get; set; }
        public bool Featured { get; set; }
    }

    // A field for each property a filter can be about, with its type.
    private static readonly List<BitDataGridFilterField> fields = BitDataGridFilterField.From<Product>();

    private BitDataGridFilterGroup? basicFilter = new()
    {
        Children =
        [
            new BitDataGridFilterDescriptor { ColumnId = "Price", Operator = BitDataGridFilterOperator.LessThan, Value = 100m },
            new BitDataGridFilterGroup
            {
                Logic = BitDataGridFilterLogic.Or,
                Children =
                [
                    new BitDataGridFilterDescriptor { ColumnId = "Featured", Operator = BitDataGridFilterOperator.Equals, Value = true },
                    new BitDataGridFilterDescriptor { ColumnId = "Rating", Operator = BitDataGridFilterOperator.GreaterThanOrEqual, Value = 4 },
                ],
            },
        ],
    };

    private static readonly Product[] products =
    [
        new() { Name = "Desk lamp", Category = "Lighting", Price = 45, Rating = 4, Released = new(2024, 3, 12), Featured = true },
        new() { Name = "Floor lamp", Category = "Lighting", Price = 120, Rating = 5, Released = new(2025, 9, 1) },
        new() { Name = "Office chair", Category = "Seating", Price = 260, Rating = 3, Released = new(2023, 1, 20), Availability = Availability.OnOrder },
        new() { Name = "Stool", Category = "Seating", Price = 60, Released = new(2025, 5, 5), Featured = true },
        new() { Name = "Bookcase", Category = "Storage", Price = 180, Rating = 4, Released = new(2022, 11, 30), Availability = Availability.Discontinued },
    ];

    private BitDataGridFilterGroup? appliedFilter = new()
    {
        Children = [new BitDataGridFilterDescriptor { ColumnId = "Name", Operator = BitDataGridFilterOperator.Contains, Value = "lamp" }],
    };

    private static readonly BitDataGridFilterField[] orderFields =
    [
        new() { Id = "number", Title = "Order number", ValueType = typeof(int), Path = "Number" },
        new() { Id = "placed", Title = "Placed on", ValueType = typeof(DateTime), Path = "PlacedAt" },
        new() { Id = "customer", Title = "Name", Group = "Customer", ValueType = typeof(string), Path = "Customer.Name" },
        new()
        {
            Id = "country", Title = "Country", Group = "Customer", ValueType = typeof(string), Path = "Customer.CountryCode",
            Operators = [BitDataGridFilterOperator.In, BitDataGridFilterOperator.NotIn],
            Options = [new() { Text = "France", Value = "FR" }, new() { Text = "Italy", Value = "IT" }, new() { Text = "Japan", Value = "JP" }],
        },
    ];

    private BitDataGridFilterGroup? fieldsFilter = new()
    {
        Children =
        [
            new BitDataGridFilterDescriptor { ColumnId = "country", Operator = BitDataGridFilterOperator.In, Value = new[] { "FR", "JP" } },
            new BitDataGridFilterDescriptor { ColumnId = "placed", Operator = BitDataGridFilterOperator.GreaterThanOrEqual, Value = new DateTime(2026, 1, 1) },
        ],
    };

    private static readonly BitDataGridFilterField[] ratedFields =
    [
        new() { Id = "Name", ValueType = typeof(string) },
        new()
        {
            Id = "Rating",
            ValueType = typeof(int?),
            Editor = "stars",
            // The stars show one value, so the operators that take a list of them are left out.
            Operators = [BitDataGridFilterOperator.Equals, BitDataGridFilterOperator.GreaterThanOrEqual, BitDataGridFilterOperator.LessThanOrEqual, BitDataGridFilterOperator.Between, BitDataGridFilterOperator.IsEmpty],
        },
    ];

    private BitDataGridFilterGroup? editorsFilter = new()
    {
        Children = [new BitDataGridFilterDescriptor { ColumnId = "Rating", Operator = BitDataGridFilterOperator.GreaterThanOrEqual, Value = 3 }],
    };

    private readonly BitDataGridFilterGroup flatFilter = new()
    {
        Children = [new BitDataGridFilterDescriptor { ColumnId = "Category", Operator = BitDataGridFilterOperator.Equals, Value = "Seating" }],
    };

    private readonly BitDataGridFilterGroup negatedFilter = new()
    {
        Children =
        [
            new BitDataGridFilterDescriptor { ColumnId = "Price", Operator = BitDataGridFilterOperator.LessThan, Value = 200m },
            new BitDataGridFilterGroup
            {
                Logic = BitDataGridFilterLogic.Or,
                Negated = true,
                Children =
                [
                    new BitDataGridFilterDescriptor { ColumnId = "Category", Operator = BitDataGridFilterOperator.Equals, Value = "Storage" },
                    new BitDataGridFilterDescriptor { ColumnId = "Rating", Operator = BitDataGridFilterOperator.IsEmpty },
                ],
            },
        ],
    };

    private BitDataGridFilterGroup? presetFilter;
    private string? presetName;

    private List<BitFilterBuilderPreset> presets =
    [
        new() { Name = "Every product" },
        new()
        {
            Name = "Featured under 100",
            Filter = new()
            {
                Children =
                [
                    new BitDataGridFilterDescriptor { ColumnId = "Featured", Operator = BitDataGridFilterOperator.Equals, Value = true },
                    new BitDataGridFilterDescriptor { ColumnId = "Price", Operator = BitDataGridFilterOperator.LessThan, Value = 100m },
                ],
            },
        },
        new()
        {
            Name = "Lamps or well rated",
            Filter = new()
            {
                Logic = BitDataGridFilterLogic.Or,
                Children =
                [
                    new BitDataGridFilterDescriptor { ColumnId = "Name", Operator = BitDataGridFilterOperator.Contains, Value = "lamp" },
                    new BitDataGridFilterDescriptor { ColumnId = "Rating", Operator = BitDataGridFilterOperator.GreaterThanOrEqual, Value = 4 },
                ],
            },
        },
    ];

    private void SavePreset()
    {
        presets = [.. presets, new() { Name = presetName, Filter = BitDataGridFilter.Clone(presetFilter) }];
        presetName = null;
    }

    private readonly BitDataGridFilterGroup summaryFilter = new()
    {
        Children =
        [
            new BitDataGridFilterDescriptor { ColumnId = "Released", Operator = BitDataGridFilterOperator.GreaterThanOrEqual, Value = new DateOnly(2025, 1, 1) },
            new BitDataGridFilterGroup
            {
                Logic = BitDataGridFilterLogic.Or,
                Children =
                [
                    new BitDataGridFilterDescriptor { ColumnId = "Availability", Operator = BitDataGridFilterOperator.In, Value = new[] { Availability.InStock, Availability.OnOrder } },
                    new BitDataGridFilterDescriptor { ColumnId = "Featured", Operator = BitDataGridFilterOperator.Equals, Value = true },
                ],
            },
        ],
    };

    private BitFilterBuilder validatedBuilder = default!;
    private string? validationMessage;

    private BitDataGridFilterGroup? validatedFilter = new()
    {
        Children =
        [
            new BitDataGridFilterDescriptor { ColumnId = "Name", Operator = BitDataGridFilterOperator.StartsWith },
            new BitDataGridFilterDescriptor { ColumnId = "", Operator = BitDataGridFilterOperator.Unspecified },
        ],
    };

    private async Task Validate()
    {
        validationMessage = await validatedBuilder.ValidateAsync() ? "The filter is ready." : "Some conditions need attention.";
    }

    private string? json;
    private string? loadMessage;

    private BitDataGridFilterGroup? savedFilter = new()
    {
        Children = [new BitDataGridFilterDescriptor { ColumnId = "Price", Operator = BitDataGridFilterOperator.Between, Value = new[] { 50m, 200m } }],
    };

    private void Save() => json = BitDataGridFilter.ToJson(savedFilter);

    private void Load()
    {
        if (BitDataGridFilter.TryFromJson(json, fields, out var filter))
        {
            savedFilter = filter;
            loadMessage = "Loaded.";
        }
        else
        {
            loadMessage = "This is not a filter.";
        }
    }

    private static readonly BitDataGridFilterField[] serverFields =
    [
        new() { Id = "Id", Title = "Number", ValueType = typeof(int) },
        new() { Id = "Name", ValueType = typeof(string) },
        new() { Id = "Price", ValueType = typeof(decimal) },
    ];

    private BitFilterBuilder serverBuilder = default!;
    private IList<ProductDto> serverProducts = [];
    private string? serverMessage;

    private BitDataGridFilterGroup? serverFilter = new()
    {
        Children =
        [
            new BitDataGridFilterDescriptor { ColumnId = "Name", Operator = BitDataGridFilterOperator.EndsWith, Value = "7" },
            new BitDataGridFilterDescriptor { ColumnId = "Price", Operator = BitDataGridFilterOperator.Between, Value = new[] { 10m, 20m } },
        ],
    };

    private async Task Search()
    {
        // Shows what is still missing, which the server would refuse.
        if (await serverBuilder.ValidateAsync() is false) return;

        try
        {
            using var content = new StringContent(BitDataGridFilter.ToJson(serverFilter), Encoding.UTF8, "application/json");
            using var response = await HttpClient.PostAsync("api/Products/FilterProducts", content);
            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync(AppJsonContext.Default.PagedResultProductDto);
            serverProducts = result?.Items ?? [];
            serverMessage = $"{result?.TotalCount:N0} products match; the first {serverProducts.Count}:";
        }
        catch
        {
            serverProducts = [];
            serverMessage = "The server did not answer.";
        }
    }

    private const string ViewsKey = "bit-demo-filter-views";

    private readonly BitFilterBuilderStrings viewStrings = new() { Presets = "Saved views" };
    private List<BitFilterBuilderPreset> views = [];
    private string? viewName;
    private string? viewMessage;

    private BitDataGridFilterGroup? viewFilter = new()
    {
        Children = [new BitDataGridFilterDescriptor { ColumnId = "Category", Operator = BitDataGridFilterOperator.Equals, Value = "Lighting" }],
    };

    protected override async Task OnAfterFirstRenderAsync()
    {
        try
        {
            var read = new List<BitFilterBuilderPreset>();
            foreach (var (name, view) in await ReadStoredViews())
            {
                if (BitDataGridFilter.TryFromJson(view?.ToJsonString(), fields, out var filter)) read.Add(new() { Name = name, Filter = filter });
            }

            views = read;
            StateHasChanged();
        }
        catch (JSException) { } // no storage
    }

    private async Task<JsonObject> ReadStoredViews()
    {
        var stored = await JSRuntime.InvokeAsync<string?>("localStorage.getItem", ViewsKey);

        try
        {
            return JsonNode.Parse(stored ?? "{}") as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return []; // not what was saved
        }
    }

    private Task SaveView()
    {
        // A view of the same name is replaced.
        views = [.. views.Where(v => v.Name != viewName), new() { Name = viewName, Filter = BitDataGridFilter.Clone(viewFilter) }];
        return StoreView(viewName!, BitDataGridFilter.ToJson(viewFilter), $"{viewName} is saved.");
    }

    private Task DeleteView()
    {
        views = [.. views.Where(v => v.Name != viewName)];
        return StoreView(viewName!, null, $"{viewName} is deleted.");
    }

    // Changes this one view in what is stored now: another tab may have saved or deleted others since this page read them.
    private async Task StoreView(string name, string? filterJson, string message)
    {
        try
        {
            var stored = await ReadStoredViews();
            if (filterJson is null) stored.Remove(name);
            else stored[name] = JsonNode.Parse(filterJson);

            await JSRuntime.InvokeVoidAsync("localStorage.setItem", ViewsKey, stored.ToJsonString());
            viewMessage = message;
            viewName = null;
        }
        catch (JSException)
        {
            viewMessage = "This browser stores nothing, so the views last until the page is left.";
        }
    }

    private readonly BitFilterBuilderParams[] builderParams =
    [
        new() { MaxDepth = 2, ShowSummary = true }
    ];

    private readonly BitDataGridFilterGroup paramsFilter = new()
    {
        Children = [new BitDataGridFilterDescriptor { ColumnId = "Price", Operator = BitDataGridFilterOperator.LessThan, Value = 100m }],
    };

    private readonly BitDataGridFilterGroup styledFilter = new()
    {
        Children =
        [
            new BitDataGridFilterDescriptor { ColumnId = "Name", Operator = BitDataGridFilterOperator.IsNotEmpty },
            new BitDataGridFilterGroup
            {
                Logic = BitDataGridFilterLogic.Or,
                Children = [new BitDataGridFilterDescriptor { ColumnId = "Featured", Operator = BitDataGridFilterOperator.Equals, Value = true }],
            },
        ],
    };

    private static readonly BitDataGridFilterField[] rtlFields =
    [
        new() { Id = "Name", Title = "نام", ValueType = typeof(string) },
        new() { Id = "Price", Title = "قیمت", ValueType = typeof(decimal) },
    ];

    private readonly BitDataGridFilterGroup rtlFilter = new()
    {
        Children =
        [
            new BitDataGridFilterDescriptor { ColumnId = "Name", Operator = BitDataGridFilterOperator.Contains, Value = "چراغ" },
            new BitDataGridFilterGroup
            {
                Logic = BitDataGridFilterLogic.Or,
                Children = [new BitDataGridFilterDescriptor { ColumnId = "Price", Operator = BitDataGridFilterOperator.LessThan, Value = 100m }],
            },
        ],
    };

    private readonly BitFilterBuilderStrings persianStrings = new()
    {
        LogicPrefix = "مطابق با",
        LogicSuffix = "شرط‌های زیر",
        All = "همه",
        Any = "هر یک از",
        AllLabel = "همه شرط‌های زیر",
        AnyLabel = "هر یک از شرط‌های زیر",
        AddCondition = "افزودن شرط",
        AddGroup = "افزودن گروه",
        RemoveCondition = "حذف شرط",
        RemoveGroup = "حذف گروه",
        FieldPlaceholder = "انتخاب فیلد",
        OperatorContains = "شامل",
        OperatorLessThan = "کمتر از",
    };
}
