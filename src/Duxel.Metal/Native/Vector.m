#import "Metal.h"

// A GPU address references a buffer retained by useResource:usage: on the encoder.
typedef struct {
    uint64_t scene, pixels;
    uint32_t width, height, commands;
    float sourceWidth, sourceHeight;
    uint64_t dependencies;
    uint32_t tileOffset, columns, rows, flags;
    vector_float4 camera;
    uint64_t strokes;
    uint32_t background;
} DXVector;
_Static_assert(sizeof(DXVector)==96 && offsetof(DXVector,camera)==64, "Invalid vector scene layout");

int dm_vectorProgram(void *ptr, const char *source, int stack) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        if (!r.vectorPipelines) r.vectorPipelines = [NSMutableDictionary dictionary];
        MTLCompileOptions *options = [MTLCompileOptions new];
        options.languageVersion = MTLLanguageVersion3_0;
        if (stack>0) options.preprocessorMacros = @{ @"SPIRV_CROSS_CONSTANT_ID_0":@(stack) };
        NSError *error;
        id<MTLLibrary> lib = [r.gpu newLibraryWithSource:[NSString stringWithUTF8String:source] options:options error:&error];
        if (!lib) return fail(r,error.localizedDescription);
        id<MTLFunction> kernel = [lib newFunctionWithName:@"main0" constantValues:[MTLFunctionConstantValues new] error:&error];
        if (!kernel) return fail(r,error.localizedDescription);
        id<MTLComputePipelineState> pipeline = [r.gpu newComputePipelineStateWithFunction:kernel error:&error];
        if (!pipeline) return fail(r,error.localizedDescription);
        r.vectorPipelines[@(stack)] = pipeline;
        return 1;
    }
}

typedef struct {
    float camera[4], blur[4], scale[2], origin[2];
    int width,height,commands,tileOffset,columns,rows,flags,stack;
    float sourceWidth,sourceHeight;
    uint32_t background;
    int linear,strokeBytes,output;
} DXVectorPass;

typedef struct {
    uint64_t pixels;
    int width, height;
    DXRect bounds;
} DXDependency;

typedef struct {
    uint64_t edges;
    uint32_t capacity, count, offset, reserved[3];
} DXStroke;
typedef struct {
    uint64_t scene,targets;
    float scale[2],origin[2];
    uint32_t count,first;
} DXStrokePush;

typedef struct {
    uint64_t source,destination;
    uint32_t width,height,mode,linear;
    float x,y;
    uint32_t radius;
    int left,top,right,bottom;
} DXBlurPush;

_Static_assert(sizeof(DXVectorPass)==104 && sizeof(DXDependency)==32 && sizeof(DXStroke)==32,
               "Unexpected Duxel vector arguments");

static int blur(DXMetal *r, const DXVectorPass *v, id<MTLBuffer> pixels) {
    NSUInteger size = pixels.length*4;
    id<MTLBuffer> a = [r.gpu newBufferWithLength:size options:MTLResourceStorageModePrivate];
    id<MTLBuffer> b = [r.gpu newBufferWithLength:size options:MTLResourceStorageModePrivate];
    if (!a || !b) return fail(r,@"Could not allocate vector blur surfaces.");
    id<MTLBuffer> surfaces[] = {pixels,a,b,a,pixels};
    for (int i=0;i<4;i++) {
        DXBlurPush p = { .source=surfaces[i].gpuAddress, .destination=surfaces[i+1].gpuAddress,
            .width=v->width, .height=v->height, .mode=i==0 ? 0 : i==3 ? 2 : 1, .linear=v->linear,
            .right=v->width, .bottom=v->height };
        if (p.mode==1) {
            p.x = v->blur[2*(i-1)];
            p.y = v->blur[2*(i-1)+1];
            p.radius = (uint32_t)ceilf(3*sqrtf(p.x*p.x+p.y*p.y));
        }
        id<MTLComputeCommandEncoder> e = [r.command computeCommandEncoder];
        [e setComputePipelineState:r.vectorPipelines[@(-2)]];
        [e setBytes:&p length:sizeof(p) atIndex:0];
        [e useResource:surfaces[i] usage:MTLResourceUsageRead];
        [e useResource:surfaces[i+1] usage:MTLResourceUsageWrite];
        [e dispatchThreadgroups:MTLSizeMake((p.width+7)/8,(p.height+7)/8,1) threadsPerThreadgroup:MTLSizeMake(8,8,1)];
        [e endEncoding];
    }
    return 1;
}

static int prepareStrokes(DXMetal *r, const DXVectorPass *v, id<MTLBuffer> scene, DXVector *pc,
                          int count, id<MTLBuffer> table, NSUInteger offset, id<MTLBuffer> edges) {
    if (!table) return fail(r,@"Could not allocate vector stroke descriptors.");
    pc->strokes = table.gpuAddress+offset;
    if (v->strokeBytes==0) return 1;
    if (!edges) return fail(r,@"Could not allocate vector edges.");
    DXStroke *strokes = (DXStroke *)((uint8_t *)table.contents+offset);
    uint32_t maximum = 0;
    for (int i=0;i<count;i++) {
        if (strokes[i].count) strokes[i].edges += edges.gpuAddress;
        maximum = MAX(maximum,strokes[i].count);
    }
    DXStrokePush args = { .scene=pc->scene, .targets=pc->strokes, .count=count };
    memcpy(args.scale,v->scale,8);
    memcpy(args.origin,v->origin,8);
    id<MTLComputeCommandEncoder> e = [r.command computeCommandEncoder];
    [e setComputePipelineState:r.vectorPipelines[@(-1)]];
    [e setBytes:&args length:sizeof(args) atIndex:0];
    [e useResource:scene usage:MTLResourceUsageRead];
    [e useResource:table usage:MTLResourceUsageRead];
    [e useResource:edges usage:MTLResourceUsageWrite];
    [e dispatchThreadgroups:MTLSizeMake((maximum+63)/64,count,1) threadsPerThreadgroup:MTLSizeMake(64,1,1)];
    [e endEncoding];
    return 1;
}

int dm_vector(void *ptr, uintptr_t ident, const DXVectorPass *v, const void *data, int length,
              const DXDependency *inputs, int dependencies, const DXStroke *strokes, int strokeCount) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        int width=v->width, height=v->height;
        [r finishEncoding];
        if (width<=0 || height<=0 || length<0 || (NSUInteger)width*height>INT_MAX/4)
            return fail(r,@"Invalid vector texture size.");
        NSUInteger offset;
        id<MTLBuffer> scene = [r upload:data length:(NSUInteger)length*16 offset:&offset];
        NSUInteger bytes = (NSUInteger)width*height*4;
        id<MTLBuffer> pixels = [r.gpu newBufferWithLength:bytes options:MTLResourceStorageModePrivate];
        if (!scene || !pixels) return fail(r,@"Could not allocate Metal vector buffers.");
        DXVector pc = {
            .scene=scene.gpuAddress+offset, .pixels=pixels.gpuAddress, .width=width, .height=height, .commands=v->commands,
            .sourceWidth=v->sourceWidth, .sourceHeight=v->sourceHeight, .tileOffset=v->tileOffset, .columns=v->columns,
            .rows=v->rows, .flags=v->flags, .background=v->background
        };
        memcpy(&pc.camera,v->camera,16);
        id<MTLBuffer> edges = nil, table = nil, descriptors = nil;
        if (strokeCount) {
            table = [r upload:strokes length:strokeCount*sizeof(DXStroke) offset:&offset];
            if (v->strokeBytes) edges = [r.gpu newBufferWithLength:v->strokeBytes options:MTLResourceStorageModePrivate];
            if (prepareStrokes(r,v,scene,&pc,strokeCount,table,offset,edges)<0) return -1;
        }
        if (dependencies) {
            descriptors = [r upload:inputs length:dependencies*sizeof(DXDependency) offset:&offset];
            if (!descriptors) return fail(r,@"Could not allocate vector dependencies.");
            DXDependency *dst = (DXDependency *)((uint8_t *)descriptors.contents+offset);
            for (int i=0;i<dependencies;i++) {
                if (!inputs[i].pixels) continue;
                id<MTLBuffer> child = r.vectorOutputs[@(inputs[i].pixels)];
                if (!child) return fail(r,@"Missing child vector surface.");
                dst[i].pixels = child.gpuAddress;
            }
            pc.dependencies = descriptors.gpuAddress+offset;
        }
        id<MTLComputeCommandEncoder> compute = [r.command computeCommandEncoder];
        [compute setComputePipelineState:r.vectorPipelines[@(v->stack)]];
        [compute setBytes:&pc length:sizeof(pc) atIndex:0];
        [compute useResource:scene usage:MTLResourceUsageRead];
        [compute useResource:pixels usage:MTLResourceUsageWrite];
        if (edges) [compute useResource:edges usage:MTLResourceUsageRead];
        if (table) [compute useResource:table usage:MTLResourceUsageRead];
        if (descriptors) [compute useResource:descriptors usage:MTLResourceUsageRead];
        for (int i=0;i<dependencies;i++) {
            if (!inputs[i].pixels) continue;
            NSNumber *key = @(inputs[i].pixels);
            [compute useResource:r.vectorOutputs[key] usage:MTLResourceUsageRead];
            [r.vectorOutputs removeObjectForKey:key];
        }
        [compute dispatchThreadgroups:MTLSizeMake((width+7)/8,(height+7)/8,1) threadsPerThreadgroup:MTLSizeMake(8,8,1)];
        [compute endEncoding];
        if ((v->flags&1) && blur(r,v,pixels)<0) return -1;
        if (v->output) {
            if (!r.vectorOutputs) r.vectorOutputs = [NSMutableDictionary dictionary];
            r.vectorOutputs[@(v->output)] = pixels;
            return 1;
        }
        MTLTextureDescriptor *texture = [MTLTextureDescriptor texture2DDescriptorWithPixelFormat:MTLPixelFormatRGBA8Unorm
            width:width height:height mipmapped:NO];
        texture.storageMode = MTLStorageModePrivate;
        texture.usage = MTLTextureUsageShaderRead;
        DXImage *image = [DXImage new];
        image.texture = [r.gpu newTextureWithDescriptor:texture];
        if (!image.texture) return fail(r,@"Could not allocate a Metal vector texture.");
        image.flags = 16;
        r.images[@(ident)] = image;
        r.blit = [r.command blitCommandEncoder];
        [r.blit copyFromBuffer:pixels sourceOffset:0 sourceBytesPerRow:width*4 sourceBytesPerImage:bytes
            sourceSize:MTLSizeMake(width,height,1) toTexture:image.texture destinationSlice:0 destinationLevel:0
            destinationOrigin:MTLOriginMake(0,0,0)];
        return 1;
    }
}
