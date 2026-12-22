using Godot;

namespace Nightglass;

/// <summary>Overhead services, wall dressing, armory and lighting of the Approach.</summary>
public partial class ApproachRoom
{
    private void BuildCeiling()
    {
        // Steel portal frames on the pillar grid.
        foreach (float z in new[] { -16f, -9f, -2f, 5f, 12f })
        {
            Trim.Box(V(0f, H - 0.03f, z), V(X, 0.03f, 0.17f), RoomPal.Graphite, 0.008f);
            Trim.Box(V(0f, H - 0.24f, z), V(X, 0.20f, 0.03f), RoomPal.Graphite, 0f);
            Trim.Box(V(0f, H - 0.46f, z), V(X, 0.025f, 0.17f), RoomPal.Graphite, 0.008f);
            foreach (int s in new[] { -1, 1 })
            {
                Metal.Box(V(s * (X - 0.07f), H * 0.5f, z), V(0.07f, H * 0.5f, 0.20f), RoomPal.Graphite, 0.012f);
                Trim.Box(V(s * (X - 0.15f), 0.75f, z), V(0.014f, 0.55f, 0.15f), RoomPal.Yellow, 0.004f);
                Trim.Box(V(s * (X - 0.45f), H - 0.62f, z), new Vector3(0.40f, 0.03f, 0.05f), RoomPal.Graphite, 0.006f);
            }
        }

        // Cable trays with bundled cables.
        foreach (float x in new[] { -4.1f, 4.1f })
        {
            const float y = 5.78f;
            foreach (int s in new[] { -1, 1 }) Trim.Box(V(x + s * 0.24f, y + 0.04f, Mid), V(0.012f, 0.055f, Len * 0.5f), RoomPal.Steel, 0f);
            for (float z = ZN + 0.4f; z < ZS; z += 0.6f) Trim.Box(V(x, y - 0.005f, z), V(0.24f, 0.01f, 0.025f), RoomPal.Steel, 0f);
            for (int i = 0; i < 5; i++)
                Trim.Cylinder(V(x - 0.17f + i * 0.083f, y + 0.04f, ZN), V(x - 0.17f + i * 0.083f, y + 0.04f, ZS), 0.022f + 0.008f * (i % 3), i == 2 ? RoomPal.L(0.45f, 0.22f, 0.07f) : RoomPal.Black, 6, false);
            for (float z = ZN + 1.9f; z < ZS; z += 3.5f)
                foreach (int s in new[] { -1, 1 }) Trim.Cylinder(V(x + s * 0.24f, y, z), V(x + s * 0.24f, H, z), 0.01f, RoomPal.SteelDark, 6, false);
        }

        // Process pipes on the west side, ventilation duct on the east side.
        Pipe(V(-9.45f, 5.35f, ZN), V(-9.45f, 5.35f, ZS), 0.17f, RoomPal.L(0.20f, 0.34f, 0.36f));
        Pipe(V(-9.62f, 4.93f, ZN), V(-9.62f, 4.93f, ZS), 0.085f, RoomPal.L(0.58f, 0.33f, 0.12f), 2.6f);
        Pipe(V(-9.05f, 5.62f, ZN), V(-9.05f, 5.62f, ZS), 0.06f, RoomPal.Steel, 4.1f);
        foreach (float z in new[] { -12.6f, 7.4f })
        {
            Pipe(V(-9.80f, 0f, z), V(-9.80f, 4.93f, z), 0.075f, RoomPal.L(0.58f, 0.33f, 0.12f), 1.9f);
            Trim.Cylinder(V(-9.80f, 1.75f, z), V(-9.62f, 1.75f, z), 0.03f, RoomPal.SteelDark, 8);
            for (int i = 0; i < 16; i++)
            {
                float a0 = Mathf.Tau * i / 16f, a1 = Mathf.Tau * (i + 1) / 16f;
                Trim.Cylinder(V(-9.62f, 1.75f + 0.13f * Mathf.Sin(a0), z + 0.13f * Mathf.Cos(a0)), V(-9.62f, 1.75f + 0.13f * Mathf.Sin(a1), z + 0.13f * Mathf.Cos(a1)), 0.014f, RoomPal.L(0.62f, 0.10f, 0.07f), 6, false);
            }
            Trim.Box(V(-9.62f, 1.75f, z), V(0.01f, 0.13f, 0.012f), RoomPal.L(0.62f, 0.10f, 0.07f), 0f);
            Trim.Box(V(-9.62f, 1.75f, z), V(0.01f, 0.012f, 0.13f), RoomPal.L(0.62f, 0.10f, 0.07f), 0f);
        }
        Trim.Box(V(9.38f, 5.50f, Mid), V(0.50f, 0.36f, Len * 0.5f), RoomPal.L(0.33f, 0.37f, 0.38f), 0.02f);
        for (float z = ZN + 1.2f; z < ZS; z += 2.4f)
        {
            Trim.Box(V(9.38f, 5.50f, z), V(0.53f, 0.39f, 0.03f), RoomPal.Graphite, 0.006f);
            if ((int)((z - ZN) / 2.4f) % 2 == 0) Vent(V(8.88f, 5.50f, z + 1.2f), RoomFace.West, 1.1f, 0.42f);
        }

        // Linear fixtures.
        float[] rows = { -17.6f, -12.5f, -5.5f, 1.5f, 8.5f, 14f };
        for (int i = 0; i < rows.Length; i++)
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 p = V(s * 2.75f, 5.55f, rows[i]);
                Trim.Box(p + V(0f, 0.05f, 0f), V(0.13f, 0.05f, 1.25f), RoomPal.Dark, 0.012f);
                foreach (int e in new[] { -1, 1 }) Trim.Cylinder(p + V(0f, 0.1f, e * 0.9f), V(p.X, H, p.Z + e * 0.9f), 0.012f, RoomPal.SteelDark, 6, false);
                bool faulty = (i == 2 && s < 0) || (i == 4 && s > 0);
                RoomGeo g = faulty ? new RoomGeo() : Glow;
                g.Box(p + V(0f, -0.012f, 0f), V(0.075f, 0.014f, 1.19f), RoomPal.E(RoomPal.CoolWhite, 5.2f), 0f);
                if (faulty) _flicker.Add((g.Commit(this, "FaultyTube", RoomMat.Make("room_glow"), false), null, 0f, i * 7 + s));
            }
    }

    private void BuildWalls()
    {
        // Big stencilled bay numbers on both long walls (between the frames).
        float[] bay = { 8.5f, 1.5f, -5.5f, -12.5f };
        for (int i = 0; i < bay.Length; i++)
        {
            Shell.Text("0" + (i + 1), V(-X + 0.006f, 3.05f, bay[i]), RoomFace.East, 1.55f, RoomPal.P(RoomPal.L(0.72f, 0.62f, 0.38f)), RoomGeo.Worn, 1f);
            Shell.Text("0" + (i + 5), V(X - 0.006f, 3.05f, bay[i]), RoomFace.West, 1.55f, RoomPal.P(RoomPal.L(0.45f, 0.70f, 0.74f)), RoomGeo.Worn, 1f);
        }

        // Exhaust fans in the east wall.
        foreach (float z in new[] { -7.9f, 3.9f })
        {
            Vector3 c = V(X - 0.02f, 4.25f, z);
            Trim.Box(c, V(0.03f, 0.52f, 0.52f), RoomPal.Graphite, 0.012f);
            Trim.Disc(c + V(-0.034f, 0f, 0f), Vector3.Left, 0.45f, RoomPal.Black, 28);
            Trim.Cylinder(c + V(-0.02f, 0f, 0f), c + V(-0.12f, 0f, 0f), 0.47f, RoomPal.SteelDark, 28, false);
            var blades = new RoomGeo();
            for (int k = 0; k < 6; k++)
            {
                var b = new Basis(Vector3.Back, Mathf.Tau * k / 6f);
                blades.Box(new Transform3D(b * new Basis(Vector3.Up, 0.55f), b * V(0f, 0.25f, 0f)), V(0.085f, 0.19f, 0.006f), RoomPal.SteelDark, 0f);
            }
            blades.Cylinder(V(0f, 0f, -0.03f), V(0f, 0f, 0.03f), 0.075f, RoomPal.Dark, 14);
            var fan = new Node3D { Name = "Fan", Transform = new Transform3D(RoomGeo.Facing(RoomFace.West), c + V(-0.075f, 0f, 0f)) };
            AddChild(fan);
            blades.Commit(fan, "Blades", RoomMat.Make("room_metal"), false);
            _fans.Add(fan);
            for (int k = -3; k <= 3; k++) Trim.Box(c + V(-0.125f, k * 0.12f, 0f), V(0.005f, 0.005f, Mathf.Sqrt(0.225f - k * k * 0.0144f)), RoomPal.SteelDark, 0f);
        }

        Vent(V(-X, 3.9f, 4.1f), RoomFace.East, 1.2f, 0.55f);
        Vent(V(-X, 3.9f, -3.2f), RoomFace.East, 1.2f, 0.55f);
        Vent(V(-X, 0.45f, -10.6f), RoomFace.East, 0.9f, 0.45f);
        Vent(V(X, 0.45f, 3.3f), RoomFace.West, 0.9f, 0.45f);

        HazardSign(V(-X, 2.05f, -10.6f), RoomFace.East, "QUARANTINE");
        HazardSign(V(-X, 2.05f, 3.2f), RoomFace.East, "MASKS ON");
        HazardSign(V(X, 2.05f, -10.6f), RoomFace.West, "BIOHAZARD");
        HazardSign(V(X, 2.05f, 3.3f), RoomFace.West, "WET FLOOR");
        HazardSign(V(X, 2.05f, 10.4f), RoomFace.West, "AUTHORIZED ONLY");

        // Junction boxes and conduits.
        foreach (int s in new[] { -1, 1 })
            foreach (float z in new[] { -14.6f, -3.9f, 10.3f })
            {
                if (s < 0 && z > 8f) continue;
                float wx = s * (X - 0.05f);
                Trim.Box(V(wx, 1.85f, z), V(0.05f, 0.26f, 0.18f), RoomPal.Graphite, 0.012f);
                Glow.Box(V(s * (X - 0.102f), 1.98f, z), V(0.004f, 0.016f, 0.05f), RoomPal.E(s < 0 ? RoomPal.Amber : RoomPal.Cyan, 3f), 0f);
                Trim.Cylinder(V(wx, 2.1f, z), V(wx, 5.2f, z), 0.022f, RoomPal.SteelDark, 8, false);
            }

        // Hanging quarantine banner across the hall, high enough to stay out of the sight line to the shutters.
        const float bz = -6.2f, by = 5.52f;
        foreach (int s in new[] { -1, 1 })
        {
            Trim.Cylinder(V(s * 2.1f, by + 0.38f, bz), V(s * 2.1f, H, bz), 0.014f, RoomPal.SteelDark, 6, false);
            Stripe.Box(V(s * 2.24f, by, bz), V(0.24f, 0.36f, 0.032f), RoomPal.Yellow, 0.008f);
            RoomFace f = s > 0 ? RoomFace.South : RoomFace.North;
            Glow.Text("QUARANTINE", V(0f, by + 0.02f, bz + s * 0.034f), f, 0.40f, RoomPal.E(RoomPal.Amber, 4.4f), null, 0.95f);
        }
        Trim.Box(V(0f, by, bz), V(2.0f, 0.36f, 0.03f), RoomPal.Black, 0.012f);

        // South wall behind the start: sealed access door and sector number.
        Trim.Box(V(3.6f, 1.45f, ZS - 0.05f), V(1.25f, 1.45f, 0.05f), RoomPal.Graphite, 0.02f);
        foreach (int s in new[] { -1, 1 })
        {
            Trim.Box(V(3.6f + s * 0.58f, 1.38f, ZS - 0.11f), V(0.55f, 1.33f, 0.02f), RoomPal.TealDeep, 0.015f);
            Stripe.Box(V(3.6f + s * 1.32f, 1.45f, ZS - 0.06f), V(0.08f, 1.45f, 0.07f), RoomPal.Yellow, 0.01f);
        }
        Stripe.Box(V(3.6f, 2.98f, ZS - 0.06f), V(1.40f, 0.08f, 0.07f), RoomPal.Yellow, 0.01f);
        Glow.Text("SEALED", V(3.6f, 3.32f, ZS - 0.02f), RoomFace.North, 0.26f, RoomPal.E(RoomPal.Red, 4f));
        Shell.Text("SECTOR N-7", V(-3.2f, 3.4f, ZS - 0.006f), RoomFace.North, 0.95f, RoomPal.P(RoomPal.OffWhite), RoomGeo.Worn);
    }

    private void BuildLights()
    {
        Color cool = new(0.80f, 0.93f, 1f), sodium = new(1f, 0.66f, 0.32f), teal = new(0.55f, 0.90f, 1f), warm = new(1f, 0.82f, 0.60f);

        // Shadowed key lights: spawn block, mid hall, start area, plus two raking floods for colour.
        Spot(V(0f, 6.2f, -12.6f), V(0f, 0f, -15.8f), cool, 18f, 16f, 64f, true, 1.3f);
        Spot(V(0f, 6.2f, -3.2f), V(0f, 0f, -3.6f), warm, 12.5f, 14f, 62f, true, 1.5f);
        Spot(V(0.3f, 6.2f, 8.2f), V(0f, 0f, 8.0f), new Color(0.90f, 0.95f, 1f), 11f, 14f, 64f, true, 1.0f);
        Spot(V(-9.3f, 4.6f, -7.2f), V(-0.5f, 0.4f, -10.5f), sodium, 17f, 17f, 46f, true, 2.4f).LightSpecular = 0f;
        Spot(V(9.3f, 4.6f, 2.2f), V(0.5f, 0.4f, -2.2f), teal, 12.5f, 17f, 46f, true, 2.2f).LightSpecular = 0f;

        foreach (var (p, c) in new[] { (V(-9.3f, 4.6f, -7.2f), RoomPal.Amber), (V(9.3f, 4.6f, 2.2f), RoomPal.Cyan) })
        {
            float s = Mathf.Sign(p.X);
            Trim.Box(p + V(s * 0.10f, 0f, 0f), V(0.13f, 0.17f, 0.24f), RoomPal.Dark, 0.02f);
            Trim.Box(p + V(s * 0.42f, 0f, 0f), V(0.28f, 0.03f, 0.04f), RoomPal.SteelDark, 0.006f);
            Glow.Box(p + V(-s * 0.036f, -0.01f, 0f), V(0.006f, 0.13f, 0.20f), RoomPal.E(c, 7f), 0f);
        }

        // Unshadowed fills.
        Omni(V(-6.4f, 4.4f, -17.6f), sodium, 2.8f, 7.5f);
        Omni(V(6.6f, 4.4f, -16.8f), teal, 2.8f, 8f);
        Omni(V(-8.2f, 3.4f, 1.5f), sodium, 1.8f, 7.5f);
        Omni(V(8.2f, 3.6f, 8.6f), teal, 1.8f, 7.5f);
        Omni(V(-4.75f, 2.35f, 11.4f), new Color(0.72f, 0.94f, 1f), 1.9f, 4.2f, 0.5f);
        Omni(V(-2.2f, 2.3f, 11.4f), sodium, 0.9f, 3.0f, 0.4f);
        _flicker.Add((_flicker[1].Mesh, Omni(V(2.75f, 5.2f, 8.5f), cool, 1.3f, 6f), 1.3f, _flicker[1].Seed));

        MakeEnvironment(new Color(0.46f, 0.65f, 0.72f), 0.42f, 0.0135f, new Color(0.72f, 0.84f, 0.88f), 1.3f);
    }
}
