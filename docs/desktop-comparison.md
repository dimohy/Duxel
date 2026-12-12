# Duxel, WPF, and Avalonia for desktop apps

[한국어](desktop-comparison.ko.md) · [Project README](../README.md)

## Choose a framework

| | Duxel | WPF | Avalonia |
| --- | --- | --- | --- |
| Platforms | Windows (Win32), Linux (X11 or XWayland). Requires Vulkan. | Windows. | Windows, macOS, Linux, mobile, and WebAssembly. Coverage varies by platform. |
| UI | Fluent 2 and Material 3 widgets in C# or compiled YAML. One C# file and one view can run as a file-based app. | XAML and C# with controls, styles, templates, data binding, and mature Windows tooling. | XAML and C# with compile-time bindings, styles, and templates across desktop platforms. |
| NativeAOT | Supported for compatible apps. Source builds can opt into a smaller set of embedded resources. | Standard .NET WPF requires features that prevent the SDK from supporting trimming. | Supported for compatible apps, including projects with compiled bindings and trim-compatible dependencies. |

Duxel is a fit for small utilities, tools, and custom desktop UI that share C# code across Windows and Linux. File-based apps let you start with a small, runnable example. The Vulkan renderer and C# APIs also let retained widgets and immediate-mode drawing share a window. WPF fits existing Windows XAML code and teams that depend on the WPF tooling and control ecosystem. Avalonia is a fit when macOS, mobile, or browser targets belong in the same product, or when a team wants a cross-platform XAML model.

[Duxel YAML guide](dsl.md) · [Duxel Linux guide](linux-platform.md) · [WPF overview](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/overview) · [Microsoft trimming compatibility](https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/incompatibilities#wpf) · [Avalonia platform support](https://docs.avaloniaui.net/docs/supported-platforms) · [Avalonia compiled bindings](https://docs.avaloniaui.net/docs/data-binding/compiled-bindings) · [Avalonia Native AOT](https://docs.avaloniaui.net/docs/deployment/native-aot)

## Earlier Gallery startup experiment

These figures compare an earlier development build with 0.4.3. They do not measure 0.4.773.

In that experiment, the Gallery enabled `DuxelFrameOptions.PrepareFirstFrameDuringStartup` to build its first UI while Vulkan starts in the background. Apps can opt in when their screen callback can run before graphics initialization succeeds. Early preparation uses the full font atlas and waits for the device when projected glyphs need its sample limits.

On a Windows x64 PC with an RTX 5070 Ti Laptop GPU, the median time from process launch to the Gallery navigation text appearing on the desktop fell from 1,001 ms in 0.4.3 to 738 ms (P90 from 1,019 to 780 ms). Both Release builds ran under .NET 11 with two warm-ups and 15 interleaved runs each. A separate API trace counted 109 physical-device memory property queries before the first presentation in 0.4.3 and one in the source build.

## Windows startup in 0.4.2

The Windows host starts Vulkan while preparing the native window and UI. It reads the pipeline cache while the driver creates the device and overlaps pipeline creation with swapchain setup. After presenting the first frame, a window using the default Win32 setup skips its initial DWM show animation and restores normal system transitions.

| Self-contained build | Duxel 0.4.2 P50 / P90 (ms) | Avalonia source P50 / P90 (ms) |
| --- | ---: | ---: |
| NativeAOT | 257.166 / 284.306 | 278.054 / 313.828 |
| Managed | 428.458 / 452.455 | 640.154 / 683.043 |

On December 2, 2026, both probes were built from source in Release with .NET SDK 11.0.100 for Windows x64 and run on one Windows 11 Pro (build 26300) PC. The Avalonia build uses [commit `7d52259`](https://github.com/AvaloniaUI/Avalonia/commit/7d522597d46cbb692e7615a364d0f3e3676d74ae). The harness sampled the 360 × 180 window's visible marker area with one GDI BitBlt per poll. It recorded 15 launches per build after two warm-up rounds, with no timeouts. Results reflect warm OS caches. [Raw runs](../benchmarks/desktop-startup/windows-x64-20261202.json)

To reproduce the source comparison, use the publish settings below and omit the WPF case. Pass `-p:DuxelProbeUseProject=true` for the Duxel probe and `-p:AvaloniaSourceRoot=<absolute-checkout-path>` for the Avalonia probe. Check out the Avalonia commit above, then pass `--cases duxel-jit duxel-aot avalonia-jit avalonia-aot` to the harness. The December 1 table used separate GetPixel calls per poll. Read the two tables as separate measurements.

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
      "-p:PublishAot=$aot" -p:DuxelVersion=0.4.1 -p:DebugType=None -p:DebugSymbols=false -p:PublishReadyToRun=false `
      "-p:ArtifactsPath=$out/$name/objroot" -o "$out/$name/publish"
    if ($LASTEXITCODE) { throw "Publish failed for $name." }
}
python "$bench/measure.py" "$out" "$out/results.json"
~~~

The timer starts before each process launch and stops when the square is visible on the desktop in that process's window. The harness brings its own window to the top without activating it. It uses two warm-up rounds and 15 recorded launches per build with a fixed, shuffled order, then closes each window. Keep the desktop unlocked and leave the windows uncovered. P50 is the median and P90 uses the nearest rank. The benchmark uses warm OS caches. If a marker fails to appear within 15 seconds, the harness records the timeout and repeats the full round. Two incomplete rounds were excluded because the harness could not see the marker in the Avalonia managed window. Uncompressed deployment size is the sum of published files with debug-symbol PDBs excluded. The executable column lists the app's own file separately.

## Vulkan rendering benchmark

This benchmark measures continuous work after startup. The [polygon test](../samples/fba/Duxel_perf_test_fba.cs) runs parallel collision simulation and draws **5,000 moving polygons** alongside a widget panel. All three runs used the public Duxel Windows host **0.4.1**, .NET SDK **11.0.100**, Release NativeAOT, and `OptimizationPreference=Speed`. The visible window used a **1920 × 1080 framebuffer**, VSync off, Render profile, and MSAA 1×. Hardware was an Intel Core Ultra 9 275HX and an NVIDIA GeForce RTX 5070 Ti Laptop GPU on Windows 11 x64. Each run used one second of warm-up and six seconds of recorded motion.

| Visible run | Average UI frame starts/s | P95 interval (ms) | Average GPU time (ms) |
| --- | ---: | ---: | ---: |
| 1 | 3,778 | 0.40 | 0.151 |
| 2 | 3,769 | 0.42 | 0.152 |
| 3 | 3,697 | 0.46 | 0.153 |

The benchmark measures the time between UI frame starts. P95 is the interval within which 95% of the recorded intervals fall. The GPU column measures simulation and drawing on the GPU; the CPU and GPU overlap. With VSync off the renderer used Vulkan Immediate mode. The FPS counter in the [screenshot from run 2](images/duxel-polygon-render-benchmark.jpg) is a rolling reading. The table summarizes each six-second run. This workload illustrates throughput for a 2D animation with widgets. Monitor refresh, input-to-screen latency, and game workloads require separate measurements. [Run data and screenshot hash](../benchmarks/desktop-rendering/windows-x64-20261201.json) · [Khronos Vulkan presentation modes](https://docs.vulkan.org/refpages/latest/refpages/source/VkPresentModeKHR.html)

To reproduce from the repository root in PowerShell 7, use a visible Windows desktop and the SDK and C++ requirements above. The benchmark build pins the same Windows host package and target framework as the measured binary.

~~~powershell
$out = Join-Path $PWD 'artifacts/polygon-visible'
if (Test-Path $out) { throw 'Choose a fresh output directory.' }
New-Item -ItemType Directory -Path $out | Out-Null
$sample = Get-Content ./samples/fba/Duxel_perf_test_fba.cs -Raw
$sample = $sample.Replace('#:property TargetFramework=net10.0', '#:property TargetFramework=net11.0-windows')
$sample = $sample.Replace('#:package Duxel.$(platform).App@*-*', '#:package Duxel.Windows.App@0.4.1')
$app = Join-Path $out 'Duxel_perf_test_fba.cs'
Set-Content -LiteralPath $app -Value $sample
dotnet publish $app -c Release -r win-x64 -p:PublishAot=true -p:OptimizationPreference=Speed `
  "-p:ArtifactsPath=$out/build" -o "$out/publish"
if ($LASTEXITCODE) { throw 'Benchmark publish failed.' }
./scripts/measure-polygon-performance.ps1 -Executable "$out/publish/Duxel_perf_test_fba.exe" `
  -OutDir "$out/measure" -Runs 3 -Count 5000 -Size 6 -Seconds 6 -Simulation gpu `
  -Cases render-cache -ShowWindow
~~~

Keep the test window uncovered. The runner verifies frame counts and percentiles against the recorded intervals. [Polygon benchmark design and earlier runs](polygon-performance.md)
