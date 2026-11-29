# Duxel Fluent DSL

Write Fluent 2 controls and Dux layouts as YAML in `.duxel` files. The source generator compiles each view and its typed state and bindings into C#. The package selects the Duxel desktop host for Windows or Linux.

## Run Quick Note

Install the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) and use a desktop with Vulkan. Open a shell at the root of the [Duxel checkout](https://github.com/dimohy/Duxel).

```sh
dotnet run --file samples/fba/fluent_dsl_quickstart/app.cs
```

The [sample entry file](https://github.com/dimohy/Duxel/blob/main/samples/fba/fluent_dsl_quickstart/app.cs) references this package and loads the adjacent [YAML view](https://github.com/dimohy/Duxel/blob/main/samples/fba/fluent_dsl_quickstart/QuickNote.duxel). Use `dotnet watch --file` with the same entry file to update the view while the app runs.

See the Fluent 2 YAML guide for Linux font setup, multiple view files, and the Hot Reload example.
[English](https://github.com/dimohy/Duxel/blob/main/docs/fluent-dsl.md) · [한국어](https://github.com/dimohy/Duxel/blob/main/docs/fluent-dsl.ko.md)
