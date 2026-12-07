using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget Button(string label, Action onClick) => ActionButton<Filled>(label, onClick);
    public static UiWidget ElevatedButton(string label, Action onClick) => ActionButton<Elevated>(label, onClick);
    public static UiWidget FilledTonalButton(string label, Action onClick) => ActionButton<Tonal>(label, onClick);
    public static UiWidget OutlinedButton(string label, Action onClick) => ActionButton<Outlined>(label, onClick);
    public static UiWidget TextButton(string label, Action onClick) => ActionButton<TextOnly>(label, onClick);

    private static UiWidget ActionButton<TStyle>(string label, Action onClick) where TStyle : IActionButtonStyle
    {
        ArgumentException.ThrowIfNullOrEmpty(label);
        ArgumentNullException.ThrowIfNull(onClick);
        return new MaterialActionButton<TStyle>(label, onClick);
    }

    private sealed class MaterialActionButton<TStyle>(string label, Action onClick)
        : MaterialPressButton<ActionButtonPresentation<TStyle>>(label, onClick) where TStyle : IActionButtonStyle
    {
        internal override UiVector2? InteractiveContentOffset(UiVector2 size, bool rightToLeft)
            => ActionButtonFaceInset<TStyle>(size, Content.IconOnly);
    }

    private interface IActionButtonStyle
    {
        static abstract (UiColor Fill, UiColor Text, UiColor Outline) Resolve(in Material3ColorScheme palette);
        static virtual bool HasFill => true;
        static virtual bool HasOutline => false;
        static virtual bool HasElevation => false;
        static virtual float Minimum => 48;
        static virtual float Inset => 4;
        static virtual float IconSize => 24;
        static virtual float Radius(float height, bool held) => held ? 8 : height / 2;
        static virtual (UiColor Fill, UiColor Text)? IconToggleColors(in Material3ColorScheme palette, bool selected) => null;
    }

    private readonly struct Filled : IActionButtonStyle
    {
        public static (UiColor, UiColor, UiColor) Resolve(in Material3ColorScheme palette)
            => (palette.Primary, palette.OnPrimary, default);
        public static (UiColor, UiColor)? IconToggleColors(in Material3ColorScheme palette, bool selected)
            => selected ? (palette.Primary, palette.OnPrimary)
                : (palette.SurfaceContainer, palette.OnSurfaceVariant ?? palette.OnSurface);
    }

    private readonly struct Elevated : IActionButtonStyle
    {
        public static bool HasElevation => true;
        public static (UiColor, UiColor, UiColor) Resolve(in Material3ColorScheme palette)
            => (palette.SurfaceContainerLow ?? palette.SurfaceContainer, palette.Primary, default);
    }

    private readonly struct Tonal : IActionButtonStyle
    {
        public static (UiColor, UiColor, UiColor) Resolve(in Material3ColorScheme palette)
            => (palette.SecondaryContainer ?? palette.PrimaryContainer, palette.OnSecondaryContainer ?? palette.OnPrimaryContainer, default);
        public static (UiColor, UiColor)? IconToggleColors(in Material3ColorScheme palette, bool selected)
            => selected ? (palette.Secondary ?? palette.Primary, palette.OnSecondary ?? palette.OnPrimary)
                : (palette.SecondaryContainer ?? palette.PrimaryContainer, palette.OnSecondaryContainer ?? palette.OnPrimaryContainer);
    }

    private readonly struct Outlined : IActionButtonStyle
    {
        public static bool HasFill => false;
        public static bool HasOutline => true;
        public static (UiColor, UiColor, UiColor) Resolve(in Material3ColorScheme palette)
            => (default, palette.Primary, palette.Outline);
    }

    private readonly struct TextOnly : IActionButtonStyle
    {
        public static bool HasFill => false;
        public static (UiColor, UiColor, UiColor) Resolve(in Material3ColorScheme palette)
            => (default, palette.Primary, default);
    }

    private readonly struct ActionButtonPresentation<TStyle> : IUiButtonPresentation where TStyle : IActionButtonStyle
    {
        public static bool CanRetainMeasurement => true;
        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => context.BeginTypography<UiSemiboldTypeface, LabelLargeScale>(hasText);

        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requestedSize)
        {
            var iconWidth = context.ButtonIcon.IsEmpty ? 0 : TStyle.IconSize + 8;
            var minWidth = context.ButtonHasText ? MathF.Max(58, textSize.X + iconWidth + 48) : TStyle.Minimum;
            return new(MathF.Max(requestedSize.X, MathF.Max(TStyle.Minimum, minWidth)),
                MathF.Max(requestedSize.Y, MathF.Max(TStyle.Minimum, textSize.Y + 16)));
        }

        public static void Paint(UiControlContext context, string text, UiVector2 textSize,
            UiRect bounds, UiButtonInteraction interaction)
            => PaintButton<TStyle>(context, text, textSize, bounds, interaction, selection: null);
    }

    private static UiVector2 ActionButtonFaceInset<TStyle>(UiVector2 size, bool iconOnly)
        where TStyle : IActionButtonStyle
        => new(iconOnly ? MathF.Min(TStyle.Inset, size.X * .5f) : 0, MathF.Min(TStyle.Inset, size.Y * .5f));

    private static void PaintButton<TStyle>(UiControlContext context, string text, UiVector2 textSize,
        UiRect bounds, UiButtonInteraction interaction, bool? selection, UiCornerRadii? connectedCorners = null,
        bool connectedToggle = false, SizedActionButton<TStyle>? sizedButton = null) where TStyle : IActionButtonStyle
    {
        var theme = context.Theme;
        var colors = Material3Theme.Colors(theme);
        var external = sizedButton?.ObserveInteraction(context, interaction) ?? UiInteraction.None;
        var (fill, label, outline) = TStyle.Resolve(colors);
        var selected = selection == true;
        var iconOnly = text.Length == 0 && !context.ButtonIcon.IsEmpty;
        var inheritsColor = iconOnly && !TStyle.HasFill && !connectedToggle;
        var hasFill = TStyle.HasFill || selected && (!inheritsColor || TStyle.HasOutline);
        if (inheritsColor)
        {
            label = theme.Text;
            outline = label;
        }
        if (connectedToggle)
        {
            fill = selected ? colors.Primary : colors.SurfaceContainer;
            label = selected ? colors.OnPrimary : colors.OnSurfaceVariant ?? colors.OnSurface;
        }
        else if (iconOnly && selection.HasValue && TStyle.IconToggleColors(colors, selected) is { } toggleColors)
            (fill, label) = toggleColors;
        else if (selected && inheritsColor)
        {
            if (TStyle.HasOutline)
            {
                fill = colors.InverseSurface ?? colors.OnSurface;
                label = colors.InverseOnSurface ?? colors.Surface;
            }
            else
                label = colors.Primary;
        }
        else if (selected)
        {
            fill = colors.SecondaryContainer ?? colors.PrimaryContainer;
            label = colors.OnSecondaryContainer ?? colors.OnPrimaryContainer;
        }
        var inset = sizedButton is not null ? sizedButton.FaceInset(bounds.Height)
            : ActionButtonFaceInset<TStyle>(new(bounds.Width, bounds.Height), iconOnly);
        var surface = new UiRect(bounds.X + inset.X, bounds.Y + inset.Y, bounds.Width - 2 * inset.X,
            bounds.Height - 2 * inset.Y);
        var radius = TStyle.Radius(surface.Height, interaction.Held || selected);
        var outlineWidth = TStyle.HasOutline && !selected ? 1f : 0f;
        if (theme.ForcedColors is { } forced)
        {
            var focusedFill = interaction.Held || interaction.Hovered || selected ||
                (external & (UiInteraction.Press | UiInteraction.Hover)) != 0;
            fill = focusedFill ? forced.Highlight : forced.ButtonFace;
            label = !context.IsEnabled ? forced.GrayText : focusedFill ? forced.HighlightText : forced.ButtonText;
            outline = label;
            outlineWidth = 1;
        }
        else if (!context.IsEnabled)
        {
            fill = hasFill && !inheritsColor ? Material3Theme.WithOpacity(colors.OnSurface, iconOnly ? .10f : .12f) : default;
            label = Material3Theme.WithOpacity(inheritsColor ? new(theme.Text.Rgba | 0xff000000u) : colors.OnSurface, .38f);
            outline = inheritsColor ? label : Material3Theme.WithOpacity(colors.OnSurface, .12f);
        }
        else
        {
            if (TStyle.HasElevation && sizedButton is null)
                context.Frame(surface with { Y = surface.Y + 1 }, Material3Theme.WithOpacity(new(0, 0, 0), .15f),
                    default, radius, 0);
            if (context.PaintOwner is not IMaterialRippleHost)
            {
                var opacity = interaction.Held || interaction.FocusVisible ? .1f : interaction.Hovered ? .08f : 0;
                if (opacity > 0)
                    fill = hasFill ? Material3Theme.Blend(fill, label, opacity) : Material3Theme.WithOpacity(label, opacity);
            }
        }

        if (sizedButton is { Options: var options } && !theme.ForcedColors.HasValue)
        {
            if (options.Colors is { } custom)
            {
                fill = (context.IsEnabled ? custom.Container : custom.DisabledContainer) ?? fill;
                label = (context.IsEnabled ? custom.Content : custom.DisabledContent) ?? label;
            }
            if (options.Border is { } border)
            {
                outlineWidth = border.Width;
                outline = border.Color ?? (context.IsEnabled ? colors.Outline : Material3Theme.WithOpacity(colors.OnSurface, .12f));
            }
        }

        if (sizedButton is not null)
        {
            var pressed = context.IsEnabled && (interaction.Held || (external & UiInteraction.Press) != 0);
            var shape = sizedButton.SampleShape(context, surface, pressed) with
            { Background = fill, Foreground = label, BorderColor = outline, BorderWidth = outlineWidth };
            sizedButton.PaintElevation(context, surface, shape, interaction, external);
            shape.Paint(context, surface);
            PaintShapedButtonFeedback(context, surface, shape, label, interaction, external);
            using var shapeClip = shape.ClipContents(context, surface);
            var content = sizedButton.Options.Content;
            sizedButton.Layout.Paint(context, surface, text, content is null ? textSize : sizedButton.ContentSize,
                label, interaction, content, content is null ? default : sizedButton.ContentTypography);
            return;
        }
        if (connectedCorners is { } corners)
        {
            var shape = new UiRoundedSurfaceStyle(fill, label, corners.Uniform ? corners.TopLeft : 0, default, default,
                RoundBottomCorners: true, BorderColor: outline, BorderWidth: outlineWidth, Corners: corners.Uniform ? null : corners);
            shape.Paint(context, surface);
            PaintOwnedRipple(context, surface, shape, label, interaction);
            shape.PaintBorder(context, surface);
            if (interaction.FocusVisible)
                shape.PaintOutline(context, surface, label, 2);
        }
        else
        {
            context.Frame(surface, fill, default, radius, 0);
            PaintOwnedRipple(context, surface, radius, label, interaction);
            if (outlineWidth > 0)
                context.Frame(surface, default, outline, radius, outlineWidth);
            if (interaction.FocusVisible)
                context.FocusOutline(bounds, radius + 4);
        }
        using var clip = context.Clip(bounds);
        var icon = context.ButtonIcon;
        if (icon.IsEmpty)
        {
            context.TypographyButtonText(text, bounds, textSize, label);
            return;
        }
        var iconSize = TStyle.IconSize;
        var groupWidth = text.Length == 0 ? iconSize : iconSize + 8 + textSize.X;
        var start = bounds.X + (bounds.Width - groupWidth) / 2;
        var iconX = context.RightToLeft && text.Length > 0 ? start + textSize.X + 8 : start;
        icon.Paint(context, new(iconX, bounds.Y + (bounds.Height - iconSize) / 2, iconSize, iconSize), label, interaction);
        if (text.Length > 0)
            context.TypographyButtonText(text, new(context.RightToLeft ? start : start + iconSize + 8,
                bounds.Y, textSize.X, bounds.Height), textSize, label);
    }
}
