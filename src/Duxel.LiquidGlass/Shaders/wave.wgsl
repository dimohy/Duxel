struct Filter {
    params: array<vec4<f32>, 36>,
}

@group(0) @binding(0)
var<uniform> unnamed: Filter;
@group(0) @binding(1)
var sheet: texture_2d<f32>;
@group(0) @binding(2)
var linearClamp: sampler;
var<private> outputColor: vec4<f32>;
var<private> gl_FragCoord_1: vec4<f32>;

fn srgbvf3_(lab: ptr<function, vec3<f32>>) -> vec3<f32> {
    var v: vec3<f32>;

    let _e204 = (*lab);
    v = (mat3x3<f32>(vec3<f32>(1f, 1f, 1f), vec3<f32>(0.39633778f, -0.10556135f, -0.08948418f), vec3<f32>(0.21580376f, -0.06385417f, -1.2914855f)) * _e204);
    let _e206 = v;
    let _e207 = v;
    let _e209 = v;
    v = clamp((mat3x3<f32>(vec3<f32>(4.0767417f, -1.268438f, -0.00419609f), vec3<f32>(-3.3077116f, 2.6097574f, -0.7034186f), vec3<f32>(0.23096994f, -0.3413194f, 1.7076147f)) * ((_e206 * _e207) * _e209)), vec3(0f), vec3(1f));
    let _e215 = v;
    let _e217 = v;
    let _e222 = v;
    return mix((_e215 * 12.92f), ((pow(_e217, vec3<f32>(0.41666666f, 0.41666666f, 0.41666666f)) * 1.055f) - vec3(0.055f)), step(vec3<f32>(0.0031308f, 0.0031308f, 0.0031308f), _e222));
}

fn palettef1_(x: ptr<function, f32>) -> vec3<f32> {
    var cycle: f32;
    var i: i32;
    var from_: vec3<f32>;
    var to: vec3<f32>;
    var local: i32;

    let _e208 = (*x);
    cycle = (fract(_e208) * 7f);
    let _e211 = cycle;
    i = min(i32(_e211), 6i);
    let _e214 = i;
    let _e218 = unnamed.params[(12i + _e214)];
    from_ = _e218.xyz;
    let _e220 = i;
    if (_e220 == 6i) {
        local = 12i;
    } else {
        let _e222 = i;
        local = (13i + _e222);
    }
    let _e224 = local;
    let _e227 = unnamed.params[_e224];
    to = _e227.xyz;
    let _e229 = from_;
    let _e230 = to;
    let _e231 = cycle;
    return mix(_e229, _e230, vec3(smoothstep(0f, 1f, fract(_e231))));
}

fn sqf1_(a: ptr<function, f32>) -> f32 {
    let _e203 = (*a);
    let _e204 = (*a);
    return (_e203 * _e204);
}

fn edgeBreadthf1f1_(arc: ptr<function, f32>, perimeter: ptr<function, f32>) -> f32 {
    var sum: f32;
    var i_1: i32;
    var peak: vec3<f32>;
    var local_1: i32;
    var delta: f32;
    var param: f32;

    sum = 0.08f;
    i_1 = 0i;
    loop {
        let _e210 = i_1;
        if (_e210 < 7i) {
            let _e212 = i_1;
            if (_e212 < 3i) {
                let _e214 = i_1;
                local_1 = (24i + _e214);
            } else {
                let _e216 = i_1;
                local_1 = ((32i + _e216) - 3i);
            }
            let _e219 = local_1;
            let _e222 = unnamed.params[_e219];
            peak = _e222.xyz;
            let _e224 = (*arc);
            let _e226 = peak[0u];
            delta = (_e224 - _e226);
            let _e228 = (*perimeter);
            let _e229 = delta;
            let _e230 = (*perimeter);
            let _e235 = delta;
            delta = (_e235 - (_e228 * floor(((_e229 / _e230) + 0.5f))));
            let _e238 = peak[2u];
            let _e239 = delta;
            let _e241 = peak[1u];
            param = (_e239 / max(_e241, 0.001f));
            let _e244 = sqf1_((&param));
            let _e248 = sum;
            sum = (_e248 + (_e238 * exp(-(_e244))));
            continue;
        } else {
            break;
        }
        continuing {
            let _e250 = i_1;
            i_1 = (_e250 + 1i);
        }
    }
    let _e252 = sum;
    let _e257 = unnamed.params[21i][2u];
    return max(0.04f, mix(1f, (_e252 / 1.0498f), _e257));
}

fn arcPositionvf2vf2vf2_(p: ptr<function, vec2<f32>>, size: ptr<function, vec2<f32>>, gap: ptr<function, vec2<f32>>) -> f32 {
    var local_2: f32;
    var local_3: f32;

    let _e208 = (*gap)[0u];
    let _e210 = (*gap)[1u];
    if (_e208 < _e210) {
        let _e213 = (*p)[0u];
        if (_e213 >= 0f) {
            let _e216 = (*size)[0u];
            let _e219 = (*size)[1u];
            let _e223 = (*p)[1u];
            local_2 = (((_e216 * 0.5f) + (_e219 * 0.5f)) + _e223);
        } else {
            let _e226 = (*size)[0u];
            let _e229 = (*size)[1u];
            let _e233 = (*p)[1u];
            local_2 = (((_e226 * 1.5f) + (_e229 * 1.5f)) - _e233);
        }
        let _e235 = local_2;
        return _e235;
    }
    let _e237 = (*p)[1u];
    if (_e237 < 0f) {
        let _e240 = (*p)[0u];
        local_3 = _e240;
    } else {
        let _e242 = (*size)[0u];
        let _e244 = (*size)[1u];
        let _e247 = (*p)[0u];
        local_3 = ((_e242 + _e244) - _e247);
    }
    let _e249 = local_3;
    return _e249;
}

fn bandInkvf2vf2f1f1f1f1f1f1f1_(at: ptr<function, vec2<f32>>, size_1: ptr<function, vec2<f32>>, d: ptr<function, f32>, unit: ptr<function, f32>, along: ptr<function, f32>, t: ptr<function, f32>, progress: ptr<function, f32>, gain: ptr<function, f32>, bright: ptr<function, f32>) -> vec4<f32> {
    var behind: f32;
    var tight: f32;
    var tones: f32;
    var alpha: f32;
    var edges: f32;
    var edgeSize: f32;
    var rim: f32;
    var param_1: f32;
    var wake: f32;
    var trail: f32;
    var depth: f32;
    var head: f32;
    var deep: vec3<f32>;
    var param_2: vec3<f32>;
    var vivid: vec3<f32>;
    var param_3: vec3<f32>;
    var pale: vec3<f32>;
    var param_4: vec3<f32>;
    var fill: vec3<f32>;
    var param_5: vec3<f32>;
    var current: vec3<f32>;
    var local_4: vec3<f32>;
    var local_5: vec3<f32>;
    var body: f32;
    var local_6: f32;
    var mist: f32;
    var local_7: f32;
    var param_6: f32;
    var color: vec3<f32>;
    var opacity: f32;
    var cell: vec2<f32>;
    var seed: u32;
    var h: f32;
    var dotAt: vec2<f32>;
    var spot: f32;
    var age: f32;
    var edgeColor: vec3<f32>;
    var local_8: vec3<f32>;
    var local_9: vec3<f32>;
    var line: f32;
    var param_7: f32;
    var body_1: f32;
    var slope: f32;
    var normal: vec3<f32>;
    var blur: f32;
    var halo: f32;
    var trail_1: f32;
    var intensity: f32;
    var y: f32;
    var h_1: f32;
    var delta_1: f32;
    var paint: vec3<f32>;
    var param_8: f32;
    var param_9: f32;
    var param_10: f32;
    var param_11: vec3<f32>;
    var halfVector: vec3<f32>;
    var fresnel: f32;
    var light: f32;
    var entry: f32;
    var high: f32;

    let _e272 = (*d);
    behind = max(-(_e272), 0f);
    let _e278 = unnamed.params[23i][1u];
    tight = _e278;
    let _e282 = unnamed.params[25i][1u];
    tones = _e282;
    let _e286 = unnamed.params[24i][0u];
    alpha = _e286;
    let _e288 = (*at)[0u];
    let _e290 = (*size_1)[0u];
    let _e292 = (*at)[0u];
    let _e296 = (*at)[1u];
    let _e298 = (*size_1)[1u];
    let _e300 = (*at)[1u];
    edges = min(min(_e288, (_e290 - _e292)), min(_e296, (_e298 - _e300)));
    let _e307 = unnamed.params[25i][0u];
    edgeSize = max(_e307, 1f);
    let _e312 = unnamed.params[25i][0u];
    let _e314 = edges;
    let _e316 = edgeSize;
    param_1 = (max(0f, _e314) / _e316);
    let _e318 = sqf1_((&param_1));
    rim = (step(0.5f, _e312) * exp(-(_e318)));
    let _e325 = unnamed.params[28i][3u];
    wake = _e325;
    let _e329 = unnamed.params[12i][3u];
    let _e331 = wake;
    if ((_e329 > 0.5f) && (_e331 > 0f)) {
        let _e334 = tones;
        let _e335 = (*along);
        let _e338 = (*t);
        let _e343 = (*along);
        let _e346 = (*t);
        trail = (1f + (_e334 * ((sin((((_e335 * 6.2831855f) * 3f) + (_e338 * 0.6f))) * 0.18f) + (sin((((_e343 * 6.2831855f) * 7f) - (_e346 * 0.4f))) * 0.08f))));
        let _e354 = behind;
        let _e355 = (*unit);
        let _e357 = wake;
        let _e358 = trail;
        depth = ((_e354 * _e355) / (_e357 * max(0.05f, _e358)));
        let _e362 = (*d);
        let _e364 = (*unit);
        let _e366 = wake;
        head = ((max(_e362, 0f) * _e364) / (_e366 * 0.3f));
        let _e371 = unnamed.params[14i];
        param_2 = _e371.xyz;
        let _e373 = srgbvf3_((&param_2));
        deep = _e373;
        let _e376 = unnamed.params[12i];
        param_3 = _e376.xyz;
        let _e378 = srgbvf3_((&param_3));
        vivid = _e378;
        let _e381 = unnamed.params[15i];
        param_4 = _e381.xyz;
        let _e383 = srgbvf3_((&param_4));
        pale = _e383;
        let _e386 = unnamed.params[13i];
        param_5 = _e386.xyz;
        let _e388 = srgbvf3_((&param_5));
        fill = _e388;
        let _e389 = depth;
        if (_e389 < 0.07f) {
            let _e391 = pale;
            let _e392 = fill;
            let _e393 = depth;
            local_4 = mix(_e391, _e392, vec3((_e393 / 0.07f)));
        } else {
            let _e397 = depth;
            if (_e397 < 0.22f) {
                let _e399 = fill;
                let _e400 = vivid;
                let _e401 = depth;
                local_5 = mix(_e399, _e400, vec3(((_e401 - 0.07f) / 0.15f)));
            } else {
                let _e406 = vivid;
                let _e407 = deep;
                let _e408 = depth;
                local_5 = mix(_e406, _e407, vec3(clamp(((_e408 - 0.22f) / 0.4f), 0f, 1f)));
            }
            let _e414 = local_5;
            local_4 = _e414;
        }
        let _e415 = local_4;
        current = _e415;
        let _e416 = (*d);
        if (_e416 <= 0f) {
            let _e418 = depth;
            let _e423 = depth;
            local_6 = min(1f, ((0.9f * exp((-(_e418) * 4.5f))) + (0.35f * (1f - smoothstep(0.35f, 1f, _e423)))));
        } else {
            local_6 = 0f;
        }
        let _e429 = local_6;
        body = _e429;
        let _e430 = (*d);
        if (_e430 > 0f) {
            let _e432 = head;
            param_6 = _e432;
            let _e433 = sqf1_((&param_6));
            local_7 = (0.45f * exp((-1.6f * _e433)));
        } else {
            local_7 = 0f;
        }
        let _e437 = local_7;
        mist = _e437;
        let _e438 = deep;
        let _e440 = mist;
        let _e442 = current;
        let _e443 = body;
        color = (((_e438 * 0.45f) * _e440) + (_e442 * _e443));
        let _e446 = body;
        let _e447 = mist;
        opacity = (_e446 + _e447);
        let _e452 = unnamed.params[26i][1u];
        let _e454 = depth;
        let _e457 = (*d);
        if (((_e452 > 0f) && (_e454 < 1f)) && (_e457 <= 0f)) {
            let _e460 = (*at);
            cell = floor((_e460 / vec2(16f)));
            let _e465 = cell[0u];
            let _e469 = cell[1u];
            seed = ((u32(_e465) * 1597334677u) + (u32(_e469) * 3812015801u));
            let _e473 = seed;
            let _e474 = seed;
            seed = ((_e473 ^ (_e474 >> bitcast<u32>(16u))) * 2246822519u);
            let _e479 = seed;
            let _e480 = seed;
            h = (f32(((_e479 ^ (_e480 >> bitcast<u32>(13u))) & 65535u)) / 65535f);
            let _e487 = cell;
            let _e490 = h;
            dotAt = (((_e487 + vec2(0.2f)) + (fract((vec2<f32>(17f, 71f) * _e490)) * 0.6f)) * 16f);
            let _e499 = unnamed.params[26i][1u];
            let _e502 = h;
            let _e504 = (*at);
            let _e505 = dotAt;
            spot = (step((1f - (_e499 * 0.35f)), _e502) * (1f - smoothstep(0.5f, 1.5f, distance(_e504, _e505))));
            let _e510 = (*t);
            let _e512 = h;
            let _e518 = depth;
            let _e522 = spot;
            spot = (_e522 * ((0.5f + (0.5f * sin(((_e510 * 3f) + (_e512 * 40f))))) * (1f - smoothstep(0.1f, 1f, _e518))));
            let _e524 = color;
            let _e525 = spot;
            color = mix(_e524, vec3<f32>(1f, 1f, 1f), vec3(_e525));
            let _e528 = opacity;
            let _e529 = spot;
            opacity = mix(_e528, 1f, _e529);
        }
        let _e531 = behind;
        let _e535 = unnamed.params[25i][3u];
        age = clamp((_e531 / max(0.2f, _e535)), 0f, 1f);
        let _e539 = behind;
        let _e541 = age;
        let _e545 = rim;
        rim = (_e545 * (smoothstep(0f, 0.04f, _e539) * (1f - smoothstep(0.55f, 1f, _e541))));
        let _e547 = age;
        if (_e547 < 0.12f) {
            let _e549 = pale;
            let _e550 = fill;
            let _e551 = age;
            local_8 = mix(_e549, _e550, vec3((_e551 / 0.12f)));
        } else {
            let _e555 = age;
            if (_e555 < 0.4f) {
                let _e557 = fill;
                let _e558 = vivid;
                let _e559 = age;
                local_9 = mix(_e557, _e558, vec3(((_e559 - 0.12f) / 0.28f)));
            } else {
                let _e564 = vivid;
                let _e565 = deep;
                let _e566 = age;
                local_9 = mix(_e564, _e565, vec3(((_e566 - 0.4f) / 0.6f)));
            }
            let _e571 = local_9;
            local_8 = _e571;
        }
        let _e572 = local_8;
        edgeColor = _e572;
        let _e573 = color;
        let _e574 = edgeColor;
        let _e575 = deep;
        let _e576 = edges;
        let _e577 = edgeSize;
        let _e583 = rim;
        color = mix(_e573, mix(_e574, _e575, vec3(clamp(((_e576 / _e577) * 0.6f), 0f, 1f))), vec3(_e583));
        let _e586 = (*d);
        let _e587 = (*unit);
        let _e592 = unnamed.params[25i][2u];
        param_7 = ((_e586 * _e587) / max(0.5f, _e592));
        let _e595 = sqf1_((&param_7));
        line = (0.85f * exp(-(_e595)));
        let _e599 = color;
        let _e600 = pale;
        let _e603 = line;
        color = mix(_e599, mix(_e600, vec3<f32>(1f, 1f, 1f), vec3(0.6f)), vec3(_e603));
        let _e606 = opacity;
        let _e607 = rim;
        let _e609 = line;
        opacity = mix(mix(_e606, 1f, _e607), 1f, _e609);
        let _e611 = alpha;
        let _e613 = (*gain);
        (*gain) = (_e613 * min(_e611, 1f));
    } else {
        let _e615 = (*d);
        let _e617 = (*d);
        let _e619 = tight;
        body_1 = exp(((-(_e615) * _e617) * _e619));
        let _e622 = (*d);
        let _e624 = tight;
        let _e626 = body_1;
        slope = (((-2f * _e622) * _e624) * _e626);
        let _e628 = slope;
        normal = normalize(vec3<f32>(0f, (-(_e628) * 0.18f), 1f));
        let _e633 = (*progress);
        let _e635 = (*progress);
        blur = ((4f * _e633) * (1f - _e635));
        let _e638 = (*d);
        let _e640 = (*d);
        let _e645 = blur;
        halo = ((exp(((-(_e638) * _e640) * 2.5f)) * 0.05f) * _e645);
        let _e647 = behind;
        let _e649 = behind;
        trail_1 = ((smoothstep(0f, 0.08f, _e647) * (1f - smoothstep(0.12f, 0.65f, _e649))) * 0.1f);
        let _e654 = trail_1;
        let _e655 = body_1;
        let _e657 = halo;
        let _e658 = body_1;
        let _e662 = rim;
        let _e663 = behind;
        intensity = clamp(((max(_e654, _e655) + (_e657 * (1f - _e658))) + (_e662 * smoothstep(0f, 0.12f, _e663))), 0f, 1f);
        let _e669 = (*at)[1u];
        let _e671 = (*size_1)[1u];
        y = (1f - (_e669 / _e671));
        let _e675 = normal[1u];
        let _e677 = y;
        let _e680 = (*along);
        let _e683 = (*along);
        let _e685 = y;
        let _e688 = (*t);
        let _e694 = (*t);
        h_1 = (((((_e675 * 0.08f) + (_e677 * 0.9f)) + (_e680 * 0.16f)) + (sin((((_e683 * 12f) + (_e685 * 3f)) + (_e688 * 0.4f))) * 0.015f)) + (_e694 * 0.04f));
        let _e697 = tones;
        let _e698 = (*d);
        let _e700 = (*along);
        let _e703 = (*t);
        let _e709 = (*along);
        let _e712 = (*t);
        let _e719 = h_1;
        h_1 = (_e719 + (_e697 * (((_e698 * 2.4f) + (sin((((_e700 * 6.2831855f) * 2f) + (_e703 * 0.3f))) * 0.14f)) + (sin((((_e709 * 6.2831855f) * 5f) - (_e712 * 0.22f))) * 0.06f))));
        let _e721 = tones;
        delta_1 = mix(0.18f, 0.05f, clamp(_e721, 0f, 1f));
        let _e724 = h_1;
        param_8 = _e724;
        let _e725 = palettef1_((&param_8));
        let _e727 = h_1;
        let _e728 = delta_1;
        param_9 = (_e727 - _e728);
        let _e730 = palettef1_((&param_9));
        let _e731 = h_1;
        let _e732 = delta_1;
        param_10 = (_e731 + _e732);
        let _e734 = palettef1_((&param_10));
        param_11 = ((_e725 * 0.5f) + ((_e730 + _e734) * 0.25f));
        let _e738 = srgbvf3_((&param_11));
        paint = _e738;
        halfVector = vec3<f32>(0.16553783f, 0.26013088f, 0.9512776f);
        let _e740 = normal[2u];
        fresnel = pow((1f - clamp(_e740, 0f, 1f)), 3f);
        let _e744 = normal;
        let _e745 = halfVector;
        light = pow(clamp(dot(_e744, _e745), 0f, 1f), 80f);
        let _e749 = blur;
        let _e751 = alpha;
        entry = (mix(0.2f, 1f, _e749) * _e751);
        let _e753 = body_1;
        let _e754 = entry;
        let _e759 = unnamed.params[24i][3u];
        high = ((_e753 * _e754) * _e759);
        let _e761 = paint;
        let _e762 = intensity;
        let _e764 = entry;
        let _e766 = paint;
        let _e767 = fresnel;
        let _e770 = light;
        let _e774 = high;
        color = (((_e761 * _e762) * _e764) + ((((_e766 * _e767) * 0.55f) + (vec3(_e770) * 1.1f)) * _e774));
        let _e777 = intensity;
        let _e778 = entry;
        let _e780 = fresnel;
        let _e782 = light;
        let _e785 = high;
        opacity = min(((_e777 * _e778) + (((_e780 * 0.4f) + (_e782 * 0.9f)) * _e785)), 1f);
    }
    let _e789 = color;
    let _e790 = (*bright);
    let _e791 = (_e789 * _e790);
    let _e792 = opacity;
    let _e797 = (*gain);
    return (vec4<f32>(_e791.x, _e791.y, _e791.z, _e792) * _e797);
}

fn pageCoordinatevf2f1_(point: ptr<function, vec2<f32>>, level: ptr<function, f32>) -> vec2<f32> {
    var uv: vec2<f32>;
    var cell_1: f32;

    let _e208 = unnamed.params[1i];
    let _e210 = (*point);
    let _e213 = unnamed.params[4i];
    let _e218 = unnamed.params[0i];
    let _e224 = unnamed.params[3i];
    uv = ((_e208.xy + ((_e210 + _e213.xy) * _e218.zw)) - _e224.xy);
    let _e227 = (*level);
    cell_1 = exp2(ceil(_e227));
    let _e230 = uv;
    let _e231 = cell_1;
    let _e236 = unnamed.params[3i];
    let _e238 = cell_1;
    let _e244 = cell_1;
    let _e249 = unnamed.params[2i];
    return (clamp(_e230, vec2((_e231 * 0.5f)), ((floor((_e236.zw / vec2(_e238))) - vec2(0.5f)) * _e244)) / _e249.yz);
}

fn frostTapvf2f1_(point_1: ptr<function, vec2<f32>>, level_1: ptr<function, f32>) -> vec3<f32> {
    var param_12: vec2<f32>;
    var param_13: f32;

    let _e206 = (*point_1);
    param_12 = _e206;
    let _e207 = (*level_1);
    param_13 = _e207;
    let _e208 = pageCoordinatevf2f1_((&param_12), (&param_13));
    let _e209 = (*level_1);
    let _e210 = textureSampleLevel(sheet, linearClamp, _e208, _e209);
    return _e210.xyz;
}

fn readPagevf2_(point_2: ptr<function, vec2<f32>>) -> vec3<f32> {
    var param_14: vec2<f32>;
    var param_15: f32;

    let _e205 = (*point_2);
    param_14 = _e205;
    param_15 = 0f;
    let _e206 = pageCoordinatevf2f1_((&param_14), (&param_15));
    let _e207 = textureSampleLevel(sheet, linearClamp, _e206, 0f);
    return _e207.xyz;
}

fn frostvf2f1_(at_1: ptr<function, vec2<f32>>, sigma: ptr<function, f32>) -> vec3<f32> {
    var param_16: vec2<f32>;
    var pixels: f32;
    var level_2: f32;
    var x_1: vec2<f32>;
    var y_1: vec2<f32>;
    var middle: vec3<f32>;
    var param_17: vec2<f32>;
    var param_18: f32;
    var axis: vec3<f32>;
    var param_19: vec2<f32>;
    var param_20: f32;
    var param_21: vec2<f32>;
    var param_22: f32;
    var param_23: vec2<f32>;
    var param_24: f32;
    var param_25: vec2<f32>;
    var param_26: f32;
    var corner: vec3<f32>;
    var param_27: vec2<f32>;
    var param_28: f32;
    var param_29: vec2<f32>;
    var param_30: f32;
    var param_31: vec2<f32>;
    var param_32: f32;
    var param_33: vec2<f32>;
    var param_34: f32;

    let _e230 = (*sigma);
    if (_e230 < 0.26f) {
        let _e232 = (*at_1);
        param_16 = _e232;
        let _e233 = readPagevf2_((&param_16));
        return _e233;
    }
    let _e234 = (*sigma);
    let _e238 = unnamed.params[0i][2u];
    let _e242 = unnamed.params[0i][3u];
    pixels = (_e234 * min(_e238, _e242));
    let _e245 = pixels;
    let _e252 = unnamed.params[2i][3u];
    level_2 = clamp(log2(max(1f, (_e245 * 0.88f))), 0f, _e252);
    let _e254 = (*sigma);
    x_1 = vec2<f32>((1.22f * _e254), 0f);
    let _e257 = x_1;
    y_1 = _e257.yx;
    let _e259 = (*at_1);
    param_17 = _e259;
    let _e260 = level_2;
    param_18 = _e260;
    let _e261 = frostTapvf2f1_((&param_17), (&param_18));
    middle = _e261;
    let _e262 = (*at_1);
    let _e263 = x_1;
    param_19 = (_e262 + _e263);
    let _e265 = level_2;
    param_20 = _e265;
    let _e266 = frostTapvf2f1_((&param_19), (&param_20));
    let _e267 = (*at_1);
    let _e268 = x_1;
    param_21 = (_e267 - _e268);
    let _e270 = level_2;
    param_22 = _e270;
    let _e271 = frostTapvf2f1_((&param_21), (&param_22));
    let _e273 = (*at_1);
    let _e274 = y_1;
    param_23 = (_e273 + _e274);
    let _e276 = level_2;
    param_24 = _e276;
    let _e277 = frostTapvf2f1_((&param_23), (&param_24));
    let _e279 = (*at_1);
    let _e280 = y_1;
    param_25 = (_e279 - _e280);
    let _e282 = level_2;
    param_26 = _e282;
    let _e283 = frostTapvf2f1_((&param_25), (&param_26));
    axis = (((_e266 + _e271) + _e277) + _e283);
    let _e285 = (*at_1);
    let _e286 = x_1;
    let _e288 = y_1;
    param_27 = ((_e285 + _e286) + _e288);
    let _e290 = level_2;
    param_28 = _e290;
    let _e291 = frostTapvf2f1_((&param_27), (&param_28));
    let _e292 = (*at_1);
    let _e293 = x_1;
    let _e295 = y_1;
    param_29 = ((_e292 - _e293) - _e295);
    let _e297 = level_2;
    param_30 = _e297;
    let _e298 = frostTapvf2f1_((&param_29), (&param_30));
    let _e300 = (*at_1);
    let _e301 = x_1;
    let _e303 = y_1;
    param_31 = ((_e300 + _e301) - _e303);
    let _e305 = level_2;
    param_32 = _e305;
    let _e306 = frostTapvf2f1_((&param_31), (&param_32));
    let _e308 = (*at_1);
    let _e309 = x_1;
    let _e311 = y_1;
    param_33 = ((_e308 - _e309) + _e311);
    let _e313 = level_2;
    param_34 = _e313;
    let _e314 = frostTapvf2f1_((&param_33), (&param_34));
    corner = (((_e291 + _e298) + _e306) + _e314);
    let _e316 = middle;
    let _e318 = axis;
    let _e321 = corner;
    return (((_e316 * 0.16f) + (_e318 * 0.12f)) + (_e321 * 0.09f));
}

fn waveLayervf2f1f1_(at_2: ptr<function, vec2<f32>>, radius: ptr<function, f32>, scale: ptr<function, f32>) -> vec3<f32> {
    var nearWidth: f32;
    var farWidth: f32;
    var param_35: vec2<f32>;
    var soft: vec3<f32>;
    var param_36: vec2<f32>;
    var param_37: f32;
    var param_38: vec2<f32>;
    var param_39: vec2<f32>;
    var param_40: f32;

    nearWidth = 7f;
    let _e214 = nearWidth;
    let _e219 = unnamed.params[9i][3u];
    farWidth = max((_e214 + 0.001f), _e219);
    let _e221 = (*radius);
    if (_e221 < 0.001f) {
        let _e223 = (*at_2);
        param_35 = _e223;
        let _e224 = readPagevf2_((&param_35));
        return _e224;
    }
    let _e225 = nearWidth;
    let _e226 = (*scale);
    let _e228 = (*at_2);
    param_36 = _e228;
    param_37 = (_e225 * _e226);
    let _e229 = frostvf2f1_((&param_36), (&param_37));
    soft = _e229;
    let _e230 = (*radius);
    let _e231 = nearWidth;
    if (_e230 <= _e231) {
        let _e233 = (*at_2);
        param_38 = _e233;
        let _e234 = readPagevf2_((&param_38));
        let _e235 = soft;
        let _e236 = nearWidth;
        let _e237 = (*radius);
        return mix(_e234, _e235, vec3(smoothstep(0f, _e236, _e237)));
    }
    let _e241 = soft;
    let _e242 = farWidth;
    let _e243 = (*scale);
    let _e245 = (*at_2);
    param_39 = _e245;
    param_40 = (_e242 * _e243);
    let _e246 = frostvf2f1_((&param_39), (&param_40));
    let _e247 = nearWidth;
    let _e248 = farWidth;
    let _e249 = (*radius);
    return mix(_e241, _e246, vec3(smoothstep(_e247, _e248, _e249)));
}

fn waveLensvf2vf2f1f1_(at_3: ptr<function, vec2<f32>>, spread: ptr<function, vec2<f32>>, radius_1: ptr<function, f32>, scale_1: ptr<function, f32>) -> vec3<f32> {
    var base: vec3<f32>;
    var param_41: vec2<f32>;
    var param_42: f32;
    var param_43: f32;
    var delta_2: vec2<f32>;
    var low: vec3<f32>;
    var param_44: vec2<f32>;
    var param_45: f32;
    var param_46: f32;
    var lowMid: vec3<f32>;
    var param_47: vec2<f32>;
    var param_48: f32;
    var param_49: f32;
    var highMid: vec3<f32>;
    var param_50: vec2<f32>;
    var param_51: f32;
    var param_52: f32;
    var high_1: vec3<f32>;
    var param_53: vec2<f32>;
    var param_54: f32;
    var param_55: f32;

    let _e227 = (*at_3);
    param_41 = _e227;
    let _e228 = (*radius_1);
    param_42 = _e228;
    let _e229 = (*scale_1);
    param_43 = _e229;
    let _e230 = waveLayervf2f1f1_((&param_41), (&param_42), (&param_43));
    base = _e230;
    let _e231 = (*spread);
    let _e232 = (*spread);
    if (dot(_e231, _e232) < 0.0625f) {
        let _e235 = base;
        return _e235;
    }
    let _e236 = (*spread);
    let _e237 = (*scale_1);
    delta_2 = (_e236 * _e237);
    let _e239 = (*at_3);
    let _e240 = delta_2;
    param_44 = (_e239 - _e240);
    let _e242 = (*radius_1);
    param_45 = _e242;
    let _e243 = (*scale_1);
    param_46 = _e243;
    let _e244 = waveLayervf2f1f1_((&param_44), (&param_45), (&param_46));
    low = _e244;
    let _e245 = (*at_3);
    let _e246 = delta_2;
    param_47 = (_e245 - (_e246 * 0.5f));
    let _e249 = (*radius_1);
    param_48 = _e249;
    let _e250 = (*scale_1);
    param_49 = _e250;
    let _e251 = waveLayervf2f1f1_((&param_47), (&param_48), (&param_49));
    lowMid = _e251;
    let _e252 = (*at_3);
    let _e253 = delta_2;
    param_50 = (_e252 + (_e253 * 0.5f));
    let _e256 = (*radius_1);
    param_51 = _e256;
    let _e257 = (*scale_1);
    param_52 = _e257;
    let _e258 = waveLayervf2f1f1_((&param_50), (&param_51), (&param_52));
    highMid = _e258;
    let _e259 = (*at_3);
    let _e260 = delta_2;
    param_53 = (_e259 + _e260);
    let _e262 = (*radius_1);
    param_54 = _e262;
    let _e263 = (*scale_1);
    param_55 = _e263;
    let _e264 = waveLayervf2f1f1_((&param_53), (&param_54), (&param_55));
    high_1 = _e264;
    let _e266 = low[0u];
    let _e268 = lowMid[0u];
    let _e270 = base[0u];
    let _e274 = lowMid[1u];
    let _e276 = base[1u];
    let _e278 = highMid[1u];
    let _e282 = high_1[2u];
    let _e284 = highMid[2u];
    let _e286 = base[2u];
    return vec3<f32>(dot(vec3<f32>(_e266, _e268, _e270), vec3<f32>(0.571f, 0.343f, 0.086f)), dot(vec3<f32>(_e274, _e276, _e278), vec3<f32>(0.206f, 0.588f, 0.206f)), dot(vec3<f32>(_e282, _e284, _e286), vec3<f32>(0.571f, 0.343f, 0.086f)));
}

fn main_1() {
    var mode: f32;
    var frag: vec2<f32>;
    var absolute: vec2<f32>;
    var pixel: vec2<f32>;
    var param_56: vec2<f32>;
    var k: f32;
    var raw: vec2<f32>;
    var size_2: vec2<f32>;
    var side: f32;
    var time: f32;
    var ring: bool;
    var vertical: bool;
    var band: bool;
    var q: vec2<f32>;
    var local_10: vec2<f32>;
    var radius_2: f32;
    var stretch: f32;
    var turn: f32;
    var phase: f32;
    var local_11: f32;
    var bend: f32;
    var within: vec2<f32>;
    var len: f32;
    var grad: vec2<f32>;
    var mag: f32;
    var normal_1: vec2<f32>;
    var local_12: vec2<f32>;
    var d_1: f32;
    var energy: f32;
    var rim_1: f32;
    var light_1: f32;
    var held: f32;
    var local_13: f32;
    var fade: f32;
    var progress_1: f32;
    var zone: f32;
    var strength: f32;
    var glow: f32;
    var alongBand: f32;
    var unit_1: f32;
    var local_14: f32;
    var gain_1: f32;
    var uv_1: vec2<f32>;
    var across: f32;
    var local_15: f32;
    var midway: f32;
    var local_16: f32;
    var x_2: f32;
    var cx: f32;
    var curve: f32;
    var shape: f32;
    var local_17: f32;
    var slope_1: f32;
    var axis_1: f32;
    var local_18: f32;
    var colored: bool;
    var tail: f32;
    var local_19: f32;
    var start: f32;
    var end: f32;
    var local_20: f32;
    var pos: f32;
    var distanceAlong: f32;
    var local_21: f32;
    var local_22: f32;
    var local_23: f32;
    var local_24: f32;
    var cover: f32;
    var local_25: f32;
    var lens: f32;
    var push: vec2<f32>;
    var param_57: f32;
    var dist: f32;
    var gravity: vec2<f32>;
    var sampleAt: vec2<f32>;
    var split: vec2<f32>;
    var haze: f32;
    var local_26: f32;
    var param_58: f32;
    var leanAlpha: f32;
    var rel: vec2<f32>;
    var t_1: f32;
    var span: f32;
    var range: f32;
    var duration: f32;
    var local_27: f32;
    var easeOut: f32;
    var param_59: f32;
    var lean: f32;
    var stepTime: f32;
    var wavefront: f32;
    var shape_1: f32;
    var param_60: f32;
    var ripple: f32;
    var rel_1: vec2<f32>;
    var halfSize: vec2<f32>;
    var r: f32;
    var withinAbs: vec2<f32>;
    var own: f32;
    var local_28: f32;
    var col: vec3<f32>;
    var at_4: vec2<f32>;
    var local_29: vec3<f32>;
    var param_61: vec2<f32>;
    var param_62: f32;
    var param_63: vec2<f32>;
    var param_64: vec2<f32>;
    var param_65: f32;
    var param_66: f32;
    var bright_1: f32;
    var local_30: f32;
    var open: f32;
    var q0_: vec2<f32>;
    var under: f32;
    var overlay: vec4<f32>;
    var param_67: vec2<f32>;
    var param_68: vec2<f32>;
    var param_69: f32;
    var param_70: f32;
    var param_71: f32;
    var param_72: f32;
    var param_73: f32;
    var param_74: f32;
    var param_75: f32;
    var center: vec2<f32>;
    var gap_1: vec2<f32>;
    var inset: f32;
    var around: f32;
    var along_1: f32;
    var local_31: f32;
    var swell: f32;
    var local_32: f32;
    var local_33: f32;
    var tail_1: f32;
    var a_1: f32;
    var s: f32;
    var edge: f32;
    var hair: f32;
    var pulse: f32;
    var arc_1: f32;
    var param_76: vec2<f32>;
    var param_77: vec2<f32>;
    var param_78: vec2<f32>;
    var perimeter_1: f32;
    var thickness: f32;
    var param_79: f32;
    var param_80: f32;
    var reach: f32;
    var bandWidth: f32;
    var soft_1: f32;
    var param_81: f32;
    var film: f32;
    var total: f32;
    var outgoing: vec4<f32>;
    var flow: f32;
    var local_34: f32;
    var lab_1: vec3<f32>;
    var param_82: f32;
    var param_83: f32;
    var param_84: f32;
    var param_85: f32;
    var lip: vec3<f32>;
    var param_86: f32;
    var body_2: vec3<f32>;
    var param_87: vec3<f32>;
    var line_1: vec3<f32>;
    var param_88: vec3<f32>;
    var ink: vec3<f32>;
    var grain: f32;
    var over: f32;
    var phi_1535_: bool;
    var phi_1541_: bool;
    var phi_1694_: bool;
    var phi_1836_: bool;
    var phi_1959_: bool;
    var phi_2027_: bool;
    var phi_2034_: bool;
    var phi_2272_: bool;
    var phi_2278_: bool;
    var phi_2518_: bool;

    let _e375 = unnamed.params[4i][2u];
    mode = _e375;
    outputColor = vec4<f32>(0f, 0f, 0f, 0f);
    let _e376 = mode;
    if (_e376 == 0f) {
        return;
    }
    let _e378 = gl_FragCoord_1;
    frag = _e378.xy;
    let _e380 = frag;
    let _e383 = unnamed.params[1i];
    let _e388 = unnamed.params[0i];
    absolute = ((_e380 - _e383.xy) / _e388.zw);
    let _e391 = absolute;
    let _e394 = unnamed.params[4i];
    pixel = (_e391 - _e394.xy);
    let _e397 = mode;
    if (_e397 == 1f) {
        let _e399 = pixel;
        param_56 = _e399;
        let _e400 = readPagevf2_((&param_56));
        outputColor = vec4<f32>(_e400.x, _e400.y, _e400.z, 1f);
        return;
    }
    let _e408 = unnamed.params[4i][3u];
    k = _e408;
    let _e409 = pixel;
    let _e410 = k;
    raw = (_e409 / vec2(_e410));
    let _e415 = unnamed.params[5i];
    size_2 = _e415.xy;
    let _e420 = unnamed.params[5i][2u];
    side = _e420;
    let _e424 = unnamed.params[5i][3u];
    time = _e424;
    let _e425 = side;
    ring = (_e425 == 4f);
    let _e427 = side;
    let _e429 = side;
    vertical = ((_e427 == 2f) || (_e429 == 3f));
    let _e435 = unnamed.params[23i][0u];
    band = (_e435 > 0f);
    let _e437 = vertical;
    if _e437 {
        let _e438 = raw;
        local_10 = _e438.yx;
    } else {
        let _e440 = raw;
        local_10 = _e440;
    }
    let _e441 = local_10;
    q = _e441;
    let _e445 = unnamed.params[6i][1u];
    radius_2 = _e445;
    let _e449 = unnamed.params[6i][2u];
    stretch = _e449;
    let _e451 = q[1u];
    let _e453 = q[0u];
    turn = atan2(_e451, (_e453 + 0.000001f));
    let _e456 = ring;
    if _e456 {
        let _e457 = turn;
        local_11 = (2f * _e457);
    } else {
        let _e460 = q[0u];
        let _e461 = stretch;
        local_11 = ((_e460 * _e461) * 0.0058f);
    }
    let _e464 = local_11;
    phase = _e464;
    let _e465 = phase;
    let _e466 = time;
    let _e471 = phase;
    let _e472 = ring;
    let _e475 = time;
    bend = ((0.62f * sin((_e465 + (_e466 * 1.1f)))) + (0.38f * sin((((_e471 * select(2.1f, 1.5f, _e472)) - (_e475 * 1.5f)) + 1.7f))));
    let _e483 = q[0u];
    let _e485 = stretch;
    let _e490 = unnamed.params[6i][0u];
    let _e494 = q[1u];
    within = vec2<f32>(max(0f, ((abs(_e483) * _e485) - _e490)), _e494);
    let _e496 = within;
    len = max(length(_e496), 0.001f);
    let _e499 = within;
    let _e500 = stretch;
    let _e502 = q[0u];
    let _e507 = len;
    grad = ((_e499 * vec2<f32>((_e500 * sign(_e502)), 1f)) / vec2(_e507));
    let _e510 = grad;
    mag = max(0.001f, length(_e510));
    let _e513 = vertical;
    if _e513 {
        let _e514 = grad;
        local_12 = _e514.yx;
    } else {
        let _e516 = grad;
        local_12 = _e516;
    }
    let _e517 = local_12;
    let _e518 = mag;
    normal_1 = (_e517 / vec2(_e518));
    let _e521 = len;
    let _e522 = radius_2;
    let _e524 = mag;
    let _e529 = unnamed.params[6i][3u];
    let _e530 = bend;
    d_1 = (((_e521 - _e522) / _e524) + (_e529 * _e530));
    let _e536 = unnamed.params[7i][1u];
    energy = _e536;
    let _e540 = unnamed.params[7i][3u];
    rim_1 = _e540;
    let _e544 = unnamed.params[8i][3u];
    light_1 = _e544;
    let _e545 = ring;
    phi_1535_ = _e545;
    if _e545 {
        let _e549 = unnamed.params[22i][3u];
        phi_1535_ = (_e549 > 0f);
    }
    let _e552 = phi_1535_;
    phi_1541_ = _e552;
    if _e552 {
        let _e556 = unnamed.params[22i][1u];
        phi_1541_ = (_e556 > 0f);
    }
    let _e559 = phi_1541_;
    if _e559 {
        let _e563 = unnamed.params[22i][2u];
        let _e568 = unnamed.params[22i][2u];
        let _e570 = raw;
        local_13 = smoothstep((_e563 * 0.9f), (_e568 * 1.8f), length(_e570));
    } else {
        local_13 = 1f;
    }
    let _e573 = local_13;
    held = _e573;
    let _e577 = unnamed.params[30i][2u];
    fade = _e577;
    let _e578 = fade;
    progress_1 = (1f - pow(max(0f, (1f - _e578)), 2.4f));
    zone = 60f;
    let _e586 = unnamed.params[11i][0u];
    strength = _e586;
    let _e590 = unnamed.params[7i][2u];
    glow = _e590;
    alongBand = 0f;
    let _e591 = vertical;
    if _e591 {
        let _e593 = size_2[0u];
        local_14 = _e593;
    } else {
        let _e595 = size_2[1u];
        local_14 = _e595;
    }
    let _e596 = local_14;
    unit_1 = _e596;
    gain_1 = 1f;
    let _e597 = band;
    if _e597 {
        let _e598 = absolute;
        let _e599 = k;
        let _e600 = size_2;
        uv_1 = (_e598 / (_e600 * _e599));
        let _e603 = vertical;
        if _e603 {
            let _e605 = uv_1[1u];
            local_15 = _e605;
        } else {
            let _e607 = uv_1[0u];
            local_15 = _e607;
        }
        let _e608 = local_15;
        across = _e608;
        let _e609 = vertical;
        if _e609 {
            let _e613 = unnamed.params[27i][1u];
            let _e615 = size_2[1u];
            local_16 = (_e613 / _e615);
        } else {
            let _e620 = unnamed.params[27i][0u];
            let _e622 = size_2[0u];
            local_16 = (_e620 / _e622);
        }
        let _e624 = local_16;
        midway = _e624;
        let _e625 = across;
        let _e626 = midway;
        x_2 = (2f * (_e625 - clamp(_e626, 0f, 1f)));
        let _e630 = x_2;
        cx = clamp(_e630, -1f, 1f);
        let _e635 = unnamed.params[23i][3u];
        curve = _e635;
        let _e636 = unit_1;
        let _e637 = vertical;
        if _e637 {
            let _e639 = size_2[1u];
            local_17 = _e639;
        } else {
            let _e641 = size_2[0u];
            local_17 = _e641;
        }
        let _e642 = local_17;
        shape = (_e636 / _e642);
        let _e644 = curve;
        let _e646 = cx;
        let _e648 = x_2;
        let _e653 = shape;
        slope_1 = ((((_e644 * 4f) * _e646) * (1f - smoothstep(1f, 1.5f, abs(_e648)))) * _e653);
        let _e655 = vertical;
        if _e655 {
            let _e657 = uv_1[0u];
            local_18 = _e657;
        } else {
            let _e659 = uv_1[1u];
            local_18 = _e659;
        }
        let _e660 = local_18;
        axis_1 = _e660;
        let _e661 = side;
        let _e663 = side;
        if ((_e661 == 1f) || (_e663 == 3f)) {
            let _e666 = axis_1;
            axis_1 = (1f - _e666);
        }
        let _e671 = unnamed.params[28i][3u];
        let _e672 = (_e671 > 0f);
        phi_1694_ = _e672;
        if _e672 {
            let _e676 = unnamed.params[12i][3u];
            phi_1694_ = (_e676 > 0.5f);
        }
        let _e679 = phi_1694_;
        colored = _e679;
        let _e680 = colored;
        if _e680 {
            let _e684 = unnamed.params[25i][3u];
            local_19 = _e684;
        } else {
            let _e688 = unnamed.params[23i][1u];
            local_19 = sqrt((4.6f / _e688));
        }
        let _e691 = local_19;
        tail = max(0.2f, _e691);
        let _e693 = ring;
        start = select(-0.2f, 0f, _e693);
        let _e695 = ring;
        if _e695 {
            let _e698 = unnamed.params[27i];
            let _e700 = size_2;
            let _e703 = unnamed.params[27i];
            let _e708 = unit_1;
            let _e710 = tail;
            local_20 = ((length(max(_e698.xy, (_e700 - _e703.xy))) / _e708) + _e710);
        } else {
            let _e712 = curve;
            let _e714 = tail;
            local_20 = ((1f + _e712) + _e714);
        }
        let _e716 = local_20;
        end = _e716;
        let _e720 = unnamed.params[26i][2u];
        let _e721 = progress_1;
        progress_1 = mix(_e720, 1f, _e721);
        let _e723 = start;
        let _e724 = end;
        let _e725 = progress_1;
        pos = mix(_e723, _e724, _e725);
        let _e727 = ring;
        if _e727 {
            let _e728 = raw;
            let _e730 = unit_1;
            let _e732 = pos;
            local_21 = ((length(_e728) / _e730) - _e732);
        } else {
            let _e734 = axis_1;
            let _e735 = pos;
            let _e737 = curve;
            let _e738 = cx;
            let _e740 = cx;
            let _e743 = slope_1;
            let _e744 = slope_1;
            local_21 = (((_e734 - _e735) + ((_e737 * _e738) * _e740)) / sqrt((1f + (_e743 * _e744))));
        }
        let _e749 = local_21;
        distanceAlong = _e749;
        let _e750 = unit_1;
        let _e751 = distanceAlong;
        d_1 = (_e750 * _e751);
        let _e753 = ring;
        if _e753 {
            let _e754 = turn;
            local_22 = (_e754 / 6.2831855f);
        } else {
            let _e756 = across;
            local_22 = _e756;
        }
        let _e757 = local_22;
        alongBand = _e757;
        let _e758 = ring;
        if _e758 {
            local_23 = 0.75f;
        } else {
            let _e759 = unit_1;
            let _e764 = unnamed.params[23i][2u];
            let _e769 = unnamed.params[23i][1u];
            local_23 = max(0.75f, (((0.5f * _e759) * _e764) / sqrt(_e769)));
        }
        let _e773 = local_23;
        zone = _e773;
        let _e774 = colored;
        if _e774 {
            let _e775 = fade;
            local_24 = (1f - smoothstep(0.7f, 1f, _e775));
        } else {
            let _e778 = fade;
            local_24 = pow(max(0f, (1f - _e778)), 1.2f);
        }
        let _e782 = local_24;
        gain_1 = _e782;
        let _e786 = unnamed.params[29i][2u];
        let _e788 = time;
        let _e790 = gain_1;
        gain_1 = (_e790 * smoothstep(0f, max(0.001f, _e786), _e788));
        energy = 0f;
    }
    let _e792 = band;
    phi_1836_ = _e792;
    if !(_e792) {
        let _e797 = unnamed.params[8i][2u];
        phi_1836_ = (_e797 > 0.5f);
    }
    let _e800 = phi_1836_;
    if _e800 {
        let _e801 = zone;
        let _e803 = zone;
        let _e804 = d_1;
        local_25 = smoothstep(-(_e801), _e803, _e804);
    } else {
        local_25 = 1f;
    }
    let _e806 = local_25;
    cover = _e806;
    let _e807 = mode;
    let _e809 = cover;
    if ((_e807 == 3f) && (_e809 >= 1f)) {
        return;
    }
    let _e812 = d_1;
    let _e816 = unnamed.params[9i][1u];
    let _e817 = d_1;
    lens = (_e812 / (_e816 * select(1.5f, 0.85f, (_e817 > 0f))));
    let _e822 = normal_1;
    let _e823 = energy;
    let _e828 = unnamed.params[9i][0u];
    let _e830 = lens;
    param_57 = _e830;
    let _e831 = sqf1_((&param_57));
    let _e835 = held;
    push = ((((_e822 * _e823) * _e828) * exp(-(_e831))) * _e835);
    let _e837 = raw;
    dist = max(length(_e837), 1f);
    let _e840 = raw;
    let _e841 = dist;
    let _e847 = unnamed.params[7i][0u];
    let _e849 = held;
    gravity = (((_e840 / vec2(_e841)) * _e847) * _e849);
    let _e851 = raw;
    let _e852 = push;
    let _e854 = gravity;
    let _e855 = dist;
    sampleAt = ((_e851 - _e852) + (_e854 * exp((-(_e855) / 900f))));
    let _e861 = push;
    let _e862 = gravity;
    let _e863 = dist;
    let _e872 = unnamed.params[9i][2u];
    split = ((_e861 - (_e862 * exp((-(_e863) / 240f)))) * _e872);
    let _e874 = energy;
    let _e878 = unnamed.params[9i][3u];
    let _e880 = d_1;
    let _e881 = d_1;
    if (_e881 > 0f) {
        let _e886 = unnamed.params[10i][0u];
        local_26 = _e886;
    } else {
        let _e890 = unnamed.params[10i][1u];
        local_26 = _e890;
    }
    let _e891 = local_26;
    param_58 = (_e880 / _e891);
    let _e893 = sqf1_((&param_58));
    let _e897 = held;
    haze = (((_e874 * _e878) * exp(-(_e893))) * _e897);
    leanAlpha = 0f;
    let _e902 = unnamed.params[30i][0u];
    let _e904 = band;
    let _e905 = ((_e902 > 0f) || _e904);
    phi_1959_ = _e905;
    if _e905 {
        let _e907 = absolute[1u];
        let _e908 = k;
        let _e913 = unnamed.params[27i][2u];
        phi_1959_ = ((_e907 / _e908) > _e913);
    }
    let _e916 = phi_1959_;
    if _e916 {
        let _e917 = absolute;
        let _e918 = k;
        let _e923 = unnamed.params[27i];
        rel = ((_e917 / vec2(_e918)) - _e923.xy);
        let _e929 = unnamed.params[30i][3u];
        t_1 = _e929;
        let _e933 = unnamed.params[27i][3u];
        span = max(_e933, 0.001f);
        let _e935 = rel;
        let _e937 = span;
        range = (length(_e935) / _e937);
        let _e939 = band;
        if _e939 {
            let _e943 = unnamed.params[28i][2u];
            local_27 = _e943;
        } else {
            let _e947 = unnamed.params[29i][1u];
            local_27 = _e947;
        }
        let _e948 = local_27;
        duration = _e948;
        let _e949 = t_1;
        let _e950 = duration;
        param_59 = max(0f, (1f - (_e949 / max(_e950, 0.001f))));
        let _e955 = sqf1_((&param_59));
        easeOut = _e955;
        let _e959 = unnamed.params[29i][0u];
        let _e960 = easeOut;
        lean = (_e959 * _e960);
        let _e962 = lean;
        leanAlpha = clamp(_e962, 0f, 1f);
        let _e964 = rel;
        let _e965 = lean;
        let _e968 = range;
        let _e973 = sampleAt;
        sampleAt = (_e973 + (((_e964 * _e965) * 0.16f) * exp((-(_e968) / 0.45f))));
        let _e975 = band;
        phi_2027_ = _e975;
        if _e975 {
            let _e979 = unnamed.params[28i][1u];
            phi_2027_ = (_e979 > 0f);
        }
        let _e982 = phi_2027_;
        phi_2034_ = _e982;
        if _e982 {
            let _e983 = t_1;
            let _e987 = unnamed.params[28i][1u];
            phi_2034_ = (_e983 < _e987);
        }
        let _e990 = phi_2034_;
        if _e990 {
            let _e991 = t_1;
            let _e995 = unnamed.params[28i][1u];
            stepTime = clamp((_e991 / _e995), 0f, 1f);
            let _e998 = stepTime;
            wavefront = (1f - (0.92f * pow((1f - _e998), 2.4f)));
            let _e1003 = range;
            let _e1004 = wavefront;
            param_60 = ((_e1003 - _e1004) * 26f);
            let _e1007 = sqf1_((&param_60));
            shape_1 = exp(-(_e1007));
            let _e1013 = unnamed.params[28i][0u];
            let _e1014 = stepTime;
            let _e1021 = unnamed.params[29i][2u];
            let _e1023 = t_1;
            ripple = ((_e1013 * pow((1f - _e1014), 1.2f)) * smoothstep(0f, max(0.001f, _e1021), _e1023));
            let _e1026 = rel;
            let _e1027 = rel;
            let _e1032 = shape_1;
            let _e1034 = ripple;
            let _e1036 = span;
            let _e1039 = sampleAt;
            sampleAt = (_e1039 - (((((_e1026 / vec2(max(0.001f, length(_e1027)))) * _e1032) * _e1034) * _e1036) * 0.052f));
            let _e1041 = shape_1;
            let _e1042 = ripple;
            let _e1044 = span;
            let _e1047 = haze;
            haze = (_e1047 + (((_e1041 * _e1042) * _e1044) * 0.033f));
        }
    }
    let _e1052 = unnamed.params[31i][2u];
    let _e1054 = leanAlpha;
    if ((_e1052 > 0f) && (_e1054 > 0f)) {
        let _e1057 = absolute;
        let _e1058 = k;
        let _e1063 = unnamed.params[31i];
        rel_1 = ((_e1057 / vec2(_e1058)) - _e1063.xy);
        let _e1068 = unnamed.params[31i];
        halfSize = _e1068.zw;
        let _e1071 = halfSize[0u];
        let _e1073 = halfSize[1u];
        r = min(_e1071, _e1073);
        let _e1075 = rel_1;
        let _e1077 = halfSize;
        let _e1079 = r;
        withinAbs = ((abs(_e1075) - _e1077) + vec2(_e1079));
        let _e1082 = withinAbs;
        let _e1086 = withinAbs[0u];
        let _e1088 = withinAbs[1u];
        let _e1092 = r;
        if ((length(max(_e1082, vec2<f32>(0f, 0f))) + min(0f, max(_e1086, _e1088))) < _e1092) {
            let _e1094 = raw;
            let _e1095 = rel_1;
            let _e1099 = unnamed.params[26i][3u];
            let _e1102 = leanAlpha;
            sampleAt = (_e1094 + (((_e1095 * _e1099) * 0.16f) * _e1102));
            haze = 0f;
            split = vec2<f32>(0f, 0f);
        }
    }
    let _e1105 = mode;
    if (_e1105 == 2f) {
        let _e1107 = cover;
        local_28 = _e1107;
    } else {
        let _e1108 = sampleAt;
        let _e1109 = raw;
        let _e1112 = haze;
        let _e1114 = split;
        local_28 = smoothstep(0.02f, 0.6f, ((length((_e1108 - _e1109)) + _e1112) + length(_e1114)));
    }
    let _e1118 = local_28;
    own = _e1118;
    col = vec3<f32>(0f, 0f, 0f);
    let _e1119 = own;
    if (_e1119 > 0f) {
        let _e1121 = sampleAt;
        let _e1122 = k;
        at_4 = (_e1121 * _e1122);
        let _e1124 = band;
        if _e1124 {
            let _e1125 = haze;
            let _e1126 = k;
            let _e1128 = at_4;
            param_61 = _e1128;
            param_62 = (_e1125 * _e1126);
            let _e1129 = frostvf2f1_((&param_61), (&param_62));
            local_29 = _e1129;
        } else {
            let _e1130 = at_4;
            param_63 = _e1130;
            let _e1131 = split;
            param_64 = _e1131;
            let _e1132 = haze;
            param_65 = _e1132;
            let _e1133 = k;
            param_66 = _e1133;
            let _e1134 = waveLensvf2vf2f1f1_((&param_63), (&param_64), (&param_65), (&param_66));
            local_29 = _e1134;
        }
        let _e1135 = local_29;
        col = _e1135;
        let _e1136 = band;
        if _e1136 {
            let _e1140 = unnamed.params[26i][0u];
            let _e1141 = leanAlpha;
            let _e1143 = absolute;
            let _e1144 = k;
            let _e1149 = unnamed.params[27i];
            let _e1156 = unnamed.params[27i][3u];
            let _e1162 = col;
            col = (_e1162 * (1f - ((_e1140 * _e1141) * smoothstep(0.1f, 1.15f, (length(((_e1143 / vec2(_e1144)) - _e1149.xy)) / max(0.01f, _e1156))))));
        }
    }
    let _e1164 = mode;
    if (_e1164 == 3f) {
        let _e1166 = col;
        let _e1167 = own;
        let _e1168 = (_e1166 * _e1167);
        let _e1169 = own;
        outputColor = vec4<f32>(_e1168.x, _e1168.y, _e1168.z, _e1169);
        return;
    }
    let _e1174 = band;
    if _e1174 {
        let _e1175 = light_1;
        if (_e1175 > 0.5f) {
            let _e1180 = unnamed.params[24i][1u];
            local_30 = _e1180;
        } else {
            let _e1184 = unnamed.params[24i][2u];
            local_30 = _e1184;
        }
        let _e1185 = local_30;
        bright_1 = _e1185;
        open = 1f;
        let _e1186 = ring;
        phi_2272_ = _e1186;
        if _e1186 {
            let _e1190 = unnamed.params[22i][0u];
            phi_2272_ = (_e1190 > 0f);
        }
        let _e1193 = phi_2272_;
        phi_2278_ = _e1193;
        if _e1193 {
            let _e1197 = unnamed.params[22i][3u];
            phi_2278_ = (_e1197 > 0f);
        }
        let _e1200 = phi_2278_;
        if _e1200 {
            let _e1201 = raw;
            let _e1205 = unnamed.params[22i];
            let _e1211 = unnamed.params[22i][2u];
            q0_ = ((abs(_e1201) - _e1205.xy) + vec2(_e1211));
            let _e1214 = q0_;
            let _e1218 = q0_[0u];
            let _e1220 = q0_[1u];
            let _e1227 = unnamed.params[22i][2u];
            under = ((length(max(_e1214, vec2<f32>(0f, 0f))) + min(max(_e1218, _e1220), 0f)) - _e1227);
            let _e1229 = under;
            let _e1231 = progress_1;
            open = mix(smoothstep(-0.5f, 0.5f, _e1229), 1f, smoothstep(0f, 0.28f, _e1231));
        }
        let _e1234 = size_2;
        let _e1235 = k;
        let _e1237 = d_1;
        let _e1238 = unit_1;
        let _e1240 = unit_1;
        let _e1241 = k;
        let _e1243 = gain_1;
        let _e1244 = open;
        let _e1246 = absolute;
        param_67 = _e1246;
        param_68 = (_e1234 * _e1235);
        param_69 = (_e1237 / _e1238);
        param_70 = (_e1240 * _e1241);
        let _e1247 = alongBand;
        param_71 = _e1247;
        let _e1248 = time;
        param_72 = _e1248;
        let _e1249 = progress_1;
        param_73 = _e1249;
        param_74 = (_e1243 * _e1244);
        let _e1250 = bright_1;
        param_75 = _e1250;
        let _e1251 = bandInkvf2vf2f1f1f1f1f1f1f1_((&param_67), (&param_68), (&param_69), (&param_70), (&param_71), (&param_72), (&param_73), (&param_74), (&param_75));
        overlay = _e1251;
        let _e1252 = overlay;
        let _e1254 = overlay[3u];
        let _e1256 = col;
        let _e1257 = own;
        let _e1258 = (_e1256 * _e1257);
        let _e1259 = own;
        outputColor = (_e1252 + (vec4<f32>(_e1258.x, _e1258.y, _e1258.z, _e1259) * (1f - _e1254)));
        return;
    }
    let _e1266 = absolute;
    let _e1267 = k;
    let _e1270 = size_2;
    center = ((_e1266 / vec2(_e1267)) - (_e1270 * 0.5f));
    let _e1273 = size_2;
    let _e1275 = center;
    gap_1 = ((_e1273 * 0.5f) - abs(_e1275));
    let _e1279 = gap_1[0u];
    let _e1281 = gap_1[1u];
    inset = max(0f, min(_e1279, _e1281));
    let _e1285 = center[1u];
    let _e1287 = size_2[1u];
    let _e1290 = center[0u];
    let _e1292 = size_2[0u];
    around = (atan2((_e1285 / _e1287), ((_e1290 / _e1292) + 0.000001f)) / 6.2831855f);
    let _e1297 = ring;
    if _e1297 {
        let _e1298 = turn;
        local_31 = (_e1298 / 6.2831855f);
    } else {
        let _e1301 = q[0u];
        local_31 = (_e1301 * 0.00136f);
    }
    let _e1303 = local_31;
    along_1 = _e1303;
    let _e1304 = ring;
    if _e1304 {
        let _e1305 = phase;
        local_32 = _e1305;
    } else {
        let _e1306 = along_1;
        local_32 = (_e1306 * 6.5f);
    }
    let _e1308 = local_32;
    let _e1309 = time;
    let _e1314 = ring;
    if _e1314 {
        let _e1315 = phase;
        local_33 = (_e1315 * 0.5f);
    } else {
        let _e1317 = along_1;
        local_33 = (_e1317 * 3f);
    }
    let _e1319 = local_33;
    let _e1320 = time;
    swell = (0.5f + ((0.5f * sin((_e1308 + (_e1309 * 1.4f)))) * cos(((_e1319 - (_e1320 * 0.7f)) + 1.2f))));
    let _e1330 = unnamed.params[10i][3u];
    let _e1331 = swell;
    tail_1 = (_e1330 * mix(0.6f, 1.3f, _e1331));
    let _e1334 = d_1;
    let _e1335 = tail_1;
    a_1 = pow(max(0f, (1f + (_e1334 / _e1335))), 2.3f);
    let _e1340 = d_1;
    if (_e1340 >= 0f) {
        let _e1342 = d_1;
        let _e1346 = unnamed.params[10i][2u];
        s = clamp((1f - (_e1342 / _e1346)), 0f, 1f);
        let _e1350 = s;
        let _e1351 = s;
        let _e1353 = s;
        let _e1355 = s;
        let _e1356 = s;
        a_1 = (((_e1350 * _e1351) * _e1353) * ((_e1355 * ((_e1356 * 6f) - 15f)) + 10f));
    }
    let _e1362 = a_1;
    let _e1363 = glow;
    let _e1365 = strength;
    let _e1367 = inset;
    let _e1373 = held;
    a_1 = clamp(((((_e1362 * _e1363) * _e1365) * mix(0.6f, 1f, exp((-(_e1367) / 140f)))) * _e1373), 0f, 1f);
    edge = 0f;
    hair = 0f;
    pulse = 0.5f;
    let _e1376 = rim_1;
    let _e1377 = (_e1376 > 0f);
    phi_2518_ = _e1377;
    if _e1377 {
        let _e1378 = inset;
        let _e1382 = unnamed.params[11i][1u];
        let _e1387 = unnamed.params[21i][2u];
        let _e1394 = unnamed.params[11i][2u];
        phi_2518_ = (_e1378 < max(((_e1382 * 2.2f) * (1f + (1.9f * _e1387))), ((_e1394 * 0.5f) + 0.75f)));
    }
    let _e1400 = phi_2518_;
    if _e1400 {
        let _e1401 = center;
        param_76 = _e1401;
        let _e1402 = size_2;
        param_77 = _e1402;
        let _e1403 = gap_1;
        param_78 = _e1403;
        let _e1404 = arcPositionvf2vf2vf2_((&param_76), (&param_77), (&param_78));
        arc_1 = _e1404;
        let _e1406 = size_2[0u];
        let _e1408 = size_2[1u];
        perimeter_1 = (2f * (_e1406 + _e1408));
        let _e1411 = arc_1;
        param_79 = _e1411;
        let _e1412 = perimeter_1;
        param_80 = _e1412;
        let _e1413 = edgeBreadthf1f1_((&param_79), (&param_80));
        thickness = _e1413;
        let _e1417 = unnamed.params[10i][2u];
        let _e1422 = unnamed.params[10i][2u];
        let _e1424 = d_1;
        reach = (1f - smoothstep((-0.7f * _e1417), (0.5f * _e1422), _e1424));
        let _e1430 = unnamed.params[11i][1u];
        let _e1431 = thickness;
        bandWidth = max(0.001f, (_e1430 * _e1431));
        let _e1434 = time;
        let _e1436 = arc_1;
        let _e1439 = perimeter_1;
        pulse = (0.5f + (0.5f * sin(((_e1434 * 3.4f) - (((2f * _e1436) * 6.2831855f) / _e1439)))));
        let _e1448 = unnamed.params[21i][0u];
        soft_1 = max(0.01f, _e1448);
        let _e1450 = rim_1;
        let _e1451 = reach;
        let _e1453 = inset;
        let _e1454 = bandWidth;
        param_81 = (_e1453 / _e1454);
        let _e1456 = sqf1_((&param_81));
        let _e1460 = soft_1;
        let _e1462 = soft_1;
        let _e1463 = d_1;
        let _e1464 = radius_2;
        let _e1468 = unnamed.params[8i][0u];
        let _e1470 = mag;
        let _e1475 = pulse;
        let _e1481 = unnamed.params[21i][1u];
        edge = ((((_e1450 * _e1451) * exp(-(_e1456))) * smoothstep(-(_e1460), _e1462, (_e1463 + ((_e1464 - _e1468) / _e1470)))) * mix(1f, (0.7f + (0.3f * _e1475)), _e1481));
        let _e1487 = unnamed.params[11i][2u];
        if (_e1487 > 0f) {
            let _e1492 = unnamed.params[11i][2u];
            let _e1497 = unnamed.params[11i][2u];
            let _e1500 = inset;
            let _e1503 = rim_1;
            let _e1505 = reach;
            let _e1510 = unnamed.params[11i][3u];
            let _e1512 = soft_1;
            let _e1514 = soft_1;
            let _e1515 = d_1;
            let _e1516 = radius_2;
            let _e1520 = unnamed.params[8i][1u];
            let _e1522 = mag;
            let _e1527 = pulse;
            let _e1533 = unnamed.params[21i][1u];
            let _e1536 = thickness;
            hair = (((((((1f - smoothstep((_e1492 * 0.5f), ((_e1497 * 0.5f) + 0.75f), _e1500)) * _e1503) * _e1505) * _e1510) * smoothstep(-(_e1512), _e1514, (_e1515 + ((_e1516 - _e1520) / _e1522)))) * mix(1f, (0.55f + (0.45f * _e1527)), _e1533)) * mix(0.5f, 1f, smoothstep(0.1f, 1.5f, _e1536)));
        }
    }
    let _e1540 = a_1;
    let _e1542 = edge;
    film = (1f - ((1f - _e1540) * (1f - _e1542)));
    let _e1546 = film;
    let _e1548 = hair;
    total = (1f - ((1f - _e1546) * (1f - _e1548)));
    let _e1552 = col;
    let _e1553 = own;
    let _e1554 = (_e1552 * _e1553);
    let _e1555 = own;
    outgoing = vec4<f32>(_e1554.x, _e1554.y, _e1554.z, _e1555);
    let _e1560 = total;
    if (_e1560 <= 0.0005f) {
        let _e1562 = outgoing;
        outputColor = _e1562;
        return;
    }
    let _e1563 = along_1;
    let _e1565 = time;
    let _e1568 = d_1;
    let _e1571 = ring;
    if _e1571 {
        local_34 = 0f;
    } else {
        let _e1573 = q[1u];
        let _e1575 = time;
        local_34 = (0.05f * sin(((_e1573 * 0.009f) + _e1575)));
    }
    let _e1579 = local_34;
    flow = ((((0.62f + _e1563) + (0.13f * _e1565)) + (_e1568 * 0.0015f)) + _e1579);
    let _e1581 = flow;
    param_82 = _e1581;
    let _e1582 = palettef1_((&param_82));
    lab_1 = _e1582;
    let _e1583 = lab_1;
    let _e1586 = unnamed.params[19i];
    let _e1588 = d_1;
    param_83 = ((_e1588 - 30f) / 50f);
    let _e1591 = sqf1_((&param_83));
    lab_1 = mix(_e1583, _e1586.xyz, vec3((0.5f * exp(-(_e1591)))));
    let _e1597 = lab_1;
    let _e1600 = unnamed.params[20i];
    let _e1602 = d_1;
    param_84 = ((_e1602 + 84f) / 72f);
    let _e1605 = sqf1_((&param_84));
    lab_1 = mix(_e1597, _e1600.xyz, vec3((0.5f * exp(-(_e1605)))));
    let _e1611 = lab_1;
    let _e1613 = (_e1611.yz * 1.22f);
    lab_1[1u] = _e1613.x;
    lab_1[2u] = _e1613.y;
    let _e1618 = lab_1;
    let _e1619 = light_1;
    let _e1622 = d_1;
    param_85 = ((_e1622 + 8f) / 26f);
    let _e1625 = sqf1_((&param_85));
    lab_1 = mix(_e1618, vec3<f32>(0.99f, 0f, 0f), vec3(((0.7f * (1f - _e1619)) * exp(-(_e1625)))));
    let _e1631 = around;
    let _e1632 = time;
    let _e1636 = unnamed.params[21i][1u];
    let _e1641 = inset;
    param_86 = ((_e1631 + (_e1632 * (0.12f + (0.25f * _e1636)))) + (_e1641 * 0.0012f));
    let _e1644 = palettef1_((&param_86));
    lip = _e1644;
    let _e1645 = lip;
    let _e1647 = (_e1645.yz * 1.1f);
    lip[1u] = _e1647.x;
    lip[2u] = _e1647.y;
    let _e1652 = lab_1;
    let _e1653 = lip;
    let _e1654 = edge;
    let _e1655 = edge;
    let _e1656 = a_1;
    param_87 = mix(_e1652, _e1653, vec3((_e1654 / ((_e1655 + _e1656) + 0.0001f))));
    let _e1662 = srgbvf3_((&param_87));
    body_2 = _e1662;
    let _e1663 = lip;
    param_88 = _e1663;
    let _e1664 = srgbvf3_((&param_88));
    let _e1665 = light_1;
    let _e1672 = unnamed.params[21i][3u];
    let _e1673 = pulse;
    line_1 = mix(_e1664, vec3((1f - (0.95f * _e1665))), vec3((_e1672 * (0.5f + (0.5f * _e1673)))));
    let _e1679 = body_2;
    let _e1680 = film;
    let _e1682 = hair;
    let _e1685 = line_1;
    let _e1686 = hair;
    ink = (((_e1679 * _e1680) * (1f - _e1682)) + (_e1685 * _e1686));
    let _e1689 = frag;
    grain = (((fract((52.982918f * fract(dot(_e1689, vec2<f32>(0.06711056f, 0.00583715f))))) - 0.5f) * 2f) / 255f);
    let _e1697 = total;
    let _e1698 = grain;
    over = clamp((_e1697 + _e1698), 0f, 1f);
    let _e1701 = ink;
    let _e1702 = total;
    let _e1705 = grain;
    let _e1711 = over;
    let _e1712 = (clamp(((_e1701 / vec3(_e1702)) + vec3(_e1705)), vec3(0f), vec3(1f)) * _e1711);
    let _e1713 = over;
    let _e1718 = over;
    let _e1720 = outgoing;
    outputColor = (vec4<f32>(_e1712.x, _e1712.y, _e1712.z, _e1713) + (_e1720 * (1f - _e1718)));
    return;
}

@fragment
fn main(@builtin(position) gl_FragCoord: vec4<f32>) -> @location(0) vec4<f32> {
    gl_FragCoord_1 = gl_FragCoord;
    main_1();
    let _e3 = outputColor;
    return _e3;
}
