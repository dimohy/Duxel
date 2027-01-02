#import "Metal.h"

@implementation DXDisplayTiming
@end

// All rendering and copies use ONE Metal queue. The serial presenter can wait
// for Core Animation without blocking UI input or accumulating stale pictures.
// The monitor orders the blit after the latest committed render and before any
// subsequent overwrite. Never hold it while asking the layer for a drawable.
static void present(DXMetal *r, id<MTLCommandBuffer> cmd, id<CAMetalDrawable> drawable, NSUInteger frame) {
    if (r.profile || r.trace) {
        // Core Animation may invoke this block with an internal lock held.
        // Do not acquire the submission monitor or touch the renderer here.
        DXDisplayTiming *timing = r.displayTiming;
        BOOL trace = r.trace;
        double requested = CACurrentMediaTime();
        [drawable addPresentedHandler:^(id<MTLDrawable> d) {
            double t = d.presentedTime;
            if (t<=0) return;
            double interval;
            @synchronized (timing) {
                if (t<=timing.lastPresented) return;
                interval = timing.lastPresented>0 ? t-timing.lastPresented : 0;
                timing.interval = interval;
                timing.lastPresented = t;
                timing.latency = t-requested;
                timing.presented++;
            }
            if (trace) fprintf(stderr,"[metal-display] %lu %.6f %.3f\n",(unsigned long)frame,t,interval*1000);
        }];
    }
    [cmd presentDrawable:drawable];
    [cmd commit];
    double t = CACurrentMediaTime();
    r.queueInterval = r.queued ? t-r.queueTime : 0;
    r.queueTime = t;
    r.queued++;
    if (r.trace) fprintf(stderr,"[metal-queue] %lu %.6f\n",(unsigned long)frame,t);
}

// A retained image is independent of presentation cadence. Copy the clean
// composite to the acquired drawable, then draw diagnostics on that drawable.
// The producer must never read the outlines as next frame's backdrop.
int copyCanvas(DXMetal *r, id<MTLCommandBuffer> buffer, id<MTLTexture> image, id<MTLTexture> output, const DXRegions *outlines) {
    id<MTLBlitCommandEncoder> blit = [buffer blitCommandEncoder];
    if (!blit) return fail(r,@"Could not begin Metal presentation copy.");
    [blit copyFromTexture:image toTexture:output];
    [blit endEncoding];
    return outlines->count ? renderOutlines(r,buffer,output,outlines) : 1;
}

static void presentLatest(DXMetal *r) {
    while (true) {
        @autoreleasepool {
            @synchronized (r) {
                if (!r.pendingImage || r.failure) {
                    r.presenting = NO;
                    return;
                }
            }
            id<CAMetalDrawable> drawable = [r.layer nextDrawable];
            @synchronized (r) {
                id<MTLTexture> image = r.pendingImage;
                r.pendingImage = nil;
                if (!drawable || drawable.texture.width!=image.width || drawable.texture.height!=image.height) {
                    r.missed = YES;
                    continue;
                }
                id<MTLCommandBuffer> buffer = [r.queue commandBuffer];
                if (copyCanvas(r,buffer,image,drawable.texture,&r->pendingOutlines)<0) continue;
                [buffer addCompletedHandler:^(id<MTLCommandBuffer> command) {
                    if (command.status==MTLCommandBufferStatusError) r.failure = command.error.localizedDescription;
                }];
                present(r,buffer,drawable,r.pendingFrame);
            }
        }
    }
}

int acquireSurface(DXMetal *r, int mode, BOOL vsync, int *width, int *height) {
    if (r.mailbox && mode!=DXMailbox) dispatch_sync(r.presenter, ^{});
    r.mailbox = mode==DXMailbox;
    r->outlines.count = 0;
    if (r.layer.displaySyncEnabled != vsync) r.layer.displaySyncEnabled = vsync;
    BOOL lowLatency = mode==DXDirectLowLatency;
    if (lowLatency!=r.lowLatency && r.ring.count>1) {
        r.lowLatency = lowLatency;
        NSUInteger drawables = lowLatency ? 2 : 3;
        r.layer.maximumDrawableCount = drawables;
        if (r.trace) fprintf(stderr,"[metal-drawables] %lu %lu\n", (unsigned long)r.frame, (unsigned long)drawables);
    }
    CGSize size = r.layer.drawableSize;
    if (size.width<1 || size.height<1) return 0;
    if (!r.mailbox) {
        // Keep nextDrawable on the producer for VSync and frame pacing.
        r.drawable = [r.layer nextDrawable];
        if (!r.drawable) return 0;
        size = CGSizeMake(r.drawable.texture.width,r.drawable.texture.height);
    }
    if (mode==DXDirect || mode==DXDirectLowLatency) r.canvas = nil;
    else if (r.canvas.width!=size.width || r.canvas.height!=size.height) {
        r.canvas = makeTarget(r,size.width,size.height,1,MTLPixelFormatBGRA8Unorm);
        if (!r.canvas) {
            r.drawable = nil;
            return fail(r,@"Could not allocate the Metal presentation image.");
        }
    }
    *width = (int)size.width;
    *height = (int)size.height;
    return 1;
}

void submitSurface(DXMetal *r, id<MTLCommandBuffer> buffer, NSUInteger frame) {
    @synchronized (r) {
        r.missed = NO;
        if (!r.mailbox) {
            present(r,buffer,r.drawable,frame);
            return;
        }
        [buffer commit];
        r.pendingImage = r.canvas;
        r->pendingOutlines = r->outlines;
        r.pendingFrame = frame;
        if (!r.presenting) {
            r.presenting = YES;
            dispatch_async(r.presenter, ^{ presentLatest(r); });
        }
    }
}

void readPresentation(DXMetal *r, DXStats *stats) {
    @synchronized (r) {
        stats->queued = r.queued;
        stats->queueTime = r.queueTime;
        stats->queueInterval = r.queueInterval;
    }
    DXDisplayTiming *timing = r.displayTiming;
    @synchronized (timing) {
        stats->presented = timing.presented;
        stats->presentedInterval = timing.interval;
        stats->presentedTime = timing.lastPresented;
        stats->displayLatency = timing.latency;
    }
}
