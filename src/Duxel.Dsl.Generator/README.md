# Duxel DSL

Write Dux layouts and Fluent 2 or Material 3 controls as YAML in `.duxel` files. The source generator compiles each view, typed state, and bindings into C#. `Duxel.Dsl` selects the Windows or Linux desktop host. Reference `Duxel.Fluent2` for `using: [Fluent, Dux]` or `Duxel.Material3` for `using: [Material, Dux]`. Both can be used in the same app. [Widget set guide](https://github.com/dimohy/Duxel/blob/main/docs/widget-sets.md)

## Start a YAML app

Add `Duxel.Dsl` and the chosen widget packages at the same release version. Import `Duxel.Generated.Views` and call `DslHost.Run(options, args)` with the generated view. To upgrade an existing app, replace its `Duxel.FluentDsl` package reference with `Duxel.Dsl`. The app can keep its `.duxel` views, widget imports, and existing `FluentDslHost.Run` call.

Quick Note uses Duxel.Dsl and Duxel.Fluent2 0.4.774. The YAML guide covers both package names, Linux fonts, and Hot Reload. [English](https://github.com/dimohy/Duxel/blob/main/docs/dsl.md) · [한국어](https://github.com/dimohy/Duxel/blob/main/docs/dsl.ko.md)

## License

Duxel code is licensed under the [Apache License, Version 2.0](https://github.com/dimohy/Duxel/blob/v0.4.774/LICENSE). See [NOTICE](https://github.com/dimohy/Duxel/blob/v0.4.774/NOTICE) for attribution to dimohy. Third-party components retain their own licenses.
