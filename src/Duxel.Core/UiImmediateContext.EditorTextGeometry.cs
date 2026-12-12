namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private UiTextGeometricTransform? _editorTextGeometry;
    private UiTextShapingOptions _editorShaping;
    internal bool EditorHasShaping => _editorShaping.FontFeatureSettings is not null || _editorShaping.LocaleList is not null;
    internal bool EditorUsesParagraphLayout => EditorHasShaping || UsesHintedParagraphAdvances;
    internal UiTextParagraphStyle? EditorParagraphStyle => _editorShaping.ParagraphStyle;
    internal bool EditorUsesAddressWordBreaks => _editorShaping.UseAddressWordBreaks;
    internal string? EditorLocaleList => _editorShaping.LocaleList ?? TextDefaults.LocaleList;
    private float? EditorCollapsedTextHeight => _editorTextGeometry is { ScaleX: 0 } ? 1 / _contentScale : null;
    internal bool EditorTextWraps => _editorTextGeometry is not { ScaleX: < 0 };

    private EditorTextMotionScope BeginEditorTextMotion(UiTextMotion? motion)
    {
        var scope = new EditorTextMotionScope(this, _controlTextMotion);
        _controlTextMotion = motion ?? _controlTextMotion;
        return scope;
    }

    private readonly struct EditorTextMotionScope(UiImmediateContext owner, UiTextMotion? previous) : IDisposable
    {
        public void Dispose() => owner._controlTextMotion = previous;
    }

    private EditorTextGeometryScope BeginTextEditorGeometry(UiTextGeometricTransform? transform)
    {
        var previous = _editorTextGeometry;
        transform ??= TextDefaults.TextGeometricTransform;
        _editorTextGeometry = transform is { IsIdentity: false } ? transform : null;
        return new(this, previous);
    }

    private readonly struct EditorTextGeometryScope(UiImmediateContext owner, UiTextGeometricTransform? previous) : IDisposable
    {
        public void Dispose() => owner._editorTextGeometry = previous;
    }

    private EditorShapingScope BeginEditorShaping(UiTextShapingOptions options)
    {
        var scope = new EditorShapingScope(this, _editorShaping);
        var defaults = TextDefaults;
        var paragraph = defaults.HasParagraphStyle
            ? new UiTextParagraphStyle(defaults.TextAlign, defaults.LineHeight)
            {
                TextDirection = defaults.TextDirection ?? UiTextParagraphDirection.Unspecified,
                Indent = defaults.TextIndent,
                LineHeightStyle = defaults.LineHeightStyle,
                IncludeFontPadding = defaults.IncludeFontPadding == true,
                LineWrapping = defaults.ParagraphWrapping
            } : (UiTextParagraphStyle?)null;
        if (options.ParagraphStyle is { } specified)
            paragraph = paragraph is { } inherited ? specified.WithDefaults(inherited) : specified;
        if (paragraph is { TextDirection: UiTextParagraphDirection.Unspecified, RightToLeft: null } inheritedDirection)
            paragraph = inheritedDirection with { TextDirection = new UiControlContext(this).RightToLeft
                ? UiTextParagraphDirection.ContentOrRtl : UiTextParagraphDirection.ContentOrLtr };
        _editorShaping = options with
        {
            FontFeatureSettings = options.FontFeatureSettings ?? defaults.FontFeatureSettings,
            LocaleList = options.LocaleList ?? defaults.LocaleList,
            ParagraphStyle = paragraph
        };
        return scope;
    }

    private UiInputLayout AlignEditorPlaceholder(UiInputLayout layout)
    {
        if (EditorParagraphStyle is not { } style)
            return layout;
        var (direction, resolve) = UnicodeParagraphDirection.Resolve(style.TextDirection, style.RightToLeft);
        var fallback = style.TextDirection == UiTextParagraphDirection.Content && UnicodeParagraphDirection.LocaleRightToLeft(EditorLocaleList);
        var rightToLeft = direction ?? resolve?.Invoke(layout.Options.Placeholder.AsSpan(), fallback) ?? fallback;
        var alignment = style.PhysicalAlignment(rightToLeft);
        return layout with { CenterText = alignment == UiItemHorizontalAlign.Center, AlignTextRight = alignment == UiItemHorizontalAlign.Right };
    }

    private readonly struct EditorShapingScope(UiImmediateContext owner, UiTextShapingOptions previous) : IDisposable
    {
        public void Dispose() => owner._editorShaping = previous;
    }
}
