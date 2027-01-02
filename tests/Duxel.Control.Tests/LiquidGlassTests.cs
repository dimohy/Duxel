using System.Numerics;
using Duxel.Core;
using Duxel.LiquidGlass;

internal static partial class LiquidGlassTests
{
    internal static void Run(Action<bool, string> check)
    {
        Motion(check);
        SweepProfiles(check);
        ActionLifetime(check);
        SweepPreparation(check);
        Sweep(check);
        Notifications(check);
        LocalClock(check);
        Reel(check);
        Accordion(check);
        Search(check);
        Input(check);
        InputRow(check);
        DesktopFields(check);
        Dialogs(check);
        Groups(check);
        Menus(check);
        Placement(check);
        Slide(check);
        SwitchRelease(check);
        SwitchTrackColor(check);
        SwitchShadow(check);
        CommandReflection(check);
        SliderLanding(check);
        SliderRelease(check);
        SliderMinimum(check);
        TogglesAndRanges(check);
        Surfaces(check);
        Optics(check);
        BadgeMotion(check);
        Actions(check);
        Buttons(check);
    }

    private static void Motion(Action<bool, string> check)
    {
        foreach (float damping in new[] { .42f, .999f, 1, 1.4f })
        {
            UiSpringMotion spring = new();
            spring.Reset(0, 0);
            for (int n = 1; n <= 6; n++)
                spring.Advance(n / 60d, 1, 17, damping);
            var expected = new UiSpringCurve(damping, 17 * 17).Sample(-1, 0, .1);
            check(Math.Abs(spring.Value - 1 - expected.Position) < .00001 &&
                Math.Abs(spring.Velocity - expected.Velocity) < .00001, $"Analytic spring matches six frames at damping {damping}");
            float v = spring.Velocity, x = spring.Value;
            spring.Advance(.1, -1, 19, damping);
            check(spring.Velocity == v && spring.Value == x && spring.IsRunning,
                $"Input and presentation at the same timestamp preserve velocity at {damping}");
            spring.Advance(2, -1, 19, damping);
            check(!spring.IsRunning && spring.Value == -1 && spring.Velocity == 0, $"Spring settles at {damping}");
        }
        UiSpringMotion idle = new();
        idle.Reset(0, 0);
        check(idle.Advance(70, 1, 16, .6f) == 0 && idle.IsRunning, "An idle host does not consume a new press during sleep");
        check(idle.Advance(70.016, 1, 16, .6f) is > 0 and < 1, "Press advances after wake");
        check(idle.Advance(70.017, 0, 16, .6f, true) == 0 && !idle.IsRunning, "Reduced motion snaps without residual velocity");
        bool rejected = false;
        try
        {
            UiBackdropFilterProgram.Load(() => [0, 1, 2], () => "", () => "");
        }
        catch (ArgumentException) { rejected = true; }
        check(rejected, "Reject malformed native filter modules before GPU creation");
        foreach (var invalid in new GlassAppearance[] { new(FrostMix: 1.1f), new(FrostMix: float.NaN),
            new(FrostEdge: 0), new(FrostEdge: float.PositiveInfinity),
            new(Bend: GlassBend.Radial, Refraction: -1), new(Bend: GlassBend.Bezel, BendDepth: 1.1f),
            new(Bend: GlassBend.Bezel, Refraction: float.NaN), new(Optics: new(RimWidth: -1)),
            new(Optics: new(Zoom: 0)), new(Optics: new(Inner: float.NaN)), new(Optics: new(OutlineWidth: -1)),
            new(Optics: new(DarkTint: 1.1f)), new(Optics: new(ClearBlur: -1)), new(Optics: new(RimShine: 1.2f)) })
        {
            rejected = false;
            try
            {
                using var button = Glass.Button("Press", () => { }, new(Appearance: invalid));
            }
            catch (ArgumentOutOfRangeException) { rejected = true; }
            check(rejected, "Invalid optical parameters cannot reach the renderer");
        }
    }

    private static void Optics(Action<bool, string> check)
    {
        var trim = new GlassOptics(Outline: new(24, 32, 40, 85), OutlineWidth: 2, ClearBlur: 1, ClearBlurEdge: 3,
            RimShine: .8f, Mirror: .6f, CursorLight: false, Zoom: 1.25f, Fresnel: 1.1f, Inner: .4f,
            Reflection: .25f, Caustic: .3f, RimWidth: .65f, Rim: .7f);
        var lens = new GlassAppearance(Bend: GlassBend.Bezel, Optics: trim);
        using var row = Dux.Row(new(Spacing: 2, MainAxisSize: UiMainAxisSize.Min),
            Glass.Button("Clear", () => { }, new(Width: 118, Appearance: lens)),
            Glass.ActionButton("Send", () => { }, new(Appearance: lens)),
            Glass.Button("Next", () => { }, new(Width: 100, Appearance: lens)));
        using var pair = new Fixture(row) { Layout = true };
        pair.Frame();
        // Cohesion uses the retracted body. The right-hand droplet is a separate shape.
        check(pair.Filters.Count == 3 && pair.Filters[1][3].W == 1 && pair.Filters[2][19].Y == 0 &&
            pair.Filters.Take(2).All(f => f[19] is { Y: 1, Z: .7f, W: -11 } && f[20].Z > 0),
            "A droplet and two adjacent lenses keep independent reflection data");
        var first = pair.Filters[1];
        check(first[6].Z > 0 && first[7].W == 85 / 255f && first[8] == new Vector4(1.1f, .4f, .25f, .3f) &&
            first[9] == new Vector4(.6f, 10, 1, 3) && first[14].Y == .65f && first[16].W == 2,
            "Extended optics do not overwrite a droplet, corners or peer bounds");
        var tuning = lens;
        using var card = Glass.Card(Glass.Badge("View"), new(Width: 220, Height: 140, Blur: 3.5f,
            AppearanceProvider: () => tuning));
        using var view = new Fixture(card);
        view.Frame();
        var a = view.Filters[0];
        check(a[10] is { Y: 36, Z: 1.25f, W: 3.5f } && a[14].Z == -36 && a[16] is { Y: .8f, Z: .6f },
            "A bezel defaults to a 36 px maximum, unit pull and 0.6 dispersion");
        tuning = lens with
        {
            Refraction = -1,
            BendDepth = 1,
            Dispersion = 0
        };
        view.Frame();
        var b = view.Filters[0];
        check(b[10] is { Y: -35, W: 3.5f } && b[14].Z == -70 && b[16].Z == 0,
            "A live full dome reverses its refraction without rebuilding the card");
        tuning = lens with
        {
            Bend = GlassBend.Edge,
            Optics = null
        };
        view.Frame();
        check(view.Filters[0].Length == 20 && view.Filters[0][14].Z == 0 && view.Filters[0][16].Z == .12f,
            "Returning to the standard edge leaves no optional data behind");
    }

    private static void Buttons(Action<bool, string> check)
    {
        var wide = UiTextNormalization.Compatibility("ｇｌａｓｓ①");
        check(wide == "glass1" && UiTextNormalization.Compatibility("Ｅ́", decompose: true) == "E\u0301",
            "Compatibility search handles full-width letters, diacritics and numbers");
        foreach (int gap in new[] { 1, 5, 6, 9 })
        {
            int left = 0, right = 0;
            using var row = Dux.Row(new UiFlexOptions(Spacing: gap, MainAxisSize: UiMainAxisSize.Min),
                Glass.Button("First", () => left++, new(Width: 136) { Style = GlassButtonStyle.Glass }),
                Glass.Button("Second", () => right++, new(Width: 136) { Style = GlassButtonStyle.Glass }));
            using var pair = new Fixture(row) { Layout = true };
            pair.Frame();
            check(pair.Filters.Count == 2 && pair.Filters.All(surface => surface[19].Y == (gap < 6 ? 1 : 0)),
                $"Each lens has exactly its visible neighbours at a gap of {gap}px");
            if (gap >= 6)
                continue;
            var a = pair.Filters[0];
            var b = pair.Filters[1];
            check(a[20].X == 136 + gap && b[20].X == -a[20].X && a[21].Y == -b[21].Y &&
                (gap == 1 ? a[21].Y == 6 : a[21].Y is > 0 and < 3),
                "Opposite sides agree on the softness and the order of the shared edge");
            var firstBox = pair.Elements.Single(e => e.Node.Name == "First").Node.Bounds;
            var secondBox = pair.Elements.Single(e => e.Node.Name == "Second").Node.Bounds;
            pair.Click(firstBox.X + 12, firstBox.Y + 12);
            pair.Click(secondBox.X + 8, secondBox.Y + 12);
            check(left == 1 && right == 1, "A connected pair retains two independent hit targets");
            pair.Tick(96);
            check(pair.Filters.All(surface => surface[19].Y == 1 && surface[21].W == 0),
                $"Shared light releases and neighbours do not accumulate across frames ({pair.Filters[0][19].Y}, {pair.Filters[0][21].W}, {pair.Filters[1][21].W})");
        }
        int visits = 0;
        UiRect behind = default;
        using var link = Dux.PaintBehind(Glass.Button("Guide", () => visits++, new(AsLink: true)),
            (context, bounds) => behind = bounds);
        using var cover = new Fixture(link) { Layout = true };
        cover.Frame();
        var guide = cover.Elements.Single().Node;
        check(guide.Role == UiAccessibilityRole.Link && behind == guide.Bounds && cover.Filters.Count == 0,
            "A painted backdrop follows the linked child without an extra focus stop");
        cover.Tap(UiKey.Tab);
        cover.Tap(UiKey.Enter);
        check(visits == 1, "Enter follows a link once through its owner");

        using (var command = Glass.Button("Default glass", () => { }, new(Width: 120) { Style = GlassButtonStyle.Glass }))
        using (var view = new Fixture(command))
        {
            view.Frame();
            var resting = view.Filters.Single();
            var hitBounds = view.Elements.Single().Node.Bounds;
            view.Pointer(50,47);
            view.Hold(50,47,6);
            var held = view.Filters.Single();
            float zoom = held[0].Z / resting[0].Z;
            check(view.Elements.Single().Node.Bounds == hitBounds && zoom is > 1.01f and < 1.06f &&
                Math.Abs(held[0].W / resting[0].W - zoom) < .001f,
                $"A glass command lifts uniformly without resizing its hit target ({zoom:F4}×)");
            check(held[15].W > 0 && held[15].X < 0 && held[2].W > resting[2].W,
                "The macOS command lights the contact point and increases its tint");
            view.Release(50,47);
            view.Tick(8);
            check(view.Filters.Single()[15].W is > 0 && view.Filters.Single()[15].W < held[15].W,
                "Reflected light recedes after releasing a glass command");
            view.Tick(85);
            check(view.Filters.Single()[15].W == 0 && view.Filters.Single()[2] == resting[2],
                "A stationary pointer cannot keep a command illuminated");
            view.Pointer(50,47);
            view.Hold(50,47,20);
            float steady = view.Filters.Single()[15].W;
            view.Hold(50,47,82);
            check(Math.Abs(view.Filters.Single()[0].Z / resting[0].Z - 1.04f) < .001f,
                "A held glass command settles at four percent over its resting width");
            check(steady > 0 && MathF.Abs(view.Filters.Single()[15].W-steady) < .001f,
                "A sustained glass command holds its contact light");
            view.Release(50,47);
            view.Tick(6);
            check(view.Filters.Single()[15].W > 0, "A long hold still fades from release");
            view.Tick(85);
            check(view.Filters.Single()[15].W == 0, "The long-press highlight goes fully dark");
        }

        int calls = 0;
        using var button = Glass.Button("Play", () => calls++, new(Width: 120, Appearance: new()) { Style = GlassButtonStyle.Glass });
        using var screen = new Fixture(button);
        screen.Frame();
        check(screen.Filters.Count == 1 && screen.Elements.Single().Node is { Role: UiAccessibilityRole.Button, Name: "Play" },
            "Liquid Glass button exposes one accessible element and one optical surface");
        var rest = screen.Filters[0][0];
        screen.Pointer(50, 47);
        screen.Hold(50, 47, 8);
        check(screen.Filters[0][0].Z > rest.Z && screen.Filters[0][17].W > 0, "Press swells the lens and lights the contact point");
        var glow = screen.Filters[0][15];
        check(glow.W is > 3.4f and <= 3.55f && glow.Z > 4 * rest.W && screen.Filters[0][19].X == 0,
            $"The light spreads beyond twice the button height without a rectangular halo ({glow}, half height {rest.W})");
        screen.Hold(220, 47, 12);
        check(screen.Filters[0][17].X < -40, "Dragging the lens does not move its light away from the initial contact");
        screen.Release(220, 47);
        check(calls == 0, "Dragging out of a button cancels activation");
        screen.Click(50, 47);
        screen.Key(UiKey.Enter);
        screen.Key(UiKey.Space);
        check(calls == 2, "Click and Enter activate and Space waits for release");
        screen.Key(UiKey.Space, false);
        check(calls == 3, "Space release activates once");
        screen.Tick(146);
        check(screen.Filters.Single()[15].W == 0, "A released flash finishes without moving the pointer");
        screen.Reduced = true;
        screen.Pointer(50, 47);
        screen.Hold(50, 47, 3);
        check(screen.Filters.Single()[15].W == 0, "Reduced motion skips flash propagation");
    }

    private static void Actions(Action<bool, string> check)
    {
        int calls = 0, generation = 0, errors = 0;
        var first = new TaskCompletionSource();
        Task Work() => ++calls switch
        {
            1 => first.Task,
            2 => throw new InvalidOperationException("offline"),
            _ => Task.CompletedTask
        };
        using var action = Glass.ActionButton("Send", Work, new("Sending", "Sent", "Retry", 250),
            error => { if (error.Message == "offline") errors++; }, () => generation);
        using var screen = new Fixture(action);
        screen.Frame();
        check(screen.Filters[0][3].W == 1, "Idle action has a separate droplet");
        screen.Click(65, 48);
        screen.Key(UiKey.Enter);
        screen.Click(65, 48);
        screen.Tick(45);
        check(calls == 1 && screen.Elements.Single().Node is { Busy: true, Enabled: false, CanReceiveFocus: true, Hint: "Sending" },
            "A pending action blocks duplicate activation but retains accessibility focus");
        check(screen.Filters[0][3].W == 0, "Pending action merges the droplet");
        ++generation;
        screen.Frame();
        first.SetResult();
        screen.Tick(3);
        check(screen.Elements.Single().Node is { Busy: false, Enabled: true, Hint: "Send" },
            "Reset discards late success from the old task");
        screen.Click(65, 48);
        screen.Tick(2);
        check(errors == 1 && screen.Elements.Single().Node.Hint == "Retry",
            "Synchronous failure announces the retry action");
        screen.Click(65, 48);
        screen.Tick(2);
        check(calls == 3 && screen.Elements.Single().Node is { Enabled: false, Hint: "Sent" },
            "Successful retry retains the accepted state");
        screen.Tick(18);
        check(screen.Elements.Single().Node is { Enabled: true, Hint: "Send" }, "Timed reset reopens a completed action");

        var completed = new TaskCompletionSource();
        using var deploy = Glass.ActionButton("Deploy", () => completed.Task, new(SuccessLabel: "Done",
            ResetAfter: 1800, Size: GlassSize.Large, Appearance: new(GlassMaterial.Tinted)));
        using var preview = new Fixture(deploy);
        preview.Frame();
        preview.Click(65, 48);
        preview.Tick(45);
        completed.SetResult();
        preview.Tick(12);
        float flash = preview.Filters[0][15].W;
        preview.Tick(45);
        var success = preview.Filters[0];
        check(preview.Elements.Single().Node.Hint == "Done" && success[3].Y > .98f &&
            success[17].W < .001f && flash > 0 && success[15].W < flash * .4f,
            "Success still swells after release but the centre flash fades without a held pointer");
    }

    private static void BadgeMotion(Action<bool, string> check)
    {
        bool hover = false;
        using var badge = Glass.Badge("New", parentHovered: () => hover);
        using var view = new Fixture(badge);
        view.Frame();
        var glass = view.Filters.Single();
        check(glass[0] is { Z: 32, W: 11 } && Math.Abs(glass[10].Y - 5.445f) < .001f && glass[10].Z == .1f,
            "Badge matches the 64 x 22 lens, 19.8/80 refraction and 10% magnification");
        const float dt = 1f / 120;
        view.Frame(delta: dt);
        float unit = view.Filters.Single()[14].W;
        check(unit is > 0 and < .25f, "Badge moves by a positive subpixel step at 120 Hz");
        view.Frame(delta: .25f);
        static float Fraction(float x) => x - MathF.Round(x);
        check(Math.Abs(view.Filters.Single()[14].W - Fraction(5 * unit)) < .001f,
            "Badge travel after a late frame is limited to 1/30 second");
        hover = true;
        view.Hold(45, 40, touch: true);
        check(Math.Abs(view.Filters.Single()[14].W - Fraction(7 * unit)) < .001f,
            "A finger on the parent does not activate mouse hover acceleration");
        view.Release(45, 40, touch: true);
        float start = view.Filters.Single()[14].W;
        view.Frame(delta: dt);
        float firstRate = 1 + (3.5f - 1) * dt * 1.6f;
        check(Math.Abs(view.Filters.Single()[14].W - Fraction(start + unit * firstRate)) < .001f,
            "Pointer entry accelerates the badge toward 3.5x with the reference response");
        view.Reduced = true;
        view.Tick(3);
        check(view.Filters.Single()[14].W == 0 && view.Elements.Single().Node.Name == "New",
            "Reduced motion stops the marquee and exposes a single label");
    }

    private static void Surfaces(Action<bool, string> check)
    {
        var value = new UiState<string?>("one");
        GlassOption[] items = [new("one", "One"), new("two", "Two", true), new("three", "Three")];
        using var tabs = Glass.Tabs("Range", value.Binding, items);
        using var screen = new Fixture(tabs);
        screen.Frame();
        check(screen.Elements.Count(e => e.Node.Role == UiAccessibilityRole.RadioButton) == 3 &&
            screen.Elements.Count(e => e.Node.Role == UiAccessibilityRole.RadioGroup) == 1,
            "Tabs expose labelled radio options and one group");
        screen.Key(UiKey.Tab);
        screen.Key(UiKey.RightArrow);
        screen.Tick(3);
        check(value.Value == "three" && screen.Filters.Count == 0, "Horizontal arrow skips a disabled option without sliding the lens");
        screen.Tick(90);
        check(screen.Filters.Count == 0, "A resting tab stops sampling the page");
        screen.Pointer(50, 46, true);
        check(value.Value == "three", "Touching another segment leaves room for scrolling");
        screen.Hold(54, 60, 2, true);
        screen.Release(54, 46, true);
        check(value.Value == "three", "A vertical swipe that returns to its origin cannot select a horizontal tab");
        screen.Click(50, 46, true);
        check(value.Value == "one", "A touch tap commits on release");
        screen.Tick(5);
        check(screen.Filters.Count == 1 && Math.Abs(screen.Filters[0][3].X - .4f) < .001f,
            "A tap slides the lens with 80 design units");
        int landing = 5;
        while (landing < 24 && screen.Filters.Single()[15].W == 0)
        {
            screen.Frame();
            landing++;
        }
        check(landing is > 9 and < 24, "A brief light accompanies landing");
        screen.Tick(110);
        screen.Pointer(190, 46);
        screen.Hold(190, 46, 4);
        check(value.Value == "one" && screen.Filters.Count == 0, "A mouse press waits for the tap or hold");
        screen.Hold(190, 46, 17);
        check(value.Value == "one" && screen.Filters.Single()[3].Y > .99f,
            "A long hold opens the other lens without changing the tab");
        screen.Release(190, 46);
        check(value.Value == "three", "A mouse click commits on release");
        screen.Tick(110);
        screen.Pointer(190, 46, true);
        screen.Hold(50, 46, 5, true);
        check(value.Value == "three", "Dragging previews a segment without committing it");
        screen.Release(50, 46, true);
        check(value.Value == "one", "Dragging back with touch selects the first segment");
        screen.Tick(100);
        screen.Pointer(50, 46);
        screen.Hold(195, 46, 5);
        screen.Release(285, 46);
        check(value.Value == "three", "A drag beyond the track commits the nearest endpoint");
        screen.Pointer(50, 46);
        screen.Hold(50, 120, 8);
        screen.Release(50, 120);
        screen.Tick(100);
        check(value.Value == "three" && screen.Filters.Count == 0, "A released off-axis press leaves the current tab in place");
        value.Value = null;
        screen.Frame();
        check(screen.Filters.Count == 0 && screen.Elements.All(e => e.Node.Selected != true),
            "Clearing a selection removes its lens");
        value.Value = "one";
        screen.Frame();
        check(screen.Filters.Count == 0, "Restoring a previously absent selection positions the highlight directly");
        using var vertical = Glass.Tabs("Tools", value.Binding, items, new GlassTabsOptions(Vertical: true, LensDisabled: true));
        using var column = new Fixture(vertical);
        column.Frame();
        column.Key(UiKey.Tab);
        column.Key(UiKey.DownArrow);
        column.Tick(2);
        check(value.Value == "three" && column.Filters.Count == 0, "Vertical selection also works without the traveling lens");
        column.Pointer(50, 46, true);
        column.Hold(80, 47, 3, true);
        column.Release(80, 47, true);
        check(value.Value == "three", "A horizontal swipe cannot commit a vertical segment");
        column.Click(50, 46, true);
        check(value.Value == "one", "A vertical segment can be tapped with the lens disabled");
        using var folders = Glass.Tabs("Folders", value.Binding, items,
            Array.ConvertAll(items, item => Dux.SizedBox(GlassText.Strong(item.Label), width: 54)),
            new(GlassSize.Small, LensDisabled: true));
        using var folderView = new Fixture(folders);
        folderView.Frame();
        check(folderView.Elements.Single(e => e.Node.Role == UiAccessibilityRole.RadioGroup).Node.Bounds.Width == 250,
            "Custom tabs use their intrinsic width when drawn at the immediate cursor");
        folderView.Layout = true;
        folderView.Frame();
        var segments = folderView.Elements.Select(e => e.Node).Where(n => n.Role == UiAccessibilityRole.RadioButton).ToArray();
        check(segments.Length == 3 && segments.All(n => Math.Abs(n.Bounds.Width - 78) < .01f),
            "Custom tab content keeps 12 pixels on each side at the small size");
        check(!segments[1].Enabled && folderView.Elements.Count == 4,
            "Decorations leave focus and accessibility with the three segments and group");
        folderView.Key(UiKey.Tab);
        folderView.Key(UiKey.RightArrow);
        folderView.Tick(2);
        check(value.Value == "three" && folderView.Filters.Count == 0,
            "Custom tabs skip disabled segments without introducing a second focus stop");
        using var card = Glass.Card(Glass.Badge("New", new(Appearance: new(ReducedMotion: true))),
            new(Width: 220, Height: 130, Label: "Changes"));
        using var display = new Fixture(card);
        display.Frame();
        check(display.Filters.Count == 2 && display.Filters[0][14].Z > 0 && display.Filters[0][10].W == 3,
            "A live child and the radial card are separate optical draws");
        check(display.Elements.Count(e => e.Node.Name == "New") == 1 &&
            display.Elements.Any(e => e.Node is { Role: UiAccessibilityRole.Card, Name: "Changes" }),
            "A badge inside a named card is read only once");

        var cardSurface = display.Filters[0];
        check(cardSurface[1].X == 28 && cardSurface[12] is { W: 1.5f, X: 0 } &&
            cardSurface[16] is { X: .7f, Y: 12, Z: 0 } && cardSurface[11].X == 0,
            "Cards retain their radial lens without the button's edge glow");
        check(cardSurface[2].W == .85f && cardSurface[19].W == 0 ||
            cardSurface[2].W == .62f && cardSurface[19].W == .17f && cardSurface[14].X == .95f,
            "The dark card has both a white inset line and a fine outline");
        int entered = 0, left = 0, resized = 0, opened = 0;
        void Hover(bool value)
        {
            if (value)
                entered++;
            else
                left++;
        }
        using var live = Glass.Card(Glass.Badge("Following"), new(Width: 200, Height: 92, Live: true, Label: "Profile",
            HoverChanged: Hover, BoundsChanged: _ => resized++, Tint: .41f, Blur: 0), () => opened++);
        using var preview = new Fixture(live);
        preview.Frame();
        preview.Click(42, 52);
        preview.Tick(5);
        check(preview.Filters[0][2].W == .41f && preview.Filters[0][10].W == 0 && preview.Filters[0][16].Y == 12,
            "Custom clear card tint and zero blur preserve the radial defaults");
        check(entered == 1 && left == 1 && resized == 1 && opened == 1,
            "A live card reports bounds, hover, departure and activation once");
        preview.Origin = new(42, 42);
        preview.Frame();
        check(resized == 2, "A live card reports a new position");
        using var opaque = Glass.Card(Glass.Badge("Color"), new(Width: 180, Height: 100,
            Material: GlassMaterial.Tinted, Tint: .2f));
        using var solid = new Fixture(opaque);
        solid.Frame();
        check(solid.Filters[0][2].W == 1, "A tinted card ignores clear glass cover");

        using var columnCard = Dux.Column(new(MainAxisSize: UiMainAxisSize.Min),
            Glass.Card(Glass.Badge("New"), new(Width: 352, Label: "Auto height")),
            Glass.Card(Glass.Badge("Build"), new(Label: "Both automatic")));
        using var unconstrained = new Fixture(columnCard) { Layout = true };
        unconstrained.Frame();
        check(unconstrained.Elements.Any(e => e.Node.Name == "Auto height" && e.Node.Bounds.Height == 70)
            && unconstrained.Elements.Any(e => e.Node.Name == "Both automatic" && e.Node.Bounds.Height == 70),
            "Cards derive finite heights from their children on the unbounded axis of a column");
    }

    private static void SliderLanding(Action<bool, string> check)
    {
        foreach (int direction in new[] { -1, 1 })
        {
            var value = new UiState<float>(direction > 0 ? 25 : 75);
            // Discrete values on a 180 pt track place the thumb between pixels
            // even when the input backend delivers integral coordinates.
            using var slider = Glass.Slider("Volume", value.Binding, step: 7);
            using var view = new Fixture(slider) { Composite = true };
            view.Frame();
            var track = view.Elements.Single().Node.Bounds;
            float y = track.Y + track.Height / 2;
            float x = track.X + 10 + value.Value / 100 * (track.Width - 20);
            view.Pointer(x, y);
            view.Hold(x, y, 12, delta: .01f);
            float before = value.Value;
            float end = MathF.Floor(x + direction * .35f * (track.Width - 20)) + .35f;
            for (int i = 1; i <= 7; ++i)
                view.Hold(float.Lerp(x, end, i / 7f), y, 2, delta: .01f);
            float dragged = value.Value;
            view.Release(end, y, delta: .01f);
            check(direction * (dragged - before) > 30 && value.Value == dragged,
                $"Slider reports the drag before the thumb settles in direction {direction}");

            float Center()
            {
                var bounds = view.PaintLayer!.Bounds;
                return bounds.X + bounds.Width / 2;
            }
            for (int i = 0; i < 48; ++i) view.Frame(delta: .01f);
            float landing = Center();
            for (int i = 0; i < 36; ++i) view.Frame(delta: .01f);
            float rest = Center();
            float target = track.X + 10 + dragged / 100 * (track.Width - 20);
            check(view.PaintLayer!.Bounds.Width == 20 && Math.Abs(target - MathF.Round(target)) > .3f &&
                Math.Abs(rest - MathF.Round(target)) < .01f && Math.Abs(landing - rest) < .08f && value.Value == dragged,
                $"The rebounding thumb stays aligned with the pixel-snapped fill ({landing:F3} to {rest:F3}, target {target:F3})");
        }
    }

    private static void SliderRelease(Action<bool, string> check)
    {
        foreach (var scheme in new[] { UiSystemColorScheme.Dark, UiSystemColorScheme.Light })
        {
            foreach (int frames in new[] { 30, 70 })
            {
                using var slider = Glass.Slider("Volume", new UiState<float>(50).Binding);
                using var view = new Fixture(slider) { Composite = true, Scheme = scheme };
                view.Frame();
                var track = view.Elements.Single().Node.Bounds;
                float x = track.X + track.Width / 2;
                float y = track.Y + track.Height / 2;
                var tint = scheme == UiSystemColorScheme.Dark ? new UiColor(255, 255, 255) : new UiColor(0, 0, 0);
                float Highlight()
                {
                    for (var layer = view.PaintLayer; layer != null; layer = layer.Below)
                        if (layer.Bounds.X == track.X && layer.Bounds.Height == 6 && layer.Color == tint && layer.FillAlpha > 0)
                            return layer.FillAlpha;
                    return 0;
                }

                view.Pointer(x, y);
                view.Hold(x, y, frames, delta: .01f);
                float held = Highlight();
                view.Release(x, y, delta: .01f);
                view.Frame(delta: .02f);
                float early = Highlight();
                view.Frame(delta: .06f);
                float fading = Highlight();
                float lifted = view.PaintLayer!.Bounds.Width;
                view.Frame(delta: .04f);
                check(lifted > 20 && view.PaintLayer!.Bounds.Width == 20 && Highlight() > 0,
                    $"The {scheme} thumb returns to its resting size before the rail tint clears ({frames} ticks)");
                view.Tick(18);
                check(held > 0 && (frames == 70 ? early == held : early > 0 && early < held)
                    && fading > 0 && fading < early && Highlight() == 0,
                    $"The {scheme} rail holds its tint briefly only after a sustained press ({frames} ticks, {held:F4} to {early:F4} to {fading:F4})");
            }
        }
    }

    private static void SliderMinimum(Action<bool, string> check)
    {
        foreach (var scheme in new[] { UiSystemColorScheme.Dark, UiSystemColorScheme.Light })
        {
            var value = new UiState<float>(50);
            using var slider = Glass.Slider("Volume", value.Binding);
            using var view = new Fixture(slider) { Composite = true, Scheme = scheme };
            view.Frame();
            var track = view.Elements.Single().Node.Bounds;
            float x = track.X + track.Width / 2;
            float y = track.Y + track.Height / 2;
            view.Pointer(x, y);
            view.Hold(x, y, 12);
            float reflection = 0;
            for (var layer = view.PaintLayer; layer != null; layer = layer.Below)
                if (layer.ExcludeClip && layer.Mask == null)
                    reflection = Math.Max(reflection, layer.Bounds.Height);
            check(reflection is > 6 and <= 12,
                $"The {scheme} reflection stays within three points of either edge of the slider rail");
            view.Hold(track.X + 1, y, 6);
            bool raised = view.PaintLayer!.Bounds.Width > 20;
            bool valid = ValidClips();
            view.Release(track.X + 1, y);
            for (int i = 0; i < 24; ++i)
            {
                view.Frame();
                valid &= ValidClips();
            }
            check(value.Value == 0 && raised && valid,
                $"The {scheme} slider at its minimum has valid lens clips throughout the drag and release");

            bool ValidClips()
            {
                for (var layer = view.PaintLayer; layer is not null; layer = layer.Below)
                {
                    var clip = layer.CapsuleClip;
                    if (clip != default && !(clip.Width > 0 && clip.Height > 0)) return false;
                }
                return true;
            }
        }
    }

    private static void CommandReflection(Action<bool, string> check)
    {
        foreach (var scheme in new[] { UiSystemColorScheme.Light, UiSystemColorScheme.Dark })
        {
            using var button = Glass.Button("Hold", () => { }, new(Width: 120) { Style = GlassButtonStyle.Glass });
            using var view = new Fixture(button) { Composite = true, Scheme = scheme };
            view.Frame();
            view.Pointer(50, 42);
            view.Hold(50, 42, 5, delta: .01f);
            var tap = view.Filters.Single()[15];
            view.Hold(50, 42, 7, delta: .01f);
            var shortPress = view.Filters.Single()[15];
            view.Hold(50, 42, 18, delta: .01f);
            var sustained = view.Filters.Single()[15];
            if (scheme == UiSystemColorScheme.Light)
                check(tap.Z == shortPress.Z && sustained.Z < shortPress.Z && sustained.W > shortPress.W,
                    "On light glass only a sustained press concentrates the reflection");

            view.Release(50, 42);
            view.Tick(6);
            var fading = view.Filters.Single()[15];
            check(fading.Z > sustained.Z && fading.W > 0 && fading.W < sustained.W &&
                view.Visual is { CaptionEmphasis: not 0 },
                $"The {scheme} reflection spreads and the caption still responds after release");
            view.Tick(57);
            check(view.Visual is { CaptionScale: 1, CaptionEmphasis: 0 } && view.Filters.Single()[15].W > 0,
                $"The resting {scheme} caption stops changing before the glass finishes fading");
        }
    }

    private static void SwitchShadow(Action<bool, string> check)
    {
        foreach (var scheme in new[] { UiSystemColorScheme.Dark, UiSystemColorScheme.Light })
        foreach (bool on in new[] { false, true })
        foreach (int scale in new[] { 1, 2 })
        {
            var state = new UiState<bool>(on);
            using var toggle = Glass.Switch("Sound", state.Binding);
            using var view = new Fixture(toggle, scale) { Composite = true, Scheme = scheme };
            view.Frame();
            var hit = view.Elements.Single().Node.Bounds;
            // The caption is the top layer. Press the solid thumb beneath it.
            var title = view.PaintLayer!;
            var thumb = title.Below!.Bounds;
            float x = thumb.X + thumb.Width / 2, y = thumb.Y + thumb.Height / 2;
            var caption = $"{scheme} switch from {on} at {scale}x";
            view.Pointer(x, y);
            view.Hold(x, y, 32, delta: .01f);

            // Locate the projected shadow by its extent below the rail.
            // Other masks describe the light and tint on the thumb itself.
            UiPaintLayer? Cast()
            {
                for (var layer = view.PaintLayer; layer != null; layer = layer.Below)
                    if (layer.Mask != null && layer.Bounds.Y + layer.Bounds.Height > y + 24)
                        return layer;
                return null;
            }

            var shadow = Cast();
            check(thumb.Width == 32 && title.Mask != null && view.PaintLayer?.Bounds == title.Bounds,
                $"The {caption} label stays in place during the press");
            check(shadow?.Mask != null && shadow.IsProjectedShadow && shadow.Opacity is > 0 and < .1f &&
                Math.Abs(shadow.Bounds.X + shadow.Bounds.Width / 2 - x) < .01f &&
                shadow.ExcludeClip == (scheme == UiSystemColorScheme.Dark) &&
                view.Elements.Single().Node.Bounds == hit && state.Value == on,
                $"The raised {caption} casts a centered shadow without moving or toggling");
            var mask = shadow!.Mask!;
            int Alpha(int col, int row) => mask.Pixels.Span[(row * mask.Width + col) * 4 + 3];
            int mid = mask.Width / 2, side = mid - 23 * scale, row = mask.Height * 2 / 5;
            check(side > 0 && Math.Abs(mask.Width - shadow.Bounds.Width * scale) < 1 &&
                Alpha(side, row) > 200 && Alpha(mask.Width - 1 - side, row) == Alpha(side, row) &&
                Alpha(mid, row) < 5 && Alpha(0, row) < 10,
                $"The {caption} shadow follows both rounded ends and leaves the center clear");
            view.Hold(x, y);
            check(ReferenceEquals(Cast()?.Mask, mask), $"The {caption} reuses its shadow mask");
            view.Release(x, y);
            view.Tick(42);
            check(Cast() == null && state.Value != on && view.Elements.Single().Node.Bounds == hit,
                $"The {caption} clears the projected shadow after release");
        }
    }

    private static void SwitchTrackColor(Action<bool, string> check)
    {
        // Read the accent and neutral backing on the outside of the lens.
        // Both are visible along the exposed end of the track.
        static (float Tint, float Backing) Read(Fixture view)
        {
            for (var layer = view.PaintLayer; layer != null; layer = layer.Below)
                if (layer is { ExcludeClip: true, Below: { Below: null } accent } &&
                    layer.Bounds.Width == 54 && layer.Bounds == accent.Bounds)
                    return (accent.FillAlpha, layer.FillAlpha);
            throw new InvalidOperationException("No exposed switch track during transition");
        }

        foreach (int scale in new[] { 1, 2 })
        {
            (float Tint, float Backing)[] Sample(bool on, UiSystemColorScheme scheme)
            {
                var state = new UiState<bool>(on);
                using var toggle = Glass.Switch("Notify", state.Binding);
                using var view = new Fixture(toggle, scale) { Composite = true, Scheme = scheme };
                view.Frame();
                var thumb = view.PaintLayer!.Below!.Bounds;
                float x = thumb.X + thumb.Width / 2, y = thumb.Y + thumb.Height / 2;
                view.Pointer(x, y);
                view.Hold(x, y, 50, delta: .01f);
                view.Release(x, y, delta: .01f);
                check(state.Value != on, $"The {scheme} switch from {on} commits on release at {scale}x");
                view.Frame(delta: .06f);
                var early = Read(view);
                view.Frame(delta: .12f);
                return [early, Read(view)];
            }

            var dark = Sample(true, UiSystemColorScheme.Dark);
            var light = Sample(true, UiSystemColorScheme.Light);
            check(light[0].Tint > dark[0].Tint && light[1].Tint < dark[1].Tint &&
                  light[1].Backing > dark[1].Backing + .01f &&
                  light[0].Backing < light[1].Backing,
                $"The light switch retains its accent before revealing a deeper neutral track at {scale}x " +
                $"({light[0]} to {light[1]}, dark {dark[0]} to {dark[1]})");
            check(Sample(false, UiSystemColorScheme.Light).SequenceEqual(Sample(false, UiSystemColorScheme.Dark)),
                $"Turning on follows the same track curve in both appearances at {scale}x");

            using var drag = Glass.Switch("Notify", new UiState<bool>(false).Binding);
            using var screen = new Fixture(drag, scale) { Composite = true, Scheme = UiSystemColorScheme.Light };
            screen.Frame();
            var b = screen.PaintLayer!.Below!.Bounds;
            float start = b.X + b.Width / 2, mid = b.Y + b.Height / 2;
            screen.Pointer(start, mid);
            screen.Hold(start, mid, 30, delta: .01f);
            screen.Hold(start + 6, mid);
            var moving = Read(screen);
            check(Math.Abs(moving.Tint - 1f/3) < .001f && Math.Abs(moving.Backing - 25f/255) < .001f,
                $"Dragging directly preserves the fill and neutral backing at {scale}x ({moving})");
        }
    }

    private static void SwitchRelease(Action<bool, string> check)
    {
        foreach (bool startOn in new[] { false, true })
        foreach (int pressMs in new[] { 60, 120, 240, 510 })
        {
            // Sample the same instant even if the frame that ends pickup was missed.
            float min = float.PositiveInfinity, max = float.NegativeInfinity;
            foreach (int hz in new[] { 10, 30, 60, 100, 120, 144, 240 })
            {
                var state = new UiState<bool>(startOn);
                using var toggle = Glass.Switch("Notify", state.Binding);
                using var screen = new Fixture(toggle);
                screen.Frame();
                float x = startOn ? 67 : 47;
                screen.Pointer(x, 42);
                screen.Hold(x, 42, pressMs / 10 - 1, delta: .01f);
                screen.Release(x, 42, delta: .01f);
                int steps = (hz - 1) / 10;
                for (int frame = 0; frame < steps; ++frame)
                    screen.Frame(delta: 1f / hz);
                screen.Frame(delta: .1f - (float)steps / hz);
                float radius = screen.Filters.Single()[0].W;
                check(state.Value != startOn && radius is > 10 and < 16,
                    $"Switch is settling 100 ms after a {pressMs} ms press from {startOn} at {hz} Hz ({radius:F3})");
                min = Math.Min(min, radius);
                max = Math.Max(max, radius);
            }
            check(max - min < .001f,
                $"Switch release follows elapsed time across frame rates after {pressMs} ms from {startOn} ({min:F4} to {max:F4})");
        }

        foreach (bool startOn in new[] { false, true })
        {
            var state = new UiState<bool>(startOn);
            using var toggle = Glass.Switch("Notify", state.Binding);
            using var view = new Fixture(toggle);
            view.Frame();
            float x = startOn ? 67 : 47;
            view.Pointer(x, 42);
            view.Hold(x, 42, 11, delta: .01f);
            view.Release(x, 42, delta: .01f);
            bool immediate = state.Value != startOn;
            var released = view.Filters.Single()[0];
            view.Frame(delta: .01f);
            var held = view.Filters.Single()[0];
            view.Frame(delta: .01f);
            var moving = view.Filters.Single()[0];
            check(immediate && held == released && moving.W > held.W,
                $"Switch from {startOn} commits immediately, holds the release shape, then finishes pickup");
        }

        float Repress(bool drawWhileSettling)
        {
            var state = new UiState<bool>(false);
            using var toggle = Glass.Switch("Notify", state.Binding);
            using var screen = new Fixture(toggle);
            screen.Frame();
            screen.Pointer(47, 42);
            screen.Hold(47, 42, 11, delta: .01f);
            screen.Release(47, 42, delta: .01f);
            if (drawWhileSettling)
                for (int i = 0; i < 9; ++i) screen.Frame(delta: .01f);
            screen.Pointer(67, 42, delta: drawWhileSettling ? .01f : .1f);
            return screen.Filters.Single()[0].W;
        }
        float continuous = Repress(true), interrupted = Repress(false);
        check(Math.Abs(continuous - interrupted) < .001f,
            $"A second press resumes the settling thumb even across a missed frame ({continuous:F4} and {interrupted:F4})");
    }

    private static void TogglesAndRanges(Action<bool, string> check)
    {
        var enabled = new UiState<bool>(false);
        using var toggle = Glass.Switch("Night", enabled.Binding);
        using var screen = new Fixture(toggle);
        screen.Frame();
        check(screen.Elements.Single().Node.Role == UiAccessibilityRole.Switch, "Switch has its own semantics");
        screen.Pointer(42, 43, true);
        screen.Hold(42, 43, 6, true);
        screen.Hold(50, 43, 1, true);
        check(screen.Filters.Count == 1, "A held switch refracts the page");
        screen.Release(50, 43, true);
        check(!enabled.Value, "An 8px switch drag over 133ms stays on the starting side");
        screen.Pointer(42, 43, true);
        screen.Hold(42, 43, 2, true);
        screen.Hold(50, 43, 1, true);
        screen.Release(50, 43, true);
        check(enabled.Value, "The same 8px flick in 67ms toggles the switch");
        screen.Pointer(56, 43, true);
        screen.Hold(57, 105, 4, true);
        screen.Release(56, 43, true);
        check(enabled.Value, "A vertical touch gesture cannot toggle the switch on reentry");
        screen.Pointer(56, 43);
        screen.Hold(52, 43, 18);
        screen.Release(52, 43);
        check(enabled.Value, "Slow drag to the same side stays on");
        screen.Click(48, 43);
        check(!enabled.Value, "A click toggles the switch");
        screen.Tick(90);
        screen.Tap(UiKey.Enter);
        check(enabled.Value, "Enter toggles a focused switch");
        screen.Tap(UiKey.Space);
        check(!enabled.Value, "Space toggles a focused switch");
        screen.Pointer(48, 43, true);
        screen.Hold(63, 43, 1, true);
        screen.Hold(52, 43, 1, true);
        screen.Release(52, 43, true);
        check(!enabled.Value, "A brief reversal below the flick threshold uses the released position");
        using var square = Glass.Checkbox("Music", enabled.Binding, new(Description: "Play songs"));
        using var tick = new Fixture(square);
        tick.Frame();
        tick.Key(UiKey.Tab);
        tick.Key(UiKey.Space);
        tick.Key(UiKey.Space, false);
        check(enabled.Value && tick.Elements.Single().Node.Role == UiAccessibilityRole.Checkbox, "Space checks a labelled checkbox");

        tick.Tick(120);
        var boxBounds = tick.Elements.Single().Node.Bounds;
        check(tick.Filters.Count == 0 && tick.Elements.Single().Node.Checked == true,
            "A regular checked box stays on the content surface without a glass lens");
        tick.Pointer(40, 40);
        tick.Hold(40, 40, 45);
        check(tick.Filters.Count == 0 && tick.Elements.Single().Node.Bounds == boxBounds,
            "Pressing a checkbox keeps the same hit area without magnification");
        tick.Hold(156, 40, 90);
        tick.Release(156, 40);
        check(enabled.Value && tick.Filters.Count == 0, "Leaving the box cancels the press");
        foreach (var (size, box, width, track) in new[]
        {
            (GlassSize.Small, 14, 44, 20), (GlassSize.Medium, 16, 54, 24),
            (GlassSize.Large, 18, 64, 28), (GlassSize.ExtraLarge, 18, 80, 36)
        })
        {
            using var command = Glass.Button("Apply", static () => { }, new(size));
            using var view = new Fixture(command);
            view.Frame();
            check(view.Filters.Count == 0 && view.Elements.Single().Node is { Role: UiAccessibilityRole.Button } button
                && button.Bounds.Height == track, $"AppKit content button size {size}");
            var state = new UiState<bool>(true);
            using var circle = Glass.Checkbox("", state.Binding, new(Shape: GlassCheckboxShape.Circle,
                Name: "remember", AccessibleName: "Keep", Disabled: true, Size: size));
            using var marks = new Fixture(circle);
            marks.Frame();
            marks.Click(40, 40);
            var node = marks.Elements.Single().Node;
            check(node is { Name: "Keep", Enabled: false } && state.Value && node.Bounds.Height == box &&
                marks.Filters.Count == 0 && node.Bounds.Width == box, "Circular disabled checkbox size " + size);
            using var empty = Glass.Switch("", state.Binding, new(Name: "notice", AccessibleName: "Notify", Size: size));
            using var switches = new Fixture(empty);
            switches.Frame();
            var bare = switches.Elements.Single().Node;
            check(bare.Name == "Notify" && bare.Bounds.Height == track && bare.Bounds.Width == width,
                "Switch geometry without a visible label " + size);
        }

        foreach (int hz in new[] { 30, 60, 100, 120, 144 })
        {
            var position = new UiState<float>(25);
            using var slider = Glass.Slider("Position",position.Binding);
            using var view = new Fixture(slider);
            view.Frame();
            var track = view.Elements.Single().Node.Bounds;
            var mid = track.Y + track.Height/2;
            var x = track.X + 10 + .25f*(track.Width-20);
            view.Pointer(x,mid);
            int up = (int)Math.Round(hz / 12.0);
            view.Hold(x,mid,up,delta: 1f/hz);
            float rising = view.Filters.Single()[0].W;
            view.Hold(x+30,mid,(int)Math.Round(hz*.2)-up,delta: 1f/hz);
            float lifted = view.Filters.Single()[0].W;
            check(rising > 8 && lifted > rising && position.Value > 25,
                $"The macOS slider thumb grows while the value follows the drag at {hz} Hz ({rising:F3} → {lifted:F3}, value {position.Value:F2})");
            view.Release(x+30,mid);
            view.Tick(3);
            check(view.Filters.Single()[0].W < lifted, "The macOS slider thumb settles progressively after release");
            view.Tick(12);
            bool settled = view.Filters.Count == 0;
            for (int i=0; i<hz; ++i)
            {
                view.Frame(delta: 1f/hz);
                settled &= view.Filters.Count == 0;
            }
            check(settled, $"The settled slider never reopens its lens at {hz} Hz");
            view.Reduced = true;
            view.Pointer(x,mid);
            view.Hold(x,mid,2);
            view.Release(x,mid);
            check(view.Filters.Count == 0, "Reduced motion removes the slider release animation");
        }

        var level = new UiState<float>(40);
        using var range = Glass.RangeSlider("Mix", level.Binding, new(Maximum: 80, Step: 2, Width: 320));
        using var volume = new Fixture(range);
        volume.Frame();
        volume.Key(UiKey.Tab);
        volume.Key(UiKey.UpArrow);
        check(level.Value == 42 && volume.Elements.Single().Node.Role == UiAccessibilityRole.Slider, "Range arrow advances one step");
        volume.Key(UiKey.UpArrow, false);
        volume.Key(UiKey.PageUp);
        check(level.Value == 50, $"Range Page Up advances ten percent {level.Value}");
        volume.Key(UiKey.PageUp, false);
        volume.Key(UiKey.End);
        volume.Key(UiKey.End, false);
        check(level.Value == 80, "End reaches the maximum");
        volume.Pointer(110, 72);
        volume.Hold(190, 72, 6);
        check(level.Value == 40 && volume.Filters.Count == 1, $"Pressing the track jumps and dragging moves a liquid lens {level.Value} {volume.Filters.Count}");
        volume.Release(190, 72);
        volume.Pointer(65, 72, true);
        volume.Hold(65, 180, 3, true);
        volume.Release(65, 180, true);
        check(level.Value == 40, "Cancelled touch restores the pre-gesture range");
        volume.Tick(90);
        check(volume.Filters.Count == 0, "Frost at rest needs no snapshot");
        foreach (var (size, height) in new[] { (GlassSize.Small, 8), (GlassSize.Medium, 12), (GlassSize.Large, 18), (GlassSize.ExtraLarge, 26) })
        {
            var brightness = new UiState<float>(50);
            using var tint = Glass.RangeSlider("", brightness.Binding, new(Size: size, Name: "light", AccessibleName: "Output",
                ShowValue: false, RestFrost: .3f, LensScale: .65f, Refraction: 39, Magnification: .08f, Dispersion: .07f));
            using var rangeScreen = new Fixture(tint);
            rangeScreen.Frame();
            var resting = rangeScreen.Filters.Single();
            float unit = height / 32f;
            check(Math.Abs(resting[0].W - 34 * unit) < .01f && resting[2].W == .3f && resting[10].Z == 0 &&
                Math.Abs(resting[16].Z - .049f) < .0001f && rangeScreen.Elements.Single().Node.Name == "Output",
                "Resting slider lens at track size " + height);
            rangeScreen.Pointer(222, 38);
            rangeScreen.Hold(222, 38, 110);
            var held = rangeScreen.Filters.Single();
            check(Math.Abs(held[0].W - 60 * .65f * unit) < .01f && Math.Abs(held[10].Y - unit * .65f * 39) < .01f &&
                held[2].W < .0001f && Math.Abs(held[10].Z - .08f) < .0001f,
                "Held slider optical scale at track size " + height);
        }
        var fine = new UiState<float>(.0003f);
        using var precise = Glass.RangeSlider("Fine", fine.Binding, new(Minimum: .0001f, Maximum: .001f, Step: .0002f));
        using var precision = new Fixture(precise);
        precision.Frame();
        precision.Key(UiKey.Tab);
        precision.Key(UiKey.RightArrow);
        precision.Key(UiKey.RightArrow, false);
        check(Math.Abs(fine.Value - .0005f) < 1e-9f, "A slider keeps a small fractional step relative to its minimum");
        precision.Key(UiKey.End);
        check(fine.Value == .001f, "An off-step endpoint remains reachable");
        using var roll = new GlassCounter(() => level.Value, "000");
        using var count = new Fixture(roll);
        count.Frame();
        var counterHeight = count.Elements.Single().Node.Bounds.Height;
        check(MathF.Abs(counterHeight - 24 * 1.24f) < .001f, "The counter reserves its typography line height independently of the digit bitmap");
        level.Value = 56;
        count.Frame();
        check(count.Elements.Single().Node.Name == "056" && count.Elements.Single().Node.Bounds.Height == counterHeight,
            "Digit transitions expose the formatted value immediately without resizing the line");
    }

    private static void Slide(Action<bool, string> check)
    {
        int calls = 0, failures = 0;
        var job = new TaskCompletionSource();
        using var slide = Glass.SlideToConfirm("Unlock", () => { calls++; return job.Task; },
            new("Unlocking", "Ready", "Again", ResetAfter: 600), _ => failures++);
        using var screen = new Fixture(slide);
        screen.Frame();
        screen.Pointer(223, 55);
        screen.Hold(350, 55, 5);
        screen.Release(350, 55);
        check(calls == 0, "A press outside the thumb cannot confirm");
        screen.Pointer(54, 55, true);
        screen.Hold(56, 105, 2, true);
        screen.Release(340, 105, true);
        check(calls == 0, "Vertical pan over the thumb cancels confirmation");
        screen.Pointer(54, 55);
        screen.Hold(225, 55, 15);
        screen.Release(225, 55);
        check(calls == 0, "Releasing short of the threshold springs home");
        screen.Tick(40);
        screen.Pointer(54, 55);
        screen.Hold(334, 55, 2);
        check(calls == 0 && !screen.Elements.Single().Node.Enabled, "The pointer commits before the moving thumb lands");
        screen.Hold(334, 55, 18);
        check(calls == 1, "A landed thumb confirms even before release");
        screen.Release(334, 55);
        screen.Key(UiKey.End);
        screen.Key(UiKey.End, false);
        check(calls == 1 && screen.Elements.Single().Node is { Busy: true, Enabled: false },
            "Pending slide is locked and cannot double-activate");
        job.SetException(new InvalidOperationException());
        screen.Tick(45);
        check(failures == 1, "An unsuccessful slide reopens exactly once");
        job = new();
        screen.Pointer(54, 55);
        screen.Hold(201, 55);
        screen.Release(201, 55);
        check(calls == 1, "A flick does not run the action ahead of its thumb");
        screen.Tick(24);
        check(calls == 2, "A quick flick past the midpoint confirms");
        job.SetResult();
        screen.Frame();
        check(screen.Elements.Single().Node is { Busy: false, Enabled: false }, "Successful slide stays locked");
        screen.Tick(40);
        check(!screen.Elements.Single().Node.Enabled, "The slide stays locked while its track reopens");
        screen.Tick(30);
        check(screen.Elements.Single().Node.Enabled, "Timed reset reopens a slide");
        using var hold = Glass.SlideToConfirm("Hold", () => calls++);
        using var keys = new Fixture(hold);
        keys.Frame();
        keys.Key(UiKey.Tab);
        keys.Key(UiKey.Enter);
        keys.Tick(25);
        keys.Key(UiKey.Enter, false);
        keys.Tick(45);
        check(calls == 2, "Releasing Enter early cancels a slide");
        keys.Key(UiKey.Space);
        keys.Tick(77);
        check(calls == 3, "Space confirms a slide after the hold interval");
        using var nav = Glass.SlideToConfirm("Keys", () => calls++);
        using var arrows = new Fixture(nav);
        arrows.Frame();
        arrows.Tap(UiKey.Tab);
        double Percent() => arrows.Elements.Single().Node.Range!.Value.Value;
        arrows.Tap(UiKey.PageUp);
        arrows.Tap(UiKey.UpArrow);
        arrows.Tap(UiKey.RightArrow);
        arrows.Tick(40);
        check(Percent() == 45, "Page and arrow increments compose without running the action");
        arrows.Tap(UiKey.PageDown);
        arrows.Tap(UiKey.DownArrow);
        arrows.Tick(40);
        check(Percent() == 10, "PageDown and DownArrow decrease the confirmation amount");
        arrows.Tap(UiKey.Home);
        arrows.Tick(40);
        check(Percent() == 0 && calls == 3, "Home cancels partial keyboard input");
        arrows.Tap(UiKey.End);
        check(Percent() < 100 && calls == 3, "The accessible percentage follows the thumb, not the committed target");
        arrows.Tick(40);
        check(Percent() == 100 && calls == 4, "End commits and the action runs once on arrival");

        foreach (var (size, height) in new[] { (GlassSize.Small, 40), (GlassSize.Medium, 48),
            (GlassSize.Large, 56), (GlassSize.ExtraLarge, 96) })
        {
            using var control = Glass.SlideToConfirm("Size", () => calls++, new(Size: size, Mirror: true, Fill: false));
            using var sized = new Fixture(control);
            sized.Frame();
            var bounds = sized.Elements.Single().Node.Bounds;
            sized.Pointer(bounds.X + height / 2, bounds.Y + height / 2, true);
            sized.Hold(bounds.X + height / 2, bounds.Y + height / 2, 5, true);
            check(bounds.Height == height && sized.Filters.Single()[18].W > 0, $"Bare {size} uses its own reflection reach");
        }
        using var disabled = Glass.SlideToConfirm("No", () => calls++, new(Disabled: true));
        using var inert = new Fixture(disabled);
        inert.Frame();
        inert.Pointer(54, 55);
        inert.Hold(332, 55, 40);
        inert.Release(332, 55);
        check(calls == 4 && !inert.Elements.Single().Node.Enabled, "A disabled slide cannot confirm");
        int interrupted = 0;
        using var guarded = Glass.SlideToConfirm("Share", () => interrupted++);
        using var pending = new Fixture(guarded);
        pending.Frame();
        pending.Pointer(54, 55);
        pending.Hold(334, 55, 2);
        check(interrupted == 0 && !pending.Elements.Single().Node.Enabled, "A committed gesture waits for the moving thumb before confirming");
        pending.Disabled = true;
        pending.Hold(334, 55, 22);
        pending.Release(334, 55);
        pending.Disabled = false;
        pending.Tick(40);
        check(interrupted == 0 && pending.Elements.Single().Node.Enabled,
            "Disabling the parent before arrival cancels a pending slide without calling its action");
        pending.Pointer(54, 55);
        pending.Hold(334, 55, 24);
        pending.Release(334, 55);
        check(interrupted == 1, "A fresh gesture works after the parent is re-enabled");
    }

    private static void Menus(Action<bool, string> check)
    {
        var chosen = new UiState<string?>(null);
        GlassOption[] options = [new("a", "Alpha"), new("b", "Bravo", true), new("c", "Charlie"), new("d", "Delta")];
        var open = new UiState<bool>(false);
        using (var standard = Glass.Select("Delivery", chosen.Binding, options,
            new(Placeholder: "Choose", Open: open.Binding)))
        using (var listBox = new Fixture(standard) { Reduced = true })
        {
            listBox.Frame();
            UiAccessibilityNode Field() => listBox.Elements.Single(e => e.Node.Role == UiAccessibilityRole.ComboBox).Node;
            var bounds = Field().Bounds;
            check(bounds.Y == 30 && bounds.Height == 24 && string.IsNullOrEmpty(Field().Value) && listBox.Filters.Count == 0,
                $"The default Select presents an empty selection as a regular pop-up button ({bounds}, value '{Field().Value}', filters {listBox.Filters.Count})");
            listBox.Click(bounds.X + 20, bounds.Y + 12);
            listBox.Tick(2);
            check(open.Value && listBox.Elements.Count(e => e.Node.Role == UiAccessibilityRole.Option) == 4,
                "The regular pop-up publishes all choices");
            var option = listBox.Elements.Single(e => e.Node.Role == UiAccessibilityRole.Option && e.Node.Name == "Charlie").Node;
            listBox.Click(option.Bounds.X + 8, option.Bounds.Y + option.Bounds.Height / 2);
            listBox.Tick(2);
            check(chosen.Value == "c" && !open.Value && Field().Value == "Charlie",
                "A regular selection commits the value and closes the menu");
            chosen.Value = null;
        }
        using (var disabled = Glass.Select("Delivery", chosen.Binding, options, new(Disabled: true, Open: open.Binding)))
        using (var locked = new Fixture(disabled))
        {
            locked.Frame();
            var field = locked.Elements.Single(e => e.Node.Role == UiAccessibilityRole.ComboBox).Node;
            locked.Click(field.Bounds.X + 12, field.Bounds.Y + 12);
            check(!field.Enabled && !open.Value && chosen.Value == null, "A disabled Select ignores activation");
        }
        using var select = Glass.Select("Delivery", chosen.Binding, options, new(Placeholder: "Choose", Open: open.Binding,
            Placement: new(Align: GlassAlignment.Start)));
        using var list = new Fixture(select);
        list.Frame();
        var initial = list.Elements.Single().Node.Bounds;
        check(initial.Y == 58 && initial.Height == 48, "A floating select with custom placement reserves a title above its 48-unit trigger");
        using (var label = new UiLabel("Delivery", select))
        {
            list.Tick(2);
            var labeled = list.Elements.Single().Node;
            check(labeled.Name == "Delivery" && labeled.Bounds.Y == 30 && labeled.Bounds.Height == initial.Height,
                "A linked label replaces the built-in title and preserves the accessible name");
        }
        list.Tick(2);
        check(list.Elements.Single().Node.Bounds == initial, "Detaching the external label restores the built-in title");
        list.Click(initial.X + 30, initial.Y + initial.Height / 2);
        list.Tick(2);
        check(list.Filters.Count == 1 && list.Filters[0][4].Y > 0 && list.Filters[0][4].W < initial.Height / 2
            && list.Filters[0][5].Y < 4, "Select starts with one small lens at its facing edge, without swelling the opposite edge");
        list.Tick(6);
        check(list.Filters.Count == 1 && list.Filters[0][4].Y > initial.Height / 2 && list.Filters[0][5].Y > 4,
            "Select grows into a joined panel before the glass separates");
        list.Tick(16);
        check(open.Value && list.Elements.Count(e => e.Node.Role == UiAccessibilityRole.ListBox) == 1 &&
            list.Elements.Count(e => e.Node.Role == UiAccessibilityRole.Option) == 4, "Select has four listbox rows");
        list.Tick(20);
        check(list.Filters.Count == 2 && list.Filters.All(filter => filter[4].Z == 0),
            "Fully opened select uses separate glass for the popup and its trigger");
        check(list.Filters.Any(panel => panel[10].W == 10.25f && panel[12] is { X: 0, Y: .89f, Z: 1.15f, W: 1.5f }
            && panel[14].X == .3f && panel[16] is { X: .7f, Y: 12, Z: 0 }),
            "The popup shares the frosted pane profile, including a stronger rim and sharper center");
        string ActiveOption() => list.Elements.Single(e => e.Node.Role == UiAccessibilityRole.Option && e.Node.Focused).Node.Name;
        check(ActiveOption() == "Alpha", "A pointer-opened listbox immediately highlights its first option");
        list.Tap(UiKey.UpArrow);
        check(ActiveOption() == "Delta", "Up from the first option wraps to the last enabled option");
        list.Tap(UiKey.DownArrow);
        check(ActiveOption() == "Alpha", "Down from the last option wraps to the first enabled option");
        list.Tap(UiKey.Home);
        list.Tap(UiKey.DownArrow);
        list.Tap(UiKey.Enter);
        check(chosen.Value == "c" && !open.Value, "Down skips a disabled option, Enter commits and closes");
        list.Tick(36);
        check(list.Filters.Count == 1 && list.Elements.Single().Node is { Role: UiAccessibilityRole.ComboBox, Focused: true, Value: "Charlie" },
            "Select restores focus and value and removes the popup");
        list.Tap(UiKey.Enter);
        check(list.Filters.Count == 2 && list.Filters.All(p => p[4].Z == 0),
            "Opening by key immediately draws the detached popup and trigger");
        list.Type("d");
        list.Tap(UiKey.Enter);
        check(chosen.Value == "d", "Select supports type-ahead");
        open.Value = true;
        list.Frame();
        list.Tap(UiKey.Home);
        list.Tap(UiKey.Escape);
        check(list.Filters.Count == 1 && list.Filters[0][4].Z == 0, "Escape leaves no stretching lens");
        check(!open.Value && chosen.Value == "d", "Escape does not commit the highlight");

        var starred = new UiState<bool>(false);
        var selected = new List<string>();
        var state = new UiState<string?>("one");
        UiMenuRadioGroup group = new("Sort", state.Binding);
        GlassMenuItem[] rows = [GlassMenuItem.Check("star","Favorite",starred.Binding),
            GlassMenuItem.Submenu("sub","Folder",new("draft","Drafts"),new("docs","Documents")),
            GlassMenuItem.Separator("line"),GlassMenuItem.Radio("one","Name",group, closeOnSelect: true),GlassMenuItem.Radio("two","Date",group)];
        using var menu = Glass.Menu("Tools", rows, selected.Add, new(Open: open.Binding));
        using var fly = new Fixture(menu);
        fly.Frame();
        var tools = fly.Elements.Single().Node.Bounds;
        float tx = tools.X + tools.Width / 2, ty = tools.Y + tools.Height / 2;
        fly.Click(tx, ty);
        fly.Tick(55);
        string? ActiveItem() => fly.Elements
            .Where(e => e.Node.Role == UiAccessibilityRole.MenuItem && e.Node.Focused)
            .Select(e => e.Node.Name).SingleOrDefault();
        check(open.Value && ActiveItem() == null, "A pointer opens the tools menu without choosing a row");
        fly.Tap(UiKey.DownArrow);
        check(ActiveItem() == "Favorite", "The first Down after a pointer open starts on the first enabled menu item");
        fly.Tap(UiKey.UpArrow);
        check(ActiveItem() == "Date", "Up from the first row wraps to the last item");
        var hover = fly.Elements.Single(e => e.Node.Name == "Favorite").Node.Bounds;
        fly.Hover(hover.X + 8, hover.Y + 8);
        check(ActiveItem() == "Favorite", "Pointer movement takes over from keyboard navigation");
        fly.Frame();
        check(ActiveItem() == null, "Leaving a menu releases the highlighted command");
        fly.Tap(UiKey.UpArrow);
        check(ActiveItem() == "Date", "After pointer leave Up starts on the last item");
        fly.Click(595, 510);
        bool continuous = !open.Value && fly.Filters.Count == 1;
        for (var frame = 0; frame < 45; frame++)
        {
            fly.Frame();
            continuous &= fly.Filters.Count == 1;
        }
        check(continuous, "Exactly one lens stays visible through all 45 frames of the menu return");
        fly.Click(tx, ty);
        fly.Tick(8);
        fly.Click(595, 510);
        fly.Tick(3);
        fly.Click(tx, ty);
        fly.Tick(32);
        check(open.Value && fly.Filters.Count == 1, "A second click reverses the closing motion without a duplicate trigger");
        fly.Tap(UiKey.Escape);
        check(!open.Value && fly.Filters.Count == 1, "Escape immediately restores the menu trigger");
        fly.Tap(UiKey.Enter);
        fly.Frame();
        check(ActiveItem() == "Favorite", "Keyboard opening immediately focuses the first menu item");
        fly.Tap(UiKey.Home);
        fly.Tap(UiKey.Space);
        check(open.Value && starred.Value && selected.SequenceEqual(["star"]), "Menu checkboxes can keep the popup open");
        fly.Tap(UiKey.DownArrow);
        fly.Tap(UiKey.RightArrow);
        check(fly.Elements.Count(e => e.Node.Role == UiAccessibilityRole.Menu) == 2, "Right opens an accessible submenu");
        fly.Tap(UiKey.LeftArrow);
        check(fly.Elements.Count(e => e.Node.Role == UiAccessibilityRole.Menu) == 1 && open.Value, "Left returns to the parent");
        fly.Tap(UiKey.End);
        fly.Tap(UiKey.Enter);
        check(open.Value && state.Value == "two", "Radio options update the group without closing the menu by default");
        fly.Tap(UiKey.UpArrow);
        fly.Tap(UiKey.Enter);
        check(!open.Value && state.Value == "one", "Close-on-select radio options can explicitly dismiss the menu");
        open.Value = true;
        fly.Tick(5);
        var folder = fly.Elements.Single(e => e.Node is { Name: "Folder", Role: UiAccessibilityRole.MenuItem }).Node.Bounds;
        fly.Click(folder.X + 9, folder.Y + 9, touch: true);
        fly.LiftTouch();
        check(fly.Elements.Any(e => e.Node.Name == "Drafts"),
            "Lifting a finger off the canvas does not start the submenu hover timeout");
        var drafts = fly.Elements.Single(e => e.Node.Name == "Drafts").Node.Bounds;
        fly.Click(drafts.X + 9, drafts.Y + 9, touch: true);
        check(!open.Value && selected.Last() == "draft", "Touch can select an item after the hover delay");
        using var dropdown = Glass.DropdownMenu("Edit", [new("cut","Cut",true),new("copy","Copy"),
            new("remove","Remove",Destructive:true)], selected.Add,
            new(Placement: new(Over: GlassOver.Center), Open: open.Binding, Appearance: new(ReducedMotion: true)));
        using var panel = new Fixture(dropdown);
        panel.Frame();
        panel.Click(62, 54);
        panel.Frame();
        check(open.Value && panel.Filters.Count == 1, "Reduced motion immediately replaces the trigger with the dropdown");
        check(!panel.Elements.Any(x => x.Node is { Role: UiAccessibilityRole.MenuItem, Focused: true }),
            "A dropdown starts without a roving highlight when opened with a pointer");
        panel.Tap(UiKey.DownArrow);
        check(panel.Elements.Single(x => x.Node is { Role: UiAccessibilityRole.MenuItem, Focused: true }).Node.Name == "Copy",
            "Down enters a pointer-opened dropdown at its first enabled row");
        panel.Tap(UiKey.Home);
        panel.Tap(UiKey.Enter);
        check(!open.Value && selected.Last() == "copy", "Disabled menu items cannot be invoked");
        panel.Click(62, 54);
        panel.Click(590, 510);
        check(!open.Value, "Press outside dismisses the dropdown");

        var split = Glass.DropdownMenu("Options", [new("all", "All updates")], options:
            new(Open: open.Binding, Trigger: new(GlassSize.Large, Icon: GlassIcons.ChevronDown, IconOnly: true)));
        int count = 0;
        using var follows = Glass.ButtonGroup("Updates", [new("follow", "Follow", OnClick: () => count++),
            GlassGroupItem.Separator("split"), GlassGroupItem.Content("more", split)],
            options: new(Size: GlassSize.Large, Appearance: new(GlassMaterial.Tinted)));
        using var toolbar = new Fixture(follows) { Layout = true };
        toolbar.Tick(2);
        var groupWidth = toolbar.Filters.Single()[0].Z * 2;
        var optionsBox = toolbar.Elements.Single(e => e.Node.Name == "Options").Node.Bounds;
        toolbar.Click(optionsBox.X + 12, optionsBox.Y + 20);
        toolbar.Tick(4);
        check(open.Value && toolbar.Filters.Count == 1 && toolbar.Filters[0][4].W > 0 &&
              Math.Abs(toolbar.Filters[0][0].Z * 2 - groupWidth) < 4 && groupWidth > optionsBox.Width + 24,
            "A menu embedded in a solid group stretches from the entire group without a second lens");
        toolbar.Tap(UiKey.Escape);
        toolbar.Click(50, 54);
        check(count == 1 && !open.Value && toolbar.Filters.Count == 1,
            "A shared surface does not turn adjacent buttons into menu triggers");
    }

    private static void Placement(Action<bool, string> check)
    {
        static bool Near(float a, float b) => Math.Abs(a - b) < .05f;
        foreach (var side in new[] { GlassSide.Top, GlassSide.Bottom, GlassSide.Left, GlassSide.Right })
        {
            using var widget = Glass.Menu("Share", [new("copy", "Copy")],
                options: new(Placement: new(side), DefaultOpen: true));
            using var view = new Fixture(widget) { Reduced = true, Origin = new(292, 300) };
            view.Tick(2);
            var button = view.Elements.Single(e => e.Node.Role == UiAccessibilityRole.Button).Node.Bounds;
            var panel = view.Elements.Single(e => e.Node.Role == UiAccessibilityRole.Menu).Node.Bounds;
            var gap = side switch
            {
                GlassSide.Top => button.Y - panel.Y - panel.Height,
                GlassSide.Bottom => panel.Y - button.Y - button.Height,
                GlassSide.Left => button.X - panel.X - panel.Width,
                _ => panel.X - button.X - button.Width
            };
            check(Near(gap, 8), $"The {side} menu observes the eight-unit offset");
        }

        var value = new UiState<string?>("b");
        var open = new UiState<bool>(false);
        using var select = Glass.Select("Size", value.Binding, [new("a", "Small"), new("b", "Large")],
            new(Placeholder: "Choose", Width: 200, Name: "size", Open: open.Binding, Placement: new(Align: GlassAlignment.Start)));
        using var list = new Fixture(select) { Reduced = true, Origin = new(250, 545) };
        list.Frame();
        var trigger = list.Elements.Single().Node.Bounds;
        list.Click(trigger.X + 20, trigger.Y + 15);
        list.Tick(2);
        var choices = list.Elements.Single(e => e.Node.Role == UiAccessibilityRole.ListBox).Node.Bounds;
        check(Near(choices.Width, trigger.Width) && Near(choices.X, trigger.X) &&
            Near(trigger.Y - choices.Y - choices.Height, 12), "Near the bottom Select flips up, matches width and keeps the 12-unit gap");
        list.Tap(UiKey.Escape);
        value.Value = null;
        list.Tick(2);
        check(list.Elements.Single().Node.Value == "Choose", "An external reset clears the selection and restores the placeholder");

        foreach (var over in new[] { GlassOver.Center, GlassOver.Edge })
        {
            using var overMenu = Glass.DropdownMenu("Tools", [new("setting", "Settings")],
                options: new(DefaultOpen: true, Placement: new(Align: GlassAlignment.End, Offset: 5, Over: over)));
            using var dropdown = new Fixture(overMenu) { Reduced = true, Origin = new(285, 274) };
            dropdown.Tick(2);
            var a = dropdown.Elements.Single(e => e.Node.Role == UiAccessibilityRole.Button).Node.Bounds;
            var p = dropdown.Elements.Single(e => e.Node.Role == UiAccessibilityRole.Menu).Node.Bounds;
            check(Near(a.X + a.Width, p.X + p.Width) && Near(p.Y - a.Y, 5 + (over == GlassOver.Center ? (a.Height - p.Height) / 2 : 0)),
                $"The {over} dropdown aligns the end edge and applies the explicit offset after overlap");
        }
    }

    private readonly struct TestGlyph : IUiButtonIcon
    {
        public static void Paint(UiControlContext c, UiRect r, UiColor ink, UiButtonInteraction hit)
            => c.Circle(new(r.X + 8, r.Y + 8), 5, ink);
    }

    private static void Groups(Action<bool, string> check)
    {
        var icon = UiMenuIcon.Create<TestGlyph, TestGlyph>();
        GlassGroupItem[] items = [new("back","Back",icon,Reveal:true),new("stop","Stop",Disabled:true),
            GlassGroupItem.Separator("rule"),new("more","More",Kind:GlassGroupKind.Link)];
        var clicks = new List<string>();
        bool busy = true;
        int taps = 0;
        using var map = Glass.ButtonGroup("Map", [new("zoom", "Zoom in", icon, DisabledWhen: () => busy, IconOnly: true)],
            _ => taps++);
        using var tools = new Fixture(map);
        tools.Frame();
        tools.Click(51, 50);
        check(taps == 0 && tools.Elements.Single(e => e.Node.Name == "Zoom in").Node is { Enabled: false, Bounds.Width: 32 }
            && tools.Elements.Any(e => e.Node.Role == UiAccessibilityRole.Toolbar && e.Node.Bounds is { Width: 40, Height: 40 }),
            "The disabled icon in a group keeps its accessible name and compact width");
        busy = false;
        tools.Frame();
        tools.Click(51, 50);
        check(taps == 1, "A newly enabled icon accepts a click");
        using var group = Glass.ButtonGroup("Files", items, clicks.Add);
        using var screen = new Fixture(group);
        screen.Frame();
        check(screen.Elements.Any(e => e.Node.Role == UiAccessibilityRole.Toolbar) &&
            screen.Elements.Any(e => e.Node.Role == UiAccessibilityRole.Separator), "A toolbar owns its separator");
        screen.Tap(UiKey.Tab);
        screen.Tick(22);
        check(screen.Elements.Single(e => e.Node.Name == "Back").Node.Bounds.Width > 40,
            "Keyboard focus reveals the word beside its icon");
        screen.Tap(UiKey.RightArrow);
        screen.Tap(UiKey.Enter);
        check(clicks.Count == 0 && screen.Elements.Single(e => e.Node.Name == "Stop").Node is { Enabled: false, Focused: true },
            "Arrow focus can reach a disabled member without invoking it");
        screen.Tap(UiKey.End);
        screen.Tap(UiKey.Enter);
        screen.Tap(UiKey.RightArrow);
        screen.Tap(UiKey.Space);
        check(clicks.SequenceEqual(["more", "back"]), "End reaches the last action and navigation wraps");
        using var vertical = Glass.ButtonGroup("Stack", items, clicks.Add, new(Vertical: true, Loop: false));
        using var stack = new Fixture(vertical);
        stack.Frame();
        stack.Tap(UiKey.Tab);
        stack.Tap(UiKey.End);
        stack.Tap(UiKey.DownArrow);
        check(stack.Elements.Single(e => e.Node.Focused).Node.Role == UiAccessibilityRole.Link, "Vertical group can stop at its last link");
        using var touch = Glass.ButtonGroup("Touch", items, clicks.Add);
        using var area = new Fixture(touch);
        area.Frame();
        area.Click(45, 50, true);
        area.Tick(33);
        check(area.Elements.Single(e => e.Node.Name == "Back").Node.Bounds.Width > 40, "A touch reveal lingers after release");
        area.Tick(72);
        check(area.Elements.Single(e => e.Node.Name == "Back").Node.Bounds.Width == 32, "Revealed text retracts on its own");
    }

    private static void Dialogs(Action<bool, string> check)
    {
        var controller = new GlassDialogController();
        var job = new TaskCompletionSource();
        var changes = new List<GlassDialogResult>();
        controller.Changed += (_, result) => changes.Add(result);
        GlassDialogAction[] actions = [new("Cancel", Value: "cancel"), new("Send", GlassActionStyle.Primary, "yes", Run: () => job.Task)];
        using var dialog = Glass.Dialog("Open", "Share", actions, new(Description: "Send a copy", InitialFocus: 1,
            Shortcut: UiKey.K, Inline: true, InlineBounds: () => new(0, 0, 360, 500)), controller: controller);
        using var screen = new Fixture(dialog);
        screen.Frame();
        screen.Key(UiKey.K, true, KeyModifiers.Ctrl);
        screen.Tick(16);
        var peak = screen.Elements.Single(e => e.Node.Role == UiAccessibilityRole.Dialog).Node.Bounds;
        check(peak is { Width: > 328 and < 331, X: > 14 and < 16 }, $"An opening dialog overshoots inside its safe margin ({peak})");
        screen.Tick(30);
        check(controller.IsOpen && changes.Single().Reason == GlassDialogReason.Shortcut &&
            screen.Elements.Any(e => e.Node is { Role: UiAccessibilityRole.Dialog, Name: "Share" } && e.Node.Bounds is { Width: 328, X: 16 }),
            "A shortcut opens the named dialog inside its local viewport");
        check(screen.Elements.Single(e => e.Node.Focused).Node.Name == "Send", "Dialog can focus a specific action initially");
        screen.Tap(UiKey.Tab);
        check(screen.Elements.Single(e => e.Node.Focused).Node.Name == "Cancel", "Tab wraps inside the modal");
        screen.Tap(UiKey.Tab);
        screen.Tap(UiKey.Enter);
        screen.Tick(3);
        screen.Tap(UiKey.Escape);
        check(controller.IsOpen && screen.Elements.Any(e => e.Node.Busy), "Pending dialog action prevents dismissal");
        job.SetResult();
        screen.Tick(4);
        check(!controller.IsOpen && changes.Last() == new GlassDialogResult(GlassDialogReason.Action, "yes"),
            "Asynchronous action returns its value when settled");
        screen.Tick(16);
        var answer = controller.ShowAsync();
        screen.Tick(3);
        screen.Tap(UiKey.Escape);
        check(answer.IsCompletedSuccessfully && answer.Result.Reason == GlassDialogReason.Escape,
            "Programmatic confirmation reports dismissal reason");
        var again = controller.ShowAsync();
        screen.Tick(4);
        check(controller.IsOpen && screen.Elements.Count(e => e.Node.Role == UiAccessibilityRole.Dialog) == 1,
            "Reopening a closing sheet keeps exactly one active dialog");
        screen.Key(UiKey.Period, true, KeyModifiers.Ctrl | KeyModifiers.Super);
        screen.Key(UiKey.Period, false, KeyModifiers.Super);
        check(again.IsCompletedSuccessfully && again.Result.Reason == GlassDialogReason.Escape,
            "Command-Period cancels the top dialog including the browser's synthesized Ctrl bit");
        using var alert = Glass.Dialog("Erase", "Are you sure?", [new("Keep"), new("Delete", GlassActionStyle.Destructive)],
            new(Alert: true, DefaultOpen: true));
        using var warning = new Fixture(alert);
        warning.Tick(8);
        warning.Click(44, 100);
        check(warning.Elements.Any(e => e.Node.Role == UiAccessibilityRole.AlertDialog), "Click outside an alert does not dismiss it");
        warning.Tap(UiKey.Escape);
        warning.Tick(3);
        check(!warning.Elements.Any(e => e.Node.Role == UiAccessibilityRole.AlertDialog), "Escape can still dismiss an alert");
        int attempts = 0;
        bool valid = false;
        int submissions = 0;
        using var guard = Glass.Dialog("Edit", "Draft", [
            new("Close"), new("Publish", OnClick: () => submissions++, Submit: true)
        ], new(DefaultOpen: true, Dismissible: false, CanSubmit: () => valid, OnDismissAttempt: _ => attempts++));
        using var form = new Fixture(guard);
        form.Tick(4);
        form.Tap(UiKey.Escape);
        form.Click(30, 180);
        check(attempts == 2 && form.Elements.Any(e => e.Node.Role == UiAccessibilityRole.Dialog),
            "An unsaved form can explain why dismissal was refused");
        var publish = form.Elements.Single(e => e.Node.Name == "Publish").Node;
        check(!publish.Enabled && form.Elements.Single(e => e.Node.Name == "Close").Node.Enabled,
            "Validation disables only submit actions in the accessibility tree");
        form.Click(publish.Bounds.X + 5, publish.Bounds.Y + 5);
        check(submissions == 0, "An invalid form rejects pointer submission");
        valid = true;
        form.Tick(12);
        publish = form.Elements.Single(e => e.Node.Name == "Publish").Node;
        check(publish.Enabled, "Submit becomes available when the validator accepts the form");
        form.Click(publish.Bounds.X + 5, publish.Bounds.Y + 5);
        check(submissions == 1, "A newly valid form submits exactly once");
        var open = new UiState<bool>(false);
        string trigger = "Options";
        using var popover = Glass.Popover(trigger, "Export", [new("Done"), new("Print", OnClick: () => trigger = "Print")],
            new(Open: open.Binding, Description: "Choose a format", Stack: true, ReadTrigger: () => trigger));
        using var pop = new Fixture(popover);
        pop.Frame();
        pop.Tap(UiKey.Tab);
        pop.Tap(UiKey.Enter);
        pop.Tick(25);
        check(open.Value && pop.Filters.Count == 1 && pop.Elements.Any(e => e.Node is { Name: "Done", Focused: true }),
            "Popover unfolds and moves focus to its first action");
        check(pop.Elements.Single(e => e.Node.Name == "Done").Node.Bounds.Y < pop.Elements.Single(e => e.Node.Name == "Print").Node.Bounds.Y,
            "Popover rows stay in declaration and keyboard order");
        pop.Tap(UiKey.Escape);
        pop.Tick(55);
        check(!open.Value && pop.Elements.Single().Node is { Name: "Options", Focused: true }, "Popover restores trigger focus");
        pop.Tap(UiKey.Enter);
        pop.Tick(25);
        pop.Tap(UiKey.Tab);
        pop.Tap(UiKey.Enter);
        pop.Tick(50);
        check(trigger == "Print" && pop.Elements.Single().Node is { Name: "Print", Focused: true },
            "Choosing a popover row refreshes the trigger label and restores focus");
    }

    private static void InputRow(Action<bool, string> check)
    {
        foreach (var (width, reduced, touch) in new[] { (448, false, false), (447, false, true), (320, false, false), (288, true, true) })
        {
            var field = new GlassInputController();
            int attempts = 0;
            var email = Glass.Input("Email", options: new(GlassSize.Large, Width: 448, StartIcon: GlassIcons.Mail,
                Required: true, Type: GlassInputKind.Email, MissingMessage: "Required"), controller: field);
            var submit = Glass.Button("Subscribe", () => { attempts++; field.Validate(); }, new(GlassSize.Large));
            using var row = Dux.SizedBox(Glass.InputWithAction(email, submit), width: width);
            using var view = new Fixture(row) { Reduced = reduced, Layout = true };
            UiRect Button() => view.Elements.Single(e => e.Node.Name == "Subscribe").Node.Bounds;
            UiRect Editor() => view.Elements.Single(e => e.Node.Role == UiAccessibilityRole.Edit).Node.Bounds;
            view.Tick(3);
            var before = Button();
            var editor = Editor();
            bool narrow = width < 448;
            check(narrow ? before.Y >= editor.Y + editor.Height + 8 : Math.Abs(before.Y - editor.Y) < .1f,
                $"Input and submit share a row only if there is room at {width}px");
            view.Click(before.X + 12, before.Y + 12, touch);
            view.Tick(5);
            float shift = Button().Y - before.Y;
            check(attempts == 1 && (narrow ? reduced ? shift == 44 : shift is > 0 and < 44 : shift == 0),
                $"Validation moves the submit target only when stacked at {width}px");
            view.Tick(23);
            var moved = Button();
            check(moved.Y - before.Y == (narrow ? 44 : 0) && Editor() == editor,
                $"The input stays in place and reserves the validation message at {width}px");
            view.Click(moved.X + 12, moved.Y + moved.Height - 10, touch);
            check(attempts == 2, $"The moved button still accepts the press at {width}px");
            field.Value = "reader@example.org";
            view.Tick(25);
            check(Button() == before && Editor() == editor && field.Validity == GlassInputValidity.Valid,
                $"Correcting the address restores the initial position at {width}px");
        }
        int restarted = 0;
        using var restart = GlassText.TextButton("Start over", () => restarted++, GlassIcons.Refresh, underline: false);
        using var form = new Fixture(restart);
        form.Frame();
        form.Tap(UiKey.Tab);
        form.Tap(UiKey.Enter);
        check(restarted == 1 && form.Filters.Count == 0, "A keyboard reset needs no second lens");
        using var snooze = GlassText.SolidButton("Snooze", () => restarted++, new(288, 96), new(255, 105, 0), new(255, 255, 255));
        using var alarm = new Fixture(snooze);
        alarm.Frame();
        alarm.Pointer(55, 54);
        alarm.Hold(63, 59, 15);
        check(alarm.Filters.Count == 0 && alarm.Elements.Single().Node.Bounds is { Height: 96, Width: 288 },
            "The flat alarm button reflects in the thumb without drawing a lens or shrinking its pointer target");
        alarm.Release(63, 59);
        check(restarted == 2, "The solid button activates on release");
    }

    private static void Input(Action<bool, string> check)
    {
        var value = new UiState<string>("");
        var control = new GlassInputController();
        var reasons = new List<GlassInputReason>();
        var shown = new List<bool>();
        int submitted = 0;
        using var input = Glass.Input("Email", value.Binding, new(Placeholder: "Email", Required: true, Type: GlassInputKind.Email,
            MissingMessage: "Required", MismatchMessage: "Check address", HideAfter: 320,
            OnShownChange: shown.Add, OnSubmit: _ => submitted++, OnValueChange: change =>
            {
                if (change.Value == "deny")
                    change.Cancel();
                else
                    reasons.Add(change.Reason);
            }), control);
        using var screen = new Fixture(input);
        screen.Frame();
        check(screen.Elements.Single().Node is { Role: UiAccessibilityRole.Edit, Required: true, Invalid: false },
            "Required input with an empty value has no hidden clear action");
        screen.Click(63, 49);
        screen.Tap(UiKey.Enter);
        screen.Tick(25);
        check(shown.SequenceEqual([true, false]) && control.Validity == GlassInputValidity.ValueMissing &&
            screen.Elements.Single().Node is { Invalid: true, ValidationMessage: "Required", Focused: true },
            "Error remains associated with the editor after the pill disappears");
        screen.Type("reader@example.com");
        screen.Tick(20);
        check(value.Value == "reader@example.com" && screen.Elements.Any(e => e.Node is { Name: "Clear", Focusable: true }) &&
            !screen.Elements.Single(e => e.Node.Name == "Email").Node.Invalid,
            "Accepted text shows a focusable clear button and clears the old error");
        screen.Tap(UiKey.Enter);
        check(submitted == 1, "Only valid email submits");
        screen.Tap(UiKey.Tab);
        screen.Tap(UiKey.Space);
        screen.Frame();
        check(value.Value == "" && screen.Elements.Single().Node.Focused && reasons.Last() == GlassInputReason.ClearPress,
            "Clearing with the keyboard returns to the editor");
        screen.Type("deny");
        check(value.Value == "", "A cancelled edit leaves the model unchanged");
        screen.Type("한글");
        check(value.Value == "한글" && reasons.Last() == GlassInputReason.InputChange, "Unicode input works after clearing");
        control.Value = "bad";
        check(!control.Validate() && control.Validity == GlassInputValidity.TypeMismatch, "Controller checks a malformed email");
        control.Reset();
        screen.Frame();
        check(value.Value == "" && !screen.Elements.Single().Node.Invalid && reasons.Last() == GlassInputReason.Reset,
            "Reset restores the initial value and validity");
        foreach (var locked in new[]
        {
            new GlassInputOptions(Disabled: true), new GlassInputOptions(ReadOnly: true),
            new GlassInputOptions(Editing: new(Flags: UiInputTextFlags.ReadOnly))
        })
        {
            using var lockedInput = Glass.Input("Locked", "text", locked);
            using var field = new Fixture(lockedInput);
            field.Frame();
            check(field.Filters.Count == 0 && field.Elements.Single().Node is { Role: UiAccessibilityRole.Edit, Name: "Locked" },
                "Disabled and read-only editors expose just the field with no clear button or glass surface");
        }
        var failures = new GlassInputController();
        var changes = new List<bool>();
        using var withMessage = Glass.Input("Confirm", "", new(Required: true, HideAfter: 0, OnShownChange: changes.Add), failures);
        using var failing = new Fixture(withMessage);
        failing.Frame();
        failures.Validate();
        failing.Frame();
        failing.Tick(2);
        failures.Validate();
        failing.Frame();
        check(failing.Filters.Count == 1 && changes.SequenceEqual([true]),
            "One failed submit does not duplicate the validation message");
        failing.Tick(9);
        failures.Validate();
        failing.Tick(2);
        check(failing.Filters.Count == 2 && changes.SequenceEqual([true]),
            "A later submit lets the previous error leave while the replacement enters");
        failing.Tick(24);
        check(failing.Filters.Count == 1, "An error with no deadline stays under the field");
        failures.Value = "OK";
        failing.Tick(23);
        check(failing.Filters.Count == 0 && changes.SequenceEqual([true, false]),
            "Correcting the value retires the whole validation stack");
        using var secret = Glass.Input("Masked", "fictional", new(Type: GlassInputKind.Password, Clearable: false));
        using var secure = new Fixture(secret);
        secure.Frame();
        check(secure.Elements.Single().Node is { IsPassword: true, Value: null, ValuePattern: false },
            "The obscured input does not publish its text through accessibility");
    }

    private static void Search(Action<bool, string> check)
    {
        string? layer = null, selected = null;
        var query = new UiState<string>("");
        var action = new TaskCompletionSource();
        GlassSearchLayer[] layers = [new("local","Local",[
            new("p","Pocket",Keywords:["cafe"]),new("c","Café"),new("disabled","Cafeteria",Disabled:true)]),
            new("browse","Browse",[new("w","World Cafe"),new("r","Webcam")])];
        using var search = Glass.Search("Go", layers, (row, _) => { selected = row.Value; return action.Task; },
            new(DefaultLayer: null, LayersAfter: 100, OnLayerChange: next => layer = next, Appearance: new(ReducedMotion: true)), query.Binding);
        using var screen = new Fixture(search);
        screen.Frame();
        screen.Tap(UiKey.Tab);
        screen.Tick(8);
        check(screen.Elements.Any(e => e.Node is { Role: UiAccessibilityRole.ComboBox, Focused: true }) &&
            screen.Elements.Count(e => e.Node.Role == UiAccessibilityRole.Button) == 2, "Empty search buds off reachable layer buttons");
        screen.Type("ｃａ");
        screen.Tick(2);
        var results = screen.Elements.Where(e => e.Node.Role == UiAccessibilityRole.Option).Select(e => e.Node.Name);
        check(results.SequenceEqual(["Café", "Cafeteria", "World Cafe", "Webcam", "Pocket"]),
            "Search folds full-width input and ranks label, word, substring and keyword in a stable order");
        screen.Tap(UiKey.Tab);
        screen.Tick(3);
        check(query.Value == "Café" && screen.Elements.First(e => e.Node.Role == UiAccessibilityRole.ComboBox).Node.Focused,
            "Tab takes inline completion without leaving the editor");
        screen.Tap(UiKey.DownArrow);
        screen.Tap(UiKey.Enter);
        screen.Frame();
        check(selected == "w" && screen.Elements.Any(e => e.Node is { Busy: true, Name: "World Cafe" }),
            "Result navigation skips disabled rows and keeps the pending action visible");
        screen.Type("z");
        action.SetResult();
        screen.Tick(5);
        check(query.Value == "Caféz", "A stale success cannot erase a new search");
        screen.Tap(UiKey.Escape);
        screen.Tick(9);
        check(query.Value == "" && !screen.Elements.Any(e => e.Node.Role == UiAccessibilityRole.ListBox),
            "Escape empties the query and retracts results");
        var first = screen.Elements.Single(e => e.Node.Name == "Local").Node.Bounds;
        screen.Click(first.X + 23, first.Y + 23);
        screen.Tick(3);
        check(layer == "local" && screen.Elements.Count(e => e.Node.Role == UiAccessibilityRole.Option) == 3,
            "Layer button lists that layer without requiring a query");
        check(screen.Elements.Any(e => e.Node is { Name: "Local", Selected: true, Bounds.Width: > 36 }),
            "A chosen layer has its own labelled remove action beside the magnifier");
        screen.Tap(UiKey.Backspace);
        check(layer == null, "Empty Backspace releases a chosen layer");
        CancellationToken previous = default;
        TaskCompletionSource<GlassSearchItem[]> pending = new();
        var typed = new UiState<string>("");
        using var remote = Glass.Search("Remote", [new("lookup","Lookup", Search:(key,token) =>
        {
            if (key=="x") { previous=token; return pending.Task; }
            return Task.FromResult<GlassSearchItem[]>([new("answer","Server-ranked")]);
        })], (_, _) => Task.CompletedTask, new(Appearance: new(ReducedMotion: true)), typed.Binding);
        using var network = new Fixture(remote);
        network.Frame();
        network.Tap(UiKey.Tab);
        network.Type("x");
        network.Type("y");
        pending.SetResult([new("old", "Old response")]);
        network.Tick(4);
        check(previous.IsCancellationRequested && network.Elements.Single(e => e.Node.Role == UiAccessibilityRole.Option).Node.Name == "Server-ranked",
            "Remote searches cancel stale work and preserve pre-filtered answers");
    }

    private static void Accordion(Action<bool, string> check)
    {
        var ctrl = new GlassAccordionController();
        var value = new UiState<string[]>([]);
        var items = new GlassAccordionItem[]{ new("A","First","Hello",HiddenUntilFound:true),
            new("B","Second","Skipped",true),new("C","Third","Last line") };
        using var pills = Glass.Accordion("Questions", items, value.Binding, controller: ctrl);
        using var screen = new Fixture(pills);
        screen.Frame();
        check(!screen.Elements.Any(e => e.Node.Role == UiAccessibilityRole.AccordionPanel), "Closed pills expose no panels");
        check(screen.Filters.All(p => p[15].W == 0), "Mounting the accordion does not flash its pills");
        screen.Click(100, 57);
        screen.Tick(6);
        check(screen.Filters[0][15] is { W: > 0, X: 0, Y: 0 },
            "The opening light stays centred on the growing pill");
        screen.Tick(28);
        check(value.Value.SequenceEqual(["A"]) && screen.Elements.Single(e => e.Node.Focused).Node.Name == "Close",
            "Opening a pill reveals its action surface and transfers focus");
        screen.Tap(UiKey.Tab);
        screen.Tap(UiKey.Tab);
        screen.Tap(UiKey.Enter);
        screen.Tick(35);
        check(value.Value.SequenceEqual(["C"]) && screen.Elements.Any(e => e.Node is { Name: "Next", Focused: true, Enabled: false }),
            "Next skips disabled pills and retains focus at the end");
        screen.Tap(UiKey.Escape);
        screen.Tick(32);
        check(value.Value.Length == 0 && screen.Elements.Any(e => e.Node is { Name: "Third", Focused: true }),
            "Escape closes the card and restores its opener");
        check(ctrl.Find("hell") && value.Value.SequenceEqual(["A"]) && !ctrl.Find("Last line"),
            "Find can reveal only content opted into search");
        ctrl.CloseAll();
        check(value.Value.Length == 0, "Controller closes all collapsible pills");
        using var tiles = Glass.Accordion("Topics", items, value.Binding, new(GlassAccordionVariant.Tiles,
            Multiple: true, Collapsible: false, Appearance: new(ReducedMotion: true)));
        using var grid = new Fixture(tiles);
        grid.Frame();
        grid.Tap(UiKey.Tab);
        grid.Tap(UiKey.Enter);
        check(value.Value.SequenceEqual(["A"]), "A noncollapsible set keeps the only open tile");
        grid.Tap(UiKey.Tab);
        grid.Tap(UiKey.Space);
        grid.Frame();
        check(value.Value.SequenceEqual(["A", "C"]) && grid.Elements.Count(e => e.Node.Role == UiAccessibilityRole.AccordionPanel) == 2,
            "Space expands a second tile without closing the first");
        check(grid.Filters.All(p => p[15].W == 0), "Reduced motion skips tile lights");
        using var adjacent = Glass.Accordion("Pairs", [items[0], items[2]], value.Binding,
            new(GlassAccordionVariant.Tiles, Multiple: true));
        using var pair = new Fixture(adjacent);
        pair.Frame();
        check(pair.Filters.Count == 2 && pair.Filters.All(p => p[15].W == 0),
            "Mounting adjacent expanded tiles skips opening lights");
        float Gap()
        {
            var first = pair.Elements.First(e => e.Node.Name == "First").Node.Bounds;
            var second = pair.Elements.First(e => e.Node.Name == "Third").Node.Bounds;
            return second.Y - first.Y - first.Height -
                pair.Elements.Where(e => e.Node.Role == UiAccessibilityRole.AccordionPanel && e.Node.Bounds.Y < second.Y)
                    .Select(e => e.Node.Bounds.Height).FirstOrDefault();
        }
        check(Math.Abs(Gap() - 20) < .01f, "Two adjacent open tiles contribute both margins");
        value.Value = [];
        pair.Tick(96);
        check(Math.Abs(Gap() + 1) < .01f, "Closed tiles share a single seam");
        value.Value = ["C"];
        pair.Tick(6);
        check(pair.Filters[0][15].W == 0 && pair.Filters[1][15].W > 0, "Only the new open tile lights");
        pair.Tick(120);
        check(pair.Filters.All(p => p[15].W == 0) && Math.Abs(Gap() - 10) < .01f,
            "The tile light fades as the single gap rests");
    }

    private static void LocalClock(Action<bool, string> check)
    {
        var before = new DateTimeOffset(2026, 3, 8, 1, 59, 0, TimeSpan.FromHours(-8));
        var after = before.AddMinutes(1);
        check(UiLocalTime.At(before).EqualsExact(before.ToLocalTime()), "Desktop clock uses the system zone");
        var previous = UiLocalTime.BrowserOffsetMinutes;
        try
        {
            UiLocalTime.BrowserOffsetMinutes = ms => ms < after.ToUnixTimeMilliseconds() ? -480 : -420;
            check(UiLocalTime.At(before).EqualsExact(before)
                && UiLocalTime.At(after).EqualsExact(new DateTimeOffset(2026, 3, 8, 3, 0, 0, TimeSpan.FromHours(-7))),
                "The reel uses the offset of the scheduled instant across daylight saving time");
            UiLocalTime.BrowserOffsetMinutes = _ => 345;
            check(UiLocalTime.At(after).TimeOfDay == new TimeSpan(15, 45, 0),
                "An open calendar follows a new device zone with a fractional-hour offset");
        }
        finally
        {
            UiLocalTime.BrowserOffsetMinutes = previous;
        }
    }

    private static void Reel(Action<bool, string> check)
    {
        var value = new UiState<DateTime?>(new DateTime(2024, 2, 29, 11, 55, 0));
        var ctrl = new GlassDateReelController();
        var changes = new List<GlassDateChange>();
        var options = new GlassDateReelOptions(Min: new DateTime(2023, 3, 1), Max: new DateTime(2028, 12, 1),
            MinuteStep: 5, Locale: "en-US", Required: true, Name: "time", Form: "Event", Unavailable: d => d.Day == 27,
            Changed: (_, how) => changes.Add(how));
        using var reel = Glass.DateReel("When", value.Binding, options, ctrl);
        using var view = new Fixture(reel);
        view.Tick(100);
        check(view.Elements.Where(e => e.Node.Role == UiAccessibilityRole.SpinButton).Select(e => e.Node.Name)
            .SequenceEqual(["Month", "Day", "Year", "Hour", "Minute", "AM/PM"]) && ctrl.FormValue == "2024-02-29T11:55",
            "One named spin button per calendar unit submits an ISO minute");
        view.Click(140, 150);
        view.Tap(UiKey.UpArrow);
        check(ctrl.FormValue == "2025-02-28T11:55", "Changing year clamps leap day");
        view.Tap(UiKey.Home);
        check(!ctrl.IsValid && value.Value?.Year == 2023, "Outside the limit is invalid but visible");
        view.Tap(UiKey.PageUp);
        view.Tap(UiKey.UpArrow);
        check(value.Value?.Year == 2028, "Bounded year page and arrow steps");
        view.Click(237, 150);
        view.Tap(UiKey.UpArrow);
        view.Type("13");
        check(value.Value?.Minute == 15, "Minute entry takes the nearest five");
        view.Tap(UiKey.PageDown);
        check(value.Value?.Minute == 0 && changes[^1] == GlassDateChange.Keyboard, "Three entries per stepped minute page");
        view.Type("58");
        check(value.Value?.Minute == 0 && ctrl.FormValue!.EndsWith(":00", StringComparison.Ordinal),
            "The last half-step wraps to 00 on the minute wheel and form");
        ctrl.Value = new DateTime(2026, 3, 17, 9, 0, 0);
        view.Tick(90);
        view.Click(55, 192, true);
        view.Tick(90);
        check(value.Value?.Month == 4 && changes[^1] == GlassDateChange.Pointer, "Tap the next month on the drum");
        view.Wheel(53, 150, -.6f);
        view.Tick(60);
        check(value.Value?.Month == 5 && changes[^1] == GlassDateChange.Wheel, "Wheel motion settles after input stops");
        view.Reduced = true;
        view.Wheel(53, 150, -.24f);
        view.Tick(4);
        view.Wheel(53, 150, -.24f);
        view.Tick(6);
        check(value.Value?.Month == 5, "Reduced motion waits for wheel idle after the latest fractional delta");
        view.Tick(10);
        check(value.Value?.Month == 6 && changes[^1] == GlassDateChange.Wheel,
            "Reduced motion accumulates fractional wheel movement before snapping");
        view.Reduced = false;
        ctrl.Value = new DateTime(2026, 5, 17, 9, 0, 0);
        view.Tick(60);
        view.Pointer(51, 176, true);
        view.Hold(51, 134, 14, true);
        view.Release(51, 134, true);
        view.Tick(90);
        check(value.Value?.Month == 6, "Dragging one entry, holding and releasing eliminates momentum");
        ctrl.Value = new DateTime(2026, 12, 17, 9, 0, 0);
        view.Tick(100);
        view.Wheel(55, 150, -.6f);
        view.Tick(6);
        check(value.Value?.Month == 12, "Wheel movement waits for idle before committing");
        view.Tick(48);
        check(value.Value is { Month: 1, Year: 2026 }, "Month wrap does not turn the year");
        view.Pointer(55, 150, true);
        view.Hold(55, 108, 5, true);
        view.Release(55, 108, true);
        view.Tick(170);
        check(value.Value?.Month == 2, "A pause longer than 60ms removes the drum's velocity");
        view.Pointer(55, 150, true);
        view.Hold(55, 143, 1, true);
        view.Hold(55, 136, 1, true);
        view.Release(55, 136, true);
        view.Tick(230);
        check(value.Value?.Month == 6, "Recent movement samples land the drum four rows ahead");
        ctrl.Value = new DateTime(2026, 7, 27);
        check(!ctrl.IsValid, "Calendar exclusions are invalid");
        ctrl.Focus();
        view.Tick(3);
        check(view.Elements.Any(e => e.Node is { Name: "Month", Focused: true }), "Controller focuses the first wheel");
        ctrl.Clear();
        view.Tick(2);
        check(!ctrl.IsValid && ctrl.FormValue == null && ctrl.Name == "time" && ctrl.Form == "Event", "Required, empty field after clear");
        using var fixedClock = Glass.DateReel("Clock", value.Binding, new(GlassDateMode.Time, Locale: "tr-TR", ReadOnly: true));
        using var clock = new Fixture(fixedClock);
        clock.Tick(2);
        clock.Click(50, 190);
        clock.Tap(UiKey.UpArrow);
        clock.Tick(90);
        check(value.Value == null && clock.Elements.Count(e => e.Node.Role == UiAccessibilityRole.SpinButton && e.Node.ReadOnly) == 2,
            "A read-only Turkish clock has no AM/PM or editable values");
        using var korea = Glass.DateReel("달력", value.Binding, new(GlassDateMode.Date, Locale: "ko-KR",
            Min: new DateTime(2026, 1, 1), Max: new DateTime(2026, 12, 31), Disabled: true, ReducedMotion: true));
        using var dates = new Fixture(korea);
        ctrl.Value = new DateTime(2026, 8, 1);
        dates.Frame();
        dates.Click(58, 193, true);
        dates.Tick(4);
        check(dates.Elements.Where(e => e.Node.Role == UiAccessibilityRole.SpinButton).Select(e => e.Node.Name)
            .SequenceEqual(["연도", "월", "일"]) && value.Value == new DateTime(2026, 8, 1),
            "Single-year Korean date shows year first with a disabled picker");
        var dst = new GlassDateReelController();
        using var noon = Glass.DateReel("Hours", new GlassDateReelOptions(GlassDateMode.Time,
            HourCycle: GlassHourCycle.Twelve, Locale: "en-US", MinuteStep: 60, Intro: false),
            new DateTime(2026, 1, 1, 12, 0, 0), controller: dst);
        using var hours = new Fixture(noon);
        hours.Frame();
        hours.Click(125, 150);
        hours.Tap(UiKey.DownArrow);
        check(dst.FormValue == "00:00", "A 12-hour clock can move from noon to midnight with a single minute entry");
    }

    private sealed class TestTime : TimeProvider
    {
        internal long Milliseconds;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Milliseconds;
    }

    private static void Notifications(Action<bool, string> check)
    {
        var clock = new TestTime();
        var notices = new GlassToaster(500, clock);
        using var host = Glass.Toaster(notices, new(MaxVisible: 2));
        using var send = Glass.Button("Sender", () => { });
        using var view = new Fixture(send) { Overlay = host };
        view.Tick(2);
        view.Tap(UiKey.Tab);
        var undo = new TaskCompletionSource();
        var closed = new List<GlassToastReason>();
        var id = notices.Show(new GlassToast("Created", "Friday", Id: "event",
            Action: new("Undo", () => undo.Task), OnDismiss: d => closed.Add(d.Reason)));
        view.Tick(30);
        check(view.Elements.Single(e => e.Node.Focused).Node.Name == "Sender" &&
            view.Elements.Any(e => e.Node.Name == "Notifications") && view.Filters.Count > 1,
            "Arrival gathers the viewport, creates a region and leaves focus untouched");
        view.Hold(376, 54, 3);
        clock.Milliseconds += 900;
        view.Release(376, 54);
        view.Tick(2);
        check(closed.Count == 0, "Pointer over stack pauses the reading timer");
        var button = view.Elements.Single(e => e.Node.Name == "Undo").Node.Bounds;
        view.Click(button.X + 10, button.Y + 10);
        view.Tick(2);
        check(view.Elements.Any(e => e.Node is { Name: "Created", Busy: true }), "Async action holds the notice open");
        undo.SetResult();
        view.Tick(30);
        check(notices.Count == 0 && closed.SequenceEqual([GlassToastReason.Action]), "Action dismisses once when settled");
        notices.Success("Saved");
        notices.Warning("Review");
        notices.Loading("Wait");
        view.Tick(36);
        check(notices.VisibleCount == 2 && notices.Count == 3 && !view.Elements.Any(e => e.Node.Name == "Wait"),
            "Only visible notifications occupy a slot");
        view.Tap(UiKey.F6);
        view.Tick(30);
        check(view.Elements.Any(e => e.Node is { Name: "Review", Focused: true }) &&
            view.Elements.Any(e => e.Node.Name == "Show less") && view.Elements.Any(e => e.Node.Name == "Clear"),
            "F6 focuses the newest toast and opens its list");
        var less = view.Elements.Single(e => e.Node.Name == "Show less").Node.Bounds;
        view.Click(less.X + 12, less.Y + 14);
        view.Tick(26);
        check(notices.Count == 3 && !view.Elements.Any(e => e.Node.Name == "Clear"), "Show less collapses without clearing");
        view.Click(395, 39);
        view.Tick(35);
        view.Click(405, 87);
        view.Tap(UiKey.Escape);
        view.Tick(45);
        check(notices.Count == 2 && view.Elements.Any(e => e.Node.Name == "Wait"), "Escape closes only the focused toast");
        var clear = view.Elements.Single(e => e.Node.Name == "Clear").Node.Bounds;
        view.Click(clear.X + 15, clear.Y + 12);
        view.Tick(30);
        check(notices.Count == 0, "Header clear empties both queued and visible notifications");
        view.Click(55, 45);
        notices.Info("Ready");
        view.Tick(34);
        view.Tap(UiKey.F6);
        view.Tap(UiKey.F6);
        view.Tick(2);
        check(view.Elements.Any(e => e.Node is { Name: "Sender", Focused: true }), "F6 restores the previous control");
        clock.Milliseconds += 600;
        view.Tick(30);
        check(notices.Count == 0, "Timeout resumes on focus return");
        var task = new TaskCompletionSource();
        var job = notices.Promise(task.Task, "Saving", "Done", "Retry");
        notices.Show(new GlassToast("Replacement", Id: job, Duration: Timeout.Infinite));
        task.SetResult();
        view.Tick(40);
        check(notices.Count == 1 && notices.Find(job)?.Title == "Replacement", "Updating by id detaches stale completions");
        view.Pointer(425, 44, true);
        view.Hold(285, 44, 3, true);
        view.Release(285, 44, true);
        view.Tick(40);
        check(notices.Count == 1, "A swipe away from the aligned edge snaps back");
        view.Pointer(425, 44, true);
        view.Hold(565, 44, 3, true);
        view.Release(565, 44, true);
        view.Tick(40);
        check(notices.Count == 0, "An outward swipe dismisses on the aligned side");
        bool prevent = true;
        id = notices.Show(new GlassToast("Protected", OnDismiss: d => { if (prevent) d.Cancel(); }));
        check(!notices.Dismiss(id) && notices.Count == 1, "A dismiss callback can keep the toast");
        prevent = false;
        notices.Dismiss();
        view.Tick(24);
        var failed = new TaskCompletionSource();
        var result = notices.Promise(failed.Task, "Upload", "OK", "Failed");
        failed.SetException(new IOException("offline"));
        view.Tick(36);
        check(notices.Find(result) is { Type: GlassToastType.Error, Title: "Failed" }, "Promise failure replaces loading with its error");
    }

    private static void ActionLifetime(Action<bool, string> check)
    {
        var page = new GlassSweepController();
        using var host = Glass.SweepPage(page);
        using var view = new Fixture(host);
        view.Tick(2);
        int changed = 0, reset = 0;
        var work = new TaskCompletionSource();
        UiWidget Create() => Glass.ActionButton("Pay", () => work.Task, new(Sweep: new(page, () =>
        {
            changed++;
            return Task.CompletedTask;
        })), resetKey: () => reset);

        using (var action = Create())
        using (var screen = new Fixture(action))
        {
            screen.Frame();
            screen.Click(54, 44);
            check(page.Phase == GlassSweepPhase.Waiting, "An action starts its own waiting sweep");
        }
        work.SetResult();
        view.Tick(35);
        check(changed == 0 && !page.IsPlaying, "Removing the action prevents a late success from turning the page");

        work = new TaskCompletionSource();
        using var stale = Create();
        using var old = new Fixture(stale);
        old.Frame();
        old.Click(54, 44);
        check(page.Phase == GlassSweepPhase.Waiting, "Another action can acquire the same host");
        page.Stop();
        var fresh = new TaskCompletionSource();
        check(page.SweepPage(() => changed += 10, fresh.Task), "A different sweep can start after cancellation");
        reset++;
        old.Frame();
        work.SetResult();
        view.Tick(4);
        check(changed == 0 && page.Phase == GlassSweepPhase.Waiting, "Resetting the old button leaves the new sweep intact");
        fresh.SetResult();
        view.Tick(35);
        check(changed == 10, "Only the second sweep runs its change callback");
    }

    private static void SweepPreparation(Action<bool, string> check)
    {
        var page = new GlassSweepController();
        using var host = Glass.SweepPage(page);
        using var view = new Fixture(host) { Reduced = true };
        var pending = view.EnablePreparation();
        view.Frame();
        check(pending.Count == 0 && view.Filters.Count == 0, "Reduced motion skips wave preparation");
        view.Reduced = false;
        view.Backdrop = false;
        view.Frame();
        check(pending.Count == 0, "No wave preparation without backdrop support");
        view.Backdrop = true;
        view.Frame();
        check(pending.Count == 1 && view.Filters.Count == 0 && !page.IsPlaying,
            "Prepare the wave without touching the frame or starting a transition");
        var prepared = pending.Single();
        pending.Clear();
        using (page.WarmSweep())
            view.Frame();
        check(pending.Count == 0 && view.Filters.Count == 0, "Warm requests reuse the queued wave program");
        int changed = 0;
        check(page.SweepPage(() => changed++), "The first sweep can start immediately after preparation");
        view.Tick(220);
        check(view.LastFilter == prepared, "The visible wave uses the prepared program");
        SurfaceDamageTests.Backdrops(check, prepared);
        check(pending.Count == 0 && changed == 1 && !page.IsPlaying, "An immediate sweep runs its callback only once");
    }

    private static void Sweep(Action<bool, string> check)
    {
        var page = new GlassSweepController();
        using var host = Glass.SweepPage(page);
        using var view = new Fixture(host);
        var control = new UiRect(40, 100, 300, 48);
        var viewport = new UiRect(0, 0, 680, 640);
        int changed = 0;
        void Change() => changed++;
        check(!page.SweepPage(Change), "Sweeps require a visible mounted host");
        view.Tick(2);
        using (page.WarmSweep())
            view.Frame();
        check(view.Filters.Count == 1 && view.Filters[0][0].Z == 0 && !page.IsPlaying, "Warming only prepares the program");
        var work = new TaskCompletionSource();
        check(page.SweepPage(Change, work.Task) && !page.SweepPage(Change), "One wave per host");
        view.Tick(10);
        check(changed == 0 && view.Filters.Count == 0, "The page stays put while work is pending");
        work.SetException(new IOException("offline"));
        view.Tick(3);
        check(changed == 0 && !page.IsPlaying, "Rejected work never changes the page");
        var colors = new UiColor[] { new(13, 79, 110), new(25, 125, 50), new(106, 214, 139), new(220, 239, 250) };
        foreach (var side in new[] { GlassSide.Top, GlassSide.Bottom, GlassSide.Left, GlassSide.Right, GlassSide.Center })
        {
            var options = Glass.SweepFrom(control, viewport, side, above: 32) with
            {
                Colors = colors
            };
            var before = changed;
            page.SweepPage(Change, options: options);
            view.Frame();
            check(page.Phase == GlassSweepPhase.Capturing && view.Filters.Single()[0].Z == 1 && changed == before,
                "Capture old view before " + side);
            view.Tick(43);
            check(page.Phase == GlassSweepPhase.Playing && view.Filters.Any(f => f[0].Z == 2) && changed == before + 1,
                "Only one change behind the advancing front from " + side);
            view.Tap(UiKey.Space);
            check(!page.IsPlaying, "Keyboard input clears the " + side + " transition");
        }
        var slow = new TaskCompletionSource();
        page.SweepPage(() => slow.Task);
        view.Tick(10);
        check(page.Phase == GlassSweepPhase.Changing && view.Filters.Single()[0].Z == 1, "Short change holds the outgoing picture");
        view.Tick(6);
        check(page.Phase == GlassSweepPhase.Changing && view.Filters.Count == 0, "Slow change drops the still picture after 200 ms");
        slow.SetResult();
        view.Tick(44);
        check(view.Filters.Single()[0].Z == 4, "Late finish plays over the live page");
        view.Tick(220);
        check(page.Phase == GlassSweepPhase.Idle, "The edge glow expires");
        var step = Glass.SweepFrom(control, viewport, GlassSide.Center, slide: true);
        check(step.At == new UiVector2(316, 124) && step.Under?.Width == 48, "Ring starts at the far thumb of a slider");
        using (page.PullPage(control, () => .8f))
        {
            view.Tick(4);
            check(page.Phase == GlassSweepPhase.Pulling && view.Filters.Single()[0].Z == -1, "Partial slide pulls the page");
        }
        view.Tick(22);
        check(page.Phase == GlassSweepPhase.Idle, "Cancelled slide releases the page");
        view.Reduced = true;
        view.Tick(2);
        check(!page.SweepPage(Change) && changed == 5, "No automatic change under reduced motion");
        view.Reduced = false;
        view.Backdrop = false;
        view.Frame();
        check(!page.SweepPage(Change) && changed == 5, "Hosts with no filtering decline the animation");
        using var action = Glass.ActionButton("Pay", () => { }, new(Sweep: new(page, () => { changed++; return Task.CompletedTask; })));
        using var fallback = new Fixture(action) { Reduced = true };
        fallback.Frame();
        fallback.Click(54, 44);
        fallback.Tick(4);
        check(changed == 6, "A reduced-motion action still changes the page once");
    }

    private static void SweepProfiles(Action<bool, string> check)
    {
        var prior = Glass.Sweep;
        var page = new GlassSweepController();
        using var host = Glass.SweepPage(page);
        using var view = new Fixture(host);
        view.Tick(2);
        try
        {
            var colors = new UiColor[] { new(82, 42, 79), new(188, 52, 88), new(242, 110, 76), new(252, 247, 211) };
            Glass.Sweep = new(GlassSweepLook.Band, Gather: 100, Snap: 100, Run: 800,
                From: GlassSide.Left, Colors: colors, Edge: 12, Dusk: .4f, Sink: 2);
            var basis = Glass.SweepFrom(new(45, 60, 200, 46), new(0, 0, 680, 640));
            check(basis.From == GlassSide.Left && basis.At == new UiVector2(0, 83), "SweepFrom inherits the global direction");
            int changed = 0;
            void Change() => changed++;
            check(page.SweepPage(Change, options: basis), "A band can use global tuning");
            view.Tick(4);
            check(changed == 0 && view.Filters.Single()[5].Y > 0, "Gather darkens the surroundings before the page changes");
            view.Tick(14);
            var band = view.Filters.Single(f => f[0].Z == 2);
            check(changed == 1 && band[1].Z == 2 && band[8].W == 1 && band[19].X == 1 &&
                band[21].X == 12 && band[22].W == 2, "The outgoing band uses the chosen side, four stops and edge settings");
            view.Tick(50);
            check(!page.IsPlaying, "A band's run time is independent of the wave's particle lifetime");
            check(page.SweepPage(Change, options: new(From: GlassSide.Bottom, Tune: new(From: GlassSide.Right))),
                "An explicit profile does not mutate global tuning");
            view.Frame();
            view.Reduced = true;
            view.Tick(2);
            check(changed == 2 && !page.IsPlaying && view.Filters.Count == 0, "Motion changes during capture do not lose or duplicate the action");
            view.Reduced = false;
            view.Tick(2);
            var gated = new TaskCompletionSource();
            page.SweepPage(Change, gated.Task);
            page.Stop();
            gated.SetResult();
            view.Tick(6);
            check(page.CanSweep && changed == 2, "An old task cannot revive a stopped animation");
            foreach (var broken in new GlassSweepTuning[]
            {
                new(Wave: new(Lead: 0)), new(Wave: new(Swell: float.NaN)),
                new(Wave: new(ParticleSpread: float.PositiveInfinity)), new(Wave: new(Travel: -1)),
                new(Colors: [new(1, 2, 3)]), new(Palette: GlassSweepPalette.Default with { A = new(float.NaN) }),
                new(Curve: float.NaN), new(RippleRun: -1), new(Tight: 0), new(From: GlassSide.Auto)
            })
            {
                bool rejected = false;
                try
                {
                    page.SweepPage(Change, options: new(Tune: broken));
                }
                catch (ArgumentOutOfRangeException) { rejected = true; }
                check(rejected && page.CanSweep && changed == 2, "An invalid profile never starts a transition");
            }
        }
        finally { Glass.Sweep = prior; }
    }

    private static void DesktopFields(Action<bool, string> check)
    {
        var text = new UiState<string>("Day");
        var selected = new UiState<string?>("day");
        using var combo = Glass.ComboBox("Mode", text.Binding, selected.Binding,
            [new("day","Day"), new("night","Night")], width: 180);
        using var field = new Fixture(combo);
        field.Frame();
        check(!field.Elements.Any(x => x.Node.Focused), "An unopened combo must not claim focus on its first frame");
        var box = field.Elements.Single(x => x.Node.Role == UiAccessibilityRole.ComboBox).Node.Bounds;
        field.Pointer(box.X-2,box.Y+10);
        field.Release(box.X-2,box.Y+10);
        check(!field.Elements.Any(x => x.Node.Focused), "Painting the focus ring outside the field does not enlarge its hit target");
        field.Pointer(box.X+10,box.Y+10);
        field.Release(box.X+10,box.Y+10);
        check(field.Elements.Any(x => x.Node.Focused), "The same combo accepts focus from an actual editor click");
        using var bar = Glass.ProgressBar("Level",static () => .43f);
        using var meter = new Fixture(bar);
        meter.Frame();
        check(meter.Elements.Single().Node.Bounds.Height == 20, "macOS progress uses the system indicator height");
    }

    private sealed class Fixture : UiScreen, IDisposable
    {
        private readonly UiAccessibilityTree _tree = new();
        private readonly UiContext _context = new(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        private readonly UiWidget _control;
        internal UiWidget? Overlay;
        internal UiVector2 Origin = new(30, 30);
        internal bool Backdrop = true, Reduced, Layout, Disabled, Composite;
        internal UiSystemColorScheme? Scheme;
        internal UiSystemControlVisual? Visual;
        internal UiPaintLayer? PaintLayer => Visual?.Layers;
        internal readonly List<Vector4[]> Filters = [];
        internal UiBackdropFilterProgram? LastFilter;
        internal IReadOnlyList<UiAccessibilityElement> Elements => _tree.CaptureSnapshot().Elements;
        internal HashSet<UiBackdropFilterProgram> EnablePreparation() => _context.State.PendingBackdropFilters = [];
        internal Fixture(UiWidget control, float scale = 1)
        {
            _control = control;
            _context.SetContentScale(scale);
            ControlFontFixture.Configure(_context);
            _context.SetAccessibilityTree(_tree);
        }
        public override void Render(UiImmediateContext ui)
        {
            if (Layout)
                ui.EnableRootViewportContentLayout();
            ui.SetCursorScreenPos(Origin);
            ui.BeginDisabled(Disabled);
            try
            {
                _control.Render(ui);
            }
            finally { ui.EndDisabled(); }
            Overlay?.Render(ui);
        }
        internal void Frame(UiInputState? input = null, float delta = 1f / 60)
        {
            _context.NewFrame(new(delta, new(680, 640), new(1, 1))
            {
                SupportsBackdropFilters = Backdrop,
                SystemColorScheme = Scheme,
                SystemAppearance = new() { CompositesLayers = Composite },
                PrefersReducedMotion = Reduced
            }, input ?? Idle, new(0, 0, 680, 640), UiTextSettings.Default);
            _context.Render(this);
            var data = _context.GetDrawData();
            try
            {
                Filters.Clear();
                Visual = null;
                foreach (var list in data.DrawLists.AsSpan())
                    foreach (ref readonly var cmd in list.Commands.AsSpan())
                    {
                        if (Composite && Visual is null && UiSystemControlVisual.From(cmd.UserData) is { Layers: not null } visual)
                            Visual = visual;
                        if (cmd.UserData is UiBackdropFilterDraw filter)
                        {
                            LastFilter = filter.Program;
                            Filters.Add(filter.Parameters.ToArray());
                        }
                    }
            }
            finally { data.ReleasePooled(); }
        }
        internal void Tick(int frames)
        {
            for (int i = 0; i < frames; ++i)
                Frame();
        }
        internal void LiftTouch()
        {
            // A browser sends pointerleave after pointerup. There is no hovering pointer.
            var input = Idle with
            {
                IsTouchContact = true
            };
            for (int i = 0; i < 42; i++)
                Frame(input);
        }
        internal void Hover(float x, float y) => Frame(Idle with { MousePosition = new(x, y) });
        internal void Pointer(float x, float y, bool touch = false, float delta = 1f/60) =>
            Frame(Idle with
            {
                MousePosition = new(x, y),
                LeftMouseDown = true,
                LeftMousePressed = true,
                IsTouchContact = touch
            },delta);
        internal void Hold(float x, float y, int frames = 1, bool touch = false, float delta = 1f/60)
        {
            for (int i = 0; i < frames; ++i)
                Frame(Idle with
                {
                    MousePosition = new(x, y),
                    LeftMouseDown = true,
                    IsTouchContact = touch
                },delta);
        }
        internal void Release(float x, float y, bool touch = false, float delta = 1f/60) =>
            Frame(Idle with
            {
                MousePosition = new(x, y),
                LeftMouseReleased = true,
                IsTouchContact = touch
            },delta);
        internal void Click(float x, float y, bool touch = false)
        {
            Pointer(x, y, touch);
            Release(x, y, touch);
        }
        internal void Wheel(float x, float y, float delta) => Frame(Idle with { MousePosition = new(x, y), MouseWheel = delta });
        internal void Type(string text) => Frame(Idle with { CharEvents = text.Select(x => new UiCharEvent(x)).ToArray() });
        internal void Tap(UiKey key)
        {
            Key(key);
            Key(key, false);
        }
        internal void Key(UiKey key, bool down = true, KeyModifiers modifiers = default) =>
            Frame(Idle with
            {
                KeyEvents = [new(key, down, modifiers)],
                Modifiers = modifiers
            });
        public void Dispose()
        {
            _context.Dispose();
            _tree.Dispose();
        }
    }
}
