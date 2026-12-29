# Use Duxel Gallery

[Launch Gallery on Windows or Linux](../README.md#run-the-gallery) or [run the current source on macOS](macos.md). Try the immediate-mode GUI and the widget sets, then inspect their C# examples.

From the repository root, run `./run-gallery.ps1` on Windows, `./run-gallery-linux.ps1` on Linux or `bash run-gallery-macos.sh` on macOS. The steps below use the 0.7.6 checkout.

## Compare themes on the same controls

The **Example filter** above the search box applies to the sidebar and search results. **All themes** shows the full catalog. **Shared controls** includes common widgets, layouts and combined examples. Choose **Fluent 2**, **Material 3** or **Liquid Glass** to see just that design system’s examples.

1. With **All themes** or **Shared controls** selected, open **Widget themes** and edit the profile name and notification settings.
2. Use the three buttons above the example to compare the same controls in each design. The controls keep their values.
3. Open **Common controls → Widget.Switch → Edit YAML** and change the label on `Switch`. Switch the **Widget theme** in the editor to preview the same YAML in each design.
4. To change the sidebar and toolbar, open **Settings → Gallery theme** in the upper right and choose **Apply**. The Gallery remembers this choice across launches. Light and dark modes work independently.

Shared examples start with the Gallery theme. Open **UI composition and input → Widget transforms**, adjust a slider, then change **Widget theme** at the top of the page. Compare the buttons, checkboxes and sliders at the same values. Your preview choice leaves the sidebar and toolbar unchanged. Examples dedicated to a design keep that design. The **Example filter** above the sidebar controls which entries appear in the menu.

Expand **Common controls** to see its indented examples, from **Widget.Button** to **Widget.Text**. Collapsing the group keeps **Widget themes** and **Layout widgets** in place and leaves the current example open. With the group focused, use Left to collapse and Right to expand in a left-to-right layout.

Try the wheel and drag the sidebar scrollbar in each theme. Moving the pointer into the page directs wheel input there. In **Widget.TextField** and **Widget.Text**, select **Liquid Glass** as the widget theme and click the editor. A rounded focus ring should surround the field as you type and disappear when you click outside.

Changing the filter refreshes the results for the current query. On narrow screens, the menu stays open until you choose an example. [Select packages](widget-sets.md#choose-themes-for-an-app) · [Write a shared view in YAML](dsl.md#start-with-common-widgets)

Open **Rendering experiments** to [compare texture formats and inspect individual glyphs](texture-compression.md#compare-formats-in-the-gallery). To isolate concurrent builds, pass a distinct `-BuildId` to each source launcher, for example `./run-gallery.ps1 -BuildId review1`. The default launcher cache stays separate.

In the browser, look for the Gallery logo, name and version above the example filter. On desktop, the window title includes the version, leaving more room for the menu.

The source Gallery has ten common controls and 21 layout widgets. The design-specific pages include 60 Fluent 2, 159 Material 3 and 34 [Liquid Glass](liquid-glass.md) controls, plus the [macOS 27](macos.md) settings preview and the SweepPage transition. [Gallery navigation](../samples/Duxel.Gallery/GalleryNavigation.cs) counts registered control examples. The [Material 3 inventory](material3-coverage.md) counts 152 public AndroidX 1.5.0 component names.

Try [color selection](widget-sets.md#choosing-a-color-in-fluent-2) under **Fluent controls → Input and selection**. In **Carousel**, move the pointer away from the slides and move keyboard focus outside the carousel to allow autoplay. Switching to another window pauses the timer.

The status line shows the presentation sequence (**P**), draw calls (**D**), dynamic and staging uploads (**U**) and resident geometry cache hits (**C**). Compare **D** with shadows on and off in **Windpost 3D**. The count includes the Gallery UI. The mesh count below the scene only describes the 3D batches. If the image needs no repaint, **D** can be zero. Page verification records this as `Repainted: false` in `result.json`.

## Immediate-mode GUI

Open **Immediate-mode GUI → Windmill Hill** in the source build. Change the wind speed, switch to moonlight and pause the scene. Watch the values in the C# example below the controls. Use **Copy full page C#** for the [drawing code](../samples/Duxel.Gallery/ImmediatePage.cs), including the sails, lighting and river.

[Widgets and input](https://duxel.slogs.dev/gallery/?lang=en&page=Widgets%20and%20input) has 48 interactive examples. Type `button` or `InputDouble4` in **Find widget**. On narrow screens, use **Browse** to pick an example or step through them with **Previous** and **Next**.

In **Player status**, choose **Use potion** to increase health and the potion count. Select **Lock healing** to disable the button. Copy the C# below the preview to keep the current values.

![Windmill Hill and its live controls](images/gallery-immediate.png)

Keep state in the screen and call the controls on every frame. The style scope follows the surrounding light or dark palette. Leaving it restores the host’s style.

```csharp
using Duxel.Core;

public sealed class WindPanel : UiScreen
{
    private float _speed = 6;
    private bool _lights = true;

    public override void Render(UiImmediateContext ui)
    {
        using var style = ui.UseImmediateStyle();
        ui.SliderFloat("Wind", ref _speed, 0, 12, .5f, "0.0");
        ui.Toggle("Window lights", ref _lights);
        if (ui.Button("Reset"))
        {
            _speed = 6;
            _lights = true;
        }
    }
}
```

For the whole app, pass `UiImmediateDesign.Light` or `UiImmediateDesign.Dark` to `UiContext.SetDesign`. Use `BeginGroup` and `EndGroup` to make a vertical stack. `SameLine` places the next item beside the entire group.

## Use a widget in an app

1. Find **Button** in the menu and try the control. Open **API reference** at the top right to see how to call `Fluent.Button`, the arguments you can omit, their defaults and the callbacks. On pages using several APIs, choose one at the top.
2. Search for `activated` to find the click handler. Clear the search and select **Copy example** for a call with the relevant `using` directives. Paste it into a [file-based app](getting-started-fba.md) and connect the handler to your model.
3. Choose **Back to example** to continue where you left off. Copy a selection in CodeView or use **Copy full page C#** to inspect the implementation. Adapt Gallery helpers and project references when you move the full code to your app.
4. Where **Edit YAML** is available, open a related [live lesson](dsl.md#edit-yaml-in-the-gallery) and try the controls as you edit. See also [CodeEditor and formatted labels](widget-sets.md#code-editor-and-formatted-labels).

The mouse **Back** button or Alt+Left returns from **API reference** or **Edit YAML** to the example. The **Forward** button or Alt+Right restores the last detail view, including your filter or YAML draft. Forward also works after **Back to example**. Opening another detail replaces that forward destination.

The reference reflects the public APIs available when the Gallery was built. If you use another package version, check its signatures and default values.

| Explore | Look for |
| --- | --- |
| Controls | Form fields, buttons, toggles, dialogs, and the MenuBar example. |
| Layout | Align, SizedBox, UniformGrid, scroll views and virtual lists. |
| Graphics and documents | Image file formats and fit, SVG, Markdown, and rendering diagnostics. |

In Gallery 0.4.773 or later, open **UI composition and input → Layout examples → SplitView**. Drag the divider to resize both panes, focus it and use the left or right arrow key, or double-click to restore the initial split. See [the density and split view example](widget-sets.md) for the code and version requirements.

Use Settings to choose English, Korean, Japanese, or Simplified Chinese.

The Gallery's theme switch reveals the new colors in an expanding circle centered on the switch. To use this transition in an app, pass `new UiThemeTransition(origin)` as the second argument to `ui.RequestTheme`. The origin uses logical window-client coordinates, and the default duration is 360 ms. Calling `ui.RequestTheme(theme)` applies the theme immediately. The transition respects the host's reduced-motion setting.

## Try a complete workflow

| Example | What to try |
| --- | --- |
| [Project board](../samples/Duxel.Gallery/ProjectBoardPage.cs) · Fluent 2 | Sort the table, select a task and move its card on the board. Undo the move and check that the same task is still selected. |
| [Document library](../samples/Duxel.Gallery/DocumentLibraryPage.cs) · Material 3 | Add documents to a trip pack, write a note, check how much is left to save offline and copy the summary. |
| [Support inbox](../samples/Duxel.Gallery/SupportInboxPage.cs) · Fluent 2 | Claim a ticket, start a reply and switch tickets. Return to the draft, resolve the ticket and reopen it. [Narrow view](images/gallery-support-inbox.png) |
| [Order desk](../samples/Duxel.Gallery/OrderDeskPage.cs) · Material 3 | Fill the cart, apply a reusable cup discount, enter the pickup name and confirm the order. Copy the receipt or repeat and edit the order. [Order screen](images/gallery-order-desk.png) |
| [Moonlake](rendering.md#game-rendering-and-camera-layers) | Explore the landscape, start the eight-gate race and switch between the chart and chase camera. Replay the crossing results after the finish. |

These examples keep their data inside the Gallery. They do not send replies or charge customers.

## Try the rendering experiments

Open **Rendering APIs → Rendering experiments**. Choose **Set baseline**, change one setting, then **Copy readings**. Compare both readings with the viewport size and settings. **Copy scene code** gives you the [standalone scene](https://github.com/dimohy/Duxel.Game/tree/main/src/Duxel.Scenes). Open the page's C# tab to see how to call it.

- **Layers and caching** lets you drag three overlapping panels with 72 objects each. Click a panel to bring it forward. Reverse the order to change which panel is in front, or switch geometry retention off to see the build count rise. The `LayerCompositionScene.cs` tab contains the independent scene used by the page.
- **Camera and picking** has a draggable minimap, pointer-centered zoom, beacon selection, and a culling switch.
- **Motion and easing** gives three animation curves the same draggable target. Freeze the animation at 25%, 50% or 75% of the duration to compare their positions.
- **Sprite throughput** compares CPU time for building draw lists of up to 16,384 stars. Check the mean, median and 95th percentile over 30 pairs.
- **GPU particle simulation** lets you fill the arena, shrink it with a draggable gate, and step through the simulation.
- **Bézier curves** lets you drag one handle to change both curves. Compare the [segment count and sampled error](rendering.md#read-the-rendering-experiments) for fixed and adaptive subdivision.
- [**Texture compression**](texture-compression.md) lets you rotate the celadon sphere, inspect its normals and compare device formats. **Texture formats and mip levels** shows the texture uploaded for the current physical size.
- In [**Windpost 3D**](game.md), drag the sky to orbit the central windmill. Compare the scene with shadows, extra islands and surface normals on or off. In Duxel 0.7.3, stop the blades to compare scales. Turn the blades back on to try [**Adaptive 3D**](rendering.md#scale-3d-rendering-independently). The line below the turning scene also shows the GPU time per frame, and [**Limit to 30 FPS**](rendering.md#limit-the-frame-rate) draws the window less often.
- [**Light grid**](light-grid.md) shows a yard with lanterns. Click the ground to place one, and read how many bytes of light it sends to the GPU. Click a lantern to take it away. Changing the time of day or taking off the roof sends no light.

## Source launchers and page checks

On a Windows development machine, run `./run-gallery.ps1` for Windows or `./run-gallery-linux.ps1` for Ubuntu on WSLg. Both scripts use the checkout containing the launcher, normally the repository root on `main`. They report its commit and include local edits when checking build inputs. When the build inputs and output match, the launcher reuses the existing Windows build or Linux publish output. A changed input or missing output triggers a build and displays compiler output. Each window uses a temporary runtime copy that is removed when it closes. Use `-Verbose` to see paths and runtime diagnostics. `-SourceRoot` selects a particular checkout.

To verify a particular sequence of pages, use `./run-gallery.ps1 -VerifyPages @('Moonlake', 'Windpost 3D', 'Sprite throughput')`. On WSLg, use `./run-gallery-linux.ps1 -Managed -SampleArguments @('--verify-pages', 'artifacts/gallery-page-check', 'Moonlake', 'Windpost 3D', 'Sprite throughput')`. Use a fresh output directory for each run. The resulting `result.json` records the Vulkan presentations, content scale and text scale, and identifies the pending page if verification stops early.

### Capture localized Gallery screens

Run these commands from the repository root. Gallery opens in the requested language, captures its own pages in order, then exits. The saved language preference stays unchanged. Use a verification build for `--capture-pages` on all three platforms. The macOS launcher enables verification when you pass capture arguments. The Windows source launcher enables this automatically for `-VerifyPages`. Published packages omit these commands.

```sh
dotnet run --project samples/Duxel.Gallery -c Release -f net11.0-windows -p:DuxelGalleryVerification=true -- --capture-pages artifacts/gallery-en en "Windpost 3D" SizedBox
dotnet run --project samples/Duxel.Gallery.Linux -c Release -f net11.0 -p:DuxelGalleryVerification=true -- --capture-pages artifacts/gallery-linux-en en "개요"
bash run-gallery-macos.sh --capture-pages artifacts/gallery-mac-en en "macOS / Appearance" "Liquid Glass / Checkbox" "Moonlake (expanded)"
```

Choose a fresh folder and a language tag (`en`, `ko`, `ja` or `zh-Hans`). Page IDs stay the same across languages. The first command writes `001-en.png`, `002-en.png` and `result.json`. The JSON pairs each ID with its localized title and screenshot. For bilingual guides, capture each page twice and check the menu and controls in each image. For `Moonlake (expanded)`, the capture opens Moonlake and presses **Enlarge scene** before saving the image. Capture waits for the GPU, so measure performance in a separate run.

Captures respect the desktop text size setting. Set `DUXEL_GALLERY_CAPTURE_TEXT_SCALE=1` for a capture only when comparing desktops at 100%. `DUXEL_GALLERY_SHELL_THEME` sets the sidebar and toolbar theme. `DUXEL_GALLERY_START_THEME` sets the theme for common controls. Set both to `Liquid Glass` and leave `DUXEL_GALLERY_CAPTURE_FILTER` unset to keep the full list, or give the filter a theme name to narrow the list. You can also [capture the web Gallery](browser.md).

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
