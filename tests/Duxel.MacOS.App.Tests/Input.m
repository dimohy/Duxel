#import <AppKit/AppKit.h>
#import <stdatomic.h>
static void wake(void);

// Only the test process receives these events. No system event tap, accessibility
// permission or system-wide mouse warp is involved.
static NSWindow *testWindow(void) {
    for (NSWindow *w in NSApp.windows)
        if ([w.contentView isKindOfClass:NSClassFromString(@"DuxelView")]) return w;
    return nil;
}

// Query the real hierarchy on the main thread without blocking a nested tracking loop.
static atomic_int switchCount;
int dx_test_switches(int refresh) {
    if (!refresh) return switchCount;
    switchCount = -1;
    dispatch_async(dispatch_get_main_queue(), ^{
        int visible = 0;
        NSWindow *window = testWindow();
        for (NSView *group in window.contentView.subviews)
            for (NSView *view in group.subviews)
                if ([view isKindOfClass:NSSwitch.class] && !view.hiddenOrHasHiddenAncestor) ++visible;
        switchCount = window ? visible : -2;
        wake();
    });
    return -1;
}

// A screenshot of the fallback would agree with itself. Check the
// displayed title in the test window, without accessing any other app.
static atomic_int captionFont;
int dx_test_caption_font(const char *title) {
    if (!title) return captionFont;
    NSString *expected = [NSString stringWithUTF8String:title];
    captionFont = -1;
    dispatch_async(dispatch_get_main_queue(), ^{
        NSWindow *window = testWindow();
        int points = 0;
        for (NSView *group in window.contentView.subviews)
            for (NSView *view in group.subviews) {
                if (view.hiddenOrHasHiddenAncestor) continue;
                if ([view isKindOfClass:NSSegmentedControl.class]) {
                    NSSegmentedControl *segments = (NSSegmentedControl *)view;
                    BOOL match = NO;
                    for (NSInteger i = 0; i < segments.segmentCount; ++i)
                        if ([[segments labelForSegment:i] isEqualToString:expected]) match = YES;
                    if (!match) continue;
                } else if ([view isKindOfClass:NSPopUpButton.class]) {
                    if (![((NSPopUpButton *)view).titleOfSelectedItem isEqualToString:expected]) continue;
                } else if ([view isKindOfClass:NSButton.class]) {
                    if (![((NSButton *)view).title isEqualToString:expected]) continue;
                } else if ([view isKindOfClass:NSTextField.class]) {
                    NSTextField *label = (NSTextField *)view;
                    if (label.editable || ![label.stringValue isEqualToString:expected]) continue;
                } else continue;
                NSFont *font = ((NSControl *)view).font;
                NSRect box = [view convertRect:view.bounds toView:window.contentView];
                fprintf(stdout, "APPKIT title=%s font=%s size=%.2f firstBaseline=%.2f rect=%.2f,%.2f,%.2f,%.2f\n",
                    expected.UTF8String, font.fontName.UTF8String, font.pointSize, view.firstBaselineOffsetFromTop,
                    box.origin.x, box.origin.y, box.size.width, box.size.height);
                fflush(stdout);
                points = (int)lround(font.pointSize * 100);
            }
        captionFont = window ? points : -2;
        wake();
    });
    return -1;
}

// Relinquish focus only for the test app. The observer and the
// independent reference must both report an inactive window.
void dx_test_deactivate(void) {
    dispatch_async(dispatch_get_main_queue(), ^{
        // Match the accessory window in SampleControls. Otherwise Stage
        // Manager can replace an inactive app with its sidebar thumbnail.
        [NSApp setActivationPolicy:NSApplicationActivationPolicyAccessory];
        if (NSApp.active) [NSApp deactivate];
        [testWindow() orderFrontRegardless];
    });
}

// A dialog test must observe the requested AppKit sheet and cancel it.
// Never open, save, enumerate, or select a real file.
static atomic_int cancelled;
int dx_test_cancel_panel(int kind) {
    if (kind<0) return cancelled;
    cancelled = 0;
    dispatch_async(dispatch_get_main_queue(), ^{
        NSWindow *window = testWindow();
        BOOL hadFocus = window.keyWindow;
        __block int result = 0;
        NSDate *limit = [NSDate dateWithTimeIntervalSinceNow:5];
        [NSTimer scheduledTimerWithTimeInterval:.1 repeats:YES block:^(NSTimer *timer) {
            NSWindow *sheet = window.attachedSheet;
            if (limit.timeIntervalSinceNow < 0) {
                cancelled = -1;
                [timer invalidate];
            } else if (result != 0) {
                // cancel: starts the dismissal animation. The next click must
                // wait for the owner to accept events again.
                if (!sheet && (!hadFocus || window.keyWindow)) {
                    cancelled = result;
                    [timer invalidate];
                    wake();
                }
            } else if ([sheet isKindOfClass:NSSavePanel.class]) {
                NSOpenPanel *open = [sheet isKindOfClass:NSOpenPanel.class] ? (id)sheet : nil;
                BOOL ok = kind==1 ? !open : open && open.canChooseDirectories==(kind==2)
                    && open.canChooseFiles==(kind==0) && open.allowsMultipleSelection==(kind==0);
                result = ok ? 1 : -1;
                [(NSSavePanel *)sheet cancel:nil];
            }
        }];
        wake();
    });
    return 0;
}
static void wake(void) {
    [NSApp postEvent:[NSEvent otherEventWithType:NSEventTypeApplicationDefined location:NSZeroPoint
        modifierFlags:0 timestamp:0 windowNumber:0 context:nil subtype:0 data1:0 data2:0] atStart:NO];
}
void dx_test_pointer(int kind, float x, float y) {
    dispatch_async(dispatch_get_main_queue(), ^{
        NSWindow *window = testWindow();
        if (!window) return;
        NSPoint p = [window.contentView convertPoint:NSMakePoint(x,y) toView:nil];
        NSEventType type = kind==1 ? NSEventTypeLeftMouseDown : kind==2 ? NSEventTypeLeftMouseUp :
            kind==3 ? NSEventTypeLeftMouseDragged : NSEventTypeMouseMoved;
        NSEvent *event = [NSEvent mouseEventWithType:type location:p modifierFlags:0 timestamp:NSProcessInfo.processInfo.systemUptime
            windowNumber:window.windowNumber context:nil eventNumber:1 clickCount:kind==0 ? 0 : 1 pressure:kind==1||kind==3 ? 1 : 0];
        // Let nested AppKit tracking loops dequeue dragged/up events.
        [NSApp postEvent:event atStart:NO];
        wake();
    });
}

void dx_test_key(int key, const char *payload, int modifiers) {
    NSString *s = [NSString stringWithUTF8String:payload];
    dispatch_async(dispatch_get_main_queue(), ^{
        NSWindow *window = testWindow();
        if (!window) return;
        id<NSTextInputClient> view = (id)window.contentView;
        if (key==-1) [view insertText:s replacementRange:NSMakeRange(NSNotFound,0)];
        else if (key==-2) [view setMarkedText:s selectedRange:NSMakeRange(s.length,0) replacementRange:NSMakeRange(NSNotFound,0)];
        else {
            NSEventModifierFlags mods = ((modifiers&1)?NSEventModifierFlagCommand:0) | ((modifiers&2)?NSEventModifierFlagShift:0);
            for (int i=0;i<2;i++) {
                NSEvent *event = [NSEvent keyEventWithType:i==0 ? NSEventTypeKeyDown : NSEventTypeKeyUp
                    location:NSZeroPoint modifierFlags:mods timestamp:NSProcessInfo.processInfo.systemUptime
                    windowNumber:window.windowNumber context:nil characters:s charactersIgnoringModifiers:s isARepeat:NO keyCode:key];
                if (i==0) [window.contentView keyDown:event]; else [window.contentView keyUp:event];
            }
        }
        wake();
    });
}

void dx_test_resize(int width, int height) {
    dispatch_async(dispatch_get_main_queue(), ^{
        [testWindow() setContentSize:NSMakeSize(width,height)];
        wake();
    });
}

// AppKit has no public initializer for local scroll-wheel events.
@interface DuxelTestMouseEvent : NSEvent
@property(nonatomic) NSInteger button;
@property(nonatomic) NSEventType eventType;
@property(nonatomic) NSPoint point;
@property(nonatomic) NSPoint delta;
@property(nonatomic) BOOL precise;
@end
@implementation DuxelTestMouseEvent
- (NSInteger)buttonNumber { return _button; }
- (NSPoint)locationInWindow { return _point; }
- (NSEventType)type { return _eventType; }
- (NSEventModifierFlags)modifierFlags { return 0; }
- (BOOL)hasPreciseScrollingDeltas { return _precise; }
- (CGFloat)scrollingDeltaY { return _delta.y; }
- (CGFloat)scrollingDeltaX { return _delta.x; }
@end

@interface DuxelTestDrag : DuxelTestMouseEvent
@property(nonatomic) CGEventRef motion;
@end
@implementation DuxelTestDrag
- (CGEventRef)CGEvent { return _motion; }
- (CGFloat)deltaX { return self.delta.x; }
- (CGFloat)deltaY { return self.delta.y; }
@end

// Exercise the game's view and its key-window transitions inside this process.
// Never send keyboard or mouse events to the global event stream.
static NSWindow *otherWindow;
static atomic_int gameEvent;
// Only this test window's bounds. Stage Manager leaves isVisible true and
// isMiniaturized false while scaling its window into a thumbnail.
static void observeStrip(NSWindow *window, BOOL restore, int attempts) {
    NSArray *windows = CFBridgingRelease(CGWindowListCopyWindowInfo(
        kCGWindowListOptionIncludingWindow,(CGWindowID)window.windowNumber));
    NSDictionary *bounds = windows.firstObject[(__bridge id)kCGWindowBounds];
    CGRect rect = CGRectZero;
    if (bounds) CGRectMakeWithDictionaryRepresentation((__bridge CFDictionaryRef)bounds, &rect);
    if (window.visible && !window.miniaturized && rect.size.width>0) {
        CGFloat ratio = rect.size.width/window.frame.size.width;
        if (restore ? (window.keyWindow && ratio>.95) : ratio<.5) {
            fprintf(stderr,"Stage Manager %s %.0f/%.0f key=%d\n",restore ? "restore" : "minimize",
                rect.size.width,window.frame.size.width,window.keyWindow);
            gameEvent = restore ? 1 : 3;
            return;
        }
    }
    if (!attempts) {
        fprintf(stderr,"Stage Manager timeout %.0f/%.0f visible=%d key=%d dock=%d active=%d\n",
            rect.size.width,window.frame.size.width,window.visible,window.keyWindow,window.miniaturized,NSApp.active);
        gameEvent = -4;
        return;
    }
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, 100 * NSEC_PER_MSEC),
        dispatch_get_main_queue(), ^{ observeStrip(window,restore,attempts-1); });
}
// Wait for AppKit to confirm the requested transition, independently of Duxel.
static void observeVisibility(NSWindow *window, int action, int attempts) {
    BOOL unavailable = action <= 14 ? window.isMiniaturized : !window.isVisible;
    if (unavailable == (action == 13 || action == 15) || attempts == 0) {
        gameEvent = unavailable ? 3 : 1;
        // Do not wake the renderer here. Restoring the window must do that itself.
        return;
    }
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, 25 * NSEC_PER_MSEC),
        dispatch_get_main_queue(), ^{ observeVisibility(window, action, attempts - 1); });
}
int dx_test_game_input(int action, double dx, double dy) {
    if (action==0) return gameEvent;
    gameEvent = 0;
    dispatch_async(dispatch_get_main_queue(), ^{
        NSWindow *window = testWindow();
        if (!window) { gameEvent = -1; return; }
        NSView *view = window.contentView;
        if (action==1) {
            if (!otherWindow) {
                otherWindow = [[NSWindow alloc] initWithContentRect:NSMakeRect(40,40,100,50)
                    styleMask:NSWindowStyleMaskTitled backing:NSBackingStoreBuffered defer:NO];
                otherWindow.releasedWhenClosed = NO;
            }
            [otherWindow makeKeyAndOrderFront:nil];
        } else if (action==2) {
            [window makeKeyAndOrderFront:nil];
            [otherWindow close];
            otherWindow = nil;
        } else if (action==17 || action==18) {
            if (action==17) [[window standardWindowButton:NSWindowMiniaturizeButton] performClick:nil];
            else {
                [window makeKeyAndOrderFront:nil];
                if (@available(macOS 14.0, *)) [NSApp activate];
            }
            observeStrip(window,action==18,20);
            return;
        } else if (action>=13 && action<=16) {
            if (action==13) [window miniaturize:nil];
            else if (action==15) [NSApp hide:nil];
            else {
                if (action==14) [window deminiaturize:nil];
                else [NSApp unhide:nil];
                [window makeKeyAndOrderFront:nil];
                if (@available(macOS 14.0, *)) [NSApp activate];
            }
            observeVisibility(window, action, 80);
            return;
        } else if (!window.isKeyWindow || !NSApp.active) {
            gameEvent = -2;
            return;
        } else if (action>=3 && action<=6) {
            DuxelTestDrag *e = [DuxelTestDrag new];
            e.point = [view convertPoint:NSMakePoint(NSMidX(view.bounds),NSMidY(view.bounds)) toView:nil];
            e.button = 1;
            e.eventType = action==3 ? NSEventTypeRightMouseDown : action==4 ? NSEventTypeRightMouseUp : NSEventTypeRightMouseDragged;
            if (action==3) [view rightMouseDown:e];
            else if (action==4) [view rightMouseUp:e];
            else if (action==5) {
                e.delta = NSMakePoint(dx,dy);
                [view rightMouseDragged:e];
            } else {
                CGEventRef raw = CGEventCreateMouseEvent(NULL,kCGEventRightMouseDragged,CGPointZero,kCGMouseButtonRight);
                if (!raw) { gameEvent = -3; return; }
                CGEventSetIntegerValueField(raw,kCGEventUnacceleratedPointerMovementX,(int64_t)dx);
                CGEventSetIntegerValueField(raw,kCGEventUnacceleratedPointerMovementY,(int64_t)dy);
                e.motion = raw;
                [view rightMouseDragged:e];
                CFRelease(raw);
            }
        } else if (action>=7 && action<=12) {
            BOOL down = action==7 || action==9 || action==11;
            unichar c = action<=8 ? NSUpArrowFunctionKey : action<=10 ? NSF11FunctionKey : NSDownArrowFunctionKey;
            NSString *s = [NSString stringWithCharacters:&c length:1];
            NSEvent *e = [NSEvent keyEventWithType:down ? NSEventTypeKeyDown : NSEventTypeKeyUp
                location:NSZeroPoint modifierFlags:NSEventModifierFlagFunction timestamp:NSProcessInfo.processInfo.systemUptime
                windowNumber:window.windowNumber context:nil characters:s charactersIgnoringModifiers:s isARepeat:NO
                keyCode:action<=8 ? 126 : action<=10 ? 103 : 125];
            if (down) [view keyDown:e]; else [view keyUp:e];
        } else { gameEvent = -4; return; }
        gameEvent = window.isKeyWindow ? 1 : 2;
        wake();
    });
    return 0;
}

void dx_test_history(int button) {
    dispatch_async(dispatch_get_main_queue(), ^{
        NSView *view = testWindow().contentView;
        DuxelTestMouseEvent *event = [DuxelTestMouseEvent new];
        event.point = [view convertPoint:NSMakePoint(20,100) toView:nil];
        event.button = button;
        event.eventType = NSEventTypeOtherMouseDown;
        [view otherMouseDown:event];
        event.eventType = NSEventTypeOtherMouseUp;
        [view otherMouseUp:event];
        wake();
    });
}

void dx_test_wheel(float x, float y, float dx, float dy, int count, int precise) {
    dispatch_async(dispatch_get_main_queue(), ^{
        NSView *view = testWindow().contentView;
        DuxelTestMouseEvent *wheel = [DuxelTestMouseEvent new];
        wheel.eventType = NSEventTypeScrollWheel;
        wheel.point = [view convertPoint:NSMakePoint(x,y) toView:nil];
        wheel.delta = NSMakePoint(dx,dy);
        wheel.precise = precise != 0;
        // Generate the burst within one turn of the main run loop so that
        // the test can observe the whole ordered batch at either scale.
        for (int i = 0; i < count; ++i) [view scrollWheel:wheel];
        wake();
    });
}
