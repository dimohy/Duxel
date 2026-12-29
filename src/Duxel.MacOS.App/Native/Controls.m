// Draw only this app's own controls, in a temporary view outside the content
// bounds. Attaching the view to the real window preserves AppKit's active state.
#import "Controls.h"

NSControl *dx_make_control(DXCell cell, NSString *caption, float value) {
    NSString *title = caption ?: @"";
    BOOL on = cell.state & 1;
    switch (cell.kind) {
        case 0: case 1: case 14: {
            NSButton *button = [NSButton buttonWithTitle:title target:nil action:NULL];
            button.bezelStyle = NSBezelStylePush;
#if __MAC_OS_X_VERSION_MAX_ALLOWED >= 260000
            if (cell.kind == 14) {
                if (@available(macOS 26.0,*)) button.bezelStyle = NSBezelStyleGlass;
            }
#endif
            if (cell.kind == 1) {
                if (!caption || cell.state >= 4) button.bezelColor = NSColor.controlAccentColor;
            }
            return button;
        }
        case 2: case 3: {
            NSButton *button = cell.kind == 2 ?
                [NSButton checkboxWithTitle:title target:nil action:NULL] :
                [NSButton radioButtonWithTitle:title target:nil action:NULL];
            button.state = on ? NSControlStateValueOn : NSControlStateValueOff;
            return button;
        }
        case 4: {
            NSSwitch *toggle = [NSSwitch new];
            toggle.state = on ? NSControlStateValueOn : NSControlStateValueOff;
            return toggle;
        }
        case 5: {
            NSTextField *field = [[NSTextField alloc] initWithFrame:NSZeroRect];
            field.bezeled = YES;
            field.bezelStyle = NSTextFieldRoundedBezel;
            return field;
        }
        case 6: return [[NSStepper alloc] initWithFrame:NSZeroRect];
        case 7: {
            NSPopUpButton *popUp = [[NSPopUpButton alloc] initWithFrame:NSZeroRect pullsDown:NO];
            [popUp addItemWithTitle:title];
            return popUp;
        }
        case 8: return [[NSComboBox alloc] initWithFrame:NSZeroRect];
        case 9: {
            NSSearchField *field = [[NSSearchField alloc] initWithFrame:NSZeroRect];
            field.placeholderString = title;
            return field;
        }
        case 10: case 11: {
            NSTextField *label = [NSTextField labelWithString:title];
            label.font = cell.kind == 11 ? [NSFont systemFontOfSize:16 weight:NSFontWeightSemibold]
                                         : [NSFont systemFontOfSize:13];
            return label;
        }
        case 12: {
            NSArray<NSString *> *labels = [title componentsSeparatedByString:@"\x1f"];
            NSSegmentedControl *segments = [NSSegmentedControl segmentedControlWithLabels:labels
                trackingMode:NSSegmentSwitchTrackingSelectOne target:nil action:NULL];
            segments.segmentStyle = NSSegmentStyleAutomatic;
            segments.selectedSegment = (NSInteger)value;
            return segments;
        }
        case 13:
            return [NSSlider sliderWithValue:value minValue:0 maxValue:1 target:nil action:NULL];
        default: return nil;
    }
}

// Capturing a field's entire view draws both its bezel and its
// backing layer. Draw the cell once in its own coordinate system.
static BOOL drawCellOnly(int kind) { return kind == 5 || kind == 8 || kind == 9; }

static void drawField(NSControl *field, CGContextRef cg) {
    [NSGraphicsContext saveGraphicsState];
    CGContextSaveGState(cg);
    CGContextTranslateCTM(cg,NSMinX(field.frame),field.flipped ? NSMaxY(field.frame) : NSMinY(field.frame));
    if (field.flipped) CGContextScaleCTM(cg,1,-1);
    NSGraphicsContext.currentContext = [NSGraphicsContext graphicsContextWithCGContext:cg flipped:field.flipped];
    [field.cell drawWithFrame:field.bounds inView:field];
    CGContextRestoreGState(cg);
    [NSGraphicsContext restoreGraphicsState];
}

// A slider's soft contact shadow is applied by the window compositor.
// Recreate it behind the control from AppKit's own knob geometry.
static void drawKnobShadow(NSSlider *slider, CGContextRef cg, int scale) {
    NSSliderCell *cell = (NSSliderCell *)slider.cell;
    NSRect knob = [slider convertRect:[cell knobRectFlipped:slider.flipped] toView:slider.superview];
    if (NSIsEmptyRect(knob)) return;
    CGFloat radius = knob.size.height / 2;
    CGColorRef shadow = CGColorCreateGenericGray(0,.10);
    CGContextSaveGState(cg);
    // Cast the shadow into the texture without painting the solid caster.
    CGFloat shift = slider.frame.size.width + knob.size.width + 2*NSMinX(slider.frame);
    knob.origin.x -= shift;
    CGContextSetShadowWithColor(cg,CGSizeMake(shift*scale,-8*scale),19*scale,shadow);
    CGPathRef path = CGPathCreateWithRoundedRect(knob,radius,radius,NULL);
    CGContextAddPath(cg,path);
    CGContextFillPath(cg);
    CGPathRelease(path);
    CGContextRestoreGState(cg);
    CGColorRelease(shadow);
}

// AppKit's compositor covers partially filled accent edges differently
// from a bitmap context. Work in straight alpha at the bezel only. Preserve
// the user's accent, the glyphs, the clear exterior and solid interiors.
static float bezelCoverage(float coverage, float edge, float shoulder) {
    float outside = 1 - coverage;
    return coverage + outside*(edge*outside*sqrtf(coverage) - shoulder*coverage*coverage);
}

// A regular NSSwitch has a 32 x 20 pt thumb. At 1x the compositor
// antialiases the continuous corners differently from the bitmap context.
// Approximate that profile with a superellipse and its screen-space slope.
// The material underneath and the thumb colour both come from this switch.
static void compositeSwitchThumb(const DXCell *cell, int stride, unsigned char *rgba) {
    if (cell->width != 54 || cell->height != 24) return;
    int cx = (cell->state & 1) ? 36 : 18;
    unsigned char *origin = rgba + 4*(cell->y*stride+cell->x);
    const unsigned char *well = origin + 4*(12*stride + (cx == 36 ? 5 : 48));
    const unsigned char *thumb = origin + 4*(12*stride + cx);
    if (thumb[3] != 255 || well[3] == 0) return;
    float base = well[3]/255.f;
    for (int y=2;y<22;y++) {
        float dy = y+.5f-12;
        float v = powf(fabsf(dy)/10.1f,1.74f);
        for (int x=cx-16;x<cx+16;x++) {
            if (y>2 && y<21 && x>=cx-9 && x<cx+9) continue;
            float dx = fabsf(x+.5f-cx);
            float u = powf(dx/16.09f,3.72f);
            float norm = hypotf(3.72f*u/dx,1.74f*v/dy);
            float t = .5f+.755f*(1-u-v)/norm;
            if (t<=0 || t>=1) continue;
            unsigned char *p = origin+4*(y*stride+x);
            // Composite the contact shadow, then the opaque thumb.
            float shade = .052f+.0025f*dy;
            float background = (1-t)*(1-shade)*base;
            float alpha = t + background + (1-t)*shade;
            for (int k=0;k<3;k++)
                p[k]=(unsigned char)lroundf((t*thumb[k]+background*well[k])/alpha);
            p[3]=(unsigned char)lroundf(alpha*255);
        }
    }
}

static void compositeBezel(const DXCell *cell, int stride, unsigned char *rgba) {
    int kind = cell->kind, state = cell->state;
    if (kind < 1 || kind > 4 || (kind != 1 && !(state & 1))) return;
    BOOL toggle = kind == 4, mark = kind == 2 || kind == 3;
    if (mark && state >= 4) return;
    float edge = kind == 2 ? .95f : kind == 3 ? .88f : .76f;
    float shoulder = mark ? .04f : .46f;
    int w = cell->width, h = cell->height;
    int limit = mark ? MIN(16,w) : w;
    // The disabled track is translucent even at full coverage.
    int peak = rgba[4*((cell->y+h/2)*stride+cell->x+MIN(4,w-1))+3];
    if (state < 4 || mark) peak = 255;
    if (!peak) return;
    // The window compositor rounds up the disabled accent layer before
    // blending the caption. Keep the glyph coverage and hue unchanged.
    int wellAlpha = kind == 1 && state >= 4 ? MIN(255,peak+1) : peak;
    for (int y=0; y<h; y++) {
        unsigned char *p = rgba + 4*((cell->y+y)*stride+cell->x);
        for (int x=0; x<limit; x++,p+=4) {
            if (!p[3]) continue;
            if (p[3] == peak) p[3] = (unsigned char)wellAlpha;
            if (!mark && !toggle && x>=10 && x<w-10) continue;
            if (p[3] < peak) {
                float coverage = (float)p[3]/peak;
                if (toggle) {
                    // The translucent shadow continues beyond the track. Do
                    // not turn it into an opaque edge. The long, upper edge
                    // has less coverage than the narrow sides of the well.
                    if (p[0]+p[1]+p[2] == 0) continue;
                    float side = 1-fabsf((y+.5f)*2/h-1);
                    coverage += sqrtf(coverage)*(1-coverage)*(.58f-coverage+side*(.49f+.22f*coverage));
                } else {
                    coverage = bezelCoverage(coverage,edge,shoulder);
                }
                p[3] = (unsigned char)lroundf(wellAlpha * MIN(1,coverage));
            }
            if (toggle) {
                // In the window the thumb casts a soft shadow onto the well
                // in addition to its close contact shadow in the cell.
                float dx = MAX(0,fabsf(x+.5f-(w-18))-6);
                float dy = y+.5f-17;
                float shade = .057f*expf(-(dx*dx+dy*dy)/183);
                float visibility = 1 - MIN(p[0],MIN(p[1],p[2])) / 255.f;
                for (int k=0;k<3;k++) p[k]=(unsigned char)lroundf(p[k]*(1-shade*visibility));
            }
        }
    }
}

// The backing store for the texture is always straight-alpha sRGB, independent
// of the monitor profile. The scale here is pixels per AppKit point.
static int drawControls(void *handle, int dark, int scale, int width, int height,
                        const DXCell *cells, int count, NSString *caption, float value, unsigned char *rgba) {
    @autoreleasepool {
        if (![NSThread isMainThread] || !handle || !cells || !rgba || scale < 1 || scale > 2 ||
            width < 1 || width > 4096 || height < 1 || height > 4096 || count < 1 || count > 128) return 0;
        NSWindow *owner = (__bridge NSWindow *)handle;
        NSRect frame = NSMakeRect(0,0,width/scale,height/scale);
        NSView *root = [[NSView alloc] initWithFrame:NSOffsetRect(frame,-frame.size.width-32,0)];
        root.appearance = [NSAppearance appearanceNamed:dark ? NSAppearanceNameDarkAqua : NSAppearanceNameAqua];
        root.accessibilityHidden = YES;
        [owner.contentView addSubview:root];
        for (int i = 0; i < count; i++) {
            DXCell item = cells[i];
            NSControl *part = dx_make_control(item,caption,value);
            if (!part) { [root removeFromSuperview]; return 0; }
            part.enabled = item.state < 4 && (item.kind != 14 || owner.keyWindow);
            if (item.kind == 14 && part.enabled) {
                NSButton *button = (NSButton *)part;
                button.attributedTitle = [[NSAttributedString alloc] initWithString:button.title attributes:@{
                    NSFontAttributeName: button.font,
                    NSForegroundColorAttributeName: dark ? NSColor.whiteColor : NSColor.blackColor
                }];
            }
            part.frame = NSMakeRect(item.x,frame.size.height-item.y-item.height,item.width,item.height);
            [root addSubview:part];
            if (drawCellOnly(item.kind)) part.hidden = YES;
            if (item.state == 2 || item.state == 3) part.highlighted = YES;
        }
        [root layoutSubtreeIfNeeded];
        CGColorSpaceRef color = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
        // Multiple translucent sublayers must not be rounded to 8 bits
        // until composited, including the shared control atlas.
        int kind = cells[0].kind;
        BOOL precise = count > 1 || kind == 0 || kind == 1 || kind == 2 || kind == 3 || kind == 7 || kind == 12 || kind == 13;
        float *raw = precise ? calloc((size_t)width*height*4,sizeof(float)) : NULL;
        if (precise && !raw) { CGColorSpaceRelease(color); [root removeFromSuperview]; return 0; }
        if (!precise) memset(rgba,0,(size_t)width*height*4);
        CGContextRef cg = precise ?
            CGBitmapContextCreate(raw,width,height,32,width*16,color,
                kCGImageAlphaPremultipliedLast | (CGBitmapInfo)kCGBitmapByteOrder32Host | kCGBitmapFloatComponents)
            : CGBitmapContextCreate(rgba,width,height,8,width*4,color,
                kCGImageAlphaPremultipliedLast | (CGBitmapInfo)kCGBitmapByteOrder32Big);
        CGColorSpaceRelease(color);
        if (!cg) { free(raw); [root removeFromSuperview]; return 0; }
        CGContextScaleCTM(cg,scale,scale);
        NSGraphicsContext *context = [NSGraphicsContext graphicsContextWithCGContext:cg flipped:NO];
        [root.effectiveAppearance performAsCurrentDrawingAppearance:^{
            // Drawing the whole field duplicates the text layer in an offscreen context.
            if (count == 1 && (kind == 10 || kind == 11 || kind == 14)) {
                [NSGraphicsContext saveGraphicsState];
                NSGraphicsContext.currentContext = context;
                NSControl *child = root.subviews.firstObject;
                [child.cell drawInteriorWithFrame:child.frame inView:root];
                [NSGraphicsContext restoreGraphicsState];
            } else if (count == 1 && kind == 1 && cells[0].state < 4) {
                // AppKit draws the active default bezel while the cell is
                // registered on its window. Restore it before processing events.
                NSButton *button = (NSButton *)root.subviews.firstObject;
                NSButtonCell *saved = owner.defaultButtonCell;
                @try {
                    button.keyEquivalent = @"\r";
                    owner.defaultButtonCell = button.cell;
                    [root displayRectIgnoringOpacity:root.bounds inContext:context];
                } @finally {
                    button.keyEquivalent = @"";
                    owner.defaultButtonCell = saved;
                }
            } else {
                if (count == 1 && kind == 13) drawKnobShadow((NSSlider *)root.subviews.firstObject,cg,scale);
                if (count > 1 || !drawCellOnly(kind))
                    [root displayRectIgnoringOpacity:root.bounds inContext:context];
                for (int i=0; i<count; i++)
                    if (drawCellOnly(cells[i].kind))
                        drawField((NSControl *)root.subviews[i],cg);
            }
        }];
        CGContextRelease(cg);
        [root removeFromSuperview];
        if (!precise) {
            // A glass command's label is normally composited with vibrancy.
            // Convert its isolated AppKit glyph mask to straight coverage
            // against the live backdrop, preserving the system typeface.
            float gain = 1;
            if (kind == 14) {
                if (!owner.keyWindow) gain = dark ? 1 : 1.23f;
                else if (cells[0].state >= 4) gain = dark ? 1.06f : 1.17f;
                else if (!dark) gain = 1.02f;
            }
            for (int i=0; i<width*height*4; i+=4) {
                unsigned alpha = rgba[i+3];
                if (alpha == 0 || alpha == 255) continue;
                if (gain != 1) rgba[i+3] = (unsigned char)MIN(255,lroundf(alpha*gain));
                for (int k=0; k<3; k++) rgba[i+k] = MIN(255,(rgba[i+k]*255+alpha/2)/alpha);
            }
            return 1;
        }
        for (int i=0; i<width*height*4; i+=4) {
            float alpha = raw[i+3];
            for (int k=0; k<3; k++) rgba[i+k] = alpha > 0 ? (unsigned char)roundf(MAX(0,MIN(255,raw[i+k]*255/alpha))) : 0;
            // Quantize neutral surfaces relative to the system window, so a
            // translucent white fill rounds to the same displayed luminance.
            if (count == 1 && dark && alpha > 0 && alpha < 1 && rgba[i] == 255 && rgba[i+1] == 255 && rgba[i+2] == 255)
                // Disabled bezels apply half opacity to the rounded active fill.
                alpha = cells[0].state >= 4 && (kind == 0 || kind == 1 || kind == 7)
                    ? nearbyintf(roundf(alpha * 450) * .5f) / 225 : roundf(alpha * 225) / 225;
            rgba[i+3] = (unsigned char)roundf(MAX(0,MIN(255,alpha*255)));
        }
        free(raw);
        if (scale == 1) {
            for (int i=0;i<count;i++) {
                DXCell cell = cells[i];
                if (cell.x<0 || cell.y<0 || cell.width<1 || cell.height<1 ||
                    cell.width>width-cell.x || cell.height>height-cell.y) return 0;
                if (owner.keyWindow) compositeBezel(&cell,width,rgba);
                if (cell.kind == 4) compositeSwitchThumb(&cell,width,rgba);
            }
        }
        return 1;
    }
}

int dx_control_images(void *handle, int dark, int scale, int width, int height,
                      const DXCell *cells, int count, unsigned char *rgba) {
    return drawControls(handle, dark, scale, width, height, cells, count, nil, 0, rgba);
}

int dx_control_caption(void *handle, int dark, int scale, const DXCell *cell, const unichar *text,
                       int length, float value, unsigned char *rgba) {
    @autoreleasepool {
        if (!cell || !text || length < 0 || length > 256 || cell->x < 3 || cell->x > 24 || cell->y != cell->x ||
            cell->width < 1 || cell->width > 640 || cell->height < 1 || cell->height > 36) return 0;
        NSString *caption = [[NSString alloc] initWithCharacters:text length:(NSUInteger)length];
        return drawControls(handle, dark, scale, (cell->width+2*cell->x)*scale, (cell->height+2*cell->y)*scale,
                            cell, 1, caption, value, rgba);
    }
}
