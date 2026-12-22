using System;
using System.Collections.Generic;
using Godot;

namespace Nightglass;

/// <summary>Voice pools and buses for the synthesized sound bank.</summary>
public partial class Sfx : Node
{
    static Sfx I;
    readonly List<AudioStreamPlayer3D> _p3 = new(); readonly List<AudioStreamPlayer> _p2 = new(), _ui = new();
    readonly double[] _last = new double[(int)Snd.Count]; readonly Random _r = new(5);
    AudioStreamPlayer _loop; Snd _loopId = Snd.Count; float _loopDb, _loopTarget; int _n3, _n2, _nu; double _t;
    public static bool Ready_; public static bool Muted;

    public override void _Ready()
    {
        I = this; ProcessMode = ProcessModeEnum.Always;
        if (AudioServer.GetBusIndex("World") < 0)
        {
            AudioServer.AddBus(1); AudioServer.SetBusName(1, "World"); AudioServer.SetBusSend(1, "Master");
            AudioServer.AddBusEffect(1, new AudioEffectReverb { RoomSize = 0.62f, Damping = 0.55f, Wet = 0.10f, Dry = 1f, Spread = 0.8f, PredelayMsec = 22 });
            AudioServer.AddBus(2); AudioServer.SetBusName(2, "Ui"); AudioServer.SetBusSend(2, "Master");
            AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -0.8f, PreGainDb = -1.5f });
        }
        var world = new Node { ProcessMode = ProcessModeEnum.Pausable, Name = "WorldVoices" }; AddChild(world);
        for (int i = 0; i < 44; i++) { var p = new AudioStreamPlayer3D { Bus = "World", UnitSize = 7f, MaxDistance = 60, AttenuationFilterCutoffHz = 9000, AttenuationFilterDb = -14, PanningStrength = 0.9f, MaxPolyphony = 1 }; world.AddChild(p); _p3.Add(p); }
        for (int i = 0; i < 20; i++) { var p = new AudioStreamPlayer { Bus = "World" }; world.AddChild(p); _p2.Add(p); }
        for (int i = 0; i < 6; i++) { var p = new AudioStreamPlayer { Bus = "Ui" }; AddChild(p); _ui.Add(p); }
        _loop = new AudioStreamPlayer { Bus = "Ui" }; AddChild(_loop);
    }

    static float MinGap(Snd s) => s switch
    {
        Snd.StepWalker or Snd.StepDrag or Snd.StepRunner => 0.045f, Snd.Splat or Snd.CaseTinkle => 0.05f, Snd.HitFlesh or Snd.HitHeavy or Snd.Tear or Snd.BodyFall => 0.03f,
        Snd.WalkerGroan or Snd.WalkerPain or Snd.RunnerGroan => 0.25f, Snd.WalkerDeath => 0.12f, _ => 0.012f
    };

    AudioStream Pick(Snd s) { var a = SoundBank.Get(s); return a.Length == 0 ? null : a[_r.Next(a.Length)]; }

    public static void At(Snd s, Vector3 at, float db = 0, float pitch = 1)
    {
        if (I == null || !Ready_ || Muted || I._t - I._last[(int)s] < MinGap(s)) return;
        I._last[(int)s] = I._t;
        AudioStreamPlayer3D v = null;
        for (int k = 0; k < I._p3.Count; k++) { var c = I._p3[(I._n3 + k) % I._p3.Count]; if (!c.Playing) { v = c; I._n3 = (I._n3 + k + 1) % I._p3.Count; break; } }
        if (v == null) { if (db < -6) return; v = I._p3[I._n3]; I._n3 = (I._n3 + 1) % I._p3.Count; }
        v.Stream = I.Pick(s); v.VolumeDb = SoundBank.BaseGainDb(s) + db; v.PitchScale = Math.Clamp(pitch, 0.4f, 2.5f); v.Position = at; v.Play();
    }

    /// <summary>Non-positional sound belonging to the player (own weapon, breath, steps).</summary>
    public static void Play(Snd s, float db = 0, float pitch = 1)
    {
        if (I == null || !Ready_ || Muted) return;
        AudioStreamPlayer v = null;
        for (int k = 0; k < I._p2.Count; k++) { var c = I._p2[(I._n2 + k) % I._p2.Count]; if (!c.Playing) { v = c; I._n2 = (I._n2 + k + 1) % I._p2.Count; break; } }
        if (v == null) { v = I._p2[I._n2]; I._n2 = (I._n2 + 1) % I._p2.Count; }
        v.Stream = I.Pick(s); v.VolumeDb = SoundBank.BaseGainDb(s) + db; v.PitchScale = Math.Clamp(pitch, 0.4f, 2.5f); v.Play();
    }

    public static void Ui(Snd s, float db = 0)
    {
        if (I == null || !Ready_ || Muted) return;
        var v = I._ui[I._nu]; I._nu = (I._nu + 1) % I._ui.Count; v.Stream = I.Pick(s); v.VolumeDb = SoundBank.BaseGainDb(s) + db; v.PitchScale = 1; v.Play();
    }

    public static void Loop(Snd s) { if (I != null) { if (I._loopId == s) { I._loopTarget = 0; return; } I._loopId = s; I._loopTarget = 0; I._loopDb = -40; if (Ready_ && !Muted) I.StartLoop(); } }
    public static void LoopDuck(bool duck) { if (I != null) I._loopTarget = duck ? -9 : 0; }

    void StartLoop() { if (_loopId == Snd.Count) return; _loop.Stream = Pick(_loopId); _loop.VolumeDb = -60; _loop.Play(); }

    public override void _Process(double delta)
    {
        _t += delta;
        if (!Ready_ || Muted || _loopId == Snd.Count) return;
        if (!_loop.Playing) StartLoop();
        _loopDb = Mathf.MoveToward(_loopDb, _loopTarget, (float)delta * 30); _loop.VolumeDb = SoundBank.BaseGainDb(_loopId) + _loopDb;
    }
}
