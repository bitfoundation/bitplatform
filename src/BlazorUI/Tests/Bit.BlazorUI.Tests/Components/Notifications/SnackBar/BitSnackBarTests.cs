using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bunit;
using Bunit.Extensions;

namespace Bit.BlazorUI.Tests.Components.Notifications.SnackBar;

[TestClass]
public class BitSnackBarTests : BunitTestContext
{
    [TestMethod,
         DataRow(BitPosition.TopStart, "bit-snb-tst"),
         DataRow(BitPosition.TopCenter, "bit-snb-tcn"),
         DataRow(BitPosition.TopEnd, "bit-snb-ten"),
         DataRow(BitPosition.TopLeft, "bit-snb-tlf"),
         DataRow(BitPosition.TopRight, "bit-snb-trg"),
         DataRow(BitPosition.CenterStart, "bit-snb-cst"),
         DataRow(BitPosition.Center, "bit-snb-ctr"),
         DataRow(BitPosition.CenterEnd, "bit-snb-cen"),
         DataRow(BitPosition.CenterLeft, "bit-snb-clf"),
         DataRow(BitPosition.CenterRight, "bit-snb-crg"),
         DataRow(BitPosition.BottomStart, "bit-snb-bst"),
         DataRow(BitPosition.BottomCenter, "bit-snb-bcn"),
         DataRow(BitPosition.BottomEnd, "bit-snb-ben"),
         DataRow(BitPosition.BottomLeft, "bit-snb-blf"),
         DataRow(BitPosition.BottomRight, "bit-snb-brg"),
         DataRow(null, "bit-snb-ben")
    ]
    public void BitSnackBarPositionTest(BitPosition? position, string positionClass)
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            if (position.HasValue) parameters.Add(p => p.Position, position.Value);
        });

        var element = com.Find(".bit-snb");

        Assert.IsTrue(element.ClassList.Contains(positionClass));
    }

    [TestMethod,
         DataRow("title", "body"),
         DataRow("title", "")
    ]
    public async Task BitSnackBarShowTest(string title, string body)
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show(title, body);

        var item = com.Find(".bit-snb-itm");
        Assert.IsNotNull(item);

        var titleElement = com.Find(".bit-snb-ttl");
        Assert.AreEqual(title, titleElement.InnerHtml);

        if (string.IsNullOrEmpty(body) is false)
        {
            var bodyElement = com.Find(".bit-snb-bdy");
            Assert.AreEqual(body, bodyElement.InnerHtml);
        }
        else
        {
            Assert.AreEqual(0, com.FindAll(".bit-snb-bdy").Count);
        }
    }

    [TestMethod]
    public async Task BitSnackBarShowReturnsTheShownItemTest()
    {
        var com = RenderComponent<BitSnackBar>();

        var item = await com.Instance.Show("title", "body", BitColor.Success);

        Assert.AreEqual("title", item.Title);
        Assert.AreEqual("body", item.Body);
        Assert.AreEqual(BitColor.Success, item.Color);
        Assert.AreEqual(1, com.Instance.Items.Count);
        Assert.AreSame(item, com.Instance.Items[0]);
    }

    [TestMethod]
    public async Task BitSnackBarShowingTheSameItemTwiceIsNoOpTest()
    {
        var com = RenderComponent<BitSnackBar>();

        var item = new BitSnackBarItem { Title = "title" };

        await com.Instance.Show(item);
        var again = await com.Instance.Show(item);

        Assert.AreSame(item, again);
        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod,
         DataRow(true),
         DataRow(false)
    ]
    public async Task BitSnackBarAutoDismissTest(bool autoDismiss)
    {
        var com = RenderComponent<BitSnackBar>(
            parameters =>
            {
                parameters.Add(p => p.AutoDismiss, autoDismiss);
                parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
                parameters.Add(p => p.TransitionDuration, 0);
            }
        );

        await com.Instance.Show("title");

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);

        if (autoDismiss)
        {
            com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
        }
        else
        {
            await Task.Delay(TimeSpan.FromMilliseconds(600));
            Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
        }
    }

    [TestMethod]
    public async Task BitSnackBarAutoDismissTimeOfZeroKeepsTheItemTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.Zero);
        });

        await com.Instance.Show("title");

        await Task.Delay(TimeSpan.FromMilliseconds(300));

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
        Assert.AreEqual(0, com.FindAll(".bit-snb-prb").Count);
    }

    [TestMethod]
    public async Task BitSnackBarPerItemAutoDismissTimeTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMinutes(5));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("long lived");
        await com.Instance.Show("short lived", autoDismissTime: TimeSpan.FromMilliseconds(300));

        Assert.AreEqual(2, com.FindAll(".bit-snb-itm").Count);

        com.WaitForAssertion(() => Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));

        Assert.AreEqual("long lived", com.Instance.Items[0].Title);
    }

    [TestMethod]
    public async Task BitSnackBarProgressBarDurationTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromSeconds(7));
        });

        await com.Instance.Show("title");

        var progress = com.Find(".bit-snb-prb");

        Assert.IsTrue(progress.GetAttribute("style")!.Contains("animation-duration:7s"));
        Assert.AreEqual("true", progress.GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public async Task BitSnackBarHideProgressTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMinutes(1));
            parameters.Add(p => p.HideProgress, true);
        });

        await com.Instance.Show("title");

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
        Assert.AreEqual(0, com.FindAll(".bit-snb-prb").Count);
    }

    [TestMethod]
    public async Task BitSnackBarPersistentItemHasNoProgressBarTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
        });

        await com.Instance.Show("title", persistent: true);

        Assert.AreEqual(0, com.FindAll(".bit-snb-prb").Count);

        await Task.Delay(TimeSpan.FromMilliseconds(600));

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod,
         DataRow("title", BitColor.Primary, "bit-snb-pri"),
         DataRow("title", BitColor.Secondary, "bit-snb-sec"),
         DataRow("title", BitColor.Tertiary, "bit-snb-ter"),
         DataRow("title", BitColor.Info, "bit-snb-inf"),
         DataRow("title", BitColor.Success, "bit-snb-suc"),
         DataRow("title", BitColor.Warning, "bit-snb-wrn"),
         DataRow("title", BitColor.SevereWarning, "bit-snb-swr"),
         DataRow("title", BitColor.Error, "bit-snb-err"),
         DataRow("title", BitColor.PrimaryBackground, "bit-snb-pbg"),
         DataRow("title", BitColor.SecondaryBackground, "bit-snb-sbg"),
         DataRow("title", BitColor.TertiaryBackground, "bit-snb-tbg"),
         DataRow("title", BitColor.PrimaryForeground, "bit-snb-pfg"),
         DataRow("title", BitColor.SecondaryForeground, "bit-snb-sfg"),
         DataRow("title", BitColor.TertiaryForeground, "bit-snb-tfg"),
         DataRow("title", BitColor.PrimaryBorder, "bit-snb-pbr"),
         DataRow("title", BitColor.SecondaryBorder, "bit-snb-sbr"),
         DataRow("title", BitColor.TertiaryBorder, "bit-snb-tbr")
    ]
    public async Task BitColorTest(string title, BitColor color, string colorClass)
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show(title, color: color);

        var element = com.Find(".bit-snb-itm");

        Assert.IsTrue(element.ClassList.Contains(colorClass));
    }

    [TestMethod]
    public async Task BitSnackBarShouldPublishNoColorOrSizeWhileTheyAreUnset()
    {
        var com = RenderComponent<BitSnackBar>();

        // An item shown without a color - through the plain Show overload or an item of its own - and a snack bar
        // without a Size publish nothing, so the public --bit-SnackBar-* variables restyle the default while an
        // explicit value - which does publish its class - wins over them.
        await com.Instance.Show("title");
        await com.Instance.Show(new BitSnackBarItem { Title = "item" });

        var published = new[]
        {
            "bit-snb-pri", "bit-snb-sec", "bit-snb-ter", "bit-snb-inf", "bit-snb-suc", "bit-snb-wrn", "bit-snb-swr", "bit-snb-err",
            "bit-snb-pbg", "bit-snb-sbg", "bit-snb-tbg", "bit-snb-pfg", "bit-snb-sfg", "bit-snb-tfg", "bit-snb-pbr", "bit-snb-sbr", "bit-snb-tbr",
            "bit-snb-sm", "bit-snb-md", "bit-snb-lg",
        };

        var items = com.FindAll(".bit-snb-itm");
        Assert.AreEqual(2, items.Count);

        foreach (var item in items)
        {
            foreach (var cssClass in published)
            {
                Assert.IsFalse(item.ClassList.Contains(cssClass), $"An unset parameter published {cssClass}.");
            }
        }
    }

    [TestMethod,
         DataRow(BitVariant.Fill, "bit-snb-fil"),
         DataRow(BitVariant.Outline, "bit-snb-otl"),
         DataRow(BitVariant.Text, "bit-snb-txt"),
         DataRow(null, "bit-snb-fil")
    ]
    public async Task BitSnackBarVariantTest(BitVariant? variant, string variantClass)
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            if (variant.HasValue) parameters.Add(p => p.Variant, variant.Value);
        });

        await com.Instance.Show("title");

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains(variantClass));
    }

    [TestMethod,
         DataRow(BitSize.Small, "bit-snb-sm"),
         DataRow(BitSize.Medium, "bit-snb-md"),
         DataRow(BitSize.Large, "bit-snb-lg")
    ]
    public async Task BitSnackBarSizeTest(BitSize size, string sizeClass)
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.Size, size);
        });

        await com.Instance.Show("title");

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains(sizeClass));
    }

    [TestMethod,
        DataRow("title")
    ]
    public async Task BitSnackBarCloseButtonTest(string title)
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        await com.Instance.Show(title);

        var closeButton = com.Find(".bit-snb-cbt");

        var itemsBeforeClose = com.FindAll(".bit-snb-itm");
        Assert.AreEqual(1, itemsBeforeClose.Count);

        closeButton.Click();

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count));
    }

    [TestMethod]
    public async Task BitSnackBarCloseMethodTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var item = await com.Instance.Show("title");

        await com.Instance.Close(item);

        Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count);
        Assert.AreEqual(0, com.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitSnackBarClearTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("first");
        await com.Instance.Show("second");
        await com.Instance.Show("third");

        Assert.AreEqual(3, com.FindAll(".bit-snb-itm").Count);

        await com.Instance.Clear();

        Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count);
        Assert.AreEqual(0, com.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitSnackBarUpdateTest()
    {
        var com = RenderComponent<BitSnackBar>();

        var item = await com.Instance.Show("Uploading...", "file.txt", BitColor.Info);

        item.Title = "Upload complete";
        item.Color = BitColor.Success;

        await com.Instance.Update(item);

        Assert.AreEqual("Upload complete", com.Find(".bit-snb-ttl").InnerHtml);
        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-suc"));
    }

    [TestMethod]
    public async Task BitSnackBarUpdateRestartsTheProgressBarTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMinutes(1));
        });

        var item = await com.Instance.Show("title");

        Assert.IsTrue(com.Find(".bit-snb-prb").GetAttribute("style")!.Contains("animation-duration:60s"));

        // A CSS animation does not start over because its element was re-rendered, so the bar is keyed by the
        // countdown it draws and a restarted one replaces it. What that is visible as here is the bar coming back
        // with the lifetime the restarted countdown was given.
        item.AutoDismissTime = TimeSpan.FromSeconds(30);

        await com.Instance.Update(item);

        Assert.IsTrue(com.Find(".bit-snb-prb").GetAttribute("style")!.Contains("animation-duration:30s"));
    }

    [TestMethod]
    public async Task BitSnackBarUpdateKeepsAProgrammaticPauseTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMinutes(1));
        });

        var item = await com.Instance.Show("title");

        await com.Instance.Pause(item);

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        // A hold taken from code stands until the code lets it go, exactly as a hold taken by the pointer stands
        // until the pointer leaves: the restarted countdown starts held back rather than running.
        await com.Instance.Update(item);

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        await com.Instance.Resume(item);

        Assert.IsFalse(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));
    }

    [TestMethod]
    public async Task BitSnackBarUpdateClearsAnUnheldPausedStateTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMinutes(1));
        });

        var item = await com.Instance.Show("title");

        com.Find(".bit-snb-itm").PointerEnter();

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        com.Find(".bit-snb-itm").PointerLeave();

        await com.Instance.Update(item);

        Assert.IsFalse(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));
    }

    [TestMethod]
    public async Task BitSnackBarUpdateOfAnUnknownItemIsNoOpTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Update(new BitSnackBarItem { Title = "nothing" });

        Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarTransitionDurationKeepsTheItemWhileItLeavesTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 400));

        var item = await com.Instance.Show("title");

        var closing = com.Instance.Close(item);

        // The item is still in the DOM, marked as on its way out, until the exit animation has played.
        com.WaitForAssertion(() => Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-dsm")));

        await closing;

        Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public void BitSnackBarTransitionDurationTokenTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 350));

        Assert.IsTrue(com.Find(".bit-snb").GetAttribute("style")!.Contains("--bit-snb-dur-full:350ms"));
    }

    [TestMethod,
         DataRow(true),
         DataRow(false)
    ]
    public async Task BitSnackBarPersistentTest(bool persistent)
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Persistent, persistent));

        await com.Instance.Show("title");

        Assert.AreEqual(persistent ? 0 : 1, com.FindAll(".bit-snb-cbt").Count);
    }

    [TestMethod]
    public async Task BitSnackBarPerItemPersistentTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("dismissible");
        await com.Instance.Show("persistent", persistent: true);

        var items = com.FindAll(".bit-snb-itm");

        Assert.AreEqual(2, items.Count);
        Assert.AreEqual(1, items[0].QuerySelectorAll(".bit-snb-cbt").Length);
        Assert.AreEqual(0, items[1].QuerySelectorAll(".bit-snb-cbt").Length);
    }

    [TestMethod]
    public async Task BitSnackBarMaxItemsTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 2);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("first");
        await com.Instance.Show("second");
        await com.Instance.Show("third");

        Assert.AreEqual(2, com.FindAll(".bit-snb-itm").Count);
        Assert.AreEqual("second", com.Instance.Items[0].Title);
        Assert.AreEqual("third", com.Instance.Items[1].Title);
    }

    [TestMethod]
    public async Task BitSnackBarMaxItemsWithNewestOnTopDropsTheOldestTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 2);
            parameters.Add(p => p.NewestOnTop, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("first");
        await com.Instance.Show("second");
        await com.Instance.Show("third");

        Assert.AreEqual(2, com.Instance.Items.Count);
        Assert.AreEqual("third", com.Instance.Items[0].Title);
        Assert.AreEqual("second", com.Instance.Items[1].Title);
    }

    [TestMethod,
         DataRow(0),
         DataRow(-1)
    ]
    public async Task BitSnackBarNonPositiveMaxItemsMeansNoCapTest(int maxItems)
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.MaxItems, maxItems));

        await com.Instance.Show("first");
        await com.Instance.Show("second");
        await com.Instance.Show("third");

        Assert.AreEqual(3, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarNewestOnTopTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.NewestOnTop, true));

        await com.Instance.Show("first");
        await com.Instance.Show("second");

        var titles = com.FindAll(".bit-snb-ttl").Select(t => t.InnerHtml).ToArray();

        Assert.AreEqual("second", titles[0]);
        Assert.AreEqual("first", titles[1]);
    }

    [TestMethod]
    public async Task BitSnackBarPreventDuplicatesTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.PreventDuplicates, true));

        var first = await com.Instance.Show("title", "body", BitColor.Info);
        var second = await com.Instance.Show("title", "body", BitColor.Info);

        Assert.AreSame(first, second);
        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarPreventDuplicatesAllowsDifferentItemsTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.PreventDuplicates, true));

        await com.Instance.Show("title", "body", BitColor.Info);
        await com.Instance.Show("title", "body", BitColor.Error);
        await com.Instance.Show("title", "other body", BitColor.Info);

        Assert.AreEqual(3, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarDuplicatesAreAllowedByDefaultTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title", "body");
        await com.Instance.Show("title", "body");

        Assert.AreEqual(2, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarOnShowAndOnDismissTest()
    {
        BitSnackBarItem? shown = null;
        BitSnackBarItem? dismissed = null;

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OnShow, (BitSnackBarItem i) => shown = i);
            parameters.Add(p => p.OnDismiss, (BitSnackBarItem i) => dismissed = i);
        });

        var item = await com.Instance.Show("title");

        Assert.AreSame(item, shown);
        Assert.IsNull(dismissed);

        await com.Instance.Close(item);

        Assert.AreSame(item, dismissed);
    }

    [TestMethod]
    public async Task BitSnackBarItemOnDismissTest()
    {
        BitSnackBarItem? dismissed = null;

        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var item = new BitSnackBarItem
        {
            Title = "title",
            OnDismiss = i => { dismissed = i; return Task.CompletedTask; }
        };

        await com.Instance.Show(item);
        await com.Instance.Close(item);

        Assert.AreSame(item, dismissed);
    }

    [TestMethod]
    public async Task BitSnackBarOnItemClickTest()
    {
        BitSnackBarItem? clicked = null;
        BitSnackBarItem? itemClicked = null;

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OnItemClick, (BitSnackBarItem i) => clicked = i);
        });

        var item = new BitSnackBarItem
        {
            Title = "title",
            OnClick = i => { itemClicked = i; return Task.CompletedTask; }
        };

        await com.Instance.Show(item);

        com.Find(".bit-snb-itm").Click();

        Assert.AreSame(item, clicked);
        Assert.AreSame(item, itemClicked);

        // Without DismissOnClick a click leaves the item where it is.
        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarDismissOnClickTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.DismissOnClick, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-clk"));

        com.Find(".bit-snb-itm").Click();

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count));
    }

    [TestMethod]
    public async Task BitSnackBarDismissOnClickSkipsPersistentItemsTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.DismissOnClick, true);
            parameters.Add(p => p.Persistent, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").Click();

        await Task.Delay(50);

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
        Assert.IsFalse(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-clk"));
    }

    [TestMethod]
    public async Task BitSnackBarEscapeKeyDismissesTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").KeyDown("Escape");

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count));
    }

    [TestMethod]
    public async Task BitSnackBarEscapeKeyLeavesPersistentItemsTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.Persistent, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").KeyDown("Escape");

        await Task.Delay(50);

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod,
         DataRow(false, false, "claim"),
         DataRow(true, false, null),
         DataRow(false, true, null)
    ]
    public async Task BitSnackBarEscapeKeyIsClaimedByTheItemsItDismissesTest(bool persistent, bool itemPersistent, string? claim)
    {
        // The item carries data-bit-esc (Utils.claimEscape) for the press that dismisses it, so a dialog around the
        // snack bar stays open on that press, and only for that press: a persistent item leaves the key to the dialog.
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Persistent, persistent));

        await com.Instance.Show("title", persistent: itemPersistent);

        Assert.AreEqual(claim, com.Find(".bit-snb-itm").GetAttribute("data-bit-esc"));
    }

    [TestMethod,
         DataRow(true, false, false, false),
         DataRow(false, true, false, false),
         DataRow(false, false, true, false),
         DataRow(false, false, false, true)
    ]
    public async Task BitSnackBarEscapeKeyWithAModifierLeavesTheItemTest(bool shift, bool ctrl, bool alt, bool meta)
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        await com.Instance.Show("title");

        // Only a plain Escape is claimed from the surface around the snack bar, so only a plain one dismisses the
        // item: one with a modifier goes on to that surface alone.
        com.Find(".bit-snb-itm").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape", ShiftKey = shift, CtrlKey = ctrl, AltKey = alt, MetaKey = meta });

        await Task.Delay(50);

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarEscapeKeyIsClaimedPerItemTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("dismissible");
        await com.Instance.Show("persistent", persistent: true);

        var items = com.FindAll(".bit-snb-itm");

        Assert.AreEqual("claim", items[0].GetAttribute("data-bit-esc"));
        Assert.IsFalse(items[1].HasAttribute("data-bit-esc"));
    }

    [TestMethod]
    public async Task BitSnackBarEscapeKeyIsNotClaimedByAnItemOnItsWayOutTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 400));

        var item = await com.Instance.Show("title");

        Assert.AreEqual("claim", com.Find(".bit-snb-itm").GetAttribute("data-bit-esc"));

        var closing = com.Instance.Close(item);

        // An item that is already leaving does nothing with another Escape (DismissAsync leaves it alone), so the
        // key goes on to the dialog around the snack bar while the exit animation plays.
        com.WaitForAssertion(() => Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-dsm")));
        Assert.IsFalse(com.Find(".bit-snb-itm").HasAttribute("data-bit-esc"));

        await closing;
    }

    [TestMethod]
    public async Task BitSnackBarOtherKeysDoNotDismissTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").KeyDown("Enter");

        await Task.Delay(50);

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarPauseOnHoverTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").PointerEnter();

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        await Task.Delay(TimeSpan.FromMilliseconds(600));

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);

        com.Find(".bit-snb-itm").PointerLeave();

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarPauseOnHoverDisabledTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PauseOnHover, false);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").AssertDoesNotHear("onpointerenter", "onpointerleave");

        Assert.IsFalse(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarFocusPausesTheCountdownTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").FocusIn();

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        await Task.Delay(TimeSpan.FromMilliseconds(600));

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);

        com.Find(".bit-snb-itm").FocusOut();

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarPauseAndResumeMethodsTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        await com.Instance.Pause(item);

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        await Task.Delay(TimeSpan.FromMilliseconds(600));

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);

        await com.Instance.Resume(item);

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarResumeDoesNotOverrideAHoverPauseTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        com.Find(".bit-snb-itm").PointerEnter();

        // A countdown is held back for as long as any one reason to hold it back stands.
        await com.Instance.Resume(item);

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        await Task.Delay(TimeSpan.FromMilliseconds(600));

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);

        com.Find(".bit-snb-itm").PointerLeave();

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarUpdateOfAHoveredItemStartsPausedTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        com.Find(".bit-snb-itm").PointerEnter();

        await com.Instance.Update(item);

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        await Task.Delay(TimeSpan.FromMilliseconds(600));

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public void BitSnackBarRootRegionTest()
    {
        var com = RenderComponent<BitSnackBar>();

        var root = com.Find(".bit-snb");

        Assert.AreEqual("region", root.GetAttribute("role"));
        Assert.AreEqual("Notifications", root.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitSnackBarRootAriaLabelTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.AriaLabel, "Alerts"));

        Assert.AreEqual("Alerts", com.Find(".bit-snb").GetAttribute("aria-label"));
    }

    [TestMethod,
         DataRow(BitColor.Info, "status", "polite"),
         DataRow(BitColor.Success, "status", "polite"),
         DataRow(BitColor.Primary, "status", "polite"),
         DataRow(BitColor.Warning, "status", "assertive"),
         DataRow(BitColor.SevereWarning, "status", "assertive"),
         DataRow(BitColor.Error, "status", "assertive")
    ]
    public async Task BitSnackBarItemLiveRegionTest(BitColor color, string role, string live)
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title", "body", color);

        var item = com.Find(".bit-snb-itm");

        // An alert is announced assertively by the host's region, but the item itself never carries the alert role:
        // a browser raises an alert event of its own for every element that arrives with it, which would say it twice.
        Assert.AreEqual(role, item.GetAttribute("role"));

        // The item is never the live region itself: an element that arrives with its text already inside it is
        // silent in most screen readers, so the announcement is made by the region that was already in the page.
        Assert.AreEqual("off", item.GetAttribute("aria-live"));

        var announcer = com.Find($".bit-snb-lvr[aria-live=\"{live}\"]");

        Assert.AreEqual("true", announcer.GetAttribute("aria-atomic"));
        Assert.AreEqual("title. body", announcer.TextContent);
    }

    [TestMethod]
    public async Task BitSnackBarRoleOverrideTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Role, "log"));

        await com.Instance.Show("title", "body", BitColor.Error);

        // The role of the item is what the politeness of its announcement follows, so an error announced as a
        // log waits for a pause instead of interrupting.
        Assert.AreEqual("log", com.Find(".bit-snb-itm").GetAttribute("role"));
        Assert.AreEqual("title. body", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);
        Assert.AreEqual("", com.Find(".bit-snb-lvr[aria-live=\"assertive\"]").TextContent);
    }

    [TestMethod]
    public async Task BitSnackBarItemRoleOverrideTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Role, "log"));

        await com.Instance.Show(new BitSnackBarItem { Title = "title", Color = BitColor.Info, Role = "alert" });

        Assert.AreEqual("status", com.Find(".bit-snb-itm").GetAttribute("role"));
        Assert.AreEqual("title", com.Find(".bit-snb-lvr[aria-live=\"assertive\"]").TextContent);
        Assert.AreEqual("", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);
    }

    [TestMethod]
    public async Task BitSnackBarDismissButtonAccessibleNameTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title");

        var button = com.Find(".bit-snb-cbt");

        Assert.AreEqual("Close", button.GetAttribute("aria-label"));
        Assert.AreEqual("Close", button.GetAttribute("title"));
        Assert.AreEqual("button", button.GetAttribute("type"));
        Assert.AreEqual("true", com.Find(".bit-snb-cbt > i").GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public async Task BitSnackBarDismissAriaLabelTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.DismissAriaLabel, "بستن"));

        await com.Instance.Show("title");

        Assert.AreEqual("بستن", com.Find(".bit-snb-cbt").GetAttribute("aria-label"));
    }

    [TestMethod]
    public async Task BitSnackBarDismissButtonComesAfterTheContentTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title");

        var header = com.Find(".bit-snb-hdr");

        // The notification is read before the button that throws it away, and tabbed to in the same order.
        Assert.IsTrue(header.Children[0].ClassList.Contains("bit-snb-ttl"));
        Assert.IsTrue(header.Children[^1].ClassList.Contains("bit-snb-cbt"));
    }

    [TestMethod,
         DataRow(BitColor.Info, "bit-icon--Info"),
         DataRow(BitColor.Success, "bit-icon--Completed"),
         DataRow(BitColor.Warning, "bit-icon--Warning"),
         DataRow(BitColor.SevereWarning, "bit-icon--WarningSolid"),
         DataRow(BitColor.Error, "bit-icon--ErrorBadge")
    ]
    public async Task BitSnackBarShowIconTest(BitColor color, string iconClass)
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.ShowIcon, true));

        await com.Instance.Show("title", "body", color);

        var icon = com.Find(".bit-snb-ico");

        Assert.IsTrue(icon.ClassList.Contains(iconClass));
        Assert.AreEqual("true", com.Find(".bit-snb-ict").GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public async Task BitSnackBarNoIconByDefaultTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title");

        Assert.AreEqual(0, com.FindAll(".bit-snb-ico").Count);
    }

    [TestMethod]
    public async Task BitSnackBarIconNameTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.ShowIcon, true);
            parameters.Add(p => p.IconName, "Ringer");
        });

        await com.Instance.Show("title", "body", BitColor.Error);

        Assert.IsTrue(com.Find(".bit-snb-ico").ClassList.Contains("bit-icon--Ringer"));
    }

    [TestMethod]
    public async Task BitSnackBarIconWithCssClassesTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.ShowIcon, true);
            parameters.Add(p => p.Icon, BitIconInfo.Fa("solid circle-info"));
        });

        await com.Instance.Show("title");

        var icon = com.Find(".bit-snb-ico");

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"));
        Assert.IsTrue(icon.ClassList.Contains("fa-circle-info"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon"));
    }

    [TestMethod]
    public async Task BitSnackBarPerItemIconTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.ShowIcon, true);
            parameters.Add(p => p.IconName, "Ringer");
        });

        await com.Instance.Show(new BitSnackBarItem { Title = "a", IconName = "Rocket" });
        await com.Instance.Show(new BitSnackBarItem { Title = "b", HideIcon = true });

        var icons = com.FindAll(".bit-snb-ico");

        Assert.AreEqual(1, icons.Count);
        Assert.IsTrue(icons[0].ClassList.Contains("bit-icon--Rocket"));
    }

    [TestMethod,
         DataRow("title", "Go"),
         DataRow("title", "Cancel")
    ]
    public async Task BitSnackBarDismissIconNameTest(string title, string iconName)
    {
        var com = RenderComponent<BitSnackBar>(
            parameters =>
            {
                parameters.Add(x => x.DismissIconName, iconName);
            }
        );

        await com.Instance.Show(title);

        var closeButtonIcon = com.Find(".bit-snb-cbt > .bit-icon");

        Assert.IsTrue(closeButtonIcon.ClassList.Contains($"bit-icon--{iconName}"));
    }

    [TestMethod,
        DataRow("title", "fa-solid fa-xmark"),
        DataRow("title", "bi bi-x-lg")
    ]
    public async Task BitSnackBarDismissIconParameterWithCssClassesTest(string title, string cssClasses)
    {
        var com = RenderComponent<BitSnackBar>(
            parameters =>
            {
                parameters.Add(x => x.DismissIcon, (BitIconInfo)cssClasses!);
            }
        );

        await com.Instance.Show(title);

        var closeButtonIcon = com.Find(".bit-snb-cbt > i");

        var classes = cssClasses.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var cls in classes)
        {
            Assert.IsTrue(closeButtonIcon.ClassList.Contains(cls), $"Dismiss icon should contain class '{cls}'");
        }
    }

    [TestMethod,
        DataRow("title")
    ]
    public async Task BitSnackBarDismissIconInfoCssHelperTest(string title)
    {
        var com = RenderComponent<BitSnackBar>(
            parameters =>
            {
                parameters.Add(x => x.DismissIcon, BitIconInfo.Css("fa-solid fa-xmark"));
            }
        );

        await com.Instance.Show(title);

        var closeButtonIcon = com.Find(".bit-snb-cbt > i");

        Assert.IsTrue(closeButtonIcon.ClassList.Contains("fa-solid"));
        Assert.IsTrue(closeButtonIcon.ClassList.Contains("fa-xmark"));
    }

    [TestMethod,
        DataRow("title")
    ]
    public async Task BitSnackBarDismissIconInfoFaHelperTest(string title)
    {
        var com = RenderComponent<BitSnackBar>(
            parameters =>
            {
                parameters.Add(x => x.DismissIcon, BitIconInfo.Fa("solid xmark"));
            }
        );

        await com.Instance.Show(title);

        var closeButtonIcon = com.Find(".bit-snb-cbt > i");

        Assert.IsTrue(closeButtonIcon.ClassList.Contains("fa-solid"));
        Assert.IsTrue(closeButtonIcon.ClassList.Contains("fa-xmark"));
    }

    [TestMethod,
        DataRow("title")
    ]
    public async Task BitSnackBarDismissIconInfoBiHelperTest(string title)
    {
        var com = RenderComponent<BitSnackBar>(
            parameters =>
            {
                parameters.Add(x => x.DismissIcon, BitIconInfo.Bi("x-lg"));
            }
        );

        await com.Instance.Show(title);

        var closeButtonIcon = com.Find(".bit-snb-cbt > i");

        Assert.IsTrue(closeButtonIcon.ClassList.Contains("bi"));
        Assert.IsTrue(closeButtonIcon.ClassList.Contains("bi-x-lg"));
    }

    [TestMethod,
        DataRow("title")
    ]
    public async Task BitSnackBarDismissIconTakesPrecedenceOverDismissIconNameTest(string title)
    {
        var com = RenderComponent<BitSnackBar>(
            parameters =>
            {
                parameters.Add(x => x.DismissIcon, BitIconInfo.Fa("solid xmark"));
                parameters.Add(x => x.DismissIconName, "Cancel");
            }
        );

        await com.Instance.Show(title);

        var closeButtonIcon = com.Find(".bit-snb-cbt > i");

        // DismissIcon should take precedence
        Assert.IsTrue(closeButtonIcon.ClassList.Contains("fa-solid"));
        Assert.IsTrue(closeButtonIcon.ClassList.Contains("fa-xmark"));

        // Should not contain DismissIconName classes
        Assert.IsFalse(closeButtonIcon.ClassList.Contains("bit-icon"));
        Assert.IsFalse(closeButtonIcon.ClassList.Contains("bit-icon--Cancel"));
    }

    [TestMethod,
        DataRow("title")
    ]
    public async Task BitSnackBarTitleTemplateTest(string title)
    {
        RenderFragment<string> titleTemplate = (text) => (builder) =>
        {
            builder.AddMarkupContent(0, $"<span>{text}</span>");
        };
        var com = RenderComponent<BitSnackBar>(parameters => parameters
            .Add(p => p.TitleTemplate, titleTemplate)
        );

        await com.Instance.Show(title);

        var titleTemplateElement = com.Find(".bit-snb-hdr");

        var expectedHtml = $@"<span>{title}</span>
                              <button diff:ignore></button>";

        titleTemplateElement.InnerHtml.MarkupMatches(expectedHtml);
    }

    [TestMethod,
        DataRow("title", "body")
    ]
    public async Task BitSnackBarBodyTemplateTest(string title, string body)
    {
        RenderFragment<string> bodyTemplate = (text) => (builder) =>
        {
            builder.AddMarkupContent(0, $"<p>{text}</p>");
        };
        var com = RenderComponent<BitSnackBar>(parameters => parameters
            .Add(p => p.BodyTemplate, bodyTemplate)
        );

        await com.Instance.Show(title, body);

        var itemTemplateElement = com.Find(".bit-snb-itm");

        var expectedHtml = $@"<div diff:ignore></div>
                              <p>{body}</p>";

        itemTemplateElement.InnerHtml.MarkupMatches(expectedHtml);
    }

    [TestMethod]
    public async Task BitSnackBarActionsTemplateTest()
    {
        RenderFragment<BitSnackBarItem> actionsTemplate = item => builder =>
        {
            builder.AddMarkupContent(0, $"<button class=\"undo\">Undo {item.Title}</button>");
        };

        var com = RenderComponent<BitSnackBar>(parameters => parameters
            .Add(p => p.ActionsTemplate, actionsTemplate)
        );

        await com.Instance.Show("title", "body");

        var actions = com.Find(".bit-snb-act");

        Assert.AreEqual("Undo title", actions.QuerySelector(".undo")!.TextContent);
    }

    [TestMethod]
    public async Task BitSnackBarNoActionAreaWithoutTemplateTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title", "body");

        Assert.AreEqual(0, com.FindAll(".bit-snb-act").Count);
    }

    [TestMethod]
    public async Task BitSnackBarItemActionsTakePrecedenceTest()
    {
        RenderFragment<BitSnackBarItem> actionsTemplate = item => builder =>
        {
            builder.AddMarkupContent(0, "<span class=\"host\">host</span>");
        };

        var com = RenderComponent<BitSnackBar>(parameters => parameters
            .Add(p => p.ActionsTemplate, actionsTemplate)
        );

        await com.Instance.Show(new BitSnackBarItem
        {
            Title = "title",
            Actions = builder => builder.AddMarkupContent(0, "<span class=\"own\">own</span>")
        });

        Assert.AreEqual(1, com.FindAll(".bit-snb-act .own").Count);
        Assert.AreEqual(0, com.FindAll(".bit-snb-act .host").Count);
    }

    [TestMethod]
    public async Task BitSnackBarTemplateTest()
    {
        RenderFragment<BitSnackBarItem> template = item => builder =>
        {
            builder.AddMarkupContent(0, $"<div class=\"custom\">{item.Title}</div>");
        };

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.Template, template);
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMinutes(1));
        });

        await com.Instance.Show("title", "body");

        Assert.AreEqual("title", com.Find(".custom").TextContent);

        // The template takes the place of the header, body and actions, and keeps the countdown bar.
        Assert.AreEqual(0, com.FindAll(".bit-snb-hdr").Count);
        Assert.AreEqual(0, com.FindAll(".bit-snb-bdy").Count);
        Assert.AreEqual(1, com.FindAll(".bit-snb-prb").Count);
    }

    [TestMethod,
         DataRow(true),
         DataRow(false)
    ]
    public async Task BitSnackBarMultilineTest(bool multiline)
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Multiline, multiline));

        await com.Instance.Show("title", "body");

        Assert.AreEqual(multiline is false, com.Find(".bit-snb-ttl").ClassList.Contains("bit-snb-elp"));
        Assert.AreEqual(multiline is false, com.Find(".bit-snb-bdy").ClassList.Contains("bit-snb-elp"));
    }

    [TestMethod]
    public async Task BitSnackBarTitleCarriesItsFullTextAsATooltipTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("a very long title");

        Assert.AreEqual("a very long title", com.Find(".bit-snb-ttl").GetAttribute("title"));
    }

    [TestMethod]
    public async Task BitSnackBarItemCssClassAndStyleTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title", "body", cssClass: "custom-class", cssStyle: "color: red");

        var item = com.Find(".bit-snb-itm");

        Assert.IsTrue(item.ClassList.Contains("custom-class"));
        Assert.IsTrue(item.GetAttribute("style")!.Contains("color: red"));
    }

    [TestMethod]
    public async Task BitSnackBarItemStyleIsJoinedWithTheStylesContainerTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters
            .Add(p => p.Styles, new BitSnackBarClassStyles { Container = "border: 1px solid red" })
        );

        await com.Instance.Show("title", "body", cssStyle: "color: blue");

        var style = com.Find(".bit-snb-itm").GetAttribute("style")!;

        // Two parts in one style attribute are only two declarations while a semicolon stands between them.
        Assert.IsTrue(style.Contains("border: 1px solid red;color: blue"), style);
    }

    [TestMethod]
    public async Task BitSnackBarClassesTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.ShowIcon, true);
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMinutes(1));
            parameters.Add(p => p.ActionsTemplate, (RenderFragment<BitSnackBarItem>)(item => builder => builder.AddMarkupContent(0, "<span>a</span>")));
            parameters.Add(p => p.Classes, new BitSnackBarClassStyles
            {
                Root = "custom-root",
                Container = "custom-container",
                Header = "custom-header",
                IconContainer = "custom-icon-container",
                Icon = "custom-icon",
                Title = "custom-title",
                Body = "custom-body",
                Actions = "custom-actions",
                DismissButton = "custom-dismiss-button",
                DismissIcon = "custom-dismiss-icon",
                ProgressBar = "custom-progress-bar"
            });
        });

        await com.Instance.Show("title", "body");

        Assert.IsTrue(com.Find(".bit-snb").ClassList.Contains("custom-root"));
        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("custom-container"));
        Assert.IsTrue(com.Find(".bit-snb-hdr").ClassList.Contains("custom-header"));
        Assert.IsTrue(com.Find(".bit-snb-ict").ClassList.Contains("custom-icon-container"));
        Assert.IsTrue(com.Find(".bit-snb-ico").ClassList.Contains("custom-icon"));
        Assert.IsTrue(com.Find(".bit-snb-ttl").ClassList.Contains("custom-title"));
        Assert.IsTrue(com.Find(".bit-snb-bdy").ClassList.Contains("custom-body"));
        Assert.IsTrue(com.Find(".bit-snb-act").ClassList.Contains("custom-actions"));
        Assert.IsTrue(com.Find(".bit-snb-cbt").ClassList.Contains("custom-dismiss-button"));
        Assert.IsTrue(com.Find(".bit-snb-cbt > i").ClassList.Contains("custom-dismiss-icon"));
        Assert.IsTrue(com.Find(".bit-snb-prb").ClassList.Contains("custom-progress-bar"));
    }

    [TestMethod]
    public async Task BitSnackBarStylesTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.ShowIcon, true);
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMinutes(1));
            parameters.Add(p => p.ActionsTemplate, (RenderFragment<BitSnackBarItem>)(item => builder => builder.AddMarkupContent(0, "<span>a</span>")));
            parameters.Add(p => p.Styles, new BitSnackBarClassStyles
            {
                Root = "z-index: 1",
                Container = "color: red",
                Header = "color: green",
                IconContainer = "color: blue",
                Icon = "font-size: 1rem",
                Title = "font-weight: 700",
                Body = "font-style: italic",
                Actions = "gap: 1rem",
                DismissButton = "opacity: 0.5",
                DismissIcon = "font-size: 2rem",
                ProgressBar = "background-color: red"
            });
        });

        await com.Instance.Show("title", "body");

        Assert.IsTrue(com.Find(".bit-snb").GetAttribute("style")!.Contains("z-index: 1"));
        Assert.IsTrue(com.Find(".bit-snb-itm").GetAttribute("style")!.Contains("color: red"));
        Assert.IsTrue(com.Find(".bit-snb-hdr").GetAttribute("style")!.Contains("color: green"));
        Assert.IsTrue(com.Find(".bit-snb-ict").GetAttribute("style")!.Contains("color: blue"));
        Assert.IsTrue(com.Find(".bit-snb-ico").GetAttribute("style")!.Contains("font-size: 1rem"));
        Assert.IsTrue(com.Find(".bit-snb-ttl").GetAttribute("style")!.Contains("font-weight: 700"));
        Assert.IsTrue(com.Find(".bit-snb-bdy").GetAttribute("style")!.Contains("font-style: italic"));
        Assert.IsTrue(com.Find(".bit-snb-act").GetAttribute("style")!.Contains("gap: 1rem"));
        Assert.IsTrue(com.Find(".bit-snb-cbt").GetAttribute("style")!.Contains("opacity: 0.5"));
        Assert.IsTrue(com.Find(".bit-snb-cbt > i").GetAttribute("style")!.Contains("font-size: 2rem"));
        Assert.IsTrue(com.Find(".bit-snb-prb").GetAttribute("style")!.Contains("background-color: red"));
    }

    [TestMethod,
         DataRow(BitDir.Ltr),
         DataRow(BitDir.Rtl),
         DataRow(BitDir.Auto),
         DataRow(null)
    ]
    public void BitSnackBarDirTest(BitDir? dir)
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            if (dir.HasValue) parameters.Add(p => p.Dir, dir.Value);
        });

        var root = com.Find(".bit-snb");

        if (dir is null)
        {
            Assert.IsFalse(root.HasAttribute("dir"));
            Assert.IsFalse(root.ClassList.Contains("bit-rtl"));
        }
        else
        {
            Assert.AreEqual(dir.Value.ToString().ToLower(), root.GetAttribute("dir"));
            Assert.AreEqual(dir == BitDir.Rtl, root.ClassList.Contains("bit-rtl"));
        }
    }

    [TestMethod,
         DataRow(BitVisibility.Visible, ""),
         DataRow(BitVisibility.Hidden, "visibility:hidden"),
         DataRow(BitVisibility.Collapsed, "display:none")
    ]
    public void BitSnackBarVisibilityTest(BitVisibility visibility, string expectedStyle)
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Visibility, visibility));

        var style = com.Find(".bit-snb").GetAttribute("style") ?? "";

        if (expectedStyle.HasValue())
        {
            Assert.IsTrue(style.Contains(expectedStyle), style);
        }
        else
        {
            Assert.IsFalse(style.Contains("visibility:hidden"));
            Assert.IsFalse(style.Contains("display:none"));
        }
    }

    [TestMethod]
    public async Task BitSnackBarShowIsANoOpOnNullItemTest()
    {
        var com = RenderComponent<BitSnackBar>();

        // A public method of a component is a no-op on what it cannot use: a null item shows nothing and comes back null.
        var shown = await com.Instance.Show(null!);

        Assert.IsNull(shown);
        Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarTrackIsANoOpOnNullTaskTest()
    {
        var com = RenderComponent<BitSnackBar>();

        Assert.AreEqual(0, await com.Instance.Track<int>(null!, "Loading", n => "Done", ex => "Failed"));
        await com.Instance.Track(null!, "Loading", "Done", ex => "Failed");

        Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarTrackFallsBackFromNullTitleCallbacksTest()
    {
        var com = RenderComponent<BitSnackBar>();

        // A null title callback falls back the way one that throws does: the loading title on success.
        Assert.AreEqual(7, await com.InvokeAsync(() => com.Instance.Track(Task.FromResult(7), "Loading", (Func<int, string>)null!, null!)));
        Assert.AreEqual("Loading", com.Instance.Items[0].Title);
    }

    [TestMethod]
    public async Task BitSnackBarItemDataIsCarriedAlongTest()
    {
        object? payload = null;

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OnDismiss, (BitSnackBarItem i) => payload = i.Data);
        });

        var item = new BitSnackBarItem { Title = "title", Data = 42 };

        await com.Instance.Show(item);
        await com.Instance.Close(item);

        Assert.AreEqual(42, payload);
    }

    [TestMethod]
    public async Task BitSnackBarNonLiveRoleIsNotAnnouncedTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Role, "presentation"));

        await com.Instance.Show("title", "body", BitColor.Error);

        var item = com.Find(".bit-snb-itm");

        Assert.AreEqual("presentation", item.GetAttribute("role"));
        Assert.AreEqual("off", item.GetAttribute("aria-live"));

        // Asking for a role that is not a live one really does opt the item out of being announced.
        Assert.AreEqual("", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);
        Assert.AreEqual("", com.Find(".bit-snb-lvr[aria-live=\"assertive\"]").TextContent);
    }

    [TestMethod]
    public async Task BitSnackBarMultilineTitleHasNoTooltipTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Multiline, true));

        await com.Instance.Show("a very long title");

        Assert.IsFalse(com.Find(".bit-snb-ttl").HasAttribute("title"));
    }

    [TestMethod]
    public async Task BitSnackBarItemsIsASnapshotTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var first = await com.Instance.Show("first");
        await com.Instance.Show("second");

        var snapshot = com.Instance.Items;

        await com.Instance.Close(first);

        Assert.AreEqual(2, snapshot.Count);
        Assert.AreEqual(1, com.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitSnackBarPauseOnPageHiddenWithoutTheServicesStillCountsDownTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PauseOnPageHidden, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarShowFromABackgroundThreadTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await Task.Run(() => com.Instance.Show("title", "body"));

        com.WaitForAssertion(() => Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count));
    }

    [TestMethod]
    public async Task BitSnackBarMaxItemsWhileAnItemIsLeavingTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 2);
            parameters.Add(p => p.TransitionDuration, 300);
        });

        var first = await com.Instance.Show("first");
        await com.Instance.Show("second");

        // The first item is still on screen playing its exit animation while a third arrives.
        var closing = com.Instance.Close(first);

        await com.Instance.Show("third");

        await closing;

        com.WaitForAssertion(() => Assert.AreEqual(2, com.Instance.Items.Count), TimeSpan.FromSeconds(5));

        Assert.AreEqual("second", com.Instance.Items[0].Title);
        Assert.AreEqual("third", com.Instance.Items[1].Title);
    }

    [TestMethod]
    public async Task BitSnackBarDisposeCancelsTheCountdownTest()
    {
        var dismissed = 0;

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(200));
            parameters.Add(p => p.OnDismiss, (BitSnackBarItem _) => dismissed++);
        });

        var item = await com.Instance.Show("title");

        await ((IAsyncDisposable)com.Instance).DisposeAsync();

        await Task.Delay(TimeSpan.FromMilliseconds(500));

        // The countdown runs unawaited, so nothing it threw would ever reach this test; what is checked is that it
        // did nothing once the countdown and the exit animation of a disposed snack bar would have run out.
        Assert.AreEqual(0, dismissed);
        Assert.IsNull(item.DismissReason);
    }
    [TestMethod]
    public async Task BitSnackBarHideDismissKeepsTheCountdownTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.HideDismiss, true);
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        // Unlike Persistent, this only takes the button away.
        Assert.AreEqual(0, com.FindAll(".bit-snb-cbt").Count);
        Assert.AreEqual(1, com.FindAll(".bit-snb-prb").Count);

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarPerItemHideDismissTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show(new BitSnackBarItem { Title = "with" });
        await com.Instance.Show(new BitSnackBarItem { Title = "without", HideDismiss = true });

        Assert.AreEqual(1, com.FindAll(".bit-snb-cbt").Count);
    }

    [TestMethod]
    public async Task BitSnackBarHideDismissStillAnswersEscapeTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.HideDismiss, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").KeyDown("Escape");

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarHideDismissStillAnswersDismissOnClickTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.HideDismiss, true);
            parameters.Add(p => p.DismissOnClick, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").Click();

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public void BitSnackBarOffsetTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Offset, "2rem"));

        Assert.IsTrue(com.Find(".bit-snb").GetAttribute("style")!.Contains("--bit-snb-off:2rem"));
    }

    [TestMethod]
    public void BitSnackBarNoOffsetTokenByDefaultTest()
    {
        var com = RenderComponent<BitSnackBar>();

        Assert.IsFalse((com.Find(".bit-snb").GetAttribute("style") ?? "").Contains("--bit-snb-off"));
    }

    [TestMethod,
         DataRow(true),
         DataRow(false)
    ]
    public async Task BitSnackBarReverseProgressTest(bool reverse)
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMinutes(1));
            parameters.Add(p => p.ReverseProgress, reverse);
        });

        await com.Instance.Show("title");

        Assert.AreEqual(reverse, com.Find(".bit-snb-prb").ClassList.Contains("bit-snb-rvp"));
    }

    [TestMethod]
    public async Task BitSnackBarOverflowQueueHoldsTheExtraItemTest()
    {
        var shown = new List<string>();

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 2);
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Queue);
            parameters.Add(p => p.OnShow, (BitSnackBarItem i) => shown.Add(i.Title));
        });

        var first = await com.Instance.Show("first");
        await com.Instance.Show("second");
        var third = await com.Instance.Show("third");

        Assert.AreEqual(2, com.Instance.Items.Count);
        Assert.AreEqual(1, com.Instance.PendingItems.Count);
        Assert.AreSame(third, com.Instance.PendingItems[0]);
        CollectionAssert.AreEqual(new[] { "first", "second" }, shown);

        await com.Instance.Close(first);

        // The slot the first item held goes to whatever was waiting for one.
        Assert.AreEqual(0, com.Instance.PendingItems.Count);
        CollectionAssert.AreEqual(new[] { "first", "second", "third" }, shown);
        Assert.AreEqual("third", com.Instance.Items[1].Title);
    }

    [TestMethod]
    public async Task BitSnackBarOverflowQueueKeepsTheArrivalOrderTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 1);
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Queue);
        });

        var first = await com.Instance.Show("first");
        await com.Instance.Show("second");
        await com.Instance.Show("third");

        Assert.AreEqual("second", com.Instance.PendingItems[0].Title);
        Assert.AreEqual("third", com.Instance.PendingItems[1].Title);

        await com.Instance.Close(first);

        Assert.AreEqual("second", com.Instance.Items[0].Title);
        Assert.AreEqual(1, com.Instance.PendingItems.Count);
    }

    [TestMethod]
    public async Task BitSnackBarOverflowSkipDropsTheExtraItemTest()
    {
        var shown = 0;

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 2);
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Skip);
            parameters.Add(p => p.OnShow, (BitSnackBarItem _) => shown++);
        });

        await com.Instance.Show("first");
        await com.Instance.Show("second");
        await com.Instance.Show("third");

        Assert.AreEqual(2, com.Instance.Items.Count);
        Assert.AreEqual(0, com.Instance.PendingItems.Count);
        Assert.AreEqual(2, shown);
        Assert.AreEqual("first", com.Instance.Items[0].Title);
    }

    [TestMethod]
    public async Task BitSnackBarOverflowIsIgnoredWithoutAMaxItemsTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Queue);
        });

        await com.Instance.Show("first");
        await com.Instance.Show("second");
        await com.Instance.Show("third");

        Assert.AreEqual(3, com.Instance.Items.Count);
        Assert.AreEqual(0, com.Instance.PendingItems.Count);
    }

    [TestMethod]
    public async Task BitSnackBarClosingAQueuedItemTakesItOutOfTheQueueTest()
    {
        BitSnackBarItem? dismissed = null;

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 1);
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Queue);
            parameters.Add(p => p.OnDismiss, (BitSnackBarItem i) => dismissed = i);
        });

        await com.Instance.Show("first");
        var queued = await com.Instance.Show("second");

        await com.Instance.Close(queued);

        Assert.AreEqual(0, com.Instance.PendingItems.Count);
        Assert.AreSame(queued, dismissed);
        Assert.AreEqual(BitSnackBarDismissReason.Programmatic, queued.DismissReason);
        Assert.AreEqual(1, com.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitSnackBarClearEmptiesTheQueueTest()
    {
        var dismissed = new List<string>();

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 1);
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Queue);
            parameters.Add(p => p.OnDismiss, (BitSnackBarItem i) => dismissed.Add(i.Title));
        });

        await com.Instance.Show("first");
        await com.Instance.Show("second");

        await com.Instance.Clear();

        Assert.AreEqual(0, com.Instance.Items.Count);
        Assert.AreEqual(0, com.Instance.PendingItems.Count);
        CollectionAssert.AreEquivalent(new[] { "first", "second" }, dismissed);
    }

    [TestMethod]
    public async Task BitSnackBarShowingAQueuedItemAgainIsNoOpTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 1);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Queue);
        });

        await com.Instance.Show("first");

        var queued = await com.Instance.Show("second");
        var again = await com.Instance.Show(queued);

        Assert.AreSame(queued, again);
        Assert.AreEqual(1, com.Instance.PendingItems.Count);
    }

    [TestMethod]
    public async Task BitSnackBarPreventDuplicatesReachesTheQueueTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 1);
            parameters.Add(p => p.PreventDuplicates, true);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Queue);
        });

        await com.Instance.Show("first");

        var queued = await com.Instance.Show("second", "body");
        var duplicate = await com.Instance.Show("second", "body");

        Assert.AreSame(queued, duplicate);
        Assert.AreEqual(1, com.Instance.PendingItems.Count);
    }

    [TestMethod]
    public async Task BitSnackBarPendingItemsIsASnapshotTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 1);
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Queue);
        });

        var first = await com.Instance.Show("first");
        await com.Instance.Show("second");

        var snapshot = com.Instance.PendingItems;

        await com.Instance.Close(first);

        Assert.AreEqual(1, snapshot.Count);
        Assert.AreEqual(0, com.Instance.PendingItems.Count);
    }

    [TestMethod]
    public async Task BitSnackBarPreventDuplicatesRestartsTheCountdownTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PreventDuplicates, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromSeconds(1));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title", "body");

        await Task.Delay(300);

        // Measured from before the repeat to after the item is seen to leave, which is never shorter than the
        // countdown the repeat started: a slow machine only lengthens it. A fixed wait checked against a countdown
        // that keeps running instead fails whenever the wait itself runs late.
        var sinceTheRepeat = System.Diagnostics.Stopwatch.StartNew();

        var repeat = await com.Instance.Show("title", "body");

        // The repeat folded into the item that is still showing, which is the one whose countdown is started over.
        Assert.AreSame(item, repeat);

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));

        sinceTheRepeat.Stop();

        // The repeat is news of its own, so the notification that stands for it is given its full lifetime back
        // rather than being left to run out on the clock of the first one, some 700 ms after the repeat. The margin
        // is the coarser clock the timers run on.
        Assert.IsTrue(sinceTheRepeat.Elapsed >= TimeSpan.FromMilliseconds(950),
                      $"The item left {sinceTheRepeat.ElapsedMilliseconds} ms after the repeat, before a full lifetime.");
    }

    [TestMethod,
         DataRow(BitColor.Info, "polite"),
         DataRow(BitColor.Success, "polite"),
         DataRow(BitColor.Warning, "assertive"),
         DataRow(BitColor.Error, "assertive")
    ]
    public async Task BitSnackBarAnnouncesAnArrivingItemTest(BitColor color, string politeness)
    {
        var com = RenderComponent<BitSnackBar>();

        var other = politeness == "polite" ? "assertive" : "polite";

        // Both regions are in the page from the first render, which is the only way what is put into one of them
        // later is heard at all.
        Assert.AreEqual(2, com.FindAll(".bit-snb-lvr").Count);

        await com.Instance.Show("title", "body", color);

        Assert.AreEqual("title. body", com.Find($".bit-snb-lvr[aria-live=\"{politeness}\"]").TextContent);
        Assert.AreEqual("", com.Find($".bit-snb-lvr[aria-live=\"{other}\"]").TextContent);
    }

    [TestMethod]
    public async Task BitSnackBarAnnouncesATitleOnlyItemTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title");

        Assert.AreEqual("title", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);
    }

    [TestMethod]
    public async Task BitSnackBarAnnounceTextOverridesTheTextOnScreenTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show(new BitSnackBarItem
        {
            Title = "ETA 5m",
            Body = "Sync in progress.",
            AnnounceText = "Estimated time of arrival: five minutes."
        });

        Assert.AreEqual("Estimated time of arrival: five minutes.", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);
    }

    [TestMethod]
    public async Task BitSnackBarEmptyAnnounceTextSilencesTheItemTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show(new BitSnackBarItem { Title = "title", Body = "body", AnnounceText = "" });

        Assert.AreEqual("", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);
        Assert.AreEqual("", com.Find(".bit-snb-lvr[aria-live=\"assertive\"]").TextContent);
    }

    [TestMethod]
    public async Task BitSnackBarTakesTheAnnouncementBackWhenTheItemLeavesTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var item = await com.Instance.Show("title", "body");

        Assert.AreEqual("title. body", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);

        await com.Instance.Close(item);

        Assert.AreEqual("", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);
    }

    [TestMethod]
    public async Task BitSnackBarKeepsTheNewerAnnouncementWhenAnOlderItemLeavesTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var first = await com.Instance.Show("first");
        await com.Instance.Show("second");

        await com.Instance.Close(first);

        Assert.AreEqual("second", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);
    }

    [TestMethod]
    public async Task BitSnackBarUpdateAnnouncesTheItemAgainTest()
    {
        var com = RenderComponent<BitSnackBar>();

        var item = await com.Instance.Show("Uploading...", "report.pdf");

        item.Title = "Upload failed";
        item.Color = BitColor.Error;

        await com.Instance.Update(item);

        Assert.AreEqual("Upload failed. report.pdf", com.Find(".bit-snb-lvr[aria-live=\"assertive\"]").TextContent);
    }

    [TestMethod]
    public async Task BitSnackBarAnnouncesTheSameTextTwiceTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.PreventDuplicates, true));

        await com.Instance.Show("title", "body");

        Assert.AreEqual("title. body", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);

        // A region whose content did not change has nothing for a screen reader to notice, so the element that
        // carries the text is keyed by a counter and replaced rather than reused - the repeat is still said, and
        // it is still said in the region the color asks for.
        await com.Instance.Show("title", "body");

        Assert.AreEqual("title. body", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);
        Assert.AreEqual("", com.Find(".bit-snb-lvr[aria-live=\"assertive\"]").TextContent);
        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarFocusDoesNotResumeAnItemThePointerIsStillInsideTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").PointerEnter();
        com.Find(".bit-snb-itm").FocusIn();

        // Focus moving between the controls inside an item reports leaving it before it reports entering it
        // again; the pointer has not moved, so the countdown stays held back.
        com.Find(".bit-snb-itm").FocusOut();

        await Task.Delay(700);

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));
        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);

        com.Find(".bit-snb-itm").PointerLeave();

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarPointerLeavingDoesNotResumeAFocusedItemTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").FocusIn();
        com.Find(".bit-snb-itm").PointerEnter();
        com.Find(".bit-snb-itm").PointerLeave();

        await Task.Delay(700);

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        com.Find(".bit-snb-itm").FocusOut();

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarClickableItemIsATabStopTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.DismissOnClick, true));

        await com.Instance.Show("title");

        Assert.AreEqual("0", com.Find(".bit-snb-itm").GetAttribute("tabindex"));
    }

    [TestMethod]
    public async Task BitSnackBarPlainItemIsNotATabStopTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title");

        Assert.IsFalse(com.Find(".bit-snb-itm").HasAttribute("tabindex"));
    }

    [TestMethod]
    public async Task BitSnackBarClickableItemAnswersTheEnterKeyTest()
    {
        var clicked = 0;

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OnItemClick, (BitSnackBarItem _) => clicked++);
        });

        await com.Instance.Show("title");

        // The key is only answered once it is released, so a control inside the item that turned it into a click
        // of its own has already been heard by then.
        com.Find(".bit-snb-itm").KeyDown("Enter");

        Assert.AreEqual(0, clicked);

        com.Find(".bit-snb-itm").KeyUp("Enter");

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public async Task BitSnackBarClickableItemAnswersTheSpaceKeyTest()
    {
        var clicked = 0;

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OnItemClick, (BitSnackBarItem _) => clicked++);
        });

        await com.Instance.Show("title");

        // Space activates a control the same way Enter does (WCAG 2.1.1), so an item that carries a tab stop of
        // its own has to answer both.
        com.Find(".bit-snb-itm").KeyDown(" ");

        Assert.AreEqual(0, clicked);

        com.Find(".bit-snb-itm").KeyUp(" ");

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public async Task BitSnackBarClickableItemAnswersTheLegacySpacebarKeyTest()
    {
        var clicked = 0;

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OnItemClick, (BitSnackBarItem _) => clicked++);
        });

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").KeyDown("Spacebar");
        com.Find(".bit-snb-itm").KeyUp("Spacebar");

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public async Task BitSnackBarEnterOnAControlInsideTheItemClicksItOnlyOnceTest()
    {
        var clicked = 0;

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OnItemClick, (BitSnackBarItem _) => clicked++);
            parameters.Add(p => p.ActionsTemplate, (RenderFragment<BitSnackBarItem>)(item => builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "class", "custom-action");
                builder.AddContent(2, "Undo");
                builder.CloseElement();
            }));
        });

        await com.Instance.Show("title");

        // The browser turns Enter on a button into a click, which bubbles to the item exactly as a pointer click
        // would; the key-up must not report the same activation a second time.
        com.Find(".bit-snb-itm").KeyDown("Enter");
        com.Find(".custom-action").Click();
        com.Find(".bit-snb-itm").KeyUp("Enter");

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public async Task BitSnackBarEnterOnTheDismissButtonDoesNotClickTheItemTest()
    {
        var clicked = 0;

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OnItemClick, (BitSnackBarItem _) => clicked++);
        });

        var item = await com.Instance.Show("title");

        com.Find(".bit-snb-itm").KeyDown("Enter");
        com.Find(".bit-snb-cbt").Click();

        Assert.AreEqual(0, clicked);
        Assert.AreEqual(BitSnackBarDismissReason.DismissButton, item.DismissReason);
    }

    [TestMethod]
    public async Task BitSnackBarPlainItemIgnoresTheActivationKeysTest()
    {
        var clicked = 0;

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OnDismiss, (BitSnackBarItem _) => clicked++);
        });

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").KeyDown("Enter");
        com.Find(".bit-snb-itm").KeyUp("Enter");

        await Task.Delay(50);

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
        Assert.AreEqual(0, clicked);
    }

    [TestMethod]
    public async Task BitSnackBarDismissReasonOfTheCloseMethodTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var item = await com.Instance.Show("title");

        Assert.IsNull(item.DismissReason);

        await com.Instance.Close(item);

        Assert.AreEqual(BitSnackBarDismissReason.Programmatic, item.DismissReason);
    }

    [TestMethod]
    public async Task BitSnackBarDismissReasonOfTheDismissButtonTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var item = await com.Instance.Show("title");

        com.Find(".bit-snb-cbt").Click();

        com.WaitForAssertion(() => Assert.AreEqual(BitSnackBarDismissReason.DismissButton, item.DismissReason));
    }

    [TestMethod]
    public async Task BitSnackBarDismissReasonOfTheEscapeKeyTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var item = await com.Instance.Show("title");

        com.Find(".bit-snb-itm").KeyDown("Escape");

        com.WaitForAssertion(() => Assert.AreEqual(BitSnackBarDismissReason.Escape, item.DismissReason));
    }

    [TestMethod]
    public async Task BitSnackBarDismissReasonOfAClickTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.DismissOnClick, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        com.Find(".bit-snb-itm").Click();

        com.WaitForAssertion(() => Assert.AreEqual(BitSnackBarDismissReason.Click, item.DismissReason));
    }

    [TestMethod]
    public async Task BitSnackBarDismissReasonOfTheCountdownTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(200));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        com.WaitForAssertion(() => Assert.AreEqual(BitSnackBarDismissReason.Timeout, item.DismissReason), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarDismissReasonOfTheOverflowTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 1);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var first = await com.Instance.Show("first");
        await com.Instance.Show("second");

        Assert.AreEqual(BitSnackBarDismissReason.Overflow, first.DismissReason);
    }

    [TestMethod]
    public async Task BitSnackBarDismissReasonOfTheClearTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var item = await com.Instance.Show("title");

        await com.Instance.Clear();

        Assert.AreEqual(BitSnackBarDismissReason.Clear, item.DismissReason);
    }

    [TestMethod]
    public async Task BitSnackBarShowingADismissedItemAgainClearsItsReasonTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var item = await com.Instance.Show("title");

        await com.Instance.Close(item);

        Assert.AreEqual(BitSnackBarDismissReason.Programmatic, item.DismissReason);

        await com.Instance.Show(item);

        Assert.IsNull(item.DismissReason);
    }

    [TestMethod]
    public async Task BitSnackBarBodyCarriesItsFullTextAsATooltipTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title", "a very long body");

        Assert.AreEqual("a very long body", com.Find(".bit-snb-bdy").GetAttribute("title"));
    }

    [TestMethod]
    public async Task BitSnackBarMultilineBodyHasNoTooltipTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Multiline, true));

        await com.Instance.Show("title", "a very long body");

        Assert.IsFalse(com.Find(".bit-snb-bdy").HasAttribute("title"));
    }

    [TestMethod]
    public async Task BitSnackBarDismissButtonHandsTheFocusOnTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        await com.Instance.Show("first");
        await com.Instance.Show("second");

        com.FindAll(".bit-snb-cbt")[0].Click();

        // A dismiss button that removes itself would otherwise leave the keyboard focus on nothing, sending the
        // next Tab back to the top of the page.
        com.WaitForAssertion(() => Assert.IsTrue(
            Context.JSInterop.Invocations.Any(i => i.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase))));
    }
    [TestMethod]
    public void BitSnackBarMaxWidthTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.MaxWidth, "24rem"));

        Assert.IsTrue(com.Find(".bit-snb").GetAttribute("style")!.Contains("--bit-snb-max-w:24rem"));
    }

    [TestMethod]
    public void BitSnackBarNoMaxWidthTokenByDefaultTest()
    {
        var com = RenderComponent<BitSnackBar>();

        Assert.IsFalse((com.Find(".bit-snb").GetAttribute("style") ?? "").Contains("--bit-snb-max-w"));
    }

    [TestMethod]
    public async Task BitSnackBarClearOnNavigationTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.ClearOnNavigation, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        Services.GetRequiredService<NavigationManager>().NavigateTo("/somewhere-else");

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.Items.Count), TimeSpan.FromSeconds(5));

        Assert.AreEqual(BitSnackBarDismissReason.Clear, item.DismissReason);
    }

    [TestMethod]
    public async Task BitSnackBarClearOnNavigationTurnedOnAfterTheFirstRenderTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        await com.Instance.Show("title");

        com.Render(parameters => parameters.Add(p => p.ClearOnNavigation, true));

        Services.GetRequiredService<NavigationManager>().NavigateTo("/somewhere-else");

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.Items.Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarClearOnNavigationTurnedOffAgainKeepsItsItemsTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.ClearOnNavigation, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        com.Render(parameters => parameters.Add(p => p.ClearOnNavigation, false));

        await com.Instance.Show("title");

        Services.GetRequiredService<NavigationManager>().NavigateTo("/somewhere-else");

        await Task.Delay(100);

        Assert.AreEqual(1, com.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitSnackBarKeepsItsItemsAcrossNavigationByDefaultTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        await com.Instance.Show("title");

        Services.GetRequiredService<NavigationManager>().NavigateTo("/somewhere-else");

        await Task.Delay(100);

        Assert.AreEqual(1, com.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitSnackBarRaisingMaxItemsPromotesTheQueueTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 1);
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Queue);
        });

        await com.Instance.Show("first");
        await com.Instance.Show("second");

        Assert.AreEqual(1, com.Instance.PendingItems.Count);

        // A slot that nothing is going to dismiss its way into still has to be taken by whatever was waiting.
        com.Render(parameters =>
        {
            parameters.Add(p => p.MaxItems, 2);
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Queue);
        });

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.PendingItems.Count), TimeSpan.FromSeconds(5));

        Assert.AreEqual(2, com.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitSnackBarTitleTemplateOfAnUntitledItemTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.TitleTemplate, (RenderFragment<string>)(title => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-title");
                builder.AddContent(2, title.Length.ToString());
                builder.CloseElement();
            }));
        });

        // The template takes a non-nullable string, so an item with no title has to reach it as an empty one.
        await com.Instance.Show(new BitSnackBarItem { Body = "body" });

        Assert.AreEqual("0", com.Find(".custom-title").TextContent);
    }
    [TestMethod]
    public async Task BitSnackBarPointerLeavingDoesNotResumeAProgrammaticPauseTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        await com.Instance.Pause(item);

        // A hold taken from code is a hold of its own, so the pointer wandering over the item and away again
        // does not let it go.
        com.Find(".bit-snb-itm").PointerEnter();
        com.Find(".bit-snb-itm").PointerLeave();

        await Task.Delay(700);

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        await com.Instance.Resume(item);

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarProgrammaticPauseSurvivesTheKeyboardTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        await com.Instance.Pause(item);

        com.Find(".bit-snb-itm").FocusIn();
        com.Find(".bit-snb-itm").FocusOut();

        await Task.Delay(700);

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarPreventDuplicatesLetsThroughAnItemLikeOneThatIsLeavingTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.PreventDuplicates, true);
            parameters.Add(p => p.TransitionDuration, 300);
        });

        var first = await com.Instance.Show("title", "body");

        var closing = com.Instance.Close(first);

        // The first one is on its way out, so an identical notification arriving now is news rather than a repeat:
        // matching it would drop the new one and leave nothing on screen.
        var second = await com.Instance.Show("title", "body");

        await closing;

        Assert.AreNotSame(first, second);

        com.WaitForAssertion(() => Assert.AreEqual(1, com.Instance.Items.Count), TimeSpan.FromSeconds(5));

        Assert.AreSame(second, com.Instance.Items[0]);
    }

    [TestMethod]
    public async Task BitSnackBarShowingADismissedItemAgainStartsItUnheldTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        await com.Instance.Pause(item);
        await com.Instance.Close(item);

        // Nothing an item was holding on to survives its dismissal, or the next countdown it is given would start
        // held back with nothing left to let it go.
        await com.Instance.Show(item);

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }
    [TestMethod]
    public async Task BitSnackBarPreventDuplicatesCountsTheRepeatsTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.PreventDuplicates, true));

        var item = await com.Instance.Show("title", "body");

        Assert.AreEqual(0, item.DuplicateCount);

        await com.Instance.Show("title", "body");
        await com.Instance.Show("title", "body");

        // Suppressing the repeat keeps the page from filling with the same notification, but the thing did happen
        // again; the item that stands for all of them counts how many.
        Assert.AreEqual(2, item.DuplicateCount);
        Assert.AreEqual(1, com.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitSnackBarDuplicateCountResetsWhenTheItemIsShownAfreshTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.PreventDuplicates, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title", "body");

        await com.Instance.Show("title", "body");

        Assert.AreEqual(1, item.DuplicateCount);

        await com.Instance.Close(item);
        await com.Instance.Show(item);

        Assert.AreEqual(0, item.DuplicateCount);
    }

    [TestMethod]
    public async Task BitSnackBarNoDuplicateCountWithoutPreventDuplicatesTest()
    {
        var com = RenderComponent<BitSnackBar>();

        var item = await com.Instance.Show("title", "body");

        await com.Instance.Show("title", "body");

        Assert.AreEqual(0, item.DuplicateCount);
        Assert.AreEqual(2, com.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitSnackBarClickableItemCarriesTheClickableClassTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.DismissOnClick, true));

        await com.Instance.Show("title");

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-clk"));
    }

    [TestMethod]
    public async Task BitSnackBarPersistentItemIsNotClickableThroughDismissOnClickTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.Persistent, true);
            parameters.Add(p => p.DismissOnClick, true);
        });

        await com.Instance.Show("title");

        var item = com.Find(".bit-snb-itm");

        Assert.IsFalse(item.ClassList.Contains("bit-snb-clk"));
        Assert.IsFalse(item.HasAttribute("tabindex"));
    }
    [TestMethod]
    public async Task BitSnackBarTakesTheAnnouncementBackOnceItHasBeenMadeTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title", "body");

        Assert.AreEqual("title. body", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);

        // Text left in the region would be read a second time by anyone going through the page with a virtual
        // cursor, since the item it belongs to is right there saying the same thing.
        com.WaitForAssertion(
            () => Assert.AreEqual("", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent),
            TimeSpan.FromSeconds(5));

        Assert.AreEqual(1, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarDroppingTheQueueBehaviorLetsTheWaitingItemsThroughTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 1);
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Queue);
        });

        await com.Instance.Show("first");
        await com.Instance.Show("second");

        Assert.AreEqual(1, com.Instance.PendingItems.Count);

        // Queueing is no longer how overflow is dealt with, so what was waiting is dealt with the new way rather
        // than held for a slot nobody is going to free.
        com.Render(parameters =>
        {
            parameters.Add(p => p.MaxItems, 1);
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.DismissOldest);
        });

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.PendingItems.Count), TimeSpan.FromSeconds(5));

        Assert.AreEqual(1, com.Instance.Items.Count);
        Assert.AreEqual("second", com.Instance.Items[0].Title);
    }
    [TestMethod]
    public async Task BitSnackBarUpdateOfALeavingItemIsNoOpTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMinutes(1));
            parameters.Add(p => p.TransitionDuration, 300);
        });

        var item = await com.Instance.Show("title", "body");

        var closing = com.Instance.Close(item);

        item.Title = "changed";

        // An item whose exit animation is playing is past being updated: announcing text nobody will see would
        // only be noise, so what stands is still what was said when it arrived.
        await com.Instance.Update(item);

        Assert.AreEqual("title. body", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);

        await closing;

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.Items.Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarQueuedItemHasNoDismissReasonTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.MaxItems, 1);
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Queue);
        });

        var item = await com.Instance.Show("title");

        await com.Instance.Close(item);

        Assert.AreEqual(BitSnackBarDismissReason.Programmatic, item.DismissReason);

        await com.Instance.Show("other");

        // Waiting to arrive is not being gone: what took the item away last time is no longer what it is.
        await com.Instance.Show(item);

        Assert.AreEqual(1, com.Instance.PendingItems.Count);
        Assert.IsNull(item.DismissReason);
    }
    [TestMethod]
    public async Task BitSnackBarAnnouncingToOneRegionLeavesTheOtherAloneTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("polite one", "body", BitColor.Info);

        await com.Instance.Show("loud one", "body", BitColor.Error);

        // Each region keeps its own text and its own key, so the loud one arriving does not touch - and so cannot
        // make a screen reader repeat - what the polite one had already said.
        Assert.AreEqual("polite one. body", com.Find(".bit-snb-lvr[aria-live=\"polite\"]").TextContent);
        Assert.AreEqual("loud one. body", com.Find(".bit-snb-lvr[aria-live=\"assertive\"]").TextContent);
    }

    [TestMethod]
    public async Task BitSnackBarRootIsAProgrammaticFocusTargetTest()
    {
        var com = RenderComponent<BitSnackBar>();

        // The region is out of the Tab order but can still be focused by the Hotkey and by FocusAsync, which is
        // what puts the next Tab inside the notifications.
        Assert.AreEqual("-1", com.Find(".bit-snb").GetAttribute("tabindex"));

        await com.Instance.Show("title");

        Assert.IsFalse(com.Find(".bit-snb-itm").HasAttribute("tabindex"));
    }

    [TestMethod]
    public async Task BitSnackBarFocusAsyncDoesNotThrowTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.FocusAsync();
    }

    [TestMethod]
    public void BitSnackBarNoHotkeyIsRegisteredByDefaultTest()
    {
        RenderComponent<BitSnackBar>();

        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.SnackBars.registerHotkey"));
    }

    [TestMethod]
    public void BitSnackBarHotkeyIsRegisteredTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Hotkey, ["F8"]));

        var invocation = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.SnackBars.registerHotkey");

        Assert.AreEqual(com.Find(".bit-snb").Id, invocation.Arguments[0]);
        CollectionAssert.AreEqual(new[] { "F8" }, (string[])invocation.Arguments[1]!);
    }

    [TestMethod]
    public void BitSnackBarClearingTheHotkeyUnregistersItTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Hotkey, ["F8"]));

        com.Render(parameters => parameters.Add(p => p.Hotkey, (string[]?)null));

        Assert.IsTrue(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.SnackBars.unregisterHotkey"));
    }

    [TestMethod]
    public async Task BitSnackBarSwipeIsOffByDefaultTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title");

        // A snack bar that never asked for a swipe reaches the script not once, not even to unregister.
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier.StartsWith("BitBlazorUI.SnackBars.")));

        // The id the swipe script reads is on the item whether or not the swipe is registered, so turning the
        // feature on needs no re-render of what is already showing.
        Assert.IsTrue(com.Find(".bit-snb-itm").HasAttribute("data-bit-snb-id"));
    }

    [TestMethod]
    public void BitSnackBarSwipeIsRegisteredTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.SwipeToDismiss, true);
            parameters.Add(p => p.SwipeThreshold, 80);
        });

        var invocation = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.SnackBars.registerSwipe");

        Assert.AreEqual(com.Find(".bit-snb").Id, invocation.Arguments[0]);
        Assert.AreEqual(80, invocation.Arguments[1]);
    }

    [TestMethod]
    public void BitSnackBarTurningTheSwipeOffUnregistersItTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.SwipeToDismiss, true));

        com.Render(parameters => parameters.Add(p => p.SwipeToDismiss, false));

        Assert.IsTrue(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.SnackBars.unregisterSwipe"));
    }

    [TestMethod]
    public async Task BitSnackBarSwipeDismissesTheItemTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.SwipeToDismiss, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        await com.Instance._SwipeDismissed(item.Id.ToString());

        Assert.AreEqual(0, com.Instance.Items.Count);
        Assert.AreEqual(BitSnackBarDismissReason.Swipe, item.DismissReason);
    }

    [TestMethod]
    public async Task BitSnackBarSwipeLeavesPersistentItemsTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.SwipeToDismiss, true);
            parameters.Add(p => p.Persistent, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        // A persistent item carries no id for the script to pick up, and refuses the request even if one arrives.
        Assert.IsFalse(com.Find(".bit-snb-itm").HasAttribute("data-bit-snb-id"));

        await com.Instance._SwipeDismissed(item.Id.ToString());

        Assert.AreEqual(1, com.Instance.Items.Count);
        Assert.IsNull(item.DismissReason);
    }

    [TestMethod]
    public async Task BitSnackBarSwipeOfAnUnknownItemIsNoOpTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.SwipeToDismiss, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        await com.Instance._SwipeDismissed(Guid.NewGuid().ToString());
        await com.Instance._SwipeDismissed("not-a-guid");

        Assert.AreEqual(1, com.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitSnackBarHideDismissIsStillSwipeableTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.HideDismiss, true);
            parameters.Add(p => p.SwipeToDismiss, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        Assert.IsTrue(com.Find(".bit-snb-itm").HasAttribute("data-bit-snb-id"));

        await com.Instance._SwipeDismissed(item.Id.ToString());

        Assert.AreEqual(0, com.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitSnackBarDisposeUnregistersTheScriptTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.Hotkey, ["F8"]);
            parameters.Add(p => p.SwipeToDismiss, true);
        });

        await ((IAsyncDisposable)com.Instance).DisposeAsync();

        // One call lets go of the shortcut, the swipe listener and the remembered focus together.
        var invocation = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.SnackBars.dispose");
        Assert.AreEqual(com.Find(".bit-snb").Id, invocation.Arguments[0]);
    }

    [TestMethod]
    public async Task BitSnackBarDisposeWithoutScriptStateReachesTheScriptNotOnceTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await ((IAsyncDisposable)com.Instance).DisposeAsync();

        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.SnackBars.dispose"));
    }

    [TestMethod]
    public async Task BitSnackBarDismissReasonOfTheEscapeKeyOnTheDismissButtonTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var item = await com.Instance.Show("title");

        com.Find(".bit-snb-cbt").KeyDown("Escape");

        com.WaitForAssertion(() => Assert.AreEqual(BitSnackBarDismissReason.Escape, item.DismissReason));
        Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count);
    }

    [TestMethod]
    public async Task BitSnackBarPauseOnPageHiddenHoldsTheCountdownTest()
    {
        var visibility = new BitPageVisibility(new TestJsRuntime());
        Context.Services.AddSingleton(visibility);

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PauseOnPageHidden, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        await visibility._VisibilityChanged(true);

        await Task.Delay(600);

        // The countdown of a notification in a background tab is held rather than spent before it is looked at.
        Assert.AreEqual(1, com.Instance.Items.Count);
        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        await visibility._VisibilityChanged(false);

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.Items.Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarPauseOnWindowBlurHoldsTheCountdownTest()
    {
        var visibility = new BitPageVisibility(new TestJsRuntime());
        Context.Services.AddSingleton(visibility);

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PauseOnWindowBlur, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        await visibility._WindowFocusChanged(true);

        await Task.Delay(600);

        Assert.AreEqual(1, com.Instance.Items.Count);

        await visibility._WindowFocusChanged(false);

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.Items.Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarPauseOnWindowBlurWithoutTheServicesStillCountsDownTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PauseOnWindowBlur, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarTheWindowAndThePageHoldTheCountdownIndependentlyTest()
    {
        var visibility = new BitPageVisibility(new TestJsRuntime());
        Context.Services.AddSingleton(visibility);

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PauseOnPageHidden, true);
            parameters.Add(p => p.PauseOnWindowBlur, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        await visibility._VisibilityChanged(true);
        await visibility._WindowFocusChanged(true);

        // Letting go of one reason while the other still stands does not let the countdown go.
        await visibility._VisibilityChanged(false);

        await Task.Delay(600);

        Assert.AreEqual(1, com.Instance.Items.Count);

        await visibility._WindowFocusChanged(false);

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.Items.Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarTurningPauseOnPageHiddenOffLetsTheCountdownGoTest()
    {
        var visibility = new BitPageVisibility(new TestJsRuntime());
        Context.Services.AddSingleton(visibility);

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PauseOnPageHidden, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        await visibility._VisibilityChanged(true);

        await Task.Delay(400);

        Assert.AreEqual(1, com.Instance.Items.Count);

        // The next visibility event might never come, so turning the guard off has to let go of what it is holding.
        com.Render(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PauseOnPageHidden, false);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.Items.Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarPauseOnPageHiddenHoldsTheCountdownInAPageThatIsAlreadyHiddenTest()
    {
        var visibility = new BitPageVisibility(new PageStateJsRuntime("""{"hidden":true,"blurred":false}"""));
        Context.Services.AddSingleton(visibility);

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PauseOnPageHidden, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        await Task.Delay(600);

        // No visibilitychange is coming for a tab that was already in the background when the snack bar started.
        Assert.AreEqual(1, com.Instance.Items.Count);
        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        await visibility._VisibilityChanged(false);

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.Items.Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarPauseOnWindowBlurHoldsTheCountdownInAWindowThatIsAlreadyBlurredTest()
    {
        var visibility = new BitPageVisibility(new PageStateJsRuntime("""{"hidden":false,"blurred":true}"""));
        Context.Services.AddSingleton(visibility);

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PauseOnWindowBlur, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        await Task.Delay(600);

        Assert.AreEqual(1, com.Instance.Items.Count);

        await visibility._WindowFocusChanged(false);

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.Items.Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarPauseOnPageHiddenHoldsAnItemThatIsAlreadyCountingDownTest()
    {
        var visibility = new BitPageVisibility(new PageStateJsRuntime("""{"hidden":true,"blurred":false}"""));
        Context.Services.AddSingleton(visibility);

        // The countdown is long enough that the hold, not how fast the machine runs the test, decides what is seen.
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromSeconds(2));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        // A guard turned on later only subscribes then, while the item is already counting down.
        com.Render(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PauseOnPageHidden, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromSeconds(2));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        com.WaitForAssertion(() => Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau")));

        await visibility._VisibilityChanged(false);

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.Items.Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarIsHeldByARetriedPageVisibilityInitTest()
    {
        var js = new PageStateJsRuntime("""{"hidden":true,"blurred":false}""")
        {
            Failure = new JSException("BitBlazorUI.PageVisibility is not defined")
        };
        var visibility = new BitPageVisibility(js);
        Context.Services.AddSingleton(visibility);

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PauseOnPageHidden, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromSeconds(5));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        // The failed call settles as not held, so the countdown runs: only the first call is waited for.
        await com.Instance.Show("title");

        Assert.IsFalse(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        // The script has loaded by the time the utility asks again on its own, and the hidden page it then reads
        // reaches the snack bar as a change, without a render polling the page for it.
        js.Failure = null;

        com.WaitForAssertion(() => Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau")), TimeSpan.FromSeconds(4));

        Assert.AreEqual(2, js.InitCount);

        com.Render();

        Assert.AreEqual(2, js.InitCount);
    }

    [TestMethod]
    public async Task BitSnackBarCountsDownAsUsualWhenThePageVisibilityScriptFailsTest()
    {
        var visibility = new BitPageVisibility(new PageStateJsRuntime(new JSException("BitBlazorUI.PageVisibility is not defined")));
        Context.Services.AddSingleton(visibility);

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.PauseOnPageHidden, true);
            parameters.Add(p => p.PauseOnWindowBlur, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.Items.Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarLoadingItemTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show(new BitSnackBarItem { Title = "Uploading...", IsLoading = true });

        // The spinner stands in for the icon even on a host that shows none, and the item is marked busy.
        Assert.AreEqual(1, com.FindAll(".bit-snb-spn").Count);
        Assert.AreEqual(0, com.FindAll(".bit-snb-ico").Count);
        Assert.AreEqual("true", com.Find(".bit-snb-itm").GetAttribute("aria-busy"));

        // Work that is still running is not over, so the item sits out the countdown and draws no bar for it.
        Assert.AreEqual(0, com.FindAll(".bit-snb-prb").Count);

        await Task.Delay(500);

        Assert.AreEqual(1, com.Instance.Items.Count);

        // A loading item is still dismissible, unlike a persistent one.
        Assert.AreEqual(1, com.FindAll(".bit-snb-cbt").Count);

        item.IsLoading = false;
        item.Title = "Uploaded";
        item.Color = BitColor.Success;

        await com.Instance.Update(item);

        Assert.AreEqual(0, com.FindAll(".bit-snb-spn").Count);
        Assert.IsFalse(com.Find(".bit-snb-itm").HasAttribute("aria-busy"));
        Assert.AreEqual(1, com.FindAll(".bit-snb-prb").Count);

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.Items.Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitSnackBarLoadingItemReplacesTheIconTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.ShowIcon, true));

        var item = await com.Instance.Show(new BitSnackBarItem { Title = "Syncing", IsLoading = true });

        Assert.AreEqual(1, com.FindAll(".bit-snb-spn").Count);
        Assert.AreEqual(0, com.FindAll(".bit-snb-ico").Count);
        Assert.AreEqual("true", com.Find(".bit-snb-ict").GetAttribute("aria-hidden"));

        item.IsLoading = false;

        await com.Instance.Update(item);

        Assert.AreEqual(0, com.FindAll(".bit-snb-spn").Count);
        Assert.AreEqual(1, com.FindAll(".bit-snb-ico").Count);
    }

    [TestMethod]
    public async Task BitSnackBarTrackTurnsTheLoadingItemIntoTheSuccessTest()
    {
        var com = RenderComponent<BitSnackBar>();

        var source = new TaskCompletionSource<int>();

        var tracking = com.InvokeAsync(() => com.Instance.Track(source.Task, "Saving...", n => $"Saved {n} rows", ex => "Save failed", "orders.csv"));

        com.WaitForAssertion(() => Assert.AreEqual(1, com.FindAll(".bit-snb-spn").Count));

        var item = com.Instance.Items[0];
        Assert.IsTrue(item.IsLoading);
        Assert.AreEqual("Saving...", item.Title);
        Assert.AreEqual("orders.csv", item.Body);

        source.SetResult(3);

        Assert.AreEqual(3, await tracking);

        // The same item carries the outcome, so the notification changes in place rather than being replaced.
        Assert.AreEqual(1, com.Instance.Items.Count);
        Assert.AreSame(item, com.Instance.Items[0]);
        Assert.IsFalse(item.IsLoading);
        Assert.AreEqual("Saved 3 rows", item.Title);
        Assert.AreEqual(BitColor.Success, item.Color);
        Assert.AreEqual("orders.csv", item.Body);
        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-spn").Count));
    }

    [TestMethod]
    public async Task BitSnackBarTrackReportsAndRethrowsTheFailureTest()
    {
        var com = RenderComponent<BitSnackBar>();

        var source = new TaskCompletionSource();

        var tracking = com.InvokeAsync(() => com.Instance.Track(source.Task, "Saving...", "Saved", ex => $"Failed: {ex.Message}"));

        com.WaitForAssertion(() => Assert.AreEqual(1, com.Instance.Items.Count));

        source.SetException(new InvalidOperationException("disk full"));

        // The caller still sees the failure: reporting it on screen is not handling it.
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => tracking);

        var item = com.Instance.Items[0];
        Assert.AreEqual("Failed: disk full", item.Title);
        Assert.AreEqual(BitColor.Error, item.Color);
        Assert.IsFalse(item.IsLoading);
    }

    [TestMethod]
    public async Task BitSnackBarTrackClosesTheItemOfACanceledTaskTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var source = new TaskCompletionSource();

        var tracking = com.InvokeAsync(() => com.Instance.Track(source.Task, "Saving...", "Saved", ex => "Save failed"));

        com.WaitForAssertion(() => Assert.AreEqual(1, com.Instance.Items.Count));

        source.SetCanceled();

        await Assert.ThrowsAsync<OperationCanceledException>(() => tracking);

        Assert.AreEqual(0, com.Instance.Items.Count);
    }

    [TestMethod]
    public async Task BitSnackBarTrackShowsTheOutcomeOfADismissedLoadingItemAfreshTest()
    {
        var dismissed = new List<BitSnackBarItem>();

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.OnDismiss, (BitSnackBarItem i) => dismissed.Add(i));
        });

        var source = new TaskCompletionSource();

        var tracking = com.InvokeAsync(() => com.Instance.Track(source.Task, "Saving...", "Saved", ex => "Save failed"));

        com.WaitForAssertion(() => Assert.AreEqual(1, com.Instance.Items.Count));

        com.Find(".bit-snb-cbt").Click();

        Assert.AreEqual(0, com.Instance.Items.Count);

        source.SetResult();

        await tracking;

        // The loading item keeps the reason it left with, and the outcome arrives as news of its own.
        Assert.AreEqual(1, com.Instance.Items.Count);
        Assert.AreNotSame(dismissed[0], com.Instance.Items[0]);
        Assert.AreEqual(BitSnackBarDismissReason.DismissButton, dismissed[0].DismissReason);
        Assert.AreEqual("Saved", com.Instance.Items[0].Title);
        Assert.AreEqual(BitColor.Success, com.Instance.Items[0].Color);
    }

    [TestMethod]
    public async Task BitSnackBarTrackKeepsItsOwnItemUnderPreventDuplicatesTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.PreventDuplicates, true));

        var first = new TaskCompletionSource();
        var second = new TaskCompletionSource();

        var firstTracking = com.InvokeAsync(() => com.Instance.Track(first.Task, "Exporting...", "Exported", ex => "Export failed"));
        var secondTracking = com.InvokeAsync(() => com.Instance.Track(second.Task, "Exporting...", "Exported", ex => "Export failed"));

        // Two runs of the same work are two notifications, each settled by its own outcome.
        com.WaitForAssertion(() => Assert.AreEqual(2, com.Instance.Items.Count));

        first.SetResult();
        await firstTracking;

        Assert.AreEqual("Exported", com.Instance.Items[0].Title);
        Assert.IsTrue(com.Instance.Items[1].IsLoading);

        second.SetException(new InvalidOperationException());
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => secondTracking);

        Assert.AreEqual("Exported", com.Instance.Items[0].Title);
        Assert.AreEqual(BitColor.Success, com.Instance.Items[0].Color);
        Assert.AreEqual("Export failed", com.Instance.Items[1].Title);
        Assert.AreEqual(BitColor.Error, com.Instance.Items[1].Color);
    }

    [TestMethod]
    public async Task BitSnackBarTrackLoadingItemTakesNoDuplicateTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.PreventDuplicates, true));

        var source = new TaskCompletionSource();

        var tracking = com.InvokeAsync(() => com.Instance.Track(source.Task, "Exporting...", "Exported", ex => "Export failed"));

        com.WaitForAssertion(() => Assert.AreEqual(1, com.Instance.Items.Count));

        // An unrelated notification with the same text is not handed the loading item, which Track still owns.
        var other = await com.Instance.Show(new BitSnackBarItem { Title = "Exporting...", Color = BitColor.Info });

        Assert.AreEqual(2, com.Instance.Items.Count);
        Assert.AreNotSame(com.Instance.Items[0], other);
        Assert.AreEqual(0, com.Instance.Items[0].DuplicateCount);

        source.SetResult();
        await tracking;
    }

    [TestMethod]
    public async Task BitSnackBarTrackSettlesWhenTheErrorTitleThrowsTest()
    {
        var com = RenderComponent<BitSnackBar>();

        var source = new TaskCompletionSource();

        var tracking = com.InvokeAsync(() => com.Instance.Track(source.Task, "Saving...", "Saved", ex => $"Failed: {ex.InnerException!.Message}"));

        com.WaitForAssertion(() => Assert.AreEqual(1, com.Instance.Items.Count));

        source.SetException(new InvalidOperationException("disk full"));

        // The caller gets the failure of the task, not the one of its own title callback.
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => tracking);

        var item = com.Instance.Items[0];
        Assert.IsFalse(item.IsLoading);
        Assert.AreEqual("disk full", item.Title);
        Assert.AreEqual(BitColor.Error, item.Color);
    }

    [TestMethod]
    public async Task BitSnackBarTrackSettlesWhenTheSuccessTitleThrowsTest()
    {
        var com = RenderComponent<BitSnackBar>();

        var source = new TaskCompletionSource<string?>();

        var tracking = com.InvokeAsync(() => com.Instance.Track(source.Task, "Saving...", s => $"Saved {s!.Length} rows", ex => "Save failed"));

        com.WaitForAssertion(() => Assert.AreEqual(1, com.Instance.Items.Count));

        source.SetResult(null);

        Assert.IsNull(await tracking);

        var item = com.Instance.Items[0];
        Assert.IsFalse(item.IsLoading);
        Assert.AreEqual("Saving...", item.Title);
        Assert.AreEqual(BitColor.Success, item.Color);
    }

    [TestMethod]
    public async Task BitSnackBarPointerHoverPausesAndTouchReleasesTheCountdownTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.AutoDismiss, true);
            parameters.Add(p => p.AutoDismissTime, TimeSpan.FromMilliseconds(300));
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        // A touch pointer enters on the press and leaves as soon as the finger is lifted, so a tap holds the
        // countdown only for as long as the finger is down.
        com.Find(".bit-snb-itm").PointerEnter(new Microsoft.AspNetCore.Components.Web.PointerEventArgs { PointerType = "touch" });

        Assert.IsTrue(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        com.Find(".bit-snb-itm").PointerLeave(new Microsoft.AspNetCore.Components.Web.PointerEventArgs { PointerType = "touch" });

        Assert.IsFalse(com.Find(".bit-snb-itm").ClassList.Contains("bit-snb-pau"));

        com.WaitForAssertion(() => Assert.AreEqual(0, com.FindAll(".bit-snb-itm").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod,
         DataRow(new[] { "F8" }, "Notifications (F8)"),
         DataRow(new[] { "KeyT", "altKey" }, "Notifications (Alt+T)"),
         DataRow(new[] { "shiftKey", "Digit1", "ctrlKey" }, "Notifications (Ctrl+Shift+1)")
    ]
    public void BitSnackBarDefaultAriaLabelNamesTheHotkeyTest(string[] hotkey, string label)
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Hotkey, hotkey));

        Assert.AreEqual(label, com.Find(".bit-snb").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitSnackBarAriaLabelWinsOverTheHotkeyLabelTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.Hotkey, ["F8"]);
            parameters.Add(p => p.AriaLabel, "Alerts");
        });

        Assert.AreEqual("Alerts", com.Find(".bit-snb").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitSnackBarDefaultAriaLabelWithoutAHotkeyTest()
    {
        var com = RenderComponent<BitSnackBar>();

        Assert.AreEqual("Notifications", com.Find(".bit-snb").GetAttribute("aria-label"));
    }

    [TestMethod]
    public async Task BitSnackBarItemIsNamedByItsTitleAndDescribedByItsBodyTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title", "body");

        var item = com.Find(".bit-snb-itm");

        Assert.AreEqual(com.Find(".bit-snb-ttl").Id, item.GetAttribute("aria-labelledby"));
        Assert.AreEqual(com.Find(".bit-snb-bdy").Id, item.GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public async Task BitSnackBarItemWithoutABodyIsNotDescribedTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.Show("title", "");

        Assert.IsFalse(com.Find(".bit-snb-itm").HasAttribute("aria-describedby"));
    }

    [TestMethod]
    public async Task BitSnackBarTemplatedItemPointsAtNothingTest()
    {
        RenderFragment<BitSnackBarItem> template = item => builder => builder.AddContent(0, item.Title);

        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.Template, template));

        await com.Instance.Show("title", "body");

        var element = com.Find(".bit-snb-itm");

        Assert.IsFalse(element.HasAttribute("aria-labelledby"));
        Assert.IsFalse(element.HasAttribute("aria-describedby"));
    }

    [TestMethod]
    public async Task BitSnackBarFocusAsyncGoesThroughTheScriptTest()
    {
        var com = RenderComponent<BitSnackBar>();

        await com.Instance.FocusAsync();

        var invocation = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.SnackBars.focus");
        Assert.AreEqual(com.Find(".bit-snb").Id, invocation.Arguments[0]);
    }

    [TestMethod]
    public async Task BitSnackBarClosingTheLastFocusedItemHandsTheFocusBackTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var item = await com.Instance.Show("title");

        // An action inside the item that closes it is the usual way this happens.
        com.Find(".bit-snb-itm").FocusIn();

        await com.Instance.Close(item);

        var invocation = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.SnackBars.restoreFocus");
        Assert.AreEqual(com.Find(".bit-snb").Id, invocation.Arguments[0]);
    }

    [TestMethod]
    public async Task BitSnackBarClosingAFocusedItemFocusesTheNextOneTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var first = await com.Instance.Show("first");
        await com.Instance.Show("second");

        com.FindAll(".bit-snb-itm")[0].FocusIn();

        await com.Instance.Close(first);

        // The item that is left takes the focus, so nothing goes back yet. It is handed over through the script,
        // which only moves a focus that is still the host's to move.
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.SnackBars.restoreFocus"));

        var invocation = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.SnackBars.passFocus");
        Assert.AreEqual(com.Find(".bit-snb").Id, invocation.Arguments[0]);
    }

    [TestMethod]
    public async Task BitSnackBarClosingAnItemFocusedByThePointerLeavesTheFocusAloneTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var first = await com.Instance.Show("first");
        await com.Instance.Show("second");

        // A click on an action inside the item: the pointer goes down, then the focus arrives.
        com.FindAll(".bit-snb-itm")[0].PointerDown();
        com.FindAll(".bit-snb-itm")[0].FocusIn();

        await com.Instance.Close(first);

        // A focus moved onto the other item would hold its countdown back for someone who is not using the keyboard.
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public async Task BitSnackBarClickedDismissButtonLeavesTheFocusAloneTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        await com.Instance.Show("first");
        await com.Instance.Show("second");

        com.FindAll(".bit-snb-itm")[0].PointerDown();
        com.FindAll(".bit-snb-cbt")[0].Click();

        Assert.AreEqual(1, com.Instance.Items.Count);
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public async Task BitSnackBarKeyboardAfterThePointerHandsTheFocusOnTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        await com.Instance.Show("first");
        await com.Instance.Show("second");

        com.FindAll(".bit-snb-itm")[0].PointerDown();
        com.FindAll(".bit-snb-itm")[0].FocusIn();

        // The key that comes after the click is what the user is working with now.
        com.FindAll(".bit-snb-itm")[0].KeyDown("Escape");

        Assert.AreEqual(1, com.Instance.Items.Count);
        Assert.IsTrue(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.SnackBars.passFocus"));
    }

    [TestMethod]
    public async Task BitSnackBarAFailedFocusHandOffStillReportsTheDismissalTest()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.SnackBars.restoreFocus", _ => true).SetException(new JSException("not loaded"));

        var dismissed = new List<BitSnackBarItem>();

        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.TransitionDuration, 0);
            parameters.Add(p => p.MaxItems, 1);
            parameters.Add(p => p.OverflowBehavior, BitSnackBarOverflowBehavior.Queue);
            parameters.Add(p => p.OnDismiss, (BitSnackBarItem i) => dismissed.Add(i));
        });

        var item = await com.Instance.Show("first");
        await com.Instance.Show("second");

        com.Find(".bit-snb-itm").FocusIn();

        await com.Instance.Close(item);

        // The script failing to move the focus keeps neither the callback nor the queue from running.
        Assert.AreSame(item, dismissed.Single());
        Assert.AreEqual("second", com.Instance.Items.Single().Title);
    }

    [TestMethod]
    public async Task BitSnackBarFocusAsyncFallsBackToTheElementWithoutTheScriptTest()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.SnackBars.focus", _ => true).SetException(new JSException("not loaded"));

        var com = RenderComponent<BitSnackBar>();

        await com.Instance.FocusAsync();

        Assert.IsTrue(Context.JSInterop.Invocations.Any(i => i.Identifier.Contains("domWrapper.focus", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task BitSnackBarFocusAsyncBeforeTheFirstRenderIsANoOpTest()
    {
        // A page that asks for the focus from OnInitializedAsync, before anything is rendered (or during a
        // prerender), gets nothing rather than an exception.
        await new BitSnackBar().FocusAsync();
    }

    [TestMethod]
    public async Task BitSnackBarClosingAnUnfocusedItemLeavesTheFocusAloneTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        var item = await com.Instance.Show("title");

        await com.Instance.Close(item);

        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public async Task BitSnackBarFocusLeavingTheItemIsTrackedWithoutPauseOnHoverTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.PauseOnHover, false);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        com.Find(".bit-snb-itm").FocusIn();
        com.Find(".bit-snb-itm").FocusOut();

        await com.Instance.Close(item);

        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.SnackBars.restoreFocus"));
    }

    [TestMethod]
    public async Task BitSnackBarFocusedItemHandsTheFocusBackWithoutPauseOnHoverTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.PauseOnHover, false);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        var item = await com.Instance.Show("title");

        com.Find(".bit-snb-itm").FocusIn();

        await com.Instance.Close(item);

        Assert.IsTrue(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.SnackBars.restoreFocus"));
    }

    [TestMethod]
    public async Task BitSnackBarClearHandsTheFocusBackOnceTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters => parameters.Add(p => p.TransitionDuration, 0));

        await com.Instance.Show("first");
        await com.Instance.Show("second");
        await com.Instance.Show("third");

        com.FindAll(".bit-snb-itm")[0].FocusIn();

        await com.Instance.Clear();

        // Every item is leaving, so none of them is handed the focus on the way.
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.SnackBars.restoreFocus"));
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public async Task BitSnackBarClearOnNavigationLeavesTheFocusToTheNewPageTest()
    {
        var com = RenderComponent<BitSnackBar>(parameters =>
        {
            parameters.Add(p => p.ClearOnNavigation, true);
            parameters.Add(p => p.TransitionDuration, 0);
        });

        await com.Instance.Show("title");

        com.Find(".bit-snb-itm").FocusIn();

        Services.GetRequiredService<NavigationManager>().NavigateTo("/somewhere-else");

        com.WaitForAssertion(() => Assert.AreEqual(0, com.Instance.Items.Count), TimeSpan.FromSeconds(5));

        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.SnackBars.restoreFocus"));
    }

    [TestMethod]
    public void BitSnackBarShouldKeepASplattedAriaLabel()
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitSnackBar>(0);
            builder.AddAttribute(1, "aria-label", "Main");
            builder.CloseComponent();
        });

        var root = component.Find(".bit-snb");

        Assert.AreEqual("Main", root.GetAttribute("aria-label"));
    }
}
