using Duxel.Core;

namespace Duxel.LiquidGlass;

/// <summary>Resolution-independent icons for glass controls. No icon font or file lookup is required.</summary>
public static class GlassIcons
{
    private static UiMenuIcon Draw(Action<Pen> paint) =>
        new((context, bounds, color, _, _) => paint(new(context, bounds, color)));

    private readonly struct Pen(UiControlContext context, UiRect rect, UiColor color)
    {
        private float Scale => MathF.Min(rect.Width, rect.Height) / 20;
        private UiVector2 Point(float x, float y) =>
            new(rect.X + rect.Width / 2 + (x - 10) * Scale, rect.Y + rect.Height / 2 + (y - 10) * Scale);

        public void Line(float x, float y, float u, float v) =>
            context.Line(Point(x, y), Point(u, v), color, 1.65f * Scale);

        public void Path(ReadOnlySpan<UiVector2> points, bool closed = false)
        {
            Span<UiVector2> path = stackalloc UiVector2[points.Length];
            for (int i = 0; i < path.Length; i++)
                path[i] = Point(points[i].X, points[i].Y);
            context.Polyline(path, color, 1.65f * Scale, closed);
        }

        public void Disc(float x, float y, float radius) => context.Circle(Point(x, y), radius * Scale, color);
        public void Box(float x, float y, float width, float height, float radius, bool fill = false)
        {
            var p = Point(x, y);
            context.Frame(new(p.X, p.Y, width * Scale, height * Scale), fill ? color : default,
                color, radius * Scale, fill ? 0 : 1.65f * Scale);
        }
    }

    /// <summary>Fills a circular color well from the current value, including changes made in an open picker.</summary>
    public static UiMenuIcon Swatch(Func<UiColor> color)
    {
        ArgumentNullException.ThrowIfNull(color);
        return new((c, r, ink, _, _) =>
        {
            var center = new UiVector2(r.X + r.Width / 2, r.Y + r.Height / 2);
            float radius = MathF.Min(r.Width, r.Height) * .5f;
            c.Circle(center, radius, new UiColor(ink.Rgba & 0x00ffffff | 0x28000000));
            c.Circle(center, Math.Max(0, radius - 1), color());
        })
        {
            SizeHint = 34
        };
    }

    public static UiMenuIcon Play
    {
        get;
    } = Draw(p => p.Path([
        new(5, 4), new(6, 2.8f), new(7.5f, 3), new(16.5f, 8.6f), new(17.2f, 10), new(16.5f, 11.4f),
        new(7.5f, 17), new(6, 17.2f), new(5, 16)], true));
    public static UiMenuIcon Stop { get; } = Draw(p => p.Box(1.25f, 1.25f, 17.5f, 17.5f, 3.75f, true));
    public static UiMenuIcon Add { get; } = Draw(p => { p.Line(3, 10, 17, 10); p.Line(10, 3, 10, 17); });
    public static UiMenuIcon Minus { get; } = Draw(p => p.Line(3, 10, 17, 10));
    public static UiMenuIcon Microphone
    {
        get;
    } = Draw(p =>
    {
        p.Box(7, 1.5f, 6, 11, 3);
        p.Path([new(4, 9), new(4, 11), new(6, 14), new(9, 15), new(11, 15), new(14, 14), new(16, 11), new(16, 9)]);
        p.Line(10, 15, 10, 19);
    });
    public static UiMenuIcon List
    {
        get;
    } = Draw(p =>
    {
        for (int y = 4; y < 18; y += 6)
        {
            p.Disc(3, y, 1.3f);
            p.Line(7, y, 17, y);
        }
    });
    public static UiMenuIcon Grid
    {
        get;
    } = Draw(p =>
    {
        for (int i = 0; i < 4; i++)
            p.Box(2 + i % 2 * 9, 2 + i / 2 * 9, 7, 7, 1.5f);
    });
    public static UiMenuIcon Rows
    {
        get;
    } = Draw(p =>
    {
        p.Box(2, 3, 16, 5, 1.5f);
        p.Box(2, 12, 16, 5, 1.5f);
    });
    public static UiMenuIcon Locate
    {
        get;
    } = Draw(p => p.Path([
        new(2, 9), new(18, 2), new(11, 18), new(9, 11)
    ], true));
    public static UiMenuIcon Close { get; } = Draw(p => { p.Line(4, 4, 16, 16); p.Line(4, 16, 16, 4); });
    public static UiMenuIcon Left
    {
        get;
    } = Draw(p =>
    {
        p.Line(3, 10, 17, 10);
        p.Path([new(9, 4), new(3, 10), new(9, 16)]);
    });
    public static UiMenuIcon Right
    {
        get;
    } = Draw(p =>
    {
        p.Line(3, 10, 17, 10);
        p.Path([new(11, 4), new(17, 10), new(11, 16)]);
    });
    public static UiMenuIcon Up
    {
        get;
    } = Draw(p =>
    {
        p.Line(10, 3, 10, 17);
        p.Path([new(4, 9), new(10, 3), new(16, 9)]);
    });
    public static UiMenuIcon Down
    {
        get;
    } = Draw(p =>
    {
        p.Line(10, 3, 10, 17);
        p.Path([new(4, 11), new(10, 17), new(16, 11)]);
    });
    public static UiMenuIcon ChevronDown { get; } = Draw(p => p.Path([new(4, 7), new(10, 13), new(16, 7)]));
    public static UiMenuIcon More
    {
        get;
    } = Draw(p =>
    {
        p.Disc(4, 10, 1.5f);
        p.Disc(10, 10, 1.5f);
        p.Disc(16, 10, 1.5f);
    });
    public static UiMenuIcon Clock
    {
        get;
    } = Draw(p =>
    {
        p.Box(2, 2, 16, 16, 8);
        p.Path([new(10, 5), new(10, 10), new(13, 12)]);
    });
    public static UiMenuIcon Bell
    {
        get;
    } = Draw(p =>
    {
        p.Path([new(3, 14), new(5, 11), new(5, 7), new(6, 4), new(9, 2), new(11, 2),
            new(14, 4), new(15, 7), new(15, 11), new(17, 14)], true);
        p.Path([new(8, 16), new(9, 17.5f), new(11, 17.5f), new(12, 16)]);
    });
    public static UiMenuIcon Archive
    {
        get;
    } = Draw(p =>
    {
        p.Box(2, 3, 16, 4, 1);
        p.Path([new(4, 7), new(4, 16), new(5, 17), new(15, 17), new(16, 16), new(16, 7)]);
        p.Line(8, 10, 12, 10);
    });
    public static UiMenuIcon Flag
    {
        get;
    } = Draw(p =>
    {
        p.Path([new(4, 18), new(4, 3), new(10, 3), new(11, 5), new(17, 5), new(17, 13),
            new(11, 13), new(10, 11), new(4, 11)]);
    });
    public static UiMenuIcon Edit
    {
        get;
    } = Draw(p =>
    {
        p.Path([new(3, 17), new(4, 13), new(14, 3), new(15.5f, 2), new(18, 4.5f),
            new(17, 6), new(7, 16)], true);
        p.Line(12, 5, 15, 8);
    });
    public static UiMenuIcon Copy
    {
        get;
    } = Draw(p =>
    {
        p.Box(7, 7, 11, 11, 2);
        p.Path([new(12, 5), new(12, 3), new(11, 2), new(4, 2), new(2, 4), new(2, 11), new(3, 12), new(5, 12)]);
    });
    public static UiMenuIcon Trash
    {
        get;
    } = Draw(p =>
    {
        p.Path([new(4, 5), new(5, 17), new(15, 17), new(16, 5)]);
        p.Line(2, 5, 18, 5);
        p.Line(7, 2, 13, 2);
        p.Line(8, 8, 8, 14);
        p.Line(12, 8, 12, 14);
    });
    public static UiMenuIcon Share
    {
        get;
    } = Draw(p =>
    {
        p.Path([new(6, 9), new(3, 9), new(3, 17), new(17, 17), new(17, 9), new(14, 9)]);
        p.Path([new(6, 6), new(10, 2), new(14, 6)]);
        p.Line(10, 2, 10, 13);
    });
    public static UiMenuIcon Download
    {
        get;
    } = Draw(p =>
    {
        p.Path([new(3, 13), new(3, 17), new(17, 17), new(17, 13)]);
        p.Path([new(6, 8), new(10, 12), new(14, 8)]);
        p.Line(10, 2, 10, 12);
    });
    public static UiMenuIcon Refresh
    {
        get;
    } = Draw(p =>
    {
        p.Path([new(17, 8), new(15, 5), new(12, 3), new(7, 3), new(4, 5), new(2, 10),
            new(4, 15), new(8, 17), new(12, 17), new(15, 15), new(17, 12)]);
        p.Path([new(17, 3), new(17, 8), new(12, 8)]);
    });
    public static UiMenuIcon Mail
    {
        get;
    } = Draw(p =>
    {
        p.Box(2, 4, 16, 12, 2.5f);
        p.Path([new(2, 6), new(10, 11), new(18, 6)]);
    });
    public static UiMenuIcon People
    {
        get;
    } = Draw(p =>
    {
        p.Box(4, 2, 7, 7, 3.5f);
        p.Path([new(2, 17), new(2, 15), new(4, 12), new(11, 12), new(13, 15), new(13, 17)]);
        p.Path([new(13, 3), new(15, 4), new(16, 6), new(15, 8), new(13, 9)]);
        p.Path([new(14, 12), new(17, 13), new(18, 15), new(18, 17)]);
    });
    public static UiMenuIcon Folder
    {
        get;
    } = Draw(p => p.Path([
        new(2, 4), new(8, 4), new(10, 6), new(17, 6), new(18, 7), new(18, 16), new(2, 16)], true));
    public static UiMenuIcon Save
    {
        get;
    } = Draw(p => p.Path([
        new(4, 3), new(16, 3), new(16, 18), new(10, 14), new(4, 18)], true));
    public static UiMenuIcon Link
    {
        get;
    } = Draw(p =>
    {
        p.Path([new(8, 12), new(12, 8)]);
        p.Path([new(6, 8), new(3, 11), new(2, 14), new(6, 18), new(9, 17), new(12, 14)]);
        p.Path([new(8, 6), new(11, 3), new(14, 2), new(18, 6), new(17, 9), new(14, 12)]);
    });
    public static UiMenuIcon Pointer
    {
        get;
    } = Draw(p => p.Path([
        new(4, 2), new(17, 12), new(10, 12), new(5, 17)], true));
    public static UiMenuIcon Type
    {
        get;
    } = Draw(p =>
    {
        p.Path([new(3, 7), new(3, 4), new(17, 4), new(17, 7)]);
        p.Line(10, 4, 10, 17);
        p.Line(6, 17, 14, 17);
    });
    public static UiMenuIcon Crop
    {
        get;
    } = Draw(p =>
    {
        p.Path([new(5, 2), new(5, 15), new(18, 15)]);
        p.Path([new(2, 5), new(15, 5), new(15, 18)]);
    });
    public static UiMenuIcon Layers
    {
        get;
    } = Draw(p =>
    {
        p.Path([new(2, 6), new(10, 2), new(18, 6), new(10, 10)], true);
        p.Path([new(2, 10), new(10, 14), new(18, 10)]);
        p.Path([new(2, 14), new(10, 18), new(18, 14)]);
    });
    public static UiMenuIcon Sun
    {
        get;
    } = Draw(p =>
    {
        p.Box(6, 6, 8, 8, 4);
        for (int i = 0; i < 8; i++)
        {
            var (y, x) = MathF.SinCos(i * MathF.PI / 4);
            p.Line(10 + x * 6.5f, 10 + y * 6.5f, 10 + x * 9, 10 + y * 9);
        }
    });
    public static UiMenuIcon Moon
    {
        get;
    } = Draw(p => p.Path([
        new(9, 2), new(5, 4), new(3, 7), new(2, 11), new(4, 15), new(9, 18),
        new(14, 17), new(18, 12), new(14, 13), new(10, 12), new(8, 8)], true));
    public static UiMenuIcon Adjust
    {
        get;
    } = Draw(p =>
    {
        p.Line(2, 5, 18, 5);
        p.Line(2, 10, 18, 10);
        p.Line(2, 15, 18, 15);
        p.Line(7, 3, 7, 7);
        p.Line(13, 8, 13, 12);
        p.Line(9, 13, 9, 17);
    });
}
