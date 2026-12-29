<img src="samples/Duxel.Gallery/Assets/Brand/duxel-mark.svg" width="72" height="72" alt="Duxel logo">

# Duxel · C# UI for Windows, Linux, macOS and the web

Build screens with **C# and .NET**. Duxel uses Vulkan on Windows and Linux, Metal on macOS, and WebAssembly with WebGPU in the browser. Arrange widgets in C# or YAML, or draw each frame with the immediate-mode GUI.

[한국어](README.ko.md) · [Documentation](docs/README.md) · [Examples](docs/fba-run-samples.md) · [Release history](docs/version-history.md) · [AI guide](docs/duxel-agent-reference.md)

**[NuGet 0.7.3](https://www.nuget.org/packages/Duxel.App/0.7.3)** · .NET 8–11 libraries · .NET 11 SDK for these file-based apps. Start with the [Gallery](#run-the-gallery), [YAML](#yaml-quickstart-with-fluent-2) or [C#](docs/getting-started-fba.md). To adapt a Gallery example with an AI assistant, [try this prompt](#build-with-an-ai-assistant).

[New in 0.7.3](docs/version-history.md#073) · [Compare textures and font atlases](docs/texture-compression.md) · [Local speech recognition](docs/speech.md) · [Frame time and memory](docs/rendering.md#frame-time-and-memory) · Play Moonlake, orbit the Windpost islands and inspect the engine code in [Gallery](docs/game.md). Build or edit a game in [Duxel.Game](https://github.com/dimohy/Duxel.Game).

**In the 0.7.4 checkout**, try the [macOS Gallery](docs/macos.md) and [common controls](docs/widget-sets.md). Use `Column`, `Switch` and `Button` directly in [YAML](docs/dsl.md#start-with-common-widgets). Open **Widget themes** to compare Fluent 2, Material 3 and [Liquid Glass](docs/liquid-glass.md). The launchers below use the published 0.7.3 packages.

[Apache License 2.0](LICENSE) · [Attribution](NOTICE) · Copyright 2026 dimohy

## Run the Gallery

**[Open the web Gallery](https://duxel.slogs.dev/gallery/?lang=en)** · Try the windmill on the [Duxel homepage](https://duxel.slogs.dev/?lang=en). Swipe to scroll through code or hold a word to copy it. The Gallery runs C# compiled to WebAssembly with CoreCLR NativeAOT. Duxel falls back to WebGL 2 if WebGPU is unavailable. Extract the [offline Gallery 0.7.0 ZIP](https://github.com/dimohy/Duxel/releases/download/v0.7.0/Duxel.Gallery-0.7.0-browser.zip) and open `preview.html`, or [build from source](docs/browser.md).

**[Download Duxel Gallery for Windows x64 (0.7.0 ZIP)](https://github.com/dimohy/Duxel/releases/download/v0.7.0/Duxel.Gallery-0.7.0-win-x64-nativeaot.zip)**. Extract the whole archive and open `Duxel.Gallery.exe` in the extracted folder. This NativeAOT build needs a Vulkan driver. You can run it without installing .NET.

Download the [0.7.0 local packages](https://github.com/dimohy/Duxel/releases/download/v0.7.0/Duxel-0.7.0-packages.zip) from GitHub. The file-based examples below use 0.7.3 from NuGet.org.

To run a file-based launcher instead, install the [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) and use a graphical desktop with Vulkan. Run the command in an empty directory to avoid overwriting an existing launcher.

### Windows · PowerShell

Paste this line into PowerShell to download and launch Gallery.

~~~powershell
curl.exe -fsSLO https://raw.githubusercontent.com/dimohy/Duxel/v0.7.3/samples/fba/duxel_gallery.cs; if ($?) { dotnet run --file duxel_gallery.cs }
~~~

### Linux · Bash

Use Bash on Linux or WSLg with X11/Xwayland and Vulkan. [Linux setup](docs/linux-platform.md)

~~~bash
curl -fsSLO https://raw.githubusercontent.com/dimohy/Duxel/v0.7.3/samples/fba/duxel_gallery_linux.cs && dotnet run --file duxel_gallery_linux.cs
~~~

| Windows · 0.5.10 | Linux · 0.5.10 · Ubuntu 24.04 on WSL (X11) |
| --- | --- |
| ![Duxel Gallery overview on Windows](docs/images/gallery-windows.png) | ![Duxel Gallery overview on Ubuntu 24.04 running in WSL with X11](docs/images/gallery-linux.png) |

Both launchers open the overview. Select **Feature index** to find a control or **YAML playground** to edit a view. [Browse the examples and run from source](docs/gallery-navigation.md).

## Built with Duxel · DiskCanopy

[DiskCanopy](https://github.com/dimohy/DiskCanopy) is a Windows disk usage explorer. While a drive is being scanned, the folder tree, treemap and table update together. Drag a divider to give the map more room, then rotate the 3D view or zoom in with the mouse wheel.

The app uses Duxel’s Fluent 2 Standard and Compact presets, resizable panes and system theme support. [Explore the layout code](https://github.com/dimohy/DiskCanopy/blob/main/docs/fluent2-compact.md) · [Download for Windows x64](https://github.com/dimohy/DiskCanopy/releases/latest)

[![DiskCanopy v0.4 on Windows showing the sample folder tree, 3D treemap and size comparisons in Fluent 2 Compact](docs/images/diskcanopy-0.4-windows.png)](https://github.com/dimohy/DiskCanopy)

## Choose a widget set

For YAML, pair `Duxel.Dsl` with the widget packages you use. For C#, select a platform host and your widgets. [Package and theme guide](docs/widget-sets.md)

| Widget set | NuGet package | YAML import |
| --- | --- | --- |
| Fluent 2 | `Duxel.Fluent2` | `using: [Fluent, Dux]` |
| Material 3 | `Duxel.Material3` | `using: [Material, Dux]` |
| [Liquid Glass](docs/liquid-glass.md) | [`Duxel.LiquidGlass`](https://www.nuget.org/packages/Duxel.LiquidGlass/0.7.3) | `using: [Glass, Dux]` |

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
#:package Duxel.Dsl@0.7.3
#:package Duxel.Fluent2@0.7.3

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
    $source = "https://raw.githubusercontent.com/dimohy/Duxel/v0.7.3/samples/fba/fluent_dsl_quickstart"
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
    source="https://raw.githubusercontent.com/dimohy/Duxel/v0.7.3/samples/fba/fluent_dsl_quickstart"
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

> Keep Quick Note on Duxel 0.7.3. Use the Gallery button as a reference. Add a Clear button below Preview note. Clear both the input and the preview in its C# action. Keep the YAML binding and existing host. Show the two changed files and the commands to test them.

[Run Quick Note on Windows and Linux](docs/dsl.md#run-quick-note). Enter `test`, preview it, then clear it. Both fields should be empty. Preview another note to check the original action. [API and source map](docs/duxel-agent-reference.md) · [Repository instructions](AGENTS.md)

## Explore further

- [C# examples](docs/fba-run-samples.md) — calculator, notepad, a virtual list and an animated canvas. Each sample specifies its own dependencies.
- [NativeAOT publishing](docs/native-aot.md) — build a small Fluent 2 app and inspect what ships.
- [Vulkan rendering and scenes](docs/rendering.md) — combine controls, sprites and camera layers in one window.
- [Desktop comparison](docs/desktop-comparison.md) — compare deployment, startup and sustained rendering under the recorded test conditions.

[Virtual list demo](docs/fba-run-samples.md) · The example below keeps 12 rows of a 100,000-item list on screen.

![The inventory sample showing 12 row widgets for 100,000 items](docs/images/duxel-0.4.0-inventory.png)

## License

Starting with 0.4.774, Duxel code is available under the [Apache License, Version 2.0](LICENSE). The [NOTICE](NOTICE) identifies dimohy as the copyright holder. Earlier releases and third-party libraries, icons, fonts and dictionaries retain their respective licenses.

Each NuGet package includes `LICENSE` and `NOTICE`. Apps using `Duxel.App` receive `Duxel.LICENSE.txt` and `Duxel.NOTICE.txt` in build and publish output. Check that your installer or ZIP includes these files and the applicable third-party notices.
