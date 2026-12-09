using Bit.Belemetry;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

[assembly: HostingStartup(typeof(Bit.Websites.Telemetry.SiteTelemetry))]

namespace Bit.Websites.Telemetry;

/// <summary>
/// Sends a site's telemetry to bitplatform's Application Insights resource, when the deployment hands the site its
/// connection string (<c>ApplicationInsights:ConnectionString</c>): the server's logs, traces and metrics, and through
/// <see cref="SiteTelemetryScript"/> the browser's page views, web vitals, errors and calls. Without one it registers
/// nothing.
/// </summary>
/// <remarks>
/// A hosting startup of the site's own assembly, which ASP.NET Core always runs before the site's Program.cs, so the
/// demos' Program.cs files - which their MCP servers hand out as the library's setup guide - stay about the library.
/// </remarks>
internal sealed class SiteTelemetry : IHostingStartup
{
    public const string ConnectionStringKey = "ApplicationInsights:ConnectionString";

    /// <summary>
    /// The fraction of the server's and the browser's records that is kept, besides the errors and the slow spans, which
    /// always are; <c>1 / N</c> keeps Application Insights' counts exact.
    /// </summary>
    public const string SamplingRatioKey = "ApplicationInsights:SamplingRatio";

    public const double DefaultSamplingRatio = 0.05;

    public void Configure(IWebHostBuilder builder)
    {
        builder.ConfigureServices((context, services) => Add(services, context.Configuration, context.HostingEnvironment));
    }

    private static void Add(IServiceCollection services, IConfiguration configuration, IHostEnvironment env)
    {
        var connectionString = configuration[ConnectionStringKey];
        if (string.IsNullOrWhiteSpace(connectionString)) return;

        // Belemetry skips an exporter whose connection string it cannot parse and says so at Debug level only, which
        // nothing records on the server, so a broken one stops the startup here instead of silently sending nothing.
        var instrumentationKey = connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2, StringSplitOptions.TrimEntries))
            .LastOrDefault(pair => pair.Length is 2 && string.Equals(pair[0], "InstrumentationKey", StringComparison.OrdinalIgnoreCase))?[1];
        if (Guid.TryParse(instrumentationKey, out _) is false)
            throw new InvalidOperationException($"{ConnectionStringKey} has no valid InstrumentationKey.");

        var samplingRatio = configuration.GetValue(SamplingRatioKey, DefaultSamplingRatio);
        if (samplingRatio is <= 0 or > 1)
            throw new InvalidOperationException($"{SamplingRatioKey} must be above 0 and at most 1.");

        services.AddSingleton<SiteTelemetryMarker>();

        // ASP.NET Core's Information logs (Request starting, Executing endpoint, ...) say what the request spans say. In code,
        // as a deployed site's appsettings.json is the server's own.
        services.Configure<LoggerFilterOptions>(logging => logging.Rules.Add(new LoggerFilterRule("Belemetry", "Microsoft.AspNetCore", LogLevel.Warning, filter: null)));

        services.AddBitBelemetryServices(options =>
        {
            // service.name (cloud_RoleName) comes from the OTEL_SERVICE_NAME environment variable, else the entry assembly name.
            options.Environment = env.EnvironmentName;

            // The sites ask no one for consent, so the browser sends only what tells nobody apart: errors, the calls the
            // page makes, page views and web vitals. No session or user id outlives the page, nothing is kept in the
            // browser's storage, clicks are not recorded, and Application Insights masks the IP address.
            options.Features = BelemetryFeatures.Diagnostics | BelemetryFeatures.PageViews | BelemetryFeatures.Performance
                | BelemetryFeatures.Metrics | BelemetryFeatures.Persistence;
            options.Consent.Default = BelemetryFeatures.Errors | BelemetryFeatures.Dependencies | BelemetryFeatures.PageViews
                | BelemetryFeatures.Performance;

            // The client's .NET errors (an exception while rendering a component, on WebAssembly) reach the browser
            // console only, so the script records console.error, the Errors feature, and nothing below it.
            options.Browser.CaptureConsole = true;
            options.Browser.ConsoleLevels.Clear();
            options.Browser.ConsoleLevels.Add("error");

            // The page samples its records the way SiteTelemetrySampler samples the server's, on the trace id, so a kept
            // request keeps its page's call and its server's span together; errors, slow calls and poor web vitals are kept.
            options.Browser.RecordSampleRatio = samplingRatio;
            options.Browser.SlowSpanThreshold = SiteTelemetrySampler.SlowSpanThreshold;
            // Its navigation-timing events would be a trace each in Application Insights; the web vitals measure the page load.
            options.Browser.DocumentLoad = false;

            // On an ASP.NET Core host Belemetry only serves its browser script unless its .NET pipeline is turned on.
            options.Server.CollectDotnetTelemetry = true;
            // Batches Application Insights could not take are kept on disk and sent once it is back, instead of being lost
            // with the outage: in {LocalApplicationData}/bit-belemetry/{service.name}, or Belemetry:Persistence:Directory.
            options.Server.Features |= BelemetryFeatures.Persistence;
            // Health probes, Blazor's framework files, package assets and the service worker's files, which every update
            // check fetches, would be a request span each, and the Blazor circuit, the SignalR hubs (/app-hub, the Bcrdt
            // demo's /hub/bcrdt) and the Bcrdt demo's WebSocket relay one request as long as the connection, which would skew
            // every response time chart. What fails within them is still logged.
            options.Server.IgnoredRequestPaths.AddRange(["/health", "/alive", "/_framework", "/_content", "/_blazor", "/service-worker",
                "/app-hub", "/hub/bcrdt", "/ws/bcrdt"]);
            // Blazor's per-event spans, the runtime's meters and Blazor's lifecycle meter (update_parameters and render_diff,
            // a series a minute for each component type). Removed in code, as a list bound from configuration can only add
            // to them.
            options.Traces.Sources.Remove("Microsoft.AspNetCore.Components*");
            options.Metrics.Meters.RemoveAll(meter => meter is "Microsoft.AspNetCore.Components*" or "System.Runtime");
            options.Metrics.Meters.AddRange(["Microsoft.AspNetCore.Components", "Microsoft.AspNetCore.Components.Server.Circuits"]);

            // The server's records only: the browser exports its own straight to Application Insights.
            options.AddProcessor(new SiteTelemetrySampler(samplingRatio));

            // appsettings.json is server-owned, so the Belemetry section there tunes all of the above without a redeploy.
            // Leave Traces:SamplingRatio at 1: a trace it drops is never recorded, its errors included, while
            // SiteTelemetrySampler decides once a span has ended, and keeps every error.
            configuration.GetSection("Belemetry").Bind(options);

            options.AddAzureMonitorExporter(connectionString, azure => azure.EnableLiveMetrics = true);
        });
    }
}

/// <summary>Registered when <see cref="SiteTelemetry"/> sends the site's telemetry, for <see cref="SiteTelemetryScript"/>.</summary>
internal sealed class SiteTelemetryMarker;
