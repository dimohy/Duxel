#import <Metal/Metal.h>
#import <QuartzCore/CAMetalLayer.h>
#import <simd/simd.h>

typedef struct { float x, y, w, h; } DXRect;
// Mirrors MetalNative.SurfaceMode and UiRepaintRegions.Capacity.
enum { DXDirect = 0, DXMailbox = 1, DXRetained = 2, DXDirectLowLatency = 3, DXMaxRegions = 8 };
typedef struct { int count; DXRect areas[DXMaxRegions]; } DXRegions;
typedef struct {
    DXRect clip;
    float dx, dy, opacity;
    uint32_t flags;
    uintptr_t texture, secondary;
    uint32_t kind, variant, offset, count, instances, mask;
} DXCommand;

typedef struct {
    matrix_float4x4 transform;
    vector_float4 viewport, shift, mapping;
    vector_uint4 range;
} DXConstants;

typedef struct {
    double gpuUs, presentedInterval;
    uint64_t uploaded, presented;
    int draws, samples;
    uint64_t queued;
    double queueTime, queueInterval, presentedTime, displayLatency;
} DXStats;

_Static_assert(sizeof(DXCommand) == 72 && sizeof(DXConstants) == 128, "Unexpected Duxel geometry layout");

// Each frame owns a set of shared-buffer pages until its command buffer completes.
@interface DXPages : NSObject
@property(nonatomic, strong) NSMutableArray<id<MTLBuffer>> *buffers;
@property(nonatomic) NSUInteger page, used, uploaded;
- (id<MTLBuffer>)reserve:(NSUInteger)size device:(id<MTLDevice>)device offset:(NSUInteger *)offset;
@end

@interface DXImage : NSObject
@property(nonatomic, strong) id<MTLTexture> texture;
@property(nonatomic) uint32_t flags;
@end

// Presented handlers can outlive the renderer. Their state owns no Metal objects.
@interface DXDisplayTiming : NSObject
@property(nonatomic) double lastPresented, interval, latency;
@property(nonatomic) uint64_t presented;
@end

@class DXMeshes;
@interface DXMetal : NSObject {
@public
    DXConstants constants;
    DXRect surface;
    DXRegions repairs, outlines, pendingOutlines;
    int frameTimer;
    vector_float2 scale;
    MTLScissorRect region;
    id<MTLBuffer> streams[4];
    NSUInteger offsets[4], sizes[4];
    uint32_t turn;
}
@property(nonatomic, strong) id<MTLDevice> gpu;
@property(nonatomic, strong) id<MTLCommandQueue> queue;
@property(nonatomic, strong) id<MTLLibrary> library;
@property(nonatomic, strong) CAMetalLayer *layer;
@property(nonatomic, strong) NSMutableArray<CALayer *> *inkLayers;
@property(nonatomic, strong) NSArray<NSData *> *pendingInk, *shownInk;
@property(nonatomic, strong) id<CAMetalDrawable> drawable;
@property(nonatomic, strong) id<MTLTexture> canvas;
@property(nonatomic, strong) dispatch_queue_t presenter;
@property(nonatomic) BOOL presenting, missed, mailbox, lowLatency;
@property(nonatomic) NSUInteger pendingFrame, queued;
@property(nonatomic) double queueTime, queueInterval;
@property(nonatomic, strong) id<MTLTexture> pendingImage;
@property(nonatomic, strong) id<MTLCommandBuffer> command;
@property(nonatomic, strong) id<MTLRenderCommandEncoder> encoder;
@property(nonatomic, strong) id<MTLBlitCommandEncoder> blit;
@property(nonatomic, strong) id<MTLTexture> target, msaa, depth;
@property(nonatomic, strong) id<MTLTexture> repair;
@property(nonatomic, strong) id<MTLDepthStencilState> testDepth, noDepth;
@property(nonatomic, strong) id<MTLRenderPipelineState> triangles, quads, highlight;
@property(nonatomic, strong) NSMutableDictionary<NSNumber *,id<MTLRenderPipelineState>> *pipelines;
@property(nonatomic, strong) NSMutableDictionary<NSNumber *,DXImage *> *images;
@property(nonatomic, strong) DXImage *white;
@property(nonatomic, strong) id<MTLBuffer> empty;
@property(nonatomic, strong) NSArray<DXPages *> *ring;
@property(nonatomic, strong) DXPages *pages;
@property(nonatomic, strong) dispatch_semaphore_t available;
@property(nonatomic) NSUInteger frame, samples;
@property(nonatomic) int draws, depthScope;
@property(nonatomic) BOOL useDepth, submitted, trace, profile, preserveSamples;
@property(nonatomic) MTLStorageMode transientStorage;
@property(nonatomic) uintptr_t fontId, whiteId;
@property(nonatomic) BOOL nearest;
@property(atomic, copy) NSString *failure;
@property(atomic) double gpuUs;
@property(nonatomic, strong) DXDisplayTiming *displayTiming;
@property(nonatomic) uintptr_t themeId;
@property(nonatomic, strong) id<MTLTexture> backdrop, snapshot;
@property(nonatomic) int snapshotId, snapshotWidth, snapshotHeight, snapshotLevels;
@property(nonatomic) NSUInteger snapshotTick;
@property(nonatomic, strong) NSMutableDictionary<NSNumber *,id<MTLFunction>> *filters;
@property(nonatomic, strong) id<MTLSamplerState> trilinear;
@property(nonatomic, strong) NSMutableDictionary<NSNumber *,id<MTLComputePipelineState>> *vectorPipelines;
@property(nonatomic, strong) NSMutableDictionary<NSNumber *,id<MTLBuffer>> *vectorOutputs;
@property(nonatomic, strong) NSMutableDictionary<NSNumber *,id> *particles;
@property(nonatomic, strong) DXMeshes *meshes;
- (int)fail:(NSString *)message;
- (void)finishEncoding;
- (id<MTLBuffer>)upload:(const void *)bytes length:(NSUInteger)length offset:(NSUInteger *)offset;
@end

static inline DXMetal *metal(void *p) { return (__bridge DXMetal *)p; }
static inline int fail(DXMetal *r, NSString *message) { return [r fail:message]; }
static inline void describe(NSString *s, char *message, int capacity) {
    if (capacity > 0) snprintf(message, capacity, "%s", s.UTF8String ?: "Unknown Metal error");
}
id<MTLTexture> makeTarget(DXMetal *r, NSUInteger w, NSUInteger h, NSUInteger samples, MTLPixelFormat format);
id<MTLTexture> makeAttachment(DXMetal *r, NSUInteger w, NSUInteger h, NSUInteger samples, MTLPixelFormat format, MTLStorageMode storage);
int beginPass(DXMetal *r, BOOL load, unsigned int clear);
void bindStreams(DXMetal *r);
void setLayerViewport(DXMetal *r, DXRect viewport);
int clipScissors(DXMetal *r, DXRect clip, MTLScissorRect *pieces);
BOOL scissor(DXMetal *r, DXRect clip);
int acquireSurface(DXMetal *r, int mode, BOOL vsync, int *width, int *height);
int copyCanvas(DXMetal *r, id<MTLCommandBuffer> buffer, id<MTLTexture> image, id<MTLTexture> output, const DXRegions *outlines);
int renderOutlines(DXMetal *r, id<MTLCommandBuffer> buffer, id<MTLTexture> output, const DXRegions *outlines);
void submitSurface(DXMetal *r, id<MTLCommandBuffer> buffer, NSUInteger frame);
void readPresentation(DXMetal *r, DXStats *stats);
