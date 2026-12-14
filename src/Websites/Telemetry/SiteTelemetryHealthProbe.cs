using System.Diagnostics;
using System.Text.RegularExpressions;
using Bit.Belemetry;

namespace Bit.Websites.Telemetry;

/// <summary>
/// Tells a health probe's records apart, for SiteTelemetrySampler and the BlazorUI demo's AppTelemetrySampler,
/// which links this file in, so the sites and the apps drop the same probes.
/// </summary>
internal static partial class SiteTelemetryHealthProbe
{
    /// <summary>
    /// A health probe's span: one whose path - a request's <c>url.path</c>, <c>http.route</c> or <c>http.target</c>, or the
    /// path of a call's <c>url.full</c> or <c>http.url</c> (the older conventions) - is /alive, /health or /healthz, or a
    /// path below one (/health/ready). Every one of them is read, so an attribute an enricher set does not hide another.
    /// Only the path is read, so a call to health.example.com or one carrying ?returnUrl=/health is no probe, and is kept
    /// when it fails or is slow.
    /// </summary>
    public static bool IsHealthCheck(BelemetrySpan span) =>
        IsProbe(span.Attributes.GetString(BelemetrySemanticConventions.UrlPath))
        || IsProbe(span.Attributes.GetString(BelemetrySemanticConventions.HttpRoute))
        || IsProbe(span.Attributes.GetString("http.target"))
        || IsProbe(span.Attributes.GetString(BelemetrySemanticConventions.UrlFull))
        || IsProbe(span.Attributes.GetString("http.url"));

    /// <summary>
    /// Whether a log record is written while this process serves a health probe: the request activity it was written under
    /// - ASP.NET Core tags its <c>url.path</c> as it starts - is one. Read off <see cref="Activity.Current"/>, as the log
    /// record is processed where it was written, long before the probe's span ends and is dropped.
    /// </summary>
    public static bool IsWrittenInHealthCheck(BelemetryLogRecord log)
    {
        for (var activity = Activity.Current; activity is not null; activity = activity.Parent)
        {
            if (activity.Kind is not ActivityKind.Server) continue;

            return log.TraceId == activity.TraceId.ToHexString()
                   && (IsProbe(activity.GetTagItem(BelemetrySemanticConventions.UrlPath) as string)
                       || IsProbe(activity.GetTagItem(BelemetrySemanticConventions.HttpRoute) as string));
        }

        return false;
    }

    private static bool IsProbe(string? value) => PathOf(value) is { } path && HealthCheckPath().IsMatch(path);

    /// <summary>
    /// The path of a relative or http(s) URL, without its query or fragment. A value starting with / is read as a path
    /// before it is parsed: on Linux <see cref="Uri.TryCreate(string?, UriKind, out Uri?)"/> takes it for a file:// URI.
    /// </summary>
    private static string? PathOf(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;

        if (value[0] is '/')
        {
            var end = value.AsSpan().IndexOfAny('?', '#');
            return end < 0 ? value : value[..end];
        }

        return Uri.TryCreate(value, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
            ? url.AbsolutePath
            : null;
    }

    /// <summary>A segment /alive, /health or /healthz, last or with more below it, in any case - but not /healthcare.</summary>
    [GeneratedRegex(@"/(alive|healthz?)(/|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HealthCheckPath();
}
