using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// The BroadcastChannel between the browser tabs sharing an account's BlazeDb database in multi-tab mode, through the
/// module <c>_content/Bit.Bsync.Storage.BlazeDb/bit-bsync-blazedb-tabs.js</c>.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed partial class BsyncBlazeDbBrowserTabChannel : IBsyncBlazeDbTabChannel
{
    internal const string ModuleName = "bit-bsync-blazedb-tabs";
    private static readonly Lock ImportGate = new();
    private static Task? _import;

    private readonly string _handle = Guid.NewGuid().ToString("N");
    private bool _disposed;

    private BsyncBlazeDbBrowserTabChannel()
    {
    }

    /// <inheritdoc />
    public event Action<BsyncBlazeDbTabMessage>? Received;

    /// <summary>Opens the channel named <paramref name="channelName"/>.</summary>
    public static async Task<BsyncBlazeDbBrowserTabChannel> OpenAsync(string channelName)
    {
        await EnsureModuleAsync().ConfigureAwait(false);
        var channel = new BsyncBlazeDbBrowserTabChannel();
        Open(channel._handle, channelName, channel.OnMessage);
        return channel;
    }

    /// <inheritdoc />
    public void Post(BsyncBlazeDbTabMessage message)
    {
        if (!_disposed)
        {
            PostMessage(_handle, JsonSerializer.Serialize(message, BsyncBlazeDbJson.Default.BsyncBlazeDbTabMessage));
        }
    }

    private void OnMessage(string json)
    {
        BsyncBlazeDbTabMessage? message;
        try
        {
            message = JsonSerializer.Deserialize(json, BsyncBlazeDbJson.Default.BsyncBlazeDbTabMessage);
        }
        catch (JsonException)
        {
            // Not ours (another version of the app, say): ignored.
            return;
        }

        if (message is not null)
        {
            Received?.Invoke(message);
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            Close(_handle);
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>Loads the module once per page; a failed load is tried again on the next open.</summary>
    internal static Task EnsureModuleAsync()
    {
        lock (ImportGate)
        {
            if (_import is null || _import.IsFaulted)
            {
                _import = JSHost.ImportAsync(ModuleName, ModuleUrl());
            }

            return _import;
        }
    }

    /// <summary>The module's URL, resolved against the document's base as a script's <c>src</c> would be.</summary>
    private static string ModuleUrl()
    {
        const string path = "_content/Bit.Bsync.Storage.BlazeDb/bit-bsync-blazedb-tabs.js";
        using var document = JSHost.GlobalThis.GetPropertyAsJSObject("document");
        var baseUri = document?.GetPropertyAsString("baseURI");
        return string.IsNullOrEmpty(baseUri) || !Uri.TryCreate(baseUri, UriKind.Absolute, out var baseUrl)
            ? "/" + path
            : new Uri(baseUrl, path).AbsoluteUri;
    }

    [JSImport("open", ModuleName)]
    private static partial void Open(string handle, string channelName, [JSMarshalAs<JSType.Function<JSType.String>>] Action<string> onMessage);

    [JSImport("post", ModuleName)]
    private static partial void PostMessage(string handle, string json);

    [JSImport("close", ModuleName)]
    private static partial void Close(string handle);
}
