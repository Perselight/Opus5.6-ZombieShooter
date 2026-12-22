using System;
using System.Collections.Generic;
using Godot;
using RS = Godot.RenderingServer;

namespace Nightglass;

/// <summary>Raw controls for one frame.</summary>
public struct PlayerInput
{
    public Vector2 Move, Look; public bool Sprint, Crouch, Fire, Aim, FirePressed, AimPressed, Reload, Care; public int Select; public bool Flex, Curl;
}

/// <summary>The player: movement, injuries, first-person body and weapon handling. Updated once per rendered frame.</summary>
public partial class Player : Node3D
{
    public const float WalkSpeed = 3.9f, SprintSpeed = 6.8f, CrouchSpeed = 1.92f, CrawlSpeed = 1.16f, HipFov = 76f, AimFov = 54f, Radius = 0.30f;
    const float StandEye = 1.66f, CrouchEye = 1.04f, CrawlEye = 0.40f, StandTop = 1.78f, CrouchTop = 1.16f;

    public Camera3D Cam; public WalkerManager Mgr; public WorldQuery World; public Loadout Loadout; public Room Room;
    public Vector3 Pos, Vel; public float Yaw, Pitch;
    public float Condition = 100, Loss; public bool CareUsed; public bool ArmL, ArmR, LegL, LegR;   // true = impaired
    public double Clock;                                  // encounter time
    public bool Sprinting, Crouched, Crawling; public float Aim; public float HurtFlash, ArmorWarn, CareFlash; public Vector2 HurtDir;
    public float ReloadT = -1; public int ShotsFired;

    float _eye = StandEye, _crouchK, _crawlK, _phase, _bob, _speed, _exert, _breathT, _trauma, _leanRoll, _heartT; bool _breathIn;
    Vector3 _knock; Vector2 _kick, _kickV; float _rollKick, _rollV; Vector3 _camOff;
    // weapon
    readonly WeaponRig[] _rigs = new WeaponRig[Weapons.Count]; readonly int[] _shotCount = new int[Weapons.Count]; readonly float[] _since = new float[Weapons.Count];
    float _raise, _sprintK, _careT, _trigger, _recoil, _recoilV, _recoilP, _recoilPV, _flashT, _wall, _fireBuf; Vector2 _sway; bool _reloadEmpty, _dry; int _cue;
    float _stroke = -1, _strokeDur, _knifeWait; bool _stab, _strokeHit; float _leftK;
    readonly OmniLight3D _flashLight = new(); MeshInstance3D _flash; ShaderMaterial _flashMat; readonly Random _r = new(99);
    // body
    BodyModel _model; ArrayMesh _torso; Rid _skel; readonly Rid[] _inst = new Rid[Rig.N]; readonly PoseOut _pose = new(); float _bodyYaw; Vector3 _bodyRoot; readonly Vector3[] _foot = new Vector3[2]; readonly float[] _footLift = new float[2], _footPitch = new float[2]; readonly bool[] _stance = new bool[2];
    readonly Dictionary<HazardPad, bool> _padHold = new();

    public bool ArmsLost => ArmL && ArmR;
    public bool LeftHold => ArmR && !ArmL;
    public bool OneHanded => ArmL || ArmR;
    public WeaponState Gun => Loadout.Current;
    public bool Reloading => ReloadT >= 0;
    public bool Caring => _careT > 0;
    public bool Busy => Reloading || Caring || _raise < 0.8f;
    public Vector3 EyePos => Cam.GlobalPosition;
    float R(float a, float b) => a + (b - a) * (float)_r.NextDouble();

    public override void _Ready()
    {
        Cam = new Camera3D { Fov = HipFov, Near = 0.03f, Far = 90f, Current = true }; AddChild(Cam);
        _flashLight.LightColor = new Color(1f, 0.74f, 0.42f); _flashLight.OmniRange = 9f; _flashLight.Visible = false; _flashLight.OmniAttenuation = 1.2f; _flashLight.ShadowEnabled = true; AddChild(_flashLight);
        _flashMat = new ShaderMaterial { Shader = new Shader { Code = FlashCode } };
        _flash = new MeshInstance3D { Mesh = FlashMesh(), MaterialOverride = _flashMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, ExtraCullMargin = 2 }; AddChild(_flash);
        // two small lights that only touch the player's own hands and weapon (render layer 2)
        Cam.AddChild(new OmniLight3D { Position = new Vector3(0.75f, 0.55f, -1.05f), LightColor = new Color(0.62f, 0.86f, 1f), LightEnergy = 0.70f, OmniRange = 2.2f, LightSpecular = 1.5f, LightCullMask = 2, LightVolumetricFogEnergy = 0 });
        Cam.AddChild(new OmniLight3D { Position = new Vector3(-0.85f, 0.10f, -0.55f), LightColor = new Color(1f, 0.68f, 0.36f), LightEnergy = 0.34f, OmniRange = 2.0f, LightSpecular = 0.9f, LightCullMask = 2, LightVolumetricFogEnergy = 0 });
        _model = BodyModel.Get(BodyStyle.Player); _model.Upload();
        _skel = RS.SkeletonCreate(); RS.SkeletonAllocateData(_skel, Rig.BoneCount);
        var sc = GetWorld3D().Scenario; var mat = BodyMaterials.Get(BodyStyle.Player);
        for (int s = 0; s < Rig.N; s++)
        {
            var i = RS.InstanceCreate2(_model.Meshes[s].GetRid(), sc); RS.InstanceAttachSkeleton(i, _skel); RS.InstanceGeometrySetMaterialOverride(i, mat.GetRid());
            RS.InstanceGeometrySetShaderParameter(i, "look", new Vector4(0.5f, 0f, 0.5f, 0.3f)); RS.InstanceSetCustomAabb(i, new Aabb(Vector3.One * -2.5f, Vector3.One * 5f));
            RS.InstanceSetLayerMask(i, 3);
            if (s == 3) RS.InstanceGeometrySetCastShadowsSetting(i, RS.ShadowCastingSetting.ShadowsOnly);
            else if (s == 2)
            {
                // close the collar where the hidden head would be
                var st = new ChunkState(_model.Chunks[2]); st.Trim(new Vector3(0, 1.492f, 0), new Vector3(0, 1, 0.18f).Normalized(), true); _torso = Mesher.Build(_model.Chunks[2], st).ToMesh(); RS.InstanceSetBase(i, _torso.GetRid()); RS.InstanceAttachSkeleton(i, _skel);
            }
            _inst[s] = i;
        }
    }

    public override void _ExitTree() { foreach (var i in _inst) if (i.IsValid) RS.FreeRid(i); if (_skel.IsValid) RS.FreeRid(_skel); }

    public WeaponRig RigOf(WeaponId id)
    {
        int i = (int)id; if (_rigs[i] != null) return _rigs[i];
        var r = WeaponRigFactory.Create(id); r.Visible = false; AddChild(r); foreach (var c in r.FindChildren("*", "GeometryInstance3D", true, false)) ((GeometryInstance3D)c).Layers = 3; return _rigs[i] = r;
    }

    /// <summary>Fresh encounter.</summary>
    public void Reset(Room room, WalkerManager mgr)
    {
        Room = room; Mgr = mgr; World = mgr.World; Pos = room.Layout.PlayerSpawn; Pos.Y = 0; Yaw = room.Layout.PlayerYaw; Pitch = 0; Vel = _knock = Vector3.Zero;
        Condition = 100; Loss = 0; CareUsed = false; ArmL = ArmR = LegL = LegR = false; Clock = 0; Aim = 0; HurtFlash = ArmorWarn = CareFlash = 0; ReloadT = -1; _careT = 0; _stroke = -1; _knifeWait = 0;
        _raise = 0.2f; _eye = StandEye; _crouchK = _crawlK = 0; _kick = _kickV = Vector2.Zero; _rollKick = _rollV = _recoil = _recoilV = _recoilP = _recoilPV = 0; _trauma = 0; _exert = 0; _leftK = 0; ShotsFired = 0;
        for (int i = 0; i < Weapons.Count; i++) { _shotCount[i] = 0; _since[i] = 9; }
        _bodyYaw = Yaw; _padHold.Clear(); _sprintK = 0; _fireBuf = 0; _trigger = 0; _flashT = 0; _leanRoll = 0; Sprinting = Crouched = Crawling = false;
        for (int i = 0; i < Weapons.Count; i++) if (i != 3) RigOf((WeaponId)i);
        ShowHeld(); Place(0.0001f); Place(0.0001f);      // limbs must be at the new position before anything can touch them
    }

    void ShowHeld() { for (int i = 0; i < _rigs.Length; i++) if (_rigs[i] != null) _rigs[i].Visible = i == (int)Loadout.Held && !ArmsLost; }

    // ---- frame update ------------------------------------------------------------------------

    public void Update(float dt, PlayerInput inp)
    {
        Clock += dt;
        for (int i = 0; i < _since.Length; i++) _since[i] += dt;
        Look(inp, dt); Move(inp, dt); Health(dt); Handle(inp, dt); Feel(dt); Place(dt);
    }

    void Look(in PlayerInput inp, float dt)
    {
        float fov = Mathf.Lerp(HipFov, AimFov, MathExt.Smooth(Aim)); Cam.Fov = fov;
        float sens = 0.0009f * MathF.Tan(Mathf.DegToRad(fov) * 0.5f) / MathF.Tan(Mathf.DegToRad(HipFov) * 0.5f) * (1f - 0.18f * Aim);
        Yaw -= inp.Look.X * sens; Pitch = Math.Clamp(Pitch - inp.Look.Y * sens, -1.48f, 1.48f);
        _sway = _sway.Lerp((inp.Look * 0.00042f).LimitLength(0.03f), 1f - MathF.Exp(-9f * dt));
        if (Yaw > MathF.PI) { Yaw -= MathF.Tau; _bodyYaw -= MathF.Tau; } else if (Yaw < -MathF.PI) { Yaw += MathF.Tau; _bodyYaw += MathF.Tau; }
    }

    void Move(in PlayerInput inp, float dt)
    {
        Crawling = LegL && LegR; bool limp = LegL ^ LegR;
        bool wantCrouch = inp.Crouch && !Crawling;
        if (!wantCrouch && Crouched && World.Occupied(Pos, Radius * 0.9f, CrouchTop, StandTop) && !Crawling) wantCrouch = true;      // cannot stand into an obstruction
        Crouched = wantCrouch;
        Vector2 m = inp.Move; if (m.LengthSquared() > 1) m = m.Normalized(); bool moving = m.LengthSquared() > 0.01f;
        bool aiming = inp.Aim && Gun.Def.IsGun && !ArmsLost && !Reloading && !Caring;
        Sprinting = inp.Sprint && moving && !Crouched && !Crawling && !limp && !aiming && Aim < 0.35f;
        float sp = Crawling ? CrawlSpeed : Crouched ? CrouchSpeed : Sprinting ? SprintSpeed : WalkSpeed;
        if (limp) sp *= 0.5f;
        sp *= 1f - 0.38f * Aim;
        sp *= Mgr.WadeFactor(Pos, Radius);
        Basis yb = PoseSolver.Yaw(Yaw); Vector3 want = yb * new Vector3(m.X, 0, -m.Y) * sp;
        if (limp && moving) want *= 0.86f + 0.28f * MathF.Max(0, MathF.Sin((_phase + (LegL ? 0.25f : 0.75f)) * MathF.Tau));
        Vel = MathExt.Damp(Vel, want, moving ? 13f : 16f, dt); if (!moving && Vel.LengthSquared() < 1e-4f) Vel = Vector3.Zero;
        _knock = MathExt.Damp(_knock, Vector3.Zero, 5.5f, dt);
        Vector3 np = Pos + (Vel + _knock) * dt; float top = Crawling ? 0.5f : Crouched ? CrouchTop : StandTop;
        np = World.Resolve(np, Radius, 0.05f, top); np = Mgr.PushOut(np, Radius); np = World.Resolve(np, Radius, 0.05f, top);
        Vector3 real = (np - Pos) / MathF.Max(dt, 1e-4f); Pos = new Vector3(np.X, 0, np.Z); _speed = MathF.Min(real.Flat().Length(), sp * 1.1f);
        if (!moving) _speed = MathF.Min(_speed, Vel.Length());

        _crouchK = MathExt.Damp(_crouchK, Crouched ? 1 : 0, 10, dt); _crawlK = MathExt.Damp(_crawlK, Crawling ? 1 : 0, 6, dt);
        float eye = Mathf.Lerp(Mathf.Lerp(StandEye, CrouchEye, _crouchK), CrawlEye, _crawlK); _eye = eye;

        // gait
        float cycle = Crawling ? 1.25f : Crouched ? 0.86f : Mathf.Lerp(0.70f, 0.55f, Math.Clamp((_speed - 3f) / 3.8f, 0, 1)); if (limp) cycle *= 1.35f;
        if (_speed > 0.25f) _phase += dt / cycle * Math.Clamp(_speed / MathF.Max(sp, 0.1f), 0.45f, 1.05f);
        else { float t = MathF.Round(_phase * 2) * 0.5f; _phase = MathExt.Damp(_phase, t, 6, dt); }
        _bob = MathExt.Damp(_bob, _speed > 0.25f ? 1 : 0, 8, dt); _bodyYaw += Math.Clamp(MathExt.AngleDiff(_bodyYaw, Yaw), -0.7f, 0.7f) * (1 - MathF.Exp(-(_speed > 0.3f ? 12f : 5f) * dt));
        float dyaw = MathExt.AngleDiff(_bodyYaw, Yaw); if (MathF.Abs(dyaw) > 0.6f) _bodyYaw = Yaw - MathF.Sign(dyaw) * 0.6f;
        for (int i = 0; i < 2; i++)
        {
            float ph = _phase + i * 0.5f; ph -= MathF.Floor(ph); float duty = Crouched ? 0.56f : limp ? 0.58f : Mathf.Lerp(0.42f, 0.30f, Math.Clamp((_speed - 3f) / 3.8f, 0, 1)); bool bad = i == 0 ? LegL : LegR;
            float amp = MathF.Min(_speed * cycle * duty * 0.5f, Sprinting ? 0.50f : 0.42f) * (bad ? 0.45f : 1f); bool st = ph < duty;
            float along, lift = 0, pitch = 0;
            if (st) along = Mathf.Lerp(amp, -amp, ph / duty);
            else { float u = (ph - duty) / (1 - duty); along = Mathf.Lerp(-amp, amp, MathExt.Smooth(u)); lift = (bad ? 0.02f : Sprinting ? 0.17f : 0.09f) * MathF.Sin(u * MathF.PI) * MathF.Min(1, _speed / 2f); pitch = Mathf.Lerp(0.9f, -0.25f, u) * MathF.Min(1, _speed / 3f) * (1 - MathF.Pow(2 * u - 1, 4)); }
            if (st && !_stance[i] && _speed > 0.5f && !Crawling) FootSound(bad);
            if (st && !_stance[i] && _speed > 0.4f && Crawling) Sfx.Play(Snd.StepDrag, -10, R(0.9f, 1.1f));
            _stance[i] = st;
            Vector3 vd = Vel.LengthSquared() > 0.02f ? Vel.Normalized() : yb * Vector3.Forward;
            Vector3 side = PoseSolver.Yaw(_bodyYaw) * new Vector3((i == 0 ? -1 : 1) * 0.115f, 0, 0); _foot[i] = vd * along * _bob + side; _footLift[i] = lift * _bob; _footPitch[i] = pitch * _bob;
        }
        _exert = Math.Clamp(_exert + dt * (Sprinting ? 0.16f : -0.10f), 0, 1);

        // movement hazards
        foreach (var pad in Room.Pads) PadContact(pad, dt);
    }

    void FootSound(bool bad) => Sfx.Play(bad ? Snd.StepDrag : Sprinting ? Snd.StepPlayerRun : Snd.StepPlayer, bad ? -8 : Sprinting ? -4 : Crouched ? -17 : -9, R(0.93f, 1.07f));

    // ---- hazards and wounds ------------------------------------------------------------------

    /// <summary>Limb capsules against a moving pad; the first limb touched decides which side is impaired.</summary>
    void PadContact(HazardPad pad, float dt)
    {
        Transform3D x = pad.PadXform; Vector3 h = pad.HalfExtents; Vector3 q = x.Basis.Orthonormalized().Transposed() * (new Vector3(Pos.X, x.Origin.Y, Pos.Z) - x.Origin);
        bool inPath = MathF.Abs(q.Z) < h.Z + Radius + 0.18f; pad.PlayerClear(!inPath);
        if (!pad.Armed || Room == null) return;
        int limb = -1; float best = 1e9f;
        for (int i = 0; i < 4; i++)
        {
            bool leg = i >= 2; if (leg != pad.Low) continue;
            bool right = i % 2 == 1; int a = leg ? (right ? 13 : 10) : (right ? 7 : 4); float r = (leg ? 0.075f : 0.055f) + 0.045f;
            for (int k = 0; k <= 10; k++)
            {
                Vector3 p = k <= 5 ? _pose.J[a].Lerp(_pose.J[a + 1], k / 5f) : _pose.J[a + 1].Lerp(_pose.J[a + 2], (k - 5) / 5f);
                Vector3 l = x.Basis.Orthonormalized().Transposed() * (p - x.Origin); Vector3 d = new(MathF.Max(MathF.Abs(l.X) - h.X, 0), MathF.Max(MathF.Abs(l.Y) - h.Y, 0), MathF.Max(MathF.Abs(l.Z) - h.Z, 0));
                float dl = d.Length() - r; if (dl < 0 && dl < best) { best = dl; limb = i; }
            }
        }
        if (limb < 0)
        {
            // the torso can be caught as well: the nearer side takes it
            float bx = MathF.Abs(q.X) - h.X, bz = MathF.Abs(q.Z) - h.Z; bool hit = bx < 0.17f && bz < 0.14f;
            if (pad.Low ? !hit || Crawling : !hit || Crouched || Crawling) return;
            Vector3 l = PoseSolver.Yaw(_bodyYaw).Transposed() * (x.Origin - Pos); limb = (pad.Low ? 2 : 0) + (l.X > 0 ? 1 : 0);
        }
        pad.OnContact();
        Vector3 away = (Pos - x.Origin).Flat(); away = away.LengthSquared() > 1e-4f ? away.Normalized() : Vector3.Back;
        Condition -= 10f; Loss += 0.73f; HurtFlash = 1f; Trauma(0.55f); _knock += away * 2.2f; SetHurtDir(-away);
        switch (limb) { case 0: ArmL = true; break; case 1: ArmR = true; break; case 2: LegL = true; break; default: LegR = true; break; }
        Sfx.Play(Snd.PadHit, 0); Sfx.Play(Snd.HurtGrunt, -4, R(0.95f, 1.05f));
        if (limb < 2) { if (Reloading) ReloadT = -1; _stroke = -1; if (ArmsLost) { Aim = 0; ReloadT = -1; } _raise = MathF.Min(_raise, 0.35f); ShowHeld(); }
    }

    public void TakeBlow(Walker w, Vector3 dir, int arm)
    {
        Condition -= w.Spec.Loss; Loss += w.Spec.Bleed; HurtFlash = 1f; SetHurtDir(-dir);
        float k = w.Scale > 1.5f ? 1.55f : w.Spec.Type == WalkerType.Runner ? 0.8f : 1f; _knock += dir * 3.7f * k; Trauma(0.55f * k);
        _rollV += (arm == 0 ? -1 : 1) * 2.6f * k; _kickV += new Vector2(R(-1.6f, 1.6f), -2.4f) * k;
        Sfx.Play(Snd.HitPlayer, k > 1.2f ? 3 : 0, k > 1.2f ? 0.8f : R(0.95f, 1.08f)); Sfx.Play(Snd.HurtGrunt, -5, R(0.92f, 1.08f));
        Fx.BloodBurst(EyePos + dir * -0.35f + Vector3.Down * 0.3f, -dir, 5, 1.6f, 0.7f);
    }

    void SetHurtDir(Vector3 toSource) { Vector3 l = PoseSolver.Yaw(Yaw).Transposed() * toSource; HurtDir = new Vector2(l.X, l.Z).Normalized(); }
    public void Trauma(float t) => _trauma = MathF.Min(1f, _trauma + t);

    void Health(float dt)
    {
        Condition -= Loss * dt; HurtFlash = MathF.Max(0, HurtFlash - dt * 1.9f); ArmorWarn = MathF.Max(0, ArmorWarn - dt); CareFlash = MathF.Max(0, CareFlash - dt);
        if (Condition < 0) Condition = 0;
        // breathing follows effort and blood loss
        float strain = Math.Clamp(MathF.Max(_exert, MathF.Max(Loss * 0.55f, (45 - Condition) / 60f)), 0, 1); _breathT -= dt;
        if (_breathT <= 0)
        {
            _breathIn = !_breathIn; bool hard = strain > 0.45f; _breathT = Mathf.Lerp(1.75f, 0.52f, strain) * (_breathIn ? 0.9f : 1.1f);
            Sfx.Play(hard ? (_breathIn ? Snd.BreathHardIn : Snd.BreathHardOut) : (_breathIn ? Snd.BreathIn : Snd.BreathOut), Mathf.Lerp(-22, -4, strain), R(0.95f, 1.05f));
        }
        if (Condition < 38) { _heartT -= dt; if (_heartT <= 0) { _heartT = Mathf.Lerp(0.62f, 1.05f, Condition / 38f); Sfx.Play(Snd.Heartbeat, Mathf.Lerp(0, -10, Condition / 38f)); } }
    }

    // ---- weapon handling ---------------------------------------------------------------------

    public bool CanFire => !ArmsLost && !Sprinting && _sprintK < 0.35f && !Reloading && !Caring && _raise > 0.86f;

    public void Select(WeaponId id, bool force = false)
    {
        if (ArmsLost || (id == Loadout.Held && !force)) return;
        Loadout.Held = id; ReloadT = -1; _stroke = -1; _raise = 0; Aim = 0; _trigger = 0; _fireBuf = 0; _recoil = _recoilV = _recoilP = _recoilPV = 0; RigOf(id); ShowHeld(); Sfx.Play(Snd.WeaponRaise, -6, id is WeaponId.M249 ? 0.8f : 1f);
    }

    void Handle(in PlayerInput inp, float dt)
    {
        if (inp.Select > 0) Select((WeaponId)(inp.Select - 1));
        var g = Gun; bool gun = g.Def.IsGun; float now = (float)Clock;
        float want = ArmsLost ? 0 : _careT > 0 ? 0.25f : 1f; float rt = Loadout.Held == WeaponId.M249 ? 2.1f : Loadout.Held is WeaponId.Ak47 or WeaponId.Ak50 ? 3.0f : 4.0f; _raise = Mathf.MoveToward(_raise, want, dt * (want < _raise ? 5f : rt));
        _sprintK = MathExt.Damp(_sprintK, Sprinting ? 1 : 0, 12, dt); _leftK = MathExt.Damp(_leftK, LeftHold ? 1 : 0, 9, dt);
        if (Sprinting && Reloading) ReloadT = -1;
        if (_careT > 0) _careT -= dt;
        if (inp.Care && !CareUsed && Loss > 0.0001f) { CareUsed = true; Loss *= 0.2f; _careT = 0.85f; ReloadT = -1; _stroke = -1; CareFlash = 1.6f; Sfx.Play(Snd.Care, 0); }

        bool aim = gun && inp.Aim && !Sprinting && !Reloading && !Caring && !ArmsLost && _raise > 0.7f; float at = 1f / MathF.Max(0.05f, g.Def.AimTime);
        if (aim && Aim < 0.02f) Sfx.Play(Snd.AimIn, -14);
        Aim = Mathf.MoveToward(Aim, aim ? 1 : 0, dt * (aim ? at : 7f));
        _trigger = MathExt.Damp(_trigger, inp.Fire && CanFire ? 1 : 0, 30, dt); _fireBuf = MathF.Max(0, _fireBuf - dt); if (inp.FirePressed) _fireBuf = 0.09f;

        if (gun)
        {
            if (inp.Reload && !Reloading && !ArmsLost && !Caring && !Sprinting && g.Rounds < g.Def.Capacity && _raise > 0.6f) { ReloadT = 0; _cue = 0; _reloadEmpty = g.Rounds == 0; Aim = MathF.Min(Aim, 0.6f); }
            if (Reloading)
            {
                float t0 = ReloadT; ReloadT += dt / g.Def.ReloadTime; var cues = WeaponRigFactory.ReloadCues(g.Def.Id, _reloadEmpty);
                while (_cue < cues.Length && ReloadT >= cues[_cue].t) { Sfx.Play(cues[_cue].snd, -2, R(0.97f, 1.03f)); _cue++; }
                if (ReloadT >= 1f) { ReloadT = -1; g.Rounds = g.Def.Capacity; }
            }
            bool press = _fireBuf > 0;
            if (CanFire && (g.Def.Automatic ? inp.Fire : press))
            {
                if (g.Rounds <= 0) { if (inp.FirePressed || (press && !_dry)) { Sfx.Play(Snd.DryClick, 0, R(0.97f, 1.03f)); _dry = true; _fireBuf = 0; } }
                else
                {
                    int guard = 0;
                    while (g.Rounds > 0 && Clock >= g.NextFire && guard++ < 4)
                    {
                        // count from the moment the gun became ready, not from the frame that noticed it, so rates hold at low frame rates
                        double step = 1.0 / g.Rate; g.NextFire = (Clock - g.NextFire < (g.Def.Automatic ? 0.05 : dt) ? g.NextFire : Clock) + step;
                        FireShot(g); if (!g.Def.Automatic) { _fireBuf = 0; break; }
                    }
                }
            }
            if (!inp.Fire) _dry = false;
        }
        else
        {
            _knifeWait -= dt;
            if (_stroke < 0 && _knifeWait <= 0 && CanFire && (_fireBuf > 0 || inp.AimPressed))
            {
                _stab = !(_fireBuf > 0); _stroke = 0; _strokeHit = false; _strokeDur = _stab ? 0.46f : 0.40f; _knifeWait = _stab ? 0.56f : 0.48f; _fireBuf = 0; Sfx.Play(_stab ? Snd.KnifeStab : Snd.KnifeSlash, -2, R(0.95f, 1.06f));
            }
            if (_stroke >= 0)
            {
                float s0 = _stroke; _stroke += dt / _strokeDur; float w0 = 0.22f, w1 = _stab ? 0.56f : 0.62f;
                if (!_strokeHit) for (float s = MathF.Max(s0, w0); s < MathF.Min(_stroke, w1); s += 0.05f) if (KnifeSample((s - w0) / (w1 - w0))) { _strokeHit = true; break; }
                if (_stroke >= 1f) _stroke = -1;
            }
        }
    }

    bool KnifeSample(float u)
    {
        Basis cb = Cam.GlobalBasis; Vector3 o = EyePos; float mir = LeftHold ? -1 : 1; Vector3 d; float reach; Vector3 along = -cb.X * mir;
        if (_stab) { d = -cb.Z; reach = Mathf.Lerp(0.55f, 1.05f, MathF.Sin(MathF.Min(u, 1) * MathF.PI * 0.6f)); }
        else { float a = Mathf.Lerp(0.62f, -0.62f, u) * mir; d = (cb * new Basis(Vector3.Up, -a) * new Vector3(0, -0.06f + 0.10f * (0.5f - u), -1)).Normalized(); reach = 0.98f; along = (-cb.X * mir - cb.Y * 0.28f).Normalized(); }
        if (!Mgr.Knife(o, d, reach, along, _stab, Gun.Def, out bool armor, out _, out _)) return false;
        if (armor) ArmorWarn = 1.6f; _trauma = MathF.Min(1, _trauma + 0.10f); return true;
    }

    void FireShot(WeaponState g)
    {
        int id = (int)g.Def.Id; g.Rounds--; ShotsFired++; _shotCount[id]++; _since[id] = 0;
        Vector3 o = EyePos, d = -Cam.GlobalBasis.Z; var rig = RigOf(g.Def.Id); Vector3 mz = rig.GlobalTransform * rig.MuzzlePoint; Basis rb = rig.GlobalBasis;
        var rep = Mgr.Shoot(o, d, g); if (rep.ArmorBlocked) ArmorWarn = 1.6f;
        Sfx.Play(g.Def.Id switch { WeaponId.Pistol9 => Snd.ShotPistol, WeaponId.Magnum500 => Snd.ShotMagnum500, WeaponId.Magnum5000 => Snd.ShotMagnum5000, WeaponId.Ak47 => Snd.ShotAk, WeaponId.Ak50 => Snd.ShotAk50, _ => Snd.ShotM249 }, 0, R(0.97f, 1.03f));
        if (g.Def.Id is WeaponId.Magnum500 or WeaponId.Magnum5000) Sfx.Play(Snd.CylinderTick, -14);
        float k = g.Def.Recoil * (OneHanded ? 1.24f : 1f), vis = k * (1f - 0.42f * Aim); float big = MathF.Min(1.6f, MathF.Sqrt(k));
        _recoilV += 2.1f * big * (1 - 0.35f * Aim); _recoilPV += (3.1f * vis) / (1 + 0.12f * vis) * (Aim > 0.5f ? 0.55f : 1f);
        float auto = g.Def.Automatic ? 0.55f : 1f; _kickV += new Vector2(R(-0.35f, 0.35f) * vis, vis * 0.95f) * auto; _rollV += R(-0.5f, 0.5f) * vis * auto; _trauma = MathF.Min(1, _trauma + 0.035f * vis);
        _flashT = 0.045f; _flash.Scale = Vector3.One * R(0.85f, 1.2f) * (0.7f + 0.35f * big) * (g.Def.Id is WeaponId.Pistol9 ? 0.75f : 1f); _flashMat.SetShaderParameter("seed", R(0, 10)); _flash.SetMeta("roll", R(0, 6.28f));
        _flashLight.LightEnergy = 3.2f + 1.8f * big; _flashLight.OmniRange = 7.5f + 3f * big;
        Fx.Smoke(mz, d, g.Def.Automatic ? 1 : 2 + (int)k / 2, 0.05f + 0.03f * big, g.Def.Automatic ? 0.13f : 0.20f);
        float el = (rep.End - mz).Length(); if (el > 1.5f) Fx.Tracer(mz, rep.End, 0.006f + 0.003f * big);
        if (rig.EjectsCases) Fx.Case_(g.Def.Id, rig.GlobalTransform * rig.EjectPoint, rb.X * R(1.8f, 2.8f) * (_leftK > 0.5f ? 1 : 1) + rb.Y * R(1.2f, 2.1f) + rb.Z * R(-0.2f, 0.5f) + Vel, rb);
    }

    // ---- camera, weapon and body placement ---------------------------------------------------

    void Feel(float dt)
    {
        // springs run in small steps so that they behave the same at any frame rate
        int n = Math.Clamp((int)(dt / 0.004f) + 1, 1, 24); float h = dt / n;
        for (int i = 0; i < n; i++)
        {
            _kickV += (-_kick * 150f - _kickV * 17f) * h; _kick += _kickV * h; _rollV += (-_rollKick * 130f - _rollV * 13f) * h; _rollKick += _rollV * h;
            _recoilV += (-_recoil * 380f - _recoilV * 26f) * h; _recoil += _recoilV * h; _recoilPV += (-_recoilP * 260f - _recoilPV * 21f) * h; _recoilP += _recoilPV * h;
        }
        _trauma = MathF.Max(0, _trauma - dt * 1.7f); if (_flashT > 0) _flashT -= dt;
    }

    void Place(float dt)
    {
        float t = (float)Clock, ph = _phase * MathF.Tau, limp = (LegL ^ LegR) ? 1 : 0; Basis yb = PoseSolver.Yaw(Yaw);
        float amt = _bob * (Sprinting ? 1.35f : Crouched ? 0.5f : 0.75f) * (1 - 0.7f * Aim);
        float by = MathF.Cos(ph * 2) * 0.020f * amt, bx = MathF.Sin(ph) * 0.016f * amt; float bad = LegL ? 0.25f : 0.75f, dip = limp * _bob * MathF.Max(0, MathF.Sin((_phase + bad) * MathF.Tau));
        by -= dip * 0.055f; _leanRoll = MathExt.Damp(_leanRoll, limp * (LegL ? 1 : -1) * (0.018f + 0.050f * dip) + _crawlK * 0.05f * MathF.Sin(ph), 12, dt);
        float br = MathF.Sin(t * Mathf.Lerp(1.5f, 4.2f, MathF.Max(_exert, MathF.Min(1, Loss * 0.5f)))) * (0.0025f + 0.006f * MathF.Max(_exert, MathF.Min(1, Loss * 0.4f)));
        float tr = _trauma * _trauma; Vector3 sh = new Vector3(Noise3.Value(new Vector3(t * 23, 1, 0), 1) - .5f, Noise3.Value(new Vector3(t * 25, 5, 0), 2) - .5f, Noise3.Value(new Vector3(t * 21, 9, 0), 3) - .5f) * tr;
        Basis view = yb * new Basis(Vector3.Right, Pitch + _kick.Y * 0.055f + sh.X * 0.10f) * new Basis(Vector3.Up, _kick.X * 0.05f + sh.Y * 0.10f) * new Basis(Vector3.Back, _leanRoll + _rollKick * 0.075f + sh.Z * 0.12f + bx * 0.25f);
        float down = MathF.Max(0, -Pitch); Vector3 fwd = yb * Vector3.Forward;
        Vector3 eye = Pos + Vector3.Up * (_eye + by + br - down * 0.045f * (1 - _crawlK)) + yb * new Vector3(bx, 0, 0) + fwd * (0.045f + 0.085f * MathF.Sin(MathF.Min(down, 1.5f))) + sh * 0.05f;
        // never let the lens poke into a wall
        if (World.Ray(Pos + Vector3.Up * _eye, fwd, 0.30f, out float wd, out _) && wd < 0.22f) eye -= fwd * MathF.Min(0.22f - wd, 0.14f);
        Cam.GlobalTransform = new Transform3D(view, eye);
        PlaceWeapon(dt, view, eye, ph, amt, out var pose, out Transform3D rigX);
        PlaceBody(dt, yb, view, eye, pose, rigX);
    }

    static readonly Vector3 PalmR = Rig.Joint[9] + Rig.ArmDir * 0.055f - Rig.ArmBack * 0.0145f;
    static readonly Basis HandR0 = new(new Vector3(0, 0, 1), Rig.ArmBack, -Rig.ArmDir), HandL0 = new(new Vector3(0, 0, -1), Rig.M(Rig.ArmBack), -Rig.M(Rig.ArmDir));

    static Transform3D MirrorX(Transform3D t)
    {
        Vector3 y = Rig.M(t.Basis.Y), z = Rig.M(t.Basis.Z); return new Transform3D(new Basis(y.Cross(z), y, z), Rig.M(t.Origin));
    }

    void PlaceWeapon(float dt, Basis view, Vector3 eye, float ph, float amt, out WeaponPose pose, out Transform3D x)
    {
        var g = Gun; var rig = RigOf(Loadout.Held); float mir = Mathf.Lerp(1, -1, _leftK), a = MathExt.Smooth(Aim); int id = (int)Loadout.Held;
        var an = new WeaponAnim { SinceShot = _since[id], ShotInterval = g.Def.IsGun ? 1f / g.Rate : 1, ShotCount = _shotCount[id], Trigger = _trigger, Reload = ReloadT, Rounds = g.Rounds, ReloadFromEmpty = _reloadEmpty, Stroke = _stroke, Stab = _stab };
        pose = rig.Pose(an);
        Vector3 hip = rig.HipOffset; hip.X *= mir; if (_crawlK > 0) hip += new Vector3(0, 0.03f, 0.03f) * _crawlK;
        Vector3 ads = new Vector3(0, 0, -rig.EyeRelief) - rig.SightPoint; Vector3 p = hip.Lerp(ads, a); float free = 1 - a * 0.88f;
        float rs = 1 - MathExt.Smooth(_raise), sk = MathExt.Smooth(_sprintK); bool longGun = Loadout.Held is WeaponId.Ak47 or WeaponId.Ak50 or WeaponId.M249;
        p += new Vector3(MathF.Sin(ph) * 0.012f * mir, -MathF.Abs(MathF.Cos(ph)) * 0.013f, 0) * amt * (Sprinting ? 2.0f : 1f) * free; p += new Vector3(-_sway.X * 0.9f, _sway.Y * 0.9f, 0) * free;
        p.Y += MathF.Sin((float)Clock * 1.6f) * 0.0022f * free; p += new Vector3(0, -0.32f, 0.10f) * rs; p += new Vector3(longGun ? -0.02f * mir : 0.0f, -0.10f, longGun ? 0.05f : 0.07f) * sk;
        Vector3 e = new(-0.95f * rs - 0.42f * sk, (longGun ? 0.62f : 0.25f) * sk * mir + 0.25f * rs * mir, (longGun ? 0.12f : 0.10f) * sk * -mir); e.X += -_sway.Y * 0.8f * free; e.Y += -_sway.X * 1.1f * free; e.Z += _sway.X * 1.2f * free;
        // recoil: straight back and muzzle up around the grip
        float rp = _recoilP * 0.16f * (1 - 0.35f * a); p += new Vector3(0, rp * 0.05f, _recoil * 0.62f); e.X += rp; e.Z += rp * 0.12f * mir * free;
        // pull in when something is right in front of the muzzle
        float len = -rig.MuzzlePoint.Z + -p.Z + 0.05f; float wd = World.Ray(eye, -view.Z, len + 0.3f, out float td, out _) ? td : 99; float push = Math.Clamp((len - wd) / 0.45f, 0, 1); _wall = MathExt.Damp(_wall, push, 14, dt); p += new Vector3(0, -0.05f, 0.22f) * _wall; e.X += 0.55f * _wall * (id == 3 ? 0 : 1);
        Transform3D ro = pose.RootOffset; if (_leftK > 0.5f) ro = MirrorX(ro);
        x = new Transform3D(view, eye) * new Transform3D(Basis.FromEuler(e), p) * ro; rig.GlobalTransform = x;
        bool vis = !ArmsLost; if (rig.Visible != vis) rig.Visible = vis;
        // muzzle flash
        bool f = _flashT > 0 && vis; if (_flash.Visible != f) { _flash.Visible = f; _flashLight.Visible = f; }
        if (f) { Vector3 mz = x * rig.MuzzlePoint; _flash.GlobalTransform = new Transform3D(x.Basis * new Basis(Vector3.Back, (float)_flash.GetMeta("roll", 0f)) * Basis.FromScale(_flash.Scale), mz); _flashLight.GlobalPosition = mz - x.Basis.Z * 0.15f; _flashMat.SetShaderParameter("fade", _flashT / 0.045f); }
    }

    void PlaceBody(float dt, Basis yb, Basis view, Vector3 eye, WeaponPose wp, Transform3D rigX)
    {
        Basis bb = PoseSolver.Yaw(_bodyYaw); Vector3 fwd = bb * Vector3.Forward, rt = bb * Vector3.Right; float down = MathF.Max(0, -Pitch);
        var p = new PoseIn { Scale = 1, Root = Pos, Yaw = _bodyYaw, HandRotSet = true };
        float bob = MathF.Cos(_phase * MathF.Tau * 2) * 0.018f * _bob; p.PelvisH = Mathf.Lerp(Mathf.Lerp(0.945f, 0.50f, _crouchK), 0.17f, _crawlK) + bob;
        float lean = (Sprinting ? 0.16f : 0.03f) * _bob; p.PelvisPitch = Mathf.Lerp(Mathf.Lerp(0.02f + lean, 0.30f, _crouchK), 1.36f, _crawlK); p.SpinePitch = Mathf.Lerp(Mathf.Lerp(0.05f + lean, 0.30f, _crouchK), -0.12f, _crawlK) + down * 0.05f;
        float ty = Math.Clamp(MathExt.AngleDiff(_bodyYaw, Yaw), -0.6f, 0.6f); p.SpineYaw = ty * 0.8f + MathF.Sin(_phase * MathF.Tau) * 0.05f * _bob; p.PelvisRoll = _leanRoll * 0.8f;
        if (LegL ^ LegR) p.PelvisOff = rt * (LegL ? 0.04f : -0.04f);
        // hang the body from the neck so that the camera always sits where the head would be
        p.FootL = p.FootR = Pos; p.HandL = p.HandR = eye; p.HandBasisL = p.HandBasisR = Basis.Identity;
        PoseSolver.Solve(p, _pose);
        Vector3 neck = Pos - fwd * Mathf.Lerp(0.062f, 0.10f, _crawlK) - (_pose.J[3] - Pos).Flat(); Vector3 root = new(neck.X, 0, neck.Z); p.Root = root;
        // legs
        for (int i = 0; i < 2; i++)
        {
            Vector3 f = Pos - fwd * Mathf.Lerp(0.05f, 0.10f, _crouchK) + _foot[i] + Vector3.Up * (0.082f + _footLift[i]); float o = i == 0 ? -1 : 1;
            if (_crouchK > 0.01f) f += (rt * o * 0.05f + fwd * (i == 0 ? 0.17f : -0.13f) * (1 - _bob)) * _crouchK;
            if (_crawlK > 0.01f) f = f.Lerp(root - fwd * (0.80f + 0.05f * MathF.Sin(_phase * MathF.Tau + i * 3)) + rt * o * 0.13f + Vector3.Up * 0.07f, _crawlK);
            float fp = _footPitch[i] + (_crouchK * (i == 1 ? 0.55f : 0f)) * (1 - _bob) + _crawlK * 1.2f; if (i == 0) { p.FootL = f; p.FootPitchL = fp; p.FootYawL = _bodyYaw + 0.10f; } else { p.FootR = f; p.FootPitchR = fp; p.FootYawR = _bodyYaw - 0.10f; }
        }
        // arms: grip frames from the weapon rig, or hanging loose
        bool left = _leftK > 0.5f; Transform3D gripMain = rigX * (left ? MirrorX(wp.RightHand) : wp.RightHand), gripSup = rigX * wp.LeftHand; float cMain = wp.RightCurl, cSup = wp.LeftCurl;
        for (int i = 0; i < 2; i++)
        {
            bool right = i == 1, dead = right ? ArmR : ArmL, main = right != left; float o = right ? 1 : -1;
            Transform3D g = main ? gripMain : gripSup; float curl = main ? cMain : cSup; bool loose = dead || ArmsLost || (!main && left);
            Vector3 sh = _pose.J[right ? 7 : 4]; Vector3 pole = (view * new Vector3(o * 0.62f, -0.78f, 0.12f)).Normalized();
            Basis hb; Vector3 wrist;
            if (loose)
            {
                float sw = MathF.Sin(_phase * MathF.Tau + (right ? 0 : 3.1f)) * 0.07f * _bob + MathF.Sin((float)Clock * 2.1f + i) * 0.012f; Vector3 dn = (Vector3.Down + rt * o * 0.16f + fwd * (0.10f + sw)).Normalized();
                wrist = sh + dn * 0.525f; hb = PoseSolver.Align(right ? Rig.ArmDir : Rig.M(Rig.ArmDir), Vector3.Back, dn, -fwd); curl = 0.22f; pole = -fwd; if (_crawlK > 0.5f) wrist = sh + (rt * o * 0.3f - fwd * 0.35f) + Vector3.Up * -0.05f;
            }
            else
            {
                Basis r0 = right ? HandR0 : HandL0; hb = g.Basis.Orthonormalized() * r0.Transposed(); Vector3 palm = right ? PalmR : Rig.M(PalmR), w0 = Rig.Joint[right ? 9 : 6]; wrist = g.Origin + hb * (w0 - palm);
            }
            if (right) { p.HandR = wrist; p.HandBasisR = hb; p.ElbowR = pole; _curlR = MathExt.Damp(_curlR, curl, 22, dt); } else { p.HandL = wrist; p.HandBasisL = hb; p.ElbowL = pole; _curlL = MathExt.Damp(_curlL, curl, 22, dt); }
        }
        PoseSolver.Solve(p, _pose);
        Vector3 org = _pose.C[2];
        for (int s = 0; s < Rig.N; s++)
        {
            var t = new Transform3D(_pose.R[s], _pose.C[s] - org - _pose.R[s] * Rig.Center[s]); RS.SkeletonBoneSetTransform(_skel, s, t);
            if (s is 6 or 9) { bool r = s == 9; PoseSolver.Fingers(r, r ? _curlR : _curlL, out var fa, out var fb, out var th); int k = Rig.BoneFing + (r ? 3 : 0); RS.SkeletonBoneSetTransform(_skel, k, t * fa); RS.SkeletonBoneSetTransform(_skel, k + 1, t * fb); RS.SkeletonBoneSetTransform(_skel, k + 2, t * th); }
        }
        var ox = new Transform3D(Basis.Identity, org); for (int s = 0; s < Rig.N; s++) RS.InstanceSetTransform(_inst[s], ox);
    }
    float _curlL = 0.3f, _curlR = 0.6f;

    public void SetBodyVisible(bool v) { foreach (var i in _inst) RS.InstanceSetVisible(i, v); if (!v) foreach (var r in _rigs) if (r != null) r.Visible = false; }

    public string Restrictions()
    {
        string s = ""; void A(bool b, string n) { if (b) s += (s.Length > 0 ? ", " : "") + n; }
        A(ArmL, "Left arm"); A(ArmR, "Right arm"); A(LegL, "Left leg"); A(LegR, "Right leg"); return s.Length == 0 ? "None" : s;
    }

    // ---- muzzle flash ------------------------------------------------------------------------

    static ArrayMesh FlashMesh()
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float k) { st.SetColor(new Color(k, 0, 0)); st.SetUV(new Vector2(0, 0)); st.AddVertex(a); st.SetUV(new Vector2(1, 0)); st.AddVertex(b); st.SetUV(new Vector2(1, 1)); st.AddVertex(c); st.SetUV(new Vector2(0, 0)); st.AddVertex(a); st.SetUV(new Vector2(1, 1)); st.AddVertex(c); st.SetUV(new Vector2(0, 1)); st.AddVertex(d); }
        float s = 0.17f; Q(new(-s, -s, -0.02f), new(s, -s, -0.02f), new(s, s, -0.02f), new(-s, s, -0.02f), 0);
        for (int i = 0; i < 3; i++) { Vector3 u = new Vector3(MathF.Cos(i * MathF.PI / 3), MathF.Sin(i * MathF.PI / 3), 0) * 0.075f; Vector3 z = new(0, 0, -0.46f); Q(-u, u, u + z, -u + z, 1); }
        return st.Commit();
    }

    const string FlashCode = @"shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
uniform float seed = 0.0; uniform float fade = 1.0; varying float k;
float h(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7)) + seed * 13.7) * 43758.5453); }
void vertex(){ k = COLOR.r; }
void fragment(){
	vec2 q = UV * 2.0 - 1.0; float a;
	if (k < 0.5) { float r = length(q), an = atan(q.y, q.x); float sp = 0.42 + 0.34 * abs(sin(an * 2.5 + seed)) + 0.22 * abs(sin(an * 4.0 + seed * 3.0)); a = pow(clamp(1.0 - r / sp, 0.0, 1.0), 1.5) + 0.8 * pow(clamp(1.0 - r * 2.4, 0.0, 1.0), 2.0); }
	else { float w = 1.0 - abs(q.x); float l = 1.0 - UV.y; a = pow(clamp(w * (0.35 + 0.9 * UV.y) * 1.2 - (1.0 - l) * 0.55, 0.0, 1.0), 1.4) * smoothstep(0.0, 0.08, UV.y); }
	ALBEDO = mix(vec3(1.0, 0.30, 0.05), vec3(1.0, 0.86, 0.58), clamp(a * 1.5 - 0.15, 0.0, 1.0)) * a * 12.0 * fade; ALPHA = clamp(a, 0.0, 1.0);
}";
}

