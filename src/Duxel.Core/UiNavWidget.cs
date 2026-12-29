namespace Duxel.Core;

public readonly record struct UiNavBadge(string Text, UiFluentBadgeOptions Options = default);
public readonly record struct UiNavItem(string Value, string Label, bool Enabled = true, UiMenuIcon Icon = default,
    UiNavBadge? Badge = null, UiNavSecondaryAction? SecondaryAction = null);
public readonly record struct UiNavGroup(string Value, string Label, ReadOnlyMemory<UiNavItem> Items,
    UiMenuIcon Icon = default, string Description = "", bool Collapsible = true, bool Enabled = true, bool IsSectionHeader = false)
{
    /// <summary>A visual section label, without a destination, disclosure or keyboard stop.</summary>
    public static UiNavGroup SectionHeader(string value, string label) =>
        new(value, label, ReadOnlyMemory<UiNavItem>.Empty, Collapsible : false, IsSectionHeader : true);
}
public readonly record struct UiNavOptions(float Width = 260, bool RightToLeft = false)
{
    public UiNavOptions() : this(260, false) { }
}
public readonly record struct UiNavRowContent(string Label, UiMenuIcon Icon, UiNavBadge? Badge, bool Category, string Description = "", bool Disclosure = true, bool HasSecondaryAction = false, bool SectionHeader = false);
public readonly record struct UiNavRowLayout(UiVector2 Size, UiControlTextBlock Text, UiVector2 BadgeSize, UiControlTextBlock Description)
{
    internal float IconCenterY(bool category, float textTop, float rowCenter) =>
        category && Text.LineCount > 0 ? textTop + Text.GetLine(0).Size.Y / 2 : rowCenter;
}

/// <summary>Input for a category disclosure or a destination row.</summary>
public readonly ref struct UiNavInput
{
    private readonly UiImmediateContext _ui;
    private readonly string _name;
    private readonly UiRect _keyboardBounds;
    public string Id { get; }
    public UiRect Bounds { get; }
    public bool IsCategory { get; }

    internal UiNavInput(UiImmediateContext ui, string name, string id, UiRect bounds, UiRect keyboardBounds, bool isCategory)
    {
        _ui = ui;
        _name = name;
        Id = id;
        Bounds = bounds;
        _keyboardBounds = keyboardBounds;
        IsCategory = isCategory;
    }

    /// <summary>Uses shared pointer capture, focus and category or link keyboard rules.</summary>
    public UiButtonInteraction Process(UiButtonActivation activation) =>
        _ui.ProcessNavRowInput(_name, Id, Bounds, _keyboardBounds, IsCategory, activation);
}

public interface IUiNavBehavior
{
    static abstract UiButtonInteraction Process(UiNavInput input);
}

public readonly struct UiFluentNavBehavior : IUiNavBehavior
{
    public static UiButtonInteraction Process(UiNavInput input) => input.Process(UiButtonActivation.Release);
}

public interface IUiNavPresentation
{
    static virtual bool CanRetainMeasurement => false;
    // Only opt in if a plain, unbreakable label has an exact height without shaping.
    internal static virtual float? SingleWordItemHeight(UiControlContext context, float width) => null;
    // A presentation may nest the whole destination surface, including its
    // focus, pointer and accessibility bounds, under its parent.
    internal static virtual float ChildInset(UiControlContext context, in UiNavGroup parent, float width) => 0;
    static virtual UiRect SecondaryActionBounds(UiRect row, UiNavOptions options) =>
        throw new NotSupportedException("This navigation presentation must arrange secondary actions.");
    static virtual void PaintSecondaryAction(UiControlContext context, UiNavSecondaryAction action, UiRect bounds,
        UiButtonInteraction interaction, UiNavOptions options) =>
        throw new NotSupportedException("This navigation presentation must paint secondary actions.");
    static abstract UiNavRowLayout Measure(UiControlContext context, UiNavRowContent content, float width);
    static abstract void Paint(UiControlContext context, UiNavRowContent content, UiNavRowLayout layout,
        UiRect bounds, bool current, bool expanded, UiButtonInteraction interaction, UiNavOptions options);
}
internal record struct UiNavRow(int Group, int Item, UiNavRowContent Content, UiNavRowLayout? Layout, UiRect Bounds);
internal readonly record struct UiNavLayout(UiVector2 Size, UiNavRow[] Rows);

/// <summary>One-level navigation. Owns copied menu data and expansion state, and borrows page bodies and icon painters.</summary>
public class UiNav<TPresentation> : UiControlWidget where TPresentation : IUiNavPresentation
{
    private UiNavGroup[] _groups;
    private readonly Dictionary<string, (int Group, int Item)> _entries = new(StringComparer.Ordinal);
    private UiBinding<string?>? _value;
    private bool[] _expanded;
    private bool[]? _visible;
    private UiNavOptions _options;
    private readonly UiRetainedLayout<UiNavLayout> _layout = new();
    private UiImmediateContext? _headerContext, _pageContext;
    private int _headerFrame, _pageFrame;
    private readonly string _pageIdentity = NewPassiveAccessibilityIdentity();
    private bool _pageRendered;
    internal string? DestinationToReveal;
    internal readonly Dictionary<string, UiButtonInteraction> Interactions = new(StringComparer.Ordinal);
    internal readonly UiNavSecondaryState Secondary = new();
    internal string? RootId;
    internal string[][] ItemIds;
    internal string[] GroupIds;
    internal string[] GroupItemsIds;
    internal string[][] ItemNames;
    internal string[] GroupNames;
    public string Label { get; }
    public bool IsContextMenuOpen => Secondary.Owner.Menu.Open;
    public UiBinding<string?> Value => _value ?? throw new ObjectDisposedException(nameof(UiNav<TPresentation>));
    public ReadOnlySpan<UiNavGroup> Groups => _groups;
    public UiNavOptions Options
    {
        get => _options;
        set
        {
            ThrowIfDisposed();
            ValidateOptions(value);
            if (_options == value) return;
            _options = value;
            RequestRebuild();
        }
    }
    public UiNav(string label, UiBinding<string?> value, ReadOnlyMemory<UiNavGroup> groups,
        UiNavOptions? options = null, UiWidgetIdentity identity = UiWidgetIdentity.Instance) : base(identity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(value);
        Label = label;
        _value = value;
        _options = options ?? new();
        ValidateOptions(_options);
        _groups = groups.ToArray();
        _expanded = new bool[_groups.Length];
        Array.Fill(_expanded, true);
        for (var g = 0; g < _groups.Length; g++)
        {
            var group = _groups[g];
            ValidateEntry(group.Value, group.Label, g, -1);
            ArgumentNullException.ThrowIfNull(group.Description);
            if (group.IsSectionHeader && (group.Collapsible || !group.Items.IsEmpty || !group.Icon.IsEmpty || group.Description.Length != 0))
                throw new ArgumentException("A navigation section header cannot contain destinations, an icon, a description or a disclosure.", nameof(groups));
            var items = group.Items.ToArray();
            for (var i = 0; i < items.Length; i++)
            {
                ref readonly var item = ref items[i];
                ValidateEntry(item.Value, item.Label, g, i);
                item.SecondaryAction?.Validate();
                if (item.Badge is { } badge)
                {
                    ArgumentException.ThrowIfNullOrWhiteSpace(badge.Text);
                    badge.Options.Validate();
                }
            }
            _groups[g] = group with { Items = items };
        }
        ValidateSelection();
        GroupNames = _groups.Select((_, g) => "##nav-group-" + g).ToArray();
        ItemNames = _groups.Select((group, g) => group.Items.ToArray().Select((_, i) => "##nav-item-" + g + "-" + i).ToArray()).ToArray();
        GroupIds = new string[_groups.Length];
        GroupItemsIds = new string[_groups.Length];
        ItemIds = _groups.Select(group => new string[group.Items.Length]).ToArray();
        Secondary.Initialize(_groups);
    }
    private static void ValidateOptions(UiNavOptions options)
    {
        if (!float.IsFinite(options.Width) || options.Width <= 0)
            throw new ArgumentOutOfRangeException(nameof(options));
    }
    private void ValidateEntry(string value, string label, int group, int item)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        if (!_entries.TryAdd(value, (group, item))) throw new ArgumentException("Navigation keys must be globally unique.");
    }
    private void ValidateSelection()
    {
        var selected = Value.Value;
        if (selected is not null && (!_entries.TryGetValue(selected, out var row) || row.Item < 0))
            throw new ArgumentException("Navigation selection is not a declared destination : " + selected);
    }
    private (int Group, int Item) Destination(string value)
    {
        if (value is not null && _entries.TryGetValue(value, out var row) && row.Item >= 0)
            return row;
        throw new ArgumentException("Navigation destination is not declared : " + value, nameof(value));
    }
    public bool IsExpanded(string group)
    {
        ThrowIfDisposed();
        return IsGroupExpanded(FindGroup(group));
    }
    internal bool IsGroupExpanded(int index) => _expanded[index];
    internal bool IsGroupVisible(int index) => _visible is null || _visible[index];

    /// <summary>Filters the groups, including headers, without rebuilding destinations or
    /// losing disclosure state. Pass null to restore all groups. The predicate is evaluated once.</summary>
    public void SetGroupFilter(Predicate<UiNavGroup>? visible)
    {
        ThrowIfDisposed();
        var mask = visible is null ? null : Array.ConvertAll(_groups, g => visible(g));
        if (mask is not null && Array.TrueForAll(mask, static show => show)) mask = null;
        if (_visible.AsSpan().SequenceEqual(mask)) return;
        _visible = mask;
        if (DestinationToReveal is { } value && !IsGroupVisible(Destination(value).Group))
            DestinationToReveal = null;
        _layout.Clear();
        RequestRebuild();
    }
    private int FindGroup(string key)
    {
        if (key is not null && _entries.TryGetValue(key, out var row) && row.Item < 0)
            return row.Group;
        throw new ArgumentException("Navigation category is not declared : " + key, nameof(key));
    }
    public void SetExpanded(string group, bool expanded)
    {
        ThrowIfDisposed();
        var index = FindGroup(group);
        if (!_groups[index].Collapsible && !expanded)
            throw new InvalidOperationException("This navigation category cannot collapse.");
        if (_expanded[index] != expanded)
        {
            _expanded[index] = expanded;
            _layout.Clear();
            RequestRebuild();
        }
    }
    /// <summary>Expands a destination's category and reveals its row in the enclosing scroll view on the next render.</summary>
    public void RevealDestination(string value)
    {
        ThrowIfDisposed();
        SetExpanded(_groups[Destination(value).Group].Value, true);
        DestinationToReveal = value;
        RequestFrame();
    }
    internal UiNavOptions EffectiveOptions(bool rightToLeft) =>
        _options with { RightToLeft = _options.RightToLeft || rightToLeft };

    internal UiNavLayout Prepare(UiControlContext context, bool render = false)
    {
        var retain = TPresentation.CanRetainMeasurement && context.CanRetainLayoutMeasurement;
        if (_layout.TryGet(context, render, out var found, retain)) return found;
        var attempt = _layout.Begin(context);
        var width = context.LayoutConstraints.Constrain(new(_options.Width, 0)).X;
        var count = 0;
        var last = -1;
        for (var i = 0; i < _groups.Length; i++)
        {
            if (!IsGroupVisible(i)) continue;
            count += 1 + (IsGroupExpanded(i) ? _groups[i].Items.Length : 0);
            last = i;
        }
        var rows = new UiNavRow[count];
        var next = 0;
        var singleLine = retain && count > 0 ? TPresentation.SingleWordItemHeight(context, width) : null;
        bool rtl = EffectiveOptions(context.RightToLeft).RightToLeft;
        var y = 0f;
        for (var g = 0; g < _groups.Length; g++)
        {
            if (!IsGroupVisible(g)) continue;
            var group = _groups[g];
            float indent = TPresentation.ChildInset(context, group, width);
            Add(-1, new(group.Label, group.Icon, null, true, group.Description, group.Collapsible, SectionHeader : group.IsSectionHeader));
            if (IsGroupExpanded(g))
                for (var i = 0; i < group.Items.Length; i++)
                {
                    var item = group.Items.Span[i];
                    Add(i, new(item.Label, item.Icon, item.Badge, false, HasSecondaryAction : item.SecondaryAction is not null));
                }
            if (!group.IsSectionHeader) y += 8;
            void Add(int item, UiNavRowContent content)
            {
                float inset = item >= 0 ? indent : 0;
                float rowWidth = width - inset;
                if (inset == 0 && singleLine is { } height && item >= 0 && content.Icon.IsEmpty && content.Badge is null
                    && !content.HasSecondaryAction && content.Label.AsSpan().IndexOfAny(" \t\r\n") < 0)
                {
                    rows[next++] = new(g, item, content, null, new(0, y, width, height));
                    y += height;
                    return;
                }
                var measured = TPresentation.Measure(context, content, rowWidth);
                if (!float.IsFinite(measured.Size.X) || !float.IsFinite(measured.Size.Y) || measured.Size.X < 0 || measured.Size.Y <= 0)
                    throw new InvalidOperationException("Navigation presentation returned invalid extents.");
                rows[next++] = new(g, item, content, measured, new(rtl ? 0 : inset, y, rowWidth, measured.Size.Y));
                y += measured.Size.Y;
            }
        }
        var trailingGap = last >= 0 && !_groups[last].IsSectionHeader ? 8 : 0;
        var size = new UiVector2(width, MathF.Max(0, y - trailingGap));
        var result = new UiNavLayout(size, rows);
        _layout.Commit(context, attempt, result, size, retain);
        return result;
    }
    protected override bool CanRetainMeasurement => TPresentation.CanRetainMeasurement;
    internal override void InvalidateRetainedMeasurement() => _layout.Invalidate();
    protected override UiVector2 MeasureContent(UiControlContext context) => Prepare(context).Size;
    protected virtual void OnChanged(string value) => Value.Value = value;
    internal void CommitDestination(string value) => OnChanged(value);
    internal virtual UiButtonInteraction ProcessRowInput(UiNavInput input) => UiFluentNavBehavior.Process(input);

    protected override void RenderControl(UiImmediateContext ui)
    {
        ValidateSelection();
        var secondaryAction = ui.RenderNav(this, PrimaryInputId(Label));
        _headerContext = ui;
        _headerFrame = ui.GetFrameCount();
        secondaryAction?.Invoke();
    }
    public bool RenderPage(UiImmediateContext ui, string value, Action<UiImmediateContext> render, bool focusable = true, bool navigationVisible = true)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(render);
        if (navigationVisible && (_headerContext != ui || _headerFrame != ui.GetFrameCount()))
            throw new InvalidOperationException("Render navigation in this context and frame before its page.");
        var (g, i) = Destination(value);
        if (Value.Value != value) return false;
        if (_pageContext != ui || _pageFrame != ui.GetFrameCount())
        {
            _pageContext = ui;
            _pageFrame = ui.GetFrameCount();
            _pageRendered = false;
        }
        if (_pageRendered) throw new InvalidOperationException("Navigation may render its current page only once per frame.");
        _pageRendered = true;
        var label = _groups[g].Items.Span[i].Label;
        ui.RenderNavigationPage(ui.GetID(_pageIdentity), navigationVisible && IsGroupVisible(g) ? IsGroupExpanded(g) ? ItemIds[g][i] : GroupIds[g] : null,
            label, render, focusable);
        return true;
    }
    private protected override void ReleaseOwnedResources()
    {
        _layout.Clear();
        Secondary.Dispose();
        Interactions.Clear();
        _entries.Clear();
        _expanded = [];
        _visible = null;
        _groups = [];
        _value = null;
        _headerContext = _pageContext = null;
        RootId = null;
        GroupNames = GroupIds = GroupItemsIds = [];
        ItemNames = ItemIds = [];
        base.ReleaseOwnedResources();
    }
}

public class UiNav<TBehavior, TPresentation>(string label, UiBinding<string?> value, ReadOnlyMemory<UiNavGroup> groups,
    UiNavOptions? options = null, UiWidgetIdentity identity = UiWidgetIdentity.Instance)
    : UiNav<TPresentation>(label, value, groups, options, identity)
    where TBehavior : IUiNavBehavior
    where TPresentation : IUiNavPresentation
{
    internal override UiButtonInteraction ProcessRowInput(UiNavInput input) => TBehavior.Process(input);
}
