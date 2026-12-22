using Godot;

namespace Nightglass;

/// <summary>Colours shared by both rooms (converted to linear because they travel as vertex colours).</summary>
internal static class RoomPal
{
    public static Color L(float r, float g, float b, float a = 0f)
    {
        Color c = new Color(r, g, b).SrgbToLinear();
        c.A = a;
        return c;
    }

    /// <summary>Emissive colour for the glow batches; energy 0..16.</summary>
    public static Color E(Color c, float energy) => new(c.R, c.G, c.B, Mathf.Clamp(energy / 16f, 0f, 1f));
    /// <summary>Worn paint on concrete, tile or floor.</summary>
    public static Color P(Color c, float coverage = 1f) => new(c.R, c.G, c.B, coverage);

    public static readonly Color White = new(1f, 1f, 1f, 0f);
    public static readonly Color Graphite = L(0.21f, 0.245f, 0.26f);
    public static readonly Color Dark = L(0.115f, 0.135f, 0.145f);
    public static readonly Color Black = L(0.055f, 0.065f, 0.07f);
    public static readonly Color Teal = L(0.13f, 0.33f, 0.35f);
    public static readonly Color TealDeep = L(0.10f, 0.23f, 0.25f);
    public static readonly Color Steel = L(0.50f, 0.54f, 0.55f, 1f);
    public static readonly Color SteelDark = L(0.27f, 0.30f, 0.31f, 1f);
    public static readonly Color Yellow = L(0.93f, 0.66f, 0.10f);
    public static readonly Color Orange = L(0.80f, 0.38f, 0.10f);
    public static readonly Color OffWhite = L(0.80f, 0.86f, 0.84f);
    public static readonly Color Olive = L(0.30f, 0.33f, 0.22f);
    public static readonly Color Amber = L(1f, 0.66f, 0.20f);
    public static readonly Color Cyan = L(0.28f, 0.90f, 1f);
    public static readonly Color Magenta = L(0.92f, 0.34f, 1f);
    public static readonly Color Red = L(1f, 0.20f, 0.12f);
    public static readonly Color CoolWhite = L(0.84f, 0.95f, 1f);
}

/// <summary>Common construction code of both rooms: batches, colliders, lights, environment.</summary>
public abstract partial class FacilityRoom : Room
{
    internal readonly RoomGeo Shell = new(), Concrete = new(), Floor = new(), Metal = new(), Trim = new(), Stripe = new(),
        Glow = new(), Glass = new(), Wire = new(), Screen = new();

    private StaticBody3D _body;
    private ShaderMaterial _screenMat;
    private float _time;

    internal abstract void Construct();

    protected FacilityRoom() => RoomMat.Prepare();

    internal static Vector3 V(float x, float y, float z) => new(x, y, z);

    protected float RoomTime => _time;

    protected void BeginColliders()
    {
        _body = new StaticBody3D { Name = "World", CollisionLayer = Layers.World, CollisionMask = 0 };
        AddChild(_body);
    }

    protected void Collider(in Transform3D t, Vector3 half)
        => _body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = half * 2f }, Transform = t });

    /// <summary>Registers interior scenery: layout entry plus an identical collider.</summary>
    protected Transform3D Solid(Vector3 centre, Vector3 half, float yawDeg = 0f)
    {
        var t = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), centre);
        Layout.Solids.Add(new SolidBox { Xform = t, Half = half });
        Collider(t, half);
        return t;
    }

    /// <summary>Thick floor, ceiling and outer walls around the playable volume.</summary>
    protected void ShellColliders(Aabb a)
    {
        Vector3 c = a.GetCenter(), h = a.Size * 0.5f;
        const float k = 1f;
        Collider(new(Basis.Identity, V(c.X, -k, c.Z)), V(h.X + 2 * k, k, h.Z + 2 * k));
        Collider(new(Basis.Identity, V(c.X, a.End.Y + k, c.Z)), V(h.X + 2 * k, k, h.Z + 2 * k));
        Collider(new(Basis.Identity, V(a.Position.X - k, c.Y, c.Z)), V(k, h.Y + k, h.Z + 2 * k));
        Collider(new(Basis.Identity, V(a.End.X + k, c.Y, c.Z)), V(k, h.Y + k, h.Z + 2 * k));
        Collider(new(Basis.Identity, V(c.X, c.Y, a.Position.Z - k)), V(h.X + 2 * k, h.Y + k, k));
        Collider(new(Basis.Identity, V(c.X, c.Y, a.End.Z + k)), V(h.X + 2 * k, h.Y + k, k));
    }

    protected SpotLight3D Spot(Vector3 at, Vector3 target, Color color, float energy, float range, float angle, bool shadow, float fog = 1f, float soft = 0.7f)
    {
        Vector3 d = target - at;
        var l = new SpotLight3D
        {
            Transform = new Transform3D(Basis.LookingAt(d, Mathf.Abs(d.Normalized().Y) > 0.98f ? Vector3.Forward : Vector3.Up), at),
            LightColor = color, LightEnergy = energy, SpotRange = range, SpotAngle = angle, SpotAttenuation = 1f, SpotAngleAttenuation = soft,
            ShadowEnabled = shadow, ShadowBias = 0.04f, ShadowNormalBias = 1.2f, ShadowBlur = 1.3f,
            LightVolumetricFogEnergy = fog, LightBakeMode = Light3D.BakeMode.Disabled, LightSpecular = 0.05f,
        };
        AddChild(l);
        return l;
    }

    protected OmniLight3D Omni(Vector3 at, Color color, float energy, float range, float specular = 0.35f, float fog = 0.5f)
    {
        var l = new OmniLight3D
        {
            Position = at, LightColor = color, LightEnergy = energy, OmniRange = range, OmniAttenuation = 1.1f,
            LightSpecular = specular, LightVolumetricFogEnergy = fog, LightBakeMode = Light3D.BakeMode.Disabled,
        };
        AddChild(l);
        return l;
    }

    protected Godot.Environment MakeEnvironment(Color ambient, float ambientEnergy, float fogDensity, Color fogAlbedo, float exposure)
    {
        var e = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.012f, 0.018f, 0.022f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = ambient,
            AmbientLightEnergy = ambientEnergy,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Bg,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = exposure,
            SsrEnabled = RoomFactory.ScreenSpaceReflections, SsrMaxSteps = 40, SsrFadeIn = 0.12f, SsrFadeOut = 2f, SsrDepthTolerance = 0.35f,
            SsaoEnabled = true, SsaoRadius = 0.85f, SsaoIntensity = 3.0f, SsaoPower = 1.5f, SsaoLightAffect = 0.22f,
            SsilEnabled = true, SsilRadius = 3.2f, SsilIntensity = 0.85f, SsilSharpness = 0.96f, SsilNormalRejection = 1f,
            GlowEnabled = true, GlowIntensity = 0.62f, GlowStrength = 1.05f, GlowBloom = 0.035f, GlowHdrThreshold = 1.05f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
            VolumetricFogEnabled = true, VolumetricFogDensity = fogDensity, VolumetricFogAlbedo = fogAlbedo,
            VolumetricFogLength = 44f, VolumetricFogAmbientInject = 0.08f, VolumetricFogAnisotropy = 0.55f, VolumetricFogDetailSpread = 1.6f,
            AdjustmentEnabled = true, AdjustmentContrast = 1.13f, AdjustmentSaturation = 1.14f,
        };
        AddChild(new WorldEnvironment { Name = "Environment", Environment = e });
        return e;
    }

    protected void Probe(Aabb a)
    {
        AddChild(new ReflectionProbe
        {
            Name = "Probe", Position = a.GetCenter(), Size = a.Size + new Vector3(0.2f, 0.2f, 0.2f),
            // The default 1 m blend margin would fade the probe out exactly where it matters: on the floor.
            BlendDistance = 0.05f,
            OriginOffset = new Vector3(0f, 2.2f - a.GetCenter().Y, 0f), BoxProjection = true, Interior = true, EnableShadows = false, MaxDistance = 60f,
            UpdateMode = ReflectionProbe.UpdateModeEnum.Once, AmbientMode = ReflectionProbe.AmbientModeEnum.Disabled, Intensity = 1f,
        });
    }

    protected void CommitBatches(ShaderMaterial shell, ShaderMaterial floor, Color screenInk)
    {
        bool lab = Layout.Area == AreaId.Condition;
        ShaderMaterial metal = RoomMat.Make("room_metal", ("dirt_amount", lab ? 0.16f : 0.6f), ("edge_wear", lab ? 0f : 1f));
        Shell.Commit(this, "Shell", shell, false);
        Concrete.Commit(this, "Concrete", RoomMat.Make("room_concrete", ("base_color", new Color(0.41f, 0.45f, 0.455f)), ("panel", new Vector2(2.4f, 1.3f)), ("panel_offset", new Vector2(1.2f, 0f)), ("relief_strength", 0.30f)), true);
        Floor.Commit(this, "Floor", floor, false);
        Metal.Commit(this, "Metal", metal, true);
        Trim.Commit(this, "Trim", metal, false);
        Stripe.Commit(this, "Stripes", RoomMat.Make("room_metal", ("stripes", 1f), ("gloss", 0.35f)), false);
        Glow.Commit(this, "Glow", RoomMat.Make("room_glow"), false);
        Glass.Commit(this, "Glass", RoomMat.Make("room_glass"), false);
        Wire.Commit(this, "Wire", RoomMat.Make("room_wire"), false);
        _screenMat = RoomMat.Make("room_screen", ("ink", screenInk));
        Screen.Commit(this, "Screens", _screenMat, false);
    }

    public override void Animate(float dt)
    {
        _time += dt;
        _screenMat?.SetShaderParameter("room_time", _time);
    }

    // --- shared set pieces ------------------------------------------------------------------------

    /// <summary>Glowing start ring with ticks and lettering.</summary>
    protected void StartRing(Vector3 at, Color col)
    {
        var c = new Vector2(at.X, at.Z);
        Floor.FloorArc(c, 0f, 1.42f, RoomPal.P(RoomPal.Black, 0.55f), 0f, 0f, y: 0.002f);
        Floor.FloorArc(c, 1.06f, 1.16f, RoomPal.P(col), 2.6f, 0f);
        Floor.FloorArc(c, 0.92f, 0.94f, RoomPal.P(col), 1.2f, 0f);
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Pi * 0.5f + Mathf.Pi * 0.25f;
            Floor.FloorArc(c, 1.24f, 1.36f, RoomPal.P(col), 1.6f, 0f, a - 0.42f, a + 0.42f, 20);
        }
        for (int i = 0; i < 4; i++)
        {
            Vector2 d = Vector2.FromAngle(i * Mathf.Pi * 0.5f);
            Floor.FloorPath([c + d * 0.72f, c + d * 0.90f], 0.05f, RoomPal.P(col), 1.2f, 0f, 0.005f);
        }
        Floor.Text("START", V(at.X, 0.005f, at.Z - 2.02f), RoomFace.Up, 0.40f, RoomPal.P(col), new Vector2(1.7f, 0f), 1f);
        for (int i = 0; i < 2; i++)
        {
            float z = at.Z - 2.62f - i * 0.30f;
            Floor.FloorPath([new(at.X - 0.42f, z + 0.18f), new(at.X, z), new(at.X + 0.42f, z + 0.18f)], 0.09f, RoomPal.P(col), 1.3f - i * 0.5f, 0f);
        }
    }

    /// <summary>Hazard warning plate: yellow triangle, exclamation mark and caption.</summary>
    internal void HazardSign(Vector3 at, RoomFace f, string caption, float w = 0.62f)
    {
        Basis b = RoomGeo.Facing(f);
        float h = w * 1.32f;
        Trim.Box(new Transform3D(b, at + b.Z * 0.012f), V(w * 0.5f, h * 0.5f, 0.012f), RoomPal.Yellow, 0.006f);
        Vector3 o = at + b.Z * 0.027f;
        Trim.Fan(new Transform3D(b, o + b.Y * (h * 0.07f)), w * 0.46f, 3, Mathf.Pi * 0.5f, RoomPal.Black);
        Trim.Fan(new Transform3D(b, o + b.Y * (h * 0.07f) + b.Z * 0.002f), w * 0.35f, 3, Mathf.Pi * 0.5f, RoomPal.Yellow);
        Trim.Text("!", new Transform3D(b, o + b.Y * (h * 0.085f) + b.Z * 0.004f), w * 0.30f, RoomPal.Black);
        Trim.Rect(new Transform3D(b, o - b.Y * (h * 0.385f)), w * 0.94f, h * 0.17f, RoomPal.Black, RoomGeo.NoEdge);
        float cap = Mathf.Min(h * 0.085f, w * 0.86f / Mathf.Max(1f, RoomGlyphs.Get(caption).Width * 0.9f));
        Trim.Text(caption, new Transform3D(b, o - b.Y * (h * 0.385f) + b.Z * 0.002f), cap, RoomPal.Yellow);
    }

    /// <summary>Louvred vent on a wall.</summary>
    internal void Vent(Vector3 at, RoomFace f, float w, float h)
    {
        Basis b = RoomGeo.Facing(f);
        Trim.Rect(new Transform3D(b, at + b.Z * 0.006f), w, h, RoomPal.Black, RoomGeo.NoEdge);
        void Bar(float x, float y, float hx, float hy) => Trim.Box(new Transform3D(b, at + b.X * x + b.Y * y + b.Z * 0.03f), V(hx, hy, 0.03f), RoomPal.Graphite, 0.006f);
        Bar(-w * 0.5f, 0f, 0.03f, h * 0.5f + 0.03f); Bar(w * 0.5f, 0f, 0.03f, h * 0.5f + 0.03f);
        Bar(0f, -h * 0.5f, w * 0.5f, 0.03f); Bar(0f, h * 0.5f, w * 0.5f, 0.03f);
        int n = Mathf.Max(3, Mathf.RoundToInt(h / 0.085f));
        for (int i = 0; i < n; i++)
        {
            float y = -h * 0.5f + h * (i + 0.5f) / n;
            Trim.Box(new Transform3D(b * new Basis(Vector3.Right, 0.7f), at + b.Y * y + b.Z * 0.028f), V(w * 0.5f - 0.02f, h * 0.36f / n, 0.004f), RoomPal.Graphite, 0f);
        }
    }

    /// <summary>Straight pipe with flange couplings.</summary>
    internal void Pipe(Vector3 a, Vector3 b, float r, Color col, float every = 3.5f)
    {
        Trim.Cylinder(a, b, r, col, 14);
        Vector3 d = b - a;
        float len = d.Length();
        d /= len;
        for (float s = every * 0.5f; s < len; s += every)
            Trim.Cylinder(a + d * (s - 0.045f), a + d * (s + 0.045f), r * 1.28f, RoomPal.SteelDark, 14);
    }
}
