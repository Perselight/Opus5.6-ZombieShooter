shader_type spatial;
render_mode unshaded, shadows_disabled;

// Emissive strips, tubes, illuminated lettering. COLOR.rgb = colour, COLOR.a * 16 = energy.
instance uniform float power = 1.0;
instance uniform vec3 tint = vec3(1.0);

void fragment() {
	ALBEDO = COLOR.rgb * tint * (COLOR.a * 16.0 * power);
}
