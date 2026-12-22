namespace Bit.Bsync;

/// <summary>
/// Optional authority behaviour a driver can exercise. Cases that need a capability the driver does not declare are
/// not run (<see cref="BsyncAuthorityConformance.CasesFor"/>); the core cases run against every authority.
/// </summary>
[Flags]
public enum BsyncAuthorityCapabilities
{
    /// <summary>Only the core cases.</summary>
    None = 0,

    /// <summary>The authority advertises <c>groups</c> and applies dependency groups all-or-nothing (protocol §4.1).</summary>
    Groups = 1,

    /// <summary>Different <see cref="Bit.Bsync.BsyncCallContext.Scope"/> values have isolated feeds, versions and receipts (I07).</summary>
    ScopeIsolation = 2,

    /// <summary>The driver can purge tombstones and receipts (<see cref="BsyncAuthorityUnderTest.PurgeTombstonesAsync"/>, <see cref="BsyncAuthorityUnderTest.PurgeReceiptsAsync"/>).</summary>
    Retention = 4,

    /// <summary>The driver can start a new epoch with a version floor, as after a restore (<see cref="BsyncAuthorityUnderTest.BeginNewEpochAsync"/>).</summary>
    NewEpoch = 8,

    /// <summary>The authority implements <see cref="Bit.Bsync.IBsyncPublisher{TDocument}"/> (server-originated writes, ADR-014).</summary>
    Publisher = 16,

    /// <summary>
    /// The authority supports read membership (<see cref="BsyncAuthorityConformanceOptions.Readers"/>,
    /// <see cref="BsyncAuthorityConformanceOptions.PrincipalKey"/>) and the <c>removals</c> feature (ADR-015).
    /// </summary>
    Membership = 32,

    /// <summary>The authority supports declarative sync rules (<see cref="BsyncAuthorityConformanceOptions.Rules"/>, C1).</summary>
    Rules = 64,

    /// <summary>
    /// The authority runs a write handler (<see cref="BsyncAuthorityConformanceOptions.WriteHandler"/>, ADR-014) whose
    /// publisher calls in the write's transaction commit with the push. Cases that use it also need <see cref="Publisher"/>.
    /// </summary>
    WriteHandler = 128,

    /// <summary>Everything above.</summary>
    All = Groups | ScopeIsolation | Retention | NewEpoch | Publisher | Membership | Rules | WriteHandler,
}
