# Duxel Gallery

Explore Duxel's controls, SVG and Markdown examples, layout tools, and C# samples in a Windows desktop app. The gallery supports English, Korean, Japanese, and Simplified Chinese.

Use **Widget themes** to switch the same example between Fluent 2, Material 3 and Liquid Glass (macOS 27). To change the sidebar and toolbar separately, open **Settings → Gallery theme**. [Try the ActionButton example](https://duxel.slogs.dev/gallery/?lang=en&page=Liquid%20Glass%20%2F%20ActionButton).

Race through the eight gates in Moonlake or orbit the islands in Windpost 3D. Gallery restores `Duxel.Game` and `Duxel.Scenes` automatically. [Open the editor and the game sources](https://github.com/dimohy/Duxel.Game).

To try this version with a Vulkan driver, use the .NET 11 SDK. You can also [open the web Gallery](https://duxel.slogs.dev/gallery/?lang=en).

Save this file as `duxel_gallery.cs`.

```csharp
#:property TargetFramework=net11.0-windows
#:property PublishAot=false
#:property SelfContained=false
#:package Duxel.Gallery@0.7.17

Duxel.Gallery.GalleryApp.Run(args);
```

Run it from PowerShell.

```powershell
dotnet run --file duxel_gallery.cs
```

[Gallery guide](https://github.com/dimohy/Duxel/blob/main/docs/gallery-navigation.md) · [Duxel repository](https://github.com/dimohy/Duxel)

## License

Duxel code is licensed under the [Apache License, Version 2.0](https://github.com/dimohy/Duxel/blob/main/LICENSE). See [NOTICE](https://github.com/dimohy/Duxel/blob/main/NOTICE) for attribution to dimohy. Third-party components retain their own licenses.
