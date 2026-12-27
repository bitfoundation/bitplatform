using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.JSInterop;

namespace Bit.Butil;

/// <summary>
/// The Navigator interface represents the state and the identity of the user agent. It allows scripts to query it and to register themselves to carry on some activities.
/// <br/>
/// More info: <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator">https://developer.mozilla.org/en-US/docs/Web/API/Navigator</see>
/// </summary>
[ButilService(typeof(Navigator))]
public class Navigator(IJSRuntime js)
{
    /// <summary>
    /// Returns the amount of device memory in gigabytes. 
    /// This value is an approximation given by rounding to the nearest power of 2 and dividing that number by 1024.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/deviceMemory">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/deviceMemory</see>
    /// </summary>
    /// <returns>0 when the amount is unknown.</returns>
    /// <remarks>
    /// Chromium-only, and only in a secure context (HTTPS or localhost). Everywhere else this returns 0,
    /// which means "unknown" rather than "very little".
    /// <br/>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<float> GetDeviceMemory()
        => await js.Invoke<float>("BitButil.navigator.deviceMemory");

    /// <summary>
    /// Returns the number of logical processor cores available.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/hardwareConcurrency">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/hardwareConcurrency</see>
    /// </summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<float> GetHardwareConcurrency()
        => await js.Invoke<ushort>("BitButil.navigator.hardwareConcurrency");

    /// <summary>
    /// Returns a string representing the preferred language of the user, usually the language of the browser UI. 
    /// The null value is returned when this is unknown.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/language">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/language</see>
    /// </summary>
    public async Task<string> GetLanguage()
        => await js.Invoke<string>("BitButil.navigator.language");

    /// <summary>
    /// Returns an array of strings representing the languages known to the user, by order of preference.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/languages">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/languages</see>
    /// </summary>
    public async Task<string[]> GetLanguages()
        => await js.Invoke<string[]>("BitButil.navigator.languages");

    /// <summary>
    /// Returns the maximum number of simultaneous touch contact points are supported by the current device.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/maxTouchPoints">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/maxTouchPoints</see>
    /// </summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<int> GetMaxTouchPoints()
        => await js.Invoke<int>("BitButil.navigator.maxTouchPoints");

    /// <summary>
    /// Returns a boolean value indicating whether the browser is working online.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/onLine">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/onLine</see>
    /// </summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<bool> IsOnLine()
        => await js.Invoke<bool>("BitButil.navigator.onLine");

    /// <summary>
    /// Returns true if the browser can display PDF files inline when navigating to them, and false otherwise.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/pdfViewerEnabled">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/pdfViewerEnabled</see>
    /// </summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<bool> IsPdfViewerEnabled()
        => await js.Invoke<bool>("BitButil.navigator.pdfViewerEnabled");

    /// <summary>
    /// Returns the user agent string for the current browser.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/userAgent">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/userAgent</see>
    /// </summary>
    public async Task<string> GetUserAgent()
        => await js.Invoke<string>("BitButil.navigator.userAgent");

    /// <summary>
    /// Indicates whether the user agent is controlled by automation.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/webdriver">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/webdriver</see>
    /// </summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<bool> IsWebDriver()
        => await js.Invoke<bool>("BitButil.navigator.webdriver");

    /// <summary>
    /// Whether the browser will accept cookies at all.
    /// <br />
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/cookieEnabled">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/cookieEnabled</see>
    /// </summary>
    /// <remarks>
    /// Reports the global setting, not whether <em>this</em> document can set one - a third-party
    /// iframe with partitioned or blocked cookies still reads true here. Use
    /// <see cref="StorageAccess"/> for that question.
    /// <br/>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<bool> IsCookieEnabled()
        => await js.Invoke<bool>("BitButil.navigator.cookieEnabled");

    /// <summary>
    /// The user's Do Not Track preference: <c>"1"</c>, <c>"0"</c>, or null when unset.
    /// <br />
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/doNotTrack">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/doNotTrack</see>
    /// </summary>
    /// <remarks>
    /// Deprecated, and not every browser still offers the setting behind it, so treat a null as
    /// "no signal" rather than "the user consents". Firefox's own word for an unset preference,
    /// <c>"unspecified"</c>, is reported as null too.
    /// </remarks>
    public async Task<string?> GetDoNotTrack()
        => await js.Invoke<string?>("BitButil.navigator.doNotTrack");

    /// <summary>
    /// Whether the user has interacted with the page, and whether that interaction is still recent
    /// enough to spend.
    /// <br />
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/UserActivation">https://developer.mozilla.org/en-US/docs/Web/API/UserActivation</see>
    /// </summary>
    /// <returns>Null on a browser without <c>navigator.userActivation</c> (Safari at the time of writing).</returns>
    /// <remarks>
    /// Check <see cref="UserActivationState.IsActive"/> before calling an API that demands a
    /// transient user gesture - opening a window, reading the clipboard, requesting storage access -
    /// to fail fast with your own message instead of an opaque browser rejection.
    /// </remarks>
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(UserActivationState))]
    public async Task<UserActivationState?> GetUserActivation()
        => await js.Invoke<UserActivationState?>("BitButil.navigator.userActivation");

    /// <summary>
    /// Whether the browser has user input waiting that this task is holding up - the hint that lets
    /// a long loop yield sooner than its own schedule would.
    /// <br/>
    /// Experimental and Chromium-only. <c>navigator.scheduling.isInputPending()</c> has been
    /// superseded by the Prioritized Task Scheduling API; new code should reach for
    /// <c>globalThis.scheduler.yield()</c> or a deadline-based scheduler, and use this only as the
    /// compatibility wrapper it is.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Scheduling/isInputPending">https://developer.mozilla.org/en-US/docs/Web/API/Scheduling/isInputPending</see>
    /// </summary>
    /// <param name="includeContinuous">
    /// Also count the continuous events - <c>mousemove</c>, <c>pointermove</c>, <c>wheel</c>,
    /// <c>drag</c>. They fire constantly while a pointer is moving, so including them makes this
    /// answer true far more often; leave it false unless the work is genuinely interruptible.
    /// </param>
    /// <returns>
    /// False on a browser without <c>navigator.scheduling</c> (everything but Chromium at the time
    /// of writing), which is also the answer that lets a loop written around this keep running
    /// rather than yielding forever.
    /// </returns>
    /// <remarks>
    /// This is a hint about the browser's input queue, not about your own handlers: it goes true
    /// while a click is queued and behind schedule, and back to false the moment the browser gets to
    /// dispatch it. Poll it between chunks of work, and yield when it says yes.
    /// <br/>
    /// Because it is false both when there is no input and when the browser cannot answer at all, it
    /// can only ever make a loop yield <i>sooner</i> - it can never be the thing that makes it yield.
    /// Bound the loop with a deadline or a periodic yield of your own and treat a true answer as the
    /// early exit from that budget, or a browser without the API will run the whole loop unbroken.
    /// <br/>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<bool> IsInputPending(bool includeContinuous = false)
        => await js.Invoke<bool>("BitButil.navigator.isInputPending", includeContinuous);

    /// <summary>
    /// Returns true if the browser can share at all, i.e. Navigator.share() would accept some text.
    /// Use it to decide whether to offer a Share button, and <see cref="CanShare(ShareData)"/> to check specific content.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/canShare">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/canShare</see>
    /// </summary>
    /// <returns>False on a browser without Web Share (desktop Firefox among others), and outside a secure context.</returns>
    /// <remarks>
    /// Web Share needs a secure context (HTTPS or localhost), so this is false on a plain http page, as it is
    /// on a browser without the API.
    /// <br/>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<bool> CanShare()
        => await js.Invoke<bool>("BitButil.navigator.canShare");

    /// <summary>
    /// Returns true if the data passed would be shareable by Navigator.share().
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/canShare">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/canShare</see>
    /// </summary>
    /// <returns>
    /// False when the data has no member set or a URL that can't be shared, on a browser without Web Share
    /// (desktop Firefox among others), and outside a secure context.
    /// </returns>
    /// <remarks>
    /// Web Share needs a secure context (HTTPS or localhost), so this is false on a plain http page, as it is
    /// on a browser without the API.
    /// <br/>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(ShareData))]
    public async Task<bool> CanShare(ShareData data)
        => await js.Invoke<bool>("BitButil.navigator.canShare", data);

    /// <summary>
    /// Clears a badge on the current app's icon and returns a Promise that resolves with undefined.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/clearAppBadge">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/clearAppBadge</see>
    /// </summary>
    public async Task ClearAppBadge()
        => await js.InvokeVoid("BitButil.navigator.clearAppBadge");

    /// <summary>
    /// Used to asynchronously transfer a small amount of data using HTTP from the User Agent to a web server.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/sendBeacon">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/sendBeacon</see>
    /// </summary>
    /// <param name="url">The URL that will receive the data.</param>
    /// <param name="data">
    /// An optional payload: a string, a <c>byte[]</c>, an <see cref="IJSObjectReference"/> to a Blob, FormData or
    /// other body the browser accepts, or an object, dictionary or list, which is sent as its JSON.
    /// </param>
    /// <returns>True when the browser queued the request. It says nothing about whether the server received it.</returns>
    /// <remarks>
    /// A string, and so the JSON of an object, is sent as <c>text/plain</c>. For another content type, pass a
    /// reference to a Blob created with that type.
    /// <br/>
    /// In a trimmed app an object of your own type needs its members preserved, or it arrives as <c>{}</c>;
    /// serializing it yourself with a source-generated context and passing the string avoids that.
    /// <br/>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<bool> SendBeacon(string url, object? data = null)
        => await js.Invoke<bool>("BitButil.navigator.sendBeacon", url, data);

    /// <summary>
    /// Sets a badge on the icon associated with this app and returns a Promise that resolves with undefined.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/setAppBadge">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/setAppBadge</see>
    /// </summary>
    /// <param name="contents">A non-negative integer to display, or null/0 to show a generic dot badge.</param>
    public async Task SetAppBadge(int? contents = null)
        => await js.InvokeVoid("BitButil.navigator.setAppBadge", contents);

    /// <summary>
    /// Invokes the native sharing mechanism of the current platform.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/share">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/share</see>
    /// </summary>
    /// <exception cref="JSException">
    /// The browser has no Web Share, refused the data or the call, or the user dismissed the share sheet.
    /// </exception>
    /// <remarks>
    /// Needs a secure context (HTTPS or localhost) and a user gesture such as a button click.
    /// <br/>
    /// This throws a <see cref="JSException"/> on a browser without Web Share (desktop Firefox among others), when
    /// the data can't be shared, and also when the user simply closes the share sheet. Checking
    /// <see cref="CanShare(ShareData)"/> first rules out the first two but not the last, so keep the call in a try/catch.
    /// </remarks>
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(ShareData))]
    public async Task Share(ShareData data)
        => await js.InvokeVoid("BitButil.navigator.share", data);

    /// <summary>
    /// Web Share Level 2: shares one or more files alongside optional title/text/url.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/share">Navigator.share()</see>
    /// </summary>
    /// <returns>
    /// True when the share completes. False when the browser can't share files or refused this set, when the call
    /// was not made from a user gesture, and when the user dismissed the share sheet.
    /// </returns>
    /// <remarks>
    /// Needs a secure context (HTTPS or localhost) and a user gesture such as a button click.
    /// <br/>
    /// False does not mean "can't share": it is also the answer when the user closes the share sheet, so don't
    /// start a fallback such as a download on it without asking.
    /// <br/>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    [System.Diagnostics.CodeAnalysis.DynamicDependency(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All, typeof(ShareFile))]
    [System.Diagnostics.CodeAnalysis.DynamicDependency(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All, typeof(ShareData))]
    public async Task<bool> ShareFiles(string? title, ShareFile[] files, string? text = null, string? url = null)
    {
        if (files is null || files.Length == 0) return false;
        return await js.Invoke<bool>("BitButil.navigator.shareFiles", title, text, url, files);
    }

    /// <summary>
    /// Causes vibration on devices with support for it. Does nothing if vibration support isn't available.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/vibrate">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/vibrate</see>
    /// </summary>
    /// <param name="pattern">
    /// Alternating durations of vibration and pause, in milliseconds. A negative duration counts as 0.
    /// </param>
    /// <returns>
    /// False on a browser without <c>navigator.vibrate</c> (Safari and desktop Firefox), and before the user has
    /// interacted with the page.
    /// </returns>
    /// <remarks>
    /// The browser refuses to vibrate until the user has interacted with the page, and this returns false then, as
    /// it does on a browser without the API - so a false on page load doesn't mean vibration is unsupported. True
    /// means the request was accepted, not that the device has a vibration motor.
    /// <br/>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<bool> Vibrate(int[] pattern)
        // The browser wraps a negative duration around to a huge one and vibrates for as long as it allows.
        => await js.Invoke<bool>("BitButil.navigator.vibrate", pattern.Select(duration => Math.Max(0, duration)).ToJsList());

    /// <summary>
    /// True when the runtime implements <c>registerProtocolHandler</c>.
    /// </summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<bool> CanRegisterProtocolHandler()
        => await js.Invoke<bool>("BitButil.navigator.canRegisterProtocolHandler");

    /// <summary>
    /// Offers this site as the handler for a URL scheme, so that opening a <c>mailto:</c>,
    /// <c>web+coffee:</c> or similar link brings the user here.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/registerProtocolHandler">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/registerProtocolHandler</see>
    /// </summary>
    /// <param name="scheme">
    /// The scheme to handle. Either one of the safelisted schemes (<c>mailto</c>, <c>bitcoin</c>,
    /// <c>sms</c>, <c>tel</c>, <c>webcal</c>…) or a custom one prefixed with <c>web+</c> and
    /// otherwise all-lowercase letters, e.g. <c>"web+coffee"</c>.
    /// </param>
    /// <param name="url">
    /// The page that handles it, containing a single <c>%s</c> placeholder that the whole link is
    /// substituted into - <c>"/open?link=%s"</c>. Must be same-origin with this page.
    /// </param>
    /// <returns>
    /// False when the runtime has no such method, or rejected the request: a disallowed scheme, a
    /// cross-origin url, or a url with no <c>%s</c> in it.
    /// </returns>
    /// <remarks>
    /// Registering does not switch the handler over - the browser asks the user, and may hold the
    /// request back until the site has been engaged with. Nothing observable happens on success.
    /// <br/>
    /// An installed app usually wants the manifest's <c>protocol_handlers</c> instead, which routes
    /// the link to <see cref="LaunchQueue"/> rather than to a browser tab.
    /// </remarks>
    public async Task<bool> RegisterProtocolHandler(string scheme, string url)
        => await js.Invoke<bool>("BitButil.navigator.registerProtocolHandler", scheme, url);

    /// <summary>
    /// Removes a registration made by <see cref="RegisterProtocolHandler"/>.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/unregisterProtocolHandler">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/unregisterProtocolHandler</see>
    /// </summary>
    /// <returns>False when the runtime doesn't implement it - it is non-standard and Chromium-only.</returns>
    /// <remarks>
    /// The scheme and url must match the registration exactly. Where this isn't implemented the user
    /// can still remove the handler from the browser's site settings.
    /// </remarks>
    public async Task<bool> UnregisterProtocolHandler(string scheme, string url)
        => await js.Invoke<bool>("BitButil.navigator.unregisterProtocolHandler", scheme, url);

    /// <summary>
    /// True when the runtime implements <c>getInstalledRelatedApps</c>.
    /// </summary>
    /// <remarks>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public async Task<bool> CanGetInstalledRelatedApps()
        => await js.Invoke<bool>("BitButil.navigator.canGetInstalledRelatedApps");

    /// <summary>
    /// Which of the apps this site claims as its own are actually installed - the check behind
    /// "you already have our app, open it there".
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/Web/API/Navigator/getInstalledRelatedApps">https://developer.mozilla.org/en-US/docs/Web/API/Navigator/getInstalledRelatedApps</see>
    /// </summary>
    /// <returns>
    /// The installed subset of the manifest's <c>related_applications</c>, or an empty array when
    /// none are installed, the manifest declares none, or the runtime doesn't implement this.
    /// </returns>
    /// <remarks>
    /// Requires a secure context and a manifest whose <c>related_applications</c> entries name the
    /// apps, and the relationship has to be proven from the other side too (Digital Asset Links on
    /// Android). This is deliberately not an install enumerator: an app the manifest doesn't claim
    /// is never reported.
    /// </remarks>
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(RelatedApp))]
    public async Task<RelatedApp[]> GetInstalledRelatedApps()
        => await js.Invoke<RelatedApp[]>("BitButil.navigator.getInstalledRelatedApps");
}
