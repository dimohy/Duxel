# Duxel Fluent DSL

Write Dux layouts, Fluent 2 controls, and Material 3 controls as YAML in `.duxel` files. The source generator compiles each view along with its typed state and bindings into C#. This package selects the Windows or Linux desktop host. The app references its widget sets separately. [Widget set guide](https://github.com/dimohy/Duxel/blob/main/docs/widget-sets.md)

## Run Quick Note

Install the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) and use a desktop with Vulkan. Open a shell at the root of the [Duxel checkout](https://github.com/dimohy/Duxel).

```sh
dotnet run --file samples/fba/fluent_dsl_quickstart/app.cs
```

The [sample entry file](https://github.com/dimohy/Duxel/blob/v0.4.349/samples/fba/fluent_dsl_quickstart/app.cs) references `Duxel.FluentDsl` and `Duxel.Fluent2` at version 0.4.349 and compiles the adjacent [YAML view](https://github.com/dimohy/Duxel/blob/v0.4.349/samples/fba/fluent_dsl_quickstart/QuickNote.duxel). For a view that imports Material 3, add `Duxel.Material3` at the same version. Use `dotnet watch --file` with the same entry file to update the view while the app runs.

See the Fluent 2 YAML guide for Linux font setup, multiple view files, and the Hot Reload example.
[English](https://github.com/dimohy/Duxel/blob/main/docs/fluent-dsl.md) · [한국어](https://github.com/dimohy/Duxel/blob/main/docs/fluent-dsl.ko.md)
