namespace Bit.BlazorUI;

public class BitFileUploadClassStyles
{
    /// <summary>
    /// Custom CSS classes/styles for the root element of the BitFileUpload.
    /// </summary>
    public string? Root { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the root element while files are being dragged over the BitFileUpload.
    /// </summary>
    public string? Dragging { get; set; }

    /// <summary>
    /// Custom CSS classes/styles added on top of <see cref="Dragging"/> while the files dragged over the
    /// BitFileUpload are known to be turned away - a MIME type the AllowedExtensions rule does not accept,
    /// or more files than the MaxCount leaves room for.
    /// </summary>
    public string? DraggingRejected { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the browse button (label) of the BitFileUpload.
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the icon of the browse button of the BitFileUpload.
    /// </summary>
    public string? LabelIcon { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the description (hint) of the BitFileUpload.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the container of the error message of the BitFileUpload.
    /// The message in the row of a file is styled by <see cref="StatusMessage"/>.
    /// </summary>
    public string? ErrorMessageContainer { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the text of the error message of the BitFileUpload.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the file list container of the BitFileUpload.
    /// </summary>
    public string? FileList { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each file item of the BitFileUpload.
    /// </summary>
    public string? FileItem { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the image preview thumbnail of each file item of the BitFileUpload,
    /// and for the box that takes its place with a type glyph for a file that is not an image.
    /// </summary>
    public string? Preview { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the type glyph shown in place of the preview thumbnail
    /// of a file item that is not an image.
    /// </summary>
    public string? PreviewIcon { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the file name of each file item of the BitFileUpload.
    /// </summary>
    public string? FileName { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the file size of each file item of the BitFileUpload.
    /// </summary>
    public string? FileSize { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the upload percent indicator of each file item of the BitFileUpload.
    /// </summary>
    public string? Percentage { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the progress bar container of each file item of the BitFileUpload.
    /// </summary>
    public string? ProgressBarContainer { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the progress bar of each file item of the BitFileUpload.
    /// </summary>
    public string? ProgressBar { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the status message of each file item of the BitFileUpload.
    /// </summary>
    public string? StatusMessage { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the upload button of each file item of the BitFileUpload.
    /// </summary>
    public string? UploadButton { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the upload button icon of each file item of the BitFileUpload.
    /// </summary>
    public string? UploadIcon { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the pause button of each file item of the BitFileUpload.
    /// </summary>
    public string? PauseButton { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the pause button icon of each file item of the BitFileUpload.
    /// </summary>
    public string? PauseIcon { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the cancel button of each file item of the BitFileUpload.
    /// </summary>
    public string? CancelButton { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the cancel button icon of each file item of the BitFileUpload.
    /// </summary>
    public string? CancelIcon { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the remove button of each file item of the BitFileUpload.
    /// </summary>
    public string? RemoveButton { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the remove button icon of each file item of the BitFileUpload.
    /// </summary>
    public string? RemoveIcon { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the container of the spinner that takes the place of the remove button
    /// of a file item while that file is being removed from the server.
    /// </summary>
    public string? RemoveSpinnerContainer { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the spinner that takes the place of the remove button of a file item
    /// while that file is being removed from the server.
    /// </summary>
    public string? RemoveSpinner { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the container of the batch action buttons of the BitFileUpload.
    /// </summary>
    public string? BatchActions { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each batch action button ("Upload all", "Cancel all", "Clear") of the BitFileUpload.
    /// </summary>
    public string? BatchActionButton { get; set; }
}
