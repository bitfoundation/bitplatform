using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Bit.BlazorUI.SourceGenerators.Component;

[Generator]
public class ComponentSourceGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var parameterProvider = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "Microsoft.AspNetCore.Components.ParameterAttribute",
                predicate: static (node, _) => IsPartialClassProperty(node),
                transform: static (ctx, ct) => ExtractBlazorParameter(ctx, ct))
            .Where(static p => p is not null)
            .Select(static (p, _) => p!.Value);

        var cascadingProvider = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "Microsoft.AspNetCore.Components.CascadingParameterAttribute",
                predicate: static (node, _) => IsPartialClassProperty(node),
                transform: static (ctx, ct) => ExtractBlazorParameter(ctx, ct))
            .Where(static p => p is not null)
            .Select(static (p, _) => p!.Value);

        var combined = parameterProvider.Collect()
            .Combine(cascadingProvider.Collect())
            .Select(static (pair, _) =>
                pair.Left
                    .AddRange(pair.Right)
                    .GroupBy(static p => (p.ContainingTypeFullName, p.PropertyName))
                    .Select(static g => g.First())
                    .ToImmutableArray());

        context.RegisterSourceOutput(combined, static (spc, parameters) => Execute(spc, parameters));
    }

    private static bool IsPartialClassProperty(SyntaxNode node)
    {
        return node is PropertyDeclarationSyntax prop &&
               prop.Parent is (ClassDeclarationSyntax or RecordDeclarationSyntax) and TypeDeclarationSyntax typeDecl &&
               typeDecl.Modifiers.Any(m => m.IsKind(SyntaxKind.PartialKeyword));
    }

    private static BlazorParameter? ExtractBlazorParameter(GeneratorAttributeSyntaxContext ctx, CancellationToken ct)
    {
        if (ctx.TargetSymbol is not IPropertySymbol prop) return null;

        var containingType = prop.ContainingType;
        if (containingType is null) return null;

        var compilation = ctx.SemanticModel.Compilation;
        var componentBaseType = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Components.ComponentBase");
        var bitComponentBaseType = compilation.GetTypeByMetadataName("Bit.BlazorUI.BitComponentBase");

        // Legacy syntax receiver did not filter by base type; omitting that preserves parity with ISyntaxContextReceiver output volume.

        // Legacy syntax receiver skipped when any member was named SetParametersAsync (method, property, etc.).
        if (ContainingTypeDeclaresSetParametersAsyncName(containingType)) return null;

        var attrs = prop.GetAttributes();
        var resetClassBuilder = attrs.Any(a => a.AttributeClass?.ToDisplayString() == "Bit.BlazorUI.ResetClassBuilderAttribute");
        var resetStyleBuilder = attrs.Any(a => a.AttributeClass?.ToDisplayString() == "Bit.BlazorUI.ResetStyleBuilderAttribute");
        var isTwoWayBound = attrs.Any(a => a.AttributeClass?.ToDisplayString() == "Bit.BlazorUI.TwoWayBoundAttribute");

        var callOnSetAttr = attrs.SingleOrDefault(a => a.AttributeClass?.ToDisplayString() == "Bit.BlazorUI.CallOnSetAttribute");
        var callOnSetName = callOnSetAttr?.ConstructorArguments.FirstOrDefault().Value as string;

        var callOnSetAsyncAttr = attrs.SingleOrDefault(a => a.AttributeClass?.ToDisplayString() == "Bit.BlazorUI.CallOnSetAsyncAttribute");
        var callOnSetAsyncName = callOnSetAsyncAttr?.ConstructorArguments.FirstOrDefault().Value as string;

        // A [CallOnSet] naming a method that returns a Task or a ValueTask would have the generated code call it
        // without awaiting it: its work would run on past the parameter pass, and whatever it throws would go
        // unobserved. Such a hook is awaited like a [CallOnSetAsync] one instead. A params object applies its values
        // from the synchronous OnParametersSet, which can await neither, so BitParamsContractTests fails on a
        // parameter a params type supplies whose hook is either one.
        if (callOnSetName is not null && callOnSetAsyncName is null && ReturnsAwaitable(containingType, callOnSetName))
        {
            callOnSetAsyncName = callOnSetName;
            callOnSetName = null;
        }

        var classNameForCode = BuildClassNameForCode(containingType);
        var isBaseTypeComponentBase = containingType.BaseType is not null &&
            componentBaseType is not null &&
            SymbolEqualityComparer.Default.Equals(containingType.BaseType, componentBaseType);
        var inheritsFromBit = InheritsFromBitComponentBase(containingType, bitComponentBaseType);
        var tracksSetByMarkup = inheritsFromBit && CanAccessBitComponentBaseMember(containingType, compilation, bitComponentBaseType!, "IsSetByMarkup");
        var takesParametersDictionary = inheritsFromBit && CanAccessBitComponentBaseMember(containingType, compilation, bitComponentBaseType!, "TakeParametersDictionary");
        var isCascadedParams = tracksSetByMarkup && IsCascadedParams(prop, compilation);
        var generalParams = isCascadedParams ? GetGeneralParams(prop, compilation) : null;

        return new BlazorParameter(
            ContainingTypeFullName: containingType.ToDisplayString(),
            ClassName: containingType.Name,
            ClassNameForCode: classNameForCode,
            ClassNamespace: containingType.ContainingNamespace.ToDisplayString(),
            IsBaseTypeComponentBase: isBaseTypeComponentBase,
            InheritsFromBitComponentBase: inheritsFromBit,
            PropertyName: prop.Name,
            PropertyType: prop.Type.ToDisplayString(),
            NeedsNullGuard: prop.Type.IsReferenceType is false && prop.Type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T,
            ResetClassBuilder: resetClassBuilder,
            ResetStyleBuilder: resetStyleBuilder,
            IsTwoWayBound: isTwoWayBound,
            CallOnSetMethodName: callOnSetName,
            CallOnSetAsyncMethodName: callOnSetAsyncName,
            TracksSetByMarkup: tracksSetByMarkup,
            TakesParametersDictionary: takesParametersDictionary,
            IsCascadedParams: isCascadedParams,
            CascadedParamsTypeName: isCascadedParams ? prop.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString() : null,
            CascadedParamsName: isCascadedParams ? GetCascadingName(prop) : null,
            GeneralParamsTypeName: generalParams?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            GeneralParamsTypeArguments: generalParams is null ? null : string.Join(", ", ((INamedTypeSymbol)prop.Type).TypeArguments.Select(a => a.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat))));
    }

    /// <summary>
    /// Whether the class can use an internal member of BitComponentBase (add its own parameters to the IsSetByMarkup
    /// answer, take the dictionary of a pass), which it only can from inside the assemblies that see that member.
    /// </summary>
    private static bool CanAccessBitComponentBaseMember(INamedTypeSymbol type, Compilation compilation, INamedTypeSymbol bitComponentBaseType, string memberName)
    {
        var member = bitComponentBaseType.GetMembers(memberName).FirstOrDefault();

        return member is not null && compilation.IsSymbolAccessibleWithin(member, type);
    }

    /// <summary>
    /// Whether the parameterless method of the type (or of one of its base types) the name points at returns a Task
    /// or a ValueTask, generic or not.
    /// </summary>
    private static bool ReturnsAwaitable(INamedTypeSymbol type, string methodName)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            var method = current.GetMembers(methodName).OfType<IMethodSymbol>().FirstOrDefault(m => m.Parameters.Length == 0);

            if (method is null) continue;

            var returnType = method.ReturnType.OriginalDefinition.ToDisplayString();

            return returnType is "System.Threading.Tasks.Task" or "System.Threading.Tasks.Task<TResult>"
                              or "System.Threading.Tasks.ValueTask" or "System.Threading.Tasks.ValueTask<TResult>";
        }

        return false;
    }

    /// <summary>
    /// Whether the property is the cascading parameter a component takes its params object by, which the restore of
    /// BitComponentBase then reads directly rather than through reflection on every render.
    /// </summary>
    private static bool IsCascadedParams(IPropertySymbol prop, Compilation compilation)
    {
        var paramsType = compilation.GetTypeByMetadataName("Bit.BlazorUI.IBitComponentParams");

        if (paramsType is null) return false;

        var isCascading = prop.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "Microsoft.AspNetCore.Components.CascadingParameterAttribute");

        return isCascading && prop.Type.AllInterfaces.Contains(paramsType, SymbolEqualityComparer.Default);
    }

    /// <summary>
    /// The params type a component of a generic type reads beside its own whatever its type arguments: the one of the same
    /// name with none, if it is an IBitGeneralParams.
    /// </summary>
    private static INamedTypeSymbol? GetGeneralParams(IPropertySymbol prop, Compilation compilation)
    {
        if (prop.Type is not INamedTypeSymbol { IsGenericType: true } type) return null;

        var marker = compilation.GetTypeByMetadataName("Bit.BlazorUI.IBitGeneralParams");
        var general = compilation.GetTypeByMetadataName($"{type.ContainingNamespace.ToDisplayString()}.{type.Name}");

        return marker is not null && general is not null && general.AllInterfaces.Contains(marker, SymbolEqualityComparer.Default) ? general : null;
    }

    /// <summary>
    /// The Name of the property's CascadingParameter attribute, which together with its type is the key a BitParams scope
    /// holds its params object by.
    /// </summary>
    private static string? GetCascadingName(IPropertySymbol prop)
    {
        var attribute = prop.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "Microsoft.AspNetCore.Components.CascadingParameterAttribute");

        return attribute?.NamedArguments.FirstOrDefault(a => a.Key == "Name").Value.Value as string;
    }

    private static void Execute(SourceProductionContext spc, ImmutableArray<BlazorParameter> parameters)
    {
        foreach (var group in parameters.GroupBy(p => p.ContainingTypeFullName))
        {
            var list = group.ToList();
            var first = list[0];
            string source = GeneratePartialClass(first, list);
            spc.AddSource($"{EscapeForHint(first.ContainingTypeFullName)}_SetParametersAsync.AutoGenerated.cs", SourceText.From(source, Encoding.UTF8));
        }
    }

    private static string GeneratePartialClass(BlazorParameter classInfo, List<BlazorParameter> parameters)
    {
        var namespaceName = classInfo.ClassNamespace;
        var className = classInfo.ClassNameForCode;
        var twoWayParameters = parameters.Where(p => p.IsTwoWayBound).ToArray();
        var isBaseTypeComponentBase = classInfo.IsBaseTypeComponentBase;
        var takesParametersDictionary = classInfo.TakesParametersDictionary;
        // A class right on ComponentBase hands nothing on, so it walks the view itself - unless it awaits on the way, past
        // which a view may not be read any more.
        var walksView = isBaseTypeComponentBase && parameters.All(p => string.IsNullOrWhiteSpace(p.CallOnSetAsyncMethodName));
        var awaitsOnSet = parameters.Any(p => string.IsNullOrWhiteSpace(p.CallOnSetAsyncMethodName) is false);
        // A class that sees the internals of BitComponentBase counts its passes on the one counter there, which every
        // class of the hierarchy moves, so a pass awaiting in a base class sees a newer one still awaiting in a derived
        // class; any other class keeps a counter of its own.
        var passCounter = takesParametersDictionary ? "SetParametersPass" : "__setParametersPass";
        // A class reading one params object by a name also reads whatever else is cascaded under that name, through a
        // property typed so that every value of the name reaches it: the scope a BitParams cascades under every name it
        // lists, or a params object of the app's own. Being one cascading parameter, it gets the nearer of the two, which
        // is how a BitParams and a CascadingValue of the app's own take turns by where they are, as two CascadingValues
        // do. A class that reads more than one params object is left to the reflection of BitComponentBase, which then
        // reads none of them.
        var cascadedParams = parameters.Where(p => p.IsCascadedParams).ToArray();
        BlazorParameter? paramsCascade = cascadedParams.Length == 1 && cascadedParams[0].CascadedParamsName is not null ? cascadedParams[0] : null;
        var paramsCascadeName = paramsCascade is null ? null : $"__{paramsCascade.Value.PropertyName}Cascade";
        // A class reading a params object for every type argument too reads it through a cascading parameter of its own as
        // well: the one above holds the nearest value of the name, which may be one the class cannot read at all. It is typed
        // as the interface of such an object, which a CascadingValue of its class matches: one naming the class would keep
        // the class's Name in a trimmed app that never creates one.
        var generalCascadeName = paramsCascade?.GeneralParamsTypeName is null ? null : $"__{paramsCascade.Value.PropertyName}General";

        StringBuilder builder = new StringBuilder($@"using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

// A parameter marked obsolete is still a parameter: it has to keep being assigned here for as long as it
// exists, and the deprecation is a message for whoever sets it, not for the code that reads the set value.
#pragma warning disable CS0618

namespace {namespaceName}
{{
    public partial class {className}
    {{
");
        // Which of the class's parameters the markup set on the current pass, one bit a parameter at its index in the
        // switch below, rather than their names in a set that every pass cleared and filled again (see __IsAssigned).
        for (var field = 0; field <= (parameters.Count - 1) / 64; field++)
        {
            builder.AppendLine($"        private ulong __assignedParameters{field};");
        }
        if (awaitsOnSet && takesParametersDictionary is false)
        {
            builder.AppendLine("        private int __setParametersPass;");
        }
        if (paramsCascade is { } cascade)
        {
            builder.AppendLine($"        [global::Microsoft.AspNetCore.Components.CascadingParameter(Name = {SymbolDisplay.FormatLiteral(cascade.CascadedParamsName!, quote: true)})]");
            builder.AppendLine($"        private object? {paramsCascadeName} {{ get; set; }}");
            if (generalCascadeName is not null)
            {
                builder.AppendLine($"        [global::Microsoft.AspNetCore.Components.CascadingParameter(Name = {SymbolDisplay.FormatLiteral(cascade.CascadedParamsName!, quote: true)})]");
                builder.AppendLine($"        private global::Bit.BlazorUI.IBitGeneralParams? {generalCascadeName} {{ get; set; }}");
            }
        }
        builder.AppendLine("");
        foreach (var par in twoWayParameters)
        {
            builder.AppendLine($"        private bool {par.PropertyName}HasBeenSet;");
            builder.AppendLine($"        [Parameter] public EventCallback<{par.PropertyType}> {par.PropertyName}Changed {{ get; set; }}");
        }
        if (twoWayParameters.Length > 0) builder.AppendLine("");
        builder.AppendLine($@"        [global::System.Diagnostics.DebuggerNonUserCode]
        [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
        public override {(awaitsOnSet ? "async " : "")}Task SetParametersAsync(ParameterView parameters)
        {{");
        for (var field = 0; field <= (parameters.Count - 1) / 64; field++)
        {
            builder.AppendLine($"            __assignedParameters{field} = 0;");
        }
        if (awaitsOnSet)
        {
            builder.AppendLine($"            var __pass = ++{passCounter};");
        }
        foreach (var par in twoWayParameters)
        {
            builder.AppendLine($"            {par.PropertyName}HasBeenSet = false;");
        }
        // A params cascade that no longer reaches the component is absent from the ParameterView rather than
        // passed as null, so it is cleared first; otherwise the last one it saw would keep being applied.
        foreach (var par in parameters.Where(p => p.IsCascadedParams))
        {
            builder.AppendLine($"            {par.PropertyName} = default!;");
        }
        if (paramsCascadeName is not null)
        {
            builder.AppendLine($"            {paramsCascadeName} = null;");
        }
        if (generalCascadeName is not null)
        {
            builder.AppendLine($"            {generalCascadeName} = null;");
        }
        // The dictionary is this pass's own, so it needs no copy to enumerate: removing an entry does not invalidate the
        // enumerator of a dictionary. It is filled from the view itself rather than cast from ToDictionary, whose
        // concrete type is no part of its contract.
        if (takesParametersDictionary)
        {
            builder.AppendLine("            var parametersDictionary = TakeParametersDictionary(parameters);");
        }
        else if (walksView is false)
        {
            builder.AppendLine("            var parametersDictionary = new Dictionary<string, object?>();");
            builder.AppendLine("            foreach (var parameter in parameters)");
            builder.AppendLine("            {");
            builder.AppendLine("                parametersDictionary[parameter.Name] = parameter.Value;");
            builder.AppendLine("            }");
        }
        var loopStart = builder.Length;
        builder.AppendLine($"            foreach (var parameter in {(walksView ? "parameters" : "parametersDictionary")})");
        builder.AppendLine("            {");
        builder.AppendLine($"                switch (parameter.{(walksView ? "Name" : "Key")})");
        builder.AppendLine("                {");
        if (paramsCascadeName is not null)
        {
            builder.AppendLine($"                    case nameof({paramsCascadeName}):");
            builder.AppendLine($"                       {paramsCascadeName} = parameter.Value;");
            builder.AppendLine("                       parametersDictionary.Remove(parameter.Key);");
            builder.AppendLine("                       break;");
        }
        if (generalCascadeName is not null)
        {
            builder.AppendLine($"                    case nameof({generalCascadeName}):");
            builder.AppendLine($"                       {generalCascadeName} = (global::Bit.BlazorUI.IBitGeneralParams?)parameter.Value;");
            builder.AppendLine("                       parametersDictionary.Remove(parameter.Key);");
            builder.AppendLine("                       break;");
        }
        for (var index = 0; index < parameters.Count; index++)
        {
            var par = parameters[index];
            var paramName = par.PropertyName;
            var varName = $"@{paramName.ToLowerInvariant()}";
            var paramType = par.PropertyType;
            builder.AppendLine($"                    case nameof({paramName}):");
            builder.AppendLine($"                       {AssignedField(index)} |= {AssignedBit(index)};");
            if (par.IsTwoWayBound)
            {
                builder.AppendLine($"                       {paramName}HasBeenSet = true;");
            }
            // The null check is only there for the types a cast of null would throw on, so any other type is assigned in
            // one step: a branch fewer per parameter, and less IL for the WebAssembly interpreter to walk.
            var value = par.NeedsNullGuard
                ? $"parameter.Value is null ? default! : ({paramType})parameter.Value"
                : $"({paramType})parameter.Value!";
            builder.AppendLine($"                       var {varName} = {value};");
            if (par.ResetClassBuilder || par.ResetStyleBuilder || string.IsNullOrWhiteSpace(par.CallOnSetMethodName) is false || string.IsNullOrWhiteSpace(par.CallOnSetAsyncMethodName) is false)
            {
                builder.AppendLine($"                       var notEquals{paramName} = EqualityComparer<{paramType}>.Default.Equals({paramName}, {varName}) is false;");
            }
            builder.AppendLine($"                       {paramName} = {varName};");
            if (par.ResetClassBuilder)
            {
                builder.AppendLine($"                       if (notEquals{paramName}) ClassBuilder.Reset();");
            }
            if (par.ResetStyleBuilder)
            {
                builder.AppendLine($"                       if (notEquals{paramName}) StyleBuilder.Reset();");
            }
            if (string.IsNullOrWhiteSpace(par.CallOnSetMethodName) is false)
            {
                builder.AppendLine($"                       if (notEquals{paramName}) {par.CallOnSetMethodName}();");
            }
            if (string.IsNullOrWhiteSpace(par.CallOnSetAsyncMethodName) is false)
            {
                // A pass that started while this one awaited has assigned every parameter anew and goes on to the base
                // itself, so this one stops: what is left of it is older than what that one already set.
                builder.AppendLine($"                       if (notEquals{paramName})");
                builder.AppendLine("                       {");
                builder.AppendLine($"                           await {par.CallOnSetAsyncMethodName}();");
                // The pass it gives up on gives back the component's dictionary of passes if it holds it, which the
                // newer pass found taken and left alone.
                builder.AppendLine(takesParametersDictionary
                    ? $"                           if (__pass != {passCounter}) {{ ReleaseParametersDictionary(parametersDictionary); return; }}"
                    : $"                           if (__pass != {passCounter}) return;");
                builder.AppendLine("                       }");
            }
            if (walksView is false) builder.AppendLine("                       parametersDictionary.Remove(parameter.Key);");
            builder.AppendLine("                       break;");
            if (par.IsTwoWayBound)
            {
                var changedName = $"{paramName}Changed";
                var changedVarName = $"@{changedName.ToLowerInvariant()}";
                builder.AppendLine($"                    case nameof({changedName}):");
                builder.AppendLine($"                       var {changedVarName} = parameter.Value is null ? default! : (EventCallback<{paramType}>)parameter.Value;");
                builder.AppendLine($"                       {changedName} = {changedVarName};");
                if (walksView is false) builder.AppendLine("                       parametersDictionary.Remove(parameter.Key);");
                builder.AppendLine("                       break;");
            }
        }
        builder.AppendLine("                }");
        builder.AppendLine("            }");
        // A pass that throws before handing the dictionary on - a failed cast, a throwing hook - gives the component's
        // dictionary back, emptied, rather than keep its values for the rest of the component's life.
        if (takesParametersDictionary)
        {
            var loop = builder.ToString(loopStart, builder.Length - loopStart);
            builder.Length = loopStart;
            builder.AppendLine("            try");
            builder.AppendLine("            {");
            foreach (var line in loop.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                builder.AppendLine("    " + line);
            }
            builder.AppendLine("            }");
            builder.AppendLine("            catch");
            builder.AppendLine("            {");
            builder.AppendLine("                ReleaseParametersDictionary(parametersDictionary);");
            builder.AppendLine("                throw;");
            builder.AppendLine("            }");
        }
        // What is left reaches a BitComponentBase through ParametersCache, set only now that nothing of this pass awaits
        // any more, so no other pass can take it in between; the base reads it ahead of the view it is handed. A class
        // right on ComponentBase hands it nothing, as every parameter left is one ComponentBase has no property for.
        if (takesParametersDictionary)
        {
            builder.AppendLine("            ParametersCache = parametersDictionary;");
        }
        var baseParameters = isBaseTypeComponentBase || takesParametersDictionary
            ? "ParameterView.Empty"
            : "ParameterView.FromDictionary(parametersDictionary)";
        // A body with nothing to await is no state machine: a pass of every component comes through here, and on the
        // WebAssembly interpreter the machine is most of what a small one costs.
        var baseCall = isBaseTypeComponentBase ? "__RunLifecycleAsync()" : $"base.SetParametersAsync({baseParameters})";
        builder.AppendLine($"            {(awaitsOnSet ? "await" : "return")} {baseCall};");
        builder.AppendLine(@"        }");

        if (isBaseTypeComponentBase) builder.AppendLine(_lifecycle);

        builder.AppendLine("");

        // A parameter's flag is read by its name only here, which is asked far less often than a pass sets them.
        builder.AppendLine($@"        [global::System.Diagnostics.DebuggerNonUserCode]
        [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
        private bool __IsAssigned(string name) => name switch
        {{");
        for (var index = 0; index < parameters.Count; index++)
        {
            builder.AppendLine($"            nameof({parameters[index].PropertyName}) => ({AssignedField(index)} & {AssignedBit(index)}) != 0,");
        }
        builder.AppendLine("            _ => false");
        builder.AppendLine("        };");

        builder.AppendLine("");

        // HasNotBeenSet of BitComponentBase answers for the whole hierarchy through IsSetByMarkup, so a class that can
        // add its parameters to that leaves HasNotBeenSet alone, and one that cannot (outside the assemblies that see
        // the internal member) overrides HasNotBeenSet itself. Either way the answer is the same whatever the static
        // type of the reference it is asked through; only a class outside BitComponentBase gets a member of its own.
        if (classInfo.TracksSetByMarkup)
        {
            builder.AppendLine($@"        [global::System.Diagnostics.DebuggerNonUserCode]
        [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
        private protected override bool IsSetByMarkup(string name)
        {{
            return __IsAssigned(name) || base.IsSetByMarkup(name);
        }}");
        }
        else if (classInfo.InheritsFromBitComponentBase)
        {
            builder.AppendLine($@"        [global::System.Diagnostics.DebuggerNonUserCode]
        [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
        public override bool HasNotBeenSet(string name)
        {{
            return __IsAssigned(name) is false && base.HasNotBeenSet(name);
        }}");
        }
        else
        {
            builder.AppendLine($@"        [global::System.Diagnostics.DebuggerNonUserCode]
        [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
        public bool HasNotBeenSet(string name)
        {{
            return __IsAssigned(name) is false;
        }}");
        }

        if (cascadedParams.Length == 1)
        {
            builder.AppendLine("");
            builder.AppendLine($@"        [global::System.Diagnostics.DebuggerNonUserCode]
        [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
        private protected override global::Bit.BlazorUI.IBitComponentParams? CascadedParams => {cascadedParams[0].PropertyName};");
        }

        if (paramsCascade is { } taken)
        {
            // A BitParams is the nearer only when its scope came through that property, or nothing did: then the params
            // object is the one in effect for the name under the nearest BitParams - which also covers a name it started
            // listing after the component was created, and cascades no scope under - or, when none of its chain lists one
            // this class can read, whatever CascadingValue of the app's own farther up the pass above assigned. Any other
            // value there is the app's own, which the pass above assigned to the params property too (see
            // BitComponentBase.TakeParams).
            var general = generalCascadeName is null ? "" : $"{generalCascadeName}, ";
            var canRead = $"static p => p is {taken.CascadedParamsTypeName}";

            // A params object for every type argument reaches the component as one of its own (see IBitGeneralParams).
            if (taken.GeneralParamsTypeName is { } generalType)
            {
                canRead += $" or {generalType}, static p => (p as {generalType})?.For<{taken.GeneralParamsTypeArguments}>()";
            }

            builder.AppendLine("");
            builder.AppendLine($@"        [global::System.Diagnostics.DebuggerNonUserCode]
        [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
        private protected override void TakeParamsFromScope()
        {{
            {taken.PropertyName} = ({taken.PropertyType})TakeParams({paramsCascadeName}, {taken.PropertyName}, {general}{SymbolDisplay.FormatLiteral(taken.CascadedParamsName!, quote: true)}, {canRead});
        }}");
        }

        if (twoWayParameters.Length > 0) builder.AppendLine("");
        foreach (var par in twoWayParameters)
        {
            var paramName = par.PropertyName;
            var paramType = par.PropertyType;
            builder.AppendLine($@"        [global::System.Diagnostics.DebuggerNonUserCode]
        [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
        public async Task<bool> Assign{paramName}({paramType} value)
        {{");
            builder.AppendLine($"            if ({paramName}HasBeenSet && {paramName}Changed.HasDelegate is false) return false;");
            builder.AppendLine($"            if (EqualityComparer<{paramType}>.Default.Equals({paramName}, value) is false)");
            builder.AppendLine("            {");
            builder.AppendLine($"                {paramName} = value;");
            builder.AppendLine($"                await {paramName}Changed.InvokeAsync(value);");
            if (par.ResetClassBuilder)
            {
                builder.AppendLine($"                ClassBuilder.Reset();");
            }
            if (par.ResetStyleBuilder)
            {
                builder.AppendLine($"                StyleBuilder.Reset();");
            }
            if (string.IsNullOrWhiteSpace(par.CallOnSetMethodName) is false)
            {
                builder.AppendLine($"                {par.CallOnSetMethodName}();");
            }
            if (string.IsNullOrWhiteSpace(par.CallOnSetAsyncMethodName) is false)
            {
                builder.AppendLine($"                await {par.CallOnSetAsyncMethodName}();");
            }
            builder.AppendLine("            }");
            builder.AppendLine($"            return true;");
            builder.AppendLine("        }");
        }

        builder.AppendLine("    }");
        builder.AppendLine("}");

        return builder.ToString();
    }

    private static string AssignedField(int index) => $"__assignedParameters{index / 64}";

    private static string AssignedBit(int index) => $"0x{1UL << (index % 64):X}UL";

    // The lifecycle ComponentBase.SetParametersAsync runs once it has assigned the parameters, written into the classes
    // right on ComponentBase - the items and options a list renders by the hundred - for the reason BitComponentBase runs
    // its own copy: every parameter is assigned by the time this runs, while ComponentBase.SetParametersAsync, handed an
    // empty view, still builds a setter of every [Parameter] property through reflection the first time each type, each
    // closed generic one included, renders. BitItemLifecycleTests holds it to the lifecycle of a ComponentBase.
    private const string _lifecycle = @"
        private bool __isInitialized;

        [global::System.Diagnostics.DebuggerNonUserCode]
        [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
        private Task __RunLifecycleAsync()
        {
            if (__isInitialized) return __CallOnParametersSetAsync();

            __isInitialized = true;

            return __RunInitAndSetParametersAsync();
        }

        [global::System.Diagnostics.DebuggerNonUserCode]
        [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
        private async Task __RunInitAndSetParametersAsync()
        {
            OnInitialized();
            var task = OnInitializedAsync();

            if (task.Status != TaskStatus.RanToCompletion && task.Status != TaskStatus.Canceled)
            {
                if (task.Status != TaskStatus.Faulted) StateHasChanged();

                try
                {
                    await task;
                }
                catch
                {
                    if (task.IsCanceled is false) throw;
                }
            }

            await __CallOnParametersSetAsync();
        }

        [global::System.Diagnostics.DebuggerNonUserCode]
        [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
        private Task __CallOnParametersSetAsync()
        {
            OnParametersSet();
            var task = OnParametersSetAsync();

            var shouldAwaitTask = task.Status != TaskStatus.RanToCompletion && task.Status != TaskStatus.Canceled;

            if (task.Status != TaskStatus.Faulted) StateHasChanged();

            return shouldAwaitTask ? __RenderOnCompletionAsync(task) : Task.CompletedTask;
        }

        [global::System.Diagnostics.DebuggerNonUserCode]
        [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
        private async Task __RenderOnCompletionAsync(Task task)
        {
            try
            {
                await task;
            }
            catch
            {
                if (task.IsCanceled) return;

                throw;
            }

            StateHasChanged();
        }
";

    private static string BuildClassNameForCode(INamedTypeSymbol classSymbol)
    {
        if (classSymbol.IsGenericType)
        {
            // Same as legacy GetClassName: use resolved type arguments for generic arity display.
            var typeArgs = string.Join(", ", classSymbol.TypeArguments.Select(s => s.Name));
            return $"{classSymbol.Name}<{typeArgs}>";
        }
        return classSymbol.Name;
    }

    private static bool InheritsFromBitComponentBase(INamedTypeSymbol? typeSymbol, INamedTypeSymbol? frameworkBitComponentBaseSymbol)
    {
        if (typeSymbol is null) return false;
        if (typeSymbol.TypeKind is not TypeKind.Class) return false;
        if (frameworkBitComponentBaseSymbol is null) return false;
        if (SymbolEqualityComparer.Default.Equals(typeSymbol, frameworkBitComponentBaseSymbol)) return true;
        return InheritsFromBitComponentBase(typeSymbol.BaseType, frameworkBitComponentBaseSymbol);
    }

    /// <summary>
    /// Matches the legacy syntax receiver: skip if the declaring type has any member named SetParametersAsync.
    /// </summary>
    private static bool ContainingTypeDeclaresSetParametersAsyncName(INamedTypeSymbol containingType)
        => containingType.GetMembers().Any(m => m.Name == "SetParametersAsync");

    private static string EscapeForHint(string fullyQualifiedName)
        => fullyQualifiedName.Replace('<', '[').Replace('>', ']').Replace(' ', '_');
}
