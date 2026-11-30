# Duxel

Duxel is a C# library for native desktop UI. Build retained widget trees, draw with the immediate-mode API, or combine both in a Vulkan-rendered window. Built-in Fluent 2 themes support light, dark and custom designs.

On Windows, install the platform package. It brings in the shared `Duxel.App` package and its DSL source generator.

```sh
dotnet add package Duxel.Windows.App
```

The packages include assemblies for .NET 8, 9, 10, and 11. Windows applications should use a Windows target framework such as `net10.0-windows`. For a C# file-based app, use the .NET 10 SDK or later and add `#:package Duxel.Windows.App@*` to use the latest stable host. To explore live controls and copy their C# source, see [Duxel.Gallery on NuGet](https://www.nuget.org/packages/Duxel.Gallery).

[C# file-based app guide](https://github.com/dimohy/Duxel/blob/main/docs/getting-started-fba.md) · [Documentation](https://github.com/dimohy/Duxel/blob/main/docs/README.md) · [Version history](https://github.com/dimohy/Duxel/blob/main/docs/version-history.md)
