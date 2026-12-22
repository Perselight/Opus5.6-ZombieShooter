using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;

namespace Nightglass;

/// <summary>Body sections. Each one is a physics body and an independently destructible voxel chunk.</summary>
public enum Seg
{
    Pelvis = 0, Abdomen = 1, Chest = 2, Head = 3,
    UArmL = 4, FArmL = 5, HandL = 6,
    UArmR = 7, FArmR = 8, HandR = 9,
    ThighL = 10, ShinL = 11, FootL = 12,
    ThighR = 13, ShinR = 14, FootR = 15
}

/// <summary>Skeleton constants in rest space: metres, feet at y = 0, facing -Z, character's right = +X, A-pose arms.</summary>
public static class Rig
{
    public const int N = 16;
    public const int BoneFing = 16;         // 16 FingA L, 17 FingB L, 18 Thumb L, 19 FingA R, 20 FingB R, 21 Thumb R
    public const int BoneSplit = 22;        // + segment: the distal piece of a section cut partway along its length
    public const int BoneCount = 38;

    public static readonly int[] Parent = { -1, 0, 1, 2, 2, 4, 5, 2, 7, 8, 0, 10, 11, 0, 13, 14 };
    public static readonly int[][] Children = BuildChildren();

    public static readonly Vector3 ArmDir = new(0.669f, -0.743f, 0f);
    public static readonly Vector3 ArmBack = new(0.743f, 0.669f, 0f);   // out of the back of the right hand
    public const float UArmLen = 0.285f, FArmLen = 0.25f, HandLen = 0.185f;
    public const float ThighLen = 0.430f, ShinLen = 0.415f;

    static readonly Vector3 Sh = new(0.178f, 1.425f, 0.01f);
    static readonly Vector3 El = Sh + ArmDir * UArmLen;
    static readonly Vector3 Wr = El + ArmDir * FArmLen;
    static readonly Vector3 Hp = new(0.095f, 0.925f, 0f);
    static readonly Vector3 Kn = new(0.100f, 0.495f, -0.004f);
    static readonly Vector3 An = new(0.105f, 0.080f, 0.012f);

    /// <summary>Proximal joint of every section.</summary>
    public static readonly Vector3[] Joint =
    {
        new(0, 0.96f, 0), new(0, 1.03f, 0.005f), new(0, 1.20f, 0.01f), new(0, 1.485f, 0.016f),
        M(Sh), M(El), M(Wr), Sh, El, Wr,
        M(Hp), M(Kn), M(An), Hp, Kn, An,
    };

    /// <summary>Physics body origin (centre of mass) of every section.</summary>
    public static readonly Vector3[] Center = BuildCenters();
    /// <summary>Unit axis along the section, from proximal to distal.</summary>
    public static readonly Vector3[] Axis = BuildAxes();
    public static readonly float[] Mass = { 11f, 10f, 19f, 6f, 2.8f, 1.9f, 0.8f, 2.8f, 1.9f, 0.8f, 8.2f, 4.0f, 1.4f, 8.2f, 4.0f, 1.4f };

    public static bool IsArm(int s) => s >= 4 && s <= 9;
    public static bool IsLeg(int s) => s >= 10;
    public static bool IsTorso(int s) => s <= 2;
    public static bool IsLeft(int s) => s is 4 or 5 or 6 or 10 or 11 or 12;

    public static readonly string[] Names =
    {
        "Pelvis", "Abdomen", "Chest", "Head", "L upper arm", "L forearm", "L hand", "R upper arm", "R forearm", "R hand",
        "L thigh", "L shin", "L foot", "R thigh", "R shin", "R foot"
    };

    public static Vector3 M(Vector3 v) => new(-v.X, v.Y, v.Z);

    static int[][] BuildChildren()
    {
        var r = new int[N][];
        for (int i = 0; i < N; i++)
        {
            var l = new System.Collections.Generic.List<int>();
            for (int j = 0; j < N; j++) if (Parent[j] == i) l.Add(j);
            r[i] = l.ToArray();
        }
        return r;
    }

    static Vector3[] BuildCenters()
    {
        var c = new Vector3[N];
        c[0] = new(0, 0.955f, 0.004f); c[1] = new(0, 1.11f, 0.003f); c[2] = new(0, 1.325f, 0.008f); c[3] = new(0, 1.655f, 0.004f);
        c[7] = (Sh + El) * 0.5f; c[8] = (El + Wr) * 0.5f; c[9] = Wr + ArmDir * 0.075f;
        c[13] = (Hp + Kn) * 0.5f; c[14] = (Kn + An) * 0.5f; c[15] = new(0.111f, 0.042f, -0.05f);
        c[4] = M(c[7]); c[5] = M(c[8]); c[6] = M(c[9]); c[10] = M(c[13]); c[11] = M(c[14]); c[12] = M(c[15]);
        return c;
    }

    static Vector3[] BuildAxes()
    {
        var a = new Vector3[N];
        a[0] = Vector3.Down; a[1] = Vector3.Up; a[2] = Vector3.Up; a[3] = Vector3.Up;
        a[7] = a[8] = a[9] = ArmDir; a[4] = a[5] = a[6] = M(ArmDir);
        a[13] = (Kn - Hp).Normalized(); a[14] = (An - Kn).Normalized(); a[15] = new Vector3(0.03f, -0.1f, -1f).Normalized();
        a[10] = M(a[13]); a[11] = M(a[14]); a[12] = M(a[15]);
        return a;
    }
}

public enum BodyStyle { Standard = 0, Armored = 1, Giant = 2, Runner = 3, Player = 4 }

/// <summary>Tissue labels stored per voxel.</summary>
public static class Tis
{
    public const byte Out = 0, Soft = 1, Bone = 2, MusA = 3, MusB = 4, Heart = 5, LungL = 6, LungR = 7, Liver = 8, Brain = 9;
    public const int Count = 10;
}

/// <summary>Signed distance description of one body style. All shapes are plain math - there are no model files.</summary>
public sealed class BodyShape
{
    public readonly BodyStyle Style;
    readonly float _jk, _sl, _tr, _bulk, _belly, _sleeveEnd, _hem, _glove;
    readonly bool _vest;

    public BodyShape(BodyStyle style)
    {
        Style = style;
        _jk = 0.009f; _sl = 0.009f; _tr = 0.007f; _bulk = 1f; _belly = 1f; _sleeveEnd = 0.205f; _hem = 0.885f;
        switch (style)
        {
            case BodyStyle.Armored: _jk = 0.006f; break;
            case BodyStyle.Giant: _bulk = 1.17f; _belly = 1.16f; _jk = 0.012f; _sl = 0.012f; _sleeveEnd = 0.18f; _hem = 0.865f; break;
            case BodyStyle.Runner: _bulk = 0.92f; _belly = 0.88f; _jk = 0.007f; _sl = 0.007f; _tr = 0.004f; _sleeveEnd = 0.19f; _hem = 0.92f; break;
            case BodyStyle.Player: _jk = 0.012f; _sl = 0.011f; _sleeveEnd = 0.222f; _hem = 0.90f; _glove = 0.0016f; break;
        }
        _vest = style == BodyStyle.Armored;
    }

    public float SleeveEnd => _sleeveEnd;
    public float Hem => _hem;

    // ---- primitives --------------------------------------------------------------------------

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static float Ell(float x, float y, float z, float cx, float cy, float cz, float rx, float ry, float rz)
    {
        x -= cx; y -= cy; z -= cz;
        float ax = x / rx, ay = y / ry, az = z / rz;
        float k0 = MathF.Sqrt(ax * ax + ay * ay + az * az);
        ax /= rx; ay /= ry; az /= rz;
        float k1 = MathF.Sqrt(ax * ax + ay * ay + az * az);
        if (k1 < 1e-5f) return -MathF.Min(rx, MathF.Min(ry, rz));
        return k0 * (k0 - 1f) / k1;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static float Sph(Vector3 p, float cx, float cy, float cz, float r)
    {
        float x = p.X - cx, y = p.Y - cy, z = p.Z - cz;
        return MathF.Sqrt(x * x + y * y + z * z) - r;
    }

    /// <summary>Capsule with linearly varying radius (close enough to a round cone for gentle tapers).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static float Cone(Vector3 p, Vector3 a, Vector3 b, float r1, float r2)
    {
        Vector3 ab = b - a, ap = p - a;
        float t = Math.Clamp(ap.Dot(ab) / ab.LengthSquared(), 0f, 1f);
        return (ap - ab * t).Length() - (r1 + (r2 - r1) * t);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static float RBox(float x, float y, float z, float hx, float hy, float hz, float r)
    {
        float qx = MathF.Abs(x) - hx + r, qy = MathF.Abs(y) - hy + r, qz = MathF.Abs(z) - hz + r;
        float ox = MathF.Max(qx, 0), oy = MathF.Max(qy, 0), oz = MathF.Max(qz, 0);
        return MathF.Sqrt(ox * ox + oy * oy + oz * oz) + MathF.Min(MathF.Max(qx, MathF.Max(qy, qz)), 0) - r;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Smin(float a, float b, float k)
    {
        float h = MathF.Max(k - MathF.Abs(a - b), 0f) / k;
        return MathF.Min(a, b) - h * h * k * 0.25f;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Smax(float a, float b, float k) => -Smin(-a, -b, k);

    // ---- sections ----------------------------------------------------------------------------

    static readonly Vector3 Sh = Rig.Joint[7], El = Rig.Joint[8], Wr = Rig.Joint[9], Hp = Rig.Joint[13], Kn = Rig.Joint[14], An = Rig.Joint[15];
    static readonly Vector3 D = Rig.ArmDir, Bk = Rig.ArmBack;

    /// <summary>Distance to one section's own shape. p.X is mirrored for left-hand sections.</summary>
    public float Own(int s, Vector3 p)
    {
        switch (s)
        {
            case 0: return Pelvis(p);
            case 1: return Abdomen(p);
            case 2: return Chest(p);
            case 3: return Head(p);
            case 4: p.X = -p.X; return UArm(p);
            case 5: p.X = -p.X; return FArm(p);
            case 6: p.X = -p.X; return Hand(p);
            case 7: return UArm(p);
            case 8: return FArm(p);
            case 9: return Hand(p);
            case 10: p.X = -p.X; return Thigh(p);
            case 11: p.X = -p.X; return Shin(p);
            case 12: p.X = -p.X; return Foot(p);
            case 13: return Thigh(p);
            case 14: return Shin(p);
            default: return Foot(p);
        }
    }

    float Pelvis(Vector3 p)
    {
        float ax = MathF.Abs(p.X);
        float d = Ell(p.X, p.Y, p.Z, 0, 0.95f, 0.002f, 0.150f * _bulk, 0.112f, 0.102f * _belly);
        d = Smin(d, Ell(ax, p.Y, p.Z, 0.066f, 0.915f, 0.052f, 0.072f, 0.075f, 0.066f), 0.045f) - _tr;
        float j = Ell(p.X, p.Y, p.Z, 0, 0.985f, 0.004f, 0.153f * _bulk, 0.175f, 0.106f * _belly) - _jk - 0.004f;
        j = Smin(j, Ell(ax, p.Y, p.Z, 0.062f, 0.925f, 0.050f, 0.074f, 0.085f, 0.070f) - _jk, 0.05f);
        j = Smax(j, _hem - p.Y + 0.006f * MathF.Sin(p.X * 34f + p.Z * 21f), 0.008f);
        d = MathF.Min(d, j);
        if (_vest)
        {
            float v = Ell(p.X, p.Y, p.Z, 0, 1.0f, 0.002f, 0.176f, 0.17f, 0.132f);
            d = MathF.Min(d, Smax(v, 0.945f - p.Y, 0.01f));
        }
        return d;
    }

    float Abdomen(Vector3 p)
    {
        float d = Ell(p.X, p.Y, p.Z, 0, 1.10f, 0.0f, 0.138f * _bulk, 0.165f, 0.100f * _belly) - _jk;
        if (_belly > 1.05f) d = Smin(d, Ell(p.X, p.Y, p.Z, 0, 1.09f, -0.045f, 0.12f, 0.12f, 0.095f), 0.05f);
        if (_vest)
        {
            float v = Ell(p.X, p.Y, p.Z, 0, 1.12f, 0f, 0.170f, 0.21f, 0.134f);
            d = MathF.Min(d, v);
        }
        return d;
    }

    float Chest(Vector3 p)
    {
        float ax = MathF.Abs(p.X);
        var q = new Vector3(ax, p.Y, p.Z);
        float d = Ell(p.X, p.Y, p.Z, 0, 1.312f, 0.010f, 0.155f * _bulk, 0.188f, 0.110f * (0.5f + 0.5f * _bulk));
        d = Smin(d, Cone(p, new(-0.118f, 1.412f, 0.014f), new(0.118f, 1.412f, 0.014f), 0.060f * _bulk, 0.060f * _bulk), 0.055f);
        d = Smin(d, Cone(q, new(0.105f, 1.440f, 0.022f), new(0.022f, 1.500f, 0.022f), 0.036f, 0.044f), 0.04f);
        d = Smin(d, Ell(ax, p.Y, p.Z, 0.068f, 1.352f, -0.070f, 0.072f, 0.054f, 0.040f), 0.03f);
        d -= _jk;
        // collar
        float col = Cone(p, new(0, 1.455f, 0.022f), new(0, 1.520f, 0.014f), 0.070f, 0.064f);
        col = Smax(col, p.Y - 1.518f - 0.25f * (p.Z + 0.02f) * 0.35f, 0.006f);
        d = Smin(d, col, 0.018f);
        if (_vest)
        {
            float v = RBox(p.X, p.Y - 1.275f, p.Z - 0.004f, 0.152f, 0.178f, 0.138f, 0.060f);
            v = Smin(v, RBox(ax - 0.088f, p.Y - 1.425f, p.Z - 0.008f, 0.030f, 0.060f, 0.115f, 0.03f), 0.02f);
            // front and back plate relief, pouches
            v = Smin(v, RBox(p.X, p.Y - 1.315f, p.Z + 0.128f, 0.108f, 0.112f, 0.018f, 0.012f), 0.010f);
            v = Smin(v, RBox(p.X, p.Y - 1.315f, p.Z - 0.134f, 0.108f, 0.120f, 0.018f, 0.012f), 0.010f);
            d = MathF.Min(d, v);
        }
        return d;
    }

    float Head(Vector3 p)
    {
        Vector3 p0 = p; p = HeadSpace(p);
        float ax = MathF.Abs(p.X);
        float d = Ell(p.X, p.Y, p.Z, 0, 1.708f, 0.010f, 0.074f, 0.097f, 0.094f);
        d = Smin(d, Ell(p.X, p.Y, p.Z, 0, 1.642f, -0.028f, 0.052f, 0.060f, 0.060f), 0.03f);
        d = Smin(d, Ell(ax, p.Y, p.Z, 0.036f, 1.668f, -0.058f, 0.022f, 0.018f, 0.022f), 0.022f);   // cheekbones
        d = Smin(d, Ell(p.X, p.Y, p.Z, 0, 1.672f, -0.090f, 0.010f, 0.024f, 0.014f), 0.016f);        // hint of a nose ridge
        d = Smin(d, Ell(p.X, p.Y, p.Z, 0, 1.716f, -0.080f, 0.052f, 0.012f, 0.014f), 0.018f);       // brow
        d = Smax(d, -Sph(new Vector3(ax, p.Y, p.Z), 0.030f, 1.694f, -0.106f, 0.0235f), 0.014f);     // blank sockets
        d = Smin(d, Ell(ax, p.Y, p.Z, 0.075f, 1.680f, 0.014f, 0.008f, 0.027f, 0.016f), 0.008f);     // ears
        d *= HeadScale;
        d = Smin(d, Cone(p0, new(0, 1.455f, 0.024f), new(0, 1.605f, 0.012f), 0.057f * (0.5f + 0.5f * _bulk), 0.051f), 0.028f);
        return d;
    }

    public const float HeadScale = 1.085f, HeadDrop = 0.024f;
    static Vector3 HeadSpace(Vector3 p) => new(p.X / HeadScale, 1.70f + (p.Y + HeadDrop - 1.70f) / HeadScale, p.Z / HeadScale);

    float UArm(Vector3 p)
    {
        float d = Cone(p, Sh, El, 0.054f * _bulk, 0.040f * _bulk);
        d = Smin(d, (p - (Sh + D * 0.030f + Bk * 0.006f)).Length() - 0.058f * _bulk, 0.03f);
        d = Smin(d, Cone(p, Sh + D * 0.11f + new Vector3(0, 0, -0.012f), Sh + D * 0.20f + new Vector3(0, 0, -0.012f), 0.040f * _bulk, 0.035f * _bulk), 0.02f);
        d = Smin(d, Cone(p, Sh + D * 0.09f + new Vector3(0, 0, 0.014f), Sh + D * 0.19f + new Vector3(0, 0, 0.010f), 0.038f * _bulk, 0.033f * _bulk), 0.02f);
        return d - _sl;
    }

    float FArm(Vector3 p)
    {
        float d = Cone(p, El, Wr, 0.038f * _bulk, 0.0255f);
        d = Smin(d, Cone(p, El + D * 0.035f, El + D * 0.115f, 0.040f * _bulk, 0.033f * _bulk), 0.02f);
        float sl = Cone(p, El, El + D * (_sleeveEnd + 0.03f), 0.040f * _bulk + _sl, 0.0335f + _sl);
        sl = Smin(sl, Cone(p, El + D * 0.035f, El + D * 0.115f, 0.040f * _bulk + _sl, 0.034f * _bulk + _sl), 0.02f);
        float t = (p - El).Dot(D);
        // gathered cuff
        float cuff = MathF.Abs(t - _sleeveEnd + 0.012f);
        sl -= 0.0035f * MathF.Max(0f, 1f - cuff / 0.014f);
        sl = Smax(sl, t - _sleeveEnd, 0.005f);
        return MathF.Min(d, sl);
    }

    public const float KnuckleU = 0.088f;
    static readonly float[] FingLen = { 0.066f, 0.075f, 0.069f, 0.054f };
    static readonly float[] FingW = { 0.0300f, 0.0102f, -0.0098f, -0.0290f };
    static readonly float[] FingFan = { 0.10f, 0.03f, -0.04f, -0.13f };

    float Hand(Vector3 p)
    {
        Vector3 q = p - Wr;
        float u = q.Dot(D), v = q.Dot(Bk), w = -q.Z;
        float taper = 1f - 0.12f * Math.Clamp((0.05f - u) / 0.05f, 0f, 1f);
        float d = RBox(u - 0.050f, v, w, 0.046f, 0.0145f, 0.0385f * taper, 0.0130f);
        d = Smin(d, Cone(new Vector3(u, v * 1.18f, w * 0.88f), new(-0.02f, 0, 0), new(0.02f, 0, 0), 0.0250f, 0.0245f), 0.016f);
        d = Smin(d, Cone(new Vector3(u, v, w), new(0.030f, -0.008f, 0.022f), new(0.045f, -0.008f, 0.024f), 0.016f, 0.015f), 0.012f); // thumb pad
        float f = 1e3f;
        for (int i = 0; i < 4; i++)
        {
            float w0 = FingW[i], w1 = w0 + FingFan[i] * FingLen[i];
            float r = i == 3 ? 0.0078f : 0.0088f;
            float c = Cone(new Vector3(u, v, w), new(KnuckleU - 0.012f, 0.0015f, w0), new(KnuckleU + FingLen[i], -0.002f, w1), r * 1.06f, r * 0.86f);
            f = MathF.Min(f, c);
        }
        d = Smin(d, f, 0.006f);
        float th = Cone(new Vector3(u, v, w), new(0.022f, -0.006f, 0.030f), new(0.052f, -0.010f, 0.056f), 0.0125f, 0.0105f);
        th = MathF.Min(th, Cone(new Vector3(u, v, w), new(0.052f, -0.010f, 0.056f), new(0.080f, -0.012f, 0.066f), 0.0105f, 0.0088f));
        d = Smin(d, th, 0.008f);
        return d - _glove;
    }

    float Thigh(Vector3 p)
    {
        float d = Cone(p, Hp + new Vector3(0, 0.0f, 0), Kn, 0.079f * _bulk, 0.052f * _bulk);
        d = Smin(d, Cone(p, Hp + new Vector3(0.006f, -0.10f, -0.018f), Hp + new Vector3(0.004f, -0.27f, -0.016f), 0.066f * _bulk, 0.053f * _bulk), 0.03f);
        d = Smin(d, Cone(p, Hp + new Vector3(0f, -0.10f, 0.020f), Hp + new Vector3(0.002f, -0.26f, 0.016f), 0.062f * _bulk, 0.048f * _bulk), 0.03f);
        return d - _tr;
    }

    float Shin(Vector3 p)
    {
        float d = Cone(p, Kn, An + new Vector3(0, 0.035f, 0), 0.049f * _bulk, 0.037f);
        d = Smin(d, Ell(p.X, p.Y, p.Z, Kn.X, Kn.Y + 0.002f, Kn.Z - 0.022f, 0.036f, 0.045f, 0.034f), 0.02f);
        d = Smin(d, Cone(p, Kn + new Vector3(0.002f, -0.075f, 0.020f), Kn + new Vector3(0.002f, -0.19f, 0.014f), 0.045f * _bulk, 0.036f), 0.03f);
        d -= _tr * 1.3f;
        float cuff = 0.135f - p.Y;
        return Smax(d, cuff, 0.008f);
    }

    float Foot(Vector3 p)
    {
        float d = Cone(p, new(0.106f, 0.046f, 0.040f), new(0.116f, 0.036f, -0.150f), 0.040f, 0.037f);
        d = Smin(d, Ell(p.X, p.Y, p.Z, 0.113f, 0.032f, -0.105f, 0.049f, 0.040f, 0.085f), 0.02f);
        float sole = RBox(p.X - 0.111f, p.Y - 0.012f, p.Z + 0.053f, 0.047f, 0.013f, 0.138f, 0.012f);
        d = Smin(d, sole, 0.006f);
        float shaft = Cone(p, new(0.106f, 0.055f, 0.014f), new(0.105f, 0.150f, 0.013f), 0.043f, 0.046f);
        shaft = Smax(shaft, p.Y - 0.163f, 0.006f);
        d = Smin(d, shaft, 0.02f);
        return MathF.Max(d, -p.Y);
    }

    // ---- whole body --------------------------------------------------------------------------

    static readonly float[] JointK = { 0, 0.06f, 0.06f, 0.022f, 0.045f, 0.022f, 0.010f, 0.045f, 0.022f, 0.010f, 0.030f, 0.022f, 0.010f, 0.030f, 0.022f, 0.010f };

    /// <summary>Distance to the complete body; own[] receives the distance to each section.</summary>
    public float Body(Vector3 p, Span<float> own)
    {
        for (int i = 0; i < Rig.N; i++) own[i] = Own(i, p);
        float d = 1e3f;
        for (int i = 1; i < Rig.N; i++)
        {
            float a = own[i], b = own[Rig.Parent[i]];
            d = MathF.Min(d, Smin(a, b, JointK[i]));
        }
        return d;
    }

    public Vector3 Gradient(Vector3 p, float e, Span<float> own)
    {
        float x = Body(p + new Vector3(e, 0, 0), own) - Body(p - new Vector3(e, 0, 0), own);
        float y = Body(p + new Vector3(0, e, 0), own) - Body(p - new Vector3(0, e, 0), own);
        float z = Body(p + new Vector3(0, 0, e), own) - Body(p - new Vector3(0, 0, e), own);
        return new Vector3(x, y, z) / (2f * e);
    }

    // ---- anatomy -----------------------------------------------------------------------------

    static readonly float[] BoneR = { 0, 0, 0, 0, 0.0125f, 0.0135f, 0, 0.0125f, 0.0135f, 0, 0.0170f, 0.0165f, 0, 0.0170f, 0.0165f, 0 };

    /// <summary>What a point inside the original body is made of. depth = distance below the original surface.</summary>
    public static byte Tissue(int s, Vector3 p, float depth)
    {
        if (depth <= 0f) return Tis.Out;
        switch (s)
        {
            case 0:
                {
                    if (Ell(MathF.Abs(p.X), p.Y, p.Z, 0.075f, 0.965f, 0.028f, 0.045f, 0.055f, 0.022f) < 0) return Tis.Bone;
                    return Spine(p) ? Tis.Bone : Tis.Soft;
                }
            case 1:
                {
                    if (Spine(p)) return Tis.Bone;
                    return Organ(p);
                }
            case 2:
                {
                    byte o = Organ(p);
                    if (o != Tis.Soft) return o;
                    if (Spine(p)) return Tis.Bone;
                    if (depth > 0.012f && depth < 0.030f && p.Y < 1.43f)
                    {
                        float rib = MathF.Sin((p.Y - 0.35f * p.Z) * 165f);
                        if (rib > 0.25f || (p.Z < -0.05f && MathF.Abs(p.X) < 0.016f)) return Tis.Bone;
                    }
                    return Tis.Soft;
                }
            case 3:
                {
                    Vector3 p0 = p; p = HeadSpace(p);
                    if (Ell(p.X, p.Y, p.Z, 0, 1.717f, 0.010f, 0.056f, 0.064f, 0.074f) < 0) return Tis.Brain;
                    if (p.Y > 1.655f && depth > 0.005f) return Tis.Bone;
                    if (p.Y > 1.60f && depth > 0.012f && p.Z < 0.01f) return Tis.Bone;
                    float dx = p0.X, dz = p0.Z - 0.030f;
                    if (dx * dx + dz * dz < 0.016f * 0.016f) return Tis.Bone;
                    return Tis.Soft;
                }
            case 6:
            case 9:
                return depth > 0.0052f ? Tis.Bone : Tis.Soft;
            case 12:
            case 15:
                return depth > 0.022f ? Tis.Bone : Tis.Soft;
            default:
                {
                    Vector3 a = Rig.Joint[s], q = p - a;
                    Vector3 ax = Rig.Axis[s];
                    Vector3 r = q - ax * q.Dot(ax);
                    if (r.LengthSquared() < BoneR[s] * BoneR[s]) return Tis.Bone;
                    if (depth < 0.006f) return Tis.Soft;
                    float side;
                    if (s is 5 or 8)
                    {
                        Vector3 back = s == 8 ? Rig.ArmBack : Rig.M(Rig.ArmBack);
                        side = -r.Dot(back);           // palm side = finger flexors
                    }
                    else side = -r.Z;                  // front: biceps / quadriceps (and shin front)
                    return side > 0 ? Tis.MusA : Tis.MusB;
                }
        }
    }

    static bool Spine(Vector3 p)
    {
        float dx = p.X, dz = p.Z - 0.058f;
        return dx * dx + dz * dz < 0.020f * 0.020f;
    }

    static byte Organ(Vector3 p)
    {
        if (Ell(p.X, p.Y, p.Z, -0.022f, 1.300f, -0.040f, 0.040f, 0.050f, 0.036f) < 0) return Tis.Heart;
        if (Ell(p.X, p.Y, p.Z, -0.078f, 1.325f, 0.004f, 0.052f, 0.108f, 0.068f) < 0) return Tis.LungL;
        if (Ell(p.X, p.Y, p.Z, 0.078f, 1.325f, 0.004f, 0.052f, 0.108f, 0.068f) < 0) return Tis.LungR;
        if (Ell(p.X, p.Y, p.Z, 0.042f, 1.155f, -0.018f, 0.082f, 0.045f, 0.060f) < 0) return Tis.Liver;
        return Tis.Soft;
    }

    static readonly float[] BlendW = { 0, 0.12f, 0.12f, 0.055f, 0.085f, 0.060f, 0.030f, 0.085f, 0.060f, 0.030f, 0.090f, 0.075f, 0.030f, 0.090f, 0.075f, 0.030f };

    /// <summary>Skin weights: owner section first, then the closest adjacent section (or finger bones).</summary>
    public void Weights(int s, Vector3 p, ReadOnlySpan<float> own, out int b1, out float w1, out int b2, out float w2)
    {
        b1 = -1; w1 = 0; b2 = -1; w2 = 0;
        float best = 1e9f;
        int par = Rig.Parent[s];
        if (par >= 0)
        {
            float t = (own[par] - own[s]) / BlendW[s];
            if (t < best) { best = t; b1 = par; }
        }
        foreach (int c in Rig.Children[s])
        {
            float t = (own[c] - own[s]) / BlendW[c];
            if (t < best) { best = t; b1 = c; }
        }
        float k = Math.Clamp(best, 0f, 1f);
        w1 = 0.5f - 0.5f * (k * k * (3 - 2 * k));
        if (w1 < 0.004f) { w1 = 0; b1 = -1; }

        if (s is 6 or 9)
        {
            Vector3 q = p; if (s == 6) q.X = -q.X;
            q -= Wr;
            float u = q.Dot(D), v = q.Dot(Bk), w = -q.Z;
            int fb = Rig.BoneFing + (s == 6 ? 0 : 3);
            float thumb = Cone(new Vector3(u, v, w), new(0.030f, -0.006f, 0.036f), new(0.080f, -0.012f, 0.066f), 0.012f, 0.0095f);
            float palm = MathF.Max(w - 0.036f, 0f);
            if (thumb < 0.003f && w > 0.032f && u < KnuckleU + 0.012f && u > 0.018f && palm >= 0f && !(u > KnuckleU - 0.012f && w < 0.043f))
            {
                float t = Smooth((u - 0.018f) / 0.024f) * Smooth((w - 0.030f) / 0.012f);
                b1 = fb + 2; w1 = t;
            }
            else if (u > KnuckleU - 0.014f)
            {
                float a = Smooth((u - (KnuckleU - 0.014f)) / 0.016f);
                float b = Smooth((u - (KnuckleU + 0.024f)) / 0.014f);
                b1 = fb; w1 = a * (1 - b);
                b2 = fb + 1; w2 = a * b;
            }
        }
    }

    static float Smooth(float t) { t = Math.Clamp(t, 0f, 1f); return t * t * (3 - 2 * t); }
}

