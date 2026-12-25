namespace Duxel.Vulkan;

public enum Result : int
{
    Success = 0,
    NotReady = 1,
    Timeout = 2,
    ErrorOutOfDeviceMemory = -2,
    ErrorDeviceLost = -4,
    ErrorExtensionNotPresent = -7,
    ErrorFormatNotSupported = -11,
    SuboptimalKhr = 1000001003,
    ErrorOutOfDateKhr = -1000001004,
    ErrorSurfaceLostKhr = -1000000000,
}

public enum StructureType : int
{
    PhysicalDeviceSurfaceInfo2Khr = 1000119000,
    SurfaceCapabilities2Khr = 1000119001,
    SurfacePresentModeEXT = 1000274000,
    SurfacePresentScalingCapabilitiesEXT = 1000274001,
    SwapchainPresentScalingCreateInfoEXT = 1000275004,
    PhysicalDeviceSwapchainMaintenance1FeaturesEXT = 1000275000,
    SwapchainPresentFenceInfoEXT = 1000275001,
    ApplicationInfo = 0,
    InstanceCreateInfo = 1,
    DeviceQueueCreateInfo = 2,
    DeviceCreateInfo = 3,
    SubmitInfo = 4,
    MemoryAllocateInfo = 5,
    MappedMemoryRange = 6,
    BindSparseInfo = 7,
    FenceCreateInfo = 8,
    SemaphoreCreateInfo = 9,
    QueryPoolCreateInfo = 11,
    CommandBufferAllocateInfo = 40,
    CommandBufferInheritanceInfo = 41,
    CommandBufferBeginInfo = 42,
    RenderPassBeginInfo = 43,
    BufferCreateInfo = 12,
    ImageCreateInfo = 14,
    ImageViewCreateInfo = 15,
    ShaderModuleCreateInfo = 16,
    PipelineCacheCreateInfo = 17,
    PipelineShaderStageCreateInfo = 18,
    PipelineVertexInputStateCreateInfo = 19,
    PipelineInputAssemblyStateCreateInfo = 20,
    PipelineTessellationStateCreateInfo = 21,
    PipelineViewportStateCreateInfo = 22,
    PipelineRasterizationStateCreateInfo = 23,
    PipelineMultisampleStateCreateInfo = 24,
    PipelineDepthStencilStateCreateInfo = 25,
    PipelineColorBlendStateCreateInfo = 26,
    PipelineDynamicStateCreateInfo = 27,
    GraphicsPipelineCreateInfo = 28,
    ComputePipelineCreateInfo = 29,
    MemoryBarrier = 46,
    PipelineLayoutCreateInfo = 30,
    SamplerCreateInfo = 31,
    DescriptorSetLayoutCreateInfo = 32,
    DescriptorPoolCreateInfo = 33,
    DescriptorSetAllocateInfo = 34,
    WriteDescriptorSet = 35,
    FramebufferCreateInfo = 37,
    RenderPassCreateInfo = 38,
    AttachmentDescription2 = 1000109000,
    AttachmentReference2 = 1000109001,
    SubpassDescription2 = 1000109002,
    RenderPassCreateInfo2 = 1000109004,
    SubpassBeginInfo = 1000109005,
    SubpassEndInfo = 1000109006,
    CommandPoolCreateInfo = 39,
    SwapchainCreateInfoKhr = 1000001000,
    PresentInfoKhr = 1000001001,
    DebugUtilsMessengerCreateInfoExt = 1000128004,
    ImageMemoryBarrier = 45,
    RenderingInfo = 1000044000,
    RenderingAttachmentInfo = 1000044001,
    PipelineRenderingCreateInfo = 1000044002,
    PhysicalDeviceDynamicRenderingFeatures = 1000044003,
    PhysicalDeviceHostImageCopyFeatures = 1000270000,
    PhysicalDeviceHostImageCopyProperties = 1000270001,
    MemoryToImageCopy = 1000270002,
    CopyMemoryToImageInfo = 1000270005,
    HostImageLayoutTransitionInfo = 1000270006,
    HostImageCopyDevicePerformanceQuery = 1000270009,
    ImageFormatProperties2 = 1000059003,
    PhysicalDeviceImageFormatInfo2 = 1000059004,
    PhysicalDeviceMaintenance5Features = 1000470000,
    PhysicalDeviceFeatures2 = 1000059000,
    PhysicalDeviceProperties2 = 1000059001,
    PhysicalDeviceDriverProperties = 1000196000,
    MemoryAllocateFlagsInfo = 1000060000,
    DescriptorSetLayoutBindingFlagsCreateInfo = 1000161000,
    PhysicalDeviceDescriptorIndexingFeatures = 1000161001,
    BufferDeviceAddressInfo = 1000244001,
    PhysicalDeviceBufferDeviceAddressFeatures = 1000257000,
    PhysicalDeviceShaderFloat16Int8Features = 1000082000,
    PhysicalDeviceVulkanMemoryModelFeatures = 1000211000,
    PhysicalDeviceCooperativeVectorFeaturesNV = 1000491000,
    PhysicalDeviceCooperativeVectorPropertiesNV = 1000491001,
    ConvertCooperativeVectorMatrixInfoNV = 1000491004,
}

[Flags]
public enum QueueFlags : uint
{
    GraphicsBit = 0x00000001,
    ComputeBit = 0x00000002,
    TransferBit = 0x00000004,
}

[Flags]
public enum AccessFlags : uint
{
    None = 0,
    IndirectCommandReadBit = 0x00000001,
    IndexReadBit = 0x00000002,
    VertexAttributeReadBit = 0x00000004,
    UniformReadBit = 0x00000008,
    InputAttachmentReadBit = 0x00000010,
    ShaderReadBit = 0x00000020,
    ShaderWriteBit = 0x00000040,
    ColorAttachmentReadBit = 0x00000080,
    ColorAttachmentWriteBit = 0x00000100,
    DepthStencilAttachmentReadBit = 0x00000200,
    DepthStencilAttachmentWriteBit = 0x00000400,
    TransferReadBit = 0x00000800,
    TransferWriteBit = 0x00001000,
    HostReadBit = 0x00002000,
    MemoryReadBit = 0x00008000,
}

[Flags]
public enum BufferUsageFlags : uint
{
    TransferSrcBit = 0x00000001,
    TransferDstBit = 0x00000002,
    UniformTexelBuffer = 0x00000004,
    StorageTexelBuffer = 0x00000008,
    UniformBuffer = 0x00000010,
    StorageBuffer = 0x00000020,
    IndexBufferBit = 0x00000040,
    VertexBufferBit = 0x00000080,
    ShaderDeviceAddressBit = 0x00020000,
}

[Flags]
public enum MemoryAllocateFlags : uint
{
    None = 0,
    DeviceAddressBit = 0x00000002,
}

[Flags]
public enum ResolveModeFlags : uint
{
    None = 0,
    SampleZeroBit = 0x00000001,
    AverageBit = 0x00000002,
    MinBit = 0x00000004,
    MaxBit = 0x00000008,
}

[Flags]
public enum ColorComponentFlags : uint
{
    RBit = 0x00000001,
    GBit = 0x00000002,
    BBit = 0x00000004,
    ABit = 0x00000008,
}

[Flags]
public enum CompositeAlphaFlagsKHR : uint
{
    OpaqueBitKhr = 0x00000001,
    PreMultipliedBitKhr = 0x00000002,
    PostMultipliedBitKhr = 0x00000004,
    InheritBitKhr = 0x00000008,
}

[Flags]
public enum DependencyFlags : uint
{
    ByRegionBit = 0x00000001,
}

[Flags]
public enum DescriptorPoolCreateFlags : uint
{
    FreeDescriptorSetBit = 0x00000001,
    UpdateAfterBindBit = 0x00000002,
}

[Flags]
public enum DescriptorSetLayoutCreateFlags : uint
{
    None = 0,
    UpdateAfterBindPoolBit = 0x00000002,
}

[Flags]
public enum DescriptorBindingFlags : uint
{
    None = 0,
    UpdateAfterBindBit = 0x00000001,
    UpdateUnusedWhilePendingBit = 0x00000002,
    PartiallyBoundBit = 0x00000004,
    VariableDescriptorCountBit = 0x00000008,
}

[Flags]
public enum FenceCreateFlags : uint
{
    SignaledBit = 0x00000001,
}

[Flags]
public enum ImageAspectFlags : uint
{
    ColorBit = 0x00000001,
    DepthBit = 0x00000002,
}

[Flags]
public enum ImageUsageFlags : uint
{
    HostTransferBit = 0x00400000,
    TransferSrcBit = 0x00000001,
    TransferDstBit = 0x00000002,
    SampledBit = 0x00000004,
    StorageBit = 0x00000008,
    ColorAttachmentBit = 0x00000010,
    DepthStencilAttachmentBit = 0x00000020,
    TransientAttachmentBit = 0x00000040,
    InputAttachmentBit = 0x00000080,
}

[Flags]
public enum MemoryPropertyFlags : uint
{
    DeviceLocalBit = 0x00000001,
    HostVisibleBit = 0x00000002,
    HostCoherentBit = 0x00000004,
}

[Flags]
public enum PipelineStageFlags : uint
{
    VertexInputBit = 0x00000004,
    VertexShaderBit = 0x00000008,
    ComputeShaderBit = 0x00000800,
    TopOfPipeBit = 0x00000001,
    FragmentShaderBit = 0x00000080,
    EarlyFragmentTestsBit = 0x00000100,
    LateFragmentTestsBit = 0x00000200,
    ColorAttachmentOutputBit = 0x00000400,
    TransferBit = 0x00001000,
    BottomOfPipeBit = 0x00002000,
    HostBit = 0x00004000,
}

[Flags]
public enum SampleCountFlags : uint
{
    Count1Bit = 0x00000001,
    Count2Bit = 0x00000002,
    Count4Bit = 0x00000004,
    Count8Bit = 0x00000008,
}

[Flags]
public enum ShaderStageFlags : uint
{
    ComputeBit = 0x00000020,
    VertexBit = 0x00000001,
    FragmentBit = 0x00000010,
}

[Flags]
public enum CommandPoolCreateFlags : uint
{
    TransientBit = 0x00000001,
    ResetCommandBufferBit = 0x00000002,
}

[Flags]
public enum DeviceQueueCreateFlags : uint
{
    None = 0,
}

public enum AttachmentLoadOp : int
{
    Load = 0,
    Clear = 1,
    DontCare = 2,
}

public enum AttachmentStoreOp : int
{
    Store = 0,
    DontCare = 1,
}

public enum BlendFactor : int
{
    Zero = 0,
    One = 1,
    SrcAlpha = 6,
    OneMinusSrcAlpha = 7,
    ConstantAlpha = 12,
    OneMinusConstantAlpha = 13,
    Src1Color = 15,
    OneMinusSrc1Color = 16,
    Src1Alpha = 17,
    OneMinusSrc1Alpha = 18,
}

public enum BlendOp : int
{
    Add = 0,
}

public enum ColorSpaceKHR : int
{
    PaceSrgbNonlinearKhr = 0,
}

public enum CommandBufferLevel : int
{
    Primary = 0,
    Secondary = 1,
}

[Flags]
public enum CommandBufferUsageFlags : uint
{
    OneTimeSubmitBit = 0x00000001,
    RenderPassContinueBit = 0x00000002,
    SimultaneousUseBit = 0x00000004,
}

public enum CompareOp : int
{
    LessOrEqual = 3,
    Always = 7,
}

public enum ComponentSwizzle : int
{
    Identity = 0,
    One = 2,
    Red = 3,
    Green = 4,
}

[Flags]
public enum CullModeFlags : uint
{
    None = 0,
}

[Flags]
public enum DebugUtilsMessageSeverityFlagsEXT : uint
{
    WarningBitExt = 0x00000100,
    ErrorBitExt = 0x00001000,
}

[Flags]
public enum DebugUtilsMessageTypeFlagsEXT : uint
{
    GeneralBitExt = 0x00000001,
    ValidationBitExt = 0x00000002,
    PerformanceBitExt = 0x00000004,
}

public enum DescriptorType : int
{
    Sampler = 0,
    CombinedImageSampler = 1,
    SampledImage = 2,
    StorageImage = 3,
    UniformTexelBuffer = 4,
    StorageTexelBuffer = 5,
    UniformBuffer = 6,
    StorageBuffer = 7,
    UniformBufferDynamic = 8,
    StorageBufferDynamic = 9,
    InputAttachment = 10,
}

public enum DynamicState : int
{
    Viewport = 0,
    Scissor = 1,
    BlendConstants = 7,
}

public enum Filter : int
{
    Nearest = 0,
    Linear = 1,
}

public enum Format : int
{
    Undefined = 0,
    D32Sfloat = 126,
    R16Sfloat = 76,
    R16G16B16A16Sfloat = 97,
    R32Uint = 98,
    R32Sfloat = 100,
    R32G32Sfloat = 103,
    R32G32B32Sfloat = 106,
    R32G32B32A32Sfloat = 109,
    R8Unorm = 9,
    R8G8Unorm = 16,
    R8G8B8A8Unorm = 37,
    R8G8B8A8Snorm = 38,
    R8G8B8A8Srgb = 43,
    B8G8R8A8Unorm = 44,
    B8G8R8A8Srgb = 50,
    Bc1RgbUnormBlock = 131,
    Bc1RgbSrgbBlock = 132,
    Bc5UnormBlock = 141,
    Bc7UnormBlock = 145,
    Bc7SrgbBlock = 146,
    Etc2RgbUnormBlock = 147,
    Etc2RgbSrgbBlock = 148,
    Etc2RgbaUnormBlock = 151,
    Etc2RgbaSrgbBlock = 152,
    EacR11G11UnormBlock = 155,
    Astc4x4UnormBlock = 157,
    Astc4x4SrgbBlock = 158,
}

public enum FrontFace : int
{
    CounterClockwise = 1,
}

public enum ImageLayout : int
{
    Undefined = 0,
    ColorAttachmentOptimal = 2,
    DepthStencilAttachmentOptimal = 3,
    ShaderReadOnlyOptimal = 5,
    TransferSrcOptimal = 6,
    TransferDstOptimal = 7,
    PresentSrcKhr = 1000001002,
}

public enum ImageTiling : int
{
    Optimal = 0,
}

public enum ImageType : int
{
    Type2D = 1,
    Type3D = 2,
}

public enum ImageViewType : int
{
    Type2D = 1,
    Type3D = 2,
}

public enum IndexType : int
{
    Uint16 = 0,
    Uint32 = 1,
}

public enum LogicOp : int
{
    Copy = 3,
}

public enum PhysicalDeviceType : int
{
    Other = 0,
    IntegratedGpu = 1,
    DiscreteGpu = 2,
    VirtualGpu = 3,
    Cpu = 4,
}

public enum PipelineBindPoint : int
{
    Graphics = 0,
    Compute = 1,
}

public enum PolygonMode : int
{
    Fill = 0,
}

public enum PresentModeKHR : int
{
    ImmediateKhr = 0,
    MailboxKhr = 1,
    FifoKhr = 2,
    FifoRelaxedKhr = 3,
}

[Flags]
public enum PipelineStatisticFlags : uint
{
    None = 0,
}

public enum PrimitiveTopology : int
{
    TriangleList = 3,
}

[Flags]
public enum QueryPoolCreateFlags : uint
{
    None = 0,
}

[Flags]
public enum QueryResultFlags : uint
{
    Result64Bit = 0x00000001,
    WaitBit = 0x00000002,
    WithAvailabilityBit = 0x00000004,
    PartialBit = 0x00000008,
}

public enum QueryType : int
{
    Occlusion = 0,
    PipelineStatistics = 1,
    Timestamp = 2,
}

public enum SamplerAddressMode : int
{
    Repeat = 0,
    ClampToEdge = 2,
}

public enum SamplerMipmapMode : int
{
    Nearest = 0,
    Linear = 1,
}

public enum SharingMode : int
{
    Exclusive = 0,
    Concurrent = 1,
}

public enum VertexInputRate : int
{
    Vertex = 0,
    Instance = 1,
}

[Flags]
public enum SurfaceTransformFlagsKHR : uint
{
    IdentityBitKhr = 0x00000001,
}

[Flags]
public enum MemoryHeapFlags : uint
{
    DeviceLocalBit = 0x00000001,
}
