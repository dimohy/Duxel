#import "Metal.h"

typedef struct {
    DXRect bounds;
    int count,maximumSides;
    float delta,radius,speed,angular;
    int sides,iterations;
    float cellSize;
} DXParticleFrame;

typedef struct {
    uint64_t source,destination,heads,next,vertices;
    DXRect bounds;
    uint32_t count,maximumSides;
    float delta,radius,speed,angular;
    int32_t sides;
    uint32_t cols,rows,mode;
    float cell;
} DXParticlePush;
_Static_assert(offsetof(DXParticlePush,cell)==96, "Particle data layout mismatch");

@interface DXParticles : NSObject
@property(nonatomic,strong) id<MTLBuffer> current, other, heads, next, vertices, indices;
@property(nonatomic) DXParticleFrame last;
@property(nonatomic) BOOL emitted;
@end
@implementation DXParticles
@end

void dm_particleRelease(void *ptr,int key) {
    @autoreleasepool { [metal(ptr).particles removeObjectForKey:@(key)]; }
}

static id<MTLBuffer> storage(DXMetal *r, NSUInteger bytes) {
    return [r.gpu newBufferWithLength:bytes options:MTLResourceStorageModePrivate];
}

// Appends and truncations keep the already simulated prefix on the device.
static int initialize(DXMetal *r, DXParticles *s, const DXParticleFrame *p, const uint8_t *seeds, int preserved) {
    NSUInteger elements = (NSUInteger)p->count*p->maximumSides;
    NSUInteger triangles = (NSUInteger)p->count*(p->maximumSides-2);
    NSUInteger stateSize = (NSUInteger)p->count*48;
    id<MTLBuffer> previous = s.current;
    if (!previous || previous.length<stateSize || s.last.maximumSides!=p->maximumSides) {
        s.current = storage(r,stateSize);
        s.other = storage(r,stateSize);
        s.next = storage(r,p->count*4);
        s.vertices = storage(r,elements*20);
        s.indices = [r.gpu newBufferWithLength:triangles*12 options:MTLResourceStorageModeShared];
        if (!s.current || !s.other || !s.next || !s.vertices || !s.indices)
            return fail(r,@"Could not allocate Metal particle storage.");
        uint32_t *indices = s.indices.contents;
        for (uint32_t i=0; i<p->count; i++) {
            uint32_t first = i*p->maximumSides;
            for (uint32_t j=1; j+1<p->maximumSides; j++) {
                *indices++ = first;
                *indices++ = first+j;
                *indices++ = first+j+1;
            }
        }
    }
    if (preserved && previous!=s.current) {
        id<MTLBlitCommandEncoder> copy = [r.command blitCommandEncoder];
        [copy copyFromBuffer:previous sourceOffset:0 toBuffer:s.current destinationOffset:0 size:(NSUInteger)preserved*48];
        [copy endEncoding];
    }
    if (preserved<p->count) {
        NSUInteger offset, prefix=(NSUInteger)preserved*48;
        id<MTLBuffer> host = [r upload:seeds+prefix length:stateSize-prefix offset:&offset];
        if (!host) return fail(r,@"Could not upload particle seeds.");
        id<MTLBlitCommandEncoder> copy = [r.command blitCommandEncoder];
        [copy copyFromBuffer:host sourceOffset:offset toBuffer:s.current destinationOffset:prefix size:stateSize-prefix];
        [copy endEncoding];
    }
    s.emitted = NO;
    return 1;
}

static void step(DXMetal *r, DXParticles *s, DXParticlePush *p, unsigned mode) {
    id<MTLComputeCommandEncoder> e = [r.command computeCommandEncoder];
    p->mode = mode;
    p->source = s.current.gpuAddress;
    p->destination = s.other.gpuAddress;
    NSUInteger count = mode==1 ? p->cols*p->rows : p->count;
    [e setComputePipelineState:r.vectorPipelines[@(-3)]];
    [e setBytes:p length:sizeof(*p) atIndex:0];
    [e useResource:s.current usage:MTLResourceUsageRead];
    if (mode==0 || mode==3) [e useResource:s.other usage:MTLResourceUsageWrite];
    if (mode>=1 && mode<=3) {
        [e useResource:s.heads usage:MTLResourceUsageRead|MTLResourceUsageWrite];
        [e useResource:s.next usage:MTLResourceUsageRead|MTLResourceUsageWrite];
    }
    if (mode==4) [e useResource:s.vertices usage:MTLResourceUsageWrite];
    [e dispatchThreadgroups:MTLSizeMake((count+127)/128,1,1) threadsPerThreadgroup:MTLSizeMake(128,1,1)];
    [e endEncoding];
    if (mode==0 || mode==3) {
        id<MTLBuffer> previous = s.current;
        s.current = s.other;
        s.other = previous;
    }
}

int dm_simulate(void *ptr,int key,const DXParticleFrame *frame,const void *seeds,int preserved) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        [r finishEncoding];
        if (!r.particles) r.particles = [NSMutableDictionary dictionary];
        DXParticles *s = r.particles[@(key)];
        if (!s) r.particles[@(key)] = s = [DXParticles new];
        if (seeds && initialize(r,s,frame,seeds,preserved)<0) return -1;
        if (!s.current) return fail(r,@"Missing initial particle state.");
        DXParticlePush p = {.bounds=frame->bounds,.count=frame->count,.maximumSides=frame->maximumSides,
            .delta=frame->delta,.radius=frame->radius,.speed=frame->speed,.angular=frame->angular,
            .sides=frame->sides,.cell=frame->cellSize,.vertices=s.vertices.gpuAddress,.next=s.next.gpuAddress};
        if (frame->iterations) {
            p.cols = MAX(1,ceilf(p.bounds.w/p.cell));
            p.rows = MAX(1,ceilf(p.bounds.h/p.cell));
            NSUInteger bytes = (NSUInteger)p.cols*p.rows*4;
            if (s.heads.length<bytes) s.heads = storage(r,bytes);
            if (!s.heads) return fail(r,@"Could not allocate particle collision grid.");
            p.heads = s.heads.gpuAddress;
        }
        int dispatches = 0;
        if (frame->delta>0) {
            step(r,s,&p,0);
            dispatches++;
            for (int i=0;i<frame->iterations;i++) {
                step(r,s,&p,1);
                step(r,s,&p,2);
                step(r,s,&p,3);
                dispatches += 3;
            }
            s.emitted = NO;
        }
        DXParticleFrame last = s.last;
        if (!s.emitted || memcmp(&last.bounds,&p.bounds,sizeof(DXRect)) || last.radius!=p.radius || last.sides!=p.sides) {
            step(r,s,&p,4);
            dispatches++;
            s.emitted = YES;
        }
        s.last = *frame;
        return dispatches;
    }
}

int dm_particleDraw(void *ptr, int key, DXRect clip, struct { float x,y; } shift, float opacity) {
    @autoreleasepool {
        DXMetal *r = metal(ptr);
        DXParticles *s = r.particles[@(key)];
        if (!s || !s.emitted) return fail(r,@"Missing particle geometry.");
        if (!scissor(r,clip)) return 1;
        DXConstants constants = r->constants;
        constants.shift = (vector_float4){shift.x,shift.y,opacity,0};
        constants.range = (vector_uint4){0,0,0,0};
        [r.encoder setRenderPipelineState:r.triangles];
        [r.encoder setVertexBuffer:s.vertices offset:0 atIndex:1];
        [r.encoder setVertexBytes:&constants length:sizeof(constants) atIndex:0];
        [r.encoder setFragmentBytes:&constants length:sizeof(constants) atIndex:0];
        [r.encoder setFragmentTexture:r.white.texture atIndex:0];
        [r.encoder setFragmentTexture:r.white.texture atIndex:1];
        [r.encoder drawIndexedPrimitives:MTLPrimitiveTypeTriangle indexCount:s.last.count*(s.last.maximumSides-2)*3
                               indexType:MTLIndexTypeUInt32 indexBuffer:s.indices indexBufferOffset:0];
        bindStreams(r);
        r.draws++;
        return 1;
    }
}
