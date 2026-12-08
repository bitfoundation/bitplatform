using Bit.Bsync.Demo.Client.Models;

namespace Bit.Bsync.Demo.Client.Services;

/// <summary>The conflict strategies a device can use in the demo.</summary>
public enum ConflictStrategy
{
    /// <summary>The local change wins and is pushed again over the server's.</summary>
    ClientWins,

    /// <summary>Server change wins; local change discarded.</summary>
    ServerWins,

    /// <summary>Newer Hybrid Logical Clock timestamp wins.</summary>
    LastWriteWins,

    /// <summary>Custom field-level merge (keeps both edits where possible).</summary>
    FieldMerge,
}
