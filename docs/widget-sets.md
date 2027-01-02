# Duxel widget sets

[한국어](widget-sets.ko.md)

## Choose themes for an app

The [0.7.17 packages](#packages-in-0717) include the project SDK and common widgets.

Add one SDK element inside a `Microsoft.NET.Sdk` project. Use `<Sdk Name="Duxel.App" Version="0.7.17" />` for C# or `<Sdk Name="Duxel.Dsl" Version="0.7.17" />` for [C# and YAML](dsl.md#start-with-common-widgets).

| Target | Default theme and package | Host |
| --- | --- | --- |
| Windows | Fluent 2 · `Duxel.Fluent2` | `Duxel.Windows.App`, Vulkan |
| [macOS](macos.md) | [Liquid Glass](liquid-glass.md) · `Duxel.LiquidGlass` | `Duxel.MacOS.App`, Metal |
| Android | Material 3 · `Duxel.Material3` | Controls and assets can be packaged. This version does not include an Android rendering host. |

Restore selects the defaults from the target framework and runtime identifier (RID). A platform-neutral target like `net11.0` with no RID follows the build machine. For a different target pass, for example, `-r win-x64` or `-r osx-arm64`. Build the macOS native library on a Mac. For Linux and browser apps, reference the host and desired themes explicitly. Ordinary package references and file-based apps keep their existing explicit dependencies.

### Write the view once

In C#, `using Duxel.Core;` covers both layout and common controls. `Dux.Row`, `Dux.Column` and `Dux.SizedBox` arrange children. `Widget` uses the current theme for `Button`, `Checkbox`, `Switch`, `TextField`, `Select`, `RadioGroup`, `SegmentedControl`, `Slider`, `ProgressBar` and `Text`.

~~~csharp
using Duxel.App;
using Duxel.Core;

var enabled = new UiState<bool>(true);
using var view = Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
    Widget.Text("Profile"),
    Widget.Switch("Notifications", enabled.Binding));
DuxelApp.Run(DuxelApp.Options(view, "Settings", 480, 300));
~~~

Use `Widget.Text("Profile", UiTextRole.Title)` to let the theme choose the typeface and line height. Use `Title` for a heading, `Subtitle` for a subheading and `Description` for supporting text that wraps. For body text, call `Widget.Text("Name")` without a role. Liquid Glass uses 13 pt for body text and checkbox labels and 16 pt for page headings at the default text scale. User text scaling still applies.

In YAML, use names like `Column`, `Text` and `Switch` without imports or prefixes. See the [view](../tests/Fixtures/WidgetThemes/Profile.duxel) and its [entry point](../tests/Fixtures/WidgetThemes/Program.cs).

### Switch themes at runtime

To offer more choices, add matching versions of the other theme packages you want to ship. For example, these two lines in an `<ItemGroup>` give a Windows app all three themes.

~~~xml
<PackageReference Include="Duxel.Material3" Version="0.7.17" />
<PackageReference Include="Duxel.LiquidGlass" Version="0.7.17" />
~~~

The source generator registers the themes referenced by the application. Populate the picker from `Widget.Themes` and start with `Widget.DefaultTheme`. Create the view once and pass the selected name to `Choose`. Input state and callbacks stay on the same view.

~~~csharp
var name = new UiState<string>("Duxel");
using var view = Widget.Theme(Widget.TextField("Name", name.Binding), Widget.DefaultTheme.Compile());
void Choose(string theme) => view.ApplyDesign(Widget.GetTheme(theme).Compile());
~~~

Use `Fluent`, `Material` or `Glass` directly for features specific to a design system. For example, `Glass.Stepper` keeps its Liquid Glass appearance when the common controls change themes.

## Choosing a color in Fluent 2

Open **Input and selection** in Gallery 0.7.3 to try `SwatchPicker` and `ColorPicker`. Both examples use C# with `Duxel.Fluent2`.

```csharp
var selected = new UiState<string?>("sea");
var palette = Fluent.SwatchPicker("Palette", selected.Binding, new UiColorSwatch[]
{
    new("sea", "Sea", new(15, 108, 189)),
    new("leaf", "Leaf", new(16, 124, 16))
}, new(Shape: UiSwatchShape.Circular));

var color = new UiState<UiHsvColor>(new(208, .92f, .74f));
var picker = Fluent.ColorPicker(color.Binding);
```

Use `SwatchPicker` for a fixed palette. Move focus with the arrow keys and commit with Space or Enter. Localizing the label preserves the selected key. `Columns` limits how many swatches fit on one row.

Use `ColorPicker` for a custom color. Move horizontally to set saturation and vertically to set brightness. The sliders adjust hue and opacity. Pass `new(ShowAlpha: false)` as the second argument to hide opacity. Read the current color with `color.Value.ToColor()`. For a custom layout, share the binding between `Fluent.ColorArea`, `Fluent.ColorSlider` and `Fluent.AlphaSlider`.

## Contextual help in Fluent 2

In Gallery 0.7.3, open **Alerts and progress**. Use `Fluent.InfoButton("Opacity", new UiFluentWrappedText("Zero is transparent."))` beside a field. Give the button an accessible name that describes the information.

For a walkthrough, pass a `UiTeachingStep[]` to `Fluent.TeachingPopover`. Each step has a title and a description. Pass translated button labels in `UiTeachingPopoverOptions`. Only **Done** on the final step calls `completed`. Escape closes the walkthrough and the next visit starts at the first step.

`UiPopoverOptions.Viewport` controls how much space the popover can use. The default `Auto` measures the full content, including the actions. When there is too little room above a button but enough below, the popover opens below. Near the bottom it can open above. If neither side fits, a supported Windows host can display an owned popup outside the window. Use `Window` to stay inside the client area, or `WorkArea` to use the monitor's work area from the start. Hosts without owned popup support use the in-window layout. Keep scrolling available for content larger than the available space.

~~~csharp
var guide = Fluent.TeachingPopover("Tour",
    new UiTeachingStep[] { new("Search", "Enter a widget name in the search box.") },
    new(Popover: new UiPopoverOptions(Width: 328, WithArrow: true)
    {
        Viewport = UiPopoverViewport.Auto
    }));
~~~

See the Fluent 2 guidance on [popover placement](https://fluent2.microsoft.design/components/web/react/core/popover/usage) and [teaching popovers](https://fluent2.microsoft.design/components/web/react/core/teachingpopover/usage).

## Code editor and formatted labels

**Highlighting a source range in CodeView**

Use `UiCodeLanguages.FromFileName` to choose highlighting for Java, SQL, XML, JSP, JavaScript, JSON, HTML, C# or YAML. It checks the extension without reading a file. Unknown extensions use plain text. XML mapper files can contain SQL inside statement elements.

```csharp
var view = new UiCodeView(source, new UiCodeViewOptions(Wrap: false, MaximumVisibleLines: null)
{
    Language = UiCodeLanguages.FromFileName("Orders.java"),
    Compact = true,
    FirstLineNumber = 19,
    InitialLine = 24,
    Highlight = new UiCodeLineHighlight(24, 26)
});
```

Here `source` begins on line 19 of the file. The marker aligns with line 24 and the highlight includes lines 24 through 26. `InitialLine` scrolls once when the excerpt opens. Call `view.RevealLine(24)` to return to the marker without moving the text selection.

In **CodeView** or **CodeEditor**, move to the start of the document and press **Shift+Down** to select one row at a time. At the start of the final row, press **Shift+Down** once more to include the closing brace when you copy. Press **Down** alone to clear the selection.

In Gallery 0.7.3, open **CodeEditor** and type `Fluent.Button(`. The active parameter appears in bold with a description. Enter `"Save", ` to move to `activated`. The Gallery reads the public Fluent, Material and Dux declarations at build time. To supply your own signatures, register one parameter array per overload. This small example handles one method.

~~~csharp
var source = new UiState<string>("Fluent.Button(");
UiCodeParameter[][] buttons =
[
    [new("label", "string label", "The text on the button."),
     new("activated", "Action? activated = null", "Called when the user invokes the button."),
     new("identity", "UiWidgetIdentity identity = UiWidgetIdentity.Instance")]
];

var editor = Dux.CodeEditor("C#", source.Binding, new(Height: 220, Wrap: true)
{
    SignatureHelp = request => request.GetCSharpCall() is { Name: "Fluent.Button" } call
        ? call.Describe(buttons) : null,
    Completions = request => request.GetCSharpCall() is { Name: "Fluent.Button" } call
        ? call.CompleteNames(request, buttons) : null
});
~~~

| While editing | Action |
| --- | --- |
| Ctrl+Space | Request suggestions at the caret. In a call, complete an unused named argument. |
| Up / Down, Enter or Tab | Select a suggestion and insert it. |
| Esc | Dismiss the list, then the parameter hint. |
| Ctrl+Shift+Space | Reopen the hint for the current call. |
| Alt+Up / Down | Switch between matching overloads. |

![The active callback and named argument suggestions in the Gallery](images/gallery-codeeditor-signature.png)

`GetCSharpCall()` reads the editor's tokens. Commas in strings, comments and nested calls do not advance the outer argument. It matches positions and names without inferring C# expression types. For another language supply `UiCodeSignatureHelp` directly. Both the replacement range in `UiCodeCompletionList` and the highlight in `UiCodeSignature` use UTF-16 offsets. The replacement range refers to the source and the highlight refers to `Label`. Return `null` where the feature does not apply. See the [editor options](../src/Duxel.Core/UiCodeEditor.cs), [C# call helper](../src/Duxel.Core/UiCSharpCall.cs) and [live YAML editor](dsl.md#edit-yaml-in-the-gallery).

For formatted text at the natural height of a label, choose `Dux.MarkdownLabel`. Use `Dux.InlineText` for a mix of custom colors, weights and code. The result wraps as a single accessible label. The system palette takes precedence in high contrast. Use `MarkdownView` for tables, images and interactive links.

~~~csharp
var summary = Dux.MarkdownLabel("**Save** edits to `Note`.");
var status = Dux.InlineText([
    new("Ready  ", UiInlineTextWeight.Bold) { Color = new(30, 140, 105) },
    .. UiInlineTextRun.Code("string label"),
    new("  Button caption")
]);
~~~

[Example of an API reference with formatted labels](images/gallery-codeeditor-reference.png) · [Label implementation](../src/Duxel.Core/UiInlineText.cs)

## Packages in 0.7.17

| Purpose | Package IDs |
| --- | --- |
| Shared runtime | [`Duxel.App`](https://www.nuget.org/packages/Duxel.App/0.7.17) |
| Platform hosts | [`Duxel.Windows.App`](https://www.nuget.org/packages/Duxel.Windows.App/0.7.17), [`Duxel.Linux.App`](https://www.nuget.org/packages/Duxel.Linux.App/0.7.17), [`Duxel.MacOS.App`](https://www.nuget.org/packages/Duxel.MacOS.App/0.7.17), [`Duxel.Browser.App`](https://www.nuget.org/packages/Duxel.Browser.App/0.7.17) (.NET 11) |
| Speech | [`Duxel.Speech`](https://www.nuget.org/packages/Duxel.Speech/0.7.17) |
| Optional widget sets | [`Duxel.Fluent2`](https://www.nuget.org/packages/Duxel.Fluent2/0.7.17), [`Duxel.Material3`](https://www.nuget.org/packages/Duxel.Material3/0.7.17), [`Duxel.LiquidGlass`](https://www.nuget.org/packages/Duxel.LiquidGlass/0.7.17) |
| Gallery apps | [`Duxel.Gallery`](https://www.nuget.org/packages/Duxel.Gallery/0.7.17), [`Duxel.Gallery.Linux`](https://www.nuget.org/packages/Duxel.Gallery.Linux/0.7.17) |
| YAML compiler | [`Duxel.Dsl`](https://www.nuget.org/packages/Duxel.Dsl/0.7.17) |

Set `Design` to `Material3Theme.Light` or `Material3Theme.Dark`. Use `Material3Theme.Create` to change the color scheme or `Material3Theme.Scope` for a subtree. [Material 3 components and interactions](material3-coverage.md)

## Fluent 2 density and resizable panes

Duxel 0.4.773 adds [Fluent2Density](../src/Duxel.Fluent2/Fluent2Density.cs), [Dux.SplitView](../src/Duxel.Core/UiSplitView.cs) and [ui.Splitter](../src/Duxel.Core/UiImmediateContext.Splitter.cs).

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

Manage density and theme separately. In 0.7.3, [ui.SystemColorScheme](../src/Duxel.Core/UiImmediateContext.cs) reports the host preference even when the app selects a different theme. It returns `null` if the host provides no preference. Use this value in System mode and preserve explicit Dark or Light choices. On a visible change, call `ui.RequestTheme(design.Theme, new UiThemeTransition(center))` with the center of the theme button's actual bounds.

The NuGet build of this version supplies the glyph maps for both `[UiFluentIcon]` faces. An explicit `AdditionalFiles` map for either face takes precedence for that face.

## Custom buttons at fixed coordinates

Use [`ButtonAt`](../src/Duxel.Core/UiImmediateContext.ButtonWidgets.cs) when your editor already knows the bounds and paints its own controls. Use a stable ID and a descriptive accessible label, even for an icon. The layout cursor stays in place.

```csharp
var bounds = new UiRect(12, 12, 76, 27);
var tab = ui.ButtonAt("profile-tab", bounds, "Profiler");
var draw = ui.GetWindowDrawList();
var fill = tab.Held ? new UiColor(31, 51, 81)
    : tab.Hovered ? new UiColor(53, 83, 129) : new UiColor(43, 70, 111);
draw.AddRectFilledRounded(bounds, fill, ui.WhiteTextureId, 5, draw.GetClipRect());
if (tab.FocusVisible) draw.AddRect(bounds, new UiColor(170, 211, 255), 5, 2);
ui.DrawTextAligned(bounds, "Profiler", new UiColor(230, 237, 249),
    UiItemHorizontalAlign.Center, UiItemVerticalAlign.InkCenter, 13);
```

Run the command when `tab.Activated` is true. Releasing the pointer outside cancels the click. Tab moves focus, Enter activates on press, and Space activates on release. Set `keyboardNavigation: false` while a game owns the keyboard. `InkCenter` centers the visible glyphs, including descenders. Use `Center` for the full line box. Both modes work with `DrawTextAlignedWithShortCache` for frequently changing values.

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
