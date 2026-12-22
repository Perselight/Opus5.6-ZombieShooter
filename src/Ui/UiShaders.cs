namespace Nightglass;

/// <summary>Source of the full-screen interface shaders.</summary>
internal static class UiShaders
{
    /// <summary>Opaque menu background: dark glass, drifting fog, faint grid and slow reflections.</summary>
    public const string Backdrop = """
        shader_type canvas_item;
        render_mode unshaded;
        uniform float fade = 1.0;
        uniform vec2 res = vec2(2560.0, 1440.0);

        float hash(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
        float noise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
        }
        float fbm(vec2 p) {
            float a = 0.5, s = 0.0;
            mat2 m = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8));
            for (int i = 0; i < 4; i++) { s += a * noise(p); p = m * p * 2.03 + vec2(3.1, 1.7); a *= 0.5; }
            return s;
        }
        void fragment() {
            vec2 p = (UV - 0.5) * vec2(res.x / res.y, 1.0);
            float t = TIME * 0.035;
            vec3 col = mix(vec3(0.017, 0.046, 0.056), vec3(0.006, 0.016, 0.021), smoothstep(-0.55, 0.55, p.y));
            // drifting fog, folded once so that it curls
            vec2 q = vec2(fbm(p * 1.5 + vec2(t, -t * 0.6)), fbm(p * 1.5 + vec2(-t * 0.7, t * 0.5) + 5.2));
            float f = fbm(p * 1.9 + q * 1.7 + vec2(t * 0.9, 0.0));
            float body = smoothstep(0.30, 0.74, f);
            col += vec3(0.020, 0.098, 0.112) * body * body * (0.55 + 0.45 * smoothstep(0.6, -0.5, p.y));
            col += vec3(0.070, 0.036, 0.008) * smoothstep(0.46, 0.80, q.x) * smoothstep(-0.2, 0.6, p.y);
            // soft lamp behind the glass, upper left
            float lamp = exp(-3.2 * length((p - vec2(-0.62, -0.62)) * vec2(0.75, 1.0)));
            col += vec3(0.030, 0.150, 0.170) * lamp * (0.92 + 0.08 * sin(TIME * 0.7));
            // faint wire mesh inside the pane
            vec2 g = abs(fract(p * 13.5 + 0.5) - 0.5) / fwidth(p * 13.5);
            float mesh = 1.0 - min(min(g.x, g.y), 1.0);
            col += vec3(0.10, 0.30, 0.33) * mesh * (0.040 + 0.16 * lamp + 0.050 * body);
            // slow diagonal reflections
            float d = p.x * 0.86 + p.y * 0.5;
            float s1 = smoothstep(0.10, 0.0, abs(fract(d * 0.42 - TIME * 0.011) - 0.5));
            float s2 = smoothstep(0.018, 0.0, abs(fract(d * 0.42 - TIME * 0.011 + 0.09) - 0.5));
            col += vec3(0.030, 0.070, 0.078) * (s1 * 0.26 + s2 * 0.30);
            // fine scan lines and a travelling sweep
            col *= 0.975 + 0.025 * sin(UV.y * res.y * 1.5708);
            float sweep = fract(TIME * 0.045);
            col += vec3(0.05, 0.15, 0.165) * exp(-abs(UV.y - sweep) * 90.0) * 0.16;
            col *= 1.0 - 0.55 * smoothstep(0.45, 1.15, length(p * vec2(0.85, 1.05)));
            col += (hash(FRAGCOORD.xy + fract(TIME) * 61.0) - 0.5) * 0.009;
            COLOR = vec4(max(col, vec3(0.0)), fade);
        }
        """;

    /// <summary>Dims and frosts the running scene behind the pause menu (mode 0, left-weighted) or the shop (mode 1).</summary>
    public const string Veil = """
        shader_type canvas_item;
        render_mode unshaded;
        uniform sampler2D screen_tex : hint_screen_texture, repeat_disable, filter_linear_mipmap;
        uniform float fade = 0.0;
        uniform float mode = 0.0;
        void fragment() {
            float side = mix(smoothstep(0.43, 0.20, UV.x), 1.0, mode);
            float lod = fade * mix(0.0, 3.2, side);
            vec2 px = SCREEN_PIXEL_SIZE * exp2(lod) * 0.75;
            vec3 c = vec3(0.0);
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
                float w = (x == 0 ? 2.0 : 1.0) * (y == 0 ? 2.0 : 1.0) / 16.0;
                c += textureLod(screen_tex, SCREEN_UV + vec2(float(x), float(y)) * px, lod).rgb * w;
            }
            float l = dot(c, vec3(0.3, 0.59, 0.11));
            vec3 g = mix(c, vec3(l) * vec3(0.74, 1.0, 1.05), 0.45);
            g = min(g, vec3(0.9)) * mix(mix(0.50, 0.17, side), 0.20, mode) + vec3(0.004, 0.012, 0.015);
            vec2 q = UV - 0.5;
            g *= 1.0 - 0.65 * dot(q, q);
            COLOR = vec4(mix(c, g, fade), 1.0);
        }
        """;

    /// <summary>Reflection environment of the weapon stage: a dim room with a large soft box, a cool strip and a warm strip.</summary>
    public const string Studio = """
        shader_type sky;
        float box(vec3 d, vec3 to, float inner, float outer) { return smoothstep(cos(outer), cos(inner), dot(d, normalize(to))); }
        void sky() {
            vec3 d = EYEDIR;
            vec3 c = mix(vec3(0.035, 0.050, 0.056), vec3(0.20, 0.27, 0.29), smoothstep(-0.35, 0.75, d.y));
            c += vec3(0.80, 0.78, 0.74) * box(d, vec3(-0.45, 0.50, 1.0), 0.22, 0.80);
            c += vec3(1.9, 2.0, 2.0) * box(d, vec3(0.1, 1.0, 0.25), 0.22, 0.48);
            c += vec3(0.25, 1.25, 1.45) * smoothstep(0.16, 0.04, abs(d.x - 0.80)) * smoothstep(-0.5, 0.1, d.y) * smoothstep(0.75, 0.4, d.y);
            c += vec3(1.35, 0.72, 0.26) * smoothstep(0.14, 0.03, abs(d.x + 0.86)) * smoothstep(-0.5, 0.1, d.y) * smoothstep(0.7, 0.3, d.y);
            COLOR = c;
        }
        """;

    /// <summary>Red edge vignette with emphasis on the side the latest blow came from.</summary>
    public const string Hurt = """
        shader_type canvas_item;
        render_mode unshaded;
        uniform float flash = 0.0;
        uniform float low = 0.0;
        uniform vec2 dir = vec2(0.0);
        void fragment() {
            vec2 p = UV * 2.0 - 1.0;
            float r = length(p * vec2(0.94, 0.90));
            float ring = smoothstep(0.62, 1.38, r);
            float k = length(dir);
            float toward = k > 0.01 ? pow(clamp(dot(p / max(r, 0.001), dir / k) * 0.5 + 0.5, 0.0, 1.0), 5.0) : 0.4;
            float edge = smoothstep(0.50, 1.12, r) * toward;
            float beat = 0.86 + 0.14 * sin(TIME * 4.2);
            float a = low * ring * 0.52 * beat + flash * (ring * 0.22 + edge * 0.55);
            vec3 c = mix(vec3(0.62, 0.035, 0.02), vec3(0.20, 0.0, 0.004), smoothstep(0.85, 1.4, r));
            COLOR = vec4(c, clamp(a, 0.0, 0.88));
        }
        """;
}
