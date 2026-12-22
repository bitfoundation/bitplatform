using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// The joiner of the parts of an attribute value (F5.2 of docs/plans/Performance/01-foundation.md): the ids of an
/// aria-describedby, the classes of a class attribute, the declarations of a style, read on every render of most
/// components and once per item of many, without the array, the iterator and the delegate calls of a LINQ join.
/// </summary>
[TestClass]
public sealed class BitStringJoinTests
{
    [TestMethod]
    public void ThePartsWithAValueShouldBeJoinedInTheOrderGiven()
    {
        Assert.AreEqual("a b c", BitStringJoin.Join(' ', "a", "b", "c"));
        Assert.AreEqual("c;a", BitStringJoin.Join(';', "c", "a"));
    }

    [TestMethod]
    public void ThePartsWithNothingInThemShouldBeLeftOutWhereverTheyAre()
    {
        Assert.AreEqual("err desc", BitStringJoin.Join(' ', null, "err", "", "desc", "   "));
        Assert.AreEqual("a b", BitStringJoin.Join(' ', "a", null, null, "b"));
        Assert.AreEqual("color:red;width:1px", BitStringJoin.Join(';', "", "color:red", null, "width:1px", null));
    }

    [TestMethod]
    public void APartStandingAloneShouldBeHandedBackAsItIs()
    {
        var id = new string(['i', 'd', '-', '1']);

        Assert.AreSame(id, BitStringJoin.Join(' ', null, id, " "));
        Assert.AreSame(id, BitStringJoin.Join(' ', id));
    }

    [TestMethod]
    public void NoPartWithAValueShouldGiveNull()
    {
        Assert.IsNull(BitStringJoin.Join(' '));
        Assert.IsNull(BitStringJoin.Join(' ', null, "", "  ", "\t"));
    }

    [TestMethod]
    public void APartShouldBeKeptAsItWasWritten()
    {
        // Only a part with nothing in it is left out; what a part holds, spaces between its own tokens included, is the
        // author's.
        Assert.AreEqual(" a  b c", BitStringJoin.Join(' ', " a ", "b c"));
    }

    [TestMethod]
    public void AValueLongerThanTheStackBufferShouldBeJoinedWhole()
    {
        var first = new string('a', 200);
        var second = new string('b', 100);
        var third = new string('c', 300);

        Assert.AreEqual($"{first} {second} {third}", BitStringJoin.Join(' ', first, null, second, third));
        Assert.AreEqual($"{first};{second}", BitStringJoin.Join(';', first, second));
    }

    [TestMethod]
    public void JoiningShouldAllocateNothingButTheValue()
    {
        string?[] parts = [null, "bit-err-1", null, "bit-desc-1", null];

        for (var i = 0; i < 100; i++) Join(parts);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var value = Join(parts);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.AreEqual("bit-err-1 bit-desc-1", value);
        // The 20 characters of the value are a string of about 64 bytes; the LINQ join was 144 bytes more on top.
        Assert.IsTrue(allocated <= 72, $"{allocated} bytes");

        // A single part, or none, allocates nothing at all.
        before = GC.GetAllocatedBytesForCurrentThread();
        BitStringJoin.Join(' ', parts[0], parts[1], parts[2]);
        BitStringJoin.Join(' ', parts[0], parts[2]);
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);

        static string? Join(string?[] p) => BitStringJoin.Join(' ', p[0], p[1], p[2], p[3], p[4]);
    }

    [TestMethod]
    public void NoPackageShouldJoinAnArrayOfPartsThroughLinq()
    {
        // string.Join(' ', new[] { ... }.Where(p => p.HasValue())) was the pattern of the describedby, class and style
        // values read per render; BitStringJoin.Join is its replacement.
        var pattern = new Regex(@"string\.Join\([^;]*?new\s*\[\]\s*\{[^;]*?\}\s*\.Where\(", RegexOptions.Singleline);
        var offenders = new[] { "Bit.BlazorUI", "Bit.BlazorUI.Extras", "Bit.BlazorUI.AI", "Bit.BlazorUI.AI.Core" }
            .Select(package => SourceFiles.GetDirectory(SourceFiles.GetProjectFolder(package)))
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories))
            .Where(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".razor", StringComparison.Ordinal))
            .Where(path => path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") is false
                        && path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") is false)
            .Where(path => pattern.IsMatch(StripDocComments(File.ReadAllText(path))))
            .ToList();

        Assert.AreEqual(0, offenders.Count, string.Join(Environment.NewLine, offenders));

        static string StripDocComments(string source) => Regex.Replace(source, @"^\s*///.*$", "", RegexOptions.Multiline);
    }
}
