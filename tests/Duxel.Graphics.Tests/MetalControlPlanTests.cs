using System.Buffers;
using Duxel.Core;
using Duxel.Metal;

// Exercise the command plan without creating a CAMetalLayer or requiring a Mac.
internal static class MetalControlPlanTests
{
    private sealed class Presenter : IMetalControlPresenter
    {
        internal UiSystemControlVisual[] Shown = [];
        internal int Calls;
        public void ShowControls(UiSystemControlVisual[] controls)
        {
            Shown = controls;
            Calls++;
        }
    }

    internal static void Run(Action<bool,string> check)
    {
        // A title is sampled at its final pixel coordinates. White pixels
        // surrounding this atlas entry must not bleed into its edges.
        var mask = new UiSvgRaster(5,1,new byte[] { 0,0,0,255, 0,0,0,0, 0,0,0,200, 0,0,0,40, 0,0,0,255 });
        var glyph = new UiPaintLayer(new(.5f,0,3,1),default,0,Mask: mask,Source: new(1,0,3,1));
        var alpha = new ArrayBufferWriter<byte>();
        var rect = MetalControlViews.AppendMask(alpha,mask,glyph,glyph.Bounds,out var w,out var h);
        check(rect == glyph.Bounds && w == 3 && h == 1 && alpha.WrittenSpan.SequenceEqual((ReadOnlySpan<byte>)[0,200,40]),
            "resting text preserves the original alpha values and fractional position");
        alpha.ResetWrittenCount();
        var lit = glyph with { MaskGain = 1.5f };
        rect = MetalControlViews.AppendMask(alpha,mask,lit,lit.Bounds,out w,out h);
        check(rect == new UiRect(0,0,4,1) && w == 4 && h == 1 && alpha.WrittenSpan.SequenceEqual((ReadOnlySpan<byte>)[0,150,180,30]),
            "a lifted title interpolates before applying contrast and ignores adjacent atlas pixels");
        alpha.ResetWrittenCount();
        rect = MetalControlViews.AppendMask(alpha,mask,lit with { DeviceScale=2 },new(10,2,1.5f,.5f),out w,out h);
        check(rect == new UiRect(10,2,1.5f,.5f) && w == 3 && h == 1 && alpha.WrittenSpan.SequenceEqual((ReadOnlySpan<byte>)[0,255,60]),
            "a 2x title saturates bright pixels without widening the bitmap");

        alpha.ResetWrittenCount();
        MetalControlViews.AppendMask(alpha,mask,glyph with { MaskBias=-.1f },new(0,0,3,1),out _,out _);
        check(alpha.WrittenSpan.SequenceEqual((ReadOnlySpan<byte>)[0,174,14]),
            "a fading highlight subtracts coverage without darkening transparent pixels");

        var host = new Presenter();
        var controls = new MetalControlViews(host);
        var surface = new UiSurfaceDamage(stableFillEdges: false);
        var a = Ink(8);
        var b = Ink(20);
        var other = Ink(56);
        var missing = a with { Layers = null };
        var pending = a with { PendingCaptions = 1 };
        var button = a with { Part = UiSystemControl.Button, Layers = null, Title = "Open" };

        Plan([a,b,other]);
        check(Visible(a) && Visible(b) && Visible(other), "separate overlapping ink layers keep their original paint order");
        Plan([a,b,other],cover: new(33,12,2,2));
        check(!Visible(a) && !Visible(b) && Visible(other), "a later Metal primitive returns intersecting ink and the ink below it to Metal");
        Plan([a,other,a]);
        check(!Visible(a) && Visible(other), "noncontiguous replay cannot drop a second retained control");
        Plan([a,b],capture:true);
        check(!Visible(a) && !Visible(b), "a readback keeps complete command ranges in the texture");
        Plan([pending]);
        check(!Visible(pending), "an incomplete caption keeps the entire fallback");
        Plan([missing]);
        check(!Visible(missing), "a group without completed paint layers stays on Metal");
        Plan([a],clip: new(8,8,12,16));
        check(!Visible(a), "a replay narrowed by its parent cannot draw outside the final clip");
        Plan([a,other],innerClip: true);
        check(Visible(a) && Visible(other), "narrow caption and segment clips keep the complete ink group");
        Plan([button],innerClip: true);
        check(Visible(button), "a caption clip keeps the whole live button in place");
        Plan([button],clip: new(8,8,12,16),innerClip: true);
        check(!Visible(button), "the outer crop still applies to a button containing clipped captions");
        Plan([a],cover: new(28,8,4,8),fringe: 12);
        check(Visible(a), "a sibling inside a hidden lens sampling fringe does not displace a Duxel control");
        var lens = a with { Layers = new(new(4,4,28,24),new(20,30,40),8,a.Layers) };
        Plan([lens],cover: new(28,8,4,8),fringe: 12);
        check(!Visible(lens), "the raised part of a lens still participates in real occlusion");

        Plan([button],cover: new(28,8,4,8),fringe: 12);
        check(Visible(button), "an adjacent drawing inside a hidden filter fringe keeps the pressed native view alive");
        Plan([button],cover: new(18,8,4,8),fringe: 12);
        check(!Visible(button), "a drawing over the actual native frame still returns it to Metal");
        Plan([button]);
        controls.Present(0);
        check(host.Calls == 1 && host.Shown is [{Title:"Open"}], "the AppKit presenter receives an owned frame");
        Plan([button]);
        controls.Present(0);
        check(host.Calls == 1, "a stable control does not resubmit its view");
        Plan([button],fringe: 12);
        controls.Present(0);
        check(host.Calls == 1, "a moving fallback cannot post stale state to a live native control");
        Plan([button],fringe: 12,capture:true);
        // The hidden draw was absent from the retained texture. Capture has
        // to paint it as new geometry, with the tracker's two-pixel coverage.
        check(surface.Partial && surface.Repairs.Count == 1 && surface.Repairs.Bounds == new UiRect(6,6,32,20),
            $"capture paints the latest fallback with its antialias fringe (actual {surface.Repairs.Bounds})");
        controls.Present(0);
        check(host.Calls == 2 && host.Shown.Length == 0, "switching to texture capture retires the previous view");

        Plan([button],fringe: 12);
        check(surface.Partial && surface.Repairs.Count == 1 && surface.Repairs.Bounds == new UiRect(6,6,32,20),
            "returning to AppKit removes the entire fallback from the retained canvas");
        controls.CommitPresentation();
        Plan([button],fringe: 16);
        check(surface.Repairs.Count == 0 && controls.OverlayChanges.Count == 0,
            "a hidden fallback can move without touching the canvas or the native control");
        controls.CommitPresentation();
        Plan([]);
        check(surface.Partial && surface.Repairs.Count == 1 && surface.Repairs.Bounds == new UiRect(7,7,34,18),
            "retiring a native view without a replacement accounts for the latest footprint and one pixel of fringe");

        var editor = button with { Part = UiSystemControl.TextField, Title = "", Bounds = new(8,8,64,24) };
        var combo = editor with { Part = UiSystemControl.ComboBox };
        var viewport = new UiRect(0,0,96,64);
        Plan([editor],innerClip:true);
        check(controls.ClipForMetal(editor,viewport) == new UiRect(13,10,54,20),
            "the text bezel leaves the complete editor viewport on Metal");
        Plan([combo],innerClip:true);
        check(controls.ClipForMetal(combo,viewport) == new UiRect(13,10,31,20) &&
            controls.ClipForMetal(combo,new(14,12,5,10)) == new UiRect(14,12,5,10),
            "the combo covers its own arrow and preserves the narrower glyph clip");
        Plan([combo],cover:new(59,14,3,3));
        check(controls.ClipForMetal(combo,viewport) == viewport, "a popup above the arrow restores the whole editable control");
        Plan([editor],capture:true);
        check(controls.ClipForMetal(editor,viewport) == viewport, "editor readback has both the bezel and content");
        var invalid = combo with { Title = "Unexpected title" };
        Plan([invalid]);
        check(controls.ClipForMetal(invalid,viewport) == viewport, "no user text can reach the native editor slot");
        var narrow = combo with { Bounds = a.Bounds };
        Plan([narrow]);
        check(controls.ClipForMetal(narrow,viewport) == viewport, "a squeezed editor without an aperture keeps the Metal fallback");

        var nativeChoice = button with { Part = UiSystemControl.Checkbox, Bounds = new(8,8,62,16) };
        Plan([nativeChoice]);
        controls.CommitPresentation();
        Plan([nativeChoice with { Selected = true }],fringe: 14);
        check(surface.Repairs.Count == 0 && controls.OverlayChanges.Bounds == new UiRect(6,6,20,20),
            "pressing a native checkbox leaves its caption and Metal background intact");
        controls.CommitPresentation();
        Plan([nativeChoice with { Title = "New title" }]);
        check(surface.Repairs.Count == 0 && controls.OverlayChanges.Bounds == new UiRect(6,6,66,20),
            "a changed AppKit caption invalidates the full control");
        controls.CommitPresentation();

        // The caption is unchanged as the check mark is inserted below
        // it. Neither its pixels nor the fallback's blur halo are dirty.
        var label = new UiPaintLayer(new(30,8,40,16),new(255,255,255),0,a.Layers);
        var row = a with { Bounds = new(8,8,62,16), Layers = label };
        var checkedRow = row with { Layers = label with { Below = new(a.Bounds,new(20,90,230),3,a.Layers) } };
        Plan([row]);
        controls.CommitPresentation();
        Plan([checkedRow],fringe: 8);
        check(surface.Partial && surface.Repairs.Count == 0 &&
            controls.OverlayChanges.Count == 1 && controls.OverlayChanges.Bounds == new UiRect(6,6,20,20),
            "a toggle updates just the 16-point box with its antialias fringe and retains the entire Metal canvas");
        controls.CommitPresentation();
        Plan([checkedRow],fringe: 16);
        check(surface.Repairs.Count == 0 && controls.OverlayChanges.Count == 0,
            "changing only a hidden Metal fallback does not invalidate visible ink");
        controls.CommitPresentation();
        Plan([row]);
        check(surface.Repairs.Count == 0 && controls.OverlayChanges.Bounds == new UiRect(6,6,20,20),
            "unchecking erases the mark without repainting the label");
        controls.CommitPresentation();
        Plan([row with { Layers = label with { Color = new(60,60,60) } }]);
        check(surface.Repairs.Count == 0 && controls.OverlayChanges.Bounds == new UiRect(28,6,44,20),
            "recoloring the caption above an unchanged stack repaints just the caption");
        controls.CommitPresentation();
        Plan([row],capture: true);
        check(!Visible(row) && surface.Repairs.Bounds.Width >= row.Bounds.Width,
            "capturing an ink group restores the complete hidden Metal rendition");

        // A switch casts a soft mask onto the next row. Crossing that row must
        // not swap the raised thumb and its caption for a texture mid-press.
        var projection = new UiPaintLayer(new(4,16,28,23), new(0,0,0), 0, lens.Layers,
            mask, glyph.Source, Opacity: .05f) { IsProjectedShadow = true };
        var lifted = lens with { Layers = projection };
        var nextRow = new UiRect(3,34,60,12);
        Plan([lifted],cover: nextRow);
        check(Visible(lifted), "a projected shadow crossing a later row keeps the control in the compositor");
        controls.CommitPresentation();
        var fading = lifted with { Layers = projection with { Opacity = .02f } };
        Plan([fading],cover: nextRow);
        check(Visible(fading) && surface.Repairs.Count == 0 &&
            controls.OverlayChanges.Bounds == new UiRect(2,14,32,27),
            "a fading projection updates its full extent without replaying the Metal canvas");
        Plan([lifted],cover: new(28,8,4,8));
        check(!Visible(lifted), "covering the raised thumb still restores the complete Metal fallback");
        var solid = lifted with { Layers = projection with { IsProjectedShadow = false } };
        Plan([solid],cover: nextRow);
        check(!Visible(solid), "an ordinary translucent mask still participates in occlusion");

        if (!OperatingSystem.IsMacOS())
        {
            Plan([checkedRow]);
            var rejected = false;
            try { controls.Present(0); }
            catch (PlatformNotSupportedException) { rejected = true; }
            check(rejected, "a changed ink layer on another OS is rejected before loading the macOS compositor");
        }

        bool Visible(UiSystemControlVisual visual) =>
            controls.ClipForMetal(visual,new(0,0,96,64)) == default;

        static UiSystemControlVisual Ink(float x)
        {
            var rect = new UiRect(x,8,16,16);
            return new(UiSystemControl.Drawing,rect,false,false,false,true,"",0,0)
                { Layers = new(rect,new(45,45,45),6) };
        }

        void Plan(UiSystemControlVisual[] layers, UiRect? cover = null, UiRect? clip = null, bool capture = false, float fringe = 0, bool innerClip = false)
        {
            var builder = new UiDrawListBuilder(new(0,0,96,64));
            if (clip is { } crop) builder.PushClipRect(crop);
            foreach (var layer in layers)
            {
                using var scope = new UiSystemControlScope(builder,layer);
                var bounds = layer.Bounds;
                builder.AddRectFilled(bounds with { Width = bounds.Width + fringe },new(45,45,45),new(2));
                if (innerClip)
                {
                    var caption = bounds with { X = bounds.X + 3, Width = 10 };
                    builder.PushClipRect(caption);
                    builder.AddRectFilled(caption,new(255,255,255),new(1));
                    builder.PopClipRect();
                }
            }
            if (cover is { } overlay) builder.AddRectFilled(overlay,new(255,20,50),new(2));
            if (clip.HasValue) builder.PopClipRect();
            using var data = new UiDrawData(new(96,64),default,new(1,1),0,0,builder.Build(),
                UiPooledList<UiTextureUpdate>.RentAndCopy(Array.Empty<UiTextureUpdate>()));
            controls.Plan(data,surface,new(96,64),capture,default);
        }
    }
}
