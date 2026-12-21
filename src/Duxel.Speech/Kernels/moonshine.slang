// Shared by Vulkan (SPIR-V) and WebGPU (WGSL). See MoonshinePlan for offsets.
// c.a = opcode and grid size, c.b/c.d = arguments. S[0..2] holds the last
// token, current position and log probability. All matrix dimensions are
// multiples of 32. Matrix weights are signed bytes, packed little-endian.
struct Command { uint4 a; uint4 b; uint4 d; uint4 pad; };
[[vk::binding(0, 0)]] StructuredBuffer<uint> W;
[[vk::binding(1, 0)]] RWStructuredBuffer<float> S;
[[vk::binding(2, 0)]] ConstantBuffer<Command> c;

float4 values(uint i) { return float4(S[i], S[i+1], S[i+2], S[i+3]); }
float4 unpackRow(uint x)
{
    return float4(int(x << 24) >> 24, int(x << 16) >> 24, int(x << 8) >> 24, int(x) >> 24);
}
float gelu(float x)
{
    return 0.5 * x * (1.0 + tanh(0.79788456 * x * (1.0 + 0.044715 * x * x)));
}
void writeRow(uint t, uint channel, float sum)
{
    uint flags = c.d.w;
    uint width = c.d.y;
    uint outIndex = c.b.y + t * width + channel;
    if ((flags & 8) != 0) outIndex += uint(S[1]) * width;
    float y = sum * asfloat(W[c.b.z + channel]) + asfloat(W[c.b.z + width + channel]);
    if ((flags & 1) != 0) y = tanh(y);
    if ((flags & 2) != 0) y = gelu(y);
    if ((flags & 4) != 0) y += S[outIndex];
    S[outIndex] = y;
}

groupshared float4 tileX[64];
groupshared float4 tileW[128];

[shader("compute")] [numthreads(128, 1, 1)]
void multiply(uint3 group : SV_GroupID, uint i : SV_GroupIndex)
{
    uint col = group.x * 16 + i % 16;
    uint row = group.y * 8 + i / 16;
    uint k4 = c.d.x >> 2;
    uint wi = c.b.z + 2 * c.d.y + (group.x * 16 + i / 8) * k4 + i % 8;
    uint xi = c.b.x + min(group.y * 8 + i / 8, c.b.w - 1) * c.d.z + 4 * (i % 8);
    float acc = 0;
    for (uint k = 0; k < k4; k += 8)
    {
        if (i < 64) tileX[i] = values(xi + 4 * k);
        tileW[i] = unpackRow(W[wi + k]);
        GroupMemoryBarrierWithGroupSync();
        [unroll] for (uint j = 0; j < 8; ++j)
            acc += dot(tileX[(i / 16) * 8 + j], tileW[(i % 16) * 8 + j]);
        GroupMemoryBarrierWithGroupSync();
    }
    if (row < c.b.w) writeRow(row, col, acc);
}

groupshared float work[128];

[shader("compute")] [numthreads(128, 1, 1)]
void vectorProduct(uint3 group : SV_GroupID, uint i : SV_GroupIndex)
{
    uint col = group.x * 16 + i / 8;
    uint k4 = c.d.x >> 2;
    uint baseW = c.b.z + 2 * c.d.y + col * k4;
    float total = 0;
    for (uint k = i % 8; k < k4; k += 8)
        total += dot(values(c.b.x + k * 4), unpackRow(W[baseW + k]));
    work[i] = total;
    GroupMemoryBarrierWithGroupSync();
    if (i % 8 == 0)
    {
        float x = 0;
        [unroll] for (uint j = 0; j < 8; ++j) x += work[i+j];
        writeRow(0, col, x);
    }
}

float reduce128(uint i, float v, bool high)
{
    work[i] = v;
    GroupMemoryBarrierWithGroupSync();
    [unroll] for (uint j = 64; j > 0; j >>= 1)
    {
        if (i < j) work[i] = high ? max(work[i], work[i+j]) : work[i] + work[i+j];
        GroupMemoryBarrierWithGroupSync();
    }
    float result = work[0];
    GroupMemoryBarrierWithGroupSync();
    return result;
}

float2 stats(uint i, uint offset, uint count)
{
    float sum = 0;
    for (uint j = i; j < count; j += 128) sum += S[offset+j];
    float mean = reduce128(i, sum, false) / float(count);
    float ss = 0;
    for (uint j = i; j < count; j += 128)
    {
        float x = S[offset+j] - mean;
        ss += x*x;
    }
    return float2(mean, rsqrt(reduce128(i, ss, false) / float(count) + 1e-5));
}

[shader("compute")] [numthreads(128, 1, 1)]
void groupStats(uint i : SV_GroupIndex)
{
    float2 moments = stats(i, c.b.x, c.b.w);
    if (i == 0) { S[3] = moments.x; S[4] = moments.y; }
}

[shader("compute")] [numthreads(128, 1, 1)]
void layerNorm(uint3 group : SV_GroupID, uint i : SV_GroupIndex)
{
    uint j = group.x * 288;
    float2 moments = float2(S[3], S[4]);
    if (c.d.x == 0) moments = stats(i, c.b.x + j, 288);
    for (uint k = i; k < 288; k += 128)
    {
        float y = (S[c.b.x + j + k] - moments.x) * moments.y * asfloat(W[c.b.z + k]);
        if (c.d.x != 0) y += asfloat(W[c.b.z + 288 + k]);
        S[c.b.y + j + k] = y;
    }
}

void turnPair(uint index, float co, float si)
{
    float a = S[index], b = S[index+1];
    S[index] = a * co - b * si;
    S[index+1] = a * si + b * co;
}

[shader("compute")] [numthreads(128, 1, 1)]
void rotatePair(uint3 group : SV_GroupID, uint i : SV_GroupIndex)
{
    uint t = c.b.z == 0 ? group.x : uint(S[1]);
    float theta = float(t) * exp2(-0.83048202372 * float(i % 16));
    float co = cos(theta), si = sin(theta);
    uint j = (i / 16) * 36 + 2 * (i % 16);
    turnPair(c.b.x + group.x * 288 + j, co, si);
    turnPair(c.b.y + t * 288 + j, co, si);
}

groupshared float probs[384];

[shader("compute")] [numthreads(128, 1, 1)]
void attend(uint3 group : SV_GroupID, uint i : SV_GroupIndex)
{
    uint baseQ = c.b.x + group.y * 288 + group.x * 36;
    uint count = c.d.x == 0 ? uint(S[1]) + 1 : c.d.x;
    float largest = -1e20;
    for (uint t = i; t < count; t += 128)
    {
        uint baseK = c.b.y + t * 288 + group.x * 36;
        float x = 0;
        [unroll] for (uint j = 0; j < 36; j += 4)
            x += dot(values(baseQ+j), values(baseK+j));
        x *= (1.0 / 6.0);
        probs[t] = x;
        largest = max(largest, x);
    }
    float peak = reduce128(i, largest, true);
    float sum = 0;
    for (uint t = i; t < count; t += 128)
    {
        float p = exp(probs[t] - peak);
        probs[t] = p;
        sum += p;
    }
    float denom = reduce128(i, sum, false);
    if (i < 36)
    {
        float x = 0;
        uint baseV = c.b.z + group.x * 36 + i;
        for (uint j = 0; j < count; ++j) x += probs[j] * S[baseV + j * 288];
        S[c.b.w + group.y * 288 + group.x * 36 + i] = x / denom;
    }
}

[shader("compute")] [numthreads(128, 1, 1)]
void gateValue(uint3 tid : SV_DispatchThreadID)
{
    float g = S[c.b.x + tid.x + 1152];
    S[c.b.y + tid.x] = S[c.b.x + tid.x] * g / (1.0 + exp(-g));
}

[shader("compute")] [numthreads(128, 1, 1)]
void embedToken(uint3 tid : SV_DispatchThreadID)
{
    if (tid.x < 288)
    {
        uint id = uint(S[c.b.z != 0 && S[1] > 0 ? 5 : 0]);
        uint row = c.b.x + 64000 + id * 72;
        int val = int(W[row + (tid.x >> 2)] << (24 - (tid.x % 4) * 8)) >> 24;
        S[c.b.y + tid.x] = float(val) * asfloat(W[c.b.x + id]);
    }
}

// Each block reduces 256 logits. Compute the exact greedy ID and log
// probability without transferring a vocabulary-wide tensor for every token.
groupshared uint ids[128];

float2 bestOf128(uint i, float val, uint id)
{
    work[i] = val;
    ids[i] = id;
    GroupMemoryBarrierWithGroupSync();
    [unroll] for (uint j = 64; j > 0; j >>= 1)
    {
        if (i < j)
        {
            if (work[i+j] > work[i] || (work[i+j] == work[i] && ids[i+j] < ids[i]))
            {
                work[i] = work[i+j];
                ids[i] = ids[i+j];
            }
        }
        GroupMemoryBarrierWithGroupSync();
    }
    float2 result = float2(work[0], float(ids[0]));
    GroupMemoryBarrierWithGroupSync();
    return result;
}

[shader("compute")] [numthreads(128, 1, 1)]
void scoreBlock(uint3 group : SV_GroupID, uint i : SV_GroupIndex)
{
    uint t = group.x * 256 + 2 * i;
    float a = S[c.b.x+t], b = S[c.b.x+t+1];
    float2 best = bestOf128(i, max(a,b), a >= b ? t : t+1);
    float density = reduce128(i, exp(a - best.x) + exp(b - best.x), false);
    if (i == 0)
    {
        uint j = c.b.y + group.x * 3;
        S[j] = best.x;
        S[j+1] = best.y;
        S[j+2] = density;
    }
}

[shader("compute")] [numthreads(128, 1, 1)]
void chooseToken(uint i : SV_GroupIndex)
{
    uint j = c.b.x + min(i, 124u) * 3;
    float score = i < 125 ? S[j] : -1e20;
    float2 best = bestOf128(i, score, uint(S[j+1]));
    float density = reduce128(i, S[j+2] * exp(score - best.x), false);
    if (i == 0)
    {
        if (c.b.y != 0)
        {
            // Score a proposed path against the full vocabulary. The host
            // receives log P(end) and log P(next), never the proposed text.
            uint step = uint(S[1]);
            uint word = 2 + (step >> 1);
            uint4 codes = word < 4 ? c.b : (word < 8 ? c.d : c.pad);
            uint token = (codes[word & 3] >> (16 * (step & 1))) & 65535;
            float logSum = best.x + log(density);
            S[0] = S[c.b.y + 2] - logSum;
            S[2] = S[c.b.y + token] - logSum;
            S[5] = float(token);
        }
        else
        {
            S[0] = best.y;
            S[2] = -log(density);
        }
        S[1] += 1;
    }
}
