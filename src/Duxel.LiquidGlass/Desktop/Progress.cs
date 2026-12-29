using Duxel.Core;

namespace Duxel.LiquidGlass;

public static partial class Glass
{
    /// <summary>Determinate progress on the closed interval from zero to one.</summary>
    public static UiWidget ProgressBar(string label, Func<float> progress, float width = 200)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(progress);
        return new UiProgress<Func<UiProgressValue>, UiGetterProgressSource, MacProgress>(() => new(progress()))
        {
            AccessibleName = label,
            Size = new(width, 20)
        };
    }

    private readonly struct MacProgress : IUiProgressPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiVector2 Measure(UiControlContext c, UiProgressValue value, UiVector2 requested) => Measure(c, requested);
        public static UiVector2 Measure(UiControlContext c, UiVector2 requested) => requested;
        public static UiVector2 Arrange(UiControlContext c, UiVector2 natural, UiVector2 size) => size;
        public static void Paint(UiControlContext c, UiProgressValue value, UiRect bounds)
        {
            var p = MacPalette.For(c);
            float height = Math.Min(8, bounds.Height);
            var track = bounds with { Height = height, Y = bounds.Y + (bounds.Height - height) / 2 };
            float fraction = value.Fraction.GetValueOrDefault();
            using var native = c.IsEnabled && !c.RightToLeft && bounds.Height == 20
                ? SystemView(c,p,UiSystemControl.Progress,bounds,value:fraction) : default;
            var baseColor = p.Contrast ? p.Track : p.Dark ? new UiColor(48,48,48) : new UiColor(240,240,240);
            var rim = p.Dark ? new UiColor(52,52,52) : new UiColor(232,232,232);
            bool inner = !p.Contrast && track.Width > height && height >= 2;
            c.Frame(track, inner ? rim : baseColor, p.Contrast ? p.Ink : default, height / 2, p.Contrast ? 1 : 0);
            if (inner)
                c.Frame(new(track.X+1,track.Y,track.Width-2,height-1),baseColor,default,(height-1)/2,0);
            // AppKit retains a rounded leading cap at the minimum. Its
            // trailing edge sits just inside the recessed track.
            float filled = Math.Min(track.Width,Math.Max(height/2,track.Width*fraction-.8f));
            var fill = track with { X = c.RightToLeft ? track.X + track.Width - filled : track.X, Width = filled };
            var color = !c.IsEnabled ? p.Disabled : p.Inactive && !p.Contrast ? new UiColor(170,170,170) : p.Accent;
            if (filled > 0) DesktopBezel.Progress(c,fill,color);
        }
    }
}
