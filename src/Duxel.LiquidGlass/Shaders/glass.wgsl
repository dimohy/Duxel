struct Filter {
    params: array<vec4<f32>, 36>,
}

@group(0) @binding(0)
var<uniform> unnamed: Filter;
@group(0) @binding(1)
var sheet: texture_2d<f32>;
@group(0) @binding(2)
var linearClamp: sampler;
var<private> gl_FragCoord_1: vec4<f32>;
var<private> outputColor: vec4<f32>;

fn pageCoordinatevf2f1_(point: ptr<function, vec2<f32>>, level: ptr<function, f32>) -> vec2<f32> {
    var uv: vec2<f32>;
    var cell: f32;

    let _e305 = unnamed.params[1i];
    let _e307 = (*point);
    let _e310 = unnamed.params[4i];
    let _e315 = unnamed.params[0i];
    let _e321 = unnamed.params[3i];
    uv = ((_e305.xy + ((_e307 + _e310.xy) * _e315.zw)) - _e321.xy);
    let _e324 = (*level);
    cell = exp2(ceil(_e324));
    let _e327 = uv;
    let _e328 = cell;
    let _e333 = unnamed.params[3i];
    let _e335 = cell;
    let _e341 = cell;
    let _e346 = unnamed.params[2i];
    return (clamp(_e327, vec2((_e328 * 0.5f)), ((floor((_e333.zw / vec2(_e335))) - vec2(0.5f)) * _e341)) / _e346.yz);
}

fn frostTapvf2f1_(point_1: ptr<function, vec2<f32>>, level_1: ptr<function, f32>) -> vec3<f32> {
    var param: vec2<f32>;
    var param_1: f32;

    let _e303 = (*point_1);
    param = _e303;
    let _e304 = (*level_1);
    param_1 = _e304;
    let _e305 = pageCoordinatevf2f1_((&param), (&param_1));
    let _e306 = (*level_1);
    let _e307 = textureSampleLevel(sheet, linearClamp, _e305, _e306);
    return _e307.xyz;
}

fn mirrorPatchvf2vf2f1_(p: ptr<function, vec2<f32>>, across: ptr<function, vec2<f32>>, level_2: ptr<function, f32>) -> vec3<f32> {
    var param_2: vec2<f32>;
    var param_3: f32;
    var param_4: vec2<f32>;
    var param_5: f32;
    var param_6: vec2<f32>;
    var param_7: f32;

    let _e308 = (*p);
    param_2 = _e308;
    let _e309 = (*level_2);
    param_3 = _e309;
    let _e310 = frostTapvf2f1_((&param_2), (&param_3));
    let _e312 = (*p);
    let _e313 = (*across);
    param_4 = (_e312 + _e313);
    let _e315 = (*level_2);
    param_5 = _e315;
    let _e316 = frostTapvf2f1_((&param_4), (&param_5));
    let _e317 = (*p);
    let _e318 = (*across);
    param_6 = (_e317 - _e318);
    let _e320 = (*level_2);
    param_7 = _e320;
    let _e321 = frostTapvf2f1_((&param_6), (&param_7));
    return ((_e310 * 0.4f) + ((_e316 + _e321) * 0.3f));
}

fn mirrorRimvf3vf2vf2f1f1f1f1f1_(glass: ptr<function, vec3<f32>>, p_1: ptr<function, vec2<f32>>, dir: ptr<function, vec2<f32>>, d: ptr<function, f32>, radius: ptr<function, f32>, rim: ptr<function, f32>, size: ptr<function, f32>, clear: ptr<function, f32>) -> vec3<f32> {
    var surface: vec4<f32>;
    var reach: f32;
    var into: f32;
    var look: f32;
    var level_3: f32;
    var rimAt: vec2<f32>;
    var across_1: vec2<f32>;
    var seen: vec3<f32>;
    var under: vec3<f32>;
    var i: i32;
    var ahead: f32;
    var weight: f32;
    var local: f32;
    var param_8: vec2<f32>;
    var param_9: vec2<f32>;
    var param_10: f32;
    var param_11: vec2<f32>;
    var param_12: vec2<f32>;
    var param_13: f32;
    var delta: vec3<f32>;
    var difference: vec3<f32>;
    var amount: f32;
    var hue: vec3<f32>;
    var band: f32;
    var strength: f32;

    let _e334 = unnamed.params[22i];
    surface = _e334;
    let _e336 = surface[3u];
    reach = _e336;
    let _e337 = reach;
    let _e339 = (*clear);
    if ((_e337 <= 0f) || (_e339 <= 0f)) {
        let _e342 = (*glass);
        return _e342;
    }
    let _e343 = (*d);
    let _e345 = (*radius);
    let _e346 = reach;
    into = clamp((-(_e343) / (0.58f * max(1f, min(_e345, _e346)))), 0f, 1f);
    let _e352 = into;
    if (_e352 >= 1f) {
        let _e354 = (*glass);
        return _e354;
    }
    let _e355 = reach;
    let _e356 = into;
    look = (_e355 * (1f - _e356));
    let _e359 = reach;
    let _e364 = unnamed.params[0i][2u];
    let _e368 = unnamed.params[0i][3u];
    let _e376 = unnamed.params[2i][3u];
    level_3 = clamp(log2(max(1f, ((_e359 * 0.25f) * min(_e364, _e368)))), 0f, _e376);
    let _e378 = (*p_1);
    let _e379 = (*dir);
    let _e380 = (*d);
    rimAt = (_e378 - (_e379 * _e380));
    let _e384 = (*dir)[1u];
    let _e387 = (*dir)[0u];
    let _e389 = reach;
    across_1 = ((vec2<f32>(-(_e384), _e387) * _e389) * 0.7f);
    seen = vec3<f32>(0f, 0f, 0f);
    under = vec3<f32>(0f, 0f, 0f);
    i = 0i;
    loop {
        let _e392 = i;
        if (_e392 < 3i) {
            let _e394 = look;
            let _e395 = i;
            ahead = (_e394 * (0.4f + (0.3f * f32(_e395))));
            let _e400 = i;
            if (_e400 == 0i) {
                local = 0.25f;
            } else {
                let _e402 = i;
                local = select(0.4f, 0.35f, (_e402 == 1i));
            }
            let _e405 = local;
            weight = _e405;
            let _e406 = weight;
            let _e407 = rimAt;
            let _e408 = (*dir);
            let _e409 = ahead;
            param_8 = (_e407 + (_e408 * _e409));
            let _e412 = across_1;
            param_9 = _e412;
            let _e413 = level_3;
            param_10 = _e413;
            let _e414 = mirrorPatchvf2vf2f1_((&param_8), (&param_9), (&param_10));
            let _e416 = seen;
            seen = (_e416 + (_e414 * _e406));
            let _e418 = weight;
            let _e419 = rimAt;
            let _e420 = (*dir);
            let _e421 = ahead;
            let _e422 = (*radius);
            param_11 = (_e419 - (_e420 * min(_e421, _e422)));
            let _e426 = across_1;
            param_12 = _e426;
            let _e427 = level_3;
            param_13 = _e427;
            let _e428 = mirrorPatchvf2vf2f1_((&param_11), (&param_12), (&param_13));
            let _e430 = under;
            under = (_e430 + (_e428 * _e418));
            continue;
        } else {
            break;
        }
        continuing {
            let _e432 = i;
            i = (_e432 + 1i);
        }
    }
    let _e434 = under;
    let _e435 = surface;
    delta = abs((_e434 - _e435.xyz));
    let _e439 = surface;
    let _e441 = under;
    let _e443 = delta[0u];
    let _e445 = delta[1u];
    let _e448 = delta[2u];
    under = mix(_e439.xyz, _e441, vec3(smoothstep(0.08f, 0.24f, max(max(_e443, _e445), _e448))));
    let _e453 = seen;
    let _e454 = under;
    difference = ((_e453 - _e454) * 1.8f);
    let _e458 = difference[0u];
    let _e461 = difference[1u];
    let _e465 = difference[2u];
    amount = max(max(abs(_e458), abs(_e461)), abs(_e465));
    let _e468 = difference;
    let _e469 = amount;
    hue = (_e468 / vec3(max(_e469, 0.0001f)));
    let _e473 = into;
    let _e476 = (*size);
    let _e478 = (*d);
    band = (((1f - _e473) * 0.7f) * smoothstep(0f, (_e476 * 1.8f), -(_e478)));
    let _e482 = (*clear);
    let _e483 = (*rim);
    let _e484 = band;
    let _e487 = amount;
    strength = ((_e482 * max(_e483, _e484)) * _e487);
    let _e489 = hue;
    let _e492 = strength;
    let _e497 = (*glass);
    (*glass) = (_e497 * (vec3(1f) - ((max(-(_e489), vec3<f32>(0f, 0f, 0f)) * _e492) * 0.65f)));
    let _e499 = (*glass);
    let _e500 = under;
    let _e501 = hue;
    let _e506 = (*glass);
    let _e509 = strength;
    return (_e499 + (max((clamp((_e500 + _e501), vec3(0f), vec3(1f)) - _e506), vec3<f32>(0f, 0f, 0f)) * _e509));
}

fn squaref1_(value: ptr<function, f32>) -> f32 {
    let _e300 = (*value);
    let _e301 = (*value);
    return (_e300 * _e301);
}

fn dimLightf1_(loss: ptr<function, f32>) -> f32 {
    let _e300 = (*loss);
    return pow(max(0f, (1f - _e300)), 0.45454547f);
}

fn commandReflectionvf2b1b1f1f1_(inset: ptr<function, vec2<f32>>, lower: ptr<function, bool>, dark: ptr<function, bool>, d_1: ptr<function, f32>, side: ptr<function, f32>) -> f32 {
    var u: f32;
    var v: f32;
    var face: vec4<f32>;
    var tail: vec4<f32>;
    var wall: vec4<f32>;
    var lip: vec4<f32>;
    var tilt: f32;
    var a: vec4<f32>;
    var center: f32;
    var b: vec3<f32>;
    var rim_1: f32;
    var along: f32;
    var light: f32;
    var edge: vec4<f32>;
    var normal: f32;
    var local_1: f32;
    var front: f32;
    var back: f32;

    let _e323 = (*inset)[0u];
    u = _e323;
    let _e325 = (*inset)[1u];
    v = _e325;
    let _e326 = (*dark);
    if _e326 {
        let _e327 = (*lower);
        face = select(vec4<f32>(9.395f, 6.079f, 3.932f, 1.6f), vec4<f32>(8.635f, 5.747f, 3.614f, 1.6f), _e327);
        let _e329 = (*lower);
        tail = select(vec4<f32>(-0.058f, 0.094f, 4.094f, 9.985f), vec4<f32>(1.149f, 0.4f, 4.163f, 8.52f), _e329);
        let _e331 = (*lower);
        wall = select(vec4<f32>(4.37f, 1.115f, 0.631f, 0.402f), vec4<f32>(3.34f, 0.147f, 0.101f, 0.396f), _e331);
        let _e333 = (*lower);
        lip = select(vec4<f32>(-10.857f, 29.205f, 0.995f, 9.486f), vec4<f32>(-8.575f, 29.965f, 1.177f, 9.762f), _e333);
        let _e335 = (*lower);
        tilt = select(1.739f, 1.307f, _e335);
    } else {
        let _e337 = (*lower);
        face = select(vec4<f32>(3.644f, 3.672f, 1.899f, 1.002f), vec4<f32>(3.948f, 4.414f, 3.741f, 3.221f), _e337);
        let _e339 = (*lower);
        tail = select(vec4<f32>(0.202f, -0.02f, 4.671f, 9.908f), vec4<f32>(2.189f, 0.4f, 0.391f, 13.621f), _e339);
        let _e341 = (*lower);
        wall = select(vec4<f32>(3.72f, 2.617f, 0.502f, 0.404f), vec4<f32>(0.923f, -0.67f, -0.685f, 0.453f), _e341);
        let _e343 = (*lower);
        lip = select(vec4<f32>(-0.241f, 2.065f, 3.652f, 8.258f), vec4<f32>(0.273f, 2.469f, 3.928f, 7.154f), _e343);
        let _e345 = (*lower);
        tilt = select(-0.132f, 0.932f, _e345);
    }
    let _e347 = v;
    a = clamp(((vec4(_e347) - vec4<f32>(1.5f, 2.5f, 3.5f, 6.5f)) / vec4<f32>(1f, 1f, 3f, 1.25f)), vec4(0f), vec4(1f));
    let _e355 = face[0u];
    let _e356 = a;
    let _e357 = face;
    let _e358 = _e357.yzw;
    let _e360 = tail[0u];
    let _e365 = face;
    let _e370 = tail[1u];
    let _e372 = tail[0u];
    let _e374 = v;
    center = ((_e355 + dot(_e356, (vec4<f32>(_e358.x, _e358.y, _e358.z, _e360) - _e365))) + ((_e370 - _e372) * clamp(((_e374 - 7.75f) / 3.75f), 0f, 1f)));
    let _e380 = v;
    b = clamp(((vec3(_e380) - vec3<f32>(1.5f, 3.5f, 7.5f)) / vec3<f32>(2f, 4f, 4f)), vec3(0f), vec3(1f));
    let _e388 = wall[0u];
    let _e389 = b;
    let _e390 = wall;
    let _e392 = wall;
    rim_1 = (_e388 + dot(_e389, (_e390.yzw - _e392.xyz)));
    let _e398 = tail[2u];
    let _e400 = tail[3u];
    let _e401 = u;
    let _e402 = tilt;
    let _e403 = v;
    along = smoothstep(_e398, _e400, (_e401 + (_e402 * smoothstep(1.5f, 6.5f, _e403))));
    let _e408 = rim_1;
    let _e409 = center;
    let _e410 = along;
    let _e413 = lip[0u];
    let _e415 = lip[1u];
    let _e417 = lip[2u];
    let _e419 = lip[3u];
    let _e420 = u;
    let _e423 = v;
    light = (mix(_e408, _e409, _e410) + (mix(_e413, _e415, smoothstep(_e417, _e419, _e420)) * (1f - smoothstep(0.5f, 1.5f, _e423))));
    let _e428 = (*dark);
    edge = select(vec4<f32>(-0.141f, 0.302f, 0.119f, -0.157f), vec4<f32>(-1.193f, 1.74f, 0.16f, -0.36f), _e428);
    let _e430 = (*dark);
    if _e430 {
        let _e431 = (*side);
        local_1 = mix(0.864f, -2.137f, _e431);
    } else {
        let _e433 = (*side);
        local_1 = mix(2.809f, -3.238f, _e433);
    }
    let _e435 = local_1;
    normal = _e435;
    let _e436 = normal;
    let _e437 = (*d_1);
    let _e442 = (*d_1);
    let _e446 = light;
    light = (_e446 + ((_e436 * max(0f, (1f - (4f * _e437)))) * max(0f, (_e442 + 0.5f))));
    let _e448 = v;
    front = (1f - smoothstep(1.5f, 3.5f, _e448));
    let _e451 = v;
    let _e453 = v;
    back = (smoothstep(2f, 4f, _e451) * (1f - smoothstep(4f, 7f, _e453)));
    let _e458 = edge[0u];
    let _e459 = front;
    let _e461 = u;
    let _e466 = edge[1u];
    let _e467 = back;
    let _e469 = u;
    let _e474 = light;
    light = (_e474 + (((_e458 * _e459) * (1f - smoothstep(1.5f, 4f, _e461))) + ((_e466 * _e467) * (1f - smoothstep(0f, 3.3f, _e469)))));
    let _e477 = edge[2u];
    let _e478 = v;
    let _e482 = u;
    let _e486 = (*d_1);
    let _e490 = light;
    light = (_e490 + (((_e477 * (1f - smoothstep(1f, 4f, _e478))) * (1f - smoothstep(3f, 6f, _e482))) * (1f - smoothstep(-0.7f, -0.25f, _e486))));
    let _e493 = edge[3u];
    let _e494 = v;
    let _e497 = v;
    let _e501 = u;
    let _e505 = light;
    light = (_e505 + (((_e493 * smoothstep(4.9f, 6.4f, _e494)) * (1f - smoothstep(6.4f, 7.7f, _e497))) * (1f - smoothstep(2.4f, 6f, _e501))));
    let _e507 = light;
    return (_e507 / 255f);
}

fn readPagevf2_(point_2: ptr<function, vec2<f32>>) -> vec3<f32> {
    var param_14: vec2<f32>;
    var param_15: f32;

    let _e302 = (*point_2);
    param_14 = _e302;
    param_15 = 0f;
    let _e303 = pageCoordinatevf2f1_((&param_14), (&param_15));
    let _e304 = textureSampleLevel(sheet, linearClamp, _e303, 0f);
    return _e304.xyz;
}

fn frostvf2f1_(at: ptr<function, vec2<f32>>, sigma: ptr<function, f32>) -> vec3<f32> {
    var param_16: vec2<f32>;
    var pixels: f32;
    var level_4: f32;
    var x: vec2<f32>;
    var y: vec2<f32>;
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

    let _e327 = (*sigma);
    if (_e327 < 0.26f) {
        let _e329 = (*at);
        param_16 = _e329;
        let _e330 = readPagevf2_((&param_16));
        return _e330;
    }
    let _e331 = (*sigma);
    let _e335 = unnamed.params[0i][2u];
    let _e339 = unnamed.params[0i][3u];
    pixels = (_e331 * min(_e335, _e339));
    let _e342 = pixels;
    let _e349 = unnamed.params[2i][3u];
    level_4 = clamp(log2(max(1f, (_e342 * 0.88f))), 0f, _e349);
    let _e351 = (*sigma);
    x = vec2<f32>((1.22f * _e351), 0f);
    let _e354 = x;
    y = _e354.yx;
    let _e356 = (*at);
    param_17 = _e356;
    let _e357 = level_4;
    param_18 = _e357;
    let _e358 = frostTapvf2f1_((&param_17), (&param_18));
    middle = _e358;
    let _e359 = (*at);
    let _e360 = x;
    param_19 = (_e359 + _e360);
    let _e362 = level_4;
    param_20 = _e362;
    let _e363 = frostTapvf2f1_((&param_19), (&param_20));
    let _e364 = (*at);
    let _e365 = x;
    param_21 = (_e364 - _e365);
    let _e367 = level_4;
    param_22 = _e367;
    let _e368 = frostTapvf2f1_((&param_21), (&param_22));
    let _e370 = (*at);
    let _e371 = y;
    param_23 = (_e370 + _e371);
    let _e373 = level_4;
    param_24 = _e373;
    let _e374 = frostTapvf2f1_((&param_23), (&param_24));
    let _e376 = (*at);
    let _e377 = y;
    param_25 = (_e376 - _e377);
    let _e379 = level_4;
    param_26 = _e379;
    let _e380 = frostTapvf2f1_((&param_25), (&param_26));
    axis = (((_e363 + _e368) + _e374) + _e380);
    let _e382 = (*at);
    let _e383 = x;
    let _e385 = y;
    param_27 = ((_e382 + _e383) + _e385);
    let _e387 = level_4;
    param_28 = _e387;
    let _e388 = frostTapvf2f1_((&param_27), (&param_28));
    let _e389 = (*at);
    let _e390 = x;
    let _e392 = y;
    param_29 = ((_e389 - _e390) - _e392);
    let _e394 = level_4;
    param_30 = _e394;
    let _e395 = frostTapvf2f1_((&param_29), (&param_30));
    let _e397 = (*at);
    let _e398 = x;
    let _e400 = y;
    param_31 = ((_e397 + _e398) - _e400);
    let _e402 = level_4;
    param_32 = _e402;
    let _e403 = frostTapvf2f1_((&param_31), (&param_32));
    let _e405 = (*at);
    let _e406 = x;
    let _e408 = y;
    param_33 = ((_e405 - _e406) + _e408);
    let _e410 = level_4;
    param_34 = _e410;
    let _e411 = frostTapvf2f1_((&param_33), (&param_34));
    corner = (((_e388 + _e395) + _e403) + _e411);
    let _e413 = middle;
    let _e415 = axis;
    let _e418 = corner;
    return (((_e413 * 0.16f) + (_e415 * 0.12f)) + (_e418 * 0.09f));
}

fn readBezelvf2vf2f1f1_(at_1: ptr<function, vec2<f32>>, spread: ptr<function, vec2<f32>>, sigma_1: ptr<function, f32>, pixels_1: ptr<function, f32>) -> vec3<f32> {
    var extent: f32;
    var param_35: vec2<f32>;
    var param_36: f32;
    var offset: vec2<f32>;
    var param_37: vec2<f32>;
    var param_38: f32;
    var param_39: vec2<f32>;
    var param_40: f32;
    var param_41: vec2<f32>;
    var param_42: f32;
    var level_5: f32;
    var stepSize: vec2<f32>;
    var a_1: vec3<f32>;
    var param_43: vec2<f32>;
    var param_44: f32;
    var b_1: vec3<f32>;
    var param_45: vec2<f32>;
    var param_46: f32;
    var c: vec3<f32>;
    var param_47: vec2<f32>;
    var param_48: f32;
    var d_2: vec3<f32>;
    var param_49: vec2<f32>;
    var param_50: f32;
    var param_51: vec2<f32>;
    var param_52: f32;
    var param_53: vec2<f32>;
    var param_54: f32;
    var param_55: vec2<f32>;
    var param_56: f32;

    let _e333 = (*spread);
    let _e335 = (*pixels_1);
    extent = (length(_e333) * _e335);
    let _e337 = extent;
    if (_e337 < 0.2f) {
        let _e339 = (*at_1);
        param_35 = _e339;
        let _e340 = (*sigma_1);
        param_36 = _e340;
        let _e341 = frostvf2f1_((&param_35), (&param_36));
        return _e341;
    }
    let _e342 = (*sigma_1);
    if (_e342 > 0f) {
        let _e344 = (*spread);
        offset = (_e344 * 0.7777778f);
        let _e346 = (*at_1);
        let _e347 = offset;
        param_37 = (_e346 + _e347);
        let _e349 = (*sigma_1);
        param_38 = _e349;
        let _e350 = frostvf2f1_((&param_37), (&param_38));
        let _e352 = (*at_1);
        param_39 = _e352;
        let _e353 = (*sigma_1);
        param_40 = _e353;
        let _e354 = frostvf2f1_((&param_39), (&param_40));
        let _e356 = (*at_1);
        let _e357 = offset;
        param_41 = (_e356 - _e357);
        let _e359 = (*sigma_1);
        param_42 = _e359;
        let _e360 = frostvf2f1_((&param_41), (&param_42));
        return vec3<f32>(_e350.x, _e354.y, _e360.z);
    }
    let _e366 = unnamed.params[2i][3u];
    let _e367 = extent;
    level_5 = min(_e366, log2(max(1f, (_e367 / 3f))));
    let _e372 = (*spread);
    stepSize = (_e372 / vec2(3f));
    let _e375 = (*at_1);
    let _e376 = stepSize;
    param_43 = (_e375 + _e376);
    let _e378 = level_5;
    param_44 = _e378;
    let _e379 = frostTapvf2f1_((&param_43), (&param_44));
    a_1 = _e379;
    let _e380 = (*at_1);
    let _e381 = stepSize;
    param_45 = (_e380 + (_e381 * 2f));
    let _e384 = level_5;
    param_46 = _e384;
    let _e385 = frostTapvf2f1_((&param_45), (&param_46));
    b_1 = _e385;
    let _e386 = (*at_1);
    let _e387 = stepSize;
    param_47 = (_e386 - _e387);
    let _e389 = level_5;
    param_48 = _e389;
    let _e390 = frostTapvf2f1_((&param_47), (&param_48));
    c = _e390;
    let _e391 = (*at_1);
    let _e392 = stepSize;
    param_49 = (_e391 - (_e392 * 2f));
    let _e395 = level_5;
    param_50 = _e395;
    let _e396 = frostTapvf2f1_((&param_49), (&param_50));
    d_2 = _e396;
    let _e398 = a_1[0u];
    let _e400 = b_1[0u];
    let _e403 = (*at_1);
    let _e404 = (*spread);
    param_51 = (_e403 + _e404);
    let _e406 = level_5;
    param_52 = _e406;
    let _e407 = frostTapvf2f1_((&param_51), (&param_52));
    let _e413 = b_1[1u];
    let _e415 = d_2[1u];
    let _e418 = a_1[1u];
    let _e420 = c[1u];
    let _e424 = (*at_1);
    param_53 = _e424;
    let _e425 = level_5;
    param_54 = _e425;
    let _e426 = frostTapvf2f1_((&param_53), (&param_54));
    let _e432 = c[2u];
    let _e434 = d_2[2u];
    let _e437 = (*at_1);
    let _e438 = (*spread);
    param_55 = (_e437 - _e438);
    let _e440 = level_5;
    param_56 = _e440;
    let _e441 = frostTapvf2f1_((&param_55), (&param_56));
    return vec3<f32>((((_e398 + (2f * _e400)) + (3f * _e407.x)) / 6f), ((((_e413 + _e415) + (2f * (_e418 + _e420))) + (3f * _e426.y)) / 9f), (((_e432 + (2f * _e434)) + (3f * _e441.z)) / 6f));
}

fn roundBoxvf2vf2f1_(p_2: ptr<function, vec2<f32>>, halfSize: ptr<function, vec2<f32>>, radius_1: ptr<function, f32>) -> f32 {
    var q: vec2<f32>;

    let _e303 = (*p_2);
    let _e305 = (*halfSize);
    let _e307 = (*radius_1);
    q = ((abs(_e303) - _e305) + vec2(_e307));
    let _e310 = q;
    let _e315 = q[0u];
    let _e317 = q[1u];
    let _e321 = (*radius_1);
    return ((length(max(_e310, vec2(0f))) + min(max(_e315, _e317), 0f)) - _e321);
}

fn fieldNormalvf2vf2f1f1_(p_3: ptr<function, vec2<f32>>, size_1: ptr<function, vec2<f32>>, width: ptr<function, f32>, e: ptr<function, f32>) -> vec2<f32> {
    var radius_2: f32;
    var dist: f32;
    var param_57: vec2<f32>;
    var param_58: vec2<f32>;
    var param_59: f32;
    var param_60: vec2<f32>;
    var param_61: vec2<f32>;
    var param_62: f32;
    var param_63: vec2<f32>;
    var param_64: vec2<f32>;
    var param_65: f32;

    let _e315 = (*size_1)[0u];
    let _e317 = (*size_1)[1u];
    let _e319 = (*width);
    let _e323 = unnamed.params[5i][0u];
    radius_2 = min(min(_e315, _e317), max(_e319, _e323));
    let _e326 = (*p_3);
    param_57 = _e326;
    let _e327 = (*size_1);
    param_58 = _e327;
    let _e328 = radius_2;
    param_59 = _e328;
    let _e329 = roundBoxvf2vf2f1_((&param_57), (&param_58), (&param_59));
    dist = _e329;
    let _e330 = (*p_3);
    let _e331 = (*e);
    param_60 = (_e330 + vec2<f32>(_e331, 0f));
    let _e334 = (*size_1);
    param_61 = _e334;
    let _e335 = radius_2;
    param_62 = _e335;
    let _e336 = roundBoxvf2vf2f1_((&param_60), (&param_61), (&param_62));
    let _e337 = (*p_3);
    let _e338 = (*e);
    param_63 = (_e337 + vec2<f32>(0f, _e338));
    let _e341 = (*size_1);
    param_64 = _e341;
    let _e342 = radius_2;
    param_65 = _e342;
    let _e343 = roundBoxvf2vf2f1_((&param_63), (&param_64), (&param_65));
    let _e345 = dist;
    return normalize(((vec2<f32>(_e336, _e343) - vec2(_e345)) + vec2(0.000001f)));
}

fn unitef1f1f1_(a_2: ptr<function, f32>, b_2: ptr<function, f32>, softness: ptr<function, f32>) -> f32 {
    var k: f32;
    var t: f32;

    let _e304 = (*softness);
    k = max(_e304, 0.001f);
    let _e306 = (*a_2);
    let _e307 = (*b_2);
    let _e310 = k;
    t = clamp((0.5f + ((0.5f * (_e306 - _e307)) / _e310)), 0f, 1f);
    let _e314 = (*a_2);
    let _e315 = (*b_2);
    let _e316 = t;
    let _e318 = k;
    let _e319 = t;
    let _e321 = t;
    return (mix(_e314, _e315, _e316) - ((_e318 * _e319) * (1f - _e321)));
}

fn neighbori1vf2_(i_1: ptr<function, i32>, p_4: ptr<function, vec2<f32>>) -> f32 {
    var rect: vec4<f32>;
    var param_66: vec2<f32>;
    var param_67: vec2<f32>;
    var param_68: f32;

    let _e305 = (*i_1);
    let _e310 = unnamed.params[(24i + (3i * _e305))];
    rect = _e310;
    let _e311 = (*p_4);
    let _e312 = rect;
    let _e315 = (*i_1);
    param_66 = (_e311 - _e312.xy);
    let _e318 = rect;
    param_67 = _e318.zw;
    let _e323 = unnamed.params[(25i + (3i * _e315))][0u];
    param_68 = _e323;
    let _e324 = roundBoxvf2vf2f1_((&param_66), (&param_67), (&param_68));
    return _e324;
}

fn ownShapevf2_(p_5: ptr<function, vec2<f32>>) -> f32 {
    var r: vec4<f32>;
    var radius_3: f32;
    var local_2: f32;
    var local_3: f32;
    var local_4: f32;
    var d_3: f32;
    var param_69: vec2<f32>;
    var param_70: vec2<f32>;
    var param_71: f32;
    var k_1: f32;
    var reach_1: f32;
    var local_5: f32;
    var param_72: vec2<f32>;
    var param_73: vec2<f32>;
    var param_74: f32;
    var param_75: f32;
    var param_76: f32;
    var param_77: f32;
    var i_2: i32;
    var drop: vec4<f32>;
    var param_78: f32;
    var param_79: f32;
    var param_80: f32;

    let _e325 = unnamed.params[5i];
    r = _e325;
    let _e327 = (*p_5)[0u];
    if (_e327 < 0f) {
        let _e330 = (*p_5)[1u];
        if (_e330 < 0f) {
            let _e333 = r[0u];
            local_3 = _e333;
        } else {
            let _e335 = r[3u];
            local_3 = _e335;
        }
        let _e336 = local_3;
        local_2 = _e336;
    } else {
        let _e338 = (*p_5)[1u];
        if (_e338 < 0f) {
            let _e341 = r[1u];
            local_4 = _e341;
        } else {
            let _e343 = r[2u];
            local_4 = _e343;
        }
        let _e344 = local_4;
        local_2 = _e344;
    }
    let _e345 = local_2;
    radius_3 = _e345;
    let _e346 = (*p_5);
    param_69 = _e346;
    let _e349 = unnamed.params[4i];
    param_70 = _e349.zw;
    let _e351 = radius_3;
    param_71 = _e351;
    let _e352 = roundBoxvf2vf2f1_((&param_69), (&param_70), (&param_71));
    d_3 = _e352;
    let _e356 = unnamed.params[8i][2u];
    if (_e356 > 0f) {
        let _e361 = unnamed.params[9i][1u];
        k_1 = _e361;
        let _e365 = unnamed.params[9i][3u];
        if (_e365 != 0f) {
            let _e370 = unnamed.params[9i][3u];
            if (_e370 > 0f) {
                let _e373 = (*p_5)[0u];
                local_5 = _e373;
            } else {
                let _e375 = (*p_5)[1u];
                local_5 = _e375;
            }
            let _e376 = local_5;
            let _e380 = unnamed.params[9i][2u];
            let _e385 = unnamed.params[9i][3u];
            reach_1 = ((_e376 - _e380) / abs(_e385));
            let _e388 = reach_1;
            let _e389 = reach_1;
            let _e395 = k_1;
            k_1 = (_e395 * exp((0.2f - sqrt(((_e388 * _e389) + 0.04f)))));
        }
        let _e397 = (*p_5);
        let _e400 = unnamed.params[8i];
        param_72 = (_e397 - _e400.xy);
        let _e405 = unnamed.params[8i];
        param_73 = _e405.zw;
        let _e410 = unnamed.params[9i][0u];
        param_74 = _e410;
        let _e411 = roundBoxvf2vf2f1_((&param_72), (&param_73), (&param_74));
        let _e412 = d_3;
        param_75 = _e412;
        param_76 = _e411;
        let _e413 = k_1;
        param_77 = _e413;
        let _e414 = unitef1f1f1_((&param_75), (&param_76), (&param_77));
        d_3 = _e414;
    }
    i_2 = 0i;
    loop {
        let _e415 = i_2;
        if (_e415 < 4i) {
            let _e417 = i_2;
            let _e422 = unnamed.params[7i][3u];
            if (f32(_e417) >= _e422) {
                break;
            }
            let _e424 = i_2;
            let _e428 = unnamed.params[(10i + _e424)];
            drop = _e428;
            let _e429 = (*p_5);
            let _e430 = drop;
            let _e435 = drop[2u];
            let _e437 = d_3;
            param_78 = _e437;
            param_79 = (length((_e429 - _e430.xy)) - _e435);
            let _e439 = drop[3u];
            param_80 = _e439;
            let _e440 = unitef1f1f1_((&param_78), (&param_79), (&param_80));
            d_3 = _e440;
            continue;
        } else {
            break;
        }
        continuing {
            let _e441 = i_2;
            i_2 = (_e441 + 1i);
        }
    }
    let _e443 = d_3;
    return _e443;
}

fn shapevf2_(p_6: ptr<function, vec2<f32>>) -> f32 {
    var d_4: f32;
    var param_81: vec2<f32>;
    var i_3: i32;
    var param_82: i32;
    var param_83: vec2<f32>;
    var param_84: f32;
    var param_85: f32;
    var param_86: f32;

    let _e308 = (*p_6);
    param_81 = _e308;
    let _e309 = ownShapevf2_((&param_81));
    d_4 = _e309;
    i_3 = 0i;
    loop {
        let _e310 = i_3;
        if (_e310 < 4i) {
            let _e312 = i_3;
            let _e317 = unnamed.params[23i][1u];
            if (f32(_e312) >= _e317) {
                break;
            }
            let _e319 = i_3;
            param_82 = _e319;
            let _e320 = (*p_6);
            param_83 = _e320;
            let _e321 = neighbori1vf2_((&param_82), (&param_83));
            let _e322 = i_3;
            let _e328 = unnamed.params[(25i + (3i * _e322))][1u];
            let _e330 = d_4;
            param_84 = _e330;
            param_85 = _e321;
            param_86 = abs(_e328);
            let _e331 = unitef1f1f1_((&param_84), (&param_85), (&param_86));
            d_4 = _e331;
            continue;
        } else {
            break;
        }
        continuing {
            let _e332 = i_3;
            i_3 = (_e332 + 1i);
        }
    }
    let _e334 = d_4;
    return _e334;
}

fn gatherPagevf2_(p_7: ptr<function, vec2<f32>>) -> vec4<f32> {
    var fixedArea: vec4<f32>;
    var param_87: vec2<f32>;
    var param_88: vec2<f32>;
    var param_89: f32;
    var from_: vec2<f32>;
    var inward: vec2<f32>;
    var outside: bool;
    var param_90: vec2<f32>;
    var param_91: vec2<f32>;
    var param_92: f32;
    var at_2: vec2<f32>;
    var param_93: vec2<f32>;
    var local_6: f32;
    var dist_1: f32;
    var span: f32;
    var reach_2: f32;
    var weight_1: f32;
    var dusk: f32;
    var dir_1: vec2<f32>;
    var scale: f32;
    var roll: f32;
    var u_1: f32;
    var crest: f32;
    var param_94: f32;
    var trough: f32;
    var param_95: f32;
    var ring: f32;
    var offset_1: vec2<f32>;
    var haze: f32;
    var param_96: f32;
    var a_3: f32;
    var at_3: vec2<f32>;
    var color: vec3<f32>;
    var param_97: vec2<f32>;
    var param_98: f32;
    var split: vec2<f32>;
    var param_99: vec2<f32>;
    var param_100: f32;
    var param_101: vec2<f32>;
    var param_102: f32;
    var phi_845_: bool;

    let _e342 = unnamed.params[8i];
    fixedArea = _e342;
    let _e344 = fixedArea[2u];
    let _e345 = (_e344 > 0f);
    phi_845_ = _e345;
    if _e345 {
        let _e346 = (*p_7);
        let _e347 = fixedArea;
        let _e351 = fixedArea[2u];
        let _e353 = fixedArea[3u];
        param_87 = (_e346 - _e347.xy);
        let _e355 = fixedArea;
        param_88 = _e355.zw;
        param_89 = min(_e351, _e353);
        let _e357 = roundBoxvf2vf2f1_((&param_87), (&param_88), (&param_89));
        phi_845_ = (_e357 < 0f);
    }
    let _e360 = phi_845_;
    if _e360 {
        let _e364 = unnamed.params[9i][0u];
        if (_e364 <= 0f) {
            return vec4<f32>(0f, 0f, 0f, 0f);
        }
        let _e366 = (*p_7);
        let _e367 = fixedArea;
        from_ = (_e366 - _e367.xy);
        let _e370 = from_;
        let _e374 = unnamed.params[9i][0u];
        inward = (_e370 * (1f + (0.16f * _e374)));
        let _e379 = fixedArea[2u];
        let _e381 = fixedArea[3u];
        let _e383 = inward;
        param_90 = _e383;
        let _e384 = fixedArea;
        param_91 = _e384.zw;
        param_92 = min(_e379, _e381);
        let _e386 = roundBoxvf2vf2f1_((&param_90), (&param_91), (&param_92));
        outside = (_e386 > 0f);
        let _e388 = fixedArea;
        let _e390 = inward;
        at_2 = (_e388.xy + _e390);
        let _e392 = at_2;
        param_93 = _e392;
        let _e393 = readPagevf2_((&param_93));
        let _e394 = outside;
        if _e394 {
            let _e398 = unnamed.params[9i][1u];
            local_6 = (1f - _e398);
        } else {
            local_6 = 1f;
        }
        let _e400 = local_6;
        let _e401 = (_e393 * _e400);
        return vec4<f32>(_e401.x, _e401.y, _e401.z, 1f);
    }
    let _e406 = (*p_7);
    dist_1 = length(_e406);
    let _e411 = unnamed.params[4i][3u];
    span = max(1f, _e411);
    let _e416 = unnamed.params[5i][3u];
    reach_2 = _e416;
    let _e417 = reach_2;
    let _e419 = reach_2;
    let _e420 = dist_1;
    weight_1 = (1f - smoothstep((0.6f * _e417), _e419, _e420));
    let _e426 = unnamed.params[9i][1u];
    let _e427 = span;
    let _e429 = reach_2;
    let _e430 = dist_1;
    dusk = (_e426 * smoothstep((0.1f * _e427), _e429, _e430));
    let _e433 = weight_1;
    if (_e433 <= 0f) {
        let _e435 = dusk;
        return vec4<f32>(0f, 0f, 0f, _e435);
    }
    let _e437 = (*p_7);
    let _e438 = dist_1;
    dir_1 = (_e437 / vec2(max(_e438, 0.001f)));
    let _e442 = span;
    scale = clamp((_e442 / 600f), 0.25f, 1f);
    let _e445 = dist_1;
    let _e450 = unnamed.params[7i][1u];
    let _e451 = span;
    roll = exp((-(_e445) / (_e450 * _e451)));
    let _e455 = dist_1;
    let _e459 = unnamed.params[5i][1u];
    let _e465 = unnamed.params[7i][3u];
    let _e468 = reach_2;
    u_1 = ((((_e455 - _e459) * 2f) * sqrt(_e465)) / _e468);
    let _e470 = u_1;
    param_94 = _e470;
    let _e471 = squaref1_((&param_94));
    crest = exp(-(_e471));
    let _e474 = u_1;
    param_95 = ((_e474 + 2.6f) / 1.4f);
    let _e477 = squaref1_((&param_95));
    trough = exp(-(_e477));
    let _e483 = unnamed.params[5i][2u];
    let _e484 = scale;
    ring = (_e483 * _e484);
    let _e486 = (*p_7);
    let _e490 = unnamed.params[5i][0u];
    let _e494 = unnamed.params[7i][0u];
    let _e496 = roll;
    let _e499 = dir_1;
    let _e500 = crest;
    let _e504 = unnamed.params[6i][1u];
    let _e506 = trough;
    let _e510 = unnamed.params[6i][2u];
    let _e514 = ring;
    offset_1 = ((_e486 * ((_e490 * _e494) * _e496)) - ((_e499 * ((_e500 * _e504) - (_e506 * _e510))) * _e514));
    let _e520 = unnamed.params[6i][0u];
    let _e521 = scale;
    let _e523 = roll;
    let _e525 = roll;
    let _e527 = span;
    let _e530 = dist_1;
    haze = ((((_e520 * _e521) * _e523) * _e525) * smoothstep(48f, (48f + (_e527 * 0.22f)), _e530));
    let _e536 = unnamed.params[6i][3u];
    let _e537 = ring;
    let _e539 = u_1;
    param_96 = (((_e539 * 0.5f) + 0.2f) / 0.9f);
    let _e543 = squaref1_((&param_96));
    let _e547 = haze;
    haze = (_e547 + ((_e536 * _e537) * exp(-(_e543))));
    let _e549 = offset_1;
    let _e551 = haze;
    let _e553 = weight_1;
    a_3 = smoothstep(0.2f, 1.2f, ((length(_e549) + _e551) * _e553));
    let _e556 = a_3;
    if (_e556 <= 0f) {
        let _e558 = dusk;
        return vec4<f32>(0f, 0f, 0f, _e558);
    }
    let _e560 = (*p_7);
    let _e561 = offset_1;
    let _e562 = weight_1;
    at_3 = (_e560 + (_e561 * _e562));
    let _e565 = haze;
    let _e566 = weight_1;
    let _e568 = at_3;
    param_97 = _e568;
    param_98 = (_e565 * _e566);
    let _e569 = frostvf2f1_((&param_97), (&param_98));
    color = _e569;
    let _e570 = dir_1;
    let _e571 = crest;
    let _e573 = ring;
    let _e578 = unnamed.params[7i][2u];
    let _e580 = weight_1;
    split = ((((_e570 * _e571) * _e573) * _e578) * _e580);
    let _e582 = split;
    let _e583 = split;
    if (dot(_e582, _e583) > 0.09f) {
        let _e586 = at_3;
        let _e587 = split;
        let _e589 = haze;
        let _e590 = weight_1;
        param_99 = (_e586 + _e587);
        param_100 = (_e589 * _e590);
        let _e592 = frostvf2f1_((&param_99), (&param_100));
        color[0u] = _e592.x;
        let _e595 = at_3;
        let _e596 = split;
        let _e598 = haze;
        let _e599 = weight_1;
        param_101 = (_e595 - _e596);
        param_102 = (_e598 * _e599);
        let _e601 = frostvf2f1_((&param_101), (&param_102));
        color[2u] = _e601.z;
    }
    let _e604 = color;
    let _e605 = a_3;
    let _e607 = dusk;
    let _e609 = ((_e604 * _e605) * (1f - _e607));
    let _e610 = a_3;
    let _e611 = dusk;
    let _e612 = a_3;
    return vec4<f32>(_e609.x, _e609.y, _e609.z, (_e610 + (_e611 * (1f - _e612))));
}

fn toastHeadvf2_(p_8: ptr<function, vec2<f32>>) -> vec4<f32> {
    var x_1: f32;
    var y_1: f32;
    var progress: vec2<f32>;
    var variance: f32;
    var i_4: i32;
    var mask: vec2<f32>;
    var sigma_2: f32;
    var alpha: f32;
    var param_103: vec2<f32>;
    var param_104: f32;

    let _e311 = (*p_8)[0u];
    let _e315 = unnamed.params[4i][3u];
    let _e317 = (*p_8)[0u];
    x_1 = min(_e311, (_e315 - _e317));
    let _e321 = (*p_8)[1u];
    let _e325 = unnamed.params[5i][0u];
    let _e327 = (*p_8)[1u];
    y_1 = min(_e321, (_e325 - _e327));
    let _e330 = x_1;
    let _e333 = (*p_8)[1u];
    progress = (vec2<f32>((_e330 / 143f), (_e333 / 120f)) * 4f);
    variance = 0f;
    i_4 = 0i;
    loop {
        let _e337 = i_4;
        if (_e337 < 4i) {
            let _e339 = progress;
            let _e340 = i_4;
            mask = clamp((_e339 - vec2(f32(_e340))), vec2<f32>(0f, 0f), vec2<f32>(1f, 1f));
            let _e345 = i_4;
            let _e347 = i_4;
            let _e352 = mask[0u];
            let _e355 = mask[1u];
            let _e357 = variance;
            variance = (_e357 + ((f32(((_e345 + 1i) * (_e347 + 1i))) * _e352) * _e355));
            continue;
        } else {
            break;
        }
        continuing {
            let _e359 = i_4;
            i_4 = (_e359 + 1i);
        }
    }
    let _e364 = unnamed.params[5i][1u];
    let _e365 = variance;
    sigma_2 = (_e364 * sqrt((_e365 / 30f)));
    let _e372 = unnamed.params[5i][2u];
    let _e373 = y_1;
    let _e376 = sigma_2;
    alpha = ((_e372 * smoothstep(0f, 20f, _e373)) * smoothstep(0f, 0.9f, _e376));
    let _e379 = (*p_8);
    param_103 = _e379;
    let _e380 = sigma_2;
    param_104 = _e380;
    let _e381 = frostvf2f1_((&param_103), (&param_104));
    let _e382 = alpha;
    let _e383 = (_e381 * _e382);
    let _e384 = alpha;
    return vec4<f32>(_e383.x, _e383.y, _e383.z, _e384);
}

fn main_1() {
    var px: vec2<f32>;
    var p_9: vec2<f32>;
    var param_105: vec2<f32>;
    var param_106: vec2<f32>;
    var halfSize_1: vec2<f32>;
    var n: vec2<f32>;
    var unit: f32;
    var aa: f32;
    var mine: f32;
    var param_107: vec2<f32>;
    var d_5: f32;
    var cover: f32;
    var share: f32;
    var nearbyGlow: f32;
    var bevel: f32;
    var tint: vec4<f32>;
    var total: f32;
    var colors: f32;
    var clearBody: bool;
    var i_5: i32;
    var other: f32;
    var param_108: i32;
    var param_109: vec2<f32>;
    var peer: vec4<f32>;
    var k_2: f32;
    var param_110: f32;
    var param_111: f32;
    var param_112: f32;
    var side_1: f32;
    var local_7: f32;
    var t_1: f32;
    var w: f32;
    var pigment: vec4<f32>;
    var local_8: f32;
    var mask_1: f32;
    var shadow: vec4<f32>;
    var command: bool;
    var coat: f32;
    var vertical: f32;
    var fall: f32;
    var shade: f32;
    var contact: f32;
    var param_113: vec2<f32>;
    var ambient: f32;
    var param_114: vec2<f32>;
    var outside_1: vec4<f32>;
    var inset_1: vec2<f32>;
    var side_2: f32;
    var edgeDistance: f32;
    var lift: f32;
    var dark_1: bool;
    var curve: vec2<f32>;
    var diagonal: f32;
    var profile: vec4<f32>;
    var distanceToEdge: f32;
    var y_2: f32;
    var wall_1: f32;
    var alpha_1: f32;
    var local_9: f32;
    var phase: vec2<f32>;
    var band_1: f32;
    var incidence: f32;
    var scatter: f32;
    var lineWidth: f32;
    var edgeAA: f32;
    var verticalEdge: f32;
    var graze: f32;
    var glint: vec4<f32>;
    var radial: vec2<f32>;
    var glow: f32;
    var page: vec3<f32>;
    var halo: f32;
    var lum: f32;
    var gain: f32;
    var peak: f32;
    var alpha_2: f32;
    var opacity: f32;
    var edge_1: f32;
    var slope: f32;
    var e_1: f32;
    var dir_2: vec2<f32>;
    var param_115: vec2<f32>;
    var param_116: vec2<f32>;
    var optical: vec4<f32>;
    var extra: i32;
    var lighting: vec4<f32>;
    var local_10: vec4<f32>;
    var tuning: vec4<f32>;
    var local_11: vec4<f32>;
    var t_2: f32;
    var thickness: f32;
    var edge_2: f32;
    var bezel: bool;
    var width_1: f32;
    var depth: f32;
    var pull: f32;
    var bend: vec2<f32>;
    var param_117: vec2<f32>;
    var param_118: vec2<f32>;
    var param_119: f32;
    var param_120: f32;
    var depth_1: f32;
    var ring_1: f32;
    var view: vec2<f32>;
    var way: vec2<f32>;
    var param_121: vec2<f32>;
    var param_122: vec2<f32>;
    var param_123: f32;
    var param_124: f32;
    var zoom: f32;
    var local_12: f32;
    var at_4: vec2<f32>;
    var glass_1: vec3<f32>;
    var surface_1: vec4<f32>;
    var thumb: bool;
    var pigment_1: vec3<f32>;
    var local_13: vec3<f32>;
    var local_14: vec3<f32>;
    var param_125: vec2<f32>;
    var param_126: vec2<f32>;
    var param_127: vec2<f32>;
    var param_128: f32;
    var param_129: f32;
    var rimBlur: f32;
    var sigma_3: f32;
    var param_130: vec2<f32>;
    var param_131: f32;
    var lod: f32;
    var local_15: f32;
    var clear_1: vec3<f32>;
    var param_132: vec2<f32>;
    var param_133: f32;
    var split_1: vec2<f32>;
    var param_134: vec2<f32>;
    var param_135: f32;
    var param_136: vec2<f32>;
    var param_137: f32;
    var local_16: vec3<f32>;
    var color_1: vec3<f32>;
    var value_1: f32;
    var reflected: f32;
    var param_138: vec2<f32>;
    var param_139: bool;
    var param_140: bool;
    var param_141: f32;
    var param_142: f32;
    var high: f32;
    var lip_1: f32;
    var turn: f32;
    var dispersion: f32;
    var local_17: f32;
    var under_1: vec3<f32>;
    var resolved: vec3<f32>;
    var covered: vec3<f32>;
    var spill: f32;
    var up: f32;
    var down: f32;
    var right: f32;
    var left: f32;
    var light_1: f32;
    var top: f32;
    var reflection: vec3<f32>;
    var ratio: f32;
    var inner: f32;
    var param_143: f32;
    var param_144: f32;
    var param_145: f32;
    var param_146: f32;
    var rimSize: f32;
    var rim_2: f32;
    var specular: f32;
    var param_147: f32;
    var param_148: f32;
    var param_149: f32;
    var param_150: f32;
    var front_1: f32;
    var lean: f32;
    var param_151: f32;
    var shine: f32;
    var bounce: vec3<f32>;
    var param_152: vec2<f32>;
    var param_153: vec3<f32>;
    var param_154: vec2<f32>;
    var param_155: vec2<f32>;
    var param_156: f32;
    var param_157: f32;
    var param_158: f32;
    var param_159: f32;
    var param_160: f32;
    var warm: f32;
    var value_2: f32;
    var press: vec4<f32>;
    var white: f32;
    var interior: f32;
    var line: vec4<f32>;
    var stroke: vec4<f32>;
    var aim: f32;
    var across_2: f32;
    var phi_2498_: bool;
    var phi_2630_: bool;
    var phi_2831_: bool;
    var phi_2837_: bool;
    var phi_2843_: bool;
    var phi_3001_: bool;
    var phi_3046_: bool;
    var phi_3222_: bool;
    var phi_3565_: bool;
    var phi_3766_: bool;
    var phi_3799_: bool;

    let _e497 = gl_FragCoord_1;
    px = _e497.xy;
    let _e499 = px;
    let _e502 = unnamed.params[1i];
    let _e507 = unnamed.params[0i];
    let _e512 = unnamed.params[4i];
    p_9 = (((_e499 - _e502.xy) / _e507.zw) - _e512.xy);
    let _e518 = unnamed.params[4i][2u];
    if (_e518 == -2f) {
        let _e520 = p_9;
        param_105 = _e520;
        let _e521 = toastHeadvf2_((&param_105));
        outputColor = _e521;
        return;
    }
    let _e525 = unnamed.params[4i][2u];
    if (_e525 == -1f) {
        let _e527 = p_9;
        param_106 = _e527;
        let _e528 = gatherPagevf2_((&param_106));
        outputColor = _e528;
        return;
    }
    let _e531 = unnamed.params[4i];
    halfSize_1 = _e531.zw;
    let _e533 = p_9;
    let _e534 = halfSize_1;
    n = (_e533 / _e534);
    let _e539 = unnamed.params[7i][0u];
    unit = _e539;
    let _e543 = unnamed.params[0i][2u];
    let _e547 = unnamed.params[0i][3u];
    aa = (1f / min(_e543, _e547));
    let _e550 = p_9;
    param_107 = _e550;
    let _e551 = ownShapevf2_((&param_107));
    mine = _e551;
    let _e552 = mine;
    d_5 = _e552;
    cover = 1f;
    share = 1f;
    nearbyGlow = 0f;
    let _e556 = unnamed.params[14i][0u];
    bevel = _e556;
    let _e559 = unnamed.params[6i];
    tint = _e559;
    let _e563 = unnamed.params[23i][1u];
    if (_e563 > 0f) {
        total = 1f;
        colors = 1f;
        let _e566 = tint[3u];
        clearBody = (_e566 < 1f);
        i_5 = 0i;
        loop {
            let _e568 = i_5;
            if (_e568 < 4i) {
                let _e570 = i_5;
                let _e575 = unnamed.params[23i][1u];
                if (f32(_e570) >= _e575) {
                    break;
                }
                let _e577 = i_5;
                param_108 = _e577;
                let _e578 = p_9;
                param_109 = _e578;
                let _e579 = neighbori1vf2_((&param_108), (&param_109));
                other = _e579;
                let _e580 = i_5;
                let _e585 = unnamed.params[(25i + (3i * _e580))];
                peer = _e585;
                let _e587 = peer[1u];
                k_2 = abs(_e587);
                let _e589 = d_5;
                param_110 = _e589;
                let _e590 = other;
                param_111 = _e590;
                let _e591 = k_2;
                param_112 = _e591;
                let _e592 = unitef1f1f1_((&param_110), (&param_111), (&param_112));
                d_5 = _e592;
                let _e593 = mine;
                let _e594 = other;
                side_1 = (_e593 - _e594);
                let _e596 = share;
                let _e597 = side_1;
                let _e598 = aa;
                share = min(_e596, clamp((0.5f - (_e597 / (4f * _e598))), 0f, 1f));
                let _e605 = peer[1u];
                if (_e605 > 0f) {
                    let _e607 = side_1;
                    let _e608 = aa;
                    local_7 = step(_e607, (4f + (2f * _e608)));
                } else {
                    let _e612 = side_1;
                    local_7 = (1f - smoothstep(-4f, 4f, _e612));
                }
                let _e615 = local_7;
                let _e616 = cover;
                cover = (_e616 * _e615);
                let _e618 = side_1;
                let _e619 = k_2;
                t_1 = clamp((0.5f + (_e618 / _e619)), 0f, 1f);
                let _e623 = t_1;
                let _e624 = t_1;
                w = (_e623 / max((1f - _e624), 0.0001f));
                let _e628 = w;
                let _e629 = total;
                total = (_e629 + _e628);
                let _e631 = w;
                let _e633 = peer[2u];
                let _e635 = bevel;
                bevel = (_e635 + (_e631 * _e633));
                let _e637 = i_5;
                let _e642 = unnamed.params[(26i + (3i * _e637))];
                pigment = _e642;
                let _e643 = clearBody;
                let _e645 = pigment[3u];
                if (_e643 != (_e645 < 1f)) {
                    let _e648 = clearBody;
                    if _e648 {
                        let _e649 = t_1;
                        local_8 = min(1f, (2f * _e649));
                    } else {
                        local_8 = 0f;
                    }
                    let _e652 = local_8;
                    t_1 = _e652;
                    let _e653 = t_1;
                    let _e654 = t_1;
                    w = (_e653 / max((1f - _e654), 0.0001f));
                }
                let _e658 = w;
                let _e659 = pigment;
                let _e661 = tint;
                tint = (_e661 + (_e659 * _e658));
                let _e663 = w;
                let _e664 = colors;
                colors = (_e664 + _e663);
                let _e667 = peer[3u];
                let _e668 = side_1;
                let _e673 = halfSize_1[1u];
                let _e678 = nearbyGlow;
                nearbyGlow = (_e678 + (_e667 * exp((-(max(0f, -(_e668))) / max(_e673, 0.5f)))));
                continue;
            } else {
                break;
            }
            continuing {
                let _e680 = i_5;
                i_5 = (_e680 + 1i);
            }
        }
        let _e682 = colors;
        let _e683 = tint;
        tint = (_e683 / vec4(_e682));
        let _e686 = total;
        let _e687 = bevel;
        bevel = (_e687 / _e686);
    }
    let _e689 = aa;
    let _e691 = aa;
    let _e692 = d_5;
    mask_1 = (1f - smoothstep(-(_e689), _e691, _e692));
    let _e697 = unnamed.params[15i];
    shadow = _e697;
    let _e699 = shadow[3u];
    command = (_e699 < 0f);
    let _e702 = shadow[3u];
    coat = clamp((-1f - _e702), 0f, 0.75f);
    let _e706 = n[1u];
    vertical = (0.08f + (smoothstep(-0.1f, 0.9f, _e706) * 0.92f));
    let _e710 = unit;
    let _e712 = unit;
    let _e714 = d_5;
    let _e717 = shadow[3u];
    fall = mix(smoothstep((-4f * _e710), (14f * _e712), _e714), 1f, max(0f, _e717));
    shade = 0f;
    let _e721 = shadow[0u];
    let _e723 = fall;
    if ((_e721 > 0f) && (_e723 > 0f)) {
        let _e726 = p_9;
        let _e728 = shadow[2u];
        param_113 = (_e726 - vec2<f32>(0f, _e728));
        let _e731 = shapevf2_((&param_113));
        contact = _e731;
        let _e732 = p_9;
        let _e734 = shadow[2u];
        param_114 = (_e732 - vec2<f32>(0f, (_e734 * 1.6f)));
        let _e738 = shapevf2_((&param_114));
        ambient = _e738;
        let _e740 = shadow[0u];
        let _e741 = vertical;
        let _e743 = fall;
        let _e745 = unit;
        let _e748 = shadow[1u];
        let _e749 = contact;
        let _e752 = unit;
        let _e755 = shadow[1u];
        let _e757 = ambient;
        shade = min(0.85f, (((_e740 * _e741) * _e743) * ((2f - smoothstep((-6f * _e745), _e748, _e749)) - smoothstep((-10f * _e752), (1.5f * _e755), _e757))));
    }
    let _e762 = shade;
    outside_1 = vec4<f32>(0f, 0f, 0f, (1f - pow((1f - _e762), 0.45454547f)));
    let _e767 = halfSize_1;
    let _e768 = p_9;
    let _e772 = halfSize_1[1u];
    inset_1 = ((_e767 - abs(_e768)) * (12f / _e772));
    side_2 = 0f;
    let _e775 = d_5;
    let _e776 = aa;
    edgeDistance = (_e775 / _e776);
    let _e779 = halfSize_1[1u];
    let _e780 = unit;
    lift = clamp((((_e779 / max((60f * _e780), 0.001f)) - 1f) * 25f), 0f, 1f);
    let _e787 = command;
    if _e787 {
        let _e789 = tint[0u];
        dark_1 = (_e789 > 0.5f);
        let _e791 = inset_1;
        curve = max(vec2<f32>(0f, 0f), (vec2<f32>(6f, 6f) - _e791));
        let _e795 = curve[0u];
        let _e796 = curve;
        side_2 = (_e795 / max(0.001f, length(_e796)));
        let _e800 = side_2;
        let _e802 = side_2;
        diagonal = ((4f * _e800) * (1f - _e802));
        let _e805 = dark_1;
        profile = select(vec4<f32>(1.2008f, 0.0115f, 0.1043f, 0.105f), vec4<f32>(1.2822f, 0.4458f, 0.5639f, 0.0637f), _e805);
        let _e807 = edgeDistance;
        let _e809 = profile[1u];
        let _e812 = profile[2u];
        let _e813 = side_2;
        let _e817 = profile[3u];
        let _e818 = diagonal;
        distanceToEdge = (((_e807 - _e809) + (_e812 * _e813)) - (_e817 * _e818));
        let _e821 = distanceToEdge;
        let _e823 = profile[0u];
        mask_1 = clamp((0.5f - (_e821 * _e823)), 0f, 1f);
        let _e827 = dark_1;
        let _e829 = mask_1;
        let _e831 = mask_1;
        let _e834 = mask_1;
        let _e838 = mask_1;
        mask_1 = (_e838 - (((select(0.2286f, 0.6351f, _e827) * _e829) * (1f - _e831)) * ((2f * _e834) - 1f)));
        let _e841 = inset_1[1u];
        y_2 = clamp((_e841 / 12f), 0f, 1f);
        let _e844 = y_2;
        let _e845 = y_2;
        wall_1 = (_e844 * (2f - _e845));
        let _e848 = dark_1;
        if _e848 {
            let _e849 = wall_1;
            local_9 = (0.1062f + (0.0985f * _e849));
        } else {
            let _e852 = wall_1;
            local_9 = (0.0968f + (0.0874f * _e852));
        }
        let _e855 = local_9;
        alpha_1 = _e855;
        let _e857 = p_9[1u];
        if (_e857 > 0f) {
            let _e859 = dark_1;
            let _e861 = alpha_1;
            alpha_1 = (_e861 + select(0.0107f, 0.0079f, _e859));
        }
        let _e863 = px;
        let _e868 = p_9;
        phase = (((fract((_e863 * 0.5f)) - vec2(0.5f)) * sign(_e868)) * 4f);
        let _e872 = edgeDistance;
        let _e874 = edgeDistance;
        band_1 = (smoothstep(0.04f, 0.36f, _e872) * (1f - smoothstep(0.53f, 0.98f, _e874)));
        let _e878 = edgeDistance;
        incidence = (1f - smoothstep(0.25f, 0.51f, _e878));
        let _e882 = phase[0u];
        let _e885 = phase[1u];
        let _e888 = incidence;
        let _e892 = side_2;
        scatter = (((-(_e882) + (_e885 * 0.62f)) + (1.2f * (1f - _e888))) + (1.3f * (_e892 - 0.7f)));
        let _e896 = dark_1;
        if _e896 {
            let _e897 = incidence;
            let _e900 = phase[0u];
            let _e902 = scatter;
            scatter = (_e902 - ((1.84f * _e897) * _e900));
        }
        let _e904 = aa;
        let _e906 = band_1;
        let _e908 = scatter;
        let _e910 = dark_1;
        let _e913 = alpha_1;
        alpha_1 = (_e913 - (((min(1f, _e904) * _e906) * _e908) * select(0.004f, 0.036f, _e910)));
        let _e915 = dark_1;
        let _e917 = aa;
        lineWidth = (select(1.1583f, 1.4352f, _e915) / _e917);
        let _e919 = dark_1;
        edgeAA = select(0.4385f, 0.3796f, _e919);
        let _e922 = outside_1[3u];
        let _e923 = alpha_1;
        let _e924 = lineWidth;
        let _e925 = edgeAA;
        let _e927 = lineWidth;
        let _e928 = edgeAA;
        let _e930 = edgeDistance;
        outside_1[3u] = max(_e922, (_e923 * (1f - smoothstep((_e924 - _e925), (_e927 + _e928), _e930))));
        let _e936 = side_2;
        verticalEdge = smoothstep(0f, 1f, _e936);
        let _e938 = dark_1;
        if _e938 {
            let _e940 = inset_1[1u];
            let _e941 = aa;
            let _e945 = mask_1;
            mask_1 = (_e945 * clamp((0.5f + (_e940 / _e941)), 0f, 1f));
            let _e948 = outside_1[3u];
            let _e949 = verticalEdge;
            let _e951 = edgeDistance;
            let _e956 = inset_1[0u];
            let _e958 = inset_1[1u];
            let _e961 = aa;
            outside_1[3u] = mix(_e948, ((0.68f * _e949) * (1f - smoothstep(0.55f, 1.45f, _e951))), smoothstep(0f, 0.43f, (-(min(_e956, _e958)) / _e961)));
        } else {
            let _e966 = verticalEdge;
            let _e970 = inset_1[0u];
            let _e972 = inset_1[1u];
            let _e975 = aa;
            let _e979 = edgeDistance;
            let _e984 = outside_1[3u];
            outside_1[3u] = (_e984 + ((((0.093f * _e966) - 0.015f) * smoothstep(0f, 0.45f, (-(min(_e970, _e972)) / _e975))) * (1f - smoothstep(0.55f, 1.45f, _e979))));
            let _e987 = edgeDistance;
            graze = smoothstep(0.48f, 1.24f, _e987);
            let _e989 = verticalEdge;
            let _e991 = lift;
            let _e996 = outside_1[3u];
            outside_1[3u] = (_e996 * (1f - (mix(0.66f, 0.24f, _e989) * smoothstep(0f, 0.62f, _e991))));
            let _e999 = graze;
            let _e1001 = lift;
            let _e1005 = outside_1[3u];
            outside_1[3u] = (_e1005 * (1f - ((0.9f * _e999) * _e1001)));
        }
    }
    let _e1010 = unnamed.params[19i];
    glint = _e1010;
    let _e1011 = p_9;
    let _e1012 = glint;
    let _e1016 = glint[2u];
    radial = ((_e1011 - _e1012.xy) / vec2(max(_e1016, 1f)));
    let _e1021 = glint[3u];
    let _e1022 = radial;
    let _e1023 = radial;
    let _e1028 = nearbyGlow;
    glow = ((_e1021 * exp(-(dot(_e1022, _e1023)))) + _e1028);
    let _e1030 = glow;
    let _e1031 = (_e1030 > 0f);
    phi_2498_ = _e1031;
    if _e1031 {
        let _e1035 = unnamed.params[23i][0u];
        phi_2498_ = (_e1035 > 0f);
    }
    let _e1038 = phi_2498_;
    if _e1038 {
        let _e1041 = unnamed.params[22i];
        page = _e1041.xyz;
        let _e1043 = glow;
        let _e1047 = unnamed.params[23i][0u];
        let _e1049 = d_5;
        let _e1052 = unit;
        halo = ((_e1043 * _e1047) * exp((-(max(0f, _e1049)) / max((_e1052 * 28f), 0.5f))));
        let _e1058 = unit;
        let _e1060 = unit;
        let _e1062 = d_5;
        let _e1065 = halo;
        halo = (_e1065 * (1f - smoothstep((26f * _e1058), (55f * _e1060), _e1062)));
        let _e1067 = page;
        lum = max(dot(_e1067, vec3<f32>(0.2126f, 0.7152f, 0.0722f)), 0.0001f);
        let _e1070 = lum;
        let _e1071 = halo;
        let _e1075 = lum;
        gain = ((pow(_e1070, (1f / (1f + _e1071))) / _e1075) - 1f);
        let _e1079 = page[0u];
        let _e1081 = page[1u];
        let _e1083 = page[2u];
        peak = max(_e1079, max(_e1081, _e1083));
        let _e1086 = gain;
        let _e1087 = peak;
        let _e1089 = peak;
        alpha_2 = clamp(((_e1086 * _e1087) / max(0.001f, (1f - _e1089))), 0f, 1f);
        let _e1094 = outside_1;
        let _e1095 = alpha_2;
        let _e1098 = page;
        let _e1099 = alpha_2;
        let _e1100 = peak;
        let _e1103 = (_e1098 * (_e1099 / max(_e1100, 0.001f)));
        let _e1104 = alpha_2;
        outside_1 = ((_e1094 * (1f - _e1095)) + vec4<f32>(_e1103.x, _e1103.y, _e1103.z, _e1104));
    }
    let _e1113 = unnamed.params[2i][0u];
    let _e1117 = unnamed.params[7i][2u];
    opacity = (_e1113 * _e1117);
    let _e1119 = share;
    let _e1120 = outside_1;
    outside_1 = (_e1120 * _e1119);
    let _e1122 = coat;
    if (_e1122 > 0f) {
        let _e1124 = inset_1;
        edge_1 = (length(max(vec2<f32>(0f, 0f), (vec2<f32>(6f, 6f) - _e1124))) - 6f);
        let _e1129 = side_2;
        let _e1131 = side_2;
        slope = (1f - (0.36f * min(1f, ((4.8f * _e1129) * (1f - _e1131)))));
        let _e1137 = slope;
        let _e1138 = edge_1;
        let _e1140 = aa;
        let _e1144 = coat;
        coat = (_e1144 * clamp((0.5f - ((_e1137 * _e1138) / _e1140)), 0f, 1f));
    }
    let _e1146 = cover;
    let _e1147 = (_e1146 <= 0f);
    phi_2630_ = _e1147;
    if !(_e1147) {
        let _e1149 = mask_1;
        let _e1151 = coat;
        phi_2630_ = ((_e1149 <= 0f) && (_e1151 <= 0f));
    }
    let _e1155 = phi_2630_;
    if _e1155 {
        let _e1156 = outside_1;
        let _e1157 = opacity;
        let _e1159 = mask_1;
        outputColor = ((_e1156 * _e1157) * (1f - _e1159));
        return;
    }
    let _e1162 = unit;
    e_1 = max(0.1f, (1.25f * _e1162));
    let _e1165 = p_9;
    let _e1166 = e_1;
    param_115 = (_e1165 + vec2<f32>(_e1166, 0f));
    let _e1169 = shapevf2_((&param_115));
    let _e1170 = p_9;
    let _e1171 = e_1;
    param_116 = (_e1170 + vec2<f32>(0f, _e1171));
    let _e1174 = shapevf2_((&param_116));
    let _e1176 = d_5;
    dir_2 = normalize(((vec2<f32>(_e1169, _e1174) - vec2(_e1176)) + vec2(0.000001f)));
    let _e1184 = unnamed.params[14i];
    optical = _e1184;
    let _e1188 = unnamed.params[23i][3u];
    extra = i32(max(0f, -(_e1188)));
    let _e1192 = extra;
    if (_e1192 > 0i) {
        let _e1194 = extra;
        let _e1198 = unnamed.params[(_e1194 + 1i)];
        local_10 = _e1198;
    } else {
        local_10 = vec4<f32>(1f, 1f, 1f, 1f);
    }
    let _e1199 = local_10;
    lighting = _e1199;
    let _e1200 = extra;
    if (_e1200 > 0i) {
        let _e1202 = extra;
        let _e1206 = unnamed.params[(_e1202 + 2i)];
        local_11 = _e1206;
    } else {
        local_11 = vec4<f32>(1f, 10f, 0.35f, 2.2f);
    }
    let _e1207 = local_11;
    tuning = _e1207;
    let _e1208 = d_5;
    let _e1210 = bevel;
    t_2 = pow(clamp((-(_e1208) / _e1210), 0f, 1f), 0.71428573f);
    let _e1214 = t_2;
    let _e1215 = t_2;
    thickness = sqrt(max(0f, (_e1214 * (2f - _e1215))));
    let _e1220 = bevel;
    let _e1224 = unnamed.params[20i][0u];
    let _e1226 = d_5;
    edge_2 = (1f - smoothstep(0f, (_e1220 * _e1224), -(_e1226)));
    let _e1233 = unnamed.params[18i][2u];
    bezel = (_e1233 < 0f);
    let _e1235 = bezel;
    if _e1235 {
        let _e1239 = unnamed.params[18i][2u];
        width_1 = -(_e1239);
        let _e1241 = d_5;
        let _e1243 = width_1;
        depth = clamp((-(_e1241) / _e1243), 0f, 1f);
        let _e1247 = optical[1u];
        let _e1248 = depth;
        let _e1249 = depth;
        pull = (_e1247 * (1f - sqrt((_e1248 * (2f - _e1249)))));
        let _e1255 = p_9;
        param_117 = _e1255;
        let _e1256 = halfSize_1;
        param_118 = _e1256;
        let _e1257 = width_1;
        param_119 = _e1257;
        let _e1258 = e_1;
        param_120 = _e1258;
        let _e1259 = fieldNormalvf2vf2f1f1_((&param_117), (&param_118), (&param_119), (&param_120));
        let _e1261 = pull;
        bend = (-(_e1259) * _e1261);
    } else {
        let _e1266 = unnamed.params[18i][2u];
        if (_e1266 > 0f) {
            let _e1269 = halfSize_1[0u];
            let _e1271 = halfSize_1[1u];
            let _e1276 = unnamed.params[20i][0u];
            depth_1 = max((min(_e1269, _e1271) * _e1276), 0.01f);
            let _e1279 = d_5;
            let _e1281 = depth_1;
            let _e1288 = unnamed.params[20i][1u];
            ring_1 = pow(clamp((1f - (abs(_e1279) / _e1281)), 0f, 1f), _e1288);
            let _e1292 = unnamed.params[0i];
            let _e1296 = unnamed.params[0i];
            view = (_e1292.xy / _e1296.zw);
            let _e1299 = p_9;
            let _e1301 = p_9;
            let _e1306 = ring_1;
            let _e1311 = unnamed.params[18i][2u];
            let _e1313 = view;
            bend = ((((-(_e1299) / vec2(max(length(_e1301), 0.01f))) * _e1306) * _e1311) * _e1313);
            let _e1315 = ring_1;
            edge_2 = _e1315;
        } else {
            let _e1316 = dir_2;
            way = _e1316;
            let _e1317 = extra;
            let _e1318 = (_e1317 > 0i);
            phi_2831_ = _e1318;
            if _e1318 {
                let _e1319 = bevel;
                let _e1323 = unnamed.params[20i][0u];
                let _e1328 = unnamed.params[5i][0u];
                phi_2831_ = ((_e1319 * _e1323) > _e1328);
            }
            let _e1331 = phi_2831_;
            phi_2837_ = _e1331;
            if _e1331 {
                let _e1335 = unnamed.params[7i][3u];
                phi_2837_ = (_e1335 == 0f);
            }
            let _e1338 = phi_2837_;
            phi_2843_ = _e1338;
            if _e1338 {
                let _e1342 = unnamed.params[8i][2u];
                phi_2843_ = (_e1342 == 0f);
            }
            let _e1345 = phi_2843_;
            if _e1345 {
                let _e1346 = bevel;
                let _e1350 = unnamed.params[20i][0u];
                let _e1352 = p_9;
                param_121 = _e1352;
                let _e1353 = halfSize_1;
                param_122 = _e1353;
                param_123 = (_e1346 * _e1350);
                let _e1354 = e_1;
                param_124 = _e1354;
                let _e1355 = fieldNormalvf2vf2f1f1_((&param_121), (&param_122), (&param_123), (&param_124));
                way = _e1355;
            }
            let _e1356 = way;
            let _e1359 = optical[1u];
            let _e1361 = edge_2;
            let _e1365 = unnamed.params[20i][1u];
            bend = ((-(_e1356) * _e1359) * pow(_e1361, _e1365));
        }
    }
    let _e1368 = bezel;
    if _e1368 {
        let _e1370 = optical[2u];
        local_12 = _e1370;
    } else {
        let _e1372 = optical[2u];
        let _e1373 = thickness;
        local_12 = (1f + (_e1372 * _e1373));
    }
    let _e1376 = local_12;
    zoom = _e1376;
    let _e1377 = p_9;
    let _e1378 = zoom;
    let _e1384 = unnamed.params[18i][3u];
    at_4 = ((_e1377 / vec2(_e1378)) + vec2<f32>(_e1384, 0f));
    glass_1 = vec3<f32>(0f, 0f, 0f);
    let _e1389 = unnamed.params[16i];
    surface_1 = _e1389;
    let _e1393 = unnamed.params[20i][3u];
    thumb = (_e1393 < 0f);
    let _e1395 = thumb;
    if _e1395 {
        let _e1396 = thickness;
        local_13 = mix(vec3<f32>(1f, 1f, 1f), vec3<f32>(0.9137255f, 0.92156863f, 0.9372549f), vec3(pow((1f - _e1396), 1.6f)));
    } else {
        let _e1401 = tint;
        local_13 = _e1401.xyz;
    }
    let _e1403 = local_13;
    pigment_1 = _e1403;
    let _e1405 = tint[3u];
    if (_e1405 >= 1f) {
        let _e1407 = thumb;
        if _e1407 {
            let _e1408 = pigment_1;
            local_14 = _e1408;
        } else {
            let _e1409 = tint;
            let _e1411 = p_9;
            param_125 = _e1411;
            let _e1412 = readPagevf2_((&param_125));
            let _e1413 = edge_2;
            local_14 = mix(_e1409.xyz, _e1412, vec3((_e1413 * 0.1f)));
        }
        let _e1417 = local_14;
        glass_1 = _e1417;
    } else {
        let _e1418 = bezel;
        if _e1418 {
            let _e1419 = at_4;
            let _e1420 = bend;
            let _e1422 = bend;
            let _e1427 = unnamed.params[20i][2u];
            let _e1430 = aa;
            param_126 = (_e1419 + _e1420);
            param_127 = ((-(_e1422) * _e1427) * 0.2f);
            let _e1433 = optical[3u];
            param_128 = _e1433;
            param_129 = (1f / _e1430);
            let _e1434 = readBezelvf2vf2f1f1_((&param_126), (&param_127), (&param_128), (&param_129));
            glass_1 = _e1434;
            let _e1435 = glass_1;
            let _e1438 = glass_1;
            let _e1440 = surface_1[3u];
            glass_1 = mix(vec3(dot(_e1435, vec3<f32>(0.2126f, 0.7152f, 0.0722f))), _e1438, vec3(_e1440));
        } else {
            let _e1443 = edge_2;
            rimBlur = pow(_e1443, 1.3f);
            let _e1446 = optical[3u];
            let _e1448 = surface_1[2u];
            let _e1449 = rimBlur;
            sigma_3 = (_e1446 * mix(1f, _e1448, _e1449));
            let _e1452 = sigma_3;
            if (_e1452 > 0f) {
                let _e1454 = at_4;
                let _e1455 = bend;
                param_130 = (_e1454 + _e1455);
                let _e1457 = sigma_3;
                param_131 = _e1457;
                let _e1458 = frostvf2f1_((&param_130), (&param_131));
                glass_1 = _e1458;
            }
            let _e1459 = sigma_3;
            let _e1460 = (_e1459 <= 0f);
            phi_3001_ = _e1460;
            if !(_e1460) {
                let _e1463 = surface_1[1u];
                phi_3001_ = (_e1463 < 1f);
            }
            let _e1466 = phi_3001_;
            if _e1466 {
                let _e1470 = unnamed.params[18i][2u];
                if (_e1470 > 0f) {
                    local_15 = 0f;
                } else {
                    let _e1473 = tuning[2u];
                    let _e1475 = tuning[3u];
                    let _e1476 = rimBlur;
                    local_15 = mix(_e1473, _e1475, _e1476);
                }
                let _e1478 = local_15;
                let _e1479 = unit;
                let _e1480 = aa;
                lod = (_e1478 + log2(max(0.001f, (_e1479 / (2.27f * _e1480)))));
                let _e1486 = lod;
                let _e1490 = unnamed.params[2i][3u];
                lod = clamp(_e1486, 0f, _e1490);
                let _e1492 = at_4;
                let _e1493 = bend;
                param_132 = (_e1492 + _e1493);
                let _e1495 = lod;
                param_133 = _e1495;
                let _e1496 = frostTapvf2f1_((&param_132), (&param_133));
                clear_1 = _e1496;
                let _e1497 = edge_2;
                let _e1498 = (_e1497 > 0.001f);
                phi_3046_ = _e1498;
                if _e1498 {
                    let _e1502 = unnamed.params[20i][2u];
                    phi_3046_ = (_e1502 > 0f);
                }
                let _e1505 = phi_3046_;
                if _e1505 {
                    let _e1506 = bend;
                    let _e1510 = unnamed.params[20i][2u];
                    split_1 = ((_e1506 * _e1510) * 0.35f);
                    let _e1513 = at_4;
                    let _e1514 = bend;
                    let _e1516 = split_1;
                    param_134 = ((_e1513 + _e1514) + _e1516);
                    let _e1518 = lod;
                    param_135 = _e1518;
                    let _e1519 = frostTapvf2f1_((&param_134), (&param_135));
                    clear_1[0u] = _e1519.x;
                    let _e1522 = at_4;
                    let _e1523 = bend;
                    let _e1525 = split_1;
                    param_136 = ((_e1522 + _e1523) - _e1525);
                    let _e1527 = lod;
                    param_137 = _e1527;
                    let _e1528 = frostTapvf2f1_((&param_136), (&param_137));
                    clear_1[2u] = _e1528.z;
                }
                let _e1531 = sigma_3;
                if (_e1531 > 0f) {
                    let _e1533 = clear_1;
                    let _e1534 = glass_1;
                    let _e1536 = surface_1[1u];
                    local_16 = mix(_e1533, _e1534, vec3(_e1536));
                } else {
                    let _e1539 = clear_1;
                    local_16 = _e1539;
                }
                let _e1540 = local_16;
                glass_1 = _e1540;
            }
            let _e1541 = glass_1;
            let _e1544 = glass_1;
            let _e1546 = surface_1[3u];
            glass_1 = mix(vec3(dot(_e1541, vec3<f32>(0.2126f, 0.7152f, 0.0722f))), _e1544, vec3(_e1546));
        }
    }
    let _e1549 = command;
    if _e1549 {
        let _e1550 = glass_1;
        let _e1551 = tint;
        let _e1554 = tint[3u];
        color_1 = mix(_e1550, _e1551.xyz, vec3(_e1554));
        let _e1557 = glow;
        if (_e1557 > 0f) {
            let _e1559 = color_1;
            value_1 = max(dot(_e1559, vec3<f32>(0.2126f, 0.7152f, 0.0722f)), 0.0001f);
            let _e1562 = value_1;
            let _e1563 = glow;
            let _e1567 = value_1;
            let _e1569 = color_1;
            color_1 = (_e1569 * (pow(_e1562, (1f / (1f + _e1563))) / _e1567));
        }
        let _e1572 = p_9[1u];
        let _e1575 = tint[0u];
        let _e1577 = inset_1;
        param_138 = _e1577;
        param_139 = (_e1572 > 0f);
        param_140 = (_e1575 > 0.5f);
        let _e1578 = edgeDistance;
        param_141 = _e1578;
        let _e1579 = side_2;
        param_142 = _e1579;
        let _e1580 = commandReflectionvf2b1b1f1f1_((&param_138), (&param_139), (&param_140), (&param_141), (&param_142));
        reflected = _e1580;
        let _e1582 = tint[0u];
        if (_e1582 > 0.5f) {
            let _e1584 = lift;
            let _e1587 = glint[3u];
            high = (smoothstep(0f, 0.53f, _e1584) * smoothstep(0f, 0.5f, _e1587));
            let _e1591 = inset_1[1u];
            lip_1 = (1f - smoothstep(1f, 1.5f, _e1591));
            let _e1594 = high;
            let _e1596 = lip_1;
            let _e1599 = inset_1[0u];
            let _e1602 = reflected;
            reflected = (_e1602 - (((0.047058824f * _e1594) * _e1596) * smoothstep(1.5f, 6f, _e1599)));
            let _e1605 = inset_1[0u];
            let _e1607 = inset_1[1u];
            turn = (1f - smoothstep(0.35f, 1.33f, abs(((_e1605 + _e1607) - 5f))));
            let _e1613 = turn;
            let _e1617 = inset_1[0u];
            let _e1619 = inset_1[1u];
            let _e1625 = inset_1[0u];
            let _e1627 = inset_1[1u];
            let _e1632 = inset_1[0u];
            let _e1634 = inset_1[1u];
            let _e1640 = reflected;
            reflected = (_e1640 + ((((((_e1613 * 4f) - 1.22f) * (1f - smoothstep(1.5f, 2.6f, min(_e1617, _e1619)))) * smoothstep(0.5f, 1.5f, min(_e1625, _e1627))) * (1f - smoothstep(4f, 6f, max(_e1632, _e1634)))) / 255f));
        }
        let _e1643 = tint[0u];
        let _e1644 = (_e1643 > 0.5f);
        phi_3222_ = _e1644;
        if !(_e1644) {
            let _e1647 = p_9[1u];
            phi_3222_ = (_e1647 > 0f);
        }
        let _e1650 = phi_3222_;
        if _e1650 {
            local_17 = 0f;
        } else {
            let _e1652 = inset_1[0u];
            let _e1655 = inset_1[0u];
            let _e1660 = inset_1[1u];
            let _e1664 = inset_1[1u];
            local_17 = (((smoothstep(2.3f, 3.55f, _e1652) * (1f - smoothstep(5f, 7f, _e1655))) * smoothstep(2.5f, 3.5f, _e1660)) * (1f - smoothstep(3.5f, 6f, _e1664)));
        }
        let _e1668 = local_17;
        dispersion = _e1668;
        let _e1669 = reflected;
        let _e1670 = reflected;
        let _e1671 = dispersion;
        let _e1675 = reflected;
        let _e1677 = color_1;
        color_1 = (_e1677 + vec3<f32>(_e1669, (_e1670 - ((0.45f * _e1671) / 255f)), _e1675));
        let _e1679 = coat;
        if (_e1679 > 0f) {
            let _e1681 = glass_1;
            let _e1683 = outside_1[3u];
            under_1 = (_e1681 * (1f - _e1683));
            let _e1686 = color_1;
            resolved = (floor(((_e1686 * 255f) + vec3(0.5f))) / vec3(255f));
            let _e1693 = mask_1;
            let _e1694 = resolved;
            let _e1696 = under_1;
            let _e1697 = resolved;
            let _e1698 = mask_1;
            let _e1701 = tint;
            let _e1704 = coat;
            let _e1706 = coat;
            covered = ((_e1694 * _e1693) + (((mix(_e1696, _e1697, vec3(_e1698)) - _e1701.xyz) * _e1704) / vec3((1f - _e1706))));
            let _e1711 = covered;
            let _e1712 = mask_1;
            color_1 = (_e1711 / vec3(max(0.0001f, _e1712)));
            let _e1717 = covered[0u];
            let _e1721 = glass_1[0u];
            let _e1722 = mask_1;
            spill = (-(min(0f, _e1717)) / max(0.001f, (_e1721 * (1f - _e1722))));
            let _e1728 = outside_1[3u];
            let _e1729 = spill;
            outside_1[3u] = min(1f, (_e1728 + _e1729));
        }
        let _e1733 = outside_1;
        let _e1734 = color_1;
        let _e1737 = clamp(_e1734, vec3(0f), vec3(1f));
        let _e1742 = mask_1;
        let _e1743 = cover;
        let _e1747 = opacity;
        outputColor = (mix(_e1733, vec4<f32>(_e1737.x, _e1737.y, _e1737.z, 1f), vec4((_e1742 * _e1743))) * _e1747);
        return;
    }
    let _e1750 = dir_2[1u];
    up = max(0f, -(_e1750));
    let _e1754 = dir_2[1u];
    down = max(0f, _e1754);
    let _e1757 = dir_2[0u];
    right = max(0f, _e1757);
    let _e1760 = dir_2[0u];
    left = max(0f, -(_e1760));
    let _e1764 = surface_1[0u];
    light_1 = _e1764;
    let _e1766 = n[1u];
    let _e1770 = n[0u];
    top = ((((1f - smoothstep(-0.05f, 0.75f, _e1766)) * (1f - (_e1770 * 0.12f))) * 0.18f) + 0.02f);
    let _e1776 = top;
    let _e1778 = light_1;
    let _e1781 = lighting[2u];
    reflection = pow(max(vec3<f32>(0f, 0f, 0f), (vec3(1f) - (((vec3<f32>(1f, 1f, 0.72f) * _e1776) * _e1778) * _e1781))), vec3<f32>(0.45454547f, 0.45454547f, 0.45454547f));
    let _e1787 = reflection;
    let _e1788 = glass_1;
    glass_1 = (_e1788 * _e1787);
    let _e1791 = tint[3u];
    if (_e1791 < 1f) {
        let _e1793 = glass_1;
        let _e1794 = pigment_1;
        let _e1796 = tint[3u];
        glass_1 = mix(_e1793, _e1794, vec3(_e1796));
    }
    let _e1799 = d_5;
    let _e1800 = bevel;
    ratio = (_e1799 / _e1800);
    let _e1802 = light_1;
    let _e1805 = lighting[1u];
    inner = ((0.1f * _e1802) * _e1805);
    let _e1807 = inner;
    let _e1809 = ratio;
    let _e1812 = up;
    let _e1813 = left;
    let _e1816 = right;
    let _e1819 = down;
    param_143 = (((_e1807 * 2.2f) * smoothstep(-0.19f, -0.024f, _e1809)) * (((_e1812 + (0.6f * _e1813)) + (0.3f * _e1816)) + (0.15f * _e1819)));
    let _e1823 = dimLightf1_((&param_143));
    let _e1824 = glass_1;
    glass_1 = (_e1824 * _e1823);
    let _e1826 = inner;
    let _e1828 = ratio;
    let _e1831 = left;
    param_144 = (((_e1826 * 2f) * smoothstep(-0.73f, -0.13f, _e1828)) * _e1831);
    let _e1833 = dimLightf1_((&param_144));
    let _e1834 = glass_1;
    glass_1 = (_e1834 * _e1833);
    let _e1836 = inner;
    let _e1838 = ratio;
    param_145 = ((_e1838 + 0.45f) / 0.26f);
    let _e1841 = squaref1_((&param_145));
    let _e1845 = right;
    let _e1847 = up;
    let _e1850 = left;
    let _e1853 = down;
    param_146 = (((_e1836 * 1.5f) * exp(-(_e1841))) * ((((0.9f * _e1845) + (0.5f * _e1847)) + (0.4f * _e1850)) + (0.3f * _e1853)));
    let _e1857 = dimLightf1_((&param_146));
    let _e1858 = glass_1;
    glass_1 = (_e1858 * _e1857);
    let _e1860 = aa;
    let _e1862 = unit;
    let _e1867 = unnamed.params[18i][1u];
    rimSize = (max((_e1860 * 1.1f), _e1862) * _e1867);
    let _e1869 = rimSize;
    let _e1871 = d_5;
    let _e1872 = rimSize;
    rim_2 = (1f - smoothstep(0f, (_e1869 * 1.6f), abs((_e1871 + (1.8f * _e1872)))));
    let _e1878 = right;
    param_147 = _e1878;
    let _e1879 = squaref1_((&param_147));
    let _e1881 = p_9[1u];
    let _e1882 = unit;
    param_148 = (_e1881 / (30f * _e1882));
    let _e1885 = squaref1_((&param_148));
    let _e1890 = down;
    param_149 = _e1890;
    let _e1891 = squaref1_((&param_149));
    let _e1894 = left;
    param_150 = _e1894;
    let _e1895 = squaref1_((&param_150));
    specular = ((((_e1879 * exp(-(_e1885))) * 0.9f) + (0.2f * _e1891)) + (0.55f * _e1895));
    let _e1898 = dir_2;
    front_1 = dot(_e1898, vec2<f32>(0.9f, 0.436f));
    lean = 0.4f;
    let _e1900 = extra;
    if (_e1900 > 0i) {
        let _e1903 = tuning[1u];
        if (_e1903 > 4f) {
            lean = 0f;
        } else {
            let _e1905 = dir_2;
            let _e1907 = tuning[1u];
            let _e1910 = tuning[1u];
            front_1 = dot(_e1905, vec2<f32>(cos(_e1907), sin(_e1910)));
        }
    }
    let _e1914 = specular;
    let _e1915 = front_1;
    param_151 = _e1915;
    let _e1916 = squaref1_((&param_151));
    let _e1917 = front_1;
    let _e1921 = lean;
    specular = mix(_e1914, (_e1916 * select(0.55f, 0.9f, (_e1917 > 0f))), _e1921);
    let _e1926 = unnamed.params[23i][2u];
    let _e1928 = specular;
    let _e1930 = rim_2;
    shine = (((_e1926 * 0.55f) * _e1928) * _e1930);
    let _e1932 = extra;
    let _e1933 = (_e1932 > 0i);
    phi_3565_ = _e1933;
    if _e1933 {
        let _e1937 = unnamed.params[23i][2u];
        phi_3565_ = (_e1937 > 0f);
    }
    let _e1940 = phi_3565_;
    if _e1940 {
        let _e1942 = lighting[0u];
        let _e1944 = light_1;
        let _e1946 = thickness;
        let _e1950 = right;
        let _e1951 = front_1;
        let _e1953 = lean;
        let _e1956 = shine;
        shine = (_e1956 + ((((0.02f * _e1942) * _e1944) * pow((1f - _e1946), 6f)) * mix(_e1950, max(0f, _e1951), _e1953)));
    }
    let _e1958 = shine;
    if (_e1958 > 0f) {
        let _e1960 = p_9;
        let _e1961 = dir_2;
        let _e1962 = unit;
        let _e1964 = d_5;
        param_152 = (_e1960 + (_e1961 * ((10f * _e1962) - _e1964)));
        let _e1968 = readPagevf2_((&param_152));
        bounce = _e1968;
        let _e1969 = shine;
        let _e1970 = bounce;
        let _e1974 = glass_1;
        glass_1 = (_e1974 + (mix(vec3<f32>(1f, 1f, 1f), _e1970, vec3(0.4f)) * _e1969));
    }
    let _e1979 = unnamed.params[22i][3u];
    if (_e1979 > 0f) {
        let _e1982 = halfSize_1[0u];
        let _e1984 = halfSize_1[1u];
        let _e1987 = tuning[0u];
        let _e1989 = tint[3u];
        let _e1992 = glass_1;
        param_153 = _e1992;
        let _e1993 = p_9;
        param_154 = _e1993;
        let _e1994 = dir_2;
        param_155 = _e1994;
        let _e1995 = d_5;
        param_156 = _e1995;
        param_157 = min(_e1982, _e1984);
        let _e1996 = rim_2;
        param_158 = _e1996;
        let _e1997 = rimSize;
        param_159 = _e1997;
        param_160 = (_e1987 * (1f - _e1989));
        let _e1998 = mirrorRimvf3vf2vf2f1f1f1f1f1_((&param_153), (&param_154), (&param_155), (&param_156), (&param_157), (&param_158), (&param_159), (&param_160));
        glass_1 = _e1998;
    }
    let _e2000 = n[1u];
    let _e2002 = down;
    let _e2003 = ratio;
    warm = mix(smoothstep(-0.15f, 1f, _e2000), _e2002, smoothstep(-0.55f, -0.22f, _e2003));
    let _e2006 = light_1;
    let _e2009 = lighting[3u];
    let _e2011 = warm;
    let _e2013 = thickness;
    let _e2016 = glass_1;
    glass_1 = (_e2016 + ((((vec3<f32>(0.052f, 0.04784f, 0.04472f) * _e2006) * _e2009) * _e2011) * smoothstep(0.72f, 0.98f, _e2013)));
    let _e2018 = glow;
    if (_e2018 > 0f) {
        let _e2020 = glass_1;
        value_2 = max(dot(_e2020, vec3<f32>(0.2126f, 0.7152f, 0.0722f)), 0.0001f);
        let _e2023 = value_2;
        let _e2024 = glow;
        let _e2028 = value_2;
        let _e2030 = glass_1;
        glass_1 = (_e2030 * (pow(_e2023, (1f / (1f + _e2024))) / _e2028));
    }
    let _e2034 = unnamed.params[21i];
    press = _e2034;
    let _e2036 = press[3u];
    let _e2037 = p_9;
    let _e2038 = press;
    let _e2043 = press[2u];
    white = clamp((_e2036 * (1f - (length((_e2037 - _e2038.xy)) / max(0.01f, _e2043)))), 0f, 1f);
    let _e2049 = glass_1;
    let _e2050 = white;
    glass_1 = mix(_e2049, vec3<f32>(1f, 1f, 1f), vec3(_e2050));
    let _e2056 = unnamed.params[20i][2u];
    if (_e2056 < 0f) {
        let _e2058 = unit;
        let _e2060 = d_5;
        interior = smoothstep(0f, (18f * _e2058), -(_e2060));
        let _e2063 = glass_1;
        let _e2064 = glass_1;
        let _e2067 = unnamed.params[6i];
        let _e2072 = unnamed.params[20i][2u];
        let _e2076 = interior;
        glass_1 = mix(_e2063, min(_e2064, (_e2067.xyz * -(_e2072))), vec3(_e2076));
    }
    let _e2081 = unnamed.params[17i];
    line = _e2081;
    let _e2082 = glass_1;
    let _e2083 = line;
    let _e2086 = line[3u];
    let _e2090 = unnamed.params[18i][0u];
    let _e2092 = aa;
    let _e2097 = unnamed.params[18i][0u];
    let _e2099 = aa;
    let _e2101 = d_5;
    glass_1 = mix(_e2082, _e2083.xyz, vec3((_e2086 * smoothstep((-(_e2090) - _e2092), (-(_e2097) + _e2099), _e2101))));
    let _e2106 = extra;
    if (_e2106 > 0i) {
        let _e2111 = unnamed.params[20i][3u];
        let _e2112 = (_e2111 > 0f);
        phi_3766_ = _e2112;
        if _e2112 {
            let _e2114 = tint[3u];
            phi_3766_ = (_e2114 < 1f);
        }
        let _e2117 = phi_3766_;
        if _e2117 {
            let _e2118 = extra;
            let _e2121 = unnamed.params[_e2118];
            stroke = _e2121;
            let _e2122 = glass_1;
            let _e2123 = stroke;
            let _e2126 = stroke[3u];
            let _e2130 = unnamed.params[20i][3u];
            let _e2132 = aa;
            let _e2137 = unnamed.params[20i][3u];
            let _e2139 = aa;
            let _e2141 = d_5;
            glass_1 = mix(_e2122, _e2123.xyz, vec3((_e2126 * smoothstep((-(_e2130) - _e2132), (-(_e2137) + _e2139), _e2141))));
        }
        let _e2146 = bezel;
        phi_3799_ = _e2146;
        if _e2146 {
            let _e2150 = unnamed.params[20i][1u];
            phi_3799_ = (_e2150 > 0f);
        }
        let _e2153 = phi_3799_;
        if _e2153 {
            let _e2155 = dir_2[0u];
            let _e2157 = dir_2[1u];
            aim = abs((_e2155 + _e2157));
            let _e2160 = d_5;
            let _e2163 = aim;
            across_2 = (max(-(_e2160), 0f) / (1.22f * sqrt(max(1f, _e2163))));
            let _e2168 = across_2;
            if (_e2168 < 1f) {
                let _e2170 = glass_1;
                let _e2174 = unnamed.params[20i][1u];
                let _e2175 = aim;
                let _e2179 = across_2;
                glass_1 = mix(_e2170, vec3<f32>(1f, 1f, 1f), vec3(((_e2174 * pow(min(1f, _e2175), 1.5f)) * (1f - pow(_e2179, 1.5f)))));
            }
        }
    } else {
        let _e2188 = unnamed.params[23i][3u];
        let _e2189 = aa;
        let _e2191 = aa;
        let _e2193 = d_5;
        let _e2197 = glass_1;
        glass_1 = (_e2197 * (1f - (_e2188 * smoothstep((-0.1f - _e2189), (-0.1f + _e2191), _e2193))));
    }
    let _e2199 = outside_1;
    let _e2200 = glass_1;
    let _e2203 = clamp(_e2200, vec3(0f), vec3(1f));
    let _e2208 = mask_1;
    let _e2209 = cover;
    let _e2213 = opacity;
    outputColor = (mix(_e2199, vec4<f32>(_e2203.x, _e2203.y, _e2203.z, 1f), vec4((_e2208 * _e2209))) * _e2213);
    return;
}

@fragment
fn main(@builtin(position) gl_FragCoord: vec4<f32>) -> @location(0) vec4<f32> {
    gl_FragCoord_1 = gl_FragCoord;
    main_1();
    let _e3 = outputColor;
    return _e3;
}
