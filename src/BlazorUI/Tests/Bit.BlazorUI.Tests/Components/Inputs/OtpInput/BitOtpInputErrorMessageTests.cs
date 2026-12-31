using System.Collections.Generic;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.OtpInput;

/// <summary>
/// Covers what is the OTP input's own of the rejection BitInputErrorContractTests holds every input to: the one status
/// region it shares between the wait, the message and the description, and the code that can be filled in again.
/// </summary>
[TestClass]
public class BitOtpInputErrorMessageTests : BunitTestContext
{
    [TestMethod]
    public void BitOtpInputErrorMessageShouldStandAheadOfTheDescription()
    {
        var component = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Description, "We sent it to your phone.");
            parameters.Add(p => p.ErrorMessage, "That code has expired.");
        });

        Assert.HasCount(1, component.FindAll(".bit-otp-erm + .bit-otp-dsc"));

        // The group reads the two, and no box of its own does, which would repeat them at every character.
        Assert.AreEqual($"{component.Find(".bit-otp-erm").Id} {component.Find(".bit-otp-dsc").Id}",
                        component.Find(".bit-otp-iwr").GetAttribute("aria-describedby"));
        Assert.IsEmpty(component.FindAll(".bit-otp-inp[aria-describedby]"));
    }

    [TestMethod]
    public void BitOtpInputShouldAnnounceTheWaitThenTheMessageThenTheDescription()
    {
        var component = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Description, "We sent it to your phone.");
            parameters.Add(p => p.ErrorMessage, "That code has expired.");
            parameters.Add(p => p.Invalid, true);
            parameters.Add(p => p.Loading, true);
        });

        Assert.HasCount(1, component.FindAll("[role=status]"));
        Assert.AreEqual("We sent it to your phone.", component.Find("[role=status]").TextContent);

        component.Render(parameters => parameters.Add(p => p.Loading, false));
        Assert.AreEqual("That code has expired.", component.Find("[role=status]").TextContent);

        // Without a message the description is the reason of a code that is only marked invalid, as it was before.
        component.Render(parameters => parameters.Add(p => p.ErrorMessage, (string?)null));
        Assert.AreEqual("We sent it to your phone.", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public async Task BitOtpInputShouldRaiseOnFillAgainForTheSameCodeAfterAnErrorMessage()
    {
        var fills = 0;
        var component = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.OnFill, _ => fills++);
        });

        await component.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });
        await component.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        Assert.AreEqual(1, fills);

        component.Render(parameters => parameters.Add(p => p.ErrorMessage, "Try again in a minute."));

        await component.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        Assert.AreEqual(2, fills, "A code that was refused can be sent again.");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task BitOtpInputShouldRaiseOnFillAgainAfterEveryRejectionWithTheSameMessage(bool isAsync)
    {
        // A page that leaves its message on during the next attempt and refuses that one with the very same message.
        var page = RenderComponent<OtpPage>(parameters => parameters.Add(p => p.IsAsync, isAsync));

        await page.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var typing = page.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
            Assert.HasCount(attempt, page.Instance.Attempts, $"Attempt {attempt} was swallowed.");

            if (isAsync)
            {
                // The same code arriving again while the attempt is out, and the page rendering in between, is no new one.
                page.Render();
                await page.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
                Assert.HasCount(attempt, page.Instance.Attempts, "An attempt still out was sent twice.");

                await page.InvokeAsync(() => page.Instance.Attempts[^1].SetResult("Refused."));
            }

            await typing;
            Assert.AreEqual("Refused.", page.Find(".bit-otp-erm").TextContent.Trim());
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task BitOtpInputShouldNotRaiseOnFillAgainForACodeAcceptedAfterARejection(bool isAsync)
    {
        var page = RenderComponent<OtpPage>(parameters => parameters.Add(p => p.IsAsync, isAsync));

        await page.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });

        foreach (var answer in new[] { "Refused.", null })
        {
            page.Instance.Answer = answer;
            var typing = page.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
            if (isAsync) await page.InvokeAsync(() => page.Instance.Attempts[^1].SetResult(answer));
            await typing;
        }

        Assert.IsEmpty(page.FindAll(".bit-otp-erm"));

        await page.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        Assert.HasCount(2, page.Instance.Attempts);
    }

    // A page answering each attempt, at once or once the test says so.
    private sealed class OtpPage : ComponentBase
    {
        private string? _error;
        private string? _value;

        public string? Answer { get; set; } = "Refused.";

        public List<TaskCompletionSource<string?>> Attempts { get; } = [];

        [Parameter] public bool IsAsync { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitOtpInput>(0);
            builder.AddComponentParameter(1, nameof(BitOtpInput.Length), 2);
            builder.AddComponentParameter(2, nameof(BitOtpInput.Value), _value);
            builder.AddComponentParameter(3, nameof(BitOtpInput.ValueChanged), EventCallback.Factory.Create<string?>(this, v => _value = v));
            builder.AddComponentParameter(4, nameof(BitOtpInput.ErrorMessage), _error);
            builder.AddComponentParameter(5, nameof(BitOtpInput.OnFill), EventCallback.Factory.Create<string?>(this, HandleFill));
            builder.CloseComponent();
        }

        private async Task HandleFill(string? code)
        {
            var attempt = new TaskCompletionSource<string?>();
            Attempts.Add(attempt);
            if (IsAsync is false) attempt.SetResult(Answer);

            _error = await attempt.Task;
        }
    }
}
