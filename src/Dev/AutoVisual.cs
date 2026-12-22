using System;
using System.Threading.Tasks;
using Godot;
namespace Nightglass;
/// <summary>Developer-only visual captures of hands, walkers and attacks.</summary>
public partial class AutoTest
{
    async Task Hands()
    {
        await Tap(Key.Key2); await Wait(0.8);
        var c = new Camera3D { Fov = 40, Near = 0.02f }; Game.AddChild(c);
        for (int i = 1; i <= 7; i++)
        {
            await Tap(Key.Key0 + i); await Wait(0.9); var rig = P.RigOf(Game.Loadout.Held).GlobalTransform; Vector3 o = rig.Origin; Basis b = rig.Basis;
            c.Current = true; c.LookAtFromPosition(o + b * new Vector3(-0.42f, 0.10f, -0.22f), o + b * new Vector3(0, 0.0f, -0.05f)); await Frames(3); await Shot($"h_{i}_a", 960, 540);
            c.LookAtFromPosition(o + b * new Vector3(0.40f, 0.10f, -0.25f), o + b * new Vector3(0, 0.0f, -0.05f)); await Frames(3); await Shot($"h_{i}_b", 960, 540); P.Cam.Current = true;
        }
        c.QueueFree();
    }
    async Task Horde()
    {
        await Tap(Key.Key1); await Wait(0.4); Game.Hud.Group = GroupKind.Mixed; Game.Hud.GroupCount = 12; Game.SpawnGroup(); P.Pos = new Vector3(0, 0, 2); int n = 0;
        for (int i = 0; i < 44; i++) { P.Condition = 100; P.Loss = 0; P.Pos = new Vector3(0, 0, 2); await Wait(0.1); }
        await Shot($"z_{n++:00}"); foreach (var id in new[] { WeaponId.Magnum500, WeaponId.Ak50, WeaponId.Magnum5000, WeaponId.M249, WeaponId.Ak47, WeaponId.Pistol9 })
        {
            P.Select(id); Game.Loadout[id].Ammo = id is WeaponId.M249 or WeaponId.Magnum5000 ? AmmoType.Explosive : id is WeaponId.Ak47 ? AmmoType.Piercing : AmmoType.Normal; await Wait(0.75);
            for (int s = 0; s < 3; s++)
            {
                P.Condition = 100; P.Loss = 0; Walker best = null; float bd = 99; foreach (var w in M.Walkers) { float d = (w.Pos - P.Pos).Length(); if (!w.Dead && !w.Incapacitated && d < bd) { bd = d; best = w; } }
                if (best == null) break; LookAt(s % 2 == 0 ? best.HeadPos : best.ChestPos); await Frames(1); Mouse(MouseButton.Left, true); await Wait(0.07); if (s < 2) await Shot($"z_{n++:00}"); await Wait(0.25); Mouse(MouseButton.Left, false); await Wait(0.3);
            }
            await Shot($"z_{n++:00}");
        }
        P.Pitch = -0.5f; await Wait(0.5); await Shot($"z_{n++:00}"); LookAt(new Vector3(5.6f, 1.6f, 5)); P.Select(WeaponId.Ak47); Game.Loadout[WeaponId.Ak47].Ammo = AmmoType.Normal; await Wait(0.8); Mouse(MouseButton.Left, true); await Wait(0.8); Mouse(MouseButton.Left, false); await Wait(0.2); await Shot($"z_{n++:00}");
    }
    async Task Marks()
    {
        await Tap(Key.Key1); await Wait(0.4); M.Clear(); int n = 0;
        foreach (var (pos, look) in new[] { (new Vector3(5.6f, 0, 7.4f), new Vector3(5.6f, 1.6f, 5)), (new Vector3(8.2f, 0, 3.5f), new Vector3(10f, 1.7f, 3.5f)), (new Vector3(0, 0, 8), new Vector3(0, 0, 6.2f)), (new Vector3(4.0f, 0, 4.4f), new Vector3(4.0f, 0.7f, 2.1f)) })
        {
            P.Pos = pos; await Frames(3); foreach (var (id, am, off) in new[] { (WeaponId.Pistol9, AmmoType.Normal, -0.25f), (WeaponId.Magnum500, AmmoType.Normal, 0f), (WeaponId.Ak47, AmmoType.Normal, 0.2f) }) { var g = Game.Loadout[id]; g.Ammo = am; Vector3 r = (look - P.EyePos).Cross(Vector3.Up).Normalized(); M.Shoot(P.EyePos, look + r * off - P.EyePos, g); }
            LookAt(look); await Wait(1.4); await Shot($"m_{n++}"); GD.Print("marks at ", look);
        }
        var x = Game.Loadout[WeaponId.Ak50]; x.Ammo = AmmoType.Explosive; P.Pos = new Vector3(8.2f, 0, -3); await Frames(3); LookAt(new Vector3(10, 1.4f, -3)); await Frames(2); M.Shoot(P.EyePos, new Vector3(10, 1.4f, -3) - P.EyePos, x); await Wait(2.2); await Shot($"m_{n++}");
        P.Pos = new Vector3(0, 0, 0); await Frames(3); LookAt(new Vector3(0, 0, -2)); await Frames(2); M.Shoot(P.EyePos, new Vector3(0, 0, -2) - P.EyePos, x); await Wait(2.2); await Shot($"m_{n++}");
    }
    async Task Hitch()
    {
        async Task<float> Worst(double s) { float m = 0; ulong t0 = Time.GetTicksUsec(), a = t0; while (Time.GetTicksUsec() - t0 < s * 1e6) { await Frames(1); ulong b = Time.GetTicksUsec(); m = MathF.Max(m, (b - a) / 1000f); a = b; } return m; }
        GD.Print("menu worst ms ", await Worst(1.0)); ulong q = Time.GetTicksUsec(); await Tap(Key.Key1); GD.Print("enter ms ", (Time.GetTicksUsec() - q) / 1000f); GD.Print("entry worst ", await Worst(1.0)); GD.Print("idle worst ", await Worst(1.0));
        foreach (var (id, am) in new[] { (WeaponId.Pistol9, AmmoType.Normal), (WeaponId.Magnum500, AmmoType.Normal), (WeaponId.Ak47, AmmoType.Piercing), (WeaponId.Ak50, AmmoType.Explosive), (WeaponId.M249, AmmoType.Normal), (WeaponId.Magnum5000, AmmoType.Explosive) })
        {
            P.Condition = 100; P.Select(id); Game.Loadout[id].Ammo = am; float s = await Worst(0.9); Walker b = null; foreach (var w in M.Walkers) if (!w.Dead) b = w; if (b == null) break; LookAt(b.ChestPos); Mouse(MouseButton.Left, true); float f1 = await Worst(0.35); Mouse(MouseButton.Left, false); float f2 = await Worst(0.4); GD.Print($"{id} {am}: switch {s:0.0} fire {f1:0.0} after {f2:0.0} ms");
        }
        await Tap(Key.E); GD.Print("shop worst ", await Worst(0.6)); await Tap(Key.Escape); Game.Hud.GroupCount = 40; await Tap(Key.Z); GD.Print("spawn 40 worst ", await Worst(0.5));
        await Tap(Key.F1); await Wait(0.5); await Shot("x_instr40", 1920, 1080); await Tap(Key.F1);
        Game.FocusPause = true; await Tap(Key.F11); await Wait(0.8); GD.Print("state after F11 ", Game.State, " fullscreen ", Game.Fullscreen, " fps ", Game.Hud.Fps); await Tap(Key.F11); await Wait(0.8); GD.Print("state after F11 back ", Game.State); Game.FocusPause = false;
    }
    /// <summary>Repeatable set of showcase frames for judging the look of the game.</summary>
    async Task Beauty()
    {
        const int W = 1600, H = 900; await Enter(AreaId.Approach); Game.Hud.RoomIntro = 99; await Wait(1.2); await Shot("v_0_start", W, H);
        M.Clear(); P.Pos = new Vector3(0, 0, 4); var z = new[] { M.Add(WalkerType.Standard, new Vector3(-0.9f, 0, 1.0f), MathF.PI), M.Add(WalkerType.Runner, new Vector3(1.0f, 0, 0.2f), MathF.PI), M.Add(WalkerType.Armored, new Vector3(-2.3f, 0, -0.8f), MathF.PI), M.Add(WalkerType.Giant, new Vector3(1.9f, 0, -3.2f), MathF.PI) };
        foreach (var w in z) w.Passive = true; P.Yaw = 0; P.Pitch = 0.02f; await Wait(0.6); await Shot("v_1_group", W, H);
        await Tap(Key.Key5); await Settle(); Mouse(MouseButton.Left, true); await Wait(0.13); await Shot("v_2_fire", W, H); Mouse(MouseButton.Left, false); await Wait(0.4);
        var g = Game.Loadout[WeaponId.Magnum500]; g.Ammo = AmmoType.Explosive; M.Shoot(P.EyePos, z[0].ChestPos - P.EyePos, g); await Frames(4); await Shot("v_3_boom", W, H); await Wait(2.4); g.Ammo = AmmoType.Piercing; M.Shoot(P.EyePos, z[2].ChestPos + new Vector3(0, -0.5f, 0) - P.EyePos, g); await Wait(1.2); P.Pitch = -0.35f; await Wait(0.3); await Shot("v_4_after", W, H); await Wait(3.5); P.Pos = z[0].ChestPos.Flat() + new Vector3(0.5f, 0, 1.7f); await Frames(3); LookAt(z[0].ChestPos.Flat()); await Wait(0.2); await Shot("v_7_pool", W, H);
        await Enter(AreaId.Condition); Game.Hud.RoomIntro = 99; await Tap(Key.Key2); await Settle(); await Shot("v_5_lab", W, H); P.Pos = new Vector3(0, 0, -1.9f); await Tap(Key.Key7); await Settle(); await Shot("v_6_close", W, H); Defaults();
    }
    async Task Attack()
    {
        await Tap(Key.Key1); await Wait(0.4);
        foreach (WalkerType t in Enum.GetValues(typeof(WalkerType)))
        {
            M.Clear(); P.Pos = new Vector3(0, 0, 4); P.Condition = 100; P.Loss = 0; P.Yaw = 0; P.Pitch = t == WalkerType.Giant ? 0.25f : -0.05f; var w = M.Add(t, new Vector3(0, 0, t == WalkerType.Giant ? 1.2f : 2.0f), MathF.PI); double e = P.Clock + 5; int n = 0;
            while (w.Status != WalkerStatus.Attacking && P.Clock < e) { P.Pos = new Vector3(0, 0, 4); await Frames(1); }
            for (; n < 4; n++) { await Shot($"a_{(int)t}_{n}", 960, 540); await Wait(w.Spec.HitTime * 0.30); }
        }
    }
    async Task Walk()
    {
        await Tap(Key.Key1); await Wait(0.4); Game.Ui.Visible = false; P.SetBodyVisible(false); var c = new Camera3D { Fov = 40 }; Game.AddChild(c); int k = 0;
        foreach (WalkerType t in Enum.GetValues(typeof(WalkerType)))
        {
            M.Clear(); P.Pos = new Vector3(0, 0, 12); var w = M.Add(t, new Vector3(0, 0, -6), MathF.PI); c.Current = true; await Wait(1.6);
            for (int i = 0; i < 4; i++) { float s = w.Scale; c.LookAtFromPosition(w.Pos + new Vector3(2.1f * s, 1.25f * s, 1.7f * s), w.Pos + new Vector3(0, 0.92f * s, 0)); await Frames(1); await Shot($"k_{k}_{i}", 960, 540); await Wait(0.22); }
            k++;
        }
        c.QueueFree(); Game.Ui.Visible = true;
    }
}




