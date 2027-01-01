namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.BlockEditor;

public partial class BitBlockEditorDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "BlockTypes",
            Type = "IEnumerable<BitBlockType>?",
            DefaultValue = "null",
            Description = "The app's own block types, added to the built-in ones (BitBlockTypes): paragraph, heading, listItem, quote, code, image and divider. A type named as a built-in replaces it.",
            LinkType = LinkType.Link,
            Href = "#block-type",
        },
        new()
        {
            Name = "Classes",
            Type = "BitBlockEditorClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the editor.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "ErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "The message shown under the editor when its content was rejected. It marks the editor invalid, describes the editor for screen readers and is announced as it appears. Inside an EditForm, ShowValidationMessage shows the messages of the cascading EditContext in this same place while it is not set.",
        },
        new()
        {
            Name = "Invalid",
            Type = "bool",
            DefaultValue = "false",
            Description = "Marks the content as invalid (error border and aria-invalid) for a rejection that does not come from the cascading EditContext.",
        },
        new()
        {
            Name = "Label",
            Type = "string?",
            DefaultValue = "null",
            Description = "The label shown above the editor, which names it for screen readers. Without one, the editor is named by the Document string.",
        },
        new()
        {
            Name = "MaxImageSize",
            Type = "long",
            DefaultValue = "10485760",
            Description = "The largest image file, in bytes, the editor takes from an upload, a paste or a drop (10 MB by default). Zero or a negative value restores the default.",
        },
        new()
        {
            Name = "OnImageUpload",
            Type = "Func<BitRichTextEditorImageUpload, Task<string?>>?",
            DefaultValue = "null",
            Description = "Stores an image file the user uploads, pastes or drops (its name, content type and bytes), and returns the address the image block shows it from. Without one, the image goes into the document itself as a data URL. A null or empty address, or an exception, fails the image, which the editor says.",
        },
        new()
        {
            Name = "Placeholder",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text shown in an empty document's first block, until something is typed into it.",
        },
        new()
        {
            Name = "ShowValidationMessage",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the messages the cascading EditContext holds for the bound field under the editor, where ErrorMessage goes, so an EditForm needs no ValidationMessage component beside the editor. The editor references them through aria-describedby, so they are read out whenever the focus enters it; they are not announced as they appear, since a submit validates every field at once. An ErrorMessage of the app's own wins the place while it is set.",
        },
        new()
        {
            Name = "Strings",
            Type = "BitBlockEditorStrings?",
            DefaultValue = "null",
            Description = "The words of the editor that screen readers read out, in English by default: the name of each block's text, the document's name and the announcements.",
            LinkType = LinkType.Link,
            Href = "#strings",
        },
        new()
        {
            Name = "Styles",
            Type = "BitBlockEditorClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the editor.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "CanRedo",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether there is a change taken back to put back.",
        },
        new()
        {
            Name = "CanUndo",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether there is a change to take back.",
        },
        new()
        {
            Name = "Document",
            Type = "BitBlockDocument",
            DefaultValue = "",
            Description = "The document the editor shows: the bound value as the editor holds it, every formatted text in its canonical form, with a paragraph to type in after a last block that holds no text.",
        },
        new()
        {
            Name = "ExecuteCommandAsync",
            Type = "Func<BitBlockEditorCommand, string?, Task>",
            DefaultValue = "",
            Description = "Runs a command on the block that holds the caret, or the last one that held it: an inline command (Bold, Italic, Highlight, ...) on the text selected in it, CreateLink with the address, TurnInto and InsertBlock with the type (heading:2, listItem:task, code:csharp, divider, ...), MoveUp, MoveDown, Indent, Outdent, Duplicate, Delete, Undo and Redo with nothing. While blocks are selected, the block commands act on them.",
            LinkType = LinkType.Link,
            Href = "#command-enum",
        },
        new()
        {
            Name = "RedoAsync",
            Type = "Func<Task>",
            DefaultValue = "",
            Description = "Puts back the last change taken back.",
        },
        new()
        {
            Name = "UndoAsync",
            Type = "Func<Task>",
            DefaultValue = "",
            Description = "Takes back the last change: a run of typing, or one command, shortcut or paste.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "class-styles",
            Title = "BitBlockEditorClassStyles",
            Parameters =
            [
                new() { Name = "Root", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the root element of the BitBlockEditor." },
                new() { Name = "Label", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the label of the BitBlockEditor." },
                new() { Name = "Document", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the element holding the blocks of the BitBlockEditor." },
                new() { Name = "ErrorMessage", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the error message (the ErrorMessage parameter) of the BitBlockEditor." },
                new() { Name = "Block", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each block: the shell holding its marker, its text or view, and its children." },
                new() { Name = "Text", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the editable text of each text and code block." },
                new() { Name = "Marker", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the marker before a list item: its bullet, its number or its task checkbox." },
                new() { Name = "Children", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the element holding the children of a nesting block." },
                new() { Name = "Toolbar", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the toolbar shown over selected text." },
                new() { Name = "ToolbarButton", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each button of the toolbar." },
                new() { Name = "LinkPanel", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the panel that asks for a link's address." },
                new() { Name = "SelectedBlock", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each selected block, added to its Block ones." },
                new() { Name = "DraggedBlock", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the block the pointer drags, added to its Block ones while it is dragged." },
                new() { Name = "Handle", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the button beside each block that selects it and opens the block menu." },
                new() { Name = "Menu", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the block menu." },
                new() { Name = "MenuItem", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each item of the block menu." },
                new() { Name = "SlashMenu", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the slash menu: the filter box and the list of block types a slash typed in a text opens." },
                new() { Name = "ImagePanel", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the panel that edits an image: its address, its upload, its alternative text, its caption and its width." },
            ]
        },
        new()
        {
            Id = "strings",
            Title = "BitBlockEditorStrings",
            Parameters =
            [
                new() { Name = "Document", Type = "string", DefaultValue = "\"Document\"", Description = "The name of the editor when it has no Label." },
                new() { Name = "BlockPosition", Type = "string", DefaultValue = "\"{0}, block {1} of {2}\"", Description = "The name of each block's text: its type ({0}), its position ({1}) and how many blocks there are ({2})." },
                new() { Name = "NestedBlockPosition", Type = "string", DefaultValue = "\"{0}, level {1}, block {2} of {3}\"", Description = "The name of the text of a block nested in another: its type ({0}), how deep it is ({1}), its position ({2}) and how many blocks there are ({3})." },
                new() { Name = "Paragraph", Type = "string", DefaultValue = "\"Paragraph\"", Description = "A paragraph." },
                new() { Name = "Heading", Type = "string", DefaultValue = "\"Heading {0}\"", Description = "A heading, with its level ({0}); also the placeholder of an empty heading." },
                new() { Name = "BulletItem", Type = "string", DefaultValue = "\"Bulleted list item\"", Description = "An item of a bulleted list." },
                new() { Name = "NumberedItem", Type = "string", DefaultValue = "\"Numbered list item\"", Description = "An item of a numbered list." },
                new() { Name = "TaskItem", Type = "string", DefaultValue = "\"Task\"", Description = "An item of a task list." },
                new() { Name = "TaskDone", Type = "string", DefaultValue = "\"Done\"", Description = "The checkbox of a task." },
                new() { Name = "Quote", Type = "string", DefaultValue = "\"Quote\"", Description = "A quote." },
                new() { Name = "Code", Type = "string", DefaultValue = "\"Code\"", Description = "A block of code." },
                new() { Name = "CodeLanguage", Type = "string", DefaultValue = "\"Code, {0}\"", Description = "A block of code with its language ({0})." },
                new() { Name = "Image", Type = "string", DefaultValue = "\"Image\"", Description = "An image." },
                new() { Name = "Divider", Type = "string", DefaultValue = "\"Divider\"", Description = "A divider." },
                new() { Name = "EmptyBlock", Type = "string", DefaultValue = "\"Empty\"", Description = "The name of a block with no text while blocks are selected, unless it shows a placeholder." },
                new() { Name = "UnknownBlock", Type = "string", DefaultValue = "\"Unsupported block: {0}\"", Description = "A block whose type the editor does not know ({0}), kept and shown read-only." },
                new() { Name = "TurnedInto", Type = "string", DefaultValue = "\"Turned into {0}\"", Description = "What is announced when a block turns into another type ({0})." },
                new() { Name = "TextFormatting", Type = "string", DefaultValue = "\"Text formatting\"", Description = "The name of the toolbar shown over selected text." },
                new() { Name = "Bold", Type = "string", DefaultValue = "\"Bold\"", Description = "The toolbar button that makes text bold." },
                new() { Name = "Italic", Type = "string", DefaultValue = "\"Italic\"", Description = "The toolbar button that makes text italic." },
                new() { Name = "Underline", Type = "string", DefaultValue = "\"Underline\"", Description = "The toolbar button that underlines text." },
                new() { Name = "StrikeThrough", Type = "string", DefaultValue = "\"Strikethrough\"", Description = "The toolbar button that strikes text through." },
                new() { Name = "InlineCode", Type = "string", DefaultValue = "\"Inline code\"", Description = "The toolbar button that makes text inline code." },
                new() { Name = "Highlight", Type = "string", DefaultValue = "\"Highlight\"", Description = "The toolbar button that highlights text." },
                new() { Name = "Subscript", Type = "string", DefaultValue = "\"Subscript\"", Description = "The toolbar button that lowers text." },
                new() { Name = "Superscript", Type = "string", DefaultValue = "\"Superscript\"", Description = "The toolbar button that raises text." },
                new() { Name = "Link", Type = "string", DefaultValue = "\"Link\"", Description = "The toolbar button that links text, and the name of the panel it opens." },
                new() { Name = "ClearFormatting", Type = "string", DefaultValue = "\"Clear formatting\"", Description = "The toolbar button that takes every mark off text." },
                new() { Name = "LinkAddress", Type = "string", DefaultValue = "\"Link address\"", Description = "The field of the link panel that takes the address." },
                new() { Name = "LinkInvalid", Type = "string", DefaultValue = "\"Enter a web, email or phone address.\"", Description = "What the link panel says of an address the editor would not keep." },
                new() { Name = "ApplyLink", Type = "string", DefaultValue = "\"Apply\"", Description = "The link panel's button that links the text." },
                new() { Name = "RemoveLink", Type = "string", DefaultValue = "\"Remove link\"", Description = "The link panel's button that takes the link off." },
                new() { Name = "Cancel", Type = "string", DefaultValue = "\"Cancel\"", Description = "The link panel's button that closes it without a change." },
                new() { Name = "BlockHandle", Type = "string", DefaultValue = "\"Actions for {0}\"", Description = "The button beside each block that selects it and opens the block menu, with the name of the block's text ({0})." },
                new() { Name = "BlockMenu", Type = "string", DefaultValue = "\"Block actions\"", Description = "The name of the block menu." },
                new() { Name = "HandleTip", Type = "string", DefaultValue = "\"Drag to move, click for actions\"", Description = "The tooltip of the button beside each block, which the pointer drags the block by and clicks for its menu." },
                new() { Name = "TurnIntoGroup", Type = "string", DefaultValue = "\"Turn into\"", Description = "The group of the block menu that turns the selected blocks into another type." },
                new() { Name = "BulletList", Type = "string", DefaultValue = "\"Bulleted list\"", Description = "The block menu's item that turns blocks into items of a bulleted list." },
                new() { Name = "NumberedList", Type = "string", DefaultValue = "\"Numbered list\"", Description = "The block menu's item that turns blocks into items of a numbered list." },
                new() { Name = "TaskList", Type = "string", DefaultValue = "\"Task list\"", Description = "The block menu's item that turns blocks into tasks." },
                new() { Name = "Duplicate", Type = "string", DefaultValue = "\"Duplicate\"", Description = "The block menu's item that copies the selected blocks to right after them." },
                new() { Name = "MoveUp", Type = "string", DefaultValue = "\"Move up\"", Description = "The block menu's item that moves the selected blocks up." },
                new() { Name = "MoveDown", Type = "string", DefaultValue = "\"Move down\"", Description = "The block menu's item that moves the selected blocks down." },
                new() { Name = "Delete", Type = "string", DefaultValue = "\"Delete\"", Description = "The block menu's item that deletes the selected blocks." },
                new() { Name = "BlockCount", Type = "string", DefaultValue = "\"{0} blocks\"", Description = "How several blocks are named in what is announced, with their number ({0}); one block is named by its type." },
                new() { Name = "Selected", Type = "string", DefaultValue = "\"{0} selected\"", Description = "What is announced when blocks are selected ({0})." },
                new() { Name = "SelectionCleared", Type = "string", DefaultValue = "\"Selection cleared\"", Description = "What is announced when the selection of blocks is cleared." },
                new() { Name = "Moved", Type = "string", DefaultValue = "\"Moved {0} to position {1} of {2}\"", Description = "What is announced when blocks move ({0}), where the first of them is now ({1}) and how many blocks there are ({2})." },
                new() { Name = "Indented", Type = "string", DefaultValue = "\"Indented {0}\"", Description = "What is announced when blocks are nested under the block before them ({0})." },
                new() { Name = "Outdented", Type = "string", DefaultValue = "\"Outdented {0}\"", Description = "What is announced when blocks come out of their parent ({0})." },
                new() { Name = "Duplicated", Type = "string", DefaultValue = "\"Duplicated {0}\"", Description = "What is announced when blocks are copied ({0})." },
                new() { Name = "Deleted", Type = "string", DefaultValue = "\"Deleted {0}\"", Description = "What is announced when blocks are deleted ({0})." },
                new() { Name = "PickedUp", Type = "string", DefaultValue = "\"Picked up {0}\"", Description = "What is announced when the pointer picks a block up by its handle ({0})." },
                new() { Name = "PutBack", Type = "string", DefaultValue = "\"{0} put back\"", Description = "What is announced when a block dragged by the pointer goes back where it was: Escape, or a release outside the document ({0})." },
                new() { Name = "SlashMenu", Type = "string", DefaultValue = "\"Block types\"", Description = "The name of the slash menu's filter box and of its list of block types." },
                new() { Name = "SlashPlaceholder", Type = "string", DefaultValue = "\"Filter block types…\"", Description = "What the slash menu's filter box shows while it is empty." },
                new() { Name = "SlashNoResults", Type = "string", DefaultValue = "\"No matching block type\"", Description = "What the slash menu says when no block type matches its filter." },
                new() { Name = "Inserted", Type = "string", DefaultValue = "\"Inserted {0}\"", Description = "What is announced when the slash menu inserts a block, with its type ({0})." },
                new() { Name = "AddImage", Type = "string", DefaultValue = "\"Add an image\"", Description = "The button an image with no address shows, which opens the image panel." },
                new() { Name = "EditImage", Type = "string", DefaultValue = "\"Edit image\"", Description = "The block menu's item that opens the image panel on a selected image." },
                new() { Name = "ImageAddress", Type = "string", DefaultValue = "\"Image address\"", Description = "The field of the image panel that takes the image's address." },
                new() { Name = "ImageAlt", Type = "string", DefaultValue = "\"Alternative text\"", Description = "The field of the image panel that takes the image's alternative text." },
                new() { Name = "ImageCaption", Type = "string", DefaultValue = "\"Caption\"", Description = "The field of the image panel that takes the caption shown under the image." },
                new() { Name = "ImageWidth", Type = "string", DefaultValue = "\"Width in pixels\"", Description = "The field of the image panel that takes the image's width." },
                new() { Name = "UploadImage", Type = "string", DefaultValue = "\"Upload an image\"", Description = "The image panel's button that picks an image file to upload." },
                new() { Name = "ApplyImage", Type = "string", DefaultValue = "\"Apply\"", Description = "The image panel's button that applies what it holds to the image." },
                new() { Name = "ImageInvalid", Type = "string", DefaultValue = "\"Enter the web address of an image, or upload one.\"", Description = "What the image panel says of an address the editor would not show." },
                new() { Name = "ImageTooLarge", Type = "string", DefaultValue = "\"\\\"{0}\\\" is larger than {1}.\"", Description = "What is said of an image file larger than MaxImageSize, with its name ({0}) and the limit ({1})." },
                new() { Name = "ImageUnsupported", Type = "string", DefaultValue = "\"\\\"{0}\\\" is not a PNG, JPEG, GIF, WebP or SVG image.\"", Description = "What is said of a file that is not an image the editor takes ({0})." },
                new() { Name = "ImageUploadFailed", Type = "string", DefaultValue = "\"Uploading \\\"{0}\\\" failed.\"", Description = "What is said when OnImageUpload failed or gave no address ({0})." },
                new() { Name = "ImageUploading", Type = "string", DefaultValue = "\"Uploading \\\"{0}\\\"…\"", Description = "What is announced as an image starts uploading ({0})." },
                new() { Name = "ImageAdded", Type = "string", DefaultValue = "\"Image added\"", Description = "What is announced when an image is added to the document." },
                new() { Name = "ImageUpdated", Type = "string", DefaultValue = "\"Image updated\"", Description = "What is announced when the image panel changes an image." },
            ]
        },
        new()
        {
            Id = "block-document",
            Title = "BitBlockDocument",
            Description = "An immutable document of blocks. Two documents are equal when their blocks are.",
            Parameters =
            [
                new() { Name = "Blocks", Type = "IReadOnlyList<BitBlock>", DefaultValue = "", Description = "The top-level blocks, in order.", LinkType = LinkType.Link, Href = "#block" },
                new() { Name = "Empty", Type = "BitBlockDocument", DefaultValue = "", Description = "A document with no blocks (static)." },
                new() { Name = "ToJson / FromJson", Type = "string", DefaultValue = "", Description = "The lossless JSON form, the one to store: { \"v\": 1, \"blocks\": [...] }." },
                new() { Name = "ToMarkdown / FromMarkdown", Type = "string", DefaultValue = "", Description = "Markdown with GitHub's task lists and the emphasis extensions. An image's width, an empty paragraph and a line break in a heading are what Markdown cannot say." },
                new() { Name = "ToHtml / FromHtml", Type = "string", DefaultValue = "", Description = "The markup a BitRichTextEditor stores, sanitized. Reading takes any HTML: what has no block becomes a paragraph of its text." },
            ]
        },
        new()
        {
            Id = "block",
            Title = "BitBlock",
            Description = "One block of a document, immutable: change it with with or WithProp.",
            Parameters =
            [
                new() { Name = "Id", Type = "string", DefaultValue = "a new random id", Description = "Unique in the document and kept through every edit of the block." },
                new() { Name = "Type", Type = "string", DefaultValue = "", Description = "The name of the block's type: paragraph, heading, listItem, quote, code, image, divider or an app's own." },
                new() { Name = "Text", Type = "string", DefaultValue = "\"\"", Description = "Inline HTML of b, i, s, code, a href, sub, sup, mark, ins and br for a text type; plain text for code; nothing for an atom." },
                new() { Name = "Props", Type = "IReadOnlyDictionary<string, string>", DefaultValue = "empty", Description = "The block's settings, as strings: a heading's level (1-6), a list item's style (bullet, ordered, task) and checked, code's language, an image's src, alt, width and caption." },
                new() { Name = "Children", Type = "IReadOnlyList<BitBlock>", DefaultValue = "empty", Description = "The blocks nested under it, for a type that nests (a list item)." },
            ]
        },
        new()
        {
            Id = "block-type",
            Title = "BitBlockType",
            Description = "A type of block. The built-ins are in BitBlockTypes.",
            Parameters =
            [
                new() { Name = "Name", Type = "string", DefaultValue = "", Description = "The name a block's Type refers to it by." },
                new() { Name = "Kind", Type = "BitBlockKind", DefaultValue = "", Description = "What a block of the type holds as its text.", LinkType = LinkType.Link, Href = "#kind-enum" },
                new() { Name = "Nests", Type = "bool", DefaultValue = "false", Description = "Whether a block of the type may hold children." },
                new() { Name = "SlashLabel", Type = "string?", DefaultValue = "null", Description = "The words the slash menu offers the type under." },
                new() { Name = "SlashKeywords", Type = "string?", DefaultValue = "null", Description = "More words the slash menu finds the type by." },
                new() { Name = "Icon", Type = "RenderFragment?", DefaultValue = "null", Description = "A small decorative glyph the slash menu shows before the type's SlashLabel, drawn in the menu's text color. The built-in types have their own." },
                new() { Name = "ToHtml", Type = "BitBlockExport?", DefaultValue = "null", Description = "Writes a block of the type as HTML, handed its children already written." },
                new() { Name = "ToMarkdown", Type = "BitBlockExport?", DefaultValue = "null", Description = "Writes a block of the type as Markdown, handed its children already written." },
                new() { Name = "View", Type = "RenderFragment<BitBlockContext>?", DefaultValue = "null", Description = "How the editor shows a block of an Atom type: a Blazor view handed the block and the way to change it.", LinkType = LinkType.Link, Href = "#block-context" },
                new() { Name = "Label", Type = "Func<BitBlock, string?>?", DefaultValue = "null", Description = "The name of a block of the type while blocks are selected, where its View is inert and names nothing: what the block says, in a few words. Null, or a blank name, names the block by its type." },
            ]
        },
        new()
        {
            Id = "block-context",
            Title = "BitBlockContext",
            Parameters =
            [
                new() { Name = "Block", Type = "BitBlock", DefaultValue = "", Description = "The block the view shows." },
                new() { Name = "ReadOnly", Type = "bool", DefaultValue = "", Description = "Whether the editor is read-only or disabled, in which case the view changes nothing." },
                new() { Name = "UpdateAsync", Type = "Func<BitBlock, Task>", DefaultValue = "", Description = "Replaces the block with a changed copy of it (same id) as one step of the history, and updates the bound value." },
            ]
        },
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        new()
        {
            Id = "command-enum",
            Name = "BitBlockEditorCommand",
            Description = "The commands ExecuteCommandAsync runs on the block that holds the caret, or on the selected blocks while blocks are selected.",
            Items =
            [
                new() { Name = "Bold", Value = "0", Description = "Makes the selected text bold, or takes the bold off where all of it is bold; at a caret, for what is typed next." },
                new() { Name = "Italic", Value = "1", Description = "Makes the selected text italic, or takes the italic off." },
                new() { Name = "Underline", Value = "2", Description = "Underlines the selected text, or takes the underline off (ins, Markdown's ++x++)." },
                new() { Name = "StrikeThrough", Value = "3", Description = "Strikes the selected text through, or takes the line off." },
                new() { Name = "InlineCode", Value = "4", Description = "Makes the selected text inline code, or takes it out of code." },
                new() { Name = "Subscript", Value = "5", Description = "Lowers the selected text, or takes it back." },
                new() { Name = "Superscript", Value = "6", Description = "Raises the selected text, or takes it back." },
                new() { Name = "Highlight", Value = "7", Description = "Highlights the selected text (mark, Markdown's ==x==), or takes the highlight off." },
                new() { Name = "CreateLink", Value = "8", Description = "Links the selected text to the address the value holds (example.com is taken as https); with no value, opens the link panel." },
                new() { Name = "Unlink", Value = "9", Description = "Takes off every link the selection touches, keeping their text." },
                new() { Name = "RemoveFormat", Value = "10", Description = "Takes every mark off the selected text, keeping its links." },
                new() { Name = "TurnInto", Value = "11", Description = "Turns the block into the type the value names (paragraph, heading:1-6, listItem, listItem:ordered, listItem:task, quote, code, code:language, divider, or an app's type)." },
                new() { Name = "MoveUp", Value = "12", Description = "Moves the block, with what it holds, up past the block before it: into it when that one nests and holds blocks, and out of its parent at the start of a nested list." },
                new() { Name = "MoveDown", Value = "13", Description = "Moves the block, with what it holds, down past the block after it: into it when that one nests and holds blocks, and out of its parent at the end of a nested list." },
                new() { Name = "Indent", Value = "14", Description = "Nests the block under the block before it, when that one nests (a list item)." },
                new() { Name = "Outdent", Value = "15", Description = "Brings a nested block out of its parent one level." },
                new() { Name = "Duplicate", Value = "16", Description = "Copies the block, with what it holds, to right after it." },
                new() { Name = "Delete", Value = "17", Description = "Deletes the block, with what it holds." },
                new() { Name = "InsertBlock", Value = "18", Description = "Inserts a new, empty block of the type the value names after the block, and puts the caret in it." },
                new() { Name = "Undo", Value = "19", Description = "Takes back the last change." },
                new() { Name = "Redo", Value = "20", Description = "Puts back the last change taken back." },
            ]
        },
        new()
        {
            Id = "kind-enum",
            Name = "BitBlockKind",
            Description = "What a type's blocks hold as their text.",
            Items =
            [
                new() { Name = "Text", Value = "0", Description = "Formatted text, in the inline vocabulary." },
                new() { Name = "Code", Value = "1", Description = "Plain text, kept as it is." },
                new() { Name = "Atom", Value = "2", Description = "No text: the block is its props, shown by the type's View." },
            ]
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new() { Name = "--bit-BlockEditor-color", DefaultValue = "--bit-clr-fg-pri", Description = "Text color of the document." },
        new() { Name = "--bit-BlockEditor-background", DefaultValue = "--bit-clr-bg-pri", Description = "Background of the document." },
        new() { Name = "--bit-BlockEditor-border-color", DefaultValue = "--bit-clr-brd-pri", Description = "Color of the outer border." },
        new() { Name = "--bit-BlockEditor-border-width", DefaultValue = "--bit-shp-brd-width", Description = "Width of the outer border." },
        new() { Name = "--bit-BlockEditor-border-radius", DefaultValue = "--bit-shp-radius-surface", Description = "Corner radius of the document." },
        new() { Name = "--bit-BlockEditor-padding", DefaultValue = "spacing(1.5) spacing(2)", Description = "Space around the blocks." },
        new() { Name = "--bit-BlockEditor-block-gap", DefaultValue = "spacing(0.5)", Description = "Space between two blocks." },
        new() { Name = "--bit-BlockEditor-focus-color", DefaultValue = "--bit-clr-pri-focus", Description = "The ring around the document while a block has focus. While it is unset, the ring is the library's own --bit-shd-focus-ring." },
        new() { Name = "--bit-BlockEditor-invalid-color", DefaultValue = "--bit-clr-err / --bit-clr-err-focus / --bit-clr-err-fg", Description = "The border and the focus ring of an invalid document, and its error message." },
        new() { Name = "--bit-BlockEditor-placeholder-color", DefaultValue = "--bit-clr-fg-sec", Description = "Placeholder of an empty block." },
        new() { Name = "--bit-BlockEditor-muted-color", DefaultValue = "--bit-clr-fg-sec", Description = "List markers, a ticked task, a caption and a block the editor cannot show." },
        new() { Name = "--bit-BlockEditor-quote-border-color", DefaultValue = "--bit-clr-brd-pri", Description = "The bar beside a quote." },
        new() { Name = "--bit-BlockEditor-code-background", DefaultValue = "--bit-clr-bg-sec", Description = "Background of a code block and of inline code." },
        new() { Name = "--bit-BlockEditor-code-font-family", DefaultValue = "--bit-tpg-font-family-mono", Description = "Font of a code block and of inline code." },
        new() { Name = "--bit-BlockEditor-divider-color", DefaultValue = "--bit-clr-brd-sec", Description = "The line of a divider." },
        new() { Name = "--bit-BlockEditor-label-color", DefaultValue = "--bit-BlockEditor-color", Description = "Text of the label." },
        new() { Name = "--bit-BlockEditor-highlight-background", DefaultValue = "--bit-clr-wrn-light", Description = "Background of highlighted text." },
        new() { Name = "--bit-BlockEditor-selection-background", DefaultValue = "--bit-clr-pri-tint", Description = "Background of a selected block. The block's text keeps its colors on it, the muted ones (a caption, a list marker, a placeholder) included, so a value set here has to keep their contrast." },
        new() { Name = "--bit-BlockEditor-selection-outline-color", DefaultValue = "--bit-clr-pri", Description = "Outline of a selected block, which tells it apart where forced colors drop its background too." },
        new() { Name = "--bit-BlockEditor-drag-outline-color", DefaultValue = "--bit-clr-pri", Description = "Dashed outline of the block the pointer drags, in the place it would land, on the background of a selected block (--bit-BlockEditor-selection-background)." },
        new() { Name = "--bit-BlockEditor-preview-opacity", DefaultValue = "0.92", Description = "Opacity of the picture of that block that follows the pointer. It is placed above the page, so only a value set on :root reaches it." },
        new() { Name = "--bit-BlockEditor-preview-shadow", DefaultValue = "--bit-shd-popup", Description = "Shadow of the picture that follows the pointer. Only a value set on :root reaches it." },
    ];



    private BitBlockDocument? basicDocument;

    private BitBlockDocument? markdownDocument = BitBlockDocument.FromMarkdown(
        "## Release notes\n\nThe editor reads **Markdown**, ~~HTML~~ and JSON.\n\n- Blocks\n  - nested\n- [x] Shortcuts\n- [ ] Slash menu\n\n> One block at a time.\n\n```csharp\nvar doc = BitBlockDocument.FromMarkdown(text);\n```");

    private BitBlockEditor blocksEditor = default!;
    private BitBlockDocument? blocksDocument = BitBlockDocument.FromMarkdown(
        "## Plan\n\nPress Escape to select a block, or use the grip beside it: click it for the menu, drag it to move the block.\n\n- Design\n  - Sketches\n  - Review\n- Build\n- Ship\n\n> Tab nests an item; Alt+Shift+Up and Down move a block.");

    private BitBlockDocument? slashDocument = BitBlockDocument.FromMarkdown(
        "## Trip notes\n\nType / at the start of a line, or after a space, to pick a block type.\n\n![A city street at dusk](_content/Bit.BlazorUI.Demo.Client.Core/images/carousel/img1.jpg \"Select the image and press Enter to edit it\")\n\nPaste or drop an image file here too.");

    // A real app stores the file (a blob store, a CDN) and returns its address; this one waits as an upload would, and
    // hands back a data URL.
    private async Task<string?> UploadImageAsync(BitRichTextEditorImageUpload image)
    {
        await Task.Delay(400);
        return $"data:{image.ContentType};base64,{Convert.ToBase64String(image.Content)}";
    }

    private BitBlockEditor commandsEditor = default!;
    private BitBlockDocument? commandsDocument = BitBlockDocument.FromMarkdown("Put the caret in a block, then press a button.");

    private BitBlockEditor formatEditor = default!;
    private BitBlockDocument? formatDocument = BitBlockDocument.FromMarkdown(
        "Select some of this text to **format** it, or type **bold** with its asterisks.\n\nA [link](https://bitplatform.dev), some `code`, ==a highlight==, ++underline++, H~2~O and x^2^.");

    private BitBlockDocument? customDocument = new(
    [
        new BitBlock { Type = "heading", Text = "Sprint board", Props = new Dictionary<string, string> { ["level"] = "3" } },
        new BitBlock { Type = "status", Props = new Dictionary<string, string> { ["value"] = "Doing" } },
        new BitBlock { Type = "paragraph", Text = "Click the status to move it on." },
        new BitBlock { Type = "poll", Text = "No app registered this type." },
    ]);

    private readonly BitBlockDocument readOnlyDocument = BitBlockDocument.FromMarkdown("# Read me\n\nThis document cannot be changed here.\n\n- [x] Checked\n- [ ] Not checked");

    public class PlanModel : IValidatableObject
    {
        public BitBlockDocument? Plan { get; set; }

        // A document whose text was deleted still holds an empty paragraph, so it is asked for its text rather than for null.
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (string.IsNullOrWhiteSpace(Plan?.ToMarkdown()))
            {
                yield return new ValidationResult("Write the plan before submitting it.", [nameof(Plan)]);
            }
        }
    }

    private readonly PlanModel planModel = new();
    private bool planSaved;

    private BitBlockDocument? commentDocument = BitBlockDocument.FromMarkdown("Buy **now**!");
    private string? commentError;
    // Stands in for a server round trip that refuses the content.
    private void SaveComment() => commentError = "The server refused the comment: it reads like spam.";

    private readonly BitBlockEditorParams[] editorParams =
    [
        new() { Placeholder = "Write your note here..." }
    ];

    private readonly BitBlockDocument styleDocument = BitBlockDocument.FromMarkdown("### Styled\n\n> A quote with its own bar.");

    private readonly BitBlockDocument rtlDocument = BitBlockDocument.FromMarkdown("## سلام\n\n- یک\n- دو");
}
