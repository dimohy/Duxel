namespace Duxel.Core;

/// <summary>Visual slots in a menu item. The row retains its accessible label and activation.</summary>
[UiDslOptions]
public sealed record UiMenuItemSlots(UiWidget? Label = null, UiWidget? Supporting = null,
    UiWidget? Leading = null, UiWidget? SelectedLeading = null, UiWidget? Trailing = null)
{
    [UiDslOptions] public float? LeadingSpacing { get; init; }
    [UiDslOptions] public float? TrailingSpacing { get; init; }

    internal void ValidateSpacing(string parameterName)
    {
        if (!ValidSpacing(LeadingSpacing) || !ValidSpacing(TrailingSpacing))
            throw new ArgumentOutOfRangeException(parameterName, "Menu slot spacing must be finite and nonnegative.");

        static bool ValidSpacing(float? spacing) => spacing is null || float.IsFinite(spacing.Value) && spacing.Value >= 0;
    }
}

public readonly record struct UiMenuOption(string Value, string Label, bool Enabled = true)
{
    /// <summary>A borrowed two-way state binding. Menu bar entries dismiss the menu when toggled.</summary>
    public UiBinding<bool>? Checked
    {
        get; private init;
    }
    public UiMenuRadioGroup? RadioGroup
    {
        get; private init;
    }
    public UiMenuIcon Icon
    {
        get; init;
    }
    /// <summary>Widgets owned by a menu when this item is installed.</summary>
    public UiMenuItemSlots? Slots { get; init; }
    internal UiWidget? Content { get; private init; }
    internal bool? InteractiveContentEnabled { get; private init; }
    /// <summary>Single-line trailing information; this does not register a keyboard shortcut.</summary>
    public string? SecondaryContent
    {
        get; init;
    }
    /// <summary>Description below the label. Its text is included in the accessible name.</summary>
    public string? SubText { get; init; }
    internal UiMenuOption[]? SubmenuItems { get; private init; }
    public ReadOnlySpan<UiMenuOption> Children => SubmenuItems;
    public bool IsSeparator { get; private init; }
    public UiMenuVisualGroup? VisualGroup { get; init; }
    internal IUiMenuItemStyle? ItemStyle { get; init; }

    /// <summary>Adds a non-interactive divider between groups of commands.</summary>
    public static UiMenuOption Separator(string value) => new(value, string.Empty, Enabled: false) { IsSeparator = true };

    /// <summary>Adds visual content between commands. The content does not take menu focus or activate.</summary>
    public static UiMenuOption Decorative(string value, string label, UiWidget content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return new(value, label, Enabled: false) { Content = content };
    }

    /// <summary>Adds owned content whose controls handle their own input while the menu stays open.</summary>
    public static UiMenuOption Embedded(string value, string label, UiWidget content, bool enabled = true)
        => Decorative(value, label, content) with { InteractiveContentEnabled = enabled };

    /// <summary>Creates a menu item that opens another menu.</summary>
    public static UiMenuOption Submenu(string value, string label, ReadOnlySpan<UiMenuOption> items, bool enabled = true)
    {
        if (items.IsEmpty)
            throw new ArgumentException("A submenu requires at least one item.", nameof(items));
        return new(value, label, enabled) { SubmenuItems = UiMenuItems.Validate(items) };
    }

    public static UiMenuOption Checkbox(string value, string label, UiBinding<bool> state, bool enabled = true)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new(value, label, enabled)
        {
            Checked = state
        };
    }

    public static UiMenuOption Radio(string value, string label, UiMenuRadioGroup group, bool enabled = true)
    {
        ArgumentNullException.ThrowIfNull(group);
        return new(value, label, enabled)
        {
            RadioGroup = group
        };
    }
}

/// <summary>Identifies a contiguous block that shares one painted menu surface.</summary>
public sealed class UiMenuVisualGroup
{
    public string Name { get; }
    internal UiEdgeInsets Padding { get; }
    internal float Gap { get; } = 4;
    internal Func<Action?, UiMenuGroupPaint>? CreatePaint { get; }

    public UiMenuVisualGroup(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (UiAccessibilityTree.ContainsControl(name, false))
            throw new ArgumentException("A visual group name must be single-line.", nameof(name));
        Name = name;
    }

    internal UiMenuVisualGroup(string name, UiEdgeInsets padding, float gap, Func<Action?, UiMenuGroupPaint> createPaint)
        : this(name)
    {
        Padding = padding;
        Gap = gap;
        CreatePaint = createPaint;
    }

    internal (float Left, float Width) ContentWidth(float available)
    {
        var total = (double)Padding.Left + Padding.Right;
        var left = total <= available ? Padding.Left : (float)(Padding.Left * (available / total));
        return (left, (float)Math.Max(0, available - total));
    }
}

/// <summary>Per-open-menu painting state for a group whose surface owns its item clip.</summary>
internal abstract class UiMenuGroupPaint : IDisposable
{
    internal virtual bool ContainsPointer(UiRect bounds, UiVector2 pointer, bool rightToLeft) => true;
    internal abstract UiRoundedSurfaceStyle Paint(UiControlContext context, UiRect bounds, bool hovered, bool rightToLeft);
    public abstract void Dispose();
}

internal interface IUiMenuItemStyle
{
    UiMenuItemPaint CreatePaint(Action? requestFrame);
}

internal abstract class UiMenuItemPaint : IDisposable
{
    internal abstract void PaintFocus(UiControlContext context);
    public abstract void Dispose();
}

/// <summary>A named exclusive menu group. Its binding remains owned by the caller.</summary>
public sealed class UiMenuRadioGroup
{
    public string Name
    {
        get;
    }
    public UiBinding<string?> Selection
    {
        get;
    }
    public UiMenuRadioGroup(string name, UiBinding<string?> selection)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(selection);
        Name = name;
        Selection = selection;
    }
}

/// <summary>One frame's resolved content, including the menu-wide checkmark column.</summary>
public readonly record struct UiMenuItemContent(string Label, bool? Checked, bool HasCheckmarks)
{
    internal string? Value { get; init; }
    public UiMenuItemSlots? Slots { get; init; }
    public string? SubText { get; init; }
    public bool HasSubmenu { get; init; }
    internal bool MultipleSelection
    {
        get; init;
    }
    public UiMenuIcon Icon
    {
        get; init;
    }
    public bool HasIcons
    {
        get; init;
    }
    public string? SecondaryContent
    {
        get; init;
    }
    public UiRect? VisualGroupBounds { get; init; }
    public bool VisualGroupHovered { get; init; }
    internal UiColor? VisualGroupForeground { get; init; }
    internal IUiMenuItemStyle? ItemStyle { get; init; }
    internal UiMenuItemPaint? ItemPaint { get; init; }
}

public readonly record struct UiMenuOptions(float MinimumWidth = 160, float ItemHeight = 32, float Padding = 4,
    bool RightToLeft = false, float ItemSpacing = 0, float? MaximumWidth = null)
{
    /// <summary>Placement of the root menu relative to its trigger. Submenus keep their lateral placement.</summary>
    public UiPopupPositioning? Positioning { get; init; }
    /// <summary>Optional surface height limit. Overflow uses the shared vertical scrollbar.</summary>
    public float? MaximumHeight
    {
        get; init;
    }
    /// <summary>Optional inactivity timeout while the pointer crosses from an open menu item to its submenu.</summary>
    public double? SubmenuPointerProtectionSeconds { get; init; }
    /// <summary>Skips the popup transition for this menu.</summary>
    public bool ReducedMotion { get; init; }
    /// <summary>Leaves the menu open when Escape is pressed.</summary>
    public bool KeepOpenOnEscape { get; init; }
    /// <summary>Requests dismissal on the desktop Back command while the menu has keyboard input.</summary>
    public bool DismissOnBack { get; init; }
    /// <summary>Leaves the menu open when a pointer presses outside it.</summary>
    public bool KeepOpenOnOutsidePress { get; init; }
    internal bool PointerOnly { get; init; }
    internal bool TouchModalWithScreenReader { get; init; }
    internal bool EditableAnchor { get; init; }
    internal bool DismissOnCheckboxSelection { get; init; }
    internal bool AllowMenusWithOnlyDisabledItems { get; init; }
    internal bool RememberScrollOffset { get; init; }
    internal bool TouchScroll { get; init; }
    internal bool RespectWindowInsets { get; init; }
    internal bool VerticalPaddingOnly { get; init; }
    internal bool UseWindowWorkArea { get; init; }
    internal bool AllowPopupOutsideWorkArea { get; init; }
    internal bool MatchAnchorWidth { get; init; }
    internal bool SnapLayoutToDevicePixels { get; init; }
    internal Action? OnDismissRequest { get; init; }
    internal float? TextScaledMaximumWidth { get; init; }
    internal UiBinding<float>? ScrollOffsetBinding { get; init; }
    internal UiMenuScrollOptions? Scroll { get; init; }
    internal Func<UiRect, UiRect, float, float>? MeasurePopupHeightLimit { get; init; }
    internal Func<UiRect, UiVector2, UiRect, bool, UiRect>? ArrangePopup { get; init; }
    internal Func<UiTheme, bool, IUiMenuPopupMotion>? CreatePopupMotion { get; init; }
    internal IUiMenuSurface? Surface { get; init; }
    internal IUiMenuSurfaceEffect? SurfaceEffect { get; init; }
    // One active row shared by pointer and keyboard. Pointer-opened menus can
    // focus the popup itself, while a listbox always starts on an option.
    internal bool RovingHighlight { get; init; }
    public UiMenuOptions() : this(160, 32, 4, false) { }

    internal static float RoundLayoutLength(float length, float scale)
        => MathF.Round(length * scale, MidpointRounding.AwayFromZero) / scale;

    internal UiMenuOptions WithWidthLimit(float? maximumWidth)
    {
        if (maximumWidth is not { } limit)
            return this;
        if (!float.IsFinite(limit) || limit <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumWidth));
        var cap = MathF.Min(limit, MaximumWidth ?? limit);
        return this with { MaximumWidth = cap, MinimumWidth = MathF.Min(MinimumWidth, cap) };
    }

    public UiMenuOptions Validate()
    {
        Positioning?.Validate();
        if (Positioning is { } positioning && (positioning.AutoSize != UiPopupAutoSize.None || positioning.MatchTargetWidth))
            throw new ArgumentOutOfRangeException(nameof(Positioning), "Menu width and height are measured from its items.");
        if (!float.IsFinite(MinimumWidth) || MinimumWidth <= 0 || !float.IsFinite(ItemHeight) || ItemHeight <= 0
            || !float.IsFinite(Padding) || Padding < 0 || !float.IsFinite(ItemSpacing) || ItemSpacing < 0
            || MaximumWidth is { } maximum && (!float.IsFinite(maximum) || maximum < MinimumWidth)
            || MaximumHeight is { } height && (!float.IsFinite(height) || height < ItemHeight + 2 * Padding)
            || SubmenuPointerProtectionSeconds is { } timeout && (!double.IsFinite(timeout) || timeout <= 0))
            throw new ArgumentOutOfRangeException(nameof(UiMenuOptions));
        return this;
    }
}

/// <summary>A live surface can blend its trigger and popup while core retains input, focus and scrolling.</summary>
internal interface IUiMenuSurfaceEffect
{
    void Paint(UiControlContext context, UiRect anchor, UiRect popup, UiMenuInputState state);
    // Flush the collected rows after the input viewport clip has been popped.
    // The effect can now clip the moving rows to the visual surface.
    void PaintRows(UiControlContext context, UiRect viewport);
    bool KeepOpen(string value);
    UiRect ArrangeChild(string value, UiRect anchor, UiVector2 size, UiRect available, UiRect proposed);
}

internal interface IUiMenuSurface
{
    bool PaintBehindGroups { get; }
    (UiRoundedSurfaceStyle Style, UiSurfaceTonalState Tone) Resolve(UiControlContext context, UiRect bounds, bool rightToLeft);
}

/// <summary>A statically selected menu surface, independent of dismissal and composite focus.</summary>
public interface IUiMenuPresentation
{
    /// <summary>Paints a focused row overlay after item clips close and all rows have been painted.</summary>
    static virtual void PaintFocus(UiControlContext context, UiRect bounds, UiButtonInteraction interaction, UiMenuOptions options) { }
    static virtual void PaintGroup(UiControlContext context, UiRect bounds, bool hovered) { }
    static virtual bool StyledGroupsSupplySurface => false;
    static virtual bool UseItemStyles => false;
    internal static virtual IUiMenuItemStyle? DefaultItemStyle => null;
    /// <summary>Promises deterministic trigger measurement; popup items and bindings remain live.</summary>
    static virtual bool CanRetainTriggerMeasurement => false;
    static virtual UiMenuOptions DefaultOptions => new();
    static abstract UiVector2 MeasureTrigger(UiControlContext context, string label);
    static abstract void PaintTrigger(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction);
    static abstract float MeasureItem(UiControlContext context, string label);
    /// <summary>Measures a row after the popup and scroll gutter determine its width.</summary>
    static virtual float MeasureItemHeight(UiControlContext context, UiMenuItemContent content, float width, UiMenuOptions options)
        => options.ItemHeight;
    static abstract void PaintSurface(UiControlContext context, UiRect bounds);
    static abstract void PaintItem(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction, UiMenuOptions options);
    static virtual float MeasureItem(UiControlContext context, UiMenuItemContent content) =>
        throw new NotSupportedException("This menu presentation must implement structured item content.");
    static virtual void PaintItem(UiControlContext context, UiMenuItemContent content, UiRect bounds,
        UiButtonInteraction interaction, UiMenuOptions options) =>
        throw new NotSupportedException("This menu presentation must implement structured item content.");
}

/// <summary>Theme-based infrastructure presentation; Fluent menu styling is a separate presentation.</summary>
public readonly struct UiThemeMenuPresentation : IUiMenuPresentation
{
    public static bool CanRetainTriggerMeasurement => true;
    public static UiVector2 MeasureTrigger(UiControlContext context, string label)
    {
        using var typography = UiFluentButtonPresentation.BeginText(context, true);
        return UiFluentButtonPresentation.Measure(context, context.MeasureText(label), default);
    }
    public static void PaintTrigger(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction)
    {
        using var typography = UiFluentButtonPresentation.BeginText(context, true);
        UiFluentButtonPresentation.Paint(context, label, context.MeasureText(label), bounds, interaction);
    }
    public static float MeasureItem(UiControlContext context, string label)
    {
        using var typography = context.BeginTypography<UiRegularTypeface, UiFluentType300>();
        return context.MeasureText(label).X + 24;
    }
    public static void PaintSurface(UiControlContext context, UiRect bounds) =>
        context.Frame(bounds, context.Theme.PopupBg, context.Theme.Border, 4, 1);
    public static void PaintItem(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction, UiMenuOptions options)
        => PaintItem(context, new UiMenuItemContent(label, null, false), bounds, interaction, options);

    public static float MeasureItem(UiControlContext context, UiMenuItemContent content) =>
        UiMenuContentLayout.Measure(context, content, 12);
    public static float MeasureItemHeight(UiControlContext context, UiMenuItemContent content, float width, UiMenuOptions options) =>
        UiMenuContentLayout.MeasureHeight(context, content, width, options, 12, 12, wrapLabel : false);

    public static void PaintItem(UiControlContext context, UiMenuItemContent content, UiRect bounds, UiButtonInteraction interaction, UiMenuOptions options)
    {
        var theme = context.Theme;
        var fill = interaction.Held ? theme.MenuItemBgActive
            : interaction.Hovered || interaction.FocusVisible ? theme.MenuItemBgHovered : default;
        context.Frame(bounds, fill, default, 2, 0);
        var color = context.IsEnabled ? theme.MenuItemText : theme.TextDisabled;
        UiMenuContentLayout.Paint(context, content, bounds, interaction, options, color, color,
            context.IsEnabled ? theme.TextDisabled : color, color, 12, 12);
    }
}

internal sealed class UiMenuInputState : IUiVerticalScrollNode
{
    internal UiMenuInputState? Parent;
    internal UiMenuInputState? Child;
    internal string? ChildValue;
    internal UiVector2 LastPointer;
    internal string? HoverBranch;
    internal double? HoverDeadline;
    internal UiVector2? SubmenuPointerOrigin;
    internal double? SubmenuPointerDeadline;
    internal int PublishedFrame = int.MinValue;
    internal string? PublishedRoot;
    internal bool Open;
    internal bool PointerOnly;
    internal UiMenuViewport PopupViewport;
    internal bool TouchModalWithScreenReader;
    internal UiState.PopupPointerState PointerState;
    internal UiBinding<bool>? OpenBinding;
    internal int DismissalVersion;
    internal bool FocusOnOpen;
    internal int Focused = -1;
    internal bool KeyboardPressed;
    internal bool RevealFocused;
    internal string? PressedValue;
    internal string? TriggerId;
    internal bool TriggerMenuActivationDisabled;
    internal string? FocusOwnerId;
    internal bool EnterFromEditorOnTab;
    internal bool HighlightEditorSelection;
    internal string? EditorAnchorId;
    internal UiVector2? EditorAnchorPress;
    internal bool EditorAnchorClicked;
    internal bool EditorWasComposing;
    internal bool EditorHadImeCommit;
    internal string? KeyboardDismissRequestedFor;
    private bool _editorEnterArmed;
    internal string[] ReturnStops = [];
    internal List<string>? ContentFocusStops;
    internal string? ContentPointerOwner;
    internal UiRect BlockingRect;
    internal float ScrollOffset;
    internal UiMenuScrollAnimation? ScrollAnimation;
    internal UiVerticalContentScroll? ContentScroll;
    internal float TouchScrollRange;
    IUiVerticalScrollNode? IUiVerticalScrollNode.ScrollParent { get; set; }
    IUiNestedScrollConnection? IUiVerticalScrollNode.ScrollConnection => null;
    bool IUiVerticalScrollNode.ScrollEnabled => Open && TouchScrollRange > 0;
    double IUiVerticalScrollNode.ScrollRange => TouchScrollRange;
    double IUiVerticalScrollNode.ScrollOffset { get => ScrollOffset; set => ScrollOffset = (float)value; }
    internal UiVector2 ViewportSize;
    internal readonly UiScrollOwner ScrollOwner = new();
    internal int BlockingTier;
    internal int BlockingFrame = -1;
    internal int SeenFrame = int.MinValue;
    internal UiMenuInputState? EmbeddedParent, EmbeddedChild;
    internal UiOverlayInputState? ContainingOverlay;
    internal UiMenuOption[]? IdentityItems;
    internal string[] ItemIds = [];
    internal string?[]? SubTextNames;
    internal bool?[] Checked = [];
    internal double[] ItemOffsets = [];
    internal float[] ItemHeights = [];
    internal UiMenuRadioGroup[] Groups = [];
    internal string[] GroupIds = [];
    internal int[] GroupIndex = [], GroupStarts = [], GroupEnds = [];
    internal string?[] Selection = [];
    internal string? Root;
    internal UiMenuEntrance? Entrance;
    internal UiMenuPopupMotionState? PopupMotion;
    internal UiPaintGroup? OwnedPopupPaint;
    internal bool UsesOwnedPopup;
    internal bool WasHostWindowActive;

    internal bool ProcessEditorEnter(IReadOnlyList<UiKeyEvent> keys, bool available)
    {
        if (!available)
        {
            _editorEnterArmed = false;
            return false;
        }
        var activate = false;
        foreach (var key in keys)
        {
            if (key.Key != UiKey.Enter)
                continue;
            if (key.IsImeAction)
                _editorEnterArmed = false;
            else if (!key.IsDown)
            {
                activate |= _editorEnterArmed && key.Modifiers == KeyModifiers.None;
                _editorEnterArmed = false;
            }
            else if (!key.IsRepeat)
                _editorEnterArmed = key.Modifiers == KeyModifiers.None;
        }
        return activate;
    }

    internal bool RequestOpen(bool open)
    {
        if (OpenBinding is not { } binding)
            return true;
        if (binding.Value != open)
            binding.Value = open;
        return binding.Value == open;
    }
    private UiBoxShadow? _surfaceShadow;
    private UiMenuGroupPaint?[]? _visualGroupPaint;
    private UiMenuItemPaint?[]? _itemPaint;

    internal UiMenuGroupPaint? VisualGroupPaint(int index, UiMenuVisualGroup group, Action? requestFrame)
    {
        if (group.CreatePaint is not { } create)
            return null;
        return (_visualGroupPaint ??= new UiMenuGroupPaint?[ItemIds.Length])[index] ??= create(requestFrame);
    }

    internal UiMenuItemPaint? ItemPaint(int index, IUiMenuItemStyle? style, Action? requestFrame, bool create = true)
    {
        if (style is null)
            return null;
        if (!create)
            return _itemPaint?[index];
        return (_itemPaint ??= new UiMenuItemPaint?[ItemIds.Length])[index] ??= style.CreatePaint(requestFrame);
    }

    internal void ReleasePaint()
    {
        OwnedPopupPaint?.Dispose();
        OwnedPopupPaint = null;
        _surfaceShadow?.Dispose();
        _surfaceShadow = null;
        if (_visualGroupPaint is not null)
            foreach (var paint in _visualGroupPaint)
                paint?.Dispose();
        if (_itemPaint is not null)
            foreach (var paint in _itemPaint)
                paint?.Dispose();
        _visualGroupPaint = null;
        _itemPaint = null;
    }

    internal void PaintSurface(UiControlContext context, UiRect bounds, UiRoundedSurfaceStyle surface)
    {
        if (surface.Shadow != default && context.Immediate.IsPresentationPass)
        {
            var shadow = _surfaceShadow ??= new(surface.Shadow);
            if (shadow.Options != surface.Shadow)
                shadow.Options = surface.Shadow;
            surface.PaintShadow(context, bounds, shadow);
        }
        surface.Paint(context, bounds);
    }

    internal void Prepare(string root, UiMenuOption[] items)
    {
        if (Root == root && ReferenceEquals(IdentityItems, items))
            return;
        ReleasePaint();
        Root = root;
        RevealFocused = true;
        IdentityItems = items;
        ItemIds = new string[items.Length];
        SubTextNames = null;
        Checked = new bool?[items.Length];
        ItemOffsets = new double[items.Length];
        ItemHeights = new float[items.Length];
        GroupIndex = new int[items.Length];
        Array.Fill(GroupIndex, -1);
        var groups = new List<UiMenuRadioGroup>();
        var starts = new List<int>();
        var ends = new List<int>();
        for (var i = 0; i < items.Length; i++)
        {
            ItemIds[i] = root + "##item-" + Convert.ToHexString(System.Runtime.InteropServices.MemoryMarshal.AsBytes(items[i].Value.AsSpan()));
            if (items[i].SubText is { } subText)
            {
                var name = string.Join(' ', subText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
                (SubTextNames ??= new string?[items.Length])[i] = items[i].Label + " " + name;
            }
            if (items[i].RadioGroup is not { } group)
                continue;
            var index = groups.IndexOf(group);
            if (index < 0)
            {
                index = groups.Count;
                groups.Add(group);
                starts.Add(i);
                ends.Add(i);
            }
            GroupIndex[i] = index;
            ends[index] = i;
        }
        Groups = groups.ToArray();
        GroupStarts = starts.ToArray();
        GroupEnds = ends.ToArray();
        Selection = new string?[Groups.Length];
        GroupIds = Groups.Select(group => root + "##radio-" + Convert.ToHexString(System.Runtime.InteropServices.MemoryMarshal.AsBytes(group.Name.AsSpan()))).ToArray();
    }

    internal void ReconcileItems(UiMenuOption[] previous, UiMenuOption[] next)
    {
        var focused = (uint)Focused < (uint)previous.Length ? previous[Focused].Value : null;
        Focused = Array.FindIndex(next, item => item.Value == focused && item.Enabled);
        PressedValue = null;
        KeyboardPressed = false;
    }
}

internal sealed class UiMenuEntrance
{
    internal const double DurationSeconds = .16;
    internal double? StartedAt;
    internal UiPaintGroup? Paint;

    internal void Reset()
    {
        StartedAt = null;
        Paint?.Dispose();
        Paint = null;
    }
}

/// <summary>Selects pointer activation for the popup trigger and its items.</summary>
public interface IUiMenuBehavior
{
    static abstract UiButtonActivation TriggerActivation { get; }
    static abstract UiButtonActivation OptionActivation { get; }
}

public readonly struct UiDefaultMenuBehavior : IUiMenuBehavior
{
    public static UiButtonActivation TriggerActivation => UiButtonActivation.Release;
    public static UiButtonActivation OptionActivation => UiButtonActivation.Release;
}

/// <summary>Owns menu data and one trigger; publishes a transient composite popup without a second UI tree.</summary>
public class UiMenu<TBehavior, TPresentation> : UiControlWidget
    where TBehavior : IUiMenuBehavior
    where TPresentation : IUiMenuPresentation
{
    private UiMenuOption[] _items;
    private UiMenuContentOwnership? _slotOwnership;
    private readonly UiMenuInputState _input = new();
    private Action<string>? _invoked;
    private UiMenuOptions _options;
    public string Label
    {
        get;
    }
    public bool IsOpen => _input.Open;
    public ReadOnlySpan<UiMenuOption> Items => _items;
    public UiMenuOptions Options
    {
        get => _options;
        set
        {
            ThrowIfDisposed();
            value.Validate();
            if (_options == value)
                return;
            ThrowIfBuilding();
            _options = value;
            _input.RevealFocused = true;
            RequestRebuild();
        }
    }
    public UiMenu(string label, ReadOnlySpan<UiMenuOption> items, Action<string> invoked, UiMenuOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(invoked);
        _options = (options ?? TPresentation.DefaultOptions).Validate();
        _items = UiMenuItems.Validate(items);
        _slotOwnership = UiMenuContentOwnership.Update(this, _items, null, out _);
        Label = label;
        _invoked = invoked;
    }
    public void SetItems(ReadOnlySpan<UiMenuOption> items)
    {
        ThrowIfDisposed();
        var next = UiMenuItems.Validate(items);
        ThrowIfBuilding();
        _slotOwnership = UiMenuContentOwnership.Update(this, next, _slotOwnership, out var retired);
        _input.ReconcileItems(_items, next);
        _items = next;
        RequestRebuild();
        UiMenuContentOwnership.Retire(this, retired);
    }
    protected override bool CanRetainMeasurement => TPresentation.CanRetainTriggerMeasurement;
    protected override UiVector2 MeasureContent(UiControlContext context) => TPresentation.MeasureTrigger(context, Label);
    protected override void RenderControl(UiImmediateContext ui)
    {
        var value = RenderMenuControl(ui, _items, _options, _input);
        if (value is not null)
            _invoked?.Invoke(value);
    }

    private protected virtual string? RenderMenuControl(UiImmediateContext ui, UiMenuOption[] items,
        UiMenuOptions options, UiMenuInputState input) => ui.RenderMenu<TBehavior, TPresentation>(PrimaryInputId(Label), Label, items, options, input);
    private protected override void ReleaseOwnedResources()
    {
        _items = [];
        _slotOwnership = null;
        for (UiMenuInputState? menu = _input; menu is not null; menu = menu.Child)
        {
            menu.Open = false;
            menu.PopupMotion?.Dispose();
            menu.PopupMotion = null;
            menu.ScrollOwner.Release();
            menu.ReleasePaint();
            menu.IdentityItems = null;
        }
        _input.Child = null;
        _input.ItemIds = [];
        _input.SubTextNames = null;
        _input.Checked = [];
        _input.Groups = [];
        _input.GroupIds = [];
        _input.GroupIndex = _input.GroupStarts = _input.GroupEnds = [];
        _input.Selection = [];
        _invoked = null;
        base.ReleaseOwnedResources();
    }
}

internal static class UiMenuItems
{
    internal static UiMenuOption[] Validate(ReadOnlySpan<UiMenuOption> items)
    {
        var values = new HashSet<string>(StringComparer.Ordinal);
        var names = new Dictionary<string, UiMenuRadioGroup>(StringComparer.Ordinal);
        var bindings = new HashSet<UiBinding<string?>>();
        var completedGroups = new HashSet<UiMenuRadioGroup>();
        HashSet<UiMenuVisualGroup>? completedVisualGroups = null;
        UiMenuRadioGroup? previous = null;
        UiMenuVisualGroup? previousVisual = null;
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Value) || !values.Add(item.Value)
                || (item.IsSeparator ? item.Enabled : string.IsNullOrWhiteSpace(item.Label)))
                throw new ArgumentException("Menu entries require unique nonempty values and labels.", nameof(items));
            if (item.SecondaryContent is { } secondary && (string.IsNullOrWhiteSpace(secondary) || UiAccessibilityTree.ContainsControl(secondary, false)))
                throw new ArgumentException("Secondary menu content must be nonempty single-line text.", nameof(items));
            if (item.SubText is { } subText && (string.IsNullOrWhiteSpace(subText) || UiAccessibilityTree.ContainsControl(subText, multiline : true)))
                throw new ArgumentException("Menu subtext must contain visible text and may contain line breaks.", nameof(items));
            if (item.Content is not null && (item.Enabled || item.Slots is not null) || item.IsSeparator && item.Slots is not null)
                throw new ArgumentException("Menu content rows and separators cannot also act as menu commands or have item slots.", nameof(items));
            item.Slots?.ValidateSpacing(nameof(items));
            var group = item.RadioGroup;
            if (previous is not null && !ReferenceEquals(previous, group))
                completedGroups.Add(previous);
            if (group is not null)
            {
                if (completedGroups.Contains(group))
                    throw new ArgumentException("Radio group entries must be contiguous.", nameof(items));
                if (names.TryGetValue(group.Name, out var known))
                {
                    if (!ReferenceEquals(known, group))
                        throw new ArgumentException("Radio group names must identify one group instance.", nameof(items));
                }
                else
                {
                    names.Add(group.Name, group);
                    if (!bindings.Add(group.Selection))
                        throw new ArgumentException("Independent radio groups require independent bindings.", nameof(items));
                }
            }
            previous = group;
            if (previousVisual is not null && !ReferenceEquals(previousVisual, item.VisualGroup))
                (completedVisualGroups ??= []).Add(previousVisual);
            if (item.VisualGroup is { } visual && completedVisualGroups?.Contains(visual) == true)
                throw new ArgumentException("Visual group entries must be contiguous.", nameof(items));
            previousVisual = item.VisualGroup;
        }
        return items.ToArray();

    }
}

public class UiMenu<TPresentation>(string label, ReadOnlySpan<UiMenuOption> items, Action<string> invoked, UiMenuOptions? options = null)
    : UiMenu<UiDefaultMenuBehavior, TPresentation>(label, items, invoked, options)
    where TPresentation : IUiMenuPresentation;

public static partial class Dux
{
    public static UiMenu<UiThemeMenuPresentation> Menu(string label, ReadOnlySpan<UiMenuOption> items,
        Action<string> invoked, UiMenuOptions? options = null) => new(label, items, invoked, options);
}
