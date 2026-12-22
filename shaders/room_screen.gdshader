shader_type spatial;
render_mode unshaded, shadows_disabled;

// Terminal screen: scrolling pseudo text, bar graph, scanlines. UV 0..1.
uniform vec3 ink : source_color = vec3(0.30, 0.95, 1.0);
uniform float energy = 1.6;
uniform float room_time = 0.0;
uniform float seed = 0.0;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

void fragment() {
	vec2 uv = UV;
	vec2 border = smoothstep(vec2(0.0), vec2(0.03), uv) * smoothstep(vec2(0.0), vec2(0.03), 1.0 - uv);
	float mask = border.x * border.y;
	float v = 0.05;

	vec2 g = vec2(uv.x * 34.0, uv.y * 15.0 + floor(room_time * 1.5));
	vec2 id = floor(g);
	vec2 f = fract(g);
	float len = 6.0 + 15.0 * hash21(vec2(id.y, 3.0 + seed));
	float glyph = step(0.35, hash21(id + seed)) * step(id.x, len) * step(2.0, id.x);
	glyph *= step(0.12, f.x) * step(f.x, 0.86) * step(0.25, f.y) * step(f.y, 0.75);
	v += glyph * 0.75 * step(uv.x, 0.62);

	float bx = floor((uv.x - 0.66) * 26.0);
	float bh = 0.15 + 0.6 * hash21(vec2(bx, floor(room_time * 2.0) + seed)) * hash21(vec2(bx + 9.0, seed));
	float bar = step(0.67, uv.x) * step(uv.x, 0.95) * step(1.0 - uv.y, bh) * step(0.15, fract((uv.x - 0.66) * 26.0));
	v += bar * 0.7;
	v += 0.9 * step(uv.y, 0.09) * step(0.03, uv.y) * step(uv.x, 0.5) * step(0.03, uv.x);

	float scan = 0.86 + 0.14 * sin(uv.y * 420.0);
	ALBEDO = ink * v * mask * scan * energy;
}
