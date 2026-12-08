namespace Bit.Bsync;

/// <summary>Credentials are acquired by this host adapter at dispatch time; they never enter the outbox payload.</summary>
public interface IBsyncExternalEffectReceiver
{
    /// <summary>Stable non-secret receiver identity, including account and operation semantics; never reuse for another receiver.</summary>
    string Identity { get; }
    /// <summary>Declared durable receiver guarantees.</summary>
    BsyncExternalReceiverCapabilities Capabilities { get; }
    /// <summary>Acquires current authorization without storing credentials in the request.</summary>
    Task<bool> AuthorizeAsync(BsyncExternalEffect effect, CancellationToken cancellationToken);
    /// <summary>Looks up this exact immutable effect identity.</summary>
    Task<BsyncExternalEffectStatus> LookupAsync(BsyncExternalEffect effect, CancellationToken cancellationToken);
    /// <summary>Dispatches with the stable idempotency key.</summary>
    Task<BsyncExternalEffectOutcome> SendAsync(BsyncExternalEffect effect, CancellationToken cancellationToken);
}
