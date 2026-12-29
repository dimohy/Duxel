using Duxel.Core;
using Duxel.Dsl.Generator;

namespace Duxel.Gallery;

// The compiler validates and normalizes the shorthand first. Only the compiler's
// built-in widgets need adapters here. Package widget factories are generated.
internal sealed partial class GalleryYamlRuntime
{
    private UiWidget BuiltIn(string name, DslMap map)
    {
        string TextOf(string key) => map.Required(key).Scalar().Text;
        bool Flag(string key) => map.Optional(key)?.Scalar().Text == "true";
        float? Size(string key) => map.Optional(key) is { } value ? Number(value) : null;
        int Integer(string key, int fallback) => map.Optional(key) is { } value ? Literal<int>(value) : fallback;
        T Choice<T>(string key, T fallback) where T : struct =>
            map.Optional(key) is { } n ? Enum.Parse<T>(n.Scalar().Text) : fallback;
        UiWidget Child() => Widget(map.Required("child"));
        UiWidget[] Children() => map.Required("children").List().Items.Select(Widget).ToArray();
        UiFlexOptions Flex() => new(Spacing: Size("spacing") ?? 0,
            CrossAxisAlignment: Choice("crossAxisAlignment", UiCrossAxisAlignment.Start));
        switch (name)
        {
            case "Dux.Row": return Dux.Row(Flex(), Children());
            case "Dux.Column": return Dux.Column(Flex(), Children());
            case "Dux.Wrap": return Dux.Wrap(new(Size("spacing") ?? 0, Size("runSpacing") ?? 0), Children());
            case "Dux.Stack": return Dux.Stack(new(Fit: Choice("fit", UiStackFit.Loose)), Children());
            case "Dux.Padding": return Dux.Padding(Child(), new(Number(map.Required("all"))));
            case "Dux.UniformGrid":
                var gap = Size("spacing") ?? 0;
                return Dux.UniformGrid(new(Integer("columns", 1), gap, gap, MainAxisExtent: Size("rowHeight")), Children());
            case "Dux.SizedBox": return Dux.SizedBox(Child(), Size("width"), Size("height"));
            case "Dux.Expanded": return Dux.Expanded(Child(), Integer("flex", 1));
            case "Dux.Flexible": return Dux.Flexible(Child(), Integer("flex", 1));
            case "Dux.FlexSpacer": return Dux.FlexSpacer(Integer("flex", 1));
            case "Dux.ScrollView":
                return Dux.ScrollView(Child(), new UiScrollOptions(Choice("axis", UiScrollAxis.Vertical), Size("width"), Size("height"))
                    {
                        AllowMouseContentDrag = Flag("allowMouseContentDrag"),
                        ReverseVertical = Flag("reverseVertical"),
                        StableScrollbarGutter = Flag("stableScrollbarGutter"),
                        OwnsWheelInput = Flag("ownsWheelInput")
                    });
            case "Dux.PageSwitch":
                var selected = Reference<UiState<int>>(map.Required("selected"));
                var pages = map.Required("children").List().Items;
                if ((uint)selected.Value >= (uint)pages.Count)
                    throw new DslError(map.Required("selected").Start, GalleryText.Get("Select an existing page. The first page is 0."));
                return Dux.PageSwitch(selected, pages.Select<DslNode, Func<UiWidget>>(item => () => Widget(item)).ToArray());
            case "Dux.Animate":
                var transition = new UiTransitionOptions((Size("durationMs") ?? 160) / 1000d,
                    Choice("easing", UiAnimationEasing.OutCubic));
                if (map.Optional("curve") is { } curve)
                {
                    var points = curve.List().Items.Select(Number).ToArray();
                    transition = transition with { Curve = new(points[0], points[1], points[2], points[3]) };
                }
                return Dux.Animate(Child(), Reference<UiState<bool>>(map.Required("active")), Pose(map.Required("to")),
                    map.Optional("from") is { } from ? Pose(from) : null, transition, Flag("clipToBounds"));
            case "Fluent.Text":
                var style = Choice("style", Text.Body1);
                var text = map.Required("text");
                if (map.Optional("options") is { } options)
                {
                    var defaults = DslWidgetSets.TextOptions(this, options);
                    return text is DslValue literal ? Fluent.Text(style, literal.Text, defaults)
                        : Fluent.Text(style, Getter<string>(text), defaults);
                }
                return text is DslValue value ? Fluent.Text(style, value.Text) : Fluent.Text(style, Getter<string>(text));
            case "Fluent.Input":
            case "Fluent.Textarea":
                var input = Binding<string>(map.Required("value"));
                var width = Size("width") ?? 0;
                var limit = Integer("maxLength", 4096);
                var layout = map.Optional("textLayoutState") is { } s ? Reference<UiTextInputLayoutState>(s) : null;
                var onLayout = map.Optional("onTextLayout") is { } handler ? ActionFor(handler) : null;
                var transform = map.Optional("textGeometricTransform") is { } geometry
                    ? new UiTextGeometricTransform(geometry.Map().Optional("scaleX") is { } x ? Number(x) : 1,
                        geometry.Map().Optional("skewX") is { } skew ? Number(skew) : 0) : null;
                UiTextMotion? motion = map.Optional("textMotion") is DslValue { Text: not "null" } m
                    ? Enum.Parse<UiTextMotion>(m.Text) : null;
                var display = map.Optional("displayTransformation") is { } d ? Reference<UiTextDisplayTransformation>(d) : null;
                var styling = map.Optional("displayStyling") is { } st ? Reference<UiTextDisplayStyling>(st) : null;
                var paragraph = map.Optional("displayParagraphStyling") is { } ps ? Reference<UiTextDisplayParagraphStyling>(ps) : null;
                if (name == "Fluent.Input")
                    return Fluent.Input(TextOf("label"), input, limit, width, new UiInputOptions()
                    {
                        TextLayoutState = layout, OnTextLayout = onLayout, TextGeometricTransform = transform,
                        TextMotion = motion, DisplayTransformation = display, DisplayStyling = styling,
                        DisplayParagraphStyling = paragraph
                    });
                return Fluent.Textarea(TextOf("label"), input, limit, width, Size("height") ?? 0, new UiMultilineInputOptions()
                {
                    TextLayoutState = layout, OnTextLayout = onLayout, TextGeometricTransform = transform,
                    TextMotion = motion, DisplayTransformation = display, DisplayStyling = styling,
                    DisplayParagraphStyling = paragraph, PreserveLineBreaks = Flag("preserveLineBreaks")
                });
            case "Fluent.Switch": return Fluent.Switch(TextOf("label"), Binding<bool>(map.Required("value")));
            case "Fluent.Checkbox": return Fluent.Checkbox(TextOf("label"), Binding<bool>(map.Required("value")));
            case "Fluent.Button": return Fluent.Button(TextOf("label"), ActionFor(map.Required("onClick")));
            case "Fluent.Slider":
                var slider = Binding<float>(map.Required("value"));
                var min = Number(map.Required("minimum"));
                var max = Number(map.Required("maximum"));
                var finish = map.Optional("onValueChangeFinished") is { } end ? ActionFor(end) : null;
                return map.Optional("interactionSource") is { } source
                    ? Fluent.Slider(Reference<UiInteractionSource>(source), TextOf("label"), slider, min, max,
                        Size("step"), identity: default, onValueChangeFinished: finish)
                    : Fluent.Slider(TextOf("label"), slider, min, max, Size("step"), identity: default, onValueChangeFinished: finish);
            case "Fluent.ProgressBar":
                var maximum = Size("maximum") ?? 100;
                var progress = map.Required("value");
                var current = Getter<float>(progress);
                var bar = progress is DslValue ? (UiWidget)Fluent.ProgressBar(Number(progress), maximum)
                    : Fluent.ProgressBar(() => new UiProgressValue(current(), maximum));
                return Dux.SizedBox(bar, height: Size("height") ?? 2);
            case "Fluent.Badge":
                return map.Required("text") is DslValue badge ? Fluent.Badge(badge.Text) : Fluent.Badge(Getter<string>(map.Required("text")));
            case "Fluent.Divider":
                return map.Optional("text") is DslMap label ? Fluent.Divider(Getter<string>(label))
                    : Fluent.Divider(map.Optional("text")?.Scalar().Text ?? "");
            case "Fluent.Card": return Fluent.Card(TextOf("title"), Child());
            default: throw new DslError(map.Start, $"Unknown widget '{name}'.");
        }
    }

    private static UiWidgetPose Pose(DslNode node)
    {
        float Read(string key, float fallback = 0) => node.Map().Optional(key) is { } value ? Number(value) : fallback;
        return new(Read("x"), Read("y"), Read("scale", 1), Read("rotation"), Read("opacity", 1));
    }
}
