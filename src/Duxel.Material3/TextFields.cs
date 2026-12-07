using Duxel.Core;

namespace Duxel.Material3;

public enum Material3TextFieldLabelPosition { Default, Inside, Cutout, Above }
public enum Material3TextFieldLabelAlignment { Start, Center, End }

[UiDslOptions]
public sealed record Material3TextFieldLineLimits(int MinLines = 1, int? MaxLines = null);

[UiDslOptions]
public sealed record Material3TextToolbarLabels(string Name = "Text editing", string Cut = "Cut",
    string Copy = "Copy", string Paste = "Paste", string SelectAll = "Select all", string Autofill = "Autofill");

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
    [UiDslOptions]
    public string? AutofillSuggestionLabel { get; init; }
    [UiDslOptions]
    public bool GeneratePassword { get; init; }
    [UiDslOptions]
    public Material3PasswordReviewOptions? PasswordReview { get; init; }
    public UiTextInputTransformation? InputTransformation { get; init; }
    public UiTextDisplayTransformation? DisplayTransformation { get; init; }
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
    private const float AffixGap = 2;
    private static readonly Material3TextFieldOptions DefaultFieldOptions = new();
    private static readonly Material3TextToolbarLabels DefaultToolbarLabels = new();

    private static UiWidget CreateTextField<TStyle>(string label, UiBinding<string> value, int maxLength,
        float width, string? placeholder, string? supportingText, bool invalid, bool readOnly, bool obscured = false,
        Material3TextFieldOptions? options = null, UiWidget? leadingContent = null, UiWidget? trailingContent = null,
        UiBinding<bool>? showText = null)
        where TStyle : IFieldStyle
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        if (options is { } decoration)
        {
            if (!Enum.IsDefined(decoration.LabelPosition) || !Enum.IsDefined(decoration.ExpandedLabelAlignment)
                || !Enum.IsDefined(decoration.MinimizedLabelAlignment) || !Enum.IsDefined(decoration.ObfuscationMode)
                || !Enum.IsDefined(decoration.ColorStyle))
                throw new ArgumentOutOfRangeException(nameof(options));
            if (leadingContent is not null && decoration.LeadingIcon.HasValue
                || trailingContent is not null && decoration.TrailingIcon.HasValue)
                throw new ArgumentException("Choose an icon or an owned widget for each field slot.", nameof(options));
            ValidateAffix(decoration.Prefix, nameof(decoration.Prefix));
            ValidateAffix(decoration.Suffix, nameof(decoration.Suffix));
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
            if (obscured && (decoration.DisplayGrouping is not null || decoration.DisplayTransformation is not null))
                throw new ArgumentException("Secure inputs use their own visual projection.", nameof(options));
            if (!obscured && (decoration.ObfuscationMode != UiTextObfuscationMode.System || decoration.ObfuscationCharacter is not null))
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
        var presentation = new FieldDecoration(options ?? DefaultFieldOptions);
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
                    PublishDisplayText = true,
                    TouchSelectionHandles = true,
                    PresentationData = presentation,
                },
            };
            multiline.SetSlots(before, after);
            field = multiline;
        }
        else
        {
            var single = CreateEditableField<TStyle>(label, value, maxLength, width, placeholder, invalid, readOnly,
                obscured, presentation, showText, review);
            if (before.HasValue || after.HasValue)
                single.SetSlots(before, after);
            field = single;
        }
        field = string.IsNullOrEmpty(supportingText) ? field
            : Dux.Column(new UiFlexOptions(Spacing: 4), field,
                Dux.Padding(new FieldSupportingText(supportingText, presentation), new(FieldPadding, 0, FieldPadding, 0)));
        return review is null ? field : WithPasswordReview(field, review, options!.PasswordReview!, options.ReducedMotion);
    }

    private static UiInput<UiFluentTextInputBehavior, TextFieldPresentation<TStyle>> CreateEditableField<TStyle>(
        string label, UiBinding<string> value, int maxLength, float width, string? placeholder, bool invalid,
        bool readOnly, bool obscured, FieldDecoration decoration, UiBinding<bool>? showText = null,
        UiPasswordGenerationReview? review = null) where TStyle : IFieldStyle
        => new MaterialSingleLineInput<TStyle>(label, value, maxLength, width, decoration)
        {
            Options = new(readOnly ? UiInputTextFlags.ReadOnly : UiInputTextFlags.None, placeholder, invalid)
            {
                ObscuredText = obscured,
                ObfuscationMode = decoration.Options.ObfuscationMode,
                ObfuscationCharacter = decoration.Options.ObfuscationCharacter is { } mask ? mask[0] : null,
                ShowSecureText = showText,
                InputRules = decoration.Options.InputRules,
                AutofillHint = decoration.Options.AutofillHint,
                AutofillSuggestionLabel = decoration.Options.AutofillSuggestionLabel,
                GeneratePassword = decoration.Options.GeneratePassword,
                PasswordReview = review,
                InputTransformation = decoration.Options.InputTransformation,
                DisplayGrouping = decoration.Options.DisplayGrouping,
                DisplayTransformation = decoration.Options.DisplayTransformation,
                PublishDisplayText = !obscured,
                TouchSelectionHandles = true,
                ValidationState = decoration.Options.InvalidState,
                PresentationData = decoration,
            },
        };

    private sealed class MaterialSingleLineInput<TStyle>(string label, UiBinding<string> value, int maxLength, float width, FieldDecoration decoration)
        : UiInput<UiFluentTextInputBehavior, TextFieldPresentation<TStyle>>(label, value, maxLength, width) where TStyle : IFieldStyle
    {
        protected override void OnDispose() => decoration.AutofillBrush?.Dispose();
    }

    private sealed class MaterialMultilineInput<TStyle>(string label, UiBinding<string> value, int maxLength, float width, FieldDecoration decoration)
        : UiMultilineInput<UiFluentMultilineInputBehavior, MultilineFieldPresentation<TStyle>>(label, value, maxLength, width) where TStyle : IFieldStyle
    {
        protected override void OnDispose() => decoration.AutofillBrush?.Dispose();
    }

    private static void ValidateAffix(string? text, string name)
    {
        if (text.AsSpan().IndexOfAny('\r', '\n') >= 0)
            throw new ArgumentException("Field affixes must fit on one line.", name);
    }

    private sealed class FieldDecoration(Material3TextFieldOptions options) : IUiTextContextMenuPresentation
    {
        internal Material3TextFieldOptions Options { get; } = options;
        internal UiGradientStops? AutofillStops { get; } = options.AutofillHighlightGradient?.Stops is { } stops ? new(stops) : null;
        internal Material3AutofillBrushPaint? AutofillBrush { get; } = options.AutofillHighlightBrush is { } brush ? new(brush) : null;
        public UiTextEditMenuLabels EditMenuLabels { get; } = CreateEditMenuLabels(options.ToolbarLabels ?? DefaultToolbarLabels);

        public string? RenderTextContextMenu(UiImmediateContext ui, UiMenuInputState menu, UiMenuOption[] items,
            UiRect anchor, float viewportWidth, bool opening)
        {
            var geometry = DropdownMenuPresentation.DefaultOptions;
            var menuOptions = geometry with
            {
                MinimumWidth = MathF.Min(geometry.MinimumWidth, viewportWidth)
            };
            return ui.RenderMenuPopup<DropdownMenuPresentation>(menu.Root!, EditMenuLabels.Name, items,
                menuOptions, menu, anchor, default, controlledOpen: opening ? true : null);
        }

        private static UiTextEditMenuLabels CreateEditMenuLabels(Material3TextToolbarLabels labels) =>
            new(labels.Name, labels.Cut, labels.Copy, labels.Paste, labels.SelectAll, labels.Autofill);

        internal UiMenuIcon Leading { get; } = options.LeadingIcon is { } leading ? Symbol(leading) : default;
        internal UiMenuIcon Trailing { get; } = options.TrailingIcon is { } trailing ? Symbol(trailing) : default;
        internal UiColor SupportingInk { get; set; }
        private FieldTargets _previous;
        private FieldMotion? _motion;
        private UiColor _schemeInk;
        private bool _initialized;

        internal FieldVisual Advance(UiControlContext context, UiRect bounds, FieldTargets target,
            UiColor schemeInk, bool snap, bool expressive)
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
            var visual = _motion.Advance(now, _previous.Phase, target, expressive);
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

    private enum FieldPhase { Empty, Focused, Occupied }
    private readonly record struct FieldColors(UiColor Label, UiColor Border, UiColor Container);
    private readonly record struct FieldTargets(FieldPhase Phase, float Minimized, float Placeholder, float Affix, float Width,
        FieldColors Colors, bool Enabled);
    private readonly record struct FieldVisual(float LabelProgress, float PlaceholderOpacity, float AffixOpacity, float Width, FieldColors Colors);

    private sealed class FieldMotion
    {
        private const double FastEffects = 3800, SlowEffects = 800;
        private MaterialEffectsSpring _label, _placeholder, _affix, _width;
        private MaterialColorTransition _labelColor, _borderColor, _containerColor;
        private double _placeholderStiffness = FastEffects;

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

        internal bool Settled => _label.Settled && _placeholder.Settled && _affix.Settled && _width.Settled
            && _labelColor.Settled && _borderColor.Settled && _containerColor.Settled;

        internal FieldVisual Advance(double time, FieldPhase previous, FieldTargets target, bool expressive)
        {
            if (previous != target.Phase)
                _placeholderStiffness = (previous, target.Phase) is
                    (FieldPhase.Empty, FieldPhase.Focused) or (FieldPhase.Occupied, FieldPhase.Empty) ? SlowEffects : FastEffects;

            var damping = expressive ? .6 : .9;
            var stiffness = expressive ? 800 : 1400;
            var label = Sample(ref _label, time, target.Minimized, stiffness, damping);
            var placeholder = Sample(ref _placeholder, time, target.Placeholder, _placeholderStiffness);
            var affix = Sample(ref _affix, time, target.Affix, FastEffects);
            if (!target.Enabled)
                _width.Reset(target.Width, time);
            var width = Sample(ref _width, time, target.Width, stiffness, damping);
            var colors = new FieldColors(_labelColor.Advance(time, target.Colors.Label),
                _borderColor.Advance(time, target.Colors.Border, snap: !target.Enabled),
                _containerColor.Advance(time, target.Colors.Container));
            return new(Math.Clamp(label, 0, 1), Math.Clamp(placeholder, 0, 1), Math.Clamp(affix, 0, 1), width, colors);
        }

        private static float Sample(ref MaterialEffectsSpring spring, double time, float target, double stiffness, double damping = 1)
            => spring.Advance(time, target, false, damping, stiffness, .001, .02);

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
            => context.BeginTypography<UiRegularTypeface, BodyLargeScale>();

        public static UiInputLayout Measure(UiControlContext context, string label, float width)
        {
            var available = context.LayoutConstraints.MaxWidth;
            var finiteWidth = width > 0 ? width : float.IsFinite(available) ? available : 280;
            var lineHeight = context.BeginTypography<UiRegularTypeface, BodyLargeScale>(hasText: false).LineHeight;
            return new(new(finiteWidth, 0), default, default, default, lineHeight);
        }

        public static UiInputLayout MeasureContent(UiControlContext context, in UiInputLayout local, UiInputOptions options)
        {
            var fieldOptions = (options.PresentationData as FieldDecoration)?.Options;
            var labelHeight = LabelHeight(context);
            var position = LabelPosition(fieldOptions);
            var fieldHeight = position == Material3TextFieldLabelPosition.Inside
                ? MathF.Max(56, local.LineHeight + labelHeight + 16)
                : MathF.Max(56, local.LineHeight + 16);
            return Arrange(context, local, options, new(local.Size.X, fieldHeight + TopReserve(position, labelHeight)));
        }

        public static UiInputLayout Arrange(UiControlContext context, in UiInputLayout local, UiInputOptions options,
            UiVector2 allocatedSize) => ArrangeFrame(context, local, options, allocatedSize, multiline: false);

        internal static UiInputLayout ArrangeFrame(UiControlContext context, in UiInputLayout local, UiInputOptions options,
            UiVector2 allocatedSize, bool multiline)
        {
            var decoration = options.PresentationData as FieldDecoration;
            var labelHeight = LabelHeight(context);
            var position = LabelPosition(decoration?.Options);
            var top = MathF.Min(allocatedSize.Y, TopReserve(position, labelHeight));
            var field = new UiRect(0, top, allocatedSize.X, allocatedSize.Y - top);
            var rtl = context.RightToLeft;
            var hasLeading = local.HasBeforeChild || decoration?.Options.LeadingIcon.HasValue == true;
            var hasTrailing = local.HasAfterChild || decoration?.Options.TrailingIcon.HasValue == true;

            // Reserve an editable strip before distributing the remaining width among decorations.
            var spare = MathF.Max(0, field.Width - FieldEditableMinimum);
            var leading = hasLeading ? FieldSlotSize : 0;
            var trailing = hasTrailing ? FieldSlotSize : 0;
            FitPair(ref leading, ref trailing, spare);
            var startPadding = hasLeading ? 4f : FieldPadding;
            var endPadding = hasTrailing ? 4f : FieldPadding;
            FitPair(ref startPadding, ref endPadding, spare - leading - trailing);
            var innerStart = leading + startPadding;
            var innerEnd = field.Width - trailing - endPadding;
            var prefix = AffixWidth(context, decoration?.Options.Prefix);
            var suffix = AffixWidth(context, decoration?.Options.Suffix);
            FitPair(ref prefix, ref suffix, spare - innerStart - trailing - endPadding);

            var editHeight = MathF.Min(local.LineHeight, field.Height);
            var editorTop = multiline ? MathF.Min(field.Height - editHeight, MultilineTop(position, labelHeight))
                : position == Material3TextFieldLabelPosition.Inside
                ? MathF.Min(field.Height - editHeight, labelHeight + 8)
                : (field.Height - editHeight) / 2;
            var content = InField(field, innerStart + prefix, innerEnd - suffix,
                field.Y + editorTop, editHeight, rtl);
            var hit = InField(field, local.HasBeforeChild ? leading : 0, field.Width - (local.HasAfterChild ? trailing : 0),
                field.Y, field.Height, rtl);
            return local with
            {
                Size = allocatedSize,
                Field = field,
                Content = content,
                Editing = content,
                Interaction = hit,
                AlignTextRight = rtl,
                Before = hasLeading ? Slot(field, 0, leading, rtl) : null,
                After = hasTrailing ? Slot(field, field.Width - trailing, trailing, rtl) : null,
                LabelLane = InField(field, innerStart, innerEnd, field.Y, field.Height, rtl),
            };
        }

        public static void Paint(UiControlContext context, string label, in UiInputLayout layout, in UiInputEditResult edit)
        {
            var occupied = edit.Text.Length != 0 || !string.IsNullOrEmpty(edit.CompositionText);
            var paint = PaintChrome(context, label, layout, edit.Active || edit.FocusWithin, occupied, multiline: false);
            if (!occupied && paint.Visual.PlaceholderOpacity > 0)
                PaintText(context, layout.Options.Placeholder, layout.Content, paint.Placeholder, context.RightToLeft);
            context.PaintEditableText(layout, edit, paint.Text);
        }

        public static void PaintAutofillHighlight(UiControlContext context, in UiInputLayout layout)
        {
            var field = layout.Field;
            if (field.Width <= 0 || field.Height <= 0)
                return;
            if (context.Theme.ForcedColors is { } forced)
            {
                var inset = new UiRect(field.X + 3, field.Y + 3, field.Width - 6, field.Height - 6);
                if (inset.Width > 0 && inset.Height > 0)
                    context.Frame(inset, default, forced.Highlight, 1, 1);
                return;
            }

            var decoration = (FieldDecoration)layout.Options.PresentationData!;
            if (decoration.AutofillBrush is { } brush)
            {
                var radius = TStyle.Filled ? FilledCornerRadius(field) : 4;
                var bounds = TStyle.Filled ? field with { Height = field.Height + radius } : field;
                brush.Paint(context, field, bounds, radius);
                return;
            }
            if (decoration.Options.AutofillHighlightGradient is { } gradient)
            {
                var radius = TStyle.Filled ? FilledCornerRadius(field) : 4;
                using var clip = context.Clip(field);
                var bounds = TStyle.Filled ? field with { Height = field.Height + radius } : field;
                gradient.Paint(context, field, bounds, radius, decoration.AutofillStops);
                return;
            }
            var color = decoration.Options.AutofillHighlightColor ?? new UiColor(255, 235, 59, 77);
            if (color.Rgba >> 24 != 0)
                PaintContainer(context, field, color, default, 0, null);
        }

        internal static (FieldVisual Visual, UiInputTextPaint Text, UiColor Placeholder) PaintChrome(
            UiControlContext context, string label, in UiInputLayout layout, bool hasFocus, bool occupied, bool multiline)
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
            var minimized = position == Material3TextFieldLabelPosition.Above || options.AlwaysMinimized || focused || occupied;
            var phase = focused ? FieldPhase.Focused : occupied ? FieldPhase.Occupied : FieldPhase.Empty;
            var ink = ResolveFieldInk(theme, options, TStyle.Filled, enabled, focused, layout.Options.Invalid);
            decoration.SupportingInk = ink.Supporting;

            var hasAffixes = !string.IsNullOrEmpty(options.Prefix) || !string.IsNullOrEmpty(options.Suffix);
            var showPlaceholder = !string.IsNullOrEmpty(layout.Options.Placeholder) && (focused || (minimized && !occupied));
            var targets = new FieldTargets(phase, minimized ? 1 : 0, showPlaceholder ? 1 : 0, minimized && hasAffixes ? 1 : 0,
                focused ? 2 : 1, ink.Chrome, enabled);
            var paintBounds = layout.Field with { Y = layout.Field.Y + layout.Field.Height - layout.Size.Y, Height = layout.Size.Y };
            var visual = decoration.Advance(context, paintBounds, targets, colors.OnSurface,
                options.ReducedMotion || context.Immediate.HostPrefersReducedMotion || forced.HasValue,
                Material3Theme.IsExpressive(theme));

            PaintLabelAndContainer(context, label, layout, position, options, visual, multiline);
            PaintIcon(context, decoration.Leading, layout.Before, ink.LeadingIcon);
            PaintIcon(context, decoration.Trailing, layout.After, ink.TrailingIcon);
            var content = layout.Content;
            var rtl = context.RightToLeft;
            if (visual.AffixOpacity > 0)
            {
                var lane = layout.LabelLane!.Value;
                var left = new UiRect(lane.X, content.Y, MathF.Max(0, content.X - lane.X - AffixGap), content.Height);
                var right = new UiRect(content.X + content.Width + AffixGap, content.Y,
                    MathF.Max(0, lane.X + lane.Width - content.X - content.Width - AffixGap), content.Height);
                PaintText(context, options.Prefix, rtl ? right : left,
                    Material3Theme.WithOpacity(ink.Prefix, visual.AffixOpacity), rtl);
                PaintText(context, options.Suffix, rtl ? left : right,
                    Material3Theme.WithOpacity(ink.Suffix, visual.AffixOpacity), !rtl);
            }
            var toolbar = new UiTouchTextToolbarStyle(forced?.Canvas ?? colors.SurfaceContainerHigh ?? colors.SurfaceContainer,
                forced?.CanvasText ?? colors.OnSurface, forced?.Highlight ?? colors.SurfaceContainerHighest ?? colors.SurfaceContainer,
                forced?.HighlightText ?? colors.OnSurface,
                forced?.CanvasText ?? colors.OutlineVariant ?? colors.Outline, decoration.EditMenuLabels);
            var lens = new UiTouchTextMagnifierStyle(
                forced?.Canvas ?? colors.SurfaceContainerHigh ?? colors.SurfaceContainer,
                forced?.CanvasText ?? colors.OutlineVariant ?? colors.Outline);
            return (visual, ink.Text with { TouchToolbar = toolbar, TouchMagnifier = lens },
                Material3Theme.WithOpacity(ink.Placeholder, visual.PlaceholderOpacity));
        }

        private static void PaintLabelAndContainer(UiControlContext context, string label, in UiInputLayout layout,
            Material3TextFieldLabelPosition position, Material3TextFieldOptions options, FieldVisual visual, bool multiline)
        {
            var progress = visual.LabelProgress;
            using var typography = BeginLabelTypography(context, progress);
            var block = context.MeasureTextBlock(label);
            var field = layout.Field;
            var inside = layout.LabelLane!.Value;
            var outside = position != Material3TextFieldLabelPosition.Inside;
            var inset = MathF.Min(FieldPadding, field.Width / 2);
            var minimizedLane = outside ? new UiRect(field.X + inset, field.Y, field.Width - 2 * inset, field.Height) : inside;
            var height = block.Size.Y;
            var startY = field.Y + (multiline ? 16 : (field.Height - height) / 2);
            var endY = position switch
            {
                Material3TextFieldLabelPosition.Above => field.Y - height - 4,
                Material3TextFieldLabelPosition.Cutout => field.Y - height / 2,
                _ => field.Y + 8,
            };
            var y = Mix(startY, endY, progress);
            var lane = new UiRect(Mix(inside.X, minimizedLane.X, progress), y,
                Mix(inside.Width, minimizedLane.Width, progress), height);
            var rtl = context.RightToLeft;
            var startX = AlignLabel(inside, block.Size.X, options.ExpandedLabelAlignment, rtl);
            var endX = AlignLabel(minimizedLane, block.Size.X, options.MinimizedLabelAlignment, rtl);
            var x = Mix(startX, endX, progress);
            var inkWidth = MathF.Min(lane.Width, block.Size.X);

            UiRect? notch = null;
            if (!TStyle.Filled && position == Material3TextFieldLabelPosition.Cutout && inkWidth > 0 && progress > 0)
            {
                var halfInk = inkWidth / 2;
                var middle = lane.X + Math.Clamp(x - lane.X + block.Size.X / 2, halfInk, lane.Width - halfInk);
                var halfWidth = (inkWidth / 2 + 4) * progress;
                var left = MathF.Max(field.X, middle - halfWidth);
                var right = MathF.Min(field.X + field.Width, middle + halfWidth);
                notch = new(left, field.Y, right - left, MathF.Min(field.Height, height / 2 * progress));
            }
            PaintContainer(context, field, visual.Colors.Container, visual.Colors.Border, visual.Width, notch);

            var clipTop = outside ? field.Y - MathF.Min(layout.Size.Y, TopReserve(position, LabelHeight(context))) : field.Y;
            using var clip = context.Clip(new(lane.X, clipTop, lane.Width, field.Y + field.Height - clipTop));
            context.TypographyTextBlock(block, new(x, y, block.Size.X, height), visual.Colors.Label);
        }

        private static float AlignLabel(UiRect lane, float width, Material3TextFieldLabelAlignment alignment, bool rtl)
            => alignment == Material3TextFieldLabelAlignment.Center ? lane.X + (lane.Width - width) / 2
                : (alignment == Material3TextFieldLabelAlignment.Start) == rtl ? lane.X + lane.Width - width : lane.X;

        private static UiControlTypographyScope BeginLabelTypography(UiControlContext context, float progress)
            => progress <= 0 ? default : progress >= 1 ? context.BeginTypography<UiRegularTypeface, BodySmallScale>()
                : context.BeginTypography<UiRegularTypeface>(
                    Mix(BodyLargeScale.FontSize, BodySmallScale.FontSize, progress),
                    Mix(BodyLargeScale.LineHeight, BodySmallScale.LineHeight, progress),
                    Mix(BodyLargeScale.LetterSpacing, BodySmallScale.LetterSpacing, progress));

        private static void PaintContainer(UiControlContext context, UiRect field, UiColor fill, UiColor border,
            float thickness, UiRect? notch)
        {
            if (field.Width <= 0 || field.Height <= 0)
                return;
            if (TStyle.Filled)
            {
                using var clip = context.Clip(field);
                var radius = FilledCornerRadius(field);
                context.Frame(field with { Height = field.Height + radius }, fill, default, radius, 0);
                var stroke = Math.Clamp(thickness, 0, field.Height);
                context.Frame(new(field.X, field.Y + field.Height - stroke, field.Width, stroke), border, default, 0, 0);
                return;
            }
            if (notch is not { Width: > 0, Height: > 0 } gap)
            {
                context.Frame(field, fill, border, 4, thickness);
                return;
            }

            // Exclude the cutout from the stroke so a custom parent background shows through.
            if (fill.Rgba >> 24 != 0)
                context.Frame(field, fill, default, 4, 0);
            PaintStroke(new(field.X, field.Y, gap.X - field.X, field.Height));
            var gapRight = gap.X + gap.Width;
            PaintStroke(new(gapRight, field.Y, field.X + field.Width - gapRight, field.Height));
            PaintStroke(new(gap.X, field.Y + gap.Height, gap.Width, field.Height - gap.Height));

            void PaintStroke(UiRect clipBounds)
            {
                if (clipBounds.Width <= 0 || clipBounds.Height <= 0)
                    return;
                using var clip = context.Clip(clipBounds);
                context.Frame(field, default, border, 4, thickness);
            }
        }

        private static float FilledCornerRadius(UiRect field) => MathF.Min(4, MathF.Min(field.Width / 2, field.Height));

        internal static float LabelHeight(UiControlContext context)
            => context.BeginTypography<UiRegularTypeface, BodySmallScale>(hasText: false).LineHeight;

        internal static Material3TextFieldLabelPosition LabelPosition(Material3TextFieldOptions? options)
            => options?.LabelPosition is { } position && position != Material3TextFieldLabelPosition.Default ? position
                : TStyle.Filled ? Material3TextFieldLabelPosition.Inside : Material3TextFieldLabelPosition.Cutout;

        internal static float TopReserve(Material3TextFieldLabelPosition position, float labelHeight) => position switch
        {
            Material3TextFieldLabelPosition.Cutout => labelHeight / 2,
            Material3TextFieldLabelPosition.Above => labelHeight + 4,
            _ => 0,
        };

        private static float AffixWidth(UiControlContext context, string? text)
            => string.IsNullOrEmpty(text) ? 0 : context.MeasureTextBlock(text).Size.X + AffixGap;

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
            using var clip = context.Clip(bounds);
            var block = context.MeasureTextBlock(text);
            context.TypographyTextBlock(block, bounds, color, rightAlign ? UiItemHorizontalAlign.Right : UiItemHorizontalAlign.Left);
        }
    }

    private static float MultilineTop(Material3TextFieldLabelPosition position, float labelHeight)
        => position == Material3TextFieldLabelPosition.Inside ? labelHeight + 8 : FieldPadding;
}
