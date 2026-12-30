using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    // Mesh shaders use their own camera. Borrow the layer transform range for the addresses of the
    // view and the joints and for these constants, so every lane sees the same slots and decoder address.
    [StructLayout(LayoutKind.Sequential)]
    private struct MaterialBinding
    {
        public uint Second, Third, Fourth, Activation;
        public ulong Model;
        public uint SecondOffset, LastOffset;
    }

    private readonly Pipeline[] _materialPipelines = new Pipeline[40];
    private struct ResidentModel
    {
        public MeshBuffer Buffer;
        public long LastUse;
        public uint SecondOffset, LastOffset;
    }

    private readonly Dictionary<UiTsncDecoder, ResidentModel> _models = [];

    private int MaterialIndex(UiMeshMaterial material) => material.Decoder is not { } model
        ? 0 : (model.Width == 16 ? 1 : 2) + (UseVectorDecoder(model) ? 2 : 0);

    private Pipeline SelectMeshPipeline(UiMeshBatch batch, bool solid, bool light)
    {
        bool skinned = !batch.Joints.IsEmpty;
        if (batch.Material is not { } material) return GetMeshPipeline(solid, skinned, light);
        int decoder = MaterialIndex(material), index = decoder + (solid ? 5 : 0) + (skinned ? 10 : 0) + (light ? 20 : 0);
        if (_materialPipelines[index].Handle == 0)
        {
            var fragment = decoder switch
            {
                0 => light ? Spirv.MeshMapsLightFrag : Spirv.MeshMapsFrag,
                1 => light ? Spirv.MeshTsnc16LightFrag : Spirv.MeshTsnc16Frag,
                2 => light ? Spirv.MeshTsnc32LightFrag : Spirv.MeshTsnc32Frag,
                3 => light ? Spirv.MeshTsnc16NvLightFrag : Spirv.MeshTsnc16NvFrag,
                _ => light ? Spirv.MeshTsnc32NvLightFrag : Spirv.MeshTsnc32NvFrag
            };
            fixed (Pipeline* target = &_materialPipelines[index])
                CreateCustomDepthPipeline(Spirv.MeshVert, fragment, target, DepthPass.Mesh, solid, skinned);
        }
        return _materialPipelines[index];
    }

    private void PrepareMaterial(UiMeshMaterial material)
    {
        if (material.Decoder is not { } model) return;
        if (!_models.TryGetValue(model, out var cached))
        {
            if (UseVectorDecoder(model))
                cached.Buffer = UploadVectorModel(model, out cached.SecondOffset, out cached.LastOffset);
            else
            {
                cached.Buffer = AllocateMeshBuffer(model.ModelBytes);
                model.Weights.AsSpan().CopyTo(new Span<float>(cached.Buffer.Data, model.Weights.Length));
                _meshGeometryBytes += (ulong)model.ModelBytes;
            }
        }
        cached.LastUse = _meshFrameId;
        _models[model] = cached;
    }

    private const ShaderStageFlags MeshStages = ShaderStageFlags.VertexBit | ShaderStageFlags.FragmentBit;
    private const uint MeshViewPushOffset = 80;

    private void PushMaterial(CommandBuffer cb, UiMeshMaterial material)
    {
        var binding = BindMaterial(material);
        _vk.CmdPushConstants(cb, _pipelineLayout, MeshStages, 48, (uint)sizeof(MaterialBinding), &binding);
    }

    private MaterialBinding BindMaterial(UiMeshMaterial material)
    {
        var model = material.Decoder;
        uint Slot(UiTextureId id)
        {
            if (!_textures.TryGetValue(id, out var resource))
                throw new InvalidOperationException($"Missing mesh material texture {id.Value}.");
            if (model != null && resource.Format != Format.Bc1RgbUnormBlock)
                throw new InvalidOperationException("TSNC requires four linear BC1 surfaces.");
            return resource.SlotIndex;
        }
        _ = Slot(material.PrimaryTexture);
        var resident = model == null ? default : _models[model];
        return new()
        {
            Second = Slot(material.Second),
            Third = Slot(material.Third),
            Fourth = material.Fourth == default ? 0 : Slot(material.Fourth),
            Activation = model == null ? (material.Fourth == default ? 0u : 1u) : (uint)model.Activation,
            Model = resident.Buffer.Address,
            SecondOffset = resident.SecondOffset,
            LastOffset = resident.LastOffset
        };
    }

    private void TrimModels()
    {
        if (_models.Count == 0 || _meshFrameId % 30 != 0) return;
        foreach (var (model, resident) in _models)
        {
            if (_meshFrameId - resident.LastUse <= 120) continue;
            ReleaseMeshBuffer(resident.Buffer, true);
            _models.Remove(model);
        }
    }

    private void DestroyMaterials()
    {
        foreach (var resident in _models.Values) ReleaseMeshBuffer(resident.Buffer, false);
        _models.Clear();
        DestroyPipelines(_materialPipelines);
    }
}
