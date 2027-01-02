# Duxel on macOS

[한국어](macos.ko.md) · [Widget sets](widget-sets.md) · [Gallery](gallery-navigation.md)

`Duxel.MacOS.App` opens an AppKit window, lays out text with Core Text and draws with Metal. The default theme for macOS 27 is [Liquid Glass](liquid-glass.md). Select the host and appearance independently. For example, use the same [common controls](widget-sets.md) with Liquid Glass on Windows or Material 3 on the Mac.

## Run the Gallery

Open a self-contained **Duxel Gallery.app** directly on a Mac with the matching CPU architecture. It carries its own .NET runtime and native libraries. The Metal path needs neither Vulkan nor MoltenVK.

Install the [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) selected by [global.json](../global.json). Choose Arm64 on Apple silicon. If you need [Apple’s Command Line Tools](https://developer.apple.com/documentation/xcode/installing-the-command-line-tools/), run `xcode-select --install` and complete the installer. Open Terminal and run the following commands. If you already have the source, run the last two lines from the repository root.

```bash
git clone --depth 1 https://github.com/dimohy/Duxel.git
cd Duxel
xcrun --sdk macosx --show-sdk-version
bash run-gallery-macos.sh
```

For the macOS 27 appearance, check that `xcrun` prints a 27.x SDK version. If Xcode selects an older SDK but Command Line Tools contains SDK 27, run the following commands instead. The subshell keeps the selection local to this run.

```bash
(
  export DEVELOPER_DIR=/Library/Developer/CommandLineTools
  xcrun --sdk macosx --show-sdk-version
  bash run-gallery-macos.sh
)
```

Duxel uses the selected macOS SDK for the native bridge. Changing the SDK version, compiler path or deployment target triggers a new native build. An unchanged toolchain can reuse the previous build.

Edit a name in **Widget themes** and try each theme. In **Liquid Glass → Desktop settings → Appearance settings**, choose light, dark or automatic mode and change the accent and sidebar tint. These options affect the preview only. Use **Settings → Gallery theme** to change the Gallery itself.

[![Liquid Glass Appearance settings running on a Mac mini. Choose a color scheme and accent, then adjust the sidebar tint.](images/gallery-macos-appearance.png)](https://duxel.slogs.dev/gallery/?lang=en&page=macOS%20%2F%20Appearance&galleryTheme=Liquid%20Glass&widgetTheme=Liquid%20Glass)

To build a self-contained app on Apple silicon, use fresh output paths. The bundler creates a local ad hoc signature. Public distribution requires separate signing and release preparation.

```bash
dotnet publish samples/Duxel.Gallery.MacOS -c Release -f net11.0 -r osx-arm64 \
  --self-contained true -p:PublishSingleFile=true -o artifacts/mac-publish
version=$(dotnet msbuild samples/Duxel.Gallery.MacOS/Duxel.Gallery.MacOS.csproj -nologo -getProperty:DuxelVersion)
bash scripts/Bundle-MacGallery.sh artifacts/mac-publish "$version" "artifacts/Duxel Gallery.app"
open "artifacts/Duxel Gallery.app"
```

## Write a view

Target macOS in a [common widget project](widget-sets.md#choose-themes-for-an-app) to include `Duxel.MacOS.App` and `Duxel.LiquidGlass`. For explicit references, choose matching package versions. The projects target .NET 8 through 11. Open the AppKit window on the main thread.

~~~csharp
using Duxel.App;
using Duxel.Core;

var enabled = new UiState<bool>(true);
using var view = Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
    Widget.Text("Profile"),
    Widget.Switch("Notifications", enabled.Binding));
DuxelApp.Run(DuxelApp.Options(view, "Settings", 480, 300));
~~~

In [YAML](dsl.md#start-with-common-widgets), use `Switch` and `Column` directly. For platform-specific options, import `using: [Glass]` as in the [settings view](../samples/Duxel.Gallery/YamlExamples/GalleryDeskAppearance.duxel) or qualify a call like `Glass.Provider`. In C#, `Glass.Provider` from `Duxel.LiquidGlass` follows the system. Pass `GlassTheme.Light` or `GlassTheme.Dark` as its second argument for a local override. Use `Glass.DynamicProvider` for a live binding. The host respects increased contrast and reduced transparency.

Duxel draws Liquid Glass controls by default. On macOS, Duxel uses Core Text for captions, Metal for the canvas and effects, and Core Animation layers for individual shapes and text. A clipped control, a texture readback or content that needs to cover an entire control can require rendering the full control in Metal.

To try live system controls, open **Settings → Liquid Glass controls → AppKit** in the macOS Gallery and select **Apply**. To request this in an app, pass `GlassTheme.System with { ControlRenderer = GlassControlRenderer.AppKit }` to `Glass.Provider`. A nested provider inherits the choice unless you specify a renderer. The common widget, its events and bindings stay the same. AppKit can draw standard buttons, switches, checkboxes, radio buttons, segmented controls, sliders and progress bars. For editable fields and combo boxes the system supplies the bezel and disclosure button. Custom styling, unsupported sizes and other platforms can use Duxel drawing. Duxel manages editable text and selection.

The AppKit host supports a standalone window with the system title bar. Custom title bars, owned windows, capture exclusion and tray icons are unsupported.

## Game input and depth

Set `Window.RelativePointer` to a `UiRelativePointer` and enable it while the player controls the camera. Hold the right mouse button in the active window to turn without hitting the edge of the display. Call `Read(out bool cancelled)` once per frame. Releasing the button restores the cursor. Switching windows or disabling the pointer also discards pending motion.

Metal shares depth across adjacent mesh layers with the same depth scope, view-projection matrix, viewport, clip and translation. A new shadow map, a new light grid or a post effect starts a separate pass. Use a different `DepthScopeId` for an independent view such as the sky.

For a 3D game on a fixed-rate display, enable `Window.VSync` and `Renderer.CollectFrameMetrics` to let Metal shorten the presentation queue. When the GPU consistently finishes well within one refresh, Metal can use two drawables instead of three. It restores the extra drawable if GPU time rises, the display repeatedly misses a refresh or the window changes size. The default queue stays in use when the refresh period is unknown or variable. Setting `MaxFramesInFlight` to 1 keeps two drawables.

If three drawables keep running more than two refreshes ahead of the display, Duxel can wait briefly before acquiring the next one. It uses the actual presentation times reported by Metal. It skips the wait during idle periods and when GPU time approaches the refresh interval. To compare latency and power use on your hardware, set `DUXEL_METAL_ALIGN=0` before launching the game. This disables the timer and keeps the adaptive drawable count. If the timer fails, Metal continues to pace the renderer.

Run these checks from the repository root. Keep the test window active for pointer input. The two depth runs check the frame timer, foreground occlusion, separate views and post effects with early mesh encoding on and off. The last command checks that Core Text can reuse bitmap storage without changing an earlier line that still owns its pixels.

```bash
bash run-gallery-macos.sh --verify-relative-pointer
DUXEL_METAL_PREPARE_MESHES=1 bash run-gallery-macos.sh --verify-mesh-depth
DUXEL_METAL_PREPARE_MESHES=0 bash run-gallery-macos.sh --verify-mesh-depth
bash run-gallery-macos.sh --verify-text-raster
```

Hiding the app or minimizing its window suspends drawing. This includes using the minimize button to move the window into the Stage Manager strip. Moving keyboard focus to another window leaves rendering active. Use `DuxelFrameOptions.SurfaceUnavailable` to process pending requests on the UI thread. Call `DuxelApp.RequestFrame()` when another request arrives. Restoring the window resumes drawing.

Run `bash run-gallery-macos.sh --verify-hidden-window` to hide and restore the test app, wake it while hidden and exit without restoring. Choose the minimization check that matches your desktop. The tests leave system settings unchanged.

- With Stage Manager enabled, use `--verify-stage-manager`. It checks that rendering continues on focus loss, then compares the actual onscreen width of the test window before and after minimizing and restoring it.
- If windows minimize to the Dock, use `--verify-minimized`. This test requires AppKit to confirm that the window is minimized.

## Compare controls with AppKit

Use macOS 27 with the macOS 27 SDK from Xcode or Command Line Tools. The build aligns the app host SDK with the native bridge. Check `xcrun --sdk macosx --show-sdk-version` first. Run this command from the repository root and let each window become active.

~~~bash
bash scripts/Test-MacControls.sh artifacts/mac-style
bash scripts/Test-MacControls.sh artifacts/mac-focus --focus
bash scripts/Test-MacControls.sh artifacts/mac-typography --typography
~~~

The [script](../scripts/Test-MacControls.sh) captures a separate [AppKit window](../tests/Duxel.MacOS.App.Tests/SampleControls.swift) and [Duxel view](../samples/Duxel.Gallery/MacStyleProbe.cs) in light and dark mode. The [comparator](../tests/Duxel.MacOS.App.Tests/CompareControls.swift) checks activation, scale and 48 regions. At translucent edges it compares the pixels over black and white and takes the larger error for each color channel. To compare two inactive windows use a fresh directory and append `--inactive`. The script deactivates both test windows and verifies their activation state before scoring.

The default capture checks the live Duxel window for drawing layers and rejects native controls. Add `--readback` to inspect the Metal texture separately. In `scores.tsv`, `widgets` is the union of control regions and `foreground` excludes the common background. RGB similarity is 100 × (1 − mean absolute channel error / 255). `exactRGBPercent` counts identical RGB pixels. Both regional and aggregate RGB scores must reach 99.9%. Check `duxel/geometry.tsv` for the individual frame positions and sizes (tolerance 0.001 pt), visible insets (exact), mask overlap and corner RGB scores (both at least 99.9%).

Use `--typography` to alternate Duxel and AppKit in the same Gallery window on one Mac. The test reads the font and size from the live AppKit controls and checks that they are absent while Duxel draws the labels. It compares checkbox and switch labels, push buttons, radio buttons, pop-up buttons, segments, static and bound text, and page headings in Korean, English, Japanese and Simplified Chinese in both appearances. On the `Widget.Switch` page, the test also measures each of the four toolbar labels separately. It uses the same captures to check their text bounds and compare the color of the glyphs.

Inspect the four ink insets in each language’s `scores-*.tsv`. A pixel counts as ink when any RGB channel differs from the background by more than 80 levels. All four insets must match and the RGB similarity of the caption region (`captionRGB`) must reach 99.9%. The test applies the same threshold to the smallest rectangle that contains the ink from both renderers (`inkRGB`). The separate `exactRGB` column counts the percentage of pixels with identical RGB values. These scores cover the stationary captions.

Use `--focus` on its own to compare the input on `Widget.TextField`, `Widget.Text` and the Widget themes page with a field in a separate AppKit window. Keep both windows on the same display. In light and dark appearances, the Gallery captures each field at rest, after a click, after typing and after focus moves away.

In `scores.tsv`, each page has separate rows for the click (`focus`) and the edit (`type`). Both must match all four insets. The intersection over union of the two focus masks and the RGB scores for the ring and its corners must each reach 99.9%. The comparison excludes text and the blinking caret. The `exactRGB` column reports the share of identical pixels separately. After focus moves away, every exterior pixel must return to its original color.

For motion, record the two sets of controls side by side on one display. Allow screen recording for the capture process. Repeat with `light` and a fresh directory.

~~~bash
DUXEL_MOTION_DISPLAY=1 DUXEL_MOTION_PAIR=1 bash run-gallery-macos.sh --verify-motion artifacts/mac-motion-dark dark
dotnet run --file tests/Duxel.MacOS.App.Tests/CompareMotion.cs -- artifacts/mac-motion-dark
~~~

Use the build from the launcher for both runs. On macOS the SDK recorded in the executable can change how AppKit lays out a slider. Starting the DLL with `dotnet` can select a different SDK than the app host.

Append `--timeline artifacts/motion.tsv` to the comparison command to write a new file. It records each side's changes during the switch, glass button and slider gestures, with times in milliseconds from the press. `solidCenter` and `solidWidthPt` describe the visible white portion of the switch thumb in points. They stay blank when it becomes transparent. `accentEnd` tracks the end of the exposed slider fill. RGB and rim brightness are samples at fixed positions. These diagnostics leave the comparison score unchanged. The capture folder's `display.tsv` lists presentation timestamps in seconds for complete ScreenCaptureKit samples, including those with unchanged controls.

[CompareMotion.cs](../tests/Duxel.MacOS.App.Tests/CompareMotion.cs) compares ten press, release and drag sequences. It counts pixels that changed on either side and weights each frame by its time on screen. It keeps timing differences and excludes the idle tail. Each row must reach 99.9% independently. Passing still images does not imply a motion pass. To check the repeatability of AppKit, pass two independent capture directories to the comparator. This compares their reference controls only.

The default hold is 120 ms. For a tap, prefix the recording command with `DUXEL_MOTION_PRESS_MS=60`. Repeat with `240` and `510` in separate folders. Compare both switch directions at 240 ms to see when the thumb starts to slide as it lifts. Use a whole number from 40 through 800. A very short tap can end before the first visible change. In that case the tool rejects the incomplete recording. A slider drag adds travel time to the hold. A repeatability comparison rejects two recordings whose down-to-up durations differ by more than 20 ms.

- `motionRGB` determines the result for each action. It uses the mean absolute channel error over pixels where at least one channel changed by four or more levels from the pre-press frame on either side.
- `exactRGB` is the fraction of those pixels with identical RGB values. `motionIoU` is the intersection of the two changed areas divided by their union. Both use the time each frame stayed on screen.

## Check input and rendering

Use a different output folder for each run. Keep the Mac unlocked and the Gallery active for focus, keyboard and display checks. The input probe sends events to its own AppKit window. Only verification builds include this probe.

```bash
bash run-gallery-macos.sh --verify artifacts/mac-pages
bash run-gallery-macos.sh --verify-input artifacts/mac-input
bash run-gallery-macos.sh --verify-input artifacts/mac-themes shared settings editor renderers fields
bash run-gallery-macos.sh --verify-input artifacts/mac-sidebar sidebar
bash run-gallery-macos.sh --verify-input artifacts/mac-captions captions
DUXEL_VERIFY_APPKIT=1 bash run-gallery-macos.sh --verify-input artifacts/mac-captions-native captions
bash run-gallery-macos.sh --verify-input artifacts/mac-updates repaints
DUXEL_VERIFY_APPKIT=1 bash run-gallery-macos.sh --verify-input artifacts/mac-updates-native repaints
bash run-gallery-macos.sh --record-preview artifacts/mac-theme-preview themes
bash run-gallery-macos.sh --record-preview artifacts/mac-sidebar-preview sidebar
bash run-gallery-macos.sh --verify-input artifacts/mac-responses responses rapid
bash run-gallery-macos.sh --verify-input artifacts/mac-outcomes outcomes
DUXEL_GALLERY_CONTINUOUS=0 bash run-gallery-macos.sh --verify-input artifacts/mac-workflows idle workflows
bash run-gallery-macos.sh --verify-panels artifacts/mac-panels
bash run-gallery-macos.sh --exercise-pages artifacts/mac-controls
bash run-gallery-macos.sh --exercise-variants artifacts/mac-variants
bash run-gallery-macos.sh --benchmark artifacts/mac-bench Button 'Windmill Hill' scroll theme glass-on glass-off 'Windpost 3D' 'macOS / Appearance'
```

Page verification checks frame submission. For input testing, choose the run that covers the behavior you want to inspect.

- `repaints` operates the switch, checkbox, radio buttons, slider and segmented control with V-Sync and repaint highlights independently on and off. In `repaints.csv`, `pixels` is the reported update area in device pixels. It includes control layers and the estimated extent of soft shadows. `draws` counts Metal draw calls. When only an overlay changes, the renderer can reuse the entire underlying canvas. A nonzero update area with zero draw calls is expected in that case. This count excludes system compositing costs and copies used for presentation. Run the pixel comparison build below separately, as it draws an additional reference frame.
- `sidebar` checks wheel input, fractional wheel deltas and thumb dragging in each theme. It saves the three shared Liquid Glass editors before focus, after focus, while editing and after focus leaves the field.
- `captions` clicks both the box and its label to check and uncheck each item in the live Gallery. It checks every press and release, compares each recorded label pixel against the pre-press frame and checks the caption or native control bounds at every display tick. ScreenCaptureKit records the window by default. To check display output instead, keep the entire window on one display and set `DUXEL_MOTION_DISPLAY=1`. Both modes save only the tested row of the Gallery window.
- `--verify-input` checks counters, selection, text composition, file dialog cancellation and YAML editing after a resize. Copy, cut and paste use a private clipboard. Use `--verify-input artifacts/mac-history history` to test the two side buttons (AppKit buttons 3 and 4) for back and forward navigation between an example and its API reference or YAML editor.
- `shared settings editor` exercises the common controls, changes themes, cancels and saves Gallery settings, reopens the Gallery screen and edits YAML. The test keeps its preferences separate from yours.
- `--record-preview <directory> themes` edits a switch label in the YAML editor and cycles through all three themes. It checks that the edited YAML and switch state survive each change. The recorder saves PNG frames of the Gallery window and logs elapsed milliseconds in `frames.tsv`.
- `--record-preview <directory> sidebar` scrolls the Liquid Glass menu down and back up, enters Korean text in `Widget.Text` and moves focus to the search field. Use `--benchmark` for timing because saving the frames can affect their spacing.
- To check four secure demo fields separately, run `--verify-input artifacts/mac-secure secure`. The probe enters synthetic text, checks that copying is blocked and compares the rendered pixels in memory after revealing, hiding and clearing the text.
- `--exercise-pages` and `--exercise-variants` cover the first viewport, additional tabs and controls below the fold. Both skip password fields, file dialogs and live holiday requests. In `events.tsv` and `variants.tsv`, `result` describes the target immediately after input. The `observation` column records additional changes, such as a popup opening. A `delivered` result alone confirms input delivery.
- `idle` suspends continuous rendering and sends three clicks after separate pauses. The log gives the time from dispatch to the next UI frame and to the observed counter update. These timings do not include physical display latency.
- `workflows` checks the local support inbox, email validation, nested card buttons, the navigation drawer and the color plane. The inbox and email demos do not contact a server. The color plane accepts a drag in an active window and ignores it in an inactive window.
- `outcomes` checks results beyond the clicked control. It changes the copy count, moves between accordion panels, retries a simulated failed send and verifies that edits survive scrolling away and back in virtual lists and grids. The send runs locally.
- `rapid` checks that releasing the pointer outside a button cancels the click. It then submits ten bursts of ten clicks without waiting for a frame between presses. The probe checks the counter after each burst and confirms it stops at 100.
- The optional `responses` group checks what happens after a gesture or click. It looks for the refresh count and busy state, the selected value, and the appearance and dismissal of dialogs and submenus. An active window must accept a completed slide to confirm. An inactive window must cancel it. The log identifies the path exercised. The refresh check temporarily resizes the Gallery window to 1,750 × 1,120 points.

The following check changes the blur on overlapping cards and drags the color slider. It renders the same commands with a partial update and a full redraw, then fails if any color channel differs. At 2× scale, pay particular attention to overlaps between cards of different sizes and to the edges of the slider track. The synchronous readback makes this run unsuitable for timing.

```bash
MTL_DEBUG_LAYER=1 DUXEL_GALLERY_CONTINUOUS=1 dotnet run \
  --project samples/Duxel.Gallery.MacOS -c Release -f net11.0 \
  -p:DuxelGalleryVerification=true -p:DuxelMacInputTests=true -p:DuxelMetalValidation=true \
  -- --exercise-variants artifacts/mac-glass 'Liquid Glass / Card' 'Liquid Glass / RangeSlider'
```

**UI FPS** counts frames processed per active second, excluding idle waits. **Metal FPS** counts [drawable presentations](https://developer.apple.com/documentation/metal/mtldrawable/presentedtime) reported by Metal per elapsed second. A dash means there is no sample yet. When [display synchronization](https://developer.apple.com/documentation/quartzcore/cametallayer/displaysyncenabled) is off, multiple presentations may occur during one monitor refresh. This counter does not measure the monitor’s refresh rate. A static screen can remain visible without new frames. **P** counts submissions. Turn off V-Sync and event-driven mode to compare throughput in the same animated scene, at the same framebuffer size and sample count. The `glass-on` and `glass-off` scenes move the same color bands behind the Frost panel with and without the effect. The benchmark uses a 1.5-second warm-up and records three seconds per scene. Set `DUXEL_BENCH_VSYNC=1` for synchronized runs.
