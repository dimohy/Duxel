using System.Numerics;

namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private Matrix3x2 _widgetToScreen = Matrix3x2.Identity;
    private Matrix3x2 _widgetFromScreen = Matrix3x2.Identity;
    private UiWidgetClipGeometry? _widgetClipGeometry;
    private UiRect? _widgetScreenClip;
    private readonly List<WidgetImeHandler> _widgetImeHandlers = [];
    private int _widgetTransformDepth;
    private int _widgetVectorMeasurementDepth;
    private float _widgetRasterScale = 1;
    private int _widgetPointerBlockedTier = -1;
    internal float WidgetRasterScale => _widgetRasterScale;

    internal void RenderLayoutAffine<T>(Matrix3x2 matrix, T state, Action<T> render)
    {
        var parentClip = CurrentClipRect;
        using var coordinates = BeginWidgetAffineSpace(matrix, 1, parentClip, rasterScale: 1);
        var capture = BeginInputSlotCapture();
        var parent = _builder;
        var complete = false;
        try
        {
            _builder = capture;
            render(state);
            parent.AppendTransformedWidget(capture, matrix, _displaySize, parentClip);
            complete = true;
        }
        finally
        {
            _builder = parent;
            EndInputSlotCapture(capture, complete);
        }
    }

    internal void RenderTransformedWidget(UiWidget widget, UiEdgeInsets margin, UiWidgetTransform transform)
    {
        var available = GetWidgetMeasureAvailable();
        var contentAvailable = transform.ContentMaximum(new(MathF.Max(0, available.X - margin.Left - margin.Right),
            MathF.Max(0, available.Y - margin.Top - margin.Bottom)));
        var constraints = _inputSlotBounds is not null && _inputSlotBoundsTier == _popupTierDepth && _layoutChildConstraints
            ? UiBoxConstraints.Loose(contentAvailable) : (UiBoxConstraints?)null;
        var content = MeasureWidgetContent(widget, contentAvailable, constraints, transformed: true);
        var local = transform.Arrange(content, default);
        var desired = UiWidget.MarginExtent(local.Extent, margin);
        var size = ConstrainToLayout(desired);
        var position = AdvanceCursor(size);
        FinishLayoutBox(position, size);
        var placement = new UiVector2(position.X + margin.Left, position.Y + margin.Top);
        var matrix = transform.Arrange(content, placement).Matrix;
        var geometryScale = transform.Scale;
        if (size != desired && transform.Mode == UiWidgetTransformMode.Layout && local.Extent.X > 0 && local.Extent.Y > 0)
        {
            var room = new UiVector2(MathF.Max(0, size.X - margin.Left - margin.Right), MathF.Max(0, size.Y - margin.Top - margin.Bottom));
            var fit = MathF.Min(1, MathF.Min(room.X / local.Extent.X, room.Y / local.Extent.Y));
            if (fit > 0 && fit < 1)
            {
                matrix = local.Matrix * Matrix3x2.CreateScale(fit) * Matrix3x2.CreateTranslation(placement.X, placement.Y);
                geometryScale *= fit;
            }
        }
        UiRect? layoutClip = transform.ClipToBounds
            ? new(placement.X, placement.Y, MathF.Max(0, size.X - margin.Left - margin.Right),
                MathF.Max(0, size.Y - margin.Top - margin.Bottom))
            : null;
        RenderWidgetInAffineSpace(widget, content, matrix, geometryScale, renderContentOnly: true, layoutClip: layoutClip);
    }

    private void RenderWidgetInAffineSpace(UiWidget widget, UiVector2 content, Matrix3x2 matrix, float geometryScale,
        bool renderContentOnly, float opacity = 1, UiRect? layoutClip = null, UiWidgetFadePaint? fade = null)
    {
        var parentClip = layoutClip is { } clip ? IntersectRect(CurrentClipRect, clip) : CurrentClipRect;
        using var coordinates = BeginWidgetAffineSpace(matrix, geometryScale, parentClip,
            rasterScale: fade?.Group is null ? null : 1);
        var localClip = coordinates.LocalClip;
        var capture = BeginInputSlotCapture();
        capture.SetLayerScene3D(null);
        capture._SetClipRect(localClip);
        var complete = false;
        try
        {
            var bounds = new UiRect(0, 0, content.X, content.Y);
            if (fade is { } translucent)
                opacity = RenderAffineFade(capture, widget, bounds, localClip, opacity, translucent);
            else
                RenderAllocatedChild(capture, widget, bounds, localClip,
                    constrainLayout: true, clipToAllocation: false, renderContentOnly: renderContentOnly);
            _builder.AppendTransformedWidget(capture, matrix, _displaySize, parentClip, opacity);
            complete = true;
        }
        finally
        {
            EndInputSlotCapture(capture, complete);
        }
    }

    private float RenderAffineFade(UiDrawListBuilder capture, UiWidget widget, UiRect bounds, UiRect clip,
        float opacity, UiWidgetFadePaint fade)
    {
        var parent = _builder;
        _builder = capture;
        try
        {
            if (fade.Group is { } group && IsPresentationPass)
            {
                var outset = fade.PaintOutset;
                var paint = new UiRect(-outset, -outset, bounds.Width + 2 * outset, bounds.Height + 2 * outset);
                var visible = IntersectRect(clip, paint);
                if (visible.Width > 0 && visible.Height > 0)
                {
                    PaintInteractiveContent(group, paint, opacity,
                        (Owner: this, Widget: widget, Bounds: bounds, Clip: visible, fade.Interactive),
                        static args => args.Owner.RenderAffineFadeBody(args.Widget, args.Bounds, args.Clip, args.Interactive));
                    return 1;
                }
            }
            RenderAffineFadeBody(widget, bounds, clip, fade.Interactive);
            return opacity;
        }
        finally { _builder = parent; }
    }

    private void RenderAffineFadeBody(UiWidget widget, UiRect bounds, UiRect clip, bool interactive)
    {
        if (interactive)
            RenderParentDataChild(widget, null, bounds, clip, clipToAllocation: false);
        else
            RenderLayoutDecoration(widget, bounds, paintClip: clip);
    }

    private sealed class WidgetImeHandler : IUiImeHandler
    {
        private IUiImeHandler _source = null!;
        internal IUiImeHandler Source => _source;
        private Matrix3x2 _matrix;
        private float _fontScale;
        internal void Configure(IUiImeHandler source, Matrix3x2 matrix, float fontScale) => (_source, _matrix, _fontScale) = (source, matrix, fontScale);
        public void SetCaretRect(UiRect caretRect, UiRect inputRect, float fontPixelHeight, float fontPixelWidth)
        {
            _source.SetCaretRect(UiWidgetAffineLayout.MapBounds(caretRect, _matrix),
                UiWidgetAffineLayout.MapBounds(inputRect, _matrix), fontPixelHeight * _fontScale, fontPixelWidth * _fontScale);
        }
        public string? GetCompositionText() => _source.GetCompositionText();
        public UiImeComposition GetComposition() => _source.GetComposition();
        public void SetCompositionOwner(string? inputId) => _source.SetCompositionOwner(inputId);
        public void SetCompositionOwner(string? inputId, UiTextKeyboardType keyboardType, UiTextImeAction action)
            => _source.SetCompositionOwner(inputId, keyboardType, action);
        public void SetCompositionOwner(string? inputId, UiTextInputHints hints) => _source.SetCompositionOwner(inputId, hints);
        public void ReleaseInput(string inputId) => _source.ReleaseInput(inputId);
        public void DiscardComposition(string inputId) => _source.DiscardComposition(inputId);
        public bool SuppliesCommittedText => _source.SuppliesCommittedText;
        public void EndInputSession(string inputId) => _source.EndInputSession(inputId);
        public void ShowSoftwareKeyboard(string inputId) => _source.ShowSoftwareKeyboard(inputId);
        public void DismissSoftwareKeyboard(string inputId) => _source.DismissSoftwareKeyboard(inputId);
        public bool TryDismissSoftwareKeyboard(string inputId) => _source.TryDismissSoftwareKeyboard(inputId);
        public string? ConsumeCommittedText(string inputId) => _source.ConsumeCommittedText(inputId);
        public string? ConsumeRecentCommittedText() => _source.ConsumeRecentCommittedText();
    }
}
