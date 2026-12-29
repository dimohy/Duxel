# Duxel.MacOS.App

Run a Duxel desktop view in a standard AppKit window. The host draws with Metal, shapes text with Core Text and uses the system fonts by default. It includes the Metal renderer and does not require a Vulkan runtime or MoltenVK.

Build on a Mac with the .NET SDK and the Apple command line tools. During the build, `xcrun --sdk macosx clang` compiles the native sources into `libDuxelMac.dylib`. Keep that library with the executable when distributing an app. Run the entry point on the main thread.

Check `xcrun --sdk macosx --show-sdk-version` before building. For macOS 27, select a 27.x SDK. If Xcode selects an older SDK and Command Line Tools includes SDK 27, run `DEVELOPER_DIR=/Library/Developer/CommandLineTools dotnet run` to select it for this invocation.

```csharp
using System;
using Duxel.Core;
using Duxel.MacOS.App;

if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException();

var root = Dux.Text("Hello from Duxel on macOS");
DuxelMacApp.Run(root, title: "Duxel", width: 480, height: 300);
```

Add `Duxel.LiquidGlass` to use the macOS 27 controls. With the `Duxel.App` or `Duxel.Dsl` project SDK, a macOS target selects this host and theme automatically. Build the app host and the native bridge together with the current Apple SDK. See the [macOS guide](https://github.com/dimohy/Duxel/blob/main/docs/macos.md) for the Gallery, a complete example, performance counters and window restrictions.
