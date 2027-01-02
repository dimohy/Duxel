# Duxel Material 3

Add Material 3 controls to a Duxel app on Windows or Linux. The `Duxel.Material3.Material` factory includes buttons, cards, fields, selection controls, navigation, and feedback. Set the app design to `Material3Theme.Light` or `Dark`, or provide your own palette.

The `Duxel.App` and `Duxel.Dsl` project SDKs select Material 3 by default for Android targets. Android packaging includes the widgets and assets. A Duxel Android rendering host is still needed to display them. Use `Duxel.Dsl` for a YAML app. When adding this theme to an app for another platform, use a matching package version.

```sh
dotnet add package Duxel.Material3 --version 0.7.17
```

In 0.7.17, common controls follow the selected theme. Use `Column`, `TextField` and `Button` directly in YAML, with no `using` declaration. Use `Material.FloatingActionButton` for a Material 3 control, or add `using: [Material]` to use `FloatingActionButton` in that file. See [common widgets and platform defaults](https://github.com/dimohy/Duxel/blob/main/docs/widget-sets.md#choose-themes-for-an-app).

The support list tracks Duxel features against AndroidX Compose Material 3 1.5.0. Try the combined filters example or browse individual components in the Windows and Linux galleries. [C# and YAML sample](https://github.com/dimohy/Duxel/tree/main/samples/Duxel.Material3.Sample) · [Coverage](https://github.com/dimohy/Duxel/blob/main/docs/material3-coverage.md)

## License

Duxel code is licensed under the [Apache License, Version 2.0](https://github.com/dimohy/Duxel/blob/main/LICENSE). See [NOTICE](https://github.com/dimohy/Duxel/blob/main/NOTICE) for attribution to dimohy. Third-party components retain their own licenses.
