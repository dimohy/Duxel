# Use Duxel Gallery

[Launch Gallery on Windows or Linux](../README.md#run-the-gallery). The Gallery runs actual Duxel widgets and shows C# examples for Fluent 2 and Material 3.

Gallery 0.4.772 displays 56 Fluent 2 widgets and 159 Material 3 widgets. [Gallery navigation](../samples/Duxel.Gallery/GalleryNavigation.cs) counts registered widget examples. The [Material 3 inventory](material3-coverage.md) counts 152 public AndroidX 1.5.0 component names.

1. Choose a component from the navigation. Try variants and states directly in the example.
2. Select code in CodeView and copy it. You can also open the context menu to select all.
3. Paste the widget into a [file-based app](getting-started-fba.md) and keep the platform host from the app.

| Explore | Look for |
| --- | --- |
| Controls | Form fields, buttons, toggles, dialogs, and the MenuBar example. |
| Layout | Align, SizedBox, UniformGrid, scroll views and virtual lists. |
| Graphics and documents | Image file formats and fit, SVG, Markdown, and rendering diagnostics. |

In the Gallery built from source, open **UI composition and input → Layout examples → SplitView**. Drag the divider to resize both panes, focus it and use the left or right arrow key, or double-click to restore the initial split. See [the density and split view example](widget-sets.md) for the code and version requirements.

Use Settings to choose English, Korean, Japanese, or Simplified Chinese.

The Gallery's theme switch reveals the new colors in an expanding circle centered on the switch. To use this transition in an app, pass `new UiThemeTransition(origin)` as the second argument to `ui.RequestTheme`. The origin uses logical window-client coordinates, and the default duration is 360 ms. Calling `ui.RequestTheme(theme)` applies the theme immediately. The transition respects the host's reduced-motion setting.

## Try the rendering experiments

Open **Rendering APIs → Rendering experiments**. Each scene shows the APIs it uses and the matching C# source.

- **Layers and caching** lets you drag three overlapping panels with 72 objects each. Click a panel to bring it forward. Reverse the order to change which panel is in front, or switch geometry retention off to see the build count rise. The `LayerCompositionScene.cs` tab contains the independent scene used by the page.
- **Camera and picking** has a draggable minimap, pointer-centered zoom, beacon selection, and a culling switch.
- **Motion and easing** gives three animation curves the same draggable target. Slow motion makes the difference in their timing easier to see.
- **Sprite throughput** compares two draw-list APIs on up to 16,384 stars and shows their CPU times.
- **GPU particle simulation** lets you fill the arena, shrink it with a draggable gate, and step through the simulation.

## Source launchers and page checks

On a Windows development machine, run `./run-gallery.ps1` for Windows or `./run-gallery-linux.ps1` for Ubuntu on WSLg. Both scripts use the checkout containing the launcher, normally the repository root on `main`. They report its commit and include local edits when checking build inputs. When the build inputs and output match, the launcher reuses the existing Windows build or Linux publish output. A changed input or missing output triggers a build and displays compiler output. Each window uses a temporary runtime copy that is removed when it closes. Use `-Verbose` to see paths and runtime diagnostics. `-SourceRoot` selects a particular checkout.

To verify a particular sequence of pages, use `./run-gallery.ps1 -VerifyPages @('Moonlake', 'Sprite throughput')`. On WSLg, use `./run-gallery-linux.ps1 -Managed -SampleArguments @('--verify-pages', 'artifacts/gallery-page-check', 'Moonlake', 'Sprite throughput')`. Use a fresh output directory for each run. The resulting `result.json` records the Vulkan presentations, content scale and text scale, and identifies the pending page if verification stops early.

When the default Linux Gallery runs on WSLg, it uses the installed Windows fonts and accessibility text size if the Windows files and interop are available. WSLg controls the window scale for each monitor.

For throughput measurements, set `DUXEL_GALLERY_CONTINUOUS=1` to start with event-driven mode off. You can also switch it off in the Gallery toolbar. Set `DUXEL_VK_PRESENT_REUSE=0` when measuring a new Vulkan presentation on every frame, including frames with identical content.

## Select a .NET runtime

The source Gallery supports .NET 8, 9, 10, and 11. Build from the repository using the SDK in `global.json` and install the runtime you select below. Replace the `8` in either command with `9`, `10`, or `11`.

~~~powershell
dotnet run --project samples/Duxel.Gallery -f net8.0-windows
~~~

~~~bash
dotnet run --project samples/Duxel.Gallery.Linux -f net8.0
~~~

## Try the desktop menu bar

Open **Fluent controls → Actions and navigation → MenuBar** in the source Gallery. Open File, then move the pointer to Edit. With the menu bar focused, use Left and Right to switch menus, Down to open one, and Escape to return to its trigger. The example also includes a cascading submenu, a divider, a disabled action, and a checkbox. Copy its C# or try the [Notepad app](fba-run-samples.md#notepad).

[Runnable examples](fba-run-samples.md) · [한국어](gallery-navigation.ko.md)
