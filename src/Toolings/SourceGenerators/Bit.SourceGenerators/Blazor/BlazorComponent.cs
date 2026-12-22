namespace Bit.SourceGenerators;

internal readonly record struct BlazorComponent(
    string FullName,
    string ClassName,
    string Namespace,
    string PartialDeclarations,
    string TypeOfName,
    bool IsSealed,
    // the class declares no base class: it is a component only when a .razor file of the same name sits next to it
    bool IsCodeBehind,
    // the class and those of its bases declared in this project, nearest first, each of which may have a .razor part
    EquatableArray<BlazorClass> Classes,
    EquatableArray<BlazorParameter> Parameters,
    // every parameter name of the class and its bases, assignable here or not, for matching names regardless of case
    EquatableArray<string> KnownNames,
    bool CapturesUnmatchedValues);

internal readonly record struct BlazorClass(
    // where the class sits between the component (0) and ComponentBase
    int Depth,
    string Name,
    string Namespace,
    // a .razor file compiles into a top-level class with as many type parameters as it has @typeparam directives
    int Arity,
    bool IsTopLevel);

internal readonly record struct BlazorParameter(
    string Name,
    string Type,
    // a cast of null is null for anything but a struct, so only a struct needs the branch around it
    bool NeedsNullGuard,
    bool IsCascadingOnly,
    bool IsCaptureUnmatchedValues,
    // the depth of the class that declares it, see BlazorClass.Depth
    int DeclaringDepth);

internal readonly record struct RazorFile(
    string Directory,
    // the folder the Razor SDK says the file sits in within the project (its TargetPath, which a linked file takes from
    // its Link), '/'-separated, or null when the SDK doesn't say
    string? TargetDirectory,
    // the class the file compiles into: its file name, made an identifier as Razor makes it (Foo-Bar.razor is Foo_Bar)
    string Name,
    bool IsImports,
    bool HasInherits,
    int TypeParameterCount,
    // the @namespace the file names, if any
    string? NamespaceDirective,
    // it may declare a parameter, which the Razor generator compiles out of this generator's sight
    bool MayDeclareParameters,
    // it may alias a parameter attribute (@using P = ...ParameterAttribute), for itself or the components below it
    bool MayAliasParameterAttributes,
    // it declares a member named SetParametersAsync, which a mention in a comment or a string, or a call, is not
    bool MentionsSetParametersAsync,
    // the names it may declare a member by, which would hide a base's parameter of the same name
    EquatableArray<string> DeclaredNames);

internal readonly record struct RazorProject(
    string? RootNamespace,
    string? Directory,
    // a C# global using aliases a parameter attribute, which any .razor file may then declare parameters with
    bool HasParameterAttributeAlias);
