using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Bit.SourceGenerators;

/// <summary>
/// Overrides SetParametersAsync of a partial component with code that assigns its parameters directly, so Blazor's
/// reflection-based assignment runs only for a parameter the generated code can't place.
/// </summary>
[Generator]
public class BlazorSetParametersSourceGenerator : IIncrementalGenerator
{
    private const string ComponentsNamespace = "Microsoft.AspNetCore.Components";
    private const string ParameterAttributeName = "Microsoft.AspNetCore.Components.ParameterAttribute";
    private const string CascadingParameterAttributeName = "Microsoft.AspNetCore.Components.CascadingParameterAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var parameterProvider = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                ParameterAttributeName,
                predicate: static (node, _) => IsPartialClassProperty(node),
                transform: static (ctx, ct) => DescribeComponent(ctx, ct))
            .Where(static c => c is not null)
            .Select(static (c, _) => c!.Value);

        var cascadingProvider = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                CascadingParameterAttributeName,
                predicate: static (node, _) => IsPartialClassProperty(node),
                transform: static (ctx, ct) => DescribeComponent(ctx, ct))
            .Where(static c => c is not null)
            .Select(static (c, _) => c!.Value);

        var components = parameterProvider.Collect()
            .Combine(cascadingProvider.Collect())
            .Select(static (pair, _) =>
                pair.Left
                    .AddRange(pair.Right)
                    .GroupBy(static c => c.FullName)
                    .Select(static g => g.First())
                    .ToImmutableArray());

        // A code-behind's base class comes from its .razor file, which the Razor generator compiles out of sight of this one.
        var razorFiles = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".razor", StringComparison.OrdinalIgnoreCase))
            .Select(static (file, ct) => DescribeRazorFile(file, ct))
            .Collect();

        context.RegisterSourceOutput(components.Combine(razorFiles), static (spc, input) => Execute(spc, input.Left, input.Right));
    }

    private static bool IsPartialClassProperty(SyntaxNode node)
    {
        return node is PropertyDeclarationSyntax prop &&
               prop.Parent is ClassDeclarationSyntax typeDecl &&
               typeDecl.Modifiers.Any(m => m.IsKind(SyntaxKind.PartialKeyword));
    }

    private static BlazorComponent? DescribeComponent(GeneratorAttributeSyntaxContext ctx, CancellationToken ct)
    {
        if (ctx.TargetSymbol is not IPropertySymbol { ContainingType: { } type }) return null;

        // an abstract class is never the component being rendered: its parameters are assigned by its derived classes' overrides
        if (type.TypeKind is not TypeKind.Class || type.IsStatic || type.IsAbstract) return null;

        if (BitSourceGeneratorUtil.HasNamedContainingTypes(type) is false ||
            BitSourceGeneratorUtil.FindNonPartialType(type) is not null) return null;

        if (DeclaresSetParametersAsync(type)) return null;

        var compilation = ctx.SemanticModel.Compilation;
        var componentBase = compilation.GetTypeByMetadataName($"{ComponentsNamespace}.ComponentBase");
        if (componentBase is null || type.BaseType is null) return null;

        // The classes between this one and ComponentBase. The generated override assigns their parameters too and hands
        // ComponentBase an empty ParameterView, which is only right when none of them reads the parameters itself.
        var bases = new List<INamedTypeSymbol>();
        var isCodeBehind = type.BaseType.SpecialType is SpecialType.System_Object;

        if (isCodeBehind is false)
        {
            for (var current = type.BaseType; ; current = current.BaseType)
            {
                ct.ThrowIfCancellationRequested();

                if (current is null || current.TypeKind is TypeKind.Error || current.SpecialType is SpecialType.System_Object) return null;
                if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, componentBase)) break;
                if (DeclaresSetParametersAsync(current) && IsGeneratedOverride(current) is false) return null;

                bases.Add(current);
            }
        }

        var parameters = new List<BlazorParameter>();
        var claimedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var knownNames = new List<string>();
        var captureCount = 0;

        foreach (var declaringType in new[] { type }.Concat(bases))
        {
            foreach (var prop in declaringType.GetMembers().OfType<IPropertySymbol>())
            {
                var kind = GetParameterKind(prop);
                if (kind is ParameterKind.None) continue;

                knownNames.Add(prop.Name);

                // the nearest declaration of a name is the one Blazor assigns
                if (claimedNames.Add(prop.Name) is false || kind is ParameterKind.Unsupported) continue;

                if (string.IsNullOrEmpty(prop.Name) || prop.IsStatic || prop.IsIndexer || prop.SetMethod is null or { IsInitOnly: true }) continue;

                if (SymbolEqualityComparer.Default.Equals(declaringType, type) is false &&
                    (compilation.IsSymbolAccessibleWithin(prop.SetMethod, type, type) is false || IsHiddenBelow(type, declaringType, prop.Name))) continue;

                var isCapture = kind is ParameterKind.Direct && CapturesUnmatchedValues(prop);
                if (isCapture) captureCount++;

                parameters.Add(new BlazorParameter(
                    Name: BitSourceGeneratorUtil.EscapeIdentifier(prop.Name),
                    Type: prop.Type.ToDisplayString(BitSourceGeneratorUtil.FullyQualifiedFormat),
                    NeedsNullGuard: prop.Type.IsReferenceType is false && prop.Type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T,
                    IsCascadingOnly: kind is ParameterKind.CascadingOnly,
                    IsCaptureUnmatchedValues: isCapture && AcceptsUnmatchedValues(compilation, prop.Type)));
            }
        }

        // Unmatched values are collected here only when every parameter name of the class is known: a base from another
        // assembly may hide a parameter this generator can't see, and Blazor itself refuses two capturing parameters.
        var capturesUnmatchedValues = captureCount == 1 &&
                                      parameters.Any(p => p.IsCaptureUnmatchedValues) &&
                                      bases.All(b => b.Locations.Any(l => l.IsInSource));

        return new BlazorComponent(
            FullName: type.ToDisplayString(),
            ClassName: type.Name,
            Namespace: BitSourceGeneratorUtil.GetNamespace(type),
            PartialDeclarations: BitSourceGeneratorUtil.GetPartialDeclarations(type, BuildClassNameForCode),
            TypeOfName: BuildClassNameForCode(type),
            IsSealed: type.IsSealed,
            IsCodeBehind: isCodeBehind,
            DeclarationDirectories: new EquatableArray<string>(type.DeclaringSyntaxReferences.Select(r => GetDirectory(r.SyntaxTree.FilePath)).Distinct(StringComparer.OrdinalIgnoreCase)),
            Parameters: new EquatableArray<BlazorParameter>(capturesUnmatchedValues ? parameters : parameters.Select(p => p with { IsCaptureUnmatchedValues = false })),
            KnownNames: new EquatableArray<string>(capturesUnmatchedValues ? knownNames.Distinct(StringComparer.OrdinalIgnoreCase) : []),
            CapturesUnmatchedValues: capturesUnmatchedValues);
    }

    private static readonly Regex ParameterAttributeUsage = new(@"\[[^\]\r\n]*\b(Parameter|CascadingParameter|SupplyParameterFrom\w*)\b", RegexOptions.CultureInvariant);

    private static RazorFile DescribeRazorFile(AdditionalText file, CancellationToken ct)
    {
        var path = file.Path.Replace('\\', '/');
        var fileName = path.Substring(path.LastIndexOf('/') + 1);
        var text = file.GetText(ct)?.ToString() ?? string.Empty;

        return new RazorFile(
            Directory: GetDirectory(path),
            Name: fileName.Substring(0, fileName.Length - ".razor".Length),
            HasInherits: text.Split('\n').Any(line => line.TrimStart().StartsWith("@inherits", StringComparison.Ordinal)),
            // a parameter declared in the .razor file is out of this generator's sight
            MayDeclareParameters: ParameterAttributeUsage.IsMatch(text));
    }

    private static void Execute(SourceProductionContext spc, ImmutableArray<BlazorComponent> components, ImmutableArray<RazorFile> razorFiles)
    {
        foreach (var component in components)
        {
            var capturesUnmatchedValues = component.CapturesUnmatchedValues;

            if (component.IsCodeBehind)
            {
                var razorFile = razorFiles.FirstOrDefault(f => string.Equals(f.Name, component.ClassName, StringComparison.Ordinal) &&
                                                               component.DeclarationDirectories.Contains(f.Directory, StringComparer.OrdinalIgnoreCase));

                // no .razor file makes it a component, or one makes it derive from a class this generator can't see
                if (razorFile.Name is null || razorFile.HasInherits ||
                    razorFiles.Any(f => f.Name == "_Imports" && f.HasInherits && IsSameOrParentDirectory(f.Directory, razorFile.Directory))) continue;

                capturesUnmatchedValues &= razorFile.MayDeclareParameters is false;
            }

            spc.AddSource($"{EscapeForHint(component.FullName)}_SetParametersAsync.AutoGenerated.cs",
                SourceText.From(GenerateOverride(component, capturesUnmatchedValues), Encoding.UTF8));
        }
    }

    private static string GenerateOverride(BlazorComponent component, bool capturesUnmatchedValues)
    {
        var source = new StringBuilder($@"[global::System.CodeDom.Compiler.GeneratedCode(""Bit.SourceGenerators"",""{BitSourceGeneratorUtil.GetPackageVersion()}"")]
[global::System.Diagnostics.DebuggerNonUserCode]
[global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public override global::System.Threading.Tasks.Task SetParametersAsync(global::Microsoft.AspNetCore.Components.ParameterView parameters)
{{
");
        if (component.IsSealed is false)
        {
            // a derived class has parameters of its own, which only its own override or Blazor knows
            source.AppendLine($"    if (GetType() != typeof({component.TypeOfName}))");
            source.AppendLine("    {");
            source.AppendLine("        return base.SetParametersAsync(parameters);");
            source.AppendLine("    }");
            source.AppendLine();
        }

        source.AppendLine("    var __hasUnknownParameters = false;");

        var capture = capturesUnmatchedValues ? component.Parameters.First(p => p.IsCaptureUnmatchedValues) : default;

        if (capturesUnmatchedValues)
        {
            source.AppendLine("    global::System.Collections.Generic.Dictionary<string, object>? __unmatchedValues = null;");
            source.AppendLine("    var __isCaptureUnmatchedValuesSetExplicitly = false;");
        }

        source.AppendLine("    foreach (var parameter in parameters)");
        source.AppendLine("    {");
        source.AppendLine("        switch (parameter.Name)");
        source.AppendLine("        {");

        foreach (var parameter in component.Parameters)
        {
            // the null check is only there for the types a null cast would throw on, so a reference type is
            // assigned in one step - a branch fewer per parameter, and less IL, which the wasm interpreter walks
            var value = parameter.NeedsNullGuard
                ? $"parameter.Value is null ? default! : ({parameter.Type})parameter.Value"
                : $"({parameter.Type})parameter.Value!";

            source.AppendLine($"            case nameof({parameter.Name}):");

            if (parameter.IsCascadingOnly)
            {
                // Blazor refuses a direct value for a cascading parameter, or collects it as an unmatched value
                source.AppendLine("               if (parameter.Cascading)");
                source.AppendLine("               {");
                source.AppendLine($"                   {parameter.Name} = {value};");
                source.AppendLine("               }");
                source.AppendLine("               else");
                source.AppendLine("               {");
                source.AppendLine("                   __hasUnknownParameters = true;");
                source.AppendLine("               }");
            }
            else
            {
                source.AppendLine($"               {parameter.Name} = {value};");
            }

            if (capturesUnmatchedValues && parameter.IsCaptureUnmatchedValues)
            {
                source.AppendLine("               __isCaptureUnmatchedValuesSetExplicitly = true;");
            }

            source.AppendLine("               break;");
        }

        source.AppendLine("            default:");

        if (capturesUnmatchedValues)
        {
            // a name that matches a parameter in another case, or a cascading value, is left to Blazor
            source.AppendLine("               if (parameter.Cascading || __IsKnownParameterName(parameter.Name))");
            source.AppendLine("               {");
            source.AppendLine("                   __hasUnknownParameters = true;");
            source.AppendLine("               }");
            source.AppendLine("               else");
            source.AppendLine("               {");
            source.AppendLine("                   (__unmatchedValues ??= new global::System.Collections.Generic.Dictionary<string, object>(global::System.StringComparer.OrdinalIgnoreCase))[parameter.Name] = parameter.Value!;");
            source.AppendLine("               }");
        }
        else
        {
            source.AppendLine("               __hasUnknownParameters = true;");
        }

        source.AppendLine("               break;");
        source.AppendLine("        }");
        source.AppendLine("    }");

        if (capturesUnmatchedValues)
        {
            source.AppendLine();
            source.AppendLine("    if (__unmatchedValues is not null && __hasUnknownParameters is false)");
            source.AppendLine("    {");
            source.AppendLine("        if (__isCaptureUnmatchedValuesSetExplicitly)");
            source.AppendLine("        {");
            source.AppendLine("            // Blazor refuses both, with its own message");
            source.AppendLine("            __hasUnknownParameters = true;");
            source.AppendLine("        }");
            source.AppendLine("        else");
            source.AppendLine("        {");
            source.AppendLine("#nullable disable");
            source.AppendLine($"            {capture.Name} = __unmatchedValues;");
            source.AppendLine("#nullable enable");
            source.AppendLine("        }");
            source.AppendLine("    }");
        }

        source.AppendLine();
        source.AppendLine("    return base.SetParametersAsync(__hasUnknownParameters ? parameters : global::Microsoft.AspNetCore.Components.ParameterView.Empty);");
        source.AppendLine("}");

        if (capturesUnmatchedValues)
        {
            source.AppendLine();
            source.AppendLine("private static bool __IsKnownParameterName(string name)");
            source.AppendLine("{");
            source.AppendLine($"    return {string.Join(" ||\n           ", component.KnownNames.Select(n => $"string.Equals(name, {SymbolDisplay.FormatLiteral(n, quote: true)}, global::System.StringComparison.OrdinalIgnoreCase)"))};");
            source.AppendLine("}");
        }

        return BitSourceGeneratorUtil.GenerateTypeSource(component.Namespace, component.PartialDeclarations, source.ToString(), "#pragma warning disable CS0612, CS0618");
    }

    private enum ParameterKind
    {
        None,
        Direct,
        CascadingOnly,
        // a cascading value of another kind (SupplyParameterFromQuery and the like), assigned only by Blazor
        Unsupported
    }

    private static ParameterKind GetParameterKind(IPropertySymbol prop)
    {
        var isParameter = false;
        var isCascading = false;
        var isOtherCascading = false;

        foreach (var attribute in prop.GetAttributes())
        {
            var attributeName = attribute.AttributeClass?.ToDisplayString();

            if (attributeName == ParameterAttributeName) isParameter = true;
            else if (attributeName == CascadingParameterAttributeName) isCascading = true;
            else if (DerivesFromCascadingParameterAttributeBase(attribute.AttributeClass)) isOtherCascading = true;
        }

        if (isParameter is false && isCascading is false && isOtherCascading is false) return ParameterKind.None;
        if (isOtherCascading || (isParameter && isCascading)) return ParameterKind.Unsupported;
        return isParameter ? ParameterKind.Direct : ParameterKind.CascadingOnly;
    }

    private static bool DerivesFromCascadingParameterAttributeBase(INamedTypeSymbol? attributeClass)
    {
        for (var current = attributeClass?.BaseType; current is not null; current = current.BaseType)
        {
            if (current.ToDisplayString() == $"{ComponentsNamespace}.CascadingParameterAttributeBase") return true;
        }

        return false;
    }

    private static bool CapturesUnmatchedValues(IPropertySymbol prop)
    {
        return prop.GetAttributes()
            .Where(a => a.AttributeClass?.ToDisplayString() == ParameterAttributeName)
            .SelectMany(a => a.NamedArguments)
            .Any(a => a.Key == "CaptureUnmatchedValues" && a.Value.Value is true);
    }

    private static bool AcceptsUnmatchedValues(Compilation compilation, ITypeSymbol type)
    {
        var dictionary = compilation.GetTypeByMetadataName("System.Collections.Generic.Dictionary`2");
        if (dictionary is null) return false;

        var unmatchedValuesType = dictionary.Construct(compilation.GetSpecialType(SpecialType.System_String), compilation.GetSpecialType(SpecialType.System_Object));
        var conversion = compilation.ClassifyCommonConversion(unmatchedValuesType, type);
        return conversion.IsImplicit && (conversion.IsIdentity || conversion.IsReference);
    }

    private static bool DeclaresSetParametersAsync(INamedTypeSymbol type)
        => type.GetMembers("SetParametersAsync").Any();

    /// <summary>
    /// An override this generator wrote in a referenced assembly, which assigns nothing of a derived class's and passes
    /// an empty ParameterView on.
    /// </summary>
    private static bool IsGeneratedOverride(INamedTypeSymbol type)
    {
        return type.GetMembers("SetParametersAsync").All(m =>
            m.Locations.All(l => l.IsInSource is false) &&
            m.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.CodeDom.Compiler.GeneratedCodeAttribute" &&
                                       a.ConstructorArguments.Length > 0 &&
                                       a.ConstructorArguments[0].Value as string == "Bit.SourceGenerators"));
    }

    private static bool IsHiddenBelow(INamedTypeSymbol type, INamedTypeSymbol declaringType, string name)
    {
        for (var current = type; current is not null && SymbolEqualityComparer.Default.Equals(current, declaringType) is false; current = current.BaseType)
        {
            if (current.GetMembers(name).Any()) return true;
        }

        return false;
    }

    private static string GetDirectory(string path)
    {
        path = path.Replace('\\', '/');
        var index = path.LastIndexOf('/');
        return index < 0 ? string.Empty : path.Substring(0, index);
    }

    private static bool IsSameOrParentDirectory(string directory, string of)
    {
        return string.Equals(directory, of, StringComparison.OrdinalIgnoreCase) ||
               of.StartsWith(directory + "/", StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildClassNameForCode(INamedTypeSymbol classSymbol)
    {
        if (classSymbol.IsGenericType)
        {
            var typeArgs = string.Join(", ", classSymbol.TypeArguments.Select(s => s.Name));
            return $"{BitSourceGeneratorUtil.EscapeIdentifier(classSymbol.Name)}<{typeArgs}>";
        }
        return BitSourceGeneratorUtil.EscapeIdentifier(classSymbol.Name);
    }

    private static string EscapeForHint(string fullyQualifiedName)
        => fullyQualifiedName.Replace('<', '[').Replace('>', ']').Replace(' ', '_');
}
