// Matches mesh_water.glsl. Both stages sample the same wave field.
const water = `// Five bands of travelling waves. The horizontal components of the
// unnormalised normal are -d(height)/d(x,z). Each band wraps at 32 m.
vec3 waterWave(vec2 metres, float phase, vec4 weight, float micro, out vec2 swell)
{
    vec2 p = fract(metres / 32.0);
    phase = fract(phase);
    vec3 ax = vec3(5, -8, 3), az = vec3(2, 3, 9);
    vec3 bx = vec3(15, 21, 12), bz = vec3(-4, 6, 16);
    vec3 cx = vec3(33, -39, 23), cz = vec3(3, 13, -22);
    vec3 dx = vec3(53, 60, 85), dz = vec3(-7, 20, -26);
    vec3 ex = vec3(153, 205, -243), ez = vec3(49, -86, 33);
    vec3 a = 6.2831853 * (p.x*ax + p.y*az + phase*vec3(-15, 19, -20));
    vec3 b = 6.2831853 * (p.x*bx + p.y*bz + phase*vec3(-27, -31, -30));
    vec3 c = 6.2831853 * (p.x*cx + p.y*cz + phase*vec3(-38, 43, -38));
    vec3 d = 6.2831853 * (p.x*dx + p.y*dz + phase*vec3(-50, -55, -65));
    vec3 e = 6.2831853 * (p.x*ex + p.y*ez + phase*vec3(-86, -103, 110));
    // Modulate short crests with longer waves and differentiate through the modulation.
    b += 1.1*sin(a.zxy);
    c += 1.5*sin(a.yzx);
    d += 1.3*sin(b.yzx);
    e += 1.8*sin(c.zxy) + 1.4*sin(b.yzx);
    vec3 aa = vec3(.040, -.025, -.015) * weight.x;
    vec3 ab = vec3(.022, -.0135, .009) * weight.y;
    vec3 ac = vec3(.007, .006, -.005) * weight.z;
    vec3 ad = vec3(.0037, -.0029, .0018) * weight.w;
    vec3 ae = vec3(.00105, -.00082, .00056) * micro;
    float height = dot(cos(a),aa) + dot(cos(b),ab) + dot(cos(c),ac) + dot(cos(d),ad) + dot(cos(e),ae);
    vec3 sa = sin(a)*aa, sb = sin(b)*ab, sc = sin(c)*ac, sd = sin(d)*ad;
    vec3 se = sin(e)*ae;
    // Differentiate the two longest bands before the shorter crests feed back into them.
    vec3 broad = sa + cos(a)*(1.1*sb.yzx);
    swell = vec2(dot(broad,ax)+dot(sb,bx),dot(broad,az)+dot(sb,bz)) * (6.2831853/32.0);
    sc += 1.8*cos(c)*se.yzx;
    sb += cos(b)*(1.3*sd.zxy + 1.4*se.zxy);
    sa += cos(a)*(1.1*sb.yzx + 1.5*sc.zxy);
    return vec3(vec2(dot(sa,ax)+dot(sb,bx)+dot(sc,cx)+dot(sd,dx)+dot(se,ex),
                     dot(sa,az)+dot(sb,bz)+dot(sc,cz)+dot(sd,dz)+dot(se,ez)) * (6.2831853/32.0), height);
}

vec3 waterWave(vec2 metres, float phase, vec4 weight, float micro)
{
    vec2 swell;
    return waterWave(metres, phase, weight, micro, swell);
}

// Intersect a flat patch with the swell once. Steep, short waves only
// perturb the normal, so looking along the surface cannot fold the image.
vec2 waterHit(vec2 metres, float phase, float scale, vec3 v)
{
    vec2 p = fract(metres / 32.0);
    vec3 a = 6.2831853 * (p.x*vec3(5,-8,3) + p.y*vec3(2,3,9) + fract(phase)*vec3(-15,19,-20));
    float height = dot(cos(a),vec3(.040,-.025,-.015))*scale;
    return metres + v.xz * (height/max(v.y,0.32));
}
`;

// System.Numerics stores row-vector matrices. Reading their memory as column matrices
// transposes them once, including world, camera and joint transforms.
export const meshVertex = `${water}
layout(location=0) in vec3 vertex;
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
    // The last number holds the mode and eight times the first joint of the batch.
    vec4 material = texelFetch(instances,at+ivec2(5,0),0);
    int code = int(material.w);
    uint shader = uint(code & 7);
    mat4 model = world;
    if (dot(weights,vec4(1.0)) > 0.0) {
        int first = firstBone + (code >> 3);
        mat4 skin = mat4(0.0);
        for (int i=0;i<4;i++) if (weights[i] > 0.0) skin += weights[i] * bone(first + int(joints[i]));
        model = world * skin;
    }
    vec4 p = model * vec4(vertex, 1.0);
    if (shader == 6u) {
        float scale = 1.14*sqrt(material.x)*clamp(uv.y,0.0,1.0);
        p.y += waterWave(p.xz,material.y,vec4(scale),scale).z;
    }
    gl_Position = camera * p;
    gl_Position.xy = gl_Position.xy * projectionMap.xy + projectionMap.zw * gl_Position.w;
    gl_Position.z = gl_Position.z * 2.0 - gl_Position.w;
    position = p.xyz;
    normal = vec3(0.0,1.0,0.0);
    if (shader == 0u || shader == 2u || shader >= 6u) {
        mat3 m = mat3(model);
        mat3 cofactors = mat3(cross(m[1],m[2]),cross(m[2],m[0]),cross(m[0],m[1]));
        vec3 n = cofactors * face;
        if (dot(n,n) > 1e-18) normal = normalize(n) * (dot(m[0],cofactors[0]) < 0.0 ? -1.0 : 1.0);
    }
    surface = material.xyz;
    mode = shader;
    texcoord = uv;
    color = shader >= 3u ? tint : tint * vertexColor;
}
`;

export const meshFragment = `${water}
uniform mat4 camera;
in vec2 texcoord;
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
float sunExposure(float sky)
{
    // A thin wall's 1/16 rounds up to 8/127 in the SNORM sky channel.
    const float closed = 8.0 / 127.0;
    return clamp((sky - closed) / (0.25 - closed), 0.0, 1.0);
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
    float alpha = opacity * (mode >= 3u ? color.a : 1.0);
#ifndef SOLID
    if (alpha <= 0.0 || (mode >= 5u ? 1.0 : sampleColor.a) * color.a < surface.z) discard;
    if (casting) {
        if (mode >= 3u) discard;
        pixel = vec4(1.0);
        return;
    }
#endif
    vec3 base = mode >= 3u ? color.rgb : color.rgb * sampleColor.rgb;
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
        float power = sunlight.w * sunExposure(side.a);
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
    else if (mode >= 4u && ray.y > 0.0)
    {
        vec3 v = ray / max(dist, 1e-5);
        vec3 light = normalize(sunlight.xyz);
        float flash = 0.0;
        vec2 offset = vec2(0.0);
        float rim = 1.0 - min(v.y, 1.0);
        vec3 wave = vec3(0.0);
        vec2 ripples = vec2(0.0);
        vec3 normalWave = vec3(0,1,0);
        float amplitude = mode == 6u ? clamp(texcoord.y,0.0,1.0) : 1.0;
        float energy = surface.x * amplitude;
        if (energy > 0.0 || mode >= 6u)
        {
            // Fade only unresolved wavelengths. Keep their slope variance in the sun lobe.
            float footprint = dist / max(v.y, 0.08);
            vec4 bands = (1.0 - smoothstep(vec4(510,260,150,50),vec4(1200,820,510,205),vec4(footprint)))
                * (1.0 - smoothstep(82.0,150.0,dist));
            float scale = 1.14*sqrt(surface.x)*amplitude;
            vec2 metres = mode == 4u || mode == 7u ? texcoord : position.xz;
            float micro = 1.0 - smoothstep(9.0,56.0,footprint);
            if (bands.x > 0.0 && scale > 0.0)
            {
                if (mode != 6u) metres = waterHit(metres, surface.y, bands.x*scale, v);
                vec2 swell;
                wave = waterWave(metres, surface.y, bands*scale, micro*scale, swell);
                ripples = wave.xy - swell;
            }
            if (mode >= 6u && abs(n.y) > .0001)
            {
                wave.xy += n.xz / n.y;
                energy = max(energy,min(1.0,64.0*dot(n.xz,n.xz)));
            }
            normalWave = normalize(vec3(wave.x,1.0,wave.y));
            rim = mix(rim,1.0 - clamp(dot(v,normalWave),0.0,1.0),0.81);
            if (mode == 5u) offset = wave.xy*0.052 + v.xz * (wave.z*0.015);
            vec3 h = v + light;
            vec2 aim = h.xz / max(h.y, 1e-4);
            if (light.y > 0.0 && sunlight.w > 0.0 && dot(aim,aim) < 0.36)
            {
                vec2 delta = aim - wave.xy;
                float error2 = dot(delta,delta) + 2.1*delta.y*delta.y;
                float variance = surface.x * dot(vec4(1.0)-bands*bands,vec4(.0028,.0058,.0041,.0031));
                variance += surface.x * .0015 * (1.0 - micro*micro);
                float width = 1.0 / (.00028 + variance);
                float glow = 1.0 / (.014 + variance);
                flash = (16.0*.00028*width)*exp2(-width*error2) + (0.65*.014*glow)*exp2(-glow*error2);
                flash *= energy * (0.78 + 3.6*rim*rim) * min(sunlight.w,1.4);
            }
        }
        float sky = any(notEqual(haze.rgb, vec3(0.0))) ? 0.62*rim*rim*rim*rim*rim : 0.0;
        float exposure = 1.0;
        float nearby = mode != 6u && any(notEqual(haze.rgb,vec3(0.0)))
            ? 1.0 - smoothstep(9.0,30.0,dist) : 0.0;
        float relief = 0.0;
        if (mode == 7u && light.y > 0.0 && sunlight.w > 0.0)
        {
            vec3 tilt = (n.y < 0.0 ? -n : n) - vec3(0,1,0);
            float incidence = dot(tilt,light - 0.5*v);
            float steep = dot(n.xz,n.xz);
            relief = (.34*incidence*inversesqrt(.04 + incidence*incidence)
                + .14*steep/(.06+steep)) * min(1.0,sunlight.w*2.0);
        }
#ifdef LIGHT_GRID
        if (flash > 0.001 || sky > 0.001 || nearby > 0.0 || relief != 0.0)
        {
            vec4 stored, side;
            readLightGrid(vec3(0, 1, 0), stored, side);
            exposure = sunExposure(side.a);
            sky *= clamp(side.a, 0.0, 1.0);
            nearby *= smoothstep(.03,.4,side.a);
        }
#endif
        if (sky > 0.001) base = mix(base, haze.rgb, sky);
        if (mode == 5u)
        {
            vec4 reflection = textureLod(image, clamp(texcoord + offset, 0.0, 1.0), 0.0);
            base += (reflection.rgb - base*reflection.a) * (0.42 + 0.48*rim);
        }
        if (exposure > 0.0 && (flash > 0.001 || nearby > 0.0 || relief != 0.0))
            exposure *= visibility(vec3(0, 1, 0));
        if (nearby > 0.0)
        {
            float facing = 2.0*v.y*light.y - dot(v,light);
            float direct = smoothstep(.12,.38,sunlight.w) * smoothstep(.36,.74,facing) * exposure;
            // Soften only the daytime sky response. Keep the sun, swell and wake intact.
            float day = smoothstep(.20,.48,dot(haze.rgb,vec3(.2126,.7152,.0722)));
            vec2 slope = wave.xy - (.20*day)*ripples;
            vec3 skyNormal = normalize(vec3(slope.x,1.0,slope.y));
            float shape = v.y - dot(v,skyNormal) + .58*wave.z;
            float change = .25*nearby*(1.0-direct)*shape*inversesqrt(.0169 + shape*shape);
            base = max(vec3(0),base + mix(base,haze.rgb,.42)*change);
        }
        if (relief != 0.0 && exposure > 0.0)
        {
            vec3 scatter = lightFog.xyz * vec3(.55,.88,.93);
            base += (scatter * max(0.0,relief) + base * (1.7*min(0.0,relief))) * exposure;
        }
        if (flash > 0.001 && exposure > 0.0)
        {
            float highlight = 2.0*(1.0 - exp2(-0.82*flash));
            base += lightFog.xyz * (highlight * exposure);
        }
        if (mode == 6u && texcoord.x > 0.0 && color.a < 1.0)
        {
            // Snell's law for air to water. The source sees the same submerged
            // scene from this camera. Never feed back the current attachment.
            vec3 through = refract(-v,normalWave,0.75);
            float travel = max(texcoord.x + wave.z,0.0) / max(-through.y,0.1);
            vec4 hit = camera * vec4(position + through*travel,1.0);
            if (hit.w > 0.0 && all(lessThanEqual(abs(hit.xy),vec2(hit.w))))
            {
                vec2 sampleUV = hit.xy / hit.w * vec2(0.5,-0.5) + 0.5;
                vec4 bed = textureLod(image, sampleUV, 0.0);
                bed *= smoothstep(0.0,0.125,1.0 - max(abs(hit.x),abs(hit.y)) / hit.w);
                float cover = mix(bed.a,1.0,color.a);
                base = mix(bed.rgb,base,color.a) / max(cover,1e-5);
                alpha = opacity * cover;
            }
        }
    }
    float fog = max(dist - haze.w, 0.0) * lightFog.w;
    base = mix(haze.rgb,base,exp2(-fog*fog));
    pixel = vec4(base * alpha, alpha);
}
`;
