using System.Reflection;
using Duxel.Core;

[assembly: AssemblyMetadata("Duxel.Dsl.Input.Material.CarouselItems", "Duxel.Material3.Material3CarouselItems")]

namespace Duxel.Material3;

/// <summary>A model-backed carousel collection. Keys preserve cards still in the realized range.</summary>
public sealed class Material3CarouselItems
{
    private int _itemCount;

    public Material3CarouselItems(IUiVirtualListSource source, int itemCount)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(itemCount);
        Source = source;
        _itemCount = itemCount;
    }

    /// <summary>Creates cards on demand when their positions are stable keys.</summary>
    public Material3CarouselItems(int itemCount, Func<int, UiWidget> create)
        : this(new FactorySource(create ?? throw new ArgumentNullException(nameof(create))), itemCount) { }

    public int ItemCount
    {
        get => _itemCount;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (_itemCount == value)
                return;
            _itemCount = value;
            Refresh();
        }
    }

    /// <summary>Rebinds the visible range after the source's keys or content change.</summary>
    public void Refresh() => Changed?.Invoke();

    internal IUiVirtualListSource Source { get; }
    internal event Action? Changed;

    private sealed class FactorySource(Func<int, UiWidget> create) : IUiVirtualListSource
    {
        public string GetKey(int index) => index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public UiWidget Create(int index) => create(index);
        public void Bind(UiWidget widget, int index) { }
    }
}

public static partial class Material
{
    public static UiWidget HorizontalCenteredHeroCarousel(string label, Material3CarouselState state, Material3CarouselItems source,
        float preferredItemWidth = 0, float width = 0, float height = 160, float itemSpacing = 0,
        float minSmallItemWidth = 40, float maxSmallItemWidth = 56, float contentPadding = 0,
        bool userScrollEnabled = true, bool reducedMotion = false, Material3CarouselFlingMode flingMode = Material3CarouselFlingMode.Default,
        Material3CarouselPadding? directionalPadding = null, Material3CarouselMotionOptions? motion = null)
        => CreateVirtualCarousel(label, state, source, width, height, new(CarouselKind.Hero, preferredItemWidth,
            itemSpacing, minSmallItemWidth, maxSmallItemWidth, contentPadding, flingMode, directionalPadding, motion), userScrollEnabled, reducedMotion);

    public static UiWidget HorizontalMultiBrowseCarousel(string label, Material3CarouselState state, Material3CarouselItems source,
        float preferredItemWidth, float width = 0, float height = 160, float itemSpacing = 0,
        float minSmallItemWidth = 40, float maxSmallItemWidth = 56, float contentPadding = 0,
        bool userScrollEnabled = true, bool reducedMotion = false, Material3CarouselFlingMode flingMode = Material3CarouselFlingMode.Default,
        Material3CarouselPadding? directionalPadding = null, Material3CarouselMotionOptions? motion = null)
        => CreateVirtualCarousel(label, state, source, width, height, new(CarouselKind.MultiBrowse, preferredItemWidth,
            itemSpacing, minSmallItemWidth, maxSmallItemWidth, contentPadding, flingMode, directionalPadding, motion), userScrollEnabled, reducedMotion);

    public static UiWidget HorizontalUncontainedCarousel(string label, Material3CarouselState state, Material3CarouselItems source,
        float itemWidth, float width = 0, float height = 160, float itemSpacing = 0, float contentPadding = 0,
        bool userScrollEnabled = true, bool reducedMotion = false, Material3CarouselFlingMode flingMode = Material3CarouselFlingMode.Default,
        Material3CarouselPadding? directionalPadding = null, Material3CarouselMotionOptions? motion = null)
        => CreateVirtualCarousel(label, state, source, width, height, new(CarouselKind.Uncontained, itemWidth,
            itemSpacing, 0, 0, contentPadding, flingMode, directionalPadding, motion), userScrollEnabled, reducedMotion);

    private static UiWidget CreateVirtualCarousel(string label, Material3CarouselState state, Material3CarouselItems source,
        float width, float height, CarouselSettings settings, bool enabled, bool reducedMotion)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(source);
        state.EnsureAvailable();
        return new Carousel(label, state.Selection, [], width, height, settings, enabled, reducedMotion, state, source);
    }

    private sealed class CarouselItemWindow(Material3CarouselItems model)
    {
        private readonly List<UiWidget> _cards = [];
        private int _first, _end, _creatingIndex;
        private Func<UiWidget>? _create;
        private bool _dirty = true;

        internal Material3CarouselItems Model => model;
        internal int ItemCount => model.ItemCount;
        internal int RealizedCount => _cards.Count;
        internal UiWidget GetCard(int index) => _cards[index - _first];
        internal void Refresh() => _dirty = true;

        internal bool SetRange(int first, int end)
        {
            if (!_dirty && first == _first && end == _end)
                return false;
            _first = first;
            _end = end;
            return true;
        }

        internal void Build(UiBuildContext context)
        {
            _cards.Clear();
            _dirty = false;
            var create = _create ??= () => model.Source.Create(_creatingIndex);
            try
            {
                for (var index = _first; index < _end; index++)
                {
                    var key = model.Source.GetKey(index);
                    ArgumentException.ThrowIfNullOrWhiteSpace(key);
                    _creatingIndex = index;
                    var card = context.Child(key, create);
                    model.Source.Bind(card, index);
                    _cards.Add(card);
                }
            }
            catch
            {
                _cards.Clear();
                _dirty = true;
                throw;
            }
        }
    }
}
