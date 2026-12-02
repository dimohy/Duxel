using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private bool _waitForMailboxRefresh;
    private bool _mailboxPacingUnavailable;

    private bool TryPaceMailbox()
    {
        if (!_waitForMailboxRefresh)
            return true;

        if (((IPlatformVerticalBlankWaiter)_platform).TryWaitForVerticalBlank())
        {
            _waitForMailboxRefresh = false;
            return true;
        }

        // A disconnected or unavailable display clock cannot pace MAILBOX.
        // Recreate with FIFO so VSync remains active.
        _mailboxPacingUnavailable = true;
        _swapchainRecreationPending = true;
        return false;
    }
}
