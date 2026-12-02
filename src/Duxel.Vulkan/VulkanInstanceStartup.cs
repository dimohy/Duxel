namespace Duxel.Vulkan;

// Win32 can load the Vulkan driver while the host creates its native window.
// The renderer takes ownership only after the instance is successfully created.
internal sealed unsafe class VulkanInstanceStartup(IReadOnlyList<string> surfaceExtensions) : IDisposable
{
    private readonly Vk _vk = Vk.GetApi();
    private readonly Task<(Instance Handle, bool MaintenanceEnabled, uint ApiVersion)> _pending =
        Task.Run(() => VulkanRendererBackend.CreateInstance(Vk.GetApi(), surfaceExtensions));
    private bool _taken;

    public (Instance Handle, bool MaintenanceEnabled, uint ApiVersion) Take()
    {
        var instance = _pending.GetAwaiter().GetResult();
        _taken = true;
        return instance;
    }

    public void Dispose()
    {
        if (_taken)
            return;
        // Wait without propagating a second failure if the host failed first.
        Task.WhenAny(_pending).GetAwaiter().GetResult();
        if (_pending.IsCompletedSuccessfully)
            _vk.DestroyInstance(_pending.Result.Handle, null);
        else
            _ = _pending.Exception;
    }
}
