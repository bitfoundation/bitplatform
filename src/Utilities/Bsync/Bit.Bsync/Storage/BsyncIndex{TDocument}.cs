
namespace Bit.Bsync;

/// <summary>
/// A declared secondary index of a collection (ADR-018): a named, versioned function of a document whose value orders and
/// selects documents without loading the whole collection. Stores that support indexes keep the encoded value of every
/// visible, live document next to the record, in the same transaction; others evaluate queries in memory.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public abstract class BsyncIndex<TDocument>
    where TDocument : class, IBsyncEntity
{
    private protected BsyncIndex(string name, int version)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 64 || !name.All(static c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))
        {
            throw new ArgumentException("An index name is 1 to 64 ASCII letters, digits, '-', '_' or '.'.", nameof(name));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);
        Name = name;
        Version = version;
    }

    /// <summary>The index name, unique within a collection.</summary>
    public string Name { get; }

    /// <summary>
    /// The version of the value function. Change it whenever the function's meaning changes, so stores rebuild the stored
    /// keys; a changed function under the same version leaves stale keys (this is not detected).
    /// </summary>
    public int Version { get; }

    /// <summary>The encoded key of <paramref name="document"/> (see <see cref="BsyncIndexKey"/>).</summary>
    public abstract string KeyOf(TDocument document);

    /// <summary>Declares an index on <paramref name="value"/>, which must be a pure function of the document.</summary>
    /// <typeparam name="TValue">
    /// <see cref="string"/>, <see cref="bool"/>, <see cref="char"/>, an integer type, <see cref="float"/>,
    /// <see cref="double"/>, <see cref="decimal"/>, <see cref="DateTimeOffset"/>, <see cref="DateTime"/>,
    /// <see cref="DateOnly"/>, <see cref="TimeOnly"/>, <see cref="TimeSpan"/>, <see cref="Guid"/>, an enum, or a nullable
    /// of one of them.
    /// </typeparam>
    public static BsyncIndex<TDocument, TValue> Create<TValue>(string name, Func<TDocument, TValue> value, int version = 1)
    {
        ArgumentNullException.ThrowIfNull(value);
        BsyncIndexKey.EnsureSupported(typeof(TValue));
        return new BsyncIndex<TDocument, TValue>(name, version, value);
    }
}
