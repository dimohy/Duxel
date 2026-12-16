using Duxel.Core;
using Duxel.Gallery;
using Duxel.LiquidGlass;

internal static class LiquidGlassVisualTests
{
    private sealed class Caption(float width) : IWindowTitleBarPlatform
    {
        internal UiRect DragRegion
        {
            get; private set;
        }
        public bool TryGetCaptionButtonBounds(out UiRect bounds)
        {
            bounds = new(width - 138, 0, 138, ObserverScreen.TitleBarHeight);
            return true;
        }
        public void SetTitleBarDragRegions(ReadOnlySpan<UiRect> regions) =>
            DragRegion = regions.Length == 1 ? regions[0] : default;
    }

    internal static void Run(string output, Action<bool, string> check)
    {
        const int width = 1440, height = 900;
        using var locale = GalleryText.Use(GalleryLanguage.Korean);
        using var device = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var screen = new ObserverScreen(ObserverServices.CreateWindows(), controlsInTitleBar: true) { FreezeDiagnosticText = true };
        using var tree = new UiAccessibilityTree();
        var context = device.Context;
        var window = new Caption(width);
        context.SetWindowTitleBarPlatform(window);
        context.SetTheme(UiCompiledDesign.Windows11Dark.Theme);
        context.SetAccessibilityTree(tree);
        var fonts = GalleryText.ConfigureFonts(new());
        context.SetDirectTextSecondaryFontPath(fonts.DirectTextSecondaryFontPath);
        context.SetTypographyFonts(fonts.Typography);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

        void Draw(UiImmediateContext ui)
        {
            ui.SupportsBackdropFilters = true;
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), new UiControlContext(ui).Theme.WindowBg, ui.WhiteTextureId);
            screen.Render(ui);
        }
        // Submit the very same draw data to the reference and incremental
        // paths. A second UI evaluation would advance the springs and input.
        using var full = new PresentationReuseTests.Fixture(1, false, PresentationTestPlatform.CreatePixelSized(width, height));
        device.Renderer.ValidationReuseReadback = false;
        int frames = 0;
        byte[] Frame(UiInputState? input = null, float dt = 1f / 60)
        {
            using var data = device.Build(Draw, input, deltaTime: dt);
            var reference = full.Render(data);
            var candidate = device.Render(data);
            frames++;
            if (!reference.AsSpan().SequenceEqual(candidate))
            {
                Save("reference", reference);
                Save("candidate", candidate);
                int pixel = reference.AsSpan().CommonPrefixLength(candidate) / 4;
                throw new InvalidOperationException($"Frame {frames} on {screen.SelectedPage} differs at {pixel % width},{pixel / width} inside {device.Renderer.LastFrameMetrics.RepaintBounds}.");
            }
            return candidate;
        }
        void Save(string name, byte[] pixels)
        {
            var metrics = device.Renderer.LastFrameMetrics;
            Console.WriteLine($"frame {frames} {name} repaired {metrics.RepaintBounds} regions={metrics.RepaintRegionCount} pixels={metrics.RepaintPixelCount}");
            BrowserPng.Write(Path.Combine(output, name + ".png"), width, height, pixels);
        }
        void Page(string key)
        {
            screen.SelectedPage = "Liquid Glass / " + key;
            Frame();
            Frame();
            Frame(null, .32f);
        }
        UiRect Find(string name, UiAccessibilityRole? role = UiAccessibilityRole.Button, bool menu = false)
        {
            var nodes = tree.CaptureSnapshot().Elements.Select(e => e.Node)
                .Where(n => !n.Offscreen && n.Bounds.Width > 0 && n.Bounds.Height > 0 && (menu || n.Bounds.X > 380)).ToArray();
            var label = GalleryText.Get(name);
            var hit = nodes.Where(n => n.Name == label && (role == null || n.Role == role)).ToArray();
            if (hit.Length != 1)
                throw new InvalidOperationException($"Expected {name} ({label}, {role}), got {hit.Length}: " +
                    string.Join(", ", nodes.Where(n => n.Bounds.Y < 600).Select(n => $"{n.Name} {n.Role}")));
            Console.WriteLine($"{name} {hit[0].Bounds}");
            return hit[0].Bounds;
        }
        UiVector2 Mid(UiRect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
        byte[] Hold(UiVector2 p, float seconds)
        {
            Frame(idle with
            {
                MousePosition = p,
                LeftMouseDown = true,
                LeftMousePressed = true
            });
            return Frame(idle with
            {
                MousePosition = p,
                LeftMouseDown = true
            }, seconds);
        }
        void Up(UiVector2 p) => Frame(idle with
        {
            MousePosition = p,
            LeftMouseReleased = true
        });
        void Click(UiRect r)
        {
            var p = Mid(r);
            Hold(p, .05f);
            Up(p);
            Frame();
        }
        void Key(UiKey key)
        {
            Frame(idle with
            {
                KeyEvents = [new(key, true, default)]
            });
            Frame(idle with
            {
                KeyEvents = [new(key, false, default)]
            });
        }
        void Type(string text) => Frame(idle with
        {
            CharEvents = text.Select(x => new UiCharEvent(x)).ToArray()
        });
        int Diff(byte[] before, byte[] after, UiRect box, int tolerance = 0)
        {
            int pixelCount = 0;
            for (int y = (int)box.Y; y < box.Y + box.Height; y++)
                for (int x = (int)box.X; x < box.X + box.Width; x++)
                {
                    var offset = (y * width + x) * 4;
                    for (var i = 0; i < 3; i++)
                        if (Math.Abs(before[offset + i] - after[offset + i]) > tolerance)
                        {
                            pixelCount++;
                            break;
                        }
                }
            return pixelCount;
        }

        Frame();
        Frame();
        Save("header", Frame());
        check(window.DragRegion is { X: 0, Y: 0, Height: ObserverScreen.TitleBarHeight, Width: > 180 and < width - 138 },
            "The native title and drag region stop before the window controls");
        Click(Find("Widget theme", UiAccessibilityRole.ComboBox, true));
        Save("choices", Frame(null, .3f));
        Key(UiKey.Escape);
        foreach (bool email in new[] { true, false })
        {
            Page(email ? "Input" : "Search");
            var r = email ? Find("Email", UiAccessibilityRole.Edit) : Find("Search", UiAccessibilityRole.ComboBox);
            Click(r);
            if (!email)
            {
                Save("search-wait", Frame(null, 1.8f));
                Frame(null, .22f);
                for (int j = 1; j <= 20; j++)
                {
                    var state = Frame(null, .05f);
                    if (j is 2 or 4 or 8 or 20)
                        Save("layers-" + j, state);
                }
                var apps = Find("Apps");
                Click(apps);
                for (int j = 0; j < 20; j++)
                    Frame(null, .05f);
                Save("selected-layer", Frame());
                Key(UiKey.Backspace);
                Frame(null, .4f);
            }
            Type("정세일은");
            for (var i = 0; i < 6; i++)
                Frame(null, .15f);
            var before = Frame();
            Type(new string('f', 65));
            for (var i = 0; i < 6; i++)
                Frame(null, .15f);
            var after = Frame();
            Save(email ? "email" : "search", after);
            var icon = new UiRect(r.X + 12, Mid(r).Y - 10, 24, 20);
            var changed = Diff(before, after, icon, 4);
            check(changed <= 3, $"Long {(email ? "email" : "search")} text does not paint over the leading icon ({changed} pixels)");
            if (email)
            {
                var button = Find("Subscribe");
                var pressed = Hold(Mid(button), .2f);
                Save("subscribe", pressed);
                var margin = new UiRect(button.X - 4, button.Y + button.Height * .35f, 4, button.Height * .3f);
                check(Diff(after, pressed, margin, 24) > 3, "Pressed subscribe button expands beyond its layout slot");
                Up(Mid(button));
                Save("validation-rise", Frame(null, .075f));
                Save("validation-in", Frame(null, .3f));
                Save("validation-wait", Frame(null, 1.65f));
                Save("validation-out", Frame(null, .115f));
                Save("validation-end", Frame(null, .25f));
            }
            Key(UiKey.Escape);
        }
        Page("Accordion");
        Click(Find("Light"));
        Save("pill-rising", Frame(null, .075f));
        Save("pill-morph", Frame(null, .15f));
        Save("pill-arrival", Frame(null, .15f));
        Save("pill-open", Frame(null, .375f));
        check(device.Renderer.LastFrameMetrics is { RepaintPixelCount: > 0 and < 400000, RepaintBounds.X: > 580 },
            "An expanding pill leaves the navigation and code panel untouched");
        var closePill = Find("Close");
        var previousPill = Find("Previous");
        var nextPill = Find("Next");
        check(closePill.X > previousPill.X + 200 && closePill.Y < previousPill.Y &&
            nextPill.X == previousPill.X && nextPill.Y == previousPill.Y + 56,
            "Close sits at the top right while the two navigation buttons share the left column");
        Click(closePill);
        Save("pill-leaving", Frame(null, .075f));
        Save("pill-folding", Frame(null, .16f));
        Save("pill-label", Frame(null, .125f));
        Frame(null, .45f);
        Save("accordion", Frame());
        check(!context.State.NavCursorVisible, "Closing the pill by pointer preserves pointer focus");
        Key(UiKey.Tab);
        check(context.State.NavCursorVisible, "Keyboard navigation restores the focus ring");
        screen.SelectedPage = "Liquid Glass / DateReel";
        Frame();
        Frame();
        Save("date-60", Frame(null, .06f));
        Save("date-180", Frame(null, .12f));
        Save("date-360", Frame(null, .18f));
        Save("date-680", Frame(null, .32f));
        Save("date-1100", Frame(null, .42f));
        var calendar = Frame(null, 2.8f);
        Save("date-ready", calendar);
        UiAccessibilityNode Month() => tree.CaptureSnapshot().Elements.Select(e => e.Node)
            .Single(n => n.Role == UiAccessibilityRole.SpinButton && !n.Offscreen && n.Name == "월");
        var initialMonth = Month();
        Console.WriteLine($"Calendar month {initialMonth.Bounds}");
        var calendarAt = Mid(initialMonth.Bounds);
        Frame(idle with
        {
            MousePosition = calendarAt,
            MouseWheel = -.6f
        });
        Save("date-wheel", Frame(null, .065f));
        check(Month().Value == initialMonth.Value, "The spinning month retains its committed value");
        Frame(null, .1f);
        Frame(null, .1f);
        Save("date-next", Frame(null, .5f));
        check(Month().Value != initialMonth.Value, "The wheel commits a single month on landing");
        Click(initialMonth.Bounds);
        Key(UiKey.DownArrow);
        Save("date-key", Frame(null, .8f));
        check(Month().Value == initialMonth.Value && context.State.NavCursorVisible,
            "The month arrow restores the original value with visible focus");
        Click(Find("Monday, 9:00"));
        Save("date-monday", Frame(null, .2f));
        Save("date-selected", Frame(null, 1.6f));
        Page("Switch");
        var toggle = Find("Notifications", UiAccessibilityRole.Switch);
        var knobAt = new UiVector2(toggle.X + 13, Mid(toggle).Y);
        Save("switch-rest", Frame());
        Save("switch-held", Hold(knobAt, .28f));
        Up(knobAt);
        Frame(null, .08f);
        Save("switch-slide", Frame(null, .08f));
        Save("switch-end", Frame(null, .95f));
        Page("Checkbox");
        var rememberBox = Find("Remember this device", UiAccessibilityRole.Checkbox);
        var boxAt = new UiVector2(rememberBox.X + 9, rememberBox.Y + 9);
        Save("check-rest", Frame());
        Save("check-held", Hold(boxAt, .28f));
        Up(boxAt);
        Save("check-slide", Frame(null, .08f));
        Save("check-end", Frame(null, .95f));
        Page("RangeSlider");
        var brightness = Find("Brightness", UiAccessibilityRole.Slider);
        var sliderMid = Mid(brightness);
        var dragMark = new UiVector2(sliderMid.X + brightness.Width * .23f, sliderMid.Y);
        Save("range-rest", Frame());
        Save("range-held", Hold(dragMark, .28f));
        var dim = idle with
        {
            MousePosition = new(brightness.X + 12, sliderMid.Y),
            LeftMouseDown = true
        };
        Frame(dim);
        Save("range-drag", Frame(dim, .08f));
        Save("range-edge", Frame(dim, .5f));
        Up(dim.MousePosition);
        Save("range-release", Frame(null, .08f));
        Frame(null, 2.1f);
        Save("range-end", Frame(null, 1));
        Page("Tabs");
        var week = Find("Week", UiAccessibilityRole.RadioButton);
        var year = Find("Year", UiAccessibilityRole.RadioButton);
        bool Chosen(string name) => tree.CaptureSnapshot().Elements.Any(e => e.Node is
        { Role: UiAccessibilityRole.RadioButton, Selected: true } && e.Node.Name == GalleryText.Get(name));
        var yearAt = Mid(year);
        var heldTab = idle with
        {
            MousePosition = yearAt,
            LeftMouseDown = true
        };
        Save("tab-rest", Frame());
        Save("tab-wait", Hold(yearAt, .055f));
        Frame(heldTab, .055f);
        Save("tab-hold", Frame(heldTab, .165f));
        check(Chosen("Week"), "Holding another tab does not replace the current selection");
        var weekAt = Mid(week);
        var diagonal = heldTab with
        {
            MousePosition = new(weekAt.X + 10, weekAt.Y - 4)
        };
        Frame(diagonal);
        Save("tab-drag", Frame(diagonal, .195f));
        Up(diagonal.MousePosition);
        Save("tab-up", Frame(null, .075f));
        Frame(null, 1.4f);
        check(Chosen("Week"), "Releasing on the original choice preserves selection");
        Click(year);
        Save("tab-slide", Frame(null, .065f));
        Frame(null, .075f);
        Save("tab-light", Frame(null, .07f));
        Save("tab-landing", Frame(null, .095f));
        Save("tab-restored", Frame(null, 1.3f));
        check(Chosen("Year") && !context.State.NavCursorVisible, "Tapping a tab updates its value without keyboard focus");
        Key(UiKey.LeftArrow);
        Save("tab-key", Frame());
        check(Chosen("Month") && context.State.NavCursorVisible, "Keyboard focus and selection snap to the previous segment");
        Frame(null, 2.1f);
        Frame(null, 1);
        Save("counter-before", Frame());
        Key(UiKey.LeftArrow);
        Save("counter-0", Frame());
        for (int i = 1; i <= 50; i++)
        {
            var rolling = Frame(null, .05f);
            if (i is 1 or 3 or 6 or 9 or 13 or 19 or 25 or 30 or 40 or 50)
                Save("counter-" + i, rolling);
        }
        check(Chosen("Week"), "Rolling the distance keeps the selected week accessible");
        Page("SlideToConfirm");
        var slider = Find("Slide to stop", UiAccessibilityRole.Slider);
        var finger = new UiVector2(slider.X + slider.Height / 2, Mid(slider).Y);
        var slideRest = Frame();
        Save("slide-rest", slideRest);
        var heldThumb = Hold(finger, .24f);
        Save("snooze", heldThumb);
        UiVector2 end = new(slider.X + slider.Width - slider.Height / 2, finger.Y);
        var move = idle with
        {
            MousePosition = Mid(slider),
            LeftMouseDown = true
        };
        Frame(move);
        Save("slide-drag", Frame(move, .065f));
        move = move with
        {
            MousePosition = end
        };
        Frame(move);
        Save("slide-commit", Frame(move, .095f));
        Up(end);
        for (int i = 0; i < 6; ++i)
            Frame(null, .05f);
        Save("slide-land", Frame());
        for (int i = 0; i < 12; ++i)
            Frame(null, .05f);
        var landed = Frame();
        Save("slide-stop", landed);
        // Sample the white disc above its black icon, independently of the shape of that icon.
        var left = new UiRect(finger.X - 16, finger.Y - 34, 32, 16);
        var right = left with
        {
            X = end.X - 16
        };
        check(Diff(slideRest, landed, left, 100) >= 492 && Diff(slideRest, landed, right, 100) >= 492,
            "The track retreats and the stop disc lands on the right");
        Frame(null, 2.1f);
        for (int i = 0; i < 25; ++i)
            Frame(null, .05f);
        var reset = Frame();
        Save("slide-reset", reset);
        check(Diff(slideRest, reset, left, 12) < 12, "The thumb returns to its starting position after the track reopens");
        Page("ButtonGroup");
        var more = Find("More");
        var unpressed = Frame();
        var down = Hold(Mid(more), .22f);
        Save("more", down);
        var edge = new UiRect(more.X - 5, Mid(more).Y - 4, 5, 8);
        check(Diff(unpressed, down, edge, 9) > 4, "The grouped More lens grows past the item without a flat left edge");
        Up(Mid(more));
        Frame(null, .7f);
        Key(UiKey.Escape);
        Frame(null, 1);

        foreach (var (key, name) in new[] { ("Select", "Delivery"), ("Menu", "More"), ("DropdownMenu", "Options"), ("Popover", "Remind me"), ("Dialog", "Spring launch") })
        {
            Page(key);
            var trigger = Find(name, key == "Select" ? UiAccessibilityRole.ComboBox : UiAccessibilityRole.Button);
            Click(trigger);
            var firstPopup = Frame(null, .025f);
            Save(key + "-start", firstPopup);
            if (key != "Dialog")
                check(device.Renderer.LastFrameMetrics.RepaintPixelCount is > 0 and < width * height / 2,
                    $"Opening {key} does not repaint the whole window");
            Save(key + "-middle", Frame(null, .1f));
            Save(key + "-spread", Frame(null, .065f));
            Save(key + "-arrive", Frame(null, .1f));
            Save(key + "-focus", Frame(null, .12f));
            var opened = Frame(null, .85f);
            Save(key + "-end", opened);
            if (key == "Dialog")
                Key(UiKey.Escape);
            else
                Click(new UiRect(trigger.X + trigger.Width + 120, trigger.Y, 12, 12));
            for (var i = 0; i < 7; i++)
                Save(key + "-close" + i, Frame(null, .055f));
            if (key is "Popover" or "DropdownMenu")
            {
                Save(key + "-land", Frame(null, .18f));
                Save(key + "-letters", Frame(null, .12f));
            }
            var returned = Frame(null, 1);
            Save(key + "-rest", returned);
            if (key == "DropdownMenu")
            {
                var center = Mid(trigger);
                var rule = new UiRect(center.X - 74, center.Y + 34, 148, 10);
                check(Diff(returned, opened, rule, 10) >= 124 && Diff(returned, firstPopup, rule, 10) < 18,
                    "The separator fades in with its rows, never ahead of the glass");
            }
        }

        Page("SweepPage");
        int GreenPixels(byte[] frame, UiRect box)
        {
            int green = 0;
            for (int y = (int)box.Y; y < box.Y + box.Height; y++)
                for (int x = (int)box.X; x < box.X + box.Width; x++)
                {
                    int i = 4 * (y * width + x);
                    if (frame[i + 1] > Math.Max(frame[i], frame[i + 2]) + 24)
                        green++;
                }
            return green;
        }

        var pay = Find("Pay now");
        Find("Two tickets · Friday 20:00", UiAccessibilityRole.Label);
        var leftSide = new UiRect(0, 50, 120, height - 50);
        var rightSide = new UiRect(width - 90, 50, 90, height - 50);
        var order = Frame();
        Save("order", order);
        var caption = new UiRect(590, 0, width - 590, ObserverScreen.TitleBarHeight - 1);
        Click(pay);
        Save("paying", Frame(null, .22f));
        // The Gallery example deliberately completes its work after 600 ms of wall time.
        var paid = GalleryText.Get("Back to the order");
        bool Changed() => tree.CaptureSnapshot().Elements.Any(e => e.Node.Name == paid && !e.Node.Offscreen);
        var time = System.Diagnostics.Stopwatch.StartNew();
        while (!Changed() && time.Elapsed.TotalSeconds < 4)
            Frame();
        check(Changed(), "Payment turns the page after the request succeeds");
        var stamp = 0;
        foreach (int mark in new[] { 50, 180, 260, 350, 520, 700, 920, 1360, 2200, 3000, 4280 })
        {
            var wave = Frame(null, (mark - stamp) / 1000f);
            Save("wave-" + mark, wave);
            check(Diff(order, wave, caption, 1) == 0, $"The page sweep stays below the window caption at {mark}ms");
            if (mark == 350)
                check(GreenPixels(wave, pay) > pay.Width * pay.Height * .55f &&
                    GreenPixels(wave, leftSide) < 2000 && GreenPixels(wave, rightSide) < 2000,
                    "The payment lands on the button before the green wave reaches the edges");
            if (mark == 700)
                check(GreenPixels(wave, rightSide) > 12000 && GreenPixels(wave, leftSide) < 5000,
                    "The wave from the payment button reaches the nearer edge first");
            if (mark == 920)
                check(GreenPixels(wave, leftSide) > 25000, "The wave runs across the page to its far edge");
            if (mark == 4280)
                check(GreenPixels(wave, leftSide) == GreenPixels(order, leftSide) &&
                    GreenPixels(wave, rightSide) == GreenPixels(order, rightSide),
                    "The wave releases both edges of the page");
            stamp = mark;
        }
        Click(Find("Back to the order"));
        Frame(null, 1);
        check(!Changed(), "Payment reset returns to the order");
        Page("Badge");
        for (var i = 0; i < 10; i++)
        {
            var point = i < 5 ? idle : idle with
            {
                MousePosition = new(915, 403)
            };
            for (var frame = 0; frame < 5; frame++)
                Frame(point);
            Save("badge-" + i, Frame(point));
        }

        Page("Toaster");
        var beforeToast = Frame();
        for (int i = 0; i < 3; i++)
        {
            Click(Find("Notify"));
            var arrival = Frame(null, .27f);
            Save("arrive-" + i, arrival);
            check(Diff(beforeToast, arrival, caption, 1) == 0, "An incoming toast never displaces window controls");
        }
        var stack = Frame(null, .28f);
        Save("toast", stack);
        check(Diff(beforeToast, stack, caption, 1) == 0, "The toast ripple stays within the page");
        var first = Find("Nora joined the board", UiAccessibilityRole.Group);
        check(first.Y >= ObserverScreen.TitleBarHeight + 16, "Toast positions include the caption inset");
        Save("stack", Frame(idle with
        {
            MousePosition = Mid(first)
        }, .36f));
        check(!tree.CaptureSnapshot().Elements.Any(e => e.Node.Name == GalleryText.Get("Show less")),
            "Hover exposes the close button without expanding the stack");
        Click(first);
        var listed = Frame(null, .5f);
        Save("listed", listed);
        var second = Find("Message sent", UiAccessibilityRole.Group);
        var newest = Find("Nora joined the board", UiAccessibilityRole.Group);
        check(newest.Y > first.Y && second.Y >= newest.Y + newest.Height + 9, "Press opens the stacked toasts as a separated list");
        var clearButton = Find("Clear");
        var hoverClear = idle with
        {
            MousePosition = Mid(clearButton)
        };
        Frame(hoverClear);
        Frame(hoverClear);
        Save("reveal", Frame(hoverClear, .4f));
        var wide = Find("Clear");
        check(wide.Width > clearButton.Width && Find("Show less").Width == 32,
            "Reaching Clear reveals its label and folds Show less into a chevron");
        Frame();
        Frame();
        Frame(null, .45f);
        Click(Find("Show less"));
        Save("folded", Frame(null, .5f));

        Page("ActionButton");
        Click(Find("Edit YAML"));
        Frame();
        var deploy = Find("Deploy");
        var viewport = Find("Live preview", UiAccessibilityRole.Pane);
        var pressedDeploy = Hold(Mid(deploy), .21f);
        Save("deploy-pressed", pressedDeploy);
        Up(Mid(deploy));
        Frame();
        var completedDeploy = Frame(null, .57f);
        Save("deploy-complete", completedDeploy);
        var target = Find("Deploy");
        check(deploy.Width < viewport.Width - 32 && Mid(deploy).X > viewport.X + 60 &&
            Math.Abs(Mid(deploy).X - Mid(target).X) < 1, "The YAML action can swell without clipping either end");
        foreach (var pixels in new[] { pressedDeploy, completedDeploy })
        {
            // Sample the blue directly under the label, outside the white glyphs.
            int offset = (((int)Mid(deploy).Y + 13) * width + (int)Mid(deploy).X) * 4;
            var luminance = .2126 * Linear(pixels[offset]) + .7152 * Linear(pixels[offset + 1]) + .0722 * Linear(pixels[offset + 2]);
            var contrast = 1.05 / (.05 + luminance);
            check(pixels[offset + 2] > 150 && contrast >= 4.5, $"White on the YAML action remains legible ({contrast:F2}:1)");
        }

        static double Linear(byte value)
        {
            double v = value / 255d;
            return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4);
        }

        // Probe the bridge itself. A pair that is too far apart must leave
        // page pixels in the middle, even if both buttons have the same tint.
        foreach (int gap in new[] { 1, 9 })
        {
            var look = new GlassButtonOptions(Width: 120, Appearance: new(GlassMaterial.Tinted, Color: new(248, 213, 160)));
            using var pair = Dux.Row(new UiFlexOptions(gap, UiMainAxisSize.Min),
                Glass.Button("One", () => { }, look), Glass.Button("Two", () => { }, look));
            void Pair(UiImmediateContext ui)
            {
                ui.SupportsBackdropFilters = true;
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), new(21, 22, 24), ui.WhiteTextureId);
                ui.EnableRootViewportContentLayout();
                ui.SetCursorScreenPos(new(500, 100));
                pair.Render(ui);
            }
            device.Capture(Pair, idle);
            var pixels = device.Capture(Pair, idle);
            Save("joined-" + gap, pixels);
            var a = Find("One", menu: true);
            var b = Find("Two", menu: true);
            int idx = ((int)Mid(a).Y * width + (int)((a.X + a.Width + b.X) / 2)) * 4;
            int green = pixels[idx + 1];
            check(gap == 1 ? green > 100 : green < 50, $"The joint follows the {gap}px gap ({green})");
        }

        // A motion may still be playing on some pages. Submit its exact same
        // state to every swapchain image so a running animation cannot mask an
        // unconditional whole-window repair.
        foreach (var entry in GlassGallery.All)
        {
            screen.SelectedPage = entry.Page;
            Frame();
            using var captured = device.Build(Draw, idle, deltaTime: .1f);
            var expected = full.Render(captured);
            // Submitting the same upload twice is an actual texture edit.
            var repeat = captured with { TextureUpdates = UiPooledList<UiTextureUpdate>.FromArray([]) };
            for (int i = 0; i <= device.Renderer.ValidationSwapchainImageCount; i++)
            {
                var actual = device.Render(i == 0 ? captured : repeat);
                frames++;
                if (!expected.AsSpan().SequenceEqual(actual))
                    throw new InvalidOperationException($"{entry.Page} differs on repeated submission {i}.");
            }
            check(screen.SelectedPage == entry.Page && device.Renderer.LastFrameMetrics is
                { RepaintPixelCount: 0, RepaintRegionCount: 0, RepaintBounds.Width: 0 },
                $"{entry.Name} preserves a previously rendered frame ({screen.SelectedPage}, {device.Renderer.LastFrameMetrics.RepaintPixelCount} pixels)");
        }
        Console.WriteLine($"Compared {frames} frames against full rendering");
    }
}
