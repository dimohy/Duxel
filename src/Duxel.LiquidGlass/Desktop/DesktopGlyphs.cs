using Duxel.Core;

namespace Duxel.LiquidGlass;

// Small marks share a straight-alpha mask, rasterized from continuous paths.
// Quantize only the scale of the cached atlas, never the layout coordinates.
internal static class DesktopGlyphs
{
    internal enum Shape { Check, Dot, Search, Chevrons, Expand, Increment, Decrement }
    private const int Side = 16, Pitch = 20;
    private static readonly UiImageSource?[] Atlases = new UiImageSource?[4];

    internal static void Draw(UiControlContext c, Shape shape, UiRect box, UiColor color)
    {
        var ui = c.Immediate;
        if (!c.IsPresentationPass || !ui.IsRectVisible(box)) return;
        var atlas = GetMask(ui,shape,out var source);
        ui.PaintControlImage(atlas,source,box,ui.ContentScale,0,0,color);
    }

    internal static UiImageSource GetMask(UiImmediateContext ui, Shape shape, out UiRect source)
    {
        int scale = Math.Clamp((int)MathF.Ceiling(ui.ContentScale), 1, Atlases.Length);
        ref var slot = ref Atlases[scale-1];
        var atlas = Volatile.Read(ref slot);
        if (atlas is null)
        {
            var created = Rasterize(scale);
            atlas = Interlocked.CompareExchange(ref slot,created,null) ?? created;
        }
        source = new(((int)shape*Pitch+2)*scale,2*scale,Side*scale,Side*scale);
        return atlas;
    }

    private static UiImageSource Rasterize(int scale)
    {
        int size = Pitch*scale, width = size*((int)Shape.Decrement+1);
        var rgba = new byte[width*size*4];
        for (int i = 0; i < size; i++)
        for (int j = 0; j < size; j++)
        {
            float x = (j+.5f)/scale-2, y = (i+.5f)/scale-2;
            float check = MathF.Min(
                Stroke(x,y,4.092f,8.809f,6.638f,11.773f,1.023f,.016f,.066f),
                Stroke(x,y,7.19f,11.745f,11.678f,4.81f,.954f,.084f,.032f));
            float ring = MathF.Abs(Distance((x-7.067f)*1.001f,(y-7.544f)*.999f)-4.498f)-.545f;
            float handle = Stroke(x,y,10.798f,11.368f,13.612f,14.192f,.745f);
            float arrow = Stroke(MathF.Abs(x-7.66f),MathF.Abs(y-8.76f),0,4.46f,2.83f,1.78f,.73f);
            int at = (i*width+j)*4;
            Mask(at,check,.777f,1);
            float xx = (x-8)*(x-8), yy = (y-8)*(y-8);
            float diagonal = 4*xx*yy/((xx+yy)*(xx+yy));
            float slope = (yy-xx)/(xx+yy)*diagonal*diagonal*diagonal;
            Mask(at+size*4,MathF.Sqrt(xx+yy)-2.495f,.67f,.37f,1.23f*slope);
            float lens = Cover(ring,.917f,.526f);
            float grip = Cover(handle,.917f,.526f);
            Pixel(at+size*8,lens+grip*(1-lens));
            Mask(at+size*12,arrow,.78f,1);
            Mask(at+size*16,Chevron(x-7.684f,9.247f-y,2.852f,2.875f,.746f,.167f,-.005f,.066f),.783f,1);
            Mask(at+size*20,Chevron(x-7.559f,y-4.379f,3.778f,3.835f,.729f,.456f,.003f,.015f,.077f),.802f,1);
            Mask(at+size*24,Chevron(x-7.556f,12.264f-y,3.755f,3.798f,.740f,.45f,-.003f,-.03f,.15f),.788f,1);
        }
        return new(new(width,size,rgba));

        void Mask(int offset, float distance, float slope, float smoothing, float bias = 0) =>
            Pixel(offset,Cover(distance,slope,smoothing,bias));

        float Cover(float distance, float slope, float smoothing, float bias = 0)
        {
            float t = Math.Clamp(.5f-distance*scale*slope,0,1);
            return t+t*(1-t)*(smoothing*(2*t-1)+bias);
        }

        void Pixel(int offset, float coverage)
        {
            rgba[offset] = rgba[offset+1] = rgba[offset+2] = 255;
            rgba[offset+3] = (byte)MathF.Round(255*coverage);
        }
    }

    private static float Distance(float x, float y) => MathF.Sqrt(x*x + y*y);

    // Reflect both arms about their common axis and soften the inside
    // of the joint. The tip and endpoints keep their circular caps.
    private static float Chevron(float x, float y, float width, float height, float radius, float joint,
        float taper, float swell = 0, float tip = 0)
    {
        x = MathF.Abs(x);
        float inner = MathF.Max(0,joint-x);
        float cap = tip * MathF.Max(0,1-4*x*x) * Math.Clamp(-2*y,0,1);
        return Stroke(x,y,0,0,width,height,radius,taper,swell) + cap - inner*inner/(2*joint)*Math.Clamp(y,0,1);
    }

    private static float Stroke(float x, float y, float x0, float y0, float x1, float y1, float radius,
        float taper = 0, float swell = 0)
    {
        float dx = x1-x0, dy = y1-y0;
        float u = x-x0, v = y-y0;
        float t = Math.Clamp((u*dx+v*dy)/(dx*dx+dy*dy),0,1);
        return Distance(u-dx*t,v-dy*t)-(radius+t*(taper+(1-t)*swell));
    }
}
