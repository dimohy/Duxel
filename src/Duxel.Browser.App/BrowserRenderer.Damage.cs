using Duxel.Core;

namespace Duxel.Browser;

internal static unsafe partial class BrowserRenderer
{
    // Both the WebGPU multisample attachment and the preserved WebGL drawing
    // buffer provide the unchanged pixels around a live backdrop.
    private static readonly UiSurfaceDamage Damage = new(reuseBackdropPixels: true);

    internal static void Repaint() => Damage.Repaint();

    // Bit zero is an unrestricted draw. Subsequent bits refer to the exact
    // framebuffer scissors, so a command spanning two edits can share a stream.
    private static uint RepairMask(UiRect bounds) => Damage.Repairs.OverlapMask(bounds) << 1;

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
