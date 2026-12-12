using Duxel.Core;

namespace Duxel.Material3;

public enum Material3TextFieldColorStyle { Standard, Tonal }

/// <summary>Optional color overrides for one text field state.</summary>
[UiDslOptions]
public sealed record Material3TextFieldStateColors(UiColor? Text = null, UiColor? Container = null,
    UiColor? Indicator = null, UiColor? Label = null, UiColor? Placeholder = null, UiColor? LeadingIcon = null,
    UiColor? TrailingIcon = null, UiColor? SupportingText = null, UiColor? Prefix = null, UiColor? Suffix = null);

/// <summary>State-specific text field colors. Unspecified entries use the active Material theme.</summary>
[UiDslOptions]
public sealed record Material3TextFieldColors(Material3TextFieldStateColors? Focused = null,
    Material3TextFieldStateColors? Unfocused = null, Material3TextFieldStateColors? Disabled = null,
    Material3TextFieldStateColors? Error = null, UiColor? Cursor = null, UiColor? ErrorCursor = null,
    UiColor? SelectionBackground = null)
{
    [UiDslOptions]
    public UiColor? SelectionHandle { get; init; }
}

public static partial class Material
{
    private readonly record struct FieldInk(FieldColors Chrome, UiInputTextPaint Text, UiColor Placeholder,
        UiColor LeadingIcon, UiColor TrailingIcon, UiColor Supporting, UiColor Prefix, UiColor Suffix);

    private static FieldInk ResolveFieldInk(in UiTheme theme, Material3TextFieldOptions options, bool filled,
        bool enabled, bool focused, bool invalid)
    {
        if (theme.ForcedColors is { } forced)
        {
            var ink = enabled ? forced.CanvasText : forced.GrayText;
            return new(new(ink, focused ? forced.Highlight : ink, forced.Canvas),
                new(ink, forced.Highlight, forced.Highlight) { Typography = true }, ink, ink, ink, ink, ink, ink);
        }

        ref readonly var colors = ref Material3Theme.Colors(theme);
        var tonal = options.ColorStyle == Material3TextFieldColorStyle.Tonal;
        var primary = colors.Primary;
        var error = colors.Error ?? primary;
        var secondary = colors.OnSurfaceVariant ?? colors.OnSurface;
        var onBackground = colors.OnBackground ?? colors.OnSurface;
        var text = tonal && (focused || invalid) && enabled ? onBackground : colors.OnSurface;
        var container = filled ? colors.SurfaceContainerHighest ?? colors.SurfaceContainer : default;
        var border = focused ? primary : filled ? secondary : colors.Outline;
        if (tonal)
        {
            container = filled ? colors.SurfaceContainer : colors.OnPrimary;
            border = filled ? default : colors.OutlineVariant ?? colors.Outline;
        }
        var label = !tonal && focused ? primary : secondary;
        var leading = secondary;
        var trailing = secondary;
        var hint = secondary;
        var supporting = tonal ? onBackground : secondary;
        var affix = tonal && focused && !invalid ? onBackground : secondary;

        // TextFieldDefaults and OutlinedTextFieldDefaults resolve disabled, error, focus and rest in that order.
        if (!enabled)
        {
            text = WithFieldAlpha(colors.OnSurface, 97);
            if (tonal)
            {
                container = WithFieldAlpha(container, 97);
                label = leading = trailing = hint = affix = WithFieldAlpha(secondary, 97);
                supporting = WithFieldAlpha(onBackground, 97);
            }
            else
            {
                border = WithFieldAlpha(colors.OnSurface, filled ? (byte)97 : (byte)31);
                label = leading = trailing = hint = supporting = text;
                affix = WithFieldAlpha(secondary, 97);
            }
        }
        else if (invalid)
        {
            label = trailing = supporting = error;
            if (tonal)
                container = colors.ErrorContainer ?? container;
            if (!tonal || !filled)
                border = error;
        }

        var palette = options.Colors;
        var state = !enabled ? palette?.Disabled : invalid ? palette?.Error : focused ? palette?.Focused : palette?.Unfocused;
        return new(new(state?.Label ?? label, state?.Indicator ?? border, state?.Container ?? container),
            new(state?.Text ?? text, palette?.SelectionBackground ?? Material3Theme.SelectionBackground(primary),
                (invalid ? palette?.ErrorCursor ?? error : palette?.Cursor ?? primary)) { Typography = true },
            state?.Placeholder ?? hint, state?.LeadingIcon ?? leading, state?.TrailingIcon ?? trailing,
            state?.SupportingText ?? supporting, state?.Prefix ?? affix, state?.Suffix ?? affix);
    }

    private static UiColor WithFieldAlpha(UiColor color, byte alpha)
        => new((color.Rgba & 0x00FFFFFF) | ((uint)alpha << 24));
}
