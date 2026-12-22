using System;
using System.Runtime.CompilerServices;

namespace Nightglass.SoundSynthesis;

// Inside the namespace so that game types called Bone, Glass, Room... can never shadow the helpers.
using static Nightglass.SoundSynthesis.Dsp;

/// <summary>Interface sounds, medical care, training pad, water drops.</summary>
internal static class SynthUi
{
    private static void Tick(float[] b, Rng r, float t, float g, float f, float tau)
    {
        Noise(b, r, t, .00006f, .0006f, g * .35f, Filt.Bp, 5200f, 0f, 0f, .8f);
        Ring(b, r, t, g, f, Glass, tau, .75f, .6f, .006f, .10f, .3f);
    }

    public static float[] UiMove(Rng r, int v)
    {
        float[] b = Buf(.14f);
        float k = 1f + .035f * (v - 1);
        Tick(b, r, .001f, .8f, 2350f * k, .012f);
        Tone(b, .001f, 1174f * k, .0008f, .014f, .35f, .1f, 0f);
        return b;
    }

    public static float[] UiAdjust(Rng r, int v)
    {
        float[] b = Buf(.1f);
        float k = 1f + .03f * (v - 1);
        Tick(b, r, .001f, .7f, 3300f * k, .007f);
        Tone(b, .001f, 1760f * k, .0006f, .008f, .4f, 0f, 0f);
        return b;
    }

    public static float[] UiSelect(Rng r, int v)
    {
        float[] b = Buf(.7f);
        Tick(b, r, .001f, .30f, 2093f, .022f);
        Tone(b, .001f, 392.0f, .003f, .085f, .55f, .28f, .08f);
        Tone(b, .055f, 587.33f, .004f, .125f, .60f, .24f, .06f);
        Tone(b, .055f, 196.0f, .006f, .080f, .28f, .3f, .1f);
        Room(b, r, .16f, .7f, .6f, 4200f, 260f);
        return b;
    }

    public static float[] UiBack(Rng r, int v)
    {
        float[] b = Buf(.55f);
        Tick(b, r, .001f, .20f, 1568f, .016f);
        Tone(b, .001f, 440f, .003f, .055f, .50f, .22f, .06f);
        Tone(b, .050f, 293.66f, .004f, .090f, .60f, .24f, .06f);
        Room(b, r, .14f, .6f, .6f, 3400f, 220f);
        return b;
    }

    public static float[] UiDenied(Rng r, int v)
    {
        float[] b = Buf(.42f);
        for (int i = 0; i < 2; i++)
        {
            float t = .001f + i * .105f, k = i == 0 ? 1f : .92f;
            Thump(b, t, 236f * k, 176f * k, .012f, .0018f, .034f, .9f, 2.2f);
            Thump(b, t, 354f * k, 262f * k, .012f, .0018f, .020f, .28f, 1.5f);
            Noise(b, r, t, .0004f, .006f, .28f, Filt.Lp, 1500f, 500f, .01f, .8f);
        }
        Filter(b, Filt.Lp, 1900f);
        Room(b, r, .07f, .35f, .4f, 1800f, 120f);
        return b;
    }

    public static float[] UiEquip(Rng r, int v)
    {
        float[] b = Buf(.75f);
        Noise(b, r, .001f, .0001f, .0028f, .45f, Filt.Bp, 3000f, 0f, 0f, .8f);
        Ring(b, r, .001f, .5f, 1480f, Steel, .008f, .3f, .5f, .03f, .3f);
        Thump(b, .001f, 330f, 190f, .008f, .0004f, .016f, .6f, 1.3f);
        Ring(b, r, .062f, .7f, 1890f, Steel, .010f, .25f, .5f, .03f, .3f);
        Noise(b, r, .062f, .0001f, .0025f, .45f, Filt.Hp, 2600f);
        Thump(b, .062f, 380f, 215f, .008f, .0004f, .018f, .7f, 1.3f);
        Tone(b, .070f, 293.66f, .006f, .13f, .30f, .28f, .1f);
        Tone(b, .070f, 440f, .006f, .15f, .26f, .22f, .06f);
        Room(b, r, .14f, .7f, .6f, 4200f, 200f);
        return b;
    }

    public static float[] ShopOpen(Rng r, int v)
    {
        float[] b = Buf(1.7f);
        // Latch, roller shutter running up on its slats, end stop, then the counter lights chime in.
        Noise(b, r, .001f, .0001f, .003f, .5f, Filt.Hp, 2100f);
        Ring(b, r, .001f, .6f, 1350f, Steel, .010f, .3f, .5f, .03f, .3f);
        Thump(b, .001f, 260f, 150f, .010f, .0004f, .020f, .7f, 1.4f);
        float t = .075f, gap = .040f;
        for (int i = 0; i < 17 && t < .60f; i++)
        {
            float g = r.R(.24f, .40f) * (i < 3 ? .6f + .13f * i : 1f), f = 720f * (1f + .018f * i);
            Ring(b, r, t, g, f * r.V(.03f), Plate, .013f, .35f, .5f, .04f, .5f);
            Noise(b, r, t, .0004f, .006f, g * .6f, Filt.Bp, 1900f, 1200f, .01f, .8f);
            Thump(b, t, 185f, 130f, .008f, .0008f, .012f, g * .8f);
            t += gap * r.V(.08f);
            gap = MathF.Max(.024f, gap * .955f);
        }
        Whoosh(b, r, .06f, .56f, .30f, 620f, 1150f, 1500f, .7f, .8f, .8f, .7f, .10f, .8f, 90f);
        Ring(b, r, .625f, .65f, 540f, Plate, .035f, .4f, .5f, .03f, .5f);
        Thump(b, .625f, 180f, 92f, .014f, .0008f, .036f, 1f, 1.6f);
        Noise(b, r, .625f, .0002f, .007f, .55f, Filt.Lp, 3600f, 900f, .01f, .8f);
        Tone(b, .67f, 293.66f, .018f, .24f, .22f, .3f, .1f);
        Tone(b, .74f, 440f, .014f, .24f, .20f, .22f, .06f);
        Tone(b, .81f, 587.33f, .012f, .27f, .17f, .18f, .05f);
        Room(b, r, .20f, .9f, .8f, 3600f, 160f);
        return b;
    }

    public static float[] Care(Rng r, int v)
    {
        float[] b = Buf(1.75f);
        // Injector: click, pressurised hiss with a soft release, then two warm notes.
        Noise(b, r, .001f, .0001f, .0018f, .5f, Filt.Hp, 2600f);
        Ring(b, r, .001f, .5f, 1900f, Steel, .006f, .3f, .5f, .03f, .25f);
        Thump(b, .001f, 340f, 210f, .008f, .0005f, .013f, .5f);
        Noise(b, r, .016f, .012f, .070f, .52f, Filt.Bp, 6600f, 3700f, .10f, .8f, .07f);
        Noise(b, r, .016f, .010f, .055f, .20f, Filt.Bp, 2300f, 1500f, .10f, 1.1f, .07f);
        Noise(b, r, .235f, .0003f, .007f, .20f, Filt.Bp, 1900f, 1100f, .01f, .9f);
        const float a = .275f, c = .425f;
        Tone(b, a, 523.25f, .008f, .25f, .42f, .16f, .05f);
        Tone(b, a, 261.63f, .014f, .22f, .16f, .2f, .05f);
        Tone(b, c, 783.99f, .008f, .34f, .40f, .13f, .04f);
        Tone(b, c, 392.00f, .014f, .30f, .16f, .2f, .05f);
        Ring(b, r, a, .05f, 2093f, Glass, .10f, .8f, .6f, .004f, .4f);
        Ring(b, r, c, .05f, 3136f, Glass, .12f, .8f, .6f, .004f, .4f);
        Room(b, r, .24f, 1.2f, .9f, 4200f, 260f);
        return b;
    }

    public static float[] PadMove(Rng r, int v)
    {
        float d = r.R(.30f, .38f);
        float[] b = Buf(d + .25f);
        // Geared servo: two slightly rough harmonic stacks, teeth noise, and a pneumatic sigh at the end.
        float ph = 0f, a = 0f;
        Svf lp = default, bp = default;
        var wob = new Drift(35f, Fs / 16f);
        int n = (int)(d * Fs);
        float f = 180f;
        for (int i = 0; i < n; i++)
        {
            if ((i & 15) == 0)
            {
                float u = (float)i / n;
                f = 172f + 150f * MathF.Min(1f, u * 4f) - 60f * MathF.Max(0f, u - .75f) * 4f;
                f *= 1f + .012f * wob.Next(r);
                a = MathF.Min(1f, u * 14f) * MathF.Min(1f, (1f - u) * 9f);
                lp.Set(f * 6f, 1.1f);
                bp.Set(f * 13.2f, 3f);
            }
            ph += f / Fs;
            ph -= (int)ph;
            float saw = 2f * ph - 1f;
            b[i] += (lp.Tick(saw, Filt.Lp) * .16f + bp.Tick(r.Bi() * (.4f + ph), Filt.Bp) * .55f) * a;
        }
        Click(b, r, .001f, .30f);
        Noise(b, r, d * .82f, .010f, .036f, .5f, Filt.Bp, 5600f, 2900f, .06f, .7f, .03f);
        Click(b, r, d * .985f, .42f);
        Room(b, r, .10f, .45f, .5f, 4000f);
        return b;
    }

    private static void Click(float[] b, Rng r, float t, float g)
    {
        Noise(b, r, t, .0001f, .0014f, g * .7f, Filt.Bp, 2700f, 0f, 0f, .8f);
        Ring(b, r, t, g, 1150f, Steel, .007f, .4f, .5f, .04f, .3f);
        Thump(b, t, 290f, 190f, .008f, .0004f, .012f, g);
    }

    public static float[] PadHit(Rng r, int v)
    {
        float[] b = Buf(.62f);
        float k = r.V(.06f);
        Thump(b, .0008f, 165f * k, 74f * k, .016f, .0008f, .036f, .45f, 1.9f);
        Noise(b, r, .0008f, .0005f, .020f, 1.05f, Filt.Bp, 780f, 340f, .016f, .7f);
        Noise(b, r, .0008f, .0002f, .006f, .4f, Filt.Bp, 1300f, 800f, .01f, .8f);
        Sat(b, 1.7f);
        // Contact buzz: narrow 100 Hz current pulses with sparks between them.
        float ph = 0f, spark = 1f;
        Svf hp = default, bp = default;
        hp.Set(1100f, .8f);
        bp.Set(2700f, 1.6f);
        int o = (int)(.012f * Fs), n = Math.Min(b.Length - o, (int)(.30f * Fs));
        for (int i = 0; i < n; i++)
        {
            float u = (float)i / n;
            ph += 100f / Fs;
            if (ph >= 1f) { ph -= 1f; spark = r.R(.35f, 1f); }
            float pulse = MathF.Exp(-ph * 13f) * spark, e = MathF.Min(1f, u * 30f) * MathF.Exp(-u * 4.2f) * (1f - u);
            float x = hp.Tick(pulse, Filt.Hp) * .45f + bp.Tick(r.Bi() * pulse, Filt.Bp) * 1.1f + MathF.Sin(4f * MathF.PI * ph) * .05f;
            b[o + i] += x * e * 2.7f;
        }
        Room(b, r, .08f, .45f, .5f, 3600f);
        return b;
    }

    public static float[] Drip(Rng r, int v)
    {
        float[] b = Buf(1.1f);
        float f = r.R(720f, 1250f), t = .002f;
        Noise(b, r, t, .0001f, .0009f, .22f, Filt.Bp, 4200f, 0f, 0f, 1f);
        Thump(b, t + .004f, f, f * r.R(1.7f, 2.2f), .020f, .0014f, .0165f, 1f);
        if (r.U() < .7f) Thump(b, t + r.R(.040f, .075f), f * 1.45f, f * 2.6f, .012f, .001f, .009f, .34f);
        Thump(b, t + .003f, f * .52f, f * .60f, .02f, .002f, .010f, .25f);
        Room(b, r, .42f, 1.35f, 1.1f, 4600f, 260f);
        return b;
    }
}

/// <summary>
/// Seamless stereo beds, built one channel at a time. Tonal parts use whole cycles per loop, noise is cross-faded
/// into itself, one-shot events wrap around the seam, and the reverb runs over the loop twice.
/// </summary>
internal static class SynthLoops
{
    public const int HallSeconds = 14, LabSeconds = 12, MenuSeconds = 16;
    private const MethodImplOptions Hot = MethodImplOptions.AggressiveOptimization;

    /// <summary>Slow periodic modulation: up to two sines with a whole number of cycles per loop.</summary>
    private struct Lfo
    {
        public int K1, K2;
        public float D1, D2, P1, P2;
        public Lfo(int k1, float d1, float p1, int k2 = 0, float d2 = 0f, float p2 = 0f) { K1 = k1; D1 = d1; P1 = p1; K2 = k2; D2 = d2; P2 = p2; }
        public readonly float At(float u) => 1f + D1 * MathF.Sin(2f * MathF.PI * (K1 * u + P1)) + D2 * MathF.Sin(2f * MathF.PI * (K2 * u + P2));
    }

    [MethodImpl(Hot)]
    private static void NoiseBed(float[] dst, Rng r, float gain, Filt type, float f, float q, bool twoStage, float brown, Lfo amp, Lfo cut)
    {
        int n = dst.Length, x = (int)(1.2f * Fs), pre = 4096;
        float[] t = new float[n + x];
        Svf s1 = default, s2 = default;
        float bw = type == Filt.Lp ? 1.1f * f : type == Filt.Bp ? 1.57f * f / q : Fs * .5f - f;
        gain *= .65f * MathF.Min(30f, MathF.Sqrt(Fs * .5f / MathF.Max(20f, bw)));
        float br = 0f;
        for (int i = -pre; i < n + x; i++)
        {
            if ((i & 63) == 0)
            {
                float c = f * cut.At((float)i / n);
                s1.Set(c, q);
                if (twoStage) s2.Set(c, q);
            }
            float w = r.Bi();
            br += .02f * (w - br);
            w = w * (1f - brown) + br * brown * 7f;
            float y = s1.Tick(w, type);
            if (twoStage) y = s2.Tick(y, type);
            if (i >= 0) t[i] = y;
        }
        float a = 0f, da = 0f;
        for (int i = 0; i < n; i++)
        {
            if ((i & 63) == 0)
            {
                float g0 = amp.At((float)i / n), g1 = amp.At((i + 64f) / n);
                a = g0 * gain;
                da = (g1 - g0) * gain / 64f;
            }
            float y = t[i];
            if (i < x)
            {
                float u = (float)i / x * MathF.PI * .5f;
                y = y * MathF.Sin(u) + t[n + i] * MathF.Cos(u);
            }
            dst[i] += y * a;
            a += da;
        }
    }

    /// <summary>Sine partial locked to the loop length, with a periodic swell.</summary>
    [MethodImpl(Hot)]
    private static void Partial(float[] dst, float hz, float gain, float phase, Lfo amp)
    {
        int n = dst.Length;
        double cycles = Math.Round((double)hz * n / Fs), w = 2.0 * Math.PI * cycles / n;
        double c = Math.Cos(w), s = Math.Sin(w), re = Math.Cos(2.0 * Math.PI * phase), im = Math.Sin(2.0 * Math.PI * phase);
        float a = 0f, da = 0f;
        for (int i = 0; i < n; i++)
        {
            if ((i & 63) == 0)
            {
                float g0 = amp.At((float)i / n), g1 = amp.At((i + 64f) / n);
                a = g0 * gain;
                da = (g1 - g0) * gain / 64f;
            }
            dst[i] += (float)im * a;
            a += da;
            double t = re * c - im * s;
            im = re * s + im * c;
            re = t;
        }
    }

    /// <summary>Adds a linear event buffer to the loop, folding whatever runs past the end back to the start.</summary>
    private static void Fold(float[] dst, float[] ev, float gain)
    {
        for (int i = 0; i < ev.Length; i++) dst[i % dst.Length] += ev[i] * gain;
    }

    /// <summary>Loaded metal giving way: stick-slip pulses into fixed plate resonances that bend slightly.</summary>
    private static void Creak(float[] b, Rng r, float t0, float dur, float f, float gain)
    {
        float t = 0f, bend = r.R(-.10f, .12f);
        while (t < dur)
        {
            float u = t / dur, e = MathF.Sin(MathF.PI * MathF.Pow(u, .7f));
            Ring(b, r, t0 + t, gain * e * r.R(.5f, 1f), f * (1f + bend * u), Plate, .055f, .75f, .6f, .004f, .7f, .25f);
            t += 1f / (15f + 46f * e) * r.V(.22f);
        }
    }

    public static float[] Hall(Rng r, int ch)
    {
        float[] b = new float[HallSeconds * Fs];
        float p = ch * .37f;
        // Ventilation: heavy low rumble, duct body, thin airflow.
        NoiseBed(b, r, .048f, Filt.Lp, 105f, .8f, true, .85f, new Lfo(2, .16f, p, 5, .09f, .3f + p), new Lfo(1, .12f, .2f));
        NoiseBed(b, r, .072f, Filt.Bp, 225f, 1.1f, false, .6f, new Lfo(3, .20f, .6f + p, 7, .08f, p), new Lfo(2, .15f, .5f));
        NoiseBed(b, r, .034f, Filt.Bp, 780f, .6f, false, .3f, new Lfo(2, .25f, .1f + p, 5, .12f, .7f), new Lfo(1, .22f, p));
        NoiseBed(b, r, .0060f, Filt.Hp, 3200f, .7f, false, 0f, new Lfo(1, .22f, .4f + p), new Lfo(0, 0f, 0f));
        // Fan blades and transformer hum of the lights.
        Partial(b, 47.5f, .012f, .1f + p, new Lfo(3, .30f, p, 4, .2f, .3f));
        Partial(b, 71.3f, .011f, .4f + p, new Lfo(2, .35f, .4f + p));
        float[] hum = { .0150f, .0080f, .0030f, .0036f, .0011f, .0014f };
        for (int i = 0; i < hum.Length; i++) Partial(b, 100f * (i + 1), hum[i], .13f * i, new Lfo(1 + i % 3, .14f, p + .2f * i));
        Partial(b, 2915f, .00055f, 0f, new Lfo(2, .5f, .2f + p));

        // Distant structure noises, identical timing in both ears but different distance.
        var e = new Rng(9100);
        float[] ev = Buf(HallSeconds + 3f);
        float side = ch == 0 ? 1f : -1f;
        float Pan(float x) => .75f + .25f * side * x;
        Creak(ev, e, 2.10f, .85f, 306f, .34f * Pan(.8f));
        Creak(ev, e, 9.35f, .60f, 418f, .22f * Pan(-.9f));
        Creak(ev, e, 12.90f, 1.15f, 243f, .25f * Pan(-.3f));
        Ring(ev, e, 5.72f + (ch == 0 ? 0f : .0005f), .30f * Pan(-.7f), 178f, Plate, .32f, .8f, .7f, .01f, 1.6f, .3f);
        Thump(ev, 5.72f, 88f, 52f, .03f, .004f, .11f, .30f * Pan(-.7f));
        Ring(ev, e, 11.06f, .15f * Pan(.9f), 392f, Plate, .20f, .8f, .7f, .01f, 1.2f, .3f);
        Thump(ev, 7.88f, 900f, 1650f, .018f, .0014f, .015f, .10f * Pan(.5f));
        float[] wet = new float[b.Length];
        Fold(wet, ev, 1f);
        Filter(wet, Filt.Lp, 1500f, .6f);
        Room(wet, new Rng(9200 + ch), .62f, 3.0f, 1.9f, 1500f, 90f, .22f, true);
        Add(b, wet, .85f);
        return b;
    }

    public static float[] Lab(Rng r, int ch)
    {
        float[] b = new float[LabSeconds * Fs];
        float p = ch * .41f;
        NoiseBed(b, r, .030f, Filt.Lp, 140f, .8f, true, .7f, new Lfo(2, .10f, p), new Lfo(1, .06f, .3f));
        NoiseBed(b, r, .046f, Filt.Bp, 620f, .55f, false, .3f, new Lfo(1, .12f, .3f + p, 4, .06f, p), new Lfo(1, .10f, .1f));
        NoiseBed(b, r, .0165f, Filt.Bp, 2300f, .6f, false, 0f, new Lfo(2, .14f, .6f + p), new Lfo(1, .08f, .6f));
        float[] hum = { .026f, .019f, .0070f, .0095f, .0026f, .0040f, .0014f, .0020f };
        for (int i = 0; i < hum.Length; i++) Partial(b, 100f * (i + 1), hum[i], .17f * i, new Lfo(1 + i % 4, .08f, p + .3f * i));
        Partial(b, 50f, .010f, .3f, new Lfo(1, .1f, p));
        Partial(b, 333.4f, .0046f, .2f + p, new Lfo(2, .3f, p));          // server fan
        Partial(b, 335.1f, .0036f, .6f + p, new Lfo(3, .3f, .5f + p));
        Buzz(b, r, .030f, new Lfo(3, .45f, .2f + p, 7, .25f, .8f));
        return b;
    }

    /// <summary>Soft electrical buzz: 100 Hz current pulses, band-limited, each slightly different.</summary>
    [MethodImpl(Hot)]
    private static void Buzz(float[] dst, Rng r, float gain, Lfo amp)
    {
        int n = dst.Length, period = Fs / 100, count = n / period;
        float[] lvl = new float[count];
        for (int i = 0; i < count; i++) lvl[i] = r.R(.72f, 1f);
        Svf hp = default, bp = default;
        hp.Set(1300f, .7f);
        bp.Set(3300f, .9f);
        for (int i = -2 * period; i < n; i++)
        {
            int w = i < 0 ? i + n : i, k = w / period;
            float ph = (float)(w - k * period) / period, x = MathF.Exp(-ph * 22f) * lvl[Math.Min(k, count - 1)];
            float y = bp.Tick(hp.Tick(x, Filt.Hp), Filt.Bp);
            if (i >= 0) dst[i] += y * gain * amp.At((float)i / n);
        }
    }

    public static float[] Menu(Rng r, int ch)
    {
        int n = MenuSeconds * Fs;
        float[] b = new float[n];
        float p = ch * .5f;
        // Dark open voicing (D - A - D - F - A - E) of detuned band-limited saws behind slowly breathing filters.
        SawVoice(b, 36.71f, ch, .17f, 230f, .9f, new Lfo(1, .20f, p), new Lfo(1, .30f, .10f + p * .3f, 3, .10f, .4f));
        SawVoice(b, 73.42f, ch, .19f, 380f, 1.1f, new Lfo(2, .28f, .3f + p), new Lfo(1, .38f, .45f + p * .3f, 2, .15f, .1f));
        SawVoice(b, 110.0f, ch, .16f, 470f, 1.1f, new Lfo(1, .45f, .6f + p * .5f), new Lfo(2, .35f, .70f, 3, .12f, .2f));
        SawVoice(b, 174.61f, ch, .100f, 580f, 1f, new Lfo(1, .75f, .15f + p * .4f), new Lfo(1, .35f, .25f));
        SawVoice(b, 220.0f, ch, .070f, 680f, 1f, new Lfo(2, .70f, .55f + p * .4f), new Lfo(1, .30f, .85f));
        SawVoice(b, 329.63f, ch, .034f, 820f, 1f, new Lfo(1, .95f, .75f + p * .3f), new Lfo(1, .25f, .35f));
        Partial(b, 36.71f, .055f, .0f, new Lfo(1, .15f, .2f));
        NoiseBed(b, r, .040f, Filt.Bp, 420f, .7f, false, .4f, new Lfo(1, .45f, .3f + p, 2, .2f, .6f), new Lfo(1, .45f, .3f));

        // Glass: slow beating high partials plus a few struck shards far away in a large space.
        float[] sh = new float[n];
        float[] hz = { 880f, 1318.5f, 1760f, 2349.3f, 2637f, 3520f }, lv = { .0052f, .0044f, .0030f, .0021f, .0017f, .0009f };
        for (int i = 0; i < hz.Length; i++)
            Partial(sh, hz[i] * (1f + (ch == 0 ? .00035f : -.00035f)), lv[i], .21f * i + p, new Lfo(1 + i % 3, .62f, .29f * i + p * .6f, 4 + i % 2, .30f, .17f * i));
        var e = new Rng(9300);
        float[] ev = Buf(MenuSeconds + 2f);
        float[] note = { 1174.7f, 1760f, 1396.9f, 2349.3f, 880f, 1318.5f };
        for (int i = 0; i < note.Length; i++)
        {
            float pan = e.Bi(), g = .055f * (.75f + .25f * (ch == 0 ? pan : -pan));
            Ring(ev, e, .9f + i * 2.55f + e.R(-.5f, .5f), g, note[i], Glass, .34f, 1.1f, .7f, .002f, .8f, .2f);
        }
        Fold(sh, ev, 1f);
        Room(sh, new Rng(9400 + ch), .9f, 4.2f, 2.1f, 3200f, 300f, .35f, true);
        Add(b, sh, .85f);
        Sat(b, 1.05f);
        return b;
    }

    /// <summary>Three detuned polyBLEP saws through a resonant low-pass; every rate is a multiple of 1/loop.</summary>
    [MethodImpl(Hot)]
    private static void SawVoice(float[] dst, float hz, int ch, float gain, float cutoff, float q, Lfo amp, Lfo cut)
    {
        int n = dst.Length;
        double loop = (double)n / Fs, step = 1.0 / loop;
        double bas = Math.Round(hz * loop) * step;
        int spread = Math.Max(1, (int)Math.Round(hz * .0022 * loop));
        float d0 = (float)(bas / Fs), d1 = (float)((bas + spread * step) / Fs), d2 = (float)((bas - (spread + ch) * step) / Fs);
        double p0 = .11 + .31 * ch, p1 = .47 + .23 * ch, p2 = .83 - .37 * ch;
        double i0 = bas / Fs, i1 = (bas + spread * step) / Fs, i2 = (bas - (spread + ch) * step) / Fs;
        const int Pre = 22050;
        p0 -= Pre * i0; p1 -= Pre * i1; p2 -= Pre * i2;
        p0 -= Math.Floor(p0); p1 -= Math.Floor(p1); p2 -= Math.Floor(p2);
        Svf f1 = default, f2 = default;
        float a = 0f, da = 0f;
        for (int i = -Pre; i < n; i++)
        {
            if ((i & 63) == 0)
            {
                float u = (float)i / n, c = cutoff * cut.At(u), g0 = amp.At(u), g1 = amp.At((i + 64f) / n);
                f1.Set(c, q);
                f2.Set(c * 1.3f, .6f);
                a = g0 * gain * .34f;
                da = (g1 - g0) * gain * .34f / 64f;
            }
            float x = Blep((float)p0, d0) + Blep((float)p1, d1) + Blep((float)p2, d2);
            p0 += i0; if (p0 >= 1.0) p0 -= 1.0;
            p1 += i1; if (p1 >= 1.0) p1 -= 1.0;
            p2 += i2; if (p2 >= 1.0) p2 -= 1.0;
            float y = f2.Tick(f1.Tick(x, Filt.Lp), Filt.Lp);
            if (i >= 0) dst[i] += y * a;
            a += da;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Blep(float p, float d)
    {
        float s = 2f * p - 1f;
        if (p < d) { float t = p / d; s -= t + t - t * t - 1f; }
        else if (p > 1f - d) { float t = (p - 1f) / d; s -= t * t + t + t + 1f; }
        return s;
    }
}
