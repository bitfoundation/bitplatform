using System.Text.Json;

namespace Bit.Bsync;

/// <summary>Exports only allowlisted aggregate counts. This is deliberately separate from content-bearing work export.</summary>
public static class BsyncOfflineDiagnosticExport
{
    // The names of Bit.Bsync.Attachments' BsyncBlobRepairState, BsyncBlobTransferState and BsyncOfflinePackageReadiness, in
    // value order. Reports spell states by these names; this package reads the persisted values without referencing the
    // attachment package. A unit test keeps the tables equal to the enums.
    internal static readonly string[] RepairStateNames = ["Needed", "Downloading", "Promoting", "Completed", "Deferred", "RecoveryRequired"];
    internal static readonly string[] TransferStateNames = ["Queued", "Running", "WaitingForConnectivity", "WaitingForCredentials", "Paused", "Failed", "Complete", "Canceled"];
    internal static readonly string[] PackageReadinessNames = ["NoActiveRevision", "Incomplete", "ReadyFreshnessUnknown", "ReadyKnownOutdated"];
    private const string ChunkJournal = "encrypted-chunk/v2/";

    /// <summary>
    /// Scans at most 10000 records from the supplied account store/catalog. Omits account/content identities, endpoint
    /// URLs, pin owners, source versions, payloads, error text and credentials, including unknown feature records.
    /// Enumeration is live; stop writers for a settled report. It performs no network or blob verification.
    /// Chunk journal classification adds at most one protection-marker lookup per scanned record, without accessing keys.
    /// </summary>
    public static async Task<BsyncOfflineDiagnosticReport> CaptureAsync(IBsyncOrchestrationStore store, int recordLimit = 1000,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (recordLimit is < 1 or > 10000) throw new ArgumentOutOfRangeException(nameof(recordLimit));
        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        var capturedAt = DateTimeOffset.UtcNow;
        var scanned = 0; var unsupported = 0; string? after = null; var exhausted = false;
        void Add(string name, long value = 1) => counts[name] = checked(counts.GetValueOrDefault(name) + value);
        while (scanned < recordLimit)
        {
            var limit = Math.Min(1000, recordLimit - scanned);
            var page = await store.ReadPageAsync("", after, limit, cancellationToken).ConfigureAwait(false);
            foreach (var record in page)
            {
                scanned++; after = record.Key;
                if (record.Key.StartsWith("encrypted-chunk/v2/", StringComparison.Ordinal))
                {
                    try
                    {
                        var generation = ChunkGeneration(record.Key);
                        if (!int.TryParse(record.Payload, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var size) || size is < 28 or > 1048604)
                        { unsupported++; continue; }
                        var protectedGeneration = await store.ReadAsync("encrypted-protected/v2/" + generation, cancellationToken).ConfigureAwait(false) is not null;
                        Add("blob.chunk_reserved_bytes", size);
                        if (protectedGeneration) Add("blob.quarantined_reserved_bytes", size);
                    }
                    catch (Exception error) when (error is InvalidDataException or ArgumentException or OverflowException) { unsupported++; }
                    continue;
                }
                // Unknown namespaces are not parsed: even their names may contain application data.
                var kind = record.Key.StartsWith("transfers/", StringComparison.Ordinal) ? "transfer"
                    : record.Key.StartsWith("repair/v1/", StringComparison.Ordinal) ? "repair"
                    : record.Key.StartsWith("cache/", StringComparison.Ordinal) ? "cache"
                    : record.Key.StartsWith("workflow/", StringComparison.Ordinal) ? "workflow"
                    : record.Key.StartsWith("background/", StringComparison.Ordinal) ? "background"
                    : (record.Key.StartsWith("read-model/", StringComparison.Ordinal) || record.Key.StartsWith("read-model-v2/", StringComparison.Ordinal))
                        && record.Key.EndsWith("/state", StringComparison.Ordinal) ? "read-model"
                    : record.Key.StartsWith("packages/", StringComparison.Ordinal) && record.Key.EndsWith("/verification", StringComparison.Ordinal) ? "package"
                    : null;
                if (kind is null) continue;
                try
                {
                    using var document = JsonDocument.Parse(record.Payload);
                    var root = document.RootElement;
                    // Read models keep format 1 under read-model/ and the reader-owned format 2 under read-model-v2/.
                    var supported = kind == "read-model" && record.Key.StartsWith("read-model-v2/", StringComparison.Ordinal) ? 2 : 1;
                    if (root.GetProperty(kind == "read-model" ? "FormatVersion" : "SchemaVersion").GetInt32() != supported)
                    { unsupported++; continue; }
                    switch (kind)
                    {
                        case "repair":
                            var repair = root.GetProperty("State").GetInt32();
                            if ((uint)repair >= (uint)RepairStateNames.Length) { unsupported++; break; }
                            Add("repair." + RepairStateNames[repair]);
                            break;
                        case "transfer":
                            var transfer = root.GetProperty("State").GetInt32();
                            if ((uint)transfer >= (uint)TransferStateNames.Length) { unsupported++; break; }
                            var state = TransferStateNames[transfer];
                            Add("transfer." + state);
                            if (state is not ("Complete" or "Canceled"))
                            {
                                Add("transfer.pending");
                                if (root.TryGetProperty("Size", out var size) && size.TryGetInt64(out var length) && length >= 0)
                                    Add("transfer.pending_expected_bytes", length);
                                else Add("transfer.unknown_size");
                                if (root.TryGetProperty("CreatedUtc", out var created) && created.ValueKind == JsonValueKind.String && created.TryGetDateTimeOffset(out var at))
                                    counts["transfer.oldest_known_age_seconds"] = Math.Max(counts.GetValueOrDefault("transfer.oldest_known_age_seconds"), Math.Max(0, (long)(capturedAt - at).TotalSeconds));
                                else Add("transfer.unknown_age");
                            }
                            break;
                        case "cache":
                            var bytes = root.GetProperty("Bytes").GetInt64();
                            var owners = root.GetProperty("Owners").GetArrayLength();
                            if (bytes < 0) { unsupported++; break; }
                            Add("cache.entries"); Add("cache.reserved_bytes", bytes);
                            if (owners > 0) { Add("cache.pinned_entries"); Add("cache.pinned_reserved_bytes", bytes); }
                            break;
                        case "workflow":
                            var workflow = root.GetProperty("State").GetString();
                            if (workflow is not ("pending" or "running" or "failed" or "complete")) { unsupported++; break; }
                            Add("workflow." + workflow);
                            break;
                        case "background":
                            var outcome = (BsyncBackgroundWorkOutcome)root.GetProperty("LastOutcome").GetInt32();
                            if (!Enum.IsDefined(outcome)) { unsupported++; break; }
                            var pending = root.GetProperty("Pending").GetBoolean();
                            Add("background." + outcome);
                            if (pending) Add("background.pending");
                            break;
                        case "read-model":
                            var active = root.GetProperty("Active");
                            var building = root.GetProperty("BuildingGeneration");
                            Add("read-model.models");
                            if (active.ValueKind != JsonValueKind.Null) Add("read-model.active");
                            if (building.ValueKind != JsonValueKind.Null) Add("read-model.building");
                            break;
                        case "package":
                            var readiness = root.GetProperty("Status").GetProperty("Readiness").GetInt32();
                            if ((uint)readiness >= (uint)PackageReadinessNames.Length) { unsupported++; break; }
                            Add("package.last_verified." + PackageReadinessNames[readiness]);
                            break;
                    }
                }
                catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
                { unsupported++; }
            }
            if (page.Count < limit) { exhausted = true; break; }
        }
        var truncated = !exhausted && (await store.ReadPageAsync("", after, 1, cancellationToken).ConfigureAwait(false)).Count != 0;
        return new(1, capturedAt, scanned, truncated, unsupported, counts);
    }

    /// <summary>Captures and serializes a redacted report using source-generated JSON. Never serializes raw store records.</summary>
    public static async Task<string> ExportJsonAsync(IBsyncOrchestrationStore store, int recordLimit = 1000, CancellationToken cancellationToken = default) =>
        JsonSerializer.Serialize(await CaptureAsync(store, recordLimit, cancellationToken).ConfigureAwait(false), BsyncOfflineDiagnosticJson.Default.BsyncOfflineDiagnosticReport);

    // Validates a chunk journal key ("encrypted-chunk/v2/<32 lowercase hex generation>/<64 lowercase hex SHA-256>") the way
    // BsyncChunkedEncryptedBlobCache does, and returns its generation. Throws InvalidDataException when it is malformed.
    private static string ChunkGeneration(string key)
    {
        if (!key.StartsWith(ChunkJournal, StringComparison.Ordinal) || key.Length != ChunkJournal.Length + 32 + 1 + 64 ||
            key[ChunkJournal.Length + 32] != '/') throw new InvalidDataException("Invalid chunk inventory identity.");
        var generation = key.Substring(ChunkJournal.Length, 32);
        if (!generation.All(char.IsAsciiHexDigitLower)) throw new InvalidDataException("Invalid chunk generation identity.");
        if (key[(ChunkJournal.Length + 33)..].Any(c => !(c is >= '0' and <= '9' or >= 'a' and <= 'f')))
            throw new InvalidDataException("Invalid chunk content identity.");
        return generation;
    }

}
