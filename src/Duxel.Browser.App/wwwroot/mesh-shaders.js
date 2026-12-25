// System.Numerics stores row-vector matrices. Reading their memory as column matrices
// transposes them once, including world, camera and joint transforms.
export const meshVertex = `layout(location=0) in vec3 vertex;
layout(location=1) in vec3 face;
layout(location=2) in vec2 uv;
layout(location=3) in vec4 vertexColor;
layout(location=4) in uvec4 joints;
layout(location=5) in vec4 weights;
uniform mat4 camera;
uniform vec4 projectionMap;
// Instances and joints of all batches, 256 in each row. A WebGL 2 draw cannot start at a later instance.
uniform highp sampler2D instances;
uniform highp sampler2D bones;
uniform int firstInstance;
uniform int firstBone;
out vec2 texcoord;
out vec3 position;
out vec3 normal;
out vec4 color;
flat out vec3 surface;
flat out uint mode;
// Programs with different fragment shaders draw the same surface and compare its depth.
invariant gl_Position;
mat4 bone(int index) {
    ivec2 at = ivec2((index & 255) * 4, index >> 8);
    return mat4(texelFetch(bones,at,0), texelFetch(bones,at+ivec2(1,0),0),
                texelFetch(bones,at+ivec2(2,0),0), texelFetch(bones,at+ivec2(3,0),0));
}
void main() {
    int index = firstInstance + gl_InstanceID;
    ivec2 at = ivec2((index & 255) * 6, index >> 8);
    mat4 world = mat4(texelFetch(instances,at,0), texelFetch(instances,at+ivec2(1,0),0),
                      texelFetch(instances,at+ivec2(2,0),0), texelFetch(instances,at+ivec2(3,0),0));
    vec4 tint = texelFetch(instances,at+ivec2(4,0),0);
    // The last number holds the mode and four times the first joint of the batch.
    vec4 material = texelFetch(instances,at+ivec2(5,0),0);
    int code = int(material.w);
    uint shader = uint(code & 3);
    mat4 model = world;
    if (dot(weights,vec4(1.0)) > 0.0) {
        int first = firstBone + (code >> 2);
        mat4 skin = mat4(0.0);
        for (int i=0;i<4;i++) if (weights[i] > 0.0) skin += weights[i] * bone(first + int(joints[i]));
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
    surface = material.xyz;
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
#ifdef SOLID
// Without a discard, the GPU can reject hidden samples before it shades them.
const float opacity = 1.0;
const bool casting = false;
#else
uniform float opacity;
uniform bool casting;
#endif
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

#ifdef LIGHT_GRID
// Lamp light, room light and visible sky in cells around the viewer. Keep in sync with UiLightGrid.Sample,
// UiOffscreenSurface.Combine, mesh_light.glsl and gpu-mesh.js. UiLightGridData describes the 12 rows.
uniform vec4 grid[12];
uniform highp sampler3D nearLight, farLight, nearSides, farSides, nearSteady, farSteady;

// Adds the light with its steady part, and the direction towards it with the visible sky.
void readLevel(int row, float fade, vec3 face, highp sampler3D lights, highp sampler3D sides, highp sampler3D steadies,
    inout vec4 light, inout vec4 side, inout float rest)
{
    vec4 start = grid[row], scale = grid[row + 1], wrap = grid[row + 2], middle = grid[row + 3];
    // Read a little in front of the surface, so that the cells of its own wall do not darken it.
    vec3 cell = position * start.w + start.xyz;
    vec3 front = cell + face * grid[11].y;
    vec3 edge = (vec3(scale.w, wrap.w, middle.w) - abs(front - middle.xyz)) * fade;
    float weight = rest * clamp(min(edge.x, min(edge.y, edge.z)), 0.0, 1.0);
    if (weight <= 0.0) return;
    vec3 at = front * scale.xyz + wrap.xyz;
    vec4 value = textureLod(lights, at, 0.0);
    if (value.a <= 1.0 / 256.0) {
        // The normal of a leaf can point into a wall. Then the surface itself lies in the open.
        at = clamp(cell * scale.xyz, 0.5 * scale.xyz, 1.0 - 0.5 * scale.xyz) + wrap.xyz;
        value = textureLod(lights, at, 0.0);
        if (value.a <= 1.0 / 256.0) return;
    }
    // Each level counts by its distance alone, however much of the cells is wall.
    float share = weight / value.a;
    light.rgb += share * value.rgb;
    side += share * textureLod(sides, at, 0.0);
    if (grid[8].w != grid[9].w) light.a += share * textureLod(steadies, at, 0.0).r;
    rest -= weight;
}
void readLightGrid(vec3 face, out vec4 light, out vec4 side)
{
    light = side = vec4(0.0);
    float rest = 1.0;
    readLevel(0, grid[10].w, face, nearLight, nearSides, nearSteady, light, side, rest);
    if (rest > 0.0) readLevel(4, grid[11].w, face, farLight, farSides, farSteady, light, side, rest);
    // Beyond the grid lies open country without lamps.
    side.a += rest;
}
float brightest(vec3 level) { return max(level.r, max(level.g, level.b)); }
float headroom(vec3 level) { return clamp((grid[10].x - brightest(level)) * grid[10].y, 0.0, 1.0); }

// Lamps fill up what the sky and the sun leave dark. sunlit includes the surface color, sun does not.
vec3 combineLight(vec3 base, vec3 sunlit, vec3 sun, vec3 n, float occlusion, vec4 stored, vec4 side)
{
    vec4 openSky = grid[8], indoor = grid[9];
    vec3 shade = mix(indoor.rgb, eyeAmbient.w * openSky.rgb, clamp(side.a, 0.0, 1.0)) * (occlusion * (0.84 + 0.16 * n.y));
    vec3 lit = base * shade + sunlit;
    float steady = clamp(stored.a / max(brightest(stored.rgb), 1e-6), 0.0, 1.0);
    float facing = 1.0 - grid[11].x * (min(1.0, length(side.xyz)) - max(0.0, dot(n, side.xyz)));
    vec3 lamp = stored.rgb * (facing * mix(openSky.w, indoor.w, steady));
    float peak = brightest(lamp) * grid[10].y;
    if (peak <= 0.0) return lit;
    // Overlapping lamps add up, then bend towards a level just below the ceiling.
    if (peak > 0.607843) {
        float soft = 1.0 - 0.392157 * exp((0.607843 - peak) * 2.55);
        lamp *= soft / peak;
        peak = soft;
    }
    vec3 own = shade + sun;
    float keep = 1.0 - grid[10].z * min(1.0, 1.275 * peak) * headroom(own);
    return lit * keep + base * lamp * (occlusion * headroom(own * keep));
}
#endif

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
#ifdef LIGHT_GRID
    vec3 face = n;
#endif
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
#ifndef SOLID
    if (alpha <= 0.0 || sampleColor.a * color.a < surface.z) discard;
    if (casting) {
        if (mode == 3u) discard;
        pixel = vec4(1.0);
        return;
    }
#endif
    vec3 base = mode == 3u ? color.rgb : color.rgb * sampleColor.rgb;
    vec3 ray = eyeAmbient.xyz - position;
    float dist = length(ray);
    vec2 factors = surface.xy * arm.gb;
    if (mode == 0u) {
        vec3 l = normalize(sunlight.xyz);
        float diffuse = max(0.0, dot(n, l));
        vec3 sun = vec3(0.0);
#ifdef LIGHT_GRID
        vec4 stored, side;
        // The back of a leaf reads above itself, because a wall may stand behind it.
        readLightGrid(dot(face, ray) < 0.0 ? vec3(0,1,0) : face, stored, side);
        // Without a view of the sky there is no sun, whatever the shadow map says. Thin walls let a sixteenth pass.
        float power = sunlight.w * clamp((side.a - 0.0625) * (16.0 / 3.0), 0.0, 1.0);
        vec3 bare = vec3(0.0);
#else
        float power = sunlight.w;
#endif
        // Skip the highlight and the shadow map on the side that faces away from the sun.
        if (diffuse * power > 0.0) {
            vec3 h = ray / max(dist, .00001) + l;
            float spec = pow(max(0.0, dot(n, h / max(length(h), .00001))), mix(96.0,4.0,factors.x));
            vec3 f0 = mix(vec3(.1), base, factors.y);
            vec3 direct = (base * (1.0 - .5 * factors.y) + f0 * spec * (1.0 - factors.x)) * diffuse;
            float seen = visibility(n);
            sun = direct * lightFog.xyz * power * seen;
#ifdef LIGHT_GRID
            bare = lightFog.xyz * (power * seen * diffuse);
#endif
        }
#ifdef LIGHT_GRID
        vec3 lit = combineLight(base, sun, bare, n, arm.r, stored, side);
#else
        vec3 lit = base * (eyeAmbient.w * arm.r) * (.84 + .16 * n.y) + sun;
#endif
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
