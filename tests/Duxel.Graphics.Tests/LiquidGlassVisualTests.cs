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

    internal static void Run(string output, Action<bool, string> check, bool focusOnly)
    {
        const int width = 1440, height = 900;
        using var locale = GalleryText.Use(GalleryLanguage.Korean);
        using var device = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var screen = new ObserverScreen(ObserverServices.CreateWindows(), requestLanguage: static _ => { },
            controlsInTitleBar: true) { FreezeDiagnosticText = true };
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
        float displayScale = 1;
        var textSettings = UiTextSettings.Default;
        byte[] Frame(UiInputState? input = null, float dt = 1f / 60)
        {
            using var data = device.Build(Draw, input, deltaTime: dt, textSettings: textSettings, displayScale: displayScale);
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

        var savedPage = screen.SelectedPage;
        var savedShell = screen.GalleryTheme;
        var savedTheme = screen.WidgetTheme;
        screen.SelectedPage = "macOS / SearchBox";
        foreach (var name in new[] { "Fluent 2", "Material 3", "Liquid Glass" })
        {
            screen.GalleryTheme = Widget.GetTheme(name);
            Frame();
            Frame(null, .32f);
            var titleSwitch = Find("V-Sync", UiAccessibilityRole.Switch, menu: true);
            check(Mid(titleSwitch).Y == ObserverScreen.TitleBarHeight * .5f
                && screen.PageOrigin.Y == ObserverScreen.TitleBarHeight + 8,
                $"{name} fits in the Windows caption without displacing the example");
            if (name == "Material 3")
                check(titleSwitch.Height == 48, "The Material title switch keeps its full hit area");
        }
        screen.GalleryTheme = screen.WidgetTheme = Widget.GetTheme("Liquid Glass");
        CheckTitleSwitch();
        void CheckTitleSwitch()
        {
            // The Light mode switch sits inside both a theme selector and a tooltip.
            // The lifted lens crosses the track on the left when off, on the right when on.
            const int trackWidth = 54, trackHeight = 24, captionStart = trackWidth + 6;
            screen.SelectedPage = "Widget.Switch";
            Frame();
            foreach (bool on in new[] { false, true })
            {
                Frame(null, .6f);
                var rest = Frame();
                var bounds = Find("Toggle theme", UiAccessibilityRole.Switch, menu: true);
                if (!on)
                {
                    check(bounds.Height == trackHeight, "All four title switches use the regular control size");
                    // Layout centers can agree even when the glyphs sit too high.
                    int first = height, last = -1;
                    for (int row = (int)bounds.Y; row < bounds.Y + bounds.Height; row++)
                        for (int col = (int)bounds.X + captionStart; col < bounds.X + bounds.Width; col++)
                        {
                            var index = (row * width + col) * 4;
                            if (rest[index + 1] < 96) continue;
                            first = Math.Min(first, row);
                            last = Math.Max(last, row);
                        }
                    check(last > first && MathF.Abs((first + last + 1) * .5f - Mid(bounds).Y) <= 1,
                        $"Light mode glyphs {first}..{last} line up with the switch at {Mid(bounds).Y}");
                }
                var drag = window.DragRegion;
                float x = bounds.X, y = Mid(bounds).Y - trackHeight / 2;
                var point = new UiVector2(x + (on ? trackWidth - 16 : 16), Mid(bounds).Y);
                var held = Hold(point, .28f);
                string name = on ? "title-switch-on" : "title-switch-off";
                Save(name + "-rest", rest);
                Save(name + "-held", held);
                int top = Diff(rest, held, new(x, y - 3, trackWidth, 3), 2);
                int bottom = Diff(rest, held, new(x, y + trackHeight, trackWidth, 4), 2);
                int side = Diff(rest, held, new(on ? x + trackWidth : x - 6, y, 6, trackHeight), 2);
                check(top > 12 && bottom > 12 && side > 12,
                    $"{name} paints the lifted lens beyond the track (top {top}, bottom {bottom}, side {side})");
                // A faint shadow reaches the first glyph when on. A moving glyph
                // changes the foreground by much more than the shadow does.
                check(Find("Toggle theme", UiAccessibilityRole.Switch, menu: true) == bounds &&
                    window.DragRegion == drag && bounds.Width > captionStart &&
                    Diff(rest, held, new(x + captionStart, y, bounds.Width - captionStart, trackHeight), 24) == 0,
                    $"{name} preserves the switch bounds, caption and title drag region while held");
                Up(point);
                Frame();
                check((context.GetStyle().FluentColorScheme == UiFluentColorScheme.Light) != on,
                    $"{name} changes the color scheme on release");
                Frame(null, .6f);
                Click(new(x - 4, y + 8, 4, 4));
                check((context.GetStyle().FluentColorScheme == UiFluentColorScheme.Light) != on,
                    $"{name} leaves the overhang outside the click target");
            }
            Frame(null, .6f);
        }

        // The same editor appears on its own, within a column and on the
        // comparison page. Its focus ring belongs outside the editing bounds.
        foreach (bool light in new[] { false, true })
        foreach (string key in new[] { "Widget.TextField", "Widget.Text", SharedWidgetsPage.PageTitle, DeskGallery.Prefix + "SearchBox" })
        {
            context.SetTheme((light ? UiCompiledDesign.Windows11 : UiCompiledDesign.Windows11Dark).Theme);
            bool search = key == DeskGallery.Prefix + "SearchBox";
            string sample = (light ? "light-" : "") + (search ? "SearchBox" : key);
            screen.SelectedPage = key;
            Frame();
            Frame(null, .4f);
            var field = search ? Find("Search", UiAccessibilityRole.SearchBox) : Find("Display name", UiAccessibilityRole.Edit);
            var before = Frame();
            Save(sample + "-idle", before);
            Click(field);
            var active = Frame();
            Save(sample + "-focus", active);
            if (search) Type("서울");
            Frame(idle with { KeyEvents = [new(UiKey.A, true, KeyModifiers.Ctrl)] });
            var selected = Frame(idle with { KeyEvents = [new(UiKey.A, false, default)] });
            Save(sample + "-selected", selected);
            Type("가");
            var typed = Frame();
            Save(sample + "-type", typed);
            int x = (int)field.X, y = (int)field.Y, w = (int)field.Width, h = (int)field.Height;
            // Count accent pixels inside the editing line. Subpixel text can
            // be blue too, so keep the first and last line rows in the check.
            int CaretRows(byte[] image)
            {
                int rows = 0;
                for (int py = y + 2; py < y + h - 2; py++)
                    for (int px = x + 3; px < x + w - 3; px++)
                    {
                        int offset = (py * width + px) * 4;
                        if (image[offset + 2] - image[offset] <= 195 ||
                            Math.Abs(image[offset + 1] - 122) > 35) continue;
                        rows++;
                        break;
                    }
                return rows;
            }
            int initialBar = CaretRows(active), selectedBar = CaretRows(selected), typedBar = CaretRows(typed);
            check(initialBar == 16 && selectedBar == 0 && typedBar == 16,
                $"{sample} shows a full accent caret only for insertion ({initialBar}, {selectedBar}, {typedBar})");
            foreach (var image in new[] { active, selected, typed })
            {
                int top = Diff(before, image, new(x + 9, y - 3, w - 18, 3), 15);
                int bottom = Diff(before, image, new(x + 9, y + h, w - 18, 3), 15);
                int leftEdge = Diff(before, image, new(x - 3, y + 8, 3, h - 16), 15);
                int rightEdge = Diff(before, image, new(x + w, y + 8, 3, h - 16), 15);
                check(top >= (w - 18) * 2 && bottom >= (w - 18) * 2 &&
                    leftEdge >= (h - 16) * 2 && rightEdge >= (h - 16) * 2,
                    $"{sample} has a complete external focus ring ({top}, {rightEdge}, {bottom}, {leftEdge})");
                // AppKit's rounded text bezel spans one more pixel inside the field.
                int inset = search ? 16 : 12;
                int inner = Diff(before, image, new(x + inset, y, w - 2 * inset, 1), 15);
                int next = Diff(before, image, new(x + inset, y + 1, w - 2 * inset, 1), 15);
                check(inner == w - 2 * inset && next == 0, $"{sample} draws one inner pixel ({inner}, {next})");
                foreach (int cx in new[] { x - 3, x + w - 6 })
                    foreach (int cy in new[] { y - 3, y + h - 6 })
                    {
                        int arc = Diff(before, image, new(cx, cy, 9, 9), 15);
                        int outer = Diff(before, image, new(cx < x ? cx : cx + 8, cy < y ? cy : cy + 8, 1, 1), 15);
                        check((search ? arc is >= 36 and <= 40 : arc is >= 54 and <= 58) && outer == 0,
                            $"{sample} draws a rounded corner at {cx}, {cy} ({arc} pixels)");
                    }
            }
            Click(new(field.X + field.Width + 15, field.Y, 4, 4));
            var blurred = Frame();
            Save(sample + "-blur", blurred);
            check(Diff(before, blurred, new(x - 3, y - 3, w + 6, 3), 0) == 0 &&
                Diff(before, blurred, new(x - 3, y + h, w + 6, 3), 0) == 0 &&
                Diff(before, blurred, new(x - 3, y, 3, h), 0) == 0 &&
                Diff(before, blurred, new(x + w, y, 3, h), 0) == 0,
                $"{sample} restores the entire background around the field on blur");
            if (search)
            {
                Click(field);
                Click(Find("Clear search"));
                Click(new(field.X + field.Width + 15, field.Y, 4, 4));
            }
            else if (!light)
            {
                Click(field);
                Frame(idle with { KeyEvents = [new(UiKey.A, true, KeyModifiers.Ctrl)] });
                Frame(idle with { KeyEvents = [new(UiKey.A, false, default)] });
                Type("Duxel");
                Click(new(field.X + field.Width + 15, field.Y, 4, 4));
            }
        }

        CheckEditorScales();
        void CheckEditorScales()
        {
            // The Gallery can move between monitors without being reopened. Check
            // the same editor with independent text and framebuffer scales. Use
            // actual device pixels to catch square corners or a clipped blue edge.
            context.SetTheme(UiCompiledDesign.Windows11Dark.Theme);
            screen.SelectedPage = "Widget.Text";
            foreach (var factor in new[] { 1.25f, 1.5f, 1.75f, 2f })
            {
                displayScale = factor;
                textSettings = UiTextSettings.Default with { Scale = 1.14f };
                context.SetContentScale(factor);
                var sample = $"dpi-{(int)(factor * 100)}";
                Frame();
                Frame(null, .4f);
                var field = Find("Display name", UiAccessibilityRole.Edit, menu: true);
                var before = Frame();
                Save(sample + "-idle", before);
                Click(field);
                var focused = Frame();
                Save(sample + "-focus", focused);
                int left = Pixel(field.X) - Pixel(3), right = left + Pixel(field.Width) + 2 * Pixel(3);
                int top = Pixel(field.Y) - Pixel(3), bottom = top + Pixel(field.Height) + 2 * Pixel(3);
                int cx = (left + right) / 2, cy = (top + bottom) / 2;
                int span = Pixel(8), side = Pixel(2);
                int Pixel(float coordinate) => (int)MathF.Round(coordinate * factor);
                int Changed(int x, int y, int w, int h) => Diff(before, focused, new(x, y, w, h), 15);
                foreach (int count in new[] { Changed(left - 1, cy, span, 1), Changed(right - span + 1, cy, span, 1),
                    Changed(cx, top - 1, 1, span), Changed(cx, bottom - span + 1, 1, span) })
                    check(Math.Abs(count - Pixel(4)) <= 1, $"{sample} stroke width is four points ({count} px)");
                foreach (int x in new[] { left, right - span })
                    foreach (int y in new[] { top, bottom - span })
                    {
                        int ink = Changed(x, y, span, span);
                        int tip = Changed(x == left ? x : right - side, y == top ? y : bottom - side, side, side);
                        check(tip == 0 && ink > span * span * .45f && ink < span * span * .85f,
                            $"{sample} has a continuous round corner at {x}, {y} ({ink} pixels, tip {tip})");
                    }
                int peak = 0;
                for (int i = 0; i < span; i++)
                    for (int j = 0; j < span; j++)
                    {
                        Compare(right - 1 - j, top + i);
                        Compare(right - 1 - j, bottom - 1 - i);
                        Compare(left + j, bottom - 1 - i);
                        void Compare(int x, int y)
                        {
                            int reference = ((top + i) * width + left + j) * 4;
                            int target = (y * width + x) * 4;
                            for (int c = 0; c < 3; c++)
                                peak = Math.Max(peak, Math.Abs(focused[target + c] - focused[reference + c]));
                        }
                    }
                // Allow only integer channel rounding at a sampled texel.
                check(peak <= 2, $"{sample} mirrored focus corners agree (largest RGB difference {peak})");
                Click(new(field.X + field.Width + 15, field.Y, 4, 4));
                var blurred = Frame();
                Save(sample + "-blur", blurred);
                check(Diff(before, blurred, new(left - 1, top - 1, right - left + 2, bottom - top + 2)) == 0,
                    $"{sample} restores the editor and its surroundings on blur");
            }
            displayScale = 1;
            textSettings = UiTextSettings.Default;
            context.SetContentScale(1);
        }

        void CheckCheckboxCaption()
        {
            screen.SelectedPage = "Widget.Checkbox";
            foreach (var (factor, textScale) in new[] { (1f, 1f), (1.25f, 1f), (1.5f, 1f), (1.75f, 1f), (2f, 1f),
                (1f, 1.14f), (1.25f, 1.14f), (1.5f, 1.14f), (1.75f, 1.14f), (2f, 1.14f) })
            {
                context.SetContentScale(displayScale = factor);
                textSettings = UiTextSettings.Default with { Scale = textScale };
                Frame();
                Frame(null, .4f);
                var box = Find("Play a sound", UiAccessibilityRole.Checkbox, menu: true);
                var sample = $"checkbox-{factor * 100:F0}-{textScale * 100:F0}";
                var rest = Frame();
                Save(sample, rest);
                // The line box includes font leading. Compare the visible Korean
                // glyphs with the center of the indicator in framebuffer pixels.
                int top = height, bottom = -1;
                int Pixel(float v) => (int)MathF.Round(v * factor);
                int x0 = Pixel(box.X + 20), x1 = Pixel(box.X + box.Width);
                int y0 = Pixel(box.Y - 2), y1 = Pixel(box.Y + box.Height + 2);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    if (rest[(y * width + x) * 4 + 1] < 128) continue;
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
                float center = (top + bottom + 1) * .5f;
                var mid = (box.Y + box.Height * .5f) * factor;
                check(bottom > top && MathF.Abs(center - mid) <= .5f,
                    $"{sample} centers Korean ink [{top}, {bottom}] on the mark at {mid}");
                var point = new UiVector2(box.X + 8, box.Y + box.Height * .5f);
                var held = Hold(point, .09f);
                Up(point);
                var after = Frame(null, .32f);
                // Every toggle supplies a checked image, even if this case
                // started unchecked. Compare the blue bezel on the same pixels.
                int bezelTop = height, bezelBottom = -1;
                for (int y = y0; y < y1; y++)
                for (int x = Pixel(box.X); x < Pixel(box.X + 16); x++)
                {
                    int i = (y * width + x) * 4;
                    if (Math.Max(rest[i + 2] - rest[i], after[i + 2] - after[i]) < 120) continue;
                    bezelTop = Math.Min(bezelTop, y);
                    bezelBottom = Math.Max(bezelBottom, y);
                }
                float bezel = (bezelTop + bezelBottom + 1) * .5f;
                check(bezelBottom > bezelTop && MathF.Abs(center - bezel) <= .5f,
                    $"{sample} centers the label at {center} on the painted bezel at {bezel}");
                var caption = new UiRect(x0, y0, x1 - x0, y1 - y0);
                check(Diff(rest, held, caption) == 0 && Diff(rest, after, caption) == 0 &&
                    Diff(rest, after, new(Pixel(box.X), y0, Pixel(16), y1 - y0)) > 0,
                    $"{sample} changes the checkmark without moving the caption");
            }
            displayScale = 1;
            textSettings = UiTextSettings.Default;
            context.SetContentScale(1);
        }
        CheckCheckboxCaption();

        screen.GalleryTheme = savedShell;
        screen.WidgetTheme = savedTheme;
        screen.SelectedPage = savedPage;
        if (focusOnly)
        {
            Console.WriteLine($"Compared {frames} focus frames against full rendering");
            return;
        }
        Frame();
        Frame();
        Save("header", Frame());
        check(window.DragRegion is { X: 0, Y: 0, Height: ObserverScreen.TitleBarHeight, Width: > 180 and < width - 138 },
            "The native title and drag region stop before the window controls");
        Click(Find("Example filter", UiAccessibilityRole.ComboBox, true));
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
            // The 28-point desktop field reserves 8pt of inset, a 16pt icon
            // and an 8pt gap. The search field centers its lens at x + 25.
            var icon = email ? new UiRect(r.X + 5, Mid(r).Y - 10, 26, 20)
                : new UiRect(r.X + 12, Mid(r).Y - 10, 26, 20);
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
        // Revealing the page also scrolls the sidebar. Finish its scrollbar
        // transition on every image before measuring damage from the pill.
        Frame(null, .65f);
        for (int i = 0; i < device.Renderer.ValidationSwapchainImageCount; ++i)
            Frame();
        check(device.Renderer.LastFrameMetrics.RepaintPixelCount == 0,
            "The sidebar and accordion are idle before opening the pill");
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
        CheckCaption("Remember this device", save: true);
        CheckCaption("Show file extensions");
        CheckCaption("Circle");

        void CheckCaption(string name, bool save = false)
        {
            var box = Find(name, UiAccessibilityRole.Checkbox);
            var text = new UiRect(box.X + 20, box.Y - 3, box.Width - 17, box.Height + 6);
            var mark = box with { Width = 16 };
            var rest = Frame();
            if (save) Save("check-rest", rest);
            var colors = new HashSet<byte>();
            for (int y = (int)text.Y; y < text.Y + text.Height; y++)
                for (int x = (int)text.X; x < text.X + text.Width; x++)
                    colors.Add(rest[(y*width+x) * 4 + 1]);
            check(colors.Count >= 5, $"{name} has visible caption ink");

            var before = rest;
            foreach (bool onText in new[] { false, true })
            {
                var p = new UiVector2(box.X + (onText ? box.Width * .68f : 8), Mid(box).Y);
                string target = onText ? "caption" : "mark";
                var down = idle with { MousePosition = p, LeftMouseDown = true };
                var pressed = Frame(down with { LeftMousePressed = true });
                var held = Frame(down, .28f);
                if (save && !onText) Save("check-held", held);
                var released = Frame(idle with { MousePosition = p, LeftMouseReleased = true });
                var after = Frame(null, .08f);
                if (save && !onText) Save("check-slide", after);
                var end = Frame(null, .95f);
                if (save && !onText) Save("check-end", end);
                check(Diff(before, held, mark) > 0 && Diff(before, end, mark) > 0,
                    $"{name} responds to pressing and releasing its {target}");
                check(Find(name, UiAccessibilityRole.Checkbox) == box &&
                    Diff(rest, pressed, text) == 0 && Diff(rest, held, text) == 0 && Diff(rest, released, text) == 0 &&
                    Diff(rest, after, text) == 0 && Diff(rest, end, text) == 0,
                    $"{name} keeps the same caption pixels through a click on its {target}");
                before = end;
            }
            check(Diff(rest, before, mark) == 0, $"{name} returns to its original check state");
        }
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
            // The crest is already entering the far strip at 700 ms with
            // the desktop button. Check the near strip one sample earlier.
            if (mark == 520)
                check(GreenPixels(wave, rightSide) > 12000 && GreenPixels(wave, leftSide) < 5000,
                    "The wave from the payment button reaches the nearer edge first");
            if (mark == 700)
                check(GreenPixels(wave, rightSide) > 12000 && GreenPixels(wave, leftSide) < 25000,
                    "The near edge is covered while the crest travels toward the far edge");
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

        // Equal resting positions on the pixel grid must paint the same
        // rail, shadow and thumb. A full point still moves the control.
        CheckSliderPixels();
        void CheckSliderPixels()
        {
            using var left = Glass.Slider("Left", new UiState<float>(138.65f).Binding, maximum : 323, width : 343);
            using var right = Glass.Slider("Right", new UiState<float>(139.35f).Binding, maximum : 323, width : 343);
            using var next = Glass.Slider("Next", new UiState<float>(140).Binding, maximum : 323, width : 343);
            void DrawSliders(UiImmediateContext ui)
            {
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), new(30, 30, 30), ui.WhiteTextureId);
                ui.EnableRootViewportContentLayout();
                ui.SetCursorScreenPos(new(320, 100));
                left.Render(ui);
                ui.SetCursorScreenPos(new(320, 180));
                right.Render(ui);
                ui.SetCursorScreenPos(new(320, 260));
                next.Render(ui);
            }
            device.Capture(DrawSliders, idle);
            var pixels = device.Capture(DrawSliders, idle);
            Save("slider-pixels", pixels);
            var rows = tree.CaptureSnapshot().Elements.Where(e => e.Node.Role == UiAccessibilityRole.Slider)
                .Select(e => e.Node.Bounds).OrderBy(r => r.Y).ToArray();
            if (rows is not [var first, var second, var third] ||
                rows.Any(r => r.Width != 343 || r.Height != 16) ||
                second.Y - first.Y != 80 || third.Y - second.Y != 80)
                throw new InvalidOperationException("Unexpected slider test geometry.");
            ReadOnlySpan<byte> Row(UiRect bounds, int offset) =>
                pixels.AsSpan((((int)bounds.Y + offset) * width + (int)bounds.X) * 4, (int)bounds.Width * 4);
            bool matches = true, moved = false;
            for (int y = -20; y < 36; y++)
            {
                matches &= Row(first, y).SequenceEqual(Row(second, y));
                moved |= !Row(second, y).SequenceEqual(Row(third, y));
            }
            check(matches && moved,
                "The resting Liquid Glass slider aligns its fill, shadow and thumb to one pixel grid");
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
        var pages = GlassGallery.All.Select(static e => (e.Page, e.Name))
            .Concat(DeskGallery.All.Select(static e => (e.Page, e.Name)));
        foreach (var entry in pages)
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
