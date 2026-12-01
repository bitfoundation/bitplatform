using Bit.BlazorUI.Demo.Client.Telemetry;

namespace Bit.BlazorUI.Demo.Client.Maui.Services;

/// <summary>
/// You can easily install Sentry, Firebase Crashlytics, and other exception tracking libraries in your Client.Maui project.
/// Then, you can use their APIs to monitor all exceptions across Android, iOS, Windows, and macOS.
/// </summary>
public partial class MauiExceptionHandler : ExceptionHandlerBase
{
    [AutoInject] private readonly IServiceProvider serviceProvider = default!;

    public override void Handle(Exception exception, IDictionary<string, object?>? parameters = null)
    {
        if (exception is TaskCanceledException)
        {
            return;
        }

        AppTelemetry.ReportHandledException(serviceProvider, exception, parameters);

        base.Handle(exception, parameters);
    }
}
