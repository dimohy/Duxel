# Duxel Material 3

Add Material 3 controls to a Duxel app on Windows or Linux. The `Duxel.Material3.Material` factory includes buttons, cards, fields, selection controls, navigation, and feedback. Set the app design to `Material3Theme.Light` or `Dark`, or provide your own palette.

For a C# project, use `Duxel.Windows.App` or `Duxel.Linux.App` as the host. Add the Material 3 package at the same release version.

```sh
dotnet add package Duxel.Material3 --version 0.4.774
```

For a YAML app, also reference `Duxel.Dsl` and declare `using: [Material, Dux]` in the view. The Material 3 package can be used on its own alongside the host and compiler.

The support list tracks Duxel features against AndroidX Compose Material 3 1.5.0. Try the combined filters example or browse individual components in the Windows and Linux galleries. [C# and YAML sample](https://github.com/dimohy/Duxel/tree/v0.4.774/samples/Duxel.Material3.Sample) · [Coverage](https://github.com/dimohy/Duxel/blob/v0.4.774/docs/material3-coverage.md)

## License

Duxel code is licensed under the [Apache License, Version 2.0](https://github.com/dimohy/Duxel/blob/v0.4.774/LICENSE). See [NOTICE](https://github.com/dimohy/Duxel/blob/v0.4.774/NOTICE) for attribution to dimohy. Third-party components retain their own licenses.
