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
    public void A_Tour_Given_An_Id_Later_Starts_By_Itself_Then()
    {
        var cut = Render<BonboardingTour>(parameters => parameters
            .Add(tour => tour.AutoStart, BonboardingAutoStart.Once)
            .AddChildContent<BonboardingStep>(step => step.Add(s => s.Id, "s1").Add(s => s.Title, "Step")));

        Assert.IsNull(BonboardingService.Active);

        cut.Render(parameters => parameters.Add(tour => tour.Id, "late"));

        cut.WaitForAssertion(() => Assert.AreEqual("late", BonboardingService.Active?.Tour.Id));
    }

    [TestMethod]
    public void A_Tour_Whose_Id_Is_Cleared_Is_Unregistered()
    {
        var cut = Render<BonboardingTour>(parameters => parameters
            .Add(tour => tour.Id, "welcome")
            .AddChildContent<BonboardingStep>(step => step.Add(s => s.Id, "s1").Add(s => s.Title, "Step")));

        Assert.IsNotNull(BonboardingService.GetTour("welcome"));

        cut.Render(parameters => parameters.Add(tour => tour.Id, null));

        cut.MarkupMatches(string.Empty);
        Assert.IsNull(BonboardingService.GetTour("welcome"));
        Assert.IsEmpty(BonboardingService.RegisteredTours);
    }

    [TestMethod]
    public async Task A_Tour_Whose_Id_Changes_Moves_Its_Registration_And_Leaves_With_The_Page()
    {
        var cut = Render<BonboardingTour>(parameters => parameters
            .Add(tour => tour.Id, "first")
            .AddChildContent<BonboardingStep>(step => step.Add(s => s.Id, "s1").Add(s => s.Title, "Step")));

        var first = BonboardingService.GetTour("first");

        cut.Render(parameters => parameters.Add(tour => tour.Id, "second"));

        Assert.IsNull(BonboardingService.GetTour("first"));
        Assert.AreEqual("first", first!.Id, "the definition registered under the old id is not rewritten");
        var second = BonboardingService.GetTour("second");
        Assert.IsNotNull(second);
        Assert.HasCount(1, second.Steps);

        await DisposeComponentsAsync();

        Assert.IsEmpty(BonboardingService.RegisteredTours);
    }

    [TestMethod]
    public async Task A_Running_Tour_Whose_Id_Is_Cleared_Ends_Its_Session()
    {
        var cut = Render<BonboardingTour>(parameters => parameters
            .Add(tour => tour.Id, "welcome")
            .AddChildContent<BonboardingStep>(step => step.Add(s => s.Id, "s1").Add(s => s.Title, "Step")));

        var session = await cut.InvokeAsync(() => cut.Instance.StartAsync());
        Assert.AreEqual(BonboardingTourStatus.Running, session.Status);

        cut.Render(parameters => parameters.Add(tour => tour.Id, null));

        cut.WaitForAssertion(() => Assert.AreEqual(BonboardingTourStatus.Cancelled, session.Status));
        Assert.AreEqual("welcome", session.Tour.Id);
        Assert.IsNull(BonboardingService.GetTour("welcome"));
        Assert.IsNull(BonboardingService.Active);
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
