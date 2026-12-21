namespace Duxel.Gallery;

internal static class GalleryResource
{
    // A browser download schedules a frame when it finishes. Desktop hosts embed the same resource.
    internal static bool Ready(string name)
    {
#if DUXEL_BROWSER
        return Duxel.Browser.BrowserApp.RequestResource(name);
#else
        return true;
#endif
    }

    // Optional KTX 2 data can also be a successful HTTP response containing an error page.
    internal static bool OptionalTextureUnavailable(Exception error) =>
        error is IOException or InvalidDataException or NotSupportedException;

    internal static Stream? Open(string name) =>
#if DUXEL_BROWSER
        Duxel.Browser.BrowserApp.OpenResource(name);
#else
        typeof(GalleryResource).Assembly.GetManifestResourceStream(name);
#endif
}
