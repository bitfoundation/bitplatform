using Bit.Belemetry;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.Websites.Telemetry;

/// <summary>
/// Belemetry's browser script, in the <c>&lt;head&gt;</c> of the site's App.razor, when <see cref="SiteTelemetry"/> sends
/// the site's telemetry; nothing otherwise.
/// </summary>
public sealed class SiteTelemetryScript : ComponentBase
{
    [Inject] private IServiceProvider Services { get; set; } = default!;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (Services.GetService<SiteTelemetryMarker>() is null) return;

        builder.OpenComponent<BelemetryScript>(0);
        // Fingerprinted where the site maps its static assets, so the browser keeps it until the next release.
        builder.AddComponentParameter(1, nameof(BelemetryScript.Src), Assets["_content/Bit.Belemetry/bit-belemetry.js"]);
        builder.CloseComponent();
    }
}
