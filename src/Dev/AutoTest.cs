using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Nightglass;

/// <summary>Developer-only end-to-end checks. Drives the real game through simulated key and mouse events: -- --auto=NAME --no-focus-pause</summary>
public partial class AutoTest : Node
{
    public Main Game; int _pass, _fail; string _name;
    Player P => Game.Player; WalkerManager M => Game.Mgr;

    public override void _Ready() { ProcessMode = ProcessModeEnum.Always; _name = Dev.Value("--auto"); Run(); }

    async void Run()
    {
        try
        {
            await Frames(20);
            foreach (var n in _name.Split(',')) { GD.Print($"== {n}"); switch (n) { case "tour": await Tour(); break; case "weapons": await WeaponsView(); break; case "cards": await Cards(); break; case "spec": await Spec(); break; case "perf": await Perf(); break; case "play": await Play(); break; case "body": await BodyView(); break; case "soak": await Soak(); break; case "hands": await Hands(); break; case "beauty": await Beauty(); break; case "extra": await SpecExtra(); break; case "lowfps": await SpecLowFps(); break; case "hitch": await Hitch(); break; case "marks": await Marks(); break; case "horde": await Horde(); break; case "attack": await Attack(); break; case "walk": await Walk(); break; } }
        }
        catch (Exception e) { GD.PrintErr("AUTOTEST EXCEPTION ", e); _fail++; }
        GD.Print($"AUTOTEST pass {_pass} fail {_fail}"); GetTree().Quit();
    }

    // ---- helpers -----------------------------------------------------------------------------

    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s, true, false, true), SceneTreeTimer.SignalName.Timeout);
    void Check(string what, bool ok, string info = "") { if (ok) _pass++; else _fail++; GD.Print(ok ? "  ok   " : "  FAIL ", what, info.Length > 0 ? "  [" + info + "]" : ""); }
    static bool Near(float a, float b, float e) => MathF.Abs(a - b) <= e;
    static void KeyEv(Key k, bool down) => Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = down });
    async Task Tap(Key k) { KeyEv(k, true); await Frames(2); KeyEv(k, false); await Frames(2); }
    static void Mouse(MouseButton b, bool down) => Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = b, Pressed = down, Position = new Vector2(1280, 720), GlobalPosition = new Vector2(1280, 720), ButtonMask = down ? (b == MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right) : 0 });
    async Task Click(MouseButton b = MouseButton.Left) { Mouse(b, true); await Frames(2); Mouse(b, false); await Frames(1); }
    async Task Shot(string n, int w = 1280, int h = 720) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); var im = GetViewport().GetTexture().GetImage(); if (w > 0) im.Resize(w, h, Image.Interpolation.Lanczos); im.SavePng(Dev.Dir + n + ".png"); }
    void LookAt(Vector3 t) { Vector3 d = t - P.EyePos; P.Yaw = MathF.Atan2(-d.X, -d.Z); P.Pitch = MathF.Atan2(d.Y, d.Flat().Length()); }

    // ---- scenarios ---------------------------------------------------------------------------

    async Task Cards()
    {
        foreach (AreaId a in new[] { AreaId.Approach, AreaId.Condition })
        {
            Game.EnterArea(a); await Wait(0.6); P.SetBodyVisible(false); P.Visible = false; Game.Ui.Visible = false; var c = new Camera3D { Fov = 58 }; Game.AddChild(c); c.GlobalTransform = RoomFactory.CardCamera(a); c.Current = true;
            await Wait(a == AreaId.Approach ? 5.2 : 0.8); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); var im = GetViewport().GetTexture().GetImage();
            int w = im.GetWidth(), h = im.GetHeight(), cw = Math.Min(w, h * 16 / 10); im = im.GetRegion(new Rect2I((w - cw) / 2, 0, cw, h)); im.Resize(1440, 900, Image.Interpolation.Lanczos); im.SavePng(ProjectSettings.GlobalizePath($"res://art/card_{a.ToString().ToLower()}.png")); c.QueueFree(); Game.Ui.Visible = true;
        }
    }

    async Task Tour()
    {
        await Shot("t_00_menu"); await Tap(Key.C); await Wait(0.4); await Shot("t_01_controls"); await Tap(Key.Escape); await Wait(0.3);
        await Tap(Key.Key1); await Wait(1.2); await Shot("t_02_approach"); await Tap(Key.F1); await Wait(3.0); await Shot("t_03_instruments"); await Tap(Key.F1);
        await Tap(Key.E); await Wait(0.6); await Shot("t_04_shop"); await Tap(Key.Escape); await Wait(0.2); await Tap(Key.Escape); await Wait(0.4); await Shot("t_05_pause"); await Tap(Key.Escape);
        P.Pitch = -1.15f; await Wait(0.3); await Shot("t_06_lookdown"); P.Pitch = 0; Game.RoomSelect(); await Wait(0.2); await Tap(Key.Key2); await Wait(1.2); await Shot("t_07_condition");
    }

    async Task WeaponsView()
    {
        await Tap(Key.Key2); await Wait(0.8); LookAt(M.Walkers[0].ChestPos);
        for (int i = 1; i <= 7; i++)
        {
            await Tap(Key.Key0 + i); await Wait(0.75); await Shot($"g_{i}_a_hip");
            if (i != 4) { Mouse(MouseButton.Right, true); await Wait(0.7); await Shot($"g_{i}_b_ads"); Mouse(MouseButton.Right, false); await Wait(0.3); Mouse(MouseButton.Left, true); await Frames(2); await Shot($"g_{i}_c_fire"); await Wait(0.15); Mouse(MouseButton.Left, false); await Wait(0.3); await Tap(Key.R); await Wait(P.Gun.Def.ReloadTime * 0.42); await Shot($"g_{i}_d_reload"); await Wait(P.Gun.Def.ReloadTime * 0.75); }
            else { await Click(); await Wait(0.14); await Shot("g_4_b_slash"); await Wait(0.5); await Click(MouseButton.Right); await Wait(0.16); await Shot("g_4_c_stab"); await Wait(0.5); }
        }
    }

    async Task BodyView()
    {
        await Tap(Key.Key2); await Wait(0.8); P.Pitch = -1.25f; await Wait(0.3); await Shot("b_0_down_stand"); KeyEv(Key.W, true); await Wait(0.45); await Shot("b_1_down_walk"); KeyEv(Key.Shift, true); P.Pos = new Vector3(0, 0, 6); await Wait(0.35); await Shot("b_2_down_sprint"); KeyEv(Key.Shift, false); KeyEv(Key.W, false); P.Pos = new Vector3(0, 0, 5.8f);
        KeyEv(Key.Ctrl, true); await Wait(0.6); await Shot("b_3_down_crouch"); P.Pitch = -0.1f; await Wait(0.2); await Shot("b_4_crouch"); KeyEv(Key.Ctrl, false); await Wait(0.4);
        P.ArmR = true; await Wait(0.8); await Shot("b_5_lefthand"); P.ArmR = false; P.ArmL = true; await Wait(0.8); await Shot("b_6_onehand"); P.ArmR = true; await Wait(0.8); await Shot("b_7_noarms"); P.ArmL = P.ArmR = false; P.LegL = P.LegR = true; await Wait(0.9); await Shot("b_8_crawl"); P.Pitch = -0.7f; await Wait(0.3); await Shot("b_9_crawl_down");
    }

    async Task Perf()
    {
        await Enter(AreaId.Approach); await Wait(1.5); GD.Print("fps opening ", Game.Hud.Fps, " in ", Game.LastArea);
        Game.Hud.GroupCount = 40; Game.Hud.Group = GroupKind.Mixed; var sw = System.Diagnostics.Stopwatch.StartNew(); Game.SpawnGroup(); GD.Print("spawn 40: ", sw.ElapsedMilliseconds, " ms"); await Wait(0.5);
        for (int i = 0; i < 3; i++) { P.Condition = 100; await Wait(1.0); GD.Print($"fps {M.Walkers.Count} walkers ", Game.Hud.Fps); }
        await Shot("p_crowd"); P.Select(WeaponId.M249); Game.Loadout[WeaponId.M249].Ammo = AmmoType.Piercing; Game.Loadout[WeaponId.M249].Levels[0] = 5; await Wait(0.8); Mouse(MouseButton.Left, true);
        for (int i = 0; i < 5; i++) { P.Condition = 100; LookAt(M.Walkers.Where(w => !w.Dead).OrderBy(w => (w.Pos - P.Pos).Length()).FirstOrDefault()?.ChestPos ?? Vector3.Zero); await Wait(0.8); GD.Print("fps firing ", Game.Hud.Fps, " blood ", Fx.Moving, "/", Fx.Settled); }
        await Shot("p_firing"); Mouse(MouseButton.Left, false); P.Select(WeaponId.Magnum5000); Game.Loadout[WeaponId.Magnum5000].Ammo = AmmoType.Explosive; await Wait(0.6);
        for (int i = 0; i < 5; i++) { P.Condition = 100; LookAt(M.Walkers.Where(w => !w.Dead).OrderBy(w => (w.Pos - P.Pos).Length()).FirstOrDefault()?.ChestPos ?? Vector3.Zero); await Click(); await Wait(0.5); GD.Print("fps booms ", Game.Hud.Fps); }
        await Shot("p_booms");
    }

    async Task Play()
    {
        await Tap(Key.Key1); await Wait(0.8); int s = 0; WeaponId[] order = { WeaponId.Pistol9, WeaponId.Magnum500, WeaponId.Ak47, WeaponId.Ak50, WeaponId.M249, WeaponId.Magnum5000 };
        for (int k = 0; k < 40; k++)
        {
            P.Condition = 100; var w = M.Walkers.Where(x => !x.Dead && !x.Incapacitated).OrderBy(x => (x.Pos - P.Pos).Length()).FirstOrDefault();
            if (w == null) { await Shot($"play_{s++:00}"); Game.Hud.Group = GroupKind.Mixed; Game.Hud.GroupCount = 6; Game.SpawnGroup(); await Wait(1); continue; }
            if (k % 7 == 6) { P.Select(order[(k / 7) % order.Length]); await Wait(0.7); }
            if (P.Gun.Rounds == 0) { await Tap(Key.R); await Wait(P.Gun.Def.ReloadTime + 0.2); }
            LookAt(k % 3 == 0 ? w.HeadPos : w.ChestPos); await Frames(1); Mouse(MouseButton.Left, true); await Wait(0.12); if (k % 4 == 0) await Shot($"play_{s++:00}"); await Wait(0.2); Mouse(MouseButton.Left, false); await Wait(0.25);
        }
    }

    async Task Soak()
    {
        var r = new Random(4); await Enter(AreaId.Approach); await Wait(0.3);
        for (int k = 0; k < 90; k++)
        {
            P.Condition = 100; if (k % 18 == 17) { Game.Hud.Group = (GroupKind)r.Next(5); Game.Hud.GroupCount = r.Next(4, 26); Game.SpawnGroup(); }
            var g = (WeaponId)r.Next(7); if (g != Game.Loadout.Held) P.Select(g); var st = Game.Loadout[g]; st.Ammo = (AmmoType)r.Next(3); for (int i = 0; i < 3; i++) st.Levels[i] = r.Next(6); st.Rounds = Math.Max(st.Rounds, st.Def.Capacity / 2); await Wait(0.45);
            var w = M.Walkers.OrderBy(x => (x.ChestPos - P.Pos).Length() + r.Next(6)).First(); var t = w.Parts.Where(p => !p.Gone).OrderBy(_ => r.Next()).First(); LookAt(t.P); await Frames(1); Mouse(MouseButton.Left, true); await Wait(0.25); Mouse(MouseButton.Left, false);
            if (k % 30 == 29) { Game.RestartRoom(); await Wait(0.3); }
        }
        Check("soak finished", true, $"parts {M.BodiesTotal}");
    }


}






