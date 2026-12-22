shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled;

// Diamond wire mesh; fades to its mean coverage before it can alias. UV in metres.
uniform float pitch = 0.055;
uniform float wire = 0.0026;

void fragment() {
	vec2 p = vec2(UV.x + UV.y, UV.x - UV.y) / (pitch * 1.41421);
	vec2 w = max(fwidth(p), vec2(1e-4));
	vec2 d = abs(fract(p) - 0.5);
	float half_w = wire / pitch;
	vec2 cov = 1.0 - smoothstep(vec2(half_w), vec2(half_w) + w, d);
	float line = max(cov.x, cov.y);
	float mean = 4.0 * half_w;
	float far = smoothstep(0.25, 0.7, max(w.x, w.y));
	ALBEDO = COLOR.rgb;
	METALLIC = 0.7;
	ROUGHNESS = 0.42;
	ALPHA = mix(line, mean, far) * COLOR.a;
}
