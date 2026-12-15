using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// Pins what the class and style builders every component renders its root with put together: the parts in the order they
/// were registered, those without a value left out, joined by the builder's separator, and nothing at all for no part.
/// </summary>
[TestClass]
public class ElementAttributeBuilderTests
{
    [TestMethod]
    public void ABuilderWithNoPartWithAValue_ShouldBuildNull()
    {
        var builder = new ElementClassBuilder();

        Assert.IsNull(builder.Value);

        builder.Register(() => null).Register(() => string.Empty).Register(() => "   ");
        builder.Reset();

        Assert.IsNull(builder.Value);
    }

    [TestMethod]
    public void AClassBuilder_ShouldJoinThePartsWithASpace_InTheOrderTheyWereRegistered()
    {
        var builder = new ElementClassBuilder();

        builder.Register(() => "bit-a").Register(() => null).Register(() => "bit-b").Register(() => " ").Register(() => "bit-c");

        Assert.AreEqual("bit-a bit-b bit-c", builder.Value);
    }

    [TestMethod]
    public void AStyleBuilder_ShouldJoinThePartsWithASemicolon()
    {
        var builder = new ElementStyleBuilder();

        builder.Register(() => "color:red").Register(() => string.Empty).Register(() => "width:1px");

        Assert.AreEqual("color:red;width:1px", builder.Value);
    }

    [TestMethod]
    public void ASinglePart_ShouldBeTheValueAsItIs()
    {
        var builder = new ElementClassBuilder();
        const string part = "bit-only";

        builder.Register(() => null).Register(() => part);

        Assert.AreSame(part, builder.Value);
    }

    [TestMethod]
    public void WhatAnActionedRegistrarPushes_ShouldComeFirst_AndWhatItReturns_Last()
    {
        var builder = new ElementStyleBuilder();

        builder.Register(() => "b:1");
        builder.Register(push =>
        {
            push("a:1");
            push(null);
            push("a:2");
            return "c:1";
        });
        builder.Register(() => "b:2");

        Assert.AreEqual("a:1;a:2;b:1;b:2;c:1", builder.Value);
    }

    [TestMethod]
    public void ThePushesOfEveryActionedRegistrar_ShouldComeFirst_AndTheirReturnsLast_InTheOrderTheyWereRegistered()
    {
        var builder = new ElementStyleBuilder();

        builder.Register(() => "b:1");
        builder.Register(push =>
        {
            push("a:1");
            return "c:1";
        });
        builder.Register(() => "b:2");
        builder.Register(push =>
        {
            push("a:2");
            return "c:2";
        });
        builder.Register(() => "b:3");

        Assert.AreEqual("a:1;a:2;b:1;b:2;b:3;c:1;c:2", builder.Value);
    }

    [TestMethod]
    public void ABuildStartedByARegistrar_ShouldNotMixItsPartsWithTheOuterOne()
    {
        var inner = new ElementStyleBuilder();
        inner.Register(() => "color:red").Register(() => "width:1px");

        var outer = new ElementClassBuilder();
        outer.Register(() => "bit-a").Register(() => inner.Value is null ? null : "bit-b").Register(() => "bit-c");

        Assert.AreEqual("bit-a bit-b bit-c", outer.Value);
        Assert.AreEqual("color:red;width:1px", inner.Value);
    }

    [TestMethod]
    public void ABuilder_ShouldBuildCorrectlyAfterARegistrarThrew()
    {
        var builder = new ElementClassBuilder();
        var fail = true;

        builder.Register(() => "bit-a").Register(() => fail ? throw new InvalidOperationException() : "bit-b");

        Assert.ThrowsExactly<InvalidOperationException>(() => builder.Value);

        fail = false;

        Assert.AreEqual("bit-a bit-b", builder.Value);
        Assert.AreEqual("bit-x bit-y", new ElementClassBuilder().Register(() => "bit-x").Register(() => "bit-y").Value);
    }

    [TestMethod]
    public void TheValue_ShouldBeBuiltAgainOnlyAfterAReset()
    {
        var builder = new ElementClassBuilder();
        var calls = 0;
        var parts = new Queue<string>(["bit-first", "bit-second"]);

        builder.Register(() =>
        {
            calls++;
            return parts.Peek();
        });

        Assert.AreEqual("bit-first", builder.Value);
        Assert.AreEqual("bit-first", builder.Value);
        Assert.AreEqual(1, calls);

        parts.Dequeue();

        Assert.AreEqual("bit-first", builder.Value);

        builder.Reset();

        Assert.AreEqual("bit-second", builder.Value);
        Assert.AreEqual(2, calls);
    }
}
