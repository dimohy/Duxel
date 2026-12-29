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
