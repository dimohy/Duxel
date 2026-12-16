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

    let _e146 = unnamed.params[1i];
    let _e148 = (*point);
    let _e151 = unnamed.params[4i];
    let _e156 = unnamed.params[0i];
    let _e162 = unnamed.params[3i];
    uv = ((_e146.xy + ((_e148 + _e151.xy) * _e156.zw)) - _e162.xy);
    let _e165 = (*level);
    cell = exp2(ceil(_e165));
    let _e168 = uv;
    let _e169 = cell;
    let _e174 = unnamed.params[3i];
    let _e176 = cell;
    let _e182 = cell;
    let _e187 = unnamed.params[2i];
    return (clamp(_e168, vec2((_e169 * 0.5f)), ((floor((_e174.zw / vec2(_e176))) - vec2(0.5f)) * _e182)) / _e187.yz);
}

fn frostTapvf2f1_(point_1: ptr<function, vec2<f32>>, level_1: ptr<function, f32>) -> vec3<f32> {
    var param: vec2<f32>;
    var param_1: f32;

    let _e144 = (*point_1);
    param = _e144;
    let _e145 = (*level_1);
    param_1 = _e145;
    let _e146 = pageCoordinatevf2f1_((&param), (&param_1));
    let _e147 = (*level_1);
    let _e148 = textureSampleLevel(sheet, linearClamp, _e146, _e147);
    return _e148.xyz;
}

fn mirrorPatchvf2vf2f1_(p: ptr<function, vec2<f32>>, across: ptr<function, vec2<f32>>, level_2: ptr<function, f32>) -> vec3<f32> {
    var param_2: vec2<f32>;
    var param_3: f32;
    var param_4: vec2<f32>;
    var param_5: f32;
    var param_6: vec2<f32>;
    var param_7: f32;

    let _e149 = (*p);
    param_2 = _e149;
    let _e150 = (*level_2);
    param_3 = _e150;
    let _e151 = frostTapvf2f1_((&param_2), (&param_3));
    let _e153 = (*p);
    let _e154 = (*across);
    param_4 = (_e153 + _e154);
    let _e156 = (*level_2);
    param_5 = _e156;
    let _e157 = frostTapvf2f1_((&param_4), (&param_5));
    let _e158 = (*p);
    let _e159 = (*across);
    param_6 = (_e158 - _e159);
    let _e161 = (*level_2);
    param_7 = _e161;
    let _e162 = frostTapvf2f1_((&param_6), (&param_7));
    return ((_e151 * 0.4f) + ((_e157 + _e162) * 0.3f));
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

    let _e175 = unnamed.params[22i];
    surface = _e175;
    let _e177 = surface[3u];
    reach = _e177;
    let _e178 = reach;
    let _e180 = (*clear);
    if ((_e178 <= 0f) || (_e180 <= 0f)) {
        let _e183 = (*glass);
        return _e183;
    }
    let _e184 = (*d);
    let _e186 = (*radius);
    let _e187 = reach;
    into = clamp((-(_e184) / (0.58f * max(1f, min(_e186, _e187)))), 0f, 1f);
    let _e193 = into;
    if (_e193 >= 1f) {
        let _e195 = (*glass);
        return _e195;
    }
    let _e196 = reach;
    let _e197 = into;
    look = (_e196 * (1f - _e197));
    let _e200 = reach;
    let _e205 = unnamed.params[0i][2u];
    let _e209 = unnamed.params[0i][3u];
    let _e217 = unnamed.params[2i][3u];
    level_3 = clamp(log2(max(1f, ((_e200 * 0.25f) * min(_e205, _e209)))), 0f, _e217);
    let _e219 = (*p_1);
    let _e220 = (*dir);
    let _e221 = (*d);
    rimAt = (_e219 - (_e220 * _e221));
    let _e225 = (*dir)[1u];
    let _e228 = (*dir)[0u];
    let _e230 = reach;
    across_1 = ((vec2<f32>(-(_e225), _e228) * _e230) * 0.7f);
    seen = vec3<f32>(0f, 0f, 0f);
    under = vec3<f32>(0f, 0f, 0f);
    i = 0i;
    loop {
        let _e233 = i;
        if (_e233 < 3i) {
            let _e235 = look;
            let _e236 = i;
            ahead = (_e235 * (0.4f + (0.3f * f32(_e236))));
            let _e241 = i;
            if (_e241 == 0i) {
                local = 0.25f;
            } else {
                let _e243 = i;
                local = select(0.4f, 0.35f, (_e243 == 1i));
            }
            let _e246 = local;
            weight = _e246;
            let _e247 = weight;
            let _e248 = rimAt;
            let _e249 = (*dir);
            let _e250 = ahead;
            param_8 = (_e248 + (_e249 * _e250));
            let _e253 = across_1;
            param_9 = _e253;
            let _e254 = level_3;
            param_10 = _e254;
            let _e255 = mirrorPatchvf2vf2f1_((&param_8), (&param_9), (&param_10));
            let _e257 = seen;
            seen = (_e257 + (_e255 * _e247));
            let _e259 = weight;
            let _e260 = rimAt;
            let _e261 = (*dir);
            let _e262 = ahead;
            let _e263 = (*radius);
            param_11 = (_e260 - (_e261 * min(_e262, _e263)));
            let _e267 = across_1;
            param_12 = _e267;
            let _e268 = level_3;
            param_13 = _e268;
            let _e269 = mirrorPatchvf2vf2f1_((&param_11), (&param_12), (&param_13));
            let _e271 = under;
            under = (_e271 + (_e269 * _e259));
            continue;
        } else {
            break;
        }
        continuing {
            let _e273 = i;
            i = (_e273 + 1i);
        }
    }
    let _e275 = under;
    let _e276 = surface;
    delta = abs((_e275 - _e276.xyz));
    let _e280 = surface;
    let _e282 = under;
    let _e284 = delta[0u];
    let _e286 = delta[1u];
    let _e289 = delta[2u];
    under = mix(_e280.xyz, _e282, vec3(smoothstep(0.08f, 0.24f, max(max(_e284, _e286), _e289))));
    let _e294 = seen;
    let _e295 = under;
    difference = ((_e294 - _e295) * 1.8f);
    let _e299 = difference[0u];
    let _e302 = difference[1u];
    let _e306 = difference[2u];
    amount = max(max(abs(_e299), abs(_e302)), abs(_e306));
    let _e309 = difference;
    let _e310 = amount;
    hue = (_e309 / vec3(max(_e310, 0.0001f)));
    let _e314 = into;
    let _e317 = (*size);
    let _e319 = (*d);
    band = (((1f - _e314) * 0.7f) * smoothstep(0f, (_e317 * 1.8f), -(_e319)));
    let _e323 = (*clear);
    let _e324 = (*rim);
    let _e325 = band;
    let _e328 = amount;
    strength = ((_e323 * max(_e324, _e325)) * _e328);
    let _e330 = hue;
    let _e333 = strength;
    let _e338 = (*glass);
    (*glass) = (_e338 * (vec3(1f) - ((max(-(_e330), vec3<f32>(0f, 0f, 0f)) * _e333) * 0.65f)));
    let _e340 = (*glass);
    let _e341 = under;
    let _e342 = hue;
    let _e347 = (*glass);
    let _e350 = strength;
    return (_e340 + (max((clamp((_e341 + _e342), vec3(0f), vec3(1f)) - _e347), vec3<f32>(0f, 0f, 0f)) * _e350));
}

fn squaref1_(value: ptr<function, f32>) -> f32 {
    let _e141 = (*value);
    let _e142 = (*value);
    return (_e141 * _e142);
}

fn dimLightf1_(loss: ptr<function, f32>) -> f32 {
    let _e141 = (*loss);
    return pow(max(0f, (1f - _e141)), 0.45454547f);
}

fn readPagevf2_(point_2: ptr<function, vec2<f32>>) -> vec3<f32> {
    var param_14: vec2<f32>;
    var param_15: f32;

    let _e143 = (*point_2);
    param_14 = _e143;
    param_15 = 0f;
    let _e144 = pageCoordinatevf2f1_((&param_14), (&param_15));
    let _e145 = textureSampleLevel(sheet, linearClamp, _e144, 0f);
    return _e145.xyz;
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

    let _e168 = (*sigma);
    if (_e168 < 0.26f) {
        let _e170 = (*at);
        param_16 = _e170;
        let _e171 = readPagevf2_((&param_16));
        return _e171;
    }
    let _e172 = (*sigma);
    let _e176 = unnamed.params[0i][2u];
    let _e180 = unnamed.params[0i][3u];
    pixels = (_e172 * min(_e176, _e180));
    let _e183 = pixels;
    let _e190 = unnamed.params[2i][3u];
    level_4 = clamp(log2(max(1f, (_e183 * 0.88f))), 0f, _e190);
    let _e192 = (*sigma);
    x = vec2<f32>((1.22f * _e192), 0f);
    let _e195 = x;
    y = _e195.yx;
    let _e197 = (*at);
    param_17 = _e197;
    let _e198 = level_4;
    param_18 = _e198;
    let _e199 = frostTapvf2f1_((&param_17), (&param_18));
    middle = _e199;
    let _e200 = (*at);
    let _e201 = x;
    param_19 = (_e200 + _e201);
    let _e203 = level_4;
    param_20 = _e203;
    let _e204 = frostTapvf2f1_((&param_19), (&param_20));
    let _e205 = (*at);
    let _e206 = x;
    param_21 = (_e205 - _e206);
    let _e208 = level_4;
    param_22 = _e208;
    let _e209 = frostTapvf2f1_((&param_21), (&param_22));
    let _e211 = (*at);
    let _e212 = y;
    param_23 = (_e211 + _e212);
    let _e214 = level_4;
    param_24 = _e214;
    let _e215 = frostTapvf2f1_((&param_23), (&param_24));
    let _e217 = (*at);
    let _e218 = y;
    param_25 = (_e217 - _e218);
    let _e220 = level_4;
    param_26 = _e220;
    let _e221 = frostTapvf2f1_((&param_25), (&param_26));
    axis = (((_e204 + _e209) + _e215) + _e221);
    let _e223 = (*at);
    let _e224 = x;
    let _e226 = y;
    param_27 = ((_e223 + _e224) + _e226);
    let _e228 = level_4;
    param_28 = _e228;
    let _e229 = frostTapvf2f1_((&param_27), (&param_28));
    let _e230 = (*at);
    let _e231 = x;
    let _e233 = y;
    param_29 = ((_e230 - _e231) - _e233);
    let _e235 = level_4;
    param_30 = _e235;
    let _e236 = frostTapvf2f1_((&param_29), (&param_30));
    let _e238 = (*at);
    let _e239 = x;
    let _e241 = y;
    param_31 = ((_e238 + _e239) - _e241);
    let _e243 = level_4;
    param_32 = _e243;
    let _e244 = frostTapvf2f1_((&param_31), (&param_32));
    let _e246 = (*at);
    let _e247 = x;
    let _e249 = y;
    param_33 = ((_e246 - _e247) + _e249);
    let _e251 = level_4;
    param_34 = _e251;
    let _e252 = frostTapvf2f1_((&param_33), (&param_34));
    corner = (((_e229 + _e236) + _e244) + _e252);
    let _e254 = middle;
    let _e256 = axis;
    let _e259 = corner;
    return (((_e254 * 0.16f) + (_e256 * 0.12f)) + (_e259 * 0.09f));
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
    var a: vec3<f32>;
    var param_43: vec2<f32>;
    var param_44: f32;
    var b: vec3<f32>;
    var param_45: vec2<f32>;
    var param_46: f32;
    var c: vec3<f32>;
    var param_47: vec2<f32>;
    var param_48: f32;
    var d_1: vec3<f32>;
    var param_49: vec2<f32>;
    var param_50: f32;
    var param_51: vec2<f32>;
    var param_52: f32;
    var param_53: vec2<f32>;
    var param_54: f32;
    var param_55: vec2<f32>;
    var param_56: f32;

    let _e174 = (*spread);
    let _e176 = (*pixels_1);
    extent = (length(_e174) * _e176);
    let _e178 = extent;
    if (_e178 < 0.2f) {
        let _e180 = (*at_1);
        param_35 = _e180;
        let _e181 = (*sigma_1);
        param_36 = _e181;
        let _e182 = frostvf2f1_((&param_35), (&param_36));
        return _e182;
    }
    let _e183 = (*sigma_1);
    if (_e183 > 0f) {
        let _e185 = (*spread);
        offset = (_e185 * 0.7777778f);
        let _e187 = (*at_1);
        let _e188 = offset;
        param_37 = (_e187 + _e188);
        let _e190 = (*sigma_1);
        param_38 = _e190;
        let _e191 = frostvf2f1_((&param_37), (&param_38));
        let _e193 = (*at_1);
        param_39 = _e193;
        let _e194 = (*sigma_1);
        param_40 = _e194;
        let _e195 = frostvf2f1_((&param_39), (&param_40));
        let _e197 = (*at_1);
        let _e198 = offset;
        param_41 = (_e197 - _e198);
        let _e200 = (*sigma_1);
        param_42 = _e200;
        let _e201 = frostvf2f1_((&param_41), (&param_42));
        return vec3<f32>(_e191.x, _e195.y, _e201.z);
    }
    let _e207 = unnamed.params[2i][3u];
    let _e208 = extent;
    level_5 = min(_e207, log2(max(1f, (_e208 / 3f))));
    let _e213 = (*spread);
    stepSize = (_e213 / vec2(3f));
    let _e216 = (*at_1);
    let _e217 = stepSize;
    param_43 = (_e216 + _e217);
    let _e219 = level_5;
    param_44 = _e219;
    let _e220 = frostTapvf2f1_((&param_43), (&param_44));
    a = _e220;
    let _e221 = (*at_1);
    let _e222 = stepSize;
    param_45 = (_e221 + (_e222 * 2f));
    let _e225 = level_5;
    param_46 = _e225;
    let _e226 = frostTapvf2f1_((&param_45), (&param_46));
    b = _e226;
    let _e227 = (*at_1);
    let _e228 = stepSize;
    param_47 = (_e227 - _e228);
    let _e230 = level_5;
    param_48 = _e230;
    let _e231 = frostTapvf2f1_((&param_47), (&param_48));
    c = _e231;
    let _e232 = (*at_1);
    let _e233 = stepSize;
    param_49 = (_e232 - (_e233 * 2f));
    let _e236 = level_5;
    param_50 = _e236;
    let _e237 = frostTapvf2f1_((&param_49), (&param_50));
    d_1 = _e237;
    let _e239 = a[0u];
    let _e241 = b[0u];
    let _e244 = (*at_1);
    let _e245 = (*spread);
    param_51 = (_e244 + _e245);
    let _e247 = level_5;
    param_52 = _e247;
    let _e248 = frostTapvf2f1_((&param_51), (&param_52));
    let _e254 = b[1u];
    let _e256 = d_1[1u];
    let _e259 = a[1u];
    let _e261 = c[1u];
    let _e265 = (*at_1);
    param_53 = _e265;
    let _e266 = level_5;
    param_54 = _e266;
    let _e267 = frostTapvf2f1_((&param_53), (&param_54));
    let _e273 = c[2u];
    let _e275 = d_1[2u];
    let _e278 = (*at_1);
    let _e279 = (*spread);
    param_55 = (_e278 - _e279);
    let _e281 = level_5;
    param_56 = _e281;
    let _e282 = frostTapvf2f1_((&param_55), (&param_56));
    return vec3<f32>((((_e239 + (2f * _e241)) + (3f * _e248.x)) / 6f), ((((_e254 + _e256) + (2f * (_e259 + _e261))) + (3f * _e267.y)) / 9f), (((_e273 + (2f * _e275)) + (3f * _e282.z)) / 6f));
}

fn roundBoxvf2vf2f1_(p_2: ptr<function, vec2<f32>>, halfSize: ptr<function, vec2<f32>>, radius_1: ptr<function, f32>) -> f32 {
    var q: vec2<f32>;

    let _e144 = (*p_2);
    let _e146 = (*halfSize);
    let _e148 = (*radius_1);
    q = ((abs(_e144) - _e146) + vec2(_e148));
    let _e151 = q;
    let _e156 = q[0u];
    let _e158 = q[1u];
    let _e162 = (*radius_1);
    return ((length(max(_e151, vec2(0f))) + min(max(_e156, _e158), 0f)) - _e162);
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

    let _e156 = (*size_1)[0u];
    let _e158 = (*size_1)[1u];
    let _e160 = (*width);
    let _e164 = unnamed.params[5i][0u];
    radius_2 = min(min(_e156, _e158), max(_e160, _e164));
    let _e167 = (*p_3);
    param_57 = _e167;
    let _e168 = (*size_1);
    param_58 = _e168;
    let _e169 = radius_2;
    param_59 = _e169;
    let _e170 = roundBoxvf2vf2f1_((&param_57), (&param_58), (&param_59));
    dist = _e170;
    let _e171 = (*p_3);
    let _e172 = (*e);
    param_60 = (_e171 + vec2<f32>(_e172, 0f));
    let _e175 = (*size_1);
    param_61 = _e175;
    let _e176 = radius_2;
    param_62 = _e176;
    let _e177 = roundBoxvf2vf2f1_((&param_60), (&param_61), (&param_62));
    let _e178 = (*p_3);
    let _e179 = (*e);
    param_63 = (_e178 + vec2<f32>(0f, _e179));
    let _e182 = (*size_1);
    param_64 = _e182;
    let _e183 = radius_2;
    param_65 = _e183;
    let _e184 = roundBoxvf2vf2f1_((&param_63), (&param_64), (&param_65));
    let _e186 = dist;
    return normalize(((vec2<f32>(_e177, _e184) - vec2(_e186)) + vec2(0.000001f)));
}

fn unitef1f1f1_(a_1: ptr<function, f32>, b_1: ptr<function, f32>, softness: ptr<function, f32>) -> f32 {
    var k: f32;
    var t: f32;

    let _e145 = (*softness);
    k = max(_e145, 0.001f);
    let _e147 = (*a_1);
    let _e148 = (*b_1);
    let _e151 = k;
    t = clamp((0.5f + ((0.5f * (_e147 - _e148)) / _e151)), 0f, 1f);
    let _e155 = (*a_1);
    let _e156 = (*b_1);
    let _e157 = t;
    let _e159 = k;
    let _e160 = t;
    let _e162 = t;
    return (mix(_e155, _e156, _e157) - ((_e159 * _e160) * (1f - _e162)));
}

fn neighbori1vf2_(i_1: ptr<function, i32>, p_4: ptr<function, vec2<f32>>) -> f32 {
    var rect: vec4<f32>;
    var param_66: vec2<f32>;
    var param_67: vec2<f32>;
    var param_68: f32;

    let _e146 = (*i_1);
    let _e151 = unnamed.params[(24i + (3i * _e146))];
    rect = _e151;
    let _e152 = (*p_4);
    let _e153 = rect;
    let _e156 = (*i_1);
    param_66 = (_e152 - _e153.xy);
    let _e159 = rect;
    param_67 = _e159.zw;
    let _e164 = unnamed.params[(25i + (3i * _e156))][0u];
    param_68 = _e164;
    let _e165 = roundBoxvf2vf2f1_((&param_66), (&param_67), (&param_68));
    return _e165;
}

fn ownShapevf2_(p_5: ptr<function, vec2<f32>>) -> f32 {
    var r: vec4<f32>;
    var radius_3: f32;
    var local_1: f32;
    var local_2: f32;
    var local_3: f32;
    var d_2: f32;
    var param_69: vec2<f32>;
    var param_70: vec2<f32>;
    var param_71: f32;
    var k_1: f32;
    var reach_1: f32;
    var local_4: f32;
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

    let _e166 = unnamed.params[5i];
    r = _e166;
    let _e168 = (*p_5)[0u];
    if (_e168 < 0f) {
        let _e171 = (*p_5)[1u];
        if (_e171 < 0f) {
            let _e174 = r[0u];
            local_2 = _e174;
        } else {
            let _e176 = r[3u];
            local_2 = _e176;
        }
        let _e177 = local_2;
        local_1 = _e177;
    } else {
        let _e179 = (*p_5)[1u];
        if (_e179 < 0f) {
            let _e182 = r[1u];
            local_3 = _e182;
        } else {
            let _e184 = r[2u];
            local_3 = _e184;
        }
        let _e185 = local_3;
        local_1 = _e185;
    }
    let _e186 = local_1;
    radius_3 = _e186;
    let _e187 = (*p_5);
    param_69 = _e187;
    let _e190 = unnamed.params[4i];
    param_70 = _e190.zw;
    let _e192 = radius_3;
    param_71 = _e192;
    let _e193 = roundBoxvf2vf2f1_((&param_69), (&param_70), (&param_71));
    d_2 = _e193;
    let _e197 = unnamed.params[8i][2u];
    if (_e197 > 0f) {
        let _e202 = unnamed.params[9i][1u];
        k_1 = _e202;
        let _e206 = unnamed.params[9i][3u];
        if (_e206 != 0f) {
            let _e211 = unnamed.params[9i][3u];
            if (_e211 > 0f) {
                let _e214 = (*p_5)[0u];
                local_4 = _e214;
            } else {
                let _e216 = (*p_5)[1u];
                local_4 = _e216;
            }
            let _e217 = local_4;
            let _e221 = unnamed.params[9i][2u];
            let _e226 = unnamed.params[9i][3u];
            reach_1 = ((_e217 - _e221) / abs(_e226));
            let _e229 = reach_1;
            let _e230 = reach_1;
            let _e236 = k_1;
            k_1 = (_e236 * exp((0.2f - sqrt(((_e229 * _e230) + 0.04f)))));
        }
        let _e238 = (*p_5);
        let _e241 = unnamed.params[8i];
        param_72 = (_e238 - _e241.xy);
        let _e246 = unnamed.params[8i];
        param_73 = _e246.zw;
        let _e251 = unnamed.params[9i][0u];
        param_74 = _e251;
        let _e252 = roundBoxvf2vf2f1_((&param_72), (&param_73), (&param_74));
        let _e253 = d_2;
        param_75 = _e253;
        param_76 = _e252;
        let _e254 = k_1;
        param_77 = _e254;
        let _e255 = unitef1f1f1_((&param_75), (&param_76), (&param_77));
        d_2 = _e255;
    }
    i_2 = 0i;
    loop {
        let _e256 = i_2;
        if (_e256 < 4i) {
            let _e258 = i_2;
            let _e263 = unnamed.params[7i][3u];
            if (f32(_e258) >= _e263) {
                break;
            }
            let _e265 = i_2;
            let _e269 = unnamed.params[(10i + _e265)];
            drop = _e269;
            let _e270 = (*p_5);
            let _e271 = drop;
            let _e276 = drop[2u];
            let _e278 = d_2;
            param_78 = _e278;
            param_79 = (length((_e270 - _e271.xy)) - _e276);
            let _e280 = drop[3u];
            param_80 = _e280;
            let _e281 = unitef1f1f1_((&param_78), (&param_79), (&param_80));
            d_2 = _e281;
            continue;
        } else {
            break;
        }
        continuing {
            let _e282 = i_2;
            i_2 = (_e282 + 1i);
        }
    }
    let _e284 = d_2;
    return _e284;
}

fn shapevf2_(p_6: ptr<function, vec2<f32>>) -> f32 {
    var d_3: f32;
    var param_81: vec2<f32>;
    var i_3: i32;
    var param_82: i32;
    var param_83: vec2<f32>;
    var param_84: f32;
    var param_85: f32;
    var param_86: f32;

    let _e149 = (*p_6);
    param_81 = _e149;
    let _e150 = ownShapevf2_((&param_81));
    d_3 = _e150;
    i_3 = 0i;
    loop {
        let _e151 = i_3;
        if (_e151 < 4i) {
            let _e153 = i_3;
            let _e158 = unnamed.params[23i][1u];
            if (f32(_e153) >= _e158) {
                break;
            }
            let _e160 = i_3;
            param_82 = _e160;
            let _e161 = (*p_6);
            param_83 = _e161;
            let _e162 = neighbori1vf2_((&param_82), (&param_83));
            let _e163 = i_3;
            let _e169 = unnamed.params[(25i + (3i * _e163))][1u];
            let _e171 = d_3;
            param_84 = _e171;
            param_85 = _e162;
            param_86 = abs(_e169);
            let _e172 = unitef1f1f1_((&param_84), (&param_85), (&param_86));
            d_3 = _e172;
            continue;
        } else {
            break;
        }
        continuing {
            let _e173 = i_3;
            i_3 = (_e173 + 1i);
        }
    }
    let _e175 = d_3;
    return _e175;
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
    var local_5: f32;
    var dist_1: f32;
    var span: f32;
    var reach_2: f32;
    var weight_1: f32;
    var dusk: f32;
    var dir_1: vec2<f32>;
    var scale: f32;
    var roll: f32;
    var u: f32;
    var crest: f32;
    var param_94: f32;
    var trough: f32;
    var param_95: f32;
    var ring: f32;
    var offset_1: vec2<f32>;
    var haze: f32;
    var param_96: f32;
    var a_2: f32;
    var at_3: vec2<f32>;
    var color: vec3<f32>;
    var param_97: vec2<f32>;
    var param_98: f32;
    var split: vec2<f32>;
    var param_99: vec2<f32>;
    var param_100: f32;
    var param_101: vec2<f32>;
    var param_102: f32;
    var phi_836_: bool;

    let _e183 = unnamed.params[8i];
    fixedArea = _e183;
    let _e185 = fixedArea[2u];
    let _e186 = (_e185 > 0f);
    phi_836_ = _e186;
    if _e186 {
        let _e187 = (*p_7);
        let _e188 = fixedArea;
        let _e192 = fixedArea[2u];
        let _e194 = fixedArea[3u];
        param_87 = (_e187 - _e188.xy);
        let _e196 = fixedArea;
        param_88 = _e196.zw;
        param_89 = min(_e192, _e194);
        let _e198 = roundBoxvf2vf2f1_((&param_87), (&param_88), (&param_89));
        phi_836_ = (_e198 < 0f);
    }
    let _e201 = phi_836_;
    if _e201 {
        let _e205 = unnamed.params[9i][0u];
        if (_e205 <= 0f) {
            return vec4<f32>(0f, 0f, 0f, 0f);
        }
        let _e207 = (*p_7);
        let _e208 = fixedArea;
        from_ = (_e207 - _e208.xy);
        let _e211 = from_;
        let _e215 = unnamed.params[9i][0u];
        inward = (_e211 * (1f + (0.16f * _e215)));
        let _e220 = fixedArea[2u];
        let _e222 = fixedArea[3u];
        let _e224 = inward;
        param_90 = _e224;
        let _e225 = fixedArea;
        param_91 = _e225.zw;
        param_92 = min(_e220, _e222);
        let _e227 = roundBoxvf2vf2f1_((&param_90), (&param_91), (&param_92));
        outside = (_e227 > 0f);
        let _e229 = fixedArea;
        let _e231 = inward;
        at_2 = (_e229.xy + _e231);
        let _e233 = at_2;
        param_93 = _e233;
        let _e234 = readPagevf2_((&param_93));
        let _e235 = outside;
        if _e235 {
            let _e239 = unnamed.params[9i][1u];
            local_5 = (1f - _e239);
        } else {
            local_5 = 1f;
        }
        let _e241 = local_5;
        let _e242 = (_e234 * _e241);
        return vec4<f32>(_e242.x, _e242.y, _e242.z, 1f);
    }
    let _e247 = (*p_7);
    dist_1 = length(_e247);
    let _e252 = unnamed.params[4i][3u];
    span = max(1f, _e252);
    let _e257 = unnamed.params[5i][3u];
    reach_2 = _e257;
    let _e258 = reach_2;
    let _e260 = reach_2;
    let _e261 = dist_1;
    weight_1 = (1f - smoothstep((0.6f * _e258), _e260, _e261));
    let _e267 = unnamed.params[9i][1u];
    let _e268 = span;
    let _e270 = reach_2;
    let _e271 = dist_1;
    dusk = (_e267 * smoothstep((0.1f * _e268), _e270, _e271));
    let _e274 = weight_1;
    if (_e274 <= 0f) {
        let _e276 = dusk;
        return vec4<f32>(0f, 0f, 0f, _e276);
    }
    let _e278 = (*p_7);
    let _e279 = dist_1;
    dir_1 = (_e278 / vec2(max(_e279, 0.001f)));
    let _e283 = span;
    scale = clamp((_e283 / 600f), 0.25f, 1f);
    let _e286 = dist_1;
    let _e291 = unnamed.params[7i][1u];
    let _e292 = span;
    roll = exp((-(_e286) / (_e291 * _e292)));
    let _e296 = dist_1;
    let _e300 = unnamed.params[5i][1u];
    let _e306 = unnamed.params[7i][3u];
    let _e309 = reach_2;
    u = ((((_e296 - _e300) * 2f) * sqrt(_e306)) / _e309);
    let _e311 = u;
    param_94 = _e311;
    let _e312 = squaref1_((&param_94));
    crest = exp(-(_e312));
    let _e315 = u;
    param_95 = ((_e315 + 2.6f) / 1.4f);
    let _e318 = squaref1_((&param_95));
    trough = exp(-(_e318));
    let _e324 = unnamed.params[5i][2u];
    let _e325 = scale;
    ring = (_e324 * _e325);
    let _e327 = (*p_7);
    let _e331 = unnamed.params[5i][0u];
    let _e335 = unnamed.params[7i][0u];
    let _e337 = roll;
    let _e340 = dir_1;
    let _e341 = crest;
    let _e345 = unnamed.params[6i][1u];
    let _e347 = trough;
    let _e351 = unnamed.params[6i][2u];
    let _e355 = ring;
    offset_1 = ((_e327 * ((_e331 * _e335) * _e337)) - ((_e340 * ((_e341 * _e345) - (_e347 * _e351))) * _e355));
    let _e361 = unnamed.params[6i][0u];
    let _e362 = scale;
    let _e364 = roll;
    let _e366 = roll;
    let _e368 = span;
    let _e371 = dist_1;
    haze = ((((_e361 * _e362) * _e364) * _e366) * smoothstep(48f, (48f + (_e368 * 0.22f)), _e371));
    let _e377 = unnamed.params[6i][3u];
    let _e378 = ring;
    let _e380 = u;
    param_96 = (((_e380 * 0.5f) + 0.2f) / 0.9f);
    let _e384 = squaref1_((&param_96));
    let _e388 = haze;
    haze = (_e388 + ((_e377 * _e378) * exp(-(_e384))));
    let _e390 = offset_1;
    let _e392 = haze;
    let _e394 = weight_1;
    a_2 = smoothstep(0.2f, 1.2f, ((length(_e390) + _e392) * _e394));
    let _e397 = a_2;
    if (_e397 <= 0f) {
        let _e399 = dusk;
        return vec4<f32>(0f, 0f, 0f, _e399);
    }
    let _e401 = (*p_7);
    let _e402 = offset_1;
    let _e403 = weight_1;
    at_3 = (_e401 + (_e402 * _e403));
    let _e406 = haze;
    let _e407 = weight_1;
    let _e409 = at_3;
    param_97 = _e409;
    param_98 = (_e406 * _e407);
    let _e410 = frostvf2f1_((&param_97), (&param_98));
    color = _e410;
    let _e411 = dir_1;
    let _e412 = crest;
    let _e414 = ring;
    let _e419 = unnamed.params[7i][2u];
    let _e421 = weight_1;
    split = ((((_e411 * _e412) * _e414) * _e419) * _e421);
    let _e423 = split;
    let _e424 = split;
    if (dot(_e423, _e424) > 0.09f) {
        let _e427 = at_3;
        let _e428 = split;
        let _e430 = haze;
        let _e431 = weight_1;
        param_99 = (_e427 + _e428);
        param_100 = (_e430 * _e431);
        let _e433 = frostvf2f1_((&param_99), (&param_100));
        color[0u] = _e433.x;
        let _e436 = at_3;
        let _e437 = split;
        let _e439 = haze;
        let _e440 = weight_1;
        param_101 = (_e436 - _e437);
        param_102 = (_e439 * _e440);
        let _e442 = frostvf2f1_((&param_101), (&param_102));
        color[2u] = _e442.z;
    }
    let _e445 = color;
    let _e446 = a_2;
    let _e448 = dusk;
    let _e450 = ((_e445 * _e446) * (1f - _e448));
    let _e451 = a_2;
    let _e452 = dusk;
    let _e453 = a_2;
    return vec4<f32>(_e450.x, _e450.y, _e450.z, (_e451 + (_e452 * (1f - _e453))));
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

    let _e152 = (*p_8)[0u];
    let _e156 = unnamed.params[4i][3u];
    let _e158 = (*p_8)[0u];
    x_1 = min(_e152, (_e156 - _e158));
    let _e162 = (*p_8)[1u];
    let _e166 = unnamed.params[5i][0u];
    let _e168 = (*p_8)[1u];
    y_1 = min(_e162, (_e166 - _e168));
    let _e171 = x_1;
    let _e174 = (*p_8)[1u];
    progress = (vec2<f32>((_e171 / 143f), (_e174 / 120f)) * 4f);
    variance = 0f;
    i_4 = 0i;
    loop {
        let _e178 = i_4;
        if (_e178 < 4i) {
            let _e180 = progress;
            let _e181 = i_4;
            mask = clamp((_e180 - vec2(f32(_e181))), vec2<f32>(0f, 0f), vec2<f32>(1f, 1f));
            let _e186 = i_4;
            let _e188 = i_4;
            let _e193 = mask[0u];
            let _e196 = mask[1u];
            let _e198 = variance;
            variance = (_e198 + ((f32(((_e186 + 1i) * (_e188 + 1i))) * _e193) * _e196));
            continue;
        } else {
            break;
        }
        continuing {
            let _e200 = i_4;
            i_4 = (_e200 + 1i);
        }
    }
    let _e205 = unnamed.params[5i][1u];
    let _e206 = variance;
    sigma_2 = (_e205 * sqrt((_e206 / 30f)));
    let _e213 = unnamed.params[5i][2u];
    let _e214 = y_1;
    let _e217 = sigma_2;
    alpha = ((_e213 * smoothstep(0f, 20f, _e214)) * smoothstep(0f, 0.9f, _e217));
    let _e220 = (*p_8);
    param_103 = _e220;
    let _e221 = sigma_2;
    param_104 = _e221;
    let _e222 = frostvf2f1_((&param_103), (&param_104));
    let _e223 = alpha;
    let _e224 = (_e222 * _e223);
    let _e225 = alpha;
    return vec4<f32>(_e224.x, _e224.y, _e224.z, _e225);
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
    var d_4: f32;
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
    var side: f32;
    var local_6: f32;
    var t_1: f32;
    var w: f32;
    var pigment: vec4<f32>;
    var local_7: f32;
    var mask_1: f32;
    var shadow: vec4<f32>;
    var vertical: f32;
    var fall: f32;
    var shade: f32;
    var contact: f32;
    var param_113: vec2<f32>;
    var ambient: f32;
    var param_114: vec2<f32>;
    var outside_1: vec4<f32>;
    var glint: vec4<f32>;
    var radial: vec2<f32>;
    var glow: f32;
    var page: vec3<f32>;
    var halo: f32;
    var lum: f32;
    var gain: f32;
    var peak: f32;
    var alpha_1: f32;
    var opacity: f32;
    var e_1: f32;
    var dir_2: vec2<f32>;
    var param_115: vec2<f32>;
    var param_116: vec2<f32>;
    var optical: vec4<f32>;
    var extra: i32;
    var lighting: vec4<f32>;
    var local_8: vec4<f32>;
    var tuning: vec4<f32>;
    var local_9: vec4<f32>;
    var t_2: f32;
    var thickness: f32;
    var edge: f32;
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
    var local_10: f32;
    var at_4: vec2<f32>;
    var glass_1: vec3<f32>;
    var surface_1: vec4<f32>;
    var thumb: bool;
    var pigment_1: vec3<f32>;
    var local_11: vec3<f32>;
    var local_12: vec3<f32>;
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
    var local_13: f32;
    var clear_1: vec3<f32>;
    var param_132: vec2<f32>;
    var param_133: f32;
    var split_1: vec2<f32>;
    var param_134: vec2<f32>;
    var param_135: f32;
    var param_136: vec2<f32>;
    var param_137: f32;
    var local_14: vec3<f32>;
    var up: f32;
    var down: f32;
    var right: f32;
    var left: f32;
    var light: f32;
    var top: f32;
    var reflection: vec3<f32>;
    var ratio: f32;
    var inner: f32;
    var param_138: f32;
    var param_139: f32;
    var param_140: f32;
    var param_141: f32;
    var rimSize: f32;
    var rim_1: f32;
    var specular: f32;
    var param_142: f32;
    var param_143: f32;
    var param_144: f32;
    var param_145: f32;
    var front: f32;
    var lean: f32;
    var param_146: f32;
    var shine: f32;
    var bounce: vec3<f32>;
    var param_147: vec2<f32>;
    var param_148: vec3<f32>;
    var param_149: vec2<f32>;
    var param_150: vec2<f32>;
    var param_151: f32;
    var param_152: f32;
    var param_153: f32;
    var param_154: f32;
    var param_155: f32;
    var warm: f32;
    var value_1: f32;
    var press: vec4<f32>;
    var white: f32;
    var interior: f32;
    var line: vec4<f32>;
    var stroke: vec4<f32>;
    var aim: f32;
    var across_2: f32;
    var phi_1834_: bool;
    var phi_2133_: bool;
    var phi_2139_: bool;
    var phi_2145_: bool;
    var phi_2304_: bool;
    var phi_2349_: bool;
    var phi_2636_: bool;
    var phi_2838_: bool;
    var phi_2871_: bool;

    let _e296 = gl_FragCoord_1;
    px = _e296.xy;
    let _e298 = px;
    let _e301 = unnamed.params[1i];
    let _e306 = unnamed.params[0i];
    let _e311 = unnamed.params[4i];
    p_9 = (((_e298 - _e301.xy) / _e306.zw) - _e311.xy);
    let _e317 = unnamed.params[4i][2u];
    if (_e317 == -2f) {
        let _e319 = p_9;
        param_105 = _e319;
        let _e320 = toastHeadvf2_((&param_105));
        outputColor = _e320;
        return;
    }
    let _e324 = unnamed.params[4i][2u];
    if (_e324 == -1f) {
        let _e326 = p_9;
        param_106 = _e326;
        let _e327 = gatherPagevf2_((&param_106));
        outputColor = _e327;
        return;
    }
    let _e330 = unnamed.params[4i];
    halfSize_1 = _e330.zw;
    let _e332 = p_9;
    let _e333 = halfSize_1;
    n = (_e332 / _e333);
    let _e338 = unnamed.params[7i][0u];
    unit = _e338;
    let _e342 = unnamed.params[0i][2u];
    let _e346 = unnamed.params[0i][3u];
    aa = (1f / min(_e342, _e346));
    let _e349 = p_9;
    param_107 = _e349;
    let _e350 = ownShapevf2_((&param_107));
    mine = _e350;
    let _e351 = mine;
    d_4 = _e351;
    cover = 1f;
    share = 1f;
    nearbyGlow = 0f;
    let _e355 = unnamed.params[14i][0u];
    bevel = _e355;
    let _e358 = unnamed.params[6i];
    tint = _e358;
    let _e362 = unnamed.params[23i][1u];
    if (_e362 > 0f) {
        total = 1f;
        colors = 1f;
        let _e365 = tint[3u];
        clearBody = (_e365 < 1f);
        i_5 = 0i;
        loop {
            let _e367 = i_5;
            if (_e367 < 4i) {
                let _e369 = i_5;
                let _e374 = unnamed.params[23i][1u];
                if (f32(_e369) >= _e374) {
                    break;
                }
                let _e376 = i_5;
                param_108 = _e376;
                let _e377 = p_9;
                param_109 = _e377;
                let _e378 = neighbori1vf2_((&param_108), (&param_109));
                other = _e378;
                let _e379 = i_5;
                let _e384 = unnamed.params[(25i + (3i * _e379))];
                peer = _e384;
                let _e386 = peer[1u];
                k_2 = abs(_e386);
                let _e388 = d_4;
                param_110 = _e388;
                let _e389 = other;
                param_111 = _e389;
                let _e390 = k_2;
                param_112 = _e390;
                let _e391 = unitef1f1f1_((&param_110), (&param_111), (&param_112));
                d_4 = _e391;
                let _e392 = mine;
                let _e393 = other;
                side = (_e392 - _e393);
                let _e395 = share;
                let _e396 = side;
                let _e397 = aa;
                share = min(_e395, clamp((0.5f - (_e396 / (4f * _e397))), 0f, 1f));
                let _e404 = peer[1u];
                if (_e404 > 0f) {
                    let _e406 = side;
                    let _e407 = aa;
                    local_6 = step(_e406, (4f + (2f * _e407)));
                } else {
                    let _e411 = side;
                    local_6 = (1f - smoothstep(-4f, 4f, _e411));
                }
                let _e414 = local_6;
                let _e415 = cover;
                cover = (_e415 * _e414);
                let _e417 = side;
                let _e418 = k_2;
                t_1 = clamp((0.5f + (_e417 / _e418)), 0f, 1f);
                let _e422 = t_1;
                let _e423 = t_1;
                w = (_e422 / max((1f - _e423), 0.0001f));
                let _e427 = w;
                let _e428 = total;
                total = (_e428 + _e427);
                let _e430 = w;
                let _e432 = peer[2u];
                let _e434 = bevel;
                bevel = (_e434 + (_e430 * _e432));
                let _e436 = i_5;
                let _e441 = unnamed.params[(26i + (3i * _e436))];
                pigment = _e441;
                let _e442 = clearBody;
                let _e444 = pigment[3u];
                if (_e442 != (_e444 < 1f)) {
                    let _e447 = clearBody;
                    if _e447 {
                        let _e448 = t_1;
                        local_7 = min(1f, (2f * _e448));
                    } else {
                        local_7 = 0f;
                    }
                    let _e451 = local_7;
                    t_1 = _e451;
                    let _e452 = t_1;
                    let _e453 = t_1;
                    w = (_e452 / max((1f - _e453), 0.0001f));
                }
                let _e457 = w;
                let _e458 = pigment;
                let _e460 = tint;
                tint = (_e460 + (_e458 * _e457));
                let _e462 = w;
                let _e463 = colors;
                colors = (_e463 + _e462);
                let _e466 = peer[3u];
                let _e467 = side;
                let _e472 = halfSize_1[1u];
                let _e477 = nearbyGlow;
                nearbyGlow = (_e477 + (_e466 * exp((-(max(0f, -(_e467))) / max(_e472, 0.5f)))));
                continue;
            } else {
                break;
            }
            continuing {
                let _e479 = i_5;
                i_5 = (_e479 + 1i);
            }
        }
        let _e481 = colors;
        let _e482 = tint;
        tint = (_e482 / vec4(_e481));
        let _e485 = total;
        let _e486 = bevel;
        bevel = (_e486 / _e485);
    }
    let _e488 = aa;
    let _e490 = aa;
    let _e491 = d_4;
    mask_1 = (1f - smoothstep(-(_e488), _e490, _e491));
    let _e496 = unnamed.params[15i];
    shadow = _e496;
    let _e498 = n[1u];
    vertical = (0.08f + (smoothstep(-0.1f, 0.9f, _e498) * 0.92f));
    let _e502 = unit;
    let _e504 = unit;
    let _e506 = d_4;
    let _e509 = shadow[3u];
    fall = mix(smoothstep((-4f * _e502), (14f * _e504), _e506), 1f, _e509);
    shade = 0f;
    let _e512 = shadow[0u];
    let _e514 = fall;
    if ((_e512 > 0f) && (_e514 > 0f)) {
        let _e517 = p_9;
        let _e519 = shadow[2u];
        param_113 = (_e517 - vec2<f32>(0f, _e519));
        let _e522 = shapevf2_((&param_113));
        contact = _e522;
        let _e523 = p_9;
        let _e525 = shadow[2u];
        param_114 = (_e523 - vec2<f32>(0f, (_e525 * 1.6f)));
        let _e529 = shapevf2_((&param_114));
        ambient = _e529;
        let _e531 = shadow[0u];
        let _e532 = vertical;
        let _e534 = fall;
        let _e536 = unit;
        let _e539 = shadow[1u];
        let _e540 = contact;
        let _e543 = unit;
        let _e546 = shadow[1u];
        let _e548 = ambient;
        shade = min(0.85f, (((_e531 * _e532) * _e534) * ((2f - smoothstep((-6f * _e536), _e539, _e540)) - smoothstep((-10f * _e543), (1.5f * _e546), _e548))));
    }
    let _e553 = shade;
    outside_1 = vec4<f32>(0f, 0f, 0f, (1f - pow((1f - _e553), 0.45454547f)));
    let _e560 = unnamed.params[19i];
    glint = _e560;
    let _e561 = p_9;
    let _e562 = glint;
    let _e566 = glint[2u];
    radial = ((_e561 - _e562.xy) / vec2(max(_e566, 1f)));
    let _e571 = glint[3u];
    let _e572 = radial;
    let _e573 = radial;
    let _e578 = nearbyGlow;
    glow = ((_e571 * exp(-(dot(_e572, _e573)))) + _e578);
    let _e580 = glow;
    let _e581 = (_e580 > 0f);
    phi_1834_ = _e581;
    if _e581 {
        let _e585 = unnamed.params[23i][0u];
        phi_1834_ = (_e585 > 0f);
    }
    let _e588 = phi_1834_;
    if _e588 {
        let _e591 = unnamed.params[22i];
        page = _e591.xyz;
        let _e593 = glow;
        let _e597 = unnamed.params[23i][0u];
        let _e599 = d_4;
        let _e602 = unit;
        halo = ((_e593 * _e597) * exp((-(max(0f, _e599)) / max((_e602 * 28f), 0.5f))));
        let _e608 = unit;
        let _e610 = unit;
        let _e612 = d_4;
        let _e615 = halo;
        halo = (_e615 * (1f - smoothstep((26f * _e608), (55f * _e610), _e612)));
        let _e617 = page;
        lum = max(dot(_e617, vec3<f32>(0.2126f, 0.7152f, 0.0722f)), 0.0001f);
        let _e620 = lum;
        let _e621 = halo;
        let _e625 = lum;
        gain = ((pow(_e620, (1f / (1f + _e621))) / _e625) - 1f);
        let _e629 = page[0u];
        let _e631 = page[1u];
        let _e633 = page[2u];
        peak = max(_e629, max(_e631, _e633));
        let _e636 = gain;
        let _e637 = peak;
        let _e639 = peak;
        alpha_1 = clamp(((_e636 * _e637) / max(0.001f, (1f - _e639))), 0f, 1f);
        let _e644 = outside_1;
        let _e645 = alpha_1;
        let _e648 = page;
        let _e649 = alpha_1;
        let _e650 = peak;
        let _e653 = (_e648 * (_e649 / max(_e650, 0.001f)));
        let _e654 = alpha_1;
        outside_1 = ((_e644 * (1f - _e645)) + vec4<f32>(_e653.x, _e653.y, _e653.z, _e654));
    }
    let _e663 = unnamed.params[2i][0u];
    let _e667 = unnamed.params[7i][2u];
    opacity = (_e663 * _e667);
    let _e669 = share;
    let _e670 = outside_1;
    outside_1 = (_e670 * _e669);
    let _e672 = cover;
    let _e674 = mask_1;
    if ((_e672 <= 0f) || (_e674 <= 0f)) {
        let _e677 = outside_1;
        let _e678 = opacity;
        let _e680 = mask_1;
        outputColor = ((_e677 * _e678) * (1f - _e680));
        return;
    }
    let _e683 = unit;
    e_1 = max(0.1f, (1.25f * _e683));
    let _e686 = p_9;
    let _e687 = e_1;
    param_115 = (_e686 + vec2<f32>(_e687, 0f));
    let _e690 = shapevf2_((&param_115));
    let _e691 = p_9;
    let _e692 = e_1;
    param_116 = (_e691 + vec2<f32>(0f, _e692));
    let _e695 = shapevf2_((&param_116));
    let _e697 = d_4;
    dir_2 = normalize(((vec2<f32>(_e690, _e695) - vec2(_e697)) + vec2(0.000001f)));
    let _e705 = unnamed.params[14i];
    optical = _e705;
    let _e709 = unnamed.params[23i][3u];
    extra = i32(max(0f, -(_e709)));
    let _e713 = extra;
    if (_e713 > 0i) {
        let _e715 = extra;
        let _e719 = unnamed.params[(_e715 + 1i)];
        local_8 = _e719;
    } else {
        local_8 = vec4<f32>(1f, 1f, 1f, 1f);
    }
    let _e720 = local_8;
    lighting = _e720;
    let _e721 = extra;
    if (_e721 > 0i) {
        let _e723 = extra;
        let _e727 = unnamed.params[(_e723 + 2i)];
        local_9 = _e727;
    } else {
        local_9 = vec4<f32>(1f, 10f, 0.35f, 2.2f);
    }
    let _e728 = local_9;
    tuning = _e728;
    let _e729 = d_4;
    let _e731 = bevel;
    t_2 = pow(clamp((-(_e729) / _e731), 0f, 1f), 0.71428573f);
    let _e735 = t_2;
    let _e736 = t_2;
    thickness = sqrt(max(0f, (_e735 * (2f - _e736))));
    let _e741 = bevel;
    let _e745 = unnamed.params[20i][0u];
    let _e747 = d_4;
    edge = (1f - smoothstep(0f, (_e741 * _e745), -(_e747)));
    let _e754 = unnamed.params[18i][2u];
    bezel = (_e754 < 0f);
    let _e756 = bezel;
    if _e756 {
        let _e760 = unnamed.params[18i][2u];
        width_1 = -(_e760);
        let _e762 = d_4;
        let _e764 = width_1;
        depth = clamp((-(_e762) / _e764), 0f, 1f);
        let _e768 = optical[1u];
        let _e769 = depth;
        let _e770 = depth;
        pull = (_e768 * (1f - sqrt((_e769 * (2f - _e770)))));
        let _e776 = p_9;
        param_117 = _e776;
        let _e777 = halfSize_1;
        param_118 = _e777;
        let _e778 = width_1;
        param_119 = _e778;
        let _e779 = e_1;
        param_120 = _e779;
        let _e780 = fieldNormalvf2vf2f1f1_((&param_117), (&param_118), (&param_119), (&param_120));
        let _e782 = pull;
        bend = (-(_e780) * _e782);
    } else {
        let _e787 = unnamed.params[18i][2u];
        if (_e787 > 0f) {
            let _e790 = halfSize_1[0u];
            let _e792 = halfSize_1[1u];
            let _e797 = unnamed.params[20i][0u];
            depth_1 = max((min(_e790, _e792) * _e797), 0.01f);
            let _e800 = d_4;
            let _e802 = depth_1;
            let _e809 = unnamed.params[20i][1u];
            ring_1 = pow(clamp((1f - (abs(_e800) / _e802)), 0f, 1f), _e809);
            let _e813 = unnamed.params[0i];
            let _e817 = unnamed.params[0i];
            view = (_e813.xy / _e817.zw);
            let _e820 = p_9;
            let _e822 = p_9;
            let _e827 = ring_1;
            let _e832 = unnamed.params[18i][2u];
            let _e834 = view;
            bend = ((((-(_e820) / vec2(max(length(_e822), 0.01f))) * _e827) * _e832) * _e834);
            let _e836 = ring_1;
            edge = _e836;
        } else {
            let _e837 = dir_2;
            way = _e837;
            let _e838 = extra;
            let _e839 = (_e838 > 0i);
            phi_2133_ = _e839;
            if _e839 {
                let _e840 = bevel;
                let _e844 = unnamed.params[20i][0u];
                let _e849 = unnamed.params[5i][0u];
                phi_2133_ = ((_e840 * _e844) > _e849);
            }
            let _e852 = phi_2133_;
            phi_2139_ = _e852;
            if _e852 {
                let _e856 = unnamed.params[7i][3u];
                phi_2139_ = (_e856 == 0f);
            }
            let _e859 = phi_2139_;
            phi_2145_ = _e859;
            if _e859 {
                let _e863 = unnamed.params[8i][2u];
                phi_2145_ = (_e863 == 0f);
            }
            let _e866 = phi_2145_;
            if _e866 {
                let _e867 = bevel;
                let _e871 = unnamed.params[20i][0u];
                let _e873 = p_9;
                param_121 = _e873;
                let _e874 = halfSize_1;
                param_122 = _e874;
                param_123 = (_e867 * _e871);
                let _e875 = e_1;
                param_124 = _e875;
                let _e876 = fieldNormalvf2vf2f1f1_((&param_121), (&param_122), (&param_123), (&param_124));
                way = _e876;
            }
            let _e877 = way;
            let _e880 = optical[1u];
            let _e882 = edge;
            let _e886 = unnamed.params[20i][1u];
            bend = ((-(_e877) * _e880) * pow(_e882, _e886));
        }
    }
    let _e889 = bezel;
    if _e889 {
        let _e891 = optical[2u];
        local_10 = _e891;
    } else {
        let _e893 = optical[2u];
        let _e894 = thickness;
        local_10 = (1f + (_e893 * _e894));
    }
    let _e897 = local_10;
    zoom = _e897;
    let _e898 = p_9;
    let _e899 = zoom;
    let _e905 = unnamed.params[18i][3u];
    at_4 = ((_e898 / vec2(_e899)) + vec2<f32>(_e905, 0f));
    glass_1 = vec3<f32>(0f, 0f, 0f);
    let _e910 = unnamed.params[16i];
    surface_1 = _e910;
    let _e914 = unnamed.params[20i][3u];
    thumb = (_e914 < 0f);
    let _e916 = thumb;
    if _e916 {
        let _e917 = thickness;
        local_11 = mix(vec3<f32>(1f, 1f, 1f), vec3<f32>(0.9137255f, 0.92156863f, 0.9372549f), vec3(pow((1f - _e917), 1.6f)));
    } else {
        let _e922 = tint;
        local_11 = _e922.xyz;
    }
    let _e924 = local_11;
    pigment_1 = _e924;
    let _e926 = tint[3u];
    if (_e926 >= 1f) {
        let _e928 = thumb;
        if _e928 {
            let _e929 = pigment_1;
            local_12 = _e929;
        } else {
            let _e930 = tint;
            let _e932 = p_9;
            param_125 = _e932;
            let _e933 = readPagevf2_((&param_125));
            let _e934 = edge;
            local_12 = mix(_e930.xyz, _e933, vec3((_e934 * 0.1f)));
        }
        let _e938 = local_12;
        glass_1 = _e938;
    } else {
        let _e939 = bezel;
        if _e939 {
            let _e940 = at_4;
            let _e941 = bend;
            let _e943 = bend;
            let _e948 = unnamed.params[20i][2u];
            let _e951 = aa;
            param_126 = (_e940 + _e941);
            param_127 = ((-(_e943) * _e948) * 0.2f);
            let _e954 = optical[3u];
            param_128 = _e954;
            param_129 = (1f / _e951);
            let _e955 = readBezelvf2vf2f1f1_((&param_126), (&param_127), (&param_128), (&param_129));
            glass_1 = _e955;
            let _e956 = glass_1;
            let _e959 = glass_1;
            let _e961 = surface_1[3u];
            glass_1 = mix(vec3(dot(_e956, vec3<f32>(0.2126f, 0.7152f, 0.0722f))), _e959, vec3(_e961));
        } else {
            let _e964 = edge;
            rimBlur = pow(_e964, 1.3f);
            let _e967 = optical[3u];
            let _e969 = surface_1[2u];
            let _e970 = rimBlur;
            sigma_3 = (_e967 * mix(1f, _e969, _e970));
            let _e973 = sigma_3;
            if (_e973 > 0f) {
                let _e975 = at_4;
                let _e976 = bend;
                param_130 = (_e975 + _e976);
                let _e978 = sigma_3;
                param_131 = _e978;
                let _e979 = frostvf2f1_((&param_130), (&param_131));
                glass_1 = _e979;
            }
            let _e980 = sigma_3;
            let _e981 = (_e980 <= 0f);
            phi_2304_ = _e981;
            if !(_e981) {
                let _e984 = surface_1[1u];
                phi_2304_ = (_e984 < 1f);
            }
            let _e987 = phi_2304_;
            if _e987 {
                let _e991 = unnamed.params[18i][2u];
                if (_e991 > 0f) {
                    local_13 = 0f;
                } else {
                    let _e994 = tuning[2u];
                    let _e996 = tuning[3u];
                    let _e997 = rimBlur;
                    local_13 = mix(_e994, _e996, _e997);
                }
                let _e999 = local_13;
                let _e1000 = unit;
                let _e1001 = aa;
                lod = (_e999 + log2(max(0.001f, (_e1000 / (2.27f * _e1001)))));
                let _e1007 = lod;
                let _e1011 = unnamed.params[2i][3u];
                lod = clamp(_e1007, 0f, _e1011);
                let _e1013 = at_4;
                let _e1014 = bend;
                param_132 = (_e1013 + _e1014);
                let _e1016 = lod;
                param_133 = _e1016;
                let _e1017 = frostTapvf2f1_((&param_132), (&param_133));
                clear_1 = _e1017;
                let _e1018 = edge;
                let _e1019 = (_e1018 > 0.001f);
                phi_2349_ = _e1019;
                if _e1019 {
                    let _e1023 = unnamed.params[20i][2u];
                    phi_2349_ = (_e1023 > 0f);
                }
                let _e1026 = phi_2349_;
                if _e1026 {
                    let _e1027 = bend;
                    let _e1031 = unnamed.params[20i][2u];
                    split_1 = ((_e1027 * _e1031) * 0.35f);
                    let _e1034 = at_4;
                    let _e1035 = bend;
                    let _e1037 = split_1;
                    param_134 = ((_e1034 + _e1035) + _e1037);
                    let _e1039 = lod;
                    param_135 = _e1039;
                    let _e1040 = frostTapvf2f1_((&param_134), (&param_135));
                    clear_1[0u] = _e1040.x;
                    let _e1043 = at_4;
                    let _e1044 = bend;
                    let _e1046 = split_1;
                    param_136 = ((_e1043 + _e1044) - _e1046);
                    let _e1048 = lod;
                    param_137 = _e1048;
                    let _e1049 = frostTapvf2f1_((&param_136), (&param_137));
                    clear_1[2u] = _e1049.z;
                }
                let _e1052 = sigma_3;
                if (_e1052 > 0f) {
                    let _e1054 = clear_1;
                    let _e1055 = glass_1;
                    let _e1057 = surface_1[1u];
                    local_14 = mix(_e1054, _e1055, vec3(_e1057));
                } else {
                    let _e1060 = clear_1;
                    local_14 = _e1060;
                }
                let _e1061 = local_14;
                glass_1 = _e1061;
            }
            let _e1062 = glass_1;
            let _e1065 = glass_1;
            let _e1067 = surface_1[3u];
            glass_1 = mix(vec3(dot(_e1062, vec3<f32>(0.2126f, 0.7152f, 0.0722f))), _e1065, vec3(_e1067));
        }
    }
    let _e1071 = dir_2[1u];
    up = max(0f, -(_e1071));
    let _e1075 = dir_2[1u];
    down = max(0f, _e1075);
    let _e1078 = dir_2[0u];
    right = max(0f, _e1078);
    let _e1081 = dir_2[0u];
    left = max(0f, -(_e1081));
    let _e1085 = surface_1[0u];
    light = _e1085;
    let _e1087 = n[1u];
    let _e1091 = n[0u];
    top = ((((1f - smoothstep(-0.05f, 0.75f, _e1087)) * (1f - (_e1091 * 0.12f))) * 0.18f) + 0.02f);
    let _e1097 = top;
    let _e1099 = light;
    let _e1102 = lighting[2u];
    reflection = pow(max(vec3<f32>(0f, 0f, 0f), (vec3(1f) - (((vec3<f32>(1f, 1f, 0.72f) * _e1097) * _e1099) * _e1102))), vec3<f32>(0.45454547f, 0.45454547f, 0.45454547f));
    let _e1108 = reflection;
    let _e1109 = glass_1;
    glass_1 = (_e1109 * _e1108);
    let _e1112 = tint[3u];
    if (_e1112 < 1f) {
        let _e1114 = glass_1;
        let _e1115 = pigment_1;
        let _e1117 = tint[3u];
        glass_1 = mix(_e1114, _e1115, vec3(_e1117));
    }
    let _e1120 = d_4;
    let _e1121 = bevel;
    ratio = (_e1120 / _e1121);
    let _e1123 = light;
    let _e1126 = lighting[1u];
    inner = ((0.1f * _e1123) * _e1126);
    let _e1128 = inner;
    let _e1130 = ratio;
    let _e1133 = up;
    let _e1134 = left;
    let _e1137 = right;
    let _e1140 = down;
    param_138 = (((_e1128 * 2.2f) * smoothstep(-0.19f, -0.024f, _e1130)) * (((_e1133 + (0.6f * _e1134)) + (0.3f * _e1137)) + (0.15f * _e1140)));
    let _e1144 = dimLightf1_((&param_138));
    let _e1145 = glass_1;
    glass_1 = (_e1145 * _e1144);
    let _e1147 = inner;
    let _e1149 = ratio;
    let _e1152 = left;
    param_139 = (((_e1147 * 2f) * smoothstep(-0.73f, -0.13f, _e1149)) * _e1152);
    let _e1154 = dimLightf1_((&param_139));
    let _e1155 = glass_1;
    glass_1 = (_e1155 * _e1154);
    let _e1157 = inner;
    let _e1159 = ratio;
    param_140 = ((_e1159 + 0.45f) / 0.26f);
    let _e1162 = squaref1_((&param_140));
    let _e1166 = right;
    let _e1168 = up;
    let _e1171 = left;
    let _e1174 = down;
    param_141 = (((_e1157 * 1.5f) * exp(-(_e1162))) * ((((0.9f * _e1166) + (0.5f * _e1168)) + (0.4f * _e1171)) + (0.3f * _e1174)));
    let _e1178 = dimLightf1_((&param_141));
    let _e1179 = glass_1;
    glass_1 = (_e1179 * _e1178);
    let _e1181 = aa;
    let _e1183 = unit;
    let _e1188 = unnamed.params[18i][1u];
    rimSize = (max((_e1181 * 1.1f), _e1183) * _e1188);
    let _e1190 = rimSize;
    let _e1192 = d_4;
    let _e1193 = rimSize;
    rim_1 = (1f - smoothstep(0f, (_e1190 * 1.6f), abs((_e1192 + (1.8f * _e1193)))));
    let _e1199 = right;
    param_142 = _e1199;
    let _e1200 = squaref1_((&param_142));
    let _e1202 = p_9[1u];
    let _e1203 = unit;
    param_143 = (_e1202 / (30f * _e1203));
    let _e1206 = squaref1_((&param_143));
    let _e1211 = down;
    param_144 = _e1211;
    let _e1212 = squaref1_((&param_144));
    let _e1215 = left;
    param_145 = _e1215;
    let _e1216 = squaref1_((&param_145));
    specular = ((((_e1200 * exp(-(_e1206))) * 0.9f) + (0.2f * _e1212)) + (0.55f * _e1216));
    let _e1219 = dir_2;
    front = dot(_e1219, vec2<f32>(0.9f, 0.436f));
    lean = 0.4f;
    let _e1221 = extra;
    if (_e1221 > 0i) {
        let _e1224 = tuning[1u];
        if (_e1224 > 4f) {
            lean = 0f;
        } else {
            let _e1226 = dir_2;
            let _e1228 = tuning[1u];
            let _e1231 = tuning[1u];
            front = dot(_e1226, vec2<f32>(cos(_e1228), sin(_e1231)));
        }
    }
    let _e1235 = specular;
    let _e1236 = front;
    param_146 = _e1236;
    let _e1237 = squaref1_((&param_146));
    let _e1238 = front;
    let _e1242 = lean;
    specular = mix(_e1235, (_e1237 * select(0.55f, 0.9f, (_e1238 > 0f))), _e1242);
    let _e1247 = unnamed.params[23i][2u];
    let _e1249 = specular;
    let _e1251 = rim_1;
    shine = (((_e1247 * 0.55f) * _e1249) * _e1251);
    let _e1253 = extra;
    let _e1254 = (_e1253 > 0i);
    phi_2636_ = _e1254;
    if _e1254 {
        let _e1258 = unnamed.params[23i][2u];
        phi_2636_ = (_e1258 > 0f);
    }
    let _e1261 = phi_2636_;
    if _e1261 {
        let _e1263 = lighting[0u];
        let _e1265 = light;
        let _e1267 = thickness;
        let _e1271 = right;
        let _e1272 = front;
        let _e1274 = lean;
        let _e1277 = shine;
        shine = (_e1277 + ((((0.02f * _e1263) * _e1265) * pow((1f - _e1267), 6f)) * mix(_e1271, max(0f, _e1272), _e1274)));
    }
    let _e1279 = shine;
    if (_e1279 > 0f) {
        let _e1281 = p_9;
        let _e1282 = dir_2;
        let _e1283 = unit;
        let _e1285 = d_4;
        param_147 = (_e1281 + (_e1282 * ((10f * _e1283) - _e1285)));
        let _e1289 = readPagevf2_((&param_147));
        bounce = _e1289;
        let _e1290 = shine;
        let _e1291 = bounce;
        let _e1295 = glass_1;
        glass_1 = (_e1295 + (mix(vec3<f32>(1f, 1f, 1f), _e1291, vec3(0.4f)) * _e1290));
    }
    let _e1300 = unnamed.params[22i][3u];
    if (_e1300 > 0f) {
        let _e1303 = halfSize_1[0u];
        let _e1305 = halfSize_1[1u];
        let _e1308 = tuning[0u];
        let _e1310 = tint[3u];
        let _e1313 = glass_1;
        param_148 = _e1313;
        let _e1314 = p_9;
        param_149 = _e1314;
        let _e1315 = dir_2;
        param_150 = _e1315;
        let _e1316 = d_4;
        param_151 = _e1316;
        param_152 = min(_e1303, _e1305);
        let _e1317 = rim_1;
        param_153 = _e1317;
        let _e1318 = rimSize;
        param_154 = _e1318;
        param_155 = (_e1308 * (1f - _e1310));
        let _e1319 = mirrorRimvf3vf2vf2f1f1f1f1f1_((&param_148), (&param_149), (&param_150), (&param_151), (&param_152), (&param_153), (&param_154), (&param_155));
        glass_1 = _e1319;
    }
    let _e1321 = n[1u];
    let _e1323 = down;
    let _e1324 = ratio;
    warm = mix(smoothstep(-0.15f, 1f, _e1321), _e1323, smoothstep(-0.55f, -0.22f, _e1324));
    let _e1327 = light;
    let _e1330 = lighting[3u];
    let _e1332 = warm;
    let _e1334 = thickness;
    let _e1337 = glass_1;
    glass_1 = (_e1337 + ((((vec3<f32>(0.052f, 0.04784f, 0.04472f) * _e1327) * _e1330) * _e1332) * smoothstep(0.72f, 0.98f, _e1334)));
    let _e1339 = glow;
    if (_e1339 > 0f) {
        let _e1341 = glass_1;
        value_1 = max(dot(_e1341, vec3<f32>(0.2126f, 0.7152f, 0.0722f)), 0.0001f);
        let _e1344 = value_1;
        let _e1345 = glow;
        let _e1349 = value_1;
        let _e1351 = glass_1;
        glass_1 = (_e1351 * (pow(_e1344, (1f / (1f + _e1345))) / _e1349));
    }
    let _e1355 = unnamed.params[21i];
    press = _e1355;
    let _e1357 = press[3u];
    let _e1358 = p_9;
    let _e1359 = press;
    let _e1364 = press[2u];
    white = clamp((_e1357 * (1f - (length((_e1358 - _e1359.xy)) / max(0.01f, _e1364)))), 0f, 1f);
    let _e1370 = glass_1;
    let _e1371 = white;
    glass_1 = mix(_e1370, vec3<f32>(1f, 1f, 1f), vec3(_e1371));
    let _e1377 = unnamed.params[20i][2u];
    if (_e1377 < 0f) {
        let _e1379 = unit;
        let _e1381 = d_4;
        interior = smoothstep(0f, (18f * _e1379), -(_e1381));
        let _e1384 = glass_1;
        let _e1385 = glass_1;
        let _e1388 = unnamed.params[6i];
        let _e1393 = unnamed.params[20i][2u];
        let _e1397 = interior;
        glass_1 = mix(_e1384, min(_e1385, (_e1388.xyz * -(_e1393))), vec3(_e1397));
    }
    let _e1402 = unnamed.params[17i];
    line = _e1402;
    let _e1403 = glass_1;
    let _e1404 = line;
    let _e1407 = line[3u];
    let _e1411 = unnamed.params[18i][0u];
    let _e1413 = aa;
    let _e1418 = unnamed.params[18i][0u];
    let _e1420 = aa;
    let _e1422 = d_4;
    glass_1 = mix(_e1403, _e1404.xyz, vec3((_e1407 * smoothstep((-(_e1411) - _e1413), (-(_e1418) + _e1420), _e1422))));
    let _e1427 = extra;
    if (_e1427 > 0i) {
        let _e1432 = unnamed.params[20i][3u];
        let _e1433 = (_e1432 > 0f);
        phi_2838_ = _e1433;
        if _e1433 {
            let _e1435 = tint[3u];
            phi_2838_ = (_e1435 < 1f);
        }
        let _e1438 = phi_2838_;
        if _e1438 {
            let _e1439 = extra;
            let _e1442 = unnamed.params[_e1439];
            stroke = _e1442;
            let _e1443 = glass_1;
            let _e1444 = stroke;
            let _e1447 = stroke[3u];
            let _e1451 = unnamed.params[20i][3u];
            let _e1453 = aa;
            let _e1458 = unnamed.params[20i][3u];
            let _e1460 = aa;
            let _e1462 = d_4;
            glass_1 = mix(_e1443, _e1444.xyz, vec3((_e1447 * smoothstep((-(_e1451) - _e1453), (-(_e1458) + _e1460), _e1462))));
        }
        let _e1467 = bezel;
        phi_2871_ = _e1467;
        if _e1467 {
            let _e1471 = unnamed.params[20i][1u];
            phi_2871_ = (_e1471 > 0f);
        }
        let _e1474 = phi_2871_;
        if _e1474 {
            let _e1476 = dir_2[0u];
            let _e1478 = dir_2[1u];
            aim = abs((_e1476 + _e1478));
            let _e1481 = d_4;
            let _e1484 = aim;
            across_2 = (max(-(_e1481), 0f) / (1.22f * sqrt(max(1f, _e1484))));
            let _e1489 = across_2;
            if (_e1489 < 1f) {
                let _e1491 = glass_1;
                let _e1495 = unnamed.params[20i][1u];
                let _e1496 = aim;
                let _e1500 = across_2;
                glass_1 = mix(_e1491, vec3<f32>(1f, 1f, 1f), vec3(((_e1495 * pow(min(1f, _e1496), 1.5f)) * (1f - pow(_e1500, 1.5f)))));
            }
        }
    } else {
        let _e1509 = unnamed.params[23i][3u];
        let _e1510 = aa;
        let _e1512 = aa;
        let _e1514 = d_4;
        let _e1518 = glass_1;
        glass_1 = (_e1518 * (1f - (_e1509 * smoothstep((-0.1f - _e1510), (-0.1f + _e1512), _e1514))));
    }
    let _e1520 = outside_1;
    let _e1521 = glass_1;
    let _e1524 = clamp(_e1521, vec3(0f), vec3(1f));
    let _e1529 = mask_1;
    let _e1530 = cover;
    let _e1534 = opacity;
    outputColor = (mix(_e1520, vec4<f32>(_e1524.x, _e1524.y, _e1524.z, 1f), vec4((_e1529 * _e1530))) * _e1534);
    return;
}

@fragment
fn main(@builtin(position) gl_FragCoord: vec4<f32>) -> @location(0) vec4<f32> {
    gl_FragCoord_1 = gl_FragCoord;
    main_1();
    let _e3 = outputColor;
    return _e3;
}
