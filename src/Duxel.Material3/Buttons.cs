using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static readonly Material3ButtonOptions ClassicButtonOptions = new() { ContentPadding = new(24, 8) };
    private static readonly Material3ButtonOptions ClassicTextButtonOptions = new() { ContentPadding = new(12, 8) };

    public static UiWidget Button(string label, Action onClick) => ActionButton<Filled>(label, onClick);
    public static UiWidget ElevatedButton(string label, Action onClick) => ActionButton<Elevated>(label, onClick);
    public static UiWidget FilledTonalButton(string label, Action onClick) => ActionButton<Tonal>(label, onClick);
    public static UiWidget OutlinedButton(string label, Action onClick) => ActionButton<Outlined>(label, onClick);
    public static UiWidget TextButton(string label, Action onClick) => ActionButton<TextOnly>(label, onClick);

    private static UiWidget ActionButton<TStyle>(string label, Action onClick) where TStyle : IActionButtonStyle
        => SizedButton<TStyle>(label, onClick, TStyle.HasFill || TStyle.HasOutline ? ClassicButtonOptions : ClassicTextButtonOptions,
            classic: true);

    private interface IActionButtonStyle
    {
        static abstract (UiColor Fill, UiColor Text, UiColor Outline) Resolve(in Material3ColorScheme palette);
        static virtual (UiColor Fill, UiColor Text, UiColor Outline) ResolveToggle(in Material3ColorScheme palette, bool selected)
            => (default, palette.Primary, default);
        static virtual Material3ButtonElevation? DefaultElevation => null;
        static virtual bool HasFill => true;
        static virtual bool HasOutline => false;
        static virtual bool HasElevation => false;
        static virtual float Minimum => 48;
        static virtual float Inset => 4;
        static virtual float IconSize => 24;
        static virtual float Radius(float height, bool held) => held ? 8 : height / 2;
    }

    private readonly struct Filled : IActionButtonStyle
    {
        public static Material3ButtonElevation? DefaultElevation => FlatButtonElevation;
        public static (UiColor, UiColor, UiColor) Resolve(in Material3ColorScheme palette)
            => (palette.Primary, palette.OnPrimary, default);
        public static (UiColor, UiColor, UiColor) ResolveToggle(in Material3ColorScheme palette, bool selected)
            => selected ? Resolve(palette) : (palette.SurfaceContainer, palette.OnSurfaceVariant ?? palette.OnSurface, default);
    }

    private readonly struct Elevated : IActionButtonStyle
    {
        public static bool HasElevation => true;
        public static Material3ButtonElevation? DefaultElevation => RaisedButtonElevation;
        public static (UiColor, UiColor, UiColor) Resolve(in Material3ColorScheme palette)
            => (palette.SurfaceContainerLow ?? palette.SurfaceContainer, palette.Primary, default);
        public static (UiColor, UiColor, UiColor) ResolveToggle(in Material3ColorScheme palette, bool selected)
            => selected ? Filled.Resolve(palette) : Resolve(palette);
    }

    private readonly struct Tonal : IActionButtonStyle
    {
        public static Material3ButtonElevation? DefaultElevation => FlatButtonElevation;
        public static (UiColor, UiColor, UiColor) Resolve(in Material3ColorScheme palette)
            => (palette.SecondaryContainer ?? palette.PrimaryContainer, palette.OnSecondaryContainer ?? palette.OnPrimaryContainer, default);
        public static (UiColor, UiColor, UiColor) ResolveToggle(in Material3ColorScheme palette, bool selected)
            => selected ? (palette.Secondary ?? palette.Primary, palette.OnSecondary ?? palette.OnPrimary, default) : Resolve(palette);
    }

    private readonly struct Outlined : IActionButtonStyle
    {
        public static bool HasFill => false;
        public static bool HasOutline => true;
        public static (UiColor, UiColor, UiColor) Resolve(in Material3ColorScheme palette)
            => (default, palette.OnSurfaceVariant ?? palette.OnSurface, palette.OutlineVariant ?? palette.Outline);
        public static (UiColor, UiColor, UiColor) ResolveToggle(in Material3ColorScheme palette, bool selected)
            => selected ? (palette.InverseSurface ?? palette.OnSurface, palette.InverseOnSurface ?? palette.Surface,
                palette.OutlineVariant ?? palette.Outline) : Resolve(palette);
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
            => context.BeginTypography<UiMediumTypeface, LabelLargeScale>(hasText);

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
        bool groupToggle = false) where TStyle : IActionButtonStyle
    {
        var theme = context.Theme;
        var colors = Material3Theme.Colors(theme);
        var (fill, label, outline) = TStyle.Resolve(colors);
        var selected = selection == true;
        var iconOnly = text.Length == 0 && !context.ButtonIcon.IsEmpty;
        var inheritsColor = iconOnly && !TStyle.HasFill && !groupToggle;
        var hasFill = TStyle.HasFill || selected && (!inheritsColor || TStyle.HasOutline);
        if (inheritsColor)
        {
            label = theme.Text;
            outline = label;
        }
        if (groupToggle)
            (fill, label, outline) = TStyle.ResolveToggle(colors, selected);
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
        var inset = ActionButtonFaceInset<TStyle>(new(bounds.Width, bounds.Height), iconOnly);
        var surface = new UiRect(bounds.X + inset.X, bounds.Y + inset.Y, bounds.Width - 2 * inset.X,
            bounds.Height - 2 * inset.Y);
        var radius = TStyle.Radius(surface.Height, interaction.Held || selected);
        var outlineWidth = TStyle.HasOutline && !selected ? 1f : 0f;
        if (theme.ForcedColors is { } forced)
        {
            var focusedFill = interaction.Held || interaction.Hovered || selected;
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
            if (TStyle.HasElevation)
                context.Frame(surface with { Y = surface.Y + 1 }, Material3Theme.WithOpacity(new(0, 0, 0), .15f),
                    default, radius, 0);
            if (context.PaintOwner is not IMaterialRippleHost)
            {
                var opacity = interaction.Held || interaction.FocusVisible ? .1f : interaction.Hovered ? .08f : 0;
                if (opacity > 0)
                    fill = hasFill ? Material3Theme.Blend(fill, label, opacity) : Material3Theme.WithOpacity(label, opacity);
            }
        }

        if (connectedCorners is { } corners)
        {
            var shape = new UiRoundedSurfaceStyle(fill, label, corners.Uniform ? corners.TopLeft : 0, default, default,
                RoundBottomCorners: true, BorderColor: outline, BorderWidth: outlineWidth, Corners: corners.Uniform ? null : corners);
            shape.Paint(context, surface);
            PaintOwnedRipple(context, surface, shape, label, interaction);
            shape.PaintBorder(context, surface);
            if (interaction.FocusVisible && MaterialRipple.UsesLegacyFocus(context))
                shape.PaintOutline(context, surface, label, 2);
        }
        else
        {
            context.Frame(surface, fill, default, radius, 0);
            PaintOwnedRipple(context, surface, radius, label, interaction);
            if (outlineWidth > 0)
                context.Frame(surface, default, outline, radius, outlineWidth);
            if (interaction.FocusVisible && MaterialRipple.UsesLegacyFocus(context))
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
