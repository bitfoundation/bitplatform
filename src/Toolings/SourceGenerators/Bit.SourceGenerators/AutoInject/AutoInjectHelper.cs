using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Bit.SourceGenerators;

internal static class AutoInjectHelper
{
    public static readonly string AutoInjectAttributeFullName = "Microsoft.Extensions.DependencyInjection.AutoInjectAttribute"; //typeof(AutoInjectAttribute).FullName;

    public static readonly StringComparer MemberNameComparer = StringComparer.InvariantCulture;

    public static IReadOnlyCollection<ISymbol> GetBaseClassEligibleMembers(INamedTypeSymbol? classSymbol, INamedTypeSymbol? attributeSymbol)
    {
        if (classSymbol is null)
            throw new ArgumentNullException(nameof(classSymbol));

        if (attributeSymbol is null)
            throw new ArgumentNullException(nameof(attributeSymbol));


        bool hasBase = false;
        List<ISymbol> result = new List<ISymbol>();
        INamedTypeSymbol? currentClass = classSymbol;

        do
        {
            if (currentClass.BaseType is not null)
            {
                INamedTypeSymbol baseType = currentClass.BaseType;
                string baseMetadataName = baseType.ToDisplayString();
                if (baseMetadataName != "System.Object")
                {
                    var baseEligibleFields = baseType
                        .GetMembers()
                        .Where(m =>
                            m.Kind == SymbolKind.Field &&
                            string.IsNullOrEmpty(m.Name) is false &&
                            m.GetAttributes()
                                .Any(a => a.AttributeClass is not null &&
                                          a.AttributeClass.MetadataName == attributeSymbol.MetadataName))
                        .ToList();

                    var baseEligibleProperties = baseType
                        .GetMembers()
                        .Where(m =>
                            m.Kind == SymbolKind.Property &&
                            string.IsNullOrEmpty(m.Name) is false &&
                            m.GetAttributes()
                                .Any(a => a.AttributeClass is not null &&
                                          a.AttributeClass.MetadataName == attributeSymbol.MetadataName))
                        .ToList();

                    result.AddRange(baseEligibleFields);
                    result.AddRange(baseEligibleProperties);
                    currentClass = baseType;
                    hasBase = true;
                }
                else
                {
                    hasBase = false;
                }
            }
            else
            {
                hasBase = false;
            }
        } while (hasBase);

        return result.OrderBy(o => o.Name, MemberNameComparer).ToList();
    }

    /// <summary>
    /// The parameters of the constructor <see cref="AutoInjectSourceGenerator"/> writes for a class, in their order, each with
    /// whether it defaults to null; null when it writes none. Another generator can't see that constructor, so this follows
    /// the same rules: the class's own [AutoInject] members and those of its base classes, ordered as the generated constructor
    /// orders them.
    /// </summary>
    public static IReadOnlyList<(ITypeSymbol Type, bool IsNullable)>? GetGeneratedConstructorParameters(INamedTypeSymbol classSymbol, INamedTypeSymbol? attributeSymbol)
    {
        if (attributeSymbol is null ||
            classSymbol.TypeKind is not (TypeKind.Class or TypeKind.Struct) ||
            BitSourceGeneratorUtil.HasNamedContainingTypes(classSymbol) is false ||
            classSymbol.AllInterfaces.Any(i => i.ToDisplayString() == "Microsoft.AspNetCore.Components.IComponent"))
            return null;

        var directMembers = classSymbol.GetMembers()
            .Where(m => m.Kind is SymbolKind.Field or SymbolKind.Property &&
                        string.IsNullOrEmpty(m.Name) is false &&
                        m.GetAttributes().Any(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attributeSymbol)))
            .OrderBy(m => m.Name, MemberNameComparer)
            .ToList();

        if (directMembers.Count == 0 && (classSymbol.BaseType is null || classSymbol.BaseType.ToDisplayString() == "System.Object"))
            return null;

        var baseMembers = GetBaseClassEligibleMembers(classSymbol, attributeSymbol);

        if (directMembers.Count == 0 && baseMembers.Count == 0)
            return null;

        return directMembers.Concat(baseMembers)
            .Select(m => m is IFieldSymbol f ? (Name: f.Name, Type: f.Type, IsNullable: f.NullableAnnotation is NullableAnnotation.Annotated)
                                             : (Name: m.Name, Type: ((IPropertySymbol)m).Type, IsNullable: ((IPropertySymbol)m).NullableAnnotation is NullableAnnotation.Annotated))
            .OrderBy(p => p.IsNullable)
            .ThenBy(p => p.Name, MemberNameComparer)
            .Select(p => (p.Type, p.IsNullable))
            .ToList();
    }

    public static IReadOnlyList<string> GetUniqueNames(IEnumerable<string> names)
    {
        var usedNames = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>();

        foreach (var name in names)
        {
            var uniqueName = name;
            for (var suffix = 2; usedNames.Add(uniqueName) is false; suffix++)
            {
                uniqueName = $"{name}{suffix}";
            }
            result.Add(uniqueName);
        }

        return result;
    }

    public static string FormatMemberName(string? memberName)
    {
        if (string.IsNullOrEmpty(memberName))
            throw new ArgumentNullException(nameof(memberName));

        memberName = memberName!.TrimStart('_');
        if (memberName.Length == 0)
            return string.Empty;

        if (memberName.Length == 1)
            return memberName.ToUpper(CultureInfo.InvariantCulture);

        return memberName.Substring(0, 1).ToUpper(CultureInfo.InvariantCulture) + memberName.Substring(1);
    }

    public static bool IsContainingSymbolEqualToContainingNamespace(INamedTypeSymbol? @class)
    {
        if (@class is null)
            throw new ArgumentNullException(nameof(@class));

        return @class.ContainingSymbol.Equals(@class.ContainingNamespace, SymbolEqualityComparer.Default);
    }

    public static string GenerateClassName(INamedTypeSymbol classSymbol)
    {
        if (classSymbol is null)
            throw new ArgumentException("The classSymbol can't be null");

        var className = BitSourceGeneratorUtil.EscapeIdentifier(classSymbol.Name);

        if (classSymbol.IsGenericType)
        {
            var arguments = string.Join(", ", classSymbol.TypeParameters.Select(x => x.Name));
            return $"{className}<{arguments}>";
        }

        return className;
    }
}
