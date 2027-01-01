using System.Runtime.CompilerServices;

// BitSortable shipped in this package from 11.0 and moved into the core package in 12.0, so the packages split out of
// Extras (Bit.BlazorUI.Extras.Editors' BitBlockEditor drags its blocks on Sortable's browser layer) can use it without
// referencing Extras. This package references the core, so an app or a library compiled against an earlier version
// still finds every public type of it here: the runtime follows these to the core assembly. Nothing for an app to change.
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitSortable<>))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitSortableAnnouncement))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitSortableClassStyles))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitSortableDirection))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitSortableEventArgs<>))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitSortableInput))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitSortableParams))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitSortablePull))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitSortableStrings))]

// BitVirtualize and BitImageViewer moved into the core the same way: BitFileManager, in Bit.BlazorUI.Extras.FileManager,
// renders both, and BitDiffViewer, which stays here, renders the first.
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitImageViewer))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitImageViewerClassStyles))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitImageViewerParams))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitImageViewerStrings))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitVirtualize<>))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitVirtualizeClassStyles))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitVirtualizeItemContext<>))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitVirtualizeItemsProvider<>))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitVirtualizeItemsProviderRequest))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitVirtualizeItemsProviderResult<>))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitVirtualizeMetrics))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitVirtualizeParams))]
[assembly: TypeForwardedTo(typeof(Bit.BlazorUI.BitVirtualizePlaceholderContext))]
