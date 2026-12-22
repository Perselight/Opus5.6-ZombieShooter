shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Painted / bare metal. COLOR.rgb = paint, COLOR.a = bare-metal amount.
// UV = position on the face in metres, UV2 = face size in metres (edge wear); large UV2 disables it.
uniform sampler2D noise_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D relief_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float stripes : hint_range(0.0, 1.0) = 0.0;
uniform float stripe_width = 0.16;
uniform vec3 stripe_dark : source_color = vec3(0.045, 0.05, 0.052);
uniform float edge_wear = 1.0;
uniform float dirt_amount : hint_range(0.0, 1.0) = 0.6;
uniform float gloss = 0.5;
uniform float slat_pitch = 0.0;
uniform float slat_origin = 0.0;
uniform vec3 under_color : source_color = vec3(0.2);
uniform float flake = 0.0;

varying vec3 wpos;
varying vec3 wnrm;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = mat3(MODEL_MATRIX) * NORMAL;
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
	float aw = max(max(abs(gx.x) + abs(gy.x), abs(gx.y) + abs(gy.y)), 1e-4);

	vec4 mid = textureGrad(noise_tex, uv * 0.41 + 0.3, gx * 0.41, gy * 0.41);
	vec4 fine = textureGrad(noise_tex, uv * 2.3, gx * 2.3, gy * 2.3);
	vec4 rel = textureGrad(relief_tex, uv * 1.6, gx * 1.6, gy * 1.6);
	vec2 bs = vec2(6.0, 0.25);
	float brushed = textureGrad(noise_tex, uv * bs, gx * bs, gy * bs).b;

	vec3 paint = COLOR.rgb;
	if (stripes > 0.5) {
		float ph = (uv.x + uv.y) / stripe_width;
		float w = max(fwidth(ph), 1e-4);
		float s = abs(fract(ph * 0.5) * 2.0 - 1.0);
		float k = smoothstep(0.5 - w, 0.5 + w, s);
		paint = mix(stripe_dark, COLOR.rgb, mix(k, 0.5, clamp(w - 0.5, 0.0, 1.0)));
	}
	paint *= 0.84 + 0.26 * mid.r;
	float dirt = dirt_amount * wall * smoothstep(0.42, 0.95, mid.g * 0.55 + mid.b * 0.2 + exp(-max(wpos.y, 0.0) * 3.0) * 0.6);
	paint = mix(paint, paint * vec3(0.42, 0.40, 0.36), dirt);
	paint = mix(paint, under_color, flake * (1.0 - smoothstep(0.30, 0.44, fine.g * 0.45 + mid.b * 0.55)));

	vec2 e2 = min(UV, UV2 - UV);
	float e = min(e2.x, e2.y);
	float rim = (1.0 - smoothstep(0.0, 0.010, e)) * clamp(0.012 / aw, 0.0, 1.0);
	paint *= 1.0 + 0.35 * edge_wear * rim;
	float chip = edge_wear * rim * smoothstep(0.52, 0.66, fine.g * 0.55 + mid.b * 0.45);
	float scratches = edge_wear * smoothstep(0.93, 1.0, fine.g) * 0.35 * step(UV2.x, 50.0);
	float bare = clamp(max(COLOR.a, max(chip * 0.6, scratches) * step(COLOR.a, 0.5)), 0.0, 1.0);

	vec3 steel = mix(vec3(0.42, 0.44, 0.45), COLOR.rgb, step(0.5, COLOR.a)) * (0.78 + 0.35 * brushed);
	vec3 col = mix(paint, steel, bare);
	float rough = mix(mix(0.62, 0.26, gloss) + 0.22 * (fine.b - 0.5) + 0.22 * dirt, 0.34 + 0.25 * (brushed - 0.3), bare);

	vec2 slope = (rel.rg * 2.0 - 1.0) * 0.10;
	if (slat_pitch > 0.0) {
		float ph = (wpos.y - slat_origin) / slat_pitch;
		float fade = clamp(slat_pitch / (aw * 3.0), 0.0, 1.0);
		slope.y -= sin(ph * TAU) * 0.55 * fade;
		col *= mix(1.0, 0.62 + 0.38 * smoothstep(-0.9, 0.2, cos(ph * TAU)), fade);
	}
	vec3 wn = normalize(n - T * slope.x - B * slope.y);

	ALBEDO = col;
	METALLIC = bare;
	ROUGHNESS = clamp(rough, 0.10, 1.0);
	SPECULAR = 0.5;
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
}
