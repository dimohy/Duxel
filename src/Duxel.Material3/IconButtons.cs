using Duxel.Core;

namespace Duxel.Material3;

public enum Material3Symbol { Add, Close, Menu, More, Check, ArrowBack, Keyboard, Clock, Scroll, Edit, Calendar }

public static partial class Material
{
    private static readonly Material3IconButtonOptions StandardIconButtonOptions = new() { AnimateShape = false, Vibrant = false };

    public static UiWidget IconButton(string label, Material3Symbol symbol, Action onClick)
        => IconButton(label, Symbol(symbol), onClick);
    public static UiWidget IconButton(string label, UiMenuIcon icon, Action onClick)
        => IconButton(label, icon, onClick, StandardIconButtonOptions);
    public static UiWidget FilledIconButton(string label, Material3Symbol symbol, Action onClick)
        => FilledIconButton(label, symbol, onClick, StandardIconButtonOptions);
    public static UiWidget FilledTonalIconButton(string label, Material3Symbol symbol, Action onClick)
        => FilledTonalIconButton(label, symbol, onClick, StandardIconButtonOptions);
    public static UiWidget OutlinedIconButton(string label, Material3Symbol symbol, Action onClick)
        => OutlinedIconButton(label, symbol, onClick, StandardIconButtonOptions);

    public static UiWidget IconToggleButton(string label, Material3Symbol symbol, UiBinding<bool> selected)
        => IconToggleButton(label, symbol, selected, StandardIconButtonOptions);
    public static UiWidget FilledIconToggleButton(string label, Material3Symbol symbol, UiBinding<bool> selected)
        => FilledIconToggleButton(label, symbol, selected, StandardIconButtonOptions);
    public static UiWidget FilledTonalIconToggleButton(string label, Material3Symbol symbol, UiBinding<bool> selected)
        => FilledTonalIconToggleButton(label, symbol, selected, StandardIconButtonOptions);
    public static UiWidget OutlinedIconToggleButton(string label, Material3Symbol symbol, UiBinding<bool> selected)
        => OutlinedIconToggleButton(label, symbol, selected, StandardIconButtonOptions);

    public static UiWidget ToggleButton(string label, UiBinding<bool> selected) => ButtonToggle<Filled>(label, selected);
    public static UiWidget ElevatedToggleButton(string label, UiBinding<bool> selected) => ButtonToggle<Elevated>(label, selected);
    public static UiWidget FilledTonalToggleButton(string label, UiBinding<bool> selected) => ButtonToggle<Tonal>(label, selected);
    public static UiWidget OutlinedToggleButton(string label, UiBinding<bool> selected) => ButtonToggle<Outlined>(label, selected);

    private static UiWidget ButtonToggle<TStyle>(string label, UiBinding<bool> selected)
        where TStyle : IActionButtonStyle
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        return new MaterialActionToggle<TStyle>(label, selected);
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
    { public static float Size => 40; public static float Shape => 12; public static float Icon => 24; }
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
        Material3Symbol.Keyboard => UiMenuIcon.Create<KeyboardMark, KeyboardMark>(),
        Material3Symbol.Clock => UiMenuIcon.Create<ClockMark, ClockMark>(),
        Material3Symbol.Scroll => UiMenuIcon.Create<ScrollMark, ScrollMark>(),
        Material3Symbol.Edit => UiMenuIcon.Create<EditMark, EditMark>(),
        Material3Symbol.Calendar => UiMenuIcon.Create<CalendarMark, CalendarMark>(),
        _ => throw new ArgumentOutOfRangeException(nameof(symbol))
    };

    private static void MarkLine(UiControlContext context, UiRect bounds, UiColor color, float x, float y, float endX, float endY)
        => context.Line(new(bounds.X + bounds.Width * x, bounds.Y + bounds.Height * y),
            new(bounds.X + bounds.Width * endX, bounds.Y + bounds.Height * endY), color, MathF.Max(1, bounds.Width / 12));

    private readonly struct KeyboardMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            var outline = new UiRect(bounds.X + bounds.Width / 12, bounds.Y + bounds.Height * .22f,
                bounds.Width * 5 / 6, bounds.Height * .56f);
            context.Frame(outline, default, color, bounds.Width / 12, MathF.Max(1, bounds.Width / 12));
            for (var column = 0; column < 5; column++)
            {
                var x = .24f + column * .13f;
                MarkLine(context, bounds, color, x, .40f, x + .025f, .40f);
                MarkLine(context, bounds, color, x, .52f, x + .025f, .52f);
            }
            MarkLine(context, bounds, color, .32f, .66f, .68f, .66f);
        }
    }

    private readonly struct ClockMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            var outline = new UiRect(bounds.X + bounds.Width / 12, bounds.Y + bounds.Height / 12,
                bounds.Width * 5 / 6, bounds.Height * 5 / 6);
            context.Frame(outline, default, color, outline.Width / 2, MathF.Max(1, bounds.Width / 12));
            MarkLine(context, bounds, color, .5f, .25f, .5f, .52f);
            MarkLine(context, bounds, color, .5f, .52f, .68f, .63f);
        }
    }

    private readonly struct ScrollMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            MarkLine(context, bounds, color, .5f, .18f, .5f, .82f);
            MarkLine(context, bounds, color, .30f, .37f, .5f, .18f);
            MarkLine(context, bounds, color, .70f, .37f, .5f, .18f);
            MarkLine(context, bounds, color, .30f, .63f, .5f, .82f);
            MarkLine(context, bounds, color, .70f, .63f, .5f, .82f);
        }
    }

    private readonly struct AddMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            MarkLine(context, bounds, color, .2f, .5f, .8f, .5f);
            MarkLine(context, bounds, color, .5f, .2f, .5f, .8f);
        }
    }

    private readonly struct EditMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            MarkLine(context, bounds, color, .19f, .64f, .68f, .15f);
            MarkLine(context, bounds, color, .68f, .15f, .86f, .33f);
            MarkLine(context, bounds, color, .86f, .33f, .36f, .83f);
            MarkLine(context, bounds, color, .36f, .83f, .18f, .84f);
            MarkLine(context, bounds, color, .18f, .84f, .19f, .64f);
            MarkLine(context, bounds, color, .59f, .24f, .77f, .42f);
        }
    }

    private readonly struct CalendarMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            var outline = new UiRect(bounds.X + bounds.Width * .14f, bounds.Y + bounds.Height * .24f,
                bounds.Width * .72f, bounds.Height * .61f);
            context.Frame(outline, default, color, bounds.Width / 12, MathF.Max(1, bounds.Width / 12));
            MarkLine(context, bounds, color, .15f, .43f, .85f, .43f);
            MarkLine(context, bounds, color, .31f, .14f, .31f, .32f);
            MarkLine(context, bounds, color, .69f, .14f, .69f, .32f);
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
