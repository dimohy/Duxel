# Duxel version history

## 0.7.17

- [Water shaders and height queries](rendering.md#water-and-animated-meshes) use the same waves, so floating objects can follow a crest. Transparent areas of a planar reflection preserve the nearby waves in shade and at night. A separate refractive pass samples the submerged scene.
- [Indirect light](light-grid.md#reflect-light-once-in-a-small-room) can pick up a nearby wall’s color. Recompute a room or tile from the direct light when a door closes.
- Mesh instances can select separate poses from a shared joint buffer. The [browser renderer](browser.md) stores vertices without joints in 36 bytes instead of 56 and reports texture and grid memory. Vulkan reports allocations, transfers and pending releases separately.
- On .NET 11, the desktop galleries use [Duxel.Game and Duxel.Scenes 0.7.5](game.md). The .NET 8–10 galleries keep their existing game dependencies.
- The [Windows and Linux launchers](../README.md) register widget themes once. Loading the Gallery as a dependency now preserves the launching application's theme selection.
- On macOS, [right-button camera input](macos.md#game-input-and-depth) supports relative motion. Metal preserves occlusion across compatible mesh layers and skips alpha checks for opaque meshes.
- On macOS, rapidly changing text such as a frame counter reuses bitmap memory after upload.
- On fixed-rate displays, Metal uses presentation timing to adjust the number of drawables and when to acquire the next one for synchronized 3D games.
- WebGPU and WebGL 2 can release idle mesh buffers while the next UI refresh is still pending. The renderer now wakes at the earlier deadline.
- Offscreen mesh shaders receive the original triangle positions when a face is clipped. Anisotropic highlights can follow the surface grain across the clip edge.
- A Liquid Glass slider thumb returns to its resting size while the track highlight fades. In light mode the lifted thumb lets less of the accent color through. A raised switch now shows the upper edge of the neutral track a little sooner.
- Windows apps can handle control requests while minimized through `DuxelFrameOptions.SurfaceUnavailable`. On macOS, the same callback runs when you hide the app or minimize its window. Minimizing to the Stage Manager strip suspends drawing until you restore the window.

## 0.7.16

- WebGPU and WebGL 2 reuse unchanged background pixels around Liquid Glass controls. Pressing a switch redraws a smaller area while preserving the full blur and refraction of the moving thumb.
- Animating the first switch in a Liquid Glass group no longer repaints the whole group.

## 0.7.15

- In light mode on macOS, the accent on a Liquid Glass switch stays vivid briefly as you turn it off, then fades to reveal the gray track. When you drag the thumb, the tint still follows the pointer.

## 0.7.14

- The Liquid Glass slider thumb lifts and settles a little sooner. After a long drag, the highlight on the filled track lingers briefly as the thumb lands. The value still follows the pointer immediately.

## 0.7.13

- On macOS, the shadow of a pressed Liquid Glass switch follows the rounded ends of the thumb. The highlighted edge of a slider now stays closer to the rail.
- Metal keeps the switch and its label in the compositor when only the shadow reaches the next row. Pressing the switch no longer redraws the underlying canvas in this case.
- When you hold a glass button, its reflection narrows around the pointer. On macOS, Duxel stops sending caption updates once the text has returned to its resting appearance, even while the reflection fades.

## 0.7.12

- The Liquid Glass alarm example keeps the Snooze button and the stop slider in place when the minute changes. On narrow screens, both controls stay together below the clock.

## 0.7.11

- The browser uses WebAssembly SIMD for matrix transforms and bloom when available. Other hosts keep the framework operations.
- Text layout reads precomputed language tables directly. Vulkan, Material 3 and Speech read shader bytes from the assembly without reopening resource streams. Compact builds still store shaders in compressed form.

## 0.7.10

- Material 3 menu labels stay sharp after the opening animation. The menu and its shadow now share a pixel-aligned image without changing where you click.
- Changing the window size or display scale no longer leaves pieces of the previous sidebar icons or labels behind. Metal, Vulkan and the browser renderers recalculate which pixels to redraw even when a control itself has not changed.

## 0.7.9

- Moving over the theme switch's tooltip no longer opens the copy button's tooltip underneath it. Returning to the switch before the hint closes keeps it visible.
- On wide screens the Gallery uses the same toolbar height and spacing on Windows, Linux, macOS and the web. The first example stays in place when you change the Gallery theme. Material 3 switches fit in the Windows title bar and keep their full hit area.

## 0.7.8

- Liquid Glass switch labels line up with the thumb at fractional display scales. At 125% scale, the browser tests check all four toolbar labels in Chromium, Firefox and WebKit and verify that holding down V-Sync keeps its label in place.
- At some window widths, browser zoom placed a canvas edge between device pixels and blurred text. The web renderer now lays out the page on the same pixel grid it uses for drawing.

## 0.7.7

- On macOS, Liquid Glass keeps single-line switch labels at the same height when you switch between Duxel and AppKit. The Gallery now checks all four toolbar labels in both appearances and four languages.

## 0.7.6

- The Gallery keeps the selected menu item in view when you switch themes. The Liquid Glass toolbar now uses the same size and type style for all four switches and aligns the settings icon with them.
- Switches in all three themes align single-line labels with the track. Liquid Glass also centers checkbox labels, draws the full focus ring around search fields, and keeps rolling digits on the same line as values change.
- Material 3 measures single-line controls with their text style and aligns checkbox and radio button labels with the corresponding marks.
- The Gallery alarm, calendars and date pickers now use the device’s local time in the browser through `UiLocalTime.Now` and `UiLocalTime.Today`.
- The web Gallery matches desktop Hangul widths and weights more closely. The browser now measures its base font to preserve line spacing and button height in the **Widgets and input** example. Large custom text without a specified line height now scales its line with its font size. Solid and dashed text outlines on the web follow glyph boundaries, including counters.
- The browser reads the curves in the bundled Fluent icon fonts. Small controls such as the settings button retain the same stroke weight as on desktop.
- The [Mac setup guide](macos.md) covers the Metal launcher and packaging. [Desktop](gallery-navigation.md) and [web](browser.md) captures can use matching languages and themes. The YAML editor check now covers pasted Windows line endings on every desktop.

## 0.7.5

- In the Gallery's Liquid Glass theme, the **Light mode** switch in the title bar keeps its full rounded outline when you press and hold it. The thumb can expand beyond the track without moving the label or enlarging the click target.

## 0.7.4

- The [macOS Gallery](macos.md) uses AppKit, Metal and Core Text. [Liquid Glass](liquid-glass.md) includes the macOS 27 controls, appearance settings and translucent surfaces in one package. Side mouse buttons move between examples and their detail views.
- [Common controls](widget-sets.md#choose-themes-for-an-app) keep input values and callbacks when you switch between Fluent 2, Material 3 and Liquid Glass. The Gallery keeps the same navigation order and remembers a separate theme for its sidebar and toolbar.
- Shared examples such as Widget transforms start with the Gallery theme. You can change the preview theme without losing input. Type `Widget.` in the C# editor to complete a common control name.
- The Gallery filter narrows both navigation and search results. Switch the widget theme inside shared examples and YAML previews. Sidebar icons and disclosure arrows align with the first line of each heading, even when a description wraps.
- The sidebar nests destinations under the same headings in all three themes. Collapsing a group hides just its children and preserves the selected page.
- On narrow screens the web Gallery keeps the title and theme switch on one line. The switch hides its caption when space runs out and keeps keyboard focus as the window resizes.
- On Windows, scrolling long menus stays responsive after inspecting the Gallery with UI Automation. Only subscribed position and visibility changes are sent, and fully clipped rows report new bounds when they reenter the viewport. During continuous scrolling, Windows receives the latest position of each row in batches while direct queries still return the current position.
- Vulkan releases each image’s link to its rendering fence when the work completes. Reusing the same fence for a different image no longer makes scrolling wait for an unrelated frame.
- On Windows, wheel input follows the pointer position in each event, even if the last mouse move was over a different pane.
- The sidebar combines wheel input in the same direction and moves in the current frame. Reversing at either end no longer waits for each extra wheel event to be processed separately. On macOS, the Metal surface and control layers share a parent so scrolling no longer waits on changes to the control layers.
- Liquid Glass text fields show the entire rounded focus ring in the shared examples. The insertion bar follows the text height and disappears when you select text. Compare the ring with AppKit using [the focus check](macos.md).
- Liquid Glass draws controls with Duxel by default. On macOS, choose AppKit in Gallery settings or set `GlassTheme.ControlRenderer` to use live system controls where supported. The Metal presenter keeps the active control in place through mouse release and the ensuing animation.
- On macOS, clicking a Liquid Glass checkbox or its label keeps the text on the same baseline with the same typeface. A change to just the check mark or radio indicator can reuse the Metal canvas in both rendering modes.
- Liquid Glass aligns body text, headings, switch labels and segment titles with macOS 27 AppKit. On Windows, checkbox labels align with the visible indicator when display and text scaling differ.
- The Liquid Glass slider keeps the thumb, shadow and track on the same pixel grid. On a pressed switch the shadow follows the thumb across the edge of the track.
- On macOS, dragging a Liquid Glass slider all the way to its minimum or resetting it while the thumb is raised no longer interrupts Metal rendering in dark mode.
- Liquid Glass switches use the length of the press and the starting state to time the thumb’s travel. In dark mode, the reflection on a glass button finishes spreading after a short tap.
- [YAML](dsl.md#start-with-common-widgets) accepts `Column`, `TextField`, `Switch` and other common names without imports. The editor and source generator use the same lookup rules for widgets and state types.
- The optional `Duxel.App` and `Duxel.Dsl` project SDKs select the default theme at restore time. Add theme package references to offer more choices. Android builds can package Material 3 controls and resources. This version does not include an Android rendering host.
- The Metal and browser shaders blend antialiased edges in premultiplied color, preventing a bright fringe at rounded corners.
- Metal can reuse unchanged frames and redraw changed regions. With V-Sync off, the presenter takes the latest completed work while the UI continues. The Gallery reports UI processing and Metal presentation rates separately.
- Metal reserves the background texture before drawing overlapping glass cards and redraws the entire slider fill when its length changes. Both changes fix a one-level color difference between partial and full redraws at 2× scale.
- Explicit font sizes keep the same logical line height across display scales. The Material 3 refresh and parallax carousel examples now fit at 2×. A large overlay drawer limits the pixel count of its shadow without reducing the panel's size.
- Opening more options in the dismissible Material 3 drawer now keeps the example within its available height. The filter tooltip now fits beside its trigger so that Apply works even as the tooltip opens.

- 3D apps need less graphics memory in browsers. In a test that shows other meshes every three seconds, the mesh buffers took 52 MB instead of 123 MB for 16 MB of meshes in the picture. Shared buffers are smaller, large meshes have buffers of their own size, and meshes outside the picture may take 24 MB. They still rest there for up to 30 seconds, so turning the camera back does not upload them again.
- When new geometry takes the place of old geometry, for example with other vertex colors, call `MarkReplaced()` on the old one. Its [GPU copy](game.md) leaves at once instead of after 30 seconds, in browsers and with Vulkan. In a test that replaces six of 150 meshes every second, the buffers took 27 MB instead of 61 MB for 24 MB of meshes. Browsers also free the copy of geometry that the garbage collector has removed.
- A page that stops drawing also frees the meshes that have left the picture.
- Safari's engine requests the program, the assets and the font data [once instead of twice](browser.md#host-a-c-screen) on a first visit. It also takes every script from the new version after an update. Before, a tab that was open during an update could load old scripts with the new program and fail to start.
- When a page stops after an error, the console shows the message in Safari too, and the restart button is easier to tap. A graphics device that is lost with the reason `destroyed` now restarts the page instead of leaving a frozen picture.

## 0.7.3

- Browsers on NVIDIA graphics no longer show a faint diagonal line where a gradient, a rectangle or an image is drawn directly over one with the same corners. **Light grid** in the web Gallery had such a line in its sky. The shapes and colors stay the same.
- With WebGPU, `AddSpriteQuadInstances` folds a quad that is not a parallelogram along the line from A to C, as the other renderers do.

## 0.7.2

- A [light grid](light-grid.md) lights 3D worlds with lamps, rooms and the visible sky. Your app fills cells around the viewer. Vulkan, WebGPU and WebGL 2 read them for every lit pixel. A new lamp sends only the cells around it, and dusk or weather changes a few settings of the frame, so no mesh needs new vertex colors. With Vulkan at 1920 × 1080, a grid adds 0.04 to 0.08 ms of GPU time per frame on a GeForce RTX 5070 Ti Laptop and 0.2 to 0.35 ms on integrated Intel graphics. Scenes without a grid look exactly as before. **Light grid** in the Gallery lets you place lanterns in a yard and change the time of day.

## 0.7.1

- 3D scenes need less GPU time on Windows and Linux. Solid meshes are drawn without blending, the shadow map reads only positions, and the values of a camera are sent once per frame. A small test scene took 0.8 ms of GPU time per frame on integrated Intel graphics instead of 2.3 ms, and 0.08 ms on a GeForce RTX 5070 Ti Laptop instead of 0.11 ms. The pictures stay the same.
- Browsers draw 3D scenes with less work too. The shadow map, the scene and its effects take two render passes instead of three or four, and solid meshes need no blending. With WebGPU on integrated Intel graphics, a village scene at 1080p took 4.7 ms of GPU time per frame instead of 8.2 ms. With WebGL 2, meshes share buffers and the instances of a scene are uploaded once, which saves CPU time.
- [Mesh instances](game.md) can go to the camera's picture, to the shadow map or to both. `UiMeshGeometry.Wrap` uses new vertex and index arrays without a copy. Meshes stay in GPU memory for up to 30 seconds after they leave the picture, so turning the camera back does not upload them again. When all meshes together take more than 256 MB, or less on small graphics adapters, the ones that have rested longest go first. If the video memory that the CPU can write is full, new buffers use ordinary memory instead of closing the app.
- [A frame-rate target](rendering.md#limit-the-frame-rate) limits how often a window is drawn while its content keeps changing. On a 144 Hz display, a target of 60 halves the number of frames and keeps them evenly spaced. **Windpost 3D** in the Gallery has a switch for 30 FPS and shows the GPU time per frame.
- Widget animations on Windows run at about 57 frames per second on every graphics adapter. With integrated Intel graphics, the system timer had limited them to 32.
- Timed animations keep their rate in browsers. On a 60 Hz display, one that asks for 60 steps a second now gets 60 instead of about 53, and one that asks for 30 gets 30 instead of 20. The page also draws fewer frames in which nothing has changed.
- A swipe that starts while a drawer is still sliding in now scrolls the drawer's content. Before, the movement of the drawer below the finger counted as a sideways drag, and the swipe did nothing.
- While the display sleeps, a Windows app that draws continuously no longer runs as fast as it can. The same applies to Linux displays that do not make an app wait, such as the one in WSL.
- `UiRelief` casts paper shadows 3 to 25 times as fast. `UiBloom` uses about half the CPU time. Both give the same pixels as before.
- Browser apps start sooner. The [published page](browser.md) requests all files of the start at once instead of finding them one after another. In a simulated phone with a slow connection, the Gallery started in 8.1 seconds instead of 9.2. The native program also contains smaller functions, so the browser compiles it with less CPU time.

## 0.7.0

- Adaptive `[UiFluentIcon]` icons use the 16 px drawing in boxes up to 16 px. The magnifier in a small search box keeps an even outline. Icons without a 16 px drawing still use the 20 px one.
- The browser host [recovers from errors](browser.md#recover-from-errors). After an isolated frame or graphics error it repaints and continues. If the graphics device is lost or errors persist, the page reloads. After two automatic reloads within ten minutes it shows a restart button.
- Pointer moves that arrive between frames while no button is held now update the UI once, at the final position. Each click, key and wheel step keeps its own position. Set `DuxelAppOptions.CoalesceHoverMoves` to `false` if a screen needs every hover position, such as a canvas that draws a hover trail. Custom hosts set the same property on `UiContext`.
- On Windows, labels and text fields that need new glyphs in the same frame share the loaded fonts. Pages with many new labels and typing in a `Fluent.Textarea` take less CPU time.
- With a screen reader or other accessibility client connected, scrolling a code editor, text area or Markdown editor reuses the text geometry.
- The built-in multiline input measures only the edited lines to find its horizontal scroll range. Idle frames no longer measure the whole document.
- Typing in a code editor recalculates only the lines that change. Unchanged tokens and line layouts are reused, and character positions for accessibility clients are calculated when a client asks for them. In a 4,000-line C# file on Windows, one keystroke used about one quarter of the CPU time and one third of the memory allocations it used before.
- Typing in a wrapped text area measures only the rows that change, including while a Korean syllable is being composed. In a `Fluent.Textarea` with about 5,600 characters on Windows, one keystroke used about 17 ms of CPU time and now uses about 3 ms. The time no longer grows with the length of the text.
- Idle frames no longer search the text cache for unused entries while none can expire. A page with 400 different button labels on Windows uses about 25% less CPU time for each redrawn frame. Unused text still leaves the cache at the same time as before.
- The Vulkan renderer no longer scans the commands and shapes of unchanged retained layers in every frame. In a CPU-only test, preparing 100 layers with 500 commands each took about 4 µs per frame instead of about 90 µs. Preparing 1,200 layers with 8 commands each took about 40% less time.
- The browser's WebGPU renderer keeps the uploaded geometry of each unchanged layer. Adding or removing something that is drawn before those layers no longer sends all of them to the GPU again. Buffers of hidden layers are reused by later ones, and buffers that nothing uses are released.
- The WebGL 2 renderer also keeps the uploaded geometry of each unchanged layer, as WebGPU does. A frame that repaints only part of the page no longer uploads lists outside that part.
- The WebGL 2 renderer checks for graphics errors with a timer instead of waiting for the GPU process after every V-Sync frame. An error is found within 250 ms.
- WebGPU paint groups and shader brushes that change in every frame draw into their existing textures instead of creating new ones.
- The Vulkan renderer collects many small geometry uploads in one submission. In a test with 300 small layers, 301 submissions became 3. Frames with changed layers no longer wait for the copy to finish when the GPU uses one queue for uploads and drawing.
- Pipelines for compiled 3D layers are created when a scene first needs them.
- Undo history in text fields and editors stores what each edit changed instead of a copy of the whole text. After 500 edits of a 230,000-character document it held about 0.5 MB instead of 220 MB. Undo and redo restore the same text as before.
- Rounded and filled rectangles that lie completely outside their clip are no longer sent to the renderer.
- `MarkdownViewerWidget` splits its text into words once for each source text instead of in every frame.
- Animated images shown with `AnimatedUiImagePlayer` request the next frame when it is due, so they keep playing while there is no input.
- In a code editor, an emoji directly after a backslash inside a string keeps one color instead of being split.
- With V-Sync on, Windows apps skip the GPU submission and presentation of a frame that looks the same as the last one, and wait for the next display refresh instead. An app that kept redrawing an unchanged page of buttons at 144 Hz used about one third of the CPU cycles. Changed frames keep the display's pace, and the first change after an idle period no longer waits for an extra refresh.
- With V-Sync on, Linux apps that keep redrawing an unchanged page now wait for the display's refresh interval between frames. A test page drew about 10,000 times a second and used more than one CPU core. It now draws about 60 times a second on a 60 Hz display and uses about 2% of one core. The interval comes from the RandR extension, with 60 Hz as the fallback.
- Moving or fading cached layers reuses their draw commands, which reduces garbage collection.
- `Duxel.Dsl` and the Gallery use YamlDotNet 18.1.2, which fixes [CVE-2026-142212](https://github.com/advisories/GHSA-r5w3-c3gf-w53h). Duxel views reject YAML anchors and aliases, so they did not reach the affected code.
- The .NET 11 Gallery uses Duxel.Game and Duxel.Scenes 0.7.0.
- In a view file, unindented text inside an open `{` or `[` now reports an error at that text. The YAML playground shows the same message and keeps the last valid preview.

## 0.6.5

- In `CodeView` and `CodeEditor`, press **Shift+Down** on the final row of the document to extend the selection through the final character. This also works when a long line wraps. **Down** alone still clears the selection.

## 0.6.4

- [Local dictation](speech.md) better distinguishes a ringing clap from a brief reply. When a long sound produces a sparse or repetitive draft, the recognizer checks the letters again with a different start time.
- The .NET 11 Gallery uses Duxel.Game and Duxel.Scenes 0.6.2.

## 0.6.3

- The [browser renderers](browser.md) apply camera transforms, viewport clips, stacking order and opacity to retained layers. Panning and zooming keep markers inside the preview. Reordering a cached panel also updates picking.
- [Mesh materials](texture-compression.md) use normal and surface maps in WebGPU and WebGL 2. The Gallery reports the active format, can sample supported TSNC models and switches to ASTC, paired EAC or decoded maps on other hardware.
- Load [KTX 2 textures](texture-compression.md#select-one-ktx-2-variant-and-mip-level) in BC, ASTC or ETC2/EAC formats. The Gallery compares GPU uploads by physical display size. The web host fetches a compatible asset on demand and refreshes the readings when idle.
- Adjust [3D resolution](rendering.md#scale-3d-rendering-independently) manually or from frame timings. Windpost 3D keeps controls and text at full resolution. Compare color pixels, GPU render time and target memory separately.
- The Windows DirectWrite backend reuses pixel buffers for single lines, including mixed scripts and changing numbers. Live counters keep their original glyphs and update cadence with fewer allocations.
- When a changing label fills the text cache, Duxel can replace one or two old entries without sorting the full cache. Visible labels and text used by cached layers remain available.
- [Local dictation](speech.md) checks for voiced speech before inference, rejects unreliable drafts and rescores individual syllables in Korean alphabet recitations.
- The .NET 11 Gallery uses Duxel.Game and Duxel.Scenes 0.6.1.

## 0.6.2

- WebGPU and WebGL 2 use the text color to select a Canvas antialiasing mask. Dark text on light backgrounds has finer edges. Changes in opacity reuse the same mask.
- Windows Vulkan apps use DirectWrite gamma and contrast settings when blending text. This applies to both .NET and NativeAOT builds.
- Explore 48 interactive examples in [Widgets and input](gallery-navigation.md#immediate-mode-gui). Search by widget name or API and copy C# with the values you changed.
- Single-line controls such as buttons, checkboxes, inputs and sliders center the visible glyphs vertically. The caret and IME underline retain a stable line position.
- Numeric fields keep separate drafts per widget. Multi-component fields, sliders and drag controls wrap when their row runs out of space.

## 0.6.1

- Compare [texture compression and font atlases](texture-compression.md) in the Gallery. Turn a textured sphere, measure a whole frame on a supported GPU and inspect individual glyphs. The examples include their assets.
- Use `UiFontAtlasBuilder.MeasureCachePixels` to compare the in-memory pixel buffer with the lossless cache payload. `UiRelief.Shade` adds depth-based shadows to layered offscreen surfaces.
- The .NET 11 Gallery uses Duxel.Game and Duxel.Scenes 0.6.0.

## 0.6.0

- [Load compressed textures and mesh materials](texture-compression.md) on Vulkan. Upload BC1, BC5 or BC7 blocks, prepare ordinary maps, or open compatible Intel TSNC v2 bundles. The default conversion trades a small loss of detail for fast sampling. Inline decoding uses less GPU texture memory on the reference assets.
- Duxel apps trim unused TrueType atlas rows and store grayscale glyphs in one channel. The disk cache packs sparse RGBA atlases losslessly, preserving subpixel coverage. Inspect the atlas format before reading raw bytes.

## 0.5.11

- [Duxel.Speech](speech.md) transcribes short English or Korean utterances locally. Vulkan and WebGPU share the same compute kernels. Browsers without WebGPU run a small SIMD WebAssembly worker. Apps download the selected model separately.

## 0.5.10

- Supply `game.arrow.cur`, `game.hand.cur` and `game.text.cur` next to `game.ico` to customize the Windows cursor for that window. The host releases each loaded cursor when the window closes.
- The .NET 11 Gallery now loads Duxel.Game and Duxel.Scenes 0.5.3. The joint NuGet preflight checks both projects' dependency versions and the source commit in every package.

- [Draw without a window](offscreen.md) using RGBA and depth buffers, animated meshes, custom materials, shadows and row-based transitions. Text backends can check glyph coverage before a long render.
- Enlarge backgrounds in linear light without tinting transparent edges. Fixed missing pixels when one camera-facing layer moves over another at the same depth.
- Web apps leave history navigation, address bar shortcuts and zoom gestures to the browser. Mouse back and forward buttons no longer capture the pointer on the canvas.

## 0.5.9

- [Duxel.LiquidGlass](liquid-glass.md) is now on NuGet. Try its 20 widgets and page transition in 76 Gallery examples.

- The web Gallery shows its logo, name and version above the theme selector. Desktop windows keep the title in the title bar.
- Fixed the opaque blue disk around the crescent in Windmill Hill, both on the homepage and in the Gallery. On narrow screens the clock leaves room for the sun and moon, even during loading.

## 0.5.8 (development build)

- WebGPU and WebGL 2 start compiling the wave shader after drawing the page that hosts a Liquid Glass transition. This reduces the pause on the first sweep. Reduced motion skips this work.

## 0.5.7 (development build)

- Fixed a hard edge under Liquid Glass buttons in the Gallery YAML preview. Shadows now fade through the padding around a row or column. The scroll viewport still clips content at its edge.
- Matched the shadow brightness of buttons and other glass surfaces to the reference during a press and after an action succeeds.

## 0.5.6 (development build)

- Kept white labels and icons legible while a tinted action button expands. Connected the two strokes of check marks as they animate.
- Limited repaints to the regions that change, including separate regions on opposite sides of a glass surface.

- Added [Duxel.LiquidGlass](liquid-glass.md) as an optional package with 20 widgets and a SweepPage transition. The source Gallery has 76 interactive examples.
- Choose a theme above the Gallery search box. The window title shows the version, and the theme list shows widget counts.
- Fixed cropped edges and overlapping text, icons and carets. Menus can reopen during their closing animation and restore keyboard focus to the trigger.
- Duxel.Core distinguishes pointer input from keyboard navigation and supports reversing a transition in progress. Glass and wave effects run on Vulkan, WebGPU and WebGL 2.

## 0.5.2

- Opening the mobile drawer draws just the visible navigation labels. Scrolling updates the accessibility tree with less work on desktop and mobile.
- Swipe in CodeView or CodeEdit to scroll with momentum. Touch again to stop, or hold to select a word.
- The web magnifier shows the text as you adjust a selection. On release, Copy and Select all appear next to the visible selection.
- CodeView and CodeEditor selection fills meet across lines, including empty and wrapped rows. Right-click CodeEditor for Cut, Copy, Paste and Select All as applicable to the selection and clipboard.
- The Gallery and runtime packages omit test commands and inspection exports. Use a [verification build](browser.md) for browser interaction tests.

## 0.5.1

- WebGPU keeps Moonlake inside its viewport when you scroll. Both browser renderers draw adjoining solid tiles without fading their shared edges.
- In CodeView and CodeEditor, switching to a mouse dismisses touch handles and the editing toolbar while preserving the selected text.
- The [web renderer](browser.md) batches 2D drawing commands. WebGPU reuses unchanged layer buffers. Turning off V-Sync allows continuous drawing without a timer between frames.
- Dark Fluent tooltips keep their background color in the browser. Hover over the Gallery FPS counter for measurement instructions.
- The Gallery uses Duxel 0.5.1 with Duxel.Game and Duxel.Scenes 0.5.0 on .NET 11.

## 0.5.0

- The [web Gallery](https://duxel.slogs.dev/gallery/?lang=en) runs C# compiled to WebAssembly with CoreCLR NativeAOT. It tries WebGPU first and uses WebGL 2 if initialization fails.
- Swipe to read code, or hold a word to select and copy it. Open the navigation menu to switch examples on a narrow screen.
- Install the [browser host](browser.md) from NuGet. The shared libraries and desktop hosts still support .NET 8–11. [Duxel.Game 0.5.0](game.md) uses .NET 11.
- The Vulkan renderer skips redundant pipeline and texture bindings across consecutive mesh draws.

## 0.4.790

- Explore widgets, the immediate-mode GUI and 3D scenes in the [web Gallery](https://duxel.slogs.dev/gallery/?lang=en). It uses WebGPU first and falls back to WebGL 2 if initialization fails.
- See the [browser guide](browser.md) for offline HTML and web hosting. The [GitHub release](https://github.com/dimohy/Duxel/releases/tag/v0.4.790) includes the Windows Gallery and a local package feed.

## 0.4.786

- Duxel now builds draw lists through a shared path, skips empty primitive buffers and stops looking for retained batches once the cache is full. The remaining layers keep their original order. [Frame time and memory](rendering.md#frame-time-and-memory) compares 0.4.785 and 0.4.786 in the Gallery and CPU benchmarks.
- The Vulkan renderer releases its temporary pipeline cache buffer as soon as the driver has read it. The accessibility tree creates snapshots for publication and events on demand.
- Fixed missing rectangles when merging channels, opacity leaking into the next rectangle and the loss of channels containing only callbacks. [The Windows x64 Gallery](https://github.com/dimohy/Duxel/tree/v0.4.786/samples/Duxel.Gallery) and the [Linux Gallery](../README.md#linux--bash) still use Duxel.Game and Duxel.Scenes 0.4.783.

## 0.4.785

- Custom controls can use [`ButtonAt` and `InkCenter`](widget-sets.md#custom-buttons-at-fixed-coordinates) to handle input and center visible text within a rectangle. Existing `Center` alignment keeps its line metrics.
- [Game Studio](game.md#edit-a-scene) uses both features for its toolbar and tabs. The [Windows x64 Gallery](https://github.com/dimohy/Duxel/tree/v0.4.785/samples/Duxel.Gallery) and Linux Gallery still use Duxel.Game and Duxel.Scenes 0.4.783.

## 0.4.784

- [Gallery for Windows x64](https://github.com/dimohy/Duxel/tree/v0.4.784/samples/Duxel.Gallery) and Gallery for Linux now collect [frame counters](gallery-navigation.md) without diagnostic logging. The draw count includes ordinary UI draws as well as the extra passes in Windpost 3D.
- Both galleries continue to use Duxel.Game and Duxel.Scenes 0.4.783.

## 0.4.783

- In [Gallery for Windows x64](https://github.com/dimohy/Duxel/tree/v0.4.783/samples/Duxel.Gallery) and Gallery for Linux, toggle real-time shadows, point lighting and post-processing in [Windpost 3D](game.md). Try GPU instancing in Sprite throughput.
- `SubmitMesh` reuses per-frame buffers. For [2D rendering](rendering.md), reuse static layers across camera moves and draw sprites and particles on the GPU.
- [Duxel.GameStudio](https://github.com/dimohy/Duxel.Game/blob/main/docs/studio.md) adds editable effects, performance graphs and a new app icon.

## 0.4.782

- [The Windows x64 Gallery](https://github.com/dimohy/Duxel/tree/v0.4.782/samples/Duxel.Gallery) and the Linux Gallery both use [Duxel.Game](https://github.com/dimohy/Duxel.Game) and Duxel.Scenes. Play the Moonlake race or orbit the windmill in [Windpost 3D](game.md).
- Draw instanced and skinned meshes with depth testing inside a UI layer. Request a capture of an app frame through `DuxelFrameCapture`.
- Moving the mouse through a menu highlights the item under the pointer. Keyboard navigation shows the focus outline.

## 0.4.780

- [The Windows x64 Gallery](https://github.com/dimohy/Duxel/tree/v0.4.780/samples/Duxel.Gallery) shipped as a trimmed NativeAOT ZIP. It needs a Vulkan driver and runs without a separate .NET installation.
- Search the [widget API reference](gallery-navigation.md), copy a call and use the mouse back and forward buttons to revisit your search or YAML draft. Clearing a search now refreshes the scroll extent without closing the Gallery.
- Edit [27 live YAML lessons](dsl.md#edit-yaml-in-the-gallery) and interact with the preview. [CodeEditor](widget-sets.md) highlights C# and YAML, completes names with Ctrl+Space and shows the active C# parameter.
- Fluent 2 adds color and swatch pickers, information buttons and guided popovers. Popovers can switch sides or extend beyond the parent window on Windows. Inline code and Markdown labels support emphasis and color.
- Try the support inbox, order desk, expanded project board and document library, or switch views in the Moonlake regatta. [Rendering experiments](rendering.md) include editable controls, measurements and example code.

## 0.4.774

- Duxel code is now distributed under the [Apache License, Version 2.0](../LICENSE). The [NOTICE](../NOTICE) identifies dimohy as the copyright holder. Earlier releases and third-party components retain their respective licenses.
- All eight NuGet packages include `LICENSE` and `NOTICE`. Apps using `Duxel.App` receive `Duxel.LICENSE.txt` and `Duxel.NOTICE.txt` in build and publish output.

## 0.4.773

- [Standard and Compact Fluent 2 density](widget-sets.md#fluent-2-density-and-resizable-panes) coordinate toolbar, input, list and window spacing. Toolbars also support a gap between icon buttons.
- Try **UI composition and input → Layout examples → SplitView** in the Gallery. Drag a divider, move it with the arrow keys or double-click to restore the initial split. Use `ui.Splitter` for custom drawing.
- Read the host theme with `ui.SystemColorScheme` and handle Escape in a search box.
- The `Duxel.Fluent2` package includes icon metadata for the source generator. App-provided mappings take precedence for each icon face.

## 0.4.772

- Checked styles and interactions for [152 components](material3-coverage.md) in AndroidX Compose Material 3 1.5.0. All four expanded search bars accept queries from the search key on the Windows touch keyboard.
- Text-only buttons use less memory by storing icon data only when supplied.
- The `DropdownMenuTrailingIcon` example compares standard and precision pointer sizes. Date inputs announce the expected format only once for invalid dates.
- Mixed-direction text keeps punctuation and numbers in context. Carets in right-to-left editors account for spaces at the end of a line.
- Selecting a read-only dropdown option through accessibility now closes the list. Choosing a label longer than the query in an editable dropdown no longer throws an exception.
- Fluent 2 and Material 3 share the [YAML compiler](dsl.md). Replace `Duxel.FluentDsl` with `Duxel.Dsl` and reference the widget packages you use at the same version. Existing `.duxel` views continue to work.

## 0.4.349

- Fluent 2 and Material 3 ship as separate, optional NuGet packages. Upgrade apps using Fluent controls by adding a `Duxel.Fluent2` reference. The YAML compiler uses the widget sets the app references.
- The Windows and Linux galleries include Material 3 controls, a combined filters example, and C# and YAML examples. The support list tracks coverage against AndroidX Compose Material 3 1.5.0.
- Windows Gallery handles the RichTooltip example's width constraints during hover and activation.
- Navigation drawer sheets support custom colors, corners, borders, and window insets. Dismissible drawers let the user drag the sheet and page together. Scrims with no action leave the underlying controls interactive.
- The GitHub tag, the Gallery display, and all eight NuGet packages use version 0.4.349.

## 0.4.4

- Gallery prepares its first frame alongside Vulkan startup. On eligible Vulkan 1.4 devices, startup textures use core host image copy.
- Duxel reuses swapchain damage history, skips empty Vulkan color passes, and reduces repeated text and geometry work. Camera and layer drags coalesce pointer movement before rendering.
- Gallery adds interactive examples for camera movement and picking, layer composition, rendering throughput, motion curves, sprites, and particles. Source examples show the active display language.
- The Windows and Linux source launchers reuse builds when the inputs are unchanged. Gallery and runtime packages ship .NET 8, 9, 10, and 11 assets.
- Fluent DSL preview `0.4.4-fluentdsl.1` selects Windows and Linux hosts at version 0.4.4 or later, below 0.5.0.

## 0.4.3

- Duxel negotiates the highest Vulkan API version supported by the loader and a suitable GPU, up to 1.4. It uses core dynamic rendering from 1.3 and can pass default graphics shaders directly to pipeline creation through core `maintenance5` on 1.4.
- Vulkan 1.2 devices can use the dynamic rendering extension when available or the core render-pass API otherwise.
- Fluent DSL preview `0.4.3-fluentdsl.1` uses the 0.4.3 Windows and Linux hosts or later versions below 0.5.0.

## 0.4.0

- Duxel Gallery for Windows and Linux has platform-specific NuGet launchers and browsable Fluent 2, graphics, layout, and document examples.
- `Fluent.Text` accepts a `Text` style selector. Gallery includes richer image-format and fit examples, a dedicated SizedBox page, and Align examples covering all nine positions.
- Gallery CodeView supports selection and a localized context menu. The menu offers Copy for a selection and Select All for unselected text.
- `Duxel.App`, `Duxel.Windows.App`, and `Duxel.Linux.App` ship .NET 8, 9, and 10 assets. Gallery uses .NET 11.

[Current documentation](README.md) · [Korean history](version-history.ko.md)
