# Duxel Liquid Glass

Add 20 glass controls and the Sweep page transition to a Duxel app. Buttons can stretch under a drag, selection lenses follow a pointer, and a wave can carry a page change. The shaders sample the scene drawn behind each surface. Give the lens something to refract, such as colored shapes or an image.

Use the same version of the Windows or Linux host and the optional widget package. You can mix design systems within one screen. Liquid Glass has no dependency on Fluent 2 or Material 3.

```sh
dotnet add package Duxel.LiquidGlass --version 0.5.11
```

```csharp
using Duxel.Core;
using Duxel.LiquidGlass;

static UiWidget PlayButton(Action play) =>
    Glass.Button("Play", play, new(GlassSize.ExtraLarge,
        new(Tint: 0, Refraction: 1, Dispersion: 0.12f)));
```

For a YAML view, reference `Duxel.Dsl`, add `Glass` to the imports and supply the `Play` action from C#.

```yaml
schema: 1
screen: GalleryGlassButton
using: [Dux, Glass]
view:
  Button:
    label: "Play"
    onClick: Play
    options:
      size: ExtraLarge
      appearance: { tint: 0, refraction: 1, dispersion: 0.12 }
```

In the Gallery, open the theme selector above the search box and choose **Liquid Glass**. Compare edge, radial, bezel and inverse refraction in **Card → Frost**. Each page pairs an interactive preview with C# source, an editable YAML example and the API reference. The light and dark appearance setting works independently.

## Credits

Duxel is licensed under [Apache 2.0](https://github.com/dimohy/Duxel/blob/main/LICENSE). The package includes MIT notices for [Liquid Glass UI](https://liquidglass.onemorethink.dev/docs) by Bilal Abdullah Gürşen, Distortion Waves by Jakub Antalik and [Glisse](https://github.com/0kzh/glisse) by Kelvin Zhang in `third-party/`.
