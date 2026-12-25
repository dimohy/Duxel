# Render a frame without opening a window

[한국어](offscreen.ko.md) · [Rendering guide](rendering.md) · [Guide index](README.md)

Duxel 0.5.10 adds [UiOffscreenSurface](../src/Duxel.Core/UiOffscreenSurface.cs) to Duxel.Core. Use it to draw into a fixed-size CPU buffer and save stills independently of display size, refresh rate or an active window. The PNG writer is in Duxel.App.

## Save a frame

Run this example in a .NET console project that references the matching Duxel.App build. Start in a writable folder. Each run needs a new output filename.

```csharp
using Duxel.App;
using Duxel.Core;

var evening = new UiOffscreenSurface(640, 360);
var dawn = new UiOffscreenSurface(640, 360);
var result = new UiOffscreenSurface(640, 360);
evening.Clear(new UiColor(20, 33, 67), .9f);
dawn.Clear(new UiColor(253, 195, 123), .5f);
result.Composite(evening, dawn, 1.25, .5f, UiOffscreenSurface.Dissolve);
DuxelFrameCapture.SavePng("half-light.png", result.View.Snapshot());
```

At a mix of `0.5` the two opaque colors contribute equally. The resulting depth is `0.7`. The PNG contains the color plane. Copy `result.Depth` separately to keep the depth values.

## Draw and combine layers

- Pixels start at the top left. The color plane uses straight RGBA8, with `Width * 4` bytes per row. `Colors` and `RgbaPixels` refer to the same memory. Depth increases from 0 at the near plane to 1 at the far plane.
- [DrawMesh](../src/Duxel.Core/UiOffscreenSurface.Mesh.cs) accepts indexed triangles, a view, instances and optional joint matrices. Supply the CPU image for textured geometry. A custom `UiMeshFragmentShader` receives position, normal, UV, depth, scene time and the unlit and lit colors. Return zero alpha to discard a sample without changing its depth. A triangle whose three projected depths are identical retains that depth across its entire face.
- To enlarge a background, pass `UiImageData` to [Upscale](../src/Duxel.Core/UiOffscreenSurface.Upscale.cs). It filters premultiplied colors in linear light to avoid tinted edges from transparent pixels. Equal dimensions preserve every byte. Depth resets to 1. Add text and diagrams after resizing.
- For a sun shadow map, draw a separate depth surface at the selected shadow resolution and pass it as `shadow`. Apply [post-processing](../src/Duxel.Core/UiOffscreenSurface.Lighting.cs) once after all mesh submissions to the layer.
- From 0.7.2, `LightGrid` lights the meshes with the cells of a [light grid](light-grid.md). Set it before the first mesh. A shadow surface needs none.
- `Composite` calls a `UiSurfacePass` for each row. Write both color and depth for the entire row. Sources must match the destination's dimensions and use separate storage from it. Pass the same source twice for a single-image filter. Use `parallel: false` for a pass that requires serial row processing. With parallel rows, shaders and callbacks must be thread-safe.
- Reuse surfaces for consecutive frames. A `UiSurfaceView` borrows the current pixels. Call `Snapshot()` before reusing the surface if another component needs a retained image.

For a timed sequence with animated meshes, subtitles and sound, see the [Duxel.Game film sample](https://github.com/dimohy/Duxel.Game/tree/main/samples/Duxel.Film) in the corresponding development checkout.
