using System.Buffers.Text;
using Bit.Butil.Tests.E2E.Infrastructure;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Butil.Tests.E2E;

/// <summary>
/// The VAPID public key a push subscription reports. A real subscription needs a permission prompt and a push
/// service, so a stand-in registration takes the place of the browser's: it keeps the key it was subscribed with
/// and hands it back the way <c>PushSubscription.options</c> does, as an ArrayBuffer that <c>toJSON</c> omits.
/// </summary>
[TestClass]
public class PushTests : ButilPageTest
{
    // An uncompressed P-256 point's length, with a filler that encodes to both of the characters base64url changes.
    private static readonly byte[] Key = [4, .. Enumerable.Repeat((byte)0xFB, 64)];

    [TestMethod]
    public async Task Subscribe_And_GetSubscription_Report_The_Key_Of_The_Subscription_Across_A_Rotation()
    {
        await InstallPushManagerAsync("none");

        await ClickAndExpectAsync("push-rotate", "push:rotate:");

        Assert.AreEqual("push:rotate:A/A/True/B/B", await CurrentStatusAsync());
    }

    [TestMethod]
    public async Task The_Rotation_Control_Leaves_A_Subscription_It_Did_Not_Create_Alone()
    {
        await InstallPushManagerAsync("key");

        await ClickAndExpectAsync("push-rotate", "push:rotate:");
        Assert.AreEqual("push:rotate:refused", await CurrentStatusAsync());

        await ClickAndExpectAsync("push-get", "push:get:");
        Assert.AreEqual($"push:get:True/https://push.example/1/p256dh/auth/{Base64Url.EncodeToString(Key)}", await CurrentStatusAsync());
    }

    [TestMethod]
    public async Task GetSubscription_Reports_The_Key_Of_A_Subscription_This_Page_Did_Not_Create()
    {
        await InstallPushManagerAsync("key");

        await ClickAndExpectAsync("push-get", "push:get:");

        Assert.AreEqual($"push:get:True/https://push.example/1/p256dh/auth/{Base64Url.EncodeToString(Key)}", await CurrentStatusAsync());
    }

    [TestMethod]
    [DataRow("null-key", DisplayName = "options.applicationServerKey is null")]
    [DataRow("no-options", DisplayName = "the subscription has no options")]
    public async Task GetSubscription_Reports_No_Key_When_The_Browser_Has_None(string existing)
    {
        await InstallPushManagerAsync(existing);

        await ClickAndExpectAsync("push-get", "push:get:");

        Assert.AreEqual("push:get:True/https://push.example/1/p256dh/auth/null", await CurrentStatusAsync());
    }

    [TestMethod]
    public async Task GetSubscription_Without_A_Subscription_Is_Inactive_And_Has_No_Key()
    {
        await InstallPushManagerAsync("none");

        await ClickAndExpectAsync("push-get", "push:get:");

        Assert.AreEqual("push:get:False////null", await CurrentStatusAsync());
    }

    /// <summary>Puts a stand-in push manager behind the page's service worker registration.</summary>
    /// <param name="existing">The subscription it starts with: none, key, null-key or no-options.</param>
    private Task InstallPushManagerAsync(string existing) => Page.EvaluateAsync(
        """
        ([existing, key]) => {
            const create = options => ({
                options,
                toJSON: () => ({ endpoint: 'https://push.example/1', expirationTime: null, keys: { p256dh: 'p256dh', auth: 'auth' } }),
                unsubscribe: async () => { current = null; return true; }
            });

            let current = {
                'none': () => null,
                'key': () => create({ applicationServerKey: Uint8Array.from(key).buffer }),
                'null-key': () => create({ applicationServerKey: null }),
                'no-options': () => create(undefined)
            }[existing]();

            const pushManager = {
                getSubscription: async () => current,
                // Refuses what a browser refuses, so a rotation only passes when the old subscription is really gone.
                subscribe: async options => {
                    if (!options.userVisibleOnly) throw new DOMException('userVisibleOnly is required', 'NotAllowedError');
                    if (current) throw new DOMException('already subscribed', 'InvalidStateError');
                    return current = create({ applicationServerKey: options.applicationServerKey.slice().buffer });
                }
            };

            Object.defineProperty(navigator.serviceWorker, 'getRegistration', { configurable: true, value: async () => ({ pushManager }) });
        }
        """, new object[] { existing, Key.Select(b => (int)b).ToArray() });
}
