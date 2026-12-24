using Microsoft.JSInterop;

namespace Bit.Bsync.Samples.Tasks.Client;

/// <summary>
/// Attachments in the browser (task F1) through the <see cref="BsyncAttachments"/> facade (D7): verified bytes in IndexedDB,
/// one store per server/tenant/user account, moved by durable jobs. A task is pushed only once the server holds every
/// attachment this device added to it (<see cref="EnsureUploadedAsync"/> is the collection's <c>ReadyToPush</c>), so
/// other devices never see a task whose attachment cannot be downloaded.
/// </summary>
public sealed class TaskAttachments(SignIn session, Uri server) : IAsyncDisposable
{
    /// <summary>The largest file the app attaches.</summary>
    public const long MaxSize = 50L * 1024 * 1024;

    private BsyncAttachments? _attachments;
    private HttpClient? _http;

    public event Action? Changed;

    /// <summary>Opens the signed-in user's store. Call after signing in, before the tasks collection syncs.</summary>
    public async Task OpenAsync(IJSRuntime js)
    {
        await DisposeAsync();
        _http = new HttpClient(new BearerHandler(session) { InnerHandler = new HttpClientHandler() }) { BaseAddress = server };
        _attachments = await BsyncBrowserAttachments.OpenAsync(js, session.Account, _http, new BsyncAttachmentOptions
        {
            SoftBudgetBytes = 128 * 1024 * 1024,
            HardBudgetBytes = 256 * 1024 * 1024,
            MaxUnseekableImportBytes = MaxSize,
            Transfer = new BsyncHttpBlobTransferOptions { DownloadTickets = true },
        });
        _attachments.Changed += () => Changed?.Invoke();
    }

    private BsyncAttachments Files => _attachments ?? throw new InvalidOperationException("Sign in first.");

    /// <summary>Stores a file on this device, verified, and returns the reference to save in the task.</summary>
    public Task<BsyncBlobReference> ImportAsync(Stream content, string fileName, string contentType, CancellationToken cancellationToken = default) =>
        Files.ImportAsync(content, fileName, contentType, cancellationToken);

    /// <summary>Whether the verified content is on this device.</summary>
    public Task<bool> IsLocalAsync(BsyncBlobReference attachment) => Files.IsLocalAsync(attachment);

    /// <summary>Downloads an attachment, continuing an interrupted download.</summary>
    public Task DownloadAsync(BsyncBlobReference attachment, CancellationToken cancellationToken = default) => Files.EnsureLocalAsync(attachment, cancellationToken);

    public async Task<BsyncBlobTransferState?> UploadStateAsync(BsyncBlobReference attachment) =>
        (await Files.Jobs.GetAsync(attachment.Sha256, BsyncBlobTransferDirection.Upload))?.State;

    /// <summary>Opens the verified content, or returns <see langword="null"/> when it is not on this device.</summary>
    public Task<Stream?> OpenReadAsync(BsyncBlobReference attachment) => Files.OpenAsync(attachment);

    /// <summary>
    /// Uploads the attachments of <paramref name="task"/> that this device holds and the server may not, and returns
    /// whether the task may be pushed. Offline (or on any transfer failure) the task waits, and the next sync tries again.
    /// </summary>
    public ValueTask<bool> EnsureUploadedAsync(TaskDocument task, CancellationToken cancellationToken) =>
        _attachments is null
            ? ValueTask.FromResult(task.Deleted || task.Attachments.Count == 0)
            : _attachments.ReadyToPush<TaskDocument>(t => t.Attachments)(task, cancellationToken);

    /// <summary>
    /// Releases this device's pins on the attachments of <paramref name="task"/> once the server accepted the task (B4):
    /// the task was pushed only after the server held every attachment, so the bytes may now leave the cache under
    /// capacity pressure and be downloaded again on demand. Until then the pin keeps them for the upload.
    /// </summary>
    public Task ReleaseAcceptedAsync(TaskDocument task, BsyncItemStatus? status, CancellationToken cancellationToken = default) =>
        _attachments?.ReleaseAcceptedAsync(task.Attachments, status, cancellationToken) ?? Task.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        if (_attachments is { } attachments)
        {
            _attachments = null;
            await attachments.DisposeAsync();
        }

        _http?.Dispose();
        _http = null;
    }
}
