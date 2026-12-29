using Duxel.Core;
using Duxel.Material3;

internal static class Material3SliderTrackTests
{
    private const int Width = 400;
    private static readonly UiColor Backdrop = new(12, 34, 56);

    internal static void Run(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, 260));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var level = new UiState<float>(.5f);
        var endpoints = new UiState<UiSliderRange>(new(.25f, .75f));
        var verticalLevel = new UiState<float>(.25f);
        using var continuous = Dux.SizedBox(Material.Slider("Continuous rail", level.Binding, 0, 1), width: 300);
        using var stepped = Dux.SizedBox(Material.Slider("Stepped rail", level.Binding, 0, 1, .25f), width: 300);
        using var range = Dux.SizedBox(Material.RangeSlider("Range rail", endpoints.Binding, 0, 1, .25f,
            lowerLabel: "Start thumb", upperLabel: "End thumb"), width: 300);
        using var vertical = Material.VerticalSlider("Top to bottom", verticalLevel.Binding, 0, 1, .25f);
        using var reversedVertical = Material.VerticalSlider("Bottom to top", verticalLevel.Binding, 0, 1,
            .25f, Material3ValueLabel.None, topToBottom: false);
        UiWidget widget = continuous;
        var disabled = false;
        var rtl = false;
        var reducedMotion = false;
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

        byte[] Frame(UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 20);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, 260), Backdrop, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            ui.BeginDisabled(disabled);
            try { widget.Render(ui); }
            finally { ui.EndDisabled(); }
        }, input ?? idle, prefersReducedMotion: reducedMotion);

        UiAccessibilityElement Slider(string name) => tree.CaptureSnapshot().Elements.Single(e =>
            e.Node is { Role: UiAccessibilityRole.Slider } && e.Node.Name == name);

        foreach (var dark in new[] { false, true })
        {
            var theme = dark ? Material3Theme.Dark : Material3Theme.Light;
            fixture.Context.SetDesign(theme);
            var colors = Material3Theme.Colors(theme.Theme);
            var inactiveInk = colors.SecondaryContainer ?? colors.SurfaceContainer;
            level.Value = .5f;
            widget = continuous;
            var rest = Frame();
            var bounds = Slider("Continuous rail").Node.Bounds;
            var left = (int)bounds.X;
            var right = (int)(bounds.X + bounds.Width);
            var middle = (int)(bounds.X + bounds.Width / 2);
            var cross = (int)(bounds.Y + bounds.Height / 2);
            check(Pixel(rest, right - 10, cross) == colors.Primary &&
                Pixel(rest, right - 14, cross) == inactiveInk &&
                Pixel(rest, middle + 5, cross) == Backdrop,
                $"Material continuous rail paints the far stop and preserves the gap (dark={dark})");
            check(Pixel(rest, middle - 11, cross - 7) == colors.Primary &&
                Pixel(rest, left + 3, cross - 7) == Backdrop,
                $"Material rail uses small inner corners and rounded outer ends (dark={dark})");

            widget = stepped;
            var steps = Frame();
            var steppedBounds = Slider("Stepped rail").Node.Bounds;
            var firstTick = steppedBounds.X + 10 + (steppedBounds.Width - 20) / 4;
            var thirdTick = steppedBounds.X + steppedBounds.Width - (firstTick - steppedBounds.X);
            var tickRow = (int)(steppedBounds.Y + steppedBounds.Height / 2);
            var firstInk = Pixel(steps, (int)firstTick, tickRow);
            var thirdInk = Pixel(steps, (int)thirdTick, tickRow);
            check(firstInk == inactiveInk && thirdInk == colors.Primary,
                $"Material interior ticks use the opposite segment color and the corner inset (dark={dark}, " +
                $"bounds={steppedBounds}, ticks={firstTick}/{thirdTick} at {tickRow}, " +
                $"colors={firstInk.Rgba:X8}/{thirdInk.Rgba:X8}, expected={inactiveInk.Rgba:X8}/{colors.Primary.Rgba:X8})");
            var pointer = idle with { MousePosition = new(firstTick, tickRow), LeftMousePressed = true, LeftMouseDown = true };
            Frame(pointer);
            Frame(pointer with { LeftMousePressed = false, LeftMouseDown = false, LeftMouseReleased = true });
            check(level.Value == .25f, $"Clicking a painted interior tick selects its exact step (dark={dark})");

            widget = range;
            var rangePaint = Frame();
            var startBounds = Slider("Start thumb").Node.Bounds;
            var endBounds = Slider("End thumb").Node.Bounds;
            var rangeLeft = (int)startBounds.X;
            var rangeRight = (int)(endBounds.X + endBounds.Width);
            var rangeRow = (int)(startBounds.Y + startBounds.Height / 2);
            var rangeWidth = rangeRight - rangeLeft;
            var nearStop = Pixel(rangePaint, rangeLeft + 10, rangeRow);
            var farStop = Pixel(rangePaint, rangeRight - 10, rangeRow);
            var centerTick = Pixel(rangePaint, rangeLeft + rangeWidth / 2, rangeRow);
            var gap = Pixel(rangePaint, rangeLeft + 15 + (rangeWidth - 20) / 4, rangeRow);
            check(nearStop == colors.Primary && farStop == colors.Primary && centerTick == inactiveInk && gap == Backdrop,
                $"Material range track has two stops, an interior tick, and separate thumb gaps (dark={dark}, " +
                $"left={rangeLeft}, right={rangeRight}, row={rangeRow}, colors={nearStop.Rgba:X8}/{farStop.Rgba:X8}/{centerTick.Rgba:X8}/{gap.Rgba:X8})");
            rtl = true;
            endpoints.Value = new(0, .75f);
            var rtlPaint = Frame();
            var rtlStart = Slider("Start thumb").Node.Bounds;
            var rtlEnd = Slider("End thumb").Node.Bounds;
            var rtlRow = (int)(rtlEnd.Y + rtlEnd.Height / 2);
            var rtlFarStop = Pixel(rtlPaint, (int)rtlEnd.X + 10, rtlRow);
            var rtlStartGap = Pixel(rtlPaint, (int)(rtlStart.X + rtlStart.Width) - 7, rtlRow);
            check(rtlStart.X > rtlEnd.X && rtlFarStop == colors.Primary && rtlStartGap == Backdrop,
                $"Material range limits mirror the remaining stop in RTL (dark={dark}, " +
                $"colors={rtlFarStop.Rgba:X8}/{rtlStartGap.Rgba:X8})");
            rtl = false;
            endpoints.Value = new(.25f, .75f);

            widget = continuous;
            level.Value = .5f;
            disabled = true;
            var disabledPaint = Frame();
            var disabledBounds = Slider("Continuous rail").Node.Bounds;
            var disabledCenter = new UiVector2(disabledBounds.X + disabledBounds.Width / 2, disabledBounds.Y + disabledBounds.Height / 2);
            Frame(idle with { MousePosition = new(disabledBounds.X + 3, disabledCenter.Y), LeftMouseDown = true, LeftMousePressed = true });
            check(Pixel(disabledPaint, (int)disabledCenter.X, (int)disabledCenter.Y - 18) ==
                Material3Theme.Blend(colors.Surface, colors.OnSurface, .38f) && level.Value == .5f,
                $"Disabled Material sliders paint a muted handle and reject pointer changes (dark={dark})");
            disabled = false;
            Frame();
        }

        CheckDirection(vertical, "Top to bottom", topToBottom: true);
        CheckDirection(reversedVertical, "Bottom to top", topToBottom: false);
        CheckAppearance();
        CheckSharedThumbPaint();
        CheckInsetFocus();
        CheckStandardThumb();
        CheckTrackVariants();
        CheckStandaloneTrack();
        CheckExplicitTrackPositions();

        void CheckExplicitTrackPositions()
        {
            var active = new UiColor(171, 91, 211);
            var inactive = new UiColor(52, 123, 173);
            var activeTick = new UiColor(224, 186, 116);
            var inactiveTick = new UiColor(117, 201, 103);
            var mutedTick = new UiColor(130, 120, 150);
            var fractions = new[] { 0f, .15f, .3f, .65f, .9f, 1f };
            var positions = new Material3SliderPositions(.15f, .65f, fractions);
            fractions[2] = .8f;
            var markers = new List<Material3SliderMarker>();
            var style = new Material3SliderTrackOptions(new(ActiveTrack: active, InactiveTrack: inactive,
                ActiveTick: activeTick, InactiveTick: inactiveTick, DisabledActiveTick: mutedTick), TrackThickness: 10)
            {
                DrawTick = (context, marker) =>
                {
                    markers.Add(marker);
                    context.Circle(marker.Center, marker.Radius, marker.Color);
                }
            };
            using var visual = Material.SliderTrack(positions, style, length: 200);
            widget = visual;
            var pixels = Frame();
            check(markers.Select(m => m.Center.X).SequenceEqual([20f, 50f, 80f, 150f, 200f, 220f]),
                "Explicit uneven ticks stay on their supplied centers, including both endpoints, after the input array changes");
            check(markers.Select(m => m.Color).SequenceEqual([inactiveTick, activeTick, activeTick, activeTick, inactiveTick, inactiveTick]),
                "The two exact active boundaries count as active ticks");
            check(Pixel(pixels, 47, 25) == active && Pixel(pixels, 153, 25) == active && Pixel(pixels, 170, 25) == inactive,
                "The classic active stroke keeps its round caps around explicit bounds");

            markers.Clear();
            rtl = true;
            var mirrored = Frame();
            rtl = false;
            check(markers.Select(m => m.Center.X).SequenceEqual([220f, 190f, 160f, 90f, 40f, 20f]) &&
                Pixel(mirrored, 87, 25) == active && Pixel(mirrored, 193, 25) == active,
                "RTL mirrors explicit stroke bounds and all tick centers");

            using var disabledVisual = Material.SliderTrack(positions, style with { Enabled = false }, length: 200);
            widget = disabledVisual;
            markers.Clear();
            Frame();
            check(markers.Count == 6 && markers.Skip(1).Take(3).All(m => m.Color == mutedTick),
                "Explicit active ticks use the disabled palette when requested");

            using var noTicks = Material.SliderTrack(positions, style with { ShowTicks = false }, length: 200);
            widget = noTicks;
            markers.Clear();
            Frame();
            check(markers.Count == 0, "Explicit tick rendering can be turned off without changing the interval");

            using var continuousTrack = Material.SliderTrack(new Material3SliderPositions(.5f, .5f), style, length: 200);
            widget = continuousTrack;
            var point = Frame();
            check(markers.Count == 0 && Pixel(point, 120, 25) == active && Pixel(point, 130, 25) == inactive,
                "An empty tick list draws no ticks and a zero-length range paints a rounded dot");
            check(Rejects(() => new Material3SliderPositions(.8f, .2f)) &&
                Rejects(() => new Material3SliderPositions(tickFractions: [.3f, float.NaN])),
                "Explicit intervals and ticks must be finite normalized fractions in range order");

            static bool Rejects(Func<Material3SliderPositions> create)
            {
                try { create(); }
                catch (ArgumentOutOfRangeException) { return true; }
                return false;
            }
        }

        void CheckStandaloneTrack()
        {
            var active = new UiColor(171, 91, 211);
            var inactive = new UiColor(52, 123, 173);
            var muted = new UiColor(130, 120, 150);
            var style = new Material3SliderTrackOptions(new(ActiveTrack: active, InactiveTrack: inactive,
                DisabledActiveTrack: muted, DisabledInactiveTrack: inactive),
                TrackThickness: 10, ShowTicks: false, TrackStyle: Material3SliderTrackStyle.Legacy);
            var state = new Material3SliderState(.25f, steps: 3);
            using var standalone = Material.SliderTrack(state, style, length: 200);
            widget = standalone;
            var before = Frame();
            state.Value = .75f;
            var after = Frame();
            check(Pixel(before, 120, 25) == inactive && Pixel(after, 120, 25) == active,
                "A standalone track paints changes from its single-value state");
            Click(new(70, 25));
            check(state.Value == .75f && !tree.CaptureSnapshot().Elements.Any(e => e.Node.Role == UiAccessibilityRole.Slider),
                "A standalone track has no slider accessibility node and does not respond to a pointer click");

            var rangeState = new Material3RangeSliderState(.2f, .6f);
            using var standaloneRange = Material.SliderTrack(rangeState, style, length: 200);
            widget = standaloneRange;
            rtl = true;
            var rangePixels = Frame();
            rtl = false;
            check(Pixel(rangePixels, 140, 25) == active && Pixel(rangePixels, 40, 25) == inactive,
                "A standalone range track mirrors its two endpoints in RTL");

            using var standaloneVertical = Material.SliderTrack(state, style with { Enabled = false },
                vertical: true, topToBottom: false, length: 160);
            widget = standaloneVertical;
            var verticalPixels = Frame();
            check(Pixel(verticalPixels, 25, 40) == inactive && Pixel(verticalPixels, 25, 145) == muted,
                "A standalone vertical track honors direction and disabled active color");

            using var slider = Dux.SizedBox(Material.Slider(state, "Typed track slot", appearance: new()
            {
                Track = Material.SliderTrack(state, style, length: 80)
            }), width: 300);
            widget = slider;
            var slotPixels = Frame();
            var bounds = Slider("Typed track slot").Node.Bounds;
            var row = (int)(bounds.Y + bounds.Height / 2);
            check(Pixel(slotPixels, (int)bounds.X + 115, row - 4) == active &&
                Pixel(slotPixels, (int)bounds.X + 115, row - 6) == Backdrop,
                "A track slot uses its configured thickness across the owning slider's width");
            Click(new(bounds.X + bounds.Width / 4, row));
            check(state.Value == .25f, "The owning slider still maps a click on a typed track slot to its exact step");
            using var shortTrack = Material.SliderTrack(state, style, length: 80);
            widget = shortTrack;
            Frame();
            state.DispatchRawDelta(74);
            check(state.Value == .5f, "Rendering a standalone track does not replace the interactive slider's delta geometry");
        }

        void CheckTrackVariants()
        {
            var selected = new UiColor(160, 101, 211);
            var unselected = new UiColor(55, 129, 169);
            var selectedTick = new UiColor(236, 219, 133);
            var unselectedTick = new UiColor(241, 121, 95);
            var ticks = new List<Material3SliderMarker>();
            var stops = new List<Material3SliderMarker>();
            var appearance = new Material3SliderAppearance(new(ActiveTrack: selected, InactiveTrack: unselected,
                ActiveTick: selectedTick, InactiveTick: unselectedTick))
            {
                DrawTick = (_, marker) => ticks.Add(marker),
                DrawStopIndicator = (_, marker) => stops.Add(marker)
            };
            using var round = Dux.SizedBox(Material.Slider(appearance, "Fixed corners", level.Binding, 0, 1), width: 300);
            using var shrinking = Dux.SizedBox(Material.Slider(appearance with { ShrinkTrackCorners = true },
                "Shrinking corners", level.Binding, 0, 1), width: 300);
            using var discrete = Dux.SizedBox(Material.Slider(appearance with { ShrinkTrackCorners = true },
                "Discrete corners", level.Binding, 0, 1, .01f), width: 300);
            widget = round;
            level.Value = .96f;
            var fixedPixels = Frame();
            var bounds = Slider("Fixed corners").Node.Bounds;
            var last = (int)(bounds.X + bounds.Width - 4);
            var row = (int)(bounds.Y + bounds.Height / 2);
            check(stops.Count == 0 && Pixel(fixedPixels, last, row) == Backdrop,
                "The fixed-corner track omits an inactive segment shorter than the outer radius");
            widget = shrinking;
            stops.Clear();
            var shrinkingPixels = Frame();
            check(Pixel(shrinkingPixels, last, row) == unselected &&
                stops.Count == 1 && MathF.Abs(stops[0].Center.X - (bounds.X + bounds.Width - 10)) < .01f,
                "The shrinking track draws the short segment and keeps its stop at the track corner offset");
            widget = discrete;
            stops.Clear();
            level.Value = .99f;
            check(Pixel(Frame(), last, row) == Backdrop && stops.Count == 0,
                "Even with corner shrinking enabled, a discrete track omits the same short segment");

            widget = round;
            level.Value = .04f;
            var left = (int)bounds.X;
            check(Pixel(Frame(), left + 4, row) == Backdrop, "A short fixed-corner LTR fill uses the outer corner threshold");
            rtl = true;
            check(Pixel(Frame(), last, row) == selected, "The mirrored fill uses the inner corner threshold at its physical start");
            rtl = false;

            var unmarked = appearance with { ShowStopIndicators = false };
            using var markedRange = Dux.SizedBox(Material.RangeSlider(unmarked, "Range endpoint ticks", endpoints.Binding, 0, 1, .25f,
                lowerLabel: "Endpoint lower", upperLabel: "Endpoint upper"), width: 300);
            widget = markedRange;
            endpoints.Value = new(.25f, .75f);
            ticks.Clear();
            stops.Clear();
            Frame();
            check(stops.Count == 0 && ticks.Select(tick => tick.Color).SequenceEqual([unselectedTick, selectedTick, unselectedTick]),
                "Disabling stops includes both range endpoint ticks and colors the midpoint from the active segment");
            check(ticks.Count == 3 && MathF.Abs(ticks[0].Center.X - (bounds.X + 10)) < .01f &&
                MathF.Abs(ticks[2].Center.X - (bounds.X + bounds.Width - 10)) < .01f,
                "Segmented endpoint ticks use the same corner inset as the interior tick grid");

            var legacyAppearance = appearance with { TrackStyle = Material3SliderTrackStyle.Legacy };
            using var legacy = Dux.SizedBox(Material.Slider(legacyAppearance, "Legacy stroke", level.Binding, 0, 1, .25f), width: 300);
            widget = legacy;
            level.Value = .5f;
            ticks.Clear();
            stops.Clear();
            var legacyPixels = Frame();
            var midpoint = left + 150;
            check(Pixel(legacyPixels, midpoint + 6, row) == selected && Pixel(legacyPixels, midpoint + 11, row) == unselected,
                "The legacy rounded stroke paints across the handle with no segmented clearance");
            check(stops.Count == 0 && ticks.Count == 5 &&
                MathF.Abs(ticks[0].Center.X - (left + 2)) < .01f && MathF.Abs(ticks[4].Center.X - (left + 298)) < .01f,
                "The legacy track draws both endpoints and all interior ticks on the full axis without stops");
            Click(new(left + 76, row));
            check(level.Value == .25f, "The legacy slider snaps at the full-axis quarter tick");

            using var legacyRange = Dux.SizedBox(Material.RangeSlider(legacyAppearance, "Legacy range", endpoints.Binding, 0, 1, .25f,
                lowerLabel: "Legacy lower", upperLabel: "Legacy upper"), width: 300);
            widget = legacyRange;
            rtl = true;
            endpoints.Value = new(.25f, .75f);
            ticks.Clear();
            var rangePixels = Frame();
            check(ticks.Count == 5 && ticks[0].Center.X > ticks[4].Center.X &&
                Pixel(rangePixels, midpoint, row + 5) == selected && Pixel(rangePixels, last, row + 5) == unselected,
                "The legacy range mirrors the tick order and paints the selected interval between thumbs in RTL");
            rtl = false;

            var fineState = new Material3SliderState(.4f, steps: 1_000_000);
            using var fine = Dux.SizedBox(Material.Slider(fineState, "Fine ticks", appearance: unmarked), width: 300);
            widget = fine;
            ticks.Clear();
            Frame();
            check(ticks.Count is > 400 and <= 602 && ticks.Any(tick => tick.Color == selectedTick)
                && ticks.Any(tick => tick.Color == unselectedTick),
                $"Dense markers paint on both sides with work bounded by physical track width ({ticks.Count} samples)");
        }

        void CheckStandardThumb()
        {
            var ink = new UiColor(237, 117, 91);
            var muted = new UiColor(121, 116, 102);
            var upperInk = new UiColor(66, 173, 111);
            var source = new UiInteractionSource();
            var upperSource = new UiInteractionSource();
            var shape = new Material3SliderThumbOptions(MainAxisSize: 12, CrossAxisSize: 24,
                Colors: new(Thumb: ink, DisabledThumb: muted)) { InteractionSource = source };
            using var standalone = Material.SliderThumb(shape);
            widget = standalone;
            var rest = Frame();
            check(HorizontalInk(rest, 31, ink) == 12, "A standalone standard thumb paints its configured nominal width");
            var mouse = idle with { MousePosition = new(22, 31) };
            Frame(mouse);
            check(source.Active == UiInteraction.Hover && fixture.Context.State.MouseCursor == UiMouseCursor.Hand,
                "A standalone thumb reports hover and sets the hand cursor on its measured bounds");
            using (source.Begin(UiInteraction.Drag))
            {
                var compressed = Frame(mouse);
                check(HorizontalInk(compressed, 31, ink) == 6 && (source.Active & UiInteraction.Hover) != 0,
                    "An external drag halves paint along the track while retaining the nominal hover area");
            }
            using var disabledThumb = Material.SliderThumb(shape with { Enabled = false, Vertical = true });
            widget = disabledThumb;
            using (source.Begin(UiInteraction.Focus))
            {
                var disabledPixels = Frame(mouse);
                check(VerticalInk(disabledPixels, 31, muted) == 6 && (source.Active & UiInteraction.Hover) != 0,
                    "A disabled standalone vertical thumb observes external focus and hover while using its disabled color");
            }

            using var disabledSlider = Dux.SizedBox(Material.Slider(new Material3SliderAppearance { Thumb = Material.SliderThumb(shape) },
                "Disabled standard thumb", level.Binding, 0, 1), width: 300);
            widget = disabledSlider;
            disabled = true;
            level.Value = .5f;
            var disabledRest = Frame();
            var disabledBounds = Slider("Disabled standard thumb").Node.Bounds;
            var disabledRow = (int)(disabledBounds.Y + disabledBounds.Height / 2);
            using (source.Begin(UiInteraction.Drag))
            {
                var at = new UiVector2(disabledBounds.X + disabledBounds.Width / 2 + 4, disabledRow);
                var observed = Frame(idle with { MousePosition = at });
                Click(new(disabledBounds.X + 10, disabledRow));
                check(HorizontalInk(disabledRest, disabledRow, muted) == 12 && HorizontalInk(observed, disabledRow, muted) == 6
                    && source.Active == UiInteraction.Drag && level.Value == .5f,
                    "A disabled slider observes external drag for paint and ignores local hover and click");
            }
            disabled = false;

            var verticalAppearance = new Material3SliderAppearance { Thumb = Material.SliderThumb(shape) };
            using var verticalStandard = Material.VerticalSlider(verticalAppearance, "Standard vertical thumb", verticalLevel.Binding, 0, 1);
            widget = verticalStandard;
            verticalLevel.Value = .5f;
            var verticalRest = Frame();
            var verticalBounds = Slider("Standard vertical thumb").Node.Bounds;
            var verticalX = (int)(verticalBounds.X + verticalBounds.Width / 2);
            var verticalY = (int)(verticalBounds.Y + verticalBounds.Height / 2);
            using (source.Begin(UiInteraction.Press))
            {
                var verticalPress = Frame();
                check(VerticalInk(verticalRest, verticalX, ink) == 12 && VerticalInk(verticalPress, verticalX, ink) == 6 &&
                    Slider("Standard vertical thumb").Node.Bounds == verticalBounds,
                    "A standard custom thumb follows the vertical slider and compresses without changing its bounds");
            }
            Frame(idle with { MousePosition = new(verticalX, verticalY + 4) });
            check(source.Active == UiInteraction.Hover, "The source on a custom vertical thumb observes its owning slider's hover");

            var rangeAppearance = new Material3SliderAppearance
            {
                Thumb = Material.SliderThumb(shape),
                UpperThumb = Material.SliderThumb(new(MainAxisSize: 20, CrossAxisSize: 32, Colors: new(Thumb: upperInk))
                { InteractionSource = upperSource })
            };
            using var standardRange = Dux.SizedBox(Material.RangeSlider(rangeAppearance, "Standard range thumbs", endpoints.Binding,
                0, 1, lowerLabel: "Standard lower", upperLabel: "Standard upper"), width: 300);
            widget = standardRange;
            endpoints.Value = new(.25f, .75f);
            var rangeRest = Frame();
            var lowerBounds = Slider("Standard lower").Node.Bounds;
            var upperBounds = Slider("Standard upper").Node.Bounds;
            var row = (int)(lowerBounds.Y + lowerBounds.Height / 2);
            var trackLength = lowerBounds.Width + upperBounds.Width - 16;
            var lowerX = lowerBounds.X + 6 + trackLength * .25f;
            var upperX = lowerBounds.X + 6 + trackLength * .75f;
            check(HorizontalInk(rangeRest, row, ink) == 12 && HorizontalInk(rangeRest, row, upperInk) == 20,
                "Both range slots paint their own configurable standard thumb widths");
            Frame(idle with { MousePosition = new(lowerX + 3, row) });
            check(source.Active == UiInteraction.Hover && upperSource.Active == UiInteraction.None,
                "Only the lower source publishes hover over its standard thumb");
            var rail = new UiVector2(lowerX - 24, row);
            Frame(idle with { MousePosition = rail });
            check(source.Active == UiInteraction.None && upperSource.Active == UiInteraction.None &&
                fixture.Context.State.MouseCursor != UiMouseCursor.Hand,
                "An unoccupied stretch of rail does not publish thumb hover or use the hand cursor");
            Frame(idle with { MousePosition = new(upperX + 6, row) });
            check(source.Active == UiInteraction.None && upperSource.Active == UiInteraction.Hover,
                "Moving to the upper standard thumb transfers hover to its source");
            using (upperSource.Begin(UiInteraction.Drag))
            {
                var rangeDrag = Frame();
                check(HorizontalInk(rangeDrag, row, ink) == 12 && HorizontalInk(rangeDrag, row, upperInk) == 10,
                    "The two configured range thumbs compress independently");
            }
            Click(rail);
            check(endpoints.Value.Lower < .25f && endpoints.Value.Upper == .75f,
                "The track still accepts a tap outside the thumb hover bounds");
            endpoints.Value = new(.44f, .46f);
            Frame(idle with { MousePosition = new(lowerBounds.X + 6 + trackLength * .44f, row) });
            check((source.Active & UiInteraction.Hover) == 0 && (upperSource.Active & UiInteraction.Hover) != 0,
                $"The upper thumb owns hover where it paints across the input split ({source.Active}/{upperSource.Active})");

            static int HorizontalInk(byte[] pixels, int row, UiColor color)
                => Enumerable.Range(0, Width).Count(x => Pixel(pixels, x, row) == color);
            static int VerticalInk(byte[] pixels, int column, UiColor color)
                => Enumerable.Range(0, pixels.Length / (Width * 4)).Count(y => Pixel(pixels, column, y) == color);
        }

        void CheckInsetFocus()
        {
            var outer = new UiColor(236, 146, 72);
            var inner = new UiColor(51, 177, 139);
            var selected = new UiColor(91, 63, 178);
            var unselected = new UiColor(53, 112, 180);
            var handle = new UiColor(232, 203, 76);
            var options = new Material3RippleOptions(Focus: Material3RippleFocus.InsetRing)
            {
                OuterStrokeColor = outer,
                InnerStrokeColor = inner
            };
            var appearance = new Material3SliderAppearance(new(Thumb: handle, ActiveTrack: selected, InactiveTrack: unselected));
            reducedMotion = true;

            foreach (var dark in new[] { false, true })
            {
                fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
                using var horizontalRing = Dux.SizedBox(Material.RippleTheme(Material.Slider(appearance, "Inset horizontal",
                    level.Binding, 0, 1, .25f), options), width: 300);
                widget = horizontalRing;
                level.Value = .5f;
                var rest = Frame();
                var bounds = Slider("Inset horizontal").Node.Bounds;
                var center = (int)(bounds.X + bounds.Width / 2);
                var row = (int)(bounds.Y + bounds.Height / 2);
                var focused = Focus("Inset horizontal");
                check(Pixel(focused, center + 5, row) == outer && Pixel(focused, center + 3, row) == inner &&
                    Pixel(focused, center, row) == handle, $"The inset ring uses both configured strokes around the slider handle (dark={dark})");
                check(Pixel(rest, center - 10, row) == selected && Pixel(focused, center - 10, row) == Backdrop &&
                    Pixel(focused, center - 14, row) == selected && Slider("Inset horizontal").Node.Bounds == bounds,
                    $"Focus adds four units of track clearance without changing slider bounds (dark={dark})");
                var firstTick = bounds.X + 10 + (bounds.Width - 20) * .25f;
                Click(new(firstTick, row));
                check(level.Value == .25f, $"Clicking the focused slider still maps to the same tick (dark={dark})");
            }

            var centeredStyle = appearance with { CenteredTrack = true };
            using var centeredRing = Dux.SizedBox(Material.RippleTheme(Material.Slider(centeredStyle, "Inset centered",
                level.Binding, 0, 1), options), width: 300);
            widget = centeredRing;
            level.Value = .75f;
            var beforeCenter = Frame();
            var centeredBounds = Slider("Inset centered").Node.Bounds;
            var midpoint = (int)(centeredBounds.X + centeredBounds.Width / 2);
            var centerRow = (int)(centeredBounds.Y + centeredBounds.Height / 2);
            var afterCenter = Focus("Inset centered");
            check(Pixel(beforeCenter, midpoint - 8, centerRow) == unselected && Pixel(afterCenter, midpoint - 8, centerRow) == Backdrop,
                "An inset focus ring increases the centered track clearance on the inactive side of the midpoint");

            using var verticalRing = Material.RippleTheme(Material.VerticalSlider(appearance, "Inset vertical",
                verticalLevel.Binding, 0, 1, .25f, topToBottom: false), options);
            widget = verticalRing;
            verticalLevel.Value = .5f;
            Frame();
            var verticalBounds = Slider("Inset vertical").Node.Bounds;
            var verticalX = (int)(verticalBounds.X + verticalBounds.Width / 2);
            var verticalY = (int)(verticalBounds.Y + verticalBounds.Height / 2);
            var verticalPixels = Focus("Inset vertical");
            check(Pixel(verticalPixels, verticalX, verticalY - 5) == outer &&
                Pixel(verticalPixels, verticalX, verticalY - 3) == inner &&
                Pixel(verticalPixels, verticalX, verticalY - 10) == Backdrop,
                "The reversed vertical slider draws its ring and clearance along the vertical axis");
            Click(new(verticalX, verticalBounds.Y + 2));
            check(verticalLevel.Value == 1, "A focused reversed vertical slider still maps its top endpoint to the maximum");

            var rangeStyle = appearance with
            {
                Thumb = Material.HorizontalDivider(new Material3DividerOptions(Length: 12, Thickness: 22, Color: handle)),
                UpperThumb = Material.HorizontalDivider(new Material3DividerOptions(Length: 32, Thickness: 34, Color: handle))
            };
            using var rangeRing = Material.RippleTheme(Material.RangeSlider(rangeStyle, "Inset range", endpoints.Binding,
                0, 1, lowerLabel: "Inset lower", upperLabel: "Inset upper"), options);
            widget = rangeRing;
            rtl = true;
            endpoints.Value = new(0, 1);
            Frame();
            var lowerBounds = Slider("Inset lower").Node.Bounds;
            var upperBounds = Slider("Inset upper").Node.Bounds;
            var lowerCenter = (int)(lowerBounds.X + lowerBounds.Width - 6);
            var upperCenter = (int)upperBounds.X + 16;
            var rangeRow = (int)(lowerBounds.Y + lowerBounds.Height / 2);
            var lowerPixels = Focus("Inset lower");
            var upperPixels = Focus("Inset upper");
            // The 40 x 42 outline has only two straight rows. When the line above it
            // changes height, coverage at the joint with the arc can round by one
            // channel level. Check the full two-color stroke and its outer boundary.
            bool HasRing(byte[] focused, byte[] idle, int edge, int inward)
            {
                if (Pixel(focused, edge - inward, rangeRow) != Backdrop) return false;
                for (int i = 0; i < 4; i++)
                {
                    int x = edge + i * inward;
                    if (Pixel(idle, x, rangeRow) != Backdrop) return false;
                    var actual = Pixel(focused, x, rangeRow).Rgba;
                    var expected = (i < 2 ? outer : inner).Rgba;
                    if ((actual >> 24) != (expected >> 24)) return false;
                    for (int shift = 0; shift < 24; shift += 8)
                        if (Math.Abs((byte)(actual >> shift) - (byte)(expected >> shift)) > 1) return false;
                }
                // Each stroke must also have its exact requested color near the center.
                for (int y = rangeRow - 1; y <= rangeRow + 1; y++)
                    if (Pixel(focused, edge + inward, y) == outer && Pixel(focused, edge + 3 * inward, y) == inner)
                        return true;
                return false;
            }

            check(HasRing(lowerPixels, upperPixels, lowerCenter + 9, -1) &&
                HasRing(upperPixels, lowerPixels, upperCenter - 20, 1),
                $"RTL focuses each differently sized range handle independently, including overflow at the track ends " +
                $"(centers={lowerCenter}/{upperCenter}, row={rangeRow}, " +
                $"ring={Pixel(lowerPixels, lowerCenter + 9, rangeRow).Rgba:X8}/{Pixel(upperPixels, upperCenter - 19, rangeRow).Rgba:X8})");
            check(Pixel(lowerPixels, lowerCenter - 14, rangeRow) == Backdrop && Pixel(upperPixels, lowerCenter - 14, rangeRow) == selected &&
                Pixel(lowerPixels, upperCenter + 24, rangeRow) == selected && Pixel(upperPixels, upperCenter + 24, rangeRow) == Backdrop,
                $"Only the focused range handle adds clearance to the track " +
                $"(lower={Pixel(lowerPixels, lowerCenter - 14, rangeRow).Rgba:X8}/{Pixel(upperPixels, lowerCenter - 14, rangeRow).Rgba:X8}, " +
                $"upper={Pixel(lowerPixels, upperCenter + 24, rangeRow).Rgba:X8}/{Pixel(upperPixels, upperCenter + 24, rangeRow).Rgba:X8})");
            rtl = false;
            reducedMotion = false;

            byte[] Focus(string name)
            {
                var node = Slider(name);
                if (tree.RequestAction(node.Node.Id, node.RuntimeId, UiAccessibilityAction.Focus, wait: false) != UiAccessibilityResult.Success)
                    throw new InvalidOperationException($"Could not focus {name}.");
                return Frame();
            }
        }

        void CheckSharedThumbPaint()
        {
            var first = new UiInteractionSource();
            var second = new UiInteractionSource();
            var ink = new UiColor(238, 120, 20);
            using var control = Dux.SizedBox(Material.RangeSlider(new Material3SliderAppearance(new(Thumb: ink))
            {
                InteractionSource = first,
                UpperInteractionSource = second
            }, "Shared thumbs", endpoints.Binding, 0, 1, lowerLabel: "Shared lower", upperLabel: "Shared upper"), width: 300);
            endpoints.Value = new(.25f, .75f);
            widget = control;
            var rest = Frame();
            var bounds = Slider("Shared lower").Node.Bounds;
            var row = (int)(bounds.Y + bounds.Height / 2) - 12;
            var midpoint = (int)(bounds.X + bounds.Width);
            var restLower = WidthOfThumb(rest, 0, midpoint);
            var restUpper = WidthOfThumb(rest, midpoint, Width);
            using (second.Begin(UiInteraction.Drag))
            {
                var dragging = Frame();
                check(restLower == 4 && restUpper == 4 && WidthOfThumb(dragging, 0, midpoint) == 4 &&
                    WidthOfThumb(dragging, midpoint, Width) == 2, "An external drag compresses only the named Material range handle");
            }
            using (first.Begin(UiInteraction.Focus))
            {
                var focused = Frame();
                check(WidthOfThumb(focused, 0, midpoint) == 2 && WidthOfThumb(focused, midpoint, Width) == 4,
                    "A shared focus interaction compresses its handle while the released drag restores the other");
            }
            var restored = Frame();
            check(WidthOfThumb(restored, 0, midpoint) == 4 && WidthOfThumb(restored, midpoint, Width) == 4,
                "Ending external interactions restores both Material range handles");

            int WidthOfThumb(byte[] image, int from, int to)
                => Enumerable.Range(from, to - from).Count(x => Pixel(image, x, row) == ink);
        }

        void CheckAppearance()
        {
            var trackColor = new UiColor(31, 128, 135);
            var lowerColor = new UiColor(238, 120, 20);
            var upperColor = new UiColor(80, 190, 71);
            using var customRange = Dux.SizedBox(Material.RangeSlider(new Material3SliderAppearance
            {
                Track = Material.HorizontalDivider(new Material3DividerOptions(Thickness: 8, Color: trackColor)),
                Thumb = Material.HorizontalDivider(new Material3DividerOptions(Length: 12, Thickness: 22, Color: lowerColor)),
                UpperThumb = Material.HorizontalDivider(new Material3DividerOptions(Length: 32, Thickness: 34, Color: upperColor))
            }, "Custom range", endpoints.Binding, 0, 1, .25f, lowerLabel: "Custom lower", upperLabel: "Custom upper"), width: 300);
            widget = customRange;
            endpoints.Value = new(0, 1);
            var custom = Frame();
            var lower = Slider("Custom lower").Node.Bounds;
            var upper = Slider("Custom upper").Node.Bounds;
            var left = (int)lower.X;
            var right = (int)(upper.X + upper.Width);
            var row = (int)(lower.Y + lower.Height / 2);
            check(Pixel(custom, left + 6, row) == lowerColor && Pixel(custom, right - 16, row) == upperColor &&
                Pixel(custom, (left + right) / 2, row) == trackColor &&
                Pixel(custom, (left + right) / 2, row + 6) == Backdrop,
                "Range uses the measured 12- and 32-unit handles and an 8-unit custom track");

            var firstTick = left + 6 + (right - left - 22) * .25f;
            Click(new(firstTick, row));
            check(endpoints.Value == new UiSliderRange(.25f, 1), "Range input uses the custom track's reachable interval");
            endpoints.Value = new(0, 1);
            rtl = true;
            custom = Frame();
            lower = Slider("Custom lower").Node.Bounds;
            upper = Slider("Custom upper").Node.Bounds;
            check(lower.X > upper.X && Pixel(custom, (int)upper.X + 16, row) == upperColor &&
                Pixel(custom, (int)(lower.X + lower.Width) - 6, row) == lowerColor,
                "RTL mirrors each custom handle and keeps its own extent");
            rtl = false;

            using var customVertical = Material.VerticalSlider(new Material3SliderAppearance
            {
                Track = Material.VerticalDivider(new Material3DividerOptions(Thickness: 8, Color: trackColor)),
                Thumb = Material.HorizontalDivider(new Material3DividerOptions(Length: 36, Thickness: 18, Color: lowerColor))
            }, "Custom vertical", verticalLevel.Binding, 0, 1);
            widget = customVertical;
            verticalLevel.Value = 0;
            var verticalPaint = Frame();
            var verticalBounds = Slider("Custom vertical").Node.Bounds;
            var centerX = (int)(verticalBounds.X + verticalBounds.Width / 2);
            var top = (int)verticalBounds.Y;
            check(Pixel(verticalPaint, centerX + 15, top + 9) == lowerColor &&
                Pixel(verticalPaint, centerX, top + 35) == trackColor && Pixel(verticalPaint, centerX + 7, top + 35) == Backdrop,
                "Vertical slots center the custom handle and stretch the track along the vertical axis");
            Click(new(centerX, verticalBounds.Y + verticalBounds.Height - 9));
            check(verticalLevel.Value == 1, "Vertical custom handle travel reaches the configured bottom endpoint");

            var ticks = new List<Material3SliderMarker>();
            var stops = new List<Material3SliderMarker>();
            var activeInk = new UiColor(187, 40, 180);
            var disabledInk = new UiColor(122, 95, 40);
            var style = new Material3SliderAppearance(
                new(Thumb: lowerColor, ActiveTrack: activeInk, InactiveTrack: trackColor,
                    ActiveTick: upperColor, InactiveTick: lowerColor, DisabledActiveTrack: disabledInk),
                TrackThickness: 12, TrackCornerRadius: 4, InsideCornerRadius: 1, CenteredTrack: true)
            {
                DrawTick = (_, marker) => ticks.Add(marker),
                DrawStopIndicator = (_, marker) => stops.Add(marker)
            };
            using var centered = Dux.SizedBox(Material.Slider(style, "Centered rail", level.Binding, 0, 1, .25f), width: 300);
            using var unmarked = Dux.SizedBox(Material.Slider(style with { ShowTicks = false, ShowStopIndicators = false },
                "Unmarked rail", level.Binding, 0, 1, .25f), width: 300);
            widget = centered;
            level.Value = .25f;
            var centeredPaint = Frame();
            var centerBounds = Slider("Centered rail").Node.Bounds;
            var centerRow = (int)(centerBounds.Y + centerBounds.Height / 2);
            var centerLeft = (int)centerBounds.X;
            check(Pixel(centeredPaint, centerLeft + 120, centerRow) == activeInk &&
                Pixel(centeredPaint, centerLeft + 180, centerRow) == trackColor &&
                Pixel(centeredPaint, centerLeft + 120, centerRow + 8) == Backdrop,
                "Centered style paints only between the middle and the handle using the requested thickness and colors");
            check(stops.Count == 2 && stops.All(marker => marker.Color == activeInk) &&
                ticks.Count == 1 && ticks[0].Color == lowerColor &&
                Pixel(centeredPaint, centerLeft + 152, centerRow) == Backdrop,
                $"Centered track skips the midpoint tick and leaves a gap on the inactive side ({stops.Count} stops, {ticks.Count} ticks)");
            ticks.Clear();
            level.Value = .1f;
            Frame();
            check(ticks.Count == 2 && ticks.Any(marker => marker.Color == upperColor) && ticks.Any(marker => marker.Color == lowerColor),
                "Custom tick painter receives the active and inactive tick colors");
            disabled = true;
            check(Pixel(Frame(), centerLeft + 120, centerRow) == disabledInk, "Disabled slider uses its own configured track role");
            disabled = false;
            ticks.Clear();
            stops.Clear();
            widget = unmarked;
            Frame();
            check(ticks.Count == 0 && stops.Count == 0, "Tick and stop visibility switches also suppress their custom painters");
        }

        void Click(UiVector2 position)
        {
            var press = idle with { MousePosition = position, LeftMousePressed = true, LeftMouseDown = true };
            Frame(press);
            Frame(press with { LeftMousePressed = false, LeftMouseDown = false, LeftMouseReleased = true });
        }

        void CheckDirection(UiWidget control, string name, bool topToBottom)
        {
            widget = control;
            verticalLevel.Value = .25f;
            Frame();
            var bounds = Slider(name).Node.Bounds;
            var click = idle with { MousePosition = new(bounds.X + bounds.Width / 2, bounds.Y + 2),
                LeftMousePressed = true, LeftMouseDown = true };
            Frame(click);
            Frame(click with { LeftMousePressed = false, LeftMouseDown = false, LeftMouseReleased = true });
            var expected = topToBottom ? 0 : 1;
            check(verticalLevel.Value == expected && Slider(name).Node.Range is { Vertical: true } info && info.Value == expected,
                $"Material vertical slider uses its configured direction in pointer input and accessibility ({name})");
        }
    }

    private static UiColor Pixel(byte[] image, int x, int y)
    {
        var index = (y * Width + x) * 4;
        return new(image[index], image[index + 1], image[index + 2], image[index + 3]);
    }
}
