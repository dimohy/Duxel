# Duxel documentation

[한국어](README.ko.md) · [Project README](../README.md)

Try a widget in the [web Gallery](https://duxel.slogs.dev/gallery/?lang=en), [run it with Metal on macOS](macos.md#run-the-gallery) or [launch it on Windows and Linux](../README.md#run-the-gallery). For an AI assistant use the [raw index](../llms.txt) and [API source map](duxel-agent-reference.md).

| Task | Guide contents |
| --- | --- |
| [Write a YAML view](dsl.md) | Quick Note, bindings, actions, reusable views and Hot Reload |
| [Build a C# app](getting-started-fba.md) | A shared UI with platform-specific hosts |
| [Select packages](widget-sets.md) | Common controls, platform defaults and optional theme packages |
| [Run on macOS](macos.md) | AppKit, Core Text, Metal, desktop controls and Gallery verification |
| [Run in a browser](browser.md) | Open the [web Gallery](https://duxel.slogs.dev/gallery/?lang=en), publish HTML and test WebGPU and WebGL 2 |
| [Local speech recognition](speech.md) | Transcribe short Korean and English utterances with Vulkan, WebGPU or WebAssembly SIMD |
| [Explore the Gallery](gallery-navigation.md) | Try the immediate-mode GUI, explore widget APIs and copy working examples |
| [Edit YAML in the Gallery](dsl.md#edit-yaml-in-the-gallery) | Live preview, binding, error recovery and NativeAOT |
| [Build a code editor or formatted label](widget-sets.md#code-editor-and-formatted-labels) | Completion, parameter help, Markdown and colored text |
| [Compare rendering approaches](rendering.md#read-the-rendering-experiments) | Use a baseline and interpret the measurements |
| [Look up Material 3 behavior](material3-coverage.md) | 152 component names, styles, input and accessibility |
| [Use Liquid Glass](liquid-glass.md) | 34 macOS 27 controls, appearance, glass effects, C# and YAML |
| [Run a desktop example](fba-run-samples.md) | Calculator, notepad, virtual list and animated canvas |
| [Set up Linux or WSLg](linux-platform.md) | X11, Vulkan, fonts and text input |
| [Publish with NativeAOT](native-aot.md) | Publish commands and measured x64 executable sizes |
| [Compress textures and load TSNC](texture-compression.md) | KTX 2 mip selection, BC, ASTC, ETC2/EAC, material maps and font atlases |
| [Draw a scene](rendering.md) | Vulkan requirements, cameras, sprites and the Moonlake sample |
| [Water and animated meshes](rendering.md#water-and-animated-meshes) | Match wave height, planar reflections and wakes to the same scene. Batch skeletal poses. |
| [Light a 3D world with a grid of cells](light-grid.md) | Lamps, rooms and the visible sky for block worlds, without repainting meshes |
| [Draw without a window](offscreen.md) | Render meshes and transitions to color and depth buffers, then save a PNG |
| [Share startup caches across apps](rendering.md#share-startup-caches-across-apps) | Reuse font atlases, individual glyphs and Vulkan pipelines, or isolate the cache |
| [Games and the editor](game.md) | Run Moonlake and Windpost, use the game packages and open Game Studio |
| [Compare desktop frameworks](desktop-comparison.md) | Startup, deployment and rendering under specified test conditions |
| [Inspect rendering experiments](polygon-performance.md) | Historical workloads and GPU simulation measurements |
| [Upgrade an app](version-history.md) | Release notes and the move to Duxel.Dsl |
