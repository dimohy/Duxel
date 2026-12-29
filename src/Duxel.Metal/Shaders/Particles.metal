// Generated from particles.comp.spv by scripts/Build-MetalShaders.ps1.
#pragma clang diagnostic ignored "-Wunused-variable"
#pragma clang diagnostic ignored "-Wmissing-prototypes"

#include <metal_stdlib>
#include <simd/simd.h>
#include <metal_atomic>

using namespace metal;

template<typename T>
[[clang::optnone]] T spvFMul(T l, T r)
{
    return fma(l, r, T(0));
}

template<typename T, int Cols, int Rows>
[[clang::optnone]] vec<T, Cols> spvFMulVectorMatrix(vec<T, Rows> v, matrix<T, Cols, Rows> m)
{
    vec<T, Cols> res = vec<T, Cols>(0);
    for (uint i = Rows; i > 0; --i)
    {
        vec<T, Cols> tmp(0);
        for (uint j = 0; j < Cols; ++j)
        {
            tmp[j] = m[j][i - 1];
        }
        res = fma(tmp, vec<T, Cols>(v[i - 1]), res);
    }
    return res;
}

template<typename T, int Cols, int Rows>
[[clang::optnone]] vec<T, Rows> spvFMulMatrixVector(matrix<T, Cols, Rows> m, vec<T, Cols> v)
{
    vec<T, Rows> res = vec<T, Rows>(0);
    for (uint i = Cols; i > 0; --i)
    {
        res = fma(m[i - 1], vec<T, Rows>(v[i - 1]), res);
    }
    return res;
}

template<typename T, int LCols, int LRows, int RCols, int RRows>
[[clang::optnone]] matrix<T, RCols, LRows> spvFMulMatrixMatrix(matrix<T, LCols, LRows> l, matrix<T, RCols, RRows> r)
{
    static_assert(LCols == RRows, "column-row configuration mismatch");
    matrix<T, RCols, LRows> res;
    for (uint i = 0; i < RCols; i++)
    {
        vec<T, LRows> tmp(0);
        for (uint j = 0; j < LCols; j++)
        {
            tmp = fma(vec<T, LRows>(r[i][j]), l[j], tmp);
        }
        res[i] = tmp;
    }
    return res;
}

template<typename T>
[[clang::optnone]] T spvFAdd(T l, T r)
{
    return fma(T(1), l, r);
}

template<typename T>
[[clang::optnone]] T spvFSub(T l, T r)
{
    return fma(T(-1), r, l);
}

struct Particles;
struct Integers;
struct Words;
struct Particle_1;

struct Particle
{
    float2 position;
    float2 direction;
    float rotation;
    float angularSpeed;
    float hit;
    float speedScale;
    float sizeScale;
    int sideOffset;
    uint color;
    uint reserved;
};

struct Parameters
{
    device Particles* source;
    device Particles* destination;
    device Integers* heads;
    device Integers* next;
    device Words* vertices;
    float x;
    float y;
    float width;
    float height;
    uint count;
    uint maximumSides;
    float delta;
    float radius;
    float speed;
    float maximumAngular;
    int sides;
    uint gridWidth;
    uint gridHeight;
    uint mode;
    float cellSize;
};

struct Particle_1
{
    float2 position;
    float2 direction;
    float rotation;
    float angularSpeed;
    float hit;
    float speedScale;
    float sizeScale;
    int sideOffset;
    uint color;
    uint reserved;
};

struct Particles
{
    Particle_1 bodies[1];
};

struct Integers
{
    int values[1];
};

struct Words
{
    uint values[1];
};

constant uint3 gl_WorkGroupSize [[maybe_unused]] = uint3(128u, 1u, 1u);

static inline __attribute__((always_inline))
void Constrain(thread Particle& body, constant Parameters& pc)
{
    float r = pc.radius * body.sizeScale;
    float2 minimum = float2(pc.x, pc.y) + float2(r);
    float2 maximum = float2(pc.x + pc.width, pc.y + pc.height) - float2(r);
    if (body.position.x < minimum.x)
    {
        body.position.x = minimum.x;
        body.direction.x = abs(body.direction.x);
    }
    if (body.position.x > maximum.x)
    {
        body.position.x = maximum.x;
        body.direction.x = -abs(body.direction.x);
    }
    if (body.position.y < minimum.y)
    {
        body.position.y = minimum.y;
        body.direction.y = abs(body.direction.y);
    }
    if (body.position.y > maximum.y)
    {
        body.position.y = maximum.y;
        body.direction.y = -abs(body.direction.y);
    }
}

static inline __attribute__((always_inline))
int2 Cell(thread const float2& position, constant Parameters& pc)
{
    return clamp(int2(floor((position - float2(pc.x, pc.y)) / float2(pc.cellSize))), int2(0), int2(int(pc.gridWidth), int(pc.gridHeight)) - int2(1));
}

static inline __attribute__((always_inline))
uint HitColor(thread const uint& color, thread const float& hit)
{
    if (hit <= 9.9999997473787516355514526367188e-05)
    {
        return color;
    }
    float r = float((color >> 16u) & 255u);
    float g = float((color >> 8u) & 255u);
    float b = float(color & 255u);
    float t = fast::clamp(hit * 0.2800000011920928955078125, 0.0, 1.0);
    uint rr = uint(fast::clamp(rint(r + ((255.0 - r) * (t * 0.449999988079071044921875))), 0.0, 255.0));
    uint gg = uint(fast::clamp(rint(g * (1.0 - (t * 0.2199999988079071044921875))), 0.0, 255.0));
    uint bb = uint(fast::clamp(rint(b * (1.0 - (t * 0.3499999940395355224609375))), 0.0, 255.0));
    return ((rr | (gg << 8u)) | (bb << 16u)) | (color & 4278190080u);
}

kernel void main0(constant Parameters& pc [[buffer(0)]], uint3 gl_GlobalInvocationID [[thread_position_in_grid]])
{
    uint id = gl_GlobalInvocationID.x;
    if (pc.mode == 1u)
    {
        if (id < (pc.gridWidth * pc.gridHeight))
        {
            pc.heads->values[id] = -1;
        }
        return;
    }
    if (id >= pc.count)
    {
        return;
    }
    Particle _295;
    _295.position = pc.source->bodies[id].position;
    _295.direction = pc.source->bodies[id].direction;
    _295.rotation = pc.source->bodies[id].rotation;
    _295.angularSpeed = pc.source->bodies[id].angularSpeed;
    _295.hit = pc.source->bodies[id].hit;
    _295.speedScale = pc.source->bodies[id].speedScale;
    _295.sizeScale = pc.source->bodies[id].sizeScale;
    _295.sideOffset = pc.source->bodies[id].sideOffset;
    _295.color = pc.source->bodies[id].color;
    _295.reserved = pc.source->bodies[id].reserved;
    Particle a = _295;
    if (pc.mode == 0u)
    {
        a.hit = fast::max(0.0, spvFSub(a.hit, spvFMul(pc.delta, 2.400000095367431640625)));
        a.position = spvFAdd(a.position, a.direction * spvFMul(spvFMul(pc.speed, a.speedScale), pc.delta));
        a.angularSpeed = spvFMul(a.angularSpeed, fast::max(0.0, spvFSub(1.0, spvFMul(pc.delta, 0.699999988079071044921875))));
        a.rotation = spvFAdd(a.rotation, spvFMul(a.angularSpeed, pc.delta));
        Particle param = a;
        Constrain(param, pc);
        a = param;
        Particle_1 _357;
        _357.position = a.position;
        _357.direction = a.direction;
        _357.rotation = a.rotation;
        _357.angularSpeed = a.angularSpeed;
        _357.hit = a.hit;
        _357.speedScale = a.speedScale;
        _357.sizeScale = a.sizeScale;
        _357.sideOffset = a.sideOffset;
        _357.color = a.color;
        _357.reserved = a.reserved;
        pc.destination->bodies[id] = _357;
    }
    else
    {
        if (pc.mode == 2u)
        {
            float2 param_1 = a.position;
            int2 cell = Cell(param_1, pc);
            int index = (cell.y * int(pc.gridWidth)) + cell.x;
            int _391 = atomic_exchange_explicit((device atomic_int*)&pc.heads->values[index], int(id), memory_order_relaxed);
            pc.next->values[id] = _391;
        }
        else
        {
            if (pc.mode == 3u)
            {
                float2 param_2 = a.position;
                int2 cell_1 = Cell(param_2, pc);
                float2 correction = float2(0.0);
                float2 directionDelta = float2(0.0);
                float angularDelta = 0.0;
                bool touched = false;
                int _416 = max(0, (cell_1.y - 1));
                float2 normal;
                float _660;
                for (int y = _416; y <= min((int(pc.gridHeight) - 1), (cell_1.y + 1)); y++)
                {
                    int _436 = max(0, (cell_1.x - 1));
                    for (int x = _436; x <= min((int(pc.gridWidth) - 1), (cell_1.x + 1)); x++)
                    {
                        int _461 = (y * int(pc.gridWidth)) + x;
                        for (int other = pc.heads->values[_461]; other >= 0; other = pc.next->values[other])
                        {
                            if (uint(other) == id)
                            {
                                continue;
                            }
                            Particle _484;
                            _484.position = pc.source->bodies[other].position;
                            _484.direction = pc.source->bodies[other].direction;
                            _484.rotation = pc.source->bodies[other].rotation;
                            _484.angularSpeed = pc.source->bodies[other].angularSpeed;
                            _484.hit = pc.source->bodies[other].hit;
                            _484.speedScale = pc.source->bodies[other].speedScale;
                            _484.sizeScale = pc.source->bodies[other].sizeScale;
                            _484.sideOffset = pc.source->bodies[other].sideOffset;
                            _484.color = pc.source->bodies[other].color;
                            _484.reserved = pc.source->bodies[other].reserved;
                            Particle b = _484;
                            float2 displacement = spvFSub(b.position, a.position);
                            float distanceSquared = spvFAdd(spvFMul(displacement.x, displacement.x), spvFMul(displacement.y, displacement.y));
                            float minimumDistance = spvFMul(pc.radius, spvFAdd(a.sizeScale, b.sizeScale));
                            if (distanceSquared >= (minimumDistance * minimumDistance))
                            {
                                continue;
                            }
                            float _distance = sqrt(distanceSquared);
                            if (distanceSquared <= 0.0)
                            {
                                uint lower = min(id, uint(other));
                                uint upper = max(id, uint(other));
                                float angle = spvFMul(float(((lower * 1664525u) + (upper * 1013904223u)) & 65535u), 9.5873801910784095525741577148438e-05);
                                normal = float2(cos(angle), sin(angle)) * ((id < uint(other)) ? 1.0 : (-1.0));
                            }
                            else
                            {
                                normal = displacement / float2(_distance);
                            }
                            correction = spvFSub(correction, normal * spvFMul(spvFSub(minimumDistance, _distance), 0.5));
                            float closing = dot(spvFSub(b.direction, a.direction), normal);
                            float coordinateScale = fast::max(minimumDistance, fast::max(fast::max(abs(a.position.x), abs(a.position.y)), fast::max(abs(b.position.x), abs(b.position.y))));
                            float contactTolerance = spvFMul(coordinateScale, 4.76837158203125e-07);
                            float contactMinimum = spvFSub(minimumDistance, contactTolerance);
                            float contactMinimumSquared = spvFMul(contactMinimum, contactMinimum);
                            if (((closing < 0.0) && (contactMinimum > 0.0)) && (distanceSquared < contactMinimumSquared))
                            {
                                directionDelta = spvFAdd(directionDelta, normal * closing);
                                float2 tangent = float2(-normal.y, normal.x);
                                float angularLimit = spvFMul(-closing, 1.14999997615814208984375);
                                float angularImpulse = fast::clamp(spvFMul(dot(spvFSub(b.direction, a.direction), tangent), 1.14999997615814208984375), -angularLimit, angularLimit);
                                if (id < uint(other))
                                {
                                    _660 = -angularImpulse;
                                }
                                else
                                {
                                    _660 = angularImpulse;
                                }
                                angularDelta = spvFAdd(angularDelta, _660);
                            }
                            touched = true;
                        }
                    }
                }
                if (touched)
                {
                    a.position = spvFAdd(a.position, correction);
                    float2 direction = spvFAdd(a.direction, directionDelta);
                    float lengthSquared = dot(direction, direction);
                    float2 _700;
                    if (lengthSquared <= 9.9999999747524270787835121154785e-07)
                    {
                        _700 = float2(1.0, 0.0);
                    }
                    else
                    {
                        _700 = direction / float2(sqrt(lengthSquared));
                    }
                    a.direction = _700;
                    a.angularSpeed = fast::clamp(spvFAdd(a.angularSpeed, angularDelta), -pc.maximumAngular, pc.maximumAngular);
                    a.hit = 1.0;
                }
                Particle param_3 = a;
                Constrain(param_3, pc);
                a = param_3;
                Particle_1 _734;
                _734.position = a.position;
                _734.direction = a.direction;
                _734.rotation = a.rotation;
                _734.angularSpeed = a.angularSpeed;
                _734.hit = a.hit;
                _734.speedScale = a.speedScale;
                _734.sizeScale = a.sizeScale;
                _734.sideOffset = a.sideOffset;
                _734.color = a.color;
                _734.reserved = a.reserved;
                pc.destination->bodies[id] = _734;
            }
            else
            {
                if (pc.mode == 4u)
                {
                    int sides = max(3, (pc.sides + a.sideOffset));
                    float cs = cos(6.283185482025146484375 / float(sides));
                    float ss = sin(6.283185482025146484375 / float(sides));
                    float ca = cos(a.rotation);
                    float sa = sin(a.rotation);
                    float radius = spvFMul(spvFMul(pc.radius, a.sizeScale), spvFSub(1.0, spvFMul(a.hit, 0.2199999988079071044921875)));
                    uint param_4 = a.color;
                    float param_5 = a.hit;
                    uint color = HitColor(param_4, param_5);
                    float2 first = spvFAdd(a.position, float2(ca, sa) * radius);
                    float2 _814;
                    for (uint vertex0 = 0u; vertex0 < pc.maximumSides; vertex0++)
                    {
                        if (vertex0 < uint(sides))
                        {
                            _814 = spvFAdd(a.position, float2(ca, sa) * radius);
                        }
                        else
                        {
                            _814 = first;
                        }
                        float2 point = _814;
                        uint offset = ((id * pc.maximumSides) + vertex0) * 5u;
                        pc.vertices->values[offset] = as_type<uint>(point.x);
                        pc.vertices->values[offset + 1u] = as_type<uint>(point.y);
                        pc.vertices->values[offset + 2u] = 0u;
                        pc.vertices->values[offset + 3u] = 0u;
                        pc.vertices->values[offset + 4u] = color;
                        float nextCos = spvFSub(spvFMul(ca, cs), spvFMul(sa, ss));
                        sa = spvFAdd(spvFMul(sa, cs), spvFMul(ca, ss));
                        ca = nextCos;
                    }
                }
            }
        }
    }
}
