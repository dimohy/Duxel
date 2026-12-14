using Duxel.Core;

internal static class BenchTypography
{
    internal static UiTypographyFonts Fonts()
    {
        UiTypographyFonts fonts;
        if (OperatingSystem.IsWindows())
        {
            var dir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            fonts = new(Path.Combine(dir, "segoeui.ttf"), Path.Combine(dir, "seguisb.ttf"), Path.Combine(dir, "segoeuib.ttf"));
        }
        else if (OperatingSystem.IsLinux())
        {
            const string dir = "/usr/share/fonts/truetype/dejavu/";
            fonts = new(dir + "DejaVuSans.ttf", dir + "DejaVuSans-Bold.ttf", dir + "DejaVuSans-Bold.ttf");
        }
        else throw new PlatformNotSupportedException("The widget benchmark requires Windows or Linux DirectText.");

        foreach (var file in new[] { fonts.Regular, fonts.Semibold, fonts.Bold })
            if (!File.Exists(file)) throw new FileNotFoundException("Required benchmark font is unavailable.", file);
        return fonts;
    }

    internal static void Configure(UiContext context, IPlatformTextBackend backend, UiTypographyFonts fonts)
    {
        context.SetPlatformTextBackend(backend);
        context.SetDirectTextEnabled(true);
        context.SetDirectTextPrimaryFontPath(fonts.Regular);
        context.SetDirectTextBaseFontSize(14);
        context.SetTypographyFonts(fonts);
    }
}
