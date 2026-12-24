namespace Bit.Bsync;

/// <summary>The database uses a newer Bsync schema than this version understands; nothing was changed.</summary>
/// <param name="message">The message.</param>
public sealed class BsyncPostgreSqlSchemaException(string message) : NotSupportedException(message);
