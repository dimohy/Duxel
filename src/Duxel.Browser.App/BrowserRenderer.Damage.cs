using Duxel.Core;

namespace Duxel.Browser;

internal static unsafe partial class BrowserRenderer
{
    private static readonly UiSurfaceDamage Damage = new();

    internal static void Repaint() => Damage.Repaint();

    // Bit zero is an unrestricted draw. Subsequent bits refer to the exact
    // framebuffer scissors, so a command spanning two edits can share a stream.
    private static uint RepairMask(UiRect bounds)
    {
        uint result = 0;
        for (int i = 0; i < Damage.Repairs.Count; i++)
        {
            var area = Damage.Repairs[i];
            if (bounds.X + bounds.Width > area.X && bounds.X < area.X + area.Width &&
                bounds.Y + bounds.Height > area.Y && bounds.Y < area.Y + area.Height)
                result |= 2u << i;
        }
        return result;
    }

    private static void UpdateOutlines(UiDrawData data)
    {
        if (!data.RepaintHighlights && Damage.Outlines.Count == 0)
            return;
        Damage.UpdateOutlines(data);
        UiRect* areas = stackalloc UiRect[UiRepaintRegions.Capacity];
        for (int i = 0; i < Damage.Outlines.Count; i++)
            areas[i] = Damage.Outlines[i];
        Highlight((int)areas, Damage.Outlines.Count);
    }
}
