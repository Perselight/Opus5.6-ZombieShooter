using System;
using System.Collections.Generic;
using Godot;

namespace Nightglass;

public sealed partial class Walker
{
    public float Condition, MaxCondition, Stamina = 1f, BleedRate;
    public bool Dead, Incapacitated;
    public int Exits, Hits, Separations;
    public readonly bool[] MuscleFailed = new bool[12];     // per side: elbow bend, elbow straighten, hand close, hand open, knee straighten, knee bend
    public readonly bool[] Fractured = new bool[Rig.N];
    readonly float[] _bone = new float[Rig.N];
    public float LastImpulse, FrameLeft = 1f, FlexMm, TravelMm, Compression;
    float _travV, _daze;
    public int LastMuscle = -1; public float MuscleSlice, MusclePeak;

    public const float MuscleThreshold = 0.325f;
    static readonly string[] MusNames = { "elbow flexor", "elbow extensor", "hand closer", "hand opener", "knee extensor", "knee flexor" };
    public string MuscleName => LastMuscle < 0 ? null : (LastMuscle < 6 ? "L " : "R ") + MusNames[LastMuscle % 6];

    // impact needed to tear a healthy section off (game units); torso sections do not tear
    static readonly float[] Strength = { 1e9f, 1e9f, 1e9f, 430, 300, 235, 150, 300, 235, 150, 620, 430, 260, 620, 430, 260 };
    static readonly float[] BoneStrength = { 260, 220, 260, 90, 46, 42, 40, 46, 42, 40, 78, 70, 50, 78, 70, 50 };

    static float LocMult(int s) => s switch { 3 => 3.2f, 2 => 1f, 1 => 0.95f, 0 => 0.9f, 4 or 7 => 0.45f, 5 or 8 => 0.38f, 6 or 9 => 0.25f, 10 or 13 => 0.60f, 11 or 14 => 0.45f, _ => 0.28f };

    public int FailedCount { get { int n = 0; foreach (var b in MuscleFailed) if (b) n++; return n; } }

    /// <summary>Remaining function of an organ, 0..1.</summary>
    public float OrganLeft(byte organ)
    {
        int s = organ == Tis.Brain ? 3 : organ == Tis.Liver ? 1 : 2;
        if (Main[s] == null) return 1f;
        if (Main[s].Gone) return 0f;
        float hurt = 0, all = 0;
        for (int k = s == 1 ? 1 : s; k <= (s == 1 ? 2 : s); k++)       // the liver straddles abdomen and chest
        {
            var p = Main[k]; if (p.Gone) continue;
            all += p.Base.LabelCount[organ]; if (p.Dmg != null) hurt += p.Dmg.LabelHurt[organ];
        }
        return all < 1 ? 1f : Math.Clamp(1f - hurt / all * (organ == Tis.Heart ? 1.6f : 1.25f), 0f, 1f);
    }

    // ---- vital signs -------------------------------------------------------------------------

    void Vitals(float dt)
    {
        _travV += (-TravelMm * 210f - _travV * 9f) * dt; TravelMm += _travV * dt;
        Compression = MathExt.Damp(Compression, 0, 3.2f, dt); _daze = MathF.Max(0, _daze - dt * 0.12f);
        if (Dead) return;
        float heart = OrganLeft(Tis.Heart), ll = OrganLeft(Tis.LungL), lr = OrganLeft(Tis.LungR), liver = OrganLeft(Tis.Liver), brain = OrganLeft(Tis.Brain);
        float breath = (ll + lr) * 0.5f, cap = Math.Clamp(breath * (0.4f + 0.6f * heart), 0.08f, 1f);
        bool effort = State == Mode.Rise || _atk >= 0 || _vel.LengthSquared() > 0.2f;
        Stamina = Math.Clamp(Stamina + dt * (effort ? (cap - Stamina) * 0.10f - 0.010f * (1.3f - cap) : (cap - Stamina) * 0.22f), 0.04f, 1f);
        if (BleedRate > 0)
        {
            Condition -= BleedRate * (1f + 2.4f * (1f - liver)) * dt;
            BleedRate = MathF.Max(0, BleedRate - BleedRate * 0.018f * dt);
        }
        if (breath < 0.12f) Condition -= 6f * dt;
        if (Condition <= 0 || heart < 0.52f || brain <= 0.36f) Die();
    }

    void Die()
    {
        if (Dead) return;
        Dead = true; Condition = MathF.Max(0, Condition); _ko = 0;
        if (Main[2] != null) Sfx.At(Snd.WalkerDeath, HeadPos, -2, Spec.Type == WalkerType.Giant ? 0.6f : RR(0.88f, 1.1f));
        Fall();
    }

    void SetIncapacitated()
    {
        if (Dead || Incapacitated) return;
        Incapacitated = true; if (State != Mode.Down) Fall();
    }

    void KnockOut()
    {
        if (Dead || Incapacitated) return;
        _ko = 4f; _atk = -1; Fall();
    }

    void Lose(float amount)
    {
        if (Dead || amount <= 0) return;
        Condition = MathF.Max(0, Condition - amount);
        if (Condition <= 0) Die();
        else if (amount > 6 && _rng.Next(3) == 0 && _ko <= 0) Sfx.At(Snd.WalkerPain, HeadPos, -3, Spec.Type == WalkerType.Giant ? 0.62f : RR(0.9f, 1.15f));
    }

    // ---- bleeding ----------------------------------------------------------------------------

    void StartBleeding(Part p, Vector3 rest, float rate)
    {
        if (p.Gone) return;
        if (!p.Bleeding || rate >= p.BleedRate * 0.6f) p.WoundRest = rest;
        p.Bleeding = true; p.BleedRate = MathF.Min(p.BleedRate + rate, 4f);
    }

    void BleedTick(float dt)
    {
        foreach (var p in Parts)
        {
            if (p.Gone || !p.Bleeding) continue;
            p.BleedRate -= p.BleedRate * 0.055f * dt; if (p.BleedRate < 0.03f) { p.Bleeding = false; continue; }
            p.DripT -= dt * (0.5f + p.BleedRate * 2.2f);
            if (p.DripT > 0) continue;
            p.DripT = RR(0.35f, 1.1f);
            Vector3 wound = p.ToWorld(p.WoundRest); Fx.Drip(wound, p.St.LinearVelocity * 0.6f, p.BleedRate);
            if ((State == Mode.Down || p.Island != 0) && wound.Y < 0.45f * Scale && p.St.LinearVelocity.LengthSquared() < 0.12f) Fx.Pool(p, wound, p.BleedRate, (p.S <= 3 ? 2.3f : 1.15f) * MathF.Sqrt(Scale));
        }
    }

    // ---- impulses ----------------------------------------------------------------------------

    /// <summary>Transfer momentum. J is in game units (about newton-seconds for an 80 kg walker).</summary>
    public void Shove(Part p, Vector3 at, Vector3 dir, float J)
    {
        LastImpulse = J;
        if (p.Gone) return;
        p.St.Sleeping = false;
        if (p.Island != 0)
        {
            float mi = 0; foreach (var x in Parts) if (!x.Gone && x.Island == p.Island) mi += x.Mass;
            float share0 = MathF.Min(J, p.Mass * 9f);
            p.St.ApplyImpulse(dir * share0, at - p.P1);
            Vector3 dv0 = (dir * MathF.Min((J - share0) / MathF.Max(mi, 0.5f), 22f));
            foreach (var x in Parts) if (!x.Gone && x.Island == p.Island) { x.St.Sleeping = false; x.St.LinearVelocity += dv0; }
            return;
        }
        float M = TotalMass, hgt = Math.Clamp((at.Y - _pos.Y) / (1.8f * Scale), 0f, 1.05f);
        float lever = hgt > 0.55f ? 0.92f + 0.45f * (hgt - 0.55f) / 0.45f : Mathf.Lerp(0.28f, 0.92f, hgt / 0.55f);
        float share = MathF.Min(J, p.Mass * 6.5f * MathF.Sqrt(Scale));
        p.St.ApplyImpulse(dir * share, (at - p.P1).LimitLength(0.16f * Scale));
        float weak = Math.Clamp(J / (p.Mass * 14f), 0.10f, 1f);
        p.Weak = MathF.Max(p.Weak, weak);
        if (p.Up != null) p.Up.Weak = MathF.Max(p.Up.Weak, weak * 0.55f);
        foreach (var k in p.Kids) k.Weak = MathF.Max(k.Weak, weak * 0.65f);
        Vector3 dv = dir * (J / M);
        Vector3 torque = (at - ChestPos).Cross(dir * J);
        _travV += MathF.Min(J / M * 420f, 3200f); Compression = MathF.Min(1f, Compression + MathF.Min(0.9f, J / M * 0.22f));
        if (State == Mode.Up)
        {
            _balV += dv.Flat() * lever;
            _twistV += Math.Clamp(torque.Y / (1.1f * Scale * Scale * Spec.MassK) * 0.9f, -9f, 9f);
            if (Rig.IsLeg(p.S))
            {
                int side = Rig.IsLeft(p.S) ? 0 : 1;
                _buckle[side] = MathF.Min(1.6f, _buckle[side] + J / (70f * Spec.MassK));
                if (_step[side] < 0) _foot[side] += dv.Flat() * 0.22f;
            }
            if (_atk >= 0 && (J / M * lever > 0.42f || (Rig.IsArm(p.S) && (Rig.IsLeft(p.S) ? 0 : 1) == _atkArm && J > 8f * Spec.MassK))) _atk = -1;
            // a truly violent hit takes the walker off its feet at once
            if (J / M * lever > 1.75f * MathF.Sqrt(Scale)) { _balV = Vector3.Zero; Fall(); Launch(dir, at, J - share, 1f); }
        }
        else
        {
            if (State == Mode.Rise && J / M > 0.26f) Fall();
            Launch(dir, at, J - share, 1f);
        }
    }

    void Launch(Vector3 dir, Vector3 at, float J, float k)
    {
        if (J <= 0) return;
        Vector3 com = Vector3.Zero; foreach (var x in Parts) if (!x.Gone && x.Island == 0) com += x.P1 * x.Mass; com /= TotalMass;
        Vector3 dv = dir * MathF.Min(J / TotalMass * k, 24f);
        float I = TotalMass * 0.16f * Scale * Scale; Vector3 w = ((at - com).Cross(dir * J) / I * 0.55f).LimitLength(9f);
        foreach (var x in Parts)
        {
            if (x.Gone || x.Island != 0) continue;
            x.St.Sleeping = false; x.St.LinearVelocity += dv + w.Cross(x.P1 - com); x.St.AngularVelocity += w * 0.6f;
        }
    }

    // ---- hits --------------------------------------------------------------------------------

    public bool VestStops(Part p, WeaponId gun) => Spec.Type == WalkerType.Armored && p.Island == 0 && Rig.IsTorso(p.S) && gun != WeaponId.Magnum5000;

    /// <summary>Apply an operation to every connected section that reaches within r of a world point.</summary>
    void Near(Part src, Vector3 at, float r, Action<Part, Vector3> op)
    {
        foreach (var p in Parts.ToArray())
        {
            if (p.Gone || p.Island != src.Island) continue;
            if ((p.P - at).LengthSquared() > (p.Radius + r + 0.05f * Scale) * (p.Radius + r + 0.05f * Scale)) continue;
            Vector3 q = p.ToRest(at);
            if (p != src && p.Base.Tri(p.Base.D, q) > r / Scale + p.Base.H * 1.5f) continue;
            op(p, q);
        }
    }

    Vector3 Down(Part p) => p.DirToRest(Vector3.Down);

    /// <summary>A round (or fist-sized fragment of one) that stops in this walker.</summary>
    public void HitNormal(Part p, Vector3 at, Vector3 dir, WeaponId gun, float J, float damage, float channel)
    {
        if (p.Island == 0) Hits++;
        float c = MathF.Cbrt(J), inv = 1f / Scale; bool head = p.S == 3;
        Vector3 end = at + dir * ((0.030f + 0.017f * c) * MathF.Sqrt(Scale));
        float dr = 0.016f + 0.0060f * c, dd = Math.Clamp(0.0035f + 0.0036f * c, 0.008f, 0.040f), pit = 0.0055f + 0.0021f * c, tr = (0.008f + 0.0035f * c) * (head ? 2.0f : 1f);
        float seed = R01() * 9;
        Near(p, at, dr * 1.4f, (q, r) =>
        {
            var st = q.Damage(); Vector3 dn = q.DirToRest(dir);
            st.Dent(r, dn, dr * inv, dd * inv);
            Vector3 pc = r + dn * (dd * 0.8f * inv);
            if (channel > 0) st.Carve(new CapsuleCarve { A = r - dn * 0.02f, B = r + dn * (channel * inv), R = (0.0085f + 0.0026f * c) * inv, Rough = 0.003f, Seed = seed });
            else st.Carve(new SphereCarve { C = pc, R = pit * inv, Rough = 0.004f, Seed = seed });
            st.Stain(r, (pit * 1.6f + 0.006f) * inv, 1f, Down(q), RR(0.05f, 0.14f), 0.9f);
            FlexMm = MathF.Max(FlexMm, st.DentMm * Scale);
        });
        Near(p, (at + end) * 0.5f, (end - at).Length() * 0.5f + tr, (q, r) => q.Damage().Trauma(q.ToRest(at), q.ToRest(end), tr * inv));
        NoteMuscle(p, at, dir);
        StressBone(p, at, dir, J);
        Fx.BloodBurst(at, -dir + Vector3.Up * 0.3f, (int)(5 + c * 3.2f), 1.6f + c * 0.25f, 0.65f);
        Sfx.At(head ? Snd.HitHead : J > 60 ? Snd.HitHeavy : Snd.HitFlesh, at, head ? 0 : -2, RR(0.9f, 1.12f));
        StartBleeding(p, p.ToRest(at), 0.12f + c * 0.07f);
        float dmg = damage * LocMult(p.S) * Fresh(p);
        Afterwards(p, at, dir, J, dmg, 0.020f);
        Tear(p, at, dir, J);
    }

    /// <summary>A piercing round crosses this walker from one side to the other.</summary>
    public void PierceThrough(List<PartHit> run, Vector3 o, Vector3 dir, WeaponId gun, float J, float damage)
    {
        if (run[0].Part.Island == 0) { Hits++; Exits++; }
        float c = MathF.Cbrt(J), inv = 1f / Scale, r0 = 0.0085f + 0.0028f * c, seed = R01() * 9;
        Vector3 a = o + dir * run[0].In, b = o + dir * run[^1].Out, a2 = a - dir * 0.035f * Scale, b2 = b + dir * 0.035f * Scale;
        Part main = run[0].Part; float best = -1; foreach (var h in run) if (LocMult(h.Part.S) > best) { best = LocMult(h.Part.S); main = h.Part; }
        float len = (b2 - a2).Length();
        Near(main, (a2 + b2) * 0.5f, len * 0.5f + r0, (q, r) =>
        {
            var st = q.Damage(); Vector3 ra = q.ToRest(a2), rb = q.ToRest(b2);
            st.Carve(new CapsuleCarve { A = ra, B = rb, R = r0 * inv, Rough = 0.0028f, Seed = seed });
            st.Trauma(ra, rb, (r0 * 1.7f + (q.S == 3 ? 0.012f : 0)) * inv);
            st.Stain(q.ToRest(a), (r0 * 1.5f + 0.004f) * inv, 1f, Down(q), RR(0.05f, 0.15f), 0.4f);
            st.Stain(q.ToRest(b), (r0 * 2.0f + 0.008f) * inv, 1f, Down(q), RR(0.08f, 0.20f), 0.4f);
        });
        NoteMuscle(main, a, dir);
        foreach (var h in run) StressBone(h.Part, a, dir, J * 0.8f);
        Fx.BloodBurst(b, dir, (int)(9 + c * 4.5f), 3.2f + c * 0.35f, 0.38f); Fx.BloodBurst(a, -dir, (int)(3 + c * 1.5f), 1.5f, 0.6f);
        if (c > 3.5f) Fx.Fragments(b, dir, 1 + (int)(c * 0.35f), 0.016f, this);
        Sfx.At(main.S == 3 ? Snd.HitHead : J > 60 ? Snd.HitHeavy : Snd.HitFlesh, a, 0, RR(0.95f, 1.15f));
        StartBleeding(main, main.ToRest(b), 0.35f + c * 0.10f);
        float dmg = damage * best * 1.10f * Fresh(main);
        Afterwards(main, a, dir, J, dmg, 0.042f);
        foreach (var h in run) Structure(h.Part, dir * MathF.Min(J / 40f, 8f));
        Tear(main, a, dir, J * 0.75f);
    }

    /// <summary>A direct explosive hit scoops out a cavity.</summary>
    public void Cavity(Part p, Vector3 at, Vector3 dir, WeaponId gun, float J, float damage)
    {
        if (p.Island == 0) Hits++;
        float c = MathF.Cbrt(J), inv = 1f / Scale, R = 0.0138f * c * (Scale > 1.5f ? 1.12f : 1f), seed = R01() * 9;
        Vector3 ctr = at + dir * (R * 0.42f); int removed = 0;
        var touched = new List<Part>();
        Near(p, ctr, R * 1.2f, (q, r) =>
        {
            var st = q.Damage();
            removed += st.Carve(new SphereCarve { C = r, R = R * inv, Rough = 0.20f * R * inv, Seed = seed });
            st.Trauma(r, r + new Vector3(0, 0.0005f, 0), R * 1.38f * inv);
            st.Stain(r, R * 1.35f * inv, 1f, Down(q), RR(0.08f, 0.2f), 0.7f);
            touched.Add(q);
        });
        NoteMuscle(p, at, dir);
        foreach (var q in touched) StressBone(q, at, dir, J * 0.5f);
        int chunks = Math.Clamp((int)(removed * 0.004f) + (int)(R * 60f), 3, 26);
        Fx.Fragments(at, -dir + Vector3.Up * 0.6f, chunks, 0.018f + R * 0.16f, this);
        Fx.BloodBurst(at, -dir + Vector3.Up * 0.4f, (int)(20 + c * 6f), 3.5f + c * 0.2f, 0.95f);
        Fx.Mist(at, -dir, 0.25f + R * 2f);
        Sfx.At(Snd.Splat, at, 1, RR(0.85f, 1.1f));
        StartBleeding(p, p.ToRest(ctr + dir * R * 0.5f), 1.0f + c * 0.10f);
        float dmg = damage * LocMult(p.S) * 1.7f * Fresh(p);
        Vector3 push = dir * MathF.Min(J / 60f, 10f);
        foreach (var q in touched)
        {
            if (q.Gone) continue;
            foreach (var (pt, size) in q.Dmg.RemoveIslands()) Fx.Fragments(q.ToWorld(pt), push, 1 + Math.Min(3, size / 150), 0.012f + 0.008f * MathF.Cbrt(size / 40f), this);
        }
        Afterwards(p, at, dir, J, dmg, 0.055f);
        foreach (var q in touched) Structure(q, push);
        UpdateMuscles();
    }

    /// <summary>Knife contact. A slash opens a long shallow cut, a stab a narrow deep one.</summary>
    public void Blade(Part p, Vector3 at, Vector3 dir, Vector3 along, bool stab, float J, float damage)
    {
        if (p.Island == 0) Hits++;
        float inv = 1f / Scale, seed = R01() * 9;
        if (stab)
        {
            Vector3 end = at + dir * 0.125f;
            Near(p, (at + end) * 0.5f, 0.08f, (q, r) =>
            {
                var st = q.Damage(); st.Carve(new CapsuleCarve { A = q.ToRest(at - dir * 0.02f), B = q.ToRest(end), R = 0.0095f * inv, Rough = 0.002f, Seed = seed });
                st.Trauma(q.ToRest(at), q.ToRest(end), 0.017f * inv); st.Stain(q.ToRest(at), 0.022f * inv, 1f, Down(q), 0.15f, 0.2f);
            });
        }
        else
        {
            Vector3 a = at - along * 0.085f + dir * 0.004f, b = at + along * 0.085f + dir * 0.004f;
            Near(p, at, 0.10f, (q, r) =>
            {
                var st = q.Damage(); st.Carve(new CapsuleCarve { A = q.ToRest(a), B = q.ToRest(b), R = 0.0125f * inv, Rough = 0.003f, Seed = seed });
                st.Trauma(q.ToRest(a), q.ToRest(b), 0.024f * inv);
                for (int i = -2; i <= 2; i++) st.Stain(q.ToRest(at + along * (0.036f * i)), 0.013f * inv, 1f, Down(q), RR(0.04f, 0.14f), 0.1f);
            });
        }
        NoteMuscle(p, at, dir);
        Fx.BloodBurst(at, stab ? -dir : along - dir * 0.3f, stab ? 12 : 18, stab ? 1.6f : 2.6f, 0.5f);
        StartBleeding(p, p.ToRest(at), stab ? 0.7f : 0.45f);
        Afterwards(p, at, dir, J, damage * LocMult(p.S) * (stab ? 1.35f : 1f) * Fresh(p), stab ? 0.05f : 0.035f);
        Structure(p, dir);
    }

    /// <summary>Splash from an explosion nearby (not the direct hit). falloff is 1 at the centre and 0 at the edge.</summary>
    public void Splash(Part p, Vector3 from, float falloff, float J, float damage)
    {
        Vector3 d = p.P - from; d = d.LengthSquared() > 1e-5f ? d.Normalized() : Vector3.Up; d = (d + Vector3.Up * 0.25f).Normalized();
        Vector3 at = p.P - d * p.Radius * 0.35f;
        if (p.Island == 0) Hits++;
        bool vest = Spec.Type == WalkerType.Armored && Rig.IsTorso(p.S) && p.Island == 0;
        if (!vest)
        {
            float r = 0.03f + 0.05f * falloff;
            Near(p, at, r, (q, rp) => { var st = q.Damage(); st.Stain(rp, r / Scale, 0.75f, Down(q), 0.05f, 1f); st.Trauma(rp, q.ToRest(at + d * 0.05f), (0.012f + 0.02f * falloff) / Scale); });
        }
        Afterwards(p, at, d, J * falloff, vest ? damage * falloff * 0.12f : damage * falloff * MathF.Max(0.5f, MathF.Min(LocMult(p.S), 1.2f)), vest ? 0 : 0.03f);
        UpdateMuscles();
    }

    /// <summary>Damaged areas give way more easily.</summary>
    static float Fresh(Part p) => 1f + 0.35f * (1f - p.VolumeLeft) + (p.Dmg != null && p.Dmg.WeakestSlice(out _) < 0.75f ? 0.12f : 0f);

    void Afterwards(Part p, Vector3 at, Vector3 dir, float J, float dmg, float bleedK)
    {
        bool main = p.Island == 0;
        FrameLeft = p.Gone || p.Dmg == null ? FrameLeft : MathF.Min(1f, p.Dmg.WeakestSlice(out _));
        if (main && !Dead)
        {
            BleedRate += dmg * bleedK; UpdateMuscles();
            if (p.S == 3)
            {
                float before = OrganLeft(Tis.Brain); _daze += J / 34f + dmg / 55f;
                Lose(dmg);
                if (!Dead && (_daze >= 1f || before < 0.86f)) { _daze = 0; KnockOut(); }
            }
            else Lose(dmg);
            if (!Dead && (OrganLeft(Tis.Heart) < 0.52f || OrganLeft(Tis.Brain) <= 0.36f)) Die();
        }
        Shove(p, at, dir, J);
        Mgr.Selected = this;
    }

    void StressBone(Part p, Vector3 at, Vector3 dir, float J)
    {
        int s = p.S; if (p.Island != 0 || Fractured[s]) return;
        // only counts when the path meets bone
        Vector3 a = p.ToRest(at), d = p.DirToRest(dir); bool bone = false;
        for (int i = 0; i < 26 && !bone; i++) { int k = p.Base.Nearest(a + d * (i * 0.006f)); if (k >= 0 && p.Base.Label[k] == Tis.Bone) bone = true; }
        if (!bone) return;
        _bone[s] += J / (BoneStrength[s] * MathF.Pow(Scale, 1.5f));
        if (_bone[s] < 1f) return;
        Fractured[s] = true;
        Sfx.At(Snd.BoneBreak, at, 0, RR(0.9f, 1.15f));
        if (Rig.IsLeg(s) && s is not (12 or 15) && State == Mode.Up) _buckle[Rig.IsLeft(s) ? 0 : 1] = 1.3f;
    }

    void NoteMuscle(Part p, Vector3 at, Vector3 dir)
    {
        int m = p.S switch { 4 or 7 => 0, 5 or 8 => 2, 10 or 13 => 4, _ => -1 }; if (m < 0 || p.Gone || p.Dmg == null) return;
        Vector3 a = p.ToRest(at), d = p.DirToRest(dir);
        for (int i = 0; i < 24; i++)
        {
            int k = p.Base.Nearest(a + d * (i * 0.005f)); if (k < 0) continue;
            byte l = p.Base.Label[k]; if (l != Tis.MusA && l != Tis.MusB) continue;
            int w = l == Tis.MusA ? 0 : 1;
            LastMuscle = (Rig.IsLeft(p.S) ? 0 : 6) + m + w;
            MuscleSlice = p.Dmg.MuscleAt(w, p.Base.Slice[k]); MusclePeak = p.Dmg.MusclePeak(w, out _);
            return;
        }
    }

    public void UpdateMuscles()
    {
        for (int side = 0; side < 2; side++)
        {
            int ua = side == 0 ? 4 : 7, th = side == 0 ? 10 : 13, o = side * 6;
            Pair(ua, o, Whole(ua) && Has(ua + 1)); Pair(ua + 1, o + 2, Whole(ua) && Whole(ua + 1) && Has(ua + 2)); Pair(th, o + 4, Whole(th) && Has(th + 1));
        }
        void Pair(int s, int m, bool attached)
        {
            var st = Main[s].Dmg;
            for (int w = 0; w < 2; w++)
            {
                if (MuscleFailed[m + w]) continue;
                if (!attached || (st != null && st.MusclePeak(w, out _) >= MuscleThreshold)) { MuscleFailed[m + w] = true; if (m + w is 4 or 10 && State == Mode.Up) _buckle[m / 6] = MathF.Max(_buckle[m / 6], 0.9f); }
            }
        }
        if (LastMuscle >= 0)
        {
            int side = LastMuscle / 6, m = LastMuscle % 6, s = (side == 0 ? 4 : 7) + m / 2; if (m >= 4) s = side == 0 ? 10 : 13;
            if (Main[s].Dmg != null) MusclePeak = MathF.Max(MusclePeak, Main[s].Dmg.MusclePeak(m % 2, out _));
        }
    }

    /// <summary>Brute force: impacts beyond what the remaining material can carry tear the section away.</summary>
    void Tear(Part p, Vector3 at, Vector3 dir, float J)
    {
        if (p.Gone || Strength[p.S] > 1e8f || (p.Island != 0 && p.Up == null && p.Kids.Count == 0)) return;
        float support = p.Dmg == null ? 1f : MathF.Max(0.12f, p.Dmg.WeakestSlice(out _));
        float need = Strength[p.S] * support * MathF.Pow(Scale, 1.6f);
        if (J < need) return;
        Vector3 push = dir * MathF.Min(J / 70f, 11f);
        if (p.S == 3 && J > need * 1.7f) { DestroyPart(p, push); AfterLoss(); return; }
        var b = p.Base; float ax = (p.ToRest(at) - b.AxO).Dot(b.Ax), lo = b.FirstSlice * ChunkBase.SliceH, hi = (b.LastSlice + 1) * ChunkBase.SliceH, u = (ax - lo) / MathF.Max(hi - lo, 0.01f);
        if (p.S == 3 || u < 0.24f || p.S is 6 or 9 or 12 or 15) { if (p.Up != null) SeverJoint(p, push); }
        else if (u > 0.80f && p.Kids.Count > 0) SeverJoint(p.Kids[0], push);
        else CutSection(p, ax, push);
        AfterLoss();
    }

    /// <summary>Check whether what is left of a section can still hold together and carry its neighbours.</summary>
    void Structure(Part p, Vector3 push)
    {
        if (p.Gone || p.Dmg == null) return;
        if (p.VolumeLeft < (p.Split ? 0.05f : 0.15f)) { DestroyPart(p, push); AfterLoss(); return; }
        foreach (var k in p.Kids.ToArray())
        {
            Vector3 j = Rig.Joint[k.S]; float r = k.S is 6 or 9 or 12 or 15 ? 0.030f : 0.045f;
            float a = p.Dmg.SupportNear(j, r), b = k.Dmg == null ? 1f : k.Dmg.SupportNear(j, r);
            if (MathF.Min(a, b) < 0.20f) { SeverJoint(k, push); AfterLoss(); }
        }
        if (p.Gone) return;
        if (p.Up != null)
        {
            Vector3 j = Rig.Joint[p.S]; float r = p.S is 6 or 9 or 12 or 15 ? 0.030f : 0.045f;
            float a = p.Dmg.SupportNear(j, r), b = p.Up.Dmg == null ? 1f : p.Up.Dmg.SupportNear(j, r);
            if (MathF.Min(a, b) < 0.20f) { SeverJoint(p, push); AfterLoss(); return; }
        }
        if (p.Split) return;
        float w = p.Dmg.WeakestSlice(out int k0);
        if (w >= 0.15f || k0 < 0) return;
        // middle of the gap
        int k1 = k0; var bs = p.Base; while (k1 < bs.LastSlice && p.Dmg.Solid[k1 + 1] < bs.SolidPerSlice[k1 + 1] * 0.15f) k1++;
        CutSection(p, ((k0 + k1) * 0.5f + 0.5f) * ChunkBase.SliceH, push); AfterLoss();
    }

    void OnSeparated(Part piece, Part stump) { }

    /// <summary>Consequences of missing sections.</summary>
    void AfterLoss()
    {
        UpdateMuscles();
        if (Dead) return;
        bool core = Has(3) && Has(1) && Has(0) && Whole(3) && Whole(2) && Whole(1) && Whole(0);
        if (!core) { Condition = 0; Die(); return; }
        float loss = 0, bleed = 0;
        for (int s = 4; s < 16; s++)
        {
            bool gone = !Has(s) || !Whole(s);
            if (!gone || _lost[s]) continue;
            _lost[s] = true;
            loss += s switch { 4 or 7 => 9f, 5 or 8 => 6f, 6 or 9 => 3f, 10 or 13 => 14f, 11 or 14 => 8f, _ => 4f };
            bleed += s switch { 4 or 7 => 1.2f, 5 or 8 => 0.7f, 6 or 9 => 0.3f, 10 or 13 => 1.7f, 11 or 14 => 0.9f, _ => 0.4f };
        }
        BleedRate += bleed; Lose(loss);
        if (!Dead && State != Mode.Down && (!LegAttached(0) || !LegAttached(1))) Fall();
    }
    readonly bool[] _lost = new bool[Rig.N];

    // ---- read-out ----------------------------------------------------------------------------

    public void Fill(SubjectReadout r)
    {
        r.Number = Number; r.Type = Spec.Type;
        string f = ""; for (int i = 0; i < Rig.N; i++) if (Fractured[i]) f += (f.Length > 0 ? ", " : "") + Rig.Names[i];
        r.Fractures = f.Length == 0 ? "None" : f;
        r.BodiesLeft = BodiesLeft; r.BodiesTotal = Rig.N; r.Separations = Separations; r.Feet = FeetDown;
        r.FailedMuscles = FailedCount; r.MuscleName = MuscleName; r.MuscleSlice = MuscleSlice; r.MusclePeak = MusclePeak; r.MuscleOn = LastMuscle < 0 || !MuscleFailed[LastMuscle];
        r.CurlLeft = CurlL; r.CurlRight = CurlR; r.FlexActive = FlexActive; r.CurlActive = CurlActive;
        r.Hits = Hits; r.Fragments = Fx.FragmentCount(this); r.Frame = FrameLeft; r.FlexMm = FlexMm; r.Impulse = LastImpulse;
        r.Heart = OrganLeft(Tis.Heart); r.LungL = OrganLeft(Tis.LungL); r.LungR = OrganLeft(Tis.LungR); r.Brain = OrganLeft(Tis.Brain); r.Liver = OrganLeft(Tis.Liver);
        r.Stamina = Dead ? 0 : Stamina; r.TravelMm = MathF.Abs(TravelMm); r.Compression = Compression;
    }
}
