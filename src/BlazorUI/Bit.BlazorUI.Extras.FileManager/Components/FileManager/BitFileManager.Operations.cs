using System.Diagnostics;

namespace Bit.BlazorUI;

// The operations over many items (BL-56 §7, §8): delete, cut, copy and paste, Move to and Copy to, dragging, uploading and
// downloading, each a job of one provider call per item with its progress and Cancel in the status bar, asking the user about each conflict (or following
// ConflictBehavior), and applying what the provider returns to what the file manager shows without listing it again.
public partial class BitFileManager
{
    // How long what a job did stays in the status bar once it is over, unless it failed for an item.
    private const int JobSummaryMilliseconds = 5000;

    // What the renames and the folders created go by: cancelled when the provider changes or the file manager goes.
    private CancellationTokenSource _operationsCts = new();

    // The job running, or the last one, until what it did is taken out of the status bar.
    private _BitFileManagerJob? _job;

    // The items cut or copied, for pasting: the file manager's own clipboard (BL-56 §12.10). The cut ones are dimmed.
    private List<BitFileManagerItem> _clipboard = [];
    private bool _clipboardCut;
    private readonly HashSet<string> _cutIds = new(StringComparer.Ordinal);

    // The items the delete dialog asks about, and whether the focus goes back to the list once they are deleted.
    private List<BitFileManagerItem>? _deleting;
    private bool _deleteFocusList;

    // The conflict the user is asked about, and the folder picker of Move to and Copy to.
    private _BitFileManagerConflict? _conflict;
    private _BitFileManagerPicker? _picker;
    private bool _pickerReveal;



    // Whether a job is running, which no other operation starts beside.
    internal bool Working => _job is { Running: true };

    // The job running or over, for the tests.
    internal string? JobSummary => _job?.Summary;

    private BitFileManagerCapabilities Capabilities => Provider?.Capabilities ?? BitFileManagerCapabilities.None;

    // Whether the provider can do it at all, and the app offers it: what the toolbar shows a button for.
    private bool Offers(BitFileManagerCapabilities capability, BitFileManagerActions action) =>
        Provider is not null && (Capabilities & capability) == capability && (Actions & action) == action;

    // Whether an operation can start now: the file manager is interactive, enabled, shows a folder, and runs no job.
    private bool Ready => _interactive && Disabled is false && IsDisposed is false && _folder is not null && Working is false;

    private static bool Allows(BitFileManagerItem item, BitFileManagerPermissions permission) => (item.Permissions & permission) == permission;

    private bool IsRoot(BitFileManagerItem item) => item.Id == _root?.Id || item.ParentId is null;

    private bool CanCreateIn(BitFileManagerItem? folder) =>
        folder is { IsFolder: true } && Ready && Offers(BitFileManagerCapabilities.CreateFolder, BitFileManagerActions.CreateFolder) && Allows(folder, BitFileManagerPermissions.Write);

    private bool CanRename(BitFileManagerItem? item) =>
        item is not null && Ready && Offers(BitFileManagerCapabilities.Rename, BitFileManagerActions.Rename) && Allows(item, BitFileManagerPermissions.Rename) && IsRoot(item) is false;

    private bool CanDelete(IReadOnlyList<BitFileManagerItem> items) =>
        items.Count > 0 && Ready && Offers(BitFileManagerCapabilities.Delete, BitFileManagerActions.Delete) && items.All(i => Allows(i, BitFileManagerPermissions.Delete) && IsRoot(i) is false);

    private bool CanMove(IReadOnlyList<BitFileManagerItem> items) =>
        items.Count > 0 && Ready && Offers(BitFileManagerCapabilities.Move, BitFileManagerActions.Move) && items.All(i => Allows(i, BitFileManagerPermissions.Move) && IsRoot(i) is false);

    private bool CanCopy(IReadOnlyList<BitFileManagerItem> items) =>
        items.Count > 0 && Ready && Offers(BitFileManagerCapabilities.Copy, BitFileManagerActions.Copy) && items.All(i => Allows(i, BitFileManagerPermissions.Copy) && IsRoot(i) is false);

    // Whether the provider and the app offer pasting what the clipboard holds at all.
    private bool OffersPaste => _clipboardCut
        ? Offers(BitFileManagerCapabilities.Move, BitFileManagerActions.Move)
        : Offers(BitFileManagerCapabilities.Copy, BitFileManagerActions.Copy);

    private bool CanPasteInto(BitFileManagerItem? folder) =>
        _clipboard.Count > 0 && folder is { IsFolder: true } && Ready && OffersPaste && Allows(folder, BitFileManagerPermissions.Write);

    // What the actions of the list act on: the items selected, in their order; the current item, where nothing is selectable.
    private List<BitFileManagerItem> Targets()
    {
        var targets = new List<BitFileManagerItem>();

        if (SelectionMode == BitSelectionMode.None)
        {
            if (_focusId is not null && _rowsById.TryGetValue(_focusId, out var current)) targets.Add(current.Item);
            return targets;
        }

        if (_selected.Count == 0) return targets;

        foreach (var row in _rows)
        {
            if (_selected.Contains(row.Item.Id)) targets.Add(row.Item);
        }

        return targets;
    }

    // The ids of a folder and of every folder it is in, as far as the file manager knows them: a folder of the items cannot
    // go into any of them.
    private HashSet<string> ChainOf(BitFileManagerItem folder)
    {
        var chain = new HashSet<string>(StringComparer.Ordinal) { folder.Id };

        if (_nodes.TryGetValue(folder.Id, out var node))
        {
            for (var parent = node.Parent; parent is not null; parent = parent.Parent) chain.Add(parent.Item.Id);
            return chain;
        }

        var at = PathIndex(folder.Id);
        if (at >= 0)
        {
            for (var i = 0; i <= at; i++) chain.Add(_path[i].Id);
            return chain;
        }

        // A result of a search: the folders it is in, as far as the search knows them.
        if (_searchShown)
        {
            var id = folder.ParentId;
            for (var depth = 0; id is not null && depth < 256 && _knownFolders.TryGetValue(id, out var known); depth++)
            {
                chain.Add(id);
                id = known.ParentId;
            }

            return chain;
        }

        // A folder of the folder shown.
        if (folder.ParentId is not null && folder.ParentId == _folder?.Id)
        {
            foreach (var ancestor in _path) chain.Add(ancestor.Id);
        }

        return chain;
    }

    // Where a folder is on the path of the folder shown, or -1.
    private int PathIndex(string id)
    {
        for (var i = 0; i < _path.Count; i++)
        {
            if (_path[i].Id == id) return i;
        }

        return -1;
    }

    // What an announcement names the items by: the one item's name, or how many there are.
    private string ItemsText(IReadOnlyList<BitFileManagerItem> items) => items.Count == 1 ? items[0].Name : CountText(items.Count);



    // The items cut or copied, for pasting; a cut dims them until they are pasted.
    private void SetClipboard(List<BitFileManagerItem> items, bool cut)
    {
        if (items.Count == 0 || (cut ? CanMove(items) : CanCopy(items)) is false) return;

        _clipboard = items;
        _clipboardCut = cut;
        _cutIds.Clear();
        if (cut)
        {
            foreach (var item in items) _cutIds.Add(item.Id);
        }

        _attributesVersion++;
        Announce(Format(cut ? Words.ClipboardCut : Words.ClipboardCopy, ItemsText(items)));
        StateHasChanged();
    }

    private void ClearClipboard()
    {
        if (_clipboard.Count == 0) return;

        _clipboard = [];
        _clipboardCut = false;
        _cutIds.Clear();
        _attributesVersion++;
    }

    // A cut lets go of the items a job moved. The ones it did not - failed, skipped, left by a cancel - stay cut.
    private void ReleaseCut(_BitFileManagerJob job)
    {
        if (_clipboardCut is false) return;

        // By the ids they were cut with, which a move can change.
        var moved = new HashSet<string>(job.Items.Select(i => i.Id), StringComparer.Ordinal);
        moved.ExceptWith(job.Failed.Select(f => f.Item.Id));
        moved.ExceptWith(job.Skipped.Select(i => i.Id));
        moved.ExceptWith(job.Canceled.Select(i => i.Id));

        var left = _clipboard.FindAll(i => moved.Contains(i.Id) is false);
        if (left.Count == 0)
        {
            ClearClipboard();
            return;
        }

        _clipboard = left;
        _cutIds.ExceptWith(moved);
        _attributesVersion++;
    }

    // Pastes the clipboard's items into a folder: moves the cut ones (and lets go of them), copies the copied ones.
    private Task PasteAsync(BitFileManagerItem? folder, bool focusList)
    {
        if (CanPasteInto(folder) is false) return Task.CompletedTask;

        var kind = _clipboardCut ? BitFileManagerOperationKind.Move : BitFileManagerOperationKind.Copy;
        return StartJobAsync(kind, [.. _clipboard], folder, ChainOf(folder!), focusList, fromCut: _clipboardCut);
    }

    // Deletes items: after asking, unless ConfirmDelete is off or the provider's deletes go to a trash (BL-56 §12.11).
    private async Task RequestDeleteAsync(List<BitFileManagerItem> items, bool focusList)
    {
        if (CanDelete(items) is false) return;

        if (ConfirmDelete && (Capabilities & BitFileManagerCapabilities.Trash) == 0)
        {
            _deleting = items;
            _deleteFocusList = focusList;
            StateHasChanged();
            return;
        }

        await StartJobAsync(BitFileManagerOperationKind.Delete, items, null, null, focusList, fromCut: false);
    }

    // The delete dialog's button: it closes at once, and the job's progress is in the status bar.
    private Task ConfirmDeleteAsync()
    {
        if (_deleting is not { } items) return Task.CompletedTask;

        _deleting = null;
        _ = ObserveAsync(StartJobAsync(BitFileManagerOperationKind.Delete, items, null, null, _deleteFocusList, fromCut: false));
        return Task.CompletedTask;
    }

    private void OnDeleteDialogChanged(bool open)
    {
        if (open) return;

        _deleting = null;
        StateHasChanged();
    }

    // Starts a job, once the app's OnBeforeOperation lets it, and runs it to its end; returns whether it ran.
    private async Task<bool> StartJobAsync(BitFileManagerOperationKind kind,
                                           List<BitFileManagerItem> items,
                                           BitFileManagerItem? target,
                                           HashSet<string>? targetChain,
                                           bool focusList,
                                           bool fromCut,
                                           List<_BitFileManagerUpload>? uploads = null)
    {
        if (Provider is not { } provider || items.Count == 0 || Ready is false) return false;

        // A delete and a download are of the folder the items are in: none, for results of a search from more than one.
        var folderId = kind is BitFileManagerOperationKind.Delete or BitFileManagerOperationKind.Open
            ? items.TrueForAll(i => i.ParentId == items[0].ParentId) ? items[0].ParentId : null
            : target?.Id;
        var args = new BitFileManagerOperationEventArgs(kind, items.AsReadOnly(), folderId, null);

        // While the app is asked about an upload, the inputs that hold its files take no others in their place.
        if (uploads is not null && OnBeforeOperation.HasDelegate)
        {
            _uploadAsked = true;
            StateHasChanged();
        }

        try
        {
            await OnBeforeOperation.InvokeAsync(args);
        }
        finally
        {
            if (uploads is not null) _uploadAsked = false;
        }

        // Another job may have started while the app was asked.
        if (args.Cancel || Ready is false || ReferenceEquals(provider, Provider) is false)
        {
            if (uploads is not null && IsDisposed is false) StateHasChanged();
            return false;
        }

        var job = new _BitFileManagerJob(kind, items, target, targetChain ?? new(StringComparer.Ordinal))
        {
            FolderId = folderId,
            FromCut = fromCut,
            Trash = kind == BitFileManagerOperationKind.Delete && (Capabilities & BitFileManagerCapabilities.Trash) != 0,
            Uploads = uploads
        };
        _job = job;

        // Cancelled once another provider takes this one's place, or the file manager goes: the job is none of what is shown
        // then.
        var token = _operationsCts.Token;

        // Where the focus is, to put it on the row that takes the place of an item that goes.
        var focusIndex = IndexOf(_focusId);
        StateHasChanged();

        try
        {
            // The job is drawn as it starts - its progress, its Cancel - before its first item: one that is over within a
            // slice would otherwise run, and end, without ever being shown.
            await Task.Yield();

            await RunJobAsync(provider, job);

            // Before another job can start, which would paste again what this one moved; not another provider's clipboard, which
            // took the place of the one pasted.
            if (fromCut && Owns(job)) ReleaseCut(job);
        }
        finally
        {
            job.Running = false;
        }

        if (token.IsCancellationRequested) return true;

        await FlushChangesAsync();

        if (token.IsCancellationRequested) return true;

        // The focus was on an item that went: it goes to the row now in its place.
        if (_focusId is null || IndexOf(_focusId) < 0)
        {
            var index = Math.Min(Math.Max(focusIndex, 0), _rows.Count - 1);
            _focusId = index >= 0 ? _rows[index].Item.Id : null;
            if (_focusId is not null)
            {
                _pendingFocusId = _focusId;
                _pendingFocus = focusList;
            }
        }

        job.Summary = SummaryOf(job);
        Announce(job.Summary);
        StateHasChanged();

        await OnOperationCompleted.InvokeAsync(new BitFileManagerOperationResult(job.Kind, job.FolderId, [.. job.Done], [.. job.Failed], [.. job.Skipped], [.. job.Canceled]));

        if (job.Failed.Count == 0) _ = ClearJobLaterAsync(job, token);

        return true;
    }

    // Whether a running job is still the file manager's: not once another provider took its provider's place, or the file
    // manager is gone. What it still returns is then dropped.
    private bool Owns(_BitFileManagerJob job) => IsDisposed is false && ReferenceEquals(_job, job);

    // One provider call per item, the list drawn a tenth of a second apart; a cancel stops between items (and inside one, for
    // a provider that honors the token). A provider that answers at once would run the whole job without letting go of the
    // thread: the job lets go of it every slice, so what it draws reaches the page, a Cancel is heard, and a page on
    // WebAssembly stays responsive (BL-56 §10).
    private async Task RunJobAsync(BitFileManagerProvider provider, _BitFileManagerJob job)
    {
        if (job.Kind == BitFileManagerOperationKind.Upload)
        {
            await RunUploadsAsync(provider, job);
            return;
        }

        var token = job.Cts.Token;
        var drawn = Stopwatch.GetTimestamp();
        var yielded = drawn;

        for (var i = 0; i < job.Items.Count; i++)
        {
            var item = job.Items[i];

            if (token.IsCancellationRequested || IsDisposed)
            {
                job.Canceled.AddRange(job.Items.Skip(i));
                return;
            }

            try
            {
                if (job.Kind == BitFileManagerOperationKind.Delete)
                {
                    await provider.DeleteAsync(item.Id, token);
                    if (Owns(job) is false) return;

                    job.Done.Add(item);
                    ApplyRemoved(item.Id, item.ParentId);
                }
                else if (job.Kind == BitFileManagerOperationKind.Open)
                {
                    await DownloadOneAsync(provider, item, token);
                    if (Owns(job) is false) return;

                    job.Done.Add(item);
                }
                else
                {
                    await TransferAsync(provider, job, item, job.Items.Count - i - 1, token);
                    if (Owns(job) is false) return;
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                job.Canceled.AddRange(job.Items.Skip(i));
                return;
            }
            catch (Exception) when (Owns(job) is false)
            {
                return;
            }
            catch (Exception ex)
            {
                var message = MessageOf(ex);
                job.Failed.Add(new BitFileManagerOperationFailure(item, ex, message));
                await OnError.InvokeAsync(new BitFileManagerErrorEventArgs(job.Kind, item.Id, ex, message));
                if (Owns(job) is false) return;
            }

            job.Processed = i + 1;

            if (Stopwatch.GetTimestamp() - drawn >= FlushTicks)
            {
                await FlushChangesAsync();
                StateHasChanged();
                drawn = Stopwatch.GetTimestamp();
            }

            if (Stopwatch.GetTimestamp() - yielded >= SliceTicks)
            {
                // How far it has gone is drawn with every slice; the rows wait for the list's next drawing.
                StateHasChanged();

                // On WebAssembly only a timer gives the thread back to the browser after so short a slice: .NET runs what a
                // yield queues within the same call of the browser's until 30 ms of it have passed.
                if (OperatingSystem.IsBrowser()) await Task.Delay(1);
                else await Task.Yield();

                yielded = Stopwatch.GetTimestamp();
            }
        }
    }

    // Moves or copies one item: with Fail first, then, on a conflict, with what the user answers (or ConflictBehavior says).
    // A folder into itself, or into a folder inside it, is refused before the provider is asked.
    private async Task TransferAsync(BitFileManagerProvider provider, _BitFileManagerJob job, BitFileManagerItem item, int remaining, CancellationToken token)
    {
        var target = job.Target!;
        var move = job.Kind == BitFileManagerOperationKind.Move;

        if (item.IsFolder && job.TargetChain.Contains(item.Id))
        {
            throw new BitFileManagerException(BitFileManagerErrorKind.InvalidTarget);
        }

        // An item moved into the folder it is in stays where it is.
        if (move && item.ParentId == target.Id)
        {
            job.Skipped.Add(item);
            return;
        }

        var conflict = BitFileManagerConflict.Fail;
        BitFileManagerItem? existing = null;

        while (true)
        {
            var log = StartLogging();
            try
            {
                var result = move
                    ? await provider.MoveAsync(item.Id, target.Id, conflict, existing, token)
                    : await provider.CopyAsync(item.Id, target.Id, conflict, existing, token);

                if (result is null) throw new BitFileManagerException(BitFileManagerErrorKind.Other);

                var latest = await LatestAsync(provider, result, log, token);

                // Another provider took this one's place, or the file manager is gone. A Cancel of the user's leaves the job
                // where it is, and what the provider did all the same is done.
                if (Owns(job) is false) throw new OperationCanceledException(token);

                // The item a Replace put the new one in the place of is gone.
                if (conflict == BitFileManagerConflict.Replace && existing is not null && existing.Id != result.Id) ApplyRemoved(existing.Id, existing.ParentId);

                job.Done.Add(result);
                ApplyResult(result, latest, move ? item.ParentId : null);

                return;
            }
            catch (BitFileManagerException ex) when (ex.Kind == BitFileManagerErrorKind.Conflict && conflict == BitFileManagerConflict.Fail && token.IsCancellationRequested is false)
            {
                var answer = ConflictBehavior ?? job.Remembered ?? await AskConflictAsync(job, item, target, remaining);

                // The dialog closed: the job is canceled, this item with the rest.
                if (answer is null)
                {
                    job.Cts.Cancel();
                    throw new OperationCanceledException(token);
                }

                if (answer == BitFileManagerConflict.Fail) throw;

                if (answer == BitFileManagerConflict.Skip)
                {
                    job.Skipped.Add(item);
                    return;
                }

                conflict = answer.Value;
                existing = ex.Existing;
            }
            finally
            {
                StopLogging(log);
            }
        }
    }

    // Asks the user what to do with an item whose name is taken where it goes, and waits for the answer; a Cancel of the job
    // answers for the user.
    private async Task<BitFileManagerConflict?> AskConflictAsync(_BitFileManagerJob job, BitFileManagerItem item, BitFileManagerItem target, int remaining)
    {
        // The changes the job left for its next drawing are drawn now, with the question: it can wait a long time.
        await FlushChangesAsync();

        var question = new _BitFileManagerConflict(item, target, remaining);
        _conflict = question;
        StateHasChanged();

        BitFileManagerConflict? answer;
        using (job.Cts.Token.Register(static state => ((_BitFileManagerConflict)state!).Answer.TrySetResult(null), question))
        {
            answer = await question.Answer.Task;
        }

        if (ReferenceEquals(_conflict, question)) _conflict = null;
        if (answer is { } given && question.ApplyToNext) job.Remembered = given;

        StateHasChanged();
        return answer;
    }

    // Disabled, the dialog takes no answer; it can still be closed, which cancels the job rather than leave it waiting.
    private void AnswerConflict(BitFileManagerConflict? answer)
    {
        if (Disabled && answer is not null) return;

        _conflict?.Answer.TrySetResult(answer);
    }

    private void OnConflictDialogChanged(bool open)
    {
        if (open is false) AnswerConflict(null);
    }

    private void OnConflictApplyToNextChanged(bool value)
    {
        if (Disabled is false && _conflict is { } conflict) conflict.ApplyToNext = value;
    }

    // What a job says once it is over: what it did, and what it failed for, skipped or left when it was canceled.
    private string SummaryOf(_BitFileManagerJob job)
    {
        var done = CountText(job.Done.Count);
        var parts = new List<string>(4)
        {
            job.Kind switch
            {
                BitFileManagerOperationKind.Delete => Format(job.Trash ? Words.TrashDone : Words.DeleteDone, done),
                BitFileManagerOperationKind.Move => Format(Words.MoveDone, done, job.Target?.Name ?? string.Empty),
                BitFileManagerOperationKind.Upload => Format(Words.UploadDone, done, job.Target?.Name ?? string.Empty),
                BitFileManagerOperationKind.Open => Format(Words.DownloadDone, done),
                _ => Format(Words.CopyDone, done, job.Target?.Name ?? string.Empty)
            }
        };

        if (job.Failed.Count > 0) parts.Add(Format(Words.JobFailed, CountText(job.Failed.Count)));
        if (job.Skipped.Count > 0) parts.Add(Format(Words.JobSkipped, CountText(job.Skipped.Count)));
        if (job.Canceled.Count > 0) parts.Add(Words.JobCanceled);

        return string.Join(", ", parts);
    }

    // What the status bar says of a job that runs.
    private string JobText(_BitFileManagerJob job)
    {
        var format = job.Kind switch
        {
            BitFileManagerOperationKind.Delete => Words.Deleting,
            BitFileManagerOperationKind.Move => Words.Moving,
            BitFileManagerOperationKind.Upload => Words.Uploading,
            BitFileManagerOperationKind.Open => Words.Downloading,
            _ => Words.Copying
        };

        return Format(format, Math.Min(job.Processed + 1, job.Items.Count), job.Items.Count);
    }

    private void CancelJob() => _job?.Cts.Cancel();

    // A job over: Retry runs it again for the items it failed for, Dismiss takes it out of the status bar.
    private Task RetryJobAsync()
    {
        if (_job is not { Running: false, Failed.Count: > 0 } job) return Task.CompletedTask;

        var failed = job.Failed.Select(f => f.Item).ToList();

        // The files of an upload it failed for, still in the inputs that hold them.
        var uploads = job.Uploads?.FindAll(u => failed.Exists(f => ReferenceEquals(f, u.Item)));

        return StartJobAsync(job.Kind, failed, job.Target, job.Target is null ? null : job.TargetChain, focusList: false, fromCut: job.FromCut, uploads);
    }

    private void DismissJob()
    {
        if (_job is { Running: true }) return;

        _job = null;
        StateHasChanged();
    }

    // By the operations' token rather than the job's own, which a canceled job's has already ended.
    private async Task ClearJobLaterAsync(_BitFileManagerJob job, CancellationToken token)
    {
        try
        {
            await Task.Delay(JobSummaryMilliseconds, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (IsDisposed || ReferenceEquals(_job, job) is false) return;

        _job = null;
        StateHasChanged();
    }



    // Move to and Copy to: the picker opens on the folder shown.
    private void OpenPicker(BitFileManagerOperationKind kind, List<BitFileManagerItem> items)
    {
        var allowed = kind == BitFileManagerOperationKind.Move ? CanMove(items) : CanCopy(items);
        if (allowed is false || _path.Count == 0) return;

        _picker = new _BitFileManagerPicker(kind, items, _path);
        _ = ObserveAsync(LoadPickerAsync(_picker, cameFrom: null));
        StateHasChanged();
    }

    // Lists the subfolders of the folder the picker shows (the ones the app's Filter keeps), sorted by name.
    private async Task LoadPickerAsync(_BitFileManagerPicker picker, string? cameFrom)
    {
        if (Provider is not { } provider) return;

        picker.Cts?.Cancel();
        picker.Cts?.Dispose();
        picker.Cts = new CancellationTokenSource();
        var token = picker.Cts.Token;
        var folder = picker.Folder;

        picker.Folders = null;
        picker.Error = null;
        picker.Active = -1;
        StateHasChanged();

        var folders = new List<BitFileManagerItem>();
        try
        {
            await foreach (var item in provider.ListFoldersAsync(folder.Id, token))
            {
                if (token.IsCancellationRequested) return;
                if (item is { IsFolder: true } && (_filter is null || _filter(item))) folders.Add(item);
            }
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex) when (IsDisposed is false)
        {
            var message = MessageOf(ex);
            if (ReferenceEquals(_picker, picker))
            {
                picker.Error = message;
                picker.Folders = [];
                StateHasChanged();
            }

            await OnError.InvokeAsync(new BitFileManagerErrorEventArgs(BitFileManagerOperationKind.List, folder.Id, ex, message));
            return;
        }

        // A listing the picker left can end without another item to stop at, its folder's place taken by another one.
        if (token.IsCancellationRequested || IsDisposed || ReferenceEquals(_picker, picker) is false) return;

        var compare = System.Globalization.CultureInfo.CurrentCulture.CompareInfo;
        folders.Sort((a, b) =>
        {
            var order = _BitFileManagerSorter.CompareNames(a.Name, b.Name, compare);
            return order != 0 ? order : string.CompareOrdinal(a.Id, b.Id);
        });

        picker.Folders = folders;
        var back = cameFrom is null ? -1 : folders.FindIndex(f => f.Id == cameFrom);
        picker.Active = back >= 0 ? back : folders.Count > 0 ? 0 : -1;
        _pickerReveal = true;
        StateHasChanged();
    }

    private Task OpenPickerFolderAsync(int index)
    {
        if (Disabled || _picker is not { Folders: { } folders } picker || index < 0 || index >= folders.Count) return Task.CompletedTask;

        picker.Path = [.. picker.Path, folders[index]];
        return LoadPickerAsync(picker, cameFrom: null);
    }

    private Task PickerUpAsync()
    {
        if (Disabled || _picker is not { Path.Count: > 1 } picker) return Task.CompletedTask;

        var cameFrom = picker.Folder.Id;
        picker.Path = [.. picker.Path.Take(picker.Path.Count - 1)];
        return LoadPickerAsync(picker, cameFrom);
    }

    private async Task OnPickerKeyDownAsync(KeyboardEventArgs e)
    {
        if (Disabled || _picker is not { } picker || e.IsComposing || e.CtrlKey || e.MetaKey) return;

        var count = picker.Folders?.Count ?? 0;
        switch (e.Key)
        {
            case "ArrowDown" when e.AltKey is false && count > 0:
                picker.Active = Math.Min(picker.Active + 1, count - 1);
                break;
            case "ArrowUp" when e.AltKey && picker.Path.Count > 1:
            case "Backspace" when e.AltKey is false && picker.Path.Count > 1:
                await PickerUpAsync();
                return;
            case "ArrowUp" when count > 0:
                picker.Active = Math.Max(picker.Active - 1, 0);
                break;
            case "Home" when count > 0:
                picker.Active = 0;
                break;
            case "End" when count > 0:
                picker.Active = count - 1;
                break;
            case "Enter" when e.AltKey is false && picker.Active >= 0:
                await OpenPickerFolderAsync(picker.Active);
                return;
            default:
                return;
        }

        _pickerReveal = true;
        StateHasChanged();
    }

    // Whether the items can go into the folder the picker shows: one the user may write into, which is none of the folders
    // moved or copied nor inside one of them, and, for a move, where they are not all already.
    private bool PickerAccepts(_BitFileManagerPicker picker)
    {
        var folder = picker.Folder;
        if (Allows(folder, BitFileManagerPermissions.Write) is false || Ready is false) return false;

        foreach (var ancestor in picker.Path)
        {
            if (picker.Items.Exists(i => i.IsFolder && i.Id == ancestor.Id)) return false;
        }

        return picker.Kind == BitFileManagerOperationKind.Copy || picker.Items.Exists(i => i.ParentId != folder.Id);
    }

    // The picker's button: the items go into the folder it shows.
    private Task ConfirmPickerAsync()
    {
        if (_picker is not { } picker || PickerAccepts(picker) is false) return Task.CompletedTask;

        _picker = null;
        picker.Cts?.Cancel();
        var chain = new HashSet<string>(picker.Path.Select(p => p.Id), StringComparer.Ordinal);
        _ = ObserveAsync(StartJobAsync(picker.Kind, picker.Items, picker.Folder, chain, focusList: false, fromCut: false));
        return Task.CompletedTask;
    }

    private void OnPickerDialogChanged(bool open)
    {
        if (open || _picker is not { } picker) return;

        picker.Cts?.Cancel();
        _picker = null;
        StateHasChanged();
    }

    private string PickerOptionId(int index) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{_Id}-po{index}");

    // The ids of the picker's listbox, and of what it says in place of the folders (loading, none, a failure).
    private string PickerListId => $"{_Id}-pkl";

    private string PickerStatusId => $"{_Id}-pks";

    // Cancels everything the operations started: another provider, or the file manager gone.
    private void ResetOperations()
    {
        _operationsCts.Cancel();
        _operationsCts.Dispose();
        _operationsCts = new CancellationTokenSource();

        _job?.Cts.Cancel();
        _job = null;
        _conflict?.Answer.TrySetResult(null);
        _conflict = null;
        _picker?.Cts?.Cancel();
        _picker = null;
        _deleting = null;
        _renaming = null;
        _uploadTarget = null;
        _drops.Clear();
        foreach (var (_, send) in _sends) send.Done.TrySetResult(-1);
        _dragItems = [];
        _clipboard = [];
        _clipboardCut = false;
        _cutIds.Clear();
        ResetMenu();

        // What a job was left to draw, or to go to, is of the provider that goes: its ids name nothing of another one's.
        _changeLeftAt = null;
        _gone = false;
        _goneTo = null;
        _pathMoved = false;
        _searchAgain = false;
    }
}
