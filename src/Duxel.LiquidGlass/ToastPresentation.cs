using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;
using static Duxel.LiquidGlass.GlassWidget;

namespace Duxel.LiquidGlass;

internal sealed partial class GlassToasterControl
{
    private const double GatherLead = .048;

    void IUiNotificationPresenter.RenderNotifications(UiImmediateContext ui, bool takeFocus, bool escape)
    {
        var c = new UiControlContext(ui);
        var motion = new GlassMotion(c, _style, _viewport);
        var rows = Queue.Visible;
        if (takeFocus && rows.Count > 1)
            _listed = true;
        var transition = new UiTransitionOptions(.45, ReducedMotion: motion.Reduced) { Curve = StackEase };
        float Animate(ref UiFloatTransition track, float value)
        {
            var frame = track.Update(value, motion.Now, transition);
            if (frame.Running)
                motion.Again();
            return frame.Value;
        }
        float open = Animate(ref _expansion, Expanded ? 1 : 0);
        float sum = 0;
        var front = _tiles[rows[0].Id];
        float frontH = front.Height;
        for (int i = 0; i < rows.Count; i++)
        {
            var tile = _tiles[rows[i].Id];
            float h = Animate(ref tile.HeightChange, Expanded ? tile.Height : frontH);
            float scale = Animate(ref tile.Scale, Expanded ? 1 : 1 - Math.Min(.4f, i * .05f));
            int behind = rows.Count - 1 - i;
            float shift = Bottom ? (Expanded ? _total - sum - tile.Height : behind * Gap)
                : Expanded ? (Header ? Head : 0) + sum : i * Gap;
            shift = Animate(ref tile.Shift, shift);
            float y = Bottom ? _viewport.Height - _options.Offset - shift - h : _options.Offset + shift;
            tile.Bounds = new(_stack.X + (1 - scale) * _width / 2, _viewport.Y + y + (1 - scale) * h, _width * scale, h * scale);
            sum += tile.Height + Gap;
        }
        bool gather = _options.Gather && ui.SupportsBackdropFilters && !motion.Reduced;
        if (gather && front.Left < 0 && _viewport.Width > 0)
        {
            if (front.Entered + GatherLead != _gatherStart)
            {
                _gatherFrom = double.IsNaN(_gatherStart) ? 0 :
                    GlassPageEffect.GatherPull((float)(motion.Now - _gatherStart), _gatherFrom);
                _gatherStart = front.Entered + GatherLead;
            }
            GlassPageEffect.Gather(c, motion, _viewport, Mid(front.Bounds), _gatherStart, _gatherFrom);
        }
        double delay = gather ? GatherLead + .18 : 0;
        if (Header && open > .01f)
            PaintHeader(c, motion, open);
        else
        {
            _clearing.Reset(0);
            _clearHit = default;
        }
        _focusedId = null;
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var tile = _tiles[row.Id];
            if (tile.Left >= 0)
                continue;
            if (tile.Message != row.Options.Title + "\n" + row.Options.Body)
            {
                var toast = tile.Item!.Toast;
                var spoken = toast.Title + (string.IsNullOrEmpty(toast.Description) ? "" : ", " + toast.Description);
                c.Announce(spoken, "toast/" + row.Id + "/" + row.Revision, toast.Priority ??
                    (toast.Type == GlassToastType.Error ? UiAnnouncementPriority.Assertive : UiAnnouncementPriority.Polite));
                tile.Message = row.Options.Title + "\n" + row.Options.Body;
            }
            if (row.Status == UiToastStatus.Entering && (motion.Reduced || motion.Now - tile.Entered >= delay + .2))
                Queue.MarkVisible(row.Id);
            if (i > 0 && !Expanded)
                continue;
            int before = ui.LayoutFocusCheckpoint;
            Input(c, tile, row.Id, takeFocus);
            takeFocus = false;
            if (ui.HasLayoutFocusFrom(before))
            {
                _focusedId = row.Id;
                if (escape && !tile.Item!.Closing)
                    _toaster.Close(row.Id, GlassToastReason.Escape);
            }
        }
        for (int i = rows.Count - 1; i >= 0; i--)
        {
            var row = rows[i];
            var tile = _tiles[row.Id];
            double elapsed = motion.Now - tile.Entered - delay;
            float entering = (float)Math.Clamp(elapsed / .2, 0, 1);
            float leaving = tile.Left < 0 ? 0 : (float)Math.Clamp((motion.Now - tile.Left) / (tile.Swiped && !motion.Reduced ? .3 : .15), 0, 1);
            if (leaving >= 1)
            {
                _toaster.Remove(row.Id);
                _tiles.Remove(row.Id);
                motion.Again();
                continue;
            }
            if (entering < 1 || tile.Left >= 0 || !motion.Reduced && elapsed < .82)
                motion.Again();
            if (entering <= 0)
                continue;
            float t = (float)elapsed;
            float scale = motion.Reduced ? 1 : .8f + .2f * GlassMotion.Arrival(t) + .03f * leaving;
            var r = Center(tile.Bounds, tile.Bounds.Width * scale, tile.Bounds.Height * scale);
            var target = tile.Dragging || tile.Swiped ? tile.Delta : default;
            float x = motion.Spring(ref tile.X, target.X, 22, .9f);
            float y = motion.Spring(ref tile.Y, target.Y, 22, .9f);
            if (tile.Dragging)
            {
                tile.X.Reset(x = target.X, motion.Now);
                tile.Y.Reset(y = target.Y, motion.Now);
            }
            if (tile.Swiped && !motion.Reduced)
            {
                if (Math.Abs(x) > Math.Abs(y))
                    x += Math.Sign(x) * leaving * _width;
                else
                    y += Math.Sign(y) * leaving * tile.Height;
            }
            r = Move(r, x, y);
            float alpha = GlassMotion.EaseOut(entering) * (1 - GlassMotion.EaseOut(leaving));
            Draw(c, r, _style, opacity: alpha, radius: _style.Radius ?? 22);
            if (i == 0 || open > .2f)
                PaintTile(c, motion, r, tile, alpha * (i == 0 ? 1 : open));
        }
    }

    private void Input(UiControlContext c, Tile tile, string id, bool takeFocus)
    {
        var ui = c.Immediate;
        var item = tile.Item!;
        var toast = item.Toast;
        var r = tile.Bounds;
        var p = ui.GetMousePos();
        var close = new UiRect(r.X - 6, r.Y - 6, 22, 22);
        bool busy = item.Work != null;
        float x = r.X + r.Width - 12;
        var action = new UiRect(x - tile.ActionWidth, Mid(r).Y - 16, tile.ActionWidth, 32);
        var cancel = action with
        {
            X = action.X - tile.CancelWidth,
            Width = tile.CancelWidth
        };
        bool overButton = tile.ActionWidth > 0 && Contains(action, p) || tile.CancelWidth > 0 && Contains(cancel, p)
            || toast.Dismissible && Contains(close, p);
        int before = ui.LayoutFocusCheckpoint;
        var hit = ui.PlacedAction("##notice/" + id, r, toast.Title, UiAccessibilityRole.Group, busy: busy,
            hint: toast.Description, pointerBounds: overButton ? default(UiRect) : null);
        if (takeFocus)
            ui.TryFocusLayoutStop(before, true);
        tile.Focus = hit.FocusVisible;
        if (hit.FocusVisible && !_input.HadFocusWithin && Queue.Visible.Count > 1)
            _listed = true;
        tile.Hover = Contains(r, p) || Contains(close, p) || hit.FocusVisible;
        if (hit.Held && !tile.Dragging)
        {
            tile.Origin = p;
            tile.Dragging = true;
            tile.Travelled = false;
            tile.Delta = tile.Velocity = default;
            tile.LastTime = c.TimeSeconds;
        }
        if (tile.Dragging)
        {
            var delta = new UiVector2(p.X - tile.Origin.X, p.Y - tile.Origin.Y);
            double dt = c.TimeSeconds - tile.LastTime;
            if (delta != tile.Delta && dt > 0)
            {
                tile.Velocity = new((delta.X - tile.Delta.X) / (float)dt, (delta.Y - tile.Delta.Y) / (float)dt);
                tile.LastTime = c.TimeSeconds;
            }
            tile.Travelled |= Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y)) >= 6;
            if (toast.Dismissible)
                tile.Delta = delta;
            if (!hit.Held)
            {
                tile.Dragging = false;
                int sx = _options.Align == GlassAlignment.End ? 1 : _options.Align == GlassAlignment.Start ? -1 : 0;
                int sy = Bottom ? 1 : -1;
                var v = c.TimeSeconds - tile.LastTime < .08 ? tile.Velocity : default;
                bool dismiss = Math.Abs(delta.X) > Math.Abs(delta.Y)
                    ? sx * delta.X > Math.Min(96, _width * .3f) || sx * v.X > 500
                    : sy * delta.Y > 36 || sy * v.Y > 500;
                tile.Swiped = tile.Travelled && dismiss && ui.DragPointer.LeftMouseReleased && !ui.DirectContactCancelled &&
                    ui.IsHostWindowActive && _toaster.Close(id, GlassToastReason.Swipe);
            }
        }
        if (hit.Activated && (!tile.Travelled || hit.FocusVisible) && Queue.Visible.Count > 1)
        {
            _listed = true;
            RequestFrame();
        }
        tile.Travelled &= tile.Dragging;
        if (item.Closing)
            return;
        if (busy)
            ui.BeginDisabled();
        try
        {
            if (toast.Cancel is { } undo)
            {
                tile.CancelHit = ui.PlacedAction("##cancel/" + id, cancel, undo.Label);
                if (tile.CancelHit.Activated)
                    _toaster.Invoke(id, undo, true);
            }
            if (toast.Action is { } doIt)
            {
                tile.ActionHit = ui.PlacedAction("##action/" + id, action, doIt.Label,
                    doIt.Href == null ? UiAccessibilityRole.Button : UiAccessibilityRole.Link);
                if (tile.ActionHit.Activated)
                    _toaster.Invoke(id, doIt, false);
            }
        }
        finally { if (busy) ui.EndDisabled(); }
        if (toast.Dismissible)
        {
            tile.CloseHit = ui.PlacedAction("##close/" + id, close, _options.Close);
            if (tile.CloseHit.Activated)
                _toaster.Close(id, GlassToastReason.Close);
        }
    }

    private static readonly GlassAppearance HeaderStyle = new(Tint: 1, Color: White, DarkColor: new(23, 23, 23));
    private static readonly UiCubicBezier Reveal = new(.4, 0, .6, 1);
    private UiFloatTransition _clearing;
    private UiButtonInteraction _clearHit;

    private void PaintHeader(UiControlContext c, in GlassMotion motion, float alpha)
    {
        float y = _viewport.Y + (Bottom ? _viewport.Height - _options.Offset - _total - Head : _options.Offset);
        y += 8 * (1 - alpha);
        GlassPageEffect.ToastHeader(c, _viewport, new(_stack.X, y, _width, 44), _style.Blur, alpha);
        float right = _stack.X + _width - 6;
        using var font = Font(c, 13, true);
        var reveal = _clearing.Update(_clearHit.Hovered || _clearHit.FocusVisible ? 1 : 0, motion.Now,
            new(.32, ReducedMotion: motion.Reduced)
            {
                Curve = Reveal
            });
        float amount = reveal.Value;
        if (reveal.Running)
            motion.Again();
        float limit = (_width - 20) / 2;
        float width = Math.Min(limit, c.MeasureText(_options.Clear).X + 28);
        float clear = 32 + (width - 32) * amount;
        width = Math.Min(limit, c.MeasureText(_options.Less).X + 28);
        float less = _options.Expanded ? 0 : width + (32 - width) * amount;
        float textWidth = _width - clear - less - 38;
        if (_options.Title is { } title && textWidth > 0)
        {
            using var heading = Font(c, 15, true);
            Label(c, title, new(_stack.X + 16, y, textWidth, 44), Opacity(Ink(c, _style), alpha), GlassAlignment.Start);
        }
        if (less > 0 && HeaderButton(c, "##less", _options.Less, new(right - clear - 8 - less, y + 6, less, 32),
            alpha, 1 - amount, false).Activated)
        {
            _listed = false;
            RequestFrame();
        }
        var hit = HeaderButton(c, "##clear", _options.Clear, new(right - clear, y + 6, clear, 32), alpha, amount, true);
        if (hit.Hovered != _clearHit.Hovered || hit.FocusVisible != _clearHit.FocusVisible)
            RequestFrame();
        _clearHit = hit;
        if (hit.Activated)
            _toaster.Dismiss();
    }

    private UiButtonInteraction HeaderButton(UiControlContext c, string id, string label, UiRect r, float alpha, float word, bool clear)
    {
        var hit = c.Immediate.PlacedAction(id, r, label);
        Draw(c, r, HeaderStyle, hit.Held ? 1 : 0, alpha, new(Mid(r), hit.Hovered ? 1 : 0));
        var ink = Opacity(Ink(c, HeaderStyle), alpha);
        if (word > 0)
            Label(c, label, r, Opacity(ink, word));
        if (word < 1)
        {
            var box = Center(r, 12, 12);
            if (clear)
                GlassIcons.Close.Paint(c, box, Opacity(ink, 1 - word), hit);
            else
                Chevron(c, box, Opacity(ink, 1 - word), Bottom ? 1 : -1);
        }
        Focus(c, r, hit.FocusVisible);
        return hit;
    }

    private void PaintTile(UiControlContext c, in GlassMotion motion, UiRect r, Tile tile, float alpha)
    {
        var item = tile.Item!;
        var toast = item.Toast;
        var ink = Opacity(Ink(c, _style), alpha);
        Focus(c, r, tile.Focus, _style.Radius ?? 22);
        float x = r.X + 16, right = r.X + r.Width - 12;
        if (HasIcon(toast))
        {
            var box = new UiRect(x, Mid(r).Y - 12, 24, 24);
            if (toast.Icon is { } icon)
                icon.Paint(c, box, ink, default);
            else if (toast.Type == GlassToastType.Loading)
                GlassOperation.Spinner(c, box, motion, ink);
            else
            {
                var tone = toast.Type switch
                {
                    GlassToastType.Success => new UiColor(52, 199, 89),
                    GlassToastType.Warning => new UiColor(255, 149, 0),
                    GlassToastType.Error => new UiColor(255, 59, 48),
                    _ => Blue
                };
                c.Circle(Mid(box), 10, Opacity(tone, alpha));
                if (toast.Type == GlassToastType.Success)
                    Tick(c, Expand(box, -4), Opacity(White, alpha));
                else
                    Label(c, toast.Type == GlassToastType.Info ? "i" : "!", box, Opacity(White, alpha));
            }
            x += 32;
        }
        using var font = Font(c, 13, true);
        if (toast.Action is { } action)
        {
            right -= tile.ActionWidth;
            var rect = new UiRect(right, Mid(r).Y - 16, tile.ActionWidth, 32);
            PaintButton(c, rect, action.Label, ink, tile.ActionHit, item.Work != null);
        }
        if (toast.Cancel is { } cancel)
        {
            right -= tile.CancelWidth;
            var rect = new UiRect(right, Mid(r).Y - 16, tile.CancelWidth, 32);
            PaintButton(c, rect, cancel.Label, ink, tile.CancelHit, item.Work != null);
        }
        var content = new UiRect(x, r.Y + 8, Math.Max(0, right - x - 4), Math.Max(1, r.Height - 16));
        using (c.Clip(content))
        {
            if (_options.Content != null)
                _options.Content(c, content, toast);
            else
            {
                using var title = Font(c, 14, true);
                float top = Mid(content).Y - (20 + (tile.Body.Size.Y > 0 ? 2 + tile.Body.Size.Y : 0)) / 2;
                Label(c, toast.Title, content with
                {
                    Y = top,
                    Height = 20
                }, ink, GlassAlignment.Start);
                if (tile.Body.Size.Y > 0)
                {
                    using var body = Font(c, 13);
                    c.TypographyTextBlock(tile.Body, content with
                    {
                        Y = top + 22,
                        Height = tile.Body.Size.Y
                    }, Opacity(ink, .75f));
                }
            }
        }
        if (toast.Dismissible && (tile.Hover || tile.CloseHit.FocusVisible || c.Immediate.IsTouchContact))
        {
            var close = new UiRect(r.X - 6, r.Y - 6, 22, 22);
            c.Circle(Mid(close), 11, Opacity(Dark(c.Theme.WindowBg) ? new(38, 38, 38) : White, alpha));
            GlassIcons.Close.Paint(c, Center(close, 10, 10), ink, tile.CloseHit);
            Focus(c, close, tile.CloseHit.FocusVisible);
        }
    }
    private static void PaintButton(UiControlContext c, UiRect r, string text, UiColor ink, UiButtonInteraction hit, bool busy)
    {
        var body = Expand(r, -1);
        c.Frame(body, Opacity(ink, hit.Held ? .24f : hit.Hovered ? .17f : .09f), default, 15, 0);
        Label(c, text, Expand(r, -4), Opacity(ink, busy ? .45f : 1));
        Focus(c, body, hit.FocusVisible);
    }
}
