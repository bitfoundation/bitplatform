namespace Bit.BlazorUI;

/// <summary>
/// What a move, a copy or an upload does when the folder it goes into already holds an item of the same name, by the
/// provider's <see cref="BitFileManagerProvider.NameComparer"/>.
/// </summary>
public enum BitFileManagerConflict
{
    /// <summary>
    /// Nothing changes, and the call fails with a <see cref="BitFileManagerException"/> of
    /// <see cref="BitFileManagerErrorKind.Conflict"/> whose <see cref="BitFileManagerException.Existing"/> is the item in
    /// the way. A file manager asks with this first, and asks the user what to do when it fails.
    /// </summary>
    Fail,

    /// <summary>
    /// The item in the way is deleted (a folder with everything in it) and the new one takes its name. A provider may
    /// refuse to replace a folder with a file or a file with a folder, with a conflict. A call that also names the item
    /// the user agreed to replace, which is the <see cref="BitFileManagerException.Existing"/> they were asked about,
    /// replaces that one alone: another one in the way by then is a conflict again. A call that names none replaces
    /// whichever item is there.
    /// </summary>
    Replace,

    /// <summary>
    /// The new item takes a name nothing in the folder has, which the provider chooses, since it knows the rules of its
    /// store: <c>report (2).pdf</c> beside <c>report.pdf</c>, as the in-memory provider names it.
    /// </summary>
    KeepBoth,

    /// <summary>
    /// Nothing changes, and the call returns the item in the way.
    /// </summary>
    Skip,
}
