using System.Numerics;

namespace Duxel.Core;

internal readonly record struct UiMenuMotionSample(float Scale, float Opacity, bool Active);

internal interface IUiMenuPopupMotion
{
    UiMenuMotionSample Advance(double time, bool open);
}

internal sealed class UiMenuPopupMotionState(IUiMenuPopupMotion motion) : IDisposable
{
    internal readonly UiPaintGroup Paint = new();
    internal int SeenFrame;
    internal int Tier;
    internal Vector2 Origin;
    internal bool UsesPopupWorkArea;

    internal UiMenuMotionSample Advance(double time, bool open) => motion.Advance(time, open);

    internal static Vector2 ResolveOrigin(UiRect anchor, UiRect menu) => new(
        Axis(anchor.X, anchor.Width, menu.X, menu.Width), Axis(anchor.Y, anchor.Height, menu.Y, menu.Height));

    private static float Axis(float anchor, float anchorSize, float menu, float menuSize)
    {
        if (menu >= anchor + anchorSize)
            return menu;
        if (menu + menuSize <= anchor)
            return menu + menuSize;
        return (MathF.Max(anchor, menu) + MathF.Min(anchor + anchorSize, menu + menuSize)) * .5f;
    }

    internal Matrix3x2 Transform(float scale) => Matrix3x2.CreateScale(scale, Origin);
    public void Dispose() => Paint.Dispose();
}

public sealed partial class UiImmediateContext
{
    private List<UiMenuInputState>? _menuPopupExits;

    private void CancelMenuMotion(UiMenuInputState state)
    {
        _menuPopupExits?.Remove(state);
        state.PopupMotion?.Dispose();
        state.PopupMotion = null;
    }

    private void CloseMenuMotion(UiMenuInputState state, bool dismissal)
    {
        if (state.PopupMotion is not { } popup)
            return;
        if (dismissal && !HostPrefersReducedMotion && popup.Paint.For(this).Content is not null)
        {
            popup.Advance(_state.TimeSeconds, open: false);
            (_menuPopupExits ??= []).Add(state);
        }
        else
            CancelMenuMotion(state);
    }

    private void PaintClosingMenus()
    {
        if (_menuPopupExits is not { Count: > 0 } exits)
            return;
        for (var i = exits.Count - 1; i >= 0; i--)
        {
            var menu = exits[i];
            if (menu.PopupMotion is not { } popup || HostPrefersReducedMotion || !MenuMotionOwnerSeen(menu, popup))
            {
                CancelMenuMotion(menu);
                continue;
            }
            var sample = popup.Advance(_state.TimeSeconds, open: false);
            if (!sample.Active)
            {
                CancelMenuMotion(menu);
                continue;
            }
            if (IsPresentationPass && sample.Opacity > 0)
                ReplayClosingMenu(popup, sample);
            RequestFrameAt(_state.TimeSeconds + 1d / 60);
        }
    }

    private bool MenuMotionOwnerSeen(UiMenuInputState menu, UiMenuPopupMotionState popup)
    {
        if (popup.SeenFrame == GetFrameCount())
            return true;
        for (var parent = menu.Parent ?? menu.EmbeddedParent; parent is not null; parent = parent.Parent ?? parent.EmbeddedParent)
            if (parent.PopupMotion?.SeenFrame == GetFrameCount())
                return true;
        return false;
    }

    private void ReplayClosingMenu(UiMenuPopupMotionState popup, UiMenuMotionSample sample)
    {
        var display = new UiRect(0, 0, _displaySize.X, _displaySize.Y);
        var clip = popup.UsesPopupWorkArea ? GetMenuWorkArea(display) : display;
        if (clip.Width <= 0 || clip.Height <= 0)
            return;
        var before = _popupTierDepth;
        _popupTierDepth = popup.Tier - 1;
        PushPopup();
        PushClipRect(clip, false);
        try
        {
            var binding = popup.Paint.For(this);
            var rect = UiWidgetAffineLayout.MapBounds(binding.Content!.Bounds, popup.Transform(sample.Scale));
            CompositeInteractivePaintGroup(binding, rect, sample.Opacity);
        }
        finally { PopClipRect(); PopPopup(); _popupTierDepth = before; }
    }

    private UiRect GetMenuWorkArea(UiRect viewport)
    {
        var visible = WindowInsets.GetVisibleBounds(viewport);
        return HostPopupWorkArea is { } workArea ? IntersectRect(visible, workArea) : visible;
    }

    private void ClearClosingMenus()
    {
        while (_menuPopupExits is { Count: > 0 } exits)
            CancelMenuMotion(exits[^1]);
    }
}
