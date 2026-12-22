using Bunit;

namespace Bit.Borm.Tests;

/// <summary>
/// No parameter is required: a component left without the form (or the field, or the path) it works on renders
/// nothing, the way an HTML element works with any of its attributes left out - it never throws.
/// </summary>
[TestClass]
public class MissingParameterTests : ComponentTestBase
{
    private static BormState NewState()
        => new(BormBuilder.Create().Text("email", f => f.Label("Email").Required()).Build(), new BormDictionaryDataAccessor());

    [TestMethod]
    public void An_error_summary_without_a_state_renders_nothing()
    {
        var cut = Render<BormErrorSummary>(p => p.Add(x => x.ShowOnlyAfterSubmit, false));

        Assert.AreEqual("", cut.Markup.Trim());
    }

    [TestMethod]
    public void An_autosave_whose_state_is_taken_away_saves_nothing()
    {
        var state = NewState();
        var saved = 0;
        var cut = Render<BormAutosave>(p => p.Add(x => x.State, state)
            .Add(x => x.DelayMilliseconds, 0)
            .Add(x => x.OnSave, (string _) => saved++));

        cut.Render(p => p.Add(x => x.State, null));
        state.SetValue("email", "a@b.c");

        Assert.AreEqual("", cut.Markup.Trim());
        Assert.AreEqual(0, saved);
    }

    [TestMethod]
    public void An_unsaved_changes_guard_without_a_state_renders_and_guards_nothing()
    {
        var cut = Render<BormUnsavedChangesGuard>();

        Assert.AreEqual("", cut.Markup.Trim());
    }

    [TestMethod]
    public void A_field_without_a_state_or_a_name_renders_nothing()
    {
        Assert.AreEqual("", Render<BormField>().Markup.Trim());
        Assert.AreEqual("", Render<BormField>(p => p.Add(x => x.Name, "email")).Markup.Trim());
        Assert.AreEqual("", Render<BormField>(p => p.Add(x => x.State, NewState())).Markup.Trim());
        // A missing name is not the unknown path ThrowIfMissing is for.
        Assert.AreEqual("", Render<BormField>(p => p.Add(x => x.State, NewState()).Add(x => x.ThrowIfMissing, true)).Markup.Trim());
    }

    [TestMethod]
    public void A_field_whose_state_is_taken_away_renders_nothing()
    {
        var cut = Render<BormField>(p => p.Add(x => x.State, NewState()).Add(x => x.Name, "email"));
        Assert.IsNotEmpty(cut.FindAll("#borm_email"));

        cut.Render(p => p.Add(x => x.State, null));

        Assert.AreEqual("", cut.Markup.Trim());
    }

    [TestMethod]
    public void A_field_list_without_a_state_renders_nothing()
    {
        var state = NewState();
        var cut = Render<BormFieldList>(p => p.Add(x => x.Items, [(state.FindField("email")!, "email")]));

        Assert.AreEqual("", cut.Markup.Trim());
    }

    [TestMethod]
    public void A_field_view_without_a_state_a_field_or_a_path_renders_nothing()
    {
        var state = NewState();
        var field = state.FindField("email")!;

        Assert.AreEqual("", Render<BormFieldView>().Markup.Trim());
        Assert.AreEqual("", Render<BormFieldView>(p => p.Add(x => x.Field, field).Add(x => x.Path, "email")).Markup.Trim());
        Assert.AreEqual("", Render<BormFieldView>(p => p.Add(x => x.State, state).Add(x => x.Path, "email")).Markup.Trim());
        Assert.AreEqual("", Render<BormFieldView>(p => p.Add(x => x.State, state).Add(x => x.Field, field)).Markup.Trim());
    }

    [TestMethod]
    public void A_field_view_given_its_state_field_and_path_late_shows_the_field()
    {
        var state = NewState();
        var field = state.FindField("email")!;
        var cut = Render<BormFieldView>();
        Assert.AreEqual("", cut.Markup.Trim());

        // The way a page hands them over once an await has built them: the view has already rendered once, empty.
        cut.Render(p => p.Add(x => x.State, state).Add(x => x.Field, field).Add(x => x.Path, "email"));
        Assert.IsNotEmpty(cut.FindAll("#borm_email"));

        cut.Render(p => p.Add(x => x.State, null));
        Assert.AreEqual("", cut.Markup.Trim());

        cut.Render(p => p.Add(x => x.State, state));
        Assert.IsNotEmpty(cut.FindAll("#borm_email"));
    }

    [TestMethod]
    public void A_built_in_control_whose_context_is_taken_away_renders_nothing()
    {
        var state = NewState();
        var context = new BormFieldContext(state, state.FindField("email")!, "email");
        var cut = Render<BormTextInput>(p => p.Add(x => x.Context, context));
        Assert.IsNotEmpty(cut.FindAll("#borm_email"));

        cut.Render(p => p.Add(x => x.Context, null!));
        Assert.AreEqual("", cut.Markup.Trim());

        cut.Render(p => p.Add(x => x.Context, context));
        Assert.IsNotEmpty(cut.FindAll("#borm_email"));
    }

    [TestMethod]
    public void A_control_whose_context_is_taken_away_writes_what_was_typed_and_renders_nothing_afterwards()
    {
        var state = new BormState(BormBuilder.Create()
            .Text("email", f => f.Label("Email").UpdateOnInput(debounceMilliseconds: 10_000))
            .Build(), new BormDictionaryDataAccessor());
        var context = new BormFieldContext(state, state.FindField("email")!, "email");
        var cut = Render<BormTextInput>(p => p.Add(x => x.Context, context));
        cut.Find("#borm_email").Input("a@b.c");

        cut.Render(p => p.Add(x => x.Context, null!));
        // A render asked for after the context went - the form releasing a held render, say - finds nothing to read.
        cut.Render();

        Assert.AreEqual("", cut.Markup.Trim());
        Assert.AreEqual("a@b.c", state.GetValue("email"));
    }

    [TestMethod]
    public void An_array_field_view_without_a_state_a_field_or_a_path_renders_nothing()
    {
        var state = new BormState(BormBuilder.Create().Array("Items", item => item.Text("Product")).Build(), new BormDictionaryDataAccessor());
        var field = state.FindField("Items")!;

        Assert.AreEqual("", Render<BormArrayFieldView>().Markup.Trim());
        Assert.AreEqual("", Render<BormArrayFieldView>(p => p.Add(x => x.Field, field).Add(x => x.Path, "Items")).Markup.Trim());
        Assert.AreEqual("", Render<BormArrayFieldView>(p => p.Add(x => x.State, state).Add(x => x.Path, "Items")).Markup.Trim());
        Assert.AreEqual("", Render<BormArrayFieldView>(p => p.Add(x => x.State, state).Add(x => x.Field, field)).Markup.Trim());
    }

    [TestMethod]
    public void A_review_without_a_state_renders_nothing()
    {
        var cut = Render<BormReview>();

        Assert.AreEqual("", cut.Markup.Trim());
    }

    [TestMethod]
    public void A_built_in_control_without_a_context_renders_nothing()
    {
        var controls = typeof(BormInputBase).Assembly.GetTypes()
            .Where(t => t.IsPublic && !t.IsAbstract && t.IsSubclassOf(typeof(BormInputBase)))
            .ToList();
        Assert.IsNotEmpty(controls);

        foreach (var control in controls)
        {
            var cut = Render(builder =>
            {
                builder.OpenComponent(0, control);
                builder.CloseComponent();
            });

            Assert.AreEqual("", cut.Markup.Trim(), control.Name);
        }
    }

    [TestMethod]
    public void A_steps_view_without_a_state_renders_nothing()
    {
        foreach (var layout in Enum.GetValues<BormStepLayout>())
            Assert.AreEqual("", Render<BormStepsView>(p => p.Add(x => x.Layout, layout)).Markup.Trim(), layout.ToString());
    }
}
