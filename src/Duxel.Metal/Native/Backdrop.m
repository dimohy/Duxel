#import "Metal.h"

// The old frame is captured at submission time. A new reveal may interrupt the
// previous one, in which case its texture stays alive through the command buffer.
int dm_theme(void *ptr, uintptr_t capture, uintptr_t reveal) {
    DXMetal *r = metal(ptr);
    if (!capture && (!r.themeId || r.themeId == reveal)) return 1;
    @autoreleasepool {
        if (r.themeId) [r.images removeObjectForKey:@(r.themeId)];
        r.themeId = capture;
        if (!capture) return 1;
        [r finishEncoding];
        DXImage *image = [DXImage new];
        id<MTLTexture> source = r.target;
        image.texture = makeTarget(r,source.width,source.height,1,source.pixelFormat);
        if (!image.texture) return fail(r,@"Could not allocate a theme transition snapshot.");
        image.flags = 4;
        id<MTLBlitCommandEncoder> blit = [r.command blitCommandEncoder];
        [blit copyFromTexture:source toTexture:image.texture];
        [blit endEncoding];
        r.images[@(capture)] = image;
        return 1;
    }
}

int dm_filterProgram(void *ptr, int key, const char *source) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        NSError *error;
        id<MTLLibrary> lib = [r.gpu newLibraryWithSource:[NSString stringWithUTF8String:source] options:nil error:&error];
        if (!lib) return fail(r,error.localizedDescription);
        id<MTLFunction> f = [lib newFunctionWithName:@"main0"];
        if (!f) return fail(r,@"The Metal backdrop program requires a main0 fragment function.");
        r.filters[@(key)] = f;
        return 1;
    }
}

int dm_brush(void *ptr, int program, uintptr_t ident, int width, int height, const void *params) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        [r finishEncoding];
        NSNumber *key = @(program);
        id<MTLRenderPipelineState> state = r.pipelines[key];
        if (!state) {
            MTLRenderPipelineDescriptor *d = [MTLRenderPipelineDescriptor new];
            d.vertexFunction = [r.library newFunctionWithName:@"cover"];
            d.fragmentFunction = r.filters[key];
            d.colorAttachments[0].pixelFormat = MTLPixelFormatRGBA8Unorm;
            NSError *error;
            state = [r.gpu newRenderPipelineStateWithDescriptor:d error:&error];
            if (!state) return fail(r,error.localizedDescription);
            r.pipelines[key] = state;
        }
        DXImage *image = [DXImage new];
        image.texture = makeTarget(r,width,height,1,MTLPixelFormatRGBA8Unorm);
        if (!image.texture) return fail(r,@"Could not allocate a shader brush texture.");
        MTLRenderPassDescriptor *pass = [MTLRenderPassDescriptor renderPassDescriptor];
        pass.colorAttachments[0].texture = image.texture;
        pass.colorAttachments[0].storeAction = MTLStoreActionStore;
        r.encoder = [r.command renderCommandEncoderWithDescriptor:pass];
        [r.encoder setRenderPipelineState:state];
        [r.encoder setFragmentBytes:params length:6*sizeof(vector_float4) atIndex:0];
        [r.encoder drawPrimitives:MTLPrimitiveTypeTriangle vertexStart:0 vertexCount:3];
        [r finishEncoding];
        r.images[@(ident)] = image;
        r.draws++;
        return 1;
    }
}

static id<MTLRenderPipelineState> filterPipeline(DXMetal *r, int program) {
    NSNumber *key = @(256 + program*32 + r.samples*2 + r.useDepth);
    id<MTLRenderPipelineState> state = r.pipelines[key];
    if (state) return state;
    MTLRenderPipelineDescriptor *d = [MTLRenderPipelineDescriptor new];
    d.vertexFunction = [r.library newFunctionWithName:@"cover"];
    d.fragmentFunction = r.filters[@(program)];
    d.rasterSampleCount = r.samples;
    if (r.useDepth) d.depthAttachmentPixelFormat = MTLPixelFormatDepth32Float;
    MTLRenderPipelineColorAttachmentDescriptor *a = d.colorAttachments[0];
    a.pixelFormat = MTLPixelFormatBGRA8Unorm;
    a.blendingEnabled = YES;
    a.sourceRGBBlendFactor = a.sourceAlphaBlendFactor = MTLBlendFactorOne;
    a.destinationRGBBlendFactor = a.destinationAlphaBlendFactor = MTLBlendFactorOneMinusSourceAlpha;
    NSError *error;
    state = [r.gpu newRenderPipelineStateWithDescriptor:d error:&error];
    if (!state) { [r fail:error.localizedDescription]; return nil; }
    r.pipelines[key] = state;
    return state;
}

int dm_filter(void *ptr, int key, DXRect clip, DXRect bounds, float margin, float opacity,
              int snapshot, int levels, const void *parameters, int count,
              int reserveWidth, int reserveHeight, int reserveLevels) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        if (count<0 || count>32 || levels<0 || levels>6) return fail(r,@"Invalid backdrop parameters.");
        MTLScissorRect pieces[DXMaxRegions];
        int pieceCount = clipScissors(r,clip,pieces);
        if (!pieceCount) return 1;
        vector_float2 scale = r->scale;
        float x = (bounds.x-r->surface.x)*scale.x, y = (bounds.y-r->surface.y)*scale.y;
        int left = MAX(0,floorf(x-margin*scale.x)), top = MAX(0,floorf(y-margin*scale.y));
        int width = MIN((float)r.target.width,ceilf(x+(bounds.w+margin)*scale.x))-left;
        int height = MIN((float)r.target.height,ceilf(y+(bounds.h+margin)*scale.y))-top;
        if (width<=0 || height<=0) return 1;
        while (levels && (1<<levels)>MIN(width,height)) levels--;
        id<MTLTexture> image = snapshot ? r.snapshot : r.backdrop;
        BOOL capture = !snapshot || snapshot!=r.snapshotId || r.snapshotWidth!=width ||
            r.snapshotHeight!=height || levels!=r.snapshotLevels;
        // Keep the copy and its clamp rectangle exact. Only the reusable
        // storage is sized for the largest live filter in the pass.
        int w = snapshot ? width : MAX(width,reserveWidth);
        int h = snapshot ? height : MAX(height,reserveHeight);
        int mip = snapshot ? levels : MAX(levels,reserveLevels);
        if (image.width<w || image.height<h || image.mipmapLevelCount<=mip) {
            MTLTextureDescriptor *d = [MTLTextureDescriptor texture2DDescriptorWithPixelFormat:r.target.pixelFormat
                width:MAX(image.width,(w+63)&~63) height:MAX(image.height,(h+63)&~63) mipmapped:NO];
            d.mipmapLevelCount = MAX(image.mipmapLevelCount,mip+1);
            d.storageMode = MTLStorageModePrivate;
            d.usage = MTLTextureUsageShaderRead;
            image = [r.gpu newTextureWithDescriptor:d];
            if (!image) return fail(r,@"Could not allocate Metal backdrop.");
            if (snapshot) r.snapshot = image;
            else r.backdrop = image;
            capture = YES;
        }
        if (snapshot) {
            r.snapshotTick = r.frame;
            r.snapshotId = snapshot;
            r.snapshotWidth = width;
            r.snapshotHeight = height;
            r.snapshotLevels = levels;
        }
        if (capture) {
            [r finishEncoding];
            id<MTLBlitCommandEncoder> b = [r.command blitCommandEncoder];
            [b copyFromTexture:r.target sourceSlice:0 sourceLevel:0 sourceOrigin:MTLOriginMake(left,top,0)
                    sourceSize:MTLSizeMake(width,height,1) toTexture:image destinationSlice:0 destinationLevel:0
             destinationOrigin:MTLOriginMake(0,0,0)];
            if (levels) [b generateMipmapsForTexture:image];
            [b endEncoding];
            if (beginPass(r,YES,0)<0) return -1;
            bindStreams(r);
            if (r.useDepth) [r.encoder setDepthStencilState:r.noDepth];
        }
        id<MTLRenderPipelineState> pipeline = filterPipeline(r,key);
        if (!pipeline) return -1;
        vector_float4 fields[36] = {
            {r.target.width,r.target.height,scale.x,scale.y}, {x,y,bounds.w,bounds.h},
            {opacity,image.width,image.height,levels}, {left,top,width,height}
        };
        if (count) memcpy(fields+4,parameters,count*sizeof(vector_float4));
        [r.encoder setRenderPipelineState:pipeline];
        [r.encoder setFragmentBytes:fields length:sizeof(fields) atIndex:0];
        [r.encoder setFragmentTexture:image atIndex:0];
        [r.encoder setFragmentSamplerState:r.trilinear atIndex:0];
        for (int i=0; i<pieceCount; i++) {
            [r.encoder setScissorRect:pieces[i]];
            [r.encoder drawPrimitives:MTLPrimitiveTypeTriangle vertexStart:0 vertexCount:3];
        }
        r.draws += pieceCount;
        return 1;
    }
}
