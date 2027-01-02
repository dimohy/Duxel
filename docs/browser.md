# Run Duxel in a browser

[한국어](browser.ko.md) · [Gallery guide](gallery-navigation.md)

The [browser project](../samples/Duxel.Gallery.Browser/Duxel.Gallery.Browser.csproj) hosts the same C# `ObserverScreen`, widgets, YAML views and immediate-mode pages as the desktop Gallery. The [browser host](../src/Duxel.Browser.App/BrowserApp.cs) runs .NET 11 application code compiled to native WebAssembly. WebGPU renders the draw lists, mesh instances, shadow maps, post-processing and particle simulation. Text and vector paint use browser fonts and Canvas 2D.

Open the [live Gallery](https://duxel.slogs.dev/gallery/?lang=en) or change the wind and time of day on the [Duxel homepage](https://duxel.slogs.dev/?lang=en). Both pages run the same C# `WindmillScene`.

## Renderer selection

- On HTTPS or localhost the host requests a WebGPU adapter and device. WGSL shaders draw UI and 3D scenes and a compute pass advances the particles.
- If WebGPU is absent or device or canvas setup fails, Duxel starts WebGL 2. [Open the compatibility renderer](https://duxel.slogs.dev/gallery/?lang=en&renderer=webgl2) to select it explicitly. If the device is lost during play, the page [reopens automatically](#recover-from-errors).
- Check `window.duxel.stats.renderer.backend` in the Gallery or inspect the canvas's `data-renderer` attribute. Both report `webgpu` or `webgl2`. An initialization failure sets `window.duxel.stats.renderer.fallbackReason`.

## Try the Gallery

**Web export preview** requires a Windows x64 build host. Use .NET SDK 11.0.101 and run `dotnet workload install wasm-tools` to install its 11.0.1 tools, including Emscripten 6.0.2. Players on other devices only need a browser. Run the following command from the repository root with the SDK selected by [global.json](../global.json).

```sh
dotnet publish samples/Duxel.Gallery.Browser -c Release -o artifacts/gallery-browser
```

The initial publish downloads two packages from Microsoft’s public development feed. The app targets `net11.0`. Only web compilation uses the [CoreCLR NativeAOT tools](../src/Duxel.Browser.Compiler/Toolchain.cs) and browser runtime at `12.0.0-alpha.1.26614.131`. The build checks both SHA-512 digests and links the [browser host](../src/Duxel.Browser.Compiler/native/README.md). [Browser NativeAOT](https://github.com/dotnet/runtime/pull/139028) is under development. To work around [a compiler issue](https://github.com/dotnet/runtime/issues/139318), the build disables optimization for two file I/O methods in an [intermediate copy of CoreLib](../src/Duxel.Browser.Compiler/CoreLibWorkaround.cs). It leaves the installed SDK and package cache intact.

**Double-click `artifacts/gallery-browser/wwwroot/preview.html`**. The page includes the runtime, UI, scripts and fonts. You can copy this file alone to another folder and open it offline. It uses `DecompressionStream` and blob modules. Open files only from sources you trust.

For a website, serve the **wwwroot** directory. The standard `index.html` loads separate modules with relative URLs. To try it locally with Python 3, run the following command and keep the terminal open.

```sh
python -m http.server 51879 --bind 127.0.0.1 --directory artifacts/gallery-browser/wwwroot
```

Open [Windmill Hill](http://127.0.0.1:51879/?lang=en&page=Windmill%20Hill). Drag the wind speed slider and change the time of day. In [Windpost 3D](http://127.0.0.1:51879/?lang=en&page=Windpost%203D), drag the sky and try the shadow and post-processing switches. Stop the server with Ctrl+C.

- Set `lang` to `ko` (default), `en`, `ja` or `zh-Hans`. Use `theme=light` for a light start.
- For [Liquid Glass](liquid-glass.md) in a source build, open the [payment example](http://127.0.0.1:51879/?lang=en&page=Liquid%20Glass%20%2F%20SweepPage) to try a page transition.
- Search with the keyboard or an IME. Enter opens the first match. A narrow window moves the menu behind a button. Swipe to scroll code. Hold a word to select it and open the copy menu.
- Use a browser with WebAssembly, WebGPU or WebGL 2, ES modules and `Intl.Segmenter`. The WebGL 2 particle path also requires floating-point render targets.
- Opening the published `index.html` from disk redirects to the adjacent `preview.html`. Over HTTP or HTTPS you can omit `preview.html`. Serve `.wasm` as `application/wasm` and `.js` as `text/javascript`. Keep relative paths intact, including `_framework/`, `duxel/` and `fonts/`. If a server selects a precompressed file, it must also send the matching content encoding. Serve the original files on servers without compression support.
- `_framework/dotnet.native.wasm` contains the compiled code. The compiler follows static entry points and trims unused code. There is no IL interpreter or ReadyToRun path. `_framework/duxel.assets` contains public resources such as fonts and examples. Serve `.br` siblings at the original URLs with `Content-Encoding: br`.

In 0.7.3, the browser handles the mouse back and forward buttons, history shortcuts, address bar commands such as **Alt+D** or **Ctrl+L** where available, and zoom gestures. It also keeps **F5**, **F6**, **F11**, **F12** and shortcuts such as **Ctrl+S** and **Ctrl+F**, so give your app other keys. [input.js](../src/Duxel.Browser.App/wwwroot/input.js) has the full list. Gallery does not add an entry to browser history for every menu selection. With no forward entry, the forward button leaves the current page in place.

## Host a C# screen

NuGet imports the [build targets](../src/Duxel.Browser.App/buildTransitive/Duxel.Browser.App.targets) with the [browser package](https://www.nuget.org/packages/Duxel.Browser.App/0.7.17). For a project reference, import the same file explicitly as shown in the [Gallery project](../samples/Duxel.Gallery.Browser/Duxel.Gallery.Browser.csproj). Leave `RuntimeIdentifier` and `PublishReadyToRun` unset.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <ImplicitUsings>enable</ImplicitUsings>
    <UseAppHost>false</UseAppHost>
    <GenerateRuntimeConfigurationFiles>false</GenerateRuntimeConfigurationFiles>
    <DuxelBrowserNativeAot>true</DuxelBrowserNativeAot>
    <DuxelBrowserPreview>true</DuxelBrowserPreview>
  </PropertyGroup>
  <ItemGroup>
    <SupportedPlatform Include="browser" />
    <PackageReference Include="Duxel.Browser.App" Version="0.7.17" />
    <Content Include="wwwroot/index.html" CopyToPublishDirectory="PreserveNewest" />
  </ItemGroup>
</Project>
```

1. Call `BrowserApp.Initialize()` at startup as in [Program.cs](../samples/Duxel.Gallery.Browser/Program.cs). Set an `EmbeddedResource` item’s `LogicalName` to `DuxelAssets/Assets/sky.png` to mount the public file at `/Assets/sky.png` for this tab. Use a single name under `DuxelResources/` for `BrowserApp.OpenResource(name)`. Paths are case-sensitive.
2. Call `BrowserApp.Run(screen)` and return from Main. The host processes pending inputs in order, renders scheduled frames and waits between events. Use `continuous: true` for an always-running simulation, or pass an `animate` callback. Bind an enabled `UiRelativePointer` for right-button camera motion. Pointer lock depends on browser permission.
3. Import `start` from `./duxel/duxel.js` and pass it the canvas and loading indicator. A successful first frame sets `data-ready="true"` on the canvas. Use `window.duxel.stats` to inspect frame counts and draw statistics. Only the local test runner with a verification build can list and select Gallery pages. Follow the stylesheet link and module loading pattern in [index.html](../samples/Duxel.Gallery.Browser/wwwroot/index.html).

Publishing writes `duxel/start.js` and loads it from `index.html`. This script requests the program, the assets and the font data as soon as the page opens. In Chrome and Edge it also requests all modules of the host at once instead of finding them one after another. Safari and Firefox find the modules by themselves, because Safari would take them from an older version of your site. The script goes right before `<link rel="stylesheet" href="./duxel/duxel.css">`, so keep that line unchanged. It has a file of its own, so a Content Security Policy with `script-src 'self'` allows it. Versions 0.7.1 to 0.7.3 add links to the page instead.

The Gallery starts with **V-Sync** and **Event-driven mode** on. For a throughput test, turn both switches off. The browser host posts one task at a time through `MessageChannel` and pauses when the WebGPU queue falls behind. The FPS counter measures how often the host submits frames. The browser decides which frames reach the display. Turn the switches back on to reduce power use. Drawing stops on a hidden tab.

To compare frame submissions with the browser’s [animation callbacks](https://developer.mozilla.org/en-US/docs/Web/API/Window/requestAnimationFrame), run this in the browser console. Keep the Gallery tab visible and use the same page, window size and zoom across runs. Leave event-driven mode off and compare V-Sync on and off. Callback frequency alone cannot tell you how many frames the display showed.

```js
{
    const stats = window.duxel.stats;
    const start = performance.now(), first = stats.frames;
    let callbacks = 0, handle;
    function observe() {
        callbacks++;
        handle = requestAnimationFrame(observe);
    }
    handle = requestAnimationFrame(observe);
    await new Promise(resolve => setTimeout(resolve, 4000));
    cancelAnimationFrame(handle);
    const seconds = (performance.now() - start) / 1000;
    console.table({
        renderer: stats.renderer.backend,
        submittedPerSecond: (stats.frames - first) / seconds,
        animationCallbacksPerSecond: callbacks / seconds
    });
}
```

Both renderers receive 2D draw commands in batches. WebGPU can reuse an unchanged layer's geometry while the camera moves. Inspect `window.duxel.stats.renderer.streamHits` and `uploaded` to see reused buffers and the number of bytes uploaded for assets and geometry in the latest frame. The host disables the pinned runtime's automatic per-call timing records. Applications can still use the browser's Performance API.

After drawing a 3D mesh, inspect `window.duxel.stats.renderer.geometry` in the browser console. Each read takes a snapshot. A page holds a vertex buffer and an index buffer. The counters cover the requested buffer sizes and exclude instances, textures and driver overhead.

```js
const mesh = window.duxel.stats.renderer.geometry;
console.table(mesh.pages);
console.log(mesh.usedBytes, mesh.reservedBytes, mesh.uploadedBytes, mesh.reuploadedBytes);
```

- `reservedBytes` is the current capacity. `usedBytes` counts resident meshes, including those retained for a return visit. An empty page releases both buffers.
- In 0.7.17, each page reports `stride` in bytes per vertex. WebGL 2 and WebGPU store position, normal, UV and color in 36 bytes when `UiMeshGeometry.RequiredJoints` is zero. If any vertex uses a joint, all vertices of that mesh keep the full 56 bytes. Both layouts use 4 bytes per index.
- `uploadedBytes` accumulates vertex and index transfers. It includes `reuploadedBytes`, which counts the same geometry returning after eviction or recovery. Replacing a mesh with a new `UiMeshGeometry` counts as a first upload.
- Renderer totals include transfers to retired pages. Each row in `pages` covers one live page and has its own `id`, `shared` flag, model count (`models`) and byte counters. Compare two snapshots to measure transfers during a camera turn or a change in lighting.

In 0.7.17, inspect `textureUsage` and `lightGridUsage` on `window.duxel.stats.renderer`. Read `count` and `usedBytes` for live resources, `uploadedBytes` for cumulative transfers and `pendingReleaseBytes` for data the renderer still holds for deletion. WebGPU can retain a replaced texture until submission. Two samplers sharing the same light volume count once. The figures exclude driver memory.

Font shaping, SVG filters, text outlines and subpixel antialiasing can differ from the native backends. Provide WGSL in `UiShaderBrushProgram.WebGpuShaderBody` and GLSL ES in `WebGlShaderBody` for custom brushes. Desktop native APIs and arbitrary filesystem access are unavailable.

For a clock or calendar, call `BrowserApp.Initialize()` first, then read `UiLocalTime.Now` or `UiLocalTime.Today` from `Duxel.Core`. Use `UiLocalTime.At(instant)` to display a scheduled time. The browser supplies the UTC offset for that instant, including daylight saving changes. The WebAssembly runtime omits the time zone database, so `DateTime.Now` alone can display UTC.

## Load a texture on demand

In Duxel 0.7.3 both browser renderers support mapped normals, material properties and compressed textures when the device exposes the required features. Choose a [GPU-ready variant](texture-compression.md#select-one-ktx-2-variant-and-mip-level) using `ui.TextureFeatures`. Place optional files under `wwwroot/resources/`. Use a single filename such as `Materials.alpine-lake-astc.ktx2`.

```csharp
if (!BrowserApp.RequestResource(name)) return;
using var stream = BrowserApp.OpenResource(name);
var level = UiBlockTexture.ReadKtx2(stream, ui.TextureFeatures, pixelWidth, pixelHeight, out var mip);
```

Call this from the loading path of a presentation pass. `RequestResource` returns false while the file is in flight and requests a frame on completion, including in event-driven mode. Repeated calls share the same request. Read the stream once, retain the uploaded texture and release it when leaving the scene. A failed request raises `IOException` on a subsequent call. Prepare a fallback for unavailable or invalid files.

The hosted Gallery fetches the chosen file in full. The offline HTML contains every `DuxelPreviewAsset` and needs no server. [Gallery.Materials.targets](../samples/Duxel.Gallery/Gallery.Materials.targets) shows both declarations. `window.duxel.stats.renderer.blockBytes` reports the bytes in resident compressed texture blocks. This counter excludes RGBA8, shader parameters and driver overhead.

## Recover from errors

The host separates an isolated error from one that stops the app.

- **One failed frame:** if `UiScreen.Render` throws or the browser rejects a graphics command, the host logs the error and repaints the whole canvas on the next frame. State your code changed before the exception stays changed.
- **A stopped screen:** the page shows a short notice and reloads if the graphics device is lost, drawing fails, the module traps, or errors continue (five separate errors within ten seconds). A background tab waits until the visitor returns. The screen is disposed as in a normal page close, and state kept only in memory is lost.
- **Repeated reloads:** after two automatic reloads within ten minutes, the page stops and shows a restart button. A WebGPU page also offers WebGL 2. The button appears immediately if the first frame throws, the browser is offline, or session storage is unavailable.

The notice replaces the contents of the status element passed to `start`. It follows the page's `lang` in English, Korean, Japanese or Chinese. Style the two states with `#status[data-state="reconnecting"]` and `#status[data-state="stopped"]`.

## Check the published files

The [browser test](../scripts/Test-GalleryBrowser.cjs) uses Node.js, `playwright-core` and a local Chrome installation. Install the test dependency in a scratch directory or make it resolvable by Node. Use a new output directory for each run.

```sh
node scripts/Test-GalleryBrowser.cjs artifacts/gallery-browser/wwwroot artifacts/browser-check
```

The command above checks the public output for test exports, opens the offline preview and exercises the touch menu. For full interaction tests, publish to a separate test directory. Keep that directory out of deployments.

```sh
dotnet publish samples/Duxel.Gallery.Browser -c Release -p:DuxelGalleryVerification=true -o artifacts/gallery-verification
node scripts/Test-GalleryBrowser.cjs artifacts/gallery-verification/wwwroot artifacts/browser-interactions --verify
```

To compare the verification build with the [desktop Gallery](gallery-navigation.md), capture the same pages and language on both. Set `DUXEL_GALLERY_SHELL_THEME` and `DUXEL_GALLERY_START_THEME` to the same theme name for the toolbar and common widgets.

```bash
node scripts/Test-GalleryBrowser.cjs artifacts/gallery-verification/wwwroot artifacts/browser-en --capture-pages en Widget.Switch "macOS / SearchBox"
```

The browser captures dark mode by default. Set `DUXEL_GALLERY_CAPTURE_SCHEME=light` to capture light mode. Omit the page IDs after the language code to capture every page. Use a new output directory for each run. `pages.json` records each screenshot, renderer and missing texture count. `--verify` also checks the toolbar’s switch and label alignment and tests the search field’s focus outline while typing and clearing text.

The test checks for a single Wasm module with native exports. It exercises touch scrolling, long press, copy and menu navigation in Chromium. The test serves the app below a subpath, opens every Gallery page, checks for browser errors and missing textures, and exercises text composition, buttons, resizing, nested clips, particles, 3D shadows and post-processing. It saves screenshots and page timings. By default the test uses the browser’s graphics configuration and prints the active renderer. Use `DUXEL_RENDERER=webgpu` to require automatic selection of WebGPU and `DUXEL_RENDERER=webgl2` to force the compatibility pass. Set `DUXEL_BROWSER=msedge` for Edge. With Playwright's matching browser downloads installed, `firefox` and `webkit` run the same tests with Korean text insertion. The composition preview uses the Chromium DevTools protocol on Chrome and Edge. Set `DUXEL_WEBGL=software` on Chromium to check SwiftShader as well. Verify both rendering paths when changing shaders.

The [recovery test](../scripts/Test-BrowserRecovery.cjs) injects frame exceptions, graphics errors and device losses into a published Gallery with both renderers. It works with public output.

```sh
node scripts/Test-BrowserRecovery.cjs artifacts/gallery-browser/wwwroot artifacts/browser-recovery
```

The [start test](../scripts/Test-BrowserStart.cjs) checks that a first visit requests every file once and that a reload after an update takes no file from the old version. The [memory test](../tests/Duxel.Browser.Memory.Tests/Test-BrowserMemory.cjs) compares the counters with actual buffer calls in WebGL 2 and WebGPU. It needs its own small app. Append `--deadline` to check just the idle cleanup timer. With `--occupancy` it also checks sparsely occupied pages and repeat visits to three places. The default run includes these checks and the longer mesh replacement and camera tests.

```sh
node scripts/Test-BrowserStart.cjs artifacts/gallery-browser/wwwroot
dotnet publish tests/Duxel.Browser.Memory.Tests -c Release -o artifacts/browser-memory
node tests/Duxel.Browser.Memory.Tests/Test-BrowserMemory.cjs artifacts/browser-memory/wwwroot
```

The tests of the page's JavaScript need only Node.js 21 or later. With simulated graphics devices they check which buffers both renderers reuse, how they draw 3D scenes and recover from errors, and when the next frame starts.

```sh
node --test "tests/Duxel.Browser.Tests/*.Tests.mjs"
```

### Run the rendering checks together

From the repository root on Windows, use PowerShell 7.4 or later, Node.js 21 or later and the browser test setup above. The following example uses the memory test you just published, a Vulkan device and an empty results folder.

```powershell
dotnet build tests/Duxel.Graphics.Tests -c Release -p:DuxelBenchmarkFramework=net11.0-windows --artifacts-path ./artifacts/graphics
./scripts/Test-Rendering.ps1 -OutputDirectory ./artifacts/render-check -GraphicsBinary ./artifacts/graphics/bin/Duxel.Graphics.Tests/release/Duxel.Graphics.Tests.dll -BrowserRoot ./artifacts/browser-memory/wwwroot -RequireAll
```

[The script](../scripts/Test-Rendering.ps1) runs all six JavaScript suites, checks frame scheduling, compares 64 frames at each of 1× and 4× MSAA for widgets updating every 16 and 3 frames, and checks the mesh cleanup deadline on WebGL 2 and WebGPU. See `results.json` and the individual logs. With just `-OutputDirectory`, it runs the JavaScript suites. Omit `-BrowserRoot` to skip the live browser or use `-SkipVulkan` to skip the pixel test. Failures stop the command with an error. With `-RequireAll`, skipped checks also make it fail.

## Check the loading screen

While the native module downloads, a [static canvas poster](../Website/windmill-poster.js) places the sunset scene at the current frame size. The first C# frame replaces it. If you change the opening composition or colors of `WindmillScene`, update the poster and use a 1180 × 332 capture of the paused scene for `Website/windmill.png` (scripting disabled).

The [homepage test](../scripts/Test-GalleryWebsite.cjs) pauses the Wasm request, checks the clock and ridge seams, resizes a phone viewport and compares the poster to the first frame. Use Chrome or Edge and a fresh output directory for each run. Replace the URL with the site you are testing. To preview only the checkout’s homepage files against that site’s Gallery, append `--local-landing`.

```powershell
$env:DUXEL_RENDERER = "webgpu"
node scripts/Test-GalleryWebsite.cjs https://duxel.slogs.dev/ artifacts/website-gpu
$env:DUXEL_RENDERER = "webgl2"
node scripts/Test-GalleryWebsite.cjs https://duxel.slogs.dev/ artifacts/website-gl
```

## Publish the homepage with the Gallery

From the repository root, use PowerShell 7.4 or later. The [site script](../scripts/Publish-GalleryWebsite.ps1) stages the homepage at the root and the Gallery at `/gallery/`. It rejects verification builds, serves the startup module from `/gallery/launch.js` under the [same-origin Caddy policy](../ops/Caddyfile) and omits the offline preview.

```powershell
./scripts/Publish-GalleryWebsite.ps1 -Gallery artifacts/gallery-browser/wwwroot -OutputDirectory artifacts/website
```

The script checks the files under `resources/` against the Gallery’s KTX 2 textures. Serve the entire output directory so each device can request the variant it supports. For a local preview of an unpublished version, append `-Preview`. The homepage must then link to the package version used by both public launchers. Omit this switch for a release to check the link against the build version.
