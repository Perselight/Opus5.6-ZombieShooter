using System.Collections.Generic;
using Godot;

namespace Nightglass;

/// <summary>Shared procedural materials of the weapon rigs (one shader, object-space noise, edge wear from vertex colour).</summary>
internal static class WeaponMat
{
    const int Metal = 0, Wood = 1, Grain = 2, Brushed = 3, Cloth = 4, WoodY = 5;

    const string Code = @"
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform vec3 base : source_color = vec3(0.5);
uniform vec3 alt : source_color = vec3(0.3);
uniform vec3 wear_col : source_color = vec3(0.7);
uniform float rough = 0.5;
uniform float metal = 0.0;
uniform float wear = 0.0;
uniform float wear_rough = 0.35;
uniform float wear_metal = 1.0;
uniform float big_amt = 0.15;
uniform float micro_scale = 1400.0;
uniform float micro_amt = 0.1;
uniform float bump = 0.1;
uniform float spec = 0.5;
uniform int mode = 0;

varying vec3 op;
varying vec3 on;

float h31(vec3 p) {
	p = fract(p * vec3(0.1031, 0.1030, 0.0973));
	p += dot(p, p.yzx + 33.33);
	return fract((p.x + p.y) * p.z);
}

vec4 noised(vec3 x) {
	vec3 i = floor(x), w = fract(x);
	vec3 u = w * w * (3.0 - 2.0 * w);
	vec3 du = 6.0 * w * (1.0 - w);
	float a = h31(i), b = h31(i + vec3(1.0, 0.0, 0.0)), c = h31(i + vec3(0.0, 1.0, 0.0)), d = h31(i + vec3(1.0, 1.0, 0.0));
	float e = h31(i + vec3(0.0, 0.0, 1.0)), f = h31(i + vec3(1.0, 0.0, 1.0)), g = h31(i + vec3(0.0, 1.0, 1.0)), h = h31(i + vec3(1.0));
	float k1 = b - a, k2 = c - a, k3 = e - a, k4 = a - b - c + d, k5 = a - c - e + g, k6 = a - b - e + f, k7 = -a + b + c - d + e - f - g + h;
	return vec4(-1.0 + 2.0 * (a + k1 * u.x + k2 * u.y + k3 * u.z + k4 * u.x * u.y + k5 * u.y * u.z + k6 * u.z * u.x + k7 * u.x * u.y * u.z),
		2.0 * du * vec3(k1 + k4 * u.y + k6 * u.z + k7 * u.y * u.z, k2 + k5 * u.z + k4 * u.x + k7 * u.z * u.x, k3 + k6 * u.x + k5 * u.y + k7 * u.x * u.y));
}

void vertex() { op = VERTEX; on = NORMAL; }

void fragment() {
	vec3 p = op + 3.0;
	float px = max(length(dFdx(op)), length(dFdy(op)));
	float fade = 1.0 - smoothstep(0.35, 1.1, px * micro_scale);
	float big = noised(p * 55.0).x * 0.6 + noised(p * 170.0).x * 0.4;
	vec4 mic = vec4(0.0);
	vec3 col = base;
	float r = rough;
	vec3 grad = vec3(0.0);
	if (mode == 1 || mode == 5) {
		vec3 q = mode == 1 ? op : op.xzy;
		float wob = noised(q * vec3(38.0, 38.0, 9.0) + 7.0).x;
		float wob2 = noised(q * vec3(120.0, 120.0, 14.0) + 3.0).x;
		float ring = length((q.xy + vec2(0.031, 0.064)) * vec2(1.0, 0.62) + 0.0035 * wob) * 330.0 + wob2 * 0.55 + q.z * 9.0;
		float g = fract(ring);
		g = smoothstep(0.0, 0.62, g) * (1.0 - smoothstep(0.80, 1.0, g));
		float pore = noised(q * vec3(1500.0, 1500.0, 55.0)).x;
		float fine = noised(q * vec3(600.0, 600.0, 22.0) + 11.0).x;
		float pf = 1.0 - smoothstep(0.35, 1.2, px * 1500.0);
		col = mix(base, alt, clamp(g * 0.62 + 0.22 * wob + 0.16 * fine, 0.0, 1.0));
		col *= 1.0 - 0.34 * smoothstep(0.25, 0.75, pore) * pf;
		r += 0.10 * g + 0.10 * smoothstep(0.2, 0.7, pore) * pf + 0.05 * big;
		mic.x = pore * pf;
	} else if (mode == 3) {
		mic = noised(p * vec3(micro_scale, micro_scale, 26.0));
		// the streaks run along Z, so end faces would only show grain: calm them down
		fade *= 1.0 - 0.85 * abs(normalize(on).z);
		mic.x *= fade;
		grad = mic.yzw * vec3(1.0, 1.0, 0.02) * fade;
		col *= 1.0 + big_amt * big + micro_amt * mic.x;
		r += 0.10 * mic.x + 0.09 * big;
	} else if (mode == 4) {
		vec3 q = op * 1100.0;
		float wv = sin(q.x + q.z) * sin(q.y + q.z * 0.5);
		mic.x = wv * fade;
		grad = vec3(cos(q.x + q.z), cos(q.y), cos(q.z)) * fade * 0.6;
		col *= 1.0 + 0.16 * wv * fade + big_amt * big;
		r += 0.05 * big;
	} else {
		mic = noised(p * micro_scale) * fade;
		grad = mic.yzw;
		col *= 1.0 + big_amt * big + micro_amt * mic.x;
		r += 0.09 * big + 0.05 * mic.x;
		col = mix(col, alt, smoothstep(0.30, 0.95, big) * 0.35);
	}
	float m = metal;
	float edge = COLOR.r * wear;
	float wm = smoothstep(0.42, 0.72, edge * (0.44 + 0.80 * big + 0.24 * mic.x));
	col = mix(col, wear_col, wm);
	r = mix(r, wear_rough, wm);
	m = mix(m, wear_metal, wm);
	vec3 gv = (VIEW_MATRIX * vec4(MODEL_NORMAL_MATRIX * grad, 0.0)).xyz;
	vec3 n = NORMAL;
	NORMAL = normalize(n - bump * (1.0 - wm) * (gv - n * dot(gv, n)));
	ALBEDO = col * COLOR.g;
	ROUGHNESS = clamp(r, 0.06, 1.0);
	METALLIC = m;
	SPECULAR = spec * COLOR.g;
	AO = COLOR.g;
}
";

    static Shader _shader;
    static readonly Dictionary<string, Material> Cache = new();

    static Color C(float r, float g, float b) => new(r, g, b);

    static Material Make(string key, int mode, Color col, Color alt, float rough, float metal, float wear = 0f, Color? wearCol = null, float wearRough = 0.34f,
        float big = 0.15f, float microScale = 1400f, float micro = 0.1f, float bump = 0.08f, float wearMetal = 1f, float spec = 0.5f)
    {
        if (Cache.TryGetValue(key, out var hit)) return hit;
        _shader ??= new Shader { Code = Code };
        var m = new ShaderMaterial { Shader = _shader };
        m.SetShaderParameter("base", col);
        m.SetShaderParameter("alt", alt);
        m.SetShaderParameter("wear_col", wearCol ?? C(0.54f, 0.54f, 0.55f));
        m.SetShaderParameter("rough", rough);
        m.SetShaderParameter("metal", metal);
        m.SetShaderParameter("wear", wear);
        m.SetShaderParameter("wear_rough", wearRough);
        m.SetShaderParameter("wear_metal", wearMetal);
        m.SetShaderParameter("big_amt", big);
        m.SetShaderParameter("micro_scale", microScale);
        m.SetShaderParameter("micro_amt", micro);
        m.SetShaderParameter("bump", bump);
        m.SetShaderParameter("spec", spec);
        m.SetShaderParameter("mode", mode);
        Cache[key] = m;
        return m;
    }

    static Material Plain(string key, Color col, float rough, float metal, float emission = 0f)
    {
        if (Cache.TryGetValue(key, out var hit)) return hit;
        var m = new StandardMaterial3D { AlbedoColor = col, Roughness = rough, Metallic = metal };
        if (emission > 0) { m.EmissionEnabled = true; m.Emission = col; m.EmissionEnergyMultiplier = emission; }
        Cache[key] = m;
        return m;
    }

    // steels
    public static Material Park => Make("park", Metal, C(0.285f, 0.29f, 0.30f), C(0.34f, 0.34f, 0.345f), 0.45f, 0.60f, 0.95f, null, 0.36f, 0.16f, 1700f, 0.12f, 0.035f);
    public static Material Blued => Make("blued", Metal, C(0.215f, 0.225f, 0.255f), C(0.27f, 0.27f, 0.285f), 0.34f, 0.72f, 1.0f, null, 0.30f, 0.16f, 1500f, 0.08f, 0.02f);
    public static Material Nitride => Make("nitride", Metal, C(0.225f, 0.229f, 0.240f), C(0.27f, 0.27f, 0.276f), 0.38f, 0.58f, 0.85f, C(0.56f, 0.56f, 0.57f), 0.34f, 0.10f, 1900f, 0.08f, 0.028f);
    public static Material BareSteel => Make("bare", Brushed, C(0.62f, 0.62f, 0.625f), C(0.5f, 0.5f, 0.5f), 0.33f, 0.80f, 0.6f, C(0.8f, 0.8f, 0.8f), 0.25f, 0.12f, 1500f, 0.12f, 0.05f);
    public static Material Stainless => Make("stainless", Brushed, C(0.765f, 0.77f, 0.78f), C(0.70f, 0.70f, 0.70f), 0.225f, 0.82f, 0.8f, C(0.92f, 0.92f, 0.92f), 0.16f, 0.07f, 1600f, 0.07f, 0.035f);
    public static Material StainlessMatte => Make("stainlessmatte", Metal, C(0.68f, 0.685f, 0.69f), C(0.62f, 0.62f, 0.62f), 0.42f, 0.68f, 0.8f, C(0.9f, 0.9f, 0.9f), 0.2f, 0.08f, 2100f, 0.10f, 0.10f);
    public static Material Gunmetal => Make("gunmetal", Brushed, C(0.235f, 0.24f, 0.27f), C(0.19f, 0.19f, 0.21f), 0.28f, 0.84f, 0.9f, C(0.6f, 0.6f, 0.64f), 0.24f, 0.14f, 1500f, 0.10f, 0.045f);
    public static Material BlackSteel => Make("blacksteel", Metal, C(0.165f, 0.168f, 0.177f), C(0.20f, 0.20f, 0.206f), 0.42f, 0.52f, 0.92f, C(0.52f, 0.52f, 0.53f), 0.36f, 0.16f, 1700f, 0.12f, 0.035f);
    public static Material Gold => Make("gold", Metal, C(0.98f, 0.745f, 0.33f), C(0.88f, 0.60f, 0.22f), 0.26f, 0.78f, 0.7f, C(1f, 0.86f, 0.5f), 0.14f, 0.08f, 1500f, 0.05f, 0.03f);
    public static Material Brass => Make("brass", Metal, C(0.88f, 0.69f, 0.33f), C(0.74f, 0.52f, 0.24f), 0.30f, 0.80f, 0f, null, 0.2f, 0.12f, 1200f, 0.05f, 0.02f);
    public static Material Copper => Make("copper", Metal, C(0.83f, 0.50f, 0.34f), C(0.66f, 0.36f, 0.24f), 0.32f, 0.80f, 0f, null, 0.2f, 0.12f, 1200f, 0.05f, 0.02f);
    public static Material Lead => Make("lead", Metal, C(0.34f, 0.34f, 0.35f), C(0.3f, 0.3f, 0.3f), 0.55f, 0.8f);
    public static Material Blade => Make("blade", Brushed, C(0.60f, 0.605f, 0.615f), C(0.52f, 0.52f, 0.53f), 0.31f, 0.72f, 0.6f, C(0.8f, 0.8f, 0.8f), 0.2f, 0.10f, 1500f, 0.10f, 0.05f);
    public static Material BladeEdge => Make("bladeedge", Brushed, C(0.86f, 0.865f, 0.87f), C(0.8f, 0.8f, 0.8f), 0.20f, 0.75f, 0f, null, 0.2f, 0.05f, 1700f, 0.08f, 0.03f);

    // furniture
    public static Material Polymer => Make("polymer", Grain, C(0.165f, 0.167f, 0.173f), C(0.185f, 0.186f, 0.19f), 0.54f, 0f, 0.35f, C(0.27f, 0.27f, 0.275f), 0.42f, 0.10f, 1900f, 0.10f, 0.075f, 0f);
    public static Material Stipple => Make("stipple", Grain, C(0.148f, 0.150f, 0.156f), C(0.16f, 0.16f, 0.165f), 0.64f, 0f, 0.3f, C(0.23f, 0.23f, 0.23f), 0.5f, 0.08f, 1050f, 0.22f, 0.20f, 0f);
    public static Material Rubber => Make("rubber", Grain, C(0.120f, 0.121f, 0.125f), C(0.14f, 0.14f, 0.143f), 0.68f, 0f, 0.2f, C(0.19f, 0.19f, 0.19f), 0.6f, 0.10f, 1200f, 0.18f, 0.10f, 0f, 0.4f);
    public static Material Olive => Make("olive", Grain, C(0.29f, 0.305f, 0.205f), C(0.34f, 0.345f, 0.25f), 0.63f, 0f, 0.7f, C(0.42f, 0.43f, 0.33f), 0.55f, 0.13f, 1100f, 0.10f, 0.16f, 0f);
    public static Material Canvas => Make("canvas", Cloth, C(0.30f, 0.30f, 0.20f), C(0.3f, 0.3f, 0.2f), 0.9f, 0f, 0f, null, 0.8f, 0.16f, 900f, 0.1f, 0.25f, 0f, 0.3f);
    public static Material Cord => Make("cord", Cloth, C(0.215f, 0.205f, 0.165f), C(0.2f, 0.2f, 0.16f), 0.86f, 0f, 0f, null, 0.8f, 0.14f, 900f, 0.1f, 0.3f, 0f, 0.3f);
    public static Material Walnut => Make("walnut", Wood, C(0.405f, 0.252f, 0.155f), C(0.225f, 0.128f, 0.076f), 0.36f, 0f, 0.6f, C(0.50f, 0.34f, 0.22f), 0.5f, 0.1f, 1400f, 0.1f, 0.0f, 0f);
    public static Material WalnutGrip => Make("walnutgrip", WoodY, C(0.395f, 0.245f, 0.150f), C(0.218f, 0.124f, 0.074f), 0.37f, 0f, 0.6f, C(0.50f, 0.34f, 0.22f), 0.5f, 0.1f, 1400f, 0.1f, 0.0f, 0f);

    // small stuff
    public static Material Dark => Plain("dark", C(0.02f, 0.02f, 0.022f), 0.85f, 0f);
    public static Material Dot => Plain("dot", C(0.93f, 0.96f, 0.92f), 0.6f, 0f, 0.55f);
    public static Material DotRed => Plain("dotred", C(0.95f, 0.20f, 0.08f), 0.5f, 0f, 0.6f);
    public static Material DotGold => Plain("dotgold", C(1f, 0.74f, 0.25f), 0.35f, 0f, 0.55f);
    public static Material Paint => Plain("paint", C(0.62f, 0.60f, 0.54f), 0.7f, 0f);
    public static Material PaintRed => Plain("paintred", C(0.55f, 0.10f, 0.07f), 0.6f, 0f);
}
