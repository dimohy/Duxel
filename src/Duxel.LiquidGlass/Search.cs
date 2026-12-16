using System.Text;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

[UiDslOptions]
public sealed record GlassSearchItem(string Value, string Label, string? Description = null,
    [UiDslIgnore] UiMenuIcon Icon = default, [UiDslIgnore] string[]? Keywords = null, bool Disabled = false);

[UiDslOptions]
public sealed record GlassSearchLayer(string Value, string Label, GlassSearchItem[]? Items = null, [UiDslIgnore] UiMenuIcon Icon = default,
    [UiDslIgnore] Func<string, CancellationToken, Task<GlassSearchItem[]>>? Search = null);

[UiDslOptions]
public sealed record GlassSearchOptions(string Placeholder = "Search", string? DefaultLayer = null,
    int LayersAfter = 2000, bool Arrive = false, string Empty = "No results", int Limit = 50,
    float Width = 320, GlassAppearance? Appearance = null, [UiDslIgnore] Action<string>? OnQueryChange = null,
    [UiDslIgnore] Action<string?>? OnLayerChange = null, [UiDslIgnore] Func<int, string>? ResultCount = null, [UiDslIgnore] Action<Exception>? OnError = null,
    float MaxListHeight = 320, Func<string>? ReadPlaceholder = null);

public static partial class Glass
{
    /// <summary>Store the selected item value in a binding, including in a YAML view.</summary>
    public static UiWidget Search(string label, GlassSearchLayer[] layers, UiBinding<string?> selected,
        GlassSearchOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return Search(label, layers, (item, _) => selected.Value = item.Value, options);
    }

    public static UiWidget Search(string label, GlassSearchLayer[] layers, Action<GlassSearchItem, GlassSearchLayer> onAction,
        GlassSearchOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(onAction);
        return Search(label, layers, (item, layer) => { onAction(item, layer); return Task.CompletedTask; }, options);
    }

    public static UiWidget Search(string label, GlassSearchLayer[] layers, Func<GlassSearchItem, GlassSearchLayer, Task> onAction,
        GlassSearchOptions? options = null, UiBinding<string>? query = null) =>
        new GlassSearchControl(label, layers, onAction, options ?? new(), query ?? LocalValue(string.Empty, null));
}

internal sealed partial class GlassSearchControl : GlassEditor
{
    private readonly record struct Row(string Id, GlassSearchItem Item, GlassSearchLayer Layer, int Score, int Order);
    private readonly record struct Pending(GlassSearchLayer Layer, Task<GlassSearchItem[]> Work);
    private readonly GlassSearchOptions _options;
    private readonly GlassSearchLayer[] _layers;
    private readonly Func<GlassSearchItem, GlassSearchLayer, Task> _action;
    private readonly List<Row> _rows = [];
    private readonly List<Pending> _queries = [];
    private readonly HashSet<string> _answers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, GlassSearchItem[]> _remote = new(StringComparer.Ordinal);
    private readonly GlassOperation _invoke = new();
    private GlassSearchLayer? _layer;
    private string? _pendingKey, _query, _suffix;
    private string _previous = string.Empty;
    private int _highlight = -1, _revision, _runningVersion;
    private CancellationTokenSource? _cancel;
    private double _announceAt;
    private bool _reveal, _dismissed;
    private bool HasQuery => Value.Length > 0 || _layer != null;
    private string Value => Text.Value;
    private bool Open => !_dismissed && HasQuery && (_rows.Count > 0 || _queries.Count == 0);
    protected override UiInputOptions EditorOptions => new() { EditorRole = UiAccessibilityRole.ComboBox };
    protected override (float Left, float Right) Padding(UiControlContext c, UiRect field)
    {
        float right = 14 + (_queries.Count != 0 || _rows.Count != 0 && Open ? 34 : 0) + _spread;
        _chipWidth = 0;
        if (_layer is { } layer)
        {
            using var font = GlassWidget.Font(c, 13);
            float w = c.MeasureText(layer.Label).X + (layer.Icon.IsEmpty ? 18 : 38);
            _chipWidth = Math.Min(w, Math.Max(0, field.Width - right - 86));
        }
        return (_chipWidth > 0 ? _chipWidth + 54 : 44, right);
    }

    internal GlassSearchControl(string label, GlassSearchLayer[] layers, Func<GlassSearchItem, GlassSearchLayer, Task> invoke,
        GlassSearchOptions options, UiBinding<string> query) : base(label, null, query, options.Width, 48, 4096, options.Appearance)
    {
        ArgumentNullException.ThrowIfNull(layers);
        ArgumentNullException.ThrowIfNull(invoke);
        if (layers.Length == 0 || options.Limit <= 0 || options.LayersAfter < 0 ||
            options.MaxListHeight is not (> 0 and <= float.MaxValue))
            throw new ArgumentOutOfRangeException(nameof(options));
        _layers = [.. layers];
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var layer in layers)
        {
            if (string.IsNullOrWhiteSpace(layer.Value) || string.IsNullOrWhiteSpace(layer.Label) || !names.Add(layer.Value))
                throw new ArgumentException("Each layer needs a distinct value and a name.", nameof(layers));
            if (layer.Value == options.DefaultLayer)
                _layer = layer;
        }
        if (options.DefaultLayer != null && _layer == null)
            throw new ArgumentException("Unknown initial layer.", nameof(options));
        _options = options;
        _action = invoke;
    }

    protected override void Before(UiImmediateContext ui)
    {
        _previous = Value;
        if (Value != _query)
            Refresh();
        for (int i = _queries.Count - 1; i >= 0; i--)
        {
            var (layer, work) = _queries[i];
            if (!work.IsCompleted)
                continue;
            _queries.RemoveAt(i);
            if (work.IsCompletedSuccessfully)
                _remote[layer.Value] = work.Result;
            else if (work.IsFaulted)
            {
                if (_options.OnError != null)
                    _options.OnError(work.Exception!.GetBaseException());
                else
                    work.GetAwaiter().GetResult();
            }
            Rank();
        }
        _invoke.Step(new(ui), _revision, 0, _options.OnError);
        if (_invoke.Completed && _runningVersion == _revision)
        {
            if (Value.Length != 0)
                SetText(string.Empty);
            if (_layer != null)
                Choose(null);
            _pendingKey = null;
        }
        if (!_invoke.Pending)
            _pendingKey = null;
        if (_announceAt == 0 && Open)
            _announceAt = ui.GetTime() + .28;
    }

    protected override void SetText(string value)
    {
        if (Value == value)
            return;
        Text.Value = value;
        _options.OnQueryChange?.Invoke(Value);
        Refresh();
    }

    private void Choose(GlassSearchLayer? layer)
    {
        _layer = layer;
        _options.OnLayerChange?.Invoke(layer?.Value);
        StartEditing = true;
        Refresh();
    }

    private void Refresh()
    {
        _revision++;
        _query = Value;
        _dismissed = false;
        _cancel?.Cancel();
        _cancel?.Dispose();
        _cancel = null;
        _queries.Clear();
        if (HasQuery)
        {
            foreach (var layer in _layers)
            {
                if (_layer != null && layer != _layer || layer.Search == null)
                    continue;
                var token = (_cancel ??= new()).Token;
                var work = Ask(layer, Value, token);
                _queries.Add(new(layer, work));
                work.ConfigureAwait(false).GetAwaiter().OnCompleted(() =>
                {
                    if (work.IsFaulted)
                        _ = work.Exception;
                    if (!token.IsCancellationRequested)
                        RequestFrame();
                });
            }
            Rank();
        }
        else
        {
            _remote.Clear();
            _suffix = null;
        }
        InvalidateState();
    }

    private static async Task<GlassSearchItem[]> Ask(GlassSearchLayer layer, string query, CancellationToken token) =>
        await layer.Search!(query, token).ConfigureAwait(false) ?? throw new InvalidOperationException("Search returned no array.");

    private static string Fold(string text)
    {
        var normalized = UiTextNormalization.Compatibility(text, decompose: true).Replace('ı', 'i').ToLowerInvariant();
        int first = normalized.AsSpan().IndexOfAnyInRange('\u0300', '\u036f');
        if (first < 0)
            return normalized;
        var output = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
            if (ch is < '\u0300' or > '\u036f')
                output.Append(ch);
        return output.ToString();
    }
    private static int Score(GlassSearchItem item, string needle)
    {
        if (needle.Length == 0)
            return 1;
        string label = Fold(item.Label);
        if (label.StartsWith(needle, StringComparison.Ordinal))
            return 5;
        for (int i = 1; i < label.Length; i++)
            if ((char.IsWhiteSpace(label[i - 1]) || label[i - 1] is '-' or '_' or '.' or '/') &&
                label.AsSpan(i).StartsWith(needle, StringComparison.Ordinal))
                return 4;
        if (label.Contains(needle, StringComparison.Ordinal))
            return 3;
        if (item.Keywords != null)
            foreach (var key in item.Keywords)
                if (Fold(key).Contains(needle, StringComparison.Ordinal))
                    return 2;
        return 0;
    }

    private void Rank()
    {
        _rows.Clear();
        _answers.Clear();
        var seen = new HashSet<(string, string)>();
        var typed = Fold(Value.Trim());
        foreach (var layer in _layers)
        {
            if (_layer != null && layer != _layer)
                continue;
            Add(layer, layer.Items, false);
            if (_remote.TryGetValue(layer.Value, out var remote))
                Add(layer, remote, true);
        }
        void Add(GlassSearchLayer layer, GlassSearchItem[]? items, bool remote)
        {
            if (items == null)
                return;
            foreach (var item in items)
            {
                int score = Score(item, typed);
                if (!remote && score == 0 || !seen.Add((layer.Value, item.Value)))
                    continue;
                _answers.Add(layer.Value);
                _rows.Add(new(layer.Value.Length + "/" + layer.Value + item.Value, item, layer, Math.Max(1, score), _rows.Count));
            }
        }
        _rows.Sort(static (a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.Order.CompareTo(b.Order));
        if (_rows.Count > _options.Limit)
            _rows.RemoveRange(_options.Limit, _rows.Count - _options.Limit);
        _highlight = _rows.FindIndex(static r => !r.Item.Disabled);
        _reveal = true;
        _announceAt = 0;
        _suffix = null;
        _scroll = 0;
        if (_rows.Count > 0 && Value.Length is > 0 and < 32)
        {
            var best = _rows[0].Item.Label;
            if (best.Length > Value.Length && Fold(best[..Value.Length]) == Fold(Value))
                _suffix = best[Value.Length..];
        }
    }

    private void MoveHighlight(int step)
    {
        if (_rows.Count == 0)
            return;
        int index = _highlight;
        for (int i = 0; i < _rows.Count; i++)
        {
            index = (index + step + _rows.Count) % _rows.Count;
            if (_rows[index].Item.Disabled)
                continue;
            _highlight = index;
            _reveal = true;
            RequestFrame();
            break;
        }
    }

    private void Invoke(int index, double now)
    {
        if (_invoke.Pending || index < 0 || index >= _rows.Count || _rows[index].Item.Disabled)
            return;
        var row = _rows[index];
        _runningVersion = _revision;
        _pendingKey = row.Id;
        _invoke.Start(() => _action(row.Item, row.Layer), RequestFrame, now);
        RequestFrame();
    }

    private void Keys(UiImmediateContext ui, in UiInputEditResult edit)
    {
        if (!edit.Active || edit.HadImeCommit || !string.IsNullOrEmpty(edit.CompositionText))
            return;
        bool plain = ui.GetKeyModifiers() == KeyModifiers.None;
        if (ui.IsKeyPressed(UiKey.Escape, false) && HasQuery)
        {
            if (Value != "")
                SetText(string.Empty);
            else
                Choose(null);
            return;
        }
        if (ui.IsKeyPressed(UiKey.Backspace, false) && Value == "" && _previous == "" && _layer != null)
        {
            Choose(null);
            return;
        }
        if (!Open)
            return;
        if (_suffix != null)
        {
            bool end = edit.CaretIndex == Value.Length && !edit.Selection.HasSelection;
            if (plain && (ui.IsKeyPressed(UiKey.Tab, false) || end && ui.IsKeyPressed(UiKey.RightArrow, false)))
            {
                SetText(_rows[0].Item.Label);
                ui.FocusPlacedEditor(edit.Id, Value.Length);
                return;
            }
            ui.ReserveCompletionTab(edit.Id);
        }
        if (ui.IsKeyPressed(UiKey.DownArrow))
            MoveHighlight(1);
        if (ui.IsKeyPressed(UiKey.UpArrow))
            MoveHighlight(-1);
        if (ui.IsKeyPressed(UiKey.Enter, false))
            Invoke(_highlight, ui.GetTime());
    }

    private protected override void ReleaseOwnedResources()
    {
        _cancel?.Cancel();
        _cancel?.Dispose();
        _queries.Clear();
        base.ReleaseOwnedResources();
    }
}
