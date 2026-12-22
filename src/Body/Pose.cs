using System;
using Godot;

namespace Nightglass;

/// <summary>High-level posture. Lengths are for a 1.8 m body and are multiplied by Scale.</summary>
public struct PoseIn
{
    public Vector3 Root;                // point on the floor below the body
    public float Yaw, Scale;
    public float PelvisH;               // pelvis joint height
    public Vector3 PelvisOff;           // extra world offset of the pelvis
    public float PelvisPitch, PelvisRoll, PelvisYaw;
    public float SpinePitch, SpineRoll, SpineYaw;
    public float HeadPitch, HeadYaw, HeadRoll;
    public Vector3 FootL, FootR;        // ankle targets, world
    public float FootPitchL, FootPitchR, FootYawL, FootYawR;
    public Vector3 HandL, HandR;        // wrist targets, world
    public Vector3 ElbowL, ElbowR;      // elbow pole directions, world
    public Vector3 KneePole;            // optional; zero = forward
    public bool HandRotSet;             // use HandBasisL/R instead of a straight wrist
    public Basis HandBasisL, HandBasisR;
}

/// <summary>Turns a posture into transforms for all 16 sections (rotation relative to the rest pose + centre position).</summary>
public sealed class PoseOut
{
    public readonly Vector3[] J = new Vector3[Rig.N];
    public readonly Vector3[] C = new Vector3[Rig.N];
    public readonly Basis[] R = new Basis[Rig.N];
}

public static class PoseSolver
{
    public static Basis Yaw(float a) => new(Vector3.Up, a);
    static readonly Vector3 LegRest = (Rig.Joint[14] - Rig.Joint[13]).Normalized();
    static readonly Vector3 ShinRest = (Rig.Joint[15] - Rig.Joint[14]).Normalized();

    public static Basis Frame(Vector3 d, Vector3 pole)
    {
        Vector3 y = d.Normalized();
        Vector3 x = y.Cross(pole);
        float l = x.Length();
        if (l < 1e-4f) { x = y.Cross(MathF.Abs(y.Y) < 0.9f ? Vector3.Up : Vector3.Right); l = x.Length(); }
        x /= l;
        return new Basis(x, y, x.Cross(y));
    }

    public static Basis Align(Vector3 restDir, Vector3 restPole, Vector3 dir, Vector3 pole) => Frame(dir, pole) * Frame(restDir, restPole).Transposed();

    /// <summary>Middle joint position of a two-bone chain.</summary>
    public static Vector3 TwoBone(Vector3 a, ref Vector3 t, float l1, float l2, Vector3 pole)
    {
        Vector3 d = t - a; float len = d.Length();
        float max = (l1 + l2) * 0.9985f, min = MathF.Abs(l1 - l2) + 0.02f;
        if (len < 1e-5f) { d = Vector3.Down; len = 1e-5f; }
        Vector3 n = d / len;
        float c = Math.Clamp(len, min, max);
        if (c != len) t = a + n * c;
        float x = (l1 * l1 - l2 * l2 + c * c) / (2 * c);
        float h = MathF.Sqrt(MathF.Max(l1 * l1 - x * x, 0));
        Vector3 p = pole - n * pole.Dot(n);
        float pl = p.Length();
        if (pl < 1e-4f) { p = n.Cross(Vector3.Right); pl = p.Length(); }
        return a + n * x + p * (h / pl);
    }

    static Basis Euler(float pitchFwd, float yaw, float roll) => new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, -pitchFwd) * new Basis(Vector3.Back, roll);

    public static void Solve(in PoseIn p, PoseOut o)
    {
        float s = p.Scale;
        Basis yaw = Yaw(p.Yaw);
        var J = o.J; var R = o.R;
        J[0] = p.Root + p.PelvisOff + Vector3.Up * (p.PelvisH * s);
        R[0] = yaw * Euler(p.PelvisPitch, p.PelvisYaw, p.PelvisRoll);
        J[1] = J[0] + R[0] * ((Rig.Joint[1] - Rig.Joint[0]) * s);
        R[1] = R[0] * Euler(p.SpinePitch * 0.45f, p.SpineYaw * 0.4f, p.SpineRoll * 0.45f);
        J[2] = J[1] + R[1] * ((Rig.Joint[2] - Rig.Joint[1]) * s);
        R[2] = R[1] * Euler(p.SpinePitch * 0.55f, p.SpineYaw * 0.6f, p.SpineRoll * 0.55f);
        J[3] = J[2] + R[2] * ((Rig.Joint[3] - Rig.Joint[2]) * s);
        R[3] = R[2] * Euler(p.HeadPitch, p.HeadYaw, p.HeadRoll);

        for (int side = 0; side < 2; side++)
        {
            bool right = side == 1;
            int ua = right ? 7 : 4, fa = ua + 1, ha = ua + 2, th = right ? 13 : 10, sh = th + 1, ft = th + 2;
            // arm
            Vector3 restA = right ? Rig.ArmDir : Rig.M(Rig.ArmDir);
            J[ua] = J[2] + R[2] * ((Rig.Joint[ua] - Rig.Joint[2]) * s);
            Vector3 t = right ? p.HandR : p.HandL;
            Vector3 pole = right ? p.ElbowR : p.ElbowL;
            if (p.HandRotSet)
            {
                // the shoulder girdle slides forward when a grip is slightly out of reach
                Vector3 sd = t - J[ua]; float sl = sd.Length(), mx = (Rig.UArmLen + Rig.FArmLen) * s * 0.97f;
                if (sl > mx) J[ua] += sd / sl * MathF.Min(sl - mx, 0.17f * s);
            }
            J[fa] = TwoBone(J[ua], ref t, Rig.UArmLen * s, Rig.FArmLen * s, pole);
            J[ha] = t;
            Vector3 bend = J[fa] - (J[ua] + t) * 0.5f;
            if (bend.LengthSquared() < 1e-7f) bend = pole;
            R[ua] = Align(restA, Vector3.Back, J[fa] - J[ua], bend);
            R[fa] = Align(restA, Vector3.Back, J[ha] - J[fa], bend);
            R[ha] = p.HandRotSet ? (right ? p.HandBasisR : p.HandBasisL) : R[fa];
            // leg
            J[th] = J[0] + R[0] * ((Rig.Joint[th] - Rig.Joint[0]) * s);
            float fy = right ? p.FootYawR : p.FootYawL, fp = right ? p.FootPitchR : p.FootPitchL;
            Vector3 k = p.KneePole.LengthSquared() > 0.01f ? p.KneePole : (Yaw(fy) * Vector3.Forward + yaw * new Vector3(right ? 0.10f : -0.10f, 0, -1f));
            Vector3 a = right ? p.FootR : p.FootL;
            J[sh] = TwoBone(J[th], ref a, Rig.ThighLen * s, Rig.ShinLen * s, k);
            J[ft] = a;
            Vector3 kb = J[sh] - (J[th] + a) * 0.5f;
            if (kb.LengthSquared() < 1e-7f) kb = k;
            Vector3 lr = right ? LegRest : Rig.M(LegRest), sr = right ? ShinRest : Rig.M(ShinRest);
            R[th] = Align(lr, Vector3.Forward, J[sh] - J[th], kb);
            R[sh] = Align(sr, Vector3.Forward, J[ft] - J[sh], kb);
            R[ft] = Yaw(fy) * new Basis(Vector3.Right, -fp);
        }
        for (int i = 0; i < Rig.N; i++) o.C[i] = J[i] + R[i] * ((Rig.Center[i] - Rig.Joint[i]) * s);
    }

    /// <summary>Local rotations of the three finger bones for a curl amount (0 flat, 1 fist). Rest-space axes.</summary>
    public static void Fingers(bool right, float curl, out Transform3D fa, out Transform3D fb, out Transform3D th)
    {
        // rest-space hinge: fingers flex towards the palm around the knuckle axis (rest Z)
        Vector3 d = right ? Rig.ArmDir : Rig.M(Rig.ArmDir), b = right ? Rig.ArmBack : Rig.M(Rig.ArmBack);
        Vector3 wrist = Rig.Joint[right ? 9 : 6];
        Vector3 axis = d.Cross(-b).Normalized();
        Vector3 k1 = wrist + d * BodyShape.KnuckleU - b * 0.004f, k2 = wrist + d * (BodyShape.KnuckleU + 0.032f) - b * 0.004f;
        var r1 = new Basis(axis, curl * 1.45f);
        fa = new Transform3D(r1, k1 - r1 * k1);
        var r2 = new Basis(axis, curl * 1.60f);
        var l2 = new Transform3D(r2, k2 - r2 * k2);
        fb = fa * l2;
        Vector3 tk = wrist + d * 0.024f - b * 0.006f + new Vector3(0, 0, -0.032f);
        Vector3 ax = (d * 0.80f + new Vector3(0, 0, -0.45f)).Normalized() * (right ? 1f : -1f);
        Vector3 ax2 = axis;
        var r3 = new Basis(ax, -curl * 0.95f * -1f) * new Basis(ax2, curl * 0.35f);
        th = new Transform3D(r3, tk - r3 * tk);
    }
}

