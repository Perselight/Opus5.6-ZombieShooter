using System;
using System.Collections.Generic;
using Godot;
using RS = Godot.RenderingServer;

namespace Nightglass;

/// <summary>A MultiMesh with a CPU-side buffer: 12 transform + 4 colour + 4 custom floats per instance.</summary>
public sealed class Batch
{
    public const int Stride = 20;
    public readonly float[] Buf; public readonly int Max; public int Count;
    readonly MultiMesh _mm; public readonly MultiMeshInstance3D Node; int _shown = -1;

    public Batch(Node3D parent, Mesh mesh, Material mat, int max, bool shadows = false)
    {
        Max = max; Buf = new float[max * Stride];
        _mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = max, VisibleInstanceCount = 0, CustomAabb = new Aabb(new Vector3(-40, -5, -40), new Vector3(80, 30, 80)) };
        Node = new MultiMeshInstance3D { Multimesh = _mm, MaterialOverride = mat, CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-40, -5, -40), new Vector3(80, 30, 80)) };
        parent.AddChild(Node);
    }

    public void Set(int i, Vector3 x, Vector3 y, Vector3 z, Vector3 o, Color c, float a, float b, float d, float e)
    {
        int k = i * Stride; var f = Buf;
        f[k] = x.X; f[k + 1] = y.X; f[k + 2] = z.X; f[k + 3] = o.X;
        f[k + 4] = x.Y; f[k + 5] = y.Y; f[k + 6] = z.Y; f[k + 7] = o.Y;
        f[k + 8] = x.Z; f[k + 9] = y.Z; f[k + 10] = z.Z; f[k + 11] = o.Z;
        f[k + 12] = c.R; f[k + 13] = c.G; f[k + 14] = c.B; f[k + 15] = c.A;
        f[k + 16] = a; f[k + 17] = b; f[k + 18] = d; f[k + 19] = e;
    }

    public void Push()
    {
        if (Count == 0 && _shown == 0) return;
        if (Count > 0) RS.MultimeshSetBuffer(_mm.GetRid(), Buf);
        if (_shown != Count) { _mm.VisibleInstanceCount = Count; _shown = Count; }
    }
}

/// <summary>Particles, blood, marks and flashes. Everything is simulated on the CPU against the room's boxes.</summary>
public partial class Fx : Node3D
{
    static Fx I;
    readonly Random _r = new(77);
    WorldQuery _w;

    struct Drop { public Vector3 P, V; public float S, Life; public bool Hard; }
    struct Frag { public Vector3 P, V, W; public Basis B; public float S; public Walker Owner; public bool Rest; public float Rested; public Color C; public float Drip; }
    struct Spark { public Vector3 P, V; public float Life, Max, S; public Color C; public bool Grav; }
    struct Puff { public Vector3 P, V; public float Life, Max, S0, S1, Rot, A, Kind; public Color C; }
    struct Case { public Vector3 P, V, W; public Basis B; public float Life; public int Kind, Bounce; public bool Rest; }
    struct Line { public Vector3 A, B; public float Life; public float W; }

    Drop[] _drops = new Drop[2600]; int _nd;
    Frag[] _frags = new Frag[700]; int _nf;
    Spark[] _sparks = new Spark[900]; int _ns;
    Puff[] _puffs = new Puff[420]; int _np;
    Case[] _cases = new Case[90]; int _nc, _caseNext;
    Line[] _lines = new Line[40]; int _nl;
    Batch _bDrop, _bStain, _bFrag, _bSpark, _bPuff, _bMark, _bLine; readonly Batch[] _bCase = new Batch[7];
    int _stainNext, _markNext, _settled; bool _stainDirty, _markDirty;
    readonly Dictionary<long, int> _stainGrid = new();
    readonly List<(OmniLight3D l, float life, float max, float e)> _lights = new(); int _lightNext;
    const int MaxStains = 5200, MaxMarks = 700;

    public static int Moving => I?._nd ?? 0;
    public static int Settled => I?._settled ?? 0;

    float R(float a, float b) => a + (b - a) * (float)_r.NextDouble();
    Vector3 RV(float s) => new(R(-s, s), R(-s, s), R(-s, s));

    public override void _Ready()
    {
        I = this;
        var ball = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 8, Rings = 4 };
        var blood = new StandardMaterial3D { AlbedoColor = new Color(0.30f, 0.010f, 0.012f), Roughness = 0.06f, MetallicSpecular = 0.7f, VertexColorUseAsAlbedo = false };
        _bDrop = new Batch(this, ball, blood, _drops.Length);
        _bFrag = new Batch(this, Chunk(), Sh(FragCode), _frags.Length, true);
        _bStain = new Batch(this, new PlaneMesh { Size = Vector2.One }, Sh(StainCode, 1), MaxStains);
        _bMark = new Batch(this, new PlaneMesh { Size = Vector2.One }, Sh(MarkCode, 0), MaxMarks);
        _bSpark = new Batch(this, new BoxMesh { Size = Vector3.One }, Sh(SparkCode), _sparks.Length);
        _bLine = new Batch(this, new BoxMesh { Size = Vector3.One }, Sh(SparkCode), _lines.Length);
        _bPuff = new Batch(this, new QuadMesh { Size = Vector2.One }, Sh(PuffCode, 3), _puffs.Length);
        var brass = new StandardMaterial3D { AlbedoColor = new Color(0.78f, 0.56f, 0.22f), Metallic = 1f, Roughness = 0.28f };
        foreach (WeaponId id in Enum.GetValues(typeof(WeaponId)))
        {
            Mesh m = null; try { m = WeaponRigFactory.CaseMesh(id); } catch { }
            if (m == null) continue;
            _bCase[(int)id] = new Batch(this, m, m.SurfaceGetMaterial(0) ?? brass, _cases.Length);
        }
        for (int i = 0; i < 6; i++) { var l = new OmniLight3D { Visible = false, ShadowEnabled = false, OmniAttenuation = 1.3f, LightSpecular = 0.4f }; AddChild(l); _lights.Add((l, 0, 1, 0)); }
    }

    ShaderMaterial Sh(string code, int prio = 0)
    {
        var m = new ShaderMaterial { Shader = new Shader { Code = code }, RenderPriority = prio };
        if (code.Contains("noise3")) m.SetShaderParameter("noise3", BodyMaterials.Noise);
        return m;
    }

    ArrayMesh Chunk()
    {
        // lumpy piece of tissue
        var sm = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 10, Rings = 6 };
        var a = sm.GetMeshArrays(); var v = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var n = a[(int)Mesh.ArrayType.Normal].AsVector3Array();
        for (int i = 0; i < v.Length; i++) { float k = 0.62f + 0.75f * Noise3.Value(v[i] * 3.1f + Vector3.One * 5, 3) + 0.25f * Noise3.Value(v[i] * 7.3f, 5); v[i] = v[i] * k * new Vector3(1.15f, 0.72f, 0.95f); n[i] = (n[i] + new Vector3(Noise3.Value(v[i] * 9, 1) - 0.5f, Noise3.Value(v[i] * 9, 2) - 0.5f, Noise3.Value(v[i] * 9, 4) - 0.5f) * 0.9f).Normalized(); }
        a[(int)Mesh.ArrayType.Vertex] = v; a[(int)Mesh.ArrayType.Normal] = n;
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); return m;
    }

    GpuParticles3D _dust;

    public void Setup(WorldQuery w)
    {
        _w = w; ClearAll();
        _dust?.QueueFree(); var a = w.Playable;
        _dust = new GpuParticles3D
        {
            Amount = 1500, Lifetime = 16, Preprocess = 16, Randomness = 1, FixedFps = 30, Interpolate = true, Position = a.GetCenter(), VisibilityAabb = new Aabb(-a.Size * 0.6f, a.Size * 1.2f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ProcessMaterial = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = a.Size * 0.5f, Gravity = new Vector3(0, -0.012f, 0), Direction = Vector3.Right, Spread = 180, InitialVelocityMin = 0.02f, InitialVelocityMax = 0.09f, ScaleMin = 0.5f, ScaleMax = 1.6f },
            DrawPass1 = new QuadMesh { Size = Vector2.One * 0.0075f }, MaterialOverride = Sh(DustCode, 2)
        };
        AddChild(_dust);
    }

    const string DustCode = @"shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
varying float f;
void vertex(){
	vec4 c = VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0); float s = length(MODEL_MATRIX[0].xyz); f = smoothstep(0.35, 1.2, -c.z) * smoothstep(13.0, 5.0, -c.z);
	c.xy += VERTEX.xy * s; POSITION = PROJECTION_MATRIX * c; VERTEX = c.xyz;
}
void fragment(){ float r = length(UV * 2.0 - 1.0); ALBEDO = vec3(0.55, 0.78, 0.86) * 0.34; ALPHA = smoothstep(1.0, 0.0, r) * f * 0.55; }";

    public void ClearAll()
    {
        _nd = _nf = _ns = _np = _nc = _nl = 0; _bStain.Count = _bMark.Count = 0; _stainNext = _markNext = _settled = 0; _stainGrid.Clear(); _pools.Clear(); _stainDirty = _markDirty = true; _caseNext = 0;
        Render(0);
    }

    /// <summary>Remove loose fragments that belong to walkers being replaced. Room stains stay.</summary>
    public static void RemoveOwned(Walker w) { if (I == null) return; for (int i = I._nf - 1; i >= 0; i--) if (w == null || I._frags[i].Owner == w) I._frags[i] = I._frags[--I._nf]; }
    public static int FragmentCount(Walker w) { int n = 0; if (I != null) for (int i = 0; i < I._nf; i++) if (I._frags[i].Owner == w) n++; return n; }

    // ---- emitters ----------------------------------------------------------------------------

    public static void BloodBurst(Vector3 at, Vector3 dir, int n, float speed, float spread) => I?.Burst(at, dir, n, speed, spread, false);

    void Burst(Vector3 at, Vector3 dir, int n, float speed, float spread, bool hard)
    {
        dir = dir.LengthSquared() > 1e-5f ? dir.Normalized() : Vector3.Up;
        n = (int)(n * 1.7f);
        for (int i = 0; i < n; i++)
        {
            if (_nd >= _drops.Length) return;
            float k = R(0.25f, 1f); k *= k;
            _drops[_nd++] = new Drop { P = at + RV(0.012f), V = (dir + RV(spread)).Normalized() * speed * (0.35f + 1.1f * k) + new Vector3(0, R(0, 0.8f), 0), S = R(0.004f, 0.0135f) * (1.15f - 0.5f * k), Life = 5, Hard = hard };
        }
    }

    public static void Drip(Vector3 at, Vector3 vel, float rate)
    {
        if (I == null || I._nd >= I._drops.Length) return;
        I._drops[I._nd++] = new Drop { P = at + I.RV(0.01f), V = vel.LimitLength(3f) + I.RV(0.12f), S = I.R(0.009f, 0.015f) + MathF.Min(0.008f, rate * 0.003f), Life = 5 };
    }

    /// <summary>Heavy head impacts: directional spray that reaches walls plus a short-lived mist.</summary>
    public static void HeadSpray(Vector3 at, Vector3 dir, float power)
    {
        if (I == null) return;
        I.Burst(at, dir + Vector3.Up * 0.18f, (int)(60 * power), 7.5f * MathF.Sqrt(power), 0.32f, true);
        I.Burst(at, dir + Vector3.Up * 0.5f, (int)(30 * power), 3.2f, 0.8f, true);
        Mist(at, dir, 0.42f * power); Mist(at + dir * 0.25f, dir, 0.34f * power);
    }

    public static void Mist(Vector3 at, Vector3 dir, float size)
    {
        if (I == null) return;
        for (int i = 0; i < 4; i++) I.AddPuff(at + I.RV(size * 0.2f), dir.Normalized() * I.R(0.5f, 1.8f) + I.RV(0.3f), I.R(0.35f, 0.7f), size * 0.35f, size * I.R(1.0f, 1.7f), 0.34f, new Color(0.30f, 0.012f, 0.014f), 0);
    }

    public static void Fragments(Vector3 at, Vector3 dir, int n, float size, Walker owner)
    {
        if (I == null) return;
        float sp = Math.Clamp(dir.Length(), 1f, 7f); dir = dir.LengthSquared() > 1e-5f ? dir.Normalized() : Vector3.Up;
        for (int i = 0; i < n; i++)
        {
            if (I._nf >= I._frags.Length) { I._frags[I._r.Next(I._nf)] = I._frags[--I._nf]; }
            float s = size * I.R(0.55f, 1.5f); bool bone = I._r.Next(5) == 0;
            I._frags[I._nf++] = new Frag { P = at + I.RV(size), V = (dir + I.RV(0.75f)) * sp * I.R(0.3f, 0.9f) + new Vector3(0, I.R(0.4f, 2.4f), 0), W = I.RV(14), B = Basis.FromEuler(I.RV(3)), S = s, Owner = owner, C = bone ? new Color(0.62f, 0.52f, 0.40f) : new Color(I.R(0.20f, 0.36f), I.R(0.008f, 0.03f), I.R(0.010f, 0.025f)) };
        }
    }

    public static void Sparks(Vector3 at, Vector3 n, int count, float speed, Color c)
    {
        if (I == null) return;
        for (int i = 0; i < count && I._ns < I._sparks.Length; i++)
        {
            float l = I.R(0.10f, 0.42f);
            I._sparks[I._ns++] = new Spark { P = at, V = (n + I.RV(0.85f)).Normalized() * speed * I.R(0.25f, 1.1f), Life = l, Max = l, S = I.R(0.0025f, 0.006f), C = c, Grav = true };
        }
    }

    void AddPuff(Vector3 p, Vector3 v, float life, float s0, float s1, float a, Color c, float kind)
    {
        if (_np >= _puffs.Length) return;
        _puffs[_np++] = new Puff { P = p, V = v, Life = life, Max = life, S0 = s0, S1 = s1, A = a, C = c, Kind = kind, Rot = R(0, 6.28f) };
    }

    public static void Smoke(Vector3 at, Vector3 dir, int n, float size, float alpha)
    {
        if (I == null) return;
        for (int i = 0; i < n; i++) I.AddPuff(at + I.RV(size * 0.15f), dir * I.R(0.3f, 1.4f) + new Vector3(0, I.R(0.1f, 0.35f), 0) + I.RV(0.12f), I.R(0.7f, 1.7f), size * 0.4f, size * I.R(1.6f, 3f), alpha * I.R(0.6f, 1f), new Color(0.42f, 0.45f, 0.48f), 0);
    }

    /// <summary>A round striking scenery.</summary>
    public static void WorldHit(Vector3 at, Vector3 n, float J, bool blade = false)
    {
        if (I == null) return;
        float c = MathF.Cbrt(J);
        I.Mark(at, n, blade ? 0.16f : 0.085f + 0.026f * c, blade ? 2 : 0);
        Sparks(at, n, (int)(4 + c * 2), 4f + c * 0.4f, new Color(1f, 0.72f, 0.36f));
        for (int i = 0; i < 2 + (int)(c * 0.5f); i++) I.AddPuff(at + n * 0.02f, n * I.R(0.5f, 1.6f) + I.RV(0.3f), I.R(0.4f, 0.9f), 0.04f + 0.01f * c, 0.14f + 0.05f * c, 0.30f, new Color(0.40f, 0.41f, 0.41f), 0);
        // chips
        for (int i = 0; i < 3 && I._ns < I._sparks.Length; i++) I._sparks[I._ns++] = new Spark { P = at, V = (n + I.RV(0.7f)) * I.R(1f, 3f), Life = 0.6f, Max = 0.6f, S = I.R(0.006f, 0.012f), C = new Color(0.10f, 0.10f, 0.10f), Grav = true };
    }

    void Mark(Vector3 at, Vector3 n, float size, float kind)
    {
        Basis b = Facing(n, R(0, 6.28f)); int i = _markNext; _markNext = (_markNext + 1) % MaxMarks; _bMark.Count = Math.Max(_bMark.Count, i + 1);
        _bMark.Set(i, b.X * size, b.Y, b.Z * size, at + n * (0.004f + 0.00001f * i), Colors.White, R(0, 1), kind, 0, 0); _markDirty = true;
    }

    static Basis Facing(Vector3 n, float rot)
    {
        Vector3 t = MathF.Abs(n.Y) > 0.9f ? Vector3.Right : Vector3.Up; Vector3 x = t.Cross(n).Normalized();
        x = x.Rotated(n, rot); return new Basis(x, n, x.Cross(n));
    }

    public static void Explosion(Vector3 at, Vector3 n, float radius, float J, bool onWorld)
    {
        if (I == null) return;
        float s = radius;
        I.AddPuff(at + n * 0.05f, Vector3.Zero, 0.07f + 0.02f * s, s * 0.8f, s * 2.6f, 1f, new Color(1f, 0.72f, 0.40f), 2);
        for (int i = 0; i < 13; i++) I.AddPuff(at + n * 0.12f * s + I.RV(s * 0.30f), (n * 0.9f + I.RV(1.0f) + Vector3.Up * 0.35f) * s * 2.7f, I.R(0.22f, 0.50f) + 0.08f * s, s * 0.30f, s * I.R(0.75f, 1.45f), 1f, new Color(1f, 0.52f, 0.16f), 1);
        for (int i = 0; i < 12; i++) I.AddPuff(at + n * 0.1f + I.RV(s * 0.35f), (n * 0.7f + I.RV(0.8f) + Vector3.Up * 0.4f) * s * 1.2f, I.R(1.0f, 2.6f), s * 0.4f, s * I.R(1.5f, 2.6f), 0.30f, new Color(0.105f, 0.10f, 0.10f), 0);
        Sparks(at + n * 0.03f, n, (int)(46 + 44 * s), 7f + 5f * s, new Color(1f, 0.50f, 0.14f));
        Light(at + n * 0.25f, new Color(1f, 0.62f, 0.30f), 5f + 5f * s, 3f + 5f * s, 0.16f + 0.05f * s);
        if (onWorld) I.Mark(at, n, 0.35f + s * 0.75f, 1);
    }

    public static void Light(Vector3 at, Color c, float energy, float range, float life)
    {
        if (I == null) return;
        int i = I._lightNext; I._lightNext = (i + 1) % I._lights.Count; var l = I._lights[i].l;
        l.Position = at; l.LightColor = c; l.OmniRange = range; l.LightEnergy = energy; l.Visible = true; I._lights[i] = (l, life, life, energy);
    }

    public static void Tracer(Vector3 a, Vector3 b, float w) { if (I == null) return; int k = I._nl < I._lines.Length ? I._nl++ : I._r.Next(I._lines.Length); I._lines[k] = new Line { A = a, B = b, Life = 0.045f, W = w }; }

    public static void Case_(WeaponId id, Vector3 p, Vector3 v, Basis b)
    {
        if (I == null || I._bCase[(int)id] == null) return;
        int k = I._nc < I._cases.Length ? I._nc++ : I._caseNext; I._caseNext = (I._caseNext + 1) % I._cases.Length;
        I._cases[k] = new Case { P = p, V = v, W = I.RV(22), B = b, Life = 14, Kind = (int)id };
    }

    // ---- stains ------------------------------------------------------------------------------

    void Stain(Vector3 at, Vector3 n, float size, Vector3 vel)
    {
        _settled++;
        // a drop landing in an existing mark enlarges it
        bool floor = n.Y > 0.9f;
        long key = floor ? ((long)MathF.Floor(at.X / 0.11f) & 0xfffff) << 24 | ((long)MathF.Floor(at.Z / 0.11f) & 0xfffff) : 0;
        if (floor && _stainGrid.TryGetValue(key, out int j) && j < _bStain.Count)
        {
            int k = j * Batch.Stride; var f = _bStain.Buf; float g = MathF.Sqrt(f[k] * f[k] + f[k + 4] * f[k + 4] + f[k + 8] * f[k + 8]);
            if (g < 0.62f) { float m = MathF.Min(1.35f, 1f + size * 0.55f / g); for (int q = 0; q < 11; q++) if (q % 4 != 3 && q % 4 != 1) f[k + q] *= m; f[k + 17] = MathF.Min(1f, f[k + 17] + 0.06f); _stainDirty = true; return; }
        }
        int i = _stainNext; _stainNext = (_stainNext + 1) % MaxStains; _bStain.Count = Math.Max(_bStain.Count, i + 1);
        Basis b = Facing(n, R(0, 6.28f)); float sx = 1, sz = 1;
        Vector3 tv = vel - n * vel.Dot(n); float tl = tv.Length();
        if (tl > 0.8f) { Vector3 z = tv / tl; b = new Basis(n.Cross(z).Normalized(), n, z); sz = 1f + MathF.Min(2.2f, tl * 0.22f); }
        else if (!floor && MathF.Abs(n.Y) < 0.5f) { b = new Basis(n.Cross(Vector3.Down).Normalized(), n, Vector3.Down); sz = R(1f, 2.6f); }
        _bStain.Set(i, b.X * size * sx, b.Y, b.Z * size * sz, at + n * (0.0025f + (i % 97) * 0.00002f), Colors.White, R(0, 1), R(0.25f, 0.55f), 0, 0);
        if (floor) _stainGrid[key] = i;
        _stainDirty = true;
    }

    readonly Dictionary<Part, (int i, float s)> _pools = new();

    /// <summary>A fallen body bleeds into a slowly spreading pool.</summary>
    public static void Pool(Part p, Vector3 at, float rate, float limit)
    {
        if (I == null || I._w == null || !I._w.Ray(at + Vector3.Up * 0.05f, Vector3.Down, 0.6f, out float t, out Vector3 n) || n.Y < 0.9f) return;
        Vector3 f = at + Vector3.Up * 0.05f + Vector3.Down * t;
        if (!I._pools.TryGetValue(p, out var q))
        {
            q = (I._stainNext, 0.24f); I._stainNext = (I._stainNext + 1) % MaxStains; I._bStain.Count = Math.Max(I._bStain.Count, q.i + 1); I._settled++;
            Basis b = Facing(n, I.R(0, 6.28f)); I._bStain.Set(q.i, b.X * q.s, b.Y, b.Z * q.s, f + n * (0.0021f + (q.i % 89) * 0.00002f), Colors.White, I.R(0, 1), 0.75f, 1f, 0);
        }
        float g = MathF.Min(limit, q.s + (limit - q.s) * MathF.Min(0.32f, 0.13f + rate * 0.06f)), k = g / q.s; int o = q.i * Batch.Stride; var v = I._bStain.Buf;
        for (int c = 0; c < 11; c++) if (c % 4 != 3 && c % 4 != 1) v[o + c] *= k;
        I._pools[p] = (q.i, g); I._stainDirty = true;
    }

    // ---- simulation --------------------------------------------------------------------------

    public void Tick(float dt)
    {
        if (_w == null) return;
        var g = new Vector3(0, -9.8f, 0);
        for (int i = _nd - 1; i >= 0; i--)
        {
            ref var d = ref _drops[i]; d.V += g * dt; d.V *= 1f - 0.35f * dt; Vector3 step = d.V * dt; float l = step.Length();
            if (l > 1e-5f && _w.Ray(d.P, step / l, l + 0.002f, out float t, out Vector3 n)) { Stain(d.P + step / l * t, n, d.S * R(3.2f, 6.5f) * (1f + l * 1.2f), d.V); _drops[i] = _drops[--_nd]; continue; }
            d.P += step; d.Life -= dt; if (d.Life <= 0) _drops[i] = _drops[--_nd];
        }
        for (int i = 0; i < _nf; i++)
        {
            ref var f = ref _frags[i]; if (f.Rest) continue;
            f.V += g * dt; Vector3 step = f.V * dt; float l = step.Length(), rad = f.S * 0.32f;
            if (l > 1e-5f && _w.Ray(f.P, step / l, l + rad, out float t, out Vector3 n))
            {
                f.P += step / l * MathF.Max(0, t - rad); float vn = f.V.Dot(n);
                if (vn < -0.8f) { Stain(f.P - n * rad, n, f.S * R(1.6f, 3f), f.V); if (vn < -2.5f && _r.Next(4) == 0) Sfx.At(Snd.Splat, f.P, -16, R(1.1f, 1.5f)); }
                f.V -= n * vn * 1.22f; f.V *= 0.55f; f.W *= 0.45f;
                if (n.Y > 0.5f && f.V.LengthSquared() < 0.12f) { f.Rest = true; f.P.Y = MathF.Max(f.P.Y, rad); }
            }
            else f.P += step;
            float w = f.W.Length(); if (w > 0.05f) f.B = (new Basis(f.W / w, w * dt) * f.B).Orthonormalized();
        }
        for (int i = 0; i < _nc; i++)
        {
            ref var c = ref _cases[i]; if (c.Rest) continue;
            c.V += g * dt; Vector3 step = c.V * dt; float l = step.Length();
            if (l > 1e-5f && _w.Ray(c.P, step / l, l + 0.006f, out float t, out Vector3 n))
            {
                c.P += step / l * MathF.Max(0, t - 0.006f); float vn = c.V.Dot(n); c.V -= n * vn * R(1.35f, 1.5f); c.V *= 0.72f; c.W = RV(18) * MathF.Min(1, -vn);
                if (c.Bounce++ < 2 && vn < -0.5f) Sfx.At(Snd.CaseTinkle, c.P, -14 - c.Bounce * 3, R(0.9f, 1.15f) * (c.Kind is 5 or 1 or 2 ? 0.75f : 1f));
                if (c.V.LengthSquared() < 0.05f && n.Y > 0.5f) { c.Rest = true; c.P.Y = MathF.Max(c.P.Y, 0.006f); Vector3 ax = c.B.Z.Flat(); if (ax.LengthSquared() > 1e-4f) c.B = PoseSolver.Frame(Vector3.Up, ax.Normalized()); }
            }
            else c.P += step;
            float w = c.W.Length(); if (w > 0.05f) c.B = (new Basis(c.W / w, w * dt) * c.B).Orthonormalized();
        }
    }

    public void Render(float dt)
    {
        var g = new Vector3(0, -9.8f, 0);
        float ft = 0; if (dt > 0) ft = (float)Engine.GetPhysicsInterpolationFraction() / Engine.PhysicsTicksPerSecond;
        for (int i = 0; i < _nd; i++)
        {
            ref var d = ref _drops[i]; float v = d.V.Length(); Vector3 z = v > 0.1f ? d.V / v : Vector3.Up; Basis b = PoseSolver.Frame(z, Vector3.Right); float st = 1f + MathF.Min(3.5f, v * 0.35f);
            _bDrop.Set(i, b.X * d.S, b.Y * d.S * st, b.Z * d.S, d.P + d.V * ft, Colors.White, 0, 0, 0, 0);
        }
        _bDrop.Count = _nd; _bDrop.Push();
        for (int i = 0; i < _nf; i++) { ref var f = ref _frags[i]; _bFrag.Set(i, f.B.X * f.S, f.B.Y * f.S, f.B.Z * f.S, f.P + (f.Rest ? Vector3.Zero : f.V * ft), f.C, f.S * 40, 0, 0, 0); }
        _bFrag.Count = _nf; _bFrag.Push();
        for (int i = _ns - 1; i >= 0; i--)
        {
            ref var s = ref _sparks[i]; s.Life -= dt; if (s.Life <= 0) { _sparks[i] = _sparks[--_ns]; continue; }
            s.V += g * dt * 0.8f; s.V *= 1f - 1.6f * dt; Vector3 np = s.P + s.V * dt; if (np.Y < 0.01f && s.V.Y < 0) { s.V.Y *= -0.4f; np.Y = 0.01f; } s.P = np;
        }
        for (int i = 0; i < _ns; i++)
        {
            ref var s = ref _sparks[i]; float v = MathF.Max(s.V.Length(), 0.01f), k = s.Life / s.Max; Basis b = PoseSolver.Frame(s.V / v, Vector3.Right); bool dark = s.C.R < 0.2f;
            _bSpark.Set(i, b.X * s.S, b.Y * (dark ? s.S : MathF.Max(s.S, v * 0.022f)), b.Z * s.S, s.P, s.C, dark ? 0 : 9f * k, 0, 0, 0);
        }
        _bSpark.Count = _ns; _bSpark.Push();
        for (int i = _nl - 1; i >= 0; i--) { _lines[i].Life -= dt; if (_lines[i].Life <= 0) _lines[i] = _lines[--_nl]; }
        for (int i = 0; i < _nl; i++)
        {
            ref var l = ref _lines[i]; Vector3 d = l.B - l.A; float len = d.Length(); if (len < 0.01f) { _bLine.Set(i, Vector3.Zero, Vector3.Zero, Vector3.Zero, l.A, Colors.Black, 0, 0, 0, 0); continue; }
            Basis b = PoseSolver.Frame(d / len, Vector3.Up); float k = l.Life / 0.045f, seg = len * 0.55f; Vector3 c = l.A + d * (0.25f + 0.45f * (1 - k));
            _bLine.Set(i, b.X * l.W, b.Y * seg, b.Z * l.W, c, new Color(1f, 0.80f, 0.45f), 1.9f * k, 0, 0, 0);
        }
        _bLine.Count = _nl; _bLine.Push();
        for (int i = _np - 1; i >= 0; i--)
        {
            ref var p = ref _puffs[i]; p.Life -= dt; if (p.Life <= 0) { _puffs[i] = _puffs[--_np]; continue; }
            p.V *= MathF.Exp(-2.6f * dt); p.P += p.V * dt; p.Rot += dt * 0.3f;
        }
        for (int i = 0; i < _np; i++)
        {
            ref var p = ref _puffs[i]; float u = 1 - p.Life / p.Max, s = Mathf.Lerp(p.S0, p.S1, 1 - (1 - u) * (1 - u)), a = p.A * (p.Kind > 0.5f ? (1 - u) : MathF.Min(1, u * 8) * (1 - u) * (1 - u));
            _bPuff.Set(i, new Vector3(s, 0, 0), new Vector3(0, s, 0), new Vector3(0, 0, s), p.P, new Color(p.C.R, p.C.G, p.C.B, a), p.Rot, p.Kind, u, i * 0.137f);
        }
        _bPuff.Count = _np; _bPuff.Push();
        Span<int> cn = stackalloc int[7];
        for (int i = 0; i < _nc; i++) { ref var c = ref _cases[i]; var b = _bCase[c.Kind]; if (b == null) continue; b.Set(cn[c.Kind]++, c.B.X, c.B.Y, c.B.Z, c.P, Colors.White, 0, 0, 0, 0); }
        for (int i = 0; i < 7; i++) if (_bCase[i] != null) { _bCase[i].Count = cn[i]; _bCase[i].Push(); }
        if (_stainDirty) { _bStain.Push(); _stainDirty = false; }
        if (_markDirty) { _bMark.Push(); _markDirty = false; }
        for (int i = 0; i < _lights.Count; i++)
        {
            var (l, life, max, e) = _lights[i]; if (!l.Visible) continue;
            life -= dt; if (life <= 0) { l.Visible = false; _lights[i] = (l, 0, max, e); continue; }
            float k = life / max; l.LightEnergy = e * k * k; _lights[i] = (l, life, max, e);
        }
    }

    // ---- shaders -----------------------------------------------------------------------------

    const string StainCode = @"shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, specular_schlick_ggx, shadows_disabled;
uniform sampler3D noise3 : repeat_enable, filter_linear_mipmap;
varying vec4 cd; varying vec3 wp;
void vertex(){ cd = INSTANCE_CUSTOM; wp = (MODEL_MATRIX * vec4(VERTEX,1.0)).xyz; }
void fragment(){
	vec2 q = UV * 2.0 - 1.0; float r = length(q);
	float n = texture(noise3, vec3(q * 0.33, cd.x * 7.0)).r, m = texture(noise3, vec3(q * 1.05, cd.x * 5.0 + 0.3)).g, k = texture(noise3, vec3(q * 0.62, cd.x * 3.0 + 0.6)).a;
	float an = atan(q.y, q.x); float ray = pow(abs(sin(an * 3.0 + cd.x * 21.0) * sin(an * 5.0 + cd.x * 9.0)), 2.0) * 0.30 * (1.0 - cd.z);
	float e = r + (n - 0.5) * 0.85 + (m - 0.5) * 0.34 - ray * smoothstep(0.25, 0.6, r);
	float body = 1.0 - smoothstep(0.56, 0.61, e);
	float sat = smoothstep(0.74, 0.79, m) * (1.0 - smoothstep(0.84, 0.99, r)) * (1.0 - cd.z);
	float a = max(body, sat); if (a < 0.02) discard;
	float th = clamp((0.62 - e) * 2.4, 0.0, 1.0);
	ALBEDO = mix(vec3(0.066,0.0012,0.0016), vec3(0.014,0.0003,0.0004), clamp(th * 1.1 + cd.y * 0.45, 0.0, 1.0));
	vec2 g = vec2(dFdx(th), dFdy(th)); NORMAL = normalize(NORMAL + vec3(-g.x, g.y, 0.0) * 1.6 * (1.0 - smoothstep(0.3, 0.9, th)));
	ROUGHNESS = mix(0.16, 0.035, th); SPECULAR = 0.75; ALPHA = a * mix(0.80, 0.985, clamp(th * 1.4 + cd.y, 0.0, 1.0));
}";

    const string MarkCode = @"shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
uniform sampler3D noise3 : repeat_enable, filter_linear_mipmap;
varying vec4 cd;
void vertex(){ cd = INSTANCE_CUSTOM; }
void fragment(){
	vec2 q = UV * 2.0 - 1.0; float r = length(q); float n = texture(noise3, vec3(q * 0.5, cd.x * 9.0)).r, m = texture(noise3, vec3(q * 1.6, cd.x * 3.0)).g;
	float a; vec3 c; float rough = 0.9;
	if (cd.y < 0.5) {
		float e = r + (n - 0.5) * 0.5 + (m - 0.5) * 0.3;
		float hole = 1.0 - smoothstep(0.20, 0.27, r + (m - 0.5) * 0.12), chip = 1.0 - smoothstep(0.42, 0.56, e), dust = (1.0 - smoothstep(0.3, 1.0, r)) * 0.35 * n;
		c = mix(vec3(0.62,0.63,0.61) * (0.60 + 0.6 * m), vec3(0.004), hole); a = max(max(hole, chip * 0.96), dust); c = mix(vec3(0.045), c, step(dust, max(hole, chip * 0.9)));
	} else if (cd.y < 1.5) {
		float e = r + (n - 0.5) * 0.7; a = (1.0 - smoothstep(0.15, 0.95, e)) * 0.88; c = mix(vec3(0.006), vec3(0.035,0.032,0.030), r);
		float cr = (1.0 - smoothstep(0.10, 0.20, r + (m - 0.5) * 0.14)); c = mix(c, vec3(0.20,0.19,0.18) * m, cr * 0.8);
	} else { float s = abs(q.y + (n - 0.5) * 0.2); a = (1.0 - smoothstep(0.03, 0.09, s)) * (1.0 - smoothstep(0.7, 0.95, abs(q.x))); c = vec3(0.62,0.64,0.64); rough = 0.35; }
	ALBEDO = c; ROUGHNESS = rough; ALPHA = a;
}";

    const string FragCode = @"shader_type spatial;
uniform sampler3D noise3 : repeat_enable, filter_linear_mipmap;
varying vec3 op; varying vec4 ic; varying float seed;
void vertex(){ op = VERTEX; ic = COLOR; seed = INSTANCE_CUSTOM.x; }
void fragment(){ vec4 n = texture(noise3, op * 0.9 + seed); vec3 c = ic.rgb * (0.24 + 0.42 * n.r); c = mix(c, vec3(0.050,0.0012,0.0018), smoothstep(0.35, 0.7, n.g)); ALBEDO = c; ROUGHNESS = 0.10 + 0.22 * n.b; SPECULAR = 0.7; }";

    const string SparkCode = @"shader_type spatial;
render_mode unshaded, shadows_disabled;
varying vec4 ic; varying float e;
void vertex(){ ic = COLOR; e = INSTANCE_CUSTOM.x; }
void fragment(){ ALBEDO = e > 0.01 ? ic.rgb * e : ic.rgb; }";

    const string PuffCode = @"shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
uniform sampler3D noise3 : repeat_enable, filter_linear_mipmap;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
varying vec4 ic; varying vec4 cd;
void vertex(){
	ic = COLOR; cd = INSTANCE_CUSTOM; float s = length(MODEL_MATRIX[0].xyz); float c0 = cos(cd.x), s0 = sin(cd.x);
	vec2 q = mat2(vec2(c0, s0), vec2(-s0, c0)) * VERTEX.xy * s; vec4 c = VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0); c.xy += q;
	POSITION = PROJECTION_MATRIX * c; VERTEX = c.xyz;
	MODELVIEW_MATRIX = mat4(1.0);
}
void fragment(){
	vec2 q = UV * 2.0 - 1.0; float r = length(q);
	float n = texture(noise3, vec3(q * 0.42, cd.w + cd.z * 0.35)).r * 0.6 + texture(noise3, vec3(q * 1.1, cd.w * 3.0 + cd.z * 0.5)).g * 0.4;
	float a = (1.0 - smoothstep(0.35, 1.0, r + (n - 0.5) * 0.7)) * ic.a;
	vec3 c = ic.rgb;
	if (cd.y > 1.5) { a = pow(max(1.0 - r, 0.0), 2.6) * ic.a * 0.85; c *= 3.4; }
	else if (cd.y > 0.5) {
		float f1 = texture(noise3, vec3(q * 0.30, cd.w * 2.0 + cd.z * 0.25)).r, f2 = texture(noise3, vec3(q * 0.85 + f1 * 0.35, cd.w * 5.0 + cd.z * 0.45)).b, f3 = texture(noise3, vec3(q * 2.1, cd.w * 9.0)).r;
		float h = 1.12 - r * 1.05 - cd.z * 0.80 + (f1 - 0.5) * 1.05 + (f2 - 0.5) * 0.75 + (f3 - 0.5) * 0.22;
		a = smoothstep(0.02, 0.26, h) * smoothstep(1.0, 0.80, r) * mix(1.0, 0.55, cd.z);
		c = mix(vec3(0.012, 0.010, 0.010), vec3(0.62, 0.050, 0.006), smoothstep(0.10, 0.36, h));
		c = mix(c, vec3(1.75, 0.36, 0.035), smoothstep(0.30, 0.66, h)); c = mix(c, vec3(3.4, 1.45, 0.34), smoothstep(0.70, 1.15, h));
	}
	float d = texture(depth_tex, SCREEN_UV).r; vec4 vp = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, d, 1.0); float dz = VERTEX.z - vp.z / vp.w;
	a *= smoothstep(0.0, 0.18, dz) * smoothstep(0.12, 0.45, -VERTEX.z);
	ALBEDO = c; ALPHA = a;
}";
}

