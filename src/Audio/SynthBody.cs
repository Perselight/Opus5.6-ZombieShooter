using System;
using System.Runtime.CompilerServices;

namespace Nightglass.SoundSynthesis;

// Inside the namespace so that game types called Bone, Glass, Room... can never shadow the helpers.
using static Nightglass.SoundSynthesis.Dsp;

/// <summary>Everything organic: flesh, bones, footsteps, falls, voices, breathing, heart.</summary>
internal static class SynthBody
{
    // ---------------------------------------------------------------- flesh and bone

    public static float[] HitFlesh(Rng r, int v)
    {
        float[] b = Buf(.42f);
        float k = r.V(.1f);
        Thump(b, .0008f, 185f * k, 86f * k, .014f, .0006f, .032f, .55f, 1.6f);
        Noise(b, r, .0008f, .0002f, .013f, 1.15f, Filt.Bp, 1700f * k, 700f, .014f, .8f);
        Noise(b, r, .002f, .0012f, .030f, .75f, Filt.Bp, 900f, 380f, .03f, 1.1f);
        Wet(b, r, .005f, .17f, .8f, 320f, 2100f, 230f, 45f);
        Sat(b, 1.7f);
        return b;
    }

    public static float[] HitHeavy(Rng r, int v)
    {
        float[] b = Buf(.7f);
        float k = r.V(.08f);
        Thump(b, .0008f, 142f * k, 52f * k, .024f, .0008f, .066f, .54f, 2.2f);
        Noise(b, r, .0008f, .0003f, .018f, 1.25f, Filt.Bp, 1150f * k, 480f, .02f, .8f);
        Noise(b, r, .002f, .002f, .050f, .85f, Filt.Bp, 520f, 240f, .05f, .9f);
        Cracks(b, r, .004f, .035f, 2, .42f, 1050f, .0045f);
        Wet(b, r, .008f, .27f, .8f, 230f, 1500f, 210f, 40f);
        Sat(b, 1.9f);
        Room(b, r, .06f, .4f, .5f, 2600f);
        return b;
    }

    public static float[] HitHead(Rng r, int v)
    {
        float[] b = Buf(.5f);
        float k = r.V(.1f);
        Cracks(b, r, .0008f, .020f, 4, 1.35f, 1250f * k, .0055f);
        Thump(b, .0008f, 235f * k, 104f * k, .012f, .0005f, .024f, .42f, 1.6f);
        Noise(b, r, .001f, .0003f, .013f, .6f, Filt.Bp, 1900f, 800f, .015f, .8f);
        Wet(b, r, .006f, .25f, .6f, 420f, 2700f, 250f, 40f);
        Sat(b, 1.6f);
        Room(b, r, .05f, .35f, .4f, 4000f);
        return b;
    }

    public static float[] BoneBreak(Rng r, int v)
    {
        float[] b = Buf(.48f);
        int first = r.I(2, 4);
        Cracks(b, r, .001f, .028f, first, 1.2f, 1050f * r.V(.12f), .0060f);
        Cracks(b, r, .050f + r.R(0f, .02f), .085f, r.I(3, 6), 1f, 1350f * r.V(.12f), .0045f);
        Cloud(r, .004f, .19f, 120f, 40f, (t, u) => Noise(b, r, t, .0001f, r.R(.0007f, .0024f), r.R(.08f, .32f), Filt.Bp, r.R(1100f, 4400f), 0f, 0f, 2f));
        Thump(b, .001f, 230f, 135f, .01f, .0006f, .014f, .24f, 1.3f);
        Wet(b, r, .03f, .17f, .2f, 350f, 1600f, 110f, 50f);
        Sat(b, 1.4f);
        Room(b, r, .05f, .35f, .4f, 5000f);
        return b;
    }

    public static float[] Tear(Rng r, int v)
    {
        float dur = r.R(.50f, .74f);
        float[] b = Buf(dur + .22f);
        // Fibres let go one by one: dense grains whose rate and pitch climb while the tissue stretches.
        Cloud(r, .003f, dur, 130f, 430f, (t, u) =>
        {
            float e = MathF.Min(1f, u * 5f) * MathF.Min(1f, (1f - u) * 4f), f = r.R(700f, 3300f) * (1f + .7f * u);
            Noise(b, r, t, .0002f, r.R(.0009f, .0042f), e * r.R(.12f, .8f), Filt.Bp, f, f * .7f, .004f, r.R(1f, 3.4f));
        });
        Whoosh(b, r, .001f, dur * 1.06f, .55f, 520f, 1250f, 2100f, .7f, 1f, .8f, .7f, .1f, 1.1f, 95f);
        Wet(b, r, .01f, dur, .5f, 240f, 1700f, 110f, 170f);
        for (int i = 0; i < 3; i++) Cracks(b, r, dur * r.R(.2f, .9f), .02f, 2, .3f, 1400f, .004f);
        Thump(b, dur * .93f, 170f, 80f, .02f, .002f, .035f, .8f, 1.4f);
        Wet(b, r, dur * .93f, .17f, .6f, 300f, 1500f, 210f, 50f);
        Sat(b, 1.5f);
        return b;
    }

    public static float[] Splat(Rng r, int v)
    {
        float[] b = Buf(.62f);
        float k = r.V(.12f);
        Noise(b, r, .0008f, .0005f, .030f, 1f, Filt.Lp, 5200f * k, 420f, .028f, 1.1f);
        Thump(b, .0008f, 160f * k, 78f, .016f, .0008f, .032f, .45f, 1.5f);
        Wet(b, r, .004f, .36f, .95f, 260f, 2300f, 300f, 28f);
        Cloud(r, .07f, .33f, 34f, 9f, (t, u) => Thump(b, t, r.R(500f, 1100f), r.R(900f, 1900f), .007f, .0008f, .008f, r.R(.06f, .24f) * (1f - .6f * u)));
        Sat(b, 1.6f);
        Room(b, r, .06f, .4f, .45f, 3600f);
        return b;
    }

    public static float[] FleshThud(Rng r, int v)
    {
        float[] b = Buf(.5f);
        float k = r.V(.1f);
        Thump(b, .0008f, 138f * k, 66f * k, .018f, .001f, .042f, .46f, 1.7f);
        Noise(b, r, .0008f, .0006f, .022f, 1.1f, Filt.Bp, 800f, 320f, .02f, .7f);
        Wet(b, r, .008f, .18f, .62f, 240f, 1300f, 170f, 40f);
        Sat(b, 1.6f);
        Room(b, r, .07f, .4f, .5f, 2500f);
        return b;
    }

    public static float[] HitPlayer(Rng r, int v)
    {
        float[] b = Buf(.55f);
        float k = r.V(.08f);
        Thump(b, .0008f, 158f * k, 60f * k, .020f, .0008f, .050f, .50f, 2.2f);
        Noise(b, r, .0008f, .0003f, .015f, 1.25f, Filt.Bp, 1450f * k, 560f, .014f, .8f);
        Noise(b, r, .003f, .003f, .042f, .8f, Filt.Bp, 560f, 250f, .04f, .8f);
        Whoosh(b, r, .004f, .15f, .4f, 900f, 1500f, 600f, .2f, .7f, .8f, 1.5f, .1f, .8f, 60f);   // clothing
        Sat(b, 2f);
        Room(b, r, .05f, .35f, .4f, 2500f);
        return b;
    }

    // ---------------------------------------------------------------- falls

    public static float[] BodyFall(Rng r, int v) => Fall(r, 1f);
    public static float[] BodyFallHeavy(Rng r, int v) => Fall(r, 1.75f);

    private static float[] Fall(Rng r, float m)
    {
        float[] b = Buf(.85f + .45f * m);
        float inv = 1f / m, sq = MathF.Sqrt(m), t = .001f;
        // knees/hip, torso, head and arm
        float[] at = { 0f, r.R(.085f, .125f) * sq, r.R(.19f, .27f) * sq }, gain = { .55f, 1f, .42f }, pitch = { 1.2f, 1f, 1.55f };
        for (int i = 0; i < 3; i++)
        {
            float tt = t + at[i], k = pitch[i] * MathF.Sqrt(inv) * r.V(.08f), g = gain[i];
            Thump(b, tt, 132f * k, 58f * k, .024f * sq, .0012f, .044f * m, g * .48f, 1.8f);
            Noise(b, r, tt, .0008f, .020f * sq, g * 1.05f, Filt.Bp, 760f * k, 300f, .018f, .65f);
            Noise(b, r, tt, .0004f, .008f, g * .65f, Filt.Bp, 1900f * k, 1000f, .01f, .8f);
            Wet(b, r, tt + .006f, .10f, g * .30f, 240f, 1100f, 120f, 50f);
        }
        Whoosh(b, r, .01f, .34f * sq, .35f, 500f, 950f, 420f, .3f, .7f, 1f, 1.5f, .06f, .9f, 40f);
        if (m > 1.2f)
        {
            Noise(b, r, t + at[1], .012f, .16f, .34f, Filt.Lp, 190f, 85f, .2f, .8f, 0f, 2);
            Thump(b, t + at[1], 70f, 36f, .05f, .003f, .12f, .36f, 1.8f);
            Rattle(b, r, t + at[1] + .02f, .28f, .12f);
        }
        Sat(b, 1.6f);
        Room(b, r, .12f * sq, .55f * sq, .6f * sq, 2400f);
        return b;
    }

    private static void Rattle(float[] b, Rng r, float t, float dur, float g) =>
        Cloud(r, t, dur, 60f, 14f, (tt, u) => Ring(b, r, tt, g * (1f - .7f * u) * r.R(.3f, 1f), r.R(700f, 2300f), Bone, .006f, .3f, .5f, .06f, .4f));

    // ---------------------------------------------------------------- footsteps

    private static void Grit(float[] b, Rng r, float t, float dur, float g, float rate) =>
        Cloud(r, t, dur, rate, rate * .4f, (tt, u) => Noise(b, r, tt, .0001f, r.R(.0006f, .0022f), g * r.R(.2f, 1f) * (1f - .5f * u), Filt.Bp, r.R(2300f, 7000f), 0f, 0f, 2f));

    private static void Boot(float[] b, Rng r, float t, float g, float bright)
    {
        float k = r.V(.09f);
        Thump(b, t, 182f * k, 92f * k, .009f, .0005f, .017f, g * .55f, 1.3f);
        Noise(b, r, t, .0001f, .0055f, g * 1.05f * bright, Filt.Bp, 2300f * k, 1300f, .006f, .7f);
        Noise(b, r, t, .0004f, .015f, g * .85f, Filt.Bp, 720f * k, 380f, .012f, .8f);
        Ring(b, r, t, g * .62f, 390f * k, Bone, .010f, .55f, .5f, .07f, .5f);
    }

    public static float[] StepPlayer(Rng r, int v)
    {
        float[] b = Buf(.36f);
        float gap = r.R(.060f, .082f);
        Boot(b, r, .001f, 1f, .8f);
        Whoosh(b, r, .006f, gap, .16f, 1500f, 2500f, 1900f, .6f, .7f, 1f, 1f, .15f, .8f, 120f);
        Boot(b, r, .001f + gap, .42f, .7f);
        Grit(b, r, .004f, gap + .035f, .15f, 130f);
        Room(b, r, .08f, .4f, .45f, 3600f);
        return b;
    }

    public static float[] StepPlayerRun(Rng r, int v)
    {
        float[] b = Buf(.34f);
        float gap = r.R(.030f, .042f);
        Boot(b, r, .001f, 1f, 1.15f);
        Boot(b, r, .001f + gap, .7f, 1.05f);
        Thump(b, .001f, 118f, 68f, .012f, .0007f, .026f, .34f, 1.5f);
        Grit(b, r, .002f, gap + .05f, .24f, 210f);
        Whoosh(b, r, gap, .07f, .18f, 2200f, 2900f, 1700f, .3f, .7f, 1f, 1.4f, .15f, .7f, 120f);
        Sat(b, 1.3f);
        Room(b, r, .09f, .4f, .45f, 4000f);
        return b;
    }

    public static float[] StepDrag(Rng r, int v)
    {
        float dur = r.R(.42f, .62f), k = r.V(.12f);
        float[] b = Buf(dur + .28f);
        Whoosh(b, r, .001f, dur, .8f, 620f * k, 1150f * k, 800f * k, .4f, .75f, .8f, 1.1f, .12f, .75f, 38f);
        Whoosh(b, r, .004f, dur * .95f, .42f, 230f * k, 330f * k, 260f * k, .5f, .9f, .9f, 1f, 0f, .9f, 26f);
        Grit(b, r, .01f, dur * .9f, .30f, 170f);
        float t = dur * r.R(.84f, .92f);
        Thump(b, t, 105f, 55f, .016f, .0012f, .034f, .75f, 1.5f);
        Noise(b, r, t, .0008f, .013f, .45f, Filt.Lp, 950f, 260f, .015f, .8f);
        Room(b, r, .09f, .45f, .5f, 3000f);
        return b;
    }

    public static float[] StepWalker(Rng r, int v)
    {
        float[] b = Buf(.5f);
        float k = r.V(.1f), t = r.R(.045f, .075f);
        Whoosh(b, r, .001f, t + .012f, .36f, 520f, 850f, 700f, .7f, .7f, 1f, .7f, .06f, .8f, 50f);     // foot scuffs in
        Thump(b, t, 140f * k, 70f * k, .014f, .0009f, .031f, .55f, 1.5f);
        Noise(b, r, t, .0006f, .017f, 1.1f, Filt.Bp, 640f * k, 300f, .012f, .7f);
        Noise(b, r, t + .001f, .0004f, .009f, .75f, Filt.Bp, 1150f * k, 700f, .01f, 1.1f);           // bare sole slap
        Whoosh(b, r, t + .02f, .13f, .22f, 750f, 600f, 420f, .25f, .7f, 1f, 1.4f, .05f, .9f, 60f);
        Room(b, r, .10f, .45f, .5f, 2600f);
        return b;
    }

    public static float[] StepRunner(Rng r, int v)
    {
        float[] b = Buf(.3f);
        float k = r.V(.1f), t2 = r.R(.018f, .028f);
        Noise(b, r, .001f, .0002f, .0065f, 1f, Filt.Bp, 1500f * k, 850f, .008f, .9f);
        Thump(b, .001f, 205f * k, 98f * k, .009f, .0005f, .015f, .55f, 1.3f);
        Noise(b, r, .001f + t2, .0003f, .006f, .5f, Filt.Bp, 1900f * k, 1100f, .01f, .8f);
        Thump(b, .001f + t2, 160f * k, 85f, .009f, .0006f, .014f, .4f);
        Grit(b, r, .003f, .06f, .2f, 170f);
        Room(b, r, .10f, .4f, .45f, 3600f);
        return b;
    }

    public static float[] StepGiant(Rng r, int v)
    {
        float[] b = Buf(1.35f);
        float k = r.V(.07f);
        Thump(b, .001f, 104f * k, 40f * k, .034f, .0012f, .105f, .60f, 2.8f);
        Thump(b, .001f, 195f * k, 98f * k, .012f, .0006f, .034f, .7f, 1.5f);
        Noise(b, r, .001f, .0006f, .032f, 1.5f, Filt.Bp, 620f, 230f, .024f, .6f);
        Noise(b, r, .001f, .0002f, .010f, .7f, Filt.Bp, 1900f, 900f, .01f, .7f);
        Noise(b, r, .012f, .03f, .20f, .42f, Filt.Lp, 170f, 80f, .2f, .8f, 0f, 2);                      // floor answers
        Thump(b, .075f * r.V(.1f), 74f, 36f, .03f, .002f, .075f, .55f, 1.6f);                             // toe roll
        Rattle(b, r, .02f, .38f, .16f);
        Grit(b, r, .006f, .22f, .24f, 110f);
        Sat(b, 1.8f);
        Room(b, r, .16f, .8f, .95f, 1700f, 60f);
        return b;
    }

    public static float[] SwingWalker(Rng r, int v)
    {
        float[] b = Buf(.48f);
        float d = .32f * r.V(.12f), k = r.V(.12f);
        Whoosh(b, r, .001f, d, 1f, 260f * k, 980f * k, 380f * k, .5f, 1.1f, 2.1f, 1.8f, .07f, .35f, 40f);
        Whoosh(b, r, .001f, d * 1.1f, .4f, 650f, 1350f, 600f, .42f, .6f, 1.4f, 1.6f, .05f, .9f, 50f);
        return b;
    }

    public static float[] SwingGiant(Rng r, int v)
    {
        float[] b = Buf(.85f);
        float d = .60f * r.V(.1f), k = r.V(.1f);
        Whoosh(b, r, .001f, d, 1f, 95f * k, 430f * k, 130f * k, .52f, 1.1f, 2.1f, 1.7f, .03f, .35f, 22f);
        Whoosh(b, r, .001f, d * 1.1f, .45f, 280f * k, 780f * k, 300f * k, .48f, .7f, 1.8f, 1.7f, .03f, .7f, 30f);
        return b;
    }

    // ---------------------------------------------------------------- voices

    private struct Throat
    {
        public float Dur, Tract, Jitter, Shimmer, Sub, Fry, GrowlHz, Growl, Breath, Rasp, Drive, Gargle, Chest, Tilt, Level;
        public float[] F0, Amp;
        public float[][] Vowels;
    }

    private static readonly float[] Ah = { 710f, 1120f, 2450f, 3350f, 4300f };
    private static readonly float[] Uh = { 610f, 1170f, 2380f, 3300f, 4200f };
    private static readonly float[] Oh = { 480f, 850f, 2350f, 3250f, 4200f };
    private static readonly float[] Oo = { 340f, 830f, 2230f, 3150f, 4100f };
    private static readonly float[] Eh = { 540f, 1720f, 2480f, 3450f, 4400f };
    private static readonly float[] Ae = { 690f, 1580f, 2420f, 3400f, 4350f };
    private static readonly float[] Er = { 480f, 1290f, 1720f, 3250f, 4200f };
    private static readonly float[] Mm = { 270f, 1020f, 2130f, 3100f, 4100f };

    /// <summary>
    /// Source-filter voice. A glottal flow derivative with jitter, shimmer, period doubling and dropped pulses is mixed with
    /// breath noise gated by the open glottis, roughened by the false folds and sent through five moving formants.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Voice(float[] b, Rng r, float t0, in Throat s)
    {
        const int Block = 32;
        const float Rate = (float)Fs / Block, Tp = .40f, Tn = .13f;
        int start = (int)(t0 * Fs), n = Math.Min(b.Length - start, (int)(s.Dur * Fs));
        if (n <= 0) return;
        float[] y = new float[n];
        Formant f1 = default, f2 = default, f3 = default, f4 = default, f5 = default;
        Drift pitch = new(2.6f, Rate), flutter = new(9f, Rate), w1 = new(3.1f, Rate), w2 = new(3.7f, Rate), garg = new(15f, Rate), fold = new(70f, Rate);
        float ph = r.U(), inc = s.F0[0] / Fs, shim = 1f, f0 = s.F0[0];
        float gp = r.U(), gRate = 1f, gDepth = s.Growl, a = 0f, da = 0f;
        float src = 0f, nLp = 0f, rLp = 0f, chest1 = 0f, chest2 = 0f, tilt = .3f;
        int cyc = 0;
        double power = 0;
        for (int i = 0; i < n; i++)
        {
            if ((i & (Block - 1)) == 0)
            {
                float u = (float)i / n;
                float env = Curve(s.Amp, u);
                f0 = Curve(s.F0, u) * (1f + .030f * pitch.Next(r) + .018f * flutter.Next(r));
                gp += gRate * s.GrowlHz / Rate;
                if (gp >= 1f)
                {
                    gp -= 1f;
                    gRate = 1f + .30f * r.Bi();
                    gDepth = s.Growl * r.R(.55f, 1.1f);
                }
                float c = .5f + .5f * MathF.Cos(2f * MathF.PI * gp);
                float m = (1f - MathF.Min(.96f, gDepth) * c * c) * (1f + .10f * fold.Next(r));
                float gv = garg.Next(r);
                if (s.Gargle > 0f) m *= Math.Clamp(1f + s.Gargle * gv, .08f, 2f);
                da = (env * MathF.Max(0f, m) - a) / Block;

                // Mouth positions blend smoothly; louder means a wider jaw and a brighter source.
                float x = u * (s.Vowels.Length - 1);
                int vi = Math.Min((int)x, Math.Max(0, s.Vowels.Length - 2));
                float vf = x - vi;
                vf = vf * vf * (3f - 2f * vf);
                float[] p = s.Vowels[vi], q = s.Vowels[Math.Min(vi + 1, s.Vowels.Length - 1)];
                float d1 = 1f + .055f * w1.Next(r) + .10f * s.Gargle * gv, d2 = 1f + .05f * w2.Next(r), k = s.Tract;
                f1.Set((p[0] + (q[0] - p[0]) * vf) * k * d1 * (.93f + .12f * env), 150f);
                f2.Set((p[1] + (q[1] - p[1]) * vf) * k * d2, 205f);
                f3.Set((p[2] + (q[2] - p[2]) * vf) * k * (2f - d1), 170f);
                f4.Set((p[3] + (q[3] - p[3]) * vf) * k, 230f);
                f5.Set((p[4] + (q[4] - p[4]) * vf) * k, 380f);
                tilt = 1f - MathF.Exp(-2f * MathF.PI * s.Tilt * (.35f + .65f * env) / Fs);
            }
            a += da;

            ph += inc;
            if (ph >= 1f)
            {
                ph -= 1f;
                cyc++;
                shim = 1f - s.Shimmer * r.U();
                float j = 1f + s.Jitter * r.Bi();
                if ((cyc & 1) != 0) { shim *= 1f - s.Sub; j *= 1f + .07f * s.Sub; }
                if (r.U() < s.Fry) shim *= .2f;
                inc = f0 * j / Fs;
            }
            float g, open;
            if (ph < Tp) { g = MathF.Sin(MathF.PI * ph / Tp) * (Tn / Tp); open = .35f + ph; }
            else if (ph < Tp + Tn) { g = -MathF.Sin(.5f * MathF.PI * (ph - Tp) / Tn); open = .8f; }
            else { g = 0f; open = .28f; }

            float w = r.Bi();
            nLp += .10f * (w - nLp);
            rLp += .22f * (r.Bi() - rLp);
            g *= shim * (1f + s.Rasp * 2.4f * rLp);
            src += tilt * (g - src);
            float exc = (src * 1.6f + (w - nLp) * s.Breath * open * .42f) * a;

            float o = f5.Tick(f4.Tick(f3.Tick(f2.Tick(f1.Tick(exc)))));
            chest1 += .022f * (src * a - chest1);
            chest2 += .022f * (chest1 - chest2);
            o += chest2 * s.Chest * 9f;
            y[i] = o;
            power += o * o;
        }

        // Level by RMS so that the drive into the soft clipper is predictable.
        const float Bias = .06f;    // slight asymmetry adds even harmonics
        float norm = .30f / MathF.Sqrt((float)(power / n) + 1e-9f), dn = 1f / Tanh(s.Drive), rest = Tanh(Bias);
        for (int i = 0; i < n; i++) b[start + i] += (Tanh(y[i] * norm * s.Drive + Bias) - rest) * dn * s.Level;
    }

    private static readonly float[][] GroanPitch =
    {
        new[] { 78f, 97f, 104f, 86f, 64f }, new[] { 94f, 121f, 101f, 78f }, new[] { 66f, 71f, 86f, 80f, 62f, 52f },
        new[] { 104f, 129f, 92f }, new[] { 84f, 79f, 110f, 93f, 68f }, new[] { 70f, 91f, 76f, 98f, 61f }
    };

    private static readonly float[][][] GroanMouth =
    {
        new[] { Mm, Uh, Ah, Oh }, new[] { Er, Uh, Oh }, new[] { Oo, Oh, Uh, Er }, new[] { Uh, Ae, Uh }, new[] { Mm, Er, Ah, Uh }, new[] { Uh, Oh, Ae, Er }
    };

    private static readonly float[] GroanLen = { 1.45f, 1.1f, 1.8f, .85f, 1.35f, 1.6f };

    private static float[] Scale(float[] a, float k)
    {
        float[] o = new float[a.Length];
        for (int i = 0; i < a.Length; i++) o[i] = a[i] * k;
        return o;
    }

    /// <summary>A second, lower throat under the first one plus wet bubbling; the pair never quite agrees.</summary>
    private static float[] Undead(Rng r, in Throat s, float lower, float lowerGain, float wet, float hp, float room, float presence, float flutter)
    {
        float[] b = Buf(s.Dur + .30f);
        Voice(b, r, .002f, s);
        if (lowerGain > 0f)
        {
            Throat l = s;
            l.F0 = Scale(s.F0, lower);
            l.Tract *= .90f;
            l.Level *= lowerGain;
            l.Jitter *= 1.5f;
            l.Fry = MathF.Min(.4f, s.Fry + .10f);
            l.Breath *= .5f;
            l.Dur *= .97f;
            l.Growl *= .7f;
            l.GrowlHz *= .77f;
            Voice(b, r, .002f + r.R(.008f, .022f), l);
        }
        if (wet > 0f)
        {
            float[] amp = s.Amp;
            float dur = s.Dur, tr = s.Tract;
            Cloud(r, .03f, dur * .93f, 34f, 46f, (t, u) =>
            {
                float g = wet * Curve(amp, u) * r.R(.2f, 1f), f = r.R(260f, 900f) * tr;
                Thump(b, t, f, f * r.R(1.3f, 2.1f), .008f, .0012f, r.R(.004f, .011f), g);
            });
        }
        Filter(b, Filt.Hp, hp);
        Eq(b, 2500f * s.Tract, .8f, presence);
        Eq(b, 1250f * s.Tract, 1f, presence * .3f);
        Filter(b, Filt.Lp, 8200f, .6f);
        Scale(b, 1.2f / MathF.Max(1e-4f, Peak(b)));     // leaves the growl modulation intact, only the crests fold over
        Sat(b, 1.45f);
        Flutter(b, r, s.GrowlHz, flutter);
        if (room > 0f) Room(b, r, room, .55f, .6f, 2900f, 180f);
        return b;
    }

    /// <summary>False folds beating against both throats at once; applied after clipping so dense voices keep their growl.</summary>
    private static void Flutter(float[] b, Rng r, float hz, float depth)
    {
        float p = r.U(), rate = 1f, d = depth;
        for (int i = 0; i < b.Length; i++)
        {
            p += rate * hz / Fs;
            if (p >= 1f)
            {
                p -= 1f;
                rate = 1f + .28f * r.Bi();
                d = depth * r.R(.5f, 1.15f);
            }
            float c = .5f - .5f * MathF.Cos(2f * MathF.PI * p);
            b[i] *= 1f - d * c * c;
        }
    }

    public static float[] WalkerGroan(Rng r, int v)
    {
        v %= 6;
        var s = new Throat
        {
            Dur = GroanLen[v] * r.V(.05f), Tract = r.R(.86f, 1.0f), F0 = Scale(GroanPitch[v], r.V(.05f)), Vowels = GroanMouth[v],
            Amp = new[] { 0f, .75f, 1f, .92f, .8f, .5f, 0f }, Jitter = .045f, Shimmer = .32f, Sub = .38f, Fry = .05f,
            GrowlHz = r.R(23f, 31f), Growl = .52f, Breath = .55f, Rasp = .5f, Drive = 1.8f, Gargle = .28f, Chest = .22f, Tilt = 3400f, Level = .62f
        };
        return Undead(r, s, .5f, .55f, .10f, 75f, .10f, 12f, .28f);
    }

    public static float[] WalkerAttack(Rng r, int v)
    {
        float k = r.V(.08f);
        var s = new Throat
        {
            Dur = r.R(.62f, .92f), Tract = r.R(.90f, 1.02f), F0 = new[] { 112f * k, 176f * k, 188f * k, 158f * k, 104f * k },
            Vowels = (v & 1) == 0 ? new[] { Er, Ae, Ah, Uh } : new[] { Uh, Ah, Ae, Er },
            Amp = new[] { 0f, .85f, 1f, 1f, .85f, .45f, 0f }, Jitter = .065f, Shimmer = .42f, Sub = .5f, Fry = .05f,
            GrowlHz = r.R(29f, 38f), Growl = .72f, Breath = .75f, Rasp = .95f, Drive = 1.9f, Gargle = .32f, Chest = .25f, Tilt = 5600f, Level = .62f
        };
        return Undead(r, s, .5f, .6f, .08f, 90f, .10f, 16f, .68f);
    }

    public static float[] WalkerPain(Rng r, int v)
    {
        float k = r.V(.1f);
        var s = new Throat
        {
            Dur = r.R(.36f, .58f), Tract = r.R(.90f, 1.03f), F0 = new[] { 168f * k, 178f * k, 138f * k, 92f * k },
            Vowels = (v % 3) switch { 0 => new[] { Ae, Uh, Er }, 1 => new[] { Uh, Ah, Oh }, _ => new[] { Eh, Ae, Uh } },
            Amp = new[] { .25f, 1f, .85f, .5f, .22f, 0f }, Jitter = .06f, Shimmer = .38f, Sub = .42f, Fry = .07f,
            GrowlHz = r.R(26f, 36f), Growl = .5f, Breath = .7f, Rasp = .8f, Drive = 1.7f, Gargle = .27f, Chest = .22f, Tilt = 5000f, Level = .62f
        };
        return Undead(r, s, .5f, .5f, .10f, 90f, .10f, 14f, .48f);
    }

    public static float[] WalkerDeath(Rng r, int v)
    {
        float k = r.V(.08f);
        var s = new Throat
        {
            Dur = r.R(1.65f, 2.2f), Tract = r.R(.86f, .98f), F0 = new[] { 142f * k, 150f * k, 112f * k, 84f * k, 60f * k, 44f * k, 33f * k },
            Vowels = new[] { Ae, Ah, Uh, Oh, Er, Mm },
            Amp = new[] { .2f, 1f, .9f, .72f, .58f, .42f, .30f, .16f, 0f }, Jitter = .08f, Shimmer = .5f, Sub = .45f, Fry = .14f,
            GrowlHz = r.R(19f, 25f), Growl = .62f, Breath = .8f, Rasp = .7f, Drive = 1.6f, Gargle = .5f, Chest = .22f, Tilt = 3900f, Level = .62f
        };
        return Undead(r, s, .5f, .5f, .20f, 70f, .12f, 11f, .30f);
    }

    public static float[] GiantGroan(Rng r, int v)
    {
        float k = r.V(.09f);
        var s = new Throat
        {
            Dur = r.R(1.7f, 2.4f), Tract = r.R(.62f, .70f), F0 = new[] { 45f * k, 58f * k, 62f * k, 53f * k, 38f * k },
            Vowels = (v & 1) == 0 ? new[] { Mm, Oh, Ah, Oh } : new[] { Oo, Uh, Oh, Er },
            Amp = new[] { 0f, .8f, 1f, .95f, .85f, .55f, 0f }, Jitter = .05f, Shimmer = .35f, Sub = .42f, Fry = .05f,
            GrowlHz = r.R(16f, 22f), Growl = .5f, Breath = .5f, Rasp = .55f, Drive = 2.6f, Gargle = .3f, Chest = .22f, Tilt = 3200f, Level = .62f
        };
        return Undead(r, s, .5f, .65f, .10f, 48f, .16f, 13f, .30f);
    }

    public static float[] RunnerGroan(Rng r, int v)
    {
        float k = r.V(.1f);
        var s = new Throat
        {
            Dur = r.R(.40f, .70f), Tract = r.R(1.08f, 1.18f),
            F0 = (v & 1) == 0 ? new[] { 196f * k, 268f * k, 246f * k, 172f * k } : new[] { 238f * k, 214f * k, 282f * k, 190f * k },
            Vowels = (v % 3) switch { 0 => new[] { Eh, Ae, Er }, 1 => new[] { Er, Ae, Eh }, _ => new[] { Ae, Ah, Er } },
            Amp = new[] { 0f, .9f, 1f, .9f, .6f, 0f }, Jitter = .085f, Shimmer = .5f, Sub = .5f, Fry = .06f,
            GrowlHz = r.R(36f, 48f), Growl = .66f, Breath = 1.25f, Rasp = 1.3f, Drive = 1.8f, Gargle = .22f, Chest = .15f, Tilt = 4800f, Level = .62f
        };
        return Undead(r, s, .5f, .45f, .05f, 140f, .09f, 10f, .58f);
    }

    public static float[] HurtGrunt(Rng r, int v)
    {
        float k = r.V(.07f), dur = r.R(.21f, .31f);
        float[] b = Buf(dur + .24f);
        var s = new Throat
        {
            Dur = dur, Tract = r.R(.97f, 1.03f), F0 = new[] { 150f * k, 158f * k, 126f * k, 98f * k },
            Vowels = (v & 1) == 0 ? new[] { Uh, Uh, Mm } : new[] { Oh, Uh, Er },
            Amp = new[] { .5f, 1f, .8f, .4f, 0f }, Jitter = .022f, Shimmer = .14f, Sub = .10f, Fry = .01f,
            GrowlHz = 30f, Growl = .14f, Breath = .5f, Rasp = .3f, Drive = 1.5f, Gargle = .05f, Chest = .5f, Tilt = 2600f, Level = .8f
        };
        Voice(b, r, .002f, s);
        Noise(b, r, .001f, .0006f, .005f, .3f, Filt.Bp, 700f, 0f, 0f, 1f);                  // glottal attack
        Air(b, r, dur * .72f, .17f, .16f, new[] { 0f, 1f, .4f, 0f }, 1.02f, .85f, 0f);      // breath leaving afterwards
        Filter(b, Filt.Hp, 85f);
        Eq(b, 2600f, .8f, 8f);
        Filter(b, Filt.Lp, 7200f, .6f);
        return b;
    }

    // ---------------------------------------------------------------- breath and heart

    /// <summary>Turbulent air through a mouth shaped by three wide, slowly moving formants.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Air(float[] b, Rng r, float t0, float dur, float gain, float[] amp, float from, float to, float rough)
    {
        int start = (int)(t0 * Fs), n = Math.Min(b.Length - start, (int)(dur * Fs));
        if (n <= 0) return;
        Svf f1 = default, f2 = default, f3 = default, hs = default;
        Drift turb = new(28f, Fs / 32f), slow = new(5f, Fs / 32f);
        hs.Set(4300f, .6f);
        float a = 0f, at = 0f, l1 = 0f, l2 = 0f;
        for (int i = 0; i < n; i++)
        {
            if ((i & 31) == 0)
            {
                float u = (float)i / n, k = from + (to - from) * u + .03f * slow.Next(r);
                f1.Set(640f * k, 2.2f);
                f2.Set(1420f * k, 3.2f);
                f3.Set(2650f * k, 3.6f);
                at = Curve(amp, u) * MathF.Max(.1f, 1f + (.09f + rough) * turb.Next(r)) * gain;
            }
            a += .01f * (at - a);
            float w = r.Bi();
            l1 += .55f * (w - l1);
            l2 += .55f * (l1 - l2);
            float x = f1.Tick(l1, Filt.Bp) * 1.5f + f2.Tick(l1, Filt.Bp) * 1.35f + f3.Tick(l1, Filt.Bp) * .85f + l2 * .10f + hs.Tick(l2, Filt.Hp) * .22f;
            b[start + i] += x * a * 1.6f;
        }
    }

    public static float[] BreathIn(Rng r, int v)
    {
        float d = r.R(.85f, 1.0f);
        float[] b = Buf(d + .05f);
        Air(b, r, .002f, d, .8f, new[] { 0f, .35f, .8f, 1f, .75f, 0f }, 1.02f, 1.32f, .02f);
        Filter(b, Filt.Hp, 260f);
        return b;
    }

    public static float[] BreathOut(Rng r, int v)
    {
        float d = r.R(1.0f, 1.2f);
        float[] b = Buf(d + .05f);
        Air(b, r, .002f, d, .8f, new[] { 0f, 1f, .8f, .5f, .28f, .1f, 0f }, 1.0f, .78f, .02f);
        Filter(b, Filt.Hp, 180f);
        Filter(b, Filt.Lp, 5200f);
        return b;
    }

    public static float[] BreathHardIn(Rng r, int v)
    {
        float d = r.R(.46f, .58f);
        float[] b = Buf(d + .05f);
        Air(b, r, .002f, d, 1f, new[] { 0f, .75f, 1f, .95f, .55f, 0f }, 1.12f, 1.45f, .16f);
        VoicedAir(b, r, .02f, d * .85f, .10f, 205f, 250f, 1.12f);
        Filter(b, Filt.Hp, 280f);
        Sat(b, 1.5f);
        return b;
    }

    public static float[] BreathHardOut(Rng r, int v)
    {
        float d = r.R(.52f, .68f);
        float[] b = Buf(d + .05f);
        Air(b, r, .002f, d, 1f, new[] { 0f, 1f, .92f, .6f, .3f, .1f, 0f }, 1.02f, .76f, .16f);
        VoicedAir(b, r, .01f, d * .6f, .15f, 128f, 92f, 1f);
        Filter(b, Filt.Hp, 120f);
        Sat(b, 1.5f);
        return b;
    }

    private static void VoicedAir(float[] b, Rng r, float t0, float dur, float level, float f0, float f1, float tract)
    {
        var s = new Throat
        {
            Dur = dur, Tract = tract, F0 = new[] { f0, f1 }, Vowels = new[] { Uh, Oh }, Amp = new[] { 0f, 1f, .6f, 0f },
            Jitter = .05f, Shimmer = .4f, Sub = .2f, Fry = .1f, GrowlHz = 27f, Growl = .3f, Breath = 1.2f, Rasp = .8f, Drive = 1.2f, Chest = .2f, Tilt = 1800f, Level = level
        };
        Voice(b, r, t0, s);
    }

    public static float[] Heartbeat(Rng r, int v)
    {
        float[] b = Buf(.75f);
        float k = r.V(.04f), t = .285f * r.V(.03f);
        Thump(b, .004f, 84f * k, 54f * k, .030f, .008f, .055f, 1f, 2.6f);
        Thump(b, .006f, 168f * k, 112f * k, .024f, .006f, .032f, .30f, 1.6f);
        Noise(b, r, .004f, .006f, .030f, .35f, Filt.Lp, 190f, 90f, .03f, .9f, 0f, 2);
        Thump(b, t, 102f * k, 66f * k, .022f, .006f, .038f, .68f, 2.4f);
        Thump(b, t + .001f, 205f * k, 140f * k, .018f, .005f, .022f, .24f, 1.6f);
        Noise(b, r, t, .005f, .020f, .24f, Filt.Lp, 240f, 110f, .02f, .9f, 0f, 2);
        Filter(b, Filt.Lp, 420f, .6f);
        return b;
    }
}
