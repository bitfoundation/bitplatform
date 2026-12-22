using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// The attribute values of the enums the components write into their markup (F5.3 of
/// docs/plans/Performance/01-foundation.md), read off tables instead of the members' lowered names: every member keeps
/// the value its lowered name gave it.
/// </summary>
[TestClass]
public sealed class BitHtmlEnumValuesTests
{
    [TestMethod]
    public void EveryMemberShouldKeepTheValueOfItsLoweredName()
    {
        AssertTable<BitInputMode>(m => ((BitInputMode?)m).ToHtmlValue());
        AssertTable<BitEnterKeyHint>(h => ((BitEnterKeyHint?)h).ToHtmlValue());
        AssertTable<BitImageLoading>(l => ((BitImageLoading?)l).ToHtmlValue());
        AssertTable<BitImageDecoding>(d => ((BitImageDecoding?)d).ToHtmlValue());
        AssertTable<BitImageFetchPriority>(p => ((BitImageFetchPriority?)p).ToHtmlValue());
    }

    [TestMethod]
    public void NoValueShouldWriteNoAttribute()
    {
        Assert.IsNull(((BitInputMode?)null).ToHtmlValue());
        Assert.IsNull(((BitEnterKeyHint?)null).ToHtmlValue());
        Assert.IsNull(((BitImageLoading?)null).ToHtmlValue());
        Assert.IsNull(((BitImageDecoding?)null).ToHtmlValue());
        Assert.IsNull(((BitImageFetchPriority?)null).ToHtmlValue());
    }

    [TestMethod]
    public void AValueOutsideTheEnumShouldKeepItsLoweredName()
    {
        Assert.AreEqual("42", ((BitInputMode?)42).ToHtmlValue());
        Assert.AreEqual("42", ((BitImageFetchPriority?)42).ToHtmlValue());
    }

    [TestMethod]
    public void NoMarkupShouldLowerTheNameOfAValueOnEveryRender()
    {
        // An attribute of a bool is written as the literal "true" or "false", and of an enum through a table: the name
        // the runtime hands back is lowered into a new string each time, under the current culture where ToLower is
        // called without one.
        var offenders = new[] { "Bit.BlazorUI", "Bit.BlazorUI.Extras", "Bit.BlazorUI.AI" }
            .Select(package => SourceFiles.GetDirectory(SourceFiles.GetProjectFolder(package)))
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.razor", SearchOption.AllDirectories))
            .Where(path => Regex.IsMatch(File.ReadAllText(path), @"""[^""\r\n]*@[^""\r\n]*\.ToString\(\)\.ToLower"))
            .ToList();

        Assert.AreEqual(0, offenders.Count, string.Join(Environment.NewLine, offenders));
    }

    private static void AssertTable<TEnum>(Func<TEnum, string?> toHtmlValue) where TEnum : struct, Enum
    {
        foreach (var member in Enum.GetValues<TEnum>())
        {
            Assert.AreEqual(member.ToString().ToLowerInvariant(), toHtmlValue(member), $"{typeof(TEnum).Name}.{member}");
        }
    }
}
