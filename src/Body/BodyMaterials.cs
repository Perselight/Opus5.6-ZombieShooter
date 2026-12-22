using System;
using System.Threading.Tasks;
using Godot;

namespace Nightglass;

/// <summary>Shared procedural textures and body materials.</summary>
public static class BodyMaterials
{
    static ImageTexture3D _noise;
    static Godot.Collections.Array<Image> _slices;
    static readonly ShaderMaterial[] Mats = new ShaderMaterial[5];

    static float H(int x, int y, int z, int s)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + z * 1440662683 + s * 1274126177);
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
    }

    static float Per(float x, float y, float z, int p, int s)
    {
        x *= p; y *= p; z *= p;
        int ix = (int)x, iy = (int)y, iz = (int)z;
        float fx = x - ix, fy = y - iy, fz = z - iz;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
        int x1 = (ix + 1) % p, y1 = (iy + 1) % p, z1 = (iz + 1) % p; ix %= p; iy %= p; iz %= p;
        float a = Mathf.Lerp(H(ix, iy, iz, s), H(x1, iy, iz, s), fx), b = Mathf.Lerp(H(ix, y1, iz, s), H(x1, y1, iz, s), fx);
        float c = Mathf.Lerp(H(ix, iy, z1, s), H(x1, iy, z1, s), fx), d = Mathf.Lerp(H(ix, y1, z1, s), H(x1, y1, z1, s), fx);
        return Mathf.Lerp(Mathf.Lerp(a, b, fy), Mathf.Lerp(c, d, fy), fz);
    }

    /// <summary>Tileable 3D noise: R fbm, G mid-frequency, B ridged folds, A fine grain. Safe on a worker thread.</summary>
    public static void Prepare()
    {
        if (_slices != null) return;
        const int N = 64;
        var data = new byte[N][];
        Parallel.For(0, N, z =>
        {
            var b = new byte[N * N * 4]; int k = 0;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N, w = z / (float)N;
                    float r = Per(u, v, w, 4, 1) * 0.5f + Per(u, v, w, 8, 2) * 0.27f + Per(u, v, w, 16, 3) * 0.15f + Per(u, v, w, 32, 4) * 0.08f;
                    float g = Per(u, v, w, 6, 5) * 0.55f + Per(u, v, w, 12, 6) * 0.30f + Per(u, v, w, 24, 7) * 0.15f;
                    float e = Per(u, v * 1.0f, w, 5, 8) * 0.7f + Per(u, v, w, 10, 9) * 0.3f;
                    float ridge = 1f - MathF.Abs(e * 2f - 1f) * 1.4f;
                    b[k++] = (byte)(Math.Clamp((r - 0.5f) * 1.7f + 0.5f, 0, 1) * 255);
                    b[k++] = (byte)(Math.Clamp((g - 0.5f) * 1.7f + 0.5f, 0, 1) * 255);
                    b[k++] = (byte)(Math.Clamp(ridge, 0, 1) * 255);
                    b[k++] = (byte)(H(x, y, z, 11) * 255);
                }
            data[z] = b;
        });
        var arr = new Godot.Collections.Array<Image>();
        foreach (var d in data) arr.Add(Image.CreateFromData(N, N, false, Image.Format.Rgba8, d));
        _slices = arr;
    }

    public static ImageTexture3D Noise
    {
        get
        {
            if (_noise == null) { Prepare(); _noise = new ImageTexture3D(); _noise.Create(Image.Format.Rgba8, 64, 64, 64, false, _slices); }
            return _noise;
        }
    }

    public static ShaderMaterial Get(BodyStyle style)
    {
        int i = (int)style;
        if (Mats[i] != null) return Mats[i];
        var shape = BodyModel.Get(style).Shape;
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/body.gdshader") };
        m.SetShaderParameter("noise3", Noise);
        m.SetShaderParameter("style", i);
        m.SetShaderParameter("sleeve_end", shape.SleeveEnd);
        m.SetShaderParameter("hem", shape.Hem);
        var (j, t, b, s) = style switch
        {
            BodyStyle.Standard => (new Color(0.40f, 0.46f, 0.38f), new Color(0.33f, 0.37f, 0.33f), new Color(0.13f, 0.12f, 0.12f), new Color(0.80f, 0.78f, 0.72f)),
            BodyStyle.Armored => (new Color(0.42f, 0.45f, 0.49f), new Color(0.32f, 0.34f, 0.38f), new Color(0.12f, 0.12f, 0.13f), new Color(0.80f, 0.78f, 0.73f)),
            BodyStyle.Giant => (new Color(0.86f, 0.62f, 0.14f), new Color(0.17f, 0.15f, 0.14f), new Color(0.15f, 0.11f, 0.09f), new Color(0.76f, 0.75f, 0.70f)),
            BodyStyle.Runner => (new Color(0.74f, 0.07f, 0.06f), new Color(0.15f, 0.15f, 0.18f), new Color(0.62f, 0.62f, 0.60f), new Color(0.83f, 0.80f, 0.75f)),
            _ => (new Color(0.21f, 0.24f, 0.27f), new Color(0.17f, 0.18f, 0.20f), new Color(0.12f, 0.12f, 0.12f), new Color(0.74f, 0.58f, 0.48f)),
        };
        m.SetShaderParameter("jacket", j); m.SetShaderParameter("trouser", t); m.SetShaderParameter("boot", b); m.SetShaderParameter("skin", s);
        return Mats[i] = m;
    }
}

