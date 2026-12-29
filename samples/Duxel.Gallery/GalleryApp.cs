using System.Runtime.Versioning;
using Duxel.App;
using Duxel.Core;
using Duxel.Samples;
using Duxel.Windows.App;

namespace Duxel.Gallery;

/// <summary>Starts the Windows Duxel Gallery from a file-based app or another host.</summary>
public static class GalleryApp
{
    [SupportedOSPlatform("windows")]
    public static void Run(params string[] args)
    {
        if (!Console.IsOutputRedirected)
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);
#if DUXEL_GALLERY_VERIFICATION
        if (args is ["--verify-style", var path, var scheme])
        {
            MacStyleProbe.Run(path, scheme, DuxelWindowsApp.Run);
            return;
        }
        var captureLanguage = ObserverPresentationVerificationScreen.ParseCapture(ref args);
        using var locale = GalleryText.Use(captureLanguage ?? GalleryLanguage.Korean);
        var verifyPages = args is ["--verify-pages", _, _, ..];
        var bench = args is ["--benchmark", _, _, ..];
        if (args.Length != 0 && !verifyPages && !bench && (args.Length != 2 || args[0] is not ("--verify" or "--verify-live-holidays")))
            throw new ArgumentException("Use --verify <fresh output directory>, --verify-live-holidays <fresh output directory>, or --verify-pages <fresh output directory> <page> [<page> ...].");
#else
        if (args.Length != 0) throw new ArgumentException("The Gallery does not accept arguments.");
        using var locale = GalleryText.Use(GalleryLanguage.Korean);
#endif
        var session = new DuxelAppSession();
        var services = ObserverServices.CreateWindows();
        using var screen = args.Length == 0 ? new GalleryLocalizedScreen(services, session, controlsInTitleBar: true) : null;
#if DUXEL_GALLERY_VERIFICATION
        using var verificationObserver = args.Length != 0
            ? ObserverPresentationVerificationScreen.CreateObserver(services, session, captureLanguage) : null;
        var benchmark = bench ? new ObserverBenchmarkVerificationScreen(verificationObserver!, session, args[1], args[2..]) : null;
        var verification = !bench && verificationObserver is not null
            ? new ObserverPresentationVerificationScreen(verificationObserver, session, args[1],
                liveHoliday : args[0] == "--verify-live-holidays", pages: verifyPages ? args[2..] : null,
                captureLanguage: captureLanguage) : null;
        var options = DuxelApp.Options<ObserverDesign>((UiScreen?)benchmark ?? (UiScreen?)verification ?? screen!,
#else
        var options = DuxelApp.Options<ObserverDesign>(screen!,
#endif
            title: GalleryNavigation.WindowTitle, width: GalleryNavigation.InitialWindowWidth, height: 900, vsync: false);
        bool titleBar = screen is not null;
#if DUXEL_GALLERY_VERIFICATION
        if (captureLanguage.HasValue)
        {
            titleBar = true;
            options = options with { Font = ObserverPresentationVerificationScreen.CaptureFonts(options.Font, captureLanguage) };
        }
        try
        {
#endif
            DuxelWindowsApp.Run(options with
            {
                Font = GalleryText.ConfigureFonts(options.Font),
                Renderer = options.Renderer with { CollectFrameMetrics = true },
                TextAutofillProvider = DemoTextAutofill.Instance,
                TextProcessingActions = MaterialWidgetExamples.CreateTextProcessingActions(),
                SmartTextSelectionProvider = MaterialWidgetExamples.CreateSmartTextClassifier(),
                Window = options.Window with
                {
                    MinWidth = 1120,
                    MinHeight = 720,
                    TitleBarMode = titleBar ? DuxelTitleBarMode.ExtendedContent : options.Window.TitleBarMode,
                    DuxelTitleBarHeight = titleBar ? ObserverScreen.TitleBarHeight : options.Window.DuxelTitleBarHeight,
                    IconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Brand", "duxel.ico")
                },
                Frame = options.Frame with
                {
#if DUXEL_GALLERY_VERIFICATION
                    Capture = verification?.Capture,
#endif
                    PrepareFirstFrameDuringStartup = true,
                    EnableIdleFrameSkip = true,
                    UseEventDrivenPlatformLoop = true,
#if DUXEL_GALLERY_VERIFICATION
                    IsAnimationActiveProvider = () => bench || !(screen?.UpdateOnlyOnChange ?? verificationObserver!.UpdateOnlyOnChange)
#else
                    IsAnimationActiveProvider = () => !screen!.UpdateOnlyOnChange
#endif
                },
                Debug = new()
                {
                    LogStartupTimings = true
                }
            }, session);
#if DUXEL_GALLERY_VERIFICATION
            verification?.Complete();
            benchmark?.Complete();
        }
        catch (Exception error)
        {
            verification?.Fail(error);
            throw;
        }
#endif
    }

    private readonly struct ObserverDesign : IUiDesign
    {
        public static UiCompiledDesign Create() => UiCompiledDesign.Windows11Dark;
    }
}
