using System.Numerics;
using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ShaderBrushPush
    {
        public ulong Pixels;
        public uint Width, Height;
        public Vector4 LogicalAndFullPixelSize, Inverse, TranslationAndPixelOrigin;
        public Vector4 First, Second, Third;
    }

    private readonly record struct ShaderBrushOutput(ShaderBrushPush Push, Pipeline Pipeline, VectorBuffer Storage);
    private readonly Dictionary<UiShaderBrushProgram, Pipeline> _shaderBrushPipelines = [];
    private readonly Dictionary<UiTextureId, ShaderBrushOutput> _pendingShaderBrushes = [];
    private PipelineLayout _shaderBrushLayout;

    private void RegisterShaderBrush(UiTextureUpdate update)
    {
        var source = update.ShaderBrush ?? throw new ArgumentException("Shader rendering requires a brush dispatch.");
        if (update.Format != UiTextureFormat.Rgba8Unorm || !update.RgbaPixels.IsEmpty || update.Width <= 0 || update.Height <= 0
            || (long)update.Width * update.Height > 16 * 1024 * 1024)
            throw new ArgumentException("Shader rendering requires a bounded RGBA8 output with no CPU pixels.");
        if (_textures.ContainsKey(update.TextureId) || _paintGroupOutputs.ContainsKey(update.TextureId))
            throw new ArgumentException("Shader brush outputs require an unoccupied texture identity.");
        update.VectorCamera?.Validate();

        var pipeline = GetShaderBrushPipeline(source.Program);
        var size = update.VectorCamera?.FullPixelSize ?? new(update.Width, update.Height);
        var origin = update.VectorCamera?.PixelOrigin ?? default;
        var inverse = source.Inverse;
        var storage = AllocateVectorBuffer(checked((nuint)update.Width * (nuint)update.Height * 4));
        Image image = default;
        DeviceMemory memory = default;
        ImageView view = default;
        TextureResource? resource = null;
        try
        {
            var bytes = CreateImage(update.Width, update.Height, Format.R8G8B8A8Unorm, ImageTiling.Optimal,
                ImageUsageFlags.SampledBit | ImageUsageFlags.TransferDstBit, MemoryPropertyFlags.DeviceLocalBit,
                out image, out memory);
            view = CreateImageView(image, Format.R8G8B8A8Unorm);
            var slot = AllocateBindlessTextureSlot(view, false);
            resource = new(image, memory, view, slot, update.Width, update.Height, Format.R8G8B8A8Unorm, allocationBytes: bytes);
            var push = new ShaderBrushPush
            {
                Pixels = storage.Address,
                Width = (uint)update.Width,
                Height = (uint)update.Height,
                LogicalAndFullPixelSize = new(source.LogicalSize.X, source.LogicalSize.Y, size.X, size.Y),
                Inverse = new(inverse.M11, inverse.M12, inverse.M21, inverse.M22),
                TranslationAndPixelOrigin = new(inverse.M31, inverse.M32, origin.X, origin.Y),
                First = source.Parameters.First,
                Second = source.Parameters.Second,
                Third = source.Parameters.Third
            };
            _textures.Add(update.TextureId, resource.Value);
            _pendingShaderBrushes.Add(update.TextureId, new(push, pipeline, storage));
            _colorImageTextures.Add(update.TextureId);
            _paintTextureRevisions[update.TextureId] = ++_paintTextureRevision;
        }
        catch
        {
            _textures.Remove(update.TextureId);
            _pendingShaderBrushes.Remove(update.TextureId);
            _colorImageTextures.Remove(update.TextureId);
            _paintTextureRevisions.Remove(update.TextureId);
            RetireVectorBuffer(storage);
            if (resource is { } texture)
                DestroyTextureResource(texture);
            else
            {
                if (view.Handle != 0) _vk.DestroyImageView(_device, view, null);
                if (image.Handle != 0) _vk.DestroyImage(_device, image, null);
                if (memory.Handle != 0) _vk.FreeMemory(_device, memory, null);
            }
            throw;
        }
    }

    private Pipeline GetShaderBrushPipeline(UiShaderBrushProgram program)
    {
        if (_shaderBrushPipelines.TryGetValue(program, out var cached)) return cached;
        if (_shaderBrushLayout.Handle == 0)
        {
            RequireGraphicsComputeQueue("Shader brush rendering");
            if (sizeof(ShaderBrushPush) != 112)
                throw new InvalidOperationException("GPU_SHADER_BRUSH_ABI_MISMATCH");
            var range = new PushConstantRange { StageFlags = ShaderStageFlags.ComputeBit, Size = (uint)sizeof(ShaderBrushPush) };
            var info = new PipelineLayoutCreateInfo { SType = StructureType.PipelineLayoutCreateInfo, PushConstantRangeCount = 1, PPushConstantRanges = &range };
            PipelineLayout layout;
            Check(_vk.CreatePipelineLayout(_device, &info, null, &layout));
            _shaderBrushLayout = layout;
        }
        var module = CreateShaderModule(program.Code);
        var entry = VulkanMarshaling.StringToPtr("main");
        try
        {
            var info = new ComputePipelineCreateInfo
            {
                SType = StructureType.ComputePipelineCreateInfo,
                Layout = _shaderBrushLayout,
                BasePipelineIndex = -1,
                Stage = new() { SType = StructureType.PipelineShaderStageCreateInfo, Stage = ShaderStageFlags.ComputeBit, Module = module, PName = entry }
            };
            Pipeline pipeline;
            Check(_vk.CreateComputePipelines(_device, _pipelineCache, 1, &info, null, &pipeline));
            _shaderBrushPipelines.Add(program, pipeline);
            return pipeline;
        }
        finally { VulkanMarshaling.Free((nint)entry); _vk.DestroyShaderModule(_device, module, null); }
    }

    private void RecordShaderBrushes(CommandBuffer command)
    {
        uint copies = 0;
        foreach (var (id, output) in _pendingShaderBrushes)
        {
            var push = output.Push;
            _vk.CmdBindPipeline(command, PipelineBindPoint.Compute, output.Pipeline);
            _vk.CmdPushConstants(command, _shaderBrushLayout, ShaderStageFlags.ComputeBit, 0, (uint)sizeof(ShaderBrushPush), &push);
            _vk.CmdDispatch(command, (push.Width + 7) / 8, (push.Height + 7) / 8, 1);
            CopyComputedPixels(command, output.Storage, _textures[id], default, ref copies);
            RetireVectorBuffer(output.Storage);
        }
        _pendingShaderBrushes.Clear();
    }

    private void ForgetShaderBrush(UiTextureId id)
    {
        if (_pendingShaderBrushes.Remove(id, out var output))
            RetireVectorBuffer(output.Storage);
    }

    private void DestroyShaderBrushes()
    {
        foreach (var output in _pendingShaderBrushes.Values)
            DestroyBufferResource(new(output.Storage.Buffer, output.Storage.Memory));
        _pendingShaderBrushes.Clear();
        foreach (var pipeline in _shaderBrushPipelines.Values)
            _vk.DestroyPipeline(_device, pipeline, null);
        _shaderBrushPipelines.Clear();
        if (_shaderBrushLayout.Handle != 0)
            _vk.DestroyPipelineLayout(_device, _shaderBrushLayout, null);
    }
}
