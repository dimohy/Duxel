using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal sealed partial class DeskSettings
{
    private readonly struct Label : IUiTypographyMetrics
    {
        public static bool CanRetainMeasurement => true;
        public static float FontSize => 13;
        public static float LineHeight => 18;
    }

    // The same toggle behaviors supply keyboard activation and expose each
    // choice to accessibility. These presentations only draw the sample art.
    private interface IChoice
    {
        static abstract int Index { get; }
    }
    private readonly struct First : IChoice { public static int Index => 0; }
    private readonly struct Second : IChoice { public static int Index => 1; }
    private readonly struct Third : IChoice { public static int Index => 2; }
    private readonly struct Fourth : IChoice { public static int Index => 3; }
    private readonly struct Fifth : IChoice { public static int Index => 4; }
    private readonly struct Sixth : IChoice { public static int Index => 5; }
    private readonly struct Seventh : IChoice { public static int Index => 6; }

    private readonly struct Eighth : IChoice { public static int Index => 7; }
    private readonly struct Ninth : IChoice { public static int Index => 8; }
    private static readonly UiColor[] Accents =
    [
        new(0,122,255),new(175,82,222),new(255,45,85),new(255,59,48),
        new(255,149,0),new(255,204,0),new(52,199,89),new(142,142,147)
    ];
    private static readonly GlassScheme[] Schemes = [GlassScheme.Light, GlassScheme.Dark, GlassScheme.System];
    private static readonly UiColor White = new(255,255,255);

    private static UiWidget Pick<T>(string label, UiBinding<bool> selected)
        where T : IUiTogglePresentation => new UiToggle<bool,UiBooleanToggleValue,UiSpaceButtonBehavior,T>(label,selected);

    private UiWidget Mode<T>(string label) where T : IChoice => Pick<Preview<T>>(GalleryText.Get(label),
        _theme.Binding.Map(t => t.Scheme == Schemes[T.Index], (t,_) => t with { Scheme = Schemes[T.Index] }));

    private UiWidget Accent<T>(string label) where T : IChoice
    {
        UiColor? value = T.Index==0 ? null : Accents[T.Index-1];
        return Pick<Swatch<T>>(GalleryText.Get(label), _theme.Binding.Map(t => t.Accent == value, (t,_) => t with { Accent=value }));
    }

    private UiWidget Nav<T>() where T : IChoice => Pick<Section<T>>(SectionName(T.Index),
        _section.Binding.Map(i => i==T.Index, (_,_) => T.Index));

    private static UiToggleLayout Fit(float w, float h) => new(new(w,h),new(0,0,w,h),default);
    private static void Check(UiControlContext c, float x, float y, float s)
    {
        c.Line(new(x-4*s,y-.2f*s),new(x-s,y+3*s),White,1.8f*s);
        c.Line(new(x-s,y+3*s),new(x+4.6f*s,y-3.5f*s),White,1.8f*s);
    }

    private readonly struct Swatch<T> : IUiTogglePresentation where T : IChoice
    {
        public static UiToggleLayout Measure(UiControlContext c, UiVector2 text, bool label) => Fit(25,26);
        public static UiToggleLayout Arrange(UiControlContext c, UiToggleLayout l, UiVector2 size) => Fit(size.X,size.Y);
        public static void Paint(UiControlContext c, string text, UiVector2 size, UiRect b, UiToggleLayout l, UiButtonInteraction h, bool? value)
        {
            float x = b.X+b.Width/2, y = b.Y+b.Height/2;
            var fill = T.Index==0 ? c.Theme.CheckMark : Accents[T.Index-1];
            if (value==true || h.FocusVisible)
                c.Frame(new(x-11.5f,y-11.5f,23,23),default,h.FocusVisible ? c.Theme.Text : fill,11.5f,2);
            float r = h.Held ? 7.5f : h.Hovered ? 9.8f : 8.8f;
            if (T.Index==0)
                c.SweepGradient(new(x-r,y-r,r*2,r*2),new(new(x,y),new(25,126,253),new(233,66,147),new(46,187,132)),r);
            else c.Circle(new(x,y),r,fill);
            if (value==true) Check(c,x,y,1);
        }
    }

    private readonly struct Preview<T> : IUiTogglePresentation where T : IChoice
    {
        public static UiControlTypographyScope BeginText(UiControlContext c, bool hasText) => c.BeginTypography<UiMediumTypeface,Label>();
        public static UiToggleLayout Measure(UiControlContext c, UiVector2 text, bool label) => Fit(130,79+text.Y);
        public static UiToggleLayout Arrange(UiControlContext c, UiToggleLayout l, UiVector2 size) => Fit(size.X,size.Y);
        public static void Paint(UiControlContext c, string text, UiVector2 size, UiRect b, UiToggleLayout l, UiButtonInteraction h, bool? value)
        {
            float w = Math.Min(118,Math.Max(4,b.Width-10));
            float height = MathF.Min(68,MathF.Round(w*.61f));
            var image = new UiRect(MathF.Round(b.X+(b.Width-w)/2),b.Y+5,w,height);
            var key = c.Theme.CheckMark;
            if (value==true || h.Hovered || h.FocusVisible)
                c.Frame(new(image.X-4,image.Y-4,w+8,height+8),default,
                    h.FocusVisible ? c.Theme.Text : value == true ? key : c.Theme.Border,11,value==true ? 2.5f : 1.5f);
            if (T.Index==2)
            {
                using (c.Clip(image with { Width=w/2 })) Draw(c,image,false,key);
                using (c.Clip(image with { X=image.X+w/2,Width=w/2 })) Draw(c,image,true,key);
            }
            else Draw(c,image,T.Index==1,key);
            if (h.Held) c.Frame(image,new(0,0,0,36),default,11,0);
            var label = new UiRect(b.X,image.Y+height+6,b.Width,size.Y+2);
            c.TypographyButtonText(text,label,size,value==true ? key : c.Theme.Text);
        }

        private static void Draw(UiControlContext c, UiRect a, bool dark, UiColor key)
        {
            float x = a.X, y = a.Y, w = a.Width, h = a.Height;
            Coast(c,a,dark);
            var frame = new UiRect(x+w*.14f,y+h*.17f,w*.72f,h*.67f);
            float r = Math.Min(5,h*.08f);
            for (int i=3; i>0; i--)
                c.Frame(new(frame.X-i,frame.Y+i*.45f,frame.Width+2*i,frame.Height+i*1.7f),
                    new(5,16,44,(byte)(36-6*i)),default,r+i,0);
            c.Frame(frame,dark ? new(42,42,45) : new UiColor(253,253,255),default,r,0);
            float edge = frame.X+frame.Width*.32f;
            using (c.Clip(frame with { Width=frame.Width*.32f }))
                c.Frame(frame,dark ? new(61,65,74) : new UiColor(222,232,245),default,r,0);
            c.Frame(new(edge,frame.Y,.6f,frame.Height),new(128,128,128,64),default,0,0);
            for (int i=0;i<3;i++)
                c.Circle(new(x+w*(.19f+i*.044f),y+h*.25f),w*.013f,
                    i==0 ? new(255,95,87) : i==1 ? new(255,189,46) : new UiColor(40,200,64));
            for (int i=0;i<4;i++)
            {
                float row = y+h*(.36f+.108f*i);
                c.Frame(new(x+w*.167f,row,w*.177f,h*.065f),i==1 ? key : new(128,140,165,75),default,2,0);
                var ink = dark ? new UiColor(230,230,240,110) : new UiColor(70,80,108,90);
                c.Frame(new(edge+w*.043f,row+h*.01f,w*(i%2==0 ? .24f : .18f),h*.04f),ink,default,2,0);
                c.Frame(new(x+w*.746f,row,w*.066f,h*.062f),i==2 ? key : new(135,135,153,68),default,2,0);
                c.Circle(new(x+w*(i==2 ? .79f : .767f),row+h*.031f),h*.022f,White);
            }
            c.Frame(frame,default,new(255,255,255,66),r,.6f);
        }
    }

    private sealed class Wallpaper(UiWidget child) : UiContainerBox<UiBoxContainerLayout,Coastline>(
        child,new(Alignment:UiAlignment.Center,Padding:new(6),Height:60));

    private readonly struct Coastline : IUiContainerPresentation
    {
        public static void Paint(UiControlContext c, UiRect b) => Coast(c,b,false);
    }

    internal static void PaintWallpaper(UiControlContext context, UiRect bounds)
    {
        if (context.Theme.ForcedColors is null)
            Coast(context, bounds, (context.Theme.WindowBg.Rgba & 255) < 128);
    }

    // A single vector backdrop keeps the three thumbnails and live glass samples in sync at any scale.
    private static void Coast(UiControlContext c, UiRect b, bool night)
    {
        float x = b.X, y = b.Y, w = b.Width, h = b.Height;
        c.LinearGradient(b,new(new(x,y),new(x+w*.21f,y+h),
            night ? new(10,19,58) : new UiColor(58,141,233),
            night ? new(34,77,134) : new UiColor(182,232,247),
            night ? new(15,56,98) : new UiColor(32,133,206)),8);
        c.RadialGradient(b,new(new(x+w*.12f,y+h*1.68f),h*1.36f,
            night ? new(1,26,56) : new UiColor(11,91,113),
            night ? new(0,60,80) : new UiColor(49,157,165),new(66,208,217,0),.81f),8);
        c.RadialGradient(b,new(new(x+w*.94f,y+h*2f),h*1.92f,
            night ? new(7,19,67) : new UiColor(7,39,131),
            night ? new(12,35,80) : new UiColor(0,94,196),new(49,135,211,0),.83f),8);
        c.LinearGradient(b,new(new(x+w*.36f,y+h),new(x+w*.47f,y),
            night ? new(2,14,48,215) : new UiColor(0,54,195,130),
            new(124,201,255,0),new(216,231,255,12)),8);
        c.Frame(b,default,new(0,0,0,25),8,.7f);
    }

    private readonly struct Section<T> : IUiTogglePresentation where T : IChoice
    {
        public static UiControlTypographyScope BeginText(UiControlContext c, bool hasText) => c.BeginTypography<UiRegularTypeface,Label>();
        public static UiToggleLayout Measure(UiControlContext c, UiVector2 text, bool label) => Fit(176,Math.Max(30,text.Y+10));
        public static UiToggleLayout Arrange(UiControlContext c, UiToggleLayout l, UiVector2 size) => Fit(size.X,size.Y);
        public static void Paint(UiControlContext c, string text, UiVector2 size, UiRect b, UiToggleLayout l, UiButtonInteraction h, bool? value)
        {
            if (value==true || h.Hovered)
                c.Frame(b,value==true ? c.Theme.CheckMark : new(128,128,128,30),default,8,0);
            if (h.FocusVisible) c.FocusOutline(b,10);
            float x = b.X+18, y = b.Y+b.Height/2;
            var icon = new UiRect(x-10,y-10,20,20);
            var color = T.Index switch
            {
                0 => new UiColor(85,86,108), 1 => new(14,144,239), 2 => new(40,113,238),
                3 => new(243,60,71), 4 => new(236,71,113), _ => new(116,120,128)
            };
            c.Frame(icon,color,new(255,255,255,60),5,1);
            c.LinearGradient(icon,new(new(x,y-10),new(x,y+10),new(255,255,255,60),new(0,0,0,0),new(0,0,0,26)),5);
            switch (T.Index)
            {
                case 0:
                    c.Frame(new(x-6,y-6,12,12),default,White,6,1.3f);
                    using (c.Clip(new(x-6,y-6,6,12))) c.Circle(new(x,y),5,White);
                    break;
                case 1: SidebarIcon(c,x,y,White,1); break;
                case 3:
                    c.Frame(new(x-5,y-6,10,9),White,default,4,0);
                    c.Frame(new(x-6,y+1,12,2.6f),White,default,1,0);
                    c.Circle(new(x,y+5),1.4f,White);
                    break;
                case 4:
                    c.Frame(new(x-6,y-2,5,5),White,default,1,0);
                    c.Line(new(x-2,y-2),new(x+1,y-5),White,1.8f);
                    c.Line(new(x-2,y+2),new(x+1,y+5),White,1.8f);
                    c.Line(new(x+1,y-5),new(x+1,y+5),White,2.2f);
                    c.Line(new(x+4,y-3),new(x+5.5f,y),White,1.4f);
                    c.Line(new(x+4,y+3),new(x+5.5f,y),White,1.4f);
                    break;
                case 5:
                    c.Frame(new(x-7,y-5,14,10),default,White,2,1);
                    for (int i=0;i<8;i++) c.Circle(new(x-4.5f+(i%4)*3,y-2.2f+(i/4)*2.4f),.8f,White);
                    c.Line(new(x-4,y+2.5f),new(x+4,y+2.5f),White,1.4f);
                    break;
                default:
                    c.Circle(new(x,y-4.8f),1.8f,White);
                    c.Line(new(x-6,y-2),new(x+6,y-2),White,1.5f);
                    c.Line(new(x,y-2),new(x,y+1),White,2.6f);
                    c.Line(new(x,y+.5f),new(x-4,y+6),White,1.7f);
                    c.Line(new(x,y+.5f),new(x+4,y+6),White,1.7f);
                    break;
            }
            c.TypographyButtonText(text,new(b.X+35,b.Y,size.X,b.Height),size,
                value==true ? c.Theme.ForcedColors?.HighlightText ?? (c.Theme.CheckMark == Accents[5] ? new(35,35,35) : White) : c.Theme.Text);
        }
    }

    private static void SidebarIcon(UiControlContext c, float x, float y, UiColor ink, float scale)
    {
        c.Frame(new(x-7*scale,y-5.6f*scale,14*scale,11.2f*scale),default,ink,2.4f,1.4f);
        c.Line(new(x-2*scale,y-5*scale),new(x-2*scale,y+5*scale),ink,1.3f);
    }

    private readonly struct Collapse : IUiButtonPresentation
    {
        public static UiVector2 Measure(UiControlContext c, UiVector2 size, UiVector2 requested) => new(36,30);
        public static void Paint(UiControlContext c, string text, UiVector2 size, UiRect b, UiButtonInteraction h)
        {
            c.Frame(b,h.Held ? c.Theme.ButtonActive : h.Hovered ? c.Theme.ButtonHovered : c.Theme.Button,c.Theme.Border,15,1);
            SidebarIcon(c,b.X+b.Width/2,b.Y+b.Height/2,c.Theme.Text,1.14f);
            if (h.FocusVisible) c.FocusOutline(b,14);
        }
    }
}
