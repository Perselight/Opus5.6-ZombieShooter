using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Nightglass.SoundSynthesis;
using SynthKit = Nightglass.SoundSynthesis.Dsp;
using SynthRng = Nightglass.SoundSynthesis.Rng;

namespace Nightglass;

/// <summary>
/// Every sound of the game, synthesized once at start-up. <see cref="Generate"/> may run on any thread;
/// <see cref="Get"/> waits for it (or triggers it) so callers always receive finished streams.
/// </summary>
public static class SoundBank
{
    private const float ImpulsePeakDb = -1f;

    private sealed class Entry
    {
        public Func<SynthRng, int, float[]> Make;    // for loops the second argument is the channel
        public int Count = 1;
        public float GainDb;
        public float HighPass = 22f;
        public bool Loop;
        public float LoopRmsDb;
    }

    private static readonly Entry[] Table = BuildTable();
    private static readonly object Gate = new();
    private static volatile AudioStreamWav[][] _streams;

    public static AudioStreamWav[] Get(Snd id)
    {
        if (_streams == null) Generate();
        return _streams[(int)id];
    }

    public static bool IsLoop(Snd id) => Table[(int)id].Loop;

    public static float BaseGainDb(Snd id) => Table[(int)id].GainDb;

    public static void Generate()
    {
        lock (Gate)
        {
            if (_streams != null) return;
            int kinds = (int)Snd.Count;
            var raw = new float[kinds][][];
            var pcm = new byte[kinds][][];
            var left = new int[kinds];
            var jobs = new List<(int id, int v)>(400);
            for (int id = 0; id < kinds; id++)
            {
                int parts = Table[id].Loop ? 2 : Table[id].Count;
                raw[id] = new float[parts][];
                left[id] = parts;
                // Loops are by far the longest jobs, so they go first.
                for (int v = 0; v < parts; v++) jobs.Insert(Table[id].Loop ? 0 : jobs.Count, (id, v));
            }

            int next = -1;
            Parallel.For(0, Math.Min(System.Environment.ProcessorCount, jobs.Count), _ =>
            {
                int i;
                while ((i = Interlocked.Increment(ref next)) < jobs.Count)
                {
                    (int id, int v) = jobs[i];
                    Entry e = Table[id];
                    float[] b = e.Make(new SynthRng(id * 131 + v * 17 + 7), v);
                    raw[id][v] = e.Loop ? b : SynthKit.Finish(b, e.HighPass);
                    if (Interlocked.Decrement(ref left[id]) == 0) pcm[id] = e.Loop ? new[] { PackLoop(raw[id], e.LoopRmsDb) } : PackOneShots(raw[id]);
                }
                SynthKit.ReleaseScratch();
            });

            var all = new AudioStreamWav[kinds][];
            for (int id = 0; id < kinds; id++)
            {
                all[id] = new AudioStreamWav[pcm[id].Length];
                for (int v = 0; v < pcm[id].Length; v++) all[id][v] = Wrap((Snd)id, v, pcm[id][v], raw[id][0].Length);
            }
            _streams = all;
        }
    }

    private static AudioStreamWav Wrap(Snd id, int v, byte[] data, int frames)
    {
        bool loop = Table[(int)id].Loop;
        var w = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SynthKit.Fs,
            Stereo = loop,
            Data = data,
            ResourceName = $"{id}_{v}"
        };
        if (loop)
        {
            w.LoopBegin = 0;
            w.LoopEnd = frames;
            w.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        }
        return w;
    }

    /// <summary>Peak normalisation, then the louder variations step back (3 dB at most) so the set feels even.</summary>
    private static byte[][] PackOneShots(float[][] set)
    {
        float target = MathF.Pow(10f, ImpulsePeakDb / 20f), min = float.MaxValue;
        var loud = new float[set.Length];
        for (int v = 0; v < set.Length; v++)
        {
            SynthKit.Scale(set[v], target / MathF.Max(1e-6f, SynthKit.Peak(set[v])));
            loud[v] = SynthKit.Loudness(set[v]);
            min = MathF.Min(min, loud[v]);
        }
        var o = new byte[set.Length][];
        for (int v = 0; v < set.Length; v++)
        {
            o[v] = new byte[set[v].Length * 2];
            Write(set[v], MathF.Max(.708f, min / MathF.Max(1e-6f, loud[v])), MemoryMarshal.Cast<byte, short>(o[v].AsSpan()), 0, 1);
        }
        return o;
    }

    private static byte[] PackLoop(float[][] ch, float rmsDb)
    {
        const int Guard = 8;    // frames repeated after the loop end, for the resampler's interpolation
        int n = ch[0].Length;
        double p = 0;
        for (int c = 0; c < 2; c++)
        {
            double mean = 0;
            foreach (float x in ch[c]) mean += x;
            mean /= n;
            for (int i = 0; i < n; i++) ch[c][i] -= (float)mean;
            foreach (float x in ch[c]) p += x * x;
        }
        float g = MathF.Pow(10f, rmsDb / 20f) / MathF.Sqrt((float)(p / (2.0 * n)) + 1e-12f);
        g = MathF.Min(g, .84f / MathF.Max(SynthKit.Peak(ch[0]), SynthKit.Peak(ch[1])));
        var o = new byte[(n + Guard) * 4];
        Span<short> s = MemoryMarshal.Cast<byte, short>(o.AsSpan());
        Write(ch[0], g, s, 0, 2);
        Write(ch[1], g, s, 1, 2);
        for (int i = 0; i < Guard * 2; i++) s[n * 2 + i] = s[i];
        return o;
    }

    private static void Write(float[] x, float g, Span<short> o, int offset, int stride)
    {
        for (int i = 0; i < x.Length; i++) o[offset + i * stride] = (short)Math.Clamp((int)MathF.Round(x[i] * g * 32767f), -32767, 32767);
    }

    private static Entry[] BuildTable()
    {
        var t = new Entry[(int)Snd.Count];
        void S(Snd id, int count, float gainDb, Func<SynthRng, int, float[]> make, float hp = 22f) =>
            t[(int)id] = new Entry { Make = make, Count = count, GainDb = gainDb, HighPass = hp };
        void L(Snd id, float gainDb, float rmsDb, Func<SynthRng, int, float[]> make) =>
            t[(int)id] = new Entry { Make = make, GainDb = gainDb, Loop = true, LoopRmsDb = rmsDb };

        S(Snd.ShotPistol, 4, -2.5f, SynthWeapons.Pistol);
        S(Snd.ShotMagnum500, 4, .5f, SynthWeapons.Magnum500);
        S(Snd.ShotMagnum5000, 4, 2f, SynthWeapons.Magnum5000, 18f);
        S(Snd.ShotAk, 4, -1.5f, SynthWeapons.Ak);
        S(Snd.ShotAk50, 4, 0f, SynthWeapons.Ak50);
        S(Snd.ShotM249, 4, -3.5f, SynthWeapons.M249);
        S(Snd.DryClick, 3, -11f, SynthWeapons.DryClick);
        S(Snd.Explosion, 3, 1f, SynthWeapons.Explosion, 20f);
        S(Snd.ExplosionBig, 3, 2.5f, SynthWeapons.ExplosionBig, 18f);

        S(Snd.MagOut, 3, -9.5f, SynthWeapons.MagOut);
        S(Snd.MagIn, 3, -9f, SynthWeapons.MagIn);
        S(Snd.SlideBack, 3, -10f, SynthWeapons.SlideBack);
        S(Snd.SlideForward, 3, -7f, SynthWeapons.SlideForward);
        S(Snd.BoltBack, 3, -9.5f, SynthWeapons.BoltBack);
        S(Snd.BoltForward, 3, -8.5f, SynthWeapons.BoltForward);
        S(Snd.CylinderOpen, 3, -12f, SynthWeapons.CylinderOpen);
        S(Snd.CylinderClose, 3, -8.5f, SynthWeapons.CylinderClose);
        S(Snd.ShellsOut, 3, -15.5f, SynthWeapons.ShellsOut);
        S(Snd.ShellsIn, 3, -12f, SynthWeapons.ShellsIn);
        S(Snd.CylinderTick, 4, -11.5f, SynthWeapons.CylinderTick);
        S(Snd.CoverOpen, 2, -8.5f, SynthWeapons.CoverOpen);
        S(Snd.CoverClose, 2, -8.5f, SynthWeapons.CoverClose);
        S(Snd.BoxSwap, 2, -9f, SynthWeapons.BoxSwap);
        S(Snd.BeltSeat, 2, -11f, SynthWeapons.BeltSeat);
        S(Snd.WeaponRaise, 3, -22f, SynthWeapons.WeaponRaise);
        S(Snd.AimIn, 3, -25.5f, SynthWeapons.AimIn);

        S(Snd.KnifeSlash, 4, -12f, SynthWeapons.KnifeSlash);
        S(Snd.KnifeStab, 3, -13f, SynthWeapons.KnifeStab);
        S(Snd.KnifeFlesh, 4, -10.5f, SynthWeapons.KnifeFlesh);
        S(Snd.KnifeHard, 3, -9.5f, SynthWeapons.KnifeHard);

        S(Snd.HitFlesh, 6, -9f, SynthBody.HitFlesh);
        S(Snd.HitHeavy, 4, -6.5f, SynthBody.HitHeavy);
        S(Snd.HitHead, 4, -6.5f, SynthBody.HitHead);
        S(Snd.BoneBreak, 5, -6.5f, SynthBody.BoneBreak);
        S(Snd.Tear, 3, -10.5f, SynthBody.Tear);
        S(Snd.Splat, 4, -11f, SynthBody.Splat);
        S(Snd.ArmorPing, 4, -11.5f, SynthWeapons.ArmorPing);
        S(Snd.HitConcrete, 5, -9f, SynthWeapons.HitConcrete);
        S(Snd.HitMetal, 4, -10f, SynthWeapons.HitMetal);
        S(Snd.Ricochet, 4, -16f, SynthWeapons.Ricochet);
        S(Snd.CaseTinkle, 6, -17.5f, SynthWeapons.CaseTinkle);

        S(Snd.StepPlayer, 6, -14f, SynthBody.StepPlayer);
        S(Snd.StepPlayerRun, 6, -14f, SynthBody.StepPlayerRun);
        S(Snd.StepDrag, 5, -17f, SynthBody.StepDrag);
        S(Snd.StepWalker, 6, -10f, SynthBody.StepWalker);
        S(Snd.StepGiant, 4, -4.5f, SynthBody.StepGiant);
        S(Snd.StepRunner, 6, -8f, SynthBody.StepRunner);

        S(Snd.SwingWalker, 3, -11.5f, SynthBody.SwingWalker);
        S(Snd.SwingGiant, 3, -6f, SynthBody.SwingGiant);
        S(Snd.HitPlayer, 4, -3.5f, SynthBody.HitPlayer);
        S(Snd.HurtGrunt, 5, -7f, SynthBody.HurtGrunt);

        S(Snd.BodyFall, 4, -9f, SynthBody.BodyFall);
        S(Snd.BodyFallHeavy, 3, -3f, SynthBody.BodyFallHeavy);
        S(Snd.FleshThud, 4, -9.5f, SynthBody.FleshThud);

        S(Snd.WalkerGroan, 6, -12.5f, SynthBody.WalkerGroan);
        S(Snd.WalkerAttack, 4, -11f, SynthBody.WalkerAttack);
        S(Snd.WalkerPain, 5, -11.5f, SynthBody.WalkerPain);
        S(Snd.WalkerDeath, 4, -11.5f, SynthBody.WalkerDeath);
        S(Snd.GiantGroan, 4, -4f, SynthBody.GiantGroan);
        S(Snd.RunnerGroan, 5, -11f, SynthBody.RunnerGroan);

        S(Snd.BreathIn, 3, -26f, SynthBody.BreathIn);
        S(Snd.BreathOut, 3, -25.5f, SynthBody.BreathOut);
        S(Snd.BreathHardIn, 4, -21f, SynthBody.BreathHardIn);
        S(Snd.BreathHardOut, 4, -19f, SynthBody.BreathHardOut);
        S(Snd.Heartbeat, 2, -5f, SynthBody.Heartbeat);

        S(Snd.Care, 1, -12.5f, SynthUi.Care);
        S(Snd.PadMove, 3, -16f, SynthUi.PadMove);
        S(Snd.PadHit, 4, -7f, SynthUi.PadHit);
        S(Snd.Drip, 5, -23f, SynthUi.Drip);

        S(Snd.UiMove, 3, -21f, SynthUi.UiMove, 120f);
        S(Snd.UiSelect, 1, -18f, SynthUi.UiSelect, 60f);
        S(Snd.UiBack, 1, -18f, SynthUi.UiBack, 60f);
        S(Snd.UiAdjust, 3, -22f, SynthUi.UiAdjust, 120f);
        S(Snd.UiDenied, 1, -12.5f, SynthUi.UiDenied, 50f);
        S(Snd.UiEquip, 2, -13f, SynthUi.UiEquip, 40f);
        S(Snd.ShopOpen, 1, -8.5f, SynthUi.ShopOpen, 35f);

        L(Snd.AmbienceHall, -9.5f, -20f, SynthLoops.Hall);
        L(Snd.AmbienceLab, -12f, -20f, SynthLoops.Lab);
        L(Snd.MenuDrone, -5f, -20f, SynthLoops.Menu);
        return t;
    }
}
