using System.Numerics;

namespace Duxel.Core;

/// <summary>A matte surface patch centered in a cell. Normal points into the room.
/// Irradiance is incoming direct light in linear RGB, including incidence and source occlusion.
/// Albedo is the reflecting surface's linear color. Area is in square cells and SteadyFraction
/// selects how much of the reflection follows UiLightGridView.SteadyStrength.</summary>
public readonly record struct UiDiffusePatch(UiCell3D Cell, Vector3 Normal, Vector3 Irradiance, Vector3 Albedo,
    float Area = 1, float SteadyFraction = 0);

public sealed partial class UiLightGrid
{
    /// <summary>Build one diffuse bounce in a small room or tile, in the same order as Write.
    /// Start from fresh direct cells every time. Include surrounding blockers and patches within
    /// the radius (in cells). Output cannot overlap the input. No grid or renderer is touched.</summary>
    public static void Bounce(UiCellBox3D room, ReadOnlySpan<UiLightCell> direct, ReadOnlySpan<UiDiffusePatch> patches,
        float radius, Span<UiLightCell> output)
    {
        CheckBox(room, direct.Length);
        CheckBox(room, output.Length);
        if (direct.Overlaps(output)) throw new ArgumentException("Supply separate direct and output cells.", nameof(output));
        if (!float.IsFinite(radius) || radius <= 0) throw new ArgumentOutOfRangeException(nameof(radius));
        var size = room.Size;
        if (size.X > 256 || size.Y > 256 || size.Z > 256)
            throw new ArgumentOutOfRangeException(nameof(room), "Use a region within one grid level.");
        CheckFinite(direct);
        foreach (ref readonly var patch in patches)
        {
            static bool Color(Vector3 c, float limit) =>
                c.X >= 0 && c.X <= limit && c.Y >= 0 && c.Y <= limit && c.Z >= 0 && c.Z <= limit;
            if ((ulong)((long)patch.Cell.X - room.First.X) >= (uint)size.X ||
                (ulong)((long)patch.Cell.Y - room.First.Y) >= (uint)size.Y ||
                (ulong)((long)patch.Cell.Z - room.First.Z) >= (uint)size.Z ||
                !(patch.Normal.LengthSquared() is >= 1e-12f and <= float.MaxValue) ||
                !Color(patch.Irradiance, 65504) || !Color(patch.Albedo, 1) ||
                !(patch.Area is >= 0 and <= 1) || !(patch.SteadyFraction is >= 0 and <= 1))
                throw new ArgumentException("Invalid diffuse patch or patch outside the room.", nameof(patches));
        }

        direct.CopyTo(output);
        if (radius <= 1) return;
        float range2 = radius * radius;
        int reach = (int)Math.Min(256, MathF.Ceiling(radius));
        foreach (ref readonly var patch in patches)
        {
            var radiance = patch.Irradiance * patch.Albedo * (patch.Area / MathF.PI);
            if (radiance == Vector3.Zero) continue;
            var normal = Vector3.Normalize(patch.Normal);
            int px = patch.Cell.X - room.First.X, py = patch.Cell.Y - room.First.Y, pz = patch.Cell.Z - room.First.Z;
            int source = px + size.X * (py + size.Y * pz);
            for (int z = Math.Max(0, pz - reach); z <= Math.Min(size.Z - 1, pz + reach); z++)
            for (int y = Math.Max(0, py - reach); y <= Math.Min(size.Y - 1, py + reach); y++)
            for (int x = Math.Max(0, px - reach); x <= Math.Min(size.X - 1, px + reach); x++)
            {
                int i = x + size.X * (y + size.Y * z);
                if (i == source || direct[i].Open <= 0) continue;
                var ray = new Vector3(x - px, y - py, z - pz);
                float distance2 = ray.LengthSquared();
                if (distance2 >= range2 || Vector3.Dot(normal, ray) <= 0) continue;
                if (Blocked(direct, size, source, x - px, y - py, z - pz)) continue;
                ray /= MathF.Sqrt(distance2);
                float edge = 1 - distance2 / range2;
                float gain = Vector3.Dot(normal, ray) * edge * edge / distance2;
                AddReflection(ref output[i], radiance * (direct[i].Open * gain), -ray, patch.SteadyFraction);
            }
        }
    }

    private static void AddReflection(ref UiLightCell cell, Vector3 light, Vector3 direction, float steady)
    {
        static float Peak(Vector3 v) => Math.Max(v.X, Math.Max(v.Y, v.Z));
        float total = Vector3.Dot(cell.Light + light, Vector3.One);
        if (total <= 0) return;
        float share = Vector3.Dot(light, Vector3.One) / total;
        float peak = Peak(cell.Light);
        float existing = peak > 0 ? cell.Steady / peak : 0;
        Vector3 sum = cell.Light + light;
        cell = cell with
        {
            Light = sum,
            Direction = Vector3.Lerp(cell.Direction, direction * cell.Open, share),
            Steady = Peak(sum) * (existing + (steady - existing) * share)
        };
    }

    // Center-to-center voxel traversal. Intersecting an edge or corner also tests its side cells:
    // two closed faces that meet diagonally must not leave a pinhole. The endpoints are handled above.
    private static bool Blocked(ReadOnlySpan<UiLightCell> cells, UiCell3D size, int at, int dx, int dy, int dz)
    {
        int sx = Math.Sign(dx), sy = Math.Sign(dy) * size.X, sz = Math.Sign(dz) * size.X * size.Y;
        int x = Math.Abs(dx), y = Math.Abs(dy), z = Math.Abs(dz);
        int left = x + y + z;
        for (int a = 1, b = 1, c = 1; left > 1;)
        {
            float tx = (float)a / x, ty = (float)b / y, tz = (float)c / z;
            float next = Math.Min(tx, Math.Min(ty, tz));
            int i = tx == next ? sx : 0, j = ty == next ? sy : 0, k = tz == next ? sz : 0;
            if (i != 0) { a += 2; left--; }
            if (j != 0) { b += 2; left--; }
            if (k != 0) { c += 2; left--; }
            if (i != 0 && j != 0 && (Closed(cells[at + i]) || Closed(cells[at + j])) ||
                i != 0 && k != 0 && (Closed(cells[at + i]) || Closed(cells[at + k])) ||
                j != 0 && k != 0 && (Closed(cells[at + j]) || Closed(cells[at + k]))) return true;
            if (i != 0 && j != 0 && k != 0 &&
                (Closed(cells[at + i + j]) || Closed(cells[at + i + k]) || Closed(cells[at + j + k]))) return true;
            at += i + j + k;
            if (left > 0 && Closed(cells[at])) return true;
        }
        return false;

        static bool Closed(UiLightCell cell) => cell.Open <= 1f / 16;
    }
}
