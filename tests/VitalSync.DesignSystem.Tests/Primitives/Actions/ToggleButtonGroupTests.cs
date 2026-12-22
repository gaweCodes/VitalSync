using Bunit;
using Microsoft.AspNetCore.Components;
using VitalSync.DesignSystem.Primitives.Actions;

namespace VitalSync.DesignSystem.Tests.Primitives.Actions;

public sealed class ToggleButtonGroupTests : BunitContext
{
    private int _value = 30;
    private int _changes;

    private IRenderedComponent<ToggleButtonGroup<int>> RenderGroup(
        Action<ComponentParameterCollectionBuilder<ToggleButtonGroup<int>>>? configure = null) =>
        Render<ToggleButtonGroup<int>>(parameters =>
        {
            parameters
                .Add(p => p.Label, "Zeitraum")
                .Add(p => p.Value, _value)
                .Add(p => p.ValueChanged, EventCallback.Factory.Create<int>(this, value =>
                {
                    _value = value;
                    _changes++;
                }))
                .AddChildContent<ToggleButton<int>>(button => button
                    .Add(p => p.Value, 30)
                    .Add(p => p.Label, "30 Tage"))
                .AddChildContent<ToggleButton<int>>(button => button
                    .Add(p => p.Value, 90)
                    .Add(p => p.Label, "90 Tage"));

            configure?.Invoke(parameters);
        });

    [Fact]
    public void Renders_a_group_labelled_by_its_visible_label()
    {
        var cut = RenderGroup();

        var group = cut.Find(".vs-toggle-button-group");
        Assert.Equal("group", group.GetAttribute("role"));
        var label = cut.Find(".vs-toggle-button-group__label");
        Assert.Equal(label.GetAttribute("id"), group.GetAttribute("aria-labelledby"));
        Assert.Equal("Zeitraum", label.TextContent);
    }

    [Fact]
    public void Renders_native_buttons_that_never_submit_a_form()
    {
        var cut = RenderGroup();

        Assert.All(cut.FindAll("button"), button => Assert.Equal("button", button.GetAttribute("type")));
    }

    [Fact]
    public void Marks_only_the_button_of_the_current_value_as_pressed()
    {
        var cut = RenderGroup();

        var buttons = cut.FindAll("button");
        Assert.Equal("true", buttons[0].GetAttribute("aria-pressed"));
        Assert.Equal("false", buttons[1].GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Clicking_another_button_reports_its_value_and_presses_it()
    {
        var cut = RenderGroup();

        cut.FindAll("button")[1].Click();

        Assert.Equal(90, _value);
        var buttons = cut.FindAll("button");
        Assert.Equal("false", buttons[0].GetAttribute("aria-pressed"));
        Assert.Equal("true", buttons[1].GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Clicking_the_pressed_button_keeps_it_pressed_without_reporting_a_change()
    {
        var cut = RenderGroup();

        cut.FindAll("button")[0].Click();

        Assert.Equal(0, _changes);
        Assert.Equal("true", cut.FindAll("button")[0].GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Names_each_button_by_its_label_and_hides_the_check_mark()
    {
        var cut = RenderGroup();

        var button = cut.FindAll("button")[0];
        Assert.Equal("30 Tage", button.QuerySelector(".vs-toggle-button__text")!.TextContent);
        Assert.Equal("true", button.QuerySelector(".vs-toggle-button__mark")!.GetAttribute("aria-hidden"));
    }

    [Fact]
    public void Passes_additional_attributes_to_the_group()
    {
        var cut = RenderGroup(parameters => parameters.AddUnmatched("data-test", "range"));

        Assert.Equal("range", cut.Find(".vs-toggle-button-group").GetAttribute("data-test"));
    }

    [Fact]
    public void Throws_when_Label_is_missing()
    {
        Assert.Throws<InvalidOperationException>(() => Render<ToggleButtonGroup<int>>(parameters => parameters
            .Add(p => p.Value, 30)
            .AddChildContent<ToggleButton<int>>(button => button
                .Add(p => p.Value, 30)
                .Add(p => p.Label, "30 Tage"))));
    }

    [Fact]
    public void Throws_when_a_button_has_no_Label()
    {
        Assert.Throws<InvalidOperationException>(() =>
            RenderGroup(parameters => parameters
                .AddChildContent<ToggleButton<int>>(button => button.Add(p => p.Value, 365))));
    }

    [Fact]
    public void Throws_when_a_button_is_used_outside_a_group()
    {
        Assert.Throws<InvalidOperationException>(() =>
            Render<ToggleButton<int>>(parameters => parameters
                .Add(p => p.Value, 30)
                .Add(p => p.Label, "30 Tage")));
    }
}