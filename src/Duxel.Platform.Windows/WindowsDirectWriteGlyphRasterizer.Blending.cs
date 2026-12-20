using System.Numerics;
using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformTextBackend : IPlatformTextBlendBackend
{
    PlatformTextBlendSettings IPlatformTextBlendBackend.GetTextBlendSettings()
        => WindowsDirectWriteGlyphRasterizer.GetTextBlendSettings();
}

internal sealed partial class WindowsDirectWriteGlyphRasterizer
{
    internal static unsafe PlatformTextBlendSettings GetTextBlendSettings()
    {
        lock (Sync)
        {
            if (_factory == 0 && !TryCreateFactory(out _factory))
                throw new InvalidOperationException("Cannot create the DirectWrite factory for text rendering.");

            nint parameters = 0;
            var factory = *(void***)_factory;
            // IDWriteFactory::CreateRenderingParams uses the system defaults.
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<nint, nint*, int>)factory[10])(_factory, &parameters));
            try
            {
                var methods = *(void***)parameters;
                float gamma = ((delegate* unmanaged[Stdcall]<nint, float>)methods[3])(parameters);
                float contrast = ((delegate* unmanaged[Stdcall]<nint, float>)methods[4])(parameters);
                float level = ((delegate* unmanaged[Stdcall]<nint, float>)methods[5])(parameters);
                int geometry = ((delegate* unmanaged[Stdcall]<nint, int>)methods[6])(parameters);
                return new(gamma, EncodedGammaRatios(gamma), contrast, geometry == 0 ? 0 : level, Bgr: geometry == 2);
            }
            finally
            {
                Release(parameters);
            }
        }
    }

    // Encoded UNORM targets. Coefficients for gamma 1.0 through 2.2 derived from
    // Microsoft Terminal's dwrite_helpers.cpp (MIT, see ThirdPartyNotices).
    internal static Vector4 EncodedGammaRatios(float gamma)
    {
        Vector4 ratios = (int)(gamma * 10 + .5f) switch
        {
            <= 10 => default,
            11 => new(.0166f, -.0807f, .2227f, -.0751f),
            12 => new(.0350f, -.1760f, .4325f, -.1370f),
            13 => new(.0543f, -.2821f, .6302f, -.1876f),
            14 => new(.0739f, -.3963f, .8167f, -.2287f),
            15 => new(.0933f, -.5161f, .9926f, -.2616f),
            16 => new(.1121f, -.6395f, 1.1588f, -.2877f),
            17 => new(.1300f, -.7649f, 1.3159f, -.3080f),
            18 => new(.1469f, -.8911f, 1.4644f, -.3234f),
            19 => new(.1627f, -1.0170f, 1.6051f, -.3347f),
            20 => new(.1773f, -1.1420f, 1.7385f, -.3426f),
            21 => new(.1908f, -1.2652f, 1.8650f, -.3476f),
            _ => new(.2031f, -1.3864f, 1.9851f, -.3501f)
        };
        const float scale = 256f / 255f;
        return ratios * new Vector4(scale * scale, scale, scale * scale, scale);
    }
}
