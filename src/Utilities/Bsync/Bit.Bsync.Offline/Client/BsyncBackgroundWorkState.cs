
namespace Bit.Bsync;

/// <summary>Durable scheduling state, intentionally separate from the existing document outbox.</summary>
/// <param name="SchemaVersion">Persistence format.</param>
/// <param name="Request">Latest requested account work.</param>
/// <param name="Pending">True until a matching execution reports completion.</param>
/// <param name="LastOutcome">Last host scheduling/execution outcome.</param>
/// <param name="Generation">Unique request generation; an older worker cannot acknowledge a newer request.</param>
public sealed record BsyncBackgroundWorkState(int SchemaVersion, BsyncBackgroundWorkRequest Request, bool Pending, BsyncBackgroundWorkOutcome LastOutcome, string Generation);
