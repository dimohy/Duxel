<img src="samples/Duxel.Gallery/Assets/Brand/duxel-mark.svg" width="72" height="72" alt="Duxel logo">

# Duxel · Cross-platform C# desktop UI for Windows and Linux

Build **Windows and Linux** desktop apps with **C# / .NET** and **Vulkan**. Duxel supports YAML views and C# widgets, with the same UI and state code on either platform. Choose Fluent 2, Material 3, or shared Dux controls.

[한국어](README.ko.md) · [Documentation](docs/README.md) · [Examples](docs/fba-run-samples.md) · [Release history](docs/version-history.md)

## Choose a widget set

For YAML apps, the shared `Duxel.Dsl` compiler turns `.duxel` views and typed bindings into C#. Add `Duxel.Dsl` and the widget packages your app uses. A single view can use both sets. [Use Duxel.Dsl](docs/dsl.md#use-duxeldsl)

| Widget set | NuGet package | YAML import |
| --- | --- | --- |
| Fluent 2 | `Duxel.Fluent2` | `using: [Fluent, Dux]` |
| Material 3 | `Duxel.Material3` | `using: [Material, Dux]` |

The Material 3 gallery includes component demos and a combined filters screen with C# and YAML examples. The support list uses AndroidX Compose Material 3 1.5.0 as its reference and tracks which components still need variant or behavior checks. [Material 3 coverage](docs/material3-coverage.md)

## YAML quickstart with Fluent 2

**One YAML view and one C# file make a desktop app.** Duxel compiles the layout into Fluent 2 widget calls. The YAML binding creates a typed `Note` state that the C# button handler reads.

Quick Note uses `Duxel.Dsl` and `Duxel.Fluent2` from the same release. [Use Duxel.Dsl in a new app](docs/dsl.md#use-duxeldsl)

| Before · Quick note | After · Release note |
| --- | --- |
| ![Quick Note on Windows with test entered](docs/images/fluent-dsl-quick-note.jpg) | ![Release note after Hot Reload, with the input and preview retained](docs/images/fluent-dsl-quick-note-reload.jpg) |

### [QuickNote.duxel](samples/fba/fluent_dsl_quickstart/QuickNote.duxel)

~~~yaml
schema: 1
screen: QuickNote
using: [Fluent, Dux]
state:
  Status: "Enter a note to preview it."
view:
  ScrollView:
    Padding:
      all: 8
      Column:
        - spacing: 12
        - Text: { text: "Quick note", style: Title2 }
        - Input: { label: "Note", value: { bind: Note } }
        - Button: { label: "Preview note", onClick: Preview }
        - Text: { text: { read: Status } }
~~~

### [app.cs](samples/fba/fluent_dsl_quickstart/app.cs)

~~~csharp
#!/usr/bin/env dotnet
#:package Duxel.Dsl@0.4.772
#:package Duxel.Fluent2@0.4.772

using Duxel.App;
using Duxel.Generated.Views;

using var note = QuickNoteView.Create(
    onPreview: state => state.Status.Value = string.IsNullOrWhiteSpace(state.Note.Value)
        ? "Enter a note first."
        : $"Preview: {state.Note.Value.Trim()}",
    requestFrame: DuxelApp.RequestFrame);

DslHost.Run(DuxelApp.Options(note.View, title: "Duxel Quick Note", width: 440, height: 260), args);
~~~

With the .NET 11 SDK installed, run the app from the repository root. The [NuGet package](https://www.nuget.org/packages/Duxel.Dsl) finds the `.duxel` view next to `app.cs` and selects the platform host. See the [Linux commands](docs/dsl.md#run-quick-note) for font setup.

~~~sh
dotnet run --file samples/fba/fluent_dsl_quickstart/app.cs
~~~

The example uses the YAML compiler and Fluent 2 at the same release version. [How to refresh the package](docs/dsl.md#use-duxeldsl)

### Run Quick Note from GitHub

With the .NET 11 SDK installed, paste the commands for your platform into a terminal on a desktop with Vulkan. They download `app.cs` and `QuickNote.duxel` from the same GitHub commit into a new temporary folder and open Quick Note.

<details>
<summary>Windows · PowerShell</summary>

~~~powershell
& {
    $ErrorActionPreference = 'Stop'
    $commit = (Invoke-RestMethod 'https://api.github.com/repos/dimohy/Duxel/commits/main').sha
    $source = "https://raw.githubusercontent.com/dimohy/Duxel/$commit/samples/fba/fluent_dsl_quickstart"
    $folder = Join-Path ([IO.Path]::GetTempPath()) "duxel-quick-note-$([guid]::NewGuid())"
    New-Item -ItemType Directory -Path $folder | Out-Null
    foreach ($file in 'app.cs', 'QuickNote.duxel') {
        Invoke-WebRequest "$source/$file" -UseBasicParsing -OutFile (Join-Path $folder $file)
    }
    dotnet run --file (Join-Path $folder 'app.cs')
}
~~~

</details>

<details>
<summary>Linux · Bash</summary>

~~~bash
(
    set -e
    commit=$(curl -fsSL -H 'Accept: application/vnd.github.sha' \
        https://api.github.com/repos/dimohy/Duxel/commits/main)
    source="https://raw.githubusercontent.com/dimohy/Duxel/$commit/samples/fba/fluent_dsl_quickstart"
    folder=$(mktemp -d "${TMPDIR:-/tmp}/duxel-quick-note.XXXXXXXX")
    curl -fsSL "$source/app.cs" -o "$folder/app.cs"
    curl -fsSL "$source/QuickNote.duxel" -o "$folder/QuickNote.duxel"
    dotnet run --file "$folder/app.cs" -- "$(fc-match -f '%{file}' sans-serif)"
)
~~~

</details>

### Update the running app with dotnet watch

Start the watcher, type `test` in the app, and click **Preview note**. While the window is open, make these two YAML edits and save.

~~~sh
dotnet watch --file samples/fba/fluent_dsl_quickstart/app.cs
~~~

~~~diff
-        - spacing: 12
+        - spacing: 20
-        - Text: { text: "Quick note", style: Title2 }
+        - Text: { text: "Release note", style: Title2 }
~~~

The heading and spacing change in the same window. The input and its preview keep their values.

[Setup, YAML syntax, and the six-screen example](docs/dsl.md)

## Why Duxel?

Choose Duxel when you want to share a C# and Fluent 2 UI across Windows and Linux, start with a file-based app, or combine widgets and custom Vulkan drawing in one window. WPF has mature Windows XAML tooling. Avalonia offers cross-platform XAML and also targets macOS, mobile, and the browser. [Framework comparison and sources](docs/desktop-comparison.md)

### Fast Vulkan rendering

Duxel uses Vulkan to draw widgets and animated 2D scenes in the same window. In a Windows x64 benchmark on a GeForce RTX 5070 Ti Laptop GPU, the app simulated and drew **5,000 moving polygons** at 1920 × 1080. With VSync off, the three runs averaged **3,697–3,778 UI frame starts per second**. The median of their 95th-percentile frame-start intervals was **0.42 ms**. These figures describe app-loop throughput for this workload. The monitor refresh rate is a separate metric. [Rendering benchmark and reproduction](docs/desktop-comparison.md#vulkan-rendering-benchmark)

![Duxel rendering benchmark with 5,000 moving polygons and GPU simulation](docs/images/duxel-polygon-render-benchmark.jpg)

### Windows startup

In the current source build, the Gallery enables `DuxelFrameOptions.PrepareFirstFrameDuringStartup` to build its first UI while Vulkan starts in the background. Apps can opt in when their screen callback can run before graphics initialization succeeds. Early preparation uses the full font atlas and waits for the device when projected glyphs need its sample limits.

On a Windows x64 PC with an RTX 5070 Ti Laptop GPU, the median time from process launch to the Gallery navigation text appearing on the desktop fell from 1,001 ms in 0.4.3 to 738 ms (P90 from 1,019 to 780 ms). Both Release builds ran under .NET 11 with two warm-ups and 15 interleaved runs each. A separate API trace counted 109 physical-device memory property queries before the first presentation in 0.4.3 and one in the source build.

Duxel 0.4.2 overlaps Vulkan initialization with window and UI preparation, then reveals the window as soon as its first frame is ready. It also reduces repeated work when loading Vulkan extensions and the pipeline cache.

| Self-contained build | Duxel 0.4.2 P50 / P90 | Avalonia source P50 / P90 |
| --- | ---: | ---: |
| NativeAOT | **257 / 284 ms** | 278 / 314 ms |
| Managed | **428 / 452 ms** | 640 / 683 ms |

Duxel's median time to the first visible frame was **7.5% lower with NativeAOT** and **33.1% lower with managed code** in this test. Both apps displayed the same marker in a 360 × 180 window. The test used 15 launches per build after two warm-ups on one Windows x64 PC with .NET SDK 11.0.100. [Method, raw results, and earlier deployment sizes](docs/desktop-comparison.md#windows-startup-in-042) · [Compact NativeAOT build](docs/native-aot.md)

## For AI agents

Give a web-enabled agent the [Duxel documentation index (`llms.txt`)](https://raw.githubusercontent.com/dimohy/Duxel/main/llms.txt). It links directly to the raw guides and runnable source. Agents working in a checkout can read [`AGENTS.md`](AGENTS.md) for repository instructions. [AI agent guide and API source map](docs/duxel-agent-reference.md)

## Try Duxel Gallery 0.4.772

Install the [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) and use a graphical desktop with Vulkan. The Gallery shows working controls, layout, images, SVG, and Markdown with C# examples you can copy.

### Start a Windows app

Paste this line into PowerShell to download and launch Gallery.

~~~powershell
curl.exe -fsSLO https://github.com/dimohy/Duxel/releases/download/v0.4.772/duxel_gallery.cs; if ($?) { dotnet run --file duxel_gallery.cs }
~~~

### Start a Linux app

Use Bash on Linux or WSLg with X11/Xwayland and Vulkan. [Linux setup](docs/linux-platform.md)

~~~bash
curl -fsSLO https://github.com/dimohy/Duxel/releases/download/v0.4.772/duxel_gallery_linux.cs && dotnet run --file duxel_gallery_linux.cs
~~~

| Windows | Linux · Ubuntu 24.04 on WSLg |
| --- | --- |
| ![Windows Duxel Gallery showing the SizedBox demo and C# source](docs/images/duxel-0.4.0-gallery.png) | ![Linux Duxel Gallery showing the overview in Ubuntu 24.04 on WSLg](docs/images/duxel-0.4.0-gallery-linux.png) |

From this repository, the library and both Gallery projects build for .NET **8, 9, 10, and 11**. See the [Gallery guide](docs/gallery-navigation.md) to select a runtime when running from source. The download commands above use the published 0.4.772 launchers.

On a Windows development machine, run `./run-gallery.ps1` for Windows or `./run-gallery-linux.ps1` for Ubuntu on WSLg. Both scripts use the checkout containing the launcher, normally the repository root on `main`. They report its commit and include local edits when checking build inputs. When the build inputs and output match, the launcher reuses the existing Windows build or Linux publish output. A changed input or missing output triggers a build and displays compiler output. Each window uses a temporary runtime copy that is removed when it closes. Use `-Verbose` to see paths and runtime diagnostics. `-SourceRoot` selects a particular checkout.

To verify a particular sequence of pages, use `./run-gallery.ps1 -VerifyPages @('Moonlake', 'Sprite throughput')`. On WSLg, use `./run-gallery-linux.ps1 -Managed -SampleArguments @('--verify-pages', 'artifacts/gallery-page-check', 'Moonlake', 'Sprite throughput')`. Use a fresh output directory for each run. The resulting `result.json` records the Vulkan presentations, content scale and text scale, and identifies the pending page if verification stops early.

When the default Linux Gallery runs on WSLg, it uses the installed Windows fonts and accessibility text size if the Windows files and interop are available. WSLg controls the window scale for each monitor.

For throughput measurements, set `DUXEL_GALLERY_CONTINUOUS=1` to start with event-driven mode off. You can also switch it off in the Gallery toolbar. Set `DUXEL_VK_PRESENT_REUSE=0` when measuring a new Vulkan presentation on every frame, including frames with identical content.

## Run a Fluent 2 desktop app

The Calculator, Notepad, Large List, and Motion Canvas use the same C# source on Windows and Linux. The run guide includes each sample's dependencies and commands. [Run the examples](docs/fba-run-samples.md)

| Example | What to try |
| --- | --- |
| [Calculator](samples/fba/duxel_calculator.cs) | Chain decimal operations and try the divide-by-zero case. |
| [Notepad](docs/fba-run-samples.md#notepad) | Open and save a local note using the desktop menu bar. Run from the repository checkout. |
| [Large List](samples/fba/duxel_large_list.cs) | Scroll or jump through 100,000 rows with a virtualized viewport. |
| [Motion Canvas](samples/fba/duxel_render_motion.cs) | Adjust the number of animated shapes while the Fluent 2 controls stay interactive. |

![The inventory sample showing 12 row widgets for 100,000 items](docs/images/duxel-0.4.0-inventory.png)

## Publish a small NativeAOT app

A minimal Fluent 2 app published to **4.85 MB on Windows x64** targeting .NET 11 and **4.98 MB on Linux x64** targeting .NET 10 with the opt-in compact build. The [NativeAOT guide](docs/native-aot.md) shows the baseline, exact byte counts, and reproducible commands.

## Build with Duxel

- Lay out Fluent 2 controls with `Dux`, style them with `Fluent`, and bind their values with `UiState<T>`.
- Reference the Windows or Linux host in a project or via `#:package` in a file-based app. The source projects target .NET 8, 9, 10, and 11. The 0.4.772 host packages target the same four .NET versions. The launchers above use the .NET 11 SDK.

[Start a C# app](docs/getting-started-fba.md)

### Vulkan support

Duxel prefers a compatible GPU over a CPU-based Vulkan driver, then uses the highest Vulkan version supported by the chosen device and loader, up to Vulkan 1.4. It uses core dynamic rendering on 1.3 and newer. On 1.4, it can also supply the default graphics shaders directly at pipeline creation through core `maintenance5`. On 1.2, Duxel uses `VK_KHR_dynamic_rendering` when available and the Vulkan 1.2 render-pass API otherwise.

On Vulkan 1.4, set `DUXEL_VK_HOST_IMAGE_COPY=1` to upload one new texture of at least 512 KiB directly from CPU memory with `vkCopyMemoryToImage` before the first frame. The default uses staging. Direct upload requires a driver that supports host copies into the shader-read layout and reports optimal GPU access for the image format. Smaller uploads, region updates, and pixels that need alpha premultiplication use staging. This reduces the data copied through the staging buffer. In two Gallery comparisons on an RTX 5070 Ti Laptop GPU, direct upload saved 4 MiB of staging copies without improving median startup time.

During scrolling, the renderer tracks the contents of each swapchain image. When the acquired image already contains the required pixels, Duxel can present it without starting a color render pass. On an RTX 5070 Ti Laptop GPU, the median CPU time spent planning a repaint during the Gallery SVG arc scroll dropped from 106.5 to 92.7 µs at 1280 × 900 with 4× MSAA.

CodeView packs syntax-highlighted text and line numbers into a shared texture, so consecutive runs can draw together in their original order. The default page is 1024 × 512 RGBA (2 MiB). Runs that do not fit use separate textures, and the renderer releases the page when its last cached run expires. In a 1280 × 900 Gallery SVG scroll on an RTX 5070 Ti Laptop GPU with 4× MSAA, the median Vulkan draw count fell from 324 to 6 per frame. The median time spent in the renderer fell from 1.321 ms to 0.834 ms across 768 scroll frames per build.

### Game rendering and camera layers

[Moonlake](samples/Duxel.Moonlake) is a runnable Windows sample that composes a night landscape from eight layers. One animated camera drives the parallax. The sky, ridges, shore, water and foreground reuse geometry until the viewport changes. Water reflections and fireflies change every frame. Run it from the repository:

```powershell
dotnet run --project samples/Duxel.Moonlake -c Release
```

Run the same eight-gate race from above with `dotnet run --project samples/Duxel.Moonlake -c Release -- --2d`, or use `--3d` to follow the boat with a perspective camera. Move the pointer horizontally to steer. Both views share [MoonlakeRegatta](samples/Duxel.Scenes/MoonlakeRegatta.cs). Its `Play(ui, bounds, elapsedSeconds, view)` method handles input, simulation and drawing. The water uses `AddFilledRects` to submit 48 ripples together. Gate geometry stays resident while its camera transform changes.

In Gallery, **Rendering APIs → Rendering experiments** shows what to change and how to read each comparison. Time `AddImage` and `AddSprites` on the same input, compare layer builds and reuse, see what culling changes while picking objects, inspect each easing track's position, or step a GPU particle simulation. Each experiment explains the result and links to its C# source. **Clipping, masks and projection** demonstrates masked drawing and paint groups.

The preview grows with the window. Drag the camera scene to pan and scroll down to zoom out around the pointer. Drag a disc in the layer experiment or click a track to redirect all three lights in the motion experiment.

For a pannable scene, use [`UiCamera2D`](src/Duxel.Core/UiCamera2D.cs) from `Duxel.Core`. The [camera and picking example](samples/Duxel.Gallery/CameraPickingPage.cs) uses the same transform for drawing, pointer input and culling.

In Gallery, open **Combined examples → Moonlake** to play or pause the scene, read the API notes and switch between the exact C# files used by the build. **Project board · Fluent 2** follows a release checklist from a sortable task table and editor to progress and recent activity. **Document library · Material 3** lets you organize a weekend trip, search and sort documents, edit notes, and prepare the whole travel pack for offline use with undo. The document library uses sample data.

To embed the scene elsewhere, reference the [Duxel.Scenes project](samples/Duxel.Scenes/Duxel.Scenes.csproj) and keep one `MoonlakeScene` per view. The host supplies the drawing area and time:

```csharp
private readonly Duxel.Scenes.MoonlakeScene _lake = new();

// In the host's render callback:
_lake.Draw(ui, new UiRect(20, 40, 640, 360), (float)ui.GetTime());
```

For your own artwork, [UiParallaxCamera](src/Duxel.Core/UiParallaxCamera.cs) is part of Core. Create it with the drawing area and a displacement in logical pixels. Pass `camera.Layer(scrollFactor, depth)` as the layer's `Scene3D`. A factor of zero anchors the background and one follows the full displacement. Set `Clip` when the host scrolls. The [scene source](samples/Duxel.Scenes/MoonlakeScene.cs) demonstrates transparent layers drawn back to front.

For 2D sprites that share a texture, pass a span of `UiSprite` to `UiDrawListBuilder.AddSprites`. It preserves the input order, tint, UVs and current clip while writing a batch of quads. With 3D layers, Vulkan omits fully off-camera dynamic geometry from the streamed buffers. Partially visible geometry still draws, and static geometry stays resident when the camera moves away.

When permanently removing a scene from a long-lived view, call `_lake.Remove(ui)` to release its retained layers.

A compatible device needs a graphics queue that can present, swapchain support, buffer device addresses and the renderer's descriptor indexing features. If a device is rejected, the startup error lists its missing requirements.
