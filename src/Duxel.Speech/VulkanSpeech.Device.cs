using System.Runtime.InteropServices;
using Duxel.Vulkan;
using VkBuffer = Duxel.Vulkan.Buffer;
using VkQueue = Duxel.Vulkan.Queue;

namespace Duxel.Speech;

// Own a compute queue independent of presentation. The application never has
// to synchronize its render command pool with recognition on a worker thread.
internal sealed unsafe partial class VulkanSpeech : IDisposable
{
    private readonly Vk _vk = Vk.GetApi();
    private Instance _instance;
    private PhysicalDeviceMemoryProperties _memory;
    private Device _device;
    private VkQueue _queue;
    private CommandPool _pool;
    private CommandBuffer _encode, _decode;
    private Fence _fence;
    private Region _weights, _heap, _constants, _transfer;
    internal string DeviceName { get; private set; } = "";

    internal static VulkanSpeech Create(ReadOnlySpan<byte> weights)
    {
        VulkanSpeech backend = new();
        try
        {
            backend.Open();
            backend.Initialize(weights);
            return backend;
        }
        catch { backend.Dispose(); throw; }
    }

    private static void Check(Result result)
    {
        if (result != Result.Success) throw new InvalidOperationException($"Vulkan speech compute failed: {result}.");
    }

    private void Open()
    {
        ApplicationInfo app = new() { SType = StructureType.ApplicationInfo, ApiVersion = _vk.GetInstanceApiVersion() };
        InstanceCreateInfo info = new() { SType = StructureType.InstanceCreateInfo, PApplicationInfo = &app };
        Instance instance;
        Check(_vk.CreateInstance(&info, null, &instance));
        _instance = instance;

        uint count;
        Check(_vk.EnumeratePhysicalDevices(instance, &count, null));
        var devices = new PhysicalDevice[count];
        fixed (PhysicalDevice* p = devices) Check(_vk.EnumeratePhysicalDevices(instance, &count, p));
        PhysicalDevice chosen = default;
        uint family = 0;
        int best = 0;
        foreach (var gpu in devices)
        {
            _vk.GetPhysicalDeviceProperties(gpu, out var props);
            uint version = Math.Min(app.ApiVersion, props.ApiVersion & ~0xfffu);
            if (version < Vk.Version12) continue;
            uint families;
            _vk.GetPhysicalDeviceQueueFamilyProperties(gpu, &families, null);
            var queues = new QueueFamilyProperties[families];
            fixed (QueueFamilyProperties* q = queues) _vk.GetPhysicalDeviceQueueFamilyProperties(gpu, &families, q);
            for (uint i = 0; i < families; ++i)
            {
                var flags = queues[i].QueueFlags;
                if (queues[i].QueueCount == 0 || (flags & QueueFlags.ComputeBit) == 0) continue;
                int priority = props.DeviceType switch
                {
                    PhysicalDeviceType.DiscreteGpu => 4,
                    PhysicalDeviceType.IntegratedGpu => 3,
                    PhysicalDeviceType.VirtualGpu => 2,
                    _ => 1
                };
                int score = priority * 100 + (int)((version >> 12) & 1023) * 2 +
                    ((flags & QueueFlags.GraphicsBit) == 0 ? 1 : 0);
                if (score <= best) continue;
                best = score;
                chosen = gpu;
                family = i;
                DeviceName = $"{Marshal.PtrToStringUTF8((nint)props.DeviceName)} (Vulkan {version >> 22}.{(version >> 12) & 1023})";
            }
        }
        if (best == 0) throw new PlatformNotSupportedException("No Vulkan 1.2+ compute queue.");
        _vk.GetPhysicalDeviceMemoryProperties(chosen, out _memory);
        float priorityValue = .5f;
        DeviceQueueCreateInfo queue = new() { SType = StructureType.DeviceQueueCreateInfo, QueueFamilyIndex = family,
            QueueCount = 1, PQueuePriorities = &priorityValue };
        DeviceCreateInfo create = new() { SType = StructureType.DeviceCreateInfo, QueueCreateInfoCount = 1, PQueueCreateInfos = &queue };
        Device device;
        Check(_vk.CreateDevice(chosen, &create, null, &device));
        _device = device;
        _vk.GetDeviceQueue(device, family, 0, out _queue);
        CommandPoolCreateInfo poolInfo = new() { SType = StructureType.CommandPoolCreateInfo, QueueFamilyIndex = family };
        CommandPool pool;
        Check(_vk.CreateCommandPool(device, &poolInfo, null, &pool));
        _pool = pool;
        CommandBufferAllocateInfo allocate = new() { SType = StructureType.CommandBufferAllocateInfo, CommandPool = pool,
            Level = CommandBufferLevel.Primary, CommandBufferCount = 2 };
        CommandBuffer* commands = stackalloc CommandBuffer[2];
        Check(_vk.AllocateCommandBuffers(device, &allocate, commands));
        _encode = commands[0];
        _decode = commands[1];
        FenceCreateInfo fenceInfo = new() { SType = StructureType.FenceCreateInfo };
        Fence fence;
        Check(_vk.CreateFence(device, &fenceInfo, null, &fence));
        _fence = fence;
    }

    private struct Region
    {
        public VkBuffer Buffer;
        public DeviceMemory Memory;
        public void* Mapped;
        public int Bytes;
    }

    private void Allocate(ref Region region, int bytes, BufferUsageFlags usage, bool host = false)
    {
        BufferCreateInfo create = new() { SType = StructureType.BufferCreateInfo, Size = (nuint)bytes, Usage = usage };
        VkBuffer buffer;
        Check(_vk.CreateBuffer(_device, &create, null, &buffer));
        region = new() { Buffer = buffer, Bytes = bytes };
        _vk.GetBufferMemoryRequirements(_device, buffer, out var req);
        var required = host ? MemoryPropertyFlags.HostCoherentBit | MemoryPropertyFlags.HostVisibleBit : MemoryPropertyFlags.DeviceLocalBit;
        uint i;
        for (i = 0; i < _memory.MemoryTypeCount; i++)
            if ((req.MemoryTypeBits & (1u << (int)i)) != 0 &&
                (_memory.GetMemoryType((int)i).PropertyFlags & required) == required) break;
        if (i == _memory.MemoryTypeCount) throw new PlatformNotSupportedException("Missing Vulkan memory type.");
        MemoryAllocateInfo info = new() { SType = StructureType.MemoryAllocateInfo, AllocationSize = (nuint)req.Size, MemoryTypeIndex = i };
        DeviceMemory memory;
        Check(_vk.AllocateMemory(_device, &info, null, &memory));
        region.Memory = memory;
        Check(_vk.BindBufferMemory(_device, buffer, memory, 0));
        if (!host) return;
        void* mapped;
        Check(_vk.MapMemory(_device, memory, 0, (nuint)bytes, 0, &mapped));
        region.Mapped = mapped;
    }

    private void Free(ref Region region)
    {
        if (region.Mapped != null) _vk.UnmapMemory(_device, region.Memory);
        _vk.DestroyBuffer(_device, region.Buffer, null);
        _vk.FreeMemory(_device, region.Memory, null);
        region = default;
    }

    public void Dispose()
    {
        if (_device.Handle != 0)
        {
            _vk.DeviceWaitIdle(_device);
            _vk.DestroyCommandPool(_device, _pool, null);
            _vk.DestroyFence(_device, _fence, null);
            _vk.DestroyDescriptorPool(_device, _descriptors, null);
            foreach (Pipeline pipeline in _pipelines) _vk.DestroyPipeline(_device, pipeline, null);
            _vk.DestroyPipelineLayout(_device, _layout, null);
            _vk.DestroyDescriptorSetLayout(_device, _bindings, null);
            Free(ref _heap);
            Free(ref _weights);
            Free(ref _constants);
            Free(ref _transfer);
            _vk.DestroyDevice(_device, null);
            _device = default;
        }
        if (_instance.Handle != 0) _vk.DestroyInstance(_instance, null);
        _instance = default;
    }
}
