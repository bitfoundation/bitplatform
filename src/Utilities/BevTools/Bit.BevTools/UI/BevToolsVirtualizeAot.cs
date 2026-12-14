using System.Diagnostics.CodeAnalysis;

// .NET 11's Virtualize<TItem> nests an enum, which OpenComponent's DynamicallyAccessedMembers(All) keeps along with Enum.GetValues(Type).
[assembly: UnconditionalSuppressMessage("AOT", "IL3050", Scope = "type", Target = "T:__Blazor.Bit.BevTools.BevToolsComponentsPanel.TypeInference", Justification = "Nothing calls Enum.GetValues on Virtualize's enum.")]
[assembly: UnconditionalSuppressMessage("AOT", "IL3050", Scope = "type", Target = "T:__Blazor.Bit.BevTools.BevToolsErrorsPanel.TypeInference", Justification = "Nothing calls Enum.GetValues on Virtualize's enum.")]
[assembly: UnconditionalSuppressMessage("AOT", "IL3050", Scope = "type", Target = "T:__Blazor.Bit.BevTools.BevToolsInteropPanel.TypeInference", Justification = "Nothing calls Enum.GetValues on Virtualize's enum.")]
[assembly: UnconditionalSuppressMessage("AOT", "IL3050", Scope = "type", Target = "T:__Blazor.Bit.BevTools.BevToolsLogsPanel.TypeInference", Justification = "Nothing calls Enum.GetValues on Virtualize's enum.")]
[assembly: UnconditionalSuppressMessage("AOT", "IL3050", Scope = "type", Target = "T:__Blazor.Bit.BevTools.BevToolsNetworkPanel.TypeInference", Justification = "Nothing calls Enum.GetValues on Virtualize's enum.")]
[assembly: UnconditionalSuppressMessage("AOT", "IL3050", Scope = "type", Target = "T:__Blazor.Bit.BevTools.BevToolsProfilerPanel.TypeInference", Justification = "Nothing calls Enum.GetValues on Virtualize's enum.")]
[assembly: UnconditionalSuppressMessage("AOT", "IL3050", Scope = "type", Target = "T:__Blazor.Bit.BevTools.BevToolsServicesPanel.TypeInference", Justification = "Nothing calls Enum.GetValues on Virtualize's enum.")]
[assembly: UnconditionalSuppressMessage("AOT", "IL3050", Scope = "type", Target = "T:__Blazor.Bit.BevTools.BevToolsTimelinePanel.TypeInference", Justification = "Nothing calls Enum.GetValues on Virtualize's enum.")]
