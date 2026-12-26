using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Microsoft.JSInterop;

namespace Bit.Butil;

/// <summary>
/// Wraps the <see href="https://developer.mozilla.org/en-US/docs/Web/API/Push_API">Push API</see>'s
/// subscription surface.
/// </summary>
/// <remarks>
/// Push requires an active service worker registration. Register one via <see cref="ServiceWorker.Register"/>
/// and wait for <see cref="ServiceWorker.Ready"/> before subscribing: <c>Register</c> returns while the worker
/// is still installing, and browsers refuse to subscribe without an active one.
/// </remarks>
[ButilService(typeof(Push))]
public class Push(IJSRuntime js)
{
    /// <summary>True when the runtime exposes <c>ServiceWorkerRegistration.pushManager</c>.</summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public ValueTask<bool> IsSupported() => js.Invoke<bool>("BitButil.push.isSupported");

    /// <summary>
    /// Returns the existing subscription for the active service worker, or an inactive payload
    /// when none exists.
    /// </summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns an inactive payload rather than throwing, so the
    /// result can't be distinguished from a genuine one. If you branch on it, defer the call to
    /// <c>OnAfterRenderAsync</c>.
    /// </remarks>
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(PushSubscriptionInfo))]
    public async ValueTask<PushSubscriptionInfo> GetSubscription()
        // The prerender safe default is null for anything but strings and arrays, and this member promises
        // a payload - so the inactive one is built here rather than dereferenced by the caller.
        => await js.Invoke<PushSubscriptionInfo?>("BitButil.push.getSubscription") ?? new();

    /// <summary>
    /// Subscribes the current service worker to push messages.
    /// </summary>
    /// <param name="applicationServerKey">VAPID public key, base64-url encoded.</param>
    /// <param name="userVisibleOnly">Required to be true on Chromium; the browser must be able to
    /// show a user-visible notification for each push.</param>
    /// <returns>
    /// The subscription, or an inactive payload - <see cref="PushSubscriptionInfo.IsActive"/> false - when the
    /// browser refuses: a denied permission, no active worker or an invalid key does not throw.
    /// </returns>
    /// <remarks>
    /// While the notification permission is undecided this shows the browser's prompt, so call it from a user
    /// gesture such as a click: Safari and Firefox refuse without one.
    /// <br/>
    /// A registration holds one subscription, tied to the key it was created with. Browsers refuse another
    /// key while it exists, so after a key change call <see cref="Unsubscribe"/> first. The new subscription
    /// has a new endpoint and keys, which your server has to be sent.
    /// <br/>
    /// During prerender/SSR (no JS runtime) this returns an inactive payload rather than throwing, so the
    /// result can't be distinguished from a genuine one. If you branch on it, defer the call to
    /// <c>OnAfterRenderAsync</c>.
    /// </remarks>
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(PushSubscriptionInfo))]
    public async ValueTask<PushSubscriptionInfo> Subscribe(string applicationServerKey, bool userVisibleOnly = true)
        => await js.Invoke<PushSubscriptionInfo?>("BitButil.push.subscribe", applicationServerKey, userVisibleOnly) ?? new();

    /// <summary>Unsubscribes the active subscription. Returns true if a subscription was removed.</summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public ValueTask<bool> Unsubscribe() => js.Invoke<bool>("BitButil.push.unsubscribe");
}
