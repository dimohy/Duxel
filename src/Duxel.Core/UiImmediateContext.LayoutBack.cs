using System.Numerics;

namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private readonly record struct LayoutBackTarget(UiWidget Owner, int Tier, bool WithMouse);
    private LayoutBackTarget? _previousLayoutBack, _currentLayoutBack;
    private UiWidget? _layoutBackCommit;
    private float _layoutBackCommitProgress;
    private UiDrawerBackGesture _layoutBackGesture;
    private bool _canCommitLayoutBack;
    private uint _layoutBackPressRevision;

    private void BeginLayoutBack()
    {
        _currentLayoutBack = null;
        _layoutBackCommit = null;
        _layoutBackCommitProgress = 0;
        _canCommitLayoutBack = false;
        if (_previousLayoutBack is not { } target)
            return;

        _canCommitLayoutBack = IsHostWindowActive && target.Tier >= _blockingKeyboardTier &&
            string.IsNullOrEmpty(_imeHandler?.GetCompositionText());
        if (_leftMousePressed)
            _layoutBackPressRevision = ViewportClickRevision;
        var canClaim = CanStartViewportDrag(_layoutBackPressRevision, out var yieldingControl);
        var viewport = GetMainViewport();
        var back = _layoutBackGesture.Read(this, new(viewport.Pos.X, viewport.Pos.Y, viewport.Size.X, viewport.Size.Y),
            _canCommitLayoutBack && canClaim, target.WithMouse, waitForHorizontalMotion: true);
        if (back.ConsumesPointer)
        {
            // A recognized edge gesture wins over a click, but taps and vertical scrolling still use regular input.
            if (canClaim && yieldingControl is not null)
                ReleaseViewportDrag(yieldingControl);
            _leftMouseDown = _leftMousePressed = _leftMouseReleased = false;
            if (back.Commit)
            {
                _layoutBackCommit = target.Owner;
                _layoutBackCommitProgress = _layoutBackGesture.Progress;
            }
        }
    }

    private bool TryTakeLayoutBackKey(UiKeyEvent input)
    {
        if (!_canCommitLayoutBack || !UiDrawerBackGesture.IsBackKey(input))
            return false;
        _layoutBackCommit = _previousLayoutBack!.Value.Owner;
        return true;
    }

    internal bool RegisterLayoutBack(UiWidget owner, bool withMouse, out float commitProgress, bool keepOnCommit = true)
    {
        commitProgress = 0;
        if (!CanContinueViewportDrag)
            return false;
        var committed = ReferenceEquals(owner, _layoutBackCommit);
        if ((!committed || keepOnCommit) && (_currentLayoutBack is not { } target || target.Tier <= _popupTierDepth))
            _currentLayoutBack = new(owner, _popupTierDepth, withMouse);
        if (!committed)
            return false;
        _layoutBackCommit = null;
        commitProgress = _layoutBackCommitProgress;
        return true;
    }

    internal (Matrix3x2 Surface, Matrix3x2 Body) SampleLayoutBack(UiWidget owner, UiDrawerBackMotion motion,
        UiRect viewport, UiRect bounds, bool animate, bool bottom = true, bool drawerOnLeft = false)
        => ReferenceEquals(owner, _previousLayoutBack?.Owner)
            ? _layoutBackGesture.Sample(this, motion, viewport, bounds, bottom, drawerOnLeft, animate)
            : (Matrix3x2.Identity, Matrix3x2.Identity);

    private void EndLayoutBack()
    {
        if (!ReferenceEquals(_currentLayoutBack?.Owner, _previousLayoutBack?.Owner))
            _layoutBackGesture = default;
        _previousLayoutBack = _currentLayoutBack;
    }
}
