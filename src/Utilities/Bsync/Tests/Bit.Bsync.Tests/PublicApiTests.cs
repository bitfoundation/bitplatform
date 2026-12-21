using System.Reflection;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Phase 10: the public API of every package is recorded in <c>Tests/api/{assembly}.txt</c> (ADR-011, ADR-012). A change to
/// the public surface fails this test until the baseline is updated on purpose: run the tests with
/// <c>BSYNC_UPDATE_API=1</c>, review the diff, and add breaking changes to docs/guide.md#upgrading-between-versions.
/// Signatures carry nullable reference annotations (<c>string?</c>), modifiers (<c>abstract</c> and <c>virtual</c> of
/// methods; <c>abstract</c>, <c>virtual</c>, <c>override</c> and <c>sealed override</c> of properties and events) and the
/// attributes that are part of the contract (<see cref="Attributes"/>), so a change of any of them fails the test too.
/// </summary>
[TestClass]
public sealed class PublicApiTests
{
    public static TestRows<string> Packages() => new()
    {
        "Bit.Bsync",
        "Bit.Bsync.Attachments",
        "Bit.Bsync.Attachments.Browser",
        "Bit.Bsync.Blazor",
        "Bit.Bsync.Maui",
        "Bit.Bsync.Offline",
        "Bit.Bsync.Server.AspNetCore",
        "Bit.Bsync.Server.EntityFrameworkCore",
        "Bit.Bsync.Server.PostgreSql",
        "Bit.Bsync.Server.SqlServer",
        "Bit.Bsync.Storage.BlazeDb",
        "Bit.Bsync.Storage.Bsqlite",
        "Bit.Bsync.Storage.IndexedDb",
        "Bit.Bsync.Storage.Sqlite",
        "Bit.Bsync.Testing",
    };

    [TestMethod(DisplayName = "The public API matches the reviewed baseline")]
    [DynamicData(nameof(Packages))]
    public void MatchesBaseline(string assemblyName)
    {
        var actual = Describe(Assembly.Load(assemblyName));
        var path = Path.Combine(RepositoryRoot(), "Tests", "api", $"{assemblyName}.txt");
        if (Environment.GetEnvironmentVariable("BSYNC_UPDATE_API") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, actual);
        }

        Assert.IsTrue(File.Exists(path), $"No API baseline at {path}; run the tests with BSYNC_UPDATE_API=1.");
        var expected = File.ReadAllText(path).ReplaceLineEndings("\n");
        if (expected != actual)
        {
            var added = actual.Split('\n').Except(expected.Split('\n')).Take(20);
            var removed = expected.Split('\n').Except(actual.Split('\n')).Take(20);
            Assert.Fail($"The public API of {assemblyName} changed.\nAdded:\n  {string.Join("\n  ", added)}\nRemoved:\n  {string.Join("\n  ", removed)}\nUpdate the baseline with BSYNC_UPDATE_API=1 after review.");
        }
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Bit.Bsync.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("The solution directory was not found.");
    }

    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    /// <summary>
    /// The attributes recorded in front of a type or member: what callers see (obsolescence, experimental status, editor
    /// visibility), the trimming and AOT contract, what JSON requires of a payload, and how an enum or an attribute class
    /// is used.
    /// </summary>
    private static readonly HashSet<string> Attributes = new(StringComparer.Ordinal)
    {
        "System.ObsoleteAttribute",
        "System.Diagnostics.CodeAnalysis.ExperimentalAttribute",
        "System.Diagnostics.CodeAnalysis.RequiresUnreferencedCodeAttribute",
        "System.Diagnostics.CodeAnalysis.RequiresDynamicCodeAttribute",
        "System.Diagnostics.CodeAnalysis.RequiresAssemblyFilesAttribute",
        "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute",
        "System.Runtime.Versioning.RequiresPreviewFeaturesAttribute",
        "System.ComponentModel.EditorBrowsableAttribute",
        "System.FlagsAttribute",
        "System.AttributeUsageAttribute",
        "System.Text.Json.Serialization.JsonRequiredAttribute",
    };

    private static string Describe(Assembly assembly)
    {
        // Reads the compiler's nullable metadata; not thread-safe, so one per description.
        var nullability = new NullabilityInfoContext();
        var text = new StringBuilder();
        foreach (var type in assembly.GetExportedTypes().OrderBy(t => t.FullName, StringComparer.Ordinal))
        {
            text.Append(AttributesOf(type.GetCustomAttributesData())).Append(TypeHeader(type)).Append('\n');
            var members = new List<string>();
            if (type.IsEnum)
            {
                members.AddRange(Enum.GetNames(type).Select(name => $"  {name} = {Convert.ToInt64(Enum.Parse(type, name), System.Globalization.CultureInfo.InvariantCulture)}"));
            }
            else
            {
                foreach (var member in type.GetMembers(Declared).Where(IsVisible))
                {
                    if (Member(member, nullability) is { } line)
                    {
                        members.Add("  " + AttributesOf(MemberAttributes(member)) + line);
                    }
                }
            }

            foreach (var line in members.Order(StringComparer.Ordinal))
            {
                text.Append(line).Append('\n');
            }
        }

        return text.ToString();
    }

    private static bool IsVisible(MemberInfo member) => member switch
    {
        MethodBase method => (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly) && !method.IsSpecialName || method is ConstructorInfo { IsPublic: true } or ConstructorInfo { IsFamily: true },
        FieldInfo field => (field.IsPublic || field.IsFamily) && !field.IsSpecialName,
        PropertyInfo property => property.GetAccessors(nonPublic: true).Any(a => a.IsPublic || a.IsFamily),
        EventInfo @event => @event.AddMethod is { } add && (add.IsPublic || add.IsFamily),
        Type nested => nested.IsNestedPublic || nested.IsNestedFamily,
        _ => false,
    };

    private static string TypeHeader(Type type)
    {
        var kind = type.IsInterface ? "interface"
            : type.IsEnum ? "enum"
            : type.IsValueType ? "struct"
            : typeof(Delegate).IsAssignableFrom(type) ? "delegate"
            : type.GetMethod("<Clone>$") is not null ? "record"
            : type.IsAbstract && type.IsSealed ? "static class"
            : type.IsAbstract ? "abstract class"
            : type.IsSealed ? "sealed class"
            : "class";
        var bases = new List<string>();
        if (type.BaseType is { } baseType && baseType != typeof(object) && baseType != typeof(ValueType) && baseType != typeof(Enum) && baseType != typeof(MulticastDelegate))
        {
            bases.Add(Name(baseType));
        }

        bases.AddRange(type.GetInterfaces()
            .Where(i => !type.IsEnum && (i.IsPublic || i.IsNestedPublic))
            .Where(i => !i.Name.StartsWith("IEquatable", StringComparison.Ordinal))
            .Select(t => Name(t))
            .Order(StringComparer.Ordinal));
        return $"{kind} {Name(type)}{(bases.Count > 0 ? " : " + string.Join(", ", bases) : string.Empty)}{Constraints(type.IsGenericTypeDefinition ? type.GetGenericArguments() : [])}";
    }

    private static string? Member(MemberInfo member, NullabilityInfoContext nullability) => member switch
    {
        ConstructorInfo ctor => $"{Access(ctor)}ctor({Parameters(ctor, nullability)})",
        MethodInfo method when method.Name is "<Clone>$" => null,
        MethodInfo method => $"{Access(method)}{(method.IsStatic ? "static " : method.IsAbstract ? "abstract " : method.IsVirtual && !method.IsFinal ? "virtual " : string.Empty)}{Name(method.ReturnType, Nullability(() => nullability.Create(method.ReturnParameter)))} {method.Name}{(method.IsGenericMethodDefinition ? $"<{string.Join(", ", method.GetGenericArguments().Select(a => a.Name))}>" : string.Empty)}({Parameters(method, nullability)}){Constraints(method.IsGenericMethodDefinition ? method.GetGenericArguments() : [])}",
        PropertyInfo property => $"{Access(property.GetAccessors(true).First())}{Modifiers(property.GetMethod ?? property.SetMethod!)}{Name(property.PropertyType, Nullability(() => nullability.Create(property)))} {property.Name} {{ {Accessors(property)}}}",
        FieldInfo field => $"{Access(field)}{(field.IsLiteral ? $"const {Name(field.FieldType)} {field.Name} = {Literal(field.GetRawConstantValue())}" : $"{(field.IsStatic ? "static " : string.Empty)}{(field.IsInitOnly ? "readonly " : string.Empty)}{Name(field.FieldType, Nullability(() => nullability.Create(field)))} {field.Name}")}",
        EventInfo @event => $"public {Modifiers(@event.AddMethod!)}event {Name(@event.EventHandlerType!, Nullability(() => nullability.Create(@event)))} {@event.Name}",
        Type nested => $"nested {Name(nested)}",
        _ => null,
    };

    /// <summary>
    /// The modifiers of a property or event, read from its accessor as C# writes them: <c>static</c>, <c>abstract</c>
    /// (interface members too), <c>virtual</c> (a new virtual slot, also an interface member with a default
    /// implementation), <c>override</c> or <c>sealed override</c> (reusing the base slot). An interface implementation is
    /// virtual and final in metadata and gets none.
    /// </summary>
    private static string Modifiers(MethodInfo accessor)
    {
        var newSlot = accessor.Attributes.HasFlag(MethodAttributes.NewSlot);
        return accessor.IsStatic ? accessor.IsAbstract ? "static abstract " : accessor.IsVirtual ? "static virtual " : "static "
            : accessor.IsAbstract ? newSlot ? "abstract " : "abstract override "
            : !accessor.IsVirtual || accessor.IsFinal && newSlot ? string.Empty
            : accessor.IsFinal ? "sealed override "
            : newSlot ? "virtual "
            : "override ";
    }

    /// <summary>The nullability of a member, or null where the runtime cannot read it (the member is then written without annotations).</summary>
    private static NullabilityInfo? Nullability(Func<NullabilityInfo> read)
    {
        try
        {
            return read();
        }
        catch (Exception error) when (error is NotSupportedException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>The recorded attributes of a member; a property's include those of its accessors (trimming warnings may sit on a getter).</summary>
    private static IEnumerable<CustomAttributeData> MemberAttributes(MemberInfo member) => member is PropertyInfo property
        ? property.GetCustomAttributesData().Concat(property.GetAccessors(nonPublic: true).SelectMany(a => a.GetCustomAttributesData()))
        : member.GetCustomAttributesData();

    /// <summary>The <see cref="Attributes"/> among <paramref name="attributes"/>, as C# writes them, each followed by a space.</summary>
    private static string AttributesOf(IEnumerable<CustomAttributeData> attributes)
    {
        var all = attributes.ToList();
        // The compiler marks the constructors of a type with required members [Obsolete(..., true)] for compilers that do
        // not know required members, with [CompilerFeatureRequired]: that is no obsolescence of the API.
        var requiredMembersGuard = all.Any(a => a.AttributeType.FullName == "System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute");
        var written = all
            .Where(a => Attributes.Contains(a.AttributeType.FullName ?? string.Empty))
            .Where(a => !(requiredMembersGuard && a.AttributeType == typeof(ObsoleteAttribute)))
            .Select(a =>
            {
                var name = a.AttributeType.Name[..^"Attribute".Length];
                var arguments = a.ConstructorArguments.Select(Argument)
                    .Concat(a.NamedArguments.Select(n => $"{n.MemberName} = {Argument(n.TypedValue)}"))
                    .ToList();
                return $"[{name}{(arguments.Count > 0 ? $"({string.Join(", ", arguments)})" : string.Empty)}] ";
            })
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);
        return string.Concat(written);
    }

    private static string Argument(CustomAttributeTypedArgument argument) =>
        argument.ArgumentType.IsEnum && argument.Value is { } value
            ? string.Join(" | ", Enum.ToObject(argument.ArgumentType, value).ToString()!.Split(", ").Select(flag => $"{Name(argument.ArgumentType)}.{flag}"))
            : argument.Value is Type type ? $"typeof({Name(type)})" : Literal(argument.Value);

    private static string Accessors(PropertyInfo property)
    {
        var text = new StringBuilder();
        if (property.GetMethod is { } get && (get.IsPublic || get.IsFamily))
        {
            text.Append("get; ");
        }

        if (property.SetMethod is { } set && (set.IsPublic || set.IsFamily))
        {
            var init = set.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.FullName == "System.Runtime.CompilerServices.IsExternalInit");
            text.Append(init ? "init; " : "set; ");
        }

        return text.ToString();
    }

    private static string Access(MemberInfo member) => member switch
    {
        MethodBase { IsFamily: true } or FieldInfo { IsFamily: true } => "protected ",
        _ => string.Empty,
    };

    private static string Parameters(MethodBase method, NullabilityInfoContext nullability) => string.Join(", ", method.GetParameters().Select(p =>
        $"{(p.IsOut ? "out " : p.ParameterType.IsByRef ? "ref " : string.Empty)}{Name(p.ParameterType.IsByRef ? p.ParameterType.GetElementType()! : p.ParameterType, Nullability(() => nullability.Create(p)))} {p.Name}{(p.HasDefaultValue ? " = " + (p.DefaultValue is null && p.ParameterType.IsValueType && Nullable.GetUnderlyingType(p.ParameterType) is null ? "default" : Literal(p.DefaultValue)) : string.Empty)}"));

    private static string Constraints(Type[] arguments)
    {
        var text = new StringBuilder();
        foreach (var argument in arguments)
        {
            var parts = new List<string>();
            var attributes = argument.GenericParameterAttributes;
            if (attributes.HasFlag(GenericParameterAttributes.ReferenceTypeConstraint))
            {
                parts.Add("class");
            }

            if (attributes.HasFlag(GenericParameterAttributes.NotNullableValueTypeConstraint))
            {
                parts.Add("struct");
            }

            parts.AddRange(argument.GetGenericParameterConstraints().Where(c => c != typeof(ValueType)).Select(t => Name(t)).Order(StringComparer.Ordinal));
            if (parts.Count > 0)
            {
                text.Append($" where {argument.Name} : {string.Join(", ", parts)}");
            }
        }

        return text.ToString();
    }

    private static string Literal(object? value) => value switch
    {
        null => "null",
        string text => $"\"{text}\"",
        bool flag => flag ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "?",
    };

    /// <summary>
    /// The name of <paramref name="type"/>, with <c>?</c> on each reference type (and type parameter) that
    /// <paramref name="nullability"/> reads as nullable, down through array elements and type arguments.
    /// </summary>
    private static string Name(Type type, NullabilityInfo? nullability = null)
    {
        var annotation = nullability is { ReadState: NullabilityState.Nullable } && !type.IsValueType ? "?" : string.Empty;
        if (type.IsGenericParameter)
        {
            return type.Name + annotation;
        }

        if (type.IsArray)
        {
            return Name(type.GetElementType()!, nullability?.ElementType) + "[]" + annotation;
        }

        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            return Name(underlying, nullability?.GenericTypeArguments is [var inner] ? inner : null) + "?";
        }

        var name = type.IsNested ? $"{Name(type.DeclaringType!)}.{type.Name}" : type.Namespace is null ? type.Name : $"{type.Namespace}.{type.Name}";
        var tick = name.IndexOf('`', StringComparison.Ordinal);
        if (tick >= 0)
        {
            name = name[..tick];
        }

        var arguments = type.IsGenericType ? type.GetGenericArguments() : [];
        NullabilityInfo?[] argumentNullability = nullability?.GenericTypeArguments is { } known && known.Length == arguments.Length
            ? known
            : new NullabilityInfo?[arguments.Length];
        if (type.IsNested && type.DeclaringType!.IsGenericType)
        {
            var outer = type.DeclaringType.GetGenericArguments().Length;
            arguments = arguments.Skip(outer).ToArray();
            argumentNullability = argumentNullability.Skip(outer).ToArray();
        }

        return (arguments.Length == 0 ? name : $"{name}<{string.Join(", ", arguments.Select((a, i) => Name(a, argumentNullability[i])))}>") + annotation;
    }
}
