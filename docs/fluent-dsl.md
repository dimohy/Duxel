# Fluent 2 YAML views

Write Fluent DSL views in YAML and save them as `.duxel` files. The compiler turns them into C# calls to the existing Fluent 2 controls and Dux layout widgets. The app uses the generated view and its typed state. The YAML parser is included with the build-time analyzer.

The compiler also supports Material 3 and third-party widget sets. Add a reference to each set your YAML imports. [Widget set guide](widget-sets.md)

## Run Quick Note

Install the [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) and use a graphical desktop with Vulkan. Clone Duxel and run these commands from the repository root. Keep [the YAML view](../samples/fba/fluent_dsl_quickstart/QuickNote.duxel) beside [the C# entry file](../samples/fba/fluent_dsl_quickstart/app.cs). The `#:package` directive references [Duxel.FluentDsl on NuGet](https://www.nuget.org/packages/Duxel.FluentDsl). The package adds the adjacent `.duxel` files to the build and watcher. Its source generator compiles the views into C#.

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

The first public preview, `0.4.1-fluentdsl.8`, can close the app if you change a binding's type while it is running. Stop the watcher before changing the type on that version.

## Use the latest package

In your own `app.cs`, use a floating version to get the latest package, including previews.

~~~csharp
#:package Duxel.FluentDsl@*-*
~~~

Use `@*` when you want stable releases only. If only previews are available, use `@*-*`. The repository samples pin a tested version so you can reproduce the examples. [NuGet floating versions](https://learn.microsoft.com/en-us/nuget/concepts/dependency-resolution#floating-versions)

For a release with separate widget packages, add a matching `Duxel.Fluent2` or `Duxel.Material3` reference according to the YAML imports. [Choose a widget set](widget-sets.md)

The SDK can reuse an earlier restore. To check for a newer package, run this command from the folder that contains `app.cs`, then start the app again.

~~~sh
dotnet restore app.cs --force-evaluate --no-http-cache
~~~

## Run the six-screen example

~~~sh
dotnet run --file samples/fba/fluent_dsl/app.cs
~~~

On Linux, append `-- "$(fc-match -f '%{file}' sans-serif)"` here as well.

The [FBA entry](../samples/fba/fluent_dsl/app.cs) sets `DuxelViewFiles=Views/**/*.duxel` to include all six screens. Use `#:include Actions/*.cs` for their C# actions. Both paths are relative to the entry file. You can also give `DuxelViewFiles` a semicolon-separated list of individual paths. The package forwards the YAML files to the compiler and watcher. Project-based apps can use `AdditionalFiles`.

The same entry calls `FluentDslHost.Run(options, args)` on both platforms. During the build, the package selects the desktop host for the current operating system or the explicit runtime identifier. On Linux it takes the installed font path from the command line.

The example pins `Duxel.FluentDsl` and `Duxel.Fluent2` to `0.4.349`. The DSL package resolves the matching Windows and Linux hosts. Both use the shared Duxel.App runtime, which selects the highest supported Vulkan API through 1.4 and can use a render pass on Vulkan 1.2 when dynamic rendering is unavailable.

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
using: [Fluent]
state:
  Status: Ready
view:
  Dux.Column:
    - spacing: 12
    - Input: { label: Email address, value: { bind: Email } }
    - Button: { label: Save, onClick: Save }
    - Text: { text: { read: Status } }
```

`using: [Fluent, Dux]` lets you use names such as `Input` and `Column` within that file. You can also write qualified names such as `Fluent.Input`. Use a qualified name when imports make a short name ambiguous.

Starting with Fluent DSL `0.4.1-fluentdsl.9`, write a single child directly under containers such as `Padding`. For containers such as `Column`, list the widgets in display order. When the container has options, put them in the first list item, such as `- { columns: 2, spacing: 8 }` for `UniformGrid`. The explicit `child` and `children` mapping forms still work. Use one form per container.

| Widget | YAML properties |
| --- | --- |
| `Dux.Column`, `Dux.Row` | `children`, optional `spacing` |
| `Dux.Padding` | `all`, `child` |
| `Dux.Wrap` | `children`, optional `spacing` and `runSpacing` |
| `Dux.UniformGrid` | `columns` (positive integer), `children`, optional `spacing` on both axes and `rowHeight` |
| `Dux.Stack` | `children`, optional `fit` of `Loose`, `Expand`, or `Passthrough`. Give `Expand` a bounded width and height. Later children draw above earlier children. |
| `Dux.SizedBox` | `child`, optional `width` and `height` |
| `Dux.ScrollView` | `child`, optional `axis: Vertical`, `Horizontal`, or `Both`, optional `width` and `height`, and optional `allowMouseContentDrag: true` for vertical mouse dragging |
| `Dux.PageSwitch` | `selected: { ref: Page }` references an integer state. `children` lists pages in order, starting at index 0. |
| `Dux.Animate` | `active: { ref: Moving }` selects a visual pose for one child. See [Animate a widget](#animate-a-widget). |
| `Fluent.Text` | `text` (literal or `read`), optional typography `style` |
| `Fluent.Input`, `Fluent.Textarea` | `label`, `value` (string binding), optional `maxLength` and `width`; Textarea also accepts `height` |
| `Fluent.Switch`, `Fluent.Checkbox` | `label`, `value` (bool binding) |
| `Fluent.Button` | `label`, `onClick` (C# callback name) |
| `Fluent.Slider` | `label`, `value` (float binding), `minimum`, `maximum`, optional positive `step` |
| `Fluent.ProgressBar` | `value` (nonnegative number or float `read`), optional positive `maximum` (defaults to 100) and `height` (defaults to 2) |
| `Fluent.Badge`, `Fluent.Divider` | `text` (literal or string `read`); Divider may omit it |
| `Fluent.Card` | `title`, `child` |

Layout sizes and gaps accept finite, nonnegative numbers. `UniformGrid` needs a bounded width from its parent. Use `SizedBox` to supply one when needed. The slider range must be finite with `maximum` greater than `minimum`.

`PageSwitch` creates the selected page on demand and disposes it when the selection changes. Bind a tab row or navigation control to the same state with `{ bind: Page }`. Store values that should survive navigation in the parent screen's `state`. [Working page switch example](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

The generator creates a `SettingsState` type and a `SettingsView` factory in `Duxel.Generated.Views`. `value: { bind: Email }` on an `Input` introduces a `UiState<string>`. References to `Email` within the same view instance share that state. A widget can read an existing state with `{ read: Name }` when its value type matches. Use `state` to set an initial string, bool, or int. The mapping `{ type: float, initial: 35 }` declares a float even though the initial value is written as a whole number. A slider binding can also introduce a float state with an initial value of zero. A widget that accepts `UiBinding<string?>`, such as the Material 3 single-choice segmented row, can introduce a nullable string that starts at `null`. Declare it explicitly with `{ type: string?, initial: null }` to start with no selection. If the binding uses an existing non-nullable string state, a cleared selection stores an empty string. The compiler reports schema and type errors at their YAML locations.

```csharp
using var settings = SettingsView.Create(
    onSave : state => state.Status.Value = state.Email.Value,
    requestFrame : session.RequestFrame);

settings.State.Email.Value = "user@example.com";
```

Mount `settings.View` in the app. The generated `onSave` callback receives the same state the widgets edit. App logic can live in another C# file in the same compilation.

## Animate a widget

`Animate` wraps one widget or an entire layout. A boolean state selects `from` when false and `to` when true. Duxel displays the initial pose immediately and animates subsequent state changes from the current pose.

```yaml
schema: 1
screen: Motion
using: [Dux, Fluent]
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

From the repository root, use PowerShell 7 to build both examples against a freshly packed Fluent DSL candidate. Use a new output directory for each run so package caches start empty.

```powershell
./scripts/Test-FluentDslPackage.ps1 -CandidateVersion 0.0.0-ci.1 -OutputDirectory ./artifacts/fluent-dsl-candidate
```

Omit `-CandidateVersion` to verify the public versions referenced by the examples. Add `-Run` on a desktop with Vulkan to open both apps and confirm they start.

To test an unpublished host update, pack the shared runtime and both hosts into the same directory as the Fluent DSL package. Pass that directory as `-CandidateFeed` along with the Fluent DSL version.
