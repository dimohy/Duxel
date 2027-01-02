# Duxel Liquid Glass

Use macOS 27 controls, desktop settings and translucent surfaces in one theme. Common controls such as `Widget.Switch` follow the selected theme. For a macOS-specific control, call `Glass.PopUpButton` or `Glass.Stepper` directly. Buttons can stretch under a drag, selection lenses follow a pointer, and a wave can carry a page change. The shaders sample the scene drawn behind each surface. Give the lens something to refract, such as colored shapes or an image.

Use the same version of the Windows, Linux or macOS host and the optional widget package. You can mix design systems within one screen. Liquid Glass has no dependency on Fluent 2 or Material 3.

```sh
dotnet add package Duxel.LiquidGlass --version 0.7.17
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
using: [Glass]
view:
  Button:
    label: "Play"
    onClick: Play
    options:
      size: ExtraLarge
      appearance: { tint: 0, refraction: 1, dispersion: 0.12 }
```

In the Gallery, choose **Liquid Glass** in the example filter above the search box. Compare edge, radial, bezel and inverse refraction in **Card → Frost**. Each page pairs an interactive preview with C# source, an editable YAML example and the API reference. The light and dark appearance setting works independently.

## Credits

Duxel is licensed under [Apache 2.0](https://github.com/dimohy/Duxel/blob/main/LICENSE). The package includes MIT notices for [Liquid Glass UI](https://liquidglass.onemorethink.dev/docs) by Bilal Abdullah Gürşen, Distortion Waves by Jakub Antalik and [Glisse](https://github.com/0kzh/glisse) by Kelvin Zhang in `third-party/`.
