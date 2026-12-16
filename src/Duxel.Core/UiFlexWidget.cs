namespace Duxel.Core;

public enum UiMainAxisSize {Max,Min}
public enum UiMainAxisAlignment {Start,Center,End,SpaceBetween,SpaceAround,SpaceEvenly}
public enum UiCrossAxisAlignment {Start,Center,End,Stretch,FirstBaseline,LastBaseline}
public readonly record struct UiFlexOptions(float Spacing=0,UiMainAxisSize MainAxisSize=UiMainAxisSize.Max,
    UiMainAxisAlignment MainAxisAlignment=UiMainAxisAlignment.Start,UiCrossAxisAlignment CrossAxisAlignment=UiCrossAxisAlignment.Start)
{
    /// <summary>Aligns horizontal children from the leading edge in right-to-left layouts.</summary>
    public bool MirrorInRightToLeft { get; init; }
    public UiFlexOptions Validate()
    {if(!float.IsFinite(Spacing)||Spacing<0||(uint)MainAxisSize>1||(uint)MainAxisAlignment>5||(uint)CrossAxisAlignment>5)throw new ArgumentOutOfRangeException(nameof(UiFlexOptions));return this;}
}
public interface IUiLayoutAxis {static abstract bool Horizontal {get;} static virtual bool CanRetainMeasurement=>false;}
public readonly struct UiHorizontalAxis:IUiLayoutAxis {public static bool Horizontal=>true;public static bool CanRetainMeasurement=>true;}
public readonly struct UiVerticalAxis:IUiLayoutAxis {public static bool Horizontal=>false;public static bool CanRetainMeasurement=>true;}

/// <summary>Measures owned children and assigns positions using a statically selected layout axis.</summary>
public class UiFlexWidget<TAxis>:UiMultiChildWidget where TAxis:IUiLayoutAxis
{
    private UiVector2[] _sizes;
    private UiFlexParentData[]? _flexData;
    private UiTextBaselines[]? _childBaselines;
    private UiTextBaselines _measuredBaselines;
    private bool _measuredChildBaselines;
    private float _alignmentBaseline;
    private UiFlexOptions _options;
    private UiRetainedLayout<UiVector2>? _retained;
    private UiWidget? _directContactOwner;
    protected override bool CanRetainArrangement=>TAxis.CanRetainMeasurement;
    protected override bool CanRetainMeasurement=>_retained is {IsValid:true};
    // Let plain padding pass through the parent clip. Each flex child still opts
    // into painting beyond its allocation, up to the nearest real viewport.
    internal override bool AllowsContentOverflow => true;
    internal override void InvalidateRetainedMeasurement()=>_retained?.Invalidate();
    public UiFlexWidget(UiWidget[] children,UiFlexOptions options=default,UiWidgetIdentity identity=UiWidgetIdentity.Instance):base(ValidateOptions(children,options),identity)
    {
        _options=options;_sizes=new UiVector2[children.Length];
    }
    private static void ValidateAxis(UiFlexOptions options)
    {
        options.Validate();
        if (!TAxis.Horizontal && options.CrossAxisAlignment is UiCrossAxisAlignment.FirstBaseline or UiCrossAxisAlignment.LastBaseline)
            throw new ArgumentException("Baseline alignment requires a horizontal layout.", nameof(options));
    }
    private static UiWidget[] ValidateOptions(UiWidget[] children,UiFlexOptions options){ValidateAxis(options);return children;}
    public UiFlexOptions Options {get=>_options;set{ThrowIfDisposed();ValidateAxis(value);if(_options==value)return;ThrowIfBuilding();_options=value;RequestRebuild();}}
    private UiVector2 MeasureLayout(UiControlContext context, bool render = false)
    {
        var allowed = CanRetainArrangement && context.CanRetainLayoutMeasurement;
        if ((!context.MeasuresTextBaselines || _measuredChildBaselines) &&
            _retained is { } previous && previous.TryGet(context, render, out var size, allowed))
            return size;
        _retained?.Clear();
        var retain = allowed && ChildrenRetainMeasurement;
        var cache = _retained ??= new();
        var attempt = cache.Begin(context);
        var result = MeasureUncachedLayout(context);
        cache.Commit(context, attempt, result, result, retain);
        return result;
    }
    private UiVector2 MeasureUncachedLayout(UiControlContext context)
    {
        var constraints=context.LayoutConstraints.Validate();var horizontal=TAxis.Horizontal;
        var max=horizontal?constraints.MaxWidth:constraints.MaxHeight;
        var crossMax=horizontal?constraints.MaxHeight:constraints.MaxWidth;
        var stretch=_options.CrossAxisAlignment==UiCrossAxisAlignment.Stretch;
        var alignBaselines = _options.CrossAxisAlignment is UiCrossAxisAlignment.FirstBaseline or UiCrossAxisAlignment.LastBaseline;
        _measuredChildBaselines = alignBaselines || context.MeasuresTextBaselines;
        if (_measuredChildBaselines)
            _childBaselines ??= new UiTextBaselines[Children.Length];
        if(stretch&&!float.IsFinite(crossMax))throw new InvalidOperationException("Flex cross-axis stretch requires a bounded cross axis.");
        var crossMin=stretch?crossMax:0;
        UiBoxConstraints ChildConstraints(float minimum,float maximum)=>horizontal
            ?new(minimum,maximum,crossMin,crossMax):new(crossMin,crossMax,minimum,maximum);
        var bounded=float.IsFinite(max);long totalFlex=0;
        var main=(double)_options.Spacing*Math.Max(0,Children.Length-1);var cross=0f;
        if(main>float.MaxValue)throw new InvalidOperationException("Flex spacing exceeds finite layout capacity.");
        UiVector2 MeasureChild(int index, UiFlexParentData data, UiBoxConstraints childConstraints)
        {
            var size = context.MeasureFlexChild(Children[index], data, childConstraints, _measuredChildBaselines, out var baselines);
            if (_measuredChildBaselines)
                _childBaselines![index] = baselines;
            _sizes[index] = size;
            return size;
        }
        for(var i=0;i<Children.Length;i++)
        {
            var data=context.ResolveFlexParentData(Children[i]);
            if(data.HasValue)_flexData??=new UiFlexParentData[Children.Length];
            if(_flexData is not null)_flexData[i]=data??default;
            if(data is {Flex:>0} flex)
            {
                if(!bounded&&(_options.MainAxisSize==UiMainAxisSize.Max||flex.Tight))
                    throw new InvalidOperationException("A flex child cannot fill an unbounded main axis. Use bounded constraints or loose Flexible with MainAxisSize.Min.");
                if(bounded){totalFlex+=flex.Flex;continue;}
            }
            var size=MeasureChild(i,data??default,ChildConstraints(0,float.PositiveInfinity));
            main+=horizontal?size.X:size.Y;cross=MathF.Max(cross,horizontal?size.Y:size.X);
        }
        var clipsOverflow = context.Immediate.ClipsDecorationOverflow;
        if (!clipsOverflow && bounded && (float)main > max)
            throw new InvalidOperationException($"Non-flex children and spacing overflow the {(horizontal ? "horizontal" : "vertical")} main axis: children = {main}, maximum = {max}, constraints = {constraints}.");
        if(totalFlex>0)
        {
            var remaining=Math.Max(0,max-main);long distributedFlex=0;var boundary=0f;
            for(var i=0;i<Children.Length;i++)
            {
                var data=_flexData![i];if(data.Flex==0)continue;
                distributedFlex+=data.Flex;
                var next=(float)(remaining*distributedFlex/totalFlex);
                var allocation=MathF.Max(0,next-boundary);boundary=next;
                var size=MeasureChild(i,data,ChildConstraints(data.Tight?allocation:0,allocation));
                main+=horizontal?size.X:size.Y;cross=MathF.Max(cross,horizontal?size.Y:size.X);
            }
        }
        _alignmentBaseline = 0;
        if (alignBaselines)
        {
            var above = 0f;
            var below = 0f;
            for (var i = 0; i < Children.Length; i++)
            {
                if (GetAlignmentBaseline(i) is not { } baseline)
                    continue;
                above = MathF.Max(above, baseline);
                below = MathF.Max(below, _sizes[i].Y - baseline);
            }
            _alignmentBaseline = above;
            cross = MathF.Max(cross, above + below);
        }
        if(main>float.MaxValue)throw new InvalidOperationException("Flex children exceed finite layout capacity.");
        var desiredMain=_options.MainAxisSize==UiMainAxisSize.Max&&bounded?max:(float)main;
        var result=constraints.Constrain(horizontal?new(desiredMain,cross):new(cross,desiredMain));
        var available=horizontal?result.X:result.Y;
        if(!clipsOverflow&&(float)main>available)throw new InvalidOperationException($"Flex children overflow the {(horizontal?"horizontal":"vertical")} constraint: children={main}, available={available}, constraints={constraints}.");
        _measuredBaselines = _measuredChildBaselines ? CollectBaselines(result) : default;
        return result;
    }
    protected override UiVector2 MeasureContent(UiControlContext context)
    {
        var size = MeasureLayout(context);
        context.SetMeasuredTextBaselines(_measuredBaselines);
        return size;
    }
    private protected override void ReleaseOwnedResources(){_sizes=[];_flexData=null;_childBaselines=null;_retained=null;base.ReleaseOwnedResources();}
    private (float Start, float Gap) GetPlacement(UiVector2 size)
    {
        var total = _options.Spacing * Math.Max(0, Children.Length - 1);
        foreach (var child in _sizes)
            total += TAxis.Horizontal ? child.X : child.Y;
        var free = MathF.Max(0, (TAxis.Horizontal ? size.X : size.Y) - total);
        return UiLayoutDistribution.Distribute(_options.MainAxisAlignment, free, Children.Length, _options.Spacing);
    }

    private float? GetAlignmentBaseline(int index)
        => _options.CrossAxisAlignment == UiCrossAxisAlignment.FirstBaseline
            ? _childBaselines![index].First : _childBaselines![index].Last;

    private UiTextBaselines CollectBaselines(UiVector2 size)
    {
        var (start, gap) = GetPlacement(size);
        float? first = null, last = null;
        for (var i = 0; i < Children.Length; i++)
        {
            var child = _sizes[i];
            var position = GetChildOffset(size, i, start, rightToLeft: false);
            var baselines = _childBaselines![i].Translate(position.Y);
            if (baselines.First is { } top)
                first = first is { } previous ? MathF.Min(previous, top) : top;
            if (baselines.Last is { } bottom)
                last = last is { } previous ? MathF.Max(previous, bottom) : bottom;
            start += (TAxis.Horizontal ? child.X : child.Y) + gap;
        }
        return new(first, last);
    }

    private UiVector2 GetChildOffset(UiVector2 size, int index, float start, bool rightToLeft)
    {
        var child = _sizes[index];
        var crossFree = TAxis.Horizontal ? size.Y - child.Y : size.X - child.X;
        var cross = _options.CrossAxisAlignment switch
        {
            UiCrossAxisAlignment.Center => crossFree * .5f,
            UiCrossAxisAlignment.End => crossFree,
            UiCrossAxisAlignment.FirstBaseline or UiCrossAxisAlignment.LastBaseline =>
                GetAlignmentBaseline(index) is { } baseline ? _alignmentBaseline - baseline : 0,
            _ => 0
        };
        return TAxis.Horizontal
            ? new(_options.MirrorInRightToLeft && rightToLeft ? size.X - start - child.X : start, cross)
            : new(cross, start);
    }

    internal override UiVector2? InteractiveContentOffset(UiVector2 size, bool rightToLeft)
    {
        var (start, gap) = GetPlacement(size);
        UiVector2? offset = null;
        for (var i = 0; i < Children.Length; i++)
        {
            var childSize = _sizes[i];
            var child = _flexData?[i].Target ?? Children[i];
            if (child.GetInteractiveContentOffset(childSize, rightToLeft) is { } childOffset)
            {
                var origin = GetChildOffset(size, i, start, rightToLeft);
                var translated = new UiVector2(origin.X + childOffset.X, origin.Y + childOffset.Y);
                offset = offset is { } current
                    ? new(MathF.Min(current.X, translated.X), MathF.Min(current.Y, translated.Y))
                    : translated;
            }
            start += (TAxis.Horizontal ? childSize.X : childSize.Y) + gap;
        }
        return offset;
    }

    protected override void RenderControl(UiImmediateContext ui)
    {
        var context = new UiControlContext(ui);
        var size = MeasureLayout(context, render: true);
        var origin = ui.AllocateLayoutBox(size);
        var (start, gap) = GetPlacement(size);
        var root = new UiRect(origin.X, origin.Y, size.X, size.Y);
        var rightToLeft = context.RightToLeft;
        var contactClip = ui.DirectContactTargetClip;
        var contactOwner = contactClip.HasValue ? ResolveDirectContactOwner(ui, size, origin, start, gap, rightToLeft) : null;
        if (!ui.IsTouchContact)
            _directContactOwner = null;
        UiImmediateContext.DeferredLayoutPaint? raised = null;
        try
        {
            for (var i = 0; i < Children.Length; i++)
            {
                var child = _sizes[i];
                var offset = GetChildOffset(size, i, start, rightToLeft);
                var bounds = new UiRect(origin.X + offset.X, origin.Y + offset.Y, child.X, child.Y);
                var widget = Children[i];
                // Keep input and accessibility in layout order while raised surfaces paint over their neighbors.
                var paint = ui.SiblingPaint(widget.WillPaintAboveSiblings(ui), ref raised);
                var cell = contactClip is { } targetClip && contactOwner is null
                    ? DirectContactCell(targetClip, bounds, i, gap * .5f, rightToLeft) : contactClip;
                ui.RenderFlexChild(widget, _flexData?[i] ?? default, bounds, widget.AllowsVisualOverflow ? context.ClipRect : root,
                    paint, cell, blockPointer: contactOwner is not null && !ReferenceEquals(contactOwner, widget));
                start += (TAxis.Horizontal ? child.X : child.Y) + gap;
            }
            UiImmediateContext.AppendSiblingPaint(ref raised);
        }
        finally { raised?.Dispose(); }
        ui.FinishLayoutBox(origin, size);
    }

    private UiWidget? ResolveDirectContactOwner(UiImmediateContext ui, UiVector2 size, UiVector2 origin,
        float start, float gap, bool rightToLeft)
    {
        var pressed = ui.IsMouseClicked((int)UiMouseButton.Left);
        var released = ui.IsMouseReleased((int)UiMouseButton.Left);
        if (!pressed && _directContactOwner is { } captured)
        {
            if (released)
                _directContactOwner = null;
            foreach (var child in Children)
                if (ReferenceEquals(child, captured))
                    return captured;
        }
        _directContactOwner = null;
        if (!pressed || Children.Length < 2)
            return null;

        UiWidget? nearest = null;
        var distance = double.PositiveInfinity;
        for (var i = 0; i < Children.Length; i++)
        {
            var widget = Children[i];
            if (!widget.HasDirectContactLayoutBounds || widget.Margin != default || !widget.Transform.IsIdentity)
                return null;
            var child = _sizes[i];
            var offset = GetChildOffset(size, i, start, rightToLeft);
            var bounds = new UiRect(origin.X + offset.X, origin.Y + offset.Y, child.X, child.Y);
            var candidate = ui.DirectContactDistance(bounds);
            if (double.IsFinite(candidate) && candidate <= distance)
                (nearest, distance) = (widget, candidate);
            start += (TAxis.Horizontal ? child.X : child.Y) + gap;
        }
        if (!released)
            _directContactOwner = nearest;
        return nearest;
    }

    // Share unused space between neighbors so an expanded hit region cannot cover an adjacent control.
    private UiRect DirectContactCell(UiRect clip, UiRect bounds, int index, float halfGap, bool rightToLeft)
    {
        var reversed = TAxis.Horizontal && _options.MirrorInRightToLeft && rightToLeft;
        var first = index == (reversed ? Children.Length - 1 : 0);
        var last = index == (reversed ? 0 : Children.Length - 1);
        if (TAxis.Horizontal)
        {
            var left = first ? clip.X : MathF.Max(clip.X, bounds.X - halfGap);
            var right = last ? clip.X + clip.Width : MathF.Min(clip.X + clip.Width, bounds.X + bounds.Width + halfGap);
            return new(left, clip.Y, MathF.Max(0, right - left), clip.Height);
        }
        var top = first ? clip.Y : MathF.Max(clip.Y, bounds.Y - halfGap);
        var bottom = last ? clip.Y + clip.Height : MathF.Min(clip.Y + clip.Height, bounds.Y + bounds.Height + halfGap);
        return new(clip.X, top, clip.Width, MathF.Max(0, bottom - top));
    }
}

[UiWidgetStyle(typeof(UiFlexWidget<>),typeof(UiHorizontalAxis))]
[UiComponent("Row",UiComponentExposure.Infrastructure)]
public partial class UiRow;
[UiWidgetStyle(typeof(UiFlexWidget<>),typeof(UiVerticalAxis))]
[UiComponent("Column",UiComponentExposure.Infrastructure)]
public partial class UiColumn;

public static partial class Dux
{
    public static UiRow Row(UiFlexOptions options,params UiWidget[] children)=>new(children,options);
    public static UiColumn Column(UiFlexOptions options,params UiWidget[] children)=>new(children,options);
}
