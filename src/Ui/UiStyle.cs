using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;

namespace Nightglass;

/// <summary>Palette, fonts and drawing helpers shared by every part of the interface.</summary>
internal static class Ng
{
    public static readonly Color Ink = new(0.010f, 0.021f, 0.027f);
    public static readonly Color GlassTop = new(0.060f, 0.118f, 0.135f, 0.80f);
    public static readonly Color GlassBot = new(0.020f, 0.044f, 0.053f, 0.84f);
    public static readonly Color Cyan = new(0.46f, 0.90f, 0.95f);
    public static readonly Color Text = new(0.91f, 0.96f, 0.97f);
    public static readonly Color Soft = new(0.63f, 0.745f, 0.775f);
    public static readonly Color Dim = new(0.43f, 0.545f, 0.58f);
    public static readonly Color Amber = new(1.0f, 0.715f, 0.29f);
    public static readonly Color Red = new(1.0f, 0.39f, 0.32f);
    public static readonly Color Green = new(0.50f, 0.90f, 0.66f);

    public static Font Title, Head, Caps, Body, Num;
    private static readonly Dictionary<Font, int> Tracking = new();
    private static Texture2D _blob;

    private static readonly Vector2[] P4 = new Vector2[4];
    private static readonly Color[] C4 = new Color[4];

    public static void Ensure()
    {
        if (Head != null) return;
        var sys = new SystemFont
        {
            FontNames = new[] { "Bahnschrift", "Segoe UI", "DIN Alternate", "Roboto", "Arial" },
            Antialiasing = TextServer.FontAntialiasing.Gray,
            Hinting = TextServer.Hinting.Light,
            SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
            AllowSystemFallback = true,
        };
        Title = Make(sys, 84, 620, 15, false);
        Head = Make(sys, 78, 600, 2, true);
        Caps = Make(sys, 82, 560, 2, true);
        Body = Make(sys, 90, 400, 0, true);
        Num = Make(sys, 84, 520, 0, true);
    }

    public static void Release()
    {
        Title = Head = Caps = Body = Num = null;
        Tracking.Clear();
        _blob = null;
    }

    private static Font Make(Font sys, float width, float weight, int track, bool tabular)
    {
        var ts = TextServerManager.GetPrimaryInterface();
        var f = new FontVariation
        {
            BaseFont = sys,
            SpacingGlyph = track,
            VariationOpentype = new Godot.Collections.Dictionary
            {
                { ts.NameToTag("wdth"), width },
                { ts.NameToTag("wght"), weight },
            },
        };
        if (tabular) f.OpentypeFeatures = new Godot.Collections.Dictionary { { ts.NameToTag("tnum"), 1 } };
        Tracking[f] = track;
        return f;
    }

    // ---- numbers -----------------------------------------------------------------------------

    public static string F(float v, string format) => v.ToString(format, CultureInfo.InvariantCulture);
    public static string Units(float v) => v.ToString("#,0.##", CultureInfo.InvariantCulture);
    public static string Pct(float v01) => Mathf.RoundToInt(v01 * 100f).ToString(CultureInfo.InvariantCulture) + "%";
    public static Color A(Color c, float a) => new(c.R, c.G, c.B, c.A * a);
    public static float Ease(float t) => t * t * (3f - 2f * t);
    public static float Toward(float v, float target, float k) => Mathf.Abs(target - v) < 0.003f ? target : Mathf.Lerp(v, target, Mathf.Clamp(k, 0f, 1f));

    // ---- text (cy is the optical centre line of capitals and digits) ---------------------------

    public static float W(Font f, string s, int size)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        return f.GetStringSize(s, HorizontalAlignment.Left, -1, size).X - (Tracking.TryGetValue(f, out int t) ? t : 0);
    }

    public static float T(CanvasItem c, Font f, float x, float cy, string s, int size, Color col)
    {
        if (string.IsNullOrEmpty(s) || col.A <= 0.003f) return 0;
        c.DrawString(f, new Vector2(Mathf.Round(x), Mathf.Round(cy + size * 0.352f)), s, HorizontalAlignment.Left, -1, size, col);
        return W(f, s, size);
    }

    public static void TR(CanvasItem c, Font f, float right, float cy, string s, int size, Color col) => T(c, f, right - W(f, s, size), cy, s, size, col);
    public static void TC(CanvasItem c, Font f, float mid, float cy, string s, int size, Color col) => T(c, f, mid - W(f, s, size) / 2f, cy, s, size, col);

    /// <summary>Text over the 3D view: a soft dark halo keeps it readable on bright scenes.</summary>
    public static float TS(CanvasItem c, Font f, float x, float cy, string s, int size, Color col)
    {
        if (string.IsNullOrEmpty(s) || col.A <= 0.003f) return 0;
        var p = new Vector2(Mathf.Round(x), Mathf.Round(cy + size * 0.352f));
        c.DrawStringOutline(f, p, s, HorizontalAlignment.Left, -1, size, 8, new Color(0, 0.01f, 0.015f, 0.30f * col.A));
        c.DrawStringOutline(f, p, s, HorizontalAlignment.Left, -1, size, 3, new Color(0, 0.01f, 0.015f, 0.55f * col.A));
        c.DrawString(f, p, s, HorizontalAlignment.Left, -1, size, col);
        return W(f, s, size);
    }

    /// <summary>Largest size not above <paramref name="size"/> at which the text fits the width.</summary>
    public static int Fit(Font f, string s, int size, float width, int min = 16)
    {
        float w = W(f, s, size);
        return w <= width ? size : Math.Max(min, (int)(size * width / w));
    }

    public static List<string> Wrap(Font f, string s, int size, float width)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(s)) return lines;
        string line = "";
        foreach (string word in s.Split(' '))
        {
            string next = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && W(f, next, size) > width) { lines.Add(line); line = word; }
            else line = next;
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    // ---- shapes ------------------------------------------------------------------------------

    public static void Quad(CanvasItem c, Vector2 a, Vector2 b, Vector2 d, Vector2 e, Color ca, Color cb, Color cd, Color ce)
    {
        P4[0] = a; P4[1] = b; P4[2] = d; P4[3] = e;
        C4[0] = ca; C4[1] = cb; C4[2] = cd; C4[3] = ce;
        c.DrawPolygon(P4, C4);
    }

    public static void GradV(CanvasItem c, Rect2 r, Color top, Color bot)
    {
        if (r.Size.X < 0.5f || r.Size.Y < 0.5f) return;
        Quad(c, r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y), top, top, bot, bot);
    }

    public static void GradH(CanvasItem c, Rect2 r, Color left, Color right)
    {
        if (r.Size.X < 0.5f || r.Size.Y < 0.5f) return;
        Quad(c, r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y), left, right, right, left);
    }

    public static void Box(CanvasItem c, float x, float y, float w, float h, Color col) => c.DrawRect(new Rect2(x, y, w, h), col);

    public static void Frame(CanvasItem c, Rect2 r, Color col, float w = 1f)
    {
        if (col.A <= 0.003f) return;
        c.DrawRect(new Rect2(r.Position, new Vector2(r.Size.X, w)), col);
        c.DrawRect(new Rect2(r.Position.X, r.End.Y - w, r.Size.X, w), col);
        c.DrawRect(new Rect2(r.Position.X, r.Position.Y + w, w, r.Size.Y - 2 * w), col);
        c.DrawRect(new Rect2(r.End.X - w, r.Position.Y + w, w, r.Size.Y - 2 * w), col);
    }

    public static void Corners(CanvasItem c, Rect2 r, Color col, float len = 14f, float w = 2f)
    {
        float x0 = r.Position.X, y0 = r.Position.Y, x1 = r.End.X, y1 = r.End.Y;
        Box(c, x0, y0, len, w, col); Box(c, x0, y0 + w, w, len - w, col);
        Box(c, x1 - len, y0, len, w, col); Box(c, x1 - w, y0 + w, w, len - w, col);
        Box(c, x0, y1 - w, len, w, col); Box(c, x0, y1 - len, w, len - w, col);
        Box(c, x1 - len, y1 - w, len, w, col); Box(c, x1 - w, y1 - len, w, len - w, col);
    }

    /// <summary>Smoked glass panel: vertical tint, cyan hairline and a brighter top edge.</summary>
    public static void Glass(CanvasItem c, Rect2 r, float strength = 1f, bool corners = true)
    {
        GradV(c, r, A(GlassTop, strength), A(GlassBot, strength));
        Frame(c, r, A(Cyan, 0.17f));
        GradH(c, new Rect2(r.Position, new Vector2(r.Size.X * 0.7f, 1)), A(Cyan, 0.65f), A(Cyan, 0f));
        if (corners) Corners(c, r, A(Cyan, 0.60f), 12, 2);
    }

    /// <summary>A selectable surface. hot 0..1 blends from quiet glass to the amber focus look.</summary>
    public static void Selectable(CanvasItem c, Rect2 r, float hot, float barWidth = 5f)
    {
        GradV(c, r, A(GlassTop, 0.75f), A(GlassBot, 0.85f));
        if (hot > 0.004f)
        {
            GradH(c, r, A(Amber, 0.27f * hot), A(Amber, 0.04f * hot));
            Glow(c, r, hot);
        }
        Frame(c, r, A(Cyan, 0.20f).Lerp(A(Amber, 0.85f), hot));
        if (hot > 0.004f) Box(c, r.Position.X, r.Position.Y, barWidth * hot, r.Size.Y, A(Amber, hot));
    }

    public static void Glow(CanvasItem c, Rect2 r, float hot)
    {
        for (int i = 1; i <= 5; i++) Frame(c, r.Grow(i * 2), A(Amber, 0.085f * hot * (6 - i) / 5f), 2);
    }

    /// <summary>Soft dark cloud behind text over the 3D view.</summary>
    public static void Cloud(CanvasItem c, float mid, float cy, float half, float h, float a)
    {
        if (_blob == null)
        {
            const int BW = 256, BH = 64;
            var data = new byte[BW * BH * 4];
            for (int y = 0; y < BH; y++)
                for (int x = 0; x < BW; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / BW * 2 - 1), v = Mathf.Abs((y + 0.5f) / BH * 2 - 1);
                    float k = Mathf.SmoothStep(1f, 0.30f, u) * Mathf.SmoothStep(1f, 0.10f, v);
                    int i = (y * BW + x) * 4;
                    data[i] = data[i + 1] = data[i + 2] = 255;
                    data[i + 3] = (byte)Mathf.RoundToInt(k * 255);
                }
            _blob = ImageTexture.CreateFromImage(Image.CreateFromData(BW, BH, false, Image.Format.Rgba8, data));
        }
        c.DrawTextureRect(_blob, new Rect2(mid - half, cy - h / 2, half * 2, h), false, A(Ink, a));
    }

    public static void Ellipse(CanvasItem c, Vector2 mid, float rx, float ry, Color col, float w)
    {
        var p = new Vector2[97];
        for (int i = 0; i < p.Length; i++) p[i] = mid + new Vector2(Mathf.Cos(i * Mathf.Tau / 96f) * rx, Mathf.Sin(i * Mathf.Tau / 96f) * ry);
        c.DrawPolyline(p, col, w, true);
    }

    public static float CapWidth(string label, int size) => Mathf.Max(Mathf.Round(size * 1.62f), Mathf.Round(W(Caps, label, size) + size * 0.95f));

    public static float HintsWidth(int size, params string[] pairs)
    {
        float x = 0;
        for (int i = 0; i + 1 < pairs.Length; i += 2)
        {
            foreach (string k in pairs[i].Split((char)124)) x += CapWidth(k, size) + 6;
            x += 8 + W(Body, pairs[i + 1], size + 2) + 40;
        }
        return x - 40;
    }

    public static float KeyCap(CanvasItem c, float x, float cy, string label, int size, Color col, float a = 1f)
    {
        float h = Mathf.Round(size * 1.62f), w = CapWidth(label, size);
        var r = new Rect2(Mathf.Round(x), Mathf.Round(cy - h / 2), w, h);
        c.DrawRect(r, new Color(0.012f, 0.035f, 0.043f, 0.80f * a));
        Frame(c, r, A(col, 0.50f * a));
        Box(c, r.Position.X, r.End.Y - 3, r.Size.X, 3, A(col, 0.42f * a));
        TC(c, Caps, r.GetCenter().X, cy - 1, label, size, A(col, a));
        return w;
    }

    /// <summary>Row of "key, meaning" hints. Keys containing '|' are drawn as several caps. Returns the end x.</summary>
    public static float Hints(CanvasItem c, float x, float cy, int size, float a, params string[] pairs)
    {
        for (int i = 0; i + 1 < pairs.Length; i += 2)
        {
            foreach (string k in pairs[i].Split('|')) x += KeyCap(c, x, cy, k, size, Cyan, a * 0.92f) + 6;
            x += 8;
            x += T(c, Body, x, cy, pairs[i + 1], size + 2, A(Soft, a)) + 40;
        }
        return x;
    }

    public static void Bar(CanvasItem c, Rect2 r, float v, Color col, float marker = -1f)
    {
        c.DrawRect(r, new Color(0.35f, 0.62f, 0.68f, 0.15f));
        v = float.IsFinite(v) ? Mathf.Clamp(v, 0f, 1f) : 0f;
        if (v > 0.001f) c.DrawRect(new Rect2(r.Position, new Vector2(Mathf.Max(1f, r.Size.X * v), r.Size.Y)), col);
        if (marker >= 0f) Box(c, r.Position.X + r.Size.X * marker - 1, r.Position.Y - 3, 2, r.Size.Y + 6, A(Text, 0.80f));
    }

    /// <summary>Right-pointing selection arrow.</summary>
    public static void DrawArrow(CanvasItem c, float x, float cy, Color col) =>
        c.DrawPrimitive(new[] { new Vector2(x, cy - 8), new Vector2(x + 12, cy), new Vector2(x, cy + 8) }, new[] { col, col, col }, Array.Empty<Vector2>());

    public static Color Health(float v01) => v01 > 0.55f ? Cyan : v01 > 0.28f ? Amber : Red;

    public static string TypeName(WalkerType t) => t switch
    {
        WalkerType.Armored => "Armored",
        WalkerType.Giant => "Giant",
        WalkerType.Runner => "Runner",
        _ => "Standard",
    };

    public static string StatusName(WalkerStatus s) => s switch
    {
        WalkerStatus.KnockedOut => "Knocked out",
        WalkerStatus.GettingUp => "Getting up",
        _ => s.ToString(),
    };
}
