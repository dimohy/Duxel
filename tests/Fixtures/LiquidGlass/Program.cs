using Duxel.App;
using Duxel.Core;
using Duxel.Generated.Views;
using Duxel.LiquidGlass;

using var settings = ListeningView.Create(onReset: state => state.Volume.Value = 40,
    requestFrame: DuxelApp.RequestFrame);
using var finish = Glass.Button("Finish", DuxelApp.Exit, new(GlassSize.Medium, new(Tint: 0)));
var root = Dux.Column(20, settings.View, finish);

DslHost.Run(DuxelApp.Options(root, title: "Duxel Liquid Glass", width: 420, height: 360), [args[0]]);
