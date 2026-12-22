using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Nightglass;

/// <summary>Second pass over gameplay-spec.md: behaviour the first suite did not pin down.</summary>
public partial class AutoTest
{
    async Task SpecExtra()
    {
        GD.Print("-- extra"); await Enter(AreaId.Approach); Defaults(); P.Pos = new Vector3(8, 0, 12); Vector3 fw = Vector3.Forward;

        // an opening lets a later round reach what stands behind it
        M.Clear(); var f = Spawn(WalkerType.Giant, new Vector3(0, 0, 2)); await Wait(0.1); M.Render(1); Vector3 o = f.ChestPos + new Vector3(0.22f, -0.02f, 5);
        var solid = new System.Collections.Generic.List<PartHit>(); f.Ray(o, fw, 9, solid); Fire(WeaponId.Magnum5000, AmmoType.Piercing, o, o + fw); var open = new System.Collections.Generic.List<PartHit>(); f.Ray(o, fw, 9, open);
        Check("line of sight through the exit", solid.Count > 0 && open.Count == 0, $"{solid.Count} -> {open.Count}");
        var back = Spawn(WalkerType.Giant, new Vector3(0, 0, -2)); int fh = f.Hits; Fire(WeaponId.Pistol9, AmmoType.Normal, o, o + fw); Check("round crosses the opening and hits the walker behind", f.Hits == fh && back.Hits == 1, $"front +{f.Hits - fh} back {back.Hits}");
        Fire(WeaponId.Pistol9, AmmoType.Normal, o + new Vector3(-0.35f, 0.1f, 0), o + new Vector3(-0.35f, 0.1f, 0) + fw); Check("beside the opening the front walker is still solid", f.Hits == fh + 1 && back.Hits == 1);

        // cavities
        async Task<Walker> One(WalkerType t = WalkerType.Standard) { M.Clear(); var x = Spawn(t, new Vector3(0, 0, 0)); await Wait(0.12); M.Render(1); return x; }
        var w = await One(); Vector3 th = w.Main[13].P1; Fire(WeaponId.Pistol9, AmmoType.Explosive, th + new Vector3(0, 0, 3), th); Check("shallow cavity leaves the leg attached", w.LegAttached(1) && w.BodiesLeft == 16 && w.Main[13].VolumeLeft < 0.97f, $"left {N(w.Main[13].VolumeLeft)}");
        w = await One(); Vector3 c = w.ChestPos + new Vector3(0.075f, 0, 0), c2 = w.ChestPos + new Vector3(0.015f, 0, 0); var chest = w.Main[2]; Fire(WeaponId.Pistol9, AmmoType.Piercing, c + new Vector3(0, 0, 3), c); float v1 = chest.VolumeLeft; M.Render(1);
        int Walls() { var iv = new System.Collections.Generic.List<PartHit>(); w.Ray(c + new Vector3(-0.03f, 0, 0.045f), Vector3.Right, 0.03f, iv); return iv.Count; }
        int wallBefore = Walls(); Fire(WeaponId.Magnum500, AmmoType.Explosive, c2 + new Vector3(0, 0, 3), c2); M.Render(1); int wallAfter = Walls(); Check("channel and cavity merge without a divider", wallBefore == 1 && wallAfter == 0 && chest.VolumeLeft < v1 - 0.02f, $"walls {wallBefore} -> {wallAfter}, volume {N(v1)} -> {N(chest.VolumeLeft)}");

        // recovery can be interrupted
        w = await One(); Vector3 u = w.ChestPos + new Vector3(0.09f, 0.08f, 0); Fire(WeaponId.Ak50, AmmoType.Normal, u + new Vector3(0, 0, 3), u, 5); double e = P.Clock + 6; while (w.Status != WalkerStatus.GettingUp && P.Clock < e) await Frames(1); bool rising = w.Status == WalkerStatus.GettingUp; await Wait(0.5); M.Render(1); Vector3 bp = w.Main[1].P1; Fire(WeaponId.Magnum500, AmmoType.Normal, bp + new Vector3(0, 0.6f, 2), bp); await Frames(3); Check("another impact interrupts getting up", rising && w.Status is WalkerStatus.Down or WalkerStatus.Dead && !w.Dead, w.Status.ToString());

        // attacks: losing the arm interrupts the swing, the other arm takes over
        M.Clear(); P.Pos = new Vector3(0, 0, 4); P.Condition = 100; P.Loss = 0; w = M.Add(WalkerType.Standard, new Vector3(0, 0, 2.4f), MathF.PI); e = P.Clock + 6; while (w.Status != WalkerStatus.Attacking && P.Clock < e) { P.Pos = new Vector3(0, 0, 4); await Frames(1); } await Wait(0.35); int arm = w.AttackArm; w.SeverJoint(w.Main[arm == 0 ? 5 : 8], Vector3.Up); w.UpdateMuscles(); for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); Check("losing the attacking arm stops the swing", w.Status != WalkerStatus.Attacking && P.Condition > 99.5f, $"{w.Status} {N(P.Condition)}");
        w.BleedRate = 0; e = P.Clock + 9; while (P.Condition > 99 && P.Clock < e) { P.Pos = new Vector3(0, 0, 4); await Frames(1); } Check("the other arm still strikes", P.Condition < 95 && !w.ArmUsable(arm) && w.ArmUsable(1 - arm), N(P.Condition));

        // organs and muscles
        w = await One(); var l = await LossOver(w, false); w = await One(); var l2 = await LossOver(w, true); Check("liver damage accelerates loss", l2 > l * 1.4f, $"{N(l)} {N(l2)}");
        w = await One(); Game.Hud.Instruments = true; Vector3 fc = Rig.Center[8]; bool early = false; float pk = 0; foreach (float z in new[] { -0.022f, 0f, 0.022f }) { var dz = new Vector3(0, 0, z); w.Main[8].Damage().Trauma(fc - Rig.ArmBack * 0.05f + dz, fc - Rig.ArmBack * 0.016f + dz, 0.009f); w.UpdateMuscles(); if (z < 0) { early = w.MuscleFailed[8]; pk = w.Main[8].Dmg.MusclePeak(0, out _); } } float pk2 = w.Main[8].Dmg.MusclePeak(0, out _); Check("patches at one height add up to the 32.5% threshold", !early && pk < 0.325f && pk2 >= 0.325f && w.MuscleFailed[8], $"{N(pk)} -> {N(pk2)}"); KeyEv(Key.G, true); await Wait(0.8); Check("a failed hand does not respond to Curl", w.MuscleFailed[8] && w.CurlR < 0.25f && w.CurlL > 0.9f, $"R {N(w.CurlR)} L {N(w.CurlL)} failed {w.FailedCount}"); KeyEv(Key.G, false); Game.Hud.Instruments = false; Check("opposite action stays available", !w.MuscleFailed[9]);
        w = await One(); foreach (float sx in new[] { -0.098f, 0.085f }) w.Main[2].Damage().Trauma(new Vector3(sx, 1.25f, 0.025f), new Vector3(sx, 1.40f, 0.025f), 0.044f); float hl = w.OrganLeft(Tis.Heart); w.BleedRate = 0; float s0 = w.Stamina; await Wait(3); Check("poor breathing limits stamina", hl > 0.95f && w.Stamina < s0 - 0.15f && !w.Dead, $"{N(s0)} {N(w.Stamina)} lungs {N(w.OrganLeft(Tis.LungL))}/{N(w.OrganLeft(Tis.LungR))}");

        // the vest: only the 5000 Magnum, also with special ammunition
        w = await One(WalkerType.Armored); Vector3 a = w.ChestPos + new Vector3(0.05f, 0, 0); var rp = Fire(WeaponId.Magnum5000, AmmoType.Piercing, a + new Vector3(0, 0, 4), a); Check("5000 piercing goes through the vest", !rp.ArmorBlocked && w.Exits == 1, $"exits {w.Exits}");
        w = await One(WalkerType.Armored); a = w.ChestPos; P.Pos = new Vector3(0, 0, 0.9f); L.Held = WeaponId.Pistol9; await Tap(Key.Key4); await Settle(); LookAt(w.ChestPos); await Frames(2); await Click(MouseButton.Right); await Wait(0.5); Check("vest stops the knife, with a warning", w.Condition > 99.9f && w.LastImpulse > 0 && P.ArmorWarn > 0, $"{N(w.Condition)}");

        // care: lowers the weapon, blocks attacks, interrupts a reload
        M.Clear(); P.Pos = new Vector3(0, 0, 8); await Tap(Key.Key1); await Settle(); L[WeaponId.Pistol9].Rounds = 5; P.CareUsed = false; P.Loss = 1; await Tap(Key.R); await Wait(0.2); bool rel = P.Reloading; await Tap(Key.F); int sh = P.ShotsFired; await Click(); Check("care interrupts reload and blocks firing", rel && !P.Reloading && P.Caring && P.ShotsFired == sh && L[WeaponId.Pistol9].Rounds == 5); await Wait(1.3); await Click(); Check("... then the weapon works again", P.ShotsFired == sh + 1); P.Loss = 0;

        // pausing keeps everything; group controls work from the pause menu
        L[WeaponId.Pistol9].Rounds = 7; P.Condition = 64; var pp = P.Pos; await Tap(Key.Escape); await Wait(0.2); Game.Hud.Group = GroupKind.Mixed; Game.Hud.GroupCount = 3; await Tap(Key.V); await Tap(Key.Equal); await Tap(Key.Equal); Check("pause menu: type and size", Game.State == Main.Mode.Paused && Game.Hud.Group == GroupKind.Standard && Game.Hud.GroupCount == 5 && M.Walkers.Count == 0); await Tap(Key.Z); await Wait(0.15); Check("pause menu: spawning resumes play", Game.State == Main.Mode.Play && M.Walkers.Count == 5 && M.Walkers.All(x => x.Spec.Type == WalkerType.Standard)); Check("pause keeps player state", L[WeaponId.Pistol9].Rounds == 7 && Near(P.Condition, 64, 0.5f) && (P.Pos - pp).Length() < 0.1f);

        // each gun keeps its own rounds and its own cadence
        M.Clear(); await Tap(Key.Key2); await Settle(); L[WeaponId.Magnum500].Rounds = 5; await Click(); double nf = L[WeaponId.Magnum500].NextFire; Check("cadence belongs to the gun", nf > P.Clock && L[WeaponId.Pistol9].NextFire < P.Clock && L[WeaponId.Magnum500].Rounds == 4 && L[WeaponId.Pistol9].Rounds == 7);
        Defaults();
    }

    /// <summary>Documented fire rates must not depend on how fast the PC renders.</summary>
    async Task SpecLowFps()
    {
        GD.Print("-- fire rates at low frame rates"); await Enter(AreaId.Approach); M.Clear(); Defaults(); P.Pitch = 0.3f;
        foreach (int fps in new[] { 68, 45 })
        {
            Engine.MaxFps = fps; await Wait(0.3);
            foreach (var id in new[] { WeaponId.Pistol9, WeaponId.Magnum500, WeaponId.Ak47, WeaponId.M249 })
            {
                P.Select(id); await Settle(); var g = L[id]; bool auto = g.Def.Automatic, down = false; g.Levels[0] = 5; g.Rounds = g.Def.Capacity; await Wait(0.5);
                int n = Math.Min(g.Def.Capacity, auto ? 28 : 14), s0 = P.ShotsFired, seen = s0; double first = -1, last = -1, limit = P.Clock + 5; if (auto) Mouse(MouseButton.Left, true);
                while (P.ShotsFired - s0 < n && P.Clock < limit) { if (!auto) { down = !down; Mouse(MouseButton.Left, down); } await Frames(1); if (P.ShotsFired != seen) { if (first < 0) first = P.Clock; last = P.Clock; seen = P.ShotsFired; } }
                Mouse(MouseButton.Left, false); await Frames(2); float want = g.Def.BaseRate * 2, rate = (seen - s0 - 1) / (float)Math.Max(1e-3, last - first);
                Check($"{g.Def.ShortName} keeps {N(want)} shots/s at {fps} FPS", MathF.Abs(rate / want - 1) < 0.05f, N(rate)); g.Levels[0] = 0;
            }
        }
        Engine.MaxFps = 0; Defaults(); P.Pitch = 0;
    }

    async Task<float> LossOver(Walker w, bool liver)
    {
        if (liver) for (int s = 1; s <= 2; s++) w.Main[s].Damage().Trauma(new Vector3(0.0f, 1.155f, -0.018f), new Vector3(0.09f, 1.155f, -0.018f), 0.055f);
        w.BleedRate = 3; float c = w.Condition; await Wait(1.5); return c - w.Condition;
    }
}
