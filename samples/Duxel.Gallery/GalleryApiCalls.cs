using System.Runtime.CompilerServices;
using Duxel.Core;
using Duxel.LiquidGlass;
using Duxel.Material3;

namespace Duxel.Gallery;

// Short, compiler-checked examples for pages whose first sample contains a larger composition.
internal static class GalleryApiCalls
{
    internal static string? For(string key) => key switch
    {
        "Glass.TabList" => Call(() =>
        {
            var week = GalleryText.Get("Week");
            var period = new UiState<string?>(week);
            return Glass.TabList(GalleryText.Get("Range"), [GalleryText.Get("Day"), week, GalleryText.Get("Month")], period.Binding);
        }),
        "Glass.Provider" => Call(() =>
        {
            return Glass.Provider(Glass.Group(Glass.Text(GalleryText.Get("Appearance settings"))), GlassTheme.System);
        }),
        "Glass.DynamicProvider" => Call(() =>
        {
            var theme = new UiState<GlassTheme>(GlassTheme.System);
            var reduce = theme.Binding.Map(t => t.ReduceTransparency, (t, value) => t with { ReduceTransparency = value });
            return Glass.DynamicProvider(Glass.Group(Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
                Glass.Button(GalleryText.Get("Light mode"), () => theme.Value = theme.Value with { Scheme = GlassScheme.Light }),
                Glass.Button(GalleryText.Get("Dark mode"), () => theme.Value = theme.Value with { Scheme = GlassScheme.Dark }),
                Glass.Button(GalleryText.Get("Automatic mode"), () => theme.Value = theme.Value with { Scheme = GlassScheme.System }),
                Glass.Switch(GalleryText.Get("Reduce transparency"), reduce))), theme.Binding);
        }),
        "UiCodeSignature" or "UiCodeSignatureHelp" => Call(() =>
        {
            var source = new UiState<string>("Greet(");
            return Dux.CodeEditor("C#", source.Binding, new(Height: 160)
            {
                SignatureHelp = request =>
                {
                    if (request.GetCSharpCall() is not { Name: "Greet", ArgumentIndex: 0 } call) return null;
                    const string parameter = "string name";
                    var signature = new UiCodeSignature("Greet(" + parameter + ")", "Greet(".Length,
                        parameter.Length, GalleryText.Get("Name of the person to greet."));
                    return new UiCodeSignatureHelp(call.Start, [signature]);
                }
            });
        }),
        "Dux.CodeEditor" or "UiCodeParameter" or "UiCSharpCall" or "UiCodeCompletionRequest" or
            "UiCodeCompletion" or "UiCodeCompletionList" => Call(() =>
        {
            var source = new UiState<string>("Fluent.");
            string[] methods = [nameof(Fluent.Button), nameof(Fluent.Checkbox), nameof(Fluent.Slider)];
            UiCodeParameter[][] buttons =
            [
                [new("label", "string label"), new("activated", "Action? activated = null"),
                    new("identity", "UiWidgetIdentity identity = UiWidgetIdentity.Instance")]
            ];
            return Dux.CodeEditor("C#", source.Binding, new(Height: 200)
            {
                SignatureHelp = request => request.GetCSharpCall() is { Name: "Fluent.Button" } call
                    ? call.Describe(buttons) : null,
                Completions = request =>
                {
                    if (request.GetCSharpCall() is { Name: "Fluent.Button" } call)
                        return call.CompleteNames(request, buttons);
                    int start = request.Caret;
                    while (start > 0 && char.IsLetterOrDigit(request.Text[start - 1])) start--;
                    if (!request.Text[..start].EndsWith("Fluent.", System.StringComparison.Ordinal)) return null;
                    var prefix = request.Text[start..request.Caret];
                    var items = new System.Collections.Generic.List<UiCodeCompletion>();
                    foreach (var method in methods)
                        if (method.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                            items.Add(new(method, method, "Fluent"));
                    return items.Count == 0 ? null : new(start, prefix.Length, items);
                }
            });
        }),
        "Fluent.Button" => Call(() =>
        {
            var count = new UiState<int>(0);
            return Dux.Row(new(Spacing: 12),
                Fluent.Button(GalleryText.Get("Add"), () => count.Value++),
                Fluent.Body1(() => count.Value.ToString()));
        }),
        "Fluent.Input" => Call(() =>
        {
            var name = new UiState<string>("");
            return Dux.Column(new(Spacing: 8),
                Fluent.Input(GalleryText.Get("Name"), name.Binding, maxLength: 80, width: 280),
                Fluent.Body1(() => name.Value));
        }),
        "Fluent.DataGrid" => Call(() =>
        {
            string[] rows = [GalleryText.Get("Name"), GalleryText.Get("Status")];
            return Fluent.DataGrid(rows, row => row, [
                new(GalleryText.Get("Field"), row => row, 1, StringComparer.CurrentCulture.Compare)
            ]);
        }),
        "Fluent.SearchBox" => Call(() =>
        {
            var query = new UiState<string>("");
            var submitted = new UiState<string>("");
            var search = Fluent.SearchBox(GalleryText.Get("Search"), query.Binding);
            search.Submitted = text => submitted.Value = text;
            return Dux.Column(new(Spacing: 8), search, Fluent.Body1(() => submitted.Value));
        }),
        "Fluent.Slider" => Call(() =>
        {
            var volume = new UiState<float>(30);
            return Fluent.Slider(GalleryText.Get("Volume"), volume.Binding, minimum: 0, maximum: 100, step: 5);
        }),
        "Fluent.TeachingPopover" => Call(() =>
        {
            var finished = new UiState<bool>(false);
            return Fluent.TeachingPopover(GalleryText.Get("Start"),
                new UiTeachingStep[] { new(GalleryText.Get("Search"), GalleryText.Get("Find a parameter or property")) },
                completed: () => finished.Value = true);
        }),
        "Fluent.Popover" => Call(() =>
        {
            return Fluent.Popover(GalleryText.Get("Help"), Fluent.Body1(GalleryText.Get("Search")),
                new(WithArrow: true) { Viewport = UiPopoverViewport.Auto });
        }),
        "Material.Button" => Call(() =>
        {
            var count = new UiState<int>(0);
            return Dux.Column(new(Spacing: 8),
                Material.Button(GalleryText.Get("Add"), () => count.Value++),
                Material.Text(() => count.Value.ToString()));
        }),
        "Material.TextField" => Call(() =>
        {
            var name = new UiState<string>("");
            return Material.TextField(GalleryText.Get("Name"), name.Binding, maxLength: 80, width: 280);
        }),
        "Material.Switch" => Call(() =>
        {
            var enabled = new UiState<bool>(true);
            return Material.Switch(GalleryText.Get("Notifications"), enabled.Binding);
        }),

        "UiCamera2D" or "UiCamera2D.WithZoomAt" or "UiCamera2D.PanByScreenDelta" or "UiCamera2D.ScreenToWorld" =>
            Draw((UiImmediateContext ui, UiRect viewport, UiVector2 center, UiVector2 drag, float zoom) =>
        {
            var pointer = ui.GetMousePos();
            var camera = new UiCamera2D(viewport, center).PanByScreenDelta(drag).WithZoomAt(pointer, zoom);
            var world = camera.ScreenToWorld(pointer);
            var snap = new UiVector2(System.MathF.Round(world.X / 32) * 32, System.MathF.Round(world.Y / 32) * 32);
            ui.GetWindowDrawList().AddCircleFilled(camera.WorldToScreen(snap), 6, new(54, 203, 188), ui.WhiteTextureId);
        }),
        "UiParallaxCamera" => Draw((UiImmediateContext ui, UiRect viewport, float scroll) =>
        {
            var camera = new UiParallaxCamera(viewport, new(scroll, 0));
            Plane("sky", .15f, .9f, new(98, 145, 208));
            Plane("shore", .8f, .2f, new(38, 185, 164));

            void Plane(string key, float factor, float depth, UiColor tint)
            {
                var options = new UiLayerOptions(false, 1, default) { Scene3D = camera.Layer(factor, depth) };
                if (ui.BeginLayer(key, options))
                    ui.GetWindowDrawList().AddCircleFilled(new(90, 70), 32, tint, ui.WhiteTextureId);
                ui.EndLayer();
            }
        }),
        "UiDrawListBuilder.AddSpriteInstances" => Draw((UiImmediateContext ui) =>
        {
            var draw = ui.GetWindowDrawList();
            draw.AddSpriteInstances(ui.WhiteTextureId, [
                new(new(12, 16), new(58, 18), default, new(1, 1), new(254, 195, 92)),
                new(new(26, 20), new(50, 22), default, new(1, 1), new(90, 213, 196, 210))
            ]);
        }),
        "UiDrawListBuilder.AddSprites" or "UiDrawListBuilder.AddImage" => Draw((UiImmediateContext ui, bool batch) =>
        {
            var draw = ui.GetWindowDrawList();
            var texture = ui.WhiteTextureId;
            System.ReadOnlySpan<UiSprite> cells = [
                new(new(18, 16), new(38, 36), default, new(1, 1), new(254, 195, 92)),
                new(new(32, 22), new(52, 42), default, new(1, 1), new(90, 213, 196, 210))
            ];
            if (batch)
                draw.AddSprites(texture, cells);
            else
                foreach (var cell in cells)
                    draw.AddImage(texture, cell.Min, cell.Max, cell.UvMin, cell.UvMax, cell.Tint);
        }),
        "UiImmediateContext.BeginLayer" or "UiImmediateContext.EndLayer" or "UiImmediateContext.TryReplayLayer" =>
            Draw((UiImmediateContext ui, UiVector2 origin, long revision, UiColor tint) =>
        {
            const string key = "meter/dial";
            var options = new UiLayerOptions(false, 1, origin) { ContentVersion = revision };
            if (ui.TryReplayLayer(key, options)) return;
            if (ui.BeginLayer(key, options))
                ui.GetWindowDrawList().AddCircleFilled(new(32, 32), 30, tint, ui.WhiteTextureId);
            ui.EndLayer();
        }),
        "UiImmediateContext.CaptureLeftPointer" or "UiDrawListBuilder.AddBezierCubic" or "UiDrawListBuilder.AddPolyline" =>
            Draw((UiImmediateContext ui, UiRect area, UiState<UiVector2> handle) =>
        {
            var drag = ui.CaptureLeftPointer("curve", area);
            if (drag.Pressed || drag.Held) handle.Value = ui.GetMousePos();
            var draw = ui.GetWindowDrawList();
            var start = new UiVector2(area.X, area.Y + area.Height);
            var end = new UiVector2(area.X + area.Width, area.Y);
            var bend = new UiVector2(end.X, start.Y);
            draw.AddPolyline([start, handle.Value, bend, end], false, new(121, 148, 180));
            draw.AddBezierCubic(start, handle.Value, bend, end, new(255, 190, 74), 2, 32);
        }),
        "UiDynamicResolution.Update" => Draw((UiImmediateContext ui, UiDynamicResolution controller,
            UiMeshView view, UiMeshGeometry mesh, UiMeshInstanceBuffer instances) =>
        {
            ui.RequestGpuTiming();
            var scale = controller.Update(ui.GetRendererFrameMetrics());
            var effects = view.PostEffects with { RenderScale = scale };
            ui.SubmitMeshBuffer(mesh, view with { PostEffects = effects }, instances);
        }),
        "UiImmediateContext.SetTargetFrameRate" => Draw((UiImmediateContext ui, bool playing) =>
        {
            ui.SetTargetFrameRate(playing ? 60 : 30);
        }),
        "UiTextureFeatures.PreferredColorFormat" or "UiBlockTexture.ReadKtx2" or "UiBlockTexture.CreateTextureUpdate" =>
            Draw((UiImmediateContext ui, Func<UiTextureFormat, Stream> open, UiState<UiTextureId> image) =>
        {
            if (!ui.IsPresentationPass || image.Value != default) return;
            var format = ui.TextureFeatures.PreferredColorFormat(opaque: true);
            if (!format.IsBlockCompressed()) return;
            using var file = open(format);
            var level = UiBlockTexture.ReadKtx2(file, ui.TextureFeatures, 96, 64, out _);
            image.Value = ui.AllocateOwnedTextureId();
            ui.QueueTextureUpdate(level.CreateTextureUpdate(image.Value));
        }),
        "UiTsncTextureSet.Read" or "UiTsncTextureSet.Prepare" => Draw((UiImmediateContext ui, byte[] bundle, UiState<UiMeshMaterial?> binding) =>
        {
            if (ui.IsPresentationPass && binding.Value is null)
            {
                var source = UiTsncTextureSet.Read(bundle);
                var prepared = source.Prepare(ui.TextureFeatures, UiTsncMode.Inline);
                binding.Value = prepared.Upload(ui);
            }
        }),
        "UiTsncTextureSet.TranscodePairsAtLoad" => Draw((UiImmediateContext ui, UiTsncTextureSet source, UiState<UiMeshMaterial?> binding) =>
        {
            if (!ui.IsPresentationPass || binding.Value != null) return;
            binding.Value = source.SupportsInline(ui.TextureFeatures)
                ? UiMeshMaterial.UploadBlocks(ui, source.TranscodePairsAtLoad())
                : UiMeshMaterial.UploadDecoded(ui, source.DecodeAtLoad(!ui.TextureFeatures.MaterialMaps));
        }),
        "UiTsncTextureSet.TranscodeAtLoad" or "UiTsncTextureSet.DecodeAtLoad" or "UiMeshMaterial.UploadBlocks" or
            "UiMeshMaterial.UploadDecoded" or "UiBlockTexture.ReadDds" =>
            Draw((UiImmediateContext ui, UiTsncTextureSet source, byte[]? colorDds, UiState<UiMeshMaterial?> binding) =>
        {
            if (!ui.IsPresentationPass || binding.Value != null) return;
            var features = ui.TextureFeatures;
            if (features.MaterialMaps && features.BlockCompression)
            {
                var maps = source.TranscodeAtLoad();
                if (colorDds != null) maps = maps with { BaseColor = UiBlockTexture.ReadDds(colorDds) };
                binding.Value = UiMeshMaterial.UploadBlocks(ui, maps);
            }
            else
                binding.Value = UiMeshMaterial.UploadDecoded(ui, source.DecodeAtLoad(!features.MaterialMaps));
        }),
        "UiMeshMaterial.Release" => Draw((UiImmediateContext ui, UiState<UiMeshMaterial?> binding, bool leaving) =>
        {
            if (!leaving || !ui.IsPresentationPass) return;
            binding.Value?.Release(ui);
            binding.Value = null;
        }),
        "UiImmediateContext.SubmitMaterialMesh" => Draw((UiImmediateContext ui, UiMeshGeometry mesh, UiMeshView view, UiMeshInstance[] instances, UiMeshMaterial material, UiRect area) =>
        {
            var scene = new UiLayer3D(System.Numerics.Matrix4x4.Identity) { Viewport = area, DepthScopeId = 1 };
            if (ui.BeginLayer("surface", new UiLayerOptions(false, 1, default) { Scene3D = scene }))
                ui.SubmitMaterialMesh(mesh, view, instances, material);
            ui.EndLayer();
        }),
        "UiImmediateContext.GetRendererFrameMetrics" => Draw((UiImmediateContext ui, System.Action<double> record) =>
        {
            var metrics = ui.GetRendererFrameMetrics();
            if (ui.IsPresentationPass && !metrics.PresentationReused && metrics.GpuRenderMicroseconds > 0)
                record(metrics.GpuRenderMicroseconds);
        }),
        "UiImmediateContext.GetFont" or "UiFontAtlasBuilder.MeasureCachePixels" or "UiDrawListBuilder.AddRectFilled" =>
            Draw((UiImmediateContext ui, UiRect area, UiState<UiFontAtlas?> last, UiState<float> ratio) =>
        {
            var atlas = ui.GetFont();
            if (!object.ReferenceEquals(last.Value, atlas))
            {
                var (raw, saved) = UiFontAtlasBuilder.MeasureCachePixels(atlas);
                ratio.Value = raw > 0 ? saved / (float)raw : 0;
                last.Value = atlas;
            }
            ui.GetWindowDrawList().AddRectFilled(area with { Width = area.Width * ratio.Value }, new(106, 229, 201));
        }),
        "UiImmediateContext.SubmitMeshBuffer" => Draw((UiImmediateContext ui, UiMeshGeometry mesh, UiMeshView view, UiMeshInstanceBuffer instances, UiRect area) =>
        {
            var scene = new UiLayer3D(System.Numerics.Matrix4x4.Identity) { Viewport = area, DepthScopeId = 1 };
            if (ui.BeginLayer("model", new UiLayerOptions(false, 1, default) { Scene3D = scene }))
            {
                instances.Add(new UiMeshInstance(System.Numerics.Matrix4x4.Identity, System.Numerics.Vector4.One));
                ui.SubmitMeshBuffer(mesh, view, instances);
            }
            ui.EndLayer();
        }),
        "UiImmediateContext.SubmitMesh" => Draw((UiImmediateContext ui, UiMeshGeometry mesh, UiMeshView view, UiMeshInstance[] instances, UiRect area) =>
        {
            var scene = new UiLayer3D(System.Numerics.Matrix4x4.Identity) { Viewport = area, DepthScopeId = 1 };
            if (ui.BeginLayer("model", new UiLayerOptions(false, 1, default) { Scene3D = scene }))
                ui.SubmitMesh(mesh, view, instances);
            ui.EndLayer();
        }),
        "UiLightGrid.Follow" or "UiLightGrid.Write" => Draw((UiImmediateContext ui, UiLightGrid grid, UiCell3D viewer, UiLightCell[] cells) =>
        {
            Span<UiCellBox3D> entered = stackalloc UiCellBox3D[3];
            int count = grid.Follow(level: 0, viewer, entered);
            foreach (var box in entered[..count])
            {
                // First put the light of this box into cells: X first, then Y, then Z.
                grid.Write(level: 0, box, cells.AsSpan(0, box.Size.X * box.Size.Y * box.Size.Z));
            }
        }),
        "UiLightGrid.Fill" or "UiLightGrid.Read" => Draw((UiImmediateContext ui, UiLightGrid grid, UiCellBox3D wall, UiCell3D lamp) =>
        {
            grid.Fill(level: 0, wall, default);
            UiLightCell light = grid.Read(level: 0, lamp);
            ui.Text($"Sky {light.Sky:P0}");
        }),
        "UiDrawListBuilder.AddMesh" => Draw((UiImmediateContext ui, UiMeshBatch batch, UiRect area) =>
        {
            var scene = new UiLayer3D(System.Numerics.Matrix4x4.Identity) { Viewport = area, DepthScopeId = 1 };
            if (ui.BeginLayer("model", new UiLayerOptions(false, 1, default) { Scene3D = scene }))
                ui.GetWindowDrawList().AddMesh(batch);
            ui.EndLayer();
        }),
        "UiDrawListBuilder.AddGpuParticles" => Draw((UiImmediateContext ui, UiGpuParticleSystem particles, UiRect bounds, float seconds) =>
        {
            var frame = new UiGpuParticleFrame(particles, bounds, seconds, Radius: 4, Speed: 70);
            ui.GetWindowDrawList().AddGpuParticles(frame);
        }),
        "UiImmediateContext.AnimateFloat" or "UiAnimationCurve.Evaluate" =>
            Draw((UiImmediateContext ui, UiRect track, bool expanded, float? progress) =>
        {
            const UiAnimationEasing curve = UiAnimationEasing.OutCubic;
            float t = progress.HasValue ? UiAnimationCurve.Evaluate(progress.Value, curve)
                : ui.AnimateFloat("meter", expanded ? 1 : 0, .4f, curve);
            var point = new UiVector2(track.X + t * track.Width, track.Y + track.Height / 2);
            ui.GetWindowDrawList().AddCircleFilled(point, 8, new(107, 218, 183), ui.WhiteTextureId);
        }),
        "UiImmediateContext.PushClipRect" or "UiImmediateContext.PopClipRect" => Draw((UiImmediateContext ui, UiRect clip) =>
        {
            ui.PushClipRect(clip, true);
            try
            {
                ui.GetWindowDrawList().AddCircleFilled(new(clip.X, clip.Y), 36, new(96, 186, 226), ui.WhiteTextureId);
            }
            finally { ui.PopClipRect(); }
        }),
        _ => null
    };

    private static string Draw(Delegate draw, [CallerArgumentExpression(nameof(draw))] string source = "")
    {
        var parameters = source[..source.IndexOf(" =>", StringComparison.Ordinal)];
        return "static void DrawExample" + parameters + "\n" + Body(source);
    }

    private static string Call(Func<UiWidget> build, [CallerArgumentExpression(nameof(build))] string source = "")
    {
        return GallerySample.LocalizeSource("static UiWidget BuildExample()\n" + Body(source));
    }

    private static string Body(string source) => source[source.IndexOf('{')..].Replace("\r\n", "\n", StringComparison.Ordinal)
        .Replace("\n        ", "\n", StringComparison.Ordinal);
}
