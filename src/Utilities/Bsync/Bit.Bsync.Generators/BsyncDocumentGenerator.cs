using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Bit.Bsync;

/// <summary>
/// D4: for each <c>[BsyncDocument]</c> partial class, generates the <c>IBsyncEntity</c> declaration if missing, a reflection-free
/// <c>SyncClone</c>, <c>SyncIndexes</c>, <c>SyncMergeOptions</c> and, when a JSON context serializes the class, typed
/// <c>AddXxx()</c> registrations for the client and server builders.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class BsyncDocumentGenerator : IIncrementalGenerator
{
    private const string DocumentAttribute = "Bit.Bsync.BsyncDocumentAttribute";
    private const string SerializableAttribute = "System.Text.Json.Serialization.JsonSerializableAttribute";

    internal static readonly DiagnosticDescriptor NoJsonContext = new(
        "BSYNC001", "No JSON context serializes the document",
        "No JsonSerializerContext in this project serializes '{0}'. Add [JsonSerializable(typeof({0}))] (and its protocol types) to one; then AddXxx() registrations are generated.",
        "Bsync", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor NotPartial = new(
        "BSYNC002", "A synchronized document must be a partial top-level class",
        "'{0}' must be a non-generic, non-nested partial class or record class to be a [BsyncDocument]",
        "Bsync", DiagnosticSeverity.Error, isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor NoClone = new(
        "BSYNC003", "No generated cloner",
        "SyncClone is not generated for '{0}': {1}. The JSON cloner (BsyncDocumentCloner.Json) is used instead.",
        "Bsync", DiagnosticSeverity.Info, isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor NoEntityMembers = new(
        "BSYNC005", "A synchronized document needs Id, UpdatedAt and Deleted",
        "'{0}' must declare Id, UpdatedAt and Deleted or derive from Bit.Bsync.BsyncEntity: members generated here would be invisible to System.Text.Json's generator",
        "Bsync", DiagnosticSeverity.Error, isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor UnknownJsonName = new(
        "BSYNC004", "Merge member needs a JSON name",
        "The JSON name of '{0}' depends on a naming policy the generator does not apply; give it [JsonPropertyName]",
        "Bsync", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor ImplicitCollection = new(
        "BSYNC006", "Give the document its collection name",
        "'{0}' takes its collection name '{1}' from the class name, so renaming the class would orphan its pending writes and server data; pin the name with [BsyncDocument(\"{1}\")]",
        "Bsync", DiagnosticSeverity.Warning, isEnabledByDefault: true,
        description: "The collection name keys a document's local replicas, pending operations and server feeds. Derived from the class name, it changes when the class is renamed, and data stored under the old name is no longer found. Name the collection in the attribute.");

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var documents = context.SyntaxProvider.ForAttributeWithMetadataName(
            DocumentAttribute,
            // A record class is a class too; a record struct is refused with BSYNC002.
            static (node, _) => node is ClassDeclarationSyntax or RecordDeclarationSyntax,
            static (ctx, _) => DocumentModel.From(ctx));
        var contexts = context.SyntaxProvider.ForAttributeWithMetadataName(
            SerializableAttribute,
            static (node, _) => node is ClassDeclarationSyntax,
            static (ctx, _) => ContextModel.From(ctx)).Collect();
        context.RegisterSourceOutput(documents.Combine(contexts), static (output, pair) => Emit(output, pair.Left, pair.Right));
    }

    private static void Emit(SourceProductionContext output, DocumentModel document, ImmutableArray<ContextModel> contexts)
    {
        if (!document.Supported)
        {
            output.ReportDiagnostic(Diagnostic.Create(NotPartial, document.Location.ToLocation(), document.Name));
            return;
        }

        if (!document.HasId || !document.HasUpdatedAt || !document.HasDeleted)
        {
            output.ReportDiagnostic(Diagnostic.Create(NoEntityMembers, document.Location.ToLocation(), document.Name));
            return;
        }

        if (!document.CollectionExplicit)
        {
            output.ReportDiagnostic(Diagnostic.Create(ImplicitCollection, document.Location.ToLocation(), document.Name, document.Collection));
        }

        var json = contexts.Where(c => c.Types.Contains(document.FullName)).OrderBy(c => c.FullName, StringComparer.Ordinal).FirstOrDefault();
        if (json is null)
        {
            output.ReportDiagnostic(Diagnostic.Create(NoJsonContext, document.Location.ToLocation(), document.Name));
        }

        if (document.CloneProblem is { } problem)
        {
            output.ReportDiagnostic(Diagnostic.Create(NoClone, document.Location.ToLocation(), document.Name, problem));
        }

        var camel = json?.CamelCase ?? false;
        var policyKnown = json is null || json.PolicyKnown;
        var sets = new List<string>();
        var counters = new List<string>();
        foreach (var property in document.Properties.Where(p => p.MergeAsSet || p.MergeAsCounter))
        {
            var name = property.JsonName ?? (policyKnown ? (camel ? Camel(property.Name) : property.Name) : null);
            if (name is null)
            {
                output.ReportDiagnostic(Diagnostic.Create(UnknownJsonName, document.Location.ToLocation(), property.Name));
                continue;
            }

            (property.MergeAsSet ? sets : counters).Add("/" + name.Replace("~", "~0").Replace("/", "~1"));
        }

        output.AddSource($"{document.HintName}.Bsync.g.cs", SourceText.From(Render(document, json, sets, counters), Encoding.UTF8));
    }

    private static string Render(DocumentModel d, ContextModel? json, List<string> sets, List<string> counters)
    {
        var s = new StringBuilder();
        s.AppendLine("// <auto-generated/> by the Bsync source generator (D4).");
        s.AppendLine("#nullable enable");
        s.AppendLine("#pragma warning disable CS1591");
        if (d.Namespace.Length > 0)
        {
            s.Append("namespace ").Append(d.Namespace).AppendLine(";");
        }

        s.AppendLine();
        s.Append(d.Accessibility).Append(d.IsRecord ? " partial record " : " partial class ").Append(d.Name);
        if (!d.ImplementsEntity)
        {
            s.Append(" : global::Bit.Bsync.IBsyncEntity");
        }

        s.AppendLine();
        s.AppendLine("{");
        s.AppendLine("    /// <summary>The collection name of the typed registrations.</summary>");
        s.Append("    public const string SyncCollection = ").Append(Literal(d.Collection)).AppendLine(";");
        s.AppendLine();
        if (d.CloneProblem is null)
        {
            s.AppendLine("    /// <summary>A deep copy without reflection or JSON (the session's cloner).</summary>");
            s.Append("    public static ").Append(d.Name).Append(" SyncClone(").Append(d.Name).AppendLine(" source)");
            s.AppendLine("    {");
            s.AppendLine("        global::System.ArgumentNullException.ThrowIfNull(source);");
            s.Append("        return new ").Append(d.Name).AppendLine();
            s.AppendLine("        {");
            foreach (var property in d.Properties.Where(p => p.Copy is not null))
            {
                s.Append("            ").Append(property.Name).Append(" = ").Append(property.Copy).AppendLine(",");
            }

            s.AppendLine("        };");
            s.AppendLine("    }");
            s.AppendLine();
        }

        s.AppendLine("    /// <summary>The local indexes of the properties marked [BsyncIndexed].</summary>");
        s.AppendLine("    public static class SyncIndexes");
        s.AppendLine("    {");
        foreach (var property in d.Properties.Where(p => p.IndexName is not null))
        {
            s.Append("        public static global::Bit.Bsync.BsyncIndex<").Append(d.Name).Append(", ").Append(property.Type).Append("> ").Append(property.Name)
                .Append(" { get; } = global::Bit.Bsync.BsyncIndex<").Append(d.Name).Append(">.Create<").Append(property.Type).Append(">(")
                .Append(Literal(property.IndexName!)).Append(", static document => document.").Append(property.Name).Append(", ")
                .Append(property.IndexVersion).AppendLine(");");
            s.AppendLine();
        }

        s.Append("        public static global::System.Collections.Generic.IReadOnlyList<global::Bit.Bsync.BsyncIndex<").Append(d.Name).Append(">> All { get; } = [")
            .Append(string.Join(", ", d.Properties.Where(p => p.IndexName is not null).Select(p => p.Name))).AppendLine("];");
        s.AppendLine("    }");
        s.AppendLine();
        s.AppendLine("    /// <summary>Three-way merge options of the members marked [BsyncMergeAsSet] and [BsyncMergeAsCounter].</summary>");
        s.AppendLine("    public static global::Bit.Bsync.BsyncThreeWayMergeOptions SyncMergeOptions { get; } = new()");
        s.AppendLine("    {");
        s.Append("        Sets = new global::System.Collections.Generic.HashSet<string>([").Append(string.Join(", ", sets.Select(Literal))).AppendLine("], global::System.StringComparer.Ordinal),");
        s.Append("        Counters = new global::System.Collections.Generic.HashSet<string>([").Append(string.Join(", ", counters.Select(Literal))).AppendLine("], global::System.StringComparer.Ordinal),");
        s.AppendLine("    };");
        s.AppendLine("}");

        if (json is not null)
        {
            var cloner = d.CloneProblem is null ? $"options with {{ Cloner = {d.Name}.SyncClone }}" : "options";
            s.AppendLine();
            s.Append("/// <summary>Typed registrations of <see cref=\"").Append(d.Name).AppendLine("\"/> (generated).</summary>");
            s.Append(d.Accessibility).Append(" static class ").Append(d.Name).AppendLine("BsyncRegistration");
            s.AppendLine("{");
            s.Append("    /// <summary>Adds the <c>").Append(d.Collection).Append("</c> collection to the client, with its JSON context (").Append(json.FullName.Replace("global::", string.Empty)).AppendLine("), indexes and cloner.</summary>");
            s.Append("    public static global::Bit.Bsync.BsyncClientBuilder Add").Append(d.Name).Append("(this global::Bit.Bsync.BsyncClientBuilder builder, string name = ").Append(d.Name).Append(".SyncCollection, string? schemaId = null, global::System.Func<global::Bit.Bsync.BsyncSessionOptions<").Append(d.Name).Append(">, global::Bit.Bsync.BsyncSessionOptions<").Append(d.Name).AppendLine(">>? configure = null) =>");
            s.Append("        builder.AddCollection<").Append(d.Name).Append(">(name, ").Append(json.FullName).Append(".Default, schemaId, ").Append(d.Name).Append(".SyncIndexes.All, options => { options = ").Append(cloner).AppendLine("; return configure is null ? options : configure(options); });");
            s.AppendLine();
            s.Append("    /// <summary>Adds the <c>").Append(d.Collection).AppendLine("</c> collection to the server, with its JSON context.</summary>");
            s.Append("    public static global::Bit.Bsync.BsyncServerBuilder Add").Append(d.Name).Append("(this global::Bit.Bsync.BsyncServerBuilder builder, string name = ").Append(d.Name).Append(".SyncCollection, string? schemaId = null, global::System.Func<global::Bit.Bsync.BsyncServerCollection<").Append(d.Name).Append(">, global::Bit.Bsync.BsyncServerCollection<").Append(d.Name).AppendLine(">>? configure = null) =>");
            s.Append("        builder.AddCollection<").Append(d.Name).Append(">(name, ").Append(json.FullName).AppendLine(".Default, schemaId, configure);");
            s.AppendLine("}");
        }

        return s.ToString();
    }

    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, quote: true);

    /// <summary>System.Text.Json's camel case (JsonNamingPolicy.CamelCase).</summary>
    internal static string Camel(string name)
    {
        if (name.Length == 0 || !char.IsUpper(name[0]))
        {
            return name;
        }

        var chars = name.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (i == 1 && !char.IsUpper(chars[i]))
            {
                break;
            }

            var hasNext = i + 1 < chars.Length;
            if (i > 0 && hasNext && !char.IsUpper(chars[i + 1]))
            {
                if (chars[i + 1] == ' ')
                {
                    chars[i] = char.ToLowerInvariant(chars[i]);
                }

                break;
            }

            chars[i] = char.ToLowerInvariant(chars[i]);
        }

        return new string(chars);
    }

    private sealed record ContextModel(string FullName, BsyncEquatableArray<string> Types, bool CamelCase, bool PolicyKnown)
    {
        public static ContextModel From(GeneratorAttributeSyntaxContext ctx)
        {
            var symbol = (INamedTypeSymbol)ctx.TargetSymbol;
            var types = ctx.Attributes
                .Select(a => a.ConstructorArguments.Length == 1 ? a.ConstructorArguments[0].Value as ITypeSymbol : null)
                .Where(t => t is not null)
                .Select(t => t!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat))
                .ToImmutableArray();
            var options = symbol.GetAttributes()
                .FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "System.Text.Json.Serialization.JsonSourceGenerationOptionsAttribute");
            // JsonSerializerDefaults.Web (1) starts from camel case; an explicit PropertyNamingPolicy replaces it.
            var web = options?.ConstructorArguments.Length == 1 && options.ConstructorArguments[0].Value is int defaults && defaults == 1;
            var named = options?.NamedArguments.FirstOrDefault(n => n.Key == "PropertyNamingPolicy");
            var policy = named is { Key: not null } explicitPolicy ? explicitPolicy.Value.Value as int? ?? 0 : web ? 1 : 0;
            return new(symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), new(types), policy == 1, policy is 0 or 1);
        }
    }

    private sealed record PropertyModel(string Name, string Type, string? Copy, string? JsonName, string? IndexName, int IndexVersion, bool MergeAsSet, bool MergeAsCounter);

    private sealed record LocationModel(string Path, TextSpan Span, LinePositionSpan Lines)
    {
        public Location ToLocation() => Location.Create(Path, Span, Lines);

        public static LocationModel From(Location location) =>
            new(location.SourceTree?.FilePath ?? string.Empty, location.SourceSpan, location.GetLineSpan().Span);
    }

    private sealed record DocumentModel(
        bool Supported,
        string Name,
        string FullName,
        string HintName,
        string Namespace,
        string Accessibility,
        string Collection,
        bool CollectionExplicit,
        bool IsRecord,
        bool ImplementsEntity,
        bool HasId,
        bool HasUpdatedAt,
        bool HasDeleted,
        string? CloneProblem,
        BsyncEquatableArray<PropertyModel> Properties,
        LocationModel Location)
    {
        public static DocumentModel From(GeneratorAttributeSyntaxContext ctx)
        {
            var symbol = (INamedTypeSymbol)ctx.TargetSymbol;
            var location = LocationModel.From(((TypeDeclarationSyntax)ctx.TargetNode).Identifier.GetLocation());
            var partial = symbol.DeclaringSyntaxReferences.All(r => r.GetSyntax() is TypeDeclarationSyntax c && c.Modifiers.Any(SyntaxKind.PartialKeyword));
            var supported = partial && symbol.TypeKind == TypeKind.Class && symbol.ContainingType is null && !symbol.IsGenericType && !symbol.IsStatic;
            var explicitCollection = ctx.Attributes[0].ConstructorArguments.Length == 1 && ctx.Attributes[0].ConstructorArguments[0].Value is string named && named.Length > 0
                ? named
                : null;
            var collection = explicitCollection ?? Camel(symbol.Name);

            var all = new List<IPropertySymbol>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var type = symbol; type is not null && type.SpecialType != SpecialType.System_Object; type = type.BaseType)
            {
                foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
                {
                    if (!property.IsStatic && !property.IsIndexer && property.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public && seen.Add(property.Name))
                    {
                        all.Add(property);
                    }
                }
            }

            string? problem = symbol.IsAbstract ? "the class is abstract" : null;
            if (problem is null && symbol.InstanceConstructors.Length > 0 && !symbol.InstanceConstructors.Any(c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public))
            {
                problem = "it has no public parameterless constructor";
            }

            // [JsonInclude] makes System.Text.Json read and write a member whatever its accessibility, so the cloner copies it
            // too. The generated SyncClone is a member of the class, so it can assign the class's own non-public members.
            for (var type = symbol; type is not null && type.SpecialType != SpecialType.System_Object; type = type.BaseType)
            {
                foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
                {
                    if (!property.IsStatic && !property.IsIndexer && property.DeclaredAccessibility != Microsoft.CodeAnalysis.Accessibility.Public
                        && JsonIncluded(property) && seen.Add(property.Name))
                    {
                        all.Add(property);
                    }
                }
            }

            var properties = new List<PropertyModel>();
            foreach (var property in all)
            {
                string? clone = null;
                var included = JsonIncluded(property);
                var settable = property.GetMethod is not null && property.SetMethod is { } setter
                    && (setter.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public || included);
                if (settable && !Assignable(symbol, property))
                {
                    problem ??= $"the member '{property.Name}' is serialized ([JsonInclude]) but its setter cannot be reached from '{symbol.Name}'";
                }
                else if (settable)
                {
                    clone = CloneOf(property.Type, "source." + property.Name);
                    if (clone is null && problem is null)
                    {
                        problem = $"the member '{property.Name}' of type '{property.Type.ToDisplayString()}' has no known copy";
                    }
                }
                else if (included && property.SetMethod is null)
                {
                    problem ??= $"the member '{property.Name}' is serialized ([JsonInclude]) but has no setter to copy it with";
                }

                string? jsonName = null;
                string? index = null;
                var version = 1;
                bool set = false, counter = false;
                foreach (var attribute in property.GetAttributes())
                {
                    switch (attribute.AttributeClass?.ToDisplayString())
                    {
                        case "System.Text.Json.Serialization.JsonPropertyNameAttribute":
                            jsonName = attribute.ConstructorArguments.FirstOrDefault().Value as string;
                            break;
                        case "Bit.Bsync.BsyncIndexedAttribute":
                            index = attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is string indexName ? indexName : Camel(property.Name);
                            version = attribute.NamedArguments.FirstOrDefault(n => n.Key == "Version").Value.Value as int? ?? 1;
                            break;
                        case "Bit.Bsync.BsyncMergeAsSetAttribute":
                            set = true;
                            break;
                        case "Bit.Bsync.BsyncMergeAsCounterAttribute":
                            counter = true;
                            break;
                    }
                }

                properties.Add(new PropertyModel(property.Name, property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier | SymbolDisplayMiscellaneousOptions.UseSpecialTypes)), clone, jsonName, index, version, set, counter));
            }

            // Fields of base classes too, as for properties: System.Text.Json serializes them, so the cloner must copy them.
            var members = new HashSet<string>(seen, StringComparer.Ordinal);
            for (var type = symbol; type is not null && type.SpecialType != SpecialType.System_Object; type = type.BaseType)
            {
                foreach (var field in type.GetMembers().OfType<IFieldSymbol>())
                {
                    // A field is serialized only with [JsonInclude] (or the context's IncludeFields): copy what is serialized.
                    if (field.IsStatic || field.IsConst || field.IsImplicitlyDeclared
                        || !(JsonIncluded(field) || field.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public)
                        || !members.Add(field.Name))
                    {
                        continue;
                    }

                    if (field.IsReadOnly)
                    {
                        if (JsonIncluded(field))
                        {
                            problem ??= $"the field '{field.Name}' is serialized ([JsonInclude]) but read-only";
                        }

                        continue;
                    }

                    if (!Reachable(symbol, field, field.DeclaredAccessibility))
                    {
                        problem ??= $"the field '{field.Name}' is serialized ([JsonInclude]) but cannot be assigned from '{symbol.Name}'";
                        continue;
                    }

                    var copy = CloneOf(field.Type, "source." + field.Name);
                    if (copy is null)
                    {
                        problem ??= $"the member '{field.Name}' of type '{field.Type.ToDisplayString()}' has no known copy";
                    }

                    properties.Add(new PropertyModel(field.Name, field.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), copy, null, null, 1, false, false));
                }
            }

            var entity = symbol.AllInterfaces.Any(i => i.ToDisplayString() == "Bit.Bsync.IBsyncEntity");
            var ns = symbol.ContainingNamespace.IsGlobalNamespace ? string.Empty : symbol.ContainingNamespace.ToDisplayString();
            return new(
                supported,
                symbol.Name,
                symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                (ns.Length > 0 ? ns + "." : string.Empty) + symbol.Name,
                ns,
                symbol.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public ? "public" : "internal",
                collection,
                explicitCollection is not null,
                symbol.IsRecord,
                entity,
                seen.Contains("Id"),
                seen.Contains("UpdatedAt"),
                seen.Contains("Deleted"),
                problem,
                new(properties.ToImmutableArray()),
                location);
        }

        private static bool JsonIncluded(ISymbol member) =>
            member.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.Text.Json.Serialization.JsonIncludeAttribute");

        /// <summary>Whether an object initializer inside <paramref name="document"/> may assign <paramref name="property"/>.</summary>
        private static bool Assignable(INamedTypeSymbol document, IPropertySymbol property) =>
            Reachable(document, property, property.SetMethod!.DeclaredAccessibility);

        /// <summary>Whether code inside <paramref name="document"/> may assign <paramref name="member"/>, whose setter has <paramref name="accessibility"/>.</summary>
        private static bool Reachable(INamedTypeSymbol document, ISymbol member, Microsoft.CodeAnalysis.Accessibility accessibility) =>
            SymbolEqualityComparer.Default.Equals(member.ContainingType, document)
            || accessibility switch
            {
                Microsoft.CodeAnalysis.Accessibility.Public or Microsoft.CodeAnalysis.Accessibility.Protected or Microsoft.CodeAnalysis.Accessibility.ProtectedOrInternal => true,
                Microsoft.CodeAnalysis.Accessibility.Internal or Microsoft.CodeAnalysis.Accessibility.ProtectedAndInternal =>
                    SymbolEqualityComparer.Default.Equals(member.ContainingAssembly, document.ContainingAssembly),
                _ => false,
            };

        /// <summary>An expression copying <paramref name="source"/> deeply enough, or null when the type is not known.</summary>
        private static string? CloneOf(ITypeSymbol type, string source)
        {
            if (Simple(type))
            {
                return source;
            }

            if (type is IArrayTypeSymbol { Rank: 1 } array && Simple(array.ElementType))
            {
                return $"{source} is null ? null! : ({array.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}){source}.Clone()";
            }

            if (type is not INamedTypeSymbol { IsGenericType: true } named)
            {
                return null;
            }

            var definition = named.OriginalDefinition.ToDisplayString();
            var arguments = named.TypeArguments;
            if (definition.StartsWith("System.Collections.Immutable.", StringComparison.Ordinal) && arguments.All(Simple))
            {
                return source;
            }

            var display = named.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            string Arg(int i) => arguments[i].ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            switch (definition)
            {
                case "System.Collections.Generic.List<T>" when Simple(arguments[0]):
                    return $"{source} is null ? null! : new {display}({source})";
                case "System.Collections.Generic.HashSet<T>" when Simple(arguments[0]):
                    return $"{source} is null ? null! : new {display}({source}, {source}.Comparer)";
                case "System.Collections.Generic.Dictionary<TKey, TValue>" when Simple(arguments[0]) && Simple(arguments[1]):
                    return $"{source} is null ? null! : new {display}({source}, {source}.Comparer)";
                case "System.Collections.Generic.IReadOnlyList<T>" or "System.Collections.Generic.IList<T>" or "System.Collections.Generic.ICollection<T>"
                    or "System.Collections.Generic.IReadOnlyCollection<T>" or "System.Collections.Generic.IEnumerable<T>" when Simple(arguments[0]):
                    return $"{source} is null ? null! : new global::System.Collections.Generic.List<{Arg(0)}>({source})";
                case "System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>" or "System.Collections.Generic.IDictionary<TKey, TValue>" when Simple(arguments[0]) && Simple(arguments[1]):
                    return $"{source} is null ? null! : new global::System.Collections.Generic.Dictionary<{Arg(0)}, {Arg(1)}>({source})";
                case "System.Collections.Generic.ISet<T>" or "System.Collections.Generic.IReadOnlySet<T>" when Simple(arguments[0]):
                    return $"{source} is null ? null! : new global::System.Collections.Generic.HashSet<{Arg(0)}>({source})";
                default:
                    return null;
            }
        }

        /// <summary>
        /// Copied by assignment: strings, primitives, enums, known immutable structs (JsonElement, BsyncHlcTimestamp, Guid,
        /// DateTimeOffset, ...), nullables of these, and structs declared in source whose instance fields all are. Any other
        /// struct may hold a mutable reference (a list), which assignment would share with the source.
        /// </summary>
        private static bool Simple(ITypeSymbol type) => Simple(type, 0);

        private static bool Simple(ITypeSymbol type, int depth)
        {
            if (type.SpecialType == SpecialType.System_String)
            {
                return true;
            }

            if (!type.IsValueType || type is not INamedTypeSymbol named)
            {
                return false;
            }

            if (named.TypeKind == TypeKind.Enum || named.SpecialType != SpecialType.None)
            {
                return true; // primitives, decimal, DateTime
            }

            if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            {
                return Simple(named.TypeArguments[0], depth);
            }

            switch (named.OriginalDefinition.ToDisplayString())
            {
                case "System.Guid" or "System.DateTimeOffset" or "System.TimeSpan" or "System.DateOnly" or "System.TimeOnly"
                    or "System.Half" or "System.Int128" or "System.UInt128" or "System.Numerics.BigInteger"
                    or "System.Text.Json.JsonElement" or "Bit.Bsync.BsyncHlcTimestamp":
                    return true;
            }

            // A struct of another assembly may keep private fields this compilation cannot see: only source structs are
            // inspected (value tuples expose theirs).
            var tuple = named.IsTupleType || named.OriginalDefinition.ToDisplayString().StartsWith("System.ValueTuple", StringComparison.Ordinal);
            if (depth > 8 || (!tuple && named.DeclaringSyntaxReferences.Length == 0))
            {
                return false;
            }

            return named.GetMembers().OfType<IFieldSymbol>().Where(static f => !f.IsStatic && !f.IsConst).All(f => Simple(f.Type, depth + 1));
        }
    }
}
