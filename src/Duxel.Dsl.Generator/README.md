# Duxel DSL

Write a view once in a `.duxel` file. The generator turns it into C# with typed state, bindings and callbacks. Common controls and layout names work without imports.

## Use the platform theme

For Windows and macOS, select the SDK from a feed with matching Duxel packages. It adds the host and platform theme during restore. For cross-builds, specify the destination framework or runtime identifier.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <Sdk Name="Duxel.Dsl" Version="0.7.17" />
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
```

Save this as `Profile.duxel` next to the project file.

```yaml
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
```

In `Program.cs`, supply the action and start the host.

```csharp
using Duxel.App;
using Duxel.Generated.Views;

using var profile = ProfileView.Create(
    onSave: state => Console.WriteLine(state.Name.Value),
    requestFrame: DuxelApp.RequestFrame);
DuxelApp.Run(DuxelApp.Options(profile.View, "Profile", 480, 320));
```

The default is Fluent 2 on Windows and Liquid Glass on macOS. An Android target selects the Material 3 controls. The Android rendering host is still to come. Add another theme package to make it available in `Widget.Themes`. Use a qualified name such as `Glass.Card` for a theme-specific control. [Widget set guide](https://github.com/dimohy/Duxel/blob/main/docs/widget-sets.md)

## Explicit references and file-based apps

Add `Duxel.Dsl` and the chosen widget packages at the same release version. Import `Duxel.Generated.Views` and call `DslHost.Run(options, args)` with the generated view. To upgrade an existing app, replace its `Duxel.FluentDsl` package reference with `Duxel.Dsl`. The app can keep its `.duxel` views, widget imports, and existing `FluentDslHost.Run` call.

Quick Note uses Duxel.Dsl and Duxel.Fluent2 0.7.17. The YAML guide covers both package names, Linux fonts, and Hot Reload. [English](https://github.com/dimohy/Duxel/blob/main/docs/dsl.md) · [한국어](https://github.com/dimohy/Duxel/blob/main/docs/dsl.ko.md)

## License

Duxel code is licensed under the [Apache License, Version 2.0](https://github.com/dimohy/Duxel/blob/main/LICENSE). See [NOTICE](https://github.com/dimohy/Duxel/blob/main/NOTICE) for attribution to dimohy. Third-party components retain their own licenses.
