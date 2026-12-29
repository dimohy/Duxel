#import "Metal.h"
#import <QuartzCore/CATransaction.h>
#import <QuartzCore/CAShapeLayer.h>

// The inputs are Duxel drawing primitives, not NSViews. A separate layer
// keeps its original sRGB ink and coverage until Core Animation converts it
// into the destination space and blends it with the surface below.
typedef struct {
    float x, y, width, height, radius;
    uint32_t ink;
    int offset, maskWidth, maskHeight;
    float shadowRadius, shadowY, shadowOpacity, shadowSpread;
    float opacity, fillAlpha;
    int circular;
    float strokeWidth;
    float clipX, clipY, clipWidth, clipHeight;
    int excludeClip;
} DXPaintLayer;

static void applyCapsuleClip(CALayer *layer, DXPaintLayer p, BOOL flipped) {
    if (p.clipWidth == 0) {
        if (layer.mask) layer.mask = nil;
        return;
    }
    CAShapeLayer *mask = (CAShapeLayer *)layer.mask;
    if (!mask) {
        mask = [CAShapeLayer layer];
        mask.fillRule = kCAFillRuleEvenOdd;
        layer.mask = mask;
    }
    mask.contentsScale = layer.contentsScale;
    mask.frame = layer.bounds;
    CGMutablePathRef path = CGPathCreateMutable();
    if (p.excludeClip) CGPathAddRect(path,NULL,CGRectInset(layer.bounds,-1,-1));
    CGFloat y = flipped ? p.clipY : p.height-p.clipY-p.clipHeight;
    CGFloat r = MIN(p.clipWidth,p.clipHeight)/2;
    CGPathAddRoundedRect(path,NULL,CGRectMake(p.clipX,y,p.clipWidth,p.clipHeight),r,r);
    mask.path = path;
    CGPathRelease(path);
}

static CGImageRef inkMask(CGColorSpaceRef space, DXPaintLayer p, const uint8_t *alpha) {
    size_t n = (size_t)p.maskWidth * p.maskHeight;
    NSMutableData *image = [NSMutableData dataWithLength:n * 4];
    uint8_t *pixels = image.mutableBytes;
    for (size_t i=0; i<n; ++i) {
        unsigned a = (alpha[i] * (p.ink >> 24) + 127) / 255;
        for (int c=0; c<3; ++c)
            pixels[i*4+c] = (((p.ink >> (c*8)) & 255) * a + 127) / 255;
        pixels[i*4+3] = a;
    }
    CGDataProviderRef data = CGDataProviderCreateWithCFData((__bridge CFDataRef)image);
    CGImageRef bitmap = CGImageCreate(p.maskWidth,p.maskHeight,8,32,4*(size_t)p.maskWidth,
        space,(CGBitmapInfo)kCGImageAlphaPremultipliedLast,data,NULL,false,kCGRenderingIntentDefault);
    CGDataProviderRelease(data);
    return bitmap;
}

// Compare the coverage bytes, not their position in a particular upload.
// Adding a layer or changing a title earlier in the window shifts offsets.
static BOOL sameInk(DXPaintLayer a, const uint8_t *before, DXPaintLayer b, const uint8_t *after) {
    int left = a.offset, right = b.offset;
    a.offset = b.offset = 0;
    return !memcmp(&a,&b,sizeof(a)) && (!a.maskWidth ||
        !memcmp(before+left,after+right,(size_t)a.maskWidth*a.maskHeight));
}

static void presentInk(DXMetal *r, NSArray<NSData *> *frame) {
    CAMetalLayer *target = r.layer;
    NSData *geometry = frame[0], *coverage = frame[1];
    // DuxelView owns the common coordinate system for the presentation
    // surface, ink layers and optional AppKit subviews.
    CALayer *surface = target.superlayer;
    if (!target.device || !surface) return;
    const DXPaintLayer *items = geometry.bytes;
    const uint8_t *alpha = coverage.bytes;
    NSUInteger count = geometry.length / sizeof(DXPaintLayer);
    // The producer can replace a pending snapshot. Always diff against the
    // one actually committed on the main thread, even after a skipped frame.
    NSArray<NSData *> *shown = r.shownInk;
    const DXPaintLayer *old = shown[0].bytes;
    const uint8_t *mask = shown[1].bytes;
    NSUInteger previous = r.inkLayers.count, suffix = 0;
    if (previous != count) {
        while (suffix < MIN(count,previous) &&
               sameInk(old[previous-1-suffix],mask,items[count-1-suffix],alpha))
            ++suffix;
    }
    CGColorSpaceRef space = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
    [CATransaction begin];
    [CATransaction setDisableActions:YES];
    if (!r.inkLayers) r.inkLayers = [NSMutableArray new];
    // Preserve trailing controls when a raised thumb gains or sheds
    // material and shadow layers in the middle of the drawing order.
    while (r.inkLayers.count > count) {
        NSUInteger i = count - suffix;
        [r.inkLayers[i] removeFromSuperlayer];
        [r.inkLayers removeObjectAtIndex:i];
    }
    while (r.inkLayers.count < count) {
        NSUInteger i = r.inkLayers.count - suffix;
        CALayer *layer = [CALayer layer];
        layer.name = @"Duxel.Ink";
        if (suffix) [surface insertSublayer:layer below:r.inkLayers[i]];
        else [surface addSublayer:layer];
        [r.inkLayers insertObject:layer atIndex:i];
    }
    for (NSUInteger i=0; i<count; ++i) {
        CALayer *layer = r.inkLayers[i];
        DXPaintLayer p = items[i];
        CGFloat y = surface.geometryFlipped ? p.y : surface.bounds.size.height - p.y - p.height;
        CGRect bounds = CGRectMake(p.x, y, p.width, p.height);
        BOOL unchanged = i >= count - suffix ||
            (i < previous - suffix && sameInk(old[i],mask,p,alpha));
        if (unchanged && layer.contentsScale == target.contentsScale && CGRectEqualToRect(layer.frame,bounds))
            continue;
        layer.frame = bounds;
        layer.contentsScale = target.contentsScale;
        applyCapsuleClip(layer,p,surface.geometryFlipped);
        layer.cornerCurve = p.circular ? kCACornerCurveCircular : kCACornerCurveContinuous;
        layer.cornerRadius = p.radius;
        layer.opacity = p.opacity;
        layer.borderWidth = p.strokeWidth;
        layer.borderColor = NULL;
        layer.shadowRadius = p.shadowRadius;
        layer.shadowOffset = CGSizeMake(0, surface.geometryFlipped ? p.shadowY : -p.shadowY);
        layer.shadowOpacity = p.shadowOpacity > 0 ? 1 : 0;
        if (p.shadowOpacity > 0) {
            CGColorRef shadow = CGColorCreateGenericGray(0, p.shadowOpacity);
            layer.shadowColor = shadow;
            CGColorRelease(shadow);
        }
        // Both the contact and the ambient shadow follow the solid
        // outline. Deriving the contact shadow from composited alpha
        // would blur the antialiased edge a second time.
        if (p.shadowOpacity > 0 && !p.maskWidth) {
            CGRect bounds = CGRectInset(layer.bounds, -p.shadowSpread, -p.shadowSpread);
            CGFloat radius = MAX(0, p.radius + p.shadowSpread);
            CGPathRef path = CGPathCreateWithRoundedRect(bounds, radius, radius, NULL);
            layer.shadowPath = path;
            CGPathRelease(path);
        } else layer.shadowPath = NULL;
        if (p.maskWidth) {
            layer.backgroundColor = NULL;
            CGImageRef mask = inkMask(space,p,alpha+p.offset);
            layer.contents = (__bridge id)mask;
            CGImageRelease(mask);
        } else {
            layer.contents = nil;
            CGFloat rgb[4];
            for (int k=0; k<4; ++k) rgb[k] = ((p.ink >> (k*8)) & 255) / 255.0;
            if (p.fillAlpha >= 0) rgb[3] = p.fillAlpha;
            CGColorRef color = CGColorCreate(space,rgb);
            layer.backgroundColor = p.strokeWidth > 0 ? NULL : color;
            if (p.strokeWidth > 0) layer.borderColor = color;
            CGColorRelease(color);
        }
    }
    [CATransaction commit];
    r.shownInk = frame;
    CGColorSpaceRelease(space);
}

int dm_paint_layers(void *ptr, const DXPaintLayer *items, int count, const uint8_t *alpha, int length) {
    @autoreleasepool {
        if (!ptr || count < 0 || (count && !items) || length < 0 || (length && !alpha)) return 0;
        for (int i=0; i<count; ++i) {
            DXPaintLayer p = items[i];
            if (!isfinite(p.x) || !isfinite(p.y) || !(p.width > 0) || !(p.height > 0) ||
                !isfinite(p.width) || !isfinite(p.height) || !isfinite(p.radius) || p.radius < 0 ||
                !isfinite(p.shadowRadius) || p.shadowRadius < 0 || !isfinite(p.shadowY) ||
                !isfinite(p.shadowSpread) || MIN(p.width,p.height) + 2 * p.shadowSpread <= 0 ||
                !(p.shadowOpacity >= 0 && p.shadowOpacity <= 1) || !(p.opacity >= 0 && p.opacity <= 1) ||
                !(p.fillAlpha == -1 || (p.fillAlpha >= 0 && p.fillAlpha <= 1)) ||
                !isfinite(p.clipX) || !isfinite(p.clipY) || !isfinite(p.clipWidth) || !isfinite(p.clipHeight) ||
                p.clipWidth < 0 || p.clipHeight < 0 || (p.clipWidth == 0) != (p.clipHeight == 0) ||
                !(p.strokeWidth >= 0) || !isfinite(p.strokeWidth) || (p.maskWidth && p.strokeWidth) ||
                p.maskWidth < 0 || p.maskHeight < 0 || (p.maskWidth == 0) != (p.maskHeight == 0) ||
                p.offset < 0 || p.offset > length ||
                (int64_t)p.maskWidth*p.maskHeight > length-p.offset) return 0;
        }
        DXMetal *r = metal(ptr);
        NSData *geometry = [NSData dataWithBytes:items length:sizeof(DXPaintLayer)*(size_t)count];
        NSData *coverage = [NSData dataWithBytes:alpha length:(size_t)length];
        // Do not call into an AppKit run loop from the render thread. Keep
        // only the newest immutable set, including an empty set on removal.
        @synchronized(r) {
            BOOL queued = r.pendingInk != nil;
            r.pendingInk = @[geometry,coverage];
            if (queued) return 1;
        }
        dispatch_async(dispatch_get_main_queue(),^{
            NSArray<NSData *> *frame;
            @synchronized(r) { frame = r.pendingInk; r.pendingInk = nil; }
            presentInk(r,frame);
        });
        return 1;
    }
}
