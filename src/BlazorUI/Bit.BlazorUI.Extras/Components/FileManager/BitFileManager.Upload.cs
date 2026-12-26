using System.Globalization;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.BlazorUI;

// Uploading and downloading (BL-56 §8). Files picked in the browser's dialog, dropped onto the list or a folder, or pasted,
// are handed over by two hidden BitFileInputs (one picks files, the other a folder and takes the drops and the pastes), and
// go up as a job, three at a time: the folders of their paths in what was picked are made first (or found, where they are
// there already), and each file goes straight from the browser to an address the provider gives (GetUploadTargetAsync), or
// through the provider as the stream the input reads (UploadAsync). A file downloads from the address the provider's
// OpenAsync returns, or from its stream, saved by the browser; several download one after the other.
public partial class BitFileManager
{
    // How many files of an upload go at once.
    private const int ConcurrentUploads = 3;

    // How often an upload's progress is drawn while none of its files ends.
    private static readonly TimeSpan UploadDrawInterval = TimeSpan.FromMilliseconds(250);

    // The folder the picker was opened for, which the files picked go into; the folder shown, without one.
    private BitFileManagerItem? _uploadTarget;

    // The folders the files dropped or pasted go into, by the key of their drop: a folder dropped is read for as long as it
    // takes, and another drop, or the picker, can come before its files do.
    private readonly Dictionary<int, BitFileManagerItem> _drops = [];

    // Whether the app is being asked about an upload (OnBeforeOperation), which runs next.
    private bool _uploadAsked;

    // The files on their way straight from the browser to an upload target, by the key the script reports them by.
    private readonly Dictionary<int, (_BitFileManagerUpload Upload, TaskCompletionSource<int> Done)> _sends = [];
    private int _sendKey;



    // The hidden inputs, which hold the files picked until they are sent.
    internal BitFileInput? FilesInput { get; set; }

    internal BitFileInput? FolderInput { get; set; }



    /// <summary>
    /// Opens the browser's dialog that picks files to upload into the folder shown - or a folder, uploaded with everything
    /// in it - as the toolbar's Upload does. Returns whether the dialog was asked for: not without a provider that uploads
    /// (<see cref="BitFileManagerCapabilities.Upload"/>) and <see cref="Actions"/> that offer it, nor into a folder the
    /// user may not write into, nor while another operation runs. A browser opens the dialog only in answer to the user,
    /// so call it from a click or a key.
    /// </summary>
    /// <param name="folder">Whether to pick a folder rather than files.</param>
    public Task<bool> UploadAsync(bool folder = false) => BrowseAsync(_folder, folder);

    /// <summary>
    /// Downloads files, as the toolbar's Download does: each from the address, or the stream, the provider's
    /// <see cref="BitFileManagerProvider.OpenAsync"/> returns, one after the other, with the progress and a Cancel in the
    /// status bar. Returns whether the download ran: not without a provider that downloads
    /// (<see cref="BitFileManagerCapabilities.Download"/>) and <see cref="Actions"/> that offer it, for a folder or an
    /// item the user may not download, for no id the provider knows, nor while another operation runs.
    /// </summary>
    /// <param name="ids">The ids of the files: of the folder shown, or any the provider knows.</param>
    public async Task<bool> DownloadAsync(IEnumerable<string>? ids)
    {
        if (IsDisposed || Provider is not { } provider || ids is null || Ready is false || OffersDownload is false) return false;

        var items = new List<BitFileManagerItem>();
        foreach (var id in ids)
        {
            if (id is null || items.Exists(i => i.Id == id)) continue;

            if (_rowsById.TryGetValue(id, out var row))
            {
                items.Add(row.Item);
                continue;
            }

            try
            {
                if (await provider.GetItemAsync(id, _operationsCts.Token) is { } item) items.Add(item);
            }
            catch (Exception) when (IsDisposed is false)
            {
                // An id the provider cannot read is one not to download.
            }

            if (IsDisposed || ReferenceEquals(provider, Provider) is false) return false;
        }

        if (CanDownload(items) is false) return false;

        return await StartJobAsync(BitFileManagerOperationKind.Open, items, null, null, focusList: false, fromCut: false);
    }



    /// <summary>
    /// Files sent straight to an upload target: how many bytes of one have gone.
    /// </summary>
    [JSInvokable("UploadProgress")]
    public void _UploadProgress(int key, double sent)
    {
        if (_sends.TryGetValue(key, out var send) && sent > 0) send.Upload.Report((long)sent);
    }

    /// <summary>
    /// Files sent straight to an upload target: one has gone, with the status of the answer (0 when there was none, -1 when
    /// it was aborted).
    /// </summary>
    [JSInvokable("UploadDone")]
    public void _UploadDone(int key, int status)
    {
        if (_sends.TryGetValue(key, out var send)) send.Done.TrySetResult(status);
    }



    // Whether the inputs take no files: an upload reads the ones they hold, whose place another selection would take.
    private bool InputsBusy => _uploadAsked || _job is { Running: true, Kind: BitFileManagerOperationKind.Upload };

    private bool OffersUpload => Offers(BitFileManagerCapabilities.Upload, BitFileManagerActions.Upload);

    private bool OffersDownload => Offers(BitFileManagerCapabilities.Download, BitFileManagerActions.Download);

    private bool CanUploadInto(BitFileManagerItem? folder) =>
        folder is { IsFolder: true } && Ready && OffersUpload && Allows(folder, BitFileManagerPermissions.Write);

    private bool CanDownload(IReadOnlyList<BitFileManagerItem> items) =>
        items.Count > 0 && Ready && OffersDownload && items.All(i => i.IsFolder is false && Allows(i, BitFileManagerPermissions.Download));

    // The hidden inputs, drawn as a component of their own that draws them again only when what they are given changes.
    private void BuildUploadInputs(RenderTreeBuilder builder, bool drops)
    {
        builder.OpenRegion(0);
        builder.OpenComponent<_BitFileManagerInputs>(0);
        builder.AddComponentParameter(1, nameof(_BitFileManagerInputs.Manager), this);
        builder.AddComponentParameter(2, nameof(_BitFileManagerInputs.Accept), Accept);
        builder.AddComponentParameter(3, nameof(_BitFileManagerInputs.Drops), drops);
        builder.AddComponentParameter(4, nameof(_BitFileManagerInputs.Zone), UploadZone);
        builder.AddComponentParameter(5, nameof(_BitFileManagerInputs.Busy), InputsBusy);
        builder.CloseComponent();
        builder.CloseRegion();
    }

    // The toolbar's Download: the files selected.
    private Task DownloadSelectionAsync()
    {
        var targets = Targets();
        return CanDownload(targets)
            ? StartJobAsync(BitFileManagerOperationKind.Open, targets, null, null, focusList: false, fromCut: false)
            : Task.CompletedTask;
    }

    // What a drop zone of the inputs is: the file manager's own body.
    private string UploadZone => $"[data-bit-flm-zone=\"{UniqueId}\"]";

    // Opens the picker of files or of a folder, for the files to go into a folder.
    private async Task<bool> BrowseAsync(BitFileManagerItem? folder, bool directory)
    {
        if (IsDisposed || _uploadAsked || CanUploadInto(folder) is false || (directory ? FolderInput : FilesInput) is not { } input) return false;

        _uploadTarget = folder;
        try
        {
            await input.Browse();
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or OperationCanceledException)
        {
            return false;
        }

        return true;
    }

    // The files an input hands over: picked, dropped or pasted, into the folder they were meant for.
    internal async Task OnFilesPickedAsync(bool folder, BitFileInputInfo[]? files)
    {
        if (IsDisposing || files is not { Length: > 0 } || (folder ? FolderInput : FilesInput) is not { } input) return;

        BitFileManagerItem? target;
        if (files[0].DropKey is > 0 and var key)
        {
            // Dropped onto another provider's folder, or while an upload ran, which was said then.
            if (_drops.Remove(key, out target) is false) return;
        }
        else
        {
            target = _uploadTarget ?? _folder;
            _uploadTarget = null;
        }

        if (Working || _uploadAsked)
        {
            Announce(Words.JobRunning);
            StateHasChanged();
            return;
        }

        if (CanUploadInto(target) is false)
        {
            Announce(Words.ErrorDenied);
            StateHasChanged();
            return;
        }

        await StartUploadAsync(input, files, target!);
    }

    // The files of an input, uploaded into a folder: each as an item that names it, its path in what was picked as its id.
    private Task<bool> StartUploadAsync(BitFileInput input, IReadOnlyList<BitFileInputInfo> files, BitFileManagerItem folder)
    {
        var uploads = new List<_BitFileManagerUpload>(files.Count);
        foreach (var info in files)
        {
            if (info is null || info.Name.HasNoValue()) continue;

            var path = info.RelativePath.HasValue() ? info.RelativePath : info.Name;
            var folders = info.RelativePath.HasValue()
                ? info.RelativePath.Split('/', StringSplitOptions.RemoveEmptyEntries).SkipLast(1).ToArray()
                : [];

            var item = new BitFileManagerItem
            {
                Id = path,
                ParentId = folder.Id,
                Name = info.Name,
                Size = info.Size,
                ContentType = info.ContentType.HasValue() ? info.ContentType : null,
                Modified = info.LastModified > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(info.LastModified) : null,
                Permissions = BitFileManagerPermissions.None
            };

            uploads.Add(new _BitFileManagerUpload(input, info, item, folders));
        }

        if (uploads.Count == 0) return Task.FromResult(false);

        return StartJobAsync(BitFileManagerOperationKind.Upload, [.. uploads.Select(u => u.Item)], folder, null, focusList: false, fromCut: false, uploads);
    }

    // A file not sent at all: one larger than MaxUploadSize, or of a type Accept does not name.
    private void RefuseUnaccepted(BitFileInputInfo info)
    {
        if (MaxUploadSize > 0 && info.Size > MaxUploadSize)
        {
            throw new BitFileManagerException(BitFileManagerErrorKind.TooLarge, Format(Words.UploadTooLarge, FormatSize(MaxUploadSize)));
        }

        if (Accepts(Accept, info.Name, info.ContentType) is false)
        {
            throw new BitFileManagerException(BitFileManagerErrorKind.InvalidName, Words.UploadNotAccepted);
        }
    }

    // Whether a file is of a type an accept attribute names: an extension (.pdf, .tar.gz), a media type (application/pdf), or
    // one with a wildcard subtype (image/*); a null or empty one names every type.
    internal static bool Accepts(string? accept, string name, string? contentType)
    {
        if (accept.HasNoValue()) return true;

        foreach (var part in accept!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.StartsWith('.'))
            {
                if (name.EndsWith(part, StringComparison.OrdinalIgnoreCase)) return true;
            }
            else if (part.EndsWith("/*", StringComparison.Ordinal))
            {
                if (contentType.HasValue() && contentType!.StartsWith(part[..^1], StringComparison.OrdinalIgnoreCase)) return true;
            }
            else if (part.Equals(contentType, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    // The files of an upload, three at a time; a cancel stops them between files, and inside one for a provider that honors
    // the token (or the browser, sending to a target).
    private async Task RunUploadsAsync(BitFileManagerProvider provider, _BitFileManagerJob job)
    {
        var token = job.Cts.Token;
        var uploads = job.Uploads!;

        // The folders of the paths in what was picked, made (or found) once each, whichever file gets to one first.
        var folders = new Dictionary<string, Task<BitFileManagerItem>>(StringComparer.Ordinal);
        var next = 0;
        var drawn = System.Diagnostics.Stopwatch.GetTimestamp();

        async Task SendFilesAsync()
        {
            while (next < uploads.Count)
            {
                var upload = uploads[next++];

                if (token.IsCancellationRequested || IsDisposed)
                {
                    job.Canceled.Add(upload.Item);
                    continue;
                }

                try
                {
                    RefuseUnaccepted(upload.Info);

                    var folder = await FolderOfAsync(provider, job.Target!, folders, upload.Folders, token);
                    if (Owns(job) is false) return;

                    await UploadOneAsync(provider, job, upload, folder, token);
                    if (Owns(job) is false) return;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    job.Canceled.Add(upload.Item);
                    continue;
                }
                catch (Exception) when (Owns(job) is false)
                {
                    return;
                }
                catch (Exception ex)
                {
                    var message = MessageOf(ex);
                    job.Failed.Add(new BitFileManagerOperationFailure(upload.Item, ex, message));
                    await OnError.InvokeAsync(new BitFileManagerErrorEventArgs(BitFileManagerOperationKind.Upload, upload.Item.ParentId, ex, message));
                    if (Owns(job) is false) return;
                }

                job.Processed++;

                if (System.Diagnostics.Stopwatch.GetTimestamp() - drawn >= FlushTicks)
                {
                    drawn = System.Diagnostics.Stopwatch.GetTimestamp();
                    await FlushChangesAsync();
                    StateHasChanged();
                }
            }
        }

        _ = DrawUploadAsync(job);

        var senders = new Task[Math.Min(ConcurrentUploads, uploads.Count)];
        for (var i = 0; i < senders.Length; i++) senders[i] = SendFilesAsync();

        await Task.WhenAll(senders);
    }

    // The progress of an upload, drawn now and then while a large file goes and nothing else would draw it.
    private async Task DrawUploadAsync(_BitFileManagerJob job)
    {
        using var timer = new PeriodicTimer(UploadDrawInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(job.Cts.Token))
            {
                if (job.Running is false || IsDisposed || ReferenceEquals(_job, job) is false) return;

                StateHasChanged();
            }
        }
        catch (OperationCanceledException) { }
    }

    // The folder a file of a path in what was picked goes into: each folder of the path made in the one before it, from the
    // folder uploaded into.
    private async Task<BitFileManagerItem> FolderOfAsync(BitFileManagerProvider provider,
                                                         BitFileManagerItem root,
                                                         Dictionary<string, Task<BitFileManagerItem>> folders,
                                                         string[] names,
                                                         CancellationToken token)
    {
        var folder = root;
        for (var i = 0; i < names.Length; i++)
        {
            var path = string.Join('/', names, 0, i + 1);
            if (folders.TryGetValue(path, out var made) is false)
            {
                made = MakeFolderAsync(provider, folder, names[i], token);
                folders[path] = made;
            }

            folder = await made;
        }

        return folder;
    }

    // A folder of a folder upload: made, or the one of its name already there, which what is uploaded goes into beside what
    // it holds.
    private async Task<BitFileManagerItem> MakeFolderAsync(BitFileManagerProvider provider, BitFileManagerItem parent, string name, CancellationToken token)
    {
        try
        {
            var made = await provider.CreateFolderAsync(parent.Id, name, token);
            if (made is null) throw new BitFileManagerException(BitFileManagerErrorKind.Other);

            if (IsDisposed is false && ReferenceEquals(provider, Provider)) ApplyAdded(made);
            return made;
        }
        catch (BitFileManagerException ex) when (ex.Kind == BitFileManagerErrorKind.Conflict && token.IsCancellationRequested is false)
        {
            if (ex.Existing is { IsFolder: true } existing) return existing;

            if (ex.Existing is not null) throw;

            await foreach (var folder in provider.ListFoldersAsync(parent.Id, token))
            {
                if (folder is { IsFolder: true } && provider.NameComparer.Equals(folder.Name, name)) return folder;
            }

            throw;
        }
    }

    // Uploads one file: with Fail first, then, on a conflict, with what the user answers (or ConflictBehavior says).
    private async Task UploadOneAsync(BitFileManagerProvider provider, _BitFileManagerJob job, _BitFileManagerUpload upload, BitFileManagerItem folder, CancellationToken token)
    {
        var conflict = BitFileManagerConflict.Fail;
        BitFileManagerItem? existing = null;

        while (true)
        {
            var log = StartLogging();
            try
            {
                upload.Reset();
                var result = await SendAsync(provider, upload, folder, conflict, existing, token);
                if (result is null) throw new BitFileManagerException(BitFileManagerErrorKind.Other);

                var latest = await LatestAsync(provider, result, log, token);

                // Another provider took this one's place, or the file manager is gone.
                if (Owns(job) is false) throw new OperationCanceledException(token);

                if (conflict == BitFileManagerConflict.Replace && existing is not null && existing.Id != result.Id) ApplyRemoved(existing.Id, existing.ParentId);

                upload.Report(upload.Info.Size);
                job.Done.Add(result);
                ApplyResult(result, latest, null);

                return;
            }
            catch (BitFileManagerException ex) when (ex.Kind == BitFileManagerErrorKind.Conflict && conflict == BitFileManagerConflict.Fail && token.IsCancellationRequested is false)
            {
                var answer = ConflictBehavior ?? job.Remembered;
                if (answer is null)
                {
                    // One question at a time, while the other files keep going; an answer given for the rest answers it.
                    await job.Asking.WaitAsync(token);
                    try
                    {
                        answer = job.Remembered ?? await AskConflictAsync(job, upload.Item, folder, Math.Max(job.Items.Count - job.Processed - 1, 0));
                    }
                    finally
                    {
                        job.Asking.Release();
                    }
                }

                if (answer is null)
                {
                    job.Cts.Cancel();
                    throw new OperationCanceledException(token);
                }

                if (answer == BitFileManagerConflict.Fail) throw;

                if (answer == BitFileManagerConflict.Skip)
                {
                    upload.Report(upload.Info.Size);
                    job.Skipped.Add(upload.Item);
                    return;
                }

                existing = ex.Existing;

                // A Replace names the one item it may replace. A target's refusal (409, 412) names none, so it is looked for;
                // where none is found, nothing is replaced and the conflict stands.
                if (answer == BitFileManagerConflict.Replace)
                {
                    existing ??= await FindFileAsync(provider, folder, upload.Info.Name, token);
                    if (existing is null) throw;
                }

                conflict = answer.Value;
            }
            finally
            {
                StopLogging(log);
            }
        }
    }

    // The file of a name in a folder, as the provider lists it; null where there is none.
    private static async Task<BitFileManagerItem?> FindFileAsync(BitFileManagerProvider provider, BitFileManagerItem folder, string name, CancellationToken token)
    {
        await foreach (var item in provider.ListAsync(folder.Id, token))
        {
            if (item is { IsFolder: false } && provider.NameComparer.Equals(item.Name, name)) return item;
        }

        return null;
    }

    // A file sent to where the provider says: straight from the browser to a target it gives, or through it, read off the
    // input.
    private async Task<BitFileManagerItem> SendAsync(BitFileManagerProvider provider,
                                                     _BitFileManagerUpload upload,
                                                     BitFileManagerItem folder,
                                                     BitFileManagerConflict conflict,
                                                     BitFileManagerItem? existing,
                                                     CancellationToken token)
    {
        var info = upload.Info;

        var target = await provider.GetUploadTargetAsync(UploadOf(info, folder, conflict, existing, null, null), token);
        if (target is not null)
        {
            await SendToTargetAsync(upload, target, token);

            // The store has the file: a cancel from here on would leave it there with nothing to say what it is.
            return await provider.CompleteUploadAsync(target, CancellationToken.None);
        }

        var stream = await upload.Input.OpenReadStreamAsync(info, info.Size, token)
                     ?? throw new BitFileManagerException(BitFileManagerErrorKind.Other, Words.UploadUnreadable);

        await using var content = new _BitFileManagerReadStream(stream, upload);
        return await provider.UploadAsync(UploadOf(info, folder, conflict, existing, content, upload), token);
    }

    private static BitFileManagerUpload UploadOf(BitFileInputInfo info,
                                                 BitFileManagerItem folder,
                                                 BitFileManagerConflict conflict,
                                                 BitFileManagerItem? existing,
                                                 Stream? content,
                                                 IProgress<long>? progress) => new()
    {
        FolderId = folder.Id,
        Name = info.Name,
        Size = info.Size,
        ContentType = info.ContentType.HasValue() ? info.ContentType : null,
        Modified = info.LastModified > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(info.LastModified) : null,
        Content = content,
        Conflict = conflict,
        Existing = existing,
        Progress = progress
    };

    // A file sent by the browser to the address of a target, its progress reported as it goes; a cancel aborts the request.
    private async Task SendToTargetAsync(_BitFileManagerUpload upload, BitFileManagerUploadTarget target, CancellationToken token)
    {
        if (_BitFileManagerKinds.SafeUrl(target.Url) is not { } url || _dotnetObj is null)
        {
            throw new BitFileManagerException(BitFileManagerErrorKind.Other);
        }

        var key = ++_sendKey;
        var done = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        _sends[key] = (upload, done);

        try
        {
            var headers = new List<string>();
            foreach (var (name, value) in target.Headers ?? new Dictionary<string, string>())
            {
                if (name.HasNoValue() || value is null) continue;
                headers.Add(name);
                headers.Add(value);
            }

            bool sent;
            try
            {
                sent = await _js.BitFileManagerSend(UniqueId, _dotnetObj, key, upload.Input.UniqueId, upload.Info.FileId, url,
                                                    target.Method.HasValue() ? target.Method : "PUT", [.. headers], target.FormField);
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException)
            {
                sent = false;
            }

            if (sent is false) throw new BitFileManagerException(BitFileManagerErrorKind.Other, Words.UploadUnreadable);

            int status;
            using (token.Register(() =>
            {
                done.TrySetResult(-1);
                _ = AbortSendAsync(key);
            }))
            {
                status = await done.Task;
            }

            // Taken by the store, even where a cancel came right after.
            if (status is >= 200 and < 300) return;

            token.ThrowIfCancellationRequested();

            throw new BitFileManagerException(status switch
            {
                <= 0 => BitFileManagerErrorKind.Unavailable,
                401 or 403 => BitFileManagerErrorKind.Denied,
                409 or 412 => BitFileManagerErrorKind.Conflict,
                413 => BitFileManagerErrorKind.TooLarge,
                >= 500 => BitFileManagerErrorKind.Unavailable,
                _ => BitFileManagerErrorKind.Other
            });
        }
        finally
        {
            _sends.Remove(key);
        }
    }

    private async Task AbortSendAsync(int key)
    {
        try
        {
            await _js.BitFileManagerAbortSend(UniqueId, key);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or OperationCanceledException or ObjectDisposedException) { }
    }

    // A file downloaded: the browser saves it from the address, or from the stream, the provider gives. An address is handed to
    // the browser, which says nothing of what comes of it.
    private async Task DownloadOneAsync(BitFileManagerProvider provider, BitFileManagerItem item, CancellationToken token)
    {
        var content = await provider.OpenAsync(item.Id, token) ?? throw new BitFileManagerException(BitFileManagerErrorKind.Other);

        await using (content)
        {
            var name = content.FileName.HasValue() ? content.FileName! : item.Name;

            if (content.Url is { } address)
            {
                var url = _BitFileManagerKinds.SafeUrl(address) ?? throw new BitFileManagerException(BitFileManagerErrorKind.Other);
                await _js.BitFileManagerDownload(url, name, token);
            }
            else if (content.Stream is { } stream)
            {
                using var reference = new DotNetStreamReference(stream, leaveOpen: true);
                await _js.BitFileManagerSave(reference, name, content.ContentType ?? item.ContentType ?? string.Empty, token);
            }
            else
            {
                throw new BitFileManagerException(BitFileManagerErrorKind.NotSupported);
            }
        }
    }

    // What the status bar draws of a job's progress: the share of the bytes of an upload sent, or of the items done.
    private static (long Now, long Max) JobProgress(_BitFileManagerJob job)
    {
        if (job.Uploads is not null && job.TotalBytes > 0)
        {
            return (Math.Min(100, job.SentBytes * 100 / job.TotalBytes), 100);
        }

        return (job.Processed, job.Items.Count);
    }

    private static string JobProgressStyle(_BitFileManagerJob job)
    {
        var (now, max) = JobProgress(job);
        return string.Create(CultureInfo.InvariantCulture, $"inline-size:{(max == 0 ? 0 : 100.0 * now / max):0.##}%");
    }
}
