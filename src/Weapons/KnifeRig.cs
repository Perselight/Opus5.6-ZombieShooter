using System;
using Godot;
using static Nightglass.RigMath;

namespace Nightglass;

/// <summary>Fixed-blade combat knife held in a sabre grip.</summary>
public sealed partial class KnifeRig : BuiltRig
{
    const float Up = 14f;       // blade rises slightly from the hand
    const float Z0 = -0.2450f, Z1 = -0.0560f;
    static readonly Transform3D RightHold = Hand(new Vector3(0.0135f, 0.001f, 0.004f), new Vector3(0.05f, -0.52f, -0.85f), new Vector3(0.95f, 0.18f, 0.12f));
    static readonly Transform3D Guard = Hand(new Vector3(-0.365f, 0.010f, -0.050f), new Vector3(0.42f, 0.62f, -0.66f), new Vector3(-0.62f, 0.10f, -0.62f));

    public KnifeRig()
    {
        Id = WeaponId.Knife;
        Part(this, "Knife", Cached("knife", Build));
        MuzzlePoint = TR(0, 0, 0, Up) * new Vector3(0, 0.001f, Z0);
        SightPoint = new Vector3(0, 0.09f, 0);
        EyeRelief = 0.42f;
        EjectPoint = Vector3.Zero;
        EjectsCases = false;
        HipOffset = new Vector3(0.190f, -0.175f, -0.40f);
    }

    static float Top(float z)
    {
        // clip point: straight spine, then a shallow concave sweep to the tip
        float t = L(z, -0.178f, Z0);
        return Mathf.Lerp(0.0165f, 0.0004f, t * (0.72f + 0.28f * t)) - 0.0022f * Mathf.Sin(t * Mathf.Pi);
    }

    static float Bottom(float z)
    {
        float t = L(z, -0.195f, Z0);
        float y = Mathf.Lerp(-0.0170f, 0.0004f, 1f - Mathf.Sqrt(Mathf.Max(0, 1f - t * t)));
        if (z > -0.100f && z < -0.066f) y += 0.0017f * Mathf.Abs(Mathf.Sin((z + 0.066f) / 0.0068f * Mathf.Pi));   // serrations at the heel
        if (z > -0.0620f) y += 0.0040f * S(z, -0.0620f, -0.0590f);                                               // choil
        return y;
    }

    static float Half(float z, float v)
    {
        float y = Mathf.Lerp(Top(z), Bottom(z), v), h = Mathf.Max(Top(z) - Bottom(z), 1e-5f);
        float t = 0.0025f * Mathf.Lerp(1f, 0.42f, L(z, -0.150f, Z0));
        float grind = Mathf.Min(0.0165f, h * 0.60f), fromEdge = y - Bottom(z);
        float edge = 0.00012f + (t - 0.00012f) * Mathf.Min(1f, fromEdge / grind);
        // swedge along the clip
        float clip = S(z, -0.176f, -0.186f), fromTop = Top(z) - y;
        float half = Mathf.Min(edge, Mathf.Lerp(t, 0.0004f + (t - 0.0004f) * Mathf.Min(1f, fromTop / 0.0055f), clip));
        // fuller with rounded ends
        const float fy = 0.0082f, fr = 0.0030f, fz0 = -0.168f, fz1 = -0.082f;
        float dz = z < fz0 ? fz0 - z : z > fz1 ? z - fz1 : 0, q = Mathf.Sqrt(dz * dz + (y - fy) * (y - fy)) / fr;
        if (q < 1f) half -= 0.0010f * (1f - q * q);
        return Mathf.Max(half, 0.00005f);
    }

    static void Build(MeshKit k)
    {
        k.Push(0, 0, 0, Up, 0, 0);
        k.Mat(WeaponMat.Blade).Blade(Z0, Z1, Top, Bottom, Half, 150, 44, (z, v) => Mathf.Lerp(Top(z), Bottom(z), v) - Bottom(z) < 0.0019f && z < -0.064f, WeaponMat.BladeEdge);
        k.Mat(WeaponMat.Park);
        for (int i = 0; i < 7; i++) k.Box(0, 0.0166f, -0.0640f - i * 0.0030f, 0.0050f, 0.0011f, 0.0015f, 0.0004f);
        k.Mat(WeaponMat.Paint).SideText("NIGHTGLASS", -0.00251f, 0.0006f, -0.0985f, -1, 0.0030f, 0.0004f, 0.0001f);
        // guard: oval plate with a swept lower quillon
        k.Mat(WeaponMat.Park).Extrude(MeshKit.Plane.Front, MeshKit.Spline(P(0.0090f, 0.0200f, 0.0118f, 0.0060f, 0.0112f, -0.0120f, 0.0072f, -0.0280f, 0, -0.0345f, -0.0072f, -0.0280f, -0.0112f, -0.0120f, -0.0118f, 0.0060f, -0.0090f, 0.0200f, 0, 0.0250f), 5, true), -0.0590f, -0.0525f, 0.0018f, 3);
        k.Span(-0.0042f, 0.0042f, -0.0150f, 0.0160f, -0.0640f, -0.0580f, 0.0010f);
        // steel ferrule, cord-wrapped handle, pommel
        k.Mat(WeaponMat.BareSteel).Loft(new MeshKit.Sec[] { new(-0.0530f, 0, 0, 0.0112f, 0.0158f, 2.3f), new(-0.0465f, 0, 0, 0.0114f, 0.0160f, 2.3f) }, 3, 40, 0.0008f);
        k.Mat(WeaponMat.Cord).Loft(new MeshKit.Sec[] { new(-0.0480f, 0, 0, 0.0106f, 0.0148f, 2.3f), new(-0.0260f, 0, -0.0004f, 0.0112f, 0.0154f, 2.3f), new(0.0060f, 0, 0.0008f, 0.0126f, 0.0172f, 2.3f),
            new(0.0360f, 0, 0, 0.0112f, 0.0154f, 2.3f), new(0.0560f, 0, 0, 0.0118f, 0.0166f, 2.3f) }, 190, 56, 0.0008f, true,
            (z, a) => 1f + 0.060f * (Mathf.Sqrt(Mathf.Abs(Mathf.Sin((z / 0.0058f + a / Mathf.Tau) * Mathf.Pi))) - 0.7f));
        k.Mat(WeaponMat.Park).Loft(new MeshKit.Sec[] { new(0.0545f, 0, 0, 0.0120f, 0.0170f, 2.4f), new(0.0620f, 0, 0, 0.0136f, 0.0188f, 2.5f), new(0.0730f, 0, 0, 0.0124f, 0.0170f, 2.5f) }, 10, 40, 0.0026f);
        k.Mat(WeaponMat.BareSteel).Cyl(0.0720f, 0.0752f, 0.0050f, 0, 0, 6, 0.0006f);
        k.Mat(WeaponMat.Dark).Screw(0.0132f, 0, 0.0640f, 0.0036f, 0.0004f, 1); k.Screw(-0.0132f, 0, 0.0640f, 0.0036f, 0.0004f, -1);
        k.Pop();
    }

    public override WeaponPose Pose(in WeaponAnim a)
    {
        var pose = new WeaponPose { RightHand = RightHold, RightCurl = 0.80f, LeftHand = Guard, LeftCurl = 0.42f, RootOffset = Transform3D.Identity };
        float t = a.Stroke;
        if (t < 0f) return pose;
        if (a.Stab)
        {
            Span<PoseKey> k = stackalloc PoseKey[]
            {
                new(0f, Transform3D.Identity), new(0.17f, TR(0.030f, 0.030f, 0.105f, 5f, 6f, -8f)), new(0.34f, TR(-0.120f, 0.060f, -0.275f, 6f, 13f, -14f)),
                new(0.47f, TR(-0.125f, 0.062f, -0.300f, 5f, 14f, -18f)), new(0.72f, TR(-0.030f, 0.020f, -0.030f, 2f, 4f, -8f)), new(1f, Transform3D.Identity),
            };
            pose.RootOffset = Track(t, k);
        }
        else
        {
            // edge leads: rolled a quarter turn, sweeping from the right to the left through the contact window
            Span<PoseKey> k = stackalloc PoseKey[]
            {
                new(0f, Transform3D.Identity), new(0.20f, TR(0.085f, 0.115f, 0.040f, 16f, -58f, -62f)), new(0.58f, TR(-0.420f, 0.030f, -0.050f, 18f, 72f, -96f)),
                new(0.70f, TR(-0.410f, -0.030f, 0.000f, 6f, 80f, -84f)), new(1f, Transform3D.Identity),
            };
            Transform3D x = Track(t, k);
            // bow the path away from the eye in the middle of the sweep
            x.Origin += new Vector3(0, 0.030f, -0.080f) * Mathf.Sin(Mathf.Pi * L(t, 0.20f, 0.60f));
            pose.RootOffset = x;
        }
        // the guarding hand stays with the body instead of being dragged along by the blade
        float w = Hump(t, 0f, 0.2f, 0.62f, 1f);
        Transform3D held = Mix(Guard, a.Stab ? TR(-0.045f, -0.050f, 0.085f) * Guard : TR(-0.075f, -0.150f, 0.110f) * Guard, w);
        pose.LeftHand = pose.RootOffset.AffineInverse() * held;
        return pose;
    }
}
