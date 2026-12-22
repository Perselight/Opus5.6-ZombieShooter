using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;

namespace Nightglass;

/// <summary>Shared shaders and code-generated tileable noise textures for the rooms.</summary>
internal static class RoomMat
{
    private const int S = 512;
    private static readonly Dictionary<string, Shader> Shaders = new();
    private static readonly HashSet<string> Untextured = new() { "room_glow", "room_screen", "room_wire" };
    private static ImageTexture _noise, _relief;
    private static Task<(byte[] Noise, byte[] Relief)> _pending;

    /// <summary>Starts computing the shared noise on worker threads so it overlaps with geometry building.</summary>
    public static void Prepare()
    {
        if (_noise == null) _pending ??= Task.Run(Compute);
    }

    public static ShaderMaterial Make(string shader, params (string Name, Variant Value)[] values)
    {
        if (!Shaders.TryGetValue(shader, out Shader sh))
            Shaders[shader] = sh = ResourceLoader.Load<Shader>($"res://shaders/{shader}.gdshader");
        var m = new ShaderMaterial { Shader = sh };
        if (!Untextured.Contains(shader))
        {
            if (_noise == null)
            {
                Prepare();
                (byte[] noise, byte[] relief) = _pending.GetAwaiter().GetResult();
                _noise = Upload(noise);
                _relief = Upload(relief);
                _pending = null;
            }
            m.SetShaderParameter("noise_tex", _noise);
            m.SetShaderParameter("relief_tex", _relief);
        }
        foreach (var (name, value) in values) m.SetShaderParameter(name, value);
        return m;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint Hash(int x, int y, int seed)
    {
        uint h = unchecked((uint)(x * 374761393 + y * 668265263) + (uint)seed * 2246822519u);
        h = unchecked((h ^ (h >> 13)) * 1274126177u);
        return h ^ (h >> 16);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Grad(uint h, float x, float y) => (h & 7) switch
    {
        0 => x + y, 1 => x - y, 2 => -x + y, 3 => -x - y,
        4 => 1.41421f * x, 5 => -1.41421f * x, 6 => 1.41421f * y, _ => -1.41421f * y,
    };

    // Generated once at start-up, so skip the slow first JIT tier.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static float Perlin(float x, float y, int period, int seed)
    {
        int xi = (int)x, yi = (int)y;
        float fx = x - xi, fy = y - yi;
        int x0 = xi % period, y0 = yi % period, x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
        float u = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f), v = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
        float a = Grad(Hash(x0, y0, seed), fx, fy), b = Grad(Hash(x1, y0, seed), fx - 1f, fy);
        float c = Grad(Hash(x0, y1, seed), fx, fy - 1f), d = Grad(Hash(x1, y1, seed), fx - 1f, fy - 1f);
        return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static float Fbm(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0f, amp = 1f;
        for (int o = 0; o < octaves; o++) { sum += amp * Perlin(u * period, v * period, period, seed + o * 17); amp *= 0.5f; period *= 2; }
        return sum;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static float Pits(float u, float v, int cells, int seed)
    {
        float x = u * cells, y = v * cells, best = 9f;
        int xi = (int)x, yi = (int)y;
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int cx = xi + i, cy = yi + j;
                uint h = Hash((cx + cells) % cells, (cy + cells) % cells, seed);
                float dx = cx + (h & 1023) / 1023f - x, dy = cy + (h >> 10 & 1023) / 1023f - y;
                float size = 0.35f + (h >> 20 & 255) / 255f;
                best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dy * dy) / size);
            }
        return best;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Normalise(float[] f)
    {
        // Mean 0.5, +-2.4 sigma mapped to 0..1, so shader thresholds stay meaningful.
        double m = 0, q = 0;
        foreach (float v in f) { m += v; q += (double)v * v; }
        m /= f.Length;
        float mean = (float)m, k = (float)(0.5 / (2.4 * Math.Sqrt(Math.Max(1e-9, q / f.Length - m * m))));
        for (int i = 0; i < f.Length; i++) f[i] = Mathf.Clamp(0.5f + (f[i] - mean) * k, 0f, 1f);
    }

    private static (byte[], byte[]) Compute()
    {
        var r = new float[S * S]; var g = new float[S * S]; var b = new float[S * S]; var h = new float[S * S]; var pit = new float[S * S];
        Parallel.For(0, S, y =>
        {
            float v = (float)y / S;
            for (int x = 0; x < S; x++)
            {
                float u = (float)x / S;
                int i = y * S + x;
                r[i] = Fbm(u, v, 4, 4, 11);
                g[i] = Fbm(u, v, 13, 4, 37);
                b[i] = Fbm(u, v, 48, 3, 71);
                pit[i] = Mathf.SmoothStep(0.10f, 0.34f, Pits(u, v, 30, 5));
                h[i] = 0.55f * g[i] + 0.16f * b[i] + 0.55f * pit[i];
            }
        });
        Normalise(r); Normalise(g); Normalise(b);
        var noise = new byte[S * S * 4];
        var relief = new byte[S * S * 4];
        Parallel.For(0, S, y =>
        {
            int yu = (y + S - 1) % S * S, yd = (y + 1) % S * S;
            for (int x = 0; x < S; x++)
            {
                int i = y * S + x, xl = (x + S - 1) % S, xr = (x + 1) % S;
                noise[i * 4] = (byte)(r[i] * 255f);
                noise[i * 4 + 1] = (byte)(g[i] * 255f);
                noise[i * 4 + 2] = (byte)(b[i] * 255f);
                noise[i * 4 + 3] = (byte)(pit[i] * 255f);
                float dx = (h[y * S + xr] - h[y * S + xl]) * 1.8f, dy = (h[yd + x] - h[yu + x]) * 1.8f;
                relief[i * 4] = (byte)(Mathf.Clamp(0.5f + 0.5f * dx, 0f, 1f) * 255f);
                relief[i * 4 + 1] = (byte)(Mathf.Clamp(0.5f + 0.5f * dy, 0f, 1f) * 255f);
                relief[i * 4 + 2] = (byte)(pit[i] * 255f);
                relief[i * 4 + 3] = 255;
            }
        });
        return (noise, relief);
    }

    private static ImageTexture Upload(byte[] data)
    {
        using Image img = Image.CreateFromData(S, S, false, Image.Format.Rgba8, data);
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }
}
