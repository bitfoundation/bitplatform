using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Bit.CodeAnalyzers.SystemAnalyzers;

/// <summary>
/// JS interop serializes with reflection-based System.Text.Json, which builds the converter of an enum, a struct or a
/// collection of value types, and the converter of a class whose constructor takes a value type, with MakeGenericType. A
/// Native AOT app has no code for that unless something else references it, so the call throws at runtime. This reports
/// such a type wherever JS interop serializes it: an argument of a call to JS, a value set on JS, or a property of one,
/// the value JS returns, and a parameter or the result of a [JSInvokable] method.
/// <para>
/// It reports only in a project that declares it is compiled ahead of time: PublishAot (an app) or IsAotCompatible (a
/// library), or the SDK's EnableAotAnalyzer that either turns on. The package's buildTransitive/Bit.CodeAnalyzers.props
/// hands the first two to analyzers, since the SDK hands over EnableAotAnalyzer alone, and a repo may turn that one off
/// in Debug builds for speed. An app that sets none of them - Blazor Server, WebAssembly, a Hybrid app on CoreCLR, but also one
/// that sets PublishAot only in a publish profile or on the command line, or another ahead-of-time target such as a
/// Release iOS app on Mono - opts in with EnableBitJSInteropAotAnalyzer=true, and any project opts out with false.
/// </para>
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class JSInteropValueTypeAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = nameof(JSInteropValueTypeAnalyzer);

    /// <summary>The MSBuild property that turns the rule on (true) or off (false) whatever the others say.</summary>
    public const string OptInProperty = "build_property.EnableBitJSInteropAotAnalyzer";

    /// <summary>
    /// The MSBuild properties any one of which, set to true, says the project is compiled ahead of time: PublishAot and
    /// IsAotCompatible (handed over by buildTransitive/Bit.CodeAnalyzers.props) and the SDK's own EnableAotAnalyzer.
    /// </summary>
    public static readonly ImmutableArray<string> AotProperties = ImmutableArray.Create(
        "build_property.PublishAot", "build_property.IsAotCompatible", "build_property.EnableAotAnalyzer");

    /// <summary>
    /// On a diagnostic for an argument that is itself an enum: the C# keyword of its underlying type, with a ? when the
    /// argument is a nullable enum, which the code fix casts it to.
    /// </summary>
    public const string UnderlyingTypeProperty = "UnderlyingType";

    private const string Category = "NativeAot";
    private const string Title = "JS interop can't serialize this type in a Native AOT app";
    private const string Message = "{0} is {1}, which JS interop can't serialize in a Native AOT app. {2}.";
    private const string Description = "JS interop serializes with reflection, which in a Native AOT app has no converter for an enum, a struct, a collection of value types or a class whose constructor takes a value type, unless something else references it. A JsonConverter on the type avoids it; one on a property, or [JsonIgnore], doesn't. Reported only in a project with PublishAot or IsAotCompatible, or EnableBitJSInteropAotAnalyzer set to true.";

    private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(DiagnosticId, Title, Message, Category, DiagnosticSeverity.Warning, isEnabledByDefault: true, description: Description);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
            throw new ArgumentNullException(nameof(context));

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        if (IsAotAnalysisEnabled(context.Options) is false)
            return;

        var compilation = context.Compilation;

        var jsReceivers = new[] { "Microsoft.JSInterop.IJSRuntime", "Microsoft.JSInterop.IJSObjectReference" }
            .Select(compilation.GetTypeByMetadataName)
            .Where(type => type is not null)
            .Cast<INamedTypeSymbol>()
            .ToImmutableArray();

        if (jsReceivers.IsEmpty)
            return;

        var types = new JsonTypes(compilation);

        var jsonTypeInfo = compilation.GetTypeByMetadataName("System.Text.Json.Serialization.Metadata.JsonTypeInfo`1");

        context.RegisterOperationAction(operationContext => AnalyzeInvocation(operationContext, jsReceivers, types, jsonTypeInfo), OperationKind.Invocation);

        var jsInvokable = compilation.GetTypeByMetadataName("Microsoft.JSInterop.JSInvokableAttribute");

        if (jsInvokable is not null)
        {
            context.RegisterSymbolAction(symbolContext => AnalyzeJSInvokable(symbolContext, jsInvokable, types), SymbolKind.Method);
        }
    }

    private static bool IsAotAnalysisEnabled(AnalyzerOptions options)
    {
        var globalOptions = options.AnalyzerConfigOptionsProvider.GlobalOptions;

        if (ReadBool(globalOptions, OptInProperty) is { } optIn)
            return optIn;

        return AotProperties.Any(property => ReadBool(globalOptions, property) is true);
    }

    /// <summary>A property's value as a bool, or null when it is unset, empty or not a bool.</summary>
    private static bool? ReadBool(AnalyzerConfigOptions options, string key)
    {
        return options.TryGetValue(key, out var value) && bool.TryParse(value?.Trim(), out var result) ? result : null;
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context, ImmutableArray<INamedTypeSymbol> jsReceivers, JsonTypes types, INamedTypeSymbol? jsonTypeInfo)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;

        var receiver = invocation.Instance ?? (method.IsExtensionMethod ? invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Ordinal == 0)?.Value : null);

        if (IsJSReceiver(receiver?.Type, jsReceivers) is false)
            return;

        foreach (var argument in invocation.Arguments)
        {
            if (argument.Parameter is not { Type: IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Object } })
                continue;

            var elements = Unwrap(argument.Value) switch
            {
                IArrayCreationOperation { Initializer: { } initializer } => initializer.ElementValues,
                ICollectionExpressionOperation collection => collection.Elements,
                _ => ImmutableArray<IOperation>.Empty
            };

            foreach (var element in elements)
            {
                var value = Unwrap(element);

                if (value.Type is null || types.FindUnsafe(value.Type) is not { } found)
                    continue;

                context.ReportDiagnostic(Diagnostic.Create(Rule, value.Syntax.GetLocation(), CastProperties(value.Type, found), Describe("this argument", found.Path), Display(found.Type), Advise(found)));
            }
        }

        if (method.IsGenericMethod is false)
            return;

        var definition = method.OriginalDefinition;

        for (var i = 0; i < definition.TypeParameters.Length; i++)
        {
            var typeArgument = method.TypeArguments[i];
            var typeParameter = definition.TypeParameters[i];

            if (typeArgument is ITypeParameterSymbol)
                continue;

            if (Mentions(definition.ReturnType, typeParameter))
            {
                // A JsonTypeInfo of the type, generated at compile time, or a reader of the JsonElement JS returns, reads it without reflection.
                if (definition.Parameters.Any(parameter => IsJsonTypeInfoOf(parameter.Type, typeParameter, jsonTypeInfo) || IsJsonElementReaderOf(parameter.Type, typeParameter)))
                    continue;

                if (types.FindUnsafe(typeArgument) is not { } found)
                    continue;

                context.ReportDiagnostic(Diagnostic.Create(Rule, GetNameLocation(invocation.Syntax), Describe("the value JS returns", found.Path), Display(found.Type), Advise(found)));
            }
            // A value of the type that goes to JS, such as the one SetValueAsync<TValue> sets.
            else if (definition.Parameters.FirstOrDefault(parameter => SymbolEqualityComparer.Default.Equals(parameter.Type, typeParameter)) is { } valueParameter
                     && invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Ordinal == valueParameter.Ordinal) is { } argument
                     && types.FindUnsafe(typeArgument) is { } found)
            {
                var value = Unwrap(argument.Value);

                context.ReportDiagnostic(Diagnostic.Create(Rule, value.Syntax.GetLocation(), CastProperties(typeArgument, found), Describe("this argument", found.Path), Display(found.Type), Advise(found)));
            }
        }
    }

    /// <summary>What the code fix needs to cast an argument that is itself an enum JS interop writes as its number.</summary>
    private static ImmutableDictionary<string, string?> CastProperties(ITypeSymbol type, (string? Path, ITypeSymbol Type, UnsafeKind Kind) found)
    {
        var properties = ImmutableDictionary<string, string?>.Empty;

        if (found.Path is null && found.Kind is UnsafeKind.Enum && GetEnumUnderlyingKeyword(type) is { } underlyingType)
        {
            properties = properties.Add(UnderlyingTypeProperty, underlyingType);
        }

        return properties;
    }

    private static void AnalyzeJSInvokable(SymbolAnalysisContext context, INamedTypeSymbol jsInvokable, JsonTypes types)
    {
        var method = (IMethodSymbol)context.Symbol;

        if (method.GetAttributes().Any(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, jsInvokable)) is false)
            return;

        foreach (var parameter in method.Parameters)
        {
            if (types.FindUnsafe(parameter.Type) is not { } found)
                continue;

            context.ReportDiagnostic(Diagnostic.Create(Rule, parameter.Locations.FirstOrDefault(), Describe($"parameter '{parameter.Name}' of this [JSInvokable] method", found.Path), Display(found.Type), Advise(found)));
        }

        if (GetResultType(method.ReturnType) is { } resultType && types.FindUnsafe(resultType) is { } result)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, method.Locations.FirstOrDefault(), Describe("the value this [JSInvokable] method returns", result.Path), Display(result.Type), Advise(result)));
        }
    }

    private static string Advise((string? Path, ITypeSymbol Type, UnsafeKind Kind) found)
    {
        return found.Kind switch
        {
            // No trailing period: Message adds it.
            UnsafeKind.Enum => "Pass it as a number or a string, or give the enum a JsonConverter",
            UnsafeKind.StringEnum => $"Its JsonStringEnumConverter builds the enum's converter at runtime: name JsonStringEnumConverter<{Display(found.Type)}> instead",
            UnsafeKind.Collection => "Pass its items as objects, or read it as a JsonElement",
            UnsafeKind.Constructor => "Its constructor takes a value type: give it a public parameterless constructor, or use a class that has one",
            _ => "Make it a class, give it a JsonConverter, or read it as a JsonElement"
        };
    }

    private static string Describe(string subject, string? path)
    {
        return path is null ? char.ToUpperInvariant(subject[0]) + subject.Substring(1) : $"{path} in {subject}";
    }

    private static bool IsJSReceiver(ITypeSymbol? type, ImmutableArray<INamedTypeSymbol> jsReceivers)
    {
        if (type is null)
            return false;

        return jsReceivers.Any(receiver => SymbolEqualityComparer.Default.Equals(type, receiver)
            || type.AllInterfaces.Any(@interface => SymbolEqualityComparer.Default.Equals(@interface, receiver)));
    }

    /// <summary>
    /// The value JS interop serializes: an implicit conversion, or an explicit cast to object such as one that keeps an
    /// array from becoming the params array, still sends the value it converts. A cast to another type, such as an enum's
    /// to int, changes what is sent.
    /// </summary>
    private static IOperation Unwrap(IOperation operation)
    {
        while (operation is IConversionOperation conversion && (conversion.IsImplicit || conversion.Type?.SpecialType is SpecialType.System_Object))
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    private static bool IsJsonElementReaderOf(ITypeSymbol type, ITypeParameterSymbol typeParameter)
    {
        return type is INamedTypeSymbol { TypeKind: TypeKind.Delegate, DelegateInvokeMethod: { } invoke }
            && Mentions(invoke.ReturnType, typeParameter)
            && invoke.Parameters.Any(parameter => parameter.Type.ToDisplayString() == "System.Text.Json.JsonElement");
    }

    private static bool IsJsonTypeInfoOf(ITypeSymbol type, ITypeParameterSymbol typeParameter, INamedTypeSymbol? jsonTypeInfo)
    {
        return jsonTypeInfo is not null
            && type is INamedTypeSymbol named
            && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, jsonTypeInfo)
            && SymbolEqualityComparer.Default.Equals(named.TypeArguments[0], typeParameter);
    }

    private static bool Mentions(ITypeSymbol type, ITypeParameterSymbol typeParameter)
    {
        return type switch
        {
            ITypeParameterSymbol parameter => SymbolEqualityComparer.Default.Equals(parameter, typeParameter),
            IArrayTypeSymbol array => Mentions(array.ElementType, typeParameter),
            INamedTypeSymbol named => named.TypeArguments.Any(argument => Mentions(argument, typeParameter)),
            _ => false
        };
    }

    private static ITypeSymbol? GetResultType(ITypeSymbol returnType)
    {
        if (returnType.SpecialType is SpecialType.System_Void)
            return null;

        if (returnType is INamedTypeSymbol { Name: "Task" or "ValueTask", ContainingNamespace: { } ns } named && ns.ToDisplayString() == "System.Threading.Tasks")
            return named.TypeArguments.FirstOrDefault();

        return returnType;
    }

    private static string? GetEnumUnderlyingKeyword(ITypeSymbol type)
    {
        var nullable = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };

        var enumType = nullable ? ((INamedTypeSymbol)type).TypeArguments[0] : type;

        if (enumType is not INamedTypeSymbol { TypeKind: TypeKind.Enum, EnumUnderlyingType: { } underlying })
            return null;

        return underlying.ToDisplayString() + (nullable ? "?" : "");
    }

    private static Location GetNameLocation(SyntaxNode syntax)
    {
        if (syntax is InvocationExpressionSyntax { Expression: var expression })
        {
            return expression is MemberAccessExpressionSyntax memberAccess ? memberAccess.Name.GetLocation() : expression.GetLocation();
        }

        return syntax.GetLocation();
    }

    private static string Display(ITypeSymbol type)
    {
        return type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
    }

    private enum UnsafeKind { Enum, StringEnum, Struct, Collection, Constructor }

    /// <summary>
    /// Tells which types reflection-based System.Text.Json serializes without building a generic type over a value type that
    /// nothing else references.
    /// </summary>
    private sealed class JsonTypes(Compilation compilation)
    {
        private const int MaxDepth = 8;

        private static readonly ImmutableHashSet<string> SafeValueTypes = ImmutableHashSet.Create(
            "System.DateTimeOffset", "System.TimeSpan", "System.Guid", "System.DateOnly", "System.TimeOnly", "System.Half",
            "System.Int128", "System.UInt128", "System.Text.Json.JsonElement", "Microsoft.AspNetCore.Components.ElementReference");

        private readonly INamedTypeSymbol? jsonConverterAttribute = compilation.GetTypeByMetadataName("System.Text.Json.Serialization.JsonConverterAttribute");
        private readonly INamedTypeSymbol? jsonConstructorAttribute = compilation.GetTypeByMetadataName("System.Text.Json.Serialization.JsonConstructorAttribute");
        private readonly INamedTypeSymbol? jsonIncludeAttribute = compilation.GetTypeByMetadataName("System.Text.Json.Serialization.JsonIncludeAttribute");
        private readonly INamedTypeSymbol? jsonStringEnumConverter = compilation.GetTypeByMetadataName("System.Text.Json.Serialization.JsonStringEnumConverter");
        private readonly INamedTypeSymbol? enumerableOfT = compilation.GetTypeByMetadataName("System.Collections.Generic.IEnumerable`1");
        private readonly INamedTypeSymbol? dictionaryOfT = compilation.GetTypeByMetadataName("System.Collections.Generic.IDictionary`2");
        private readonly INamedTypeSymbol? readOnlyDictionaryOfT = compilation.GetTypeByMetadataName("System.Collections.Generic.IReadOnlyDictionary`2");

        private readonly ConcurrentDictionary<ITypeSymbol, (string? Path, ITypeSymbol Type, UnsafeKind Kind)?> cache = new(SymbolEqualityComparer.Default);

        public (string? Path, ITypeSymbol Type, UnsafeKind Kind)? FindUnsafe(ITypeSymbol type)
        {
            return cache.GetOrAdd(type, key => FindUnsafe(key, null, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default), 0));
        }

        private (string? Path, ITypeSymbol Type, UnsafeKind Kind)? FindUnsafe(ITypeSymbol type, string? path, HashSet<ITypeSymbol> visited, int depth)
        {
            if (depth > MaxDepth || type is ITypeParameterSymbol or IDynamicTypeSymbol or IErrorTypeSymbol or IPointerTypeSymbol or IFunctionPointerTypeSymbol)
                return null;

            // A nullable is judged by the type it wraps. NullableConverter<T> is made with MakeGenericType as well, so a
            // nullable primitive such as int? or bool? works only because the framework itself already references that
            // instantiation (seen in a .NET 11 Native AOT Android app). A later .NET could stop doing that; if int? ever
            // fails there, report a nullable value type here as UnsafeKind.Struct.
            if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
                return FindUnsafe(nullable.TypeArguments[0], path, visited, depth);

            if (IsBuiltIn(type) || HasSafeConverter(type))
                return null;

            if (type.IsValueType)
                return (path, type, type.TypeKind is not TypeKind.Enum ? UnsafeKind.Struct : HasConverter(type) ? UnsafeKind.StringEnum : UnsafeKind.Enum);

            if (visited.Add(type) is false)
                return null;

            if (type is IArrayTypeSymbol array)
                return FindUnsafeElement(type, array.ElementType, path, visited, depth);

            if (FindDictionary(type) is { } dictionary)
            {
                return FindUnsafeElement(type, dictionary.TypeArguments[0], path, visited, depth)
                    ?? FindUnsafeElement(type, dictionary.TypeArguments[1], path, visited, depth);
            }

            if (FindInterface(type, enumerableOfT) is { } enumerable)
                return FindUnsafeElement(type, enumerable.TypeArguments[0], path, visited, depth);

            if (IsFrameworkType(type) || type.TypeKind is TypeKind.Delegate)
                return null;

            if (TakesValueTypeInConstructor(type))
                return (path, type, UnsafeKind.Constructor);

            foreach (var member in GetSerializedMembers(type))
            {
                var memberPath = path is null ? member.Name : $"{path}.{member.Name}";

                if (FindUnsafe(member.Type, memberPath, visited, depth + 1) is { } found)
                    return found;
            }

            return null;
        }

        private (string? Path, ITypeSymbol Type, UnsafeKind Kind)? FindUnsafeElement(ITypeSymbol collection, ITypeSymbol elementType, string? path, HashSet<ITypeSymbol> visited, int depth)
        {
            // A collection's converter is generic over its element, so over a value type nothing else has its code, whatever
            // converter the element has. Only byte[] has a converter of its own, which writes it as base64.
            if (elementType.IsValueType && (collection is IArrayTypeSymbol && elementType.SpecialType is SpecialType.System_Byte) is false)
                return (path, collection, UnsafeKind.Collection);

            return FindUnsafe(elementType, path, visited, depth + 1);
        }

        /// <summary>
        /// Up to four parameters, System.Text.Json builds the converter as a generic type over the type of each parameter of the
        /// constructor it deserializes with, so one that takes a value type has no code. It picks the constructor with
        /// [JsonConstructor], else the public parameterless one, else the only public one.
        /// </summary>
        private bool TakesValueTypeInConstructor(ITypeSymbol type)
        {
            if (type is not INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false } named)
                return false;

            var constructors = named.InstanceConstructors;
            var publicConstructors = constructors.Where(constructor => constructor.DeclaredAccessibility is Accessibility.Public).ToArray();

            var constructor = constructors.FirstOrDefault(constructor => HasAttribute(constructor, jsonConstructorAttribute))
                ?? publicConstructors.FirstOrDefault(constructor => constructor.Parameters.IsEmpty)
                ?? (publicConstructors.Length == 1 ? publicConstructors[0] : null);

            return constructor is { Parameters.Length: > 0 and <= 4 } && constructor.Parameters.Any(parameter => parameter.Type.IsValueType);
        }

        private IEnumerable<(string Name, ITypeSymbol Type)> GetSerializedMembers(ITypeSymbol type)
        {
            for (var current = type; current is not null && current.SpecialType is not SpecialType.System_Object; current = current.BaseType)
            {
                foreach (var member in current.GetMembers())
                {
                    // Neither [JsonIgnore] nor a JsonConverter on the member helps: System.Text.Json builds its JsonPropertyInfo<T> anyway.
                    if (member.IsStatic || member.IsImplicitlyDeclared)
                        continue;

                    if (member is IPropertySymbol { IsIndexer: false } property
                        && (property.DeclaredAccessibility is Accessibility.Public || HasAttribute(property, jsonIncludeAttribute))
                        && property.GetMethod is not null)
                    {
                        yield return (property.Name, property.Type);
                    }
                    else if (member is IFieldSymbol field && HasAttribute(field, jsonIncludeAttribute))
                    {
                        yield return (field.Name, field.Type);
                    }
                }
            }
        }

        private static bool IsBuiltIn(ITypeSymbol type)
        {
            switch (type.SpecialType)
            {
                case SpecialType.System_Object:
                case SpecialType.System_Boolean:
                case SpecialType.System_Char:
                case SpecialType.System_SByte:
                case SpecialType.System_Byte:
                case SpecialType.System_Int16:
                case SpecialType.System_UInt16:
                case SpecialType.System_Int32:
                case SpecialType.System_UInt32:
                case SpecialType.System_Int64:
                case SpecialType.System_UInt64:
                case SpecialType.System_Decimal:
                case SpecialType.System_Single:
                case SpecialType.System_Double:
                case SpecialType.System_String:
                case SpecialType.System_DateTime:
                case SpecialType.System_IntPtr:
                case SpecialType.System_UIntPtr:
                    return true;
            }

            return type.IsValueType && SafeValueTypes.Contains(type.ToDisplayString());
        }

        private bool HasConverter(ITypeSymbol type) => GetConverter(type) is not null;

        private AttributeData? GetConverter(ITypeSymbol type)
        {
            return type.GetAttributes()
                .FirstOrDefault(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, jsonConverterAttribute));
        }

        private bool HasSafeConverter(ITypeSymbol type)
        {
            if (GetConverter(type) is not { } converter)
                return false;

            // The non-generic JsonStringEnumConverter builds its converter with MakeGenericType too; the generic one does not.
            return converter.ConstructorArguments.FirstOrDefault().Value is not INamedTypeSymbol converterType
                || SymbolEqualityComparer.Default.Equals(converterType, jsonStringEnumConverter) is false;
        }

        private INamedTypeSymbol? FindDictionary(ITypeSymbol type)
        {
            return FindInterface(type, dictionaryOfT) ?? FindInterface(type, readOnlyDictionaryOfT);
        }

        private static INamedTypeSymbol? FindInterface(ITypeSymbol type, INamedTypeSymbol? genericInterface)
        {
            if (genericInterface is null || type.SpecialType is SpecialType.System_String)
                return null;

            if (type is INamedTypeSymbol named && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, genericInterface))
                return named;

            return type.AllInterfaces.FirstOrDefault(@interface => SymbolEqualityComparer.Default.Equals(@interface.OriginalDefinition, genericInterface));
        }

        private static bool IsFrameworkType(ITypeSymbol type)
        {
            var assembly = type.ContainingAssembly?.Name;

            return assembly is null
                || assembly is "mscorlib" or "netstandard"
                || assembly.StartsWith("System", StringComparison.Ordinal)
                || assembly.StartsWith("Microsoft.", StringComparison.Ordinal);
        }

        private static bool HasAttribute(ISymbol symbol, INamedTypeSymbol? attribute)
        {
            return attribute is not null && symbol.GetAttributes().Any(data => SymbolEqualityComparer.Default.Equals(data.AttributeClass, attribute));
        }
    }
}
