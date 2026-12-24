namespace Bit.BlazorUI;

// How a navigation of a BitFileManager moves through its history: to a new folder (Push), Back or Forward along it, in
// place of the current one (Replace: a folder gone), or to the same folder read again (Refresh). Not nested in the
// component: a nested enum is kept for reflection with it, and brings Enum.GetValues into a Native AOT app's warnings.
internal enum _BitFileManagerMove : byte
{
    Push,
    Back,
    Forward,
    Replace,
    Refresh
}
