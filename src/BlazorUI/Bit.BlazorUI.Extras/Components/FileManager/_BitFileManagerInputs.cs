using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.BlazorUI;

// The two hidden file inputs of a BitFileManager that uploads (BL-56 §8): one picks files, the other a folder, and the second
// also takes the files dropped onto the file manager's body (its DropZoneSelector) and pasted into it, folders included. They
// are drawn only when what they are given changes, not with every render of the file manager, which draws itself on every
// key that moves its selection.
internal sealed class _BitFileManagerInputs : ComponentBase
{
    private string? _accept;
    private string? _zone;
    private bool _busy;
    private bool _drops;
    private bool _drawn;

    private EventCallback<BitFileInputInfo[]> _onFiles;
    private EventCallback<BitFileInputInfo[]> _onFolder;

    // Hidden: neither the inputs nor their lists are seen or reached; their root is a drop zone of its own that nothing can
    // reach either.
    private static readonly BitFileInputClassStyles _hidden = new() { Root = "display:none" };



    // The types the files' picker offers.
    [Parameter] public string? Accept { get; set; }

    // Whether the inputs take no files (read-only): an upload reads the ones they hold, which another selection would replace.
    [Parameter] public bool Busy { get; set; }

    // Whether files dropped or pasted onto the zone are taken.
    [Parameter] public bool Drops { get; set; }

    // The file manager the inputs hand their files to.
    [Parameter] public BitFileManager? Manager { get; set; }

    // The selector of the zone: the file manager's body.
    [Parameter] public string? Zone { get; set; }



    protected override void OnParametersSet()
    {
        if (Manager is not { } manager || _onFiles.HasDelegate) return;

        _onFiles = EventCallback.Factory.Create<BitFileInputInfo[]>(manager, files => manager.OnFilesPickedAsync(folder: false, files));
        _onFolder = EventCallback.Factory.Create<BitFileInputInfo[]>(manager, files => manager.OnFilesPickedAsync(folder: true, files));
    }

    protected override bool ShouldRender() =>
        _drawn is false || _accept != Accept || _zone != Zone || _busy != Busy || _drops != Drops;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        _drawn = true;
        _accept = Accept;
        _zone = Zone;
        _busy = Busy;
        _drops = Drops;

        if (Manager is not { } manager) return;

        builder.OpenComponent<BitFileInput>(0);
        builder.AddComponentParameter(1, nameof(BitFileInput.Multiple), true);
        builder.AddComponentParameter(2, nameof(BitFileInput.Accept), Accept);
        builder.AddComponentParameter(3, nameof(BitFileInput.AllowDrop), false);
        builder.AddComponentParameter(4, nameof(BitFileInput.AllowPaste), false);
        builder.AddComponentParameter(5, nameof(BitFileInput.HideLabel), true);
        builder.AddComponentParameter(6, nameof(BitFileInput.HideFileList), true);
        builder.AddComponentParameter(7, nameof(BitFileInput.Styles), _hidden);
        builder.AddComponentParameter(8, nameof(BitFileInput.OnFilesChange), _onFiles);
        builder.AddComponentParameter(9, nameof(BitFileInput.ReadOnly), Busy);
        builder.AddComponentReferenceCapture(10, input => manager.FilesInput = (BitFileInput)input);
        builder.CloseComponent();

        builder.OpenComponent<BitFileInput>(11);
        builder.AddComponentParameter(12, nameof(BitFileInput.Multiple), true);
        builder.AddComponentParameter(13, nameof(BitFileInput.Directory), true);
        builder.AddComponentParameter(14, nameof(BitFileInput.AllowDrop), Drops);
        builder.AddComponentParameter(15, nameof(BitFileInput.AllowPaste), Drops);
        builder.AddComponentParameter(16, nameof(BitFileInput.DropZoneSelector), Zone);
        builder.AddComponentParameter(17, nameof(BitFileInput.HideLabel), true);
        builder.AddComponentParameter(18, nameof(BitFileInput.HideFileList), true);
        builder.AddComponentParameter(19, nameof(BitFileInput.Styles), _hidden);
        builder.AddComponentParameter(20, nameof(BitFileInput.OnFilesChange), _onFolder);
        builder.AddComponentParameter(21, nameof(BitFileInput.ReadOnly), Busy);
        builder.AddComponentReferenceCapture(22, input => manager.FolderInput = (BitFileInput)input);
        builder.CloseComponent();
    }
}
