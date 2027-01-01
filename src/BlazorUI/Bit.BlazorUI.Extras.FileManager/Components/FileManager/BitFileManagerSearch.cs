namespace Bit.BlazorUI;

/// <summary>
/// What to search for (<see cref="BitFileManagerProvider.SearchAsync"/>). A provider may derive a record of its own from
/// it for options of its own.
/// </summary>
public record BitFileManagerSearch
{
    /// <summary>
    /// The text the items' names are searched for. A search for nothing finds nothing.
    /// </summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>
    /// Whether the folders inside the folder searched are searched too, all the way down. Defaults to true.
    /// </summary>
    public bool Recursive { get; init; } = true;
}
