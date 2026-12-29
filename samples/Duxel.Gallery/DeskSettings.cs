using Duxel.Core;
using Duxel.LiquidGlass;
using static Duxel.Gallery.GalleryText;

namespace Duxel.Gallery;

// The settings window is a scoped preview. It never changes the Mac's system preferences.
internal sealed partial class DeskSettings : UiWidget
{
    private readonly UiState<GlassTheme> _theme = new(GlassTheme.System);
    private readonly UiState<string> _search = new("");
    private readonly UiState<string> _resultsQuery = new("");
    private readonly UiState<int> _section = new(0);
    private readonly UiState<bool> _showSidebar = new(true);
    private readonly UiState<bool> _showCompactSidebar = new(false);
    private readonly UiState<bool> _showLabels = new(true);
    private readonly UiState<bool> _open = new(false);
    private readonly UiState<float> _strength = new(60);
    private readonly UiState<string?> _density = new("normal");
    private readonly UiState<bool> _notifications = new(true);
    private readonly UiState<bool> _preview = new(true);
    private readonly UiState<bool> _notificationCenter = new(true);
    private readonly UiState<bool> _playSound = new(true);
    private readonly UiState<bool> _muted = new(false);
    private readonly UiState<float> _volume = new(42);
    private readonly UiState<float> _repeat = new(64);
    private readonly UiState<float> _delay = new(38);
    private readonly UiState<bool> _keys = new(true);
    private readonly UiState<(bool Small, bool Narrow)> _layout = new(default);
    private static readonly UiFlexOptions Line = new(Spacing: 10, CrossAxisAlignment: UiCrossAxisAlignment.Center);

    internal void Prepare(UiImmediateContext ui)
    {
        // The toolbar can edit the text after measurement but before the
        // results render. Keep the same query for both passes of this frame.
        _resultsQuery.Value = _search.Value.Trim();
        float w = ui.GetContentRegionAvail().X;
        _layout.Value = (w<705,w<496);
    }

    private static string SectionName(int index) =>
        Get(index switch
        {
            0 => "Color scheme", 1 => "Sidebar", 2 => "Accessibility settings",
            3 => "Notifications", 4 => "Sound", 5 => "Keyboard",
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        });

    protected override IUiView Build(UiBuildContext c)
    {
        c.Watch(_search); // Schedule the next layout without recreating the focused search box.
        var (small,narrow) = c.Watch(_layout);
        var visibility = small ? _showCompactSidebar : _showSidebar;
        bool sidebar = c.Watch(visibility);
        bool labels = c.Watch(_showLabels);
        float spacing = c.Watch(_density) switch { "compact" => 0, "wide" => 9, _ => 3 };
        int section = c.Watch(_section);
        return c.Child($"window-{small}-{narrow}-{sidebar}-{section}-{labels}-{spacing}", () =>
        {
            var search = Glass.SearchBox(Get("Search settings"),_search.Binding,width: sidebar ? 172 : narrow ? 126 : 184,
                placeholder:Get("Search"),clearLabel:Get("Clear search"));
            var toggle = new UiButton<UiReleaseButtonBehavior,Collapse>(Get("Toggle sidebar"),
                () => visibility.Value = !visibility.Value);
            var title = Glass.Text(SectionName(section),emphasized:true);
            var header = sidebar ? Dux.Row(Line,toggle,title)
                : narrow ? (UiWidget)Dux.Wrap(new(Spacing:8,RunSpacing:6,CrossAlignment:UiWrapCrossAlignment.Center),toggle,title,search)
                : Dux.Row(Line,toggle,Dux.Expanded(title),search);
            var right = Dux.Padding(Column(12,header,new Results(this,section,narrow,visibility)),
                new(narrow ? 9 : 18,12,narrow ? 9 : 18,16));
            UiWidget body = right;
            if (sidebar)
            {
                var navigation = Column(spacing,Nav<First>(),Nav<Second>(),Nav<Third>(),
                    Dux.Padding(Glass.Divider(),new(6,6)),Nav<Fourth>(),Nav<Fifth>(),Nav<Sixth>());
                var left = Glass.Sidebar(Column(12,labels
                        ? Column(10,Dux.Padding(Glass.Text(Get("Duxel settings"),emphasized:true),new(8,6,8,0)),search)
                        : search,navigation),width:196,height:small ? null : 424);
                body = small ? Column(0,left,right) : Dux.Row(new(Spacing:0),left,Dux.Expanded(right));
            }
            var sheet = Glass.Sheet(Get("Sidebar tint"),_open.Binding,
                Column(15,Glass.Text(Get("Choose how much color shows through the sidebar.")),
                    Glass.Slider(Get("Glass intensity"),_strength.Binding,step:5,width:305),
                    Number(() => _strength.Value)),
                [
                    Glass.Button(Get("Cancel"), () => _open.Value=false),
                    Glass.Button(Get("Apply"), () =>
                    {
                        _theme.Value = _theme.Value with { TintStrength = _strength.Value/100 };
                        _open.Value = false;
                    },new GlassButtonOptions { Style = GlassButtonStyle.Primary })
                ]);
            return Glass.DynamicProvider(Column(0,Glass.Window(body),sheet),_theme.Binding,paintBackground:false);
        });
    }

    private static UiWidget Column(float spacing, params UiWidget[] rows) => Dux.Column(new(Spacing:spacing,
        MainAxisSize:UiMainAxisSize.Min,CrossAxisAlignment:UiCrossAxisAlignment.Stretch),rows);

    private UiBinding<bool> Transparency => _theme.Binding.Map(t => t.ReduceTransparency,(t,v) => t with { ReduceTransparency=v });
    private UiBinding<bool> Contrast => _theme.Binding.Map(t => t.IncreaseContrast,(t,v) => t with { IncreaseContrast=v });

    private static UiWidget Number(Func<float> read) =>
        new UiText<Func<string>,UiGetterTextSource,UiFluentTextPresentation>(() => $"{read():0}%");

    private UiWidget Appearance(bool narrow)
    {
        var modes = Dux.Row(new(Spacing:narrow ? 1 : 8,CrossAxisAlignment:UiCrossAxisAlignment.Center),
            Dux.Expanded(Mode<Third>("Automatic mode")),Dux.Expanded(Mode<First>("Light mode")),Dux.Expanded(Mode<Second>("Dark mode")));
        var colors = Dux.Wrap(new(Spacing:1,RunSpacing:2),
            Accent<First>("System accent"),Accent<Second>("Blue accent"),Accent<Third>("Purple accent"),
            Accent<Fourth>("Pink accent"),Accent<Fifth>("Red accent"),Accent<Sixth>("Orange accent"),
            Accent<Seventh>("Yellow accent"),Accent<Eighth>("Green accent"),Accent<Ninth>("Gray accent"));
        var label = Glass.Text(Get("Accent color"));
        var palette = narrow ? (UiWidget)Column(3,label,colors) : Dux.Row(Line,Dux.Expanded(label),colors);
        var tint = _theme.Binding.Map(t => t.TintStrength * 100,(t,v) => t with { TintStrength = v/100 });
        var lens = new Wallpaper(Glass.Toolbar(Dux.Padding(Glass.Text(Get("Liquid Glass")),new(10,0))));
        var slider = Column(3,Glass.Slider(Get("Liquid Glass tint"),tint,width:narrow ? 220 : 265),
            Dux.Row(Line,Dux.Expanded(Glass.Text(Get("Clear glass"))),Glass.Text(Get("Tinted glass"))));
        var glass = narrow ? (UiWidget)Column(7,lens,slider) : Dux.Row(Line,Dux.Expanded(lens),Dux.SizedBox(slider,width:260));
        float inset = narrow ? 8 : 12;
        return Column(10,
            Glass.Group(Column(8,modes,Glass.Divider(),palette),inset),
            Glass.Group(Column(9,glass,Glass.Divider(),
                Dux.Row(Line,Dux.Expanded(Glass.Text(Get("Sidebar tint"))),Number(() => _theme.Value.TintStrength*100),
                    Glass.Button(Get("Adjust…"), () =>
                    {
                        _strength.Value = _theme.Value.TintStrength*100;
                        _open.Value = true;
                    }))),inset),
            Glass.Group(Column(0, Glass.Switch(Get("Reduce transparency"),Transparency,new(LabelFirst:true))),inset));
    }

    private UiWidget Notifications() => Glass.Group(Column(11,
        Glass.Switch(Get("Allow notifications"),_notifications.Binding,new(LabelFirst:true)),Glass.Divider(),
        Glass.Switch(Get("Show previews"),_preview.Binding,new(LabelFirst:true)),Glass.Divider(),
        Glass.Switch(Get("Show in Notification Center"),_notificationCenter.Binding,new(LabelFirst:true)),Glass.Divider(),
        Glass.Switch(Get("Play a sound"),_playSound.Binding,new(LabelFirst:true))));

    private UiWidget Sound() => Glass.Group(Column(11,
        Glass.Text(Get("Output volume")),
        Dux.Row(Line,Dux.Expanded(Glass.Slider(Get("Volume"),_volume.Binding)),Number(() => _volume.Value)),
        Glass.Checkbox(Get("Mute"),_muted.Binding),Glass.Divider(),
        Glass.Switch(Get("Play a sound"),_playSound.Binding,new(LabelFirst:true))));

    private UiWidget Keyboard() => Glass.Group(Column(12,
        Glass.Text(Get("Key repeat rate")),Glass.Slider(Get("Key repeat rate"),_repeat.Binding,step:10),
        Glass.Text(Get("Delay until repeat")),Glass.Slider(Get("Delay until repeat"),_delay.Binding,step:10),
        Glass.Divider(),Glass.Switch(Get("Keyboard navigation"),_keys.Binding,new(LabelFirst:true))));

    private UiWidget SidebarSettings(UiState<bool> visibility) => Glass.Group(Column(16,
        Glass.Switch(Get("Show sidebar"),visibility.Binding,new(LabelFirst:true)),
        Glass.Divider(),
        Glass.Text(Get("Sidebar spacing")),
        Glass.SegmentedControl(Get("Sidebar spacing"),_density.Binding,
            [new("compact",Get("Compact")),new("normal",Get("Regular spacing")),new("wide",Get("Spacious"))]),
        Glass.Checkbox(Get("Show sidebar title"),_showLabels.Binding)));

    private UiWidget AccessibilitySettings() => Glass.Group(Column(15,
        Glass.Switch(Get("Increase contrast"),Contrast,new(LabelFirst:true)),Glass.Divider(),
        Glass.Switch(Get("Reduce transparency"),Transparency,new(LabelFirst:true)),Glass.Divider(),
        Glass.Text(Get("System accessibility settings take precedence."))));

    private sealed class Results(DeskSettings owner,int section,bool narrow,UiState<bool> visibility) : UiWidget
    {
        private static readonly string[][] Terms =
        [
            ["Light mode", "Dark mode", "Automatic mode", "Accent color", "System accent", "Blue accent",
             "Purple accent", "Pink accent", "Red accent", "Orange accent", "Yellow accent", "Liquid Glass tint", "Green accent", "Gray accent", "Reduce transparency",
             "Sidebar tint", "Glass intensity"],
            ["Show sidebar", "Sidebar spacing", "Compact", "Regular spacing", "Spacious", "Show sidebar title"],
            ["Increase contrast", "Reduce transparency"],
            ["Allow notifications", "Show previews", "Show in Notification Center", "Play a sound"],
            ["Volume", "Output volume", "Mute", "Play a sound"],
            ["Key repeat rate", "Delay until repeat", "Keyboard navigation"]
        ];

        protected override IUiView Build(UiBuildContext c)
        {
            var query = c.Watch(owner._resultsQuery);
            return c.Child("results-"+query, () =>
            {
                if (query.Length == 0) return section switch
                {
                    0 => owner.Appearance(narrow),
                    1 => owner.SidebarSettings(visibility),
                    2 => owner.AccessibilitySettings(),
                    3 => owner.Notifications(),
                    4 => owner.Sound(),
                    5 => owner.Keyboard(),
                    _ => throw new ArgumentOutOfRangeException(nameof(section))
                };
                bool Matches(string label) => label.Contains(query, StringComparison.CurrentCultureIgnoreCase);
                var matches = Enumerable.Range(0, Terms.Length).Where(i =>
                    Matches(SectionName(i)) || Terms[i].Any(term => Matches(Get(term)))).ToArray();
                return Glass.Group(matches.Length==0 ? Glass.Text(Get("No settings found")) :
                    Column(6,matches.Select(i => Glass.Button(SectionName(i),() =>
                    {
                        owner._search.Value = "";
                        owner._section.Value = i;
                    })).ToArray()));
            });
        }
    }
}
