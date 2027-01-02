#import "Metal.h"

// Keep CPU updates ordered with earlier draws, including updates to a region of an in-flight atlas.
int dm_texture(void *ptr, uintptr_t ident, int kind, int format, int width, int height,
               int x, int y, int w, int h, const void *pixels, int length, int flags) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        NSNumber *key = @(ident);
        if (kind == 2) { [r.images removeObjectForKey:key]; return 1; }
        static const MTLPixelFormat formats[] = {
            MTLPixelFormatRGBA8Unorm, MTLPixelFormatRGBA8Unorm, MTLPixelFormatR8Unorm,
            MTLPixelFormatBC1_RGBA, MTLPixelFormatBC5_RGUnorm, MTLPixelFormatBC7_RGBAUnorm,
            MTLPixelFormatBC1_RGBA_sRGB, MTLPixelFormatBC7_RGBAUnorm_sRGB, MTLPixelFormatR8Unorm,
            MTLPixelFormatASTC_4x4_LDR, MTLPixelFormatASTC_4x4_sRGB, MTLPixelFormatEAC_RGBA8,
            MTLPixelFormatEAC_RGBA8_sRGB, MTLPixelFormatETC2_RGB8, MTLPixelFormatETC2_RGB8_sRGB, MTLPixelFormatEAC_RG11Unorm
        };
        if (format < 0 || format >= sizeof(formats)/sizeof(*formats) || width<=0 || height<=0 || w<=0 || h<=0
            || x<0 || y<0 || x>width-w || y>height-h) return fail(r,@"Invalid Metal texture update.");
        MTLPixelFormat layout = formats[format];
        BOOL red = format==2 || format==8, block = format>2 && !red;
        NSUInteger row = block ? ((w+3)/4)*(format==3 || format==6 || format==13 || format==14 ? 8 : 16)
                               : (NSUInteger)w*(red ? 1 : 4);
        if (length && (row*(block ? (h+3)/4 : h) != length || !pixels))
            return fail(r,@"Unexpected Metal texture payload size.");
        DXImage *image = r.images[key];
        if (!image || kind==0) {
            MTLTextureDescriptor *d = [MTLTextureDescriptor texture2DDescriptorWithPixelFormat:layout width:width height:height mipmapped:NO];
            d.storageMode = MTLStorageModePrivate;
            d.usage = MTLTextureUsageShaderRead;
            image = [DXImage new];
            image.texture = [r.gpu newTextureWithDescriptor:d];
            if (!image.texture) return fail(r,@"Metal could not create a sampled texture.");
            image.flags = red ? 1 : block ? (16 | (format==3 || format==6 ? 32 : 0)) : flags;
            if (ident==r.fontId && r.nearest) image.flags |= 64;
            r.images[key] = image;
        } else if (image.texture.width!=width || image.texture.height!=height || image.texture.pixelFormat!=layout)
            return fail(r,@"Update does not match its Metal texture.");
        if (!length) return 1;
        if (r.encoder) [r finishEncoding];
        if (!r.blit) r.blit = [r.command blitCommandEncoder];
        NSUInteger offset;
        id<MTLBuffer> staging = [r upload:pixels length:length offset:&offset];
        if (!staging || !r.blit) return fail(r,@"Metal texture staging failed.");
        [r.blit copyFromBuffer:staging sourceOffset:offset sourceBytesPerRow:row sourceBytesPerImage:length
            sourceSize:MTLSizeMake(w,h,1) toTexture:image.texture destinationSlice:0 destinationLevel:0
            destinationOrigin:MTLOriginMake(x,y,0)];
        return 1;
    }
}

int dm_load_canvas(void *ptr) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        [r finishEncoding];
        if (!r.canvas) return fail(r,@"No retained Metal canvas.");
        r->repairs.count = 0;
        r.target = r.canvas;
        return 1;
    }
}

static BOOL validAreas(const DXRect *areas, int count, int width, int height) {
    if (count<0 || count>DXMaxRegions || (count && !areas)) return NO;
    for (int i=0; i<count; i++) {
        DXRect a = areas[i];
        if (!(a.x>=0 && a.y>=0 && a.w>0 && a.h>0 && a.x+a.w<=width && a.y+a.h<=height &&
              a.x==floorf(a.x) && a.y==floorf(a.y) && a.w==floorf(a.w) && a.h==floorf(a.h))) return NO;
    }
    return YES;
}

int dm_target_regions(void *ptr, uintptr_t target, DXRect bounds, int width, int height, uint32_t color,
                      int preserveSamples, const DXRect *areas, int count) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        [r finishEncoding];
        if (bounds.w<=0 || bounds.h<=0 || width<=0 || height<=0) return fail(r,@"Empty Metal render target.");
        if (!validAreas(areas,count,width,height)) return fail(r,@"Invalid Metal repair areas.");
        r->repairs.count = count;
        if (count) {
            if (target || r.canvas.width!=width || r.canvas.height!=height)
                return fail(r,@"Metal repair target does not match the canvas.");
            memcpy(r->repairs.areas,areas,sizeof(DXRect)*count);
            if (r.repair.width!=width || r.repair.height!=height)
                r.repair = makeTarget(r,width,height,1,MTLPixelFormatBGRA8Unorm);
            if (!r.repair) return fail(r,@"Could not allocate the Metal repair tile.");
            r.target = r.repair;
        } else if (target) {
            NSNumber *key = @(target);
            DXImage *image = r.images[key];
            if (!image || image.texture.width!=width || image.texture.height!=height || !(image.texture.usage & MTLTextureUsageRenderTarget)) {
                image = [DXImage new];
                image.texture = makeTarget(r,width,height,1,MTLPixelFormatBGRA8Unorm);
                if (!image.texture) return fail(r,@"Could not allocate an offscreen paint group.");
                image.flags = 4;
                r.images[key] = image;
            }
            r.target = image.texture;
        } else r.target = r.canvas ?: r.drawable.texture;
        r->surface = bounds;
        r->scale = (vector_float2){ width/bounds.w, height/bounds.h };
        r->turn = 0;
        r.preserveSamples = preserveSamples;
        r.useDepth = NO;
        r.depthScope = 0;
        return beginPass(r,NO,color);
    }
}

int dm_repair(void *ptr) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        [r finishEncoding];
        id<MTLBlitCommandEncoder> copy = [r.command blitCommandEncoder];
        if (!copy) return fail(r,@"Could not begin the Metal repair copy.");
        for (int i=0; i<r->repairs.count; i++) {
            DXRect area = r->repairs.areas[i];
            MTLOrigin origin = MTLOriginMake(area.x,area.y,0);
            [copy copyFromTexture:r.repair sourceSlice:0 sourceLevel:0 sourceOrigin:origin
                sourceSize:MTLSizeMake(area.w,area.h,1) toTexture:r.canvas destinationSlice:0
                destinationLevel:0 destinationOrigin:origin];
        }
        [copy endEncoding];
        r->repairs.count = 0;
        r.target = r.canvas;
        return 1;
    }
}

int dm_highlight(void *ptr, const DXRect *areas, int count) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        [r finishEncoding];
        if (!r.highlight) {
            MTLRenderPipelineDescriptor *d = [MTLRenderPipelineDescriptor new];
            d.vertexFunction = [r.library newFunctionWithName:@"cover"];
            d.fragmentFunction = [r.library newFunctionWithName:@"highlight"];
            d.colorAttachments[0].pixelFormat = MTLPixelFormatBGRA8Unorm;
            NSError *error;
            r.highlight = [r.gpu newRenderPipelineStateWithDescriptor:d error:&error];
            if (!r.highlight) return fail(r,error.localizedDescription);
        }
        if (!validAreas(areas,count,(int)r.target.width,(int)r.target.height)) return fail(r,@"Invalid Metal repaint outlines.");
        r->outlines.count = count;
        memcpy(r->outlines.areas,areas,sizeof(DXRect)*count);
        // Direct readback has no retained scene. It includes the overlay.
        return r.canvas ? 1 : renderOutlines(r,r.command,r.target,&r->outlines);
    }
}

// Also called by the asynchronous presenter. Use only local encoder state.
int renderOutlines(DXMetal *r, id<MTLCommandBuffer> buffer, id<MTLTexture> output, const DXRegions *outlines) {
    MTLRenderPassDescriptor *pass = [MTLRenderPassDescriptor renderPassDescriptor];
    pass.colorAttachments[0].texture = output;
    pass.colorAttachments[0].loadAction = MTLLoadActionLoad;
    pass.colorAttachments[0].storeAction = MTLStoreActionStore;
    id<MTLRenderCommandEncoder> encoder = [buffer renderCommandEncoderWithDescriptor:pass];
    if (!encoder) return fail(r,@"Could not draw Metal repaint outlines.");
    [encoder setRenderPipelineState:r.highlight];
    [encoder setFragmentBytes:outlines->areas length:sizeof(DXRect)*outlines->count atIndex:0];
    [encoder setFragmentBytes:&outlines->count length:sizeof(int) atIndex:1];
    for (int i=0; i<outlines->count; i++) {
        DXRect a = outlines->areas[i];
        [encoder setScissorRect:(MTLScissorRect){a.x,a.y,a.w,a.h}];
        [encoder drawPrimitives:MTLPrimitiveTypeTriangle vertexStart:0 vertexCount:3];
    }
    [encoder endEncoding];
    return 1;
}

void bindStreams(DXMetal *r) {
    for (int i=0; i<4; i++) {
        if (i!=1) [r.encoder setVertexBuffer:r->streams[i] offset:r->offsets[i] atIndex:i==0 ? 1 : i];
    }
    [r.encoder setFragmentBuffer:r->streams[2] offset:r->offsets[2] atIndex:2];
}

int dm_layer(void *ptr, DXRect viewport, const float *matrix, const void *vertices, int nv, const void *indices, int ni,
             const void *rects, int nr, const void *circles, int nc, int depth, int scope) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        if (depth && (!r.useDepth || r.depthScope!=scope || !scope)) {
            [r finishEncoding];
            r.useDepth = YES;
            r.depthScope = scope;
            if (beginPass(r,YES,0)<0) return -1;
        }
        if (r.useDepth) [r.encoder setDepthStencilState:depth ? r.testDepth : r.noDepth];
        const void *data[] = { vertices, indices, rects, circles };
        NSUInteger bytes[] = { (NSUInteger)nv*20, (NSUInteger)ni*4, (NSUInteger)nr*32, (NSUInteger)nc*20 };
        for (int i=0;i<4;i++) {
            r->sizes[i] = bytes[i];
            r->streams[i] = [r upload:data[i] length:bytes[i] offset:&r->offsets[i]];
            if (!r->streams[i]) return fail(r,@"Could not allocate Metal geometry.");
        }
        bindStreams(r);
        memcpy(&r->constants.transform,matrix,sizeof(matrix_float4x4));
        setLayerViewport(r,viewport);
        return 1;
    }
}

void setLayerViewport(DXMetal *r, DXRect viewport) {
    DXRect s = r->surface;
    float x = roundf((viewport.x-s.x)*r->scale.x), y = roundf((viewport.y-s.y)*r->scale.y);
    float w = roundf(viewport.w*r->scale.x), h = roundf(viewport.h*r->scale.y);
    float tw = r.target.width, th = r.target.height;
    r->constants.viewport = (vector_float4){viewport.x, viewport.y, viewport.w, viewport.h};
    r->constants.mapping = (vector_float4){w/tw,h/th,(x*2+w)/tw-1,1-(y*2+h)/th};
    // Preserve sample positions exactly. Re-projecting or translating the
    // viewport for a small attachment can change MSAA edge coverage.
    int left = MAX(0,x), top = MAX(0,y);
    r->region = (MTLScissorRect){left,top,MAX(0,MIN(x+w,tw)-left),MAX(0,MIN(y+h,th)-top)};
}

// Keep geometry uploads and the render pass shared by all disjoint repairs.
// Convert the logical clip to pixel coordinates exactly once for each command.
int clipScissors(DXMetal *r, DXRect clip, MTLScissorRect *pieces) {
    MTLScissorRect region = r->region;
    DXRect s = r->surface;
    if (!region.width || !region.height) return NO;
    double left = MAX((double)region.x, floor((clip.x-s.x)*r->scale.x));
    double top = MAX((double)region.y, floor((clip.y-s.y)*r->scale.y));
    double right = MIN((double)(region.x+region.width), ceil((clip.x+clip.w-s.x)*r->scale.x));
    double bottom = MIN((double)(region.y+region.height), ceil((clip.y+clip.h-s.y)*r->scale.y));
    if (!(left<right && top<bottom)) return NO;
    if (!r->repairs.count) {
        pieces[0] = (MTLScissorRect){left,top,right-left,bottom-top};
        return 1;
    }
    int count = 0;
    for (int i=0; i<r->repairs.count; i++) {
        DXRect area = r->repairs.areas[i];
        double x = MAX(left,area.x), y = MAX(top,area.y);
        double w = MIN(right,area.x+area.w)-x, h = MIN(bottom,area.y+area.h)-y;
        if (w>0 && h>0) pieces[count++] = (MTLScissorRect){x,y,w,h};
    }
    return count;
}

// Mesh and particle passes always use a full render target.
BOOL scissor(DXMetal *r, DXRect clip) {
    MTLScissorRect pieces[DXMaxRegions];
    if (!clipScissors(r,clip,pieces)) return NO;
    [r.encoder setScissorRect:pieces[0]];
    return YES;
}

int dm_draw(void *ptr, const DXCommand *draws, int count) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        id<MTLRenderCommandEncoder> encoder = r.encoder;
        id<MTLRenderPipelineState> last = nil;
        DXImage *lastImage = nil, *lastOther = nil;
        for (int i=0; i<count; ++i) {
            const DXCommand *d = &draws[i];
            MTLScissorRect pieces[DXMaxRegions];
            int pieceCount = clipScissors(r,d->clip,pieces);
            if (!pieceCount) continue;
            if (d->kind>2 || !d->count) return fail(r,@"Invalid Duxel draw command.");
            id<MTLRenderPipelineState> pipeline = d->kind==0 ? r.triangles : r.quads;
            if (last!=pipeline) { [encoder setRenderPipelineState:pipeline]; last = pipeline; }
            DXImage *image = !d->texture || d->texture==r.whiteId ? r.white : r.images[@(d->texture)];
            if (!image) return fail(r,[NSString stringWithFormat:@"Missing texture %lu.",d->texture]);
            uint32_t flags = d->flags | image.flags;
            if (image.flags & 4) flags &= ~8u;
            DXImage *other = d->secondary && (!(d->flags & 8) || (flags & 8)) ? r.images[@(d->secondary)] : r.white;
            if (!other) return fail(r,@"Missing secondary texture.");
            if (image!=lastImage) { [encoder setFragmentTexture:image.texture atIndex:0]; lastImage = image; }
            if (other!=lastOther) { [encoder setFragmentTexture:other.texture atIndex:1]; lastOther = other; }
            uint32_t mode = d->kind==2 ? 14 : d->variant;
            uint32_t stride = mode==6 || mode==7 || mode==11 || mode==12 ? 4 : d->instances ? 2*d->count/d->instances : 0;
            r->constants.shift = (vector_float4){d->dx,d->dy,d->opacity,flags};
            r->constants.range = (vector_uint4){mode,d->offset,stride,d->mask};
            [encoder setVertexBytes:&r->constants length:sizeof(DXConstants) atIndex:0];
            [encoder setFragmentBytes:&r->constants length:sizeof(DXConstants) atIndex:0];
            if (d->kind==0) {
                if (((NSUInteger)d->offset+d->count)*4>r->sizes[1]) return fail(r,@"Triangle index range exceeds buffer.");
            } else if (((NSUInteger)d->offset+d->count)*(d->kind==2 ? 20 : 32) > r->sizes[d->kind+1]) {
                return fail(r,@"Primitive range exceeds buffer.");
            }
            for (int piece=0; piece<pieceCount; piece++) {
                [encoder setScissorRect:pieces[piece]];
                if (d->kind==0) {
                    [encoder drawIndexedPrimitives:MTLPrimitiveTypeTriangle indexCount:d->count indexType:MTLIndexTypeUInt32
                        indexBuffer:r->streams[1] indexBufferOffset:r->offsets[1]+d->offset*4
                        instanceCount:1 baseVertex:d->variant baseInstance:0];
                } else {
                    [encoder drawPrimitives:MTLPrimitiveTypeTriangleStrip vertexStart:r->turn*4 vertexCount:4 instanceCount:d->instances];
                }
            }
            if (d->kind!=0) r->turn = (r->turn+d->instances)&1;
            r.draws += pieceCount;
        }
        return 1;
    }
}
