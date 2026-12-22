using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Nightglass;

/// <summary>Checks taken line by line from gameplay-spec.md.</summary>
public partial class AutoTest
{
    static string N(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    Loadout L => Game.Loadout;
    async Task Enter(AreaId a) { if (Game.State != Main.Mode.Menu) Game.RoomSelect(); await Frames(3); await Tap(a == AreaId.Approach ? Key.Key1 : Key.Key2); await Wait(0.35); }
    async Task Settle() { while (P.Busy) await Frames(1); await Wait(0.05); }
    void Defaults() { foreach (var g in L.Guns) { g.ResetSettings(); g.Rounds = g.Def.Capacity; } }
    Walker Spawn(WalkerType t, Vector3 at, bool passive = true) => M.Add(t, at, MathF.PI, passive);
    ShotReport Fire(WeaponId id, AmmoType a, Vector3 from, Vector3 to, int lvl = 0) { var g = L[id]; g.Ammo = a; g.Levels[2] = lvl; var r = M.Shoot(from, to - from, g); g.ResetSettings(); return r; }

    async Task Spec()
    {
        await SpecFlow(); await SpecMovement(); await SpecWeapons(); await SpecRounds(); await SpecAttacks(); await SpecCondition(); await SpecInjury(); await SpecReset(); await SpecExtra(); await SpecLowFps();
    }

    async Task SpecFlow()
    {
        GD.Print("-- flow, shop, groups");
        Check("starts on area selector", Game.State == Main.Mode.Menu && Game.Ui.Active == GameUi.Screen.AreaSelect);
        Check("Condition highlighted first", Game.LastArea == AreaId.Condition);
        Check("window 2560x1440", DisplayServer.WindowGetSize() == new Vector2I(2560, 1440), DisplayServer.WindowGetSize().ToString());
        Check("VSync off, uncapped", DisplayServer.WindowGetVsyncMode() == DisplayServer.VSyncMode.Disabled && Engine.MaxFps == 0);
        await Tap(Key.Escape); await Wait(0.2); Check("Esc on selector does not quit", Game.State == Main.Mode.Menu);
        await Tap(Key.C); await Wait(0.2); Check("C opens controls", Game.Ui.Active == GameUi.Screen.Controls); await Tap(Key.Escape); await Wait(0.2); Check("Esc returns", Game.Ui.Active == GameUi.Screen.AreaSelect);
        await Enter(AreaId.Approach);
        Check("1 enters The Approach", Game.State == Main.Mode.Play && Game.LastArea == AreaId.Approach);
        var w = M.Walkers; Check("armored left, giant centre, runner right", w.Count == 3 && w[0].Spec.Type == WalkerType.Armored && w[1].Spec.Type == WalkerType.Giant && w[2].Spec.Type == WalkerType.Runner && w[0].Pos.X < w[1].Pos.X && w[1].Pos.X < w[2].Pos.X);
        Check("9 mm equipped, all loaded", L.Held == WeaponId.Pistol9 && L.Guns.All(g => g.Rounds == g.Def.Capacity));
        Check("next group Mixed, 3", Game.Hud.Group == GroupKind.Mixed && Game.Hud.GroupCount == 3 && Game.Hud.ShowGroup);
        Check("shop within reach of the start", Game.ShopNear);
        await Tap(Key.E); await Wait(0.2); Check("E opens shop", Game.State == Main.Mode.Shop); var before = w.Select(x => x.Main[2].P1).ToArray(); await Wait(0.6);
        Check("shop pauses encounter", w.Select((x, i) => (x.Main[2].P1 - before[i]).Length()).Max() < 0.001f);
        L[WeaponId.Pistol9].Rounds = 6; for (int i = 0; i < 7; i++) await Tap(Key.Right); Check("fire rate clamps at level 5", L[WeaponId.Pistol9].Levels[0] == 5 && Near(L[WeaponId.Pistol9].Rate, 12.5f, 0.001f));
        await Tap(Key.Down); await Tap(Key.D); await Tap(Key.Down); await Tap(Key.D); await Tap(Key.Down); await Tap(Key.Right); Check("damage, impact, ammunition rows", L[WeaponId.Pistol9].Levels[1] == 1 && L[WeaponId.Pistol9].Levels[2] == 1 && L[WeaponId.Pistol9].Ammo == AmmoType.Piercing);
        await Tap(Key.Key3); await Tap(Key.Right); await Tap(Key.Escape); await Wait(0.2); Check("Esc keeps edits and held weapon", Game.State == Main.Mode.Play && L.Held == WeaponId.Pistol9 && L[WeaponId.Pistol9].Levels[0] == 5 && L[WeaponId.Pistol9].Rounds == 6);
        await Tap(Key.E); await Wait(0.15); await Tap(Key.R); Check("Reset gun keeps rounds and other guns", L[WeaponId.Pistol9].Levels.Sum() == 0 && L[WeaponId.Pistol9].Ammo == AmmoType.Normal && L[WeaponId.Pistol9].Rounds == 6 && (L[WeaponId.Magnum5000].Levels.Sum() == 1 || L[WeaponId.Magnum5000].Ammo != AmmoType.Normal));
        await Tap(Key.Key5); await Tap(Key.E); await Wait(0.2); Check("Equip & return", Game.State == Main.Mode.Play && L.Held == WeaponId.Ak47);
        await Tap(Key.Key4); await Tap(Key.E); await Wait(0.15); Check("knife opens shop on 9 mm", Game.State == Main.Mode.Shop); await Tap(Key.Escape); await Wait(0.15); Defaults();
        // groups
        await Tap(Key.V); Check("V cycles type", Game.Hud.Group == GroupKind.Standard && M.Walkers.Count == 3 && M.Walkers[1].Spec.Type == WalkerType.Giant); for (int i = 0; i < 4; i++) await Tap(Key.V); Check("V wraps to Mixed", Game.Hud.Group == GroupKind.Mixed);
        for (int i = 0; i < 4; i++) await Tap(Key.Minus); Check("count stops at 1", Game.Hud.GroupCount == 1); await Tap(Key.Equal); await Tap(Key.KpAdd); await Tap(Key.Plus); Check("= / + / numpad +", Game.Hud.GroupCount == 4);
        P.Condition = 77; P.CareUsed = true; L[WeaponId.Pistol9].Rounds = 3; var pos = P.Pos; int stains = Fx.Settled; await Tap(Key.Z);
        Check("Z replaces, four types", M.Walkers.Count == 4 && M.Walkers.Select(x => x.Spec.Type).Distinct().Count() == 4); Check("Z keeps player state", P.Condition > 76 && P.CareUsed && L[WeaponId.Pistol9].Rounds == 3 && (P.Pos - pos).Length() < 0.05f && L.Held == WeaponId.Knife && Fx.Settled >= stains);
        Check("group arrives at the opposite end", M.Walkers.All(x => x.Pos.Z < -8), N(M.Walkers.Max(x => x.Pos.Z)));
        P.Pos = new Vector3(0, 0, -14); await Tap(Key.Z); Check("... from either end", M.Walkers.All(x => x.Pos.Z > 6), N(M.Walkers.Min(x => x.Pos.Z))); P.Pos = pos;
        Game.ChangeGroupCount(99); Check("count stops at 40", Game.Hud.GroupCount == 40); foreach (GroupKind k in Enum.GetValues(typeof(GroupKind))) { Game.Hud.Group = k; Game.SpawnGroup(); await Wait(0.12); Check($"40 {k}", M.Walkers.Count == 40 && (k == GroupKind.Mixed || M.Walkers.All(x => (int)x.Spec.Type == (int)k - 1)) && MinGap() > 0.35f, "min gap " + N(MinGap())); }
        await Tap(Key.Escape); await Wait(0.15); Check("Esc pauses", Game.State == Main.Mode.Paused); await Tap(Key.Escape); await Wait(0.1); Check("Esc resumes", Game.State == Main.Mode.Play);
        Game.FocusPause = true; Game._Notification((int)Node.NotificationApplicationFocusOut); await Frames(2); Check("focus loss pauses", Game.State == Main.Mode.Paused); Game.FocusPause = false; Game.Resume();
        await Tap(Key.F1); Check("F1 instruments", Game.Hud.Instruments); await Wait(0.1); await Tap(Key.F10); Check("F10 VSync on", DisplayServer.WindowGetVsyncMode() != DisplayServer.VSyncMode.Disabled); await Tap(Key.F10); Check("F10 VSync off", DisplayServer.WindowGetVsyncMode() == DisplayServer.VSyncMode.Disabled);
        await Tap(Key.F11); await Wait(0.8); Check("F11 fullscreen", Game.Fullscreen); await Tap(Key.F11); await Wait(0.8); Check("back to 2560x1440", DisplayServer.WindowGetSize() == new Vector2I(2560, 1440) && !Game.Fullscreen, DisplayServer.WindowGetSize().ToString());
    }

    float MinGap() { float m = 99; var w = M.Walkers; for (int i = 0; i < w.Count; i++) for (int j = i + 1; j < w.Count; j++) m = MathF.Min(m, (w[i].Pos - w[j].Pos).Length()); return m; }

    async Task<float> Speed(params Key[] keys)
    {
        M.Clear(); P.Pos = new Vector3(0, 0, 11); P.Yaw = P.Pitch = 0; foreach (var k in keys) KeyEv(k, true); await Wait(0.55); var a = P.Pos; double t = P.Clock; await Wait(0.8); float v = (P.Pos - a).Length() / (float)(P.Clock - t); foreach (var k in keys) KeyEv(k, false); await Wait(0.2); return v;
    }

    async Task SpecMovement()
    {
        GD.Print("-- movement"); await Enter(AreaId.Approach);
        float v = await Speed(Key.W); Check("walk 3.9 m/s", Near(v, 3.9f, 0.12f), N(v)); P.Pos = new Vector3(0, 0, 11); v = await Speed(Key.W, Key.D); Check("diagonal no faster", v < 4.02f, N(v));
        v = await Speed(Key.W, Key.Shift); Check("sprint 6.8 m/s", Near(v, 6.8f, 0.2f), N(v)); v = await Speed(Key.W, Key.Ctrl); Check("crouch 1.92 m/s", Near(v, 1.92f, 0.08f), N(v));
        P.LegL = true; v = await Speed(Key.W); Check("limp about half", v > 1.6f && v < 2.3f, N(v)); v = await Speed(Key.W, Key.Shift); Check("limp prevents sprint", v < 2.4f, N(v)); P.LegR = true; v = await Speed(Key.W, Key.Shift); Check("crawl 1.16 m/s", Near(v, 1.16f, 0.06f), N(v)); await Wait(0.8); Check("crawl view close to the floor", P.EyePos.Y < 0.6f, N(P.EyePos.Y)); P.LegL = P.LegR = false; await Wait(0.8);
        Check("standing eye height", P.EyePos.Y > 1.5f, N(P.EyePos.Y)); P.Select(WeaponId.Pistol9, true); await Settle(); Mouse(MouseButton.Right, true); await Wait(0.5); Check("aim narrows view 76 to 54", Near(P.Cam.Fov, 54, 0.2f), N(P.Cam.Fov)); Check("no centre dot when aiming", !Game.Hud.ShowDot);
        v = await Speed(Key.W); Check("aim slows walk 38%", Near(v, 3.9f * 0.62f, 0.12f), N(v)); v = await Speed(Key.W, Key.Shift); Check("no sprint while aiming", v < 2.7f, N(v)); Mouse(MouseButton.Right, false); await Wait(0.4); Check("hip view 76", Near(P.Cam.Fov, 76, 0.2f), N(P.Cam.Fov));
    }

    async Task SpecWeapons()
    {
        GD.Print("-- weapons"); await Enter(AreaId.Approach); M.Clear(); Defaults(); P.Pitch = 0.3f;
        for (int i = 0; i < 7; i++)
        {
            var id = (WeaponId)i; var g = L[id]; if (!g.Def.IsGun) continue; await Tap(Key.Key1 + i); await Settle(); Check($"{i + 1} selects {g.Def.ShortName}", L.Held == id);
            foreach (int lvl in new[] { 0, 5 })
            {
                g.Levels[0] = lvl; g.Rounds = g.Def.Capacity; int n = Math.Min(g.Def.Capacity, lvl == 0 ? 9 : 14), s0 = P.ShotsFired; await Wait(0.45); double first = -1, last = -1; int seen = P.ShotsFired;
                if (g.Def.Automatic) Mouse(MouseButton.Left, true); double lim = P.Clock + 4; bool d = false;
                while (P.ShotsFired - s0 < n && P.Clock < lim) { if (!g.Def.Automatic) { d = !d; Mouse(MouseButton.Left, d); } await Frames(1); if (P.ShotsFired != seen) { if (first < 0) first = P.Clock; last = P.Clock; seen = P.ShotsFired; } }
                Mouse(MouseButton.Left, false); await Frames(2); float rate = (P.ShotsFired - s0 - 1) / (float)Math.Max(1e-3, last - first), want = g.Def.BaseRate * (lvl == 0 ? 1 : 2); Check($"{g.Def.ShortName} rate level {lvl} = {N(want)}", MathF.Abs(rate / want - 1) < 0.07f, N(rate));
            }
            g.Levels[0] = 0; g.Rounds = 1; double t0 = P.Clock; await Tap(Key.R); if (g.Def.Capacity > 1) { while (P.Reloading) { if (g.Rounds != 1) break; await Frames(1); } float rt = (float)(P.Clock - t0); Check($"{g.Def.ShortName} reload {N(g.Def.ReloadTime)} s, full at the end", Near(rt, g.Def.ReloadTime, 0.06f) && g.Rounds == g.Def.Capacity, N(rt)); }
        }
        // semi-automatic stays semi-automatic
        await Tap(Key.Key1); await Settle(); int c0 = P.ShotsFired; Mouse(MouseButton.Left, true); await Wait(0.7); Mouse(MouseButton.Left, false); Check("held trigger fires a pistol once", P.ShotsFired - c0 == 1, (P.ShotsFired - c0).ToString());
        // cancel rules
        L[WeaponId.Pistol9].Rounds = 4; await Tap(Key.R); await Wait(0.3); Check("reload running, dot hidden", P.Reloading && !Game.Hud.ShowDot); c0 = P.ShotsFired; await Click(); Check("no fire during reload", P.ShotsFired == c0); await Tap(Key.Key2); Check("switch cancels reload", !P.Reloading && L[WeaponId.Pistol9].Rounds == 4);
        await Tap(Key.Key1); await Settle(); await Tap(Key.R); await Wait(0.2); KeyEv(Key.Shift, true); KeyEv(Key.W, true); await Wait(0.25); Check("sprint interrupts reload", !P.Reloading && P.Sprinting && L[WeaponId.Pistol9].Rounds == 4); c0 = P.ShotsFired; await Click(); Check("no fire while sprinting", P.ShotsFired == c0); KeyEv(Key.Shift, false); KeyEv(Key.W, false); await Wait(0.4);
        L[WeaponId.Pistol9].Rounds = 0; c0 = P.ShotsFired; await Click(); Check("empty gun gives dry click", P.ShotsFired == c0 && Game.Hud.Prompt != null && Game.Hud.Prompt.Contains("Empty")); L[WeaponId.Pistol9].Rounds = 15; await Tap(Key.R); Check("full gun does not reload", !P.Reloading);
        // damage table
        float[] rad0 = { 0.46f, 0.87f, 1.88f, 0, 0.60f, 1.00f, 0.58f }; int[] pass0 = { 1, 3, 11, 0, 2, 4, 2 }; bool ok = true; for (int i = 0; i < 7; i++) if (i != 3) { var g = L.Guns[i]; g.Levels[2] = 0; ok &= g.Passes == pass0[i] && Near(g.BlastRadius, rad0[i], 0.001f); g.Levels[2] = 5; ok &= Near(g.Impact, g.Def.BaseImpact * 2, 0.01f); g.Levels[2] = 0; } Check("impact, pass and radius tables", ok);
        P.Pitch = 0;
    }

    async Task SpecRounds()
    {
        GD.Print("-- rounds and armor"); await Enter(AreaId.Approach); M.Clear(); Defaults(); P.Pos = new Vector3(8, 0, 12); Vector3 o = new(0, 1.33f, 6);
        Vector3 At(Walker w) => w.ChestPos + new Vector3(0.09f, -0.03f, 0);
        async Task<List<Walker>> Line(params WalkerType[] t) { M.Clear(); var l = new List<Walker>(); for (int i = 0; i < t.Length; i++) l.Add(Spawn(t[i], new Vector3(0, 0, 2 - i * 1.4f))); await Wait(0.15); return l; }
        var a = await Line(WalkerType.Standard, WalkerType.Standard, WalkerType.Standard); o = At(a[0]) + new Vector3(0, 0, 4); Fire(WeaponId.Pistol9, AmmoType.Piercing, o, o + Vector3.Forward);
        Check("9 mm piercing: through one, stops in the second", a[0].Exits == 1 && a[1].Hits == 1 && a[1].Exits == 0 && a[2].Hits == 0, $"{a[0].Exits}/{a[1].Hits}/{a[2].Hits}"); Check("60% force after a pass", Near(a[1].LastImpulse / a[0].LastImpulse, 0.6f, 0.01f), N(a[1].LastImpulse / a[0].LastImpulse));
        a = await Line(WalkerType.Standard, WalkerType.Standard, WalkerType.Standard, WalkerType.Standard, WalkerType.Standard); o = At(a[0]) + new Vector3(0, 0, 4); Fire(WeaponId.Magnum500, AmmoType.Piercing, o, o + Vector3.Forward); Check(".500 piercing: three passes", a.Take(3).All(w => w.Exits == 1) && a[3].Hits == 1 && a[3].Exits == 0 && a[4].Hits == 0, string.Join(",", a.Select(w => w.Exits)));
        // second round through the same hole
        M.Clear(); var f = Spawn(WalkerType.Giant, new Vector3(0, 0, 2)); var bk = Spawn(WalkerType.Giant, new Vector3(0, 0, -2)); await Wait(0.1); o = f.ChestPos + new Vector3(0.22f, -0.02f, 5); Fire(WeaponId.Magnum5000, AmmoType.Piercing, o, o + Vector3.Forward); int h0 = f.Hits, b0 = bk.Hits; M.Render(1); Fire(WeaponId.Pistol9, AmmoType.Normal, o, o + Vector3.Forward); Check("round passes through an existing opening", f.Hits == h0 && bk.Hits >= b0, $"{f.Hits - h0} {bk.Hits - b0}");
        // armor
        foreach (WeaponId id in new[] { WeaponId.Pistol9, WeaponId.Magnum500, WeaponId.Ak47, WeaponId.Ak50, WeaponId.M249 })
            foreach (AmmoType am in Enum.GetValues(typeof(AmmoType)))
            {
                a = await Line(WalkerType.Armored, WalkerType.Standard); a[1].Main[2].P1 += Vector3.Zero; o = a[0].ChestPos + new Vector3(0.02f, -0.02f, 4); var r = Fire(id, am, o, o + Vector3.Forward, 5); Check($"vest stops {id} {am}", r.ArmorBlocked && a[0].Condition >= 99.9f && a[0].LastImpulse > 0 && (am == AmmoType.Explosive || a[1].Hits == 0), $"cond {N(a[0].Condition)} behind {a[1].Hits}");
            }
        a = await Line(WalkerType.Armored); o = a[0].ChestPos + new Vector3(0.08f, 0, 4); var r5 = Fire(WeaponId.Magnum5000, AmmoType.Normal, o, o + Vector3.Forward); Check("5000 Magnum defeats the vest", !r5.ArmorBlocked && a[0].Condition < 80, N(a[0].Condition));
        a = await Line(WalkerType.Armored); o = a[0].HeadPos + new Vector3(0, 0.03f, 4); var rh = Fire(WeaponId.Pistol9, AmmoType.Normal, o, o + Vector3.Forward); Check("vest does not cover the head", !rh.ArmorBlocked && a[0].Condition < 95, N(a[0].Condition));
        // explosions
        a = await Line(WalkerType.Standard); o = At(a[0]) + new Vector3(0, 0, 4); Fire(WeaponId.Ak47, AmmoType.Explosive, o, o + Vector3.Forward); Check("explosive direct impact is 5x", Near(a[0].LastImpulse, 135, 0.5f), N(a[0].LastImpulse));
        M.Clear(); var n1 = Spawn(WalkerType.Standard, new Vector3(0.9f, 0, 0)); var n2 = Spawn(WalkerType.Standard, new Vector3(3.6f, 0, 0)); await Wait(0.1); Fire(WeaponId.Magnum5000, AmmoType.Explosive, new Vector3(0, 1.6f, 6), new Vector3(0, 0, -0.01f)); Check("blast hurts those in radius only", n1.Condition < 100 && n2.Hits == 0, $"{N(n1.Condition)} {n2.Hits}"); float pc = P.Condition; P.Pos = new Vector3(0, 0, 6); Fire(WeaponId.Magnum5000, AmmoType.Explosive, new Vector3(0, 1.6f, 6), new Vector3(0, 0, 5.6f)); await Wait(0.1); Check("player immune to own blast", P.Condition >= pc - 0.001f); P.Pos = new Vector3(8, 0, 12);
        // scenery
        M.Clear(); var hid = Spawn(WalkerType.Standard, new Vector3(5.6f, 0, -3.4f)); await Wait(0.1); Vector3 so = new(5.6f, 1.3f, 3); Fire(WeaponId.Magnum5000, AmmoType.Piercing, so, so + Vector3.Forward); Check("solid scenery stops piercing", hid.Hits == 0); Fire(WeaponId.Magnum5000, AmmoType.Explosive, so, so + Vector3.Forward); Check("solid cover blocks blast", hid.Hits == 0);
        // knife
        P.Pos = new Vector3(0, 0, 1.9f); M.Clear(); var k = Spawn(WalkerType.Standard, new Vector3(0, 0, 1.0f)); L.Held = WeaponId.Pistol9; await Tap(Key.Key4); await Settle(); LookAt(k.ChestPos); await Frames(2); float c1 = k.Condition; await Click(); await Wait(0.5); Check("slash connects, impact 7", k.Condition < c1 && Near(k.LastImpulse, 7, 0.01f), $"{N(k.Condition)} J {N(k.LastImpulse)}"); await Wait(0.1); LookAt(k.ChestPos); c1 = k.Condition; int kh = k.Hits; await Click(MouseButton.Right); await Wait(0.55); Check("stab connects once, impact 11", k.Hits == kh + 1 && Near(k.LastImpulse, 11, 0.01f), $"hits {k.Hits - kh} J {N(k.LastImpulse)}");
        P.Pos = new Vector3(0, 0, 3.6f); kh = k.Hits; await Click(); await Wait(0.6); Check("knife misses out of reach", k.Hits == kh); Game.Hud.Prompt = null;
    }

    async Task SpecAttacks()
    {
        GD.Print("-- walker attacks"); await Enter(AreaId.Approach); Defaults();
        foreach (var (t, hit, next, loss, bleed) in new[] { (WalkerType.Standard, 0.90f, 2.30f, 7.92f, 0.106f), (WalkerType.Armored, 0.90f, 2.30f, 7.92f, 0.106f), (WalkerType.Giant, 1.27f, 3.25f, 11.20f, 0.149f), (WalkerType.Runner, 0.74f, 1.89f, 6.12f, 0.082f) })
        {
            M.Clear(); P.Pos = new Vector3(0, 0, 4); P.Condition = 100; P.Loss = 0; P.Yaw = 0; var w = M.Add(t, new Vector3(0, 0, 1.6f), MathF.PI); double s1 = -1, h1 = -1, s2 = -1; float cl = 0, bl = 0; bool was = false; double lim = P.Clock + 9; int strikes = 0;
            while (P.Clock < lim && s2 < 0) { float c = P.Condition; await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); if (!IsInstanceValid(Game.Room)) break; bool at = w.Status == WalkerStatus.Attacking; if (at && !was) { if (s1 < 0) s1 = P.Clock; else s2 = P.Clock; } was = at; if (P.Condition < c - 3) { strikes++; if (h1 < 0) { h1 = P.Clock; cl = c - P.Condition; bl = P.Loss; } } P.Pos = new Vector3(0, 0, 4); }
            Check($"{t} contact {N(hit)} s", Near((float)(h1 - s1), hit, 0.06f), N((float)(h1 - s1))); Check($"{t} next swing {N(next)} s", s2 > 0 && (float)(s2 - s1) >= next - 0.05f && (float)(s2 - s1) < next + 0.6f, N((float)(s2 - s1))); Check($"{t} loss {N(loss)} / {N(bleed)}", Near(cl, loss, 0.05f) && Near(bl, bleed, 0.001f), $"{N(cl)} {N(bl)}"); Check($"{t} one hit per swing", strikes == 1, strikes.ToString());
        }
        // dodging
        M.Clear(); P.Pos = new Vector3(0, 0, 4); P.Condition = 100; P.Loss = 0; var d = M.Add(WalkerType.Standard, new Vector3(0, 0, 2.3f), MathF.PI); double e = P.Clock + 6; while (d.Status != WalkerStatus.Attacking && P.Clock < e) await Frames(1); await Wait(0.25); P.Pos = new Vector3(1.3f, 0, 4.2f); await Wait(0.75); Check("sidestep turns a committed swing into a miss", P.Condition > 99, N(P.Condition));
        // pace
        M.Clear(); P.Pos = new Vector3(0, 0, 14); var ws = M.Add(WalkerType.Standard, new Vector3(-1.5f, 0, -14), MathF.PI); var wr = M.Add(WalkerType.Runner, new Vector3(1.5f, 0, -14), MathF.PI); await Wait(1.2); float zs = ws.Pos.Z, zr = wr.Pos.Z; await Wait(2.5); float vs = (ws.Pos.Z - zs) / 2.5f, vr = (wr.Pos.Z - zr) / 2.5f; Check("runner about twice standard pace", vr / vs > 1.6f && vr / vs < 2.7f, $"{N(vs)} {N(vr)}");
        // armless walkers approach but cannot strike
        M.Clear(); P.Pos = new Vector3(0, 0, 4); P.Condition = 100; P.Loss = 0; var al = M.Add(WalkerType.Standard, new Vector3(0, 0, 0.5f), MathF.PI); await Wait(0.1); al.SeverJoint(al.Main[4], Vector3.Up); al.SeverJoint(al.Main[7], Vector3.Up); al.UpdateMuscles(); al.BleedRate = 0; await Wait(5); Check("no arms: approaches, never strikes", P.Condition > 99 && (al.Pos - P.Pos).Length() < 1.7f, $"{N(P.Condition)} dist {N((al.Pos - P.Pos).Length())}");
        // routes around cover
        foreach (var (pp, tt) in new[] { (new Vector3(-4.15f, 0, -6.7f), WalkerType.Standard), (new Vector3(5.6f, 0, 5.8f), WalkerType.Giant), (new Vector3(-7.6f, 0, 1.6f), WalkerType.Runner), (new Vector3(4f, 0, 2.9f), WalkerType.Standard), (new Vector3(-9.3f, 0, 7.6f), WalkerType.Giant), (new Vector3(-2.2f, 0, 14.8f), WalkerType.Runner) })
        {
            M.Clear(); P.Pos = pp; P.Condition = 100; P.Loss = 0; Vector3 from = new(-pp.X * 0.9f, 0, pp.Z > 0 ? -14 : 12); var pw = M.Add(tt, from, 0); Engine.TimeScale = 4; double e2 = P.Clock + 45; while (P.Condition > 97 && P.Clock < e2) { P.Pos = pp; await Frames(1); } Engine.TimeScale = 1; Check($"{tt} reaches ({pp.X:0},{pp.Z:0}) around cover", P.Condition <= 97, $"dist {N((pw.Pos - pp).Length())} after {N((float)(P.Clock - e2 + 45))} s");
        }
        // zero condition restarts
        P.Condition = 0.0001f; P.Loss = 5; await Wait(0.3); Check("zero condition restarts the room", P.Condition > 99 && M.Walkers.Count == 3 && P.Loss == 0);
        P.Pos = new Vector3(60, 0, 0); P.Condition = 50; Game.Room.Layout.Playable = new Aabb(new Vector3(-10, 0, -20), new Vector3(20, 6.5f, 36)); await Frames(1);
    }

    async Task SpecCondition()
    {
        GD.Print("-- Condition area"); await Enter(AreaId.Condition); var s = M.Walkers; Check("one passive standard subject, 100", s.Count == 1 && s[0].Spec.Type == WalkerType.Standard && s[0].Passive && s[0].Condition == 100); Check("no shop, no groups", !Game.ShopNear && !Game.Hud.ShowGroup); await Tap(Key.Z); await Tap(Key.V); Check("Z does nothing here", M.Walkers.Count == 1 && M.Walkers[0] == s[0]);
        Vector3 sp = s[0].Pos; await Wait(1.5); Check("subject stays on its marker", (s[0].Pos - sp).Length() < 0.05f && s[0].Status == WalkerStatus.Standing);
        async Task<bool> Lane(float x, float z, Func<bool> done, double max = 9) { P.Pos = new Vector3(x, 0, z); P.Vel = Vector3.Zero; double e = P.Clock + max; while (!done() && P.Clock < e) { P.Pos = new Vector3(x, 0, z); await Frames(1); } return done(); }
        P.Condition = 100; P.Loss = 0; float c0 = 100; bool a = await Lane(-5.7f, -1.8f, () => P.LegL || P.LegR); c0 = P.Condition; Check("lane A pad impairs one leg", a && (P.LegL ^ P.LegR) && !P.ArmL && !P.ArmR, P.Restrictions()); Check("pad costs 10 and 0.73/s", Near(c0, 90, 0.4f) && Near(P.Loss, 0.73f, 0.001f), $"{N(c0)} {N(P.Loss)}"); bool first = P.LegL;
        float held = P.Condition; for (int i = 0; i < 160; i++) { P.Pos = new Vector3(-5.7f, 0, -1.8f); await Frames(1); } Check("pad does not keep hitting", P.Condition > held - 4, N(held - P.Condition)); P.Condition = 100; P.Loss = 0; P.Pos = new Vector3(-5.7f, 0, 2.5f); await Wait(1.4); bool again = await Lane(-5.7f, -1.8f, () => P.Loss > 0.7f); Check("pad can hit again after leaving and returning", again, N(P.Loss)); P.LegL = first; P.LegR = !first; a = await Lane(-5.7f, -5.6f, () => P.LegL && P.LegR); Check("second pad impairs the other leg, crawl", a && P.Crawling | P.LegL && P.LegR, P.Restrictions()); await Frames(3); Check("crawling", P.Crawling);
        await Tap(Key.F5); await Wait(0.3); Check("restart restores limbs", !P.LegL && !P.LegR && P.Condition > 99 && !P.CareUsed); a = await Lane(5.7f, -1.8f, () => P.ArmL || P.ArmR); Check("lane C pad impairs one arm", a && (P.ArmL ^ P.ArmR) && !P.LegL && !P.LegR, P.Restrictions()); bool canHold = !P.ArmsLost; a = await Lane(5.7f, -5.6f, () => P.ArmL && P.ArmR); await Frames(2); Check("both arms: no weapon", canHold && a && P.ArmsLost && !Game.Hud.ShowDot, P.Restrictions()); var hw = L.Held; await Tap(Key.Key5); Check("cannot switch without arms", L.Held == hw);
        P.Loss = 1f; await Tap(Key.F); Check("care cuts loss by 80%", Near(P.Loss, 0.2f, 0.001f) && P.CareUsed, N(P.Loss)); P.Loss = 1f; await Tap(Key.F); Check("care only once", Near(P.Loss, 1f, 0.001f));
        await Tap(Key.F5); await Wait(0.3); await Tap(Key.F); Check("care needs a drain", !P.CareUsed); P.ArmR = true; await Wait(0.3); await Settle(); int n = P.ShotsFired; await Click(); Check("left hand fires alone", P.LeftHold && P.ShotsFired == n + 1); P.ArmR = false; Defaults();
    }

    async Task SpecInjury()
    {
        GD.Print("-- injuries"); await Enter(AreaId.Condition); P.Pos = new Vector3(0, 0, 5.8f); Vector3 S = new(0, 0, -2); Walker New(WalkerType t = WalkerType.Standard) { M.Clear(); return Spawn(t, S); } async Task Ready() => await Wait(0.12);
        var w = New(); await Ready(); Vector3 q = w.Main[13].P1; for (int i = 0; i < 6 && !w.MuscleFailed[10]; i++) { M.Render(1); Vector3 t = w.Main[13].P1 + new Vector3(-0.05f + 0.025f * i, 0, 0); Fire(WeaponId.Pistol9, AmmoType.Normal, t + new Vector3(0, 0, 3), t); } Check("thigh hits fail the knee extensor", w.MuscleFailed[10] && !w.MuscleFailed[4] && w.MuscleName != null, $"{w.MuscleName} peak {N(w.MusclePeak)} failed {w.FailedCount}"); await Wait(0.1); Check("leg stops supporting", w.SupportCount == 1);
        w = New(); await Ready(); var st = w.Main[13].Damage(); Vector3 rc = Rig.Center[13]; st.Trauma(rc + new Vector3(0.03f, 0, -0.1f), rc + new Vector3(0.03f, 0, 0), 0.016f); float p1 = st.MusclePeak(0, out _); st.Trauma(rc + new Vector3(0.03f, 0, -0.1f), rc + new Vector3(0.03f, 0, 0), 0.016f); float p2 = st.MusclePeak(0, out _); st.Trauma(rc + new Vector3(0.03f, 0.09f, -0.1f), rc + new Vector3(0.03f, 0.09f, 0), 0.016f); float p3 = st.MusclePeak(0, out _); Check("same patch counts once; heights do not add up", p1 > 0.03f && Near(p1, p2, 1e-4f) && p3 < p1 * 1.6f, $"{N(p1)} {N(p2)} {N(p3)}");
        w = New(); await Ready(); Vector3 fa = w.Main[8].P1; Fire(WeaponId.Magnum500, AmmoType.Explosive, fa + new Vector3(0, 0, 3), fa); await Wait(0.2); Check("blast separates an arm", w.Separations > 0 && w.BodiesLeft < 16 && !w.ArmUsable(1) && w.ArmUsable(0), $"bodies {w.BodiesLeft} sep {w.Separations}"); var piece = w.Parts.FirstOrDefault(x => !x.Gone && x.Island != 0);
        if (piece != null) { await Wait(1.2); M.Render(1); float c = w.Condition; Vector3 pp = piece.P1; int hh = w.Hits; var hr = Fire(WeaponId.Pistol9, AmmoType.Normal, pp + new Vector3(0, 2, 0.6f), pp); Check("hitting a detached section spares its owner", hr.HitWalker && w.Hits == hh && w.Condition > c - 0.3f, $"{N(c)} {N(w.Condition)} hit {w.Hits - hh}"); } else Check("detached piece remains", false);
        w = New(); await Ready(); Fire(WeaponId.Pistol9, AmmoType.Normal, w.HeadPos + new Vector3(0, 0.05f, 3), w.HeadPos + new Vector3(0, 0.05f, 0)); M.Render(1); Fire(WeaponId.Pistol9, AmmoType.Normal, w.HeadPos + new Vector3(0, 0.03f, 3), w.HeadPos + new Vector3(0.02f, 0.03f, 0)); await Frames(2); Check("head hits knock out for 4 s", w.Status == WalkerStatus.KnockedOut && w.KnockoutLeft > 3.7f, $"{w.Status} {N(w.KnockoutLeft)}"); await Wait(3.0); bool still = w.Status == WalkerStatus.KnockedOut; await Wait(1.3); Check("wakes up after the countdown", !w.Dead && still && w.Status != WalkerStatus.KnockedOut, w.Status.ToString()); await Wait(4); Check("recovers to standing", w.Status == WalkerStatus.Standing, $"{w.Status} cond {N(w.Condition)}");
        w = New(); await Ready(); Vector3 hrt = w.Main[2].ToWorld(new Vector3(-0.022f, 1.30f, -0.04f)); Fire(WeaponId.Magnum500, AmmoType.Piercing, hrt + new Vector3(0, 0, 3), hrt); await Frames(3); Check("heart hit is fatal at once", w.Dead, $"heart {N(w.OrganLeft(Tis.Heart))}");
        w = New(WalkerType.Giant); await Ready(); hrt = w.Main[2].ToWorld(new Vector3(-0.022f, 1.30f, -0.04f)); Fire(WeaponId.Magnum5000, AmmoType.Piercing, hrt + new Vector3(0, 0, 3), hrt); await Frames(3); Check("giants share critical injuries", w.Dead, $"heart {N(w.OrganLeft(Tis.Heart))}"); w = New(WalkerType.Giant); Check("giant 200, twice the size", w.Condition == 200 && w.Scale == 2f);
        w = New(); await Ready(); Vector3 ll = w.Main[2].ToWorld(new Vector3(-0.10f, 1.36f, 0.0f)); Fire(WeaponId.Magnum500, AmmoType.Piercing, ll + new Vector3(0, 0, 3), ll); Check("lungs are independent", w.OrganLeft(Tis.LungL) < 0.97f && w.OrganLeft(Tis.LungR) > 0.99f, $"{N(w.OrganLeft(Tis.LungL))} {N(w.OrganLeft(Tis.LungR))}");
        w = New(); await Ready(); Vector3 hd = w.HeadPos + new Vector3(0, 0.05f, 0); Fire(WeaponId.Magnum5000, AmmoType.Normal, hd + new Vector3(0, 0, 3), hd); await Frames(2); Check("losing the head is fatal", w.Dead && w.BodiesLeft < 16, $"bodies {w.BodiesLeft}");
        w = New(); await Ready(); foreach (int s in new[] { 11, 14 }) { Vector3 k = w.Main[s].P1; Fire(WeaponId.Magnum500, AmmoType.Explosive, k + new Vector3(0, 0.3f, 3), k); } w.BleedRate = 0; await Wait(2.8); Check("lost legs incapacitate", w.Status == WalkerStatus.Incapacitated && w.Condition > 0, $"{w.Status} cond {N(w.Condition)}");
        w = New(); await Ready(); Vector3 ch = w.ChestPos + new Vector3(0.09f, 0.08f, 0); Fire(WeaponId.Ak50, AmmoType.Normal, ch + new Vector3(0, 0, 3), ch, 5); await Wait(0.3); bool dn = w.Status == WalkerStatus.Down; double t0 = P.Clock; while (w.Status != WalkerStatus.Standing && !w.Dead && P.Clock < t0 + 9) await Frames(2); Check("knocked down, gets up, injuries stay", dn && w.Status == WalkerStatus.Standing && w.Condition < 80 && w.Main[2].Dmg != null, $"{w.Status} {N((float)(P.Clock - t0))} s cond {N(w.Condition)}"); Check("recovered subject stays passive", w.Passive && (w.Pos - S).Length() < 4);
        // domino: a thrown walker unbalances the one behind it
        M.Clear(); var a = Spawn(WalkerType.Standard, new Vector3(0, 0, -1)); var b = Spawn(WalkerType.Standard, new Vector3(0, 0, -2.4f)); await Ready(); Vector3 ac = a.ChestPos; Fire(WeaponId.Magnum5000, AmmoType.Normal, ac + new Vector3(0, 0, 3), ac); await Wait(0.8); Check("thrown walker knocks another down", b.Status is WalkerStatus.Down && b.Hits == 0, b.Status.ToString());
        // instruments: flex and curl
        w = New(); await Ready(); await Tap(Key.F1); KeyEv(Key.G, true); await Wait(0.7); Check("G curls fingers", w.CurlL > 0.9f && w.CurlR > 0.9f, N(w.CurlL)); KeyEv(Key.G, false); KeyEv(Key.Space, true); await Wait(0.6); Check("Space flexes", w.FlexActive); KeyEv(Key.Space, false); await Wait(0.3); Check("release ends the request", !w.FlexActive && !w.CurlActive); await Tap(Key.F1);
    }

    async Task SpecReset()
    {
        GD.Print("-- resets"); await Enter(AreaId.Approach); Defaults(); L[WeaponId.Ak47].Levels[1] = 3; L[WeaponId.Ak47].Ammo = AmmoType.Explosive; L[WeaponId.Pistol9].Rounds = 2; L.Held = WeaponId.Ak47; P.Condition = 40; P.CareUsed = true; P.ArmL = true; P.Loss = 0.4f; await Tap(Key.F1); Game.Hud.Group = GroupKind.Giant; await Tap(Key.F5); await Wait(0.2);
        Check("F5: fresh encounter", P.Condition > 99 && !P.CareUsed && !P.ArmL && P.Loss == 0 && L.Held == WeaponId.Pistol9 && L[WeaponId.Pistol9].Rounds == 15 && M.Walkers.Count == 3 && Fx.Settled == 0); Check("F5 keeps weapon settings", L[WeaponId.Ak47].Levels[1] == 3 && L[WeaponId.Ak47].Ammo == AmmoType.Explosive);
        Game.Hud.Instruments = true; Game.RoomSelect(); await Frames(3); Check("selector remembers the last area", Game.LastArea == AreaId.Approach && Game.State == Main.Mode.Menu); await Tap(Key.Key2); await Wait(0.3); Check("new area: instruments hidden, builds kept", !Game.Hud.Instruments && L[WeaponId.Ak47].Levels[1] == 3 && M.Walkers.Count == 1); Defaults();
        await Tap(Key.Escape); await Wait(0.1); await Tap(Key.F5); await Wait(0.2); Check("F5 from pause", Game.State == Main.Mode.Play);
    }
}

