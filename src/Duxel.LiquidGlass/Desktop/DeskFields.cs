using Duxel.Core;

namespace Duxel.LiquidGlass;

public static partial class Glass
{
    private sealed class DesktopSlider(string label, UiBinding<float> value, float minimum, float maximum, float? step)
        : UiSlider<UiFluentSliderBehavior, Rail>(label,value,minimum,maximum,step)
    {
        private DesktopTransition _lift, _highlight, _position;
        private UiSpringMotion _stretch, _offset;
        private float _lastOffset;
        private double? _pickup, _lastMove;
        private double _landing;
        internal override bool AllowsVisualOverflow => true;

        // Keep the bound value and hit testing synchronous. Only the displayed
        // position trails a drag. Animate in rail coordinates so moving the
        // window or scrolling a panel cannot stretch the thumb.
        internal (float Lift, float SizeLift, float Highlight, float Stretch, float Position, float Pull) Sample(
            UiControlContext c, UiRect knob, bool held, float offset)
        {
            var motion = new GlassMotion(c,SliderLens,knob);
            // Limit the lift to its first excursion. A second, subpixel
            // oscillation must not restore the glass pass over a resting knob.
            if (held && !motion.Reduced) _pickup ??= motion.Now;
            double contact = _pickup is { } since ? motion.Now - since : 0;
            if (!held && _pickup.HasValue) _landing = motion.Now + .11;
            if (!held || motion.Reduced) _pickup = null;
            double delay = held ? .012 : contact >= .375 ? .027 : .007;
            var lift = _lift.Spring(motion,held ? 1 : 0,delay,held ? 27 : 26,.78,duration:.17);
            // A short drag lets the rail fade as the thumb lands. After
            // sustained contact the tint lingers for another 20 ms. Blend
            // across the handoff so a single frame cannot change the delay.
            double fadeDelay = .006 + .020 * Math.Clamp((contact - .55) / .05, 0, 1);
            var highlight = _highlight.Spring(motion,held ? 1 : 0,held ? .015 : fadeDelay,
                held ? 24 : 36,held ? .72 : .9,duration:held ? .34 : .2);
            bool tracking = held || lift > 0;
            if (!held || motion.Reduced) _lastMove = null;
            bool moved = held && !motion.Reduced && offset != _lastOffset;
            bool beginDrag = moved && _lastMove is null;
            double latency = 0;
            if (moved)
            {
                // Pickup trails the first movement. Later pointer samples
                // reach the lens while it is moving. Bound the delay by the
                // input interval so rapid events cannot keep postponing it.
                latency = _lastMove is { } previous
                    ? Math.Clamp((motion.Now - previous) * .2, 0, .004)
                    : lift > 0 ? .024 : 0;
                _lastMove = motion.Now;
            }
            _lastOffset = offset;
            float position = _position.Spring(motion,offset,latency,
                frequency: 282,damping: 1.5,snap: !tracking,duration:.1);
            // A new pointer offset did not act for the full time since
            // the previous input. Stretch only once the thumb starts moving.
            float pull = held && !beginDrag ? Math.Clamp((offset-position)*.014f,-.15f,.15f) : 0;
            // Width rebounds past the resting width in both directions.
            // Only the displacement, not the scale, changes sign on a left drag.
            float stretch = motion.Spring(ref _stretch,Math.Abs(pull),14.6f,.57f,precision:.001f);
            float displacement = motion.Spring(ref _offset,pull,14.6f,.57f,precision:.001f);
            // The raised lens returns to its resting footprint before its tint has
            // finished fading. The horizontal drag spring can still be settling.
            lift = Math.Clamp(lift,0,1);
            float sizeLift = held ? lift : lift * GlassMotion.Smooth((float)(_landing - motion.Now) / .02f);
            return (lift,sizeLift,Math.Clamp(highlight,0,1.05f),stretch,position,displacement);
        }
    }

    private readonly struct Rail : IUiSliderPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiSliderLayout Measure(UiControlContext c, UiSliderOptions o, UiVector2 requested)
        {
            if (!float.IsFinite(requested.X) || requested.X <= 0) throw new ArgumentOutOfRangeException(nameof(requested));
            return Arrange(c, new(default,new(0,0,6,6),20,7),o,requested);
        }

        public static UiSliderLayout Arrange(UiControlContext c, UiSliderLayout layout, UiSliderOptions o, UiVector2 size)
            => UiFluentSliderPresentation.Arrange(c,layout,o,size);

        public static void Paint(UiControlContext c, UiRect bounds, UiSliderLayout layout, UiSliderOptions options, UiSliderInteraction hit)
        {
            var p = MacPalette.For(c);
            var rail = layout.Track with { X=bounds.X+layout.Track.X, Y=bounds.Y+layout.Track.Y };
            float t = options.Fraction(hit.Value);
            bool reversed = options.IsReversedInLayout(c.RightToLeft);
            float x = rail.X+rail.Width*(reversed ? 1-t : t);
            float y = rail.Y+rail.Height/2;
            var knob = new UiRect(x-10,y-8,20,16);
            bool held = hit.Control.Held && c.IsEnabled && !p.Inactive && !p.Opaque && !p.Contrast;
            var (lift,sizeLift,highlight,stretch,position,pull) = ((DesktopSlider)c.PaintOwner!).Sample(c,knob,held,x-rail.X);
            x = rail.X+position;
            float wide = (20+5*sizeLift)*(1+stretch);
            float high = (16+4*sizeLift)*(1-stretch);
            var lens = new UiRect(x-wide/2 + .5f*sizeLift - 10*pull,y-high/2,wide,high);
            using var control = !reversed && bounds.Height == 16 && !hit.Control.FocusVisible
                ? SystemView(c,p,UiSystemControl.Slider,bounds,pressed:held,value:t) : default;
            if (!reversed && bounds.Height == 16 && lift == 0 &&
                SystemCaption(c,p,UiSystemControl.Slider,bounds,"",value:t))
            {
                if (hit.Control.FocusVisible) MacFocus(c,knob,8,p);
                return;
            }
            // Anchor both render paths to the same local pixel. Keep the
            // lifted lens continuous during a drag and align it as it lands.
            float scale = c.Immediate.ContentScale;
            float offset = x - bounds.X;
            float snapped = MathF.Round(offset * scale) / scale;
            if (lift < 1)
            {
                float aligned = bounds.X + snapped + (lens.X - x);
                lens = lens with { X = float.Lerp(aligned, lens.X, lift) };
            }
            var track = rail with { X = bounds.X, Width = bounds.Width };
            using var layers = !reversed && !hit.Control.FocusVisible
                ? DesktopLayers.Slider(c, bounds, p, lens, track, snapped, t > 0, lift, highlight) : default;
            DesktopBezel.SliderTrack(c, track, p.Track);
            var trackColor = p.SliderFill(c.IsEnabled);
            var accent = GlassLens.Mix(trackColor,p.Dark ? p.Thumb : new(0,0,0),highlight * .098f);
            if (t > 0)
            {
                var active = reversed
                    ? track with { X = track.X + snapped, Width = track.Width - snapped }
                    : track with { Width = snapped };
                DesktopBezel.SliderTrack(c, active, accent, c.IsEnabled && !p.Inactive && !p.Contrast);
            }
            if (lift > .001f)
            {
                GlassLens.Draw(c,lens,SliderLens,lift,radius:lens.Height/2,color:p.Thumb,restHeight:16,tint:1-.97f*lift);
            }
            else if (p.Contrast) c.Frame(lens, p.Thumb, p.Ink, lens.Height / 2, 1);
            else DesktopBezel.SliderThumb(c, lens, p.Thumb, shadow : !p.Opaque);
            if (hit.Control.FocusVisible) MacFocus(c,knob,8,p);
        }
    }

    private readonly struct MacSearch : IUiSearchBoxPresentation
    {
        public static UiRect PaintBounds(UiRect field) => MacInset(field, -3);

        public static UiControlTypographyScope BeginText(UiControlContext c, UiSearchBoxOptions o) =>
            c.BeginTypography<UiRegularTypeface,Body>();

        public static UiVector2 Measure(UiControlContext c, UiSearchBoxOptions o)
        {
            using var type = BeginText(c,o);
            return new(MathF.Min(468,o.Width),Math.Max(24,c.TypographyLineHeight+4));
        }

        public static UiInputLayout Arrange(UiControlContext c, UiRect b, UiSearchBoxOptions o, bool focused)
        {
            // Keep caret placement, the placeholder and the editable area on
            // the same leading edge, two points beyond the magnifier slot.
            var layout = UiFluentSearchBoxPresentation.Arrange(c,b,o,focused);
            var edit = layout.EditingBounds;
            if (edit.Width <= 0) return layout;
            float leading = o.RightToLeft ? 0 : 4;
            return layout with
            {
                Editing = edit with { X=edit.X-leading, Width=edit.Width+4 },
                Content = layout.Content with { X=layout.Content.X-leading, Width=layout.Content.Width+4 }
            };
        }

        public static void Paint(UiControlContext c, UiInputLayout layout, UiInputEditResult edit, UiSearchBoxOptions o,
            UiButtonInteraction clear, bool showClear)
        {
            var p = MacPalette.For(c);
            var b = layout.Field;
            bool focused = edit.Active || edit.FocusWithin;
            var hint = p.Contrast ? p.Secondary : p.Dark ? new UiColor(255,255,255,140) : new UiColor(0,0,0,127);
            using var control = b.Height == 24 && !focused && !showClear && edit.Text.Length == 0
                ? SystemView(c,p,UiSystemControl.SearchField,b,o.Placeholder ?? "") : default;
            if (b.Height == 24 && !focused && !showClear && edit.Text.Length == 0 &&
                SystemCaption(c,p,UiSystemControl.SearchField,b,o.Placeholder ?? "")) return;
            if (!SystemPart(c,p,UiSystemControl.SearchField,b))
            {
                var surface = p.Forced?.ButtonFace ?? (p.Dark ? new UiColor(23,23,23) : p.Window);
                if (b.Height == 24 && b.Width >= 50 && !p.Contrast) DesktopBezel.Search(c,b,surface,p.FieldOutline);
                else c.Frame(MacInset(b,-1),surface,p.Contrast ? p.Ink : p.FieldOutline,b.Height/2+1,1);
                var icon = layout.Before!.Value;
                var symbol = c.IsEnabled || p.Contrast ? hint : p.Dark ? p.CaptionInk(false) : new UiColor(0,0,0,64);
                DesktopGlyphs.Draw(c,DesktopGlyphs.Shape.Search,icon with { X=icon.X+(o.RightToLeft ? 1 : -1) },symbol);
            }
            if (focused) DesktopBezel.EditorFocus(c,b,p,search: true);
            using (c.Clip(layout.EditingBounds))
                c.PaintEditableText(layout,edit,p.EditorPaint(p.EditorInk(c.IsEnabled)));
            UiFluentInputFrame.PaintPlaceholder(c,layout,edit,o.Placeholder,o.RightToLeft,hint);
            if (showClear && layout.After is { } r)
            {
                float cx = r.X+r.Width/2, cy = r.Y+r.Height/2;
                c.Circle(new(cx,cy),7,clear.Hovered ? p.Ink : p.Secondary);
                c.Line(new(cx-2.5f,cy-2.5f),new(cx+2.5f,cy+2.5f),p.Window,1.4f);
                c.Line(new(cx+2.5f,cy-2.5f),new(cx-2.5f,cy+2.5f),p.Window,1.4f);
            }
        }
    }

    private sealed class DesktopSegments(string label, UiBinding<string?> selection, UiSegmentOption[] items, float width)
        : UiSegmentedControlWidget<UiSegmentedControlReleaseBehavior, MacSegments>(label,selection,items,
            new(Width: width, EqualWidth: false, ReducedMotion: true, HorizontalInset: 0) { MinimumHeight = 24 })
    {
        private UiSegmentOption[]? _lastItems;
        private string? _captions;

        internal string? Captions()
        {
            if (_lastItems is not null && Items.SequenceEqual(_lastItems)) return _captions;
            _lastItems = Items.ToArray();
            if (Items.Length == 0 || _lastItems.Any(item => !item.Icon.IsEmpty || item.Unread || !item.Enabled ||
                item.Label.Contains('\u001f'))) return _captions = null;
            return _captions = string.Join("\u001f", _lastItems.Select(item => item.Label));
        }

        internal override UiControlTypographyScope BeginSegmentTypography(UiControlContext c) =>
            c.BeginTypography<UiRegularTypeface,Body>();

        // AppKit distributes the excess width before pixel alignment. The
        // title and each end of a segment round independently. Centering a
        // title in the rounded hit target can shift it by a pixel.
        private const float LabelInset = 12;
        internal override (float Width, UiRect LabelBounds) DistributeSegment(float available, float total,
            int index, float x, float naturalEnd)
        {
            if (available < total) return base.DistributeSegment(available, total, index, x, naturalEnd);
            float natural = Layouts[index].Bounds.Width;
            float extra = available - total;
            float titleX = naturalEnd - natural + LabelInset + extra * (index + .5f) / Layouts.Length;
            float right = index + 1 == Layouts.Length ? available
                : MathF.Round(naturalEnd + extra * (index + 1) / Layouts.Length);
            return (right - x, new(titleX, 0, natural - LabelInset * 2, 0));
        }

        internal override (UiVector2 Size, UiRadioOptionLayout Layout) MeasureSegment(UiControlContext c,int index)
        {
            var item = Items[index];
            var size = item.Icon.IsEmpty ? c.MeasureTextBlock(item.Label).Size : new UiVector2(16,16);
            return (new(MathF.Ceiling(size.X) + LabelInset * 2, MathF.Max(24, size.Y + 4)),new(default,default,default,default,item.Label,null));
        }

        internal override UiRadioOptionLayout ArrangeSegment(UiControlContext c,int index,UiRadioOptionLayout layout,UiRect bounds)
        {
            var item = Items[index];
            var block = item.Icon.IsEmpty && bounds.Width>0
                ? UiLimitedTextLayout.Measure<UiRegularTypeface, Body>(c, item.Label,
                    Math.Max(1, bounds.Width - LabelInset * 2), 1, 1).Block
                : default;
            var label = layout.LabelBounds;
            float x = label.Width > 0
                ? c.RightToLeft ? ContentWidth - label.X - label.Width : label.X
                : bounds.X + (bounds.Width - block.Size.X) * .5f;
            float scale = c.Immediate.ContentScale;
            x = MathF.Round(x * scale, MidpointRounding.AwayFromZero) / scale;
            float y = (bounds.Height - block.Size.Y) * .5f;
            return layout with { Bounds = bounds, LabelBlock = block, LabelBounds = new(x, y, block.Size.X, block.Size.Y) };
        }
    }

    private readonly struct MacSegments : IUiSegmentedControlPresentation
    {
        public static void Paint(UiControlContext c, UiSegmentedControlWidget widget, ReadOnlySpan<UiRadioOptionLayout> layouts,
            UiRect b, UiRect thumb, int selected, UiRadioGroupInteraction hit)
        {
            var p = MacPalette.For(c);
            // NSSegmentedControl in the automatic style highlights the
            // pressed segment and commits the new selection on release.
            var highlight = p.Dark ? new UiColor(255,255,255,43) : new UiColor(0,0,0,42);
            var labels = selected >= 0 && b.Height == 24 && !hit.Control.FocusVisible &&
                (p.UsesAppKit && c.Immediate.SystemAppearance.ControlImages is not null || DesktopLayers.Supports(c,p))
                ? ((DesktopSegments)widget).Captions() : null;
            using var layers = labels is null ? default : DesktopLayers.Segments(c,b,p,thumb,layouts,hit.HeldIndex);
            using var control = labels is null ? default :
                SystemView(c,p,UiSystemControl.Segments,b,labels,value:selected,pressedSegment:hit.HeldIndex);
            if (labels is not null && SystemCaption(c,p,UiSystemControl.Segments,b,labels,value:selected))
            {
                if (c.IsEnabled && (uint)hit.HeldIndex < (uint)layouts.Length)
                {
                    var held = layouts[hit.HeldIndex].Bounds;
                    c.Frame(new(b.X + held.X,b.Y,held.Width,b.Height),highlight,default,6,0);
                }
                return;
            }
            c.Frame(b,p.Surface,p.Contrast ? p.Separator : default,6,p.Contrast ? 1 : 0);
            if (selected>=0)
                DesktopBezel.Command(c,thumb,p.SegmentFill(c.IsEnabled),!p.Inactive && !p.Contrast,c.IsEnabled);
            for (int i=0; i<layouts.Length; ++i)
            {
                var item = widget.Items[i];
                if (i > 0 && i != selected && i - 1 != selected && i != hit.HeldIndex && i - 1 != hit.HeldIndex)
                {
                    var line = new UiRect(b.X + layouts[i].Bounds.X, b.Y + 5, 1, b.Height - 10);
                    c.Frame(line, p.Contrast ? p.Separator : p.Dark
                        ? new UiColor(255,255,255,54) : new UiColor(0,0,0,54),default,0,0);
                }
                var local = layouts[i].Bounds;
                var r = new UiRect(b.X+local.X,b.Y,local.Width,b.Height);
                using var clip = c.Clip(r);
                if (item.Enabled && c.IsEnabled && hit.HeldIndex==i && !p.Contrast)
                    c.Frame(r,highlight,default,6,0);
                bool enabled = c.IsEnabled && item.Enabled;
                var ink = i==selected && !p.Inactive ? enabled ? p.OnAccent : MacPalette.Tint(p.OnAccent,128)
                    : p.CaptionInk(enabled);
                if (item.Icon.IsEmpty)
                {
                    var title = layouts[i].LabelBounds;
                    c.TypographyTextBlock(layouts[i].LabelBlock, title with { X = b.X + title.X, Y = b.Y + title.Y }, ink);
                }
                else item.Icon.Paint(c,new(r.X+(r.Width-18)/2,r.Y+(r.Height-18)/2,18,18),ink,
                    new(false,hit.HoveredIndex==i,hit.HeldIndex==i));
                if (item.Unread) c.Circle(new(r.X+r.Width-7,r.Y+7),2.5f,p.Accent);
                if (hit.Control.FocusVisible && hit.FocusedIndex==i) c.FocusOutline(r,8,p.Accent);
            }
        }
    }
}
