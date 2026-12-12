using Duxel.App;
using Duxel.Core;
using Duxel.Generated.Views;
using Duxel.Material3;

var font = args[0];
var cjk = args[1];
var fonts = new UiTypographyFonts(font, font, font)
{
    SecondaryRegular = cjk,
    SecondarySemibold = cjk,
    SecondaryBold = cjk
};
var raw = new UiState<string>("AB1234");
var shown = new UiState<bool>(true);
var secret = new UiState<string>("Sensitive phrase");

using var csharp = Material.TextField("Native caret C#", raw.Binding,
    new Material3TextFieldOptions(DisplayGrouping: new(GroupSize: 2, Separator: "-")), width: 280);
using var yaml = AboveLabelProbeView.Create();
using var secure = Material.SecureTextField("Native caret password", secret.Binding, new Material3TextFieldOptions(), width: 280, showText: shown.Binding);
using var finish = Material.Button("Finish", DuxelApp.Exit);
var root = Dux.Column(12, csharp, yaml.View, secure, finish);

DslHost.Run(DuxelApp.Options(root, title: "Duxel material caret fixture", width: 480, height: 480) with
{
    Design = Material3Theme.Light,
    Font = new() { PrimaryFontPath = font, SecondaryFontPath = cjk, DirectTextSecondaryFontPath = cjk, Typography = fonts },
    Debug = new() { LogStartupTimings = true, Log = Console.WriteLine }
}, [font]);
