shader_type canvas_item;
render_mode unshaded;

// Final grade: light sharpening, split toning, edge fringing, vignette and film grain.
uniform sampler2D screen : hint_screen_texture, filter_linear, repeat_disable;

float hash(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

void fragment() {
	vec2 uv = SCREEN_UV, px = SCREEN_PIXEL_SIZE, d = uv - 0.5;
	float r2 = dot(d, d);
	vec2 ca = d * r2 * 0.0060;
	vec3 mid = texture(screen, uv).rgb;
	vec3 c = vec3(texture(screen, uv + ca).r, mid.g, texture(screen, uv - ca).b);
	vec3 near = (texture(screen, uv + vec2(px.x, 0.0)).rgb + texture(screen, uv - vec2(px.x, 0.0)).rgb + texture(screen, uv + vec2(0.0, px.y)).rgb + texture(screen, uv - vec2(0.0, px.y)).rgb) * 0.25;
	c += clamp((mid - near) * 0.55, vec3(-0.06), vec3(0.06));
	c = clamp(c, 0.0, 1.0);
	float l = dot(c, vec3(0.2126, 0.7152, 0.0722));
	c *= mix(vec3(0.90, 1.00, 1.06), vec3(1.0), smoothstep(0.0, 0.42, l));
	c *= mix(vec3(1.0), vec3(1.045, 1.0, 0.945), smoothstep(0.42, 0.95, l));
	c = mix(c, c * c * (3.0 - 2.0 * c), 0.22);
	c *= 1.0 - 0.36 * smoothstep(0.12, 0.54, r2);
	float g = hash(floor(uv / px) + fract(TIME * 7.13) * 911.0) - 0.5;
	c += g * 0.026 * (1.0 - 0.7 * l);
	COLOR = vec4(c, 1.0);
}
