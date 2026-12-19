using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Bit.SourceGenerators;

/// <summary>
/// Intercepts the project's own AddSingleton/AddScoped/AddTransient&lt;TService(, TImplementation)&gt;() calls and their TryAdd
/// forms, and registers the same service with a factory that calls its constructor, so Microsoft.Extensions.DependencyInjection
/// doesn't build it through reflection. A factory resolves each constructor parameter the way the container would; a call
/// whose result the container could build differently is left alone.
/// </summary>
[Generator]
public class ServiceFactorySourceGenerator : IIncrementalGenerator
{
    internal const string InterceptorsNamespace = "Bit.SourceGenerators.Generated";

    private const string DependencyInjectionNamespace = "global::Microsoft.Extensions.DependencyInjection";
    private const string AbstractionsAssemblyName = "Microsoft.Extensions.DependencyInjection.Abstractions";

    private static readonly HashSet<string> MethodNames = new(StringComparer.Ordinal)
    {
        "AddSingleton", "AddScoped", "AddTransient", "TryAddSingleton", "TryAddScoped", "TryAddTransient"
    };

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var interceptorsEnabled = context.ParseOptionsProvider.Select(static (options, _) => AreInterceptorsEnabled(options));

        var registrations = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => IsCandidate(node),
                transform: static (ctx, ct) => DescribeRegistration(ctx, ct))
            .Where(static r => r is not null)
            .Select(static (r, _) => r!.Value);

        context.RegisterSourceOutput(registrations.Collect().Combine(interceptorsEnabled), static (spc, input) => Execute(spc, input.Left, input.Right));
    }

    /// <summary>
    /// An interceptor in a namespace the project hasn't listed in InterceptorsNamespaces fails the build, so nothing is
    /// written then - as in a project that references the generator as a project rather than through its package.
    /// </summary>
    private static bool AreInterceptorsEnabled(ParseOptions options)
    {
        if (options is not CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp12 } csharpOptions) return false;

        return IsListed("InterceptorsNamespaces") || IsListed("InterceptorsPreviewNamespaces");

        bool IsListed(string feature) =>
            csharpOptions.Features.TryGetValue(feature, out var namespaces) &&
            namespaces.Split(';').Select(n => n.Trim()).Any(n => n.Length > 0 &&
                (n == InterceptorsNamespace || InterceptorsNamespace.StartsWith(n + ".", StringComparison.Ordinal)));
    }

    private static bool IsCandidate(SyntaxNode node)
    {
        if (node is not InvocationExpressionSyntax { ArgumentList.Arguments.Count: <= 1 } invocation) return false;

        var name = invocation.Expression switch
        {
            MemberAccessExpressionSyntax memberAccess => memberAccess.Name,
            MemberBindingExpressionSyntax memberBinding => memberBinding.Name,
            SimpleNameSyntax simpleName => simpleName,
            _ => null
        };

        return name is GenericNameSyntax { TypeArgumentList.Arguments.Count: 1 or 2 } genericName &&
               MethodNames.Contains(genericName.Identifier.ValueText);
    }

    private static ServiceRegistration? DescribeRegistration(GeneratorSyntaxContext ctx, CancellationToken ct)
    {
        var invocation = (InvocationExpressionSyntax)ctx.Node;
        var model = ctx.SemanticModel;
        var compilation = model.Compilation;

        if (model.GetSymbolInfo(invocation, ct).Symbol is not IMethodSymbol method) return null;

        // only the overloads that take nothing but the service collection
        var definition = (method.ReducedFrom ?? method).OriginalDefinition;
        var isTryAdd = definition.Name.StartsWith("TryAdd", StringComparison.Ordinal);
        var expectedContainingType = isTryAdd
            ? "Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions"
            : "Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions";

        if (MethodNames.Contains(definition.Name) is false ||
            definition.ContainingType?.ToDisplayString() != expectedContainingType ||
            definition.ContainingAssembly?.Name != AbstractionsAssemblyName ||
            definition.Parameters.Length != 1 ||
            definition.Parameters[0].Type.ToDisplayString() != "Microsoft.Extensions.DependencyInjection.IServiceCollection" ||
            method.TypeArguments.Length is not (1 or 2)) return null;

        var serviceType = method.TypeArguments[0];
        if (method.TypeArguments[method.TypeArguments.Length - 1] is not INamedTypeSymbol implementationType) return null;

        if (IsUsableType(serviceType, compilation) is false ||
            IsUsableType(implementationType, compilation) is false ||
            implementationType is not { TypeKind: TypeKind.Class, IsAbstract: false, IsStatic: false } ||
            HasBlockingAttribute(implementationType) ||
            IsInExpressionTree(invocation, model, ct)) return null;

        var parameters = GetConstructorParameters(implementationType, compilation);
        if (parameters is null) return null;

        var arguments = new List<string>();
        var usesValueTypeDefault = false;

        foreach (var parameter in parameters)
        {
            var argument = DescribeArgument(parameter, compilation, ref usesValueTypeDefault);
            if (argument is null) return null;
            arguments.Add(argument);
        }

        var location = model.GetInterceptableLocation(invocation, ct);
        if (location is null) return null;

        return new ServiceRegistration(
            MethodName: definition.Name,
            Lifetime: definition.Name.Substring(isTryAdd ? "TryAdd".Length : "Add".Length),
            IsTryAdd: isTryAdd,
            IsSelf: method.TypeArguments.Length == 1,
            ServiceType: serviceType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            ImplementationType: implementationType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            Arguments: new EquatableArray<string>(arguments),
            UsesValueTypeDefault: usesValueTypeDefault,
            LocationVersion: location.Version,
            LocationData: location.Data,
            // the file name alone, so the generated source doesn't depend on where the project sits
            LocationDisplay: location.GetDisplayLocation().Substring(location.GetDisplayLocation().LastIndexOfAny(['/', '\\']) + 1));
    }

    private readonly record struct ConstructorParameter(
        ITypeSymbol Type,
        RefKind RefKind,
        ImmutableArray<AttributeData> Attributes,
        bool IsOptional,
        bool HasDefaultValue,
        object? DefaultValue);

    /// <summary>
    /// The parameters of the one public constructor the container would call, or null when it would choose among several at
    /// runtime, or when the constructor can't be called from here as it is.
    /// </summary>
    private static List<ConstructorParameter>? GetConstructorParameters(INamedTypeSymbol implementationType, Compilation compilation)
    {
        var publicConstructors = implementationType.InstanceConstructors.Where(c => c.DeclaredAccessibility is Accessibility.Public).ToList();

        // Another generator can add a constructor to a partial class, out of this one's sight. The only one known is
        // AutoInjectSourceGenerator's, which replaces the implicit parameterless constructor.
        var isPartial = implementationType.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax declaration &&
                                                                              declaration.Modifiers.Any(m => m.IsKind(SyntaxKind.PartialKeyword)));
        if (isPartial)
        {
            var autoInjectParameters = AutoInjectHelper.GetGeneratedConstructorParameters(implementationType, compilation.GetTypeByMetadataName(AutoInjectHelper.AutoInjectAttributeFullName));
            if (autoInjectParameters is null || publicConstructors.Any(c => c.IsImplicitlyDeclared is false) || HasRequiredMembers(implementationType)) return null;

            return [.. autoInjectParameters.Select(p => new ConstructorParameter(p.Type, RefKind.None, [], IsOptional: p.IsNullable, HasDefaultValue: p.IsNullable, DefaultValue: null))];
        }

        if (publicConstructors.Count != 1) return null;

        var constructor = publicConstructors[0];

        if (HasBlockingAttribute(constructor) ||
            constructor.HasUnsupportedMetadata ||
            compilation.IsSymbolAccessibleWithin(constructor, compilation.Assembly) is false ||
            (HasRequiredMembers(implementationType) && constructor.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute") is false)) return null;

        return [.. constructor.Parameters.Select(p => new ConstructorParameter(p.Type, p.RefKind, p.GetAttributes(), p.IsOptional, p.HasExplicitDefaultValue, p.HasExplicitDefaultValue ? p.ExplicitDefaultValue : null))];
    }

    /// <summary>
    /// The expression that resolves a constructor parameter the way the container does: a keyed service for
    /// [FromKeyedServices] with a key, the parameter's default value when nothing is registered and it has one, and a
    /// required service otherwise. Null when the parameter can't be resolved exactly that way here.
    /// </summary>
    private static string? DescribeArgument(ConstructorParameter parameter, Compilation compilation, ref bool usesValueTypeDefault)
    {
        var type = parameter.Type;

        if (parameter.RefKind is not RefKind.None || IsUsableType(type, compilation) is false) return null;

        string? key = null;

        foreach (var attribute in parameter.Attributes)
        {
            var attributeName = attribute.AttributeClass?.ToDisplayString();

            // the service key of a keyed registration, which this generator never intercepts
            if (attributeName == "Microsoft.Extensions.DependencyInjection.ServiceKeyAttribute") return null;

            if (attributeName == "Microsoft.Extensions.DependencyInjection.FromKeyedServicesAttribute")
            {
                // FromKeyedServices() inherits the key of the service being built, which is none here, and a null key is none
                if (attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].IsNull is false)
                {
                    key = FormatConstant(attribute.ConstructorArguments[0], compilation);
                    if (key is null) return null;
                }
                else if (attribute.ConstructorArguments.Length > 1) return null;
            }
            else if (attribute.AttributeClass is not null && InheritsFrom(attribute.AttributeClass, "Microsoft.Extensions.DependencyInjection.FromKeyedServicesAttribute"))
            {
                return null;
            }
        }

        // an [Optional] parameter without a default value has none for the container either, which then refuses it
        if (parameter.IsOptional && parameter.HasDefaultValue is false) return null;

        var typeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var isNullable = type.IsReferenceType || type.OriginalDefinition.SpecialType is SpecialType.System_Nullable_T;

        if (parameter.HasDefaultValue is false)
        {
            return key is null
                ? $"{DependencyInjectionNamespace}.ServiceProviderServiceExtensions.GetRequiredService<{typeName}>(sp)"
                : $"{DependencyInjectionNamespace}.ServiceProviderKeyedServiceExtensions.GetRequiredKeyedService<{typeName}>(sp, {key})";
        }

        var defaultValue = FormatDefaultValue(type, parameter.DefaultValue);
        if (defaultValue is null) return null;

        if (isNullable)
        {
            var service = key is null
                ? $"{DependencyInjectionNamespace}.ServiceProviderServiceExtensions.GetService<{typeName}>(sp)"
                : $"{DependencyInjectionNamespace}.ServiceProviderKeyedServiceExtensions.GetKeyedService<{typeName}>(sp, {key})";

            return parameter.DefaultValue is null ? service : $"({service} ?? {defaultValue})";
        }

        // GetService<T>() unboxes null for a struct, so a struct's default goes through a helper
        if (key is not null) return null;

        usesValueTypeDefault = true;
        return $"GetServiceOrDefault<{typeName}>(sp, {defaultValue})";
    }

    private static string? FormatDefaultValue(ITypeSymbol type, object? value)
    {
        if (value is null) return "default";

        var targetType = type.OriginalDefinition.SpecialType is SpecialType.System_Nullable_T
            ? ((INamedTypeSymbol)type).TypeArguments[0]
            : type;

        if (targetType is INamedTypeSymbol { TypeKind: TypeKind.Enum })
        {
            var number = FormatNumber(value);
            return number is null ? null : $"({targetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})({number})";
        }

        return FormatPrimitive(value);
    }

    private static string? FormatConstant(TypedConstant constant, Compilation compilation)
    {
        switch (constant.Kind)
        {
            case TypedConstantKind.Primitive:
                return constant.Value is null ? null : FormatPrimitive(constant.Value);
            case TypedConstantKind.Enum:
                var number = constant.Value is null ? null : FormatNumber(constant.Value);
                return number is null || constant.Type is null || IsUsableType(constant.Type, compilation) is false
                    ? null
                    : $"({constant.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})({number})";
            case TypedConstantKind.Type:
                return constant.Value is INamedTypeSymbol { IsUnboundGenericType: false } type && IsUsableType(type, compilation)
                    ? $"typeof({type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})"
                    : null;
            default:
                return null;
        }
    }

    private static string? FormatPrimitive(object value)
    {
        return value switch
        {
            string s => SymbolDisplay.FormatLiteral(s, quote: true),
            char c => SymbolDisplay.FormatLiteral(c, quote: true),
            bool b => b ? "true" : "false",
            _ => FormatNumber(value)
        };
    }

    private static string? FormatNumber(object value)
    {
        return value switch
        {
            int i => $"(int)({i.ToString(CultureInfo.InvariantCulture)})",
            uint u => $"{u.ToString(CultureInfo.InvariantCulture)}U",
            long l => $"({l.ToString(CultureInfo.InvariantCulture)}L)",
            ulong ul => $"{ul.ToString(CultureInfo.InvariantCulture)}UL",
            short s => $"(short)({s.ToString(CultureInfo.InvariantCulture)})",
            ushort us => $"(ushort)({us.ToString(CultureInfo.InvariantCulture)})",
            byte b => $"(byte)({b.ToString(CultureInfo.InvariantCulture)})",
            sbyte sb => $"(sbyte)({sb.ToString(CultureInfo.InvariantCulture)})",
            float f when float.IsNaN(f) => "float.NaN",
            float f when float.IsPositiveInfinity(f) => "float.PositiveInfinity",
            float f when float.IsNegativeInfinity(f) => "float.NegativeInfinity",
            float f => $"({f.ToString("R", CultureInfo.InvariantCulture)}F)",
            double d when double.IsNaN(d) => "double.NaN",
            double d when double.IsPositiveInfinity(d) => "double.PositiveInfinity",
            double d when double.IsNegativeInfinity(d) => "double.NegativeInfinity",
            double d => $"({d.ToString("R", CultureInfo.InvariantCulture)}D)",
            decimal m => $"({m.ToString(CultureInfo.InvariantCulture)}M)",
            _ => null
        };
    }

    /// <summary>
    /// A type the generated code can name: no type parameter, nothing private to another type or file, nothing a generic
    /// argument can't be.
    /// </summary>
    private static bool IsUsableType(ITypeSymbol type, Compilation compilation)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                return IsUsableType(array.ElementType, compilation);
            case INamedTypeSymbol named:
                if (named.TypeKind is TypeKind.Error || named.IsRefLikeType || named.IsAnonymousType || named.IsUnboundGenericType ||
                    HasBlockingAttribute(named) || compilation.IsSymbolAccessibleWithin(named, compilation.Assembly) is false) return false;

                for (var current = named; current is not null; current = current.ContainingType)
                {
                    if (current.IsFileLocal) return false;
                }

                return named.TypeArguments.All(t => IsUsableType(t, compilation));
            default:
                // type parameters, pointers, function pointers, dynamic
                return false;
        }
    }

    /// <summary>
    /// What makes a call from the generated code fail or warn where the container's reflection doesn't: an obsolete error,
    /// an experimental API, or an API that warns under trimming or AOT.
    /// </summary>
    private static bool HasBlockingAttribute(ISymbol symbol)
    {
        for (var current = symbol; current is not null and not INamespaceSymbol; current = current.ContainingSymbol)
        {
            foreach (var attribute in current.GetAttributes())
            {
                switch (attribute.AttributeClass?.ToDisplayString())
                {
                    case "System.ObsoleteAttribute" when attribute.ConstructorArguments.Length > 1 && attribute.ConstructorArguments[1].Value is true:
                    case "System.Diagnostics.CodeAnalysis.ExperimentalAttribute":
                    case "System.Diagnostics.CodeAnalysis.RequiresUnreferencedCodeAttribute":
                    case "System.Diagnostics.CodeAnalysis.RequiresDynamicCodeAttribute":
                    case "System.Diagnostics.CodeAnalysis.RequiresAssemblyFilesAttribute":
                        return true;
                }
            }
        }

        return symbol.ContainingAssembly?.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.ExperimentalAttribute") is true;
    }

    private static bool HasRequiredMembers(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers().Any(m => m is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true })) return true;
        }

        return false;
    }

    private static bool InheritsFrom(INamedTypeSymbol type, string baseTypeName)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.ToDisplayString() == baseTypeName) return true;
        }

        return false;
    }

    private static bool IsInExpressionTree(InvocationExpressionSyntax invocation, SemanticModel model, CancellationToken ct)
    {
        for (var node = invocation.Parent; node is not null; node = node.Parent)
        {
            if (node is AnonymousFunctionExpressionSyntax function &&
                model.GetTypeInfo(function, ct).ConvertedType is INamedTypeSymbol convertedType &&
                InheritsFrom(convertedType, "System.Linq.Expressions.LambdaExpression"))
                return true;
        }

        return false;
    }

    private static void Execute(SourceProductionContext spc, ImmutableArray<ServiceRegistration> registrations, bool interceptorsEnabled)
    {
        if (interceptorsEnabled is false || registrations.IsEmpty) return;

        var interceptors = new StringBuilder();
        var usesValueTypeDefault = false;
        var index = 0;

        foreach (var group in registrations
                     .GroupBy(r => (r.MethodName, r.IsSelf, r.ServiceType, r.ImplementationType))
                     .OrderBy(g => g.Key.MethodName, StringComparer.Ordinal)
                     .ThenBy(g => g.Key.ServiceType, StringComparer.Ordinal)
                     .ThenBy(g => g.Key.ImplementationType, StringComparer.Ordinal))
        {
            var registration = group.First();
            usesValueTypeDefault |= registration.UsesValueTypeDefault;

            foreach (var call in group.OrderBy(r => r.LocationDisplay, StringComparer.Ordinal))
            {
                interceptors.AppendLine($"        [global::System.Runtime.CompilerServices.InterceptsLocation({call.LocationVersion}, {SymbolDisplay.FormatLiteral(call.LocationData, quote: true)})] // {call.LocationDisplay}");
            }

            var factory = registration.Arguments.Length == 0
                ? $"static sp => new {registration.ImplementationType}()"
                : $"static sp => new {registration.ImplementationType}({string.Join(",", registration.Arguments.Select(a => $"\n                {a}"))})";

            var serviceCollection = $"{DependencyInjectionNamespace}.IServiceCollection";

            if (registration.IsTryAdd)
            {
                var registrationCall = registration.IsSelf
                    ? $"{DependencyInjectionNamespace}.Extensions.ServiceCollectionDescriptorExtensions.{registration.MethodName}<{registration.ServiceType}>(services, {factory})"
                    // the descriptor's factory returns the implementation type, as ServiceDescriptor.Describe(..., implementationType) names it
                    : $"{DependencyInjectionNamespace}.Extensions.ServiceCollectionDescriptorExtensions.TryAdd(services, {DependencyInjectionNamespace}.ServiceDescriptor.{registration.Lifetime}<{registration.ServiceType}, {registration.ImplementationType}>({factory}))";

                interceptors.AppendLine($"        public static void {registration.MethodName}{index}(this {serviceCollection} services)");
                interceptors.AppendLine("        {");
                interceptors.AppendLine($"            {registrationCall};");
                interceptors.AppendLine("        }");
            }
            else
            {
                var typeArguments = registration.IsSelf ? registration.ServiceType : $"{registration.ServiceType}, {registration.ImplementationType}";

                interceptors.AppendLine($"        public static {serviceCollection} {registration.MethodName}{index}(this {serviceCollection} services)");
                interceptors.AppendLine("        {");
                interceptors.AppendLine($"            return {DependencyInjectionNamespace}.ServiceCollectionServiceExtensions.{registration.MethodName}<{typeArguments}>(services, {factory});");
                interceptors.AppendLine("        }");
            }

            interceptors.AppendLine();
            index++;
        }

        if (usesValueTypeDefault)
        {
            interceptors.AppendLine("        private static T GetServiceOrDefault<T>(global::System.IServiceProvider sp, T defaultValue) where T : struct");
            interceptors.AppendLine("        {");
            interceptors.AppendLine("            return sp.GetService(typeof(T)) is T service ? service : defaultValue;");
            interceptors.AppendLine("        }");
        }

        var source = $@"// <auto-generated/>
#nullable disable
#pragma warning disable CS0612, CS0618

namespace System.Runtime.CompilerServices
{{
    [global::System.AttributeUsage(global::System.AttributeTargets.Method, AllowMultiple = true)]
    file sealed class InterceptsLocationAttribute : global::System.Attribute
    {{
        public InterceptsLocationAttribute(int version, string data)
        {{
        }}
    }}
}}

namespace {InterceptorsNamespace}
{{
    [global::System.CodeDom.Compiler.GeneratedCode(""Bit.SourceGenerators"", ""{BitSourceGeneratorUtil.GetPackageVersion()}"")]
    [global::System.Diagnostics.DebuggerNonUserCode]
    [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    file static class ServiceFactoryInterceptors
    {{
{interceptors.ToString().TrimEnd()}
    }}
}}
";

        spc.AddSource("ServiceFactories.g.cs", SourceText.From(source, Encoding.UTF8));
    }
}
