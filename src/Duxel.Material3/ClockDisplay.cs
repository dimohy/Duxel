using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class ClockPickerLayout(ClockChoiceGroup hour, ClockChoiceGroup minute, ClockChoiceGroup? period,
        UiWidget dial, ClockDialMotion motion, Material3TimePickerOptions options)
        : UiArrangedChildrenWidget(period is null ? [hour, minute, dial] : [hour, minute, period, dial])
    {
        protected override bool CanRetainPreparedArrangement => false;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var viewport = context.Immediate.GetMainViewport().Size;
            var gap = options.Vibrant ? 52f : 36f;
            var horizontal = options.Layout == Material3TimePickerLayout.Horizontal
                || options.Layout == Material3TimePickerLayout.Auto && viewport.X > viewport.Y
                    && context.LayoutConstraints.MaxWidth >= 216 + gap + 200;
            var hasPeriod = period is not null;
            var fieldWidth = options.Vibrant && !horizontal && !hasPeriod ? 132f : options.Vibrant ? 100f : 96f;
            var fieldHeight = options.Vibrant ? 120f : 80f;
            var separator = options.Vibrant ? 16f : 24f;
            var numbersWidth = fieldWidth * 2 + separator;
            var periodWidth = !hasPeriod ? 0 : horizontal ? 216 : options.Vibrant ? 56 : 52;
            var periodHeight = !hasPeriod ? 0 : horizontal ? options.Vibrant ? 40 : 38 : fieldHeight;
            var periodGap = !hasPeriod ? 0 : horizontal || options.Vibrant ? 16 : 4;
            var displayWidth = horizontal ? MathF.Max(numbersWidth, periodWidth) : numbersWidth + periodGap + periodWidth;
            var displayHeight = horizontal ? fieldHeight + periodGap + periodHeight : fieldHeight;
            var dialSize = !horizontal || options.Vibrant || viewport.Y >= 384 ? 256f : viewport.Y >= 330 ? 238f : 200f;
            if (!horizontal)
                gap = options.Vibrant ? 12 : 36;
            var bottom = !horizontal && !options.Vibrant ? 24f : 0;
            var natural = horizontal
                ? new UiVector2(displayWidth + gap + dialSize, MathF.Max(displayHeight, dialSize))
                : new UiVector2(MathF.Max(displayWidth, dialSize), displayHeight + gap + dialSize + bottom);
            var size = context.ConstrainToLayout(natural);
            var scale = MathF.Min(1, MathF.Min(size.X / natural.X, size.Y / natural.Y));
            var offset = new UiVector2((size.X - natural.X * scale) / 2, (size.Y - natural.Y * scale) / 2);
            var displayX = horizontal ? 0 : (natural.X - displayWidth) / 2;
            var displayY = horizontal ? (natural.Y - displayHeight) / 2 : 0;
            var numbersX = displayX + (horizontal ? (displayWidth - numbersWidth) / 2 : 0);
            bounds[0] = new(numbersX, displayY, fieldWidth, fieldHeight);
            bounds[1] = new(numbersX + fieldWidth + separator, displayY, fieldWidth, fieldHeight);
            if (context.RightToLeft)
                (bounds[0], bounds[1]) = (bounds[1], bounds[0]);
            if (period is not null)
            {
                bounds[2] = horizontal
                    ? new((displayWidth - periodWidth) / 2, displayY + fieldHeight + periodGap, periodWidth, periodHeight)
                    : new(displayX + numbersWidth + periodGap, displayY, periodWidth, periodHeight);
                period.Vertical = !horizontal;
                period.Gap = (options.Vibrant ? horizontal ? 16 : 8 : 4) * scale;
            }
            bounds[^1] = horizontal
                ? new(displayWidth + gap, (natural.Y - dialSize) / 2, dialSize, dialSize)
                : new((natural.X - dialSize) / 2, displayHeight + gap, dialSize, dialSize);
            for (var index = 0; index < bounds.Length; index++)
            {
                var rectangle = bounds[index];
                var x = context.RightToLeft ? natural.X - rectangle.X - rectangle.Width : rectangle.X;
                bounds[index] = new(offset.X + x * scale, offset.Y + rectangle.Y * scale, rectangle.Width * scale, rectangle.Height * scale);
            }
            return size;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            Span<int> stops = stackalloc int[layout.Length];
            var enterDial = false;
            for (var index = 0; index < layout.Length; index++)
            {
                var before = ui.LayoutFocusCheckpoint;
                var bounds = layout[index] with { X = root.X + layout[index].X, Y = root.Y + layout[index].Y };
                var child = Children[index];
                ui.RenderParentDataChild(child, null, bounds, root);
                stops[index] = ui.LayoutFocusCheckpoint > before ? before : -1;
                if (index < 2 && stops[index] >= 0 && ((ClockChoiceGroup)child).KeyboardActivated)
                {
                    motion.SelectPart(index);
                    enterDial = true;
                }
            }

            var dialStop = stops[^1];
            if (dialStop >= 0)
            {
                var next = motion.Part == 0 ? stops[1] : layout.Length == 4 ? stops[2] : -1;
                ui.ConfigureDirectLayoutFocus(dialStop, forward: next, reverse: stops[motion.Part]);
                // Transfer after processing the dial so the selector key cannot also commit a tick.
                if (enterDial)
                    ui.TryFocusLayoutStop(dialStop, showFocusIndicator: true);
            }

            var context = new UiControlContext(ui);
            using var text = context.BeginTypography<UiRegularTypeface, DisplayLargeScale>();
            var colonX = layout[0].X + layout[0].Width;
            var rect = new UiRect(root.X + colonX, root.Y + layout[0].Y, MathF.Max(0, layout[1].X - colonX), layout[0].Height);
            var ink = context.Theme.ForcedColors?.CanvasText ?? Material3Theme.Colors(context.Theme).OnSurface;
            context.TypographyButtonText(":", rect, context.MeasureText(":"), ink);
        }
    }

    private sealed class ClockChoiceGroup(string label, UiBinding<string?> value, UiRadioOption[] items,
        Material3TimePickerOptions options, Func<string>? numberText = null)
        : UiRadioGroup<ClockChoiceBehavior, ClockChoicePresentation>(label, value, items)
    {
        private readonly UiRadioOption[] _labels = items;
        internal Material3TimePickerOptions Options { get; } = options;
        internal bool IsPeriod => numberText is null;
        internal bool Vertical { get; set; }
        internal float Gap { get; set; }
        internal bool KeyboardActivated { get; set; }

        protected override void RenderControl(UiImmediateContext ui)
        {
            KeyboardActivated = false;
            if (numberText?.Invoke() is { } number && _labels[0].Description != number)
            {
                _labels[0] = _labels[0] with { Description = number };
                SetItems(_labels);
            }
            base.RenderControl(ui);
        }
    }

    private readonly struct ClockChoiceBehavior : IUiRadioGroupBehavior
    {
        public static UiRadioGroupInteraction Process(UiControlContext context, string id, UiRect bounds,
            ReadOnlySpan<UiRadioOption> items, ReadOnlySpan<UiRadioOptionLayout> layouts, string? selected, UiRadioGroupInputState state)
        {
            var owner = (ClockChoiceGroup)context.PaintOwner!;
            var interaction = context.Immediate.ProcessRadioGroup(id, bounds, items, layouts, selected, state, UiButtonActivation.Release,
                rightToLeft: context.RightToLeft && owner.IsPeriod && !owner.Vertical, explicitKeyboardSelection: !owner.IsPeriod);
            owner.KeyboardActivated = state.ActivatedWithKeyboard;
            return interaction;
        }
    }

    private readonly struct ClockChoicePresentation : IUiRadioGroupPresentation
    {
        public static UiControlTypographyScope BeginText(UiControlContext context)
            => ((ClockChoiceGroup)context.PaintOwner!).IsPeriod
                ? context.BeginTypography<UiMediumTypeface, TitleMediumScale>()
                : context.BeginTypography<UiRegularTypeface, DisplayLargeScale>();

        public static UiRadioGroupLayout Measure(UiControlContext context, string label, ReadOnlySpan<UiRadioOption> items,
            Span<UiRadioOptionLayout> layouts, float width)
        {
            var owner = (ClockChoiceGroup)context.PaintOwner!;
            var size = context.ConstrainToLayout(new(width, owner.Options.Vibrant ? 120 : 80));
            if (!owner.IsPeriod)
            {
                layouts[0] = new(new(0, 0, size.X, size.Y), default, default, default,
                    items[0].Description ?? items[0].Label, null);
                return new(size, default, label);
            }
            var along = owner.Vertical ? size.Y : size.X;
            var gap = MathF.Min(owner.Gap, along);
            var extent = (along - gap) / 2;
            for (var index = 0; index < items.Length; index++)
            {
                var slot = !owner.Vertical && context.RightToLeft ? 1 - index : index;
                var position = slot * (extent + gap);
                var rect = owner.Vertical ? new UiRect(0, position, size.X, extent) : new UiRect(position, 0, extent, size.Y);
                layouts[index] = new(rect, default, default, default, items[index].Label, null);
            }
            return new(size, default, label);
        }

        public static UiRadioGroupLayout Arrange(UiControlContext context, in UiRadioGroupLayout natural,
            UiVector2 allocatedSize) => natural with { Size = allocatedSize };

        public static void PaintLabel(UiControlContext context, UiRadioGroupLayout layout, UiRect bounds) { }

        public static void PaintOption(UiControlContext context, UiRadioOptionLayout layout, bool selected, UiButtonInteraction interaction)
        {
            var owner = (ClockChoiceGroup)context.PaintOwner!;
            var options = owner.Options;
            ref readonly var palette = ref Material3Theme.Colors(context.Theme);
            var custom = options.Colors;
            var low = palette.SurfaceContainerLowest ?? palette.SurfaceContainer;
            var primaryContainer = palette.PrimaryContainer;
            var onPrimaryContainer = palette.OnPrimaryContainer;
            var (fill, ink) = owner.IsPeriod
                ? selected
                    ? (custom?.PeriodSelectorSelectedContainer ?? primaryContainer, custom?.PeriodSelectorSelectedContent ?? onPrimaryContainer)
                    : (custom?.PeriodSelectorContainer ?? low, custom?.PeriodSelectorContent ?? palette.OnSurfaceVariant ?? palette.OnSurface)
                : selected
                    ? (custom?.TimeSelectorSelectedContainer ?? (options.Vibrant ? low : primaryContainer),
                        custom?.TimeSelectorSelectedContent ?? (options.Vibrant ? palette.Primary : onPrimaryContainer))
                    : (custom?.TimeSelectorContainer ?? (options.Vibrant ? low : palette.SurfaceContainerHighest ?? palette.SurfaceContainer),
                        custom?.TimeSelectorContent ?? palette.OnSurface);
            var forced = context.Theme.ForcedColors;
            if (forced is { } system)
                (fill, ink) = selected ? (system.Highlight, system.HighlightText) : (system.Canvas, system.CanvasText);
            if (!context.IsEnabled)
                ink = forced?.GrayText ?? Material3Theme.WithOpacity(ink, .38f);
            var shape = owner.IsPeriod ? options.Shapes?.PeriodSelector : options.Shapes?.TimeField;
            var themeShapes = !owner.IsPeriod && shape is null ? Material3Theme.Shapes(context.Theme) : null;
            var themeShape = options.Vibrant ? themeShapes?.Large : themeShapes?.Small;
            var bounds = layout.Bounds;
            var size = new UiVector2(bounds.Width, bounds.Height);
            var edge = MathF.Min(bounds.Width, bounds.Height);
            var radius = owner.IsPeriod
                ? interaction.Held || selected ? 12 : edge / 2
                : options.Vibrant ? 16 : 8;
            var corners = shape?.Resolve(size, context.RightToLeft && owner.IsPeriod && !owner.Vertical)
                ?? themeShape?.Resolve(size, rightToLeft: false);
            var outline = owner.IsPeriod ? custom?.PeriodSelectorBorder : null;
            if (!owner.IsPeriod && selected && options.Vibrant)
                outline = palette.Primary;
            var surface = new UiRoundedSurfaceStyle(fill, ink, corners.HasValue ? 0 : radius, default, default, RoundBottomCorners: true,
                BorderColor: forced?.CanvasText ?? outline.GetValueOrDefault(),
                BorderWidth: forced.HasValue ? 1 : outline.HasValue ? owner.IsPeriod ? 1 : 2 : 0,
                Corners: corners, CutCorners: themeShape?.CutCorners == true);
            surface.Paint(context, bounds);
            var opacity = forced.HasValue || !context.IsEnabled ? 0 : interaction.Held ? .1f : interaction.Hovered ? .08f : 0;
            if (opacity > 0)
                (surface with { Background = Material3Theme.WithOpacity(ink, opacity) }).Paint(context, bounds);
            surface.PaintBorder(context, bounds);
            // The active period uses bold text even when the theme specifies another TitleMedium weight.
            using var periodText = owner.IsPeriod && selected
                ? context.Immediate.BeginDefaultTypography(
                    ToTextDefaults(context.Theme, Material3TextStyle.TitleMedium) with { Weight = UiTextWeight.Bold }, hasText: true)
                : default;
            var textSize = context.MeasureText(layout.Label);
            using (surface.ClipContents(context, bounds))
                context.TypographyButtonText(layout.Label, bounds, textSize, ink);
            if (interaction.FocusVisible)
                surface.PaintOutline(context, bounds, forced?.Highlight ?? palette.Secondary ?? palette.Primary, 2);
        }
    }
}
