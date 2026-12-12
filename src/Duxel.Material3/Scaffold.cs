using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Logical position of the scaffold's floating action button.</summary>
public enum Material3FabPosition { Start, Center, End, EndOverlay }

/// <summary>Controls a scaffold's height, colors, floating action position and content insets.</summary>
[UiDslOptions]
public sealed record Material3ScaffoldOptions(float Height = float.PositiveInfinity,
    Material3FabPosition FabPosition = Material3FabPosition.End, UiEdgeInsets? ContentWindowInsets = null,
    UiColor? ContainerColor = null, UiColor? ContentColor = null);

/// <summary>The scaffold's live padding for the body, including its app bars and remaining insets.</summary>
public sealed class Material3ScaffoldPadding
{
    private event Action? Changed;

    /// <summary>The last measured padding in physical coordinates.</summary>
    public UiEdgeInsets Insets { get; private set; }

    internal Material3ScaffoldPadding(UiEdgeInsets insets = default) => Insets = insets;

    /// <summary>Pads the child and consumes those insets for its descendants.</summary>
    public UiWidget Apply(UiWidget content) => new PaddedBody(content ?? throw new ArgumentNullException(nameof(content)), this);

    internal void Update(UiEdgeInsets insets)
    {
        if (Insets == insets)
            return;
        Insets = insets;
        Changed?.Invoke();
    }

    private sealed class PaddedBody : UiSingleChildBox<UiPaddingLayout, UiEdgeInsets, UiPlainContainerPresentation>
    {
        private readonly Material3ScaffoldPadding _padding;

        internal PaddedBody(UiWidget child, Material3ScaffoldPadding padding) : base(child, default)
        {
            _padding = padding;
            _padding.Changed += InvalidateState;
        }

        protected override UiEdgeInsets LayoutOptions => _padding.Insets;

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            using var consumed = context.Immediate.BeginWindowInsetsConsumption(LayoutOptions);
            return base.MeasureContent(context);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            using var consumed = ui.BeginWindowInsetsConsumption(LayoutOptions);
            base.RenderControl(ui);
        }

        protected override void OnDispose() => _padding.Changed -= InvalidateState;
    }
}

public static partial class Material
{
    /// <summary>Places persistent bars and a floating action around the padded body.</summary>
    public static UiWidget Scaffold(UiWidget content, UiWidget? topBar = null, UiWidget? bottomBar = null,
        UiWidget? navigationRail = null, UiWidget? floatingAction = null, float height = float.PositiveInfinity)
    {
        if (!(height > 0))
            throw new ArgumentOutOfRangeException(nameof(height));
        return Scaffold(content, new Material3ScaffoldOptions(height), topBar, bottomBar,
            floatingAction: floatingAction, navigationRail: navigationRail);
    }

    /// <summary>Fills the parent allocation and applies the scaffold's padding to the body.</summary>
    public static UiWidget Scaffold(UiWidget content, Material3ScaffoldOptions options,
        UiWidget? topBar = null, UiWidget? bottomBar = null, UiWidget? snackbarHost = null,
        UiWidget? floatingAction = null, UiWidget? navigationRail = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(options);
        return Scaffold(padding => padding.Apply(content), options, topBar, bottomBar, snackbarHost, floatingAction, navigationRail);
    }

    /// <summary>Supplies live body padding so the caller can apply it inside scrollable content.</summary>
    public static UiWidget Scaffold(Func<Material3ScaffoldPadding, UiWidget> content, Material3ScaffoldOptions? options = null,
        UiWidget? topBar = null, UiWidget? bottomBar = null, UiWidget? snackbarHost = null,
        UiWidget? floatingAction = null, UiWidget? navigationRail = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        options ??= new();
        if (!(options.Height > 0) || !Enum.IsDefined(options.FabPosition))
            throw new ArgumentOutOfRangeException(nameof(options));
        new UiContainerOptions(Padding: options.ContentWindowInsets.GetValueOrDefault()).Validate();
        var padding = new Material3ScaffoldPadding();
        var body = content(padding) ?? throw new ArgumentException("The content factory must return a widget.", nameof(content));
        if (navigationRail is not null)
            body = Dux.Row(new UiFlexOptions(CrossAxisAlignment: UiCrossAxisAlignment.Stretch), navigationRail, Dux.Expanded(body));
        return new ScaffoldLayout([body, topBar, snackbarHost, bottomBar, floatingAction], padding, options);
    }

    private sealed class ScaffoldLayout(UiWidget?[] slots, Material3ScaffoldPadding padding, Material3ScaffoldOptions options)
        : UiArrangedChildrenWidget(slots.OfType<UiWidget>().ToArray())
    {
        // Slot indices are in paint order.
        private const int Body = 0, TopBar = 1, Snackbar = 2, BottomBar = 3, Fab = 4;
        private const float FabSpacing = 16;
        private readonly int[] _childIndices = ChildIndices(slots);
        protected override bool CanRetainPreparedArrangement => false;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var box = context.LayoutConstraints;
            var width = float.IsFinite(box.MaxWidth) ? box.MaxWidth : MathF.Max(box.MinWidth, context.Immediate.GetMainViewport().Size.X);
            var height = Math.Clamp(options.Height, box.MinHeight, box.MaxHeight);
            var insets = context.Immediate.RemainingWindowInsets(options.ContentWindowInsets ?? context.Immediate.WindowInsets.SystemBars);
            var left = MathF.Min(insets.Left, width);
            var right = MathF.Min(insets.Right, width - left);
            var bottom = MathF.Min(insets.Bottom, height);
            var safeWidth = width - left - right;
            var loose = new UiBoxConstraints(0, width, 0, height);
            var dock = new UiBoxConstraints(0, safeWidth, 0, height - bottom);
            var topBar = MeasureSlot(context, TopBar, loose);
            var bottomBar = MeasureSlot(context, BottomBar, loose);
            var fab = MeasureSlot(context, Fab, dock);
            var snackbar = MeasureSlot(context, Snackbar, dock);
            var bottomClearance = _childIndices[BottomBar] < 0 ? bottom : bottomBar.Y;
            var topClearance = _childIndices[TopBar] < 0 ? MathF.Min(insets.Top, height) : topBar.Y;
            padding.Update(new(left, topClearance, right, bottomClearance));
            var body = MeasureSlot(context, Body, loose);

            var fabBottom = options.FabPosition == Material3FabPosition.EndOverlay ? bottom : bottomClearance;
            var hasFab = fab.X > 0 && fab.Y > 0;
            var snackbarBottom = hasFab ? fabBottom + FabSpacing + fab.Y : bottomClearance;
            if (float.IsPositiveInfinity(height))
                height = MathF.Max(box.MinHeight, MathF.Max(body.Y, topClearance + MathF.Max(bottomClearance, snackbarBottom + snackbar.Y)));

            var fabX = options.FabPosition switch
            {
                Material3FabPosition.Center => left + (safeWidth - fab.X) / 2,
                Material3FabPosition.Start when !context.RightToLeft => left + FabSpacing,
                Material3FabPosition.Start => width - right - FabSpacing - fab.X,
                _ when context.RightToLeft => left + FabSpacing,
                _ => width - right - FabSpacing - fab.X,
            };
            Place(bounds, Body, body);
            Place(bounds, TopBar, topBar);
            Place(bounds, Snackbar, snackbar, left + (safeWidth - snackbar.X) / 2, height - snackbarBottom - snackbar.Y);
            Place(bounds, BottomBar, bottomBar, y: height - bottomBar.Y);
            Place(bounds, Fab, fab, fabX, height - fabBottom - FabSpacing - fab.Y);
            return new(width, height);
        }

        private static int[] ChildIndices(UiWidget?[] slots)
        {
            var indices = new int[slots.Length];
            var next = 0;
            for (var slot = 0; slot < slots.Length; slot++)
                indices[slot] = slots[slot] is null ? -1 : next++;
            return indices;
        }

        private UiVector2 MeasureSlot(UiControlContext context, int slot, UiBoxConstraints constraints)
            => _childIndices[slot] is var index && index >= 0 ? context.MeasureConstrained(Children[index], constraints) : default;

        private void Place(Span<UiRect> bounds, int slot, UiVector2 size, float x = 0, float y = 0)
        {
            if (_childIndices[slot] is var index && index >= 0)
                bounds[index] = new(x, y, size.X, size.Y);
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var context = new UiControlContext(ui);
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var container = options.ContainerColor ?? colors.Background ?? colors.Surface;
            var forced = theme.ForcedColors;
            var foreground = forced?.CanvasText ?? options.ContentColor ?? SurfaceContentColor(in colors, container,
                context.TextDefaults.Color ?? theme.Text);
            context.Frame(root, forced?.Canvas ?? ElevatedSurfaceColor(in colors, container, ui.SurfaceTonalState), default, 0, 0);

            var pointer = -1;
            for (var i = layout.Length - 1; i >= 0; i--)
            {
                if (ui.IsLayoutPointerInside(Absolute(layout[i], root), root))
                {
                    pointer = i;
                    break;
                }
            }

            using var text = ui.BeginTextDefaults(new(Color: foreground));
            ui.PushStyleColor(UiStyleColor.Text, foreground);
            try
            {
                // Register keyboard stops in top bar, body, snackbar, FAB, bottom bar order.
                if (_childIndices[TopBar] >= 0)
                {
                    var chrome = ui.DeferLayoutPaint();
                    try
                    {
                        Draw(ui, layout, root, pointer, TopBar, chrome.Builder);
                        Draw(ui, layout, root, pointer, Body);
                        chrome.Append();
                    }
                    finally { chrome.Dispose(); }
                }
                else
                    Draw(ui, layout, root, pointer, Body);
                Draw(ui, layout, root, pointer, Snackbar);
                if (_childIndices[Fab] >= 0)
                {
                    var floating = ui.DeferLayoutPaint();
                    try
                    {
                        Draw(ui, layout, root, pointer, Fab, floating.Builder);
                        Draw(ui, layout, root, pointer, BottomBar);
                        floating.Append();
                    }
                    finally { floating.Dispose(); }
                }
                else
                    Draw(ui, layout, root, pointer, BottomBar);
            }
            finally { ui.PopStyleColor(); }
        }

        private void Draw(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root, int pointer, int slot,
            UiDrawListBuilder? paint = null)
        {
            var index = _childIndices[slot];
            if (index < 0 || layout[index] is not { Width: > 0, Height: > 0 })
                return;
            ui.RenderParentDataChild(Children[index], null, Absolute(layout[index], root), root,
                blockPointer: pointer >= 0 && index != pointer, paint: paint);
        }

        private static UiRect Absolute(UiRect rect, UiRect root) => rect with { X = root.X + rect.X, Y = root.Y + rect.Y };
    }
}
