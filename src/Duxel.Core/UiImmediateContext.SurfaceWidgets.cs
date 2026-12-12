namespace Duxel.Core;

internal enum UiSurfaceInputKind { Click, Select, Toggle }
internal enum UiSurfaceLongPress { None, Activate, SuppressClick }

internal interface IUiSurfaceInput
{
    string Label { get; }
    bool Enabled { get; }
    UiSurfaceInputKind Kind { get; }
    bool Value { get; }
    UiAccessibilityRole AccessibilityRole => Kind switch
    {
        UiSurfaceInputKind.Select => UiAccessibilityRole.Option,
        UiSurfaceInputKind.Toggle => UiAccessibilityRole.Checkbox,
        _ => UiAccessibilityRole.Button
    };
    Action? LongPressAction => null;
    string? LongPressLabel => null;
    bool InheritsExpansionAction => false;
    UiSurfaceLongPress TrackLongPress(UiImmediateContext ui, UiButtonInteraction interaction) => UiSurfaceLongPress.None;
    void Activate();
    void PaintInteraction(UiImmediateContext ui, UiControlContext context, UiRect surface, UiRoundedSurfaceStyle style,
        UiButtonInteraction interaction);
}

public sealed partial class UiImmediateContext
{
    internal UiButtonInteraction ProcessInteractiveSurface(IUiSurfaceInput input, UiControlContext context, UiRect bounds) =>
        RenderInteractiveSurfaceChild(input, null, context, bounds, bounds);

    private UiButtonInteraction RenderInteractiveSurfaceChild(IUiSurfaceInput input, UiWidget? child,
        UiControlContext context, UiRect surface, UiRect bounds)
    {
        const string key = UiControlWidget.PrimaryControlId;
        var id = ResolveId(key);
        ClaimAccessibilityField(id);
        ClaimTooltipAccessibilityTarget(id);
        var parent = _accessibilityParent;
        var claims = _focusGroupPointerClaims;
        if (child is not null)
        {
            _accessibilityParent = id;
            _focusGroupPointerDepth++;
            try { RenderAllocatedChild(_builder, child, bounds, surface, constrainLayout: true); }
            finally
            {
                _focusGroupPointerDepth--;
                _accessibilityParent = parent;
            }
        }

        var childOwnsPointer = claims != _focusGroupPointerClaims && _state.ActiveId != id;
        if (!input.Enabled)
            PushItemFlag(UiItemFlags.Disabled, true);
        try
        {
            UiButtonInteraction interaction;
            using (new LayoutPointerBlockScope(this, childOwnsPointer))
                interaction = UiReleaseButtonBehavior.Process(context, key, surface);
            var hold = input.TrackLongPress(this, interaction);
            var longPress = input.LongPressAction;
            var longPressLabel = longPress is null ? null : input.LongPressLabel ?? "Long press";
            var longPressRequest = longPress is null ? null : _accessibility?.Take(id, UiAccessibilityAction.LongPress);
            if (longPressRequest is not null)
                longPressRequest.Result = RadioAccessibilityAvailability(true, IntersectRect(CurrentClipRect, surface));
            var longPressed = hold == UiSurfaceLongPress.Activate || longPressRequest is { Result: UiAccessibilityResult.Success };
            if (longPressed)
            {
                using (BeginControlActivation(key))
                    longPress!();
                _requestFrame?.Invoke();
            }
            if (hold != UiSurfaceLongPress.None)
                interaction = interaction with { Activated = false };

            var kind = input.Kind;
            var command = kind switch
            {
                UiSurfaceInputKind.Select => UiAccessibilityAction.Select,
                UiSurfaceInputKind.Toggle => UiAccessibilityAction.Toggle,
                _ => UiAccessibilityAction.Invoke
            };
            var request = _accessibility?.Take(id, command);
            if (request is null && kind == UiSurfaceInputKind.Select)
                request = _accessibility?.Take(id, UiAccessibilityAction.AddToSelection);
            if (request is not null)
                request.Result = RadioAccessibilityAvailability(true, IntersectRect(CurrentClipRect, surface));

            if (interaction.Activated || request is { Result: UiAccessibilityResult.Success })
            {
                var before = input.Value;
                using (BeginControlActivation(key))
                    input.Activate();
                if (request is { Result: UiAccessibilityResult.Success } &&
                    (kind == UiSurfaceInputKind.Select && !input.Value ||
                     kind == UiSurfaceInputKind.Toggle && input.Value == before))
                    request.Result = UiAccessibilityResult.InvalidOperation;
                _requestFrame?.Invoke();
                interaction = interaction with { Activated = true };
            }
            if (kind == UiSurfaceInputKind.Select && _accessibility?.Take(id, UiAccessibilityAction.Deselect) is { } deselect)
            {
                deselect.Result = RadioAccessibilityAvailability(true, IntersectRect(CurrentClipRect, surface));
                if (deselect.Result == UiAccessibilityResult.Success && input.Value)
                    deselect.Result = UiAccessibilityResult.InvalidOperation;
            }
            ExposeAccessibility(id, parent, input.AccessibilityRole, input.Label, surface, valuePattern: false, literalLabel: true,
                toggleState: kind == UiSurfaceInputKind.Toggle
                    ? input.Value ? UiAccessibilityToggleState.On : UiAccessibilityToggleState.Off : null,
                selected: kind == UiSurfaceInputKind.Select ? input.Value : null, longPressLabel: longPressLabel,
                inheritsExpansionAction: input.InheritsExpansionAction);
            if (longPressed)
                _accessibility?.MarkInvoked(id, longPress: true);
            return interaction;
        }
        finally
        {
            if (!input.Enabled)
                PopItemFlag();
        }
    }
}
