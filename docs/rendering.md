# Vulkan rendering and scenes

[한국어](rendering.ko.md) · [Gallery](gallery-navigation.md) · [Measurements](desktop-comparison.md#vulkan-rendering-benchmark)

## Vulkan support

Duxel prefers a compatible GPU over a CPU-based Vulkan driver, then uses the highest Vulkan version supported by the chosen device and loader, up to Vulkan 1.4. It uses core dynamic rendering on 1.3 and newer. On 1.4, it can also supply the default graphics shaders directly at pipeline creation through core `maintenance5`. On 1.2, Duxel uses `VK_KHR_dynamic_rendering` when available and the Vulkan 1.2 render-pass API otherwise.

On Vulkan 1.4, set `DUXEL_VK_HOST_IMAGE_COPY=1` to upload one new texture of at least 512 KiB directly from CPU memory with `vkCopyMemoryToImage` before the first frame. The default uses staging. Direct upload requires a driver that supports host copies into the shader-read layout and reports optimal GPU access for the image format. Smaller uploads, region updates, and pixels that need alpha premultiplication use staging. This reduces the data copied through the staging buffer. In two Gallery comparisons on an RTX 5070 Ti Laptop GPU, direct upload saved 4 MiB of staging copies without improving median startup time.

A compatible device needs a graphics queue that can present, swapchain support, buffer device addresses and the renderer's descriptor indexing features. If a device is rejected, the startup error lists its missing requirements.

During scrolling, the renderer tracks the contents of each swapchain image. When the acquired image already contains the required pixels, Duxel can present it without starting a color render pass. On an RTX 5070 Ti Laptop GPU, the median CPU time spent planning a repaint during the Gallery SVG arc scroll dropped from 106.5 to 92.7 µs at 1280 × 900 with 4× MSAA.

CodeView packs syntax-highlighted text and line numbers into a shared texture, so consecutive runs can draw together in their original order. The default page is 1024 × 512 RGBA (2 MiB). Runs that do not fit use separate textures, and the renderer releases the page when its last cached run expires. In a 1280 × 900 Gallery SVG scroll on an RTX 5070 Ti Laptop GPU with 4× MSAA, the median Vulkan draw count fell from 324 to 6 per frame. The median time spent in the renderer fell from 1.321 ms to 0.834 ms across 768 scroll frames per build.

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

Add [Duxel.Scenes](https://www.nuget.org/packages/Duxel.Scenes/0.4.783) to your app. Keep one `MoonlakeScene` per view and pass the drawing area and time. See [games and the editor](game.md) for the 3D mesh API.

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
