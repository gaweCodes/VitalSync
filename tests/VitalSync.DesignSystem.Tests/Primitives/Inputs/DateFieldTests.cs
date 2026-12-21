using System.Globalization;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using VitalSync.DesignSystem.Accessibility;
using VitalSync.DesignSystem.Primitives.Inputs;

namespace VitalSync.DesignSystem.Tests.Primitives.Inputs;

public sealed class DateFieldTests : BunitContext
{
    private const string Incomplete = "Bitte gib bei Geburtsdatum Tag, Monat und Jahr an.";
    private const string Invalid = "Bitte gib bei Geburtsdatum ein gültiges Datum ein.";

    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;

    private sealed class TestModel
    {
        public DateOnly? DateOfBirth { get; set; }
    }

    public DateFieldTests()
    {
        Services.AddScoped<LiveAnnouncer>();
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-CH");
    }

    protected override void Dispose(bool disposing)
    {
        CultureInfo.CurrentCulture = _culture;
        base.Dispose(disposing);
    }

    private IRenderedComponent<DateField> RenderField(
        EditContext editContext,
        TestModel model,
        Action<ComponentParameterCollectionBuilder<DateField>>? configure = null,
        string label = "Geburtsdatum") =>
        Render<DateField>(parameters =>
        {
            Expression<Func<DateOnly?>> valueExpression = () => model.DateOfBirth;
            parameters
                .AddCascadingValue(editContext)
                .Add(p => p.Label, label)
                .Add(p => p.Value, model.DateOfBirth)
                .Add(p => p.ValueExpression, valueExpression)
                .Add(p => p.ValueChanged, EventCallback.Factory.Create<DateOnly?>(this, value => model.DateOfBirth = value));
            configure?.Invoke(parameters);
        });

    private static void Enter(IRenderedComponent<DateField> cut, string day, string month, string year)
    {
        cut.Find("input[id$='-day']").Change(day);
        cut.Find("input[id$='-month']").Change(month);
        cut.Find("input[id$='-year']").Change(year);
    }

    private static string? ShownError(IRenderedComponent<DateField> cut) =>
        cut.FindAll(".vs-date-field__error").SingleOrDefault()?.TextContent.Trim();

    [Fact]
    public void Renders_a_fieldset_named_by_its_legend_with_three_labelled_numeric_fields()
    {
        var model = new TestModel();

        var cut = RenderField(new EditContext(model), model);

        Assert.Equal("Geburtsdatum", cut.Find("fieldset > legend").TextContent.Trim());
        var inputs = cut.FindAll("input");
        Assert.Equal(3, inputs.Count);
        Assert.All(inputs, input => Assert.Equal("numeric", input.GetAttribute("inputmode")));
        Assert.Equal(
            ["Tag", "Monat", "Jahr"],
            inputs.Select(input => cut.Find($"label[for='{input.Id}']").TextContent.Trim()));
    }

    [Fact]
    public void Orders_the_fields_like_the_short_date_of_the_current_culture()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        var model = new TestModel();

        var cut = RenderField(new EditContext(model), model);

        Assert.Equal(["Monat", "Tag", "Jahr"], cut.FindAll("label").Select(label => label.TextContent.Trim()));
    }

    [Fact]
    public void Shows_the_bound_date_in_its_parts()
    {
        var model = new TestModel { DateOfBirth = new DateOnly(1985, 12, 4) };

        var cut = RenderField(new EditContext(model), model);

        Assert.Equal(["4", "12", "1985"], cut.FindAll("input").Select(input => input.GetAttribute("value")));
    }

    [Fact]
    public void A_complete_date_becomes_the_value()
    {
        var model = new TestModel();
        var cut = RenderField(new EditContext(model), model);

        Enter(cut, "24", "12", "1985");

        Assert.Equal(new DateOnly(1985, 12, 24), model.DateOfBirth);
        Assert.Null(ShownError(cut));
    }

    [Fact]
    public void Emptying_every_part_clears_the_value_without_an_error()
    {
        var model = new TestModel { DateOfBirth = new DateOnly(1985, 12, 24) };
        var cut = RenderField(new EditContext(model), model);

        Enter(cut, "", "", "");

        Assert.Null(model.DateOfBirth);
        Assert.Null(ShownError(cut));
    }

    [Fact]
    public void A_missing_part_is_reported_only_once_the_last_field_is_left()
    {
        var model = new TestModel();
        var editContext = new EditContext(model);
        var cut = RenderField(editContext, model);

        cut.Find("input[id$='-day']").Change("24");

        Assert.Null(ShownError(cut));
        Assert.Equal([Incomplete], editContext.GetValidationMessages());

        cut.Find("input[id$='-year']").Blur();

        Assert.Equal(Incomplete, ShownError(cut));
        Assert.All(cut.FindAll("input"), input => Assert.Equal("true", input.GetAttribute("aria-invalid")));
        Assert.EndsWith("-error", cut.Find("fieldset").GetAttribute("aria-describedby"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_part_is_reported_when_the_form_is_validated()
    {
        var model = new TestModel();
        var editContext = new EditContext(model);
        var cut = RenderField(editContext, model);
        cut.Find("input[id$='-month']").Change("12");

        cut.InvokeAsync(editContext.Validate);
        cut.Render();

        Assert.Equal(Incomplete, ShownError(cut));
    }

    [Theory]
    [InlineData("31", "2", "2024")]
    [InlineData("1", "13", "2024")]
    [InlineData("1", "1", "85")]
    [InlineData("x", "1", "1985")]
    public void An_impossible_date_is_reported_at_once_and_sets_no_value(string day, string month, string year)
    {
        var model = new TestModel();
        var cut = RenderField(new EditContext(model), model);

        Enter(cut, day, month, year);

        Assert.Equal(Invalid, ShownError(cut));
        Assert.Null(model.DateOfBirth);
    }

    [Fact]
    public void A_birthday_lets_the_browser_fill_in_its_parts()
    {
        var model = new TestModel();

        var cut = RenderField(new EditContext(model), model, parameters => parameters.Add(p => p.Birthday, true));

        Assert.Equal(
            ["bday-day", "bday-month", "bday-year"],
            cut.FindAll("input").Select(input => input.GetAttribute("autocomplete")));
    }

    [Fact]
    public void A_required_date_marks_every_part_as_required()
    {
        var model = new TestModel();

        var cut = RenderField(new EditContext(model), model, parameters => parameters.Add(p => p.Required, true));

        Assert.All(cut.FindAll("input"), input => Assert.True(input.HasAttribute("required")));
        Assert.Equal("true", cut.Find(".vs-date-field__required-marker").GetAttribute("aria-hidden"));
    }

    [Fact]
    public void Throws_when_Label_is_missing()
    {
        var model = new TestModel();

        Assert.Throws<InvalidOperationException>(() =>
            RenderField(new EditContext(model), model, label: ""));
    }
}
