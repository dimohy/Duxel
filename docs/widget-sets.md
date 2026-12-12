# Duxel widget sets

[한국어](widget-sets.ko.md)

| Widget set | NuGet reference | Factory and theme | YAML import |
| --- | --- | --- | --- |
| Dux | Platform host | `Dux` | `Dux` |
| Fluent 2 | `Duxel.Fluent2` | `Duxel.Core.Fluent`, `Duxel.Fluent2.Fluent2Theme` | `Fluent` |
| Material 3 | `Duxel.Material3` | `Duxel.Material3.Material`, `Material3Theme` | `Material` |

Choose a Windows or Linux host for C# apps. For YAML apps, the current compiler and host package is `Duxel.Dsl`. Add references to the widget sets the app uses, using the same runtime release. Apps upgrading from the bundled Fluent 2 release must add `Duxel.Fluent2`. The `Fluent` namespace and YAML import stay the same. The Fluent 2 package supplies the Fluent icon fonts. The shared runtime still supplies the common widget engines and compatibility presentations used by its existing APIs.

The following eight packages use the Gallery version. In release 0.4.349, the YAML compiler appeared as `Duxel.FluentDsl`.

| Purpose | Package IDs |
| --- | --- |
| Shared runtime | `Duxel.App` |
| Platform hosts | `Duxel.Windows.App`, `Duxel.Linux.App` |
| Optional widget sets | `Duxel.Fluent2`, `Duxel.Material3` |
| Gallery apps | `Duxel.Gallery`, `Duxel.Gallery.Linux` |
| YAML compiler | `Duxel.Dsl` |

The Material 3 package includes text, button and chip styles, outlined text fields, switches, checkboxes, sliders, linear and circular progress, cards, dividers, and modal bottom sheets. Use `Material3Theme.Light` or `Dark` as the app's `Design`. Use `Material3Theme.Create` with a custom color scheme or `Material3Theme.Scope` to style a subtree. See [Material 3 coverage](material3-coverage.md) for the styles and interactions checked across all 152 components in AndroidX Compose Material 3 1.5.0.

## Run Material 3 filters

```sh
dotnet run --project samples/Duxel.Material3.Sample
dotnet run --project samples/Duxel.Material3.Sample -- --dark
```

The **Combined Material 3 example** in the Gallery brings filters, date and time selection, navigation, and feedback together. Under **Material 3**, choose a widget by name, such as `Button`, `RangeSlider`, `TimePicker`, or `PlainTooltip`. When you open an example, its preview uses the Gallery's light or dark mode. The theme buttons let you compare both modes in the preview. Each widget page lists the API and shows its C# source. The code view follows the Gallery theme, including its syntax colors. The standalone sample builds widgets with YAML properties and bindings. [YAML view](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [C# event handlers](../samples/Duxel.Material3.Sample/Program.cs)

For a `UiColor` option, use a quoted `'#RRGGBB'` or `'#RRGGBBAA'` value. Alpha defaults to fully opaque when omitted. [Bottom sheet example](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

State-bound sheets accept a `dragHandle` widget. Use `options.contentInsets` to set `left`, `top`, `right`, and `bottom` insets around the handle and body. The supplied widget draws the handle. The sheet provides the drag, click, keyboard, and accessibility behavior.

`Surface` takes `Material3SurfaceOptions` or YAML `options` with `tonalElevation`, `containerColor` and `contentColor`. Nested surfaces and state-bound bottom sheets add local elevation to the elevation they inherit. Only the configured theme's `Surface` color gets a tint. Use `TonalElevationScope` with `enabled: false` to turn the tint off for a subtree. A nested scope can turn it back on. [C# gallery example](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML example](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`cornerRadius` rounds all four corners and clips the content to that outline, with zero giving a rectangle. Set `border` to draw an inside stroke after the content, and `shadowElevation` to draw a shadow without changing the measured size. The border follows the theme outline by default. [Gallery examples](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

Use `polygon: { sides: 6 }` for an inscribed hexagon. Set `rotationDegrees` to turn it, or supply `polygon.vertices` as a sequence of `{ x, y }` mappings to define a custom contour. Coordinates run from 0 to 1 across the surface allocation. C# supports the same options through `Material3SurfacePolygon`. Keep text inside the contour with the surface padding or a content layout. [Gallery example](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML example](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

With `corners`, set `topStart`, `topEnd`, `bottomEnd` and `bottomStart` separately. Choose `radius` in layout units or `percent` of the shorter side for each corner. Omitted corners are square. With `mirrorInRightToLeft: false`, start and end stay on the left and right respectively. The surface fits corner radii to its measured size. Use `Material3SurfaceCorners` in C#. [Gallery example](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML example](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

An interactive `Surface` takes an accessible `label`. Pass `onClick` for an action. Add a `selected` binding if the action manages selection, or use an `isChecked` binding so the surface toggles the value. Set `enabled: false` to disable the surface action. Nested controls handle their own clicks. The surface uses 12 units of padding by default, centers content in any space reserved for its 48×48 minimum, and clips hover and press effects to its outline. These options use the same names in YAML. [Gallery examples](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML example](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

Pass the same `UiInteractionSource` to interactive `Surface` and `Label` to show a label when the pointer enters or presses the surface. In YAML, declare the source under `state` with `{ type: interactionSource }` and pass `interactionSource: { ref: SummaryInteraction }` to both widgets. Each view owns its own instance. C# code can call `Begin` on the source and dispose the returned handle to end that interaction. [Gallery example](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML example](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

Interactive surfaces, standard buttons, icon buttons, toggle buttons and floating action buttons show a bounded ripple. Press near an edge to watch the ripple travel toward the center. A quick tap remains visible while it expands. The OS reduced-motion setting substitutes a static press layer. This behavior is built into the widgets in C# and YAML. [Gallery examples](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

## Use two sets or add another

Use `using: [Fluent, Material, Dux]` when a YAML file uses both sets. Write `Fluent.Button` or `Material.Button` where a widget name is ambiguous. The compiler reports an error on the YAML line if a required group is unavailable.

A widget package can declare a public static factory using an assembly attribute such as `[assembly: AssemblyMetadata("Duxel.Dsl.WidgetSet.Example", "Example.Controls")]`. Public static, non-generic methods that return a `UiWidget` define the available widgets. YAML property names match the parameter names. Factories can accept scalars, named enum members, strings or nested widgets in lists, `UiBinding<T>` with `bind`, `Func<T>` with `read`, and `Action` with a handler name. The generator emits direct C# calls. [Material factory declaration](../src/Duxel.Material3/WidgetSet.cs)

A package can also register a state object by adding `AssemblyMetadata("Duxel.Dsl.Reference.<Set>.<Name>", "<Namespace>.<Type>")`. The registered class must be public and provide a public parameterless constructor. Declare it in YAML `state` using the qualified name, such as `FilterNotifications: { type: Material.SnackbarHostState }`. Pass the object to a matching factory parameter with `state: { ref: FilterNotifications }`. Event handlers can use the generated `state.FilterNotifications` property to show or dismiss a notification. [Material YAML example](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

An app can register its own factory in the same way. The carousel sample registers `DemoScroll`, passes two nested widgets and a switch binding to `DemoScroll.HorizontalViewport`, and writes the outer offset back to a float binding. The same viewport implementation backs the Gallery's **Carousel in a custom viewport** example. Use **Show YAML source** to see the declaration. Run the compiled sample with `dotnet run --project samples/Duxel.Material3.Sample -c Release -- --scroll-viewport`. [App registration](../samples/Duxel.Material3.Sample/DemoWidgetSet.cs) · [YAML declaration](../samples/Duxel.Material3.Sample/CustomCarouselViewport.duxel) · [Viewport implementation](../samples/Shared/DemoHorizontalScroll.cs)

`DemoScroll.VerticalViewport` uses the same app-local registration. Its C# implementation uses `UiVerticalScrollViewport.Begin` to clip the custom layout and share the vertical drag, wheel, and fling route. The viewport's `Connection` can observe or consume scroll and release velocity. The caller positions its children using `Scope.Offset`. The Gallery's **App bar in a custom vertical viewport** example includes both C# and YAML. Run the compiled sample with `dotnet run --project samples/Duxel.Material3.Sample -c Release -- --vertical-scroll-viewport`. On Linux, pass an installed font file path as the first argument after `--`, followed by `--vertical-scroll-viewport`. [YAML declaration](../samples/Duxel.Material3.Sample/CustomVerticalViewport.duxel) · [Viewport implementation](../samples/Shared/DemoVerticalScroll.cs)

An options class with `[UiDslOptions]` and one public constructor can be passed as a YAML mapping. Use lower camel case for its constructor parameter names, such as `durationSeconds` for `DurationSeconds`. Options can contain scalar literals, enum values, other annotated options, and arrays of annotated options. Write an array as a sequence of mappings. Omitting an optional field uses its C# default. The generator validates the mapping and emits direct constructor calls. [App bar options](../src/Duxel.Material3/AppBarMotionOptions.cs) · [YAML example](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)
