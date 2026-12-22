shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Sealed wet concrete floor. Markings are extra quads in the same mesh:
// COLOR.rgb = paint, COLOR.a = coverage, UV2.x = emission, UV2.y = wear amount.
uniform sampler2D noise_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D relief_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 base_color : source_color = vec3(0.30, 0.345, 0.355);
uniform vec2 slab = vec2(4.0, 4.0);
uniform vec2 slab_offset = vec2(0.0);
uniform float wetness : hint_range(0.0, 1.0) = 0.6;
uniform float rough_dry : hint_range(0.0, 1.0) = 0.42;
uniform float grime : hint_range(0.0, 1.0) = 1.0;
uniform float relief_strength = 0.35;

varying vec3 wpos;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

void fragment() {
	vec2 uv = wpos.xz;
	vec2 fw = fwidth(uv);
	float aw = max(max(fw.x, fw.y), 1e-4);

	vec4 big = texture(noise_tex, uv * 0.047 + vec2(0.37, 0.11));
	vec4 mid = texture(noise_tex, uv * 0.23);
	vec4 fine = texture(noise_tex, uv * 1.37);
	vec4 rel = texture(relief_tex, uv * 0.62);

	vec2 sc = (uv + slab_offset) / slab;
	vec2 sid = floor(sc);
	vec2 sf = fract(sc) * slab;
	vec2 sd = min(sf, slab - sf);
	float seam_d = min(sd.x, sd.y);
	float seam = (1.0 - smoothstep(0.005, 0.007 + aw, seam_d)) * clamp(0.022 / aw, 0.0, 1.0);
	float tone = hash21(sid + 7.0);

	float film = big.r * 0.52 + mid.r * 0.28 + mid.g * 0.14 + fine.g * 0.06 + (wetness - 0.5) * 0.45;
	float wet = smoothstep(0.51, 0.55, film);
	float damp = smoothstep(0.34, 0.52, film);

	vec3 col = base_color * (0.86 + 0.20 * tone) * (0.80 + 0.36 * mid.g);
	col *= 1.0 - 0.30 * grime * smoothstep(0.45, 0.8, big.g);
	col *= 0.93 + 0.14 * fine.b;
	col *= mix(1.0, 0.74, damp) * mix(1.0, 0.86, wet);

	float rough = rough_dry + 0.16 * (fine.b - 0.5) + 0.12 * (mid.b - 0.5);
	rough = mix(rough, 0.15, damp * 0.75);
	rough = mix(rough, 0.10, wet);

	float wear = smoothstep(0.30, 0.46, fine.g * 0.45 + mid.b * 0.30 + mid.g * 0.30);
	float paint = COLOR.a * mix(1.0, wear, UV2.y);
	col = mix(col, COLOR.rgb * (0.78 + 0.3 * fine.r) * mix(1.0, 0.8, damp), paint);
	rough = mix(rough, max(0.10, rough * 0.8), paint);

	col *= 1.0 - 0.8 * seam;
	rough = mix(rough, 0.75, seam);

	vec2 slope = (rel.rg * 2.0 - 1.0) * relief_strength * mix(1.0, 0.08, wet) * mix(1.0, 0.4, damp);
	vec3 n = normalize(vec3(-slope.x, 1.0, -slope.y));

	ALBEDO = col;
	ROUGHNESS = clamp(rough, 0.04, 1.0);
	SPECULAR = mix(0.55, 0.80, damp);
	METALLIC = 0.0;
	EMISSION = COLOR.rgb * UV2.x * paint;
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
}
