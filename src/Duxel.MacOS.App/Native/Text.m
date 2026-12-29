#import "CoreTextBridge.h"
#import <ImageIO/ImageIO.h>

void dx_appendPath(NSMutableData *storage, CGPathRef path, int glyph) {
    __block CGPoint start = CGPointZero, last = CGPointZero;
    CGPathApplyWithBlock(path, ^(const CGPathElement *element) {
        CGPoint a = last, b = last, c, d;
        const CGPoint *p = element->points;
        int cubic = 0;
        switch (element->type) {
            case kCGPathElementMoveToPoint:
                last = start = p[0];
                return;
            case kCGPathElementAddLineToPoint: c = d = p[0]; break;
            case kCGPathElementAddQuadCurveToPoint:
                d = p[1];
                b = CGPointMake((a.x+2*p[0].x)/3,(a.y+2*p[0].y)/3);
                c = CGPointMake((d.x+2*p[0].x)/3,(d.y+2*p[0].y)/3);
                cubic = 1;
                break;
            case kCGPathElementAddCurveToPoint:
                b = p[0]; c = p[1]; d = p[2]; cubic = 1;
                break;
            case kCGPathElementCloseSubpath:
                if (CGPointEqualToPoint(last,start)) return;
                c = d = start;
                break;
        }
        DuxelCurve curve = {a.x,a.y,b.x,b.y,c.x,c.y,d.x,d.y,cubic,glyph};
        [storage appendBytes:&curve length:sizeof(curve)];
        last = d;
    });
}

static BOOL outlines(CTLineRef line, DuxelText *text) {
    NSMutableData *storage = [NSMutableData data];
    int glyphIndex = 0;
    for (id item in (__bridge NSArray *)CTLineGetGlyphRuns(line)) {
        CTRunRef run = (__bridge CTRunRef)item;
        CTFontRef font = CFDictionaryGetValue(CTRunGetAttributes(run),kCTFontAttributeName);
        for (CFIndex i=0; i<CTRunGetGlyphCount(run); i++, glyphIndex++) {
            CGGlyph glyph;
            CGPoint pos;
            CTRunGetGlyphs(run,CFRangeMake(i,1),&glyph);
            CTRunGetPositions(run,CFRangeMake(i,1),&pos);
            CGAffineTransform t = CGAffineTransformMake(1,0,0,-1,pos.x,text->baseline-pos.y);
            CGPathRef path = CTFontCreatePathForGlyph(font,glyph,&t);
            if (!path) continue;
            dx_appendPath(storage,path,glyphIndex);
            CGPathRelease(path);
        }
    }
    if (storage.length) {
        text->pixels = malloc(storage.length);
        if (!text->pixels) return NO;
        memcpy(text->pixels,storage.bytes,storage.length);
        text->curveCount = (int)(storage.length/sizeof(DuxelCurve));
    }
    return YES;
}

// Private system substitutions cannot be reopened by PostScript name. Preserve
// the descriptor Core Text chose, once per actual fallback face (not per run).
static NSMutableDictionary<NSString *, NSFontDescriptor *> *fallbackFaces(void) {
    static NSMutableDictionary *faces;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ faces = [NSMutableDictionary dictionary]; });
    return faces;
}

NSString *dx_fallbackKey(NSFont *font) {
    NSString *key = [@"ct:" stringByAppendingString:font.fontName];
    NSMutableDictionary *faces = fallbackFaces();
    @synchronized (faces) {
        if (!faces[key]) faces[key] = font.fontDescriptor;
    }
    return key;
}

static NSFont *resolveFace(NSString *name, CGFloat size) {
    if ([name hasPrefix:@"ct:"]) {
        NSMutableDictionary *faces = fallbackFaces();
        NSFontDescriptor *descriptor;
        @synchronized (faces) { descriptor = faces[name]; }
        return descriptor ? [NSFont fontWithDescriptor:descriptor size:size] : nil;
    }
    if ([name isEqualToString:@"/System/Library/Fonts/SFNS.ttf"]) return [NSFont systemFontOfSize:size];
    if ([name isEqualToString:@"system:medium"]) return [NSFont systemFontOfSize:size weight:NSFontWeightMedium];
    if ([name isEqualToString:@"system:semibold"]) return [NSFont systemFontOfSize:size weight:NSFontWeightSemibold];
    if ([name isEqualToString:@"system:bold"]) return [NSFont boldSystemFontOfSize:size];
    if ([name isEqualToString:@"system:mono"]) return [NSFont monospacedSystemFontOfSize:size weight:NSFontWeightRegular];
    if ([name isEqualToString:@"system:italic"]) return [NSFontManager.sharedFontManager
        convertFont:[NSFont systemFontOfSize:size] toHaveTrait:NSItalicFontMask];
    static NSCache<NSString *,id> *descriptors;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ descriptors = [NSCache new]; descriptors.countLimit = 128; });
    id descriptor = [descriptors objectForKey:name];
    if (!descriptor) {
        NSURL *url = [NSURL fileURLWithPath:name];
        NSArray *faces = CFBridgingRelease(CTFontManagerCreateFontDescriptorsFromURL((__bridge CFURLRef)url));
        descriptor = faces.firstObject;
        if (descriptor) [descriptors setObject:descriptor forKey:name];
    }
    if (!descriptor) return nil;
    return CFBridgingRelease(CTFontCreateWithFontDescriptor((__bridge CTFontDescriptorRef)descriptor, size, NULL));
}

static NSFont *face(const char *path, float size, int simulation) {
    if (!path || !isfinite(size) || size <= 0) return nil;
    NSString *name = [NSString stringWithUTF8String:path];
    NSFont *font = resolveFace(name, size);
    if (!font || simulation == 0) return font;
    CTFontSymbolicTraits traits = ((simulation & 1) ? kCTFontItalicTrait : 0) | ((simulation & 2) ? kCTFontBoldTrait : 0);
    CTFontRef transformed = CTFontCreateCopyWithSymbolicTraits((__bridge CTFontRef)font, 0, NULL, traits, traits);
    if (transformed) return CFBridgingRelease(transformed);
    if (simulation & 2) {
        CTFontRef bold = CTFontCreateCopyWithSymbolicTraits((__bridge CTFontRef)font, 0, NULL, kCTFontBoldTrait, kCTFontBoldTrait);
        if (bold) font = CFBridgingRelease(bold);
    }
    if (!(simulation & 1)) return font;
    CGAffineTransform shear = CGAffineTransformMake(1,0,0.2,1,0,0);
    return CFBridgingRelease(CTFontCreateCopyWithAttributes((__bridge CTFontRef)font, 0, &shear, NULL));
}

NSFont *dx_face(const char *path, const char *secondary, float size, int simulation) {
    NSFont *font = face(path,size,simulation);
    if (!font || !secondary) return font;
    NSFont *fallback = face(secondary,size,0);
    if (!fallback) return nil;
    NSFontDescriptor *descriptor = [font.fontDescriptor fontDescriptorByAddingAttributes:
        @{NSFontCascadeListAttribute:@[fallback.fontDescriptor]}];
    return [NSFont fontWithDescriptor:descriptor size:size];
}

// Layout and paint share one Core Text line. Coordinates in the returned mask are top-down.
// Preserve Core Text's smoothing on opaque light backgrounds without
// storing a colour-specific texture. A dark-on-light mask is inverted once.
CGContextRef dx_mask(unsigned char *pixels, size_t width, size_t height, DXTextMode mode) {
    BOOL darkInk = mode == DXDarkInk;
    CGColorSpaceRef gray = darkInk ? CGColorSpaceCreateDeviceGray() : NULL;
    if (darkInk) memset(pixels,255,width*height);
    CGContextRef gc = CGBitmapContextCreate(pixels,width,height,8,width,gray,
        (CGBitmapInfo)(darkInk ? kCGImageAlphaNone : kCGImageAlphaOnly));
    if (gray) CGColorSpaceRelease(gray);
    if (!gc) return NULL;
    CGContextSetShouldAntialias(gc,true);
    CGContextSetShouldSmoothFonts(gc,true);
    CGContextSetGrayFillColor(gc,darkInk ? 0 : 1,1);
    return gc;
}

void dx_finishMask(CGContextRef gc, unsigned char *pixels, size_t length, DXTextMode mode) {
    CGContextRelease(gc);
    if (mode == DXDarkInk)
        for (size_t i=0; i<length; i++) pixels[i] = 255-pixels[i];
}

int dx_text(const char *path, const char *secondary, int simulation, const unichar *text, int length,
            float size, float tracking, int rtl, DXTextMode mode, float offsetX, DuxelText *output) {
    @autoreleasepool {
        NSFont *font = dx_face(path, secondary, size, simulation);
        if (!font) return 0;
        CTFontRef ct = (__bridge CTFontRef)font;
        CGFloat ascent = CTFontGetAscent(ct), descent = CTFontGetDescent(ct);
        *output = (DuxelText){.ascent = ascent, .descent = descent, .leading = CTFontGetLeading(ct),
            .underline = -CTFontGetUnderlinePosition(ct), .thickness = CTFontGetUnderlineThickness(ct)};
        if (!length) {
            output->baseline = ceil(ascent);
            output->height = ceil(ascent) + ceil(descent);
            return 1;
        }
        NSString *s = [[NSString alloc] initWithCharacters:text length:length];
        NSMutableDictionary *attributes = [@{NSFontAttributeName:font, NSForegroundColorAttributeName:mode == DXDarkInk ? NSColor.blackColor : NSColor.whiteColor} mutableCopy];
        if (tracking != 0) attributes[NSKernAttributeName] = @(tracking);
        if (rtl) attributes[NSWritingDirectionAttributeName] = @[@(NSWritingDirectionRightToLeft | NSWritingDirectionEmbedding)];
        NSAttributedString *attributed = [[NSAttributedString alloc] initWithString:s attributes:attributes];
        CTLineRef line = CTLineCreateWithAttributedString((__bridge CFAttributedStringRef)attributed);
        if (!line) return 0;
        CGFloat up, down;
        CGFloat advance = CTLineGetTypographicBounds(line, &up, &down, NULL);
        CGRect ink = CTLineGetBoundsWithOptions(line, kCTLineBoundsUseGlyphPathBounds);
        if (CGRectIsNull(ink)) ink = CGRectZero;
        CGFloat left = MIN(0, floor(CGRectGetMinX(ink)));
        CGFloat baseline = ceil(MAX(MAX(up,ascent),CGRectGetMaxY(ink)));
        CGFloat width = ceil(MAX(advance, CGRectGetMaxX(ink))) - left;
        CGFloat height = baseline + ceil(MAX(MAX(down,descent),-CGRectGetMinY(ink)));
        if (!isfinite(width) || !isfinite(height) || width > INT_MAX || height > INT_MAX
            || width < 0 || height < 0 || width * height > INT_MAX / 4) {
            CFRelease(line);
            return 0;
        }
        output->originX = left;
        output->width = (int)width;
        output->height = (int)height;
        output->baseline = baseline;
        output->advance = MAX(advance,0);
        if (mode == DXOutline) {
            if (!outlines(line,output)) { CFRelease(line); return 0; }
        } else if (mode != DXMeasure && width && height) {
            unsigned char *pixels = calloc((size_t)width, (size_t)height);
            if (!pixels) { CFRelease(line); return 0; }
            CGContextRef context = dx_mask(pixels,width,height,mode);
            if (!context) { free(pixels); CFRelease(line); return 0; }
            // A centered title on pixel-aligned edges has an integral or
            // half-integral center. The cache stores the horizontal phase
            // at 1/64 px. Recover the exact origin from the line advance
            // before Core Text quantizes individual glyph positions.
            CGFloat origin = offsetX;
            if (offsetX != 0) {
                CGFloat span = advance + 2 * offsetX;
                if (fabs(span - round(span)) <= 1.0 / 64)
                    origin = (round(span) - advance) / 2;
            }
            // Preserve overhangs in the unchanged layout bounds.
            if (CGRectGetMinX(ink)+origin < left || CGRectGetMaxX(ink)+origin > left+width)
                origin = 0;
            CGContextSetTextPosition(context, origin-left, height - baseline);
            CTLineDraw(line, context);
            dx_finishMask(context,pixels,(size_t)width*height,mode);
            output->pixels = pixels;
        }
        CFRelease(line);
        return 1;
    }
}

int dx_image(const char *path, int *width, int *height, unsigned char **data) {
    @autoreleasepool {
        NSURL *url = [NSURL fileURLWithPath:[NSString stringWithUTF8String:path]];
        CGImageSourceRef source = CGImageSourceCreateWithURL((__bridge CFURLRef)url, NULL);
        if (!source) return 0;
        CGImageRef image = CGImageSourceCreateImageAtIndex(source, 0, NULL);
        CFRelease(source);
        if (!image) return 0;
        size_t w = CGImageGetWidth(image), h = CGImageGetHeight(image);
        if (!w || !h || h > (INT_MAX/4) / w) { CGImageRelease(image); return 0; }
        unsigned char *pixels = calloc(h, w * 4);
        if (!pixels) { CGImageRelease(image); return 0; }
        CGColorSpaceRef rgb = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
        CGContextRef ctx = CGBitmapContextCreate(pixels, w, h, 8, w * 4, rgb, kCGImageAlphaPremultipliedLast | kCGBitmapByteOrder32Big);
        CGColorSpaceRelease(rgb);
        if (!ctx) { free(pixels); CGImageRelease(image); return 0; }
        CGContextDrawImage(ctx, CGRectMake(0, 0, w, h), image);
        CGContextRelease(ctx);
        CGImageRelease(image);
        *width = (int)w; *height = (int)h; *data = pixels;
        return 1;
    }
}
void dx_free(void *pixels) { free(pixels); }
