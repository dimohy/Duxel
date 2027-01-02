// Lamp light, room light and visible sky in cells around the viewer. Keep in sync with UiLightGrid.Sample
// and UiOffscreenSurface.Combine, and with mesh-shaders.js and gpu-mesh.js of the browser.
// The bindless array of the 2D textures also holds the volumes.
layout(set = 0, binding = 0) uniform sampler3D volumes[];
const float smallestOpenness = 1.0 / 256.0;

// Returns the light with its steady part, and the direction towards it with the visible sky.
void readLightGrid(vec3 position, vec3 face, out vec4 light, out vec4 side)
{
    vec4 limits = pc.view.limits;
    vec2 fade = vec2(pc.view.room.w, limits.w);
    bool steady = pc.view.openSky.w != pc.view.indoor.w;
    light = vec4(0.0);
    side = vec4(0.0);
    float rest = 1.0;
    for (int level = 0; level < 2 && rest > 0.0; ++level)
    {
        vec4 offset = pc.view.cells[level * 4];
        vec4 inverse = pc.view.cells[level * 4 + 1];
        vec4 wrap = pc.view.cells[level * 4 + 2];
        vec4 middle = pc.view.cells[level * 4 + 3];
        // Read a little in front of the surface, so that the cells of its own wall do not darken it.
        vec3 cell = position * offset.w + offset.xyz;
        vec3 front = cell + face * limits.y;
        vec3 edge = (vec3(inverse.w, wrap.w, middle.w) - abs(front - middle.xyz)) * fade[level];
        float weight = rest * clamp(min(edge.x, min(edge.y, edge.z)), 0.0, 1.0);
        if (weight <= 0.0) continue;
        uvec4 slots = level == 0 ? pc.view.nearSlots : pc.view.farSlots;
        vec3 at = front * inverse.xyz + wrap.xyz;
        vec4 value = textureLod(volumes[slots.x], at, 0.0);
        if (value.a <= smallestOpenness)
        {
            // The normal of a leaf can point into a wall. Then the surface itself lies in the open.
            at = clamp(cell * inverse.xyz, 0.5 * inverse.xyz, 1.0 - 0.5 * inverse.xyz) + wrap.xyz;
            value = textureLod(volumes[slots.x], at, 0.0);
            if (value.a <= smallestOpenness) continue;
        }
        // Each level counts by its distance alone, however much of the cells is wall.
        float share = weight / value.a;
        light.rgb += share * value.rgb;
        side += share * textureLod(volumes[slots.y], at, 0.0);
        if (steady) light.a += share * textureLod(volumes[slots.z], at, 0.0).r;
        rest -= weight;
    }
    // Beyond the grid lies open country without lamps.
    side.a += rest;
}

float sunExposure(float sky)
{
    // A thin wall's 1/16 rounds up to 8/127 in the SNORM sky channel.
    const float closed = 8.0 / 127.0;
    return clamp((sky - closed) / (0.25 - closed), 0.0, 1.0);
}

float brightest(vec3 level)
{
    return max(level.r, max(level.g, level.b));
}

float headroom(vec3 level)
{
    return clamp((pc.view.room.x - brightest(level)) * pc.view.room.y, 0.0, 1.0);
}

// Lamps fill up what the sky and the sun leave dark. sunlit includes the surface color, sun does not.
vec3 combineLight(vec3 base, vec3 sunlit, vec3 sun, vec3 n, float occlusion, vec4 stored, vec4 side)
{
    vec4 openSky = pc.view.openSky;
    vec4 indoor = pc.view.indoor;
    vec3 shade = mix(indoor.rgb, pc.view.eyeAmbient.w * openSky.rgb, clamp(side.a, 0.0, 1.0)) * (occlusion * (0.84 + 0.16 * n.y));
    vec3 lit = base * shade + sunlit;
    float steady = clamp(stored.a / max(brightest(stored.rgb), 1e-6), 0.0, 1.0);
    float facing = 1.0 - pc.view.limits.x * (min(1.0, length(side.xyz)) - max(0.0, dot(n, side.xyz)));
    vec3 lamp = stored.rgb * (facing * mix(openSky.w, indoor.w, steady));
    float peak = brightest(lamp) * pc.view.room.y;
    if (peak <= 0.0) return lit;
    // Overlapping lamps add up, then bend towards a level just below the ceiling.
    if (peak > 0.607843)
    {
        float soft = 1.0 - 0.392157 * exp((0.607843 - peak) * 2.55);
        lamp *= soft / peak;
        peak = soft;
    }
    vec3 own = shade + sun;
    float keep = 1.0 - pc.view.room.z * min(1.0, 1.275 * peak) * headroom(own);
    return lit * keep + base * lamp * (occlusion * headroom(own * keep));
}
