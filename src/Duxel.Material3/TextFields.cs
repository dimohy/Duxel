using Duxel.Core;

namespace Duxel.Material3;

public enum Material3TextFieldLabelPosition
{
    Default, Inside, Cutout, Above,
    /// <summary>Hides the visual label while retaining the field's accessible name.</summary>
    None,
}
public enum Material3TextFieldLabelAlignment { Start, Center, End }

[UiDslOptions]
public sealed record Material3TextFieldLineLimits(int MinLines = 1, int? MaxLines = null);

/// <summary>Insets from the editor to the container or its icon slots, in logical reading order.</summary>
[UiDslOptions]
public sealed record Material3TextFieldPadding(float Start = 16, float? Top = null, float End = 16, float? Bottom = null)
{
    internal void Validate()
    {
        var top = Top ?? 0;
        var bottom = Bottom ?? 0;
        if (!float.IsFinite(Start + End) || !float.IsFinite(top + bottom) ||
            Start < 0 || End < 0 || top < 0 || bottom < 0)
            throw new ArgumentOutOfRangeException(nameof(Material3TextFieldPadding), "Text field insets must be finite and nonnegative.");
    }
}

[UiDslOptions]
public sealed record Material3TextToolbarLabels(string Name = "Text editing", string Cut = "Cut",
    string Copy = "Copy", string Paste = "Paste", string SelectAll = "Select all", string Autofill = "Autofill")
{
    [UiDslOptions] public string TextActions { get; init; } = "Text actions";
}

public enum Material3AutofillGradientKind { Linear, Radial, Sweep }

/// <summary>A gradient highlight measured in the original input surface.</summary>
/// <param name="CenterX">Horizontal offset from the left edge. Defaults to the horizontal center.</param>
/// <param name="CenterY">Vertical offset from the top edge. Defaults to the vertical center.</param>
/// <param name="Radius">Radial radius. Defaults to half the shorter field dimension.</param>
/// <param name="StartX">Local horizontal coordinate of the linear start. Defaults to zero.</param>
/// <param name="StartY">Local vertical coordinate of the linear start. Defaults to zero.</param>
/// <param name="EndX">Local horizontal coordinate of the linear end. Defaults to field width, or zero for a vertical gradient.</param>
/// <param name="EndY">Local vertical coordinate of the linear end. Defaults to zero, or field height for a vertical gradient.</param>
/// <param name="Stops">Optional color stops in place of the three legacy colors. Omit every position for evenly spaced colors.</param>
[UiDslOptions]
public sealed record Material3AutofillGradient(UiColor StartColor = default, UiColor MiddleColor = default, UiColor EndColor = default,
    float MiddlePosition = .5f, bool Vertical = false, Material3AutofillGradientKind Kind = Material3AutofillGradientKind.Linear,
    float? CenterX = null, float? CenterY = null, float? Radius = null,
    float? StartX = null, float? StartY = null, float? EndX = null, float? EndY = null,
    UiGradientTileMode TileMode = UiGradientTileMode.Clamp, UiGradientStop[]? Stops = null)
{
    internal void Validate()
    {
        if (!Enum.IsDefined(Kind))
            throw new ArgumentOutOfRangeException(nameof(Kind));
        if (!Enum.IsDefined(TileMode))
            throw new ArgumentOutOfRangeException(nameof(TileMode));
        if (Stops is null && (!float.IsFinite(MiddlePosition) || MiddlePosition <= 0 || MiddlePosition >= 1))
            throw new ArgumentOutOfRangeException(nameof(MiddlePosition), "The autofill gradient middle stop must lie between its endpoints.");
        if (Kind == Material3AutofillGradientKind.Linear && (CenterX.HasValue || CenterY.HasValue)
            || Kind != Material3AutofillGradientKind.Linear && Vertical
            || Kind != Material3AutofillGradientKind.Radial && Radius.HasValue)
            throw new ArgumentException("Vertical is for linear gradients, center offsets are for radial and sweep gradients, and radius is for radial gradients.");
        if (CenterX is { } x && !float.IsFinite(x) || CenterY is { } y && !float.IsFinite(y))
            throw new ArgumentException("The gradient center must have finite offsets.");
        if (Radius is { } radius && (!float.IsFinite(radius) || radius <= 0))
            throw new ArgumentOutOfRangeException(nameof(Radius));
        if (Kind != Material3AutofillGradientKind.Linear && (StartX.HasValue || StartY.HasValue || EndX.HasValue || EndY.HasValue))
            throw new ArgumentException("Start and end coordinates are for linear gradients.");
        if (!float.IsFinite(StartX ?? 0) || !float.IsFinite(StartY ?? 0)
            || !float.IsFinite(EndX ?? 0) || !float.IsFinite(EndY ?? 0))
            throw new ArgumentException("The gradient endpoints must be finite.");
        if (Kind == Material3AutofillGradientKind.Sweep && TileMode != UiGradientTileMode.Clamp)
            throw new ArgumentException("A sweep already covers a full turn and does not take a tile mode.");
    }

    internal UiColor CoincidentEndpointsColor(UiGradientStops? stops)
    {
        if (TileMode == UiGradientTileMode.Decal) return default;
        if (TileMode == UiGradientTileMode.Clamp) return stops?.LastColor ?? EndColor;
        if (stops is not null) return stops.AverageColor();

        // Average the two interpolated intervals by their lengths when the period vanishes.
        byte Channel(int shift)
        {
            var first = StartColor.Rgba >> shift & 255u;
            var middle = MiddleColor.Rgba >> shift & 255u;
            var last = EndColor.Rgba >> shift & 255u;
            return (byte)MathF.Round((first * MiddlePosition + middle + last * (1 - MiddlePosition)) * .5f);
        }
        return new(Channel(0), Channel(8), Channel(16), Channel(24));
    }

    internal void Paint(UiControlContext context, UiRect field, UiRect bounds, float radius, UiGradientStops? stops)
    {
        var center = Center(field);
        switch (Kind)
        {
            case Material3AutofillGradientKind.Radial:
                context.RadialGradient(bounds, new UiRadialGradient(center, RadialRadius(field),
                    StartColor, MiddleColor, EndColor, MiddlePosition) { TileMode = TileMode, Stops = stops }, radius);
                break;
            case Material3AutofillGradientKind.Sweep:
                context.SweepGradient(bounds, new(center, StartColor, MiddleColor, EndColor, MiddlePosition) { Stops = stops }, radius);
                break;
            default:
                var (start, end) = Line(field);
                if (start == end)
                {
                    var fill = CoincidentEndpointsColor(stops);
                    if (fill.Rgba >> 24 != 0) context.Frame(bounds, fill, default, radius, 0);
                    break;
                }
                context.LinearGradient(bounds, new UiLinearGradient(start, end, StartColor, MiddleColor, EndColor, MiddlePosition)
                    { TileMode = TileMode, Stops = stops }, radius);
                break;
        }
    }

    internal UiBrushStackLayer ResolveLayer(UiRect field, UiGradientStops? stops, UiBrushBlendMode blendMode)
    {
        switch (Kind)
        {
            case Material3AutofillGradientKind.Radial:
                return new(StartColor, MiddleColor, EndColor, blendMode, UiRectGeometryVariant.RadialGradient,
                    Center(field), new(RadialRadius(field), 0), MiddlePosition, TileMode, stops);
            case Material3AutofillGradientKind.Sweep:
                return new(StartColor, MiddleColor, EndColor, blendMode, UiRectGeometryVariant.SweepGradient,
                    Center(field), default, MiddlePosition, TileMode, stops);
            default:
                var (start, end) = Line(field);
                if (start == end)
                    return new(CoincidentEndpointsColor(stops), default, default, blendMode);
                var direction = new UiVector2(end.X - start.X, end.Y - start.Y);
                var lengthSquared = direction.X * direction.X + direction.Y * direction.Y;
                if (!float.IsFinite(lengthSquared) || lengthSquared == 0)
                    throw new ArgumentOutOfRangeException(nameof(field), "Gradient endpoints must define a finite nonzero line.");
                return new(StartColor, MiddleColor, EndColor, blendMode, UiRectGeometryVariant.LinearGradient,
                    start, direction, MiddlePosition, TileMode, stops);
        }
    }

    private UiVector2 Center(UiRect field) => new(field.X + (CenterX ?? field.Width / 2), field.Y + (CenterY ?? field.Height / 2));

    private float RadialRadius(UiRect field) => Radius ?? MathF.Min(field.Width, field.Height) / 2;

    private (UiVector2 Start, UiVector2 End) Line(UiRect field) =>
        (new(field.X + (StartX ?? 0), field.Y + (StartY ?? 0)),
            new(field.X + (EndX ?? (Vertical ? 0 : field.Width)), field.Y + (EndY ?? (Vertical ? field.Height : 0))));
}

/// <summary>Decorations and floating label placement for a Material text field.</summary>
[UiDslOptions]
public sealed record Material3TextFieldOptions(
    string? Prefix = null, string? Suffix = null,
    Material3Symbol? LeadingIcon = null, Material3Symbol? TrailingIcon = null,
    Material3TextFieldLabelPosition LabelPosition = Material3TextFieldLabelPosition.Default,
    Material3TextFieldLabelAlignment ExpandedLabelAlignment = Material3TextFieldLabelAlignment.Start,
    Material3TextFieldLabelAlignment MinimizedLabelAlignment = Material3TextFieldLabelAlignment.Start,
    bool AlwaysMinimized = false, bool ReducedMotion = false, Material3TextFieldLineLimits? LineLimits = null,
    UiTextObfuscationMode ObfuscationMode = UiTextObfuscationMode.System, string? ObfuscationCharacter = null,
    UiTextInputRules? InputRules = null, UiTextDisplayGrouping? DisplayGrouping = null,
    Material3TextFieldColors? Colors = null, UiBinding<bool>? InvalidState = null,
    Material3TextFieldColorStyle ColorStyle = Material3TextFieldColorStyle.Standard,
    Material3TextToolbarLabels? ToolbarLabels = null, string? AutofillHint = null, UiColor? AutofillHighlightColor = null,
    Material3AutofillGradient? AutofillHighlightGradient = null, Material3AutofillBrush? AutofillHighlightBrush = null)
{
    /// <summary>In RevealLastTyped mode, uses Android's single UTF-16 unit rule, including pastes.</summary>
    [UiDslOptions]
    public bool AndroidLastTypedReveal { get; init; }
    [UiDslOptions]
    public string? AutofillSuggestionLabel { get; init; }
    [UiDslOptions]
    public bool GeneratePassword { get; init; }
    [UiDslOptions]
    public Material3PasswordReviewOptions? PasswordReview { get; init; }
    [UiDslOptions]
    public bool Enabled { get; init; } = true;
    [UiDslOptions]
    public UiBinding<bool>? EnabledState { get; init; }
    /// <summary>Controls the horizontal viewport for one line or the vertical viewport for multiple lines.</summary>
    [UiDslOptions]
    public UiTextScrollState? ScrollState { get; init; }
    /// <summary>Provides owned content below the editor in place of supporting text.</summary>
    [UiDslOptions] public UiWidget? SupportingContent { get; init; }
    /// <summary>Provides a visual label widget. The field's label string supplies its accessible name.</summary>
    [UiDslOptions] public UiWidget? LabelContent { get; init; }
    /// <summary>Reports label progress from 0 to 1.</summary>
    [UiDslOptions] public UiBinding<float>? LabelMinimizedProgress { get; init; }
    /// <summary>Provides a decorative hint for an empty editor. The plain placeholder can still name the hint for accessibility.</summary>
    [UiDslOptions] public UiWidget? PlaceholderContent { get; init; }
    /// <summary>Provides a decorative widget at the logical start of the editor in place of the text prefix.</summary>
    [UiDslOptions] public UiWidget? PrefixContent { get; init; }
    /// <summary>Provides a decorative widget at the logical end of the editor in place of the text suffix.</summary>
    [UiDslOptions] public UiWidget? SuffixContent { get; init; }
    [UiDslOptions] public Material3TextFieldPadding? ContentPadding { get; init; }
    [UiDslOptions] public Material3SurfaceCorners? Corners { get; init; }
    [UiDslOptions] public bool CutCorners { get; init; }
    [UiDslOptions] public Material3SurfacePolygon? Polygon { get; init; }
    /// <summary>Shares editor hover, press and focus. External focus can preview the focused appearance.</summary>
    [UiDslOptions] public UiInteractionSource? InteractionSource { get; init; }
    [UiDslOptions] public UiTextKeyboardOptions? KeyboardOptions { get; init; }
    /// <summary>Styles entered text. Label, hint and affix typography still use the active theme.</summary>
    [UiDslOptions] public Material3TextFieldTextStyle? TextStyle { get; init; }
    /// <summary>Receives snapshots of the displayed text layout.</summary>
    [UiDslOptions] public UiTextInputLayoutState? TextLayoutState { get; init; }
    /// <summary>Runs after the new layout is published to <see cref="TextLayoutState"/>.</summary>
    [UiDslOptions] public Action? OnTextLayout { get; init; }
    public UiTextInputTransformation? InputTransformation { get; init; }
    [UiDslOptions] public UiTextDisplayTransformation? DisplayTransformation { get; init; }
    [UiDslOptions] public UiTextDisplayStyling? DisplayStyling { get; init; }
    [UiDslOptions] public UiTextDisplayParagraphStyling? DisplayParagraphStyling { get; init; }
}

public static partial class Material
{
    public static UiWidget OutlinedTextField(string label, UiBinding<string> value, int maxLength = 1024,
        float width = 0, string? placeholder = null, string? supportingText = null, bool invalid = false, bool readOnly = false)
        => CreateTextField<OutlinedField>(label, value, maxLength, width, placeholder, supportingText, invalid, readOnly);

    public static UiWidget TextField(string label, UiBinding<string> value, int maxLength = 1024,
        float width = 0, string? placeholder = null, string? supportingText = null, bool invalid = false, bool readOnly = false)
        => CreateTextField<FilledField>(label, value, maxLength, width, placeholder, supportingText, invalid, readOnly);

    public static UiWidget SecureTextField(string label, UiBinding<string> value, int maxLength = 1024,
        float width = 0, string? placeholder = null, string? supportingText = null, bool invalid = false, bool readOnly = false)
        => CreateTextField<FilledField>(label, value, maxLength, width, placeholder, supportingText, invalid, readOnly, obscured: true);

    public static UiWidget OutlinedSecureTextField(string label, UiBinding<string> value, int maxLength = 1024,
        float width = 0, string? placeholder = null, string? supportingText = null, bool invalid = false, bool readOnly = false)
        => CreateTextField<OutlinedField>(label, value, maxLength, width, placeholder, supportingText, invalid, readOnly, obscured: true);

    public static UiWidget OutlinedTextField(string label, UiBinding<string> value, Material3TextFieldOptions options,
        int maxLength = 1024, float width = 0, string? placeholder = null, string? supportingText = null, bool invalid = false,
        bool readOnly = false, UiWidget? leadingContent = null, UiWidget? trailingContent = null)
        => CreateTextField<OutlinedField>(label, value, maxLength, width, placeholder, supportingText, invalid, readOnly,
            options: options ?? throw new ArgumentNullException(nameof(options)), leadingContent: leadingContent, trailingContent: trailingContent);

    public static UiWidget TextField(string label, UiBinding<string> value, Material3TextFieldOptions options,
        int maxLength = 1024, float width = 0, string? placeholder = null, string? supportingText = null, bool invalid = false,
        bool readOnly = false, UiWidget? leadingContent = null, UiWidget? trailingContent = null)
        => CreateTextField<FilledField>(label, value, maxLength, width, placeholder, supportingText, invalid, readOnly,
            options: options ?? throw new ArgumentNullException(nameof(options)), leadingContent: leadingContent, trailingContent: trailingContent);

    public static UiWidget SecureTextField(string label, UiBinding<string> value, Material3TextFieldOptions options,
        int maxLength = 1024, float width = 0, string? placeholder = null, string? supportingText = null, bool invalid = false,
        bool readOnly = false, UiWidget? leadingContent = null, UiWidget? trailingContent = null, UiBinding<bool>? showText = null)
        => CreateTextField<FilledField>(label, value, maxLength, width, placeholder, supportingText, invalid, readOnly,
            obscured: true, options: options ?? throw new ArgumentNullException(nameof(options)), leadingContent: leadingContent,
            trailingContent: trailingContent, showText: showText);

    public static UiWidget OutlinedSecureTextField(string label, UiBinding<string> value, Material3TextFieldOptions options,
        int maxLength = 1024, float width = 0, string? placeholder = null, string? supportingText = null, bool invalid = false,
        bool readOnly = false, UiWidget? leadingContent = null, UiWidget? trailingContent = null, UiBinding<bool>? showText = null)
        => CreateTextField<OutlinedField>(label, value, maxLength, width, placeholder, supportingText, invalid, readOnly,
            obscured: true, options: options ?? throw new ArgumentNullException(nameof(options)), leadingContent: leadingContent,
            trailingContent: trailingContent, showText: showText);

    private const float FieldSlotSize = 48;
    private const float FieldEditableMinimum = 36;
    private const float FieldPadding = 16;
    private const float AboveLabelPadding = 4;
    private const float AffixGap = 2;
    private static readonly Material3TextFieldOptions DefaultFieldOptions = new();
    private static readonly Material3TextToolbarLabels DefaultToolbarLabels = new();
    private static readonly UiTextKeyboardOptions DefaultMaterialKeyboardOptions = new() { ShowKeyboardOnFocus = true };

    private static UiTextKeyboardOptions MaterialKeyboardOptions(UiTextKeyboardOptions? options) => options switch
    {
        null => DefaultMaterialKeyboardOptions,
        { ShowKeyboardOnFocus: null } => options with { ShowKeyboardOnFocus = true },
        _ => options
    };

    private static UiWidget CreateTextField<TStyle>(string label, UiBinding<string> value, int maxLength,
        float width, string? placeholder, string? supportingText, bool invalid, bool readOnly, bool obscured = false,
        Material3TextFieldOptions? options = null, UiWidget? leadingContent = null, UiWidget? trailingContent = null,
        UiBinding<bool>? showText = null)
        where TStyle : IFieldStyle
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        if (options is { } decoration)
        {
            decoration.TextStyle?.ToDefaults().Validate();
            if (!Enum.IsDefined(decoration.LabelPosition) || !Enum.IsDefined(decoration.ExpandedLabelAlignment)
                || !Enum.IsDefined(decoration.MinimizedLabelAlignment) || !Enum.IsDefined(decoration.ObfuscationMode)
                || !Enum.IsDefined(decoration.ColorStyle))
                throw new ArgumentOutOfRangeException(nameof(options));
            if (leadingContent is not null && decoration.LeadingIcon.HasValue
                || trailingContent is not null && decoration.TrailingIcon.HasValue)
                throw new ArgumentException("Choose an icon or an owned widget for each field slot.", nameof(options));
            if (decoration.SupportingContent is not null && !string.IsNullOrEmpty(supportingText))
                throw new ArgumentException("Provide supporting text or supporting content.", nameof(options));
            if (decoration.SupportingContent is not null || decoration.LabelContent is not null || decoration.PlaceholderContent is not null
                || decoration.PrefixContent is not null || decoration.SuffixContent is not null)
            {
                var children = new HashSet<UiWidget>(ReferenceEqualityComparer.Instance);
                foreach (var child in new[] { leadingContent, trailingContent, decoration.SupportingContent,
                    decoration.LabelContent, decoration.PlaceholderContent, decoration.PrefixContent, decoration.SuffixContent })
                    if (child is not null && !children.Add(child))
                        throw new ArgumentException("Each input slot requires its own widget instance.", nameof(options));
            }
            ValidateAffix(decoration.Prefix, nameof(decoration.Prefix));
            ValidateAffix(decoration.Suffix, nameof(decoration.Suffix));
            decoration.ContentPadding?.Validate();
            decoration.Corners?.Validate();
            if (decoration.Polygon is not null && (decoration.Corners is not null || decoration.CutCorners))
                throw new ArgumentException("Specify either field corners or a polygon.", nameof(options));
            if (decoration.AutofillHint is not null)
                ArgumentException.ThrowIfNullOrWhiteSpace(decoration.AutofillHint);
            decoration.AutofillHighlightGradient?.Validate();
            if (decoration.ToolbarLabels is { } labels)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(labels.Name);
                ArgumentException.ThrowIfNullOrWhiteSpace(labels.Cut);
                ArgumentException.ThrowIfNullOrWhiteSpace(labels.Copy);
                ArgumentException.ThrowIfNullOrWhiteSpace(labels.Paste);
                ArgumentException.ThrowIfNullOrWhiteSpace(labels.SelectAll);
                ArgumentException.ThrowIfNullOrWhiteSpace(labels.Autofill);
            }
            if (obscured && (decoration.DisplayGrouping is not null || decoration.DisplayTransformation is not null ||
                decoration.DisplayStyling is not null || decoration.DisplayParagraphStyling is not null))
                throw new ArgumentException("Secure inputs use their own visual projection.", nameof(options));
            if (!obscured && (decoration.ObfuscationMode != UiTextObfuscationMode.System ||
                decoration.ObfuscationCharacter is not null || decoration.AndroidLastTypedReveal))
                throw new ArgumentException("Obfuscation settings are for secure text fields.", nameof(options));
            if (decoration.GeneratePassword && !obscured)
                throw new ArgumentException("Password generation is for secure text fields.", nameof(options));
            if (decoration.PasswordReview is { } reviewOptions)
            {
                if (!decoration.GeneratePassword)
                    throw new ArgumentException("A password review requires password generation.", nameof(options));
                ArgumentException.ThrowIfNullOrWhiteSpace(reviewOptions.Title);
                ArgumentException.ThrowIfNullOrWhiteSpace(reviewOptions.PasswordLabel);
                ArgumentException.ThrowIfNullOrWhiteSpace(reviewOptions.AcceptLabel);
                ArgumentException.ThrowIfNullOrWhiteSpace(reviewOptions.CancelLabel);
                ArgumentException.ThrowIfNullOrWhiteSpace(reviewOptions.CloseLabel);
            }
            if (decoration.ObfuscationCharacter is { } mask
                && (mask.Length != 1 || !UiTextEditBuffer.IsObfuscationCharacter(mask[0])))
                throw new ArgumentException("Use one printable, non-combining BMP character for the input mask.", nameof(options));
        }
        var fieldOptions = options ?? DefaultFieldOptions;
        var hasMovingInsideLabel = !fieldOptions.AlwaysMinimized
            && TextFieldPresentation<TStyle>.LabelPosition(fieldOptions) == Material3TextFieldLabelPosition.Inside
            && (label.Length != 0 || fieldOptions.LabelContent is not null);
        var presentation = new FieldDecoration(fieldOptions, hasMovingInsideLabel);
        var review = options?.PasswordReview is not null ? new UiPasswordGenerationReview() : null;
        UiInputSlot? before = leadingContent is null ? null : new("material.leading", leadingContent, new(FieldSlotSize, FieldSlotSize));
        UiInputSlot? after = trailingContent is null ? null : new("material.trailing", trailingContent, new(FieldSlotSize, FieldSlotSize));
        UiWidget field;
        if (options?.LineLimits is { } limits)
        {
            if (obscured)
                throw new ArgumentException("Secure Material text fields accept a single line.", nameof(options));
            if (limits.MinLines < 1 || limits.MaxLines < limits.MinLines)
                throw new ArgumentOutOfRangeException(nameof(options), "Text fields require 1 <= MinLines <= MaxLines.");
            var multiline = new MaterialMultilineInput<TStyle>(label, value, maxLength, width, presentation)
            {
                InteractionSource = options.InteractionSource,
                Options = new()
                {
                    Flags = readOnly ? UiInputTextFlags.ReadOnly : UiInputTextFlags.None,
                    Invalid = invalid,
                    ValidationState = options.InvalidState,
                    Placeholder = placeholder,
                    InputRules = options.InputRules,
                    AutofillHint = options.AutofillHint,
                    AutofillSuggestionLabel = options.AutofillSuggestionLabel,
                    InputTransformation = options.InputTransformation,
                    DisplayGrouping = options.DisplayGrouping,
                    DisplayTransformation = options.DisplayTransformation,
                    DisplayStyling = options.DisplayStyling,
                    DisplayParagraphStyling = options.DisplayParagraphStyling,
                    ScrollState = options.ScrollState,
                    KeyboardOptions = MaterialKeyboardOptions(options.KeyboardOptions),
                    TextGeometricTransform = options.TextStyle?.TextGeometricTransform,
                    Shaping = options.TextStyle?.CreateShaping() ?? new() { UseAddressWordBreaks = true },
                    LayoutObserver = presentation.LayoutObserver,
                    PreserveLineBreaks = true,
                    PublishDisplayText = true,
                    TouchSelectionHandles = true,
                    UseParagraphCaretNavigation = true,
                    PresentationData = presentation,
                },
            };
            presentation.OwnInlineContent(multiline);
            multiline.SetSlots(before, after);
            field = multiline;
        }
        else
        {
            var single = CreateEditableField<TStyle>(label, value, maxLength, width, placeholder, invalid, readOnly,
                obscured, presentation, showText, review);
            presentation.OwnInlineContent(single);
            if (before.HasValue || after.HasValue)
                single.SetSlots(before, after);
            field = single;
        }
        var support = options?.SupportingContent;
        if (support is null && !string.IsNullOrEmpty(supportingText))
            support = new FieldSupportingText(supportingText, presentation);
        if (support is not null)
            field = new FieldWithSupportingContent(field, support, presentation);
        if (review is not null)
            field = WithPasswordReview(field, review, options!.PasswordReview!, options.ReducedMotion);
        return options is { Enabled: false } or { EnabledState: not null }
            ? new FieldEnabledScope(field, options)
            : field;
    }

    private sealed class FieldEnabledScope(UiWidget field, Material3TextFieldOptions options)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(field)
    {
        internal override bool AllowsVisualOverflow => base.AllowsVisualOverflow || Child.AllowsVisualOverflow;

        protected override void RenderControl(UiImmediateContext ui)
        {
            ui.BeginDisabled(!options.Enabled || options.EnabledState?.Value == false);
            try
            {
                ui.RenderContainer<UiPlainContainerPresentation>(Child, GetLayout(new(ui), render: true), preserveChildOverflow: true);
            }
            finally { ui.EndDisabled(); }
        }
    }

    private static UiInput<UiFluentTextInputBehavior, TextFieldPresentation<TStyle>> CreateEditableField<TStyle>(
        string label, UiBinding<string> value, int maxLength, float width, string? placeholder, bool invalid,
        bool readOnly, bool obscured, FieldDecoration decoration, UiBinding<bool>? showText = null,
        UiPasswordGenerationReview? review = null) where TStyle : IFieldStyle
        => new MaterialSingleLineInput<TStyle>(label, value, maxLength, width, decoration)
        {
            InteractionSource = decoration.Options.InteractionSource,
            Options = new(readOnly ? UiInputTextFlags.ReadOnly : UiInputTextFlags.None, placeholder, invalid)
            {
                ObscuredText = obscured,
                ObfuscationMode = decoration.Options.ObfuscationMode,
                ObfuscationCharacter = decoration.Options.ObfuscationCharacter is { } mask ? mask[0] : null,
                AndroidLastTypedReveal = decoration.Options.AndroidLastTypedReveal,
                ShowSecureText = showText,
                InputRules = decoration.Options.InputRules,
                AutofillHint = decoration.Options.AutofillHint,
                AutofillSuggestionLabel = decoration.Options.AutofillSuggestionLabel,
                GeneratePassword = decoration.Options.GeneratePassword,
                PasswordReview = review,
                InputTransformation = decoration.Options.InputTransformation,
                DisplayGrouping = decoration.Options.DisplayGrouping,
                DisplayTransformation = decoration.Options.DisplayTransformation,
                DisplayStyling = decoration.Options.DisplayStyling,
                DisplayParagraphStyling = decoration.Options.DisplayParagraphStyling,
                ScrollState = decoration.Options.ScrollState,
                KeyboardOptions = MaterialKeyboardOptions(decoration.Options.KeyboardOptions),
                TextGeometricTransform = decoration.Options.TextStyle?.TextGeometricTransform,
                Shaping = decoration.Options.TextStyle?.CreateShaping() ?? new() { UseAddressWordBreaks = true },
                LayoutObserver = decoration.LayoutObserver,
                PreserveLineBreaks = true,
                PublishDisplayText = !obscured,
                TouchSelectionHandles = true,
                UseParagraphCaretNavigation = true,
                ValidationState = decoration.Options.InvalidState,
                PresentationData = decoration,
            },
        };

    private sealed class MaterialSingleLineInput<TStyle>(string label, UiBinding<string> value, int maxLength, float width, FieldDecoration decoration)
        : UiInput<UiFluentTextInputBehavior, TextFieldPresentation<TStyle>>(label, value, maxLength, width) where TStyle : IFieldStyle
    {
        protected override bool CanRetainMeasurement => !decoration.HasSizeChangingDecorations && base.CanRetainMeasurement;

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            if (decoration.HasStatefulDecorations)
                decoration.PrepareDecorationLayout(context, PrimaryInputId(Label), Value.Value);
            return base.MeasureContent(context);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            if (decoration.HasStatefulDecorations)
                decoration.PrepareDecorationLayout(new(ui), PrimaryInputId(Label), Value.Value);
            base.RenderControl(ui);
        }

        protected override IUiView Build(UiBuildContext context)
        {
            var view = base.Build(context);
            decoration.KeepInlineContent(context);
            return view;
        }

        protected override void OnDispose() => decoration.Dispose();
    }

    private sealed class MaterialMultilineInput<TStyle>(string label, UiBinding<string> value, int maxLength, float width, FieldDecoration decoration)
        : UiMultilineInput<UiFluentMultilineInputBehavior, MultilineFieldPresentation<TStyle>>(label, value, maxLength, width) where TStyle : IFieldStyle
    {
        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            if (decoration.HasStatefulDecorations)
                decoration.PrepareDecorationLayout(context, PrimaryInputId(Label), Value.Value);
            return base.MeasureContent(context);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            if (decoration.HasStatefulDecorations)
                decoration.PrepareDecorationLayout(new(ui), PrimaryInputId(Label), Value.Value);
            base.RenderControl(ui);
        }

        protected override IUiView Build(UiBuildContext context)
        {
            var view = base.Build(context);
            decoration.KeepInlineContent(context);
            return view;
        }

        protected override void OnDispose() => decoration.Dispose();
    }

    private sealed class FieldDecoration(Material3TextFieldOptions options, bool hasMovingInsideLabel = false)
        : IUiTextContextMenuPresentation
    {
        internal Material3TextFieldOptions Options { get; } = options;
        internal UiTextInputLayoutObserver? LayoutObserver { get; } =
            options.TextLayoutState is not null || options.OnTextLayout is not null
                ? new(options.TextLayoutState, options.OnTextLayout) : null;
        internal UiGradientStops? AutofillStops { get; } = options.AutofillHighlightGradient?.Stops is { } stops ? new(stops) : null;
        internal Material3AutofillBrushPaint? AutofillBrush { get; } = options.AutofillHighlightBrush is { } brush ? new(brush) : null;
        public UiTextEditMenuLabels EditMenuLabels { get; } = CreateEditMenuLabels(options.ToolbarLabels ?? DefaultToolbarLabels);

        internal FieldInlineContent? Hint { get; } = options.PlaceholderContent is { } hint ? new(hint) : null;
        internal FieldInlineContent? Prefix { get; } = options.PrefixContent is { } prefix ? new(prefix) : null;
        internal FieldInlineContent? Suffix { get; } = options.SuffixContent is { } suffix ? new(suffix) : null;

        private readonly (string Key, UiWidget? Widget)[]? _inlineDecorations =
            options.LabelContent is null && options.PlaceholderContent is null && options.PrefixContent is null && options.SuffixContent is null
                ? null : [("material.label", options.LabelContent), ("material.hint", options.PlaceholderContent),
                    ("material.prefix", options.PrefixContent), ("material.suffix", options.SuffixContent)];

        internal void OwnInlineContent(UiWidget editor)
        {
            if (_inlineDecorations is not null)
                OwnInputDecorations(editor, _inlineDecorations);
        }

        internal void KeepInlineContent(UiBuildContext context)
        {
            if (_inlineDecorations is null)
                return;
            foreach (var (key, child) in _inlineDecorations)
                if (child is not null)
                    context.Child(key, () => child);
        }

        internal void Dispose()
        {
            LayoutObserver?.Dispose();
            AutofillBrush?.Dispose();
            Hint?.Dispose();
            Prefix?.Dispose();
            Suffix?.Dispose();
        }

        public string? RenderTextContextMenu(UiImmediateContext ui, UiMenuInputState menu, UiMenuOption[] items,
            UiRect anchor, float viewportWidth, bool opening, bool focusOnOpen)
        {
            var geometry = DropdownMenuPresentation.DefaultOptions;
            var menuOptions = geometry with
            {
                MinimumWidth = MathF.Min(geometry.MinimumWidth, viewportWidth)
            };
            return ui.RenderMenuPopup<DropdownMenuPresentation>(menu.Root!, EditMenuLabels.Name, items,
                menuOptions, menu, anchor, default, controlledOpen: opening ? true : null, focusOnOpen: focusOnOpen);
        }

        private static UiTextEditMenuLabels CreateEditMenuLabels(Material3TextToolbarLabels labels) =>
            new(labels.Name, labels.Cut, labels.Copy, labels.Paste, labels.SelectAll, labels.Autofill, labels.TextActions);

        internal UiMenuIcon Leading { get; } = options.LeadingIcon is { } leading ? Symbol(leading) : default;
        internal UiMenuIcon Trailing { get; } = options.TrailingIcon is { } trailing ? Symbol(trailing) : default;
        internal UiColor SupportingInk { get; set; }
        private bool HasDynamicAffixes { get; } = !options.AlwaysMinimized &&
            options.LabelPosition is not (Material3TextFieldLabelPosition.Above or Material3TextFieldLabelPosition.None) &&
            (options.PrefixContent is not null || options.SuffixContent is not null ||
                !string.IsNullOrEmpty(options.Prefix) || !string.IsNullOrEmpty(options.Suffix));
        internal bool HasMovingInsideLabel { get; } = hasMovingInsideLabel;
        internal bool HasSizeChangingDecorations => HasDynamicAffixes || Hint is not null;
        internal bool HasStatefulDecorations => HasSizeChangingDecorations || HasMovingInsideLabel;
        internal bool IncludeAffixes { get; private set; } = true;
        internal bool IncludeHint { get; private set; }
        internal float LayoutLabelProgress { get; private set; } = 1;
        private string? _focusedSlot;
        private bool _displayOccupied;
        private FieldTargets _previous;
        private FieldMotion? _motion;
        private MaterialColorInterpolation _labelStyleColor;
        private UiColor _schemeInk;
        private bool _initialized;

        internal UiColor LabelStyleColor(UiColor expanded, UiColor minimized, float progress)
            => _labelStyleColor.Sample(expanded, minimized, progress);

        internal bool SnapMotion(UiControlContext context)
            => Options.ReducedMotion || context.Immediate.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;

        internal void PrepareDecorationLayout(UiControlContext context, string id, string? value)
        {
            var ui = context.Immediate;
            var occupied = (_initialized && Options.DisplayTransformation is not null
                ? _displayOccupied : !string.IsNullOrEmpty(value)) || ui.HasTextInputLayoutComposition(id);
            if (_initialized && !SnapMotion(context))
            {
                if (HasMovingInsideLabel)
                    LayoutLabelProgress = _motion?.LabelProgressAt(context.TimeSeconds) ?? _previous.Minimized;
                IncludeAffixes = !HasDynamicAffixes || (_motion?.AffixOpacityAt(context.TimeSeconds) ?? _previous.Affix) > 0;
                IncludeHint = Hint is not null && !occupied
                    && (_motion?.PlaceholderOpacityAt(context.TimeSeconds) ?? _previous.Placeholder) > 0;
                return;
            }
            var focused = context.IsEnabled && (ui.HasTextInputLayoutFocus(id) ||
                _focusedSlot is not null && _focusedSlot == ui.FocusedLayoutControl ||
                ui.IsHostWindowActive && Options.InteractionSource is { } source && (source.Active & UiInteraction.Focus) != 0);
            if (HasMovingInsideLabel)
                LayoutLabelProgress = focused || occupied ? 1 : 0;
            IncludeAffixes = !HasDynamicAffixes || focused || occupied;
            IncludeHint = Hint is not null && !occupied && (focused || Options.AlwaysMinimized
                || Options.LabelPosition is Material3TextFieldLabelPosition.Above or Material3TextFieldLabelPosition.None);
        }

        internal void ObserveDecorationLayout(UiControlContext context, bool focusWithin, bool occupied,
            in FieldVisual visual, UiRect bounds)
        {
            if (!HasStatefulDecorations)
                return;
            _focusedSlot = focusWithin ? context.Immediate.FocusedLayoutControl : null;
            _displayOccupied = occupied;
            if ((HasMovingInsideLabel && LayoutLabelProgress != visual.LabelProgress)
                || (HasDynamicAffixes && IncludeAffixes != (visual.AffixOpacity > 0))
                || (Hint is not null && IncludeHint != (!occupied && visual.PlaceholderOpacity > 0)))
                context.RequestAnimation(bounds);
        }

        internal FieldVisual Advance(UiControlContext context, UiRect bounds, FieldTargets target,
            UiColor schemeInk, bool snap)
        {
            if (!_initialized || snap || _schemeInk != schemeInk)
            {
                _initialized = true;
                _schemeInk = schemeInk;
                _previous = target;
                _motion = null;
                return new(target.Minimized, target.Placeholder, target.Affix, target.Width, target.Colors);
            }
            if (_motion?.Settled != false && _previous == target)
                return new(target.Minimized, target.Placeholder, target.Affix, target.Width, target.Colors);

            var now = context.TimeSeconds;
            _motion ??= new(_previous, now);
            var visual = _motion.Advance(now, _previous.Phase, target, context.Theme);
            _previous = target;
            if (!_motion.Settled)
                context.RequestAnimation(bounds);
            return visual;
        }
    }

    private sealed class FieldSupportingText(string text, FieldDecoration decoration) : UiControlWidget
    {
        private string? _id;

        protected override bool CanRetainMeasurement => true;
        protected override UiVector2 MeasureContent(UiControlContext context)
            => context.MeasureText<TypeScalePresentation<UiRegularTypeface, BodySmallScale>>(text);

        protected override void RenderControl(UiImmediateContext ui)
            => ui.RenderTextWidget<TypeScalePresentation<UiRegularTypeface, BodySmallScale>>(ref _id, text, decoration.SupportingInk);
    }

    private sealed class FieldWithSupportingContent(UiWidget field, UiWidget supporting, FieldDecoration decoration)
        : UiArrangedChildrenWidget([field, supporting])
    {
        private const float TopPadding = 4;
        private const float MinimumSupportHeight = 16;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var constraints = context.LayoutConstraints;
            var editor = context.MeasureConstrained(Children[0], new(constraints.MinWidth, constraints.MaxWidth, 0, constraints.MaxHeight));
            bounds[0] = new(0, 0, editor.X, editor.Y);
            var availableHeight = MathF.Max(0, constraints.MaxHeight - editor.Y);
            var inset = MathF.Min(FieldPadding, editor.X / 2);
            var top = MathF.Min(TopPadding, availableHeight);
            using var typography = context.BeginTextDefaults(ToTextDefaults(context.Theme, Material3TextStyle.BodySmall));
            var content = context.MeasureConstrained(Children[1], new(0, editor.X - inset * 2, 0, availableHeight - top));
            var supportHeight = MathF.Min(availableHeight, MathF.Max(MinimumSupportHeight, top + content.Y));
            var x = context.RightToLeft ? editor.X - inset - content.X : inset;
            var y = editor.Y + top + (supportHeight - top - content.Y) / 2;
            bounds[1] = new(x, y, content.X, content.Y);
            return constraints.Constrain(new(editor.X, editor.Y + supportHeight));
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            ui.RenderParentDataChild(Children[0], null, Move(layout[0], root), root);
            var content = layout[1];
            if (content.Width <= 0 || content.Height <= 0)
                return;

            var ink = decoration.SupportingInk;
            using var typography = ui.BeginTextDefaults(ToTextDefaults(ui.GetStyle(), Material3TextStyle.BodySmall) with { Color = ink });
            ui.PushStyleColor(UiStyleColor.Text, ink);
            try { ui.RenderParentDataChild(Children[1], null, Move(content, root), root); }
            finally { ui.PopStyleColor(); }
        }

        private static UiRect Move(UiRect child, UiRect root) => child with { X = child.X + root.X, Y = child.Y + root.Y };
    }

    private enum FieldPhase { Empty, Focused, Occupied }
    private readonly record struct FieldColors(UiColor Label, UiColor Border, UiColor Container);
    private readonly record struct FieldTargets(FieldPhase Phase, float Minimized, float Placeholder, float Affix, float Width,
        FieldColors Colors, bool Enabled);
    private readonly record struct FieldVisual(float LabelProgress, float PlaceholderOpacity, float AffixOpacity, float Width, FieldColors Colors);

    private sealed class FieldMotion
    {
        private UiFloatSpringAnimation _label, _placeholder, _affix, _width;
        private MaterialColorTransition _labelColor, _borderColor, _containerColor;
        private Material3SpringRole _placeholderRole = Material3SpringRole.FastEffects;

        internal FieldMotion(FieldTargets previous, double time)
        {
            _label.Reset(previous.Minimized, time);
            _placeholder.Reset(previous.Placeholder, time);
            _affix.Reset(previous.Affix, time);
            _width.Reset(previous.Width, time);
            _labelColor = new(previous.Colors.Label, time);
            _borderColor = new(previous.Colors.Border, time);
            _containerColor = new(previous.Colors.Container, time);
        }

        internal bool Settled => !_label.IsRunning && !_placeholder.IsRunning && !_affix.IsRunning && !_width.IsRunning
            && _labelColor.Settled && _borderColor.Settled && _containerColor.Settled;

        internal float AffixOpacityAt(double time) => _affix.Sample(time);
        internal float PlaceholderOpacityAt(double time) => _placeholder.Sample(time);
        internal float LabelProgressAt(double time) => Math.Clamp(_label.Sample(time), 0, 1);

        internal FieldVisual Advance(double time, FieldPhase previous, FieldTargets target, in UiTheme theme)
        {
            if (previous != target.Phase)
                _placeholderRole = (previous, target.Phase) is
                    (FieldPhase.Empty, FieldPhase.Focused) or (FieldPhase.Occupied, FieldPhase.Empty)
                    ? Material3SpringRole.SlowEffects : Material3SpringRole.FastEffects;

            var spatial = Material3Theme.Spring(theme, Material3SpringRole.FastSpatial);
            var effects = Material3Theme.Spring(theme, Material3SpringRole.FastEffects);
            var label = _label.Advance(time, target.Minimized, false, spatial);
            var placeholder = _placeholder.Advance(time, target.Placeholder, false, Material3Theme.Spring(theme, _placeholderRole));
            var affix = _affix.Advance(time, target.Affix, false, effects);
            var width = _width.Advance(time, target.Width, !target.Enabled, spatial);
            var colors = new FieldColors(_labelColor.Advance(time, target.Colors.Label, effects),
                _borderColor.Advance(time, target.Colors.Border, effects, snap: !target.Enabled),
                _containerColor.Advance(time, target.Colors.Container, effects));
            return new(Math.Clamp(label, 0, 1), Math.Clamp(placeholder, 0, 1), Math.Clamp(affix, 0, 1), width, colors);
        }

    }

    private static float Mix(float start, float end, float fraction) => start + (end - start) * fraction;
    private interface IFieldStyle { static abstract bool Filled { get; } }
    private readonly struct OutlinedField : IFieldStyle { public static bool Filled => false; }
    private readonly struct FilledField : IFieldStyle { public static bool Filled => true; }

    private readonly struct TextFieldPresentation<TStyle> : IUiInputPresentation where TStyle : IFieldStyle
    {
        public static bool CanRetainMeasurement => true;
        public static bool SupportsChildren => true;

        public static UiControlTypographyScope BeginText(UiControlContext context)
            => Material3Theme.TextRole(context.Theme, Material3TextStyle.BodyLarge) is null
                ? context.BeginTypography<UiRegularTypeface, BodyLargeScale>()
                : BeginMaterialTypography(context, Material3TextStyle.BodyLarge);

        public static UiControlTypographyScope BeginText<TPresentation>(UiControlContext context, UiInputOptions options)
            where TPresentation : IUiInputPresentation => BeginEditorText(context, options.PresentationData as FieldDecoration);

        internal static UiControlTypographyScope BeginEditorText(UiControlContext context, FieldDecoration? decoration)
            => BeginMaterialEditorTypography(context, decoration?.Options.TextStyle, Material3TextStyle.BodyLarge);

        public static UiInputLayout Measure(UiControlContext context, string label, float width)
        {
            var available = context.LayoutConstraints.MaxWidth;
            var finiteWidth = width > 0 ? width : float.IsFinite(available) ? available : 280;
            var lineHeight = context.TypographyLineHeight;
            return new(new(finiteWidth, 0), default, default, default, lineHeight);
        }

        public static UiInputLayout MeasureContent(UiControlContext context, in UiInputLayout local, UiInputOptions options)
        {
            var decoration = options.PresentationData as FieldDecoration;
            var fieldOptions = decoration?.Options;
            var position = LabelPosition(fieldOptions);
            var horizontal = MeasureHorizontal(context, local.Size.X, local.HasBeforeChild, local.HasAfterChild, decoration);
            var labelHeight = horizontal.LabelHeight;
            var padding = fieldOptions?.ContentPadding;
            var insets = padding is not null || position is Material3TextFieldLabelPosition.None or Material3TextFieldLabelPosition.Cutout
                ? EditorTopInset(position, labelHeight, padding) + EditorBottomInset(position, padding)
                : position == Material3TextFieldLabelPosition.Inside ? labelHeight + 16 : 16;
            var rowHeight = MathF.Max(local.LineHeight, horizontal.InlineHeight);
            var fieldHeight = MathF.Max(MathF.Max(56, rowHeight + insets), horizontal.ExpandedLabelHeight + 16);
            return ArrangeFrame(context, local, options, new(local.Size.X, fieldHeight + TopReserve(position, labelHeight)),
                multiline: false, out _, horizontal);
        }

        public static UiInputLayout Arrange(UiControlContext context, in UiInputLayout local, UiInputOptions options,
            UiVector2 allocatedSize) => ArrangeFrame(context, local, options, allocatedSize, multiline: false, out _);

        internal static UiInputLayout ArrangeFrame(UiControlContext context, in UiInputLayout local, UiInputOptions options,
            UiVector2 allocatedSize, bool multiline, out float bottomInset, FieldHorizontal? measured = null)
        {
            var decoration = options.PresentationData as FieldDecoration;
            var position = LabelPosition(decoration?.Options);
            var horizontal = measured ?? MeasureHorizontal(context, allocatedSize.X,
                local.HasBeforeChild, local.HasAfterChild, decoration);
            var labelHeight = horizontal.LabelHeight;
            var top = MathF.Min(allocatedSize.Y, TopReserve(position, labelHeight));
            var field = new UiRect(0, top, allocatedSize.X, allocatedSize.Y - top);
            var rtl = context.RightToLeft;
            var padding = decoration?.Options.ContentPadding;

            var editHeight = MathF.Min(local.LineHeight, field.Height);
            var rowHeight = MathF.Min(field.Height, MathF.Max(editHeight, horizontal.InlineHeight));
            var availableHeight = field.Height - rowHeight;
            var topInset = EditorTopInset(position, labelHeight, padding);
            bottomInset = EditorBottomInset(position, padding);
            float editorTop;
            if (padding is not null)
            {
                FitPair(ref topInset, ref bottomInset, availableHeight);
                // The cutout layout centers single-line text and keeps it clear of the floating label.
                editorTop = !multiline && position == Material3TextFieldLabelPosition.Cutout
                    ? MathF.Min(availableHeight, MathF.Max(availableHeight / 2, labelHeight / 2))
                    : topInset;
            }
            else
            {
                editorTop = multiline || position == Material3TextFieldLabelPosition.Inside
                    ? MathF.Min(availableHeight, topInset)
                    : availableHeight / 2;
            }
            if (decoration is { HasMovingInsideLabel: true } insideLabel)
            {
                var labelShift = (horizontal.ExpandedLabelHeight - labelHeight) * (1 - insideLabel.LayoutLabelProgress);
                var shiftedTop = Math.Clamp(editorTop + labelShift, 0, availableHeight);
                bottomInset = MathF.Max(0, bottomInset + editorTop - shiftedTop);
                editorTop = shiftedTop;
            }
            var rowY = field.Y + editorTop;
            var content = InField(field, horizontal.InnerStart + horizontal.Prefix, horizontal.InnerEnd - horizontal.Suffix,
                rowY + (multiline || position == Material3TextFieldLabelPosition.Inside ? 0 : (rowHeight - editHeight) / 2),
                editHeight, rtl);
            var hit = InField(field, local.HasBeforeChild ? horizontal.Leading : 0,
                field.Width - (local.HasAfterChild ? horizontal.Trailing : 0), field.Y, field.Height, rtl);
            return local with
            {
                Size = allocatedSize,
                Field = field,
                Content = content,
                Editing = content,
                Interaction = hit,
                AlignTextRight = rtl,
                Before = horizontal.HasLeading ? Slot(field, 0, horizontal.Leading, rtl) : null,
                After = horizontal.HasTrailing ? Slot(field, field.Width - horizontal.Trailing, horizontal.Trailing, rtl) : null,
                LabelLane = InField(field, horizontal.InnerStart, horizontal.InnerEnd, rowY, rowHeight, rtl),
            };
        }

        public static void Paint(UiControlContext context, string label, in UiInputLayout layout, in UiInputEditResult edit)
        {
            var occupied = edit.Text.Length != 0 || !string.IsNullOrEmpty(edit.CompositionText);
            var focused = edit.Active || edit.FocusWithin || (edit.ExternalInteractions & UiInteraction.Focus) != 0;
            var paint = PaintChrome(context, label, layout, focused, edit.FocusWithin, occupied, multiline: false);
            if (!occupied && paint.Visual.PlaceholderOpacity > 0 && layout.Options.PresentationData is FieldDecoration { Hint: null })
                PaintText(context, layout.Options.Placeholder, layout.Content, paint.Placeholder, context.RightToLeft);
            context.PaintEditableText(layout, edit, paint.Text);
        }

        public static void PaintAutofillHighlight(UiControlContext context, in UiInputLayout layout)
        {
            var field = layout.Field;
            if (field.Width <= 0 || field.Height <= 0)
                return;
            var decoration = (FieldDecoration)layout.Options.PresentationData!;
            var shape = FieldShape(context, field, decoration.Options);
            if (context.Theme.ForcedColors is { } forced)
            {
                if (shape is { } outline && field.Width > 6 && field.Height > 6)
                {
                    outline.PaintOutline(context, field, forced.Highlight, 1, strokeInset: 3);
                    return;
                }
                var inset = new UiRect(field.X + 3, field.Y + 3, field.Width - 6, field.Height - 6);
                if (inset.Width > 0 && inset.Height > 0)
                    context.Frame(inset, default, forced.Highlight, 1, 1);
                return;
            }

            if (decoration.AutofillBrush is { } brush)
            {
                using var clip = shape?.ClipContents(context, field) ?? default;
                var radius = shape.HasValue ? 0 : TStyle.Filled ? FilledCornerRadius(field) : 4;
                var bounds = TStyle.Filled ? field with { Height = field.Height + radius } : field;
                brush.Paint(context, field, bounds, radius);
                return;
            }
            if (decoration.Options.AutofillHighlightGradient is { } gradient)
            {
                var radius = shape.HasValue ? 0 : TStyle.Filled ? FilledCornerRadius(field) : 4;
                using var clip = context.Clip(field);
                using var customClip = shape?.ClipContents(context, field) ?? default;
                var bounds = TStyle.Filled ? field with { Height = field.Height + radius } : field;
                gradient.Paint(context, field, bounds, radius, decoration.AutofillStops);
                return;
            }
            var color = decoration.Options.AutofillHighlightColor ?? new UiColor(255, 235, 59, 77);
            if (color.Rgba >> 24 != 0)
                PaintContainer(context, field, color, default, 0, null, shape);
        }

        internal static (FieldVisual Visual, UiInputTextPaint Text, UiColor Placeholder) PaintChrome(
            UiControlContext context, string label, in UiInputLayout layout, bool hasFocus, bool focusWithin, bool occupied, bool multiline)
        {
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var forced = theme.ForcedColors;
            var decoration = layout.Options.PresentationData as FieldDecoration
                ?? throw new InvalidOperationException("Material text field presentation requires retained field options.");
            var options = decoration.Options;
            var position = LabelPosition(options);
            var enabled = context.IsEnabled;
            var focused = enabled && hasFocus;
            var minimized = position is Material3TextFieldLabelPosition.Above or Material3TextFieldLabelPosition.None
                || options.AlwaysMinimized || focused || occupied;
            var phase = focused ? FieldPhase.Focused : occupied ? FieldPhase.Occupied : FieldPhase.Empty;
            var ink = ResolveFieldInk(theme, options, TStyle.Filled, enabled, focused, layout.Options.Invalid);
            var bodyLargeInk = forced.HasValue ? null : Material3Theme.TextRole(theme, Material3TextStyle.BodyLarge)?.Color;
            var bodySmallInk = forced.HasValue ? null : Material3Theme.TextRole(theme, Material3TextStyle.BodySmall)?.Color;
            decoration.SupportingInk = bodySmallInk ?? bodyLargeInk ?? ink.Supporting;
            var placeholderInk = bodyLargeInk ?? ink.Placeholder;
            var chrome = ink.Chrome;
            if (bodyLargeInk.HasValue != bodySmallInk.HasValue)
            {
                // A single explicit label style color animates with the input phase.
                chrome = chrome with { Label = (focused ? bodySmallInk : bodyLargeInk) ?? chrome.Label };
            }

            var hasAffixes = decoration.Prefix is not null || decoration.Suffix is not null
                || !string.IsNullOrEmpty(options.Prefix) || !string.IsNullOrEmpty(options.Suffix);
            var hasPlaceholder = decoration.Hint is not null || !string.IsNullOrEmpty(layout.Options.Placeholder);
            var showPlaceholder = hasPlaceholder && (focused || (minimized && !occupied));
            var targets = new FieldTargets(phase, minimized ? 1 : 0, showPlaceholder ? 1 : 0, minimized && hasAffixes ? 1 : 0,
                focused ? 2 : 1, chrome, enabled);
            var paintBounds = layout.Field with { Y = layout.Field.Y + layout.Field.Height - layout.Size.Y, Height = layout.Size.Y };
            var visual = decoration.Advance(context, paintBounds, targets, colors.OnSurface,
                decoration.SnapMotion(context));
            decoration.ObserveDecorationLayout(context, focusWithin, occupied, visual, paintBounds);
            if (bodyLargeInk is { } expanded && bodySmallInk is { } collapsed)
                visual = visual with
                {
                    Colors = visual.Colors with { Label = decoration.LabelStyleColor(expanded, collapsed, visual.LabelProgress) },
                };

            if (context.IsPresentationPass && options.LabelMinimizedProgress is { } progress
                && progress.Value != visual.LabelProgress)
                progress.Value = visual.LabelProgress;

            PaintLabelAndContainer(context, label, layout, position, options, visual, multiline);
            PaintIcon(context, decoration.Leading, layout.Before, ink.LeadingIcon);
            PaintIcon(context, decoration.Trailing, layout.After, ink.TrailingIcon);
            var content = layout.Content;
            var rtl = context.RightToLeft;
            var lane = layout.LabelLane!.Value;
            if (visual.AffixOpacity > 0)
            {
                var left = new UiRect(lane.X, content.Y, MathF.Max(0, content.X - lane.X - AffixGap), content.Height);
                var right = new UiRect(content.X + content.Width + AffixGap, content.Y,
                    MathF.Max(0, lane.X + lane.Width - content.X - content.Width - AffixGap), content.Height);
                PaintAffix(decoration.Prefix, options.Prefix, rtl ? right : left, bodyLargeInk ?? ink.Prefix, rtl);
                PaintAffix(decoration.Suffix, options.Suffix, rtl ? left : right, bodyLargeInk ?? ink.Suffix, !rtl);
            }
            if (!occupied && decoration.Hint is { } hint)
                hint.Paint(context, content with { Y = lane.Y, Height = lane.Height }, placeholderInk, rtl,
                    visual.PlaceholderOpacity, fitWidth: true);
            var toolbar = new UiTouchTextToolbarStyle(forced?.Canvas ?? colors.SurfaceContainerHigh ?? colors.SurfaceContainer,
                forced?.CanvasText ?? colors.OnSurface, forced?.Highlight ?? colors.SurfaceContainerHighest ?? colors.SurfaceContainer,
                forced?.HighlightText ?? colors.OnSurface,
                forced?.CanvasText ?? colors.OutlineVariant ?? colors.Outline, decoration.EditMenuLabels);
            var lensSurface = Material3Theme.Blend(theme.WindowBg, visual.Colors.Container,
                (visual.Colors.Container.Rgba >> 24) / 255f);
            var lens = new UiTouchTextMagnifierStyle(forced?.Canvas ?? lensSurface, forced?.CanvasText ?? default,
                forced.HasValue ? default : MaterialSurfaceShadow(4), options.ReducedMotion || forced.HasValue);
            var handle = forced?.Highlight ?? options.Colors?.SelectionHandle ?? colors.Primary;
            var text = forced.HasValue ? ink.Text.Text : options.TextStyle?.Color ?? context.TextDefaults.Color
                ?? Material3Theme.TextRole(theme, Material3TextStyle.BodyLarge)?.Color ?? ink.Text.Text;
            return (visual, ink.Text with { Text = text, TouchToolbar = toolbar, TouchMagnifier = lens, TouchHandleColor = handle },
                Material3Theme.WithOpacity(placeholderInk, visual.PlaceholderOpacity));

            void PaintAffix(FieldInlineContent? widget, string? text, UiRect bounds, UiColor color, bool alignRight)
            {
                if (widget is not null)
                    widget.Paint(context, bounds with { Y = lane.Y, Height = lane.Height }, color, alignRight,
                        visual.AffixOpacity, fitWidth: false);
                else
                    PaintText(context, text, bounds, Material3Theme.WithOpacity(color, visual.AffixOpacity), alignRight);
            }
        }

        private static void PaintLabelAndContainer(UiControlContext context, string label, in UiInputLayout layout,
            Material3TextFieldLabelPosition position, Material3TextFieldOptions options, FieldVisual visual, bool multiline)
        {
            var field = layout.Field;
            var shape = FieldShape(context, field, options);
            if (position == Material3TextFieldLabelPosition.None)
            {
                PaintContainer(context, field, visual.Colors.Container, visual.Colors.Border, visual.Width, null, shape);
                return;
            }

            var progress = visual.LabelProgress;
            var widget = options.LabelContent;
            using var typography = widget is null ? BeginLabelTypography(context, progress) : default;
            var block = widget is null ? context.MeasureTextBlock(label) : default;
            var inside = layout.LabelLane!.Value;
            var outside = position != Material3TextFieldLabelPosition.Inside;
            var rtl = context.RightToLeft;
            var above = position == Material3TextFieldLabelPosition.Above;
            var start = above ? AboveLabelPadding : options.ContentPadding?.Start ?? FieldPadding;
            var end = above ? AboveLabelPadding : options.ContentPadding?.End ?? FieldPadding;
            FitPair(ref start, ref end, field.Width);
            var minimizedLane = outside ? InField(field, start, field.Width - end, field.Y, field.Height, rtl) : inside;
            var laneWidth = Mix(inside.Width, minimizedLane.Width, progress);
            var size = widget is null ? block.Size : MeasureFieldLabel(context, widget, laneWidth, progress);
            var height = size.Y;
            var paddingTop = options.ContentPadding?.Top;
            var startY = field.Y + (multiline ? MathF.Min(field.Height, paddingTop ?? 16) : (field.Height - height) / 2);
            var endY = position switch
            {
                Material3TextFieldLabelPosition.Above => field.Y - height - 4,
                Material3TextFieldLabelPosition.Cutout => field.Y - height / 2,
                _ => field.Y + MathF.Min(field.Height, paddingTop ?? 8),
            };
            var y = Mix(startY, endY, progress);
            var lane = new UiRect(Mix(inside.X, minimizedLane.X, progress), y, laneWidth, height);
            var startX = AlignLabel(inside, size.X, options.ExpandedLabelAlignment, rtl);
            var endX = AlignLabel(minimizedLane, size.X, options.MinimizedLabelAlignment, rtl);
            var x = Mix(startX, endX, progress);
            var inkWidth = MathF.Min(lane.Width, size.X);

            UiRect? notch = null;
            if (!TStyle.Filled && position == Material3TextFieldLabelPosition.Cutout && inkWidth > 0 && progress > 0)
            {
                var halfInk = inkWidth / 2;
                var middle = lane.X + Math.Clamp(x - lane.X + size.X / 2, halfInk, lane.Width - halfInk);
                var halfWidth = (inkWidth / 2 + 4) * progress;
                var left = MathF.Max(field.X, middle - halfWidth);
                var right = MathF.Min(field.X + field.Width, middle + halfWidth);
                notch = new(left, field.Y, right - left, MathF.Min(field.Height, height / 2 * progress));
            }
            PaintContainer(context, field, visual.Colors.Container, visual.Colors.Border, visual.Width, notch, shape);

            var clipTop = outside ? field.Y - (layout.Size.Y - field.Height) : field.Y;
            using var clip = context.Clip(new(lane.X, clipTop, lane.Width, field.Y + field.Height - clipTop));
            var labelBounds = new UiRect(x, y, size.X, height);
            if (widget is null)
                context.TypographyTextBlock(block, labelBounds, visual.Colors.Label);
            else
            {
                using var defaults = context.BeginTextDefaults(FieldLabelDefaults(context.Theme, progress));
                PaintInputDecoration(context, widget, labelBounds, visual.Colors.Label, rightAlign: false, measured: size);
            }
        }

        private static float AlignLabel(UiRect lane, float width, Material3TextFieldLabelAlignment alignment, bool rtl)
            => alignment == Material3TextFieldLabelAlignment.Center ? lane.X + (lane.Width - width) / 2
                : (alignment == Material3TextFieldLabelAlignment.Start) == rtl ? lane.X + lane.Width - width : lane.X;

        private static UiControlTypographyScope BeginLabelTypography(UiControlContext context, float progress)
        {
            if (progress <= 0)
                return BeginMaterialTypography(context, Material3TextStyle.BodyLarge);
            if (progress >= 1)
                return BeginMaterialTypography(context, Material3TextStyle.BodySmall);
            var large = ToTextDefaults(context.Theme, Material3TextStyle.BodyLarge);
            var small = ToTextDefaults(context.Theme, Material3TextStyle.BodySmall);
            return context.BeginTypography<UiRegularTypeface>(
                Mix(large.FontSize!.Value, small.FontSize!.Value, progress),
                Mix(large.LineHeight!.Value, small.LineHeight!.Value, progress),
                Mix(large.LetterSpacing!.Value, small.LetterSpacing!.Value, progress));
        }

        private static UiRoundedSurfaceStyle? FieldShape(UiControlContext context, UiRect field, Material3TextFieldOptions options)
        {
            var size = new UiVector2(field.Width, field.Height);
            var themeShape = options.Corners is null && options.Polygon is null && !options.CutCorners
                ? Material3Theme.Shapes(context.Theme)?.ExtraSmall : null;
            var corners = options.Corners?.Resolve(size, context.RightToLeft)
                ?? themeShape?.Resolve(size, context.RightToLeft, topOnly: TStyle.Filled);
            var cutCorners = options.CutCorners || themeShape?.CutCorners == true;
            if (cutCorners && corners is null)
                corners = Material3SurfaceCorners.Fit(TStyle.Filled ? new(4, 4, 0, 0) : new(4, 4, 4, 4), size);
            var polygon = options.Polygon?.ForDirection(context.RightToLeft);
            return corners.HasValue || polygon is not null
                ? new(default, default, 0, default, default, RoundBottomCorners: true,
                    Polygon: polygon, Corners: corners, CutCorners: cutCorners)
                : null;
        }

        private static void PaintContainer(UiControlContext context, UiRect field, UiColor fill, UiColor border,
            float thickness, UiRect? notch, UiRoundedSurfaceStyle? shape)
        {
            if (field.Width <= 0 || field.Height <= 0)
                return;
            if (TStyle.Filled)
            {
                using var clip = context.Clip(field);
                using var outlineClip = shape?.ClipContents(context, field) ?? default;
                var radius = shape.HasValue ? 0 : FilledCornerRadius(field);
                context.Frame(field with { Height = field.Height + radius }, fill, default, radius, 0);
                var stroke = Math.Clamp(thickness, 0, field.Height);
                context.Frame(new(field.X, field.Y + field.Height - stroke, field.Width, stroke), border, default, 0, 0);
                return;
            }
            if (notch is not { Width: > 0, Height: > 0 } gap)
            {
                if (shape is { } outline)
                {
                    (outline with { Background = fill }).Paint(context, field);
                    if (thickness > 0)
                        outline.PaintOutline(context, field, border, thickness);
                }
                else
                    context.Frame(field, fill, border, 4, thickness);
                return;
            }

            // Exclude the cutout from the stroke so a custom parent background shows through.
            if (fill.Rgba >> 24 != 0)
            {
                if (shape is { } outline)
                    (outline with { Background = fill }).Paint(context, field);
                else
                    context.Frame(field, fill, default, 4, 0);
            }
            PaintStroke(new(field.X, field.Y, gap.X - field.X, field.Height));
            var gapRight = gap.X + gap.Width;
            PaintStroke(new(gapRight, field.Y, field.X + field.Width - gapRight, field.Height));
            PaintStroke(new(gap.X, field.Y + gap.Height, gap.Width, field.Height - gap.Height));

            void PaintStroke(UiRect clipBounds)
            {
                if (clipBounds.Width <= 0 || clipBounds.Height <= 0)
                    return;
                using var clip = context.Clip(clipBounds);
                if (shape is { } outline)
                    outline.PaintOutline(context, field, border, thickness);
                else
                    context.Frame(field, default, border, 4, thickness);
            }
        }

        private static float FilledCornerRadius(UiRect field) => MathF.Min(4, MathF.Min(field.Width / 2, field.Height));

        internal static float LabelHeight(UiControlContext context, Material3TextFieldLabelPosition position)
            => position == Material3TextFieldLabelPosition.None ? 0
                : BeginMaterialTypography(context, Material3TextStyle.BodySmall, hasText: false).LineHeight;

        internal static Material3TextFieldLabelPosition LabelPosition(Material3TextFieldOptions? options)
            => options?.LabelPosition is { } position && position != Material3TextFieldLabelPosition.Default ? position
                : TStyle.Filled ? Material3TextFieldLabelPosition.Inside : Material3TextFieldLabelPosition.Cutout;

        internal static float TopReserve(Material3TextFieldLabelPosition position, float labelHeight) => position switch
        {
            Material3TextFieldLabelPosition.Cutout => labelHeight / 2,
            Material3TextFieldLabelPosition.Above => labelHeight + 4,
            _ => 0,
        };

        internal static FieldHorizontal MeasureHorizontal(UiControlContext context, float width,
            bool before, bool after, FieldDecoration? decoration)
        {
            var options = decoration?.Options;
            var hasLeading = before || options?.LeadingIcon.HasValue == true;
            var hasTrailing = after || options?.TrailingIcon.HasValue == true;
            var padding = options?.ContentPadding;
            // Reserve an editable strip before distributing space among decorations.
            var spare = MathF.Max(0, width - FieldEditableMinimum);
            var leading = hasLeading ? FieldSlotSize : 0;
            var trailing = hasTrailing ? FieldSlotSize : 0;
            FitPair(ref leading, ref trailing, spare);
            var startPadding = MathF.Max(0, (padding?.Start ?? FieldPadding) - (hasLeading ? 12 : 0));
            var endPadding = MathF.Max(0, (padding?.End ?? FieldPadding) - (hasTrailing ? 12 : 0));
            FitPair(ref startPadding, ref endPadding, spare - leading - trailing);
            var innerStart = leading + startPadding;
            var innerEnd = width - trailing - endPadding;
            var includeAffixes = decoration?.IncludeAffixes == true;
            var prefixSize = includeAffixes ? decoration?.Prefix?.Measure(context) : null;
            var suffixSize = includeAffixes ? decoration?.Suffix?.Measure(context) : null;
            var prefix = includeAffixes ? AffixWidth(context, prefixSize?.X, options?.Prefix) : 0;
            var suffix = includeAffixes ? AffixWidth(context, suffixSize?.X, options?.Suffix) : 0;
            FitAffixes(ref prefix, ref suffix, MathF.Max(0, spare - innerStart - trailing - endPadding),
                prefixSize.HasValue, suffixSize.HasValue);

            var height = MathF.Max(prefix > 0 ? prefixSize?.Y ?? 0 : 0, suffix > 0 ? suffixSize?.Y ?? 0 : 0);
            var editorWidth = MathF.Max(0, innerEnd - innerStart - prefix - suffix);
            if (editorWidth > 0 && decoration is { IncludeHint: true, Hint: { } hint })
                height = MathF.Max(height, hint.Measure(context, editorWidth).Y);
            var position = LabelPosition(options);
            var labelHeight = LabelHeight(context, position);
            var expandedLabelHeight = 0f;
            if (position != Material3TextFieldLabelPosition.None && options?.LabelContent is { } label)
            {
                var insideWidth = MathF.Max(0, innerEnd - innerStart);
                var minimizedWidth = position switch
                {
                    Material3TextFieldLabelPosition.Above => width - 2 * AboveLabelPadding,
                    Material3TextFieldLabelPosition.Cutout => width - (padding?.Start ?? FieldPadding) - (padding?.End ?? FieldPadding),
                    _ => insideWidth,
                };
                labelHeight = MathF.Max(labelHeight, MeasureFieldLabel(context, label, minimizedWidth, 1).Y);
                if (position != Material3TextFieldLabelPosition.Above && !options.AlwaysMinimized)
                    expandedLabelHeight = MeasureFieldLabel(context, label, insideWidth, 0).Y;
            }
            else if (decoration?.HasMovingInsideLabel == true)
            {
                using var typography = BeginMaterialTypography(context, Material3TextStyle.BodyLarge, hasText: false);
                expandedLabelHeight = typography.LineHeight;
            }
            return new(hasLeading, hasTrailing, leading, trailing, innerStart, innerEnd, prefix, suffix, height,
                labelHeight, expandedLabelHeight);
        }

        private static float AffixWidth(UiControlContext context, float? widgetWidth, string? text)
        {
            if (widgetWidth is { } width)
                return width > 0 ? width + AffixGap : 0;
            if (string.IsNullOrEmpty(text))
                return 0;
            using var typography = BeginMaterialTypography(context, Material3TextStyle.BodyLarge);
            return context.MeasureTextBlock(text).Size.X + AffixGap;
        }

        private static void FitAffixes(ref float prefix, ref float suffix, float available, bool prefixWidget, bool suffixWidget)
        {
            if (prefixWidget && prefix > available)
                prefix = 0;
            if (suffixWidget && suffix > available)
                suffix = 0;
            if (prefix + suffix <= available)
                return;
            if (prefixWidget && suffixWidget)
            {
                if (prefix <= suffix)
                    suffix = 0;
                else
                    prefix = 0;
            }
            else if (prefixWidget)
                suffix = available - prefix;
            else if (suffixWidget)
                prefix = available - suffix;
            else
                FitPair(ref prefix, ref suffix, available);
        }

        private static void FitPair(ref float start, ref float end, float available)
        {
            var total = start + end;
            if (total <= 0 || total <= available)
                return;
            var scale = MathF.Max(0, available) / total;
            start *= scale;
            end *= scale;
        }

        private static UiRect InField(UiRect field, float start, float end, float y, float height, bool rtl)
        {
            var width = MathF.Max(0, end - start);
            return new(field.X + (rtl ? field.Width - start - width : start), y, width, height);
        }

        private static UiRect Slot(UiRect field, float start, float width, bool rtl)
        {
            var height = MathF.Min(FieldSlotSize, field.Height);
            return InField(field, start, start + width, field.Y + (field.Height - height) / 2, height, rtl);
        }

        private static void PaintIcon(UiControlContext context, UiMenuIcon icon, UiRect? slot, UiColor color)
        {
            if (icon.IsEmpty || slot is not { } bounds)
                return;
            var size = MathF.Min(24, MathF.Min(bounds.Width, bounds.Height));
            if (size > 0)
                icon.Paint(context, new(bounds.X + (bounds.Width - size) / 2, bounds.Y + (bounds.Height - size) / 2, size, size), color, default);
        }

        private static void PaintText(UiControlContext context, string? text, UiRect bounds, UiColor color, bool rightAlign)
        {
            if (string.IsNullOrEmpty(text) || bounds.Width <= 0 || bounds.Height <= 0)
                return;
            using var typography = BeginMaterialTypography(context, Material3TextStyle.BodyLarge);
            using var clip = context.Clip(bounds);
            var block = context.MeasureTextBlock(text);
            context.TypographyTextBlock(block, bounds, color, rightAlign ? UiItemHorizontalAlign.Right : UiItemHorizontalAlign.Left);
        }
    }

    private readonly record struct FieldHorizontal(bool HasLeading, bool HasTrailing, float Leading, float Trailing,
        float InnerStart, float InnerEnd, float Prefix, float Suffix, float InlineHeight, float LabelHeight, float ExpandedLabelHeight);

    private static float EditorTopInset(Material3TextFieldLabelPosition position, float labelHeight, Material3TextFieldPadding? padding)
        => position switch
        {
            Material3TextFieldLabelPosition.Inside => labelHeight + (padding?.Top ?? 8),
            Material3TextFieldLabelPosition.Cutout => MathF.Max(labelHeight / 2, padding?.Top ?? FieldPadding),
            _ => padding?.Top ?? FieldPadding,
        };

    private static float EditorBottomInset(Material3TextFieldLabelPosition position, Material3TextFieldPadding? padding)
        => padding?.Bottom ?? (position == Material3TextFieldLabelPosition.Inside ? 8 : FieldPadding);
}
