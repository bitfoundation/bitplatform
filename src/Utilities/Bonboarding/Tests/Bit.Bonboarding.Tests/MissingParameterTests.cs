using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Bit.Bonboarding.Tests.Infrastructure;

namespace Bit.Bonboarding.Tests;

/// <summary>
/// No parameter is required: a component rendered without the parameter it needs to be useful renders nothing and
/// never throws.
/// </summary>
[TestClass]
public class MissingParameterTests : BunitContext
{
    public MissingParameterTests()
    {
        Services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.None));
        Services.AddBitBonboardingServices();
        Services.AddSingleton<IBonboardingInterop>(new FakeInterop());
        Services.AddBitBonboardingInMemoryStore();
    }

    private IBonboardingService BonboardingService => Services.GetRequiredService<IBonboardingService>();

    [TestMethod]
    public void A_Tour_Without_An_Id_Renders_Nothing_And_Registers_Nothing()
    {
        var cut = Render<BonboardingTour>(parameters => parameters
            .Add(tour => tour.AutoStart, BonboardingAutoStart.Always)
            .AddChildContent<BonboardingStep>(step => step.Add(s => s.Title, "Never shown")));

        cut.MarkupMatches(string.Empty);
        Assert.IsEmpty(BonboardingService.RegisteredTours);
        Assert.IsNull(cut.Instance.Session);
        Assert.IsFalse(cut.Instance.IsRunning);
    }

    [TestMethod]
    public void A_Tour_Given_An_Id_Later_Registers_Then()
    {
        var cut = Render<BonboardingTour>(parameters => parameters
            .AddChildContent<BonboardingStep>(step => step.Add(s => s.Title, "Step")));

        cut.Render(parameters => parameters.Add(tour => tour.Id, "late"));

        Assert.IsNotNull(BonboardingService.GetTour("late"));
    }

    [TestMethod]
    public void A_Checklist_Without_A_Definition_Renders_Nothing()
    {
        var cut = Render<BonboardingChecklist>();

        cut.MarkupMatches(string.Empty);
        Assert.IsNull(cut.Instance.Items);
    }

    [TestMethod]
    public void A_Checklist_Renders_Once_Given_A_Definition_And_Nothing_Again_Once_It_Is_Taken_Away()
    {
        var cut = Render<BonboardingChecklist>();

        cut.Render(parameters => parameters.Add(list => list.Checklist, new BonboardingChecklistDefinition
        {
            Id = "setup",
            Title = "Set up",
            Items = [new BonboardingChecklistItem { Id = "a", Title = "A" }],
        }));
        cut.WaitForAssertion(() => Assert.IsNotNull(cut.Find(".bit-bonboarding-checklist")));

        cut.Render(parameters => parameters.Add(list => list.Checklist, null));
        cut.MarkupMatches(string.Empty);
    }

    [TestMethod]
    public void The_Progress_Without_A_Model_Renders_Nothing()
    {
        var cut = Render<BonboardingProgress>();

        cut.MarkupMatches(string.Empty);
    }

    [TestMethod]
    public void The_Popover_Content_Without_A_Model_Renders_Nothing()
    {
        var cut = Render<BonboardingPopoverContent>();

        cut.MarkupMatches(string.Empty);
    }
}
