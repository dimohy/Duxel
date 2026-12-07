using Duxel.Core;

namespace Duxel.Material3;

public enum Material3Symbol { Add, Close, Menu, More, Check, ArrowBack }

public static partial class Material
{
    public static UiWidget IconButton(string label, Material3Symbol symbol, Action onClick)
        => IconButton(label, Symbol(symbol), onClick);
    public static UiWidget IconButton(string label, UiMenuIcon icon, Action onClick)
        => IconAction<TextOnly>(label, icon, onClick);
    public static UiWidget FilledIconButton(string label, Material3Symbol symbol, Action onClick)
        => IconAction<Filled>(label, Symbol(symbol), onClick);
    public static UiWidget FilledTonalIconButton(string label, Material3Symbol symbol, Action onClick)
        => IconAction<Tonal>(label, Symbol(symbol), onClick);
    public static UiWidget OutlinedIconButton(string label, Material3Symbol symbol, Action onClick)
        => IconAction<Outlined>(label, Symbol(symbol), onClick);

    public static UiWidget IconToggleButton(string label, Material3Symbol symbol, UiBinding<bool> selected)
        => ButtonToggle<TextOnly>(label, selected, new(Symbol(symbol), IconOnly: true));
    public static UiWidget FilledIconToggleButton(string label, Material3Symbol symbol, UiBinding<bool> selected)
        => ButtonToggle<Filled>(label, selected, new(Symbol(symbol), IconOnly: true));
    public static UiWidget FilledTonalIconToggleButton(string label, Material3Symbol symbol, UiBinding<bool> selected)
        => ButtonToggle<Tonal>(label, selected, new(Symbol(symbol), IconOnly: true));
    public static UiWidget OutlinedIconToggleButton(string label, Material3Symbol symbol, UiBinding<bool> selected)
        => ButtonToggle<Outlined>(label, selected, new(Symbol(symbol), IconOnly: true));

    public static UiWidget ToggleButton(string label, UiBinding<bool> selected) => ButtonToggle<Filled>(label, selected);
    public static UiWidget ElevatedToggleButton(string label, UiBinding<bool> selected) => ButtonToggle<Elevated>(label, selected);
    public static UiWidget FilledTonalToggleButton(string label, UiBinding<bool> selected) => ButtonToggle<Tonal>(label, selected);
    public static UiWidget OutlinedToggleButton(string label, UiBinding<bool> selected) => ButtonToggle<Outlined>(label, selected);

    private static UiWidget IconAction<TStyle>(string label, UiMenuIcon icon, Action onClick)
        where TStyle : IActionButtonStyle
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(onClick);
        if (icon.IsEmpty)
            throw new ArgumentException("An icon is required.", nameof(icon));
        return new MaterialActionButton<TStyle>(label, onClick)
        { Content = new(icon, IconOnly: true) };
    }


    private static UiWidget ButtonToggle<TStyle>(string label, UiBinding<bool> selected, UiButtonContent content = default)
        where TStyle : IActionButtonStyle
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        return new MaterialActionToggle<TStyle>(label, selected)
        { Content = content };
    }

    private sealed class MaterialActionToggle<TStyle>(string label, UiBinding<bool> selected)
        : MaterialPressToggle<UiReleaseButtonBehavior, ToggleActionPresentation<TStyle>>(label, selected)
        where TStyle : IActionButtonStyle
    {
        internal override UiVector2? InteractiveContentOffset(UiVector2 size, bool rightToLeft)
            => ActionButtonFaceInset<TStyle>(size, Content.IconOnly);
    }

    private readonly struct ToggleActionPresentation<TStyle> : IUiTogglePresentation where TStyle : IActionButtonStyle
    {
        public static bool CanRetainMeasurement => true;
        public static UiAccessibilityRole AccessibilityRole => UiAccessibilityRole.Button;
        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => ActionButtonPresentation<TStyle>.BeginText(context, hasText);
        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
            => new(ActionButtonPresentation<TStyle>.Measure(context, textSize, default), default, default);
        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 allocatedSize)
            => layout with { Size = allocatedSize };
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
            => PaintButton<TStyle>(context, text, textSize, bounds, interaction, value);
    }

    private interface IFabSize
    {
        static abstract float Size { get; }
        static abstract float Shape { get; }
        static abstract float Icon { get; }
    }
    private readonly struct SmallFab : IFabSize
    { public static float Size => 40; public static float Shape => 12; public static float Icon => 20; }
    private readonly struct RegularFab : IFabSize
    { public static float Size => 56; public static float Shape => 16; public static float Icon => 24; }
    private readonly struct MediumFab : IFabSize
    { public static float Size => 80; public static float Shape => 20; public static float Icon => 28; }
    private readonly struct LargeFab : IFabSize
    { public static float Size => 96; public static float Shape => 28; public static float Icon => 36; }

    private static UiMenuIcon Symbol(Material3Symbol symbol) => symbol switch
    {
        Material3Symbol.Add => UiMenuIcon.Create<AddMark, AddMark>(),
        Material3Symbol.Close => UiMenuIcon.Create<CloseMark, CloseMark>(),
        Material3Symbol.Menu => UiMenuIcon.Create<MenuMark, MenuMark>(),
        Material3Symbol.More => UiMenuIcon.Create<MoreMark, MoreMark>(),
        Material3Symbol.Check => UiMenuIcon.Create<CheckMark, CheckMark>(),
        Material3Symbol.ArrowBack => UiMenuIcon.Create<BackMark, BackMark>(),
        _ => throw new ArgumentOutOfRangeException(nameof(symbol))
    };

    private static void MarkLine(UiControlContext context, UiRect bounds, UiColor color, float x, float y, float endX, float endY)
        => context.Line(new(bounds.X + bounds.Width * x, bounds.Y + bounds.Height * y),
            new(bounds.X + bounds.Width * endX, bounds.Y + bounds.Height * endY), color, MathF.Max(1, bounds.Width / 12));

    private readonly struct AddMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            MarkLine(context, bounds, color, .2f, .5f, .8f, .5f);
            MarkLine(context, bounds, color, .5f, .2f, .5f, .8f);
        }
    }
    private readonly struct CloseMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            MarkLine(context, bounds, color, .25f, .25f, .75f, .75f);
            MarkLine(context, bounds, color, .25f, .75f, .75f, .25f);
        }
    }
    private readonly struct MenuMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            for (var row = 1; row <= 3; row++)
                MarkLine(context, bounds, color, .16f, row * .25f, .84f, row * .25f);
        }
    }
    private readonly struct MoreMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            for (var point = 1; point <= 3; point++)
                context.Circle(new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height * point / 4), bounds.Width / 16, color);
        }
    }
    private readonly struct CheckMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            MarkLine(context, bounds, color, .2f, .5f, .43f, .73f);
            MarkLine(context, bounds, color, .43f, .73f, .8f, .32f);
        }
    }
    private readonly struct BackMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            var head = context.RightToLeft ? .8f : .2f;
            MarkLine(context, bounds, color, head, .5f, 1 - head, .5f);
            MarkLine(context, bounds, color, head, .5f, .5f, .2f);
            MarkLine(context, bounds, color, head, .5f, .5f, .8f);
        }
    }
}
