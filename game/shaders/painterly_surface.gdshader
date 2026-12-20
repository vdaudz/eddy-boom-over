shader_type canvas_item;

uniform float grain_strength : hint_range(0.0, 0.35) = 0.13;
uniform float wash_scale : hint_range(0.002, 0.08) = 0.014;
uniform float warm_shift : hint_range(0.0, 0.2) = 0.06;

varying vec2 world_pos;

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float vnoise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float fbm3(vec2 p) {
    float v = 0.64 * vnoise(p);
    v += 0.36 * vnoise(p * 2.13 + vec2(17.1, 31.7));
    return v;
}

void vertex() {
    world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
    vec4 col = COLOR * texture(TEXTURE, UV);
    float luma = dot(col.rgb, vec3(0.299, 0.587, 0.114));
    // Preserve crisp dark ink outlines while texturing midtones and light washes.
    float ink_mask = smoothstep(0.14, 0.30, luma);

    float wash = fbm3(world_pos * wash_scale);
    float speck = vnoise(world_pos * (wash_scale * 7.5)) - 0.5;
    float paper = hash21(floor(world_pos * 0.5)) - 0.5;

    float delta = ((wash - 0.5) * 1.35 + speck * 0.55 + paper * 0.25) * grain_strength * ink_mask;
    col.rgb += vec3(delta);

    // Subtle watercolor warm-ochre vs cool-moss split.
    float tint = (wash - 0.5) * warm_shift * ink_mask;
    col.rgb += vec3(tint * 0.9, tint * 0.25, -tint * 0.65);

    COLOR = vec4(clamp(col.rgb, 0.0, 1.0), col.a);
}
