using System.Text.RegularExpressions;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

public enum GlassInputKind
{
    Text, Email, Password, Url, Number, Telephone
}
public enum GlassInputReason
{
    InputChange, ClearPress, Reset, Imperative
}
public enum GlassInputValidity
{
    Valid, ValueMissing, TypeMismatch, PatternMismatch, CustomError
}

public sealed class GlassInputChange(string value, GlassInputReason reason)
{
    public string Value { get; } = value;
    public GlassInputReason Reason { get; } = reason;
    public bool Cancelled
    {
        get; private set;
    }
    public void Cancel() => Cancelled = true;
}

/// <summary>Use from the owning UI thread. Validation does not require an active editor.</summary>
public sealed class GlassInputController
{
    private GlassInputControl? _owner;
    private GlassInputControl Field => _owner ?? throw new InvalidOperationException("The controller needs a mounted input.");
    public string Value
    {
        get => Field.Value; set => Field.Change(value, GlassInputReason.Imperative);
    }
    public GlassInputValidity Validity => Field.Validity;
    public bool Validate() => Field.Validate();
    public void Focus() => Field.Focus();
    public void Clear() => Field.Change(string.Empty, GlassInputReason.ClearPress);
    public void Reset() => Field.Reset();
    internal void Attach(GlassInputControl owner)
    {
        if (_owner != null)
            throw new InvalidOperationException("An input controller cannot own two fields.");
        _owner = owner;
    }
    internal void Detach() => _owner = null;
}

[UiDslOptions]
public sealed record GlassInputOptions(GlassSize Size = GlassSize.Medium, float Width = 288,
    string? Placeholder = null, string? Start = null, string? End = null, [UiDslIgnore] UiMenuIcon StartIcon = default,
    [UiDslIgnore] UiMenuIcon EndIcon = default, bool Clearable = true, string ClearLabel = "Clear", bool Shake = true,
    GlassAppearance? Appearance = null, bool Disabled = false, bool ReadOnly = false, string? Name = null,
    GlassInputKind Type = GlassInputKind.Text, int MaxLength = 4096, bool Required = false, string? Pattern = null,
    string? AutoComplete = null, string? MissingMessage = null, string? MismatchMessage = null,
    int HideAfter = 2000, GlassInputValidity? ErrorMatch = null, [UiDslIgnore] Action<bool>? OnShownChange = null,
    [UiDslIgnore] Func<string, string?>? Validator = null, [UiDslIgnore] Action<GlassInputChange>? OnValueChange = null,
    [UiDslIgnore] Action<string>? OnSubmit = null, [UiDslIgnore] UiInputOptions? Editing = null, bool Plain = false);

public static partial class Glass
{
    public static UiWidget Input(string label, UiBinding<string> value, GlassInputOptions? options = null,
        GlassInputController? controller = null) => new GlassInputControl(label, value, options ?? new(), controller);

    public static UiWidget Input(string label, string defaultValue = "", GlassInputOptions? options = null,
        GlassInputController? controller = null) => Input(label, LocalValue(defaultValue, null), options, controller);
}

internal sealed partial class GlassInputControl : GlassEditor
{
    private readonly GlassInputOptions _options;
    private readonly GlassInputController? _controller;
    private readonly Regex? _pattern;
    private readonly string _initial;
    private string? _message, _lastMessage, _lastValue;
    private bool _matched, _failed, _invalid;
    private UiSpringMotion _clear;
    private UiFloatTransition _room, _cross;
    private float _clearSpace;
    private static readonly UiTransitionOptions Resize = new(.3) { Curve = new UiCubicBezier(.2, .8, .2, 1) };
    internal GlassInputValidity Validity
    {
        get; private set;
    }
    internal string Value => Text.Value;
    protected override bool Disabled => _options.Disabled;
    protected override bool ClearVisible => _options.Clearable && !_options.Disabled && !_options.ReadOnly &&
        !(_options.Editing?.Flags.HasFlag(UiInputTextFlags.ReadOnly) ?? false) && Value.Length != 0;
    protected override float FontSize => Height < 40 ? 13 : Height == 40 ? 14 : 16;
    private float IconSize => Height < 40 ? 14 : Height == 40 ? 16 : 18;
    private float Pad => _options.Plain ? 20 : Height switch { 32 => 12, 40 => 16, _ => 18 };
    private float Affix(UiControlContext c, string? text, UiMenuIcon icon)
        => (icon.IsEmpty ? 0 : IconSize + 8) + (string.IsNullOrEmpty(text) ? 0 : c.MeasureText(text).X + 8);

    internal GlassInputControl(string label, UiBinding<string> text, GlassInputOptions options, GlassInputController? controller)
        : base(label, options.Name, text, options.Width, Glass.Height(options.Size), options.MaxLength, options.Appearance)
    {
        if (options.HideAfter < 0)
            throw new ArgumentOutOfRangeException(nameof(options));
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ClearLabel);
        _options = options;
        _initial = UiInputValue.Validate(text.Value, MaxLength, false);
        if (options.Pattern != null)
            _pattern = new Regex(@"\A(?:" + options.Pattern + @")\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
        _controller = controller;
        _controller?.Attach(this);
    }

    internal void Focus()
    {
        StartEditing = true;
        RequestFrame();
    }
    internal void Reset()
    {
        if (!Change(_initial, GlassInputReason.Reset))
            return;
        _message = null;
        Validity = GlassInputValidity.Valid;
        _failed = false;
        RequestFrame();
    }
    internal bool Change(string value, GlassInputReason reason)
    {
        UiInputValue.Validate(value, MaxLength, false);
        if (_options.OnValueChange != null)
        {
            var change = new GlassInputChange(value, reason);
            _options.OnValueChange(change);
            if (change.Cancelled)
                return false;
        }
        Text.Value = value;
        if (reason == GlassInputReason.ClearPress)
            Focus();
        if (_message != null)
            Check();
        InvalidateState();
        return true;
    }
    protected override void SetText(string value) => Change(value, GlassInputReason.InputChange);

    private void Check()
    {
        var text = Value;
        bool mismatch = text.Length != 0 && _options.Type switch
        {
            GlassInputKind.Email => !System.Net.Mail.MailAddress.TryCreate(text, out var address) ||
                address.Address != text || text.AsSpan().IndexOfAny(' ', ',') >= 0,
            GlassInputKind.Url => !Uri.TryCreate(text, UriKind.Absolute, out _),
            GlassInputKind.Number => !double.TryParse(text, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var n) || !double.IsFinite(n),
            _ => false
        };
        var message = _options.Validator?.Invoke(text);
        Validity = text.Length == 0 && _options.Required ? GlassInputValidity.ValueMissing :
            mismatch ? GlassInputValidity.TypeMismatch :
            text.Length > 0 && _pattern?.IsMatch(text) == false ? GlassInputValidity.PatternMismatch :
            !string.IsNullOrEmpty(message) ? GlassInputValidity.CustomError : GlassInputValidity.Valid;
        _message = Validity switch
        {
            GlassInputValidity.Valid => null,
            GlassInputValidity.ValueMissing => _options.MissingMessage ?? "Fill in this field.",
            GlassInputValidity.CustomError => message,
            _ => _options.MismatchMessage ?? "Check the format."
        };
    }

    internal bool Validate()
    {
        if (_options.Disabled || _options.ReadOnly)
            return true;
        Check();
        _failed = _message != null;
        if (_failed)
            Focus();
        RequestFrame();
        return !_failed;
    }

    protected override void Before(UiImmediateContext ui)
    {
        if (_lastValue != Value && _message != null)
            Check();
        _lastValue = Value;
        var c = new UiControlContext(ui);
        var motion = new GlassMotion(c, Style, default);
        var room = _room.Update(ClearVisible && c.IsEnabled ? 1 : 0, motion.Now, Resize with
        {
            ReducedMotion = motion.Reduced
        });
        _clearSpace = room.Value * (Height * 1.25f - Pad / 2);
        if (room.Running)
            RequestFrame();
    }

    protected override UiInputOptions EditorOptions
    {
        get
        {
            var opt = _options.Editing ?? default;
            return opt with
            {
                Placeholder = _options.Placeholder ?? opt.Placeholder,
                Invalid = opt.Invalid || _message != null,
                ValidationMessage = _message ?? opt.ValidationMessage,
                Required = _options.Required,
                ObscuredText = opt.ObscuredText || _options.Type == GlassInputKind.Password,
                Flags = opt.Flags | (_options.ReadOnly ? UiInputTextFlags.ReadOnly : UiInputTextFlags.None),
                AutofillHint = _options.AutoComplete ?? opt.AutofillHint
            };
        }
    }

    protected override (float Left, float Right) Padding(UiControlContext c, UiRect field) =>
        (Pad + Affix(c, _options.Start, _options.StartIcon),
            Pad + Affix(c, _options.End, _options.EndIcon) + _clearSpace);

    protected override void PaintEditor(UiControlContext c, in UiInputLayout layout, in UiInputEditResult edit)
    {
        var ui = c.Immediate;
        var motion = new GlassMotion(c, Style, layout.Field);
        bool enter = edit.Active && ui.IsKeyPressed(UiKey.Enter, false) && !edit.HadImeCommit &&
            string.IsNullOrEmpty(edit.CompositionText);
        if (enter && Validate())
            _options.OnSubmit?.Invoke(Value);
        bool invalid = layout.Options.Invalid || _message != null;
        float offset = UpdateValidation(c, motion, layout, edit, invalid);
        bool clear = ClearVisible && c.IsEnabled;
        float drop = Math.Clamp(motion.Spring(ref _clear, clear ? 1 : 0, clear ? 5 : 13, clear ? .72f : .7f), 0, 1.06f);
        var cross = _cross.Update(clear ? 1 : 0, motion.Now, Resize with
        {
            DelaySeconds = clear ? .15 : 0,
            DurationSeconds = clear ? .3 : .15,
            ReducedMotion = motion.Reduced
        });
        if (cross.Running)
            motion.Again();
        var r = Move(layout.Field, offset, 0);
        var body = r with
        {
            Width = Math.Max(r.Height, r.Width - r.Height * 1.25f * drop)
        };
        var end = new UiRect(r.X + r.Width - r.Height, r.Y, r.Height, r.Height);
        var origin = Mid(end);
        float alpha = c.IsEnabled ? 1 : .4f;
        var ink = Opacity(Ink(c, Style), alpha);
        var muted = Opacity(ink, .6f);
        var btn = clear ? ui.PlacedAction("##clear", end, _options.ClearLabel) : default;
        if (btn.Activated)
        {
            Change(string.Empty, GlassInputReason.ClearPress);
            ui.FocusPlacedEditor(edit.Id, Value.Length);
        }
        Span<GlassDrop> drops = stackalloc GlassDrop[1];
        if (drop > 0)
            drops[0] = new(origin, r.Height * .5f, GlassMotion.Bridge(r.Height, drop, clear));
        if (_options.Plain)
        {
            c.Frame(body, Opacity(ink, .08f), default, body.Height / 2, 0);
            if (drop > 0)
                c.Circle(origin, r.Height * .5f, Opacity(ink, .08f));
        }
        else
            Draw(c, body, Style, opacity: alpha, drops: drop > 0 ? drops : default);
        if (cross.Value > 0)
            Cross(c, end, Opacity(ink, cross.Value * (btn.Hovered ? 1 : .7f)), .4f + cross.Value * .6f);
        GlassWidget.Focus(c, end, btn.FocusVisible);
        if (invalid || (_options.Plain ? (edit.Active || edit.FocusWithin) && ui.IsNavigationFocusVisible : edit.FocusWithin))
            c.Frame(body, default, invalid ? new(234, 68, 65, 145) : Opacity(Blue, .6f), r.Height / 2, 1);
        Affixes(c, body, muted);
        var placed = layout with
        {
            Content = Move(layout.Content, offset, 0)
        };
        PaintText(c, placed, edit, ink);
        if (edit.Text.Length == 0 && string.IsNullOrEmpty(edit.CompositionText) &&
            placed.Options.Placeholder is { Length: > 0 } placeholder)
        {
            using var clip = c.Clip(placed.Content);
            c.TypographyTextBlock(c.MeasureTextBlock(placeholder), placed.Content,
                c.Theme.ForcedColors?.CanvasText ?? muted);
        }
        PaintErrors(c, motion, r);
    }

    private void Affixes(UiControlContext c, UiRect body, UiColor muted)
    {
        float x = body.X + Pad, y = Mid(body).Y;
        if (!_options.StartIcon.IsEmpty)
        {
            _options.StartIcon.Paint(c, new(x, y - IconSize / 2, IconSize, IconSize), muted, default);
            x += IconSize + 8;
        }
        if (_options.Start is { } before)
            GlassWidget.Label(c, before, new(x, body.Y, c.MeasureText(before).X, body.Height), muted);
        x = body.X + body.Width - Pad;
        if (!_options.EndIcon.IsEmpty)
        {
            _options.EndIcon.Paint(c, new(x - IconSize, y - IconSize / 2, IconSize, IconSize), muted, default);
            x -= IconSize + 8;
        }
        if (_options.End is { } after)
        {
            float w = c.MeasureText(after).X;
            GlassWidget.Label(c, after, new(x - w, body.Y, w, body.Height), muted);
        }
    }

    private protected override void ReleaseOwnedResources()
    {
        _controller?.Detach();
        base.ReleaseOwnedResources();
    }
}
