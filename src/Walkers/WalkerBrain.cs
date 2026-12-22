using System;
using System.Collections.Generic;
using Godot;

namespace Nightglass;

/// <summary>What walkers can perceive of the player.</summary>
public struct PlayerView
{
    public Vector3 Pos, Eye, Vel; public float Radius; public bool Flex, Curl;
}

public sealed partial class Walker
{
    public enum Mode { Up, Down, Rise }
    public Mode State = Mode.Up;

    // locomotion
    Vector3 _pos, _vel, _stag, _dir; float _yaw, _pelvisH = 0.94f, _t, _speedK, _losT; bool _los = true;
    readonly Vector3[] _foot = new Vector3[2], _from = new Vector3[2]; readonly float[] _step = { -1, -1 }, _footYaw = new float[2], _lift = new float[2], _pitch = new float[2];
    int _drag; float _dragK, _lean, _tiltRoll, _tiltPitch, _phase; readonly float[] _reachA = new float[2];
    // balance: offset of the body from its support and its velocity (inverted pendulum)
    Vector3 _bal, _balV; float _twist, _twistV; readonly float[] _buckle = new float[2];
    // attack
    float _atk = -1, _nextAtk; int _atkArm; bool _atkDone; Vector3 _commit; readonly Vector3[] _hand = new Vector3[2]; readonly bool[] _handInit = new bool[2];
    // down / rise
    float _downT, _still, _rise, _riseDur, _ko, _minDown; bool _prone, _landed; readonly Vector3[] _riseFoot = new Vector3[2];
    float _voiceT, _twitchT, _flex, _curl;
    public float CurlL = 0.35f, CurlR = 0.35f;
    public bool FlexActive, CurlActive;

    public Vector3 Pos => _pos;
    public float KnockoutLeft => MathF.Max(0, _ko);
    public bool Upright => State == Mode.Up;
    public int AttackArm => _atkArm;
    public float BodyRadius => 0.27f * Scale;

    public WalkerStatus Status
    {
        get
        {
            if (Dead) return WalkerStatus.Dead;
            if (Incapacitated) return WalkerStatus.Incapacitated;
            if (_ko > 0) return WalkerStatus.KnockedOut;
            if (State == Mode.Down) return WalkerStatus.Down;
            if (State == Mode.Rise) return WalkerStatus.GettingUp;
            if (_atk >= 0) return WalkerStatus.Attacking;
            return !Passive && _vel.LengthSquared() > 0.03f ? WalkerStatus.Approaching : WalkerStatus.Standing;
        }
    }

    void InitBrain(Vector3 pos, float yaw)
    {
        _pos = pos; _yaw = yaw; _dir = PoseSolver.Yaw(yaw) * Vector3.Forward;
        _drag = _rng.Next(2); _dragK = Spec.Type == WalkerType.Runner ? RR(0.0f, 0.35f) : RR(0.45f, 1f);
        _speedK = RR(0.90f, 1.10f); _lean = RR(0.06f, 0.20f); _tiltRoll = RR(0.10f, 0.32f) * (_rng.Next(2) == 0 ? -1 : 1); _tiltPitch = RR(-0.08f, 0.14f);
        _reachA[0] = RR(0.15f, 1f); _reachA[1] = 1.15f - _reachA[0]; _phase = RR(0, 10); _voiceT = RR(0.5f, 6f);
        for (int i = 0; i < 2; i++) { _foot[i] = Home(i); _footYaw[i] = yaw; }
        BuildPose(1f / 60f, default);
    }

    Vector3 Home(int i) => _pos + PoseSolver.Yaw(_yaw) * new Vector3((i == 0 ? -1 : 1) * 0.112f * Scale, 0, 0.012f * Scale);

    // ---- abilities ---------------------------------------------------------------------------

    bool Has(int s) => !Main[s].Gone && Main[s].Island == 0;
    bool Whole(int s)
    {
        if (!Has(s)) return false;
        foreach (var x in Parts) if (x.S == s && x.Split) return false;
        return true;
    }

    public bool ArmUsable(int side)
    {
        int a = side == 0 ? 4 : 7, m = side * 6;
        return Whole(a) && Whole(a + 1) && Has(a + 2) && !MuscleFailed[m] && !MuscleFailed[m + 1] && !Fractured[a] && !Fractured[a + 1];
    }
    bool ArmLoose(int side) { int a = side == 0 ? 4 : 7, m = side * 6; return !Has(a) || Fractured[a] || (MuscleFailed[m] && MuscleFailed[m + 1]); }

    public bool LegAttached(int side) { int a = side == 0 ? 10 : 13; return Whole(a) && Whole(a + 1); }
    public bool LegSupports(int side)
    {
        int a = side == 0 ? 10 : 13, m = side * 6;
        return LegAttached(side) && Has(a + 2) && !MuscleFailed[m + 4] && !Fractured[a] && !Fractured[a + 1];
    }

    public int SupportCount => (LegSupports(0) ? 1 : 0) + (LegSupports(1) ? 1 : 0);
    public int FeetDown
    {
        get
        {
            if (State == Mode.Down) return 0;
            int n = 0; for (int i = 0; i < 2; i++) if (LegSupports(i) && _step[i] < 0) n++;
            return n;
        }
    }

    bool CanStand => !Dead && Has(0) && Has(1) && Has(3) && LegAttached(0) && LegAttached(1) && SupportCount >= 1 && OrganLeft(Tis.Brain) > 0.45f;

    // ---- per-tick update ---------------------------------------------------------------------

    public void Tick(float dt, in PlayerView pl)
    {
        _t += dt;
        Vitals(dt);
        FlexActive = pl.Flex; CurlActive = pl.Curl;
        _flex = MathExt.Damp(_flex, pl.Flex ? 1 : 0, 9, dt); _curl = MathExt.Damp(_curl, pl.Curl ? 1 : 0, 12, dt);
        UpdateHands(dt);
        foreach (var p in Parts) if (p.Weak > 0) p.Weak = MathF.Max(0, p.Weak - dt * 2.1f);
        switch (State)
        {
            case Mode.Up: Locomote(dt, pl); if (State == Mode.Up) Balance(dt); break;
            case Mode.Down: DownTick(dt); break;
            case Mode.Rise: RiseTick(dt); break;
        }
        if (State != Mode.Down) { BuildPose(dt, pl); Track(dt); }
        else Limp(dt, pl.Flex);
        Voice(dt);
        BleedTick(dt);
    }

    void UpdateHands(float dt)
    {
        for (int i = 0; i < 2; i++)
        {
            bool close = !MuscleFailed[i * 6 + 2], open = !MuscleFailed[i * 6 + 3];
            float rest = Dead || _ko > 0 ? 0.28f : _atk >= 0 && _atkArm == i ? 0.42f : 0.30f + 0.10f * MathF.Sin(_t * 1.3f + i * 2 + _phase);
            float want = Mathf.Lerp(rest, 1f, close && !Dead && _ko <= 0 ? _curl : 0);
            if (!close) want = MathF.Min(want, 0.10f);
            if (!open) want = MathF.Max(want, 0.62f);
            if (!close && !open) want = 0.22f;
            if (i == 0) CurlL = MathExt.Damp(CurlL, want, 9, dt); else CurlR = MathExt.Damp(CurlR, want, 9, dt);
        }
    }

    void Locomote(float dt, in PlayerView pl)
    {
        Vector3 to = (pl.Pos - _pos).Flat(); float dist = to.Length(); Vector3 pd = dist > 1e-3f ? to / dist : _dir;
        Vector3 want = Vector3.Zero; float wantYaw = _yaw;
        float runner = Spec.Type == WalkerType.Runner ? 1 : 0;
        if (!Passive)
        {
            _losT -= dt;
            if (_losT <= 0) { _losT = RR(0.12f, 0.22f); _los = !Mgr.World.Blocked(_pos + Vector3.Up * 0.9f, pl.Pos + Vector3.Up * 0.9f) && !Mgr.World.Blocked(_pos + Vector3.Up * 0.5f, pl.Pos + Vector3.Up * 0.5f); }
            Vector3 dir = pd;
            if (!_los) { var f = Mgr.Flow(Scale).Dir(_pos); if (f != Vector3.Zero) dir = f; }
            // keep clear of one another, stepping around walkers that are in front
            Vector3 sep = Vector3.Zero;
            foreach (var o in Mgr.Walkers)
            {
                if (o == this) continue;
                Vector3 q = o.State != Mode.Down ? o._pos : o.ChestPos.Flat();
                Vector3 d = (_pos - q).Flat(); float l = d.Length(), r = (BodyRadius + o.BodyRadius) * (o.State == Mode.Down ? 1.2f : 1.65f);
                if (l > r || l < 1e-3f) continue;
                float k = 1f - l / r; d /= l;
                Vector3 side = new(-d.Z, 0, d.X); if (side.Dot(dir) < 0) side = -side;
                sep += d * k * 1.5f + side * k * 0.8f;
            }
            float leg = SupportCount == 2 ? 1f : 0.46f;
            float coord = OrganLeft(Tis.Brain);
            float sp = Spec.Speed * _speedK * leg * (0.5f + 0.5f * Stamina) * (0.7f + 0.3f * coord);
            sp *= 1f - (1f - runner) * 0.22f * MathF.Max(0, MathF.Sin(_t * 1.7f + _phase));       // shambling surge
            float stop = Spec.Reach * 0.72f + pl.Radius * 0.3f;
            float near = MathExt.Smooth((dist - stop) / (0.55f * Scale + runner * 0.7f));
            if (_atk >= 0) near *= _atk < Spec.HitTime ? 0.18f : 0.05f;
            want = dir * (sp * near) + sep * (0.9f * Spec.Speed * (near > 0.02f || _atk < 0 ? 1f : 0.2f));
            float wob = (1f - coord) * 0.9f; want = want.Rotated(Vector3.Up, MathF.Sin(_t * 2.1f + _phase) * wob);
            want = want.LimitLength(sp * 1.15f);
            Vector3 face = _los || dist < 3f ? pd : dir;
            if (_atk >= 0) { face = (_commit - _pos).Flat(); face = face.LengthSquared() > 1e-4f ? face.Normalized() : pd; }
            wantYaw = MathF.Atan2(-face.X, -face.Z);
            _dir = pd;

            float ang = MathF.Abs(MathExt.AngleDiff(_yaw, MathF.Atan2(-pd.X, -pd.Z)));
            if (_atk < 0 && _t >= _nextAtk && dist <= Spec.Reach * 0.97f && ang < 0.45f && _bal.Length() < 0.10f * Scale && _balV.Length() < 0.5f && _los)
            {
                int pref = _rng.Next(2);
                if (!ArmUsable(pref)) pref = 1 - pref;
                if (ArmUsable(pref)) StartAttack(pref, pl);
            }
        }
        if (_atk >= 0) AttackTick(dt, pl);

        float acc = (2.6f + runner * 4.2f) * (want.LengthSquared() < _vel.LengthSquared() ? 1.7f : 1f);
        Vector3 dv = want - _vel; float dl = dv.Length(), mx = acc * dt; _vel += dl > mx ? dv * (mx / dl) : dv;
        float turn = (2.5f + runner * 2.5f) / MathF.Sqrt(Scale);
        _yaw += Math.Clamp(MathExt.AngleDiff(_yaw, wantYaw) * 5f, -turn, turn) * dt;
        Vector3 np = _pos + _vel * dt;
        np = Mgr.World.Resolve(np, BodyRadius, 0.05f, 1.7f * Scale);
        // do not walk through the player
        Vector3 off = (np - pl.Pos).Flat(); float ol = off.Length(), minD = BodyRadius * 0.8f + pl.Radius;
        if (ol < minD && ol > 1e-3f) np = pl.Pos + off * (minD / ol);
        np.Y = 0; _pos = np;
        Steps(dt);
    }

    void Steps(float dt)
    {
        Vector3 mv = _vel + _stag; float sp = mv.Length();
        bool moving = sp > 0.12f;
        float dur = (Spec.Type == WalkerType.Runner ? 0.27f : 0.44f) * MathF.Sqrt(Scale) * Math.Clamp(1.15f - 0.12f * sp / Scale, 0.55f, 1.1f);
        if (_stag.Length() > 0.5f) dur *= 0.6f;
        Vector3 md = moving ? mv / sp : Vector3.Zero;
        for (int i = 0; i < 2; i++)
        {
            float d = dur * (i == _drag ? 1f + 0.22f * _dragK : 1f);
            Vector3 home = Home(i); bool good = LegSupports(i);
            if (_step[i] < 0)
            {
                Vector3 e = _foot[i] - home; float ahead = e.Dot(md), lat = (e - md * ahead).Length();
                bool other = _step[1 - i] < 0 || _step[1 - i] > 0.82f;
                float trig = MathF.Max(sp * dur * 0.5f, 0.05f * Scale) * (i == _drag ? 1.1f : 1f);
                float yawErr = MathF.Abs(MathExt.AngleDiff(_footYaw[i], _yaw));
                bool go = moving ? ahead < -trig || lat > 0.17f * Scale : e.Length() > 0.10f * Scale || yawErr > 0.45f;
                if (other && go) { _step[i] = 0; _from[i] = _foot[i]; }
            }
            if (_step[i] >= 0)
            {
                _step[i] += dt / d;
                float u = MathF.Min(_step[i], 1), k = MathExt.Smooth(u);
                Vector3 land = home + mv * (d * (1 - u) + dur * 0.5f);
                Vector3 rel = land - home; float ml = 0.46f * Scale; if (rel.Length() > ml) land = home + rel * (ml / rel.Length());
                Vector3 np = _from[i].Lerp(land, k); np.Y = 0; _foot[i] = np;
                float lift = (Spec.Type == WalkerType.Runner ? 0.13f : 0.062f) * (i == _drag ? 1f - 0.82f * _dragK : 1f) * (good ? 1 : 0.1f);
                _lift[i] = lift * MathF.Sin(u * MathF.PI) * Scale;
                _pitch[i] = Mathf.Lerp(0.55f, -0.22f, u) * (1 - MathF.Pow(2 * u - 1, 4)) * (i == _drag ? 1.2f : 1f);
                _footYaw[i] += MathExt.AngleDiff(_footYaw[i], _yaw + (i == 0 ? 0.10f : -0.10f)) * MathF.Min(1, dt * 12);
                if (_step[i] >= 1)
                {
                    _step[i] = -1; _lift[i] = 0; _pitch[i] = 0;
                    if (sp > 0.05f) StepSound(i);
                }
            }
        }
    }

    void StepSound(int i)
    {
        Vector3 at = _foot[i];
        if (Spec.Type == WalkerType.Giant) { Sfx.At(Snd.StepGiant, at, 2, RR(0.92f, 1.08f)); Mgr.Quake(at, 0.10f); }
        else if (Spec.Type == WalkerType.Runner) Sfx.At(Snd.StepRunner, at, -5, RR(0.92f, 1.1f));
        else if (i == _drag && _dragK > 0.5f) Sfx.At(Snd.StepDrag, at, -9, RR(0.9f, 1.1f));
        else Sfx.At(Snd.StepWalker, at, -7, RR(0.9f, 1.1f));
    }

    // ---- balance -----------------------------------------------------------------------------

    void Balance(float dt)
    {
        float w2 = 9.8f / (1.02f * Scale), w = MathF.Sqrt(w2);
        Vector3 cp = _bal + _balV / w; float cl = cp.Length();
        int sup = SupportCount;
        if (sup == 0 || !LegAttached(0) || !LegAttached(1) || !Has(0) || !Has(1)) { Fall(); return; }
        float thr = 0.50f * Scale * (sup == 2 ? 1f : 0.58f) * (_step[0] >= 0 || _step[1] >= 0 ? 0.90f : 1f) * (0.75f + 0.25f * Stamina) * (0.55f + 0.45f * OrganLeft(Tis.Brain));
        if (cl > thr || MathF.Max(_buckle[0], _buckle[1]) > 1.15f) { Fall(); return; }
        Vector3 ctrl = (-cp * w2 * 2.0f).LimitLength(0.17f * w2 * Scale);
        _balV += (_bal * w2 * 0.9f + ctrl) * dt; _balV *= MathF.Exp(-1.8f * dt);
        _bal += _balV * dt;
        Vector3 rv = cl > 0.045f * Scale ? cp / cl * MathF.Min((cl - 0.045f * Scale) * 7.5f, 2.7f * Scale) : Vector3.Zero;
        _stag = MathExt.Damp(_stag, rv, 13, dt);
        Vector3 np = _pos + _stag * dt; np.Y = 0;
        Vector3 rs = Mgr.World.Resolve(np, BodyRadius, 0.05f, 1.7f * Scale);
        if ((rs - np).LengthSquared() > 1e-6f) _balV *= 0.86f;          // caught by a wall
        _bal -= (rs - _pos).Flat(); if (_bal.Length() > 0.6f * Scale) _bal = _bal.Normalized() * 0.6f * Scale;
        _pos = rs;
        _twistV += (-_twist * 95f - _twistV * 11f) * dt; _twist += _twistV * dt;
        for (int i = 0; i < 2; i++) _buckle[i] = MathF.Max(0, _buckle[i] - dt * 1.7f);
        // a body that has been physically carried away from its stance has lost its footing
        if (Has(2) && (Main[2].P1 - Main[2].TPos).Length() > 0.62f * Scale && _t > 0.6f) Fall();
    }

    public void Fall()
    {
        if (State == Mode.Down) return;
        bool wasUp = State == Mode.Up;
        State = Mode.Down; _downT = 0; _still = 0; _landed = false; _atk = -1; _minDown = RR(0.9f, 1.9f) * MathF.Sqrt(Scale);
        Vector3 v = _balV * 0.9f + _stag * 0.4f;
        foreach (var p in Parts)
        {
            if (p.Gone || p.Island != 0) continue;
            float h = Math.Clamp((p.P1.Y - _pos.Y) / (1.6f * Scale), 0f, 1f);
            p.St.Sleeping = false;
            p.St.LinearVelocity += v * (0.25f + 0.95f * h) * (wasUp ? 1 : 0.3f);
        }
        _bal = _balV = _stag = _vel = Vector3.Zero; _twist = _twistV = 0; _buckle[0] = _buckle[1] = 0; _step[0] = _step[1] = -1;
    }

    /// <summary>Someone (or something heavy) ran or fell into this walker.</summary>
    public void Bump(Vector3 v, float mass)
    {
        float k = mass / (mass + TotalMass) * 1.25f;
        if (State == Mode.Up) { _balV += v.Flat() * k; _twistV += RR(-2, 2) * k * v.Length(); if (_atk >= 0 && k * v.Length() > 0.5f) _atk = -1; }
        else if (State == Mode.Rise && v.Length() * k > 0.35f) Fall();
    }

    // ---- attack ------------------------------------------------------------------------------

    void StartAttack(int arm, in PlayerView pl)
    {
        _atk = 0; _atkArm = arm; _atkDone = false; _commit = pl.Pos; _nextAtk = _t + Spec.Cooldown * (1f + 0.35f * (1f - Stamina));
        Stamina = MathF.Max(0, Stamina - 0.05f);
        if (_rng.Next(3) != 0) Sfx.At(Snd.WalkerAttack, HeadPos, Spec.Type == WalkerType.Giant ? 3 : 0, Spec.Type == WalkerType.Giant ? 0.62f : Spec.Type == WalkerType.Runner ? 1.2f : RR(0.9f, 1.05f));
    }

    void AttackTick(float dt, in PlayerView pl)
    {
        float before = _atk; _atk += dt;
        if (!ArmUsable(_atkArm)) { _atk = -1; return; }
        float ht = Spec.HitTime;
        if (before < ht * 0.72f && _atk >= ht * 0.72f) Sfx.At(Scale > 1.5f ? Snd.SwingGiant : Snd.SwingWalker, _hand[_atkArm], 1, RR(0.92f, 1.08f));
        if (!_atkDone && _atk >= ht)
        {
            _atkDone = true;
            Vector3 d = (pl.Pos - _pos).Flat(), ad = (_commit - _pos).Flat(); float al = ad.Length(); ad = al > 1e-3f ? ad / al : _dir;
            float along = d.Dot(ad), lat = (d - ad * along).Length();
            bool reach = d.Length() <= Spec.Reach + 0.06f * Scale && along > 0 && lat <= 0.40f + 0.12f * (Scale - 1);
            if (reach && !Mgr.World.Blocked(_pos + Vector3.Up * 1.25f, pl.Pos + Vector3.Up * 1.15f)) Mgr.StrikePlayer(this, (ad + d.Normalized()).Normalized(), _atkArm);
        }
        if (_atk > ht + 0.72f * MathF.Sqrt(Scale)) _atk = -1;
    }

    // ---- posture -----------------------------------------------------------------------------

    void BuildPose(float dt, in PlayerView pl)
    {
        Basis yaw = PoseSolver.Yaw(_yaw); Basis inv = yaw.Transposed();
        var p = new PoseIn { Scale = Scale, Root = _pos, Yaw = _yaw };
        float sp = _vel.Length() / Scale, run = Spec.Type == WalkerType.Runner ? 1 : 0;
        float breathe = MathF.Sin(_t * (1.7f + (1 - Stamina) * 2.5f) + _phase) * (0.012f + 0.02f * (1 - Stamina));
        Vector3 lb = inv * _bal / Scale;
        float torso = _lean + 0.10f + 0.06f * sp + 0.09f * run * MathF.Min(sp, 2.5f) * 0.6f;
        float gait = MathF.Sin(_t * 2.6f + _phase);

        p.PelvisPitch = torso * 0.35f - lb.Z * 0.35f;
        p.SpinePitch = torso + breathe - lb.Z * 1.15f + 0.02f * gait;
        p.PelvisRoll = -lb.X * 0.30f; p.SpineRoll = -lb.X * 1.0f + 0.03f * gait * (_dragK + 0.3f);
        p.SpineYaw = _twist + 0.05f * gait; p.PelvisYaw = _twist * 0.25f;
        p.PelvisOff = _bal * 0.62f;
        // weight shifts over the planted foot
        for (int i = 0; i < 2; i++) if (_step[i] >= 0) p.PelvisOff += yaw * new Vector3((i == 0 ? 1 : -1) * 0.030f * Scale * MathF.Sin(MathF.Min(_step[i], 1) * MathF.PI), 0, 0);

        float ph = 0.945f - 0.018f * run - 0.17f * _flex * (KneeFlexOk(0) || KneeFlexOk(1) ? 1 : 0) - 0.15f * MathF.Max(_buckle[0], _buckle[1]);
        if (!LegSupports(0) || !LegSupports(1)) { bool l = !LegSupports(0); ph -= 0.055f; float sg = l ? 1 : -1; p.PelvisRoll += 0.10f * sg; p.SpineRoll -= 0.16f * sg; p.PelvisOff += yaw * new Vector3(0.05f * sg * Scale, 0, 0); }
        p.PelvisRoll += (_buckle[0] - _buckle[1]) * 0.22f;

        // attack twist and lunge
        float ht = Spec.HitTime, wind = 0, swing = 0;
        if (_atk >= 0)
        {
            wind = MathExt.Smooth(_atk / (ht * 0.55f)) * (1 - MathExt.Smooth((_atk - ht * 0.70f) / (ht * 0.30f)));
            swing = MathExt.Smooth((_atk - ht * 0.68f) / (ht * 0.32f)) * (1 - MathExt.Smooth((_atk - ht - 0.14f) / 0.5f));
            float sg = _atkArm == 1 ? 1 : -1;
            p.SpineYaw += sg * (-0.42f * wind + 0.50f * swing); p.SpinePitch += -0.14f * wind + (Scale > 1.5f ? 0.62f : 0.26f) * swing; p.PelvisYaw += sg * (-0.12f * wind + 0.14f * swing);
            ph -= 0.05f * swing + 0.02f * wind; p.PelvisOff += yaw * new Vector3(0, 0, -0.07f * swing * Scale);
        }

        // feet
        Vector3 fl = _foot[0] + Vector3.Up * (0.080f * Scale + _lift[0]), fr = _foot[1] + Vector3.Up * (0.080f * Scale + _lift[1]);
        p.FootPitchL = _pitch[0]; p.FootPitchR = _pitch[1]; p.FootYawL = _footYaw[0]; p.FootYawR = _footYaw[1];

        Vector3 rh0 = default, rh1 = default; float handGround = 0;
        if (State == Mode.Rise)
        {
            float u = _rise;
            ph = Key(u, 0.17f, 0.34f, 0.50f, ph);
            float pit = Key(u, _prone ? 1.32f : -1.05f, 0.95f, 0.80f, torso * 1.3f);
            p.PelvisPitch = pit * (u < 0.35f ? 0.62f : 0.42f); p.SpinePitch = pit - p.PelvisPitch + 0.1f; p.PelvisOff = Vector3.Zero; p.SpineRoll = 0.12f * MathF.Sin(u * 5 + _phase); p.PelvisRoll = 0.08f * MathF.Sin(u * 4);
            float g = MathExt.Smooth(u / 0.42f);
            for (int i = 0; i < 2; i++)
            {
                Vector3 h = Home(i) + yaw * new Vector3((i == 0 ? -1 : 1) * 0.05f * Scale, 0, (i == _drag ? 0.10f : -0.06f) * Scale * (1 - MathExt.Smooth((u - 0.7f) / 0.3f)));
                _foot[i] = _riseFoot[i].Lerp(h, g); _foot[i].Y = 0; _footYaw[i] = _yaw;
            }
            fl = _foot[0] + Vector3.Up * 0.08f * Scale; fr = _foot[1] + Vector3.Up * 0.08f * Scale;
            handGround = 1 - MathExt.Smooth((u - 0.42f) / 0.25f);
            float hz = _prone || u > 0.3f ? -0.34f : 0.22f;
            rh0 = _pos + yaw * new Vector3(-0.27f, 0.07f, hz) * Scale; rh1 = _pos + yaw * new Vector3(0.27f, 0.07f, hz) * Scale;
        }

        // keep the hips within reach of both ankles
        float leg = (Rig.ThighLen + Rig.ShinLen) * 0.990f * Scale;
        Vector3 pb = _pos + p.PelvisOff; float maxH = ph * Scale;
        for (int i = 0; i < 2; i++)
        {
            if (!LegAttached(i)) continue;
            Vector3 hip = pb + yaw * new Vector3((i == 0 ? -1 : 1) * 0.095f * Scale, 0, 0), an = i == 0 ? fl : fr;
            float dh = (hip - an).Flat().Length();
            if (_step[i] < 0) maxH = MathF.Min(maxH, an.Y + MathF.Sqrt(MathF.Max(leg * leg - dh * dh, leg * leg * 0.2f)) + 0.035f * Scale);
        }
        _pelvisH = State == Mode.Rise ? maxH / Scale : MathExt.Damp(_pelvisH, maxH / Scale, 16, dt);
        p.PelvisH = _pelvisH; p.FootL = fl; p.FootR = fr;

        // head: watch the player, off-kilter
        float total = p.PelvisPitch + p.SpinePitch, hp = -total * 0.85f + _tiltPitch, hy = 0;
        if (!Passive && pl.Radius > 0)
        {
            Vector3 l = inv * (pl.Eye - HeadPosSafe); float dist = l.Flat().Length();
            hy = Math.Clamp(MathF.Atan2(-l.X, -l.Z), -0.9f, 0.9f); hp += Math.Clamp(MathF.Atan2(-l.Y, dist), -0.5f, 0.8f);
        }
        float jit = MathF.Sin(_t * 7.3f + _phase * 3) * MathF.Max(0, MathF.Sin(_t * 0.9f + _phase)) * 0.05f;
        p.HeadPitch = Math.Clamp(hp + jit, -1.0f, 0.75f); p.HeadYaw = hy * 0.8f - p.SpineYaw * 0.7f; p.HeadRoll = _tiltRoll + jit * 1.5f;

        // arms
        Vector3 fwd = yaw * Vector3.Forward, rt = yaw * Vector3.Right;
        float close = Passive ? 0f : pl.Radius > 0 ? MathExt.Smooth(1f - ((pl.Pos - _pos).Flat().Length() - 2f * Scale) / 8f) : 0.3f;
        for (int i = 0; i < 2; i++)
        {
            float o = i == 0 ? -1 : 1; Vector3 sh = _pose.J[i == 0 ? 4 : 7];
            if (sh == Vector3.Zero) sh = _pos + new Vector3(0, 1.42f, 0) * Scale + rt * (o * 0.18f * Scale);
            float ra = Passive ? 0.02f : (0.22f + 0.78f * close) * (0.35f + 0.65f * _reachA[i]) * (0.6f + 0.4f * Stamina);
            float sw = MathF.Sin(_t * 2.6f + _phase + i * 3.1f) * 0.05f * MathF.Min(1, sp);
            Vector3 hang = rt * (o * 0.105f) + Vector3.Up * -0.492f + fwd * (0.06f + sw), reach = rt * (o * (0.05f - 0.06f * close)) + Vector3.Up * (-0.10f + 0.03f * MathF.Sin(_t * 1.9f + i)) + fwd * 0.455f;
            Vector3 h = sh + hang.Lerp(reach, ra) * Scale; Vector3 pole = (rt * o * 0.75f - Vector3.Up * 0.75f - fwd * 0.5f).Normalized();
            if (_flex > 0.01f && !MuscleFailed[i * 6]) h = h.Lerp(sh + (rt * (o * 0.06f) + Vector3.Up * -0.10f + fwd * 0.16f) * Scale, _flex);
            if (MuscleFailed[i * 6 + 1] && !MuscleFailed[i * 6]) h = sh + (rt * (o * 0.10f) + Vector3.Up * -0.20f + fwd * 0.20f) * Scale;     // cannot straighten
            if (_atk >= 0 && _atkArm == i)
            {
                Vector3 chest = _commit + Vector3.Up * 1.18f, dir2 = chest - sh; float dl = dir2.Length(), al = (Rig.UArmLen + Rig.FArmLen) * Scale * 0.97f; if (dl > al) dir2 *= al / dl;
                Vector3 kWind = sh + (rt * (o * 0.24f) + Vector3.Up * 0.30f - fwd * 0.10f) * Scale, kHit = sh + dir2, kEnd = sh + (rt * (-o * 0.30f) + Vector3.Up * -0.36f + fwd * 0.30f) * Scale;
                float a = _atk;
                if (a < ht * 0.55f) h = h.Lerp(kWind, MathExt.Smooth(a / (ht * 0.55f)));
                else if (a < ht * 0.70f) h = kWind + (Vector3.Up * 0.03f - fwd * 0.04f) * Scale * ((a - ht * 0.55f) / (ht * 0.15f));
                else if (a < ht) { float u = (a - ht * 0.70f) / (ht * 0.30f); h = kWind.Lerp(kHit, u * u * (1.6f - 0.6f * u)) + Vector3.Up * (0.10f * Scale * MathF.Sin(u * MathF.PI)); }
                else if (a < ht + 0.20f) h = kHit.Lerp(kEnd, MathExt.Smooth((a - ht) / 0.20f));
                else h = kEnd.Lerp(h, MathExt.Smooth((a - ht - 0.20f) / 0.5f));
                pole = (rt * o - Vector3.Up * 0.4f - fwd * 0.3f).Normalized();
            }
            if (handGround > 0) h = h.Lerp(i == 0 ? rh0 : rh1, handGround);
            if (!_handInit[i]) { _hand[i] = h; _handInit[i] = true; }
            float k = _atk >= 0 && _atkArm == i ? 60f : 11f;
            _hand[i] = MathExt.Damp(_hand[i] + _vel * dt, h, k, dt);
            if (i == 0) { p.HandL = _hand[i]; p.ElbowL = pole; } else { p.HandR = _hand[i]; p.ElbowR = pole; }
        }
        PoseSolver.Solve(p, _pose);
    }

    Vector3 HeadPosSafe => Main[3] == null ? _pos + Vector3.Up * 1.6f * Scale : HeadPos;
    bool KneeFlexOk(int side) => !MuscleFailed[side * 6 + 5] && (Main[13] == null || LegAttached(side));
    static float Key(float u, float a, float b, float c, float d) => u < 0.35f ? Mathf.Lerp(a, b, MathExt.Smooth(u / 0.35f)) : u < 0.62f ? Mathf.Lerp(b, c, MathExt.Smooth((u - 0.35f) / 0.27f)) : Mathf.Lerp(c, d, MathExt.Smooth((u - 0.62f) / 0.38f));

    /// <summary>Drive the bodies towards the posture with limited strength, so impacts genuinely move them.</summary>
    void Track(float dt)
    {
        float tone = State == Mode.Rise ? 0.10f + 0.90f * MathExt.Smooth(_rise / 0.30f) : 1f;
        float inv = 1f / dt; bool looseL = ArmLoose(0), looseR = ArmLoose(1), supL = LegSupports(0), supR = LegSupports(1);
        foreach (var p in Parts)
        {
            if (p.Gone || p.Island != 0 || p.Split) continue;
            int s = p.S;
            p.TPrev = p.TPos; p.TQPrev = p.TQ;
            Vector3 c = _pose.C[s]; Basis r = _pose.R[s];
            if (p.RestC != Rig.Center[s]) c += r * ((p.RestC - Rig.Center[s]) * Scale);
            p.TPos = c; p.TQ = r.GetRotationQuaternion();
            float a = tone * (1f - 0.94f * p.Weak);
            if ((looseL && s is 4 or 5 or 6 && looseL) || (looseR && s is 7 or 8 or 9)) a = 0f;
            else if ((s is 5 or 6 && Fractured[5]) || (s is 8 or 9 && Fractured[8])) a *= 0.04f;
            else if ((s is 11 or 12 && !supL) || (s is 14 or 15 && !supR)) a *= 0.40f;
            Vector3 v = p.St.LinearVelocity, w = p.St.AngularVelocity;
            if (a <= 0.001f) { p.St.AngularVelocity = w * 0.985f; continue; }
            float lim = (Rig.IsLeg(s) ? 105f : Rig.IsArm(s) ? 85f : 62f) * a * Scale + 1.5f;
            Vector3 vt = ((p.TPos - p.TPrev) * inv).LimitLength(12f * Scale);
            Vector3 dv = vt + (p.TPos - p.P1) * 15f - v;
            float l = dv.Length(), m = lim * dt; if (l > m) dv *= m / l;
            p.St.LinearVelocity = v + dv + new Vector3(0, 9.8f * dt * MathF.Min(1f, a * 1.4f), 0);
            Quaternion q = p.TQ * p.Q1.Inverse(); if (q.W < 0) q = new Quaternion(-q.X, -q.Y, -q.Z, -q.W);
            Vector3 ax = new(q.X, q.Y, q.Z); float sn = ax.Length(); Vector3 rot = sn > 1e-5f ? ax * (2f * MathF.Atan2(sn, q.W) / sn) : Vector3.Zero;
            Quaternion qt = p.TQ * p.TQPrev.Inverse(); if (qt.W < 0) qt = new Quaternion(-qt.X, -qt.Y, -qt.Z, -qt.W);
            Vector3 wt = (new Vector3(qt.X, qt.Y, qt.Z) * (2f * inv)).LimitLength(16f);
            Vector3 dw = wt + rot * 15f - w; float dl = dw.Length(), mw = (420f * a + 6f) * dt; if (dl > mw) dw *= mw / dl;
            p.St.AngularVelocity = w + dw;
        }
    }

    // ---- on the ground -----------------------------------------------------------------------

    void DownTick(float dt)
    {
        _downT += dt; if (_ko > 0) _ko -= dt;
        float sp = 0, m = 0, low = 1e9f;
        foreach (var p in Parts) { if (p.Gone || p.Island != 0) continue; sp += p.St.LinearVelocity.Length() * p.Mass; m += p.Mass; if (p.S <= 3) low = MathF.Min(low, p.P1.Y); }
        sp /= MathF.Max(m, 0.1f);
        if (!_landed && low < 0.24f * Scale)
        {
            _landed = true; float g = Scale > 1.5f ? 5 : 0;
            Sfx.At(Scale > 1.5f ? Snd.BodyFallHeavy : Snd.BodyFall, ChestPos, g + Math.Clamp(sp * 2f - 4f, -6f, 3f), RR(0.9f, 1.08f)); if (Scale > 1.5f) Mgr.Quake(ChestPos, 0.45f);
        }
        _still = sp < 0.42f * Scale ? _still + dt : 0;
        if (Dead || Incapacitated) return;
        if (_ko > 0) return;
        if (_downT > 1.0f && _still > 0.25f && !CanStand) { SetIncapacitated(); return; }
        if ((_downT < _minDown || _still < 0.4f) && _downT < 9f) return;
        // gather and rise
        State = Mode.Rise; _rise = 0; _riseDur = (Spec.Type == WalkerType.Runner ? 1.75f : 2.5f) * MathF.Sqrt(Scale) * (1.25f - 0.25f * Stamina);
        Part pel = Main[0], ch = Main[2]; Basis cb = new(ch.Q1);
        _prone = (cb * Vector3.Forward).Y < 0.05f;
        Vector3 hd = (HeadPos - pel.P1).Flat(); if (hd.LengthSquared() < 0.01f) hd = _dir;
        if (!_prone) hd = -hd;
        _yaw = MathF.Atan2(-hd.X, -hd.Z);
        _pos = pel.P1.Flat(); _pos = Mgr.World.Resolve(_pos, BodyRadius, 0.05f, 1.7f * Scale); _pos.Y = 0;
        _riseFoot[0] = Main[12].Gone ? Home(0) : Main[12].P1.Flat(); _riseFoot[1] = Main[15].Gone ? Home(1) : Main[15].P1.Flat();
        _handInit[0] = _handInit[1] = false; _vel = _bal = _balV = _stag = Vector3.Zero; _pelvisH = 0.17f;
        for (int i = 0; i < 2; i++) { int h = i == 0 ? 6 : 9; if (!Main[h].Gone) { _hand[i] = Main[h].P1; _handInit[i] = true; } }
        foreach (var p in Parts) if (!p.Gone) { p.TPos = p.TPrev = p.P1; p.TQ = p.TQPrev = p.Q1; p.St.Sleeping = false; }
    }

    void RiseTick(float dt)
    {
        _rise += dt / _riseDur;
        if (!CanStand) { Fall(); return; }
        // blocked (someone lying on top): give up and try again
        if (_rise > 0.5f && (Main[2].P1 - Main[2].TPos).Length() > 0.75f * Scale) { Fall(); return; }
        if (_rise >= 1f) { State = Mode.Up; _nextAtk = MathF.Max(_nextAtk, _t + 0.35f); for (int i = 0; i < 2; i++) _step[i] = -1; }
    }

    void Limp(float dt, bool flex)
    {
        float k = Dead || _ko > 0 ? 2.2f : 5.0f; k = 1f - MathF.Exp(-k * dt);
        foreach (var p in Parts)
        {
            if (p.Gone || p.Up == null || p.St.Sleeping) continue;
            Vector3 rel = p.St.AngularVelocity - p.Up.St.AngularVelocity;
            if (rel.LengthSquared() < 0.0025f) continue;
            p.St.AngularVelocity -= rel * k;
        }
        if (Dead || _ko > 0) return;
        if (flex)
        {
            for (int i = 0; i < 2; i++)
            {
                if (!MuscleFailed[i * 6]) Bend(i == 0 ? 5 : 8, true);
                if (!MuscleFailed[i * 6 + 5]) Bend(i == 0 ? 11 : 14, false);
            }
        }
        _twitchT -= dt;
        if (_twitchT <= 0)
        {
            _twitchT = RR(0.25f, 1.5f);
            int s = Incapacitated ? (_rng.Next(2) == 0 ? 5 : 8) : _rng.Next(4, 15);
            if (Has(s) && !(Rig.IsArm(s) && ArmLoose(Rig.IsLeft(s) ? 0 : 1))) { var p = Main[s]; p.St.Sleeping = false; p.St.AngularVelocity += new Vector3(RR(-3, 3), RR(-3, 3), RR(-3, 3)); }
        }
    }

    void Bend(int s, bool arm)
    {
        if (!Has(s) || Main[s].Up == null) return;
        var p = Main[s]; var u = p.Up; bool right = !Rig.IsLeft(s);
        Vector3 ax = arm ? new Basis(u.Q1) * (right ? Rig.ArmBack : new Vector3(Rig.ArmBack.X, -Rig.ArmBack.Y, 0)) : new Basis(u.Q1) * Vector3.Left;
        float ang = (new Basis(u.Q1) * Rig.Axis[s]).AngleTo(new Basis(p.Q1) * Rig.Axis[s]);
        float want = arm ? 2.0f : 1.7f; p.St.Sleeping = false; u.St.Sleeping = false;
        p.St.AngularVelocity += ax * Math.Clamp((want - ang) * 0.6f, 0, 0.8f); u.St.AngularVelocity -= ax * Math.Clamp((want - ang) * 0.15f, 0, 0.2f);
    }

    void Voice(float dt)
    {
        if (Dead || _ko > 0) return;
        _voiceT -= dt; if (_voiceT > 0) return;
        _voiceT = RR(3.5f, 10f) + Mgr.Walkers.Count * 0.35f;
        if (Passive && _rng.Next(2) == 0) return;
        var id = Spec.Type == WalkerType.Giant ? Snd.GiantGroan : Spec.Type == WalkerType.Runner ? Snd.RunnerGroan : Snd.WalkerGroan;
        Sfx.At(id, HeadPos, Incapacitated ? -9 : -4, RR(0.88f, 1.12f));
    }
}
