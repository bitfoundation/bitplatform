namespace Bit.Bmage.Tests.Mcp.Services;

/// <summary>The values a client offers while an argument is being filled in.</summary>
[TestClass]
public class CompletionsTests
{
    [TestMethod]
    [DataRow("name", "pipe", "pipelines")]
    [DataRow("typeName", "ImagePipe", "BmageImagePipeline")]
    [DataRow("path", "Avatar", "Demo/Client/Pages/Avatar.razor")]
    [DataRow("id", "avatar", "avatar-crop")]
    [DataRow("hostingModel", "stand", "standalone-wasm")]
    [DataRow("hostingModel", "hyb", "hybrid")]
    [DataRow("path", "MauiProgram", "Samples/MAUI/MauiProgram.cs")]
    [DataRow("source", "scr", "screenshot")]
    [DataRow("format", "jp", "jpeg")]
    public void Complete_OffersTheValuesOfItsSet(string argument, string typed, string expected)
    {
        var completion = BmageCompletions.Complete(argument, typed);

        CollectionAssert.Contains(completion.Values.ToArray(), expected);
    }

    [TestMethod]
    public void Complete_PrefixesRankAboveSubstrings()
    {
        // BmageCropOperation starts with it after the Bmage prefix; BmageAspectCropOperation, BmageSmartCropOperation and BmageResizeCropOperation only contain it.
        var values = BmageCompletions.Complete("typeName", "Crop").Values;

        Assert.IsGreaterThan(1, values.Count);
        StringAssert.StartsWith(values[0], "BmageCrop", "A substring match outranked a prefix match.");
        Assert.IsTrue(values.Any(value => value.StartsWith("BmageCrop", StringComparison.Ordinal) is false), "Substring matches were left out.");
    }

    [TestMethod]
    public void Complete_TheFreeformArguments_AreStartedOff()
    {
        Assert.IsNotEmpty(BmageCompletions.Complete("symptom", "").Values);
        Assert.IsNotEmpty(BmageCompletions.Complete("request", "avatar").Values);
    }

    [TestMethod]
    public void Complete_AnArgumentItKnowsNothingAbout_IsEmpty_NotAnError()
    {
        Assert.IsEmpty(BmageCompletions.Complete("teleport", "x").Values);
        Assert.IsEmpty(BmageCompletions.Complete(null, null).Values);
    }

    [TestMethod]
    public void Complete_NeverReturnsMoreThanTheProtocolAllows()
    {
        var completion = BmageCompletions.Complete("typeName", "");

        Assert.IsLessThanOrEqualTo(100, completion.Values.Count);
        Assert.AreEqual(BmageApiCatalog.Types.Select(type => type.Name).Distinct().Count(), completion.Total);
        Assert.IsTrue(completion.HasMore);
    }
}
