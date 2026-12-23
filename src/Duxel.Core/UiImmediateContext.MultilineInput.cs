namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    public bool InputTextMultiline<TBehavior, TPresentation>(string label, ref string value, int maxLength,
        float width = 0, float height = 0, UiMultilineInputOwner? owner = null, bool constrainLayout = false)
        where TBehavior : IUiMultilineInputBehavior where TPresentation : IUiMultilineInputPresentation =>
        InputTextMultiline<TBehavior, TPresentation>(label, label, ref value, maxLength, width, height, owner, constrainLayout);

    public bool InputTextMultiline<TBehavior, TPresentation>(string label, ref string value, int maxLength,
        UiMultilineInputOptions options, float width = 0, float height = 0,
        UiMultilineInputOwner? owner = null, bool constrainLayout = false)
        where TBehavior : IUiMultilineInputBehavior where TPresentation : IUiMultilineInputPresentation =>
        InputTextMultiline<TBehavior, TPresentation>(label, label, ref value, maxLength, width, height, owner, constrainLayout, options);

    internal bool InputTextMultiline<TBehavior, TPresentation>(string id, string label, ref string value, int maxLength,
        float width, float height, UiMultilineInputOwner? owner, bool constrainLayout, UiMultilineInputOptions options = default,
        UiInputChildren? children = null)
        where TBehavior : IUiMultilineInputBehavior where TPresentation : IUiMultilineInputPresentation
        => InputTextMultiline<TBehavior, TPresentation>(id, label, ref value, maxLength, width, height, owner,
            constrainLayout, out _, options, children);

    internal bool InputTextMultiline<TBehavior, TPresentation>(string id, string label, ref string value, int maxLength,
        float width, float height, UiMultilineInputOwner? owner, bool constrainLayout, out bool submitted,
        UiMultilineInputOptions options, UiInputChildren? children, UiTextInputNavigation? navigation = null)
        where TBehavior : IUiMultilineInputBehavior where TPresentation : IUiMultilineInputPresentation
    {
        EnsureNotMeasuring();
        ArgumentNullException.ThrowIfNull(label);
        if (maxLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxLength));
        owner?.Validate();
        var context = new UiControlContext(this);
        using var textMotion = BeginEditorTextMotion(options.TextMotion);
        using var typography = TPresentation.BeginText<TPresentation>(context, options);
        using var textGeometry = BeginTextEditorGeometry(options.TextGeometricTransform);
        using var shaping = BeginEditorShaping(options.Shaping);
        if (options.ValidationState?.Value == true)
            options = options with { Invalid = true };
        var resolvedId = ResolveId(id);
        var local = PrepareMultiline<TPresentation>(context, width, height, constrainLayout, options, value, owner, children, resolvedId);
        var origin = AdvanceCursor(local.Size);
        var layout = local.At(origin);
        layout.Validate();
        if ((children?.Before.HasValue == true && layout.Frame?.Before is null)
            || (children?.After.HasValue == true && layout.Frame?.After is null))
            throw new InvalidOperationException("Multiline arrangement must provide bounds for each owned input slot.");
        using var clip = BeginControlClip(layout.Root);
        owner?.Bind(this, resolvedId);
        layout = layout with
        {
            InputOwner = owner
        };
        if (layout.Wrap)
            layout = layout with
            {
                VisualLines = owner?.Lines ?? new UiVisualTextLines()
            };
        ClaimAccessibilityField(resolvedId);
        var parent = _accessibilityParent;
        _accessibilityParent = resolvedId;
        var capture = children is { Before: not null } or { After: not null } ? BeginInputSlotCapture() : null;
        var completed = false;
        try
        {
            ClaimFieldFocus(resolvedId, layout.Field);
            var beforeFocused = children?.Before is { } before &&
                RenderSlot(before, layout.Frame!.Value.Before!.Value, _state.ActiveId == resolvedId || _state.FocusedId == resolvedId, before: true);
            if (options.SearchClearLabel is { } clearLabel && !options.ReadOnly && layout.Frame?.After is { } clearBounds)
            {
                var clearName = ResolveCachedIdentifier(id, "##clear", false);
                var clearId = ResolveId(clearName);
                var clear = ProcessSearchClear(resolvedId, clearName, clearId, clearBounds, UiButtonActivation.Press);
                if (clear.Activated)
                    _imeHandler?.DiscardComposition(resolvedId);
                layout = layout with { SearchClear = clear };
                ExposeSearchClear(resolvedId, clearId, clearLabel, clearBounds);
            }
            RestoreTextInputPosition(navigation, resolvedId, value);
            UiMultilineEditResult edit;
            bool down;
            using (var preview = PreviewTextInputDown(resolvedId, navigation))
            {
                down = preview.Taken;
                edit = TBehavior.Process(context, resolvedId, ref value, maxLength, layout);
            }
            var afterFocused = children?.After is { } after &&
                RenderSlot(after, layout.Frame!.Value.After!.Value, edit.Active || beforeFocused, before: false);
            edit = edit with
            {
                FocusWithin = beforeFocused || afterFocused,
                ExternalInteractions = ObserveTextInteraction(owner?.Interaction, resolvedId, edit.Hovered),
            };
            if (TBehavior.AccessibilityValue)
                edit = ApplyMultilineAccessibilityScroll(resolvedId, layout, edit);
            TPresentation.PaintLabeled<TPresentation>(context, GetDisplayLabel(label), layout, edit);
            ObserveMultilineTextLayout(layout, edit);
            CompleteMultilineInput(resolvedId, layout, edit, owner?.Scrollbars);
            var content = edit.VisualContent ?? layout.ContentBounds;
            var scroll = new UiAccessibilityScrollInfo(new(content.Width, content.Height), new(edit.ContentWidth, edit.ContentHeight), new(edit.ScrollX, edit.ScrollY));
            ExposeAccessibility(resolvedId, parent, TPresentation.EditorRole, label, layout.Frame?.Field ?? layout.Field,
                edit.AccessibilityText?.Content.Text ?? value,
                layout.Options.ReadOnly, maxLength, TBehavior.AccessibilityFocus, TBehavior.AccessibilityValue,
                scroll: TBehavior.AccessibilityValue && CanPublishScroll(IntersectRect(CurrentClipRect, content), scroll) ? scroll : null,
                hint: layout.Options.Placeholder, multiline: true, invalid: layout.Options.Invalid,
                textInfo: TBehavior.AccessibilityValue ? edit.AccessibilityText : null,
                textLayout: TBehavior.AccessibilityValue ? CaptureMultilineTextLayout(resolvedId, edit.AccessibilityText, layout, edit,
                    reusePositionIndependentGeometry: true) : null,
                itemStatus: navigation?.ItemStatus);
            if (TBehavior.AccessibilityValue)
                _accessibility?.CaptureScrollViewport(resolvedId, content, CurrentClipRect, scroll);
            _lastItemPos = origin;
            _lastItemSize = local.Size;
            _lastItemId = resolvedId;
            _lastItemFlags = _currentItemFlags;
            _lastItemEdited = edit.Changed;
            if (capture is not null)
                _builder.AppendDeferredFrom(capture);
            completed = true;
            if (edit.IsAutofilled && IsPresentationPass)
                TPresentation.PaintAutofillHighlight(context, layout);
            submitted = edit.Submitted;
            ObserveTextInputNavigation(navigation, resolvedId, layout.Field, down && !edit.HadImeCommit);
            return edit.Changed;
        }
        finally
        {
            if (capture is not null)
                EndInputSlotCapture(capture, completed);
            _accessibilityParent = parent;
        }

        bool RenderSlot(UiInputSlot slot, UiRect bounds, bool focused, bool before)
        {
            focused |= IsHostWindowActive && ((owner?.Interaction?.External ?? UiInteraction.None) & UiInteraction.Focus) != 0;
            if (TPresentation.SlotColor(context, options, focused, before) is not { } color)
                return RenderAllocatedChild(capture!, slot.Content, bounds, layout.Root);
            using var defaults = BeginTextDefaults(new(Color: color));
            PushStyleColor(UiStyleColor.Text, color);
            try { return RenderAllocatedChild(capture!, slot.Content, bounds, layout.Root); }
            finally { PopStyleColor(); }
        }
    }

    internal UiVector2 MeasureMultiline<TPresentation>(float width, float height, UiMultilineInputOptions options = default,
        string? value = null, UiMultilineInputOwner? owner = null, UiInputChildren? children = null, string? inputId = null)
        where TPresentation : IUiMultilineInputPresentation
    {
        var context = new UiControlContext(this);
        using var textMotion = BeginEditorTextMotion(options.TextMotion);
        using var typography = TPresentation.BeginText<TPresentation>(context, options);
        using var textGeometry = BeginTextEditorGeometry(options.TextGeometricTransform);
        using var shaping = BeginEditorShaping(options.Shaping);
        var resolvedId = inputId is null ? null : ResolveId(inputId);
        return PrepareMultiline<TPresentation>(context, width, height, true, options, value, owner, children, resolvedId).Size;
    }

    private UiMultilineInputLayout PrepareMultiline<TPresentation>(UiControlContext context,
        float width, float height, bool constrainLayout, UiMultilineInputOptions options,
        string? value, UiMultilineInputOwner? owner, UiInputChildren? children, string? resolvedId) where TPresentation : IUiMultilineInputPresentation
    {
        if (!float.IsFinite(width) || width < 0 || !float.IsFinite(height) || height < 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Multiline extents must be finite and nonnegative.");
        options.Validate();
        owner?.ConfigureDisplayTransformation(options);
        options = options with
        {
            Invalid = options.Invalid || (_currentField?.Invalid ?? false)
        };
        var natural = TPresentation.Measure(context, width, height);
        natural = natural with
        {
            Options = options,
            Wrap = options.Wrap ?? natural.Wrap
        };
        if (TPresentation.MeasuresValue || TPresentation.SupportsChildren)
        {
            var measuredWidth = constrainLayout ? ConstrainLayoutWidth(natural.Size.X) : natural.Size.X;
            var measuredValue = value ?? string.Empty;
            if (!options.ReadOnly)
                measuredValue = SanitizeText(measuredValue, multiline: true, preserveLineBreaks: options.PreserveLineBreaks);
            if (TPresentation.MeasuresValue && IsControlEnabled && !options.ReadOnly
                && resolvedId is not null && _state.ActiveId == resolvedId
                && _imeHandler?.GetCompositionText() is { Length: > 0 } preedit)
            {
                var caret = ClampCaret(measuredValue, _state.GetCursor(resolvedId, measuredValue.Length));
                var selection = ClampSelection(_state.GetSelection(resolvedId), measuredValue.Length, caret);
                var composing = SanitizeText(preedit, multiline: true, preserveLineBreaks: options.PreserveLineBreaks);
                natural = natural with
                {
                    MeasurementComposition = (UiCompositionTextMap.FromSelection(selection, caret, composing.Length), composing)
                };
            }
            natural = TPresentation.MeasureContent(context, natural, measuredWidth, measuredValue, owner,
                children?.Before, children?.After);
        }
        natural.Validate();
        if (natural.Root.X != 0 || natural.Root.Y != 0)
            throw new InvalidOperationException("A multiline presentation must measure its root at the local origin.");
        if (!constrainLayout)
            return natural;
        var size = CurrentLayoutConstraints.Constrain(natural.Size);
        if (size == natural.Size)
            return natural;
        var allocated = TPresentation.Arrange(context, natural, size);
        allocated = allocated with
        {
            Options = options,
            Wrap = options.Wrap ?? allocated.Wrap
        };
        allocated.Validate();
        if (allocated.Root.X != 0 || allocated.Root.Y != 0 || allocated.Size != size)
            throw new InvalidOperationException("Multiline arrangement changed the assigned root allocation.");
        return allocated;
    }
}
