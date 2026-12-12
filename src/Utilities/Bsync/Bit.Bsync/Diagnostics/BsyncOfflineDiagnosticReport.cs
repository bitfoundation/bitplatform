using System.Text.Json;

namespace Bit.Bsync;

/// <summary>Redacted aggregate metadata snapshot. Counts may change during enumeration and never prove package readiness.</summary>
/// <param name="FormatVersion">Diagnostic format.</param>
/// <param name="CapturedAt">Report creation time.</param>
/// <param name="RecordsScanned">Bounded number of inspected records.</param>
/// <param name="Truncated">More records existed than the requested limit; counts are partial.</param>
/// <param name="UnsupportedRecords">Recognized feature records that were malformed or used an unsupported schema.</param>
/// <param name="Counts">Fixed, library-defined names and aggregate integer values; never record IDs or payloads.</param>
public sealed record BsyncOfflineDiagnosticReport(int FormatVersion, DateTimeOffset CapturedAt, int RecordsScanned,
    bool Truncated, int UnsupportedRecords, IReadOnlyDictionary<string, long> Counts)
{
    /// <summary>
    /// Reads a report exported as JSON (O3; <c>BsyncOfflineDiagnosticExport.ExportJsonAsync</c> in Bit.Bsync.Offline), for example
    /// one a user sent to support. Returns <see langword="null"/> for text that is not a report of a known format.
    /// </summary>
    public static BsyncOfflineDiagnosticReport? ReadJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            return JsonSerializer.Deserialize(json, BsyncOfflineDiagnosticJson.Default.BsyncOfflineDiagnosticReport) is { FormatVersion: 1, Counts: not null } report ? report : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
