using Bit.Belemetry;
using Bit.BlazorUI.Demo.Client.Telemetry;

namespace Bit.BlazorUI.Demo.Client.Maui;

public partial class MainPage
{
    private readonly IExceptionHandler exceptionHandler;
    private readonly IBitDeviceCoordinator deviceCoordinator;

    public MainPage(IExceptionHandler exceptionHandler, IBitDeviceCoordinator deviceCoordinator)
    {
        this.exceptionHandler = exceptionHandler;
        this.deviceCoordinator = deviceCoordinator;

        InitializeComponent();

        // bitplatform's own telemetry (Client/Telemetry): starts Belemetry's script in the web view.
        if (AppTelemetry.IsOn)
        {
            blazorWebView.RootComponents.Add(new RootComponent { Selector = "head::after", ComponentType = typeof(BelemetryInitializer) });
        }
    }

    protected async override void OnAppearing()
    {
        try
        {
            base.OnAppearing();

            await deviceCoordinator.ApplyTheme(AppInfo.Current.RequestedTheme is AppTheme.Dark);
        }
        catch (Exception exp)
        {
            exceptionHandler.Handle(exp);
        }
    }
}
