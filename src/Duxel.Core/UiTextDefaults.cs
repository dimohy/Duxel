namespace Duxel.Core;

public enum UiTextWeight { Regular, Semibold, Bold }

/// <summary>Optional defaults for text presentations that opt in to subtree typography.</summary>
public readonly record struct UiTextDefaults(float? FontSize = null, float? LineHeight = null,
    UiTextWeight? Weight = null, UiColor? Color = null)
{
    /// <summary>Letter spacing in logical units, scaled with the text size setting.</summary>
    public float? LetterSpacing { get; init; }

    internal bool HasTypography => FontSize.HasValue || LineHeight.HasValue || Weight.HasValue || LetterSpacing.HasValue;

    internal UiTextDefaults Merge(UiTextDefaults parent) => new(FontSize ?? parent.FontSize, LineHeight ?? parent.LineHeight,
        Weight ?? parent.Weight, Color ?? parent.Color) { LetterSpacing = LetterSpacing ?? parent.LetterSpacing };

    internal UiTextDefaults Validate()
    {
        if (FontSize is { } size && (!float.IsFinite(size) || size <= 0) ||
            LineHeight is { } height && (!float.IsFinite(height) || height <= 0) ||
            Weight is { } weight && !Enum.IsDefined(weight) ||
            LetterSpacing is { } spacing && !float.IsFinite(spacing))
            throw new ArgumentOutOfRangeException(nameof(UiTextDefaults));
        return this;
    }
}

/// <summary>Merges typography defaults for measurement and rendering, then restores the parent defaults.</summary>
public sealed class UiTextDefaultsProvider : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>
{
    public UiTextDefaultsProvider(UiWidget child, UiTextDefaults defaults) : base(child) => Defaults = defaults.Validate();

    public UiTextDefaults Defaults { get; }

    protected override UiVector2 MeasureContent(UiControlContext context)
    {
        using var scope = context.BeginTextDefaults(Defaults);
        return base.MeasureContent(context);
    }

    protected override void RenderControl(UiImmediateContext ui)
    {
        using var scope = ui.BeginTextDefaults(Defaults);
        base.RenderControl(ui);
    }
}

internal readonly struct UiTextDefaultsScope(UiImmediateContext owner, UiTextDefaults previous) : IDisposable
{
    public void Dispose() => owner.TextDefaults = previous;
}

public readonly partial struct UiControlContext
{
    internal UiTextDefaultsScope BeginTextDefaults(UiTextDefaults defaults) => _ui.BeginTextDefaults(defaults);

    public UiTextDefaults TextDefaults => _ui.TextDefaults;

    public void TextAtSize(string text, float size, UiColor? color = null)
    {
        _ui.PushFontSize(size);
        try { UiContextTextPresentation.Render(this, text, color); }
        finally { _ui.PopFontSize(); }
    }

    public UiVector2 MeasureTypography(string text, UiTextDefaults style)
    {
        using var scope = _ui.BeginDefaultTypography(style, text.Length > 0);
        return text.Length == 0 ? new(0, scope.LineHeight) : _ui.MeasureControlTextBlock(_ui.WrapControlText(text)).Size;
    }

    public void TypographyWrapped(string text, UiTextDefaults style, UiColor? color = null)
    {
        using var scope = _ui.BeginDefaultTypography(style, text.Length > 0);
        if (text.Length == 0)
        {
            _ui.PlaceControlText(new(0, scope.LineHeight));
            return;
        }
        var block = _ui.MeasureControlTextBlock(_ui.WrapControlText(text));
        var layout = PlaceText(block.Size);
        if (layout.Visible)
            TypographyTextBlock(block, new(layout.Position.X, layout.Position.Y, layout.Size.X, layout.Size.Y),
                color ?? style.Color ?? Theme.Text);
    }
}

public sealed partial class UiImmediateContext
{
    internal UiTextDefaults TextDefaults { get; set; }

    internal UiTextDefaultsScope BeginTextDefaults(UiTextDefaults defaults)
    {
        var previous = TextDefaults;
        TextDefaults = defaults.Merge(previous);
        return new(this, previous);
    }

    internal UiControlTypographyScope BeginDefaultTypography(UiTextDefaults style, bool hasText)
        => BeginControlTypographyCore(style.FontSize ?? 14, style.LineHeight ?? 20, style.LetterSpacing ?? 0, hasText, 1,
            style.Weight switch
            {
                UiTextWeight.Semibold => UiSemiboldTypeface.Select,
                UiTextWeight.Bold => UiBoldTypeface.Select,
                _ => UiRegularTypeface.Select
            });
}
