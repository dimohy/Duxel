# Duxel.Browser.App

Publish a .NET 11 C# screen to a static site and a standalone HTML preview. The browser uses WebGPU when available and WebGL 2 for compatibility. Touch input supports scrolling and long-press text selection.

## Web export preview

Build on Windows x64 with .NET SDK 11.0.101 and its wasm-tools 11.0.1 workload. Only the final WebAssembly compilation uses the pinned .NET 12 development NativeAOT toolchain. The first publish downloads the compiler and runtime packs from Microsoft's public dotnet12 feed. The browser runs one native WebAssembly module. Keep the whole `wwwroot` directory for hosting, or open `preview.html` offline.

```sh
dotnet workload install wasm-tools
dotnet add package Duxel.Browser.App --version 0.5.0
```

Follow the [browser guide](https://github.com/dimohy/Duxel/blob/v0.5.0/docs/browser.md) to configure the project, screen and canvas. The [Gallery](https://duxel.slogs.dev/gallery/?lang=en) and its [source](https://github.com/dimohy/Duxel/tree/v0.5.0/samples/Duxel.Gallery.Browser) demonstrate both renderers. [한국어](https://github.com/dimohy/Duxel/blob/v0.5.0/docs/browser.ko.md)

[Apache License 2.0](https://github.com/dimohy/Duxel/blob/v0.5.0/LICENSE) · [NOTICE](https://github.com/dimohy/Duxel/blob/v0.5.0/NOTICE) · [Runtime host sources and MIT license](https://github.com/dimohy/Duxel/tree/v0.5.0/src/Duxel.Browser.Compiler/native)
