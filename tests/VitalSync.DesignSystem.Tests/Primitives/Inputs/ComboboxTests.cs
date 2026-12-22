using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using VitalSync.DesignSystem.Accessibility;
using VitalSync.DesignSystem.Primitives.Inputs;

namespace VitalSync.DesignSystem.Tests.Primitives.Inputs;

public sealed class ComboboxTests : BunitContext
{
    private const string ModulePath = "./_content/VitalSync.DesignSystem/Primitives/Inputs/Combobox.razor.js";

    private static readonly (string Id, string[] SearchTerms)[] Zones =
    [
        ("Asia/Kolkata", ["Asia/Calcutta"]),
        ("Europe/Berlin", []),
        ("Europe/Zurich", ["Zürich"]),
        ("America/New_York", ["US/Eastern"]),
    ];

    private readonly BunitJSModuleInterop _module;

    public ComboboxTests()
    {
        Services.AddScoped<LiveAnnouncer>();
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        _module = JSInterop.SetupModule(ModulePath);
        _module.SetupVoid("attach", _ => true).SetVoidResult();
        _module.SetupVoid("detach", _ => true).SetVoidResult();
    }

    private sealed class TestModel
    {
        public string? TimeZone { get; set; }
    }

    private LiveAnnouncer Announcer => Services.GetRequiredService<LiveAnnouncer>();

    private void AddParameters(
        ComponentParameterCollectionBuilder<Combobox<string?>> parameters,
        TestModel model,
        string label = "Zeitzone")
    {
        Expression<Func<string?>> valueExpression = () => model.TimeZone;

        parameters
            .Add(p => p.Label, label)
            .Add(p => p.Value, model.TimeZone)
            .Add(p => p.ValueExpression, valueExpression)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<string?>(this, value => model.TimeZone = value));

        foreach (var (id, searchTerms) in Zones)
        {
            parameters.AddChildContent<ComboboxOption<string?>>(option => option
                .Add(p => p.Value, id)
                .Add(p => p.Label, id)
                .Add(p => p.SearchTerms, searchTerms));
        }
    }

    private IRenderedComponent<Combobox<string?>> RenderCombobox(
        EditContext editContext,
        TestModel model,
        Action<ComponentParameterCollectionBuilder<Combobox<string?>>>? configure = null) =>
        Render<Combobox<string?>>(parameters =>
        {
            parameters.AddCascadingValue(editContext);
            AddParameters(parameters, model);
            configure?.Invoke(parameters);
        });

    private (IRenderedComponent<Combobox<string?>> Cut, TestModel Model, EditContext EditContext) RenderDefault(string? value = null)
    {
        var model = new TestModel { TimeZone = value };
        var editContext = new EditContext(model);
        return (RenderCombobox(editContext, model), model, editContext);
    }

    private static void Press(IRenderedComponent<Combobox<string?>> cut, string key, bool alt = false) =>
        cut.Find("input").KeyDown(new KeyboardEventArgs { Key = key, AltKey = alt });

    private static List<string> OptionTexts(IRenderedComponent<Combobox<string?>> cut) =>
        [.. cut.FindAll("[role=option]").Select(option => option.TextContent.Trim())];

    private static string? ActiveText(IRenderedComponent<Combobox<string?>> cut)
    {
        var id = cut.Find("input").GetAttribute("aria-activedescendant");
        return id is null ? null : cut.Find($"#{id}").TextContent.Trim();
    }

    private string Text(LiveAnnouncement announcement) =>
        string.Concat(Render(announcement.Content).Nodes.Select(node => node.TextContent));

    [Fact]
    public void Renders_a_collapsed_combobox_labelled_by_its_label()
    {
        var (cut, _, _) = RenderDefault();

        var input = cut.Find("input");
        Assert.Equal("combobox", input.GetAttribute("role"));
        Assert.Equal("list", input.GetAttribute("aria-autocomplete"));
        Assert.Equal("off", input.GetAttribute("autocomplete"));
        Assert.Equal("false", input.GetAttribute("aria-expanded"));
        Assert.False(input.HasAttribute("aria-controls"));
        Assert.False(input.HasAttribute("aria-activedescendant"));
        Assert.Equal(input.Id, cut.Find("label").GetAttribute("for"));
        Assert.Equal("true", cut.Find(".vs-combobox__icon").GetAttribute("aria-hidden"));
        Assert.Empty(cut.FindAll("[role=listbox]"));
    }

    [Fact]
    public void Shows_the_label_of_the_bound_value()
    {
        var (cut, _, _) = RenderDefault("Europe/Zurich");

        Assert.Equal("Europe/Zurich", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Throws_when_Label_is_missing()
    {
        var model = new TestModel();
        var editContext = new EditContext(model);

        Assert.Throws<InvalidOperationException>(() =>
            Render<Combobox<string?>>(parameters =>
            {
                parameters.AddCascadingValue(editContext);
                AddParameters(parameters, model, label: "");
            }));
    }

    [Fact]
    public void Throws_when_an_option_has_no_Label_no_Value_or_a_duplicate_Label()
    {
        var model = new TestModel();
        var editContext = new EditContext(model);

        Assert.Throws<InvalidOperationException>(() =>
            RenderCombobox(editContext, model, parameters => parameters
                .AddChildContent<ComboboxOption<string?>>(option => option.Add(p => p.Value, "UTC"))));
        Assert.Throws<InvalidOperationException>(() =>
            RenderCombobox(editContext, model, parameters => parameters
                .AddChildContent<ComboboxOption<string?>>(option => option.Add(p => p.Label, "Leer"))));
        Assert.Throws<InvalidOperationException>(() =>
            RenderCombobox(editContext, model, parameters => parameters
                .AddChildContent<ComboboxOption<string?>>(option => option
                    .Add(p => p.Value, "other")
                    .Add(p => p.Label, "europe/zurich"))));
    }

    [Fact]
    public void Throws_when_an_option_is_used_outside_a_combobox()
    {
        Assert.Throws<InvalidOperationException>(() =>
            Render<ComboboxOption<string>>(parameters => parameters
                .Add(p => p.Value, "UTC")
                .Add(p => p.Label, "UTC")));
    }

    [Fact]
    public void A_click_opens_the_whole_list_with_the_chosen_option_active_and_marked()
    {
        var (cut, _, _) = RenderDefault("Europe/Zurich");

        cut.Find("input").Click();

        var input = cut.Find("input");
        var listbox = cut.Find("[role=listbox]");
        Assert.Equal("true", input.GetAttribute("aria-expanded"));
        Assert.Equal(listbox.Id, input.GetAttribute("aria-controls"));
        Assert.Equal(cut.Find("label").Id, listbox.GetAttribute("aria-labelledby"));
        Assert.Equal(Zones.Select(zone => zone.Id), OptionTexts(cut));
        Assert.Equal("Europe/Zurich", ActiveText(cut));
        var selected = Assert.Single(cut.FindAll("[role=option][aria-selected=true]"));
        Assert.Equal("Europe/Zurich", selected.TextContent.Trim());
        var check = Assert.Single(cut.FindAll(".vs-combobox__check svg"));
        Assert.Equal("Europe/Zurich", check.Closest("[role=option]")!.TextContent.Trim());
    }

    [Theory]
    [InlineData("berlin", "Europe/Berlin")]
    [InlineData("  ZURICH ", "Europe/Zurich")]
    [InlineData("zürich", "Europe/Zurich")]
    [InlineData("calcutta", "Asia/Kolkata")]
    [InlineData("new york", "America/New_York")]
    [InlineData("europe zurich", "Europe/Zurich")]
    public void Typing_filters_by_label_and_search_terms_ignoring_case_accents_and_separators(string query, string expected)
    {
        var (cut, _, _) = RenderDefault();

        cut.Find("input").Input(query);

        Assert.Equal([expected], OptionTexts(cut));
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-expanded"));
        Assert.False(cut.Find("input").HasAttribute("aria-activedescendant"));
        Assert.Equal(query, cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Shows_a_note_but_no_listbox_when_nothing_matches()
    {
        var (cut, _, _) = RenderDefault();

        cut.Find("input").Input("Mars");

        Assert.Empty(cut.FindAll("[role=listbox]"));
        Assert.Equal("false", cut.Find("input").GetAttribute("aria-expanded"));
        Assert.Equal("Keine Option gefunden", cut.Find(".vs-combobox__empty").TextContent);
    }

    [Fact]
    public void Announces_the_number_of_matches_after_typing()
    {
        var (cut, _, _) = RenderDefault();
        cut.Instance.AnnouncementDelay = TimeSpan.Zero;

        cut.Find("input").Input("europe");

        cut.WaitForAssertion(() => Assert.Equal(["2 Optionen gefunden"], Announcer.Announcements.Select(Text)));
    }

    [Fact]
    public void Announces_with_the_given_wording()
    {
        var model = new TestModel();
        var cut = RenderCombobox(new EditContext(model), model, parameters => parameters
            .Add(p => p.MatchCountText, count => $"{count} Zeitzonen gefunden"));
        cut.Instance.AnnouncementDelay = TimeSpan.Zero;

        cut.Find("input").Input("o");

        cut.WaitForAssertion(() => Assert.Equal(["4 Zeitzonen gefunden"], Announcer.Announcements.Select(Text)));
    }

    [Fact]
    public void Drops_a_pending_announcement_when_an_option_is_chosen()
    {
        var (cut, _, _) = RenderDefault();
        cut.Instance.AnnouncementDelay = TimeSpan.FromMilliseconds(50);

        cut.Find("input").Input("berlin");
        Press(cut, "ArrowDown");
        Press(cut, "Enter");

        Thread.Sleep(200);
        Assert.Empty(Announcer.Announcements);
    }

    [Fact]
    public void Arrow_keys_open_the_list_and_move_through_it_wrapping_around()
    {
        var (cut, _, _) = RenderDefault();

        Press(cut, "ArrowDown");
        Assert.Equal("Asia/Kolkata", ActiveText(cut));

        Press(cut, "ArrowUp");
        Assert.Equal("America/New_York", ActiveText(cut));

        Press(cut, "ArrowDown");
        Assert.Equal("Asia/Kolkata", ActiveText(cut));

        Press(cut, "ArrowDown");
        Assert.Equal("Europe/Berlin", ActiveText(cut));
    }

    [Fact]
    public void ArrowUp_opens_on_the_last_option_and_Alt_ArrowDown_opens_without_an_active_option()
    {
        var (cut, _, _) = RenderDefault();

        Press(cut, "ArrowUp");
        Assert.Equal("America/New_York", ActiveText(cut));

        Press(cut, "ArrowUp", alt: true);
        Assert.Equal("false", cut.Find("input").GetAttribute("aria-expanded"));

        Press(cut, "ArrowDown", alt: true);
        Assert.Equal("true", cut.Find("input").GetAttribute("aria-expanded"));
        Assert.Null(ActiveText(cut));
    }

    [Fact]
    public void Enter_chooses_the_active_option_and_closes_the_list()
    {
        var (cut, model, _) = RenderDefault();

        cut.Find("input").Input("eu");
        Press(cut, "ArrowDown");
        Press(cut, "ArrowDown");
        Press(cut, "Enter");

        Assert.Equal("Europe/Zurich", model.TimeZone);
        Assert.Equal("Europe/Zurich", cut.Find("input").GetAttribute("value"));
        Assert.Equal("false", cut.Find("input").GetAttribute("aria-expanded"));
        Assert.Empty(cut.FindAll(".vs-combobox__popup"));
    }

    [Fact]
    public void A_click_on_an_option_chooses_it()
    {
        var (cut, model, _) = RenderDefault();

        cut.Find("input").Click();
        cut.FindAll("[role=option]")[1].Click();

        Assert.Equal("Europe/Berlin", model.TimeZone);
    }

    [Fact]
    public void Tab_chooses_the_active_option()
    {
        var (cut, model, _) = RenderDefault();

        cut.Find("input").Input("york");
        Press(cut, "ArrowDown");
        Press(cut, "Tab");

        Assert.Equal("America/New_York", model.TimeZone);
    }

    [Fact]
    public void Escape_closes_the_list_and_restores_the_text_of_the_bound_value()
    {
        var (cut, model, _) = RenderDefault("Europe/Berlin");

        cut.Find("input").Input("zur");
        Press(cut, "Escape");

        Assert.Equal("Europe/Berlin", model.TimeZone);
        Assert.Equal("Europe/Berlin", cut.Find("input").GetAttribute("value"));
        Assert.Empty(cut.FindAll(".vs-combobox__popup"));
    }

    [Fact]
    public void Leaving_with_an_exact_label_chooses_that_option()
    {
        var (cut, model, editContext) = RenderDefault();

        cut.Find("input").Input(" europe/berlin ");
        cut.Find("input").Blur();

        Assert.Equal("Europe/Berlin", model.TimeZone);
        Assert.Empty(editContext.GetValidationMessages());
        Assert.Empty(cut.FindAll(".vs-combobox__popup"));
    }

    [Fact]
    public void Leaving_with_unknown_text_reports_an_error_and_keeps_the_bound_value()
    {
        var (cut, model, editContext) = RenderDefault("Europe/Berlin");

        cut.Find("input").Input("Mars");
        cut.Find("input").Blur();

        Assert.Equal("Europe/Berlin", model.TimeZone);
        Assert.Equal("Bitte wähle bei Zeitzone eine Option aus der Liste.", Assert.Single(editContext.GetValidationMessages()));
        var input = cut.Find("input");
        Assert.Equal("Mars", input.GetAttribute("value"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal(cut.Find(".vs-combobox__error").Id, input.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void A_value_set_from_outside_replaces_unknown_text_and_its_error()
    {
        var (cut, model, editContext) = RenderDefault("Europe/Berlin");
        cut.Find("input").Input("Mars");
        cut.Find("input").Blur();

        model.TimeZone = "Asia/Kolkata";
        cut.Render(parameters => parameters.Add(p => p.Value, model.TimeZone));

        Assert.Equal("Asia/Kolkata", cut.Find("input").GetAttribute("value"));
        Assert.Empty(editContext.GetValidationMessages());
        Assert.Equal("false", cut.Find("input").GetAttribute("aria-invalid"));
    }

    [Fact]
    public void Leaving_with_an_empty_field_clears_the_value()
    {
        var (cut, model, editContext) = RenderDefault("Europe/Berlin");

        cut.Find("input").Input("");
        cut.Find("input").Blur();

        Assert.Null(model.TimeZone);
        Assert.Empty(editContext.GetValidationMessages());
    }

    [Fact]
    public void Does_not_open_when_Disabled()
    {
        var model = new TestModel();
        var cut = RenderCombobox(new EditContext(model), model, parameters => parameters.Add(p => p.Disabled, true));

        Assert.True(cut.Find("input").HasAttribute("disabled"));
        Press(cut, "ArrowDown");

        Assert.Empty(cut.FindAll(".vs-combobox__popup"));
    }

    [Fact]
    public void Describes_the_combobox_with_its_helper_text_and_marks_it_required()
    {
        var model = new TestModel();
        var cut = RenderCombobox(new EditContext(model), model, parameters => parameters
            .Add(p => p.HelperText, "Tippe einen Ort.")
            .Add(p => p.Required, true));

        var input = cut.Find("input");
        Assert.Equal(cut.Find(".vs-combobox__helper").Id, input.GetAttribute("aria-describedby"));
        Assert.True(input.HasAttribute("required"));
        Assert.Equal("false", input.GetAttribute("aria-invalid"));
        Assert.Equal("true", cut.Find("label .vs-combobox__required-marker").GetAttribute("aria-hidden"));
    }

    [Fact]
    public void Keeps_the_label_association_when_an_id_is_passed_as_an_attribute()
    {
        var model = new TestModel();
        var cut = RenderCombobox(new EditContext(model), model, parameters => parameters.AddUnmatched("id", "custom-id"));

        Assert.Equal(cut.Find("label").GetAttribute("for"), cut.Find("input").Id);
    }

    [Fact]
    public async Task Attaches_its_script_to_the_input_and_detaches_it_when_disposed()
    {
        var (cut, _, _) = RenderDefault();
        var element = cut.Instance.Element!.Value;

        cut.WaitForAssertion(() => Assert.Single(_module.Invocations["attach"]));
        Assert.Equal(element.Id, ((ElementReference)_module.Invocations["attach"][0].Arguments[0]!).Id);

        await DisposeComponentsAsync();

        cut.WaitForAssertion(() => Assert.Single(_module.Invocations["detach"]));
    }

    [Fact]
    public void Moves_focus_to_the_combobox_on_an_invalid_submit_inside_a_Form()
    {
        JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true);
        var model = new TestModel();
        var editContext = new EditContext(model);
        editContext.OnValidationRequested += (_, _) =>
        {
            var messages = new ValidationMessageStore(editContext);
            messages.Add(FieldIdentifier.Create(() => model.TimeZone), "Bitte wähle eine Zeitzone.");
        };

        var cut = Render<Form>(parameters => parameters
            .Add(p => p.EditContext, editContext)
            .AddChildContent<Combobox<string?>>(combobox => AddParameters(combobox, model)));

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            var call = Assert.Single(JSInterop.Invocations["Blazor._internal.domWrapper.focus"]);
            Assert.Equal(
                cut.FindComponent<Combobox<string?>>().Instance.Element!.Value.Id,
                ((ElementReference)call.Arguments[0]!).Id);
        });
    }
}
