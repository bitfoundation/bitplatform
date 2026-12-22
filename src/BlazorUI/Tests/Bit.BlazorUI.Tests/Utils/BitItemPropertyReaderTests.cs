using System;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// How the item-based components read an app's item type by the name a NameSelectors pair holds: through a typed getter
/// the pair makes once for the item's type where the property is of the pair's type, and through ObjectExtensions'
/// cached reflection - which converts a property of another type - otherwise (F4 of docs/plans/Performance/01-foundation.md).
/// Both are internal, so they are reached through reflection.
/// </summary>
[TestClass]
public class BitItemPropertyReaderTests
{
    private static readonly Type ObjectExtensions = typeof(BitButton).Assembly.GetType("Bit.BlazorUI.ObjectExtensions", throwOnError: true)!;

    public class Item
    {
        public string? Text { get; set; }
        public string? Url { get; set; }
        public bool IsEnabled { get; set; }
        public int Count { get; set; }
        public object? Data { get; set; }
        public string? IconName { get; set; }
        public string Computed => $"{Text}!";
        public static string Shared { get; set; } = "shared";
    }

    public class HidingItem : Item
    {
        public new string? Text { get; set; }
    }

    public class SubItem : Item
    {
        public string? Extra { get; set; }
    }

    public struct StructItem
    {
        public string? Text { get; set; }
    }

    public sealed class Wrapped(string value)
    {
        public string Value { get; } = value;

        public static implicit operator Wrapped(string value) => new(value);
    }

    public class WrappedItem
    {
        public string? Name { get; set; }
    }

    [TestMethod]
    public void APairShouldReadAPropertyOfItsOwnTypeThroughATypedGetter()
    {
        var text = new BitNameSelectorPair<Item, string?>(nameof(Item.Text));
        var enabled = new BitNameSelectorPair<Item, bool>(nameof(Item.IsEnabled));
        var data = new BitNameSelectorPair<Item, object?>(nameof(Item.Data));
        var payload = new object();
        var item = new Item { Text = "a", IsEnabled = true, Data = payload };

        Assert.AreEqual("a", Get(text, item));
        Assert.IsTrue(Get(enabled, item));
        Assert.AreSame(payload, Get(data, item));

        Assert.IsTrue(HasTypedGetter(text));
        Assert.IsTrue(HasTypedGetter(enabled));
        Assert.IsTrue(HasTypedGetter(data));
    }

    [TestMethod]
    public void APairShouldReturnTheDefaultForANullValueAMissingPropertyOrANullItem()
    {
        var text = new BitNameSelectorPair<Item, string?>(nameof(Item.Text));
        var missing = new BitNameSelectorPair<Item, string?>("Nope");

        Assert.AreEqual("fallback", Get(text, new Item(), "fallback"));
        Assert.IsNull(Get(text, new Item()));
        Assert.AreEqual("fallback", Get(missing, new Item { Text = "a" }, "fallback"));
        Assert.AreEqual("fallback", Get(text, null, "fallback"));
        Assert.IsFalse(HasTypedGetter(missing));
    }

    [TestMethod]
    public void APairShouldConvertAPropertyOfAnotherTypeAsTheReflectiveReadDoes()
    {
        var count = new BitNameSelectorPair<Item, string?>(nameof(Item.Count));
        var enabled = new BitNameSelectorPair<Item, bool?>(nameof(Item.IsEnabled));
        var icon = new BitNameSelectorPair<Item, BitIconInfo?>(nameof(Item.IconName));
        var countAsLong = new BitNameSelectorPair<Item, long>(nameof(Item.Count));
        var item = new Item { Count = 5, IsEnabled = true, IconName = "Add" };

        Assert.AreEqual("5", Get(count, item));
        Assert.IsTrue(Get(enabled, item));
        Assert.AreEqual("Add", Get(icon, item)?.Name);
        Assert.AreEqual(5L, Get(countAsLong, item));

        Assert.IsFalse(HasTypedGetter(count));
        Assert.IsFalse(HasTypedGetter(enabled));
        Assert.IsFalse(HasTypedGetter(icon));
        Assert.IsFalse(HasTypedGetter(countAsLong));
    }

    [TestMethod]
    public void APairShouldReadEachTypeOfItemByItsOwnProperty()
    {
        // A subclass hiding the property with one of its own: reflection reads the hiding one, and so must the pair after
        // a getter was made for the base type.
        var text = new BitNameSelectorPair<Item, string?>(nameof(Item.Text));
        var plain = new Item { Text = "base" };
        var hiding = new HidingItem { Text = "hidden" };
        ((Item)hiding).Text = "base of hiding";
        var sub = new SubItem { Text = "sub" };

        for (var i = 0; i < 3; i++)
        {
            Assert.AreEqual("base", Get(text, plain));
            Assert.AreEqual("hidden", Get(text, (Item)hiding));
            Assert.AreEqual("sub", Get(text, (Item)sub));
            Assert.AreEqual(Read<string>(hiding, nameof(Item.Text)), Get(text, (Item)hiding));
        }
    }

    [TestMethod]
    public void APairShouldFollowANameChangedAfterItsFirstRead()
    {
        var pair = new BitNameSelectorPair<Item, string?>(nameof(Item.Text));
        var item = new Item { Text = "text", Url = "/url" };

        Assert.AreEqual("text", Get(pair, item));

        pair.Name = nameof(Item.Url);
        Assert.AreEqual("/url", Get(pair, item));

        pair.Name = "Nope";
        Assert.IsNull(Get(pair, item));
    }

    [TestMethod]
    public void APairShouldReadAStructItemAReadOnlyPropertyAndAStaticOne()
    {
        Assert.AreEqual("s", Get(new BitNameSelectorPair<StructItem, string?>(nameof(StructItem.Text)), new StructItem { Text = "s" }));
        Assert.AreEqual("a!", Get(new BitNameSelectorPair<Item, string?>(nameof(Item.Computed)), new Item { Text = "a" }));
        Assert.AreEqual(Item.Shared, Get(new BitNameSelectorPair<Item, string?>(nameof(Item.Shared)), new Item()));
    }

    [TestMethod]
    public void TheReflectiveReadShouldConvertThroughAnImplicitOperatorEveryTime()
    {
        var item = new WrappedItem { Name = "w" };

        for (var i = 0; i < 3; i++)
        {
            Assert.AreEqual("w", Read<Wrapped>(item, nameof(WrappedItem.Name))?.Value);
        }

        Assert.IsNull(Read<Wrapped>(new WrappedItem(), nameof(WrappedItem.Name)));
    }

    [TestMethod]
    public void TheWriteShouldSetAWritablePropertyAndLeaveTheRestAlone()
    {
        var item = new Item { Text = "a" };

        Invoke("SetValueToProperty", item, nameof(Item.Url), "/b");
        Invoke("SetValueToProperty", item, nameof(Item.Computed), "x");
        Invoke("SetValueToProperty", item, "Nope", "x");
        Invoke("SetValueToProperty", null, nameof(Item.Url), "x");

        Assert.AreEqual("/b", item.Url);
        Assert.AreEqual("a!", item.Computed);
    }

    [TestMethod]
    public void HasPropertyShouldTellAMissingPropertyFromOneHoldingTheDefault()
    {
        Assert.IsTrue((bool)Invoke("HasProperty", new Item(), nameof(Item.Text))!);
        Assert.IsFalse((bool)Invoke("HasProperty", new Item(), "Nope")!);
        Assert.IsFalse((bool)Invoke("HasProperty", null, nameof(Item.Text))!);
    }

    private static TProp? Get<TItem, TProp>(BitNameSelectorPair<TItem, TProp> pair, TItem? item, TProp? defaultValue = default) =>
        (TProp?)typeof(BitNameSelectorPair<TItem, TProp>).GetMethod("GetValue", BindingFlags.Instance | BindingFlags.NonPublic)!
                                                         .Invoke(pair, [item, defaultValue]);

    // Whether the last read went through a typed getter rather than the reflective read.
    private static bool HasTypedGetter<TItem, TProp>(BitNameSelectorPair<TItem, TProp> pair)
    {
        var getter = typeof(BitNameSelectorPair<TItem, TProp>).GetField("_getter", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(pair);
        Assert.IsNotNull(getter, "The pair has not been read yet.");

        return getter.GetType().GetProperty("Read")!.GetValue(getter) is not null;
    }

    private static T? Read<T>(object? item, string name, T? defaultValue = default) =>
        (T?)ObjectExtensions.GetMethod("GetValueFromProperty", BindingFlags.Static | BindingFlags.NonPublic)!
                            .MakeGenericMethod(typeof(T))
                            .Invoke(null, [item, name, defaultValue]);

    private static object? Invoke(string method, params object?[] args) =>
        ObjectExtensions.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, args);
}
