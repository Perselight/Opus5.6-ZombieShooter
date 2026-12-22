using System.Collections.Generic;
using Godot;

namespace Nightglass;

/// <summary>THE APPROACH: a 20 x 36 m quarantine hall with three numbered shutters in the north and the armory by the start.</summary>
public partial class ApproachRoom : FacilityRoom
{
    private const float X = 10f, ZN = -20f, ZS = 16f, H = 6.5f, Mid = (ZN + ZS) * 0.5f, Len = ZS - ZN;
    private static readonly float[] Bays = { -5.5f, 0f, 5.5f };
    private static readonly Color[] BayColor = { RoomPal.Amber, RoomPal.CoolWhite, RoomPal.Cyan };
    private static readonly float[] PillarZ = { 5f, -2f, -9f };

    private readonly RoomGeo _stencil = new();
    private readonly List<(MeshInstance3D Mesh, OmniLight3D Light)> _beacons = new();
    private readonly List<(MeshInstance3D Mesh, Light3D Light, float Energy, int Seed)> _flicker = new();
    private readonly List<Node3D> _fans = new();

    internal override void Construct()
    {
        Layout.Title = "THE APPROACH";
        Layout.PlayerSpawn = V(0f, 0f, 12f);
        Layout.PlayerYaw = 0f;
        Layout.Playable = new Aabb(V(-X, 0f, ZN), V(2f * X, H, Len));
        Layout.HasShop = true;
        Layout.ShopCounter = V(-3.3f, 0f, 11.4f);
        Layout.OpeningSpawns = new[] { V(-5f, 0f, -15f), V(0f, 0f, -15.5f), V(5f, 0f, -15f) };

        BeginColliders();
        ShellColliders(Layout.Playable);
        BuildShell();
        BuildShutters();
        BuildFloor();
        BuildPillars();
        BuildCover();
        BuildArmory();
        BuildCeiling();
        BuildWalls();
        BuildLights();

        CommitBatches(
            RoomMat.Make("room_concrete", ("base_color", new Color(0.37f, 0.425f, 0.44f)), ("panel", new Vector2(3.5f, 1.625f)), ("panel_offset", new Vector2(2f, 0f))),
            RoomMat.Make("room_floor", ("base_color", new Color(0.285f, 0.33f, 0.345f)), ("slab", new Vector2(3.5f, 3.5f)), ("slab_offset", new Vector2(1.75f, 2f)), ("wetness", 0.62f), ("rough_dry", 0.36f), ("relief_strength", 0.075f)),
            new Color(0.30f, 0.95f, 1f));
        _stencil.Commit(this, "ShutterPaint", RoomMat.Make("room_metal", ("edge_wear", 0f), ("gloss", 0.3f), ("slat_pitch", 4.42f / 38f), ("slat_origin", 0.2f),
            ("under_color", new Color(0.24f, 0.30f, 0.315f)), ("flake", 1f)), false);
        Probe(Layout.Playable);
    }

    private static Transform3D At(in Transform3D t, float x, float y, float z) => new(t.Basis, t * new Vector3(x, y, z));

    private void BuildShell()
    {
        Color ceil = RoomPal.L(0.62f, 0.64f, 0.66f);
        Shell.Rect(V(-X, H * 0.5f, Mid), Len, H, RoomFace.East, RoomPal.White);
        Shell.Rect(V(X, H * 0.5f, Mid), Len, H, RoomFace.West, RoomPal.White);
        Shell.Rect(V(0f, H * 0.5f, ZS), 2f * X, H, RoomFace.North, RoomPal.White);
        Shell.Rect(V(0f, H, Mid), 2f * X, Len, RoomFace.Down, ceil);
        float[] piers = { -10f, -7.5f, -3.5f, -2f, 2f, 3.5f, 7.5f, 10f };
        for (int i = 0; i < 8; i += 2)
            Shell.Rect(V((piers[i] + piers[i + 1]) * 0.5f, H * 0.5f, ZN), piers[i + 1] - piers[i], H, RoomFace.South, RoomPal.White);
        foreach (float cx in Bays)
        {
            Shell.Rect(V(cx, (4.6f + H) * 0.5f, ZN), 4f, H - 4.6f, RoomFace.South, RoomPal.White);
            Shell.Rect(V(cx - 2f, 2.3f, ZN - 0.2f), 0.4f, 4.6f, RoomFace.East, RoomPal.White);
            Shell.Rect(V(cx + 2f, 2.3f, ZN - 0.2f), 0.4f, 4.6f, RoomFace.West, RoomPal.White);
            Shell.Rect(V(cx, 4.6f, ZN - 0.2f), 4f, 0.4f, RoomFace.Down, RoomPal.White);
        }

        // Painted wainscot with a contrasting illuminated trim line: amber on the west side, cyan on the east side.
        Vector2 matte = new(0f, 0.3f);
        Color band = RoomPal.P(RoomPal.TealDeep), line = RoomPal.P(RoomPal.OffWhite);
        foreach (int s in new[] { -1, 1 })
        {
            RoomFace f = s < 0 ? RoomFace.East : RoomFace.West;
            Shell.Rect(V(s * (X - 0.004f), 0.575f, Mid), Len, 1.15f, f, band, matte);
            Shell.Rect(V(s * (X - 0.005f), 1.17f, Mid), Len, 0.05f, f, line, matte);
            Color c = s < 0 ? RoomPal.Amber : RoomPal.Cyan;
            Trim.Box(V(s * (X - 0.02f), 1.31f, Mid), V(0.022f, 0.05f, Len * 0.5f), RoomPal.Dark, 0.006f);
            Glow.Box(V(s * (X - 0.042f), 1.31f, Mid), V(0.006f, 0.014f, Len * 0.5f), RoomPal.E(c, 3.4f), 0f);
        }
        Shell.Rect(V(0f, 0.575f, ZS - 0.004f), 2f * X, 1.15f, RoomFace.North, band, matte);
        Shell.Rect(V(0f, 1.17f, ZS - 0.005f), 2f * X, 0.05f, RoomFace.North, line, matte);
        for (int i = 0; i < 8; i += 2)
        {
            float cx = (piers[i] + piers[i + 1]) * 0.5f, w = piers[i + 1] - piers[i];
            Shell.Rect(V(cx, 0.575f, ZN + 0.004f), w, 1.15f, RoomFace.South, band, matte);
            Shell.Rect(V(cx, 1.17f, ZN + 0.005f), w, 0.05f, RoomFace.South, line, matte);
        }
        foreach (int s in new[] { -1, 1 })
        {
            Metal.Box(V(s * (X - 0.03f), 0.06f, Mid), V(0.03f, 0.06f, Len * 0.5f), RoomPal.Dark, 0.008f);
            Trim.Box(V(s * (X - 0.05f), H - 0.06f, Mid), V(0.05f, 0.06f, Len * 0.5f), RoomPal.Dark, 0.01f);
        }
    }

    private void BuildShutters()
    {
        Color curtain = RoomPal.L(0.24f, 0.30f, 0.315f);
        for (int i = 0; i < 3; i++)
        {
            float cx = Bays[i];
            Color c = BayColor[i];
            string n = (i + 1).ToString();
            Trim.Curtain(cx - 1.99f, cx + 1.99f, 0.2f, 4.62f, ZN - 0.26f, 4.42f / 38f, 0.045f, curtain);
            _stencil.Text(n, V(cx, 2.55f, ZN - 0.232f), RoomFace.South, 2.5f, RoomPal.L(0.78f, 0.84f, 0.82f), null, 1.0f);
            _stencil.Rect(V(cx, 0.72f, ZN - 0.232f), 3.96f, 0.10f, RoomFace.South, c, RoomGeo.NoEdge);
            _stencil.Rect(V(cx, 4.28f, ZN - 0.232f), 3.96f, 0.10f, RoomFace.South, c, RoomGeo.NoEdge);
            Stripe.Box(V(cx, 0.1f, ZN - 0.20f), V(1.98f, 0.1f, 0.05f), RoomPal.Yellow, 0.015f);
            Trim.Box(V(cx, 0.012f, ZN - 0.1f), V(2.0f, 0.012f, 0.22f), RoomPal.Steel, 0.005f);

            foreach (int s in new[] { -1, 1 })
            {
                Stripe.Box(V(cx + s * 2.14f, 2.37f, ZN - 0.02f), V(0.14f, 2.37f, 0.12f), RoomPal.Yellow, 0.015f);
                Trim.Box(V(cx + s * 1.965f, 2.3f, ZN - 0.12f), V(0.035f, 2.3f, 0.10f), RoomPal.SteelDark, 0.008f);
                Glow.Box(V(cx + s * 2.31f, 2.37f, ZN + 0.025f), V(0.012f, 2.3f, 0.012f), RoomPal.E(c, 3.0f), 0f);
            }
            Stripe.Box(V(cx, 4.76f, ZN - 0.02f), V(2.28f, 0.14f, 0.12f), RoomPal.Yellow, 0.015f);

            // Illuminated number above the door.
            Trim.Box(V(cx, 5.66f, ZN + 0.07f), V(0.98f, 0.66f, 0.09f), RoomPal.Black, 0.02f);
            Trim.Box(V(cx, 5.66f, ZN + 0.10f), V(0.92f, 0.60f, 0.075f), RoomPal.Dark, 0.02f);
            Glow.Text(n, V(cx, 5.66f, ZN + 0.18f), RoomFace.South, 0.94f, RoomPal.E(c, 5.2f), null, 1.0f);
            foreach (int s in new[] { -1, 1 })
            {
                Glow.Box(V(cx + s * 0.86f, 5.66f, ZN + 0.18f), V(0.012f, 0.52f, 0.006f), RoomPal.E(c, 2.6f), 0f);
                Glow.Box(V(cx, 5.66f + s * 0.54f, ZN + 0.18f), V(0.86f, 0.012f, 0.006f), RoomPal.E(c, 2.6f), 0f);
            }

            var dome = new RoomGeo();
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 p = V(cx + s * 1.55f, 5.28f, ZN);
                Trim.Cylinder(p, p + V(0f, 0f, 0.10f), 0.13f, RoomPal.Dark, 16);
                dome.Dome(p + V(0f, 0f, 0.10f), Vector3.Back, 0.10f, 0.12f, RoomPal.E(RoomPal.L(1f, 0.55f, 0.10f), 6f));
                for (int k = 0; k < 3; k++)
                    Trim.Box(V(p.X + (k - 1) * 0.075f, p.Y, ZN + 0.17f), V(0.006f, 0.115f, 0.075f), RoomPal.Dark, 0f);
            }
            MeshInstance3D mesh = dome.Commit(this, "Beacon" + n, RoomMat.Make("room_glow"), false);
            _beacons.Add((mesh, Omni(V(cx, 5.1f, ZN + 0.9f), new Color(1f, 0.58f, 0.18f), 1.4f, 4.2f, 0.2f)));
        }

        // Control boxes and signs on the piers.
        foreach (float px in new[] { -2.75f, 2.75f })
        {
            Metal.Box(V(px, 1.62f, ZN + 0.06f), V(0.24f, 0.33f, 0.06f), RoomPal.Graphite, 0.015f);
            Screen.Rect(V(px, 1.76f, ZN + 0.123f), 0.34f, 0.22f, RoomFace.South, RoomPal.White, null, true);
            Glow.Box(V(px - 0.12f, 1.52f, ZN + 0.122f), V(0.022f, 0.022f, 0.006f), RoomPal.E(RoomPal.Red, 4f), 0f);
            Glow.Box(V(px, 1.52f, ZN + 0.122f), V(0.022f, 0.022f, 0.006f), RoomPal.E(RoomPal.Amber, 3f), 0f);
            Trim.Text("LOCKED", V(px, 1.40f, ZN + 0.123f), RoomFace.South, 0.055f, RoomPal.OffWhite);
            Trim.Cylinder(V(px, 1.95f, ZN + 0.05f), V(px, H, ZN + 0.05f), 0.03f, RoomPal.SteelDark, 8);
        }
        HazardSign(V(-8.75f, 2.35f, ZN), RoomFace.South, "BIOHAZARD", 0.95f);
        HazardSign(V(8.75f, 2.35f, ZN), RoomFace.South, "MOVING DOORS", 0.95f);
    }

    private void HazardFloor(float x0, float z0, float x1, float z1, Color c, float w = 0.28f)
    {
        float d = z1 - z0;
        for (float x = x0; x + w + d <= x1 + 0.001f; x += w * 2f)
            Floor.FloorQuad(new(x, z1), new(x + w, z1), new(x + w + d, z0), new(x + d, z0), RoomPal.P(c), 0f, 1f);
        Floor.FloorRect(x0, z0 - 0.05f, x1, z0, RoomPal.P(c));
        Floor.FloorRect(x0, z1, x1, z1 + 0.05f, RoomPal.P(c));
    }

    private void BuildFloor()
    {
        Floor.FloorRect(-X, ZN - 0.5f, X, ZS, new Color(0f, 0f, 0f, 0f), 0f, 0f, 0f);

        for (int i = 0; i < 3; i++)
        {
            float cx = Bays[i];
            Color c = BayColor[i];
            HazardFloor(cx - 1.95f, -19.75f, cx + 1.95f, -19.25f, RoomPal.Yellow);
            var o = new Vector2(cx, -17.55f);
            Floor.FloorArc(o, 1.16f, 1.27f, RoomPal.P(c), 0.9f, 0.3f);
            Floor.Text((i + 1).ToString(), V(cx, 0.005f, o.Y), RoomFace.Up, 1.45f, RoomPal.P(c), new Vector2(0.8f, 0.35f), 1f);
            Vector3 sp = Layout.OpeningSpawns[i];
            Floor.FloorArc(new(sp.X, sp.Z), 0.50f, 0.54f, RoomPal.P(c), 0.5f, 0.4f, seg: 48);
        }

        // Lane edges run from every shutter and merge into the central corridor.
        Color amber = RoomPal.P(RoomPal.Amber), white = RoomPal.P(RoomPal.CoolWhite), cyan = RoomPal.P(RoomPal.Cyan);
        const float lane = 0.075f;
        Floor.FloorPath([new(-7.45f, -19.2f), new(-7.45f, -13.6f), new(-2.62f, -8.2f)], lane, amber, 1.1f, 0.25f);
        Floor.FloorPath([new(-3.55f, -19.2f), new(-3.55f, -14.1f), new(-2.62f, -12.6f)], lane, amber, 1.1f, 0.25f);
        Floor.FloorPath([new(7.45f, -19.2f), new(7.45f, -13.6f), new(2.62f, -8.2f)], lane, cyan, 1.1f, 0.25f);
        Floor.FloorPath([new(3.55f, -19.2f), new(3.55f, -14.1f), new(2.62f, -12.6f)], lane, cyan, 1.1f, 0.25f);
        foreach (int s in new[] { -1, 1 })
        {
            Floor.FloorPath([new(s * 1.95f, -19.2f), new(s * 1.95f, -14.2f), new(s * 2.30f, -13.4f), new(s * 2.30f, 8.0f)], 0.055f, s < 0 ? amber : cyan, 1.9f, 0f);
            Floor.FloorRect(s * 2.46f - 0.06f, -12.8f, s * 2.46f + 0.06f, 8.0f, RoomPal.P(RoomPal.OffWhite, 0.85f));
            for (int k = 1; k <= 5; k++)
            {
                float z = 12f - 5f * k;
                Floor.FloorRect(s * 2.62f - 0.10f, z - 0.03f, s * 2.62f + 0.10f, z + 0.03f, RoomPal.P(RoomPal.OffWhite), 0.25f, 0.4f);
                Floor.Text((5 * k).ToString(), V(s * 3.02f, 0.005f, z), RoomFace.Up, 0.34f, RoomPal.P(RoomPal.OffWhite), new Vector2(0.35f, 0.4f));
            }
        }

        // Direction chevrons of the approach, pointing at the start.
        for (int k = 0; k < 4; k++)
        {
            float z = -10.6f + k * 4.6f;
            for (int j = 0; j < 2; j++)
                Floor.FloorPath([new(-0.55f, z - 0.35f + j * 0.42f), new(0f, z + j * 0.42f), new(0.55f, z - 0.35f + j * 0.42f)], 0.13f, RoomPal.P(RoomPal.OffWhite, 0.55f), 0.05f, 1f);
        }
        Floor.Text("KEEP CLEAR", V(0f, 0.005f, -12.45f), RoomFace.Up, 0.52f, RoomPal.P(RoomPal.Yellow, 0.9f), new Vector2(0.12f, 1f));

        StartRing(Layout.PlayerSpawn, RoomPal.Cyan);

        // Armory service zone and pointer.
        Color a = RoomPal.P(RoomPal.Amber);
        Floor.FloorPath([new(-2.68f, 9.72f), new(-1.62f, 9.72f), new(-1.62f, 13.08f), new(-2.68f, 13.08f)], 0.05f, a, 1.2f, 0f);
        Floor.Text("ARMORY", V(-1.98f, 0.005f, 9.30f), RoomFace.Up, 0.19f, a, new Vector2(1.4f, 0f), 1f);
        Floor.FloorPath([new(-2.62f, 9.13f), new(-2.80f, 9.30f), new(-2.62f, 9.47f)], 0.055f, a, 1.4f, 0f);

        HazardFloor(-9.9f, 14.6f, 9.9f, 15.0f, RoomPal.Yellow);
        foreach (float gx in new[] { -8.1f, 8.1f })
            for (int k = 0; k < 9; k++)
            {
                // Drain grates along the side aisles.
                float z = -12.5f + 3.1f * k;
                if (gx < 0f && z > 8.8f) continue;
                Trim.Box(V(gx, 0.004f, z), V(0.15f, 0.004f, 0.62f), RoomPal.Black, 0f);
                for (int b = 0; b < 12; b++) Trim.Box(V(gx, 0.008f, z - 0.56f + b * 0.102f), V(0.14f, 0.005f, 0.016f), RoomPal.SteelDark, 0f);
            }
    }

    private void BuildPillars()
    {
        for (int k = 0; k < 6; k++)
        {
            int s = k < 3 ? -1 : 1;
            float x = s * 5.6f, z = PillarZ[k % 3];
            Color c = s < 0 ? RoomPal.Amber : RoomPal.Cyan;
            Vector3 p = V(x, H * 0.5f, z);
            Solid(p, V(0.4f, H * 0.5f, 0.4f));
            Concrete.Box(p, V(0.4f, H * 0.5f, 0.4f), RoomPal.White, 0.03f);
            Trim.Box(V(x, 0.13f, z), V(0.415f, 0.13f, 0.415f), RoomPal.Dark, 0.012f);
            Stripe.Box(V(x, 0.98f, z), V(0.408f, 0.17f, 0.408f), RoomPal.Yellow, 0.01f);
            foreach (float y in new[] { 2.92f, 3.02f }) Trim.Box(V(x, y, z), V(0.412f, 0.014f, 0.412f), RoomPal.Dark, 0.004f);
            Glow.Box(V(x, 2.97f, z), V(0.409f, 0.022f, 0.409f), RoomPal.E(c, 3.2f), 0f);
            foreach (int cx in new[] { -1, 1 })
                foreach (int cz in new[] { -1, 1 })
                    Trim.Box(V(x + cx * 0.375f, 0.53f, z + cz * 0.375f), V(0.034f, 0.27f, 0.034f), RoomPal.SteelDark, 0.006f);
            string id = "P" + (k + 1);
            Concrete.Text(id, V(x, 2.05f, z + 0.404f), RoomFace.South, 0.40f, RoomPal.P(RoomPal.OffWhite), RoomGeo.Worn);
            Concrete.Text(id, V(x, 2.05f, z - 0.404f), RoomFace.North, 0.40f, RoomPal.P(RoomPal.OffWhite), RoomGeo.Worn);
            Concrete.Text(id, V(x - s * 0.404f, 2.05f, z), s < 0 ? RoomFace.East : RoomFace.West, 0.40f, RoomPal.P(RoomPal.OffWhite), RoomGeo.Worn);
            Trim.Box(V(x, H - 0.12f, z), V(0.52f, 0.12f, 0.52f), RoomPal.Dark, 0.02f);
        }
    }

    private void Barrier(float x, float z, float yaw, string id)
    {
        Transform3D t = Solid(V(x, 0.525f, z), V(1.2f, 0.525f, 0.25f), yaw);
        Concrete.Box(t, V(1.2f, 0.525f, 0.25f), RoomPal.L(0.98f, 0.98f, 0.95f), 0.045f);
        Stripe.Box(At(t, 0f, 0.30f, 0f), V(1.202f, 0.075f, 0.254f), RoomPal.Yellow, 0.006f);
        foreach (int s in new[] { -1, 1 })
        {
            Trim.Box(At(t, s * 0.62f, -0.455f, 0f), V(0.17f, 0.07f, 0.252f), RoomPal.Black, 0f);
            Trim.Cylinder(t * V(s * 0.72f, 0.52f, 0f), t * V(s * 0.72f, 0.56f, 0f), 0.045f, RoomPal.SteelDark, 10);
            var side = new Transform3D(t.Basis * RoomGeo.Facing(s > 0 ? RoomFace.South : RoomFace.North), t * V(0f, -0.02f, s * 0.253f));
            Concrete.Text(id, side, 0.20f, RoomPal.P(RoomPal.OffWhite), RoomGeo.Worn);
        }
    }

    private void Crate(float x, float y, float z, Vector3 h, float yaw, Color col, string label, Color accent)
    {
        Transform3D t = Solid(V(x, y + h.Y, z), h, yaw);
        const float f = 0.045f, inset = 0.022f;
        Metal.Box(t, h - new Vector3(inset, inset, inset), col, 0.01f);
        Color frame = new(col.R * 0.62f, col.G * 0.62f, col.B * 0.62f, 0f);
        foreach (int a in new[] { -1, 1 })
            foreach (int b in new[] { -1, 1 })
            {
                Metal.Box(At(t, 0f, a * (h.Y - f), b * (h.Z - f)), V(h.X, f, f), frame, 0.008f);
                Metal.Box(At(t, a * (h.X - f), 0f, b * (h.Z - f)), V(f, h.Y - 2f * f, f), frame, 0.008f);
                Metal.Box(At(t, a * (h.X - f), b * (h.Y - f), 0f), V(f, f, h.Z - 2f * f), frame, 0.008f);
            }
        foreach (int s in new[] { -1, 1 })
        {
            Trim.Box(At(t, 0f, h.Y * 0.42f, s * (h.Z - 0.012f)), V(0.12f, 0.03f, 0.014f), RoomPal.SteelDark, 0.006f);
            Trim.Box(At(t, s * (h.X - 0.012f), h.Y * 0.42f, 0f), V(0.014f, 0.03f, 0.12f), RoomPal.SteelDark, 0.006f);
            var zs = new Transform3D(t.Basis * RoomGeo.Facing(s > 0 ? RoomFace.South : RoomFace.North), t * V(0f, 0f, s * (h.Z - inset + 0.003f)));
            var xs = new Transform3D(t.Basis * RoomGeo.Facing(s > 0 ? RoomFace.East : RoomFace.West), t * V(s * (h.X - inset + 0.003f), 0f, 0f));
            Trim.Text(label, At(zs, 0f, -h.Y * 0.12f, 0f), 0.13f, accent);
            Trim.Rect(At(zs, 0f, -h.Y * 0.48f, 0f), h.X * 1.4f, 0.035f, accent, RoomGeo.NoEdge);
            Trim.Text(label, At(xs, 0f, -h.Y * 0.12f, 0f), 0.13f, accent);
            Trim.Rect(At(xs, 0f, -h.Y * 0.48f, 0f), h.Z * 1.4f, 0.035f, accent, RoomGeo.NoEdge);
        }
    }

    private void BuildCover()
    {
        Barrier(-4.15f, -5.9f, 0f, "N7-01");
        Barrier(4.35f, -4.4f, 6f, "N7-02");
        Barrier(-7.6f, 0.9f, 14f, "N7-03");
        Barrier(4.0f, 2.1f, -9f, "N7-04");
        Barrier(7.9f, -7.6f, 90f, "N7-05");
        Barrier(-3.9f, 6.9f, -4f, "N7-06");

        Color teal = RoomPal.L(0.19f, 0.32f, 0.33f), olive = RoomPal.L(0.34f, 0.36f, 0.25f), grey = RoomPal.L(0.36f, 0.39f, 0.40f), rust = RoomPal.L(0.52f, 0.29f, 0.13f);
        Crate(8.95f, 0f, -1.1f, V(0.65f, 0.60f, 0.60f), 0f, olive, "RATIONS", RoomPal.OffWhite);
        Crate(8.85f, 0f, 0.35f, V(0.60f, 0.55f, 0.60f), -7f, teal, "FILTERS", RoomPal.Amber);
        Crate(8.92f, 1.20f, -1.05f, V(0.50f, 0.38f, 0.45f), 9f, grey, "MED-7", RoomPal.Cyan);
        Crate(-8.75f, 0f, -5.7f, V(0.70f, 0.60f, 0.60f), 5f, rust, "SEALANT", RoomPal.OffWhite);
        Crate(-8.95f, 0f, -4.35f, V(0.50f, 0.42f, 0.50f), -12f, grey, "LAMPS", RoomPal.Amber);
        Crate(7.9f, 0f, 8.3f, V(0.70f, 0.62f, 0.62f), -14f, teal, "SECTOR 7", RoomPal.OffWhite);
        Crate(9.15f, 0f, 9.55f, V(0.55f, 0.50f, 0.55f), 4f, olive, "TOOLS", RoomPal.Amber);
        Crate(-7.6f, 0f, 6.6f, V(0.60f, 0.50f, 0.55f), 18f, olive, "WATER", RoomPal.Cyan);
    }

    public override void Animate(float dt)
    {
        base.Animate(dt);
        float t = RoomTime;
        for (int i = 0; i < _beacons.Count; i++)
        {
            float w = Mathf.Max(0f, Mathf.Sin(t * 3.1f - i * 1.05f));
            w *= w;
            _beacons[i].Mesh.SetInstanceShaderParameter("power", 0.10f + 1.25f * w);
            _beacons[i].Light.LightEnergy = 0.15f + 1.7f * w;
        }
        foreach (var f in _flicker)
        {
            // Mostly steady with short, irregular dropouts.
            float a = Mathf.Sin(t * 1.7f + f.Seed * 2.3f) + Mathf.Sin(t * 2.9f + f.Seed);
            float p = a > 1.62f ? (Mathf.Sin(t * 61f + f.Seed) > 0.1f ? 1f : 0.18f) : 1f;
            f.Mesh.SetInstanceShaderParameter("power", p);
            if (f.Light != null) f.Light.LightEnergy = f.Energy * (0.35f + 0.65f * p);
        }
        for (int i = 0; i < _fans.Count; i++) _fans[i].RotateObjectLocal(Vector3.Back, dt * (2.2f + i * 0.7f));
    }
}
