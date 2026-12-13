# Duxel Gallery for Linux

Explore Duxel controls, layout, images, SVG, and Markdown on a Linux desktop. Select an example to try it and inspect its C# code.

Race through the eight gates in Moonlake or orbit the islands in Windpost 3D. Gallery restores `Duxel.Game` and `Duxel.Scenes` automatically. [Open the editor and the game sources](https://github.com/dimohy/Duxel.Game).

With the .NET 11 SDK, X11 or Xwayland, and a working Vulkan driver, save this file as `duxel_gallery_linux.cs`.

```csharp
#:property TargetFramework=net11.0
#:property PublishAot=false
#:property SelfContained=false
#:package Duxel.Gallery.Linux@0.4.783

Duxel.Gallery.GalleryLinuxApp.Run(args);
```

```sh
dotnet run --file duxel_gallery_linux.cs
```

[Linux dependencies and WSLg setup](https://github.com/dimohy/Duxel/blob/main/docs/linux-platform.md) · [Gallery guide](https://github.com/dimohy/Duxel/blob/main/docs/gallery-navigation.md)

## License

Duxel code is licensed under the [Apache License, Version 2.0](https://github.com/dimohy/Duxel/blob/v0.4.783/LICENSE). See [NOTICE](https://github.com/dimohy/Duxel/blob/v0.4.783/NOTICE) for attribution to dimohy. Third-party components retain their own licenses.
