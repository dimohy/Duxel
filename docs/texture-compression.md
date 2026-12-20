# Compressed textures and mesh materials

[한국어](texture-compression.ko.md) · [Rendering](rendering.md) · [Runnable sample](../samples/fba/duxel_material.cs)

Duxel 0.6 accepts precompressed DDS images, ordinary RGBA maps and a subset of [Intel TSNC v2](https://github.com/intel/tsnc). The desktop Vulkan renderer can sample the blocks directly. Existing `SubmitMesh` draws keep their original pipeline.

## Compare formats in the Gallery

Launch [Gallery 0.6.2](../README.md#run-the-gallery) and open **Rendering experiments → Texture compression**. The example includes a 512 × 256 glaze. You can reproduce both assets with [Make-GalleryMaterial.cs](../scripts/Make-GalleryMaterial.cs). Its BC7 encoder is an authoring dependency. The Gallery reads the resulting DDS directly.

1. Choose **RGBA8**. Rotate the sphere and check **Color only** or **Show normals** to isolate surface details.
2. Choose **Measure GPU** and then **Set baseline** when the rotation stops. Switch to **BC1**, **BC7** or **TSNC** and measure again. Keep the same window size, view and shading settings. The median covers the entire Gallery frame, including the controls. Renderers without timestamps report that the measurement is unavailable.
3. Compare the bars. Three RGBA8 maps take 1,536 KiB. A BC5 normal map and a BC1 surface map bring the total to 256 KiB with BC1 color or 320 KiB with BC7 color. The TSNC textures take 160 KiB, plus 2,736 bytes of decoder parameters. These sizes exclude driver allocations. A browser shows the format sizes and renders the decoded 512 KiB base color. Check the active path below the preview.

![Gallery comparing the texture data for four versions of the same celadon sphere](images/gallery-texture-compression.png)

In **Rendering experiments → Font atlas**, choose a letter or use **Next glyph**. Toggle **Pixel grid** to compare coverage with the texture. The cache bar counts the lossless pixel payload for the whole atlas, including its mask. It excludes glyph metrics and file headers. The browser uses the built-in bitmap sample. For a single-channel atlas the RGBA8 bar shows the size of an equivalent four-channel buffer.

![Gallery showing the Hangul glyph 한 and the size of its font atlas before and after caching](images/gallery-font-atlas.png)

## Try the material viewer

Run from the checkout with the SDK selected by `global.json`. The first command generates a ceramic surface locally. Move the pointer to change the light. Click or press Space to cycle through lighting, base color and normals.

```sh
dotnet run --file samples/fba/duxel_material.cs -c Release
dotnet run --file samples/fba/duxel_material.cs -c Release -- material.tsnc
dotnet run --file samples/fba/duxel_material.cs -c Release -- material.tsnc --inline
dotnet run --file samples/fba/duxel_material.cs -c Release -- material.tsnc --decoded
```

Append `--capture new.png` after the app argument separator `--` to save one frame with a fixed light and quit. Choose a new file. The sample enables the optional block cache for TSNC input.

## Choose where to decode

| Mode | Work done during loading | GPU textures for the 4K test material |
| --- | --- | ---: |
| `Blocks` (default) | Decode and compress one 4 × 4 tile at a time. The GPU samples BC1 color, BC5 normal XY and BC1 material properties. This step is lossy. | 32 MiB |
| `Inline` | Upload four latent BC1 surfaces. The fragment shader runs a neural decoder per sample. The extra cost grows with screen coverage. | 20 MiB plus model |
| `Decoded` | Decode to RGBA8 once. This avoids extra block quantization and provides a reference for comparison. | 192 MiB |

These sizes are for one selected level. The two full-size surfaces in the test set are 4096 × 4096 and the two half-size surfaces are 2048 × 2048. The portable shader uses 2,736 or 7,472 bytes for FP32 coefficients. The FP16 buffer size depends on the driver. The table excludes staging buffers, driver bookkeeping and CPU storage.

On Vulkan devices with [cooperative vectors](https://docs.vulkan.org/refpages/latest/refpages/source/VK_NV_cooperative_vector.html) in the fragment stage, `Inline` can use FP16 matrix operations for compatible FP16 ReLU models. The renderer checks the vector width, floating-point features and range of the model before enabling this path. It packs the matrices once using the driver’s preferred layout. The packed model stays on that device. Other supported models use the FP32 shader. Results can differ slightly from FP32. For a reference without extra BC quantization, use `Decoded`.

Capture `ui.TextureFeatures` on the UI thread. For a large file start a single worker, keep displaying the loading state and request another frame when ready. The [sample](../samples/fba/duxel_material.cs) shows the complete lifetime.

```csharp
var features = ui.TextureFeatures;
var loading = Task.Run(() =>
    UiTsncTextureSet.Read(File.ReadAllBytes(path), mip: 0)
        .Prepare(features, useDiskCache: true, cancellationToken: token), token);
```

On a presentation pass after the task completes, call `loading.GetAwaiter().GetResult().Upload(ui)` once. Keep the resulting `UiMeshMaterial`. Inside a depth-writing `UiLayer3D` with an explicit viewport, call

```csharp
ui.SubmitMaterialMesh(geometry, view,
    [new UiMeshInstance(Matrix4x4.Identity, Vector4.One, Roughness: 1, Metallic: 1)],
    material);
```

Roughness and metallic multiply the corresponding map channels. A zero metallic multiplier suppresses the metallic map. Supply tangent-space normal XY in [0, 1] and linear ambient occlusion, roughness and metallic in RGB order. The shader derives a tangent frame from positions and UVs. Degenerate UVs use the geometric normal.

- Call `material.Release(ui)` on the same context in a later presentation pass once all draws and retained layers using it are gone. Discard the completed task and CPU-side maps when finished. A material created from three existing texture IDs borrows them.
- `UiMeshMaterial.UploadTsnc(ui, source)` is synchronous. Use it for small assets. `Prepare` defaults to uncached conversion. With `useDiskCache: true`, compatible apps share validated blocks under `Tsnc/v1` in the [Duxel cache](rendering.md#share-startup-caches-across-apps). The key covers the selected data, dimensions and model. Only opt in for assets suitable for storage on disk.
- Without BC support, preparation decodes to RGBA8. Hosts without material maps, including the browser renderer, use base color only. Supply the uncompressed alternative yourself for raw BC uploads.
- The reader accepts little-endian v2 bundles with four BC1 surfaces, a 12 → H → H → 9 model (H = 16 or 32), FP16 or FP32 parameters, and ReLU, SiLU or GELU. The output convention is linear base color, normal and ARM. Select a mip present on every surface. One level is uploaded. Use the Intel tools to author compatible TSNC assets. The runtime has no Intel SDK dependency.

## Use ordinary images and DDS

- Call `UiPreparedMaterial.FromMaps(features, color, normal, arm)` with three linear `UiImageData` values. Provide opaque color and ARM. On BC devices this runs the same block encoder as the TSNC load path.
- `UiBlockTexture.Encode(image, format)` converts opaque RGB to BC1 or red and green to unsigned BC5. The sRGB variant expects bytes already in that color space. For BC7 use pre-encoded data.
- `UiBlockTexture.ReadDds(bytes, mip)` reads one 2D image with legacy DXT1, ATI2, BC5U or DX10 BC1/5/7 headers. Arrays, cubes and volumes are unsupported. BC1 uses opaque RGB. BC7 UI images with transparency require premultiplied color.
- When `ui.TextureFeatures.BlockCompression` is true, call `ui.QueueTextureUpdate(texture.CreateTextureUpdate(id))`. For three maps use `UiMeshMaterial.UploadBlocks`. Keep the backing memory immutable until the renderer consumes it.
- For manual updates set `IsColorImage = true` and pass tightly packed blocks in `RgbaPixels`. Each 4 × 4 block uses 8 bytes for BC1 and 16 bytes for BC5/7. Dimensions and offsets are in texels. Start each region on a block boundary. A partial final block must touch the right or bottom edge. Use `format.ByteCount(width, height)` for checked sizes.

## Measure a full-screen material

On Windows, Duxel 0.6.0 (.NET 11.0.1, Release, Vulkan, GeForce RTX 5070 Ti Laptop GPU, driver 621.47) drew one lit mesh covering 1920 × 1080 pixels. Each row uses the same view and one 4K material from [Intel's test set](https://github.com/intel/tsnc/tree/36d994ae983f498a7c32dc63e65a80ea7866103b/tests/data). Times are median GPU render times. Whole-application frame rates depend on the rest of the scene and the host.

| File and hidden width | Decoded | Blocks | Inline FP16 | Inline FP32 |
| --- | ---: | ---: | ---: | ---: |
| `test1.tsnc` · 16 | 340.7 µs | 81.3 µs | 155.0 µs | 726.1 µs |
| `test2.tsnc` · 32 | 339.3 µs | 81.1 µs | 226.4 µs | 1,913.6 µs |

The fastest mode here was `Blocks`. Its lit RGB PSNR against the image rendered from `Decoded` was 43.27 and 43.62 dB, respectively. `Inline` used the least texture memory and reached 48.10 and 47.21 dB with FP16, or 48.11 and 47.22 dB with FP32. The reference already includes TSNC compression. Loading is a separate cost. In the three accelerated runs, preparing the blocks took 216–478 ms on first use and 14–22 ms on a cache hit.

For the same test on Windows, use the two binary files above (Git LFS) and set `DUXEL_TEST_MATERIAL_BENCH=1080p` for the test process. Give each run a fresh output path.

```sh
dotnet run --project tests/Duxel.Graphics.Tests -c Release -p:DuxelBenchmarkFramework=net11.0-windows -p:DuxelValidationHooks=true -- fresh-output texture-compression test1.tsnc test2.tsnc
```

The test cycles through all six orders of the three modes with VSync off, warming up for 60 frames and recording 180 frames per mode in each order. Pool the `gpu_us` values from `intel-16-frames.csv` and `intel-32-frames.csv` separately by file and mode across three runs (3,240 samples per result). Check the reported decoder. For the FP32 column, repeat with the same test binary and `DUXEL_TEST_DISABLE_COOPERATIVE_VECTOR=1`. Only validation builds honor this switch.

## Fonts

Duxel apps trim unused rows of generated TrueType atlases without changing glyph metrics. Explicit atlas builder dimensions remain exact. Grayscale glyphs keep a single alpha byte in the atlas. Vulkan uses R8 for nearest sampling and a two-channel mask plus alpha for linear filtering. The browser expands the mask before upload. Subpixel RGB coverage stays in RGBA. Use `atlas.Format` or the conversion methods on `UiFontAtlasState` when reading the pixels. These changes apply to glyph images. Text strings and document formats are unchanged.

The disk cache skips fully transparent RGBA pixels when a position mask and the remaining pixels use less space. Loading restores the exact bytes in the destination array. Dense atlases retain their populated prefix. Individual glyph pages remain reusable across apps. The savings depend on the font, glyphs and atlas dimensions.
