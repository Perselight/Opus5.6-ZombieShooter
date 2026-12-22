using System;
using System.Collections.Generic;
using Godot;
using static Nightglass.RigMath;

namespace Nightglass;

/// <summary>Five-shot swing-out revolvers: the stainless .500 Magnum and the reinforced, gold-trimmed 5000 Magnum.</summary>
public sealed partial class RevolverRig : BuiltRig
{
    readonly record struct Dim(float BoreY, float CylR, float CylLen, float Circle, float ChamberR, float BarrelR, float Bore, float Z1, float BarrelBack, float Muzzle, float Tip, float HalfW, float Strap0, float Strap1, float SightY)
    {
        public float CylY => BoreY - Circle;
        public float Z0 => Z1 - CylLen;
    }

    static readonly Dim D500 = new(0.0780f, 0.0245f, 0.0580f, 0.0152f, 0.0068f, 0.0136f, 0.0064f, -0.0460f, -0.1180f, -0.2900f, -0.3300f, 0.0098f, 0.0886f, 0.0985f, 0.1080f);
    static readonly Dim D5000 = new(0.0840f, 0.0290f, 0.0670f, 0.0179f, 0.0080f, 0.0185f, 0.0084f, -0.0460f, -0.1270f, -0.3080f, -0.3520f, 0.0122f, 0.0964f, 0.1085f, 0.1200f);

    const float Rake = 21f, Fifth = Mathf.Tau / 5f;
    static readonly Transform3D RightHold = RightGrip(0.0180f, Rake, 0.004f, 0.012f);
    static readonly Transform3D LeftHold = LeftSupport(0.0185f, -0.008f, -0.016f);

    readonly bool _big;
    readonly Dim _d;
    readonly Vector3 _pivot, _axis;     // crane hinge in rig space; cylinder axis relative to it
    readonly MeshInstance3D _crane, _cyl, _hammer, _trigger, _loader;
    readonly MultiMeshInstance3D _rounds, _empties;

    public RevolverRig(bool big)
    {
        _big = big;
        _d = big ? D5000 : D500;
        Id = big ? WeaponId.Magnum5000 : WeaponId.Magnum500;
        string key = big ? "r5000." : "r500.";
        var d = _d;
        _pivot = new Vector3(-0.0065f, d.CylY - d.CylR - 0.0045f, 0);
        _axis = new Vector3(0, d.CylY, 0) - _pivot;
        Part(this, "Frame", Cached(key + "frame", k => Frame(k, d, big)));
        _crane = Part(this, "Crane", Cached(key + "crane", k => Crane(k, d, big, _axis)), _pivot);
        _cyl = Part(_crane, "Cylinder", Cached(key + "cyl", k => Cylinder(k, d, big)), _axis);
        _hammer = Part(this, "Hammer", Cached(key + "hammer", k => Hammer(k, big)), new Vector3(0, d.CylY - 0.006f, d.Z1 + 0.0235f));
        _trigger = Part(this, "Trigger", Cached(key + "trigger", k => { k.Mat(big ? WeaponMat.Gold : WeaponMat.StainlessMatte); TriggerBlade(k, 0.026f, 0.0082f); }), new Vector3(0, 0.0245f, -0.0540f), false);
        _loader = Part(_crane, "SpeedLoader", Cached(key + "loader", k => Loader(k, d, big)), default, false);
        var spec = Cartridge.Of(Id);
        _rounds = Multi(_crane, "Rounds", Cached(key + "round", k => Cartridge.Round(k, spec, 22)), 5);
        _empties = Multi(_crane, "Empties", Cached(key + "empty", k => Cartridge.Case(k, spec, 0, true, 22)), 5);
        MuzzlePoint = new Vector3(0, d.BoreY, d.Tip);
        SightPoint = new Vector3(0, d.SightY, d.Z1 + 0.0140f);
        EyeRelief = big ? 0.42f : 0.40f;
        EjectPoint = new Vector3(-0.03f, d.CylY, d.Z1);
        EjectsCases = false;
        HipOffset = big ? new Vector3(0.122f, -0.172f, -0.345f) : new Vector3(0.118f, -0.160f, -0.340f);
    }

    // ------------------------------------------------------------------------------- geometry

    static float FluteR(in Dim d, float a, float z)
    {
        const float bev = 0.0014f;
        float r = d.CylR;
        float fr = d.CylR * 0.40f, rc = d.CylR + d.CylR * 0.19f, zEnd = d.Z0 + d.CylLen * 0.64f, zc = zEnd - fr;
        float eff = z > zc ? fr * fr - (z - zc) * (z - zc) : fr * fr;
        if (eff > 0)
        {
            float rel = Mathf.PosMod(a - Mathf.Pi * 0.5f, Fifth) - Fifth * 0.5f;
            float s = rc * Mathf.Sin(rel), q = eff - s * s;
            if (q > 0) r = Mathf.Min(r, rc * Mathf.Cos(rel) - Mathf.Sqrt(q));
        }
        r -= Mathf.Max(0, bev - (z - d.Z0)) + Mathf.Max(0, bev - (d.Z1 - z));
        return r;
    }

    static void Cylinder(MeshKit k, Dim d, bool big)
    {
        k.Mat(big ? WeaponMat.Gunmetal : WeaponMat.Stainless);
        float gold = d.CylR - 0.0006f, zEnd = d.Z0 + d.CylLen * 0.64f;
        k.Radial((a, z) => FluteR(d, a, z), d.Z0, d.Z1, 0, 0, 200, 44, big ? (a, z) => z < zEnd && FluteR(d, a, z) < gold && z > d.Z0 + 0.0015f : null, big ? WeaponMat.Gold : null);
        k.HoleDisc(d.Z0, -1, a => FluteR(d, a, d.Z0), 5, d.Circle, d.ChamberR, 0, 0);
        k.HoleDisc(d.Z1, 1, a => FluteR(d, a, d.Z1), 5, d.Circle, d.ChamberR, 0, 0);
        k.Mat(WeaponMat.StainlessMatte);
        k.Ao = 0.30f;
        for (int i = 0; i < 5; i++)
        {
            float a = Mathf.Pi * 0.5f + i * Fifth;
            k.Lathe(P(d.Z1, d.ChamberR, d.Z0, d.ChamberR), Mathf.Cos(a) * d.Circle, Mathf.Sin(a) * d.Circle, 30, 0);
        }
        k.Ao = 1;
        // extractor star and ratchet
        k.Cyl(d.Z1 - 0.001f, d.Z1 + 0.0009f, d.Circle - d.ChamberR + 0.0012f, 0, 0, 5, 0.0003f);
        k.Cyl(d.Z1, d.Z1 + 0.0020f, 0.0042f, 0, 0, 10, 0.0004f);
        k.Mat(WeaponMat.Dark);
        for (int i = 0; i < 5; i++)
        {
            k.Push(new Transform3D(new Basis(new Vector3(0, 0, 1), i * Fifth + 0.12f), Vector3.Zero));
            k.Box(0, d.CylR - 0.0004f, d.Z1 - 0.0105f, 0.0046f, 0.0010f, 0.0062f, 0.0003f);
            k.Pop();
        }
        if (big)
        {
            k.Mat(WeaponMat.Gold);
            k.Tube(d.Z1 - 0.0052f, d.Z1 - 0.0022f, d.CylR + 0.0007f, d.CylR - 0.002f, 0, 0, 56, 0.0006f);
            k.Tube(d.Z1 - 0.0205f, d.Z1 - 0.0185f, d.CylR + 0.0005f, d.CylR - 0.002f, 0, 0, 56, 0.0005f);
        }
    }

    static void Crane(MeshKit k, Dim d, bool big, Vector3 axis)
    {
        k.Mat(big ? WeaponMat.Gunmetal : WeaponMat.Stainless);
        float z0 = d.Z0 - 0.0115f, z1 = d.Z0 - 0.0012f;
        k.Extrude(MeshKit.Plane.Front, Capsule(Vector2.Zero, new Vector2(axis.X, axis.Y), 0.0060f, 0.0088f), z0, z1, 0.0012f, 1);
        k.Cyl(z0 - 0.006f, z1, 0.0062f, 0, 0, 24);
        k.Mat(WeaponMat.StainlessMatte).Cyl(d.Z0 - 0.052f, d.Z0 + 0.002f, 0.0034f, axis.X, axis.Y, 18);
        k.Mat(big ? WeaponMat.Gold : WeaponMat.StainlessMatte).Cyl(d.Z0 - 0.053f, d.Z0 - 0.042f, 0.0044f, axis.X, axis.Y, 18, 0.0008f);
    }

    static List<Vector2> Capsule(Vector2 a, Vector2 b, float ra, float rb)
    {
        var o = new List<Vector2>();
        float dir = (b - a).Angle();
        for (int i = 0; i <= 12; i++) { float t = dir + Mathf.Pi * 0.5f + i / 12f * Mathf.Pi; o.Add(a + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * ra); }
        for (int i = 0; i <= 12; i++) { float t = dir - Mathf.Pi * 0.5f + i / 12f * Mathf.Pi; o.Add(b + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * rb); }
        return o;
    }

    static void Hammer(MeshKit k, bool big)
    {
        k.Mat(big ? WeaponMat.Gold : WeaponMat.StainlessMatte);
        k.Extrude(MeshKit.Plane.Side, MeshKit.Spline(P(-0.0060f, -0.012f, 0.0050f, -0.012f, 0.0066f, 0.004f, 0.0100f, 0.0150f, 0.0195f, 0.0190f, 0.0270f, 0.0170f, 0.0275f, 0.0200f,
            0.0190f, 0.0245f, 0.0060f, 0.0240f, -0.0040f, 0.0215f, -0.0072f, 0.0150f), 3, true), -0.0042f, 0.0042f, 0.0011f, 2, 0.0009f);
        k.Mat(big ? WeaponMat.Gunmetal : WeaponMat.Stainless);
        for (int i = 0; i < 4; i++) k.Box(0, 0.0237f - i * 0.0010f, 0.0170f + i * 0.0026f, 0.0088f, 0.0014f, 0.0012f, 0.0004f);
    }

    static void Loader(MeshKit k, Dim d, bool big)
    {
        // origin on the cylinder axis at the rear face, body behind the case heads
        k.Mat(big ? WeaponMat.BlackSteel : WeaponMat.Polymer);
        k.Cyl(0.0035f, 0.0150f, d.Circle + d.ChamberR * 0.75f, 0, 0, 40, 0.0014f);
        k.Mat(big ? WeaponMat.Gold : WeaponMat.BareSteel).Cyl(0.0150f, 0.0185f, d.Circle * 0.8f, 0, 0, 32, 0.0008f);
        k.Mat(big ? WeaponMat.BlackSteel : WeaponMat.Polymer).Radial((a, z) => 0.0085f + 0.0006f * Mathf.Sin(a * 14f), 0.0180f, 0.0400f, 0, 0, 84, 3);
        k.Cyl(0.0390f, 0.0410f, 0.0086f, 0, 0, 28, 0.0008f);
    }

    static void Frame(MeshKit k, Dim d, bool big)
    {
        var steel = big ? WeaponMat.Gunmetal : WeaponMat.Stainless;
        var matte = big ? WeaponMat.BlackSteel : WeaponMat.StainlessMatte;
        float w = d.HalfW, zf = d.Z0 - 0.0165f, low = d.CylY - d.CylR - 0.0014f;
        k.Mat(steel);
        // frame around the cylinder window
        k.Extrude(MeshKit.Plane.Side, P(zf, d.Strap0, zf, d.Strap1, d.Z1 + 0.006f, d.Strap1, d.Z1 + 0.0170f, d.Strap1 - 0.004f, d.Z1 + 0.0170f, d.Strap0), -w, w, 0.0022f, 2);
        var rear = MeshKit.Spline(P(d.Z1 + 0.0150f, d.Strap1 - 0.0012f, d.Z1 + 0.0168f, d.CylY + 0.0230f, d.Z1 + 0.0225f, d.CylY + 0.0120f, d.Z1 + 0.0340f, d.CylY + 0.0030f, 0.0020f, 0.0600f, 0.0140f, 0.0590f,
            0.0245f, 0.0535f, 0.0298f, 0.0440f, 0.0278f, 0.0330f, 0.0190f, 0.0200f), 5);
        rear.AddRange(P(-0.0320f, 0.0140f, d.Z1 + 0.0026f, 0.0200f, d.Z1 + 0.0026f, d.Strap1 - 0.0012f));
        k.Extrude(MeshKit.Plane.Side, rear, -w - 0.0006f, w + 0.0006f, 0.0036f, 4, 0.0030f);
        // side plate seam
        for (int s = -1; s <= 1; s += 2)
            k.Extrude(MeshKit.Plane.Side, MeshKit.Spline(P(d.Z1 + 0.0080f, 0.0250f, d.Z1 + 0.0090f, d.CylY - 0.0030f, d.Z1 + 0.0220f, d.CylY - 0.0040f, -0.0060f, 0.0520f, 0.0130f, 0.0500f, 0.0205f, 0.0420f, 0.0140f, 0.0260f, -0.0100f, 0.0200f), 5, true), s * w, s * (w + 0.0011f), 0.0007f);
        k.Extrude(MeshKit.Plane.Side, P(zf, low, d.Z1 + 0.004f, low, d.Z1 + 0.004f, 0.0190f, -0.0620f, 0.0225f, -0.0960f, 0.0265f, zf, low - 0.0075f), -w, w, 0.0022f, 2);
        k.Span(-w, w, low - 0.006f, d.Strap1 - 0.0008f, zf, d.Z0 - 0.0125f, 0.0016f);
        k.Span(0.0005f, w, low - 0.004f, d.Strap1 - 0.0012f, zf + 0.002f, d.Z0 - 0.0014f, 0.0012f);
        k.Cyl(d.Z1 + 0.0026f, d.Z1 + 0.0115f, d.CylR * 0.985f, 0, d.CylY, 48, 0.0030f);      // recoil shield
        // trigger guard
        k.Mat(steel).Ribbon(MeshKit.Plane.Side, P(-0.0960f, 0.0270f, -0.0990f, 0.0150f, -0.0960f, 0.0000f, -0.0820f, -0.0080f, -0.0620f, -0.0080f, -0.0440f, -0.0040f, -0.0320f, 0.0040f, -0.0270f, 0.0160f), 0.0050f, -0.0062f, 0.0062f, 0.0014f, 5);
        // cylinder latch, side plate screws
        k.Mat(matte).Extrude(MeshKit.Plane.Side, Capsule(new Vector2(d.Z1 + 0.0130f, d.CylY - 0.0120f), new Vector2(d.Z1 + 0.0270f, d.CylY - 0.0175f), 0.0052f, 0.0042f), -w - 0.0050f, -w, 0.0012f);
        for (int i = 0; i < 4; i++) k.Box(-w - 0.0052f, d.CylY - 0.0120f - i * 0.0013f, d.Z1 + 0.0130f + i * 0.0034f, 0.0010f, 0.0078f, 0.0012f, 0.0004f);
        k.Mat(big ? WeaponMat.Gold : matte);
        k.Screw(w + 0.0005f, 0.0360f, -0.0330f, 0.0030f, 0.0009f, 1, WeaponMat.Dark); k.Screw(w + 0.0005f, 0.0300f, 0.0100f, 0.0030f, 0.0009f, 1, WeaponMat.Dark);
        k.Screw(w + 0.0002f, 0.0300f, -0.0840f, 0.0030f, 0.0009f, 1, WeaponMat.Dark); k.Screw(-w - 0.0005f, 0.0300f, 0.0100f, 0.0030f, 0.0009f, -1, WeaponMat.Dark);

        Barrel(k, d, big, steel, matte);

        // rear sight
        float zs = d.Z1 + 0.0140f, top = d.Strap1;
        k.Mat(WeaponMat.BlackSteel);
        k.Span(-0.0058f, 0.0058f, top - 0.001f, top + 0.0024f, d.Z1 - 0.022f, zs, 0.0007f);
        k.Span(-0.0095f, 0.0095f, top - 0.0006f, d.SightY - 0.0044f, zs - 0.0042f, zs, 0.0005f);
        k.Span(-0.0095f, -0.0021f, top, d.SightY, zs - 0.0038f, zs, 0.0004f);
        k.Span(0.0021f, 0.0095f, top, d.SightY, zs - 0.0038f, zs, 0.0004f);
        k.Mat(big ? WeaponMat.DotGold : WeaponMat.Dot);
        k.Span(-0.0031f, -0.0025f, d.SightY - 0.0042f, d.SightY - 0.0006f, zs - 0.001f, zs + 0.0001f, 0);
        k.Span(0.0025f, 0.0031f, d.SightY - 0.0042f, d.SightY - 0.0006f, zs - 0.001f, zs + 0.0001f, 0);
        k.Span(-0.0031f, 0.0031f, d.SightY - 0.0048f, d.SightY - 0.0042f, zs - 0.001f, zs + 0.0001f, 0);

        // one-piece rubber grip with finger grooves
        k.Mat(WeaponMat.Rubber);
        var grip = MeshKit.Spline(P(-0.0310f, 0.0180f, -0.0275f, 0.0080f, -0.0225f, 0.0030f, -0.0245f, -0.0050f, -0.0185f, -0.0130f, -0.0135f, -0.0185f, -0.0155f, -0.0265f, -0.0090f, -0.0350f, -0.0045f, -0.0405f,
            -0.0060f, -0.0490f, 0.0010f, -0.0600f, 0.0080f, -0.0690f, 0.0300f, -0.0730f, 0.0470f, -0.0660f, 0.0480f, -0.0560f, 0.0400f, -0.0340f, 0.0310f, -0.0120f, 0.0255f, 0.0080f, 0.0270f, 0.0240f, 0.0330f, 0.0380f,
            0.0320f, 0.0460f, 0.0220f, 0.0440f, 0.0080f, 0.0330f, -0.0150f, 0.0260f), 4, true);
        k.Extrude(MeshKit.Plane.Side, grip, -0.0180f, 0.0180f, 0.0125f, 6, 0.0085f, true, true, 0.0003f, 50f);
        k.Mat(big ? WeaponMat.Gold : WeaponMat.StainlessMatte);
        for (int s = -1; s <= 1; s += 2)
        {
            k.Screw(s * 0.0178f, -0.0050f, 0.0050f, big ? 0.0062f : 0.0040f, 0.0009f, s, WeaponMat.Dark);
            if (big) { k.Mat(WeaponMat.Gold).SideText("5000", s * 0.0181f, -0.0260f, s > 0 ? 0.0240f : -0.0010f, s, 0.0070f, 0.0011f, 0.0004f); }
        }
        k.Mat(big ? WeaponMat.Gold : matte).Extrude(MeshKit.Plane.Top, Capsule(new Vector2(0, 0.0200f), new Vector2(0, 0.0360f), 0.0085f, 0.0085f), -0.0745f, -0.0700f, 0.0010f);
    }

    static void Barrel(MeshKit k, Dim d, bool big, Material steel, Material matte)
    {
        float y = d.BoreY, zb = d.BarrelBack, zm = d.Muzzle, br = d.BarrelR;
        if (!big)
        {
            // round barrel with a full underlug
            float lw = 0.0094f, lug = y - 0.0415f;
            var c = new List<Vector2>();
            for (int i = 0; i <= 26; i++) { float a = Mathf.DegToRad(-44f + 268f * i / 26f); c.Add(new Vector2(br * Mathf.Cos(a), y + br * Mathf.Sin(a))); }
            for (int i = 0; i <= 10; i++) { float a = Mathf.Pi + Mathf.Pi * i / 10f; c.Add(new Vector2(lw * Mathf.Cos(a), lug + lw + lw * Mathf.Sin(a))); }
            k.Mat(steel).Extrude(MeshKit.Plane.Front, c, zm, zb, 0.0020f, 2, -1, true, false, 0.0012f, 38f);
            // ventilated rib
            float r0 = y + 0.0165f, r1 = y + 0.0212f;
            k.Span(-0.0040f, 0.0040f, r0, r1, zm + 0.001f, zb - 0.002f, 0.0008f);
            for (int i = 0; i < 6; i++) { float z = Mathf.Lerp(zm + 0.0065f, zb - 0.010f, i / 5f); k.Span(-0.0033f, 0.0033f, y + br - 0.001f, r0 + 0.001f, z - 0.0055f, z + 0.0055f, 0.0010f); }
            k.Mat(matte);
            for (int i = 0; i < 30; i++) k.Span(-0.0032f, 0.0032f, r1 - 0.0004f, r1 + 0.0004f, zm + 0.044f + i * 0.0038f, zm + 0.0458f + i * 0.0038f, 0.0003f);
            // three-chamber brake
            k.Mat(steel);
            k.Barrel(d.Tip, d.Tip + 0.0085f, 0.0160f, d.Bore + 0.0012f, 0.0084f, 0, y, 44, 0.0016f);
            k.Bore(d.Tip + 0.008f, 0.06f, d.Bore, 0, y);
            for (int i = 1; i < 3; i++) k.Cyl(d.Tip + i * 0.0140f, d.Tip + 0.0085f + i * 0.0140f, 0.0160f, 0, y, 44, 0.0012f);
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.Pi * 0.25f + i * Mathf.Pi * 0.5f;
                k.Push(new Transform3D(new Basis(new Vector3(0, 0, 1), a), new Vector3(0, y, 0)));
                k.Span(0.0095f, 0.0150f, -0.0042f, 0.0042f, d.Tip + 0.004f, zm + 0.001f, 0.0008f);
                k.Pop();
            }
            k.Mat(matte).Cyl(d.Tip + 0.008f, zm + 0.001f, 0.0104f, 0, y, 32, 0);
            k.SideText(".500 MAGNUM", 0.0090f, y - 0.0210f, zm + 0.1060f, 1, 0.0066f, 0.0008f, 0.0003f);
            k.SideText("FIVE SHOT", -0.0090f, y - 0.0210f, zm + 0.0550f, -1, 0.0066f, 0.0008f, 0.0003f);
            Front(0.0036f, r1, zm + 0.0060f, WeaponMat.DotRed);
        }
        else
        {
            // slab-sided heavy barrel, chamfered top and bottom
            float hw = 0.0180f, t = y + 0.0200f, b = y - 0.0440f;
            var c = P(-hw, b + 0.010f, -hw, t - 0.009f, -hw + 0.009f, t, hw - 0.009f, t, hw, t - 0.009f, hw, b + 0.010f, hw - 0.010f, b, -hw + 0.010f, b);
            k.Mat(steel).Extrude(MeshKit.Plane.Front, c, zm, zb, 0.0024f, 1, -1, true, false, 0.0014f);
            // brace collars, bolted
            for (int i = 0; i < 3; i++)
            {
                float z = Mathf.Lerp(zm + 0.0150f, zb - 0.0120f, i / 2f);
                k.Mat(matte).Extrude(MeshKit.Plane.Front, Grow(c, 0.0032f), z - 0.0075f, z + 0.0075f, 0.0014f, 1, -1, true, true, 0.0014f);
                k.Mat(WeaponMat.Gold);
                for (int s = -1; s <= 1; s += 2) { k.Screw(s * (hw + 0.0031f), y + 0.0030f, z, 0.0032f, 0.0012f, s, WeaponMat.Dark); k.Screw(s * (hw + 0.0031f), b + 0.0170f, z, 0.0032f, 0.0012f, s, WeaponMat.Dark); }
                k.Extrude(MeshKit.Plane.Front, Grow(c, 0.0038f), z - 0.0095f, z - 0.0072f, 0.0006f, 1, -1, true, true, 0.0012f);
                k.Extrude(MeshKit.Plane.Front, Grow(c, 0.0038f), z + 0.0072f, z + 0.0095f, 0.0006f, 1, -1, true, true, 0.0012f);
            }
            // diagonal braces between the collars
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 2; i++)
                {
                    float za = Mathf.Lerp(zm + 0.0150f, zb - 0.0120f, i / 2f) + 0.0095f, zc = Mathf.Lerp(zm + 0.0150f, zb - 0.0120f, (i + 1) / 2f) - 0.0095f;
                    k.Mat(matte).Beam(new Vector3(s * (hw + 0.0008f), b + 0.0150f, za), new Vector3(s * (hw + 0.0008f), y + 0.0060f, zc), 0.0034f, 0.0058f, 0.0008f);
                    k.Beam(new Vector3(s * (hw + 0.0004f), y + 0.0060f, za), new Vector3(s * (hw + 0.0004f), b + 0.0150f, zc), 0.0030f, 0.0058f, 0.0008f);
                    k.Mat(WeaponMat.Gold).Rivet(s * (hw + 0.0024f), (b + 0.0150f + y + 0.0060f) * 0.5f, (za + zc) * 0.5f, 0.0036f, s, 0.0018f);
                }
            // top rib and muzzle
            float r1 = t + 0.0045f;
            k.Mat(matte).Span(-0.0062f, 0.0062f, t - 0.001f, r1, zm + 0.001f, zb - 0.003f, 0.0010f);
            for (int i = 0; i < 26; i++) k.Span(-0.0055f, 0.0055f, r1 - 0.0005f, r1 + 0.0006f, zm + 0.0500f + i * 0.0044f, zm + 0.0522f + i * 0.0044f, 0.0004f);
            k.Mat(steel);
            k.Barrel(d.Tip, d.Tip + 0.0110f, 0.0215f, d.Bore + 0.0020f, 0.0109f, 0, y, 8, 0.0020f);
            k.Bore(d.Tip + 0.0105f, 0.06f, d.Bore, 0, y);
            k.Cyl(d.Tip + 0.0170f, d.Tip + 0.0280f, 0.0215f, 0, y, 8, 0.0016f);
            k.Mat(matte).Cyl(d.Tip + 0.0100f, zm + 0.001f, 0.0140f, 0, y, 32, 0);
            k.Mat(WeaponMat.Gold);
            k.Tube(d.Tip - 0.0010f, d.Tip + 0.0022f, d.Bore + 0.0052f, d.Bore + 0.0022f, 0, y, 40, 0.0008f);
            k.Tube(d.Tip + 0.0320f, d.Tip + 0.0370f, 0.0180f, 0.0130f, 0, y, 40, 0.0010f);
            k.Extrude(MeshKit.Plane.Front, Grow(c, 0.0008f), zm + 0.0008f, zm + 0.0034f, 0.0006f, 1, -1, true, true, 0.0012f);
            Front(0.0040f, r1, zm + 0.0060f, WeaponMat.DotGold);
        }

        void Front(float w, float rib, float z, Material insert)
        {
            k.Mat(WeaponMat.BlackSteel).Extrude(MeshKit.Plane.Side, P(z, rib - 0.0005f, z + 0.034f, rib - 0.0005f, z + 0.030f, rib + 0.0010f, z + 0.0120f, d.SightY, z + 0.0050f, d.SightY, z + 0.001f, rib + 0.002f), -w * 0.5f, w * 0.5f, 0.0004f);
            // coloured insert on the ramp facing the shooter
            Vector2 p0 = new(z + 0.0126f, d.SightY - 0.0002f), p1 = new(z + 0.0230f, Mathf.Lerp(d.SightY, rib + 0.0010f, 0.61f));
            k.Mat(insert).Beam(new Vector3(0, p0.Y, p0.X), new Vector3(0, p1.Y, p1.X), w * 0.62f, 0.0007f, 0.0001f);
        }
    }

    static List<Vector2> Grow(Vector2[] c, float g)
    {
        // convex outline: push every edge out by g and re-intersect
        var o = new List<Vector2>();
        int n = c.Length;
        Vector2 mid = Vector2.Zero; foreach (var p in c) mid += p; mid /= n;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = c[(i - 1 + n) % n], b = c[i], e = c[(i + 1) % n];
            Vector2 n0 = (b - a).Orthogonal().Normalized(), n1 = (e - b).Orthogonal().Normalized();
            if (n0.Dot(b - mid) < 0) n0 = -n0;
            if (n1.Dot(b - mid) < 0) n1 = -n1;
            o.Add(b + (n0 + n1) * g / (1 + n0.Dot(n1)));
        }
        return o;
    }

    // ------------------------------------------------------------------------------- animation

    Transform3D Chamber(int i, float spin, float dz)
    {
        float a = Mathf.Pi * 0.5f + i * Fifth + spin;
        return new Transform3D(new Basis(new Vector3(0, 0, 1), a), _axis + new Vector3(Mathf.Cos(a) * _d.Circle, Mathf.Sin(a) * _d.Circle, _d.Z1 + 0.0013f + dz));
    }

    public override WeaponPose Pose(in WeaponAnim a)
    {
        float r = a.Reload;
        bool reloading = r >= 0f;
        float T = Mathf.Min(0.36f, a.ShotInterval > 0 ? a.ShotInterval * 0.95f : 0.36f);
        float u = a.ShotCount > 0 ? a.SinceShot / T : 2f;

        // The hammer drops with the shot, then hammer and cylinder advance together for the next one.
        float index = S(u, 0.34f, 0.86f);
        float spin = -(a.ShotCount - 1 + index) * Fifth;
        bool ready = a.Rounds > 0;
        float cock = ready || reloading ? S(u, 0.36f, 0.95f) : 0f;
        if (reloading) cock = Mathf.Max(ready ? 1f - S(r, 0.0f, 0.06f) : 0f, S(r, 0.90f, 0.985f));
        _hammer.Rotation = new Vector3(0.66f * cock - 0.02f, 0, 0);
        _trigger.Rotation = new Vector3(-0.30f * a.Trigger - 0.05f * cock, 0, 0);
        _cyl.Rotation = new Vector3(0, 0, spin);

        var pose = new WeaponPose { RightHand = RightHold, RightCurl = 0.70f, LeftHand = LeftHold, LeftCurl = 0.64f, RootOffset = Transform3D.Identity };
        if (!reloading)
        {
            _crane.Rotation = Vector3.Zero;
            _loader.Visible = _empties.Visible = false;
            _rounds.Visible = true;
            for (int i = 0; i < 5; i++) _rounds.Multimesh.SetInstanceTransform(i, Chamber(i, spin, 0));
            return pose;
        }

        float open = S(r, 0.10f, 0.185f) * (1f - EaseIn(r, 0.775f, 0.845f));
        _crane.Rotation = new Vector3(0, 0, Mathf.DegToRad(96f) * open);

        // empties: pushed out by the extractor star, then they fall clear
        float push = S(r, 0.275f, 0.31f), fall = L(r, 0.305f, 0.42f), relax = S(r, 0.35f, 0.40f);
        bool loaded = r >= 0.44f;
        _empties.Visible = r > 0.26f && fall < 1f;
        _rounds.Visible = r <= 0.26f || loaded;
        if (_empties.Visible)
            for (int i = 0; i < 5; i++)
            {
                float f = fall * (1f + 0.13f * i), side = (i - 2) * 0.5f;
                var x = Chamber(i, spin, 0.027f * push + 0.10f * f + 0.42f * f * f);
                x.Origin += new Vector3(0.05f * side * f, (0.04f - 0.03f * i) * f, 0);
                x.Basis = new Basis(new Vector3(1, 0.3f * side, 0).Normalized(), (1.6f + 0.7f * i) * f * f) * x.Basis;
                _empties.Multimesh.SetInstanceTransform(i, x);
            }

        // speed loader with five fresh rounds; its offsets are given in rig axes around the opened cylinder
        Transform3D crane = _crane.Transform, toCrane = crane.AffineInverse();
        var seat = new Transform3D(Basis.Identity, _axis + new Vector3(0, 0, _d.Z1));
        Transform3D rigSeat = crane * seat, toSeat = seat.AffineInverse();
        Span<PoseKey> lk = stackalloc PoseKey[]
        {
            new(0.44f, TR(-0.10f, -0.27f, 0.15f, -30f, 20f, 0)), new(0.575f, TR(-0.006f, -0.006f, 0.088f, -4f, 4f, 0)), new(0.605f, TR(0, 0, 0.068f)), new(0.65f, Transform3D.Identity), new(1f, Transform3D.Identity),
        };
        Transform3D load = Track(r, lk);
        Transform3D tool = Mix(load, TR(-0.15f, -0.26f, 0.13f, -20f, 20f, -30f), S(r, 0.69f, 0.80f));
        Transform3D Place(Transform3D o) => toCrane * new Transform3D(o.Basis * rigSeat.Basis, rigSeat.Origin + o.Origin);
        if (_rounds.Visible)
        {
            Transform3D carried = loaded ? Place(load) * toSeat : Transform3D.Identity;
            for (int i = 0; i < 5; i++) _rounds.Multimesh.SetInstanceTransform(i, carried * Chamber(i, spin, 0));
        }
        _loader.Visible = loaded && r < 0.80f;
        _loader.Transform = Place(tool);

        // left hand: opens the cylinder, strikes the ejector rod, fetches the loader, closes the cylinder
        float mid = (_d.Z0 + _d.Z1) * 0.5f, R = _d.CylR;
        Transform3D onCyl = new(Basis.Identity, crane * _axis);
        Transform3D cradle = onCyl * Hand(new Vector3(-R - 0.002f, -0.004f, mid), new Vector3(0.10f, 0.62f, -0.78f), new Vector3(-0.97f, -0.10f, 0.05f));
        Transform3D eject = onCyl * Hand(new Vector3(0.002f, -0.012f, _d.Z0 - 0.056f + 0.024f * push * (1f - relax)), new Vector3(0.75f, 0.60f, 0.15f), new Vector3(-0.05f, 0.1f, -1f));
        Transform3D knob = new Transform3D(tool.Basis, rigSeat.Origin + tool.Origin) * Hand(new Vector3(-0.006f, -0.014f, 0.038f), new Vector3(0.40f, 0.55f, -0.73f), new Vector3(-0.42f, -0.62f, 0.55f));
        Span<PoseKey> hands = stackalloc PoseKey[]
        {
            new(0f, LeftHold, 0.64f), new(0.095f, cradle, 0.5f), new(0.19f, cradle, 0.5f), new(0.265f, eject, 0.25f), new(0.335f, eject, 0.25f), new(0.45f, knob, 0.62f),
            new(0.695f, knob, 0.62f), new(0.715f, knob, 0.35f), new(0.775f, cradle, 0.42f), new(0.845f, cradle, 0.42f), new(0.95f, LeftHold, 0.64f), new(1f, LeftHold, 0.64f),
        };
        pose.LeftHand = Track(r, hands, out pose.LeftCurl);

        Span<PoseKey> root = stackalloc PoseKey[]
        {
            new(0f, Transform3D.Identity), new(0.12f, TR(-0.030f, 0.055f, 0.000f, 14f, -8f, 10f)), new(0.27f, TR(-0.050f, 0.085f, -0.030f, 58f, -10f, 14f)), new(0.305f, TR(-0.050f, 0.076f, -0.030f, 61f, -10f, 14f)),
            new(0.38f, TR(-0.050f, 0.084f, -0.030f, 58f, -10f, 14f)), new(0.54f, TR(-0.012f, 0.064f, -0.030f, -13f, -36f, 6f)), new(0.63f, TR(-0.012f, 0.064f, -0.032f, -14f, -37f, 6f)),
            new(0.660f, TR(-0.008f, 0.060f, -0.038f, -15f, -38f, 6f)), new(0.78f, TR(-0.020f, 0.055f, -0.020f, -4f, -20f, 6f)), new(0.85f, TR(-0.018f, 0.045f, 0.004f, 5f, -4f, -10f)), new(1f, Transform3D.Identity),
        };
        pose.RootOffset = Track(r, root);
        return pose;
    }
}
