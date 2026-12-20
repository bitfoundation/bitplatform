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
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Bit.SourceGenerators;

/// <summary>
/// Intercepts the project's own AddSingleton/AddScoped/AddTransient&lt;TService(, TImplementation)&gt;() calls and their TryAdd
/// forms. Where Microsoft.Extensions.DependencyInjection would build the service through reflection (Blazor WebAssembly,
/// iOS, Native AOT: wherever dynamic code isn't compiled), the call registers the same service with a factory that calls its
/// constructor; elsewhere it registers it by type as written. A factory resolves each constructor parameter the way the
/// container would, and throws on a circular dependency as it does; a call whose result the container could build
/// differently is left alone.
/// </summary>
[Generator]
public class ServiceFactorySourceGenerator : IIncrementalGenerator
{
    internal const string InterceptorsNamespace = "Bit.SourceGenerators.Generated";

    // The MSBuild property that turns the generator off: <BitServiceFactories>false</BitServiceFactories>.
    internal const string OptOutProperty = "build_property.BitServiceFactories";

    private const string DependencyInjectionNamespace = "global::Microsoft.Extensions.DependencyInjection";
    private const string AbstractionsAssemblyName = "Microsoft.Extensions.DependencyInjection.Abstractions";

    private static readonly HashSet<string> MethodNames = new(StringComparer.Ordinal)
    {
        "AddSingleton", "AddScoped", "AddTransient", "TryAddSingleton", "TryAddScoped", "TryAddTransient"
    };

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var isEnabled = context.ParseOptionsProvider
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Combine(context.CompilationProvider.Select(static (compilation, _) => HasRuntimeSupport(compilation)))
            .Select(static (input, _) => input.Right && IsOptedIn(input.Left.Right) && AreInterceptorsEnabled(input.Left.Left));

        var registrations = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => IsCandidate(node),
                transform: static (ctx, ct) => DescribeRegistration(ctx, ct))
            .Where(static r => r is not null)
            .Select(static (r, _) => r!.Value);

        context.RegisterSourceOutput(registrations.Collect().Combine(isEnabled), static (spc, input) => Execute(spc, input.Left, input.Right));
    }

    private static bool IsOptedIn(AnalyzerConfigOptionsProvider options)
    {
        return options.GlobalOptions.TryGetValue(OptOutProperty, out var value) is false ||
               string.Equals(value.Trim(), "false", StringComparison.OrdinalIgnoreCase) is false;
    }

    /// <summary>
    /// The generated code asks the runtime whether the container compiles its services
    /// (RuntimeFeature.IsDynamicCodeCompiled), and whether a service a factory returned null for is registered
    /// (IServiceProviderIsService): a project that targets a framework without them gets nothing.
    /// </summary>
    private static bool HasRuntimeSupport(Compilation compilation)
    {
        return compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.RuntimeFeature")?.GetMembers("IsDynamicCodeCompiled").IsEmpty is false &&
               compilation.GetTypeByMetadataName("Microsoft.Extensions.DependencyInjection.IServiceProviderIsService") is not null;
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

        var implementationTypeName = implementationType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var arguments = new List<string>();
        var argumentTypes = new List<string>();
        var usesKeys = false;

        foreach (var parameter in parameters)
        {
            var argument = DescribeArgument(parameter, implementationTypeName, compilation, ref usesKeys);
            if (argument is null) return null;
            arguments.Add(argument);
            argumentTypes.Add(parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
        }

        var location = model.GetInterceptableLocation(invocation, ct);
        if (location is null) return null;

        return new ServiceRegistration(
            MethodName: definition.Name,
            Lifetime: definition.Name.Substring(isTryAdd ? "TryAdd".Length : "Add".Length),
            IsTryAdd: isTryAdd,
            IsSelf: method.TypeArguments.Length == 1,
            ServiceType: serviceType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            ImplementationType: implementationTypeName,
            Arguments: new EquatableArray<string>(arguments),
            ArgumentTypes: new EquatableArray<string>(argumentTypes),
            UsesKeys: usesKeys,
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
    /// required service otherwise - with a registered service whose factory returned null passed on as null, as the container
    /// passes it. Null when the parameter can't be resolved exactly that way here.
    /// </summary>
    private static string? DescribeArgument(ConstructorParameter parameter, string implementationTypeName, Compilation compilation, ref bool usesKeys)
    {
        var type = parameter.Type;

        if (parameter.RefKind is not RefKind.None || IsUsableType(type, compilation) is false) return null;

        string? key = null;

        foreach (var attribute in parameter.Attributes)
        {
            var attributeName = attribute.AttributeClass?.ToDisplayString();

            // A default value C# doesn't count without [Optional], which reflection, and so the container, reads all the same
            if (parameter.IsOptional is false && attribute.AttributeClass is not null &&
                (attributeName is "System.Runtime.InteropServices.DefaultParameterValueAttribute" or "System.Runtime.CompilerServices.DecimalConstantAttribute" ||
                 InheritsFrom(attribute.AttributeClass, "System.Runtime.CompilerServices.CustomConstantAttribute"))) return null;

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

        if (key is not null)
        {
            if (compilation.GetTypeByMetadataName("Microsoft.Extensions.DependencyInjection.IKeyedServiceProvider") is null ||
                compilation.GetTypeByMetadataName("Microsoft.Extensions.DependencyInjection.IServiceProviderIsKeyedService") is null) return null;

            // The container's own services, which IServiceProviderIsKeyedService before version 11 says are registered under
            // any key, though nothing is: the helpers would take that for a registered factory that returned null and pass
            // null on where the container refuses the parameter.
            if (IsBuiltInService(type, compilation)) return null;

            usesKeys = true;
        }

        // an [Optional] parameter without a default value has none for the container either, which then refuses it
        if (parameter.IsOptional && parameter.HasDefaultValue is false) return null;

        // nor can it turn a default value into a native int (nint n = 5)
        var underlyingType = type.OriginalDefinition.SpecialType is SpecialType.System_Nullable_T ? ((INamedTypeSymbol)type).TypeArguments[0] : type;
        if (parameter.HasDefaultValue && underlyingType.SpecialType is SpecialType.System_IntPtr or SpecialType.System_UIntPtr) return null;

        var typeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

        if (parameter.HasDefaultValue is false)
        {
            return key is null
                ? $"Required<{typeName}>(sp, typeof({implementationTypeName}))"
                : $"RequiredKeyed<{typeName}>(sp, {key}, typeof({implementationTypeName}))";
        }

        // a default of default (null, 0, default(TStruct)) is what a registered null gives too: nothing to tell apart
        if (parameter.DefaultValue is null)
        {
            return key is null
                ? $"OptionalOrDefault<{typeName}>(sp)"
                : $"OptionalKeyedOrDefault<{typeName}>(sp, {key})";
        }

        var defaultValue = FormatDefaultValue(type, parameter.DefaultValue);
        if (defaultValue is null) return null;

        return key is null
            ? $"Optional<{typeName}>(sp, {defaultValue})"
            : $"OptionalKeyed<{typeName}>(sp, {key}, {defaultValue})";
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
                    HasBlockingAttribute(named) || compilation.IsSymbolAccessibleWithin(named, compilation.Assembly) is false ||
                    HasStaticAbstractMembers(named)) return false;

                // a type nested in a generic one carries the outer type's arguments too: Owner<T>.Service names T
                for (var current = named; current is not null; current = current.ContainingType)
                {
                    if (current.IsFileLocal || current.TypeArguments.All(t => IsUsableType(t, compilation)) is false) return false;
                }

                return true;
            default:
                // type parameters, pointers, function pointers, dynamic
                return false;
        }
    }

    private static bool HasBlockingAttribute(ISymbol symbol) => BitSourceGeneratorUtil.HasBlockingAttribute(symbol);

    // an interface with a static abstract member (INamed, IParsable<int>) can't be a type argument of the helpers here (CS8920)
    private static bool HasStaticAbstractMembers(INamedTypeSymbol type)
    {
        return type.TypeKind is TypeKind.Interface &&
               new[] { type }.Concat(type.AllInterfaces).Any(i => i.GetMembers().Any(m => m.IsStatic && m.IsAbstract));
    }

    private static bool HasRequiredMembers(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers().Any(m => m is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true })) return true;
        }

        return false;
    }

    // the services the container provides without a registration of its own (CallSiteFactory.IsService)
    private static readonly string[] BuiltInServices =
    [
        "System.IServiceProvider",
        "Microsoft.Extensions.DependencyInjection.IServiceScopeFactory",
        "Microsoft.Extensions.DependencyInjection.IServiceProviderIsService",
        "Microsoft.Extensions.DependencyInjection.IServiceProviderIsKeyedService",
    ];

    private static bool IsBuiltInService(ITypeSymbol type, Compilation compilation)
    {
        return BuiltInServices.Any(name => compilation.GetTypeByMetadataName(name) is { } builtIn && SymbolEqualityComparer.Default.Equals(type, builtIn));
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

    private static void Execute(SourceProductionContext spc, ImmutableArray<ServiceRegistration> registrations, bool isEnabled)
    {
        if (isEnabled is false || registrations.IsEmpty) return;

        var members = new StringBuilder();
        var usedNames = new HashSet<string>(StringComparer.Ordinal);
        var factoryNames = new Dictionary<(string ServiceType, string ImplementationType, string Lifetime), string>();
        var usesKeys = false;

        foreach (var group in registrations
                     .GroupBy(r => (r.MethodName, r.IsSelf, r.ServiceType, r.ImplementationType))
                     .OrderBy(g => g.Key.MethodName, StringComparer.Ordinal)
                     .ThenBy(g => g.Key.IsSelf)
                     .ThenBy(g => g.Key.ServiceType, StringComparer.Ordinal)
                     .ThenBy(g => g.Key.ImplementationType, StringComparer.Ordinal))
        {
            var registration = group.First();
            usesKeys |= registration.UsesKeys;

            if (factoryNames.TryGetValue((registration.ServiceType, registration.ImplementationType, registration.Lifetime), out var factory) is false)
            {
                factory = UniqueName("Create", $"{registration.ServiceType}|{registration.ImplementationType}|{registration.Lifetime}", usedNames);
                factoryNames.Add((registration.ServiceType, registration.ImplementationType, registration.Lifetime), factory);
                AppendFactory(members, factory, registration);
            }

            foreach (var call in group.OrderBy(r => r.LocationDisplay, StringComparer.Ordinal).ThenBy(r => r.LocationData, StringComparer.Ordinal))
            {
                members.AppendLine($"        [global::System.Runtime.CompilerServices.InterceptsLocation({call.LocationVersion}, {SymbolDisplay.FormatLiteral(call.LocationData, quote: true)})] // {call.LocationDisplay}");
            }

            // named after what it registers rather than numbered, so a registration added to the project leaves the names
            // of the others, and hot reload's view of them, as they were
            var name = UniqueName(registration.MethodName, $"{registration.MethodName}|{registration.IsSelf}|{registration.ServiceType}|{registration.ImplementationType}", usedNames);
            AppendInterceptor(members, name, factory, registration);
            members.AppendLine();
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
{members.ToString().TrimEnd()}

{Helpers}{(usesKeys ? KeyedHelpers : string.Empty)}
    }}
}}
";

        spc.AddSource("ServiceFactories.g.cs", SourceText.From(source, Encoding.UTF8));
    }

    private static void AppendFactory(StringBuilder members, string name, ServiceRegistration registration)
    {
        members.AppendLine($"        private static {registration.ImplementationType} {name}(global::System.IServiceProvider sp)");
        members.AppendLine("        {");

        if (registration.Arguments.Length == 0)
        {
            members.AppendLine($"            return new {registration.ImplementationType}();");
            members.AppendLine("        }");
            members.AppendLine();
            return;
        }

        // The container sees no further than a factory, so a constructor cycle through factories would recurse until the
        // stack runs out; the guard throws the container's own exception instead. It goes by registration, not by service
        // (a decorator that takes another registration of its own service type is no cycle), and it covers resolving the
        // constructor's parameters only: what the constructor's body resolves is the constructor's business, as it is
        // when the container calls it.
        for (var i = 0; i < registration.ArgumentTypes.Length; i++)
        {
            members.AppendLine($"            {registration.ArgumentTypes[i]} argument{i};");
        }

        // the parameter being resolved, so only the root provider's refusal of that very service is put the container's way,
        // and not one a constructor's body further down met
        var tracksArgument = registration.Lifetime is "Singleton" or "Transient";
        if (tracksArgument) members.AppendLine("            global::System.Type argumentType = null;");

        members.AppendLine();
        members.AppendLine($"            var depth = Enter(typeof({registration.ServiceType}), typeof({registration.ImplementationType}), sp);");
        members.AppendLine("            try");
        members.AppendLine("            {");

        for (var i = 0; i < registration.Arguments.Length; i++)
        {
            if (tracksArgument) members.AppendLine($"                argumentType = typeof({registration.ArgumentTypes[i]});");
            members.AppendLine($"                argument{i} = {registration.Arguments[i]};");
        }

        members.AppendLine("            }");

        // ValidateScopes reads a registration by type up front and names what it finds; a factory meets the scoped service
        // only as the root provider refuses it, and says it the way the container would have
        switch (registration.Lifetime)
        {
            case "Singleton":
                members.AppendLine("            catch (global::System.InvalidOperationException exception) when (ScopedFromRoot(exception, argumentType) is { } scoped)");
                members.AppendLine("            {");
                members.AppendLine($"                throw new global::System.InvalidOperationException($\"Cannot consume scoped service '{{ScopedItem(scoped, sp)}}' from singleton '{{typeof({registration.ServiceType})}}'.\", exception);");
                members.AppendLine("            }");
                break;
            case "Transient":
                members.AppendLine("            catch (global::System.InvalidOperationException exception) when (ScopedFromRoot(exception, argumentType) is { } scoped)");
                members.AppendLine("            {");
                members.AppendLine($"                throw new global::System.InvalidOperationException($\"Cannot resolve '{{typeof({registration.ServiceType})}}' from root provider because it requires scoped service '{{scoped}}'.\", exception);");
                members.AppendLine("            }");
                break;
        }

        members.AppendLine("            finally");
        members.AppendLine("            {");
        members.AppendLine("                Exit(depth);");
        members.AppendLine("            }");
        members.AppendLine();

        // the registrations this one is an argument of are set aside while its constructor's body runs, and put back after
        members.AppendLine("            var ancestors = SetAncestorsAside();");
        members.AppendLine("            try");
        members.AppendLine("            {");
        members.AppendLine($"                return new {registration.ImplementationType}({string.Join(", ", Enumerable.Range(0, registration.Arguments.Length).Select(i => $"argument{i}"))});");
        members.AppendLine("            }");
        members.AppendLine("            finally");
        members.AppendLine("            {");
        members.AppendLine("                resolving = ancestors;");
        members.AppendLine("            }");
        members.AppendLine("        }");
        members.AppendLine();
    }

    private static void AppendInterceptor(StringBuilder members, string name, string factory, ServiceRegistration registration)
    {
        var serviceCollection = $"{DependencyInjectionNamespace}.IServiceCollection";
        var typeArguments = registration.IsSelf ? registration.ServiceType : $"{registration.ServiceType}, {registration.ImplementationType}";
        var original = registration.IsTryAdd
            ? $"{DependencyInjectionNamespace}.Extensions.ServiceCollectionDescriptorExtensions.{registration.MethodName}<{typeArguments}>(services)"
            : $"{DependencyInjectionNamespace}.ServiceCollectionServiceExtensions.{registration.MethodName}<{typeArguments}>(services)";

        if (registration.IsTryAdd)
        {
            var withFactory = registration.IsSelf
                ? $"{DependencyInjectionNamespace}.Extensions.ServiceCollectionDescriptorExtensions.{registration.MethodName}<{registration.ServiceType}>(services, {factory})"
                // the descriptor's factory returns the implementation type, as ServiceDescriptor.Describe(..., implementationType) names it
                : $"{DependencyInjectionNamespace}.Extensions.ServiceCollectionDescriptorExtensions.TryAdd(services, {DependencyInjectionNamespace}.ServiceDescriptor.{registration.Lifetime}<{registration.ServiceType}, {registration.ImplementationType}>({factory}))";

            members.AppendLine($"        public static void {name}(this {serviceCollection} services)");
            members.AppendLine("        {");
            members.AppendLine("            if (UsesFactories())");
            members.AppendLine("            {");
            members.AppendLine($"                {withFactory};");
            members.AppendLine("            }");
            members.AppendLine("            else");
            members.AppendLine("            {");
            members.AppendLine($"                {original};");
            members.AppendLine("            }");
            members.AppendLine("        }");
        }
        else
        {
            members.AppendLine($"        public static {serviceCollection} {name}(this {serviceCollection} services)");
            members.AppendLine("        {");
            members.AppendLine("            return UsesFactories()");
            members.AppendLine($"                ? {DependencyInjectionNamespace}.ServiceCollectionServiceExtensions.{registration.MethodName}<{typeArguments}>(services, {factory})");
            members.AppendLine($"                : {original};");
            members.AppendLine("        }");
        }
    }

    /// <summary>
    /// A name made of a prefix and a hash of what it stands for, which stays the same from one build to the next.
    /// </summary>
    private static string UniqueName(string prefix, string identity, HashSet<string> usedNames)
    {
        // FNV-1a: string.GetHashCode differs from one process to the next
        var hash = 2166136261u;
        foreach (var c in identity)
        {
            hash = unchecked((hash ^ c) * 16777619u);
        }

        var name = $"{prefix}_{hash.ToString("x8", CultureInfo.InvariantCulture)}";
        for (var suffix = 2; usedNames.Add(name) is false; suffix++)
        {
            name = $"{prefix}_{hash.ToString("x8", CultureInfo.InvariantCulture)}_{suffix}";
        }

        return name;
    }

    private const string Helpers = @"        // Microsoft.Extensions.DependencyInjection builds services through reflection exactly when this holds, and compiles
        // them otherwise: there the registration by type is kept, with what ValidateOnBuild and ImplementationType give.
        private static bool UsesFactories()
        {
            return global::System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeCompiled is false ||
                   (global::System.AppContext.TryGetSwitch(""Microsoft.Extensions.DependencyInjection.DisableDynamicEngine"", out var disabled) && disabled);
        }

        private static T Required<T>(global::System.IServiceProvider sp, global::System.Type implementationType)
        {
            var service = sp.GetService(typeof(T));
            if (service is not null) return (T)service;

            // registered, by a factory that returned null: the container hands the constructor that null
            if (IsService(sp, typeof(T))) return default;

            throw new global::System.InvalidOperationException($""Unable to resolve service for type '{typeof(T)}' while attempting to activate '{implementationType}'."");
        }

        private static T Optional<T>(global::System.IServiceProvider sp, T defaultValue)
        {
            var service = sp.GetService(typeof(T));
            if (service is not null) return (T)service;

            return IsService(sp, typeof(T)) ? default : defaultValue;
        }

        private static T OptionalOrDefault<T>(global::System.IServiceProvider sp)
        {
            return sp.GetService(typeof(T)) is { } service ? (T)service : default;
        }

        // The scoped service the root provider refused as it was asked for the argument, as its message names it, or as a
        // factory under it said so; null for anything else, such as what a constructor's body resolved from the root.
        private static string ScopedFromRoot(global::System.InvalidOperationException exception, global::System.Type argumentType)
        {
            const string resolve = ""Cannot resolve scoped service '"";
            const string fromRoot = ""' from root provider."";
            const string resolveService = ""Cannot resolve '"";
            const string requires = ""' from root provider because it requires scoped service '"";

            var message = exception.Message;
            var argument = argumentType?.ToString();

            if (message.StartsWith(resolve, global::System.StringComparison.Ordinal) && message.EndsWith(fromRoot, global::System.StringComparison.Ordinal))
            {
                var scoped = message.Substring(resolve.Length, message.Length - resolve.Length - fromRoot.Length);
                return scoped == argument ? scoped : null;
            }

            var index = message.IndexOf(requires, global::System.StringComparison.Ordinal);

            return message.StartsWith(resolveService, global::System.StringComparison.Ordinal) && index > resolveService.Length && message.EndsWith(""'."", global::System.StringComparison.Ordinal) &&
                   message.Substring(resolveService.Length, index - resolveService.Length) == argument
                ? message.Substring(index + requires.Length, message.Length - index - requires.Length - 2)
                : null;
        }

        // A singleton's message names the service of an IEnumerable<T> that is scoped, as the container's scope validation
        // reaches it from version 9 on; the root provider, and earlier versions, name the IEnumerable<T>.
        private static string ScopedItem(string scoped, global::System.IServiceProvider sp)
        {
            const string enumerable = ""System.Collections.Generic.IEnumerable`1["";

            var container = sp.GetType().Assembly.GetName();
            if (container.Name != ""Microsoft.Extensions.DependencyInjection"" || container.Version is null || container.Version.Major < 9) return scoped;

            return scoped.StartsWith(enumerable, global::System.StringComparison.Ordinal) && scoped.EndsWith(""]"", global::System.StringComparison.Ordinal)
                ? scoped.Substring(enumerable.Length, scoped.Length - enumerable.Length - 1)
                : scoped;
        }

        private static bool IsService(global::System.IServiceProvider sp, global::System.Type serviceType)
        {
            return sp.GetService(typeof(global::Microsoft.Extensions.DependencyInjection.IServiceProviderIsService)) is global::Microsoft.Extensions.DependencyInjection.IServiceProviderIsService isService &&
                   isService.IsService(serviceType);
        }

        // the registrations whose factories are building on this thread, outermost first, with the provider each was built by
        [global::System.ThreadStatic]
        private static global::System.Collections.Generic.List<(global::System.Type Service, global::System.Type Implementation, global::System.IServiceProvider Provider)> resolving;

        private static int Enter(global::System.Type serviceType, global::System.Type implementationType, global::System.IServiceProvider sp)
        {
            var chain = resolving ??= new global::System.Collections.Generic.List<(global::System.Type Service, global::System.Type Implementation, global::System.IServiceProvider Provider)>();

            for (var index = 0; index < chain.Count; index++)
            {
                // a registration of another container, one a factory here builds and resolves from, or of another scope, is
                // another activation
                if (chain[index].Service != serviceType || chain[index].Implementation != implementationType || IsSameActivation(chain[index].Provider, sp) is false) continue;

                // the container's message: the service, then the path from the outermost one, each service with its
                // implementation when it differs
                var path = new global::System.Text.StringBuilder();
                for (var i = 0; i < chain.Count; i++)
                {
                    if (IsSameActivation(chain[i].Provider, sp) is false) continue;

                    path.Append(Display(chain[i].Service));
                    if (chain[i].Implementation != chain[i].Service) path.Append('(').Append(Display(chain[i].Implementation)).Append(')');
                    path.Append("" -> "");
                }

                path.Append(Display(serviceType));

                throw new global::System.InvalidOperationException($""A circular dependency was detected for the service of type '{Display(serviceType)}'.{(global::System.Environment.NewLine)}{path}"");
            }

            chain.Add((serviceType, implementationType, sp));
            return chain.Count - 1;
        }

        // a scope and the root of one container share their IServiceScopeFactory, which is the root
        private static bool IsSameContainer(global::System.IServiceProvider left, global::System.IServiceProvider right)
        {
            if (ReferenceEquals(left, right)) return true;

            var scopeFactory = typeof(global::Microsoft.Extensions.DependencyInjection.IServiceScopeFactory);
            return left.GetService(scopeFactory) is { } leftRoot && ReferenceEquals(leftRoot, right.GetService(scopeFactory));
        }

        // One resolution through constructors reaches a scope and the root of its container - a singleton's factory
        // resolves from the root - and no other scope. Two scopes of one container are two activations: a factory may open
        // a scope of its own and resolve the same scoped service there, which the container doesn't refuse either.
        private static bool IsSameActivation(global::System.IServiceProvider left, global::System.IServiceProvider right)
        {
            if (ReferenceEquals(left, right)) return true;
            if (IsSameContainer(left, right) is false) return false;

            var root = left.GetService(typeof(global::Microsoft.Extensions.DependencyInjection.IServiceScopeFactory));
            return ReferenceEquals(root, left) || ReferenceEquals(root, right);
        }

        // What a constructor's body resolves is a resolution of its own, as it is when the container calls the constructor:
        // it starts a chain of its own, so it is never taken for a cycle through the registrations it is an argument of.
        private static global::System.Collections.Generic.List<(global::System.Type Service, global::System.Type Implementation, global::System.IServiceProvider Provider)> SetAncestorsAside()
        {
            var chain = resolving;
            if (chain is { Count: > 0 }) resolving = null;
            return chain;
        }

        private static void Exit(int depth)
        {
            resolving.RemoveRange(depth, resolving.Count - depth);
        }

        // as the container names a type (TypeNameHelper.GetTypeDisplayName): C# keywords for the built-in ones, + between a
        // nested type and its container, generic arguments in angle brackets, an array's rank in commas
        private static string Display(global::System.Type type)
        {
            var builder = new global::System.Text.StringBuilder();
            AppendDisplay(builder, type);
            return builder.ToString();
        }

        private static void AppendDisplay(global::System.Text.StringBuilder builder, global::System.Type type)
        {
            if (type.IsGenericType)
            {
                var arguments = type.GetGenericArguments();
                AppendGenericDisplay(builder, type, arguments, arguments.Length);
            }
            else if (type.IsArray)
            {
                var element = type;
                while (element.IsArray) element = element.GetElementType();
                AppendDisplay(builder, element);

                for (var array = type; array.IsArray; array = array.GetElementType())
                {
                    builder.Append('[').Append(',', array.GetArrayRank() - 1).Append(']');
                }
            }
            else if (type == typeof(void)) builder.Append(""void"");
            else if (type == typeof(bool)) builder.Append(""bool"");
            else if (type == typeof(byte)) builder.Append(""byte"");
            else if (type == typeof(char)) builder.Append(""char"");
            else if (type == typeof(decimal)) builder.Append(""decimal"");
            else if (type == typeof(double)) builder.Append(""double"");
            else if (type == typeof(float)) builder.Append(""float"");
            else if (type == typeof(int)) builder.Append(""int"");
            else if (type == typeof(long)) builder.Append(""long"");
            else if (type == typeof(object)) builder.Append(""object"");
            else if (type == typeof(sbyte)) builder.Append(""sbyte"");
            else if (type == typeof(short)) builder.Append(""short"");
            else if (type == typeof(string)) builder.Append(""string"");
            else if (type == typeof(uint)) builder.Append(""uint"");
            else if (type == typeof(ulong)) builder.Append(""ulong"");
            else if (type == typeof(ushort)) builder.Append(""ushort"");
            else if (type.IsGenericParameter is false) builder.Append(type.FullName);
        }

        private static void AppendGenericDisplay(global::System.Text.StringBuilder builder, global::System.Type type, global::System.Type[] arguments, int length)
        {
            var offset = 0;

            if (type.IsNested)
            {
                offset = type.DeclaringType.GetGenericArguments().Length;
                AppendGenericDisplay(builder, type.DeclaringType, arguments, offset);
                builder.Append('+');
            }
            else if (string.IsNullOrEmpty(type.Namespace) is false)
            {
                builder.Append(type.Namespace).Append('.');
            }

            var tick = type.Name.IndexOf('`');
            if (tick <= 0)
            {
                builder.Append(type.Name);
                return;
            }

            builder.Append(type.Name, 0, tick).Append('<');
            for (var i = offset; i < length; i++)
            {
                AppendDisplay(builder, arguments[i]);
                if (i + 1 == length) continue;

                builder.Append(',');
                if (arguments[i + 1].IsGenericParameter is false) builder.Append(' ');
            }

            builder.Append('>');
        }";

    private const string KeyedHelpers = @"

        private static T RequiredKeyed<T>(global::System.IServiceProvider sp, object key, global::System.Type implementationType)
        {
            var service = Keyed(sp).GetKeyedService(typeof(T), key);
            if (service is not null) return (T)service;

            if (IsKeyedService(sp, typeof(T), key)) return default;

            throw new global::System.InvalidOperationException($""Unable to resolve service for type '{typeof(T)}' while attempting to activate '{implementationType}'."");
        }

        private static T OptionalKeyed<T>(global::System.IServiceProvider sp, object key, T defaultValue)
        {
            var service = Keyed(sp).GetKeyedService(typeof(T), key);
            if (service is not null) return (T)service;

            return IsKeyedService(sp, typeof(T), key) ? default : defaultValue;
        }

        private static T OptionalKeyedOrDefault<T>(global::System.IServiceProvider sp, object key)
        {
            return Keyed(sp).GetKeyedService(typeof(T), key) is { } service ? (T)service : default;
        }

        private static global::Microsoft.Extensions.DependencyInjection.IKeyedServiceProvider Keyed(global::System.IServiceProvider sp)
        {
            return sp as global::Microsoft.Extensions.DependencyInjection.IKeyedServiceProvider ??
                   throw new global::System.InvalidOperationException(""This service provider doesn't support keyed services."");
        }

        private static bool IsKeyedService(global::System.IServiceProvider sp, global::System.Type serviceType, object key)
        {
            return sp.GetService(typeof(global::Microsoft.Extensions.DependencyInjection.IServiceProviderIsKeyedService)) is global::Microsoft.Extensions.DependencyInjection.IServiceProviderIsKeyedService isKeyedService &&
                   isKeyedService.IsKeyedService(serviceType, key);
        }";
}
