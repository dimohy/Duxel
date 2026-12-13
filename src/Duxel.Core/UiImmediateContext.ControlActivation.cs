namespace Duxel.Core;

// Opening a portal must remember its invoking control independently of keyboard
// focus. Accessibility activation can invoke a button while another control is
// focused, and ordinary invocation must not steal that focus as a side effect.
internal readonly record struct UiControlActivationOrigin(object ContextToken, string Id, int Tier, int Frame, bool ByPointer);

public sealed partial class UiImmediateContext
{
    // A pending, unmounted portal may retain this token, never the UI context.
    private readonly object _controlActivationToken = new();
    internal UiControlActivationOrigin? ControlActivationOrigin
    {
        get; private set;
    }
    internal UiControlActivationOrigin? LastControlActivation { get; private set; }
    internal UiBinding<bool>? PointerToggledOn { get; private set; }

    internal ControlActivationScope BeginControlActivation(string id, UiBinding<bool>? toggledOn = null)
    {
        var resolvedId = ResolveId(id);
        var byPointer = _pointerActivatedFocus == resolvedId && (_leftMousePressed || _leftMouseReleased);
        var origin = new UiControlActivationOrigin(_controlActivationToken, resolvedId, _popupTierDepth, GetFrameCount(), byPointer);
        LastControlActivation = origin;
        PointerToggledOn = byPointer ? toggledOn : null;
        return new(this, origin);
    }

    internal readonly ref struct ControlActivationScope
    {
        private readonly UiImmediateContext _context;
        private readonly UiControlActivationOrigin? _previous;

        internal ControlActivationScope(UiImmediateContext context, UiControlActivationOrigin origin)
        {
            _context = context;
            _previous = context.ControlActivationOrigin;
            context.ControlActivationOrigin = origin;
        }

        public void Dispose() => _context.ControlActivationOrigin = _previous;
    }
}
