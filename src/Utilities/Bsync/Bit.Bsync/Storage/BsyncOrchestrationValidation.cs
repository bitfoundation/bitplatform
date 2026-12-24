namespace Bit.Bsync;

/// <summary>Shared bounds and portable ASCII key rules for orchestration providers.</summary>
public static class BsyncOrchestrationValidation
{
    /// <summary>Validates a portable key or prefix (empty is allowed only for a prefix).</summary>
    public static void Key(string key, bool prefix = false)
    {
        ArgumentNullException.ThrowIfNull(key);
        if ((!prefix && key.Length == 0) || key.Length > 256 || key.Any(c =>
            !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '~' or '/')))
            throw new ArgumentException("Orchestration keys use 1..256 ASCII letters, digits, -, _, ., ~ or /.", nameof(key));
    }

    /// <summary>Validates a bounded page.</summary>
    public static void Page(string prefix, string? afterKey, int limit)
    {
        Key(prefix, prefix: true);
        if (afterKey is not null) Key(afterKey);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, 1000);
    }

    /// <summary>Validates a transaction; duplicate keys are forbidden and each payload is bounded to 1 MiB of UTF-16 text.</summary>
    public static void Batch(IReadOnlyList<BsyncOrchestrationMutation> mutations, BsyncOrchestrationFence? fence)
    {
        ArgumentNullException.ThrowIfNull(mutations);
        if (mutations.Count is < 1 or > 1000) throw new ArgumentException("A batch contains 1..1000 mutations.", nameof(mutations));
        var keys = new HashSet<string>(StringComparer.Ordinal);
        long characters = 0;
        foreach (var mutation in mutations)
        {
            ArgumentNullException.ThrowIfNull(mutation);
            Key(mutation.Key);
            if (!keys.Add(mutation.Key)) throw new ArgumentException("Duplicate mutation key.", nameof(mutations));
            if (mutation.Payload?.Length > 524288) throw new ArgumentException("Payload exceeds 1 MiB of UTF-16 text.", nameof(mutations));
            characters += mutation.Payload?.Length ?? 0;
            if (characters > 8388608) throw new ArgumentException("Batch exceeds 16 MiB of UTF-16 payload text.", nameof(mutations));
        }
        if (fence is not null)
        {
            Key(fence.Key);
            ArgumentException.ThrowIfNullOrEmpty(fence.Token);
        }
    }
}
