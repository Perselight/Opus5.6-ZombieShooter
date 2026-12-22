shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// World-space cast concrete: formwork panels, seams, tie holes, streaks, grime.
// COLOR.a < 0.5: COLOR.rgb tints the concrete. COLOR.a > 0.5: COLOR.rgb is paint, UV2.x = its emission, UV2.y = its wear.
uniform sampler2D noise_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D relief_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 base_color : source_color = vec3(0.38, 0.43, 0.44);
uniform vec2 panel = vec2(2.4, 1.3);
uniform vec2 panel_offset = vec2(0.0);
uniform float seam_width = 0.007;
uniform float holes = 1.0;
uniform float streaks = 1.0;
uniform float ground_grime = 1.0;
uniform float rough_base = 0.72;
uniform float relief_strength = 0.55;
uniform float paint_wear = 1.0;
uniform float blotch : hint_range(0.0, 1.0) = 1.0;

varying vec3 wpos;
varying vec3 wnrm;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = mat3(MODEL_MATRIX) * NORMAL;
}

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

void fragment() {
	vec3 n = normalize(wnrm);
	vec3 an = abs(n);
	vec3 px = dFdx(wpos);
	vec3 py = dFdy(wpos);
	vec2 uv;
	vec2 gx;
	vec2 gy;
	vec3 T;
	vec3 B;
	float wall = 1.0;
	if (an.y > 0.7) {
		uv = wpos.xz; gx = px.xz; gy = py.xz;
		T = vec3(1.0, 0.0, 0.0); B = vec3(0.0, 0.0, 1.0);
		wall = 0.0;
	} else if (an.x > an.z) {
		uv = wpos.zy; gx = px.zy; gy = py.zy;
		T = vec3(0.0, 0.0, 1.0); B = vec3(0.0, 1.0, 0.0);
	} else {
		uv = wpos.xy; gx = px.xy; gy = py.xy;
		T = vec3(1.0, 0.0, 0.0); B = vec3(0.0, 1.0, 0.0);
	}
	vec2 fw = abs(gx) + abs(gy);
	float aw = max(max(fw.x, fw.y), 1e-4);

	vec4 big = textureGrad(noise_tex, uv * 0.071 + 0.19, gx * 0.071, gy * 0.071);
	vec4 mid = textureGrad(noise_tex, uv * 0.31, gx * 0.31, gy * 0.31);
	vec4 fine = textureGrad(noise_tex, uv * 1.7, gx * 1.7, gy * 1.7);
	vec4 rel = textureGrad(relief_tex, uv * 0.8, gx * 0.8, gy * 0.8);
	vec2 ss = vec2(0.55, 0.035);
	float streak = textureGrad(noise_tex, uv * ss + 0.6, gx * ss, gy * ss).g;

	vec2 pc = (uv + panel_offset) / panel;
	vec2 id = floor(pc);
	vec2 f = fract(pc) * panel;
	vec2 d = min(f, panel - f);
	float seam_d = min(d.x, d.y);
	float seam = (1.0 - smoothstep(seam_width, seam_width + max(aw, 0.004), seam_d)) * clamp(seam_width * 3.0 / aw, 0.0, 1.0);
	float tone = hash21(id + an.xz * 17.0);
	float hole_d = length(d - vec2(0.36, 0.30));
	float hole = holes * wall * (1.0 - smoothstep(0.018, 0.022 + aw, hole_d)) * clamp(0.03 / aw, 0.0, 1.0);

	vec3 tint = mix(COLOR.rgb, vec3(1.0), step(0.5, COLOR.a));
	vec3 col = base_color * tint * (0.86 + 0.24 * tone) * mix(1.0, 0.70 + 0.55 * mid.r, blotch);
	col *= 0.90 + 0.2 * fine.b;
	float run = streaks * wall * smoothstep(0.50, 0.78, streak * 0.8 + big.r * 0.25);
	col *= mix(vec3(1.0), vec3(0.50, 0.53, 0.52), run);
	float low = ground_grime * wall * exp(-max(wpos.y, 0.0) * 2.4) * (0.45 + 0.9 * mid.g);
	col *= mix(vec3(1.0), vec3(0.40, 0.41, 0.38), clamp(low, 0.0, 1.0));
	float bloom_salt = smoothstep(0.66, 0.86, big.g) * 0.16 * blotch;
	col += bloom_salt * base_color;

	float rough = rough_base + 0.25 * (fine.r - 0.5) - 0.28 * run - 0.2 * clamp(low, 0.0, 1.0);

	float wear = smoothstep(0.27, 0.42, fine.g * 0.42 + mid.b * 0.33 + mid.g * 0.30);
	float paint = step(0.5, COLOR.a) * mix(1.0, wear, paint_wear * clamp(UV2.y, 0.0, 1.0));
	vec3 pcol = COLOR.rgb * (0.80 + 0.28 * mid.r) * mix(1.0, 0.62, clamp(run * 0.7 + low * 0.7, 0.0, 1.0));
	col = mix(col, pcol, paint);
	rough = mix(rough, 0.42, paint * 0.8);

	col *= 1.0 - 0.72 * seam;
	col *= 1.0 - 0.8 * hole;

	vec2 slope = (rel.rg * 2.0 - 1.0) * relief_strength * mix(1.0, 0.45, paint);
	float bw = 0.022;
	float bev = clamp(bw * 1.5 / aw, 0.0, 1.0);
	slope.x += ((1.0 - smoothstep(0.0, bw, f.x)) - (1.0 - smoothstep(0.0, bw, panel.x - f.x))) * 0.6 * bev;
	slope.y += ((1.0 - smoothstep(0.0, bw, f.y)) - (1.0 - smoothstep(0.0, bw, panel.y - f.y))) * 0.6 * bev;
	vec3 wn = normalize(n - T * slope.x - B * slope.y);

	ALBEDO = col;
	ROUGHNESS = clamp(rough, 0.12, 1.0);
	SPECULAR = 0.42;
	METALLIC = 0.0;
	EMISSION = COLOR.rgb * UV2.x * paint;
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
}
