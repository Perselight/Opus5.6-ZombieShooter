using Godot;

namespace Nightglass;

/// <summary>
/// Padded block on a piston. Node origin = centre of the block when fully retracted, local +X = extension direction.
/// Cycle: dwell in (with a blinking telegraph) -> extend -> dwell out -> retract.
/// </summary>
public partial class SlidingPad : HazardPad
{
    private const float DwellIn = 0.80f, Extend = 0.90f, DwellOut = 0.55f, Retract = 0.95f;
    private const float Period = DwellIn + Extend + DwellOut + Retract;     // 3.2 s
    private const float ClearHold = 0.6f, ArmedFrom = 0.15f, SnapTime = 0.24f;

    private enum Mode { Cycle, Recoil, Hold }

    private Node3D _block, _rod, _sleeve;
    private MeshInstance3D _strips, _lamp;
    private OmniLight3D _light;
    private Color _idle;
    private Mode _mode = Mode.Cycle;
    private float _phase, _ext, _from, _t, _clearFor, _redness, _travel, _back;
    private bool _clear;

    /// <summary>Extension 0 (in the housing) .. 1 (past the lane centre line).</summary>
    public float Extension => _ext;

    public override Transform3D PadXform => IsInsideTree() ? _block.GlobalTransform : Transform * _block.Transform;
    public override bool Armed => _mode == Mode.Cycle && _ext > ArmedFrom;

    /// <param name="back">Depth of the housing behind the retracted block (length hidden for the piston).</param>
    internal void Setup(Vector3 half, bool low, float travel, float back, Color laneColor, float phase)
    {
        HalfExtents = half;
        Low = low;
        _travel = travel;
        _back = back;
        _idle = laneColor;
        _phase = Mathf.PosMod(phase, 1f) * Period;
        Build();
        _ext = CycleExtension(_phase);
        Apply();
    }

    private void Build()
    {
        Vector3 h = HalfExtents;
        ShaderMaterial metal = RoomMat.Make("room_metal", ("edge_wear", 0.3f), ("dirt_amount", 0.2f));
        ShaderMaterial glow = RoomMat.Make("room_glow");

        _block = new Node3D { Name = "Block" };
        AddChild(_block);
        var body = new RoomGeo();
        Color rubber = RoomPal.L(0.17f, 0.19f, 0.20f), cover = RoomPal.L(0.30f, 0.33f, 0.34f);
        body.Box(new Vector3(-h.X + 0.05f, 0f, 0f), new Vector3(0.05f, h.Y, h.Z), RoomPal.SteelDark, 0.012f);
        const int n = 3;
        float seg = (2f * h.X - 0.10f) / n;
        for (int i = 0; i < n; i++)
            body.Box(new Vector3(-h.X + 0.10f + seg * (i + 0.5f), 0f, 0f), new Vector3(seg * 0.5f - 0.004f, h.Y - 0.012f, h.Z - 0.012f), i == n - 1 ? cover : rubber, 0.03f);
        body.Commit(_block, "Padding", metal, true);
        var stripes = new RoomGeo();
        stripes.Rect(new Transform3D(RoomGeo.Facing(RoomFace.East), new Vector3(h.X - 0.002f, 0f, 0f)), h.Z * 1.5f, h.Y * 0.9f, RoomPal.Yellow, RoomGeo.NoEdge);
        stripes.Commit(_block, "Face", RoomMat.Make("room_metal", ("stripes", 1f), ("stripe_width", 0.09f), ("gloss", 0.3f)), false);

        var strips = new RoomGeo();
        Color e = RoomPal.E(Colors.White, 4.2f);
        float x = h.X - 0.03f;
        foreach (int s in new[] { -1, 1 })
        {
            strips.Box(new Vector3(x, s * h.Y, 0f), new Vector3(0.018f, 0.012f, h.Z), e, 0.004f);
            strips.Box(new Vector3(x, 0f, s * h.Z), new Vector3(0.018f, h.Y, 0.012f), e, 0.004f);
            strips.Box(new Vector3(0f, h.Y - 0.01f, s * (h.Z - 0.01f)), new Vector3(h.X - 0.06f, 0.012f, 0.012f), e, 0.004f);
        }
        _strips = strips.Commit(_block, "Strips", glow, false);

        _rod = Shaft("Rod", 0.042f, RoomPal.Steel, metal);
        _sleeve = Shaft("Sleeve", 0.068f, RoomPal.SteelDark, metal);

        var bar = new RoomGeo();
        bar.Box(new Vector3(h.X + 0.02f, h.Y + 0.06f, 0f), new Vector3(0.02f, 0.02f, h.Z), e, 0.004f);
        _lamp = bar.Commit(this, "Telegraph", glow, false);

        _light = new OmniLight3D
        {
            Position = new Vector3(h.X + 0.12f, 0f, 0f), OmniRange = 1.7f, LightEnergy = 0.9f, LightSpecular = 0.3f, LightVolumetricFogEnergy = 0.4f,
            LightBakeMode = Light3D.BakeMode.Disabled,
        };
        _block.AddChild(_light);
    }

    private Node3D Shaft(string name, float radius, Color col, Material mat)
    {
        var g = new RoomGeo();
        g.Cylinder(Vector3.Zero, Vector3.Right, radius, col, 14);
        return g.Commit(this, name, mat, false);
    }

    private static float Ease(float x)
    {
        x = Mathf.Clamp(x, 0f, 1f);
        return x * x * x * (x * (x * 6f - 15f) + 10f);
    }

    private static float CycleExtension(float t)
    {
        if (t < DwellIn) return 0f;
        t -= DwellIn;
        if (t < Extend) return Ease(t / Extend);
        t -= Extend;
        return t < DwellOut ? 1f : 1f - Ease((t - DwellOut) / Retract);
    }

    public override void Tick(float dt)
    {
        switch (_mode)
        {
            case Mode.Cycle:
                _phase = Mathf.PosMod(_phase + dt, Period);
                _ext = CycleExtension(_phase);
                _redness = Mathf.MoveToward(_redness, 0f, dt * 4f);
                break;
            case Mode.Recoil:
                _t += dt;
                float k = Mathf.Clamp(_t / SnapTime, 0f, 1f);
                _ext = _from * (1f - k * k * (3f - 2f * k));
                if (k >= 1f) { _mode = Mode.Hold; _clearFor = 0f; }
                break;
            case Mode.Hold:
                _ext = 0f;
                _clearFor = _clear ? _clearFor + dt : 0f;
                if (_clearFor >= ClearHold) { _mode = Mode.Cycle; _phase = 0f; }
                break;
        }
        Apply();
    }

    public override void OnContact()
    {
        if (_mode != Mode.Cycle) return;
        _mode = Mode.Recoil;
        _from = _ext;
        _t = 0f;
        _clear = false;
        _clearFor = 0f;
        _redness = 1f;
        Apply();
    }

    public override void PlayerClear(bool clear) => _clear = clear;

    private void Apply()
    {
        float x = _ext * _travel;
        _block.Position = new Vector3(x, 0f, 0f);
        float start = -HalfExtents.X - _back, end = x - HalfExtents.X + 0.02f;
        _rod.Transform = new Transform3D(Basis.FromScale(new Vector3(Mathf.Max(0.02f, end - start), 1f, 1f)), new Vector3(start, 0f, 0f));
        _sleeve.Transform = new Transform3D(Basis.FromScale(new Vector3(Mathf.Max(0.02f, (end - start) * 0.52f), 1f, 1f)), new Vector3(start, 0f, 0f));

        Color c = _idle.Lerp(RoomPal.Red, _redness);
        float pulse = _mode != Mode.Cycle ? 1.5f : 0.85f + 0.35f * _ext;
        float lamp = 1.6f;
        if (_mode == Mode.Cycle)
        {
            // The housing lamp blinks shortly before the pad leaves and stays lit while it is out.
            if (_phase > DwellIn - 0.55f && _phase < DwellIn) lamp = Mathf.PosMod(_phase * 7f, 1f) < 0.5f ? 1.5f : 0.2f;
            else lamp = _ext > 0.02f ? 1.3f : 0.35f;
        }
        var tint = new Vector3(c.R, c.G, c.B);
        _strips.SetInstanceShaderParameter("tint", tint);
        _strips.SetInstanceShaderParameter("power", pulse);
        _lamp.SetInstanceShaderParameter("tint", tint);
        _lamp.SetInstanceShaderParameter("power", lamp);
        _light.LightColor = c.LinearToSrgb();
        _light.LightEnergy = 0.8f * pulse;
    }
}
