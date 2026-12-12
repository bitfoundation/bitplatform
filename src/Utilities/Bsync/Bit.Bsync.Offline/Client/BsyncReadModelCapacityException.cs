
namespace Bit.Bsync;

/// <summary>Retained readers/data exhaust the configured read-model staging budget. Release readers and collect retired generations before retrying.</summary>
public sealed class BsyncReadModelCapacityException() : IOException("Read-model retention budget exhausted; active data was retained.");
