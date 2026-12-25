namespace Bit.Butil;

/// <summary>
/// Mirrors <see href="https://developer.mozilla.org/en-US/docs/Web/API/PushSubscription">PushSubscription</see>.
/// </summary>
public class PushSubscriptionInfo
{
    /// <summary>True when a subscription was found / created.</summary>
    public bool IsActive { get; set; }

    /// <summary>The endpoint URL the push service expects POSTs at.</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Unix-epoch milliseconds expiration time, or null when the subscription doesn't expire.</summary>
    public long? ExpirationTime { get; set; }

    /// <summary>Base64URL-encoded P-256 ECDH public key for payload encryption.</summary>
    public string P256dh { get; set; } = string.Empty;

    /// <summary>Base64URL-encoded auth secret used by the Web Push protocol.</summary>
    public string Auth { get; set; } = string.Empty;

    /// <summary>
    /// The VAPID public key this subscription was created with, base64url-encoded without padding, or null when
    /// the browser reports none. It is read from the subscription itself, so after a key rotation it still names
    /// the key an older subscription belongs to - the one whose private half has to sign what is pushed to it.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/PushSubscriptionOptions/applicationServerKey">https://developer.mozilla.org/en-US/docs/Web/API/PushSubscriptionOptions/applicationServerKey</see>
    /// </summary>
    public string? ApplicationServerKey { get; set; }
}
