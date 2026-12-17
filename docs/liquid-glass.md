# Liquid Glass

[한국어](liquid-glass.ko.md) · [Widget sets](widget-sets.md) · [Gallery](gallery-navigation.md)

The Gallery includes 20 Liquid Glass widgets and one page transition. Choose **Liquid Glass** above the navigation search box. On a phone, open the menu first, pick a theme and then choose a page. The theme selector filters the menu. The light and dark switch changes the colors.

[Open ActionButton in the web Gallery](https://duxel.slogs.dev/gallery/?lang=en&page=Liquid%20Glass%20%2F%20ActionButton) or [launch Gallery 0.5.10 on Windows or Linux](../README.md#run-the-gallery). The older 0.5.2 ZIP files predate Liquid Glass.

## Add a control

Reference [Duxel.LiquidGlass](https://www.nuget.org/packages/Duxel.LiquidGlass/0.5.10) and the platform host at the same version. The package supports .NET 8 through 11 and works independently of Fluent 2 and Material 3.

```sh
dotnet add package Duxel.LiquidGlass --version 0.5.10
```

```csharp
using Duxel.Core;
using Duxel.LiquidGlass;

static UiWidget PlayButton(Action play) =>
    Glass.Button("Play", play, new(GlassSize.ExtraLarge,
        new(Tint: 0, Refraction: 1, Dispersion: 0.12f)));
```

Place the button over a photo or colored shapes. The lens samples the scene already drawn below it. On a solid background, a change in refraction may only be visible around the rim. Try **Card → Frost** to compare edge, radial and bezel profiles. Negative refraction reverses the displacement. Use `GlassAppearance.Optics` to tune zoom, highlights and pointer lighting.

- Set `Glass.Tempo = GlassTempo.Quick` before building a view to speed up transitions that use the shared tempo. Set `Tempo` in the appearance to override it for one control.
- For a labeled field and a submit button, pass the result of `Glass.Input` and the action button to `Glass.InputWithAction`. The pair stacks when space runs out. An error message moves the button and its hit area together.
- Use `GlassCounter` for rolling digits. Keep the widget alive across value changes. **Tabs → Distance** shows the same counter as you move between periods.

## Try the action button

In **ActionButton → Deploy**, click **Deploy to production**. The [Gallery example](../samples/Duxel.Gallery/GlassActions.cs) simulates the job locally. Watch the label change to **Deploying**, then **Deployed** with a check mark. The wave starts at the button. With reduced motion enabled, the status still changes and the wave is skipped.

To see the button on its own, choose **Edit YAML** and click **Deploy** in the preview. The [YAML example](../samples/Duxel.Gallery/YamlExamples/GalleryGlassActionButton.duxel) uses `resetAfter: 1800` to return to the initial state. As the button grows and settles, its shadow fades into the padding. Leave space for the shadow inside a scroll viewport, which clips at its edge.

## Change pages

Keep a single controller with its page. Add the effect after the content that will change, so it can read the frame. Call it on the UI thread. This example runs the supplied action once and honors the reduced motion setting.

```csharp
static UiWidget Checkout(Action showReceipt, bool reduceMotion)
{
    var sweep = new GlassSweepController();
    return Dux.Column(new UiFlexOptions(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
        Glass.Button("Pay", sweep, showReceipt, GlassSide.Center),
        Glass.SweepPage(sweep, reducedMotion: reduceMotion));
}
```

For asynchronous work, see the [payment and direction examples](../samples/Duxel.Gallery/GlassEffects.cs). **Payment** simulates success and then sends a green wave out from the button. **Direction and color** changes the starting point and palette. If you call `sweep.SweepPage` directly, a return value of `false` leaves the change to the caller. A failed work task skips the change. Provide `OnError` to handle the failure.

## Write a YAML view

Reference `Duxel.Dsl` and `Duxel.LiquidGlass` together. Import `Glass` to resolve widget names. Nested options are type checked by the generator. This shorter version of [Fields.duxel](../tests/Fixtures/LiquidGlass/Fields.duxel) binds a slider and adds a reset action.

```yaml
schema: 1
screen: Listening
using: [Dux, Glass]
state:
  Volume: { type: float, initial: 40 }
view:
  Column:
    - spacing: 12
    - RangeSlider:
        label: "Volume"
        value: { bind: Volume }
        options: { width: 320, step: 5, refraction: 37 }
    - Button:
        label: "Reset volume"
        onClick: Reset
        options:
          size: Large
          appearance:
            tint: 0.2
            bend: Bezel
            refraction: -0.8
            dispersion: 0.12
            optics: { zoom: 1.1, rimShine: 0.4, cursorLight: false }
```

Import `Duxel.App` and `Duxel.Generated.Views`, then wire the action in C#. Put `settings.View` in your layout and keep `settings` alive until the window closes. The [fixture entry point](../tests/Fixtures/LiquidGlass/Program.cs) shows the whole setup.

```csharp
using var settings = ListeningView.Create(onReset: state => state.Volume.Value = 40,
    requestFrame: DuxelApp.RequestFrame);
```

## Browse all 76 examples

Pick a tab to see its C# source below the preview. Use **Edit YAML** for the page's declarative example. **API reference** lists parameters and overloads. On narrow screens, use the tab overflow menu to reach the remaining examples.

| Gallery page | Examples |
| --- | --- |
| Button | Play · Size and tint · Tinted · Link · Scrim · Corners · Pull · Custom content |
| ActionButton | Deploy · Reset and retry |
| SlideToConfirm | Alarm · Compact · Pull to send |
| ButtonGroup | Toolbar · Split button · Vertical · Keyboard |
| Tabs | Distance · Tools · Icons · No lens |
| Badge | New · App tiles · Palette · Product · Dock · Tint and speed · Inline badge |
| Card | Weather and calendar · Home screen · Frost |
| Accordion | Pills · Tiles · Multiple |
| RangeSlider | Brightness · Colors · Lens comparison |
| Switch | Notifications · Colors · Sizes |
| Checkbox | Remember this device · Colors · Sizes |
| Select | Delivery · Controlled |
| Input | Email · Clear · Number |
| Search | Search · Suggestions |
| DateReel | Send at · Weekdays · 24-hour clock |
| DropdownMenu | Options · Stretch · Toolbar · Keep open |
| Menu | Submenus · Placement · View · Toolbar · Nested |
| Popover | Remind me · Modal |
| Dialog | Form · Stack · Alert · Inline · Confirm |
| Toaster | Notify · Types · Message · Update |
| SweepPage | Payment · Direction and color · Band |

## Input and rendering

Try a pointer click followed by Tab. The keyboard focus indicator appears when you navigate with keys. In **DropdownMenu → Options**, open with the pointer and press Down to reach the first command. Reopen with Enter to start on that command. Escape returns to the trigger. A select list starts at the current option. In **Toaster**, F6 moves focus into the stack.

Vulkan, WebGPU and WebGL 2 use the current Duxel frame. Text metrics and the exact refraction of a live background can vary between renderers. HTML form submission, CSS classes and DOM element references map to application bindings, options and widgets. In **DateReel**, confirming a typed minute with a step rounds the stored value to the displayed minute.

The [reference implementation](https://github.com/bilalgursen/liquid-glass/tree/eb79ea775ff7f099145a2731c4468dc756337fbf/src/components/liquid-glass) and [upstream examples](https://liquidglass.onemorethink.dev/docs) define the interaction model. The upstream carousel is an experimental, unexported component. The MIT notices for [Liquid Glass UI](../src/Duxel.LiquidGlass/ThirdParty/LiquidGlass-LICENSE.txt), [Distortion Waves](../src/Duxel.LiquidGlass/ThirdParty/DistortionWaves-LICENSE.txt) and [Glisse](../src/Duxel.LiquidGlass/ThirdParty/Glisse-LICENSE.txt) ship under `third-party/` in the package.
