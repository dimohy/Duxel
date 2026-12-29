using System.Globalization;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

public enum GlassDateMode
{
    DateTime, Date, Time
}
public enum GlassHourCycle
{
    Locale, Twelve, TwentyFour
}
public enum GlassDateChange
{
    Keyboard, Pointer, Wheel, Accessibility, Controller
}
public enum GlassDatePart
{
    Year, Month, Day, Hour, Minute, DayPeriod
}

[UiDslOptions]
public sealed record GlassDateReelOptions(GlassDateMode Mode = GlassDateMode.DateTime,
    [UiDslIgnore] DateTime? Min = null, [UiDslIgnore] DateTime? Max = null, int MinuteStep = 1, GlassHourCycle HourCycle = GlassHourCycle.Locale,
    string? Locale = null, [UiDslIgnore] Func<DateOnly, bool>? Unavailable = null, bool Intro = true,
    string? Name = null, string? Form = null, bool Required = false, bool Disabled = false, bool ReadOnly = false,
    bool ReducedMotion = false, [UiDslIgnore] Action<DateTime?, GlassDateChange>? Changed = null,
    [UiDslIgnore] Func<GlassDatePart, string>? PartLabel = null);

/// <summary>One controller per picker. Use FormValue to submit the field in ISO format.</summary>
public sealed class GlassDateReelController
{
    private GlassDateReelControl? _owner;
    private GlassDateReelControl Owner => _owner ?? throw new InvalidOperationException("The date reel is not mounted.");
    public void Focus() => Owner.FocusFirst();
    public void Clear() => Owner.Set(null, GlassDateChange.Controller);
    public DateTime? Value
    {
        get => Owner.Value; set => Owner.Set(value, GlassDateChange.Controller);
    }
    public bool IsValid => Owner.Valid;
    public string? FormValue => Owner.FormValue;
    public string? Name => Owner.Options.Name;
    public string? Form => Owner.Options.Form;
    internal void Attach(GlassDateReelControl owner)
    {
        if (_owner != null)
            throw new InvalidOperationException("The date reel controller already has an owner.");
        _owner = owner;
    }
    internal void Detach() => _owner = null;
}

public static partial class Glass
{
    public static UiWidget DateReel(string label, UiBinding<DateTime?> value, GlassDateReelOptions? options = null,
        GlassDateReelController? controller = null) => new GlassDateReelControl(label, value, options ?? new(), controller);

    public static UiWidget DateReel(string label, GlassDateReelOptions? options = null, [UiDslIgnore] DateTime? defaultValue = null,
        [UiDslIgnore] Action<DateTime?>? onValueChange = null, GlassDateReelController? controller = null) =>
        DateReel(label, LocalValue<DateTime?>(defaultValue ?? GlassDateReelControl.Now(options?.MinuteStep ?? 1), onValueChange), options, controller);
}

internal sealed partial class GlassDateReelControl : GlassWidget
{
    private const float Row = 36, Angle = MathF.PI / 9, Radius = 3.36f * Row;
    private readonly string _label;
    private readonly UiBinding<DateTime?> _binding;
    private readonly GlassDateReelController? _controller;
    private readonly Reel[] _parts;
    private readonly bool _twelve;
    private readonly float _width;
    private readonly DateTime _seed;
    private bool _focus;
    private double _intro = double.NaN, _lastKey = double.NegativeInfinity;
    private int _stagger;
    private static readonly UiCubicBezier Reveal = new(.22, 1, .36, 1);
    internal GlassDateReelOptions Options
    {
        get;
    }
    protected override float FontSize => 18;

    internal GlassDateReelControl(string label, UiBinding<DateTime?> value, GlassDateReelOptions options,
        GlassDateReelController? controller) : base(new(ReducedMotion: options.ReducedMotion))
    {
        _label = label ?? throw new ArgumentNullException(nameof(label));
        _binding = value ?? throw new ArgumentNullException(nameof(value));
        Options = options;
        if (options.MinuteStep is < 1 or > 60 || options.Min is { } min && options.Max is { } max && Key(min) > Key(max))
            throw new ArgumentOutOfRangeException(nameof(options));
        var locale = options.Locale is { } id ? CultureInfo.GetCultureInfo(id) : CultureInfo.CurrentCulture;
        var fmt = locale.DateTimeFormat;
        _twelve = options.HourCycle == GlassHourCycle.Twelve || options.HourCycle == GlassHourCycle.Locale && fmt.ShortTimePattern.Contains('h');
        _seed = Now(options.MinuteStep);
        var parts = new List<Reel>(6);
        void Add(GlassDatePart part, int first, int last, float width, int step = 1)
        {
            var name = options.PartLabel?.Invoke(part) ?? (locale.TwoLetterISOLanguageName, part) switch
            {
                ("ko", GlassDatePart.Year) => "연도",
                ("ko", GlassDatePart.Month) => "월",
                ("ko", GlassDatePart.Day) => "일",
                ("ko", GlassDatePart.Hour) => "시",
                ("ko", GlassDatePart.Minute) => "분",
                ("ko", _) => "오전/오후",
                ("tr", GlassDatePart.Year) => "Yıl",
                ("tr", GlassDatePart.Month) => "Ay",
                ("tr", GlassDatePart.Day) => "Gün",
                ("tr", GlassDatePart.Hour) => "Saat",
                ("tr", GlassDatePart.Minute) => "Dakika",
                (_, GlassDatePart.DayPeriod) => "AM/PM",
                _ => part.ToString()
            };
            parts.Add(new Reel(part, name, first, last, step, width, fmt));
        }
        if (options.Mode != GlassDateMode.Time)
        {
            int from = options.Min?.Year ?? Math.Min(_seed.Year - 100, options.Max?.Year ?? 9999);
            int to = options.Max?.Year ?? Math.Max(_seed.Year + 20, from);
            var order = fmt.ShortDatePattern;
            foreach (var symbol in "yMd".OrderBy(ch => order.IndexOf(ch)))
            {
                if (symbol == 'y')
                    Add(GlassDatePart.Year, from, to, 60);
                if (symbol == 'M')
                    Add(GlassDatePart.Month, 1, 12, 52);
                if (symbol == 'd')
                    Add(GlassDatePart.Day, 1, 31, 38);
            }
        }
        if (options.Mode != GlassDateMode.Date)
        {
            Add(GlassDatePart.Hour, _twelve ? 1 : 0, _twelve ? 12 : 23, 38);
            Add(GlassDatePart.Minute, 0, 59, 38, options.MinuteStep);
            if (_twelve)
                Add(GlassDatePart.DayPeriod, 0, 1, 44);
        }
        _parts = parts.ToArray();
        _width = parts.Sum(p => p.Width);
        _controller = controller;
        controller?.Attach(this);
    }

    internal static DateTime Now(int step)
    {
        if (step is < 1 or > 60)
            throw new ArgumentOutOfRangeException(nameof(step));
        var time = UiLocalTime.Now;
        return time.Date.AddHours(time.Hour).AddMinutes((time.Minute + step / 2) / step * step);
    }
    private long Key(DateTime d) => Options.Mode switch
    {
        GlassDateMode.Date => d.Date.Ticks,
        GlassDateMode.Time => d.TimeOfDay.Ticks / TimeSpan.TicksPerMinute,
        _ => d.Ticks / TimeSpan.TicksPerMinute
    };
    internal DateTime? Value => _binding.Value;
    internal bool Valid => Value is { } d ? (Options.Min is not { } min || Key(d) >= Key(min))
        && (Options.Max is not { } max || Key(d) <= Key(max))
        && (Options.Mode == GlassDateMode.Time || Options.Unavailable?.Invoke(DateOnly.FromDateTime(d)) != true) : !Options.Required;
    internal string? FormValue => Options.Disabled ? null : Value?.ToString(Options.Mode switch
    {
        GlassDateMode.Date => "yyyy-MM-dd",
        GlassDateMode.Time => "HH:mm",
        _ => "yyyy-MM-dd'T'HH:mm"
    }, CultureInfo.InvariantCulture);
    internal void FocusFirst()
    {
        _focus = true;
        RequestFrame();
    }
    internal void Set(DateTime? value, GlassDateChange reason)
    {
        if (value == Value)
            return;
        _binding.Value = value;
        if (Value == value)
            Options.Changed?.Invoke(value, reason);
        InvalidateState();
    }

    private int Get(DateTime d, GlassDatePart part) => part switch
    {
        GlassDatePart.Year => d.Year,
        GlassDatePart.Month => d.Month,
        GlassDatePart.Day => d.Day,
        GlassDatePart.Hour => !_twelve ? d.Hour : (d.Hour + 11) % 12 + 1,
        GlassDatePart.Minute => d.Minute,
        _ => d.Hour / 12
    };

    private void Change(GlassDatePart part, int n, GlassDateChange reason)
    {
        var d = Value ?? _seed;
        int y = part == GlassDatePart.Year ? n : d.Year;
        int m = part == GlassDatePart.Month ? n : d.Month;
        int day = Math.Min(part == GlassDatePart.Day ? n : d.Day, DateTime.DaysInMonth(y, m));
        int hour = part switch
        {
            GlassDatePart.Hour => _twelve ? n % 12 + d.Hour / 12 * 12 : n,
            GlassDatePart.DayPeriod => d.Hour % 12 + n * 12,
            _ => d.Hour
        };
        int minute = part == GlassDatePart.Minute ? n : d.Minute;
        var result = new DateTime(y, m, day, hour, minute, 0, d.Kind);
        Set(Options.Mode == GlassDateMode.Date ? result.Date : result, reason);
    }

    protected override UiVector2 Measure(UiControlContext c) => new(_width, Radius * 2);

    protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
    {
        var ui = c.Immediate;
        var parent = ui.BeginAccessibilityGroup(ui.GetID(InputId), _label, r, false, false, null, role: UiAccessibilityRole.Group);
        if (Options.Disabled)
            ui.BeginDisabled();
        try
        {
            var now = motion.Now;
            if (double.IsNaN(_intro))
            {
                var clip = c.ClipRect;
                float seen = MathF.Min(r.Y + r.Height, clip.Y + clip.Height) - MathF.Max(r.Y, clip.Y);
                if (Options.Intro && seen < r.Height * .5f)
                    return;
                _intro = now;
            }
            bool animated = Options.Intro && !motion.Reduced;
            float alpha = c.IsEnabled ? 1 : .5f;
            bool dark = Dark(c.Theme.WindowBg);
            var ink = c.Theme.ForcedColors?.HighlightText ?? (dark ? new UiColor(163, 163, 163) : new UiColor(115, 115, 115));
            var band = Center(r, r.Width, Row);
            c.Frame(band, Opacity(dark ? White : new UiColor(0, 0, 0), dark ? .1f : .05f), default, 12, 0);
            _stagger = 0;
            float x = r.X;
            int first = ui.LayoutFocusCheckpoint;
            for (int i = 0; i < _parts.Length; i++)
            {
                var p = _parts[i];
                var column = r with
                {
                    X = x,
                    Width = r.Width * p.Width / _width
                };
                x += column.Width;
                p.Update(this, c, motion, column, animated ? _intro + .12 + i * .07 : -1, first, i);
            }
            var active = c.Theme.ForcedColors?.HighlightText ?? (Valid ? dark ? White : new UiColor(23, 23, 23)
                : dark ? new UiColor(255, 69, 58) : new UiColor(255, 59, 48));
            using var clipBounds = c.Clip(r);
            for (int i = 0; i < _parts.Length; i++)
            {
                float fade = animated ? (float)Reveal.Evaluate(motion.Phase(_intro + i * .07, .36)) : 1;
                _parts[i].Draw(c, band, ink, active, alpha * fade, Value is not null);
            }
            if (_focus && c.IsEnabled)
                ui.TryFocusLayoutStop(first, true);
            _focus = false;
        }
        finally
        {
            if (Options.Disabled)
                ui.EndDisabled();
            ui.EndAccessibilityGroup(parent);
        }
    }

    private protected override void ReleaseOwnedResources()
    {
        _controller?.Detach();
        base.ReleaseOwnedResources();
    }
}
