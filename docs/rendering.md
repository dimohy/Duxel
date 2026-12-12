# Vulkan rendering and scenes

[한국어](rendering.ko.md) · [Gallery](gallery-navigation.md) · [Measurements](desktop-comparison.md#vulkan-rendering-benchmark)

## Vulkan support

Duxel prefers a compatible GPU over a CPU-based Vulkan driver, then uses the highest Vulkan version supported by the chosen device and loader, up to Vulkan 1.4. It uses core dynamic rendering on 1.3 and newer. On 1.4, it can also supply the default graphics shaders directly at pipeline creation through core `maintenance5`. On 1.2, Duxel uses `VK_KHR_dynamic_rendering` when available and the Vulkan 1.2 render-pass API otherwise.

On Vulkan 1.4, set `DUXEL_VK_HOST_IMAGE_COPY=1` to upload one new texture of at least 512 KiB directly from CPU memory with `vkCopyMemoryToImage` before the first frame. The default uses staging. Direct upload requires a driver that supports host copies into the shader-read layout and reports optimal GPU access for the image format. Smaller uploads, region updates, and pixels that need alpha premultiplication use staging. This reduces the data copied through the staging buffer. In two Gallery comparisons on an RTX 5070 Ti Laptop GPU, direct upload saved 4 MiB of staging copies without improving median startup time.

A compatible device needs a graphics queue that can present, swapchain support, buffer device addresses and the renderer's descriptor indexing features. If a device is rejected, the startup error lists its missing requirements.

During scrolling, the renderer tracks the contents of each swapchain image. When the acquired image already contains the required pixels, Duxel can present it without starting a color render pass. On an RTX 5070 Ti Laptop GPU, the median CPU time spent planning a repaint during the Gallery SVG arc scroll dropped from 106.5 to 92.7 µs at 1280 × 900 with 4× MSAA.

CodeView packs syntax-highlighted text and line numbers into a shared texture, so consecutive runs can draw together in their original order. The default page is 1024 × 512 RGBA (2 MiB). Runs that do not fit use separate textures, and the renderer releases the page when its last cached run expires. In a 1280 × 900 Gallery SVG scroll on an RTX 5070 Ti Laptop GPU with 4× MSAA, the median Vulkan draw count fell from 324 to 6 per frame. The median time spent in the renderer fell from 1.321 ms to 0.834 ms across 768 scroll frames per build.

## Game rendering and camera layers

[Moonlake](../samples/Duxel.Moonlake) is a runnable Windows sample that composes a night landscape from eight layers. One animated camera drives the parallax. The sky, ridges, shore, water and foreground reuse geometry until the viewport changes. Water reflections and fireflies change every frame. Run it from the repository:

```powershell
dotnet run --project samples/Duxel.Moonlake -c Release
```

Run the same eight-gate race from above with `dotnet run --project samples/Duxel.Moonlake -c Release -- --2d`, or use `--3d` to follow the boat with a perspective camera. Move the pointer horizontally to steer. Both views share [MoonlakeRegatta](../samples/Duxel.Scenes/MoonlakeRegatta.cs). Its `Play(ui, bounds, elapsedSeconds, view)` method handles input, simulation and drawing. The water uses `AddFilledRects` to submit 48 ripples together. Gate geometry stays resident while its camera transform changes.

In Gallery, **Rendering APIs → Rendering experiments** shows what to change and how to read each comparison. Time `AddImage` and `AddSprites` on the same input, compare layer builds and reuse, see what culling changes while picking objects, inspect each easing track's position, or step a GPU particle simulation. Each experiment explains the result and links to its C# source. **Clipping, masks and projection** demonstrates masked drawing and paint groups.

The preview grows with the window. Drag the camera scene to pan and scroll down to zoom out around the pointer. Drag a disc in the layer experiment or click a track to redirect all three lights in the motion experiment.

For a pannable scene, use [`UiCamera2D`](../src/Duxel.Core/UiCamera2D.cs) from `Duxel.Core`. The [camera and picking example](../samples/Duxel.Gallery/CameraPickingPage.cs) uses the same transform for drawing, pointer input and culling.

In Gallery, open **Combined examples → Moonlake** to play or pause the scene, read the API notes and switch between the exact C# files used by the build. **Project board · Fluent 2** follows a release checklist from a sortable task table and editor to progress and recent activity. **Document library · Material 3** lets you organize a weekend trip, search and sort documents, edit notes, and prepare the whole travel pack for offline use with undo. The document library uses sample data.

To embed the scene elsewhere, reference the [Duxel.Scenes project](../samples/Duxel.Scenes/Duxel.Scenes.csproj) and keep one `MoonlakeScene` per view. The host supplies the drawing area and time:

```csharp
private readonly Duxel.Scenes.MoonlakeScene _lake = new();

// In the host's render callback:
_lake.Draw(ui, new UiRect(20, 40, 640, 360), (float)ui.GetTime());
```

For your own artwork, [UiParallaxCamera](../src/Duxel.Core/UiParallaxCamera.cs) is part of Core. Create it with the drawing area and a displacement in logical pixels. Pass `camera.Layer(scrollFactor, depth)` as the layer's `Scene3D`. A factor of zero anchors the background and one follows the full displacement. Set `Clip` when the host scrolls. The [scene source](../samples/Duxel.Scenes/MoonlakeScene.cs) demonstrates transparent layers drawn back to front.

For 2D sprites that share a texture, pass a span of `UiSprite` to `UiDrawListBuilder.AddSprites`. It preserves the input order, tint, UVs and current clip while writing a batch of quads. With 3D layers, Vulkan omits fully off-camera dynamic geometry from the streamed buffers. Partially visible geometry still draws, and static geometry stays resident when the camera moves away.

When permanently removing a scene from a long-lived view, call `_lake.Remove(ui)` to release its retained layers.
