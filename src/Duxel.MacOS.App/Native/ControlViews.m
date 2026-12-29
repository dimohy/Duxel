#import "Controls.h"
#import <QuartzCore/QuartzCore.h>

// Mirrors MacNative.ControlView. Titles are regular captions, never editable
// or secure text. Frames are in the flipped coordinate system of DuxelView.
typedef struct {
    int kind, state, dark, segment;
    float x, y, width, height, value;
    int offset, length;
    float textX, textY, textWidth, textHeight;
} DXControlView;

@interface DXControlSlot : NSObject
@property(nonatomic, strong) NSView *view;
@property(nonatomic, readonly) NSControl *control;
@property(nonatomic, copy) NSString *title;
@property(nonatomic) int kind;
@property(nonatomic) CGRect editorViewport;
@end
@implementation DXControlSlot
- (NSControl *)control {
    return [_view isKindOfClass:NSControl.class] ? (NSControl *)_view : nil;
}
@end

@interface DXControlPlane : NSView
@property(nonatomic, copy) NSArray<DXControlSlot *> *slots;
@end
@implementation DXControlPlane
- (BOOL)isFlipped { return YES; }
// Hit-test real controls so AppKit can install gesture recognizers. The
// transparent region and editors still belong to DuxelView.
- (NSView *)hitTest:(NSPoint)point {
    NSView *hit = [super hitTest:point];
    if (!hit || hit == self) return nil;
    for (DXControlSlot *slot in _slots) {
        if (slot.kind > 4 && slot.kind < 12) continue;
        if (slot.control.enabled && (hit == slot.control || [hit isDescendantOf:slot.control])) return hit;
    }
    return nil;
}
@end

static void configure(DXControlSlot *slot, DXControlView view, BOOL reused) {
    NSRect rect = NSMakeRect(view.x, view.y, view.width, view.height);
    // Label alignment rectangles exclude the two-point text cell
    // margins. The extra space is transparent and never hit-testable.
    if (view.kind == 10 || view.kind == 11) rect = NSInsetRect(rect,-2,0);
    if (!NSEqualRects(slot.view.frame, rect)) slot.view.frame = rect;
    NSAppearanceName name = view.dark ? NSAppearanceNameDarkAqua : NSAppearanceNameAqua;
    BOOL changeAppearance = ![slot.view.appearance.name isEqual:name];
    if (changeAppearance) slot.view.appearance = [NSAppearance appearanceNamed:name];
    if ([slot.view isKindOfClass:NSProgressIndicator.class]) {
        NSProgressIndicator *bar = (NSProgressIndicator *)slot.view;
        if (bar.doubleValue != view.value) bar.doubleValue = view.value;
        return;
    }
    NSControl *part = slot.control;
    if (view.kind == 5 || view.kind == 8) {
        // A blank system editor supplies only the bezel and disclosure
        // button. Its text area is transparent to Duxel's editor below it.
        if (!reused) part.wantsLayer = YES;
        if (!reused || changeAppearance) {
            // Give the masked controls the same backing as a system field.
            // Without it the disclosure tint gets rounded once on the
            // transparent layer and again on the window.
            [part.effectiveAppearance performAsCurrentDrawingAppearance:^{
                part.layer.backgroundColor = NSColor.windowBackgroundColor.CGColor;
            }];
        }
        CGRect viewport = CGRectMake(view.textX,view.textY,view.textWidth,view.textHeight);
        CAShapeLayer *mask = (CAShapeLayer *)part.layer.mask;
        if (!mask || !CGRectEqualToRect(slot.editorViewport,viewport) ||
            !CGRectEqualToRect(mask.frame,part.layer.bounds)) {
            slot.editorViewport = viewport;
            mask = [CAShapeLayer layer];
            mask.frame = part.layer.bounds;
            mask.fillRule = kCAFillRuleEvenOdd;
            CGMutablePathRef path = CGPathCreateMutable();
            CGPathAddRect(path,NULL,CGRectInset(mask.bounds,-2,-2));
            CGPathAddRect(path,NULL,viewport);
            mask.path = path;
            CGPathRelease(path);
            part.layer.mask = mask;
        }
        if (mask.contentsScale != part.layer.contentsScale) mask.contentsScale = part.layer.contentsScale;
    }
    BOOL enabled = view.state < 4;
    BOOL pressed = view.state == 2 || view.state == 3;
    if (part.enabled != enabled) part.enabled = enabled;
    if (part.target) return; // An active AppKit gesture owns its transient state.
    NSControlStateValue state = (view.state & 1) ? NSControlStateValueOn : NSControlStateValueOff;
    switch (view.kind) {
        case 1: {
            NSButton *button = (NSButton *)part;
            button.bezelColor = NSColor.controlAccentColor;
            break;
        }
        case 2: case 3: {
            NSButton *button = (NSButton *)part;
            if (button.state != state) button.state = state;
            break;
        }
        case 4: {
            NSSwitch *toggle = (NSSwitch *)part;
            if (toggle.state != state) {
                if (reused && enabled && !NSWorkspace.sharedWorkspace.accessibilityDisplayShouldReduceMotion)
                    toggle.animator.state = state;
                else toggle.state = state;
            }
            break;
        }
        case 12: {
            NSSegmentedControl *segments = (NSSegmentedControl *)part;
            if (segments.selectedSegment != (NSInteger)view.value)
                segments.selectedSegment = (NSInteger)view.value;
            break;
        }
        case 13:
            if (part.floatValue != view.value) part.floatValue = view.value;
            break;
    }
    if (part.highlighted != pressed) part.highlighted = pressed;
}

static DXControlPlane *planeIn(NSView *root) {
    for (NSView *child in root.subviews)
        if ([child isKindOfClass:DXControlPlane.class]) return (DXControlPlane *)child;
    return nil;
}

NSControl *dx_control_at(NSView *root, NSEvent *event) {
    DXControlPlane *plane = planeIn(root);
    if (!plane) return nil;
    NSPoint point = [plane convertPoint:event.locationInWindow fromView:nil];
    for (DXControlSlot *slot in plane.slots.reverseObjectEnumerator) {
        // Menus, text editing and repeating steppers are managed by Duxel.
        if (slot.kind > 4 && slot.kind < 12) continue;
        if (slot.control.enabled && !slot.control.hiddenOrHasHiddenAncestor &&
            NSPointInRect(point,slot.control.frame)) return slot.control;
    }
    return nil;
}

int dx_control_views(void *handle, const DXControlView *views, int count, const unichar *titles, int length) {
    @autoreleasepool {
        if (!NSThread.isMainThread || !handle || count < 0 || count > 128 || (!views && count) ||
            length < 0 || (!titles && length)) return 0;
        NSView *root = ((__bridge NSWindow *)handle).contentView;
        DXControlPlane *plane = planeIn(root);
        if (!count) {
            [plane removeFromSuperview];
            return 1;
        }
        if (!plane) {
            plane = [[DXControlPlane alloc] initWithFrame:root.bounds];
            plane.autoresizingMask = NSViewWidthSizable | NSViewHeightSizable;
            plane.accessibilityHidden = YES;
            [root addSubview:plane];
        }
        NSMutableArray<DXControlSlot *> *unused = [plane.slots mutableCopy];
        NSMutableArray<DXControlSlot *> *next = [NSMutableArray arrayWithCapacity:count];
        for (int i = 0; i < count; ++i) {
            DXControlView v = views[i];
            if (v.offset < 0 || v.length < 0 || v.length > 256 || v.offset > length-v.length ||
                !isfinite(v.x) || !isfinite(v.y) || !isfinite(v.width) || !isfinite(v.height) ||
                v.width <= 0 || v.height <= 0 || !isfinite(v.value)) return 0;
            if ((v.kind == 5 || v.kind == 8) && (v.length || !(v.textX >= 0 && v.textY >= 0 &&
                v.textWidth > 0 && v.textHeight > 0 && v.textX+v.textWidth <= v.width &&
                v.textY+v.textHeight <= v.height))) return 0;
            NSString *title = v.length ? [[NSString alloc] initWithCharacters:titles+v.offset length:v.length] : @"";
            DXControlSlot *slot = nil;
            // Prefer the same screen position when several switches share no label.
            for (DXControlSlot *candidate in unused) {
                if (candidate.kind != v.kind || ![candidate.title isEqualToString:title]) continue;
                if (!slot) slot = candidate;
                NSPoint p = candidate.view.frame.origin;
                if (v.kind == 10 || v.kind == 11) p.x += 2;
                if (p.x == v.x && p.y == v.y) { slot = candidate; break; }
            }
            BOOL reused = slot != nil;
            if (slot) [unused removeObjectIdenticalTo:slot];
            else {
                slot = [DXControlSlot new];
                slot.title = title;
                slot.kind = v.kind;
                if (v.kind == 16) { // UiSystemControl.Progress is a passive NSView.
                    NSProgressIndicator *bar = [[NSProgressIndicator alloc] initWithFrame:NSZeroRect];
                    bar.style = NSProgressIndicatorStyleBar;
                    bar.indeterminate = NO;
                    bar.minValue = 0;
                    bar.maxValue = 1;
                    slot.view = bar;
                } else {
                    NSControl *part = dx_make_control((DXCell){v.kind, v.state}, title, v.value);
                    if (!part) return 0;
                    part.refusesFirstResponder = YES;
                    slot.view = part;
                }
                slot.view.accessibilityHidden = YES;
                [plane addSubview:slot.view];
            }
            configure(slot,v,reused);
            [next addObject:slot];
        }
        for (DXControlSlot *item in unused) [item.view removeFromSuperview];
        plane.slots = next;
        return 1;
    }
}
