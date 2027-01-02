#import "Metal.h"
#include "FrameTimer.h"

@implementation DXImage
@end

@implementation DXPages
- (instancetype)init {
    self = [super init];
    if (self) _buffers = [NSMutableArray array];
    return self;
}
- (id<MTLBuffer>)reserve:(NSUInteger)size device:(id<MTLDevice>)device offset:(NSUInteger *)offset {
    NSUInteger aligned = (size+255) & ~(NSUInteger)255;
    if (_page < _buffers.count && _used && _used + aligned > _buffers[_page].length) {
        _page++;
        _used = 0;
    }
    if (_page == _buffers.count || _buffers[_page].length < aligned) {
        id<MTLBuffer> b = [device newBufferWithLength:MAX(aligned, 1024*1024) options:MTLResourceStorageModeShared];
        if (!b) return nil;
        _buffers[_page] = b;
    }
    *offset = _used;
    _used += aligned;
    _uploaded += size;
    return _buffers[_page];
}
@end

@implementation DXMetal
- (int)fail:(NSString *)message {
    self.failure = message;
    return -1;
}
- (void)finishEncoding {
    [_encoder endEncoding];
    _encoder = nil;
    [_blit endEncoding];
    _blit = nil;
}
- (id<MTLBuffer>)upload:(const void *)bytes length:(NSUInteger)length offset:(NSUInteger *)offset {
    *offset = 0;
    if (!length) return _empty;
    id<MTLBuffer> page = [_pages reserve:length device:_gpu offset:offset];
    if (page && bytes) memcpy((uint8_t *)page.contents + *offset, bytes, length);
    return page;
}
@end

static id<MTLRenderPipelineState> pipeline(DXMetal *r, BOOL quad) {
    NSNumber *key = @(r.samples*4 + (quad ? 2 : 0) + r.useDepth);
    id<MTLRenderPipelineState> p = r.pipelines[key];
    if (p) return p;
    MTLRenderPipelineDescriptor *d = [MTLRenderPipelineDescriptor new];
    d.vertexFunction = [r.library newFunctionWithName:quad ? @"shapeVertex" : @"triangle"];
    d.fragmentFunction = [r.library newFunctionWithName:quad ? @"quadInk" : @"triangleInk"];
    d.rasterSampleCount = r.samples;
    if (r.useDepth) d.depthAttachmentPixelFormat = MTLPixelFormatDepth32Float;
    MTLRenderPipelineColorAttachmentDescriptor *a = d.colorAttachments[0];
    a.pixelFormat = MTLPixelFormatBGRA8Unorm;
    a.blendingEnabled = YES;
    a.sourceRGBBlendFactor = a.sourceAlphaBlendFactor = MTLBlendFactorOne;
    a.destinationRGBBlendFactor = a.destinationAlphaBlendFactor = MTLBlendFactorOneMinusSourceAlpha;
    NSError *error;
    p = [r.gpu newRenderPipelineStateWithDescriptor:d error:&error];
    if (!p) { [r fail:error.localizedDescription]; return nil; }
    r.pipelines[key] = p;
    return p;
}

id<MTLTexture> makeTarget(DXMetal *r, NSUInteger w, NSUInteger h, NSUInteger samples, MTLPixelFormat format) {
    return makeAttachment(r,w,h,samples,format,MTLStorageModePrivate);
}

id<MTLTexture> makeAttachment(DXMetal *r, NSUInteger w, NSUInteger h, NSUInteger samples, MTLPixelFormat format, MTLStorageMode storage) {
    if (w<1 || h<1 || w>16384 || h>16384) return nil;
    MTLTextureDescriptor *d = [MTLTextureDescriptor texture2DDescriptorWithPixelFormat:format width:w height:h mipmapped:NO];
    d.storageMode = storage;
    d.usage = MTLTextureUsageRenderTarget;
    if (samples > 1) {
        d.textureType = MTLTextureType2DMultisample;
        d.sampleCount = samples;
    } else if (format != MTLPixelFormatDepth32Float) d.usage |= MTLTextureUsageShaderRead;
    id<MTLTexture> texture = [r.gpu newTextureWithDescriptor:d];
    if (r.trace && texture && (samples>1 || format==MTLPixelFormatDepth32Float))
        fprintf(stderr,"[metal-attachment] %lux%lu %lux format=%lu storage=%lu bytes=%lu\n",
                (unsigned long)w,(unsigned long)h,(unsigned long)samples,(unsigned long)format,
                (unsigned long)storage,(unsigned long)texture.allocatedSize);
    return texture;
}

int beginPass(DXMetal *r, BOOL load, unsigned int color) {
    r.triangles = pipeline(r,NO);
    r.quads = pipeline(r,YES);
    if (!r.triangles || !r.quads) return -1;
    MTLRenderPassDescriptor *pass = [MTLRenderPassDescriptor renderPassDescriptor];
    MTLRenderPassColorAttachmentDescriptor *a = pass.colorAttachments[0];
    a.texture = r.target;
    a.loadAction = load ? MTLLoadActionLoad : MTLLoadActionClear;
    a.clearColor = MTLClearColorMake((color&255)/255., ((color>>8)&255)/255., ((color>>16)&255)/255., (color>>24)/255.);
    a.storeAction = MTLStoreActionStore;
    if (r.samples>1) {
        // A filter or mesh interrupts the UI pass. Its samples must survive
        // until the next encoder loads them. Single-pass UI resolves once.
        if (load && !r.preserveSamples) return fail(r,@"Cannot resume a discarded multisample pass.");
        MTLStorageMode storage = r.preserveSamples ? MTLStorageModePrivate : r.transientStorage;
        if (r.msaa.width != r.target.width || r.msaa.height != r.target.height ||
            r.msaa.sampleCount != r.samples || r.msaa.storageMode != storage)
            r.msaa = makeAttachment(r,r.target.width,r.target.height,r.samples,MTLPixelFormatBGRA8Unorm,storage);
        if (!r.msaa) return fail(r,@"Could not allocate the multisample attachment.");
        a.texture = r.msaa;
        a.resolveTexture = r.target;
        a.storeAction = r.preserveSamples ? MTLStoreActionStoreAndMultisampleResolve : MTLStoreActionMultisampleResolve;
    }
    if (r.useDepth) {
        if (r.depth.width != r.target.width || r.depth.height != r.target.height || r.depth.sampleCount != r.samples)
            r.depth = makeAttachment(r,r.target.width,r.target.height,r.samples,MTLPixelFormatDepth32Float,r.transientStorage);
        if (!r.depth) return fail(r,@"Could not allocate the depth attachment.");
        pass.depthAttachment.texture = r.depth;
        pass.depthAttachment.loadAction = MTLLoadActionClear;
        pass.depthAttachment.storeAction = MTLStoreActionDontCare;
        pass.depthAttachment.clearDepth = 1;
    }
    r.encoder = [r.command renderCommandEncoderWithDescriptor:pass];
    if (!r.encoder) return fail(r,@"Could not begin the Metal render pass.");
    if (r.useDepth) [r.encoder setDepthStencilState:r.testDepth];
    return 1;
}

void *dm_create(void *layer, const char *source, int frames, uintptr_t white, uintptr_t font, int nearest,
                int profile, int *features, char *message, int capacity) {
    @autoreleasepool {
        DXMetal *r = [DXMetal new];
        r->frameTimer = DXTimerNew;
        r.layer = (__bridge CAMetalLayer *)layer;
        r.gpu = MTLCreateSystemDefaultDevice();
        if (!r.gpu) { describe(@"No Metal device.",message,capacity); return NULL; }
        r.layer.device = r.gpu;
        r.layer.pixelFormat = MTLPixelFormatBGRA8Unorm;
        r.layer.framebufferOnly = NO; // Backdrop sampling and explicit framebuffer captures.
        r.layer.maximumDrawableCount = MIN(3, MAX(2, frames+1));
        r.presenter = dispatch_queue_create("dev.duxel.metal.present",DISPATCH_QUEUE_SERIAL);
        r.queue = [r.gpu newCommandQueue];
        NSError *error;
        r.library = [r.gpu newLibraryWithSource:[NSString stringWithUTF8String:source] options:nil error:&error];
        if (!r.library || !r.queue) { describe(error.localizedDescription,message,capacity); return NULL; }
        r.pipelines = [NSMutableDictionary dictionary];
        r.images = [NSMutableDictionary dictionary];
        r.filters = [NSMutableDictionary dictionary];
        MTLSamplerDescriptor *sampler = [MTLSamplerDescriptor new];
        sampler.minFilter = sampler.magFilter = MTLSamplerMinMagFilterLinear;
        sampler.mipFilter = MTLSamplerMipFilterLinear;
        r.trilinear = [r.gpu newSamplerStateWithDescriptor:sampler];
        r.whiteId = white;
        r.fontId = font;
        r.nearest = nearest;
        r.profile = profile;
        r.displayTiming = [DXDisplayTiming new];
        r.trace = getenv("DUXEL_METAL_PROFILE") && strcmp(getenv("DUXEL_METAL_PROFILE"),"1") == 0;
        r.transientStorage = MTLStorageModePrivate;
        const char *memoryless = getenv("DUXEL_METAL_MEMORYLESS");
        if (@available(macOS 11.0, *)) {
            if ((!memoryless || strcmp(memoryless,"0")!=0) && [r.gpu supportsFamily:MTLGPUFamilyApple1])
                r.transientStorage = MTLStorageModeMemoryless;
        }
        r.empty = [r.gpu newBufferWithLength:256 options:MTLResourceStorageModeShared];
        r.white = [DXImage new];
        r.white.texture = [r.gpu newTextureWithDescriptor:[MTLTextureDescriptor
            texture2DDescriptorWithPixelFormat:MTLPixelFormatRGBA8Unorm width:1 height:1 mipmapped:NO]];
        uint32_t pixel = UINT32_MAX;
        [r.white.texture replaceRegion:MTLRegionMake2D(0,0,1,1) mipmapLevel:0 withBytes:&pixel bytesPerRow:4];
        if (!r.empty || !r.white.texture) { describe(@"Metal resource allocation failed.",message,capacity); return NULL; }
        MTLDepthStencilDescriptor *depth = [MTLDepthStencilDescriptor new];
        depth.depthCompareFunction = MTLCompareFunctionLessEqual;
        depth.depthWriteEnabled = YES;
        r.testDepth = [r.gpu newDepthStencilStateWithDescriptor:depth];
        depth.depthCompareFunction = MTLCompareFunctionAlways;
        depth.depthWriteEnabled = NO;
        r.noDepth = [r.gpu newDepthStencilStateWithDescriptor:depth];
        NSMutableArray *pool = [NSMutableArray array];
        for (int i=0;i<MIN(3,frames);i++) [pool addObject:[DXPages new]];
        r.ring = pool;
        r.available = dispatch_semaphore_create(pool.count);
        *features = ([r.gpu supportsBCTextureCompression] ? 1 : 0) | ([r.gpu supportsFamily:MTLGPUFamilyApple3] ? 6 : 0);
        describe(r.gpu.name,message,capacity);
        return (__bridge_retained void *)r;
    }
}

void dm_error(void *ptr, char *message, int capacity) {
    @autoreleasepool { describe(metal(ptr).failure,message,capacity); }
}
void dm_dispose(void *ptr) {
    @autoreleasepool {
        DXMetal *r = (__bridge_transfer DXMetal *)ptr;
        for (int i=0;i<r.ring.count;i++) dispatch_semaphore_wait(r.available,DISPATCH_TIME_FOREVER);
        // libdispatch requires the initial permit count when disposing a semaphore.
        for (int i=0;i<r.ring.count;i++) dispatch_semaphore_signal(r.available);
        dispatch_sync(r.presenter, ^{});
        if (r->frameTimer >= 0) close(r->frameTimer);
        r.layer.device = nil;
    }
}

int dm_current(void *ptr, int width, int height, DXStats *stats) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        if (r.failure) return -1;
        CGSize size = r.layer.drawableSize;
        readPresentation(r,stats);
        @synchronized (r) {
            return !r.missed && width>0 && height>0 && size.width==width && size.height==height;
        }
    }
}

int dm_begin(void *ptr, int vsync, int samples, int mode, double acquireAt, int *width, int *height) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        if (r.failure) return -1;
        dispatch_semaphore_wait(r.available,DISPATCH_TIME_FOREVER);
        if (acquireAt > 0 && vsync && mode == DXDirect && r.ring.count > 1 && r->frameTimer != DXTimerDisabled) {
            double now = CACurrentMediaTime();
            int error = dx_waitForFrame(&r->frameTimer, acquireAt - now);
            if (error) NSLog(@"Duxel: frame timer disabled (%d). Continuing with Metal drawable pacing.", error);
            if (r.trace) fprintf(stderr, "[metal-alignment] %lu %.4f %d\n",
                                 (unsigned long)r.frame, (CACurrentMediaTime()-now)*1000, error);
        }
        int acquired = acquireSurface(r,mode,vsync,width,height);
        if (acquired<=0) { dispatch_semaphore_signal(r.available); return acquired; }
        r.command = [r.queue commandBuffer];
        if (!r.command) {
            r.drawable = nil;
            dispatch_semaphore_signal(r.available);
            return fail(r,@"No Metal command buffer was available.");
        }
        r.submitted = NO;
        r.samples = samples;
        while (r.samples > 1 && ![r.gpu supportsTextureSampleCount:r.samples]) r.samples /= 2;
        r.pages = r.ring[r.frame%r.ring.count];
        r.pages.used = r.pages.page = r.pages.uploaded = r.draws = 0;
        if (r.frame > r.snapshotTick + 1) {
            r.snapshot = nil;
            r.snapshotId = 0;
        }
        return 1;
    }
}

void dm_abort(void *ptr) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        if (!r.command) return;
        [r finishEncoding];
        if (!r.submitted) dispatch_semaphore_signal(r.available);
        r.command = nil;
        r.target = nil;
        r.drawable = nil;
    }
}

int dm_end(void *ptr, uint8_t *rgba, int length, DXStats *stats) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        [r finishEncoding];
        id<MTLCommandBuffer> cmd = r.command;
        id<MTLBuffer> readback = nil;
        NSUInteger w = r.target.width, h = r.target.height;
        if (rgba) {
            if (length != w*h*4) return fail(r,@"Unexpected capture dimensions.");
            readback = [r.gpu newBufferWithLength:length options:MTLResourceStorageModeShared];
            if (!readback) return fail(r,@"Metal capture allocation failed.");
            id<MTLBlitCommandEncoder> copy = [cmd blitCommandEncoder];
            [copy copyFromTexture:r.target sourceSlice:0 sourceLevel:0 sourceOrigin:MTLOriginMake(0,0,0)
                sourceSize:MTLSizeMake(w,h,1) toBuffer:readback destinationOffset:0 destinationBytesPerRow:w*4
                destinationBytesPerImage:length];
            [copy endEncoding];
        }
        if (r.canvas && r.drawable && copyCanvas(r,cmd,r.canvas,r.drawable.texture,&r->outlines)<0) return -1;
        NSUInteger frame = ++r.frame;
        if (r.trace) fprintf(stderr,"[metal-upload] %lu %lu\n",(unsigned long)frame,(unsigned long)r.pages.uploaded);
        [cmd addCompletedHandler:^(id<MTLCommandBuffer> buffer) {
            if (buffer.status == MTLCommandBufferStatusError) r.failure = buffer.error.localizedDescription;
            if (r.profile || r.trace) {
                double us = MAX(0,(buffer.GPUEndTime-buffer.GPUStartTime)*1e6);
                r.gpuUs = us;
                if (r.trace) fprintf(stderr,"[metal-gpu] %lu %.3f\n",(unsigned long)frame,us);
            }
            dispatch_semaphore_signal(r.available);
        }];
        r.submitted = YES;
        submitSurface(r,cmd,frame);
        if (rgba) {
            [cmd waitUntilCompleted];
            if (cmd.status == MTLCommandBufferStatusError) return fail(r,cmd.error.localizedDescription);
            const uint8_t *bgra = readback.contents;
            for (int i=0;i<length;i+=4) {
                rgba[i] = bgra[i+2]; rgba[i+1] = bgra[i+1];
                rgba[i+2] = bgra[i]; rgba[i+3] = bgra[i+3];
            }
        }
        *stats = (DXStats){ .gpuUs=r.gpuUs, .uploaded=r.pages.uploaded, .draws=r.draws, .samples=(int)r.samples };
        readPresentation(r,stats);
        r.target = nil;
        r.command = nil;
        r.drawable = nil;
        return r.failure ? -1 : 1;
    }
}
