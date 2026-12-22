using System;
using Godot;

namespace Nightglass;

/// <summary>Pause menu over the dimmed scene, with walker replacement controls in The Approach.</summary>
internal partial class PauseScreen : UiScreen
{
    private const float PanelW = 700;
    private static readonly string[] Labels = { "RESUME", "RESTART ROOM", "ROOM SELECT", "QUIT GAME" };
    private static readonly string[] Keys = { "ESC", "F5", null, null };

    private bool _approach;
    private float _typePulse, _countPulse;

    public void Configure(bool approach)
    {
        _approach = approach;
        Items.Clear();
        Add("resume", 0, 0, Resume);
        Add("restart", 1, 0, () => { Host.UiSfx(UiSound.Select); Host.RestartRoom(); });
        Add("rooms", 2, 0, () => { Host.UiSfx(UiSound.Select); Host.RoomSelect(); });
        Add("quit", 3, 0, () => { Host.UiSfx(UiSound.Select); Host.QuitGame(); });
        if (approach)
        {
            Add("type", 4, 0, CycleType);
            Add("minus", 5, 0, () => Count(-1));
            Add("plus", 5, 1, () => Count(1));
            Add("spawn", 6, 0, Spawn);
        }
        Focus = 0;
    }

    private void Resume() { Host.UiSfx(UiSound.Back); Host.Resume(); }
    private void Spawn() { Host.UiSfx(UiSound.Select); Host.SpawnGroup(); }

    private void CycleType()
    {
        Host.CycleGroupKind();
        Host.UiSfx(UiSound.Adjust);
        _typePulse = 1f;
    }

    private void Count(int d)
    {
        int next = Host.Hud.GroupCount + d;
        if (next is < 1 or > 40) { Host.UiSfx(UiSound.Denied); return; }
        Host.ChangeGroupCount(d);
        Host.UiSfx(UiSound.Adjust);
        _countPulse = 1f;
    }

    protected override void Arrange()
    {
        float x = Org.X + 160, y = Org.Y + (_approach ? 300 : 420);
        for (int i = 0; i < 4; i++) Items[i].R = new Rect2(x, y + i * 92, PanelW, 82);
        if (!_approach) return;
        y += 4 * 92 + 92;
        Items[4].R = new Rect2(x, y, PanelW, 82);
        Items[5].R = new Rect2(x + PanelW - 372, y + 92, 104, 82);
        Items[6].R = new Rect2(x + PanelW - 104, y + 92, 104, 82);
        Items[7].R = new Rect2(x, y + 184, PanelW, 82);
    }

    public override bool OnKey(Key key, bool echo, bool shift)
    {
        switch (key)
        {
            case Key.Escape: if (!echo) Resume(); return true;
            case Key.V when _approach: if (!echo) CycleType(); return true;
            case Key.Z when _approach: if (!echo) Spawn(); return true;
            case Key.Minus or Key.KpSubtract when _approach: Count(-1); return true;
            case Key.Equal or Key.Plus or Key.KpAdd when _approach: Count(1); return true;
            case Key.Right or Key.D when Items[Focus].Id == "type": if (!echo) CycleType(); return true;
            case Key.Left or Key.A when Items[Focus].Id == "type": return true;
        }
        return base.OnKey(key, echo, shift);
    }

    public override void Tick(float dt)
    {
        base.Tick(dt);
        _typePulse = Ng.Toward(_typePulse, 0f, dt * 9f);
        _countPulse = Ng.Toward(_countPulse, 0f, dt * 9f);
        Position = new Vector2((Ng.Ease(Fade) - 1f) * 26f, 0);
    }

    public override void _Draw()
    {
        var hud = Host.Hud;
        float x = Org.X + 160, top = Items[0].R.Position.Y;
        Ng.GradH(this, new Rect2(0, 0, x + PanelW + 60, Canvas.Y), Ng.A(Ng.Ink, 0.62f), Ng.A(Ng.Ink, 0.30f));
        Ng.GradH(this, new Rect2(x + PanelW + 60, 0, 420, Canvas.Y), Ng.A(Ng.Ink, 0.30f), Ng.A(Ng.Ink, 0f));

        string room = string.IsNullOrEmpty(hud.RoomName) ? "ENCOUNTER" : hud.RoomName.ToUpperInvariant();
        Ng.T(this, Ng.Caps, x + 2, top - 168, room, 28, Ng.Cyan);
        Ng.T(this, Ng.Title, x - 3, top - 98, "PAUSED", 104, Ng.Text);
        Ng.Box(this, x, top - 30, 92, 3, Ng.Amber);
        Ng.GradH(this, new Rect2(x + 100, top - 29, PanelW - 100, 1), Ng.A(Ng.Cyan, 0.45f), Ng.A(Ng.Cyan, 0.05f));

        for (int i = 0; i < 4; i++) Button(Items[i], Labels[i], Keys[i]);
        if (!_approach) return;

        float sy = Items[4].R.Position.Y - 44;
        float hw = Ng.T(this, Ng.Caps, x + 2, sy, "WALKER REPLACEMENT", 26, Ng.Cyan);
        Ng.GradH(this, new Rect2(x + hw + 24, sy, PanelW - hw - 24, 1), Ng.A(Ng.Cyan, 0.45f), Ng.A(Ng.Cyan, 0.05f));

        // Walker type: <kind>
        var it = Items[4];
        float hot = Ng.Ease(it.Hot), cy = it.R.GetCenter().Y;
        Ng.Selectable(this, it.R, hot);
        Ng.T(this, Ng.Body, x + 40 + 8 * hot, cy, "Walker type:", 34, Ng.Text);
        Ng.KeyCap(this, it.R.End.X - 78, cy, "V", 24, Ng.Cyan.Lerp(Ng.Amber, hot));
        Ng.T(this, Ng.Head, x + 250 + 8 * hot, cy, hud.Group.ToString(), 40, Ng.Amber.Lerp(Colors.White, _typePulse * 0.8f));
        for (int k = 0; k < 5; k++)
            Ng.Box(this, it.R.End.X - 218 + k * 22, cy - 3, 16, 6, k == (int)hud.Group ? Ng.Amber : Ng.A(Ng.Cyan, 0.24f));

        // count: -  n  +
        var minus = Items[5]; var plus = Items[6];
        cy = minus.R.GetCenter().Y;
        Ng.T(this, Ng.Body, x + 40, cy, "Group size:", 34, Ng.Text);
        Step(minus, false, hud.GroupCount > 1);
        Step(plus, true, hud.GroupCount < 40);
        float mid = (minus.R.End.X + plus.R.Position.X) / 2f;
        Ng.TC(this, Ng.Num, mid, cy, Math.Clamp(hud.GroupCount, 1, 40).ToString(), 54, Ng.Text.Lerp(Ng.Amber, _countPulse));

        Button(Items[7], "SPAWN", "Z");
        Ng.T(this, Ng.Body, x + 2, Items[7].R.End.Y + 40, "Replaces every walker and resumes play. Your position,", 25, Ng.Soft);
        Ng.T(this, Ng.Body, x + 2, Items[7].R.End.Y + 74, "condition and ammunition stay as they are.", 25, Ng.Soft);
    }

    private void Button(UiItem it, string label, string key)
    {
        float hot = Ng.Ease(it.Hot), cy = it.R.GetCenter().Y;
        Ng.Selectable(this, it.R, hot);
        Ng.T(this, Ng.Head, it.R.Position.X + 40 + 8 * hot, cy, label, 38, Ng.Text.Lerp(Ng.Amber, hot * 0.65f));
        if (key == null) return;
        float w = Mathf.Max(39, Ng.W(Ng.Caps, key, 24) + 23);
        Ng.KeyCap(this, it.R.End.X - 39 - w, cy, key, 24, Ng.Cyan.Lerp(Ng.Amber, hot));
    }

    private void Step(UiItem it, bool plus, bool enabled)
    {
        float hot = Ng.Ease(it.Hot);
        Ng.Selectable(this, it.R, hot, 0);
        var c = it.R.GetCenter();
        var col = Ng.A(Ng.Text.Lerp(Ng.Amber, hot), enabled ? 1f : 0.3f);
        Ng.Box(this, c.X - 13, c.Y - 2, 26, 4, col);
        if (plus) Ng.Box(this, c.X - 2, c.Y - 13, 4, 26, col);
    }
}
