// The main thread owns AppKit. The render thread sees immutable snapshots and a CAMetalLayer.
#import "Controls.h"
#import <QuartzCore/CAMetalLayer.h>

typedef struct {
    int kind, code, modifiers, repeat;
    float x, y;
} DuxelEvent;

typedef void (*DuxelTracking)(const DuxelEvent *events, int count, int inactive);
typedef int (*DuxelRelativeEnabled)(void);

typedef struct {
    int width, height, close, inactive, hidden, liveResize, dark, reduceMotion;
    float scale;
    int reduceTransparency, highContrast;
    unsigned int accent, invalidation;
    double refresh;
} DuxelState;

void dx_wake(void);

// When AppKit removes a window, Core Animation can stop returning drawables
// to the pool. Let a pending acquisition finish while the window is still
// visible, and refuse new ones until the event pump observes a visible window.
@interface DuxelSurface : CAMetalLayer
@property(atomic) BOOL suspending;
@property(nonatomic, strong) NSLock *acquisition;
- (void)suspend;
@end

@implementation DuxelSurface
- (void)suspend {
    self.suspending = YES;
    // Bound the main-thread wait even if Metal is stalled.
    if ([_acquisition lockBeforeDate:[NSDate dateWithTimeIntervalSinceNow:0.020]])
        [_acquisition unlock];
}
- (id<CAMetalDrawable>)nextDrawable {
    [_acquisition lock];
    id<CAMetalDrawable> drawable = self.suspending ? nil : [super nextDrawable];
    [_acquisition unlock];
    return drawable;
}
@end

@interface DuxelView : NSView <NSWindowDelegate, NSTextInputClient>
@property(nonatomic, strong) NSMutableData *events;
@property(nonatomic) DuxelTracking tracking;
@property(nonatomic) DuxelRelativeEnabled relativeEnabled;
@property(nonatomic) BOOL relative;
- (void)releaseRelative;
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
@property(nonatomic) BOOL minimizeRequested;
- (void)beginMinimize;
- (void)restoreFromMinimize;
- (void)releaseInput;
@property(nonatomic) unsigned int invalidation;
@property(nonatomic) double refresh;
@property(nonatomic, strong) NSTrackingArea *pointerTracking;
@property(nonatomic, strong) DuxelSurface *surface;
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
    DuxelSurface *surface = [DuxelSurface layer];
    surface.acquisition = [NSLock new];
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
- (void)windowDidChangeScreen:(NSNotification *)note { [self updateRefresh]; }
- (void)updateRefresh {
    // A variable refresh display has no single interval to pace against.
    _refresh = 0;
    if (@available(macOS 12.0, *)) {
        NSScreen *screen = self.window.screen;
        double minimum = screen.minimumRefreshInterval;
        if (minimum == screen.maximumRefreshInterval) _refresh = minimum;
    }
}
- (void)windowDidExpose:(NSNotification *)note { _invalidation++; }
- (void)windowDidChangeOcclusionState:(NSNotification *)note { _invalidation++; }
// A visibility notification may arrive while nextEventMatchingMask: is
// blocked, without sending a corresponding NSEvent to the app.
- (void)visibilityChanged:(NSNotification *)note { _invalidation++; dx_wake(); }
- (void)willHide:(NSNotification *)note { [_surface suspend]; }
- (void)windowWillMiniaturize:(NSNotification *)note { [_surface suspend]; }
- (void)windowDidMiniaturize:(NSNotification *)note { _minimizeRequested = NO; [self visibilityChanged:note]; }
- (void)windowDidDeminiaturize:(NSNotification *)note { [self visibilityChanged:note]; }
// Stage Manager can move a window into its strip without sending either Dock
// notification. A fast minimize can even leave the window key. Check only
// our own window, once after that explicit action or a subsequent move.
- (void)checkMinimize {
    NSWindow *w = self.window;
    if (!_minimizeRequested || !w.visible || w.miniaturized) return;
    NSArray *info = CFBridgingRelease(CGWindowListCopyWindowInfo(
        kCGWindowListOptionIncludingWindow,(CGWindowID)w.windowNumber));
    NSDictionary *bounds = info.firstObject[(__bridge id)kCGWindowBounds];
    CGRect rect;
    if (bounds && CGRectMakeWithDictionaryRepresentation((__bridge CFDictionaryRef)bounds,&rect)
        && rect.size.width>0 && rect.size.width<w.frame.size.width*.5) return;
    [self restoreFromMinimize];
}
- (void)checkAfterMove {
    [NSObject cancelPreviousPerformRequestsWithTarget:self selector:@selector(checkMinimize) object:nil];
    [self performSelector:@selector(checkMinimize) withObject:nil afterDelay:.5];
}
- (void)windowDidMove:(NSNotification *)note {
    if (_minimizeRequested) [self checkAfterMove];
}
- (void)beginMinimize {
    _minimizeRequested = YES;
    [self releaseInput];
    [self checkAfterMove];
    dx_wake();
}
- (void)restoreFromMinimize {
    if (!_minimizeRequested) return;
    [NSObject cancelPreviousPerformRequestsWithTarget:self selector:@selector(checkMinimize) object:nil];
    _minimizeRequested = NO;
    _invalidation++;
    dx_wake();
}
- (void)windowDidBecomeKey:(NSNotification *)note { [self restoreFromMinimize]; _invalidation++; }
- (void)windowDidBecomeMain:(NSNotification *)note { [self restoreFromMinimize]; }
- (void)setFrameSize:(NSSize)size { [super setFrameSize:size]; [self updateDrawable]; }
- (BOOL)windowShouldClose:(NSWindow *)sender {
    self.wantsClose = YES; // Let Duxel finish presenting and accept/veto before closing.
    return NO;
}
- (void)windowDidResignKey:(NSNotification *)note {
    [self releaseInput];
}
- (void)releaseInput {
    [self releaseRelative];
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
- (void)rightMouseDragged:(NSEvent *)e {
    if (!_relative) { [self pointer:e kind:0]; return; }
    CGEventRef event = e.CGEvent;
    double x = event ? CGEventGetDoubleValueField(event,kCGEventUnacceleratedPointerMovementX) : 0;
    double y = event ? CGEventGetDoubleValueField(event,kCGEventUnacceleratedPointerMovementY) : 0;
    // Some pointing devices supply only the regular movement fields.
    if (!x && !y) { x = e.deltaX; y = e.deltaY; }
    [self emit:(DuxelEvent){11, 1, modifiers(e), 0, x, y}];
}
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
- (void)rightMouseDown:(NSEvent *)e {
    if (_relativeEnabled && _relativeEnabled() && !_relative && self.window.keyWindow && NSApp.active &&
        NSPointInRect([self convertPoint:e.locationInWindow fromView:nil],self.bounds) &&
        CGAssociateMouseAndMouseCursorPosition(false)==kCGErrorSuccess) {
        _relative = YES;
        [NSCursor hide];
    }
    [self pointer:e kind:_relative ? 10 : 1];
}
- (void)releaseRelative {
    if (!_relative) return;
    _relative = NO;
    CGAssociateMouseAndMouseCursorPosition(true);
    [NSCursor unhide];
}
- (void)otherMouseDown:(NSEvent *)e { [self pointer:e kind:1]; }
- (void)mouseUp:(NSEvent *)e { if (e != _forwarding) [self pointer:e kind:2]; }
- (void)rightMouseUp:(NSEvent *)e {
    [self releaseRelative];
    [self pointer:e kind:2];
}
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
// The game player removes the title bar for borderless fullscreen. AppKit
// would otherwise refuse keyboard focus when returning from another window.
- (BOOL)canBecomeKeyWindow { return YES; }
- (BOOL)canBecomeMainWindow { return YES; }

// Switching to another window alone must not pause the application.
- (void)miniaturize:(id)sender {
    DuxelView *view = (DuxelView *)self.contentView;
    if ([view isKindOfClass:DuxelView.class] && self.visible && !self.miniaturized && !self.attachedSheet &&
        [self standardWindowButton:NSWindowMiniaturizeButton].enabled) {
        [view beginMinimize];
    }
    [super miniaturize:sender];
}
- (void)deminiaturize:(id)sender {
    [super deminiaturize:sender];
    if ([self.contentView isKindOfClass:DuxelView.class])
        [(DuxelView *)self.contentView restoreFromMinimize];
}
- (void)makeKeyAndOrderFront:(id)sender {
    [super makeKeyAndOrderFront:sender];
    // An already-key window returning from the strip has no become-key notification.
    if (self.keyWindow && [self.contentView isKindOfClass:DuxelView.class])
        [(DuxelView *)self.contentView restoreFromMinimize];
}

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
        [NSNotificationCenter.defaultCenter addObserver:view selector:@selector(windowDidChangeScreen:)
            name:NSApplicationDidChangeScreenParametersNotification object:NSApp];
        [NSNotificationCenter.defaultCenter addObserver:view selector:@selector(willHide:)
            name:NSApplicationWillHideNotification object:NSApp];
        [NSNotificationCenter.defaultCenter addObserver:view selector:@selector(visibilityChanged:)
            name:NSApplicationDidHideNotification object:NSApp];
        [NSNotificationCenter.defaultCenter addObserver:view selector:@selector(visibilityChanged:)
            name:NSApplicationDidUnhideNotification object:NSApp];
        [view updateRefresh];
        if (@available(macOS 14.0, *)) [NSApp activate];
        return (__bridge_retained void *)window;
    }
}
void *dx_layer(void *handle) { return (__bridge void *)viewOf(handle).surface; }
void dx_relative(void *handle, DuxelRelativeEnabled enabled) { viewOf(handle).relativeEnabled = enabled; }
void dx_close(void *handle) {
    @autoreleasepool {
        [NSObject cancelPreviousPerformRequestsWithTarget:viewOf(handle) selector:@selector(checkMinimize) object:nil];
        [viewOf(handle) releaseRelative];
        viewOf(handle).relativeEnabled = NULL;
        NSWindow *w = (__bridge_transfer NSWindow *)handle;
        for (NSNotificationName name in @[NSApplicationDidChangeScreenParametersNotification,
            NSApplicationWillHideNotification, NSApplicationDidHideNotification, NSApplicationDidUnhideNotification])
            [NSNotificationCenter.defaultCenter removeObserver:viewOf(handle) name:name object:NSApp];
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
            if (view.relative && (!view.relativeEnabled || !view.relativeEnabled())) {
                [view releaseRelative];
                [view emit:(DuxelEvent){.kind=12}];
            }
            if (!e) break;
            [NSApp sendEvent:e];
            until = NSDate.distantPast;
        }
        view.tracking = NULL;
        [NSApp updateWindows];
        NSWindow *w = view.window;
        BOOL hidden = w.miniaturized || !w.visible || view.minimizeRequested;
        if (view.surface.suspending && !hidden) view.surface.suspending = NO;
        NSSize size = NSMakeSize(view.bounds.size.width*w.backingScaleFactor,view.bounds.size.height*w.backingScaleFactor);
        NSWorkspace *workspace = NSWorkspace.sharedWorkspace;
        NSAppearanceName appearance = [w.effectiveAppearance bestMatchFromAppearancesWithNames:@[NSAppearanceNameAqua, NSAppearanceNameDarkAqua]];
        NSColor *accent = [NSColor.controlAccentColor colorUsingColorSpace:NSColorSpace.sRGBColorSpace];
        *state = (DuxelState){round(size.width), round(size.height), view.wantsClose, !w.keyWindow || hidden,
            hidden, view.inLiveResize, [appearance isEqual:NSAppearanceNameDarkAqua],
            workspace.accessibilityDisplayShouldReduceMotion, w.backingScaleFactor,
            workspace.accessibilityDisplayShouldReduceTransparency, workspace.accessibilityDisplayShouldIncreaseContrast,
            ((unsigned)round(255*accent.redComponent) << 16) | ((unsigned)round(255*accent.greenComponent) << 8)
                | (unsigned)round(255*accent.blueComponent), view.invalidation, view.refresh};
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
