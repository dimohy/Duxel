using Duxel.Core;
using Duxel.Material3;

internal static class Material3CarouselTests
{
    internal static void RunCaptionRendering(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(686, 200));
        fixture.Context.SetDesign(Material3Theme.Light);

        (int Ink, byte[] Pixels) CaptureText(string title, string caption, int? carouselHeight)
        {
            byte[] Capture(string heading, string description)
            {
                return fixture.Capture(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 12);
                    if (carouselHeight is { } height)
                    {
                        using var carousel = Material.HorizontalCenteredHeroCarousel("Caption check", new UiState<int>(1).Binding,
                            [Material.Card("Third", Material.Text(" ")), Material.Card(heading, Material.Text(description, 20)),
                             Material.Card("Fifth", Material.Text(" "))],
                            width: 620, height: height, contentPadding: 8, reducedMotion: true);
                        carousel.Render(ui);
                    }
                    else
                    {
                        var context = new UiControlContext(ui);
                        ui.GetWindowDrawList().AddRectFilled(new(0, 0, 686, 200), context.Theme.PopupBg);
                        context.TextAtSize(heading, 20);
                        context.TextAtSize(description, 20);
                    }
                });
            }

            const string blankText = "      ";
            var blank = Capture(blankText, blankText);
            var visible = Capture(title, caption);
            var ink = 0;
            for (var pixel = 0; pixel < visible.Length; pixel += 4)
                if (!visible.AsSpan(pixel, 3).SequenceEqual(blank.AsSpan(pixel, 3)))
                    ink++;
            return (ink, visible);
        }

        const string blank = "      ";
        var clipped = CaptureText(blank, "Saved", 90);
        var reference = CaptureText(blank, "Saved", null);
        check(reference.Ink > 50 && clipped.Ink < reference.Ink,
            $"A short carousel still clips oversized content at its mask ({clipped.Ink}/{reference.Ink} ink pixels)");
        foreach (var scale in new[] { 1f, 1.5f })
        {
            fixture.Context.SetContentScale(scale);
            var title = CaptureText("Fourth", blank, 136);
            var unmaskedTitle = CaptureText("Fourth", blank, null);
            var caption = CaptureText(blank, "Saved", 136);
            var unmaskedCaption = CaptureText(blank, "Saved", null);
            var card = CaptureText("Fourth", "Saved", 136);
            fixture.WriteCapturePng(Path.Combine(output, $"carousel-caption-{(int)(scale * 100)}.png"), card.Pixels);
            check(unmaskedTitle.Ink > 50 && title.Ink == unmaskedTitle.Ink,
                $"The carousel title matches the unclipped glyphs at {scale:P0} text scale ({title.Ink}/{unmaskedTitle.Ink} ink pixels)");
            check(unmaskedCaption.Ink > 50 && caption.Ink == unmaskedCaption.Ink,
                $"The carousel caption matches the unclipped glyphs at {scale:P0} text scale ({caption.Ink}/{unmaskedCaption.Ink} ink pixels)");
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        var capsule = new UiRect(381.0475769042969f, 58, 30.000099182128906f, 42);
        check(UiImmediateContext.ContainsRoundedRect(capsule, 24, new(396.0476379394531f, 79))
            && !UiImmediateContext.ContainsRoundedRect(capsule, 24, new(capsule.X + .125f, capsule.Y + .125f)),
            "The reported fractional capsule stays clickable at its center and rejects its clipped corner");
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        ControlFontFixture.Configure(context);
        var state = new UiState<int>(2);
        var visible = new List<(int Item, UiRect Clip)>();
        const string label = "Material carousel";
        UiWidget[] Items(int count = 7) => Enumerable.Range(0, count)
            .Select(i => (UiWidget)new Probe(ui => visible.Add((i, ui.GetWindowDrawList().GetClipRect())))).ToArray();
        using var hero = Material.HorizontalCenteredHeroCarousel(label, state.Binding, Items(), width: 492,
            height: 120, itemSpacing: 8, contentPadding: 6, reducedMotion: true);
        UiWidget active = hero;
        var rtl = false;

        void Frame(UiVector2? pointer = null, bool down = false, bool press = false, bool release = false,
            UiKeyEvent[]? keys = null, float horizontalWheel = 0, float verticalWheel = 0, bool reduceMotion = false, bool touch = false)
        {
            visible.Clear();
            var input = new UiInputState(pointer ?? new(-100, -100), down, false, press, release, false, false,
                verticalWheel, horizontalWheel, keys ?? [], [], default, default) { IsTouchContact = touch };
            context.NewFrame(new(1f / 60, new(640, 480), new(1, 1)) { PrefersReducedMotion = reduceMotion },
                input, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                active.Render(ui);
            }));
            using var draw = context.GetDrawData();
        }

        UiAccessibilityElement Find(string name)
        {
            UiAccessibilityElement? Visit(string? id)
            {
                while (id is not null && tree.TryGet(id, out var item))
                {
                    if (item.Node.Name == name)
                        return item;
                    if (Visit(item.FirstChild) is { } child)
                        return child;
                    id = item.Next;
                }
                return null;
            }
            return Visit(tree.Root.First) ?? throw new InvalidOperationException($"Missing accessible element '{name}'.");
        }

        CheckStatefulCarousels();
        CheckFlingModes();
        CheckPaddingAndInitialPosition();
        CheckOnDemandCards();
        CheckMotionOverrides();

        double LogicalOffset(string name) => Find(name).Node.Scroll!.Value.HorizontalRevealOffset;

        void CheckMotionOverrides()
        {
            const string motionLabel = "Motion override";
            var owner = new Material3CarouselState();
            var motion = new Material3CarouselMotionOptions(new(Material3CarouselSnap.Tween, DurationSeconds: .4f,
                Easing: UiAnimationEasing.Linear));
            using (var carousel = Material.HorizontalUncontainedCarousel(motionLabel, owner, Items(12), 165,
                width: 412, height: 100, itemSpacing: 5, flingMode: Material3CarouselFlingMode.SingleAdvance, motion: motion))
            {
                active = carousel;
                owner.ScrollToItem(1);
                Frame();
                var stride = LogicalOffset(motionLabel);
                owner.ScrollToItem(0);
                Frame();
                ReleasePointer();
                var release = LogicalOffset(motionLabel);
                for (var i = 0; i < 12; i++) Frame();
                var halfway = LogicalOffset(motionLabel);
                check(owner.IsScrollInProgress && Math.Abs(halfway - (release + stride) / 2) < 1,
                    $"A linear snap reaches its exact halfway position after half its configured duration ({halfway}/{release}/{stride})");
                for (var i = 0; i < 14; i++) Frame();
                check(!owner.IsScrollInProgress && Math.Abs(LogicalOffset(motionLabel) - stride) < .02,
                    "The configured tween stops at the snap point without scheduling extra frames");

                owner.ScrollToItem(0);
                Frame();
                owner.AnimateScrollToItem(3, new(Material3CarouselSnap.Tween, DurationSeconds: .2f)
                {
                    Progress = progress => progress * progress
                });
                Frame();
                for (var i = 0; i < 6; i++) Frame();
                check(owner.IsScrollInProgress && Math.Abs(LogicalOffset(motionLabel) - .75 * stride) < 1,
                    "A programmatic tween uses its C# progress function for this request");
                owner.ScrollToItem(0);
                Frame();
                check(!owner.IsScrollInProgress && LogicalOffset(motionLabel) == 0,
                    "An immediate request cancels a running custom tween");
                owner.AnimateScrollToItem(1, new(Material3CarouselSnap.Tween, DurationSeconds: .4f));
                Frame(reduceMotion: true);
                check(!owner.IsScrollInProgress && Math.Abs(LogicalOffset(motionLabel) - stride) < .02,
                    "A custom snap respects the host's reduced-motion setting");

                owner.ScrollToItem(0);
                Frame();
                owner.AnimateScrollToItem(1, new(Stiffness: 25, DampingRatio: 1));
                Frame();
                for (var i = 0; i < 6; i++) Frame();
                check(owner.IsScrollInProgress && LogicalOffset(motionLabel) is > 0 and < 40,
                    "A per-request spring uses its configured stiffness before settling");
            }

            var spline = EndOfDecay(new());
            var highFriction = EndOfDecay(new(FrictionMultiplier: 2));
            var exponential = EndOfDecay(new(Material3CarouselDecay.Exponential));
            var custom = EndOfDecay(new()
            {
                CreateTimeline = velocity => new(.4, elapsed => velocity * .45 * elapsed)
            });
            check(spline > highFriction && highFriction > 30 && exponential is > 400 and < 500,
                $"Spline friction and exponential decay change the physical stopping distance ({spline}/{highFriction}/{exponential})");
            check(Math.Abs(custom - 354) < 1,
                $"The C# custom decay uses its signed velocity, elapsed time and duration ({custom})");
            active = hero;

            double EndOfDecay(Material3CarouselDecayOptions decay)
            {
                var stateForDecay = new Material3CarouselState();
                using var free = Material.HorizontalUncontainedCarousel(motionLabel, stateForDecay, Items(12), 165,
                    width: 412, height: 100, itemSpacing: 5, motion: new(Decay: decay));
                active = free;
                Frame();
                ReleasePointer();
                for (var i = 0; i < 240 && stateForDecay.IsScrollInProgress; i++) Frame();
                return LogicalOffset(motionLabel);
            }

            void ReleasePointer()
            {
                var start = new UiVector2(260, 50);
                var moved = new UiVector2(230, 50);
                Frame(start, down: true, press: true);
                Frame(moved, down: true);
                Frame(moved, release: true);
            }
        }

        void CheckOnDemandCards()
        {
            const string lazyLabel = "On-demand cards";
            var source = new TrackingCarouselSource();
            var model = new Material3CarouselItems(source, 100_000);
            var stateWithCards = new Material3CarouselState();
            using (var carousel = Material.HorizontalCenteredHeroCarousel(lazyLabel, stateWithCards, model, width: 492, height: 100))
            {
                active = carousel;
                check(source.Created.Count == 0, "A source-backed carousel creates no cards before layout");
                Frame();
                check(source.Created.Count is > 0 and <= 8 && source.Live.Count == source.Created.Count && stateWithCards.ItemCount == 100_000,
                    $"A 100,000-card carousel realizes a bounded initial range ({source.Live.Count})");
                var first = source.Live[0];
                var created = source.Created.Count;
                var bound = source.BindCount;
                Frame();
                check(source.Created.Count == created && source.BindCount == bound && ReferenceEquals(first, source.Live[0]),
                    "Stationary card layout preserves owned widgets without rebinding each frame");
                source.Revision++;
                model.Refresh();
                Frame();
                check(source.Created.Count == created && ReferenceEquals(first, source.Live[0]) && first.Revision == source.Revision,
                    "Refreshing model data rebinds visible card keys in place");

                stateWithCards.ScrollToItem(90_000);
                Frame();
                check(stateWithCards.CurrentItem == 90_000 && first.IsDisposed && source.Live.Count <= 8 &&
                    source.Created.Skip(created).All(index => index is >= 89_990 and <= 90_010),
                    "An immediate long jump creates only destination cards and releases the old ones");
                created = source.Created.Count;
                stateWithCards.AnimateScrollToItem(10_000);
                Frame();
                check(stateWithCards.IsScrollInProgress && stateWithCards.CurrentItem is > 10_000 and <= 10_010,
                    "A long animated move starts near the destination before using the snap animation");
                for (var i = 0; i < 90 && stateWithCards.IsScrollInProgress; i++) Frame();
                var destinationCreates = source.Created.Skip(created).ToArray();
                check(stateWithCards.CurrentItem == 10_000 && !stateWithCards.IsScrollInProgress &&
                    destinationCreates.Length <= 20 && destinationCreates.All(index => index is >= 9_990 and <= 10_020),
                    $"The long animation settles without creating intermediate cards ({destinationCreates.Length} new cards)");

                model.ItemCount = 2;
                Frame();
                check(stateWithCards.ItemCount == 2 && stateWithCards.CurrentItem <= 1 && source.Live.Count <= 2,
                    "A shrunken model clamps selection and retires cards outside the new count");
                model.ItemCount = 0;
                Frame();
                check(stateWithCards.ItemCount == 0 && source.Live.Count == 0 && Find(lazyLabel).Node.Scroll is null,
                    "An empty model releases its realized cards and its scroll range");
            }

            model.ItemCount = 100_000;
            using (var browse = Material.HorizontalMultiBrowseCarousel(lazyLabel, stateWithCards, model, 155, width: 420, height: 100))
            {
                active = browse;
                stateWithCards.ScrollToItem(20_000);
                Frame();
                check(stateWithCards.CurrentItem == 20_000 && source.Live.Count is > 0 and <= 10,
                    "The multi-browse layout shares the bounded model-backed range");
            }
            check(source.Live.Count == 0, "Disposing the viewport releases the remaining model-backed cards");
            using (var free = Material.HorizontalUncontainedCarousel(lazyLabel, stateWithCards, model, 155, width: 415, height: 100))
            {
                active = free;
                stateWithCards.ScrollToItem(30_000);
                rtl = true;
                Frame();
                check(stateWithCards.CurrentItem == 30_000 && source.Live.Count is > 0 and <= 10,
                    "The uncontained RTL layout realizes only its distant visible range");
            }
            rtl = false;
            active = hero;
        }

        void CheckPaddingAndInitialPosition()
        {
            const string paddedLabel = "Padded carousel";
            var owner = new Material3CarouselState(2, initialItemOffsetFraction: .25f);
            double restoreOffset;
            using (var fractional = Material.HorizontalUncontainedCarousel(paddedLabel, owner, Items(9), 165, width: 412,
                height: 120, itemSpacing: 5))
            {
                active = fractional;
                Frame();
                var initialOffset = LogicalOffset(paddedLabel);
                check(owner.CurrentItem == 2 && Math.Abs(owner.CurrentItemOffsetFraction - .25) < .001 && !owner.IsScrollInProgress,
                    "A carousel starts at the requested fractional item without animating or snapping");
                owner.ScrollToItem(2);
                Frame();
                var snap = LogicalOffset(paddedLabel);
                check(Math.Abs(initialOffset - snap - snap / 8) < .01 && owner.CurrentItemOffsetFraction == 0,
                    "An explicit jump clears the initial offset, which is one quarter of the measured item stride");
                owner.DispatchRawDelta(20);
                Frame();
                restoreOffset = LogicalOffset(paddedLabel);
            }
            using (var restored = Material.HorizontalUncontainedCarousel(paddedLabel, owner, Items(9), 165, width: 412,
                height: 120, itemSpacing: 5))
            {
                active = restored;
                Frame();
                check(Math.Abs(LogicalOffset(paddedLabel) - restoreOffset) < .01 && owner.CurrentItemOffsetFraction > 0,
                    "Reattaching the same state preserves the displayed fractional position");
            }

            var padding = new Material3CarouselPadding(24, 8, 40, 16);
            foreach (var mirror in new[] { false, true })
            {
                rtl = mirror;
                var stateWithPadding = new Material3CarouselState();
                using var padded = Material.HorizontalCenteredHeroCarousel(paddedLabel, stateWithPadding, Items(9),
                    width: 460, height: 120, itemSpacing: 5, contentPadding: 2, directionalPadding: padding);
                active = padded;
                Frame();
                var bounds = Find(paddedLabel).Node.Bounds;
                var first = visible.Single(v => v.Item == 0).Clip;
                var start = mirror ? bounds.X + bounds.Width - first.X - first.Width : first.X - bounds.X;
                check(Math.Abs(start - padding.Start) < .02 && Math.Abs(first.Y - bounds.Y - padding.Top) < .02 &&
                    Math.Abs(first.Height - (bounds.Height - padding.Top - padding.Bottom)) < .02,
                    $"The first card uses logical start padding and independent top and bottom padding (RTL={mirror}, start={start})");
                stateWithPadding.ScrollToItem(8);
                Frame();
                var last = visible.Single(v => v.Item == 8).Clip;
                var end = mirror ? last.X - bounds.X : bounds.X + bounds.Width - last.X - last.Width;
                check(Math.Abs(end - padding.End) < .02,
                    $"The last card uses logical end padding (RTL={mirror}, end={end})");
            }
            rtl = false;
            using var stationary = Material.HorizontalCenteredHeroCarousel(paddedLabel, new UiState<int>(0).Binding,
                Items(1), directionalPadding: padding, width: 300, height: 120);
            active = stationary;
            Frame();
            var available = Find(paddedLabel).Node.Bounds;
            var only = visible.Single().Clip;
            check(Math.Abs(only.X - available.X - padding.Start) < .02 &&
                Math.Abs(only.Width - (available.Width - padding.Start - padding.End)) < .02,
                "A single card respects both horizontal sides without creating phantom scroll travel");
            active = hero;
        }

        void CheckFlingModes()
        {
            const string modeLabel = "Fling mode";
            var (single, singleMoving, _, stride) = Release(Material3CarouselFlingMode.SingleAdvance);
            var (multi, multiMoving, firstMultiFrame, _) = Release(Material3CarouselFlingMode.MultiBrowse);
            var (free, freeMoving, firstFreeFrame, _) = Release(Material3CarouselFlingMode.NoSnap);
            check(singleMoving && Math.Abs(single - stride) < .02,
                $"Single advance settles at the adjacent item on a fast short release ({single}/{stride})");
            check(multiMoving && Math.Abs(multi - stride * 3) < .02 && firstMultiFrame is > 56 and < 62,
                $"Multi browse decays across multiple items before settling at a snap point ({firstMultiFrame}/{multi})");
            check(freeMoving && Math.Abs(free - 569.17) < .5 && firstFreeFrame is > 56 and < 62,
                $"No snap uses the same decay but keeps its fractional endpoint ({firstFreeFrame}/{free})");

            var (slow, _, _, _) = Release(Material3CarouselFlingMode.MultiBrowse, slow: true);
            check(slow == 0, "Multi browse with a slow short release uses the adjacent snap calculation");
            var (reduced, reducedMoving, _, _) = Release(Material3CarouselFlingMode.MultiBrowse, reducedMotion: true);
            check(Math.Abs(reduced - multi) < .02 && !reducedMoving,
                "Reduced motion applies the projected multi-browse snap without running the decay");
            var (mirrored, _, _, _) = Release(Material3CarouselFlingMode.MultiBrowse, mirrored: true);
            check(Math.Abs(mirrored - multi) < .02, "RTL reverses the gesture direction and keeps the same logical snap");

            var (contained, containedMoving, _, containedSnap) = Release(Material3CarouselFlingMode.NoSnap, containedGeometry: true);
            check(containedMoving && contained > 30 && containedSnap > 0 &&
                Math.Abs(contained / containedSnap - Math.Round(contained / containedSnap)) > .02,
                $"A contained carousel can retain its masked geometry and stop between snap positions ({contained})");

            (double Offset, bool Moving, double FirstFrame, double FirstSnap) Release(Material3CarouselFlingMode mode, bool slow = false,
                bool reducedMotion = false, bool mirrored = false, bool containedGeometry = false)
            {
                var owner = new Material3CarouselState();
                using var control = containedGeometry
                    ? Material.HorizontalCenteredHeroCarousel(modeLabel, owner, Items(12), width: 412, height: 100, itemSpacing: 5, flingMode: mode)
                    : Material.HorizontalUncontainedCarousel(modeLabel, owner, Items(12), 165, width: 412, height: 100, itemSpacing: 5, flingMode: mode);
                active = control;
                rtl = mirrored;
                owner.ScrollToItem(1);
                Frame();
                var snap = LogicalOffset(modeLabel);
                owner.ScrollToItem(0);
                Frame();
                var press = new UiVector2(260, 50);
                var moved = new UiVector2(press.X + (mirrored ? 30 : -30), press.Y);
                Frame(press, down: true, press: true);
                Frame(moved, down: true);
                if (slow)
                {
                    for (var i = 0; i < 12; i++) Frame(moved, down: true);
                }
                Frame(moved, release: true, reduceMotion: reducedMotion);
                var moving = owner.IsScrollInProgress;
                Frame();
                var first = LogicalOffset(modeLabel);
                for (var i = 0; i < 120 && owner.IsScrollInProgress; i++) Frame();
                var offset = LogicalOffset(modeLabel);
                rtl = false;
                active = hero;
                return (offset, moving, first, snap);
            }
        }

        void CheckStatefulCarousels()
        {
            const string ownedLabel = "Owned carousel";
            var owned = new Material3CarouselState(1);
            var reports = new List<(int Item, bool Scrolling)>();
            owned.Changed += () => reports.Add((owned.CurrentItem, owned.IsScrollInProgress));
            using (var gallery = Material.HorizontalCenteredHeroCarousel(ownedLabel, owned, Items(9), width: 492, height: 120))
            {
                active = gallery;
                Frame();
                check(owned.ItemCount == 9 && owned.CurrentItem == 1 && !owned.IsScrollInProgress,
                    "The owned carousel starts on its configured item and reports its item count");
                owned.ScrollToItem(4);
                Frame();
                check(owned.CurrentItem == 4 && !owned.IsScrollInProgress && visible.Any(item => item.Item == 4),
                    "ScrollToItem shows the destination on the next rendered frame without animating");
                owned.AnimateScrollToItem(2);
                Frame();
                check(owned.CurrentItem == 4 && owned.IsScrollInProgress,
                    "An animated request reports the current visual item rather than the destination immediately");
                for (var frame = 0; frame < 90 && owned.IsScrollInProgress; frame++)
                    Frame();
                check(owned.CurrentItem == 2 && !owned.IsScrollInProgress && reports.Contains((3, true)),
                    "The nearest item updates during animation and scrolling clears when the target settles");

                owned.AnimateScrollToItem(6);
                Frame();
                owned.ScrollToItem(0);
                Frame();
                check(owned.CurrentItem == 0 && !owned.IsScrollInProgress,
                    "An immediate request cancels the in-progress animation");
                owned.ScrollToItem(1);
                owned.AnimateScrollToItem(3);
                Frame(reduceMotion: true);
                check(owned.CurrentItem == 3 && !owned.IsScrollInProgress,
                    "The newest request wins and reduced motion applies its destination in one frame");

                var bounds = Find(ownedLabel).Node.Bounds;
                var origin = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                Frame(origin, down: true, press: true);
                Frame(origin with { X = origin.X - 300 }, down: true);
                check(owned.CurrentItem > 3 && owned.IsScrollInProgress,
                    "State reports the nearest focal item during a pointer drag before release");
                Frame(origin with { X = origin.X - 300 }, release: true, reduceMotion: true);
            }

            owned.ScrollToItem(int.MaxValue);
            using (var browse = Material.HorizontalMultiBrowseCarousel(ownedLabel, owned, Items(5), 154,
                width: 340, height: 120, userScrollEnabled: false))
            {
                active = browse;
                Frame();
                check(owned.ItemCount == 5 && owned.CurrentItem == 4 && !owned.IsScrollInProgress,
                    "After reattaching to a shorter viewport a pending move clamps even with user input disabled");
            }

            using var freeScroll = Material.HorizontalUncontainedCarousel(ownedLabel, owned, Items(7), 170, width: 300, height: 120);
            active = freeScroll;
            owned.ScrollToItem(-1);
            rtl = true;
            check(owned.DispatchRawDelta(40) == 0, "A raw delta before the first measurement consumes nothing");
            Frame();
            check(owned.ItemCount == 7 && owned.CurrentItem == 0 && !owned.IsScrollInProgress,
                "An uncontained RTL carousel clamps a programmatic move to the first logical item");
            var firstRaw = owned.DispatchRawDelta(40);
            var secondRaw = owned.DispatchRawDelta(65);
            Frame();
            check(Math.Abs(firstRaw - 40) < .01 && Math.Abs(secondRaw - 65) < .01 &&
                Math.Abs(LogicalOffset(ownedLabel) - 105) < .01 && !owned.IsScrollInProgress,
                "Raw pixel deltas accumulate before a frame and do not snap in RTL");
            owned.DispatchRawDelta(40);
            owned.ScrollToItem(2);
            Frame();
            check(LogicalOffset(ownedLabel) == 340,
                "A newer item request replaces a queued raw position");
            owned.DispatchRawDelta(55);
            owned.ScrollToItem(3);
            owned.DispatchRawDelta(-20);
            Frame();
            check(Math.Abs(LogicalOffset(ownedLabel) - 320) < .01,
                "A newer raw delta starts from the displayed position and replaces the queued item request");
            check(Math.Abs(owned.DispatchRawDelta(-1000) + 320) < .01 && owned.DispatchRawDelta(-5) == 0,
                "Raw scrolling returns only the distance consumed at the edge");
            Frame();
            check(LogicalOffset(ownedLabel) == 0 && owned.CurrentItem == 0,
                "The clamped raw offset remains visible and reports the correct nearest item");
            rtl = false;
            active = hero;
        }

        Frame();
        var group = Find(label);
        var area = group.Node.Bounds;
        var middle = new UiVector2(area.X + area.Width / 2, area.Y + area.Height / 2);
        check(visible.Count == 3 && visible[1].Item == 2 && visible[0].Clip.Width is >= 40 and <= 56 &&
            visible[2].Clip.Width == visible[0].Clip.Width && visible[1].Clip.Width > 300 &&
            MathF.Abs(visible[1].Clip.X + visible[1].Clip.Width / 2 - middle.X) < .01f,
            "Centered hero draws one focal item surrounded by symmetric previews in the official 40–56 range");
        var original = visible[1].Clip;
        Frame(middle, down: true, press: true);
        Frame(middle with { X = middle.X - 90 }, down: true);
        check(state.Value == 2 && visible.Any(item => item.Item == 2 && item.Clip != original),
            "Dragging updates the keylines while the selected binding remains stable before release");
        var interior = visible.Select(item => item.Clip)
            .Where(clip => clip.X > area.X + 6 && clip.X + clip.Width < area.X + area.Width - 6).ToArray();
        check(interior.Length >= 2 && interior.Zip(interior.Skip(1))
                .All(pair => MathF.Abs(pair.Second.X - pair.First.X - pair.First.Width - 8) < .01f),
            "Interpolated masks keep the authored gap between interior cards");
        Frame(middle with { X = middle.X - 420 }, down: true);
        Frame(middle with { X = middle.X - 420 }, release: true);
        check(state.Value == 4, "A contained fling snaps to the next bound from its release position after a long drag");
        Frame(middle, verticalWheel: -2);
        check(state.Value == 4, "A plain vertical wheel does not change a horizontal carousel");
        Frame(middle, horizontalWheel: 1);
        check(state.Value == 5, "Horizontal wheel advances the controlled selection");
        Frame(keys: [new(UiKey.LeftArrow, true, KeyModifiers.None)]);
        check(state.Value == 4, "A focused carousel accepts keyboard direction after pointer release");
        Frame(keys: [new(UiKey.Home, true, KeyModifiers.None)]);
        check(state.Value == 0, "Home moves to the first item");
        Frame();
        check(visible.Count == 3 && visible[0].Item == 0 && visible[0].Clip.Width > 300,
            "The first carousel keyline shifts the focal item to the beginning without a blank preview");
        check(MathF.Abs(visible[0].Clip.X - area.X - 6) < .01f &&
            MathF.Abs(visible[0].Clip.Width - (original.Width - 2)) < .01f &&
            visible[^1].Clip.X + visible[^1].Clip.Width > area.X + area.Width - 1,
            "Start padding shifts and shrinks the three masks at the edge without reducing the interior layout width");
        group = Find(label);
        check(group.Node.Scroll is { HorizontallyScrollable: true } &&
            tree.RequestScroll(group.Node.Id, group.RuntimeId, UiAccessibilityScrollCommand.ByPercent(100, -1), wait: false)
                == UiAccessibilityResult.Success,
            "A named carousel exposes its horizontal scroll range to accessibility clients");
        Frame();
        check(state.Value == 6 && visible.Count == 3 && visible[^1].Item == 6 && visible[^1].Clip.Width > 300,
            "A scroll action reaches the last slide and shifts the focal keyline to the end");
        check(MathF.Abs(visible[^1].Clip.X + visible[^1].Clip.Width - area.X - area.Width + 6) < .01f,
            "End padding is reserved only beyond the last focal card");

        rtl = true;
        state.Value = 0;
        Frame();
        check(MathF.Abs(visible[0].Clip.X + visible[0].Clip.Width - area.X - area.Width + 6) < .01f,
            "Start padding follows the reading direction");
        state.Value = 2;
        Frame();
        check(visible[0].Clip.X > visible[2].Clip.X, "Right-to-left mirrors the order of visible carousel pages");
        Frame(middle, down: true, press: true);
        Frame(middle, release: true);
        Frame(keys: [new(UiKey.LeftArrow, true, KeyModifiers.None)]);
        check(state.Value == 3, "Left arrow advances a right-to-left carousel");
        rtl = false;

        state.Value = 0;
        using var multi = Material.HorizontalMultiBrowseCarousel(label, state.Binding, Items(), 155, width: 520,
            height: 88, itemSpacing: 8, reducedMotion: true);
        active = multi;
        Frame();
        check(visible.Count == 4 && visible.Take(3).All(item => item.Clip.Width == 152) && visible[3].Clip.Width == 40,
            "Multi-browse chooses the AndroidX fit of three 152-pixel focal cards and one 40-pixel preview");
        using var withMedium = Material.HorizontalMultiBrowseCarousel(label, state.Binding, Items(), 186, width: 573,
            height: 88, itemSpacing: 8, reducedMotion: true);
        active = withMedium;
        Frame();
        check(visible.Count == 4 && visible.Take(2).All(item => item.Clip.Width == 186) &&
            visible[2].Clip.Width == 121 && visible[3].Clip.Width == 56,
            "573 pixels yield the preferred AndroidX fit with a medium and a small keyline");

        void Gesture(UiWidget widget, int selected, float total, float lastStep, int dwellFrames = 0)
        {
            active = widget;
            state.Value = selected;
            Frame();
            var bounds = Find(label).Node.Bounds;
            var start = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            float direction = rtl ? 1 : -1;
            Frame(start, down: true, press: true);
            Frame(start with { X = start.X + direction * (total - lastStep) }, down: true);
            var finish = start with { X = start.X + direction * total };
            Frame(finish, down: true);
            for (var i = 0; i < dwellFrames; i++) Frame(finish, down: true);
            Frame(finish, release: true);
        }

        Gesture(hero, 2, 160, 6);
        check(state.Value == 2, "A below-threshold release returns to the previous bound before half the focal width");
        Gesture(hero, 2, 160, 8);
        check(state.Value == 3, "A release above the 400-unit velocity threshold advances from the same displacement");
        Gesture(hero, 2, 160, -8);
        check(state.Value == 2, "Reversed release velocity chooses the lower bound even after a forward drag");
        Gesture(hero, 2, 160, 8, dwellFrames: 10);
        check(state.Value == 2, "A paused drag does not treat an old fast pointer sample as release velocity");
        using var spaced = Material.HorizontalCenteredHeroCarousel(label, state.Binding, Items(), width: 492,
            height: 120, itemSpacing: 48, reducedMotion: true);
        Gesture(spaced, 2, 166, 6);
        check(state.Value == 3, "A slow release past half the focal width advances even before half the width plus spacing");
        Gesture(withMedium, 1, 72, 6);
        check(state.Value == 1, "Multi-browse keeps the previous focal slot on a slow release before half its width");
        Gesture(withMedium, 1, 72, 8);
        check(state.Value == 2, "Multi-browse advances one bound on a fast release from the same point");
        rtl = true;
        Gesture(hero, 2, 160, 8);
        check(state.Value == 3, "Fast release follows logical forward movement in a mirrored carousel");
        rtl = false;

        state.Value = 0;
        using var free = Material.HorizontalUncontainedCarousel(label, state.Binding, Items(), 165, width: 412,
            height: 100, itemSpacing: 5, contentPadding: 10, reducedMotion: true);
        active = free;
        Frame();
        var freeBounds = Find(label).Node.Bounds;
        check(visible.Count == 3 && MathF.Abs(visible[0].Clip.Width - (170 - 10f / 3)) < .01f &&
            MathF.Abs(visible[1].Clip.Width - visible[0].Clip.Width) < .01f &&
            MathF.Abs(visible[0].Clip.X - freeBounds.X - 10) < .01f &&
            visible[2].Clip.X + visible[2].Clip.Width == freeBounds.X + freeBounds.Width,
            "Uncontained start padding is shared across masks while the next card can reach the viewport edge");
        var pressPoint = new UiVector2(330, 50);
        Frame(pressPoint, down: true, press: true);
        Frame(pressPoint with { X = 20 }, down: true);
        Frame(pressPoint with { X = 20 }, release: true);
        check(state.Value > 1 && context.State.NextScheduledFrameTimeSeconds is null,
            "A long uncontained drag can move beyond one page with inertia disabled by reduced motion");

        state.Value = 0;
        using var inertial = Material.HorizontalUncontainedCarousel(label, state.Binding, Items(12), 165, width: 412,
            height: 100, itemSpacing: 5, contentPadding: 10);
        active = inertial;
        Frame();
        double Offset() => Find(label).Node.Scroll!.Value.HorizontalOffset;
        void ReleaseAt(float distance)
        {
            Frame(pressPoint, down: true, press: true);
            var moved = pressPoint with { X = pressPoint.X - distance };
            Frame(moved, down: true);
            Frame(moved, release: true);
        }
        ReleaseAt(30);
        check(Math.Abs(Offset() - 30) < .01 && context.State.NextScheduledFrameTimeSeconds.HasValue,
            "Fling releases at the exact pointer displacement before scheduling decay");
        Frame();
        check(Offset() is > 56 and < 62, $"The first spline step advances by the released velocity at 60 Hz: {Offset()}");
        for (var i = 0; i < 70; i++) Frame();
        check(Math.Abs(Offset() - 569.17) < .5 && state.Value == 3 && context.State.NextScheduledFrameTimeSeconds is null,
            $"The AndroidX decay endpoint is fractional and ends without scheduling extra frames: {Offset()}");
        ReleaseAt(30);
        Frame();
        Frame(pressPoint, down: true, press: true);
        var stopped = Offset();
        Frame(pressPoint, release: true);
        for (var i = 0; i < 12; i++) Frame();
        check(Math.Abs(stopped - Offset()) < .01 && context.State.NextScheduledFrameTimeSeconds is null,
            "A new press interrupts the fling at its displayed fractional position");

        state.Value = 0;
        Frame(reduceMotion: true);
        ReleaseAt(310);
        for (var i = 0; i < 20; i++) Frame();
        check(Find(label).Node.Scroll is { HorizontalScrollPercent: >= 99.99 } &&
            context.State.NextScheduledFrameTimeSeconds is null,
            "A fast fling stops scheduling frames as soon as it reaches the viewport limit");

        state.Value = 1;
        using var fits = Material.HorizontalUncontainedCarousel(label, state.Binding, Items(2), 165, width: 412,
            height: 100, itemSpacing: 5, reducedMotion: true);
        active = fits;
        Frame();
        Frame(pressPoint, horizontalWheel: 1);
        check(state.Value == 1 && Find(label).Node.Scroll is null && visible.Count == 2,
            "An uncontained carousel whose items all fit has no phantom scroll range or binding rewrite");

        state.Value = 0;
        var clicked = 0;
        using var locked = Material.HorizontalCenteredHeroCarousel(label, state.Binding,
            [Material.Button("Slide action", () => clicked++), .. Items(3)], width: 416, reducedMotion: true,
            userScrollEnabled: false);
        active = locked;
        Frame();
        var action = Find("Slide action").Node.Bounds;
        var button = new UiVector2(action.X + action.Width / 2, action.Y + action.Height / 2);
        Frame(button, down: true, press: true);
        Frame(button, release: true);
        check(clicked == 1 && Find(label).Node.Scroll is null,
            "Disabling carousel scroll keeps child actions usable and removes the accessibility scroll action");
        state.Value = 2;
        Frame();
        check(visible.Any(item => item.Item == 1 && item.Clip.Width > 250),
            "An external binding can still move a carousel whose user scrolling is disabled");

        state.Value = 30;
        using var animated = Material.HorizontalCenteredHeroCarousel(label, state.Binding, Items(64), width: 492,
            height: 120, itemSpacing: 8, contentPadding: 6);
        active = animated;
        Frame();
        var settled = visible.Single(item => item.Item == 30).Clip;
        check(visible.Count == 3 && context.State.NextScheduledFrameTimeSeconds is null,
            "The settled strategy visits only the visible slots even with a large item list");
        Frame(middle, horizontalWheel: 1);
        Frame();
        var advancing = visible.Single(item => item.Item == 30).Clip;
        check(state.Value == 31 && advancing.Width > settled.Width * .92f && advancing.Width < settled.Width
            && context.State.NextScheduledFrameTimeSeconds.HasValue,
            "The first step follows Material's damped spring instead of fast-out cubic motion");
        for (var i = 0; i < 100; i++) Frame();
        check(visible.Single(item => item.Item == 31).Clip == settled && context.State.NextScheduledFrameTimeSeconds is null,
            "The focal card settles at the exact keyline and releases the frame deadline");
        state.Value = 32;
        Frame(reduceMotion: true);
        check(visible.Single(item => item.Item == 32).Clip == settled && context.State.NextScheduledFrameTimeSeconds is null,
            "Carousel transitions use the host's reduced motion setting");

        state.Value = 0;
        using var compact = Material.HorizontalCenteredHeroCarousel(label, state.Binding,
            [Material.Card("Compact card", Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Text("First line"), Material.Text("Below the mask"), Material.Button("Clipped action", () => clicked++))),
             .. Items(2)], width: 340, height: 76, contentPadding: 8, userScrollEnabled: false);
        active = compact;
        Frame();
        var hiddenAction = Find("Clipped action").Node;
        check(hiddenAction.Offscreen && Find(label).Node.Bounds.Height == 76,
            "A compact carousel clips oversized card content without changing the viewport or exposing offscreen actions");

        var baseline = clicked;
        var triangle = Material3SurfacePolygon.FromVertices([new(0, 0), new(1, .5f), new(0, 1)]);
        var maskedAction = Fluent.Button("Masked action", () => clicked++);
        maskedAction.Size = new(200, 120);
        using var shaped = Material.HorizontalCenteredHeroCarousel(label, state.Binding,
            [Material.CarouselItem(maskedAction, border: new(2), polygon: triangle)], width: 200, height: 120);
        active = shaped;
        rtl = false;
        Frame();
        var slot = Find(label).Node.Bounds;
        var left = new UiVector2(slot.X + slot.Width * .2f, slot.Y + slot.Height * .2f);
        var right = new UiVector2(slot.X + slot.Width * .8f, left.Y);
        void Click(UiVector2 point)
        {
            Frame(point, down: true, press: true);
            Frame(point, release: true);
        }
        Click(right);
        check(clicked == baseline, "An item rejects hits inside its visible rectangle but outside the authored outline");
        Click(left);
        check(clicked == baseline + 1, "A shaped item accepts clicks on the exposed child content");
        rtl = true;
        Frame();
        Click(left);
        check(clicked == baseline + 1, "The custom mask mirrors its pointer region in right-to-left layouts");
        Click(right);
        check(clicked == baseline + 2, "The mirrored mask accepts clicks on its newly exposed side");

        rtl = false;
        UiVector2 positioned = default;
        UiWidget Sample(bool horizontal, bool observe = false, UiScrollAxis? axis = null)
            => Dux.SizedBox(Material.CarouselParallaxScrollEffect(new MeasuredProbe(horizontal ? new(120, 60) : new(60, 120), ui =>
            {
                if (observe) positioned = ui.GetCursorScreenPos();
            }), axis: axis, cornerRadius: 0), width: horizontal ? 120 : 60, height: horizontal ? 60 : 120);
        using var row = Dux.ScrollView(Dux.Row(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            Sample(true, true), Sample(true), Sample(true)), new(UiScrollAxis.Horizontal, Width: 180, Height: 82));
        active = row;
        Frame();
        var rowStart = positioned;
        row.Offset = new(30, 0);
        Frame();
        check(MathF.Abs(positioned.X - (rowStart.X - 15)) < .01f && positioned.Y == rowStart.Y,
            "Horizontal parallax moves the exiting content half the distance of a wide item");
        row.Offset = new(0, 0);
        Frame();
        check(positioned == rowStart, "Returning to the viewport resets parallax without retaining an old transform");

        using var column = Dux.ScrollView(Dux.Column(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            Sample(false, true), Sample(false), Sample(false)), new(Width: 82, Height: 180));
        active = column;
        Frame();
        var columnStart = positioned;
        column.Offset = new(0, 30);
        Frame();
        check(positioned.X == columnStart.X && MathF.Abs(positioned.Y - (columnStart.Y - 15)) < .01f,
            "Vertical parallax observes the scrolling viewport instead of the screen or parent clip");

        using var virtualList = Dux.VirtualList(new ListSource(index => Sample(false, index == 0)), 5,
            new UiVirtualListOptions(ItemExtent: 120, Width: 60, Height: 180));
        active = virtualList;
        Frame();
        var listStart = positioned;
        virtualList.Offset = 30;
        Frame();
        check(MathF.Abs(positioned.Y - (listStart.Y - 15)) < .01f,
            $"A virtual list shares the same viewport geometry with a realized parallax item ({listStart.Y} → {positioned.Y})");

        using var virtualGrid = Dux.VirtualGrid(new GridSource((r, c) => Sample(false, r == 0 && c == 0, UiScrollAxis.Vertical)),
            5, 5, new UiVirtualGridOptions(RowHeight: 120, ColumnWidth: 60, Width: 126, Height: 180));
        active = virtualGrid;
        Frame();
        var gridStart = positioned;
        virtualGrid.Offset = new(0, 30);
        Frame();
        check(MathF.Abs(positioned.Y - (gridStart.Y - 15)) < .01f,
            $"A two-axis virtual grid applies parallax on the axis chosen by the item ({gridStart.Y} → {positioned.Y})");

        var tapped = 0;
        var selectedTouch = new UiState<int>(1);
        var touchButton = Fluent.Button("Touch target", () => tapped++);
        touchButton.Size = new(170, 44);
        var touchCarousel = Material.HorizontalCenteredHeroCarousel("Touch carousel", selectedTouch.Binding,
            [new Probe(_ => { }), touchButton, new Probe(_ => { })], width: 460, height: 120, reducedMotion: true);
        var scroll = Dux.ScrollView(Dux.Column(new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
            touchCarousel, Dux.SizedBox(Dux.Column(new UiFlexOptions()), height: 220)));
        using var touchPanel = Material.PullToRefreshBox(scroll, new UiState<bool>(false).Binding,
            () => { }, "Touch scroll parent", height: 190, width: 492, enabled: false, reducedMotion: true);
        active = touchPanel;
        Frame();
        var target = Find("Touch target").Node.Bounds;
        var touchCenter = new UiVector2(target.X + target.Width / 2, target.Y + target.Height / 2);
        void TouchGesture(UiVector2 delta)
        {
            Frame(touchCenter, down: true, press: true, touch: true);
            Frame(new(touchCenter.X + delta.X, touchCenter.Y + delta.Y), down: true, touch: true);
            Frame(new(touchCenter.X + delta.X, touchCenter.Y + delta.Y), release: true, touch: true);
            Frame();
        }
        TouchGesture(new(2, 1));
        check(tapped == 1 && selectedTouch.Value == 1, "A small touch move on a carousel button preserves its tap");
        TouchGesture(new(0, -48));
        check(tapped == 1 && selectedTouch.Value == 1 && scroll.Offset.Y >= 47,
            "A vertical touch from a carousel button reaches the enclosing vertical drag viewport");
        scroll.Offset = default;
        Frame();
        TouchGesture(new(-110, -12));
        check(tapped == 1 && selectedTouch.Value == 2 && scroll.Offset.Y == 0,
            "A horizontal touch from a carousel button pages without activating it or panning its parent");

        var bareTaps = 0;
        var bareSelection = new UiState<int>(1);
        var bareButton = Fluent.Button("Standalone touch target", () => bareTaps++);
        bareButton.Size = new(170, 44);
        var bareCarousel = Material.HorizontalCenteredHeroCarousel("Standalone touch carousel", bareSelection.Binding,
            [new Probe(_ => { }), bareButton, new Probe(_ => { })], width: 460, height: 120, reducedMotion: true);
        var verticalLayout = new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min);
        var innerVertical = Dux.ScrollView(Dux.Column(verticalLayout, bareCarousel, Tail(450, 40)), new(Height: 132));
        using var outerVertical = Dux.ScrollView(Dux.Column(verticalLayout, innerVertical, Tail(450, 220)),
            new(Width: 510, Height: 190));
        active = outerVertical;
        Frame();
        target = Find("Standalone touch target").Node.Bounds;
        touchCenter = new(target.X + target.Width / 2, target.Y + target.Height / 2);
        TouchGesture(new(2, 1));
        check(bareTaps == 1 && bareSelection.Value == 1, "A plain nested ScrollView preserves a tap on the carousel button");

        var upward = new UiVector2(touchCenter.X - 12, touchCenter.Y - 54);
        Press(touchCenter);
        Move(upward);
        Frame(upward, release: true, touch: true, reduceMotion: true);
        check(bareTaps == 1 && bareSelection.Value == 1 && innerVertical.Offset.Y == 40 && outerVertical.Offset.Y == 14,
            $"A vertical diagonal drag scrolls the nearest plain ScrollView and passes its remainder outward ({innerVertical.Offset.Y}, {outerVertical.Offset.Y})");

        outerVertical.Offset = innerVertical.Offset = default;
        Frame();
        var shortSwipe = touchCenter with { Y = touchCenter.Y - 14 };
        Press(touchCenter);
        Move(shortSwipe);
        Release(shortSwipe);
        for (var i = 0; i < 45; i++) Frame();
        check(innerVertical.Offset.Y == 40 && outerVertical.Offset.Y > 0 && bareSelection.Value == 1,
            $"A released vertical swipe coasts through both plain ScrollViews ({innerVertical.Offset.Y}, {outerVertical.Offset.Y})");

        outerVertical.Offset = innerVertical.Offset = default;
        Frame();
        void MouseDrag()
        {
            Frame(touchCenter, down: true, press: true);
            Frame(upward, down: true);
            Frame(upward, release: true, reduceMotion: true);
        }
        MouseDrag();
        check(innerVertical.Offset.Y == 0 && outerVertical.Offset.Y == 0,
            "Plain ScrollView keeps mouse content dragging opt-in");
        var tapsBeforeOptIn = bareTaps;
        outerVertical.Options = outerVertical.Options with { AllowMouseContentDrag = true };
        MouseDrag();
        check(bareTaps == tapsBeforeOptIn && bareSelection.Value == 1 && innerVertical.Offset.Y == 40 && outerVertical.Offset.Y == 14,
            "Opting in to mouse content drags uses the same vertical route and suppresses the pending click");

        outerVertical.Offset = innerVertical.Offset = default;
        Frame();
        TouchGesture(new(-110, -12));
        check(bareTaps == tapsBeforeOptIn && bareSelection.Value == 2 && innerVertical.Offset.Y == 0 && outerVertical.Offset.Y == 0,
            "A horizontal diagonal drag pages without moving either plain ScrollView or clicking the card");

        var nestedSelection = new UiState<int>(1);
        var nested = Material.HorizontalUncontainedCarousel("Nested carousel", nestedSelection.Binding, Items(2),
            240, width: 300, height: 110);
        var horizontalLayout = new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min) { MirrorInRightToLeft = true };
        static UiWidget Tail(float width, float height) => Dux.SizedBox(Dux.Column(new UiFlexOptions()), width: width, height: height);
        var innerScroll = Dux.ScrollView(Dux.Row(horizontalLayout, nested, Tail(120, 110)),
            new(UiScrollAxis.Horizontal, Width: 320, Height: 130));
        using var outerScroll = Dux.ScrollView(Dux.Row(horizontalLayout, innerScroll, Tail(160, 130)),
            new(UiScrollAxis.Horizontal, Width: 350, Height: 150));
        active = outerScroll;
        Frame();
        var nestedBounds = Find("Nested carousel").Node.Bounds;
        var nestedPressPoint = new UiVector2(nestedBounds.X + nestedBounds.Width / 2, nestedBounds.Y + nestedBounds.Height / 2);
        float PageOffset() => (float)Find("Nested carousel").Node.Scroll!.Value.HorizontalOffset;
        void Press(UiVector2 point) => Frame(point, down: true, press: true, touch: true);
        void Move(UiVector2 point) => Frame(point, down: true, touch: true);
        void Release(UiVector2 point) => Frame(point, release: true, touch: true);
        var atEnd = PageOffset();
        var beyondEnd = nestedPressPoint with { X = nestedPressPoint.X - 125 };
        Press(nestedPressPoint);
        Move(beyondEnd);
        check(MathF.Abs(PageOffset() - atEnd) < .01f && innerScroll.Offset.X == 100 && outerScroll.Offset.X == 25,
            "A carousel at its end offers only the remaining drag, nearest horizontal ancestor first");
        Release(beyondEnd);
        for (var i = 0; i < 12; i++) Frame();
        check(innerScroll.Offset.X == 100 && outerScroll.Offset.X == 25 && MathF.Abs(PageOffset() - atEnd) < .01f,
            "Releasing a drag consumed entirely by ancestors leaves both offsets still");

        outerScroll.Offset = innerScroll.Offset = default;
        Frame();
        Press(nestedPressPoint);
        Move(beyondEnd);
        var reverse = beyondEnd with { X = beyondEnd.X + 15 };
        Move(reverse);
        check(MathF.Abs(PageOffset() - (atEnd - 15)) < .01f && innerScroll.Offset.X == 100 && outerScroll.Offset.X == 25,
            "Reversing a chained drag moves the carousel immediately without jumping its ancestors");
        Release(reverse);
        for (var i = 0; i < 100; i++) Frame();

        outerScroll.Offset = innerScroll.Offset = default;
        nestedSelection.Value = 1;
        rtl = true;
        Frame(reduceMotion: true);
        var rtlAtEnd = PageOffset();
        nestedBounds = Find("Nested carousel").Node.Bounds;
        nestedPressPoint = new(nestedBounds.X + nestedBounds.Width / 2, nestedBounds.Y + nestedBounds.Height / 2);
        var rtlBeyondEnd = nestedPressPoint with { X = nestedPressPoint.X + 125 };
        Press(nestedPressPoint);
        Move(rtlBeyondEnd);
        check(MathF.Abs(rtlAtEnd) < .01f && MathF.Abs(PageOffset() - rtlAtEnd) < .01f && MathF.Abs(innerScroll.Offset.X - 100) < .01f &&
            MathF.Abs(outerScroll.Offset.X - 25) < .01f,
            $"Right-to-left edge drag advances the logical offsets ({PageOffset():0.###}, {innerScroll.Offset.X:0.###}, {outerScroll.Offset.X:0.###})");
        Release(rtlBeyondEnd);

        outerScroll.Offset = innerScroll.Offset = default;
        nestedSelection.Value = 0;
        rtl = false;
        Frame(reduceMotion: true);
        nestedBounds = Find("Nested carousel").Node.Bounds;
        nestedPressPoint = new(nestedBounds.X + nestedBounds.Width / 2, nestedBounds.Y + nestedBounds.Height / 2);
        var throughEnd = nestedPressPoint with { X = nestedPressPoint.X - 205 };
        Press(nestedPressPoint);
        Move(throughEnd);
        check(MathF.Abs(PageOffset() - atEnd) < .01f && innerScroll.Offset.X == 25 && outerScroll.Offset.X == 0,
            "A drag that crosses the carousel end consumes its own 180 pixels before offering the remaining 25");
        Release(throughEnd);

        const float swipe = 23;
        var expectedOuterOffset = swipe + new UiSplineFling(swipe * 60).Distance - atEnd - 100;

        void StartFling(bool rightToLeft = false, bool reduceMotion = false)
        {
            outerScroll.Offset = innerScroll.Offset = default;
            nestedSelection.Value = 0;
            rtl = rightToLeft;
            Frame(reduceMotion: true);
            var card = Find("Nested carousel").Node.Bounds;
            var start = new UiVector2(card.X + card.Width / 2, card.Y + card.Height / 2);
            var afterSwipe = start with { X = start.X + (rightToLeft ? swipe : -swipe) };
            Press(start);
            Move(afterSwipe);
            Frame(afterSwipe, release: true, touch: true, reduceMotion: reduceMotion);
        }

        StartFling();
        var approachedEdge = PageOffset() < atEnd && innerScroll.Offset.X == 0 && outerScroll.Offset.X == 0;
        for (var i = 0; i < 60; i++)
        {
            Frame();
            approachedEdge &= (innerScroll.Offset.X == 0 || MathF.Abs(PageOffset() - atEnd) < .01f) &&
                (outerScroll.Offset.X == 0 || innerScroll.Offset.X == 100);
        }
        check(approachedEdge && innerScroll.Offset.X == 100 && Math.Abs(outerScroll.Offset.X - expectedOuterOffset) < .05,
            $"A fling spends its original spline distance across the carousel and both ancestors ({outerScroll.Offset.X:0.###}/{expectedOuterOffset:0.###})");

        StartFling(rightToLeft: true);
        for (var i = 0; i < 60; i++) Frame();
        check(MathF.Abs(PageOffset()) < .01f && innerScroll.Offset.X == 100 && Math.Abs(outerScroll.Offset.X - expectedOuterOffset) < .05,
            "A right-to-left fling preserves the same travel in logical scroll offsets");

        StartFling(reduceMotion: true);
        for (var i = 0; i < 60; i++) Frame(reduceMotion: true);
        check(innerScroll.Offset.X == 0 && outerScroll.Offset.X == 0 && MathF.Abs(PageOffset() - swipe) < .01f,
            "Reduced motion stops the carousel at the released position with no parent fling");

        StartFling();
        for (var i = 0; i < 45 && innerScroll.Offset.X == 0; i++) Frame();
        var scroller = Find("Scroll view").Node.Bounds;
        var stop = new UiVector2(scroller.X + scroller.Width - 6, scroller.Y + 12);
        var movedBeforeStop = innerScroll.Offset.X;
        Press(stop);
        Release(stop);
        for (var i = 0; i < 60; i++) Frame();
        check(movedBeforeStop is > 0 and < 100 && innerScroll.Offset.X == movedBeforeStop && outerScroll.Offset.X == 0,
            $"Pressing the enclosing viewport stops an inherited fling ({movedBeforeStop:0.###} → {innerScroll.Offset.X:0.###}, outer {outerScroll.Offset.X:0.###})");

        const float virtualItemWidth = 300;
        const int distantItem = 250_000_000;
        const double distantOffset = distantItem * (double)virtualItemWidth;
        const float virtualSwipe = 30;
        var virtualTravel = virtualSwipe + new UiSplineFling(virtualSwipe * 60).Distance - atEnd;
        const string virtualCarouselLabel = "Virtual item carousel";
        UiWidget VirtualCarousel(UiState<int> selection) => Material.HorizontalUncontainedCarousel(virtualCarouselLabel,
            selection.Binding, Items(2), 240, width: virtualItemWidth, height: 110);

        UiVector2 DragVirtualCarousel(float delta)
        {
            var bounds = Find(virtualCarouselLabel).Node.Bounds;
            var start = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            var end = start with { X = start.X + delta };
            Press(start);
            Move(end);
            return end;
        }

        var listSelection = new UiState<int>(1);
        UiWidget? listCarousel = null;
        var created = 0;
        using var hugeList = Dux.VirtualList(new ListSource(index =>
        {
            created++;
            return index == distantItem ? listCarousel = VirtualCarousel(listSelection) : Tail(virtualItemWidth, 110);
        }), 1_000_000_000, new UiVirtualListOptions(ItemExtent: virtualItemWidth, Width: 320, Height: 134, Overscan: 0)
        {
            Axis = UiScrollAxis.Horizontal
        });
        hugeList.Offset = distantOffset;
        active = hugeList;
        rtl = false;
        Frame();
        var listDrag = DragVirtualCarousel(-23.25f);
        check(hugeList.Offset == distantOffset + 23.25,
            $"Dragging inside an item retains fractional scroll at a 75-billion-pixel virtual offset ({hugeList.Offset:R})");
        Release(listDrag);

        listSelection.Value = 0;
        hugeList.Offset = distantOffset;
        Frame(reduceMotion: true);
        Release(DragVirtualCarousel(-virtualSwipe));
        for (var i = 0; i < 60; i++) Frame();
        check(listCarousel is { IsDisposed: true } && hugeList.RealizedCount <= 2 && created <= 5 &&
            Math.Abs(hugeList.Offset - (distantOffset + virtualTravel)) < .05,
            $"The virtual list continues the fling after recycling its carousel ({hugeList.Offset - distantOffset:0.###}/{virtualTravel:0.###}, created {created})");

        var gridSelection = new UiState<int>(1);
        var nestedGrid = Dux.VirtualGrid(new GridSource((rowIndex, columnIndex) => rowIndex == 0 && columnIndex == 0
            ? VirtualCarousel(gridSelection) : Tail(virtualItemWidth, 110)),
            3, 2, new UiVirtualGridOptions(RowHeight: 118, ColumnWidth: virtualItemWidth, Width: 320, Height: 150, Overscan: 0));
        using var gridParent = Dux.ScrollView(Dux.Row(horizontalLayout, nestedGrid, Tail(240, 150)),
            new(UiScrollAxis.Horizontal, Width: 370, Height: 174));
        active = gridParent;
        rtl = true;
        nestedGrid.Offset = new(0, 25);
        Frame();
        Release(DragVirtualCarousel(20.25f));
        check(nestedGrid.Offset == new UiVirtualGridOffset(20.25, 25) && gridParent.Offset.X == 0,
            $"RTL drag enters the grid's logical horizontal axis and preserves the vertical offset ({nestedGrid.Offset})");

        gridSelection.Value = 0;
        nestedGrid.Offset = new(0, 25);
        Frame(reduceMotion: true);
        var gridScroll = Find("Virtual grid").Node.Scroll!.Value;
        var gridLimit = gridScroll.HorizontalContentWidth - gridScroll.Viewport.X;
        Release(DragVirtualCarousel(virtualSwipe));
        for (var i = 0; i < 60; i++) Frame();
        check(nestedGrid.Offset == new UiVirtualGridOffset(gridLimit, 25) &&
            Math.Abs(gridParent.Offset.X - (virtualTravel - gridLimit)) < .05 && nestedGrid.RealizedCount <= 4,
            $"An RTL grid at its edge hands the remaining horizontal fling to its enclosing ScrollView ({nestedGrid.Offset}, outer {gridParent.Offset.X:0.###})");

        var customSelection = new UiState<int>(1);
        var custom = new CustomRail(VirtualCarousel(customSelection));
        using var customParent = Dux.ScrollView(Dux.Row(horizontalLayout, custom, Tail(160, 130)),
            new(UiScrollAxis.Horizontal, Width: 350, Height: 150));
        active = customParent;
        rtl = false;
        Frame();
        Release(DragVirtualCarousel(-125));
        check(custom.Scroll.Offset == 100 && customParent.Offset.X == 25,
            "A custom viewport receives the carousel's remaining drag before the enclosing ScrollView");

        customSelection.Value = 0;
        custom.Scroll.Offset = 0;
        customParent.Offset = default;
        Frame(reduceMotion: true);
        Release(DragVirtualCarousel(-swipe));
        for (var i = 0; i < 60; i++) Frame();
        check(custom.Scroll.Offset == 100 && Math.Abs(customParent.Offset.X - expectedOuterOffset) < .05,
            "A custom viewport advances inherited inertia and passes any remaining travel on at its edge");

        customSelection.Value = 0;
        custom.Scroll.Offset = 0;
        customParent.Offset = default;
        Frame(reduceMotion: true);
        Release(DragVirtualCarousel(-swipe));
        for (var i = 0; i < 45 && custom.Scroll.Offset == 0; i++) Frame();
        var beforeJump = custom.Scroll.Offset;
        custom.Scroll.Offset = 30.25;
        for (var i = 0; i < 60; i++) Frame();
        check(beforeJump is > 0 and < 100 && custom.Scroll.Offset == 30.25 && customParent.Offset.X == 0,
            "Setting the custom viewport offset cancels its inherited fling");

        custom.Scroll.Offset = 0;
        customParent.Offset = default;
        customSelection.Value = 1;
        rtl = true;
        Frame(reduceMotion: true);
        Release(DragVirtualCarousel(125));
        check(custom.Scroll.Offset == 100 && customParent.Offset.X == 25,
            "A right-to-left custom viewport consumes physical movement in its logical scrolling direction");

        var calls = new List<ScrollCall>();
        var outside = new ScrollConnection("outer", calls) { Pre = 10 };
        var inside = new ScrollConnection("inner", calls) { Pre = 12, Post = 2 };
        var observedSelection = new UiState<int>(1);
        var observed = new CustomRail(VirtualCarousel(observedSelection), inside);
        using var observedParent = new CustomRail(observed, outside, viewportWidth: 350, childWidth: 320);
        active = observedParent;
        rtl = false;
        Frame(reduceMotion: true);
        Release(DragVirtualCarousel(-125));
        check(observed.Scroll.Offset == 100 && observedParent.Scroll.Offset == 1 && calls.SequenceEqual(new ScrollCall[]
        {
            new("outer", true, UiNestedScrollSource.Drag, 0, 125),
            new("inner", true, UiNestedScrollSource.Drag, 0, 115),
            new("inner", false, UiNestedScrollSource.Drag, 100, 3),
            new("outer", false, UiNestedScrollSource.Drag, 103, 0),
        }), "Pre-scroll runs outside-in and post-scroll runs inside-out without spending the same drag twice");

        void ResetObserved(int selected)
        {
            observed.Scroll.Offset = observedParent.Scroll.Offset = 0;
            // Re-selecting the same item preserves a free carousel's between-item position.
            observedSelection.Value = 1 - selected;
            Frame(reduceMotion: true);
            observedSelection.Value = selected;
            Frame(reduceMotion: true);
            calls.Clear();
            inside.Velocities.Clear();
            outside.Velocities.Clear();
        }

        ResetObserved(0);
        var interiorDrag = DragVirtualCarousel(-50);
        check(calls.Any(call => call is { Name: "outer", Pre: false, Source: UiNestedScrollSource.Drag, Available: 0 } &&
                Math.Abs(call.Consumed - 28) < .01) &&
            observed.Scroll.Offset == 0 && observedParent.Scroll.Offset == 0,
            "Post-scroll reports a child's movement even when the child left no distance for its ancestors");
        Frame(interiorDrag, release: true, touch: true, reduceMotion: true);

        ResetObserved(0);
        Release(DragVirtualCarousel(-42));
        for (var i = 0; i < 60; i++) Frame();
        var afterInertia = 20 + new UiSplineFling(1200).Distance - atEnd;
        var preFlingSteps = calls.Count(call => call.Pre && call.Source == UiNestedScrollSource.Fling);
        var postFlingSteps = calls.Count(call => !call.Pre && call.Source == UiNestedScrollSource.Fling);
        check(observed.Scroll.Offset == 100 && Math.Abs(observedParent.Scroll.Offset - (afterInertia - 100)) < .05 &&
            preFlingSteps > 0 && postFlingSteps > 0,
            $"Inherited fling reports pre and post movement and preserves the distance budget (inner {observed.Scroll.Offset:0.###}, outer {observedParent.Scroll.Offset:0.###}/{afterInertia - 100:0.###}, pre {preFlingSteps}, post {postFlingSteps})");

        outside.Pre = 500;
        ResetObserved(0);
        Release(DragVirtualCarousel(-60));
        for (var i = 0; i < 30; i++) Frame();
        var fullyConsumed = Find(virtualCarouselLabel).Node.Scroll!.Value.HorizontalOffset == 0;
        check(fullyConsumed && observed.Scroll.Offset == 0 && observedParent.Scroll.Offset == 0 &&
            calls.SequenceEqual(new[] { new ScrollCall("outer", true, UiNestedScrollSource.Drag, 0, 60) }),
            "A callback asking for too much movement is capped at the original drag and cannot start inertia");

        outside.Pre = inside.Pre = 0;
        outside.PreVelocity = 10_000;
        ResetObserved(0);
        Release(DragVirtualCarousel(-swipe));
        for (var i = 0; i < 60; i++) Frame();
        var childTravel = Find(virtualCarouselLabel).Node.Scroll!.Value.HorizontalOffset;
        check(Math.Abs(childTravel - swipe) < .01 && observed.Scroll.Offset == 0 && observedParent.Scroll.Offset == 0 &&
            outside.Velocities is [{ Pre: true }, { Pre: false, Consumed: 0, Available: 0 }] &&
            inside.Velocities is [{ Pre: false, Consumed: 0, Available: 0 }],
            "An outer connection consuming the full release velocity prevents child and parent inertia");

        outside.PreVelocity = 200;
        inside.PreVelocity = 180;
        inside.PostVelocity = 10_000;
        ResetObserved(0);
        Release(DragVirtualCarousel(-swipe));
        for (var i = 0; i < 60; i++) Frame();
        check(observed.Scroll.Offset == 0 && observedParent.Scroll.Offset == 0 &&
            outside.Velocities is [{ Pre: true } outerPre, { Pre: false, Available: 0 } outerPost] &&
            inside.Velocities is [{ Pre: true } innerPre, { Pre: false, Available: > 0 } innerPost] &&
            Math.Abs(outerPre.Available - swipe * 60) < .05 && Math.Abs(innerPre.Available - (swipe * 60 - 200)) < .05 &&
            Math.Abs(innerPost.Consumed + innerPost.Available - (swipe * 60 - 380)) < .05 &&
            Math.Abs(outerPost.Consumed - (swipe * 60 - 380)) < .05,
            "Pre-fling velocity is shared outside-in and an inner post-fling consumer can stop the remaining transfer");

        outside.PreVelocity = inside.PreVelocity = 0;
        inside.PostVelocity = 100;
        rtl = true;
        ResetObserved(0);
        Release(DragVirtualCarousel(swipe));
        for (var i = 0; i < 60; i++) Frame();
        var full = new UiSplineFling(swipe * 60);
        var atBoundary = full.Velocity(full.TimeAtDisplacement(atEnd - swipe));
        var retainedTravel = new UiSplineFling(atBoundary - 100).Distance;
        var appliedTravel = observed.Scroll.Offset + observedParent.Scroll.Offset;
        check(Math.Abs(appliedTravel - retainedTravel) < .05 &&
            inside.Velocities is [{ Pre: true, Available: < 0 }, { Pre: false, Available: < 0 }] &&
            outside.Velocities is [{ Pre: true, Available: < 0 }, { Pre: false, Available: < 0 } rtlPost] &&
            Math.Abs(rtlPost.Available + atBoundary - 100) < .05,
            $"RTL handoff continues with only the remaining velocity ({appliedTravel:0.###}/{retainedTravel:0.###} logical units)");

        rtl = false;
        inside.PostVelocity = 0;
        ResetObserved(0);
        Release(DragVirtualCarousel(-8));
        for (var i = 0; i < 60; i++) Frame();
        check(observed.Scroll.Offset == 0 && observedParent.Scroll.Offset == 0 &&
            inside.Velocities is [{ Pre: true }, { Pre: false, Available: 0 } natural] && Math.Abs(natural.Consumed - 480) < .05,
            "A fling that settles inside the carousel reports completion and offers no residual velocity");

        ResetObserved(0);
        Release(DragVirtualCarousel(-swipe));
        Frame();
        var moving = Find(virtualCarouselLabel).Node.Bounds;
        var grab = new UiVector2(moving.X + moving.Width / 2, moving.Y + moving.Height / 2);
        Press(grab);
        Release(grab);
        for (var i = 0; i < 30; i++) Frame();
        check(observed.Scroll.Offset == 0 && observedParent.Scroll.Offset == 0 &&
            inside.Velocities is [{ Pre: true }], "Grabbing the carousel cancels the pending edge velocity handoff");

        using var snapRail = new CustomRail(Material.HorizontalCenteredHeroCarousel(label, state.Binding, Items(),
            width: 492, height: 120, itemSpacing: 8), inside, viewportWidth: 506, childWidth: 492);
        using var multiRail = new CustomRail(Material.HorizontalMultiBrowseCarousel(label, state.Binding, Items(), 186,
            width: 573, height: 120, itemSpacing: 8), inside, viewportWidth: 589, childWidth: 573);

        void StartSnap(UiWidget rail, int selected, double preVelocity, float distance, bool mirrored = false)
        {
            active = rail;
            rtl = mirrored;
            state.Value = 0;
            Frame(reduceMotion: true);
            state.Value = selected;
            Frame(reduceMotion: true);
            inside.Velocities.Clear();
            inside.PreVelocity = preVelocity;
            Gesture(rail, selected, distance, 8);
        }

        void SettleSnap()
        {
            for (var i = 0; i < 60; i++) Frame();
        }

        StartSnap(snapRail, 2, 0, 160);
        var deferredPost = state.Value == 3 && inside.Velocities is [{ Pre: true }];
        SettleSnap();
        check(deferredPost &&
            inside.Velocities is [{ Pre: true, Available: > 479 and < 481 }, { Pre: false, Consumed: > 479 and < 481, Available: 0 }],
            "A centered hero reports its accepted velocity once after snapping to the next card");

        float FirstSnapStep(double preVelocity)
        {
            StartSnap(snapRail, 2, preVelocity, 160);
            var atRelease = Find(label).Node.Scroll!.Value.HorizontalOffset;
            Frame();
            return (float)(Find(label).Node.Scroll!.Value.HorizontalOffset - atRelease);
        }
        var fullSnapStep = FirstSnapStep(0);
        var reducedSnapStep = FirstSnapStep(60);
        check(state.Value == 3 && reducedSnapStep > 0 && fullSnapStep > reducedSnapStep + .1f,
            $"A partial pre-fling slows the spring even when the snap target stays the same ({fullSnapStep:0.###} vs {reducedSnapStep:0.###})");

        StartSnap(snapRail, 2, 120, 160);
        SettleSnap();
        check(state.Value == 2 && snapRail.Scroll.Offset == 0 &&
            inside.Velocities is [{ Pre: true, Available: > 479 and < 481 }, { Pre: false, Consumed: > 359 and < 361, Available: 0 }],
            "Taking 120 units per second before the fling makes the same hero swipe snap back");

        StartSnap(multiRail, 1, 120, 72, mirrored: true);
        SettleSnap();
        check(state.Value == 1 && multiRail.Scroll.Offset == 0 &&
            inside.Velocities is [{ Pre: true, Available: < -479 and > -481 }, { Pre: false, Consumed: < -359 and > -361, Available: 0 }],
            "Multi-browse applies the remaining speed in logical RTL order and reports physical direction");

        StartSnap(snapRail, 2, 10_000, 160);
        SettleSnap();
        check(state.Value == 2 &&
            inside.Velocities is [{ Pre: true }, { Pre: false, Consumed: 0, Available: 0 }],
            "A parent taking all the speed still lets the hero settle by distance");

        StartSnap(snapRail, 2, 0, 160);
        var snapBounds = Find(label).Node.Bounds;
        Press(new(snapBounds.X + snapBounds.Width / 2, snapBounds.Y + snapBounds.Height / 2));
        Release(new(snapBounds.X + snapBounds.Width / 2, snapBounds.Y + snapBounds.Height / 2));
        SettleSnap();
        check(inside.Velocities is [{ Pre: true }], "Grabbing a moving hero discards its pending velocity callback");

        StartSnap(snapRail, 2, 0, 160);
        Frame(reduceMotion: true);
        SettleSnap();
        check(state.Value == 3 && inside.Velocities is [{ Pre: true }],
            "Enabling reduced motion during a snap settles immediately without a pending velocity callback");
    }

    private readonly record struct ScrollCall(string Name, bool Pre, UiNestedScrollSource Source, double Consumed, double Available);
    private readonly record struct FlingCall(bool Pre, double Consumed, double Available);

    private sealed class ScrollConnection(string name, List<ScrollCall> calls) : IUiNestedScrollConnection
    {
        internal double Pre { get; set; }
        internal double Post { get; init; }
        internal double PreVelocity { get; set; }
        internal double PostVelocity { get; set; }
        internal List<FlingCall> Velocities { get; } = [];

        public double OnPreScroll(UiScrollAxis axis, UiNestedScrollSource source, double available)
        {
            calls.Add(new(name, true, source, 0, available));
            return source == UiNestedScrollSource.Drag ? Pre : 0;
        }

        public double OnPostScroll(UiScrollAxis axis, UiNestedScrollSource source, double consumed, double available)
        {
            calls.Add(new(name, false, source, consumed, available));
            return source == UiNestedScrollSource.Drag ? Post : 0;
        }

        public double OnPreFling(UiScrollAxis axis, double availableVelocity)
        {
            Velocities.Add(new(true, 0, availableVelocity));
            return Math.CopySign(PreVelocity, availableVelocity);
        }

        public double OnPostFling(UiScrollAxis axis, double consumedVelocity, double availableVelocity)
        {
            Velocities.Add(new(false, consumedVelocity, availableVelocity));
            return Math.CopySign(PostVelocity, availableVelocity);
        }
    }

    private sealed class CustomRail(UiWidget content, IUiNestedScrollConnection? connection = null,
        float viewportWidth = 320, float childWidth = 300) : UiDragViewport("Custom scroll", [content], horizontal: true)
    {
        internal UiHorizontalScrollViewport Scroll { get; } = new() { Connection = connection };
        protected override bool DragEnabled => false;
        protected override void OnDrag(UiAxisDrag drag, UiRect bounds, bool rightToLeft) { }
        protected override UiVector2 MeasureContent(UiControlContext context) => context.ConstrainToLayout(new(viewportWidth, 125));

        protected override void RenderViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds)
        {
            using var scroll = Scroll.Begin(ui, bounds, 100, context.RightToLeft);
            var x = context.RightToLeft ? bounds.X + bounds.Width - childWidth + (float)scroll.Offset : bounds.X - (float)scroll.Offset;
            RenderChild(ui, 0, new(x, bounds.Y, childWidth, bounds.Height), bounds);
        }
    }

    private sealed class ListSource(Func<int, UiWidget> create) : IUiVirtualListSource
    {
        public string GetKey(int index) => index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public UiWidget Create(int index) => create(index);
        public void Bind(UiWidget widget, int index) { }
    }

    private sealed class TrackingCarouselSource : IUiVirtualListSource
    {
        internal readonly List<int> Created = [];
        internal readonly Dictionary<int, TrackingCard> Live = [];
        internal int Revision, BindCount;

        public string GetKey(int index) => index.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public UiWidget Create(int index)
        {
            Created.Add(index);
            var card = new TrackingCard(() => Live.Remove(index));
            Live.Add(index, card);
            return card;
        }

        public void Bind(UiWidget widget, int index)
        {
            BindCount++;
            ((TrackingCard)widget).Revision = Revision;
        }
    }

    private sealed class TrackingCard(Action disposed) : UiWidget
    {
        internal int Revision;
        protected override IUiView Build(UiBuildContext context) => Dux.Empty();
        protected override void OnDispose() => disposed();
    }

    private sealed class GridSource(Func<int, int, UiWidget> create) : IUiVirtualGridSource
    {
        public string GetKey(int row, int column) => FormattableString.Invariant($"{row},{column}");
        public UiWidget Create(int row, int column) => create(row, column);
        public void Bind(UiWidget widget, int row, int column) { }
    }

    private sealed class Probe(Action<UiImmediateContext> render) : UiWidget
    {
        protected override IUiView Build(UiBuildContext context) => new UiView(render);
    }

    private sealed class MeasuredProbe(UiVector2 size, Action<UiImmediateContext> render) : UiControlWidget
    {
        protected override UiVector2 MeasureContent(UiControlContext context) => size;
        protected override void RenderControl(UiImmediateContext ui) => render(ui);
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}
