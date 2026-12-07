namespace Duxel.Core;

/// <summary>A field registered for saving on form submission.</summary>
public sealed record UiTextAutofillSaveField(UiTextAutofillRequest Request, UiBinding<string> Value);

/// <summary>A submitted value and its autofill metadata.</summary>
public sealed class UiTextAutofillSavedValue
{
    internal UiTextAutofillSavedValue(UiTextAutofillRequest request, string text)
    {
        Request = request;
        Text = text;
    }

    public UiTextAutofillRequest Request { get; }
    public string Text { get; }
}

/// <summary>Stores values from a confirmed form submission and can supply saved values to editable fields.</summary>
public interface IUiTextAutofillSaveProvider : IUiTextAutofillProvider
{
    ValueTask SaveAsync(string formId, IReadOnlyList<UiTextAutofillSavedValue> values, CancellationToken cancellationToken);
}

/// <summary>Captures a form on submission or departure. A caller must separately confirm persistence after presenting consent.</summary>
public sealed class UiTextAutofillSaveSession : IDisposable
{
    private readonly string _formId;
    private readonly IUiTextAutofillSaveProvider _provider;
    private readonly UiTextAutofillSaveField[] _fields;
    private readonly object _gate = new();
    private IReadOnlyList<UiTextAutofillSavedValue>? _pending;
    private IDisposable? _navigation;
    private bool _saving;
    private bool _disposed;

    public UiTextAutofillSaveSession(string formId, IUiTextAutofillSaveProvider provider, params UiTextAutofillSaveField[] fields)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(formId);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(fields);
        if (fields.Length == 0)
            throw new ArgumentException("Register at least one autofill field.", nameof(fields));
        _fields = (UiTextAutofillSaveField[])fields.Clone();
        var requests = new HashSet<UiTextAutofillRequest>();
        foreach (var field in _fields)
        {
            if (field is null || field.Value is null || string.IsNullOrWhiteSpace(field.Request.Hint) || !requests.Add(field.Request))
                throw new ArgumentException("Register a binding and a unique autofill request for each field.", nameof(fields));
        }
        _formId = formId;
        _provider = provider;
    }

    /// <summary>Captures current bindings on the UI thread so later edits cannot change the submitted values.</summary>
    public bool Commit()
        => Stage(ReadValues()) is not null;

    /// <summary>On the UI thread, stages changed values when the active page changes away from the form.
    /// Keep the consent UI outside the departing page. Dispose the session with its owning view.</summary>
    public void TrackNavigation<T>(UiState<T> activePage, T formPage, Action requestConsent, Func<bool>? canOffer = null)
    {
        ArgumentNullException.ThrowIfNull(activePage);
        ArgumentNullException.ThrowIfNull(requestConsent);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_navigation is not null)
            throw new InvalidOperationException("The autofill session already tracks navigation.");
        _navigation = new Navigation<T>(this, activePage, formPage, requestConsent, canOffer);
    }

    private string[] ReadValues()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var values = new string[_fields.Length];
        for (var i = 0; i < values.Length; i++)
            values[i] = _fields[i].Value.Value ?? throw new InvalidOperationException("An autofill field returned null text.");
        return values;
    }

    private IReadOnlyList<UiTextAutofillSavedValue>? Stage(string[] values)
    {
        lock (_gate)
        {
            if (_disposed || _pending is not null || _saving || !Array.Exists(values, static text => text.Length > 0))
                return null;
            var snapshot = new UiTextAutofillSavedValue[_fields.Length];
            for (var i = 0; i < _fields.Length; i++)
                snapshot[i] = new(_fields[i].Request, values[i]);
            return _pending = Array.AsReadOnly(snapshot);
        }
    }

    /// <summary>Discards a pending confirmation, including a prompt dismissed by navigation or Escape.</summary>
    public void Cancel()
    {
        lock (_gate)
            _pending = null;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _pending = null;
        }
        _navigation?.Dispose();
        _navigation = null;
    }

    /// <summary>After consent, hands the submitted values to the provider once. The call returns false without a pending submission.</summary>
    public async ValueTask<bool> ConfirmAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<UiTextAutofillSavedValue> submission;
        lock (_gate)
        {
            if (_pending is not { } pending)
                return false;
            submission = pending;
            _pending = null;
            _saving = true;
        }
        try
        {
            await Task.Run(async () => await _provider.SaveAsync(_formId, submission, cancellationToken).ConfigureAwait(false),
                cancellationToken).ConfigureAwait(false);
            return true;
        }
        finally
        {
            lock (_gate)
                _saving = false;
        }
    }

    private sealed class Navigation<T> : IUiBuildObserver, IDisposable
    {
        private readonly UiTextAutofillSaveSession _session;
        private readonly UiState<T> _page;
        private readonly T _formPage;
        private readonly Action _requestConsent;
        private readonly Func<bool>? _canOffer;
        private string[]? _baseline;

        internal Navigation(UiTextAutofillSaveSession session, UiState<T> page, T formPage,
            Action requestConsent, Func<bool>? canOffer)
        {
            (_session, _page, _formPage, _requestConsent, _canOffer) = (session, page, formPage, requestConsent, canOffer);
            if (IsOnForm) _baseline = session.ReadValues();
            ((IUiBuildState)page).Subscribe(this);
        }

        private bool IsOnForm => EqualityComparer<T>.Default.Equals(_page.Value, _formPage);

        void IUiBuildObserver.Invalidate()
        {
            if (IsOnForm)
            {
                _baseline ??= _session.ReadValues();
                return;
            }
            var baseline = _baseline;
            _baseline = null;
            if (baseline is null || _canOffer?.Invoke() == false)
                return;
            var values = _session.ReadValues();
            if (baseline.AsSpan().SequenceEqual(values) || _session.Stage(values) is not { } pending)
                return;
            try { _requestConsent(); }
            catch
            {
                lock (_session._gate)
                    if (ReferenceEquals(_session._pending, pending)) _session._pending = null;
                throw;
            }
        }

        public void Dispose()
        {
            ((IUiBuildState)_page).Unsubscribe(this);
            _baseline = null;
        }
    }
}
