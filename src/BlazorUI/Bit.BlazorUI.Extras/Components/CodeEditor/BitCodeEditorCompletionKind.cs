namespace Bit.BlazorUI;

/// <summary>
/// What a <see cref="BitCodeEditorCompletionItem"/> is, which picks its icon in the completion list.
/// </summary>
public enum BitCodeEditorCompletionKind
{
    /// <summary>
    /// A word, such as one the document already holds.
    /// </summary>
    Text,

    /// <summary>
    /// A keyword of the language.
    /// </summary>
    Keyword,

    /// <summary>
    /// A type name.
    /// </summary>
    Type,

    /// <summary>
    /// A class.
    /// </summary>
    Class,

    /// <summary>
    /// An interface.
    /// </summary>
    Interface,

    /// <summary>
    /// An enumeration.
    /// </summary>
    Enum,

    /// <summary>
    /// A function.
    /// </summary>
    Function,

    /// <summary>
    /// A method of a type.
    /// </summary>
    Method,

    /// <summary>
    /// A property of a type or an object.
    /// </summary>
    Property,

    /// <summary>
    /// A field of a type, or a column of a table.
    /// </summary>
    Field,

    /// <summary>
    /// A variable or a parameter.
    /// </summary>
    Variable,

    /// <summary>
    /// A constant, such as true, false or null.
    /// </summary>
    Constant,

    /// <summary>
    /// A module, a namespace or a package.
    /// </summary>
    Module,

    /// <summary>
    /// A value, such as one of a setting.
    /// </summary>
    Value,

    /// <summary>
    /// A piece of code inserted as a whole.
    /// </summary>
    Snippet
}
