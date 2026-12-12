using System.Globalization;
using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Material3;

/// <summary>One single-choice segment with an independent face style and interaction source.</summary>
[UiDslOptions]
public sealed class Material3SegmentedButtonItem
{
    internal UiSegmentOption Item { get; }
    internal Material3SegmentedButtonOptions Options { get; }
    internal MaterialSegmentIcons Icons { get; }
    /// <summary>Shares this item's press and focus feedback with other controls.</summary>
    [UiDslOptions] public UiInteractionSource? InteractionSource { get; init; }

    public Material3SegmentedButtonItem(string value, string label, Material3SegmentedButtonOptions options, bool enabled = true)
        : this(value, label, options, enabled, null, default) { }

    internal Material3SegmentedButtonItem(string value, string label, Material3SegmentedButtonOptions options,
        bool enabled, UiInteractionSource? interactionSource, UiMenuIcon icon)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        ArgumentNullException.ThrowIfNull(label);
        Icons = Material.ResolveSegmentIcons(options, icon);
        if (options.Content is { Label: not null } or { Icon: not null } or { Icons: not null })
            ArgumentException.ThrowIfNullOrWhiteSpace(label);
        Item = new(value, label, enabled, Icons.Fixed ? Icons.Active : default);
        Options = options;
        InteractionSource = interactionSource;
    }
}

public static partial class Material
{
    public static UiWidget SingleChoiceSegmentedButtonRow(string label, UiBinding<string?> selected, UiSegmentOption[] items,
        float width = 0, bool reducedMotion = false)
        => new MaterialSingleChoiceSegments(label, selected, items,
            new(Width: width, HorizontalInset: 0, ReducedMotion: reducedMotion) { MinimumHeight = 48 }, 1, null);

    /// <summary>Arranges styled radio options and overlaps their outlines by the given logical distance.</summary>
    public static UiWidget SingleChoiceSegmentedButtonRow(string label, UiBinding<string?> selected, Material3SegmentedButtonItem[] items,
        float width, float space, bool reducedMotion = false)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (!float.IsFinite(space) || space < 0)
            throw new ArgumentOutOfRangeException(nameof(space));
        var choices = new UiSegmentOption[items.Length];
        var styles = new Dictionary<string, Material3SegmentedButtonItem>(items.Length, StringComparer.Ordinal);
        for (var i = 0; i < items.Length; i++)
        {
            var item = items[i] ?? throw new ArgumentException("Segment items cannot be null.", nameof(items));
            choices[i] = item.Item;
            if (!styles.TryAdd(item.Item.Value, item))
                throw new ArgumentException("Segment values must be distinct.", nameof(items));
        }
        return new MaterialSingleChoiceSegments(label, selected, choices,
            new(Width: width, HorizontalInset: 0, ReducedMotion: reducedMotion) { MinimumHeight = 48 }, space, styles);
    }

    public static UiWidget SingleChoiceSegmentedButtonRow(string label, UiBinding<int> selected, string[] labels,
        float width = 0, bool reducedMotion = false)
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(labels);
        if (labels.Length == 0)
            throw new ArgumentException("At least one segment is required.", nameof(labels));
        var items = new UiSegmentOption[labels.Length];
        for (var index = 0; index < items.Length; index++)
            items[index] = SegmentedButton(index.ToString(CultureInfo.InvariantCulture), labels[index]);
        var display = new UiBinding<string?>(() => (uint)selected.Value < (uint)items.Length ? items[selected.Value].Value : null,
            next =>
            {
                if (int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && (uint)index < (uint)items.Length)
                    selected.Value = index;
            });
        return SingleChoiceSegmentedButtonRow(label, display, items, width, reducedMotion);
    }

    public static UiSegmentOption SegmentedButton(string value, string label, bool enabled = true, UiMenuIcon icon = default)
        => new(value, label, enabled, icon);

    /// <summary>Creates a radio option with per-state colors, an outline, corners, padding and an optional icon.</summary>
    public static Material3SegmentedButtonItem SegmentedButton(string value, string label, Material3SegmentedButtonOptions options,
        bool enabled = true, UiInteractionSource? interactionSource = null, UiMenuIcon icon = default)
        => new(value, label, options, enabled, interactionSource, icon);

    private sealed class MaterialSingleChoiceSegments : UiSegmentedControlWidget
    {
        private readonly float _space;
        private readonly Dictionary<string, Material3SegmentedButtonItem>? _styles;
        private readonly bool _hasContent;
        private readonly bool _hasInteractiveContent;
        private SegmentMotion[] _motion = [];
        private (int Depth, int Index)[] _order = [];
        private UiVector2 _contentPointer;
        private float _overlap;

        internal MaterialSingleChoiceSegments(string label, UiBinding<string?> selected, UiSegmentOption[] items,
            UiSegmentedControlOptions options, float space, Dictionary<string, Material3SegmentedButtonItem>? styles)
            : base(label, selected, items, options)
        {
            _space = space;
            _styles = styles;
            if (styles is null)
                return;
            var slots = new List<UiKeyedWidget>();
            foreach (var (key, style) in styles)
                AddSegmentContent(slots, key, style.Options.Content);
            _hasContent = slots.Count != 0;
            _hasInteractiveContent = styles.Values.Any(static item => item.Options.Content?.HasInteractiveContent == true);
            if (_hasContent)
                AdoptOwnedChildren(CollectionsMarshal.AsSpan(slots));
        }

        protected override bool CanRetainMeasurement =>
            !_hasContent || _styles!.Values.All(static item => item.Options.Content?.RetainsMeasurement != false);

        internal override void InvalidateRetainedMeasurement()
        {
            if (_hasContent)
                InvalidateSegmentLayout();
        }

        private struct SegmentMotion
        {
            internal string? Key;
            internal Material3SegmentedButtonItem? Style;
            internal UiControlInteraction? Source;
            internal UiInteraction External;
            internal UiButtonInteraction Interaction;
            internal MaterialSegmentIconMotion IconMotion;
            internal SegmentPolygonBand PolygonBand;
            internal MaterialRipple? Ripple;

            internal void Dispose()
            {
                Source?.Dispose();
                IconMotion.Dispose();
            }
        }

        internal override bool AnimateSharedThumb => false;
        internal override bool CanRetainPaint => false;
        internal override float? JoinedSegmentSpace => _space;
        internal override bool HasInteractiveSegmentChildren => _hasInteractiveContent;
        internal override UiControlTypographyScope BeginSegmentTypography(UiControlContext context) => SegmentPresentation.BeginText(context, true);

        internal override (UiVector2 Size, UiRadioOptionLayout Layout) MeasureSegment(UiControlContext context, int index)
        {
            var item = Items[index];
            var style = Style(item.Value);
            var text = style?.Options.Content?.Label is not null || style is null && !item.Icon.IsEmpty
                ? string.Empty : UiImmediateContext.GetDisplayLabel(item.Label);
            var size = text.Length == 0 ? default : context.MeasureText(text);
            var target = SegmentPresentation.MeasureFace(context, size, style?.Options ?? DefaultSegment, out var faceHeight);
            return (target, new(default, new(0, 0, 0, faceHeight), new(0, 0, size.X, size.Y), default, text, null));
        }

        internal override UiRadioOptionLayout ArrangeSegment(UiControlContext context, int index, UiRadioOptionLayout layout, UiRect bounds)
        {
            var style = Style(Items[index].Value);
            var (text, size) = SegmentPresentation.FitLabel(context, layout.Label, new(layout.LabelBounds.Width, layout.LabelBounds.Height),
                bounds.Width, style?.Options ?? DefaultSegment, style?.Icons.HasIcon ?? true);
            return layout with { Bounds = bounds, Label = text, LabelBounds = new(0, 0, size.X, size.Y) };
        }

        private Material3SegmentedButtonItem? Style(string key) => _styles?.GetValueOrDefault(key);

        internal override UiRadioGroupInteraction ProcessInput(UiSegmentedControlInput input)
        {
            var ui = input.Context.Immediate;
            var pointer = ui.GetMousePos();
            _contentPointer = new(pointer.X - input.Bounds.X + ScrollOffset, pointer.Y - input.Bounds.Y);
            var innerWidth = MathF.Max(0, ContentWidth - Options.HorizontalInset * 2);
            _overlap = new UiJoinedSegmentRow(innerWidth, Items.Length, _space).Overlap;
            foreach (var layout in Layouts)
                _overlap = MathF.Min(_overlap, layout.Bounds.Width);
            var blocked = _styles is not null && BlocksSegmentPointer(input, pointer);
            using var mask = blocked ? new UiImmediateContext.LayoutPointerBlockScope(ui, true) : default;
            return base.ProcessInput(input);
        }

        private bool BlocksSegmentPointer(UiSegmentedControlInput input, UiVector2 pointer)
        {
            var rtl = input.RightToLeft;
            var local = new UiVector2(pointer.X - input.Bounds.X, pointer.Y - input.Bounds.Y);
            var layouts = input.Layouts;
            for (var i = 0; i < layouts.Length; i++)
            {
                var slot = layouts[i].Bounds;
                if (local.X < slot.X || local.X >= slot.X + slot.Width || local.Y < slot.Y || local.Y >= slot.Y + slot.Height)
                    continue;
                var style = Style(Items[i].Value);
                if (style is null)
                    return false;
                var first = i == 0;
                var last = i == layouts.Length - 1;
                var faceHeight = layouts[i].Indicator.Height;
                if (style.Options.Polygon?.ForDirection(rtl) is { } polygon &&
                    !polygon.Contains(SegmentPresentation.SurfaceBounds(slot, rtl ? last : first, rtl ? first : last, _overlap, faceHeight), local))
                    return true;
                if (style.Options.Content is not { HasInteractiveContent: true } content)
                    return false;
                var bounds = slot with { X = input.Bounds.X + slot.X, Y = input.Bounds.Y + slot.Y };
                var band = default(SegmentPolygonBand);
                var slots = SegmentPresentation.MeasureInteractiveSlots(input.Context, bounds, style.Options, style.Icons,
                    content, layouts[i].Label, rtl, first, last, _overlap, faceHeight, ref band);
                return slots.ContainsPointer(input.Context.Immediate, bounds, content, input.SelectedValue == Items[i].Value);
            }
            return false;
        }

        internal override void RenderSegmentChildren(UiControlContext context, string root, UiRect bounds, int selected)
        {
            var rtl = context.RightToLeft || Options.RightToLeft;
            PrepareSegmentMotions(Items);
            var reducedMotion = Options.ReducedMotion || context.Immediate.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;
            for (var index = 0; index < Items.Length; index++)
            {
                ref var motion = ref _motion[index];
                if (motion.Style is not { Options.Content: { HasInteractiveContent: true } content } style)
                    continue;
                var local = InputLayouts[index].Bounds;
                var item = local with { X = bounds.X + local.X, Y = bounds.Y + local.Y };
                var slots = SegmentPresentation.MeasureInteractiveSlots(context, item, style.Options, style.Icons, content,
                    InputLayouts[index].Label, rtl, index == 0, index == Items.Length - 1, _overlap,
                    InputLayouts[index].Indicator.Height, ref motion.PolygonBand);
                var parent = Input.AccessibilityId(root, index, RadioItems);
                var restored = SegmentPresentation.RenderInteractiveSlots(context, content, slots, parent, root, style.Options,
                    context.IsEnabled && Items[index].Enabled, index == selected, rtl, reducedMotion, style.Icons, ref motion.IconMotion);
                if (restored)
                    Input.AccessibilityFocusedValue = Items[index].Value;
            }
        }

        private void PrepareSegmentMotions(ReadOnlySpan<UiSegmentOption> current)
        {
            if (_motion.Length != current.Length)
            {
                for (var i = current.Length; i < _motion.Length; i++)
                    _motion[i].Dispose();
                Array.Resize(ref _motion, current.Length);
                Array.Resize(ref _order, current.Length);
            }
            for (var index = 0; index < current.Length; index++)
            {
                ref var motion = ref _motion[index];
                var item = current[index];
                if (motion.Key != item.Value)
                {
                    motion.Dispose();
                    motion = new() { Key = item.Value, Style = Style(item.Value) };
                    if (motion.Style?.InteractionSource is { } source)
                        motion.Source = new(source, RequestFrame);
                }
            }
        }

        internal override void PaintSegments(UiControlContext context, UiRect bounds, UiRect thumb, int selected, UiRadioGroupInteraction interaction)
        {
            var current = Items;
            PrepareSegmentMotions(current);
            var rowEnabled = context.IsEnabled;
            for (var index = 0; index < current.Length; index++)
            {
                ref var motion = ref _motion[index];
                var item = current[index];
                var focused = index == interaction.FocusedIndex;
                motion.Interaction = new(Input.ActivatedIndex == index,
                    index == interaction.HoveredIndex && !Scroll.Dragging,
                    index == interaction.HeldIndex && !Scroll.Dragging || Input.KeyboardHeldIndex == index)
                {
                    Focused = focused,
                    FocusVisible = focused && interaction.Control.FocusVisible
                };
                motion.External = motion.Source?.Update(context.Immediate, motion.Interaction, rowEnabled && item.Enabled) ?? UiInteraction.None;
            }
            for (var index = 0; index < current.Length; index++)
            {
                ref var motion = ref _motion[index];
                var interactions = motion.Style?.InteractionSource?.PressAndFocusCount
                    ?? ((motion.Interaction.Held ? 1 : 0) + (motion.Interaction.Focused ? 1 : 0));
                _order[index] = ((index == selected ? 5 : 0) + interactions, index);
            }
            _order.AsSpan().Sort();
            var rtl = context.RightToLeft || Options.RightToLeft;
            var reducedMotion = Options.ReducedMotion || context.Immediate.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;
            foreach (var (_, index) in _order)
            {
                ref var motion = ref _motion[index];
                var item = current[index];
                var layout = Layouts[index];
                var rect = layout.Bounds with { X = bounds.X + layout.Bounds.X, Y = bounds.Y + layout.Bounds.Y };
                var face = new SegmentFace(rect, layout.Label, new(layout.LabelBounds.Width, layout.LabelBounds.Height),
                    motion.Style?.Options ?? DefaultSegment, motion.Style?.Icons ?? SegmentIconsForFixedOrDefault(item.Icon), motion.Interaction, motion.External,
                    index == selected, rowEnabled && item.Enabled, rtl, index == 0, index == current.Length - 1,
                    reducedMotion, _overlap, layout.Indicator.Height, Options.IsFixedWidth ? null : _contentPointer);
                SegmentPresentation.DrawFace(context, face, ref motion.Ripple, ref motion.IconMotion, ref motion.PolygonBand);
            }
        }

        private protected override void ReleaseOwnedResources()
        {
            foreach (var motion in _motion)
                motion.Dispose();
            _motion = [];
            _order = [];
            _styles?.Clear();
            base.ReleaseOwnedResources();
        }
    }
}
