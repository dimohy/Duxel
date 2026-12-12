namespace Duxel.Core;

/// <summary>Keeps a bounded set of recent measurement and paint widths.</summary>
internal sealed class UiVisualTextVariants
{
    private readonly record struct Variant(float? Width, UiVisualTextLines Lines, float Height = 0);
    private readonly List<Variant> _variants;
    private readonly int _capacity;

    internal UiVisualTextVariants(int capacity = 2)
    {
        _capacity = capacity;
        _variants = new(capacity) { new(null, new()) };
    }

    internal int Builds
    {
        get
        {
            int builds = 0;
            foreach (var variant in _variants)
                builds += variant.Lines.Builds;
            return builds;
        }
    }

    internal UiVisualTextLines Latest => _variants[^1].Lines;

    internal UiVisualTextLines ForWidth(float width, float height = 0)
    {
        int unused = -1;
        for (int i = _variants.Count - 1; i >= 0; i--)
        {
            var variant = _variants[i];
            if (variant.Width == width && variant.Height == height)
                return Use(i, variant);
            if (unused < 0 && !variant.Width.HasValue)
                unused = i;
        }

        if (unused >= 0)
            return Use(unused, _variants[unused] with { Width = width, Height = height });
        if (_variants.Count == _capacity)
        {
            var oldest = _variants[0].Lines;
            oldest.Clear();
            return Use(0, new(width, oldest, height));
        }

        var lines = new UiVisualTextLines();
        _variants.Add(new(width, lines, height));
        return lines;
    }

    private UiVisualTextLines Use(int index, Variant variant)
    {
        if (index == _variants.Count - 1)
        {
            _variants[index] = variant;
        }
        else
        {
            _variants.RemoveAt(index);
            _variants.Add(variant);
        }
        return variant.Lines;
    }

    internal void Clear()
    {
        for (int i = 0; i < _variants.Count; i++)
        {
            var variant = _variants[i];
            variant.Lines.Clear();
            _variants[i] = variant with { Width = null };
        }
    }
}
