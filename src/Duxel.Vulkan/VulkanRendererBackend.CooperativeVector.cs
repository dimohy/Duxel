using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private const string VectorExtension = "VK_NV_cooperative_vector";
    private bool _cooperativeVector;
    partial void SelectValidationCooperativeVector(ref bool enabled);

    // All-FP16 multiplication with FP16 bias and result is a required combination
    // of VK_NV_cooperative_vector. Stage support and vector lengths are device-specific.
    private bool SupportsVectorDecoder()
    {
        if (!Environment.Is64BitProcess || !_vk.IsDeviceExtensionPresent(_physicalDevice, VectorExtension)) return false;
        var model = new PhysicalDeviceVulkanMemoryModelFeatures { SType = StructureType.PhysicalDeviceVulkanMemoryModelFeatures };
        var half = new PhysicalDeviceShaderFloat16Int8Features
        {
            SType = StructureType.PhysicalDeviceShaderFloat16Int8Features, PNext = &model
        };
        var vector = new PhysicalDeviceCooperativeVectorFeaturesNV
        {
            SType = StructureType.PhysicalDeviceCooperativeVectorFeaturesNV, PNext = &half
        };
        var features = new PhysicalDeviceFeatures2 { SType = StructureType.PhysicalDeviceFeatures2, PNext = &vector };
        _vk.GetPhysicalDeviceFeatures2(_physicalDevice, &features);
        if (vector.CooperativeVector == 0 || half.ShaderFloat16 == 0 || model.VulkanMemoryModel == 0
            || model.VulkanMemoryModelDeviceScope == 0 || features.Features.TextureCompressionBC == 0) return false;
        var limits = new PhysicalDeviceCooperativeVectorPropertiesNV
        {
            SType = StructureType.PhysicalDeviceCooperativeVectorPropertiesNV
        };
        var properties = new PhysicalDeviceProperties2 { SType = StructureType.PhysicalDeviceProperties2, PNext = &limits };
        _vk.GetPhysicalDeviceProperties2(_physicalDevice, &properties);
        return limits.MaxCooperativeVectorComponents >= 32
            && (limits.CooperativeVectorSupportedStages & ShaderStageFlags.FragmentBit) != 0;
    }

    private bool UseVectorDecoder(UiTsncDecoder model) => _cooperativeVector && model.HalfRelu;

    // Biases and the ReLU zero vector precede three 64-byte-aligned native matrices.
    // The driver owns their layout. Never persist these bytes in the shared cache.
    private MeshBuffer UploadVectorModel(UiTsncDecoder model, out uint secondOffset, out uint lastOffset)
    {
        var convert = (delegate* unmanaged<Device, ConvertCooperativeVectorMatrixInfoNV*, Result>)
            _vk.GetDeviceProcAddr(_device, "vkConvertCooperativeVectorMatrixNV");
        if (convert == null) throw new InvalidOperationException("Missing cooperative vector conversion.");
        int h = model.Width;
        const int align = 64;
        const uint float16 = 0, columnMajor = 1, inferenceOptimal = 2;
        int total = (3 * h + 16) * 2; // First matrix starts at 8 * h for both supported widths.
        int* starts = stackalloc int[3];
        nuint* sizes = stackalloc nuint[3];
        var layers = stackalloc ConvertCooperativeVectorMatrixInfoNV[3];
        for (int i = 0; i < 3; i++)
        {
            int rows = i == 2 ? 9 : h, columns = i == 0 ? 12 : h;
            int stride = (rows + 1) * sizeof(ushort);
            layers[i] = new()
            {
                SType = StructureType.ConvertCooperativeVectorMatrixInfoNV,
                SrcSize = (nuint)(stride * columns), DstSize = sizes + i,
                Rows = (uint)rows, Columns = (uint)columns,
                SrcComponent = float16, DstComponent = float16,
                SrcLayout = columnMajor, SrcStride = (nuint)stride, DstLayout = inferenceOptimal
            };
            sizes[i] = 0;
            Check(convert(_device, layers + i));
            starts[i] = checked((total + align - 1) & -align);
            total = checked(starts[i] + (int)sizes[i]);
        }
        secondOffset = (uint)starts[1];
        lastOffset = (uint)starts[2];
        var buffer = AllocateMeshBuffer(checked(total + align - 1));
        try
        {
            int skip = (int)(unchecked(0UL - buffer.Address) & (align - 1));
            buffer.Address += (uint)skip;
            var dst = (byte*)buffer.Data + skip;
            new Span<byte>(dst, total).Clear();
            var input = stackalloc Half[32 * 33];
            new Span<Half>(input, 32 * 33).Clear();
            int src = 0;
            for (int i = 0; i < 3; i++)
            {
                int rows = (int)layers[i].Rows, stride = i == 2 ? 12 : h;
                for (int col = 0; col < layers[i].Columns; col++, src += stride)
                    for (int j = 0; j < rows; j++) input[col * (rows + 1) + j] = (Half)model.Weights[src + j];
                layers[i].Source = input;
                layers[i].Destination = dst + starts[i];
                Check(convert(_device, layers + i));
                var bias = (Half*)dst + i * h;
                for (int j = 0; j < rows; j++) bias[j] = (Half)model.Weights[src + j];
                src += stride;
            }
            _meshGeometryBytes += (ulong)total;
            return buffer;
        }
        catch
        {
            ReleaseMeshBuffer(buffer, false);
            throw;
        }
    }
}
