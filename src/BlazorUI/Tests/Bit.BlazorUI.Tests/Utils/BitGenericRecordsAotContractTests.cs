using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// A WebAssembly app compiled with AOT stops at the comparison the compiler writes for a record, when the record is
/// generic and so is a struct it holds (https://github.com/dotnet/runtime/issues/137123). A type nested in a generic
/// component is generic too. The inner struct moves out of the component, or the record compares its fields by hand.
/// </summary>
[TestClass]
public class BitGenericRecordsAotContractTests
{
    [TestMethod]
    [DataRow(typeof(BitButton))]
    [DataRow(typeof(BitDataGrid<>))]
    [DataRow(typeof(BitAiChat))]
    public void NoGenericRecordComparesAGenericStructWithTheCompilersEquals(Type packageType)
    {
        var records = LoadableTypes.Of(packageType.Assembly)
            .Where(t => t.ContainsGenericParameters && t.GetMethod(nameof(Equals), [t])?.IsDefined(typeof(CompilerGeneratedAttribute)) is true)
            .ToList();

        var offenders = records
            .SelectMany(t => t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                              .Where(f => IsGenericStruct(f.FieldType))
                              .Select(f => $"{t.DeclaringType?.Name}.{t.Name}: {f.Name}"))
            .ToList();

        Assert.IsEmpty(offenders, string.Join(Environment.NewLine, offenders));
    }

    /// <summary>
    /// A tuple compares its items the way a record compares its fields, so a generic component keeps none of its generic
    /// structs in one, neither in a field of its own nor in what a field holds (a <c>BitSparseValue</c> compares it).
    /// </summary>
    [TestMethod]
    [DataRow(typeof(BitButton))]
    [DataRow(typeof(BitDataGrid<>))]
    [DataRow(typeof(BitAiChat))]
    public void NoGenericTypeKeepsATupleOfItsGenericStructs(Type packageType)
    {
        var offenders = LoadableTypes.Of(packageType.Assembly)
            .Where(t => t.ContainsGenericParameters)
            .SelectMany(t => t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                              .Where(f => f.FieldType.GetGenericArguments().Append(f.FieldType)
                                           .Where(typeof(ITuple).IsAssignableFrom)
                                           .SelectMany(tuple => tuple.GetGenericArguments())
                                           .Any(IsGenericStruct))
                              .Select(f => $"{t.Name}: {f.Name}"))
            .ToList();

        Assert.IsEmpty(offenders, string.Join(Environment.NewLine, offenders));
    }

    private static bool IsGenericStruct(Type type) => type is { IsValueType: true, IsGenericParameter: false, ContainsGenericParameters: true };
}
