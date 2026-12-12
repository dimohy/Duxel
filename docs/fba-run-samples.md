# Run Fluent 2 file-based apps

Clone the repository and run these commands from its root. Install the [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) and a Vulkan driver. On Linux, follow the [setup guide](linux-platform.md).

**Check the entry file before upgrading.** Calculator, Large List, Motion Canvas and the two focused Gallery examples pin the 0.4.0 hosts, which bundled Fluent controls. Notepad builds against the local projects. For a new app, use the [current host and separate Fluent 2 package](getting-started-fba.md).

The shared FBAs include a platform-specific file from the [Host directory](../samples/fba/Host) at build time. Keep Host next to the entry file if you copy a sample.

The four apps below use the Windows app color mode. On Linux they read the [desktop color preference](https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.Settings.html) at launch via `gdbus`. They use Fluent light when the session has no preference or no Settings portal, as can happen under WSLg. Restart a Linux sample after changing the desktop preference.

## Calculator

Try decimal arithmetic, chained operators and clear. [C# source](../samples/fba/duxel_calculator.cs)

~~~sh
dotnet run --file samples/fba/duxel_calculator.cs
~~~

The keypad fills the available width. In a shorter window, scroll to reach the bottom rows.

![Duxel Calculator showing 15, with every key and the memory status visible](images/duxel-calculator-windows.jpg)

## Notepad

Open or save a local document using the File menu. Try the Edit submenu and the character count in View. Use Tab and the arrow keys to navigate the menu bar. On Windows, try Alt+F, Alt+E, and Alt+V to open the menus directly. Run this command from the repository root on Windows or Linux. [C# source](../samples/fba/duxel_notepad.cs)

~~~sh
dotnet run --file samples/fba/duxel_notepad.cs
~~~

Add `-- path/to/note.txt` to open an existing document.

![Duxel Notepad's File menu open over a document in Ubuntu 24.04 on WSLg](images/duxel-notepad-linux.png)

## Large List

Scroll 100,000 rows. Drag the scrollbar and use Top and Bottom to jump across the list. [C# source](../samples/fba/duxel_large_list.cs)

~~~sh
dotnet run --file samples/fba/duxel_large_list.cs
~~~

## Motion Canvas

Change the load from 500 to 5,000 animated circles. Pause and resume while using the Fluent 2 controls. [C# source](../samples/fba/duxel_render_motion.cs)

~~~sh
dotnet run --file samples/fba/duxel_render_motion.cs
~~~

## Six YAML screens in one app

The [entry file](../samples/fba/fluent_dsl/app.cs) references the published `Duxel.Dsl` and `Duxel.Fluent2` packages. Keep the Views and Actions directories beside it. [Run all six screens](dsl.md#run-the-six-screen-example).

## Smaller examples and the Gallery

- [Controls and state](../samples/fba/gallery_controls.cs) uses `UiState<T>`, `Fluent.Switch`, and `Fluent.Text`. On Linux specify a font with `dotnet run --file samples/fba/gallery_controls.cs -- "$(fc-match -f '%{file}' sans-serif)"`.
- The [layout example](../samples/fba/gallery_layout.cs) demonstrates the nine Align positions and SizedBox sizing options on Windows.
- The [Gallery guide](gallery-navigation.md) covers layout, controls, image fit, SVG, and Markdown.

[한국어](fba-run-samples.ko.md)
