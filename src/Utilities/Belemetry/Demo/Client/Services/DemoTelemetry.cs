using Bit.Belemetry;

namespace Bit.Belemetry.Demo.Client.Services;

/// <summary>
/// The Belemetry configuration both of the demo's hosts share. The client and the server each add
/// their own exporter on top of it - <c>AddBitBelemetryServices</c> runs every configure callback
/// it is given, in order, on the same <see cref="BelemetryOptions"/>.
/// </summary>
public static class DemoTelemetry
{
    /// <summary>The <c>service.name</c> every record of the demo carries.</summary>
    public const string ServiceName = "belemetry-demo";

    /// <summary>The <c>service.namespace</c>.</summary>
    public const string ServiceNamespace = "bitplatform";

    /// <summary>
    /// The URLs that are the demo talking to itself - the OTLP receiver it exports to and the feed
    /// the Live telemetry page polls. Recording them would show every reader a dependency span per
    /// poll, and the export of each one would be recorded in turn.
    /// </summary>
    public static readonly string[] SelfUrls = ["/otlp/", "/api/telemetry"];

    public static void ConfigureShared(BelemetryOptions options)
    {
        options.ServiceName = ServiceName;
        options.ServiceNamespace = ServiceNamespace;

        // Opt-in: nothing leaves the browser until the reader answers the consent banner. This is
        // the library default, written out because the whole consent flow is part of the demo.
        options.Consent.Default = BelemetryFeatures.None;

        // Short intervals so a click shows up on the Live telemetry page within a couple of
        // seconds. The defaults (5 s, 60 s for metrics) are the right ones for a real app.
        options.Browser.FlushInterval = TimeSpan.FromSeconds(2);
        options.Batch.FlushInterval = TimeSpan.FromSeconds(2);
        options.Metrics.ExportInterval = TimeSpan.FromSeconds(10);

        // Off by default; on here so the browser page can demonstrate them.
        options.Browser.LongTasks = true;
        options.Browser.CaptureConsole = true;

        // The demo's own instrumentation (the ".NET instrumentation" page's buttons).
        options.Traces.Sources.Add(DemoDiagnostics.Name);
        options.Metrics.Meters.Add(DemoDiagnostics.Name);

        // Belemetry's own health: what it dropped and why, and what became of its exports - the
        // belemetry.records.* counters the ".NET instrumentation" page shows.
        options.Metrics.Meters.Add("Bit.Belemetry");

        // Blazor's meters but its lifecycle one (update_parameters and render_diff), a series for each component type.
        options.Metrics.Meters.Remove("Microsoft.AspNetCore.Components*");
        options.Metrics.Meters.AddRange(["Microsoft.AspNetCore.Components", "Microsoft.AspNetCore.Components.Server.Circuits"]);

        foreach (var url in SelfUrls) options.Browser.IgnoreUrls.Add(url);

        // A reader's session id is the only key to their records on the Live telemetry page, and every poll of
        // /api/telemetry carries it: no record - the server's request spans and logs, which any reader can list as
        // shared records, nor HttpClient's logs of the polls on either side - may name it. Here rather than on the
        // server alone, so the WebAssembly pipeline redacts it too; DemoNoiseFilter only drops what it recognizes.
        options.Privacy.RedactQueryParameters.Add("sessionId");

        options.AddProcessor(new DemoNoiseFilter());

        // Production diagnostics, for the Support bundles page: a local timeline, exported only as a bundle the reader
        // previews and downloads.
        options.Diagnostics.Enabled = true;
    }
}
