shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Laboratory wall: glazed tiles up to tile_height, satin panels above.
// COLOR.a > 0.5: COLOR.rgb is paint / lettering, UV2.x = emission.
uniform sampler2D noise_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 tile_color : source_color = vec3(0.56, 0.64, 0.65);
uniform vec3 panel_color : source_color = vec3(0.44, 0.50, 0.52);
uniform vec3 grout_color : source_color = vec3(0.16, 0.19, 0.20);
uniform float tile_height = 2.4;
uniform vec2 tile = vec2(0.40, 0.20);
uniform vec2 panel = vec2(1.5, 1.1);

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
	vec2 uv = an.x > an.z ? wpos.zy : wpos.xy;
	vec3 T = an.x > an.z ? vec3(0.0, 0.0, 1.0) : vec3(1.0, 0.0, 0.0);
	vec3 B = vec3(0.0, 1.0, 0.0);
	vec2 fw = fwidth(uv);
	float aw = max(max(fw.x, fw.y), 1e-4);
	vec4 mid = texture(noise_tex, uv * 0.27);
	vec4 fine = texture(noise_tex, uv * 1.9);

	float lower = step(uv.y, tile_height);
	vec2 cell = mix(panel, tile, lower);
	vec2 q = uv;
	q.y = mix(uv.y - tile_height, uv.y, lower);
	float row = floor(q.y / cell.y);
	q.x += lower * 0.5 * cell.x * mod(row, 2.0);
	vec2 id = floor(q / cell);
	vec2 f = fract(q / cell) * cell;
	vec2 d = min(f, cell - f);
	float gd = min(d.x, d.y);
	float gw = mix(0.004, 0.0028, lower);
	float seam = (1.0 - smoothstep(gw, gw + max(aw, 0.0015), gd)) * clamp(gw * 2.5 / aw, 0.0, 1.0);
	float h = hash21(id + an.xz * 31.0);
	float h2 = hash21(id * 1.7 + 3.1);

	vec3 col = mix(panel_color * (0.92 + 0.12 * h), tile_color * (0.86 + 0.20 * h), lower);
	col *= 0.86 + 0.24 * mid.r;
	float low = exp(-max(wpos.y, 0.0) * 3.0) * (0.3 + 0.7 * mid.g);
	col *= 1.0 - 0.45 * low;
	float rough = mix(0.50 + 0.12 * fine.r, 0.12 + 0.12 * h2 + 0.10 * mid.g, lower);

	float paint = step(0.5, COLOR.a);
	col = mix(col, COLOR.rgb * (0.88 + 0.14 * mid.r), paint);
	rough = mix(rough, 0.34, paint);

	col = mix(col, grout_color, seam * mix(0.85, 0.6, paint));
	rough = mix(rough, 0.8, seam);

	float fade = clamp(0.02 / aw, 0.0, 1.0);
	vec2 slope = (vec2(h, h2) - 0.5) * 0.030 * lower * fade;
	float bw = mix(0.010, 0.007, lower);
	slope.x += ((1.0 - smoothstep(0.0, bw, f.x)) - (1.0 - smoothstep(0.0, bw, cell.x - f.x))) * 0.5 * fade;
	slope.y += ((1.0 - smoothstep(0.0, bw, f.y)) - (1.0 - smoothstep(0.0, bw, cell.y - f.y))) * 0.5 * fade;
	vec3 wn = normalize(n - T * slope.x - B * slope.y);

	ALBEDO = col;
	ROUGHNESS = clamp(rough, 0.07, 1.0);
	SPECULAR = 0.5;
	EMISSION = COLOR.rgb * UV2.x * paint;
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
}
