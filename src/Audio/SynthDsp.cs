using System;
using System.Runtime.CompilerServices;

namespace Nightglass.SoundSynthesis;

internal enum Filt { Lp, Bp, Hp }

/// <summary>Small deterministic generator (xorshift32), used for noise and for all variation.</summary>
internal sealed class Rng
{
    private uint _s;

    public Rng(int seed)
    {
        uint z = unchecked((uint)seed * 0x9E3779B9u + 0x7F4A7C15u);
        z = unchecked((z ^ (z >> 16)) * 0x85EBCA6Bu);
        z = unchecked((z ^ (z >> 13)) * 0xC2B2AE35u);
        z ^= z >> 16;
        _s = z == 0 ? 0x1234567u : z;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private uint Step()
    {
        uint x = _s;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _s = x;
        return x;
    }

    /// <summary>Uniform 0..1.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float U() => (Step() >> 8) * (1f / 16777216f);

    /// <summary>Uniform -1..1 (white noise).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Bi() => (int)Step() * (1f / 2147483648f);

    public float R(float a, float b) => a + (b - a) * U();

    /// <summary>Random factor 1 +- pct.</summary>
    public float V(float pct) => 1f + pct * Bi();

    public int I(int a, int bExclusive) => a + (int)(Step() % (uint)(bExclusive - a));

    /// <summary>Exponentially distributed waiting time for a Poisson process.</summary>
    public float Wait(float rate) => -MathF.Log(1f - U() * 0.99999f) / rate;
}

/// <summary>Zero-delay state variable filter; stable under fast cutoff sweeps.</summary>
internal struct Svf
{
    private float _ic1, _ic2, _k, _a1, _a2, _a3;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Set(float f, float q)
    {
        f = Math.Clamp(f, 10f, 19800f);
        float g = MathF.Tan(MathF.PI * f / Dsp.Fs);
        _k = 1f / q;
        _a1 = 1f / (1f + g * (g + _k));
        _a2 = g * _a1;
        _a3 = g * _a2;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Tick(float x, Filt type)
    {
        float v3 = x - _ic2;
        float v1 = _a1 * _ic1 + _a2 * v3;
        float v2 = _ic2 + _a2 * _ic1 + _a3 * v3;
        _ic1 = 2f * v1 - _ic1;
        _ic2 = 2f * v2 - _ic2;
        return type == Filt.Lp ? v2 : type == Filt.Bp ? _k * v1 : x - _k * v1 - v2;
    }
}

/// <summary>Klatt style formant resonator (unity gain at DC), meant to be cascaded.</summary>
internal struct Formant
{
    private float _a, _b, _c, _y1, _y2;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Set(float f, float bw)
    {
        float r = MathF.Exp(-MathF.PI * bw / Dsp.Fs);
        _c = -r * r;
        _b = 2f * r * MathF.Cos(2f * MathF.PI * f / Dsp.Fs);
        _a = 1f - _b - _c;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Tick(float x)
    {
        float y = _a * x + _b * _y1 + _c * _y2;
        _y2 = _y1;
        _y1 = y;
        return y;
    }
}

/// <summary>Band-limited random control signal with roughly unit variance.</summary>
internal struct Drift
{
    private readonly float _c, _n;
    private float _y1, _y2;

    public Drift(float hz, float updateRate)
    {
        _c = 1f - MathF.Exp(-2f * MathF.PI * hz / updateRate);
        _n = MathF.Sqrt(3f * 4f / MathF.Max(1e-5f, _c));
        _y1 = _y2 = 0f;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Next(Rng r)
    {
        _y1 += _c * (r.Bi() * _n - _y1);
        _y2 += _c * (_y1 - _y2);
        return _y2;
    }
}

/// <summary>Layer primitives. Every function adds its layer to the buffer it is given.</summary>
internal static class Dsp
{
    public const int Fs = 44100;
    private const MethodImplOptions Hot = MethodImplOptions.AggressiveOptimization;

    // Partial ratios of typical bodies.
    public static readonly float[] Plate = { 1f, 1.41f, 1.93f, 2.34f, 2.83f, 3.46f, 4.11f, 4.95f, 5.73f, 6.62f };
    public static readonly float[] Steel = { 1f, 1.34f, 1.72f, 2.21f, 2.78f, 3.31f, 4.24f, 5.43f, 6.91f };
    public static readonly float[] Brass = { 1f, 1.58f, 2.24f, 2.92f, 3.71f, 4.63f };
    public static readonly float[] Bone = { 1f, 1.62f, 2.33f, 3.27f, 4.48f, 6.1f };
    public static readonly float[] Glass = { 1f, 2.32f, 4.25f, 6.63f };
    public static readonly float[] Bar = { 1f, 2.756f, 5.404f, 8.933f };

    public static float[] Buf(float seconds) => new float[Math.Max(64, (int)(seconds * Fs))];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Tanh(float x)
    {
        if (x >= 3f) return 1f;
        if (x <= -3f) return -1f;
        float s = x * x;
        return x * (27f + s) / (27f + 9f * s);
    }

    /// <summary>Smooth interpolation through evenly spaced breakpoints, u = 0..1.</summary>
    public static float Curve(float[] p, float u)
    {
        if (p.Length == 1) return p[0];
        float x = Math.Clamp(u, 0f, 1f) * (p.Length - 1);
        int i = Math.Min((int)x, p.Length - 2);
        float f = x - i;
        f = f * f * (3f - 2f * f);
        return p[i] + (p[i + 1] - p[i]) * f;
    }

    /// <summary>Filtered noise burst: linear attack, optional hold, exponential decay, exponential cutoff sweep f0 -> f1.</summary>
    [MethodImpl(Hot)]
    public static void Noise(float[] b, Rng r, float t0, float att, float tau, float gain, Filt type,
        float f0, float f1 = 0f, float sweep = 0f, float q = .707f, float hold = 0f, int stages = 1)
    {
        int start = (int)(t0 * Fs);
        int n = Math.Min(b.Length - start, (int)((att + hold + tau * 7.5f) * Fs));
        if (n <= 0 || start < 0) return;
        if (f1 <= 0f || sweep <= 0f) f1 = f0;
        float bw = type == Filt.Lp ? 1.1f * f0 : type == Filt.Bp ? 1.57f * f0 / q : Fs * .5f - f0;
        gain *= .65f * MathF.Min(16f, MathF.Sqrt(Fs * .5f / MathF.Max(40f, bw)));
        if (stages == 2) gain *= 1.2f;

        Svf s1 = default, s2 = default;
        int na = Math.Max(1, (int)(att * Fs)), nh = na + (int)(hold * Fs);
        float ai = 1f / na, env = 0f, dec = MathF.Exp(-1f / (tau * Fs));
        float fd = f0 - f1, fk = sweep > 0f ? MathF.Exp(-16f / (sweep * Fs)) : 1f;
        for (int i = 0; i < n; i++)
        {
            if ((i & 15) == 0)
            {
                s1.Set(f1 + fd, q);
                if (stages == 2) s2.Set(f1 + fd, q);
                fd *= fk;
            }
            env = i < na ? (i + 1) * ai : i < nh ? 1f : env * dec;
            float x = s1.Tick(r.Bi(), type);
            if (stages == 2) x = s2.Tick(x, type);
            b[start + i] += x * env * gain;
        }
    }

    /// <summary>Air movement: band-passed noise whose centre glides fa -> fm -> fb under a bell shaped envelope.</summary>
    [MethodImpl(Hot)]
    public static void Whoosh(float[] b, Rng r, float t0, float dur, float gain, float fa, float fm, float fb,
        float peak = .45f, float q = 1.1f, float attPow = 2f, float relPow = 2f, float airy = 0f, float rough = 0f, float roughHz = 60f)
    {
        int start = (int)(t0 * Fs);
        int n = Math.Min(b.Length - start, (int)(dur * Fs));
        if (n <= 0 || start < 0) return;
        Svf s1 = default, s2 = default, sh = default;
        sh.Set(5200f, .7f);
        var turb = new Drift(roughHz, Fs / 16f);
        float g = 0f, gs = 0f, inv = 1f / (dur * Fs), upk = 1f / peak, dnk = 1f / (1f - peak);
        float l1 = MathF.Log(fm / fa), l2 = MathF.Log(fb / fm), air = 0f, airs = 0f;
        for (int i = 0; i < n; i++)
        {
            if ((i & 15) == 0)
            {
                float u = i * inv, e, f;
                if (u < peak) { e = MathF.Pow(u * upk, attPow); f = fa * MathF.Exp(l1 * u * upk); }
                else { e = MathF.Pow(MathF.Max(0f, (1f - u) * dnk), relPow); f = fm * MathF.Exp(l2 * (u - peak) * dnk); }
                s1.Set(f, q);
                s2.Set(f * 1.12f, q);
                if (rough > 0f) e *= Math.Clamp(1f + rough * turb.Next(r), 0f, 2.5f);
                g = e * gain * .8f * MathF.Sqrt(Fs * .5f * q / (1.57f * f));
                air = e * e * airy * gain * .5f;
            }
            gs += .06f * (g - gs);
            airs += .06f * (air - airs);
            float w = r.Bi();
            float x = s2.Tick(s1.Tick(w, Filt.Bp), Filt.Bp) * gs;
            if (airy > 0f) x += sh.Tick(w, Filt.Hp) * airs;
            b[start + i] += x;
        }
    }

    /// <summary>Pitch-dropping sine, optionally driven into saturation (body thumps, booms, chirps).</summary>
    [MethodImpl(Hot)]
    public static void Thump(float[] b, float t0, float f0, float f1, float pitchTau, float att, float tau, float gain,
        float drive = 0f, float phase = 0f)
    {
        int start = (int)(t0 * Fs);
        int n = Math.Min(b.Length - start, (int)((att + tau * 7.5f) * Fs));
        if (n <= 0 || start < 0) return;
        int na = Math.Max(1, (int)(att * Fs));
        float env = 0f, dec = MathF.Exp(-1f / (tau * Fs)), fd = f0 - f1, fk = MathF.Exp(-1f / (pitchTau * Fs));
        float dn = drive > 0f ? 1f / Tanh(drive) : 1f, ph = phase;
        for (int i = 0; i < n; i++)
        {
            env = i < na ? .5f - .5f * MathF.Cos(MathF.PI * (i + 1) / na) : env * dec;
            float y = MathF.Sin(2f * MathF.PI * ph) * env;
            if (drive > 0f) y = Tanh(y * drive) * dn;
            b[start + i] += y * gain;
            ph += (f1 + fd) / Fs;
            if (ph >= 1f) ph -= 1f;
            fd *= fk;
        }
    }

    /// <summary>Soft bell/pad tone with a few harmonic partials that decay faster than the fundamental.</summary>
    public static void Tone(float[] b, float t0, float f, float att, float tau, float gain, float h2 = .2f, float h3 = .07f, float detune = .0015f)
    {
        Thump(b, t0, f * (1f - detune), f * (1f - detune), 1f, att, tau, gain * .5f);
        Thump(b, t0, f * (1f + detune), f * (1f + detune), 1f, att, tau, gain * .5f, 0f, .05f);
        if (h2 > 0f) Thump(b, t0, f * 2.003f, f * 2.003f, 1f, att, tau * .55f, gain * h2, 0f, .1f);
        if (h3 > 0f) Thump(b, t0, f * 3.01f, f * 3.01f, 1f, att, tau * .33f, gain * h3, 0f, .3f);
    }

    /// <summary>Modal synthesis: inharmonic damped resonators struck by a very short noise burst.</summary>
    [MethodImpl(Hot)]
    public static void Ring(float[] b, Rng r, float t0, float gain, float fBase, float[] ratios, float tau,
        float ampTilt = .4f, float tauTilt = .5f, float detune = .025f, float excMs = .3f, float ampRnd = .5f)
    {
        int start = (int)(t0 * Fs);
        if (start < 0 || start >= b.Length - 2) return;
        int en = Math.Clamp((int)(excMs * .001f * Fs * 4f), 3, 1024);
        Span<float> ex = stackalloc float[en];
        float e = 0f, env = 1f, d = MathF.Exp(-1f / (excMs * .001f * Fs));
        for (int i = 0; i < en; i++)
        {
            float x = r.Bi() * env + (i == 0 ? .8f : 0f);
            ex[i] = x;
            e += x * x;
            env *= d;
        }

        int m = ratios.Length;
        Span<float> amp = stackalloc float[m];
        float sum = 0f;
        for (int k = 0; k < m; k++)
        {
            amp[k] = MathF.Pow(ratios[k], -ampTilt) * (1f - ampRnd * r.U());
            sum += amp[k] * amp[k];
        }
        float norm = gain / MathF.Sqrt(e * sum);

        for (int k = 0; k < m; k++)
        {
            float f = fBase * ratios[k] * r.V(detune);
            if (f > 19000f) continue;
            float tk = tau * MathF.Pow(ratios[k], -tauTilt), w = 2f * MathF.PI * f / Fs;
            float rr = MathF.Exp(-1f / (tk * Fs)), c1 = 2f * rr * MathF.Cos(w), c2 = -rr * rr;
            float ig = amp[k] * norm * MathF.Sin(w), y1 = 0f, y2 = 0f;
            int n = Math.Min(b.Length - start, (int)(tk * 7f * Fs) + en), ne = Math.Min(en, n);
            for (int i = 0; i < ne; i++)
            {
                float y = ex[i] * ig + c1 * y1 + c2 * y2;
                y2 = y1;
                y1 = y;
                b[start + i] += y;
            }
            for (int i = ne; i < n; i++)
            {
                float y = c1 * y1 + c2 * y2;
                y2 = y1;
                y1 = y;
                b[start + i] += y;
            }
        }
    }

    /// <summary>Shock front: pressure jump, linear fall through zero, second jump back.</summary>
    public static void NWave(float[] b, float t0, float ms, float gain)
    {
        int start = (int)(t0 * Fs), n = Math.Max(6, (int)(ms * .001f * Fs));
        for (int i = 0; i < n + 3 && start + i < b.Length; i++)
        {
            float x = i < n ? 1f - 2f * i / (n - 1) : -.45f * (n + 3 - i) / 3f;
            if (i < 2) x *= (i + 1) / 2f;
            b[start + i] += x * gain;
        }
    }

    /// <summary>Poisson distributed grain scheduler; the rate glides exponentially from rate0 to rate1.</summary>
    public static void Cloud(Rng r, float t0, float dur, float rate0, float rate1, Action<float, float> grain)
    {
        float t = 0f, k = MathF.Log(rate1 / rate0);
        while (true)
        {
            t += r.Wait(rate0 * MathF.Exp(k * t / dur));
            if (t >= dur) return;
            grain(t0 + t, t / dur);
        }
    }

    /// <summary>Moist tissue: resonant noise grains with gliding centre mixed with tiny air bubbles.</summary>
    public static void Wet(float[] b, Rng r, float t0, float dur, float gain, float fLo, float fHi, float rate0, float rate1)
    {
        float span = fHi / fLo;
        Cloud(r, t0, dur, rate0, rate1, (t, u) =>
        {
            float f = fLo * MathF.Pow(span, r.U()), g = gain * (1f - .8f * u) * r.R(.25f, 1f), tau = r.R(.0022f, .0095f);
            if (r.U() < .4f) Thump(b, t, f, f * r.R(1.25f, 2.3f), tau, .0009f, tau * 1.2f, g * .75f);
            else Noise(b, r, t, .0009f, tau, g, Filt.Bp, f * r.R(.65f, 1.7f), f, tau, r.R(2.2f, 6.5f));
        });
    }

    /// <summary>Several sharp fractures close together.</summary>
    public static void Cracks(float[] b, Rng r, float t0, float dur, int count, float gain, float f, float tau)
    {
        for (int i = 0; i < count; i++)
        {
            float t = t0 + (i == 0 ? 0f : dur * MathF.Pow(r.U(), .8f)), g = gain * (i == 0 ? 1f : r.R(.35f, .9f)), k = r.R(.75f, 1.45f);
            Noise(b, r, t, .00004f, .0011f, g * .9f, Filt.Hp, 1500f * k);
            Ring(b, r, t, g, f * k, Bone, tau * r.V(.3f), .25f, .55f, .06f, .18f);
            Thump(b, t, 620f * k, 330f * k, .003f, .0002f, .0045f, g * .5f);
        }
    }

    /// <summary>Discrete early reflections: darker, quieter copies of what is already in the buffer.</summary>
    [MethodImpl(Hot)]
    public static void Early(float[] b, Rng r, float gain, float ms, int taps, float lpHz)
    {
        int n = b.Length;
        float[] s = new float[n];
        float c = 1f - MathF.Exp(-2f * MathF.PI * lpHz / Fs), y = 0f;
        for (int i = 0; i < n; i++)
        {
            y += c * (b[i] - y);
            s[i] = y;
        }
        for (int k = 0; k < taps; k++)
        {
            int d = Math.Max(20, (int)(ms * .001f * Fs * MathF.Pow((k + 1f) / taps, 1.25f) * r.V(.18f)));
            float g = gain * MathF.Pow(.76f, k) * ((k & 1) == 0 ? 1f : -.85f) * r.V(.2f);
            for (int i = d; i < n; i++) b[i] += s[i - d] * g;
        }
    }

    [ThreadStatic] private static float[] _fdn;

    /// <summary>Frees the calling thread's reverb memory once its share of the bank is done.</summary>
    public static void ReleaseScratch() => _fdn = null;

    private static readonly float[] LineMs = { 29.7f, 37.1f, 41.1f, 43.7f, 53.3f, 61.7f, 71.3f, 79.9f };
    private static readonly float[] DiffMs = { 4.77f, 3.59f, 12.73f, 9.31f };

    /// <summary>Diffuse room: four all-pass diffusers into an eight line feedback delay network with high damping.</summary>
    [MethodImpl(Hot)]
    public static void Room(float[] b, Rng r, float wet, float rt60, float size, float dampHz, float hpHz = 140f, float dry = 1f, bool circular = false)
    {
        const int Size = 8192, Mask = Size - 1;
        float[] m = _fdn ??= new float[Size * 12];
        Array.Clear(m);
        Span<int> len = stackalloc int[8];
        Span<int> dl = stackalloc int[4];
        Span<float> fb = stackalloc float[8];
        Span<float> lp = stackalloc float[8];
        Span<float> s = stackalloc float[8];
        lp.Clear();
        for (int k = 0; k < 8; k++)
        {
            len[k] = Math.Clamp((int)(LineMs[k] * size * r.V(.03f) * .001f * Fs), 32, Size - 1);
            fb[k] = MathF.Pow(10f, -3f * len[k] / (rt60 * Fs));
        }
        for (int k = 0; k < 4; k++) dl[k] = Math.Clamp((int)(DiffMs[k] * (.4f + .6f * size) * r.V(.04f) * .001f * Fs), 16, Size - 1);
        float dc = 1f - MathF.Exp(-2f * MathF.PI * dampHz / Fs), hc = 1f - MathF.Exp(-2f * MathF.PI * hpHz / Fs), hy = 0f;
        int n = b.Length, total = circular ? n * 2 : n;
        for (int w = 0; w < total; w++)
        {
            int i = w >= n ? w - n : w, p = w & Mask;
            float x = b[i] + 1e-16f;
            for (int k = 0; k < 4; k++)
            {
                int o = (8 + k) * Size;
                float z = m[o + ((w - dl[k]) & Mask)], g = k < 2 ? .72f : .6f;
                float v = x - g * z;
                m[o + p] = v;
                x = z + g * v;
            }
            float sum = 0f, outp = 0f;
            for (int k = 0; k < 8; k++)
            {
                lp[k] += dc * (m[k * Size + ((w - len[k]) & Mask)] - lp[k]);
                float v = lp[k] * fb[k];
                s[k] = v;
                sum += v;
                outp += (k & 1) == 0 ? v : -v;
            }
            sum *= .25f;
            for (int k = 0; k < 8; k++) m[k * Size + p] = x * ((k & 2) == 0 ? .5f : -.5f) + s[k] - sum;
            hy += hc * (outp - hy);
            if (!circular || w >= n) b[i] = b[i] * dry + (outp - hy) * wet;
        }
    }

    [MethodImpl(Hot)]
    public static void Sat(float[] b, float drive, float bias = 0f)
    {
        float k = 1f / Tanh(drive), o = Tanh(bias);
        for (int i = 0; i < b.Length; i++) b[i] = (Tanh(b[i] * drive + bias) - o) * k;
    }

    [MethodImpl(Hot)]
    public static void Filter(float[] b, Filt type, float f, float q = .707f)
    {
        Svf s = default;
        s.Set(f, q);
        for (int i = 0; i < b.Length; i++) b[i] = s.Tick(b[i], type);
    }

    /// <summary>Peaking equaliser.</summary>
    [MethodImpl(Hot)]
    public static void Eq(float[] b, float f, float q, float db)
    {
        Svf s = default;
        s.Set(f, q);
        float g = MathF.Pow(10f, db / 20f) - 1f;
        for (int i = 0; i < b.Length; i++) b[i] += g * s.Tick(b[i], Filt.Bp);
    }

    public static void Add(float[] dst, float[] src, float gain, float t0 = 0f)
    {
        int o = (int)(t0 * Fs), n = Math.Min(src.Length, dst.Length - o);
        for (int i = 0; i < n; i++) dst[o + i] += src[i] * gain;
    }

    public static float Peak(float[] b)
    {
        float p = 0f;
        for (int i = 0; i < b.Length; i++) p = MathF.Max(p, MathF.Abs(b[i]));
        return p;
    }

    public static void Scale(float[] b, float g)
    {
        for (int i = 0; i < b.Length; i++) b[i] *= g;
    }

    /// <summary>Loudest 60 ms window after a simple ear weighting; used to match variations with each other.</summary>
    [MethodImpl(Hot)]
    public static float Loudness(float[] b)
    {
        const int Win = 2646, Hop = 441, Bins = Win / Hop;
        Svf hp = default, sh = default;
        hp.Set(110f, .6f);
        sh.Set(1700f, .6f);
        int bin = 0, filled = 0;
        Span<double> acc = stackalloc double[Bins];
        acc.Clear();
        double cur = 0, best = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float x = hp.Tick(b[i], Filt.Hp);
            x += .55f * sh.Tick(x, Filt.Hp);
            cur += x * x;
            if (++filled < Hop && i != b.Length - 1) continue;
            acc[bin] = cur;
            bin = (bin + 1) % Bins;
            cur = 0;
            filled = 0;
            double s = 0;
            for (int k = 0; k < Bins; k++) s += acc[k];
            if (s > best) best = s;
        }
        return MathF.Sqrt((float)(best / Win) + 1e-12f);
    }

    /// <summary>Removes DC and infrasound, trims the silent end, and fades both ends to exactly zero.</summary>
    [MethodImpl(Hot)]
    public static float[] Finish(float[] b, float hpHz = 22f, float fadeOut = .012f, float trimDb = -62f)
    {
        Filter(b, Filt.Hp, hpHz);
        float limit = Peak(b) * MathF.Pow(10f, trimDb / 20f);
        int n = b.Length;
        while (n > 512 && MathF.Abs(b[n - 1]) < limit) n--;
        n = Math.Min(b.Length, n + (int)(fadeOut * Fs));
        float[] o = b;
        if (n < b.Length)
        {
            o = new float[n];
            Array.Copy(b, o, n);
        }
        int fi = Math.Min(24, n / 4), fo = Math.Min(n / 3, (int)(fadeOut * Fs) + 1);
        for (int i = 0; i < fi; i++) o[i] *= (float)i / fi;
        for (int i = 0; i < fo; i++)
        {
            float g = (float)i / fo;
            o[n - 1 - i] *= g * g * (3f - 2f * g);
        }
        return o;
    }
}
