shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, specular_schlick_ggx;

// Dark glass with smudges. COLOR.rgb = tint, COLOR.a = base opacity.
uniform sampler2D noise_tex : filter_linear_mipmap_anisotropic, repeat_enable;

varying vec3 wpos;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 uv = vec2(wpos.x + wpos.z, wpos.y);
	float smudge = texture(noise_tex, uv * vec2(0.5, 0.35)).g;
	float fres = pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 4.0);
	ALBEDO = COLOR.rgb;
	ALPHA = clamp(mix(COLOR.a, 0.9, fres * 0.8), 0.0, 1.0);
	ROUGHNESS = 0.05 + 0.16 * smoothstep(0.45, 0.8, smudge);
	SPECULAR = 0.65;
	METALLIC = 0.0;
}
