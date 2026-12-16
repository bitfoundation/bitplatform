using System.Text.Json;

namespace Bit.BlazorUI;

/// <summary>
/// The layout of a <see cref="BitDashboard"/> - which widgets, of which kinds, in which order, of which sizes, which
/// hidden - as a small, versioned snapshot to store where the app keeps such things (see
/// <see cref="BitDashboard.GetLayout"/> and <see cref="BitDashboard.ApplyLayoutAsync"/>), and to write and read as JSON
/// (<see cref="ToJson"/>, <see cref="FromJson"/>). The widgets' own data is the app's and is not in it.
/// </summary>
public class BitDashboardLayout
{
    /// <summary>
    /// The version of the layout this release writes, and the newest it reads. A later release that changes what a
    /// layout holds writes a higher one, and still reads every older one.
    /// </summary>
    public const int CurrentVersion = 1;

    /// <summary>The version of the layout: <see cref="CurrentVersion"/> for one this release wrote.</summary>
    public int Version { get; set; } = CurrentVersion;

    /// <summary>The widgets of the dashboard, in their order, the hidden ones among them.</summary>
    public List<BitDashboardWidget> Widgets { get; set; } = [];

    /// <summary>
    /// Writes the layout as JSON: <c>{ "v": 1, "widgets": [ { "id", "kind", "title", "columns", "rows", "hidden" } ] }</c>,
    /// leaving out what is unset.
    /// </summary>
    public string ToJson() => BitDashboardLayoutJson.Write(this);

    /// <summary>
    /// Reads a layout <see cref="ToJson"/> wrote (or JSON of the same form). It reads the members it knows and skips the
    /// others, so a layout written by a later release of the same version reads too.
    /// </summary>
    /// <exception cref="JsonException">The string is not JSON of this form, or has no <c>widgets</c> (an empty one is a layout of no widgets).</exception>
    /// <exception cref="NotSupportedException">
    /// The layout's version is newer than <see cref="CurrentVersion"/>: a later release wrote it, and this one cannot
    /// tell what it holds.
    /// </exception>
    public static BitDashboardLayout FromJson(string json) => BitDashboardLayoutJson.Read(json);
}