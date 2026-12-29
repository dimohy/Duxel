using Duxel.Core;

#if ANDROID
[Android.App.Activity(Label = "Duxel widget probe", MainLauncher = true, Exported = true)]
public sealed class MainActivity : Android.App.Activity
{
    protected override void OnCreate(Android.OS.Bundle? state)
    {
        base.OnCreate(state);
        var report = WidgetProbe.Run();
        Android.Util.Log.Info("DuxelWidgetProbe", report);
        SetContentView(new Android.Widget.TextView(this) { Text = report });
    }
}
#else
Console.WriteLine(WidgetProbe.Run(args.Contains("--host")));
#endif

internal static class WidgetProbe
{
    internal static string Run(bool runHost = false)
    {
        var themes = string.Join("|", Widget.Themes.Select(t => t.Name));
        var info = $"default={Widget.DefaultTheme.Name} themes={themes}";
#if YAML
        var saved = new UiState<int>(0);
        using var profile = Duxel.Generated.Views.ProfileView.Create(onSave: _ => saved.Value++);
        var name = profile.State.Name;
        var enabled = profile.State.Alerts;
        var root = profile.View;
#else
        var name = new UiState<string>("Duxel");
        var enabled = new UiState<bool>(true);
        var saved = new UiState<int>(0);
        using var root = Widget.Theme(Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            Widget.Text("Profile"),
            Widget.TextField("Name", name.Binding),
            Widget.Switch("Notifications", enabled.Binding),
            Widget.Button("Save", () => saved.Value++),
            Widget.Text(() => saved.Value.ToString())),
            Widget.DefaultTheme.Compile());
#endif

#if !ANDROID
        if (runHost)
        {
            var frames = 0;
            var expected = Widget.DefaultTheme.Compile().Theme.WidgetSet;
            Duxel.App.DuxelApp.Run(Duxel.App.DuxelApp.Options(Dux.View(ui =>
            {
                if (!ReferenceEquals(ui.GetStyle().WidgetSet, expected))
                    throw new InvalidOperationException("The host did not select the platform widget set.");
                root.Render(ui);
                if (++frames >= 4) Duxel.App.DuxelApp.Exit();
                else Duxel.App.DuxelApp.RequestFrame();
            }), "Duxel widget check", 640, 480));
            if (frames < 4) throw new InvalidOperationException("The host exited early.");
            return $"PASS {info} frames={frames}";
        }
#endif
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        context.SetDesign(Widget.DefaultTheme.Compile());
#if ANDROID
        foreach (var theme in Widget.Themes)
            context.SetDesign(theme.Compile(UiSystemColorScheme.Dark));
        return $"PASS {info} registered={Widget.Themes.Count}";
#else
#if MAC_PROBE
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException();
        var fonts = Duxel.MacOS.App.DuxelMacApp.SystemFonts;
        context.SetPlatformTextBackend((IPlatformTextBackend)Duxel.MacOS.App.DuxelMacApp.VectorText);
#else
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var fonts = new Duxel.App.DuxelFontOptions();
        context.SetPlatformTextBackend(Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance);
#endif
        context.SetDirectTextEnabled(true);
        context.SetDirectTextPrimaryFontPath(fonts.PrimaryFontPath);
        context.SetTypographyFonts(fonts.Typography);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        var view = Dux.Screen(Dux.View(ui =>
        {
            ui.EnableRootViewportContentLayout();
            root.Render(ui);
        }));
        var idle = new UiInputState(new(-99, -99), false, false, false, false, false, false, 0, 0, [], [], default, default);
        void Frame(UiInputState input)
        {
            context.NewFrame(new(1f / 60, new(640, 480), new(1, 1)), input, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(view);
            using var draw = context.GetDrawData();
            if (draw.DrawLists.Count == 0) throw new InvalidOperationException("No UI draws.");
        }

        UiAccessibilityNode Find(string label, UiAccessibilityRole role) =>
            tree.CaptureSnapshot().Elements.Select(e => e.Node)
                .Single(n => n.Name == label && n.Role == role && !n.Offscreen);
        Frame(idle);
        var original = Find("Name", UiAccessibilityRole.Edit).Id;
        name.Value = "Seoul";
        enabled.Value = false;
        foreach (var theme in Widget.Themes)
        {
            var design = theme.Compile(UiSystemColorScheme.Dark);
#if YAML
            context.SetDesign(design);
#else
            root.ApplyDesign(design);
#endif
            Frame(idle);
            Frame(idle);
            var edit = Find("Name", UiAccessibilityRole.Edit);
            if (edit.Id != original || edit.Value != "Seoul" || Find("Notifications", UiAccessibilityRole.Switch).Checked != false)
                throw new InvalidOperationException($"Lost widget state under {theme.Name}.");
            var button = Find("Save", UiAccessibilityRole.Button).Bounds;
            var point = new UiVector2(button.X + button.Width / 2, button.Y + button.Height / 2);
            Frame(idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
            Frame(idle with { MousePosition = point, LeftMouseReleased = true });
        }
        if (saved.Value != Widget.Themes.Count) throw new InvalidOperationException("Wrong number of callbacks.");
        return $"PASS {info} clicks={saved.Value}";
#endif
    }
}
