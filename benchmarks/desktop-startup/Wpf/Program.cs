using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

static class Program
{
    [STAThread]
    static void Main()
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

        var window = new Window
        {
            Title = "Desktop startup probe", Content = content, Width = 360, Height = 180,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        new Application().Run(window);
    }
}
