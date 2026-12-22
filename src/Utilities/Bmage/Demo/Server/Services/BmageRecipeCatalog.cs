using Bit.Bmage.Demo.Server.Dtos;

namespace Bit.Bmage.Demo.Server.Services;

/// <summary>
/// The image features people actually ask for, written out in full.
/// <para>
/// The API reference answers "what does this parameter do"; a recipe answers "what do I write for
/// the thing I want", which is the question that arrives. Each one is short, complete and correct
/// against the current API - most are lifted from the demo page that runs them - and carries the
/// caveat that is not visible in the code: the buffer that has to be disposed, the format that
/// needs a fallback, the metadata that would otherwise leak, the call that cannot happen during
/// prerendering. Those caveats are where hand-written image code goes wrong, and none of them
/// shows up as a compiler error.
/// </para>
/// </summary>
public static class BmageRecipeCatalog
{
    /// <summary>Every recipe, code included.</summary>
    public static readonly BmageRecipeDto[] All =
    [
        new()
        {
            Id = "thumbnail",
            Title = "Thumbnail from an upload",
            Intent = "Make a small preview of a picked image and show it on the page.",
            Keywords = "thumbnail preview small resize maxsize upload inputfile object url show image",
            RunsIn = "Browser",
            SeeAlso = "/headless",
            Code = """
                @implements IAsyncDisposable
                @inject BmageImageLoader Loader
                @inject BmageImageExporter Exporter

                <InputFile OnChange="OnChange" accept="image/*" />

                @if (_url is not null)
                {
                    <img src="@_url" alt="Thumbnail" />
                }

                @code {
                    // A pipeline is an immutable value: build it once, reuse it for every image.
                    private static readonly BmageImagePipeline Thumbnail = BmageImagePipeline.Create()
                        .AutoOrient()
                        .MaxSize(320, 320)      // shrink to fit, never enlarge
                        .Sharpen(0.3f);         // recover the bite downscaling takes away

                    private string? _url;

                    private async Task OnChange(InputFileChangeEventArgs e)
                    {
                        using var image = await Loader.LoadAsync(e.File);
                        using var thumb = await Thumbnail.ExecuteAsync(image);

                        var encoded = await Exporter.EncodeWithFallbackAsync(
                            thumb, [BmageImageFormat.WebP, BmageImageFormat.Jpeg],
                            new BmageImageExportOptions { Quality = 0.8 });

                        if (_url is not null) await Exporter.ReleaseObjectUrlAsync(_url);
                        _url = await Exporter.CreateObjectUrlAsync(encoded);
                    }

                    public async ValueTask DisposeAsync()
                    {
                        if (_url is not null) await Exporter.ReleaseObjectUrlAsync(_url);
                    }
                }
                """,
            Notes = "Both buffers are yours: `using` returns their pooled memory at once (a 12 MP photo is 48 MB). " +
                    "Show the result through an object URL, not ToDataUrl() - base64 inflates it by a third and pushes it " +
                    "through the DOM as a string - and release the previous URL when you replace it. MaxSize never " +
                    "enlarges, so a small image passes through untouched. Call RunBmagePipeline with this pipeline to see " +
                    "what it costs and how large the result is in each format."
        },
        new()
        {
            Id = "upload-optimise",
            Title = "Shrink an upload before it is sent",
            Intent = "Resize and re-encode a photo on the user's device, in WebAssembly or Blazor Hybrid, so the server never receives the full-size original.",
            Keywords = "upload optimise optimize compress shrink reduce smaller photo file size reencode before send httpclient multipart webp jpeg bandwidth maxsize maxfilesize byte limit kb mb strip metadata",
            RunsIn = "Browser",
            SeeAlso = "/optimize",
            Code = """
                @inject BmageImageLoader Loader
                @inject BmageImageExporter Exporter
                @inject BmageOptions Options
                @inject HttpClient Http

                <InputFile OnChange="UploadAsync" accept="image/*" />

                @code {
                    private static readonly BmageImagePipeline Shrink = BmageImagePipeline.Create()
                        .AutoOrient()
                        .MaxSize(1920, 1920)
                        .Sharpen(0.3f);

                    private async Task UploadAsync(InputFileChangeEventArgs e)
                    {
                        // A hint to the browser decoder: it may downscale while decoding, so the
                        // full 48 MP pixels of a large photo never exist in memory at all. Options passed
                        // here replace the configured limits, so they are carried over.
                        using var image = await Loader.LoadAsync(e.File,
                            new BmageDecodeOptions { MaxSize = new System.Drawing.Size(3840, 3840), Limits = Options.Limits });

                        using var shrunk = await Shrink.ExecuteAsync(image);

                        var encoded = await Exporter.EncodeWithFallbackAsync(
                            shrunk, [BmageImageFormat.WebP, BmageImageFormat.Jpeg],
                            new BmageImageExportOptions
                            {
                                Quality = 0.82,
                                Metadata = BmageMetadataPolicy.Remove,   // the default, written out
                            });

                        using var content = new MultipartFormDataContent();
                        var file = new ByteArrayContent(encoded.Data);
                        file.Headers.ContentType = new(encoded.MimeType);
                        content.Add(file, "file", Path.GetFileNameWithoutExtension(e.File.Name) + encoded.Extension);

                        await Http.PostAsync("api/photos", content);
                    }
                }
                """,
            Notes = "It keeps the original off the server only where .NET runs on the user's device: InteractiveWebAssembly, " +
                    "standalone WebAssembly or Blazor Hybrid. Under Interactive Server, and on InteractiveAuto's first visit, " +
                    "LoadAsync streams the whole original, metadata included, to the server first; there, load what " +
                    "e.File.RequestImageFileAsync(\"image/jpeg\", 1920, 1920) returns, which the browser shrinks before it is sent. " +
                    "The server has to accept whichever format came back: EncodeWithFallbackAsync reports the one it " +
                    "used on encoded.Format, and the file name above carries the matching extension. Leave metadata on " +
                    "Remove for uploads - the phone wrote GPS into the original. MaxSize limits the width and height, not " +
                    "the bytes: when the upload has a byte limit (\"under 200 KB\"), set MaxFileSize on the same " +
                    "BmageImageExportOptions and catch BmageImageEncodeException for the image that cannot reach it - the " +
                    "size-budget recipe shows the search and its MinQuality and MaxFileSizeStrategy. RunBmagePipeline with " +
                    "maxFileSize only measures that search on a test image, to pick the limits before you ship them."
        },
        new()
        {
            Id = "avatar-crop",
            Title = "Avatar: smart square or circle crop under a byte budget",
            Intent = "Crop a profile picture around the person, resize it, and keep the file under a size limit.",
            Keywords = "avatar profile picture circle circular square smart crop face subject size budget maxfilesize webp png transparency mask",
            RunsIn = "Browser",
            SeeAlso = "/avatar",
            Code = """
                @inject BmageImageLoader Loader
                @inject BmageImageExporter Exporter

                @code {
                    private async Task<BmageEncodedImage?> MakeAvatarAsync(IBrowserFile file, int size, bool circular, int budgetKb)
                    {
                        using var source = await Loader.LoadAsync(file);

                        // BmageSmartCrop scores detail, colour and skin tones to find the subject, instead of
                        // assuming it is in the middle - centre-cropping is how avatars lose the top of a head.
                        using var avatar = await BmageImagePipeline.Create()
                            .AutoOrient()
                            .SmartCrop(BmageAspectRatio.Square)
                            .Resize(size, size, BmageResizeMode.Stretch)
                            .Sharpen(0.25f)
                            .ExecuteAsync(source);

                        if (circular) ApplyCircularMask(avatar);

                        try
                        {
                            // A circle needs alpha: JPEG would show the corners, so fall back to PNG instead.
                            return await Exporter.EncodeWithFallbackAsync(
                                avatar,
                                circular ? [BmageImageFormat.WebP, BmageImageFormat.Png] : [BmageImageFormat.WebP, BmageImageFormat.Jpeg],
                                new BmageImageExportOptions
                                {
                                    Quality = 0.9,
                                    MaxFileSize = budgetKb * 1024L,   // bisects on quality, then shrinks if allowed
                                    MinQuality = 0.5,
                                    Metadata = BmageMetadataPolicy.Remove,
                                });
                        }
                        catch (BmageImageEncodeException)
                        {
                            return null;   // the budget is impossible for this image even at MinQuality
                        }
                    }

                    // Clears everything outside the inscribed circle, with a one pixel feather.
                    private static void ApplyCircularMask(BmageImageBuffer image)
                    {
                        var cx = image.Width / 2f;
                        var cy = image.Height / 2f;
                        var radius = MathF.Min(cx, cy);
                        for (var y = 0; y < image.Height; y++)
                        {
                            var row = image.GetRow(y);
                            var dy = y + 0.5f - cy;
                            for (var x = 0; x < image.Width; x++)
                            {
                                var dx = x + 0.5f - cx;
                                var distance = MathF.Sqrt(dx * dx + dy * dy);
                                if (distance <= radius - 1) continue;
                                var coverage = Math.Clamp(radius - distance, 0f, 1f);
                                row[x] = row[x].WithAlpha((byte)(row[x].A * coverage));
                            }
                        }
                    }
                }
                """,
            Notes = "BmageSmartCrop is a heuristic, not face recognition: when you have a detector, pass its rectangle to " +
                    "BmageSmartCrop.FindCrop(image, BmageAspectRatio.Square, mustInclude: face) and crop to the result's Rectangle. " +
                    "MaxFileSize throws BmageImageEncodeException rather than handing back an oversized file, and the quality " +
                    "it settled on is on encoded.Quality. PNG ignores Quality, so a circular avatar that falls back to PNG " +
                    "can only meet the budget by shrinking (the default QualityThenDimensions strategy does that). " +
                    "RunBmagePipeline with maxFileSize shows whether a budget is reachable before you ship it."
        },
        new()
        {
            Id = "strip-location",
            Title = "Keep camera details, remove the location",
            Intent = "Publish photos with their camera and exposure data but without GPS, serial numbers or the owner's name.",
            Keywords = "strip gps location exif metadata privacy stripsensitive remove preserve camera serial owner geotag warn user",
            RunsIn = "Anywhere",
            SeeAlso = "/metadata",
            Code = """
                @inject BmageImageLoader Loader
                @inject BmageImageExporter Exporter

                @if (_location is not null)
                {
                    <p class="warning">
                        This photo records where it was taken (@_location). It will be removed when you save.
                    </p>
                }

                @code {
                    private string? _location;

                    private async Task<BmageEncodedImage> PrepareAsync(IBrowserFile file)
                    {
                        using var image = await Loader.LoadAsync(file);

                        // Tell the user what is in their file before it is published.
                        _location = image.Metadata?.Exif?.Location?.ToString();

                        return await Exporter.EncodeAsync(image, new BmageImageExportOptions
                        {
                            Format = BmageImageFormat.Jpeg,
                            Quality = 0.88,
                            // Keeps camera, lens, exposure, dates, copyright and the ICC profile; drops GPS,
                            // serial numbers, owner and artist names, user comments, maker notes, unique ids, the
                            // embedded thumbnail and all of XMP.
                            Metadata = BmageMetadataPolicy.StripSensitive,
                        });
                    }
                }
                """,
            Notes = "BmageMetadataPolicy.Remove is the default and the right choice for anything public (avatars, uploads). " +
                    "StripSensitive is for galleries that want to show camera data. Preserve keeps EVERYTHING the format " +
                    "can carry, GPS included - never use it on user photos. Decoding turns the pixels upright and " +
                    "resets the orientation tag, so no policy writes a stale one; with BmageDecodeOptions.AutoOrient off, " +
                    "StripSensitive and Preserve carry the tag through. CompareBmageMetadataPolicies encodes a GPS-tagged photo " +
                    "under each policy with the real encoder and reads the file back, if you want to see it happen."
        },
        new()
        {
            Id = "annotate-redact-screenshot",
            Title = "Paste a screenshot, annotate it, redact it",
            Intent = "Let users paste a screenshot, point at the problem with arrows and numbered steps, and black out secrets.",
            Keywords = "screenshot annotate paste clipboard ctrl+v arrow step number redact redaction blackout bug report editor addannotationasync",
            RunsIn = "Browser",
            SeeAlso = "/annotate",
            Code = """
                @implements IAsyncDisposable
                @inject BmageImageLoader Loader

                <div style="height: 70vh">
                    <BmageEditor @ref="_editor" ExportOptions="ExportOptions" />
                </div>

                <button @onclick="MarkUpAsync">Add a worked example</button>

                @code {
                    private static readonly BmageImageExportOptions ExportOptions = new()
                    {
                        Format = BmageImageFormat.Png,              // screenshots are flat colour: PNG
                        Metadata = BmageMetadataPolicy.Remove,
                    };

                    private BmageEditor? _editor;
                    private IAsyncDisposable? _paste;

                    protected override async Task OnAfterRenderAsync(bool firstRender)
                    {
                        if (!firstRender) return;

                        // Ctrl+V anywhere on the page. The paste event carries the image, so no clipboard
                        // permission prompt; the editor takes ownership of the buffer it is handed.
                        _paste = await Loader.ListenForPasteAsync(image => _editor!.LoadImageAsync(image));
                    }

                    private async Task MarkUpAsync()
                    {
                        if (_editor?.Session is not { } session) return;
                        var w = session.OutputSize.Width;
                        var h = session.OutputSize.Height;

                        // Solid replaces the pixels underneath; the secret is gone from the exported file.
                        await _editor.AddAnnotationAsync(new BmageRedactionAnnotation
                        {
                            Rectangle = new System.Drawing.RectangleF(w * 0.06f, h * 0.10f, w * 0.34f, h * 0.06f),
                            Mode = BmageRedactionMode.Solid,
                        }, "Redact");

                        await _editor.AddAnnotationAsync(new BmageArrowAnnotation
                        {
                            Start = new Vector2(w * 0.30f, h * 0.78f),
                            End = new Vector2(w * 0.56f, h * 0.46f),
                            Style = BmageShapeStyle.Default with { Stroke = new BmageStrokeStyle { Width = MathF.Max(4, w / 220f) } },
                        }, "Arrow");

                        await _editor.AddAnnotationAsync(new BmageStepAnnotation
                        {
                            Center = new Vector2(w * 0.26f, h * 0.82f),
                            Number = 1,
                        }, "Step");
                    }

                    public async ValueTask DisposeAsync()
                    {
                        if (_paste is not null) await _paste.DisposeAsync();
                    }
                }
                """,
            Notes = "Prefer BmageRedactionMode.Solid: a strong blur or pixelation is irreversible in practice, but text has " +
                    "been recovered from both when the possible inputs are constrained (account numbers). Redactions always " +
                    "render before other annotations, so an arrow on top is never blurred away. Redaction is about pixels; " +
                    "metadata is a separate leak, which the export policy handles. The paste listener needs a browser, so it " +
                    "is attached in OnAfterRenderAsync and disposed with the page. Annotation coordinates are image pixels, " +
                    "not screen pixels. Step numbers and text annotations need a text rasterizer: set the editor's " +
                    "TextRasterizer, or register a font with the BmageFontTextRasterizer service, or the editor says it has none."
        },
        new()
        {
            Id = "redact-on-server",
            Title = "Redact or annotate on the server",
            Intent = "Black out a region and draw an arrow on an image with no browser and no editor.",
            Keywords = "redact redaction server headless annotate arrow documentrenderer imagedocument pixelate region blackout",
            RunsIn = "Anywhere",
            SeeAlso = "/headless",
            Code = """
                using System.Drawing;
                using System.Numerics;
                using Bit.Bmage;

                public static async Task<BmageEncodedImage> RedactAsync(BmageImageProcessor processor, byte[] bytes, RectangleF secret)
                {
                    using var source = await processor.DecodeAsync(bytes);

                    // An edit is a value: the pixel operations plus the annotations, applied on render.
                    var document = BmageImageDocument.Create(source)
                        .AddAnnotation(new BmageRedactionAnnotation { Rectangle = secret, Mode = BmageRedactionMode.Solid })
                        .AddAnnotation(new BmageArrowAnnotation
                        {
                            Start = new Vector2(secret.Right + 120, secret.Bottom + 80),
                            End = new Vector2(secret.Right + 8, secret.Bottom + 4),
                            Style = BmageShapeStyle.Default with { Stroke = new BmageStrokeStyle { Width = 6 } },
                        });

                    using var rendered = await new BmageDocumentRenderer().RenderAsync(document, source);

                    return await processor.EncodeAsync(rendered, new BmageImageExportOptions
                    {
                        Format = BmageImageFormat.Png,
                        Metadata = BmageMetadataPolicy.Remove,
                    });
                }

                // Or, for a pixel-only redaction with no annotation model at all:
                // BmageImagePipeline.Create().Pixelate(14, new Rectangle(40, 120, 300, 40))
                """,
            Notes = "The source buffer is never modified - rendering returns a new buffer you own. BmageImageProcessor comes " +
                    "from AddBitBmageHeadlessServices on a server (or new BmageImageProcessor() in a console app); in a browser " +
                    "app get it from BmageImageProcessorFactory.GetAsync() instead. Text annotations need a text rasterizer: " +
                    "pass new BmageDocumentRenderer(fontTextRasterizer) with a registered TrueType font. A document is " +
                    "serialisable, so the browser can send the edit and the server can render it against the original."
        },
        new()
        {
            Id = "batch-processing",
            Title = "Process many images with progress and cancellation",
            Intent = "Run one pipeline over a set of files with bounded concurrency, live progress, and a per-file outcome.",
            Keywords = "batch bulk many files multiple concurrency progress cancel cancellation errors processbatchasync batchoptions",
            RunsIn = "Browser",
            SeeAlso = "/batch",
            Code = """
                @implements IDisposable
                @inject BmageImageProcessorFactory Processors

                <InputFile OnChange="RunAsync" multiple accept="image/*" />
                <button @onclick="() => _cts?.Cancel()">Stop</button>
                <p>@_completed of @_total</p>

                @code {
                    private CancellationTokenSource? _cts;
                    private int _completed, _total;

                    private async Task RunAsync(InputFileChangeEventArgs e)
                    {
                        _cts = new CancellationTokenSource();
                        var files = e.GetMultipleFiles(maximumFileCount: 200);
                        _total = files.Count;

                        try
                        {
                            var items = new List<BmageBatchItem>(files.Count);
                            foreach (var file in files)
                            {
                                // IBrowserFile refuses anything over 500 KB unless told otherwise.
                                await using var stream = file.OpenReadStream(maxAllowedSize: 64 * 1024 * 1024, _cts.Token);
                                using var memory = new MemoryStream();
                                await stream.CopyToAsync(memory, _cts.Token);
                                items.Add(new BmageBatchItem(memory.ToArray(), file.Name));
                            }

                            // The browser's codecs are probed once, asynchronously, so the processor comes from a factory.
                            var processor = await Processors.GetAsync(_cts.Token);

                            var result = await processor.ProcessBatchAsync(items,
                                BmageImagePipeline.Create().AutoOrient().MaxSize(1600, 1600),
                                new BmageBatchOptions
                                {
                                    MaxConcurrency = 2,          // each worker holds a decoded image
                                    StopOnFirstError = false,    // one bad file must not lose the rest
                                    ExportOptions = new BmageImageExportOptions { Format = BmageImageFormat.Jpeg, Quality = 0.82 },
                                    Progress = new Progress<BmageBatchProgress>(p =>
                                    {
                                        _completed = p.Completed;
                                        InvokeAsync(StateHasChanged);
                                    }),
                                }, _cts.Token);

                            foreach (var item in result.Failed) Console.WriteLine($"{item.FileName}: {item.Error!.Message}");
                        }
                        // Stop throws, as any cancelled call does, with what finished attached: the rest are Result.Cancelled.
                        catch (BmageBatchCancelledException stopped)
                        {
                            Console.WriteLine($"Stopped with {stopped.Result.CancelledCount} not processed.");
                        }
                        catch (OperationCanceledException)
                        {
                            Console.WriteLine("Stopped while the files were still being read.");
                        }
                    }

                    public void Dispose()
                    {
                        _cts?.Cancel();
                        _cts?.Dispose();
                    }
                }
                """,
            Notes = "MaxConcurrency is a memory dial as much as a speed dial: four workers on 24 MP photos is about 400 MB " +
                    "of live pixels, which kills a phone's tab. Two is the safe default in a browser; on a server size it " +
                    "against memory, not cores alone. Every item comes back with its own outcome (result.Succeeded, " +
                    "result.Failed); StopOnFirstError is opt-in. Cancelling the token throws BmageBatchCancelledException, an " +
                    "OperationCanceledException that keeps what finished in its Result; the items it never reached are Result.Cancelled. " +
                    "JPEG is used here for the widest compatibility of the files; WebP encodes everywhere too, while AVIF " +
                    "needs the capabilities checked first, as the batch options take one fixed format."
        },
        new()
        {
            Id = "editor-basic",
            Title = "The editor component, minimal",
            Intent = "Drop the full image editor on a page and save what the user made.",
            Keywords = "editor bmageeditor component crop rotate adjust filter draw save download export onexported height stylesheet",
            RunsIn = "Browser",
            SeeAlso = "/editor",
            Code = """
                @* App.razor / index.html: <link rel="stylesheet" href="_content/Bit.Bmage.Blazor/bit-bmage-editor.css" /> *@

                <div style="height: 70vh">
                    <BmageEditor @ref="_editor"
                                 ExportOptions="_export"
                                 OnImageLoaded="_ => StateHasChanged()"
                                 OnExported="OnExported" />
                </div>

                <button disabled="@(_editor?.Session is null)" @onclick="SaveAsync">Save</button>

                @code {
                    private BmageEditor? _editor;

                    private readonly BmageImageExportOptions _export = new()
                    {
                        Format = BmageImageFormat.Jpeg,
                        Quality = 0.9,
                        Metadata = BmageMetadataPolicy.Remove,
                    };

                    private Task SaveAsync() => _editor!.DownloadAsync("edited");

                    private void OnExported(BmageEncodedImage image)
                    {
                        // Also raised when the user exports from the editor's own panel.
                    }
                }
                """,
            Notes = "The editor fills its container, so the container needs a height - one with none collapses the editor " +
                    "to nothing. The stylesheet is the one thing the package asks of its host; without it the editor " +
                    "renders unstyled with no error. The editor can load an image through its own drop zone while your " +
                    "Image parameter is still null, so handle OnImageLoaded if page buttons depend on an image. Large " +
                    "images are edited through a proxy (2048px by default) and replayed at full resolution on export."
        },
        new()
        {
            Id = "editor-customise",
            Title = "Editor with a custom toolbar, theme, language and direction",
            Intent = "Replace the editor's toolbar with your own buttons, translate its labels, theme it and support right-to-left.",
            Keywords = "editor customise customize toolbar context bmageeditorcontext theme dark css variables localise localization strings translation rtl direction",
            RunsIn = "Browser",
            SeeAlso = "/editor",
            Code = """
                <div style="height: 70vh">
                    <BmageEditor Strings="_german" Direction="ltr" Class="my-editor"
                                 MaxProxyDimension="3000"
                                 OnDocumentChanged="doc => _document = doc">
                        <Toolbar Context="editor">
                            <div class="my-toolbar">
                                <button aria-pressed="@(editor.Tool == BmageEditorToolKind.Crop ? "true" : "false")"
                                        @onclick="() => editor.SetTool(BmageEditorToolKind.Crop)">@editor.Strings.Crop</button>
                                <button @onclick="() => editor.RotateAsync(90)">⟳</button>
                                <button disabled="@(!editor.CanUndo)" @onclick="editor.Undo">@editor.Strings.Undo</button>
                                <button disabled="@(!editor.CanRedo)" @onclick="editor.Redo">@editor.Strings.Redo</button>
                                <span>@editor.OutputSize.Width × @editor.OutputSize.Height</span>
                                <button @onclick='() => editor.DownloadAsync("bild")'>@editor.Strings.Download</button>
                            </div>
                        </Toolbar>
                    </BmageEditor>
                </div>

                @code {
                    private BmageImageDocument? _document;

                    // Every label is a property on a record: override only the words you care about.
                    private static readonly BmageEditorStrings _german = BmageEditorStrings.Default with
                    {
                        Crop = "Zuschneiden",
                        Undo = "Rückgängig",
                        Redo = "Wiederholen",
                        Download = "Herunterladen",
                        DropImageHere = "Bild hier ablegen oder klicken zum Auswählen",
                        FormatFileSize = bytes => $"{bytes / 1024.0:0.#} KB",
                    };
                }

                @* CSS: every colour and metric is a custom property on .bmg-editor
                .my-editor {
                    --bmg-accent: #7c3aed;
                    --bmg-bg: #0f0f12;
                    --bmg-text: #eeeef2;
                    --bmg-radius: 4px;
                    --bmg-panel-width: 320px;
                }
                *@
                """,
            Notes = "Toolbar, Panel and Footer each receive a BmageEditorContext with every action the built-in chrome has, " +
                    "so a custom toolbar loses nothing. For a slider of your own, call SetAdjustmentAsync(op, label, " +
                    "transient: true) while dragging and once without it on release, so history gets one entry rather than " +
                    "hundreds - and handle oninput (debounced), not onchange alongside oninput. Use bmg-theme-dark or " +
                    "bmg-theme-light in Class to force a theme; otherwise it follows prefers-color-scheme. Direction=\"rtl\" " +
                    "mirrors the panel, crop handles and toolbar. The document is a value (pipeline + annotations) you can " +
                    "store and replay against the original."
        },
        new()
        {
            Id = "headless-upload-endpoint",
            Title = "Server-side thumbnail endpoint (ASP.NET Core)",
            Intent = "Accept an uploaded image in an API, validate it, and return a JPEG thumbnail - no browser involved.",
            Keywords = "server headless aspnetcore asp.net minimal api endpoint upload iformfile thumbnail identify limits addbitbmageheadlessservices imageprocessor",
            RunsIn = "Server",
            SeeAlso = "/hosting",
            Code = """
                using Bit.Bmage;

                var builder = WebApplication.CreateBuilder(args);

                builder.Services.AddBitBmageHeadlessServices(options =>
                {
                    options.Limits = BmageImageLimits.Default with { MaxPixels = 30_000_000 };
                });

                var app = builder.Build();

                app.MapPost("/thumbnail", async (IFormFile file, BmageImageProcessor processor, CancellationToken cancellationToken) =>
                {
                    if (file.Length > 20 * 1024 * 1024) return Results.BadRequest("Too large.");

                    using var buffer = new MemoryStream();
                    await file.CopyToAsync(buffer, cancellationToken);
                    var bytes = buffer.ToArray();

                    // Reject before decoding anything: Identify reads the header only.
                    var info = processor.Identify(bytes);
                    if (info is null) return Results.BadRequest("Not a supported image.");
                    if ((long)info.Width * info.Height > 30_000_000) return Results.BadRequest("Too large.");

                    try
                    {
                        var thumbnail = await processor.ProcessAsync(
                            bytes,
                            BmageImagePipeline.Create().AutoOrient().MaxSize(400, 400),
                            new BmageImageExportOptions { Format = BmageImageFormat.Jpeg, Quality = 0.8 },
                            cancellationToken: cancellationToken);

                        return Results.File(thumbnail.Data, thumbnail.MimeType);
                    }
                    catch (BmageImageDecodeException)
                    {
                        return Results.BadRequest("That file could not be read as an image.");
                    }
                    catch (BmageImageLimitExceededException)
                    {
                        // Few enough pixels, but a side past MaxWidth or MaxHeight.
                        return Results.BadRequest("Too large.");
                    }
                }).DisableAntiforgery();

                app.Run();
                """,
            Notes = "Only the managed codecs exist on a server: PNG, JPEG, BMP, GIF, WebP, AVIF and ICO decode; PNG, " +
                    "JPEG, BMP, GIF, WebP and ICO encode, so Format = BmageImageFormat.WebP works here too. Only a browser writes " +
                    "AVIF: asking for it here throws BmageImageCapabilityException. An upload is attacker-chosen input to " +
                    "your decoder: keep limits tight, Identify first, and treat BmageImageDecodeException and " +
                    "BmageImageLimitExceededException as expected outcomes. DisableAntiforgery is right for an API whose callers " +
                    "do not authenticate with cookies; where they do, leave it out and validate the antiforgery token. " +
                    "AddBitBmageHeadlessServices registers BmageImageProcessor directly; it registers none of the browser services."
        },
        new()
        {
            Id = "console-batch",
            Title = "Console app: resize a folder of photos",
            Intent = "Shrink and re-encode every image in a folder from a command-line tool or a background worker.",
            Keywords = "console worker background folder directory batch resize command line tool no di headless imageprocessor",
            RunsIn = "Server",
            Code = """
                using Bit.Bmage;

                var processor = new BmageImageProcessor();   // the managed codecs, no DI needed
                Directory.CreateDirectory("out");

                var items = Directory.EnumerateFiles("photos")
                    .Where(path => path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    .Select(path => new BmageBatchItem(File.ReadAllBytes(path), Path.GetFileName(path)));

                var result = await processor.ProcessBatchAsync(items,
                    BmageImagePipeline.Create().AutoOrient().MaxSize(1600, 1600).Sharpen(0.3f),
                    new BmageBatchOptions
                    {
                        MaxConcurrency = Math.Max(1, Environment.ProcessorCount / 2),
                        ExportOptions = new BmageImageExportOptions { Format = BmageImageFormat.Jpeg, Quality = 0.82 },
                    });

                foreach (var item in result.Succeeded)
                    File.WriteAllBytes(Path.Combine("out", Path.ChangeExtension(item.FileName!, item.Output!.Extension)), item.Output.Data);

                foreach (var item in result.Failed)
                    Console.Error.WriteLine($"{item.FileName}: {item.Error!.Message}");

                Console.WriteLine($"{result.SuccessCount} of {result.Results.Count}: {result.TotalInputBytes:N0} -> {result.TotalOutputBytes:N0} bytes in {result.Duration.TotalSeconds:0.0}s");
                """,
            Notes = "The engine is the same one the browser runs, so a pipeline tested here behaves identically there. " +
                    "Default export metadata is Remove; GPS does not survive. GIF decodes its first frame only; SVG is " +
                    "refused. Reading every file up front is fine for a folder; for thousands of large files, see the " +
                    "memory-bounded-batch recipe, which reads each file only when its turn comes and streams the results."
        },
        new()
        {
            Id = "product-images",
            Title = "Product images: every size, never cropped",
            Intent = "Generate catalogue images in several sizes on a consistent background without cutting off the product.",
            Keywords = "product ecommerce catalogue shop sizes variants background padding contain fit letterbox square thumbnails center",
            RunsIn = "Anywhere",
            SeeAlso = "/product",
            Code = """
                // Fit, never Cover: a product must never be cropped. It is scaled into the padded
                // area and centred on a canvas of the catalogue background.
                public static async Task<List<BmageEncodedImage>> ProductVariantsAsync(
                    BmageImageBuffer decodedOnce, BmageImageExporter exporter, BmageRgba32 background, double padding = 0.06)
                {
                    var results = new List<BmageEncodedImage>();

                    foreach (var size in new[] { 1024, 512, 256 })
                    {
                        var inner = (int)(size * (1 - padding * 2));

                        using var fitted = await BmageImagePipeline.Create()
                            .AutoOrient()
                            .Resize(inner, inner, BmageResizeMode.Fit)
                            .Sharpen(0.25f)
                            .ExecuteAsync(decodedOnce);

                        using var canvas = BmageImageCanvas.Create(size, size, background);
                        canvas.DrawImage(fitted, new System.Drawing.RectangleF(
                            (size - fitted.Width) / 2f, (size - fitted.Height) / 2f, fitted.Width, fitted.Height));

                        using var variant = canvas.Snapshot();
                        results.Add(await exporter.EncodeWithFallbackAsync(variant,
                            [BmageImageFormat.WebP, BmageImageFormat.Jpeg], new BmageImageExportOptions { Quality = 0.85 }));
                    }

                    return results;
                }

                // One call does the same when the padding can be the background colour:
                // BmageImagePipeline.Create().Resize(512, 512, BmageResizeMode.Contain, background: BmageRgba32.White)
                """,
            Notes = "Decode once and derive every size from the original, rather than shrinking the previous variant: each " +
                    "resample from already-downscaled pixels loses detail. BmageResizeMode.Contain pads to the exact canvas in " +
                    "one step; Cover would crop; Max never enlarges a small source. On a server swap BmageImageExporter for " +
                    "BmageImageProcessor.EncodeAsync and name one format: WebP, JPEG and PNG all encode there, and only AVIF needs a browser."
        },
        new()
        {
            Id = "social-card",
            Title = "Social image with a caption",
            Intent = "Compose a photo to a platform's exact canvas (Open Graph, Instagram, story) and burn in a caption.",
            Keywords = "social open graph og image instagram story caption text overlay compose canvas cover scrim imagecanvas browsertextrasterizer drawtext",
            RunsIn = "Browser",
            SeeAlso = "/social",
            Code = """
                @inject BmageImageExporter Exporter
                @inject BmageBrowserTextRasterizer Text

                @code {
                    private async Task<BmageEncodedImage> ComposeAsync(BmageImageBuffer source, string caption)
                    {
                        // Cover fills the canvas exactly, cropping the overflow rather than distorting.
                        using var composed = await BmageImagePipeline.Create()
                            .AutoOrient()
                            .Cover(1200, 630)
                            .Saturation(0.12f)
                            .Vignette(0.25f)
                            .ExecuteAsync(source);

                        using var canvas = BmageImageCanvas.FromBuffer(composed);
                        var band = composed.Height * 0.28f;
                        canvas.FillRectangle(new System.Drawing.RectangleF(0, composed.Height - band, composed.Width, band), new BmageRgba32(0, 0, 0, 130));

                        // The browser's own text engine: system fonts, emoji, right-to-left and shaping.
                        await Text.DrawTextAsync(canvas, caption,
                            new Vector2(composed.Width / 2f, composed.Height - band / 2), new BmageTextStyle
                            {
                                FontSize = composed.Height * 0.06f,
                                Bold = true,
                                FillColor = BmageRgba32.White,
                                Alignment = BmageTextAlignment.Center,
                                Baseline = BmageTextBaseline.Middle,
                                MaxWidth = composed.Width * 0.86f,
                            });

                        return await Exporter.EncodeAsync(composed, new BmageImageExportOptions { Format = BmageImageFormat.Jpeg, Quality = 0.88 });
                    }
                }
                """,
            Notes = "BmageImageCanvas.FromBuffer draws into the buffer itself, so the encode afterwards sees the caption. " +
                    "BmageBrowserTextRasterizer needs a browser (call it from a handler, never during prerendering); on a server " +
                    "use BmageFontTextRasterizer with registered TrueType fonts and canvas.DrawText - it shapes Arabic and Persian " +
                    "and orders right-to-left text, but not Indic scripts. Open Graph scrapers want JPEG or PNG; do not serve them WebP."
        },
        new()
        {
            Id = "placeholder",
            Title = "Blurred placeholder while the image loads (LQIP)",
            Intent = "Store a tiny colour grid per image and show it, blurred, until the real image has loaded.",
            Keywords = "placeholder lqip blurhash progressive loading low quality image placeholder css gradient average colour aspect ratio",
            RunsIn = "Anywhere",
            SeeAlso = "/headless",
            Code = """
                // When the image is saved (browser or server):
                var placeholder = BmageImagePlaceholder.Create(image, columns: 4, rows: 4);
                var token = placeholder.ToCompactString();   // ~67 characters, store it beside the row
                var ratio = placeholder.AspectRatio;          // reserve the layout space

                // When the list is rendered - no image request, CSS gradients alone:
                var restored = BmageImagePlaceholder.Parse(token, width, height);
                var css = restored?.ToCssBackground();

                // <div style="aspect-ratio: @ratio; background: @css">
                //     <img src="@url" loading="lazy" style="width: 100%; height: 100%" />
                // </div>

                // Or as pixels, smooth and upscaled:
                // using var blurred = restored!.Render(400, 300);
                """,
            Notes = "The placeholder is small enough to return from a list endpoint without thinking about it. AverageColor " +
                    "is a single-colour fallback. Render returns a buffer you own - dispose it."
        },
        new()
        {
            Id = "format-fallback",
            Title = "Choose WebP or AVIF only where the browser can write it",
            Intent = "Export in the best format the current browser supports, and degrade predictably where it cannot.",
            Keywords = "webp avif format fallback capabilities probe canencode supportswebp chooseencodableformat transparency png jpeg safari",
            RunsIn = "Browser",
            SeeAlso = "/formats",
            Code = """
                @inject IBmageImageCapabilityProvider Capabilities
                @inject BmageImageExporter Exporter

                @code {
                    private BmageImageCapabilities? _capabilities;

                    protected override async Task OnAfterRenderAsync(bool firstRender)
                    {
                        // Never during prerendering: there the probe answers with the managed set
                        // (Environment = Prerendering), which says nothing about this browser and has no AVIF.
                        if (!firstRender || !RendererInfo.IsInteractive) return;
                        _capabilities = await Capabilities.GetAsync();
                        StateHasChanged();
                    }

                    private async Task<BmageEncodedImage> ExportAsync(BmageImageBuffer image)
                    {
                        // Transparent output needs a format with alpha; a JPEG would flatten it onto Background.
                        IReadOnlyList<BmageImageFormat> preferred = image.HasTransparency()
                            ? [BmageImageFormat.Avif, BmageImageFormat.WebP, BmageImageFormat.Png]
                            : [BmageImageFormat.Avif, BmageImageFormat.WebP, BmageImageFormat.Jpeg];

                        // Picks the first format this browser can actually encode; reported on encoded.Format.
                        return await Exporter.EncodeWithFallbackAsync(image, preferred, new BmageImageExportOptions { Quality = 0.82 });
                    }

                    private bool TooLargeForThisBrowser(int width, int height)
                        => _capabilities is { } caps && !caps.CanRenderCanvas(width, height);
                }
                """,
            Notes = "Browsers asked to encode a format they cannot write silently hand back a PNG; Bmage detects that and " +
                    "throws BmageImageCapabilityException from EncodeAsync rather than mislabelling the bytes - so a plain " +
                    "EncodeAsync with Format = Avif fails on most browsers; always pair it with a fallback. WebP asked for by name " +
                    "encodes everywhere, with Bmage's own encoder where the browser has none - in WebAssembly that holds the UI " +
                    "thread, so there a fallback list passes it over. On a server WebP encodes and AVIF does not. Exceeding the browser's canvas " +
                    "limit (4096px on older iPhones) gives a silently blank canvas: cap at SuggestedMaxWorkingDimension."
        },
        new()
        {
            Id = "size-budget",
            Title = "Hit a file-size budget",
            Intent = "Encode an image so the file is no larger than a given number of bytes, at the best quality that fits.",
            Keywords = "size budget maxfilesize kb mb kilobyte megabyte limit bytes shrink compress smaller reduce quality bisect minquality strategy qualitythendimensions qualityonly dimensionsonly imageencodeexception",
            RunsIn = "Anywhere",
            SeeAlso = "/formats",
            Code = """
                try
                {
                    var encoded = await exporter.EncodeAsync(image, new BmageImageExportOptions
                    {
                        Format = BmageImageFormat.Jpeg,
                        Quality = 0.9,                 // where the search starts
                        MaxFileSize = 150 * 1024,
                        MinQuality = 0.5,              // the floor before dimensions start to shrink
                        MaxFileSizeStrategy = BmageMaxFileSizeStrategy.QualityThenDimensions,
                    });

                    Console.WriteLine($"{encoded.Length} bytes at quality {encoded.Quality:0.00}, {encoded.Width}x{encoded.Height}");
                }
                catch (BmageImageEncodeException ex)
                {
                    // "Cannot reach 153600 bytes for this image (smallest attempt was ...)"
                    Console.WriteLine(ex.Message);
                }
                """,
            Notes = "The search bisects on quality first (down to MinQuality), then shrinks the dimensions if the strategy " +
                    "allows; QualityOnly throws instead of resizing, DimensionsOnly keeps the quality and only resizes. " +
                    "Only lossy formats have a quality to bisect, so a PNG budget is met by shrinking or not at all. " +
                    "Check encoded.Width/Height when the dimensions matter. RunBmagePipeline with maxFileSize runs the " +
                    "same search on a test image and reports the quality and size it lands on."
        },
        new()
        {
            Id = "paste-from-clipboard",
            Title = "Paste an image from the clipboard",
            Intent = "Let users press Ctrl+V on the page, or click a button, to bring in an image from the clipboard.",
            Keywords = "paste clipboard ctrl+v cmd+v listenforpasteasync loadfromclipboardasync permission screenshot",
            RunsIn = "Browser",
            SeeAlso = "/annotate",
            Code = """
                @implements IAsyncDisposable
                @inject BmageImageLoader Loader
                @inject IBmageImageCapabilityProvider Capabilities

                <button disabled="@(!_canRead)" @onclick="PasteAsync">Paste</button>

                @code {
                    private IAsyncDisposable? _listener;
                    private BmageImageBuffer? _image;
                    private bool _canRead;

                    protected override async Task OnAfterRenderAsync(bool firstRender)
                    {
                        if (!firstRender) return;

                        // The paste event carries the image: no permission prompt.
                        _listener = await Loader.ListenForPasteAsync(image =>
                        {
                            Replace(image);
                            return InvokeAsync(StateHasChanged);
                        });

                        // Reading the clipboard directly needs the API and a permission.
                        _canRead = (await Capabilities.GetAsync()).SupportsClipboardRead;
                        StateHasChanged();
                    }

                    private async Task PasteAsync()
                    {
                        if (await Loader.LoadFromClipboardAsync() is { } image) Replace(image);
                    }

                    private void Replace(BmageImageBuffer image)
                    {
                        _image?.Dispose();
                        _image = image;
                    }

                    public async ValueTask DisposeAsync()
                    {
                        if (_listener is not null) await _listener.DisposeAsync();
                        _image?.Dispose();
                    }
                }
                """,
            Notes = "LoadFromClipboardAsync needs a user gesture and usually a permission prompt, and is missing in some " +
                    "browsers and in insecure contexts - check SupportsClipboardRead and keep a file picker as well. Writing " +
                    "to the clipboard (BmageImageExporter.CopyToClipboardAsync) is usually PNG only."
        },
        new()
        {
            Id = "selective-adjustment",
            Title = "Edit only part of a photo: graduated sky, spotlight, highlights",
            Intent = "Apply adjustments through a mask - a gradient, a radial spotlight, a brightness or colour range - instead of to the whole image.",
            Keywords = "mask masked selective adjustment local graduated filter gradient sky radial spotlight vignette luminance highlights shadows colour range brush lasso feather invert",
            RunsIn = "Anywhere",
            SeeAlso = "/layers-and-masks",
            Code = """
                using System.Numerics;
                using Bit.Bmage;

                // Relative units (fractions of the image) make one pipeline fit uploads of any size.
                var sky = BmageMask.Gradient(new Vector2(0, 0), new Vector2(0, 0.55f));
                var subject = new BmageRadialGradientMask(new Vector2(0.4f, 0.5f), 0.25f, 0.35f) { Units = BmageMaskUnits.Relative, Feather = 8 };

                var pipeline = BmageImagePipeline.Create()
                    .AutoOrient()
                    .MaxSize(2048, 2048)
                    // Darken and enrich the sky, fading out towards the horizon.
                    .Masked(sky, p => p.Exposure(-0.7f).Saturation(0.3f))
                    // Recover blown highlights only.
                    .Masked(new BmageLuminanceRangeMask(0.8f, 1f), p => p.Exposure(-0.4f))
                    // Darken everything around the subject.
                    .Masked(subject.Invert(), p => p.Exposure(-0.8f));

                using var graded = await pipeline.ExecuteAsync(photo);
                """,
            Notes = "Where the mask is 0 the pixels are untouched and where it is 255 they are exactly the edit's; in between " +
                    "they mix. A run of adjustments through a mask is one pass, and only over the rows the mask reaches. The " +
                    "masked edit must keep the image's size - no crop or resize inside Masked. Content masks " +
                    "(BmageLuminanceRangeMask, BmageColorRangeMask) select from the pixels the step receives. For a cut-out instead of " +
                    "an edit, ApplyMask multiplies the alpha: .Cover(512, 512).ApplyMask(BmageMask.Ellipse()) is a round avatar, " +
                    "and a BmageBitmapMask plugs in a background removal model's matte."
        },
        new()
        {
            Id = "layers-watermark",
            Title = "Layers: watermark, colour wash and adjustment layers with blend modes",
            Intent = "Place a logo on a photo, tint it, or add an adjustment layer, each with a blend mode, opacity and mask.",
            Keywords = "layer layers watermark logo stamp overlay blend mode multiply screen overlay color luminosity fill adjustment layer opacity composite flatten",
            RunsIn = "Anywhere",
            SeeAlso = "/layers-and-masks",
            Code = """
                using System.Drawing;
                using System.Numerics;
                using Bit.Bmage;

                var document = BmageImageDocument.Create(photo)
                    .AddOperation(new Bit.Bmage.BmageResizeOperation(1920, 1920, Bit.Bmage.BmageResizeMode.Max))
                    // Layer coordinates are those of the pipeline's output.
                    .AddLayer(new BmageImageLayer
                    {
                        Image = logo,                     // not owned: keep it alive while the document is used
                        Bounds = new RectangleF(40, 40, 160, 160),
                        BlendMode = BmageBlendMode.Overlay,
                        Opacity = 0.85f,
                    })
                    .AddLayer(new BmageFillLayer(new BmageRgba32(255, 120, 40))
                    {
                        BlendMode = BmageBlendMode.Screen,
                        Opacity = 0.4f,
                        Mask = BmageMask.Gradient(new Vector2(0, 0.8f), new Vector2(0, 0.3f)),
                    })
                    .AddLayer(new BmageAdjustmentLayer(BmageImagePipeline.Create().Contrast(0.3f)) { Mask = new BmageLuminanceRangeMask(0f, 0.35f) });

                using var rendered = new BmageDocumentRenderer().Render(document, photo);

                // Without a document: BmageLayerCompositor.Flatten(size, background, layers) builds an image from layers alone.
                """,
            Notes = "Layers composite onto the pipeline's output, bottom first, and annotations draw over them. The blend modes " +
                    "are CSS mix-blend-mode's (W3C Compositing and Blending). A BmageAdjustmentLayer edits everything beneath it, " +
                    "layers included, and at full opacity without a mask equals its pipeline exactly. In the editor use " +
                    "context.AddLayerAsync / UpdateLayerAsync(transient: true) / RemoveLayerAsync; the editor previews layers " +
                    "on its proxy and exports them at full resolution."
        },
        new()
        {
            Id = "save-and-replay-edit",
            Title = "Save an edit as JSON and replay it on the server",
            Intent = "Send the edit instead of the pixels: serialise the editor's document, then render it on the original upload at full resolution.",
            Keywords = "json serialize serialise deserialize save load restore persist document edit replay server full resolution bmagejson pipeline preset store database",
            RunsIn = "Anywhere",
            SeeAlso = "/layers-and-masks",
            Code = """
                using Bit.Bmage;

                // Browser: the edit is a few kilobytes, whatever the photo's size.
                var json = BmageJson.Serialize(editor.Document!, new BmageJsonOptions
                {
                    ImageReferences = image => assets.IdOf(image),    // logos and stamps travel by reference
                });

                // Server: replay it on the original upload.
                var document = BmageJson.DeserializeDocument(json, new BmageJsonOptions { ImageResolver = assets.Load });
                using var original = await processor.DecodeAsync(uploadBytes);
                if (original.Size != document.SourceSize) throw new InvalidOperationException("The edit was made for another image.");

                using var rendered = new BmageDocumentRenderer(fonts).Render(document, original);
                var file = await processor.EncodeAsync(rendered, new BmageImageExportOptions { Format = BmageImageFormat.Jpeg, Quality = 0.9 });

                // Or reopen the editor where the user left off: await context.RestoreDocumentAsync(document);
                """,
            Notes = "Every built-in operation, mask, layer and annotation round-trips exactly; pixels are never embedded, which " +
                    "is why images go through ImageReferences and ImageResolver. A custom type needs a codec " +
                    "(BmageJsonOptions.Add<T>) or serialising throws rather than dropping a step. Malformed input throws " +
                    "BmageImageDocumentFormatException naming the location. On the server JPEG, PNG and WebP all encode; only " +
                    "AVIF needs a browser. Give BmageDocumentRenderer a BmageFontTextRasterizer with fonts registered if " +
                    "the edit has text."
        },
        new()
        {
            Id = "memory-bounded-batch",
            Title = "Batch thousands of photos in bounded memory",
            Intent = "Process a very large batch without holding every file and result at once, admitting images by the memory they need.",
            Keywords = "batch thousands large memory budget bounded stream streaming deferred lazy iasyncenumerable maxmemorybytes budgetedpixelallocator estimate peak",
            RunsIn = "Server",
            SeeAlso = "/batch",
            Code = """
                using Bit.Bmage;

                var processor = new BmageImageProcessor();
                var pipeline = BmageImagePipeline.Create().AutoOrient().MaxSize(1600, 1600).Sharpen(0.3f);

                // Files are read only when their turn comes.
                var items = Directory.EnumerateFiles("photos", "*.jpg")
                    .Select(path => BmageBatchItem.Deferred(async ct => (ReadOnlyMemory<byte>)await File.ReadAllBytesAsync(path, ct), Path.GetFileName(path)));

                // Results arrive as they finish and are not kept: save each and let it go.
                await foreach (var result in processor.ProcessBatchStreamAsync(items, pipeline, new BmageBatchOptions
                {
                    MaxConcurrency = 4,
                    MaxMemoryBytes = 768L * 1024 * 1024,   // images start only while their estimated need fits
                    ExportOptions = new BmageImageExportOptions { Format = BmageImageFormat.Jpeg, Quality = 0.82 },
                }))
                {
                    if (result.Output is { } output) await File.WriteAllBytesAsync(Path.Combine("out", result.FileName!), output.Data);
                    else if (result.Error is { } error) Console.Error.WriteLine($"{result.FileName}: {error.Message}");
                }
                """,
            Notes = "MaxMemoryBytes estimates each image's peak from its header before decoding (pipeline.EstimateMemory gives " +
                    "the same numbers), so small photos run several at a time and a huge one runs alone rather than never. " +
                    "It schedules by estimate; for a hard ceiling give the processor a BmageBudgetedPixelAllocator, which refuses " +
                    "an allocation past its budget with BmageImageMemoryBudgetExceededException. Each image's operations run on " +
                    "one thread unless the processor's MaxDegreeOfParallelism gives them more, and every image in flight " +
                    "uses that many: keep MaxConcurrency times MaxDegreeOfParallelism near the cores you have."
        },
        new()
        {
            Id = "remove-plain-background",
            Title = "Make a plain backdrop transparent",
            Intent = "Cut a product, logo or scan out of a uniform background without a segmentation model.",
            Keywords = "remove background transparent backdrop cut out cutout product logo scan white background magic wand flood floodmask png trim",
            RunsIn = "Anywhere",
            SeeAlso = "/retouch",
            Code = """
                using Bit.Bmage;

                var processor = new BmageImageProcessor();
                using var photo = await processor.DecodeAsync(uploadBytes);

                // Flood the backdrop in from the four corners, within 10% of their colour, and make it transparent.
                using var cutout = BmageImagePipeline.Create()
                    .RemoveBackground(tolerance: 0.1f, feather: 0.6f)
                    .Execute(photo);

                // Then trim the transparent border and keep a little room around the subject.
                var pipeline = BmageImagePipeline.Create();
                if (BmageContentBounds.Find(cutout, new BmageTrimOptions { Mode = BmageTrimMode.Transparent, Padding = 12 }) is { } content)
                    pipeline = pipeline.Crop(content);
                using var trimmed = pipeline.Execute(cutout);

                // PNG or WebP keep the transparency; JPEG would fill it with BmageImageExportOptions.Background.
                var file = await processor.EncodeAsync(trimmed, BmageImageExportOptions.Png);
                """,
            Notes = "RemoveBackground is a BmageFloodMask seeded at the corners, inverted, through ApplyMask: it removes the region " +
                    "connected to the corners whose colour is within the tolerance of theirs, so a subject touching a corner in " +
                    "the backdrop's colour is taken with it. Raise the tolerance for a shaded backdrop, lower it for a pale " +
                    "subject. For photos of real scenes plug a segmentation model's matte in as a BmageBitmapMask instead. Trimming " +
                    "reads the pixels, so it is BmageContentBounds.Find followed by an ordinary crop rather than a pipeline step."
        },
        new()
        {
            Id = "level-and-colour-correct",
            Title = "Level a tilted photo and correct its colour",
            Intent = "Straighten a crooked horizon without empty corners and neutralise a colour cast, automatically or from a picked grey.",
            Keywords = "straighten level tilt crooked horizon rotate crop white balance colour cast color cast tungsten auto white balance grey card pick neutral hsl whites blacks",
            RunsIn = "Anywhere",
            SeeAlso = "/retouch",
            Code = """
                using System.Drawing;
                using Bit.Bmage;

                using var photo = await processor.DecodeAsync(uploadBytes);

                // A grey card, a white wall, a shadow on snow: what should have no colour, sampled 5x5 to average out noise.
                var neutral = BmageColorSampler.Sample(photo, new Point(612, 840), radius: 2);

                using var corrected = BmageImagePipeline.Create()
                    .AutoOrient()
                    .WhiteBalance(neutral)                    // or .AutoWhiteBalance() with nothing to pick
                    .Straighten(-2.5)                         // clockwise degrees; crops to the largest rectangle with no empty corner
                    .WhitesBlacks(0.15f, -0.1f)
                    .Hsl(BmageHueBand.Blues, saturation: 0.2f, lightness: -0.15f)
                    .Execute(photo);
                """,
            Notes = "Straighten accepts up to 45 degrees either way and crops by a fraction of the image, so a proxy preview frames " +
                    "what the export will. White balance gains apply to the encoded sRGB values: a picked colour comes out " +
                    "exactly neutral and the rest closely follows; AutoWhiteBalance assumes the mid-tones average to grey and " +
                    "stops at 80% by default, because sunsets and forests are not grey. In a BmageImageDocument add geometric steps " +
                    "with AddOperation(op, keepOverlaysAttached: true) so annotations and layers stay on what they mark."
        },
        new()
        {
            Id = "project-file",
            Title = "Save and reopen a whole edit as a project file",
            Intent = "Store the original, the edit and every image it uses in one file that reopens with every layer and stroke still editable.",
            Keywords = "project save open reopen file bmage zip persist layers editable document original images package archive",
            RunsIn = "Anywhere",
            SeeAlso = "/retouch",
            Code = """
                using Bit.Bmage;

                // Save: the original, the document and the images its layers, masks and annotations use, in one ZIP.
                await using (var file = File.Create("holiday" + BmageProject.FileExtension))
                    await BmageProject.SaveAsync(file, original, document);

                // Open: safe on untrusted files - names, file counts, unpacked sizes and image dimensions are all checked.
                await using var stream = File.OpenRead("holiday.bmage");
                using var project = await BmageProject.LoadAsync(stream, new BmageProjectOptions { MaxUnpackedBytes = 512L * 1024 * 1024 });
                using var rendered = new BmageDocumentRenderer().Render(project.Document, project.Original);

                // In the editor the Export tab does both; from code: await editor.SaveProjectAsync("holiday"), editor.OpenProjectAsync(stream).
                """,
            Notes = "Images are stored as lossless PNG, which keeps the pixels exactly and makes a project of a large photo tens of " +
                    "megabytes. The project owns the original and the document's images until disposed; DetachOriginal and " +
                    "DetachImages hand them on, for instance to a BmageImageEditSession through Own. The original's metadata is " +
                    "removed by default (BmageProjectOptions.OriginalMetadata), like an export, so a shared project does not " +
                    "carry the photo's location. Malformed or hostile archives throw BmageImageDocumentFormatException and leave " +
                    "nothing allocated."
        },
        new()
        {
            Id = "document-scan",
            Title = "Turn a photographed page into a clean scan",
            Intent = "Check a photo of a document is sharp, level its tilted lines, make it black ink on white paper under uneven light, and save it small.",
            Keywords = "document scan scanner page receipt deskew skew tilt level documentskew sharpness blur blurry imagesharpness adaptive threshold sauvola binarize shadow black white 1-bit indexed png maxcolors barcode qr bbscanner",
            RunsIn = "Anywhere",
            SeeAlso = "/scan",
            Code = """
                using Bit.Bmage;

                using var photo = await processor.DecodeAsync(bytes);

                // Measured, not applied: both depend on the pixels, so record their result.
                if (BmageImageSharpness.Measure(photo) < minimumSharpness)   // chosen from your own good and bad samples
                    return Results.BadRequest("The photo is blurred; take it again.");

                var pipeline = BmageImagePipeline.Create();
                if (BmageDocumentSkew.Estimate(photo) is { Confidence: > 0.3 } skew)
                    pipeline = pipeline.Rotate(skew.Angle, BmageRgba32.White, expandCanvas: false);
                pipeline = pipeline.AdaptiveThreshold(radius: 18);    // about the height of a line of text

                using var scan = await pipeline.ExecuteAsync(photo);
                var png = await processor.EncodeAsync(scan, new BmageImageExportOptions
                {
                    Format    = BmageImageFormat.Png,
                    MaxColors = 2,                                     // a 1-bit indexed PNG
                });
                """,
            Notes = "BmageImageSharpness depends on the content as well as the focus, so no fixed threshold suits every kind of " +
                    "image: set it from a few good and bad examples of what your users send. BmageDocumentSkew.Estimate returns the " +
                    "clockwise turn that levels the lines; below a confidence of about 0.3 leave the page as it is. The adaptive " +
                    "threshold compares each pixel with the window around it, so a shadow across the page neither blackens the " +
                    "paper nor loses the text; its radius should be about a line of text. Read barcodes or QR codes from the photo, " +
                    "not the thresholded scan: with the Bit.Bmage.BbScanner package, photo.ReadBarcodes() decodes the Bmage " +
                    "pixels directly and retries a soft photo sharpened, then enlarged."
        },
        new()
        {
            Id = "palette-png-gif-favicon",
            Title = "Indexed PNG, GIF and favicons",
            Intent = "Write a logo, icon or screenshot as a small palette PNG or a GIF, or make a favicon.ico with several sizes.",
            Keywords = "indexed png palette png8 maxcolors dither quantize colours gif encode favicon ico icon icoencoder createfavicon small file logo screenshot",
            RunsIn = "Anywhere",
            SeeAlso = "/formats",
            Code = """
                using Bit.Bmage;

                // At most 64 colours: exact for a logo with fewer, often a third of the full-colour PNG's size.
                var logo = await processor.EncodeAsync(image, new BmageImageExportOptions
                {
                    Format    = BmageImageFormat.Png,
                    MaxColors = 64,
                    Dither    = false,          // flat artwork; leave it on for gradients and photos
                });

                // GIF: one frame, 256 colours, one transparent colour.
                var gif = await processor.EncodeAsync(image, new BmageImageExportOptions { Format = BmageImageFormat.Gif });

                // favicon.ico at 16, 32 and 48 pixels, the image fitted on transparency.
                var favicon = BmageIcoEncoder.CreateFavicon(image);
                """,
            Notes = "MaxColors reduces a photo's colours to the palette, which changes them, so it is off unless set; an " +
                    "image with no more colours than allowed keeps every pixel. In the browser the managed encoder writes " +
                    "indexed PNG and GIF, since no canvas does. GIF has no partial transparency: a pixel under half opaque " +
                    "becomes transparent. Icon images are at most 256 pixels either way; CreateFavicon resizes for you."
        },
    ];

    /// <summary>The listing: every recipe without its code and notes, for picking one.</summary>
    public static BmageRecipeDto[] Summaries { get; } = [.. All.Select(recipe => recipe with { Code = null, Notes = null })];

    /// <summary>A recipe by id, ignoring case, or null.</summary>
    public static BmageRecipeDto? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;

        var key = id.Trim();

        return All.FirstOrDefault(recipe => recipe.Id.Equals(key, StringComparison.OrdinalIgnoreCase));
    }
}
