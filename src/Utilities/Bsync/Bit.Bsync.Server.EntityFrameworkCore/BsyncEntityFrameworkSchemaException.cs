namespace Bit.Bsync;

/// <summary>
/// The application's model or database lacks the Bsync tables: add them with
/// <see cref="BitBsyncServerEntityFrameworkCore.AddBitBsync"/> in <c>OnModelCreating</c> and apply a migration. The
/// authority never creates tables itself.
/// </summary>
/// <param name="message">The message.</param>
/// <param name="innerException">The database error, if any.</param>
public sealed class BsyncEntityFrameworkSchemaException(string message, Exception? innerException = null) : InvalidOperationException(message, innerException);
