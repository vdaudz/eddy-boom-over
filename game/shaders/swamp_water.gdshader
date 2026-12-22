shader_type canvas_item;

uniform float caustic_strength : hint_range(0.0, 0.4) = 0.16;
uniform float flow_speed : hint_range(0.0, 2.0) = 0.45;
uniform vec3 glow_color = vec3(0.82, 0.98, 0.52);

varying vec2 world_pos;

float hash21(vec2 p) {
    p = fract(p * vec2(127.1, 311.7));
    p += dot(p, p + 34.2);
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

void vertex() {
    world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
    vec4 col = COLOR * texture(TEXTURE, UV);
    float luma = dot(col.rgb, vec3(0.299, 0.587, 0.114));
    float ink_mask = smoothstep(0.14, 0.28, luma);

    float t = TIME * flow_speed;
    vec2 p1 = world_pos * vec2(0.012, 0.032) + vec2(t * 0.65, sin(t * 0.7) * 0.15);
    vec2 p2 = world_pos * vec2(0.020, 0.048) - vec2(t * 0.42, -cos(t * 0.5) * 0.12);

    float n1 = vnoise(p1);
    float n2 = vnoise(p2);
    float caustics = smoothstep(0.56, 0.86, (n1 + n2) * 0.5);
    float fine = (vnoise(world_pos * 0.08 + vec2(t * 0.2, 0.0)) - 0.5) * 0.07;

    // Soft caustic glow (chartreuse for swamp, amber for lava) + gentle watercolor grain.
    vec3 glow = glow_color * (caustics * caustic_strength * ink_mask);
    col.rgb += glow + vec3(fine * ink_mask);

    COLOR = vec4(clamp(col.rgb, 0.0, 1.0), col.a);
}
