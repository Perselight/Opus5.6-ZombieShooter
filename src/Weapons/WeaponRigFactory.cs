using System;
using System.Collections.Generic;
using Godot;

namespace Nightglass;

/// <summary>Easing, hand frames and keyed blends shared by the weapon rigs.</summary>
internal static class RigMath
{
    public static float L(float t, float a, float b) => Mathf.Clamp((t - a) / (b - a), 0f, 1f);
    public static float S(float t, float a, float b) { float x = L(t, a, b); return x * x * (3f - 2f * x); }
    public static float EaseIn(float t, float a, float b) { float x = L(t, a, b); return x * x; }
    public static float EaseOut(float t, float a, float b) { float x = 1f - L(t, a, b); return 1f - x * x; }
    /// <summary>Rises over a..b, holds, falls over c..d.</summary>
    public static float Hump(float t, float a, float b, float c, float d) => S(t, a, b) * (1f - S(t, c, d));

    public static Transform3D TR(float x, float y, float z, float pitch = 0, float yaw = 0, float roll = 0) =>
        new(Basis.FromEuler(new Vector3(Mathf.DegToRad(pitch), Mathf.DegToRad(yaw), Mathf.DegToRad(roll))), new Vector3(x, y, z));

    /// <summary>Hand frame from the palm position, the direction of the extended fingers and the direction out of the back of the hand.</summary>
    public static Transform3D Hand(Vector3 palm, Vector3 fingers, Vector3 back)
    {
        Vector3 z = -fingers.Normalized();
        Vector3 y = (back - z * back.Dot(z)).Normalized();
        return new Transform3D(new Basis(y.Cross(z), y, z), palm);
    }

    public static Transform3D Mix(in Transform3D a, in Transform3D b, float w)
    {
        if (w <= 0f) return a;
        if (w >= 1f) return b;
        return new Transform3D(new Basis(a.Basis.GetRotationQuaternion().Slerp(b.Basis.GetRotationQuaternion(), w)), a.Origin.Lerp(b.Origin, w));
    }

    public readonly struct PoseKey
    {
        public readonly float T, Curl;
        public readonly Transform3D X;
        public PoseKey(float t, in Transform3D x, float curl = 0.7f) { T = t; X = x; Curl = curl; }
    }

    /// <summary>Smooth blend through time-ordered targets. Targets may themselves move: two equal neighbours simply track the part.</summary>
    public static Transform3D Track(float t, ReadOnlySpan<PoseKey> k, out float curl)
    {
        if (t <= k[0].T) { curl = k[0].Curl; return k[0].X; }
        for (int i = 0; i + 1 < k.Length; i++)
            if (t < k[i + 1].T)
            {
                float w = S(t, k[i].T, k[i + 1].T);
                curl = Mathf.Lerp(k[i].Curl, k[i + 1].Curl, w);
                return Mix(k[i].X, k[i + 1].X, w);
            }
        curl = k[^1].Curl;
        return k[^1].X;
    }

    public static Transform3D Track(float t, ReadOnlySpan<PoseKey> k) => Track(t, k, out _);

    /// <summary>Slide / bolt travel after a shot: 0 closed, 1 fully back. Quick back, slightly slower forward.</summary>
    public static float Cycle(in WeaponAnim a, float seconds = 0.09f)
    {
        float T = Mathf.Min(seconds, a.ShotInterval > 0 ? a.ShotInterval * 0.92f : seconds);
        float u = a.SinceShot / T;
        if (u < 0f || u >= 1f) return 0f;
        if (u < 0.34f) { float x = 1f - u / 0.34f; return 1f - x * x; }
        { float x = (u - 0.34f) / 0.66f; return 1f - x * x * (1.6f - 0.6f * x); }
    }
}

/// <summary>Common construction helpers for all rigs.</summary>
public abstract partial class BuiltRig : WeaponRig
{
    static readonly Dictionary<string, Mesh> Meshes = new();

    internal static Mesh Cached(string key, Action<MeshKit> build)
    {
        if (Meshes.TryGetValue(key, out var m)) return m;
        var k = new MeshKit();
        build(k);
        return Meshes[key] = k.Build();
    }

    protected static MeshInstance3D Part(Node parent, string name, Mesh mesh, Vector3 at = default, bool shadow = true)
    {
        var n = new MeshInstance3D
        {
            Name = name, Mesh = mesh, Position = at,
            CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        };
        parent.AddChild(n);
        return n;
    }

    protected static MultiMeshInstance3D Multi(Node parent, string name, Mesh mesh, int count)
    {
        var n = new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = count },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        parent.AddChild(n);
        return n;
    }

    protected static Vector2[] P(params float[] v)
    {
        var o = new Vector2[v.Length / 2];
        for (int i = 0; i < o.Length; i++) o[i] = new Vector2(v[i * 2], v[i * 2 + 1]);
        return o;
    }

    /// <summary>Frame along a raked grip: +Z runs down the grip, +Y points to the back strap.</summary>
    protected static Transform3D GripFrame(float rakeDeg, float y = 0, float z = 0)
    {
        float s = Mathf.Sin(Mathf.DegToRad(rakeDeg)), c = Mathf.Cos(Mathf.DegToRad(rakeDeg));
        return new Transform3D(new Basis(Vector3.Right, new Vector3(0, s, c), new Vector3(0, -c, s)), new Vector3(0, y, z));
    }

    /// <summary>Right palm on the right rear quarter of a pistol grip of the given half width.</summary>
    protected static Transform3D RightGrip(float halfWidth, float rakeDeg, float y = 0.002f, float z = 0.010f)
    {
        float s = Mathf.Sin(Mathf.DegToRad(rakeDeg));
        return RigMath.Hand(new Vector3(halfWidth, y, z), new Vector3(0.10f, -s * 0.60f, -0.97f), new Vector3(0.97f, 0.06f, 0.16f));
    }

    /// <summary>Left palm closing over the right-hand fingers of a two-handed pistol hold.</summary>
    protected static Transform3D LeftSupport(float halfWidth, float y = -0.012f, float z = -0.014f) =>
        RigMath.Hand(new Vector3(-halfWidth - 0.014f, y, z), new Vector3(0.40f, -0.12f, -0.90f), new Vector3(-0.88f, -0.30f, -0.10f));

    /// <summary>Bent trigger blade hanging from its pivot at the local origin.</summary>
    protected static void TriggerBlade(MeshKit k, float len, float w)
    {
        k.Extrude(MeshKit.Plane.Side, MeshKit.Spline(P(-0.0045f, 0.003f, 0.0025f, 0.003f, 0.003f, -len * 0.35f, 0.0005f, -len * 0.7f, -0.0045f, -len,
            -0.0065f, -len * 0.97f, -0.0035f, -len * 0.7f, -0.0018f, -len * 0.38f), 4, true), -w * 0.5f, w * 0.5f, w * 0.22f, 2, 0.0008f);
    }
}

/// <summary>Cartridge geometry for magazines, belts, cylinders and ejected cases.</summary>
internal static class Cartridge
{
    public readonly record struct Spec(float Len, float R, float Rim, float Neck, float Sh0, float Sh1, float Bullet, float BulletR, bool Blunt);

    public static Spec Of(WeaponId id) => id switch
    {
        WeaponId.Magnum500 => new(0.0413f, 0.0066f, 0.0070f, 0.0066f, 0, 0, 0.0115f, 0.00635f, true),
        WeaponId.Magnum5000 => new(0.0480f, 0.0077f, 0.0083f, 0.0077f, 0, 0, 0.0135f, 0.0074f, true),
        WeaponId.Ak47 => new(0.0387f, 0.00568f, 0.00568f, 0.0043f, 0.0302f, 0.0335f, 0.0172f, 0.00395f, false),
        WeaponId.Ak50 => new(0.0600f, 0.0095f, 0.0095f, 0.0072f, 0.0470f, 0.0525f, 0.0260f, 0.0066f, false),
        WeaponId.M249 => new(0.0447f, 0.0048f, 0.0048f, 0.0032f, 0.0365f, 0.0395f, 0.0128f, 0.00285f, false),
        _ => new(0.0192f, 0.00492f, 0.0050f, 0.00485f, 0, 0, 0.0104f, 0.00451f, true),
    };

    static Vector2 V(float a, float b) => new(a, b);

    /// <summary>Empty case, head at z = head, mouth towards -Z.</summary>
    public static void Case(MeshKit k, in Spec s, float head, bool open, int seg = 20)
    {
        float m = head - s.Len, wall = 0.00035f, g = s.R - 0.0009f;
        k.Mat(WeaponMat.Brass);
        var p = new List<Vector2> { V(m, s.Neck - wall), V(m, s.Neck) };
        if (s.Sh1 > 0) { p.Add(V(head - s.Sh1, s.Neck)); p.Add(V(head - s.Sh0, s.R)); }
        p.Add(V(head - 0.0034f, s.R)); p.Add(V(head - 0.0028f, g)); p.Add(V(head - 0.0018f, g));
        p.Add(V(head - 0.0013f, s.Rim)); p.Add(V(head, s.Rim)); p.Add(V(head, 0));
        k.Lathe(p, 0, 0, seg, 0.0002f, false, 24f);
        if (open) k.Bore(m, s.Len * 0.8f, s.Neck - wall, 0, 0, seg);
        k.Mat(WeaponMat.Copper).Cyl(head - 0.0005f, head + 0.00018f, s.R * 0.44f, 0, 0, 14, 0.0001f);
    }

    /// <summary>Loaded cartridge, head at z = 0, bullet towards -Z.</summary>
    public static void Round(MeshKit k, in Spec s, int seg = 20)
    {
        Case(k, s, 0, false, seg);
        float m = -s.Len, b = s.Bullet, r = s.BulletR;
        k.Mat(WeaponMat.Copper);
        var p = s.Blunt
            ? new[] { V(m - b, 0), V(m - b, r * 0.42f), V(m - b * 0.93f, r * 0.60f), V(m - b * 0.7f, r * 0.83f), V(m - b * 0.42f, r * 0.97f), V(m - b * 0.2f, r), V(m, r) }
            : new[] { V(m - b, 0), V(m - b, r * 0.16f), V(m - b * 0.8f, r * 0.48f), V(m - b * 0.58f, r * 0.74f), V(m - b * 0.34f, r * 0.93f), V(m - b * 0.12f, r), V(m, r) };
        k.Lathe(p, 0, 0, seg, 0.0002f, false, 50f);
    }
}

public static class WeaponRigFactory
{
    /// <summary>Builds the node tree of a weapon. Meshes and materials are cached, so repeated calls are cheap.</summary>
    public static WeaponRig Create(WeaponId id) => id switch
    {
        WeaponId.Magnum500 => new RevolverRig(false),
        WeaponId.Magnum5000 => new RevolverRig(true),
        WeaponId.Knife => new KnifeRig(),
        WeaponId.Ak47 => new AkRig(false),
        WeaponId.Ak50 => new AkRig(true),
        WeaponId.M249 => new M249Rig(),
        _ => new Pistol9Rig(),
    };

    /// <summary>Spent brass case, long axis = -Z (mouth), centred on the origin.</summary>
    public static Mesh CaseMesh(WeaponId id)
    {
        var s = Cartridge.Of(id);
        return BuiltRig.Cached("case." + id, k => Cartridge.Case(k, s, s.Len * 0.5f, true, 18));
    }

    static readonly (float, Snd)[] None = Array.Empty<(float, Snd)>();
    static readonly (float, Snd)[] PistolCues = { (0.13f, Snd.MagOut), (0.555f, Snd.MagIn) };
    static readonly (float, Snd)[] PistolEmpty = { (0.13f, Snd.MagOut), (0.555f, Snd.MagIn), (0.74f, Snd.SlideForward) };
    static readonly (float, Snd)[] RevolverCues = { (0.13f, Snd.CylinderOpen), (0.31f, Snd.ShellsOut), (0.655f, Snd.ShellsIn), (0.845f, Snd.CylinderClose) };
    static readonly (float, Snd)[] AkCues = { (0.165f, Snd.MagOut), (0.525f, Snd.MagIn), (0.735f, Snd.BoltBack), (0.80f, Snd.BoltForward) };
    static readonly (float, Snd)[] LmgCues = { (0.125f, Snd.CoverOpen), (0.25f, Snd.BoxSwap), (0.475f, Snd.BoxSwap), (0.635f, Snd.BeltSeat), (0.735f, Snd.CoverClose), (0.85f, Snd.BoltBack), (0.895f, Snd.BoltForward) };

    /// <summary>Sound cues of the reload animation: normalized reload time -> sound.</summary>
    public static (float t, Snd snd)[] ReloadCues(WeaponId id, bool fromEmpty) => id switch
    {
        WeaponId.Pistol9 => fromEmpty ? PistolEmpty : PistolCues,
        WeaponId.Magnum500 or WeaponId.Magnum5000 => RevolverCues,
        WeaponId.Ak47 or WeaponId.Ak50 => AkCues,
        WeaponId.M249 => LmgCues,
        _ => None,
    };
}
