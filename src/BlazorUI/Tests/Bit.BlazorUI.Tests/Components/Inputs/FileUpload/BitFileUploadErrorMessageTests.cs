using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.FileUpload;

/// <summary>
/// Covers what is the file upload's own of the rejection BitInputErrorContractTests holds every input to: a message about
/// the files as a whole, under the browse button, apart from why each rejected file was refused.
/// </summary>
[TestClass]
public class BitFileUploadErrorMessageTests : BunitTestContext
{
    [TestMethod]
    public void BitFileUploadErrorMessageShouldStandBetweenTheButtonAndTheHint()
    {
        var component = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Description, "Up to 1 MB.");
            parameters.Add(p => p.ErrorMessage, "Uploads are paused.");
        });

        Assert.HasCount(1, component.FindAll(".bit-upl-erm + .bit-upl-dsc"));

        // The button the page shows and the native input behind it are described alike, in the order the two are drawn.
        var expected = $"{component.Find(".bit-upl-erm").Id} {component.Find(".bit-upl-dsc").Id}";
        Assert.AreEqual(expected, component.Find("button.bit-upl-lbl").GetAttribute("aria-describedby"));
        Assert.AreEqual(expected, component.Find(".bit-upl-fi").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitFileUploadErrorMessageShouldStandApartFromTheReasonOfARejectedFile()
    {
        Context.JSInterop.Setup<System.Text.Json.JsonElement>("BitBlazorUI.FileUpload.setup", _ => true)
                         .SetResult(JsJson.Json(new BitFileInfo[] { new() { Name = "big.txt", Size = 2048, FileId = "1", Index = 0 } }));

        var component = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.MaxSize, 1024);
            parameters.Add(p => p.ErrorMessage, "Uploads are paused.");
        });

        component.Find(".bit-upl-fi").Change(string.Empty);

        Assert.AreEqual("The file size is larger than the max size", component.Find(".bit-upl-us").TextContent.Trim());
        Assert.AreEqual("Uploads are paused.", component.Find(".bit-upl-erm").TextContent.Trim());
    }

    [TestMethod]
    public void BitFileUploadDisabledShouldKeepItsMessageWithoutTheState()
    {
        var component = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.ErrorMessage, "Uploads are paused.");
        });

        Assert.AreEqual("Uploads are paused.", component.Find(".bit-upl-erm").TextContent.Trim());
        Assert.IsFalse(component.Find("button.bit-upl-lbl").HasAttribute("aria-invalid"));
    }
}
