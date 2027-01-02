<img src="samples/Duxel.Gallery/Assets/Brand/duxel-mark.svg" width="72" height="72" alt="Duxel logo">

# Duxel · C# UI for Windows, Linux, macOS and the web

[한국어](README.ko.md) · [Try the Gallery](https://duxel.slogs.dev/gallery/?lang=en) · [Start on macOS](#start-on-macos) · [Documentation](docs/README.md) · [Examples](docs/fba-run-samples.md) · [Version history](docs/version-history.md)

Build a screen in **C# or YAML** and keep its state when you switch between Fluent 2, Material 3 and Liquid Glass. Duxel draws with **Metal on macOS** and **Vulkan on Windows and Linux**. In the browser, the same C# runs as WebAssembly with WebGPU or WebGL 2.

**[New in 0.7.17](docs/version-history.md#0717)** · [Animate water and reflections](docs/rendering.md#water-and-animated-meshes), [bounce light from walls](docs/light-grid.md#reflect-light-once-in-a-small-room) and draw several poses of a mesh in one batch.

[![Moonlake in the Duxel Gallery on macOS. A sailboat crosses the moonlit lake beneath snow-capped peaks. The Liquid Glass sidebar and scene controls surround the preview.](docs/images/gallery-macos.png)](https://duxel.slogs.dev/gallery/?lang=en&page=Moonlake&galleryTheme=Liquid%20Glass&widgetTheme=Liquid%20Glass)

*Moonlake · macOS 27.3.1 · Apple M2 Pro · Metal · 125% text size* &nbsp; [Open the scene](https://duxel.slogs.dev/gallery/?lang=en&page=Moonlake&galleryTheme=Liquid%20Glass&widgetTheme=Liquid%20Glass) and choose **Enlarge scene**. [Explore the C#](docs/game.md).

## Start on macOS

Install the [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) for your Mac and [Apple's Command Line Tools](https://developer.apple.com/documentation/xcode/installing-the-command-line-tools/). If the tools are missing, run `xcode-select --install` and finish the installer. Then run these commands in Terminal.

~~~bash
git clone --depth 1 https://github.com/dimohy/Duxel.git
cd Duxel
bash run-gallery-macos.sh
~~~

An AppKit window opens. Duxel uses Core Text and renders directly with Metal. You don't need Vulkan or MoltenVK. The **macOS 27** theme is **Liquid Glass**. Open **Settings → Gallery theme** to change the sidebar and toolbar. The filter above the search box only changes which examples you see.

[Mac setup and .app packaging](docs/macos.md) · [Liquid Glass controls](docs/liquid-glass.md) · [Compare widget themes](https://duxel.slogs.dev/gallery/?lang=en&page=Widget%20themes)

## Run the Gallery

**[Open the web Gallery](https://duxel.slogs.dev/gallery/?lang=en)** to try a widget, copy its C# and [adapt it with an AI assistant](#build-with-an-ai-assistant). You can also [run a C# file](docs/getting-started-fba.md) or [start with Fluent 2 and YAML](#yaml-quickstart-with-fluent-2).

| Windows · Material 3 · Vulkan | Ubuntu 24.04 on WSLg · Fluent 2 · Vulkan |
| --- | --- |
| [![Order desk on Windows with a grid of drinks and pastries alongside the order summary](docs/images/gallery-windows.png)](https://duxel.slogs.dev/gallery/?lang=en&page=Order%20desk&galleryTheme=Material%203&widgetTheme=Material%203) | [![Windmill Hill on Ubuntu with controls for wind speed, time of day and lighting](docs/images/gallery-linux.png)](https://duxel.slogs.dev/gallery/?lang=en&page=Windmill%20Hill&galleryTheme=Fluent%202&widgetTheme=Fluent%202) |

The screenshots show [0.7.6](docs/version-history.md#076). The Mac commands build the current source. The two launchers below use [NuGet 0.7.17](https://www.nuget.org/packages/Duxel.App/0.7.17). The libraries target .NET 8–11. Run these file-based apps with the .NET 11 SDK on a graphical desktop with Vulkan. Start in an empty directory.

### Windows · PowerShell

Paste this line into PowerShell to download and launch Gallery.

~~~powershell
curl.exe -fsSLO https://raw.githubusercontent.com/dimohy/Duxel/v0.7.17/samples/fba/duxel_gallery.cs; if ($?) { dotnet run --file duxel_gallery.cs }
~~~

### Linux · Bash

Use Bash on Linux or WSLg with X11/Xwayland and Vulkan. [Linux setup](docs/linux-platform.md)

~~~bash
curl -fsSLO https://raw.githubusercontent.com/dimohy/Duxel/v0.7.17/samples/fba/duxel_gallery_linux.cs && dotnet run --file duxel_gallery_linux.cs
~~~

### Run without installing .NET

- Extract the entire [Windows x64 0.7.0 ZIP](https://github.com/dimohy/Duxel/releases/download/v0.7.0/Duxel.Gallery-0.7.0-win-x64-nativeaot.zip) and run `Duxel.Gallery.exe`. This NativeAOT build needs a Vulkan driver.
- Extract the [offline web Gallery 0.7.0 ZIP](https://github.com/dimohy/Duxel/releases/download/v0.7.0/Duxel.Gallery-0.7.0-browser.zip) and open `preview.html`. [Browser build guide](docs/browser.md) · [Local 0.7.0 packages](https://github.com/dimohy/Duxel/releases/download/v0.7.0/Duxel-0.7.0-packages.zip)

[Browse examples and run from source](docs/gallery-navigation.md) · [Try the windmill on the homepage](https://duxel.slogs.dev/?lang=en)

## Built with Duxel · DiskCanopy

[DiskCanopy](https://github.com/dimohy/DiskCanopy) is a Windows disk usage explorer. While a drive is being scanned, the folder tree, treemap and table update together. Drag a divider to give the map more room, then rotate the 3D view or zoom in with the mouse wheel.

The app uses Duxel’s Fluent 2 Standard and Compact presets, resizable panes and system theme support. [Explore the layout code](https://github.com/dimohy/DiskCanopy/blob/main/docs/fluent2-compact.md) · [Download for Windows x64](https://github.com/dimohy/DiskCanopy/releases/latest)

[![DiskCanopy v0.4 on Windows showing the sample folder tree, 3D treemap and size comparisons in Fluent 2 Compact](docs/images/diskcanopy-0.4-windows.png)](https://github.com/dimohy/DiskCanopy)

## Choose a widget set

Use [common controls](docs/widget-sets.md) such as `Widget.Button` and `Widget.Switch` with layouts such as `Dux.Column` in C#. In [YAML with Duxel.Dsl 0.7.17](docs/dsl.md#start-with-common-widgets), write `Column`, `Switch` and `Button` without prefixes or imports. Include just the theme you ship, or reference several packages to offer a choice like the Gallery does.

For theme-specific widgets in **NuGet 0.7.17**, use these YAML imports.

| Widget set | NuGet package | YAML import |
| --- | --- | --- |
| Fluent 2 | `Duxel.Fluent2` | `using: [Fluent, Dux]` |
| Material 3 | `Duxel.Material3` | `using: [Material, Dux]` |
| [Liquid Glass](docs/liquid-glass.md) | [`Duxel.LiquidGlass`](https://www.nuget.org/packages/Duxel.LiquidGlass/0.7.17) | `using: [Glass, Dux]` |

The [Material 3 inventory](docs/material3-coverage.md) covers 152 public component names in AndroidX Compose Material 3 1.5.0. Try the [filters example](docs/widget-sets.md#run-material-3-filters).

## YAML quickstart with Fluent 2

**One YAML view and one C# file make a desktop app.** Duxel compiles the layout into Fluent 2 widget calls. The YAML binding creates a typed `Note` state that the C# button handler reads.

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
#:package Duxel.Dsl@0.7.17
#:package Duxel.Fluent2@0.7.17

using Duxel.App;
using Duxel.Generated.Views;

using var note = QuickNoteView.Create(
    onPreview: state => state.Status.Value = string.IsNullOrWhiteSpace(state.Note.Value)
        ? "Enter a note first."
        : $"Preview: {state.Note.Value.Trim()}",
    requestFrame: DuxelApp.RequestFrame);

DslHost.Run(DuxelApp.Options(note.View, title: "Duxel Quick Note", width: 440, height: 260), args);
~~~

From the checkout root, run this command on Windows. [Linux commands and font selection](docs/dsl.md#run-quick-note) · [Package setup](docs/dsl.md#use-duxeldsl)

~~~sh
dotnet run --file samples/fba/fluent_dsl_quickstart/app.cs
~~~

### Run Quick Note from GitHub

Without a checkout, use one of these commands. It downloads both files from a fixed revision to a new temporary folder and opens Quick Note.

<details>
<summary>Windows · PowerShell</summary>

~~~powershell
& {
    $ErrorActionPreference = 'Stop'
    $source = "https://raw.githubusercontent.com/dimohy/Duxel/v0.7.17/samples/fba/fluent_dsl_quickstart"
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
    source="https://raw.githubusercontent.com/dimohy/Duxel/v0.7.17/samples/fba/fluent_dsl_quickstart"
    folder=$(mktemp -d "${TMPDIR:-/tmp}/duxel-quick-note.XXXXXXXX")
    curl -fsSL "$source/app.cs" -o "$folder/app.cs"
    curl -fsSL "$source/QuickNote.duxel" -o "$folder/QuickNote.duxel"
    dotnet run --file "$folder/app.cs" -- "$(fc-match -f '%{file}' sans-serif)"
)
~~~

</details>

### Update the running app with dotnet watch

From the repository root, start the watcher, type `test` in the app, and click **Preview note**. While the window is open, make these two YAML edits and save.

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

## Build with an AI assistant

Open **Fluent controls** in the Gallery, try a button and copy its C# from CodeView. Give the assistant that snippet, the two [Quick Note files](samples/fba/fluent_dsl_quickstart) and the [raw documentation index](https://raw.githubusercontent.com/dimohy/Duxel/main/llms.txt).

> Keep Quick Note on Duxel 0.7.17. Use the Gallery button as a reference. Add a Clear button below Preview note. Clear both the input and the preview in its C# action. Keep the YAML binding and existing host. Show the two changed files and the commands to test them.

[Run Quick Note on Windows and Linux](docs/dsl.md#run-quick-note). Enter `test`, preview it, then clear it. Both fields should be empty. Preview another note to check the original action. [API and source map](docs/duxel-agent-reference.md) · [Repository instructions](AGENTS.md)

## Explore further

- [C# examples](docs/fba-run-samples.md) — calculator, notepad, a virtual list and an animated canvas. Each sample specifies its own dependencies.
- [NativeAOT publishing](docs/native-aot.md) — build a small Fluent 2 app and inspect what ships.
- [Vulkan rendering and scenes](docs/rendering.md) — combine controls, sprites and camera layers in one window.
- [Desktop comparison](docs/desktop-comparison.md) — compare deployment, startup and sustained rendering under the recorded test conditions.
- [Texture compression and font atlases](docs/texture-compression.md) · [Local speech recognition](docs/speech.md) · [Frame time and memory](docs/rendering.md#frame-time-and-memory)
- [Duxel.Game](https://github.com/dimohy/Duxel.Game) lets you edit scenes and build games.

## License

Starting with 0.4.774, Duxel code is available under the [Apache License, Version 2.0](LICENSE). The [NOTICE](NOTICE) identifies dimohy as the copyright holder. Earlier releases and third-party libraries, icons, fonts and dictionaries retain their respective licenses.

Each NuGet package includes `LICENSE` and `NOTICE`. Apps using `Duxel.App` receive `Duxel.LICENSE.txt` and `Duxel.NOTICE.txt` in build and publish output. Check that your installer or ZIP includes these files and the applicable third-party notices.
