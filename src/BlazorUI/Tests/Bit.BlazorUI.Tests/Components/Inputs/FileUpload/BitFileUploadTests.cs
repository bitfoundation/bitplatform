using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Bit.BlazorUI.Tests.Performance;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bunit;

namespace Bit.BlazorUI.Tests.Components.Inputs.FileUpload;

[TestClass]
public class BitFileUploadTests : BunitTestContext
{
    [TestMethod]
    public void BitFileUploadShouldRenderCorrectly()
    {
        var com = RenderComponent<BitFileUpload>();

        var root = com.Find(".bit-upl");
        var input = com.Find(".bit-upl-fi");
        var label = com.Find(".bit-upl-lbl");

        Assert.IsNotNull(root);
        Assert.IsNotNull(input);
        Assert.IsNotNull(label);
        Assert.AreEqual("file", input.GetAttribute("type"));
        Assert.AreEqual("button", label.GetAttribute("type"));
        Assert.AreEqual("Browse", label.TextContent.Trim());
    }

    [TestMethod]
    public void BitFileUploadShouldRenderCustomLabel()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Label, "Select files");
        });

        var label = com.Find(".bit-upl-lbl");

        Assert.AreEqual("Select files", label.TextContent.Trim());
    }

    [TestMethod]
    public void BitFileUploadShouldNotRenderLabelButtonWhenLabelIsEmpty()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Label, string.Empty);
        });

        Assert.AreEqual(0, com.FindAll(".bit-upl-lbl").Count);
    }

    [TestMethod]
    public void BitFileUploadShouldRenderLabelTemplateInsteadOfLabelButton()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.LabelTemplate, "<div class='custom-label'>Custom browse</div>");
        });

        Assert.IsNotNull(com.Find(".custom-label"));
        Assert.AreEqual(0, com.FindAll(".bit-upl-lbl").Count);
    }

    [TestMethod]
    public void BitFileUploadShouldWireUpAriaLabelledByToTheLabelButton()
    {
        var com = RenderComponent<BitFileUpload>();

        var input = com.Find(".bit-upl-fi");
        var label = com.Find(".bit-upl-lbl");

        var buttonId = label.GetAttribute("id");

        Assert.IsNotNull(buttonId);
        Assert.AreEqual(buttonId, input.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitFileUploadShouldPreferAriaLabelOverAriaLabelledBy()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Attach a document");
        });

        var input = com.Find(".bit-upl-fi");

        Assert.AreEqual("Attach a document", input.GetAttribute("aria-label"));
        Assert.IsFalse(input.HasAttribute("aria-labelledby"));
    }

    [TestMethod,
       DataRow(true),
       DataRow(false)
    ]
    public void BitFileUploadMultipleAttributeTest(bool isMultiple)
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, isMultiple);
        });

        var bitFileUpload = com.Find(".bit-upl-fi");

        Assert.AreEqual(isMultiple, bitFileUpload.HasAttribute("multiple"));
    }

    [TestMethod]
    public void BitFileUploadAcceptAttributeTest()
    {
        var allowedExtensions = new List<string> { ".mp4", ".mp3" };

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AllowedExtensions, allowedExtensions);
        });

        var bitFileUpload = com.Find(".bit-upl-fi");
        var attribute = bitFileUpload.GetAttribute("accept");

        Assert.AreEqual(".mp4,.mp3", attribute);
    }

    [TestMethod]
    public void BitFileUploadShouldNotSetAcceptAttributeByDefault()
    {
        var com = RenderComponent<BitFileUpload>();

        var input = com.Find(".bit-upl-fi");

        // the default AllowedExtensions (["*"]) must not produce an accept attribute
        Assert.IsFalse(input.HasAttribute("accept"));
    }

    [TestMethod]
    public void BitFileUploadShouldNormalizeAllowedExtensionsInTheAcceptAttribute()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            // the leading dot is optional and the entries get trimmed; MIME types pass through untouched.
            parameters.Add(p => p.AllowedExtensions, new[] { "jpg", " .png ", "image/webp" });
        });

        var input = com.Find(".bit-upl-fi");

        Assert.AreEqual(".jpg,.png,image/webp", input.GetAttribute("accept"));
    }

    [TestMethod]
    public void BitFileUploadShouldPreferAcceptOverAllowedExtensions()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Accept, "image/*");
            parameters.Add(p => p.AllowedExtensions, new[] { ".pdf" });
        });

        var input = com.Find(".bit-upl-fi");

        Assert.AreEqual("image/*", input.GetAttribute("accept"));
    }

    [TestMethod]
    public void BitFileUploadShouldApplyClassesAndStylesToRoot()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Classes, new BitFileUploadClassStyles { Root = "custom-root" });
            parameters.Add(p => p.Styles, new BitFileUploadClassStyles { Root = "background-color: red;" });
        });

        var root = com.Find(".bit-upl");

        Assert.IsTrue(root.ClassList.Contains("custom-root"));
        Assert.IsTrue(root.GetAttribute("style")!.Contains("background-color: red"));
    }

    [TestMethod]
    public void BitFileUploadShouldHideLabelButtonWhenHideLabelIsSet()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.HideLabel, true);
        });

        Assert.AreEqual(0, com.FindAll(".bit-upl-lbl").Count);
    }

    [TestMethod]
    public void BitFileUploadShouldRenderDescriptionAndWireItToTheLabelButton()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Description, "Up to 5 MB.");
        });

        var label = com.Find(".bit-upl-lbl");
        var description = com.Find(".bit-upl-dsc");

        Assert.AreEqual("Up to 5 MB.", description.TextContent.Trim());
        Assert.AreEqual(description.GetAttribute("id"), label.GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitFileUploadShouldPreferDescriptionTemplateOverDescription()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Description, "plain text");
            parameters.Add(p => p.DescriptionTemplate, "<b class='custom-description'>rich text</b>");
        });

        var description = com.Find(".bit-upl-dsc");

        Assert.IsNotNull(com.Find(".custom-description"));
        Assert.IsFalse(description.TextContent.Contains("plain text"));
    }

    [TestMethod]
    public void BitFileUploadShouldNotRenderDescriptionContainerByDefault()
    {
        var com = RenderComponent<BitFileUpload>();

        Assert.AreEqual(0, com.FindAll(".bit-upl-dsc").Count);
    }

    [TestMethod]
    public void BitFileUploadOverallProgressShouldBeZeroWithoutFiles()
    {
        var com = RenderComponent<BitFileUpload>();

        Assert.AreEqual(0, com.Instance.TotalSize);
        Assert.AreEqual(0, com.Instance.TotalUploadedSize);
        Assert.AreEqual(0, com.Instance.OverallUploadProgress);
    }

    [TestMethod]
    public void BitFileUploadShouldRenderLiveRegion()
    {
        var com = RenderComponent<BitFileUpload>();

        var liveRegion = com.Find(".bit-upl-lvr");

        Assert.AreEqual("status", liveRegion.GetAttribute("role"));
        Assert.AreEqual("polite", liveRegion.GetAttribute("aria-live"));
    }

    [TestMethod]
    public void BitFileUploadShouldApplyClassesAndStylesToLabel()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Classes, new BitFileUploadClassStyles { Label = "custom-label" });
            parameters.Add(p => p.Styles, new BitFileUploadClassStyles { Label = "color: blue;" });
        });

        var label = com.Find(".bit-upl-lbl");

        Assert.IsTrue(label.ClassList.Contains("custom-label"));
        Assert.IsTrue(label.GetAttribute("style")!.Contains("color: blue"));
    }

    [TestMethod,
       DataRow(true),
       DataRow(false)
    ]
    public void BitFileUploadDisabledTest(bool isEnabled)
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        var bitFileUpload = com.Find(".bit-upl");
        var bitFileUploadInput = com.Find(".bit-upl-fi");

        if (isEnabled)
        {
            Assert.IsFalse(bitFileUpload.ClassList.Contains("bit-dis"));
            Assert.IsFalse(bitFileUploadInput.HasAttribute("disabled"));
        }
        else
        {
            Assert.IsTrue(bitFileUpload.ClassList.Contains("bit-dis"));
            Assert.IsTrue(bitFileUploadInput.HasAttribute("disabled"));
        }
    }

    [TestMethod]
    public void BitFileUploadShouldDisableTheLabelButtonWhenDisabled()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
        });

        Assert.IsTrue(com.Find(".bit-upl-lbl").HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitFileUploadShouldWireTheDescriptionToTheInputToo()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Description, "Up to 5 MB.");
        });

        var input = com.Find(".bit-upl-fi");
        var description = com.Find(".bit-upl-dsc");

        Assert.AreEqual(description.GetAttribute("id"), input.GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitFileUploadShouldRenderTheSelectedFiles()
    {
        SetupFiles([new() { Name = "one.txt", Size = 1024, FileId = "1", Index = 0 },
                    new() { Name = "two.txt", Size = 2048, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
        });

        SelectFiles(com);

        var items = com.FindAll(".bit-upl-itm");

        Assert.HasCount(2, items);
        Assert.AreEqual("one.txt", com.FindAll(".bit-upl-fn")[0].TextContent.Trim());
        Assert.AreEqual("two.txt", com.FindAll(".bit-upl-fn")[1].TextContent.Trim());
        Assert.AreEqual(2, com.Instance.Files.Count);
    }

    [TestMethod]
    public void BitFileUploadShouldNotRenderTheFileListWhenHideFileViewIsSet()
    {
        SetupFiles([new() { Name = "one.txt", Size = 1024, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.HideFileView, true);
        });

        SelectFiles(com);

        Assert.IsEmpty(com.FindAll(".bit-upl-itm"));
        Assert.AreEqual(1, com.Instance.Files.Count);
    }

    [TestMethod]
    public void BitFileUploadShouldRejectAFileLargerThanMaxSize()
    {
        SetupFiles([new() { Name = "big.txt", Size = 2048, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.MaxSize, 1024);
        });

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[0].Status);
        Assert.AreEqual("The file size is larger than the max size", com.Find(".bit-upl-us").TextContent.Trim());
    }

    [TestMethod]
    public void BitFileUploadShouldRejectAFileSmallerThanMinSize()
    {
        SetupFiles([new() { Name = "tiny.txt", Size = 8, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.MinSize, 1024);
            parameters.Add(p => p.MinSizeErrorMessage, "Too small");
        });

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[0].Status);
        Assert.AreEqual("Too small", com.Find(".bit-upl-us").TextContent.Trim());
    }

    [TestMethod]
    public void BitFileUploadShouldRejectAFileWithANotAllowedExtension()
    {
        SetupFiles([new() { Name = "doc.pdf", Size = 1024, FileId = "1", Index = 0 },
                    new() { Name = "photo.JPG", Size = 1024, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            // the leading dot is optional and the matching is case-insensitive.
            parameters.Add(p => p.AllowedExtensions, new[] { "jpg" });
        });

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[0].Status);
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[1].Status);
    }

    [TestMethod]
    public void BitFileUploadShouldMatchWildcardMimeTypesInAllowedExtensions()
    {
        SetupFiles([new() { Name = "photo", ContentType = "image/png", Size = 1024, FileId = "1", Index = 0 },
                    new() { Name = "clip", ContentType = "video/mp4", Size = 1024, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.AllowedExtensions, new[] { "image/*" });
        });

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[0].Status);
        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[1].Status);
    }

    [TestMethod]
    public void BitFileUploadShouldRejectTheFilesBeyondMaxCount()
    {
        SetupFiles([new() { Name = "a.txt", Size = 1024, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 1024, FileId = "2", Index = 1 },
                    new() { Name = "c.txt", Size = 1024, FileId = "3", Index = 2 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.MaxCount, 2);
        });

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[0].Status);
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[1].Status);
        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[2].Status);
        Assert.AreEqual("The maximum number of files is exceeded", com.Instance.Files[2].Message);
    }

    [TestMethod]
    public void BitFileUploadShouldNotLetARejectedFileConsumeAMaxCountSlot()
    {
        SetupFiles([new() { Name = "huge.txt", Size = 9999, FileId = "1", Index = 0 },
                    new() { Name = "a.txt", Size = 10, FileId = "2", Index = 1 },
                    new() { Name = "b.txt", Size = 10, FileId = "3", Index = 2 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.MaxCount, 2);
            parameters.Add(p => p.MaxSize, 1024);
        });

        SelectFiles(com);

        // the oversized file is out for its size, so the two good files still both fit under the cap.
        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[0].Status);
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[1].Status);
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[2].Status);
    }

    [TestMethod]
    public void BitFileUploadShouldRejectAFileThroughTheFileValidator()
    {
        SetupFiles([new() { Name = "empty.txt", Size = 0, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.FileValidator, file => file.Size == 0 ? "Empty files are not allowed" : null);
        });

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[0].Status);
        Assert.AreEqual("Empty files are not allowed", com.Instance.Files[0].Message);
    }

    [TestMethod]
    public void BitFileUploadShouldInvalidateOnlyItsOwnFileWhenTheValidatorThrows()
    {
        SetupFiles([new() { Name = "a.txt", Size = 10, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 20, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.FileValidator, file => file.Size == 10 ? throw new System.InvalidOperationException("boom") : null);
        });

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[0].Status);
        Assert.AreEqual("boom", com.Instance.Files[0].Message);
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[1].Status);
    }

    [TestMethod]
    public void BitFileUploadShouldReportTheRejectedFilesThroughOnInvalid()
    {
        SetupFiles([new() { Name = "a.txt", Size = 10, FileId = "1", Index = 0 },
                    new() { Name = "big.txt", Size = 9999, FileId = "2", Index = 1 }]);

        BitFileInfo[]? invalidFiles = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.MaxSize, 1024);
            parameters.Add(p => p.OnInvalid, files => invalidFiles = files);
        });

        SelectFiles(com);

        Assert.IsNotNull(invalidFiles);
        Assert.HasCount(1, invalidFiles);
        Assert.AreEqual("big.txt", invalidFiles[0].Name);
    }

    [TestMethod]
    public void BitFileUploadShouldNotInvokeOnInvalidWhenEveryFileIsAccepted()
    {
        SetupFiles([new() { Name = "a.txt", Size = 10, FileId = "1", Index = 0 }]);

        var invoked = false;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnInvalid, _ => invoked = true);
        });

        SelectFiles(com);

        Assert.IsFalse(invoked);
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotUploadARejectedFile()
    {
        SetupFiles([new() { Name = "big.txt", Size = 9999, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.MaxSize, 1024);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldCompleteAFileOnASuccessfulResponse()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        BitFileInfo? completed = null;
        BitFileInfo[]? allComplete = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnUploadComplete, file => completed = file);
            parameters.Add(p => p.OnAllUploadsComplete, files => allComplete = files);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);

        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, "done"));

        Assert.AreEqual(BitFileUploadStatus.Completed, com.Instance.Files[0].Status);
        Assert.AreEqual(100, com.Instance.Files[0].TotalUploadedSize);
        Assert.AreEqual(BitFileUploadStatus.Completed, com.Instance.UploadStatus);
        Assert.IsNotNull(completed);
        Assert.IsNotNull(allComplete);
        Assert.AreEqual("File upload succeeded", com.Find(".bit-upl-us").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitFileUploadShouldFailAFileOnAnErrorResponse()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        BitFileInfo? failed = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnUploadFailed, file => failed = file);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));

        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);
        Assert.AreEqual("boom", com.Instance.Files[0].Message);
        Assert.AreEqual(0, com.Instance.Files[0].TotalUploadedSize);
        Assert.IsNotNull(failed);
    }

    [TestMethod]
    public async Task BitFileUploadShouldOfferARetryButtonOnAFailedFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));

        var button = com.Find(".bit-upl-usi");

        Assert.AreEqual("Retry", button.GetAttribute("title"));
        Assert.AreEqual("Retry a.txt", button.GetAttribute("aria-label"));
        Assert.IsTrue(button.QuerySelector("i")!.ClassList.Contains("bit-icon--Refresh"));
    }

    [TestMethod]
    public void BitFileUploadShouldOfferAnUploadButtonOnAPendingFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        var button = com.Find(".bit-upl-usi");

        Assert.AreEqual("Upload", button.GetAttribute("title"));
        Assert.IsTrue(button.QuerySelector("i")!.ClassList.Contains("bit-icon--Play"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldRespectTheCustomRetryIconAndTitle()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.RetryIcon, BitIconInfo.Fa("solid rotate"));
            parameters.Add(p => p.RetryButtonTitle, "Try again");
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));

        var button = com.Find(".bit-upl-usi");

        Assert.AreEqual("Try again", button.GetAttribute("title"));
        Assert.IsTrue(button.QuerySelector("i")!.ClassList.Contains("fa-rotate"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldRetryAFailedFileAutomatically()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AutoRetries, 1);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        // the first failure is absorbed by the automatic retry, which puts the file back in flight.
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);

        // the budget is spent by then, so the second failure settles the file.
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));
        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotFailAFilePausedWhileItsRetryWasPending()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AutoRetries, 1);
            parameters.Add(p => p.AutoRetryDelay, System.TimeSpan.FromMilliseconds(300));
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        // the pause lands while the retry is still waiting out its delay: the two are made in one turn of the
        // renderer's dispatcher, which is where that delay resumes, so it cannot run out in between. made one
        // after the other from the test, a test thread held up for longer than the 300 ms delay would let the retry
        // start the upload again first, and the test would pass without the pause ever meeting a pending retry.
        Task failing = Task.CompletedTask;
        await com.InvokeAsync(() =>
        {
            failing = com.Instance.__HandleChunkUpload(0, 500, "boom");

            return com.Instance.PauseUpload();
        });
        await failing;

        Assert.AreEqual(BitFileUploadStatus.Paused, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldGiveAManualRetryAFreshAutomaticBudget()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AutoRetries, 1);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));

        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);

        await com.InvokeAsync(() => com.Instance.Upload(com.Instance.Files[0]));

        // the manual retry starts over with a full budget, so this failure is absorbed again.
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));

        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldResumeAChunkedFileFromItsLastCompletedChunk()
    {
        SetupFiles([new() { Name = "a.txt", Size = 3 * 512 * 1024, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ChunkedUpload, true);
            parameters.Add(p => p.ChunkSize, 512L * 1024);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, string.Empty));

        Assert.AreEqual(512 * 1024, com.Instance.Files[0].TotalUploadedSize);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);

        // a failed chunk leaves the bytes of the chunks before it counted as uploaded.
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));

        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);
        Assert.AreEqual(512 * 1024, com.Instance.Files[0].TotalUploadedSize);
    }

    [TestMethod]
    public async Task BitFileUploadShouldPauseAndResumeAFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.PauseUpload());

        Assert.AreEqual(BitFileUploadStatus.Paused, com.Instance.Files[0].Status);

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldCancelAPausedFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.PauseUpload());
        await com.InvokeAsync(() => com.Instance.CancelUpload());

        Assert.AreEqual(BitFileUploadStatus.Canceled, com.Instance.Files[0].Status);
        Assert.AreEqual("File upload canceled", com.Find(".bit-upl-us").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitFileUploadShouldIgnoreALateResponseOfACanceledFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.CancelUpload());

        // the abort of the in-flight request comes back as a failure, which must not undo the cancellation.
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 0, string.Empty));

        Assert.AreEqual(BitFileUploadStatus.Canceled, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldStartOnlyAsManyFilesAsConcurrentUploadsAllows()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 },
                    new() { Name = "c.txt", Size = 100, FileId = "3", Index = 2 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.ConcurrentUploads, 1);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[1].Status);
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[2].Status);

        // the file settling hands its slot over to the next one waiting in the queue.
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, string.Empty));

        Assert.AreEqual(BitFileUploadStatus.Completed, com.Instance.Files[0].Status);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[1].Status);
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[2].Status);

        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(1, 200, string.Empty));

        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[2].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldStartEveryFileAtOnceWithoutAConcurrencyLimit()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.IsTrue(com.Instance.Files.All(f => f.Status == BitFileUploadStatus.InProgress));
    }

    [TestMethod]
    public async Task BitFileUploadShouldFreeAConcurrencySlotWhenAFileIsPaused()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.ConcurrentUploads, 1);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.PauseUpload(com.Instance.Files[0]));

        Assert.AreEqual(BitFileUploadStatus.Paused, com.Instance.Files[0].Status);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[1].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldReportTheOverallProgressOfTheBatch()
    {
        SetupFiles([new() { Name = "a.txt", Size = 300, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
        });

        SelectFiles(com);

        Assert.AreEqual(400, com.Instance.TotalSize);
        Assert.AreEqual(0, com.Instance.OverallUploadProgress);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, string.Empty));

        // the bigger file weighs three quarters of the batch.
        Assert.AreEqual(300, com.Instance.TotalUploadedSize);
        Assert.AreEqual(75, com.Instance.OverallUploadProgress);
    }

    [TestMethod]
    public void BitFileUploadShouldLeaveTheRejectedFilesOutOfTheOverallProgress()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "big.txt", Size = 9999, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.MaxSize, 1024);
        });

        SelectFiles(com);

        Assert.AreEqual(100, com.Instance.TotalSize);
    }

    [TestMethod]
    public async Task ATickOfTheProgressShouldRenderTheRowOfItsFileAlone()
    {
        SetupFiles([.. Enumerable.Range(0, 4).Select(i => new BitFileInfo { Name = $"{i}.txt", Size = 100, FileId = $"{i}", Index = i })]);

        var com = RenderComponent<BitFileUpload>(p => p.Add(c => c.Multiple, true));

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        using var log = RenderLog.Start(Renderer, com);

        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(2, 40));

        Assert.AreEqual(1, log.Of<_BitFileUploadItem>());
        Assert.HasCount(1, com.FindAll("[aria-valuenow='40']"));

        // What the rows draw of the component.
        com.Render(p => p.Add(c => c.Disabled, true));
        Assert.AreEqual(5, log.Of<_BitFileUploadItem>());
    }

    [TestMethod]
    public async Task BitFileUploadShouldRenderTheProgressBarOfARunningFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 40));

        var progressBar = com.Find(".bit-upl-pgb");

        Assert.AreEqual("40", progressBar.GetAttribute("aria-valuenow"));
        Assert.AreEqual("a.txt", progressBar.GetAttribute("aria-label"));
        Assert.AreEqual("40%", com.Find(".bit-upl-pct").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitFileUploadShouldDropTheStaleProgressOfAnAbortedRequestOnResume()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 60));
        await com.InvokeAsync(() => com.Instance.PauseUpload());

        // a non chunked upload starts over from the first byte, so the bytes of the aborted
        // request must not be left on the file pretending to be progress.
        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual(0, com.Instance.Files[0].LastChunkUploadedSize);
        Assert.AreEqual("0%", com.Find(".bit-upl-pct").TextContent.Trim());
    }

    [TestMethod]
    public void BitFileUploadShouldFormatTheFileSizeThroughTheFileSizeFormatter()
    {
        SetupFiles([new() { Name = "a.txt", Size = 2048, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.FileSizeFormatter, size => $"{size} B");
        });

        SelectFiles(com);

        Assert.AreEqual("0 B/2048 B", com.Find(".bit-upl-fs").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitFileUploadShouldResetTheWholeState()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.Reset());

        Assert.IsEmpty(com.Instance.Files);
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.UploadStatus);
        Assert.IsEmpty(com.FindAll(".bit-upl-itm"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldRemoveAFileThatNeverReachedTheServerWithoutARequest()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        BitFileInfo? removed = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowRemoveButton, true);
            parameters.Add(p => p.OnRemoveComplete, file => removed = file);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        Assert.AreEqual(BitFileUploadStatus.Removed, com.Instance.Files[0].Status);
        Assert.IsNotNull(removed);
        Assert.IsEmpty(com.FindAll(".bit-upl-itm"));
    }

    [TestMethod]
    public void BitFileUploadShouldAppendTheNewSelectionToTheExistingFiles()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Append, true);
        });

        SelectFiles(com);

        SetupFiles([new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 }]);

        SelectFiles(com);

        Assert.AreEqual(2, com.Instance.Files.Count);
        Assert.AreEqual("a.txt", com.Instance.Files[0].Name);
        Assert.AreEqual("b.txt", com.Instance.Files[1].Name);
    }

    [TestMethod]
    public void BitFileUploadShouldReplaceTheExistingFilesWithoutAppend()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        SetupFiles([new() { Name = "b.txt", Size = 100, FileId = "2", Index = 0 }]);

        SelectFiles(com);

        Assert.AreEqual(1, com.Instance.Files.Count);
        Assert.AreEqual("b.txt", com.Instance.Files[0].Name);
    }

    [TestMethod]
    public void BitFileUploadShouldAnnounceTheSelection()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "big.txt", Size = 9999, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.MaxSize, 1024);
        });

        SelectFiles(com);

        // the zero width space that keeps consecutive announcements distinct is not part of the message.
        var announcement = com.Find(".bit-upl-lvr").TextContent.Trim('​', ' ');

        Assert.AreEqual("2 files selected. 1 not allowed.", announcement);
    }

    [TestMethod]
    public void BitFileUploadShouldAnnounceThroughTheAnnouncementProvider()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AnnouncementProvider, files => $"{files.Count} attachment(s)");
        });

        SelectFiles(com);

        Assert.AreEqual("1 attachment(s)", com.Find(".bit-upl-lvr").TextContent.Trim('​', ' '));
    }

    [TestMethod]
    public void BitFileUploadShouldRenderTheFileViewTemplateInsteadOfTheDefaultItem()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.FileViewTemplate, file => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-item");
                builder.AddContent(2, file.Name);
                builder.CloseElement();
            });
        });

        SelectFiles(com);

        Assert.AreEqual("a.txt", com.Find(".custom-item").TextContent.Trim());
        Assert.IsEmpty(com.FindAll(".bit-upl-itm"));
        // the wrapper of a templated file keeps carrying the listitem role of the list it lives in.
        Assert.HasCount(1, com.FindAll("[role='list'] > [role='listitem']"));
    }

    [TestMethod]
    public void BitFileUploadShouldApplyTheStatusClassOfEachFile()
    {
        SetupFiles([new() { Name = "big.txt", Size = 9999, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.MaxSize, 1024);
        });

        SelectFiles(com);

        Assert.IsTrue(com.Find(".bit-upl-itm").ClassList.Contains("bit-upl-fld"));
    }

    [TestMethod]
    public void BitFileUploadShouldRejectTheFilesBeyondMaxTotalSize()
    {
        SetupFiles([new() { Name = "a.txt", Size = 600, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 300, FileId = "2", Index = 1 },
                    new() { Name = "c.txt", Size = 400, FileId = "3", Index = 2 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.MaxTotalSize, 1000);
        });

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[0].Status);
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[1].Status);
        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[2].Status);
        Assert.AreEqual("The total size of the files is larger than the max total size", com.Instance.Files[2].Message);
    }

    [TestMethod]
    public async Task BitFileUploadShouldTakeBackAFileRejectedByMaxCountOnceARemovalFreesUpRoom()
    {
        SetupFiles([new() { Name = "a.txt", Size = 10, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 10, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.MaxCount, 1);
        });

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[1].Status);

        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[1].Status);
        Assert.IsNull(com.Instance.Files[1].Message);
    }

    [TestMethod]
    public async Task BitFileUploadShouldKeepAFileRejectedByItsOwnSizeRejectedAfterARemoval()
    {
        SetupFiles([new() { Name = "a.txt", Size = 10, FileId = "1", Index = 0 },
                    new() { Name = "big.txt", Size = 9999, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.MaxSize, 1024);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        // freeing up room says nothing about a file that is too big on its own.
        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[1].Status);
        Assert.AreEqual("The file size is larger than the max size", com.Instance.Files[1].Message);
    }

    [TestMethod]
    public void BitFileUploadShouldRejectADuplicateWhenAllowDuplicatesIsOff()
    {
        SetupFiles([new() { Name = "a.txt", Size = 10, LastModified = 5, FileId = "1", Index = 0 },
                    new() { Name = "a.txt", Size = 10, LastModified = 5, FileId = "2", Index = 1 },
                    new() { Name = "a.txt", Size = 20, LastModified = 5, FileId = "3", Index = 2 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.AllowDuplicates, false);
        });

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[0].Status);
        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[1].Status);
        Assert.AreEqual("The file is already selected", com.Instance.Files[1].Message);
        // a different size makes it a different file.
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[2].Status);
    }

    [TestMethod]
    public void BitFileUploadShouldAllowDuplicatesByDefault()
    {
        SetupFiles([new() { Name = "a.txt", Size = 10, LastModified = 5, FileId = "1", Index = 0 },
                    new() { Name = "a.txt", Size = 10, LastModified = 5, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
        });

        SelectFiles(com);

        Assert.IsTrue(com.Instance.Files.All(f => f.Status == BitFileUploadStatus.Pending));
    }

    [TestMethod]
    public async Task BitFileUploadShouldTakeBackADuplicateOnceTheOriginalIsRemoved()
    {
        SetupFiles([new() { Name = "a.txt", Size = 10, LastModified = 5, FileId = "1", Index = 0 },
                    new() { Name = "a.txt", Size = 10, LastModified = 5, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.AllowDuplicates, false);
        });

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[1].Status);

        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[1].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotTakeBackAFileThatAlreadyUploaded()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.Append, true);
            parameters.Add(p => p.MaxCount, 1);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, string.Empty));

        Assert.AreEqual(BitFileUploadStatus.Completed, com.Instance.Files[0].Status);

        SetupFiles([new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 }]);

        SelectFiles(com);

        // the completed file holds the only slot, so it is the newcomer that is turned away.
        Assert.AreEqual(BitFileUploadStatus.Completed, com.Instance.Files[0].Status);
        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[1].Status);
    }

    [TestMethod]
    public void BitFileUploadShouldNotSetTheCaptureAttributeByDefault()
    {
        var com = RenderComponent<BitFileUpload>();

        Assert.IsFalse(com.Find(".bit-upl-fi").HasAttribute("capture"));
    }

    [TestMethod,
       DataRow("user"),
       DataRow("environment")
    ]
    public void BitFileUploadShouldRenderTheCaptureAttribute(string capture)
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Capture, capture);
        });

        Assert.AreEqual(capture, com.Find(".bit-upl-fi").GetAttribute("capture"));
    }

    [TestMethod,
       DataRow(true),
       DataRow(false)
    ]
    public void BitFileUploadShouldRenderTheWebkitdirectoryAttribute(bool directory)
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Directory, directory);
        });

        Assert.AreEqual(directory, com.Find(".bit-upl-fi").HasAttribute("webkitdirectory"));
    }

    [TestMethod,
       DataRow(null, "bit-upl-fil"),
       DataRow(BitVariant.Fill, "bit-upl-fil"),
       DataRow(BitVariant.Outline, "bit-upl-otl"),
       DataRow(BitVariant.Text, "bit-upl-txt")
    ]
    public void BitFileUploadShouldApplyTheVariantClass(BitVariant? variant, string expectedClass)
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Variant, variant);
        });

        Assert.IsTrue(com.Find(".bit-upl").ClassList.Contains(expectedClass));
    }

    [TestMethod,
       DataRow(BitColor.Primary, "bit-upl-pri"),
       DataRow(BitColor.Success, "bit-upl-suc"),
       DataRow(BitColor.Error, "bit-upl-err"),
       DataRow(BitColor.PrimaryBorder, "bit-upl-pbr")
    ]
    public void BitFileUploadShouldApplyTheColorClass(BitColor color, string expectedClass)
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Color, color);
        });

        Assert.IsTrue(com.Find(".bit-upl").ClassList.Contains(expectedClass));
    }

    [TestMethod,
       DataRow(BitSize.Small, "bit-upl-sm"),
       DataRow(BitSize.Medium, "bit-upl-md"),
       DataRow(BitSize.Large, "bit-upl-lg")
    ]
    public void BitFileUploadShouldApplyTheSizeClass(BitSize size, string expectedClass)
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Size, size);
        });

        Assert.IsTrue(com.Find(".bit-upl").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitFileUploadShouldPublishNoColorOrSizeWhileTheyAreUnset()
    {
        var com = RenderComponent<BitFileUpload>();

        // An unset Color or Size publishes nothing, so the public --bit-FileUpload-* variables restyle the default
        // while an explicit value - which does publish its class - wins over them.
        var root = com.Find(".bit-upl");
        var published = new[]
        {
            "bit-upl-pri", "bit-upl-sec", "bit-upl-ter", "bit-upl-inf", "bit-upl-suc", "bit-upl-wrn", "bit-upl-swr", "bit-upl-err",
            "bit-upl-pbg", "bit-upl-sbg", "bit-upl-tbg", "bit-upl-pfg", "bit-upl-sfg", "bit-upl-tfg", "bit-upl-pbr", "bit-upl-sbr", "bit-upl-tbr",
            "bit-upl-sm", "bit-upl-md", "bit-upl-lg",
        };

        foreach (var cssClass in published)
        {
            Assert.IsFalse(root.ClassList.Contains(cssClass), $"An unset parameter published {cssClass}.");
        }
    }

    [TestMethod]
    public void BitFileUploadShouldNotLetTheColorClassCollideWithTheProgressBarClass()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            // the PrimaryBorder role class is bit-upl-pbr, so the progress bar has to be named otherwise.
            parameters.Add(p => p.Color, BitColor.PrimaryBorder);
        });

        SelectFiles(com);

        Assert.IsFalse(com.Find(".bit-upl").ClassList.Contains("bit-upl-pgb"));
    }

    [TestMethod]
    public void BitFileUploadShouldRenderThePreviewOfAnImageFile()
    {
        SetupFiles([new() { Name = "photo.png", Size = 100, FileId = "1", Index = 0, PreviewUrl = "blob:preview" }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowPreview, true);
        });

        SelectFiles(com);

        var preview = com.Find(".bit-upl-prv");

        Assert.AreEqual("blob:preview", preview.GetAttribute("src"));
        // the thumbnail is decorative: the file name right next to it already names the file.
        Assert.AreEqual(string.Empty, preview.GetAttribute("alt"));
        Assert.AreEqual("false", preview.GetAttribute("draggable"));
    }

    [TestMethod]
    public void BitFileUploadShouldNotRenderThePreviewWhenShowPreviewIsOff()
    {
        SetupFiles([new() { Name = "photo.png", Size = 100, FileId = "1", Index = 0, PreviewUrl = "blob:preview" }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        Assert.IsEmpty(com.FindAll(".bit-upl-prv"));
    }

    [TestMethod]
    public void BitFileUploadShouldNotRenderAThumbnailForANonImageFile()
    {
        SetupFiles([new() { Name = "notes.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowPreview, true);
        });

        SelectFiles(com);

        // only an image has a thumbnail of its own; the box is still there, carrying a type glyph,
        // so the names of a mixed list stay lined up along one edge.
        Assert.IsEmpty(com.FindAll("img.bit-upl-prv"));
        Assert.HasCount(1, com.FindAll(".bit-upl-prv.bit-upl-pvi"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldDropThePreviewUrlOfARemovedFile()
    {
        SetupFiles([new() { Name = "photo.png", Size = 100, FileId = "1", Index = 0, PreviewUrl = "blob:preview" }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowPreview, true);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        // the object URL is handed back, so the file behind it stops being held in memory.
        Assert.IsNull(com.Instance.Files[0].PreviewUrl);
    }

    [TestMethod]
    public void BitFileUploadShouldApplyClassesAndStylesToThePreview()
    {
        SetupFiles([new() { Name = "photo.png", Size = 100, FileId = "1", Index = 0, PreviewUrl = "blob:preview" }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowPreview, true);
            parameters.Add(p => p.Classes, new BitFileUploadClassStyles { Preview = "custom-preview" });
            parameters.Add(p => p.Styles, new BitFileUploadClassStyles { Preview = "border-radius: 0;" });
        });

        SelectFiles(com);

        var preview = com.Find(".bit-upl-prv");

        Assert.IsTrue(preview.ClassList.Contains("custom-preview"));
        Assert.IsTrue(preview.GetAttribute("style")!.Contains("border-radius: 0"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldDropTheFileListElementOnceEveryFileIsRemoved()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        Assert.HasCount(1, com.FindAll("[role='list']"));

        await com.InvokeAsync(() => com.Instance.RemoveFile());

        // an empty list element would stay behind as a landmark naming nothing.
        Assert.IsEmpty(com.FindAll("[role='list']"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldStopTheTransferOfAFileBeingRemoved()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);

        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        Assert.AreEqual(BitFileUploadStatus.Removed, com.Instance.Files[0].Status);
        // the in-flight request of the removed file is aborted rather than left running.
        Context.JSInterop.VerifyInvoke("BitBlazorUI.FileUpload.pause");
    }

    [TestMethod]
    public async Task BitFileUploadShouldFreeAConcurrencySlotWhenAFileIsRemoved()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.ConcurrentUploads, 1);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        Assert.AreEqual(BitFileUploadStatus.Removed, com.Instance.Files[0].Status);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[1].Status);
    }

    [TestMethod]
    public void BitFileUploadShouldNotBeRemovingWhenIdle()
    {
        var com = RenderComponent<BitFileUpload>();

        Assert.IsFalse(com.Instance.IsRemoving);
    }

    [TestMethod,
       DataRow(0),
       DataRow(408),
       DataRow(429),
       DataRow(500),
       DataRow(503)
    ]
    public async Task BitFileUploadShouldAutoRetryTheFailuresASecondAttemptCouldSurvive(int status)
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AutoRetries, 1);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, status, "boom"));

        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);
    }

    [TestMethod,
       DataRow(400),
       DataRow(401),
       DataRow(404),
       DataRow(413)
    ]
    public async Task BitFileUploadShouldNotAutoRetryAFailureThatWouldComeBackIdentical(int status)
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AutoRetries, 3);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, status, "boom"));

        // repeating a request the server already refused on its own terms helps nobody.
        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldLetShouldAutoRetryOverrideTheBuiltInRule()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var seenStatus = -1;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AutoRetries, 1);
            parameters.Add(p => p.ShouldAutoRetry, (BitFileInfo _, int status) =>
            {
                seenStatus = status;
                return true;
            });
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 404, "boom"));

        Assert.AreEqual(404, seenStatus);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldLetShouldAutoRetryTurnARetryableFailureDown()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AutoRetries, 3);
            parameters.Add(p => p.ShouldAutoRetry, (BitFileInfo _, int _) => false);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));

        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldSettleTheFileWhenShouldAutoRetryThrows()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AutoRetries, 3);
            parameters.Add(p => p.ShouldAutoRetry,
                           (BitFileInfo _, int _) => throw new System.InvalidOperationException("boom"));
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "nope"));

        // a throwing predicate must not take the whole upload down with it.
        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);
        Assert.AreEqual("nope", com.Instance.Files[0].Message);
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotShowAnUploadedSizeLargerThanTheFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.FileSizeFormatter, size => $"{size}");
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        // the progress events count the multipart overhead too, so the reported bytes can exceed the file.
        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 140));

        Assert.AreEqual("100/100", com.Find(".bit-upl-fs").TextContent.Trim());
        Assert.AreEqual("100%", com.Find(".bit-upl-pct").TextContent.Trim());
    }

    [TestMethod]
    public void BitFileUploadShouldExposeTheDimensionsOfTheSelectedImages()
    {
        SetupFiles([new() { Name = "photo.png", ContentType = "image/png", Size = 100, FileId = "1", Index = 0, Width = 1920, Height = 1080 }]);

        BitFileInfo? validated = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ReadImageDimensions, true);
            // the dimensions are already there by the time the validations run, so a rule can lean on them.
            parameters.Add(p => p.FileValidator, file =>
            {
                validated = file;
                return file.Width > 1280 ? "The image is too wide" : null;
            });
        });

        SelectFiles(com);

        Assert.IsNotNull(validated);
        Assert.AreEqual(1920, com.Instance.Files[0].Width);
        Assert.AreEqual(1080, com.Instance.Files[0].Height);
        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[0].Status);
        Assert.AreEqual("The image is too wide", com.Instance.Files[0].Message);
    }

    [TestMethod]
    public void BitFileUploadShouldLeaveTheDimensionsUnsetForANonImageFile()
    {
        SetupFiles([new() { Name = "notes.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ReadImageDimensions, true);
        });

        SelectFiles(com);

        Assert.IsNull(com.Instance.Files[0].Width);
        Assert.IsNull(com.Instance.Files[0].Height);
    }

    [TestMethod]
    public async Task BitFileUploadShouldCancelAFileThatHasNotStartedYet()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[0].Status);

        await com.InvokeAsync(() => com.Instance.CancelUpload());

        // a cancellation that only gets recorded as an intention would leave the file looking untouched.
        Assert.AreEqual(BitFileUploadStatus.Canceled, com.Instance.Files[0].Status);
        Assert.AreEqual("File upload canceled", com.Find(".bit-upl-us").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotCancelAFileThatAlreadyCompleted()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, "done"));

        await com.InvokeAsync(() => com.Instance.CancelUpload());

        // the bytes are on the server, and canceling on this side cannot take them back.
        Assert.AreEqual(BitFileUploadStatus.Completed, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldMarkTheFilesWaitingForAFreeSlotAsQueued()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.ConcurrentUploads, 1);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.IsFalse(com.Instance.Files[0].IsQueued);
        Assert.IsTrue(com.Instance.Files[1].IsQueued);

        // the waiting file says so instead of looking exactly like one nobody asked to upload.
        Assert.AreEqual("Waiting to upload", com.FindAll(".bit-upl-us")[0].TextContent.Trim());

        var buttons = com.FindAll(".bit-upl-itm")[1].QuerySelectorAll(".bit-upl-usi");

        // starting a file that is already on its way would do nothing, so it offers no button for it,
        // but it can still be called off before its turn ever comes.
        Assert.HasCount(1, buttons);
        Assert.AreEqual("Cancel b.txt", buttons[0].GetAttribute("aria-label"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldStopMarkingAFileAsQueuedOnceItStarts()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.ConcurrentUploads, 1);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, string.Empty));

        Assert.IsFalse(com.Instance.Files[1].IsQueued);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[1].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldTakeAQueuedFileOutOfTheQueueWhenItIsCanceled()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 },
                    new() { Name = "c.txt", Size = 100, FileId = "3", Index = 2 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.ConcurrentUploads, 1);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.CancelUpload(com.Instance.Files[1]));

        Assert.AreEqual(BitFileUploadStatus.Canceled, com.Instance.Files[1].Status);
        Assert.IsFalse(com.Instance.Files[1].IsQueued);

        // the slot the running file gives back goes to the next file still waiting, not to the canceled one.
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, string.Empty));

        Assert.AreEqual(BitFileUploadStatus.Canceled, com.Instance.Files[1].Status);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[2].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldSettleTheBatchWhenTheLastRunningFileIsCanceled()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        BitFileInfo[]? allComplete = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnAllUploadsComplete, files => allComplete = files);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.CancelUpload());

        Assert.IsNotNull(allComplete);
        Assert.AreEqual(BitFileUploadStatus.Completed, com.Instance.UploadStatus);
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotSettleABatchThatNeverStartedUploading()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var invoked = false;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnAllUploadsComplete, _ => invoked = true);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.RemoveFile());

        // a selection taken back before a single byte went out is not an upload that finished.
        Assert.IsFalse(invoked);
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.UploadStatus);
    }

    [TestMethod]
    public async Task BitFileUploadShouldSettleTheBatchWhenTheLastRunningFileIsRemoved()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        BitFileInfo[]? allComplete = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnAllUploadsComplete, files => allComplete = files);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        Assert.IsNotNull(allComplete);
        Assert.AreEqual(BitFileUploadStatus.Completed, com.Instance.UploadStatus);
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotLeaveAListItemBehindForARemovedTemplatedFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.FileViewTemplate, file => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-item");
                builder.AddContent(2, file.Name);
                builder.CloseElement();
            });
        });

        SelectFiles(com);

        Assert.HasCount(2, com.FindAll("[role='listitem']"));

        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        // an empty listitem for a file that is not in the list anymore is noise in the accessibility tree.
        Assert.HasCount(1, com.FindAll("[role='listitem']"));
        Assert.AreEqual("b.txt", com.Find(".custom-item").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitFileUploadShouldExposeThePercentageOfTheProgressBarAsText()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 40));

        Assert.AreEqual("40%", com.Find(".bit-upl-pgb").GetAttribute("aria-valuetext"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldMeasureTheSpeedAndTheRemainingTimeOfARunningUpload()
    {
        SetupFiles([new() { Name = "a.txt", Size = 1000, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        // the very first reports arrive too close to the start of the request to mean anything.
        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 100));
        Assert.IsNull(com.Instance.Files[0].UploadSpeed);

        await Task.Delay(300);

        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 500));

        Assert.IsNotNull(com.Instance.Files[0].UploadSpeed);
        Assert.IsGreaterThan(0, com.Instance.Files[0].UploadSpeed!.Value);
        Assert.IsNotNull(com.Instance.Files[0].RemainingTime);
        Assert.IsGreaterThanOrEqualTo(TimeSpan.Zero, com.Instance.Files[0].RemainingTime!.Value);
    }

    [TestMethod]
    public async Task BitFileUploadShouldDropTheSpeedOfAFileThatIsNotRunningAnymore()
    {
        SetupFiles([new() { Name = "a.txt", Size = 1000, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        await Task.Delay(300);

        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 500));

        Assert.IsNotNull(com.Instance.Files[0].UploadSpeed);

        await com.InvokeAsync(() => com.Instance.PauseUpload());

        // a time left that keeps counting down over a transfer that is not running is a lie.
        Assert.IsNull(com.Instance.Files[0].UploadSpeed);
        Assert.IsNull(com.Instance.Files[0].RemainingTime);
    }

    [TestMethod]
    public async Task BitFileUploadShouldInvokeTheUploadUrlProviderForEveryRequest()
    {
        SetupFiles([new() { Name = "a.txt", Size = 2 * 512 * 1024, FileId = "1", Index = 0 }]);

        var calls = 0;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ChunkedUpload, true);
            parameters.Add(p => p.ChunkSize, 512L * 1024);
            parameters.Add(p => p.UploadUrlProvider, () =>
            {
                calls++;
                return Task.FromResult<string?>($"/upload/{calls}");
            });
        });

        SelectFiles(com);

        // nothing is asked of the provider before a request actually needs a URL.
        Assert.AreEqual(0, calls);

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual(1, calls);

        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, string.Empty));

        // the second chunk gets a URL of its own, which is the whole point of a provider over a fixed URL.
        Assert.AreEqual(2, calls);

        var urls = Context.JSInterop.Invocations["BitBlazorUI.FileUpload.upload"]
                                    .Select(i => i.Arguments[4] as string)
                                    .ToArray();

        Assert.AreEqual("/upload/1", urls[0]);
        Assert.AreEqual("/upload/2", urls[1]);
    }

    [TestMethod]
    public async Task BitFileUploadShouldAppendTheQueryStringsOfTheProviderToTheUrlOfEveryRequest()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.UploadUrl, "/upload");
            parameters.Add(p => p.UploadRequestQueryStrings, new Dictionary<string, string> { { "album", "trip" } });
            parameters.Add(p => p.UploadRequestQueryStringsProvider,
                           () => Task.FromResult(new Dictionary<string, string> { { "token", "fresh" } }));
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        var url = Context.JSInterop.Invocations["BitBlazorUI.FileUpload.upload"].Single().Arguments[4] as string;

        Assert.IsNotNull(url);
        Assert.IsTrue(url.StartsWith("/upload?"));
        Assert.IsTrue(url.Contains("album=trip"));
        Assert.IsTrue(url.Contains("token=fresh"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldSendTheHeadersOfTheProviderWithEveryRequest()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var calls = 0;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.UploadRequestHttpHeadersProvider, () =>
            {
                calls++;
                return Task.FromResult(new Dictionary<string, string> { { "Authorization", $"Bearer {calls}" } });
            });
        });

        SelectFiles(com);

        // the setup call carries no header of the provider, which would otherwise be sent twice
        // and reach the server concatenated into a single comma separated value.
        Assert.AreEqual(0, calls);

        await com.InvokeAsync(() => com.Instance.Upload());

        var headers = Context.JSInterop.Invocations["BitBlazorUI.FileUpload.upload"]
                                       .Single().Arguments[5] as Dictionary<string, string>;

        Assert.IsNotNull(headers);
        Assert.AreEqual("Bearer 1", headers["Authorization"]);
    }

    [TestMethod]
    public async Task BitFileUploadShouldLetTheHeadersOfAFileWinOverTheOnesOfTheProvider()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.UploadRequestHttpHeadersProvider,
                           () => Task.FromResult(new Dictionary<string, string> { { "x-scope", "component" }, { "x-shared", "yes" } }));
            parameters.Add(p => p.OnUploading,
                           (BitFileInfo file) => file.HttpHeaders = new Dictionary<string, string> { { "x-scope", "file" } });
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        var headers = Context.JSInterop.Invocations["BitBlazorUI.FileUpload.upload"]
                                       .Single().Arguments[5] as Dictionary<string, string>;

        Assert.IsNotNull(headers);
        Assert.AreEqual("file", headers["x-scope"]);
        Assert.AreEqual("yes", headers["x-shared"]);
    }

    [TestMethod]
    public async Task BitFileUploadShouldSendTheFormFieldsWithTheUploadRequest()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.UploadRequestFormFields, new Dictionary<string, string> { { "folder", "invoices" }, { "note", "batch" } });
            parameters.Add(p => p.OnUploading,
                           (BitFileInfo file) => file.FormFields = new Dictionary<string, string> { { "note", "single" } });
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        var fields = Context.JSInterop.Invocations["BitBlazorUI.FileUpload.upload"]
                                      .Single().Arguments[6] as Dictionary<string, string>;

        Assert.IsNotNull(fields);
        Assert.AreEqual("invoices", fields["folder"]);
        // the fields of the file are laid over the ones of the whole component.
        Assert.AreEqual("single", fields["note"]);
    }

    [TestMethod]
    public async Task BitFileUploadShouldRemoveAnUploadedFileFromTheServer()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "file-1", Index = 0 }]);

        var handler = SetupHttpClient(HttpStatusCode.OK);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.RemoveUrl, "https://localhost/remove");
            parameters.Add(p => p.ShowRemoveButton, true);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, "done"));
        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        Assert.IsNotNull(handler.LastRequest);
        Assert.AreEqual(HttpMethod.Delete, handler.LastRequest.Method);
        Assert.IsTrue(handler.LastRequest.RequestUri!.ToString().Contains("fileName=a.txt"));
        Assert.AreEqual("file-1", handler.LastRequest.Headers.GetValues("BIT_FILE_ID").Single());
        Assert.AreEqual(BitFileUploadStatus.Removed, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldUseTheCustomHttpMethodOfTheRemoveRequest()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "file-1", Index = 0 }]);

        var handler = SetupHttpClient(HttpStatusCode.OK);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.RemoveUrl, "https://localhost/remove");
            parameters.Add(p => p.RemoveRequestHttpMethod, "POST");
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, "done"));
        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        Assert.IsNotNull(handler.LastRequest);
        Assert.AreEqual(HttpMethod.Post, handler.LastRequest.Method);
    }

    [TestMethod]
    public async Task BitFileUploadShouldReportAFailedRemoval()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "file-1", Index = 0 }]);

        SetupHttpClient(HttpStatusCode.Forbidden);

        BitFileInfo? removeFailed = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.RemoveUrl, "https://localhost/remove");
            parameters.Add(p => p.OnRemoveFailed, file => removeFailed = file);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, "done"));
        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        // a removal the server refused must not pretend the file is gone.
        Assert.IsNotNull(removeFailed);
        Assert.AreEqual(BitFileUploadStatus.RemoveFailed, com.Instance.Files[0].Status);
        Assert.AreEqual("File remove failed", com.Find(".bit-upl-us").TextContent.Trim());
    }

    [TestMethod]
    public void BitFileUploadShouldNotShowAPercentageForARejectedFile()
    {
        SetupFiles([new() { Name = "big.txt", Size = 9999, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.MaxSize, 1024);
        });

        SelectFiles(com);

        // a file that was never going to be sent has no progress, and a "0%" next to the reason it
        // was turned away only reads as something that failed halfway through.
        Assert.IsEmpty(com.FindAll(".bit-upl-pct"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotReportAnEmptyFileAsUploadedBeforeItIsSent()
    {
        SetupFiles([new() { Name = "empty.txt", Size = 0, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        Assert.AreEqual("0%", com.Find(".bit-upl-pct").TextContent.Trim());

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, string.Empty));

        Assert.AreEqual(BitFileUploadStatus.Completed, com.Instance.Files[0].Status);
        Assert.AreEqual("100%", com.Find(".bit-upl-pct").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotRepaintTheFileListOnEveryProgressReport()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 40));

        Assert.AreEqual("40%", com.Find(".bit-upl-pct").TextContent.Trim());

        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 80));

        // a browser reports the progress of a request many times a second; repainting the whole list on
        // each of them would cost more than the upload itself, so the repaints are spaced out. whether
        // this report was the one that got skipped depends on the clock, so only its arrival is asserted.
        Assert.AreEqual(80, com.Instance.Files[0].LastChunkUploadedSize);

        await Task.Delay(400);

        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 80));

        Assert.AreEqual("80%", com.Find(".bit-upl-pct").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitFileUploadShouldAlwaysRepaintWhenAFileSettles()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 40));
        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 90));

        // the spacing of the progress repaints must never leave the settled state unpainted.
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, "done"));

        Assert.AreEqual("100%", com.Find(".bit-upl-pct").TextContent.Trim());
        Assert.AreEqual("File upload succeeded", com.Find(".bit-upl-us").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotStartASecondRequestForAFileAlreadyOnTheWire()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 60));

        // pressing an upload-everything button a second time would otherwise take the connection away
        // from the running request and start the file over from its very first byte.
        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.HasCount(1, Context.JSInterop.Invocations["BitBlazorUI.FileUpload.upload"]);
        Assert.AreEqual(60, com.Instance.Files[0].LastChunkUploadedSize);
    }

    [TestMethod]
    public async Task BitFileUploadShouldStartAFileAgainOnceItsRequestIsOver()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));

        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.HasCount(2, Context.JSInterop.Invocations["BitBlazorUI.FileUpload.upload"]);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldFailAFileWhoseRequestTheBrowserCouldNotSend()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        Context.JSInterop.SetupVoid("BitBlazorUI.FileUpload.upload", _ => true).SetException(new JSException("No such file."));

        BitFileInfo? failed = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnUploadFailed, (BitFileInfo file) => failed = file);
        });

        SelectFiles(com);

        // A request that never made it out of the browser fails the file, as a request the server turned down does,
        // rather than throw out of Upload (a component never throws).
        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);
        Assert.IsNotNull(failed);
    }

    [TestMethod]
    public async Task BitFileUploadShouldKeepACancellationThatLandedWhileTheRequestWasBeingSent()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var send = Context.JSInterop.SetupVoid("BitBlazorUI.FileUpload.upload", _ => true);

        BitFileInfo? failed = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnUploadFailed, (BitFileInfo file) => failed = file);
        });

        SelectFiles(com);

        var upload = com.InvokeAsync(() => com.Instance.Upload());

        await com.InvokeAsync(() => com.Instance.CancelUpload());

        // The browser failing the request it was asked to send after the file was canceled must not turn the
        // cancellation into a failure.
        send.SetException(new JSException("No such file."));
        await upload;

        Assert.AreEqual(BitFileUploadStatus.Canceled, com.Instance.Files[0].Status);
        Assert.IsNull(failed);
    }

    [TestMethod]
    public async Task BitFileUploadShouldFailAFileWhoseUploadCallTimesOutInsteadOfThrowing()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        Context.JSInterop.SetupVoid("BitBlazorUI.FileUpload.upload", _ => true).SetException(new TaskCanceledException());

        BitFileInfo? failed = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnUploadFailed, (BitFileInfo file) => failed = file);
        });

        SelectFiles(com);

        // The interop call timing out fails the file like a request the browser could not send, rather than throw
        // out of Upload.
        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);
        Assert.AreSame(com.Instance.Files[0], failed);
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotCompleteTheBatchBeforeEveryRetriedFileStarted()
    {
        SetupFiles(
        [
            new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
            new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 },
            new() { Name = "c.txt", Size = 100, FileId = "3", Index = 2 },
        ]);

        var allComplete = 0;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnAllUploadsComplete, _ => allComplete++);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(1, 500, "boom"));
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(2, 500, "boom"));

        Assert.AreEqual(1, allComplete);

        // The retry of the first file fails in the browser before the other two are started: they are still the
        // failed files of the batch before, which must not read as settled.
        Context.JSInterop.SetupVoid("BitBlazorUI.FileUpload.upload", i => i.Arguments[3] is 0).SetException(new JSException("No such file."));

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[1].Status);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[2].Status);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.UploadStatus);
        Assert.AreEqual(1, allComplete);

        // The batch is complete once the last file is.
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(1, 200, "done"));

        Assert.AreEqual(1, allComplete);

        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(2, 200, "done"));

        Assert.AreEqual(BitFileUploadStatus.Completed, com.Instance.UploadStatus);
        Assert.AreEqual(2, allComplete);
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotCompleteTheBatchWhenAFileWithoutAnUrlFailsBeforeTheOthersStarted()
    {
        SetupFiles(
        [
            new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
            new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 },
        ]);

        var allComplete = 0;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnAllUploadsComplete, _ => allComplete++);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(1, 500, "boom"));

        Assert.AreEqual(1, allComplete);

        // The browser answers a request with no URL to send it to right away, as a failure - here while the retry is
        // still sending the first file, before it has reached the second, which is still the failed file of the batch
        // before and must not read as settled.
        var sendFirst = Context.JSInterop.SetupVoid("BitBlazorUI.FileUpload.upload", i => i.Arguments[3] is 0);

        var upload = com.InvokeAsync(() => com.Instance.Upload());

        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 0, "The upload URL is not provided."));

        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);
        Assert.AreEqual(1, allComplete);

        sendFirst.SetVoidResult();
        await upload;

        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[1].Status);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.UploadStatus);
        Assert.AreEqual(1, allComplete);

        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(1, 200, "done"));

        Assert.AreEqual(BitFileUploadStatus.Completed, com.Instance.UploadStatus);
        Assert.AreEqual(2, allComplete);
    }

    [TestMethod]
    public async Task BitFileUploadShouldStartAPausedFileAgainAfterItsRequestWasAborted()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.PauseUpload());

        // the abort leaves no response behind to free the file up, so pausing has to do it itself.
        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.HasCount(2, Context.JSInterop.Invocations["BitBlazorUI.FileUpload.upload"]);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldReleaseWhatTheBrowserHoldsForARemovedFile()
    {
        SetupFiles([new() { Name = "photo.png", Size = 100, FileId = "1", Index = 0, PreviewUrl = "blob:preview" }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowPreview, true);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        // the picked file would otherwise stay in the memory of the browser for the whole life of the page.
        Context.JSInterop.VerifyInvoke("BitBlazorUI.FileUpload.release");
        Assert.IsNull(com.Instance.Files[0].PreviewUrl);
    }

    [TestMethod]
    public async Task BitFileUploadShouldReportTheSpeedAndTheRemainingTimeOfTheWholeBatch()
    {
        SetupFiles([new() { Name = "a.txt", Size = 1000, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 1000, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
        });

        SelectFiles(com);

        Assert.IsNull(com.Instance.TotalUploadSpeed);
        Assert.IsNull(com.Instance.OverallRemainingTime);

        await com.InvokeAsync(() => com.Instance.Upload());

        await Task.Delay(300);

        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 400));
        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(1, 200));

        var first = com.Instance.Files[0].UploadSpeed!.Value;
        var second = com.Instance.Files[1].UploadSpeed!.Value;

        Assert.IsNotNull(com.Instance.TotalUploadSpeed);
        Assert.AreEqual(first + second, com.Instance.TotalUploadSpeed!.Value, 0.001);
        Assert.IsNotNull(com.Instance.OverallRemainingTime);
    }

    [TestMethod]
    public async Task BitFileUploadShouldLeaveAFileThatNeverStartedAloneOnPause()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.PauseUpload());

        // there is nothing to pause about a file nobody asked to upload, and putting it in a paused
        // state would only have turned its own upload button into one that pauses it again.
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[0].Status);

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldTakeAQueuedFileOutOfTheQueueOnPause()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 },
                    new() { Name = "c.txt", Size = 100, FileId = "3", Index = 2 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.ConcurrentUploads, 1);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.PauseUpload(com.Instance.Files[1]));

        Assert.AreEqual(BitFileUploadStatus.Paused, com.Instance.Files[1].Status);
        Assert.IsFalse(com.Instance.Files[1].IsQueued);

        // the slot the running file gives back skips over the paused one to the file behind it.
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, string.Empty));

        Assert.AreEqual(BitFileUploadStatus.Paused, com.Instance.Files[1].Status);
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[2].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldKeepTheReasonAFailedFileFailedWhenEverythingIsCanceled()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));

        await com.InvokeAsync(() => com.Instance.CancelUpload());

        // calling off a file that already failed would only replace its reason with a less useful one.
        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);
        Assert.AreEqual("boom", com.Instance.Files[0].Message);
    }

    [TestMethod]
    public async Task BitFileUploadShouldCancelAPausedFileAndLetItBeStartedAgain()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.PauseUpload());
        await com.InvokeAsync(() => com.Instance.CancelUpload());

        Assert.AreEqual(BitFileUploadStatus.Canceled, com.Instance.Files[0].Status);

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public void BitFileUploadShouldNameTheFileList()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        Assert.AreEqual("Selected files", com.Find(".bit-upl-fl").GetAttribute("aria-label"));

        com.Render(parameters => parameters.Add(p => p.FileListAriaLabel, "Attachments"));

        Assert.AreEqual("Attachments", com.Find(".bit-upl-fl").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitFileUploadShouldLeaveTheFileListUnnamedWithAnEmptyLabel()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.FileListAriaLabel, string.Empty);
        });

        SelectFiles(com);

        Assert.IsNull(com.Find(".bit-upl-fl").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitFileUploadParamsShouldHaveCorrectParamName()
    {
        var paramName = BitFileUploadParams.ParamName;
        var expectedName = $"{nameof(BitParams)}.{nameof(BitFileUpload)}";

        Assert.AreEqual(expectedName, paramName);
    }

    [TestMethod]
    public void BitFileUploadParamsShouldImplementIBitComponentParams()
    {
        var @params = new BitFileUploadParams();

        Assert.IsInstanceOfType<IBitComponentParams>(@params);
        Assert.AreEqual(BitFileUploadParams.ParamName, @params.Name);
    }

    [TestMethod]
    public void BitFileUploadShouldApplyCascadingParametersFromBitParams()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitFileUploadParams
            {
                Color = BitColor.Success,
                Size = BitSize.Large,
                Variant = BitVariant.Outline,
                Label = "Cascaded label",
                UploadUrl = "/cascaded-upload",
                Description = "Cascaded description"
            }
        };

        var com = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitFileUpload>(0);
                builder.CloseComponent();
            });
        });

        var root = com.Find(".bit-upl");

        Assert.IsTrue(root.ClassList.Contains("bit-upl-suc"));
        Assert.IsTrue(root.ClassList.Contains("bit-upl-lg"));
        Assert.IsTrue(root.ClassList.Contains("bit-upl-otl"));
        Assert.AreEqual("Cascaded label", com.Find(".bit-upl-lbl").TextContent.Trim());
        Assert.AreEqual("Cascaded description", com.Find(".bit-upl-dsc").TextContent.Trim());
        Assert.AreEqual("/cascaded-upload", com.FindComponent<BitFileUpload>().Instance.UploadUrl);
    }

    [TestMethod]
    public void BitFileUploadDirectParametersShouldOverrideCascadingParameters()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitFileUploadParams
            {
                Color = BitColor.Success,
                Size = BitSize.Large,
                Label = "Cascaded label",
                UploadUrl = "/cascaded-upload"
            }
        };

        var com = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitFileUpload>(0);
                builder.AddAttribute(1, nameof(BitFileUpload.Color), BitColor.Error);
                builder.AddAttribute(2, nameof(BitFileUpload.Label), "Own label");
                builder.CloseComponent();
            });
        });

        var root = com.Find(".bit-upl");

        Assert.IsTrue(root.ClassList.Contains("bit-upl-err"));
        Assert.AreEqual("Own label", com.Find(".bit-upl-lbl").TextContent.Trim());

        // what the component left unset still comes from the cascade.
        Assert.IsTrue(root.ClassList.Contains("bit-upl-lg"));
        Assert.AreEqual("/cascaded-upload", com.FindComponent<BitFileUpload>().Instance.UploadUrl);
    }

    [TestMethod]
    public void BitFileUploadParamsUpdateParametersShouldSetAllProperties()
    {
        var @params = new BitFileUploadParams
        {
            Accept = ".pdf",
            AllowDrop = false,
            AllowPaste = false,
            AllowDuplicates = false,
            AllowedExtensions = [".pdf", ".docx"],
            Append = true,
            AutoChunkSize = true,
            AutoReset = true,
            AutoRetries = 3,
            AutoRetryDelay = TimeSpan.FromSeconds(2),
            AutoUpload = true,
            Capture = "environment",
            ChunkedUpload = true,
            Color = BitColor.Warning,
            ConcurrentUploads = 2,
            Description = "Test description",
            Directory = true,
            FileListAriaLabel = "Test list",
            HideFileView = true,
            HideLabel = true,
            Label = "Test label",
            MaxCount = 5,
            MaxSize = 1024,
            MaxTotalSize = 4096,
            MinSize = 16,
            Multiple = true,
            ReadImageDimensions = true,
            RemoveUrl = "/remove",
            ShowPreview = true,
            ShowRemoveButton = true,
            Size = BitSize.Small,
            UploadUrl = "/upload",
            UploadTimeout = TimeSpan.FromMinutes(1),
            Variant = BitVariant.Text,
            WithCredentials = true,
            AriaLabel = "Test aria label",
            Disabled = true,
            TabIndex = "5"
        };

        var com = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { @params });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitFileUpload>(0);
                builder.CloseComponent();
            });
        });

        var instance = com.FindComponent<BitFileUpload>().Instance;

        Assert.AreEqual(".pdf", instance.Accept);
        Assert.IsFalse(instance.AllowDrop);
        Assert.IsFalse(instance.AllowPaste);
        Assert.IsFalse(instance.AllowDuplicates);
        Assert.AreEqual(2, instance.AllowedExtensions.Count);
        Assert.IsTrue(instance.Append);
        Assert.IsTrue(instance.AutoChunkSize);
        Assert.IsTrue(instance.AutoReset);
        Assert.AreEqual(3, instance.AutoRetries);
        Assert.AreEqual(TimeSpan.FromSeconds(2), instance.AutoRetryDelay);
        Assert.IsTrue(instance.AutoUpload);
        Assert.AreEqual("environment", instance.Capture);
        Assert.IsTrue(instance.ChunkedUpload);
        Assert.AreEqual(BitColor.Warning, instance.Color);
        Assert.AreEqual(2, instance.ConcurrentUploads);
        Assert.AreEqual("Test description", instance.Description);
        Assert.IsTrue(instance.Directory);
        Assert.AreEqual("Test list", instance.FileListAriaLabel);
        Assert.IsTrue(instance.HideFileView);
        Assert.IsTrue(instance.HideLabel);
        Assert.AreEqual("Test label", instance.Label);
        Assert.AreEqual(5, instance.MaxCount);
        Assert.AreEqual(1024, instance.MaxSize);
        Assert.AreEqual(4096, instance.MaxTotalSize);
        Assert.AreEqual(16, instance.MinSize);
        Assert.IsTrue(instance.Multiple);
        Assert.IsTrue(instance.ReadImageDimensions);
        Assert.AreEqual("/remove", instance.RemoveUrl);
        Assert.IsTrue(instance.ShowPreview);
        Assert.IsTrue(instance.ShowRemoveButton);
        Assert.AreEqual(BitSize.Small, instance.Size);
        Assert.AreEqual("/upload", instance.UploadUrl);
        Assert.AreEqual(TimeSpan.FromMinutes(1), instance.UploadTimeout);
        Assert.AreEqual(BitVariant.Text, instance.Variant);
        Assert.IsTrue(instance.WithCredentials);
        Assert.AreEqual("Test aria label", instance.AriaLabel);
        Assert.IsTrue(instance.Disabled);
        Assert.AreEqual("5", instance.TabIndex);
    }

    [TestMethod]
    public void BitFileUploadParamsUpdateParametersShouldNotOverwriteExistingValues()
    {
        var @params = new BitFileUploadParams
        {
            Color = BitColor.Success,
            Size = BitSize.Large,
            Label = "Params label"
        };

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Color, BitColor.Error);
            parameters.Add(p => p.Size, BitSize.Small);
            parameters.Add(p => p.Label, "Existing label");
        });

        var instance = com.Instance;

        @params.UpdateParameters(instance);

        Assert.AreEqual(BitColor.Error, instance.Color);
        Assert.AreEqual(BitSize.Small, instance.Size);
        Assert.AreEqual("Existing label", instance.Label);
    }

    [TestMethod]
    public void BitFileUploadParamsShouldApplyClassesAndStyles()
    {
        var @params = new BitFileUploadParams
        {
            Classes = new BitFileUploadClassStyles { Root = "custom-root", Label = "custom-label" },
            Styles = new BitFileUploadClassStyles { Root = "color: red;", Label = "color: blue;" }
        };

        var com = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { @params });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitFileUpload>(0);
                builder.CloseComponent();
            });
        });

        var root = com.Find(".bit-upl");
        var label = com.Find(".bit-upl-lbl");

        Assert.IsTrue(root.ClassList.Contains("custom-root"));
        Assert.IsTrue(root.GetAttribute("style")!.Contains("color: red"));
        Assert.IsTrue(label.ClassList.Contains("custom-label"));
        Assert.IsTrue(label.GetAttribute("style")!.Contains("color: blue"));
    }

    [TestMethod]
    public async Task BitFileUploadParamsShouldDeriveTheWorkingChunkSize()
    {
        SetupFiles([new() { Name = "a.txt", Size = 4 * 1024 * 1024, FileId = "1", Index = 0 }]);

        var @params = new BitFileUploadParams
        {
            ChunkedUpload = true,
            ChunkSize = 2L * 1024 * 1024
        };

        var com = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { @params });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitFileUpload>(0);
                builder.CloseComponent();
            });
        });

        var upload = com.FindComponent<BitFileUpload>();

        upload.Find(".bit-upl-fi").Change(string.Empty);

        await upload.InvokeAsync(() => upload.Instance.Upload());
        await upload.InvokeAsync(() => upload.Instance.__HandleChunkUpload(0, 200, string.Empty));

        // a ChunkSize that arrives through the cascade still drives the size of the chunks, which
        // the setter of the parameter - bypassed by the cascade - is what normally derives.
        Assert.AreEqual(2 * 1024 * 1024, upload.Instance.Files[0].TotalUploadedSize);
    }

    [TestMethod]
    public async Task BitFileUploadShouldMoveTheFocusOnWhenAnItemButtonRemovesItsFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.ShowRemoveButton, true);
        });

        SelectFiles(com);

        var removeButtons = com.FindAll(".bit-upl-usi[aria-label^='Remove']");

        Assert.HasCount(2, removeButtons);

        var focusCountBeforeRemove = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count;

        // the item of b.txt is keyed, so its button survives the removal as the same element - and the
        // reference id of an element is written into the markup by the render that captured it, never
        // again by the renders it lives through. so the button is picked up before the click.
        var remainingRemoveButton = com.FindAll(".bit-upl-itm .bit-upl-usi[aria-label='Remove b.txt']")[0];

        await com.Find(".bit-upl-itm .bit-upl-usi[aria-label='Remove a.txt']").ClickAsync(new());

        // the removed file leaves the list, and the focus is handed to the item that takes its place
        // rather than being dropped on the document body with the button that was pressed.
        Assert.AreEqual(BitFileUploadStatus.Removed, com.Instance.Files[0].Status);
        Assert.HasCount(1, com.FindAll(".bit-upl-itm"));

        var focused = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].ToList();

        Assert.AreEqual(focusCountBeforeRemove + 1, focused.Count);
        focused[^1].Arguments[0].ShouldBeElementReferenceTo(remainingRemoveButton);
    }

    [TestMethod]
    public async Task BitFileUploadShouldReportTheHttpStatusOfTheUploadResponse()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        BitFileInfo? failed = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnUploadFailed, file => failed = file);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 413, "too large"));

        // the status is what tells an expired token from a payload the server refused from a network
        // that dropped, none of which the response body is obliged to say anything about.
        Assert.IsNotNull(failed);
        Assert.AreEqual(413, failed.ResponseStatus);
        Assert.AreEqual("too large", failed.Message);
    }

    [TestMethod]
    public async Task BitFileUploadShouldReportTheHttpStatusOfASuccessfulUploadResponse()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        Assert.IsNull(com.Instance.Files[0].ResponseStatus);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 201, "done"));

        Assert.AreEqual(201, com.Instance.Files[0].ResponseStatus);
    }

    [TestMethod]
    public async Task BitFileUploadShouldReportTheHttpStatusOfTheRemovalResponse()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "file-1", Index = 0 }]);

        SetupHttpClient(HttpStatusCode.Forbidden);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.RemoveUrl, "https://localhost/remove");
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, "done"));
        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        Assert.AreEqual(BitFileUploadStatus.RemoveFailed, com.Instance.Files[0].Status);
        Assert.AreEqual(403, com.Instance.Files[0].ResponseStatus);
    }

    [TestMethod,
       DataRow("photo.png", "image/png", "Photo2"),
       DataRow("clip.mp4", "video/mp4", "Video"),
       DataRow("report.pdf", "", "PDF"),
       DataRow("sheet.xlsx", "", "ExcelDocument"),
       DataRow("bundle.zip", "", "ZipFolder"),
       DataRow("data.bin", "", "Page")
    ]
    public void BitFileUploadShouldShowATypeGlyphForAFileWithoutAThumbnail(string name, string contentType, string glyph)
    {
        SetupFiles([new() { Name = name, ContentType = contentType, Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowPreview, true);
        });

        SelectFiles(com);

        // the preview box is there whatever the file is, so the names of a mixed list line up; only an
        // image ever carries a thumbnail of its own, and the browser is what produces that.
        var preview = com.Find(".bit-upl-prv");

        Assert.AreEqual("DIV", preview.TagName);
        Assert.Contains("bit-upl-pvi", preview.ClassName);
        Assert.Contains($"bit-icon--{glyph}", preview.InnerHtml);
    }

    [TestMethod]
    public void BitFileUploadShouldShowTheThumbnailOfAnImageThatHasOne()
    {
        SetupFiles([new() { Name = "photo.png", ContentType = "image/png", Size = 100, FileId = "1", Index = 0,
                            PreviewUrl = "blob:preview" }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowPreview, true);
        });

        SelectFiles(com);

        var preview = com.Find(".bit-upl-prv");

        Assert.AreEqual("IMG", preview.TagName);
        Assert.AreEqual("blob:preview", preview.GetAttribute("src"));
    }

    [TestMethod]
    public void BitFileUploadShouldNotShowAPreviewBoxWithoutShowPreview()
    {
        SetupFiles([new() { Name = "report.pdf", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        Assert.IsEmpty(com.FindAll(".bit-upl-prv"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldAskTheAutoRetryDelayProviderForEachAttempt()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        List<int> attempts = [];
        List<int?> statuses = [];

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AutoRetries, 2);
            parameters.Add(p => p.AutoRetryDelayProvider, (file, attempt) =>
            {
                attempts.Add(attempt);
                statuses.Add(file.ResponseStatus);

                return TimeSpan.Zero;
            });
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 503, "busy"));
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 503, "busy"));
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 503, "busy"));

        // the attempts count from 1, and the file carries the status of the response that failed, which
        // is what a backoff answering a 503 differently from a 429 reads.
        Assert.AreEqual("1,2", string.Join(",", attempts));
        Assert.AreEqual("503,503", string.Join(",", statuses));
        Assert.AreEqual(BitFileUploadStatus.Failed, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldStillRetryWhenTheAutoRetryDelayProviderThrows()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AutoRetries, 1);
            parameters.Add(p => p.AutoRetryDelayProvider, (_, _) => throw new InvalidOperationException("boom"));
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));

        // a provider that throws decides nothing, and the retry it was asked about still happens.
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public void BitFileUploadShouldPassTheDropZoneSelectorToTheDragDropSetup()
    {
        RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.DropZoneSelector, "#zone");
        });

        var invocation = Context.JSInterop.Invocations
                                .Single(i => i.Identifier == "BitBlazorUI.FileUpload.setupDragDrop");

        // the selector is what makes an element the app owns a drop zone of this component.
        Assert.AreEqual("#zone", invocation.Arguments[7]);
    }

    [TestMethod]
    public void BitFileUploadShouldPassTheRejectStateToTheDragDropSetup()
    {
        RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AllowedExtensions, ["image/*", "application/pdf"]);
            parameters.Add(p => p.MaxCount, 3);
            parameters.Add(p => p.Classes, new() { DraggingRejected = "nope" });
            parameters.Add(p => p.Styles, new() { DraggingRejected = "color:red" });
        });

        var args = Context.JSInterop.Invocations
                                    .Single(i => i.Identifier == "BitBlazorUI.FileUpload.setupDragDrop").Arguments;

        Assert.AreEqual("bit-upl-drj nope", args[8]);
        Assert.AreEqual("color:red", args[9]);
        CollectionAssert.AreEqual(new[] { "image/*", "application/pdf" }, (string[])args[10]!);
        Assert.AreEqual(3, args[11]);
    }

    [TestMethod]
    public void BitFileUploadShouldNotJudgeADragAgainstARuleWithExtensions()
    {
        RenderComponent<BitFileUpload>(parameters =>
        {
            // a dragged file shows its MIME type but not its name, so an extension cannot be checked mid-drag.
            parameters.Add(p => p.AllowedExtensions, ["image/*", ".pdf"]);
        });

        var args = Context.JSInterop.Invocations
                                    .Single(i => i.Identifier == "BitBlazorUI.FileUpload.setupDragDrop").Arguments;

        Assert.IsNull(args[10]);
        Assert.AreEqual(-1, args[11]);
    }

    [TestMethod]
    public void BitFileUploadShouldRenderThePreloadedFilesAsAlreadyUploaded()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "invoice.pdf", Size = 100, FileId = "server-1" }
            ]);
        });

        var file = com.Instance.Files.Single();

        Assert.IsTrue(file.IsPreloaded);
        Assert.AreEqual(BitFileUploadStatus.Completed, file.Status);
        // the whole file is on the server already.
        Assert.AreEqual(100, file.TotalUploadedSize);
        // it takes no part in the transfer, though, so it neither inflates the batch nor reports one
        // nobody has started as finished.
        Assert.AreEqual(0, com.Instance.TotalSize);
        Assert.AreEqual(0, com.Instance.OverallUploadProgress);
        Assert.AreEqual("Already uploaded", com.Find(".bit-upl-us").TextContent.Trim());
        // a file that never travelled from here shows its size alone rather than a count running up to it.
        Assert.AreEqual(0, com.FindAll(".bit-upl-pct").Count);
    }

    [TestMethod]
    public void BitFileUploadShouldGiveThePreloadedFilesAnIdWhenTheyArriveWithoutOne()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 1 }
            ]);
        });

        // the id names the file in the BIT_FILE_ID header of its remove request, so it cannot stay empty.
        Assert.IsTrue(com.Instance.Files.Single().FileId.HasValue());
    }

    [TestMethod]
    public async Task BitFileUploadShouldNeverUploadAPreloadedFile()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        await com.InvokeAsync(() => com.Instance.Upload());

        // there is no content on this side to send, so no request is even attempted for it.
        Assert.IsEmpty(Context.JSInterop.Invocations["BitBlazorUI.FileUpload.upload"]);
        Assert.AreEqual(BitFileUploadStatus.Completed, com.Instance.Files.Single().Status);
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.UploadStatus);
    }

    [TestMethod]
    public void BitFileUploadShouldCountThePreloadedFilesTowardsTheListLimits()
    {
        SetupFiles([new() { Name = "b.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.MaxCount, 1);
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        SelectFiles(com);

        // the file that is already on the server holds the only slot the list has.
        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[1].Status);
        Assert.AreEqual("The maximum number of files is exceeded", com.Instance.Files[1].Message);
    }

    [TestMethod]
    public void BitFileUploadShouldKeepThePreloadedFilesThroughASelectionThatReplacesTheList()
    {
        SetupFiles([new() { Name = "b.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        SelectFiles(com);

        // a selection replaces the selection, not the record: the attachments are still on the server.
        Assert.HasCount(2, com.Instance.Files);
        Assert.IsTrue(com.Instance.Files[0].IsPreloaded);
        Assert.AreEqual("b.txt", com.Instance.Files[1].Name);
    }

    [TestMethod]
    public async Task BitFileUploadShouldAddressThePickedFilesByTheirOwnIndexBesideThePreloadedOnes()
    {
        SetupFiles([new() { Name = "b.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 40));

        // the index names the uploader of the picked file, which the preloaded one ahead of it in the
        // list has none of - so the progress belongs to the second item rather than to the first.
        Assert.AreEqual(40, com.Instance.Files[1].LastChunkUploadedSize);
        Assert.AreEqual(0, com.Instance.Files[0].LastChunkUploadedSize);
    }

    [TestMethod]
    public async Task BitFileUploadShouldRemoveAPreloadedFileFromTheServer()
    {
        var handler = SetupHttpClient(HttpStatusCode.OK);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.RemoveUrl, "https://localhost/remove");
            parameters.Add(p => p.ShowRemoveButton, true);
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        Assert.AreEqual(BitFileUploadStatus.Removed, com.Instance.Files[0].Status);
        Assert.AreEqual("server-1", handler.LastRequest!.Headers.GetValues("BIT_FILE_ID").Single());
        // there is no uploader holding anything for it, so nothing is asked to hand anything back.
        Assert.IsEmpty(Context.JSInterop.Invocations["BitBlazorUI.FileUpload.release"]);
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotBringARemovedPreloadedFileBackWhileTheCollectionStaysTheSame()
    {
        SetupHttpClient(HttpStatusCode.OK);

        IReadOnlyCollection<BitFileInfo> files = [new() { Name = "a.txt", Size = 100, FileId = "server-1" }];

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.RemoveUrl, "https://localhost/remove");
            parameters.Add(p => p.PreloadedFiles, files);
        });

        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        com.Render(parameters => parameters.Add(p => p.PreloadedFiles, files));

        // the same collection is the same record, and the render it arrives on is not a reason to undo
        // what the user has done to the list since.
        Assert.AreEqual(BitFileUploadStatus.Removed, com.Instance.Files[0].Status);
        Assert.AreEqual(0, com.FindAll(".bit-upl-itm").Count);
    }

    [TestMethod]
    public void BitFileUploadShouldRebuildThePreloadedFilesWhenTheCollectionIsReplaced()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        com.Render(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "b.txt", Size = 200, FileId = "server-2" }
            ]);
        });

        // a new collection is a new record, so the preloaded part of the list is built from it again.
        Assert.AreEqual("b.txt", com.Instance.Files.Single().Name);
    }

    [TestMethod]
    public void BitFileUploadShouldRenderACustomMessageForThePreloadedFiles()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.PreloadedFileMessage, "Saved with this record");
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        Assert.AreEqual("Saved with this record", com.Find(".bit-upl-us").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitFileUploadShouldKeepThePreloadedFilesThroughAReset()
    {
        SetupFiles([new() { Name = "b.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Reset());

        // a reset undoes the selection, and what is on the server was never part of it - which is also
        // what keeps AutoReset from hiding the attachments of the record on every browse.
        Assert.AreEqual("a.txt", com.Instance.Files.Single().Name);
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.UploadStatus);
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotBringAPreloadedFileDeletedFromTheServerBackOnAReset()
    {
        SetupHttpClient(HttpStatusCode.OK);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.RemoveUrl, "https://localhost/remove");
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));
        await com.InvokeAsync(() => com.Instance.Reset());

        // the file is gone from the server, and nothing on this side gets to claim otherwise.
        Assert.IsEmpty(com.Instance.Files);
    }

    [TestMethod]
    public void BitFileUploadShouldRejectASelectedFileThatTheRecordAlreadyHas()
    {
        // a file picked here carries the modification time of the file system, which the server never
        // reports, so the two are compared on the name and the size they do have in common.
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0, LastModified = 1700000000000 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AllowDuplicates, false);
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.NotAllowed, com.Instance.Files[1].Status);
        Assert.AreEqual("The file is already selected", com.Instance.Files[1].Message);
        // the attachment the record has is never the one turned away.
        Assert.AreEqual(BitFileUploadStatus.Completed, com.Instance.Files[0].Status);
    }

    [TestMethod]
    public async Task BitFileUploadShouldTakeASelectedFileBackOnceTheRecordsCopyOfItIsRemoved()
    {
        SetupHttpClient(HttpStatusCode.OK);
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0, LastModified = 1700000000000 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AllowDuplicates, false);
            parameters.Add(p => p.RemoveUrl, "https://localhost/remove");
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        // the rule is re-read over the whole list on every change, so deleting the copy on the server
        // is what makes the file picked here uploadable after all.
        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files[1].Status);
        Assert.IsNull(com.Instance.Files[1].Message);
    }

    [TestMethod]
    public async Task BitFileUploadShouldNotRebuildThePreloadedFilesForACollectionWrittenInline()
    {
        SetupHttpClient(HttpStatusCode.OK);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.RemoveUrl, "https://localhost/remove");
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        // another array holding the same file is what every render of a collection written inline in the
        // markup hands over, and it says nothing about the record having changed.
        com.Render(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        Assert.AreEqual(BitFileUploadStatus.Removed, com.Instance.Files.Single().Status);
    }

    [TestMethod]
    public void BitFileUploadShouldRenderAPreloadedFileAsNeitherSucceededNorFailed()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        var item = com.Find(".bit-upl-itm");

        // an upload that just landed is the green one; a file that was already there is a state, not an
        // outcome, and takes a class of its own so it can be colored - and restyled - as one.
        Assert.IsTrue(item.ClassList.Contains("bit-upl-pre"));
        Assert.IsFalse(item.ClassList.Contains("bit-upl-uld"));
    }

    [TestMethod]
    public void BitFileUploadShouldAnnounceThePreloadedFilesApartFromTheSelectedOnes()
    {
        SetupFiles([new() { Name = "b.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "a.txt", Size = 100, FileId = "server-1" }
            ]);
        });

        // nothing has been selected or uploaded in this visit yet, whatever the record already holds.
        StringAssert.StartsWith(com.Find(".bit-upl-lvr").TextContent, "No file selected. 1 already attached.");

        SelectFiles(com);

        StringAssert.StartsWith(com.Find(".bit-upl-lvr").TextContent, "1 file selected. 1 already attached.");
    }

    [TestMethod]
    public void BitFileUploadShouldRenderNoLabelIconByDefault()
    {
        var com = RenderComponent<BitFileUpload>();

        Assert.AreEqual(0, com.FindAll(".bit-upl-lic").Count);
    }

    [TestMethod]
    [DataRow(null, false)]
    [DataRow(BitPlacement.Start, false)]
    [DataRow(BitPlacement.End, true)]
    public void BitFileUploadShouldRenderTheLabelIcon(BitPlacement? position, bool isEnd)
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.LabelIconName, "Upload");
            parameters.Add(p => p.LabelIconPlacement, position);
            parameters.Add(p => p.Classes, new() { LabelIcon = "my-icon" });
        });

        var icon = com.Find(".bit-upl-lbl .bit-upl-lic");

        Assert.IsTrue(icon.ClassList.Contains("bit-icon--Upload"));
        Assert.IsTrue(icon.ClassList.Contains("my-icon"));
        // the text beside it already names the button.
        Assert.AreEqual("true", icon.GetAttribute("aria-hidden"));
        Assert.AreEqual(isEnd, com.Find(".bit-upl").ClassList.Contains("bit-upl-eni"));
    }

    [TestMethod]
    public void BitFileUploadShouldPreferTheExternalLabelIcon()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.LabelIcon, BitIconInfo.Fa("solid upload"));
            parameters.Add(p => p.LabelIconName, "Upload");
        });

        var icon = com.Find(".bit-upl-lic");

        Assert.IsTrue(icon.ClassList.Contains("fa-upload"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--Upload"));
    }

    [TestMethod]
    public void BitFileUploadShouldRenderTheDropArea()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowDropArea, true);
        });

        Assert.IsTrue(com.Find(".bit-upl").ClassList.Contains("bit-upl-dra"));
        // the drop area brings a glyph of its own when none is configured, and it is still the one button.
        Assert.IsTrue(com.Find("button.bit-upl-lbl .bit-upl-lic").ClassList.Contains("bit-icon--CloudUpload"));

        com.Render(parameters => parameters.Add(p => p.LabelIconName, "Add"));

        Assert.IsTrue(com.Find(".bit-upl-lic").ClassList.Contains("bit-icon--Add"));
    }

    [TestMethod]
    public void BitFileUploadShouldNotRenderTheBatchActionsByDefault()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        Assert.AreEqual(0, com.FindAll(".bit-upl-bat").Count);
    }

    [TestMethod]
    public void BitFileUploadShouldRenderTheBatchActionsOnlyWhenThereIsSomethingToActOn()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowBatchActions, true);
            parameters.Add(p => p.UploadAllText, "Send all");
        });

        // an empty list has nothing to act on.
        Assert.AreEqual(0, com.FindAll(".bit-upl-bat").Count);

        SelectFiles(com);

        // the buttons keep their places, and the ones with nothing to do are only marked unavailable.
        CollectionAssert.AreEqual(new[] { "Send all", "Cancel all", "Clear" },
                                  com.FindAll(".bit-upl-bab").Select(b => b.TextContent.Trim()).ToArray());
        CollectionAssert.AreEqual(new[] { false, true, false }, AriaDisabledStates(com));

        com.FindAll(".bit-upl-bab")[0].Click();

        // once everything is on its way only calling it off is left.
        Assert.IsTrue(com.Instance.Files.All(f => f.Status == BitFileUploadStatus.InProgress));
        CollectionAssert.AreEqual(new[] { true, false, true }, AriaDisabledStates(com));

        // an unavailable button still takes the click, and does nothing with it.
        com.FindAll(".bit-upl-bab")[2].Click();
        Assert.AreEqual(2, com.Instance.Files.Count);

        com.FindAll(".bit-upl-bab")[1].Click();

        Assert.IsTrue(com.Instance.Files.All(f => f.Status == BitFileUploadStatus.Canceled));
        // a canceled file can be retried, and a settled list cleared.
        CollectionAssert.AreEqual(new[] { false, true, false }, AriaDisabledStates(com));

        com.FindAll(".bit-upl-bab")[2].Click();

        Assert.AreEqual(0, com.Instance.Files.Count);
        Assert.AreEqual(0, com.FindAll(".bit-upl-bat").Count);

        static bool[] AriaDisabledStates(IRenderedComponent<BitFileUpload> com)
            => com.FindAll(".bit-upl-bab").Select(b => b.GetAttribute("aria-disabled") == "true").ToArray();
    }

    [TestMethod]
    public void BitFileUploadShouldNotOfferUploadAllWhenAutoUploading()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowBatchActions, true);
            parameters.Add(p => p.AutoUpload, true);
        });

        SelectFiles(com);

        // the selection already means upload, so there is no button to ask for it.
        var buttons = com.FindAll(".bit-upl-bab").Select(b => b.TextContent.Trim()).ToArray();
        CollectionAssert.AreEqual(new[] { "Cancel all", "Clear" }, buttons);
    }

    [TestMethod]
    public void BitFileUploadShouldDisableTheBatchActionsWhenDisabled()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowBatchActions, true);
        });

        SelectFiles(com);

        com.Render(parameters => parameters.Add(p => p.Disabled, true));

        Assert.IsTrue(com.FindAll(".bit-upl-bab").All(b => b.HasAttribute("disabled")));
    }

    [TestMethod]
    public void BitFileUploadParamsShouldCascadeTheNewParameters()
    {
        var bitParams = new BitFileUploadParams
        {
            ShowDropArea = true,
            ShowBatchActions = true,
            LabelIconName = "Add",
            LabelIconPlacement = BitPlacement.End,
            UploadAllText = "U",
            CancelAllText = "C",
            ClearText = "X",
        };

        var com = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { bitParams });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitFileUpload>(0);
                builder.AddAttribute(1, nameof(BitFileUpload.ClearText), "Own");
                builder.CloseComponent();
            });
        });

        var upload = com.FindComponent<BitFileUpload>().Instance;

        Assert.IsTrue(upload.ShowDropArea);
        Assert.IsTrue(upload.ShowBatchActions);
        Assert.AreEqual("Add", upload.LabelIconName);
        Assert.AreEqual(BitPlacement.End, upload.LabelIconPlacement);
        Assert.AreEqual("U", upload.UploadAllText);
        Assert.AreEqual("C", upload.CancelAllText);
        // what the component sets for itself wins over the cascade.
        Assert.AreEqual("Own", upload.ClearText);

        var root = com.Find(".bit-upl");
        Assert.IsTrue(root.ClassList.Contains("bit-upl-dra"));
        Assert.IsTrue(root.ClassList.Contains("bit-upl-eni"));
    }

    [TestMethod]
    public void BitFileUploadValidationShouldRequireAFile()
    {
        var com = RenderComponent<BitFileUploadValidationTest>();

        var form = com.Find("form");

        Assert.IsFalse(com.Find(".bit-upl").ClassList.Contains("bit-inv"));

        form.Submit();

        Assert.AreEqual(0, com.Instance.ValidCount);
        Assert.AreEqual(1, com.Instance.InvalidCount);
        Assert.IsTrue(com.Find(".bit-upl").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", com.Find(".bit-input-hidden").GetAttribute("aria-invalid"));

        // a selection of nothing but rejected files is still no value.
        SetupFiles([new() { Name = "big.txt", Size = 9999, FileId = "1", Index = 0 }]);
        com.Find(".bit-upl-fi").Change(string.Empty);

        Assert.IsNull(com.Instance.TestModel.Value);
        Assert.IsTrue(com.Find(".bit-upl").ClassList.Contains("bit-inv"));

        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "2", Index = 0 },
                    new() { Name = "big.txt", Size = 9999, FileId = "3", Index = 1 }]);
        com.Find(".bit-upl-fi").Change(string.Empty);

        // a file waiting to be uploaded is already part of the value, and the field is validated right away.
        Assert.AreEqual("a.txt", com.Instance.TestModel.Value);
        Assert.IsFalse(com.Find(".bit-upl").ClassList.Contains("bit-inv"));
        Assert.IsNull(com.Find(".bit-input-hidden").GetAttribute("aria-invalid"));

        form.Submit();

        Assert.AreEqual(1, com.Instance.ValidCount);
        Assert.AreEqual(1, com.Instance.InvalidCount);
    }

    [TestMethod]
    public async Task BitFileUploadValueShouldFollowTheStatusOfTheFiles()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 },
                    new() { Name = "big.txt", Size = 9999, FileId = "3", Index = 2 }]);

        var values = new List<string?>();

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.MaxSize, 1024);
            parameters.Add(p => p.OnChange, (string? value) => values.Add(value));
        });

        var instance = com.Instance;

        SelectFiles(com);

        // the pending files are part of the value, the rejected one is not.
        Assert.AreEqual("a.txt,b.txt", instance.Value);
        Assert.AreEqual("a.txt,b.txt", com.Find(".bit-input-hidden").GetAttribute("value"));

        await com.InvokeAsync(() => instance.RemoveFile(instance.Files[1]));

        Assert.AreEqual(BitFileUploadStatus.Removed, instance.Files[1].Status);
        Assert.AreEqual("a.txt", instance.Value);

        // a file on its way stays in the value.
        await com.InvokeAsync(() => instance.Upload());

        Assert.AreEqual(BitFileUploadStatus.InProgress, instance.Files[0].Status);
        Assert.AreEqual("a.txt", instance.Value);

        await com.InvokeAsync(() => instance.__HandleChunkUpload(0, 500, "boom"));

        Assert.AreEqual(BitFileUploadStatus.Failed, instance.Files[0].Status);
        Assert.IsNull(instance.Value);
        Assert.IsFalse(com.Find(".bit-input-hidden").HasAttribute("value"));

        // a retry puts it back, and a cancel takes it out again.
        await com.InvokeAsync(() => instance.Upload(instance.Files[0]));

        Assert.AreEqual(BitFileUploadStatus.InProgress, instance.Files[0].Status);
        Assert.AreEqual("a.txt", instance.Value);

        await com.InvokeAsync(() => instance.CancelUpload(instance.Files[0]));

        Assert.AreEqual(BitFileUploadStatus.Canceled, instance.Files[0].Status);
        Assert.IsNull(instance.Value);

        // the base OnChange heard every move of the value the user made, and only those: the failure was the
        // server's answer rather than an edit, so it moved the value without being reported as a change.
        CollectionAssert.AreEqual(new[] { "a.txt,b.txt", "a.txt", "a.txt", null }, values);
    }

    [TestMethod]
    public void BitFileUploadValueShouldNameThePreloadedFilesWithoutReportingAChange()
    {
        SetupFiles([new() { Name = "b.txt", Size = 100, FileId = "1", Index = 0 }]);

        string? value = null;
        var valueChanges = 0;
        var changes = new List<string?>();

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "invoice.pdf", Size = 100, FileId = "server-1" }
            ]);
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, (string? v) => { value = v; valueChanges++; });
            parameters.Add(p => p.OnChange, (string? v) => changes.Add(v));
        });

        // the record's own files are what the value names from the start, which is no change the user made.
        Assert.AreEqual("invoice.pdf", value);
        Assert.AreEqual(1, valueChanges);
        Assert.IsEmpty(changes);

        SelectFiles(com);

        Assert.AreEqual("invoice.pdf,b.txt", value);
        CollectionAssert.AreEqual(new[] { "invoice.pdf,b.txt" }, changes);
    }

    [TestMethod]
    public void BitFileUploadShouldCarryItsValueInAHiddenInput()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Name, "attachments");
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object>
            {
                ["data-test"] = "carrier",
                ["form"] = "upload-form"
            });
        });

        var root = com.Find(".bit-upl");
        var carrier = com.Find("input.bit-input-hidden");

        // the carrier is not the native file input, which holds what the browser picked rather than the list.
        Assert.IsTrue(root.LastElementChild!.ClassList.Contains("bit-input-hidden"));
        Assert.AreEqual("text", carrier.GetAttribute("type"));
        Assert.AreEqual("attachments", carrier.GetAttribute("name"));
        // Required stays off it: the browser would block the submit over a control nobody can see.
        Assert.IsFalse(carrier.HasAttribute("required"));
        Assert.AreEqual("carrier", carrier.GetAttribute("data-test"));
        Assert.AreEqual("upload-form", carrier.GetAttribute("form"));
        Assert.AreEqual("-1", carrier.GetAttribute("tabindex"));
        Assert.AreEqual("true", carrier.GetAttribute("aria-hidden"));
        Assert.IsFalse(carrier.HasAttribute("value"));
        Assert.IsFalse(com.Find(".bit-upl-fi").HasAttribute("data-test"));

        SelectFiles(com);

        Assert.AreEqual("a.txt", com.Find("input.bit-input-hidden").GetAttribute("value"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldReportTheFilesThroughOnFilesChangeAndTheValueThroughOnChange()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "big.txt", Size = 9999, FileId = "2", Index = 1 }]);

        var filesChanges = new List<BitFileInfo[]>();
        var values = new List<string?>();

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.MaxSize, 1024);
            parameters.Add(p => p.OnFilesChange, (BitFileInfo[] files) => filesChanges.Add(files));
            parameters.Add(p => p.OnChange, (string? value) => values.Add(value));
        });

        SelectFiles(com);

        // a selection hands the whole list over, the rejected file included; the value is what is left of it.
        Assert.HasCount(1, filesChanges);
        CollectionAssert.AreEqual(new[] { "a.txt", "big.txt" }, filesChanges[0].Select(f => f.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "a.txt" }, values);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));

        // a status change hands over the one file it is about; a failed upload is not an edit of the user's, so
        // the base OnChange does not hear of the value it emptied.
        var last = filesChanges[^1];
        Assert.HasCount(1, last);
        Assert.AreEqual("a.txt", last[0].Name);
        Assert.AreEqual(BitFileUploadStatus.Failed, last[0].Status);
        CollectionAssert.AreEqual(new[] { "a.txt" }, values);
        Assert.IsNull(com.Instance.Value);
    }

    [TestMethod,
        DataRow(null),
        DataRow("")
    ]
    public void BitFileUploadShouldResetTheSelectionWhenTheValueIsEmptiedFromOutside(string? emptied)
    {
        SetupFiles([new() { Name = "b.txt", Size = 100, FileId = "1", Index = 0 }]);

        string? value = null;
        var valueChanges = 0;
        var filesChanges = 0;
        var changes = 0;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "invoice.pdf", Size = 100, FileId = "server-1" }
            ]);
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, (string? v) => { value = v; valueChanges++; });
            parameters.Add(p => p.OnFilesChange, () => filesChanges++);
            parameters.Add(p => p.OnChange, () => changes++);
        });

        SelectFiles(com);

        Assert.AreEqual("invoice.pdf,b.txt", value);
        Assert.AreEqual(2, valueChanges);
        Assert.AreEqual(1, filesChanges);
        Assert.AreEqual(1, changes);

        com.Render(parameters => parameters.Add(p => p.Value, emptied));

        // a form reset or a model cleared after a save undoes the selection, as Reset does - the record's own
        // files stay, and so the value names them again - and quietly, since the change came from the consumer
        // rather than the user.
        Assert.AreEqual("invoice.pdf", com.Instance.Files.Single().Name);
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.FileUpload.reset"].Count);
        Assert.AreEqual("invoice.pdf", value);
        Assert.AreEqual(3, valueChanges);
        Assert.AreEqual(1, filesChanges);
        Assert.AreEqual(1, changes);
    }

    [TestMethod]
    public void BitFileUploadShouldLeaveTheSelectionAloneForAPushedValueThatNamesFiles()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        string? value = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, (string? v) => value = v);
        });

        SelectFiles(com);

        Assert.AreEqual("a.txt", value);

        // a browser cannot be handed files from code, so a value naming other files changes nothing.
        com.Render(parameters => parameters.Add(p => p.Value, "other.txt"));

        Assert.AreEqual("a.txt", com.Instance.Files.Single().Name);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.FileUpload.reset"].Count);

        // the list writes its own value back the next time it changes.
        SetupFiles([new() { Name = "b.txt", Size = 100, FileId = "2", Index = 0 }]);
        SelectFiles(com);

        Assert.AreEqual("b.txt", value);
    }

    [TestMethod]
    public async Task BitFileUploadResetShouldPublishANullValueWithoutTheChangeCallbacks()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        string? value = null;
        var valueChanges = 0;
        var filesChanges = 0;
        var changes = 0;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, (string? v) => { value = v; valueChanges++; });
            parameters.Add(p => p.OnFilesChange, () => filesChanges++);
            parameters.Add(p => p.OnChange, () => changes++);
        });

        SelectFiles(com);

        Assert.AreEqual("a.txt", value);
        Assert.AreEqual(1, valueChanges);
        Assert.AreEqual(1, filesChanges);
        Assert.AreEqual(1, changes);

        await com.InvokeAsync(() => com.Instance.Reset());

        // the binding follows the emptied list, but nothing reports a change the user did not make.
        Assert.IsNull(value);
        Assert.IsNull(com.Instance.Value);
        Assert.AreEqual(2, valueChanges);
        Assert.AreEqual(1, filesChanges);
        Assert.AreEqual(1, changes);
        Assert.IsEmpty(com.Instance.Files);
    }

    [TestMethod]
    public async Task BitFileUploadReadOnlyShouldRefuseToChangeAPendingFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowRemoveButton, true);
            parameters.Add(p => p.ShowBatchActions, true);
        });

        SelectFiles(com);

        com.Render(parameters => parameters.Add(p => p.ReadOnly, true));

        var root = com.Find(".bit-upl");
        var browse = com.Find(".bit-upl-lbl");

        Assert.IsTrue(root.ClassList.Contains("bit-upl-rdl"));
        Assert.IsFalse(root.ClassList.Contains("bit-dis"));
        Assert.IsTrue(com.Find("input.bit-input-hidden").HasAttribute("readonly"));

        // every button stays in the tab order and says it is unavailable rather than being taken away.
        Assert.AreEqual("true", browse.GetAttribute("aria-disabled"));
        Assert.IsFalse(browse.HasAttribute("disabled"));
        Assert.HasCount(2, com.FindAll(".bit-upl-usi"));
        Assert.IsTrue(com.FindAll(".bit-upl-usi").All(b => b.GetAttribute("aria-disabled") == "true" && b.HasAttribute("disabled") is false));
        Assert.HasCount(3, com.FindAll(".bit-upl-bab"));
        Assert.IsTrue(com.FindAll(".bit-upl-bab").All(b => b.GetAttribute("aria-disabled") == "true" && b.HasAttribute("disabled") is false));

        com.FindAll(".bit-upl-usi").Single(b => b.GetAttribute("title") == "Upload").Click();
        com.FindAll(".bit-upl-usi").Single(b => b.GetAttribute("title") == "Remove").Click();
        com.FindAll(".bit-upl-bab")[0].Click();
        com.FindAll(".bit-upl-bab")[2].Click();

        Assert.AreEqual(BitFileUploadStatus.Pending, com.Instance.Files.Single().Status);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.FileUpload.upload"].Count);

        await browse.ClickAsync(new());
        await com.InvokeAsync(() => com.Instance.Browse());

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.FileUpload.browse"].Count);

        // an editable one browses again.
        com.Render(parameters => parameters.Add(p => p.ReadOnly, false));

        Assert.IsFalse(com.Find(".bit-upl").ClassList.Contains("bit-upl-rdl"));
        Assert.IsNull(com.Find(".bit-upl-lbl").GetAttribute("aria-disabled"));

        await com.InvokeAsync(() => com.Instance.Browse());

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.FileUpload.browse"].Count);
    }

    [TestMethod]
    public async Task BitFileUploadReadOnlyShouldRefuseToPauseOrCancelARunningFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowBatchActions, true);
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);

        com.Render(parameters => parameters.Add(p => p.ReadOnly, true));

        var buttons = com.FindAll(".bit-upl-usi");

        CollectionAssert.AreEqual(new[] { "Pause", "Cancel" }, buttons.Select(b => b.GetAttribute("title")).ToArray());
        Assert.IsTrue(buttons.All(b => b.GetAttribute("aria-disabled") == "true" && b.HasAttribute("disabled") is false));

        buttons[0].Click();
        com.FindAll(".bit-upl-usi")[1].Click();
        // Cancel all.
        com.FindAll(".bit-upl-bab")[1].Click();

        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.FileUpload.pause"].Count);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitFileUploadReadOnlyShouldTurnDropAndPasteOff(bool readOnly)
    {
        RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, readOnly);
            parameters.Add(p => p.AllowDrop, true);
            parameters.Add(p => p.AllowPaste, true);
        });

        var args = Context.JSInterop.Invocations
                                    .Single(i => i.Identifier == "BitBlazorUI.FileUpload.setupDragDrop").Arguments;

        Assert.AreEqual(readOnly is false, args[4]);
        Assert.AreEqual(readOnly is false, args[5]);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitFileUploadShouldTakeReadOnlyAndRequiredFromTheCascade(bool readOnly)
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitFileUploadParams
            {
                ReadOnly = readOnly,
                Required = true
            }
        };

        var com = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitFileUpload>(0);
                builder.CloseComponent();
            });
        });

        var upload = com.FindComponent<BitFileUpload>().Instance;
        var carrier = com.Find("input.bit-input-hidden");

        Assert.AreEqual(readOnly, upload.ReadOnly);
        Assert.IsTrue(upload.Required);
        Assert.AreEqual(readOnly, com.Find(".bit-upl").ClassList.Contains("bit-upl-rdl"));
        Assert.AreEqual(readOnly ? "true" : null, com.Find(".bit-upl-lbl").GetAttribute("aria-disabled"));
        Assert.IsFalse(carrier.HasAttribute("required"));
        Assert.AreEqual(readOnly, carrier.HasAttribute("readonly"));
    }

    [TestMethod]
    public void BitFileUploadDirectReadOnlyShouldOverrideTheCascadedOne()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitFileUploadParams
            {
                ReadOnly = true,
                Required = true
            }
        };

        var com = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitFileUpload>(0);
                builder.AddAttribute(1, nameof(BitFileUpload.ReadOnly), false);
                builder.CloseComponent();
            });
        });

        // an explicit false is a written parameter like any other, so the cascade does not fill it in.
        Assert.IsFalse(com.Find(".bit-upl").ClassList.Contains("bit-upl-rdl"));
        Assert.IsNull(com.Find(".bit-upl-lbl").GetAttribute("aria-disabled"));

        // what the markup left unwritten still comes from the cascade.
        Assert.IsTrue(com.FindComponent<BitFileUpload>().Instance.Required);
    }

    [TestMethod]
    public void BitFileUploadShouldNameThePreloadedFilesAgainWhenTheValueIsEmptiedFromOutside()
    {
        string? value = null;
        var changes = 0;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.PreloadedFiles, (IReadOnlyCollection<BitFileInfo>)
            [
                new() { Name = "invoice.pdf", Size = 100, FileId = "server-1" }
            ]);
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, (string? v) => value = v);
            parameters.Add(p => p.OnChange, () => changes++);
        });

        Assert.AreEqual("invoice.pdf", value);

        // nothing was picked here, so there is no selection to reset - but the list still shows the record's file,
        // and the value names it again rather than disagreeing with what is shown.
        com.Render(parameters => parameters.Add(p => p.Value, (string?)null));

        Assert.AreEqual("invoice.pdf", com.Instance.Files.Single().Name);
        Assert.AreEqual("invoice.pdf", value);
        Assert.AreEqual("invoice.pdf", com.Instance.Value);
        Assert.IsEmpty(Context.JSInterop.Invocations["BitBlazorUI.FileUpload.reset"]);
        Assert.AreEqual(0, changes);
    }

    [TestMethod]
    public void BitFileUploadPreloadedFilesShouldLeaveTheEditContextUnmodified()
    {
        var model = new BitFileUploadTestModel();
        var editContext = new EditContext(model);
        editContext.EnableDataAnnotationsValidation(Context.Services);

        var com = RenderComponent<CascadingValue<EditContext>>(parameters =>
        {
            parameters.Add(p => p.Value, editContext);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<BitFileUpload>(0);
                builder.AddAttribute(1, nameof(BitFileUpload.PreloadedFiles), (IReadOnlyCollection<BitFileInfo>)
                [
                    new() { Name = "invoice.pdf", Size = 100, FileId = "server-1" }
                ]);
                builder.AddAttribute(2, nameof(BitFileUpload.Value), model.Value);
                builder.AddAttribute(3, nameof(BitFileUpload.ValueChanged),
                                     EventCallback.Factory.Create<string?>(this, v => model.Value = v));
                builder.AddAttribute(4, nameof(BitFileUpload.ValueExpression),
                                     (System.Linq.Expressions.Expression<Func<string?>>)(() => model.Value));
                builder.CloseComponent();
            }));
        });

        // loading the record the form edits is not an edit of it: the value names its files, but no field is
        // marked modified or validated before the user does anything.
        Assert.AreEqual("invoice.pdf", model.Value);
        Assert.IsFalse(editContext.IsModified());
        Assert.IsFalse(editContext.GetValidationMessages().Any());
    }

    [TestMethod]
    public void BitFileUploadReadOnlyShouldTakeNoSelectionThroughItsNativeInput()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var filesChanges = 0;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.OnFilesChange, () => filesChanges++);
        });

        var nativeInput = com.Find(".bit-upl-fi");

        // a label of the app's own pointed at InputId opens no dialog on a disabled native input...
        Assert.IsTrue(nativeInput.HasAttribute("disabled"));
        Assert.AreEqual("true", nativeInput.GetAttribute("aria-disabled"));

        // ...and a selection that reaches it all the same is not taken.
        nativeInput.Change(string.Empty);

        Assert.IsEmpty(com.Instance.Files);
        Assert.AreEqual(0, filesChanges);
        Assert.IsNull(com.Instance.Value);
        Assert.IsEmpty(Context.JSInterop.Invocations["BitBlazorUI.FileUpload.setup"]);
    }

    [TestMethod]
    public void BitFileUploadShouldDeclareAFailedValidationOnItsBrowseButton()
    {
        var com = RenderComponent<BitFileUploadValidationTest>();

        Assert.IsNull(com.Find(".bit-upl-lbl").GetAttribute("aria-invalid"));

        com.Find("form").Submit();

        // the input the value travels through is out of the accessibility tree, so the button the user operates is
        // what tells a screen reader that the field is in error.
        Assert.AreEqual("true", com.Find(".bit-upl-lbl").GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldUpdateTheValueBeforeReportingAStatusChange()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var order = new List<string>();
        BitFileUpload? upload = null;

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnChange, (string? v) => order.Add($"value:{v}"));
            parameters.Add(p => p.OnFilesChange, (BitFileInfo[] files) => order.Add($"files:{upload!.Value}"));
        });

        upload = com.Instance;

        SelectFiles(com);
        await com.InvokeAsync(() => upload.CancelUpload(upload.Files[0]));

        // a status change reports the value ahead of the files, as a selection does, so a handler of either reads
        // the value the change left behind.
        CollectionAssert.AreEqual(new[] { "value:a.txt", "files:a.txt", "value:", "files:" }, order);
    }

    [TestMethod]
    public void BitFileUploadShouldRenderTheUploadAndRemoveIconsAndTitlesOfAPendingFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.ShowRemoveButton, true);
            parameters.Add(p => p.UploadIconName, "Send");
            parameters.Add(p => p.UploadButtonTitle, "Send it");
            parameters.Add(p => p.RemoveIconName, "Trash");
            parameters.Add(p => p.RemoveButtonTitle, "Drop it");
        });

        SelectFiles(com);

        var upload = com.Find(".bit-upl-usi[title='Send it']");
        Assert.IsTrue(upload.QuerySelector("i")!.ClassList.Contains("bit-icon--Send"));
        Assert.AreEqual("Send it a.txt", upload.GetAttribute("aria-label"));
        Assert.AreEqual("true", upload.QuerySelector("i")!.GetAttribute("aria-hidden"));

        var remove = com.Find(".bit-upl-usi[title='Drop it']");
        Assert.IsTrue(remove.QuerySelector("i")!.ClassList.Contains("bit-icon--Trash"));
        Assert.AreEqual("Drop it a.txt", remove.GetAttribute("aria-label"));

        // an icon object wins over the name beside it.
        com.Render(parameters =>
        {
            parameters.Add(p => p.UploadIcon, BitIconInfo.Fa("solid cloud-arrow-up"));
            parameters.Add(p => p.RemoveIcon, BitIconInfo.Bi("trash"));
        });

        var uploadIcon = com.Find(".bit-upl-usi[title='Send it'] i");
        Assert.IsTrue(uploadIcon.ClassList.Contains("fa-cloud-arrow-up"));
        Assert.IsFalse(uploadIcon.ClassList.Contains("bit-icon--Send"));

        var removeIcon = com.Find(".bit-upl-usi[title='Drop it'] i");
        Assert.IsTrue(removeIcon.ClassList.Contains("bi-trash"));
        Assert.IsFalse(removeIcon.ClassList.Contains("bit-icon--Trash"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldRenderThePauseAndCancelIconsAndTitlesOfARunningFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        // the defaults first.
        CollectionAssert.AreEqual(new[] { "Pause", "Cancel" }, com.FindAll(".bit-upl-usi").Select(b => b.GetAttribute("title")).ToArray());
        Assert.IsTrue(com.Find(".bit-upl-usi[title='Pause'] i").ClassList.Contains("bit-icon--Pause"));
        Assert.IsTrue(com.Find(".bit-upl-usi[title='Cancel'] i").ClassList.Contains("bit-icon--Cancel"));

        com.Render(parameters =>
        {
            parameters.Add(p => p.PauseIconName, "Stop");
            parameters.Add(p => p.PauseButtonTitle, "Hold");
            parameters.Add(p => p.CancelIconName, "Clear");
            parameters.Add(p => p.CancelButtonTitle, "Call off");
        });

        var pause = com.Find(".bit-upl-usi[title='Hold']");
        Assert.IsTrue(pause.QuerySelector("i")!.ClassList.Contains("bit-icon--Stop"));
        Assert.AreEqual("Hold a.txt", pause.GetAttribute("aria-label"));

        var cancel = com.Find(".bit-upl-usi[title='Call off']");
        Assert.IsTrue(cancel.QuerySelector("i")!.ClassList.Contains("bit-icon--Clear"));
        Assert.AreEqual("Call off a.txt", cancel.GetAttribute("aria-label"));

        // an icon object wins over the name beside it.
        com.Render(parameters =>
        {
            parameters.Add(p => p.PauseIcon, BitIconInfo.Bi("pause-circle"));
            parameters.Add(p => p.CancelIcon, BitIconInfo.Fa("solid circle-xmark"));
        });

        Assert.IsTrue(com.Find(".bit-upl-usi[title='Hold'] i").ClassList.Contains("bi-pause-circle"));
        Assert.IsFalse(com.Find(".bit-upl-usi[title='Hold'] i").ClassList.Contains("bit-icon--Stop"));
        Assert.IsTrue(com.Find(".bit-upl-usi[title='Call off'] i").ClassList.Contains("fa-circle-xmark"));
    }

    [TestMethod]
    public async Task BitFileUploadItemButtonsShouldDriveTheirFile()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        await com.Find(".bit-upl-usi[title='Upload']").ClickAsync(new());
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);

        await com.Find(".bit-upl-usi[title='Pause']").ClickAsync(new());
        Assert.AreEqual(BitFileUploadStatus.Paused, com.Instance.Files[0].Status);

        // a paused file offers its upload button again, to resume it, beside the cancel button.
        CollectionAssert.AreEqual(new[] { "Upload", "Cancel" }, com.FindAll(".bit-upl-usi").Select(b => b.GetAttribute("title")).ToArray());

        await com.Find(".bit-upl-usi[title='Upload']").ClickAsync(new());
        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);

        await com.Find(".bit-upl-usi[title='Cancel']").ClickAsync(new());
        Assert.AreEqual(BitFileUploadStatus.Canceled, com.Instance.Files[0].Status);

        // a canceled file is retried rather than started.
        Assert.AreEqual("Retry", com.Find(".bit-upl-usi").GetAttribute("title"));
    }

    [TestMethod]
    public async Task BitFileUploadShouldReportTheStartAndTheProgressOfAnUpload()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var uploading = new List<string>();
        var progress = new List<long>();

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.OnUploading, (BitFileInfo file) => uploading.Add(file.Name));
            parameters.Add(p => p.OnProgress, (BitFileInfo file) => progress.Add(file.LastChunkUploadedSize));
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        CollectionAssert.AreEqual(new[] { "a.txt" }, uploading);

        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 40));
        await com.InvokeAsync(() => com.Instance.__HandleChunkUploadProgress(0, 70));

        // the first report is the start of the request itself, before a byte has gone out.
        CollectionAssert.AreEqual(new long[] { 0, 40, 70 }, progress);
    }

    [TestMethod]
    public void BitFileUploadShouldHandTheRequestSettingsToTheScript()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var headers = new Dictionary<string, string> { ["x-static"] = "1" };

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Append, true);
            parameters.Add(p => p.UploadUrl, "/upload");
            parameters.Add(p => p.UploadRequestHttpHeaders, headers);
            parameters.Add(p => p.UploadRequestHttpMethod, "PUT");
            parameters.Add(p => p.WithCredentials, true);
            parameters.Add(p => p.UploadTimeout, TimeSpan.FromSeconds(2));
            parameters.Add(p => p.UploadFormFieldName, "payload");
            parameters.Add(p => p.ShowPreview, true);
            parameters.Add(p => p.ReadImageDimensions, true);
        });

        SelectFiles(com);

        var args = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.FileUpload.setup").Arguments;

        Assert.AreEqual(true, args[3]);
        Assert.AreEqual("/upload", args[4]);
        Assert.AreSame(headers, args[5]);
        Assert.AreEqual("PUT", args[6]);
        Assert.AreEqual(true, args[7]);
        Assert.AreEqual(2000L, args[8]);
        Assert.AreEqual("payload", args[9]);
        Assert.AreEqual(true, args[10]);
        Assert.AreEqual(true, args[11]);
    }

    [TestMethod]
    public async Task BitFileUploadShouldSendTheQueryStringsAndTheHeadersOfTheRemoveRequest()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "file-1", Index = 0 }]);

        var handler = SetupHttpClient(HttpStatusCode.OK);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.RemoveUrl, "https://localhost/remove");
            parameters.Add(p => p.RemoveRequestQueryStrings, new Dictionary<string, string> { ["album"] = "trip" });
            parameters.Add(p => p.RemoveRequestHttpHeaders, new Dictionary<string, string> { ["x-static"] = "1" });
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, "done"));
        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        var request = handler.LastRequest!;
        var url = request.RequestUri!.ToString();

        Assert.IsTrue(url.Contains("fileName=a.txt"));
        Assert.IsTrue(url.Contains("album=trip"));
        Assert.AreEqual("1", request.Headers.GetValues("x-static").Single());

        // the providers answer in place of the static values, right before the request goes out.
        SetupFiles([new() { Name = "b.txt", Size = 100, FileId = "file-2", Index = 0 }]);

        com.Render(parameters =>
        {
            parameters.Add(p => p.RemoveRequestQueryStringsProvider, () => Task.FromResult(new Dictionary<string, string> { ["token"] = "fresh" }));
            parameters.Add(p => p.RemoveRequestHttpHeadersProvider, () => Task.FromResult(new Dictionary<string, string> { ["x-fresh"] = "2" }));
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, "done"));
        await com.InvokeAsync(() => com.Instance.RemoveFile(com.Instance.Files[0]));

        request = handler.LastRequest!;
        url = request.RequestUri!.ToString();

        Assert.IsTrue(url.Contains("fileName=b.txt"));
        Assert.IsTrue(url.Contains("token=fresh"));
        Assert.IsFalse(url.Contains("album=trip"));
        Assert.AreEqual("2", request.Headers.GetValues("x-fresh").Single());
        Assert.IsFalse(request.Headers.Contains("x-static"));
    }

    [TestMethod]
    public void BitFileUploadAutoUploadShouldStartTheSelectionRightAway()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.AutoUpload, true);
        });

        SelectFiles(com);

        Assert.AreEqual(BitFileUploadStatus.InProgress, com.Instance.Files[0].Status);
        Assert.HasCount(1, Context.JSInterop.Invocations["BitBlazorUI.FileUpload.upload"]);
    }

    [TestMethod]
    public void BitFileUploadShouldRenderTheCustomRejectionMessages()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, LastModified = 5, FileId = "1", Index = 0 },
                    new() { Name = "a.txt", Size = 100, LastModified = 5, FileId = "2", Index = 1 },
                    new() { Name = "big.txt", Size = 9999, FileId = "3", Index = 2 },
                    new() { Name = "doc.pdf", Size = 100, FileId = "4", Index = 3 },
                    new() { Name = "c.txt", Size = 100, FileId = "5", Index = 4 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.AllowDuplicates, false);
            parameters.Add(p => p.DuplicateErrorMessage, "Twice");
            parameters.Add(p => p.MaxSize, 1024);
            parameters.Add(p => p.MaxSizeErrorMessage, "Too big");
            parameters.Add(p => p.AllowedExtensions, new[] { ".txt" });
            parameters.Add(p => p.NotAllowedExtensionErrorMessage, "Wrong kind");
            parameters.Add(p => p.MaxCount, 1);
            parameters.Add(p => p.MaxCountErrorMessage, "Too many");
        });

        SelectFiles(com);

        var messages = com.FindAll(".bit-upl-us").Select(m => m.TextContent.Trim()).ToArray();

        CollectionAssert.AreEqual(new[] { string.Empty, "Twice", "Too big", "Wrong kind", "Too many" }, messages);
    }

    [TestMethod]
    public async Task BitFileUploadShouldRenderTheCustomOutcomeMessages()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.SuccessfulUploadMessage, "Landed");
            parameters.Add(p => p.FailedUploadMessage, "Broke");
            parameters.Add(p => p.CanceledUploadMessage, "Called off");
            parameters.Add(p => p.QueuedUploadMessage, "In line");
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 500, "boom"));
        Assert.AreEqual("Broke", com.Find(".bit-upl-us").TextContent.Trim());

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.CancelUpload());
        Assert.AreEqual("Called off", com.Find(".bit-upl-us").TextContent.Trim());

        await com.InvokeAsync(() => com.Instance.Upload());
        await com.InvokeAsync(() => com.Instance.__HandleChunkUpload(0, 200, "done"));
        Assert.AreEqual("Landed", com.Find(".bit-upl-us").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitFileUploadShouldRenderTheCustomQueuedMessage()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 },
                    new() { Name = "b.txt", Size = 100, FileId = "2", Index = 1 }]);

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.ConcurrentUploads, 1);
            parameters.Add(p => p.QueuedUploadMessage, "In line");
        });

        SelectFiles(com);

        await com.InvokeAsync(() => com.Instance.Upload());

        Assert.AreEqual("In line", com.FindAll(".bit-upl-us")[0].TextContent.Trim());
    }

    [TestMethod]
    public void BitFileUploadShouldRenderTheBaseParametersOnItsRoot()
    {
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Id, "attachments-field");
            parameters.Add(p => p.Class, "custom-class");
            parameters.Add(p => p.Style, "margin: 1px;");
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.Visibility, BitVisibility.Hidden);
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object> { ["data-test"] = "root" });
        });

        var root = com.Find(".bit-upl");

        Assert.AreEqual("attachments-field", root.Id);
        Assert.IsTrue(root.ClassList.Contains("custom-class"));
        Assert.IsTrue(root.ClassList.Contains("bit-rtl"));
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        StringAssert.Contains(root.GetAttribute("style"), "margin: 1px;");
        StringAssert.Contains(root.GetAttribute("style"), "visibility:hidden");
        Assert.AreEqual("root", root.GetAttribute("data-test"));
    }

    [TestMethod]
    public void BitFileUploadDisabledShouldDropThePagesActivationHandlers()
    {
        var clicks = 0;
        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object>
            {
                ["onclick"] = EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, () => clicks++),
                ["data-kept"] = "yes",
            });
        });

        com.Find(".bit-upl").Click();
        Assert.AreEqual(1, clicks);

        com.Render(parameters => parameters.Add(p => p.Disabled, true));

        var root = com.Find(".bit-upl");
        Assert.IsTrue(root.ClassList.Contains("bit-dis"));
        Assert.AreEqual("yes", root.GetAttribute("data-kept"));

        // the browse button, the native input and the carrier all say they are unavailable.
        Assert.AreEqual("true", com.Find(".bit-upl-lbl").GetAttribute("aria-disabled"));
        Assert.AreEqual("true", com.Find(".bit-upl-fi").GetAttribute("aria-disabled"));
        var carrier = com.Find("input.bit-input-hidden");
        Assert.IsTrue(carrier.HasAttribute("disabled"));
        Assert.AreEqual("true", carrier.GetAttribute("aria-disabled"));

        // a click reaching the root - one a screen reader dispatches, one bubbling up from inside - runs no
        // handler of the page while the component is disabled.
        try
        {
            root.Click();
        }
        catch (MissingEventHandlerException) { }

        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public async Task BitFileUploadFocusShouldLandOnTheBrowseButtonWhileThereIsOne()
    {
        var com = RenderComponent<BitFileUpload>();

        await com.InvokeAsync(async () => await com.Instance.FocusAsync());

        Context.JSInterop.VerifyFocusAsyncInvoke();

        // a hidden button is nothing to focus.
        var hidden = RenderComponent<BitFileUpload>(parameters => parameters.Add(p => p.HideLabel, true));

        var focusCalls = Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus");

        await hidden.InvokeAsync(async () => await hidden.Instance.FocusAsync());

        Assert.AreEqual(focusCalls, Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus"));
    }

    [TestMethod]
    public async Task BitFileUploadDisposeShouldReleaseTheScriptSide()
    {
        var com = RenderComponent<BitFileUpload>();

        await com.Instance.DisposeAsync();

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.FileUpload.clear"].Count);
    }

    [TestMethod]
    public async Task BitFileUploadDisposeShouldKeepItsDotNetReferenceUntilTheUploadersAreCleared()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        // The script answers later, the way it does in a browser: until the uploaders are cleared an upload in flight
        // still reports its progress through the reference the files were set up with.
        var clear = Context.JSInterop.SetupVoid("BitBlazorUI.FileUpload.clear", _ => true);

        var com = RenderComponent<BitFileUpload>();

        SelectFiles(com);

        var setup = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.FileUpload.setup");
        var reference = (DotNetObjectReference<BitFileUpload>)setup.Arguments[1]!;
        var fileUpload = com.Instance;

        var disposal = Context.DisposeComponentsAsync();

        Assert.HasCount(1, clear.Invocations);
        Assert.AreSame(fileUpload, reference.Value);

        clear.SetVoidResult();
        await disposal;

        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = reference.Value);
    }

    [TestMethod]
    public async Task BitFileUploadClassesAndStylesShouldReachEveryPartOfAnItem()
    {
        SetupFiles([new() { Name = "a.txt", Size = 100, FileId = "1", Index = 0 }]);

        var classes = new BitFileUploadClassStyles
        {
            LabelIcon = "c-label-icon",
            Description = "c-description",
            FileList = "c-list",
            FileItem = "c-item",
            Preview = "c-preview",
            PreviewIcon = "c-preview-icon",
            FileName = "c-name",
            FileSize = "c-size",
            Percentage = "c-percentage",
            ProgressBarContainer = "c-progress-container",
            ProgressBar = "c-progress",
            StatusMessage = "c-status",
            UploadButton = "c-upload",
            UploadIcon = "c-upload-icon",
            PauseButton = "c-pause",
            PauseIcon = "c-pause-icon",
            CancelButton = "c-cancel",
            CancelIcon = "c-cancel-icon",
            RemoveButton = "c-remove",
            RemoveIcon = "c-remove-icon",
            BatchActions = "c-batch",
            BatchActionButton = "c-batch-button",
        };

        var styles = new BitFileUploadClassStyles
        {
            LabelIcon = "--s: label-icon;",
            Description = "--s: description;",
            FileList = "--s: list;",
            FileItem = "--s: item;",
            Preview = "--s: preview;",
            PreviewIcon = "--s: preview-icon;",
            FileName = "--s: name;",
            FileSize = "--s: size;",
            Percentage = "--s: percentage;",
            ProgressBarContainer = "--s: progress-container;",
            ProgressBar = "--s: progress;",
            StatusMessage = "--s: status;",
            UploadButton = "--s: upload;",
            UploadIcon = "--s: upload-icon;",
            PauseButton = "--s: pause;",
            PauseIcon = "--s: pause-icon;",
            CancelButton = "--s: cancel;",
            CancelIcon = "--s: cancel-icon;",
            RemoveButton = "--s: remove;",
            RemoveIcon = "--s: remove-icon;",
            BatchActions = "--s: batch;",
            BatchActionButton = "--s: batch-button;",
        };

        var com = RenderComponent<BitFileUpload>(parameters =>
        {
            parameters.Add(p => p.Classes, classes);
            parameters.Add(p => p.Styles, styles);
            parameters.Add(p => p.LabelIconName, "Upload");
            parameters.Add(p => p.Description, "A hint");
            parameters.Add(p => p.ShowPreview, true);
            parameters.Add(p => p.ShowRemoveButton, true);
            parameters.Add(p => p.ShowBatchActions, true);
        });

        SelectFiles(com);

        void AssertPart(string selector, string cssClass, string style)
        {
            var element = com.Find(selector);

            Assert.IsTrue(element.ClassList.Contains(cssClass), $"{selector} lacks {cssClass}.");
            StringAssert.Contains(element.GetAttribute("style") ?? string.Empty, style, $"{selector} lacks {style}.");
        }

        AssertPart(".bit-upl-lic", "c-label-icon", "--s: label-icon;");
        AssertPart(".bit-upl-dsc", "c-description", "--s: description;");
        AssertPart(".bit-upl-fl", "c-list", "--s: list;");
        AssertPart(".bit-upl-itm", "c-item", "--s: item;");
        AssertPart(".bit-upl-prv", "c-preview", "--s: preview;");
        AssertPart(".bit-upl-prv i", "c-preview-icon", "--s: preview-icon;");
        AssertPart(".bit-upl-fn", "c-name", "--s: name;");
        AssertPart(".bit-upl-fs", "c-size", "--s: size;");
        AssertPart(".bit-upl-pct", "c-percentage", "--s: percentage;");
        AssertPart(".bit-upl-us", "c-status", "--s: status;");
        AssertPart(".bit-upl-usi[title='Upload']", "c-upload", "--s: upload;");
        AssertPart(".bit-upl-usi[title='Upload'] i", "c-upload-icon", "--s: upload-icon;");
        AssertPart(".bit-upl-usi[title='Remove']", "c-remove", "--s: remove;");
        AssertPart(".bit-upl-usi[title='Remove'] i", "c-remove-icon", "--s: remove-icon;");
        AssertPart(".bit-upl-bat", "c-batch", "--s: batch;");
        AssertPart(".bit-upl-bab", "c-batch-button", "--s: batch-button;");

        await com.InvokeAsync(() => com.Instance.Upload());

        AssertPart(".bit-upl-pbc", "c-progress-container", "--s: progress-container;");
        AssertPart(".bit-upl-pgb", "c-progress", "--s: progress;");
        AssertPart(".bit-upl-usi[title='Pause']", "c-pause", "--s: pause;");
        AssertPart(".bit-upl-usi[title='Pause'] i", "c-pause-icon", "--s: pause-icon;");
        AssertPart(".bit-upl-usi[title='Cancel']", "c-cancel", "--s: cancel;");
        AssertPart(".bit-upl-usi[title='Cancel'] i", "c-cancel-icon", "--s: cancel-icon;");
    }

    private void SetupFiles(BitFileInfo[] files)
    {
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.FileUpload.setup", _ => true).SetResult(JsJson.Json(files));
    }

    private FakeHttpMessageHandler SetupHttpClient(HttpStatusCode statusCode)
    {
        var handler = new FakeHttpMessageHandler(statusCode);

        // registered through a factory rather than as a ready-made instance so that the container
        // owns the client - and through it the handler - and disposes both with the test context.
        Context.Services.AddSingleton(_ => new HttpClient(handler));

        return handler;
    }

    private static void SelectFiles(IRenderedComponent<BitFileUpload> com)
    {
        com.Find(".bit-upl-fi").Change(string.Empty);
    }

    private sealed class FakeHttpMessageHandler(HttpStatusCode statusCode) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;

            return Task.FromResult(new HttpResponseMessage(statusCode));
        }
    }
}
