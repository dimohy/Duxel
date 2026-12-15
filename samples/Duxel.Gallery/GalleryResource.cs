namespace Duxel.Gallery;

internal static class GalleryResource
{
    internal static Stream? Open(string name) =>
#if DUXEL_BROWSER
        Duxel.Browser.BrowserApp.OpenResource(name);
#else
        typeof(GalleryResource).Assembly.GetManifestResourceStream(name);
#endif
}
