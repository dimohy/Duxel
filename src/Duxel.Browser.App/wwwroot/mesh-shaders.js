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

void main() {
    vec4 sampleColor = texture(image, texcoord);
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
    vec3 n = normalize(normal);
    if (mode == 0u) {
        vec3 l = normalize(sunlight.xyz);
        float diffuse = max(0.0, dot(n, l));
        vec3 h = ray / max(dist, .00001) + l;
        float spec = pow(max(0.0, dot(n, h / max(length(h), .00001))), mix(96.0,4.0,surface.x));
        vec3 f0 = mix(vec3(.1), base, surface.y);
        vec3 direct = (base * (1.0 - .5 * surface.y) + f0 * spec * (1.0 - surface.x)) * diffuse;
        vec3 lit = base * eyeAmbient.w * (.84 + .16 * n.y) + direct * lightFog.xyz * sunlight.w * visibility(n);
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
