using Godot;

namespace Nightglass;

/// <summary>Two-column reference of every control. Back or Esc returns to the area selector.</summary>
internal partial class ControlsScreen : UiScreen
{
    private static readonly (string Keys, string Text)[] Room =
    {
        ("MOUSE", "Look around and direct attacks"),
        ("W|A|S|D", "Move relative to the view"),
        ("HOLD SHIFT", "Sprint while moving"),
        ("HOLD CTRL", "Crouch; release to stand"),
        ("1|-|7", "Select a weapon"),
        ("LEFT CLICK", "Fire or slash; hold for automatic fire"),
        ("RIGHT CLICK", "Hold to aim through the sights; knife: stab"),
        ("R", "Reload the equipped firearm"),
        ("E", "Open the weapon shop near its counter"),
        ("V", "Cycle the type of the next walker group"),
        ("-|+", "Next group size, 1 to 40 (also = and number pad)"),
        ("Z", "Replace the current group with the next group"),
        ("F", "Emergency care, once per encounter"),
        ("F1", "Show or hide the live instruments"),
        ("HOLD SPACE", "Instruments open: subjects flex arms and legs"),
        ("HOLD G", "Instruments open: subjects curl their fingers"),
    };

    private static readonly (string Keys, string Text)[] Menus =
    {
        ("MOUSE|LEFT CLICK", "Highlight and select"),
        ("ARROWS|W A S D", "Navigate menus"),
        ("TAB", "Advance to the next item"),
        ("ENTER|SPACE", "Activate the highlighted choice"),
        ("1|2", "Selector: enter The Approach / Condition"),
        ("C", "Selector: open this page"),
        ("ESC", "Pause and resume; selector: highlight Quit"),
        ("F5", "Restart the current room"),
        ("F10", "Toggle display synchronization (VSync)"),
        ("F11", "Fullscreen or windowed"),
    };

    private static readonly (string Keys, string Text)[] Shop =
    {
        ("1|2|3|5|6|7", "Select a firearm"),
        ("UP / DOWN|W / S", "Select a stat or the ammunition row"),
        ("LEFT / RIGHT|A / D", "Adjust the stat or ammunition"),
        ("R", "Reset this gun to its defaults"),
        ("E", "Equip and return to play"),
        ("ESC", "Leave with the previous weapon; edits stay"),
    };

    protected override void OnSetup() => Add("back", 0, 0, Back);

    private void Back()
    {
        Host.UiSfx(UiSound.Back);
        Ui.CloseControls();
    }

    protected override void Arrange() => Items[0].R = new Rect2(Org.X + 160, Org.Y + 1262, 420, 86);

    public override bool OnKey(Key key, bool echo, bool shift)
    {
        if (key is Key.Escape or Key.Backspace) { if (!echo) Back(); return true; }
        return base.OnKey(key, echo, shift);
    }

    public override void Tick(float dt)
    {
        base.Tick(dt);
        Position = new Vector2(0, (1f - Ng.Ease(Fade)) * 14f);
    }

    public override void _Draw()
    {
        float x = Org.X + 160, y = Org.Y;
        Ng.T(this, Ng.Head, x, y + 118, "CONTROLS", 88, Ng.Text);
        Ng.Box(this, x, y + 184, 92, 3, Ng.Amber);
        Ng.GradH(this, new Rect2(x + 100, y + 185, 2140, 1), Ng.A(Ng.Cyan, 0.45f), Ng.A(Ng.Cyan, 0.03f));
        Ng.TR(this, Ng.Caps, x + 2240, y + 126, "NIGHTGLASS", 26, Ng.A(Ng.Cyan, 0.7f));

        Table("IN THE ROOM", Room, x, y + 222, 1090, 392);
        float below = Table("MENUS AND DISPLAY", Menus, x + 1150, y + 222, 1090, 392);
        Table("WEAPON SHOP", Shop, x + 1150, below + 22, 1090, 392);

        var it = Items[0];
        float hot = Ng.Ease(it.Hot), cy = it.R.GetCenter().Y;
        Ng.Selectable(this, it.R, hot);
        Ng.T(this, Ng.Head, it.R.Position.X + 40 + 8 * hot, cy, "BACK", 38, Ng.Text.Lerp(Ng.Amber, hot * 0.65f));
        Ng.KeyCap(this, it.R.End.X - 96, cy, "ESC", 24, Ng.Cyan.Lerp(Ng.Amber, hot));
        Ng.T(this, Ng.Body, x + 460, cy, "Number keys change meaning with the screen: areas in the selector, weapons in a room, firearms in the shop.", 25, Ng.Dim);
    }

    private float Table(string title, (string Keys, string Text)[] rows, float x, float y, float w, float keyWidth)
    {
        const float Row = 54, Head = 56;
        var r = new Rect2(x, y, w, Head + rows.Length * Row + 10);
        Ng.Glass(this, r);
        Ng.T(this, Ng.Caps, x + 28, y + Head / 2 + 2, title, 26, Ng.Cyan);
        for (int i = 0; i < rows.Length; i++)
        {
            float ry = y + Head + i * Row, cy = ry + Row / 2;
            if (i % 2 == 0) Ng.GradH(this, new Rect2(x + 2, ry, w - 4, Row), new Color(0.4f, 0.8f, 0.88f, 0.055f), new Color(0.4f, 0.8f, 0.88f, 0.015f));
            Ng.Box(this, x + 28, ry, w - 56, 1, Ng.A(Ng.Cyan, 0.09f));
            float kx = x + 28;
            foreach (string k in rows[i].Keys.Split('|'))
            {
                if (k == "-" && rows[i].Keys.Length == 5) { Ng.Box(this, kx + 2, cy - 1, 14, 2, Ng.Dim); kx += 24; continue; }
                kx += Ng.KeyCap(this, kx, cy, k, 22, Ng.Cyan, 0.95f) + 8;
            }
            Ng.T(this, Ng.Body, x + keyWidth, cy, rows[i].Text, 28, Ng.Text);
        }
        return r.End.Y;
    }
}
