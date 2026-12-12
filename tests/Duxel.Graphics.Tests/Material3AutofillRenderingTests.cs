using System.Numerics;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3AutofillRenderingTests
{
    private const int Width = 400;
    private const int Height = 220;

    internal static void Run(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var palette = new UiForcedColorPalette(new(4, 8, 16), new(240, 230, 220), new(110, 120, 130),
            new(10, 90, 180), new(250, 240, 230), new(30, 200, 220), new(20, 30, 40), new(210, 220, 230));
        var darkForced = Material3Theme.Dark with { Theme = palette.Apply(Material3Theme.Dark.Theme) };

        foreach (var (design, kind) in new[]
        {
            (Material3Theme.Light, "filled"),
            (Material3Theme.Light, "multiline"),
            (Material3Theme.Light, "horizontal-gradient"),
            (Material3Theme.Light, "vertical-gradient"),
            (Material3Theme.Light, "diagonal-clamp"),
            (Material3Theme.Light, "diagonal-repeated"),
            (Material3Theme.Light, "diagonal-mirror"),
            (Material3Theme.Light, "diagonal-decal"),
            (Material3Theme.Light, "radial-gradient"),
            (Material3Theme.Light, "radial-repeated"),
            (Material3Theme.Light, "radial-mirror"),
            (Material3Theme.Light, "radial-decal"),
            (Material3Theme.Dark, "coincident-clamp"),
            (Material3Theme.Dark, "coincident-repeated"),
            (Material3Theme.Dark, "coincident-decal"),
            (Material3Theme.Dark, "sweep-gradient"),
            (Material3Theme.Light, "horizontal-stops"),
            (Material3Theme.Light, "vertical-even-stops"),
            (Material3Theme.Light, "diagonal-stops-mirror"),
            (Material3Theme.Light, "radial-stops-decal"),
            (Material3Theme.Dark, "sweep-stops"),
            (Material3Theme.Dark, "coincident-stops-clamp"),
            (Material3Theme.Dark, "coincident-stops-repeated"),
            (Material3Theme.Dark, "coincident-stops-decal"),
            (Material3Theme.Light, "layered-brush"),
            (Material3Theme.Light, "multiply-brush"),
            (Material3Theme.Dark, "custom-brush"),
            (Material3Theme.Light, "checker-shader"),
            (Material3Theme.Light, "custom-shader"),
            (Material3Theme.Dark, "secure"),
            (darkForced, "forced"),
            (darkForced, "forced-brush")
        })
        {
            fixture.Context.SetDesign(design);
            var vertical = kind is "vertical-gradient" or "vertical-even-stops";
            var sweep = kind is "sweep-gradient" or "sweep-stops";
            var multiline = kind == "multiline" || vertical || sweep;
            var original = multiline ? "First line\nSecond line" : "Demo text";
            var value = new UiState<string>(original);
            var tint = new UiColor(255, 235, 59, 77);
            var options = new Material3TextFieldOptions(ReducedMotion: true, AutofillHint: "fixture");
            var customCaptures = 0;
            var customBounds = default(UiRect);
            var version = 0ul;
            var baseBrushColor = new UiColor(229, 43, 77, 153);
            var topBrushColor = new UiColor(57, 188, 197, 112);
            var editedBrushColor = new UiColor(222, 218, 80, 160);
            if (kind == "checker-shader")
                options = options with { AutofillHighlightBrush = new(Checker: new(baseBrushColor, topBrushColor, CellSize: 40)) };
            if (kind == "custom-shader")
            {
                options = options with
                {
                    AutofillHighlightBrush = new()
                    {
                        CreateShader = () => new(ReferenceProgram.Value, size =>
                        {
                            customBounds = new(0, 0, size.X, size.Y);
                            return new(Channels(baseBrushColor), Channels(version == 0 ? topBrushColor : editedBrushColor),
                                new(.5f, 0, 0, 0));
                        }, Matrix3x2.CreateTranslation(24, 0))
                    }
                };
            }
            if (kind is "layered-brush" or "multiply-brush")
            {
                options = options with
                {
                    AutofillHighlightColor = new UiColor(255, 0, 255, 255),
                    AutofillHighlightBrush = new([new(Color: baseBrushColor),
                        new(Gradient: new(topBrushColor, topBrushColor, topBrushColor),
                            BlendMode: kind == "multiply-brush" ? UiBrushBlendMode.Multiply : UiBrushBlendMode.SrcOver)])
                };
            }
            if (kind is "custom-brush" or "forced-brush")
            {
                options = options with
                {
                    AutofillHighlightBrush = new()
                    {
                        ContentVersion = () => version,
                        Paint = (context, bounds) =>
                        {
                            customCaptures++;
                            customBounds = bounds;
                            context.Frame(new(-5, -5, bounds.Width * .5f + 5, bounds.Height + 10), baseBrushColor, default, 0, 0);
                            context.Frame(new(bounds.Width * .5f, -5, bounds.Width * .5f + 5, bounds.Height + 10),
                                version == 0 ? topBrushColor : editedBrushColor, default, 0, 0);
                        }
                    }
                };
            }
            if (multiline)
            {
                tint = new UiColor(128, 203, 196, 77);
                options = options with { LineLimits = new(2, 2), AutofillHighlightColor = tint };
            }
            var diagonal = kind.StartsWith("diagonal-", StringComparison.Ordinal);
            var radial = kind.StartsWith("radial-", StringComparison.Ordinal);
            var coincident = kind.StartsWith("coincident-", StringComparison.Ordinal);
            var hasStops = kind.Contains("-stops", StringComparison.Ordinal);
            if (diagonal || radial || coincident || hasStops || vertical || sweep || kind is "horizontal-gradient" or "forced")
            {
                var gradientKind = radial ? Material3AutofillGradientKind.Radial : sweep || kind == "forced"
                    ? Material3AutofillGradientKind.Sweep : Material3AutofillGradientKind.Linear;
                var tileMode = kind.EndsWith("-repeated", StringComparison.Ordinal) ? UiGradientTileMode.Repeated
                    : kind.EndsWith("-mirror", StringComparison.Ordinal) ? UiGradientTileMode.Mirror
                    : kind.EndsWith("-decal", StringComparison.Ordinal) ? UiGradientTileMode.Decal : UiGradientTileMode.Clamp;
                options = options with
                {
                    AutofillHighlightColor = new UiColor(255, 0, 255, 255),
                    AutofillHighlightGradient = new(new(250, 43, 31, 102), new(31, 250, 43, 102),
                        new(43, 31, 250, 102), .65f, Vertical: vertical, Kind: gradientKind,
                        CenterX: radial ? 180 : null, Radius: radial ? 62 : null,
                        StartX: diagonal || coincident ? 90 : null, StartY: diagonal || coincident ? 3 : null,
                        EndX: diagonal ? 145 : coincident ? 90 : null, EndY: diagonal ? 30 : coincident ? 3 : null,
                        TileMode: tileMode, Stops: hasStops ? TestStops(positions: !vertical) : null)
                };
            }
            var trailing = Material.FilledIconButton("Fixture action", Material3Symbol.Close, static () => { });
            using var field = kind switch
            {
                "secure" => Material.OutlinedSecureTextField("입력란", value.Binding, options, width: 302, trailingContent: trailing),
                "filled" or "horizontal-gradient" or "radial-gradient" => Material.TextField("입력란", value.Binding, options, width: 302, trailingContent: trailing),
                _ => Material.OutlinedTextField("입력란", value.Binding, options, width: 302, trailingContent: trailing)
            };
            var provider = new Provider();
            fixture.Context.SetTextAutofillProvider(provider);

            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 24);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), new(46, 115, 91), ui.WhiteTextureId);
                field.Render(ui);
            }
            byte[] Frame(params UiKeyEvent[] keys)
            {
                if (keys.Length == 0)
                    return fixture.Capture(Draw);
                var state = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, keys, [], default, default);
                return fixture.Capture(Draw, state);
            }
            UiAccessibilityElement Find(string label, UiAccessibilityRole role) =>
                tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == label && e.Node.Role == role);
            void Send(UiAccessibilityElement element, UiAccessibilityAction action)
            {
                if (tree.RequestAction(element.Node.Id, element.RuntimeId, action, wait: false) != UiAccessibilityResult.Success)
                    throw new InvalidOperationException($"Could not queue {action} for {element.Node.Name}.");
            }

            Frame();
            var input = Find("입력란", UiAccessibilityRole.Edit);
            Send(input, UiAccessibilityAction.Focus);
            var before = Frame();
            var bounds = input.Node.Bounds;
            var slot = Find("Fixture action", UiAccessibilityRole.Button).Node.Bounds;
            Frame(new UiKeyEvent(UiKey.ContextMenu, true, KeyModifiers.None));
            Send(Find("Autofill", UiAccessibilityRole.MenuItem), UiAccessibilityAction.Invoke);
            Frame();
            var operation = fixture.Context.State.TextAutofill ?? throw new InvalidOperationException("No autofill request was recorded.");
            provider.Result.SetResult(original);
            operation.Completion.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
            var filled = Frame();
            var x = (int)bounds.X + 24;
            var y = (int)(bounds.Y + bounds.Height) - 8;
            var cornerX = (int)bounds.X;
            var cornerY = (int)bounds.Y;
            var slotX = (int)(slot.X + slot.Width / 2);
            var slotY = (int)(slot.Y + slot.Height / 2);
            if (kind is "forced" or "forced-brush")
            {
                var marker = Pixel(filled, (int)(bounds.X + bounds.Width / 2), (int)bounds.Y + 3);
                check(Pixel(filled, x, y) == Pixel(before, x, y) &&
                    Pixel(filled, slotX, slotY) == Pixel(before, slotX, slotY) &&
                    marker == Rgb(palette.Highlight),
                    $"Forced colors keeps the fill and slot unchanged and paints an inset marker ({marker:X6})");
                if (kind == "forced-brush")
                    check(customCaptures == 0, "Forced colors bypasses the custom autofill paint callback");
            }
            else if (kind is "layered-brush" or "multiply-brush")
            {
                var background = Pixel(before, x, y);
                var expected = kind == "multiply-brush" ? Multiply(background, baseBrushColor, topBrushColor)
                    : Blend(Blend(background, baseBrushColor), topBrushColor);
                check(Near(Pixel(filled, x, y), expected), $"The {kind} composites solid and gradient layers in the selected mode");
                check(Near(Pixel(filled, cornerX, cornerY), Pixel(before, cornerX, cornerY)),
                    "The layered autofill brush is clipped once to the rounded field");
            }
            else if (kind == "custom-brush")
            {
                var right = (int)(bounds.X + bounds.Width * .75f);
                check(customBounds.X == 0 && customBounds.Y == 0 && MathF.Abs(customBounds.Width - bounds.Width) < 1
                    && MathF.Abs(customBounds.Height - bounds.Height) < 1 && customCaptures == 1,
                    "A custom brush receives the original field size in local coordinates");
                check(Near(Pixel(filled, x, y), Blend(Pixel(before, x, y), baseBrushColor))
                    && Near(Pixel(filled, right, y), Blend(Pixel(before, right, y), topBrushColor))
                    && Near(Pixel(filled, cornerX, cornerY), Pixel(before, cornerX, cornerY))
                    && Pixel(filled, cornerX - 1, y) == Pixel(before, cornerX - 1, y),
                    "The custom brush paints both halves and stays inside the rounded field");
                Frame();
                check(customCaptures == 1, "A stable autofill brush reuses its captured paint");
                version++;
                var updated = Frame();
                check(customCaptures == 2 && Near(Pixel(updated, right, y), Blend(Pixel(before, right, y), editedBrushColor)),
                    "Changing a custom brush version invalidates its cached paint");
            }
            else if (kind is "checker-shader" or "custom-shader")
            {
                var right = kind == "checker-shader" ? x + 40 : (int)(bounds.X + bounds.Width * .75f);
                var leftColor = kind == "checker-shader" && (int)((y + .5f - bounds.Y) / 40) % 2 != 0
                    ? topBrushColor : baseBrushColor;
                var rightColor = leftColor == topBrushColor ? baseBrushColor : topBrushColor;
                var leftPixel = Pixel(filled, x, y);
                var rightPixel = Pixel(filled, right, y);
                check(Near(leftPixel, Blend(Pixel(before, x, y), leftColor)) &&
                    Near(rightPixel, Blend(Pixel(before, right, y), rightColor)) &&
                    Near(Pixel(filled, cornerX, cornerY), Pixel(before, cornerX, cornerY)),
                    $"The {kind} paints both colors and clips the rounded edge ({leftPixel:X6}/{rightPixel:X6})");
                if (kind == "custom-shader")
                {
                    var translated = (int)(bounds.X + bounds.Width * .5f + 10);
                    check(MathF.Abs(customBounds.Width - bounds.Width) < 1 && MathF.Abs(customBounds.Height - bounds.Height) < 1 &&
                        Near(Pixel(filled, translated, y), Blend(Pixel(before, translated, y), baseBrushColor)),
                        "An app shader receives the original field size and its local coordinate translation");
                    version++;
                    check(Near(Pixel(Frame(), right, y), Blend(Pixel(before, right, y), editedBrushColor)),
                        "Changing only the shader parameters repaints the autofill highlight");
                }
            }
            else if (options.AutofillHighlightGradient is { } gradient)
            {
                var centerX = bounds.X + (gradient.CenterX ?? bounds.Width / 2);
                var centerY = bounds.Y + (gradient.CenterY ?? bounds.Height / 2);
                var startX = gradient.StartX ?? 0;
                var startY = gradient.StartY ?? 0;
                var axisX = (gradient.EndX ?? (gradient.Vertical ? 0 : bounds.Width)) - startX;
                var axisY = (gradient.EndY ?? (gradient.Vertical ? bounds.Height : 0)) - startY;
                if (gradient.Kind == Material3AutofillGradientKind.Radial)
                {
                    CheckGradient((int)centerX, (int)centerY);
                    CheckGradient((int)centerX + 26, (int)centerY);
                    CheckGradient((int)centerX - 52, (int)centerY);
                    CheckGradient((int)centerX - 64, (int)centerY);
                    if (gradient.TileMode != UiGradientTileMode.Clamp)
                        CheckGradient((int)centerX - 108, y);
                }
                else if (gradient.Kind == Material3AutofillGradientKind.Sweep)
                {
                    CheckGradient((int)centerX + 32, (int)centerY + 5);
                    CheckGradient((int)centerX + 7, y);
                    CheckGradient((int)centerX - 30, (int)centerY + 4);
                    CheckGradient((int)centerX + 7, (int)bounds.Y + 8);
                }
                else if (gradient.Vertical)
                {
                    CheckGradient((int)(bounds.X + 165), (int)bounds.Y + 7);
                    CheckGradient((int)(bounds.X + 165), (int)(bounds.Y + bounds.Height * .65f));
                    CheckGradient((int)(bounds.X + 165), y);
                }
                else
                {
                    CheckGradient(x, y);
                    if (kind == "horizontal-stops")
                    {
                        var boundary = (int)(bounds.X + bounds.Width * .35f);
                        CheckGradient(boundary - 2, y);
                        CheckGradient(boundary + 2, y);
                    }
                    CheckGradient((int)bounds.X + (diagonal ? 96 : (int)(bounds.Width * .65f)), y);
                    if (diagonal)
                        CheckGradient((int)bounds.X + 96, (int)bounds.Y + 9);
                    CheckGradient((int)(bounds.X + bounds.Width) - 8, y);
                }
                CheckGradient(slotX, slotY);
                check(Near(Pixel(filled, cornerX, cornerY), Pixel(before, cornerX, cornerY)),
                    $"The {kind} does not paint outside the rounded field");

                void CheckGradient(int sampleX, int sampleY)
                {
                    var dx = sampleX + .5f - centerX;
                    var dy = sampleY + .5f - centerY;
                    var fraction = gradient.Kind switch
                    {
                        Material3AutofillGradientKind.Radial => MathF.Sqrt(dx * dx + dy * dy)
                            / (gradient.Radius ?? MathF.Min(bounds.Width, bounds.Height) / 2),
                        Material3AutofillGradientKind.Sweep => MathF.Atan2(dy, dx) / MathF.Tau,
                        _ when coincident => 0,
                        _ => ((sampleX + .5f - bounds.X - startX) * axisX + (sampleY + .5f - bounds.Y - startY) * axisY)
                            / (axisX * axisX + axisY * axisY)
                    };
                    if (gradient.Kind == Material3AutofillGradientKind.Sweep && fraction < 0)
                        fraction += 1;
                    var outside = fraction < 0 || fraction > 1;
                    var period = MathF.Floor(fraction);
                    var phase = fraction - period;
                    var position = gradient.TileMode switch
                    {
                        UiGradientTileMode.Repeated => phase,
                        UiGradientTileMode.Mirror => (int)period % 2 == 0 ? phase : 1 - phase,
                        _ => Math.Clamp(fraction, 0, 1)
                    };
                    var color = coincident ? gradient.TileMode switch
                    {
                        UiGradientTileMode.Decal => default,
                        UiGradientTileMode.Clamp => gradient.Stops?[^1].Color ?? gradient.EndColor,
                        _ when hasStops => new(143, 142, 115, 102),
                        _ => Mix(Mix(gradient.MiddleColor, gradient.StartColor, gradient.MiddlePosition),
                            Mix(gradient.MiddleColor, gradient.EndColor, 1 - gradient.MiddlePosition), .5f)
                    } : outside && gradient.TileMode == UiGradientTileMode.Decal ? default
                        : gradient.Stops is { } stops ? ExpectedStopColor(stops, position)
                        : position <= gradient.MiddlePosition
                            ? Mix(gradient.StartColor, gradient.MiddleColor, position / gradient.MiddlePosition)
                            : Mix(gradient.MiddleColor, gradient.EndColor, (position - gradient.MiddlePosition) / (1 - gradient.MiddlePosition));
                    var expected = Blend(Pixel(before, sampleX, sampleY), color);
                    var actual = Pixel(filled, sampleX, sampleY);
                    check(Near(actual, expected), $"The {kind} matches the color at local position {fraction:F2} ({actual:X6}/{expected:X6})");
                }
            }
            else
            {
                var baseColor = Pixel(before, x, y);
                var actual = Pixel(filled, x, y);
                var expected = Blend(baseColor, tint);
                check(Near(actual, expected) && Near(Pixel(filled, cornerX, cornerY), Pixel(before, cornerX, cornerY)),
                    $"The {kind} autofill overlay blends inside its field silhouette ({actual:X6}/{expected:X6})");
                var slotBefore = Pixel(before, slotX, slotY);
                var slotActual = Pixel(filled, slotX, slotY);
                var slotExpected = Blend(slotBefore, tint);
                check(Near(slotActual, slotExpected) && slotBefore != slotActual,
                    $"The {kind} overlay blends after the owned trailing content ({slotActual:X6}/{slotExpected:X6})");
            }

            value.Value = "Edited";
            var edited = Frame();
            check(Pixel(edited, x, y) == Pixel(before, x, y) &&
                !fixture.Context.State.GetEditBuffer(input.Node.Id, value.Value).IsAutofilled,
                $"The next {kind} value change clears the rendered autofill marker");
        }
        fixture.Context.SetTextAutofillProvider(null);
        CheckAdjacentGradients(fixture, check);
        BrushBlendRenderingTests.Run(fixture, check);
        CheckShaderCache(fixture, check);
    }

    internal static readonly Lazy<UiShaderBrushProgram> ReferenceProgram = new(() =>
    {
        using var stream = typeof(Material3AutofillRenderingTests).Assembly
            .GetManifestResourceStream("Duxel.Graphics.Tests.Shaders.shader_brush_reference.comp.spv")
            ?? throw new InvalidOperationException("The independent shader brush fixture is missing.");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return new(bytes);
    });

    private static Vector4 Channels(UiColor color) => new Vector4(color.Rgba & 255, (color.Rgba >> 8) & 255,
        (color.Rgba >> 16) & 255, color.Rgba >> 24) / 255;

    private static void CheckShaderCache(PresentationReuseTests.Fixture fixture, Action<bool, string> check)
    {
        var red = new UiColor(190, 30, 40);
        var green = new UiColor(55, 193, 70);
        using var shader = new UiShaderBrush(ReferenceProgram.Value, _ => new(Channels(red), Channels(green), new(.5f, 0, 0, 0)));
        var bounds = new UiRect(22, 28, 300, 68);
        UiRect? clip = null;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            var context = new UiControlContext(ui);
            using var clipped = clip is { } area ? context.Clip(area) : default;
            context.ShaderBrush(bounds, shader);
        }
        using var first = fixture.Build(Draw);
        var update = first.TextureUpdates.AsSpan().ToArray().Single(x => x.Kind == UiTextureUpdateKind.RenderShaderBrush);
        var pixels = fixture.Render(first);
        check(update.Width == 300 && update.Height == 68 && update.RgbaPixels.IsEmpty &&
            Near(Pixel(pixels, 157, 56), Rgb(red)) && Near(Pixel(pixels, 192, 56), Rgb(green)),
            "A brush dispatches a GPU texture write at its physical size without CPU pixels");
        using var unchanged = fixture.Build(Draw);
        check(!unchanged.TextureUpdates.AsSpan().ToArray().Any(x => x.Kind == UiTextureUpdateKind.RenderShaderBrush),
            "A stable shader brush reuses its texture and submits no compute work");
        fixture.Render(unchanged);
        clip = new(144, 38, 62, 40);
        using var cropped = fixture.Build(Draw);
        var crop = cropped.TextureUpdates.AsSpan().ToArray().Single(x => x.Kind == UiTextureUpdateKind.RenderShaderBrush);
        var clippedPixels = fixture.Render(cropped);
        check(crop.Width < update.Width && crop.Height < update.Height &&
            Near(Pixel(clippedPixels, 157, 56), Rgb(red)) && Near(Pixel(clippedPixels, 192, 56), Rgb(green)),
            "Cropping a brush reduces compute coverage and keeps the original layout coordinates");
        shader.Transform = Matrix3x2.CreateTranslation(34, 0);
        var shifted = fixture.Capture(Draw);
        check(Near(Pixel(shifted, 192, 56), Rgb(red)), "Changing the brush transform updates its cached GPU pixels");
    }

    private static void CheckAdjacentGradients(PresentationReuseTests.Fixture fixture, Action<bool, string> check)
    {
        var firstColor = new UiColor(19, 123, 181);
        var secondColor = new UiColor(218, 71, 32);
        UiGradientStop[] authored = [new(firstColor), new(firstColor)];
        var first = new UiGradientStops(authored);
        authored[0] = new(secondColor);
        var second = new UiGradientStops(new UiGradientStop(secondColor), new(secondColor), new(secondColor), new(secondColor), new(secondColor));
        using var draw = fixture.Build(ui =>
        {
            var list = ui.GetWindowDrawList();
            var clip = new UiRect(0, 0, Width, Height);
            list.AddRectFilledGradient(new(10, 10, 90, 50),
                new UiLinearGradient(new(10, 10), new(100, 10), default, default, default) { Stops = first }, ui.WhiteTextureId, clip, 8);
            list.AddRectFilledGradient(new(110, 10, 90, 50),
                new UiLinearGradient(new(110, 10), new(200, 10), default, default, default) { Stops = second }, ui.WhiteTextureId, clip, 8);
        });
        var commands = draw.DrawLists.SelectMany(list => list.Commands).Where(command => command.UsesGradientStopRecords).ToArray();
        check(commands.Length == 2 && commands[0].ElementCount == 3 && commands[1].ElementCount == 5
            && commands.All(command => command.PrimitiveInstanceCount == 1),
            "Adjacent variable-stop gradients retain separate one-instance commands and complete records");
        var pixels = fixture.Render(draw);
        check(Pixel(pixels, 52, 36) == Rgb(firstColor) && Pixel(pixels, 152, 36) == Rgb(secondColor),
            "The GPU reads each adjacent gradient's own immutable stop records");
    }

    private static UiGradientStop[] TestStops(bool positions) =>
    [
        new(new(250, 43, 31, 102), positions ? .1f : null),
        new(new(31, 250, 43, 102), positions ? .35f : null),
        new(new(43, 31, 250, 102), positions ? .35f : null),
        new(new(250, 202, 31, 102), positions ? .7f : null),
        new(new(31, 202, 250, 102), positions ? .9f : null)
    ];

    private static UiColor ExpectedStopColor(UiGradientStop[] stops, float position)
    {
        float At(int index) => stops[index].Position ?? (float)index / (stops.Length - 1);
        if (position < At(0))
            return stops[0].Color;
        for (var right = 1; right < stops.Length; right++)
        {
            if (position < At(right))
                return Mix(stops[right - 1].Color, stops[right].Color, (position - At(right - 1)) / (At(right) - At(right - 1)));
        }
        return stops[^1].Color;
    }

    private static uint Pixel(byte[] pixels, int x, int y)
    {
        var offset = (y * Width + x) * 4;
        return (uint)(pixels[offset] << 16 | pixels[offset + 1] << 8 | pixels[offset + 2]);
    }

    private static uint Rgb(UiColor color) => (color.Rgba & 255) << 16 | color.Rgba & 0xFF00 | (color.Rgba >> 16) & 255;

    private static UiColor Mix(UiColor first, UiColor second, float t)
    {
        byte Channel(int shift)
        {
            var start = (byte)(first.Rgba >> shift);
            var end = (byte)(second.Rgba >> shift);
            return (byte)MathF.Round(start + (end - start) * t);
        }
        return new(Channel(0), Channel(8), Channel(16), Channel(24));
    }

    private static uint Blend(uint background, UiColor foreground)
    {
        var rgb = Rgb(foreground);
        var alpha = foreground.Rgba >> 24;
        uint Channel(int shift) => ((rgb >> shift & 255) * alpha + (background >> shift & 255) * (255 - alpha) + 127) / 255;
        return Channel(16) << 16 | Channel(8) << 8 | Channel(0);
    }

    private static uint Multiply(uint background, UiColor destination, UiColor source)
    {
        double a = (source.Rgba >> 24) / 255d;
        double b = (destination.Rgba >> 24) / 255d;
        var sourceRgb = Rgb(source);
        var destinationRgb = Rgb(destination);
        uint Channel(int shift)
        {
            var s = (sourceRgb >> shift) & 255;
            var d = (destinationRgb >> shift) & 255;
            var behind = (background >> shift) & 255;
            return (uint)Math.Round((s * a + behind * (1 - a)) * (1 - b) + d * b * (1 - a + s * a / 255));
        }
        return Channel(16) << 16 | Channel(8) << 8 | Channel(0);
    }

    private static bool Near(uint actual, uint expected) =>
        Math.Abs((byte)actual - (byte)expected) <= 2 &&
        Math.Abs((byte)(actual >> 8) - (byte)(expected >> 8)) <= 2 &&
        Math.Abs((byte)(actual >> 16) - (byte)(expected >> 16)) <= 2;

    private sealed class Provider : IUiTextAutofillProvider
    {
        internal readonly TaskCompletionSource<string?> Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool CanFill(UiTextAutofillRequest request) => request.Hint == "fixture";
        public ValueTask<string?> RequestTextAsync(UiTextAutofillRequest request, CancellationToken cancellationToken)
            => new(Result.Task.WaitAsync(cancellationToken));
    }
}
