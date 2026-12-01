# Duxel, WPF, and Avalonia for desktop apps

[한국어](desktop-comparison.ko.md) · [Project README](../README.md)

## Choose a framework

| | Duxel | WPF | Avalonia |
| --- | --- | --- | --- |
| Platforms | Windows (Win32), Linux (X11 or XWayland). Requires Vulkan. | Windows. | Windows, macOS, Linux, mobile, and WebAssembly. Coverage varies by platform. |
| UI | Fluent 2 widgets in C#, or YAML views that generate typed C# state and bindings at build time. One C# file and one view can run as a file-based app. | XAML and C# with controls, styles, templates, data binding, and mature Windows tooling. | XAML and C# with compile-time bindings, styles, and templates across desktop platforms. |
| NativeAOT | Supported for compatible apps. Source builds can opt into a smaller set of embedded resources. | Standard .NET WPF requires features that prevent the SDK from supporting trimming. | Supported for compatible apps, including projects with compiled bindings and trim-compatible dependencies. |

Duxel is a fit for small utilities, tools, and custom desktop UI that share C# code across Windows and Linux. File-based apps let you start with a small, runnable example. The Vulkan renderer and C# APIs also let retained widgets and immediate-mode drawing share a window. WPF fits existing Windows XAML code and teams that depend on the WPF tooling and control ecosystem. Avalonia is a fit when macOS, mobile, or browser targets belong in the same product, or when a team wants a cross-platform XAML model.

[Duxel YAML guide](fluent-dsl.md) · [Duxel Linux guide](linux-platform.md) · [WPF overview](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/overview) · [Microsoft trimming compatibility](https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/incompatibilities#wpf) · [Avalonia platform support](https://docs.avaloniaui.net/docs/supported-platforms) · [Avalonia compiled bindings](https://docs.avaloniaui.net/docs/data-binding/compiled-bindings) · [Avalonia Native AOT](https://docs.avaloniaui.net/docs/deployment/native-aot)

## Windows x64 startup and deployment

Measured on December 1, 2026, using Windows 11 Pro (build 26300), Intel Core Ultra 9 275HX, and a 240 Hz display. All configurations use the .NET 11.0.100 SDK, Release mode, the `win-x64` runtime identifier, and self-contained publishing. One decimal MB equals 1,000,000 bytes. [Recorded runs and sizes](../benchmarks/desktop-startup/windows-x64-20261201.json)

| Framework and mode | P50 (ms) | P90 (ms) | App executable (MB) | Total deployment (MB) | Files |
| --- | ---: | ---: | ---: | ---: | ---: |
| Duxel 0.4.1 · NativeAOT | 566.0 | 634.3 | 12.70 | **12.70** | 1 |
| Duxel 0.4.1 · managed | 765.8 | 799.6 | 0.07 | 98.05 | 206 |
| WPF · .NET 11 managed | 406.2 | 416.4 | 0.07 | 152.29 | 408 |
| Avalonia 12.2.0 · NativeAOT | 306.2 | 316.1 | 10.83 | 29.67 | 4 |
| Avalonia 12.2.0 · managed | 607.6 | 659.6 | 0.07 | 114.61 | 227 |

Duxel NativeAOT reduced the median startup time by **26.1%** and deployment size by **87.0%** against the same Duxel app in managed mode. Avalonia NativeAOT had the shortest startup in this workload. Its executable was smaller than Duxel’s and shipped with three native libraries, bringing the full deployment to 29.67 MB. WPF’s standard .NET 11 SDK rejected NativeAOT publishing with `NETSDK1168`, so its row uses managed deployment. These figures cover a single small window on one Windows machine. Larger UI trees, data loads, cold launches, and frame rates need their own measurements. [Microsoft NativeAOT limits](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/#limitations-of-native-aot-deployment)

The [NativeAOT guide](native-aot.md) covers another minimal Fluent 2 app and its source-only compact options, with measured executables of **4.85 MB on Windows x64** and **4.98 MB on Linux x64**. That build changes embedded resources and publishes with additional size settings. The table here uses the published Duxel package and the same app code for each Duxel build.

## Reproduce the measurement

The [probe source](../benchmarks/desktop-startup) is three small C# apps. Each opens one window of nominal size 360 × 180, draws a green square, and displays a `Ready` label. Frameworks choose their own rendering backend and default fonts. The Avalonia probe uses basic drawing controls without adding a control-theme package.

Use a visible Windows x64 desktop, Python 3.10 or later, the .NET 11 SDK selected by [global.json](../global.json), a Vulkan driver for Duxel, and the Visual Studio C++ desktop workload for NativeAOT. Run these commands from the repository root in PowerShell 7. [Microsoft Native AOT prerequisites](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/#prerequisites)

~~~powershell
$bench = (Resolve-Path ./benchmarks/desktop-startup).Path
$out = Join-Path $PWD 'artifacts/desktop-startup'
if (Test-Path $out) { throw 'Choose a fresh output directory.' }
$cases = [ordered]@{
    'duxel-jit'    = @('Duxel/DuxelProbe.csproj', 'false')
    'duxel-aot'    = @('Duxel/DuxelProbe.csproj', 'true')
    'avalonia-jit' = @('Avalonia/AvaloniaProbe.csproj', 'false')
    'avalonia-aot' = @('Avalonia/AvaloniaProbe.csproj', 'true')
    'wpf-jit'      = @('Wpf/WpfProbe.csproj', 'false')
}
foreach ($name in $cases.Keys) {
    $project, $aot = $cases[$name]
    dotnet publish (Join-Path $bench $project) -c Release -r win-x64 --self-contained true `
      "-p:PublishAot=$aot" -p:DebugType=None -p:DebugSymbols=false -p:PublishReadyToRun=false `
      "-p:ArtifactsPath=$out/$name/objroot" -o "$out/$name/publish"
    if ($LASTEXITCODE) { throw "Publish failed for $name." }
}
python "$bench/measure.py" "$out" "$out/results.json"
~~~

The timer starts before each process launch and stops when the square is visible on the desktop in that process's window. The harness brings its own window to the top without activating it. It uses two warm-up rounds and 15 recorded launches per build with a fixed, shuffled order, then closes each window. Keep the desktop unlocked and leave the windows uncovered. P50 is the median and P90 uses the nearest rank. The benchmark uses warm OS caches. If a marker fails to appear within 15 seconds, the harness records the timeout and repeats the full round. Two incomplete rounds were excluded because the harness could not see the marker in the Avalonia managed window. Uncompressed deployment size is the sum of published files with debug-symbol PDBs excluded. The executable column lists the app's own file separately.
