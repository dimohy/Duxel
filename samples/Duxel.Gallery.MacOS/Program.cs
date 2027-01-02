using System.Runtime.Versioning;
using Duxel.App;
using Duxel.Core;
using Duxel.Gallery;
using Duxel.MacOS.App;
using Duxel.Samples;
using Duxel.Svg;

[assembly: SupportedOSPlatform("macos")]

if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException("Run the macOS Gallery on a Mac.");
var fonts = DuxelMacApp.SystemFonts with { FastStartup = false };
var services = new ObserverServices(MacImageDecoder.Shared, new SvgFontOptions("Observer UI",
[
    new("Observer UI", fonts.PrimaryFontPath) { PlatformBackend = DuxelMacApp.VectorText },
    new("Observer UI", fonts.Typography!.Bold) { PlatformBackend = DuxelMacApp.VectorText, PlatformWeight = 700 },
    new("Observer Korean", fonts.PrimaryFontPath) { PlatformBackend = DuxelMacApp.VectorText }
]), fonts.Typography);
var session = new DuxelAppSession();
var capture = default(DuxelFrameCapture);
UiScreen screen;
Func<bool> animate;
#if DUXEL_GALLERY_VERIFICATION
if (args is ["--verify-mesh-depth" or "--verify-relative-pointer" or "--verify-text-raster" or
    "--verify-minimized" or "--verify-hidden-window" or "--verify-stage-manager"])
{
    try
    {
        return args[0] switch
        {
            "--verify-mesh-depth" => DepthProbe.Run(),
            "--verify-text-raster" => TextRasterProbe.Run(),
            "--verify-minimized" => SurfaceSuspensionProbe.Run(SurfaceSuspensionProbe.Event.Minimize),
            "--verify-hidden-window" => SurfaceSuspensionProbe.Run(SurfaceSuspensionProbe.Event.Hide),
            "--verify-stage-manager" => SurfaceSuspensionProbe.Run(SurfaceSuspensionProbe.Event.Stage),
            _ => RelativePointerProbe.Run()
        };
    }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args is ["--verify-motion", var folder, var mode])
{
    try { MacMotionProbe.Run(folder, mode); return 0; }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args is ["--verify-style" or "--verify-live-style", var path, var scheme, ..] &&
    (args.Length == 3 || args is [_, _, _, "--inactive"]))
{
    try
    {
        MacStyleProbe.Run(path, scheme, DuxelMacApp.Run, args.Length == 4 ? MacInputProbe.Deactivate : null,
            args[0] == "--verify-live-style" ? MacInputProbe.CaptureWindow : null);
        return 0;
    }
    catch (Exception error)
    {
        Console.Error.WriteLine(error);
        return 1;
    }
}
// Report invalid command lines to the caller. An unhandled exception here
// opens a macOS crash report and can take focus from the next UI test.
GalleryLanguage? language;
try
{
    if (args is ["--verify-input", _, "typography", var tag])
    {
        language = GalleryText.FromTag(tag);
        args = args[..3];
    }
    else language = ObserverPresentationVerificationScreen.ParseCapture(ref args);
}
catch (ArgumentException error)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}
fonts = ObserverPresentationVerificationScreen.CaptureFonts(fonts, language);
using var locale = GalleryText.Use(language ?? GalleryLanguage.Korean);
bool pages = args is ["--verify-pages", _, _, ..];
bool verify = pages || args is ["--verify" or "--verify-live-holidays", _];
bool click = args is ["--record-preview" or "--verify-input" or "--inspect-controls" or "--verify-panels" or "--exercise-pages" or "--exercise-variants", _, ..];
bool list = args is ["--list-pages"];
bool bench = args is ["--benchmark", _, _, ..];
if (args.Length != 0 && !(verify || click || list || bench))
{
    Console.Error.WriteLine("Invalid Gallery verification arguments. Use --list-pages to list available pages.");
    return 2;
}
using var observer = args.Length == 0 ? null : ObserverPresentationVerificationScreen.CreateObserver(services, session, language);
if (list)
{
    foreach (var title in observer!.PageTitles) Console.WriteLine(title);
    return 0;
}
ObserverPresentationVerificationScreen? verification = null;
if (verify)
{
    try
    {
        verification = new ObserverPresentationVerificationScreen(observer!, session, args[1],
            liveHoliday: args[0] == "--verify-live-holidays", pages: pages ? args[2..] : null, captureLanguage: language);
    }
    catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine(error.Message);
        return 2;
    }
}
using var localized = observer is null ? new GalleryLocalizedScreen(services, session) : null;
using var probe = click ? new MacInputProbe(observer!, session, services, args[1], args[0], args[2..],
    language ?? GalleryLanguage.Korean) : null;
var benchmark = bench ? new ObserverBenchmarkVerificationScreen(observer!, session, args[1], args[2..]) : null;
capture = verification?.Capture ?? probe?.Capture;
screen = probe ?? (UiScreen?)benchmark ?? (UiScreen?)verification ?? localized!;
animate = () => (click && !probe!.WaitingForInput) || bench || !(localized?.UpdateOnlyOnChange ?? observer!.UpdateOnlyOnChange);
#else
using var localized = new GalleryLocalizedScreen(services, session);
screen = localized;
animate = () => !localized.UpdateOnlyOnChange;
#endif

var options = DuxelApp.Options(screen, GalleryNavigation.WindowTitle + " (Metal)", GalleryNavigation.InitialWindowWidth, 900, vsync: false);
var design = UiCompiledDesign.Windows11Dark;
try
{
    DuxelMacApp.Run(options with
    {
        Font = fonts,
        Design = design,
#if DUXEL_GALLERY_VERIFICATION
        Clipboard = probe,
#endif
        Renderer = options.Renderer with { CollectFrameMetrics = true },
        TextAutofillProvider = DemoTextAutofill.Instance,
        TextProcessingActions = MaterialWidgetExamples.CreateTextProcessingActions(),
        SmartTextSelectionProvider = MaterialWidgetExamples.CreateSmartTextClassifier(),
        Frame = options.Frame with
        {
            Capture = capture, PrepareFirstFrameDuringStartup = true, EnableIdleFrameSkip = true, UseEventDrivenPlatformLoop = true,
            IsAnimationActiveProvider = animate
        },
        Debug = new() { LogStartupTimings = true }
    }, session);
#if DUXEL_GALLERY_VERIFICATION
    verification?.Complete();
    benchmark?.Complete();
    probe?.Complete();
#endif
}
catch (Exception error)
{
#if DUXEL_GALLERY_VERIFICATION
    verification?.Fail(error);
#endif
    Console.Error.WriteLine(error);
    return 1;
}
return 0;
