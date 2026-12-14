using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

[TestClass]
public sealed class BitShortIdTests
{
    [TestMethod]
    public void BitShortIdShouldStartWithALetter()
    {
        // The ids are rendered as DOM ids and read back by CSS selectors as well as by aria-* references,
        // and a selector cannot start with a digit without being escaped.
        for (var i = 0; i < 10_000; i++)
        {
            var id = BitShortId.NewId();

            Assert.IsTrue(id.Length > 0);
            Assert.IsTrue(char.IsAsciiLetterLower(id[0]), $"'{id}' does not start with a letter.");
        }
    }

    [TestMethod]
    public void BitShortIdShouldOnlyUseLowercaseLettersAndDigits()
    {
        for (var i = 0; i < 10_000; i++)
        {
            var id = BitShortId.NewId();

            Assert.IsTrue(id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c)), $"'{id}' is not alphanumeric.");
        }
    }

    [TestMethod]
    public void BitShortIdShouldBeAtMostTenCharactersLong()
    {
        // A letter and nine base-36 digits carry the 51 bits of the value; every component renders one, and the ids
        // derived from it, into the markup.
        var longest = 0;

        for (var i = 0; i < 100_000; i++)
        {
            longest = Math.Max(longest, BitShortId.NewId().Length);
        }

        // Never longer than ten, and most values need every digit: a mix that left the high bits empty would show as
        // ids that are all shorter.
        Assert.AreEqual(10, longest);
    }

    [TestMethod]
    public void BitShortIdShouldNotRepeatItself()
    {
        var ids = new HashSet<string>();

        for (var i = 0; i < 10_000; i++)
        {
            ids.Add(BitShortId.NewId());
        }

        // A count follows the prefix of the process, so no id of a process ever comes twice.
        Assert.HasCount(10_000, ids);
    }

    [TestMethod]
    public void BitShortIdShouldNotRepeatItselfAcrossThreads()
    {
        // Blazor Server creates the components of every circuit of a process on threads of their own.
        var ids = new ConcurrentBag<string>();

        Parallel.For(0, 8, _ =>
        {
            for (var i = 0; i < 5_000; i++)
            {
                ids.Add(BitShortId.NewId());
            }
        });

        Assert.HasCount(40_000, ids.Distinct().ToArray());
    }

    [TestMethod]
    public void AComponentsUniqueIdShouldStayTheSame()
    {
        var text = new BitText();

        var id = text.UniqueId;

        Assert.IsTrue(char.IsAsciiLetterLower(id[0]));
        Assert.AreSame(id, text.UniqueId);
        Assert.AreNotEqual(id, new BitText().UniqueId);
    }

    [TestMethod]
    [DataRow(0, "a")]
    [DataRow(1, "b")]
    [DataRow(25, "z")]
    [DataRow(26, "0")]
    [DataRow(35, "9")]
    [DataRow(36, "ba")]
    [DataRow(71, "b9")]
    [DataRow(1295, "99")]
    public void BitShortIdShouldRenderTheValueInBase36(int value, string expected)
    {
        Assert.AreEqual(expected, BitShortId.ToString(value));
    }
}
