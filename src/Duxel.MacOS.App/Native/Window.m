// The main thread owns AppKit. The render thread sees immutable snapshots and a CAMetalLayer.
#import "Controls.h"
#import <QuartzCore/CAMetalLayer.h>

typedef struct {
    int kind, code, modifiers, repeat;
    float x, y;
} DuxelEvent;

typedef void (*DuxelTracking)(const DuxelEvent *events, int count, int inactive);

typedef struct {
    int width, height, close, inactive, hidden, liveResize, dark, reduceMotion;
    float scale;
    int reduceTransparency, highContrast;
    unsigned int accent, invalidation;
} DuxelState;

@interface DuxelView : NSView <NSWindowDelegate, NSTextInputClient>
@property(nonatomic, strong) NSMutableData *events;
@property(nonatomic) DuxelTracking tracking;
// Keep the gesture alive through its release even if clipping, scrolling
// or a renderer change detaches the control before AppKit sends mouseUp.
// NSControl does not retain its target. endTracking releases this reference.
@property(nonatomic, strong) NSControl *trackedControl;
@property(nonatomic, weak) NSEvent *forwarding;
- (void)pointer:(NSEvent *)event kind:(int)kind;
- (void)publishTracking;
- (void)controlTracked:(NSControl *)sender;
- (void)endTracking;
@property(nonatomic, copy) NSString *composition;
@property(nonatomic) NSRange selection;
@property(nonatomic) NSRect caret;
@property(nonatomic) BOOL wantsClose;
@property(nonatomic) unsigned int invalidation;
@property(nonatomic, strong) NSTrackingArea *pointerTracking;
@property(nonatomic, strong) CAMetalLayer *surface;
@end

static int modifiers(NSEvent *e) {
    NSEventModifierFlags f = e.modifierFlags;
    // Command is the platform editing shortcut on macOS.
    return ((f & (NSEventModifierFlagCommand | NSEventModifierFlagControl)) ? 1 : 0)
         | ((f & NSEventModifierFlagShift) ? 2 : 0) | ((f & NSEventModifierFlagOption) ? 4 : 0);
}

@implementation DuxelView
- (BOOL)isFlipped { return YES; }
- (BOOL)acceptsFirstResponder { return YES; }
- (BOOL)acceptsFirstMouse:(NSEvent *)event { return YES; }
- (CALayer *)makeBackingLayer {
    // Keep presentation and ink as siblings. Putting ink on the drawable
    // itself can pace nextDrawable to the display even with VSync disabled.
    CALayer *root = [CALayer layer];
    CAMetalLayer *surface = [CAMetalLayer layer];
    // Match the backing layer now. AppKit sizes it to the view on attachment.
    surface.frame = root.bounds;
    surface.autoresizingMask = kCALayerWidthSizable | kCALayerHeightSizable;
    [root addSublayer:surface];
    _surface = surface;
    return root;
}
- (void)updateTrackingAreas {
    [super updateTrackingAreas];
    if (_pointerTracking) [self removeTrackingArea:_pointerTracking];
    _pointerTracking = [[NSTrackingArea alloc] initWithRect:NSZeroRect
        options:NSTrackingActiveInKeyWindow | NSTrackingInVisibleRect | NSTrackingMouseMoved | NSTrackingMouseEnteredAndExited
        owner:self userInfo:nil];
    [self addTrackingArea:_pointerTracking];
}
- (void)updateDrawable {
    CAMetalLayer *layer = self.surface;
    if (!layer || !self.window) return;
    _invalidation++;
    layer.contentsScale = self.window.backingScaleFactor;
    layer.drawableSize = NSMakeSize(round(self.bounds.size.width * layer.contentsScale),
                                    round(self.bounds.size.height * layer.contentsScale));
}
- (void)viewDidChangeBackingProperties { [super viewDidChangeBackingProperties]; [self updateDrawable]; }
- (void)windowDidExpose:(NSNotification *)note { _invalidation++; }
- (void)windowDidChangeOcclusionState:(NSNotification *)note { _invalidation++; }
- (void)windowDidDeminiaturize:(NSNotification *)note { _invalidation++; }
- (void)windowDidBecomeKey:(NSNotification *)note { _invalidation++; }
- (void)setFrameSize:(NSSize)size { [super setFrameSize:size]; [self updateDrawable]; }
- (BOOL)windowShouldClose:(NSWindow *)sender {
    self.wantsClose = YES; // Let Duxel finish presenting and accept/veto before closing.
    return NO;
}
- (void)windowDidResignKey:(NSNotification *)note {
    [self endTracking];
    [self emit:(DuxelEvent){ .kind = 9 }];
    [self unmarkText];
}
- (void)emit:(DuxelEvent)event { [_events appendBytes:&event length:sizeof(event)]; }
- (void)pointer:(NSEvent *)e kind:(int)kind {
    // convertPoint:fromView: already gives a top-left origin. Converting that
    // point to the unflipped backing coordinate system would negate its y.
    NSPoint p = [self convertPoint:e.locationInWindow fromView:nil];
    CGFloat scale = self.window.backingScaleFactor;
    [self emit:(DuxelEvent){kind, kind == 0 ? 0 : (int)e.buttonNumber, modifiers(e), 0, p.x*scale, p.y*scale}];
}
- (void)mouseEntered:(NSEvent *)e { [self pointer:e kind:0]; }
- (void)mouseExited:(NSEvent *)e { [self pointer:e kind:0]; }
- (void)mouseMoved:(NSEvent *)e { [self pointer:e kind:0]; }
- (void)mouseDragged:(NSEvent *)e { if (e != _forwarding) [self pointer:e kind:0]; }
- (void)rightMouseDragged:(NSEvent *)e { [self pointer:e kind:0]; }
- (void)otherMouseDragged:(NSEvent *)e { [self pointer:e kind:0]; }
- (void)publishTracking {
    if (!_tracking || !_events.length) return;
    _tracking(_events.bytes,(int)(_events.length / sizeof(DuxelEvent)),!self.window.keyWindow);
    _events.length = 0;
}

// A slider sends continuous actions from inside AppKit's tracking loop.
// Only forward the underlying event. Duxel remains the sole binding writer.
- (void)endTracking {
    _trackedControl.target = nil;
    _trackedControl.action = NULL;
    _trackedControl = nil;
}
- (void)controlTracked:(NSControl *)sender {
    NSEvent *e = NSApp.currentEvent;
    if (e == _forwarding || sender != _trackedControl || e.window != self.window) return;
    if (e.type == NSEventTypeLeftMouseDragged) {
        [self pointer:e kind:0];
        [self publishTracking];
    } else if (e.type == NSEventTypeLeftMouseUp) {
        [self pointer:e kind:2];
        [self endTracking];
    }
}
- (void)mouseDown:(NSEvent *)e { if (e != _forwarding) [self pointer:e kind:1]; }
- (void)rightMouseDown:(NSEvent *)e { [self pointer:e kind:1]; }
- (void)otherMouseDown:(NSEvent *)e { [self pointer:e kind:1]; }
- (void)mouseUp:(NSEvent *)e { if (e != _forwarding) [self pointer:e kind:2]; }
- (void)rightMouseUp:(NSEvent *)e { [self pointer:e kind:2]; }
- (void)otherMouseUp:(NSEvent *)e { [self pointer:e kind:2]; }
- (void)scrollWheel:(NSEvent *)e {
    float unit = e.hasPreciseScrollingDeltas ? 1.f / 36.f : 1.f;
    [self pointer:e kind:0];
    [self emit:(DuxelEvent){3, 0, modifiers(e), 0, e.scrollingDeltaX * unit, e.scrollingDeltaY * unit}];
}
- (void)keyDown:(NSEvent *)e {
    BOOL composing = self.hasMarkedText;
    if (!(modifiers(e) & 1)) [self interpretKeyEvents:@[e]];
    if (!composing && !self.hasMarkedText)
        [self emit:(DuxelEvent){4, e.keyCode, modifiers(e), e.isARepeat}];
}
- (void)keyUp:(NSEvent *)e { [self emit:(DuxelEvent){5, e.keyCode, modifiers(e)}]; }
- (void)flagsChanged:(NSEvent *)e { [self emit:(DuxelEvent){8, 0, modifiers(e)}]; }
- (void)insertText:(id)value replacementRange:(NSRange)replacement {
    [self unmarkText];
    NSString *s = [value isKindOfClass:NSAttributedString.class] ? [value string] : value;
    for (NSUInteger i = 0; i < s.length; ++i) {
        UTF32Char c = [s characterAtIndex:i];
        if (CFStringIsSurrogateHighCharacter(c) && i+1 < s.length && CFStringIsSurrogateLowCharacter([s characterAtIndex:i+1]))
            c = CFStringGetLongCharacterForSurrogatePair(c, [s characterAtIndex:++i]);
        if (c >= 32 && c != 127 && !(c >= 0xf700 && c <= 0xf8ff)) [self emit:(DuxelEvent){6, (int)c}];
    }
}
- (BOOL)hasMarkedText { return _composition.length != 0; }
- (NSRange)markedRange { return self.hasMarkedText ? NSMakeRange(0, _composition.length) : NSMakeRange(NSNotFound, 0); }
- (NSRange)selectedRange { return _selection; }
- (void)setMarkedText:(id)value selectedRange:(NSRange)selection replacementRange:(NSRange)replacement {
    self.composition = [value isKindOfClass:NSAttributedString.class] ? [value string] : value;
    _selection = selection;
    [self emit:(DuxelEvent){ .kind = 7 }];
}
- (void)unmarkText {
    if (!self.hasMarkedText) return;
    self.composition = nil;
    _selection = NSMakeRange(0, 0);
    [self emit:(DuxelEvent){ .kind = 7 }];
}
- (NSArray *)validAttributesForMarkedText { return @[]; }
- (NSAttributedString *)attributedSubstringForProposedRange:(NSRange)r actualRange:(NSRangePointer)a { return nil; }
- (NSUInteger)characterIndexForPoint:(NSPoint)p { return NSNotFound; }
- (NSRect)firstRectForCharacterRange:(NSRange)r actualRange:(NSRangePointer)a {
    CGFloat scale = self.window.backingScaleFactor;
    NSRect local = NSMakeRect(_caret.origin.x/scale,_caret.origin.y/scale,
        _caret.size.width/scale,_caret.size.height/scale);
    return [self.window convertRectToScreen:[self convertRect:local toView:nil]];
}
- (void)doCommandBySelector:(SEL)selector { /* Duxel consumes the original key code. */ }
@end

// Forward each pointer transition exactly once. NSWindow dispatches to the
// normal responder chain, including NSSwitch gesture recognition and the
// synchronous mouse tracking loop of button cells and continuous sliders.
@interface DuxelWindow : NSWindow
@end
@implementation DuxelWindow
- (void)sendEvent:(NSEvent *)event {
    DuxelView *view = (DuxelView *)self.contentView;
    if (![view isKindOfClass:DuxelView.class] || !view.tracking ||
        (event.type != NSEventTypeLeftMouseDown && event.type != NSEventTypeLeftMouseDragged &&
            event.type != NSEventTypeLeftMouseUp)) {
        [super sendEvent:event];
        return;
    }
    BOOL down = event.type == NSEventTypeLeftMouseDown;
    BOOL up = event.type == NSEventTypeLeftMouseUp;
    NSControl *control = down ? dx_control_at(view,event) : view.trackedControl;
    if (!control) { [super sendEvent:event]; return; }
    if (down) {
        [view endTracking];
        view.trackedControl = control;
        control.target = view;
        control.action = @selector(controlTracked:);
    }
    [view pointer:event kind:down ? 1 : up ? 2 : 0];
    if (down) [view publishTracking];
    NSEvent *saved = view.forwarding;
    view.forwarding = event;
    @try {
        [super sendEvent:event];
        if (up) [view endTracking];
        else if (down && NSApp.currentEvent.type == NSEventTypeLeftMouseUp)
            [view controlTracked:control];
    } @finally {
        view.forwarding = saved;
    }
}
@end

static DuxelView *viewOf(void *handle) { return (DuxelView *)((__bridge NSWindow *)handle).contentView; }

void *dx_create(const char *title, int width, int height, int minWidth, int minHeight, int flags) {
    if (!NSThread.isMainThread) return NULL;
    @autoreleasepool {
        [NSApplication sharedApplication];
        if (!NSApp.isRunning) {
            [NSApp setActivationPolicy:NSApplicationActivationPolicyRegular];
            [NSApp finishLaunching];
        }
        NSWindowStyleMask style = NSWindowStyleMaskTitled | NSWindowStyleMaskClosable;
        if (flags & 1) style |= NSWindowStyleMaskResizable;
        if (flags & 2) style |= NSWindowStyleMaskMiniaturizable;
        NSWindow *window = [[DuxelWindow alloc] initWithContentRect:NSMakeRect(0, 0, width, height)
            styleMask:style backing:NSBackingStoreBuffered defer:NO];
        // The canvas, glyphs and AppKit control atlas all carry encoded
        // sRGB values. Give the window compositor the same source profile
        // for native subviews and for the Metal layer on every display.
        window.colorSpace = NSColorSpace.sRGBColorSpace;
        window.releasedWhenClosed = NO;
        window.title = [NSString stringWithUTF8String:title];
        window.contentMinSize = NSMakeSize(minWidth, minHeight);
        window.acceptsMouseMovedEvents = YES;
        if (!(flags & 4)) [window standardWindowButton:NSWindowZoomButton].enabled = NO;
        DuxelView *view = [[DuxelView alloc] initWithFrame:window.contentView.bounds];
        view.events = [NSMutableData data];
        view.wantsLayer = YES;
        view.surface.colorspace = NSColorSpace.sRGBColorSpace.CGColorSpace;
        view.autoresizingMask = NSViewWidthSizable | NSViewHeightSizable;
        window.contentView = view;
        window.delegate = view;
        [view updateDrawable];
        NSMenu *menu = [NSMenu new];
        NSMenu *appMenu = [NSMenu new];
        NSMenuItem *appItem = [NSMenuItem new];
        [menu addItem:appItem];
        appItem.submenu = appMenu;
        [appMenu addItemWithTitle:@"Close Window" action:@selector(performClose:) keyEquivalent:@"w"];
        [appMenu addItemWithTitle:@"Minimize" action:@selector(performMiniaturize:) keyEquivalent:@"m"];
        [appMenu addItemWithTitle:@"Quit" action:@selector(performClose:) keyEquivalent:@"q"];
        NSApp.mainMenu = menu;
        if (flags & 8) [window center];
        [window makeFirstResponder:view];
        [window makeKeyAndOrderFront:nil];
        if (@available(macOS 14.0, *)) [NSApp activate];
        return (__bridge_retained void *)window;
    }
}
void *dx_layer(void *handle) { return (__bridge void *)viewOf(handle).surface; }
void dx_close(void *handle) {
    @autoreleasepool {
        NSWindow *w = (__bridge_transfer NSWindow *)handle;
        w.delegate = nil;
        [w close];
    }
}
void dx_wake(void) {
    @autoreleasepool {
        [NSApp postEvent:[NSEvent otherEventWithType:NSEventTypeApplicationDefined location:NSZeroPoint
            modifierFlags:0 timestamp:0 windowNumber:0 context:nil subtype:0 data1:0 data2:0] atStart:NO];
    }
}

// The event buffer remains valid through the managed copy, until the next main-loop pump.
int dx_pump(void *handle, int waitMs, DuxelState *state, const DuxelEvent **buffer, DuxelTracking tracking) {
    @autoreleasepool {
        DuxelView *view = viewOf(handle);
        view.events.length = 0;
        view.tracking = tracking;
        NSDate *until = waitMs == 0 ? NSDate.distantFuture : waitMs < 0 ? NSDate.distantPast
            : [NSDate dateWithTimeIntervalSinceNow:waitMs / 1000.0];
        for (int i = 0; i < 128; i++) {
            NSEvent *e = [NSApp nextEventMatchingMask:NSEventMaskAny untilDate:until inMode:NSDefaultRunLoopMode dequeue:YES];
            if (!e) break;
            [NSApp sendEvent:e];
            until = NSDate.distantPast;
        }
        view.tracking = NULL;
        [NSApp updateWindows];
        NSWindow *w = view.window;
        NSSize size = NSMakeSize(view.bounds.size.width*w.backingScaleFactor,view.bounds.size.height*w.backingScaleFactor);
        NSWorkspace *workspace = NSWorkspace.sharedWorkspace;
        NSAppearanceName appearance = [w.effectiveAppearance bestMatchFromAppearancesWithNames:@[NSAppearanceNameAqua, NSAppearanceNameDarkAqua]];
        NSColor *accent = [NSColor.controlAccentColor colorUsingColorSpace:NSColorSpace.sRGBColorSpace];
        *state = (DuxelState){round(size.width), round(size.height), view.wantsClose, !w.keyWindow,
            w.miniaturized || !w.visible, view.inLiveResize, [appearance isEqual:NSAppearanceNameDarkAqua],
            workspace.accessibilityDisplayShouldReduceMotion, w.backingScaleFactor,
            workspace.accessibilityDisplayShouldReduceTransparency, workspace.accessibilityDisplayShouldIncreaseContrast,
            ((unsigned)round(255*accent.redComponent) << 16) | ((unsigned)round(255*accent.greenComponent) << 8)
                | (unsigned)round(255*accent.blueComponent), view.invalidation};
        view.wantsClose = NO;
        *buffer = view.events.bytes;
        return (int)(view.events.length / sizeof(DuxelEvent));
    }
}
void dx_cursor(int cursor) {
    @autoreleasepool {
        NSCursor *c = NSCursor.arrowCursor;
        switch (cursor) {
            case 1: c = NSCursor.IBeamCursor; break;
            case 2: c = NSCursor.openHandCursor; break;
            case 3: c = NSCursor.resizeUpDownCursor; break;
            case 4: c = NSCursor.resizeLeftRightCursor; break;
            case 7: c = NSCursor.pointingHandCursor; break;
            case 8: c = NSCursor.operationNotAllowedCursor; break;
        }
        [c set];
    }
}
void dx_caret(void *handle, float x, float y, float w, float h) { viewOf(handle).caret = NSMakeRect(x,y,w,h); }
const char *dx_preedit(void *handle, int *caret) {
    DuxelView *v = viewOf(handle);
    *caret = (int)v.selection.location;
    return v.composition.UTF8String;
}
void dx_discard(void *handle) {
    @autoreleasepool {
        DuxelView *v = viewOf(handle);
        [v.inputContext discardMarkedText];
        [v unmarkText];
    }
}
char *dx_paste(void) {
    @autoreleasepool {
        NSString *text = [NSPasteboard.generalPasteboard stringForType:NSPasteboardTypeString];
        return text ? strdup(text.UTF8String) : NULL;
    }
}
void dx_copy(const char *text) {
    @autoreleasepool {
        NSPasteboard *p = NSPasteboard.generalPasteboard;
        [p clearContents];
        [p setString:[NSString stringWithUTF8String:text] forType:NSPasteboardTypeString];
    }
}
