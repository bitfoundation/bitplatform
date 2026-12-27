using Bit.Butil.Tests.E2E.Infrastructure;
using Microsoft.Playwright;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Butil.Tests.E2E;

[TestClass]
public class CacheLocksAndPlatformTests : ButilObserversPageTest
{
    [TestMethod]
    public async Task CacheStorage_PutText_Match_And_Delete_Roundtrips()
    {
        // Found=True, body="hello-cache", entry deleted=True.
        await ClickAndExpectAsync("cache-roundtrip", "cache:roundtrip:True/hello-cache/True");
    }

    [TestMethod]
    public async Task WebLocks_Run_Holds_The_Lock_While_Executing()
    {
        // The callback ran (True) and the lock manager reported the lock held (True) during it.
        await ClickAndExpectAsync("lock-run", "lock:run:True/True");
    }

    [TestMethod]
    public async Task ObjectUrls_Create_Returns_A_Blob_Url()
    {
        await ClickAndExpectAsync("objurl-create", "objurl:create:True");
    }

    [TestMethod]
    public async Task CookieStore_Set_Get_Delete_Roundtrips()
    {
        // CookieStore is Chromium-only; the E2E suite runs on Chromium so the value round-trips.
        await ClickAndExpectAsync("cookiestore-roundtrip", "cookiestore:get:csval");
    }

    [TestMethod]
    public async Task Performance_GetEntries_Reports_Then_ClearMarks_Empties()
    {
        // entries.Length>0 after the mark, and 0 after ClearMarks.
        await ClickAndExpectAsync("perf-entries", "perf:entries:True/True");
    }

    [TestMethod]
    public async Task Navigator_Reports_Language_Cores_And_Online()
    {
        await ClickAndExpectAsync("nav-info", "nav:info:True");
    }

    /// <summary>
    /// Desktop Firefox has no Web Share, and a page asks exactly there whether to offer a Share button; both
    /// overloads have to answer false instead of throwing. Removing the methods stands in for it.
    /// </summary>
    [TestMethod]
    public async Task Navigator_CanShare_Reports_False_Without_The_Api()
    {
        await Page.EvaluateAsync("() => { delete Navigator.prototype.canShare; delete Navigator.prototype.share; }");

        await ClickAndExpectAsync("nav-can-share", "nav:can-share:False/False");
    }

    /// <summary>A polyfill may add <c>navigator.share</c> alone, and sharing works on such a page.</summary>
    [TestMethod]
    public async Task Navigator_CanShare_Reports_True_When_Only_Share_Exists()
    {
        await Page.EvaluateAsync("() => { delete Navigator.prototype.canShare; navigator.share = async () => { }; }");

        await ClickAndExpectAsync("nav-can-share", "nav:can-share:True/True");
    }

    /// <summary>
    /// The browser answers false to a <c>canShare()</c> without data, so the overload without an argument has to
    /// ask with some; and a member left unset has to be absent, since a null is shared as the text "null". This
    /// is also what fails in a trimmed publish when the getters of <c>ShareData</c> are gone.
    /// </summary>
    [TestMethod]
    public async Task Navigator_CanShare_Asks_The_Browser_With_The_Set_Members_Only()
    {
        await Page.EvaluateAsync("() => { window.__butilShared = []; navigator.canShare = data => { window.__butilShared.push(data); return true; }; }");

        await ClickAndExpectAsync("nav-can-share", "nav:can-share:True/True");

        Assert.AreEqual("""[{"text":""},{"title":"Bit.Butil","url":"https://bitplatform.dev"}]""",
            await Page.EvaluateAsync<string>("() => JSON.stringify(window.__butilShared)"));
    }

    [TestMethod]
    public async Task Navigator_Share_Hands_The_Browser_The_Set_Members_Only()
    {
        await Page.EvaluateAsync("() => { navigator.share = async data => { window.__butilShared = data; }; }");

        await ClickAndExpectAsync("nav-share", "nav:share:done");

        Assert.AreEqual("""{"title":"Bit.Butil","url":"https://bitplatform.dev"}""",
            await Page.EvaluateAsync<string>("() => JSON.stringify(window.__butilShared)"));
    }

    /// <summary>
    /// The browser would send a plain object as "[object Object]" and still report success, so an object goes
    /// as its JSON while text and bytes go as they are.
    /// </summary>
    [TestMethod]
    public async Task Navigator_SendBeacon_Sends_Objects_As_Json()
    {
        await Page.EvaluateAsync("""
            () => {
                window.__butilBeacons = [];
                navigator.sendBeacon = (url, data) => {
                    window.__butilBeacons.push(data instanceof Uint8Array ? `bytes:${data.join()}` : `${typeof data}:${data}`);
                    return true;
                };
            }
            """);

        await ClickAndExpectAsync("nav-beacon", "nav:beacon:done");

        Assert.AreEqual("""undefined:undefined|string:text|string:{"a":"1"}|string:["a","b"]|bytes:1,2,3""",
            await Page.EvaluateAsync<string>("() => window.__butilBeacons.join('|')"));
    }

    /// <summary>
    /// Firefox and Safari have neither <c>deviceMemory</c> nor <c>screen.isExtended</c>, Firefox spells an unset
    /// Do Not Track "unspecified", and some Windows devices report 256 touch points, one more than a byte holds.
    /// </summary>
    [TestMethod]
    public async Task Navigator_Optional_Reads_Do_Not_Throw()
    {
        await Page.EvaluateAsync("""
            () => {
                const set = (target, name, value) => Object.defineProperty(target, name, { value, configurable: true });
                set(navigator, 'deviceMemory', undefined);
                set(navigator, 'maxTouchPoints', 256);
                set(navigator, 'doNotTrack', 'unspecified');
                set(screen, 'isExtended', undefined);
            }
            """);

        await ClickAndExpectAsync("nav-optional-reads", "nav:optional-reads:0/256/null/False");
    }

    /// <summary>The click is the user interaction the browser wants before it accepts a vibration.</summary>
    [TestMethod]
    public async Task Navigator_Vibrate_Reports_True_After_An_Interaction()
    {
        await ClickAndExpectAsync("nav-vibrate", "nav:vibrate:True");
    }

    /// <summary>The browser wraps a negative duration around to a huge one, so it has to arrive as 0.</summary>
    [TestMethod]
    public async Task Navigator_Vibrate_Sends_A_Negative_Duration_As_Zero()
    {
        await Page.EvaluateAsync("() => { navigator.vibrate = pattern => { window.__butilPattern = pattern; return true; }; }");

        await ClickAndExpectAsync("nav-vibrate", "nav:vibrate:True");

        Assert.AreEqual("[1,0]", await Page.EvaluateAsync<string>("() => JSON.stringify(window.__butilPattern)"));
    }

    /// <summary>Safari and desktop Firefox have no <c>navigator.vibrate</c>, where Vibrate is documented to do nothing.</summary>
    [TestMethod]
    public async Task Navigator_Vibrate_Reports_False_Without_The_Api()
    {
        await Page.EvaluateAsync("delete Navigator.prototype.vibrate");

        await ClickAndExpectAsync("nav-vibrate", "nav:vibrate:False");
    }

    [TestMethod]
    public async Task UserAgent_Extract_Names_The_Running_Browser()
    {
        await ClickAndExpectAsync("ua-extract", "ua:extract:True");
    }

    [TestMethod]
    public async Task UserAgent_Extract_Parses_A_String_It_Was_Given()
    {
        // A fixed iPhone string, so the expectation is the parse itself rather than whatever
        // browser the suite happens to be running in.
        await ClickAndExpectAsync("ua-extract-string", "ua:extract-string:Safari/18.2/WebKit/iOS/18.2/iPhone");
    }

    [TestMethod]
    public async Task Screen_Reports_Positive_Metrics()
    {
        await ClickAndExpectAsync("screen-metrics", "screen:metrics:True");
    }

    /// <summary>
    /// Where the Notifications API is missing, a bare <c>Notification</c> reference throws; the permission
    /// reads have to report Denied instead. Removing the constructor stands in for such an engine.
    /// </summary>
    [TestMethod]
    public async Task Notification_Permission_Reports_Denied_Without_The_Api()
    {
        await Page.EvaluateAsync("delete window.Notification");

        await ClickAndExpectAsync("notification-missing", "notification:missing:False/Denied/Denied");
    }

    /// <summary>
    /// Desktop Chrome brings a page's tab to the front on a notification click only when the page calls
    /// <c>window.focus()</c> inside the click handler; the .NET callback runs too late for that. A fake
    /// <c>Notification</c> stands in for the toast so the test can click it and check the focus call
    /// happened synchronously in the handler, before the click was dispatched to C#.
    /// </summary>
    [TestMethod]
    public async Task Notification_ShowTracked_Click_Focuses_The_Tab_Before_Calling_DotNet()
    {
        await InstallFakeNotificationAsync();

        await ClickAndExpectAsync("notification-tracked-click", "notification:tracked-shown");

        Assert.AreEqual("focus,dispatch:InvokeNotificationClick", await ClickFakeNotificationAsync());
        await AssertFocusOnClickNotHandedToTheBrowserAsync();
        await Assertions.Expect(Page.Locator("#status")).ToContainTextAsync("notification:tracked-click:clicked");
    }

    /// <summary>
    /// <c>FocusOnClick = false</c> leaves the tab where it is but still delivers the click to C#, and the
    /// Butil-only option is not handed to the browser's <c>Notification</c> constructor.
    /// </summary>
    [TestMethod]
    public async Task Notification_ShowTracked_Click_Without_FocusOnClick_Does_Not_Focus_The_Tab()
    {
        await InstallFakeNotificationAsync();

        await ClickAndExpectAsync("notification-tracked-click-nofocus", "notification:tracked-shown");

        Assert.AreEqual("dispatch:InvokeNotificationClick", await ClickFakeNotificationAsync());
        await AssertFocusOnClickNotHandedToTheBrowserAsync();
        await Assertions.Expect(Page.Locator("#status")).ToContainTextAsync("notification:tracked-click:clicked");
    }

    /// <summary>A plain <c>Show</c> notification focuses the tab on a click too, the same way a tracked one does.</summary>
    [TestMethod]
    public async Task Notification_Show_Click_Focuses_The_Tab()
    {
        await InstallFakeNotificationAsync();

        await ClickAndExpectAsync("notification-show", "notification:shown");

        Assert.AreEqual("focus", await ClickFakeNotificationAsync());
    }

    /// <summary>The browser wraps a negative duration around to a huge one, so it has to arrive as 0.</summary>
    [TestMethod]
    public async Task Notification_Show_Sends_A_Negative_Vibration_Duration_As_Zero()
    {
        await InstallFakeNotificationAsync();

        await ClickAndExpectAsync("notification-show", "notification:shown");

        Assert.AreEqual("[1,0]", await Page.EvaluateAsync<string>("() => window.__butilNotificationVibrate"));
    }

    // The constructor saw the rest of the options (requireInteraction is always sent) but not Butil's own one.
    private async Task AssertFocusOnClickNotHandedToTheBrowserAsync()
    {
        var keys = (await Page.EvaluateAsync<string>("() => window.__butilNotificationOptionKeys")).Split(',');
        CollectionAssert.Contains(keys, "requireInteraction");
        CollectionAssert.DoesNotContain(keys, "focusOnClick");
    }

    // Replaces window.Notification with a fake the test can click (a headless browser shows no toast) and
    // window.focus with a recorder, so the order of the focus call and the .NET dispatch can be asserted.
    private Task InstallFakeNotificationAsync() => Page.EvaluateAsync("""
        () => {
            window.__butilNotifications = [];
            window.__butilNotificationOptionKeys = '';
            window.__butilClickOrder = [];
            window.focus = () => { window.__butilClickOrder.push('focus'); };
            window.Notification = class {
                static permission = 'granted';
                constructor(title, options) {
                    this.title = title;
                    window.__butilNotificationOptionKeys = Object.keys(options ?? {}).join(',');
                    window.__butilNotificationVibrate = JSON.stringify(options?.vibrate);
                    window.__butilNotifications.push(this);
                }
                close() { this.onclose?.(); }
            };
        }
        """);

    // Wraps the .NET dispatch just before the click so it lands in the same order list as focus, then
    // clicks the last fake notification and returns what happened inside its handler, in order.
    private Task<string> ClickFakeNotificationAsync() => Page.EvaluateAsync<string>("""
        () => {
            const utils = window.BitButil.utils;
            const dispatch = utils.dispatch;
            utils.dispatch = (ref, method, ...args) => {
                window.__butilClickOrder.push('dispatch:' + method);
                return dispatch(ref, method, ...args);
            };
            try {
                window.__butilNotifications.at(-1).onclick?.();
            } finally {
                utils.dispatch = dispatch;
            }
            return window.__butilClickOrder.join(',');
        }
        """);

    /// <summary>
    /// An engine rejects an action name it does not know, so registering each newer action succeeding is
    /// what proves the name sent for it is the spec's.
    /// </summary>
    [TestMethod]
    public async Task MediaSession_Accepts_The_Slide_And_Picture_In_Picture_Actions()
    {
        await ClickAndExpectAsync("mediasession-actions", "mediasession:actions:True/True/True");
    }

    /// <summary>
    /// The change event carries <c>screen.orientation.type</c>, a kebab-case keyword that has to be mapped
    /// onto <c>ScreenOrientationType</c> - handed to System.Text.Json as-is it fails to deserialize,
    /// and every event is dropped with nothing but a console error to show for it.
    /// </summary>
    [TestMethod]
    public async Task ScreenOrientation_Change_Reports_The_New_Type_And_Angle()
    {
        await ClickAndExpectAsync("screen-orientation-watch", "screen:orientation-watching");

        // Chromium-only, like the rest of the suite: DevTools rotates the emulated screen, which is
        // what fires the change event on a headless desktop page.
        var cdp = await Page.Context.NewCDPSessionAsync(Page);
        await cdp.SendAsync("Emulation.setDeviceMetricsOverride", new Dictionary<string, object>
        {
            ["width"] = 400,
            ["height"] = 800,
            ["deviceScaleFactor"] = 1,
            ["mobile"] = true,
            ["screenOrientation"] = new Dictionary<string, object> { ["type"] = "portraitSecondary", ["angle"] = 180 },
        });

        await Microsoft.Playwright.Assertions.Expect(Page.Locator("#status"))
            .ToContainTextAsync("screen:orientation-change:PortraitSecondary/180", new() { Timeout = 15_000 });
    }

    [TestMethod]
    public async Task Identity_Support_Checks_All_Resolve()
    {
        // What is asserted is that every identity identifier resolves and answers with a bool -
        // not which of them this engine implements, which would make the suite fail the day one
        // more of them ships.
        await ClickAndExpectAsync("identity-support", "identity:support:ok");
    }

    [TestMethod]
    public async Task Identity_Silent_Get_And_Aborts_Are_Quiet()
    {
        // Nothing stored, so a silent get answers with no credential and shows no UI; and with no
        // wait pending, both aborts report that there was nothing to abort.
        await ClickAndExpectAsync("identity-quiet", "identity:quiet:none/False/False");
    }

    [TestMethod]
    public async Task Commerce_Support_Checks_All_Resolve()
    {
        await ClickAndExpectAsync("commerce-support", "commerce:support:ok");
    }

    [TestMethod]
    public async Task Commerce_Abort_And_Store_Queries_Answer_With_Nothing()
    {
        // No sheet was opened and a test browser is not an app installed from a store, so: nothing
        // to abort, nothing consumed, no purchases.
        await ClickAndExpectAsync("commerce-quiet", "commerce:quiet:False/False/0");
    }
}
