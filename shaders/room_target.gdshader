shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Ballistic backstop: rubber wall with measuring grid and rings.
// UV in metres, origin on the floor at the centre of the wall.
uniform sampler2D noise_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D relief_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 base_color : source_color = vec3(0.115, 0.145, 0.155);
uniform vec3 line_color : source_color = vec3(0.35, 0.92, 1.0);
uniform vec2 ring_center = vec2(0.0, 1.35);

float stroke(float d, float half_w, float aw) {
	return (1.0 - smoothstep(half_w, half_w + aw, abs(d))) * clamp(half_w * 2.0 / aw, 0.0, 1.0);
}

void fragment() {
	vec2 uv = UV;
	vec2 fw = fwidth(uv);
	float aw = max(max(fw.x, fw.y), 1e-4);
	vec4 mid = texture(noise_tex, uv * 0.37);
	vec4 fine = texture(noise_tex, uv * 2.1);
	vec4 rel = texture(relief_tex, uv * 1.5);

	vec3 col = base_color * (0.75 + 0.5 * mid.r);

	vec2 q = uv / 0.25;
	vec2 gd = abs(fract(q + 0.5) - 0.5) * 0.25;
	vec2 g1 = abs(fract(uv + 0.5) - 0.5);
	float minor = max(stroke(gd.x, 0.0016, aw), stroke(gd.y, 0.0016, aw)) * 0.22;
	float major = max(stroke(g1.x, 0.0045, aw), stroke(g1.y, 0.0045, aw)) * 0.55;

	vec2 rc = uv - ring_center;
	float r = length(rc);
	float rings = 0.0;
	rings = max(rings, stroke(r - 0.10, 0.012, aw));
	rings = max(rings, stroke(r - 0.35, 0.010, aw));
	rings = max(rings, stroke(r - 0.65, 0.010, aw));
	rings = max(rings, stroke(r - 1.00, 0.014, aw));
	float cross_mask = step(0.16, r) * step(r, 1.18);
	float cross_line = max(stroke(rc.x, 0.005, aw), stroke(rc.y, 0.005, aw)) * cross_mask;
	float disc = (1.0 - smoothstep(0.045, 0.045 + aw, r));
	float fill = (1.0 - smoothstep(1.0, 1.0 + aw, r)) * 0.10 + (1.0 - smoothstep(0.35, 0.35 + aw, r)) * 0.10;

	float scuff = smoothstep(0.24, 0.40, fine.g * 0.4 + mid.b * 0.6);
	float ink = clamp(max(max(minor, major), max(rings, cross_line)) * mix(0.55, 1.0, scuff), 0.0, 1.0);
	col = mix(col, line_color * 0.5, fill);
	col = mix(col, line_color * 0.8, ink);
	col = mix(col, vec3(0.95, 0.25, 0.12), disc);

	vec2 slope = (rel.rg * 2.0 - 1.0) * 0.35;
	ALBEDO = col;
	ROUGHNESS = 0.78 - 0.3 * ink;
	SPECULAR = 0.4;
	EMISSION = line_color * ink * 0.55 + vec3(1.0, 0.22, 0.1) * disc * 0.7;
	NORMAL = normalize(NORMAL + (VIEW_MATRIX * MODEL_MATRIX * vec4(-slope.x, -slope.y, 0.0, 0.0)).xyz);
}
