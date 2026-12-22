using Microsoft.AspNetCore.Components;

namespace Bit.BevTools;

/// <summary>
/// Built-in tabs snapshot session data in <see cref="ComponentBase.OnParametersSet"/>. Blazor skips
/// <c>SetParametersAsync</c> when a child's direct parameters are unchanged, and these tabs have none, so
/// the host cascades a monotonically increasing <see cref="Revision"/> whenever the open tab should re-read.
/// </summary>
public abstract class BevToolsTab : ComponentBase
{
    /// <summary>
    /// The panel the tab is shown in. A tab rendered outside one renders nothing, and runs none of its lifecycle, until
    /// it has one (see <see cref="SetParametersAsync"/>). A tab whose Host is taken away renders once more, without one,
    /// so its markup starts with <c>@if (Host is null) { return; }</c>, as the built-in ones do.
    /// </summary>
    [CascadingParameter]
    public BevToolsPanel Host { get; set; } = default!;

    [CascadingParameter(Name = "bev-rev")]
    public long Revision { get; set; }

    protected BevToolsSession Session => Host.Session;

    protected BevToolsUiState Ui => Host.Ui;

    private bool _hasHost;

    /// <summary>
    /// Sets the parameters, and goes on to initialise and render only inside a panel: a tab rendered outside one has no
    /// <see cref="Host"/> to read its session from, and renders nothing rather than failing its render. So a tab's
    /// lifecycle code never sees <see cref="Host"/> missing. A Host taken away renders the tab once more, empty:
    /// skipping that render left the tab on the page, its handlers wired to a panel it no longer had.
    /// </summary>
    public override Task SetParametersAsync(ParameterView parameters)
    {
        parameters.SetParameterProperties(this);
        if (Host is not null)
        {
            _hasHost = true;
            return base.SetParametersAsync(ParameterView.Empty);
        }

        if (_hasHost)
        {
            _hasHost = false;
            StateHasChanged();
        }

        return Task.CompletedTask;
    }
}
