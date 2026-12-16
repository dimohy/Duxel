using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class ImmediatePage : IObserverPage, IGallerySourcePage
{
    internal const string PageTitle = "Windmill Hill";
    public string Title => PageTitle;
    public string Description => "Adjust the wind and time of day. The same C# callback handles input and draws the scene.";

    private float _speed = 6, _hour = 17;
    private bool _lights = true, _boat = true, _paused;
    private readonly WindmillScene _scene = new();
    private readonly ImmediateSampleSection _controls;
    private ImmediateSourceBlock? _source;
    private readonly List<IGallerySample> _samples = [];
    public IReadOnlyList<IGallerySample> Samples => _samples;
    public bool SynchronizesOwnSources => true;

    public ImmediatePage()
    {
        _controls = ImmediateSampleSection.Define(PageTitle, ui =>
        {
            using var style = ui.UseImmediateStyle();
            var width = ui.GetContentRegionAvail().X;
            _scene.Draw(ui, width, _hour, _paused ? 0 : _speed, _lights, _boat);

            ui.Dummy(new(0, 4));
            ui.Indent(16);
            float room = Math.Max(1, width - 32);
            bool wide = room >= 850;
            float column = wide ? room * .43f : room;
            string wind = GalleryText.Get("Wind speed"), time = GalleryText.Get("Time of day");
            ui.BeginGroup();
            ui.SetNextItemWidth(Math.Max(50, column - ui.CalcTextSize(wind).X - ui.GetItemSpacing().X));
            ui.SliderFloat(wind, ref _speed, 0, 12, .5f, "0.0");
            ui.SetNextItemWidth(Math.Max(50, column - ui.CalcTextSize(time).X - ui.GetItemSpacing().X));
            ui.SliderFloat(time, ref _hour, 5, 23, .25f, "0.0");
            ui.EndGroup();
            if (wide) ui.SameLine(30);
            ui.BeginGroup();
            if (wide) ui.Dummy(new(0, 0));
            ui.Toggle(GalleryText.Get("Window lights"), ref _lights);
            ui.Spacing();
            ui.Toggle(GalleryText.Get("Sailboat"), ref _boat);
            ui.EndGroup();
            if (wide) ui.SameLine(Math.Max(20, room - column - 30 - ui.GetItemRectSize().X - 254));
            ui.BeginGroup();
            bool night = _hour >= 19 || _hour < 6;
            if (ui.Button("clock", night ? GalleryText.Get("Daylight") : GalleryText.Get("Moonlight"), new(122, 0)))
                _hour = night ? 12 : 21;
            if (room > 295) ui.SameLine();
            if (ui.Button("pause", _paused ? GalleryText.Get("Resume") : GalleryText.Get("Pause"), new(122, 0)))
                _paused = !_paused;
            ui.PushStyleColor(UiStyleColor.Button, ui.GetStyle().Header);
            ui.PushStyleColor(UiStyleColor.ButtonHovered, ui.GetStyle().HeaderHovered);
            ui.PushStyleColor(UiStyleColor.ButtonActive, ui.GetStyle().HeaderActive);
            ui.PushStyleColor(UiStyleColor.ButtonText, ui.GetStyle().Text);
            if (ui.Button(GalleryText.Get("Reset"), new(room > 295 ? 254 : 122, 0)))
            {
                _speed = 6;
                _hour = 17;
                _lights = _boat = true;
                _paused = false;
                _scene.Reset();
            }
            ui.PopStyleColor(4);
            ui.EndGroup();
            ui.Unindent(16);
        }, () => (_speed, _hour, _lights, _boat, _paused), () => string.Join("\n",
        [
            "var _scene = new WindmillScene();",
            "float _speed = " + ImmediateSampleSection.Number(_speed) + ", _hour = " + ImmediateSampleSection.Number(_hour) + ";",
            "bool _lights = " + ImmediateSampleSection.Boolean(_lights) + ", _boat = " + ImmediateSampleSection.Boolean(_boat)
                + ", _paused = " + ImmediateSampleSection.Boolean(_paused) + ";"
        ]));
    }

    public void Render(UiImmediateContext ui)
    {
        if (_source == null) _samples.Add(_source = new(_controls));
        var available = ui.GetContentRegionAvail();
        using var style = ui.UseImmediateStyle();
        if (ui.BeginChild("windmill-workshop", new(available.X, Math.Max(160, available.Y - 8)), true, false, false))
        {
            var before = (_hour, _speed, _lights, _boat, _paused);
            _controls.Render(ui);
            if (before != (_hour, _speed, _lights, _boat, _paused)) ui.RequestFrameAt(ui.GetTime());
            _source.SynchronizeSource();
            ui.Dummy(new(0, 10));
            ui.RenderNaturalHeight(_source.Code);
        }
        ui.EndChild();
    }

    public void Dispose() => _source?.Dispose();
}

internal sealed class WindmillScene
{
    private double _wind, _last;
    public void Reset() => _wind = _last = 0;

    public void Draw(UiImmediateContext ui, float width, float hour, float speed, bool lights, bool boat)
    {
        var origin = ui.GetCursorScreenPos();
        float height = Math.Clamp(width * .31f, 184, 332);
        ui.Dummy(new(width, height));
        if (width < 1) return;

        var draw = ui.GetWindowDrawList();
        var white = ui.WhiteTextureId;
        var scene = new UiRect(origin.X, origin.Y, width, height);
        var clip = draw.GetClipRect();
        if (scene.Y + height <= clip.Y || scene.Y >= clip.Y + clip.Height) return;
        double now = ui.GetTime();
        if (_last > 0) _wind += Math.Clamp(now - _last, 0, .08) * speed / 6;
        _last = now;
        if (speed > 0) ui.RequestFrameAt(now + 1d / 30);
        float t = (float)_wind;
        float s = height / 112;
        float w = width / s;
        float night = Math.Clamp(MathF.Max((hour - 17.6f) / 2, (6.5f - hour) / 1.5f), 0, 1);
        float dusk = Math.Clamp((MathF.Abs(hour - 12.5f) - 1) / 4, 0, 1);
        bool moon = night > .6f;
        UiVector2 P(float x, float y) => new(origin.X + x * s, origin.Y + y * s);
        UiRect Rect(float x, float y, float b, float h) => new(origin.X + x * s, origin.Y + y * s, b * s, h * s);
        UiColor C(int day, int evening, int dark)
        {
            byte Channel(int shift)
            {
                float a = (day >> shift) & 255, b = (evening >> shift) & 255, c = (dark >> shift) & 255;
                return (byte)float.Lerp(float.Lerp(a, b, dusk), c, night);
            }
            return new(Channel(16), Channel(8), Channel(0));
        }
        void Box(float x, float y, float b, float h, UiColor color) => draw.AddRectFilled(Rect(x,y,b,h), color, white);
        void Round(float x, float y, float r, UiColor color) => draw.AddCircleFilled(P(x,y), r*s, color, white, 40);
        void Line(float x, float y, float u, float v, float d, UiColor color) => draw.AddLine(P(x,y), P(u,v), color, d*s, white);
        void Fade(float y, float h, UiColor top, UiColor bottom) =>
            draw.AddRectFilledMultiColor(Rect(0, y, w, h), top, top, bottom, bottom);

        ui.PushClipRect(scene, true);
        var zenith = C(0x3EA9E4, 0x777ACA, 0x11254D);
        var horizon = C(0xCAFAFB, 0xFFCA86, 0x6564A0);
        Fade(0, 62, zenith, horizon);
        Box(0, 62, w, 12, horizon);
        float lightX = w * (.19f + (hour - 5) * .009f);
        float lightY = moon ? 23 : 14 + dusk * 22;
        if (night > 0)
        {
            var star = new UiColor(239,246,255,(byte)(night*220));
            for (int i = 1; i <= 60; i++)
            {
                // Spread the bright stars across the sky too. Their index is
                // a multiple of seven, so squaring it modulo 49 put all at y=2.
                float x = w * ((i * .618034f) % 1), y = (i * (i * 17 + 3) % 47) + 2;
                Box(x, y, 1, 1, star);
                if (i % 7 == 0) { Box(x-1,y,3,1,star); Box(x,y-1,1,3,star); }
            }
        }
        var gleam = C(0xFFFCE4, 0xFFF6B3, 0xFFF3D1);
        void DrawLight(UiVector2 center, float radius, int segments)
        {
            // Cut only the disk so the sky, stars and both halos stay visible.
            var cutout = new UiVector2(center.X + .4f * radius, center.Y - .3f * radius);
            using (moon ? draw.CircleCutout(cutout, .9f * radius) : default)
                draw.AddCircleFilled(center, radius, gleam, white, segments);
        }
        const float haloRadius = 18, lightRadius = 10;
        Round(lightX,lightY,haloRadius,new UiColor(255,227,150,27));
        Round(lightX,lightY,14,new UiColor(255,244,191,46));
        DrawLight(P(lightX, lightY), lightRadius * s, 40);
        var cloud = C(0xFFFEF9, 0xFFDEC3, 0x6C73A2);
        var shade = C(0xBCE7EF, 0xEEA497, 0x4F578E);
        for (int i = 0; i < 6; i++)
        {
            float x = (w*(.08f+.21f*i) + t*(1+i%3)) % (w+68)-34, y = 10 + i*17%33;
            float b = i%2 == 0 ? 28 : 43;
            Box(x,y+5,b,3,shade);
            Box(x+2,y+2,b-6,4,cloud);
            Box(x+8,y-1,b*.43f,4,cloud);
            Box(x+b*.44f,y-4,9,8,cloud);
            Box(x+b+3,y+6,5,1,cloud);
        }
        if (night < .65f)
        {
            var ink = C(0x376583,0x704661,0x313249);
            for (int i = 0; i < 3; i++)
            {
                float x = .42f * w + i * 8 + 5 * MathF.Sin(t * .32f);
                float y = 20 + i % 2 * 5 - i * 3;
                float lift = 1.5f * MathF.Sin(3 * t + i) + 1;
                Line(x - 3, y - lift, x, y, .8f, ink);
                Line(x, y, x + 3, y - lift, .8f, ink);
            }
        }
        var distant = C(0x80B7C6,0xAE7D94,0x474D80);
        var ridge = C(0x4C93A1,0x776986,0x313F70);
        var woods = C(0x2D8085,0x3C686B,0x233D56);
        for (int x = 0; x < w; x += 3)
        {
            float m = MathF.Round(53+6*MathF.Sin(x*.053f)+3*MathF.Sin(x*.166f)+1.3f*MathF.Sin(x*.279f));
            float v = MathF.Round(62+4*MathF.Cos(x*.091f)-3*MathF.Sin(x*.018f));
            Box(x,m,3,73-m,distant);
            Box(x,v,3,74-v,ridge);
            Box(x,68+x*7%4,3,7,woods);
        }
        var river = C(0x45BED0,0x5CA6AA,0x30517D);
        Fade(73,39,river,C(0x1B889F,0x236A80,0x132C51));
        var ripple = C(0xA8F3E6,0xFFDEAB,0x97ACE7);
        for (int i=0; i<58; i++)
        {
            float x = (i*77.3f+2*t) % w, y = 75 + i*17%36;
            Box(x,y,2+i%8,.55f,ripple);
        }
        for (int i=0;i<12;i++) Box(lightX-5+MathF.Sin(i+t)*3,75+i*2,10-i*.57f,.9f,gleam);

        var soil = C(0x8F5240,0x803F40,0x23314B);
        var grass = C(0x93CA52,0xCEAF48,0x408073);
        var turf = C(0x469858,0x608D46,0x25576A);
        var pine = C(0x176056,0x275B4D,0x183C50);
        var leaf = C(0x288464,0x36765B,0x265864);
        var wood = C(0x613C35,0x603338,0x2E2442);
        var roof = C(0xD84A36,0xCB3D36,0x883649);
        var tile = C(0xFA7440,0xFF6A3E,0xBF5350);
        var wall = C(0xFFF2C8,0xFFDC9E,0x9593B3);
        var side = C(0xD4A16F,0xCC815C,0x535984);
        var lamp = lights ? new UiColor(255,211,83) : C(0x387083,0x3B5162,0x171F39);
        void Fir(float x, float y, float size)
        {
            Box(x-size,y-9*size,size*2,9*size,wood);
            for (int k=0;k<3;k++)
            {
                float b=(6-k)*size, top=y-(5+k*5)*size;
                Box(x-b, top-4*size, b*2, 5*size, pine);
                Box(x-b+2*size, top-6*size, b*2-4*size, 3*size, pine);
                Box(x-b,top-4*size,b-1,4*size,leaf);
            }
            Box(x-size,y-23*size,size*2,4*size,leaf);
        }
        void Cottage(float x, float y)
        {
            Box(x,y-12,25,12,side);
            Box(x,y-12,15,12,wall);
            Box(x+17,y-24,4,9,wood);
            Box(x-2,y-14,29,3,wood);
            for(int i=0;i<4;i++) Box(x+i*1.6f-2,y-15-i*2,29-i*3.2f,2,i==3 ? tile : roof);
            Box(x+5,y-7,5,7,wood);
            Box(x+18,y-8,4,5,wood);
            Box(x+18,y-8,3,4,lamp);
        }
        float mill = w*.676f;
        float Bank(float x) => 90 + MathF.Round(3*MathF.Cos(x*.035f)+2*MathF.Sin(x*.09f));
        for (int x=0; x<w; x+=2)
        {
            if (x > w*.235f && x < w*.445f) continue;
            float y=Bank(x);
            if (x < w*.235f) y -= 4;
            if (x > w*.45f) Box(x,70,2,y-78,turf);
            if (x > w*.445f && x < w*.5f) y -= 6;
            Box(x,y-14,2,14,turf);
            Box(x,y-4,2,6,soil);
            Box(x,y-10,2,6,grass);
            Box(x,y-5,2,3,turf);
        }
        Fir(mill+53,76,1.4f);
        Fir(mill+68,79,1.8f);
        Fir(mill-54,77,1.2f);
        Fir(mill-44,76,.9f);
        if (w > 208)
        {
            Fir(5,74,1.6f);
            Fir(17,75,1.1f);
            Cottage(w*.11f,76);
            Fir(w*.21f,78,.78f);
            Cottage(mill+26,78);
        }
        if (boat)
        {
            float bx=w*(.265f+.096f*(.5f+.5f*MathF.Sin(t*.23f)));
            float by=93+MathF.Sin(2*t);
            Box(bx-11,by,22,2,wood);
            Box(bx-9,by+2,18,2,roof);
            Box(bx,by-19,1,19,wood);
            draw.AddTriangleFilled(P(bx-1,by-17),P(bx-1,by-2),P(bx-10,by-2),wall,white);
            draw.AddTriangleFilled(P(bx+2,by-14),P(bx+9,by-2),P(bx+2,by-2),tile,white);
            Box(bx+1,by-20,5,2,tile);
            Box(bx-14,by+5,22,1,ripple);
        }
        // Tapered stone tower and stepped terracotta roof.
        float a=mill;
        Box(a-20,73,42,6,soil);
        for (int i=0; i<5; i++)
        {
            Box(a-18+i,68-i*8,36-i*2,8,wall);
            Box(a+8,68-i*8,10-i,8,side);
            Box(a-18+i,68-i*8,2,8,side);
            Box(a-13+i*3,71-i*8,3,1,side);
        }
        Box(a-19,55,38,3,wood);
        Box(a-17,52,34,1,wood);
        for (int j=-4; j<=4; j++) Box(a+j*4,51,1,5,wood);
        Box(a-19,34,38,3,wood);
        for (int j=0; j<8; j++)
        {
            Box(a-20+j*2,32-j*2,40-j*4,2,roof);
            Box(a-20+j*2,32-j*2,11-j,2,tile);
            Box(a+10-j,32-j*2,10-j,2,soil);
        }
        Box(a-1,9,2,10,wood);
        Box(a+1,9,9,5,tile);
        Box(a+8,10,6,3,roof);
        Box(a-5,64,10,12,wood);
        Box(a-3,62,6,3,wood);
        Box(a-3,65,6,10,soil);
        Box(a+1,70,1,1,gleam);
        for (int i=-1; i<=1; i+=2)
        {
            float x=a+i*11;
            Box(x-3,61,6,8,wood);
            Box(x-2,62,4,6,lamp);
            Box(x-3,64,6,1,wood);
            Box(x,61,1,7,wood);
        }

        // Four sails share the same hub and angular phase.
        for (int k=0; k<4; k++)
        {
            var (sin,cos)=MathF.SinCos(.65f+t*.96f+k*MathF.PI/2);
            UiVector2 Blade(float x,float y) => P(a+cos*x-sin*y,43+sin*x+cos*y);
            void Beam(float x,float y,float b,float h,UiColor color) => draw.AddQuadFilled(
                Blade(x,y),Blade(x+b,y),Blade(x+b,y+h),Blade(x,y+h),color,white);
            Beam(0,-1.4f,40,2.8f,wood);
            Beam(12,1,27,9,wood);
            Beam(13,1,25,8,wall);
            Beam(14,1,23,1,side);
            for (int j=1; j<=4; j++) Beam(12+5*j,1,1,8,side);
            Beam(36,1,2,8,tile);
        }
        Round(a,43,5,wood);
        Round(a,43,3,tile);
        Round(a,43,1.4f,gleam);
        for(int i=0;i<2;i++)
        {
            float start=i==0 ? mill-58 : mill+18;
            Box(start,79,36,2,side);
            for(int j=0; j<=4;j++)
            {
                Box(start+j*9,76,2,7,wood);
                Box(start+j*9,76,2,1,wall);
            }
        }
        for (int x=0;x<w;x+=2)
        {
            float y=104+MathF.Round(7*MathF.Sin(3.6f*x/w));
            Box(x,y,2,112-y,pine);
            Box(x,y-1,2,3,turf);
            if (x%6!=0) continue;
            int h=x*17%7+2;
            Box(x,y-h,1,h,leaf);
            Box(x-1,y-h,3,2,x%4==0 ? tile : gleam);
        }
        Fir(0,107,2.2f);
        Fir(13,106,1.3f);
        Fir(w-18,100,1.5f);
        Fir(w-3,103,2.4f);
        if (w>165)
        {
            var clock = new UiRect(origin.X+16,origin.Y+16,106,34);
            // Keep the 17:00 layout in sync with the homepage's loading frame.
            float limit = P(lightX - lightRadius, lightY).X - 4;
            bool compactClock = clock.X + clock.Width > limit;
            if (compactClock)
            {
                clock = clock with { X = origin.X + 8, Width = 52 };
                if (clock.X + clock.Width > limit)
                    clock = clock with { Y = P(lightX, lightY + haloRadius).Y + 4 };
            }
            draw.AddRectFilledRounded(clock, new UiColor(16,37,48,220),white,9,draw.GetClipRect());
            if (!compactClock)
                DrawLight(new(clock.X+18,clock.Y+17), 6, 18);
            int minutes = (int)MathF.Round(hour*60);
            var timeRect = compactClock ? clock : new UiRect(clock.X+28,clock.Y,68,34);
            ui.DrawTextAligned(timeRect, $"{minutes/60:00}:{minutes%60:00}",
                new UiColor(255,255,240), UiItemHorizontalAlign.Center, UiItemVerticalAlign.Center, 16);
        }
        ui.PopClipRect();
    }
}
