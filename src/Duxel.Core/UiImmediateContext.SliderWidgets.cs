namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private string? _editedSliderId;
    private (string Id, float Origin, float Value)? _relativeSliderDrag;
    internal UiRect ControlClipRect=>CurrentClipRect;
    public bool Slider<TBehavior,TPresentation>(string id,ref float value,UiSliderOptions options,UiVector2 size=default)
        where TBehavior:IUiSliderBehavior where TPresentation:IUiSliderPresentation
        =>Slider<TBehavior,TPresentation>(id,ref value,options,size,false);
    public bool Slider<TBehavior,TPresentation>(string id,ref float value,UiSliderOptions options,UiVector2 size,bool constrainLayout)
        where TBehavior:IUiSliderBehavior where TPresentation:IUiSliderPresentation
        => Slider<TBehavior, TPresentation>(id, id, ref value, options, size, constrainLayout);
    internal bool Slider<TBehavior, TPresentation>(string id, string label, ref float value, UiSliderOptions options,
        UiVector2 size, bool constrainLayout, UiSliderOverlay? overlay = null)
        where TBehavior : IUiSliderBehavior where TPresentation : IUiSliderPresentation
    {
        options.Validate();options.Clamp(value);
        var context=new UiControlContext(this);
        var layout=MeasureSliderLocal<TPresentation>(context,options,size,constrainLayout);
        var cursor=AdvanceCursor(layout.Size);var bounds=new UiRect(cursor.X,cursor.Y,layout.Size.X,layout.Size.Y);
        var result=TBehavior.Process(context,id,bounds,layout,options,value);
        var resolvedId = ResolveId(id);
        ClaimAccessibilityField(resolvedId);
        var next = result.Value;
        if (ApplyAccessibilityRangeValue(resolvedId, bounds, options, ref next))
        {
            result = result with { Value = next, Changed = true };
            _lastItemEdited = true;
            _requestFrame?.Invoke();
        }
        if(result.Changed)value=result.Value;
        var clip=IntersectRect(CurrentClipRect,bounds);
        if (clip.Width > 0 && clip.Height > 0)
        {
            TPresentation.Paint(context, bounds, layout, options, result);
            overlay?.Invoke(this, bounds, layout, options, result, null);
        }
        ExposeAccessibility(resolvedId, _accessibilityParent, UiAccessibilityRole.Slider, label, bounds, valuePattern : false,
            range : new UiAccessibilityRangeInfo(result.Value, options.Minimum, options.Maximum, options.SmallChange,
                ((double)options.Maximum - options.Minimum) / 10) { Vertical = options.Vertical });
        return result.Changed;
    }
    internal UiSliderInteraction ProcessSlider(string id,UiRect bounds,UiSliderLayout layout,UiSliderOptions options,float value,
        UiRect? hitBounds = null)
    {
        var control=ProcessButton<RangeControlKeys>(id,hitBounds ?? bounds,UiButtonActivation.Press);
        _lastItemEdited=false;
        var next=options.Clamp(value);
        if(!IsControlEnabled)return new(next,false,control);
        var reversed = options.IsReversedInLayout(RightToLeft);
        if (control.Held && _leftMouseDown && _lastItemId is { } captureId)
        {
            var track=layout.Track;
            if (options.PointerUnitsPerPixel is { } units)
            {
                var position = options.Vertical ? -_mousePosition.Y : _mousePosition.X;
                if (_leftMousePressed || _relativeSliderDrag is not { } drag || drag.Id != captureId)
                    _relativeSliderDrag = drag = (captureId, position, next);
                var delta = (double)position - drag.Origin;
                next = delta == 0 ? drag.Value : options.Snap(drag.Value + delta * (reversed ? -units : units));
            }
            else if ((options.Vertical ? track.Height : track.Width) > 0)
            {
                var fraction = options.Vertical ? 1 - (_mousePosition.Y - bounds.Y - track.Y) / track.Height
                    : (_mousePosition.X - bounds.X - track.X) / track.Width;
                fraction = Math.Clamp(fraction,0,1);
                if (reversed) fraction = 1 - fraction;
                next = options.Snap(options.Minimum + (double)fraction * (options.Maximum - options.Minimum));
            }
            if (options.CoalescePointerMoves && (options.PointerUnitsPerPixel.HasValue ||
                (options.Vertical ? track.Height : track.Width) > 0))
            {
                _state.PointerMoveCoalescing = (captureId, null);
                _state.AbsolutePointerMoveOwner = captureId;
            }
        }
        else if (_relativeSliderDrag is { } drag && drag.Id == _lastItemId)
            _relativeSliderDrag = null;
        if(control.Focused)
        {
            foreach(var key in _keyEvents)
            {
                if(!key.IsDown||(key.Modifiers&(KeyModifiers.Ctrl|KeyModifiers.Alt|KeyModifiers.Super))!=0)continue;
                var reverse=options.Reversed?-1:1;
                var horizontalSign = reversed ? -1 : 1;
                double? candidate=key.Key switch
                {
                    UiKey.LeftArrow=>next-options.SmallChange*horizontalSign,
                    UiKey.RightArrow=>next+options.SmallChange*horizontalSign,
                    UiKey.DownArrow=>next-options.SmallChange*reverse,
                    UiKey.UpArrow=>next+options.SmallChange*reverse,
                    UiKey.Home=>options.Minimum,
                    UiKey.End=>options.Maximum,
                    UiKey.PageUp=>next+(options.Maximum-options.Minimum)/10d,
                    UiKey.PageDown=>next-(options.Maximum-options.Minimum)/10d,
                    _=>null
                };
                if(candidate is {} amount)next=options.Snap(amount);
            }
        }
        var changed=next!=options.Clamp(value);
        if(changed){_lastItemEdited=true;if(control.Held)_editedSliderId=_lastItemId;_requestFrame?.Invoke();}
        if(!control.Held&&_editedSliderId==_lastItemId&&_state.PreviousActiveId==_lastItemId)_lastItemEdited=true;
        return new(next,changed,control);
    }
}
