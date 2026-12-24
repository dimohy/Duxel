export const fullscreen = `out vec2 uv;
void main() {
    uv = vec2(gl_VertexID == 1 ? 2.0 : 0.0, gl_VertexID == 2 ? 2.0 : 0.0);
    gl_Position = vec4(uv*2.0-1.0,0.0,1.0);
}
`;

const composite = `uniform vec4 effects;
uniform float renderScale;
uniform sampler2D layer;
in vec2 uv;
out vec4 pixel;
const vec3 luma = vec3(.2126,.7152,.0722);
vec3 highlight(vec2 at) {
    vec3 c = texture(layer,at).rgb;
    return c * smoothstep(.65,1.0,dot(c,luma));
}
// Limit sharpening to the local range, including coverage at transparent edges.
vec4 reconstruct(vec2 p, vec4 c)
{
    if (renderScale <= 0.0 || renderScale >= 1.0) return c;
    vec2 stepUV = 1.0 / vec2(textureSize(layer, 0));
    vec4 a = texture(layer, p + vec2(stepUV.x, 0.0));
    vec4 b = texture(layer, p - vec2(stepUV.x, 0.0));
    vec4 d = texture(layer, p + vec2(0.0, stepUV.y));
    vec4 e = texture(layer, p - vec2(0.0, stepUV.y));
    vec4 lo = min(min(a, b), min(d, e)), hi = max(max(a, b), max(d, e));
    float contrast = max(dot(hi.rgb - lo.rgb, luma), hi.a - lo.a);
    float strength = (1.0 - renderScale) * (1.4 - smoothstep(.12, .65, contrast));
    vec4 value = clamp(c + strength * (c - .25 * (a + b + d + e)), min(lo, c), max(hi, c));
    return vec4(min(value.rgb, vec3(value.a)), value.a);
}
void main() {
    vec4 value = reconstruct(uv, texture(layer,uv));
    vec3 color = mix(vec3(dot(value.rgb,luma)),value.rgb,1.0+effects.y);
    color = clamp(color*exp2(effects.x),0.0,value.a);
    if(effects.w>0.0) {
        vec2 texel = 1.0/vec2(textureSize(layer,0));
        vec3 glow = vec3(0.0);
        for(int i=0;i<4;i++) {
            vec2 off = texel*vec2((i&1)==0 ? 1.0 : -1.0,(i&2)==0 ? 1.0 : -1.0);
            glow += highlight(uv+off*1.5)+highlight(uv+off*3.5)*.5;
        }
        color += glow * (effects.w/6.0);
    }
    vec2 center = uv*2.0-1.0;
    pixel = vec4(color*(1.0-effects.z*smoothstep(.18,1.75,dot(center,center))),value.a);
}
`;

export function sceneEffects(gl,link,ready,newTexture,allocates) {
    const post = link(fullscreen,composite);
    const light = gl.createFramebuffer(), scene = gl.createFramebuffer(), depth = gl.createRenderbuffer();
    const map = newTexture(gl.NEAREST), color = newTexture();
    let resolution = 0, width = 0, height = 0;
    const effects = new Float32Array(4);

    function check() {
        if (gl.checkFramebufferStatus(gl.FRAMEBUFFER)!==gl.FRAMEBUFFER_COMPLETE)
            throw new Error("The browser could not allocate the 3D effect surface.");
    }

    function shadows(size) {
        gl.bindFramebuffer(gl.FRAMEBUFFER,light);
        if (size !== resolution) {
            allocates();
            gl.bindTexture(gl.TEXTURE_2D,map);
            gl.texImage2D(gl.TEXTURE_2D,0,gl.DEPTH_COMPONENT24,size,size,0,gl.DEPTH_COMPONENT,gl.UNSIGNED_INT,null);
            gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.DEPTH_ATTACHMENT,gl.TEXTURE_2D,map,0);
            gl.drawBuffers([gl.NONE]);
            gl.readBuffer(gl.NONE);
            check();
            resolution = size;
        }
        gl.viewport(0,0,size,size);
        gl.disable(gl.SCISSOR_TEST);
        gl.clear(gl.DEPTH_BUFFER_BIT);
    }

    function start(w,h) {
        gl.bindFramebuffer(gl.FRAMEBUFFER,scene);
        if (width !== w || height !== h) {
            allocates();
            gl.bindTexture(gl.TEXTURE_2D,color);
            gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA8,w,h,0,gl.RGBA,gl.UNSIGNED_BYTE,null);
            gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,color,0);
            gl.bindRenderbuffer(gl.RENDERBUFFER,depth);
            gl.renderbufferStorage(gl.RENDERBUFFER,gl.DEPTH_COMPONENT24,w,h);
            gl.framebufferRenderbuffer(gl.FRAMEBUFFER,gl.DEPTH_ATTACHMENT,gl.RENDERBUFFER,depth);
            check();
            width = w; height = h;
        }
        gl.viewport(0,0,w,h);
        gl.disable(gl.SCISSOR_TEST);
        gl.clearColor(0,0,0,0);
        gl.clear(gl.COLOR_BUFFER_BIT|gl.DEPTH_BUFFER_BIT);
        gl.scissor(0,0,w,h);
        gl.enable(gl.SCISSOR_TEST);
    }

    function finish(scale) {
        gl.disable(gl.DEPTH_TEST);
        gl.bindTexture(gl.TEXTURE_2D,color);
        gl.useProgram(ready(post).id);
        gl.bindVertexArray(post.vao);
        gl.uniform4fv(post.effects,effects);
        gl.uniform1f(post.renderScale,scale);
        gl.drawArrays(gl.TRIANGLES,0,3);
    }

    function dispose() {
        gl.deleteTexture(map);
        gl.deleteTexture(color);
        gl.deleteFramebuffer(light);
        gl.deleteFramebuffer(scene);
        gl.deleteRenderbuffer(depth);
    }
    return { shadows, start, finish, dispose, map, effects };
}
