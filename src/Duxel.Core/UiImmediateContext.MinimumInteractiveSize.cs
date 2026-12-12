namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal float? MinimumInteractiveLayoutSize { get; private set; }

    internal MinimumInteractiveLayoutScope BeginMinimumInteractiveLayout(float? size)
        => size is { } value ? new(this, value) : default;

    internal readonly struct MinimumInteractiveLayoutScope : IDisposable
    {
        private readonly UiImmediateContext? _owner;
        private readonly float? _previous;

        internal MinimumInteractiveLayoutScope(UiImmediateContext owner, float size)
        {
            _owner = owner;
            _previous = owner.MinimumInteractiveLayoutSize;
            owner.MinimumInteractiveLayoutSize = size;
        }

        public void Dispose()
        {
            if (_owner is not null)
                _owner.MinimumInteractiveLayoutSize = _previous;
        }
    }
}
