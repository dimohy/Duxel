using Duxel.Core;
using Duxel.Dsl.Generator;
using YamlDotNet.Core;

namespace Duxel.Gallery;

/// <summary>Prepare a replacement completely before retiring the last working preview.</summary>
internal sealed class GalleryYamlPreview : IDisposable
{
    private readonly Action<string> _invoke;
    private GalleryYamlRuntime? _runtime;
    private UiSizedBox? _surface;
    private UiVector2 _size;
    private string? _editError;
    private string? _layoutError;

    internal DslComponent? Component { get; private set; }
    internal string? Error => _editError ?? _layoutError;
    internal int Revision { get; private set; }
    internal DslScreen? Screen => _runtime?.Screen;
    internal T Value<T>(string name) => _runtime!.Value<T>(name);
    internal GalleryYamlPreview(Action<string> invoke) => _invoke = invoke;

    internal void Apply(string text, string? component, bool reset, UiImmediateContext ui, UiVector2 size)
    {
        GalleryYamlRuntime? candidate = null;
        UiSizedBox? surface = null;
        if (reset) ClearPreview();
        var inComponent = component is not null;
        try
        {
            var definitions = new Dictionary<string, DslComponent>(StringComparer.Ordinal);
            GalleryYamlDocument? dependency = null;
            DslComponent? current = null;
            if (component is not null)
            {
                var source = DslYaml.Parse(component);
                var definition = DslComponent.Read(source);
                dependency = GalleryYamlDocument.Compile(source, definitions);
                definitions.Add(definition.Name, definition);
                current = definition;
                inComponent = false;
            }
            var document = GalleryYamlDocument.Compile(DslYaml.Parse(text), definitions);
            candidate = new(document, _invoke);
            var view = candidate.Build(dependency, reset ? null : _runtime);
            if (document.Screen.Expression.Contains("global::Duxel.Material3.", StringComparison.Ordinal))
                view = new GalleryMaterialPreview(view);
            var viewport = Dux.ScrollView(Dux.Padding(view, new(12)));
            viewport.AccessibleName = GalleryText.Get("Live preview");
            surface = Dux.SizedBox(viewport, size.X, size.Y);
            CheckLayout(surface, ui, size, document.Screen.Location);

            ClearPreview();
            _surface = surface;
            _runtime = candidate;
            surface = null;
            candidate = null;
            Component = current;
            _layoutError = null;
            _size = size;
            Revision++;
            _editError = null;
        }
        catch (YamlException error)
        {
            _editError = ParseError(inComponent ? component! : text, error);
        }
        catch (DslError error)
        {
            _editError = Describe(error);
        }
        finally
        {
            surface?.Dispose();
            candidate?.Release();
        }
        if (inComponent) _editError = "StatusCard.duxel · " + _editError;
    }

    private static void CheckLayout(UiWidget surface, UiImmediateContext ui, UiVector2 size, Mark location)
    {
        try { surface.MeasureConstrained(ui, UiBoxConstraints.Tight(size)); }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or OverflowException)
        {
            throw new DslError(location, error.Message);
        }
    }

    private static string Describe(DslError error)
        => Describe(error.Mark.Line, error.Mark.Column, error.NamedDiagnostic is { } detail
            ? GalleryText.Format(detail.Template, detail.Name) : GalleryText.Get(error.Message));

    private static string ParseError(string source, YamlException error)
    {
        if (string.IsNullOrWhiteSpace(source)) return GalleryText.Get("Start with a schema, a screen name and a view.");
        var at = error.Start;
        // The YAML scanner may report a virtual line beyond EOF. Point at the
        // editable end of the last line and show the unmatched closing tokens.
        if (at.Index >= source.Length && GalleryYamlCursor.ClosingDelimiters(source) is { Length: > 0 } end)
        {
            var line = source.AsSpan().Count('\n') + 1;
            return Describe(line, source.Length - source.LastIndexOf('\n'),
                GalleryText.Format("Finish the open collection with {0}.", end));
        }
        return Describe(at.Line, at.Column, GalleryText.Get(error.Message));
    }

    private static string Describe(long line, long column, string message)
        => GalleryText.Format("Line {0}, column {1} · {2}", Math.Max(1, line), Math.Max(1, column),
            message.ReplaceLineEndings(" "));

    internal void Render(UiImmediateContext ui, UiVector2 size)
    {
        if (_surface is null) return;
        if (_size != size)
        {
            _size = size;
            _surface.Options = new(size.X, size.Y);
            try
            {
                CheckLayout(_surface, ui, size, Screen!.Location);
                _layoutError = null;
            }
            catch (DslError error)
            {
                _layoutError = Describe(error);
            }
        }
        if (_layoutError is null) _surface.Render(ui);
    }

    private void ClearPreview()
    {
        _surface?.Dispose();
        _runtime?.Release();
        _surface = null;
        _runtime = null;
        Component = null;
        _layoutError = null;
    }

    public void Dispose() => ClearPreview();
}
