namespace Bit.BlazorUI;

// The kind of an item of a BitFileManager, which decides its icon and its Type column (BL-56 §4).
internal enum _BitFileManagerKind : byte
{
    Folder,
    Image,
    Video,
    Audio,
    Pdf,
    Text,
    Code,
    Archive,
    Document,
    Spreadsheet,
    Presentation,
    Other
}

// Reads the kind of an item off its content type or its name. The extension is read first for the families a content
// type does not tell apart (an Office document is a zip to a browser, a CSV is text) - the order BitFileInput and
// BitFileUpload pick their icons in - then the content type the provider states, then the extension again for the rest.
internal static class _BitFileManagerKinds
{
    // The glyphs, as classes: the package's own subset (fabric.mdl2.bit.blazoui.extras.filemanager.scss) draws each of them, so they show
    // without Bit.BlazorUI.Icons, and the core's class beside it lets an icon set (bit-icons="fluent") draw its own: a
    // folder filled where it has one, and for a file the icon BitFileInput and BitFileUpload draw for the same kind.
    private const string FolderIcon = "bit-flm-ico bit-flm-fld bit-icon bit-icon-filled bit-icon--FabricFolder bit-icon-ex bit-icon-ex--FabricFolder";

    internal static _BitFileManagerKind Of(BitFileManagerItem item)
    {
        if (item.IsFolder) return _BitFileManagerKind.Folder;

        var extension = Extension(item.Name);

        switch (extension)
        {
            case "doc" or "docx" or "odt" or "rtf": return _BitFileManagerKind.Document;
            case "xls" or "xlsx" or "ods" or "csv": return _BitFileManagerKind.Spreadsheet;
            case "ppt" or "pptx" or "odp": return _BitFileManagerKind.Presentation;
            case "zip" or "rar" or "7z" or "tar" or "gz" or "tgz" or "bz2" or "xz": return _BitFileManagerKind.Archive;
            case "pdf": return _BitFileManagerKind.Pdf;
        }

        if (item.ContentType is { Length: > 0 } type)
        {
            if (type.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return _BitFileManagerKind.Image;
            if (type.StartsWith("video/", StringComparison.OrdinalIgnoreCase)) return _BitFileManagerKind.Video;
            if (type.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)) return _BitFileManagerKind.Audio;
            if (type.Equals("application/pdf", StringComparison.OrdinalIgnoreCase)) return _BitFileManagerKind.Pdf;
        }

        switch (extension)
        {
            case "png" or "jpg" or "jpeg" or "gif" or "webp" or "svg" or "bmp" or "ico" or "avif" or "heic" or "tif" or "tiff":
                return _BitFileManagerKind.Image;
            case "mp4" or "webm" or "mov" or "avi" or "mkv" or "m4v" or "wmv":
                return _BitFileManagerKind.Video;
            case "mp3" or "wav" or "ogg" or "flac" or "m4a" or "aac" or "opus" or "wma":
                return _BitFileManagerKind.Audio;
            case "cs" or "razor" or "cshtml" or "js" or "mjs" or "ts" or "tsx" or "jsx" or "json" or "html" or "htm" or "css" or
                 "scss" or "xml" or "xaml" or "csproj" or "props" or "targets" or "sln" or "slnx" or "py" or "go" or "rs" or
                 "java" or "kt" or "c" or "cpp" or "h" or "hpp" or "swift" or "php" or "rb" or "sql" or "sh" or "ps1" or "bat" or
                 "yaml" or "yml" or "toml" or "ini" or "config":
                return _BitFileManagerKind.Code;
            case "txt" or "md" or "log" or "text":
                return _BitFileManagerKind.Text;
        }

        if (item.ContentType is { Length: > 0 } text && text.StartsWith("text/", StringComparison.OrdinalIgnoreCase))
        {
            return _BitFileManagerKind.Text;
        }

        return _BitFileManagerKind.Other;
    }

    internal static string Icon(_BitFileManagerKind kind) => kind switch
    {
        _BitFileManagerKind.Folder => FolderIcon,
        _BitFileManagerKind.Image => "bit-flm-ico bit-icon bit-icon--Photo2 bit-icon-ex bit-icon-ex--Photo2",
        _BitFileManagerKind.Video => "bit-flm-ico bit-icon bit-icon--Video bit-icon-ex bit-icon-ex--Video",
        _BitFileManagerKind.Audio => "bit-flm-ico bit-icon bit-icon--MusicInCollection bit-icon-ex bit-icon-ex--MusicInCollection",
        _BitFileManagerKind.Pdf => "bit-flm-ico bit-icon bit-icon--PDF bit-icon-ex bit-icon-ex--PDF",
        _BitFileManagerKind.Text => "bit-flm-ico bit-icon bit-icon--TextDocument bit-icon-ex bit-icon-ex--TextDocument",
        _BitFileManagerKind.Code => "bit-flm-ico bit-icon bit-icon--FileCode bit-icon-ex bit-icon-ex--FileCode",
        _BitFileManagerKind.Archive => "bit-flm-ico bit-icon bit-icon--ZipFolder bit-icon-ex bit-icon-ex--ZipFolder",
        _BitFileManagerKind.Document => "bit-flm-ico bit-icon bit-icon--WordDocument bit-icon-ex bit-icon-ex--WordDocument",
        _BitFileManagerKind.Spreadsheet => "bit-flm-ico bit-icon bit-icon--ExcelDocument bit-icon-ex bit-icon-ex--ExcelDocument",
        _BitFileManagerKind.Presentation => "bit-flm-ico bit-icon bit-icon--PowerPointDocument bit-icon-ex bit-icon-ex--PowerPointDocument",
        _ => "bit-flm-ico bit-icon bit-icon--Page bit-icon-ex bit-icon-ex--Page"
    };

    // The words of the Type column: the kind's, or for a kind the table does not know its extension ("PSD file").
    internal static string Type(_BitFileManagerKind kind, string name, BitFileManagerStrings words) => kind switch
    {
        _BitFileManagerKind.Folder => words.KindFolder,
        _BitFileManagerKind.Image => words.KindImage,
        _BitFileManagerKind.Video => words.KindVideo,
        _BitFileManagerKind.Audio => words.KindAudio,
        _BitFileManagerKind.Pdf => words.KindPdf,
        _BitFileManagerKind.Text => words.KindText,
        _BitFileManagerKind.Code => words.KindCode,
        _BitFileManagerKind.Archive => words.KindArchive,
        _BitFileManagerKind.Document => words.KindDocument,
        _BitFileManagerKind.Spreadsheet => words.KindSpreadsheet,
        _BitFileManagerKind.Presentation => words.KindPresentation,
        _ => Extension(name) is { Length: > 0 } extension
                 ? string.Format(System.Globalization.CultureInfo.CurrentCulture, words.KindFileWithExtension, extension.ToUpperInvariant())
                 : words.KindFile
    };

    // Whether the details pane previews an item of the kind (BL-56 §5): an image, a PDF, text or code, a sound or a video.
    internal static bool Previews(_BitFileManagerKind kind) => kind is _BitFileManagerKind.Image or _BitFileManagerKind.Pdf or
        _BitFileManagerKind.Text or _BitFileManagerKind.Code or _BitFileManagerKind.Audio or _BitFileManagerKind.Video;

    // An address from the provider (a thumbnail, a content's Url) as the file manager may write it into a src (BL-56 §5): an
    // http, https or blob one, or a relative one, which the browser resolves against the page; null for every other scheme
    // (javascript:, data:, vbscript:). An address holding a control character is refused outright: a browser drops a tab
    // or a line break anywhere inside one, so "java&#9;script:" is javascript: to it.
    internal static string? SafeUrl(string? url)
    {
        if (url is null) return null;

        var trimmed = url.Trim();
        if (trimmed.Length == 0) return null;

        foreach (var c in trimmed)
        {
            if (char.IsControl(c)) return null;
        }

        // The text before the first colon is a scheme only when no slash, question mark or hash comes before it.
        var colon = trimmed.IndexOf(':');
        if (colon < 0) return trimmed;

        var delimiter = trimmed.IndexOfAny(['/', '?', '#']);
        if (delimiter >= 0 && delimiter < colon) return trimmed;

        var scheme = trimmed.AsSpan(0, colon);
        return scheme.Equals("http", StringComparison.OrdinalIgnoreCase) ||
               scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ||
               scheme.Equals("blob", StringComparison.OrdinalIgnoreCase)
            ? trimmed
            : null;
    }

    // The extension of a name, in lower case and without its dot; empty for none, and for a name that only starts with a
    // dot (".gitignore"), whose dot does not start an extension.
    internal static string Extension(string name)
    {
        var dot = name.LastIndexOf('.');
        return dot > 0 && dot < name.Length - 1 ? name[(dot + 1)..].ToLowerInvariant() : string.Empty;
    }
}
