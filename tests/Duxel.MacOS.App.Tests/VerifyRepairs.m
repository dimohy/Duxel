// Test-only snapshot. The app can resize while the render thread is drawing.
// Encode this copy between the repair and the reference pass, before either is
// submitted. Both passes then use the very same canvas, bounds and command queue.
#import "../../src/Duxel.Metal/Native/Metal.h"
#include "../../src/Duxel.Metal/Native/FrameTimer.h"
#import <objc/runtime.h>

static char snapshotKey;

int dx_test_frame_timer(void) {
    int timer = DXTimerNew;
    if (dx_waitForFrame(&timer, -.1) || dx_waitForFrame(&timer, .1) || timer != DXTimerNew) return 1;
    if (dx_waitForFrame(&timer, .001) || timer < 0) return 2;
    int first = timer;
    if (dx_waitForFrame(&timer, .001) || timer != first) return 3;
    if (dx_timerResult(&timer, EINTR) || timer != first) return 4;
    if (dx_timerResult(&timer, ETIMEDOUT) != ETIMEDOUT || timer != DXTimerDisabled) return 5;
    if (dx_waitForFrame(&timer, .001) || timer != DXTimerDisabled) return 6;
    // The process owns both ends. A pipe is a valid descriptor but not a kqueue.
    int fds[2];
    if (pipe(fds)) return 7;
    timer = fds[0];
    int result = dx_waitForFrame(&timer, .001);
    close(fds[1]);
    return result && timer == DXTimerDisabled ? 0 : 8;
}

int dx_test_snapshot_repair(void *device, int width, int height, const uint8_t **bgra) {
    @autoreleasepool {
        DXMetal *r = metal(device);
        id<MTLTexture> texture = r.target;
        if (!r.command || !texture || texture != (r.canvas ?: r.drawable.texture) || texture.width != width ||
            texture.height != height || texture.pixelFormat != MTLPixelFormatBGRA8Unorm)
            return fail(r, @"Expected the repaired Metal canvas before replay.");
        NSUInteger row = texture.width * 4, length = row * texture.height;
        // The device owns the mapping until the next snapshot or disposal.
        id<MTLBuffer> buffer = objc_getAssociatedObject(r, &snapshotKey);
        if (buffer.length != length) {
            buffer = [r.gpu newBufferWithLength:length options:MTLResourceStorageModeShared];
            if (!buffer) return fail(r, @"Metal repair readback allocation failed.");
            objc_setAssociatedObject(r, &snapshotKey, buffer, OBJC_ASSOCIATION_RETAIN_NONATOMIC);
        }
        [r finishEncoding];
        id<MTLBlitCommandEncoder> copy = [r.command blitCommandEncoder];
        if (!copy) return fail(r, @"Could not encode Metal repair readback.");
        [copy copyFromTexture:texture sourceSlice:0 sourceLevel:0 sourceOrigin:MTLOriginMake(0,0,0)
            sourceSize:MTLSizeMake(texture.width,texture.height,1) toBuffer:buffer
            destinationOffset:0 destinationBytesPerRow:row destinationBytesPerImage:length];
        [copy endEncoding];
        *bgra = buffer.contents;
        return 1;
    }
}
