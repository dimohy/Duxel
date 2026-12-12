using Duxel.Core;
using Duxel.Material3;

internal static class Material3SearchCaptureTests
{
    private static readonly UiColor SurfaceColor = new(229, 45, 55);
    private static readonly UiColor ScrimColor = new(173, 18, 239, 72);
    private static readonly UiInputState Idle = new(new(-1, -1), false, false, false, false,
        false, false, 0, 0, [], [], default, default);

    internal static void Run(Action<bool, string> check)
    {
        foreach (var presentation in Enum.GetValues<MaterialSearchPresentation>())
        {
            CheckPolicy(presentation, Material3SearchSecurePolicy.SecureOn, excludedHost: false, supported: true, check);
            CheckPolicy(presentation, Material3SearchSecurePolicy.SecureOff, excludedHost: true, supported: true, check);
            CheckPolicy(presentation, Material3SearchSecurePolicy.SecureOn, excludedHost: false, supported: false, check);
            CheckPolicy(presentation, Material3SearchSecurePolicy.SecureOn, excludedHost: true, supported: false, check);
            CheckPolicy(presentation, Material3SearchSecurePolicy.Inherit, excludedHost: true, supported: true, check);
        }
        CheckPolicy(MaterialSearchPresentation.DockedWithGap, Material3SearchSecurePolicy.Inherit,
            excludedHost: false, supported: true, check, fit: true);
        foreach (var gapped in new[] { false, true })
        foreach (var fit in new[] { false, true })
            CheckDockedOverflow(gapped, fit, check);
    }

    private static void CheckDockedOverflow(bool gapped, bool fit, Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);
        var state = new Material3SearchBarState();
        var query = new UiState<string>("").Binding;
        var anchor = Dux.SizedBox(Material.SearchBar(state, Material.SearchInputField(state, "Overflow anchor", query)), width: 260);
        var editor = Material.SearchInputField(state, "Overflow editor", query);
        var clicks = 0;
        var results = Dux.Column(new UiFlexOptions(), Enumerable.Range(1, 7).Select(index =>
            Dux.SizedBox(Material.Button($"Overflow result {index}", () => clicks += index), height: 32)).ToArray());
        var appearance = new Material3SearchSurfaceOptions(ScrimColor: ScrimColor);
        var options = new Material3SearchPopupOptions(ClippingEnabled: fit);
        using var root = Dux.Column(new UiFlexOptions(), Dux.SizedBox(Material.Text("Spacer"), height: 204), anchor, gapped
            ? Material.ExpandedDockedSearchBarWithGap("Overflow search", editor, state, options, results, appearance)
            : Material.ExpandedDockedSearchBar("Overflow search", editor, state, options, results, appearance));
        var screen = new Screen(root);
        var client = new UiRect(0, 0, 400, 320);
        var frame = new UiFrameInfo(1f / 60, new(client.Width, client.Height), new(1, 1))
        {
            PopupWorkArea = new UiRect(-80, -40, 640, 560),
            SupportsOwnedMenuPopups = true,
            SupportsBitmapPopups = true,
            PrefersReducedMotion = true
        };
        using (Render(Idle)) { }
        state.Expand();
        var scenario = $"gap={gapped}, fit={fit}";
        using (var data = Render(Idle))
        {
            var snapshot = tree.CaptureSnapshot();
            var edited = snapshot.Elements.Single(x => x.Node.Name == "Overflow editor").Node;
            var third = snapshot.Elements.SingleOrDefault(x => x.Node.Name == "Overflow result 3").Node;
            var native = data.OwnedMenuPopups;
            if (fit)
            {
                check(native.Length == 0 && third.Bounds.Y + third.Bounds.Height <= client.Height,
                    $"Fitted docked search keeps the result inside its host ({scenario})");
                return;
            }
            var selectable = third.Name is not null && !third.Offscreen && third.Bounds.Y >= client.Height;
            check(native.Length == 1 && native[0].BitmapPresentation && native[0].InputEnabled &&
                native[0].CapturePolicy == UiOwnedPopupCapturePolicy.Inherit && native[0].Bounds.Y > 0 &&
                native[0].Bounds.Y + native[0].Bounds.Height > client.Height && edited.Focused && selectable,
                $"Unfitted docked search presents and focuses a native popup extending past its host ({scenario}, windows={native.Length}, row={third.Bounds})");
            if (!selectable)
                return;
            var position = new UiVector2(third.Bounds.X + third.Bounds.Width / 2, third.Bounds.Y + third.Bounds.Height / 2);
            using (Render(Idle with { MousePosition = position, LeftMouseDown = true, LeftMousePressed = true })) { }
            using (Render(Idle with { MousePosition = position, LeftMouseReleased = true })) { }
            check(clicks == 3, $"Clicking the result below the owner reaches its action " +
                $"({scenario}, clicks={clicks}, point={position})");
        }
        state.Collapse();
        using var closed = Render(Idle);
        check(closed.OwnedMenuPopups.Length == 0, $"Closing the search releases the overflow popup ({scenario})");

        UiDrawData Render(UiInputState input)
        {
            context.NewFrame(frame, input, client, UiTextSettings.Default);
            context.Render(screen);
            return context.GetDrawData();
        }
    }

    private static void CheckPolicy(MaterialSearchPresentation presentation, Material3SearchSecurePolicy policy,
        bool excludedHost, bool supported, Action<bool, string> check, bool fit = false)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);
        var state = new Material3SearchBarState();
        var text = new UiState<string>("Protected query");
        var editor = Material.SearchInputField(state, "Expanded editor", text.Binding);
        var results = Dux.SizedBox(Material.Button("Expanded result", static () => { }), height: 108);
        var surface = new Material3SearchSurfaceOptions(ContainerColor: SurfaceColor, ResultsContainerColor: SurfaceColor, ScrimColor: ScrimColor);
        var window = new Material3SearchWindowOptions { Surface = surface, SecurePolicy = policy };
        var popup = new Material3SearchPopupOptions(ClippingEnabled: fit) { SecurePolicy = policy };
        var search = presentation switch
        {
            MaterialSearchPresentation.FullScreen => Material.ExpandedFullScreenSearchBar("Search", editor, state, results, window),
            MaterialSearchPresentation.Contained => Material.ExpandedFullScreenContainedSearchBar("Search", editor, state, results, window),
            MaterialSearchPresentation.Docked => Material.ExpandedDockedSearchBar("Search", editor, state, popup, results, surface),
            _ => Material.ExpandedDockedSearchBarWithGap("Search", editor, state, popup, results, surface)
        };
        using var root = Dux.Column(new UiFlexOptions(),
            Material.SearchBar(state, Material.SearchInputField(state, "Collapsed editor", text.Binding)), search);
        var screen = new Screen(root);
        var frame = new UiFrameInfo(1f / 60, new(600, 400), new(1, 1))
        {
            IsWindowCaptureExcluded = excludedHost,
            SupportsOwnedPopupCapturePolicy = supported,
            SupportsBitmapPopups = supported
        };
        var needsOwnWindow = policy != Material3SearchSecurePolicy.Inherit &&
            (policy == Material3SearchSecurePolicy.SecureOn) != excludedHost;
        var caseName = $"{presentation}/{policy}, protected host={excludedHost}, independent capture={supported}";
        var paintColors = new Dictionary<UiTextureId, HashSet<UiColor>>();
        using (Render()) { }
        state.Expand();
        if (needsOwnWindow && !supported)
        {
            var blocked = false;
            try { using var data = Render(reducedMotion: true); }
            catch (NotSupportedException ex) when (ex.Message.Contains("independent capture policy", StringComparison.Ordinal)) { blocked = true; }
            check(blocked && !tree.CaptureSnapshot().Elements.Any(x => x.Node.Name == "Expanded editor"),
                $"Search rejects an unavailable independent capture policy before exposing its editor ({caseName})");
            return;
        }

        var expected = policy == Material3SearchSecurePolicy.SecureOn ? UiOwnedPopupCapturePolicy.Exclude : UiOwnedPopupCapturePolicy.Allow;
        using (var data = Render(reducedMotion: true))
        {
            if (fit)
                check(tree.CaptureSnapshot().Elements.Any(x =>
                        x.Node is { Role: UiAccessibilityRole.Dialog, Name: "Search", Bounds.Height: 200 }),
                    "A short fitted gapped popup reserves the 200-unit minimum allowed by the window");
            var owner = Colors(data.DrawLists);
            if (!needsOwnWindow)
            {
                check(data.OwnedMenuPopups.Length == 0 && owner.Contains(SurfaceColor),
                    $"Search paints in the existing capture scope when the policy matches ({caseName})");
                return;
            }
            var native = data.OwnedMenuPopups;
            var painted = native.Length == 1 && paintColors.TryGetValue(native[0].Output, out var colors) &&
                colors.Contains(SurfaceColor) && (presentation is MaterialSearchPresentation.Contained or MaterialSearchPresentation.Docked ||
                    colors.Contains(ScrimColor));
            check(painted && !owner.Contains(SurfaceColor) && !owner.Contains(ScrimColor) && native[0].CapturePolicy == expected,
                $"Search and any backdrop paint only in the requested native capture scope ({caseName})");
        }
        state.Collapse();
        using (var closing = Render())
            check(state.IsAnimating && closing.OwnedMenuPopups.Any(x => x.CapturePolicy == expected),
                $"Search keeps the independent capture policy after requesting close ({caseName})");
        using var settled = Render(reducedMotion: true);
        check(settled.OwnedMenuPopups.Length == 0 && !Colors(settled.DrawLists).Contains(SurfaceColor),
            $"A settled search removes the native surface without painting it in its owner ({caseName})");

        UiDrawData Render(bool reducedMotion = false)
        {
            context.NewFrame(frame with { PrefersReducedMotion = reducedMotion }, Idle, new(0, 0, 600, 400), UiTextSettings.Default);
            context.Render(screen);
            var data = context.GetDrawData();
            foreach (var texture in data.TextureUpdates)
                if (texture.PaintGroup is { } lease)
                    paintColors[texture.TextureId] = Colors(lease.Content.DrawLists);
            return data;
        }

        HashSet<UiColor> Colors(IEnumerable<UiDrawList> lists)
        {
            var colors = new HashSet<UiColor>();
            foreach (var list in lists)
            {
                colors.UnionWith(list.Vertices.Select(x => x.Color));
                if (list.RectFilledPrimitives is { } rectangles)
                    colors.UnionWith(rectangles.Select(x => x.Color));
                foreach (var command in list.Commands)
                    if (paintColors.TryGetValue(command.TextureId, out var nested))
                        colors.UnionWith(nested);
            }
            return colors;
        }
    }

    private sealed class Screen(UiWidget root) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            root.Render(ui);
        }
    }
}
