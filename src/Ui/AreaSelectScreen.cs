using System.Collections.Generic;
using Godot;

namespace Nightglass;

/// <summary>"Testing grounds": two illustrated area cards above the Controls and Quit buttons.</summary>
internal partial class AreaSelectScreen : UiScreen
{
    private static readonly string[] Names = { "THE APPROACH", "CONDITION" };
    private static readonly string[] Tags = { "HOSTILE GROUP", "PASSIVE SUBJECT" };
    private static readonly string[] Tags2 = { "WEAPON SHOP", "MOVING HAZARDS" };
    private static readonly string[] Texts =
    {
        "Walkers close in from three shutters the moment you arrive. Keep moving, use the cover and set up your guns at the counter.",
        "One unarmed subject between three marked lanes. Study every hit up close, or let the moving pads test your stride and your grip.",
    };

    private readonly Control[] _clip = new Control[2];
    private readonly CardArt[] _art = new CardArt[2];
    private readonly List<string>[] _lines = new List<string>[2];
    private UiSurface _front;

    public AreaSelectScreen() { WrapRows = false; }

    protected override void OnSetup()
    {
        for (int i = 0; i < 2; i++)
        {
            _clip[i] = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
            _art[i] = new CardArt { Kind = i, MouseFilter = MouseFilterEnum.Ignore };
            _clip[i].AddChild(_art[i]);
            AddChild(_clip[i]);
        }
        _front = new UiSurface { Paint = PaintCards };
        AddChild(_front);
        _front.SetAnchorsPreset(LayoutPreset.FullRect);
        Add("approach", 0, 0, () => Enter(AreaId.Approach));
        Add("condition", 0, 1, () => Enter(AreaId.Condition));
        Add("controls", 1, 0, () => { Host.UiSfx(UiSound.Select); Ui.OpenControls(); });
        Add("quit", 1, 1, () => { Host.UiSfx(UiSound.Select); Host.QuitGame(); });
    }

    private void Enter(AreaId a)
    {
        Focus = (int)a;
        Host.UiSfx(UiSound.Select);
        Host.EnterArea(a);
    }

    protected override void Arrange()
    {
        for (int i = 0; i < 2; i++)
        {
            float x = Org.X + 160 + i * 1160;
            Items[i].R = new Rect2(x, Org.Y + 310, 1080, 790);
            Items[2 + i].R = new Rect2(x, Org.Y + 1140, 1080, 92);
        }
    }

    public override bool OnKey(Key key, bool echo, bool shift)
    {
        switch (key)
        {
            case Key.Key1 or Key.Kp1: if (!echo) Enter(AreaId.Approach); return true;
            case Key.Key2 or Key.Kp2: if (!echo) Enter(AreaId.Condition); return true;
            case Key.C: if (!echo) { Host.UiSfx(UiSound.Select); Ui.OpenControls(); } return true;
            case Key.Escape: if (!echo) SetFocus(3); return true;
        }
        return base.OnKey(key, echo, shift);
    }

    public override void Tick(float dt)
    {
        base.Tick(dt);
        float rise = (1f - Ng.Ease(Fade)) * 14f;
        Position = new Vector2(0, rise);
        for (int i = 0; i < 2; i++)
        {
            var r = Items[i].R;
            float hot = Ng.Ease(Items[i].Hot);
            _clip[i].Position = r.Position;
            _clip[i].Size = r.Size;
            var tex = i == 0 ? Ui.CardApproach : Ui.CardCondition;
            var a = _art[i];
            var artSize = new Vector2(r.Size.X, 675);
            if (a.Tex != tex || a.Size != artSize) { a.Tex = tex; a.Size = artSize; a.QueueRedraw(); }
            a.PivotOffset = artSize * new Vector2(0.5f, 0.45f);
            a.Scale = Vector2.One * (1f + 0.035f * hot);
            float lum = Mathf.Lerp(0.62f, 1f, hot);
            a.Modulate = new Color(lum * Mathf.Lerp(0.88f, 1f, hot), lum, lum * Mathf.Lerp(1.04f, 1f, hot));
        }
        _front.QueueRedraw();
    }

    public override void _Draw()
    {
        float x = Org.X + 160, y = Org.Y;
        // wordmark
        float w = Ng.T(this, Ng.Title, x - 4, y + 140, "NIGHTGLASS", 116, Ng.Text);
        Ng.Box(this, x, y + 226, 92, 3, Ng.Amber);
        Ng.GradH(this, new Rect2(x + 100, y + 227, 2140, 1), Ng.A(Ng.Cyan, 0.45f), Ng.A(Ng.Cyan, 0.03f));
        Ng.T(this, Ng.Caps, x + w + 44, y + 112, "QUARANTINE FACILITY", 22, Ng.A(Ng.Cyan, 0.70f));
        Ng.T(this, Ng.Body, x + w + 44, y + 150, "First-person walker sandbox", 26, Ng.Dim);
        Ng.TR(this, Ng.Head, x + 2240, y + 128, "TESTING GROUNDS", 60, Ng.Text);
        Ng.TR(this, Ng.Body, x + 2240, y + 186, "Choose an area", 28, Ng.Soft);

        for (int i = 2; i < 4; i++)
        {
            var it = Items[i];
            float hot = Ng.Ease(it.Hot), cy = it.R.GetCenter().Y;
            Ng.Selectable(this, it.R, hot);
            Ng.T(this, Ng.Head, it.R.Position.X + 40 + 8 * hot, cy, i == 2 ? "CONTROLS" : "QUIT", 38, Ng.Text.Lerp(Ng.Amber, hot * 0.65f));
            string note = i == 2 ? "Keyboard, mouse and shop reference" : "Close the game";
            float nw = Ng.W(Ng.Body, note, 26), cap = i == 2 ? 44 : 66;
            Ng.T(this, Ng.Body, it.R.End.X - 34 - cap - 20 - nw, cy, note, 26, Ng.A(Ng.Soft, 0.85f));
            Ng.KeyCap(this, it.R.End.X - 34 - cap, cy, i == 2 ? "C" : "ESC", 24, Ng.Cyan.Lerp(Ng.Amber, hot));
        }

        Ng.Hints(this, x, y + 1318, 21, 0.9f, "ARROWS|W A S D", "Navigate", "ENTER", "Select", "1|2", "Enter an area directly", "F10", "VSync", "F11", "Fullscreen");
    }

    private void PaintCards(CanvasItem c)
    {
        for (int i = 0; i < 2; i++)
        {
            var r = Items[i].R;
            float hot = Ng.Ease(Items[i].Hot), x = r.Position.X, y = r.Position.Y;
            var ink = new Color(0.008f, 0.020f, 0.026f);

            Ng.GradV(c, new Rect2(x, y, r.Size.X, 190), Ng.A(ink, 0.62f), Ng.A(ink, 0f));
            Ng.GradV(c, new Rect2(x, y + 350, r.Size.X, 220), Ng.A(ink, 0f), Ng.A(ink, 0.90f));
            Ng.GradV(c, new Rect2(x, y + 570, r.Size.X, 220), Ng.A(ink, 0.90f), Ng.A(ink, 0.985f));
            if (hot > 0.01f) Ng.GradV(c, new Rect2(x, y + 600, r.Size.X, 190), Ng.A(Ng.Amber, 0f), Ng.A(Ng.Amber, 0.10f * hot));

            // number plate
            var accent = Ng.Cyan.Lerp(Ng.Amber, hot);
            var plate = new Rect2(x + 36, y + 36, 96, 96);
            c.DrawRect(plate, new Color(0.008f, 0.026f, 0.033f, 0.78f));
            Ng.Frame(c, plate, Ng.A(accent, 0.55f + 0.35f * hot), 2);
            Ng.TC(c, Ng.Head, plate.GetCenter().X + 1, plate.GetCenter().Y, i == 0 ? "1" : "2", 68, Ng.Text.Lerp(Ng.Amber, hot));

            // tags
            float tx = r.End.X - 36;
            foreach (string tag in new[] { Tags2[i], Tags[i] })
            {
                float tw = Ng.W(Ng.Caps, tag, 22) + 32;
                var tr = new Rect2(tx - tw, y + 36, tw, 42);
                c.DrawRect(tr, new Color(0.008f, 0.026f, 0.033f, 0.72f));
                Ng.Frame(c, tr, Ng.A(Ng.Cyan, 0.30f));
                Ng.TC(c, Ng.Caps, tr.GetCenter().X, tr.GetCenter().Y, tag, 22, Ng.A(Ng.Cyan, 0.92f));
                tx -= tw + 12;
            }

            Ng.T(c, Ng.Head, x + 40, y + 610, Names[i], 80, Ng.Text);
            _lines[i] ??= Ng.Wrap(Ng.Body, Texts[i], 29, r.Size.X - 90);
            for (int k = 0; k < _lines[i].Count; k++)
                Ng.T(c, Ng.Body, x + 42, y + 686 + k * 40, _lines[i][k], 29, Ng.Soft.Lerp(Ng.Text, hot * 0.6f));

            if (hot > 0.02f)
            {
                float cap = Ng.W(Ng.Caps, "ENTER", 24) + 24;
                Ng.KeyCap(c, r.End.X - 40 - cap, y + 610, "ENTER", 24, Ng.Amber, hot);
            }
            Ng.Frame(c, r, Ng.A(Ng.Cyan, 0.26f).Lerp(Ng.A(Ng.Amber, 0.95f), hot), hot > 0.5f ? 2 : 1);
            if (hot > 0.004f) { Ng.Glow(c, r, hot); Ng.Box(c, x, r.End.Y - 6, r.Size.X * hot, 6, Ng.Amber); }
            else Ng.Corners(c, r, Ng.A(Ng.Cyan, 0.65f), 18, 2);
        }
    }
}
