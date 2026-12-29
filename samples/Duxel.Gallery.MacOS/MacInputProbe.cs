#if DUXEL_GALLERY_VERIFICATION
using System.Diagnostics;
using System.Runtime.InteropServices;
using Duxel.App;
using Duxel.Core;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe : UiScreen, IDisposable, IUiClipboard
{
    // Keep all clipboard traffic in this process, including copy buttons in
    // third-party examples. Never read or replace the user's pasteboard.
    private string _clipboard = "";
    private Uri? _link;

    // The typography demo must exercise navigation without moving focus to a browser.
    private ObserverScreen RouteLinks(ObserverScreen observer)
    {
        observer.TypographyPage.OpenLink = destination => _link = destination;
        return observer;
    }

    string IUiClipboard.GetText() => _clipboard;
    void IUiClipboard.SetText(string text) => _clipboard = text;

    [LibraryImport("libDuxelMacTests.dylib")]
    private static partial void dx_test_pointer(int kind, float x, float y);
    private readonly ObserverScreen _initial;
    private readonly ObserverServices _services;
    private ObserverScreen? _fresh;
    private GalleryLocalizedScreen? _localized;
    private ObserverScreen _observer => _localized?.CurrentObserver ?? _fresh ?? _initial;
    private readonly DuxelAppSession _session;
    private readonly string _output;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private bool _finished;
    internal DuxelFrameCapture Capture { get; } = new();

    private readonly GalleryLanguage _language;

    internal MacInputProbe(ObserverScreen observer, DuxelAppSession session, ObserverServices services, string output,
        string mode, string[] pages, GalleryLanguage language)
    {
        _language = language;
        _initial = RouteLinks(observer);
        _services = services;
        _session = session;
        _output = Path.GetFullPath(output);
        if (Directory.Exists(_output)) throw new IOException("Use a fresh test directory.");
        Directory.CreateDirectory(_output);
        _observer.SelectedPage = mode == "--record-preview" ? "macOS / Appearance" : "Button";
        _script = (mode switch
        {
            "--inspect-controls" => Inspect(pages),
            "--verify-input" => Interact(pages),
            "--verify-panels" => Panels(pages),
            "--exercise-pages" => Exercise(pages),
            "--exercise-variants" => Variants(pages),
            "--record-preview" when pages.Length == 0 => Interact(["preview"]),
            "--record-preview" when pages is ["themes"] => Interact(["theme-preview"]),
            "--record-preview" when pages is ["sidebar"] => Interact(["sidebar-preview"]),
            _ => throw new ArgumentException("Invalid native test mode or options.")
        }).GetEnumerator();
    }

    public void Dispose()
    {
        _script.Dispose();
        _fresh?.Dispose();
    }

    private int _wheelPasses;

    public override void Render(UiImmediateContext ui)
    {
        // The render thread has its own GalleryText scope.
        using var locale = GalleryText.Use(_language);
        if (ui.GetMouseWheel() != 0) _wheelPasses++;
        ObservePointer(ui);
        if (_localized is not null) _localized.Render(ui);
        else _observer.Render(ui);
        if (!ui.IsPresentationPass) return;
        Tick(ui);
        if (_recording.IsRunning) RecordFrame();
    }

    internal void Complete()
    {
        if (!_finished) throw new InvalidOperationException("The native input probe ended early.");
        if (_requested != _captured) throw new InvalidOperationException("An expected preview frame was lost.");
    }
}
#endif
