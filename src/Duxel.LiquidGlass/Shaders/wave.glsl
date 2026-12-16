// Distortion Waves by Jakub Antalik (MIT, ThirdParty/DistortionWaves-LICENSE.txt).
// The page is composited in premultiplied passes for the revealed and outgoing
// images. Coordinates are logical pixels normalised to the reference phone.
const float tau = 6.283185307;
float sq(float a) { return a*a; }

vec3 palette(float x) {
    float cycle=fract(x)*7.0;
    int i=min(int(cycle),6);
    vec3 from=P(12+i).xyz;
    vec3 to=P(i==6 ? 12 : 13+i).xyz;
    return mix(from,to,smoothstep(0.0,1.0,fract(cycle)));
}

vec3 srgb(vec3 lab) {
    vec3 v=mat3(1.0,1.0,1.0, 0.39633778,-0.10556135,-0.08948418,
        0.21580376,-0.06385417,-1.29148555)*lab;
    v=clamp(mat3(4.07674166,-1.26843800,-0.00419609, -3.30771159,2.60975740,-0.70341861,
        0.23096993,-0.34131940,1.70761470)*(v*v*v),0.0,1.0);
    return mix(12.92*v,1.055*pow(v,vec3(1.0/2.4))-0.055,step(vec3(0.0031308),v));
}

// The band shares the color stops and the captured page with the wave.
// Travel is measured along the chosen axis. A ring uses the screen height.
vec4 bandInk(vec2 at, vec2 size, float d, float unit, float along, float t, float progress, float gain, float bright) {
    float behind=max(-d,0.0);
    float tight=P(23).y;
    float tones=P(25).y;
    float alpha=P(24).x;
    float edges=min(min(at.x,size.x-at.x),min(at.y,size.y-at.y));
    float edgeSize=max(P(25).x,1.0);
    float rim=step(0.5,P(25).x)*exp(-sq(max(0.0,edges)/edgeSize));
    float wake=P(28).w;
    vec3 color;
    float opacity;
    if (P(12).w>0.5 && wake>0.0) {
        float trail=1.0+tones*(sin(along*tau*3.0+t*0.6)*0.18+sin(along*tau*7.0-t*0.4)*0.08);
        float depth=behind*unit/(wake*max(0.05,trail));
        float head=max(d,0.0)*unit/(wake*0.3);
        vec3 deep=srgb(P(14).xyz);
        vec3 vivid=srgb(P(12).xyz);
        vec3 pale=srgb(P(15).xyz);
        vec3 fill=srgb(P(13).xyz);
        vec3 current=depth<0.07 ? mix(pale,fill,depth/0.07) : depth<0.22 ?
            mix(fill,vivid,(depth-0.07)/0.15) : mix(vivid,deep,clamp((depth-0.22)/0.4,0.0,1.0));
        float body=d<=0.0 ? min(1.0,0.9*exp(-depth*4.5)+0.35*(1.0-smoothstep(0.35,1.0,depth))) : 0.0;
        float mist=d>0.0 ? 0.45*exp(-1.6*sq(head)) : 0.0;
        color=deep*0.45*mist+current*body;
        opacity=body+mist;
        if (P(26).y>0.0 && depth<1.0 && d<=0.0) {
            vec2 cell=floor(at/16.0);
            // A stable integer hash keeps the same stars on all three backends.
            uint seed=uint(cell.x)*1597334677u+uint(cell.y)*3812015801u;
            seed=(seed^(seed>>16u))*2246822519u;
            float h=float((seed^(seed>>13u))&65535u)/65535.0;
            vec2 dotAt=(cell+0.2+0.6*fract(h*vec2(17.0,71.0)))*16.0;
            float spot=step(1.0-P(26).y*0.35,h)*(1.0-smoothstep(0.5,1.5,distance(at,dotAt)));
            spot*=(0.5+0.5*sin(t*3.0+h*40.0))*(1.0-smoothstep(0.1,1.0,depth));
            color=mix(color,vec3(1.0),spot);
            opacity=mix(opacity,1.0,spot);
        }
        float age=clamp(behind/max(0.2,P(25).w),0.0,1.0);
        rim*=smoothstep(0.0,0.04,behind)*(1.0-smoothstep(0.55,1.0,age));
        vec3 edgeColor=age<0.12 ? mix(pale,fill,age/0.12) : age<0.4 ?
            mix(fill,vivid,(age-0.12)/0.28) : mix(vivid,deep,(age-0.4)/0.6);
        color=mix(color,mix(edgeColor,deep,clamp(edges/edgeSize*0.6,0.0,1.0)),rim);
        float line=0.85*exp(-sq(d*unit/max(0.5,P(25).z)));
        color=mix(color,mix(pale,vec3(1.0),0.6),line);
        opacity=mix(mix(opacity,1.0,rim),1.0,line);
        gain*=min(alpha,1.0);
    } else {
        float body=exp(-d*d*tight);
        float slope=-2.0*d*tight*body;
        vec3 normal=normalize(vec3(0.0,-slope*0.18,1.0));
        float blur=4.0*progress*(1.0-progress);
        float halo=exp(-d*d*2.5)*0.05*blur;
        float trail=smoothstep(0.0,0.08,behind)*(1.0-smoothstep(0.12,0.65,behind))*0.10;
        float intensity=clamp(max(trail,body)+halo*(1.0-body)+rim*smoothstep(0.0,0.12,behind),0.0,1.0);
        float y=1.0-at.y/size.y;
        float h=normal.y*0.08+y*0.90+along*0.16+sin(along*12.0+y*3.0+t*0.4)*0.015+t*0.04;
        h+=tones*(d*2.4+sin(along*tau*2.0+t*0.3)*0.14+sin(along*tau*5.0-t*0.22)*0.06);
        float delta=mix(0.18,0.05,clamp(tones,0.0,1.0));
        vec3 paint=srgb(palette(h)*0.5+(palette(h-delta)+palette(h+delta))*0.25);
        vec3 halfVector=normalize(normalize(vec3(0.35,0.55,0.9))+vec3(0.0,0.0,1.0));
        float fresnel=pow(1.0-clamp(normal.z,0.0,1.0),3.0);
        float light=pow(clamp(dot(normal,halfVector),0.0,1.0),80.0);
        float entry=mix(0.2,1.0,blur)*alpha;
        float high=body*entry*P(24).w;
        color=paint*intensity*entry+(paint*fresnel*0.55+vec3(light)*1.1)*high;
        opacity=min(intensity*entry+(fresnel*0.4+light*0.9)*high,1.0);
    }
    return vec4(color*bright,opacity)*gain;
}

// Use the same near and far blur response as the reference wave. The source
// pyramid is frozen with the outgoing frame, while the new page stays live.
vec3 waveLayer(vec2 at, float radius, float scale) {
    float nearWidth=7.0;
    float farWidth=max(nearWidth+0.001,P(9).w);
    if (radius<0.001) return readPage(at);
    vec3 soft=frost(at,nearWidth*scale);
    if (radius<=nearWidth)
        return mix(readPage(at),soft,smoothstep(0.0,nearWidth,radius));
    return mix(soft,frost(at,farWidth*scale),smoothstep(nearWidth,farWidth,radius));
}

vec3 waveLens(vec2 at, vec2 spread, float radius, float scale) {
    vec3 base=waveLayer(at,radius,scale);
    if (dot(spread,spread)<0.0625) return base;
    vec2 delta=spread*scale;
    vec3 low=waveLayer(at-delta,radius,scale);
    vec3 lowMid=waveLayer(at-delta*0.5,radius,scale);
    vec3 highMid=waveLayer(at+delta*0.5,radius,scale);
    vec3 high=waveLayer(at+delta,radius,scale);
    return vec3(dot(vec3(low.r,lowMid.r,base.r),vec3(0.571,0.343,0.086)),
        dot(vec3(lowMid.g,base.g,highMid.g),vec3(0.206,0.588,0.206)),
        dot(vec3(high.b,highMid.b,base.b),vec3(0.571,0.343,0.086)));
}

// Arc length from the middle of the upper edge, clockwise along a square-cornered viewport.
float arcPosition(vec2 p, vec2 size, vec2 gap) {
    if (gap.x<gap.y)
        return p.x>=0.0 ? size.x*0.5+size.y*0.5+p.y : size.x*1.5+size.y*1.5-p.y;
    return p.y<0.0 ? p.x : size.x+size.y-p.x;
}
float edgeBreadth(float arc, float perimeter) {
    float sum=0.08;
    for (int i=0;i<7;i++) {
        vec3 peak=P(i<3 ? 24+i : 32+i-3).xyz;
        float delta=arc-peak.x;
        delta-=perimeter*floor(delta/perimeter+0.5);
        sum+=peak.z*exp(-sq(delta/max(peak.y,0.001)));
    }
    return max(0.04,mix(1.0,sum/1.0498,P(21).z));
}
void main() {
    float mode=P(4).z;
    outputColor=vec4(0.0);
    if (mode==0.0) return;
    vec2 frag=gl_FragCoord.xy;
#ifdef GL_ES
    frag.y=P(0).y-frag.y;
#endif
    vec2 absolute=(frag-P(1).xy)/P(0).zw;
    vec2 pixel=absolute-P(4).xy;
    if (mode==1.0) {
        outputColor=vec4(readPage(pixel),1.0);
        return;
    }
    float k=P(4).w;
    vec2 raw=pixel/k;
    vec2 size=P(5).xy;
    float side=P(5).z;
    float time=P(5).w;
    bool ring=side==4.0;
    bool vertical=side==2.0 || side==3.0;
    bool band=P(23).x>0.0;
    vec2 q=vertical ? raw.yx : raw;
    float radius=P(6).y;
    float stretch=P(6).z;
    float turn=atan(q.y,q.x+0.000001);
    float phase=ring ? 2.0*turn : q.x*stretch*0.0058;
    float bend=0.62*sin(phase+time*1.1)+0.38*sin(phase*(ring ? 1.5 : 2.1)-time*1.5+1.7);
    vec2 within=vec2(max(0.0,abs(q.x)*stretch-P(6).x),q.y);
    float len=max(length(within),0.001);
    vec2 grad=within*vec2(stretch*sign(q.x),1.0)/len;
    float mag=max(0.001,length(grad));
    vec2 normal=(vertical ? grad.yx : grad)/mag;
    float d=(len-radius)/mag+P(6).w*bend;
    float energy=P(7).y;
    float rim=P(7).w;
    float light=P(8).w;
    float held=ring && P(22).w>0.0 && P(22).y>0.0 ?
        smoothstep(P(22).z*0.9,P(22).z*1.8,length(raw)) : 1.0;
    float fade=P(30).z;
    float progress=1.0-pow(max(0.0,1.0-fade),2.4);
    float zone=60.0;
    float strength=P(11).x;
    float glow=P(7).z;
    float alongBand=0.0;
    float unit=vertical ? size.x : size.y;
    float gain=1.0;
    if (band) {
        vec2 uv=absolute/(k*size);
        float across=vertical ? uv.y : uv.x;
        float midway=vertical ? P(27).y/size.y : P(27).x/size.x;
        float x=2.0*(across-clamp(midway,0.0,1.0));
        float cx=clamp(x,-1.0,1.0);
        float curve=P(23).w;
        float shape=unit/(vertical ? size.y : size.x);
        float slope=curve*4.0*cx*(1.0-smoothstep(1.0,1.5,abs(x)))*shape;
        float axis=vertical ? uv.x : uv.y;
        if (side==1.0 || side==3.0) axis=1.0-axis;
        bool colored=P(28).w>0.0 && P(12).w>0.5;
        float tail=max(0.2,colored ? P(25).w : sqrt(4.6/P(23).y));
        float start=ring ? 0.0 : -0.2;
        float end=ring ? length(max(P(27).xy,size-P(27).xy))/unit+tail : 1.0+curve+tail;
        progress=mix(P(26).z,1.0,progress);
        float pos=mix(start,end,progress);
        float distanceAlong=ring ? length(raw)/unit-pos : (axis-pos+curve*cx*cx)/sqrt(1.0+slope*slope);
        d=unit*distanceAlong;
        alongBand=ring ? turn/tau : across;
        zone=ring ? 0.75 : max(0.75,0.5*unit*P(23).z/sqrt(P(23).y));
        gain=colored ? 1.0-smoothstep(0.7,1.0,fade) : pow(max(0.0,1.0-fade),1.2);
        gain*=smoothstep(0.0,max(0.001,P(29).z),time);
        energy=0.0;
    }
    float cover=(band || P(8).z>0.5) ? smoothstep(-zone,zone,d) : 1.0;
    if (mode==3.0 && cover>=1.0) return;
    float lens=d/(P(9).y*(d>0.0 ? 0.85 : 1.5));
    vec2 push=normal*energy*P(9).x*exp(-sq(lens))*held;
    float dist=max(length(raw),1.0);
    vec2 gravity=raw/dist*P(7).x*held;
    vec2 sampleAt=raw-push+gravity*exp(-dist/900.0);
    vec2 split=(push-gravity*exp(-dist/240.0))*P(9).z;
    float haze=energy*P(9).w*exp(-sq(d/(d>0.0 ? P(10).x : P(10).y)))*held;
    float leanAlpha=0.0;
    if ((P(30).x>0.0 || band) && absolute.y/k>P(27).z) {
        vec2 rel=absolute/k-P(27).xy;
        float t=P(30).w;
        float span=max(P(27).w,0.001);
        float range=length(rel)/span;
        float duration=band ? P(28).z : P(29).y;
        float easeOut=sq(max(0.0,1.0-t/max(duration,0.001)));
        float lean=P(29).x*easeOut;
        leanAlpha=clamp(lean,0.0,1.0);
        sampleAt+=rel*lean*0.16*exp(-range/0.45);
        if (band && P(28).y>0.0 && t<P(28).y) {
            float stepTime=clamp(t/P(28).y,0.0,1.0);
            float wavefront=1.0-0.92*pow(1.0-stepTime,2.4);
            float shape=exp(-sq((range-wavefront)*26.0));
            float ripple=P(28).x*pow(1.0-stepTime,1.2)*smoothstep(0.0,max(0.001,P(29).z),t);
            sampleAt-=rel/max(0.001,length(rel))*shape*ripple*span*0.052;
            haze+=shape*ripple*span*0.033;
        }
    }
    if (P(31).z>0.0 && leanAlpha>0.0) {
        vec2 rel=absolute/k-P(31).xy;
        vec2 halfSize=P(31).zw;
        float r=min(halfSize.x,halfSize.y);
        vec2 withinAbs=abs(rel)-halfSize+r;
        if (length(max(withinAbs,vec2(0.0)))+min(0.0,max(withinAbs.x,withinAbs.y))<r) {
            sampleAt=raw+rel*P(26).w*0.16*leanAlpha;
            haze=0.0;
            split=vec2(0.0);
        }
    }
    float own=mode==2.0 ? cover : smoothstep(0.02,0.6,length(sampleAt-raw)+haze+length(split));
    vec3 col=vec3(0.0);
    if (own>0.0) {
        vec2 at=sampleAt*k;
        col=band ? frost(at,haze*k) : waveLens(at,split,haze,k);
        if (band) col*=1.0-P(26).x*leanAlpha*smoothstep(0.1,1.15,length(absolute/k-P(27).xy)/max(0.01,P(27).w));
    }
    if (mode==3.0) {
        outputColor=vec4(col*own,own);
        return;
    }
    if (band) {
        float bright=light>0.5 ? P(24).y : P(24).z;
        float open=1.0;
        if (ring && P(22).x>0.0 && P(22).w>0.0) {
            vec2 q0=abs(raw)-P(22).xy+P(22).z;
            float under=length(max(q0,vec2(0.0)))+min(max(q0.x,q0.y),0.0)-P(22).z;
            open=mix(smoothstep(-0.5,0.5,under),1.0,smoothstep(0.0,0.28,progress));
        }
        vec4 overlay=bandInk(absolute,size*k,d/unit,unit*k,alongBand,time,progress,gain*open,bright);
        outputColor=overlay+(1.0-overlay.a)*vec4(col*own,own);
        return;
    }
    vec2 center=absolute/k-size*0.5;
    vec2 gap=size*0.5-abs(center);
    float inset=max(0.0,min(gap.x,gap.y));
    float around=atan(center.y/size.y,center.x/size.x+0.000001)/tau;
    float along=ring ? turn/tau : q.x*0.00136;
    float swell=0.5+0.5*sin((ring ? phase : along*6.5)+time*1.4)*cos((ring ? phase*0.5 : along*3.0)-time*0.7+1.2);
    float tail=P(10).w*mix(0.6,1.3,swell);
    float a=pow(max(0.0,1.0+d/tail),2.3);
    if (d>=0.0) {
        float s=clamp(1.0-d/P(10).z,0.0,1.0);
        a=s*s*s*(s*(s*6.0-15.0)+10.0);
    }
    a=clamp(a*glow*strength*mix(0.6,1.0,exp(-inset/140.0))*held,0.0,1.0);
    float edge=0.0, hair=0.0, pulse=0.5;
    if (rim>0.0 && inset<max(P(11).y*2.2*(1.0+1.9*P(21).z),P(11).z*0.5+0.75)) {
        float arc=arcPosition(center,size,gap);
        float perimeter=2.0*(size.x+size.y);
        float thickness=edgeBreadth(arc,perimeter);
        float reach=1.0-smoothstep(-0.7*P(10).z,0.5*P(10).z,d);
        float bandWidth=max(0.001,P(11).y*thickness);
        pulse=0.5+0.5*sin(time*3.4-2.0*arc*tau/perimeter);
        float soft=max(0.01,P(21).x);
        edge=rim*reach*exp(-sq(inset/bandWidth))*smoothstep(-soft,soft,d+(radius-P(8).x)/mag)
            *mix(1.0,0.7+0.3*pulse,P(21).y);
        if (P(11).z>0.0)
            hair=(1.0-smoothstep(P(11).z*0.5,P(11).z*0.5+0.75,inset))*rim*reach*P(11).w
                *smoothstep(-soft,soft,d+(radius-P(8).y)/mag)*mix(1.0,0.55+0.45*pulse,P(21).y)
                *mix(0.5,1.0,smoothstep(0.1,1.5,thickness));
    }
    float film=1.0-(1.0-a)*(1.0-edge);
    float total=1.0-(1.0-film)*(1.0-hair);
    vec4 outgoing=vec4(col*own,own);
    if (total<=0.0005) {
        outputColor=outgoing;
        return;
    }
    float flow=0.62+along+0.13*time+d*0.0015+(ring ? 0.0 : 0.05*sin(q.y*0.009+time));
    vec3 lab=palette(flow);
    lab=mix(lab,P(19).xyz,0.5*exp(-sq((d-30.0)/50.0)));
    lab=mix(lab,P(20).xyz,0.5*exp(-sq((d+84.0)/72.0)));
    lab.yz*=1.22;
    lab=mix(lab,vec3(0.99,0.0,0.0),0.7*(1.0-light)*exp(-sq((d+8.0)/26.0)));
    vec3 lip=palette(around+time*(0.12+0.25*P(21).y)+inset*0.0012);
    lip.yz*=1.1;
    vec3 body=srgb(mix(lab,lip,edge/(edge+a+0.0001)));
    vec3 line=mix(srgb(lip),vec3(1.0-0.95*light),P(21).w*(0.5+0.5*pulse));
    vec3 ink=body*film*(1.0-hair)+line*hair;
    float grain=(fract(52.9829189*fract(dot(frag,vec2(0.06711056,0.00583715))))-0.5)*2.0/255.0;
    float over=clamp(total+grain,0.0,1.0);
    outputColor=vec4(clamp(ink/total+grain,0.0,1.0)*over,over)+(1.0-over)*outgoing;
}
