using System;
using System.Collections.Generic;
using Godot;

namespace Nightglass;

/// <summary>Live instruments: player and subject readings on the left, the walker list on the right.</summary>
internal partial class InstrumentsView : Control
{
    private const float Interval = 1f / 15f;
    public GameUi Ui;
    private UiSurface _left, _right;
    private float _alpha, _wait;
    private bool _rightNext, _settle;
    private Vector2 _canvas = new(2560, 1440);

    public InstrumentsView()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    public override void _Ready()
    {
        AddChild(_left = new UiSurface { Paint = PaintLeft });
        AddChild(_right = new UiSurface { Paint = PaintRight });
        _left.SetAnchorsPreset(LayoutPreset.FullRect);
        _right.SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public void Tick(HudData h, float dt, bool playView)
    {
        _alpha = Mathf.MoveToward(_alpha, h.Instruments && playView ? 1f : 0f, dt * 8f);
        bool show = _alpha > 0f && playView;
        if (Visible != show)
        {
            Visible = show;
            _wait = 0f;
            _left.QueueRedraw();
            _right.QueueRedraw();
        }
        if (!show) return;
        _canvas = GetViewport().GetVisibleRect().Size;
        Modulate = new Color(1, 1, 1, Ng.Ease(_alpha));
        _left.Position = new Vector2((Ng.Ease(_alpha) - 1f) * 24f, 0);
        _right.Position = new Vector2((1f - Ng.Ease(_alpha)) * 24f, 0);
        // Both sides refresh at 15 Hz, on alternating frames to spread the cost.
        if (_settle) { _settle = false; _left.QueueRedraw(); }
        _wait -= dt;
        if (_wait > 0f) return;
        _wait = Interval / 2f;
        (_rightNext ? _right : _left).QueueRedraw();
        _rightNext = !_rightNext;
    }

    // ---- left column -------------------------------------------------------------------------

    private const float LX = 36, LW = 540, Pad = 22, Row = 33;
    private CanvasItem _c;
    private float _y;

    private void PaintLeft(CanvasItem c)
    {
        if (Ui?.Host == null) return;
        _c = c;
        var h = Ui.Host.Hud;
        Player(h);
        _y += 14;
        Subject(h.Subject);
        _y += 14;
        RoomPanel(h);
    }

    private void Header(float x, float y, float w, float height, string title, string right, Color rightCol)
    {
        Ng.Glass(_c, new Rect2(x, y, w, height), 0.90f);
        Ng.T(_c, Ng.Caps, x + Pad, y + 26, title, 22, Ng.Cyan);
        if (!string.IsNullOrEmpty(right)) Ng.TR(_c, Ng.Caps, x + w - Pad, y + 26, right, 21, rightCol);
        Ng.GradH(_c, new Rect2(x + Pad, y + 46, w - 2 * Pad, 1), Ng.A(Ng.Cyan, 0.40f), Ng.A(Ng.Cyan, 0.06f));
    }

    private void Line(string label, string value, Color col)
    {
        float cy = _y + Row / 2;
        Ng.T(_c, Ng.Body, LX + Pad, cy, label, 22, Ng.Soft);
        float room = LW - 2 * Pad - Ng.W(Ng.Body, label, 22) - 16;
        Ng.TR(_c, Ng.Num, LX + LW - Pad, cy, value, Ng.Fit(Ng.Num, value, 24, room), col);
        _y += Row;
    }

    /// <summary>Label with a value that may need a second line.</summary>
    private void LongLine(string label, string value, Color col)
    {
        value = string.IsNullOrEmpty(value) ? "None" : value;
        const float Split = 158;
        float width = LW - 2 * Pad - Split;
        Ng.T(_c, Ng.Body, LX + Pad, _y + Row / 2, label, 22, Ng.Soft);
        if (Ng.W(Ng.Num, value, 23) <= width)
        {
            Ng.TR(_c, Ng.Num, LX + LW - Pad, _y + Row / 2, value, 23, col);
            _y += Row;
            return;
        }
        var lines = Ng.Wrap(Ng.Num, value, 21, width);
        if (lines.Count > 2)
        {
            string rest = string.Join(" ", lines.GetRange(1, lines.Count - 1));
            while (rest.Length > 1 && Ng.W(Ng.Num, rest + "...", 21) > width) rest = rest[..^1];
            lines = new List<string> { lines[0], rest + "..." };
        }
        for (int i = 0; i < lines.Count; i++)
            Ng.TR(_c, Ng.Num, LX + LW - Pad, _y + Row / 2 + i * 26, lines[i], 21, col);
        _y += Row + 26;
    }

    private void Meter(string label, float v, Color col, string text = null, float marker = -1f)
    {
        float cy = _y + Row / 2;
        Ng.T(_c, Ng.Body, LX + Pad, cy, label, 22, Ng.Soft);
        Ng.Bar(_c, new Rect2(LX + Pad + 158, cy - 5, LW - 2 * Pad - 158 - 78, 10), v, col, marker);
        Ng.TR(_c, Ng.Num, LX + LW - Pad, cy, text ?? Ng.Pct(v), 23, Ng.Text);
        _y += Row;
    }

    private void Cells(params (string Label, string Value, Color Col)[] cells)
    {
        float w = (LW - 2 * Pad) / cells.Length;
        for (int i = 0; i < cells.Length; i++)
        {
            float x = LX + Pad + i * w;
            if (i > 0) Ng.Box(_c, x - 10, _y + 8, 1, 40, Ng.A(Ng.Cyan, 0.18f));
            Ng.T(_c, Ng.Caps, x, _y + 15, cells[i].Label, 19, Ng.Dim.Lerp(Ng.Soft, 0.6f));
            Ng.T(_c, Ng.Num, x, _y + 41, cells[i].Value, Ng.Fit(Ng.Num, cells[i].Value, 27, w - 14), cells[i].Col);
        }
        _y += 60;
    }

    private void Pair(string a, string va, string b, string vb)
    {
        float half = (LW - 2 * Pad - 22) / 2f, cy = _y + Row / 2, x = LX + Pad;
        Ng.T(_c, Ng.Body, x, cy, a, 22, Ng.Soft);
        Ng.TR(_c, Ng.Num, x + half, cy, va, 24, Ng.Text);
        Ng.T(_c, Ng.Body, x + half + 22, cy, b, 22, Ng.Soft);
        Ng.TR(_c, Ng.Num, LX + LW - Pad, cy, vb, 24, Ng.Text);
        _y += Row;
    }

    private void Rule()
    {
        _y += 5;
        Ng.Box(_c, LX + Pad, _y, LW - 2 * Pad, 1, Ng.A(Ng.Cyan, 0.13f));
        _y += 5;
    }

    private float _playerH = 300, _subjectH = 700;

    private void Player(HudData h)
    {
        const float Top = 36;
        Header(LX, Top, LW, _playerH, "PLAYER", null, Ng.Text);
        _y = Top + 54;
        float v = Mathf.Clamp(h.Condition / 100f, 0f, 1f);
        Meter("Condition", v, Ng.Health(v), Ng.F(h.Condition, "0.0"));
        Line("Loss per second", Ng.F(h.Loss, "0.000"), h.Loss > 0.0005f ? Ng.Red : Ng.Text);
        Line("Care active", h.CareUsed ? "Yes" : "No", h.CareUsed ? Ng.Green : Ng.Text);
        bool free = string.IsNullOrEmpty(h.Restrictions) || h.Restrictions == "None";
        LongLine("Restrictions", h.Restrictions, free ? Ng.Text : Ng.Amber);
        Weapon(h.WeaponDetail);
        Close(Top, ref _playerH);
    }

    /// <summary>Panels are drawn before their text, so a changed height asks for one more pass.</summary>
    private void Close(float top, ref float height)
    {
        _y += 10;
        if (Mathf.Abs(_y - top - height) > 0.5f) _settle = true;
        height = _y - top;
    }

    /// <summary>Item name on the first row; the parts after wide gaps or line breaks share the second.</summary>
    private void Weapon(string detail)
    {
        string[] parts = (detail ?? "").Split(new[] { "  ", "\n" }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2) { LongLine("Weapon", detail, Ng.Text); return; }
        Line("Weapon", parts[0], Ng.Text);
        float x = LX + LW - Pad, cy = _y + Row / 2 - 3;
        for (int i = parts.Length - 1; i >= 1; i--)
        {
            Ng.TR(_c, Ng.Num, x, cy, parts[i], 22, Ng.Soft.Lerp(Ng.Text, 0.5f));
            x -= Ng.W(Ng.Num, parts[i], 22) + 15;
            if (i > 1) Ng.Box(_c, x, cy - 9, 1, 18, Ng.A(Ng.Cyan, 0.45f));
            x -= 14;
        }
        _y += Row;
    }

    private void Subject(SubjectReadout s)
    {
        float top = _y;
        if (s == null)
        {
            Header(LX, top, LW, 96, "SUBJECT", "NONE SELECTED", Ng.Dim);
            Ng.T(_c, Ng.Body, LX + Pad, top + 70, "Contact with a subject selects it.", 22, Ng.Soft);
            _y = top + 96;
            return;
        }
        Header(LX, top, LW, _subjectH, $"SUBJECT {s.Number:00}", Ng.TypeName(s.Type).ToUpperInvariant(), TypeColor(s.Type));
        Ng.DrawArrow(_c, LX + 6, top + 26, Ng.Amber);
        _y = top + 54;
        LongLine("Fractures", s.Fractures, string.IsNullOrEmpty(s.Fractures) || s.Fractures == "None" ? Ng.Text : Ng.Amber);
        Cells(("BODIES", $"{s.BodiesLeft} / {s.BodiesTotal}", s.BodiesLeft < s.BodiesTotal ? Ng.Amber : Ng.Text),
              ("SEPARATIONS", s.Separations.ToString(), s.Separations > 0 ? Ng.Red : Ng.Text),
              ("FEET", s.Feet.ToString(), s.Feet >= 2 ? Ng.Text : s.Feet == 1 ? Ng.Amber : Ng.Red));
        Rule();

        // failed muscles n/12
        float cy = _y + Row / 2;
        Ng.T(_c, Ng.Body, LX + Pad, cy, "Failed muscles", 22, Ng.Soft);
        for (int i = 0; i < 12; i++)
            Ng.Box(_c, LX + Pad + 158 + i * 12, cy - 7, 9, 14, i < s.FailedMuscles ? Ng.Red : new Color(0.35f, 0.62f, 0.68f, 0.22f));
        Ng.TR(_c, Ng.Num, LX + LW - Pad, cy, $"{s.FailedMuscles} / 12", 24, s.FailedMuscles > 0 ? Ng.Red : Ng.Text);
        Ng.TR(_c, Ng.Body, LX + LW - Pad - 72, cy, "limit 32.5%", 20, Ng.Dim.Lerp(Ng.Soft, 0.5f));
        _y += Row;
        bool any = !string.IsNullOrEmpty(s.MuscleName);
        cy = _y + Row / 2;
        Ng.T(_c, Ng.Body, LX + Pad, cy, "Muscle", 22, Ng.Soft);
        if (any)
        {
            string on = s.MuscleOn ? "ON" : "OFF";
            var col = s.MuscleOn ? Ng.Green : Ng.Red;
            var tag = new Rect2(LX + LW - Pad - 56, cy - 13, 56, 26);
            _c.DrawRect(tag, Ng.A(col, 0.16f));
            Ng.Frame(_c, tag, Ng.A(col, 0.7f));
            Ng.TC(_c, Ng.Caps, tag.GetCenter().X, cy, on, 19, col);
            Ng.T(_c, Ng.Num, LX + Pad + 158, cy, s.MuscleName, Ng.Fit(Ng.Num, s.MuscleName, 23, LW - 2 * Pad - 158 - 70), Ng.Text);
        }
        else Ng.TR(_c, Ng.Num, LX + LW - Pad, cy, "None affected", 23, Ng.Dim);
        _y += Row;
        Meter("Slice", any ? s.MuscleSlice : 0f, s.MuscleSlice >= 0.325f ? Ng.Red : Ng.Amber, Ng.F((any ? s.MuscleSlice : 0f) * 100f, "0.0") + "%", 0.325f);
        Meter("Peak", any ? s.MusclePeak : 0f, s.MusclePeak >= 0.325f ? Ng.Red : Ng.Amber, Ng.F((any ? s.MusclePeak : 0f) * 100f, "0.0") + "%", 0.325f);
        Rule();

        // commands
        cy = _y + Row / 2;
        Command(LX + Pad, cy, "SPACE", "Flex", s.FlexActive);
        Command(LX + Pad + 172, cy, "G", "Curl", s.CurlActive);
        float bx = LX + LW - Pad - 172;
        Side(bx, cy, "L", s.CurlLeft);
        Side(bx + 90, cy, "R", s.CurlRight);
        _y += Row + 3;
        Rule();

        Pair("Hits", s.Hits.ToString(), "Fragments", s.Fragments.ToString());
        Cells(("FRAME", Ng.Pct(s.Frame), s.Frame > 0.6f ? Ng.Text : s.Frame > 0.3f ? Ng.Amber : Ng.Red),
              ("FLEX", Ng.F(s.FlexMm, "0.0") + " mm", Ng.Text), ("IMPULSE", Ng.Units(MathF.Round(s.Impulse, 1)), Ng.Text));
        Rule();

        Organ("Heart", s.Heart, "Brain", s.Brain);
        Organ("Left lung", s.LungL, "Right lung", s.LungR);
        Organ("Liver", s.Liver, "Stamina", s.Stamina);
        Line("Internal travel", Ng.F(s.TravelMm, "0.0") + " mm", Ng.Text);
        Meter("Compression", s.Compression, s.Compression > 0.5f ? Ng.Red : s.Compression > 0.2f ? Ng.Amber : Ng.Cyan);
        Close(top, ref _subjectH);
    }

    private void Command(float x, float cy, string key, string label, bool active)
    {
        x += Ng.KeyCap(_c, x, cy, key, 17, active ? Ng.Amber : Ng.Cyan, active ? 1f : 0.8f) + 8;
        x += Ng.T(_c, Ng.Body, x, cy, label, 22, active ? Ng.Amber : Ng.Soft) + 8;
        if (active) _c.DrawCircle(new Vector2(x + 4, cy), 4, Ng.Amber, true, -1, true);
    }

    private void Side(float x, float cy, string label, float v)
    {
        Ng.T(_c, Ng.Caps, x, cy, label, 19, Ng.Soft);
        Ng.Bar(_c, new Rect2(x + 18, cy + 9, 62, 4), v, Ng.Cyan);
        Ng.TR(_c, Ng.Num, x + 80, cy - 3, Ng.Pct(v), 20, Ng.Text);
    }

    private void Organ(string a, float va, string b, float vb)
    {
        float half = (LW - 2 * Pad - 22) / 2f;
        for (int i = 0; i < 2; i++)
        {
            float x = LX + Pad + i * (half + 22), cy = _y + Row / 2, v = i == 0 ? va : vb;
            Ng.T(_c, Ng.Body, x, cy, i == 0 ? a : b, 21, Ng.Soft);
            Ng.Bar(_c, new Rect2(x + 98, cy - 4, half - 98 - 54, 8), v, Ng.Health(v));
            Ng.TR(_c, Ng.Num, x + half, cy, Ng.Pct(v), 21, v > 0.28f ? Ng.Text : Ng.Red);
        }
        _y += Row;
    }

    private void RoomPanel(HudData h)
    {
        float top = _y;
        Header(LX, top, LW, 130, "ROOM", null, Ng.Text);
        _y = top + 54;
        Line("Fluid", $"{h.BloodMoving:#,0} moving / {h.BloodSettled:#,0} settled", Ng.Text);
        Line("Display", $"{h.Resolution.X} x {h.Resolution.Y}, VSync {(h.VSync ? "on" : "off")}", Ng.Text);
        _y = top + 130;
    }

    // ---- walker list -------------------------------------------------------------------------

    private void PaintRight(CanvasItem c)
    {
        if (Ui?.Host == null) return;
        _c = c;
        var h = Ui.Host.Hud;
        const float W = 700;
        int n = h.Walkers.Count;
        float x = _canvas.X - 36 - W, top = h.ShowGroup ? 204 : 36;
        const float HeadH = 84;
        // Every walker stays visible: rows tighten from 38 px down to about 26 px for a group of forty.
        float room = _canvas.Y - 72 - top - HeadH - 10;
        float row = Mathf.Clamp(n == 0 ? 38 : Mathf.Floor(room / n), 24, 38);
        int fit = Math.Max(1, (int)(room / row)), first = n <= fit ? 0 : Math.Clamp(h.SelectedWalker - fit / 2, 0, n - fit);
        int rows = Math.Min(n, fit);
        int up = 0;
        foreach (var w in h.Walkers) if (w.Status is not (WalkerStatus.Dead or WalkerStatus.Incapacitated)) up++;
        Header(x, top, W, HeadH + Math.Max(1, rows) * row + 10, "WALKERS", n == 0 ? "NONE" : $"{up} ACTIVE / {n}", Ng.Soft);
        float hy = top + 65;
        var dim = Ng.Dim.Lerp(Ng.Soft, 0.45f);
        Ng.T(c, Ng.Caps, x + 34, hy, "NO", 19, dim);
        Ng.T(c, Ng.Caps, x + 78, hy, "TYPE", 19, dim);
        Ng.T(c, Ng.Caps, x + 188, hy, "ACTIVITY", 19, dim);
        Ng.T(c, Ng.Caps, x + 326, hy, "CONDITION", 19, dim);
        Ng.TR(c, Ng.Caps, x + 618, hy, "KO", 19, dim);
        Ng.TR(c, Ng.Caps, x + W - 18, hy, "EXITS", 19, dim);

        int size = row >= 32 ? 22 : 20;
        for (int k = 0; k < rows; k++)
        {
            int i = first + k;
            var w = h.Walkers[i];
            float y = top + HeadH + k * row, cy = y + row / 2;
            bool sel = i == h.SelectedWalker, gone = w.Status is WalkerStatus.Dead or WalkerStatus.Incapacitated;
            if (sel)
            {
                Ng.GradH(c, new Rect2(x + 2, y, W - 4, row), Ng.A(Ng.Amber, 0.26f), Ng.A(Ng.Amber, 0.04f));
                Ng.DrawArrow(c, x + 10, cy, Ng.Amber);
            }
            else if (k % 2 == 1) Ng.Box(c, x + 2, y, W - 4, row, new Color(0.4f, 0.8f, 0.88f, 0.035f));
            float a = gone ? 0.50f : 1f;
            Ng.T(c, Ng.Num, x + 34, cy, w.Number.ToString("00"), size, Ng.A(sel ? Ng.Amber : Ng.Text, a));
            Ng.T(c, Ng.Body, x + 78, cy, Ng.TypeName(w.Type), size, Ng.A(TypeColor(w.Type), a));
            Ng.T(c, Ng.Body, x + 188, cy, Ng.StatusName(w.Status), size, Ng.A(StatusColor(w.Status), gone ? 0.75f : 1f));
            float v = w.MaxCondition > 0 ? w.Condition / w.MaxCondition : 0f;
            Ng.Bar(c, new Rect2(x + 326, cy - 4, 120, 8), v, Ng.A(Ng.Health(v), a));
            Ng.TR(c, Ng.Num, x + 552, cy, $"{Mathf.CeilToInt(Mathf.Max(0, w.Condition))} / {Mathf.RoundToInt(w.MaxCondition)}", size, Ng.A(Ng.Text, a));
            if (w.KnockoutLeft > 0f) Ng.TR(c, Ng.Num, x + 618, cy, Ng.F(w.KnockoutLeft, "0.0") + "s", size, Ng.Amber);
            Ng.TR(c, Ng.Num, x + W - 18, cy, w.ProjectileExits > 0 ? w.ProjectileExits.ToString() : "-", size, w.ProjectileExits > 0 ? Ng.Text : Ng.A(Ng.Dim, 0.7f));
        }
        if (n == 0) Ng.T(c, Ng.Body, x + 34, top + HeadH + 18, "No walkers in the room.", 22, Ng.Soft);
        if (n > rows) Ng.TR(c, Ng.Body, x + W - 130, top + 26, $"{first + 1}-{first + rows}", 20, Ng.Dim);
    }

    private static Color TypeColor(WalkerType t) => t switch
    {
        WalkerType.Armored => new Color(0.95f, 0.88f, 0.42f),
        WalkerType.Giant => new Color(0.98f, 0.74f, 0.36f),
        WalkerType.Runner => new Color(1.0f, 0.53f, 0.47f),
        _ => new Color(0.70f, 0.83f, 0.72f),
    };

    private static Color StatusColor(WalkerStatus s) => s switch
    {
        WalkerStatus.Attacking => Ng.Red,
        WalkerStatus.Approaching => Ng.Text,
        WalkerStatus.KnockedOut => Ng.Amber,
        WalkerStatus.Down or WalkerStatus.GettingUp => Ng.Cyan,
        WalkerStatus.Standing => Ng.Soft,
        _ => Ng.Dim,
    };
}
