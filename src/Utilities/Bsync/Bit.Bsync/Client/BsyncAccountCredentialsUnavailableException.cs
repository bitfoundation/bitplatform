
namespace Bit.Bsync;

/// <summary>Replication was refused by the host credential check. Local replicas and pending work remain available.</summary>
public sealed class BsyncAccountCredentialsUnavailableException() : Exception("Network credentials are unavailable; local work was retained.");
