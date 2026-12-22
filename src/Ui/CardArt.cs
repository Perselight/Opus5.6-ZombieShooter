using System;
using Godot;

namespace Nightglass;

/// <summary>Card illustration: a supplied 16:10 still, or a one-point perspective drawing of the room made in code.</summary>
internal partial class CardArt : Control
{
    public int Kind;
    public Texture2D Tex;

    private float _f, _cx, _cy, _eye;
    private Color _fog;
    private float _fogNear, _fogFar;

    public override void _Draw()
    {
        if (Tex != null) { DrawTextureRect(Tex, new Rect2(Vector2.Zero, Size), false); return; }
        if (Size.X < 10) return;
        if (Kind == 0) Approach(); else Condition();
    }

    // ---- tiny 3D helper: x right, y up from the floor, z ahead of the viewer, metres -----------------

    private Vector2 P(float x, float y, float z) => new(_cx + x / z * _f, _cy - (y - _eye) / z * _f);
    private Color Fogged(Color c, float z) => c.Lerp(_fog, Mathf.Clamp((z - _fogNear) / (_fogFar - _fogNear), 0f, 1f) * 0.85f);

    private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ca, Color cb, Color cc, Color cd) =>
        Ng.Quad(this, P(a.X, a.Y, a.Z), P(b.X, b.Y, b.Z), P(c.X, c.Y, c.Z), P(d.X, d.Y, d.Z), Fogged(ca, a.Z), Fogged(cb, b.Z), Fogged(cc, c.Z), Fogged(cd, d.Z));

    private void Floor(float x0, float x1, float z0, float z1, Color near, Color far) =>
        Face(new(x0, 0, z0), new(x1, 0, z0), new(x1, 0, z1), new(x0, 0, z1), near, near, far, far);

    private void Side(float x, float y0, float y1, float z0, float z1, Color near, Color far) =>
        Face(new(x, y0, z0), new(x, y1, z0), new(x, y1, z1), new(x, y0, z1), near, near, far, far);

    private void Front(float x0, float x1, float y0, float y1, float z, Color top, Color bot) =>
        Face(new(x0, y1, z), new(x1, y1, z), new(x1, y0, z), new(x0, y0, z), top, top, bot, bot);

    private void Edge(Vector3 a, Vector3 b, Color c, float w = 1.5f) => DrawLine(P(a.X, a.Y, a.Z), P(b.X, b.Y, b.Z), Fogged(c, (a.Z + b.Z) / 2), w, true);

    private void Block(float x0, float x1, float y0, float y1, float z0, float z1, Color front, Color side, Color top)
    {
        if (x0 > 0) Side(x0, y0, y1, z0, z1, side, side);
        if (x1 < 0) Side(x1, y0, y1, z0, z1, side, side);
        if (y1 < _eye) Face(new(x0, y1, z0), new(x1, y1, z0), new(x1, y1, z1), new(x0, y1, z1), top, top, top, top);
        Front(x0, x1, y0, y1, z0, front, front.Darkened(0.35f));
    }

    private void Hall(float half, float height, float near, float far, Color floor, Color wall, Color ceil)
    {
        Floor(-half, half, near, far, floor.Darkened(0.35f), floor);
        Face(new(-half, height, near), new(half, height, near), new(half, height, far), new(-half, height, far), ceil.Darkened(0.4f), ceil.Darkened(0.4f), ceil, ceil);
        Side(-half, 0, height, near, far, wall.Darkened(0.4f), wall);
        Side(half, 0, height, near, far, wall.Darkened(0.5f), wall.Darkened(0.12f));
        Front(-half, half, 0, height, far, wall, wall.Darkened(0.25f));
    }

    /// <summary>A ceiling strip light with a volumetric cone and its smear on the wet floor.</summary>
    private void Strip(float x0, float x1, float y, float z0, float z1, Color light, float cone, float smear)
    {
        Face(new(x0, y, z0), new(x1, y, z0), new(x1, y, z1), new(x0, y, z1), light, light, light, light);
        float mid = (z0 + z1) / 2, spread = 1.5f;
        var on = Ng.A(light, cone); var off = Ng.A(light, 0f);
        Ng.Quad(this, P(x0, y, mid), P(x1, y, mid), P(x1 + spread, 0, mid), P(x0 - spread, 0, mid), on, on, off, off);
        var a = P(x0 - 0.2f, 0, mid); var b = P(x1 + 0.2f, 0, mid);
        float len = (a.Y - P(0, y, mid).Y) * 0.9f;
        // the reflection is brightest in the middle and fades out to both sides and downwards
        var s = Ng.A(light, smear * 1.5f);
        Vector2 m0 = (a + b) / 2, down = new(0, len), wide = new((b.X - a.X) * 0.35f, 0);
        Ng.Quad(this, a - wide, m0, m0 + down, a - wide + down, off, s, off, off);
        Ng.Quad(this, m0, b + wide, b + wide + down, m0 + down, s, off, off, off);
    }

    // ---- figures -----------------------------------------------------------------------------

    private void Limb(Vector2 a, Vector2 b, Vector2 c, float w, Color col)
    {
        DrawLine(a, b, col, w, true);
        DrawLine(b, c, col, w * 0.86f, true);
        DrawCircle(b, w * 0.47f, col, true, -1, true);
        DrawCircle(a, w * 0.5f, col, true, -1, true);
    }

    private void Walker(float x, float z, float height, Color cloth, Color rim, int kind, float reach, float lean)
    {
        var foot = P(x, 0, z);
        float h = height / z * _f;
        // contact shadow
        DrawSetTransform(foot, 0, new Vector2(1, 0.22f));
        DrawCircle(Vector2.Zero, h * 0.24f, new Color(0, 0.004f, 0.008f, 0.55f), true, -1, true);
        DrawSetTransform(Vector2.Zero);
        // a bright copy shifted towards the back light gives every part a rim
        for (int pass = 0; pass < 2; pass++)
        {
            Vector2 o = foot + (pass == 0 ? new Vector2(-0.006f * h - 0.7f, -0.005f * h - 0.6f) : Vector2.Zero);
            Color skin = pass == 0 ? rim : new Color(0.34f, 0.39f, 0.38f), body = pass == 0 ? rim : cloth.Darkened(0.24f), leg = pass == 0 ? rim : cloth.Darkened(0.66f);
            Vector2 V(float u, float v) => o + new Vector2((u + lean * v) * h, -v * h);
            Limb(V(-0.055f, 0.50f), V(-0.085f, 0.27f), V(-0.075f, 0.02f), h * 0.092f, leg);
            Limb(V(0.055f, 0.50f), V(0.105f, 0.28f), V(0.07f, 0.03f), h * 0.092f, leg);
            Color lit = pass == 0 ? rim : cloth.Lightened(0.10f), mid = pass == 0 ? rim : cloth.Darkened(0.12f), low = pass == 0 ? rim : cloth.Darkened(0.58f);
            DrawPolygon(new[] { V(-0.135f, 0.80f), V(-0.06f, 0.845f), V(0.06f, 0.845f), V(0.135f, 0.79f), V(0.10f, 0.62f), V(0.095f, 0.47f), V(-0.095f, 0.47f), V(-0.10f, 0.62f) },
                new[] { lit, lit, lit, lit, mid, low, low, mid });
            Limb(V(-0.135f, 0.785f), V(-0.20f, 0.62f), V(-0.16f - reach * 0.05f, 0.47f + reach * 0.16f), h * 0.062f, body);
            Limb(V(0.135f, 0.780f), V(0.205f, 0.64f + reach * 0.06f), V(0.17f, 0.50f + reach * 0.26f), h * 0.062f, body);
            DrawCircle(V(-0.165f - reach * 0.05f, 0.455f + reach * 0.16f), h * 0.034f, skin, true, -1, true);
            DrawCircle(V(0.165f, 0.49f + reach * 0.27f), h * 0.034f, skin, true, -1, true);
            DrawLine(V(0, 0.83f), V(0.012f, 0.90f), skin, h * 0.07f, true);
            DrawSetTransform(V(0.018f, 0.925f), 0.16f, new Vector2(0.86f, 1.12f));
            DrawCircle(Vector2.Zero, h * 0.062f, skin, true, -1, true);
            DrawSetTransform(Vector2.Zero);
            if (pass == 0) continue;
            if (kind == 1)
            {
                DrawColoredPolygon(new[] { V(-0.115f, 0.80f), V(0.115f, 0.795f), V(0.098f, 0.53f), V(-0.098f, 0.53f) }, new Color(0.055f, 0.065f, 0.07f));
                DrawPolyline(new[] { V(-0.075f, 0.735f), V(0, 0.665f), V(0.075f, 0.735f) }, new Color(0.95f, 0.78f, 0.20f), h * 0.026f, true);
            }
            if (kind == 3)
                for (int i = 0; i < 2; i++) DrawLine(V(-0.112f, 0.72f - i * 0.09f), V(0.112f, 0.72f - i * 0.09f), new Color(0.86f, 0.86f, 0.84f), h * 0.018f, true);
        }
    }

    private void Sign(string s, float x, float y, float z, float metres, Color col)
    {
        int size = Math.Max(8, (int)(metres / z * _f));
        var p = P(x, y, z);
        Ng.TC(this, Ng.Head, p.X, p.Y, s, size, Fogged(col, z));
    }

    private void Haze(float cy, float half, Color col)
    {
        Ng.GradV(this, new Rect2(0, cy - half, Size.X, half), Ng.A(col, 0f), col);
        Ng.GradV(this, new Rect2(0, cy, Size.X, half), col, Ng.A(col, 0f));
    }

    // ---- 1  The Approach ---------------------------------------------------------------------

    private void Approach()
    {
        _f = Size.X * 1.10f; _cx = Size.X * 0.50f; _cy = Size.Y * 0.47f; _eye = 1.75f;
        _fog = new Color(0.075f, 0.165f, 0.180f); _fogNear = 12; _fogFar = 40;
        const float Half = 7.4f, High = 5.4f, Far = 30f;
        Hall(Half, High, 4.4f, Far, new Color(0.075f, 0.110f, 0.115f), new Color(0.095f, 0.140f, 0.145f), new Color(0.045f, 0.065f, 0.070f));

        // panel joints on floor and walls
        for (float z = 6; z < Far; z += 2.4f)
        {
            Edge(new(-Half, 0, z), new(Half, 0, z), new Color(0.02f, 0.035f, 0.04f, 0.9f), 1.4f);
            Edge(new(-Half, 0, z), new(-Half, High, z), new Color(0.03f, 0.05f, 0.055f, 0.9f), 1.4f);
            Edge(new(Half, 0, z), new(Half, High, z), new Color(0.03f, 0.05f, 0.055f, 0.9f), 1.4f);
        }
        for (int i = -2; i <= 2; i++) Edge(new(i * 2.6f, 0, 5), new(i * 2.6f, 0, Far), new Color(0.02f, 0.035f, 0.04f, 0.8f), 1.2f);
        foreach (float sx in new[] { -Half, Half })
        {
            Side(sx, 1.02f, 1.18f, 4.4f, Far, new Color(0.62f, 0.44f, 0.13f), new Color(0.70f, 0.50f, 0.18f));
            Side(sx, 0f, 0.28f, 4.4f, Far, new Color(0.02f, 0.03f, 0.035f), new Color(0.04f, 0.06f, 0.065f));
        }
        for (float z = 8; z < Far; z += 5.5f)
        {
            Block(-Half, -Half + 0.45f, 0, High, z, z + 0.7f, new Color(0.085f, 0.125f, 0.13f), new Color(0.12f, 0.18f, 0.185f), new Color(0.1f, 0.1f, 0.1f));
            Block(Half - 0.45f, Half, 0, High, z, z + 0.7f, new Color(0.075f, 0.11f, 0.115f), new Color(0.105f, 0.155f, 0.16f), new Color(0.1f, 0.1f, 0.1f));
        }

        // three numbered shutters, lit from above
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 4.6f;
            Front(x - 2.0f, x + 2.0f, 0, 3.9f, Far, new Color(0.02f, 0.03f, 0.035f), new Color(0.02f, 0.03f, 0.035f));
            Front(x - 1.8f, x + 1.8f, i == 0 ? 0.9f : 0.5f, 3.75f, Far, new Color(0.30f, 0.40f, 0.41f), new Color(0.12f, 0.18f, 0.19f));
            for (float y = 0.9f; y < 3.7f; y += 0.36f) Edge(new(x - 1.8f, y, Far), new(x + 1.8f, y, Far), new Color(0.05f, 0.09f, 0.10f), 1.4f);
            Front(x - 1.8f, x + 1.8f, 0, i == 0 ? 0.9f : 0.5f, Far, new Color(0.75f, 0.35f, 0.12f), new Color(1.0f, 0.55f, 0.20f));
            Front(x - 0.62f, x + 0.62f, 4.05f, 5.05f, Far, new Color(0.95f, 0.66f, 0.22f), new Color(0.80f, 0.50f, 0.14f));
            Sign((i + 2).ToString(), x, 4.55f, Far - 0.1f, 0.95f, new Color(0.03f, 0.04f, 0.045f));
            var a = P(x - 1.8f, 0, Far); var b = P(x + 1.8f, 0, Far);
            var glow = new Color(1f, 0.50f, 0.18f, 0.32f);
            Ng.Quad(this, a, b, b + new Vector2(i * 26 + 16, 120), a + new Vector2(i * 26 - 16, 120), glow, glow, Ng.A(glow, 0), Ng.A(glow, 0));
        }

        var white = new Color(0.72f, 0.96f, 1.0f);
        for (float z = 26; z > 7; z -= 6.2f)
        {
            Strip(-3.6f, -2.2f, High - 0.05f, z, z + 2.6f, white, 0.10f, 0.13f);
            Strip(2.2f, 3.6f, High - 0.05f, z, z + 2.6f, white, z is > 13 and < 15 ? 0.03f : 0.10f, 0.13f);
        }

        // shop counter on the left
        Block(-7.2f, -4.0f, 0, 1.12f, 14.2f, 16.8f, new Color(0.10f, 0.16f, 0.17f), new Color(0.14f, 0.22f, 0.23f), new Color(0.32f, 0.44f, 0.45f));
        Front(-7.2f, -4.0f, 0.92f, 1.00f, 14.18f, new Color(1f, 0.70f, 0.28f), new Color(1f, 0.62f, 0.20f));
        Front(-6.5f, -4.1f, 2.45f, 3.10f, 15.4f, new Color(0.03f, 0.05f, 0.055f), new Color(0.03f, 0.05f, 0.055f));
        Sign("SHOP", -5.3f, 2.78f, 15.3f, 0.50f, new Color(1f, 0.74f, 0.32f));

        // crates on the right
        Block(4.5f, 6.1f, 0, 1.15f, 14.5f, 16f, new Color(0.13f, 0.165f, 0.145f), new Color(0.17f, 0.215f, 0.19f), new Color(0.25f, 0.31f, 0.28f));
        Block(4.9f, 6.0f, 1.15f, 1.7f, 14.8f, 15.8f, new Color(0.15f, 0.185f, 0.16f), new Color(0.18f, 0.225f, 0.20f), new Color(0.26f, 0.32f, 0.29f));

        Haze(P(0, 1.2f, Far).Y + 10, 130, new Color(0.24f, 0.46f, 0.48f, 0.20f));
        var rim = new Color(0.44f, 0.70f, 0.74f);
        Walker(0.1f, 20.5f, 3.7f, new Color(0.40f, 0.29f, 0.09f), rim, 2, 0.55f, 0.015f);
        Haze(P(0, 0.4f, 20).Y, 70, new Color(0.24f, 0.44f, 0.46f, 0.14f));
        Walker(-3.1f, 15.8f, 1.86f, new Color(0.17f, 0.21f, 0.19f), rim, 1, 0.75f, -0.02f);
        Walker(2.7f, 12.6f, 1.84f, new Color(0.46f, 0.085f, 0.075f), rim, 3, 1.0f, 0.05f);

        // start marking in the foreground
        var ring = P(0, 0, 7.4f);
        DrawSetTransform(ring, 0, new Vector2(1, 0.24f));
        DrawArc(Vector2.Zero, 1.35f / 7.4f * _f, 0, Mathf.Tau, 72, new Color(0.45f, 0.90f, 0.95f, 0.50f), 9, true);
        DrawSetTransform(Vector2.Zero);
        Vignette();
    }

    // ---- 2  Condition ------------------------------------------------------------------------

    private void Condition()
    {
        _f = Size.X * 0.98f; _cx = Size.X * 0.50f; _cy = Size.Y * 0.44f; _eye = 2.25f;
        _fog = new Color(0.105f, 0.200f, 0.210f); _fogNear = 11; _fogFar = 40;
        const float Half = 9f, High = 5.0f, Far = 25f;
        Hall(Half, High, 4.6f, Far, new Color(0.115f, 0.150f, 0.155f), new Color(0.145f, 0.195f, 0.200f), new Color(0.060f, 0.082f, 0.086f));
        for (float z = 6; z < Far; z += 2f) Edge(new(-Half, 0, z), new(Half, 0, z), new Color(0.05f, 0.075f, 0.08f, 0.8f), 1.2f);
        for (float x = -8; x <= 8; x += 2f) Edge(new(x, 0, 5), new(x, 0, Far), new Color(0.05f, 0.075f, 0.08f, 0.55f), 1.2f);
        for (float z = 7; z < Far; z += 3f)
            foreach (float sx in new[] { -Half, Half }) Edge(new(sx, 0, z), new(sx, High, z), new Color(0.05f, 0.08f, 0.085f, 0.9f), 1.4f);

        Color[] lane = { new(0.20f, 0.72f, 0.66f), new(1.0f, 0.70f, 0.26f), new(0.42f, 0.60f, 1.0f) };
        string[] letter = { "A", "B", "C" }, word = { "STRIDE", "ISOLATION", "GRIP" };
        float[] mid = { -6f, 0f, 6f };
        for (int i = 0; i < 3; i++)
        {
            float x = mid[i];
            Floor(x - 2.7f, x + 2.7f, 8, Far, Ng.A(lane[i], 0.10f), Ng.A(lane[i], 0.16f));
            foreach (float e in new[] { -2.7f, 2.55f }) Floor(x + e, x + e + 0.15f, 7.2f, Far, Ng.A(lane[i], 0.85f), Ng.A(lane[i], 0.75f));
            Floor(x - 2.7f, x + 2.7f, 7.2f, 7.5f, Ng.A(lane[i], 0.85f), Ng.A(lane[i], 0.85f));
            Front(x - 1.9f, x + 1.9f, 3.35f, 4.55f, Far, new Color(0.03f, 0.05f, 0.055f), new Color(0.03f, 0.05f, 0.055f));
            Front(x - 1.9f, x + 1.9f, 3.28f, 3.36f, Far, lane[i], lane[i]);
            Sign(letter[i], x - 1.35f, 3.95f, Far - 0.1f, 0.92f, lane[i].Lightened(0.2f));
            Sign(word[i], x + 0.42f, 3.95f, Far - 0.1f, 0.50f, new Color(0.88f, 0.95f, 0.96f));
        }

        // backstop with rings behind the subject
        Front(-2.3f, 2.3f, 0, 3.0f, Far - 0.2f, new Color(0.20f, 0.25f, 0.25f), new Color(0.11f, 0.145f, 0.15f));
        var target = P(0, 1.45f, Far - 0.2f);
        for (int i = 3; i >= 1; i--) DrawArc(target, i * 0.42f / Far * _f, 0, Mathf.Tau, 64, Ng.A(new Color(0.95f, 0.70f, 0.30f), 0.55f), 2.5f, true);

        var white = new Color(0.80f, 0.98f, 1.0f);
        for (float z = 21; z > 7; z -= 6.5f)
            foreach (float x in mid) Strip(x - 0.8f, x + 0.8f, High - 0.05f, z, z + 2.4f, white, 0.085f, 0.10f);

        // solid lane dividers
        foreach (float x in new[] { -3f, 3f })
        {
            float a = x - 0.13f, b = x + 0.13f;
            Block(a, b, 0, 1.55f, 12.5f, 23.5f, new Color(0.26f, 0.33f, 0.335f), new Color(0.17f, 0.225f, 0.23f), new Color(0.44f, 0.54f, 0.55f));
            Edge(new(x < 0 ? b : a, 1.55f, 12.5f), new(x < 0 ? b : a, 1.55f, 23.5f), new Color(0.75f, 0.92f, 0.95f, 0.8f), 1.6f);
        }

        Haze(P(0, 1f, Far).Y + 14, 120, new Color(0.30f, 0.50f, 0.52f, 0.17f));
        Pad(-8.9f, -7.0f, 0.25f, 0.85f, 14.5f, true, lane[0]);
        Pad(-4.7f, -3.2f, 0.25f, 0.85f, 18f, false, lane[0]);
        Pad(3.2f, 4.9f, 1.15f, 1.75f, 18f, true, lane[2]);
        Pad(7.1f, 8.9f, 1.15f, 1.75f, 14.5f, false, lane[2]);

        // floor marker and the subject
        var c = P(0, 0, 14.2f);
        DrawSetTransform(c, 0, new Vector2(1, 0.26f));
        for (int i = 0; i < 2; i++) DrawArc(Vector2.Zero, (1.05f - i * 0.28f) / 14.2f * _f, 0, Mathf.Tau, 72, new Color(1f, 0.74f, 0.32f, 0.85f - 0.35f * i), 7 - 3 * i, true);
        DrawSetTransform(Vector2.Zero);
        Walker(0f, 14.2f, 1.84f, new Color(0.30f, 0.38f, 0.32f), new Color(0.60f, 0.80f, 0.82f), 0, 0.0f, 0.012f);
        Vignette();
    }

    private void Pad(float x0, float x1, float y0, float y1, float z, bool fromLeft, Color col)
    {
        float head = fromLeft ? x1 : x0, back = fromLeft ? x0 : x1;
        float h0 = fromLeft ? head - 0.45f : head, h1 = fromLeft ? head : head + 0.45f;
        float ym = (y0 + y1) / 2;
        Block(Mathf.Min(back, h0), Mathf.Max(back, h1), ym - 0.09f, ym + 0.09f, z + 0.25f, z + 0.45f, new Color(0.34f, 0.42f, 0.43f), new Color(0.25f, 0.31f, 0.32f), new Color(0.45f, 0.54f, 0.55f));
        Block(h0, h1, y0, y1, z, z + 0.7f, col.Darkened(0.12f), col.Darkened(0.42f), col.Lightened(0.25f));
        Front(h0 + 0.06f, h1 - 0.06f, y0 + 0.08f, y0 + 0.16f, z - 0.01f, new Color(0.03f, 0.05f, 0.05f), new Color(0.03f, 0.05f, 0.05f));
    }

    private void Vignette()
    {
        var k = new Color(0.004f, 0.012f, 0.016f, 0.72f);
        var o = Ng.A(k, 0);
        Ng.GradH(this, new Rect2(0, 0, Size.X * 0.30f, Size.Y), k, o);
        Ng.GradH(this, new Rect2(Size.X * 0.70f, 0, Size.X * 0.30f, Size.Y), o, k);
        Ng.GradV(this, new Rect2(0, 0, Size.X, Size.Y * 0.22f), k, o);
        Ng.GradV(this, new Rect2(0, Size.Y * 0.72f, Size.X, Size.Y * 0.28f), o, k);
    }
}
