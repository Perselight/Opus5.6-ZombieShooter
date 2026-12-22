using System;
using System.Collections.Generic;
using Godot;

namespace Nightglass;

/// <summary>Weapon shop over the paused room: firearm list, live preview, upgrades and ammunition.</summary>
internal partial class ShopScreen : UiScreen
{
    private static readonly WeaponId[] Guns = { WeaponId.Pistol9, WeaponId.Magnum500, WeaponId.Magnum5000, WeaponId.Ak47, WeaponId.Ak50, WeaponId.M249 };
    private static readonly string[] StatNames = { "FIRE RATE", "DAMAGE", "IMPACT" };
    private static readonly string[] AmmoNames = { "Normal", "Piercing", "Explosive" };
    private const int AmmoRow = 3, ResetRow = 4, EquipRow = 5;

    private readonly Rect2[] _gunR = new Rect2[6], _rowR = new Rect2[4], _minusR = new Rect2[3], _plusR = new Rect2[3], _ammoR = new Rect2[3];
    private readonly float[] _gunHot = new float[6], _rowHot = new float[6], _ammoHot = new float[3], _statPulse = new float[3];
    private readonly float[] _pip = new float[3];
    private Rect2 _resetR, _equipR, _stageR;
    private int _gun, _row;
    private string _over = "";
    private GunStage _stage;
    private UiSurface _front;
    private float _sinceSwap;

    private WeaponState State => Host.Loadout[Guns[_gun]];

    protected override void OnSetup()
    {
        _stage = new GunStage { Ui = Ui };
        AddChild(_stage);
        _front = new UiSurface { Paint = PaintFront };
        AddChild(_front);
        _front.SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public void Open(WeaponId gun)
    {
        _gun = Math.Max(0, Array.IndexOf(Guns, gun));
        _row = 0;
        _over = "";
        _sinceSwap = 0f;
    }

    public override void Opened()
    {
        Relayout();
        for (int i = 0; i < 6; i++) { _gunHot[i] = i == _gun ? 1f : 0f; _rowHot[i] = i == _row ? 1f : 0f; }
        for (int i = 0; i < 3; i++) { _pip[i] = State.Levels[i]; _ammoHot[i] = (int)State.Ammo == i ? 1f : 0f; }
        _stage.Show(Guns[_gun], State);
    }

    public override void Closed() => _stage.Stop();

    protected override void Arrange()
    {
        float x = Org.X, y = Org.Y;
        for (int i = 0; i < 6; i++) _gunR[i] = new Rect2(x + 120, y + 222 + i * 163, 720, 151);
        _stageR = new Rect2(x + 912, y + 252, 900, 424);
        for (int i = 0; i < 4; i++) _rowR[i] = new Rect2(x + 912, y + 700 + i * 88, 1496, 78);
        for (int i = 0; i < 3; i++)
        {
            float ry = _rowR[i].Position.Y + 9;
            _minusR[i] = new Rect2(x + 1190, ry, 76, 60);
            _plusR[i] = new Rect2(x + 1868, ry, 76, 60);
            _ammoR[i] = new Rect2(x + 1190 + i * 404, _rowR[3].Position.Y + 9, 394, 60);
        }
        _resetR = new Rect2(x + 1550, y + 1236, 350, 88);
        _equipR = new Rect2(x + 1920, y + 1236, 520, 88);
    }

    // ---- actions -----------------------------------------------------------------------------

    private void SelectGun(int i)
    {
        if (i == _gun) return;
        _gun = i;
        _sinceSwap = 0f;
        for (int k = 0; k < 3; k++) _pip[k] = State.Levels[k];
        Host.UiSfx(UiSound.Move);
        _stage.Show(Guns[_gun], State);
    }

    private void SelectRow(int r)
    {
        if (r == _row) return;
        _row = r;
        Host.UiSfx(UiSound.Move);
    }

    private void Adjust(int stat, int d)
    {
        int next = State.Levels[stat] + d;
        if (next < 0 || next > Weapons.MaxLevel) { Host.UiSfx(UiSound.Denied); return; }
        State.Levels[stat] = next;
        _statPulse[stat] = 1f;
        Host.UiSfx(UiSound.Adjust);
    }

    private void SetAmmo(int a)
    {
        if (a is < 0 or > 2) { Host.UiSfx(UiSound.Denied); return; }
        if (a == (int)State.Ammo) return;
        State.Ammo = (AmmoType)a;
        Host.UiSfx(UiSound.Adjust);
    }

    private void Reset()
    {
        State.ResetSettings();
        for (int i = 0; i < 3; i++) _statPulse[i] = 1f;
        Host.UiSfx(UiSound.Select);
    }

    private void Equip() { Host.UiSfx(UiSound.Equip); Host.ShopEquip(Guns[_gun]); }
    private void Leave() { Host.UiSfx(UiSound.Back); Host.ShopLeave(); }

    private void Step(int d)
    {
        if (_row < AmmoRow) Adjust(_row, d);
        else if (_row == AmmoRow) SetAmmo((int)State.Ammo + d);
        else SelectRow(d < 0 ? ResetRow : EquipRow);
    }

    protected override void Activate()
    {
        if (_row < AmmoRow) Adjust(_row, 1);
        else if (_row == AmmoRow) SetAmmo(((int)State.Ammo + 1) % 3);
        else if (_row == ResetRow) Reset();
        else Equip();
    }

    public override bool OnKey(Key key, bool echo, bool shift)
    {
        int gun = key switch
        {
            Key.Key1 or Key.Kp1 => 0,
            Key.Key2 or Key.Kp2 => 1,
            Key.Key3 or Key.Kp3 => 2,
            Key.Key5 or Key.Kp5 => 3,
            Key.Key6 or Key.Kp6 => 4,
            Key.Key7 or Key.Kp7 => 5,
            _ => -1,
        };
        if (gun >= 0) { if (!echo) SelectGun(gun); return true; }
        switch (key)
        {
            case Key.Key4 or Key.Kp4: if (!echo) Host.UiSfx(UiSound.Denied); return true;
            case Key.Up or Key.W: SelectRow(_row >= ResetRow ? AmmoRow : (_row + 3) % 4); return true;
            case Key.Down or Key.S: SelectRow(_row >= ResetRow ? 0 : (_row + 1) % 4); return true;
            case Key.Left or Key.A: Step(-1); return true;
            case Key.Right or Key.D: Step(1); return true;
            case Key.Tab: SelectRow((_row + (shift ? 5 : 1)) % 6); return true;
            case Key.Enter or Key.KpEnter or Key.Space: if (!echo) Activate(); return true;
            case Key.R: if (!echo) Reset(); return true;
            case Key.E: if (!echo) Equip(); return true;
            case Key.Escape: if (!echo) Leave(); return true;
        }
        return false;
    }

    public override void Hover(Vector2 p)
    {
        _over = Find(p, out _);
        for (int i = 0; i < 4; i++) if (_rowR[i].HasPoint(p)) SelectRow(i);
        if (_row >= ResetRow && _over is "reset" or "equip") SelectRow(_over == "reset" ? ResetRow : EquipRow);
    }

    public override void Click(Vector2 p)
    {
        Hover(p);
        switch (Find(p, out int i))
        {
            case "gun": SelectGun(i); break;
            case "minus": Adjust(i, -1); break;
            case "plus": Adjust(i, 1); break;
            case "ammo": SetAmmo(i); break;
            case "reset": Reset(); break;
            case "equip": Equip(); break;
        }
    }

    private string Find(Vector2 p, out int index)
    {
        for (index = 0; index < 6; index++) if (_gunR[index].HasPoint(p)) return "gun";
        for (index = 0; index < 3; index++)
        {
            if (_minusR[index].HasPoint(p)) return "minus";
            if (_plusR[index].HasPoint(p)) return "plus";
            if (_ammoR[index].HasPoint(p)) return "ammo";
        }
        index = 0;
        return _resetR.HasPoint(p) ? "reset" : _equipR.HasPoint(p) ? "equip" : "";
    }

    // ---- drawing -----------------------------------------------------------------------------

    public override void Tick(float dt)
    {
        base.Tick(dt);
        _sinceSwap += dt;
        for (int i = 0; i < 6; i++)
        {
            _gunHot[i] = Ng.Toward(_gunHot[i], i == _gun ? 1f : 0f, dt * 16f);
            bool lit = i == _row || (i == ResetRow && _over == "reset") || (i == EquipRow && _over == "equip");
            _rowHot[i] = Ng.Toward(_rowHot[i], lit ? 1f : 0f, dt * 16f);
        }
        for (int i = 0; i < 3; i++)
        {
            _ammoHot[i] = Ng.Toward(_ammoHot[i], (int)State.Ammo == i ? 1f : 0f, dt * 16f);
            _statPulse[i] = Ng.Toward(_statPulse[i], 0f, dt * 8f);
            _pip[i] = Ng.Toward(_pip[i], State.Levels[i], dt * 18f);
        }
        Position = new Vector2(0, (1f - Ng.Ease(Fade)) * 16f);
        _stage.Position = _stageR.Position;
        _stage.Size = _stageR.Size;
        _stage.Tick(dt, State);
        _front.QueueRedraw();
    }

    public override void _Draw()
    {
        float x = Org.X, y = Org.Y;
        Ng.T(this, Ng.Head, x + 120, y + 104, "WEAPON SHOP", 84, Ng.Text);
        Ng.Box(this, x + 120, y + 170, 92, 3, Ng.Amber);
        Ng.GradH(this, new Rect2(x + 220, y + 171, 2220, 1), Ng.A(Ng.Cyan, 0.45f), Ng.A(Ng.Cyan, 0.05f));
        Ng.TR(this, Ng.Caps, x + 2440, y + 90, "ENCOUNTER PAUSED", 24, Ng.Cyan);
        Ng.TR(this, Ng.Body, x + 2440, y + 128, "Every change is free, reversible and applies immediately", 26, Ng.Soft);

        for (int i = 0; i < 6; i++) GunRow(i);
        Ng.Glass(this, new Rect2(x + 880, y + 222, 1560, 966), 0.95f);
        Ng.GradV(this, _stageR, new Color(0.02f, 0.06f, 0.07f, 0.75f), new Color(0.05f, 0.13f, 0.15f, 0.55f));
    }

    private void GunRow(int i)
    {
        var s = Host.Loadout[Guns[i]];
        var r = _gunR[i];
        float hot = Ng.Ease(_gunHot[i]), cy = r.GetCenter().Y, x = r.Position.X;
        Ng.Selectable(this, r, hot);
        Ng.KeyCap(this, x + 26, r.Position.Y + 40, s.Def.Slot.ToString(), 26, Ng.Cyan.Lerp(Ng.Amber, hot));
        GunArt.Draw(this, Guns[i], new Rect2(x + 92, r.Position.Y + 24, 226, 103), Ng.A(Ng.Soft.Lerp(Ng.Amber, hot * 0.55f), 0.34f + 0.36f * hot), Ng.A(Ng.Cyan.Lerp(Ng.Amber, hot), 0.55f + 0.35f * hot));
        float tx = x + 346;
        Ng.T(this, Ng.Head, tx, cy - 24, s.Def.Name, 34, Ng.Text);
        float w = Ng.T(this, Ng.Num, tx, cy + 22, s.Def.Capacity.ToString(), 28, Ng.Text);
        w += 8 + Ng.T(this, Ng.Body, tx + w + 8, cy + 22, "rounds", 26, Ng.Soft) + 18;
        Ng.Box(this, tx + w, cy + 11, 1, 22, Ng.A(Ng.Cyan, 0.4f));
        Ng.T(this, Ng.Body, tx + w + 18, cy + 22, AmmoNames[(int)s.Ammo], 26, AmmoColor(s.Ammo));
        for (int k = 0; k < 3; k++)
            for (int n = 0; n < 5; n++)
                Ng.Box(this, r.End.X - 102 + n * 16, cy + 9 + k * 11, 13, 6, n < s.Levels[k] ? Ng.A(Ng.Amber, 0.95f) : Ng.A(Ng.Cyan, 0.17f));
    }

    private static Color AmmoColor(AmmoType a) => a switch { AmmoType.Piercing => Ng.Cyan, AmmoType.Explosive => Ng.Amber, _ => Ng.Soft };

    private void PaintFront(CanvasItem c)
    {
        var s = State;
        var d = s.Def;
        float x = Org.X;
        Ng.Frame(c, _stageR, Ng.A(Ng.Cyan, 0.16f));
        Ng.Corners(c, _stageR, Ng.A(Ng.Cyan, 0.6f), 18, 2);
        Ng.T(c, Ng.Caps, _stageR.Position.X + 24, _stageR.Position.Y + 32, "SLOT " + d.Slot, 22, Ng.A(Ng.Cyan, 0.8f));
        Ng.T(c, Ng.Body, _stageR.Position.X + 24, _stageR.End.Y - 30, d.Blurb, Ng.Fit(Ng.Body, d.Blurb, 26, _stageR.Size.X - 48), Ng.Soft);

        // name, firing mode and current values
        float vx = _stageR.End.X + 40, vr = _rowR[0].End.X, y = _stageR.Position.Y;
        float slide = (1f - Ng.Ease(Mathf.Clamp(_sinceSwap / 0.16f, 0f, 1f))) * 18f;
        Ng.T(c, Ng.Head, vx + slide, y + 26, d.Name, Ng.Fit(Ng.Head, d.Name, 58, vr - vx), Ng.Text);
        string mode = d.Automatic ? "AUTOMATIC" : "SINGLE SHOT";
        var tag = new Rect2(vx, y + 68, Ng.W(Ng.Caps, mode, 24) + 34, 44);
        c.DrawRect(tag, Ng.A(Ng.Cyan, 0.10f));
        Ng.Frame(c, tag, Ng.A(Ng.Cyan, 0.5f));
        Ng.TC(c, Ng.Caps, tag.GetCenter().X, tag.GetCenter().Y, mode, 24, Ng.Cyan);

        Value(c, vx, vr, y + 152, "Rate", Ng.F(s.Rate, "0.##"), "shots/s", _statPulse[0]);
        Value(c, vx, vr, y + 210, "Damage", Ng.F(s.Damage, "0.#"), "condition", _statPulse[1]);
        Value(c, vx, vr, y + 268, "Impact", Ng.Units(s.Impact), "units", _statPulse[2]);
        Value(c, vx, vr, y + 326, "Rounds", $"{s.Rounds} / {d.Capacity}", "loaded", 0f);
        Value(c, vx, vr, y + 384, "Reload", Ng.F(d.ReloadTime, "0.00"), "seconds", 0f);

        for (int i = 0; i < 3; i++) StatRow(c, i, s);
        AmmunitionRow(c, s);
        Properties(c, s);

        Action(c, _resetR, "RESET GUN", "R", _rowHot[ResetRow], false);
        Action(c, _equipR, "EQUIP & RETURN", "E", _rowHot[EquipRow], true);
        float hx = x + 120, hy = _equipR.GetCenter().Y;
        Ng.Hints(c, hx, hy - 24, 20, 0.95f, "1|2|3|5|6|7", "Firearm", "ARROWS|W A S D", "Choose a row and adjust", "TAB", "Next");
        Ng.Hints(c, hx, hy + 24, 20, 0.95f, "ESC", "Leave with the previous weapon. Changes are kept.");
    }

    private void Value(CanvasItem c, float left, float right, float cy, string label, string value, string unit, float pulse)
    {
        Ng.Box(c, left, cy + 28, right - left, 1, Ng.A(Ng.Cyan, 0.13f));
        Ng.T(c, Ng.Body, left, cy, label, 28, Ng.Soft);
        float uw = 118;
        Ng.T(c, Ng.Body, right - uw + 14, cy + 2, unit, 23, Ng.Dim);
        Ng.TR(c, Ng.Num, right - uw, cy, value, 38, Ng.Text.Lerp(Ng.Amber, pulse));
    }

    private void StatRow(CanvasItem c, int i, WeaponState s)
    {
        var r = _rowR[i];
        float hot = Ng.Ease(_rowHot[i]), cy = r.GetCenter().Y;
        Ng.Selectable(c, r, hot);
        Ng.T(c, Ng.Head, r.Position.X + 30 + 6 * hot, cy, StatNames[i], 34, Ng.Text.Lerp(Ng.Amber, hot * 0.65f));
        int level = s.Levels[i];
        StepButton(c, _minusR[i], false, level > 0, hot);
        StepButton(c, _plusR[i], true, level < Weapons.MaxLevel, hot);
        float px = _minusR[i].End.X + 22, pw = (_plusR[i].Position.X - 22 - px - 4 * 10) / 5f;
        for (int k = 0; k < 5; k++)
        {
            var pr = new Rect2(px + k * (pw + 10), cy - 9, pw, 18);
            c.DrawRect(pr, Ng.A(Ng.Cyan, 0.10f));
            Ng.Frame(c, pr, Ng.A(Ng.Cyan, 0.28f));
            float fill = Mathf.Clamp(_pip[i] - k, 0f, 1f);
            if (fill > 0.01f) Ng.GradH(c, new Rect2(pr.Position, new Vector2(pw * fill, 18)), new Color(0.93f, 0.60f, 0.20f), new Color(1f, 0.76f, 0.36f));
        }
        Ng.TR(c, Ng.Num, r.Position.X + 1160, cy, $"+{level * 20}%", 34, level > 0 ? Ng.Amber : Ng.Dim);
        string value = i switch { 0 => Ng.F(s.Rate, "0.##"), 1 => Ng.F(s.Damage, "0.#"), _ => Ng.Units(s.Impact) };
        Ng.TR(c, Ng.Num, r.End.X - 136, cy, value, 40, Ng.Text.Lerp(Ng.Amber, _statPulse[i]));
        Ng.T(c, Ng.Body, r.End.X - 122, cy + 2, i switch { 0 => "shots/s", 1 => "condition", _ => "units" }, 23, Ng.Dim);
    }

    private static void StepButton(CanvasItem c, Rect2 r, bool plus, bool enabled, float hot)
    {
        c.DrawRect(r, new Color(0.012f, 0.035f, 0.043f, 0.85f));
        Ng.Frame(c, r, Ng.A(Ng.Cyan.Lerp(Ng.Amber, hot), enabled ? 0.6f : 0.2f));
        var m = r.GetCenter();
        var col = Ng.A(Ng.Text.Lerp(Ng.Amber, hot), enabled ? 1f : 0.28f);
        Ng.Box(c, m.X - 12, m.Y - 2, 24, 4, col);
        if (plus) Ng.Box(c, m.X - 2, m.Y - 12, 4, 24, col);
    }

    private void AmmunitionRow(CanvasItem c, WeaponState s)
    {
        var r = _rowR[AmmoRow];
        float hot = Ng.Ease(_rowHot[AmmoRow]), cy = r.GetCenter().Y;
        Ng.Selectable(c, r, hot);
        Ng.T(c, Ng.Head, r.Position.X + 30 + 6 * hot, cy, "AMMUNITION", 34, Ng.Text.Lerp(Ng.Amber, hot * 0.65f));
        for (int i = 0; i < 3; i++)
        {
            var a = _ammoR[i];
            float on = Ng.Ease(_ammoHot[i]);
            c.DrawRect(a, new Color(0.012f, 0.035f, 0.043f, 0.85f));
            if (on > 0.01f) Ng.GradV(c, a, Ng.A(Ng.Amber, 0.34f * on), Ng.A(Ng.Amber, 0.16f * on));
            Ng.Frame(c, a, Ng.A(Ng.Cyan, 0.32f).Lerp(Ng.Amber, on), on > 0.5f ? 2 : 1);
            var col = Ng.Soft.Lerp(Colors.White, on);
            float tw = Ng.W(Ng.Body, AmmoNames[i], 30), ix = a.GetCenter().X - (tw + 44) / 2;
            RoundIcon(c, i, new Vector2(ix + 12, a.GetCenter().Y), Ng.Cyan.Lerp(Ng.Amber, on));
            Ng.T(c, Ng.Body, ix + 44, a.GetCenter().Y, AmmoNames[i], 30, col);
        }
    }

    private static void RoundIcon(CanvasItem c, int kind, Vector2 p, Color col)
    {
        if (kind == 0) c.DrawCircle(p, 8, col, true, -1, true);
        else if (kind == 1)
        {
            Ng.Box(c, p.X - 15, p.Y - 1.5f, 24, 3, col);
            c.DrawColoredPolygon(new[] { p + new Vector2(6, -8), p + new Vector2(17, 0), p + new Vector2(6, 8) }, col);
        }
        else
        {
            c.DrawCircle(p, 5, col, true, -1, true);
            for (int i = 0; i < 8; i++)
            {
                var v = Vector2.FromAngle(i * Mathf.Tau / 8f);
                c.DrawLine(p + v * 9, p + v * (i % 2 == 0 ? 15 : 12), col, 2, true);
            }
        }
    }

    private void Properties(CanvasItem c, WeaponState s)
    {
        float x = _rowR[0].Position.X, y = _rowR[AmmoRow].End.Y + 22, right = _rowR[0].End.X, split = x + 960, cy = y + 44;
        switch (s.Ammo)
        {
            case AmmoType.Normal:
                Fact(c, x, cy, "IMPACT", Ng.Units(s.Impact), "units");
                Note(c, x + 278, y + 20, "Stops at first contact with a subject or solid surface.", split - x - 300);
                break;
            case AmmoType.Piercing:
                Fact(c, x, cy, "INITIAL IMPACT", Ng.Units(s.Impact), "units");
                string passes = s.Passes == 1 ? "1 pass" : $"{s.Passes} passes";
                Ng.T(c, Ng.Head, x + 278, y + 20, $"{passes}, keeps 60% force per pass", 30, Ng.Text);
                float bx = x + 278, bw = Mathf.Min(54f, 640f / (s.Passes + 1));
                for (int i = 0; i <= s.Passes; i++)
                {
                    float f = Mathf.Pow(0.6f, i), h = Mathf.Max(2f, 34f * f);
                    Ng.Box(c, bx + i * bw, y + 82 - h, bw - 6, h, i < s.Passes ? Ng.A(Ng.Cyan, 0.35f + 0.5f * f) : Ng.A(Ng.Amber, 0.85f));
                }
                break;
            default:
                Fact(c, x, cy, "DIRECT IMPACT (5x)", Ng.Units(s.Impact * 5f), "units");
                Fact(c, x + 330, cy, "BLAST RADIUS", Ng.F(s.BlastRadius, "0.00"), "metres");
                Note(c, x + 600, y + 20, "Detonates on any contact. Cover blocks the blast.", split - x - 620);
                break;
        }
        Ng.Box(c, split, y + 2, 1, 84, Ng.A(Ng.Cyan, 0.25f));
        bool defeats = s.Def.Id == WeaponId.Magnum5000;
        var col = defeats ? Ng.Green : Ng.Amber;
        float ax = split + 34;
        for (int i = 0; i < 2; i++)
            c.DrawPolyline(new[] { new Vector2(ax, y + 26 + i * 16), new Vector2(ax + 20, y + 42 + i * 16), new Vector2(ax + 40, y + 26 + i * 16) }, col, 5, true);
        Ng.T(c, Ng.Caps, ax + 64, y + 20, defeats ? "DEFEATS THE ARMORED VEST" : "STOPPED BY THE ARMORED VEST", 24, col);
        string note = defeats ? "The only firearm that does." : "Only the 5000 Magnum defeats it.";
        Ng.T(c, Ng.Body, ax + 64, y + 60, note, Ng.Fit(Ng.Body, note, 26, right - ax - 64), Ng.Soft);
    }

    private static void Fact(CanvasItem c, float x, float cy, string label, string value, string unit)
    {
        Ng.T(c, Ng.Caps, x + 2, cy - 24, label, 22, Ng.Cyan);
        float w = Ng.T(c, Ng.Num, x, cy + 20, value, 46, Ng.Text);
        Ng.T(c, Ng.Body, x + w + 12, cy + 25, unit, 24, Ng.Soft);
    }

    private static void Note(CanvasItem c, float x, float cy, string text, float width)
    {
        var lines = Ng.Wrap(Ng.Body, text, 27, width);
        for (int i = 0; i < lines.Count; i++) Ng.T(c, Ng.Body, x, cy + i * 38, lines[i], 27, Ng.Soft);
    }

    private static void Action(CanvasItem c, Rect2 r, string label, string key, float hotRaw, bool primary)
    {
        float hot = Ng.Ease(hotRaw), cy = r.GetCenter().Y;
        Ng.Selectable(c, r, hot);
        if (primary) Ng.GradH(c, r, Ng.A(Ng.Amber, 0.20f), Ng.A(Ng.Amber, 0.07f));
        if (primary && hot < 0.99f) Ng.Frame(c, r, Ng.A(Ng.Amber, 0.45f));
        Ng.T(c, Ng.Head, r.Position.X + 36 + 6 * hot, cy, label, 38, primary ? Ng.Text.Lerp(Ng.Amber, 0.35f + 0.4f * hot) : Ng.Text.Lerp(Ng.Amber, hot * 0.65f));
        Ng.KeyCap(c, r.End.X - 74, cy, key, 25, primary ? Ng.Amber : Ng.Cyan.Lerp(Ng.Amber, hot));
    }
}
