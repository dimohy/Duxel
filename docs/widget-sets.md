# Duxel widget sets

[한국어](widget-sets.ko.md)

| Widget set | NuGet reference | Factory and theme | YAML import |
| --- | --- | --- | --- |
| Dux | Platform host | `Dux` | `Dux` |
| Fluent 2 | `Duxel.Fluent2` | `Duxel.Core.Fluent`, `Duxel.Fluent2.Fluent2Theme` | `Fluent` |
| Material 3 | `Duxel.Material3` | `Duxel.Material3.Material`, `Material3Theme` | `Material` |

**C#** — Start with [one platform host](getting-started-fba.md). It brings in the common runtime. Add only the widget sets you use. The Fluent 2 package carries its icon fonts.

**YAML** — [Duxel.Dsl](dsl.md#use-duxeldsl) brings in both desktop hosts and selects one for the build. Add the widget packages at the same version. Each Gallery package includes both designs for demonstration.

## Packages in 0.4.772

| Purpose | Package IDs |
| --- | --- |
| Shared runtime | [`Duxel.App`](https://www.nuget.org/packages/Duxel.App/0.4.772) |
| Platform hosts | [`Duxel.Windows.App`](https://www.nuget.org/packages/Duxel.Windows.App/0.4.772), [`Duxel.Linux.App`](https://www.nuget.org/packages/Duxel.Linux.App/0.4.772) |
| Optional widget sets | [`Duxel.Fluent2`](https://www.nuget.org/packages/Duxel.Fluent2/0.4.772), [`Duxel.Material3`](https://www.nuget.org/packages/Duxel.Material3/0.4.772) |
| Gallery apps | [`Duxel.Gallery`](https://www.nuget.org/packages/Duxel.Gallery/0.4.772), [`Duxel.Gallery.Linux`](https://www.nuget.org/packages/Duxel.Gallery.Linux/0.4.772) |
| YAML compiler | [`Duxel.Dsl`](https://www.nuget.org/packages/Duxel.Dsl/0.4.772) |

Set `Design` to `Material3Theme.Light` or `Material3Theme.Dark`. Use `Material3Theme.Create` to change the color scheme or `Material3Theme.Scope` for a subtree. [Material 3 components and interactions](material3-coverage.md)

## Fluent 2 density and resizable panes

The 0.4.773 source tree adds [Fluent2Density](../src/Duxel.Fluent2/Fluent2Density.cs), [Dux.SplitView](../src/Duxel.Core/UiSplitView.cs) and [ui.Splitter](../src/Duxel.Core/UiImmediateContext.Splitter.cs). These APIs require a build containing those changes. The 0.4.772 packages linked above predate them.

Use one preset for the whole workspace. Keep the folder, selection, filter and split ratios outside the controls you rebuild. Use the preset's `SearchBoxSize`, `DropdownSize` and `TreeSize` when choosing controls. Pass `density.Toolbar` to `Fluent.Toolbar` for a group of independent commands. Its `Spacing` leaves room between selected buttons without adding tab stops. An ordinary `UiToolbarOptions` still defaults to zero spacing for joined groups.

| Duxel preset | Window padding | Button | Command gap | Input | Toolbar | Row | Pane gap |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Standard | 16 | 36 | 6 | 32 | 56 | 34 | 12 |
| Compact | 8 | 28 | 4 | 24 | 40 | 26 | 8 |

These are logical units in Duxel. Choose comfortable targets for touch and keep the system text scale. See [Windows compact sizing](https://learn.microsoft.com/windows/apps/develop/ui/controls/compact-sizing), [Fluent layout](https://fluent2.microsoft.design/layout) and [toolbar grouping](https://fluent2.microsoft.design/components/web/react/core/toolbar/usage).

~~~csharp
using Duxel.Core;
using Duxel.Fluent2;

var density = Fluent2Density.Compact;
var design = density.Apply(Fluent2Theme.Light);
var share = new UiState<float>(.35f);
var panes = Dux.SizedBox(
    Dux.SplitView("Preview width", share.Binding,
        Dux.Center(Fluent.Body1("Preview")),
        Dux.Center(Fluent.Body1("Details")),
        new(UiSplitDirection.Columns, MinimumFirst: 112, MinimumSecond: 112,
            Thickness: density.Gutter, ResetRatio: .35f)),
    width: 720, height: 104);
~~~

Set the app's `Design` to `design` and place `panes` inside a bounded layout. The binding holds the first pane's share of the space left after the grip. `Columns` sizes left and right. `Rows` sizes top and bottom. Drag the grip anywhere along its length, or focus it and use arrow keys, Home or End. A double-click restores the optional reset ratio. Try it in the [Gallery container examples](../samples/Duxel.Gallery/LayoutPage.cs).

For a custom canvas, call `density.BeginRoot(ui)` before the first control. For full-width bars, use `edgeToEdge: true` and inset their contents once. Take one screen rectangle and pass it to `ui.Splitter(label, area, ref shareValue, options)`. Use the returned `First`, `Grip` and `Second` rectangles for this frame. Place each heading and body from its own pane origin. Changing the cursor also changes where the next line starts. Give icon commands an accessible name, tooltip, visible focus and keyboard route. Test adjacent selected states, long text, minimum widths, scale changes and the final pointer position on release.

For a shortcut that opens a text box, call `ui.RequestFocus(target)` before rendering that widget in the same frame. Disabled and clipped inputs cannot take the request. Use `UiSearchBoxOptions.DisplayTransformation` to return a list of `UiTextDisplayEdit` changes while keeping the original query.

Manage density and theme separately. In 0.4.773, [ui.SystemColorScheme](../src/Duxel.Core/UiImmediateContext.cs) reports the host preference even when the app selects a different theme. It returns `null` if the host provides no preference. Use this value in System mode and preserve explicit Dark or Light choices. On a visible change, call `ui.RequestTheme(design.Theme, new UiThemeTransition(center))` with the center of the theme button's actual bounds.

The NuGet build of this version supplies the glyph maps for both `[UiFluentIcon]` faces. An explicit `AdditionalFiles` map for either face takes precedence for that face.

## Run Material 3 filters

```sh
dotnet run --project samples/Duxel.Material3.Sample
dotnet run --project samples/Duxel.Material3.Sample -- --dark
```

On Linux, put an installed font path before the optional flag, for example `dotnet run --project samples/Duxel.Material3.Sample -- "$(fc-match -f '%{file}' sans-serif)" --dark`. Compare the [view](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) with the [entry point](../samples/Duxel.Material3.Sample/Program.cs).

## Use two sets or add another

When both widget sets are present, [qualify ambiguous names](dsl.md#use-duxeldsl). The compiler reports missing groups at the YAML line that uses them.

A widget package can declare a public static factory using an assembly attribute such as `[assembly: AssemblyMetadata("Duxel.Dsl.WidgetSet.Example", "Example.Controls")]`. Public static, non-generic methods that return a `UiWidget` define the available widgets. YAML property names match the parameter names. Factories can accept scalars, named enum members, strings or nested widgets in lists, `UiBinding<T>` with `bind`, `Func<T>` with `read`, and `Action` with a handler name. The generator emits direct C# calls. [Material factory declaration](../src/Duxel.Material3/WidgetSet.cs)

A package can also register a state object by adding `AssemblyMetadata("Duxel.Dsl.Reference.<Set>.<Name>", "<Namespace>.<Type>")`. The registered class must be public and provide a public parameterless constructor. Declare it in YAML `state` using the qualified name, such as `FilterNotifications: { type: Material.SnackbarHostState }`. Pass the object to a matching factory parameter with `state: { ref: FilterNotifications }`. Event handlers can use the generated `state.FilterNotifications` property to show or dismiss a notification. [Material YAML example](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

An app can register its own factory in the same way. The carousel sample registers `DemoScroll`, passes two nested widgets and a switch binding to `DemoScroll.HorizontalViewport`, and writes the outer offset back to a float binding. The same viewport implementation backs the Gallery's **Carousel in a custom viewport** example. Use **Show YAML source** to see the declaration. Run the compiled sample with `dotnet run --project samples/Duxel.Material3.Sample -c Release -- --scroll-viewport`. [App registration](../samples/Duxel.Material3.Sample/DemoWidgetSet.cs) · [YAML declaration](../samples/Duxel.Material3.Sample/CustomCarouselViewport.duxel) · [Viewport implementation](../samples/Shared/DemoHorizontalScroll.cs)

`DemoScroll.VerticalViewport` uses the same app-local registration. Its C# implementation uses `UiVerticalScrollViewport.Begin` to clip the custom layout and share the vertical drag, wheel, and fling route. The viewport's `Connection` can observe or consume scroll and release velocity. The caller positions its children using `Scope.Offset`. The Gallery's **App bar in a custom vertical viewport** example includes both C# and YAML. Run the compiled sample with `dotnet run --project samples/Duxel.Material3.Sample -c Release -- --vertical-scroll-viewport`. On Linux, pass an installed font file path as the first argument after `--`, followed by `--vertical-scroll-viewport`. [YAML declaration](../samples/Duxel.Material3.Sample/CustomVerticalViewport.duxel) · [Viewport implementation](../samples/Shared/DemoVerticalScroll.cs)

An options class with `[UiDslOptions]` and one public constructor can be passed as a YAML mapping. Use lower camel case for its constructor parameter names, such as `durationSeconds` for `DurationSeconds`. Options can contain scalar literals, enum values, other annotated options, and arrays of annotated options. Write an array as a sequence of mappings. Omitting an optional field uses its C# default. The generator validates the mapping and emits direct constructor calls. [App bar options](../src/Duxel.Material3/AppBarMotionOptions.cs) · [YAML example](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)
