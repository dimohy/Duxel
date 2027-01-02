# Duxel Fluent 2

Add Fluent 2 controls, themes, and icon fonts to a Duxel app on Windows or Linux. Use `Duxel.Core.Fluent` for C# widgets and set the app design to `Duxel.Fluent2.Fluent2Theme.Light` or `Dark`.

The `Duxel.App` and `Duxel.Dsl` project SDKs select Fluent 2 by default for Windows targets. Use `Duxel.Dsl` for a YAML app. When adding this theme to an app for another platform, use a matching package version.

```sh
dotnet add package Duxel.Fluent2 --version 0.7.17
```

In 0.7.17, common controls follow the selected theme. Use `Column`, `TextField` and `Button` directly in YAML, with no `using` declaration. Use `Fluent.Input` for a Fluent 2 control, or add `using: [Fluent]` to use `Input` in that file. See [common widgets and platform defaults](https://github.com/dimohy/Duxel/blob/main/docs/widget-sets.md#choose-themes-for-an-app).

[Quick Note sample](https://github.com/dimohy/Duxel/tree/v0.7.17/samples/fba/fluent_dsl_quickstart) · [Widget sets](https://github.com/dimohy/Duxel/blob/main/docs/widget-sets.md)

## License

Duxel code is licensed under the [Apache License, Version 2.0](https://github.com/dimohy/Duxel/blob/main/LICENSE). See [NOTICE](https://github.com/dimohy/Duxel/blob/main/NOTICE) for attribution to dimohy. Third-party components retain their own licenses.
