# Duxel

Duxel is a C# library for native desktop UI. Build retained widget trees, draw with the immediate-mode API, or combine both in a Vulkan-rendered window. Add `Duxel.Fluent2`, `Duxel.Material3` or `Duxel.LiquidGlass` to use a widget set and its light and dark themes.

Install the host for your platform. Both hosts bring in the common runtime in `Duxel.App`.

```sh
dotnet add package Duxel.Windows.App --version 0.5.11
# On Linux
dotnet add package Duxel.Linux.App --version 0.5.11
```

To export a web app from Windows x64, see [Duxel.Browser.App](https://www.nuget.org/packages/Duxel.Browser.App/0.5.11) for .NET 11.

The desktop packages include assemblies for .NET 8, 9, 10, and 11. Windows projects should use a Windows target framework such as `net10.0-windows`. Reference `Duxel.Dsl` to compile YAML views and add the matching widget package for each set your app uses. Browse C# examples in [Windows Gallery](https://www.nuget.org/packages/Duxel.Gallery/0.5.11) or [Linux Gallery](https://www.nuget.org/packages/Duxel.Gallery.Linux/0.5.11).

[C# file-based app guide](https://github.com/dimohy/Duxel/blob/main/docs/getting-started-fba.md) · [Documentation](https://github.com/dimohy/Duxel/blob/main/docs/README.md) · [Version history](https://github.com/dimohy/Duxel/blob/main/docs/version-history.md)

## License

Duxel code is licensed under the [Apache License, Version 2.0](https://github.com/dimohy/Duxel/blob/main/LICENSE). See [NOTICE](https://github.com/dimohy/Duxel/blob/main/NOTICE) for attribution to dimohy. Third-party components retain their own licenses.
