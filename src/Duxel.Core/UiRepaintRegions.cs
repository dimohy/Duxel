using System.Runtime.CompilerServices;

namespace Duxel.Core;

// Each disjoint region may need a separate render pass, including the
// attachment load, resolve and barrier. Bound the number of scene replays
// even if an animation changes hundreds of scattered primitives.
internal struct UiRepaintRegions
{
    internal const int Capacity = 8;

    [InlineArray(Capacity)]
    private struct Buffer
    {
        private UiRect _first;
    }

    private Buffer _items;
    internal int Count { get; private set; }
    internal readonly UiRect this[int index] => _items[index];

    internal UiRepaintRegions(UiRect single)
    {
        _items = default;
        _items[0] = single;
        Count = 1;
    }

    internal readonly UiRect Bounds
    {
        get
        {
            var result = default(UiRect);
            for (int i = 0; i < Count; i++)
                Union(ref result, _items[i]);
            return result;
        }
    }

    internal readonly long Pixels
    {
        get
        {
            long result = 0;
            for (int i = 0; i < Count; i++)
                result += Area(_items[i]);
            return result;
        }
    }

    internal readonly bool Contains(UiRect area)
    {
        for (int i = 0; i < Count; i++)
            if (_items[i] == area)
                return true;
        return false;
    }

    internal readonly uint OverlapMask(UiRect bounds)
    {
        uint mask = 0;
        for (int i = 0; i < Count; i++)
        {
            var area = _items[i];
            if (bounds.X + bounds.Width > area.X && bounds.X < area.X + area.Width &&
                bounds.Y + bounds.Height > area.Y && bounds.Y < area.Y + area.Height)
                mask |= 1u << i;
        }
        return mask;
    }

    internal void Add(UiRect area)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        // A larger union can hit an earlier entry. Recheck from the start
        // after each merge and keep every remaining render area disjoint.
        for (int i = 0; i < Count;)
        {
            var other = _items[i];
            if (area.X > other.X + other.Width || other.X > area.X + area.Width ||
                area.Y > other.Y + other.Height || other.Y > area.Y + area.Height)
            {
                i++;
                continue;
            }
            Union(ref area, other);
            if (area == other)
                return;
            _items[i] = _items[--Count];
            i = 0;
        }
        if (Count == Capacity)
        {
            // Keep far-away changes separate. Combine with the region that
            // introduces the smallest number of additional pixels.
            long cost = long.MaxValue;
            int slot = 0;
            for (int i = 0; i < Count; i++)
            {
                var union = area;
                Union(ref union, _items[i]);
                long extra = Area(union) - Area(_items[i]);
                if (extra < cost)
                {
                    slot = i;
                    cost = extra;
                }
            }
            Union(ref area, _items[slot]);
            _items[slot] = _items[--Count];
            Add(area);
            return;
        }
        _items[Count++] = area;
    }

    private static long Area(UiRect area) => (long)area.Width * (long)area.Height;

    internal static void Union(ref UiRect dirty, UiRect bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return;
        if (dirty.Width == 0 || dirty.Height == 0)
        {
            dirty = bounds;
            return;
        }
        var x = Math.Min(dirty.X, bounds.X);
        var y = Math.Min(dirty.Y, bounds.Y);
        dirty = new(x, y, Math.Max(dirty.X + dirty.Width, bounds.X + bounds.Width) - x,
            Math.Max(dirty.Y + dirty.Height, bounds.Y + bounds.Height) - y);
    }
}

internal sealed partial class UiDamageTracker
{
    internal void IncludeDamageBounds(ref UiRepaintRegions regions, UiRect bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return;
        var full = _logicalDamageFullBounds;
        float left = Math.Max(0, MathF.Floor(bounds.X));
        float top = Math.Max(0, MathF.Floor(bounds.Y));
        float right = Math.Min(full.Width, MathF.Ceiling(bounds.X + bounds.Width));
        float bottom = Math.Min(full.Height, MathF.Ceiling(bounds.Y + bounds.Height));
        regions.Add(new(left, top, right - left, bottom - top));
    }

    internal void FinalizeRepairs(ref UiRepaintRegions regions)
    {
        if (regions.Count == 0)
            return;
        if (!_sparseDamageEnabled && regions.Count > 1)
            regions = new(regions.Bounds);
        ExpandBackdropRepairs(ref regions, _backdropSources);
    }

    internal static bool ExpandBackdropRepairs(ref UiRepaintRegions regions, List<BackdropRegion> sources)
    {
        if (sources.Count == 0 || regions.Count == 0)
            return false;
        bool filtered = false;
        while (true)
        {
            int count = regions.Count;
            var expanded = default(UiRepaintRegions);
            for (int i = 0; i < count; i++)
            {
                var region = regions[i];
                filtered |= IncludeBackdropSources(ref region, sources);
                expanded.Add(region);
            }
            regions = expanded;
            // A merge may have enclosed other filter sources between the two
            // rectangles. Every additional iteration reduces the region count.
            if (regions.Count == count)
                return filtered;
        }
    }

    // Trigger includes the pixels that can affect a lens. Replay is the
    // portion to reconstruct before sampling, normally the entire input.
    internal readonly record struct BackdropRegion(UiRect Replay, UiRect Trigger);
    private readonly List<BackdropRegion> _backdropSources = [];

    private static bool SameBackdrop(UiBackdropFilterDraw a, UiBackdropFilterDraw b) =>
        a.Program == b.Program && a.Snapshot == b.Snapshot && a.Bounds == b.Bounds && a.Control == b.Control &&
        a.SampleMargin == b.SampleMargin && a.LastLevel == b.LastLevel &&
        a.Parameters.SequenceEqual(b.Parameters);

    internal void ExpandBackdropRepair(ref UiRect pixels)
    {
        if (_backdropSources.Count == 0 || pixels.Width <= 0 || pixels.Height <= 0 || pixels == _logicalDamageFullBounds)
            return;
        // Rounding the eventual scissor outward can cross a neighbouring edge.
        float x = MathF.Floor(pixels.X), y = MathF.Floor(pixels.Y);
        pixels = new(x, y, MathF.Ceiling(pixels.X + pixels.Width) - x, MathF.Ceiling(pixels.Y + pixels.Height) - y);
        IncludeBackdropSources(ref pixels, _backdropSources);
    }

    // A backend may batch several repairs into a single scissor. A lens in
    // the gap can pull adjacent lenses into the same replay, in either order.
    internal static bool IncludeBackdropSources(ref UiRect pixels, List<BackdropRegion> sources)
    {
        bool filtered = false;
        UiRect previous;
        do
        {
            previous = pixels;
            foreach (var (replay, trigger) in sources)
                if (trigger.X < pixels.X + pixels.Width && trigger.X + trigger.Width > pixels.X &&
                    trigger.Y < pixels.Y + pixels.Height && trigger.Y + trigger.Height > pixels.Y)
                {
                    filtered = true;
                    UiRepaintRegions.Union(ref pixels, replay);
                }
        }
        while (pixels != previous);
        return filtered;
    }
}
