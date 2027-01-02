# Vulkan rendering and scenes

[한국어](rendering.ko.md) · [Gallery](gallery-navigation.md) · [Measurements](desktop-comparison.md#vulkan-rendering-benchmark)

See [compressed textures and mesh materials](texture-compression.md) for KTX 2, BC, ASTC, ETC2/EAC, TSNC and Gallery examples. To light a 3D world with lamps and rooms, use a [light grid](light-grid.md).

## Vulkan support

Duxel prefers a compatible GPU over a CPU-based Vulkan driver, then uses the highest Vulkan version supported by the chosen device and loader, up to Vulkan 1.4. It uses core dynamic rendering on 1.3 and newer. On 1.4, it can also supply the default graphics shaders directly at pipeline creation through core `maintenance5`. On 1.2, Duxel uses `VK_KHR_dynamic_rendering` when available and the Vulkan 1.2 render-pass API otherwise.

On Vulkan 1.4, set `DUXEL_VK_HOST_IMAGE_COPY=1` to upload one new texture of at least 512 KiB directly from CPU memory with `vkCopyMemoryToImage` before the first frame. The default uses staging. Direct upload requires a driver that supports host copies into the shader-read layout and reports optimal GPU access for the image format. Smaller uploads, region updates, and pixels that need alpha premultiplication use staging. This reduces the data copied through the staging buffer. In two Gallery comparisons on an RTX 5070 Ti Laptop GPU, direct upload saved 4 MiB of staging copies without improving median startup time.

A compatible device needs a graphics queue that can present, swapchain support, buffer device addresses and the renderer's descriptor indexing features. If a device is rejected, the startup error lists its missing requirements.

During scrolling, the renderer tracks the contents of each swapchain image. When the acquired image already contains the required pixels, Duxel can present it without starting a color render pass. On an RTX 5070 Ti Laptop GPU, the median CPU time spent planning a repaint during the Gallery SVG arc scroll dropped from 106.5 to 92.7 µs at 1280 × 900 with 4× MSAA.

CodeView packs syntax-highlighted text and line numbers into a shared texture, so consecutive runs can draw together in their original order. The default page is 1024 × 512 RGBA (2 MiB). Runs that do not fit use separate textures, and the renderer releases the page when its last cached run expires. In a 1280 × 900 Gallery SVG scroll on an RTX 5070 Ti Laptop GPU with 4× MSAA, the median Vulkan draw count fell from 324 to 6 per frame. The median time spent in the renderer fell from 1.321 ms to 0.834 ms across 768 scroll frames per build.

## Share startup caches across apps

Two Duxel apps running under the same user account can reuse font and Vulkan data without exchanging files themselves. For example, if one app prepares 95 Latin characters and 511 Hangul syllables, a second app that needs one more syllable can reuse all 606 glyphs and render just the extra one. This applies to the TrueType bitmap atlas. Direct text layout, application state and game saves stay separate.

Both apps need a build that supports `FontAtlasCache/v6`. Duxel 0.6 reuses compatible glyph pages and writes [compact atlases](texture-compression.md#fonts) under distinct keys. Older files remain intact.

- Duxel identifies fonts by their contents. A different installation path, file name, timestamp or display language does not prevent reuse. Keep the font size, scale, oversampling and rasterizer settings consistent. Custom rasterizers must change `IPlatformGlyphBitmapRasterizer.CacheKeyTag` when their output changes.
- An exact match also requires the same characters, font priorities, atlas dimensions, padding and kerning settings. If these differ, Duxel can still pack compatible glyphs into a new atlas. It stores only requested glyphs in pages of 256 code points.
- Duxel saves the ranges and glyphs the app configures for startup. It reads those entries when extending the atlas for keyboard or IME input and keeps the extra glyphs in memory. If your code calls `UiFontAtlasBuilder` directly, supply only character sets suitable for disk caching.
- Vulkan checks the GPU vendor, device and pipeline cache UUID before using cached driver data. Changing the GPU or driver may require a new cache.

The default folder is `%LOCALAPPDATA%\Duxel` on Windows and `$XDG_DATA_HOME/Duxel` on Linux (normally `$HOME/.local/share/Duxel`). To isolate the cache, set `DUXEL_CACHE_DIRECTORY` to an absolute directory before launching the app. Give both processes the same directory to share it. Relative overrides disable disk caching. To disable only font disk reads and writes, set `DUXEL_FONT_DISK_CACHE=0`.

To verify reuse, enable `Debug.LogStartupTimings` in `DuxelAppOptions`. Run the first app, close it, then start the second. Look for `FontAtlasCache[DiskHit]` or the `Disk` and `New` counts in `FontGlyphCache[Reuse]`, and for `PipelineCache[Hit]`. Compare `StartupTiming[FirstFramePresented]` separately to measure when the first frame appears.

## Game rendering and camera layers

[Moonlake](https://github.com/dimohy/Duxel.Game/tree/main/samples/Duxel.Moonlake) is a Windows and Linux sample that composes a night landscape from eight layers. One animated camera drives the parallax. The sky, ridges, shore, water and foreground reuse geometry until the viewport changes. Water reflections and fireflies change every frame. Run the following command from the root of the [Duxel.Game repository](https://github.com/dimohy/Duxel.Game).

```powershell
dotnet run --project samples/Duxel.Moonlake -c Release
dotnet run --project samples/Duxel.Moonlake -c Release -- --split
```

![The Moonlake panorama rendered in Duxel](images/moonlake-dusk.png)

Run the eight-gate race from above with `dotnet run --project samples/Duxel.Moonlake -c Release -- --2d`, or use `--3d` for the chase camera. Move the pointer horizontally to steer. The compass points to the next gate. A check marks a successful crossing and a cross marks a miss. Click after the last gate to restart the standalone sample.

| [Chart](images/moonlake-chart.png) | [Chase camera](images/moonlake-chase.png) |
| --- | --- |
| ![Dotted course and curved wake](images/moonlake-chart.png) | ![The sail and projected gate markers](images/moonlake-chase.png) |

The [RegattaRace](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Scenes/RegattaRace.cs) class advances one simulation at 120 ticks per second. Pass the input from `GameInputMap.Read` to `race.Play(ui, bounds, elapsedSeconds, view, input)`. Use `PlaySplit` or the sample's `--split` option to show both views of that race. Press R after finishing to replay it. [MoonlakeRegatta](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Scenes/MoonlakeRegatta.cs) draws the boat and gates. Call `race.Boat.Remove(ui)` to free the retained layers when removing the race from a long-running host.

In the Gallery, try **Watch a perfect run**, then **Start new race**. Switch between views without resetting the boat. **Replay last race** plays the last completed run at a fixed simulation rate of 120 steps per second. The demonstration and replay leave your personal best unchanged.

In Gallery, **Rendering APIs → Rendering experiments** shows what to change and how to read each comparison. Time `AddImage` and `AddSprites` on the same input, compare layer builds and reuse, see what culling changes while picking objects, inspect each easing track's position, or step a GPU particle simulation. Each experiment explains the result and links to its C# source. **Clipping, masks and projection** demonstrates masked drawing and paint groups.

The preview grows with the window. Drag the camera scene to pan and scroll down to zoom out around the pointer. Drag a disc in the layer experiment or click a track to redirect all three lights in the motion experiment.

For a pannable scene, use [`UiCamera2D`](../src/Duxel.Core/UiCamera2D.cs) from `Duxel.Core`. The [camera and picking example](../samples/Duxel.Gallery/CameraPickingPage.cs) uses the same transform for drawing, pointer input and culling.

In Gallery, open **Combined examples → Moonlake** to play or pause the scene, read the API notes and switch between the exact C# files used by the build. **Project board · Fluent 2** follows a release checklist from a sortable task table and editor to progress and recent activity. **Document library · Material 3** lets you organize a weekend trip, search and sort documents, edit notes, and prepare the whole travel pack for offline use with undo. The document library uses sample data.

Add [Duxel.Scenes](https://www.nuget.org/packages/Duxel.Scenes/0.7.5) to your app. Keep one `MoonlakeScene` per view and pass the drawing area and time. See [games and the editor](game.md) for the 3D mesh API.

```csharp
private readonly Duxel.Scenes.MoonlakeScene _lake = new();

// In the host's render callback:
_lake.Draw(ui, new UiRect(20, 40, 640, 360), (float)ui.GetTime());
```

For your own artwork, [UiParallaxCamera](../src/Duxel.Core/UiParallaxCamera.cs) is part of Core. Create it with the drawing area and a displacement in logical pixels. Pass `camera.Layer(scrollFactor, depth)` as the layer's `Scene3D`. A factor of zero anchors the background and one follows the full displacement. Set `Clip` when the host scrolls. The [scene source](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Scenes/MoonlakeScene.cs) demonstrates transparent layers drawn back to front.

For 2D sprites that share a texture, pass a span of `UiSprite` to `UiDrawListBuilder.AddSprites`. It preserves the input order, tint, UVs and current clip while writing a batch of quads. With 3D layers, Vulkan omits fully off-camera dynamic geometry from the streamed buffers. Partially visible geometry still draws, and static geometry stays resident when the camera moves away.

Use [`AddSpriteInstances`](../src/Duxel.Core/UiDrawListBuilder.Sprites.cs) to send one record per sprite. Use `AddSpriteQuadInstances` for rotated or sheared images. Both preserve UVs, tint, clip and order. The vertex shader expands each record into two triangles. On this Vulkan path the streamed data per quad falls from 104 bytes (four vertices and six indices) to 64 bytes before command overhead.

For stationary terrain, [`UiCamera2D.TryCreateLayer`](../src/Duxel.Core/UiCamera2D.cs) projects a clipped viewport while its children keep world coordinates. Cache terrain in small layers with separate content versions. Update the version only for the chunk you changed. Draw moving objects separately. [Duxel.Game](https://github.com/dimohy/Duxel.Game/blob/main/docs/runtime.md) uses this pattern for tiles. Set `UiGpuParticleFrame.CollisionIterations` to zero for independent particles that need no contact grid.

Set `DuxelRendererOptions.CollectFrameMetrics` to collect counters for an app window. Compare mesh, shadow and post-processing work separately. GPU timings require device timestamp support. See [mesh lighting and frame capture](game.md).

When permanently removing a scene from a long-lived view, call `_lake.Remove(ui)` to release its retained layers.

### Water and animated meshes

Use the 0.7.17 packages for both the host and the renderer. The draw layout still uses 96 bytes per instance. For several poses of one mesh, concatenate their joint matrices and set each [`UiMeshInstance.JointOffset`](../src/Duxel.Core/UiMesh.cs) to its first matrix. A vertex still uses local indices from 0 to 255. Keep the whole scene below 2²¹ matrices for the browser. Leave the offset at zero for a single pose. Compare [camera and shadow draws](../tests/Duxel.Graphics.Tests/MeshPoseTests.cs) with separate submissions before enabling this in a game.

Use `UiMeshInstance.Water(world, tint, strength, phase)` for a horizontal surface. Supply XZ in metres as UVs and wrap the origin every 32 metres. Both wave strength and phase in turns range from 0 to 1. The tint supplies opacity. The sun and visible sky control glints, and a nonzero fog color supplies the horizon. Submit transparent surfaces in viewing order, farthest first.

Use `UiMeshInstance.WaterHeight(metres, strength, phase, out normal)` for floating objects. It returns a vertical offset in metres and the upward normal of the same travelling waves. Pass the same metre UVs and phase as the surface. The renderer filters small ripples in the distance. This query always returns the full surface. On a sparse quad, the shader accounts for the height of long waves when finding the reflection, while the edges stay level.

Give `UiMeshView.FogColor` the colour of the sky at the horizon. Close to the eye, `Water`, `ReflectiveWater` and `DisturbedWater` use the wave slope and height to vary the water colour where direct reflections are weak. This contribution fades between 9 and 30 metres. The renderer softens the three shortest wind bands in diffuse daylight while preserving the full wave field for direct sunlight, local displacements and height queries.

Use `UiMeshInstance.DisturbedWater(world, tint, strength, phase)` for a local wake. Start with the same metre UVs as `Water`. Add the signed local displacement to vertex Y and set the normal to `normalize(-dh/dx, 1, -dh/dz)` using only the local displacement. The shader adds the wind slope and shades both sides of the crest. Keep ordinary water on untouched patches. When computing a floating object's tilt, add slopes before normalizing.

For a moving silhouette and a bent view of the bed, use `UiMeshInstance.RefractiveWater(world, tint, strength, phase)` on a subdivided horizontal grid. Use world XZ in metres for height queries. Set each vertex's UV to `(depthInMetres, amplitude)`. Measure depth down from the still surface. Use amplitude 1 on open water and taper it to 0 at fixed banks. Allow 18 cm above and below the mesh for culling. Capture only the submerged scene with the same camera into a separate premultiplied RGBA8 texture. Preserve its channels when uploading. Clear texels keep the background visible. Avoid sampling the current render target. [The water tests](../tests/Duxel.Graphics.Tests/MeshSceneTests.cs) exercise this pass without sunlight.

For one calm lake, [`UiWaterReflection`](../src/Duxel.Core/UiWaterReflection.cs) projects nearby static structures from the mirrored perspective eye. Keep the patch in fixed scene coordinates. Call `Begin(view.Eye)`, then `Draw` the selected meshes, including offscreen casters. Water, projected shadows and skinned geometry are excluded. The plane clips submerged triangles. Take `View.Snapshot()` before reusing the target and upload the RGBA8 image as a color texture. Draw `Geometry` with `UiMeshInstance.ReflectiveWater(tint, strength, phase)` and that texture. This quad uses normalized UVs for lookup and world XZ for the waves. At the same position, strength and phase, a clear reflection texel gives the same result as `Water` with world XZ in its UVs. Use ordinary water on adjoining patches. Only changes to the eye or structures require rebuilding the image. [Compare cached and refreshed reflections](../tests/Duxel.Graphics.Tests/MeshReflectionTests.cs) on the target device.

With frame metrics enabled, call `VulkanRendererBackend.CaptureSceneResources()` on the render thread between frames. Compare live payload, allocated memory, bytes waiting for safe release and last-frame transfers separately. Mesh and light grid reuploads track returning objects. Shared buffer pages can also contain unrelated data. These figures exclude render targets and do not measure total device memory. See [browser counters](browser.md) for WebGL 2 and WebGPU.

## Scale 3D rendering independently

In Duxel 0.7.3, set `UiMeshPostEffects.RenderScale` on a mesh view to a value between 0.5 and 1. The default is 1. A 0.5 setting halves both dimensions of the color and depth buffers, producing about a quarter of the pixels. The composite pass scales the scene back to the original viewport and sharpens edges. Text, controls and shadow maps retain their sizes. Use full resolution for precise surface inspection.

To select a scale automatically, keep one [UiDynamicResolution](../src/Duxel.Core/UiDynamicResolution.cs) per scene. Enable renderer frame metrics on desktop. Use the following pattern in the corresponding sections of your screen.

```csharp
// One field per continuously animated scene
private readonly UiDynamicResolution resolution = new(targetFramesPerSecond: 60, minimumScale: .5f);

// On each presentation pass, before submitting the mesh
ui.RequestGpuTiming();
float scale = resolution.Update(ui.GetRendererFrameMetrics());
view = view with { PostEffects = view.PostEffects with { RenderScale = scale } };
```

Only update while animating. Reset the controller after pauses or camera cuts. It prefers GPU durations, otherwise it uses the interval between presentations. It skips reused frames and repeated samples. Eight consecutive slow frames can reduce the scale. Recovery requires 48 consecutive frames with headroom. A CPU bottleneck or a display refresh limit can also affect frame intervals. You can instead pass a measured GPU `TimeSpan` to `Update`.

In [Windpost 3D](../samples/Duxel.Gallery/WindpostPage.cs), stop the blades and compare 100%, 75% and 50% with the camera fixed. The normal view draws directly at full resolution. In `UiRendererFrameMetrics`, compare `MeshColorPixels` with GPU time and, on Vulkan, `MeshEffectTargetBytes`. The pixel count covers the color target. Total memory also depends on depth, multisampling, shadow maps and frames in flight.

![Windpost 3D scale controls with a full-resolution interface](images/gallery-windpost-scale.png)

## Limit the frame rate

While its content keeps changing, a window is drawn at every refresh of the display. That is 144 times a second on a 144 Hz laptop. From 0.7.1, you can set a target when fewer frames are enough. CPU and GPU use fall almost in proportion.

~~~csharp
var options = new DuxelAppOptions
{
    Screen = screen,
    Window = new() { TargetFrameRate = 60 }
};

// Later, in Render, while nothing important moves
ui.SetTargetFrameRate(30);
~~~

Duxel leaves out whole refreshes, so the motion stays even. It draws as rarely as the target allows:

| Target | 60 Hz | 120 Hz | 144 Hz |
| ---: | ---: | ---: | ---: |
| 60 | 60 | 60 | 72 |
| 30 | 30 | 30 | 36 |

With V-Sync a target at or above the refresh rate has no effect. Without V-Sync the target always limits the frame rate. `0`, the default, sets no limit. The wait comes before Duxel reads the input, so each frame uses the latest input. The first frame after an idle period starts at once. On Windows, a window is drawn at the full rate while the user resizes it. In a [browser](browser.md), the target leaves out animation frames in the same way, and the app keeps in step with the display even when V-Sync is off. A scene that also uses [UiDynamicResolution](#scale-3d-rendering-independently) needs the same number there, because the longer interval would look like a slow GPU.

To see the effect, open **Windpost 3D** in the Gallery and turn on **Limit to 30 FPS**. The status line shows the frame rate, and the line below the scene shows the GPU time per frame while the blades turn.

On desktop hosts that support window suspension, set `DuxelFrameOptions.SurfaceUnavailable` to handle commands while the window or framebuffer has zero size. The callback runs on the UI thread before it waits. Drain pending work without drawing or blocking. When another thread queues a command, call the session's `RequestFrame()` to wake the UI. If you drive a simulation from a stopwatch, reset its time reference on the next presentation.

## Frame time and memory

In the Windows Gallery, the typical frame allocated **872 bytes** in 0.4.786, down from **4,768 bytes** in 0.4.785 with a Vulkan present on every frame. The process used **311.1 MiB** of private memory 5.3 seconds after launch, down from **387.7 MiB**. The process measurement includes native memory. It depends on the driver, cache size and timing of garbage collection.

### Gallery measurements

| Workload | 0.4.785 → 0.4.786, µs per frame | Managed bytes per frame | Pairs with a lower median time |
| --- | ---: | ---: | ---: |
| Windows, present every frame | 953.8 → 907.9 | 4,768 → 872 | 4/4 |
| Windows, allow reuse | 375.2 → 332.2 | 4,672 → 776 | 4/4 |
| WSLg, present every frame | 1,588.7 → 1,508.2 | 8,760 → 872 | 3/4 |
| WSLg, allow reuse | 447.1 → 388.4 | 8,664 → 776 | 4/4 |

These are medians of four run medians on an Intel Core Ultra 9 275HX with a GeForce RTX 5070 Ti Laptop GPU, .NET 11.0.1 Release, 1440 × 900. We alternated which version ran first. Other work shared the CPU. In the four Windows pairs with reuse disabled, frame time fell by 3.1–5.9%. WSLg results with reuse disabled ranged from a 10.0% drop to a 0.7% increase. Some slow frames took longer even when the median fell. The [individual runs](../benchmarks/desktop-rendering/duxel-0.4.786.json) include the 95th percentile, first frame and number of presentations. WSLg used the experimental Dozen driver over Direct3D 12.

The Gallery generated frames continuously on the overview page with VSync off and a warm Vulkan pipeline cache. Each run lasted seven seconds on Windows or eight on WSLg. We sampled every twentieth frame and used the second half of the samples. Frame time spans the start of UI processing through the renderer call. It includes any queue wait. Managed bytes sum the sampled allocations in frame setup, UI rendering, draw data retrieval and the renderer. With reuse enabled, an unchanged screen can skip presentation. These timings cannot predict monitor refresh rate or input latency.

### CPU measurements

| Windows workload | 0.4.785 → 0.4.786, µs per iteration |
| --- | ---: |
| 10,000 unchanged buttons | 2,411 → 1,782 |
| 10,000 buttons while scrolling | 2,354 → 1,763 |
| Eight dynamic layers, 2,000 shapes each | 515 → 359 |
| Batch 1,200 retained layers in groups of eight | 177.4 → 9.4 |
| One overlay with eight items | 2.4 → 2.4 |

The button test processes all 10,000 buttons in a 1600 × 1000 viewport. Clipping leaves 562 draw commands in both versions. The retained test times only `UiRetainedLayerBatcher.Prepare` and release. Once all 32 cache slots are in use, the batcher forwards the rest of the lists in order. The large difference is specific to that workload.

Run the [CPU benchmarks](../tests/Duxel.Performance.Bench/Program.cs) from the repository root. Choose an unused output directory. The widget test uses Segoe UI on Windows and DejaVu Sans on Linux. For a comparison with 0.4.785, use the same 0.4.786 benchmark sources with each version of the libraries.

~~~sh
dotnet build tests/Duxel.Performance.Bench -c Release -p:DuxelBenchmarkFramework=net11.0 -o artifacts/frame-bench/bin
dotnet artifacts/frame-bench/bin/Duxel.Performance.Bench.dll artifacts/frame-bench/buttons.json --widgets
dotnet artifacts/frame-bench/bin/Duxel.Performance.Bench.dll artifacts/frame-bench/dynamic.json
dotnet artifacts/frame-bench/bin/Duxel.Performance.Bench.dll artifacts/frame-bench/retained.json --retained
dotnet artifacts/frame-bench/bin/Duxel.Performance.Bench.dll artifacts/frame-bench/overlays.json --overlays
~~~

To measure the Gallery, set `DUXEL_GALLERY_CONTINUOUS=1`, `DUXEL_APP_PROFILE=1`, `DUXEL_APP_PROFILE_EVERY=20`, `DUXEL_APP_PROFILE_MEMORY=1` and `DUXEL_VK_PRESENT_REUSE=0` or `1` for that process. For the same renderer diagnostics, set `DUXEL_VK_PROFILE=1`, `DUXEL_VK_PROFILE_EVERY=80` and `DUXEL_VK_GPU_PROFILE=1`. Give `DUXEL_VK_FRAME_TRACE` a new CSV path for each run. Leave continuous generation off when testing idle behavior.

## Read the rendering experiments

Open [Rendering experiments](gallery-navigation.md#try-the-rendering-experiments) in the source Gallery. Set a baseline, change one variable and copy the readings with the scene size. Compare runs at the same scale and viewport. Use **Copy scene code** for a standalone class. The adjacent C# tab shows the host's setup, input handling and draw call.

| Page | Try this | What to compare |
| --- | --- | --- |
| Sprite throughput | Pick 4,096 sprites and collect 30 pairs, then enable GPU instancing and repeat. | Compare CPU draw-list time in µs. The ratio is gold divided by cyan. The first run compares `AddImage` with `AddSprites`, the second compares `AddSprites` with `AddSpriteInstances`. Measure GPU time separately. |
| Layers and caching | Drag a panel, then turn off geometry retention and drag again. | Compare the rebuild and replay counts for the same 216 objects. |
| Camera and picking | Zoom into a marker and switch culling on and off. | The marker under the pointer stays put. Compare how many objects reach the draw list. |
| Motion and easing | Pause at 50% and drag the target. | Each curve has the same duration. Compare position at the same point in time. |
| GPU particle simulation | Fill the arena and drag the gate. | Step through the updated bounds to see how the simulation responds. |
| Bézier curves | Drag a handle, then toggle **Fine tolerance**. | Compare the number of line segments and maximum sampled error in logical pixels. |

![Fixed and adaptive subdivisions of the same cubic curve](images/gallery-bezier.png)

[BezierComparison](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Scenes/BezierComparison.cs) evaluates the cubic at 257 evenly spaced parameter values. For each sample it measures the distance to the nearest segment of the polyline. The largest of these distances estimates the error. The adaptive algorithm uses a subdivision tolerance of 2 or 0.35 logical pixels. The displayed sample maximum can miss peaks between sample points.
