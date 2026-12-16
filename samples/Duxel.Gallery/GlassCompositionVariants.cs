using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal static partial class GlassExamples
{
    private static GlassDemo ContentButton() => Demo("Custom content", () =>
    {
        int items = 0;
        var content = Dux.Row(new(Spacing: 14, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            GlassText.Strong(GalleryText.Get("Add item")), GlassText.Body(() => items.ToString()));
        var fast = new GlassAppearance(Tempo: GlassTempo.Quick, Tint: .72f);
        return Dux.Column(new(Spacing: 14, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            Glass.Button(GalleryText.Get("Add item"), content, () => items++, new(GlassSize.Large, fast)),
            Glass.Button(GalleryText.Get("Reset"), () => items = 0, new(GlassSize.Small)),
            Glass.Button(GalleryText.Get("Unavailable"), () => items++, new(Disabled: true)));
    });

    private static GlassDemo PullToSend() => Demo("Pull to send", () =>
    {
        var page = new GlassSweepController();
        var offline = new UiState<bool>(false);
        int sent = 0;
        async Task Send()
        {
            bool unavailable = offline.Value;
            await Task.Delay(700);
            if (unavailable)
                throw new InvalidOperationException("Simulated offline mode");
        }
        Task Receive()
        {
            sent++;
            return Task.CompletedTask;
        }
        var slider = Glass.SlideToConfirm(GalleryText.Get("Slide to send"), Send,
            new(PendingLabel: GalleryText.Get("Sending"), SuccessLabel: GalleryText.Get("Sent"),
                ErrorLabel: GalleryText.Get("Try again"), Mirror: true, Threshold: .8f, ResetAfter: 2300,
                Sweep: new(page, Receive, GlassSide.Center)), onConfirmError: _ => offline.Value = false);
        return Dux.Column(new(Spacing: 20, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            GlassText.Subtitle(() => GalleryText.Format("Sent · {0}", sent)), slider,
            Glass.Switch(GalleryText.Get("Simulate a failure"), offline.Binding, new(Size: GlassSize.Small)),
            Glass.SweepPage(page));
    }, GlassBackdrop.Plain);

    private static GlassDemo KeyToolbar() => Demo("Keyboard", () =>
    {
        var chosen = new UiState<string?>(null);
        var group = Glass.ButtonGroup(GalleryText.Get("Formatting"), [
            new("bold", GalleryText.Get("Bold")),
            new("italic", GalleryText.Get("Italic"), Disabled: true),
            new("underline", GalleryText.Get("Underline"))],
            command => chosen.Value = command,
            new(Size: GlassSize.Small, Loop: false, Appearance: new(Tempo: GlassTempo.Quick)));
        return Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            group, GlassText.Body(() => chosen.Value switch
            {
                "bold" => GalleryText.Get("Bold"),
                "underline" => GalleryText.Get("Underline"),
                _ => GalleryText.Get("Use the left and right arrows.")
            }));
    });

    private static GlassDemo FixedTabs() => Demo("No lens", () =>
    {
        var view = new UiState<string?>("inbox");
        var options = new GlassOption[] {
            new("inbox", GalleryText.Get("Inbox")), new("draft", GalleryText.Get("Drafts"), Disabled: true),
            new("sent", GalleryText.Get("Sent"))
        };
        var labels = options.Select(option => GlassText.Strong(option.Label)).ToArray();
        var tabs = Glass.Tabs(GalleryText.Get("Folders"), view.Binding, options, labels,
            new(GlassSize.Small, Highlight: new(129, 196, 255), LensDisabled: true));
        return Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            tabs, GlassText.Body(() => view.Value == "inbox" ? GalleryText.Get("Inbox") : GalleryText.Get("Sent")));
    });

    private static GlassDemo FrostedCards() => Demo("Frost", () =>
    {
        var mode = new UiState<string?>("radial");
        UiWidget Sample(string caption, float blur, float mix)
        {
            var edge = new GlassAppearance(Tint: .44f, Blur: blur, FrostMix: mix, FrostEdge: 1.15f,
                Saturation: 1.5f, Radius: 24, Optics: new(Mirror: .65f));
            var radial = edge with
            {
                Bend = GlassBend.Radial,
                BendDepth = .7f,
                BendCurve = 12
            };
            var lens = edge with
            {
                Bend = GlassBend.Bezel,
                BendDepth = 1,
                Optics = new(Zoom: 1.3f, RimShine: .7f, Outline: new(255, 255, 255, 72))
            };
            var reverse = lens with
            {
                Refraction = -1.4f
            };
            return Glass.Card(GlassText.Strong(caption),
                new(Padding: 12, Width: 122, Height: 104, Label: caption, Live: true,
                    AppearanceProvider: () => mode.Value switch
                    {
                        "edge" => edge,
                        "lens" => lens,
                        "reverse" => reverse,
                        _ => radial
                    }));
        }
        return Dux.Column(new(Spacing: 18, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            Glass.Tabs(GalleryText.Get("Refraction"), mode.Binding, [
                new("edge", GalleryText.Get("Edge")), new("radial", GalleryText.Get("Radial")),
                new("lens", GalleryText.Get("Lens")), new("reverse", GalleryText.Get("Reverse"))],
                new GlassTabsOptions(GlassSize.Small)),
            Dux.Wrap(new(Spacing: 12, RunSpacing: 12),
                Sample(GalleryText.Get("Clear glass"), 0, 0), Sample(GalleryText.Get("Frosted"), 10.25f, .89f)),
            GlassText.Body(GalleryText.Get("Compare the two lenses as the colors move.")));
    }, GlassBackdrop.Bands);

    private static GlassDemo OpenSections() => Demo("Multiple", () =>
    {
        var expanded = new UiState<string[]>(["theme", "motion"]);
        var motion = new UiState<bool>(true);
        var groups = Glass.Accordion(GalleryText.Get("Settings"), [
            new("theme", GalleryText.Get("Appearance"), GalleryText.Get("Both sections can stay open.")),
            new("motion", GalleryText.Get("Motion"), Content:
                Glass.Switch(GalleryText.Get("Animate"), motion.Binding, new(Size: GlassSize.Small)), KeepMounted: true),
            new("advanced", GalleryText.Get("Advanced"), Disabled: true)
        ], expanded.Binding, new(GlassAccordionVariant.Tiles, Multiple: true, Bounce: false));
        return Dux.Column(new(Spacing: 14, MainAxisSize: UiMainAxisSize.Min),
            groups, GlassText.Caption(() => GalleryText.Format("Open sections · {0}", expanded.Value.Length)));
    }, GlassBackdrop.Plain);
}
