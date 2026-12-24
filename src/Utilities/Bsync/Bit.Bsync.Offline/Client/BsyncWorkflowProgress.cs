
namespace Bit.Bsync;

/// <summary>Versioned durable progress. It is not a second document outbox or a distributed rollback mechanism.</summary>
/// <param name="SchemaVersion">Persistence schema.</param>
/// <param name="DefinitionVersion">Host workflow definition version.</param>
/// <param name="Steps">Ordered stable step names.</param>
/// <param name="NextStep">First unconfirmed step.</param>
/// <param name="State">pending, running, failed or complete.</param>
public sealed record BsyncWorkflowProgress(int SchemaVersion, string DefinitionVersion, string[] Steps, int NextStep, string State);
