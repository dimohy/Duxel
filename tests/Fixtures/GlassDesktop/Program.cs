using Duxel.App;
using Duxel.Core;
using Duxel.Generated.Views;
using Duxel.LiquidGlass;

using var settings = PreferencesView.Create(onReset: state => state.Alerts.Value = true,
    requestFrame: DuxelApp.RequestFrame);
using var finish = Glass.Button("Finish", DuxelApp.Exit, new GlassButtonOptions { Style = GlassButtonStyle.Primary });
var root = Dux.Column(20, settings.View, finish);

DslHost.Run(DuxelApp.Options(root, title: "Duxel desktop", width: 480, height: 360), args);
