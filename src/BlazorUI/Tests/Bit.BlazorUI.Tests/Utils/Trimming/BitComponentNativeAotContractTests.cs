using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils.Trimming;

/// <summary>
/// Blazor creates a component from its type, which OpenComponent - and the JS interop helpers a component passes itself
/// to - annotate with DynamicallyAccessedMembers.All. The trimmer of a Native AOT app then keeps for reflection every
/// member of the component, of its base types, of its nested types and of theirs, and warns on each one reflection cannot
/// use safely: a nested enum brings System.Enum's GetValues(Type), which requires dynamic code (IL3050), and a field with
/// a DynamicallyAccessedMembers of its own is one reflection could write any type into (IL2110). Blazor never touches
/// either, yet the warning lands in the code of every app that renders the component, so no component carries one.
/// </summary>
[TestClass]
public sealed class BitComponentNativeAotContractTests
{
    private static readonly Assembly[] Packages = [typeof(BitButton).Assembly, typeof(BitDataGrid<>).Assembly, typeof(BitAiChat).Assembly];

    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    [TestMethod]
    public void NoComponentShouldKeepAMemberANativeAotAppWarnsAbout()
    {
        var components = Packages.SelectMany(LoadableTypes.Of).Where(typeof(IComponent).IsAssignableFrom).ToArray();

        Assert.IsGreaterThan(250, components.Length, "Found fewer components than the packages have; the scan is broken.");

        var findings = components.SelectMany(component => KeptForReflection(component).SelectMany(Unsafe).Select(finding => $"{component.Name}: {finding}"))
                                 .Distinct()
                                 .Order(StringComparer.Ordinal)
                                 .ToArray();

        Assert.IsEmpty(findings, "These components keep, through the DynamicallyAccessedMembers.All of their type, a member a Native AOT app " +
                                 "warns about in its own code wherever it renders them. Move a nested enum out of the component, and keep " +
                                 "an annotated field out of it:\n" + string.Join('\n', findings));
    }

    [TestMethod]
    public void TheScanShouldReachWhatANestedEnumBrings()
    {
        Assert.Contains("System.Enum.GetValues requires dynamic code", KeptForReflection(typeof(WithNestedEnum)).SelectMany(Unsafe).ToArray());
    }

    // What DynamicallyAccessedMembers.All keeps of a type, as the trimmer reads it: the type, its nested types, its base
    // types and its interfaces, and the same of each of them.
    private static HashSet<Type> KeptForReflection(Type type)
    {
        var kept = new HashSet<Type>();
        Visit(type);
        return kept;

        void Visit(Type? current)
        {
            if (current is null) return;
            if (current.IsGenericType) current = current.GetGenericTypeDefinition();
            if (kept.Add(current) is false) return;

            // The private nested types of the runtime's CoreLib are not those of the one a Native AOT app compiles with.
            if (current.Assembly != typeof(object).Assembly)
            {
                foreach (var nested in current.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)) Visit(nested);
            }

            Visit(current.BaseType);
            foreach (var implemented in current.GetInterfaces()) Visit(implemented);
        }
    }

    private static IEnumerable<string> Unsafe(Type type)
    {
        foreach (var method in type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared)))
        {
            var name = $"{type.FullName}.{method.Name}";

            if (method.IsDefined(typeof(RequiresDynamicCodeAttribute), false)) yield return $"{name} requires dynamic code";
            if (method.IsDefined(typeof(RequiresUnreferencedCodeAttribute), false)) yield return $"{name} requires unreferenced code";
            if (method.GetParameters().Any(p => p.IsDefined(typeof(DynamicallyAccessedMembersAttribute), false))) yield return $"{name} has an annotated parameter";
        }

        foreach (var field in type.GetFields(Declared).Where(f => f.IsDefined(typeof(DynamicallyAccessedMembersAttribute), false)))
        {
            yield return $"{type.FullName}.{field.Name} is an annotated field";
        }
    }

    private sealed class WithNestedEnum : ComponentBase
    {
        private enum Kind { One }
    }
}
