using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

[UiDslOptions]
public sealed record GlassSelectOptions(string? Placeholder = null, float Width = 256, bool Disabled = false,
    GlassAppearance? Appearance = null, string? Name = null, float MaximumHeight = 300, bool MatchWidth = true,
    GlassPlacement? Placement = null, UiBinding<bool>? Open = null);

[UiDslOptions]
public sealed record GlassMenuOptions(GlassPlacement? Placement = null, float Width = 176,
    GlassButtonOptions? Trigger = null, GlassAppearance? Appearance = null, bool DefaultOpen = false,
    UiBinding<bool>? Open = null, float? MaximumHeight = null, bool MatchWidth = false);

public enum GlassMenuKind
{
    Action, Separator, Label, Checkbox, Radio, Submenu
}

/// <summary>Commands, named sections and single or multiple choices can share a menu.</summary>
[UiDslOptions]
public sealed record GlassMenuItem(string Value, string Label, bool Disabled = false, bool Destructive = false,
    [UiDslIgnore] UiMenuIcon Icon = default, string? Shortcut = null, bool CloseOnSelect = true,
    GlassMenuKind Kind = GlassMenuKind.Action, UiBinding<bool>? Checked = null, [UiDslIgnore] UiMenuRadioGroup? Group = null,
    [UiDslIgnore] GlassMenuItem[]? Children = null, GlassPlacement? Placement = null, Action? OnSelect = null)
{
    public static GlassMenuItem Separator(string value) => new(value, string.Empty, true, Kind: GlassMenuKind.Separator);
    public static GlassMenuItem Heading(string value, string label) => new(value, label, true, Kind: GlassMenuKind.Label);
    public static GlassMenuItem Check(string value, string label, UiBinding<bool> check, bool closeOnSelect = false) =>
        new(value, label, CloseOnSelect: closeOnSelect, Kind: GlassMenuKind.Checkbox, Checked: check);
    public static GlassMenuItem Radio(string value, string label, UiMenuRadioGroup group, bool closeOnSelect = false) =>
        new(value, label, CloseOnSelect: closeOnSelect, Kind: GlassMenuKind.Radio, Group: group);
    public static GlassMenuItem Submenu(string value, string label, params GlassMenuItem[] children) =>
        new(value, label, Kind: GlassMenuKind.Submenu, Children: children);
}

public static partial class Glass
{
    /// <summary>Use the desktop pop-up button by default. A custom material or placement opts into
    /// the floating, animated menu with separate trigger and panel surfaces.</summary>
    public static UiWidget Select(string label, UiBinding<string?> value, GlassOption[] items,
        GlassSelectOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        var select = options ?? new();
        var choices = Array.ConvertAll(Choices(items), static item => new UiSelectOption(item.Value, item.Label, !item.Disabled)
        {
            Icon = item.Icon,
            Description = item.Description
        });
        if (select.Appearance is not null || select.Placement is not null)
            return new GlassMenuControl(label, value, choices, select);

        string name = !string.IsNullOrWhiteSpace(label) ? label
            : !string.IsNullOrWhiteSpace(select.Name) ? select.Name
            : !string.IsNullOrWhiteSpace(select.Placeholder) ? select.Placeholder : "Select";
        return new DesktopSelect(name, value, choices, new UiDropdownOptions(
            Width: select.Width, Placeholder: select.Placeholder, MaximumPopupHeight: select.MaximumHeight)
            { MatchAnchorWidth = select.MatchWidth }, select.Disabled) { Open = select.Open };
    }

    public static UiWidget Select(string label, GlassOption[] items, string? defaultValue = null,
        [UiDslIgnore] Action<string?>? onValueChange = null, GlassSelectOptions? options = null) =>
        Select(label, LocalValue(defaultValue, onValueChange), items, options);

    internal static UiBinding<T> LocalValue<T>(T value, Action<T>? onChange)
        => new(() => value, next =>
        {
            if (EqualityComparer<T>.Default.Equals(value, next))
                return;
            value = next;
            onChange?.Invoke(next);
        });

    public static UiWidget DropdownMenu(string label, GlassMenuItem[] items, [UiDslIgnore] Action<string>? onSelect = null,
        GlassMenuOptions? options = null) => new GlassMenuControl(label, items, onSelect, options ?? new(), false);

    public static UiWidget Menu(string label, GlassMenuItem[] items, [UiDslIgnore] Action<string>? onSelect = null,
        GlassMenuOptions? options = null) => new GlassMenuControl(label, items, onSelect, options ?? new(), true);
}

internal sealed class GlassMenuControl : GlassWidget, IUiMenuSurfaceEffect, IUiLabelTarget
{
    private readonly string _title;
    private readonly UiMenuInputState _state = new();
    private readonly UiMenuOption[] _items;
    private readonly UiOptionSelection? _selection;
    private readonly GlassSelectOptions? _select;
    private readonly GlassButtonOptions _trigger;
    private readonly GlassAppearance _panel;
    private static readonly GlassPlacement ChildPlacement = new(GlassSide.Right, GlassAlignment.Start);
    private readonly GlassPlacement _placement;
    private readonly GlassPopup _popup;
    private readonly UiMenuOptions _options;
    private readonly Action<string>? _invoke;
    private readonly Dictionary<string, GlassMenuItem> _commands = new(StringComparer.Ordinal);
    private readonly Dictionary<string, GlassPopup> _submenus = new(StringComparer.Ordinal);
    private readonly bool _menu;
    private GlassPress _press;
    private GlassSwap _swap;
    private GlassPopup _current;
    private int _row;
    private readonly record struct PaintedRow(UiMenuItemContent Item, UiRect Area, UiButtonInteraction Hit, bool Enabled, float Entrance);
    private readonly Dictionary<GlassPopup, List<PaintedRow>> _painted = [];
    internal UiRect? GroupAnchor
    {
        get; set;
    }
    internal bool IconOnly => _trigger.IconOnly;
    internal GlassPopup? LiftedGroup => GroupAnchor.HasValue && _popup.OwnsTrigger ? _popup : null;

    internal void ShareSurface(GlassAppearance group)
    {
        _popup.TriggerStyle = group;
        if (group.Material == GlassMaterial.Tinted)
            _popup.PanelStyle = _panel with
            {
                Material = group.Material,
                Tint = 1,
                Color = group.Color,
                DarkColor = group.DarkColor,
                Foreground = group.Foreground
            };
    }

    internal GlassMenuControl(string label, UiBinding<string?> binding, UiSelectOption[] options, GlassSelectOptions select)
        : base(select.Appearance)
    {
        _title = label ?? throw new ArgumentNullException(nameof(label));
        _select = select;
        _trigger = new(GlassSize.Large, Disabled: select.Disabled, Width: select.Width);
        _selection = new(options, binding);
        _items = _selection.MenuItems;
        _state.OpenBinding = select.Open;
        _placement = select.Placement ?? new(Align: GlassAlignment.Start);
        _panel = Panel(select.Appearance);
        _current = _popup = new(_placement, _placement.Over == GlassOver.Neck ? GlassExpansion.Stretch : GlassExpansion.Morph, _panel, Style);
        _options = PopupOptions(select.MatchWidth ? select.Width : 160, select.MaximumHeight, select.MatchWidth);
    }

    internal GlassMenuControl(string label, GlassMenuItem[] items, Action<string>? onSelect, GlassMenuOptions options, bool menu)
        : base(options.Trigger?.Appearance ?? options.Appearance)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        _title = label;
        _menu = menu;
        _trigger = options.Trigger ?? new(GlassSize.Large);
        _placement = options.Placement ?? (menu ? new(Align: GlassAlignment.Start) : new());
        _panel = Panel(options.Appearance);
        _current = _popup = new(_placement, menu ? GlassExpansion.Menu :
            _placement.Over == GlassOver.Neck ? GlassExpansion.Stretch : GlassExpansion.Morph, _panel, Style);
        _state.OpenBinding = options.Open ?? (options.DefaultOpen ? new UiState<bool>(true).Binding : null);
        _invoke = onSelect;
        _items = ConvertItems(items);
        _options = PopupOptions(options.Width, options.MaximumHeight, options.MatchWidth);
    }

    private GlassAppearance Panel(GlassAppearance? style) =>
        (style ?? GlassAppearance.Pane with
        {
            Radius = 24,
            Tempo = Style.Tempo,
            ReducedMotion = Style.ReducedMotion
        }).Validate();

    private UiMenuOption[] ConvertItems(GlassMenuItem[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Length == 0)
            throw new ArgumentException("Menus need at least one row.", nameof(items));
        var rows = new UiMenuOption[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            var it = items[i] ?? throw new ArgumentException("Null menu item.", nameof(items));
            if (!_commands.TryAdd(it.Value, it))
                throw new ArgumentException("Menu values must be unique throughout the hierarchy.", nameof(items));
            bool enabled = !it.Disabled;
            var row = it.Kind switch
            {
                GlassMenuKind.Separator => UiMenuOption.Separator(it.Value),
                GlassMenuKind.Label => new UiMenuOption(it.Value, it.Label, false),
                GlassMenuKind.Submenu => UiMenuOption.Submenu(it.Value, it.Label,
                    ConvertItems(it.Children ?? throw new ArgumentException("Missing submenu.")), enabled),
                GlassMenuKind.Checkbox => UiMenuOption.Checkbox(it.Value, it.Label,
                    it.Checked ?? new UiState<bool>(false).Binding, enabled),
                GlassMenuKind.Radio => UiMenuOption.Radio(it.Value, it.Label,
                    it.Group ?? throw new ArgumentException("Missing radio group."), enabled),
                _ => new UiMenuOption(it.Value, it.Label, enabled)
            };
            rows[i] = row with
            {
                Icon = it.Icon,
                SecondaryContent = it.Shortcut
            };
        }
        return UiMenuItems.Validate(rows);
    }

    private UiMenuOptions PopupOptions(float width, float? height, bool match)
    {
        if (!float.IsFinite(width) || width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        return new UiMenuOptions(width, 40, 6, MaximumWidth: match ? width : null)
        {
            TouchScroll = true,
            RespectWindowInsets = true,
            MatchAnchorWidth = match,
            DismissOnBack = true,
            AllowMenusWithOnlyDisabledItems = true,
            MaximumHeight = height,
            SurfaceEffect = this,
            RovingHighlight = true,
            ReducedMotion = true,
            ArrangePopup = (a, s, w, _) => _placement.Arrange(a, match ? new(a.Width, s.Y) : s, w,
                _menu ? 8 : 12)
        }.Validate();
    }

    protected override float FontSize => 15;
    private float Header => _select != null && _title.Length > 0 && UiLabel.Find(this) == null ? 28 : 0;
    private string Name => _title.Length > 0 ? _title : _select?.Name ?? _select?.Placeholder ?? "Select";
    protected override UiVector2 Measure(UiControlContext c)
    {
        var h = Glass.Height(_trigger.Size);
        var w = _trigger.IconOnly ? h : c.MeasureText(_title).X + h + (_trigger.Icon.IsEmpty ? 0 : 24);
        return new(_trigger.Width ?? w, Header + h);
    }

    protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
    {
        var ui = c.Immediate;
        var a = r with
        {
            Y = r.Y + Header,
            Height = r.Height - Header
        };
        _selection?.Synchronize();
        int i = _selection?.FirstSelected() ?? -1;
        var caption = _selection == null ? _title : i >= 0 ? _items[i].Label : _select?.Placeholder ?? string.Empty;
        bool was = _state.Open;
        if (_trigger.Disabled)
            ui.BeginDisabled();
        try
        {
            var id = _select?.Name is { Length: > 0 } name ? PrimaryInputId(name) : InputId;
            var hit = ui.ProcessMenuTrigger(id, Name, _items, _state, a, triggerRole:
                _selection == null ? UiAccessibilityRole.Button : UiAccessibilityRole.ComboBox,
                triggerValue: _selection is null ? null : caption);
            var glass = _press.Step(c, motion, a, hit, _trigger.Pull);
            var ink = Opacity(Ink(c, _popup.TriggerStyle), c.IsEnabled ? 1 : .4f);
            if (Header > 0)
            {
                using var smaller = Font(c, 14);
                Label(c, _title, r with
                {
                    Height = 20
                }, ink, GlassAlignment.Start);
            }
            // Core owns focus, scrolling, type-ahead, dismissal and the open binding.
            var selected = ui.RenderMenuPopup<GlassMenuRows>(id, Name, _items, _options, _state, a, hit,
                _selection, _state.OpenBinding?.Value, focusOnOpen: _selection != null || !hit.Activated || ui.LastPressWasKey);
            if (!_state.Open)
                Close(c, _popup);
            if (_submenus.Count > 0)
            {
                foreach (var (key, sub) in _submenus)
                {
                    var parent = _state;
                    while (parent.Child is { Open: true } child && parent.ChildValue != key)
                        parent = child;
                    if (parent.ChildValue != key || parent.Child?.Open != true)
                        Close(c, sub);
                }
            }
            if (selected != null)
            {
                if (_commands.TryGetValue(selected, out var command))
                    command.OnSelect?.Invoke();
                _invoke?.Invoke(selected);
                InvalidateState();
            }
            if (was != _state.Open)
                InvalidateState();
            bool grouped = GroupAnchor.HasValue;
            bool lifted = !grouped && _popup.OwnsTrigger;
            if (!lifted && !grouped)
                Draw(c, glass, Style, _press.Pressure, c.IsEnabled ? 1 : .4f, _press.Light, restHeight: a.Height);
            // The opening panel has already painted the joined lens. Paint its
            // label once, on top of that lens, never into the lens's backdrop.
            if (_popup.LabelOpacity > .001f)
            {
                using var overlay = lifted ? ui.BeginOverlayPaint() : default;
                if (lifted)
                    glass = a = _popup.Trigger;
                if (!grouped)
                    ink = Opacity(ink, _popup.LabelOpacity);
                var icon = _trigger.Icon;
                if (_selection != null)
                {
                    using var type = Font(c, 15);
                    var room = new UiRect(glass.X + 20, glass.Y, glass.Width - 52, glass.Height);
                    Label(c, caption, room, ink, GlassAlignment.Start);
                    Chevron(c, new(glass.X + glass.Width - 32, Mid(glass).Y - 8, 16, 16), Opacity(ink, .6f));
                }
                else
                {
                    bool left = _trigger.IconPosition == GlassIconPosition.Start;
                    float shift = icon.IsEmpty || _trigger.IconOnly ? 0 : 12;
                    if (!icon.IsEmpty)
                        icon.Paint(c, Move(Center(glass, 18, 18),
                        _trigger.IconOnly ? 0 : (left ? -1 : 1) * (glass.Width * .5f - 22), 0), ink, hit);
                    if (!_trigger.IconOnly)
                        _swap.Paint(c, motion, caption, Move(glass, left ? shift : -shift, 0), ink,
                        restart: _popup.TakeLabelReturn(), blur: _menu ? 3 * (1 - _popup.LabelOpacity) : 0);
                }
                Focus(c, a, hit.FocusVisible && !_state.Open && _popup.LabelOpacity > .9f);
            }
        }
        finally { if (_trigger.Disabled) ui.EndDisabled(); }
    }

    void IUiMenuSurfaceEffect.Paint(UiControlContext c, UiRect anchor, UiRect bounds, UiMenuInputState state)
    {
        if (state.Parent?.ChildValue is { } key)
        {
            if (!_submenus.TryGetValue(key, out var popup))
            {
                popup = new(_commands[key].Placement ?? ChildPlacement, GlassExpansion.Menu, _panel);
                _submenus.Add(key, popup);
            }
            _current = popup;
        }
        else
            _current = _popup;
        _row = 0;
        if (c.IsPresentationPass)
        {
            if (_painted.TryGetValue(_current, out var previous))
                previous.Clear();
            else
                _painted.Add(_current, []);
        }
        _current.Paint(c, state.Parent is null ? GroupAnchor ?? anchor : anchor, bounds, true);
    }

    bool IUiMenuSurfaceEffect.KeepOpen(string value) =>
        _commands.TryGetValue(value, out var command) && !command.CloseOnSelect;

    UiRect IUiMenuSurfaceEffect.ArrangeChild(string value, UiRect a, UiVector2 size, UiRect window, UiRect proposed)
    {
        var side = _commands[value].Placement ?? ChildPlacement;
        // The submenu overlaps the row's padding vertically. Its own rows then line up.
        if (side.Side is GlassSide.Left or GlassSide.Right && side.Align == GlassAlignment.Start)
            a = Move(a, 0, -6);
        return side.Arrange(a, size, window, 14);
    }

    // Once dismissed, keep only the last visual rows for their short fade. The
    // input and accessibility tree have already returned to the trigger.
    private void Close(UiControlContext c, GlassPopup popup)
    {
        if (!popup.Close(c) || !c.IsPresentationPass || !_painted.TryGetValue(popup, out var rows))
            return;
        using var overlay = c.Immediate.BeginOverlayPaint();
        FlushRows(c, popup, rows);
    }

    internal void PaintRow(UiControlContext c, UiMenuItemContent item, UiRect area, UiButtonInteraction hit)
    {
        float entrance = _current.RowEntrance(c, _row++);
        if (c.IsPresentationPass && _painted.TryGetValue(_current, out var rows))
            rows.Add(new(item, area, hit, c.IsEnabled, entrance));
    }

    void IUiMenuSurfaceEffect.PaintRows(UiControlContext c, UiRect viewport)
    {
        _current.Viewport = viewport;
        if (_painted.TryGetValue(_current, out var rows))
            FlushRows(c, _current, rows);
    }

    private void FlushRows(UiControlContext c, GlassPopup popup, List<PaintedRow> rows)
    {
        if (popup.Opacity <= .001f || popup.Viewport.Width <= 0 || popup.Viewport.Height <= 0)
            return;
        using var outline = c.RoundedClip(popup.Surface, popup.SurfaceRadius);
        var transform = popup.ContentTransform(6);
        if (transform.IsIdentity)
        {
            PaintList(c, popup, rows);
            return;
        }
        var list = c.Immediate.DeferLayoutPaint();
        try
        {
            using (list.Capture())
                PaintList(c, popup, rows);
            list.Append(transform);
        }
        finally { list.Dispose(); }
    }

    private void PaintList(UiControlContext c, GlassPopup popup, List<PaintedRow> rows)
    {
        using var clip = c.Clip(popup.Viewport);
        foreach (var row in rows)
        {
            float alpha = popup.Opacity * row.Entrance;
            if (alpha <= .001f)
                continue;
            var r = Move(row.Area, 0, (1 - row.Entrance) * 6);
            PaintContent(c, popup, row.Item, r, row.Hit, row.Enabled, alpha);
        }
    }

    private void PaintContent(UiControlContext c, GlassPopup popup, UiMenuItemContent item, UiRect r, UiButtonInteraction hit, bool enabled, float opacity)
    {
        var ink = Ink(c, popup.PanelStyle);
        bool heading = false, radio = false;
        if (item.Value != null && _commands.TryGetValue(item.Value, out var command))
        {
            if (command.Kind == GlassMenuKind.Separator)
            {
                c.Frame(new(r.X + 14, r.Y + 4, Math.Max(0, r.Width - 28), 1), Opacity(ink, .15f * opacity), default, 0, 0);
                return;
            }
            if (command.Destructive)
                ink = new(255, 45, 52);
            heading = command.Kind == GlassMenuKind.Label;
            radio = command.Kind == GlassMenuKind.Radio;
        }
        if (enabled && (hit.Hovered || hit.FocusVisible || hit.Held))
            c.Frame(r, Opacity(ink, (hit.Held ? .15f : .09f) * opacity), default, 16, 0);
        var text = Opacity(ink, opacity * (enabled ? 1 : heading ? .56f : .4f));
        float x = r.X + 14;
        if (item.HasIcons)
        {
            if (!item.Icon.IsEmpty)
                item.Icon.Paint(c, new(x, Mid(r).Y - 8, 16, 16), text, hit);
            x += 26;
        }
        float right = r.X + r.Width - 14;
        if (item.HasSubmenu || item.Checked == true)
        {
            var icon = new UiRect(right - 16, Mid(r).Y - 8, 16, 16);
            if (item.HasSubmenu)
                Chevron(c, icon, Opacity(text, .65f), horizontal: true);
            else if (radio)
                c.Frame(Center(icon, 8, 8), text, default, 4, 0);
            else
                JoinedStroke(c, new(icon.X + icon.Width * 5 / 24, icon.Y + icon.Height * 12.5f / 24),
                    new(icon.X + icon.Width * 9.5f / 24, icon.Y + icon.Height * 17 / 24),
                    new(icon.X + icon.Width * 19 / 24, icon.Y + icon.Height * 7.5f / 24), text, icon.Width * .1f);
            right -= 22;
        }
        if (item.SecondaryContent is { } shortcut)
        {
            using var small = Font(c, 13);
            var w = c.MeasureText(shortcut).X;
            Label(c, shortcut, new(right - w, r.Y, w, r.Height), Opacity(text, .5f), blur: popup.Softness);
            right -= w + 24;
        }
        bool detail = item.SubText is { Length: > 0 };
        using (Font(c, heading ? 12 : 15, item.Checked == true))
            Label(c, item.Label, new(x, r.Y - (detail ? 9 : 0), right - x, r.Height), text, GlassAlignment.Start, popup.Softness);
        if (detail)
        {
            using var small = Font(c, 12);
            Label(c, item.SubText!, new(x, r.Y + 10, right - x, r.Height), Opacity(text, .6f), GlassAlignment.Start, popup.Softness);
        }
    }

    private protected override void ReleaseOwnedResources()
    {
        for (var menu = _state; menu != null; menu = menu.Child)
        {
            menu.Open = false;
            menu.PopupMotion?.Dispose();
            menu.ScrollOwner.Release();
            menu.ReleasePaint();
        }
        base.ReleaseOwnedResources();
    }
}

internal readonly struct GlassMenuRows : IUiMenuPresentation
{
    public static UiVector2 MeasureTrigger(UiControlContext c, string label) => c.MeasureText(label);
    public static void PaintTrigger(UiControlContext c, string label, UiRect r, UiButtonInteraction hit) =>
        GlassWidget.Label(c, label, r, c.Theme.Text);
    public static float MeasureItem(UiControlContext c, string label) => c.MeasureText(label).X + 28;
    public static float MeasureItem(UiControlContext c, UiMenuItemContent item) =>
        Math.Max(MeasureItem(c, item.Label), item.SubText != null ? MeasureItem(c, item.SubText) : 0) +
        (item.HasIcons ? 26 : 0) + (item.HasSubmenu || item.HasCheckmarks ? 22 : 0) +
        (item.SecondaryContent == null ? 0 : c.MeasureText(item.SecondaryContent).X + 12);
    public static float MeasureItemHeight(UiControlContext c, UiMenuItemContent item, float width, UiMenuOptions options)
        => item.SubText is { Length: > 0 } ? 56 : 40;
    public static void PaintSurface(UiControlContext c, UiRect r) => Draw(c, r, GlassAppearance.Default, radius: 24);
    public static void PaintItem(UiControlContext c, string label, UiRect r, UiButtonInteraction hit, UiMenuOptions options)
        => PaintItem(c, new UiMenuItemContent(label, null, false), r, hit, options);
    public static void PaintItem(UiControlContext c, UiMenuItemContent item, UiRect r, UiButtonInteraction hit, UiMenuOptions options)
        => ((GlassMenuControl)options.SurfaceEffect!).PaintRow(c, item, r, hit);
}
