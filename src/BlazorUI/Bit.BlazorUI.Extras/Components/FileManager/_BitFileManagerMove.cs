namespace Bit.BlazorUI;

// How a navigation of a BitFileManager moves through its history: to a new folder (Push), Back or Forward along it, in
// place of the current one (Replace: a folder gone), to the same folder read again (Refresh), or searched (Search: the folder
// and its path as they are shown, its items in place of the listing). Not nested in the
// component: a nested enum is kept for reflection with it, and brings Enum.GetValues into a Native AOT app's warnings.
internal enum _BitFileManagerMove : byte
{
    Push,
    Back,
    Forward,
    Replace,
    Refresh,
    Search
}
