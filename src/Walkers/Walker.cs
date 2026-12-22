using System;
using System.Collections.Generic;
using Godot;
using PS = Godot.PhysicsServer3D;
using RS = Godot.RenderingServer;

namespace Nightglass;

public sealed class WalkerSpec
{
    public WalkerType Type; public BodyStyle Style; public float Scale, Condition, Speed, Reach, HitTime, Cooldown, Loss, Bleed, MassK;

    public static readonly WalkerSpec[] All =
    {
        new() { Type = WalkerType.Standard, Style = BodyStyle.Standard, Scale = 1f, Condition = 100, Speed = 1.28f, Reach = 1.36f, HitTime = 0.90f, Cooldown = 2.30f, Loss = 7.92f, Bleed = 0.106f, MassK = 1f },
        new() { Type = WalkerType.Armored, Style = BodyStyle.Armored, Scale = 1f, Condition = 100, Speed = 1.28f, Reach = 1.36f, HitTime = 0.90f, Cooldown = 2.30f, Loss = 7.92f, Bleed = 0.106f, MassK = 1.12f },
        new() { Type = WalkerType.Giant, Style = BodyStyle.Giant, Scale = 2f, Condition = 200, Speed = 1.62f, Reach = 2.00f, HitTime = 1.27f, Cooldown = 3.25f, Loss = 11.20f, Bleed = 0.149f, MassK = 3.1f },
        new() { Type = WalkerType.Runner, Style = BodyStyle.Runner, Scale = 1f, Condition = 100, Speed = 2.56f, Reach = 1.36f, HitTime = 0.74f, Cooldown = 1.89f, Loss = 6.12f, Bleed = 0.082f, MassK = 0.92f },
    };
}

/// <summary>One physical piece of a walker: a whole section, or the far half of a section that was cut in two.</summary>
public sealed class Part
{
    public Walker W; public int S; public bool Split, Gone, OwnShape;
    public Rid Body, Shape; public PhysicsDirectBodyState3D St;
    public ChunkState Dmg; public Rid Inst; public ArrayMesh Mesh; public bool RemapDirty;
    public Vector3 RestC; public float Mass, Radius;
    public Vector3 P0, P1, P; public Quaternion Q0 = Quaternion.Identity, Q1 = Quaternion.Identity; public Basis B = Basis.Identity;
    public Part Up; public Rid Joint; public readonly List<Part> Kids = new();
    public int Island; public float Weak;
    public Vector3 TPos, TPrev; public Quaternion TQ = Quaternion.Identity, TQPrev = Quaternion.Identity;
    public bool Bleeding; public Vector3 WoundRest; public float DripT, BleedRate;

    public ChunkBase Base => W.Model.Chunks[S];
    public int Bone => Split ? Rig.BoneSplit + S : S;
    public Vector3 ToRest(Vector3 w) => (B.Transposed() * (w - P)) / W.Scale + RestC;
    public Vector3 DirToRest(Vector3 d) => B.Transposed() * d;
    public Vector3 ToWorld(Vector3 r) => P + B * ((r - RestC) * W.Scale);
    public ChunkState Damage() => Dmg ??= new ChunkState(Base);
    public float VolumeLeft => Dmg == null ? 1f : Dmg.Volume / (float)Math.Max(1, Base.Volume);
}

public struct PartHit
{
    public Part Part; public float In, Out;
}

public sealed partial class Walker
{
    public readonly WalkerSpec Spec; public readonly BodyModel Model; public readonly int Number; public readonly WalkerManager Mgr;
    public readonly float Scale; public readonly Part[] Main = new Part[Rig.N]; public readonly List<Part> Parts = new();
    public bool Passive;
    readonly Rid _skel, _whole; bool _segmented; readonly Vector4 _look; readonly ShaderMaterial _mat; readonly Random _rng;
    readonly PoseOut _pose = new(); readonly Rid _space, _scenario;
    float _sep0;
    public float TotalMass { get; private set; }

    static readonly Dictionary<(int, int), Rid> ShapeCache = new();

    // half extents of box-shaped sections, radius of capsule-shaped ones
    static readonly Vector3[] BoxHalf = { new(0.140f, 0.092f, 0.092f), new(0.120f, 0.080f, 0.082f), new(0.150f, 0.135f, 0.098f) };
    static readonly float[] CapR = { 0, 0, 0, 0.088f, 0.046f, 0.037f, 0, 0.046f, 0.037f, 0, 0.070f, 0.049f, 0, 0.070f, 0.049f, 0 };

    public Walker(WalkerManager mgr, WalkerSpec spec, int number, Vector3 pos, float yaw, int seed)
    {
        Mgr = mgr; Spec = spec; Number = number; Scale = spec.Scale; Model = BodyModel.Get(spec.Style); Model.Upload();
        _rng = new Random(seed); _mat = BodyMaterials.Get(spec.Style);
        _space = mgr.GetWorld3D().Space; _scenario = mgr.GetWorld3D().Scenario;
        Condition = MaxCondition = spec.Condition;
        _look = new Vector4(R01(), 0.25f + 0.55f * R01(), R01(), R01() * 3f);
        _skel = RS.SkeletonCreate(); RS.SkeletonAllocateData(_skel, Rig.BoneCount);
        _whole = NewInstance(Model.Whole.GetRid());
        for (int s = 0; s < Rig.N; s++) { Main[s] = new Part { W = this, S = s, RestC = Rig.Center[s], Mass = Rig.Mass[s] * spec.MassK }; Parts.Add(Main[s]); }
        InitBrain(pos, yaw);
        for (int s = 0; s < Rig.N; s++)
        {
            var p = Main[s];
            p.P0 = p.P1 = p.P = p.TPos = p.TPrev = _pose.C[s]; p.B = _pose.R[s]; p.Q0 = p.Q1 = p.TQ = p.TQPrev = _pose.R[s].GetRotationQuaternion();
            MakeBody(p, SharedShape(s, (int)(Scale * 10)), Vector3.Zero, Vector3.Zero);
        }
        for (int s = 1; s < Rig.N; s++) Connect(Main[Rig.Parent[s]], Main[s]);
        for (int i = 0; i < Rig.N; i++) for (int j = 0; j < Rig.N; j++) if (i != j) PS.BodyAddCollisionException(Main[i].Body, Main[j].Body);
        RecountMass();
    }

    float R01() => (float)_rng.NextDouble();
    float RR(float a, float b) => a + (b - a) * (float)_rng.NextDouble();

    Rid NewInstance(Rid mesh)
    {
        var i = RS.InstanceCreate2(mesh, _scenario);
        RS.InstanceAttachSkeleton(i, _skel);
        RS.InstanceGeometrySetMaterialOverride(i, _mat.GetRid());
        RS.InstanceGeometrySetShaderParameter(i, "look", _look);
        RS.InstanceSetCustomAabb(i, new Aabb(Vector3.One * -2.2f * Scale, Vector3.One * 4.4f * Scale));
        return i;
    }

    // ---- physics bodies ----------------------------------------------------------------------

    static Rid SharedShape(int s, int key)
    {
        if (ShapeCache.TryGetValue((s, key), out var r)) return r;
        return ShapeCache[(s, key)] = BuildShape(s, key / 10f, 1f);
    }

    public static void FreeShapes() { foreach (var r in ShapeCache.Values) PS.FreeRid(r); ShapeCache.Clear(); }

    static float CapsuleLen(int s) => s switch { 3 => 0.27f, 4 or 7 => Rig.UArmLen + 0.03f, 5 or 8 => Rig.FArmLen + 0.02f, 10 or 13 => Rig.ThighLen + 0.03f, _ => Rig.ShinLen };

    static Rid BuildShape(int s, float scale, float frac)
    {
        if (CapR[s] > 0)
        {
            var c = PS.CapsuleShapeCreate();
            float r = CapR[s], h = MathF.Max(CapsuleLen(s) * frac, r * 2.05f);
            PS.ShapeSetData(c, new Godot.Collections.Dictionary { { "radius", r * scale }, { "height", h * scale } });
            return c;
        }
        var b = PS.BoxShapeCreate();
        Vector3 half = s <= 2 ? BoxHalf[s] : s is 6 or 9 ? new Vector3(0.020f, 0.080f, 0.040f) : new Vector3(0.045f, 0.120f, 0.036f);
        half.Y = MathF.Max(half.Y * frac, 0.03f);
        PS.ShapeSetData(b, half * scale);
        return b;
    }

    /// <summary>Local shape orientation: shape Y runs along the section axis.</summary>
    static Basis ShapeBasis(int s)
    {
        if (s <= 3) return Basis.Identity;
        Vector3 a = Rig.Axis[s];
        if (s is 12 or 15) return PoseSolver.Frame(a, Vector3.Up);
        return PoseSolver.Frame(a, Vector3.Back);
    }

    void MakeBody(Part p, Rid shape, Vector3 v, Vector3 w)
    {
        var b = PS.BodyCreate();
        p.Body = b; p.Shape = shape;
        PS.BodySetMode(b, PS.BodyMode.Rigid);
        Vector3 off = p.S == 3 && !p.Split ? new Vector3(0, 0.012f, 0) * Scale : Vector3.Zero;
        PS.BodyAddShape(b, shape, new Transform3D(ShapeBasis(p.S), off));
        PS.BodySetCollisionLayer(b, p.Island == 0 ? Layers.Walker : Layers.Debris);
        PS.BodySetCollisionMask(b, Layers.World | Layers.Walker | Layers.Debris);
        PS.BodySetParam(b, PS.BodyParameter.Mass, p.Mass);
        float len = (p.S <= 3 ? 0.26f : p.S is 6 or 9 or 12 or 15 ? 0.20f : 0.36f) * Scale, rad = (p.S <= 3 ? 0.13f : 0.06f) * Scale;
        float il = p.Mass * (len * len / 12f + rad * rad * 0.35f) * 1.5f, ia = p.Mass * rad * rad * 1.1f;
        PS.BodySetParam(b, PS.BodyParameter.Inertia, new Vector3(MathF.Max(il, ia), MathF.Max(il, ia), MathF.Max(il, ia)));
        PS.BodySetParam(b, PS.BodyParameter.CenterOfMass, Vector3.Zero);
        PS.BodySetParam(b, PS.BodyParameter.Friction, p.S is 12 or 15 ? 0.9f : 0.75f);
        PS.BodySetParam(b, PS.BodyParameter.Bounce, 0.02f);
        PS.BodySetParam(b, PS.BodyParameter.LinearDamp, 0.05f);
        PS.BodySetParam(b, PS.BodyParameter.AngularDamp, 0.9f);
        PS.BodySetState(b, PS.BodyState.Transform, new Transform3D(new Basis(p.Q1), p.P1));
        PS.BodySetSpace(b, _space);
        p.St = PS.BodyGetDirectState(b);
        p.St.LinearVelocity = v; p.St.AngularVelocity = w;
        p.Radius = (p.S <= 2 ? 0.26f : p.S == 3 ? 0.22f : p.S is 10 or 13 or 11 or 14 ? 0.31f : 0.21f) * Scale;
    }

    void Connect(Part a, Part b)
    {
        b.Up = a; a.Kids.Add(b);
        Vector3 jr = b.Split ? b.RestC : Rig.Joint[b.S];
        int s = b.S; bool right = !Rig.IsLeft(s);
        var j = PS.JointCreate(); b.Joint = j;
        Vector3 la = (jr - a.RestC) * Scale, lb = (jr - b.RestC) * Scale;
        if (s is 5 or 8 or 11 or 14)
        {
            // elbow / knee: hinge about the frame's Z axis
            Vector3 ax = s is 11 or 14 ? Vector3.Left : (right ? Rig.ArmBack : new Vector3(Rig.ArmBack.X, -Rig.ArmBack.Y, 0));
            Basis f = PoseSolver.Frame(Rig.Axis[s], ax);          // y = limb axis, z ~ hinge axis
            f = new Basis(f.X, f.Y, f.Z);
            PS.JointMakeHinge(j, a.Body, new Transform3D(f, la), b.Body, new Transform3D(f, lb));
            PS.HingeJointSetFlag(j, PS.HingeJointFlag.UseLimit, true);
            PS.HingeJointSetParam(j, PS.HingeJointParam.LimitLower, HingeLo);
            PS.HingeJointSetParam(j, PS.HingeJointParam.LimitUpper, HingeHi);
        }
        else
        {
            var (swing, twist) = s switch { 1 => (0.62f, 0.5f), 2 => (0.62f, 0.5f), 3 => (0.95f, 0.9f), 4 or 7 => (2.25f, 1.5f), 6 or 9 => (1.1f, 1.2f), 10 or 13 => (1.45f, 0.7f), _ => (0.75f, 0.5f) };
            Vector3 ax = Rig.Axis[s];
            Vector3 centre = s is 10 or 13 ? new Vector3(ax.X, ax.Y, -0.75f).Normalized() : ax;
            if (s is 1) { ax = Vector3.Up; centre = new Vector3(0, 1, -0.2f).Normalized(); }
            Basis fa = FrameX(centre), fb = FrameX(ax);
            PS.JointMakeConeTwist(j, a.Body, new Transform3D(fa, la), b.Body, new Transform3D(fb, lb));
            PS.ConeTwistJointSetParam(j, PS.ConeTwistJointParam.SwingSpan, swing);
            PS.ConeTwistJointSetParam(j, PS.ConeTwistJointParam.TwistSpan, twist);
        }
        PS.JointDisableCollisionsBetweenBodies(j, true);
    }

    public static float HingeLo = -2.45f, HingeHi = 0.06f;

    static Basis FrameX(Vector3 x)
    {
        x = x.Normalized();
        Vector3 z = x.Cross(Vector3.Right); if (z.LengthSquared() < 0.05f) z = x.Cross(Vector3.Back);
        z = z.Normalized();
        return new Basis(x, z.Cross(x), z);
    }

    void Unjoint(Part p)
    {
        if (p.Joint.IsValid) { PS.FreeRid(p.Joint); p.Joint = default; }
        p.Up?.Kids.Remove(p); p.Up = null;
    }

    public void ReadBodies()
    {
        foreach (var p in Parts)
        {
            if (p.Gone) continue;
            p.P0 = p.P1; p.Q0 = p.Q1;
            if (p.St.Sleeping) continue;
            var t = p.St.Transform;
            p.P1 = t.Origin; p.Q1 = t.Basis.GetRotationQuaternion();
        }
    }

    // ---- separation --------------------------------------------------------------------------

    /// <summary>Break a section off at its proximal joint.</summary>
    public void SeverJoint(Part c, Vector3 push)
    {
        var a = c.Up; if (a == null || c.Gone) return;
        Unjoint(c);
        Vector3 j = Rig.Joint[c.S], n = Rig.Axis[c.S];
        float lim = c.S switch { 1 or 2 => 0f, 3 => 0.10f, 4 or 7 => 0.105f, 10 or 13 => 0.13f, _ => 0f };
        if (c.S == 1) n = Vector3.Up;
        c.Damage().Carve(new PlaneCarve { O = j + n * 0.012f, N = -n, Rough = 0.012f, Seed = R01() * 9 });
        a.Damage().Carve(new PlaneCarve { O = j - n * 0.004f, N = n, Rough = 0.012f, Seed = R01() * 9, Limit = lim });
        a.RemapDirty = c.RemapDirty = true;
        a.Dmg.MeshDirty = c.Dmg.MeshDirty = true;
        AfterSeparation(c, a, a.ToWorld(j), push);
    }

    /// <summary>Cut a section in two partway along its length.</summary>
    public void CutSection(Part p, float axial, Vector3 push)
    {
        if (p.Gone) return;
        var b = p.Base; Vector3 o = b.AxO + b.Ax * axial, wo = p.ToWorld(CentreAt(p, axial));
        var distal = new List<Part>();
        foreach (var k in p.Kids) if ((Rig.Joint[k.S] - b.AxO).Dot(b.Ax) > axial) distal.Add(k);
        if (p.Split || Parts.Exists(x => x.S == p.S && x.Split))
        {
            // already in two pieces: whatever lies beyond the new cut comes loose
            foreach (var k in distal) SeverJoint(k, push);
            p.Damage().Carve(new PlaneCarve { O = o, N = b.Ax, Rough = 0.010f, Seed = R01() * 9 });
            p.Dmg.MeshDirty = true;
            Fx.Fragments(wo, push, 5, 0.035f * Scale, this);
            if (p.VolumeLeft < 0.10f) DestroyPart(p, push);
            return;
        }
        var q = new Part { W = this, S = p.S, Split = true, Dmg = new ChunkState(p.Damage()), P0 = p.P0, P1 = p.P1, P = p.P, Q0 = p.Q0, Q1 = p.Q1, B = p.B, Island = 1 };
        p.Dmg.Carve(new PlaneCarve { O = o, N = b.Ax, Rough = 0.012f, Seed = R01() * 9 });
        q.Dmg.Carve(new PlaneCarve { O = o + b.Ax * 0.004f, N = -b.Ax, Rough = 0.012f, Seed = R01() * 9 });
        p.Dmg.MeshDirty = q.Dmg.MeshDirty = true; p.RemapDirty = q.RemapDirty = true;
        int total = Math.Max(1, p.Dmg.Volume + q.Dmg.Volume);
        float fq = Math.Clamp(q.Dmg.Volume / (float)total, 0.05f, 0.95f);
        Vector3 v = p.St.LinearVelocity, w = p.St.AngularVelocity;
        float m = p.Mass;
        ChunkCentre(p.Dmg, out Vector3 cp); ChunkCentre(q.Dmg, out Vector3 cq);
        if (cq == Vector3.Zero || q.Dmg.Volume < b.Volume * 0.05f)
        {
            // nothing but scraps beyond the cut: whatever hangs from it comes loose on its own
            Fx.Fragments(wo, push, 6, 0.035f * Scale, this); StartBleeding(p, o, 1.2f);
            foreach (var k in distal) SeverJoint(k, push);
            if (p.VolumeLeft < 0.05f) DestroyPart(p, push);
            return;
        }
        {
            q.Mass = MathF.Max(m * fq, 0.25f * Spec.MassK); q.RestC = cq;
            q.P0 = q.P1 = q.P = p.ToWorld(cq); q.Q0 = q.Q1 = p.Q1;
            Parts.Add(q);
            q.OwnShape = true; MakeBody(q, BuildShape(p.S, Scale, fq), v + w.Cross(q.P1 - p.P1), w);
            foreach (var x in Parts) if (x != q && !x.Gone) { PS.BodyAddCollisionException(q.Body, x.Body); PS.BodyAddCollisionException(x.Body, q.Body); }
            foreach (var k in distal) { Unjoint(k); Connect(q, k); k.RemapDirty = true; }
        }
        if (cp != Vector3.Zero && p.VolumeLeft > 0.04f) Resize(p, cp, 1f - fq, MathF.Max(m * (1f - fq), 0.3f * Spec.MassK));
        q.Inst = default;
        AfterSeparation(q, p, wo, push);
        if (p.VolumeLeft < 0.05f) DestroyPart(p, push);
    }

    static void ChunkCentre(ChunkState st, out Vector3 c)
    {
        var b = st.B; double x = 0, y = 0, z = 0; int n = 0;
        for (int i = 0; i < b.Count; i += 3)
        {
            if (!st.IsSolid(i)) continue;
            int kz = i / b.Nxy, ky = (i - kz * b.Nxy) / b.Nx, kx = i - kz * b.Nxy - ky * b.Nx;
            x += kx; y += ky; z += kz; n++;
        }
        c = n == 0 ? Vector3.Zero : b.Origin + new Vector3((float)(x / n), (float)(y / n), (float)(z / n)) * b.H;
    }

    /// <summary>Shrink a body to the material that is left while keeping it exactly where it is.</summary>
    void Resize(Part p, Vector3 centre, float frac, float mass)
    {
        Vector3 v = p.St.LinearVelocity, w = p.St.AngularVelocity;
        Vector3 np = p.P1 + new Basis(p.Q1) * ((centre - p.RestC) * Scale);
        var up = p.Up; var kids = new List<Part>(p.Kids);
        if (p.Joint.IsValid) { PS.FreeRid(p.Joint); p.Joint = default; }
        foreach (var k in kids) if (k.Joint.IsValid) { PS.FreeRid(k.Joint); k.Joint = default; }
        PS.FreeRid(p.Body); if (p.OwnShape) PS.FreeRid(p.Shape); p.OwnShape = true;
        p.P0 = p.P1 = p.P = np; p.RestC = centre; p.Mass = mass;
        MakeBody(p, BuildShape(p.S, Scale, Math.Clamp(frac, 0.15f, 1f)), v, w);
        foreach (var x in Parts) if (x != p && !x.Gone && x.Body.IsValid) { PS.BodyAddCollisionException(p.Body, x.Body); PS.BodyAddCollisionException(x.Body, p.Body); }
        if (up != null) { up.Kids.Remove(p); Connect(up, p); }
        foreach (var k in kids) { p.Kids.Remove(k); Connect(p, k); }
        p.TPos = p.TPrev = np;
    }

    static Vector3 CentreAt(Part p, float axial)
    {
        var b = p.Base; Vector3 o = b.AxO + b.Ax * axial;
        if (p.S <= 3) return o;
        Vector3 j = Rig.Joint[p.S];
        return j + Rig.Axis[p.S] * (o - j).Dot(Rig.Axis[p.S]);
    }

    public void DestroyPart(Part p, Vector3 push)
    {
        if (p.Gone) return;
        foreach (var k in p.Kids.ToArray()) SeverJoint(k, push);
        if (p.Up != null)
        {
            var a = p.Up; Vector3 j = Rig.Joint[p.S], n = p.S == 1 ? Vector3.Up : Rig.Axis[p.S];
            float lim = p.S switch { 1 or 2 => 0f, 3 => 0.10f, 4 or 7 => 0.105f, 10 or 13 => 0.13f, _ => 0f };
            a.Damage().Carve(new PlaneCarve { O = j - n * 0.004f, N = n, Rough = 0.014f, Seed = R01() * 9, Limit = lim });
            a.RemapDirty = true; a.Dmg.MeshDirty = true;
        }
        Unjoint(p);
        p.Gone = true;
        Fx.Fragments(p.P1, push, 12, 0.045f * Scale, this);
        Fx.BloodBurst(p.P1, push, 26, 3.2f, 0.9f);
        PS.FreeRid(p.Body); if (p.OwnShape) PS.FreeRid(p.Shape); p.OwnShape = false; p.Body = default; p.St = null;
        if (p.Inst.IsValid) { RS.FreeRid(p.Inst); p.Inst = default; }
        Segment();
        Separations++;
        Regroup();
    }

    void AfterSeparation(Part piece, Part stump, Vector3 at, Vector3 push)
    {
        Separations++;
        Segment();
        Regroup();
        Fx.BloodBurst(at, push + Vector3.Up * 0.5f, 34, 3.0f, 0.8f);
        Fx.Fragments(at, push, 5, 0.030f * Scale, this);
        Sfx.At(Snd.Tear, at, 0, RR(0.9f, 1.1f));
        StartBleeding(stump, stump.ToRest(at), 1.6f); StartBleeding(piece, piece.ToRest(at), 0.7f);
        if (!piece.Gone && piece.Island != 0)
        {
            foreach (var x in Parts) if (!x.Gone && x.Island == piece.Island) x.St.LinearVelocity += push.LimitLength(6f) * RR(0.5f, 1f) + new Vector3(RR(-.6f, .6f), RR(0.2f, 1.2f), RR(-.6f, .6f));
            piece.St.AngularVelocity += new Vector3(RR(-6, 6), RR(-6, 6), RR(-6, 6));
        }
        OnSeparated(piece, stump);
    }

    /// <summary>Recompute which pieces are still connected to the chest.</summary>
    void Regroup()
    {
        foreach (var p in Parts) p.Island = -1;
        int id = 0;
        var root = !Main[2].Gone ? Main[2] : null;
        if (root == null) { float best = -1; foreach (var p in Parts) if (!p.Gone && p.Mass > best) { best = p.Mass; root = p; } }
        if (root != null) Flood(root, 0);
        foreach (var p in Parts) if (!p.Gone && p.Island < 0) Flood(p, ++id);
        void Flood(Part p, int i)
        {
            if (p.Island >= 0 || p.Gone) return;
            p.Island = i;
            PS.BodySetCollisionLayer(p.Body, i == 0 ? Layers.Walker : Layers.Debris);
            if (p.Up != null) Flood(p.Up, i);
            foreach (var k in p.Kids) Flood(k, i);
        }
        RecountMass();
    }

    void RecountMass() { TotalMass = 0; foreach (var p in Parts) if (!p.Gone && p.Island == 0) TotalMass += p.Mass; TotalMass = MathF.Max(TotalMass, 1f); }

    public int BodiesLeft { get { int n = 0; foreach (var p in Main) if (!p.Gone && p.Island == 0) n++; return n; } }

    // ---- rendering ---------------------------------------------------------------------------

    void Segment()
    {
        if (_segmented) return;
        _segmented = true;
        RS.InstanceSetVisible(_whole, false);
        foreach (var p in Parts) if (!p.Gone && !p.Inst.IsValid) p.Inst = NewInstance(Model.Meshes[p.S].GetRid());
    }

    public void CollectDirty(List<Part> dirty)
    {
        foreach (var p in Parts)
        {
            if (p.Gone) continue;
            if (p.Dmg != null && (p.Dmg.MeshDirty || p.RemapDirty)) { if (!_segmented) Segment(); dirty.Add(p); p.Dmg.MeshDirty = false; p.RemapDirty = false; }
        }
    }

    public MeshData BuildPart(Part p)
    {
        var md = Mesher.Build(p.Base, p.Dmg);
        Span<int> map = stackalloc int[Rig.BoneSplit];
        for (int i = 0; i < map.Length; i++) map[i] = i < Rig.N ? -1 : i;
        map[p.S] = p.Bone;
        if (p.Up != null) map[p.Up.S] = p.Up.Bone;
        foreach (var k in p.Kids) map[k.S] = k.Bone;
        Mesher.Remap(md, p.S, map);
        return md;
    }

    public void Upload(Part p, MeshData md)
    {
        if (p.Gone) return;
        p.Mesh = md.ToMesh(p.Mesh);
        if (!p.Inst.IsValid) p.Inst = NewInstance(p.Mesh.GetRid());
        else RS.InstanceSetBase(p.Inst, p.Mesh.GetRid());
        RS.InstanceAttachSkeleton(p.Inst, _skel);
        RS.InstanceSetCustomAabb(p.Inst, new Aabb(Vector3.One * -6f * Scale, Vector3.One * 12f * Scale));
    }

    public void Render(float alpha)
    {
        foreach (var p in Parts)
        {
            if (p.Gone) continue;
            p.P = p.P0.Lerp(p.P1, alpha);
            var q = p.Q0.Dot(p.Q1) < 0 ? new Quaternion(-p.Q1.X, -p.Q1.Y, -p.Q1.Z, -p.Q1.W) : p.Q1;
            var r = new Quaternion(p.Q0.X + (q.X - p.Q0.X) * alpha, p.Q0.Y + (q.Y - p.Q0.Y) * alpha, p.Q0.Z + (q.Z - p.Q0.Z) * alpha, p.Q0.W + (q.W - p.Q0.W) * alpha);
            p.B = new Basis(r.Normalized());
        }
        Vector3 org = Main[2].Gone ? (Main[0].Gone ? Parts[0].P1 : Main[0].P) : Main[2].P;
        foreach (var p in Parts)
        {
            if (p.Gone) continue;
            var t = new Transform3D(p.B.Scaled2(Scale), p.P - org - p.B * (p.RestC * Scale));
            RS.SkeletonBoneSetTransform(_skel, p.Bone, t);
            if (p.S is 6 or 9 && !p.Split)
            {
                bool right = p.S == 9;
                PoseSolver.Fingers(right, right ? CurlR : CurlL, out var fa, out var fb, out var th);
                int k = Rig.BoneFing + (right ? 3 : 0);
                RS.SkeletonBoneSetTransform(_skel, k, t * fa); RS.SkeletonBoneSetTransform(_skel, k + 1, t * fb); RS.SkeletonBoneSetTransform(_skel, k + 2, t * th);
            }
        }
        var x = new Transform3D(Basis.Identity, org);
        if (!_segmented) RS.InstanceSetTransform(_whole, x);
        else foreach (var p in Parts) if (p.Inst.IsValid) RS.InstanceSetTransform(p.Inst, x);
    }

    // ---- queries -----------------------------------------------------------------------------

    [ThreadStatic] static List<(float, float)> _iv;

    /// <summary>All solid stretches of this walker along a world ray, including its detached pieces.</summary>
    public void Ray(Vector3 o, Vector3 d, float max, List<PartHit> hits)
    {
        _iv ??= new();
        foreach (var p in Parts)
        {
            if (p.Gone) continue;
            Vector3 oc = p.P - o; float t = oc.Dot(d);
            float rr = p.Radius * 1.25f + (p.Split ? 0.1f * Scale : 0);
            if (t < -rr || t > max + rr || (oc - d * t).LengthSquared() > rr * rr) continue;
            _iv.Clear();
            ChunkState.March(p.Base, p.Dmg, p.ToRest(o), p.DirToRest(d), 0, max / Scale, _iv);
            foreach (var (a, b) in _iv) if (b - a > 0.002f) hits.Add(new PartHit { Part = p, In = a * Scale, Out = b * Scale });
        }
    }

    public Vector3 ChestPos => Main[2].Gone ? Parts[0].P1 : Main[2].P1;
    public Vector3 HeadPos => Main[3].Gone ? ChestPos + Vector3.Up * 0.35f * Scale : Main[3].P1;

    public void Free()
    {
        foreach (var p in Parts)
        {
            if (p.Joint.IsValid) PS.FreeRid(p.Joint);
        }
        foreach (var p in Parts)
        {
            if (p.Body.IsValid) PS.FreeRid(p.Body);
            if (p.OwnShape) PS.FreeRid(p.Shape);
            if (p.Inst.IsValid) RS.FreeRid(p.Inst);
        }
        Parts.Clear();
        RS.FreeRid(_whole); RS.FreeRid(_skel);
    }
}

public static class MathExt
{
    public static Basis Scaled2(this Basis b, float s) => new(b.X * s, b.Y * s, b.Z * s);
    public static Vector3 Flat(this Vector3 v) => new(v.X, 0, v.Z);
    public static float Smooth(float t) { t = Math.Clamp(t, 0f, 1f); return t * t * (3 - 2 * t); }
    public static float Damp(float a, float b, float k, float dt) => b + (a - b) * MathF.Exp(-k * dt);
    public static Vector3 Damp(Vector3 a, Vector3 b, float k, float dt) => b + (a - b) * MathF.Exp(-k * dt);
    public static float AngleDiff(float a, float b) { float d = (b - a) % MathF.Tau; if (d > MathF.PI) d -= MathF.Tau; if (d < -MathF.PI) d += MathF.Tau; return d; }
}



