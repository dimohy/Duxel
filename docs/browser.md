# Run Duxel in a browser

[한국어](browser.ko.md) · [Gallery guide](gallery-navigation.md)

The [browser project](../samples/Duxel.Gallery.Browser/Duxel.Gallery.Browser.csproj) hosts the same C# `ObserverScreen`, widgets, YAML views and immediate-mode pages as the desktop Gallery. The [browser host](../src/Duxel.Browser.App/BrowserApp.cs) runs on .NET 11 WebAssembly. WebGPU renders the draw lists, mesh instances, shadow maps, post-processing and particle simulation. Text and vector paint use browser fonts and Canvas 2D.

Open the [live Gallery](https://duxel.slogs.dev/gallery/?lang=en) or change the wind and time of day on the [Duxel homepage](https://duxel.slogs.dev/?lang=en). Both pages run the same C# `WindmillScene`.

## Renderer selection

- On HTTPS or localhost the host requests a WebGPU adapter and device. WGSL shaders draw UI and 3D scenes and a compute pass advances the particles.
- If WebGPU is absent or device or canvas setup fails, Duxel starts WebGL 2. [Open the compatibility renderer](https://duxel.slogs.dev/gallery/?lang=en&renderer=webgl2) to select it explicitly. A device lost during play offers a link to reopen the page with WebGL 2.
- Check `window.duxel.stats.renderer.backend` in the Gallery or inspect the canvas's `data-renderer` attribute. Both report `webgpu` or `webgl2`. An initialization failure sets `window.duxel.stats.renderer.fallbackReason`.

## Try the Gallery

From the repository root, run the following command with the .NET SDK selected by [global.json](../global.json).

```sh
dotnet publish samples/Duxel.Gallery.Browser -c Release -o artifacts/gallery-browser
```

**Double-click `artifacts/gallery-browser/wwwroot/preview.html`**. The page includes the runtime, UI, scripts and fonts. You can copy this file alone to another folder and open it offline. It uses `DecompressionStream` and blob modules. Open files only from sources you trust.

For a website, serve the **wwwroot** directory. The standard `index.html` loads separate modules with relative URLs. To try it locally with Python 3, run the following command and keep the terminal open.

```sh
python -m http.server 51879 --bind 127.0.0.1 --directory artifacts/gallery-browser/wwwroot
```

Open [Windmill Hill](http://127.0.0.1:51879/?lang=en&page=Windmill%20Hill). Drag the wind speed slider and change the time of day. In [Windpost 3D](http://127.0.0.1:51879/?lang=en&page=Windpost%203D), drag the sky and try the shadow and post-processing switches. Stop the server with Ctrl+C.

- Set `lang` to `ko` (default), `en`, `ja` or `zh-Hans`. Use `theme=light` for a light start.
- Search with the keyboard or an IME. Enter opens the first match. A narrow window moves the menu behind a button.
- Use a browser with WebAssembly, WebGPU or WebGL 2, ES modules and `Intl.Segmenter`. The WebGL 2 particle path also requires floating-point render targets.
- Opening the published `index.html` from disk redirects to the adjacent `preview.html`. Over HTTP or HTTPS you can omit `preview.html`. Serve `.wasm` as `application/wasm` and `.js` as `text/javascript`. Keep relative paths intact, including `_framework/`, `duxel/` and `fonts/`. If a server selects a precompressed file, it must also send the matching content encoding. Serve the original files on servers without compression support.

## Host a C# screen

Start from [Program.cs](../samples/Duxel.Gallery.Browser/Program.cs) and [index.html](../samples/Duxel.Gallery.Browser/wwwroot/index.html). The app uses [the .NET WebAssembly SDK](https://learn.microsoft.com/en-us/aspnet/core/client-side/dotnet-interop/wasm-browser-app?view=aspnetcore-11.0) and a single canvas. A project reference requires the explicit import of [the web assets target](../src/Duxel.Browser.App/buildTransitive/Duxel.Browser.App.targets) shown in the sample. When consuming a matching local `Duxel.Browser.App` package, NuGet imports this target automatically.

1. Embed public game files with logical names such as `DuxelAssets/Assets/sky.png`. Call `await BrowserApp.MountAssetsAsync(Assembly.GetExecutingAssembly())` before creating the screen. Read the files relative to `AppContext.BaseDirectory`. Paths are case-sensitive. The virtual files belong to this tab.
2. Call `BrowserApp.Run(screen)` and return from Main. The host processes pending inputs in order, renders scheduled frames and waits between events. Use `continuous: true` for an always-running simulation, or pass an `animate` callback. Bind an enabled `UiRelativePointer` for right-button camera motion. Pointer lock depends on browser permission.
3. Import `start` from `./duxel/duxel.js` and pass it the canvas and loading indicator. A successful first frame sets `data-ready="true"` on the canvas. Use `window.duxel.stats` to inspect frame counts and draw statistics. The Gallery also exposes `window.gallery.pages()` and `window.gallery.select(id)` for browser tests.

Frame metrics measure the interval between submissions. The browser controls actual presentation timing. Disabling V-Sync requests frames through a timer. The tab stops presenting when hidden. The renderer repaints the whole canvas on each presentation. Font shaping, SVG filters, text outlines and subpixel antialiasing can differ from the native backends. Provide WGSL in `UiShaderBrushProgram.WebGpuShaderBody` and GLSL ES in `WebGlShaderBody` for custom brushes. Desktop native APIs and arbitrary filesystem access are unavailable.

## Check the published files

The [browser test](../scripts/Test-GalleryBrowser.cjs) uses Node.js, `playwright-core` and a local Chrome installation. Install the test dependency in a scratch directory or make it resolvable by Node. Use a new output directory for each run.

```sh
node scripts/Test-GalleryBrowser.cjs artifacts/gallery-browser/wwwroot artifacts/browser-check
```

The test serves the app below a subpath, opens every Gallery page, checks for browser errors and missing textures, and exercises text composition, buttons, resizing, nested clips, particles, 3D shadows and post-processing. It saves screenshots and page timings. By default the test uses the browser’s graphics configuration and prints the active renderer. Use `DUXEL_RENDERER=webgpu` to require automatic selection of WebGPU and `DUXEL_RENDERER=webgl2` to force the compatibility pass. Set `DUXEL_BROWSER=msedge` for Edge. With Playwright's matching browser downloads installed, `firefox` and `webkit` run the same tests with Korean text insertion. The composition preview uses the Chromium DevTools protocol on Chrome and Edge. Set `DUXEL_WEBGL=software` on Chromium to check SwiftShader as well. Verify both rendering paths when changing shaders.

## Publish the homepage with the Gallery

From the repository root, use PowerShell 7.4 or later. The [site script](../scripts/Publish-GalleryWebsite.ps1) stages the homepage at the root and the Gallery at `/gallery/`. It checks the launch script against the hash in the [Caddy configuration](../ops/Caddyfile) and omits the standalone offline file.

```powershell
./scripts/Publish-GalleryWebsite.ps1 -Gallery artifacts/gallery-browser/wwwroot -OutputDirectory artifacts/website
```
