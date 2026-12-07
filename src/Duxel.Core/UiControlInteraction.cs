namespace Duxel.Core;

/// <summary>Publishes a rendered control's input and reads interactions emitted by other producers.</summary>
internal sealed class UiControlInteraction : IDisposable
{
    private readonly UiInteractionSource _source;
    private readonly Action _invalidate;
    private UiInteraction _local;
    private bool _disposed;

    internal UiControlInteraction(UiInteractionSource source, Action invalidate)
    {
        _source = source;
        _invalidate = invalidate;
        _source.ContributionsChanged += invalidate;
    }

    internal UiImmediateContext? Owner { get; set; }
    internal ulong LastSeen { get; set; }
    internal bool IsActive => _local != UiInteraction.None;

    internal UiInteraction Update(UiImmediateContext ui, UiButtonInteraction input, bool enabled, bool dragged = false)
    {
        if (_disposed)
            return UiInteraction.None;
        var local = UiInteraction.None;
        if (enabled && ui.IsHostWindowActive)
        {
            if (input.Hovered && !ui.IsTouchContact)
                local |= UiInteraction.Hover;
            if (input.Held)
                local |= UiInteraction.Press;
            if (dragged)
                local |= UiInteraction.Drag;
            if (input.Focused)
                local |= UiInteraction.Focus;
        }
        if (local != UiInteraction.None)
            ui.TrackControlInteraction(this);
        Publish(local);
        return enabled && ui.IsHostWindowActive ? _source.ActiveExcept(_local) : UiInteraction.None;
    }

    internal void Clear()
    {
        Owner = null;
        Publish(UiInteraction.None);
    }

    private void Publish(UiInteraction next)
    {
        var previous = _local;
        _local = next;
        _source.ReplaceContribution(previous, next);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _source.ContributionsChanged -= _invalidate;
        Clear();
    }
}

public sealed partial class UiImmediateContext
{
    private List<UiControlInteraction>? _controlInteractions;

    internal void TrackControlInteraction(UiControlInteraction control)
    {
        if (control.Owner != this)
        {
            control.Owner = this;
            (_controlInteractions ??= []).Add(control);
        }
        control.LastSeen = _drawDataFrameId;
    }

    internal void EndControlInteractions(bool clearAll = false)
    {
        if (_controlInteractions is not { } controls)
            return;
        var retained = 0;
        for (var index = 0; index < controls.Count; index++)
        {
            var control = controls[index];
            if (control.Owner != this)
                continue;
            if (clearAll || !control.IsActive || control.LastSeen != _drawDataFrameId)
                control.Clear();
            else
                controls[retained++] = control;
        }
        controls.RemoveRange(retained, controls.Count - retained);
    }
}
