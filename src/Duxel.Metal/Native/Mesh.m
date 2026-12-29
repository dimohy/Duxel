#import "Metal.h"

// One scene upload consists of the shared 496 byte view, batch records,
// instance matrices, skin joint palettes and optional TSNC coefficients.
typedef struct {
    uintptr_t textures[4];
    int32_t model,program,cameraCount,shadowStart,instanceCount;
    int32_t instances,joints,weights,mode;
    float opacity;
    int32_t reserved[2];
} DXBatch;

typedef struct {
    float unused[4],opacity;
    uint32_t padding;
    uint64_t vertices,instances;
    uint32_t texture,unused2;
    uint32_t maps[4];
    uint64_t model,offsets,view,joints;
} DXMeshPush;
_Static_assert(sizeof(DXBatch)==80 && offsetof(DXMeshPush,view)==80 && sizeof(DXMeshPush)==96,"Mesh ABI mismatch");

@interface DXModel : NSObject
@property(nonatomic,strong) id<MTLBuffer> vertices,indices;
@end
@implementation DXModel
@end

@interface DXSceneSurface : NSObject
@property(nonatomic,strong) id<MTLTexture> color,depth,msaa;
@end
@implementation DXSceneSurface
@end

@interface DXMeshes : NSObject
@property(nonatomic,strong) NSMutableDictionary<NSNumber *,id<MTLFunction>> *functions;
@property(nonatomic,strong) NSMutableDictionary<NSNumber *,id<MTLRenderPipelineState>> *pipelines;
@property(nonatomic,strong) NSMutableDictionary<NSNumber *,DXModel *> *models;
@property(nonatomic,strong) NSMutableDictionary<NSNumber *,NSArray<id<MTLTexture>> *> *grids;
@property(nonatomic,strong) id<MTLSamplerState> linear,repeating;
@property(nonatomic,strong) DXSceneSurface *shadow,*camera;
@end
@implementation DXMeshes
@end

int dm_meshProgram(void *ptr,int key,const char *source) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        if (!r.meshes) {
            DXMeshes *m = [DXMeshes new];
            m.models = [NSMutableDictionary dictionary];
            m.grids = [NSMutableDictionary dictionary];
            m.functions = [NSMutableDictionary dictionary];
            m.pipelines = [NSMutableDictionary dictionary];
            MTLSamplerDescriptor *s = [MTLSamplerDescriptor new];
            s.minFilter = s.magFilter = MTLSamplerMinMagFilterLinear;
            m.linear = [r.gpu newSamplerStateWithDescriptor:s];
            s.rAddressMode = s.sAddressMode = s.tAddressMode = MTLSamplerAddressModeRepeat;
            m.repeating = [r.gpu newSamplerStateWithDescriptor:s];
            m.shadow = [DXSceneSurface new];
            m.camera = [DXSceneSurface new];
            r.meshes = m;
        }
        MTLCompileOptions *options = [MTLCompileOptions new];
        options.languageVersion = MTLLanguageVersion3_0;
        NSError *error;
        id<MTLLibrary> library = [r.gpu newLibraryWithSource:[NSString stringWithUTF8String:source] options:options error:&error];
        if (!library) return fail(r,error.localizedDescription);
        id<MTLFunction> function = [library newFunctionWithName:@"main0" constantValues:[MTLFunctionConstantValues new] error:&error];
        if (!function) return fail(r,error.localizedDescription);
        r.meshes.functions[@(key)] = function;
        return 1;
    }
}

int dm_model(void *ptr,int key,const void *vertices,int count,const void *indices,int elements) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        DXModel *model = [DXModel new];
        model.vertices = [r.gpu newBufferWithBytes:vertices length:(NSUInteger)count*56 options:MTLResourceStorageModeShared];
        model.indices = [r.gpu newBufferWithBytes:indices length:(NSUInteger)elements*4 options:MTLResourceStorageModeShared];
        if (!model.vertices || !model.indices) return fail(r,@"Could not allocate Metal mesh geometry.");
        r.meshes.models[@(key)] = model;
        return 1;
    }
}

void dm_meshRelease(void *ptr,int key) {
    @autoreleasepool {
        DXMeshes *m = metal(ptr).meshes;
        [m.models removeObjectForKey:@(key)];
        [m.grids removeObjectForKey:@(key)];
    }
}

int dm_grid(void *ptr,int key,int w,int h,int d,int fw,int fh,int fd) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        MTLPixelFormat formats[] = { MTLPixelFormatRGBA16Float, MTLPixelFormatRGBA8Snorm, MTLPixelFormatR16Float };
        NSMutableArray *textures = [NSMutableArray array];
        for (int i=0;i<6;i++) {
            if (i>=3 && !fw) { [textures addObject:textures[i-3]]; continue; }
            MTLTextureDescriptor *t = [MTLTextureDescriptor new];
            t.pixelFormat = formats[i%3];
            t.textureType = MTLTextureType3D;
            t.width = i<3 ? w : fw;
            t.height = i<3 ? h : fh;
            t.depth = i<3 ? d : fd;
            t.storageMode = MTLStorageModePrivate;
            t.usage = MTLTextureUsageShaderRead;
            id<MTLTexture> volume = [r.gpu newTextureWithDescriptor:t];
            if (!volume) return fail(r,@"Could not allocate Metal light grid.");
            [textures addObject:volume];
        }
        r.meshes.grids[@(key)] = textures;
        return 1;
    }
}

int dm_lightCells(void *ptr,int key,int level,int x,int y,int z,int w,int h,int d,const uint8_t *cells) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        if (r.encoder) [r finishEncoding];
        if (!r.blit) r.blit = [r.command blitCommandEncoder];
        NSArray *textures = r.meshes.grids[@(key)];
        if (!textures || level<0 || level>1) return fail(r,@"Invalid Metal light level.");
        for (int i=0;i<3;i++) {
            NSUInteger offset, row=w*(8>>i), bytes=row*h*d;
            id<MTLBuffer> b = [r upload:cells length:bytes offset:&offset];
            if (!b) return fail(r,@"Light grid staging failed.");
            [r.blit copyFromBuffer:b sourceOffset:offset sourceBytesPerRow:row sourceBytesPerImage:row*h
                sourceSize:MTLSizeMake(w,h,d) toTexture:textures[level*3+i] destinationSlice:0
                destinationLevel:0 destinationOrigin:MTLOriginMake(x,y,z)];
            cells += bytes;
        }
        return 1;
    }
}

static id<MTLRenderPipelineState> meshPipeline(DXMetal *r,int program) {
    DXMeshes *m = r.meshes;
    BOOL shadow = program==12, post = program==10;
    int samples = shadow ? 1 : (int)r.samples;
    BOOL depth = !post || r.useDepth;
    NSNumber *key = @(program*32 + samples*2 + depth);
    id<MTLRenderPipelineState> p = m.pipelines[key];
    if (p) return p;
    MTLRenderPipelineDescriptor *d = [MTLRenderPipelineDescriptor new];
    d.vertexFunction = m.functions[@(shadow ? 11 : post ? 9 : 0)];
    d.fragmentFunction = m.functions[@(program)];
    d.rasterSampleCount = samples;
    if (depth) d.depthAttachmentPixelFormat = MTLPixelFormatDepth32Float;
    MTLRenderPipelineColorAttachmentDescriptor *a = d.colorAttachments[0];
    a.pixelFormat = shadow ? MTLPixelFormatR32Float : MTLPixelFormatBGRA8Unorm;
    if (!shadow) {
        a.blendingEnabled = YES;
        a.sourceRGBBlendFactor = a.sourceAlphaBlendFactor = MTLBlendFactorOne;
        a.destinationRGBBlendFactor = a.destinationAlphaBlendFactor = MTLBlendFactorOneMinusSourceAlpha;
    }
    NSError *error;
    p = [r.gpu newRenderPipelineStateWithDescriptor:d error:&error];
    if (!p) { [r fail:error.localizedDescription]; return nil; }
    m.pipelines[key] = p;
    return p;
}

static int scenePass(DXMetal *r, DXSceneSurface *s, int width,int height,BOOL shadow) {
    NSUInteger samples = shadow ? 1 : r.samples;
    if (s.color.width!=width || s.color.height!=height || s.depth.sampleCount!=samples) {
        MTLPixelFormat format = shadow ? MTLPixelFormatR32Float : MTLPixelFormatBGRA8Unorm;
        s.color = makeTarget(r,width,height,1,format);
        s.depth = makeAttachment(r,width,height,samples,MTLPixelFormatDepth32Float,r.transientStorage);
        s.msaa = samples==1 ? nil : makeAttachment(r,width,height,samples,format,r.transientStorage);
        if (!s.color || !s.depth || (samples>1 && !s.msaa)) return fail(r,@"Metal mesh surface allocation failed.");
    }
    MTLRenderPassDescriptor *pass = [MTLRenderPassDescriptor renderPassDescriptor];
    MTLRenderPassColorAttachmentDescriptor *a = pass.colorAttachments[0];
    a.texture = s.msaa ?: s.color;
    a.loadAction = MTLLoadActionClear;
    a.clearColor = MTLClearColorMake(shadow ? 1 : 0,0,0,0);
    a.storeAction = s.msaa ? MTLStoreActionMultisampleResolve : MTLStoreActionStore;
    if (s.msaa) a.resolveTexture = s.color;
    pass.depthAttachment.texture = s.depth;
    pass.depthAttachment.loadAction = MTLLoadActionClear;
    pass.depthAttachment.storeAction = MTLStoreActionDontCare;
    pass.depthAttachment.clearDepth = 1;
    r.encoder = [r.command renderCommandEncoderWithDescriptor:pass];
    if (!r.encoder) return fail(r,@"Metal could not begin a mesh scene.");
    [r.encoder setDepthStencilState:r.testDepth];
    return 1;
}

static int drawCamera(DXMetal *r, const DXBatch *batches, int count, uint64_t base, int light,
                      BOOL shadow, id<MTLTexture> shadowMap) {
    DXMeshes *m = r.meshes;
    id<MTLRenderCommandEncoder> e = r.encoder;
    for (int t=0;t<5;t++) [e setFragmentSamplerState:m.linear atIndex:t];
    if (light && !shadow) {
        NSArray *volumes = m.grids[@(light)];
        for (int t=0;t<6;t++) {
            [e setFragmentSamplerState:m.repeating atIndex:t+5];
            [e setFragmentTexture:volumes[t] atIndex:t+5];
        }
    }
    [e setFragmentTexture:shadowMap ?: r.white.texture atIndex:4];
    int current = 0;
    for (int i=0;i<count;i++) {
        const DXBatch *b = batches+i;
        NSUInteger instances = shadow ? b->instanceCount-b->shadowStart : b->cameraCount;
        if (!instances) continue;
        int program = shadow ? 12 : b->program;
        if (program!=current) {
            id<MTLRenderPipelineState> pipeline = meshPipeline(r,program);
            if (!pipeline) return -1;
            [e setRenderPipelineState:pipeline];
            current = program;
        }
        DXModel *model = m.models[@(b->model)];
        if (!model) return fail(r,@"Missing mesh geometry.");
        DXMeshPush p = {.view=base, .opacity=b->opacity, .vertices=model.vertices.gpuAddress,
            .instances=base+b->instances+(shadow ? (uint64_t)b->shadowStart*96 : 0), .joints=base+b->joints,
            .model=b->weights ? base+b->weights : 0, .maps={1,2,3,b->mode}};
        for (int t=0;t<4;t++) {
            uintptr_t key = b->textures[t];
            DXImage *image = !key || key==r.whiteId ? r.white : r.images[@(key)];
            if (!image) return fail(r,[NSString stringWithFormat:@"Missing mesh texture %lu.",key]);
            if (!t && (image.flags & 4)) p.texture |= 0x40000000u;
            [e setFragmentTexture:image.texture atIndex:t];
        }
        [e useResource:model.vertices usage:MTLResourceUsageRead stages:MTLRenderStageVertex];
        [e setVertexBytes:&p length:sizeof(p) atIndex:0];
        [e setFragmentBytes:&p length:sizeof(p) atIndex:0];
        [e drawIndexedPrimitives:MTLPrimitiveTypeTriangle indexCount:model.indices.length/4 indexType:MTLIndexTypeUInt32
              indexBuffer:model.indices indexBufferOffset:0 instanceCount:instances];
        r.draws++;
    }
    [r finishEncoding];
    return 1;
}

int dm_mesh(void *ptr, DXRect clip, const uint8_t *data, int length, int count, int shadow, int light,
            float scale, int *pixels) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        DXMeshes *m = r.meshes;
        if (!count || length<496+count*sizeof(DXBatch)) return fail(r,@"Invalid mesh scene data.");
        *pixels = 0;
        [r finishEncoding];
        // The command clip can be unbounded. Only the layer viewport defines
        // the camera projection. Apply the clip when compositing the result.
        vector_float4 v = r->constants.viewport;
        float x = roundf((v.x-r->surface.x)*r->scale.x), y = roundf((v.y-r->surface.y)*r->scale.y);
        float w = roundf(v.z*r->scale.x), h = roundf(v.w*r->scale.y);
        if (w>16384 || h>16384 || w<1 || h<1) return fail(r,@"Invalid Metal mesh viewport.");
        int width = MAX(1,roundf(w*scale)), height = MAX(1,roundf(h*scale));
        NSUInteger offset;
        id<MTLBuffer> scene = [r upload:data length:length offset:&offset];
        if (!scene) return fail(r,@"Could not upload a mesh scene.");
        uint64_t base = scene.gpuAddress+offset;
        const DXBatch *batches = (const DXBatch *)(data+496);
        if (shadow) {
            if (scenePass(r,m.shadow,shadow,shadow,YES)<0) return -1;
            [r.encoder useResource:scene usage:MTLResourceUsageRead stages:MTLRenderStageVertex|MTLRenderStageFragment];
            if (drawCamera(r,batches,count,base,light,YES,nil)<0) return -1;
        }
        if (scenePass(r,m.camera,width,height,NO)<0) return -1;
        [r.encoder useResource:scene usage:MTLResourceUsageRead stages:MTLRenderStageVertex|MTLRenderStageFragment];
        if (drawCamera(r,batches,count,base,light,NO,shadow ? m.shadow.color : nil)<0) return -1;
        *pixels = width*height;
        if (beginPass(r,YES,0)<0) return -1;
        bindStreams(r);
        if (r.useDepth) [r.encoder setDepthStencilState:r.noDepth];
        if (!scissor(r,clip)) return 1;
        id<MTLRenderPipelineState> post = meshPipeline(r,10);
        if (!post) return -1;
        DXMeshPush pc = {.view=base};
        [r.encoder setRenderPipelineState:post];
        [r.encoder setViewport:(MTLViewport){x,y,w,h,0,1}];
        [r.encoder useResource:scene usage:MTLResourceUsageRead stages:MTLRenderStageVertex];
        [r.encoder setVertexBytes:&pc length:sizeof(pc) atIndex:0];
        for (int t=0;t<5;t++) {
            [r.encoder setFragmentTexture:m.camera.color atIndex:t];
            [r.encoder setFragmentSamplerState:m.linear atIndex:t];
        }
        [r.encoder drawPrimitives:MTLPrimitiveTypeTriangle vertexStart:0 vertexCount:3];
        [r.encoder setViewport:(MTLViewport){0,0,r.target.width,r.target.height,0,1}];
        r.draws++;
        return 1;
    }
}
