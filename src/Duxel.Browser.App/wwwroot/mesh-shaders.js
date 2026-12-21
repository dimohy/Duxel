// System.Numerics stores row-vector matrices. Reading their memory as column matrices
// transposes them once, including world, camera and joint transforms.
export const meshVertex = `layout(location=0) in vec3 vertex;
layout(location=1) in vec3 face;
layout(location=2) in vec2 uv;
layout(location=3) in vec4 vertexColor;
layout(location=4) in uvec4 joints;
layout(location=5) in vec4 weights;
layout(location=6) in mat4 world;
layout(location=10) in vec4 tint;
layout(location=11) in vec3 material;
layout(location=12) in uint shader;
uniform mat4 camera;
uniform vec4 projectionMap;
uniform highp sampler2D bones;
out vec2 texcoord;
out vec3 position;
out vec3 normal;
out vec4 color;
flat out vec3 surface;
flat out uint mode;
mat4 bone(uint index) {
    int row = int(index);
    return mat4(texelFetch(bones,ivec2(0,row),0), texelFetch(bones,ivec2(1,row),0),
                texelFetch(bones,ivec2(2,row),0), texelFetch(bones,ivec2(3,row),0));
}
void main() {
    mat4 model = world;
    if (dot(weights,vec4(1.0)) > 0.0) {
        mat4 skin = mat4(0.0);
        for (int i=0;i<4;i++) if (weights[i] > 0.0) skin += weights[i] * bone(joints[i]);
        model = world * skin;
    }
    vec4 p = model * vec4(vertex, 1.0);
    gl_Position = camera * p;
    gl_Position.xy = gl_Position.xy * projectionMap.xy + projectionMap.zw * gl_Position.w;
    gl_Position.z = gl_Position.z * 2.0 - gl_Position.w;
    position = p.xyz;
    normal = vec3(0.0,1.0,0.0);
    if (shader == 0u || shader == 2u) {
        mat3 m = mat3(model);
        mat3 cofactors = mat3(cross(m[1],m[2]),cross(m[2],m[0]),cross(m[0],m[1]));
        vec3 n = cofactors * face;
        if (dot(n,n) > 1e-18) normal = normalize(n) * (dot(m[0],cofactors[0]) < 0.0 ? -1.0 : 1.0);
    }
    surface = material;
    mode = shader;
    texcoord = uv;
    color = shader == 3u ? tint : tint * vertexColor;
}
`;

export const meshFragment = `in vec2 texcoord;
in vec3 position;
in vec3 normal;
in vec4 color;
flat in vec3 surface;
flat in uint mode;
uniform sampler2D image;
uniform float opacity;
uniform bool casting;
uniform int mapped;
uniform highp sampler2D latent3;
uniform highp sampler2D normalMap;
uniform highp sampler2D armMap;
uniform highp sampler2D shadowAtlas;
uniform mat4 lightCamera;
uniform vec3 shadow;
uniform vec4 eyeAmbient;
uniform vec4 sunlight;
uniform vec4 lightFog;
uniform vec4 haze;
uniform vec4 pointRange;
uniform vec4 pointColor;
out vec4 pixel;

// Map tangent normals without requiring extra vertex attributes. Use the geometric
// normal for degenerate UVs. The sign of the UV Jacobian preserves mirrored islands.
vec3 materialNormal(vec3 n, vec2 xy)
{
    vec3 dx = dFdx(position), dy = dFdy(position);
    vec2 sx = dFdx(texcoord), sy = dFdy(texcoord);
    vec3 t = dx * sy.y - dy * sx.y;
    vec3 b = dy * sx.x - dx * sy.x;
    float determinant = sx.x * sy.y - sy.x * sx.y;
    t -= n * dot(n, t);
    if (abs(determinant) < 1e-16 || dot(t, t) < 1e-20) return n;
    t = normalize(t) * sign(determinant);
    vec3 bitangent = cross(n, t);
    bitangent *= sign(dot(bitangent, b) * determinant);
    float z = sqrt(max(0.0, 1.0 - dot(xy, xy)));
    vec3 mapped = t * xy.x + bitangent * xy.y + n * z;
    return dot(mapped, mapped) > 1e-12 ? normalize(mapped) : n;
}

float visibility(vec3 n) {
    if (shadow.x <= 0.0) return 1.0;
    vec4 point = lightCamera * vec4(position + n*shadow.z,1.0);
    if (point.w <= 0.0) return 1.0;
    vec3 ndc = point.xyz / point.w;
    float edge = max(abs(ndc.x),abs(ndc.y));
    if (edge >= 1.0 || ndc.z < 0.0 || ndc.z > 1.0) return 1.0;
    ivec2 extent = textureSize(shadowAtlas,0);
    vec2 coord = (ndc.xy*.5+.5)*vec2(extent);
    vec2 subpixel = fract(coord) - .5;
    float blocked = 0.0, total = 0.0;
    for(int i=-1;i<=1;++i)
    for(int j=-1;j<=1;++j) {
        ivec2 tap = clamp(ivec2(coord)+ivec2(i,j),ivec2(0),extent-1);
        vec2 tent = 1.5 - abs(vec2(i,j)-subpixel);
        float weight = tent.x*tent.y;
        blocked += weight*float(ndc.z-shadow.y > texelFetch(shadowAtlas,tap,0).r);
        total += weight;
    }
    return 1.0 - blocked * shadow.x * (1.0-smoothstep(.9,1.0,edge)) / total;
}

#ifdef TSNC_WIDTH
// Two hidden layers, four outputs per vec4. Model rows match the Vulkan and WebGPU paths.
const int groups = TSNC_WIDTH / 4;
layout(std140) uniform TsncCoefficients {
    vec4 weights[(14 + TSNC_WIDTH) * groups + (TSNC_WIDTH + 1) * 3];
};
uniform int activationType;

vec4 activate(vec4 x) {
    if (activationType == 0) return max(x,vec4(0));
    if (activationType == 1) return x/(1.0+exp(-x));
    return .5*x*(1.0+x*inversesqrt(.544790+x*x));
}
void decodeNetwork(inout vec4 colorSample, out vec2 xy, out vec3 arm) {
    vec3 b = texture(normalMap,texcoord).rgb;
    vec3 c = texture(armMap,texcoord).rgb;
    vec3 d = texture(latent3,texcoord).rgb;
    vec4 latent[3] = vec4[3](vec4(colorSample.rgb,b.x),vec4(b.yz,c.xy),vec4(c.z,d));
    vec4 h0[groups], h1[groups];
    for (int g=0;g<groups;++g) {
        vec4 sum = weights[12*groups+g];
        for (int i=0;i<12;++i) sum += weights[i*groups+g]*latent[i/4][i%4];
        h0[g] = activate(sum);
    }
    const int second = 13*groups;
    for (int g=0;g<groups;++g) {
        vec4 sum = weights[second+TSNC_WIDTH*groups+g];
        for (int i=0;i<TSNC_WIDTH;++i) sum += weights[second+i*groups+g]*h0[i/4][i%4];
        h1[g] = activate(sum);
    }
    const int last = (14+TSNC_WIDTH)*groups;
    vec4 result[3];
    for (int g=0;g<3;++g) {
        vec4 sum = weights[last+TSNC_WIDTH*3+g];
        for (int i=0;i<TSNC_WIDTH;++i) sum += weights[last+i*3+g]*h1[i/4][i%4];
        result[g] = clamp(sum,0.0,1.0);
    }
    colorSample = vec4(result[0].xyz,1.0);
    xy = vec2(result[0].w,result[1].x)*2.0-1.0;
    arm = vec3(result[1].zw,result[2].x);
}
#endif

void main() {
    vec4 sampleColor = texture(image, texcoord);
    vec3 n = dot(normal,normal) < 1e-12 ? vec3(0,1,0) : normalize(normal);
    vec3 arm = vec3(1.0);
#ifdef TSNC_WIDTH
    vec2 xy;
    decodeNetwork(sampleColor, xy, arm);
    n = materialNormal(n, xy);
#else
    if (mapped != 0 && !casting) {
        n = materialNormal(n, texture(normalMap, texcoord).rg * 2.0 - 1.0);
        arm = texture(armMap, texcoord).rgb;
        if (mapped == 2) {
            vec2 pair = texture(latent3, texcoord).rg;
            sampleColor.b = pair.x;
            arm.b = pair.y;
        }
    }
#endif
    float alpha = opacity * (mode == 3u ? color.a : 1.0);
    if (alpha <= 0.0 || sampleColor.a * color.a < surface.z) discard;
    if (casting) {
        if (mode == 3u) discard;
        pixel = vec4(1.0);
        return;
    }
    vec3 base = mode == 3u ? color.rgb : color.rgb * sampleColor.rgb;
    vec3 ray = eyeAmbient.xyz - position;
    float dist = length(ray);
    vec2 factors = surface.xy * arm.gb;
    if (mode == 0u) {
        vec3 l = normalize(sunlight.xyz);
        float diffuse = max(0.0, dot(n, l));
        vec3 h = ray / max(dist, .00001) + l;
        float spec = pow(max(0.0, dot(n, h / max(length(h), .00001))), mix(96.0,4.0,factors.x));
        vec3 f0 = mix(vec3(.1), base, factors.y);
        vec3 direct = (base * (1.0 - .5 * factors.y) + f0 * spec * (1.0 - factors.x)) * diffuse;
        vec3 lit = base * (eyeAmbient.w * arm.r) * (.84 + .16 * n.y) + direct * lightFog.xyz * sunlight.w * visibility(n);
        if (pointColor.w > 0.0) {
            vec3 toPoint = pointRange.xyz - position;
            float d2 = dot(toPoint,toPoint);
            float incidence = max(0.0, dot(n,toPoint) * inversesqrt(max(1e-8,d2)));
            float falloff = max(0.0,1.0-d2/max(1e-8,pointRange.w * pointRange.w));
            lit += base * pointColor.xyz * (pointColor.w * incidence * falloff * falloff);
        }
        base = lit;
    } else if (mode == 2u) base = n * .5 + .5;
    float fog = max(dist - haze.w, 0.0) * lightFog.w;
    base = mix(haze.rgb,base,exp2(-fog*fog));
    pixel = vec4(base * alpha, alpha);
}
`;
