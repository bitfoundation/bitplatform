using Bit.BlazorUI;

var builder = WebApplication.CreateBuilder(args);

// The errors the host logs are kept for the browser tests to read (/api/server-errors): a component that throws while
// it is disposed, or a circuit an unhandled exception tears down, shows nothing on the page.
builder.Logging.AddProvider(new Bit.BlazorUI.Tests.Performance.TestHost.ServerErrorLog());
// Which circuit is whose, for the log to leave out the errors of a previous test's circuit still being torn down.
builder.Services.AddScoped<Microsoft.AspNetCore.Components.Server.Circuits.CircuitHandler, Bit.BlazorUI.Tests.Performance.TestHost.CircuitOrder>();

// Add services to the container.
// The services the components read of the library's own - the theme and the accent color switchers, the page
// visibility the carousels pause on - and the HttpClient BitFileUpload uploads with.
builder.Services.AddBitBlazorUIExtrasServices();
// The AI package's services, over a transport that echoes what it is sent (the AI components of the regression pages).
builder.Services.AddBitBlazorUIAIServices(ai => ai.UseTransport<Bit.BlazorUI.Tests.Performance.TestHost.EchoAiTransport>());
builder.Services.AddScoped(_ => new HttpClient());

// The performance pages (Bit.BlazorUI.Tests.Performance.TestHost.Client) run on the server or in the browser: App.razor
// picks the mode per request from the perf-render-mode cookie the tests set on their browser context (PERF_RENDER_MODE).
// Every other page runs on the server.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

// The services some components inject (BitCarousel's page visibility, ...), as an app registers them.
builder.Services.AddBitBlazorUIServices();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();

// The framework scripts and the WebAssembly client's boot resources are endpoints of their own since .NET 9.
app.MapStaticAssets();

app.MapRazorComponents<Bit.BlazorUI.Tests.Performance.TestHost.Components.App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Bit.BlazorUI.Tests.Performance.TestHost.Components.ClientRoutes).Assembly);

// Endpoint used by performance tests to force a server-side GC and report heap size.
// This allows tests to verify that server memory returns to near-baseline after
// disposing components, confirming that leaks (e.g. undisposed DotNetObjectReference
// or unsubscribed event handlers) have been resolved.
//
// Two collections are performed - the first queues finalizers, the second reclaims
// them - so the reported figure converges on the steady-state heap and isn't skewed
// by recently-finalized objects.
app.MapGet("/api/gc-info", () =>
{
    GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true);
    GC.WaitForPendingFinalizers();
    GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true);
    var allocatedMB = GC.GetTotalMemory(forceFullCollection: false) / (1024.0 * 1024.0);
    return Results.Ok(new { allocatedMB });
});

// What the performance results were measured on, as the host itself knows it (PerformanceResults in the tests): the
// configuration it was built in - a host started by hand, or left running from another run, is reused as it is - and its
// runtime and GC mode. The render mode of the performance pages is the test run's (PERF_RENDER_MODE), which every page
// checks it runs in.
app.MapGet("/api/environment", () => Results.Ok(new
{
    configuration = typeof(Program).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyConfigurationAttribute), false)
                                            .OfType<System.Reflection.AssemblyConfigurationAttribute>().FirstOrDefault()?.Configuration,
    framework = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
    serverGC = System.Runtime.GCSettings.IsServerGC,
}));

// An image that arrives well after its element is in the page, for the fade a BitImage plays as its image arrives
// (BitReducedMotionBrowserTests).
app.MapGet("/api/late-image.svg", async (CancellationToken cancellationToken) =>
{
    await Task.Delay(500, cancellationToken);

    return Results.Text("<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'><rect width='10' height='10' fill='red'/></svg>", "image/svg+xml");
});

// A host page with nothing but the theme setup (BitThemePairBrowserTests): the
// root attributes the server resolves from this request's cookies, the first-paint script, and the library
// script that self-initializes from them - no Blazor, so a reload is a plain first paint. The query states the
// page's setup: default, light, dark, persist=1, cookie=1, available (comma-separated).
app.MapGet("/regression/theme-host", (HttpContext context) =>
{
    var query = context.Request.Query;
    var options = new BitThemeSsrOptions
    {
        DefaultTheme = query["default"],
        LightTheme = query["light"],
        DarkTheme = query["dark"],
        Persist = query["persist"] == "1",
        PersistCookie = query["cookie"] == "1",
        PersistedThemePair = context.Request.Cookies[BitThemeCookie.PairCookieName],
        AvailableThemes = ((string?)query["available"])?.Split(','),
    };
    var attributes = BitThemeSsr.BuildRootThemeAttributes(context.Request.Cookies[BitThemeCookie.PreferenceCookieName], options);

    return Results.Content($"""
        <!DOCTYPE html>
        <html lang="en" {attributes}>
        <head>
            <meta charset="utf-8" />
            {BitThemeSsr.InlineHeadScript}
        </head>
        <body>
            <script src="/_content/Bit.BlazorUI/scripts/bit.blazorui.js"></script>
        </body>
        </html>
        """, "text/html");
});

// What BitFileUpload sends its files to (/regression/form-inputs): one endpoint that takes every chunk, and one that
// refuses every chunk, which is how an upload fails.
app.MapPost("/api/upload", async (HttpRequest request) =>
{
    await request.Body.CopyToAsync(Stream.Null);
    return Results.Ok();
});
app.MapPost("/api/upload-fail", async (HttpRequest request) =>
{
    await request.Body.CopyToAsync(Stream.Null);
    return Results.StatusCode(StatusCodes.Status500InternalServerError);
});

app.MapGet("/api/server-errors",() => Results.Ok(Bit.BlazorUI.Tests.Performance.TestHost.ServerErrorLog.Current()));
app.MapDelete("/api/server-errors", () =>
{
    Bit.BlazorUI.Tests.Performance.TestHost.ServerErrorLog.Clear();
    return Results.Ok();
});

app.Run();

// Make Program class accessible for WebApplicationFactory
public partial class Program { }
