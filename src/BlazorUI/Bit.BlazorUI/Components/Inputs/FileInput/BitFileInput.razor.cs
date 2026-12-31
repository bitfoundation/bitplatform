using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// BitFileInput is a file input component that wraps the HTML file input element and enables file selection
/// with support for validation, drag-and-drop onto a button or a drop zone panel, paste, image previews,
/// file type glyphs, folder selection, and customization.
/// The selected files' metadata is accessible from C# code, and their content can be pulled on demand either
/// as a byte array (<see cref="ReadContentAsync"/>) or as a chunked stream (<see cref="OpenReadStreamAsync"/>).
/// </summary>
/// <remarks>
/// It takes part in an EditForm like every other input. Its <see cref="BitInputBase{TValue}.Value"/> is the names of
/// the valid files of the list joined with commas (<c>report.pdf,photo.png</c>), or null while it holds none, so a
/// <c>[Required]</c> or a <c>[RegularExpression]</c> on the bound property validates the selection; a file the
/// component's own validations rejected is not part of it. The files themselves are read through <see cref="Files"/>
/// and the <see cref="OnFilesChange"/> callback. A browser cannot be handed files from code, so the value is the
/// selection's to write: one set from outside that empties it clears the selection, and any other is left until
/// the selection next changes and writes its own back.
/// </remarks>
public partial class BitFileInput : BitInputBase<string?>
{
    private bool _allowDrop = true;
    private bool _allowPaste = true;
    private bool _expandDirectories;
    private string? _dragClass;
    private string? _dragStyle;
    private string? _dropZoneSelector;
    private string? _announcement;
    private bool _announcementMarker;
    private ElementReference _inputRef;
    private ElementReference _labelRef;
    private string _ButtonId => field ??= $"FileInput-{UniqueId}-label";
    private string _DescriptionId => field ??= $"FileInput-{UniqueId}-description";
    private string _ErrorId => field ??= $"FileInput-{UniqueId}-error";
    private string _ErrorLabelId => field ??= $"FileInput-{UniqueId}-error-label";
    private bool _hasLiveRegion;
    private int? _focusAfterRemoveIndex;
    private List<BitFileInputInfo> _files = [];
    private IJSObjectReference _dropZoneRef = default!;
    private readonly Dictionary<string, ElementReference> _removeRefs = [];



    [Inject] private IJSRuntime _js { get; set; } = default!;
    [Inject] private IServiceProvider _services { get; set; } = default!;



    /// <summary>
    /// The cascading parameters of the BitFileInput, provided by a <see cref="BitParams"/> ancestor.
    /// </summary>
    /// <remarks>
    /// The intended use is to allow shared configuration or settings to be applied to multiple file input components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitFileInputParams.ParamName)]
    public BitFileInputParams? CascadingParameters { get; set; }



    /// <summary>
    /// Accepted file types for the file browser using MIME types or file extensions (e.g., "image/*", ".pdf,.doc").
    /// Applied to the underlying HTML input element's accept attribute.
    /// When not set, the accept attribute is generated from <see cref="AllowedExtensions"/>.
    /// </summary>
    [Parameter] public string? Accept { get; set; }

    /// <summary>
    /// Whether files can be selected by dragging them from the operating system and dropping them on the component.
    /// The default value is true.
    /// </summary>
    [Parameter] public bool AllowDrop { get; set; } = true;

    /// <summary>
    /// Whether a file that is already in the file list can be selected again.
    /// When disabled, a newly selected file matching an existing one by folder, name, size and last modified time
    /// is marked as invalid with the <see cref="DuplicateErrorMessage"/> instead of being added as a second entry,
    /// becoming valid again once the file it duplicates is removed.
    /// The default value is true.
    /// </summary>
    [Parameter] public bool AllowDuplicates { get; set; } = true;

    /// <summary>
    /// Allowed file types for validation purposes, accepting both file extensions (e.g., [".jpg", ".png", ".pdf"])
    /// and MIME types with an optional wildcard (e.g., ["image/*", "application/pdf"]).
    /// The leading dot of an extension is optional and the matching is case-insensitive.
    /// Use ["*"] to allow all file types. Files not matching any of these entries will be marked as invalid.
    /// </summary>
    [Parameter] public IReadOnlyCollection<string> AllowedExtensions { get; set; } = ["*"];

    /// <summary>
    /// Whether files can be selected by pasting them from the clipboard onto the component.
    /// The paste is only captured while the focus is inside the component, so the browse button must be focused first.
    /// The default value is true.
    /// </summary>
    [Parameter] public bool AllowPaste { get; set; } = true;

    /// <summary>
    /// Custom provider of the text announced by the screen reader through the live region of the component
    /// whenever the file list changes. Receives the current file list and returns the text to announce,
    /// or null to announce nothing. When not set, a built-in English announcement is used.
    /// </summary>
    [Parameter] public Func<IReadOnlyList<BitFileInputInfo>, string?>? AnnouncementProvider { get; set; }

    /// <summary>
    /// Whether to append newly selected files to the existing file list instead of replacing it.
    /// </summary>
    [Parameter] public bool Append { get; set; }

    /// <summary>
    /// Whether the file input is automatically reset (cleared) before opening the file browser dialog,
    /// allowing the same file to be selected multiple times consecutively.
    /// </summary>
    /// <remarks>
    /// The reset is the one <see cref="Reset"/> does: a bound value follows the emptied list, but the EditContext is not
    /// told, so a required field does not turn invalid while the dialog is open. The selection the dialog delivers is
    /// validated as usual.
    /// </remarks>
    [Parameter] public bool AutoReset { get; set; }

    /// <summary>
    /// The capture behavior of the file input on devices with a camera or microphone,
    /// rendered as the capture attribute of the input element (e.g., "user" for the front camera,
    /// "environment" for the rear camera).
    /// </summary>
    [Parameter] public string? Capture { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitFileInput.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitFileInputClassStyles? Classes { get; set; }

    /// <summary>
    /// The general color of the file input, applied to the browse button and the drag-and-drop indicator.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-FileInput-*</c> color variables; left unset, the file input is
    /// primary unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// A short hint rendered under the browse button and wired to it through aria-describedby,
    /// which is the place to spell out the accepted file types and the size limits so that both sighted
    /// and screen reader users learn the constraints before hitting them.
    /// </summary>
    [Parameter] public string? Description { get; set; }

    /// <summary>
    /// Custom Razor template of the hint rendered under the browse button, taking precedence over <see cref="Description"/>.
    /// </summary>
    [Parameter] public RenderFragment? DescriptionTemplate { get; set; }

    /// <summary>
    /// Whether to select folders (directories) instead of files, rendered as the webkitdirectory attribute.
    /// All files inside the selected folder and its subfolders will be added to the file list.
    /// It also makes a dropped folder expand into its contents instead of being ignored.
    /// </summary>
    [Parameter] public bool Directory { get; set; }

    /// <summary>
    /// Gets or sets the glyph of the drop zone panel using custom CSS classes for external icon libraries,
    /// which is only rendered while <see cref="ShowDropZone"/> is enabled.
    /// Takes precedence over <see cref="DropZoneIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? DropZoneIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the drop zone panel's glyph from the built-in Fluent UI icons.
    /// Defaults to "CloudUpload", and an empty string leaves the panel without a glyph at all.
    /// </summary>
    [Parameter] public string? DropZoneIconName { get; set; }

    /// <summary>
    /// A CSS selector of one or more elements outside the component that accept a drop as well, which is how
    /// a whole form, a card or the page itself becomes the drop target while the browse button stays where it
    /// is. The root element of the component is always a drop zone and needs no selector of its own; the
    /// elements this one names are matched whenever a drag reaches them, so one rendered after the component
    /// - or replaced later on - is a drop zone from the moment it matches. While files are dragged over any
    /// of them, all of them (the root included) carry the <see cref="Classes"/>.Dragging class and the
    /// <see cref="Styles"/>.Dragging inline style, and a paste made while the focus is inside one of them
    /// lands in this component as well.
    /// </summary>
    /// <remarks>
    /// A drag of something other than files that an element inside a zone answered first (a list whose items are
    /// dragged to be moved) is left to that element.
    /// </remarks>
    [Parameter] public string? DropZoneSelector { get; set; }

    /// <summary>
    /// Custom error message displayed when a file is selected again while <see cref="AllowDuplicates"/> is disabled.
    /// Defaults to "The file is already selected".
    /// </summary>
    [Parameter] public string? DuplicateErrorMessage { get; set; }

    /// <summary>
    /// The message shown under the browse button when the selection was rejected by the app itself (a server that
    /// refused the upload, a rule spanning two fields), as opposed to the message of each file the file input
    /// rejected on its own. Setting it marks the file input invalid on its own - the same look and the same
    /// aria-invalid attribute <see cref="Invalid"/> gives it - and the message is referenced by the browse button
    /// through aria-describedby and announced by a live region the moment it shows up.
    /// </summary>
    /// <remarks>
    /// A file input inside an <c>EditForm</c> already gets its messages from the cascading EditContext, which
    /// <see cref="ShowValidationMessage"/> shows in this same place - giving way to this message while it is set - or
    /// the <c>ValidationMessage</c> component shows wherever the page puts it.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// The text a screen reader is given for a rejection that has no text of its own: an
    /// <see cref="ErrorMessageTemplate"/>, which is free to render anything at all, or the forced
    /// <see cref="Invalid"/> state. It is announced through the live region of the file input the moment the
    /// rejection shows up - in place of the default "Invalid input" for a template, and only when it is set for the
    /// forced state, whose reason is usually explained (and announced) elsewhere - and the browse button references
    /// it through its aria-describedby attribute, so the same reason is read out on every later focus too. A plain
    /// <see cref="ErrorMessage"/> is its own text and never uses it.
    /// </summary>
    /// <remarks>
    /// Give it the reason the template shows, in the language of the page: it is compared as text, so a template
    /// switching to another reason is only announced again when this text switches along with it.
    /// </remarks>
    [Parameter] public string? ErrorMessageAriaLabel { get; set; }

    /// <summary>
    /// The custom content of the error message, which replaces the plain <see cref="ErrorMessage"/> text and marks
    /// the file input invalid in the same way. It replaces the message for a screen reader as well: a template is
    /// free to render anything at all, so the live region announces <see cref="ErrorMessageAriaLabel"/> for it, or
    /// a bare "Invalid input" when that is not set.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? ErrorMessageTemplate { get; set; }

    /// <summary>
    /// Custom provider of the glyph shown in the thumbnail's place for a file that has no image preview,
    /// which is rendered while <see cref="ShowPreview"/> is enabled. Receives the file and returns the icon
    /// to draw, or null to leave that file without one. When not set, the icon is picked from the file's
    /// MIME type and extension.
    /// </summary>
    [Parameter] public Func<BitFileInputInfo, BitIconInfo?>? FileIconSelector { get; set; }

    /// <summary>
    /// The accessible name of the file list, which tells a screen reader user walking the lists of the page
    /// what this one holds. Defaults to "Selected files".
    /// </summary>
    [Parameter] public string? FileListAriaLabel { get; set; }

    /// <summary>
    /// Custom formatter of the file size shown under the name of each file item.
    /// Receives the size of the file in bytes and returns the text to display,
    /// which is the place to localize the units or to switch between the binary and the decimal bases.
    /// When not set, a built-in humanizer is used.
    /// </summary>
    [Parameter] public Func<long, string>? FileSizeFormatter { get; set; }

    /// <summary>
    /// Custom validation function called for each newly selected file after the built-in validations pass.
    /// Return an error message to mark the file as invalid, or null to accept it.
    /// </summary>
    [Parameter] public Func<BitFileInputInfo, string?>? FileValidator { get; set; }

    /// <summary>
    /// Custom Razor template for rendering individual file items in the file list.
    /// Receives a <see cref="BitFileInputInfo"/> context for each file.
    /// </summary>
    [Parameter] public RenderFragment<BitFileInputInfo>? FileViewTemplate { get; set; }

    /// <summary>
    /// Whether to hide the file list that displays the selected files in the UI.
    /// </summary>
    [Parameter] public bool HideFileList { get; set; }

    /// <summary>
    /// Whether to hide the default browse button label from the UI.
    /// Since the browse button is also what turns into the drag-and-drop indicator, hiding it moves that
    /// indicator onto the component itself so that dropping files still shows that it is allowed.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool HideLabel { get; set; }

    /// <summary>
    /// Marks the file input as invalid without an <c>EditContext</c> having said so, giving it the same look and the
    /// same aria-invalid attribute on the browse button a failed validation does. Setting <see cref="ErrorMessage"/>
    /// implies it. It says nothing more to a screen reader unless <see cref="ErrorMessageAriaLabel"/> gives it a
    /// reason to announce.
    /// </summary>
    /// <remarks>
    /// It is about the selection as a whole: the files the file input rejected on its own are marked in the file
    /// list, each with its own message.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// The text displayed on the browse button. Defaults to "Browse".
    /// </summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>
    /// Custom Razor template for the browse button area, allowing full customization of the file selection trigger UI.
    /// Since it replaces the browse button, which is also what turns into the drag-and-drop indicator, providing it
    /// moves that indicator onto the component itself so that dropping files still shows that it is allowed.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? LabelTemplate { get; set; }

    /// <summary>
    /// Maximum allowed number of files in the file list.
    /// Files selected beyond this count will be marked as invalid, becoming valid again once removals free up room.
    /// Set to 0 for no count limit.
    /// </summary>
    [Parameter] public int MaxCount { get; set; }

    /// <summary>
    /// Custom error message displayed when the number of files exceeds the maximum count limit.
    /// Defaults to "The maximum number of files is exceeded".
    /// </summary>
    [Parameter] public string? MaxCountErrorMessage { get; set; }

    /// <summary>
    /// Maximum allowed file size in bytes for validation.
    /// Files exceeding this size will be marked as invalid. Set to 0 for no size limit.
    /// </summary>
    [Parameter] public long MaxSize { get; set; }

    /// <summary>
    /// Custom error message displayed when a file exceeds the maximum size limit.
    /// Defaults to "The file size is larger than the max size".
    /// </summary>
    [Parameter] public string? MaxSizeErrorMessage { get; set; }

    /// <summary>
    /// Maximum allowed total size in bytes of all the files in the file list.
    /// Files pushing the accumulated size beyond this limit will be marked as invalid,
    /// becoming valid again once removals free up room. Set to 0 for no total size limit.
    /// </summary>
    [Parameter] public long MaxTotalSize { get; set; }

    /// <summary>
    /// Custom error message displayed when a file makes the total size of the file list exceed the maximum total size.
    /// Defaults to "The total size of the files is larger than the max total size".
    /// </summary>
    [Parameter] public string? MaxTotalSizeErrorMessage { get; set; }

    /// <summary>
    /// Minimum allowed file size in bytes for validation.
    /// Files smaller than this size will be marked as invalid. Set to 0 for no size limit.
    /// </summary>
    [Parameter] public long MinSize { get; set; }

    /// <summary>
    /// Custom error message displayed when a file is smaller than the minimum size limit.
    /// Defaults to "The file size is smaller than the min size".
    /// </summary>
    [Parameter] public string? MinSizeErrorMessage { get; set; }

    /// <summary>
    /// Whether to allow selecting multiple files simultaneously through the file browser dialog.
    /// </summary>
    [Parameter] public bool Multiple { get; set; }

    /// <summary>
    /// Custom error message displayed when a file's extension is not in the allowed extensions list.
    /// Defaults to "The file type is not allowed".
    /// </summary>
    [Parameter] public string? NotAllowedExtensionErrorMessage { get; set; }

    /// <summary>
    /// Callback invoked when the file selection changes, providing an array of <see cref="BitFileInputInfo"/> representing all selected files.
    /// It is also invoked after removing a file through the remove button or the <see cref="RemoveFile"/> method.
    /// </summary>
    /// <remarks>
    /// The base <see cref="BitInputBase{TValue}.OnChange"/> reports the same changes with the value alone - the names
    /// of the valid files - and only when that value actually moved.
    /// </remarks>
    [Parameter] public EventCallback<BitFileInputInfo[]> OnFilesChange { get; set; }

    /// <summary>
    /// Callback invoked right after <see cref="OnFilesChange"/> whenever the file list holds at least one invalid file,
    /// providing an array of only the invalid files along with their validation messages.
    /// </summary>
    [Parameter] public EventCallback<BitFileInputInfo[]> OnInvalid { get; set; }

    /// <summary>
    /// Callback invoked for each file that gets removed from the file list,
    /// either through the remove button or the <see cref="RemoveFile"/> method.
    /// </summary>
    [Parameter] public EventCallback<BitFileInputInfo> OnRemove { get; set; }

    /// <summary>
    /// Whether to decode every selected image file to fill the <see cref="BitFileInputInfo.Width"/> and
    /// <see cref="BitFileInputInfo.Height"/> properties with its pixel dimensions, which makes it possible to
    /// enforce resolution rules from a <see cref="FileValidator"/>. Decoding costs time and memory proportional
    /// to the images, so it is disabled by default.
    /// </summary>
    [Parameter] public bool ReadImageDimensions { get; set; }

    /// <summary>
    /// Gets or sets the remove button icon using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="RemoveButtonIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? RemoveButtonIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the remove button icon from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? RemoveButtonIconName { get; set; }

    /// <summary>
    /// The tooltip of the remove button, which is also used as the prefix of its accessible label
    /// (e.g., "Remove report.pdf"). Defaults to "Remove".
    /// </summary>
    [Parameter] public string? RemoveButtonTitle { get; set; }

    /// <summary>
    /// Whether to render the browse area as a full width drop zone panel - a dashed rule around a glyph and
    /// the label - instead of an ordinary button, which is what makes a drag-and-drop target look like one.
    /// The panel is the same button underneath, so it is still reached with Tab and activated with Enter or Space,
    /// and it carries the drag indicator exactly as the button does.
    /// It also makes <see cref="BitVariant.Outline"/> the default variant, since a panel-sized block of the
    /// role color is rarely what a drop zone wants; set <see cref="Variant"/> to take that back.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool ShowDropZone { get; set; }

    /// <summary>
    /// Whether to display a preview thumbnail for image files in the file list.
    /// </summary>
    [Parameter] public bool ShowPreview { get; set; }

    /// <summary>
    /// Whether to display a remove button next to each file in the file list, allowing individual file removal.
    /// </summary>
    [Parameter] public bool ShowRemoveButton { get; set; }

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations or
    /// those of any other validator of the form - under the browse button, where <see cref="ErrorMessage"/> goes, so
    /// an <c>EditForm</c> needs no <c>ValidationMessage</c> component beside it. The browse button references them
    /// through its aria-describedby attribute, so they are read out whenever it takes the focus.
    /// </summary>
    /// <remarks>
    /// An <see cref="ErrorMessage"/> or <see cref="ErrorMessageTemplate"/> of the app's own wins the place while it is
    /// set. Unlike an ErrorMessage, the messages are not announced through the live region of the file input: a
    /// submit validates every field of the form at once, and a message from each of them read out in a row would bury
    /// the form under its own errors - the field that takes the focus says what is wrong with it. They are about the
    /// selection as a whole: the files the file input rejects on its own still say why in the list. A file input
    /// that validates nothing (<see cref="BitInputBase{TValue}.NoValidate"/>) or is bound to nothing shows none.
    /// </remarks>
    [Parameter] public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// The size of the file input, applied to the browse button and the file list items.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-FileInput-*</c> size variables (the browse button's height,
    /// padding and text size, the drop zone's height, padding and glyph, the description, file name and file size
    /// text, the preview side and the remove button); left unset, the file input is medium unless those variables
    /// say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitFileInput.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitFileInputClassStyles? Styles { get; set; }

    /// <summary>
    /// The tooltip of the browse button, rendered as its title attribute.
    /// </summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>
    /// The visual variant of the browse button, which decides how much of the <see cref="Color"/> it carries:
    /// a full fill, only an outline, or neither.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitVariant? Variant { get; set; }



    /// <summary>
    /// A read-only list of all currently selected files with their metadata, validation status, and content.
    /// </summary>
    public IReadOnlyList<BitFileInputInfo> Files => _files;

    /// <summary>
    /// The unique identifier of the underlying HTML file input element.
    /// </summary>
    public string? InputId { get; private set; }



    /// <summary>
    /// Opens the file browser dialog programmatically, allowing users to select files.
    /// If <see cref="AutoReset"/> is enabled, the input is reset before opening.
    /// A disabled or read-only file input opens nothing.
    /// </summary>
    public async Task Browse()
    {
        if (Disabled || ReadOnly) return;

        if (AutoReset is false)
        {
            await _js.BitFileInputBrowse(_inputRef);
            return;
        }

        // The dialog opens first, the native input reset in the same call, and only then is the emptied list published
        // and rendered: a browser opens a file dialog only while the click that asked for it still counts as the user's
        // (Firefox), and the page's re-render of the bound value would otherwise stand between the two.
        // The list is emptied here, before the call, so a selection the dialog delivers never meets the old files.
        var hadFiles = ClearFiles();

        await _js.BitFileInputBrowse(_inputRef, UniqueId);

        if (IsDisposed) return;

        if (hadFiles) Announce();

        await PublishNamesAsync(byUser: false);

        StateHasChanged();
    }

    /// <summary>
    /// Clears all selected files and resets the file input to its initial state without invoking
    /// <see cref="OnFilesChange"/>, <see cref="OnInvalid"/>, <see cref="OnRemove"/> or the base OnChange.
    /// A bound <see cref="BitInputBase{TValue}.Value"/> is cleared along with the files, without the EditContext being
    /// told: a reset is the app's doing, and like a value the app sets it marks no field modified.
    /// </summary>
    public async Task Reset()
    {
        if (IsDisposed) return;

        await ClearSelectionAsync();

        if (IsDisposed) return;

        await PublishNamesAsync(byUser: false);

        StateHasChanged();
    }

    /// <summary>
    /// Reads the content of the specified file from the browser and populates its <see cref="BitFileInputInfo.Content"/> property
    /// with the byte array, or reads every valid file of the file list when no file is specified.
    /// Only reads valid files and only while the component is enabled.
    /// The whole file crosses the interop boundary as one message, which on Blazor Server the circuit caps
    /// (SignalR's MaximumReceiveMessageSize, 32 KB by default), so anything larger than a small file is read
    /// with <see cref="OpenReadStreamAsync"/> instead.
    /// </summary>
    /// <param name="fileInfo">The file info whose content should be loaded, or null to load all the valid files.</param>
    /// <param name="cancellationToken">A token that cancels the read.</param>
    public async Task ReadContentAsync(BitFileInputInfo? fileInfo = null, CancellationToken cancellationToken = default)
    {
        if (IsDisposed) return;
        if (Disabled) return;

        if (fileInfo is null)
        {
            foreach (var file in _files.ToArray())
            {
                cancellationToken.ThrowIfCancellationRequested();

                await ReadContentAsync(file, cancellationToken);
            }

            return;
        }

        if (fileInfo.IsValid is false) return;

        try
        {
            fileInfo.Content = await _js.BitFileInputReadContent(UniqueId, fileInfo.FileId, cancellationToken);
        }
        // A browser that cannot hand the file over (the circuit gone, the file no longer in the selection) leaves its
        // content unread (null) rather than throw (a component never throws); a canceled token still ends the call.
        // The content of an earlier read is taken off too, so a failed read is never mistaken for a successful one.
        catch (JSDisconnectedException) // the circuit is gone, and nobody is left to read the content
        {
            fileInfo.Content = null;
        }
        // A cancellation the caller's token did not ask for is the interop call timing out: the browser did not hand the
        // file over in time, which is a failed read like any other.
        catch (Exception ex) when (ex is JSException || (ex is OperationCanceledException && cancellationToken.IsCancellationRequested is false))
        {
            fileInfo.Content = null;

            BitDiagnostics.ReportMisuse(_services, typeof(BitFileInput),
                $"{nameof(ReadContentAsync)} could not read the file '{fileInfo.Name}', so its {nameof(BitFileInputInfo.Content)} is left null: {ex.Message}");
        }
    }

    /// <summary>
    /// Opens a stream over the content of the specified file, which the runtime reads from the browser in chunks
    /// instead of materializing the whole file in memory the way <see cref="ReadContentAsync"/> does.
    /// This is what makes a file too large to hold as a byte array - a video, an archive, a database dump -
    /// copyable to disk, hashable or forwardable to a server, and on Blazor Server it is also what gets a file
    /// past the circuit's message size cap, which one byte array in one interop message runs into almost at once.
    /// The stream is forward only and must be disposed by the caller, which is also what releases the
    /// underlying JavaScript reference to the file.
    /// Unlike <see cref="ReadContentAsync"/> it also reads a file the validations rejected, since a file too
    /// large to hold in memory is exactly the one a stream is wanted for.
    /// </summary>
    /// <param name="fileInfo">The file to read, which must still be in the current selection.</param>
    /// <param name="maxAllowedSize">
    /// The largest number of bytes the stream is allowed to yield, which guards against a file swapped
    /// underneath the page after it was picked. It defaults to the size the browser reported for the file.
    /// </param>
    /// <param name="cancellationToken">A token that cancels the read.</param>
    /// <returns>
    /// The stream of the file's content, or <see langword="null"/> when the file cannot be read: no file given, a
    /// component already disposed, a browser that could not hand the file over (the JavaScript runtime gone, the file
    /// no longer in the selection, the interop call timing out), or a file larger than <paramref name="maxAllowedSize"/>.
    /// An empty file gives an empty stream, so <see langword="null"/> always means the content was not read; every such failure but a missing
    /// file or a gone circuit is also logged as a warning. Only a canceled <paramref name="cancellationToken"/> ends the
    /// call with an exception, the <see cref="OperationCanceledException"/> it always ends a call with.
    /// </returns>
    public async Task<Stream?> OpenReadStreamAsync(BitFileInputInfo fileInfo,
                                                  long? maxAllowedSize = null,
                                                  CancellationToken cancellationToken = default)
    {
        // A public method of a component is a no-op on what it cannot use, never an exception (a component never throws),
        // so a missing file or a component already gone gives no stream, never an empty one an app would take for an empty file.
        if (fileInfo is null || IsDisposed) return null;

        IJSStreamReference? streamRef;

        try
        {
            streamRef = await _js.BitFileInputOpenReadStream(UniqueId, fileInfo.FileId);
        }
        catch (JSDisconnectedException) { return null; } // the circuit is gone, and nobody is left to read the stream
        // The call is not handed the caller's token, so a cancellation of it is the interop call timing out: the browser
        // did not hand the file over in time, which is a failed read like any other.
        catch (Exception ex) when (ex is JSException or OperationCanceledException)
        {
            ReportUnreadFile(ex);

            return null;
        }

        // The JavaScript runtime is no longer available, so the file cannot be read.
        if (streamRef is null) return null;

        try
        {
            var stream = await streamRef.OpenReadStreamAsync(maxAllowedSize ?? fileInfo.Size, cancellationToken);

            // the stream reads through the reference, so the reference is handed to the stream to be released with it.
            return new BitFileInputContentStream(stream, streamRef);
        }
        // Only the caller's own token ends the call with its exception; a cancellation it did not ask for is the
        // transfer timing out, which falls through to the failed read below.
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await ReleaseStreamReferenceAsync(streamRef);

            throw;
        }
        catch (Exception ex)
        {
            await ReleaseStreamReferenceAsync(streamRef);

            // A file larger than maxAllowedSize (one swapped on disk after it was picked) ends up here as an
            // ArgumentOutOfRangeException: the app is told, so it never stores an unread file as an empty one.
            if (ex is not JSDisconnectedException) ReportUnreadFile(ex);

            return null;
        }

        void ReportUnreadFile(Exception ex) =>
            BitDiagnostics.ReportMisuse(_services, typeof(BitFileInput),
                $"{nameof(OpenReadStreamAsync)} could not read the file '{fileInfo.Name}', so it gives no stream: {ex.Message}");

        static async Task ReleaseStreamReferenceAsync(IJSStreamReference streamRef)
        {
            try
            {
                await streamRef.DisposeAsync();
            }
            catch
            {
                // The release is a courtesy to the browser: a circuit gone (the reference with it), a browser that
                // fails it or a release that times out must not turn the outcome of the read into an exception.
            }
        }
    }

    /// <summary>
    /// Removes a specific file from the selected files list, or clears all files when no file is specified,
    /// invoking the <see cref="OnRemove"/> callback for each removed file and the <see cref="OnFilesChange"/> callback afterwards.
    /// </summary>
    /// <param name="fileInfo">The file to remove, or null to remove all files.</param>
    public async Task RemoveFile(BitFileInputInfo? fileInfo = null)
    {
        if (IsDisposed) return;
        if (Disabled) return;
        if (_files.Any() is false) return;

        if (fileInfo is null)
        {
            var removedFiles = _files.ToArray();

            _files.Clear();
            _removeRefs.Clear();

            await _js.BitFileInputReset(UniqueId, _inputRef);

            if (IsDisposed) return;

            foreach (var file in removedFiles)
            {
                await OnRemove.InvokeAsync(file);

                if (IsDisposed) return;
            }
        }
        else
        {
            if (_files.Remove(fileInfo) is false) return;

            _removeRefs.Remove(fileInfo.FileId);

            await _js.BitFileInputRemoveFile(UniqueId, fileInfo.FileId);

            if (IsDisposed) return;

            await OnRemove.InvokeAsync(fileInfo);

            if (IsDisposed) return;
        }

        ApplyListValidations();

        await InvokeChangeCallbacksAsync();

        if (IsDisposed) return;

        StateHasChanged();
    }

    /// <summary>
    /// Gives focus to the browse button, which is what the user operates: the input the value travels through is
    /// hidden, and so is the native file input. A file input whose button is hidden or replaced by a
    /// <see cref="LabelTemplate"/> has nothing of its own to focus.
    /// </summary>
    public override ValueTask FocusAsync() => FocusAsync(false);

    /// <inheritdoc cref="FocusAsync()"/>
    /// <param name="preventScroll">Whether the browser should leave the page where it is rather than scroll the
    /// browse button into view.</param>
    public override ValueTask FocusAsync(bool preventScroll)
    {
        if (Disabled || LabelTemplate is not null || HideLabel) return ValueTask.CompletedTask;

        return _labelRef.FocusAsync(preventScroll);
    }



    private bool _HasDescription => DescriptionTemplate is not null || Description.HasValue();

    private bool _HasErrorMessage => ErrorMessageTemplate is not null || ErrorMessage.HasValue();

    // The messages of the EditContext the error line shows (ShowValidationMessage), which only take it while the app
    // has no message of its own there. They mark nothing themselves: the EditContext already has.
    private string? _ShownValidationMessage => ShowValidationMessage && _HasErrorMessage is false ? FieldValidationMessage : null;

    // Whether the error line under the browse button is rendered, for the app's own message or for the EditContext's.
    private bool _HasErrorLine => _HasErrorMessage || _ShownValidationMessage is not null;

    // A rejection the app decided on its own, which the EditContext knows nothing about. A message is one: a field
    // that says what is wrong with its selection is a field saying the selection is wrong.
    protected override bool HasError => Invalid || _HasErrorMessage;

    // Whether ErrorMessageAriaLabel speaks for the rejection on screen: a template, which wins over a plain message
    // (see the markup) and is free to render anything at all, or the forced state without a message. A whitespace
    // label is no label - announcing it would leave the field sounding accepted.
    private bool _HasErrorAriaLabel => ErrorMessageAriaLabel.HasValue()
                                       && (ErrorMessageTemplate is not null || (Invalid && ErrorMessage.HasNoValue()));

    // What the live region of the error says, always matching what is on screen: a plain message is its own text,
    // while a template has none on this side of the DOM, so it is announced as "Invalid input" rather than left in
    // silence. The forced state is the one rejection only announced with a label of its own, its reason being
    // explained - and announced - elsewhere.
    private string? _ErrorLiveText => _HasErrorAriaLabel ? ErrorMessageAriaLabel
                                      : ErrorMessageTemplate is not null ? BitStrings.Current.InvalidInput
                                      : ErrorMessage.HasValue() ? ErrorMessage
                                      : null;

    // What describes the browse button, in the order the two sit under it: what is wrong with the selection first,
    // then the hint. A label stands in for an error template, which may well be a bare icon with no text to describe
    // the button with at all. The forced state's label gives way to a message of the EditContext on screen, which is
    // the text the reader can see.
    private string? _ButtonDescribedBy
    {
        get
        {
            return JoinTokenLists(
                _HasErrorAriaLabel && (_HasErrorMessage || _ShownValidationMessage is null) ? _ErrorLabelId
                    : _HasErrorLine ? _ErrorId
                    : null,
                _HasDescription ? _DescriptionId : null);
        }
    }

    // A read-only file input keeps showing its files but takes no new ones and gives none up, so it accepts no drop
    // or paste either.
    private bool _AllowsDrop => AllowDrop && ReadOnly is false;

    private bool _AllowsPaste => AllowPaste && ReadOnly is false;

    // The native file input of a read-only one is disabled as well, so that nothing reaches it from outside the
    // browse button either - a label of the app's own pointed at InputId opens no dialog.
    private bool _NativeInputDisabled => Disabled || ReadOnly;



    protected override string RootElementClass => "bit-fin";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(Variant switch
        {
            BitVariant.Fill => "bit-fin-fil",
            BitVariant.Outline => "bit-fin-otl",
            BitVariant.Text => "bit-fin-txt",
            // a drop zone is a surface to drop onto rather than the primary action of the page, so it
            // defaults to the outlined variant whose rule is what the dashed drop indicator is drawn on.
            _ => ShowDropZone ? "bit-fin-otl" : "bit-fin-fil"
        });

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default
        // from a choice: the public --bit-FileInput-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Color(Color, "bit-fin"));

        parts.Add(BitCssClasses.Size(Size, "bit-fin"));

        // the browse button is what carries the drop indicator, so a component rendered without one - hidden
        // or replaced by a LabelTemplate - needs the indicator drawn around itself instead of silently
        // accepting drops with nothing to show for it.
        parts.Add(LabelTemplate is not null || HideLabel, "bit-fin-nlb");

        parts.Add(ShowDropZone, "bit-fin-dzn");

        parts.Add(ReadOnly, "bit-fin-rdl");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override Task OnInitializedAsync()
    {
        InputId = $"FileInput-{UniqueId}-input";

        return base.OnInitializedAsync();
    }

    protected override async Task OnParametersSetAsync()
    {
        CascadingParameters?.UpdateParameters(this);

        // The live region of the error is only rendered for a file input that is wired to say something through it -
        // one whose ErrorMessage, ErrorMessageTemplate or ErrorMessageAriaLabel is written at all, even as a null for
        // now - so a form of plain file inputs does not carry an empty one per input. A label a BitParams hands down is
        // not written by the markup, yet it is said out of the region the moment Invalid turns on, so holding one wires
        // the file input too. Once there it stays, since it has to be on the page before the text meant to be
        // announced out of it.
        // A text a BitParams hands down before there is a region is held back until the region is on the page.
        _hasLiveRegion = _hasLiveRegion
                         || HasNotBeenSet(nameof(ErrorMessage)) is false
                         || HasNotBeenSet(nameof(ErrorMessageTemplate)) is false
                         || HasNotBeenSet(nameof(ErrorMessageAriaLabel)) is false
                         || HoldLiveText(_ErrorLiveText)
                         || ErrorMessageAriaLabel.HasValue();

        // A value the consumer emptied - a form reset, a model cleared after a save - clears the selection it stood
        // for. Any other value pushed in names files a browser cannot be handed from code, so it is left to the
        // selection, which writes its own back the next time it changes.
        if (TakePushedValue() && Value.HasNoValue() && _files.Count > 0)
        {
            await ClearSelectionAsync();
        }

        await base.OnParametersSetAsync();

        if (_dropZoneRef is null) return;

        await UpdateDropZone();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender is false)
        {
            await FocusAfterRemove();

            return;
        }

        _allowDrop = _AllowsDrop;
        _allowPaste = _AllowsPaste;
        _expandDirectories = Directory;
        _dragClass = GetDragClass();
        _dragStyle = Styles?.Dragging;
        _dropZoneSelector = DropZoneSelector;

        _dropZoneRef = await _js.BitFileInputSetupDragDrop(RootElement, _inputRef, _dragClass, _dragStyle,
                                                           _allowDrop, _allowPaste, _expandDirectories, _dropZoneSelector);

        if (IsDisposed)
        {
            // disposed while the setup was awaited, which found no drop zone to let go of yet: its listeners sit on the
            // document, and would outlive the component.
            await DisposeDropZoneAsync();

            return;
        }

        if (_dropZoneRef is null) return;

        // a parameter change that arrived while the setup was still awaiting found no drop zone to update yet,
        // so the drop zone is synchronized once more against the parameters as they stand now.
        await UpdateDropZone();
    }



    private string GetDragClass() => $"bit-fin-drg {Classes?.Dragging}".Trim();

    // the remove button the user pressed leaves the DOM along with its file, and the focus with it - a keyboard
    // user would be dropped back onto the document and have to tab through the page again to get back here.
    // So the removal remembers where it happened and the next render hands the focus to the button that took
    // that place, to the last one when the list got shorter, or back to the browse button when nothing is left.
    private async Task HandleRemoveClick(BitFileInputInfo file)
    {
        if (ReadOnly) return;

        var index = _files.IndexOf(file);

        await RemoveFile(file);

        if (IsDisposed) return;
        if (index < 0) return;

        _focusAfterRemoveIndex = index;
    }

    private async Task FocusAfterRemove()
    {
        if (_focusAfterRemoveIndex is null) return;

        var index = _focusAfterRemoveIndex.Value;

        _focusAfterRemoveIndex = null;

        try
        {
            if (ShowRemoveButton && Disabled is false && HideFileList is false &&
                FileViewTemplate is null && _files.Count > 0)
            {
                var target = _files[Math.Min(index, _files.Count - 1)];

                if (_removeRefs.TryGetValue(target.FileId, out var removeRef))
                {
                    await removeRef.FocusAsync();

                    return;
                }
            }

            if (LabelTemplate is null && HideLabel is false && Disabled is false)
            {
                await _labelRef.FocusAsync();
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
        catch (JSException) { } // the element may already be gone, which is not worth failing a render over
    }

    // the name without its extension, which is the part the file list is allowed to ellipsize.
    private static string GetFileStem(string name)
    {
        var extension = BitFileInputInfo.GetExtension(name);

        return extension.HasNoValue() ? name : name[..^extension.Length];
    }

    // the extension the file list renders unshrunk beside the stem, which together spell the name back out.
    private static string GetFileExtension(string name) => BitFileInputInfo.GetExtension(name);

    // the id of an invalid file's error message, which its remove button is described by.
    private string GetMessageId(BitFileInputInfo file) => $"FileInput-{UniqueId}-{file.FileId}-message";

    private async Task UpdateDropZone()
    {
        var dragClass = GetDragClass();
        var dragStyle = Styles?.Dragging;

        if (_allowDrop == _AllowsDrop && _allowPaste == _AllowsPaste && _expandDirectories == Directory &&
            _dragClass == dragClass && _dragStyle == dragStyle && _dropZoneSelector == DropZoneSelector) return;

        _allowDrop = _AllowsDrop;
        _allowPaste = _AllowsPaste;
        _expandDirectories = Directory;
        _dragClass = dragClass;
        _dragStyle = dragStyle;
        _dropZoneSelector = DropZoneSelector;

        try
        {
            await _dropZoneRef.InvokeVoidAsync("update", _allowDrop, _allowPaste, _expandDirectories, _dragClass, _dragStyle,
                                               _dropZoneSelector);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private static bool AllowsAllFileTypes(IReadOnlyCollection<string>? allowedExtensions)
    {
        return allowedExtensions is null
            || allowedExtensions.Count == 0
            || allowedExtensions.Any(ext => ext?.Trim() is "*" or "*.*" or "*/*");
    }

    private static IEnumerable<string> GetNormalizedExtensions(IReadOnlyCollection<string> allowedExtensions)
    {
        // an entry is either a MIME type (it contains a slash) or a file extension whose leading dot is optional.
        return allowedExtensions.Select(ext => ext?.Trim())
                                .Where(ext => ext.HasValue())
                                .Select(ext => ext!.Contains('/') || ext.StartsWith('.') ? ext : $".{ext}");
    }

    private string? GetAcceptValue()
    {
        if (Accept.HasValue()) return Accept;

        if (AllowsAllFileTypes(AllowedExtensions)) return null;

        var accept = string.Join(",", GetNormalizedExtensions(AllowedExtensions));

        return accept.HasValue() ? accept : null;
    }

    private static bool IsFileTypeNotAllowed(BitFileInputInfo file, string[]? allowedTypes)
    {
        // a null list means every file type is allowed.
        if (allowedTypes is null) return false;

        var extension = Path.GetExtension(file.Name);

        foreach (var entry in allowedTypes)
        {
            if (entry.Contains('/'))
            {
                if (file.ContentType.HasNoValue()) continue;

                if (entry.EndsWith("/*", StringComparison.Ordinal))
                {
                    // a wildcard MIME type like "image/*" matches every subtype of that group.
                    if (file.ContentType.StartsWith(entry[..^1], StringComparison.OrdinalIgnoreCase)) return false;
                }
                else if (entry.Equals(file.ContentType, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                continue;
            }

            // files without an extension can never match an extension entry.
            if (extension.HasNoValue()) continue;

            if (entry.Equals(extension, StringComparison.OrdinalIgnoreCase)) return false;
        }

        return true;
    }

    // two selections of the same file are indistinguishable by their name, size and last modified time,
    // which is as close to an identity as the browser exposes for a picked file. The folder a file came
    // from joins them, since a folder selection routinely holds the same name twice and two such files
    // are not the same file.
    private static string GetFileIdentity(BitFileInputInfo file)
    {
        return $"{file.RelativePath}|{file.Name}|{file.Size}|{file.LastModified}";
    }

    // the directory part of the relative path a folder selection reports, which is what the file item
    // prints beside the size; an ordinary selection reports no path at all and prints nothing.
    private static string GetFolder(BitFileInputInfo file)
    {
        if (file.RelativePath.HasNoValue()) return string.Empty;

        var index = file.RelativePath.LastIndexOf('/');

        return index <= 0 ? string.Empty : file.RelativePath[..index];
    }

    private BitIconInfo? GetFileIcon(BitFileInputInfo file)
    {
        if (FileIconSelector is not null) return FileIconSelector(file);

        return BitIconInfo.Bit(GetDefaultFileIconName(file));
    }

    // the extension is checked first, for the document families the MIME type cannot tell apart (an Office
    // document is a zip to the browser); for everything else the MIME type the browser reports decides,
    // falling back to a plain page when the browser hands a file over with no type at all.
    private static string GetDefaultFileIconName(BitFileInputInfo file)
    {
        var extension = Path.GetExtension(file.Name).ToLowerInvariant();

        switch (extension)
        {
            case ".doc" or ".docx" or ".odt" or ".rtf": return "WordDocument";
            case ".xls" or ".xlsx" or ".ods" or ".csv": return "ExcelDocument";
            case ".ppt" or ".pptx" or ".odp": return "PowerPointDocument";
            case ".zip" or ".rar" or ".7z" or ".tar" or ".gz": return "ZipFolder";
            case ".pdf": return "PDF";
        }

        var contentType = file.ContentType;

        if (contentType.HasValue())
        {
            if (contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return "FileImage";
            if (contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase)) return "Video";
            if (contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)) return "MusicInCollection";
            if (contentType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)) return "TextDocument";
        }

        return "Page";
    }

    private void ValidateFile(BitFileInputInfo file, string[]? allowedTypes)
    {
        if (MaxSize > 0 && file.Size > MaxSize)
        {
            file.IsValid = false;
            file.Message = MaxSizeErrorMessage ?? BitStrings.Current.FileTooLarge;
        }
        else if (MinSize > 0 && file.Size < MinSize)
        {
            file.IsValid = false;
            file.Message = MinSizeErrorMessage ?? BitStrings.Current.FileTooSmall;
        }
        else if (IsFileTypeNotAllowed(file, allowedTypes))
        {
            file.IsValid = false;
            file.Message = NotAllowedExtensionErrorMessage ?? BitStrings.Current.FileTypeNotAllowed;
        }
        else if (FileValidator is not null)
        {
            string? message;

            try
            {
                message = FileValidator(file);
            }
            catch (Exception ex)
            {
                // a throwing custom validator invalidates its own file instead of aborting the whole selection.
                message = ex.Message;
            }

            if (message.HasValue())
            {
                file.IsValid = false;
                file.Message = message;
            }
        }
    }

    private async Task HandleOnChange()
    {
        if (IsDisposed) return;

        // a read-only file input takes no new files, however they reached its native input.
        if (ReadOnly) return;

        if (Append is false)
        {
            _files.Clear();
            _removeRefs.Clear();
        }

        var newFiles = await _js.BitFileInputSetup(UniqueId, _inputRef, Append, ShowPreview, ReadImageDimensions);

        if (IsDisposed) return;

        // the allowed types are resolved once per selection instead of once per file,
        // since a folder selection can easily carry thousands of files.
        var allowedTypes = AllowsAllFileTypes(AllowedExtensions)
                            ? null
                            : GetNormalizedExtensions(AllowedExtensions).ToArray();

        foreach (var file in newFiles)
        {
            ValidateFile(file, allowedTypes);

            _files.Add(file);
        }

        ApplyListValidations();

        await InvokeChangeCallbacksAsync();
    }

    private void ApplyListValidations()
    {
        // the list level rules are re-evaluated from scratch so that files invalidated by a previous
        // evaluation can become valid again as soon as removals free up room or drop the original of a duplicate.
        for (var index = 0; index < _files.Count; index++)
        {
            var file = _files[index];

            file.Index = index;

            if (file.ListValidationFailed is false) continue;

            file.ListValidationFailed = false;
            file.IsValid = true;
            file.Message = null;
        }

        if (AllowDuplicates is false)
        {
            var knownFiles = new HashSet<string>(StringComparer.Ordinal);

            foreach (var file in _files)
            {
                // every file registers its identity, even an invalid one, so that a re-selection of a file
                // already in the list is caught no matter why that file is invalid.
                if (knownFiles.Add(GetFileIdentity(file))) continue;

                // a file that already failed a validation of its own keeps that message,
                // which would otherwise be lost as soon as the duplication is resolved.
                if (file.IsValid is false) continue;

                Invalidate(file, DuplicateErrorMessage ?? BitStrings.Current.FileAlreadySelected);
            }
        }

        var count = 0;
        var totalSize = 0L;

        foreach (var file in _files)
        {
            // only the files that are otherwise valid consume the budget of the list level limits.
            if (file.IsValid is false) continue;

            if (MaxCount > 0 && count >= MaxCount)
            {
                Invalidate(file, MaxCountErrorMessage ?? BitStrings.Current.TooManyFiles);
            }
            else if (MaxTotalSize > 0 && totalSize + file.Size > MaxTotalSize)
            {
                Invalidate(file, MaxTotalSizeErrorMessage ?? BitStrings.Current.FilesTooLarge);
            }
            else
            {
                count++;
                totalSize += file.Size;
            }
        }

        static void Invalidate(BitFileInputInfo file, string message)
        {
            file.ListValidationFailed = true;
            file.IsValid = false;
            file.Message = message;
        }
    }

    private async Task InvokeChangeCallbacksAsync()
    {
        Announce();

        await PublishNamesAsync(byUser: true);

        if (IsDisposed) return;

        await OnFilesChange.InvokeAsync([.. _files]);

        if (OnInvalid.HasDelegate is false) return;

        var invalidFiles = _files.Where(f => f.IsValid is false).ToArray();

        if (invalidFiles.Length == 0) return;

        await OnInvalid.InvokeAsync(invalidFiles);
    }

    /// <summary>
    /// Empties the file list and the native input behind it, announcing it when there was anything to clear.
    /// </summary>
    private async Task ClearSelectionAsync()
    {
        // clearing what is already empty changes nothing, so it is not worth an announcement - otherwise
        // every AutoReset browse would tell the screen reader that no file is selected before the dialog opens.
        var hadFiles = ClearFiles();

        await _js.BitFileInputReset(UniqueId, _inputRef);

        if (hadFiles)
        {
            Announce();
        }
    }

    // Empties the file list on this side, telling whether it held anything.
    private bool ClearFiles()
    {
        var hadFiles = _files.Count > 0;

        _files.Clear();
        _removeRefs.Clear();

        return hadFiles;
    }

    /// <summary>
    /// Writes the names of the valid files into the Value, telling the EditContext and the base OnChange only of a
    /// change the user made.
    /// </summary>
    private Task PublishNamesAsync(bool byUser)
    {
        var names = string.Join(",", _files.Where(f => f.IsValid).Select(f => f.Name));

        return PublishValueAsync(names.HasValue() ? names : null, notifyField: byUser, notifyChange: byUser);
    }

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out string? result, [NotNullWhen(false)] out string? parsingErrorMessage)
    {
        result = value;
        parsingErrorMessage = null;
        return true;
    }

    private void Announce()
    {
        var text = GetAnnouncementText();

        // screen readers skip a live region update that repeats the previous text verbatim,
        // so an invisible zero width space is alternated to make every update unique.
        _announcementMarker = !_announcementMarker;

        _announcement = text.HasValue() && _announcementMarker ? text + '\u200B' : text;
    }

    private string? GetAnnouncementText()
    {
        if (AnnouncementProvider is not null) return AnnouncementProvider(_files);

        if (_files.Count == 0) return "No file selected.";

        var invalidCount = _files.Count(f => f.IsValid is false);

        return $"{_files.Count} file{(_files.Count == 1 ? string.Empty : "s")} selected." +
               (invalidCount > 0 ? $" {invalidCount} of them invalid." : string.Empty);
    }

    private string GetFileElClass(bool isValid)
    {
        return isValid ? "bit-fin-vld" : "bit-fin-inv";
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        await base.DisposeAsync(disposing);

        await DisposeDropZoneAsync();

        try
        {
            await _js.BitFileInputClear(UniqueId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task DisposeDropZoneAsync()
    {
        if (_dropZoneRef is not { } dropZoneRef) return;

        _dropZoneRef = null;

        try
        {
            await dropZoneRef.InvokeVoidAsync("dispose");
            await dropZoneRef.DisposeAsync();
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
        catch (JSException ex)
        {
            // it seems it's safe to just ignore this exception here.
            // otherwise it will blow up the MAUI app in a page refresh for example.
            Console.WriteLine(ex.Message);
        }
    }
}
