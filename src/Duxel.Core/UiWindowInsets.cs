namespace Duxel.Core;

/// <summary>Distances from the window edges covered by system surfaces and the on-screen keyboard.</summary>
public readonly record struct UiWindowInsets(UiEdgeInsets SystemBars, UiEdgeInsets Ime)
{
    /// <summary>The union of both obstructions, so overlapping areas are counted once.</summary>
    public UiEdgeInsets SafeDrawing => new(
        MathF.Max(SystemBars.Left, Ime.Left), MathF.Max(SystemBars.Top, Ime.Top),
        MathF.Max(SystemBars.Right, Ime.Right), MathF.Max(SystemBars.Bottom, Ime.Bottom));

    internal UiRect GetVisibleBounds(UiRect viewport)
    {
        var safe = SafeDrawing;
        var left = MathF.Min(safe.Left, viewport.Width);
        var top = MathF.Min(safe.Top, viewport.Height);
        return new(viewport.X + left, viewport.Y + top,
            MathF.Max(0, viewport.Width - left - safe.Right),
            MathF.Max(0, viewport.Height - top - safe.Bottom));
    }

    internal static UiEdgeInsets FromWorkArea(UiRect client, UiRect display, UiRect workArea)
    {
        var right = client.X + client.Width;
        var bottom = client.Y + client.Height;
        var displayRight = display.X + display.Width;
        var displayBottom = display.Y + display.Height;
        if (client.Width <= 0 || client.Height <= 0 || right <= display.X || client.X >= displayRight ||
            bottom <= display.Y || client.Y >= displayBottom)
            return default;

        // A reserved strip in the middle of a spanning client does not create an edge inset.
        return new(
            client.X >= display.X ? Math.Clamp(workArea.X - client.X, 0, client.Width) : 0,
            client.Y >= display.Y ? Math.Clamp(workArea.Y - client.Y, 0, client.Height) : 0,
            right <= displayRight ? Math.Clamp(right - (workArea.X + workArea.Width), 0, client.Width) : 0,
            bottom <= displayBottom ? Math.Clamp(bottom - (workArea.Y + workArea.Height), 0, client.Height) : 0);
    }

    internal static UiEdgeInsets FromInputPane(UiRect client, UiRect pane)
    {
        var right = client.X + client.Width;
        var bottom = client.Y + client.Height;
        var paneRight = pane.X + pane.Width;
        var paneBottom = pane.Y + pane.Height;
        if (client.Width <= 0 || client.Height <= 0 || pane.Width <= 0 || pane.Height <= 0 ||
            paneRight <= client.X || pane.X >= right || paneBottom <= client.Y || pane.Y >= bottom)
            return default;

        if (paneBottom >= bottom)
            return new(0, 0, 0, MathF.Min(client.Height, bottom - pane.Y));
        if (pane.Y <= client.Y)
            return new(0, paneBottom - client.Y, 0, 0);
        return default;
    }

    internal UiWindowInsets ToLogical(float contentScale)
    {
        if (contentScale <= 0 || contentScale == 1 || this == default)
            return this;
        return new(Scale(SystemBars), Scale(Ime));

        UiEdgeInsets Scale(UiEdgeInsets insets)
            => new(insets.Left / contentScale, insets.Top / contentScale,
                insets.Right / contentScale, insets.Bottom / contentScale);
    }

    internal void Validate()
    {
        new UiContainerOptions(Padding: SystemBars).Validate();
        new UiContainerOptions(Padding: Ime).Validate();
    }
}

public sealed partial class UiImmediateContext
{
    /// <summary>Obstructions in the current host window, in logical units.</summary>
    public UiWindowInsets WindowInsets { get; internal set; }

    // A bottom padding can represent the obstruction only when local horizontal lines remain horizontal.
    internal float GetWindowBottomOverlap(UiRect allocation)
    {
        var inset = WindowInsets.SafeDrawing.Bottom;
        var scaleY = _widgetToScreen.M22;
        if (inset <= 0 || allocation.Height <= 0 || _widgetToScreen.M12 != 0 || scaleY <= 0)
            return 0;

        var viewport = GetMainViewport();
        var safeBottom = viewport.Pos.Y + MathF.Max(0, viewport.Size.Y - inset);
        var screen = WidgetScreenBounds(allocation);
        return Math.Clamp((screen.Y + screen.Height - safeBottom) / scaleY, 0, allocation.Height);
    }
}
