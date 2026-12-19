# Duxel Fluent 2

Add Fluent 2 controls, themes, and icon fonts to a Duxel app on Windows or Linux. Use `Duxel.Core.Fluent` for C# widgets and set the app design to `Duxel.Fluent2.Fluent2Theme.Light` or `Dark`.

For a C# project, use `Duxel.Windows.App` or `Duxel.Linux.App` as the host. Add the Fluent 2 package at the same release version.

```sh
dotnet add package Duxel.Fluent2 --version 0.5.11
```

For a YAML app, also reference `Duxel.Dsl` and declare `using: [Fluent, Dux]` in the view. Apps upgrading from the earlier bundled Fluent 2 controls need this explicit package reference.

[Quick Note sample](https://github.com/dimohy/Duxel/tree/70749f3316167fb36c39558a3d44eec3e7b66285/samples/fba/fluent_dsl_quickstart) · [Widget sets](https://github.com/dimohy/Duxel/blob/main/docs/widget-sets.md)

## License

Duxel code is licensed under the [Apache License, Version 2.0](https://github.com/dimohy/Duxel/blob/main/LICENSE). See [NOTICE](https://github.com/dimohy/Duxel/blob/main/NOTICE) for attribution to dimohy. Third-party components retain their own licenses.
