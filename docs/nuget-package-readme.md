# Duxel

Use C# to build a retained widget tree, draw in immediate mode or combine the two. Windows and Linux use Vulkan. The macOS host uses Metal.

See [water and animated meshes](https://github.com/dimohy/Duxel/blob/v0.7.17/docs/rendering.md#water-and-animated-meshes) for wave heights, reflections and skeletal poses. Use [light grids](https://github.com/dimohy/Duxel/blob/v0.7.17/docs/light-grid.md) to add indirect light to rooms.

For an app targeting Windows or macOS, add `<Sdk Name="Duxel.App" Version="0.7.17" />` inside a `Microsoft.NET.Sdk` project, or use `Duxel.Dsl` as the additional SDK for YAML. Restore chooses Fluent 2 on Windows and Liquid Glass on macOS. For an Android target, the SDK adds Material 3 controls. An Android rendering host is not included.

```csharp
using Duxel.App;
using Duxel.Core;

var enabled = new UiState<bool>(true);
using var view = Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
    Widget.Text("Profile"),
    Widget.Switch("Notifications", enabled.Binding));
DuxelApp.Run(DuxelApp.Options(view, "Settings", 480, 300));
```

To choose packages explicitly, install a host (`Duxel.Windows.App`, `Duxel.Linux.App` or `Duxel.MacOS.App`) and the desired widget packages at matching versions. Each host references the shared `Duxel.App` runtime. Additional references to `Duxel.Fluent2`, `Duxel.Material3` or `Duxel.LiquidGlass` add choices to `Widget.Themes`. [Widget sets](https://github.com/dimohy/Duxel/blob/main/docs/widget-sets.md)

To export a web app from Windows x64, see [Duxel.Browser.App](https://www.nuget.org/packages/Duxel.Browser.App/0.7.17) for .NET 11.

The desktop packages include assemblies for .NET 8, 9, 10, and 11. Windows projects should use a Windows target framework such as `net10.0-windows`. Browse C# examples in [Windows Gallery](https://www.nuget.org/packages/Duxel.Gallery/0.7.17) or [Linux Gallery](https://www.nuget.org/packages/Duxel.Gallery.Linux/0.7.17).

[C# file-based app guide](https://github.com/dimohy/Duxel/blob/main/docs/getting-started-fba.md) · [Documentation](https://github.com/dimohy/Duxel/blob/main/docs/README.md) · [Version history](https://github.com/dimohy/Duxel/blob/main/docs/version-history.md)

## License

Duxel code is licensed under the [Apache License, Version 2.0](https://github.com/dimohy/Duxel/blob/main/LICENSE). See [NOTICE](https://github.com/dimohy/Duxel/blob/main/NOTICE) for attribution to dimohy. Third-party components retain their own licenses.
