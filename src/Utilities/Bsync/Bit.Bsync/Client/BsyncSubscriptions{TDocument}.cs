
namespace Bit.Bsync;

/// <summary>The subscriptions of the <typeparamref name="TDocument"/> collection (C1), as <c>AddBitBsyncServices</c> registers them.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncSubscriptions<TDocument> : BsyncSubscriptions
    where TDocument : class, IBsyncEntity;
