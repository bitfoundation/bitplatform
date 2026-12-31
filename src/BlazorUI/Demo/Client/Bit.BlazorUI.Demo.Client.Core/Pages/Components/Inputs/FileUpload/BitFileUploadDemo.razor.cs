namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Inputs.FileUpload;

public partial class BitFileUploadDemo
{
    /// <summary>The topic the address names (/components/fileupload/{Topic}); null for the overview.</summary>
    [Parameter] public string? Topic { get; set; }

    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "Accept",
            Type = "string?",
            DefaultValue = "null",
            Description = "Accepted file types for the file browser using MIME types or file extensions (e.g., \"image/*\", \".pdf,.doc\"), applied to the accept attribute of the underlying input element. When not set, the accept attribute is generated from AllowedExtensions.",
        },
        new()
        {
            Name = "AllowDrop",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether files can be selected by dragging them from the operating system and dropping them on the component.",
        },
        new()
        {
            Name = "AllowDuplicates",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether a file that is already in the file list can be selected again. When disabled, a newly selected file matching an existing one by name, size and last modified time is rejected with the DuplicateErrorMessage instead of being uploaded a second time, becoming eligible again once the file it duplicates is removed. A file of PreloadedFiles counts as one already in the list, matched by name and size alone since a server reports no modification time.",
        },
        new()
        {
            Name = "AllowedExtensions",
            Type = "IReadOnlyCollection<string>",
            DefaultValue = "[\"*\"]",
            Description = "Allowed file types for validation purposes, accepting both file extensions (with an optional leading dot, case-insensitive) and MIME types with an optional wildcard (e.g., \"image/*\"). Use [\"*\"] to allow all file types. Files not matching any of these entries will not be uploaded.",
        },
        new()
        {
            Name = "AllowPaste",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether files can be selected by pasting them from the clipboard onto the component. The paste is only captured while the focus is inside the component.",
        },
        new()
        {
            Name = "AnnouncementProvider",
            Type = "Func<IReadOnlyList<BitFileInfo>, string?>?",
            DefaultValue = "null",
            Description = "Custom provider of the text announced by the screen reader through the live region of the component whenever the file list or an upload outcome changes. Receives the current file list and returns the text to announce, or null to announce nothing. When not set, a built-in English announcement is used.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "Append",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether a new selection is added to the end of the current file list instead of replacing it, which is what lets the user build a batch up over several rounds of browsing, dropping or pasting. The files already in the list keep their upload state."
        },
        new()
        {
            Name = "AutoChunkSize",
            Type = "bool",
            DefaultValue = "false",
            Description = "Calculate the chunk size dynamically based on the user's Internet speed between 512 KB and 10 MB."
        },
        new()
        {
            Name = "AutoReset",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the file list and the upload state are cleared right before the file dialog opens, so that every browse starts from a clean slate - the list empties even if the dialog is then cancelled."
        },
        new()
        {
            Name = "AutoRetries",
            Type = "int",
            DefaultValue = "0",
            Description = "The number of times a failed upload of a file gets retried automatically before it is reported as failed. In the chunked mode each retry resumes from the last successfully uploaded chunk. Set to 0 (the default) to disable the automatic retries."
        },
        new()
        {
            Name = "AutoRetryDelay",
            Type = "TimeSpan?",
            DefaultValue = "null",
            Description = "The delay before each automatic retry of a failed upload. Set to null (the default) to retry immediately."
        },
        new()
        {
            Name = "AutoRetryDelayProvider",
            Type = "Func<BitFileInfo, int, TimeSpan?>?",
            DefaultValue = "null",
            Description = "Custom delay before each automatic retry, which is what turns the fixed AutoRetryDelay into a backoff: it receives the file - whose ResponseStatus says what the server answered - and the number of the attempt about to be made, counting from 1, and returns how long to wait before it. Returning null falls back to the AutoRetryDelay, which is also what a provider that throws does, so a miscalculated delay never swallows the retry itself."
        },
        new()
        {
            Name = "AutoUpload",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the selected files start uploading the moment they are selected, skipping the per-file upload button entirely, for the cases where the selection itself expresses the intent to upload."
        },
        new()
        {
            Name = "CancelAllText",
            Type = "string",
            DefaultValue = "Cancel all",
            Description = "The text of the \"Cancel all\" button of the batch actions (see ShowBatchActions).",
        },
        new()
        {
            Name = "CancelButtonTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The tooltip of the cancel upload button, which is also used as the prefix of its accessible label (e.g., \"Cancel report.pdf\"). Defaults to \"Cancel\".",
        },
        new()
        {
            Name = "CanceledUploadMessage",
            Type = "string",
            DefaultValue = "File upload canceled",
            Description = "The message shown for canceled file uploads."
        },
        new()
        {
            Name = "CancelIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon to use for the cancel upload button using custom CSS classes for external icon libraries. Takes precedence over CancelIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "CancelIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon to use for the cancel upload button from the built-in Fluent UI icons. Defaults to Cancel when not set.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "Capture",
            Type = "string?",
            DefaultValue = "null",
            Description = "The capture behavior of the file input on devices with a camera or microphone, rendered as the capture attribute of the input element (e.g., \"user\" for the front camera, \"environment\" for the rear camera).",
        },
        new()
        {
            Name = "ChunkedUpload",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether each file is sliced and sent as a series of sequential requests instead of one monolithic one, which is what makes a paused or failed file resume from the last chunk that made it through rather than starting over, so a dropped connection costs one chunk instead of the whole transfer."
        },
        new()
        {
            Name = "ChunkSize",
            Type = "long?",
            DefaultValue = "null",
            Description = "The size in bytes of each chunk of a chunked upload. When not set - and whenever AutoChunkSize is enabled, which takes the decision over - it starts at 512 KB."
        },
        new()
        {
            Name = "Classes",
            Type = "BitFileUploadClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the BitFileUpload.",
            LinkType = LinkType.Link,
            Href = "#class-styles"
        },
        new()
        {
            Name = "ClearText",
            Type = "string",
            DefaultValue = "Clear",
            Description = "The text of the \"Clear\" button of the batch actions (see ShowBatchActions), which resets the component.",
        },
        new()
        {
            Name = "Color",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The general color of the file upload, applied to the browse button, the drag-and-drop indicator, the progress bars and the hovered action buttons. An explicit value wins over the --bit-FileUpload-* color variables; left unset, the file upload is primary unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#color-enum"
        },
        new()
        {
            Name = "ConcurrentUploads",
            Type = "int",
            DefaultValue = "0",
            Description = "The maximum number of files uploading at the same time, the remaining ones waiting in a queue in selection order and starting as soon as a slot frees up. Set to 0 (the default) to start every file at once."
        },
        new()
        {
            Name = "Description",
            Type = "string?",
            DefaultValue = "null",
            Description = "A short hint rendered under the browse button and wired to it through aria-describedby, which is the place to spell out the accepted file types and the size limits so that both sighted and screen reader users learn the constraints before hitting them.",
        },
        new()
        {
            Name = "DescriptionTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom Razor template of the hint rendered under the browse button, taking precedence over Description.",
        },
        new()
        {
            Name = "Directory",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether to select folders (directories) instead of files, rendered as the webkitdirectory attribute. All files inside the selected folder and its subfolders will be added to the file list. It also makes a dropped folder expand into its contents instead of being ignored.",
        },
        new()
        {
            Name = "DropZoneSelector",
            Type = "string?",
            DefaultValue = "null",
            Description = "A CSS selector of one or more elements outside the component that accept a drop as well, which is how a whole form, a card or the page itself becomes the drop target while the browse button stays where it is. The root element is always a drop zone and needs no selector of its own; the elements this one names are matched whenever a drag reaches them, so one rendered later is a drop zone from the moment it matches. While files are dragged over any of them, all of them carry the Classes.Dragging class and the Styles.Dragging inline style, and the focus being inside one of them is also what lets a paste land in this component.",
        },
        new()
        {
            Name = "DuplicateErrorMessage",
            Type = "string",
            DefaultValue = "The file is already selected",
            Description = "The message shown for the files rejected for being already in the file list while AllowDuplicates is disabled."
        },
        new()
        {
            Name = "ErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "A line under the browse button, ahead of the description, saying why the value was rejected - by a server, a rule spanning two fields - which marks the file upload invalid in the same way Invalid does. The browse button is described by it, and a live region announces it the moment it shows up. Inside an EditForm, ShowValidationMessage shows the messages of the cascading EditContext in this same place while it is not set.",
        },
        new()
        {
            Name = "ErrorMessageAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text a screen reader is given for a rejection with no text of its own: an ErrorMessageTemplate, in place of the default \"Invalid input\", or the forced Invalid state, which is only announced when this is set. The browse button references it through its aria-describedby as well. A plain ErrorMessage is its own text and never uses it.",
        },
        new()
        {
            Name = "ErrorMessageTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom content of the error message, replacing the plain ErrorMessage text and marking the file upload invalid in the same way. It is announced through ErrorMessageAriaLabel, or as \"Invalid input\" when that is not set.",
        },
        new()
        {
            Name = "FailedRemoveMessage",
            Type = "string",
            DefaultValue = "File remove failed",
            Description = "The message shown for failed file removes."
        },
        new()
        {
            Name = "FailedUploadMessage",
            Type = "string",
            DefaultValue = "File upload failed",
            Description = "The message shown for failed file uploads."
        },
        new()
        {
            Name = "FileListAriaLabel",
            Type = "string",
            DefaultValue = "Selected files",
            Description = "The accessible name of the file list, so that a screen reader user landing on it is told what the list they are in holds instead of only how many items it has. Set it to an empty string to leave the list unnamed.",
        },
        new()
        {
            Name = "FileSizeFormatter",
            Type = "Func<long, string>?",
            DefaultValue = "null",
            Description = "Custom formatter of the file size shown under the name of each file item. Receives the size of the file in bytes and returns the text to display, which is the place to localize the units or to switch between the binary and the decimal bases. When not set, a built-in humanizer is used.",
        },
        new()
        {
            Name = "FileValidator",
            Type = "Func<BitFileInfo, string?>?",
            DefaultValue = "null",
            Description = "Custom validation function called for each newly selected file after the built-in validations pass. Return an error message to reject the file so it will not be uploaded, or null to accept it.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "FileViewTemplate",
            Type = "RenderFragment<BitFileInfo>?",
            DefaultValue = "null",
            Description = "Custom Razor template rendering each item of the file list in place of the built-in one, receiving the file as its context with its name, size, progress, speed and status all available. It is only asked for the files that are actually in the list, so a removed file leaves no empty item behind.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "HideFileView",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the built-in file list is left unrendered. The files are still selected, validated, uploaded and reported through the Files property and the callbacks - they are simply not drawn, which is what the surrounding page needs when it shows the attachments in a layout of its own."
        },
        new()
        {
            Name = "HideLabel",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether to hide the default browse button label from the UI."
        },
        new()
        {
            Name = "Invalid",
            Type = "bool",
            DefaultValue = "false",
            Description = "Marks the file upload as invalid, giving a value rejected by something other than the cascading EditContext the same look and the same aria-invalid that a failing data annotation gives it. Pair it with ErrorMessage to say what is wrong; a message on its own already implies this state.",
        },
        new()
        {
            Name = "Label",
            Type = "string",
            DefaultValue = "Browse",
            Description = "The text of the browse button. Setting it to an empty string hides the button altogether."
        },
        new()
        {
            Name = "LabelIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the browse button using custom CSS classes for external icon libraries. Takes precedence over LabelIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "LabelIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon of the browse button from the built-in Fluent UI icons. Defaults to CloudUpload in the ShowDropArea mode, and to no icon otherwise.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "LabelIconPlacement",
            Type = "BitPlacement?",
            DefaultValue = "null",
            Description = "The position of the icon of the browse button relative to its text: Start (the default) or End. Only Start and End are honoured, and they follow the reading direction; any other value leaves the icon where Start would put it. In the ShowDropArea mode the icon is stacked above or below the text instead.",
            LinkType = LinkType.Link,
            Href = "#placement-enum"
        },
        new()
        {
            Name = "LabelTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom Razor template rendered in place of the browse button, which also replaces the built-in dashed drop indicator living on that button - a custom label should bring its own drag feedback through the Dragging entry of Classes or Styles."
        },
        new()
        {
            Name = "MaxCount",
            Type = "int",
            DefaultValue = "0",
            Description = "Maximum allowed number of files in the file list (0 for unlimited). Files selected beyond this count are rejected at selection time and will not be uploaded. Only files that pass the other validations consume a slot."
        },
        new()
        {
            Name = "MaxCountErrorMessage",
            Type = "string",
            DefaultValue = "The maximum number of files is exceeded",
            Description = "Specifies the message shown for the files rejected due to exceeding the maximum number of files."
        },
        new()
        {
            Name = "MaxSize",
            Type = "long",
            DefaultValue = "0",
            Description = "The maximum allowed size in bytes of each file (0 for unlimited). A larger file is rejected at selection time with the MaxSizeErrorMessage and will not be uploaded."
        },
        new()
        {
            Name = "MaxSizeErrorMessage",
            Type = "string",
            DefaultValue = "The file size is larger than the max size",
            Description = "The message shown for the files rejected for being larger than the MaxSize."
        },
        new()
        {
            Name = "MaxTotalSize",
            Type = "long",
            DefaultValue = "0",
            Description = "Maximum allowed total size in bytes of all the files of the file list (0 for unlimited). Files pushing the accumulated size beyond this limit are rejected at selection time and will not be uploaded, becoming eligible again once removals free up room. Only files that pass the other validations consume the budget."
        },
        new()
        {
            Name = "MaxTotalSizeErrorMessage",
            Type = "string",
            DefaultValue = "The total size of the files is larger than the max total size",
            Description = "Specifies the message shown for the files rejected for making the total size of the file list exceed the maximum total size."
        },
        new()
        {
            Name = "MinSize",
            Type = "long",
            DefaultValue = "0",
            Description = "The minimum allowed size in bytes of each file (0 for no limit). A smaller file is rejected at selection time with the MinSizeErrorMessage and will not be uploaded."
        },
        new()
        {
            Name = "MinSizeErrorMessage",
            Type = "string",
            DefaultValue = "The file size is smaller than the min size",
            Description = "The message shown for the files rejected for being smaller than the MinSize."
        },
        new()
        {
            Name = "Multiple",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether several files can be handed over at once, both through the file dialog and through a single drop or paste. Without it a multi-file drop or paste is trimmed down to its first file."
        },
        new()
        {
            Name = "NotAllowedExtensionErrorMessage",
            Type = "string",
            DefaultValue = "The file type is not allowed",
            Description = "The message shown for the files rejected for not matching any entry of AllowedExtensions."
        },
        new()
        {
            Name = "OnAllUploadsComplete",
            Type = "EventCallback<BitFileInfo[]>",
            Description = "Callback for when every file of a batch that actually started uploading has reached a terminal state - completed, failed, canceled, removed or rejected by the validations. A selection that was never asked to upload never settles, so it never reports itself as complete.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "OnFilesChange",
            Type = "EventCallback<BitFileInfo[]>",
            Description = "Callback for when file or files status change. It is invoked with the whole file list right after a selection, and with only the file that changed whenever a single status changes afterwards, so the current state of the batch is better read back from the Files property than from the argument. The inherited OnChange reports the Value alone - the names of the files that are part of it - and only when that value actually moved.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "OnInvalid",
            Type = "EventCallback<BitFileInfo[]>",
            Description = "Callback invoked right after OnFilesChange whenever a selection carries at least one file rejected by the validations, providing an array of only the rejected files along with their messages.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "OnProgress",
            Type = "EventCallback<BitFileInfo>",
            Description = "Callback for when the upload of a file makes progress, invoked on every progress report of the browser with the file whose TotalUploadedSize, UploadSpeed and RemainingTime have just moved.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "OnRemoveComplete",
            Type = "EventCallback<BitFileInfo>",
            Description = "Callback for when a file has been removed, whether it was dropped from the list on this side or deleted from the server through the RemoveUrl.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "OnRemoveFailed",
            Type = "EventCallback<BitFileInfo>",
            Description = "Callback for when the removal of a file from the server failed, leaving the file in the list with the FailedRemoveMessage rather than pretending it is gone.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "OnUploadComplete",
            Type = "EventCallback<BitFileInfo>",
            Description = "Callback for when a file has been uploaded successfully, with the body of the server response of its last request on its Message.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "OnUploadFailed",
            Type = "EventCallback<BitFileInfo>",
            Description = "Callback for when the upload of a file failed for good - after the automatic retries, if any, have all been spent - with the body of the failed response on its Message.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "OnUploading",
            Type = "EventCallback<BitFileInfo>",
            Description = "Callback for when a file upload is about to start, invoked before the request that carries its first byte and therefore once per run of the file rather than once per chunk. It is the place to attach the HttpHeaders and the FormFields that belong to this one file, both of which are read again for every request it makes.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "PauseButtonTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The tooltip of the pause upload button, which is also used as the prefix of its accessible label (e.g., \"Pause report.pdf\"). Defaults to \"Pause\".",
        },
        new()
        {
            Name = "PauseIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon to use for the pause upload button using custom CSS classes for external icon libraries. Takes precedence over PauseIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "PauseIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon to use for the pause upload button from the built-in Fluent UI icons. Defaults to Pause when not set.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "PreloadedFileMessage",
            Type = "string",
            DefaultValue = "Already uploaded",
            Description = "The status message shown for the files of PreloadedFiles, which are already on the server rather than freshly uploaded and would otherwise read as an upload that just succeeded."
        },
        new()
        {
            Name = "PreloadedFiles",
            Type = "IReadOnlyCollection<BitFileInfo>?",
            DefaultValue = "null",
            Description = "The files that are already on the server, shown in the list from the start so that a form editing a record can present the attachments it already has next to the ones the user is adding. They carry no content on this side, so they are never uploaded: each starts out completed, counts towards MaxCount and MaxTotalSize like any other file, and its remove button deletes it from the server through the RemoveUrl with its FileId in the BIT_FILE_ID header. The list is built from the collection again whenever the files in it change - which files, by their FileId, rather than which array they arrive in - and the instances in it are the very ones the list then holds, so their Status is where to read what became of each of them.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "QueuedUploadMessage",
            Type = "string",
            DefaultValue = "Waiting to upload",
            Description = "The message shown for the files waiting in the queue for a free slot of the ConcurrentUploads limit, which is what tells a file that is about to start apart from one that was never asked to upload."
        },
        new()
        {
            Name = "ReadImageDimensions",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether to read the pixel dimensions of the selected image files, filling the Width and Height of each of them before the validations run, so that a FileValidator can reject an image by its dimensions. Reading them means decoding every image in the browser, which costs time and memory on a large selection, so it is off by default.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "RemoveButtonTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The tooltip of the remove file button, which is also used as the prefix of its accessible label (e.g., \"Remove report.pdf\"). Defaults to \"Remove\".",
        },
        new()
        {
            Name = "RemoveIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon to use for the remove file button using custom CSS classes for external icon libraries. Takes precedence over RemoveIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "RemoveIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon to use for the remove file button from the built-in Fluent UI icons. Defaults to Delete when not set.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "RemoveRequestHttpHeaders",
            Type = "Dictionary<string, string>?",
            DefaultValue = "null",
            Description = "Custom HTTP headers attached to the remove request."
        },
        new()
        {
            Name = "RemoveRequestHttpHeadersProvider",
            Type = "Func<Task<Dictionary<string, string>>>?",
            DefaultValue = "null",
            Description = "The provider function creating the HTTP headers of the remove request, invoked right before the request goes out and taking precedence over RemoveRequestHttpHeaders."
        },
        new()
        {
            Name = "RemoveRequestHttpMethod",
            Type = "string?",
            DefaultValue = "null",
            Description = "The HTTP method of the remove request (e.g., \"POST\"). Defaults to \"DELETE\".",
        },
        new()
        {
            Name = "RemoveRequestQueryStrings",
            Type = "Dictionary<string, string>?",
            DefaultValue = "null",
            Description = "Custom query strings appended to the URL of the remove request."
        },
        new()
        {
            Name = "RemoveRequestQueryStringsProvider",
            Type = "Func<Task<Dictionary<string, string>>>?",
            DefaultValue = "null",
            Description = "The provider function creating the query strings of the remove request, invoked right before the request goes out and taking precedence over RemoveRequestQueryStrings."
        },
        new()
        {
            Name = "RemoveUrl",
            Type = "string?",
            DefaultValue = "null",
            Description = "URL of the server endpoint removing the files. A file whose bytes already reached the server is deleted from it through a request to this URL carrying its name as a query string and its id in the BIT_FILE_ID header; a file that never uploaded is simply dropped from the list without one."
        },
        new()
        {
            Name = "RetryButtonTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The tooltip of the retry button of a failed or canceled file, which is also used as the prefix of its accessible label (e.g., \"Retry report.pdf\"). Falls back to UploadButtonTitle and then to \"Retry\".",
        },
        new()
        {
            Name = "RetryIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon to use for the retry button of a failed or canceled file using custom CSS classes for external icon libraries. Takes precedence over RetryIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "RetryIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon to use for the retry button of a failed or canceled file from the built-in Fluent UI icons. Falls back to UploadIconName and then to Refresh.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "ShouldAutoRetry",
            Type = "Func<BitFileInfo, int, bool>?",
            DefaultValue = "null",
            Description = "Decides whether a failed upload is worth retrying automatically, receiving the file and the HTTP status code of the failed request (0 for a network error, a timeout or an aborted request) and returning true to spend one of the AutoRetries attempts on it. When not set, a built-in rule retries network errors, timeouts, 408, 429 and the 5xx server errors, and gives up right away on the other 4xx.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "ShowBatchActions",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether an action bar with \"Upload all\", \"Cancel all\" and \"Clear\" buttons is rendered under the file list. A button with nothing to act on stays in place, marked aria-disabled, so the focus is never lost to it. The AutoUpload mode leaves out \"Upload all\"."
        },
        new()
        {
            Name = "ShowDropArea",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the browse button is rendered as a large drop area - a full-width dashed panel with an icon over the Label - instead of a regular button. It stays a real button, so it is reached with Tab and opens the file dialog with Enter or Space."
        },
        new()
        {
            Name = "ShowPreview",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether a thumbnail of every selected image is shown at the head of its file item, produced entirely in the browser from an object URL that is handed back as soon as the file is removed or the component is reset. The same URL is on the PreviewUrl of each file. A file that is not an image takes a glyph of its type in a box of the same size instead, so that the names of a mixed list stay lined up along one edge."
        },
        new()
        {
            Name = "ShowRemoveButton",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether each settled file item offers a remove button, which drops a file that never uploaded from the list and deletes an uploaded one from the server through the RemoveUrl."
        },
        new()
        {
            Name = "ShowValidationMessage",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the messages the cascading EditContext holds for the bound field under the browse button, where ErrorMessage goes, so an EditForm needs no ValidationMessage component beside the file upload. The browse button references them through aria-describedby, so they are read out whenever it takes the focus; they are not announced as they appear, since a submit validates every field at once. An ErrorMessage or ErrorMessageTemplate of the app's own wins the place while it is set.",
        },
        new()
        {
            Name = "Size",
            Type = "BitSize?",
            DefaultValue = "null",
            Description = "The size of the file upload, applied to the browse button and the file list items. An explicit value wins over the --bit-FileUpload-* size variables; left unset, the file upload is medium unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#size-enum"
        },
        new()
        {
            Name = "Styles",
            Type = "BitFileUploadClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the BitFileUpload.",
            LinkType = LinkType.Link,
            Href = "#class-styles"
        },
        new()
        {
            Name = "SuccessfulUploadMessage",
            Type = "string",
            DefaultValue = "File upload succeeded",
            Description = "The message shown for successful file uploads."
        },
        new()
        {
            Name = "UploadAllText",
            Type = "string",
            DefaultValue = "Upload all",
            Description = "The text of the \"Upload all\" button of the batch actions (see ShowBatchActions).",
        },
        new()
        {
            Name = "UploadButtonTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The tooltip of the upload button, which is also used as the prefix of its accessible label (e.g., \"Upload report.pdf\"). Defaults to \"Upload\".",
        },
        new()
        {
            Name = "UploadFormFieldName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the form field carrying the file content in the upload request. Defaults to \"file\".",
        },
        new()
        {
            Name = "UploadIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon to use for the upload button using custom CSS classes for external icon libraries. Takes precedence over UploadIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "UploadIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon to use for the upload button from the built-in Fluent UI icons. Defaults to Play when not set.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "UploadRequestFormFields",
            Type = "Dictionary<string, string>?",
            DefaultValue = "null",
            Description = "Additional multipart form fields sent alongside the content of every file in its upload requests, for the endpoints that read their metadata from the form rather than from the query string. The FormFields of a file is merged over these for that file.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "UploadRequestHttpHeaders",
            Type = "Dictionary<string, string>?",
            DefaultValue = "null",
            Description = "Custom HTTP headers attached to the upload requests, fixed at selection time."
        },
        new()
        {
            Name = "UploadRequestHttpHeadersProvider",
            Type = "Func<Task<Dictionary<string, string>>>?",
            DefaultValue = "null",
            Description = "The provider function to create the http headers for upload request. Unlike UploadRequestHttpHeaders, it is invoked right before every single request - each file and each chunk - which is what lets it hand over a freshly minted access token."
        },
        new()
        {
            Name = "UploadRequestHttpMethod",
            Type = "string?",
            DefaultValue = "null",
            Description = "The HTTP method of the upload request (e.g., \"PUT\"). Defaults to \"POST\".",
        },
        new()
        {
            Name = "UploadRequestQueryStrings",
            Type = "Dictionary<string, string>?",
            DefaultValue = "null",
            Description = "Custom query strings appended to the URL of the upload requests, fixed at selection time."
        },
        new()
        {
            Name = "UploadRequestQueryStringsProvider",
            Type = "Func<Task<Dictionary<string, string>>>?",
            DefaultValue = "null",
            Description = "The provider function to create the query strings for upload request. Unlike UploadRequestQueryStrings, it is invoked right before every single request - each file and each chunk - which is what lets it hand over a value that does not survive a batch."
        },
        new()
        {
            Name = "UploadTimeout",
            Type = "TimeSpan?",
            DefaultValue = "null",
            Description = "The timeout of the upload request for each file or chunk. When it elapses the upload of the file fails. Set to null (the default) for no timeout.",
        },
        new()
        {
            Name = "UploadUrl",
            Type = "string?",
            DefaultValue = "null",
            Description = "URL of the server endpoint receiving the files, fixed at selection time. Use UploadUrlProvider instead for an endpoint that has to be minted per request."
        },
        new()
        {
            Name = "UploadUrlProvider",
            Type = "Func<Task<string?>>?",
            DefaultValue = "null",
            Description = "The provider function to create the URL of the server endpoint receiving the files. Unlike UploadUrl, it is invoked right before every single request - each file and each chunk - which is what lets it hand over a presigned URL that expires."
        },
        new()
        {
            Name = "Value",
            Type = "string?",
            DefaultValue = "null",
            Description = "The names of the files of the list joined with commas (report.pdf,photo.png), or null while it holds none - this is the parameter to bind (@bind-Value), so a [Required] or a [RegularExpression] on the bound property validates the selection in an EditForm. Only the files that are still part of it count: one the validations rejected, or whose upload failed, was canceled or was removed, is left out, while a preloaded one and one still waiting to be uploaded are in. A browser cannot be handed files from code, so the value is the list's to write: one set from outside that empties it resets the selection (as Reset does, keeping the preloaded files), and any other is left until the list next changes and writes its own back.",
        },
        new()
        {
            Name = "Variant",
            Type = "BitVariant?",
            DefaultValue = "null",
            Description = "The visual variant of the browse button, which decides how much of the Color it carries: a full fill, only an outline, or neither.",
            LinkType = LinkType.Link,
            Href = "#variant-enum"
        },
        new()
        {
            Name = "WithCredentials",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the upload request is sent with credentials such as cookies and authorization headers for cross-origin requests (the withCredentials flag of the underlying XMLHttpRequest).",
        }
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "bit-icon-info",
            Title = "BitIconInfo",
            Parameters =
            [
               new()
               {
                   Name = "Name",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Gets or sets the name of the icon."
               },
               new()
               {
                   Name = "BaseClass",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Gets or sets the base CSS class for the icon. For built-in Fluent UI icons, this defaults to \"bit-icon\". For external icon libraries like FontAwesome, you might set this to \"fa\" or leave empty."
               },
               new()
               {
                   Name = "Prefix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Gets or sets the CSS class prefix used before the icon name. For built-in Fluent UI icons, this defaults to \"bit-icon--\". For external icon libraries, you might set this to \"fa-\" or leave empty."
               },
            ]
        },
        new()
        {
            Id = "file-info",
            Title = "BitFileInfo",
            Parameters =
            [
               new()
               {
                   Name = "ContentType",
                   Type = "string",
                   DefaultValue = "string.Empty",
                   Description = "The Content-Type of the selected file."
               },
               new()
               {
                   Name = "Name",
                   Type = "string",
                   DefaultValue = "string.Empty",
                   Description = "The name of the selected file."
               },
               new()
               {
                   Name = "Size",
                   Type = "long",
                   Description = "The size of the selected file."
               },
               new()
               {
                   Name = "FileId",
                   Type = "string",
                   DefaultValue = "string.Empty",
                   Description = "The file ID of the selected file, this is a GUID."
               },
               new()
               {
                   Name = "Index",
                   Type = "int",
                   Description = "The index of the file among the ones picked in this browser, which is what names the transfer behind it. A preloaded file was never picked and has no transfer of its own, so its index is -1."
               },
               new()
               {
                   Name = "LastModified",
                   Type = "long",
                   Description = "The last modified time of the file reported by the browser, in milliseconds since the Unix epoch."
               },
               new()
               {
                   Name = "LastModifiedDate",
                   Type = "DateTimeOffset",
                   Description = "The last modified time of the file reported by the browser, as a DateTimeOffset."
               },
               new()
               {
                   Name = "LastChunkUploadedSize",
                   Type = "long",
                   Description = "The size of the last uploaded chunk of the file."
               },
               new()
               {
                   Name = "TotalUploadedSize",
                   Type = "long",
                   Description = "The total uploaded size of the file."
               },
               new()
               {
                   Name = "PreviewUrl",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "An object URL of the file content that can be used as the source of an img element to preview image files. This is only populated for image files when the ShowPreview parameter of the BitFileUpload is enabled."
               },
               new()
               {
                   Name = "Width",
                   Type = "int?",
                   DefaultValue = "null",
                   Description = "The width of the image in pixels, only populated for decodable image files when the ReadImageDimensions parameter of the BitFileUpload is enabled. It is null for anything else."
               },
               new()
               {
                   Name = "Height",
                   Type = "int?",
                   DefaultValue = "null",
                   Description = "The height of the image in pixels, only populated for decodable image files when the ReadImageDimensions parameter of the BitFileUpload is enabled. It is null for anything else."
               },
               new()
               {
                   Name = "UploadSpeed",
                   Type = "double?",
                   DefaultValue = "null",
                   Description = "The observed speed of the upload of this file in bytes per second, measured over the request currently in flight. It is null while the file is not uploading and until the first progress report arrives."
               },
               new()
               {
                   Name = "RemainingTime",
                   Type = "TimeSpan?",
                   DefaultValue = "null",
                   Description = "The estimated time left before the upload of this file completes, derived from the UploadSpeed and the bytes still to be sent. It is null whenever the speed is unknown."
               },
               new()
               {
                   Name = "IsQueued",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Whether the file is waiting in the upload queue for a free slot of the ConcurrentUploads limit, which is what tells a file that is about to start apart from one that was never asked to upload."
               },
               new()
               {
                   Name = "IsPreloaded",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Whether the file was handed over through the PreloadedFiles parameter instead of being picked in the browser, which is to say it is already on the server: there is no content on this side to send, so it is never uploaded, and removing it deletes it from the server through the RemoveUrl."
               },
               new()
               {
                   Name = "Message",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The message attached to the current Status of the file: the reason it was rejected by the validations before the upload, or the body of the server response of its upload or removal."
               },
               new()
               {
                   Name = "ResponseStatus",
                   Type = "int?",
                   DefaultValue = "null",
                   Description = "The HTTP status code of the last upload or removal response this file received, which is what tells an authorization problem from a payload that was too large or from a server that is temporarily down. It is 0 when the request never reached the server at all - a network error, a timeout or an abort - and null while no request of this file has come back yet."
               },
               new()
               {
                   Name = "Status",
                   Type = "BitFileUploadStatus",
                   DefaultValue = "Pending",
                   Description = "The status of the file in the BitFileUpload.",
                   LinkType = LinkType.Link,
                   Href = "#upload-status-enum"
               },
               new()
               {
                   Name = "HttpHeaders",
                   Type = "Dictionary<string, string>?",
                   DefaultValue = "null",
                   Description = "Additional custom HTTP headers attached to the upload requests of this specific file (e.g., set from the OnUploading callback)."
               },
               new()
               {
                   Name = "FormFields",
                   Type = "Dictionary<string, string>?",
                   DefaultValue = "null",
                   Description = "Additional multipart form fields sent alongside the content of this specific file in its upload requests, merged over the ones of the UploadRequestFormFields parameter of the BitFileUpload. The natural place to fill it in is the OnUploading callback."
               }
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitFileUploadClassStyles",
            Parameters =
            [
               new()
               {
                   Name = "Root",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the root element of the BitFileUpload."
               },
               new()
               {
                   Name = "Dragging",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the root element while files are being dragged over the BitFileUpload."
               },
               new()
               {
                   Name = "DraggingRejected",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles added on top of Dragging while the dragged files are known to be turned away - a MIME type the AllowedExtensions rule does not accept, or more files than the MaxCount leaves room for."
               },
               new()
               {
                   Name = "Label",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the browse button (label) of the BitFileUpload."
               },
               new()
               {
                   Name = "LabelIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the icon of the browse button of the BitFileUpload."
               },
               new()
               {
                   Name = "Description",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the description (hint) of the BitFileUpload."
               },
               new()
               {
                   Name = "ErrorMessageContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the error message container of the file upload.",
               },
               new()
               {
                   Name = "ErrorMessage",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the error message text of the file upload.",
               },
               new()
               {
                   Name = "FileList",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the file list container of the BitFileUpload."
               },
               new()
               {
                   Name = "FileItem",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "Preview",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the image preview thumbnail of each file item of the BitFileUpload, and for the box that takes its place with a type glyph for a file that is not an image."
               },
               new()
               {
                   Name = "PreviewIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the type glyph shown in place of the preview thumbnail of a file item that is not an image."
               },
               new()
               {
                   Name = "FileName",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the file name of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "FileSize",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the file size of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "Percentage",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the upload percent indicator of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "ProgressBarContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the progress bar container of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "ProgressBar",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the progress bar of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "StatusMessage",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the status message of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "UploadButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the upload button of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "UploadIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the upload button icon of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "PauseButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the pause button of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "PauseIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the pause button icon of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "CancelButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the cancel button of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "CancelIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the cancel button icon of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "RemoveButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the remove button of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "RemoveIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the remove button icon of each file item of the BitFileUpload."
               },
               new()
               {
                   Name = "RemoveSpinnerContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the container of the spinner that takes the place of the remove button of a file item while that file is being removed from the server."
               },
               new()
               {
                   Name = "RemoveSpinner",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the spinner that takes the place of the remove button of a file item while that file is being removed from the server."
               },
               new()
               {
                   Name = "BatchActions",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the container of the batch action buttons of the BitFileUpload."
               },
               new()
               {
                   Name = "BatchActionButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for each batch action button (Upload all, Cancel all, Clear) of the BitFileUpload."
               },
            ]
        }
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        DemoSharedEnums.BitColor(),
        DemoSharedEnums.BitSize(),
        DemoSharedEnums.BitPlacement(),
        DemoSharedEnums.BitVariant(),
        new()
        {
            Id = "upload-status-enum",
            Name = "BitFileUploadStatus",
            Description = "",
            Items =
            [
                new()
                {
                    Name = "Pending",
                    Description = "The file is selected and queued, and its uploading has not started yet.",
                    Value = "0",
                },
                new()
                {
                    Name = "InProgress",
                    Description = "File uploading is in progress.",
                    Value = "1",
                },
                new()
                {
                    Name = "Paused",
                    Description = "File uploading progress is paused by the user.",
                    Value = "2",
                },
                new()
                {
                    Name = "Canceled",
                    Description = "File uploading progress is canceled by the user.",
                    Value = "3",
                },
                new()
                {
                    Name = "Completed",
                    Description = "The file is successfully uploaded.",
                    Value = "4",
                },
                new()
                {
                    Name = "Failed",
                    Description = "The file has a problem and progress is failed.",
                    Value = "5",
                },
                new()
                {
                    Name = "Removed",
                    Description = "The uploaded file removed by the user.",
                    Value = "6",
                },
                new()
                {
                    Name = "RemoveFailed",
                    Description = "The file removal failed.",
                    Value = "7",
                },
                new()
                {
                    Name = "NotAllowed",
                    Description = "The file is rejected by the validations (size, count, type or a custom rule) and will not be uploaded.",
                    Value = "8",
                }
            ]
        }
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "Files",
            Type = "IReadOnlyList<BitFileInfo>",
            DefaultValue = "[]",
            Description = "A list of all of the selected files to upload.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "UploadStatus",
            Type = "BitFileUploadStatus",
            DefaultValue = "Pending",
            Description = "The current status of the file uploader.",
            LinkType = LinkType.Link,
            Href = "#upload-status-enum"
        },
        new()
        {
            Name = "InputId",
            Type = "string?",
            DefaultValue = "null",
            Description = "The id of the file input element.",
        },
        new()
        {
            Name = "IsRemoving",
            Type = "bool",
            DefaultValue = "false",
            Description = "Indicates that the file upload is in the middle of removing a file.",
        },
        new()
        {
            Name = "TotalSize",
            Type = "long",
            DefaultValue = "0",
            Description = "The total size in bytes of all the files of the batch, excluding the removed ones and the ones rejected by the validations.",
        },
        new()
        {
            Name = "TotalUploadedSize",
            Type = "long",
            DefaultValue = "0",
            Description = "The total uploaded size in bytes across all the files of the batch, excluding the removed ones and the ones rejected by the validations.",
        },
        new()
        {
            Name = "OverallUploadProgress",
            Type = "int",
            DefaultValue = "0",
            Description = "The overall upload progress of the batch as a percentage (0 to 100), combining the progress of all the files weighted by their size.",
        },
        new()
        {
            Name = "TotalUploadSpeed",
            Type = "double?",
            DefaultValue = "null",
            Description = "The combined speed in bytes per second of every file of the batch that is uploading right now, which is what the connection as a whole is carrying. It is null while nothing is on the wire.",
        },
        new()
        {
            Name = "OverallRemainingTime",
            Type = "TimeSpan?",
            DefaultValue = "null",
            Description = "The estimated time left before the whole batch is uploaded, derived from the TotalUploadSpeed and the bytes of the batch that are still to be sent. It is null whenever nothing is uploading and the speed is therefore unknown.",
        },
        new()
        {
            Name = "Upload",
            Type = "(BitFileInfo? fileInfo = null, string? uploadUrl = null) => Task",
            DefaultValue = "",
            Description = "Starts uploading a specific file, or all files when no file is specified, resuming a paused or chunked file from the last chunk that made it through and retrying a failed or canceled one with a fresh budget of automatic retries. A file whose request is already on the wire is left running rather than being started over.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "PauseUpload",
            Type = "(BitFileInfo? fileInfo = null) => Task",
            DefaultValue = "",
            Description = "Pauses the upload of a specific file, or all files when no file is specified, applying to the files that are on their way: an in-progress file aborts its in-flight request and keeps the bytes that made it, and a file waiting in the concurrency queue is taken out of it. Both can be resumed later through the Upload method. A file that was never asked to upload, and one that has already settled, are left as they are.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "CancelUpload",
            Type = "(BitFileInfo? fileInfo = null) => Task",
            DefaultValue = "",
            Description = "Cancels the upload of a specific file, or all files when no file is specified, settling every file that is still in play - running, queued, paused or merely selected - as canceled right away and aborting the in-flight request of a running one. A file that has already settled is left alone, and a canceled file can be started again later.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "RemoveFile",
            Type = "(BitFileInfo? fileInfo = null) => Task",
            DefaultValue = "",
            Description = "Removes a specific file, or all files when no file is specified, deleting the (partially) uploaded ones from the server through the RemoveUrl.",
            LinkType = LinkType.Link,
            Href = "#file-info"
        },
        new()
        {
            Name = "Browse",
            Type = "() => Task",
            DefaultValue = "",
            Description = "Opens a file selection dialog. A disabled or read-only file upload opens nothing.",
        },
        new()
        {
            Name = "Reset",
            Type = "() => Task",
            DefaultValue = "",
            Description = "Resets the file upload, clearing the file list and the upload state. The files of PreloadedFiles stay, since they belong to the record rather than to this selection - except the ones already deleted from the server, which nothing on this side brings back. A bound Value follows the list, without the EditForm being told: a reset marks no field modified.",
        }
    ];



    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-FileUpload-max-width",
            DefaultValue = "21.875rem",
            Description = "The widest the whole control grows.",
        },
        new()
        {
            Name = "--bit-FileUpload-gap",
            DefaultValue = "0.25rem",
            Description = "Room between the browse button, the description and the file list, and between the file items themselves.",
        },
        new()
        {
            Name = "--bit-FileUpload-label-color",
            DefaultValue = "Per Variant, from the primary role",
            Description = "Browse button text at rest: the role's on-color in the Fill variant, the role's main color in Outline and Text. The Color parameter wins over it. Shared by the variants: --bit-FileUpload-fill-label-color, --bit-FileUpload-outline-label-color and --bit-FileUpload-text-label-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-FileUpload-label-background",
            DefaultValue = "Per Variant, from the primary role",
            Description = "Browse button fill at rest: the role's main color in the Fill variant, transparent in Outline and Text. The Color parameter wins over it in Fill; the transparent fill of Outline and Text is its alone. Shared by the variants: --bit-FileUpload-fill-label-background, --bit-FileUpload-outline-label-background and --bit-FileUpload-text-label-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-FileUpload-label-border-color",
            DefaultValue = "Per Variant, from the primary role",
            Description = "Browse button rule at rest. In the Fill variant it follows the background unless it is set on its own. The Color parameter wins over it, except over the transparent rule of Text. Shared by the variants: --bit-FileUpload-fill-label-border-color, --bit-FileUpload-outline-label-border-color and --bit-FileUpload-text-label-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-FileUpload-label-hover-color",
            DefaultValue = "--bit-clr-pri-text",
            Description = "Browse button text while hovered or pressed (pointer devices only). The Color parameter wins over it. Shared by the variants: --bit-FileUpload-fill-label-hover-color, --bit-FileUpload-outline-label-hover-color and --bit-FileUpload-text-label-hover-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-FileUpload-label-hover-background",
            DefaultValue = "--bit-clr-pri-hover",
            Description = "Browse button fill on hover, and its rule too in the Fill variant. The Color parameter wins over it. Shared by the variants: --bit-FileUpload-fill-label-hover-background, --bit-FileUpload-outline-label-hover-background and --bit-FileUpload-text-label-hover-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-FileUpload-label-active-background",
            DefaultValue = "--bit-clr-pri-active",
            Description = "Browse button fill while pressed, and its rule too in the Fill variant. The Color parameter wins over it. Shared by the variants: --bit-FileUpload-fill-label-active-background, --bit-FileUpload-outline-label-active-background and --bit-FileUpload-text-label-active-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-FileUpload-fill-label-color",
            DefaultValue = "--bit-FileUpload-label-color",
            Description = "Browse button text at rest of a Fill file upload alone, read ahead of --bit-FileUpload-label-color so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-fill-label-background",
            DefaultValue = "--bit-FileUpload-label-background",
            Description = "Browse button fill at rest of a Fill file upload alone, read ahead of --bit-FileUpload-label-background so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-fill-label-border-color",
            DefaultValue = "--bit-FileUpload-label-border-color",
            Description = "Browse button rule at rest of a Fill file upload alone, read ahead of --bit-FileUpload-label-border-color so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-fill-label-hover-color",
            DefaultValue = "--bit-FileUpload-label-hover-color",
            Description = "Browse button text while hovered or pressed (pointer devices only) of a Fill file upload alone, read ahead of --bit-FileUpload-label-hover-color so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-fill-label-hover-background",
            DefaultValue = "--bit-FileUpload-label-hover-background",
            Description = "Browse button fill on hover, and its rule too of a Fill file upload alone, read ahead of --bit-FileUpload-label-hover-background so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-fill-label-active-background",
            DefaultValue = "--bit-FileUpload-label-active-background",
            Description = "Browse button fill while pressed, and its rule too of a Fill file upload alone, read ahead of --bit-FileUpload-label-active-background so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-outline-label-color",
            DefaultValue = "--bit-FileUpload-label-color",
            Description = "Browse button text at rest of an Outline file upload alone, read ahead of --bit-FileUpload-label-color so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-outline-label-background",
            DefaultValue = "--bit-FileUpload-label-background",
            Description = "Browse button fill at rest and while disabled of an Outline file upload alone, read ahead of --bit-FileUpload-label-background so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-FileUpload-outline-label-border-color",
            DefaultValue = "--bit-FileUpload-label-border-color",
            Description = "Browse button rule at rest of an Outline file upload alone, read ahead of --bit-FileUpload-label-border-color so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-outline-label-hover-color",
            DefaultValue = "--bit-FileUpload-label-hover-color",
            Description = "Browse button text while hovered or pressed (pointer devices only) of an Outline file upload alone, read ahead of --bit-FileUpload-label-hover-color so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-outline-label-hover-background",
            DefaultValue = "--bit-FileUpload-label-hover-background",
            Description = "Browse button fill on hover of an Outline file upload alone, read ahead of --bit-FileUpload-label-hover-background so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-outline-label-active-background",
            DefaultValue = "--bit-FileUpload-label-active-background",
            Description = "Browse button fill while pressed of an Outline file upload alone, read ahead of --bit-FileUpload-label-active-background so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-text-label-color",
            DefaultValue = "--bit-FileUpload-label-color",
            Description = "Browse button text at rest of a Text file upload alone, read ahead of --bit-FileUpload-label-color so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-text-label-background",
            DefaultValue = "--bit-FileUpload-label-background",
            Description = "Browse button fill at rest and while disabled of a Text file upload alone, read ahead of --bit-FileUpload-label-background so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-FileUpload-text-label-border-color",
            DefaultValue = "--bit-FileUpload-label-border-color",
            Description = "Browse button rule at rest and while disabled of a Text file upload alone, read ahead of --bit-FileUpload-label-border-color so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-FileUpload-text-label-hover-color",
            DefaultValue = "--bit-FileUpload-label-hover-color",
            Description = "Browse button text while hovered or pressed (pointer devices only) of a Text file upload alone, read ahead of --bit-FileUpload-label-hover-color so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-text-label-hover-background",
            DefaultValue = "--bit-FileUpload-label-hover-background",
            Description = "Browse button fill on hover of a Text file upload alone, read ahead of --bit-FileUpload-label-hover-background so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-text-label-active-background",
            DefaultValue = "--bit-FileUpload-label-active-background",
            Description = "Browse button fill while pressed of a Text file upload alone, read ahead of --bit-FileUpload-label-active-background so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-label-radius",
            DefaultValue = "--bit-shp-radius-button",
            Description = "Corner radius of the browse button.",
        },
        new()
        {
            Name = "--bit-FileUpload-label-min-height",
            DefaultValue = "--bit-siz-ctrl-md",
            Description = "Height floor of the browse button, which is what lines it up with the other controls of its size. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-label-padding",
            DefaultValue = "--bit-siz-ctrl-pad-y-md --bit-siz-ctrl-pad-x-md",
            Description = "Padding of the browse button. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-label-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "Text size of the browse button. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-label-font-weight",
            DefaultValue = "--bit-tpg-font-weight",
            Description = "Text weight of the browse button.",
        },
        new()
        {
            Name = "--bit-FileUpload-label-gap",
            DefaultValue = "0.375rem",
            Description = "Room between the browse button's icon and its text.",
        },
        new()
        {
            Name = "--bit-FileUpload-label-icon-size",
            DefaultValue = "--bit-siz-icon-md",
            Description = "Size of the browse button's icon (LabelIcon / LabelIconName). The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-area-min-height",
            DefaultValue = "8rem",
            Description = "Height floor of the ShowDropArea panel.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-area-padding",
            DefaultValue = "1.5rem",
            Description = "Padding of the ShowDropArea panel.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-area-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Text color of the ShowDropArea panel.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-area-background",
            DefaultValue = "--bit-clr-bg-sec",
            Description = "Surface of the ShowDropArea panel at rest.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-area-border-color",
            DefaultValue = "--bit-clr-brd-pri",
            Description = "Dashed rule of the ShowDropArea panel at rest; the Color role takes over on hover and during a drag.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-area-border-style",
            DefaultValue = "dashed",
            Description = "Style of the ShowDropArea panel's rule.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-area-radius",
            DefaultValue = "--bit-shp-radius-surface",
            Description = "Corner radius of the ShowDropArea panel.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-area-hover-border-color",
            DefaultValue = "--bit-clr-pri",
            Description = "Rule of the ShowDropArea panel on hover and while pressed. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-area-hover-background",
            DefaultValue = "--bit-clr-pri at 8% opacity",
            Description = "Surface of the ShowDropArea panel on hover and while files are dragged over it. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-area-icon-color",
            DefaultValue = "--bit-clr-pri",
            Description = "Color of the ShowDropArea panel's large icon. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-area-icon-size",
            DefaultValue = "2rem",
            Description = "Size of the ShowDropArea panel's large icon (--bit-FileUpload-label-icon-size wins when set).",
        },
        new()
        {
            Name = "--bit-FileUpload-focus-color",
            DefaultValue = "--bit-clr-pri-focus",
            Description = "Color of the keyboard focus ring, on the browse button and on every file action button. The Color parameter wins over it. While it is unset, the focus ring is the library's own --bit-shd-focus-ring, so replacing that token re-shapes it too.",
        },
        new()
        {
            Name = "--bit-FileUpload-description-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "Color of the hint under the browse button.",
        },
        new()
        {
            Name = "--bit-FileUpload-description-font-size",
            DefaultValue = "--bit-tpg-fs-xs",
            Description = "Text size of the hint under the browse button. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-item-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Text color of a file item.",
        },
        new()
        {
            Name = "--bit-FileUpload-item-background",
            DefaultValue = "transparent",
            Description = "Surface of a file item.",
        },
        new()
        {
            Name = "--bit-FileUpload-item-border-color",
            DefaultValue = "--bit-clr-brd-pri",
            Description = "Rule around a file item.",
        },
        new()
        {
            Name = "--bit-FileUpload-item-hover-border-color",
            DefaultValue = "--bit-clr-brd-pri-hover",
            Description = "Rule around a hovered file item (pointer devices only).",
        },
        new()
        {
            Name = "--bit-FileUpload-item-radius",
            DefaultValue = "--bit-shp-radius-surface",
            Description = "Corner radius of a file item.",
        },
        new()
        {
            Name = "--bit-FileUpload-item-padding",
            DefaultValue = "0.5rem 1rem",
            Description = "Padding around the name, size and progress of a file item.",
        },
        new()
        {
            Name = "--bit-FileUpload-item-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "Text size of a file item's name. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-item-font-weight",
            DefaultValue = "--bit-tpg-fw-light",
            Description = "Text weight of a file item's name.",
        },
        new()
        {
            Name = "--bit-FileUpload-item-meta-font-size",
            DefaultValue = "--bit-tpg-fs-xs",
            Description = "Text size of the size and percentage line under a file item's name. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-list-max-height",
            DefaultValue = "none",
            Description = "Tallest the file list grows before it scrolls, for a folder or a long batch.",
        },
        new()
        {
            Name = "--bit-FileUpload-success-color",
            DefaultValue = "--bit-clr-suc-fg",
            Description = "Status line of a completed file.",
        },
        new()
        {
            Name = "--bit-FileUpload-error-color",
            DefaultValue = "--bit-clr-err-fg",
            Description = "Status line of a failed or rejected file.",
        },
        new()
        {
            Name = "--bit-FileUpload-paused-color",
            DefaultValue = "--bit-clr-pri",
            Description = "Status line of a paused or canceled file. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-preloaded-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "Status line of a file that was already on the server when the list was built.",
        },
        new()
        {
            Name = "--bit-FileUpload-preview-size",
            DefaultValue = "2.5rem",
            Description = "Side of the image preview thumbnail. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-preview-radius",
            DefaultValue = "--bit-shp-radius-control",
            Description = "Corner radius of the image preview thumbnail.",
        },
        new()
        {
            Name = "--bit-FileUpload-preview-background",
            DefaultValue = "--bit-clr-bg-sec",
            Description = "Fill of the box that stands in for the thumbnail of a file that is not an image.",
        },
        new()
        {
            Name = "--bit-FileUpload-preview-icon-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "The file type glyph inside that box.",
        },
        new()
        {
            Name = "--bit-FileUpload-preview-icon-size",
            DefaultValue = "--bit-siz-icon-md",
            Description = "Size of that glyph. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-progress-color",
            DefaultValue = "--bit-clr-pri",
            Description = "Filled part of a file's progress bar. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-progress-track-color",
            DefaultValue = "--bit-clr-bg-sec",
            Description = "Unfilled part of a file's progress bar.",
        },
        new()
        {
            Name = "--bit-FileUpload-progress-height",
            DefaultValue = "--bit-siz-track-sm",
            Description = "Thickness of a file's progress bar.",
        },
        new()
        {
            Name = "--bit-FileUpload-progress-radius",
            DefaultValue = "--bit-shp-radius-progress",
            Description = "Corner radius of a file's progress bar and its track.",
        },
        new()
        {
            Name = "--bit-FileUpload-action-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Glyph of the upload, pause, cancel and remove buttons at rest.",
        },
        new()
        {
            Name = "--bit-FileUpload-action-hover-color",
            DefaultValue = "--bit-clr-pri",
            Description = "The same glyph while hovered (pointer devices only). The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-action-hover-background",
            DefaultValue = "--bit-clr-pri at 10% opacity",
            Description = "Tint behind a hovered action button. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-action-size",
            DefaultValue = "--bit-siz-ctrl-md",
            Description = "Width of an action button, which is also the width of the removal spinner's slot. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-action-icon-size",
            DefaultValue = "--bit-siz-icon-md",
            Description = "Size of an action button's glyph, and of the removal spinner. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-spinner-color",
            DefaultValue = "--bit-clr-pri",
            Description = "Arc of the spinner shown while a file is being removed from the server. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-color",
            DefaultValue = "--bit-clr-pri-text",
            Description = "Browse button text while files are dragged over the component. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-background",
            DefaultValue = "--bit-clr-pri-hover",
            Description = "Browse button fill in the same state. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-border-color",
            DefaultValue = "--bit-clr-pri-text (--bit-clr-pri on the ShowDropArea panel)",
            Description = "Browse button rule in the same state. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-border-style",
            DefaultValue = "dashed",
            Description = "Style of that rule, which is what makes the drop indicator read as a drop target.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-reject-color",
            DefaultValue = "--bit-clr-err-text",
            Description = "Browse button text while the dragged files are known to be turned away (a MIME type the rule refuses, or more files than MaxCount leaves room for).",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-reject-background",
            DefaultValue = "--bit-clr-err",
            Description = "Browse button fill in the same state.",
        },
        new()
        {
            Name = "--bit-FileUpload-drop-reject-border-color",
            DefaultValue = "--bit-clr-err-text",
            Description = "Browse button rule in the same state.",
        },
        new()
        {
            Name = "--bit-FileUpload-batch-action-color",
            DefaultValue = "--bit-clr-pri",
            Description = "Text of the Upload all, Cancel all and Clear buttons. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-batch-action-hover-background",
            DefaultValue = "--bit-clr-pri at 10% opacity",
            Description = "Tint behind a hovered batch action button. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-FileUpload-disabled-color",
            DefaultValue = "--bit-clr-fg-dis",
            Description = "Text color when Disabled is true.",
        },
        new()
        {
            Name = "--bit-FileUpload-disabled-background",
            DefaultValue = "--bit-clr-bg-dis",
            Description = "Fill of a disabled browse button in the Fill variant and of a disabled drop area. Shared by the variants: --bit-FileUpload-fill-disabled-background, --bit-FileUpload-outline-disabled-background and --bit-FileUpload-text-disabled-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-FileUpload-disabled-border-color",
            DefaultValue = "--bit-clr-brd-dis",
            Description = "Rule of a disabled browse button in the Fill and Outline variants. Shared by the variants: --bit-FileUpload-fill-disabled-border-color, --bit-FileUpload-outline-disabled-border-color and --bit-FileUpload-text-disabled-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-FileUpload-invalid-color",
            DefaultValue = "--bit-clr-err / --bit-clr-err-focus / --bit-clr-err-fg",
            Description = "Role color, and focus ring, of the browse button while the value is invalid, and the error message under it - the drop indicator, the progress bars and the hovered actions follow it as they follow the Color. The invalid state wins over an explicit Color for that time.",
        },
        new()
        {
            Name = "--bit-FileUpload-fill-disabled-background",
            DefaultValue = "--bit-FileUpload-disabled-background",
            Description = "Fill of a disabled browse button and of a disabled drop area of a Fill file upload alone, read ahead of --bit-FileUpload-disabled-background so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-FileUpload-fill-disabled-border-color",
            DefaultValue = "--bit-FileUpload-disabled-border-color",
            Description = "Rule of a disabled browse button and of a disabled drop area of a Fill file upload alone, read ahead of --bit-FileUpload-disabled-border-color so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-FileUpload-outline-disabled-background",
            DefaultValue = "--bit-FileUpload-disabled-background",
            Description = "Fill of a disabled drop area (the browse button keeps its transparent fill) of an Outline file upload alone, read ahead of --bit-FileUpload-disabled-background so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-FileUpload-outline-disabled-border-color",
            DefaultValue = "--bit-FileUpload-disabled-border-color",
            Description = "Rule of a disabled browse button and of a disabled drop area of an Outline file upload alone, read ahead of --bit-FileUpload-disabled-border-color so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-FileUpload-text-disabled-background",
            DefaultValue = "--bit-FileUpload-disabled-background",
            Description = "Fill of a disabled drop area (the browse button keeps its transparent fill) of a Text file upload alone, read ahead of --bit-FileUpload-disabled-background so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-FileUpload-text-disabled-border-color",
            DefaultValue = "--bit-FileUpload-disabled-border-color",
            Description = "Rule of a disabled drop area (the browse button keeps its transparent rule) of a Text file upload alone, read ahead of --bit-FileUpload-disabled-border-color so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
    ];



    [Inject] private IConfiguration _configuration { get; set; } = default!;

    private bool allowDrop = true;
    private bool allowPaste = true;
    private int tokenRequestCount;
    private BitVariant variant = BitVariant.Fill;
    private string onInvalidText = string.Empty;
    private string onUploadFailedText = string.Empty;
    private string onAllUploadsCompleteText = "No File";
    private string UploadUrl => _configuration.GetApiUrl("api/FileUpload/UploadNonChunkedFile");
    private string ChunkedUploadUrl => _configuration.GetApiUrl("api/FileUpload/UploadChunkedFile");
    private string NonExistingUploadUrl => _configuration.GetApiUrl("api/FileUpload/MissingUploadEndpoint");
    private string RemoveUrl => _configuration.GetApiUrl("api/FileUpload/RemoveFile");

    private BitFileUploadDemoFormModel validationModel = new();
    private string? validationResult;

    // the endpoints come from the injected configuration, so the cascaded parameters are built once the
    // injection has happened rather than in a field initializer - and once, so that the cascading value
    // keeps its identity across renders instead of re-rendering every uploader under it.
    private BitFileUploadParams[]? fileUploadParams;

    // The attachments the record being edited already has, exactly as a server would report them: an id the
    // remove endpoint knows each file by, a name, a size, and a thumbnail URL for the ones worth previewing.
    private IReadOnlyCollection<BitFileInfo>? attachments;
    private int attachmentsRevision;

    private void LoadAttachments()
    {
        attachmentsRevision++;

        // a new collection is what the component reads as a new record; handing the same one over again
        // would leave the list exactly as the user has since edited it.
        attachments =
        [
            new() { FileId = $"invoice-{attachmentsRevision}", Name = "invoice.pdf", Size = 82_140, ContentType = "application/pdf" },
            new()
            {
                FileId = $"logo-{attachmentsRevision}",
                Name = "logo.png",
                Size = 15_300,
                ContentType = "image/png",
                PreviewUrl = "_content/Bit.BlazorUI.Demo.Client.Core/images/bit-logo-blue.png"
            }
        ];
    }

    protected override void OnInitialized()
    {
        LoadAttachments();

        fileUploadParams =
        [
            new()
            {
                UploadUrl = UploadUrl,
                RemoveUrl = RemoveUrl,
                Multiple = true,
                ShowRemoveButton = true,
                MaxSize = 1024 * 1024 * 5,
                Variant = BitVariant.Outline,
                LabelIconName = "Upload",
                Description = "Up to 5 MB per file.",
            }
        ];

        base.OnInitialized();
    }

    private BitFileUpload bitFileUpload = default!;
    private BitFileUpload? speedFileUpload;
    private BitFileUpload? hiddenViewFileUpload;

    // OnFilesChange reports a single file when its status changes and the whole selection when files are picked,
    // so the summary is read back from the Files property instead of from the argument.
    private IEnumerable<BitFileInfo> HiddenViewFiles =>
        hiddenViewFileUpload?.Files.Where(f => f.Status != BitFileUploadStatus.Removed) ?? [];

    private IEnumerable<BitFileInfo> SpeedFiles =>
        speedFileUpload?.Files.Where(f => f.Status != BitFileUploadStatus.Removed) ?? [];

    private BitFileUpload bitFileUploadWithBrowseFile = default!;

    private bool FileUploadIsEmpty() => !bitFileUpload.Files.Any(f => f.Status != BitFileUploadStatus.Removed);

    private void HandleValidSubmit()
    {
        validationResult = $"Submitted {validationModel.Attachments}";
    }

    private void HandleInvalidSubmit()
    {
        validationResult = null;
    }

    private static string? ValidateEmptyFile(BitFileInfo file)
    {
        return file.Size == 0 ? "Empty files cannot be uploaded." : null;
    }

    // 1s, 2s, 4s, ... with a little jitter, so a batch that failed together does not come back together.
    private static TimeSpan? BackOff(BitFileInfo file, int attempt)
    {
        return TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)) + TimeSpan.FromMilliseconds(Random.Shared.Next(250));
    }

    private static string? ValidateImageDimensions(BitFileInfo file)
    {
        // an image the browser could not decode has no dimensions to judge, which is not the same
        // as failing the rule, so it is let through for the other validations to deal with.
        if (file.Width is null || file.Height is null) return null;

        if (file.Width < 200 || file.Height < 200) return "The image is smaller than 200x200 pixels.";

        if (file.Width > 4000 || file.Height > 4000) return "The image is larger than 4000x4000 pixels.";

        return null;
    }

    private Task<Dictionary<string, string>> GetFreshAuthHeaders()
    {
        // a provider is called once per request - per chunk in the chunked mode - which is what makes it
        // the right place for a token that would have gone stale by the time a long upload reaches its end.
        tokenRequestCount++;

        return Task.FromResult(new Dictionary<string, string> { { "Authorization", $"Bearer token-{tokenRequestCount}" } });
    }

    private static string? AnnounceUploads(IReadOnlyList<BitFileInfo> files)
    {
        var completed = files.Count(f => f.Status == BitFileUploadStatus.Completed);

        return $"{files.Count} attachment(s), {completed} uploaded so far.";
    }

    private async Task HandleUploadOnClick()
    {
        await bitFileUpload.Upload();
    }

    private static int GetFileUploadPercent(BitFileInfo file)
    {
        // an empty file has no byte whose progress could be measured, so it is either done or not started.
        if (file.Size == 0) return file.Status is BitFileUploadStatus.Completed ? 100 : 0;

        if (file.TotalUploadedSize >= file.Size) return 100;

        // the progress events count the bytes of the whole request body, multipart overhead included,
        // so the raw ratio can slightly overshoot and has to be capped.
        return Math.Min(100, (int)((file.TotalUploadedSize + file.LastChunkUploadedSize) / (float)file.Size * 100));
    }

    private static string GetFileUploadSize(BitFileInfo file)
    {
        long totalSize = file.Size / 1024;
        long uploadSize;
        if (file.TotalUploadedSize >= file.Size)
        {
            uploadSize = totalSize;
        }
        else
        {
            uploadSize = (file.TotalUploadedSize + file.LastChunkUploadedSize) / 1024;
        }

        return $"{uploadSize}KB / {totalSize}KB";
    }

    private string GetUploadMessageStr(BitFileInfo file) => file.Status switch
    {
        BitFileUploadStatus.Completed => bitFileUpload.SuccessfulUploadMessage,
        BitFileUploadStatus.Failed => bitFileUpload.FailedUploadMessage,
        BitFileUploadStatus.Canceled => bitFileUpload.CanceledUploadMessage,
        BitFileUploadStatus.RemoveFailed => bitFileUpload.FailedRemoveMessage,
        BitFileUploadStatus.NotAllowed => file.Message ?? bitFileUpload.NotAllowedExtensionErrorMessage,
        _ => string.Empty,
    };

    private async Task HandleBrowseFileOnClick()
    {
        await bitFileUploadWithBrowseFile.Browse();
    }



    // The server half of the samples. The component only sends the files; an endpoint has to store them, so
    // every example carries the ASP.NET Core controller it talks to, cut down to the endpoints its own markup
    // calls. The pieces below are put together per example: a header, the endpoints, and the shared footer.
    private const string serverControllerHeader = @"
using Microsoft.AspNetCore.Mvc;

// registered with builder.Services.AddControllers() and app.MapControllers() in Program.cs.
[ApiController]
public class FileUploadController(IWebHostEnvironment env) : ControllerBase
{";

    private const string serverControllerCorsHeader = @"
using Microsoft.AspNetCore.Mvc;

// registered with builder.Services.AddControllers() and app.MapControllers() in Program.cs.
// WithCredentials only matters when these endpoints live on another origin than the app: the CORS policy
// then has to name that origin (WithOrigins) and AllowCredentials(), since a wildcard origin is refused
// for a request that carries credentials.
[ApiController]
public class FileUploadController(IWebHostEnvironment env) : ControllerBase
{";

    private const string serverUploadEndpoint = @"
    // one request per file: its content in the ""file"" form field (see UploadFormFieldName) and the id
    // the component gave it in the BIT_FILE_ID header.
    [HttpPost(""/Upload"")]
    [RequestSizeLimit(100 * 1024 * 1024)] // Kestrel refuses a body over 30 MB unless told otherwise
    public async Task<IActionResult> Upload(IFormFile file,
                                            [FromHeader(Name = ""BIT_FILE_ID"")] string fileId,
                                            CancellationToken cancellationToken)
    {
        await using var target = System.IO.File.Create(GetFilePath(fileId, file.FileName));
        await file.CopyToAsync(target, cancellationToken);

        return Ok();
    }
";

    private const string serverChunkedUploadEndpoint = @"
    // one request per chunk, each saying where it belongs: BIT_CHUNK_FROM is its first byte (the same
    // range is also in the standard Content-Range header). Writing it there rather than appending it is
    // what keeps a chunk sent again by a retry or a resume from being stored twice.
    [HttpPost(""/ChunkedUpload"")]
    [RequestSizeLimit(11 * 1024 * 1024)] // AutoChunkSize never picks a chunk over 10 MB
    public async Task<IActionResult> ChunkedUpload(IFormFile file,
                                                   [FromHeader(Name = ""BIT_FILE_ID"")] string fileId,
                                                   [FromHeader(Name = ""BIT_CHUNK_FROM"")] long chunkFrom,
                                                   CancellationToken cancellationToken)
    {
        // the first chunk starts the file over, dropping whatever an earlier attempt left behind.
        var mode = chunkFrom == 0 ? FileMode.Create : FileMode.OpenOrCreate;

        await using var target = new FileStream(GetFilePath(fileId, file.FileName), mode, FileAccess.Write);
        target.Seek(chunkFrom, SeekOrigin.Begin);
        await file.CopyToAsync(target, cancellationToken);

        return Ok();
    }
";

    private const string serverRemoveEndpoint = @"
    // the name comes in the query string, the id in the BIT_FILE_ID header. A delete is idempotent: a file
    // that is not there is already in the state asked for, and a 404 would show up as a failed removal.
    [HttpDelete(""/Remove"")]
    public IActionResult Remove([FromQuery] string fileName,
                                [FromHeader(Name = ""BIT_FILE_ID"")] string fileId)
    {
        System.IO.File.Delete(GetFilePath(fileId, fileName));

        return Ok();
    }
";

    private const string serverControllerFooter = @"
    // a file is stored under its id and its name, since those two are all a remove request carries - and
    // the id keeps two files of the same name apart. Both come from the client, so only their file-name
    // part is ever used, never a path of their own.
    private string GetFilePath(string fileId, string fileName)
    {
        var folder = Path.Combine(env.ContentRootPath, ""Uploads"");
        Directory.CreateDirectory(folder);

        return Path.Combine(folder, $""{Path.GetFileName(fileId)}-{Path.GetFileName(fileName)}"");
    }
}";

    private const string serverControllerName = "FileUploadController.cs";

    // One DemoCodeFile per controller rather than one per example that shows it, so the examples
    // calling the same endpoints share the same reference.
    private static readonly DemoCodeFile uploadServerFile =
        new(serverControllerName, serverControllerHeader + serverUploadEndpoint + serverControllerFooter);
    private static readonly DemoCodeFile uploadRemoveServerFile =
        new(serverControllerName, serverControllerHeader + serverUploadEndpoint + serverRemoveEndpoint + serverControllerFooter);
    private static readonly DemoCodeFile chunkedServerFile =
        new(serverControllerName, serverControllerHeader + serverChunkedUploadEndpoint + serverControllerFooter);
    private static readonly DemoCodeFile uploadChunkedRemoveServerFile =
        new(serverControllerName, serverControllerHeader + serverUploadEndpoint + serverChunkedUploadEndpoint + serverRemoveEndpoint + serverControllerFooter);



    private readonly string example1RazorCode = @"
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" />";
    private readonly string example1CsharpCode = @"
private string UploadUrl = ""/Upload"";";
    private readonly DemoCodeFile[] example1CodeFiles = [uploadServerFile];

    private readonly string example2RazorCode = @"
<BitFileUpload Label=""Upload a document"" UploadUrl=""@UploadUrl"" LabelIconName=""Upload""
               Accept="".pdf,.docx"" MaxSize=""1024 * 1024 * 5""
               Description=""PDF or DOCX, up to 5 MB."" />

<BitFileUpload Label=""Browse for an image"" UploadUrl=""@UploadUrl"" LabelIconName=""ChevronRight""
               LabelIconPlacement=""BitPlacement.End"" Accept=""image/*"" MaxSize=""1024 * 1024 * 2"">
    <DescriptionTemplate>
        <i class=""bit-icon bit-icon--Info"" />
        <span>Images only. Up to <b>2 MB</b>.</span>
    </DescriptionTemplate>
</BitFileUpload>";
    private readonly string example2CsharpCode = @"
private string UploadUrl = ""/Upload"";";
    private readonly DemoCodeFile[] example2CodeFiles = [uploadServerFile];

    private readonly string example3RazorCode = @"
<BitFileUpload Label=""Drag and drop files here, or click to browse"" UploadUrl=""@UploadUrl"" ShowDropArea Multiple
               Description=""Any file type, up to 10 MB each."" MaxSize=""1024 * 1024 * 10"" />


<BitCheckbox @bind-Value=""allowDrop"" Label=""AllowDrop"" />
<BitCheckbox @bind-Value=""allowPaste"" Label=""AllowPaste"" />

<BitFileUpload Label=""Select, drop or paste files"" UploadUrl=""@UploadUrl"" AllowDrop=""allowDrop"" AllowPaste=""allowPaste"" />


<div id=""fileupload-drop-zone"" class=""drop-zone"">
    <div>Drop files anywhere in this card</div>
    <BitFileUpload Label=""...or browse for them"" UploadUrl=""@UploadUrl"" Multiple
                   DropZoneSelector=""#fileupload-drop-zone""
                   Classes=""@(new() { Dragging = ""drop-zone-dragging"" })"" />
</div>";
    private readonly string example3CsharpCode = @"
private bool allowDrop = true;
private bool allowPaste = true;
private string UploadUrl = ""/Upload"";";
    private const string example3ScssCode = @"
// every drop zone carries Classes.Dragging while files are dragged over any of them,
// which is the hook the card highlights itself with.
.drop-zone {
    gap: 1rem;
    display: flex;
    padding: 1.5rem;
    border-radius: 0.5rem;
    flex-flow: column nowrap;
    align-items: flex-start;
    border: 2px dashed var(--bit-clr-brd-pri);
    transition: border-color 0.2s, background-color 0.2s;

    &.drop-zone-dragging {
        border-color: var(--bit-clr-pri);
        background-color: var(--bit-clr-bg-sec);
    }
}";
    private readonly DemoCodeFile[] example3CodeFiles =
    [
        new("BitFileUploadDemo.razor.scss", example3ScssCode),
        uploadServerFile,
    ];

    private readonly string example4RazorCode = @"
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl""
               ShowRemoveButton RemoveUrl=""@RemoveUrl"" />";
    private readonly string example4CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";";
    private readonly DemoCodeFile[] example4CodeFiles = [uploadRemoveServerFile];

    private readonly string example5RazorCode = @"
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Multiple AutoUpload />

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Multiple Append
               AllowDuplicates=""false"" ShowRemoveButton RemoveUrl=""@RemoveUrl"" />

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" AutoReset />";
    private readonly string example5CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";";
    private readonly DemoCodeFile[] example5CodeFiles = [uploadRemoveServerFile];

    private readonly string example6RazorCode = @"
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" MaxSize=""1024 * 1024 * 1""
               MaxSizeErrorMessage=""The file is too big! Please select a file smaller than 1 MB.""
               Description=""Up to 1 MB per file."" />

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Multiple Append
               MaxCount=""3"" MaxTotalSize=""1024 * 1024 * 2"" ShowRemoveButton RemoveUrl=""@RemoveUrl""
               Description=""Up to 3 files, 2 MB in total."" />

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Multiple FileValidator=""@ValidateEmptyFile""
               Description=""Empty (zero-byte) files are turned away."" />


<BitFileUpload Label=""Drop images or PDFs here"" UploadUrl=""@UploadUrl"" ShowDropArea Multiple MaxCount=""3""
               AllowedExtensions=""@([""image/*"", ""application/pdf""])""
               Description=""Up to 3 images or PDFs - drag anything else over to see it refused."" />

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl""
               AllowedExtensions=""@(["".gif"", "".jpg"", "".mp4""])"" Description=""GIF, JPG or MP4."" />

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Accept="".png,.jpg""
               Description=""Accept only: the dialog filters, a dropped file of any type is still taken."" />";
    private readonly string example6CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";

private static string? ValidateEmptyFile(BitFileInfo file)
{
    return file.Size == 0 ? ""Empty files cannot be uploaded."" : null;
}";
    private readonly DemoCodeFile[] example6CodeFiles = [uploadRemoveServerFile];

    private readonly string example7RazorCode = @"
<BitFileUpload Label=""Select or drag and drop a folder"" UploadUrl=""@UploadUrl"" Directory Multiple
               MaxCount=""20"" Description=""Up to 20 files out of the chosen folder."" />

<BitFileUpload Label=""Take a photo"" UploadUrl=""@UploadUrl"" Accept=""image/*"" Capture=""environment"" AutoUpload
               Description=""Opens the rear camera on a mobile device."" />

<BitFileUpload Label=""Record a video"" UploadUrl=""@UploadUrl"" Accept=""video/*"" Capture=""user""
               Description=""Opens the front camera on a mobile device."" />";
    private readonly string example7CsharpCode = @"
private string UploadUrl = ""/Upload"";";
    private readonly DemoCodeFile[] example7CodeFiles = [uploadServerFile];

    private readonly string example8RazorCode = @"
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Multiple ShowPreview
               ShowRemoveButton RemoveUrl=""@RemoveUrl"" />

<BitFileUpload Label=""Select or drag and drop images"" UploadUrl=""@UploadUrl"" Multiple ShowPreview
               Accept=""image/*"" ReadImageDimensions FileValidator=""@ValidateImageDimensions""
               ShowRemoveButton RemoveUrl=""@RemoveUrl""
               Description=""Images between 200x200 and 4000x4000 pixels."" />";
    private readonly string example8CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";

private static string? ValidateImageDimensions(BitFileInfo file)
{
    // an image the browser could not decode has no dimensions to judge, which is not the same
    // as failing the rule, so it is let through for the other validations to deal with.
    if (file.Width is null || file.Height is null) return null;

    if (file.Width < 200 || file.Height < 200) return ""The image is smaller than 200x200 pixels."";

    if (file.Width > 4000 || file.Height > 4000) return ""The image is larger than 4000x4000 pixels."";

    return null;
}";
    private readonly DemoCodeFile[] example8CodeFiles = [uploadRemoveServerFile];

    private readonly string example9RazorCode = @"
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Multiple MaxSize=""1024 * 1024 * 1""
               OnAllUploadsComplete=""@(() => onAllUploadsCompleteText = ""All files are uploaded"")""
               OnInvalid=""@(files => onInvalidText = $""{files.Length} file(s) rejected: {string.Join("", "", files.Select(f => f.Name))}"")""
               OnUploadFailed=""@(info => onUploadFailedText = $""{info.Name} failed with status {info.ResponseStatus}"")""
               OnUploading=""@(info => info.HttpHeaders = new Dictionary<string, string> { {""key1"", ""value1""} })"" />

<div>@onAllUploadsCompleteText</div>
<div>@onInvalidText</div>
<div>@onUploadFailedText</div>";
    private readonly string example9CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string onInvalidText = string.Empty;
private string onUploadFailedText = string.Empty;
private string onAllUploadsCompleteText = ""No File"";";
    private const string example9UploadEndpoint = @"
    // key1 is the header OnUploading set on this one file. Whatever the endpoint answers becomes the
    // Message of the file, and its status code the ResponseStatus that OnUploadFailed reports.
    [HttpPost(""/Upload"")]
    [RequestSizeLimit(100 * 1024 * 1024)] // Kestrel refuses a body over 30 MB unless told otherwise
    public async Task<IActionResult> Upload(IFormFile file,
                                            [FromHeader(Name = ""BIT_FILE_ID"")] string fileId,
                                            [FromHeader(Name = ""key1"")] string? key1,
                                            CancellationToken cancellationToken)
    {
        if (key1 is null) return BadRequest(""The key1 header is missing."");

        await using var target = System.IO.File.Create(GetFilePath(fileId, file.FileName));
        await file.CopyToAsync(target, cancellationToken);

        return Ok($""{file.FileName} stored with key1 = {key1}."");
    }
";
    private readonly DemoCodeFile[] example9CodeFiles =
    [
        new(serverControllerName, serverControllerHeader + example9UploadEndpoint + serverControllerFooter),
    ];

    private readonly string example10RazorCode = @"
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@ChunkedUploadUrl"" ChunkedUpload />

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@ChunkedUploadUrl"" ChunkedUpload AutoChunkSize />";
    private readonly string example10CsharpCode = @"
private string ChunkedUploadUrl = ""/ChunkedUpload"";";
    private readonly DemoCodeFile[] example10CodeFiles = [chunkedServerFile];

    private readonly string example11RazorCode = @"
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" RemoveUrl=""@RemoveUrl"" ShowRemoveButton
               UploadRequestQueryStrings=""@(new Dictionary<string, string>{ {""qs1"", ""qsValue1"" } })""
               UploadRequestHttpHeaders=""@(new Dictionary<string, string>{ {""header1"", ""value1"" } })""
               UploadRequestFormFields=""@(new Dictionary<string, string>{ {""folder"", ""invoices"" } })""
               RemoveRequestQueryStrings=""@(new Dictionary<string, string>{ {""qs2"", ""qsValue2"" } })""
               RemoveRequestHttpHeaders=""@(new Dictionary<string, string>{ {""header2"", ""value2"" } })"" />

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@ChunkedUploadUrl"" Multiple ChunkedUpload
               UploadRequestHttpHeadersProvider=""@GetFreshAuthHeaders""
               OnFilesChange=""@(_ => StateHasChanged())"" OnProgress=""@(_ => StateHasChanged())"" />

<div>Requests so far: @tokenRequestCount</div>

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" RemoveUrl=""@RemoveUrl""
               UploadRequestHttpMethod=""POST""
               UploadFormFieldName=""file""
               RemoveRequestHttpMethod=""DELETE""
               ShowRemoveButton
               WithCredentials
               UploadTimeout=""TimeSpan.FromMinutes(10)"" />";
    private readonly string example11CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";
private string ChunkedUploadUrl = ""/ChunkedUpload"";
private int tokenRequestCount;

private Task<Dictionary<string, string>> GetFreshAuthHeaders()
{
    // a provider is called once per request - per chunk in the chunked mode - which is what makes it
    // the right place for a token that would have gone stale by the time a long upload reaches its end.
    tokenRequestCount++;

    return Task.FromResult(new Dictionary<string, string> { { ""Authorization"", $""Bearer token-{tokenRequestCount}"" } });
}";
    private const string example11Endpoints = @"
    // the extras of the upload request arrive like those of any other request: qs1 in the query string
    // (UploadRequestQueryStrings), header1 as a header (UploadRequestHttpHeaders), and folder as a form
    // field beside the file (UploadRequestFormFields).
    [HttpPost(""/Upload"")]
    [RequestSizeLimit(100 * 1024 * 1024)] // Kestrel refuses a body over 30 MB unless told otherwise
    public async Task<IActionResult> Upload(IFormFile file,
                                            [FromHeader(Name = ""BIT_FILE_ID"")] string fileId,
                                            [FromQuery] string? qs1,
                                            [FromHeader(Name = ""header1"")] string? header1,
                                            [FromForm] string? folder,
                                            CancellationToken cancellationToken)
    {
        await using var target = System.IO.File.Create(GetFilePath(fileId, file.FileName));
        await file.CopyToAsync(target, cancellationToken);

        return Ok($""qs1 = {qs1}, header1 = {header1}, folder = {folder}"");
    }

    // UploadRequestHttpHeadersProvider runs before every chunk, so each one arrives with a fresh token.
    // In a real app the authentication middleware validates it and the action carries [Authorize].
    [HttpPost(""/ChunkedUpload"")]
    [RequestSizeLimit(11 * 1024 * 1024)] // AutoChunkSize never picks a chunk over 10 MB
    public async Task<IActionResult> ChunkedUpload(IFormFile file,
                                                   [FromHeader(Name = ""BIT_FILE_ID"")] string fileId,
                                                   [FromHeader(Name = ""BIT_CHUNK_FROM"")] long chunkFrom,
                                                   [FromHeader(Name = ""Authorization"")] string? authorization,
                                                   CancellationToken cancellationToken)
    {
        if (authorization?.StartsWith(""Bearer "") is not true) return Unauthorized();

        // the first chunk starts the file over, dropping whatever an earlier attempt left behind.
        var mode = chunkFrom == 0 ? FileMode.Create : FileMode.OpenOrCreate;

        await using var target = new FileStream(GetFilePath(fileId, file.FileName), mode, FileAccess.Write);
        target.Seek(chunkFrom, SeekOrigin.Begin);
        await file.CopyToAsync(target, cancellationToken);

        return Ok();
    }

    // qs2 (RemoveRequestQueryStrings) comes beside the fileName the component adds itself, and header2
    // (RemoveRequestHttpHeaders) beside BIT_FILE_ID.
    [HttpDelete(""/Remove"")]
    public IActionResult Remove([FromQuery] string fileName,
                                [FromHeader(Name = ""BIT_FILE_ID"")] string fileId,
                                [FromQuery] string? qs2,
                                [FromHeader(Name = ""header2"")] string? header2)
    {
        System.IO.File.Delete(GetFilePath(fileId, fileName));

        return Ok();
    }
";
    private readonly DemoCodeFile[] example11CodeFiles =
    [
        new(serverControllerName, serverControllerCorsHeader + example11Endpoints + serverControllerFooter),
    ];

    private readonly string example12RazorCode = @"
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@NonExistingUploadUrl""
               AutoRetries=""2"" AutoRetryDelay=""TimeSpan.FromSeconds(1)""
               RetryButtonTitle=""Try again"" />

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@NonExistingUploadUrl""
               AutoRetries=""3""
               ShouldAutoRetry=""@((file, status) => true)""
               AutoRetryDelayProvider=""@BackOff""
               RetryButtonTitle=""Try again"" />";
    private readonly string example12CsharpCode = @"
// an endpoint the server does not map, so every upload fails with a 404.
private string NonExistingUploadUrl = ""/MissingUploadEndpoint"";

// 1s, 2s, 4s, ... with a little jitter, so a batch that failed together does not come back together.
private static TimeSpan? BackOff(BitFileInfo file, int attempt)
{
    return TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)) + TimeSpan.FromMilliseconds(Random.Shared.Next(250));
}";

    private readonly string example13RazorCode = @"
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Multiple ConcurrentUploads=""2"" />

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Multiple AutoUpload
               ConcurrentUploads=""1"" QueuedUploadMessage=""In the queue…"" />";
    private readonly string example13CsharpCode = @"
private string UploadUrl = ""/Upload"";";
    private readonly DemoCodeFile[] example13CodeFiles = [uploadServerFile];

    private readonly string example14RazorCode = @"
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Multiple Append
               ShowBatchActions ShowRemoveButton RemoveUrl=""@RemoveUrl"" />

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@ChunkedUploadUrl"" Multiple ChunkedUpload
               ConcurrentUploads=""1"" ShowBatchActions
               UploadAllText=""Send everything"" CancelAllText=""Stop everything"" ClearText=""Start over"" />";
    private readonly string example14CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";
private string ChunkedUploadUrl = ""/ChunkedUpload"";";
    private readonly DemoCodeFile[] example14CodeFiles = [uploadChunkedRemoveServerFile];

    private readonly string example15RazorCode = @"
<BitFileUpload @ref=""speedFileUpload"" Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Multiple
               OnFilesChange=""@(_ => StateHasChanged())"" OnProgress=""@(_ => StateHasChanged())"" />

<BitProgress Percent=""@(speedFileUpload?.OverallUploadProgress ?? 0)"" ShowPercentNumber AriaLabel=""Overall upload progress"" />

@foreach (var file in SpeedFiles)
{
    <div>
        @file.Name -
        @(file.UploadSpeed is null ? ""-"" : $""{file.UploadSpeed / 1024:N0} KB/s"")
        (@(file.RemainingTime is null ? ""-"" : $""{file.RemainingTime:mm\\:ss} left""))
    </div>
}

<div>
    <b>
        Batch: @(speedFileUpload?.TotalUploadSpeed is null ? ""idle"" : $""{speedFileUpload.TotalUploadSpeed / 1024:N0} KB/s"")
        (@(speedFileUpload?.OverallRemainingTime is null ? ""-"" : $""{speedFileUpload.OverallRemainingTime:mm\\:ss} left""))
    </b>
</div>


<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Multiple
               FileSizeFormatter=""@(size => $""{size:N0} bytes"")"" />

<BitFileUpload @ref=""hiddenViewFileUpload"" Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl""
               Multiple AutoUpload HideFileView
               OnFilesChange=""@(_ => StateHasChanged())"" OnProgress=""@(_ => StateHasChanged())"" />

@if (HiddenViewFiles.Any())
{
    <ul>
        @foreach (var file in HiddenViewFiles)
        {
            <li>@file.Name - @file.Status</li>
        }
    </ul>
}
else
{
    <div>No file selected yet.</div>
}";
    private readonly string example15CsharpCode = @"
private string UploadUrl = ""/Upload"";
private BitFileUpload? speedFileUpload;
private BitFileUpload? hiddenViewFileUpload;

private IEnumerable<BitFileInfo> SpeedFiles =>
    speedFileUpload?.Files.Where(f => f.Status != BitFileUploadStatus.Removed) ?? [];

// OnFilesChange reports a single file when its status changes and the whole selection when files are picked,
// so the summary is read back from the Files property instead of from the argument.
private IEnumerable<BitFileInfo> HiddenViewFiles =>
    hiddenViewFileUpload?.Files.Where(f => f.Status != BitFileUploadStatus.Removed) ?? [];";
    private readonly DemoCodeFile[] example15CodeFiles = [uploadServerFile];

    private readonly string example16RazorCode = @"
<style>
    .browse-file {
        border: 1px solid #D2D2D7;
        border-radius: 2px;
        padding: 24px;
        width: 420px;
        max-width: 100%;
        height: 200px;
        display: flex;
        flex-direction: column;
        justify-content: center;
        align-items: center;
        gap: 50px;
        cursor: pointer;
        color: inherit;
        font: inherit;
        background-color: transparent;
    }

    .browse-file-header {
        display: flex;
        flex-direction: column;
        justify-content: center;
        align-items: center;
        font-size: 16px;
    }

    .browse-file-header i {
        font-size: 24px;
        font-weight: 700;
        color: #0067BD;
    }

    .browse-file-header strong {
        color: #0067BD;
    }

    .browse-file-footer {
        display: flex;
        flex-direction: column;
        justify-content: center;
        align-items: center;
        font-size: 12px;
        color: #6A6A6F;
    }

    .custom-drop-zone .browse-file {
        border-style: dashed;
        border-color: #0067BD;
        background-color: #eaf4fd;
    }

    .file-list {
        border: 1px solid #D2D2D7;
        border-radius: 2px;
        padding: 24px;
        width: 420px;
        max-width: 100%;
        height: 200px;
        display: flex;
        flex-direction: column;
        justify-content: space-between;
    }

    .file-info {
        display: flex;
        justify-content: space-between;
    }

    .file-info-name {
        overflow: hidden;
        margin-right: 10px;
    }

    .file-info-title {
        color: #5A5A5F;
        line-height: 22px;
        display: flex;
        justify-content: space-between;
    }

    .file-info-subtitle {
        color: #909096;
    }

    .file-info-ico {
        border: 1px solid #F3F3F8;
        border-radius: 2px;
        background-color: #F3F3F8;
        width: 80px;
        height: 80px;
        display: flex;
        justify-content: center;
        align-items: center;
    }

    .file-info-ico i {
        font-size: 24px;
    }

    .file-info-data {
        width: 275px;
    }

    .file-info-btns {
        display: flex;
        justify-content: space-between;
        gap: 8px;
    }

    .file-info-btns button {
        border: 0;
        padding: 0;
        display: flex;
        cursor: pointer;
        background-color: transparent;
    }

    .file-info-btns i {
        display: block;
        cursor: pointer;
    }

    .file-info-btns .upload-ico {
        color: #0067BD;
    }

    .file-info-btns .remove-ico {
        color: #F9423A;
    }

    .file-info-progressbar-container {
        width: 100%;
        overflow: hidden;
        height: 2px;
        margin-top: 24px;
        background-color: #D9D9D9;
    }

    .file-info-progressbar {
        height: 2px;
        transition: width 0.15s linear 0s;
        background-color: #0067BD;
    }

    .file-info-s-msg {
        margin-top: 12px;
        color: #5EB227;
    }

    .file-info-e-msg {
        margin-top: 12px;
        color: #F9423A;
    }

    .file-list-footer {
        font-size: 12px;
        color: #6A6A6F;
    }
</style>


<BitFileUpload @ref=""bitFileUpload"" UploadUrl=""@UploadUrl"" RemoveUrl=""@RemoveUrl""
               Classes=""@(new() { Dragging = ""custom-drop-zone"" })"">
    <LabelTemplate>
        @if (FileUploadIsEmpty())
        {
            <button type=""button"" class=""browse-file"" @onclick=""() => bitFileUpload.Browse()"">
                <div class=""browse-file-header"">
                    <i class=""bit-icon bit-icon--CloudUpload"" />
                    <div>
                        Drag and drop or
                    </div>
                    <div>
                        <strong>
                            Browse file
                        </strong>
                    </div>
                </div>

                <div class=""browse-file-footer"">
                    <div>
                        Max file size: 2 MB
                    </div>
                    <div>
                        Supported file types: jpg, jpeg, png, bmp
                    </div>
                </div>
            </button>
        }
    </LabelTemplate>
    <FileViewTemplate Context=""file"">
        <div class=""file-list"">
            <div class=""file-info"">
                <div class=""file-info-ico"">
                    <i class=""bit-icon bit-icon--FileImage"" />
                </div>
                <div class=""file-info-data"">
                    <div class=""file-info-title"">
                        <div class=""file-info-name"">@file.Name</div>
                        <div class=""file-info-btns"">
                            <button type=""button"" aria-label=""@($""Upload {file.Name}"")"" @onclick=""() => bitFileUpload.Upload(file)"">
                                <i class=""bit-icon bit-icon--CloudUpload upload-ico"" />
                            </button>
                            <button type=""button"" aria-label=""@($""Remove {file.Name}"")"" @onclick=""() => bitFileUpload.RemoveFile(file)"">
                                <i class=""bit-icon bit-icon--ChromeClose remove-ico"" />
                            </button>
                        </div>
                    </div>
                    @if (file.Status is BitFileUploadStatus.InProgress or BitFileUploadStatus.Pending)
                    {
                        var fileUploadPercent = GetFileUploadPercent(file);
                        <div class=""file-info-subtitle"">@GetFileUploadSize(file) - @fileUploadPercent%</div>
                        <div class=""file-info-progressbar-container"">
                            <div class=""file-info-progressbar"" role=""progressbar"" style=""width:@fileUploadPercent%;"" aria-label=""@file.Name"" aria-valuemin=""0"" aria-valuemax=""100"" aria-valuenow=""@fileUploadPercent""></div>
                        </div>
                    }
                    else
                    {
                        <div class=""@(file.Status == BitFileUploadStatus.Completed ? ""file-info-s-msg"" : ""file-info-e-msg"")"">@GetUploadMessageStr(file)</div>
                    }
                </div>
            </div>

            <div class=""file-list-footer"">
                <div>
                    Max file size: 2 MB
                </div>
                <div>
                    Supported file types: jpg, jpeg, png, bmp
                </div>
            </div>
        </div>
    </FileViewTemplate>
</BitFileUpload>

<BitButton OnClick=""HandleUploadOnClick"">Upload</BitButton>";
    private readonly string example16CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";

private BitFileUpload bitFileUpload = default!;

private bool FileUploadIsEmpty() => !bitFileUpload.Files.Any(f => f.Status != BitFileUploadStatus.Removed);

private async Task HandleUploadOnClick()
{
    await bitFileUpload.Upload();
}

private static int GetFileUploadPercent(BitFileInfo file)
{
    // an empty file has no byte whose progress could be measured, so it is either done or not started.
    if (file.Size == 0) return file.Status is BitFileUploadStatus.Completed ? 100 : 0;

    if (file.TotalUploadedSize >= file.Size) return 100;

    // the progress events count the bytes of the whole request body, multipart overhead included,
    // so the raw ratio can slightly overshoot and has to be capped.
    return Math.Min(100, (int)((file.TotalUploadedSize + file.LastChunkUploadedSize) / (float)file.Size * 100));
}

private static string GetFileUploadSize(BitFileInfo file)
{
    long totalSize = file.Size / 1024;
    long uploadSize;
    if (file.TotalUploadedSize >= file.Size)
    {
        uploadSize = totalSize;
    }
    else
    {
        uploadSize = (file.TotalUploadedSize + file.LastChunkUploadedSize) / 1024;
    }

    return $""{uploadSize}KB / {totalSize}KB"";
}

private string GetUploadMessageStr(BitFileInfo file) => file.Status switch
{
    BitFileUploadStatus.Completed => bitFileUpload.SuccessfulUploadMessage,
    BitFileUploadStatus.Failed => bitFileUpload.FailedUploadMessage,
    BitFileUploadStatus.Canceled => bitFileUpload.CanceledUploadMessage,
    BitFileUploadStatus.RemoveFailed => bitFileUpload.FailedRemoveMessage,
    BitFileUploadStatus.NotAllowed => file.Message ?? bitFileUpload.NotAllowedExtensionErrorMessage,
    _ => string.Empty,
};";
    private readonly DemoCodeFile[] example16CodeFiles = [uploadRemoveServerFile];

    private readonly string example17RazorCode = @"
<BitFileUpload @ref=""bitFileUploadWithBrowseFile"" HideLabel Multiple
               UploadUrl=""@UploadUrl""
               RemoveUrl=""@RemoveUrl"" />

<BitButton OnClick=""HandleBrowseFileOnClick"">Browse files</BitButton>
<BitButton OnClick=""() => bitFileUploadWithBrowseFile.Upload()"">Upload all</BitButton>
<BitButton OnClick=""() => bitFileUploadWithBrowseFile.PauseUpload()"">Pause all</BitButton>
<BitButton OnClick=""() => bitFileUploadWithBrowseFile.CancelUpload()"">Cancel all</BitButton>
<BitButton OnClick=""() => bitFileUploadWithBrowseFile.Reset()"">Reset</BitButton>";
    private readonly string example17CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";
private BitFileUpload bitFileUploadWithBrowseFile = default!;

private async Task HandleBrowseFileOnClick()
{
    await bitFileUploadWithBrowseFile.Browse();
}";
    private readonly DemoCodeFile[] example17CodeFiles = [uploadRemoveServerFile];

    private readonly string example18RazorCode = @"
<BitFileUpload Label=""Add more attachments"" UploadUrl=""@UploadUrl"" RemoveUrl=""@RemoveUrl""
               Multiple Append ShowPreview ShowRemoveButton
               PreloadedFiles=""@attachments""
               PreloadedFileMessage=""Saved with this record""
               Description=""Remove an existing attachment or add new ones."" />

<BitButton OnClick=""LoadAttachments"">Reload the record</BitButton>";
    private readonly string example18CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";

private IReadOnlyCollection<BitFileInfo>? attachments;

protected override void OnInitialized() => LoadAttachments();

private void LoadAttachments()
{
    // a new collection is what the component reads as a new record; handing the same one over again
    // would leave the list exactly as the user has since edited it.
    attachments =
    [
        // the FileId is the server's own id of the file: it travels in the BIT_FILE_ID header
        // of the request the remove button sends to the RemoveUrl.
        new() { FileId = ""a2f1..."", Name = ""invoice.pdf"", Size = 82_140, ContentType = ""application/pdf"" },
        new()
        {
            FileId = ""9c07..."",
            Name = ""logo.png"",
            Size = 15_300,
            ContentType = ""image/png"",
            PreviewUrl = ""/thumbnails/9c07.png""
        }
    ];
}

// what to save: the ones the user deleted have come back marked as removed.
private IEnumerable<BitFileInfo> RemainingAttachments =>
    attachments?.Where(f => f.Status != BitFileUploadStatus.Removed) ?? [];";
    private readonly DemoCodeFile[] example18CodeFiles = [uploadRemoveServerFile];

    private readonly string example19RazorCode = @"
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl""
               AriaLabel=""Select or drag and drop files to upload"" />

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Multiple
               ShowRemoveButton RemoveUrl=""@RemoveUrl""
               FileListAriaLabel=""Documents to upload""
               AnnouncementProvider=""@AnnounceUploads"" />";
    private readonly string example19CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";

private static string? AnnounceUploads(IReadOnlyList<BitFileInfo> files)
{
    var completed = files.Count(f => f.Status == BitFileUploadStatus.Completed);

    return $""{files.Count} attachment(s), {completed} uploaded so far."";
}";
    private readonly DemoCodeFile[] example19CodeFiles = [uploadRemoveServerFile];

    private readonly string example20RazorCode = @"
<EditForm Model=""validationModel"" OnValidSubmit=""HandleValidSubmit"" OnInvalidSubmit=""HandleInvalidSubmit"">
    <DataAnnotationsValidator />

    <BitFileUpload Required Multiple
                   Label=""Add attachments""
                   UploadUrl=""@UploadUrl""
                   MaxSize=""1024 * 1024 * 1""
                   Description=""Up to 1 MB per file.""
                   ShowValidationMessage
                   @bind-Value=""validationModel.Attachments"" />

    <br />

    <BitButton ButtonType=""BitButtonType.Submit"">Submit</BitButton>
</EditForm>
<div>@validationResult</div>

<BitFileUpload Label=""Attach the contract""
               UploadUrl=""@UploadUrl""
               ErrorMessage=""The contract could not be read. Select it again."" />";
    private readonly string example20CsharpCode = @"
public class BitFileUploadDemoFormModel
{
    [Required(ErrorMessage = ""Add at least one attachment"")]
    public string? Attachments { get; set; }
}

private string UploadUrl = ""/Upload"";
private BitFileUploadDemoFormModel validationModel = new();
private string? validationResult;

private void HandleValidSubmit()
{
    validationResult = $""Submitted {validationModel.Attachments}"";
}

private void HandleInvalidSubmit()
{
    validationResult = null;
}";

    private readonly DemoCodeFile[] example20CodeFiles = [uploadServerFile];
    private readonly string example21RazorCode = @"
<BitChoiceGroup @bind-Value=""variant"" Horizontal TItem=""BitChoiceGroupOption<BitVariant>"" TValue=""BitVariant"">
    <BitChoiceGroupOption Text=""Fill"" Value=""BitVariant.Fill"" />
    <BitChoiceGroupOption Text=""Outline"" Value=""BitVariant.Outline"" />
    <BitChoiceGroupOption Text=""Text"" Value=""BitVariant.Text"" />
</BitChoiceGroup>

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" Variant=""variant"" />

<BitFileUpload Label=""Disabled"" UploadUrl=""@UploadUrl"" Variant=""variant"" Disabled />

<BitFileUpload Label=""Disabled drop area"" UploadUrl=""@UploadUrl"" ShowDropArea Disabled />";
    private readonly string example21CsharpCode = @"
private string UploadUrl = ""/Upload"";
private BitVariant variant = BitVariant.Fill;";

    private readonly DemoCodeFile[] example21CodeFiles = [uploadServerFile];
    private readonly string example22RazorCode = @"
<BitParams Parameters=""@fileUploadParams"">
    <BitFileUpload Label=""Takes the endpoint, the limits and the look from the cascade"" />

    <BitFileUpload Label=""So does this one, without repeating any of it"" />

    <BitFileUpload Label=""Its own Variant and MaxSize, the cascaded rest""
                   Variant=""BitVariant.Fill"" MaxSize=""1024 * 1024 * 1"" />
</BitParams>


<BitFileUpload Label=""Outside the cascade, and back to the defaults"" UploadUrl=""@UploadUrl"" />";
    private readonly string example22CsharpCode = @"
private string UploadUrl = ""/Upload"";

private readonly BitFileUploadParams[] fileUploadParams =
[
    new()
    {
        UploadUrl = ""/Upload"",
        RemoveUrl = ""/Remove"",
        Multiple = true,
        ShowRemoveButton = true,
        MaxSize = 1024 * 1024 * 5,
        Variant = BitVariant.Outline,
        LabelIconName = ""Upload"",
        Description = ""Up to 5 MB per file."",
    }
];";
    private readonly DemoCodeFile[] example22CodeFiles = [uploadRemoveServerFile];

    private readonly string example23RazorCode = @"
<BitFileUpload Label=""Primary"" UploadUrl=""@UploadUrl"" Color=""BitColor.Primary"" />
<BitFileUpload Label=""Secondary"" UploadUrl=""@UploadUrl"" Color=""BitColor.Secondary"" />
<BitFileUpload Label=""Tertiary"" UploadUrl=""@UploadUrl"" Color=""BitColor.Tertiary"" />
<BitFileUpload Label=""Info"" UploadUrl=""@UploadUrl"" Color=""BitColor.Info"" />
<BitFileUpload Label=""Success"" UploadUrl=""@UploadUrl"" Color=""BitColor.Success"" />
<BitFileUpload Label=""Warning"" UploadUrl=""@UploadUrl"" Color=""BitColor.Warning"" />
<BitFileUpload Label=""SevereWarning"" UploadUrl=""@UploadUrl"" Color=""BitColor.SevereWarning"" />
<BitFileUpload Label=""Error"" UploadUrl=""@UploadUrl"" Color=""BitColor.Error"" />

<BitFileUpload Label=""PrimaryBackground"" UploadUrl=""@UploadUrl"" Color=""BitColor.PrimaryBackground"" />
<BitFileUpload Label=""SecondaryBackground"" UploadUrl=""@UploadUrl"" Color=""BitColor.SecondaryBackground"" />
<BitFileUpload Label=""TertiaryBackground"" UploadUrl=""@UploadUrl"" Color=""BitColor.TertiaryBackground"" />
<BitFileUpload Label=""PrimaryForeground"" UploadUrl=""@UploadUrl"" Color=""BitColor.PrimaryForeground"" />
<BitFileUpload Label=""SecondaryForeground"" UploadUrl=""@UploadUrl"" Color=""BitColor.SecondaryForeground"" />
<BitFileUpload Label=""TertiaryForeground"" UploadUrl=""@UploadUrl"" Color=""BitColor.TertiaryForeground"" />
<BitFileUpload Label=""PrimaryBorder"" UploadUrl=""@UploadUrl"" Color=""BitColor.PrimaryBorder"" />
<BitFileUpload Label=""SecondaryBorder"" UploadUrl=""@UploadUrl"" Color=""BitColor.SecondaryBorder"" />
<BitFileUpload Label=""TertiaryBorder"" UploadUrl=""@UploadUrl"" Color=""BitColor.TertiaryBorder"" />

<BitFileUpload Label=""Drop files here"" UploadUrl=""@UploadUrl"" ShowDropArea Color=""BitColor.Success"" />";
    private readonly string example23CsharpCode = @"
private string UploadUrl = ""/Upload"";";
    private readonly DemoCodeFile[] example23CodeFiles = [uploadServerFile];

    private readonly string example24RazorCode = @"
<link rel=""stylesheet"" href=""https://cdnjs.cloudflare.com/ajax/libs/font-awesome/7.0.1/css/all.min.css"" />

<div>FontAwesome:</div>
<br />
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" ShowRemoveButton RemoveUrl=""@RemoveUrl""
               LabelIcon=""@(""fa-solid fa-folder-open"")""
               UploadIcon=""@(""fa-solid fa-upload"")""
               PauseIcon=""@(""fa-solid fa-pause"")""
               RetryIcon=""@(""fa-solid fa-rotate-right"")""
               CancelIcon=""@(""fa-solid fa-xmark"")""
               RemoveIcon=""@(""fa-solid fa-trash"")"" />

<br /><br />

<BitFileUpload Label=""Drop files here"" UploadUrl=""@UploadUrl"" ShowRemoveButton RemoveUrl=""@RemoveUrl"" ShowDropArea
               LabelIcon=""@BitIconInfo.Fa(""solid cloud-arrow-up"")""
               UploadIcon=""@BitIconInfo.Fa(""solid cloud-arrow-up"")""
               PauseIcon=""@BitIconInfo.Fa(""solid circle-pause"")""
               RetryIcon=""@BitIconInfo.Fa(""solid arrow-rotate-right"")""
               CancelIcon=""@BitIconInfo.Fa(""solid circle-xmark"")""
               RemoveIcon=""@BitIconInfo.Fa(""solid trash-can"")"" />

<br /><br /><br />

<link rel=""stylesheet"" href=""https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/bootstrap-icons.min.css"" />

<div>Bootstrap:</div>
<br />
<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" ShowRemoveButton RemoveUrl=""@RemoveUrl""
               LabelIcon=""@(""bi bi-folder2-open"")""
               UploadIcon=""@(""bi bi-cloud-upload"")""
               PauseIcon=""@(""bi bi-pause-circle"")""
               RetryIcon=""@(""bi bi-arrow-clockwise"")""
               CancelIcon=""@(""bi bi-x-circle"")""
               RemoveIcon=""@(""bi bi-trash"")"" />

<br /><br />

<BitFileUpload Label=""Select or drag and drop files"" UploadUrl=""@UploadUrl"" ShowRemoveButton RemoveUrl=""@RemoveUrl""
               LabelIcon=""@BitIconInfo.Bi(""paperclip"")""
               UploadIcon=""@BitIconInfo.Bi(""cloud-arrow-up"")""
               PauseIcon=""@BitIconInfo.Bi(""pause-circle"")""
               RetryIcon=""@BitIconInfo.Bi(""arrow-repeat"")""
               CancelIcon=""@BitIconInfo.Bi(""x-circle"")""
               RemoveIcon=""@BitIconInfo.Bi(""trash"")"" />";
    private readonly string example24CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";";
    private readonly DemoCodeFile[] example24CodeFiles = [uploadRemoveServerFile];

    private readonly string example25RazorCode = @"
<BitFileUpload Label=""Small"" UploadUrl=""@UploadUrl"" Size=""BitSize.Small"" LabelIconName=""Upload"" ShowRemoveButton RemoveUrl=""@RemoveUrl"" />

<BitFileUpload Label=""Medium"" UploadUrl=""@UploadUrl"" Size=""BitSize.Medium"" LabelIconName=""Upload"" ShowRemoveButton RemoveUrl=""@RemoveUrl"" />

<BitFileUpload Label=""Large"" UploadUrl=""@UploadUrl"" Size=""BitSize.Large"" LabelIconName=""Upload"" ShowRemoveButton RemoveUrl=""@RemoveUrl"" />";
    private readonly string example25CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";";
    private readonly DemoCodeFile[] example25CodeFiles = [uploadRemoveServerFile];

    private readonly string example26RazorCode = @"
<style>
    .custom-class {
        padding: 0.5rem;
        border-radius: 0.25rem;
        border: 2px dashed #2a7a50;
    }

    .custom-label {
        color: white;
        border-color: #2a7a50;
        background-color: #2a7a50;
    }

    .custom-dragging {
        background-color: honeydew;
    }

    .custom-item {
        border-color: #2a7a50;
    }

    .custom-remove {
        color: white;
        background-color: #2a7a50;
    }

    .custom-vars {
        --bit-FileUpload-label-radius: 2rem;
        --bit-FileUpload-label-background: #0f766e;
        --bit-FileUpload-label-hover-background: #115e59;
        --bit-FileUpload-item-radius: 1rem;
        --bit-FileUpload-item-border-color: #99f6e4;
        --bit-FileUpload-progress-color: #0f766e;
        --bit-FileUpload-action-hover-color: #0f766e;
        --bit-FileUpload-focus-color: #0f766e;
    }
</style>


<BitFileUpload Label=""Styled file upload"" UploadUrl=""@UploadUrl""
               Style=""box-shadow: dodgerblue 0 0 1rem; border-radius: 1rem; padding: 0.5rem;"" />

<BitFileUpload Label=""Classed file upload"" UploadUrl=""@UploadUrl"" Class=""custom-class"" />


<BitFileUpload Label=""Styles"" UploadUrl=""@UploadUrl"" ShowRemoveButton RemoveUrl=""@RemoveUrl"" LabelIconName=""Upload"" Styles=""@(new()
               {
                   Label = ""border-color: mediumvioletred; background-color: mediumvioletred; color: white;"",
                   LabelIcon = ""color: yellow;"",
                   Dragging = ""background-color: lavenderblush;"",
                   FileName = ""color: mediumvioletred;"",
                   ProgressBar = ""background-color: mediumvioletred;""
               })"" />

<BitFileUpload Label=""Classes"" UploadUrl=""@UploadUrl"" ShowRemoveButton RemoveUrl=""@RemoveUrl"" Classes=""@(new()
               {
                   Label = ""custom-label"",
                   Dragging = ""custom-dragging"",
                   FileItem = ""custom-item"",
                   RemoveButton = ""custom-remove""
               })"" />


<BitFileUpload Label=""One instance, restyled through its own Style""
               UploadUrl=""@UploadUrl"" Multiple ShowRemoveButton RemoveUrl=""@RemoveUrl""
               Style=""--bit-FileUpload-label-radius: 2rem;
                      --bit-FileUpload-label-background: #7c3aed;
                      --bit-FileUpload-label-hover-background: #6d28d9;
                      --bit-FileUpload-item-radius: 1rem;
                      --bit-FileUpload-item-border-color: #ddd6fe;
                      --bit-FileUpload-progress-color: #7c3aed;
                      --bit-FileUpload-action-hover-color: #7c3aed;
                      --bit-FileUpload-focus-color: #7c3aed;"" />

<div class=""custom-vars"">
    <BitFileUpload Label=""Two uploaders under one ancestor that sets the variables""
                   UploadUrl=""@UploadUrl"" ShowRemoveButton RemoveUrl=""@RemoveUrl"" />
    <BitFileUpload Label=""A drop area under the same ancestor"" ShowDropArea
                   UploadUrl=""@UploadUrl"" ShowRemoveButton RemoveUrl=""@RemoveUrl"" />
</div>";
    private readonly string example26CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";";
    private readonly DemoCodeFile[] example26CodeFiles = [uploadRemoveServerFile];

    private readonly string example27RazorCode = @"
<div dir=""rtl"">
    <BitFileUpload Dir=""BitDir.Rtl""
                   Label=""انتخاب یا رها کردن فایل""
                   LabelIconName=""Upload""
                   UploadUrl=""@UploadUrl""
                   ShowRemoveButton RemoveUrl=""@RemoveUrl""
                   ShowBatchActions
                   FileListAriaLabel=""فایل‌های انتخاب‌شده""
                   UploadButtonTitle=""بارگذاری""
                   PauseButtonTitle=""توقف""
                   CancelButtonTitle=""لغو""
                   RemoveButtonTitle=""حذف""
                   UploadAllText=""بارگذاری همه""
                   CancelAllText=""لغو همه""
                   ClearText=""پاک کردن""
                   SuccessfulUploadMessage=""بارگذاری فایل موفق بود""
                   FailedUploadMessage=""بارگذاری فایل شکست خورد"" />
</div>";
    private readonly string example27CsharpCode = @"
private string UploadUrl = ""/Upload"";
private string RemoveUrl = ""/Remove"";";
    private readonly DemoCodeFile[] example27CodeFiles = [uploadRemoveServerFile];
}
