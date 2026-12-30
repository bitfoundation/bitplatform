using Microsoft.AspNetCore.Components;

namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>
/// Lists every public component of the three packages no scenario renders directly (<c>coverage</c>), so what a comparison
/// says nothing about can be named with it.
/// </summary>
internal static class Coverage
{
    public static int Run()
    {
        var measured = Scenario.All.Select(s => Definition(s.ComponentType)).ToHashSet();
        var total = 0;

        // BitCommandPalette's is Bit.BlazorUI.Extras', and each of the others' a package split out of it: BitChart's Bit.BlazorUI.Extras.Chart's,
        // BitDataGrid's Bit.BlazorUI.Extras.DataGrid's, BitFileManager's Bit.BlazorUI.Extras.FileManager's, BitFullCalendar's is Bit.BlazorUI.Extras.Scheduling's, BitPdfViewer's Bit.BlazorUI.Extras.Pdf's and BitRichTextEditor's
        // Bit.BlazorUI.Extras.Editors' - or Extras' in a worktree from before the split.
        foreach (var assembly in new[] { typeof(BitButton).Assembly, typeof(BitCommandPalette).Assembly, typeof(BitChart).Assembly, typeof(BitDataGrid<>).Assembly, typeof(BitFileManager).Assembly, typeof(BitFullCalendar).Assembly, typeof(BitPdfViewer).Assembly, typeof(BitRichTextEditor).Assembly, typeof(BitAiChat).Assembly }.Distinct())
        {
            var components = assembly.GetExportedTypes()
                .Where(t => t.IsClass && t.IsAbstract is false && t.Name.StartsWith('_') is false && typeof(IComponent).IsAssignableFrom(t))
                .OrderBy(t => t.Name, StringComparer.Ordinal)
                .ToList();
            var missing = components.Where(t => measured.Contains(t) is false).Select(t => t.Name.Split('`')[0]).ToList();
            total += missing.Count;

            Console.WriteLine($"{assembly.GetName().Name}: {components.Count - missing.Count} of {components.Count} components have a scenario");
            if (missing.Count > 0) Console.WriteLine($"  without one: {string.Join(", ", missing)}");
        }

        Console.WriteLine($"{total} without a scenario");
        return 0;
    }

    private static Type Definition(Type type) => type.IsGenericType ? type.GetGenericTypeDefinition() : type;
}
