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
using Microsoft.CodeAnalysis.Diagnostics;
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

        // A code-behind's base class, and whatever a component declares in its .razor file, come from the Razor generator,
        // which compiles them out of sight of this one.
        var razorFiles = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".razor", StringComparison.OrdinalIgnoreCase))
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Select(static (input, ct) => DescribeRazorFile(input.Left, input.Right.GetOptions(input.Left), ct))
            .Collect();

        // what the Razor SDK hands its own generator, to name the namespace a .razor file compiles into
        var razorProject = context.AnalyzerConfigOptionsProvider
            .Combine(context.CompilationProvider.Select(static (compilation, ct) => HasGlobalParameterAttributeAlias(compilation, ct)))
            .Select(static (input, _) => new RazorProject(
                input.Left.GlobalOptions.TryGetValue("build_property.RootNamespace", out var rootNamespace) && string.IsNullOrWhiteSpace(rootNamespace) is false ? rootNamespace.Trim() : null,
                input.Left.GlobalOptions.TryGetValue("build_property.MSBuildProjectDirectory", out var directory) && string.IsNullOrWhiteSpace(directory) is false ? NormalizeDirectory(directory) : null,
                input.Right));

        context.RegisterSourceOutput(components.Combine(razorFiles).Combine(razorProject), static (spc, input) => Execute(spc, input.Left.Left, input.Left.Right, input.Right));
    }

    /// <summary>
    /// A C# global using that aliases an attribute that may make a parameter (global using P = ...ParameterAttribute, or an
    /// application's own cascading attribute), with which any .razor file may declare a parameter this generator can't see.
    /// </summary>
    private static bool HasGlobalParameterAttributeAlias(Compilation compilation, CancellationToken ct)
    {
        var attributeType = compilation.GetTypeByMetadataName("System.Attribute");

        foreach (var tree in compilation.SyntaxTrees)
        {
            if (tree.GetRoot(ct) is not CompilationUnitSyntax root) continue;

            var aliases = root.Usings.Where(u => u.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword) && u.Alias is not null).ToList();
            if (aliases.Count == 0) continue;

            var model = compilation.GetSemanticModel(tree);

            foreach (var alias in aliases)
            {
                if (model.GetDeclaredSymbol(alias, ct) is not IAliasSymbol { Target: INamedTypeSymbol target }) continue;

                var name = target.Name.EndsWith("Attribute", StringComparison.Ordinal) ? target.Name.Substring(0, target.Name.Length - "Attribute".Length) : target.Name;
                if (NonParameterAttributes.Contains(name)) continue;

                for (var current = target.BaseType; current is not null; current = current.BaseType)
                {
                    if (SymbolEqualityComparer.Default.Equals(current, attributeType)) return true;
                }
            }
        }

        return false;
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

        // a file-local class can't be completed from another file
        if (BitSourceGeneratorUtil.HasNamedContainingTypes(type) is false ||
            BitSourceGeneratorUtil.FindNonPartialType(type) is not null ||
            IsFileLocal(type)) return null;

        if (DeclaresSetParametersAsync(type)) return null;

        // Each parameter of the class leads here; the first of them describes it, so the class and its bases are walked
        // once rather than once for each.
        // (a partial property is listed by its definition, whichever part carries the attribute; an indexer never leads here)
        var first = type.GetMembers().OfType<IPropertySymbol>().FirstOrDefault(p => p.IsIndexer is false && p.GetAttributes().Any(a =>
            a.AttributeClass?.ToDisplayString() is ParameterAttributeName or CascadingParameterAttributeName));
        var target = (IPropertySymbol)ctx.TargetSymbol;
        if (first is not null && SymbolEqualityComparer.Default.Equals(first, target.PartialDefinitionPart ?? target) is false) return null;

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
        var chain = new[] { type }.Concat(bases).ToList();

        for (var depth = 0; depth < chain.Count; depth++)
        {
            var declaringType = chain[depth];

            foreach (var prop in declaringType.GetMembers().OfType<IPropertySymbol>())
            {
                var kind = GetParameterKind(prop);
                if (kind is ParameterKind.None) continue;

                knownNames.Add(prop.Name);

                // the nearest declaration of a name is the one Blazor assigns
                if (claimedNames.Add(prop.Name) is false || kind is ParameterKind.Unsupported) continue;

                // an explicit interface implementation can't be named as this.Name
                if (string.IsNullOrEmpty(prop.Name) || prop.IsStatic || prop.IsIndexer || prop.SetMethod is null or { IsInitOnly: true } ||
                    prop.ExplicitInterfaceImplementations.IsEmpty is false) continue;

                if (SymbolEqualityComparer.Default.Equals(declaringType, type) is false &&
                    (compilation.IsSymbolAccessibleWithin(prop.SetMethod, type, type) is false || IsHiddenBelow(type, declaringType, prop.Name))) continue;

                // What the assignment here would name and Blazor's reflection doesn't get a diagnostic for (an obsolete
                // error, an experimental API, one that warns under trimming, a setter that takes a [DynamicallyAccessedMembers]
                // value): left to Blazor, so the component builds as it did.
                // A type the generator can't resolve is, in a class of this project, one its .razor part declares, which
                // compiles; in a referenced assembly's, one from an assembly the project doesn't reference, which wouldn't.
                if (BitSourceGeneratorUtil.HasBlockingType(prop.Type) ||
                    (declaringType.Locations.Any(l => l.IsInSource) is false && HasErrorType(prop.Type)) ||
                    BitSourceGeneratorUtil.HasBlockingAttribute(prop, includeContainers: depth > 0) ||
                    BitSourceGeneratorUtil.HasBlockingAttribute(prop.SetMethod!, includeContainers: false) ||
                    TakesDynamicallyAccessedMembers(prop)) continue;

                var isCapture = kind is ParameterKind.Direct && CapturesUnmatchedValues(prop);
                if (isCapture) captureCount++;

                parameters.Add(new BlazorParameter(
                    Name: BitSourceGeneratorUtil.EscapeIdentifier(prop.Name),
                    Type: prop.Type.ToDisplayString(BitSourceGeneratorUtil.FullyQualifiedFormat),
                    NeedsNullGuard: prop.Type.IsReferenceType is false && prop.Type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T,
                    IsCascadingOnly: kind is ParameterKind.CascadingOnly,
                    IsCaptureUnmatchedValues: isCapture && AcceptsUnmatchedValues(compilation, prop.Type),
                    DeclaringDepth: depth));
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
            Classes: new EquatableArray<BlazorClass>(chain
                .Select((c, depth) => (Class: c, Depth: depth))
                .Where(c => c.Class.Locations.Any(l => l.IsInSource))
                .Select(c => new BlazorClass(
                    c.Depth,
                    c.Class.Name,
                    BitSourceGeneratorUtil.GetNamespace(c.Class),
                    c.Class.Arity,
                    c.Class.ContainingType is null))),
            Parameters: new EquatableArray<BlazorParameter>(capturesUnmatchedValues ? parameters : parameters.Select(p => p with { IsCaptureUnmatchedValues = false })),
            KnownNames: new EquatableArray<string>(capturesUnmatchedValues ? knownNames.Distinct(StringComparer.OrdinalIgnoreCase) : []),
            CapturesUnmatchedValues: capturesUnmatchedValues);
    }

    // An attribute list naming a parameter attribute, on one line or several: [Parameter], [Inject, Parameter],
    // [ParameterAttribute], [Microsoft.AspNetCore.Components.Parameter], [SupplyParameterFromQuery], [PersistentState],
    // [Foo(new[] { 1 }), Parameter]: the name anywhere after a [ in the same statement. A false match only costs the
    // capture of unmatched values; a missed one would put a parameter among them.
    private static readonly Regex ParameterAttributeUsage = new(@"\[[^;]{0,1000}?(?:Parameter|PersistentState)", RegexOptions.CultureInvariant);

    // String and character literals and comments, which may hold a bracket or a name that isn't code: made empty
    private static readonly Regex LiteralOrComment = new(@"(?<literal>@""(?:[^""]|"""")*""|""(?:[^""\\\r\n]|\\.)*""|'(?:[^'\\\r\n]|\\.)')|/\*.*?\*/|(?<!:)//[^\r\n]*", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    private static readonly Regex ParameterAttributeAlias = new(@"@using\s+\w+\s*=[^\r\n]*(?:Parameter|PersistentState)", RegexOptions.CultureInvariant);

    private static readonly Regex NamespaceDirective = new(@"^\s*@namespace\s+([\w.]+)", RegexOptions.CultureInvariant | RegexOptions.Multiline);

    private static readonly Regex TypeParameterDirective = new(@"^\s*@typeparam\s", RegexOptions.CultureInvariant | RegexOptions.Multiline);

    private static readonly Regex RazorComment = new(@"@\*.*?\*@", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    // A name after a type, or after a comma in a list of fields, as a member declaration puts it (string Title {,
    // int Count;, void Title(, Foo Title =>, string a, Title;, List<int>Title {, class Title : Base): what a .razor file
    // may declare. A statement that only reads
    // like one (return Title;) is a false match, which costs nothing. What ends the name isn't consumed, so the comma
    // before the next one is still there to match.
    private static readonly Regex DeclaredName = new(@"(?:\w\s+|[>\]?)]\s*|,\s*)@?(\w+)(?=\s*(?:\{|=>|\(|;|=(?!=)|,|<|:|where\b))", RegexOptions.CultureInvariant);

    private static readonly Regex ExplicitSetParametersAsync = new(@"\bIComponent\s*\.\s*@?SetParametersAsync\b", RegexOptions.CultureInvariant);

    // @inject Type Name: a property of the component
    private static readonly Regex InjectDirective = new(@"^\s*@inject\s+.+?\s+@?(\w+)\s*$", RegexOptions.CultureInvariant | RegexOptions.Multiline);

    // A property that is public and carries an attribute: a parameter, whatever the attribute's name (an application's own
    // cascading attribute, or one aliased), unless all it carries is known not to make one.
    private static readonly Regex AttributedProperty = new(@"\[(?<attributes>(?:[^\[\]]|\[[^\[\]]*\])*)\](?:\s*\[(?<attributes>(?:[^\[\]]|\[[^\[\]]*\])*)\])*(?<declaration>[^;{}()=\[\]]*?)\{\s*(?:get|set|init)\b", RegexOptions.CultureInvariant);

    private static readonly Regex AttributeArguments = new(@"\([^)]*\)", RegexOptions.CultureInvariant);

    private static readonly HashSet<string> NonParameterAttributes = new(StringComparer.Ordinal) { "Inject", "EditorRequired", "Obsolete" };

    private static bool MayDeclareAParameter(string text)
    {
        foreach (Match match in AttributedProperty.Matches(text))
        {
            if (Regex.IsMatch(match.Groups["declaration"].Value, @"\bpublic\b") is false) continue;

            foreach (Capture attributes in match.Groups["attributes"].Captures)
            {
                foreach (var attribute in AttributeArguments.Replace(attributes.Value, string.Empty).Split(','))
                {
                    var name = attribute.Trim();
                    name = name.Substring(name.LastIndexOfAny(['.', ':']) + 1);
                    if (name.EndsWith("Attribute", StringComparison.Ordinal)) name = name.Substring(0, name.Length - "Attribute".Length);

                    if (name.Length > 0 && NonParameterAttributes.Contains(name) is false) return true;
                }
            }
        }

        return false;
    }

    private static RazorFile DescribeRazorFile(AdditionalText file, AnalyzerConfigOptions options, CancellationToken ct)
    {
        var path = file.Path.Replace('\\', '/');
        var targetPath = GetTargetPath(options);
        // Razor names the class after the file's name in the project, which a linked file takes from its Link
        var projectPath = targetPath ?? path;
        var fileName = projectPath.Substring(projectPath.LastIndexOf('/') + 1);
        fileName = fileName.EndsWith(".razor", StringComparison.OrdinalIgnoreCase) ? fileName.Substring(0, fileName.Length - ".razor".Length) : fileName;
        var text = file.GetText(ct)?.ToString() ?? string.Empty;
        // the directives a comment holds are none
        var directives = RazorComment.Replace(text, string.Empty);
        var namespaceDirective = NamespaceDirective.Match(directives);
        // the code without what its literals and comments hold; both are read, so neither hides what the other shows
        var code = LiteralOrComment.Replace(directives, m => m.Groups["literal"].Success ? "\"\"" : " ");

        return new RazorFile(
            Directory: GetDirectory(path),
            TargetDirectory: targetPath is null ? null : GetDirectory(targetPath),
            Name: SanitizeIdentifier(fileName),
            IsImports: string.Equals(fileName, "_Imports", StringComparison.OrdinalIgnoreCase),
            HasInherits: directives.Split('\n').Any(line => line.TrimStart().StartsWith("@inherits", StringComparison.Ordinal)),
            TypeParameterCount: TypeParameterDirective.Matches(directives).Count,
            NamespaceDirective: namespaceDirective.Success ? namespaceDirective.Groups[1].Value : null,
            MayDeclareParameters: ParameterAttributeUsage.IsMatch(text) || ParameterAttributeUsage.IsMatch(code) || MayDeclareAParameter(text) || MayDeclareAParameter(code),
            MayAliasParameterAttributes: ParameterAttributeAlias.IsMatch(text),
            // a member of that name the code declares (an override, one that hides it, IComponent's own), not a mention in a
            // comment or a string, nor a call
            MentionsSetParametersAsync: DeclaredName.Matches(code).Cast<Match>().Any(m => m.Groups[1].Value == "SetParametersAsync") || ExplicitSetParametersAsync.IsMatch(code),
            DeclaredNames: new EquatableArray<string>(DeclaredName.Matches(text).Cast<Match>()
                .Concat(DeclaredName.Matches(code).Cast<Match>())
                .Concat(InjectDirective.Matches(directives).Cast<Match>())
                .Select(m => m.Groups[1].Value)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(n => n, StringComparer.Ordinal)));
    }

    private static void Execute(SourceProductionContext spc, ImmutableArray<BlazorComponent> components, ImmutableArray<RazorFile> razorFiles, RazorProject project)
    {
        foreach (var component in components)
        {
            var capturesUnmatchedValues = component.CapturesUnmatchedValues;
            var isComponent = component.IsCodeBehind is false;
            var skip = false;
            // the depth of the nearest class whose .razor part may declare parameters, which may hide those of its bases
            var razorParametersDepth = int.MaxValue;

            // the parameters of bases a .razor part may hide with a member of the same name, left to Blazor
            var hiddenNames = new HashSet<string>(StringComparer.Ordinal);

            foreach (var @class in component.Classes)
            {
                // Every .razor file that may be a part of the class counts for what could go wrong: the Razor generator
                // compiles one into the class of its name and namespace, wherever it sits, and a file that turns out to
                // belong to another class costs no more than the fast path.
                foreach (var file in razorFiles.Where(f => string.Equals(f.Name, @class.Name, StringComparison.Ordinal)))
                {
                    var imports = razorFiles.Where(f => IsImportOf(f, file)).ToList();

                    // its own SetParametersAsync, out of sight: a second one wouldn't compile, and a base's reads the view
                    if (file.MentionsSetParametersAsync)
                    {
                        skip = true;
                    }

                    if (file.MayDeclareParameters || file.MayAliasParameterAttributes || project.HasParameterAttributeAlias ||
                        imports.Any(f => f.MayAliasParameterAttributes))
                    {
                        capturesUnmatchedValues = false;
                        razorParametersDepth = Math.Min(razorParametersDepth, @class.Depth);
                    }

                    // a member of the file's own, or an @inject an _Imports.razor gives every component below it
                    foreach (var parameter in component.Parameters.Where(p => p.DeclaringDepth > @class.Depth))
                    {
                        var name = parameter.Name.TrimStart('@');
                        if (file.DeclaredNames.Contains(name) || imports.Any(f => f.DeclaredNames.Contains(name))) hiddenNames.Add(parameter.Name);
                    }

                    // A class that declares no base is a component only through a .razor file compiled into the same class
                    // - top level, as many type parameters, the same namespace - and only when that file doesn't derive it
                    // from a class this generator can't see.
                    if (@class.Depth == 0 && component.IsCodeBehind && @class.IsTopLevel && file.TypeParameterCount == @class.Arity &&
                        string.Equals(GetRazorNamespace(file, razorFiles, project), @class.Namespace, StringComparison.Ordinal))
                    {
                        if (file.HasInherits || imports.Any(f => f.HasInherits))
                        {
                            skip = true;
                        }

                        isComponent = true;
                    }
                }
            }

            if (skip || isComponent is false) continue;

            var source = GenerateOverride(component, capturesUnmatchedValues, razorParametersDepth, hiddenNames);
            if (source is null) continue;

            spc.AddSource($"{EscapeForHint(component.FullName)}_SetParametersAsync.AutoGenerated.cs", SourceText.From(source, Encoding.UTF8));
        }
    }

    /// <summary>
    /// The namespace the Razor generator gives a component: its own @namespace; or that of the nearest _Imports.razor
    /// above it, followed by the folders between the two; or the project's root namespace followed by the folders from the
    /// project's directory down to it.
    /// </summary>
    private static string? GetRazorNamespace(RazorFile file, ImmutableArray<RazorFile> razorFiles, RazorProject project)
    {
        if (file.NamespaceDirective is not null) return file.NamespaceDirective;

        var imports = razorFiles
            .Where(f => f.NamespaceDirective is not null && IsImportOf(f, file))
            .OrderByDescending(f => (f.TargetDirectory ?? f.Directory).Length)
            .FirstOrDefault();

        string? relative;
        string baseNamespace;

        if (imports.NamespaceDirective is not null)
        {
            // Razor follows the folders between the two files where they sit on disk, and none when the file sits
            // elsewhere, as a linked one may
            baseNamespace = imports.NamespaceDirective;
            relative = RelativeDirectory(imports.Directory, file.Directory) ?? string.Empty;
        }
        else if (project.RootNamespace is not null)
        {
            // the root namespace as Razor writes it, each part made an identifier (a My-App project's is My_App)
            baseNamespace = string.Join(".", project.RootNamespace.Split('.').Select(SanitizeIdentifier));
            relative = file.TargetDirectory ?? (project.Directory is not null ? RelativeDirectory(project.Directory, file.Directory) : null);
        }
        else
        {
            return null;
        }

        if (relative is null) return null;

        return string.Join(".", new[] { baseNamespace }.Concat(relative.Split(['/'], StringSplitOptions.RemoveEmptyEntries).Select(SanitizeIdentifier)));
    }

    /// <summary>
    /// An _Imports.razor that applies to a .razor file: one in its folder or a folder above it, in the project's view of the
    /// files (their TargetPath, which a linked file takes from its Link) where the Razor SDK gives it, and on disk otherwise.
    /// </summary>
    private static bool IsImportOf(RazorFile imports, RazorFile file)
    {
        if (imports.IsImports is false) return false;

        return imports.TargetDirectory is not null && file.TargetDirectory is not null
            ? IsSameOrParentDirectory(imports.TargetDirectory, file.TargetDirectory)
            : IsSameOrParentDirectory(imports.Directory, file.Directory);
    }

    // the folders from one directory down to another below it, '/'-separated; null when it isn't below
    private static string? RelativeDirectory(string from, string to)
    {
        if (from.Length == 0) return to;
        if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase)) return string.Empty;
        return to.StartsWith(from + "/", StringComparison.OrdinalIgnoreCase) ? to.Substring(from.Length + 1) : null;
    }

    /// <summary>
    /// The file's TargetPath, '/'-separated, which the Razor SDK hands its generator base64-encoded, and names the
    /// component and its namespace by.
    /// </summary>
    private static string? GetTargetPath(AnalyzerConfigOptions options)
    {
        if (options.TryGetValue("build_metadata.AdditionalFiles.TargetPath", out var encoded) is false || string.IsNullOrWhiteSpace(encoded)) return null;

        string targetPath;
        try
        {
            targetPath = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
        }
        catch (FormatException)
        {
            targetPath = encoded;
        }

        return targetPath.Replace('\\', '/').TrimStart('/');
    }

    // as the Razor compiler turns a folder name into a namespace segment (CSharpIdentifier.SanitizeIdentifier): a name
    // that starts with what can only continue one gets a leading underscore, and anything that can't be part of one
    // becomes an underscore
    private static string SanitizeIdentifier(string name)
    {
        var builder = new StringBuilder(name.Length + 1);

        if (name.Length > 0 && SyntaxFacts.IsIdentifierStartCharacter(name[0]) is false && SyntaxFacts.IsIdentifierPartCharacter(name[0]))
        {
            builder.Append('_');
        }

        foreach (var c in name)
        {
            builder.Append(SyntaxFacts.IsIdentifierPartCharacter(c) ? c : '_');
        }

        return builder.ToString();
    }

    /// <summary>The override, or null when it would assign nothing: every parameter is left to Blazor then.</summary>
    private static string? GenerateOverride(BlazorComponent component, bool capturesUnmatchedValues, int razorParametersDepth, HashSet<string> hiddenNames)
    {
        // A parameter of a base below a class with a .razor part is left to Blazor when that part may declare one, or a member
        // of the same name: the name then means that member, both to Blazor and to the code here.
        var assigned = component.Parameters.Where(p => p.DeclaringDepth <= razorParametersDepth && hiddenNames.Contains(p.Name) is false).ToList();
        if (assigned.Count == 0) return null;

        var source = new StringBuilder($@"[global::System.CodeDom.Compiler.GeneratedCode(""Bit.SourceGenerators"",""{BitSourceGeneratorUtil.GetPackageVersion()}"")]
[global::System.Diagnostics.DebuggerNonUserCode]
[global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public override global::System.Threading.Tasks.Task SetParametersAsync(global::Microsoft.AspNetCore.Components.ParameterView parameters)
{{
");
        if (component.IsSealed is false)
        {
            // a derived class has parameters of its own, which only its own override or Blazor knows; through object, so a
            // member of the component named GetType can't take the call
            source.AppendLine($"    if (((object)this).GetType() != typeof({component.TypeOfName}))");
            source.AppendLine("    {");
            source.AppendLine("        return base.SetParametersAsync(parameters);");
            source.AppendLine("    }");
            source.AppendLine();
        }

        var capture = capturesUnmatchedValues ? assigned.FirstOrDefault(p => p.IsCaptureUnmatchedValues) : default;
        capturesUnmatchedValues &= capture.Name is not null;

        // First what the view holds: anything the code here can't assign the way Blazor would hands the whole view to
        // Blazor before a single parameter is assigned, so no setter runs twice.
        if (capturesUnmatchedValues)
        {
            source.AppendLine("    var __hasUnmatchedValues = false;");
            source.AppendLine("    var __isCaptureUnmatchedValuesSetExplicitly = false;");
            source.AppendLine();
        }

        source.AppendLine("    foreach (var __parameter in parameters)");
        source.AppendLine("    {");
        source.AppendLine("        switch (__parameter.Name)");
        source.AppendLine("        {");

        foreach (var parameter in assigned)
        {
            source.AppendLine($"            case {NameLiteral(parameter)}:");

            if (parameter.IsCascadingOnly)
            {
                // Blazor refuses a direct value for a cascading parameter, or collects it as an unmatched value
                source.AppendLine("               if (__parameter.Cascading is false)");
                source.AppendLine("               {");
                source.AppendLine("                   return base.SetParametersAsync(parameters);");
                source.AppendLine("               }");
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
            source.AppendLine("               if (__parameter.Cascading || __IsKnownParameterName(__parameter.Name))");
            source.AppendLine("               {");
            source.AppendLine("                   return base.SetParametersAsync(parameters);");
            source.AppendLine("               }");
            source.AppendLine();
            source.AppendLine("               __hasUnmatchedValues = true;");
            source.AppendLine("               break;");
        }
        else
        {
            source.AppendLine("               return base.SetParametersAsync(parameters);");
        }

        source.AppendLine("        }");
        source.AppendLine("    }");
        source.AppendLine();

        if (capturesUnmatchedValues)
        {
            source.AppendLine("    if (__hasUnmatchedValues && __isCaptureUnmatchedValuesSetExplicitly)");
            source.AppendLine("    {");
            source.AppendLine("        // Blazor refuses both, with its own message");
            source.AppendLine("        return base.SetParametersAsync(parameters);");
            source.AppendLine("    }");
            source.AppendLine();
            source.AppendLine("    global::System.Collections.Generic.Dictionary<string, object>? __unmatchedValues = null;");
            source.AppendLine();
        }

        // Then each parameter, in the order the view holds them, as Blazor assigns them - and like Blazor, a value of the
        // wrong type or a setter that throws is reported as the parameter that couldn't be set.
        source.AppendLine("    foreach (var __parameter in parameters)");
        source.AppendLine("    {");
        source.AppendLine("        try");
        source.AppendLine("        {");
        source.AppendLine("            switch (__parameter.Name)");
        source.AppendLine("            {");

        foreach (var parameter in assigned)
        {
            // the null check is only there for the types a null cast would throw on, so a reference type is
            // assigned in one step - a branch fewer per parameter, and less IL, which the wasm interpreter walks
            var value = parameter.NeedsNullGuard
                ? $"__parameter.Value is null ? default! : ({parameter.Type})__parameter.Value"
                : $"({parameter.Type})__parameter.Value!";

            source.AppendLine($"                case {NameLiteral(parameter)}:");
            source.AppendLine($"                   this.{parameter.Name} = {value};");
            source.AppendLine("                   break;");
        }

        if (capturesUnmatchedValues)
        {
            source.AppendLine("                default:");
            source.AppendLine("                   (__unmatchedValues ??= new global::System.Collections.Generic.Dictionary<string, object>(global::System.StringComparer.OrdinalIgnoreCase))[__parameter.Name] = __parameter.Value!;");
            source.AppendLine("                   break;");
        }

        source.AppendLine("            }");
        source.AppendLine("        }");
        source.AppendLine("        catch (global::System.Exception __exception)");
        source.AppendLine("        {");
        source.AppendLine("            throw __CannotSet(__parameter.Name, __exception);");
        source.AppendLine("        }");
        source.AppendLine("    }");

        if (capturesUnmatchedValues)
        {
            source.AppendLine();
            source.AppendLine("    if (__unmatchedValues is not null)");
            source.AppendLine("    {");
            source.AppendLine("        try");
            source.AppendLine("        {");
            source.AppendLine("#nullable disable");
            source.AppendLine($"            this.{capture.Name} = __unmatchedValues;");
            source.AppendLine("#nullable enable");
            source.AppendLine("        }");
            source.AppendLine("        catch (global::System.Exception __exception)");
            source.AppendLine("        {");
            source.AppendLine($"            throw __CannotSet({SymbolDisplay.FormatLiteral(capture.Name!.TrimStart('@'), quote: true)}, __exception);");
            source.AppendLine("        }");
            source.AppendLine("    }");
        }

        source.AppendLine();
        source.AppendLine("    return base.SetParametersAsync(global::Microsoft.AspNetCore.Components.ParameterView.Empty);");

        // local functions rather than members, which a nested component deriving from this one would hide
        source.AppendLine();
        source.AppendLine("    // Blazor's own message for a parameter it couldn't set");
        source.AppendLine("    global::System.InvalidOperationException __CannotSet(string name, global::System.Exception exception)");
        source.AppendLine("    {");
        source.AppendLine("        return new global::System.InvalidOperationException($\"Unable to set property '{name}' on object of type '{((object)this).GetType().FullName}'. The error was: {exception.Message}\", exception);");
        source.AppendLine("    }");

        if (capturesUnmatchedValues)
        {
            source.AppendLine();
            source.AppendLine("    static bool __IsKnownParameterName(string name)");
            source.AppendLine("    {");
            source.AppendLine($"        return {string.Join(" ||\n               ", component.KnownNames.Select(n => $"string.Equals(name, {SymbolDisplay.FormatLiteral(n, quote: true)}, global::System.StringComparison.OrdinalIgnoreCase)"))};");
            source.AppendLine("    }");
        }

        source.AppendLine("}");

        return BitSourceGeneratorUtil.GenerateTypeSource(component.Namespace, component.PartialDeclarations, source.ToString(), "#pragma warning disable CS0612, CS0618");
    }

    // the parameter's name as Blazor matches it, written out rather than through nameof, which a method of that name would take
    private static string NameLiteral(BlazorParameter parameter) => SymbolDisplay.FormatLiteral(parameter.Name.TrimStart('@'), quote: true);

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

    /// <summary>
    /// A setter the trimmer hands only a value that carries the annotation of the property or of its value parameter, which
    /// one cast from the view doesn't (IL2072). The class's own annotation is about its instances' members and doesn't count.
    /// An override's setter is called as the one it overrides first declares, so that one's annotation counts too, even
    /// where the override leaves it off.
    /// </summary>
    private static bool TakesDynamicallyAccessedMembers(IPropertySymbol prop)
    {
        for (var current = prop; current is not null; current = current.OverriddenProperty)
        {
            if (current.GetAttributes().Concat(current.SetMethod?.Parameters.SelectMany(p => p.GetAttributes()) ?? [])
                .Any(a => a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembersAttribute")) return true;
        }

        return false;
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

    private static bool IsFileLocal(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.IsFileLocal) return true;
        }

        return false;
    }

    private static bool HasErrorType(ITypeSymbol type)
    {
        return type switch
        {
            IArrayTypeSymbol array => HasErrorType(array.ElementType),
            INamedTypeSymbol named => named.TypeKind is TypeKind.Error || named.TypeArguments.Any(HasErrorType) ||
                                      (named.ContainingType is { } containing && HasErrorType(containing)),
            _ => type.TypeKind is TypeKind.Error
        };
    }

    private static bool IsHiddenBelow(INamedTypeSymbol type, INamedTypeSymbol declaringType, string name)
    {
        for (var current = type; current is not null && SymbolEqualityComparer.Default.Equals(current, declaringType) is false; current = current.BaseType)
        {
            if (current.GetMembers(name).Any()) return true;
        }

        return false;
    }

    private static string NormalizeDirectory(string directory)
    {
        return directory.Trim().Replace('\\', '/').TrimEnd('/');
    }

    private static string GetDirectory(string path)
    {
        path = path.Replace('\\', '/');
        var index = path.LastIndexOf('/');
        return index < 0 ? string.Empty : path.Substring(0, index);
    }

    private static bool IsSameOrParentDirectory(string directory, string of)
    {
        return directory.Length == 0 ||
               string.Equals(directory, of, StringComparison.OrdinalIgnoreCase) ||
               of.StartsWith(directory + "/", StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildClassNameForCode(INamedTypeSymbol classSymbol)
    {
        if (classSymbol.IsGenericType)
        {
            var typeArgs = string.Join(", ", classSymbol.TypeArguments.Select(s => BitSourceGeneratorUtil.EscapeIdentifier(s.Name)));
            return $"{BitSourceGeneratorUtil.EscapeIdentifier(classSymbol.Name)}<{typeArgs}>";
        }
        return BitSourceGeneratorUtil.EscapeIdentifier(classSymbol.Name);
    }

    // a hint name can't hold the @ of a keyword used as a name (A.@class)
    private static string EscapeForHint(string fullyQualifiedName)
        => fullyQualifiedName.Replace("@", string.Empty).Replace('<', '[').Replace('>', ']').Replace(' ', '_');
}
