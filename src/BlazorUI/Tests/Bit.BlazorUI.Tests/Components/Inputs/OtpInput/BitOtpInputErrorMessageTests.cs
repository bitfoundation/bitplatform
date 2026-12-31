using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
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
}
