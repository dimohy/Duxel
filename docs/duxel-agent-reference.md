# Build a Duxel app with an AI assistant

[한국어](duxel-agent-reference.ko.md) · [Raw index](https://raw.githubusercontent.com/dimohy/Duxel/main/llms.txt) · [Repository instructions](../AGENTS.md)

## Match the app version first

1. Read the app's `#:package` directives, `PackageReference` entries or project references. For floating versions, inspect the restored `project.assets.json`. Note the target framework, Windows, Linux, macOS or browser host, widget set and whether the UI uses YAML, C# or both.
2. For **NuGet 0.7.17**, check signatures at the repository commit in the package’s .nuspec file. When building from source, check the local files and [build properties](../Directory.Build.props).
3. For a web-only lookup, take the repository-relative path from the table below and append it to `https://raw.githubusercontent.com/dimohy/Duxel/main/`. For example, [read the actual button overloads](https://raw.githubusercontent.com/dimohy/Duxel/main/src/Duxel.Material3/Buttons.cs). If a path is absent at an older tag, search that tag for the symbol. For a specific version, replace main with the commit hash.

## Pick a starting point

| Task | Read together | Check |
| --- | --- | --- |
| Shared controls and layout (0.7.6 source) | [Packages](widget-sets.md) · [YAML](dsl.md#start-with-common-widgets) · [Widget](../src/Duxel.Core/Widget.cs) · [Example](../tests/Fixtures/WidgetThemes/Profile.duxel) | Use `Widget` and `Dux` in C#. Use short names in YAML. Inspect `Widget.Themes` for the app's available themes. |
| Run on a Mac | [Setup](macos.md) · [Launcher](../run-gallery-macos.sh) · [AppKit host](../src/Duxel.MacOS.App/DuxelMacApp.cs) | Run `bash run-gallery-macos.sh`. Metal renders the screen. Liquid Glass supplies the default widget styles. |
| Try an immediate-mode widget | [Widgets and input](gallery-navigation.md#immediate-mode-gui) · [Example catalog](../samples/Duxel.Gallery/Immediate/SampleScreen.cs) | Find an API, change its value and compare the C# below the preview. |
| Look up a call | [API guide](gallery-navigation.md#use-a-widget-in-an-app) and [reference generator](../samples/Duxel.Gallery.ReferenceGenerator/GalleryReferenceGenerator.cs) | Check each overload, its defaults and the package version. |
| Edit code | [CodeEditor](../src/Duxel.Core/UiCodeEditor.cs), [C# parameter help](../src/Duxel.Core/UiCSharpCall.cs) and [YAML suggestions](../samples/Duxel.Gallery/GalleryYamlCompletions.cs) | Check keyboard actions and the [live preview](dsl.md#edit-yaml-in-the-gallery). |
| Reuse a scene | [Measurements](rendering.md#read-the-rendering-experiments) and [standalone scenes](https://github.com/dimohy/Duxel.Game/tree/main/src/Duxel.Scenes) | Copy the host setup as well as the drawing code. |
| Select textures and scale 3D | [KTX 2 levels](texture-compression.md#select-one-ktx-2-variant-and-mip-level) · [3D resolution](rendering.md#scale-3d-rendering-independently) | The 0.7.3 [texture sample](../samples/Shared/PortableTexture.cs) checks device support and physical size. [Windpost](../samples/Duxel.Gallery/WindpostPage.cs) scales the 3D scene independently of the UI. |
| Limit the frame rate | [Frame-rate target](rendering.md#limit-the-frame-rate) · [Windpost page](../samples/Duxel.Gallery/WindpostPage.cs) | Available from 0.7.1. Give [UiDynamicResolution](../src/Duxel.Core/UiDynamicResolution.cs) the same target when you use both. |
| Light a 3D world | [Light grid](light-grid.md) · [Lantern yard](../samples/Shared/LanternYard.cs) | Available from 0.7.2. Fill the cells that [UiLightGrid](../src/Duxel.Core/UiLightGrid.cs) reports, then set `UiLayer3D.LightGrid`. `MeshBatch` supports it from Duxel.Game 0.7.3. |
| Add a Fluent 2 input | [Quick Note YAML](../samples/fba/fluent_dsl_quickstart/QuickNote.duxel) and [app.cs](../samples/fba/fluent_dsl_quickstart/app.cs) | `bind: Note` supplies editable state. `read: Status` displays the value set by `onPreview`. |
| Add a second YAML screen | [Multi-screen entry](../samples/fba/fluent_dsl/app.cs), [views](../samples/fba/fluent_dsl/Views) and [actions](../samples/fba/fluent_dsl/Actions) | Follow the entry file's `DuxelViewFiles` and `#:include` paths. |
| Build a Material 3 screen | [Filters YAML](../samples/Duxel.Material3.Sample/MaterialFilters.duxel), [Program.cs](../samples/Duxel.Material3.Sample/Program.cs) and [project](../samples/Duxel.Material3.Sample/Duxel.Material3.Sample.csproj) | Check theme, event handlers and custom widgets before extracting a fragment. |
| Write C# without YAML | [Current package example](getting-started-fba.md) and [host files](../samples/fba/Host) | Include the correct host and [widget package](widget-sets.md). A copied Gallery fragment may rely on local helpers. |
| Follow the system theme | [Host preference](../src/Duxel.Core/UiImmediateContext.cs) · [Circular transition tests](../tests/Duxel.Graphics.Tests/ThemeTransitionRenderingTests.cs) | In 0.7.3, track `ui.SystemColorScheme` separately from the chosen mode. Start the reveal at the button center when the colors change. |
| Resize adjacent panes | [Density and splitters](widget-sets.md#fluent-2-density-and-resizable-panes) · [Gallery containers](../samples/Duxel.Gallery/LayoutPage.cs) | Use Duxel 0.7.3 for `Fluent2Density` and `Dux.SplitView`. For a custom canvas use the rectangles returned by `ui.Splitter`. |

## Material 3

Find the AndroidX name in [the inventory](material3-coverage.tsv). Read the **DuxelApi** column and look up that name in [the Gallery](../samples/Duxel.Gallery/MaterialWidgetExamples.cs). For example, `MultiChoiceSegmentedButtonRowScope.SegmentedButton` maps to `MultiChoiceSegmentedButton`. The [behavior guide](material3-coverage.md) explains what each control does.

In 0.7.3 all 152 entries have a public C# method. YAML exposes 145 directly. These seven use a parent widget.

| C# method after `Material.` | YAML location |
| --- | --- |
| `DropdownMenuGroup`, `DropdownMenuItem` | `DropdownMenu` → `groups` → `items` |
| `CheckableDropdownMenuItem` | Item with a `checked` binding |
| `SelectableDropdownMenuItem` | Item with `radioGroup` and a shared `radioSelection` |
| `ExposedDropdownMenu` | `ExposedDropdownMenuBox` → `items` |
| `FloatingActionButtonMenuItem` | `FloatingActionButtonMenu` → `entries` |
| `SegmentedButton` | `SingleChoiceSegmentedButtonRow` → `items` |

### Example: a menu with three types of item

Save both files in a new folder. The example needs only Material 3 and the compiler. Select **Pin option**, then switch the sort order. Reopen the menu with **Show presets** if necessary. Check that selecting a sort option does not change the pin.

**`NestedMenu.duxel`**

~~~yaml
schema: 1
screen: NestedMenu
using: [Material]
state:
  Open: true
  Command: ''
  Flag: false
  Sort: first
view:
  DropdownMenu:
    label: Presets
    anchor: { Switch: { label: Show presets, value: { bind: Open } } }
    expanded: { bind: Open }
    selected: { bind: Command }
    groups:
      - label: Menu group
        items:
          - { value: save, label: Save command }
          - { value: pinned, label: Pin option, checked: { bind: Flag } }
          - { value: first, label: First sort, radioGroup: Order, radioSelection: { bind: Sort } }
          - { value: other, label: Other sort, radioGroup: Order, radioSelection: { bind: Sort } }
~~~

**`app.cs`**

~~~csharp
#:package Duxel.Dsl@0.7.17
#:package Duxel.Material3@0.7.17

using Duxel.App;
using Duxel.Generated.Views;
using Duxel.Material3;

using var menu = NestedMenuView.Create(requestFrame: DuxelApp.RequestFrame);
DslHost.Run(DuxelApp.Options(menu.View, title: "Presets", width: 480, height: 360) with
{
    Design = Material3Theme.Light,
    Debug = new() { LogStartupTimings = true }
}, args);
~~~

**Windows · PowerShell**

~~~powershell
dotnet run --file app.cs
~~~

**Linux · Bash**

~~~bash
dotnet run --file app.cs -- "$(fc-match -f '%{file}' sans-serif)"
~~~

## Trace a problem to source

| Symptom | First checks |
| --- | --- |
| A generated view is missing | Check the `screen` name, then inspect [file discovery and host selection](../src/Duxel.Dsl.Generator/Duxel.Dsl.targets) and [generation](../src/Duxel.Dsl.Generator/DslGenerator.cs). The default glob is `*.duxel` beside the project. |
| A widget name is unknown or ambiguous | Check [package and import rules](dsl.md#use-duxeldsl) and [widget registration](../src/Duxel.Dsl.Generator/DslWidgetSets.cs). Qualify names if both designs are imported. |
| A callback or overload does not compile | Check [generated callbacks](../src/Duxel.Dsl.Generator/DslEmitter.cs), [state](../src/Duxel.Core/UiState.cs), [layout](../src/Duxel.Core/UiDeclarative.cs), [Fluent inputs](../src/Duxel.Fluent2/Fluent.Widgets.cs) or [Material buttons](../src/Duxel.Material3/Buttons.cs). |
| The app builds but no window appears | Check [app options](../src/Duxel.App/DuxelApp.cs), [Windows](../src/Duxel.Windows.App/DuxelWindowsApp.cs) or [Linux](../src/Duxel.Linux.App/DuxelLinuxApp.cs) startup, the [desktop session](linux-platform.md) and [Vulkan requirements](rendering.md). |

## A prompt for a verifiable change

> Read my package versions and match the source tag. In the menu above, add a third sort choice that shares the existing selection. Keep Pin independent. Show the YAML change, cite the relevant code, run the target app, and distinguish compilation, window startup and interaction checks. List any checks you could not run.

## Before redistribution

Duxel code uses the [Apache License, Version 2.0](../LICENSE) starting with 0.4.774. Check `Duxel.LICENSE.txt` and `Duxel.NOTICE.txt` against the license and [attribution notice](../NOTICE) in the release you use. Preserve third-party notices and the license of any older package separately.
