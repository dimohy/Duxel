using System.Globalization;
using Duxel.Core;
using Duxel.Material3;

namespace Duxel.Gallery;

internal sealed class OrderDeskPage : IObserverPage, IObserverNaturalPage
{
    internal const string PageTitle = "Order desk";
    private enum Category { All, Drinks, Bakery }
    private sealed record Product(string Name, CafeItem Kind, int Price, UiColor Accent, UiColor Background)
    {
        public Category Category => Kind == CafeItem.Donut ? Category.Bakery : Category.Drinks;
    }
    private sealed record Line(Product Product, int Quantity)
    {
        public int Amount => Product.Price * Quantity;
        public string Summary => $"{GalleryText.Get(Product.Name)} × {Quantity}";
    }

    // A review captures all inputs. The final receipt cannot change with the next order.
    private sealed record Order(int Number, string Name, Line[] Items, bool OwnCup)
    {
        public int Subtotal => Items.Sum(item => item.Amount);
        public int Discount => OwnCup
            ? 300 * Items.Where(item => item.Product.Category == Category.Drinks).Sum(item => item.Quantity) : 0;
        public int Total => Subtotal - Discount;
        public string Heading => GalleryText.Format("Order #{0}", Number);
        public string Receipt() => string.Join(Environment.NewLine, (string[])[
            Heading, GalleryText.Format("Pickup for {0}", Name),
            .. Items.Select(item => item.Summary + "   " + Money(item.Amount)),
            GalleryText.Get("Cup discount") + "   " + Money(-Discount),
            GalleryText.Get("Total") + "   " + Money(Total)]);
    }

    private static readonly Product[] Products =
    [
        new("Americano", CafeItem.Coffee, 3600, new(92, 49, 32), new(244, 210, 166)),
        new("Café latte", CafeItem.Latte, 4500, new(186, 110, 65), new(245, 196, 178)),
        new("Matcha latte", CafeItem.Latte, 5200, new(107, 145, 66), new(205, 226, 177)),
        new("Berry donut", CafeItem.Donut, 3200, new(224, 94, 122), new(255, 211, 222)),
        new("Chocolate donut", CafeItem.Donut, 3400, new(107, 56, 47), new(221, 207, 240)),
        new("Lemon donut", CafeItem.Donut, 3100, new(245, 186, 56), new(255, 228, 155))
    ];
    private readonly Dictionary<Product, int> _cart = [];
    private readonly UiState<string> _pickup = new("");
    private readonly UiState<string> _error = new("");
    private readonly GalleryWorkspaceBody _body;
    private readonly GalleryMaterialPreview _root;
    private Category _category;
    private bool _ownCup;
    private int _served;
    private int _sales;
    private Order? _review;
    private Order? _receipt;

    public OrderDeskPage()
    {
        _body = new(850, Build);
        _root = new(_body);
    }

    public string Title => PageTitle;
    public string Description => "Build a café order, check the cup discount and copy a receipt. The café and its orders are local to this example.";
    UiWidget IObserverNaturalPage.MeasureRoot => _root;
    public void PrepareContent(UiImmediateContext ui) => _body.Prepare(ui);
    public void Render(UiImmediateContext ui) => _root.Render(ui);
    public void Dispose() => _root.Dispose();

    private static string Money(int won) => (won < 0 ? "−₩" : "₩") + Math.Abs(won).ToString("N0", CultureInfo.InvariantCulture);

    private Order Snapshot() => new(_served + 1, _pickup.Value.Trim(),
        Products.Where(_cart.ContainsKey).Select(item => new Line(item, _cart[item])).ToArray(), _ownCup);

    private void Refresh()
    {
        _error.Value = "";
        _body.InvalidateView();
    }

    private void Change(Product product, int delta)
    {
        var quantity = _cart.GetValueOrDefault(product) + delta;
        if (quantity <= 0) _cart.Remove(product);
        else _cart[product] = quantity;
        Refresh();
    }

    private void Review()
    {
        var order = Snapshot();
        if (order.Items.Length == 0) _error.Value = GalleryText.Get("Add an item to the order first.");
        else if (order.Name.Length == 0) _error.Value = GalleryText.Get("Enter a pickup name.");
        else
        {
            _review = order;
            Refresh();
        }
    }

    private void Confirm()
    {
        if (_review is not { } order) return;
        _receipt = order;
        _review = null;
        _served++;
        _sales += order.Total;
        Refresh();
    }

    private void Start(bool repeat)
    {
        _category = Category.All;
        _cart.Clear();
        _pickup.Value = "";
        _ownCup = false;
        if (repeat && _receipt is { } order)
        {
            foreach (var line in order.Items) _cart.Add(line.Product, line.Quantity);
            _pickup.Value = order.Name;
            _ownCup = order.OwnCup;
        }
        _review = _receipt = null;
        Refresh();
    }

    private UiWidget Build(bool stacked)
    {
        var locked = _receipt ?? _review;
        var panel = Bill(locked ?? Snapshot(), locked is null);
        var left = locked is not null ? Handoff(locked) : Catalog();
        return GalleryWorkspaceBody.Columns(stacked, left, panel, 450);
    }

    private UiWidget Catalog()
    {
        UiWidget CategoryChip(Category category) =>
            Material.FilterChip(GalleryText.Get(category.ToString()), new UiBinding<bool>(() => category == _category, chosen =>
            {
                _category = chosen ? category : Category.All;
                _body.InvalidateView();
            }));
        return Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 6), CategoryChip(Category.All), CategoryChip(Category.Drinks), CategoryChip(Category.Bakery)),
            Dux.Wrap(new(Spacing: 12, RunSpacing: 12),
                Products.Where(item => _category == Category.All || item.Category == _category).Select(ProductCard).ToArray()));
    }

    private UiWidget ProductCard(Product item)
    {
        var name = GalleryText.Get(item.Name);
        var picture = Dux.SizedBox(new UiViewHost(new UiView(ui => Paint(ui, item))), 188, 84);
        var details = Dux.Row(new(Spacing: 4, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            Dux.Expanded(Dux.Column(new(Spacing: 2, MainAxisSize: UiMainAxisSize.Min),
                Material.Text(name, Material3TextStyle.TitleSmall), Material.Text(Money(item.Price), Material3TextStyle.BodyMedium))),
            Material.FilledTonalIconButton(GalleryText.Format("Add {0}", name), Material3Symbol.Add, () => Change(item, 1)));
        return Dux.SizedBox(Material.Card(Dux.Column(new(Spacing: 6, MainAxisSize: UiMainAxisSize.Min),
            picture, details), new Material3CardOptions(CornerRadius: 18) { Padding = new(10) }), width: 208);
    }

    private UiWidget Bill(Order order, bool editable)
    {
        var content = new List<UiWidget>
        {
            Material.Text(editable ? GalleryText.Get("Current order") : order.Heading, Material3TextStyle.TitleLarge),
            Material.HorizontalDivider()
        };
        if (order.Items.Length == 0)
            content.Add(Material.Text(GalleryText.Get("Use the plus button to add a drink or a donut.")));
        foreach (var line in order.Items)
        {
            var item = line.Product;
            var name = GalleryText.Get(item.Name);
            content.Add(Pair(line.Summary, Money(line.Amount)));
            if (!editable) continue;
            content.Add(Dux.Wrap(new(Spacing: 5, RunSpacing: 4, CrossAlignment: UiWrapCrossAlignment.Center),
                Material.IconButton(GalleryText.Format("Decrease {0}", name), UiMenuIcon.Create<Minus, Minus>(), () => Change(item, -1)),
                Material.Text(line.Quantity.ToString(CultureInfo.InvariantCulture), Material3TextStyle.LabelLarge),
                Material.IconButton(GalleryText.Format("Increase {0}", name), Material3Symbol.Add, () => Change(item, 1)),
                Material.IconButton(GalleryText.Format("Remove {0}", name), Material3Symbol.Close, () => Change(item, -line.Quantity))));
        }
        content.Add(Material.HorizontalDivider());
        content.Add(Pair(GalleryText.Get("Subtotal"), Money(order.Subtotal)));
        if (editable)
            content.Add(Material.Switch(GalleryText.Get("Reusable cups · ₩300 off each drink"), new UiBinding<bool>(() => _ownCup, use =>
            {
                _ownCup = use;
                Refresh();
            })));
        if (order.OwnCup) content.Add(Pair(GalleryText.Get("Cup discount"), Money(-order.Discount)));
        content.Add(Pair(GalleryText.Get("Total"), Money(order.Total), Material3TextStyle.TitleLarge));
        if (editable)
        {
            content.Add(Material.OutlinedTextField(GalleryText.Get("Pickup name"), _pickup.Binding, width: 254));
            content.Add(Dux.Wrap(new(Spacing: 9, RunSpacing: 7),
                Material.Button(GalleryText.Get("Review order"), Review),
                Material.TextButton(GalleryText.Get("Clear order"), () => Start(false))));
            content.Add(Material.Text(() => _error.Value, Material3TextStyle.BodyMedium));
        }
        else if (_receipt is null)
            content.Add(Dux.Wrap(new(Spacing: 10, RunSpacing: 7),
                Material.Button(GalleryText.Get("Confirm order"), Confirm),
                Material.OutlinedButton(GalleryText.Get("Edit order"), () => { _review = null; Refresh(); })));
        else
            content.Add(Dux.Wrap(new(Spacing: 10, RunSpacing: 7, CrossAlignment: UiWrapCrossAlignment.Center),
                Material.Button(GalleryText.Get("New order"), () => Start(false)),
                Material.OutlinedButton(GalleryText.Get("Repeat order"), () => Start(true)),
                new UiCopyButton(order.Receipt, GalleryText.Get("Copy receipt"), GalleryText.Get("Copied"), showHoverHint: true)));
        return Material.Card(Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
            content.ToArray()), new Material3CardOptions(CornerRadius: 20) { Padding = new(20) });
    }

    private UiWidget Handoff(Order order) =>
        Dux.Column(new(Spacing: 14, MainAxisSize: UiMainAxisSize.Min),
            Material.Text(GalleryText.Get(_receipt is null ? "Check the order" : "Order confirmed"), Material3TextStyle.TitleLarge),
            Material.Text(GalleryText.Format("Pickup for {0}", order.Name), Material3TextStyle.TitleMedium),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 8), order.Items.Select(line =>
                Dux.SizedBox(new UiViewHost(new UiView(ui => Paint(ui, line.Product))), 134, 88)).ToArray()),
            Material.Text(GalleryText.Format("Confirmed orders · {0}   Sales · {1}", _served, Money(_sales))));

    private static UiWidget Pair(string title, string value, Material3TextStyle style = Material3TextStyle.BodyLarge) =>
        Dux.Row(new(Spacing: 12, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            Dux.Expanded(Material.Text(title, style)), Material.Text(value, style));

    private readonly struct Minus : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction) =>
            context.Line(new(bounds.X + bounds.Width * .22f, bounds.Y + bounds.Height * .5f),
                new(bounds.X + bounds.Width * .78f, bounds.Y + bounds.Height * .5f), color, 2);
    }

    private static void Paint(UiImmediateContext ui, Product item) =>
        CafeArtwork.Paint(ui, item.Kind, item.Accent, item.Background);
}
