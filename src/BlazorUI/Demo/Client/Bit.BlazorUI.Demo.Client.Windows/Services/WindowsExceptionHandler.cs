using Bit.BlazorUI.Demo.Client.Core.Services;
using Bit.BlazorUI.Demo.Client.Telemetry;

namespace Bit.BlazorUI.Demo.Client.Windows.Services;

public partial class WindowsExceptionHandler : ExceptionHandlerBase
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
