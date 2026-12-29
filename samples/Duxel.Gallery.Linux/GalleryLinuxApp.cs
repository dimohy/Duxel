using Duxel.App;
using Duxel.Core;
using Duxel.Linux.App;
using Duxel.Platform.Linux;
using Duxel.Samples;
using Duxel.Svg;

namespace Duxel.Gallery;

/// <summary>Starts Duxel Gallery on a Linux X11 desktop.</summary>
public static class GalleryLinuxApp
{
    public static void Run(params string[] args)
    {
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException("Run the Linux Gallery on Linux/X11.");
#if DUXEL_GALLERY_VERIFICATION
        var captureLanguage = ObserverPresentationVerificationScreen.ParseCapture(ref args, allowFonts: true);
        using var locale = GalleryText.Use(captureLanguage ?? GalleryLanguage.Korean);
        var arguments = GalleryLinuxArguments.Parse(args);
        var (fontPaths, verifyMode, verifyOutput, verifyPages) = arguments;
#else
        using var locale = GalleryText.Use(GalleryLanguage.Korean);
        var arguments = GalleryLinuxArguments.Parse(args);
        var fontPaths = arguments.Fonts;
#endif

        var fonts = new DuxelFontOptions
        {
            PrimaryFontPath = fontPaths[0],
            SecondaryFontPath = fontPaths[2],
            Typography = new(fontPaths[0], arguments.SemiboldFont ?? fontPaths[1], fontPaths[1], fontPaths[2], fontPaths[3], fontPaths[3]) { Monospace = fontPaths[4] },
            TextScaleOverride = arguments.TextScale,
            FontSize = 16,
            FastStartup = false
        };
#if DUXEL_GALLERY_VERIFICATION
        fonts = ObserverPresentationVerificationScreen.CaptureFonts(fonts, captureLanguage);
#endif
        var galleryFonts = GalleryText.ConfigureFonts(fonts);
        var services = new ObserverServices(LinuxUiImageDecoder.Shared, new SvgFontOptions("Observer UI",
        [
            new("Observer UI", fontPaths[0]), new("Observer UI", fontPaths[1]),
            new("Observer Korean", fontPaths[2]), new("Observer Korean", fontPaths[3])
        ]), galleryFonts.Typography);
        var session = new DuxelAppSession();
#if DUXEL_GALLERY_VERIFICATION
        using var localized = verifyMode is null ? new GalleryLocalizedScreen(services, session) : null;
        using var observer = verifyMode is not null && verifyMode != "--verify-presentation-reuse"
            ? ObserverPresentationVerificationScreen.CreateObserver(services, session, captureLanguage) : null;
        if (verifyMode == "--verify-presentation-reuse")
        {
            using var platform = new LinuxX11PlatformBackend(new(640, 360, "Duxel / owned native presentation probe")
            {
                FrameInvalidated = session.RequestFrame,
                Accessibility = new()
            });
            var probe = new ObserverLinuxPresentationVerificationScreen(platform, session, verifyOutput!);
            var probeOptions = DuxelApp.Options<ObserverLinuxDesign>(probe,
                title: "Duxel / owned native presentation probe", width: 640, height: 360, vsync: false);
            session.RunCore(probeOptions with
            {
                Font = fonts,
                ImageDecoder = LinuxUiImageDecoder.Shared,
                Frame = probeOptions.Frame with
                {
                    UseEventDrivenPlatformLoop = true
                }
            }, platform);
            probe.Complete();
            return;
        }
        if (verifyMode is "--verify-idle-pointer" or "--verify-stream-pointer")
        {
            using var platform = new LinuxX11PlatformBackend(new(1280, 900, "Duxel / owned finite idle pointer probe")
            {
                FrameInvalidated = session.RequestFrame,
                Accessibility = new()
            });
            using var clipboard = new LinuxX11Clipboard();
            using var idle = new ObserverLinuxIdleVerificationScreen(observer!, platform, session, verifyOutput!, verifyMode == "--verify-stream-pointer");
            var idleOptions = DuxelApp.Options<ObserverLinuxDesign>(idle, title: "Duxel / owned finite idle pointer probe", width: 1280, height: 900, vsync: false);
            session.RunCore(idleOptions with
            {
                Font = fonts,
                Clipboard = clipboard,
                ImageDecoder = LinuxUiImageDecoder.Shared,
                Frame = idleOptions.Frame with
                {
                    UseEventDrivenPlatformLoop = true
                }
            }, platform);
            idle.Complete();
            return;
        }
        if (verifyMode == "--verify-pointer-performance")
        {
            using var platform = new LinuxX11PlatformBackend(new(1280, 900, "Duxel / owned finite native pointer probe")
            {
                FrameInvalidated = session.RequestFrame,
                Accessibility = new()
            });
            using var clipboard = new LinuxX11Clipboard();
            using var pointer = new ObserverLinuxPointerVerificationScreen(observer!, platform, session, verifyOutput!);
            var probeOptions = DuxelApp.Options<ObserverLinuxDesign>(pointer, title: "Duxel / owned finite native pointer probe", width: 1280, height: 900, vsync: false);
            try
            {
                session.RunCore(probeOptions with
                {
                    Font = fonts,
                    Clipboard = clipboard,
                    ImageDecoder = LinuxUiImageDecoder.Shared,
                    Frame = probeOptions.Frame with
                    {
                        UseEventDrivenPlatformLoop = true
                    }
                }, platform);
                pointer.Complete();
            }
            catch (Exception error) { pointer.Fail(error); throw; }
            return;
        }
        var sliderVerification = verifyMode == "--verify-slider-performance"
            ? new ObserverLinuxSliderVerificationScreen(observer!, session, verifyOutput!) : null;
        var verification = verifyMode is not null && sliderVerification is null
            ? new ObserverPresentationVerificationScreen(observer!, session, verifyOutput!,
                gpuCamera : verifyMode is "--verify-gpu-camera" or "--verify-gpu-camera-reuse", liveHoliday : verifyMode == "--verify-live-holidays",
                highResolutionCamera : verifyMode != "--verify-gpu-camera-reuse", pages: verifyPages, captureLanguage: captureLanguage) : null;
        var options = DuxelApp.Options<ObserverLinuxDesign>(sliderVerification ?? verification ?? (UiScreen)localized!,
#else
        using var localized = new GalleryLocalizedScreen(services, session);
        var options = DuxelApp.Options<ObserverLinuxDesign>(localized,
#endif
            title: GalleryNavigation.WindowTitle + " (Linux)", width: GalleryNavigation.InitialWindowWidth, height: 900, vsync: false);
#if DUXEL_GALLERY_VERIFICATION
        try
        {
#endif
            DuxelLinuxApp.Run(options with
            {
                Font = galleryFonts,
                Renderer = options.Renderer with { CollectFrameMetrics = true },
                TextAutofillProvider = DemoTextAutofill.Instance,
                TextProcessingActions = MaterialWidgetExamples.CreateTextProcessingActions(),
                SmartTextSelectionProvider = MaterialWidgetExamples.CreateSmartTextClassifier(),
                Frame = options.Frame with
                {
#if DUXEL_GALLERY_VERIFICATION
                    Capture = verification?.Capture,
                    EnableIdleFrameSkip = sliderVerification is null,
                    UseEventDrivenPlatformLoop = true,
                    IsAnimationActiveProvider = () => sliderVerification is not null || !(localized?.UpdateOnlyOnChange ?? observer!.UpdateOnlyOnChange)
#else
                    EnableIdleFrameSkip = true,
                    UseEventDrivenPlatformLoop = true,
                    IsAnimationActiveProvider = () => !localized.UpdateOnlyOnChange
#endif
                },
                Debug = new() { LogStartupTimings = true }
            }, session);
#if DUXEL_GALLERY_VERIFICATION
            verification?.Complete();
            sliderVerification?.Complete();
        }
        catch (Exception error)
        {
            verification?.Fail(error);
            sliderVerification?.Fail(error);
            throw;
        }
#endif
    }

    private readonly struct ObserverLinuxDesign : IUiDesign
    {
        public static UiCompiledDesign Create() => UiCompiledDesign.Windows11Dark;
    }
}
