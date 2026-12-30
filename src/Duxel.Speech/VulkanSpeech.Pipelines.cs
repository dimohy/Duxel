using Duxel.Vulkan;

namespace Duxel.Speech;

internal sealed unsafe partial class VulkanSpeech
{
    private readonly Pipeline[] _pipelines = new Pipeline[(int)MoonshinePlan.Op.Choose + 1];
    private PipelineLayout _layout;
    private DescriptorSetLayout _bindings;
    private DescriptorPool _descriptors;
    private DescriptorSet _set;
    // Core Vulkan and WebGPU both guarantee an alignment requirement of at most 256.
    private const uint Stride = 256;

    private void Initialize(ReadOnlySpan<byte> weights)
    {
        var max = new MoonshinePlan(MoonshineTiny.MaxSamples, SpeechLanguage.Korean);
        Allocate(ref _weights, weights.Length, BufferUsageFlags.StorageBuffer | BufferUsageFlags.TransferDstBit);
        Allocate(ref _heap, max.MemoryWords * 4, BufferUsageFlags.StorageBuffer | BufferUsageFlags.TransferDstBit |
            BufferUsageFlags.TransferSrcBit);
        Allocate(ref _constants, checked((int)Stride * (max.Encoder.Length + max.Decoder.Length) / MoonshinePlan.CommandWords),
            BufferUsageFlags.UniformBuffer, true);
        Allocate(ref _transfer, weights.Length, BufferUsageFlags.TransferSrcBit, true);
        weights.CopyTo(new Span<byte>(_transfer.Mapped, weights.Length));
        Begin(_encode);
        BufferCopy copy = new() { Size = (nuint)weights.Length };
        _vk.CmdCopyBuffer(_encode, _transfer.Buffer, _weights.Buffer, 1, &copy);
        Barrier(_encode, PipelineStageFlags.TransferBit, AccessFlags.TransferWriteBit,
            PipelineStageFlags.ComputeShaderBit, AccessFlags.ShaderReadBit);
        Check(_vk.EndCommandBuffer(_encode));
        Submit(_encode);
        Free(ref _transfer);
        Allocate(ref _transfer, (MoonshineTiny.MaxSamples + MoonshinePlan.Audio + 1) * 4,
            BufferUsageFlags.TransferSrcBit | BufferUsageFlags.TransferDstBit, true);
        CreateBindings();
        for (int i = 0; i < _pipelines.Length; ++i) _pipelines[i] = Compile(Kernel((MoonshinePlan.Op)i));
    }

    private void CreateBindings()
    {
        DescriptorSetLayoutBinding* items = stackalloc DescriptorSetLayoutBinding[3];
        for (uint i = 0; i < 3; i++)
            items[i] = new() { Binding = i, DescriptorCount = 1, StageFlags = ShaderStageFlags.ComputeBit,
                DescriptorType = i == 2 ? DescriptorType.UniformBufferDynamic : DescriptorType.StorageBuffer };
        DescriptorSetLayoutCreateInfo info = new() { SType = StructureType.DescriptorSetLayoutCreateInfo,
            BindingCount = 3, PBindings = items };
        DescriptorSetLayout bindings;
        Check(_vk.CreateDescriptorSetLayout(_device, &info, null, &bindings));
        _bindings = bindings;
        PipelineLayoutCreateInfo layoutInfo = new() { SType = StructureType.PipelineLayoutCreateInfo,
            SetLayoutCount = 1, PSetLayouts = &bindings };
        PipelineLayout layout;
        Check(_vk.CreatePipelineLayout(_device, &layoutInfo, null, &layout));
        _layout = layout;
        DescriptorPoolSize* sizes = stackalloc DescriptorPoolSize[]
        {
            new(DescriptorType.StorageBuffer, 2), new(DescriptorType.UniformBufferDynamic, 1)
        };
        DescriptorPoolCreateInfo poolInfo = new() { SType = StructureType.DescriptorPoolCreateInfo, MaxSets = 1,
            PoolSizeCount = 2, PPoolSizes = sizes };
        DescriptorPool pool;
        Check(_vk.CreateDescriptorPool(_device, &poolInfo, null, &pool));
        _descriptors = pool;
        DescriptorSetAllocateInfo allocate = new() { SType = StructureType.DescriptorSetAllocateInfo, DescriptorPool = pool,
            DescriptorSetCount = 1, PSetLayouts = &bindings };
        DescriptorSet set;
        Check(_vk.AllocateDescriptorSets(_device, &allocate, &set));
        _set = set;
        DescriptorBufferInfo* buffers = stackalloc DescriptorBufferInfo[]
        {
            new() { Buffer = _weights.Buffer, Range = (ulong)_weights.Bytes },
            new() { Buffer = _heap.Buffer, Range = (ulong)_heap.Bytes },
            new() { Buffer = _constants.Buffer, Range = MoonshinePlan.CommandWords * 4 }
        };
        WriteDescriptorSet* writes = stackalloc WriteDescriptorSet[3];
        for (uint i = 0; i < 3; i++)
            writes[i] = new() { SType = StructureType.WriteDescriptorSet, DstSet = set, DstBinding = i,
                DescriptorCount = 1, DescriptorType = items[i].DescriptorType, PBufferInfo = buffers + i };
        _vk.UpdateDescriptorSets(_device, 3, writes, 0, null);
    }

    internal static ReadOnlySpan<byte> Kernel(MoonshinePlan.Op op) => op switch
    {
        MoonshinePlan.Op.Multiply => Spirv.Multiply,
        MoonshinePlan.Op.Vector => Spirv.VectorProduct,
        MoonshinePlan.Op.GroupStats => Spirv.GroupStats,
        MoonshinePlan.Op.Normalize => Spirv.LayerNorm,
        MoonshinePlan.Op.Rotate => Spirv.RotatePair,
        MoonshinePlan.Op.Attend => Spirv.Attend,
        MoonshinePlan.Op.Gate => Spirv.GateValue,
        MoonshinePlan.Op.Embed => Spirv.EmbedToken,
        MoonshinePlan.Op.Score => Spirv.ScoreBlock,
        MoonshinePlan.Op.Choose => Spirv.ChooseToken,
        _ => throw new ArgumentOutOfRangeException(nameof(op))
    };

    private Pipeline Compile(ReadOnlySpan<byte> bytes)
    {
        fixed (byte* data = bytes)
        fixed (byte* main = "main\0"u8)
        {
            ShaderModuleCreateInfo shader = new() { SType = StructureType.ShaderModuleCreateInfo,
                CodeSize = (nuint)bytes.Length, PCode = (uint*)data };
            ShaderModule module;
            Check(_vk.CreateShaderModule(_device, &shader, null, &module));
            try
            {
                ComputePipelineCreateInfo info = new() { SType = StructureType.ComputePipelineCreateInfo, Layout = _layout,
                    Stage = new() { SType = StructureType.PipelineShaderStageCreateInfo, Stage = ShaderStageFlags.ComputeBit,
                        Module = module, PName = main }, BasePipelineIndex = -1 };
                Pipeline pipeline;
                Check(_vk.CreateComputePipelines(_device, default, 1, &info, null, &pipeline));
                return pipeline;
            }
            finally { _vk.DestroyShaderModule(_device, module, null); }
        }
    }
}
