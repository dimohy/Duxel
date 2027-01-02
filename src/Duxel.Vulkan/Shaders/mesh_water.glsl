// Five bands of travelling waves. The horizontal components of the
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
