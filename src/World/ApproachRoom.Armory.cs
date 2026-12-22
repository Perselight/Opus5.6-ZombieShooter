using Godot;

namespace Nightglass;

/// <summary>The armory: counter, caged rack wall and simplified gun silhouettes.</summary>
public partial class ApproachRoom
{
    private static readonly Color Gun = RoomPal.L(0.13f, 0.145f, 0.155f), GunLight = RoomPal.L(0.36f, 0.39f, 0.40f, 1f), Wood = RoomPal.L(0.40f, 0.22f, 0.11f), Tan = RoomPal.L(0.42f, 0.37f, 0.27f);

    private void BuildArmory()
    {
        // Counter (solid): 1.1 deep, 1.05 high, 3.4 long, long side towards +X.
        Vector3 c = V(-3.3f, 0.525f, 11.4f), h = V(0.55f, 0.525f, 1.7f);
        Solid(c, h);
        Metal.Box(V(c.X - 0.012f, 0.50f, c.Z), V(0.528f, 0.50f, 1.69f), RoomPal.TealDeep, 0.015f);
        Metal.Box(V(c.X, 1.02f, c.Z), V(0.55f, 0.03f, 1.70f), RoomPal.SteelDark, 0.012f);
        Trim.Box(V(c.X, 0.07f, c.Z), V(0.545f, 0.07f, 1.695f), RoomPal.Black, 0.01f);
        foreach (float z in new[] { 9.74f, 10.62f, 12.18f, 13.06f }) Metal.Box(V(-2.768f, 0.53f, z), V(0.018f, 0.42f, 0.035f), RoomPal.Graphite, 0.006f);
        foreach (var (z, w) in new[] { (10.18f, 0.36f), (11.4f, 0.70f), (12.62f, 0.36f) })
            Trim.Box(V(-2.782f, 0.52f, z), V(0.006f, 0.28f, w), RoomPal.L(0.15f, 0.29f, 0.31f), 0.006f);
        Glow.Box(V(-2.757f, 0.955f, c.Z), V(0.005f, 0.012f, 1.66f), RoomPal.E(RoomPal.Amber, 5f), 0f);
        Stripe.Box(V(-2.764f, 0.185f, c.Z), V(0.012f, 0.045f, 1.68f), RoomPal.Yellow, 0.004f);
        Trim.Text("WEAPON ISSUE", V(-2.774f, 0.60f, c.Z), RoomFace.East, 0.135f, RoomPal.Amber);
        Trim.Text("CLEAR  -  SAFE  -  SIGN", V(-2.774f, 0.40f, c.Z), RoomFace.East, 0.07f, RoomPal.OffWhite);

        // Cage: side fences (solid), corner posts, header with the sign.
        foreach (float z in new[] { 9.64f, 13.16f })
        {
            Solid(V(-6.65f, 1.55f, z), V(3.35f, 1.55f, 0.06f));
            foreach (float px in new[] { -9.94f, -7.9f, -5.75f, -3.36f }) Metal.Box(V(px, 1.55f, z), V(0.05f, 1.55f, 0.05f), RoomPal.Graphite, 0.01f);
            foreach (float y in new[] { 0.06f, 1.12f, 3.05f }) Metal.Box(V(-6.65f, y, z), V(3.34f, 0.045f, 0.045f), RoomPal.Graphite, 0.01f);
            Trim.Box(V(-6.65f, 0.58f, z), V(3.28f, 0.44f, 0.012f), RoomPal.TealDeep, 0.004f);
            RoomFace f = z < 11f ? RoomFace.North : RoomFace.South;
            Wire.Rect(V(-6.65f, 2.06f, z), 6.6f, 1.88f, f, RoomPal.L(0.42f, 0.47f, 0.48f, 1f));
            float side = z < 11f ? -1f : 1f;
            Trim.Text("ARMORY", V(-6.825f, 0.60f, z + side * 0.016f), f, 0.38f, RoomPal.Amber);
            Stripe.Box(V(-6.65f, 0.17f, z), V(3.28f, 0.05f, 0.016f), RoomPal.Yellow, 0.004f);
        }
        Metal.Box(V(-3.36f, 2.86f, 11.4f), V(0.09f, 0.30f, 1.82f), RoomPal.Dark, 0.02f);
        Trim.Box(V(-3.262f, 2.86f, 11.4f), V(0.012f, 0.25f, 1.72f), RoomPal.Black, 0.006f);
        Glow.Text("ARMORY", V(-3.246f, 2.86f, 11.4f), RoomFace.East, 0.34f, RoomPal.E(RoomPal.Amber, 5.5f), null, 1.05f);
        foreach (int s in new[] { -1, 1 })
        {
            Glow.Box(V(-3.248f, 2.86f + s * 0.235f, 11.4f), V(0.004f, 0.009f, 1.66f), RoomPal.E(RoomPal.Amber, 3f), 0f);
            Glow.Box(V(-3.248f, 2.86f, 11.4f + s * 1.66f), V(0.004f, 0.235f, 0.009f), RoomPal.E(RoomPal.Amber, 3f), 0f);
        }
        Glow.Box(V(-3.40f, 2.545f, 11.4f), V(0.05f, 0.008f, 1.6f), RoomPal.E(RoomPal.CoolWhite, 4.5f), 0f);
        // Blade sign, readable while walking along the hall.
        Trim.Box(V(-3.02f, 3.42f, 9.60f), V(0.42f, 0.20f, 0.035f), RoomPal.Black, 0.012f);
        Trim.Box(V(-3.36f, 3.42f, 9.60f), V(0.03f, 0.36f, 0.03f), RoomPal.SteelDark, 0.006f);
        Glow.Text("ARMORY", V(-3.02f, 3.42f, 9.637f), RoomFace.South, 0.15f, RoomPal.E(RoomPal.Amber, 5f), null, 0.95f);
        Glow.Text("ARMORY", V(-3.02f, 3.42f, 9.563f), RoomFace.North, 0.15f, RoomPal.E(RoomPal.Amber, 5f), null, 0.95f);

        // Rack wall (solid) with a lit peg board.
        const float rx = -5.60f;
        Solid(V(rx - 0.10f, 1.5f, 11.4f), V(0.10f, 1.5f, 1.70f));
        Metal.Box(V(rx - 0.10f, 1.5f, 11.4f), V(0.095f, 1.5f, 1.70f), RoomPal.Graphite, 0.012f);
        Trim.Box(V(rx + 0.002f, 1.86f, 11.4f), V(0.008f, 1.02f, 1.60f), RoomPal.L(0.50f, 0.58f, 0.59f), 0.004f, false);
        for (int i = 0; i < 5; i++) Trim.Box(V(rx + 0.018f, 1.06f + i * 0.40f, 11.4f), V(0.010f, 0.007f, 1.60f), RoomPal.Graphite, 0.002f);
        Glow.Box(V(rx + 0.07f, 2.93f, 11.4f), V(0.03f, 0.012f, 1.60f), RoomPal.E(RoomPal.CoolWhite, 6f), 0f);
        Trim.Box(V(rx + 0.07f, 2.965f, 11.4f), V(0.07f, 0.024f, 1.64f), RoomPal.Dark, 0.004f);

        Lmg(Hang(rx + 0.055f, 2.62f, 11.45f));
        Rifle(Hang(rx + 0.06f, 2.24f, 12.20f), Wood, 1f);
        Rifle(Hang(rx + 0.06f, 2.24f, 10.70f), Gun, 1.10f);
        Rifle(Hang(rx + 0.06f, 1.83f, 12.20f), Gun, 1f);
        Rifle(Hang(rx + 0.06f, 1.83f, 10.70f), Wood, 1f);
        for (int i = 0; i < 7; i++)
        {
            Transform3D t = Hang(rx + 0.05f, 1.44f, 12.72f - i * 0.44f, 1.35f);
            if (i % 3 == 1) Revolver(t); else Pistol(t);
        }

        // Shelf with ammunition below the rack.
        Metal.Box(V(rx + 0.20f, 0.90f, 11.4f), V(0.20f, 0.02f, 1.64f), RoomPal.SteelDark, 0.006f);
        for (int i = 0; i < 8; i++)
        {
            float z = 9.98f + i * 0.405f;
            Color col = i % 3 == 0 ? RoomPal.Olive : i % 3 == 1 ? Tan : RoomPal.L(0.24f, 0.32f, 0.33f);
            AmmoBox(V(rx + 0.20f, 0.92f, z), col, 0.15f);
        }
        for (int i = 0; i < 3; i++)
        {
            Vector3 p = V(-4.75f, 0.24f, 10.15f + i * 0.92f);
            Metal.Box(p, V(0.26f, 0.24f, 0.40f), i == 1 ? Tan : RoomPal.Olive, 0.02f);
            Trim.Box(p + V(0f, 0.12f, 0f), V(0.268f, 0.02f, 0.408f), RoomPal.Dark, 0.005f);
        }

        // Counter top: terminal, cleaning mat with a pistol, ammunition, lamp.
        var term = new Transform3D(new Basis(Vector3.Up, 0.28f), V(-3.45f, 1.05f, 12.55f));
        Trim.Box(At(term, 0f, 0.02f, 0f), V(0.13f, 0.02f, 0.17f), RoomPal.Dark, 0.008f);
        Trim.Box(At(term, -0.05f, 0.14f, 0f), V(0.02f, 0.11f, 0.03f), RoomPal.Dark, 0.006f);
        Trim.Box(At(term, 0f, 0.33f, 0f), V(0.03f, 0.18f, 0.29f), RoomPal.Dark, 0.012f);
        Screen.Rect(new Transform3D(term.Basis * RoomGeo.Facing(RoomFace.East), term * V(0.032f, 0.335f, 0f)), 0.53f, 0.31f, RoomPal.White, null, true);
        Trim.Box(At(term, 0.20f, 0.012f, 0f), V(0.075f, 0.010f, 0.21f), RoomPal.Black, 0.004f);
        Trim.Box(V(-3.25f, 1.055f, 11.35f), V(0.24f, 0.005f, 0.36f), RoomPal.L(0.10f, 0.25f, 0.26f), 0.002f);
        var flat = new Basis(Vector3.Up, 1.35f) * new Basis(Vector3.Right, -Mathf.Pi * 0.5f);
        Pistol(new Transform3D(flat, V(-3.22f, 1.075f, 11.42f)));
        AmmoBox(V(-3.42f, 1.05f, 10.38f), RoomPal.Olive, 0.15f);
        AmmoBox(V(-3.40f, 1.05f, 10.02f), Tan, 0.13f);
        for (int i = 0; i < 6; i++) Trim.Cylinder(V(-3.02f, 1.05f, 10.22f + i * 0.035f), V(-3.02f, 1.10f, 10.22f + i * 0.035f), 0.007f, RoomPal.L(0.80f, 0.58f, 0.22f, 1f), 8);

        // Stores behind the rack wall.
        for (int i = 0; i < 3; i++)
        {
            float x = -8.9f + i * 1.05f;
            Metal.Box(V(x, 0.45f, 12.2f), V(0.45f, 0.45f, 0.50f), i == 1 ? RoomPal.L(0.19f, 0.32f, 0.33f) : RoomPal.Olive, 0.02f);
            if (i != 2) Metal.Box(V(x + 0.05f, 1.22f, 12.2f), V(0.40f, 0.32f, 0.42f), Tan, 0.02f);
        }
    }

    /// <summary>Frame on the peg board: local +X runs along the gun towards the muzzle (north), +Y up, +Z out of the wall.</summary>
    private static Transform3D Hang(float x, float y, float z, float k = 1.22f) => new(new Basis(Vector3.Forward * k, Vector3.Up * k, Vector3.Right * k), V(x, y, z));

    private void AmmoBox(Vector3 foot, Color col, float h)
    {
        Metal.Box(foot + V(0f, h * 0.5f, 0f), V(0.085f, h * 0.5f, 0.14f), col, 0.008f);
        Trim.Box(foot + V(0f, h * 0.86f, 0f), V(0.088f, 0.008f, 0.143f), RoomPal.Dark, 0.002f);
        Trim.Box(foot + V(0f, h + 0.012f, 0f), V(0.012f, 0.012f, 0.05f), RoomPal.Dark, 0.003f);
        Trim.Rect(foot + V(0.0865f, h * 0.42f, 0f), 0.16f, 0.03f, RoomFace.East, RoomPal.Amber, RoomGeo.NoEdge);
    }

    private void Part(in Transform3D t, float x, float y, float hx, float hy, float hz, Color c, float rot = 0f, float bevel = 0.004f)
        => Trim.Box(new Transform3D(t.Basis * new Basis(Vector3.Back, rot), t * V(x, y, 0f)), V(hx, hy, hz), c, bevel, false);

    private void Rod(in Transform3D t, float x0, float x1, float y, float r, Color c)
        => Trim.Cylinder(t * V(x0, y, 0f), t * V(x1, y, 0f), r * t.Basis.X.Length(), c, 10);

    private void Rifle(in Transform3D t, Color furniture, float k)
    {
        Part(t, 0f, 0f, 0.15f * k, 0.030f * k, 0.018f, Gun);
        Part(t, 0.01f, 0.034f * k, 0.13f * k, 0.012f, 0.016f, Gun);
        Part(t, -0.265f * k, -0.032f, 0.125f * k, 0.030f, 0.015f, furniture, 0.16f, 0.01f);
        Part(t, -0.10f, -0.075f, 0.018f, 0.050f, 0.013f, furniture, 0.30f, 0.006f);
        Part(t, 0.215f * k, 0.004f, 0.075f * k, 0.024f, 0.018f, furniture, 0f, 0.008f);
        Rod(t, 0.12f, 0.53f * k, 0.006f, 0.008f * k, GunLight);
        Rod(t, 0.12f, 0.36f * k, 0.034f, 0.007f, GunLight);
        Rod(t, 0.50f * k, 0.555f * k, 0.006f, 0.012f * k, Gun);
        Part(t, 0.47f * k, 0.036f, 0.006f, 0.026f, 0.005f, Gun);
        Part(t, 0.10f * k, 0.052f, 0.014f, 0.010f, 0.008f, Gun);
        for (int i = 0; i < 4; i++)
        {
            float a = i * 0.17f;
            Part(t, 0.055f + i * i * 0.0085f, -0.052f - i * 0.040f, 0.024f * k, 0.025f, 0.011f, RoomPal.SteelDark, a, 0.003f);
        }
    }

    private void Lmg(in Transform3D t)
    {
        Part(t, 0f, 0f, 0.20f, 0.048f, 0.024f, Gun);
        Part(t, 0.03f, 0.056f, 0.13f, 0.012f, 0.022f, Gun);
        Part(t, -0.30f, -0.010f, 0.115f, 0.045f, 0.016f, Gun, 0.05f, 0.01f);
        Part(t, -0.13f, -0.095f, 0.020f, 0.052f, 0.014f, Gun, 0.28f, 0.006f);
        Part(t, 0.02f, -0.115f, 0.075f, 0.070f, 0.030f, RoomPal.Olive, 0f, 0.008f);
        Part(t, 0.30f, 0.0f, 0.10f, 0.030f, 0.022f, Gun, 0f, 0.008f);
        Rod(t, 0.20f, 0.70f, 0.018f, 0.012f, GunLight);
        Rod(t, 0.66f, 0.73f, 0.018f, 0.018f, Gun);
        Part(t, 0.10f, 0.095f, 0.075f, 0.008f, 0.006f, Gun);
        Part(t, 0.46f, -0.06f, 0.11f, 0.006f, 0.008f, RoomPal.SteelDark, 0.45f);
        Part(t, 0.58f, 0.045f, 0.006f, 0.024f, 0.005f, Gun);
    }

    private void Pistol(in Transform3D t)
    {
        Part(t, 0.01f, 0.012f, 0.095f, 0.015f, 0.013f, Gun);
        Part(t, 0f, -0.010f, 0.080f, 0.010f, 0.012f, RoomPal.SteelDark);
        Part(t, -0.060f, -0.062f, 0.021f, 0.050f, 0.013f, Gun, 0.22f, 0.006f);
        Part(t, 0.004f, -0.034f, 0.026f, 0.004f, 0.005f, Gun);
        Part(t, 0.030f, -0.024f, 0.003f, 0.012f, 0.005f, Gun);
    }

    private void Revolver(in Transform3D t)
    {
        Color silver = RoomPal.L(0.62f, 0.65f, 0.66f, 1f);
        Rod(t, 0.02f, 0.20f, 0.018f, 0.012f, silver);
        Part(t, 0.11f, 0.002f, 0.085f, 0.008f, 0.008f, silver);
        Rod(t, -0.035f, 0.022f, 0.006f, 0.026f, silver);
        Part(t, -0.02f, 0.004f, 0.045f, 0.028f, 0.010f, silver);
        Part(t, -0.085f, -0.050f, 0.019f, 0.050f, 0.014f, Wood, 0.42f, 0.007f);
        Part(t, -0.015f, -0.040f, 0.024f, 0.004f, 0.005f, silver);
    }
}
