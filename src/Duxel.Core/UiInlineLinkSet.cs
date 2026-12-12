namespace Duxel.Core;

internal readonly record struct UiInlineLink(int Start, int End, string Label, string? Destination, Action Activate,
    UiInlineLinkStyle? Style = null);

internal sealed class UiInlineLinkStyle(UiTextDefaults focused, UiTextDefaults hovered, UiTextDefaults pressed)
{
    internal enum Change { None, Paint, Layout }
    internal UiTextDefaults Current { get; private set; }
    private UiVector2? _hoverReflowPoint, _suppressedHoverPoint;

    internal Change Update(UiButtonInteraction interaction, UiVector2? pointer)
    {
        // A hover style can shrink its hit area. Do not retrigger it when the original area
        // returns beneath the same pointer, or the paragraph will alternate layouts every frame.
        if (_suppressedHoverPoint != pointer)
            _suppressedHoverPoint = null;
        if (pointer.HasValue && pointer == _hoverReflowPoint && !interaction.Hovered)
            _suppressedHoverPoint = pointer;
        _hoverReflowPoint = null;
        var hovering = interaction.Hovered && !_suppressedHoverPoint.HasValue;
        var next = interaction.Focused ? focused : default;
        if (hovering)
            next = hovered.Merge(next);
        if (interaction.Held)
            next = pressed.Merge(next);
        var previous = Current;
        if (previous == next)
            return Change.None;
        Current = next;
        var reflow = previous.FontSize != next.FontSize || previous.LineHeight != next.LineHeight ||
            previous.Weight != next.Weight || previous.LetterSpacing != next.LetterSpacing;
        if (reflow && hovering)
            _hoverReflowPoint = pointer;
        return reflow ? Change.Layout : Change.Paint;
    }
}

internal sealed class UiInlineLinkSet(UiInlineLink[] links)
{
    internal sealed class Entry(UiInlineLink link, int index)
    {
        internal readonly UiInlineLink Link = link;
        internal readonly string Suffix = "/link/" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        internal readonly List<(int Line, UiRect Bounds)> Fragments = [];
        internal string ResolvedId = string.Empty;
    }

    internal Entry[] Entries { get; } = links.Select(static (link, index) => new Entry(link, index)).ToArray();
    private WeakReference<UiImmediateContext>? _owner;
    private string? _root;
    private UiVisualTextLines? _visual;
    private int _version;
    private UiInlineLinkStyle.Change _styleChange;

    internal void UpdateStyle(Entry entry, UiButtonInteraction interaction, UiVector2? pointer = null)
    {
        if (entry.Link.Style is not { } style)
            return;
        var change = style.Update(interaction, pointer);
        if (change > _styleChange)
            _styleChange = change;
    }

    internal UiInlineLinkStyle.Change TakeStyleChange()
    {
        var change = _styleChange;
        _styleChange = UiInlineLinkStyle.Change.None;
        return change;
    }

    internal void Bind(UiImmediateContext context, string identity, string root)
    {
        if (_owner is not null && _owner.TryGetTarget(out var owner) && ReferenceEquals(owner, context) && _root == root)
            return;
        Release();
        _owner = new(context);
        _root = root;
        foreach (var entry in Entries)
            entry.ResolvedId = context.GetID(identity + entry.Suffix);
    }

    internal void Prepare(UiVisualTextLines visual)
    {
        if (ReferenceEquals(visual, _visual) && _version == visual.Version)
            return;
        _visual = visual;
        _version = visual.Version;
        var firstLine = 0;
        foreach (var entry in Entries)
        {
            entry.Fragments.Clear();
            var link = entry.Link;
            while (firstLine < visual.Count && visual[firstLine].End <= link.Start)
                firstLine++;
            for (var line = firstLine; line < visual.Count && visual[line].Start < link.End; line++)
            {
                var row = visual[line];
                var start = Math.Max(row.Start, link.Start);
                var end = Math.Min(row.End, link.End);
                if (end > start)
                {
                    var (top, height) = visual.InlineLinkVerticalBounds(line);
                    foreach (var fragment in visual.SelectionFragments(start, end, line))
                        if (fragment.Width > 0 && height > 0)
                            entry.Fragments.Add((line, new(fragment.Left, top, fragment.Width, height)));
                }
            }
        }
    }

    internal void Release()
    {
        UiImmediateContext? owner = null;
        _owner?.TryGetTarget(out owner);
        foreach (var entry in Entries)
        {
            owner?.ReleaseInlineLinkInteraction(entry.ResolvedId);
            UpdateStyle(entry, default);
        }
        _owner = null;
        _root = null;
        _visual = null;
    }
}

public sealed partial class UiImmediateContext
{
    internal void ReleaseInlineLinkInteraction(string id)
    {
        if (_state.FocusedId == id)
            _state.FocusedId = null;
        if (_ownedControlFocus == id)
            _ownedControlFocus = null;
        if (_state.ActiveId == id)
            _state.ActiveId = null;
    }

    private string ProcessInlineLinks(UiInlineLinkSet links, string text, UiVisualTextLines visual, UiTextLayout layout,
        ReadOnlySpan<float> offsets, ref string? identity)
    {
        identity ??= UiWidget.NewPassiveAccessibilityIdentity();
        var root = ResolveId(identity);
        var bounds = new UiRect(layout.Position.X, layout.Position.Y, layout.Size.X, layout.Size.Y);
        var context = new UiControlContext(this);
        links.Bind(this, identity, root);
        links.Prepare(visual);
        using var clip = context.Clip(layout.ClipRect);
        ExposeAccessibility(root, _accessibilityParent, UiAccessibilityRole.Group, text, bounds,
            readOnly: true, focusable: false, valuePattern: false, literalLabel: true);
        var widget = _accessibilityWidget;
        _accessibilityWidget = null;
        List<Action>? activations = null;
        try
        {
            foreach (var entry in links.Entries)
            {
                UiRect? firstVisible = null, hit = null;
                UiRect accessible = default;
                foreach (var (line, fragment) in entry.Fragments)
                {
                    var region = IntersectRect(layout.ClipRect, PositionFragment(fragment, layout.Position, offsets, line));
                    if (region.Width <= 0 || region.Height <= 0)
                        continue;
                    accessible = firstVisible.HasValue ? MergeBounds(accessible, region) : region;
                    firstVisible ??= region;
                    if (hit is null && IsHovering(region))
                        hit = region;
                }

                var pointer = ProcessControlPointer(identity + entry.Suffix, hit.GetValueOrDefault(), UiButtonActivation.Release,
                    allowHit: hit.HasValue);
                var id = entry.ResolvedId;
                var interaction = ProcessControlKeyboard<LinkControlKeys>(id, firstVisible.GetValueOrDefault(), pointer);
                if (IsControlEnabled && IsHostWindowActive)
                    links.UpdateStyle(entry, interaction, _mousePosition);
                else
                    links.UpdateStyle(entry, default);
                interaction = ApplyAccessibilityInvoke(id, firstVisible.GetValueOrDefault(), interaction);
                var clickable = firstVisible is { } point ? new UiVector2(point.X + point.Width / 2, point.Y + point.Height / 2) : (UiVector2?)null;
                ExposeAccessibility(id, root, UiAccessibilityRole.Link, entry.Link.Label, accessible, entry.Link.Destination,
                    readOnly: true, valuePattern: entry.Link.Destination is not null, literalLabel: true, clickablePoint: clickable);
                if (interaction.Hovered && IsControlEnabled)
                    SetMouseCursor(UiMouseCursor.Hand);
                if (interaction.FocusVisible)
                    foreach (var (line, fragment) in entry.Fragments)
                        context.FocusOutline(PositionFragment(fragment, layout.Position, offsets, line), 2);
                if (interaction.Activated && firstVisible.HasValue && IsControlEnabled)
                {
                    _accessibility?.MarkInvoked(id);
                    (activations ??= []).Add(entry.Link.Activate);
                }
            }
        }
        finally { _accessibilityWidget = widget; }
        if (activations is not null)
            foreach (var activate in activations)
                activate();
        return root;
    }

    private static UiRect PositionFragment(UiRect fragment, UiVector2 position, ReadOnlySpan<float> offsets, int line)
        => fragment with { X = position.X + fragment.X + (offsets.IsEmpty ? 0 : offsets[line]), Y = position.Y + fragment.Y };

    private static UiRect MergeBounds(UiRect a, UiRect b)
    {
        var x = Math.Min(a.X, b.X);
        var y = Math.Min(a.Y, b.Y);
        return new(x, y, Math.Max(a.X + a.Width, b.X + b.Width) - x, Math.Max(a.Y + a.Height, b.Y + b.Height) - y);
    }
}
