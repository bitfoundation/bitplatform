using Bit.Belemetry;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bit.BlazorUI.Demo.Client.Telemetry;

/// <summary>
/// bitplatform's own telemetry for the BlazorUI demo's apps, sent the way bit Boilerplate's apps send theirs. The app's
/// errors, calls, logs and metrics, and its web view's errors, calls, page views and web vitals, go to Application
/// Insights, thinned out by <see cref="AppTelemetrySampler"/>. On Android, iOS and macOS the errors go to Sentry too, and
/// Sentry's own SDK reports the crashes (MauiProgram); the Windows app sends to Application Insights only.
/// </summary>
/// <remarks>
/// The apps read no setting at run time: cd.blazorui.demo.yml writes both values into AppTelemetry.json, which the app
/// is built with. Without them nothing is registered, so a build, a test or a local run changes nothing.
/// </remarks>
internal static class AppTelemetry
{
    public const string ConnectionStringKey = "ApplicationInsights:ConnectionString";

    public const string SentryDsnKey = "Sentry:Dsn";

    private static readonly IConfiguration settings = ReadSettings();

    /// <summary>The Application Insights resource this build sends to, if any.</summary>
    public static string? ConnectionString => ValueOf(ConnectionStringKey);

    /// <summary>The Sentry project this build sends its errors and crashes to, if any: never on Windows.</summary>
    public static string? SentryDsn =>
#if ANDROID || IOS || MACCATALYST
        ValueOf(SentryDsnKey);
#else
        null;
#endif

    /// <summary>Whether this build sends anything.</summary>
    public static bool IsOn => ConnectionString is not null || SentryDsn is not null;

    public static string Environment => BuildConfiguration.IsRelease() ? "Production" : "Development";

    /// <summary>Registers Belemetry, when this build sends anything.</summary>
    public static IServiceCollection AddAppTelemetry(this IServiceCollection services)
    {
        if (IsOn is false) return services;

        var connectionString = ConnectionString;
        var sentryDsn = SentryDsn;

        // Belemetry's pipeline starts with the logger factory, which the Windows app doesn't register on its own.
        services.AddLogging();

        services.AddBitBelemetryServices(options =>
        {
            // cloud_RoleName: Bit.BlazorUI.Demo.Client.Maui or Bit.BlazorUI.Demo.Client.Windows. Named here, as an Android
            // app has no entry assembly to take it from.
            options.ServiceName = typeof(AppTelemetry).Assembly.GetName().Name;
            options.Environment = Environment;

            // The apps ask no one for consent, so the web view sends what the sites' pages send - errors, calls, page
            // views and web vitals - and the app its errors, logs, spans and metrics, as bit Boilerplate's apps do before
            // a yes. No session or user id outlives the app's run, clicks are not recorded, and nothing is kept on the
            // device, so a crash's own record goes no further than the process (Sentry's SDK keeps its crash reports).
            options.Features = BelemetryFeatures.Diagnostics | BelemetryFeatures.PageViews | BelemetryFeatures.Monitoring;
            options.Consent.Default = options.Features;

            options.Logs.MinimumLevel = LogLevel.Warning;

            // The web view samples its records the way AppTelemetrySampler samples the app's, on the trace id; errors, slow
            // calls and poor web vitals are kept.
            options.Browser.RecordSampleRatio = AppTelemetrySampler.SamplingRatio;
            options.Browser.SlowSpanThreshold = AppTelemetrySampler.SlowSpanThreshold;
            // Its navigation-timing events would be a trace each in Application Insights; the web vitals measure the page load.
            options.Browser.DocumentLoad = false;

            // Blazor's per-event spans, the runtime's meters and Blazor's lifecycle meter (update_parameters and render_diff,
            // a series a minute for each component type, from every device). Removed in code, as a list bound from
            // configuration can only add to them.
            options.Traces.Sources.Remove("Microsoft.AspNetCore.Components*");
            options.Metrics.Meters.RemoveAll(meter => meter is "Microsoft.AspNetCore.Components*" or "System.Runtime");
            options.Metrics.Meters.AddRange(["Microsoft.AspNetCore.Components", "Microsoft.AspNetCore.Components.Server.Circuits"]);

            options.AddProcessor(new AppTelemetrySampler());

            if (connectionString is not null)
            {
                options.AddAzureMonitorExporter(connectionString);
            }

            if (sentryDsn is not null)
            {
                // Sentry's SDK reports the exceptions nothing caught along with the native crashes.
                options.AddSentryExporter(sentryDsn, sentry => sentry.IncludeUnhandledExceptions = false);
            }
        });

        return services;
    }

    /// <summary>
    /// Sends an exception the app handled itself (its <see cref="IExceptionHandler"/> shows it in a message box), as bit
    /// Boilerplate's apps log theirs: an expected one (<see cref="KnownException"/>) at Error, marked for
    /// <see cref="AppTelemetrySampler"/> to sample, and anything else at Critical, which it always keeps.
    /// </summary>
    public static void ReportHandledException(IServiceProvider services, Exception exception, IDictionary<string, object?>? parameters)
    {
        if (IsOn is false || services.GetService<ILogger<IExceptionHandler>>() is not { } logger) return;

        var isKnown = exception is KnownException;

        Dictionary<string, object> scope = parameters?.ToDictionary(p => p.Key, p => p.Value ?? string.Empty) ?? [];
        if (isKnown)
        {
            scope[AppTelemetrySampler.KnownExceptionAttribute] = "true";
        }

        using (logger.BeginScope(scope))
        {
            logger.Log(isKnown ? LogLevel.Error : LogLevel.Critical, exception, "{ExceptionMessage}", exception.Message);
        }
    }

    private static string? ValueOf(string key) => string.IsNullOrWhiteSpace(settings[key]) ? null : settings[key];

    private static IConfiguration ReadSettings()
    {
        using var stream = typeof(AppTelemetry).Assembly.GetManifestResourceStream("Bit.BlazorUI.Demo.Client.Telemetry.AppTelemetry.json")!;

        return new ConfigurationBuilder().AddJsonStream(stream).Build();
    }
}
