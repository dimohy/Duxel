#import "CoreTextBridge.h"

// The builder owns all temporary native objects. dx_shape returns contiguous,
// borrowed UTF-16 line/glyph records, copied into Duxel before dx_releaseText.
typedef struct { int start,length,newline; float ascent,descent,advance,trimmed; } DXLine;
typedef struct { float primary,secondary; int rtl; } DXCaret;
typedef struct { int style,first,count,rtl; const char *fallback; float size,origin; } DXRun;
typedef struct { uint32_t glyph; int index; float advance,offset,rise,x,y; } DXGlyph;
typedef struct { int index; float width,height,baseline; } DXObject;
typedef struct {
    const DXLine *lines;
    const DXCaret *carets;
    const DXGlyph *glyphs;
    const DXRun *runs;
    int lineCount,runCount;
} DXParagraphData;

@interface DXParagraph : NSObject
@property(nonatomic,strong) NSMutableAttributedString *text;
@property(nonatomic,strong) NSMutableData *lines, *glyphs, *runs, *carets;
@property(nonatomic,strong) NSMutableArray<NSFont *> *faces;
@property(nonatomic,strong) NSMutableArray<NSData *> *fallbacks;
@end
@implementation DXParagraph
@end

static NSString *const styleKey = @"DuxelStyleIndex";

void *dx_paragraph(const unichar *value, int length, int rtl) {
    @autoreleasepool {
        DXParagraph *p = [DXParagraph new];
        NSString *text = length ? [[NSString alloc] initWithCharacters:value length:length] : @"";
        if (!text) return NULL;
        NSMutableParagraphStyle *style = [NSMutableParagraphStyle new];
        style.baseWritingDirection = rtl ? NSWritingDirectionRightToLeft : NSWritingDirectionLeftToRight;
        p.text = [[NSMutableAttributedString alloc] initWithString:text attributes:@{NSParagraphStyleAttributeName:style}];
        p.faces = [NSMutableArray array];
        p.fallbacks = [NSMutableArray array];
        p.lines = [NSMutableData data];
        p.glyphs = [NSMutableData data];
        p.runs = [NSMutableData data];
        p.carets = [NSMutableData data];
        return (__bridge_retained void *)p;
    }
}

void dx_releaseText(void *ref) {
    if (ref) CFRelease(ref);
}

int dx_style(void *ref, int start, int length, const char *path, const char *secondary, float size,
             int simulation, float tracking, const char *language, const uint32_t *features, int count) {
    @autoreleasepool {
        DXParagraph *p = (__bridge DXParagraph *)ref;
        NSFont *font = dx_face(path,secondary,size,simulation);
        if (!font) return 0;
        if (count) {
            NSMutableArray *settings = [NSMutableArray arrayWithCapacity:count];
            for (int i=0;i<count;i++) {
                NSString *tag = [[NSString alloc] initWithBytes:features+2*i length:4 encoding:NSASCIIStringEncoding];
                [settings addObject:@{(__bridge NSString *)kCTFontOpenTypeFeatureTag:tag,
                                      (__bridge NSString *)kCTFontOpenTypeFeatureValue:@(features[2*i+1])}];
            }
            NSFontDescriptor *desc = [font.fontDescriptor fontDescriptorByAddingAttributes:
                @{NSFontFeatureSettingsAttribute:settings}];
            font = [NSFont fontWithDescriptor:desc size:size];
            if (!font) return 0;
        }
        NSMutableDictionary *a = [@{NSFontAttributeName:font,styleKey:@(p.faces.count)} mutableCopy];
        if (tracking) a[NSKernAttributeName] = @(tracking);
        if (language && *language)
            a[(__bridge NSString *)kCTLanguageAttributeName] = [NSString stringWithUTF8String:language];
        [p.faces addObject:font];
        [p.text addAttributes:a range:NSMakeRange(start,length)];
        return 1;
    }
}

static CGFloat objectWidth(void *v) { return ((DXObject *)v)->width; }
static CGFloat objectAscent(void *v) { return ((DXObject *)v)->baseline; }
static CGFloat objectDescent(void *v) { return ((DXObject *)v)->height - ((DXObject *)v)->baseline; }
static void releaseObject(void *v) { free(v); }

static BOOL attachObject(DXParagraph *p, DXObject object) {
    DXObject *copy = malloc(sizeof(object));
    if (!copy) return NO;
    *copy = object;
    CTRunDelegateCallbacks cb = {kCTRunDelegateVersion1,releaseObject,objectAscent,objectDescent,objectWidth};
    CTRunDelegateRef delegate = CTRunDelegateCreate(&cb,copy);
    if (!delegate) { free(copy); return NO; }
    [p.text addAttribute:(__bridge NSString *)kCTRunDelegateAttributeName value:(__bridge id)delegate
                   range:NSMakeRange(object.index,1)];
    CFRelease(delegate);
    return YES;
}

static void appendRun(DXParagraph *p, CTRunRef run, DXCaret *carets, int start, int end, float baseline) {
    NSDictionary *attrs = (__bridge NSDictionary *)CTRunGetAttributes(run);
    int style = [attrs[styleKey] intValue];
    NSFont *face = attrs[NSFontAttributeName];
    int backwards = !!(CTRunGetStatus(run)&kCTRunStatusRightToLeft);
    CFRange range = CTRunGetStringRange(run);
    for (int i=MAX(start,range.location);i<MIN(end,range.location+range.length);i++)
        carets[i-start].rtl = backwards;
    int n = (int)CTRunGetGlyphCount(run);
    if (!n || attrs[(__bridge NSString *)kCTRunDelegateAttributeName]) return;
    const char *substitute = NULL;
    if (![face.fontName isEqualToString:p.faces[style].fontName]) {
        NSString *key = dx_fallbackKey(face);
        NSData *name = [NSData dataWithBytes:key.UTF8String length:strlen(key.UTF8String)+1];
        [p.fallbacks addObject:name];
        substitute = name.bytes;
    }
    DXRun record = {style,(int)(p.glyphs.length/sizeof(DXGlyph)),n,backwards,substitute,face.pointSize,0};
    const CGGlyph *ids = CTRunGetGlyphsPtr(run);
    const CFIndex *indices = CTRunGetStringIndicesPtr(run);
    const CGSize *widths = CTRunGetAdvancesPtr(run);
    const CGPoint *points = CTRunGetPositionsPtr(run);
    float cursor = 0;
    NSUInteger offset = p.glyphs.length;
    [p.glyphs increaseLengthBy:n*sizeof(DXGlyph)];
    DXGlyph *dst = (DXGlyph *)((uint8_t *)p.glyphs.mutableBytes+offset);
    for (int i=0;i<n;i++) {
        CGGlyph glyph;
        CFIndex index;
        CGSize width;
        CGPoint point;
        CFRange one = CFRangeMake(i,1);
        if (ids) glyph=ids[i]; else CTRunGetGlyphs(run,one,&glyph);
        if (indices) index=indices[i]; else CTRunGetStringIndices(run,one,&index);
        if (widths) width=widths[i]; else CTRunGetAdvances(run,one,&width);
        if (points) point=points[i]; else CTRunGetPositions(run,one,&point);
        if (!i) record.origin = cursor = point.x;
        dst[i] = (DXGlyph){glyph,(int)MAX(start,MIN(index,end-1)),fabs(width.width),
                           point.x-cursor,point.y,point.x,baseline-point.y};
        cursor += width.width;
    }
    [p.runs appendBytes:&record length:sizeof(record)];
}

int dx_shape(void *ref, float width, int justify, const DXObject *objects, int count, DXParagraphData *data) {
    @autoreleasepool {
        DXParagraph *p = (__bridge DXParagraph *)ref;
        for (int i=0;i<count;i++) if (!attachObject(p,objects[i])) return 0;
        NSString *text = p.text.string;
        CTTypesetterRef typesetter = CTTypesetterCreateWithAttributedString((__bridge CFAttributedStringRef)p.text);
        if (!typesetter) return 0;
        float top = 0;
        int length = (int)text.length, start = 0, hard = 0;
        while (YES) {
            if (hard<=start) {
                hard=start;
                while (hard<length) {
                    unichar ch=[text characterAtIndex:hard];
                    if (ch=='\r'||ch=='\n') break;
                    hard++;
                }
            }
            int end = hard;
            if (hard>start && isfinite(width)) {
                CFIndex n = CTTypesetterSuggestLineBreak(typesetter,start,MAX(0,width));
                if (n<1) n=[text rangeOfComposedCharacterSequenceAtIndex:start].length;
                end=MIN(hard,start+n);
            }
            int newline = end==hard && end<length ?
                ([text characterAtIndex:end]=='\r' && end+1<length && [text characterAtIndex:end+1]=='\n' ? 2 : 1) : 0;
            int style = length ? [[p.text attribute:styleKey atIndex:MIN(length-1,start) effectiveRange:NULL] intValue] : 0;
            CTFontRef font = (__bridge CTFontRef)p.faces[style];
            DXLine row = {start,end-start,newline,CTFontGetAscent(font),CTFontGetDescent(font),0,0};
            NSUInteger offset = p.carets.length;
            [p.carets increaseLengthBy:(end-start+1)*sizeof(DXCaret)];
            DXCaret *carets = (DXCaret *)((uint8_t *)p.carets.mutableBytes+offset);
            if (end>start) {
                CTLineRef line = CTTypesetterCreateLine(typesetter,CFRangeMake(start,end-start));
                if (!line) { CFRelease(typesetter); return 0; }
                if (justify && end<hard && width>0) {
                    CTLineRef adjusted = CTLineCreateJustifiedLine(line,1,width);
                    if (adjusted) { CFRelease(line); line = adjusted; }
                }
                CGFloat up,down;
                row.advance = MAX(0,CTLineGetTypographicBounds(line,&up,&down,NULL));
                row.trimmed = MAX(0,row.advance-CTLineGetTrailingWhitespaceWidth(line));
                row.ascent = MAX(row.ascent,up);
                row.descent = MAX(row.descent,down);
                for (int i=start;i<=end;i++) {
                    CGFloat secondary = 0;
                    CGFloat x = CTLineGetOffsetForStringIndex(line,i,&secondary);
                    carets[i-start] = (DXCaret){x,secondary,0};
                }
                for (id run in (__bridge NSArray *)CTLineGetGlyphRuns(line))
                    appendRun(p,(__bridge CTRunRef)run,carets,start,end,top+row.ascent);
                CFRelease(line);
            }
            [p.lines appendBytes:&row length:sizeof(row)];
            top += row.ascent+row.descent;
            if (end==length) break;
            start = end+newline;
        }
        CFRelease(typesetter);
        *data = (DXParagraphData){p.lines.bytes,p.carets.bytes,p.glyphs.bytes,p.runs.bytes,
            (int)(p.lines.length/sizeof(DXLine)),(int)(p.runs.length/sizeof(DXRun))};
        return 1;
    }
}

// Paint the glyphs selected by the typesetter, including fallback runs, at the
// original fractional locations. Reshaping substrings would break joining scripts.
int dx_paintRun(const char *path, float size, int simulation, const DXGlyph *records, int count,
                DXTextMode mode, DuxelText *out) {
    @autoreleasepool {
        *out = (DuxelText){0};
        if (!count) return 1;
        CTFontRef font = (__bridge CTFontRef)dx_face(path,NULL,size,simulation);
        if (!font) return 0;
        if (mode == DXOutline) {
            NSMutableData *paths = [NSMutableData data];
            for (int i=0;i<count;i++) {
                CGAffineTransform t = CGAffineTransformMake(1,0,0,-1,records[i].x,records[i].y);
                CGPathRef path = CTFontCreatePathForGlyph(font,records[i].glyph,&t);
                if (path) {
                    dx_appendPath(paths,path,i);
                    CGPathRelease(path);
                }
            }
            if (paths.length) {
                out->pixels = malloc(paths.length);
                if (!out->pixels) return 0;
                memcpy(out->pixels,paths.bytes,paths.length);
                out->curveCount = (int)(paths.length/sizeof(DuxelCurve));
            }
            return 1;
        }
        NSMutableData *indices = [NSMutableData dataWithLength:sizeof(CGGlyph)*count];
        NSMutableData *locations = [NSMutableData dataWithLength:sizeof(CGPoint)*count];
        NSMutableData *boxes = [NSMutableData dataWithLength:sizeof(CGRect)*count];
        CGGlyph *glyphs = indices.mutableBytes;
        CGPoint *positions = locations.mutableBytes;
        CGRect *rects = boxes.mutableBytes;
        for (int i=0;i<count;i++) glyphs[i] = records[i].glyph;
        CTFontGetBoundingRectsForGlyphs(font,kCTFontOrientationHorizontal,glyphs,rects,count);
        CGRect ink = CGRectNull;
        for (int i=0;i<count;i++)
            if (!CGRectIsEmpty(rects[i])) ink = CGRectUnion(ink,CGRectOffset(rects[i],records[i].x,-records[i].y));
        if (CGRectIsNull(ink)) return 1;
        double left = floor(CGRectGetMinX(ink))-1, top = floor(-CGRectGetMaxY(ink))-1;
        double w = ceil(CGRectGetMaxX(ink))+1-left, h = ceil(-CGRectGetMinY(ink))+1-top;
        if (!isfinite(w*h) || w<1 || h<1 || w*h>INT_MAX/4) return 0;
        for (int i=0;i<count;i++)
            positions[i] = CGPointMake(records[i].x-left,h-records[i].y+top);
        unsigned char *pixels = calloc((size_t)w,(size_t)h);
        if (!pixels) return 0;
        CGContextRef gc = dx_mask(pixels,w,h,mode);
        if (!gc) { free(pixels); return 0; }
        CTFontDrawGlyphs(font,glyphs,positions,count,gc);
        dx_finishMask(gc,pixels,(size_t)w*h,mode);
        out->width=w;
        out->height=h;
        out->originX=left;
        out->baseline=-top;
        out->pixels=pixels;
        return 1;
    }
}
