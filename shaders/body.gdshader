shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform sampler3D noise3 : repeat_enable, filter_linear_mipmap;
uniform int style = 0;                       // 0 standard, 1 armored, 2 giant, 3 runner, 4 player
uniform vec3 jacket : source_color = vec3(0.27, 0.32, 0.27);
uniform vec3 trouser : source_color = vec3(0.17, 0.20, 0.18);
uniform vec3 boot : source_color = vec3(0.035, 0.035, 0.04);
uniform vec3 skin : source_color = vec3(0.70, 0.68, 0.62);
uniform float sleeve_end = 0.205;
uniform float hem = 0.885;
uniform float gore = 1.0;
uniform vec3 rim = vec3(0.050, 0.085, 0.100);

instance uniform vec4 look = vec4(0.5, 0.4, 0.5, 0.0);   // tone, grime, skin tone, seed

varying vec3 rp;
varying vec4 vc;
varying vec3 tcol;
varying float twet;

const vec3 SH = vec3(0.178, 1.425, 0.01);
const vec3 AD = vec3(0.669, -0.743, 0.0);
const vec3 AB = vec3(0.743, 0.669, 0.0);

vec3 tissue_color(float t) {
	if (t < 1.5) return vec3(0.33, 0.036, 0.026);
	if (t < 2.5) return vec3(0.66, 0.56, 0.42);
	if (t < 4.5) return vec3(0.29, 0.016, 0.016);
	if (t < 5.5) return vec3(0.24, 0.006, 0.014);
	if (t < 7.5) return vec3(0.40, 0.10, 0.10);
	if (t < 8.5) return vec3(0.20, 0.028, 0.020);
	return vec3(0.66, 0.40, 0.37);
}

void vertex() {
	rp = CUSTOM0.xyz;
	vc = COLOR;
	tcol = tissue_color(CUSTOM0.w);
	twet = CUSTOM0.w > 1.5 && CUSTOM0.w < 2.5 ? 0.0 : 1.0;
}

vec3 bump(vec3 n, vec3 vpos, float h) {
	vec3 dpx = dFdx(vpos), dpy = dFdy(vpos);
	float hx = dFdx(h), hy = dFdy(h);
	vec3 r1 = cross(dpy, n), r2 = cross(n, dpx);
	float det = dot(dpx, r1);
	vec3 g = sign(det) * (hx * r1 + hy * r2);
	float gl = length(g), lim = abs(det) * 0.9;
	g *= gl > lim ? lim / gl : 1.0;
	return normalize(abs(det) * n - g);
}

float line(float d, float w) { return 1.0 - smoothstep(w * 0.7, w * 1.3, abs(d)); }

void fragment() {
	vec3 q = vec3(abs(rp.x), rp.y, rp.z);
	float seed = look.w;
	vec3 np = rp + vec3(seed * 1.7, seed * 0.9, seed * 2.3);
	vec4 n1 = texture(noise3, np * 1.1);
	vec4 n2 = texture(noise3, np * 4.3);
	vec4 n3 = texture(noise3, np * 13.0);

	bool arm = q.x > 0.275 || (q.x > 0.235 && q.y < 1.16);
	float ta = dot(q - SH, AD);
	float front = step(rp.z, 0.0);

	vec3 col; float rough; float metal = 0.0; float h = 0.0; float spec = 0.4; vec3 emi = vec3(0.0);
	float sss = 0.0;
	int m;                                      // 0 skin 1 jacket 2 trousers 3 boots 4 vest 5 glove
	if (arm) m = ta < 0.285 + sleeve_end ? 1 : (style == 4 ? 5 : 0);
	else if (q.y < 0.150) m = 3;
	else if (q.y < hem + 0.006 * sin(rp.x * 34.0 + rp.z * 21.0)) m = 2;
	else if (q.y > 1.507 - 0.09 * (rp.z + 0.02)) m = 0;
	else m = 1;
	if (style == 1 && !arm && m <= 2 && q.y > 0.945 && q.y < 1.482 && q.x < (q.y > 1.40 ? 0.123 : 0.1615) && (q.y < 1.40 || q.x > 0.055 || q.y < 1.42)) m = 4;

	if (m == 0) {
		float mott = n2.r * 0.6 + n1.g * 0.4;
		col = skin * mix(0.80, 1.06, look.z);
		col = mix(col, col * vec3(0.68, 0.75, 0.76), smoothstep(0.40, 0.72, mott));             // cold blotches
		col = mix(col, col * vec3(0.66, 0.46, 0.50), smoothstep(0.52, 0.80, n1.r) * 0.80);       // lividity
		float vein = (1.0 - smoothstep(0.0, 0.030, abs(n2.b - 0.5))) * smoothstep(0.32, 0.62, n1.g);
		col = mix(col, vec3(0.115, 0.135, 0.175), vein * 0.42);
		col *= 0.86 + 0.28 * n3.r;
		float hollow = 1.0 - smoothstep(0.004, 0.040, length((vec3(q.x, rp.y, rp.z) - vec3(0.051, 1.622, -0.066)) * vec3(1.0, 0.75, 0.8)));
		col *= 1.0 - 0.42 * hollow * front;
		// blank sockets sit in shadow
		float eye = 1.0 - smoothstep(0.010, 0.030, length((vec3(q.x, rp.y, rp.z) - vec3(0.0325, 1.6695, -0.100)) * vec3(0.8, 1.0, 0.7)));
		col = mix(col, col * vec3(0.20, 0.12, 0.14), eye * front * 0.92);
		rough = 0.40 + n3.r * 0.22; spec = 0.5; sss = 0.30;
		h = (n3.r * 0.55 + n2.r * 0.9) * 0.0026;
	} else if (m == 5) {
		// tactical glove: knit shell, leather palm, moulded knuckle and finger guards, wrist strap
		float u = ta - 0.535, v = dot(q - SH, AB), w = 0.01 - rp.z;
		float grain = texture(noise3, rp * 60.0).r;
		float knit = (0.5 + 0.5 * sin(rp.z * 2400.0) * sin(ta * 2400.0)) * clamp(1.3 - fwidth(ta) * 1500.0, 0.0, 1.0);
		float back = smoothstep(0.0035, 0.0055, v);
		col = mix(vec3(0.027, 0.024, 0.021), vec3(0.013, 0.014, 0.016), back) * (0.80 + 0.40 * grain) * (0.88 + 0.24 * knit);
		rough = mix(0.58, 0.84, back); spec = 0.35; h = knit * 0.00012 + grain * 0.00025 + n2.b * 0.0008;
		float guard_ = back * (1.0 - smoothstep(0.0115, 0.0130, abs(u - 0.079)));
		float pads = back * step(0.099, u) * (1.0 - smoothstep(0.30, 0.37, abs(fract((u - 0.099) * 37.0) - 0.5)));
		float shellp = back * (1.0 - smoothstep(0.0150, 0.0168, abs(u - 0.043))) * (1.0 - smoothstep(0.020, 0.0218, abs(w)));
		float hard = max(guard_, max(pads, shellp));
		col = mix(col, vec3(0.030, 0.032, 0.035) * (0.85 + 0.3 * grain), hard); rough = mix(rough, 0.36, hard); spec = mix(spec, 0.55, hard); h += hard * 0.0017;
		float strap_ = 1.0 - smoothstep(0.0170, 0.0182, u);
		col = mix(col, vec3(0.020, 0.021, 0.023), strap_); h += strap_ * 0.0012;
		col = mix(col, vec3(0.62, 0.28, 0.03), strap_ * back * step(abs(u - 0.009), 0.0036) * step(abs(w), 0.011));
	} else if (m == 3) {
		col = boot * (0.8 + 0.6 * n2.r);
		rough = 0.42 + 0.25 * n3.r; h = n2.r * 0.002 + n3.r * 0.0008;
		if (q.y < 0.024) { col *= 0.45; rough = 0.9; }
		h += 0.0012 * line(fract(q.y * 46.0) - 0.5, 0.12) * step(rp.z, -0.012) * step(0.05, q.y);
	} else {
		// woven cloth with folds that gather at the joints
		vec3 fp = arm ? vec3(ta * 3.4, dot(q - SH, AB) * 1.5, rp.z * 1.5 + sign(rp.x) * 0.37)
			: (m == 2 ? vec3(rp.x * 1.7, rp.y * 2.6, rp.z * 1.7) : vec3(rp.x * 1.5 + rp.y * 1.1, rp.y * 2.0 - q.x * 1.4, rp.z * 1.6));
		fp += seed * vec3(0.7, 1.3, 0.4);
		float fold = texture(noise3, fp).b * 0.60 + texture(noise3, fp * 2.3 + 0.31).b * 0.40;
		vec3 w = rp * 640.0;
		float weave = (sin(w.x + w.z) * sin(w.y)) * 0.5 + 0.5;
		float jg = max(1.0 - abs(ta - 0.285) * 9.0, 0.0) * float(arm) + max(1.0 - abs(q.y - 0.495) * 7.0, 0.0) * float(m == 2) + max(1.0 - abs(q.y - 1.03) * 8.0, 0.0) * 0.6;
		h = fold * 0.0125 * (0.75 + 0.8 * jg) + n2.r * 0.0018 + weave * 0.00012;
		rough = 0.86; spec = 0.25;
		if (m == 1) {
			col = jacket * mix(0.80, 1.12, look.x);
			// seams, placket, pockets
			float seam = line(rp.x - 0.004, 0.0022) * front * step(0.9, q.y);
			seam = max(seam, line(q.y - 1.225, 0.0018) * step(0.035, q.x) * step(q.x, 0.115) * front * float(!arm));
			seam = max(seam, line(ta - 0.020, 0.002) * step(0.17, q.x) * step(1.3, q.y));
			seam = max(seam, line(dot(q - SH, AB) , 0.0015) * float(arm) * step(0.0, rp.z));
			if (arm && ta > 0.285 + sleeve_end - 0.026) { col *= 0.78; h += 0.0008 * sin(rp.z * 900.0); }
			if (style == 0) {
				float patch_ = step(abs(rp.x + 0.072), 0.026) * step(abs(rp.y - 1.352), 0.014) * front;
				col = mix(col, vec3(0.56, 0.57, 0.50) * (0.6 + 0.5 * n3.r), patch_ * 0.85);
				col = mix(col, col * 0.7, line(q.y - 1.175, 0.010) * float(!arm) * 0.6);
			} else if (style == 3) {
				float sx = arm || q.x > 0.18 ? dot(q - SH, AB) - 0.030 : 1.0;
				float st = 0.0;
				if (arm || q.x > 0.205) st = max(line(rp.z - 0.024, 0.0075), line(rp.z + 0.004, 0.0075)) * step(0.01, dot(q - SH, AB));
				else st = max(line(q.x - 0.104, 0.0075), line(q.x - 0.128, 0.0075)) * step(q.y, 1.44);
				st *= step(ta, 0.285 + sleeve_end - 0.026);
				col = mix(col, vec3(0.86, 0.85, 0.82), st);
				rough = 0.58; spec = 0.45;
				if (q.y < hem + 0.040 && !arm) { col = vec3(0.80, 0.79, 0.76) * 0.75; h += 0.0010 * sin(atan(rp.x, rp.z) * 90.0); }
			} else if (style == 2) {
				rough = 0.40 + 0.25 * n2.r; metal = 0.42; spec = 0.6;
				float trim = line(q.y - 1.395, 0.010) * float(!arm) * step(0.03, q.x);
				trim = max(trim, step(q.y, hem + 0.030) * float(!arm));
				trim = max(trim, line(ta - 0.10, 0.012) * float(arm || q.x > 0.2));
				col = mix(col, vec3(0.030, 0.026, 0.020), trim);
				metal *= 1.0 - trim;
			} else if (style == 4) {
				vec2 rg = arm ? vec2(ta, dot(q - SH, AB) + rp.z) : vec2(rp.y, rp.x + rp.z);
				vec2 rl = abs(fract(rg * 230.0) - 0.5); float rip = (1.0 - smoothstep(0.02, 0.08, min(rl.x, rl.y))) * clamp(1.3 - length(fwidth(rg)) * 900.0, 0.0, 1.0);
				h += rip * 0.00010; col *= 1.0 + 0.07 * rip; rough = 0.80; spec = 0.30;
				float band = line(ta - 0.120, 0.016) * step(0.17, q.x);
				col = mix(col, vec3(0.72, 0.34, 0.04), band * 0.9);
				float strap = max(line(q.x - 0.082, 0.017), 0.0) * step(1.05, q.y) * float(!arm);
				col = mix(col, vec3(0.022, 0.024, 0.026), strap);
				h += strap * 0.0025;
				col = mix(col, vec3(0.022, 0.024, 0.026), step(abs(q.y - 0.955), 0.021) * float(!arm));
			}
			col *= 1.0 - 0.45 * seam; h -= seam * 0.0012;
		} else if (m == 4) {
			col = vec3(0.020, 0.023, 0.027) * (0.8 + 0.5 * n2.r);
			rough = 0.55; spec = 0.45;
			h = n2.r * 0.0012 + n3.g * 0.0008;
			float mol = line(fract(q.y * 21.0) - 0.5, 0.11) * step(q.y, 1.20);
			h += 0.0016 * mol; col *= 1.0 + 0.35 * mol;
			float ch = abs(rp.y - (1.268 + q.x * 0.78));
			float cm = (1.0 - smoothstep(0.0155, 0.0185, ch)) * step(q.x, 0.098);
			float ch2 = abs(rp.y - (1.322 + q.x * 0.78));
			cm = max(cm, (1.0 - smoothstep(0.0045, 0.0065, ch2)) * step(q.x, 0.098));
			cm *= smoothstep(0.35, 0.50, n2.g + 0.22);
			col = mix(col, vec3(0.95, 0.66, 0.02), cm);
			emi = vec3(0.95, 0.60, 0.02) * cm * 0.10;
			rough = mix(rough, 0.35, cm);
		} else {
			col = trouser * mix(0.85, 1.12, look.x);
			float side = line(rp.z - 0.002, 0.0022) * step(0.12, q.x);
			if (style == 3) { float st = max(line(rp.z - 0.010, 0.006), line(rp.z + 0.012, 0.006)) * step(0.128 - 0.02 * step(q.y, 0.5), q.x); col = mix(col, vec3(0.80, 0.79, 0.76), st); }
			col *= 1.0 - 0.4 * side; h -= side * 0.001;
			float pocket = max(line(q.y - 0.70, 0.0018), line(q.y - 0.60, 0.0018)) * step(0.10, q.x) * step(abs(rp.z), 0.055);
			if (style != 3) { col *= 1.0 - 0.4 * pocket; h -= pocket * 0.001; }
		}
		col *= 0.84 + 0.30 * n1.r;
		col *= mix(0.76, 1.10, smoothstep(0.15, 0.85, fold));          // folds hold shadow and dirt
		col *= 0.965 + 0.07 * weave;
	}

	// old grime and dried blood
	float gr = smoothstep(0.30, 0.95, n1.g * 0.45 + n2.r * 0.35 + n3.r * 0.20);
	float low = smoothstep(0.55, 0.05, rp.y);
	if (style != 4) {
		col = mix(col, col * vec3(0.46, 0.40, 0.34), clamp(gr * look.y * 1.15 + low * 0.45 * n2.r, 0.0, 0.80));
		float zone = max(1.0 - length((rp - vec3(0.02, 1.36, -0.10)) * vec3(2.6, 2.2, 3.0)), 0.0) + (arm ? smoothstep(0.40, 0.70, ta) * 0.8 : 0.0) + max(1.0 - abs(rp.y - 1.60) * 9.0, 0.0) * front * 0.45;
		float dried = smoothstep(0.62, 0.80, (n2.g * 0.5 + n3.r * 0.25 + n1.b * 0.25) * 0.75 + zone * 0.42) * gore * step(0.12, look.y);
		dried *= (m == 0 ? 0.70 : m == 4 ? 0.22 : 0.85);
		col = mix(col, vec3(0.085, 0.022, 0.014), dried * 0.8);
	}

	vec3 N = NORMAL;
	float ao = vc.a;

	// bruising and impact discolouration
	float br = clamp(vc.b * (0.75 + 0.7 * n3.r), 0.0, 1.0);
	col = mix(col, m == 0 ? vec3(0.20, 0.075, 0.12) : col * 0.35, br * 0.75);

	// fresh blood on the outside
	float blood = smoothstep(0.30, 0.52, vc.g + (n3.r - 0.5) * 0.30);
	vec3 bcol = mix(vec3(0.125, 0.0030, 0.0032), vec3(0.045, 0.0010, 0.0014), smoothstep(0.5, 1.0, vc.g));
	col = mix(col, bcol, blood * 0.96);
	rough = mix(rough, 0.16 + 0.12 * n3.r, blood);
	spec = mix(spec, 0.6, blood);
	metal *= 1.0 - blood;
	h *= 1.0 - 0.6 * blood;

	// opened flesh: glossy, wet, tissue coloured
	float edge = vc.r + (n3.r - 0.5) * 0.26;
	float flesh = smoothstep(0.42, 0.54, edge);
	if (flesh > 0.001) {
		vec3 f = tcol * vec3(0.46, 0.36, 0.36);
		float fib = n3.b * 0.6 + n2.r * 0.4;
		f *= mix(0.55, 1.35, fib);
		f = mix(f, vec3(0.30, 0.008, 0.008), smoothstep(0.35, 0.75, n2.g) * 0.55);
		f = mix(vec3(0.12, 0.004, 0.004), f, smoothstep(0.50, 0.85, edge));
		f *= mix(0.55, 1.0, ao);
		col = mix(col, f, flesh);
		rough = mix(rough, mix(0.30, 0.10, twet) + 0.10 * n3.g, flesh);
		spec = mix(spec, 0.75, flesh);
		metal *= 1.0 - flesh;
		emi = mix(emi, f * 0.020, flesh);
		h = mix(h, (n3.r * 0.6 + n2.r * 0.8) * 0.0055, flesh);
		ao = mix(ao, 1.0, flesh * 0.7);
	}

	NORMAL = bump(N, VERTEX, h);
	float fres = pow(clamp(1.0 - dot(NORMAL, normalize(VIEW)), 0.0, 1.0), 3.2);
	emi += rim * fres * ao * (style == 4 ? 0.35 : 1.0);
	SSS_STRENGTH = sss * (1.0 - flesh) * (1.0 - blood);
	ALBEDO = col;
	ROUGHNESS = rough;
	METALLIC = metal;
	SPECULAR = spec;
	EMISSION = emi;
	AO = mix(0.35, 1.0, ao);
	AO_LIGHT_AFFECT = 0.35;
}


