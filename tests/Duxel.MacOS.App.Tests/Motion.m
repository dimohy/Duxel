// Test-only. Pair the public Duxel controls with actual AppKit controls on
// the same monitor. Capture only this process's own test window. ScreenCaptureKit
// reports display timestamps in the same mach_absolute_time units as our events.
#import <AppKit/AppKit.h>
#import <ScreenCaptureKit/ScreenCaptureKit.h>
#import <QuartzCore/CADisplayLink.h>
#import <mach/mach_time.h>
#import <stdatomic.h>

static atomic_int result, rowChanges;
static double seconds(uint64_t ticks) {
    mach_timebase_info_data_t timebase;
    mach_timebase_info(&timebase);
    return ticks * 1e-9 * timebase.numer / timebase.denom;
}
static void failed(NSString *message) {
    fprintf(stderr,"motion: %s\n",message.UTF8String);
    result = -1;
}

// During AppKit's nested tracking loop the ordinary Duxel event pump
// cannot advance until mouse-up. Feed its existing tracking callback, with
// the same timestamp, location within the control and pressure as AppKit.
@protocol DXMotionTracking <NSObject>
- (void)publishTracking;
@end

API_AVAILABLE(macos(14.4))
@interface DXMotion : NSObject <SCStreamOutput, SCStreamDelegate> {
    FILE *_frames, *_events, *_display;
    NSMutableData *_rows[8];
    CGRect _region, _captionFrame;
    unsigned _windowWidth, _windowHeight;
    CADisplayLink *_rowDisplay;
    int _scale, _trial, _step, _postedTrial, _responses[8];
    double _next, _pressDuration;
    BOOL _paired, _native;
    __weak NSControl *_presented[8];
    CALayer *_caption;
    id _glyphs;
    int _captionSamples, _captionReplacements, _glassSamples, _lostGlass;
}
@property(nonatomic,strong) SCStream *stream;
@property(nonatomic,strong) dispatch_queue_t samples;
@property(nonatomic,strong) NSWindow *window;
@property(nonatomic,strong) NSArray<NSControl *> *controls;
@end

@implementation DXMotion

- (void)stream:(SCStream *)stream didStopWithError:(NSError *)error { failed(error.localizedDescription); }

// For each row keep the first pair, then every displayed change. Each binary
// record is {time in seconds, row, width, height, reserved, tightly packed BGRA}.
- (void)stream:(SCStream *)stream didOutputSampleBuffer:(CMSampleBufferRef)sample ofType:(SCStreamOutputType)type {
    if (type!=SCStreamOutputTypeScreen || (result!=0 && result!=2)) return;
    NSArray *meta = (__bridge NSArray *)CMSampleBufferGetSampleAttachmentsArray(sample,NO);
    NSDictionary *info = meta.firstObject;
    NSInteger status = [info[SCStreamFrameInfoStatus] integerValue];
    if (status!=SCFrameStatusComplete && status!=SCFrameStatusStarted) return;
    double now = seconds([info[SCStreamFrameInfoDisplayTime] unsignedLongLongValue]);
    CVPixelBufferRef buffer = CMSampleBufferGetImageBuffer(sample);
    BOOL region = !CGRectIsEmpty(_region);
    unsigned width = (region ? _region.size.width : 640)*_scale;
    unsigned height = (region ? _region.size.height : 48)*_scale;
    unsigned extent = region ? _windowHeight : 400*_scale;
    unsigned left = region ? (unsigned)_region.origin.x*_scale : 0;
    unsigned skip = region ? (unsigned)_region.origin.y*_scale : 0;
    if (now<=0 || !buffer || CVPixelBufferGetWidth(buffer)!=(region ? _windowWidth : width) ||
        CVPixelBufferGetHeight(buffer)<extent || left + width > CVPixelBufferGetWidth(buffer) || skip+height>extent ||
        CVPixelBufferGetPixelFormatType(buffer)!=kCVPixelFormatType_32BGRA ||
        CVPixelBufferLockBaseAddress(buffer,kCVPixelBufferLock_ReadOnly)!=kCVReturnSuccess) {
        failed(@"invalid screen frame"); return;
    }
    size_t stride = CVPixelBufferGetBytesPerRow(buffer);
    // Keep the display clock separately. Unchanged controls produce no row record.
    if (_display && fprintf(_display,"%.9f\n",now)<0) failed(@"display time write failed");
    const uint8_t *top = (const uint8_t *)CVPixelBufferGetBaseAddress(buffer) + (CVPixelBufferGetHeight(buffer)-extent)*stride;
    for (int i=0;i<(region ? 1 : 8);i++) {
        const uint8_t *p = region ? top + skip*stride + left*4 : top + (8+48*i)*_scale*stride;
        size_t row = width*4;
        BOOL changed = !_rows[i];
        if (changed) _rows[i] = [NSMutableData dataWithLength:row*height];
        uint8_t *dest = _rows[i].mutableBytes;
        for (int y=0;y<height;y++,p+=stride,dest+=row) {
            if (!changed && memcmp(dest,p,row)==0) continue;
            memcpy(dest,p,row);
            changed = YES;
        }
        if (!changed) continue;
        uint32_t header[] = {i,width,height,region ? (uint32_t)_scale : 0};
        if (fwrite(&now,sizeof(now),1,_frames)!=1 || fwrite(header,sizeof(header),1,_frames)!=1 ||
            fwrite(_rows[i].bytes,row,height,_frames)!=height) failed(@"frame write failed");
        else if (region) ++rowChanges;
    }
    CVPixelBufferUnlockBaseAddress(buffer,kCVPixelBufferLock_ReadOnly);
    if (region && result==0) result = 2;
}

- (void)changed:(NSControl *)sender {
    if (sender.tag < 0 || sender.tag >= 8 || !(_postedTrial & 1)) {
        failed(@"unexpected AppKit response"); return;
    }
    int count = ++_responses[sender.tag];
    if (sender.tag < 2 && (count > 2 || sender.doubleValue != (count == 1 ? 1 : 0)))
        failed(@"expected on followed by off");
    if (fprintf(_events,"action\t%u\t%d\t%.9f\t%.6f\n",(unsigned)sender.tag,_postedTrial,
                seconds(mach_absolute_time()),sender.doubleValue) < 0) failed(@"action write failed");
}

- (void)finish {
    if (!_native) {
        printf("unaffected caption samples=%d replacements=%d\n",_captionSamples,_captionReplacements);
        printf("glass caption samples=%d missing=%d\n",_glassSamples,_lostGlass);
        if (!_glassSamples || _lostGlass) failed(@"glass button lost its drawing layers during a press");
        if (_captionSamples < 2 || _captionReplacements)
            failed(@"a switch gesture replaced or lost a stationary button caption");
    }
    if (self.controls[2].doubleValue != 1 || self.controls[6].doubleValue != 2 ||
        fabs(self.controls[7].doubleValue - .68) > .005) failed(@"unexpected native selection or slider value");
    [self.stream stopCaptureWithCompletionHandler:^(NSError *error){
        dispatch_async(self.samples,^{
            if (error) failed(error.localizedDescription);
            for (int i=0;i<8;i++) {
                if (!self->_rows[i] || self->_responses[i]<(i<2 ? 2 : 1)) failed([NSString stringWithFormat:@"missing response in row %d",i]);
            }
            int frames = fclose(self->_frames), events = fclose(self->_events);
            int display = fclose(self->_display);
            if (frames || events || display) failed(@"output close failed");
            if (!result) result = 1;
        });
    }];
}

- (void)tick:(CADisplayLink *)timer {
    // Issue real input at the same phase of the display cycle on both
    // sides. Do not snap the recorded event or presentation timestamps.
    double cycle = timer.targetTimestamp - timer.timestamp;
    if (!_next) {
        _next = timer.targetTimestamp + .55;
        printf("motion display interval %.3f ms\n",cycle*1000);
        return;
    }
    // A native control must survive the entire gesture, including frames
    // where the Metal fallback paints a smaller moving lens. A weak reference
    // avoids keeping the control alive just because the test observes it.
    if (_native) {
        for (int row=0; row<8; ++row) {
            NSControl *control = _presented[row];
            if (control.window != self.window || control.hiddenOrHasHiddenAncestor) {
                [timer invalidate];
                failed([NSString stringWithFormat:@"system view in row %d detached during trial %d",row,_trial]);
                return;
            }
        }
    }
    if (!_native && (_postedTrial < 4 || _postedTrial / 2 == 7)) {
        // The regular command is idle throughout both switch transitions.
        // Verify the identity of both the layer and its backing image. Pixel
        // equality on its own cannot detect rebuilding the same caption.
        BOOL glass = _postedTrial / 2 == 7;
        CALayer *canvas = self.window.contentView.layer;
        CALayer *caption = nil;
        for (CALayer *ink in canvas.sublayers) {
            if (!ink.contents || ink.hidden || ![ink.name isEqualToString:@"Duxel.Ink"]) continue;
            CGFloat y = CGRectGetMidY(ink.frame);
            if (!canvas.geometryFlipped) y = canvas.bounds.size.height-y;
            if (fabs(y-(20+48*(glass ? 5 : 3)+12)) < 9 && CGRectGetMidX(ink.frame) < 320) {
                caption = ink;
                break;
            }
        }
        if (glass) {
            ++_glassSamples;
            if (!caption) ++_lostGlass;
        } else if (caption || _caption) {
            if (_caption && (caption != _caption || caption.contents != _glyphs)) ++_captionReplacements;
            _caption = caption;
            _glyphs = caption.contents;
            ++_captionSamples;
        }
    }
    if (timer.targetTimestamp + cycle*.45 < _next) return;
    double now = seconds(mach_absolute_time());
    if (result || !self.window.keyWindow) { [timer invalidate]; failed(@"test window lost focus"); return; }
    if (_trial>=20) { [timer invalidate]; [self finish]; return; }
    // A single mouse cannot enter two nested AppKit tracking loops.
    // Keep the alternating run for native and independent repeat tests.
    int trial = _trial/2, i = trial<2 ? 0 : trial<4 ? 1 : trial-2;
    int column = _paired ? 1 : _trial%2;
    float x[] = {26,8,8,23,23,31,220,72};
    int last = i==7 ? 9 : 2;
    float drag = i==7 ? 15*MAX(0,MIN(7,_step-1)) : 0;
    NSPoint p = [self.window.contentView convertPoint:NSMakePoint(24+320*column+x[i]+drag,20+i*48+(i==1||i==2||i==7 ? 8 : 12)) toView:nil];
    NSEventType type = _step==0 ? NSEventTypeMouseMoved : _step==1 ? NSEventTypeLeftMouseDown :
        _step==last ? NSEventTypeLeftMouseUp : NSEventTypeLeftMouseDragged;
    NSTimeInterval timestamp = NSProcessInfo.processInfo.systemUptime;
    NSEvent *e = [NSEvent mouseEventWithType:type location:p modifierFlags:0 timestamp:timestamp
        windowNumber:self.window.windowNumber context:nil eventNumber:_trial*20+_step+1 clickCount:_step!=0 pressure:_step>0&&_step<last];
    _postedTrial = _trial+(_paired ? 1 : 0);
    for (int dest=_trial; dest<=_postedTrial; dest++)
        if (fprintf(_events,"event\t%d\t%d\t%.9f\t%d\n",i,dest,now,_step)<0) failed(@"event write failed");
    if (_paired) {
        NSView<DXMotionTracking> *view = (id)self.window.contentView;
        NSPoint left = NSMakePoint(p.x-320,p.y);
        NSEvent *copy = [NSEvent mouseEventWithType:type location:left modifierFlags:e.modifierFlags timestamp:timestamp
            windowNumber:e.windowNumber context:nil eventNumber:e.eventNumber clickCount:e.clickCount pressure:e.pressure];
        switch (type) {
            case NSEventTypeMouseMoved: [view mouseMoved:copy]; break;
            case NSEventTypeLeftMouseDown: [view mouseDown:copy]; break;
            case NSEventTypeLeftMouseDragged: [view mouseDragged:copy]; break;
            case NSEventTypeLeftMouseUp: [view mouseUp:copy]; break;
            default: failed(@"unsupported simultaneous event"); return;
        }
        [view publishTracking];
    }
    [NSApp postEvent:e atStart:NO];
    if (_step==last) {
        if (fflush(_events)) failed(@"event flush failed");
        _step=0;
        _trial += _paired ? 2 : 1;
        _next=timer.targetTimestamp+.95;
    } else {
        if (_step<2) _next=timer.targetTimestamp+(_step==0 ? .070 : _pressDuration);
        else _next+=.025;
        _step++;
    }
}

- (void)startStream:(SCWindow *)window displays:(NSArray<SCDisplay *> *)displays {
    SCStreamConfiguration *config = [SCStreamConfiguration new];
    config.width = self.window.frame.size.width*_scale;
    config.height = self.window.frame.size.height*_scale;
    config.colorSpaceName = kCGColorSpaceSRGB;
    config.pixelFormat = kCVPixelFormatType_32BGRA;
    config.minimumFrameInterval = CMTimeMake(1,240);
    config.showsCursor = NO;
    config.ignoreShadowsSingleWindow = YES;
    config.queueDepth = 5;
    SCContentFilter *filter;
    if (getenv("DUXEL_MOTION_DISPLAY")) {
        // A display stream can only include this process's test window.
        // Refuse a partial view or a test window straddling two displays.
        SCDisplay *screen = nil;
        for (SCDisplay *d in displays) {
            if (CGRectContainsRect(d.frame,window.frame)) {screen = d;break;}
        }
        if (!screen) { failed(@"test window is not fully on one display"); return; }
        config.sourceRect = CGRectOffset(window.frame,-screen.frame.origin.x,-screen.frame.origin.y);
        // A tiny sourceRect can miss a pressed overlay in an otherwise
        // continuously updating window. Capture this app's full surface
        // and retain only the tested row in the output.
        config.ignoreShadowsDisplay = YES;
        filter = [[SCContentFilter alloc] initWithDisplay:screen includingWindows:@[window]];
    } else {
        // The independent window stream also reports a layer-only change
        // when the display capture would keep its last frame.
        filter = [[SCContentFilter alloc] initWithDesktopIndependentWindow:window];
    }
    self.stream = [[SCStream alloc] initWithFilter:filter configuration:config delegate:self];
    self.samples = dispatch_queue_create("dev.duxel.tests.motion",DISPATCH_QUEUE_SERIAL);
    NSError *error = nil;
    if (![self.stream addStreamOutput:self type:SCStreamOutputTypeScreen sampleHandlerQueue:self.samples error:&error]) {
        failed(error.localizedDescription); return;
    }
    [self.stream startCaptureWithCompletionHandler:^(NSError *error) {
        if (error) { failed(error.localizedDescription); return; }
        // ScreenCaptureKit can complete on a background queue. Both kinds
        // of display link must be created on the thread that owns the view.
        dispatch_async(dispatch_get_main_queue(),^{
            if (result < 0) return;
            BOOL row = !CGRectIsEmpty(self->_region);
            SEL sample = row ? @selector(checkRow:) : @selector(tick:);
            CADisplayLink *timer = [self.window.contentView displayLinkWithTarget:self selector:sample];
            if (row) self->_rowDisplay = timer;
            [timer addToRunLoop:NSRunLoop.mainRunLoop forMode:NSRunLoopCommonModes];
        });
    }];
}

- (void)start:(NSString *)folder dark:(BOOL)dark {
    NSString *ms = NSProcessInfo.processInfo.environment[@"DUXEL_MOTION_PRESS_MS"] ?: @"120";
    if (ms.integerValue < 40 || ms.integerValue > 800 ||
        ![ms isEqualToString:@(ms.integerValue).stringValue]) {
        failed(@"DUXEL_MOTION_PRESS_MS must be a whole number from 40 to 800");
        return;
    }
    _pressDuration = ms.integerValue * .001;
    printf("press duration %ld ms\n",(long)ms.integerValue);
    for (NSWindow *w in NSApp.windows)
        if (w.keyWindow && [w.contentView isKindOfClass:NSClassFromString(@"DuxelView")]) self.window = w;
    NSWindow *w = self.window;
    if (!w || !NSEqualSizes(w.contentView.bounds.size,NSMakeSize(640,400))) { failed(@"unexpected motion geometry"); return; }
    w.appearance = [NSAppearance appearanceNamed:dark ? NSAppearanceNameDarkAqua : NSAppearanceNameAqua];
    _scale = (int)w.backingScaleFactor;
    _frames = fopen([folder stringByAppendingPathComponent:@"frames.bin"].fileSystemRepresentation,"wbx");
    _events = fopen([folder stringByAppendingPathComponent:@"events.tsv"].fileSystemRepresentation,"wx");
    _display = fopen([folder stringByAppendingPathComponent:@"display.tsv"].fileSystemRepresentation,"wx");
    if (!_frames || !_events || !_display) {
        if (_frames) fclose(_frames);
        if (_events) fclose(_events);
        if (_display) fclose(_display);
        failed(@"could not create motion output"); return;
    }
    // Validate the actual view tree before mounting the independent reference.
    // A Metal fallback cannot silently pass a live AppKit interaction test.
    BOOL native = [NSProcessInfo.processInfo.environment[@"DUXEL_VERIFY_APPKIT"] isEqualToString:@"1"];
    _native = native;
    unsigned mounted = 0;
    for (NSView *group in w.contentView.subviews)
        for (NSView *view in group.subviews) {
            if (![view isKindOfClass:NSControl.class] || view.hiddenOrHasHiddenAncestor) continue;
            NSRect b = [view convertRect:view.bounds toView:w.contentView];
            if (NSMinX(b) < 0 || NSMaxX(b) > 320) continue;
            int row = (int)lround((b.origin.y-20)/48);
            if (row < 0 || row >= 8 || b.origin.x != 24 || b.origin.y != 20 + 48*row ||
                (mounted & (1u<<row))) { failed(@"misplaced or duplicate system view"); return; }
            mounted |= 1u<<row;
            _presented[row] = (NSControl *)view;
        }
    fprintf(stdout,"system view rows 0x%02x\n",mounted); fflush(stdout);
    if (mounted != (native ? 255 : 0)) { failed(@"unexpected system view coverage"); return; }
    _paired = [NSProcessInfo.processInfo.environment[@"DUXEL_MOTION_PAIR"] isEqualToString:@"1"];
    if (_paired && (native || ![w.contentView respondsToSelector:@selector(publishTracking)])) {
        failed(@"simultaneous input requires a Duxel canvas"); return;
    }
    NSString *origin = [NSString stringWithFormat:@"%@\t%u\t%@\t%@\t%@\n",
        native ? @"AppKit" : @"Duxel",mounted,dark ? @"dark" : @"light",
        getenv("DUXEL_MOTION_DISPLAY") ? @"display" : @"window",_paired ? @"paired" : @"alternating"];
    if (![origin writeToFile:[folder stringByAppendingPathComponent:@"source.tsv"]
                   atomically:YES encoding:NSUTF8StringEncoding error:NULL]) {
        failed(@"cannot identify recording source"); return;
    }
    NSButton *plain = [NSButton buttonWithTitle:@"취소" target:nil action:NULL];
    NSButton *primary = [NSButton buttonWithTitle:@"확인" target:nil action:NULL];
    NSButton *glass = [NSButton buttonWithTitle:@"더 보기" target:nil action:NULL];
    plain.bezelStyle = primary.bezelStyle = NSBezelStylePush;
    primary.keyEquivalent = @"\r";
    if (@available(macOS 26.0,*)) glass.bezelStyle = NSBezelStyleGlass;
    NSSegmentedControl *segments = [NSSegmentedControl segmentedControlWithLabels:@[@"일",@"주",@"월"]
        trackingMode:NSSegmentSwitchTrackingSelectOne target:nil action:NULL];
    segments.segmentStyle = NSSegmentStyleAutomatic;
    segments.selectedSegment = 0;
    self.controls = @[[NSSwitch new], [NSButton checkboxWithTitle:@"알림 허용" target:nil action:NULL],
        [NSButton radioButtonWithTitle:@"라이트 모드" target:nil action:NULL], plain,primary,glass,segments,
        [NSSlider sliderWithValue:.25 minValue:0 maxValue:1 target:nil action:NULL]];
    for (int i=0; i<8; i++) {
        NSControl *c = self.controls[i];
        c.target = self;
        c.action = @selector(changed:);
        c.tag = i;
        NSSize size = c.fittingSize;
        c.frame = NSMakeRect(344,20+48*i,i>=6 ? 264 : size.width,size.height);
        [w.contentView addSubview:c];
    }
    [self findWindow];
}

// The Gallery can mix Metal and composited controls. A renderer screenshot
// changes that path, so record the displayed pixels of just the live row.
- (void)record:(CGRect)rect path:(NSString *)path {
    for (NSWindow *w in NSApp.windows)
        if (w.keyWindow && [w.contentView isKindOfClass:NSClassFromString(@"DuxelView")]) self.window = w;
    if (!self.window || CGRectIsEmpty(rect) || !CGRectContainsRect(self.window.contentView.bounds,rect)) {
        failed(@"invalid row or inactive Gallery"); return;
    }
    _region = rect;
    _windowWidth = self.window.contentView.bounds.size.width*self.window.backingScaleFactor;
    _windowHeight = self.window.contentView.bounds.size.height*self.window.backingScaleFactor;
    _native = [NSProcessInfo.processInfo.environment[@"DUXEL_VERIFY_APPKIT"] isEqualToString:@"1"];
    _scale = (int)self.window.backingScaleFactor;
    _frames = fopen(path.fileSystemRepresentation,"wbx");
    if (!_frames) { failed(@"cannot create row recording"); return; }
    [self findWindow];
}

// Observe the layout on every display tick, independently of the stream's
// changed frames. Also ensure the tested row uses the requested renderer.
- (void)checkRow:(CADisplayLink *)sender {
    if (result < 0) {
        [sender invalidate];
        _rowDisplay = nil;
        return;
    }
    if (result != 2) return;
    NSView *canvas = self.window.contentView;
    CGRect frame = CGRectZero;
    if (_native) {
        for (NSView *plane in canvas.subviews)
            for (NSView *view in plane.subviews) {
                if (![view isKindOfClass:NSButton.class] || view.hiddenOrHasHiddenAncestor) continue;
                CGRect b = [view convertRect:view.bounds toView:canvas];
                if (CGRectContainsPoint(_region,CGPointMake(CGRectGetMidX(b),CGRectGetMidY(b))))
                    frame = b;
            }
    } else {
        for (CALayer *layer in canvas.layer.sublayers) {
            if (!layer.contents || layer.hidden || ![layer.name isEqualToString:@"Duxel.Ink"]) continue;
            CGRect b = layer.frame;
            if (!canvas.layer.geometryFlipped) b.origin.y = canvas.bounds.size.height-CGRectGetMaxY(b);
            if (CGRectGetMinX(b) >= CGRectGetMinX(_region)+20 &&
                CGRectContainsPoint(_region,CGPointMake(CGRectGetMidX(b),CGRectGetMidY(b))))
                frame = b;
        }
    }
    if (_captionSamples++ == 0) _captionFrame = frame;
    if (CGRectIsEmpty(frame) || !CGRectEqualToRect(frame,_captionFrame) || !self.window.keyWindow)
        failed(@"the checkbox caption moved, disappeared or lost its active window");
}

- (void)endRecording {
    [_rowDisplay invalidate];
    _rowDisplay = nil;
    printf("caption layout samples=%d renderer=%s\n",_captionSamples,_native?"AppKit":"Duxel");
    if (_captionSamples < 2) failed(@"no live checkbox layout samples");
    [self.stream stopCaptureWithCompletionHandler:^(NSError *error){
        dispatch_async(self.samples,^{
            if (error) failed(error.localizedDescription);
            if (fclose(self->_frames)) failed(@"cannot close row recording");
            if (result==2) result = 1;
        });
    }];
}

- (void)findWindow {
    CGWindowID number = (CGWindowID)self.window.windowNumber;
    [SCShareableContent getCurrentProcessShareableContentWithCompletionHandler:^(SCShareableContent *content, NSError *error){
        for (SCWindow *window in content.windows)
            if (window.windowID == number) {
                dispatch_async(dispatch_get_main_queue(),^{ [self startStream:window displays:content.displays]; });
                return;
            }
        failed(error.localizedDescription ?: @"test window not found");
    }];
}

@end

void dx_motion_begin(const char *path, int dark) {
    if (@available(macOS 14.4,*)) {
        NSString *folder = [NSString stringWithUTF8String:path];
        dispatch_async(dispatch_get_main_queue(),^{
            static DXMotion *test;
            test = [DXMotion new];
            [test start:folder dark:dark];
        });
    } else failed(@"This independent capture requires macOS 14.4 or later.");
}
int dx_motion_status(void) { return result; }
int dx_motion_row_changes(void) { return rowChanges; }

void dx_motion_row(const char *path, int x, int y, int width, int height) {
    if (@available(macOS 14.4,*)) {
        NSString *file = path ? [NSString stringWithUTF8String:path] : nil;
        if (file) {
            rowChanges = 0;
            result = 0;
        }
        dispatch_async(dispatch_get_main_queue(),^{
            static DXMotion *row;
            if (file) {
                row = [DXMotion new];
                [row record:CGRectMake(x,y,width,height) path:file];
            } else {
                [row endRecording];
                row = nil;
            }
        });
    } else failed(@"Row capture requires macOS 14.4 or later.");
}
