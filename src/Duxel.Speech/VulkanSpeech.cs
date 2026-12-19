using Duxel.Vulkan;

namespace Duxel.Speech;

internal sealed unsafe partial class VulkanSpeech
{
    private const PipelineStageFlags Compute = PipelineStageFlags.ComputeShaderBit;
    private const PipelineStageFlags Copy = PipelineStageFlags.TransferBit;
    private const AccessFlags ShaderAccess = AccessFlags.ShaderReadBit | AccessFlags.ShaderWriteBit;

    private void Begin(CommandBuffer cmd)
    {
        CommandBufferBeginInfo info = new() { SType = StructureType.CommandBufferBeginInfo };
        Check(_vk.BeginCommandBuffer(cmd, &info));
    }

    private void Barrier(CommandBuffer cmd, PipelineStageFlags src, AccessFlags before,
        PipelineStageFlags dst, AccessFlags after)
    {
        MemoryBarrier barrier = new() { SType = StructureType.MemoryBarrier, SrcAccessMask = before, DstAccessMask = after };
        _vk.CmdPipelineBarrier(cmd, src, dst, 0, 1, &barrier, 0, null, 0, null);
    }

    private void Submit(CommandBuffer cmd)
    {
        Fence fence = _fence;
        Check(_vk.ResetFences(_device, 1, &fence));
        SubmitInfo info = new() { SType = StructureType.SubmitInfo, CommandBufferCount = 1, PCommandBuffers = &cmd };
        Check(_vk.QueueSubmit(_queue, 1, &info, fence));
        // No CPU polling while the device is busy.
        Check(_vk.WaitForFences(_device, 1, &fence, true, ulong.MaxValue));
    }

    private void Record(CommandBuffer cmd, ReadOnlySpan<int> instructions, ref uint offset)
    {
        DescriptorSet set = _set;
        int previous = -1;
        while (!instructions.IsEmpty)
        {
            var op = instructions[..MoonshinePlan.CommandWords];
            if (offset + Stride > _constants.Bytes) throw new InvalidDataException("Speech command capacity exceeded.");
            op.CopyTo(new Span<int>((byte*)_constants.Mapped + offset, op.Length));
            if (previous != op[0])
                _vk.CmdBindPipeline(cmd, PipelineBindPoint.Compute, _pipelines[previous = op[0]]);
            uint dynamicOffset = offset;
            _vk.CmdBindDescriptorSets(cmd, PipelineBindPoint.Compute, _layout, 0, 1, &set, 1, &dynamicOffset);
            _vk.CmdDispatch(cmd, (uint)op[1], (uint)op[2], 1);
            Barrier(cmd, Compute, AccessFlags.ShaderWriteBit, Compute, ShaderAccess);
            instructions = instructions[op.Length..];
            offset += Stride;
        }
    }

    internal float[] Run(MoonshinePlan plan, ReadOnlySpan<short> pcm, CancellationToken cancel)
    {
        ObjectDisposedException.ThrowIf(_device.Handle == 0, this);
        if (plan.MemoryWords * 4 > _heap.Bytes || pcm.Length > MoonshineTiny.MaxSamples)
            throw new InvalidDataException("Speech buffer capacity exceeded.");
        cancel.ThrowIfCancellationRequested();
        const int start = MoonshinePlan.Audio;
        var input = new Span<float>(_transfer.Mapped, start + pcm.Length + 1);
        input[..start].Clear();
        input[0] = 1;
        for (int i = 0; i < pcm.Length; ++i) input[start+i] = pcm[i] * (1f / 32768);
        input[^1] = 0;
        try
        {
            Check(_vk.ResetCommandPool(_device, _pool, 0));
            uint offset = 0;
            Begin(_encode);
            BufferCopy upload = new() { Size = (nuint)input.Length * 4 };
            _vk.CmdCopyBuffer(_encode, _transfer.Buffer, _heap.Buffer, 1, &upload);
            Barrier(_encode, Copy, AccessFlags.TransferWriteBit, Compute, ShaderAccess);
            Record(_encode, plan.Encoder, ref offset);
            Check(_vk.EndCommandBuffer(_encode));

            // Record the entire decoder once per clip. The token position and
            // all attention caches remain on the GPU between submissions.
            Begin(_decode);
            Record(_decode, plan.Decoder, ref offset);
            Barrier(_decode, Compute, AccessFlags.ShaderWriteBit, Copy, AccessFlags.TransferReadBit);
            BufferCopy result = new() { Size = 12 };
            _vk.CmdCopyBuffer(_decode, _heap.Buffer, _transfer.Buffer, 1, &result);
            Barrier(_decode, Copy, AccessFlags.TransferWriteBit, PipelineStageFlags.HostBit, AccessFlags.HostReadBit);
            Check(_vk.EndCommandBuffer(_decode));

            Submit(_encode);
            float[] pairs = new float[plan.Limit * 2];
            for (int i = 0; i < plan.Limit; ++i)
            {
                cancel.ThrowIfCancellationRequested();
                Submit(_decode);
                pairs[i*2] = input[0];
                pairs[i*2+1] = input[2];
                if (input[0] == 2) return pairs[..((i+1)*2)];
            }
            return pairs;
        }
        finally { input.Clear(); }
    }
}
