namespace Duxel.Material3;

public static partial class Material
{
    // The focal coordinate system and fit priorities follow AndroidX Material 3 1.5.0.
    private readonly struct CarouselGeometry
    {
        private readonly int _itemCount;
        private readonly Keylines _default, _start, _endSmall, _end;
        private readonly bool _shortEdgeTransition, _stationaryDirectionalPadding;
        private readonly int _startStepCount, _endStepCount;
        private readonly int _leadingSmall, _trailingSmall, _trailingMedium;
        private readonly float _startDistance, _smallDistance, _endDistance;

        public float Large => _default.Fit.Large;
        public float Stride => _default.Fit.Stride;
        public float MaxScroll { get; }

        private CarouselGeometry(float width, int count, Fit fit, bool centered, bool uncontained,
            float before, float after, bool directionalPadding)
        {
            _itemCount = count;
            _leadingSmall = centered ? fit.SmallCount / 2 : 0;
            _trailingSmall = fit.SmallCount - _leadingSmall;
            _trailingMedium = fit.MediumCount;
            var leadingWidth = _leadingSmall * (fit.Small + fit.Gap);
            _default = new(fit, _leadingSmall, 0, leadingWidth);
            _start = new(fit, 0, 0, 0, before, 1);
            _endSmall = new(fit, fit.SmallCount, 0, fit.SmallCount * (fit.Small + fit.Gap));
            var rightAligned = width - fit.LargeCount * fit.Stride + fit.Gap;
            _end = new(fit, fit.SmallCount, fit.MediumCount, rightAligned, -after,
                fit.SmallCount + fit.MediumCount + fit.LargeCount);
            var startShift = _start.FirstUnadjustedCenter - _default.FirstUnadjustedCenter;
            var endShift = _default.FirstUnadjustedCenter - _end.FirstUnadjustedCenter;
            _startDistance = MathF.Max(before, startShift);
            _smallDistance = MathF.Max(0, _default.FirstUnadjustedCenter - _endSmall.FirstUnadjustedCenter);
            _startStepCount = Math.Max(_leadingSmall, before > 0 ? 1 : 0);
            _endStepCount = Math.Max(_trailingSmall + _trailingMedium, after > 0 || endShift > 0 ? 1 : 0);
            _endDistance = count <= fit.LargeCount && !uncontained ? 0 : MathF.Max(after, endShift);
            var extent = count * (double)fit.Stride - fit.Gap;
            MaxScroll = (float)Math.Clamp(extent - width, 0, float.MaxValue);
            _shortEdgeTransition = MaxScroll > 0 && MaxScroll - _endDistance < .01f && _startStepCount == 1 && _endStepCount == 1;
            _stationaryDirectionalPadding = directionalPadding && count > 0 && MaxScroll == 0 && (before > 0 || after > 0);
            if (_stationaryDirectionalPadding)
            {
                // Both edges are visible without scrolling. Share the excess across the actual cards.
                var reduction = (float)(Math.Max(0, extent + before + after - width) / count);
                _start = _start with { StationaryReduction = reduction };
            }
        }

        public static CarouselGeometry Create(float width, int count, CarouselSettings settings)
        {
            var uncontained = settings.Kind == CarouselKind.Uncontained;
            var fit = uncontained ? FitUncontained(width, settings) : FitContained(width, count, settings);
            var centered = settings.Kind == CarouselKind.Hero && count >= fit.Slots && count >= 3;
            var padding = settings.EffectivePadding;
            var total = (double)padding.Start + padding.End;
            var scale = total > width ? width / total : 1;
            return new(width, count, fit, centered, uncontained, (float)(padding.Start * scale), (float)(padding.End * scale),
                settings.DirectionalPadding.HasValue);
        }

        public float ScrollAtPage(float page)
        {
            if (MaxScroll == 0 || _itemCount < 2)
                return 0;
            var first = (int)page;
            var last = Math.Min(first + 1, _itemCount - 1);
            return InterpolateCarouselCoordinate(Snap(first), Snap(last), page - first);
        }

        public float PageAtScroll(float scroll, float anchor)
        {
            if (scroll == ScrollAtPage(anchor) || MaxScroll == 0)
                return anchor;
            if (scroll <= 0)
                return 0;
            if (scroll >= MaxScroll)
                return _itemCount - 1;
            var left = 0;
            var right = _itemCount - 1;
            while (right - left > 1)
            {
                var middle = left + (right - left) / 2;
                if (Snap(middle) < scroll) left = middle;
                else right = middle;
            }
            var from = Snap(left);
            var to = Snap(right);
            return to == from ? right : left + (scroll - from) / (to - from);
        }

        public float SnapAfterDrag(float page, float distance, float speed)
        {
            var lower = (int)MathF.Floor(page);
            var upper = (int)MathF.Ceiling(page);
            if (lower == upper || MaxScroll == 0)
                return page;

            // PagerSnapDistance.atMost(1) leaves no separate decay approach. Resolve the
            // immediately surrounding bounds using the released velocity or gesture distance.
            if (MathF.Abs(speed) >= 400)
                return speed > 0 ? upper : lower;

            var traveled = MathF.Abs(distance);
            if (traveled >= MathF.Min(56, Large / 2))
            {
                var pages = traveled / (double)Large;
                var advanced = pages - Math.Floor(pages) > .5;
                return advanced == (distance > 0) ? upper : lower;
            }

            var scroll = ScrollAtPage(page);
            return scroll - Snap(lower) < Snap(upper) - scroll ? lower : upper;
        }

        private float Snap(int index)
        {
            var step = _default;
            var last = _itemCount - 1;
            var distance = last - index;
            if (distance <= _endStepCount && _itemCount > _default.Fit.LargeCount)
            {
                step = distance == 0 ? _end : _trailingMedium == 1 && _trailingSmall == 1 && distance == 1
                    ? _endSmall : _default;
                var lastFocal = step.FocalLeft + (step.Fit.LargeCount - 1) * Stride;
                return (float)Math.Clamp(index * (double)Stride - lastFocal, 0, MaxScroll);
            }
            if (index == 0 && _leadingSmall != 0)
                step = _start;
            return (float)Math.Clamp(index * (double)Stride - step.FocalLeft, 0, MaxScroll);
        }

        public KeylineBlend At(float scroll)
        {
            if (_stationaryDirectionalPadding)
                return new(_start, _start, 0);
            var endStart = MathF.Max(0, MaxScroll - _endDistance);
            if (scroll > endStart && _endDistance > 0)
            {
                var shifted = MathF.Min(scroll - endStart, _endDistance);
                if (_shortEdgeTransition)
                    return new(_start, _end, Ratio(scroll, MaxScroll));
                var hasIntermediate = _endStepCount == 2 && _smallDistance > 0 && _smallDistance < _endDistance;
                if (hasIntermediate && shifted < _smallDistance)
                    return new(_default, _endSmall, Ratio(shifted, _smallDistance));
                return hasIntermediate
                    ? new(_endSmall, _end, Ratio(shifted - _smallDistance, _endDistance - _smallDistance))
                    : new(_default, _end, Ratio(shifted, _endDistance));
            }
            return _startDistance > 0 && scroll < _startDistance
                ? new(_start, _default, Ratio(scroll, _startDistance))
                : new(_default, _default, 0);
        }

        private static float Ratio(float value, float extent) => extent <= 0 ? 0 : Math.Clamp(value / extent, 0, 1);
    }

    private readonly record struct Fit(float Large, float Medium, float Small, float Gap, int LargeCount,
        int MediumCount, int SmallCount, float LeftAnchor, float RightAnchor)
    {
        public int Slots => LargeCount + MediumCount + SmallCount;
        public float Stride => (float)Math.Clamp((double)Large + Gap, 1, float.MaxValue);
    }

    private readonly record struct Keyline(float Center, float Width)
    {
        public static Keyline Mix(Keyline from, Keyline to, float progress)
            => new(InterpolateCarouselCoordinate(from.Center, to.Center, progress),
                InterpolateCarouselCoordinate(from.Width, to.Width, progress));
    }

    private readonly record struct Keylines(Fit Fit, int BeforeSmall, int BeforeMedium, float FocalLeft,
        float Padding = 0, int Pivot = 0, float? StationaryReduction = null)
    {
        public float FirstUnadjustedCenter => FocalLeft + Fit.Large / 2 - (BeforeSmall + BeforeMedium + 1) * Fit.Stride;

        public Keyline At(int slot)
        {
            var keyline = Unpadded(slot);
            var reduction = StationaryReduction ?? MathF.Abs(Padding) / Fit.Slots;
            if (Padding == 0 && reduction == 0)
                return keyline;

            // The pager still uses the same unadjusted slot centers. Move only the visual
            // centers and masks, sharing the edge inset across all non-anchor cards.
            var center = keyline.Center + Padding - MathF.CopySign(reduction / 2, Padding) - (slot - Pivot) * reduction;
            return new(center, MathF.Max(0, keyline.Width - reduction));
        }

        private Keyline Unpadded(int slot)
        {
            var left = FocalLeft - BeforeSmall * (Fit.Small + Fit.Gap) - BeforeMedium * (Fit.Medium + Fit.Gap);
            if (slot == 0)
                return new(left - Fit.Gap - Fit.LeftAnchor / 2, Fit.LeftAnchor);
            slot--;
            if (Take(ref slot, ref left, BeforeSmall, Fit.Small, out var result) ||
                Take(ref slot, ref left, BeforeMedium, Fit.Medium, out result) ||
                Take(ref slot, ref left, Fit.LargeCount, Fit.Large, out result) ||
                Take(ref slot, ref left, Fit.MediumCount - BeforeMedium, Fit.Medium, out result) ||
                Take(ref slot, ref left, Fit.SmallCount - BeforeSmall, Fit.Small, out result))
                return result;
            return new(left + Fit.RightAnchor / 2, Fit.RightAnchor);
        }

        private bool Take(ref int slot, ref float left, int count, float width, out Keyline result)
        {
            if (slot < count)
            {
                result = new(left + slot * (width + Fit.Gap) + width / 2, width);
                return true;
            }
            slot -= count;
            left += count * (width + Fit.Gap);
            result = default;
            return false;
        }
    }

    private readonly record struct KeylineBlend(Keylines From, Keylines To, float Progress)
    {
        public int Slots => From.Fit.Slots;
        public float FirstUnadjustedCenter => InterpolateCarouselCoordinate(From.FirstUnadjustedCenter,
            To.FirstUnadjustedCenter, Progress);

        public Keyline Sample(float x)
        {
            var slot = (x - FirstUnadjustedCenter) / From.Fit.Stride;
            var last = Slots + 1;
            // Both anchors are outside the viewport. Nothing beyond them has paint or input.
            if (slot < 0 || slot > last)
                return default;
            var before = (int)slot;
            var after = Math.Min(last, before + 1);
            return Keyline.Mix(At(before), At(after), slot - before);
        }

        private Keyline At(int slot) => Progress == 0 ? From.At(slot) : Keyline.Mix(From.At(slot), To.At(slot), Progress);
    }

    private static float InterpolateCarouselCoordinate(float from, float to, float progress) => from + (to - from) * progress;

    private static Fit FitContained(float width, int count, CarouselSettings settings)
    {
        var gap = settings.Gap;
        var fallback = new Fit(width, 0, 0, gap, 1, 0, 0, 10, 10);
        if (width <= 0 || count <= 1)
            return fallback;

        var hero = settings.Kind == CarouselKind.Hero;
        var target = settings.Preferred == 0 ? width : Math.Clamp(settings.Preferred, MathF.Min(1, width), width);
        var targetSmall = Math.Clamp(target / 3, settings.MinimumSmall, settings.MaximumSmall);
        var targetMedium = (target + targetSmall) / 2;
        var smallCount = hero && count >= 3 ? 2 : 1;
        var minimum = settings.MinimumSmall;
        if (width < minimum * (hero ? smallCount + 1.25f : 2))
            smallCount = 0;
        var mediumCount = hero ? 0 : 1;
        var reserved = hero ? minimum * smallCount : targetMedium + settings.MaximumSmall * smallCount;
        var maxLarge = (int)Math.Clamp(Math.Ceiling(width / (double)target), 1, Math.Min(int.MaxValue - 4L, (long)count + 2));
        var minLarge = (int)Math.Clamp(Math.Floor((width - (double)reserved) / target), 1, maxLarge);
        var fit = Find(smallCount, mediumCount, 0);
        if (!hero && fit.Slots > count && fit.SmallCount > 0)
            fit = Find(0, fit.MediumCount, fit.MediumCount);
        return fit;

        Fit Find(int small, int maxMedium, int minMedium)
        {
            var best = fallback;
            var bestCost = double.PositiveInfinity;
            var priority = 0;
            for (var large = maxLarge; large >= minLarge; large--)
            for (var medium = maxMedium; medium >= minMedium; medium--)
            {
                priority++;
                var available = width - ((double)large + medium + small - 1) * gap;
                var delta = available - large * (double)target - medium * (double)targetMedium - small * (double)targetSmall;
                var smallSize = small == 0 ? 0 : Math.Clamp(targetSmall + delta / small, minimum, settings.MaximumSmall);
                var largeSize = (available - (small + .5 * medium) * smallSize) / (large + .5 * medium);
                var mediumSize = (largeSize + smallSize) / 2;
                if (medium > 0)
                {
                    var adjustment = (target - largeSize) * large;
                    var transfer = Math.CopySign(Math.Min(Math.Abs(adjustment), Math.Max(0, mediumSize * .1 * medium)), adjustment);
                    largeSize += transfer / large;
                    mediumSize -= transfer / medium;
                }
                if (largeSize <= 0 || largeSize <= smallSize || medium > 0 && (mediumSize <= smallSize || mediumSize >= largeSize))
                    continue;
                var cost = Math.Abs(target - largeSize) * priority;
                if (cost >= bestCost)
                    continue;
                bestCost = cost;
                best = new((float)largeSize, (float)mediumSize, (float)smallSize, gap, large, medium, small, 10, 10);
                if (cost == 0)
                    return best;
            }
            return best;
        }
    }

    private static Fit FitUncontained(float width, CarouselSettings settings)
    {
        var gap = settings.Gap;
        var large = (float)Math.Min(width, (double)settings.Preferred + gap);
        if (large <= 0)
            return new(width, 0, 0, gap, 1, 0, 0, 10, 10);
        var largeCount = (int)Math.Clamp(Math.Floor(width / (double)large), 1, int.MaxValue - 4);
        var remaining = MathF.Max(0, width - large * largeCount);
        var medium = MathF.Max(10, remaining * 1.5f);
        if (medium > large * .85f)
            medium = MathF.Min(MathF.Max(large * .85f, remaining * 1.2f), large);
        if (remaining > 0 && medium == large)
            largeCount++;
        return new(large, medium, 0, gap, largeCount, remaining > 0 && medium < large ? 1 : 0, 0,
            MathF.Max(MathF.Min(10, settings.Preferred), medium / 2), 10);
    }
}
