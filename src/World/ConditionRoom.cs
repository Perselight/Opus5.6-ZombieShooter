using Godot;

namespace Nightglass;

/// <summary>CONDITION: an 18 x 20 m clinical test lab with three marked lanes (A stride, B isolation, C grip).</summary>
public partial class ConditionRoom : FacilityRoom
{
    private const float X = 9f, ZN = -12f, ZS = 8f, H = 4.6f, Mid = (ZN + ZS) * 0.5f, Len = ZS - ZN;
    private const float LaneX = 5.7f, WalkHalf = 1.7f, LaneFrom = 2.5f, LaneTo = -10f;
    private const float PadReach = 0.15f, PadHalfX = 0.35f;

    private readonly RoomGeo _ceiling = new(), _target = new();

    internal override void Construct()
    {
        Layout.Title = "CONDITION";
        Layout.PlayerSpawn = V(0f, 0f, 5.8f);
        Layout.PlayerYaw = 0f;
        Layout.Playable = new Aabb(V(-X, 0f, ZN), V(2f * X, H, Len));
        Layout.HasShop = false;
        Layout.OpeningSpawns = new[] { V(0f, 0f, -4f) };

        BeginColliders();
        ShellColliders(Layout.Playable);
        BuildShell();
        BuildFloor();
        BuildDividers();
        BuildBackstop();
        BuildPads();
        BuildSigns();
        BuildFurniture();
        BuildCeiling();
        BuildLights();

        CommitBatches(
            RoomMat.Make("room_tile"),
            RoomMat.Make("room_floor", ("base_color", new Color(0.40f, 0.455f, 0.47f)), ("slab", new Vector2(3f, 2.5f)), ("slab_offset", new Vector2(1.5f, 0f)),
                ("wetness", 0.42f), ("rough_dry", 0.24f), ("grime", 0.35f), ("relief_strength", 0.10f)),
            new Color(0.35f, 1f, 0.86f));
        _ceiling.Commit(this, "Ceiling", RoomMat.Make("room_concrete", ("blotch", 0.22f), ("base_color", new Color(0.44f, 0.49f, 0.50f)), ("panel", new Vector2(1.2f, 1.2f)), ("panel_offset", new Vector2(0.6f, 0f)),
            ("holes", 0f), ("streaks", 0f), ("ground_grime", 0f), ("relief_strength", 0.12f), ("rough_base", 0.6f)), false);
        _target.Commit(this, "Target", RoomMat.Make("room_target"), false);
        Probe(Layout.Playable);
    }

    private static Transform3D At(in Transform3D t, float x, float y, float z) => new(t.Basis, t * new Vector3(x, y, z));

    private void BuildShell()
    {
        Vector2 matte = Vector2.Zero;
        Shell.Rect(V(-X, H * 0.5f, Mid), Len, H, RoomFace.East, RoomPal.White);
        Shell.Rect(V(X, H * 0.5f, Mid), Len, H, RoomFace.West, RoomPal.White);
        Shell.Rect(V(0f, H * 0.5f, ZN), 2f * X, H, RoomFace.South, RoomPal.White);
        Shell.Rect(V(0f, H * 0.5f, ZS), 2f * X, H, RoomFace.North, RoomPal.White);
        _ceiling.Rect(V(0f, H, Mid), 2f * X, Len, RoomFace.Down, RoomPal.White);

        void Band(float y, float h, Color c, float emit = 0f)
        {
            var u = new Vector2(emit, 0f);
            Shell.Rect(V(-X + 0.004f, y, Mid), Len, h, RoomFace.East, RoomPal.P(c), u);
            Shell.Rect(V(X - 0.004f, y, Mid), Len, h, RoomFace.West, RoomPal.P(c), u);
            Shell.Rect(V(0f, y, ZN + 0.004f), 2f * X, h, RoomFace.South, RoomPal.P(c), u);
            Shell.Rect(V(0f, y, ZS - 0.004f), 2f * X, h, RoomFace.North, RoomPal.P(c), u);
        }
        Band(0.10f, 0.20f, RoomPal.Dark);
        Band(2.43f, 0.10f, RoomPal.TealDeep);
        foreach (int s in new[] { -1, 1 })
        {
            Color c = s < 0 ? RoomPal.Amber : RoomPal.Magenta;
            Trim.Box(V(s * (X - 0.02f), 1.02f, Mid), V(0.022f, 0.055f, Len * 0.5f), RoomPal.Dark, 0.006f);
            Glow.Box(V(s * (X - 0.043f), 1.02f, Mid), V(0.005f, 0.014f, Len * 0.5f), RoomPal.E(c, 3.2f), 0f);
            Shell.Text(s < 0 ? "A" : "C", V(s * LaneX, 2.05f + 1.15f, ZN + 0.007f), RoomFace.South, 1.15f, RoomPal.P(c), new Vector2(1.3f, 0f), 1f);
            Shell.Text(s < 0 ? "STRIDE" : "GRIP", V(s * LaneX, 1.95f, ZN + 0.007f), RoomFace.South, 0.30f, RoomPal.P(RoomPal.Dark), matte);
        }

        // Observation windows: dark glass over a dim control room.
        Window(-X, -7.4f, 4.6f, RoomFace.East);
        Window(X, -1.6f, 4.2f, RoomFace.West);
    }

    private void Window(float x, float z, float w, RoomFace f)
    {
        Basis b = RoomGeo.Facing(f);
        var t = new Transform3D(b, V(x, 2.05f, z));
        const float hh = 0.72f;
        Trim.Rect(At(t, 0f, 0f, 0.006f), w, hh * 2f, RoomPal.L(0.02f, 0.035f, 0.04f), RoomGeo.NoEdge);
        for (int i = 0; i < 4; i++)
        {
            float sx = -w * 0.36f + i * w * 0.24f;
            Screen.Rect(At(t, sx, -0.30f + 0.07f * (i % 2), 0.010f), 0.40f, 0.24f, RoomPal.White, null, true);
        }
        Glow.Rect(At(t, 0f, 0.60f, 0.010f), w * 0.8f, 0.012f, RoomPal.E(RoomPal.Cyan, 1.2f));
        Glass.Rect(At(t, 0f, 0f, 0.05f), w, hh * 2f, RoomPal.L(0.05f, 0.10f, 0.11f, 0.55f));
        foreach (int s in new[] { -1, 1 })
        {
            Trim.Box(At(t, 0f, s * (hh + 0.035f), 0.035f), V(w * 0.5f + 0.07f, 0.035f, 0.035f), RoomPal.Graphite, 0.008f);
            Trim.Box(At(t, s * (w * 0.5f + 0.035f), 0f, 0.035f), V(0.035f, hh, 0.035f), RoomPal.Graphite, 0.008f);
        }
        for (int i = 1; i < 3; i++) Trim.Box(At(t, -w * 0.5f + w * i / 3f, 0f, 0.035f), V(0.02f, hh, 0.03f), RoomPal.Graphite, 0.005f);
    }

    private void Lane(string letter, string name, float cx, float half, Color c, float letterZ)
    {
        Color p = RoomPal.P(c);
        Floor.FloorRect(cx - half, LaneTo, cx + half, LaneFrom, RoomPal.P(RoomPal.Dark, 0.42f), 0f, 0f, 0.0015f);
        foreach (int s in new[] { -1, 1 })
        {
            Floor.FloorRect(cx + s * half - 0.03f, LaneTo, cx + s * half + 0.03f, LaneFrom, p, 2.0f, 0f);
            Floor.FloorRect(cx + s * (half - 0.14f) - 0.02f, LaneTo, cx + s * (half - 0.14f) + 0.02f, LaneFrom, RoomPal.P(RoomPal.OffWhite, 0.8f), 0f, 0.8f);
        }
        Floor.FloorRect(cx - half, LaneFrom - 0.05f, cx + half, LaneFrom + 0.05f, p, 1.6f, 0f, 0.004f);
        Floor.Text(letter, V(cx, 0.005f, letterZ), RoomFace.Up, 1.45f, p, new Vector2(1.15f, 0.1f), 1f);
        Floor.Text(name, V(cx, 0.005f, letterZ + 1.18f), RoomFace.Up, 0.33f, p, new Vector2(1.1f, 0.1f), 1f);
    }

    private void BuildFloor()
    {
        Floor.FloorRect(-X, ZN, X, ZS, new Color(0f, 0f, 0f, 0f), 0f, 0f, 0f);
        Lane("A", "STRIDE", -LaneX, WalkHalf, RoomPal.Amber, -0.15f);
        Lane("B", "ISOLATION", 0f, 2.35f, RoomPal.Cyan, 0.30f);
        Lane("C", "GRIP", LaneX, WalkHalf, RoomPal.Magenta, -0.15f);

        // End of the walkways and direction chevrons.
        foreach (int s in new[] { -1, 1 })
        {
            float cx = s * LaneX;
            Color c = RoomPal.P(s < 0 ? RoomPal.Amber : RoomPal.Magenta);
            for (int i = 0; i < 9; i++)
                Floor.FloorRect(cx - WalkHalf + 0.19f + i * 0.378f, -9.95f, cx - WalkHalf + 0.38f + i * 0.378f, -9.55f, c, 0.4f, 0.4f, 0.004f);
            Floor.Text("TURN", V(cx, 0.005f, -9.05f), RoomFace.Up, 0.36f, c, new Vector2(0.7f, 0.2f), 1f);
            foreach (float z in new[] { -3.6f, -7.5f })
                for (int j = 0; j < 3; j++)
                    Floor.FloorPath([new(cx - 0.34f, z + 0.22f - j * 0.26f), new(cx, z - j * 0.26f), new(cx + 0.34f, z + 0.22f - j * 0.26f)], 0.08f, RoomPal.P(RoomPal.OffWhite, 0.8f), 0.1f, 0.6f);
        }

        // Subject marker in lane B and distance ticks to the backstop.
        var m = new Vector2(0f, -4f);
        Color cy = RoomPal.P(RoomPal.Cyan);
        Floor.FloorArc(m, 0f, 1.22f, RoomPal.P(RoomPal.Black, 0.5f), 0f, 0f, y: 0.003f);
        Floor.FloorArc(m, 0.84f, 0.92f, cy, 2.4f, 0f);
        Floor.FloorArc(m, 0.60f, 0.62f, cy, 1.2f, 0f);
        for (int i = 0; i < 12; i++)
        {
            Vector2 d = Vector2.FromAngle(i * Mathf.Tau / 12f);
            Floor.FloorPath([m + d * 1.0f, m + d * (i % 3 == 0 ? 1.20f : 1.08f)], i % 3 == 0 ? 0.05f : 0.025f, cy, 1.5f, 0f, 0.005f);
        }
        Floor.Text("SUBJECT", V(0f, 0.005f, -2.52f), RoomFace.Up, 0.24f, cy, new Vector2(1.3f, 0f), 1f);
        for (int i = 1; i <= 5; i++)
        {
            float z = -10.3f + i;
            foreach (int s in new[] { -1, 1 })
            {
                Floor.FloorRect(s * 1.92f - 0.16f, z - 0.018f, s * 1.92f + 0.16f, z + 0.018f, cy, 0.7f, 0f, 0.004f);
                Floor.Text(i + " m", V(s * 1.48f, 0.005f, z), RoomFace.Up, 0.17f, cy, new Vector2(0.7f, 0f), 1f);
            }
        }
        StartRing(Layout.PlayerSpawn, RoomPal.Cyan);
        Floor.FloorRect(-8.6f, 3.28f, -1.75f, 3.33f, RoomPal.P(RoomPal.OffWhite, 0.8f));
        Floor.FloorRect(1.75f, 3.28f, 8.6f, 3.33f, RoomPal.P(RoomPal.OffWhite, 0.8f));
    }

    private void BuildDividers()
    {
        foreach (int s in new[] { -1, 1 })
        {
            float x = s * 2.7f;
            Vector3 c = V(x, 1.15f, -4f), h = V(0.125f, 1.15f, 5.5f);
            Solid(c, h);
            Metal.Box(V(x, 0.625f, -4f), V(0.125f, 0.625f, 5.5f), RoomPal.L(0.34f, 0.42f, 0.44f), 0.02f);
            Trim.Box(V(x, 0.08f, -4f), V(0.128f, 0.08f, 5.503f), RoomPal.Black, 0.01f);
            Trim.Box(V(x, 0.80f, -4f), V(0.128f, 0.035f, 5.503f), RoomPal.TealDeep, 0.004f);
            Metal.Box(V(x, 1.262f, -4f), V(0.125f, 0.022f, 5.5f), RoomPal.SteelDark, 0.008f);
            foreach (int f in new[] { -1, 1 })
            {
                Color edge = f * s < 0 ? RoomPal.Cyan : s < 0 ? RoomPal.Amber : RoomPal.Magenta;
                Trim.Box(V(x + f * 0.126f, 1.19f, -4f), V(0.004f, 0.022f, 5.49f), RoomPal.Dark, 0f);
                Glow.Box(V(x + f * 0.130f, 1.19f, -4f), V(0.004f, 0.010f, 5.48f), RoomPal.E(edge, 3.2f), 0f);
                Glass.Rect(V(x + f * 0.055f, 1.78f, -4f), 10.9f, 0.98f, f > 0 ? RoomFace.East : RoomFace.West, RoomPal.L(0.055f, 0.11f, 0.125f, 0.34f));
                for (int i = 0; i < 5; i++) Trim.Box(V(x + f * 0.127f, 0.42f, 0.4f - i * 2.2f), V(0.004f, 0.24f, 0.98f), RoomPal.L(0.28f, 0.35f, 0.37f), 0.003f);
            }
            for (int i = 0; i <= 5; i++) Metal.Box(V(x, 1.78f, 1.44f - i * 2.176f), V(0.085f, 0.50f, 0.035f), RoomPal.Graphite, 0.008f);
            Metal.Box(V(x, 2.275f, -4f), V(0.105f, 0.025f, 5.5f), RoomPal.Graphite, 0.008f);
            Stripe.Box(V(x, 0.62f, 1.495f), V(0.10f, 0.42f, 0.012f), RoomPal.Yellow, 0.004f);
        }
    }

    private void BuildBackstop()
    {
        Vector3 c = V(0f, 1.5f, -10.5f), h = V(2.5f, 1.5f, 0.2f);
        Solid(c, h);
        Metal.Box(c, h, RoomPal.Graphite, 0.02f);
        _target.RectMetric(new Transform3D(Basis.Identity, V(0f, 1.5f, -10.297f)), 4.86f, 2.86f, new Vector2(0f, -1.5f), RoomPal.White);
        foreach (int s in new[] { -1, 1 })
        {
            Glow.Box(V(s * 2.47f, 1.5f, -10.294f), V(0.012f, 1.47f, 0.006f), RoomPal.E(RoomPal.Cyan, 3.6f), 0f);
            Glow.Box(V(0f, 1.5f + s * 1.47f, -10.294f), V(2.47f, 0.012f, 0.006f), RoomPal.E(RoomPal.Cyan, 3.6f), 0f);
            for (int i = 0; i < 2; i++)
                Metal.Box(new Transform3D(new Basis(Vector3.Right, 0.42f), V(s * (0.9f + i * 1.2f), 1.1f, -11.15f)), V(0.05f, 1.15f, 0.05f), RoomPal.SteelDark, 0.01f);
        }
        const float z = -10.292f;
        for (int i = 1; i <= 5; i++)
        {
            string label = (i * 0.5f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            foreach (int s in new[] { -1, 1 }) Glow.Text(label, V(s * 2.28f, i * 0.5f + 0.065f, z), RoomFace.South, 0.085f, RoomPal.E(RoomPal.CoolWhite, 1.5f), null, 1f);
        }
        for (int i = -2; i <= 2; i++) Glow.Text(Mathf.Abs(i).ToString(), V(i + 0.07f, 0.13f, z), RoomFace.South, 0.085f, RoomPal.E(RoomPal.CoolWhite, 1.5f), null, 1f);
        Glow.Text("BACKSTOP", V(0f, 2.68f, z), RoomFace.South, 0.20f, RoomPal.E(RoomPal.CoolWhite, 2.6f), null, 1f);
    }

    // --- hazard pads ------------------------------------------------------------------------------

    private void BuildPads()
    {
        Vector3 low = V(PadHalfX, 0.22f, 0.30f), arm = V(PadHalfX, 0.16f, 0.30f);
        AddPad("A1", -LaneX, -1, -1.8f, 0.42f, low, true, RoomPal.Amber, 0.00f);
        AddPad("A2", -LaneX, 1, -5.6f, 0.42f, low, true, RoomPal.Amber, 0.50f);
        AddPad("C1", LaneX, -1, -1.8f, 1.12f, arm, false, RoomPal.Magenta, 0.25f);
        AddPad("C2", LaneX, 1, -5.6f, 1.12f, arm, false, RoomPal.Magenta, 0.75f);
    }

    /// <param name="side">-1: housing on the lane's left side, +1: on its right side.</param>
    private void AddPad(string id, float laneX, int side, float z, float y, Vector3 half, bool isLow, Color c, float phase)
    {
        float front = laneX + side * WalkHalf;
        bool outer = Mathf.Abs(front) > LaneX;
        float back = outer ? side * X : Mathf.Sign(laneX) * (2.7f + 0.125f);
        float cx = (front + back) * 0.5f, hx = Mathf.Abs(front - back) * 0.5f;
        const float hz = 0.46f;
        float top = y + half.Y + 0.30f;
        Solid(V(cx, top * 0.5f, z), V(hx, top * 0.5f, hz));

        // Hollow housing around the retracted block.
        Color shell = RoomPal.L(0.36f, 0.44f, 0.46f);
        float y0 = y - half.Y - 0.03f, y1 = y + half.Y + 0.03f, zi = half.Z + 0.03f;
        Metal.Box(V(cx, y0 * 0.5f, z), V(hx, y0 * 0.5f, hz), shell, 0.015f);
        Metal.Box(V(cx, (y1 + top) * 0.5f, z), V(hx, (top - y1) * 0.5f, hz), shell, 0.015f);
        foreach (int s in new[] { -1, 1 })
        {
            Metal.Box(V(cx, (y0 + y1) * 0.5f, z + s * (zi + hz) * 0.5f), V(hx, (y1 - y0) * 0.5f, (hz - zi) * 0.5f), shell, 0.004f);
            Stripe.Box(V(front - side * 0.002f, (y0 + y1) * 0.5f, z + s * (zi + hz) * 0.5f), V(0.008f, (y1 - y0) * 0.5f, (hz - zi) * 0.42f), RoomPal.Yellow, 0f);
            Glow.Box(V(cx, top - 0.05f, z + s * (hz + 0.001f)), V(hx * 0.9f, 0.010f, 0.004f), RoomPal.E(c, 2.4f), 0f);
        }
        Trim.Rect(V(back - side * 0.04f, (y0 + y1) * 0.5f, z), 2f * zi, y1 - y0, side < 0 ? RoomFace.East : RoomFace.West, RoomPal.Black, RoomGeo.NoEdge);
        RoomFace face = side < 0 ? RoomFace.East : RoomFace.West;
        Trim.Text(id, V(front - side * 0.004f, (y1 + top) * 0.5f + 0.045f, z), face, 0.12f, c);
        if (y0 > 0.4f)
        {
            Trim.Text("ARM HEIGHT", V(front - side * 0.004f, y0 - 0.16f, z), face, 0.07f, RoomPal.OffWhite);
            Stripe.Box(V(front - side * 0.002f, 0.16f, z), V(0.008f, 0.10f, hz * 0.94f), RoomPal.Yellow, 0f);
        }

        // Painted sweep zone on the walkway.
        float reach = laneX - side * PadReach, x0 = Mathf.Min(front, reach), x1 = Mathf.Max(front, reach);
        Color p = RoomPal.P(c);
        Floor.FloorRect(x0, z - 0.38f, x1, z + 0.38f, RoomPal.P(RoomPal.Black, 0.6f), 0f, 0.3f, 0.0025f);
        const float sw = 0.13f, zh = 0.34f;
        for (float x = x0 + 0.04f; x + sw + 2f * zh * 0.6f <= x1 - 0.03f; x += sw * 2f)
            Floor.FloorQuad(new(x, z + zh), new(x + sw, z + zh), new(x + sw + 1.2f * zh, z - zh), new(x + 1.2f * zh, z - zh), p, 0.55f, 0.25f, 0.0045f);
        Floor.FloorRect(x0, z - 0.40f, x1, z - 0.365f, p, 1.2f, 0f, 0.0045f);
        Floor.FloorRect(x0, z + 0.365f, x1, z + 0.40f, p, 1.2f, 0f, 0.0045f);
        Floor.FloorRect(reach - 0.02f, z - 0.40f, reach + 0.02f, z + 0.40f, p, 1.8f, 0f, 0.005f);

        var pad = new SlidingPad
        {
            Name = "Pad" + id,
            Transform = new Transform3D(side < 0 ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi), V(front + side * PadHalfX, y, z)),
        };
        float travel = WalkHalf + PadReach;
        pad.Setup(half, isLow, travel, Mathf.Abs(back - front) - 2f * PadHalfX - 0.05f, c, phase);
        AddChild(pad);
        Pads.Add(pad);
    }

    // --- signs, furniture, ceiling, light ---------------------------------------------------------

    private void OverheadSign(string letter, string name, float cx, float half, Color c)
    {
        const float y = 3.42f, z = -1.0f, hh = 0.40f;
        Metal.Box(V(cx, y, z), V(half, hh, 0.07f), RoomPal.Black, 0.02f);
        foreach (int s in new[] { -1, 1 })
        {
            Trim.Cylinder(V(cx + s * (half - 0.25f), y + hh, z), V(cx + s * (half - 0.25f), H, z), 0.016f, RoomPal.SteelDark, 8, false);
            Glow.Box(V(cx, y + s * (hh - 0.045f), z), V(half - 0.045f, 0.009f, 0.075f), RoomPal.E(c, 3.2f), 0f);
            Glow.Box(V(cx + s * (half - 0.045f), y, z), V(0.009f, hh - 0.045f, 0.075f), RoomPal.E(c, 3.2f), 0f);
            RoomFace f = s > 0 ? RoomFace.South : RoomFace.North;
            float zf = z + s * 0.076f, lx = cx - s * (half - 0.42f);
            Glow.Text(letter, V(lx, y, zf), f, 0.50f, RoomPal.E(c, 5.5f), null, 1f);
            Glow.Box(V(cx - s * (half - 0.80f), y, zf), V(0.006f, hh * 0.62f, 0.002f), RoomPal.E(c, 2.4f), 0f);
            float room = 2f * half - 1.10f, cap = Mathf.Min(0.27f, room / Mathf.Max(0.1f, RoomGlyphs.Get(name).Width * 0.98f));
            Glow.Text(name, V(cx + s * 0.36f, y, zf), f, cap, RoomPal.E(RoomPal.CoolWhite, 3.6f), null, 0.98f);
        }
    }

    private void BuildSigns()
    {
        OverheadSign("A", "STRIDE", -LaneX, 1.32f, RoomPal.Amber);
        OverheadSign("B", "ISOLATION", 0f, 1.62f, RoomPal.Cyan);
        OverheadSign("C", "GRIP", LaneX, 1.32f, RoomPal.Magenta);

        HazardSign(V(-7.9f, 1.75f, ZN), RoomFace.South, "LEG HAZARD", 0.55f);
        HazardSign(V(7.9f, 1.75f, ZN), RoomFace.South, "ARM HAZARD", 0.55f);
        HazardSign(V(-X, 1.75f, 1.2f), RoomFace.East, "MOVING PADS", 0.55f);
        HazardSign(V(X, 1.75f, 2.6f), RoomFace.West, "MOVING PADS", 0.55f);
        Glow.Text("CONDITION", V(0f, 3.92f, ZN + 0.03f), RoomFace.South, 0.34f, RoomPal.E(RoomPal.CoolWhite, 3f), null, 1.05f);
        Shell.Text("TEST BAY 04", V(0f, 3.38f, ZS - 0.007f), RoomFace.North, 0.55f, RoomPal.P(RoomPal.TealDeep), Vector2.Zero, 1f);
        Trim.Box(V(0f, 1.25f, ZS - 0.04f), V(1.15f, 1.25f, 0.04f), RoomPal.Graphite, 0.015f);
        foreach (int s in new[] { -1, 1 })
        {
            Trim.Box(V(s * 0.54f, 1.2f, ZS - 0.085f), V(0.52f, 1.17f, 0.015f), RoomPal.L(0.42f, 0.50f, 0.52f), 0.012f);
            Glass.Rect(V(s * 0.54f, 1.72f, ZS - 0.104f), 0.42f, 0.6f, RoomFace.North, RoomPal.L(0.03f, 0.06f, 0.07f, 0.92f));
        }
        Glow.Text("LOCKED", V(0f, 2.68f, ZS - 0.02f), RoomFace.North, 0.16f, RoomPal.E(RoomPal.Red, 4f));
        Vent(V(-5.2f, 3.6f, ZS), RoomFace.North, 1.2f, 0.5f);
        Vent(V(5.2f, 3.6f, ZS), RoomFace.North, 1.2f, 0.5f);
    }

    private void BuildFurniture()
    {
        Color cabinet = RoomPal.L(0.40f, 0.48f, 0.50f);
        // Control desk, south-east corner.
        Vector3 d = V(7.55f, 0.48f, 7.2f), dh = V(1.15f, 0.48f, 0.5f);
        Solid(d, dh);
        Metal.Box(V(d.X, 0.45f, d.Z + 0.03f), V(1.13f, 0.45f, 0.45f), cabinet, 0.015f);
        Metal.Box(V(d.X, 0.935f, d.Z), V(1.15f, 0.025f, 0.5f), RoomPal.Dark, 0.01f);
        for (int i = 0; i < 3; i++)
        {
            float x = d.X - 0.74f + i * 0.74f;
            Trim.Box(V(x, 0.45f, 6.765f), V(0.34f, 0.36f, 0.006f), RoomPal.L(0.32f, 0.40f, 0.42f), 0.004f);
            Trim.Box(V(x, 0.70f, 6.752f), V(0.10f, 0.012f, 0.010f), RoomPal.Steel, 0.004f);
            var m = new Transform3D(new Basis(Vector3.Up, (i - 1) * -0.28f), V(x, 1.27f, 7.32f));
            Trim.Box(m, V(0.31f, 0.20f, 0.025f), RoomPal.Black, 0.01f);
            Trim.Box(V(x, 1.01f, 7.36f), V(0.03f, 0.07f, 0.03f), RoomPal.Black, 0.004f);
            Screen.Rect(new Transform3D(m.Basis * RoomGeo.Facing(RoomFace.North), m * V(0f, 0f, -0.027f)), 0.57f, 0.35f, RoomPal.White, null, true);
        }
        Trim.Box(V(d.X, 0.97f, 6.98f), V(0.42f, 0.010f, 0.10f), RoomPal.Black, 0.004f);

        // Lockers, south-west corner.
        Vector3 l = V(-7.75f, 1.0f, 7.55f), lh = V(1.0f, 1.0f, 0.4f);
        Solid(l, lh);
        Metal.Box(l, lh, cabinet, 0.015f);
        for (int i = 0; i < 4; i++)
        {
            float x = -8.5f + i * 0.5f;
            Trim.Box(V(x, 1.02f, 7.143f), V(0.235f, 0.92f, 0.008f), RoomPal.L(0.34f, 0.42f, 0.44f), 0.006f);
            Trim.Box(V(x + 0.17f, 1.05f, 7.128f), V(0.012f, 0.09f, 0.010f), RoomPal.Steel, 0.004f);
            for (int k = 0; k < 4; k++) Trim.Box(V(x, 1.72f + k * 0.045f, 7.133f), V(0.12f, 0.007f, 0.004f), RoomPal.Black, 0f);
            Trim.Text("0" + (i + 1), V(x - 0.02f, 1.46f, 7.133f), RoomFace.North, 0.09f, RoomPal.OffWhite);
        }

        // Instrument trolley.
        Vector3 t = V(-5.6f, 0.45f, 7.45f), th = V(0.48f, 0.45f, 0.32f);
        Solid(t, th);
        foreach (int a in new[] { -1, 1 })
            foreach (int b in new[] { -1, 1 })
            {
                Metal.Cylinder(V(t.X + a * 0.44f, 0.06f, t.Z + b * 0.28f), V(t.X + a * 0.44f, 0.90f, t.Z + b * 0.28f), 0.016f, RoomPal.Steel, 8);
                Metal.Cylinder(V(t.X + a * 0.44f - 0.012f, 0.045f, t.Z + b * 0.28f), V(t.X + a * 0.44f + 0.012f, 0.045f, t.Z + b * 0.28f), 0.045f, RoomPal.Black, 10);
            }
        foreach (float y in new[] { 0.22f, 0.55f, 0.86f }) Metal.Box(V(t.X, y, t.Z), V(0.47f, 0.012f, 0.31f), RoomPal.Steel, 0.004f);
        Trim.Box(V(t.X - 0.18f, 0.96f, t.Z), V(0.16f, 0.085f, 0.13f), RoomPal.L(0.62f, 0.68f, 0.68f), 0.01f);
        Trim.Box(V(t.X + 0.22f, 0.91f, t.Z), V(0.13f, 0.035f, 0.18f), RoomPal.L(0.16f, 0.40f, 0.42f), 0.008f);
        Trim.Box(V(t.X, 0.64f, t.Z), V(0.30f, 0.075f, 0.20f), RoomPal.TealDeep, 0.01f);
    }

    private void BuildCeiling()
    {
        foreach (float cx in new[] { -LaneX, 0f, LaneX })
        {
            Color c = cx < -1f ? RoomPal.Amber : cx > 1f ? RoomPal.Magenta : RoomPal.Cyan;
            float w = cx == 0f ? 2.35f : WalkHalf;
            foreach (float z in new[] { 5.2f, 1.6f, -3.2f, -6.8f, -10.2f })
            {
                Trim.Box(V(cx, H - 0.03f, z), V(0.24f, 0.03f, 0.96f), RoomPal.Graphite, 0.008f);
                Glow.Box(V(cx, H - 0.055f, z), V(0.19f, 0.012f, 0.91f), RoomPal.E(RoomPal.CoolWhite, 3.6f), 0f);
            }
            foreach (int s in new[] { -1, 1 })
            {
                Trim.Box(V(cx + s * w, H - 0.02f, (LaneFrom + LaneTo) * 0.5f), V(0.035f, 0.02f, (LaneFrom - LaneTo) * 0.5f), RoomPal.Dark, 0f);
                Glow.Box(V(cx + s * w, H - 0.042f, (LaneFrom + LaneTo) * 0.5f), V(0.012f, 0.006f, (LaneFrom - LaneTo) * 0.5f), RoomPal.E(c, 2.8f), 0f);
            }
        }
        foreach (int s in new[] { -1, 1 })
        {
            Trim.Box(V(s * 8.62f, H - 0.24f, Mid), V(0.36f, 0.22f, Len * 0.5f), RoomPal.L(0.42f, 0.49f, 0.51f), 0.015f);
            for (float z = ZN + 1f; z < ZS; z += 2f) Trim.Box(V(s * 8.62f, H - 0.24f, z), V(0.375f, 0.235f, 0.02f), RoomPal.Graphite, 0.004f);
            for (float z = ZN + 2f; z < ZS; z += 4f) Vent(V(s * 8.26f, H - 0.24f, z), s > 0 ? RoomFace.West : RoomFace.East, 0.9f, 0.24f);
            Pipe(V(s * 3.4f, H - 0.12f, ZN), V(s * 3.4f, H - 0.12f, ZS), 0.045f, RoomPal.Steel, 2.8f);
            Pipe(V(s * 3.55f, H - 0.10f, ZN), V(s * 3.55f, H - 0.10f, ZS), 0.03f, RoomPal.L(0.16f, 0.40f, 0.42f), 2.8f);
        }
    }

    private void BuildLights()
    {
        Color cool = new(0.86f, 0.96f, 1f), amber = new(1f, 0.70f, 0.34f), cyan = new(0.45f, 0.90f, 1f), magenta = new(0.86f, 0.50f, 1f);
        Spot(V(0f, H - 0.12f, 4.6f), V(0f, 0f, 4.0f), cool, 6.4f, 10f, 66f, true, 0.8f);
        Spot(V(0f, H - 0.12f, -4.6f), V(0f, 0f, -5.0f), cool, 8.4f, 10f, 64f, true, 1.1f);
        Spot(V(-LaneX, H - 0.12f, -3.2f), V(-LaneX, 0f, -3.8f), new Color(1f, 0.93f, 0.84f), 7.0f, 10f, 66f, true, 0.9f);
        Spot(V(LaneX, H - 0.12f, -3.2f), V(LaneX, 0f, -3.8f), new Color(0.96f, 0.92f, 1f), 7.0f, 10f, 66f, true, 0.9f);

        Omni(V(-8.2f, 1.5f, -8.0f), amber, 1.3f, 5.5f);
        Omni(V(-8.2f, 1.5f, 1.6f), amber, 1.2f, 5.0f);
        Omni(V(8.2f, 1.5f, -9.0f), magenta, 1.3f, 5.5f);
        Omni(V(8.2f, 1.5f, 0.6f), magenta, 1.2f, 5.0f);
        Omni(V(0f, 2.8f, -8.9f), cyan, 1.6f, 5.5f);
        Omni(V(-6.4f, 3.0f, 5.4f), cool, 1.6f, 6f);
        Omni(V(6.4f, 3.0f, 5.4f), cool, 1.6f, 6f);
        Omni(V(-LaneX, 3.4f, -10.2f), cool, 1.5f, 5f);
        Omni(V(LaneX, 3.4f, -10.2f), cool, 1.5f, 5f);

        MakeEnvironment(new Color(0.65f, 0.78f, 0.83f), 0.52f, 0.0075f, new Color(0.78f, 0.88f, 0.90f), 1.3f);
    }
}
