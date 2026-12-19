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
    EquatableArray<string> DeclarationDirectories,
    EquatableArray<BlazorParameter> Parameters,
    // every parameter name of the class and its bases, assignable here or not, for matching names regardless of case
    EquatableArray<string> KnownNames,
    bool CapturesUnmatchedValues);

internal readonly record struct BlazorParameter(
    string Name,
    string Type,
    // a cast of null is null for anything but a struct, so only a struct needs the branch around it
    bool NeedsNullGuard,
    bool IsCascadingOnly,
    bool IsCaptureUnmatchedValues);

internal readonly record struct RazorFile(
    string Directory,
    string Name,
    bool HasInherits,
    bool MayDeclareParameters);
