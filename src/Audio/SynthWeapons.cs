using System;

namespace Nightglass.SoundSynthesis;

// Inside the namespace so that game types called Bone, Glass, Room... can never shadow the helpers.
using static Nightglass.SoundSynthesis.Dsp;

/// <summary>Gunfire, explosions, weapon handling, knife and hard-surface impacts.</summary>
internal static class SynthWeapons
{
    private struct Gun
    {
        public float Dur, Drive, Low;
        public float Crack, CrackMs;                                   // shock front
        public float Body, BodyF0, BodyF1, BodySweep, BodyTau;         // muzzle blast noise
        public float Mid, MidF, MidQ, MidTau;                          // "bark"
        public float Thump, ThF0, ThF1, ThPitch, ThTau, ThDrive;       // chest hit
        public float Sub, SubF, SubTau;
        public float Mech, MechT, MechF;                               // action cycling
        public float Early, EarlyMs, Tail, TailTau, TailF0, TailF1;    // surroundings
        public float Wet, Rt, Size;
    }

    private static readonly Gun PistolGun = new()
    {
        Dur = .85f, Drive = 2.4f, Low = .62f, Crack = 1.05f, CrackMs = .30f,
        Body = 1.05f, BodyF0 = 13500f, BodyF1 = 1700f, BodySweep = .020f, BodyTau = .027f,
        Mid = .75f, MidF = 1650f, MidQ = .9f, MidTau = .020f,
        Thump = .9f, ThF0 = 240f, ThF1 = 96f, ThPitch = .013f, ThTau = .034f, ThDrive = 1.5f,
        Mech = .15f, MechT = .047f, MechF = 2350f,
        Early = .34f, EarlyMs = 32f, Tail = .15f, TailTau = .085f, TailF0 = 5600f, TailF1 = 1000f, Wet = .16f, Rt = .55f, Size = .55f
    };

    private static readonly Gun Magnum500Gun = new()
    {
        Dur = 2.1f, Drive = 2.7f, Low = .44f, Crack = 1f, CrackMs = .55f,
        Body = 1.1f, BodyF0 = 9500f, BodyF1 = 430f, BodySweep = .042f, BodyTau = .072f,
        Mid = .9f, MidF = 520f, MidQ = .8f, MidTau = .060f,
        Thump = 1.35f, ThF0 = 168f, ThF1 = 47f, ThPitch = .030f, ThTau = .145f, ThDrive = 2.2f,
        Sub = .5f, SubF = 42f, SubTau = .21f,
        Early = .5f, EarlyMs = 62f, Tail = .30f, TailTau = .33f, TailF0 = 3600f, TailF1 = 430f, Wet = .34f, Rt = 1.5f, Size = 1.05f
    };

    private static readonly Gun Magnum5000Gun = new()
    {
        Dur = 2.7f, Drive = 3.1f, Low = .40f, Crack = 1f, CrackMs = .95f,
        Body = 1.25f, BodyF0 = 8000f, BodyF1 = 230f, BodySweep = .065f, BodyTau = .125f,
        Mid = 1f, MidF = 290f, MidQ = .7f, MidTau = .105f,
        Thump = 1.75f, ThF0 = 138f, ThF1 = 31f, ThPitch = .050f, ThTau = .31f, ThDrive = 3f,
        Sub = .95f, SubF = 30f, SubTau = .42f,
        Early = .6f, EarlyMs = 88f, Tail = .36f, TailTau = .46f, TailF0 = 2600f, TailF1 = 260f, Wet = .42f, Rt = 2.1f, Size = 1.45f
    };

    private static readonly Gun AkGun = new()
    {
        Dur = 1.0f, Drive = 3.3f, Low = .62f, Crack = 1.15f, CrackMs = .38f,
        Body = 1f, BodyF0 = 11000f, BodyF1 = 900f, BodySweep = .026f, BodyTau = .038f,
        Mid = 1.4f, MidF = 880f, MidQ = 1.4f, MidTau = .036f,
        Thump = 1f, ThF0 = 188f, ThF1 = 70f, ThPitch = .019f, ThTau = .058f, ThDrive = 2.2f,
        Mech = .2f, MechT = .041f, MechF = 1720f,
        Early = .42f, EarlyMs = 43f, Tail = .2f, TailTau = .135f, TailF0 = 4300f, TailF1 = 720f, Wet = .2f, Rt = .8f, Size = .75f
    };

    private static readonly Gun Ak50Gun = new()
    {
        Dur = 1.55f, Drive = 3.0f, Low = .42f, Crack = 1f, CrackMs = .62f,
        Body = 1.05f, BodyF0 = 8800f, BodyF1 = 520f, BodySweep = .038f, BodyTau = .064f,
        Mid = 1.15f, MidF = 560f, MidQ = 1.1f, MidTau = .054f,
        Thump = 1.45f, ThF0 = 150f, ThF1 = 50f, ThPitch = .029f, ThTau = .118f, ThDrive = 2.5f,
        Sub = .45f, SubF = 45f, SubTau = .16f,
        Mech = .2f, MechT = .064f, MechF = 1240f,
        Early = .5f, EarlyMs = 54f, Tail = .27f, TailTau = .235f, TailF0 = 3400f, TailF1 = 480f, Wet = .28f, Rt = 1.15f, Size = .95f
    };

    private static readonly Gun M249Gun = new()
    {
        Dur = .42f, Drive = 3.0f, Low = .52f, Crack = 1.1f, CrackMs = .28f,
        Body = .95f, BodyF0 = 12500f, BodyF1 = 1700f, BodySweep = .013f, BodyTau = .018f,
        Mid = 1.15f, MidF = 1180f, MidQ = 1.1f, MidTau = .016f,
        Thump = .95f, ThF0 = 205f, ThF1 = 90f, ThPitch = .011f, ThTau = .026f, ThDrive = 2f,
        Mech = .2f, MechT = .023f, MechF = 2700f,
        Early = .2f, EarlyMs = 17f, Tail = .085f, TailTau = .042f, TailF0 = 4300f, TailF1 = 1200f, Wet = .05f, Rt = .3f, Size = .35f
    };

    private static float[] Shot(in Gun g, Rng r)
    {
        const float t0 = .0007f;
        float[] b = Buf(g.Dur), low = Buf(g.Dur);
        float p = r.V(.04f);

        // Blast and body are driven separately, otherwise the low end swallows the crack in the clipper.
        NWave(b, t0, g.CrackMs * r.V(.12f), g.Crack * 1.4f);
        Noise(b, r, t0, .00004f, .0009f + g.CrackMs * .0014f, g.Crack * 1.2f, Filt.Hp, 2400f * p);
        Noise(b, r, t0, .0001f, g.BodyTau * .45f, g.Body * 1.35f, Filt.Lp, g.BodyF0 * r.V(.07f), g.BodyF1 * 2.6f, g.BodySweep, .75f);
        Noise(b, r, t0 + .0005f, .0012f, g.BodyTau * r.V(.09f), g.Body * .85f, Filt.Lp, g.BodyF0 * .55f, g.BodyF1 * p, g.BodySweep * 1.8f, .85f);
        Noise(b, r, t0 + .0003f, .0005f, g.MidTau * r.V(.1f), g.Mid, Filt.Bp, g.MidF * 1.55f * p, g.MidF * p, g.MidTau, g.MidQ);
        Noise(b, r, t0 + .0004f, .0008f, .010f + g.MidTau * 1.15f, .85f, Filt.Bp, g.ThF0 * 2.1f * p, g.ThF0 * 1.35f * p, g.MidTau, .8f);
        Filter(b, Filt.Hp, 50f + g.MidF * .07f, .6f);
        Early(b, r, g.Early, g.EarlyMs, 7, 6500f);
        Sat(b, g.Drive, .05f);
        Thump(low, t0, g.ThF0 * p, g.ThF1 * p, g.ThPitch, .0007f, g.ThTau * r.V(.06f), g.Thump, g.ThDrive);
        if (g.Sub > 0f) Thump(low, t0 + .004f, g.SubF * 1.6f * p, g.SubF * p, g.SubTau * .3f, .011f, g.SubTau, g.Sub, 1.6f);
        Add(b, low, g.Low);
        Sat(b, 1.25f);
        // The shock front itself stays unclipped and stands a few dB above the blast.
        Scale(b, .76f);
        NWave(b, t0, g.CrackMs, .34f * g.Crack);
        Noise(b, r, t0, .00004f, .0010f, .36f * g.Crack, Filt.Hp, 3000f * p);

        if (g.Mech > 0f)
        {
            float t = g.MechT * r.V(.07f);
            Noise(b, r, t, .0003f, .0032f, g.Mech * .8f, Filt.Bp, g.MechF * 1.5f, 0f, 0f, .8f);
            Ring(b, r, t, g.Mech, g.MechF * r.V(.04f), Steel, .008f, .3f, .5f, .04f, .3f);
            Ring(b, r, t + r.R(.010f, .016f), g.Mech * .55f, g.MechF * .72f, Steel, .010f, .4f, .5f, .04f, .4f);
        }

        // Diffuse tail in two slopes, then the coherent room so the shot itself is heard decaying in space.
        Noise(b, r, .010f, .012f, g.TailTau, g.Tail, Filt.Lp, g.TailF0 * r.V(.08f), g.TailF1, g.TailTau * .9f, .6f);
        Noise(b, r, .030f, .040f, g.TailTau * 1.9f, g.Tail * .33f, Filt.Lp, g.TailF0 * .5f, g.TailF1 * .8f, g.TailTau * 1.4f, .6f);
        Room(b, r, g.Wet, g.Rt, g.Size, g.TailF0 * .9f, 90f);
        return b;
    }

    public static float[] Pistol(Rng r, int v) => Shot(PistolGun, r);
    public static float[] Magnum500(Rng r, int v) => Shot(Magnum500Gun, r);
    public static float[] Ak(Rng r, int v) => Shot(AkGun, r);
    public static float[] Ak50(Rng r, int v) => Shot(Ak50Gun, r);
    public static float[] M249(Rng r, int v) => Shot(M249Gun, r);

    public static float[] Magnum5000(Rng r, int v)
    {
        float[] b = Shot(Magnum5000Gun, r);
        // The barrel itself sings, and a second pressure front rolls in behind the first one.
        Ring(b, r, .002f, .30f, 412f * r.V(.02f), Plate, .40f, .55f, .75f, .012f, 1.2f, .4f);
        Ring(b, r, .002f, .10f, 1740f * r.V(.02f), Bar, .22f, .5f, .4f, .01f, .4f, .3f);
        Noise(b, r, .026f, .012f, .12f, .60f, Filt.Lp, 2400f, 260f, .09f, .8f);
        Noise(b, r, .05f, .09f, .34f, .30f, Filt.Lp, 170f, 80f, .3f, .7f, 0f, 2);
        Sat(b, 1.35f);
        return b;
    }

    // ---------------------------------------------------------------- explosions

    public static float[] Explosion(Rng r, int v) => Blast(r, 2.5f, 1f, 98f, 34f, .30f, .42f, 1.5f, 90f);
    public static float[] ExplosionBig(Rng r, int v) => Blast(r, 3.8f, 1.35f, 76f, 25f, .52f, .72f, 2.5f, 120f);

    private static float[] Blast(Rng r, float dur, float size, float f0, float f1, float boom, float rumble, float debris, float rate)
    {
        float[] b = Buf(dur);
        const float t0 = .001f;
        float p = r.V(.05f);
        NWave(b, t0, 1.1f * size, 1.1f);
        Noise(b, r, t0, .00005f, .0032f, 1f, Filt.Hp, 1400f);
        Noise(b, r, t0, .0002f, .06f * size, 1.6f, Filt.Lp, 11000f, 1100f, .05f * size, .75f);
        Noise(b, r, t0 + .002f, .004f, .19f * size, 1.35f, Filt.Lp, 3800f, 330f, .14f * size, .85f);
        Thump(b, t0, f0 * 1.9f * p, f1 * 1.5f * p, .045f * size, .001f, boom * .45f, .85f, 2.6f);
        Thump(b, t0 + .012f, f0 * p, f1 * p, .12f * size, .02f, boom * .8f, .55f, 2f);
        Early(b, r, .55f, 85f * size, 8, 2800f);

        // Rolling rumble: brown noise with slow random turbulence.
        var turb = new Drift(7f, Fs / 32f);
        Svf lp = default;
        lp.Set(150f, .7f);
        float brown = 0f, g = 0f, gt = 0f, decay = MathF.Exp(-1f / (rumble * Fs)), env = 1f;
        for (int i = 0; i < b.Length; i++)
        {
            if ((i & 31) == 0)
            {
                lp.Set(150f + 420f * env, .7f);
                gt = Math.Clamp(1f + .55f * turb.Next(r), .1f, 2.2f);
            }
            g += .002f * (gt - g);
            brown = brown * .996f + r.Bi() * .11f;
            env *= decay;
            float a = MathF.Min(1f, i / 1300f) * env;
            b[i] += lp.Tick(brown, Filt.Lp) * a * g * .95f;
        }

        Sat(b, 2.3f, .04f);

        // Debris: chips, dust and larger lumps raining down, denser at the start.
        float[] d = Buf(dur);
        Cloud(r, .10f, debris, rate, 7f, (t, u) =>
        {
            float q = r.U(), a = (1f - .75f * u) * r.R(.15f, 1f);
            if (q < .62f) Noise(d, r, t, .0002f, r.R(.0012f, .006f), a * .7f, Filt.Bp, r.R(1200f, 6500f), 0f, 0f, r.R(1f, 3f));
            else if (q < .93f) Ring(d, r, t, a * .8f, r.R(420f, 2100f), Bone, r.R(.003f, .011f), .3f, .5f, .08f, .3f);
            else { Thump(d, t, 190f, 95f, .01f, .0008f, .022f, a); Noise(d, r, t, .0005f, .012f, a * .6f, Filt.Lp, 1500f, 500f, .02f); }
        });
        Noise(d, r, .12f, .12f, debris * .22f, .12f, Filt.Bp, 3600f, 1900f, .5f, .6f);
        Add(b, d, .46f);
        Room(b, r, .34f, 1.5f * size, 1.25f * size, 2300f, 60f);
        return b;
    }

    // ---------------------------------------------------------------- mechanics

    private static void Click(float[] b, Rng r, float t, float g, float f, float tau = .006f, float tilt = .2f)
    {
        Noise(b, r, t, .00004f, .0007f, g * .75f, Filt.Hp, 2300f);
        Ring(b, r, t, g, f * r.V(.03f), Steel, tau, tilt, .5f, .035f, .22f);
    }

    private static void Clunk(float[] b, Rng r, float t, float g, float f, float tau)
    {
        f *= r.V(.04f);
        Thump(b, t, f * 1.6f, f, .006f, .0004f, tau, g * .8f, 1.3f);
        Noise(b, r, t, .0001f, .0038f, g * .75f, Filt.Lp, 4200f, 900f, .006f);
        Ring(b, r, t, g * .65f, f * 3.1f, Steel, tau * .65f, .45f, .55f, .05f, .45f);
    }

    private static void Slide(float[] b, Rng r, float t, float dur, float g, float fa, float fb, float peak = .5f, float rough = .55f)
    {
        float fm = MathF.Sqrt(fa * fb) * 1.15f;
        Whoosh(b, r, t, dur, g * .8f, fa, fm, fb, peak, 1.1f, .7f, .8f, .16f, rough, 240f);
        Ring(b, r, t, g * .22f, 1500f * r.V(.1f), Steel, .012f, .4f, .4f, .05f, 1.5f);
        Cloud(r, t, dur, 190f, 190f, (tt, u) => Ring(b, r, tt, g * r.R(.03f, .13f), r.R(1800f, 3600f), Brass, .0035f, .3f, .5f, .05f, .2f));
    }

    private static void Rattle(float[] b, Rng r, float t, float dur, float g, float rate, float fLo, float fHi, float tau = .006f) =>
        Cloud(r, t, dur, rate, rate * .5f, (tt, u) => Ring(b, r, tt, g * (1f - .6f * u) * r.R(.25f, 1f), r.R(fLo, fHi), Steel, tau, .3f, .5f, .05f, .3f));

    private static void Casing(float[] b, Rng r, float t, float g, float f, float tau)
    {
        Noise(b, r, t, .00003f, .0005f, g * .4f, Filt.Hp, 4200f);
        Ring(b, r, t, g, f, Brass, tau, .15f, .55f, .018f, .12f, .55f);
    }

    public static float[] DryClick(Rng r, int v)
    {
        float[] b = Buf(.18f);
        float t = r.R(.0125f, .0155f);
        Click(b, r, .0015f, .30f, 1850f, .0035f);
        Click(b, r, t, 1f, 2500f, .0062f, .1f);
        Thump(b, t, 560f, 330f, .004f, .0002f, .0065f, .55f);
        Ring(b, r, t + .004f, .16f, 1350f, Steel, .022f, .5f, .6f, .03f, .5f);
        return b;
    }

    public static float[] MagOut(Rng r, int v)
    {
        float[] b = Buf(.5f);
        Click(b, r, .003f, .75f, 2150f, .005f);
        Clunk(b, r, .007f, .28f, 330f, .008f);
        Slide(b, r, .024f, .135f, .42f, 950f, 2500f, .6f);
        Clunk(b, r, .150f * r.V(.06f), .42f, 255f, .013f);
        Rattle(b, r, .155f, .11f, .15f, 60f, 1500f, 3100f);
        Room(b, r, .06f, .3f, .3f, 4000f);
        return b;
    }

    public static float[] MagIn(Rng r, int v)
    {
        float[] b = Buf(.5f);
        float t = .112f * r.V(.06f);
        Clunk(b, r, .003f, .22f, 420f, .006f);
        Slide(b, r, .008f, t - .008f, .40f, 2300f, 1000f, .7f);
        Clunk(b, r, t, 1f, 205f, .019f);
        Click(b, r, t + .0085f, .85f, 1750f, .0075f);
        Rattle(b, r, t + .02f, .08f, .10f, 60f, 1500f, 2900f);
        Room(b, r, .07f, .3f, .3f, 4000f);
        return b;
    }

    public static float[] SlideBack(Rng r, int v)
    {
        float[] b = Buf(.36f);
        float t = .080f * r.V(.06f);
        Click(b, r, .002f, .30f, 1500f, .005f);
        Slide(b, r, .004f, t, .55f, 1300f, 3300f, .75f);
        Click(b, r, t, 1f, 1480f, .0105f);
        Clunk(b, r, t, .55f, 340f, .009f);
        Ring(b, r, t, .13f, 910f, Bar, .035f, .7f, .5f, .02f, .8f);
        Room(b, r, .06f, .3f, .3f, 4500f);
        return b;
    }

    public static float[] SlideForward(Rng r, int v)
    {
        float[] b = Buf(.36f);
        float t = .036f * r.V(.08f);
        Slide(b, r, .001f, t, .5f, 3100f, 1500f, .8f);
        Clunk(b, r, t, .9f, 300f, .013f);
        Click(b, r, t + .0008f, 1f, 1900f, .013f, .1f);
        Click(b, r, t + .013f, .3f, 2600f, .006f);
        Ring(b, r, t, .12f, 1180f, Bar, .045f, .6f, .5f, .02f, .6f);
        Room(b, r, .07f, .3f, .3f, 4500f);
        return b;
    }

    public static float[] BoltBack(Rng r, int v)
    {
        float[] b = Buf(.45f);
        float t = .102f * r.V(.06f);
        Clunk(b, r, .002f, .5f, 310f, .009f);
        Slide(b, r, .006f, t - .004f, .6f, 700f, 2100f, .7f, .7f);
        Clunk(b, r, t, 1f, 235f, .016f);
        Click(b, r, t + .001f, .7f, 1180f, .013f);
        Ring(b, r, t, .16f, 640f, Bar, .055f, .7f, .5f, .02f, 1f);
        Room(b, r, .07f, .35f, .35f, 3800f);
        return b;
    }

    public static float[] BoltForward(Rng r, int v)
    {
        float[] b = Buf(.45f);
        float t = .049f * r.V(.08f);
        Slide(b, r, .001f, t, .55f, 2000f, 900f, .85f, .7f);
        Clunk(b, r, t, 1.1f, 205f, .021f);
        Click(b, r, t + .0012f, .85f, 1290f, .019f, .15f);
        Click(b, r, t + .017f, .28f, 2050f, .008f);
        Ring(b, r, t, .2f, 720f, Bar, .070f, .6f, .5f, .02f, .8f);
        Room(b, r, .08f, .35f, .35f, 3800f);
        return b;
    }

    public static float[] CylinderOpen(Rng r, int v)
    {
        float[] b = Buf(.45f);
        float t = .122f * r.V(.05f);
        Click(b, r, .003f, .75f, 2250f, .005f);
        Slide(b, r, .016f, t - .02f, .26f, 1500f, 2300f);
        for (int i = 0; i < 3; i++) Click(b, r, .038f + i * .024f * r.V(.1f), .2f, 3100f, .0035f);
        Clunk(b, r, t, .8f, 330f, .014f);
        Click(b, r, t + .001f, .55f, 1600f, .012f);
        Ring(b, r, t, .16f, 1240f, Bar, .06f, .5f, .5f, .02f, .7f);
        Room(b, r, .07f, .35f, .35f, 4500f);
        return b;
    }

    public static float[] CylinderClose(Rng r, int v)
    {
        float[] b = Buf(.42f);
        float t = .062f * r.V(.06f);
        Whoosh(b, r, .001f, t, .20f, 500f, 1400f, 1200f, .85f, 1f, 1.5f, 1f);
        Clunk(b, r, t, 1f, 280f, .016f);
        Click(b, r, t + .0008f, 1f, 1660f, .012f, .15f);
        Click(b, r, t + .034f * r.V(.1f), .33f, 2900f, .005f);
        Ring(b, r, t, .16f, 1080f, Bar, .065f, .5f, .5f, .02f, .7f);
        Room(b, r, .07f, .35f, .35f, 4500f);
        return b;
    }

    public static float[] CylinderTick(Rng r, int v)
    {
        float[] b = Buf(.12f);
        Click(b, r, .002f, .85f, 2850f, .0042f);
        Thump(b, .002f, 900f, 620f, .003f, .0002f, .0045f, .45f);
        Click(b, r, .002f + r.R(.007f, .011f), .3f, 3500f, .003f);
        return b;
    }

    public static float[] ShellsOut(Rng r, int v)
    {
        float[] b = Buf(1.05f);
        Click(b, r, .002f, .5f, 1500f, .006f);
        Slide(b, r, .006f, .060f, .4f, 1200f, 2600f);
        Click(b, r, .066f, .55f, 1900f, .008f);
        for (int i = 0; i < 6; i++)
        {
            float f = r.R(2150f, 3050f), t = .15f + i * .042f * r.V(.45f), g = r.R(.55f, .95f), gap = r.R(.085f, .125f);
            for (int k = 0; k < 4; k++)
            {
                Casing(b, r, t, g, f * r.V(.01f), .030f);
                t += gap;
                gap *= .56f;
                g *= .5f;
            }
        }
        Room(b, r, .10f, .5f, .5f, 6000f);
        return b;
    }

    public static float[] ShellsIn(Rng r, int v)
    {
        float[] b = Buf(.62f);
        for (int i = 0; i < 5; i++)
        {
            float t = .004f + i * .060f * r.V(.12f);
            Slide(b, r, t, .026f, .16f, 1900f, 1100f);
            Casing(b, r, t + .022f, .40f, r.R(2300f, 2800f), .011f);
            Clunk(b, r, t + .024f, .34f, r.R(380f, 460f), .007f);
        }
        Clunk(b, r, .335f * r.V(.03f), .85f, 270f, .014f);
        Click(b, r, .337f, .5f, 1900f, .007f);
        Room(b, r, .06f, .3f, .3f, 4500f);
        return b;
    }

    public static float[] CoverOpen(Rng r, int v)
    {
        float[] b = Buf(.55f);
        float t = .185f * r.V(.05f);
        Click(b, r, .003f, .85f, 1650f, .008f);
        Clunk(b, r, .004f, .4f, 390f, .009f);
        Whoosh(b, r, .025f, .16f, .28f, 620f, 1150f, 1500f, .6f, 3f, 1f, 1f, .05f, .9f, 190f);
        Rattle(b, r, .035f, .13f, .12f, 55f, 1100f, 2600f);
        Clunk(b, r, t, .85f, 190f, .022f);
        Ring(b, r, t, .42f, 560f, Plate, .042f, .45f, .55f, .03f, .6f);
        Room(b, r, .08f, .4f, .4f, 4000f);
        return b;
    }

    public static float[] CoverClose(Rng r, int v)
    {
        float[] b = Buf(.55f);
        float t = .055f * r.V(.06f);
        Whoosh(b, r, .001f, t, .22f, 420f, 1100f, 900f, .85f, 1f, 1.6f, 1f);
        Clunk(b, r, t, 1.15f, 165f, .026f);
        Ring(b, r, t, .55f, 610f, Plate, .040f, .4f, .55f, .03f, .5f);
        Click(b, r, t + .012f, .8f, 1500f, .010f);
        Rattle(b, r, t + .02f, .10f, .12f, 60f, 1300f, 2800f);
        Room(b, r, .09f, .4f, .4f, 4000f);
        return b;
    }

    public static float[] BoxSwap(Rng r, int v)
    {
        float[] b = Buf(.95f);
        Click(b, r, .003f, .55f, 1500f, .006f);
        Clunk(b, r, .012f, .5f, 230f, .015f);
        Slide(b, r, .03f, .17f, .32f, 600f, 1300f);
        Rattle(b, r, .06f, .30f, .16f, 45f, 1700f, 3600f, .007f);
        Clunk(b, r, .40f * r.V(.02f), .5f, 260f, .012f);
        Slide(b, r, .41f, .085f, .30f, 1200f, 700f);
        float t = .505f * r.V(.02f);
        Clunk(b, r, t, 1.1f, 155f, .028f);
        Click(b, r, t + .010f, .7f, 1350f, .009f);
        Rattle(b, r, t + .01f, .18f, .2f, 60f, 1900f, 3800f, .007f);
        Room(b, r, .08f, .4f, .4f, 3800f);
        return b;
    }

    public static float[] BeltSeat(Rng r, int v)
    {
        float[] b = Buf(.65f);
        // Links dropping over the feed tray one after another, then pressed home.
        for (int i = 0; i < 11; i++)
        {
            float t = .004f + i * .030f * r.V(.18f), g = r.R(.35f, .75f);
            Casing(b, r, t, g * .55f, r.R(2500f, 3500f), .010f);
            Ring(b, r, t + .003f, g * .5f, r.R(1300f, 1900f), Steel, .006f, .3f, .5f, .05f, .3f);
        }
        Slide(b, r, .02f, .31f, .16f, 1500f, 2300f);
        Clunk(b, r, .365f * r.V(.03f), .85f, 300f, .012f);
        Click(b, r, .368f, .6f, 2000f, .008f);
        Room(b, r, .06f, .3f, .3f, 5000f);
        return b;
    }

    public static float[] WeaponRaise(Rng r, int v)
    {
        float[] b = Buf(.5f);
        Whoosh(b, r, .001f, .27f, .8f, 380f, 950f, 520f, .4f, .7f, 1.2f, 1.6f, .10f, .8f, 45f);
        Rattle(b, r, .05f, .16f, .22f, 26f, 1500f, 2900f, .007f);
        Clunk(b, r, .19f * r.V(.08f), .34f, 300f, .011f);
        Click(b, r, .195f, .16f, 2100f, .006f);
        return b;
    }

    public static float[] AimIn(Rng r, int v)
    {
        float[] b = Buf(.3f);
        Whoosh(b, r, .001f, .15f, .8f, 520f, 1100f, 700f, .35f, .7f, 1.1f, 1.7f, .08f, .8f, 55f);
        Click(b, r, .085f * r.V(.1f), .20f, 1900f, .005f);
        Thump(b, .085f, 260f, 180f, .01f, .001f, .012f, .22f);
        return b;
    }

    // ---------------------------------------------------------------- knife

    public static float[] KnifeSlash(Rng r, int v)
    {
        float[] b = Buf(.36f);
        float d = .235f * r.V(.12f), k = r.V(.12f);
        Whoosh(b, r, .001f, d, 1f, 620f * k, 3300f * k, 1250f * k, .46f, 1.5f, 2.3f, 1.8f, .42f, .25f, 70f);
        Whoosh(b, r, .012f, d * .9f, .5f, 300f * k, 1150f * k, 420f * k, .44f, 1.1f, 2f, 1.7f);
        Ring(b, r, d * .42f, .035f, 4300f * k, Bar, .05f, .2f, .3f, .02f, 6f);
        return b;
    }

    public static float[] KnifeStab(Rng r, int v)
    {
        float[] b = Buf(.28f);
        float k = r.V(.1f);
        Whoosh(b, r, .001f, .150f * r.V(.1f), 1f, 330f * k, 1450f * k, 480f * k, .55f, 1.2f, 2.2f, 1.4f, .14f, .3f, 60f);
        Whoosh(b, r, .001f, .20f, .35f, 420f, 700f, 400f, .4f, .7f, 1.3f, 1.8f, 0f, .7f, 50f);
        return b;
    }

    public static float[] KnifeFlesh(Rng r, int v)
    {
        float[] b = Buf(.5f);
        Noise(b, r, .001f, .0004f, .014f, .8f, Filt.Bp, 4200f, 1500f, .02f, .8f);
        Whoosh(b, r, .002f, .15f * r.V(.15f), .85f, 3900f, 1900f, 750f, .22f, 1.6f, .8f, 1.6f, .25f, .8f, 160f);
        Thump(b, .003f, 165f, 82f, .018f, .001f, .034f, .8f, 1.3f);
        Wet(b, r, .006f, .24f, .62f, 380f, 2600f, 260f, 55f);
        Noise(b, r, .03f, .02f, .035f, .35f, Filt.Lp, 1100f, 350f, .05f, 1.6f);
        Sat(b, 1.4f);
        return b;
    }

    public static float[] KnifeHard(Rng r, int v)
    {
        float[] b = Buf(.55f);
        float k = r.V(.07f);
        Click(b, r, .001f, .7f, 2300f * k, .006f, 0f);
        Ring(b, r, .001f, .95f, 2550f * k, Bar, .085f, .15f, .35f, .02f, .15f, .4f);
        Ring(b, r, .001f, .55f, 3350f * k, Brass, .055f, .2f, .4f, .02f, .15f);
        Whoosh(b, r, .010f, .14f * r.V(.15f), .5f, 5200f, 4100f, 2700f, .2f, 2.2f, .7f, 1.3f, .3f, 1.1f, 260f);
        Thump(b, .001f, 420f, 240f, .006f, .0003f, .010f, .4f);
        Room(b, r, .08f, .4f, .4f, 6500f);
        return b;
    }

    // ---------------------------------------------------------------- hard impacts

    public static float[] ArmorPing(Rng r, int v)
    {
        float[] b = Buf(.95f);
        float f = 1480f * r.V(.12f);
        NWave(b, .0006f, .25f, .5f);
        Noise(b, r, .0006f, .00004f, .0028f, .75f, Filt.Hp, 2600f);
        Ring(b, r, .0006f, 1f, f, Plate, .135f, .12f, .55f, .035f, .10f, .55f);
        Ring(b, r, .0006f, .42f, f * 1.013f, Plate, .10f, .2f, .5f, .02f, .10f, .5f);
        Ring(b, r, .0006f, .45f, 430f * r.V(.08f), Steel, .020f, .5f, .5f, .04f, .5f);
        Thump(b, .0006f, 260f, 130f, .010f, .0004f, .022f, .5f, 1.2f);
        Sat(b, 1.5f);
        Room(b, r, .12f, .55f, .5f, 7000f);
        return b;
    }

    public static float[] HitMetal(Rng r, int v)
    {
        float[] b = Buf(.8f);
        float f = 510f * r.V(.15f);
        Noise(b, r, .0006f, .00004f, .0035f, .9f, Filt.Hp, 1700f);
        Noise(b, r, .0006f, .0002f, .016f, .6f, Filt.Bp, 2300f, 1100f, .02f, .8f);
        Ring(b, r, .0006f, .95f, f, Plate, .075f, .15f, .5f, .04f, .2f);
        Ring(b, r, .0006f, .4f, f * 2.62f, Steel, .045f, .2f, .5f, .04f, .15f);
        Thump(b, .0006f, 210f, 105f, .010f, .0005f, .024f, .75f, 1.4f);
        Sat(b, 1.6f);
        Room(b, r, .12f, .5f, .5f, 5500f);
        return b;
    }

    public static float[] HitConcrete(Rng r, int v)
    {
        float[] b = Buf(.75f);
        float k = r.V(.12f);
        NWave(b, .0006f, .3f, .6f);
        Noise(b, r, .0006f, .00005f, .0085f, 1.35f, Filt.Hp, 1500f * k);
        Noise(b, r, .0006f, .0003f, .020f, .7f, Filt.Bp, 1900f * k, 850f, .02f, .8f);
        Ring(b, r, .0006f, .55f, 760f * k, Bone, .0065f, .3f, .5f, .06f, .2f);
        Thump(b, .0006f, 260f * k, 130f, .008f, .0004f, .012f, .28f, 1.4f);
        Sat(b, 1.9f);
        Noise(b, r, .006f, .012f, .062f, .38f, Filt.Bp, 4400f, 2100f, .09f, .6f);
        Cloud(r, .03f, .42f, 95f, 14f, (t, u) => Noise(b, r, t, .0001f, r.R(.0008f, .0032f), r.R(.05f, .28f) * (1f - .8f * u), Filt.Bp, r.R(1900f, 7000f), 0f, 0f, r.R(1.2f, 4f)));
        Room(b, r, .09f, .45f, .5f, 4500f);
        return b;
    }

    public static float[] Ricochet(Rng r, int v)
    {
        float dur = r.R(.52f, .85f);
        float[] b = Buf(dur + .35f);
        float fa = r.R(3300f, 4700f), fb = r.R(950f, 1500f), ph = 0f, ph2 = 0f, env = 0f;
        var wob = new Drift(17f, Fs / 16f);
        Svf bp = default;
        float vib = 0f, vr = r.R(24f, 38f), sp = r.U();
        int n = (int)(dur * Fs);
        for (int i = 0; i < n; i++)
        {
            float u = (float)i / n;
            if ((i & 15) == 0)
            {
                float spin = MathF.Sin(2f * MathF.PI * (sp + vr * u * dur * (1f - .35f * u)));
                vib = 1f + .012f * wob.Next(r) + .010f * spin;
                float e = MathF.Min(1f, u / .10f) * MathF.Pow(1f - u, 1.6f);
                env = e * (.78f + .22f * spin);
            }
            float f = fb + (fa - fb) * MathF.Pow(1f - u, 1.7f);
            if ((i & 15) == 0) bp.Set(f * vib, 26f);
            ph += f * vib / Fs;
            ph2 += f * vib * 1.497f / Fs;
            ph -= (int)ph;
            ph2 -= (int)ph2;
            float tone = MathF.Sin(2f * MathF.PI * ph + .5f * MathF.Sin(4f * MathF.PI * ph)) * .42f + MathF.Sin(2f * MathF.PI * ph2) * .10f;
            b[i] += (tone + bp.Tick(r.Bi(), Filt.Bp) * 4.2f) * env * .9f;
        }
        Noise(b, r, .0006f, .00004f, .003f, .42f, Filt.Hp, 2100f);
        Ring(b, r, .0006f, .32f, 1900f * r.V(.12f), Plate, .030f, .2f, .5f, .03f, .15f);
        Room(b, r, .16f, .7f, .8f, 6000f);
        return b;
    }

    public static float[] CaseTinkle(Rng r, int v)
    {
        float[] b = Buf(.95f);
        float f = r.R(2450f, 3350f), t = .002f, g = 1f, gap = r.R(.13f, .19f);
        int bounces = 3 + (v & 1);
        for (int i = 0; i < bounces; i++)
        {
            Casing(b, r, t, g, f * r.V(.008f), .042f);
            Casing(b, r, t + r.R(.004f, .009f), g * .4f, f * 1.21f, .026f);
            Thump(b, t, 700f, 480f, .003f, .0002f, .004f, g * .2f);
            t += gap;
            gap *= r.R(.48f, .60f);
            g *= r.R(.42f, .56f);
        }
        Rattle(b, r, t, .09f, .10f, 60f, 2800f, 3900f, .009f);
        Room(b, r, .09f, .45f, .5f, 7000f);
        return b;
    }
}
