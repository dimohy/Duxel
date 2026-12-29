using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    internal sealed class WidgetSet : IUiWidgetSet, IUiSidebarStyle
    {
        internal static WidgetSet Instance { get; } = new();

        UiSidebarMetrics IUiSidebarStyle.SidebarMetrics => new(56, 8, 16, 24, 12, 28, 8);

        UiControlTypographyScope IUiSidebarStyle.SidebarFont(UiControlContext c, UiSidebarText role) =>
            BeginMaterialTypography(c, role switch
            {
                UiSidebarText.Category => Material3TextStyle.TitleMedium,
                UiSidebarText.Section => Material3TextStyle.TitleSmall,
                UiSidebarText.Detail => Material3TextStyle.LabelMedium,
                _ => Material3TextStyle.LabelLarge
            });

        UiSidebarInk IUiSidebarStyle.SidebarInk(UiControlContext c, bool current, bool caption, UiButtonInteraction hit)
        {
            var paint = ResolveDrawerPaint(c.Theme, current, c.IsEnabled, null);
            var fill = paint.Container;
            ref readonly var colors = ref Material3Theme.Colors(c.Theme);
            if (c.IsEnabled && c.Theme.ForcedColors is null && (hit.Held || hit.Hovered))
                fill = Material3Theme.Blend(current ? fill : colors.Surface, paint.Text, hit.Held ? .12f : .08f);
            var badge = c.Theme.ForcedColors?.ButtonFace ?? colors.SurfaceContainer;
            return new(fill, paint.Text, paint.Text, paint.Icon, badge, paint.Badge);
        }

        private readonly struct Destructive : IActionButtonStyle
        {
            public static Material3ButtonElevation? DefaultElevation => FlatButtonElevation;
            public static (UiColor, UiColor, UiColor) Resolve(in Material3ColorScheme palette)
                => (palette.Error ?? palette.Primary, palette.OnError ?? palette.OnPrimary, default);
        }

        public UiWidget Button(string label, Action onClick, UiButtonRole role) => role switch
        {
            UiButtonRole.Normal => OutlinedButton(label, onClick),
            UiButtonRole.Primary => Material.Button(label, onClick),
            UiButtonRole.Danger => ActionButton<Destructive>(label, onClick),
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };

        public UiWidget Text(Func<string> text) => Material.Text(text);
        public UiWidget Text(string text, UiTextRole role) => role switch
        {
            UiTextRole.Body => Material.Text(text),
            UiTextRole.Title => Material.Text(text, Material3TextStyle.HeadlineSmall),
            UiTextRole.Subtitle => Material.Text(text, Material3TextStyle.TitleMedium),
            UiTextRole.Description => Material.Text(text, Material3TextStyle.BodyMedium),
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };
        public UiWidget Checkbox(string label, UiBinding<bool> value) => Material.Checkbox(label, value);
        public UiWidget Switch(string label, UiBinding<bool> value) => Material.Switch(label, value);
        public UiWidget TextField(string label, UiBinding<string> value, int maxLength, float width) =>
            Material.TextField(label, value, maxLength, width);

        public UiSliderControl Slider(string label, UiBinding<float> value, float minimum, float maximum, float? step, float width)
        {
            var slider = CreateSliderControl(label, value, minimum, maximum, step, vertical: false);
            slider.Size = new(width, 0);
            return slider;
        }

        public UiWidget Select(string label, UiBinding<string?> selection, UiSelectOption[] items, float width) =>
            ExposedDropdownMenuBox(label, selection, new Material3ExposedMenu(items, true, null, null, null, null), width: width);

        public UiWidget RadioGroup(string label, UiBinding<string?> selection, UiRadioOption[] items, float width) =>
            new RadioGroupWidget(label, selection, items, width);

        public UiWidget SegmentedControl(string label, UiBinding<string?> selection, UiSegmentOption[] items, float width) =>
            SingleChoiceSegmentedButtonRow(label, selection, items, width);

        public UiWidget ProgressBar(string label, Func<float> progress, float width) =>
            Dux.SizedBox(LinearProgressIndicator(progress, new() { AccessibleLabel = label }), width: width);
    }
}
