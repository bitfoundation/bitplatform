
namespace Bit.Bsync;

/// <summary>Thrown when a database was created by a newer, unsupported version of the store.</summary>
public sealed class BsyncSqliteStoreSchemaException(string message) : NotSupportedException(message);
