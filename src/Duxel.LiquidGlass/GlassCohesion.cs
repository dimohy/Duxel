using System.Numerics;
using System.Runtime.CompilerServices;
using Duxel.Core;

namespace Duxel.LiquidGlass;

// Neighbours share the rim of a lens, never their hit targets or input state.
// The first pass draws in widget order. Later siblings can update both sides
// while the commands still belong to this frame.
internal sealed class GlassCohesion
{
    internal const int Capacity = 20 + 4 * 3;
    private const float Cell = 128, Range = 6;
    private static readonly ConditionalWeakTable<UiImmediateContext, GlassCohesion> Fields = new();
    private readonly Dictionary<(int X, int Y), int> _heads = [];
    private readonly List<(int Index, int Next)> _links = [];
    private readonly List<Lens> _bodies = [];
    private int _frame = -1;

    private readonly record struct Lens(UiDrawListBuilder Layer, UiBackdropFilterDraw Draw,
        UiVector2 Center, int Left, int Top)
    {
        internal float Gap(Vector4 other) => Math.Max(
            Math.Abs(other.X) - Draw.Parameters[0].Z - other.Z,
            Math.Abs(other.Y) - Draw.Parameters[0].W - other.W);

        internal void Connect(Lens other, Vector4 rect, float gap, float k, float join, bool behind)
        {
            var fields = Draw.Parameters;
            int count = (int)fields[19].Y, i = 0;
            while (i < count && Gap(fields[20 + i * 3]) <= gap)
                i++;
            if (i == 4)
                return;

            var peer = other.Draw.Parameters;
            Span<Vector4> update = stackalloc Vector4[13];
            int n = Math.Min(4, count + 1);
            update[0] = fields[19] with
            {
                Y = n
            };
            fields.Slice(20, 3 * i).CopyTo(update[1..]);
            int slot = 1 + 3 * i;
            update[slot] = rect;
            update[slot + 1] = new(peer[1].X, behind ? k : -k, peer[10].X,
                join * (peer[15].W + peer[17].W));
            update[slot + 2] = peer[2];
            fields.Slice(20 + i * 3, (n - i - 1) * 3).CopyTo(update[(slot + 3)..]);
            Draw.CompleteParameters(19, update[..(1 + n * 3)]);
        }
    }

    internal static void Join(UiControlContext c, UiRect bounds, UiBackdropFilterDraw draw)
    {
        var visible = UiImmediateContext.IntersectRect(bounds, c.ClipRect);
        if (visible.Width <= 0 || visible.Height <= 0)
            return;
        var ui = c.Immediate;
        var field = Fields.GetValue(ui, static _ => new());
        if (field._frame != ui.TextureFrame)
        {
            field._frame = ui.TextureFrame;
            field._heads.Clear();
            field._bodies.Clear();
            field._links.Clear();
        }
        field.Add(ui.GetWindowDrawList(), draw, GlassLens.Mid(bounds), visible);
    }

    // Use the first shared cell to evaluate each candidate pair exactly once.
    private void Add(UiDrawListBuilder layer, UiBackdropFilterDraw draw, UiVector2 center, UiRect r)
    {
        int left = (int)MathF.Floor((r.X - Range) / Cell);
        int top = (int)MathF.Floor((r.Y - Range) / Cell);
        int right = (int)MathF.Floor((r.X + r.Width + Range) / Cell);
        int bottom = (int)MathF.Floor((r.Y + r.Height + Range) / Cell);
        int index = _bodies.Count;
        var a = new Lens(layer, draw, center, left, top);
        _bodies.Add(a);
        for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
            {
                int head = _heads.GetValueOrDefault((x, y), -1);
                for (int j = head; j >= 0; j = _links[j].Next)
                {
                    var b = _bodies[_links[j].Index];
                    if (x != Math.Max(b.Left, left) || y != Math.Max(b.Top, top) || b.Layer != layer)
                        continue;
                    var box = b.Draw.Parameters[0] with
                    {
                        X = b.Center.X - center.X,
                        Y = b.Center.Y - center.Y
                    };
                    float gap = a.Gap(box);
                    if (gap >= Range)
                        continue;
                    float soft = Math.Clamp(Math.Min(draw.Parameters[3].X, b.Draw.Parameters[3].X) * 120 * 1.2f, 2, Range);
                    float k = soft * (1 - GlassMotion.Smooth(2 * gap / soft - 1));
                    if (k <= .05f)
                        continue;
                    float join = .07f * (1 - GlassMotion.Smooth(4 * gap / soft - 1));
                    a.Connect(b, box, gap, k, join, false);
                    b.Connect(a, draw.Parameters[0] with
                    {
                        X = -box.X,
                        Y = -box.Y
                    }, gap, k, join, true);
                }
                _heads[(x, y)] = _links.Count;
                _links.Add((index, head));
            }
    }
}
