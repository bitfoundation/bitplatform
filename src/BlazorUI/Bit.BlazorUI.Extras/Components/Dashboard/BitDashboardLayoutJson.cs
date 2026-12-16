using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// The JSON form of a dashboard's layout: <c>{ "v": 1, "widgets": [ { "id", "kind", "title", "columns", "rows",
/// "hidden" } ] }</c>.
/// </summary>
/// <remarks>
/// It is what an app stores, so it changes by addition only: a new member, never a renamed or removed one, and a version
/// raised only by a change an older reader would misread. Written and read through the source-generated
/// <see cref="BitDashboardJsonContext"/>, so a trimmed or AOT-compiled app keeps every member of it.
/// </remarks>
internal static class BitDashboardLayoutJson
{
    public static string Write(BitDashboardLayout layout)
    {
        var json = new BitDashboardJsonLayout
        {
            V = layout.Version,
            Widgets =
            [
                .. (layout.Widgets ?? []).Where(w => w is not null).Select(w => new BitDashboardJsonWidget
                {
                    Id = w.Id,
                    Kind = w.Kind,
                    Title = w.Title,
                    Columns = w.Columns,
                    Rows = w.Rows,
                    Hidden = w.Hidden ? true : null,
                })
            ],
        };
        return JsonSerializer.Serialize(json, BitDashboardJsonContext.Default.BitDashboardJsonLayout);
    }

    public static BitDashboardLayout Read(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        var layout = JsonSerializer.Deserialize(json, BitDashboardJsonContext.Default.BitDashboardJsonLayout)
            ?? throw new JsonException("The JSON is not a dashboard layout.");

        // An empty list is a layout of no widgets; no list at all is JSON of something else, and restoring it would empty the
        // dashboard.
        if (layout.Widgets is null) throw new JsonException("The JSON is not a dashboard layout: it has no widgets.");

        // A layout without a version is read as one of this release's.
        var version = layout.V ?? BitDashboardLayout.CurrentVersion;
        if (version > BitDashboardLayout.CurrentVersion)
        {
            throw new NotSupportedException(FormattableString.Invariant(
                $"The dashboard layout is of version {version}, newer than the version {BitDashboardLayout.CurrentVersion} this release reads."));
        }

        return new()
        {
            Version = version,
            Widgets =
            [
                .. layout.Widgets.Where(w => w is not null).Select(w => new BitDashboardWidget
                {
                    Id = w!.Id ?? "",
                    Kind = w.Kind ?? "",
                    Title = w.Title,
                    Columns = w.Columns,
                    Rows = w.Rows,
                    Hidden = w.Hidden ?? false,
                })
            ],
        };
    }
}

internal sealed class BitDashboardJsonLayout
{
    [JsonPropertyName("v")]
    public int? V { get; set; }

    [JsonPropertyName("widgets")]
    public List<BitDashboardJsonWidget?>? Widgets { get; set; }
}

internal sealed class BitDashboardJsonWidget
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("kind")]
    public string? Kind { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("columns")]
    public int? Columns { get; set; }

    [JsonPropertyName("rows")]
    public int? Rows { get; set; }

    [JsonPropertyName("hidden")]
    public bool? Hidden { get; set; }
}

/// <summary>
/// The JSON metadata of a dashboard's layout, generated at compile time so a trimmed or AOT-compiled app keeps every member
/// the JSON is read and written through.
/// </summary>
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(BitDashboardJsonLayout))]
internal sealed partial class BitDashboardJsonContext : JsonSerializerContext;