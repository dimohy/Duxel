using System.Numerics;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

public enum GlassAccordionVariant
{
    Pills, Tiles
}

[UiDslOptions]
public sealed record GlassAccordionItem(string Value, string Label, string Text = "", bool Disabled = false,
    UiWidget? Content = null, [UiDslIgnore] Action<bool>? OnOpenChange = null, bool KeepMounted = false, bool HiddenUntilFound = false);

[UiDslOptions]
public sealed record GlassAccordionOptions(GlassAccordionVariant Variant = GlassAccordionVariant.Pills,
    bool Multiple = false, bool Collapsible = true, bool Disabled = false, bool Bounce = true, float Width = 448,
    GlassAppearance? Appearance = null, string PreviousLabel = "Previous", string NextLabel = "Next", string CloseLabel = "Close",
    bool KeepMounted = false, bool HiddenUntilFound = false, [UiDslIgnore] UiMenuIcon PreviousIcon = default, [UiDslIgnore] UiMenuIcon NextIcon = default,
    [UiDslIgnore] UiMenuIcon CloseIcon = default);

public sealed class GlassAccordionController
{
    private GlassAccordionControl? _owner;
    private GlassAccordionControl Owner => _owner ?? throw new InvalidOperationException("The accordion is not mounted.");
    public void Open(string value) => Owner.Change(Owner.Index(value), true);
    public void Close(string value) => Owner.Change(Owner.Index(value), false);
    public void Toggle(string value) => Owner.Change(Owner.Index(value), null);
    public void CloseAll() => Owner.CloseAll();
    /// <summary>Reveal searchable content on hosts where find is implemented by the application.</summary>
    public bool Find(string query) => Owner.Find(query);
    internal void Attach(GlassAccordionControl owner)
    {
        if (_owner != null)
            throw new InvalidOperationException("An accordion controller already has an owner.");
        _owner = owner;
    }
    internal void Detach() => _owner = null;
}

public static partial class Glass
{
    public static UiWidget Accordion(string label, GlassAccordionItem[] items, UiBinding<string[]> value,
        GlassAccordionOptions? options = null, GlassAccordionController? controller = null) =>
        new GlassAccordionControl(label, items, value, options ?? new(), controller);
    public static UiWidget Accordion(string label, GlassAccordionItem[] items, GlassAccordionOptions? options = null,
        string[]? defaultValue = null, [UiDslIgnore] Action<string[]>? onValueChange = null, GlassAccordionController? controller = null) =>
        Accordion(label, items, LocalValue(defaultValue ?? [], onValueChange), options, controller);
}

internal sealed partial class GlassAccordionControl : GlassWidget
{
    private sealed class Entry
    {
        internal UiSpringMotion Spring, Space, Corners;
        internal UiFloatTransition Size, Header, Content, Arrow;
        internal UiControlTextBlock Text, Title;
        internal float Progress, Width, Height, ChildHeight, Gap, Alpha, HeaderAlpha, Round, Angle, TitleHeight;
        internal GlassFlash Flash;
        internal bool Expanded, Animating, Ready, Light;
    }
    private readonly GlassAccordionOptions _options;
    private readonly string _label;
    private readonly GlassAccordionItem[] _items;
    private readonly UiBinding<string[]> _open;
    private readonly GlassAccordionController? _controller;
    private readonly Entry[] _entries;
    private int _current = -1, _lastOpen = -1;
    private UiFloatTransition _controlOpacity;
    private readonly GlassPress[] _press = new GlassPress[3];
    private static readonly UiCubicBezier Morph = new(.645, .045, .355, 1);
    private static readonly UiCubicBezier Fade = new(0, 0, .58, 1);
    private static readonly UiCubicBezier Quick = new(.23, 1, .32, 1);
    private static readonly UiCubicBezier Answer = new(.22, 1, .36, 1);
    private static readonly UiCubicBezier Turn = new(.4, 0, .2, 1);
    private int _restore = -1;
    private bool _focusBody;
    private bool Pills => _options.Variant == GlassAccordionVariant.Pills;
    protected override float FontSize => 16;

    internal GlassAccordionControl(string label, GlassAccordionItem[] items, UiBinding<string[]> open, GlassAccordionOptions options,
        GlassAccordionController? controller) : base(options.Appearance ?? GlassAppearance.Pane with
        {
            PointerLight = false,
            Shadow = 0
        })
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(open);
        if (items.Length == 0 || options.Width is not (> 0 and <= float.MaxValue))
            throw new ArgumentOutOfRangeException(nameof(items));
        _label = label;
        _items = [.. items];
        _entries = new Entry[items.Length];
        _open = open;
        _options = options;
        _controller = controller;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Label);
            if (string.IsNullOrWhiteSpace(item.Value) || !seen.Add(item.Value))
                throw new ArgumentException("Accordion items need distinct values.", nameof(items));
            if (item.Content != null)
                OwnChild(item.Value, item.Content);
            _entries[i] = new();
        }
        if (!_options.Multiple && open.Value.Length > 1 || open.Value.Any(x => !seen.Contains(x)))
            throw new ArgumentException("The open values do not match the accordion.", nameof(open));
        if (!_options.Collapsible && open.Value.Length == 0 && Next(-1, 1) is >= 0 and var first)
            open.Value = [_items[first].Value];
        _controller?.Attach(this);
    }

    internal int Index(string value)
    {
        int index = Array.FindIndex(_items, item => item.Value == value);
        return index < 0 ? throw new ArgumentException("Unknown accordion item.", nameof(value)) : index;
    }
    internal bool Find(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return false;
        for (int i = 0; i < _items.Length; i++)
        {
            var item = _items[i];
            if (_options.Disabled || item.Disabled || !(_options.HiddenUntilFound || item.HiddenUntilFound) ||
                !item.Text.Contains(query, StringComparison.OrdinalIgnoreCase))
                continue;
            Change(i, true);
            return true;
        }
        return false;
    }
    internal void CloseAll()
    {
        if (_options.Disabled)
            return;
        foreach (var value in _open.Value)
            Change(Index(value), false);
    }
    private int Next(int index, int delta)
    {
        for (int i = index + delta; (uint)i < (uint)_items.Length; i += delta)
            if (!_items[i].Disabled)
                return i;
        return -1;
    }
    internal void Change(int index, bool? expand, bool keepFocus = false)
    {
        var item = _items[index];
        if (_options.Disabled || item.Disabled)
            return;
        var open = _open.Value;
        bool was = open.Contains(item.Value);
        bool show = expand ?? !was;
        if (show == was || !show && !_options.Collapsible && open.Length <= 1)
            return;
        string[] next;
        if (show)
        {
            if (!_options.Multiple)
                foreach (string key in open)
                    _items[Index(key)].OnOpenChange?.Invoke(false);
            next = _options.Multiple ? [.. open, item.Value] : [item.Value];
        }
        else
            next = Array.FindAll(open, x => x != item.Value);
        item.OnOpenChange?.Invoke(show);
        _open.Value = next;
        _current = show ? index : -1;
        _focusBody = Pills && show && !keepFocus;
        if (!show && Pills)
            _restore = index;
        InvalidateState();
    }

    private void Advance(Entry entry, bool open, bool above, bool first, in GlassMotion motion)
    {
        float target = open ? 1 : 0;
        bool quick = motion.Quick;
        // A layout pass can run several times before paint. Keep a single
        // pending light and skip initially open items.
        entry.Light = open && !motion.Reduced && (entry.Light || entry.Ready && !entry.Expanded);
        entry.Ready = true;
        entry.Expanded = open;
        if (Pills)
        {
            var size = entry.Size.Update(target, motion.Now, new UiTransitionOptions(quick ? open ? .3 : .25 : .45)
            {
                Curve = Morph,
                ReducedMotion = motion.Reduced
            });
            entry.Progress = size.Value;
            // The heading is leaving before the answer enters. Neither follows
            // the geometry's easing curve, especially on a reversal.
            var label = entry.Header.Update(1 - target, motion.Now, new UiTransitionOptions(open || quick ? .15 : .3)
            {
                Curve = quick ? Quick : Fade,
                DelaySeconds = open ? 0 : quick ? .15 : .2,
                ReducedMotion = motion.Reduced
            });
            var body = entry.Content.Update(target, motion.Now, new UiTransitionOptions(
                open ? quick ? .2 : .4 : quick ? .12 : .15)
            {
                Curve = quick ? Quick : Fade,
                DelaySeconds = open ? quick ? .1 : .15 : 0,
                ReducedMotion = motion.Reduced
            });
            entry.Alpha = body.Value;
            entry.HeaderAlpha = label.Value;
            entry.Animating = size.Running || label.Running || body.Running;
            entry.Gap = first ? 0 : 12;
        }
        else
        {
            float omega = MathF.Sqrt(quick ? 545 : 300);
            float damping = quick ? _options.Bounce ? 35 : 47 : _options.Bounce ? 20 : 35;
            float ratio = damping / (2 * omega);
            entry.Progress = entry.Spring.Advance(motion.Now, target, omega, ratio, motion.Reduced);
            // Each expanded tile contributes 10px on both edges. Between
            // closed neighbours the two hairlines instead overlap by 1px.
            float gap = open || above ? (open ? 10 : 0) + (above ? 10 : 0) : first ? 0 : -1;
            entry.Gap = entry.Space.Advance(motion.Now, gap, omega, ratio, motion.Reduced);
            entry.Round = entry.Corners.Advance(motion.Now, first || open || above ? 18 : 0, omega, ratio, motion.Reduced);
            var answer = entry.Content.Update(target, motion.Now, new UiTransitionOptions(.3)
            {
                Curve = Answer,
                ReducedMotion = motion.Reduced
            });
            var arrow = entry.Arrow.Update(target, motion.Now, new UiTransitionOptions(.2)
            {
                Curve = Turn,
                ReducedMotion = motion.Reduced
            });
            entry.Alpha = answer.Value;
            entry.Angle = arrow.Value * MathF.PI;
            entry.Animating = entry.Spring.IsRunning || entry.Space.IsRunning || entry.Corners.IsRunning ||
                answer.Running || arrow.Running;
        }
    }

    private static float SideSpace(float width) => Math.Min(48, width * .2f);

    protected override UiVector2 Measure(UiControlContext c)
    {
        float width = c.Immediate.ConstrainLayoutWidth(_options.Width);
        float bodyWidth = Pills ? Math.Min(400, Math.Max(1, width - 2 * SideSpace(width))) : width;
        float textWidth = Math.Max(1, bodyWidth - (Pills ? 56 : 48));
        float h = 0;
        var motion = new GlassMotion(c, Style, default);
        var open = _open.Value;
        _current = -1;
        for (int i = 0; i < _items.Length; i++)
        {
            var entry = _entries[i];
            var item = _items[i];
            Advance(entry, open.Contains(item.Value), i > 0 && _entries[i - 1].Expanded, i == 0, motion);
            if (Pills)
                entry.TitleHeight = 56;
            else
            {
                entry.Title = c.MeasureTextBlock(c.WrapText(item.Label, Math.Max(1, width - 80)));
                entry.TitleHeight = Math.Max(46, entry.Title.Size.Y + 20);
            }
            if (entry.Expanded)
                _current = i;
            bool mounted = entry.Expanded || entry.Animating || _options.KeepMounted ||
                item.KeepMounted || _options.HiddenUntilFound || item.HiddenUntilFound;
            if (mounted)
            {
                using var font = Font(c, 16);
                if (item.Text.Length > 0)
                    entry.Text = c.MeasureTextBlock(c.WrapText(item.Text, textWidth));
                if (item.Content != null)
                    entry.ChildHeight = c.Immediate.MeasureClippedLayoutDecoration(item.Content, new(0, textWidth, 0, float.PositiveInfinity)).Y;
            }
            float closed = Math.Min(bodyWidth, c.MeasureText(item.Label).X + 86);
            entry.Width = Pills ? closed + (bodyWidth - closed) * entry.Progress : width;
            float content = entry.Text.Size.Y + entry.ChildHeight + (entry.Text.Size.Y > 0 && entry.ChildHeight > 0 ? 12 : 0);
            entry.Height = Math.Max(1, entry.TitleHeight + (Pills ? content : content + 14) * entry.Progress);
            h += entry.Height + entry.Gap;
        }
        if (!Pills && _entries.Length > 0)
            h += 10 * Math.Max(0, _entries[^1].Progress);
        return new(width, Pills ? Math.Max(128, h) : h);
    }
    private protected override void ReleaseOwnedResources()
    {
        _controller?.Detach();
        base.ReleaseOwnedResources();
    }
}
