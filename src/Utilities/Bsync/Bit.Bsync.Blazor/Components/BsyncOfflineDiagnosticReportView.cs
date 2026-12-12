using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.Bsync;

/// <summary>
/// Shows an offline diagnostic report (O3), for example one a user exported with
/// <c>BsyncOfflineDiagnosticExport.ExportJsonAsync</c> (Bit.Bsync.Offline) and sent to support: pass the JSON in <see cref="Json"/> or a
/// report in <see cref="Report"/>. The report holds aggregate counts only.
/// </summary>
public sealed class BsyncOfflineDiagnosticReportView : ComponentBase
{
    /// <summary>The exported JSON.</summary>
    [Parameter]
    public string? Json { get; set; }

    /// <summary>A report already read.</summary>
    [Parameter]
    public BsyncOfflineDiagnosticReport? Report { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var report = Report ?? (Json is { } json ? BsyncOfflineDiagnosticReport.ReadJson(json) : null);
        builder.OpenElement(0, "section");
        builder.AddAttribute(1, "class", "bsync-diagnostic-report");
        if (report is null)
        {
            builder.AddContent(2, "Not a diagnostic report.");
            builder.CloseElement();
            return;
        }

        builder.OpenElement(3, "p");
        builder.AddContent(4, string.Create(CultureInfo.InvariantCulture, $"Captured {report.CapturedAt:u}; {report.RecordsScanned} records scanned{(report.Truncated ? " (partial)" : string.Empty)}; {report.UnsupportedRecords} unsupported."));
        builder.CloseElement();
        builder.OpenElement(5, "table");
        foreach (var (name, value) in report.Counts.OrderBy(c => c.Key, StringComparer.Ordinal))
        {
            builder.OpenElement(6, "tr");
            builder.SetKey(name);
            builder.OpenElement(7, "th");
            builder.AddContent(8, name);
            builder.CloseElement();
            builder.OpenElement(9, "td");
            builder.AddContent(10, value.ToString(CultureInfo.InvariantCulture));
            builder.CloseElement();
            builder.CloseElement();
        }

        builder.CloseElement();
        builder.CloseElement();
    }
}
