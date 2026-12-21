// SIMD fallback for browsers without WebGPU. Runs only in the speech worker.
// No libc, filesystem, networking, threads or dynamic allocation. The command
// stream always comes from MoonshinePlan in the application, never the pack.
#include <wasm_simd128.h>

extern "C" {
__attribute__((import_module("math"), import_name("sin"))) float sine(float);
__attribute__((import_module("math"), import_name("cos"))) float cosine(float);
__attribute__((import_module("math"), import_name("log"))) float logarithm(float);
}

using byte = signed char;
using f4 = float __attribute__((vector_size(16)));
static float dot4(f4 x) { return (x[0] + x[1]) + (x[2] + x[3]); }

// Range reduction to [-ln(2)/2, ln(2)/2]. Avoid crossing the JS/Wasm
// boundary for each activation and for every key of every attention head.
static float ex(float x) {
    x = __builtin_fmaxf(-80.f, __builtin_fminf(x, 80.f));
    float n = __builtin_nearbyintf(x * 1.44269504f);
    float r = x - n * .69314718f;
    int bits = (int(n) + 127) << 23;
    return __builtin_bit_cast(float, bits) *
        (1.f + r*(1.f + r*(.5f + r*(.16666667f + r*(.041666667f + r*(.008333333f + r*.001388889f))))));
}

static float squash(float x) { return 2.f / (1.f + ex(-2.f*x)) - 1.f; }
static float gelu(float x) { return .5f * x * (1.f + squash(.79788456f * x * (1.f + .044715f*x*x))); }

// Reuse one dequantized block across four audio frames. For autoregressive
// decoding compile away the other three rows completely.
template<int N>
static inline void matrixBlock(const float* x, float* y, const float* w,
                               int inner, int width, int stride, int flags) {
    auto rows = reinterpret_cast<const byte*>(w + 2 * width);
    for (int j = 0; j < width; ++j) {
        f4 acc[N] = {};
        auto weights = rows + j * inner;
        for (int k = 0; k < inner; k += 16) {
            v128_t m = wasm_v128_load(weights + k);
            v128_t lo = wasm_i16x8_extend_low_i8x16(m), hi = wasm_i16x8_extend_high_i8x16(m);
            auto a = wasm_f32x4_convert_i32x4(wasm_i32x4_extend_low_i16x8(lo));
            auto b = wasm_f32x4_convert_i32x4(wasm_i32x4_extend_high_i16x8(lo));
            auto c = wasm_f32x4_convert_i32x4(wasm_i32x4_extend_low_i16x8(hi));
            auto d = wasm_f32x4_convert_i32x4(wasm_i32x4_extend_high_i16x8(hi));
            #pragma clang loop unroll(full)
            for (int t = 0; t < N; ++t) {
                auto p = x + t * stride + k;
                acc[t] += (f4)a * (f4)wasm_v128_load(p) + (f4)b * (f4)wasm_v128_load(p+4) +
                          (f4)c * (f4)wasm_v128_load(p+8) + (f4)d * (f4)wasm_v128_load(p+12);
            }
        }
        for (int t = 0; t < N; ++t) {
            float v = dot4(acc[t]) * w[j] + w[width+j];
            if (flags & 1) v = squash(v);
            if (flags & 2) v = gelu(v);
            if (flags & 4) v += y[t * width+j];
            y[t * width+j] = v;
        }
    }
}

static void moments(const float* x, int n, float& mean, float& scale) {
    float sum = 0;
    for (int i = 0; i < n; ++i) sum += x[i];
    mean = sum / n;
    float variance = 0;
    for (int i = 0; i < n; ++i) {
        float d = x[i] - mean;
        variance += d*d;
    }
    scale = 1.f / __builtin_sqrtf(variance / n + 1e-5f);
}

static void turn(float* x, float co, float si) {
    float a = x[0], b = x[1];
    x[0] = a*co - b*si;
    x[1] = a*si + b*co;
}

static void attention(const float* q, const float* k, const float* v, float* out, int rows, int count) {
    float weights[384];
    for (int i = 0; i < rows; ++i) for (int h = 0; h < 288; h += 36) {
        float peak = -1e20f;
        auto x = q + i*288 + h;
        for (int j = 0; j < count; ++j) {
            float sum = 0;
            auto y = k + j*288 + h;
            for (int t = 0; t < 36; ++t) sum += x[t]*y[t];
            weights[j] = sum / 6.f;
            peak = __builtin_fmaxf(peak, weights[j]);
        }
        float density = 0;
        for (int j = 0; j < count; ++j) {
            weights[j] = ex(weights[j] - peak);
            density += weights[j];
        }
        auto dest = out + i*288 + h;
        float values[36] = {};
        for (int j = 0; j < count; ++j) {
            auto y = v + j*288 + h;
            for (int t = 0; t < 36; ++t) values[t] += weights[j]*y[t];
        }
        for (int t = 0; t < 36; ++t) dest[t] = values[t] / density;
    }
}

extern "C" void run(const float* w, float* s, const int* commands, int words) {
    for (int i = 0; i < words; i += 16) {
        const auto c = commands + i;
        const int a = c[4], b = c[5], offset = c[6], rows = c[7];
        switch (c[0]) {
            case 0:
            case 1: {
                int inner = c[8], width = c[9], stride = c[10], flags = c[11];
                auto dst = s + b + ((flags & 8) ? int(s[1])*width : 0);
                int r = 0;
                for (; r+3 < rows; r += 4)
                    matrixBlock<4>(s+a+r*stride, dst+r*width, w+offset, inner, width, stride, flags);
                for (; r < rows; ++r)
                    matrixBlock<1>(s+a+r*stride, dst+r*width, w+offset, inner, width, stride, flags);
                break;
            }
            case 2:
                moments(s+a, rows, s[3], s[4]);
                break;
            case 3:
                for (int t = 0; t < rows; ++t) {
                    auto x = s+a+t*288;
                    auto y = s+b+t*288;
                    float mean = s[3], scale = s[4];
                    if (!c[8]) moments(x, 288, mean, scale);
                    for (int j = 0; j < 288; ++j)
                        y[j] = (x[j]-mean) * scale * w[offset+j] + (c[8] ? w[offset+288+j] : 0);
                }
                break;
            case 4:
                for (int r = 0; r < c[1]; ++r) {
                    int t = offset ? int(s[1]) : r;
                    float frequency = 1;
                    for (int j = 0; j < 16; ++j) {
                        float co = cosine(t*frequency), si = sine(t*frequency);
                        frequency *= .56234132519f;
                        for (int k = 2*j; k < 288; k += 36) {
                            turn(s+a+288*r+k, co, si);
                            turn(s+b+288*t+k, co, si);
                        }
                    }
                }
                break;
            case 5:
                attention(s+a, s+b, s+offset, s+rows, c[9], c[8] ? c[8] : int(s[1])+1);
                break;
            case 6:
                for (int j = 0; j < 1152; ++j) {
                    float g = s[a+1152+j];
                    s[b+j] = s[a+j] * g / (1 + ex(-g));
                }
                break;
            case 7: {
                int token = int(s[offset && s[1] > 0 ? 5 : 0]);
                auto row = reinterpret_cast<const byte*>(w + a + 64000) + token * 288;
                for (int j = 0; j < 288; ++j) s[b+j] = row[j] * w[a+token];
                break;
            }
            case 8: {
                int best = 0;
                for (int j = 1; j < 32000; ++j) if (s[a+j] > s[a+best]) best = j;
                float sum = 0;
                for (int j = 0; j < 32000; ++j) sum += ex(s[a+j] - s[a+best]);
                s[0] = float(best);
                s[1] += 1;
                s[2] = -logarithm(sum);
                break;
            }
            case 9: {
                // The previous operation already reduced the full vocabulary.
                if (b) {
                    int step = int(s[1]) - 1;
                    int token = (c[6 + step / 2] >> (16 * (step & 1))) & 65535;
                    float logSum = s[b + int(s[0])] - s[2];
                    s[0] = s[b + 2] - logSum;
                    s[2] = s[b + token] - logSum;
                    s[5] = float(token);
                }
                break;
            }
            default: __builtin_trap();
        }
    }
}
