// Match SampleControls.swift's public ScreenCaptureKit configuration. A
// renderer readback intentionally excludes NSViews and composition layers,
// so verify the window the user actually sees independently as well.
#import <AppKit/AppKit.h>
#import <QuartzCore/CAMetalLayer.h>
#import <ScreenCaptureKit/ScreenCaptureKit.h>
#import <stdatomic.h>

static atomic_int status;
static void fail(NSString *error) {
    fprintf(stderr, "style: %s\n", error.UTF8String);
    status = -1;
}

API_AVAILABLE(macos(14.4))
static void capture(NSString *path, BOOL catalog) {
    NSWindow *window = nil;
    for (NSWindow *w in NSApp.windows)
        if ([w.contentView isKindOfClass:NSClassFromString(@"DuxelView")]) { window = w; break; }
    NSView *canvas = window.contentView;
    CGSize size = canvas.bounds.size;
    if (!canvas || (catalog && !NSEqualSizes(size, NSMakeSize(810,568)))) {
        fail(@"unexpected canvas size"); return;
    }
    // A framebuffer readback alone cannot detect a stretched or misplaced surface.
    CAMetalLayer *metal = nil;
    for (CALayer *layer in canvas.layer.sublayers) {
        if (![layer isKindOfClass:CAMetalLayer.class]) continue;
        if (metal) { fail(@"multiple presentation surfaces"); return; }
        metal = (CAMetalLayer *)layer;
    }
    if (!metal || metal.hidden || !CGRectEqualToRect(metal.frame, canvas.bounds) ||
        metal.drawableSize.width != round(size.width * metal.contentsScale) ||
        metal.drawableSize.height != round(size.height * metal.contentsScale)) {
        fail(@"presentation surface does not cover the content view"); return;
    }
    if (catalog) {
        int controls = 0, layers = 0;
        for (NSView *group in canvas.subviews)
            for (NSView *view in group.subviews)
                if (([view isKindOfClass:NSControl.class] || [view isKindOfClass:NSProgressIndicator.class]) &&
                    !view.hiddenOrHasHiddenAncestor) ++controls;
        for (CALayer *layer in canvas.layer.sublayers)
            if ([layer.name isEqualToString:@"Duxel.Ink"] && !layer.hidden) ++layers;
        printf("window controls=%d drawingLayers=%d\n",controls,layers); fflush(stdout);
        BOOL native = [NSProcessInfo.processInfo.environment[@"DUXEL_VERIFY_APPKIT"] isEqualToString:@"1"];
        if (native ? !controls || layers : controls || !layers) {
            fail(@"unexpected renderer in window hierarchy"); return;
        }
    }
    CGWindowID number = (CGWindowID)window.windowNumber;
    CGFloat scale = window.backingScaleFactor;
    SCStreamConfiguration *cfg = [SCStreamConfiguration new];
    cfg.width = window.frame.size.width * scale;
    cfg.height = window.frame.size.height * scale;
    cfg.colorSpaceName = kCGColorSpaceSRGB;
    cfg.showsCursor = NO;
    cfg.ignoreShadowsSingleWindow = YES;
    [SCShareableContent getCurrentProcessShareableContentWithCompletionHandler:^(SCShareableContent *list, NSError *error) {
        for (SCWindow *w in list.windows) {
            if (w.windowID != number) continue;
            SCContentFilter *filter = [[SCContentFilter alloc] initWithDesktopIndependentWindow:w];
            [SCScreenshotManager captureImageWithFilter:filter configuration:cfg completionHandler:^(CGImageRef image, NSError *reason) {
                if (!image || CGImageGetWidth(image) != cfg.width || CGImageGetHeight(image) != cfg.height ||
                    CGImageGetHeight(image) < size.height * scale) {
                    fail(reason.localizedDescription ?: @"unexpected capture size"); return;
                }
                CGRect rect = CGRectMake(0, CGImageGetHeight(image)-size.height*scale, size.width*scale, size.height*scale);
                CGImageRef content = CGImageCreateWithImageInRect(image, rect);
                if (!content) { fail(@"window crop failed"); return; }
                NSBitmapImageRep *bitmap = [[NSBitmapImageRep alloc] initWithCGImage:content];
                CGImageRelease(content);
                NSData *png = [bitmap representationUsingType:NSBitmapImageFileTypePNG properties:@{}];
                NSError *writeError = nil;
                if (![png writeToFile:path options:NSDataWritingWithoutOverwriting error:&writeError]) {
                    fail(writeError.localizedDescription ?: @"PNG encoding failed"); return;
                }
                status = 2;
            }];
            return;
        }
        fail(error.localizedDescription ?: @"the current process did not publish its window");
    }];
}

// One outstanding request. Consume its result before allowing the next
// capture, without blocking the main queue while the window is inactive.
int dx_style_window(const char *path, int catalog) {
    if (@available(macOS 14.4,*)) {
        int expected = 0;
        if (atomic_compare_exchange_strong(&status, &expected, 1)) {
            NSString *file = [NSString stringWithUTF8String:path];
            dispatch_async(dispatch_get_main_queue(), ^{ capture(file,catalog != 0); });
            return 1;
        }
        if (expected != 1) status = 0;
        return expected;
    }
    return -1;
}
