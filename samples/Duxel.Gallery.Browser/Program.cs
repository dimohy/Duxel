using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using Duxel.Browser;
using Duxel.Core;
using Duxel.Gallery;
using Duxel.Svg;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("browser")]

await BrowserApp.MountAssetsAsync(Assembly.GetExecutingAssembly());
GallerySite.Open();

internal static partial class GallerySite
{
    private static ObserverScreen? _gallery;

    internal static void Open()
    {
        var language = Query("lang") switch
        {
            "en" => GalleryLanguage.English, "ja" => GalleryLanguage.Japanese, "zh-Hans" => GalleryLanguage.SimplifiedChinese,
            _ => GalleryLanguage.Korean
        };
        GalleryText.Use(language);
        var svg = new SvgFontOptions("Observer UI", [
            new("Observer UI", BrowserApp.Typography.Regular) { PlatformBackend = BrowserApp.Text },
            new("Observer UI", BrowserApp.Typography.Bold) { PlatformBackend = BrowserApp.Text, PlatformWeight = 700 },
            new("Observer Korean", BrowserApp.Typography.Regular) { PlatformBackend = BrowserApp.Text },
            new("Observer Korean", BrowserApp.Typography.Bold) { PlatformBackend = BrowserApp.Text, PlatformWeight = 700 }
        ]);
        _gallery = new(new ObserverServices(BrowserApp.Images, svg, BrowserApp.Typography), language: language,
            requestLanguage: locale => Navigate(GalleryText.Tag(locale), _gallery!.SelectedPage ?? ""));
        var page = Query("page");
        if (!string.IsNullOrEmpty(page) && _gallery.PageTitles.Contains(page))
            _gallery.SelectedPage = page;
        BrowserApp.Run(_gallery, configure: context =>
        {
            if (Query("theme") == "light") context.SetDesign(UiCompiledDesign.Windows11);
        }, animate: () => !_gallery.UpdateOnlyOnChange);
    }

    [JSImport("normalize", "duxel")]
    internal static partial string Normalize(string text);

    [JSImport("query", "duxel")]
    private static partial string Query(string key);

    [JSImport("navigate", "duxel")]
    private static partial void Navigate(string lang, string page);

    [JSExport]
    internal static string Pages() => string.Join('\n', _gallery!.PageTitles);

    [JSExport]
    internal static string Selection() => _gallery!.SelectedPage ?? "";

    [JSExport]
    internal static void Select(string page)
    {
        if (!_gallery!.PageTitles.Contains(page)) throw new ArgumentException("Unknown page.", nameof(page));
        _gallery.SelectedPage = page;
        BrowserApp.RequestFrame();
    }
}
