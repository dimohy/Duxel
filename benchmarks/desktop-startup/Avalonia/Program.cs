using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

static class Program
{
    [STAThread]
    static void Main(string[] args)
        => AppBuilder.Configure<ProbeApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
}

sealed class ProbeApp : Application
{
    public override void OnFrameworkInitializationCompleted()
    {
        var content = new Canvas { Background = Brushes.White };
        var marker = new Rectangle
        {
            Width = 32, Height = 32, Fill = new SolidColorBrush(Color.FromRgb(32, 208, 96))
        };
        Canvas.SetLeft(marker, 24);
        Canvas.SetTop(marker, 24);
        content.Children.Add(marker);

        var label = new TextBlock { Text = "Ready" };
        Canvas.SetLeft(label, 72);
        Canvas.SetTop(label, 32);
        content.Children.Add(label);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new Window
            {
                Title = "Desktop startup probe", Content = content, Width = 360, Height = 180,
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
        base.OnFrameworkInitializationCompleted();
    }
}
