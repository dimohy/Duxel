# Duxel Gallery

Explore Duxel's controls, SVG and Markdown examples, layout tools, and C# samples in a Windows desktop app. The gallery supports English, Korean, Japanese, and Simplified Chinese.

Race through the eight gates in Moonlake or orbit the islands in Windpost 3D. Gallery restores `Duxel.Game` and `Duxel.Scenes` automatically. [Open the editor and the game sources](https://github.com/dimohy/Duxel.Game).

To run the app without installing .NET, [download the Windows x64 ZIP](https://github.com/dimohy/Duxel/releases/download/v0.4.783/Duxel.Gallery-0.4.783-win-x64-nativeaot.zip), extract it and open `Duxel.Gallery.exe`. Both launch options need Vulkan.

To use the package with the .NET 11 SDK, save this file as `duxel_gallery.cs`.

```csharp
#:property TargetFramework=net11.0-windows
#:property PublishAot=false
#:property SelfContained=false
#:package Duxel.Gallery@0.4.783

Duxel.Gallery.GalleryApp.Run(args);
```

Run it from PowerShell.

```powershell
dotnet run --file duxel_gallery.cs
```

[Gallery guide](https://github.com/dimohy/Duxel/blob/main/docs/gallery-navigation.md) · [Duxel repository](https://github.com/dimohy/Duxel)

## License

Duxel code is licensed under the [Apache License, Version 2.0](https://github.com/dimohy/Duxel/blob/v0.4.783/LICENSE). See [NOTICE](https://github.com/dimohy/Duxel/blob/v0.4.783/NOTICE) for attribution to dimohy. Third-party components retain their own licenses.
