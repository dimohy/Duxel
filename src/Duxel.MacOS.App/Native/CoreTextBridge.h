#import <AppKit/AppKit.h>
#import <CoreText/CoreText.h>

typedef struct {
    int width, height;
    float baseline, ascent, descent, leading, advance, originX, underline, thickness;
    unsigned char *pixels;
    int curveCount;
} DuxelText;

typedef struct {
    float x0,y0,x1,y1,x2,y2,x3,y3;
    int cubic, glyph;
} DuxelCurve;

typedef enum { DXMeasure, DXLightInk, DXOutline, DXDarkInk } DXTextMode;
CGContextRef dx_mask(unsigned char *pixels, size_t width, size_t height, DXTextMode mode);
void dx_finishMask(CGContextRef gc, unsigned char *pixels, size_t length, DXTextMode mode);

NSFont *dx_face(const char *path, const char *secondary, float size, int simulation);
NSString *dx_fallbackKey(NSFont *font);
void dx_appendPath(NSMutableData *storage, CGPathRef path, int glyph);
