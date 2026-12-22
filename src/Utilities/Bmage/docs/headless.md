# Headless processing

Nothing in this library requires a component. The editor is one consumer of the engine, not the engine itself.

## In the browser, without the editor

```razor
@inject BmageImageLoader Loader
@inject BmageImageExporter Exporter

@code {
    async Task<BmageEncodedImage> MakeThumbnail(IBrowserFile file)
    {
        using var image = await Loader.LoadAsync(file);
        using var thumb = await BmageImagePipeline.Create()
            .AutoOrient()
            .MaxSize(320, 320)
            .Sharpen(0.3f)
            .ExecuteAsync(image);

        return await Exporter.EncodeWithFallbackAsync(
            thumb,
            [BmageImageFormat.WebP, BmageImageFormat.Jpeg],
            new BmageImageExportOptions { Quality = 0.8 });
    }
}
```

This is the shape most applications need: shrink an upload before it is sent, so the network and the server never see the
full-resolution original. That holds where .NET runs on the user's device: Interactive WebAssembly, standalone WebAssembly
or Blazor Hybrid. Under Interactive Server, and on Interactive Auto's first visit, `LoadAsync` streams the whole original
to the server first; there, load what `file.RequestImageFileAsync("image/jpeg", 1600, 1600)` returns, which the browser
shrinks before it is sent.

## On a server, with no browser at all

A server, a console tool or a worker takes the `Bit.Bmage` package alone, which has no dependency on Blazor:

```bash
dotnet add package Bit.Bmage
```

```csharp
using Bit.Bmage;   // AddBitBmageHeadlessServices lives here

builder.Services.AddBitBmageHeadlessServices(options =>
{
    options.Limits = BmageImageLimits.Default with { MaxPixels = 30_000_000 };
});
```

```csharp
app.MapPost("/upload", async (IFormFile file, BmageImageProcessor processor) =>
{
    // Cap the upload before reading it; IFormFile reports its length up front.
    if (file.Length > 20 * 1024 * 1024) return Results.BadRequest("Too large.");
    using var buffer = new MemoryStream();
    await file.CopyToAsync(buffer);
    var bytes = buffer.ToArray();

    // Reject before decoding anything.
    var info = processor.Identify(bytes);
    if (info is null) return Results.BadRequest("Not a supported image.");
    if ((long)info.Width * info.Height > 30_000_000) return Results.BadRequest("Too large.");

    try
    {
        var thumbnail = await processor.ProcessAsync(
            bytes,
            BmageImagePipeline.Create().AutoOrient().MaxSize(400, 400),
            new BmageImageExportOptions { Format = BmageImageFormat.Jpeg, Quality = 0.8 });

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
```

An endpoint that takes an `IFormFile` expects an antiforgery token, and most hosts answer with an error without one.
`DisableAntiforgery()` is right for an API whose callers do not authenticate with cookies. Where they do, leave it out,
call `app.UseAntiforgery()` and have the client send the token.

Only the managed codecs exist here: PNG, JPEG, BMP, GIF, WebP, AVIF and ICO for decoding, PNG, JPEG, BMP, GIF, WebP
and ICO for encoding. Asking to encode AVIF throws `BmageImageCapabilityException` with a message saying so.

### WebP on a server

WebP is decoded and encoded in C#, lossy or lossless, with its alpha channel, its EXIF, ICC and XMP metadata, and the
first frame of an animation. Nothing native is loaded, and the decoder checks the declared size against `BmageImageLimits`
before it allocates a pixel, like the others.

```csharp
using var image = await processor.DecodeAsync(bytes);

// The original, losslessly: every pixel kept, the metadata removed.
var original = await processor.EncodeAsync(image, new BmageImageExportOptions { Format = BmageImageFormat.WebP, Lossless = true });

// A display copy, lossy; transparency survives, so a circular avatar keeps its corners clear.
var avatar = await processor.ProcessAsync(
    bytes,
    BmageImagePipeline.Create().AutoOrient().Cover(256, 256),
    new BmageImageExportOptions { Format = BmageImageFormat.WebP, Quality = 0.8 });
```

`Quality` works as it does for JPEG, and `MaxFileSize` searches it the same way. With `Lossless`, quality does not
apply, and a size budget is met by shrinking the dimensions instead.

### AVIF uploads

AVIF is decoded in C# too, so an upload in AVIF can be resized and stored as WebP like any other. The decoder covers the
still images phones, browsers and encoders write: 8, 10 and 12 bits, every chroma subsampling, alpha, film grain, grids
of tiles, rotation, mirroring and clean aperture crops, and the first frame of an image sequence. It reads the colours
as stored and does not colour manage them, so a wide gamut (Display P3, BT.2020) or HDR file decodes with muted
colours; see [Formats](formats.md#avif).

## The pieces

| Type | Purpose |
| --- | --- |
| `BmageImageBuffer` | The pixels. Pooled; dispose it. |
| `BmageImagePipeline` | An immutable list of operations. |
| `BmageImageProcessor` | Decode, process, encode, and batch. Registered directly by `AddBitBmageHeadlessServices`; in a browser app get one from `BmageImageProcessorFactory.GetAsync()` instead. |
| `BmageImageCanvas` | Immediate-mode drawing. |
| `BmageImageCodecRegistry` | Which decoders and encoders are available. |
| `BmageImageDocument` | A non-destructive edit: pipeline plus annotations. |
| `BmageDocumentRenderer` | Renders a document against a source image. |
| `BmageEditHistory` | Undo and redo over documents. |
| `BmageFontTextRasterizer` | Text from a font file, no browser needed. |
| `BmageMask`, `BmageMaskedOperation` | Where an edit applies: shapes, gradients, tone and colour ranges, brushes, mattes. |
| `BmageLayer`, `BmageLayerCompositor` | Image, fill and adjustment layers with blend modes, on a document or on their own. |
| `BmageJson` | Documents and pipelines to and from JSON, to store an edit or replay it elsewhere. |
| `BmageBudgetedPixelAllocator` | A hard ceiling on the pixel memory a request, session or batch may hold. |

## Drawing without a UI

`BmageImageCanvas` is a complete drawing surface. This composes a social card from scratch:

```csharp
using var canvas = BmageImageCanvas.Create(1200, 630, new BmageRgba32(17, 19, 24));

canvas.DrawImage(photo, new RectangleF(700, 0, 500, 630));

// Fade the photo into the panel.
var fade = new BmageLinearGradientPaint(
    new Vector2(700, 0), new Vector2(900, 0),
    [(0f, new BmageRgba32(17, 19, 24, 255)), (1f, new BmageRgba32(17, 19, 24, 0))]);
canvas.FillPath(new BmagePathBuilder().AddRectangle(new RectangleF(700, 0, 200, 630)).Build(), fade);

canvas.FillRoundedRectangle(new RectangleF(60, 60, 160, 40), 20, new BmageRgba32(37, 99, 235));
canvas.DrawText("Release notes", new Vector2(60, 200), new BmageTextStyle
{
    FontSize = 56,
    Bold = true,
    FillColor = BmageRgba32.White,
    MaxWidth = 580,
}, textRasterizer);

var png = await canvas.ExportAsync(BmageImageExportOptions.Png);
```

Available on the canvas: `FillPath`, `StrokePath`, `ErasePath`, `DrawLine`, `DrawRectangle`, `FillRectangle`,
`DrawRoundedRectangle`, `FillRoundedRectangle`, `DrawEllipse`, `FillEllipse`, `FillCircle`, `FillPolygon`,
`DrawPolyline`, `DrawArrow`, `DrawImage`, `DrawText`, plus `Save`, `Restore`, `Translate`, `Scale`, `Rotate`, `ClipTo`
and `ApplyPipeline`.

Paths come from `BmagePathBuilder`: `MoveTo`, `LineTo`, `QuadraticTo`, `CubicTo`, `ArcTo`, `Close`, `AddRectangle`,
`AddRoundedRectangle`, `AddEllipse`, `AddPolygon`, `AddPolyline`. Curves are flattened adaptively.

Fills take a colour or an `IBmagePaint`: `BmageSolidPaint`, `BmageLinearGradientPaint`, `BmageRadialGradientPaint`, or your own.

## Text without a browser

```csharp
var font = BmageFontFile.Load(await File.ReadAllBytesAsync("Inter-Regular.ttf"));
var rasterizer = new BmageFontTextRasterizer()
    .Register("Inter", font)
    .Register("Inter", boldFont, bold: true);

var metrics = rasterizer.Measure("Hello", style);
canvas.DrawText("Hello", position, style, rasterizer);
```

TrueType and OpenType fonts with `glyf` outlines are supported, including composite glyphs, `cmap` formats 0, 4, 6 and
12, horizontal metrics and kerning pairs. CFF (PostScript) outlines are not, and the error says so explicitly rather
than producing blank text.

Text is shaped with the font's OpenType tables - joining forms and ligatures for Arabic and Persian, contextual
alternates, kerning, marks placed on their letters - and each line is ordered by the Unicode Bidirectional Algorithm,
so right-to-left text, and Latin words and numbers inside it, come out as a browser would draw them. A character the
style's font lacks is drawn with the next registered font that has it, so a Latin font and an Arabic one together
cover text mixing the two:

```csharp
var rasterizer = new BmageFontTextRasterizer()
    .Register("Noto Sans", BmageFontFile.Load(await File.ReadAllBytesAsync("NotoSans-Regular.ttf")))
    .Register("Vazirmatn", BmageFontFile.Load(await File.ReadAllBytesAsync("Vazirmatn-Regular.ttf")));

canvas.DrawText("Hello سلام ۱۴۰۵", position, style, rasterizer);
```

Scripts that reorder glyphs within a word (Indic, Southeast Asian) and cursive attachment (Nastaliq) are not shaped;
use `BmageBrowserTextRasterizer` in a browser for those.

## Analysing an image

```csharp
var stats = BmageImageStatistics.Measure(image);

stats.Luminance.Mean;              // exposure
stats.Luminance.GetPercentile(0.5);
stats.Red.Minimum;                 // per-channel range
stats.AverageColor;                // a placeholder or letterbox colour
stats.IsGrayscale;
stats.HasTransparency;

var palette = BmageImageStatistics.GetDominantColors(image, count: 5, ignoreNearWhiteAndBlack: true);
foreach (var c in palette) Console.WriteLine($"{c.Color.ToHex(false)} {c.Percent:0.#}%");
```

Measuring samples on a regular grid by default, which keeps a 24 megapixel photo well under a frame while staying
indistinguishable from a full pass. Pass `maxSamples: 0` to read every pixel.

Two measurements help with photographed documents and uploads:

```csharp
// The variance of the Laplacian, at a fixed analysis size: higher is sharper.
var sharpness = BmageImageSharpness.Measure(photo);
if (sharpness < minimumSharpness) return AskForAnotherPhoto();

// How far the lines of a page are tilted, and how sure the estimate is.
if (BmageDocumentSkew.Estimate(page) is { Confidence: > 0.3 } skew)
    pipeline = pipeline.Rotate(skew.Angle, BmageRgba32.White, expandCanvas: false);   // or Straighten(skew.Angle)
```

`BmageImageSharpness` depends on what is photographed as well as on the focus: a plain wall scores low however sharp it is.
Set the threshold from a few good and bad examples of the images your users send. `BmageDocumentSkew` projects the page's ink
at candidate angles and finds where its rows of text line up, to a twentieth of a degree; `Angle` is the clockwise turn
that levels them, and `Confidence` is about 0.9 for lines of text and below 0.3 for scattered marks. Like trimming, both
depend on the pixels, so they are measurements whose result you record, not operations.

## Placeholders for progressive loading

```csharp
var placeholder = BmageImagePlaceholder.Create(image, columns: 4, rows: 4);

var token = placeholder.ToCompactString();   // 67 characters for the default 4x4 grid, store it beside the row
placeholder.AspectRatio;                     // reserve layout space before the image loads
placeholder.AverageColor;                    // a single-colour fallback

// Later, in the browser or on the server:
var restored = BmageImagePlaceholder.Parse(token, width, height);
using var blurred = restored!.Render(400, 300);   // smooth, no image request
var css = restored.ToCssBackground();             // or render it with CSS gradients alone
```

This is the low-quality image placeholder pattern: show the right colours and shape immediately, then swap in the real
image. A placeholder is small enough to return from a list endpoint without thinking about it.

## Non-destructive editing without the editor

```csharp
var document = BmageImageDocument.Create(source)
    .AddOperation(new BmageCropOperation(100, 100, 800, 600))
    .AddOperation(new BmageBrightnessAdjustment(0.1f))
    .AddAnnotation(new BmageArrowAnnotation { Start = a, End = b });

var history = new BmageEditHistory(document);
history.Push(document.AddAnnotation(label), "Add label");
history.Undo();

using var rendered = new BmageDocumentRenderer(textRasterizer)
    .Render(history.Current, source);
```

A document is a value. Serialise it, send it to a server, or apply it to a different image. Rendering never modifies the
source.

## Replaying an edit made in the browser

`BmageJson` writes a document as JSON and reads it back as the same edit, so the browser can send the edit instead of the
pixels and the server can render it on the original upload at full resolution:

```csharp
app.MapPost("/render/{id}", async (string id, HttpRequest request, BmageImageProcessor processor, BmageFontTextRasterizer fonts) =>
{
    using var reader = new StreamReader(request.Body);
    var document = BmageJson.DeserializeDocument(await reader.ReadToEndAsync(), new BmageJsonOptions
    {
        ImageResolver = reference => assets.Load(reference),   // logos, stamps, mattes the edit refers to
    });

    using var original = await processor.DecodeAsync(await uploads.ReadAsync(id));
    if (original.Size != document.SourceSize) return Results.BadRequest("The edit was made for another image.");

    using var rendered = new BmageDocumentRenderer(fonts).Render(document, original);
    var file = await processor.EncodeAsync(rendered, new BmageImageExportOptions { Format = BmageImageFormat.Jpeg, Quality = 0.9 });
    return Results.File(file.Data, file.MimeType);
});
```

A malformed or hostile document is rejected with `BmageImageDocumentFormatException` saying where, and the pipeline it
describes is bounded by the same `BmageImageLimits` as any other.

## Layers and masks

Selective edits, layers and blend modes need no component either:

```csharp
using var card = BmageLayerCompositor.Flatten(new Size(1200, 630), BmageRgba32.White,
[
    new BmageImageLayer { Image = photo, Bounds = new RectangleF(0, 0, 1200, 630) },
    new BmageFillLayer(new BmageRgba32(10, 20, 60)) { BlendMode = BmageBlendMode.Multiply, Mask = BmageMask.Gradient(new(0, 1), new(0, 0.3f)) },
]);

using var graded = BmageImagePipeline.Create()
    .Masked(new BmageLuminanceRangeMask(0.75f, 1f), highlights => highlights.Exposure(-0.4f))
    .Execute(photo);
```

See [layers-and-masks.md](layers-and-masks.md).

## Batch

```csharp
var result = await processor.ProcessBatchAsync(items, pipeline, new BmageBatchOptions
{
    MaxConcurrency = Environment.ProcessorCount / 2,
    ExportOptions = new BmageImageExportOptions { Format = BmageImageFormat.Jpeg, Quality = 0.82 },
});
```

On a server you can afford more concurrency than in a browser, but each worker still holds a decoded image. Size it
against your memory budget, not your core count alone, and let the budget decide:

```csharp
var items = Directory.EnumerateFiles(inbox, "*.jpg")
    .Select(path => BmageBatchItem.Deferred(async ct => (ReadOnlyMemory<byte>)await File.ReadAllBytesAsync(path, ct), path));

await foreach (var result in processor.ProcessBatchStreamAsync(items, pipeline, new BmageBatchOptions
{
    MaxConcurrency = 8,
    MaxMemoryBytes = 1L << 30,   // images start only while their estimated need fits in 1 GB
    ExportOptions = new BmageImageExportOptions { Format = BmageImageFormat.Jpeg, Quality = 0.82 },
}))
{
    if (result.Output is { } output) await File.WriteAllBytesAsync(Path.ChangeExtension(result.FileName!, ".out.jpg"), output.Data);
}
```

Deferred items are read only when their turn comes and every result is handed on as it completes, so a folder of ten
thousand photos holds only the images in flight.

## Threads

Operations run on one thread by default, which is what a service processing many requests at once wants: the requests
use the cores. A command-line tool or a background job working through one image at a time can spread each operation's
rows over every core, and a 24 megapixel downscale or a rotation then produces exactly the pixels it would on one:

```csharp
builder.Services.AddBitBmageHeadlessServices(options => options.MaxDegreeOfParallelism = Environment.ProcessorCount);
```

Per run, `BmagePipelineExecutionOptions.MaxDegreeOfParallelism` overrides it. In a batch every image in flight uses that
many threads, decoding included, so keep `MaxConcurrency` times `MaxDegreeOfParallelism` near the cores you have.

## Bounding memory per request

```csharp
app.MapPost("/thumbnail", async (IFormFile file) =>
{
    // Each request may hold at most 200 MB of pixels; beyond that it fails before allocating.
    var budget = new BmageBudgetedPixelAllocator(200L * 1024 * 1024);
    var processor = new BmageImageProcessor(BmageImageCodecRegistry.CreateDefault(), budget);
    // ... decode, process and encode as above ...
}).DisableAntiforgery();
```

`BmageImagePipeline.EstimateMemory(size)` gives the expected peak beforehand, from the dimensions alone, so a request can be
refused, queued or routed before anything is decoded.

## Custom codecs

Register your own decoder or encoder and it takes precedence over the built-ins for its formats:

```csharp
var registry = BmageImageCodecRegistry.CreateDefault();
registry.AddDecoder(new MyTiffDecoder());
registry.AddEncoder(new MyTiffEncoder());
var processor = new BmageImageProcessor(registry);
```

See [extending.md](extending.md).
