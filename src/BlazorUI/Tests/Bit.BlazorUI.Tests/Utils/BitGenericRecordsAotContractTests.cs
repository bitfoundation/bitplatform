using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// A WebAssembly app compiled with AOT stops at <c>EqualityComparer&lt;X&gt;.Default</c> where X is generic over a type
/// parameter of the code around it and an <see cref="IEquatable{T}"/> of itself
/// (https://github.com/dotnet/runtime/issues/137123). A type nested in a generic component is generic too, and the
/// comparison the compiler writes for a record asks for that comparer for every field, as does the setter generated for a
/// two-way bound parameter. The inner type moves out of the component, or its Equals is called straight.
/// </summary>
/// <remarks>
/// The check reads the IL, so it finds the call whoever wrote it. A tuple that holds such a type is no such call: it
/// compares its items through its own type parameters.
/// </remarks>
[TestClass]
public class BitGenericRecordsAotContractTests
{
    // Every package of components, and the AI package's models (Bit.BlazorUI.AI.Core), which an app's own code compiles over.
    public static IEnumerable<object[]> Packages => BitPackages.Rows([.. BitPackages.Components, typeof(BitAiMessage).Assembly.GetName().Name!]);

    [TestMethod]
    [DynamicData(nameof(Packages))]
    public void NoGenericCodeAsksForTheDefaultComparerOfAGenericEquatable(string package)
    {
        var offenders = LoadableTypes.Of(Assembly.Load(package)).SelectMany(Offenders).Distinct().ToList();

        Assert.IsEmpty(offenders, string.Join(Environment.NewLine, offenders));
    }

    [TestMethod]
    [DataRow(typeof(Probe<>.HoldsARecordStruct), true)]
    [DataRow(typeof(Probe<>.HoldsARecordClass), true)]
    [DataRow(typeof(Probe<>.ComparesByHandWithTheComparer), true)]
    [DataRow(typeof(Probe<>.HashesWithTheComparer), true)]
    [DataRow(typeof(Probe<>.ComparesATuple), true)]
    [DataRow(typeof(Probe<>.ComparesByHand), false)]
    [DataRow(typeof(Probe<>.HoldsATypeParameter), false)]
    [DataRow(typeof(Probe<>.HoldsAPlainRecord), false)]
    [DataRow(typeof(Probe<>.KeepsATuple), false)]
    public void TheScanShouldTellTheCallsThatStopAnApp(Type type, bool stops)
    {
        Assert.AreEqual(stops, Offenders(type).Any());
    }

    private static IEnumerable<string> Offenders(Type type)
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        return type.GetMethods(All).Cast<MethodBase>().Concat(type.GetConstructors(All))
                   .Where(m => type.ContainsGenericParameters || m.IsGenericMethodDefinition)
                   .SelectMany(m => IlReader.Instructions(m)
                                            .Where(i => i.OpCode.OperandType is System.Reflection.Emit.OperandType.InlineMethod)
                                            .Select(i => IlReader.Resolve(m, i.Token)?.DeclaringType)
                                            .Where(IsComparerOfAGenericEquatable)
                                            .Select(t => $"{type.DeclaringType?.Name}.{type.Name}.{m.Name}: {t!.GetGenericArguments()[0]}"));
    }

    private static bool IsComparerOfAGenericEquatable(Type? type)
    {
        if (type is not { IsGenericType: true } || type.GetGenericTypeDefinition() != typeof(EqualityComparer<>)) return false;

        var compared = type.GetGenericArguments()[0];

        return compared is { IsGenericParameter: false, IsArray: false, ContainsGenericParameters: true } &&
               compared.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEquatable<>) &&
                                                 i.GetGenericArguments()[0] == compared);
    }



    private readonly record struct Plain(int Value);

    private static class Probe<T>
    {
        public readonly record struct InnerStruct(int Value);

        public sealed record InnerClass(int Value);

        public readonly record struct HoldsARecordStruct(InnerStruct Inner);

        public readonly record struct HoldsARecordClass(InnerClass Inner);

        public readonly struct ComparesByHandWithTheComparer(InnerStruct inner)
        {
            public bool Same(InnerStruct other) => EqualityComparer<InnerStruct>.Default.Equals(inner, other);
        }

        public readonly record struct HashesWithTheComparer(InnerStruct Inner)
        {
            public bool Equals(HashesWithTheComparer other) => Inner.Equals(other.Inner);

            public override int GetHashCode() => EqualityComparer<InnerStruct>.Default.GetHashCode(Inner);
        }

        public sealed class ComparesATuple
        {
            public (T?, T?) Value { get; set { if (EqualityComparer<(T?, T?)>.Default.Equals(field, value) is false) field = value; } }
        }

        public readonly record struct ComparesByHand(InnerStruct Inner)
        {
            public bool Equals(ComparesByHand other) => Inner.Equals(other.Inner);

            public override int GetHashCode() => HashCode.Combine(Inner);
        }

        public readonly record struct HoldsATypeParameter(T Value);

        public readonly record struct HoldsAPlainRecord(Plain Value);

        public sealed class KeepsATuple
        {
            public (InnerStruct, int) Pair { get; set; }

            public bool Same((InnerStruct, int) other) => Pair.Equals(other);
        }
    }
}
