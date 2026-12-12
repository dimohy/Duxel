using System.Buffers.Binary;
using System.Globalization;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3ParagraphLayoutTests
{
    private const int Width = 216;
    private const int Height = 164;
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false, false, false,
        0, 0, [], [], default, default);

    internal static void Run(string output, Action<bool, string> check)
    {
        CheckAddressLineBreaks(check);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(tree);
        const string text = "hello world hello world hello world hello world hello world";
        var color = new UiColor(175, 38, 75);
        var style = new UiTextDefaults(20, 30, Color: color);
        var shadowStyle = style with { Shadow = new UiTextShadow(new(25, 220, 70), new(29, 0), 4) };
        var shadowState = new UiParagraphLayoutState();
        var clearState = new UiParagraphLayoutState();
        var shadowOptions = new Material3TextLayoutOptions(Overflow: Material3TextOverflow.Visible);
        using var shadowed = Material.ProvideTextStyle(Material.TextWithLayout("Ink", shadowOptions with { LayoutState = shadowState }), shadowStyle);
        using var cleared = Material.ProvideTextStyle(Material.TextWithLayout("Ink", shadowOptions with { LayoutState = clearState },
            new UiTextDefaults { Shadow = UiTextShadow.None }), shadowStyle);
        var shadowClip = new UiRect(0, 0, Width, Height);
        var shadowImage = Capture(shadowed, 176, parentClip: shadowClip);
        var clearImage = Capture(cleared, 176, parentClip: shadowClip);
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-text-shadow.png"), shadowImage);
        var shadowVisible = HasGreenShadow(shadowImage);
        var clearedVisible = HasGreenShadow(clearImage);
        var sameLayout = shadowState.Result!.Lines.SequenceEqual(clearState.Result!.Lines);
        check(shadowVisible && !clearedVisible && sameLayout,
            $"Inherited glyph shadow can be cleared without changing layout (shadow={shadowVisible}, clear={clearedVisible}, layout={sameLayout})");
        var strokeState = new UiParagraphLayoutState();
        var fillState = new UiParagraphLayoutState();
        var strokeStyle = new UiTextDefaults(60, 78, UiTextWeight.Bold, color)
        {
            DrawStyle = UiTextDrawStyle.Stroke(1.75f, UiTextStrokeJoin.Round)
        };
        using var stroked = Material.ProvideTextStyle(Material.TextWithLayout("HO", shadowOptions with { LayoutState = strokeState }), strokeStyle);
        using var filled = Material.ProvideTextStyle(Material.TextWithLayout("HO", shadowOptions with { LayoutState = fillState },
            new UiTextDefaults { DrawStyle = UiTextDrawStyle.Fill }), strokeStyle);
        var strokeImage = Capture(stroked, 176, parentClip: shadowClip);
        var fillImage = Capture(filled, 176, parentClip: shadowClip);
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-text-stroke.png"), strokeImage);
        var clearedInk = 0;
        var addedInk = 0;
        for (var index = 0; index < strokeImage.Length; index += 4)
        {
            var outlined = strokeImage[index + 1] < 190;
            var solid = fillImage[index + 1] < 190;
            if (solid && !outlined)
                clearedInk++;
            if (outlined && !solid)
                addedInk++;
        }
        check(clearedInk > 100 && addedInk > 25 && strokeState.Result!.Lines.SequenceEqual(fillState.Result!.Lines),
            $"Inherited glyph stroke paints both sides of the native contour and Fill restores the interior ({clearedInk} cleared, {addedInk} added)");
        var brushState = new UiParagraphLayoutState();
        var stops = new UiGradientStop[] { new(new(210, 25, 30)), new(new(25, 42, 230)) };
        var brushStyle = strokeStyle with { DrawStyle = UiTextDrawStyle.Fill, Brush = new(stops: stops, end: new(90, 0)) };
        using var brushed = Material.ProvideTextStyle(Material.TextWithLayout("HO", shadowOptions with { LayoutState = brushState }), brushStyle);
        using var unsubscribed = Material.ProvideTextStyle(Material.TextWithLayout("HO", shadowOptions,
            new UiTextDefaults { Brush = UiTextBrush.None }), brushStyle);
        var brushImage = Capture(brushed, 176, parentClip: shadowClip);
        var resetBrushImage = Capture(unsubscribed, 176, parentClip: shadowClip);
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-text-brush.png"), brushImage);
        var redInk = 0;
        var blueInk = 0;
        var strayInk = 0;
        for (var index = 0; index < brushImage.Length; index += 4)
        {
            if (brushImage[index] > brushImage[index + 2] + 65) redInk++;
            if (brushImage[index + 2] > brushImage[index] + 65) blueInk++;
            if (brushImage[index + 1] < 190 && fillImage[index + 1] == 255) strayInk++;
        }
        check(redInk > 100 && blueInk > 100 && strayInk < 8 && fillImage.SequenceEqual(resetBrushImage)
            && fillState.Result!.Lines.SequenceEqual(brushState.Result!.Lines),
            $"A scoped text brush paints both colors through glyph coverage, restores fill and preserves layout ({redInk}/{blueInk} colors, {strayInk} stray)");
        using var shader = new UiShaderBrush(Material3AutofillRenderingTests.ReferenceProgram.Value,
            _ => new(new(1, 0, 0, 1), new(0, 0, 1, 1), new(.5f, 0, 0, 0)));
        var shaderStyle = brushStyle with { Brush = UiTextBrush.FromShader(shader) };
        var shaderFillState = new UiParagraphLayoutState();
        var shaderStrokeState = new UiParagraphLayoutState();
        using var shaderFill = Material.TextWithLayout("HO", shadowOptions with { LayoutState = shaderFillState }, shaderStyle);
        using var shaderStroke = Material.TextWithLayout("HO", shadowOptions with { LayoutState = shaderStrokeState },
            shaderStyle with { DrawStyle = strokeStyle.DrawStyle });
        var shaderFillImage = Capture(shaderFill, 176, parentClip: shadowClip);
        var shaderStrokeImage = Capture(shaderStroke, 176, parentClip: shadowClip);
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-text-shader.png"), shaderFillImage);
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-stroke-shader.png"), shaderStrokeImage);
        CheckShaderCoverage(shaderFillImage, fillImage, "filled");
        CheckShaderCoverage(shaderStrokeImage, strokeImage, "outlined");
        check(fillState.Result!.Lines.SequenceEqual(shaderFillState.Result!.Lines) &&
            fillState.Result.Lines.SequenceEqual(shaderStrokeState.Result!.Lines),
            "A shader foreground preserves the native line layout for filled and outlined text");

        void CheckShaderCoverage(byte[] pixels, byte[] solid, string shape)
        {
            var red = 0;
            var blue = 0;
            var stray = 0;
            for (var i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i] > pixels[i + 2] + 80) red++;
                if (pixels[i + 2] > pixels[i] + 80) blue++;
                if (pixels[i + 1] < 190 && solid[i + 1] == 255) stray++;
            }
            check(red > 100 && blue > 100 && stray < 8,
                $"An app shader colors {shape} glyph coverage without drawing a rectangle ({red}/{blue} colors, {stray} stray)");
        }
        var dashState = new UiParagraphLayoutState();
        var dash = UiTextDrawStyle.Stroke(3, UiTextStrokeJoin.Round) with { PathEffect = new(dashes: [8, 6], dashOffset: 2) };
        var solidOutline = StrokePixels(UiTextDrawStyle.Stroke(3, UiTextStrokeJoin.Round));
        var buttOutline = StrokePixels(dash);
        var roundOutline = StrokePixels(dash with { Cap = UiTextStrokeCap.Round });
        var squareOutline = StrokePixels(dash with { Cap = UiTextStrokeCap.Square });
        var stampedOutline = StrokePixels(dash with
        {
            PathEffect = new(stamp: new([new(0, 0), new(1, 0), new(.5f, 1)], 3, 4, 9, style: UiStrokeStampStyle.Rotate))
        });
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-text-dashes.png"), roundOutline.Pixels);
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-text-stamp.png"), stampedOutline.Pixels);
        check(buttOutline.Ink < roundOutline.Ink && roundOutline.Ink < squareOutline.Ink && squareOutline.Ink < solidOutline.Ink
            && buttOutline.Ink > 100 && stampedOutline.Ink is > 20 && stampedOutline.Ink < solidOutline.Ink
            && fillState.Result!.Lines.SequenceEqual(dashState.Result!.Lines),
            $"Glyph outlines honor butt, round and square caps, dashes and rotated stamps through a brush while preserving layout " +
            $"(butt={buttOutline.Ink}, round={roundOutline.Ink}, square={squareOutline.Ink}, solid={solidOutline.Ink}, stamp={stampedOutline.Ink})");
        var seam = UiStrokePathGeometry.Dash(new() { new(0, 0), new(4, 0), new(4, 4), new(0, 4) }, [7, 3], 1, closed: true);
        check(seam.Count == 1 && seam[0].Points.Any(point => point.x == 0 && point.y == 0) && !seam[0].Closed,
            "A dash ending exactly at the path seam joins the next painted segment instead of inserting two caps");

        var strokeShadowState = new UiParagraphLayoutState();
        var solidShadow = ShadowPixels(UiTextDrawStyle.Fill, 0);
        var dashShadow = ShadowPixels(dash, 0);
        var blurShadow = ShadowPixels(dash, 3);
        var stampShadow = ShadowPixels(dash with
        {
            PathEffect = new(stamp: new([new(0, 0), new(1, 0), new(.5f, 1)], 3, 4, 9, style: UiStrokeStampStyle.Rotate))
        }, 0);
        var emptyShadow = ShadowPixels(dash with { PathEffect = new(dashes: [2, 1000], dashOffset: 5) }, 3);
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-stroke-shadow.png"), dashShadow.Pixels);
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-blurred-stroke-shadow.png"), blurShadow.Pixels);
        check(stampShadow.Ink > 15 && stampShadow.Ink < dashShadow.Ink && dashShadow.Ink > 100 && dashShadow.Ink < solidShadow.Ink &&
            blurShadow.Ink > dashShadow.Ink && emptyShadow.Ink == 0 && fillState.Result!.Lines.SequenceEqual(strokeShadowState.Result!.Lines),
            $"Text shadows follow the painted dashes and stamps, blur outward, and leave empty strokes without a shadow " +
            $"(fill={solidShadow.Ink}, dash={dashShadow.Ink}, blur={blurShadow.Ink}, stamp={stampShadow.Ink}, empty={emptyShadow.Ink})");

        (byte[] Pixels, int Ink) ShadowPixels(UiTextDrawStyle drawStyle, float radius)
        {
            using var widget = Material.TextWithLayout("HO", shadowOptions with { LayoutState = strokeShadowState }, brushStyle with
            {
                DrawStyle = drawStyle,
                Shadow = new(new(25, 220, 70), new(110, 0), radius)
            });
            var image = Capture(widget, 176, parentClip: shadowClip);
            var ink = 0;
            for (var index = 0; index < image.Length; index += 4)
                if (image[index + 1] > Math.Max(image[index], image[index + 2]) + 16) ink++;
            return (image, ink);
        }

        (byte[] Pixels, int Ink) StrokePixels(UiTextDrawStyle drawStyle)
        {
            using var widget = Material.TextWithLayout("HO", shadowOptions with { LayoutState = dashState }, brushStyle with { DrawStyle = drawStyle });
            var image = Capture(widget, 176, parentClip: shadowClip);
            var ink = 0;
            for (var index = 1; index < image.Length; index += 4)
                if (image[index] < 180) ink++;
            return (image, ink);
        }
        using var clipped = (UiInlineText)Material.TextWithLayout(text, new(MaxLines: 2), style);
        using var ellipsis = (UiInlineText)Material.TextWithLayout([new(text, style)],
            new(MaxLines: 2, Overflow: Material3TextOverflow.Ellipsis));
        Capture(clipped, 118);
        var clipLast = clipped.VisualLines[1];
        var pixels = Capture(ellipsis, 118);
        var lines = ellipsis.VisualLines;
        check(clipped.VisualLines.Count == 2 && lines.Count == 2 && !clipLast.Text.EndsWith('…') && lines[1].Text.EndsWith('…') &&
            lines[1].End <= clipLast.End && lines[1].Width <= 118 && lines.Height == 60 &&
            tree.CaptureSnapshot().Elements.Any(e => e.Node.Role == UiAccessibilityRole.Label && e.Node.Name == text),
            "Clip and end ellipsis enforce the visible line limit while preserving the full accessible label");
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-ellipsis.png"), pixels);
        var generation = lines.Version;
        Capture(ellipsis, 118);
        check(ellipsis.VisualLines.Version == generation, "A retained ellipsis paragraph reuses the fitted last line");

        const string joinedWords = "Office TaleOffice Tale";
        const float ellipsisWidth = 70;
        var joinedState = new UiParagraphLayoutState();
        var joinedOptions = new Material3TextLayoutOptions(MaxLines: 1, Overflow: Material3TextOverflow.Ellipsis)
        {
            LayoutState = joinedState
        };
        var joinedStyle = new UiTextDefaults(13.25f, 24) { TextMotion = UiTextMotion.Animated };
        using var joinedClip = (UiInlineText)Material.TextWithLayout(joinedWords, new(MaxLines: 1), joinedStyle);
        using var joined = (UiInlineText)Material.TextWithLayout(joinedWords, joinedOptions, joinedStyle);
        Capture(joinedClip, ellipsisWidth);
        Capture(joined, ellipsisWidth);
        var joinedRow = joinedState.Result!.Lines[0];
        check(joinedRow.IsEllipsized && joinedRow.End == joinedWords.Length &&
            joinedRow.VisiblePrefixEnd > joinedClip.VisualLines[0].End && joinedRow.Bounds.Width <= ellipsisWidth &&
            joined.VisualLines[0].Text == joinedWords[..joinedRow.VisiblePrefixEnd] + '…',
            "End ellipsis fills the final soft-wrapped row from the same paragraph without changing its source end");

        const string authoredBreak = "Office\r\nTaleOffice Tale";
        var stoppedState = new UiParagraphLayoutState();
        using var stopped = (UiInlineText)Material.TextWithLayout(authoredBreak,
            joinedOptions with { LayoutState = stoppedState }, joinedStyle);
        Capture(stopped, ellipsisWidth);
        check(stopped.VisualLines[0].Text == "Office…" && stoppedState.Result!.Lines[0].VisiblePrefixEnd == 6,
            "End ellipsis does not borrow visible text from after an authored CRLF");

        using var nowrap = (UiInlineText)Material.TextWithLayout("AA\nBB", new(SoftWrap: false,
            Overflow: Material3TextOverflow.Ellipsis), style);
        Capture(nowrap, 160);
        check(nowrap.VisualLines.Count == 1 && nowrap.VisualLines[0].Text == "AA…",
            "No-wrap end ellipsis keeps one line even when the source contains a hard break");
        using var minLines = (UiInlineText)Material.TextWithLayout("Short", new(MinLines: 3), style);
        Capture(minLines, 160);
        check(minLines.VisualLines.Count == 1 && minLines.VisualLines.Height == 90,
            "Minimum lines reserve empty line boxes without adding source lines");

        const string fontPaddingText = "Top Ág\nMiddle\nLast ȷy";
        using var fontPadding = (UiInlineText)Material.TextWithLayout(fontPaddingText,
            new() { IncludeFontPadding = true, LineHeightStyle = new(UiLineHeightAlignment.Center, UiLineHeightTrim.None) }, style);
        Capture(fontPadding, 180);
        var fontPaddingRows = fontPadding.VisualLines;
        var firstPadded = fontPaddingRows.ParagraphLayoutRow(0, 0, 0);
        var lastPadded = fontPaddingRows.ParagraphLayoutRow(2, 0, 0);
        var run = fontPaddingRows.NativeParagraph!.Runs.Span[0];
        var hasBounds = Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance.TryGetFontMetrics(run.FontPath, run.FontSize, out var metrics)
            && metrics.VerticalBounds is { Above: > 0, Below: > 0 };
        check(hasBounds && metrics.VerticalBounds is { } fontBounds &&
            MathF.Abs(firstPadded.Baseline - MathF.Ceiling(fontBounds.Above)) < .01f &&
            MathF.Abs(lastPadded.Bounds.Y + lastPadded.Bounds.Height - lastPadded.Baseline - MathF.Ceiling(fontBounds.Below)) < .01f &&
            MathF.Abs(fontPaddingRows[1].Height - 30) < .01f,
            "Font padding uses the real font bounds on the outer lines and keeps the specified inner line height");

        using var clippedFontPadding = (UiInlineText)Material.TextWithLayout(fontPaddingText,
            new(MaxLines: 2) { IncludeFontPadding = true }, style);
        Capture(clippedFontPadding, 180);
        var clippedRows = clippedFontPadding.VisualLines;
        var lastVisible = clippedRows.ParagraphLayoutRow(1, 0, 0);
        check(clippedRows.Count == 2 && clippedRows.HiddenInlineLines &&
            metrics.VerticalBounds is { } clipInk &&
            MathF.Abs(lastVisible.Bounds.Y + lastVisible.Bounds.Height - lastVisible.Baseline - MathF.Ceiling(clipInk.Below)) < .01f,
            "Font padding uses the last visible line when the text is clipped to a maximum line count");

        using var heightLimit = (UiInlineText)Material.TextWithLayout(text,
            new(Overflow: Material3TextOverflow.Ellipsis), style);
        Capture(heightLimit, 118, 40);
        check(heightLimit.VisualLines.Count == 1 && heightLimit.VisualLines[0].Text.EndsWith('…'),
            "With a fixed height, the last whole visible line receives ellipsis");

        using var center = (UiInlineText)Material.TextWithLayout("HH", new(Alignment: UiParagraphAlignment.Center), style);
        using var end = (UiInlineText)Material.TextWithLayout("HH", new(Alignment: UiParagraphAlignment.End, RightToLeft: true), style);
        using var start = (UiInlineText)Material.TextWithLayout("HH", new(Alignment: UiParagraphAlignment.Start, RightToLeft: true), style);
        var endX = LeftInk(Capture(end, 172), color);
        var centerX = LeftInk(Capture(center, 172), color);
        var startX = LeftInk(Capture(start, 172), color);
        check(endX < centerX && centerX < startX && startX < Width,
            $"Center alignment and logical RTL start/end place actual glyphs within the assigned paragraph ({endX}/{centerX}/{startX})");

        var scope = style with { TextAlign = UiParagraphAlignment.Start, TextDirection = UiTextParagraphDirection.Rtl };
        using var plainInScope = Material.ProvideTextStyle(Material.Text("HH"), scope);
        using var centerInScope = Material.ProvideTextStyle(Material.Text("HH",
            new UiTextDefaults { TextAlign = UiParagraphAlignment.Center }), scope);
        using var leftInScope = Material.ProvideTextStyle(Material.TextWithLayout("HH", new(Alignment: UiParagraphAlignment.Left)), scope);
        var scopedStartX = LeftInk(Capture(plainInScope, 172), color);
        var scopedCenterX = LeftInk(Capture(centerInScope, 172), color);
        var scopedLeftX = LeftInk(Capture(leftInScope, 172), color);
        check(scopedLeftX == endX && scopedCenterX == centerX && scopedStartX == startX,
            $"Scoped direction and alignment position plain Material text and respect nested and explicit overrides ({scopedLeftX}/{scopedCenterX}/{scopedStartX})");

        const string scopedText = "שלום 12!\nHelp (34)";
        var scopedLayoutState = new UiParagraphLayoutState();
        var scopedInvocations = 0;
        using var scopedLink = Material.ProvideTextStyle(Material.TextWithLayout(scopedText,
            links: [new(0, 4, "Hebrew", () => scopedInvocations++)], layout: new() { LayoutState = scopedLayoutState }),
            scope with { TextDirection = UiTextParagraphDirection.ContentOrLtr });
        Capture(scopedLink, 172);
        var scopedRows = scopedLayoutState.Result!.Lines;
        var scopedLinkNode = tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Link && e.Node.Name == "שלום").Node;
        var linkPoint = scopedLinkNode.ClickablePoint!.Value;
        var linkInput = Idle with { MousePosition = linkPoint };
        Capture(scopedLink, 172, input: linkInput with { LeftMouseDown = true, LeftMousePressed = true });
        Capture(scopedLink, 172, input: linkInput with { LeftMouseReleased = true });
        check(scopedRows.Count == 2 && scopedRows[0] is { Start: 0, End: 9, RightToLeft: true } &&
            scopedRows[1] is { Start: 9, End: 18, RightToLeft: false } && scopedRows[0].Bounds.X > 0 &&
            scopedRows[1].Bounds.X == 0 && linkPoint.X > 100 && scopedInvocations == 1,
            "Inherited first-strong direction positions each paragraph and its clickable link using original UTF-16 offsets");

        foreach (var separator in new[] { '\u001c', '\u001d', '\u001e' })
        {
            // An unmatched RTL isolate belongs to the first paragraph only.
            var separatedText = "A\u2067אב" + separator + "גד 12";
            var separatedLayout = new UiParagraphLayoutState();
            using var separated = Material.TextWithLayout(separatedText,
                new(Alignment: UiParagraphAlignment.Start)
                {
                    TextDirection = Material3TextDirection.ContentOrLtr,
                    LayoutState = separatedLayout
                }, style);
            Capture(separated, 172);
            var separatedRows = separatedLayout.Result!.Lines;
            check(separatedRows.Count == 2 &&
                separatedRows[0] is { Start: 0, End: 5, RightToLeft: false } &&
                separatedRows[1] is { Start: 5, End: 10, RightToLeft: true } &&
                separatedRows[0].Bounds.X == 0 && separatedRows[1].Bounds.X > 0 &&
                tree.CaptureSnapshot().Elements.Any(element => element.Node.Name == separatedText),
                $"Bidi class B U+{(int)separator:X4} resets an open isolate and keeps both source ranges");
        }

        const string rangedText = "ABשלוםCD";
        var rangedState = new UiParagraphLayoutState();
        var rangedInvocations = 0;
        using var ranged = Material.ProvideTextStyle(Material.TextWithLayout(rangedText,
            links: [new(1, 7, "Across paragraphs", () => rangedInvocations++)], layout: new()
            {
                LayoutState = rangedState,
                ParagraphRanges =
                [
                    new(0, 8, new(UiParagraphAlignment.End, Material3TextDirection.Rtl, 40)),
                    new(2, 6, new(UiParagraphAlignment.Center, Material3TextDirection.Ltr)),
                    new(2, 6, new(UiParagraphAlignment.Center, Material3TextDirection.Ltr, 32))
                ]
            }), style);
        var rangedPixels = Capture(ranged, 172);
        var rangedRows = rangedState.Result!.Lines;
        var rangedNode = tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Link).Node;
        var rangedPoint = rangedNode.ClickablePoint!.Value;
        Capture(ranged, 172, input: Idle with { MousePosition = rangedPoint, LeftMouseDown = true, LeftMousePressed = true });
        Capture(ranged, 172, input: Idle with { MousePosition = rangedPoint, LeftMouseReleased = true });
        check(rangedRows.Count == 3 && rangedRows[0] is { Start: 0, End: 2, RightToLeft: true } &&
            rangedRows[1] is { Start: 2, End: 6, RightToLeft: false } && rangedRows[2] is { Start: 6, End: 8, RightToLeft: true } &&
            rangedRows[0].Bounds is { X: 0, Height: 40 } && rangedRows[1].Bounds is { X: > 35, Y: 40, Height: 32 } &&
            rangedRows[2].Bounds is { X: 0, Y: 72, Height: 40 } && rangedNode.Name == rangedText[1..7] && rangedInvocations == 1,
            $"Nested and equal paragraph ranges preserve one clickable link and merge style fields ({string.Join(", ", rangedRows)})");
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-ranges.png"), rangedPixels);

        var nestedBase = new UiParagraphLayoutState();
        using var nestedBaseText = Material.TextWithLayout(rangedText, new Material3TextLayoutOptions
        {
            LayoutState = nestedBase,
            TextDirection = Material3TextDirection.Ltr,
            ParagraphRanges =
            [
                new(0, 8, new(UiParagraphAlignment.End, Material3TextDirection.Rtl, 40)),
                new(2, 6, new(UiParagraphAlignment.Center))
            ]
        }, style);
        Capture(nestedBaseText, 172);
        var nestedBaseRows = nestedBase.Result!.Lines;
        check(nestedBaseRows.Count == 3 && nestedBaseRows[0] is { RightToLeft: true, Bounds.Height: 40 } &&
            nestedBaseRows[1] is { Start: 2, End: 6, RightToLeft: false, Bounds: { X: > 35, Height: 30 } } &&
            nestedBaseRows[2] is { RightToLeft: true, Bounds.Height: 40 },
            $"A nested annotation uses the base direction and line height where its own style omits them ({string.Join(", ", nestedBaseRows)})");

        var equalBase = new UiParagraphLayoutState();
        using var equalBaseText = Material.ProvideTextStyle(Material.TextWithLayout("שלום 12", new()
        {
            LayoutState = equalBase,
            ParagraphRanges =
            [
                new(0, 7, new(UiParagraphAlignment.End, Material3TextDirection.Rtl, 40)),
                new(0, 7, new(UiParagraphAlignment.Center))
            ]
        }), style with { TextDirection = UiTextParagraphDirection.Ltr });
        Capture(equalBaseText, 172);
        check(equalBase.Result!.Lines is [{ Start: 0, End: 7, RightToLeft: false, Bounds: { X: > 35, Height: 30 } }],
            "Equal annotation intervals apply the last annotation and the scoped base direction and height");

        const string motionText = "Office Tale";
        var segmentLength = motionText.Length;
        var motionStyle = new UiTextDefaults(13.25f, 24, Color: color);
        using var mixedMotion = (UiInlineText)Material.TextWithLayout(motionText + motionText + motionText,
            new Material3TextLayoutOptions
            {
                ParagraphRanges =
                [
                    new(0, 3 * segmentLength, new() { TextMotion = UiTextMotion.Animated }),
                    new(segmentLength, 2 * segmentLength, new(UiParagraphAlignment.Left))
                ]
            }, motionStyle);
        using var standaloneAnimated = (UiInlineText)Material.TextWithLayout(motionText, new(), motionStyle with { TextMotion = UiTextMotion.Animated });
        using var standaloneStatic = (UiInlineText)Material.TextWithLayout(motionText, new(), motionStyle with { TextMotion = UiTextMotion.Static });
        Capture(standaloneAnimated, 170);
        Capture(standaloneStatic, 170);
        var motionPixels = Capture(mixedMotion, 170);
        var motionRows = mixedMotion.VisualLines.StyledParagraphRows;
        check(motionRows.Count == 3 &&
            motionRows[0].Layout.NativeParagraphMesh(0) is not null && motionRows[1].Layout.NativeParagraphMesh(0) is null &&
            motionRows[2].Layout.NativeParagraphMesh(0) is not null &&
            MathF.Abs(mixedMotion.VisualLines[0].Width - standaloneAnimated.VisualLines[0].Width) < .01f &&
            MathF.Abs(mixedMotion.VisualLines[1].Width - standaloneStatic.VisualLines[0].Width) < .01f &&
            MathF.Abs(mixedMotion.VisualLines[2].Width - standaloneAnimated.VisualLines[0].Width) < .01f,
            "Animated and default-static paragraphs keep the geometry and paint mode of their standalone equivalents");
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-motion.png"), motionPixels);

        using var movingEllipsis = (UiInlineText)Material.TextWithLayout("AB" + motionText + motionText,
            new Material3TextLayoutOptions(MaxLines: 2, Overflow: Material3TextOverflow.Ellipsis)
            {
                ParagraphRanges = [new(2, 2 + 2 * segmentLength, new() { TextMotion = UiTextMotion.Animated })]
            }, motionStyle);
        Capture(movingEllipsis, 68);
        var motionTail = movingEllipsis.VisualLines;
        check(motionTail is { Count: 2, EllipsizedInlineLine: true } &&
            motionTail.StyledParagraphRows[0].Layout.NativeParagraphMesh(0) is null &&
            motionTail.StyledParagraphRows[1].Layout.NativeParagraphMesh(0) is not null,
            "A fitted ellipsis uses the selected range's text motion for measurement and paint");

        var newlineState = new UiParagraphLayoutState();
        using var newline = Material.TextWithLayout("AA\nBB", new()
        {
            LayoutState = newlineState,
            ParagraphRanges = [new(0, 2, new(UiParagraphAlignment.Center)), new(2, 5, new(UiParagraphAlignment.Left))]
        }, style);
        Capture(newline, 172);
        var newlineRows = newlineState.Result!.Lines;
        check(newlineRows.Count == 3 && newlineRows[0] is { Start: 0, End: 2, VisiblePrefixEnd: 2 } &&
            newlineRows[1] is { Start: 2, End: 3, VisiblePrefixEnd: 2 } && newlineRows[2] is { Start: 3, End: 5 },
            $"An adjacent range owns its authored newline without changing source offsets ({string.Join(", ", newlineRows)})");

        var rangedEllipsisState = new UiParagraphLayoutState();
        using var rangedEllipsis = Material.TextWithLayout("ABthird paragraph wrapsZZ", new(MaxLines: 2, Overflow: Material3TextOverflow.Ellipsis)
        {
            LayoutState = rangedEllipsisState,
            ParagraphRanges = [new(2, 23, new(UiParagraphAlignment.Center, LineHeight: 32))]
        }, style);
        Capture(rangedEllipsis, 95);
        var rangedEllipsisRows = rangedEllipsisState.Result!.Lines;
        check(rangedEllipsisRows.Count == 2 && rangedEllipsisRows[1] is { Start: 2, End: 23, IsEllipsized: true } &&
            rangedEllipsisRows[1].VisiblePrefixEnd is > 2 and < 23 && rangedEllipsisRows[1].Bounds.Width <= 95,
            $"Global overflow ellipsizes the last visible styled paragraph and preserves its source end ({string.Join(", ", rangedEllipsisRows)})");

        const string mixedEllipsisText = "ABשלום 12! report 34 - demo 56CD";
        var flushEnd = new UiParagraphLayoutState();
        var indentedEnd = new UiParagraphLayoutState();
        var mixedLayout = new Material3TextLayoutOptions(MaxLines: 2, Overflow: Material3TextOverflow.Ellipsis);
        using var flushEndText = Material.TextWithLayout(mixedEllipsisText, mixedLayout with
        {
            LayoutState = flushEnd,
            ParagraphRanges = [new(2, 30, new(TextDirection: Material3TextDirection.Rtl))]
        }, style);
        using var indentedEndText = Material.TextWithLayout(mixedEllipsisText, mixedLayout with
        {
            LayoutState = indentedEnd,
            ParagraphRanges = [new(2, 30, new(TextDirection: Material3TextDirection.Rtl, Indent: new(16, 6)))]
        }, style);
        Capture(flushEndText, 132);
        Capture(indentedEndText, 132);
        var flushRow = flushEnd.Result!.Lines[1];
        var indentedRow = indentedEnd.Result!.Lines[1];
        check(flushRow.IsEllipsized && indentedRow.IsEllipsized && flushRow.VisiblePrefixEnd == indentedRow.VisiblePrefixEnd &&
            flushRow.VisiblePrefixEnd > 10 && MathF.Abs(flushRow.Bounds.X - indentedRow.Bounds.X - 16) < .01f,
            $"End ellipsis keeps the same visible prefix and preserves the RTL leading inset ({flushRow}, {indentedRow})");

        var overlapRejected = false;
        try
        {
            using var invalid = Material.TextWithLayout(rangedText, new()
            {
                ParagraphRanges = [new(0, 4, new()), new(2, 6, new())]
            });
        }
        catch (ArgumentException) { overlapRejected = true; }
        check(overlapRejected, "Partially overlapping Material paragraph ranges are rejected before rendering");

        using var fluentStart = Fluent.Text(Text.Body1, "HH", scope);
        using var fluentEnd = Fluent.Text(Text.Body1, "HH", scope with { TextAlign = UiParagraphAlignment.End });
        var fluentStartX = LeftInk(Capture(fluentStart, 172), color);
        var fluentEndX = LeftInk(Capture(fluentEnd, 172), color);
        check(fluentStartX > fluentEndX && fluentEndX < 20 && fluentStartX < Width,
            "Fluent typography uses the same independent paragraph alignment and direction options");

        const string mixedDirection = "ABC\r\nمرحبا\n123\n\u2067مرحبا\u2069 ABC";
        using var contentDirection = (UiInlineText)Material.TextWithLayout(mixedDirection,
            new() { TextDirection = Material3TextDirection.ContentOrRtl }, style);
        using var logicalEnd = (UiInlineText)Material.TextWithLayout(mixedDirection,
            new(Alignment: UiParagraphAlignment.End) { TextDirection = Material3TextDirection.ContentOrRtl }, style);
        var contentPixels = Capture(contentDirection, 170);
        Capture(logicalEnd, 170);
        var contentLines = contentDirection.VisualLines;
        var logicalStartOffsets = contentLines.AlignmentOffsets(170, UiItemHorizontalAlign.Left);
        var logicalEndOffsets = logicalEnd.VisualLines.AlignmentOffsets(170, UiItemHorizontalAlign.Right);
        var nativeContent = contentLines.NativeParagraph!;
        check(nativeContent.Lines.Length == 4 && nativeContent.Lines.Span[0].NewlineLength == 2 &&
            nativeContent.Carets.Length == mixedDirection.Length + 1 &&
            nativeContent.Lines.ToArray().Select(row => row.ResolvedRightToLeft).SequenceEqual([false, true, true, false]) &&
            tree.CaptureSnapshot().Elements.Any(e => e.Node.Role == UiAccessibilityRole.Label && e.Node.Name == mixedDirection),
            "First-strong direction restarts at hard breaks, skips isolates and preserves CRLF and accessibility source positions");
        check(logicalStartOffsets.Length == 4 && logicalEndOffsets.Length == 4 &&
            logicalStartOffsets[0] == 0 && logicalStartOffsets[1] > 0 && logicalStartOffsets[2] > 0 && logicalStartOffsets[3] == 0 &&
            logicalEndOffsets[0] > 0 && logicalEndOffsets[1] == 0 && logicalEndOffsets[2] == 0 && logicalEndOffsets[3] > 0,
            "Logical Start and End use the resolved direction of each paragraph");
        check(LeftInk(contentPixels, color, 8, 38) < 16 && LeftInk(contentPixels, color, 38, 68) is > 100 and < 170,
            "First-strong alignment paints against the allocated width of the text widget");
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-content-direction.png"), contentPixels);

        using var neutralLtr = (UiInlineText)Material.TextWithLayout("(123)",
            new() { TextDirection = Material3TextDirection.ContentOrLtr }, style);
        using var forcedRtl = (UiInlineText)Material.TextWithLayout("ABC", new() { TextDirection = Material3TextDirection.Rtl }, style);
        using var forcedLtr = (UiInlineText)Material.TextWithLayout("مرحبا", new() { TextDirection = Material3TextDirection.Ltr }, style);
        Capture(neutralLtr, 170);
        Capture(forcedRtl, 170);
        Capture(forcedLtr, 170);
        check(neutralLtr.VisualLines.NativeParagraph!.Lines.Span[0].ResolvedRightToLeft == false &&
            forcedRtl.RightToLeft && !forcedLtr.RightToLeft,
            "Neutral content uses the specified fallback and fixed directions override strong characters");

        var changingDirection = "ABC";
        using var directionBinding = (UiInlineText)Material.TextWithLayout(() => changingDirection,
            new() { TextDirection = Material3TextDirection.Content }, style);
        Capture(directionBinding, 170);
        var wasLtr = directionBinding.VisualLines.NativeParagraph!.Lines.Span[0].ResolvedRightToLeft == false;
        changingDirection = "مرحبا";
        Capture(directionBinding, 170);
        check(wasLtr && directionBinding.VisualLines.NativeParagraph!.Lines.Span[0].ResolvedRightToLeft == true,
            "A binding update recomputes the paragraph's first strong direction");

        using var wrappedRtl = (UiInlineText)Material.TextWithLayout("مرحبا ABC DEF GHI JKL MNO\nABC",
            new(MaxLines: 2, Overflow: Material3TextOverflow.Ellipsis)
            {
                TextDirection = Material3TextDirection.ContentOrLtr,
                Indent = new(12, 6),
                BreakStrategy = UiParagraphBreakStrategy.Balanced
            }, style);
        Capture(wrappedRtl, 112);
        check(wrappedRtl.VisualLines.Count == 2 && wrappedRtl.VisualLines[1].Text.EndsWith('…') &&
            wrappedRtl.VisualLines.NativeParagraph!.Lines.ToArray().Take(2).All(row => row.ResolvedRightToLeft == true),
            "Soft wraps and the fitted ellipsis retain the direction of the original hard paragraph");

        const string links = "Read this one first\nSecond hidden link";
        using var linked = (UiInlineText)Material.TextWithLayout(links,
            links: [new(0, 19, "first", () => { }), new(20, links.Length, "second", () => { })],
            layout: new(SoftWrap: false, MaxLines: 1, Overflow: Material3TextOverflow.Ellipsis));
        Capture(linked, 92);
        var snapshot = tree.CaptureSnapshot().Elements;
        check(linked.VisualLines[0].Text.EndsWith('…') && snapshot.Any(e => e.Node.Role == UiAccessibilityRole.Link &&
            e.Node.Name == "Read this one first" && e.Node.ClickablePoint.HasValue) &&
            snapshot.Any(e => e.Node.Role == UiAccessibilityRole.Link && e.Node.Name == "Second hidden link" && e.Node.Offscreen),
            "The final shaped line retains the visible link and keeps truncated links outside pointer and keyboard targets");

        var value = "Bound one";
        using var bound = Material.TextWithLayout(() => value, new(MaxLines: 1), style);
        Capture(bound, 150);
        value = "Bound two";
        Capture(bound, 150);
        check(tree.CaptureSnapshot().Elements.Any(e => e.Node.Role == UiAccessibilityRole.Label && e.Node.Name == value),
            "Bound paragraph text updates through its normal layout entry point");

        const string longLine = "AA opening section with several words before the ZZ";
        using var lead = (UiInlineText)Material.TextWithLayout(longLine,
            new(MaxLines: 1, Overflow: Material3TextOverflow.StartEllipsis), style);
        Capture(lead, 118);
        check(lead.VisualLines.Count == 1 && lead.VisualLines[0].Text.StartsWith('…') && lead.VisualLines[0].Text.EndsWith("ZZ") &&
            lead.VisualLines.Width <= 118,
            "Start ellipsis keeps the actual suffix of a bounded single line with soft wrap enabled");

        using var middle = (UiInlineText)Material.TextWithLayout([new(longLine, style)],
            new(MaxLines: 1, Overflow: Material3TextOverflow.MiddleEllipsis));
        var middlePixels = Capture(middle, 134);
        var middleText = middle.VisualLines[0].Text;
        check(middleText.StartsWith("AA") && middleText.EndsWith("ZZ") && middleText.Count(c => c == '…') == 1 &&
            tree.CaptureSnapshot().Elements.Any(e => e.Node.Role == UiAccessibilityRole.Label && e.Node.Name == longLine),
            "Middle ellipsis keeps both outer fragments and reports untouched accessibility text");
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-middle-ellipsis.png"), middlePixels);

        using var multi = (UiInlineText)Material.TextWithLayout(longLine,
            new(MaxLines: 2, Overflow: Material3TextOverflow.MiddleEllipsis), style);
        Capture(multi, 96);
        check(multi.VisualLines.Count == 2 && !multi.VisualLines[1].Text.Contains('…'),
            "Multiline middle ellipsis uses Android's clipping behavior");

        var clicks = 0;
        using var linkedBoth = (UiInlineText)Material.TextWithLayout(longLine,
            links: [new(0, longLine.Length, "both", () => clicks++)],
            layout: new(MaxLines: 1, Overflow: Material3TextOverflow.MiddleEllipsis));
        Capture(linkedBoth, 120);
        var fragments = linkedBoth.VisualLines.SelectionFragments(0, longLine.Length, 0).OrderBy(x => x.Left).ToArray();
        check(fragments.Length == 2 && fragments[0].Left + fragments[0].Width < fragments[1].Left,
            "The marker contributes no click geometry to a link crossing the omitted interval");
        if (fragments.Length == 2)
        {
            var marker = 8 + (fragments[0].Left + fragments[0].Width + fragments[1].Left) / 2;
            var suffix = 8 + fragments[1].Left + fragments[1].Width / 2;
            Click(linkedBoth, marker);
            var markerIgnored = clicks == 0;
            Click(linkedBoth, suffix);
            check(markerIgnored && clicks == 1, "Pointer activation skips the marker and reaches the retained suffix");
        }

        ControlFontFixture.ConfigureEmoji(fixture.Context);
        const string unicode = "A\u0301👩‍👩‍👧‍👦 broad middle text 👩‍👩‍👧‍👦Z\u0301";
        using var unicodeMiddle = (UiInlineText)Material.TextWithLayout(unicode,
            new(MaxLines: 1, Overflow: Material3TextOverflow.MiddleEllipsis), style);
        var boundaries = StringInfo.ParseCombiningCharacters(unicode).Append(unicode.Length).ToHashSet();
        var wholeElements = true;
        foreach (var width in new[] { 84f, 111f, 162f })
        {
            Capture(unicodeMiddle, width);
            var shown = unicodeMiddle.VisualLines[0].Text.Split('…');
            wholeElements &= shown.Length == 2 && unicode.StartsWith(shown[0], StringComparison.Ordinal) &&
                unicode.EndsWith(shown[1], StringComparison.Ordinal) && boundaries.Contains(shown[0].Length) &&
                boundaries.Contains(unicode.Length - shown[1].Length);
        }
        check(wholeElements, "Several fitting widths keep combining characters and ZWJ emoji at their original grapheme boundaries");

        ControlFontFixture.Configure(fixture.Context);
        const string words = "One two three four five six seven eight nine ten";
        using var plain = (UiInlineText)Material.TextWithLayout(words, new(), style);
        using var justified = (UiInlineText)Material.TextWithLayout(words,
            new(Alignment: UiParagraphAlignment.Justify), style);
        Capture(plain, 140);
        var plainFirst = plain.VisualLines[0].Width;
        var plainLast = plain.VisualLines[plain.VisualLines.Count - 1].Width;
        var justifiedPixels = Capture(justified, 140);
        var justifiedLines = justified.VisualLines;
        check(justifiedLines.Count > 1 && justifiedLines.NativeJustification &&
            justifiedLines[0].Width > plainFirst + 2 && Math.Abs(justifiedLines[0].Width - 140) < 1 &&
            Math.Abs(justifiedLines[justifiedLines.Count - 1].Width - plainLast) < 1,
            "Native justification fills a soft-wrapped line and leaves the paragraph's final line at natural width");
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-justify.png"), justifiedPixels);

        const string rtlText = "שלום עולם שלום עולם עוד טקסט כאן";
        using var rtlJustified = (UiInlineText)Material.TextWithLayout(rtlText,
            new(Alignment: UiParagraphAlignment.Justify, RightToLeft: true), style);
        Capture(rtlJustified, 144);
        var rtlLast = rtlJustified.VisualLines[rtlJustified.VisualLines.Count - 1];
        var rtlHit = rtlJustified.VisualLines.SelectionFragments(rtlLast.Start, rtlLast.End, rtlJustified.VisualLines.Count - 1);
        check(rtlHit.Length > 0 && rtlHit.Min(x => x.Left) > 0 && Math.Abs(rtlHit.Max(x => x.Left + x.Width) - 144) < 1,
            "A justified RTL paragraph anchors its short final line to the logical start");

        using var overflow = Dux.SizedBox(Material.TextWithLayout("ABCDEFGH\nYYYY", new(SoftWrap: false,
            Overflow: Material3TextOverflow.Visible), style), width: 44, height: 20);
        using var clippedOverflow = Dux.SizedBox(Material.TextWithLayout("ABCDEFGH\nYYYY", new(SoftWrap: false), style),
            width: 44, height: 20);
        var parent = new UiRect(8, 8, Width - 16, Height - 16);
        var inkVisible = Capture(overflow, 44, 20, parentClip: parent);
        var inkClipped = Capture(clippedOverflow, 44, 20, parentClip: parent);
        var visibleInk = InkBounds(inkVisible, color);
        var clippedInk = InkBounds(inkClipped, color);
        check(visibleInk.X > 52 && visibleInk.Y > 28 && clippedInk.X < 52 && clippedInk.Y < 28,
            "Visible overflow paints outside a fixed allocation in both dimensions while Clip stays inside it");
        var boundedInk = InkBounds(Capture(overflow, 44, 20, parentClip: new UiRect(8, 8, 64, 42)), color);
        check(boundedInk.X < 72 && boundedInk.Y < 50 && boundedInk.X > clippedInk.X,
            "Visible overflow still honors an ancestor clip");
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-visible-overflow.png"), inkVisible);

        const string overflowLink = "Beginning words Link";
        var outsideClicks = 0;
        using var linkedOverflow = Dux.SizedBox(Material.TextWithLayout(overflowLink,
            links: [new(overflowLink.Length - 4, overflowLink.Length, "link", () => outsideClicks++)],
            layout: new(SoftWrap: false, Overflow: Material3TextOverflow.Visible)), width: 44, height: 28);
        Capture(linkedOverflow, 44, 28, parentClip: parent);
        var link = tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Link && e.Node.Name == "Link").Node;
        if (link.ClickablePoint is { } click)
        {
            var at = Idle with { MousePosition = click };
            Capture(linkedOverflow, 44, 28, at with { LeftMouseDown = true, LeftMousePressed = true }, parent);
            Capture(linkedOverflow, 44, 28, at with { LeftMouseReleased = true }, parent);
        }
        check(link.ClickablePoint is { X: > 52 } && outsideClicks == 1,
            "A visible link outside the text box retains its actual pointer target");

        const string fitText = "Hello World";
        var sizing = new Material3TextAutoSize(12, 30, 2);
        var singleLine = new Material3TextLayoutOptions(SoftWrap: false, Overflow: Material3TextOverflow.Ellipsis)
        {
            AutoSize = sizing
        };
        var ink = new UiTextDefaults(Color: color);
        using var auto = (UiInlineText)Material.TextWithLayout(fitText, singleLine, ink);
        Capture(auto, 112, 58);
        var chosen = auto.VisualLines.InlineAutoSize!.Value.FontSize;
        using var next = (UiInlineText)Material.TextWithLayout(fitText, new(SoftWrap: false),
            ink with { FontSize = chosen + sizing.StepSize });
        Capture(next, Width - 16);
        check(chosen >= 12 && chosen < 30 && (chosen - 12) % 2 == 0 && next.VisualLines.Width > 112 &&
            auto.VisualLines[0].Text == fitText,
            "Step-based sizing chooses the largest fitting candidate before applying ellipsis");
        var fittedVersion = auto.VisualLines.Version;
        Capture(auto, 112, 58);
        check(auto.VisualLines.Version == fittedVersion && auto.VisualLines.InlineAutoSize!.Value.FontSize == chosen,
            "A retained paragraph reuses the fitted font and its glyph geometry");

        Capture(auto, 184, 58);
        check(auto.VisualLines.InlineAutoSize is { FontSize: 30 }, "A wider allocation grows text to the configured maximum");
        using var decimalStep = (UiInlineText)Material.TextWithLayout(fitText,
            singleLine with { AutoSize = new(12, 30, .2f) });
        Capture(decimalStep, 184, 58);
        check(decimalStep.VisualLines.InlineAutoSize is { FontSize: 30 },
            "A rounded fractional step includes its representable endpoint");
        Capture(auto, 184, 20);
        check(auto.VisualLines.InlineAutoSize is { FontSize: < 30 } && auto.VisualLines.Height <= 20,
            "The same width with less height selects a smaller font");
        var minimum = Capture(auto, 28, 34);
        check(auto.VisualLines.InlineAutoSize is { FontSize: 12 } && auto.VisualLines[0].Text.EndsWith('…'),
            "If the text cannot fit, the minimum size still uses the configured ellipsis");
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-auto-size.png"), minimum);

        var autoBoundText = "A";
        using var autoBound = (UiInlineText)Material.TextWithLayout(() => autoBoundText, singleLine);
        Capture(autoBound, 112, 58);
        var shortSize = autoBound.VisualLines.InlineAutoSize!.Value.FontSize;
        autoBoundText = fitText;
        Capture(autoBound, 112, 58);
        check(autoBound.VisualLines.InlineAutoSize is { FontSize: var revised } && revised < shortSize &&
            autoBound.VisualLines[0].Text == fitText, "Replacing bound text invalidates the fitted font");

        using var wrappedAuto = (UiInlineText)Material.TextWithLayout(words,
            new(MaxLines: 2, Overflow: Material3TextOverflow.Ellipsis) { AutoSize = sizing });
        Capture(wrappedAuto, 158, 100);
        var wrappedLines = wrappedAuto.VisualLines;
        check(wrappedLines.InlineAutoSize is { FontSize: >= 12 and < 30 } && wrappedLines.Count == 2 &&
            wrappedLines[1].End == words.Length && !wrappedLines[1].Text.EndsWith('…'),
            "Wrapped sizing fits the entire paragraph within its maximum line count");

        var policyCalls = 0;
        var observedSource = string.Empty;
        UiTextSizeMeasurement largeProbe = default;
        var policyLayout = singleLine with
        {
            AutoSize = null,
            AutoSizePolicy = scope =>
            {
                policyCalls++;
                observedSource = scope.Text;
                if (scope.MaxLines != 1 || scope.AvailableWidth <= 0 || scope.AvailableHeight <= 0)
                    throw new InvalidOperationException("The sizing policy did not receive the paragraph constraints.");
                largeProbe = scope.Measure(30);
                return largeProbe.Fits ? 30 : scope.Measure(17).Fits ? 17 : 11;
            }
        };
        var policyText = fitText;
        using var customSize = (UiInlineText)Material.TextWithLayout(() => policyText, policyLayout, ink with { FontSize = 65 });
        var customImage = Capture(customSize, 112, 58);
        check(observedSource == fitText && largeProbe is { Fits: false, LineCount: 1, Width: > 112 } &&
            customSize.VisualLines.InlineAutoSize is { FontSize: 17 } && customSize.VisualLines[0].Text == fitText,
            "A custom policy measures the complete styled text and overrides an explicit base font size");
        var previousCalls = policyCalls;
        Capture(customSize, 112, 58);
        check(policyCalls == previousCalls, "An unchanged paragraph retains its custom font size without another policy call");
        policyText = "Hi";
        Capture(customSize, 112, 58);
        check(policyCalls > previousCalls && observedSource == "Hi" && customSize.VisualLines.InlineAutoSize is { FontSize: 30 },
            "A custom policy recalculates when bound text changes");

        var candidates = new float[] { 17, 11, 30, 17 };
        using var candidateSize = (UiInlineText)Material.TextWithLayout(fitText,
            policyLayout with { AutoSizePolicy = null, FontSizeCandidates = candidates }, ink);
        Array.Fill(candidates, 30);
        var candidateImage = Capture(candidateSize, 112, 58);
        check(candidateSize.VisualLines.InlineAutoSize is { FontSize: 17 } && InkBounds(candidateImage, color) == InkBounds(customImage, color),
            "A candidate list is snapshotted and chooses the same non-uniform size and glyph bounds as the custom policy");
        Capture(candidateSize, 28, 34);
        check(candidateSize.VisualLines.InlineAutoSize is { FontSize: 11 } && candidateSize.VisualLines[0].Text.EndsWith('…'),
            "A candidate list uses its minimum and applies ellipsis when none fit");
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-custom-auto-size.png"), candidateImage);

        using var clippedCandidates = (UiInlineText)Material.TextWithLayout("Hi",
            new(SoftWrap: false) { FontSizeCandidates = [11, 17, 30] });
        Capture(clippedCandidates, 112, 58);
        var tallSize = clippedCandidates.VisualLines.InlineAutoSize!.Value.FontSize;
        Capture(clippedCandidates, 112, 22);
        check(tallSize == 30 && clippedCandidates.VisualLines.InlineAutoSize is { FontSize: < 30 },
            "Candidate sizing with Clip remeasures when only the allocated height changes");

        const string rows = "First\nLast";
        var tall = style with { LineHeight = 48 };
        using var topAligned = (UiInlineText)Material.TextWithLayout(rows,
            HeightLayout(UiLineHeightAlignment.Top), tall);
        using var bottomAligned = (UiInlineText)Material.TextWithLayout(rows,
            HeightLayout(UiLineHeightAlignment.Bottom), tall);
        using var quarterAligned = (UiInlineText)Material.TextWithLayout(rows,
            HeightLayout(UiLineHeightAlignment.Center, ratio: .25f), tall);
        var topImage = Capture(topAligned, 140);
        var bottomImage = Capture(bottomAligned, 140);
        var quarterImage = Capture(quarterAligned, 140);
        var topInk = InkBounds(topImage, color).Y;
        var bottomInk = InkBounds(bottomImage, color).Y;
        var quarterInk = InkBounds(quarterImage, color).Y;
        check(topAligned.VisualLines.Height == 96 && bottomAligned.VisualLines.Height == 96 &&
            bottomInk > topInk + 12 && MathF.Abs(quarterInk - (topInk + (bottomInk - topInk) * .25f)) <= 2,
            "Top, bottom and a custom proportion distribute the same line height and move actual glyph ink");
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-line-height.png"), bottomImage);

        using var untrimmed = (UiInlineText)Material.TextWithLayout(rows, HeightLayout(UiLineHeightAlignment.Center), tall);
        using var trimmed = (UiInlineText)Material.TextWithLayout(rows,
            HeightLayout(UiLineHeightAlignment.Center, UiLineHeightTrim.Both), tall);
        Capture(untrimmed, 140);
        Capture(trimmed, 140);
        var untrimmedRows = untrimmed.VisualLines;
        var trimmedRows = trimmed.VisualLines;
        var fullGap = untrimmedRows.InlineLinkVerticalBounds(1).Top - untrimmedRows.InlineLinkVerticalBounds(0).Top;
        var trimmedGap = trimmedRows.InlineLinkVerticalBounds(1).Top - trimmedRows.InlineLinkVerticalBounds(0).Top;
        check(trimmedRows.Height < untrimmedRows.Height && MathF.Abs(fullGap - trimmedGap) < .1f &&
            MathF.Abs(trimmedRows.InlineLinkVerticalBounds(0).Top) < .1f,
            "Outer trim removes paragraph padding and preserves the interior baseline distance");

        var shortHeight = style with { LineHeight = 12 };
        using var fixedRows = (UiInlineText)Material.TextWithLayout(rows, HeightLayout(UiLineHeightAlignment.Center), shortHeight);
        using var minimumRows = (UiInlineText)Material.TextWithLayout(rows,
            HeightLayout(UiLineHeightAlignment.Center, mode: UiLineHeightMode.Minimum), shortHeight);
        using var tightRows = (UiInlineText)Material.TextWithLayout(rows,
            HeightLayout(UiLineHeightAlignment.Center, UiLineHeightTrim.Both, UiLineHeightMode.Tight), shortHeight);
        Capture(fixedRows, 140);
        Capture(minimumRows, 140);
        Capture(tightRows, 140);
        check(MathF.Abs(tightRows.VisualLines.Height - 24) < .1f && fixedRows.VisualLines.Height > 24 &&
            minimumRows.VisualLines.Height > fixedRows.VisualLines.Height,
            "Tight, fixed and minimum modes make distinct choices below the font's natural line height");

        const string mixed = "Small\nLARGE\nSmall";
        var ranges = new Material3TextStyleRange[] { new(6, 11, new(FontSize: 38)) };
        var mixedSize = (UiInlineText)Material.TextWithLayout(mixed, ranges, HeightLayout(UiLineHeightAlignment.Proportional));
        using var mixedStyle = Material.ProvideTextStyle(mixedSize, new UiTextDefaults(FontSize: 14, LineHeight: 24));
        Capture(mixedStyle, 140);
        check(mixedSize.VisualLines.Count == 3 && mixedSize.VisualLines[0].Height == 24 &&
            mixedSize.VisualLines[1].Height == mixedSize.VisualLines[0].Height &&
            mixedSize.VisualLines[2].Height == mixedSize.VisualLines[0].Height,
            "The pinned fixed mode uses the first line metrics when a later span has a larger font");

        var alignedClicks = 0;
        var shiftedLink = Material.TextWithLayout("First", links: [new(0, 5, "first", () => alignedClicks++)],
            layout: HeightLayout(UiLineHeightAlignment.Bottom));
        using var shiftedStyle = Material.ProvideTextStyle(shiftedLink, tall);
        var shiftedInk = InkBounds(Capture(shiftedStyle, 140), color).Y;
        var shifted = tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Link && e.Node.Name == "First").Node;
        if (shifted.ClickablePoint is { } clickPoint)
        {
            var atPoint = Idle with { MousePosition = clickPoint };
            Capture(shiftedStyle, 140, input: atPoint with { LeftMouseDown = true, LeftMousePressed = true });
            Capture(shiftedStyle, 140, input: atPoint with { LeftMouseReleased = true });
        }
        check(shifted.ClickablePoint is { Y: > 30 } && shiftedInk >= shifted.Bounds.Y &&
            shiftedInk < shifted.Bounds.Y + shifted.Bounds.Height && alignedClicks == 1,
            "The link's pointer and accessibility target follow the shifted glyph row");

        using var trimmedEllipsis = (UiInlineText)Material.TextWithLayout(words,
            HeightLayout(UiLineHeightAlignment.Center, UiLineHeightTrim.Both) with
            {
                MaxLines = 2,
                Overflow = Material3TextOverflow.Ellipsis
            }, tall);
        Capture(trimmedEllipsis, 140, height: 85);
        check(trimmedEllipsis.VisualLines.Count == 2 && trimmedEllipsis.VisualLines[1].Text.EndsWith('…') &&
            trimmedEllipsis.VisualLines.Height < 85 && trimmedEllipsis.VisualLines.InlineLinkVerticalBounds(1).Height > 0,
            "A trimmed limited paragraph reserves two visible lines and aligns the fitted ellipsis to its baseline");

        var indentedText = words + "\r\n" + words;
        using var firstAndRest = (UiInlineText)Material.TextWithLayout(indentedText,
            new Material3TextLayoutOptions { Indent = new(30, 8) }, style);
        var indentedImage = Capture(firstAndRest, 140);
        var indentedRows = firstAndRest.VisualLines;
        var secondStart = indentedRows.FindLine(words.Length + 2);
        var firstOffsets = indentedRows.AlignmentOffsets(140, UiItemHorizontalAlign.Left).ToArray();
        Capture(plain, 110);
        check(firstOffsets.Length > 4 && firstOffsets[0] == 30 && firstOffsets[1] == 8 && firstOffsets[secondStart] == 30 &&
            indentedRows[0].End == plain.VisualLines[0].End && indentedRows[secondStart].Start == words.Length + 2 &&
            Enumerable.Range(0, indentedRows.Count).All(line => indentedRows[line].Width + firstOffsets[line] <= 140.01f),
            "Independent first and continuation indents limit wrapping and reset at a CRLF without shifting source indices");
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-indent.png"), indentedImage);
        using var scopedIndent = Material.ProvideTextStyle(Material.TextWithLayout(indentedText, new()), style with
        {
            TextIndent = new(30, 8)
        });
        check(Capture(scopedIndent, 140).AsSpan().SequenceEqual(indentedImage),
            "A scoped indent paints the same wrapped lines as explicit paragraph options");

        using var hanging = (UiInlineText)Material.TextWithLayout(words,
            new Material3TextLayoutOptions { Indent = new(0, 32) }, style);
        Capture(hanging, 140);
        Capture(plain, 140);
        var hangingRows = hanging.VisualLines;
        check(hangingRows[0].End == plain.VisualLines[0].End && hangingRows.Count >= plain.VisualLines.Count &&
            hangingRows.AlignmentOffsets(140, UiItemHorizontalAlign.Left)[1] == 32 &&
            hangingRows[1].Width < 109, "A hanging indent preserves the first line and narrows wrapped continuation lines");

        using var emIndent = (UiInlineText)Material.TextWithLayout(rows,
            new Material3TextLayoutOptions { Indent = new(1.5f, FirstLineUnit: UiParagraphIndentUnit.Em) }, style);
        Capture(emIndent, 140);
        check(emIndent.VisualLines.AlignmentOffsets(140, UiItemHorizontalAlign.Left).ToArray().SequenceEqual([30f, 30f]),
            "An em indent follows the paragraph font size and starts again after a hard break");

        using var paddedJustify = (UiInlineText)Material.TextWithLayout(words,
            new(Alignment: UiParagraphAlignment.Justify) { Indent = new(18, 8) }, style);
        Capture(paddedJustify, 140);
        var paddedRows = paddedJustify.VisualLines;
        check(paddedRows.NativeJustification && MathF.Abs(paddedRows[0].Width - 122) < 1 &&
            paddedRows.AlignmentOffsets(140, UiItemHorizontalAlign.Left)[0] == 18,
            "Justification fills the available width and uses the indented leading edge");

        const string rtlIndentText = "שלום עולם";
        using var rtlIndent = (UiInlineText)Material.TextWithLayout(rtlIndentText,
            new(SoftWrap: false, RightToLeft: true) { Indent = new(22) }, style);
        Capture(rtlIndent, 144);
        var rtlIndentRows = rtlIndent.VisualLines;
        var rtlInsetFragments = rtlIndentRows.SelectionFragments(0, rtlIndentText.Length, 0);
        var rightOffset = rtlIndentRows.AlignmentOffsets(144, UiItemHorizontalAlign.Right)[0];
        check(rtlInsetFragments.Length > 0 && MathF.Abs(rtlInsetFragments.Max(f => f.Left + f.Width) + rightOffset - 122) < 1,
            "An indented right-to-left paragraph offsets its right edge and its source fragments");

        using var indentedEllipsis = (UiInlineText)Material.TextWithLayout(words,
            new(SoftWrap: false, MaxLines: 1, Overflow: Material3TextOverflow.Ellipsis) { Indent = new(50) }, style);
        Capture(indentedEllipsis, 120);
        var indentedShort = indentedEllipsis.VisualLines;
        check(indentedShort[0].Text.EndsWith('…') && indentedShort[0].Width <= 70 &&
            indentedShort.AlignmentOffsets(120, UiItemHorizontalAlign.Left)[0] == 50,
            "Ellipsis fits within the remaining width rather than painting across the indent");

        var indentClicks = 0;
        using var indentLink = Material.TextWithLayout("First",
            links: [new(0, 5, "indent", () => indentClicks++)],
            layout: new() { Indent = new(45) });
        Capture(indentLink, 140);
        var indentHit = tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Link && e.Node.Name == "First").Node;
        if (indentHit.ClickablePoint is { } indentPoint)
        {
            var inside = Idle with { MousePosition = indentPoint };
            Capture(indentLink, 140, input: inside with { LeftMousePressed = true, LeftMouseDown = true });
            Capture(indentLink, 140, input: inside with { LeftMouseReleased = true });
        }
        check(indentHit.Bounds.X >= 52 && indentClicks == 1, "The link's accessible bounds and pointer target follow indentation");

        using var outdented = Material.TextWithLayout("WW", new(SoftWrap: false, Overflow: Material3TextOverflow.Visible)
        {
            Indent = new(-6)
        }, style);
        var outdentImage = Capture(outdented, 70, parentClip: new UiRect(0, 8, Width, Height - 16));
        check(LeftInk(outdentImage, color) < 8, "Visible overflow preserves a negative first-line indent outside the text box");

        const string optimizeText = "One two three four five six seven eight nine ten eleven twelve thirteen fourteen.";
        using var greedyBreaks = (UiInlineText)Material.TextWithLayout(optimizeText, new(), style);
        using var qualityBreaks = (UiInlineText)Material.TextWithLayout(optimizeText,
            new Material3TextLayoutOptions { BreakStrategy = UiParagraphBreakStrategy.HighQuality }, style);
        using var balancedBreaks = (UiInlineText)Material.TextWithLayout(optimizeText,
            new Material3TextLayoutOptions { BreakStrategy = UiParagraphBreakStrategy.Balanced }, style);
        using var justifiedBreaks = (UiInlineText)Material.TextWithLayout(optimizeText,
            new(Alignment: UiParagraphAlignment.Justify) { BreakStrategy = UiParagraphBreakStrategy.Balanced }, style);
        var balancedImproved = false;
        var qualityImproved = false;
        var justifiedOptimized = false;
        var preservesText = true;
        var widths = new[] { 108f, 120f, 132f, 144f, 156f, 168f, 180f };
        foreach (var width in widths)
        {
            Capture(greedyBreaks, width);
            Capture(qualityBreaks, width);
            var balancedImage = Capture(balancedBreaks, width);
            var plainLines = greedyBreaks.VisualLines;
            var quality = qualityBreaks.VisualLines;
            var balanced = balancedBreaks.VisualLines;
            qualityImproved |= quality.Count == plainLines.Count && Quality(quality, width) + 1 < Quality(plainLines, width);
            if (!balancedImproved && balanced.Count == plainLines.Count && Spread(balanced) + 2 < Spread(plainLines))
            {
                balancedImproved = true;
                fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-balanced-breaks.png"), balancedImage);
            }
            preservesText &= Covers(quality) && Covers(balanced);
            if (!justifiedOptimized && !LineEnds(plainLines).SequenceEqual(LineEnds(balanced)))
            {
                Capture(justifiedBreaks, width);
                var justifiedPlan = justifiedBreaks.VisualLines;
                justifiedOptimized = justifiedPlan.NativeJustification &&
                    LineEnds(justifiedPlan).SequenceEqual(LineEnds(balanced)) &&
                    Enumerable.Range(0, justifiedPlan.Count - 1).Any(line =>
                        MathF.Abs(justifiedPlan[line].Width - width) < 1);
            }
        }
        check(preservesText && qualityImproved, "Paragraph-quality wrapping minimizes unused space before the last line at native break boundaries");
        check(preservesText && balancedImproved, "Balanced wrapping reduces variation between line lengths without rewriting the source");
        check(justifiedOptimized, "A balanced paragraph keeps its selected break positions when the native engine justifies continuation rows");

        const string discretionary = "un\u00addiscoverable";
        using var softHyphenSimple = (UiInlineText)Material.TextWithLayout(discretionary, new(), style);
        using var softHyphenBalanced = (UiInlineText)Material.TextWithLayout(discretionary,
            new Material3TextLayoutOptions { BreakStrategy = UiParagraphBreakStrategy.Balanced }, style);
        Capture(softHyphenSimple, 44);
        Capture(softHyphenBalanced, 44);
        check(softHyphenBalanced.VisualLines.Count > 1 &&
            LineEnds(softHyphenSimple.VisualLines).SequenceEqual(LineEnds(softHyphenBalanced.VisualLines)) &&
            softHyphenBalanced.VisualLines[^1].End == discretionary.Length,
            "Authored discretionary hyphens retain native shaping and all original source offsets");

        const string oversizedWord = "Pneumonoultramicroscopicsilicovolcanoconiosis";
        using var emergency = (UiInlineText)Material.TextWithLayout(oversizedWord,
            new Material3TextLayoutOptions { BreakStrategy = UiParagraphBreakStrategy.HighQuality }, style);
        Capture(emergency, 75);
        check(emergency.VisualLines.Count > 2 && emergency.VisualLines[^1].End == oversizedWord.Length,
            "Paragraph optimization preserves emergency breaking within an overlong word");

        var british = MaterialHyphenation.Resolve("en-GB");
        var american = MaterialHyphenation.Resolve("en-US");
        var french = MaterialHyphenation.Resolve("fr-CA");
        check(british("manuscript").Select(cut => cut.Position).SequenceEqual([2, 4]) &&
            american("associate").Select(cut => cut.Position).SequenceEqual([2, 4]),
            "Automatic hyphenation uses the original locale-specific British and American dictionaries");
        check(british("uni\u00adversity").Length == 0 &&
            british("uni\u00adversity manuscript").Select(cut => cut.Position).SequenceEqual([14, 16]),
            "Authored soft hyphens suppress dictionary cuts in the marked word and retain them in other words");
        var reference = Path.Combine(AppContext.BaseDirectory, "Fixtures", "AndroidHyphenation", "expected.tsv");
        var cases = File.ReadLines(reference).Select(line => line.Split('\t')).GroupBy(parts => parts[0]).ToArray();
        check(cases.Length == 52 && cases.All(group => group.Count() == 2),
            "The Android pattern corpus exercises each of the 52 effective dictionaries");
        foreach (var group in cases)
        {
            var dictionary = MaterialHyphenation.Resolve(group.Key);
            var marker = group.Key switch
            {
                "hy" => '\u058a',
                "kn" or "ml" or "ta" or "te" => '\0',
                _ => '\u2010'
            };
            var errors = new List<string>();
            foreach (var referenceWord in group)
            {
                var cuts = dictionary(referenceWord[1]);
                var positions = string.Join(",", cuts.Select(cut => cut.Position));
                if (positions != referenceWord[2] || cuts.Any(cut => cut.Marker != marker || cut.WordEnd != referenceWord[1].Length))
                    errors.Add($"{referenceWord[1]} expected {referenceWord[2]}, observed {positions}");
            }
            check(errors.Count == 0, $"The {group.Key} compiled Android dictionary matches its source patterns{(
                errors.Count == 0 ? string.Empty : $" ({string.Join("; ", errors)})")}");
        }
        check(MaterialHyphenation.Resolve("en-US")("TABLE").Select(cut => cut.Position).SequenceEqual([2]) &&
            MaterialHyphenation.Resolve("ml")("കകകകക").Select(cut => (cut.Position, cut.Marker))
                .SequenceEqual([(2, '\0'), (3, '\0')]),
            "Android's English exception and Malayalam non-marking hyphenation match Minikin");
        check(MaterialHyphenation.Resolve("am-ET")("ሀሀሀሀ").SequenceEqual(MaterialHyphenation.Resolve("und-Ethi")("ሀሀሀሀ"))
            && MaterialHyphenation.Resolve("no-NO")("hyphenation").SequenceEqual(MaterialHyphenation.Resolve("nb")("hyphenation")),
            "Android locale aliases use the Ethiopic and Norwegian pattern data");
        var frenchComposed = french("répartition");
        var frenchDecomposed = french("re\u0301partition");
        check(frenchComposed.Length > 0 && frenchDecomposed.Select(cut => cut.Position).SequenceEqual(
            frenchComposed.Select(cut => cut.Position + 1)) && frenchDecomposed.All(cut => cut.WordEnd == "re\u0301partition".Length),
            "French patterns match normalized letters and map breaks back to the original decomposed text");

        const string automaticWord = "university";
        var automaticOptions = new Material3TextLayoutOptions
        {
            Hyphens = Material3Hyphens.Auto,
            HyphenationLocale = "en-GB"
        };
        using var automaticHyphen = (UiInlineText)Material.TextWithLayout(automaticWord, automaticOptions, style);
        using var disabledHyphen = (UiInlineText)Material.TextWithLayout(automaticWord, new(), style);
        using var unknownHyphen = (UiInlineText)Material.TextWithLayout(automaticWord,
            automaticOptions with { HyphenationLocale = "ko-KR" }, style);
        var autoImage = Capture(automaticHyphen, 60);
        Capture(disabledHyphen, 60);
        Capture(unknownHyphen, 60);
        var automaticRows = automaticHyphen.VisualLines;
        var initial = automaticRows.NativeParagraph!.Lines.Span[0];
        var initialSelection = automaticRows.SelectionFragments(0, automaticRows[0].End, 0);
        var hasVisibleMark = initial.HasDiscretionaryHyphen && initialSelection.Length != 0 &&
            initial.Advance > initialSelection.Max(fragment => fragment.Left + fragment.Width) + 1;
        check(hasVisibleMark && automaticRows[^1].End == automaticWord.Length &&
            automaticRows[0].Text.IndexOf('\u2010') < 0 &&
            !disabledHyphen.VisualLines.NativeParagraph!.Lines.ToArray().Any(row => row.HasDiscretionaryHyphen),
            "An automatic hyphen has native painted advance without adding to the original source or selection");
        check(LineEnds(unknownHyphen.VisualLines).SequenceEqual(LineEnds(disabledHyphen.VisualLines)) &&
            !unknownHyphen.VisualLines.NativeParagraph!.Lines.ToArray().Any(row => row.HasDiscretionaryHyphen),
            "A locale without a bundled dictionary preserves the original native line breaking");
        fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-auto-hyphens.png"), autoImage);

        var inheritedHyphens = new Material3TextParagraphStyle { Hyphens = Material3Hyphens.Auto, HyphenationLocale = "en-GB" };
        var scopeHyphen = (UiInlineText)Material.TextWithLayout(automaticWord, new()
        {
            LineBreak = new(Strategy: UiParagraphBreakStrategy.Simple)
        }, style);
        var scopeUnhyphenated = (UiInlineText)Material.TextWithLayout(automaticWord,
            new() { Hyphens = Material3Hyphens.None }, style);
        using var effectiveHyphen = Material.ProvideTextStyle(scopeHyphen, inheritedHyphens);
        using var overriddenHyphen = Material.ProvideTextStyle(scopeUnhyphenated, inheritedHyphens);
        Capture(effectiveHyphen, 60);
        Capture(overriddenHyphen, 60);
        check(scopeHyphen.VisualLines.NativeParagraph!.Lines.Span[0].HasDiscretionaryHyphen &&
            LineEnds(scopeHyphen.VisualLines).SequenceEqual(LineEnds(automaticHyphen.VisualLines)) &&
            !scopeUnhyphenated.VisualLines.NativeParagraph!.Lines.ToArray().Any(row => row.HasDiscretionaryHyphen),
            "A local line break policy retains inherited hyphenation and explicit None clears it");

        var repeatedWord = automaticWord + automaticWord;
        using var rangedHyphens = (UiInlineText)Material.TextWithLayout(repeatedWord, new Material3TextLayoutOptions
        {
            HyphenationLocale = "en-GB",
            ParagraphRanges =
            [
                new(0, repeatedWord.Length, new() { Hyphens = Material3Hyphens.Auto }),
                new(automaticWord.Length, repeatedWord.Length, new())
            ]
        }, style);
        Capture(rangedHyphens, 60);
        var rangedHyphenRows = rangedHyphens.VisualLines;
        var automaticRow = rangedHyphenRows.EditorLineHasDiscretionaryHyphen(0);
        var disabledRows = Enumerable.Range(0, rangedHyphenRows.Count).Where(i => rangedHyphenRows[i].Start >= automaticWord.Length);
        check(automaticRow && disabledRows.Any() && disabledRows.All(i => !rangedHyphenRows.EditorLineHasDiscretionaryHyphen(i)) &&
            rangedHyphenRows[^1].End == repeatedWord.Length && rangedHyphens.Text == repeatedWord,
            "Automatic hyphenation stays in its own paragraph range and nested omissions use the base mode");

        var markedWord = "uni\u00adversity";
        using var disabledRange = (UiInlineText)Material.TextWithLayout(automaticWord + markedWord, automaticOptions with
        {
            ParagraphRanges = [new(automaticWord.Length, automaticWord.Length + markedWord.Length,
                new() { Hyphens = Material3Hyphens.None })]
        }, style);
        Capture(disabledRange, 60);
        var disabledRangeRows = disabledRange.VisualLines;
        var authoredRow = Array.IndexOf(LineEnds(disabledRangeRows), automaticWord.Length + 4);
        check(disabledRangeRows.EditorLineHasDiscretionaryHyphen(0) && authoredRow >= 0 &&
            disabledRangeRows.EditorLineHasDiscretionaryHyphen(authoredRow) && disabledRange.Text == automaticWord + markedWord,
            "A range can turn off the base dictionary while retaining its authored soft hyphens");

        var automaticClicks = 0;
        var linkText = (UiInlineText)Material.TextWithLayout(automaticWord,
            links: [new(0, automaticWord.Length, "word", () => automaticClicks++)], layout: automaticOptions);
        using var automaticLink = Material.ProvideTextStyle(linkText, style);
        Capture(automaticLink, 60);
        var autoLink = tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Link &&
            e.Node.Name == automaticWord).Node;
        var linkRows = linkText.VisualLines;
        var linkFirst = linkRows.NativeParagraph!.Lines.Span[0];
        var linkCluster = linkRows.SelectionFragments(0, linkRows[0].End, 0);
        if (linkCluster.Length > 0 && autoLink.ClickablePoint is { } point)
        {
            var glyphEnd = linkCluster.Max(fragment => fragment.Left + fragment.Width);
            var mark = Idle with { MousePosition = new(8 + (glyphEnd + linkFirst.Advance) / 2, point.Y) };
            Capture(automaticLink, 60, input: mark with { LeftMousePressed = true, LeftMouseDown = true });
            Capture(automaticLink, 60, input: mark with { LeftMouseReleased = true });
            var originalInk = Idle with { MousePosition = point };
            Capture(automaticLink, 60, input: originalInk with { LeftMousePressed = true, LeftMouseDown = true });
            Capture(automaticLink, 60, input: originalInk with { LeftMouseReleased = true });
        }
        check(linkFirst.HasDiscretionaryHyphen && automaticClicks == 1,
            "A generated hyphen is outside the link hit area and the accessible name stays unchanged");

        var arial = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
        if (File.Exists(arial))
        {
            fixture.Context.SetTypographyFonts(new(arial, arial, arial));
            fixture.Context.SetDirectTextPrimaryFontPath(arial);
            Capture(automaticHyphen, 60);
            check(automaticHyphen.VisualLines.NativeParagraph!.Lines.Span[0].HasDiscretionaryHyphen &&
                automaticHyphen.Text == automaticWord,
                "Automatic hyphenation works with Arial as the sole font and retains the original spelling");
        }

        CheckLocaleLineBreaks();
        CheckHyphenEdits();
        CheckCompoundAndBidiWrapping();

        void CheckCompoundAndBidiWrapping()
        {
            const string compound = "guarda-chuva";
            var portuguese = MaterialHyphenation.Resolve("pt-BR")(compound);
            check(portuguese.Any(cut => cut.Position == 6 && cut.Edit == UiHyphenationEdit.None) &&
                portuguese.Any(cut => cut.Position == 7 && cut.Edit == UiHyphenationEdit.Suppress),
                "Portuguese patterns move a compound break before its original hyphen");
            var portugueseStyle = new UiTextDefaults(FontSize: 20, LineHeight: 28, Color: color) { LetterSpacing = 0 };
            using var wrapped = (UiInlineText)Material.TextWithLayout(compound, new()
            {
                Hyphens = Material3Hyphens.Auto,
                HyphenationLocale = "pt-BR"
            }, portugueseStyle);
            var image = Capture(wrapped, 72);
            var compoundRows = wrapped.VisualLines;
            check(compoundRows.Count == 2 && compoundRows[0].End == 6 && compoundRows[1].Start == 6 &&
                compoundRows.SelectionFragments(6, 7, 1).Any(fragment => fragment.Width > 0) && wrapped.Text == compound &&
                !compoundRows.NativeParagraph!.Lines.ToArray().Any(row => row.HasDiscretionaryHyphen),
                $"Portuguese wrapping places the existing hyphen on the second line ({string.Join(",", LineEnds(compoundRows))})");
            fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-portuguese-compound.png"), image);

            var bidiStyle = new UiTextDefaults(FontSize: 16, LineHeight: 24, Color: color) { LetterSpacing = 0 };
            const string directed = "\u202eABC DEF\u202c xyz";
            using var native = (UiInlineText)Material.TextWithLayout(directed, new(), bidiStyle);
            using var optimized = (UiInlineText)Material.TextWithLayout(directed,
                new() { BreakStrategy = UiParagraphBreakStrategy.HighQuality }, bidiStyle);
            Capture(native, 40);
            var directionImage = Capture(optimized, 40);
            check(LineEnds(optimized.VisualLines).SequenceEqual(LineEnds(native.VisualLines)) &&
                optimized.VisualLines.Count == 3 && optimized.VisualLines[1].Start == 5 &&
                CaretX(optimized.VisualLines, 5, 1) > CaretX(optimized.VisualLines, 7, 1) &&
                MatchLineCarets(native.VisualLines, optimized.VisualLines) && optimized.Text == directed,
                "An explicit RTL override retains its following line's native caret order and original source");
            fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-bidi-continuation.png"), directionImage);

            using var indented = (UiInlineText)Material.TextWithLayout(directed,
                new() { Indent = new(3) }, bidiStyle);
            Capture(indented, 40);
            check(indented.VisualLines[1].Start == 5 &&
                CaretX(indented.VisualLines, 5, 1) > CaretX(indented.VisualLines, 7, 1) &&
                indented.VisualLines[^1].End == directed.Length,
                "Bidi scopes are also preserved when the continuation indent changes native line widths");

            const string isolate = "\u2068\u2066XYZ\u2069 \u05d0\u05d1\u05d2\u2069";
            check(UnicodeParagraphDirection.ResolveBidiIsolates(isolate)[0] == '\u2067' &&
                UnicodeParagraphDirection.ResolveBidiIsolates("\u2068123\u2069")[0] == '\u2066',
                "A first-strong isolate uses the full paragraph and ignores strong letters in nested isolates");

            var arabicLocale = bidiStyle with { LocaleList = "ar-SA" };
            check(DigitOrder("12-34").SequenceEqual([0, 1, 3, 4]),
                "DirectWrite keeps the Unicode numeric run for European digits with an Arabic locale");
            check(DigitOrder("سلام 12-34").SequenceEqual([8, 9, 5, 6]) &&
                DigitOrder("١٢-٣٤").SequenceEqual([3, 4, 0, 1]),
                "Numeric ordering preserves Arabic text context and Arabic-Indic digits");

            int[] DigitOrder(string value)
            {
                using var numeric = (UiInlineText)Material.TextWithLayout(value, new(RightToLeft: true), arabicLocale);
                Capture(numeric, 160);
                return numeric.VisualLines.NativeParagraph!.Runs.ToArray().SelectMany(run => run.Glyphs.ToArray())
                    .Where(glyph => char.IsDigit(value[glyph.SourcePosition])).OrderBy(glyph => glyph.X)
                    .Select(glyph => glyph.SourcePosition).ToArray();
            }

            const string mixed = "Latin مرحبا + 123 : مرحبا END";
            var mixedStyle = bidiStyle with { FontSize = 20 };
            using var mixedNative = (UiInlineText)Material.TextWithLayout(mixed, new(), mixedStyle);
            using var mixedOptimized = (UiInlineText)Material.TextWithLayout(mixed,
                new() { BreakStrategy = UiParagraphBreakStrategy.HighQuality }, mixedStyle);
            var compared = 0;
            var sameVisualOrder = true;
            foreach (var width in new[] { 80f, 92f, 100f, 110f, 120f })
            {
                Capture(mixedNative, width);
                var mixedPixels = Capture(mixedOptimized, width);
                var first = mixedNative.VisualLines.NativeParagraph!;
                var second = mixedOptimized.VisualLines.NativeParagraph!;
                var firstStarts = first.Lines.ToArray().Select(row => row.Start);
                var secondStarts = second.Lines.ToArray().Select(row => row.Start);
                if (!firstStarts.SequenceEqual(secondStarts) || first.Lines.Length < 2)
                    continue;
                compared++;
                for (var row = 0; row < first.Lines.Length; row++)
                    sameVisualOrder &= VisualOrder(first.Lines.Span[row]).SequenceEqual(VisualOrder(second.Lines.Span[row]));
                sameVisualOrder &= second.Carets.Length == mixed.Length + 1 && mixedOptimized.Text == mixed;
                if (compared == 1)
                    fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-weak-neutral-bidi.png"), mixedPixels);
            }
            check(compared > 0 && sameVisualOrder,
                $"Optimized paragraph shaping preserves native punctuation order and original character selection at {compared} matched wrap widths");

            const string separated = "Latin مرحبا + \u2028123 : مرحبا END";
            using var separatorNative = (UiInlineText)Material.TextWithLayout(separated, new(), mixedStyle);
            Capture(separatorNative, 160);
            var expectedSeparator = separatorNative.VisualLines.NativeParagraph!;
            foreach (var strategy in new[] { UiParagraphBreakStrategy.Simple, UiParagraphBreakStrategy.HighQuality })
            {
                using var separatorText = (UiInlineText)Material.TextWithLayout(separated, new()
                {
                    TextDirection = Material3TextDirection.ContentOrLtr, BreakStrategy = strategy
                }, mixedStyle);
                var separatorPixels = Capture(separatorText, 160);
                var actual = separatorText.VisualLines.NativeParagraph!;
                check(actual.Lines.Length == expectedSeparator.Lines.Length &&
                    actual.Lines.ToArray().Select(row => (row.Start, row.NewlineLength))
                        .SequenceEqual(expectedSeparator.Lines.ToArray().Select(row => (row.Start, row.NewlineLength))) &&
                    actual.Lines.ToArray().Zip(expectedSeparator.Lines.ToArray()).All(rows =>
                        VisualOrder(rows.First, separated).SequenceEqual(VisualOrder(rows.Second, separated))) &&
                    separatorText.Text == separated && actual.Carets.Length == separated.Length + 1,
                    $"U+2028 keeps bidi context, selection and authored line offsets in {strategy} layout");
                if (strategy == UiParagraphBreakStrategy.HighQuality)
                    fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-authored-line-separator.png"), separatorPixels);
            }

            const string indentedBreaks = "\u2028Latin مرحبا +\u2028שלום 123\u2028";
            using var indentedSeparators = (UiInlineText)Material.TextWithLayout(indentedBreaks, new()
            {
                TextDirection = Material3TextDirection.ContentOrLtr,
                BreakStrategy = UiParagraphBreakStrategy.HighQuality,
                Indent = new(6, 14)
            }, mixedStyle);
            Capture(indentedSeparators, 240);
            var preserved = indentedSeparators.VisualLines.NativeParagraph!;
            var authoredPositions = preserved.Lines.ToArray().Where(row => row.NewlineLength == 1).Select(row => row.Start + row.Length);
            check(preserved.Lines.Length == 4 && preserved.Lines.Span[0].Length == 0 && preserved.Lines.Span[^1].Length == 0 &&
                authoredPositions.SequenceEqual(Enumerable.Range(0, indentedBreaks.Length).Where(i => indentedBreaks[i] == '\u2028')) &&
                preserved.Lines.ToArray().All(row => row.ResolvedRightToLeft == false) &&
                Enumerable.Range(0, preserved.Lines.Length).Select(indentedSeparators.VisualLines.InlineIndent)
                    .SequenceEqual(new[] { 6f, 14f, 14f, 14f }),
                "Leading and trailing U+2028 separators keep empty rows, direction and continuation indent");

            const string isolated = "ABC \u2067שלום \u2028(123 + DEF)\u2069 end";
            foreach (var rtl in new[] { false, true })
            {
                using var isolatedText = (UiInlineText)Material.TextWithLayout(isolated,
                    new(RightToLeft: rtl) { BreakStrategy = UiParagraphBreakStrategy.HighQuality }, mixedStyle);
                var isolatePixels = Capture(isolatedText, 80);
                var layout = isolatedText.VisualLines.NativeParagraph!;
                var open = isolated.IndexOf('(');
                var close = isolated.IndexOf(')');
                var firstLine = layout.Lines.ToArray().Single(row => open >= row.Start && open < row.Start + row.Length);
                var finalLine = layout.Lines.ToArray().Single(row => close >= row.Start && close < row.Start + row.Length);
                check(firstLine.Geometry.SelectionEdge(open - firstLine.Start, trailing: false)?.RightToLeft == true &&
                    finalLine.Geometry.SelectionEdge(close - finalLine.Start, trailing: false)?.RightToLeft == true &&
                    layout.Carets.Length == isolated.Length + 1 && isolatedText.Text == isolated &&
                    layout.Runs.ToArray().SelectMany(run => run.Glyphs.ToArray()).All(glyph => glyph.SourcePosition < isolated.Length),
                    $"Paired brackets keep their RTL isolate direction across U+2028 and an automatic wrap (base RTL={rtl})");
                if (!rtl)
                    fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-isolate-brackets.png"), isolatePixels);
            }

            const string edited = "Latin مرحبا + 123 : inter\u00adnational مرحبا END";
            using var hyphenated = (UiInlineText)Material.TextWithLayout(edited,
                new() { BreakStrategy = UiParagraphBreakStrategy.HighQuality }, mixedStyle);
            using var justifiedMixed = (UiInlineText)Material.TextWithLayout(edited,
                new(Alignment: UiParagraphAlignment.Justify) { BreakStrategy = UiParagraphBreakStrategy.HighQuality }, mixedStyle);
            var hyphenRows = 0;
            var spacedRows = 0;
            var correctOrder = true;
            foreach (var width in new[] { 74f, 83f, 97f, 115f })
            {
                Capture(hyphenated, width);
                var expandedPixels = Capture(justifiedMixed, width);
                var before = hyphenated.VisualLines.NativeParagraph!;
                var after = justifiedMixed.VisualLines.NativeParagraph!;
                var positionsMatch = before.Lines.ToArray().Select(row => row.Start)
                    .SequenceEqual(after.Lines.ToArray().Select(row => row.Start));
                correctOrder &= positionsMatch && before.Carets.Length == edited.Length + 1 && after.Carets.Length == edited.Length + 1;
                if (!positionsMatch)
                    continue;
                for (var row = 0; row < after.Lines.Length; row++)
                {
                    var line = after.Lines.Span[row];
                    if (line.HasDiscretionaryHyphen)
                        hyphenRows++;
                    correctOrder &= before.Lines.Span[row].HasDiscretionaryHyphen == line.HasDiscretionaryHyphen &&
                        VisualOrder(before.Lines.Span[row], edited).SequenceEqual(VisualOrder(line, edited));
                    if (row + 1 < after.Lines.Length && line.WidthWithoutTrailingWhitespace > before.Lines.Span[row].WidthWithoutTrailingWhitespace + .1f)
                    {
                        spacedRows++;
                        correctOrder &= MathF.Abs(line.WidthWithoutTrailingWhitespace - width) < .1f;
                    }
                }
                if (spacedRows > 0 && hyphenRows > 0)
                    fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-justified-bidi-hyphen.png"), expandedPixels);
            }
            check(correctOrder && hyphenRows > 0 && spacedRows > 0 && justifiedMixed.Text == edited,
                $"Justification retains the same bidi and source mapping for {hyphenRows} hyphenated and {spacedRows} stretched lines");

            static IEnumerable<(int Position, bool RightToLeft)> VisualOrder(PlatformTextParagraphLine line, string source = mixed)
                => Enumerable.Range(0, line.Length)
                    .Where(offset => !char.IsWhiteSpace(source[line.Start + offset]))
                    .Select(offset => (Offset: offset, Edge: line.Geometry.SelectionEdge(offset, trailing: false)))
                    .Where(item => item.Edge.HasValue)
                    .OrderBy(item => item.Edge!.Value.X)
                    .Select(item => (line.Start + item.Offset, item.Edge!.Value.RightToLeft));

            static float CaretX(UiVisualTextLines lines, int source, int row)
            {
                var nativeRow = lines.NativeParagraph!.Lines.Span[row];
                return nativeRow.Geometry.CaretX(source - nativeRow.Start);
            }

            static bool MatchLineCarets(UiVisualTextLines left, UiVisualTextLines right)
            {
                for (var row = 0; row < left.Count; row++)
                {
                    for (var position = left[row].Start; position < left[row].End; position++)
                        if (MathF.Abs(CaretX(left, position, row) - CaretX(right, position, row)) > .01f)
                            return false;
                }
                return true;
            }
        }

        void CheckHyphenEdits()
        {
            var catalan = MaterialHyphenationEdits.Resolve(true, "ca-ES");
            var polish = MaterialHyphenationEdits.Resolve(true, "pl-PL");
            var slovenian = MaterialHyphenationEdits.Resolve(true, "sl-SI");
            var authored = MaterialHyphenationEdits.Resolve(false, "ar");
            check(catalan("ll·l·l").Select(item => (item.Position, item.Edit))
                    .SequenceEqual([(3, UiHyphenationEdit.ReplaceEnd)]) && catalan("l·l").Length == 0,
                "Catalan replaces a middle dot only when the prefix and suffix can both fit the spelling rule");
            check(polish("x-y").Single().Edit == UiHyphenationEdit.InsertStart &&
                slovenian("x‐y").Single().Edit == UiHyphenationEdit.InsertStart &&
                polish("α-α").Length == 0 && polish("x–y").Length == 0,
                "Polish and Slovenian repeat authored hyphens only before Latin letters");
            check(authored("ب\u00adب").Single().Edit == UiHyphenationEdit.JoinAcross &&
                authored("ا\u00adب").Single().Edit == UiHyphenationEdit.ReplaceEnd &&
                authored("ب\u0659\u00ad\u0659ب").Single().Edit == UiHyphenationEdit.JoinAcross,
                "Arabic preserves joining across soft hyphens only when the adjacent letters can join");
            check(authored("Ա\u00adԱ").Single().Marker == '\u058a' &&
                authored("ᐊ\u00adᐊ").Single().Marker == '\u1400' &&
                authored("ക\u00adക").Single().Marker == '\0',
                "Armenian and Canadian syllabics use their own hyphens and Malayalam draws no marker");
            var hindiSample = cases.Single(group => group.Key == "hi").First()[1];
            var hindi = MaterialHyphenation.Resolve("hi")(hindiSample);
            check(hindi.Length > 0 && MaterialHyphenation.Resolve("ne-NP")(hindiSample).SequenceEqual(hindi),
                "An unregistered locale uses Android's pattern alias for its likely script");

            var font = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
            var localStyle = new UiTextDefaults(FontSize: 20, LineHeight: 28, Color: color) { LetterSpacing = 0 };
            fixture.Context.SetTypographyFonts(new(font, font, font));
            fixture.Context.SetDirectTextPrimaryFontPath(font);
            var backend = (IPlatformTextGlyphCoverageBackend)Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance;
            var preferred = backend.ContainsGlyph(font, null, 20, new('\u2010')) ? '\u2010' : '-';
            using var word = (UiInlineText)Material.TextWithLayout("col·laboració", new()
            {
                Hyphens = Material3Hyphens.Auto,
                HyphenationLocale = "ca"
            }, localStyle);
            Capture(word, 39);
            var rows = word.VisualLines;
            check(rows[0].End == 4 && rows.NativeParagraph!.Lines.Span[0].HasDiscretionaryHyphen &&
                rows.SelectionFragments(3, 4, 0).Any(fragment => fragment.Width > 0) && word.Text[3] == '·',
                $"Catalan paints a hyphen in the middle dot's original range ({string.Join(",", LineEnds(rows))})");

            using var repeated = (UiInlineText)Material.TextWithLayout("x-y", new()
            {
                Hyphens = Material3Hyphens.Auto,
                HyphenationLocale = "pl"
            }, localStyle);
            Capture(repeated, 22);
            var repeatLines = repeated.VisualLines;
            check(repeatLines.Count == 2 && repeatLines[0].End == 2 && repeatLines[1].Start == 2 &&
                repeatLines.NativeParagraph!.Lines.Span[1].HasDiscretionaryHyphen &&
                repeatLines.SelectionFragments(2, 3, 1).Sum(fragment => fragment.Width) < repeatLines[1].Width,
                $"A repeated Polish hyphen takes space but adds no selectable source ({string.Join(",", LineEnds(repeatLines))})");

            const string arabic = "سس\u00adسس";
            var options = new Material3TextLayoutOptions(RightToLeft: true);
            using var first = (UiInlineText)Material.TextWithLayout("سس\u200d" + preferred, options with { SoftWrap = false }, localStyle);
            using var next = (UiInlineText)Material.TextWithLayout("\u200dسس", options with { SoftWrap = false }, localStyle);
            Capture(first, 180);
            Capture(next, 180);
            var width = MathF.Ceiling(MathF.Max(first.VisualLines.Width, next.VisualLines.Width)) + 1;
            using var shaped = (UiInlineText)Material.TextWithLayout(arabic, options, localStyle);
            var image = Capture(shaped, width);
            var lines = shaped.VisualLines;
            check(lines.Count == 2 && lines[0].End == 3 && lines[1].Start == 3 && lines[1].End == arabic.Length &&
                Glyphs(lines).SequenceEqual(Glyphs(first.VisualLines).Concat(Glyphs(next.VisualLines))) &&
                lines.SelectionFragments(2, 3, 0).Any(fragment => fragment.Width > 0),
                $"Arabic line shaping joins both edges without changing source positions ({string.Join(",", LineEnds(lines))})");
            fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-arabic-join.png"), image);

            static IEnumerable<uint> Glyphs(UiVisualTextLines visual)
                => visual.NativeParagraph!.Runs.ToArray()
                    .SelectMany(run => run.Glyphs.ToArray().Where(glyph => glyph.Advance > 0).Select(glyph => glyph.Index));
        }

        void CheckLocaleLineBreaks()
        {
            var ja = new Material3LineBreakOptions(Locale: "ja");
            var normal = ja with { Preset = Material3LineBreakPreset.Simple };
            var strict = ja with { Strictness = Material3LineBreakStrictness.Strict };
            var heading = ja with { Preset = Material3LineBreakPreset.Heading };
            var ko = normal with { Locale = "ko" };
            var koPhrase = ko with { WordBreak = Material3LineBreakWordStyle.Phrase };
            var headingOptions = MaterialLineBreaks.Resolve(heading, UiParagraphBreakStrategy.Simple);
            check(headingOptions.Strategy == UiParagraphBreakStrategy.Balanced &&
                MaterialLineBreaks.Resolve(ja with { Preset = Material3LineBreakPreset.Paragraph },
                    UiParagraphBreakStrategy.Simple).Strategy == UiParagraphBreakStrategy.HighQuality,
                "Heading and paragraph presets select Android's corresponding wrapping strategies");
            check(Breaks("東京都々へぁ進む", normal, [1, 2, 4, 5, 6, 7, 8]) &&
                Breaks("東京都々へぁ進む", strict, [1, 2, 4, 6, 7, 8]) &&
                Breaks("東京都々へぁ進む", ja with { Strictness = Material3LineBreakStrictness.Loose }, [1, 2, 3, 4, 5, 6, 7, 8]),
                "Japanese line-break strictness controls whether a line can start with small kana and iteration marks");
            check(Breaks("あなたに寄り添う最先端のテクノロジー。", heading with { Strictness = Material3LineBreakStrictness.Strict },
                    [4, 8, 12, 19]) &&
                Breaks("대한민국의 역사와 문화", koPhrase, [6, 10, 12]) &&
                Breaks("한국어漢字문장입니다.", koPhrase, [5, 11]) &&
                Breaks("这是一个测试", strict with { Locale = "zh-Hans" }, [1, 2, 3, 4, 5, 6]),
                "Locale-specific candidates match the reference for Japanese and Korean phrases and Chinese characters");

            var font = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "NotoSansCJK", "NotoSansCJKsc-Regular.otf");
            fixture.Context.SetTypographyFonts(new(font, font, font));
            fixture.Context.SetDirectTextPrimaryFontPath(font);
            var cjkStyle = new UiTextDefaults(FontSize: 16, LineHeight: 24, Color: color) { LetterSpacing = 0 };
            using var japaneseNormal = (UiInlineText)Material.TextWithLayout("東京都々へぁ進む", new() { LineBreak = normal }, cjkStyle);
            using var japaneseStrict = (UiInlineText)Material.TextWithLayout(japaneseNormal.Text, new() { LineBreak = strict }, cjkStyle);
            Capture(japaneseNormal, 86);
            var japaneseImage = Capture(japaneseStrict, 86);
            check(japaneseNormal.VisualLines[0].End == 5 && japaneseStrict.VisualLines[0].End == 4 &&
                japaneseStrict.VisualLines[^1].End == japaneseStrict.Text.Length,
                "Native Japanese painting keeps small kana with the preceding text under strict wrapping");
            fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-japanese-strict.png"), japaneseImage);

            var japanese = japaneseNormal.Text;
            using var rangedStrict = (UiInlineText)Material.TextWithLayout(japanese + japanese, new Material3TextLayoutOptions
            {
                LineBreak = normal,
                ParagraphRanges = [new(0, japanese.Length, new() { LineBreak = strict })]
            }, cjkStyle);
            Capture(rangedStrict, 86);
            var strictRows = rangedStrict.VisualLines;
            var rangedEnds = LineEnds(strictRows);
            var expectedEnds = LineEnds(japaneseStrict.VisualLines).Concat(LineEnds(japaneseNormal.VisualLines).Select(end => end + japanese.Length));
            check(rangedEnds.SequenceEqual(expectedEnds),
                $"A range applies Japanese strict wrapping without changing the base behavior of the next paragraph ({string.Join(",", rangedEnds)})");

            using var koreanNormal = (UiInlineText)Material.TextWithLayout("대한민국의 역사와 문화", new() { LineBreak = ko }, cjkStyle);
            using var koreanPhrase = (UiInlineText)Material.TextWithLayout(koreanNormal.Text, new() { LineBreak = koPhrase }, cjkStyle);
            Capture(koreanNormal, 109);
            var koreanImage = Capture(koreanPhrase, 109);
            var koreanNormalEnds = LineEnds(koreanNormal.VisualLines);
            var koreanPhraseEnds = LineEnds(koreanPhrase.VisualLines);
            check(koreanNormalEnds[0] > 6 && koreanPhraseEnds[0] == 6 && koreanPhraseEnds[^1] == koreanPhrase.Text.Length,
                $"Native Korean painting wraps on the locale's phrase boundaries without changing the source " +
                $"(normal {string.Join(",", koreanNormalEnds)}, phrase {string.Join(",", koreanPhraseEnds)})");
            fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-korean-phrase.png"), koreanImage);

            using var forced = (UiInlineText)Material.TextWithLayout("대한민국 역사와문화역사와문화", new() { LineBreak = koPhrase }, cjkStyle);
            Capture(forced, 74);
            check(forced.VisualLines[0].End == 5 && forced.VisualLines[^1].End == forced.Text.Length &&
                Enumerable.Range(1, forced.VisualLines.Count - 1).All(index => forced.VisualLines[index - 1].End == forced.VisualLines[index].Start),
                "An overlong phrase uses emergency grapheme wrapping after preserving the previous legal break " +
                $"({string.Join(",", LineEnds(forced.VisualLines))})");

            const string mixed = "東京都々へぁ進む mmm\u00admmmmm";
            var marker = mixed.IndexOf('\u00ad');
            var clicks = 0;
            var authored = (UiInlineText)Material.TextWithLayout(mixed,
                links: [new(marker, marker + 1, "soft", () => clicks++)], layout: new() { LineBreak = strict });
            using var authoredView = Material.ProvideTextStyle(authored, cjkStyle);
            var authoredImage = Capture(authoredView, 86);
            var rows = authored.VisualLines;
            var ends = LineEnds(rows);
            var markedRow = Array.IndexOf(ends, marker + 1);
            var markerLink = tree.CaptureSnapshot().Elements.Select(element => element.Node)
                .FirstOrDefault(node => node.Role == UiAccessibilityRole.Link && node.Name == "\u00ad");
            check(rows[0].End == 4 && markedRow >= 0 && rows.NativeParagraph!.Lines.Span[markedRow].HasDiscretionaryHyphen &&
                rows.SelectionFragments(marker, marker + 1, markedRow).Any(fragment => fragment.Width > 0) &&
                authored.Text == mixed && rows[^1].End == mixed.Length && markerLink.ClickablePoint is not null,
                $"Strict Japanese breaks and the authored hyphen share one paragraph while retaining its source ({string.Join(",", ends)})");
            if (markerLink.ClickablePoint is { } markerPoint)
            {
                var pointer = Idle with { MousePosition = markerPoint };
                Capture(authoredView, 86, input: pointer with { LeftMousePressed = true, LeftMouseDown = true });
                Capture(authoredView, 86, input: pointer with { LeftMouseReleased = true });
            }
            check(clicks == 1, "The visible authored hyphen belongs to the original link range");
            using var unbroken = (UiInlineText)Material.TextWithLayout("mmm\u00admmmmm", new() { LineBreak = strict }, cjkStyle);
            using var plain = Material.TextWithLayout("mmmmmmmm", new() { LineBreak = strict }, cjkStyle);
            var unbrokenImage = Capture(unbroken, 190);
            check(unbroken.VisualLines.Count == 1 && !unbroken.VisualLines.NativeParagraph!.Lines.Span[0].HasDiscretionaryHyphen &&
                unbrokenImage.AsSpan().SequenceEqual(Capture(plain, 190)),
                "An authored hyphen does not paint when its word fits without using it");
            fixture.WriteCapturePng(Path.Combine(output, "material-paragraph-authored-hyphen-with-locale.png"), authoredImage);

            static bool Breaks(string text, Material3LineBreakOptions options, int[] expected) =>
                MaterialLineBreaks.Resolve(options, UiParagraphBreakStrategy.Simple).FindBreaks!(text).SequenceEqual(expected);
        }

        static int[] LineEnds(UiVisualTextLines lines) =>
            Enumerable.Range(0, lines.Count).Select(index => lines[index].End).ToArray();
        static bool Covers(UiVisualTextLines lines) =>
            lines[0].Start == 0 && lines[^1].End == optimizeText.Length &&
            Enumerable.Range(1, lines.Count - 1).All(index => lines[index - 1].End == lines[index].Start);
        static float Quality(UiVisualTextLines lines, float width) =>
            Enumerable.Range(0, lines.Count - 1).Sum(index => MathF.Pow(width - lines[index].Width, 2));
        static float Spread(UiVisualTextLines lines)
        {
            var widths = Enumerable.Range(0, lines.Count).Select(index => lines[index].Width).ToArray();
            return widths.Max() - widths.Min();
        }

        static Material3TextLayoutOptions HeightLayout(UiLineHeightAlignment alignment, UiLineHeightTrim trim = UiLineHeightTrim.None,
            UiLineHeightMode mode = UiLineHeightMode.Fixed, float? ratio = null) => new()
        {
            LineHeightStyle = new(alignment, trim, mode, ratio)
        };

        void Click(UiWidget widget, float x)
        {
            var at = Idle with { MousePosition = new(x, 14) };
            Capture(widget, 120, input: at with { LeftMouseDown = true, LeftMousePressed = true });
            Capture(widget, 120, input: at with { LeftMouseReleased = true });
        }

        byte[] Capture(UiWidget child, float width, float? height = null, UiInputState? input = null, UiRect? parentClip = null)
        {
            // Render unowned for repeated cases with differing constraints.
            return fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), new(255, 255, 255), ui.WhiteTextureId);
                var constraint = new UiBoxConstraints(width, width, 0, height ?? Height - 16);
                var desired = new UiControlContext(ui).MeasureConstrained(child, constraint);
                var origin = ui.AllocateLayoutBox(desired);
                var box = new UiRect(origin.X, origin.Y, desired.X, desired.Y);
                ui.RenderLayoutChild(child, box, parentClip ?? box);
                ui.FinishLayoutBox(origin, desired);
            }, input);
        }
    }

    private static bool HasGreenShadow(byte[] pixels)
    {
        for (var index = 0; index < pixels.Length; index += 4)
            if (pixels[index + 1] > 100 && pixels[index + 1] > pixels[index] + 35 && pixels[index + 1] > pixels[index + 2] + 35)
                return true;
        return false;
    }

    private static void CheckAddressLineBreaks(Action<bool, string> check)
    {
        const string url = "See https://a.b/c?d=9 next";
        var rules = PlatformParagraphAddressBreaks.Adjust(url, [4, 12, 16, 22, 26]);
        check(rules is { } breaks && breaks.Positions.SequenceEqual([4, 10, 12, 13, 15, 17, 19, 20, 22, 26]) &&
            breaks.InsideAddress.SequenceEqual([10, 12, 13, 15, 17, 19, 20]) &&
            PlatformParagraphAddressBreaks.Adjust("See a:b/c next", [4, 8, 14]) is null,
            "Address wrapping keeps URL punctuation rules and leaves ordinary text boundaries native");

        var offsets = Enumerable.Range(0, 25).ToArray();
        var lines = PlatformParagraphBreakPlan.RefitEmergencyLines(offsets, [4, 10, 12, 19, 24], 14,
            static (start, end) => end - start, [10, 12, 19]);
        check(lines.Select(line => line.End).SequenceEqual([4, 18, 24]),
            "Greedy wrapping takes the earlier word boundary and drops unused URL cuts before continuing");

        const string email = "aa@bbbbbbbbbb.xyz tail";
        const float advance = 50;
        var indices = Enumerable.Range(0, email.Length);
        var width = email.Length * advance;
        var carets = Enumerable.Range(0, email.Length + 1).Select(index => index * advance).ToArray();
        var geometry = new PlatformTextLineGeometry(width, carets,
            indices.Select(index => new PlatformTextCharacterGeometry(index, 1, carets[index], advance, 0)).ToArray());
        var natural = new PlatformTextParagraphLayout([], [new(0, email.Length, 0, 0, 60, 45, geometry)],
            carets.Select(x => new PlatformTextParagraphCaret(x, 0)).ToArray(), width, 60);
        var emailBreaks = PlatformParagraphAddressBreaks.Adjust(email, [18, email.Length])!.Value;
        var optimized = PlatformParagraphBreakPlan.Create(email, natural, 400, 400, default,
            UiParagraphBreakStrategy.HighQuality, [], static (_, _) => 0, emailBreaks.Positions,
            addressBreaks: emailBreaks.InsideAddress, fontSize: advance);
        check(optimized is { Length: 4 } && optimized[0].End is 6 or 7 &&
            optimized[1].End == 13 && optimized[2].End == 18 && optimized[3].End == email.Length,
            "Paragraph wrapping chooses a balanced grapheme break inside an overlong address fragment");
    }

    private static (int X, int Y) InkBounds(byte[] pixels, UiColor color)
    {
        var maxX = -1;
        var maxY = -1;
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
                if (BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * Width + x) * 4, 4)) == color.Rgba)
                {
                    maxX = Math.Max(maxX, x);
                    maxY = y;
                }
        return (maxX, maxY);
    }

    private static int LeftInk(byte[] pixels, UiColor color, int top = 0, int bottom = Height)
    {
        var left = Width;
        for (var y = top; y < bottom; y++)
            for (var x = 0; x < left; x++)
                if (BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * Width + x) * 4, 4)) == color.Rgba)
                    left = x;
        return left;
    }
}
