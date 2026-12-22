using System;
using Godot;

namespace Nightglass;

/// <summary>Minimal play view: room caption, centre dot, context prompts and the pending walker group.</summary>
internal partial class HudView : Control
{
    public GameUi Ui;

    private int _stamp;
    private float _promptA, _lineA, _groupPulse;
    private string _prompt = "", _line = "";
    private Color _promptCol = Colors.White;
    private GroupKind _kind;
    private int _count = -1;
    private Vector2 _canvas = new(2560, 1440);

    public HudView()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public void Tick(HudData h, float dt)
    {
        if (!string.IsNullOrEmpty(h.Prompt)) { _prompt = h.Prompt; _promptCol = h.PromptColor; }
        if (!string.IsNullOrEmpty(h.WeaponLine)) _line = h.WeaponLine;
        _promptA = Mathf.MoveToward(_promptA, string.IsNullOrEmpty(h.Prompt) ? 0f : 1f, dt * 8f);
        _lineA = Mathf.MoveToward(_lineA, string.IsNullOrEmpty(h.WeaponLine) ? 0f : 1f, dt * 8f);
        if (h.Group != _kind || h.GroupCount != _count)
        {
            if (_count >= 0) _groupPulse = 1f;
            _kind = h.Group; _count = h.GroupCount;
        }
        _groupPulse = Mathf.MoveToward(_groupPulse, 0f, dt * 2.5f);
        _canvas = GetViewport().GetVisibleRect().Size;

        // The commands are kept by the renderer; redraw only when something visible changes.
        var hc = new HashCode();
        hc.Add(_prompt); hc.Add(_line); hc.Add(_promptCol); hc.Add((int)(_promptA * 40)); hc.Add((int)(_lineA * 40));
        hc.Add((int)(IntroAlpha(h) * 80)); hc.Add(h.RoomName); hc.Add(h.ShowDot); hc.Add(h.ShowGroup);
        hc.Add(_kind); hc.Add(_count); hc.Add((int)(_groupPulse * 40)); hc.Add(_canvas); hc.Add(h.Area);
        int stamp = hc.ToHashCode();
        if (stamp == _stamp) return;
        _stamp = stamp;
        QueueRedraw();
    }

    private static float IntroAlpha(HudData h)
    {
        float t = h.RoomIntro;
        return string.IsNullOrEmpty(h.RoomName) ? 0f : Mathf.Clamp(t / 0.5f, 0f, 1f) * Mathf.Clamp((6f - t) / 1.2f, 0f, 1f);
    }

    public override void _Draw()
    {
        if (Ui?.Host == null) return;
        var h = Ui.Host.Hud;
        float mid = Mathf.Round(_canvas.X / 2f), bottom = _canvas.Y;

        if (h.ShowDot)
        {
            var p = _canvas / 2f;
            DrawCircle(p, 4.6f, new Color(0, 0.01f, 0.015f, 0.45f), true, -1, true);
            DrawCircle(p, 2.5f, new Color(0.93f, 0.99f, 1f, 0.92f), true, -1, true);
        }

        float intro = Ng.Ease(IntroAlpha(h));
        if (intro > 0.004f) Intro(h, mid, intro);
        if (_lineA > 0.01f) WeaponLine(mid, bottom - 74, Ng.Ease(_lineA));
        if (_promptA > 0.01f) Prompt(mid, bottom - 148, Ng.Ease(_promptA));
        if (h.ShowGroup) Group(h);
    }

    private void Intro(HudData h, float mid, float a)
    {
        float y = 168;
        string name = h.RoomName.ToUpperInvariant();
        float w = Ng.W(Ng.Title, name, 76), half = Mathf.Max(w / 2 + 60, 420);
        Ng.Cloud(this, mid, y + 26, half + 560, 360, 0.55f * a);
        Ng.TS(this, Ng.Title, mid - w / 2, y - 14, name, 76, Ng.A(Ng.Text, a));
        float reach = half * Mathf.Lerp(0.6f, 1f, a);
        Ng.GradH(this, new Rect2(mid - reach, y + 42, reach, 1), Ng.A(Ng.Cyan, 0f), Ng.A(Ng.Cyan, 0.8f * a));
        Ng.GradH(this, new Rect2(mid, y + 42, reach, 1), Ng.A(Ng.Cyan, 0.8f * a), Ng.A(Ng.Cyan, 0f));
        Ng.Box(this, mid - 30, y + 41, 60, 3, Ng.A(Ng.Amber, a));
        string[] hints = h.Area == AreaId.Approach
            ? new[] { "W A S D", "Move", "SHIFT", "Sprint", "1 - 7", "Weapons", "E", "Shop", "F1", "Instruments", "ESC", "Pause" }
            : new[] { "W A S D", "Move", "CTRL", "Crouch", "1 - 7", "Weapons", "F", "Care", "F1", "Instruments", "ESC", "Pause" };
        Ng.Hints(this, mid - Ng.HintsWidth(22, hints) / 2, y + 88, 22, a, hints);
    }

    /// <summary>"name   15 / 15   Normal": three-space separated parts, the round count is emphasised.</summary>
    private void WeaponLine(float mid, float cy, float a)
    {
        string[] parts = _line.Split("   ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        float total = 0;
        Span<float> widths = stackalloc float[Math.Min(parts.Length, 8)];
        for (int i = 0; i < widths.Length; i++)
        {
            bool count = IsCount(parts[i], out _, out _);
            widths[i] = count ? Ng.W(Ng.Num, parts[i], 44) : Ng.W(i == 0 ? Ng.Head : Ng.Body, parts[i], i == 0 ? 32 : 30);
            total += widths[i] + (i > 0 ? 58 : 0);
        }
        Plate(mid, cy, total / 2 + 60, 62, 0.46f * a);
        float x = mid - total / 2;
        for (int i = 0; i < widths.Length; i++)
        {
            if (i > 0) { Ng.Box(this, x + 28, cy - 13, 1, 26, Ng.A(Ng.Cyan, 0.45f * a)); x += 58; }
            if (IsCount(parts[i], out int now, out int max))
            {
                var col = now == 0 ? Ng.Red : now <= Math.Max(1, max / 5) ? Ng.Amber : Colors.White;
                Ng.TS(this, Ng.Num, x, cy, parts[i], 44, Ng.A(col, a));
            }
            else if (i == 0) Ng.TS(this, Ng.Head, x, cy, parts[i], 32, Ng.A(Ng.Text, a));
            else
            {
                var col = parts[i] is "Piercing" ? Ng.Cyan : parts[i] is "Explosive" ? Ng.Amber : Ng.Soft.Lerp(Ng.Text, 0.3f);
                Ng.TS(this, Ng.Body, x, cy, parts[i], 30, Ng.A(col, a));
            }
            x += widths[i];
        }
    }

    private static bool IsCount(string s, out int now, out int max)
    {
        now = max = 0;
        int k = s.IndexOf('/');
        return k > 0 && int.TryParse(s.AsSpan(0, k), out now) && int.TryParse(s.AsSpan(k + 1), out max);
    }

    /// <summary>"E  Open weapon shop" or "ARMOR  Shot stopped by vest": the part before the double space becomes a cap or tag.</summary>
    private void Prompt(float mid, float cy, float a)
    {
        int cut = _prompt.IndexOf("  ", StringComparison.Ordinal);
        string tag = cut > 0 ? _prompt[..cut].Trim() : "", text = cut > 0 ? _prompt[cut..].Trim() : _prompt;
        float tagW = tag.Length == 0 ? 0 : Mathf.Max(44, Ng.W(Ng.Caps, tag, 27) + 27), gap = tag.Length == 0 ? 0 : 18;
        float w = tagW + gap + Ng.W(Ng.Body, text, 33), x = mid - w / 2;
        Plate(mid, cy, w / 2 + 60, 60, 0.50f * a);
        if (tag.Length > 0) { Ng.KeyCap(this, x, cy, tag, 27, _promptCol, a); x += tagW + gap; }
        Ng.TS(this, Ng.Body, x, cy, text, 33, Ng.A(tag.Length > 0 ? _promptCol.Lerp(Colors.White, 0.35f) : _promptCol, a));
    }

    private void Plate(float mid, float cy, float half, float h, float a) => Ng.Cloud(this, mid, cy, half * 1.6f + 60, h * 2.1f, a);

    private void Group(HudData h)
    {
        const float W = 400, H = 152;
        var r = new Rect2(_canvas.X - 36 - W, 36, W, H);
        Ng.Glass(this, r, 0.72f);
        if (_groupPulse > 0.01f) Ng.Frame(this, r, Ng.A(Ng.Amber, 0.8f * _groupPulse), 2);
        float x = r.Position.X + 24;
        Ng.T(this, Ng.Caps, x, r.Position.Y + 30, "NEXT GROUP", 22, Ng.Cyan);
        string text = $"{h.Group}, {h.GroupCount}";
        Ng.T(this, Ng.Head, x, r.Position.Y + 72, text, 46, Ng.Text.Lerp(Ng.Amber, _groupPulse));
        float y = r.Position.Y + 124, k = x;
        k += Ng.KeyCap(this, k, y, "V", 20, Ng.Cyan, 0.85f) + 8;
        k += Ng.T(this, Ng.Body, k, y, "Type", 22, Ng.Soft) + 20;
        k += Ng.KeyCap(this, k, y, "-", 20, Ng.Cyan, 0.85f) + 5;
        k += Ng.KeyCap(this, k, y, "+", 20, Ng.Cyan, 0.85f) + 8;
        k += Ng.T(this, Ng.Body, k, y, "Size", 22, Ng.Soft) + 20;
        k += Ng.KeyCap(this, k, y, "Z", 20, Ng.Cyan, 0.85f) + 8;
        Ng.T(this, Ng.Body, k, y, "Replace", 22, Ng.Soft);
    }
}

/// <summary>Frame counter, bottom-right corner of every screen.</summary>
internal partial class FpsView : Control
{
    public GameUi Ui;
    private int _shown = -1;
    private float _wait;
    private Vector2 _canvas;

    public FpsView()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public void Tick(HudData h, float dt)
    {
        _wait -= dt;
        var canvas = GetViewport().GetVisibleRect().Size;
        if (_wait > 0f && canvas == _canvas) return;
        _wait = 0.2f;
        int fps = Mathf.RoundToInt(h.Fps > 0.5f ? h.Fps : (float)Engine.GetFramesPerSecond());
        if (fps == _shown && canvas == _canvas) return;
        _shown = fps;
        _canvas = canvas;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Ng.Num == null || _shown < 0) return;
        float right = _canvas.X - 34, cy = _canvas.Y - 34;
        float unit = Ng.W(Ng.Caps, "FPS", 20);
        string n = _shown.ToString();
        Ng.TS(this, Ng.Caps, right - unit, cy + 1, "FPS", 20, Ng.A(Ng.Cyan, 0.75f));
        Ng.TS(this, Ng.Num, right - unit - 10 - Ng.W(Ng.Num, n, 28), cy, n, 28, Ng.A(Ng.Text, 0.95f));
    }
}
