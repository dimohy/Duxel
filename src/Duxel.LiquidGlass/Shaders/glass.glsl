float roundBox(vec2 p, vec2 halfSize, float radius) {
    vec2 q = abs(p) - halfSize + radius;
    return length(max(q,0.0)) + min(max(q.x,q.y),0.0) - radius;
}

// Bezel model adapted from Glisse (MIT, see ThirdParty/Glisse-LICENSE.txt)
// and Liquid Glass. The rounder sampling field avoids a sharp diagonal
// where the width of the refracting band exceeds the corner radius.
vec2 fieldNormal(vec2 p, vec2 size, float width, float e) {
    float radius = min(min(size.x,size.y),max(width,P(5).x));
    float dist = roundBox(p,size,radius);
    return normalize(vec2(roundBox(p+vec2(e,0.0),size,radius),
        roundBox(p+vec2(0.0,e),size,radius))-dist+1e-6);
}

vec3 readBezel(vec2 at, vec2 spread, float sigma, float pixels) {
    float extent = length(spread)*pixels;
    if (extent<0.2) return frost(at,sigma);
    if (sigma>0.0) {
        vec2 offset = spread*(7.0/9.0);
        return vec3(frost(at+offset,sigma).r,frost(at,sigma).g,frost(at-offset,sigma).b);
    }
    float level = min(P(2).w,log2(max(1.0,extent/3.0)));
    // The seven taps form three overlapping triangular channel weights.
    vec2 stepSize = spread/3.0;
    vec3 a = frostTap(at+stepSize,level);
    vec3 b = frostTap(at+2.0*stepSize,level);
    vec3 c = frostTap(at-stepSize,level);
    vec3 d = frostTap(at-2.0*stepSize,level);
    return vec3((a.r+2.0*b.r+3.0*frostTap(at+spread,level).r)/6.0,
        (b.g+d.g+2.0*(a.g+c.g)+3.0*frostTap(at,level).g)/9.0,
        (c.b+2.0*d.b+3.0*frostTap(at-spread,level).b)/6.0);
}

float unite(float a, float b, float softness) {
    float k = max(softness,0.001);
    float t = clamp(0.5+0.5*(a-b)/k,0.0,1.0);
    return mix(a,b,t)-k*t*(1.0-t);
}

float ownShape(vec2 p) {
    vec4 r = P(5);
    float radius = p.x < 0.0 ? (p.y < 0.0 ? r.x : r.w) : (p.y < 0.0 ? r.y : r.z);
    float d = roundBox(p,P(4).zw,radius);
    if (P(8).z>0.0) {
        // A separated panel draws a neck at its anchor, thinning as it pulls away.
        float k = P(9).y;
        if (P(9).w!=0.0) {
            float reach = ((P(9).w>0.0 ? p.x : p.y)-P(9).z)/abs(P(9).w);
            k *= exp(0.2 - sqrt(reach*reach + 0.04));
        }
        d = unite(d,roundBox(p-P(8).xy,P(8).zw,P(9).x),k);
    }
    for (int i=0; i<4; ++i) {
        if (float(i)>=P(7).w) break;
        vec4 drop = P(10+i);
        d = unite(d, length(p-drop.xy)-drop.z,drop.w);
    }
    return d;
}

// One pair is encoded as a relative box, optical data, and the adjacent tint.
// The sign of the softness identifies which lens is painted first.
float neighbor(int i, vec2 p) {
    vec4 rect = P(24+3*i);
    return roundBox(p-rect.xy,rect.zw,P(25+3*i).x);
}
float shape(vec2 p) {
    float d = ownShape(p);
    for (int i=0; i<4; ++i) {
        if (float(i)>=P(23).y) break;
        d = unite(d,neighbor(i,p),abs(P(25+3*i).y));
    }
    return d;
}

float dimLight(float loss) { return pow(max(0.0,1.0-loss),1.0/2.2); }
float square(float value) { return value*value; }

// Page lean and release. Only the clipped reach of the impulse is copied.
vec4 gatherPage(vec2 p) {
    vec4 fixedArea = P(8);
    if (fixedArea.z>0.0 && roundBox(p-fixedArea.xy,fixedArea.zw,min(fixedArea.z,fixedArea.w))<0.0) {
        if (P(9).x<=0.0) return vec4(0.0);
        vec2 from=p-fixedArea.xy;
        vec2 inward=from*(1.0+0.16*P(9).x);
        bool outside=roundBox(inward,fixedArea.zw,min(fixedArea.z,fixedArea.w))>0.0;
        // The outer pixels now contain the surrounding page, not a copy of the old silhouette.
        vec2 at=fixedArea.xy+inward;
        return vec4(readPage(at)*(outside ? 1.0-P(9).y : 1.0),1.0);
    }
    float dist = length(p);
    float span = max(1.0,P(4).w);
    float reach = P(5).w;
    float weight = 1.0-smoothstep(0.6*reach,reach,dist);
    float dusk=P(9).y*smoothstep(0.1*span,reach,dist);
    if (weight<=0.0) return vec4(0.0,0.0,0.0,dusk);
    vec2 dir = p/max(dist,0.001);
    float scale = clamp(span/600.0,0.25,1.0);
    float roll = exp(-dist/(P(7).y*span));
    float u = (dist-P(5).y)*2.0*sqrt(P(7).w)/reach;
    float crest = exp(-square(u));
    float trough = exp(-square((u+2.6)/1.4));
    float ring = P(5).z*scale;
    vec2 offset = p*(P(5).x*P(7).x*roll)-dir*(crest*P(6).y-trough*P(6).z)*ring;
    float haze = P(6).x*scale*roll*roll*smoothstep(48.0,48.0+span*0.22,dist);
    haze += P(6).w*ring*exp(-square((u*0.5+0.2)/0.9));
    float a = smoothstep(0.2,1.2,(length(offset)+haze)*weight);
    if (a<=0.0) return vec4(0.0,0.0,0.0,dusk);
    vec2 at = p+offset*weight;
    vec3 color = frost(at,haze*weight);
    vec2 split = dir*crest*ring*P(7).z*weight;
    if (dot(split,split)>0.09) {
        color.r = frost(at+split,haze*weight).r;
        color.b = frost(at-split,haze*weight).b;
    }
    return vec4(color*a*(1.0-dusk),a+dusk*(1.0-a));
}

// Mirror an outward strip at the rim, relative to what is underneath the lens.
// Reuse the filtered page so a mirror never needs its own capture or a second render.
vec3 mirrorPatch(vec2 p, vec2 across, float level) {
    return 0.4*frostTap(p,level)+0.3*(frostTap(p+across,level)+frostTap(p-across,level));
}
vec3 mirrorRim(vec3 glass, vec2 p, vec2 dir, float d, float radius, float rim, float size, float clear) {
    vec4 surface = P(22);
    float reach = surface.w;
    if (reach<=0.0 || clear<=0.0) return glass;
    float into = clamp(-d/(0.58*max(1.0,min(radius,reach))),0.0,1.0);
    if (into>=1.0) return glass;
    float look = reach*(1.0-into);
    float level = clamp(log2(max(1.0,reach*0.25*min(P(0).z,P(0).w))),0.0,P(2).w);
    vec2 rimAt = p-dir*d;
    vec2 across = vec2(-dir.y,dir.x)*reach*0.7;
    vec3 seen=vec3(0.0),under=vec3(0.0);
    for (int i=0;i<3;++i) {
        float ahead = look*(0.4+0.3*float(i));
        float weight = i==0 ? 0.25 : (i==1 ? 0.35 : 0.4);
        seen += weight*mirrorPatch(rimAt+dir*ahead,across,level);
        under += weight*mirrorPatch(rimAt-dir*min(ahead,radius),across,level);
    }
    vec3 delta = abs(under-surface.rgb);
    under = mix(surface.rgb,under,smoothstep(0.08,0.24,max(max(delta.r,delta.g),delta.b)));
    vec3 difference = (seen-under)*1.8;
    float amount = max(max(abs(difference.r),abs(difference.g)),abs(difference.b));
    vec3 hue = difference/max(amount,0.0001);
    float band = (1.0-into)*0.7*smoothstep(0.0,size*1.8,-d);
    float strength = clear*max(rim,band)*amount;
    glass *= 1.0-max(-hue,vec3(0.0))*strength*0.65;
    return glass+max(clamp(under+hue,0.0,1.0)-glass,vec3(0.0))*strength;
}

// The notification header has no solid backdrop. Combine the four progressively
// masked blurs by adding their variances, so they require a single filtered copy.
vec4 toastHead(vec2 p) {
    float x = min(p.x,P(4).w-p.x);
    float y = min(p.y,P(5).x-p.y);
    vec2 progress = 4.0*vec2(x/143.0,p.y/120.0);
    float variance = 0.0;
    for (int i=0;i<4;++i) {
        vec2 mask = clamp(progress-vec2(float(i)),vec2(0.0),vec2(1.0));
        variance += float((i+1)*(i+1))*mask.x*mask.y;
    }
    float sigma = P(5).y*sqrt(variance/30.0);
    float alpha = P(5).z*smoothstep(0.0,20.0,y)*smoothstep(0.0,0.9,sigma);
    return vec4(frost(p,sigma)*alpha,alpha);
}

// Glass push buttons use a short bevel. Measure the reflection inward from
// the nearest horizontal and vertical edges so enlarging the title never
// stretches a corner. Stops are in a 24-point optical design space. The
// intensity is an offset in sRGB code values on top of the live backdrop.
float commandReflection(vec2 inset, bool lower, bool dark, float d, float side) {
    float u = inset.x, v = inset.y;
    // The broad highlight, grazing reflection and narrow specular lip
    // have different falloffs. They converge along the curved corner.
    vec4 face, tail, wall, lip;
    float tilt;
    if (dark) {
        face = lower ? vec4(8.635,5.747,3.614,1.6) : vec4(9.395,6.079,3.932,1.6);
        tail = lower ? vec4(1.149,0.4,4.163,8.52) : vec4(-0.058,0.094,4.094,9.985);
        wall = lower ? vec4(3.34,0.147,0.101,0.396) : vec4(4.37,1.115,0.631,0.402);
        lip = lower ? vec4(-8.575,29.965,1.177,9.762) : vec4(-10.857,29.205,0.995,9.486);
        tilt = lower ? 1.307 : 1.739;
    } else {
        face = lower ? vec4(3.948,4.414,3.741,3.221) : vec4(3.644,3.672,1.899,1.002);
        tail = lower ? vec4(2.189,0.4,0.391,13.621) : vec4(0.202,-0.02,4.671,9.908);
        wall = lower ? vec4(0.923,-0.67,-0.685,0.453) : vec4(3.72,2.617,0.502,0.404);
        lip = lower ? vec4(0.273,2.469,3.928,7.154) : vec4(-0.241,2.065,3.652,8.258);
        tilt = lower ? 0.932 : -0.132;
    }
    vec4 a = clamp((vec4(v)-vec4(1.5,2.5,3.5,6.5))/vec4(1.0,1.0,3.0,1.25),0.0,1.0);
    float center = face.x + dot(a,vec4(face.yzw,tail.x)-face)
        + (tail.y-tail.x)*clamp((v-7.75)/3.75,0.0,1.0);
    vec3 b = clamp((vec3(v)-vec3(1.5,3.5,7.5))/vec3(2.0,4.0,4.0),0.0,1.0);
    float rim = wall.x + dot(b,wall.yzw-wall.xyz);
    float along = smoothstep(tail.z,tail.w,u+tilt*smoothstep(1.5,6.5,v));
    float light = mix(rim,center,along)
        + mix(lip.x,lip.y,smoothstep(lip.z,lip.w,u))*(1.0-smoothstep(0.5,1.5,v));
    // Curvature rolls the reflection off towards the side wall.
    vec4 edge = dark ? vec4(-1.193,1.74,0.16,-0.36) : vec4(-0.141,0.302,0.119,-0.157);
    float normal = dark ? mix(0.864,-2.137,side) : mix(2.809,-3.238,side);
    light += normal*max(0.0,1.0-4.0*d)*max(0.0,d+0.5);
    float front = 1.0-smoothstep(1.5,3.5,v);
    float back = smoothstep(2.0,4.0,v)*(1.0-smoothstep(4.0,7.0,v));
    light += edge.x*front*(1.0-smoothstep(1.5,4.0,u)) + edge.y*back*(1.0-smoothstep(0.0,3.3,u));
    light += edge.z*(1.0-smoothstep(1.0,4.0,v))*(1.0-smoothstep(3.0,6.0,u))
        * (1.0-smoothstep(-0.7,-0.25,d));
    light += edge.w*smoothstep(4.9,6.4,v)*(1.0-smoothstep(6.4,7.7,v))*(1.0-smoothstep(2.4,6.0,u));
    return light / 255.0;
}

void main() {
    vec2 px = gl_FragCoord.xy;
#ifdef GL_ES
    px.y = P(0).y-px.y;
#endif
    vec2 p = (px-P(1).xy)/P(0).zw-P(4).xy;
    if (P(4).z == -2.0) {
        outputColor = toastHead(p);
        return;
    }
    if (P(4).z == -1.0) {
        outputColor = gatherPage(p);
        return;
    }
    vec2 halfSize = P(4).zw;
    vec2 n = p/halfSize;
    float unit = P(7).x;
    float aa = 1.0 / min(P(0).z,P(0).w);
    float mine = ownShape(p);
    float d = mine;
    float cover = 1.0, share = 1.0, nearbyGlow = 0.0;
    float bevel = P(14).x;
    vec4 tint = P(6);
    if (P(23).y>0.0) {
        float total = 1.0, colors = 1.0;
        bool clearBody = tint.w<1.0;
        for (int i=0; i<4; ++i) {
            if (float(i)>=P(23).y) break;
            float other = neighbor(i,p);
            vec4 peer = P(25+3*i);
            float k = abs(peer.y);
            d = unite(d,other,k);
            float side = mine-other;
            share = min(share,clamp(0.5-side/(4.0*aa),0.0,1.0));
            cover *= peer.y>0.0 ? step(side,4.0+2.0*aa) : 1.0-smoothstep(-4.0,4.0,side);
            float t = clamp(0.5+side/k,0.0,1.0);
            float w = t/max(1.0-t,0.0001);
            total += w;
            bevel += w*peer.z;
            vec4 pigment = P(26+3*i);
            if (clearBody!=(pigment.w<1.0)) {
                t = clearBody ? min(1.0,2.0*t) : 0.0;
                w = t/max(1.0-t,0.0001);
            }
            tint += w*pigment;
            colors += w;
            nearbyGlow += peer.w*exp(-max(0.0,-side)/max(halfSize.y,0.5));
        }
        tint /= colors;
        bevel /= total;
    }
    float mask = 1.0 - smoothstep(-aa,aa,d);
    vec4 shadow = P(15);
    // Negative selects a command bezel. Its highlights follow the top
    // and bottom faces, while a dark keyline separates the sides.
    bool command = shadow.w < 0.0;
    // When the display can composite ink, the last transparent coat is
    // applied above the shader. Retain the refraction and reflection here.
    float coat = clamp(-1.0-shadow.w,0.0,0.75);
    float vertical = 0.08 + smoothstep(-0.1,0.9,n.y)*0.92;
    float fall = mix(smoothstep(-4.0*unit,14.0*unit,d),1.0,max(0.0,shadow.w));
    float shade = 0.0;
    if (shadow.x>0.0 && fall>0.0) {
        float contact = shape(p-vec2(0.0,shadow.z));
        float ambient = shape(p-vec2(0.0,shadow.z*1.6));
        shade = min(0.85,shadow.x*vertical*fall*(2.0-smoothstep(-6.0*unit,shadow.y,contact)
            -smoothstep(-10.0*unit,1.5*shadow.y,ambient)));
    }
    // Optical attenuation is linear. Blend the equivalent black over the
    // encoded backdrop for every lens, including buttons and their droplets.
    vec4 outside = vec4(0.0,0.0,0.0,1.0-pow(1.0-shade,1.0/2.2));
    vec2 inset = (halfSize-abs(p))*(12.0/halfSize.y);
    float side = 0.0;
    float edgeDistance = d/aa;
    // A depressed key grows about four percent around the contact point.
    // Keep the separation of shadow and lip continuous with its scale.
    float lift = clamp((halfSize.y / max(60.0*unit,0.001)-1.0)*25.0,0.0,1.0);
    if (command) {
        bool dark = tint.r>0.5;
        vec2 curve = max(vec2(0.0),vec2(6.0)-inset);
        side = curve.x/max(0.001,length(curve));
        float diagonal = 4.0*side*(1.0-side);
        vec4 profile = dark ? vec4(1.2822,0.4458,0.5639,0.0637) : vec4(1.2008,0.0115,0.1043,0.105);
        float distanceToEdge = edgeDistance-profile.y+profile.z*side-profile.w*diagonal;
        mask = clamp(0.5-distanceToEdge*profile.x,0.0,1.0);
        mask -= (dark ? 0.6351 : 0.2286)*mask*(1.0-mask)*(2.0*mask-1.0);
        float y = clamp(inset.y/12.0,0.0,1.0);
        float wall = y*(2.0-y);
        float alpha = dark ? 0.1062+0.0985*wall : 0.0968+0.0874*wall;
        if (p.y>0.0) alpha += dark ? 0.0079 : 0.0107;
        // The blurred keyline is reconstructed from half-resolution
        // samples. Resolve its phase on the physical (not local) pixel
        // grid, fading this subpixel correction at higher densities.
        vec2 phase = (fract(0.5*px)-0.5)*sign(p)*4.0;
        float band = smoothstep(0.04,0.36,edgeDistance)*(1.0-smoothstep(0.53,0.98,edgeDistance));
        float incidence = 1.0-smoothstep(0.25,0.51,edgeDistance);
        float scatter = -phase.x+phase.y*0.62+1.2*(1.0-incidence)
            + 1.3*(side-0.70);
        if (dark) scatter -= 1.84*incidence*phase.x;
        alpha -= min(1.0,aa)*band*scatter*(dark ? 0.036 : 0.004);
        float lineWidth = (dark ? 1.4352 : 1.1583)/aa;
        float edgeAA = dark ? 0.3796 : 0.4385;
        outside.a = max(outside.a,alpha*(1.0-smoothstep(lineWidth-edgeAA,lineWidth+edgeAA,edgeDistance)));
        float verticalEdge = smoothstep(0.0,1.0,side);
        if (dark) {
            // Dark keys have a narrow side wall and no horizontal fringe.
            mask *= clamp(0.5+inset.y/aa,0.0,1.0);
            outside.a = mix(outside.a,0.68*verticalEdge*(1.0-smoothstep(0.55,1.45,edgeDistance)),
                smoothstep(0.0,0.43,-min(inset.x,inset.y)/aa));
        } else {
            outside.a += (0.093*verticalEdge-0.015)*smoothstep(0.0,0.45,-min(inset.x,inset.y)/aa)*
                (1.0-smoothstep(0.55,1.45,edgeDistance));
            float graze = smoothstep(0.48,1.24,edgeDistance);
            outside.a *= 1.0-mix(0.66,0.24,verticalEdge)*smoothstep(0.0,0.62,lift);
            outside.a *= 1.0-0.90*graze*lift;
        }
    }
    vec4 glint = P(19);
    vec2 radial = (p-glint.xy)/max(glint.z,1.0);
    float glow = glint.w*exp(-dot(radial,radial))+nearbyGlow;
    if (glow>0.0 && P(23).x>0.0) {
        // Preserve the surrounding hue and fade before the edge of the draw area.
        vec3 page = P(22).rgb;
        float halo = glow*P(23).x*exp(-max(0.0,d)/max(unit*28.0,0.5));
        halo *= 1.0-smoothstep(26.0*unit,55.0*unit,d);
        float lum = max(dot(page,vec3(0.2126,0.7152,0.0722)),0.0001);
        float gain = pow(lum,1.0/(1.0+halo))/lum-1.0;
        float peak = max(page.r,max(page.g,page.b));
        float alpha = clamp(gain*peak/max(0.001,1.0-peak),0.0,1.0);
        outside = outside*(1.0-alpha)+vec4(page*(alpha/max(peak,0.001)),alpha);
    }
    float opacity = P(2).x*P(7).z;
    outside *= share;
    if (coat>0.0) {
        // The circular coat can cross the continuous bevel. Compute its
        // coverage even on pixels that receive only the outer shadow.
        float edge = length(max(vec2(0.0),vec2(6.0)-inset))-6.0;
        float slope = 1.0-0.36*min(1.0,4.8*side*(1.0-side));
        coat *= clamp(0.5-slope*edge/aa,0.0,1.0);
    }
    if (cover<=0.0 || (mask<=0.0 && coat<=0.0)) {
        outputColor = outside*opacity*(1.0-mask);
        return;
    }
    float e = max(0.1,1.25*unit);
    vec2 dir = normalize(vec2(shape(p+vec2(e,0.0)),shape(p+vec2(0.0,e)))-d+1e-6);
    vec4 optical = P(14);
    int extra = int(max(0.0,-P(23).w));
    vec4 lighting = extra>0 ? P(extra+1) : vec4(1.0);
    vec4 tuning = extra>0 ? P(extra+2) : vec4(1.0,10.0,0.35,2.2);
    float t = pow(clamp(-d/bevel,0.0,1.0),1.0/1.4);
    float thickness = sqrt(max(0.0, t*(2.0-t)));
    float edge = 1.0 - smoothstep(0.0,bevel*P(20).x,-d);
    vec2 bend;
    bool bezel = P(18).z<0.0;
    if (bezel) {
        float width = -P(18).z;
        float depth = clamp(-d/width,0.0,1.0);
        float pull = optical.y*(1.0-sqrt(depth*(2.0-depth)));
        bend = -fieldNormal(p,halfSize,width,e)*pull;
    } else if (P(18).z>0.0) {
        float depth = max(min(halfSize.x,halfSize.y)*P(20).x,0.01);
        float ring = pow(clamp(1.0-abs(d)/depth,0.0,1.0),P(20).y);
        vec2 view = P(0).xy / P(0).zw;
        bend = -p / max(length(p),0.01) * ring * P(18).z * view;
        edge = ring;
    } else {
        vec2 way = dir;
        if (extra>0 && bevel*P(20).x>P(5).x && P(7).w==0.0 && P(8).z==0.0)
            way = fieldNormal(p,halfSize,bevel*P(20).x,e);
        bend = -way*optical.y*pow(edge,P(20).y);
    }
    float zoom = bezel ? optical.z : 1.0+optical.z*thickness;
    vec2 at = p/zoom + vec2(P(18).w,0.0);
    vec3 glass = vec3(0.0);
    vec4 surface = P(16); // light, fraction of frosted glass, rim blur factor, saturation
    bool thumb = P(20).w < 0.0;
    vec3 pigment = thumb ? mix(vec3(1.0),vec3(233.0,235.0,239.0)/255.0,pow(1.0-thickness,1.6)) : tint.rgb;
    if (tint.w>=1.0) {
        glass = thumb ? pigment : mix(tint.rgb,readPage(p),edge*0.1);
    } else if (bezel) {
        glass = readBezel(at+bend,-bend*P(20).z*0.2,optical.w,1.0/aa);
        glass = mix(vec3(dot(glass,vec3(0.2126,0.7152,0.0722))),glass,surface.w);
    } else {
        // Spread channels at the refractive edge, keep small type sharp at the centre.
        float rimBlur = pow(edge,1.3);
        float sigma = optical.w * mix(1.0,surface.z,rimBlur);
        if (sigma>0.0) glass = frost(at+bend,sigma);
        if (sigma<=0.0 || surface.y<1.0) {
            float lod = (P(18).z>0.0 ? 0.0 : mix(tuning.z,tuning.w,rimBlur))
                + log2(max(0.001,unit/(2.27*aa)));
            lod = clamp(lod,0.0,P(2).w);
            vec3 clear = frostTap(at+bend,lod);
            if (edge>0.001 && P(20).z>0.0) {
                // The red and blue samples must use the same blur level as green.
                vec2 split = bend*P(20).z*0.35;
                clear.r = frostTap(at+bend+split,lod).r;
                clear.b = frostTap(at+bend-split,lod).b;
            }
            glass = sigma>0.0 ? mix(clear,glass,surface.y) : clear;
        }
        glass = mix(vec3(dot(glass,vec3(0.2126,0.7152,0.0722))),glass,surface.w);
    }
    if (command) {
        // Resolve the background before the control's own light. The
        // opacity of a pressed key and its residual glow are independent.
        vec3 color = mix(glass,tint.rgb,tint.w);
        if (glow>0.0) {
            float value = max(dot(color,vec3(0.2126,0.7152,0.0722)),0.0001);
            color *= pow(value,1.0/(1.0+glow))/value;
        }
        float reflected = commandReflection(inset,p.y>0.0,tint.r>0.5,edgeDistance,side);
        // A raised lip redirects a portion of the contact light away
        // from the face. Its specular highlight fades before the tint.
        if (tint.r>0.5) {
            float high = smoothstep(0.0,0.53,lift)*smoothstep(0.0,0.5,glint.w);
            float lip = 1.0-smoothstep(1.0,1.5,inset.y);
            reflected -= (12.0/255.0)*high*lip*smoothstep(1.5,6.0,inset.x);
            // The near reflection peaks at the inner edge of the keyline.
            float turn = 1.0-smoothstep(0.35,1.33,abs(inset.x+inset.y-5.0));
            reflected += (turn*4.0-1.22)*(1.0-smoothstep(1.5,2.6,min(inset.x,inset.y)))
                *smoothstep(0.5,1.5,min(inset.x,inset.y))*(1.0-smoothstep(4.0,6.0,max(inset.x,inset.y)))/255.0;
        }
        // A faint violet fringe appears where the light enters the bevel.
        float dispersion = (tint.r>0.5 || p.y>0.0) ? 0.0 :
            smoothstep(2.3,3.55,inset.x)*(1.0-smoothstep(5.0,7.0,inset.x))*
            smoothstep(2.5,3.5,inset.y)*(1.0-smoothstep(3.5,6.0,inset.y));
        color += vec3(reflected,reflected-0.45*dispersion/255.0,reflected);
        if (coat>0.0) {
            vec3 under = glass * (1.0-outside.a);
            vec3 resolved = floor(color*255.0+0.5)/255.0;
            vec3 covered = mask*resolved+(mix(under,resolved,mask)-tint.rgb)*coat/(1.0-coat);
            color = covered/max(0.0001,mask);
            // At grazing angles the tint can exceed the color left inside
            // the bevel. Resolve that remainder against its outer shadow.
            float spill = -min(0.0,covered.r)/max(0.001,glass.r*(1.0-mask));
            outside.a = min(1.0,outside.a+spill);
        }
        outputColor = mix(outside,vec4(clamp(color,0.0,1.0),1.0),mask*cover)*opacity;
        return;
    }
    float up = max(0.0,-dir.y), down = max(0.0,dir.y);
    float right = max(0.0,dir.x), left = max(0.0,-dir.x);
    float light = surface.x;
    float top = (1.0-smoothstep(-0.05,0.75,n.y))*(1.0-n.x*0.12)*0.18+0.02;
    vec3 reflection = pow(max(vec3(0.0),1.0-vec3(1.0,1.0,0.72)*top*light*lighting.z),vec3(1.0/2.2));
    glass *= reflection;
    if (tint.w<1.0) glass = mix(glass,pigment,tint.w);
    float ratio = d/bevel;
    float inner = 0.1*light*lighting.y;
    glass *= dimLight(inner*2.2*smoothstep(-0.19,-0.024,ratio)*(up+0.6*left+0.3*right+0.15*down));
    glass *= dimLight(inner*2.0*smoothstep(-0.73,-0.13,ratio)*left);
    glass *= dimLight(inner*1.5*exp(-square((ratio+0.45)/0.26))*(0.9*right+0.5*up+0.4*left+0.3*down));
    float rimSize = max(aa*1.1,unit)*P(18).y;
    float rim = 1.0-smoothstep(0.0,rimSize*1.6,abs(d+1.8*rimSize));
    float specular = square(right)*exp(-square(p.y/(30.0*unit)))*0.9 + 0.2*square(down)+0.55*square(left);
    float front = dot(dir,vec2(0.90,0.436));
    float lean = 0.4;
    if (extra>0) {
        if (tuning.y>4.0) lean = 0.0;
        else front = dot(dir,vec2(cos(tuning.y),sin(tuning.y)));
    }
    specular = mix(specular,square(front)*(front>0.0 ? 0.9 : 0.55),lean);
    float shine = P(23).z*0.55*specular*rim;
    if (extra>0 && P(23).z>0.0)
        shine += 0.02*lighting.x*light*pow(1.0-thickness,6.0)*mix(right,max(0.0,front),lean);
    if (shine>0.0) {
        vec3 bounce = readPage(p+dir*(10.0*unit-d));
        glass += shine*mix(vec3(1.0),bounce,0.4);
    }
    if (P(22).w>0.0)
        glass = mirrorRim(glass,p,dir,d,min(halfSize.x,halfSize.y),rim,rimSize,tuning.x*(1.0-tint.w));
    // The normal of a box jumps at its medial axis. Keep its highlights on the bevel
    // and use the continuous height gradient for the dimmer reflected light inside.
    float warm = mix(smoothstep(-0.15,1.0,n.y),down,smoothstep(-0.55,-0.22,ratio));
    glass += vec3(1.0,0.92,0.86)*0.052*light*lighting.w*warm*smoothstep(0.72,0.98,thickness);
    if (glow>0.0) {
        float value = max(dot(glass,vec3(0.2126,0.7152,0.0722)),0.0001);
        glass *= pow(value,1.0/(1.0+glow))/value;
    }
    vec4 press = P(21);
    float white = clamp(press.w*(1.0-length(p-press.xy)/max(0.01,press.z)),0.0,1.0);
    glass = mix(glass,vec3(1.0),white);
    // Keep the moving highlight on the bevel of opaque labelled buttons.
    // The diffuse centre stays readable even with several flashes stacked.
    if (P(20).z < 0.0) {
        float interior = smoothstep(0.0, 18.0 * unit, -d);
        glass = mix(glass, min(glass, P(6).rgb * -P(20).z), interior);
    }
    vec4 line = P(17);
    glass = mix(glass,line.rgb,line.w*smoothstep(-P(18).x-aa,-P(18).x+aa,d));
    // A hairline outside the bright inner stroke keeps dark cards distinct.
    if (extra>0) {
        if (P(20).w>0.0 && tint.w<1.0) {
            vec4 stroke = P(extra);
            glass = mix(glass,stroke.rgb,stroke.a*smoothstep(-P(20).w-aa,-P(20).w+aa,d));
        }
        if (bezel && P(20).y>0.0) {
            float aim = abs(dir.x+dir.y);
            float across = max(-d,0.0)/(1.22*sqrt(max(1.0,aim)));
            if (across<1.0)
                glass = mix(glass,vec3(1.0),P(20).y*pow(min(1.0,aim),1.5)*(1.0-pow(across,1.5)));
        }
    } else {
        glass *= 1.0-P(23).w*smoothstep(-0.1-aa,-0.1+aa,d);
    }
    outputColor = mix(outside,vec4(clamp(glass,0.0,1.0),1.0),mask*cover)*opacity;
}
