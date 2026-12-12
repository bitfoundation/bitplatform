
namespace Bit.Bsync;

/// <summary>A declared index over values of type <typeparamref name="TValue"/>; builds typed queries.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <typeparam name="TValue">The indexed value type.</typeparam>
public sealed class BsyncIndex<TDocument, TValue> : BsyncIndex<TDocument>
    where TDocument : class, IBsyncEntity
{
    private readonly Func<TDocument, TValue> _value;

    internal BsyncIndex(string name, int version, Func<TDocument, TValue> value)
        : base(name, version) => _value = value;

    /// <inheritdoc />
    public override string KeyOf(TDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return BsyncIndexKey.Encode(_value(document));
    }

    /// <summary>Every live document, in index order (ascending; equal values by id).</summary>
    public BsyncIndexQuery<TDocument> All() => new(this, null, false, null, false, false);

    /// <summary>Documents whose value equals <paramref name="value"/>.</summary>
    public BsyncIndexQuery<TDocument> Equal(TValue value)
    {
        var key = BsyncIndexKey.Encode(value);
        return new(this, key, false, key, false, false);
    }

    /// <summary>Documents whose value is between <paramref name="from"/> and <paramref name="to"/>, both included.</summary>
    public BsyncIndexQuery<TDocument> Between(TValue from, TValue to) => new(this, BsyncIndexKey.Encode(from), false, BsyncIndexKey.Encode(to), false, false);

    /// <summary>Documents whose value is at least <paramref name="from"/> (or above it, with <paramref name="exclusive"/>).</summary>
    public BsyncIndexQuery<TDocument> From(TValue from, bool exclusive = false) => new(this, BsyncIndexKey.Encode(from), exclusive, null, false, false);

    /// <summary>Documents whose value is below <paramref name="to"/> (or at most it, with <paramref name="inclusive"/>).</summary>
    public BsyncIndexQuery<TDocument> Before(TValue to, bool inclusive = false) => new(this, null, false, BsyncIndexKey.Encode(to), !inclusive, false);
}
