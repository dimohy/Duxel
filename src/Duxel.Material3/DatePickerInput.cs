using System.Globalization;
using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static UiWidget DatePickerInput(string label, DatePickerModel model, Material3DatePickerLabels labels,
        Material3DatePickerFormat dateFormatter, Material3TextFieldColors? colors)
    {
        var input = new DateInputDrafts(model, labels, dateFormatter);
        var formatHint = input.FormatHint();
        var first = DateEditor(model.SelectsRange ? labels.StartDate : label, end: false);
        return model.SelectsRange
            ? Dux.Row(new UiFlexOptions(Spacing: 8), Dux.Flexible(first), Dux.Flexible(DateEditor(labels.EndDate, end: true)))
            : first;

        UiWidget DateEditor(string name, bool end)
        {
            string? Error() => input.Error(end);
            var options = new Material3TextFieldOptions(AlwaysMinimized: true,
                InputRules: new(UiTextInputCharacters.Digits) { ValidateBeforeNormalization = true },
                Colors: colors, InvalidState: new(() => Error() is not null, static _ => { })) { DisplayTransformation = input.Format.Project };
            var editor = CreateEditableField<OutlinedField>(name, new(() => input.Text(end), text => input.Edit(text, end)),
                8, 0, input.Format.Placeholder, false, false, false, new FieldDecoration(options));
            var content = Dux.Column(new UiFlexOptions(Spacing: 4), editor,
                Dux.Padding(new DatePickerText<UiRegularTypeface, BodySmallScale>(() => Error() ?? string.Empty,
                    theme => theme.ForcedColors?.CanvasText ?? colors?.Error?.SupportingText ??
                        Material3Theme.Colors(theme).Error ?? Material3Theme.Colors(theme).OnSurface), new(16, 0, 16, 0)));
            return new DateInputValidation(content, editor, formatHint, Error);
        }
    }

    private sealed class DateInputValidation(UiWidget content,
        UiInput<UiFluentTextInputBehavior, TextFieldPresentation<OutlinedField>> editor, string formatHint, Func<string?> error)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(content)
    {
        private readonly string? _placeholder = editor.Options.Placeholder;

        protected override void RenderControl(UiImmediateContext ui)
        {
            var message = error();
            var hint = message is null ? formatHint : null;
            if (editor.Options.ValidationMessage != message || editor.Options.AccessibilityHint != hint)
            {
                // An invalid eight-digit draft already has a complete spoken error. The
                // input would otherwise use its visual placeholder as a second hint.
                editor.Options = editor.Options with
                {
                    ValidationMessage = message,
                    AccessibilityHint = hint,
                    Placeholder = message is null ? _placeholder : null
                };
            }
            base.RenderControl(ui);
        }
    }

    private sealed class DateInputDrafts(DatePickerModel model, Material3DatePickerLabels labels, Material3DatePickerFormat dateFormatter)
    {
        private (string? Text, string? Error) _start, _end;
        private int _revision = model.SelectionRevision;
        internal DateInputFormat Format { get; } = new(model.Culture);
        internal string FormatHint() => string.Format(model.Culture, labels.InputFormatHint, Format.Placeholder);

        internal string Text(bool end)
        {
            SynchronizeSelection();
            var date = end ? model.Value.End : model.Value.Start;
            return (end ? _end.Text : _start.Text) ?? (date is { } value ? Format.Format(value) : string.Empty);
        }

        internal string? Error(bool end)
        {
            SynchronizeSelection();
            return end ? _end.Error : _start.Error;
        }

        internal void Edit(string text, bool end)
        {
            SynchronizeSelection();
            var startDate = model.Value.Start;
            var endDate = model.Value.End;
            if (end)
                _start.Text ??= Text(end: false);
            else if (model.SelectsRange)
                _end.Text ??= Text(end: true);

            DateOnly? date = null;
            string? error = null;
            var normalized = UiPickerText.NormalizeDigits(text, model.Culture);
            if (normalized.Length >= 8)
            {
                if (!DateOnly.TryParseExact(normalized, Format.DigitsPattern, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                    error = $"{labels.InvalidDate} {FormatHint()}";
                else if (!model.Bounds.ContainsDate(parsed))
                    error = $"{labels.OutsideYearRange} {string.Format(model.Culture, labels.YearRangeHint,
                        LocalYear(model.Bounds.Minimum.Year), LocalYear(model.Bounds.Maximum.Year))}";
                else if (!model.IsSelectable(parsed))
                    error = $"{labels.DateNotAllowed} {string.Format(model.Culture, labels.UnavailableDateHint,
                        dateFormatter.FormatDate(parsed, model.Culture))}";
                else if (end ? parsed < startDate : parsed > endDate)
                    error = labels.InvalidRange;
                else
                    date = parsed;
            }

            if (end)
                _end = (text, error);
            else
                _start = (text, error);
            model.SetSelection(end ? startDate : date, end ? date : endDate);
            _revision = model.SelectionRevision;
        }

        private string LocalYear(int year) => UiPickerText.ShapeDigits(year.ToString(CultureInfo.InvariantCulture), model.Culture);

        private void SynchronizeSelection()
        {
            if (_revision == model.SelectionRevision)
                return;
            _start = _end = default;
            _revision = model.SelectionRevision;
        }
    }

    private sealed class DateInputFormat
    {
        private readonly CultureInfo _culture;
        private readonly int _firstDelimiter, _secondDelimiter;
        private readonly string _delimiter;
        internal string DigitsPattern { get; }
        internal string Placeholder { get; }

        internal DateInputFormat(CultureInfo culture)
        {
            _culture = culture;
            List<string> parts = [];
            var separator = '\0';
            var quote = '\0';
            var pattern = culture.DateTimeFormat.ShortDatePattern;
            for (var index = 0; index < pattern.Length; index++)
            {
                var token = pattern[index];
                if (token == '\\') { index++; continue; }
                if (quote != '\0') { if (token == quote) quote = '\0'; continue; }
                if (token is '\'' or '"') { quote = token; continue; }
                if (separator == '\0' && token is '/' or '-' or '.')
                    separator = token == '/' && culture.DateTimeFormat.DateSeparator.Length == 1
                        ? culture.DateTimeFormat.DateSeparator[0] : token;
                var part = token switch { 'y' => "yyyy", 'M' => "MM", 'd' => "dd", _ => null };
                if (part is not null && !parts.Contains(part))
                    parts.Add(part);
            }
            if (parts.Count != 3)
                parts = ["yyyy", "MM", "dd"];
            _delimiter = separator == '\0' ? "/" : separator.ToString();
            _firstDelimiter = parts[0].Length;
            _secondDelimiter = parts[0].Length + parts[1].Length;
            DigitsPattern = string.Concat(parts);
            Placeholder = string.Join(_delimiter, parts).ToUpperInvariant();
        }

        internal string Format(DateOnly date)
            => UiPickerText.ShapeDigits(date.ToString(DigitsPattern, CultureInfo.InvariantCulture), _culture);

        internal IReadOnlyList<UiTextDisplayEdit> Project(string source)
        {
            var positions = StringInfo.ParseCombiningCharacters(source);
            if (positions.Length < _firstDelimiter)
                return [];
            int Offset(int index) => index < positions.Length ? positions[index] : source.Length;
            UiTextDisplayEdit first = new(Offset(_firstDelimiter), 0, _delimiter);
            return positions.Length < _secondDelimiter ? [first] : [first, new(Offset(_secondDelimiter), 0, _delimiter)];
        }
    }
}
