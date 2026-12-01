using Duxel.App;
using Duxel.Core;
using Duxel.Windows.App;

var content = new UiView(ui =>
{
    var position = ui.GetCursorScreenPos();
    var marker = new UiRect(position.X + 16, position.Y + 16, 32, 32);
    ui.GetWindowDrawList().AddRectFilled(marker, new UiColor(32, 208, 96), ui.WhiteTextureId, marker);
    ui.SetCursorScreenPos(new UiVector2(position.X + 64, position.Y + 24));
    ui.Text("Ready");
});

var options = DuxelApp.Options(content, title: "Desktop startup probe", width: 360, height: 180);
DuxelWindowsApp.Run(options with { Window = options.Window with { UseDuxelTitleBar = false } });
