# Duxel DSL

Write Duxel views in YAML and save them as `.duxel` files. The `Duxel.Dsl` source generator compiles the views, typed state, and bindings into C# at build time. For package dependencies and themes, see [widget sets](widget-sets.md).

## Start with common widgets

This example uses matching 0.7.6 packages built from this checkout. For the published 0.7.3 packages, see [Quick Note](#run-quick-note).

Save these three files in one directory on Windows or macOS. With a NuGet source containing the 0.7.6 packages, run `dotnet run`. See [which theme ships with the app](widget-sets.md#choose-themes-for-an-app).

**Profile.csproj**

~~~xml
<Project Sdk="Microsoft.NET.Sdk">
  <Sdk Name="Duxel.Dsl" Version="0.7.6" />
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
~~~

**Profile.duxel**

~~~yaml
schema: 1
screen: Profile
state:
  Name: "Duxel"
  Alerts: true
view:
  Column:
    - $spacing: 8
    - Text: { text: Profile }
    - TextField: { label: Name, value: { bind: Name } }
    - Switch: { label: Notifications, value: { bind: Alerts } }
    - Button: { label: Save, onClick: Save }
~~~

**Program.cs**

~~~csharp
using Duxel.App;
using Duxel.Generated.Views;

using var profile = ProfileView.Create(
    onSave: state => Console.WriteLine(state.Name.Value),
    requestFrame: DuxelApp.RequestFrame);
DuxelApp.Run(DuxelApp.Options(profile.View, "Profile", 480, 320));
~~~

Omit `using` in a shared view. `Column`, `Row` and `SizedBox` arrange the layout. `Text`, `Switch` and `Button` follow the active theme. Change the theme on the existing view to keep its values and handlers.

For a theme-specific control, qualify just that call, such as `Glass.Card`, or import `using: [Glass]`. Explicit imports and local components are checked first. A name with no match falls back to common widgets and layouts. Resolve a collision with a name like `Widget.Button` or `Glass.Button`. An explicit `using: []` disables the implicit lookup. Adding another theme package does not add a YAML import.

The same rules apply to reference types in `state`. For example, the [shader sample](../samples/Duxel.Gallery/YamlExamples/MaterialShaderText.duxel) uses `type: ShaderBrush`. With `using: [Glass]` you can write `type: Toaster` as in the [notification sample](../samples/Duxel.Gallery/YamlExamples/GalleryGlassToaster.duxel). In the Gallery, press Ctrl+Space after `type:` to see the types available in the preview.

## Run Quick Note

Install the [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) and use a graphical desktop with Vulkan. Clone Duxel and run these commands from the repository root. Keep [the YAML view](../samples/fba/fluent_dsl_quickstart/QuickNote.duxel) beside [the C# entry file](../samples/fba/fluent_dsl_quickstart/app.cs). This Fluent 2 sample uses [Duxel.Dsl 0.7.3](https://www.nuget.org/packages/Duxel.Dsl/0.7.3). The package adds the adjacent `.duxel` files to the build and watcher.

~~~powershell
dotnet run --file samples/fba/fluent_dsl_quickstart/app.cs
dotnet watch --file samples/fba/fluent_dsl_quickstart/app.cs
~~~

Use one command at a time. On Linux, pass an installed font and run in a graphical session. [Linux prerequisites](linux-platform.md)

~~~bash
dotnet run --file samples/fba/fluent_dsl_quickstart/app.cs -- "$(fc-match -f '%{file}' sans-serif)"
DOTNET_USE_POLLING_FILE_WATCHER=1 dotnet watch --file samples/fba/fluent_dsl_quickstart/app.cs -- "$(fc-match -f '%{file}' sans-serif)"
~~~

Use polling for checkouts on Windows-mounted drives in WSL.

Follow the [Quick Note Hot Reload example](../README.md#update-the-running-app-with-dotnet-watch) to edit the heading and spacing with the app open.

### What changes while the app runs

| Edit | What to expect |
| --- | --- |
| Change a label or spacing, or fix a YAML error | A YAML error reports `DUXFD001` at the offending line. Correct it and save to apply the edit. The running view keeps its input and preview. |
| Change a binding's type | Stop `dotnet watch`, update the state declaration and the control that binds to it, then start the app again. The new process uses the YAML initial values. |
| Add a `.duxel` screen | Add the file next to the entry file or under its configured `DuxelViewFiles` path. Restart `dotnet watch` to discover the new generated view. |

## Edit YAML in the Gallery

Run `./run-gallery.ps1` and open **YAML playground → A live note**. You can also choose **Edit YAML** from a widget page. Among the 74 editable examples, **Widget themes** shows the common controls together. Open one control under **Common controls** to edit it on its own. The [lesson list](../samples/Duxel.Gallery/GalleryYamlLessons.cs) maps each widget to a working `.duxel` file.

~~~yaml
schema: 1
screen: GalleryNote
state:
  Note: "Duxel"
view:
  Column:
    - $spacing: 12
    - Text: { text: "Quick note" }
    - TextField:
        label: "Note"
        value: { bind: Note }
    - Text: { text: { read: Note } }
    - Button: { label: "Save", onClick: Save }
~~~

1. Change `$spacing` from 12 to 24. The preview updates as you type. In a new row, enter `- But` and press Tab to insert a Button. Inside the mapping, press Ctrl+Space to see the remaining properties. Enter accepts a suggestion and Esc closes the list.
2. Type in the **Note** field in the preview. The input writes to `Note` through `bind`. The next line reads that same state. Click **Save** to inspect the action name. The playground records the call. Your app supplies its handler in C#.
3. Remove the closing brace on the last line. The diagnostic points to the edit and the last valid preview stays available. Restore the brace to continue. **Reset example** restores the selected lesson. **Copy YAML** copies your current source.

![A live note using Column, Text, TextField and Button without imports, alongside its preview](images/gallery-yaml-playground.png)

### What runs in NativeAOT

The [playground](../samples/Duxel.Gallery/GalleryYamlPreview.cs) parses the edited YAML at runtime. It resolves supported controls and bindings through [adapters generated at build time](../samples/Duxel.Gallery/Gallery.Yaml.targets). You can change the YAML, state and action names after publishing the Windows Gallery with NativeAOT. The preview cannot compile arbitrary C# or load a new application-specific control. To add your own code, put the copied view next to a [C# entry file](../samples/fba/fluent_dsl_quickstart/app.cs), implement the actions for that screen and rebuild the app with `Duxel.Dsl`.

[Editor shortcuts and signature help](widget-sets.md#code-editor-and-formatted-labels) · [Editable note source](../samples/Duxel.Gallery/YamlExamples/GalleryNote.duxel)

## Use Duxel.Dsl

The file-based examples below use the published **0.7.3** packages. That version requires explicit imports for short names. For 0.7.6, [start with common widgets](#start-with-common-widgets).

For Fluent 2, add these directives and use `using: [Fluent, Dux]` in the `.duxel` view.

~~~csharp
#:package Duxel.Dsl@0.7.3
#:package Duxel.Fluent2@0.7.3
~~~

For Material 3, add these directives and use `using: [Material, Dux]` in the `.duxel` view.

~~~csharp
#:package Duxel.Dsl@0.7.3
#:package Duxel.Material3@0.7.3
~~~

Both use `DslHost.Run(options, args)` from `Duxel.Generated.Views`. When moving an existing app to a release that provides `Duxel.Dsl`, replace the `Duxel.FluentDsl` package reference with `Duxel.Dsl` and use the same release version for the widget packages. Keep the existing `.duxel` files and their imports. The previous `FluentDslHost.Run` entry point remains available for existing apps.

For Liquid Glass in 0.7.3, reference `Duxel.Dsl` and `Duxel.LiquidGlass` at 0.7.3 and add `using: [Dux, Glass]`. The [0.7.6 view](liquid-glass.md#write-a-yaml-view) imports only `Glass`.

For a reproducible build, pin both references as shown above. To follow the latest stable packages, use `@*` on **both** references. Use `@*-*` to include prereleases. [NuGet floating versions](https://learn.microsoft.com/en-us/nuget/concepts/dependency-resolution#floating-versions) can resolve different versions for different packages. Check the resolved versions before adopting an update. To refresh the restore, run this in the entry file directory and then start the app again.

~~~sh
dotnet restore app.cs --force-evaluate --no-http-cache
~~~

## Run the six-screen example

~~~sh
dotnet run --file samples/fba/fluent_dsl/app.cs
~~~

On Linux, append `-- "$(fc-match -f '%{file}' sans-serif)"` here as well.

The [FBA entry](../samples/fba/fluent_dsl/app.cs) sets `DuxelViewFiles=Views/**/*.duxel` to include all six screens. Use `#:include Actions/*.cs` for their C# actions. Both paths are relative to the entry file. You can also give `DuxelViewFiles` a semicolon-separated list of individual paths. The package forwards the YAML files to the compiler and watcher. Project-based apps can use `AdditionalFiles`.

The same entry calls `DslHost.Run(options, args)` on each platform. During the build, the package selects the desktop host for the current operating system or the explicit runtime identifier. On Linux it takes the installed font path from the command line. The 0.7.6 source also selects the [AppKit and Metal host](macos.md) on macOS. Use matching packages built from that source for Mac support. Add `using: [Glass]` for short names of macOS-specific controls.

| Open | Try | YAML |
| --- | --- | --- |
| Settings | Edit the email address, turn notifications on, and select Save. | [NotificationSettings](../samples/fba/fluent_dsl/Views/NotificationSettings.duxel) |
| Notes | Write a multiline draft, mark it for follow-up, then review or clear it. | [WorkNotes](../samples/fba/fluent_dsl/Views/WorkNotes.duxel) |
| Progress | Move the slider to update the progress bar, then record or reset the value. | [TransferProgress](../samples/fba/fluent_dsl/Views/TransferProgress.duxel) |
| Checklist | Mark the requirements and evaluate them to update the status badge. | [ReleaseChecklist](../samples/fba/fluent_dsl/Views/ReleaseChecklist.duxel) |
| Tools | Use the four buttons in a two-column grid to change a counter. | [QuickTools](../samples/fba/fluent_dsl/Views/QuickTools.duxel) |
| About | Open a second read-only view alongside the interactive samples. | [About](../samples/fba/fluent_dsl/Views/About.duxel) |

The app keeps one instance of each screen, so drafts, checkbox values, and other state survive navigation.

## Screens in action

These screenshots show the Windows FBA after using each sample.

| Work notes | Transfer progress |
| --- | --- |
| ![Two-line draft with a follow-up checkbox and a review result](images/fluent-dsl-notes.jpg) | ![Slider and progress bar set to 67.5 percent with the recorded value below them](images/fluent-dsl-progress.jpg) |
| **Release checklist** | **Quick tools** |
| ![Three completed requirements and a Ready badge](images/fluent-dsl-checklist.jpg) | ![Two-column tool grid with the counter at two after doubling](images/fluent-dsl-tools.jpg) |

## Write a view

```yaml
schema: 1
screen: Settings
state:
  Email: ""
  Status: Ready
view:
  Column:
    - $spacing: 12
    - TextField: { label: Email address, value: { bind: Email } }
    - Button: { label: Save, onClick: Save }
    - Text: { text: { read: Status } }
```

See the [common controls](../samples/Duxel.Gallery/YamlExamples/GalleryWidgetThemes.duxel) and [radio group](../samples/Duxel.Gallery/YamlExamples/GalleryWidgetRadioGroup.duxel) examples for these properties.

| Common control | YAML properties |
| --- | --- |
| `Text` | Set `text` to a string or `{ read: Name }`. |
| `Button` | Use `label` and `onClick` for an action. Optionally mark the main action with `role: Primary`. |
| `TextField` | `label`, a string binding in `value`, optional `maxLength` and `width` |
| `Switch`, `Checkbox` | `label` and a boolean binding in `value` |
| `Select` | `label`, `selection` and `items`. Each item has a `value` and `text`. |
| `RadioGroup`, `SegmentedControl` | `label`, `selection` and `items`. Each item has a `value` and a `label`. |
| `Slider` | `label` and a float binding in `value`, optional `minimum`, `maximum`, `step` and `width` |
| `ProgressBar` | `label`, `progress` with a value from 0 to 1, optional `width` |

In 0.7.6 this view follows the active theme. Use `Fluent.Input` for a Fluent 2 field. To use `Input` as a short name throughout a file, add `using: [Fluent]`. That import also makes `Button` a Fluent 2 control. Write `Widget.Button` to keep an individual button theme-aware.

### Display two themes together

Use `Text` when switching the active theme, even if the app references multiple packages. To display two designs at once, qualify those controls. This 0.7.6 example references both `Duxel.Fluent2` and `Duxel.Material3`.

~~~yaml
schema: 1
screen: Mixed
view:
  Column:
    - Fluent.Text: { text: Fluent title }
    - Material.Text: { text: Material title }
~~~

### Theme-specific options and layout

Use `Fluent.Menu` to attach a menu to your own `anchor` widget. Bind `expanded` to a boolean and `selected` to a string, and pass the available values through `choices`. To handle an outside press, Escape or an accessibility collapse, set `onDismissRequest` to an action that clears the open state when the menu should close. Set `useWindowWorkArea: true` to respect the host window's work area. `Dux.Menu` supports the same bindings and uses the active theme.

Set `dismissOnBack: true` to send the same dismissal request for the desktop Back command or Alt+Left, independently of Escape.

Set `maximumWidth` to cap a controlled `Fluent.Menu` or `Dux.Menu` in logical units. The menu lays out rows inside that width, subject to the available window area.

`Fluent.TabList` uses each unique label as its selection value. Bind `selected` to a nullable string. Pass `scroll` to enable horizontal scrolling, and set `edgePadding`, `minimumTabWidth`, or `centerSelectedTab` inside it to adjust the tab layout.

Bind `scroll.offset` to read or set the scroll position from the reading start. Bind `maximumOffset`, `viewportWidth` and `isAnimating` to monitor it. `animateSelection: true` animates automatic scrolling when the selected tab changes. Bind `animatedTarget` to a nullable float for explicit scroll requests. Set it to a logical destination, and the row clears it when taking the request.

A horizontal touch swipe continues scrolling after release. Touch the row to stop it, or set `scroll.touchFling: false` to stop at the release position.

Accessibility tools can scroll the row and reveal clipped tabs. Set `scroll.fillViewportWidth: true` to fill the width even when the tabs fit. Use `showEdgeActions` and `showOverlayScrollbar` to control the two desktop scroll affordances.

Write a single child directly under containers such as `Padding`. For containers such as `Column`, list the widgets in display order. When the container has options, put them in the first list item, such as `- { columns: 2, spacing: 8 }` for `UniformGrid`. The explicit `child` and `children` mapping forms also work. Use one form per container.

Prefix a built-in layout property with `$` to distinguish it from child widgets at the same indentation. A `$` property can appear among the children in sequence form. In mapping form, `$spacing` is an alias for `spacing`. Use each property at most once.

```yaml
Column:
  - $spacing: 8
  - Text: { text: Title }
  - Text: { text: Description }
```

| Widget | YAML properties |
| --- | --- |
| `Column`, `Row` | `children`, optional `spacing` |
| `Padding` | `all`, `child` |
| `Wrap` | `children`, optional `spacing` and `runSpacing` |
| `UniformGrid` | `columns` (positive integer), `children`, optional `spacing` on both axes and `rowHeight` |
| `Stack` | `children`, optional `fit` of `Loose`, `Expand`, or `Passthrough`. Give `Expand` a bounded width and height. Later children draw above earlier children. |
| `SizedBox` | `child`, optional `width` and `height` |
| `ScrollView` | `child`, optional `axis: Vertical`, `Horizontal`, or `Both`, optional `width` and `height`, and optional `allowMouseContentDrag: true` for vertical mouse dragging. Use `stableScrollbarGutter: true` to reserve space on each enabled axis so the viewport keeps its size as content changes. Set `ownsWheelInput: true` to scroll before drawing the contents of a single pane, such as a menu. Leave it off if a child also handles the wheel. |
| `PageSwitch` | `selected: { ref: Page }` references an integer state. `children` lists pages in order, starting at index 0. |
| `Animate` | `active: { ref: Moving }` selects a visual pose for one child. See [Animate a widget](#animate-a-widget). |
| `Fluent.Text` | `text` (literal or `read`), optional typography `style` and `options` |
| `Fluent.Input`, `Fluent.Textarea` | `label`, `value` (string binding), optional `maxLength`, `width`, `textLayoutState`, `onTextLayout`, and `textGeometricTransform`. Textarea also accepts `height`. |
| `Fluent.Switch`, `Fluent.Checkbox` | `label`, `value` (bool binding) |
| `Fluent.Button` | `label`, `onClick` (C# callback name) |
| `Fluent.Slider` | `label`, `value` (float binding), `minimum`, `maximum`, optional positive `step`, optional `onValueChangeFinished` action and `interactionSource` state reference |
| `Fluent.ProgressBar` | `value` (nonnegative number or float `read`), optional positive `maximum` (defaults to 100) and `height` (defaults to 2) |
| `Fluent.Badge`, `Fluent.Divider` | `text` (literal or string `read`); Divider may omit it |
| `Fluent.Card` | `title`, `child` |

Layout sizes and gaps accept finite, nonnegative numbers. `UniformGrid` needs a bounded width from its parent. Use `SizedBox` to supply one when needed. The slider range must be finite with `maximum` greater than `minimum`.

`PageSwitch` creates the selected page on demand and disposes it when the selection changes. Bind a tab row or navigation control to the same state with `{ bind: Page }`. Store values that should survive navigation in the parent screen's `state`. [Working page switch example](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

To supply a display formatter, declare `Formatter: { type: TextDisplayTransformation }` in `state` and set `displayTransformation: { ref: Formatter }` on `Fluent.Input` or `Fluent.Textarea`. Pass the callback to the generated `Create(inputFormatter: ...)` method. Its edits affect the displayed value. The binding holds the source text.

To style part of an editor's displayed text, declare `Styler: { type: TextDisplayStyling }` in `state` and set `displayStyling: { ref: Styler }`. Provide the callback with `Create(inputStyler: ...)`. It receives the text after the formatter runs, and returns the displayed UTF-16 ranges to style.

For paragraph formatting, declare `Paragraph: { type: TextDisplayParagraphStyling }` and set `displayParagraphStyling: { ref: Paragraph }` on `Fluent.Input` or `Fluent.Textarea`. Pass `Create(inputParagraph: ...)` a callback that returns `UiTextParagraphStyleRange` values. In a textarea, a range can start a new visual line while the bound text retains its original line breaks. For a single-line input, specify one range across the entire displayed value.

When the callback sets a paragraph line height, it can also set `LineHeightStyle = new(UiLineHeightAlignment.Center, UiLineHeightTrim.Both)` to center the glyphs and trim the extra space above the first line and below the last line.

For automatic wrapping in a textarea, the callback can set `Wrapping = new(UiParagraphBreakStrategy.Balanced)` on the paragraph style. The wrap policy preserves the original value.

A paragraph styling callback can set `TextDirection = UiTextParagraphDirection.Content` to determine reading direction from the displayed text. Paragraphs without a strong directional character follow the primary text locale. Use `ContentOrLtr` or `ContentOrRtl` to choose the fallback direction explicitly.

The generator creates a `SettingsState` type and a `SettingsView` factory in `Duxel.Generated.Views`. `value: { bind: Email }` on an `Input` introduces a `UiState<string>`. References to `Email` within the same view instance share that state. A widget can read an existing state with `{ read: Name }` when its value type matches. Use `state` to set an initial string, bool, or int. The mapping `{ type: float, initial: 35 }` declares a float even though the initial value is written as a whole number. A slider binding can also introduce a float state with an initial value of zero. Declare a color with `{ type: color, initial: '#346656' }` and read it from an option that accepts a color getter, such as `Material.Icon`'s `tintProvider`. A widget that accepts `UiBinding<string?>`, such as the Material 3 single-choice segmented row, can introduce a nullable string that starts at `null`. Declare it explicitly with `{ type: string?, initial: null }` to start with no selection. If the binding uses an existing non-nullable string state, a cleared selection stores an empty string. The compiler reports schema and type errors at their YAML locations.

```csharp
using var settings = SettingsView.Create(
    onSave : state => state.Status.Value = state.Email.Value,
    requestFrame : session.RequestFrame);

settings.State.Email.Value = "user@example.com";
```

Mount `settings.View` in the app. The generated `onSave` callback receives the same state the widgets edit. App logic can live in another C# file in the same compilation.

For example, `Text: { style: Body1Strong, text: office, options: { fontFeatureSettings: "'liga' 0", fontStyle: Italic } }` customizes glyph shaping while using the chosen Fluent role's metrics. Set `localeList: "ja-JP, zh-Hans"` to give the shaping engine an ordered list of languages. In C#, pass a `UiTextDefaults` to `Fluent.Text` as the third argument.

Set `textGeometricTransform: { scaleX: 1.35, skewX: -0.25 }` in the text options to widen and shear the glyphs. In C#, set `UiTextDefaults.TextGeometricTransform`. Horizontal scaling changes the text advance. Shear keeps the advance and tilts the glyph about the baseline.

A negative `scaleX` mirrors the glyphs and reverses their horizontal advance. A value of zero collapses their horizontal extent and brings the caret positions together.

Set `textMotion: Animated` in the text options to use glyph outlines with fractional sizes and positions. In C#, use `UiTextDefaults.TextMotion`. `Input` and `Textarea` accept `textMotion` directly, or `TextMotion` in their C# options. Set `textMotion: Static` to restore regular rendering within an inherited animated style.

`Input` and `Textarea` accept the same mapping directly as `textGeometricTransform`. The cursor, selection and IME composition follow the displayed text. In C#, set `TextGeometricTransform` in the editor options.

On Windows, tapping an editable `Input` or `Textarea` asks the system to show the touch keyboard according to the Windows typing settings.

`TextField` accepts `inputOptions: { keyboardOptions: { keyboardType: Email, showKeyboardOnFocus: true } }`. In C#, set `UiTextFieldOptions.KeyboardOptions`. Windows receives the layout hint for the focused editor and decides whether to show its touch keyboard. Layout hints do not restrict input. X11 sessions that select IBus and provide libibus 1.5.29 or later also receive the `capitalization` and `autoCorrectEnabled` hints. Other X11 sessions use XIM.

Set `inputOptions: { preserveLineBreaks: true }` on a Fluent `TextField` to keep CR and LF in its binding and display the value on one line. In C# set `UiTextFieldOptions.PreserveLineBreaks`. For a Fluent `SearchBox`, use `options.preserveLineBreaks` or `UiSearchBoxOptions.PreserveLineBreaks`. Unconfigured editors continue to remove line breaks from pasted text.

For a multiline `Textarea`, set `preserveLineBreaks: true` directly on the widget. In C#, set `UiMultilineInputOptions.PreserveLineBreaks`. The editor keeps CRLF and bare CR in the bound value and clipboard and starts a new row at LF.

Declare `EditorLayout: { type: TextInputLayoutState }` under `state` and pass `textLayoutState: { ref: EditorLayout }` to an editor. `onTextLayout` names an action that runs after line and caret geometry is available in the state. C# uses `UiInputOptions` or `UiMultilineInputOptions` with `TextLayoutState` and `OnTextLayout`.

## Reuse a widget from another .duxel file

Declare a reusable widget with `component`. Views in the same project can place it by name. Both files below use common controls and layouts without imports in 0.7.6.

`StatusCard.duxel`

```yaml
schema: 1
component: StatusCard
inputs:
  Title: string
  Enabled: { type: bool, bind: true }
state:
  Pinned: false
view:
  Column:
    - $spacing: 8
    - Text: { text: { read: Title } }
    - Switch: { label: Enabled, value: { bind: Enabled } }
    - Switch: { label: Pinned, value: { bind: Pinned } }
```

`Settings.duxel`

```yaml
schema: 1
screen: Settings
state:
  WifiEnabled: true
  BluetoothEnabled: false
view:
  Column:
    - $spacing: 12
    - StatusCard: { Title: Wi-Fi, Enabled: { bind: WifiEnabled } }
    - StatusCard: { Title: Bluetooth, Enabled: { bind: BluetoothEnabled } }
    - Switch: { label: Wi-Fi, value: { bind: WifiEnabled } }
```

Each placement has its own `Pinned` state. The two Wi-Fi switches share the screen's `WifiEnabled` value. A read-only input accepts a literal or `{ read: ParentState }`. An input declared with `bind: true` takes `{ bind: ParentState }` for two-way updates. With `actions: [Open]` in the component, use `onClick: Open` inside it and pass `onOpen: HandleOpen` where you place it. The screen can handle `HandleOpen` in C# or a containing component can pass it on as one of its own actions.

Place the files next to the project or file-based app to use the default discovery rule, or include both as `AdditionalFiles` or via `DuxelViewFiles` when they live in subdirectories. Component names must be unique within the compilation. Use `Components.StatusCard` if an imported widget has the same short name. The generator reports cycles during compilation and emits a C# factory called `StatusCardView.CreateWidget` for C# layouts. In a Debug session, Hot Reload of a component recreates its widget instances inside the open generated views. The screen's own state is retained.

Open **Duxel → UI composition and input → YAML components** in the Gallery to try three instances of `StatusCard`. Switch Wi-Fi, Bluetooth, or VPN on either its card or in Quick settings, then try pinning each card independently. The page displays both YAML source files.

## Bind a search box

Use `SearchBox` from the `Fluent` group and bind `text` to a string state, for example `SearchBox: { label: Search files, text: { bind: Query } }`. The clear button empties the query and discards any text still being composed by the input method. Focus stays in the search box.

To submit a query, set `options.keyboardOptions: { imeAction: Search, submittedQuery: { bind: SubmittedQuery }, onAction: SubmitSearch }`. Bind the submitted query to a separate string state. The action can read it before the user commits any composing text included by a distinct IME Search action. On Linux with X11, an input method can send this action as an `XF86Search` key symbol through XIM.

## Customize selection rows

`Dropdown` and `Combobox` accept named items for a single selection. Use `slots` for label, supporting, leading, selected-leading or trailing content. Filtering, accessibility and the collapsed field use the item's `text`. The `selection` binding stores its `value`. For a `Combobox`, also bind `text` to a string state for the editable query and put field options such as `width` under `options.field`.

If Enter arrives with an input method commit, `Combobox` updates `text` and filters the list. A subsequent Enter can select the matching item and update `selection`.

The `Dropdown`, `Combobox`, and `Select` popups fit the available window work area. When the host reports that the on-screen keyboard covers part of the window, an open list can move above the field or reduce its height and scroll. This applies to C# and YAML.

Use `Select` for a plain choice list. It takes the same `selection` binding and `items` value-and-text entries. Use `Dropdown` when a row needs icons, supporting text or custom widgets.

An open selection list closes when another desktop window becomes active. The selection binding keeps its current value.

```yaml
schema: 1
screen: WorkSite
using: [Fluent]
state:
  Site: { type: 'string?', initial: null }
view:
  Dropdown:
    label: Work site
    selection: { bind: Site }
    options: { width: 240, matchAnchorWidth: true }
    items:
      - value: main
        text: Main campus
        slots:
          supporting: { Text: { text: North entrance } }
      - { value: remote, text: Remote site, enabled: false }
```

## Animate a widget

`Animate` wraps one widget or an entire layout. A boolean state selects `from` when false and `to` when true. Duxel displays the initial pose immediately and animates subsequent state changes from the current pose.

```yaml
schema: 1
screen: Motion
state:
  Moving: false
view:
  Column:
    - Switch: { label: Move the preview, value: { bind: Moving } }
    - Animate:
        active: { ref: Moving }
        durationMs: 480
        easing: OutCubic
        from: { scale: 0.92, opacity: 0.65 }
        to: { x: 28, y: 6, scale: 1.04, rotation: -4 }
        Text: { text: Preview }
```

`x` and `y` offset the widget in UI pixels. `scale` must be positive, `rotation` is clockwise in degrees, and `opacity` ranges from 0 to 1. Unspecified values use the original position and size, zero rotation, and full opacity. Rotation and scaling pivot around the center. Translation, scaling, and rotation also move the pointer hit area. Opacity controls painting and leaves the widget present for input and accessibility.

By default, the animated widget can extend beyond its original layout bounds. Set `clipToBounds: true` under `Animate` to limit drawing and pointer input to those bounds. Parent clips and scroll viewports still apply. Pointer hits use the rotated widget's shape.

The default duration is 160 ms. Choose `Linear`, `InOutSine`, or `OutCubic`, or use `curve: [x1, y1, x2, y2]` with four Bézier control coordinates between 0 and 1. A zero duration or the system's reduced-motion setting applies the target pose immediately. The generator emits `Dux.Animate` calls for either widget set. [Material 3 YAML example](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

## Frame updates

Ordinary apps keep VSync enabled and draw when input, a resize, a view update, or an animation deadline requires it. Pass the session's `RequestFrame` to wake the app when a view changes outside an input event.

## Validate a candidate package

From the repository root, use PowerShell 7 to build the Fluent 2 examples and the Material 3 and Liquid Glass fixtures against a freshly packed `Duxel.Dsl` candidate. Use a new output directory for each run so package caches start empty.

```powershell
./scripts/Test-DslPackage.ps1 -CandidateVersion 0.0.0-ci.1 -OutputDirectory ./artifacts/dsl-candidate
```

Omit `-CandidateVersion` to verify the public versions referenced by the Fluent 2 examples. Add `-Run` on a desktop with Vulkan to check that the apps start.

To test an unpublished host update, pack the shared runtime, the three desktop hosts and the three widget sets into the same directory as `Duxel.Dsl`. Pass that directory as `-CandidateFeed` along with the DSL package version.
