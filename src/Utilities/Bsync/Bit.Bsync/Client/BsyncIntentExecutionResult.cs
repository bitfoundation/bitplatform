
namespace Bit.Bsync;

/// <summary>
/// Server-produced result to publish separately from the immutable client request. Never trust a submitted result.
/// Missing results mean unknown execution, not failure; cancellation of a client wait cannot recall accepted work.
/// </summary>
/// <param name="CommandId">Command whose outcome this describes.</param>
/// <param name="SchemaVersion">Application result schema, independent of request schema.</param>
/// <param name="State">Confirmed server execution state.</param>
/// <param name="Code">Stable application outcome code, if any.</param>
public sealed record BsyncIntentExecutionResult(string CommandId, int SchemaVersion, BsyncIntentExecutionState State, string? Code = null);
