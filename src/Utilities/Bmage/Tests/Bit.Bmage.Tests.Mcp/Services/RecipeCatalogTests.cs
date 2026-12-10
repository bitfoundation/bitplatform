using System.Text.RegularExpressions;
using Bit.Bmage.Demo.Client;

namespace Bit.Bmage.Tests.Mcp.Services;

/// <summary>
/// The recipes are handed out as correct code, so the checks here are about whether they still are:
/// every type they name exists in this build, every demo page they point at exists, and the review
/// agrees with them (see CodeReviewTests).
/// </summary>
[TestClass]
public class RecipeCatalogTests
{
    [TestMethod]
    public void Recipes_CoverTheFeaturesPeopleAskFor()
    {
        foreach (var id in new[] { "thumbnail", "upload-optimise", "avatar-crop", "strip-location", "annotate-redact-screenshot",
                                   "batch-processing", "editor-basic", "editor-customise", "headless-upload-endpoint", "redact-on-server" })
        {
            Assert.IsNotNull(BmageRecipeCatalog.Find(id), $"There is no '{id}' recipe.");
        }
    }

    [TestMethod]
    public void Recipes_AreWellFormed()
    {
        CollectionAssert.AllItemsAreUnique(BmageRecipeCatalog.All.Select(recipe => recipe.Id).ToArray());

        foreach (var recipe in BmageRecipeCatalog.All)
        {
            Assert.IsTrue(Regex.IsMatch(recipe.Id, "^[a-z0-9]+(-[a-z0-9]+)*$"), $"'{recipe.Id}' is not kebab-case.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(recipe.Code), recipe.Id);
            Assert.IsFalse(string.IsNullOrWhiteSpace(recipe.Notes), recipe.Id);
            Assert.IsFalse(string.IsNullOrWhiteSpace(recipe.Keywords), recipe.Id);
            CollectionAssert.Contains(new[] { "Browser", "Server", "Anywhere" }, recipe.RunsIn, recipe.Id);
        }
    }

    [TestMethod]
    public void Recipes_PointAtDemoPagesThatExist()
    {
        foreach (var recipe in BmageRecipeCatalog.All.Where(recipe => recipe.SeeAlso is not null))
        {
            Assert.IsNotNull(DocsCatalog.FindByPath(recipe.SeeAlso!), $"{recipe.Id} points at {recipe.SeeAlso}, which is not a demo page.");
        }
    }

    /// <summary>
    /// A Bmage type a recipe names has to exist in this build. A renamed type would otherwise be handed
    /// out, verbatim, as working code.
    /// </summary>
    [TestMethod]
    public void Recipes_NameOnlyTypesThatExist()
    {
        var known = BmageApiCatalog.Types.Select(type => type.Name).ToHashSet(StringComparer.Ordinal);
        var namespaces = BmageApiCatalog.Types.Select(type => type.Namespace).ToHashSet(StringComparer.Ordinal);

        // The Bmage-looking names in the code: Image*, Bmage*, *Annotation, *Options, *Exception, Rgba32 and friends.
        var pattern = new Regex(@"\b(?:Image\w+|Bmage\w+|\w+Annotation|Redaction\w+|Metadata\w+|Exif\w+|Batch\w+|MaxFileSizeStrategy|Resize\w+|Resampling\w+|AspectRatio|Anchor|Rgba32|ShapeStyle|BmageStrokeStyle|TextStyle|BmageTextAlignment|BmageTextBaseline|BmageEditorToolKind|DecodeOptions|BmageDocumentRenderer|BmageFontTextRasterizer|BmageBrowserTextRasterizer|BmageEncodedImage|SmartCrop)\b");

        foreach (var recipe in BmageRecipeCatalog.All)
        {
            var code = recipe.Code!;
            var unknown = new List<string>();
            foreach (Match match in pattern.Matches(code))
            {
                // A member, not a type, when set in an initializer (ImageReferences = ...).
                if (Regex.IsMatch(code[(match.Index + match.Length)..], @"^\s*=(?![=>])")) continue;
                if (match.Index > 0 && code[match.Index - 1] == '.')
                {
                    // After a dot a name is a member (options.ImageResolver, BmageImagePipeline.Empty), unless what comes
                    // before it is a namespace: Bit.Bmage.BmageImageLayer names a type like any other, and so does
                    // the namespace it is in.
                    var qualifier = Regex.Match(code[..(match.Index - 1)], @"[\w.]+$").Value;
                    if (qualifier.StartsWith("Bit.Bmage", StringComparison.Ordinal) is false || known.Contains(qualifier[(qualifier.LastIndexOf('.') + 1)..])) continue;
                    if (namespaces.Contains(qualifier) is false) unknown.Add(qualifier);
                }
                // BmageImageDocument.AddAnnotation is a method, not a type.
                if (known.Contains(match.Value) is false && match.Value.StartsWith("Add", StringComparison.Ordinal) is false) unknown.Add(match.Value);
            }

            Assert.IsEmpty(unknown, $"{recipe.Id} names types this build does not have: {string.Join(", ", unknown.Distinct())}.");
        }
    }

    /// <summary>
    /// MaxSize bounds the pixels, not the bytes. The recipe for shrinking an upload sends a byte limit to the export
    /// option an app sets for it and the recipe that shows it - RunBmagePipeline only measures one on a test image.
    /// </summary>
    [TestMethod]
    public void UploadOptimise_SendsAByteLimitToMaxFileSize()
    {
        var notes = BmageRecipeCatalog.Find("upload-optimise")!.Notes!;

        StringAssert.Contains(notes, "MaxFileSize");
        StringAssert.Contains(notes, "size-budget");
        Assert.IsNotNull(BmageRecipeCatalog.Find("size-budget"));
    }

    [TestMethod]
    public void Find_IgnoresCase_AndAnswersNullForTheUnknown()
    {
        Assert.AreEqual("thumbnail", BmageRecipeCatalog.Find(" Thumbnail ")?.Id);
        Assert.IsNull(BmageRecipeCatalog.Find("teleport"));
        Assert.IsNull(BmageRecipeCatalog.Find(null));
    }
}
