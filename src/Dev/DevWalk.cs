using System;
using System.Collections.Generic;
using Godot;

namespace Nightglass;

/// <summary>Developer-only walker test bench: godot --path . -- --dev-walk=NAME</summary>
public partial class DevWalk : Node3D
{
    Room _room; WalkerManager _m; Fx _fx; Camera3D _cam; string _mode; double _t; int _shot; Vector3 _player = new(0, 0, 9); int _tick;
    readonly Dictionary<Walker, WalkerStatus> _st = new(); readonly Loadout _lo = new();
    float _kMin = 9, _kMax = -9, _eMin = 9, _eMax = -9;
    float _fpsT; int _fpsN; double _tickMs, _renderMs; int _tn, _rn;

    public override void _Ready()
    {
        _mode = Dev.Value("--dev-walk") ?? "basic"; Sfx.Muted = true;
        _room = RoomFactory.Create(_mode.StartsWith("cond") ? AreaId.Condition : AreaId.Approach); AddChild(_room);
        _fx = new Fx(); AddChild(_fx); _m = new WalkerManager(); AddChild(_m); _m.Setup(_room); _fx.Setup(_m.World);
        _m.PlayerStruck = (w, d, a) => GD.Print($"[{_t:0.00}] #{w.Number} {w.Spec.Type} STRUCK player loss {w.Spec.Loss}");
        _cam = new Camera3D { Fov = 50 }; AddChild(_cam); _cam.Current = true;
        switch (_mode)
        {
            case "crowd": _m.SpawnGroup(GroupKind.Mixed, 40, _player, _room.Layout); _cam.LookAtFromPosition(new Vector3(7.5f, 4.5f, 9), new Vector3(0, 0.8f, -6)); break;
            case "ragdoll": for (int i = 0; i < 4; i++) _m.Add(i == 3 ? WalkerType.Runner : i == 1 ? WalkerType.Armored : WalkerType.Standard, new Vector3(-1.8f + i * 1.2f, 0, 0), MathF.PI, true); _cam.LookAtFromPosition(new Vector3(0, 2.0f, 3.4f), new Vector3(0, 0.35f, -0.9f)); break;
            case "gore": for (int i = 0; i < 4; i++) _m.Add(WalkerType.Standard, new Vector3(-1.8f + i * 1.2f, 0, 0), MathF.PI, true); _cam.LookAtFromPosition(new Vector3(0, 1.5f, 3.2f), new Vector3(0, 0.85f, 0)); break;
            case "close": _m.Add(WalkerType.Standard, new Vector3(-0.75f, 0, 0), MathF.PI, true); _m.Add(WalkerType.Standard, new Vector3(0.75f, 0, 0), MathF.PI, true); _cam.LookAtFromPosition(new Vector3(0, 1.35f, 2.1f), new Vector3(0, 1.1f, 0)); break;
            case "hits": case "fall": case "rise": case "pierce": case "boom":
                for (int i = 0; i < 5; i++) _m.Add(i == 3 ? WalkerType.Armored : i == 4 ? WalkerType.Giant : WalkerType.Standard, new Vector3(-4 + i * 1.9f, 0, 0), MathF.PI, true);
                _cam.LookAtFromPosition(new Vector3(-0.4f, 1.6f, 4.6f), new Vector3(-0.4f, 1.0f, 0)); break;
            default: _m.SpawnOpening(_room.Layout, _player); _cam.LookAtFromPosition(new Vector3(5.5f, 2.2f, 4), new Vector3(0, 1.0f, -8)); break;
        }
        GD.Print("walkers ", _m.Walkers.Count);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta; _t += dt; _tick++;
        var pv = new PlayerView { Pos = _player, Eye = _player + Vector3.Up * 1.65f, Radius = 0.3f };
        var sw = System.Diagnostics.Stopwatch.StartNew(); _m.Tick(dt, pv); _fx.Tick(dt); _tickMs += sw.Elapsed.TotalMilliseconds; _tn++;
        foreach (var w in _m.Walkers) { var s = w.Status; if (!_st.TryGetValue(w, out var o) || o != s) { _st[w] = s; if (_m.Walkers.Count < 9) GD.Print($"[{_t:0.00}] #{w.Number} {w.Spec.Type} -> {s}  cond {w.Condition:0.0} bleed {w.BleedRate:0.00} pelvisY {w.Main[0].P1.Y:0.00}"); } }
        Script();
    }

    void Fire(WeaponId id, AmmoType a, Vector3 from, Vector3 to, int lvl = 0)
    {
        var g = _lo[id]; g.Ammo = a; g.Levels[2] = lvl; var r = _m.Shoot(from, (to - from).Normalized(), g);
        GD.Print($"[{_t:0.00}] {id} {a} walker={r.HitWalker} struck={r.Struck} armor={r.ArmorBlocked} boom={r.Exploded}");
    }

    void Script()
    {
        Vector3 e = new(0, 1.6f, 5);
        Vector3 C(int i) => _m.Walkers[i].ChestPos;
        if (_mode == "gore")
        {
            Vector3 PP(int w, int s) => _m.Walkers[w].Main[s].P1;
            if (_tick == 40) { Fire(WeaponId.Pistol9, AmmoType.Explosive, PP(0, 8) + new Vector3(0, 0, 3), PP(0, 8)); Fire(WeaponId.Magnum5000, AmmoType.Normal, PP(1, 3) + new Vector3(0, 0.04f, 3), PP(1, 3) + new Vector3(0, 0.04f, 0)); Fire(WeaponId.Magnum500, AmmoType.Explosive, PP(2, 13) + new Vector3(0, 0, 3), PP(2, 13)); Fire(WeaponId.Magnum5000, AmmoType.Explosive, PP(3, 1) + new Vector3(0, 0, 3), PP(3, 1)); }
            if (_tick is 46 or 60 or 100 or 170) Shot();
            if (_tick == 175) { var a = _m.Walkers[1].ChestPos; _cam.LookAtFromPosition(a + new Vector3(0.5f, 0.8f, 0.8f), a); } if (_tick == 180) Shot();
            if (_tick == 185) { var a = _m.Walkers[2].ChestPos; _cam.LookAtFromPosition(a + new Vector3(0.6f, 1.2f, 1.0f), a + new Vector3(0, 0, 0.3f)); } if (_tick == 190) Shot();
            if (_tick > 196) { foreach (var w in _m.Walkers) GD.Print($"#{w.Number} {w.Status} bodies {w.BodiesLeft} sep {w.Separations} feet {w.FeetDown}"); GetTree().Quit(); }
        }
        if (_mode == "ragdoll")
        {
            if (_tick == 40) { Fire(WeaponId.Ak50, AmmoType.Normal, C(0) + new Vector3(0.1f, 0.15f, 4), C(0) + new Vector3(0.08f, 0.1f, 0), 5); Fire(WeaponId.Magnum500, AmmoType.Explosive, C(1) + new Vector3(0, 0, 4), C(1)); Fire(WeaponId.Ak50, AmmoType.Normal, _m.Walkers[2].Main[13].P1 + new Vector3(0, 0.2f, 3), _m.Walkers[2].Main[13].P1, 5); Fire(WeaponId.Magnum500, AmmoType.Piercing, _m.Walkers[3].HeadPos + new Vector3(0, 0.04f, 3), _m.Walkers[3].HeadPos + new Vector3(0, 0.04f, 0)); }
            foreach (var w in _m.Walkers) { if (w.State != Walker.Mode.Down) continue; foreach (int s in new[] { 11, 14, 5, 8 }) { if (w.Main[s].Gone || w.Main[s].Up == null) continue; var u = new Basis(w.Main[s].Up.Q1); var l = new Basis(w.Main[s].Q1); Vector3 a = u.Transposed() * (l * Rig.Axis[s]); Vector3 r = Rig.Axis[s]; Vector3 hx = s is 11 or 14 ? Vector3.Left : s == 8 ? Rig.ArmBack : new Vector3(Rig.ArmBack.X, -Rig.ArmBack.Y, 0); float ang = MathF.Atan2(r.Cross(a).Dot(hx), r.Dot(a)); if (s is 11 or 14) { _kMin = MathF.Min(_kMin, ang); _kMax = MathF.Max(_kMax, ang); } else { _eMin = MathF.Min(_eMin, ang); _eMax = MathF.Max(_eMax, ang); } } }
            if (_tick is 48 or 56 or 66 or 80 or 100 or 130 or 170 or 200 or 230) Shot();
            if (_tick > 236) { GD.Print($"knee {_kMin:0.00}..{_kMax:0.00}  elbow {_eMin:0.00}..{_eMax:0.00} (flex positive)"); GetTree().Quit(); }
        }
        if (_mode == "close")
        {
            if (_tick == 40) foreach (var w in _m.Walkers) GD.Print($"foot centres {w.Main[12].P1.Y:0.000} {w.Main[15].P1.Y:0.000} (rest 0.042) pelvis {w.Main[0].P1.Y:0.000}");
            if (_tick == 60) { Fire(WeaponId.Magnum500, AmmoType.Piercing, new Vector3(-0.6f, 1.4f, 3), C(0) + new Vector3(0.06f, 0.04f, 0)); Fire(WeaponId.Pistol9, AmmoType.Explosive, new Vector3(0.75f, 1.4f, 3), C(1) + new Vector3(-0.02f, 0.02f, 0)); }
            if (_tick == 75) { Fire(WeaponId.Pistol9, AmmoType.Piercing, new Vector3(-0.75f, 1.2f, 3), C(0) + new Vector3(-0.08f, -0.14f, 0)); Fire(WeaponId.Ak47, AmmoType.Normal, new Vector3(0.75f, 1.2f, 3), C(1) + new Vector3(0.05f, -0.22f, 0)); Fire(WeaponId.Pistol9, AmmoType.Normal, new Vector3(0.75f, 1.6f, 3), _m.Walkers[1].Main[13].P1); }
            if (_tick is 110) Shot();
            if (_tick == 115) { Vector3 a = C(0); _cam.LookAtFromPosition(a + new Vector3(0.10f, 0.12f, 0.85f), a + new Vector3(0, -0.03f, 0)); } if (_tick == 120) Shot();
            if (_tick == 125) { Vector3 a = C(1); _cam.LookAtFromPosition(a + new Vector3(-0.15f, 0.05f, 0.85f), a + new Vector3(0, -0.06f, 0)); } if (_tick == 130) Shot();
            if (_tick == 135) { Vector3 a = C(0); _cam.LookAtFromPosition(a + new Vector3(-0.2f, 0.12f, -0.95f), a + new Vector3(0, -0.03f, 0)); } if (_tick == 140) { Shot(); }
            if (_tick == 145) { Vector3 a = _m.Walkers[0].Pos; _cam.LookAtFromPosition(a + new Vector3(0.7f, 0.35f, 1.1f), a + new Vector3(0.2f, 0.1f, 0)); } if (_tick == 150) Shot(); if (_tick > 156) GetTree().Quit();
        }
        if (_mode == "hits")
        {
            if (_tick == 60) { Fire(WeaponId.Pistol9, AmmoType.Normal, e, C(0) + new Vector3(0.05f, 0.02f, 0)); Fire(WeaponId.Magnum500, AmmoType.Normal, e, C(1) + new Vector3(0.08f, 0.02f, 0)); Fire(WeaponId.Ak50, AmmoType.Normal, e, C(2) + new Vector3(0.1f, 0.05f, 0)); Fire(WeaponId.Magnum500, AmmoType.Normal, e, C(3)); Fire(WeaponId.Magnum500, AmmoType.Normal, e, C(4)); }
            if (_tick is 66 or 72 or 84 or 100) Shot();
        }
        if (_mode == "fall")
        {
            if (_tick == 60) { Fire(WeaponId.Magnum5000, AmmoType.Normal, e, C(0)); Fire(WeaponId.Ak50, AmmoType.Normal, e, C(1), 5); Fire(WeaponId.Magnum500, AmmoType.Normal, e, C(2) + new Vector3(0.0f, -0.65f, 0)); Fire(WeaponId.Magnum5000, AmmoType.Normal, e, C(3)); Fire(WeaponId.Magnum5000, AmmoType.Normal, e, C(4)); }
            if (_tick is 72 or 90 or 120 or 200 or 300 or 340 or 380 or 420) Shot();
        }
        if (_mode == "pierce")
        {
            if (_tick == 60) { Fire(WeaponId.Magnum500, AmmoType.Piercing, e, C(0) + new Vector3(0.07f, 0.05f, 0)); Fire(WeaponId.Pistol9, AmmoType.Piercing, e, C(1) + new Vector3(0.07f, -0.02f, 0)); Fire(WeaponId.Ak47, AmmoType.Piercing, e, C(2) + new Vector3(-0.08f, -0.12f, 0)); Fire(WeaponId.Magnum5000, AmmoType.Piercing, e, C(3) + new Vector3(0.08f, 0, 0)); Fire(WeaponId.Magnum5000, AmmoType.Piercing, e, C(4)); }
            if (_tick is 63 or 90 or 150) Shot();
        }
        if (_mode == "boom")
        {
            if (_tick == 60) { Fire(WeaponId.Pistol9, AmmoType.Explosive, e, C(0) + new Vector3(0.05f, 0, 0)); Fire(WeaponId.Magnum500, AmmoType.Explosive, e, C(1) + new Vector3(0.05f, 0, 0)); Fire(WeaponId.Pistol9, AmmoType.Explosive, e, C(2) + new Vector3(0.12f, -0.65f, 0)); Fire(WeaponId.Magnum500, AmmoType.Explosive, e, C(3)); }
            if (_tick == 61) Fire(WeaponId.Magnum5000, AmmoType.Explosive, e, C(4));
            if (_tick is 63 or 66 or 80 or 120 or 200) Shot();
        }
        if (_mode == "basic" && _tick % 90 == 30) { Shot(); if (_tick > 1100) GetTree().Quit(); }
        if (_mode == "crowd" && _tick % 150 == 60) { Shot(); GD.Print($"fps {_fpsN / MathF.Max(_fpsT, 0.01f):0} tick {_tickMs / _tn:0.00}ms render {_renderMs / MathF.Max(1, _rn):0.00}ms"); _fpsN = 0; _fpsT = 0; _tickMs = 0; _tn = 0; _renderMs = 0; _rn = 0; if (_tick > 1000) GetTree().Quit(); }
        if (_mode is "hits" or "fall" or "pierce" or "boom" && _tick > 460) GetTree().Quit();
    }

    async void Shot() { int n = _shot++; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); var im = GetViewport().GetTexture().GetImage(); im.SavePng(Dev.Dir + $"w_{_mode}_{n:00}.png"); }

    public override void _Process(double delta)
    {
        _fpsT += (float)delta; _fpsN++;
        var sw = System.Diagnostics.Stopwatch.StartNew(); _m.Render((float)Engine.GetPhysicsInterpolationFraction()); _fx.Render((float)delta); _renderMs += sw.Elapsed.TotalMilliseconds; _rn++;
        _room.Animate((float)delta);
    }
}




