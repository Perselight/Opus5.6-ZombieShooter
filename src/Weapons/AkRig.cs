using System;
using System.Collections.Generic;
using Godot;
using static Nightglass.RigMath;

namespace Nightglass;

/// <summary>AK-47 with walnut furniture, and the heavier .50 variant with black furniture, thick barrel and large brake.</summary>
public sealed partial class AkRig : BuiltRig
{
    readonly record struct Dim(float W, float Bot, float Top, float Cover, float Front, float BoreY, float BarrelR, float Muzzle, float Tip, float GasY, float GasR, float SightY, float PostZ, float MagZ, float MagHalf, float MagW, float Travel);

    static readonly Dim Std = new(0.0158f, 0.0400f, 0.0780f, 0.1045f, -0.2050f, 0.0765f, 0.0076f, -0.6000f, -0.6270f, 0.1015f, 0.0096f, 0.1290f, -0.5480f, -0.1370f, 0.0290f, 0.0128f, 0.088f);
    static readonly Dim Big = new(0.0195f, 0.0350f, 0.0820f, 0.1130f, -0.2320f, 0.0790f, 0.0142f, -0.6300f, -0.7450f, 0.1110f, 0.0118f, 0.1410f, -0.5850f, -0.1500f, 0.0400f, 0.0178f, 0.104f);

    const float Rake = 22f;
    readonly bool _h;
    readonly Dim _d;
    readonly MeshInstance3D _bolt, _mag, _top, _trigger;
    readonly Transform3D _right, _left, _magHold, _handleHold;
    readonly Vector3 _lug;

    public AkRig(bool heavy)
    {
        _h = heavy;
        _d = heavy ? Big : Std;
        var d = _d;
        Id = heavy ? WeaponId.Ak50 : WeaponId.Ak47;
        string key = heavy ? "ak50." : "ak47.";
        Part(this, "Body", Cached(key + "body", k => { Receiver(k, d, heavy); Front(k, d, heavy); Furniture(k, d, heavy); }));
        _bolt = Part(this, "BoltCarrier", Cached(key + "bolt", k => Bolt(k, d)));
        _mag = Part(this, "Magazine", Cached(key + "mag", k => Magazine(k, d, heavy)));
        _top = Part(_mag, "TopRound", Cached(key + "top", k => Cartridge.Round(k, Cartridge.Of(Id), 18)), new Vector3(heavy ? 0.0030f : 0.0022f, d.Bot + 0.0215f, d.MagZ + d.MagHalf - 0.006f), false);
        _trigger = Part(this, "Trigger", Cached(key + "trigger", k => { k.Mat(WeaponMat.Park); TriggerBlade(k, 0.0260f, 0.0070f); }), new Vector3(0, d.Bot - 0.002f, -0.0500f), false);
        _lug = new Vector3(0, d.Bot + 0.006f, d.MagZ - d.MagHalf);
        _right = RightGrip(heavy ? 0.0165f : 0.0150f, Rake, 0.000f, 0.010f);
        float hy = heavy ? 0.0290f : 0.0405f, hz = heavy ? -0.350f : -0.320f;
        _left = Hand(new Vector3(-0.0105f, hy, hz), new Vector3(0.72f, -0.336f, -0.61f), new Vector3(-0.42f, -0.90f, 0.0f));
        _magHold = Hand(new Vector3(-d.MagW - 0.001f, d.Bot - 0.078f, d.MagZ - (heavy ? 0.004f : 0.014f)), new Vector3(0.10f, -0.06f, -0.98f), new Vector3(-0.98f, -0.12f, -0.05f));
        _handleHold = Hand(new Vector3(d.W + 0.030f, d.Top + 0.012f, -0.1520f), new Vector3(-0.62f, -0.10f, -0.78f), new Vector3(0.42f, 0.82f, -0.40f));
        MuzzlePoint = new Vector3(0, d.BoreY, d.Tip - 0.001f);
        SightPoint = new Vector3(0, d.SightY, heavy ? -0.178f : -0.166f);
        EyeRelief = 0.20f;
        EjectPoint = new Vector3(d.W + 0.002f, d.Top + 0.012f, -0.120f);
        EjectsCases = true;
        HipOffset = heavy ? new Vector3(0.130f, -0.188f, -0.255f) : new Vector3(0.125f, -0.175f, -0.255f);
    }

    // ------------------------------------------------------------------------------- geometry

    /// <summary>Half-round dust cover section between two angles, as a closed shell.</summary>
    static List<Vector2> CoverShell(in Dim d, float deg0, float deg1, float grow, float wall = 0.0016f)
    {
        var o = new List<Vector2>(); var inner = new List<Vector2>();
        float h = d.Cover - d.Top + grow, w = d.W - 0.0004f + grow;
        for (int i = 0; i <= 26; i++)
        {
            float a = Mathf.DegToRad(Mathf.Lerp(deg0, deg1, i / 26f)), c = Mathf.Cos(a), s = Mathf.Max(0, Mathf.Sin(a));
            var p = new Vector2(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.72f), Mathf.Pow(s, 0.80f));
            o.Add(new Vector2(p.X * w, d.Top + p.Y * h));
            inner.Add(new Vector2(p.X * (w - wall), d.Top + p.Y * (h - wall)));
        }
        inner.Reverse(); o.AddRange(inner);
        return o;
    }

    static void Receiver(MeshKit k, Dim d, bool h)
    {
        var steel = h ? WeaponMat.BlackSteel : WeaponMat.Park;
        const float rear = 0.0540f, p0 = -0.0700f; float p1 = d.Front + 0.0130f;
        k.Mat(steel);
        k.Extrude(MeshKit.Plane.Side, P(d.Front, d.Bot, d.Front, d.Top, rear, d.Top, rear, d.Bot + 0.006f, rear - 0.010f, d.Bot), -d.W, d.W, 0.0016f, 2, -1, true, true, 0.0016f);
        k.Span(-d.W + 0.0006f, d.W - 0.0006f, d.Top - 0.001f, d.Cover - 0.0035f, d.Front, p1, 0.0014f);         // trunnion
        k.Extrude(MeshKit.Plane.Front, CoverShell(d, 0, 180, 0), p0, rear - 0.002f, 0.0010f);
        k.Extrude(MeshKit.Plane.Front, CoverShell(d, 34, 180, 0), p1, p0, 0.0006f, 1, -1, true, false);
        k.Extrude(MeshKit.Plane.Front, CoverShell(d, 0, 180, -0.0006f).GetRange(0, 27), rear - 0.0045f, rear - 0.0025f, 0.0006f);
        k.EdgeWear = 0.62f;
        for (int i = 0; i < (h ? 5 : 4); i++) k.Extrude(MeshKit.Plane.Front, CoverShell(d, 14, 166, 0.0011f, 0.0020f), 0.0320f - i * 0.0200f, 0.0385f - i * 0.0200f, 0.0010f, 2);
        k.EdgeWear = 1f;
        k.Span(-0.0045f, 0.0045f, d.Top + 0.0060f, d.Top + 0.0140f, rear - 0.004f, rear + 0.0030f, 0.0010f);
        k.Mat(WeaponMat.Dark).Span(-d.W + 0.0018f, d.W - 0.0018f, d.Top - 0.004f, d.Top + 0.0008f, p1, rear - 0.004f, 0);
        for (int s = -1; s <= 1; s += 2)
        {
            k.Mat(steel);
            float x = s * d.W;
            // rails, magazine well stamping, rivets
            k.Span(x - s * 0.001f, x + s * 0.0009f, d.Top - 0.0040f, d.Top - 0.0008f, d.Front + 0.004f, rear - 0.003f, 0.0005f);
            k.Extrude(MeshKit.Plane.Side, MeshKit.Spline(P(d.MagZ - 0.016f, d.Bot + 0.0120f, d.MagZ - 0.016f, d.Bot + 0.0250f, d.MagZ + 0.016f, d.Bot + 0.0250f, d.MagZ + 0.016f, d.Bot + 0.0120f), 5, true), x - s * 0.001f, x + s * 0.0010f, 0.0008f);
            k.Mat(h ? WeaponMat.Gunmetal : WeaponMat.Blued);
            foreach (var (z, y) in new[] { (d.Front + 0.0100f, d.Bot + 0.008f), (d.Front + 0.0100f, d.Top - 0.010f), (d.Front + 0.0230f, d.Bot + 0.008f), (rear - 0.0100f, d.Bot + 0.012f), (rear - 0.0100f, d.Top - 0.011f), (-0.0150f, d.Bot + 0.006f), (-0.0900f, d.Bot + 0.006f) })
                k.Rivet(x, y, z, 0.0026f, s, 0.0013f);
            k.Screw(x, d.Bot + 0.0125f, -0.0330f, 0.0024f, 0.0007f, s); k.Screw(x, d.Bot + 0.0145f, -0.0560f, 0.0024f, 0.0007f, s);
        }
        // selector lever on the right
        k.Mat(h ? WeaponMat.Gunmetal : WeaponMat.Blued).Extrude(MeshKit.Plane.Side, P(0.0150f, d.Top - 0.0080f, 0.0150f, d.Top - 0.0200f, 0.0040f, d.Top - 0.0230f, -0.0580f, d.Top - 0.0165f, -0.1080f, d.Top - 0.0100f, -0.1120f, d.Top - 0.0050f, -0.0600f, d.Top - 0.0075f), d.W + 0.0004f, d.W + 0.0026f, 0.0007f);
        k.Screw(d.W + 0.0024f, d.Top - 0.0140f, 0.0060f, 0.0050f, 0.0012f, 1); k.Span(d.W + 0.001f, d.W + 0.0068f, d.Top - 0.0105f, d.Top - 0.0070f, -0.1090f, -0.0960f, 0.0008f);
        // trigger guard and magazine catch
        k.Mat(steel).Ribbon(MeshKit.Plane.Side, P(-0.1000f, d.Bot - 0.001f, -0.0985f, d.Bot - 0.0180f, -0.0900f, d.Bot - 0.0290f, -0.0600f, d.Bot - 0.0320f, -0.0330f, d.Bot - 0.0300f, -0.0230f, d.Bot - 0.0180f), 0.0024f, -0.0068f, 0.0068f, 0.0007f, 5);
        k.Extrude(MeshKit.Plane.Side, P(-0.1050f, d.Bot + 0.001f, -0.0930f, d.Bot + 0.001f, -0.0925f, d.Bot - 0.0150f, -0.0960f, d.Bot - 0.0260f, -0.1010f, d.Bot - 0.0250f, -0.0990f, d.Bot - 0.0130f), -0.0060f, 0.0060f, 0.0009f);
        k.Mat(WeaponMat.Dark).Span(-d.MagW - 0.0008f, d.MagW + 0.0008f, d.Bot - 0.0003f, d.Bot + 0.004f, d.MagZ - d.MagHalf - 0.001f, d.MagZ + d.MagHalf + 0.001f, 0);
        if (h)
        {
            // milled side panels and markings
            for (int s = -1; s <= 1; s += 2)
            {
                k.Mat(WeaponMat.Gunmetal).Span(s * (d.W - 0.001f), s * (d.W + 0.0011f), d.Bot + 0.0045f, d.Bot + 0.0095f, d.Front + 0.034f, -0.1020f, 0.0006f);
                k.Mat(WeaponMat.Paint).SideText(".50", s * (d.W + 0.0002f), s > 0 ? d.Bot + 0.0070f : d.Bot + 0.0200f, s > 0 ? 0.0330f : -0.0560f, s, 0.0110f, 0.0015f, 0.0002f);
                if (s < 0) k.Mat(WeaponMat.PaintRed).SideText("12.7 X 60", s * (d.W + 0.0002f), d.Bot + 0.0046f, -0.0600f, s, 0.0042f, 0.0006f, 0.0002f);
            }
        }
        else
        {
            k.Mat(WeaponMat.Paint).SideText("7.62 X 39", -d.W - 0.0002f, d.Bot + 0.0175f, -0.0620f, -1, 0.0044f, 0.0005f, 0.0001f);
            k.SideText("NG 1947", -d.W - 0.0002f, d.Bot + 0.0095f, -0.0620f, -1, 0.0036f, 0.0005f, 0.0001f);
        }
        // rear sight block, tangent leaf with slider and notch
        float zb = d.Front - 0.004f, zn = h ? -0.1780f : -0.1660f;
        k.Mat(steel).Extrude(MeshKit.Plane.Side, P(zb - 0.0340f, d.BoreY + 0.004f, zb - 0.0340f, d.Cover + 0.0030f, zb - 0.0280f, d.Cover + 0.0065f, zb + 0.0120f, d.Cover + 0.0010f, zb + 0.0120f, d.BoreY + 0.004f), -d.W * 0.86f, d.W * 0.86f, 0.0016f, 2);
        k.Mat(WeaponMat.Blued).Beam(new Vector3(0, d.Cover + 0.0065f, zb - 0.0270f), new Vector3(0, d.SightY - 0.0085f, zn), 0.0150f, 0.0030f, 0.0006f);
        k.Span(-0.0082f, 0.0082f, d.SightY - 0.0110f, d.SightY - 0.0040f, zn - 0.0036f, zn, 0.0005f);
        k.Span(-0.0082f, -0.0019f, d.SightY - 0.0050f, d.SightY, zn - 0.0032f, zn, 0.0004f); k.Span(0.0019f, 0.0082f, d.SightY - 0.0050f, d.SightY, zn - 0.0032f, zn, 0.0004f);
        float zs = Mathf.Lerp(zb - 0.0270f, zn, 0.42f), ys = Mathf.Lerp(d.Cover + 0.0065f, d.SightY - 0.0085f, 0.42f);
        k.Span(-0.0108f, 0.0108f, ys - 0.0030f, ys + 0.0036f, zs - 0.0050f, zs + 0.0050f, 0.0010f);
    }

    static void Front(MeshKit k, Dim d, bool h)
    {
        var steel = h ? WeaponMat.BlackSteel : WeaponMat.Park;
        float y = d.BoreY, br = d.BarrelR;
        k.Mat(steel);
        if (!h)
        {
            k.Lathe(P(d.Muzzle, 0, d.Muzzle, br, -0.4500f, br, -0.4480f, br + 0.0010f, d.Front - 0.03f, br + 0.0022f, d.Front, br + 0.0022f, d.Front, 0), 0, y, 32, 0.0005f);
            // slant brake: the lower lip reaches forward
            float ro = 0.0112f;
            k.Warp = v => v.Z < d.Tip + 0.010f ? new Vector3(v.X, v.Y, v.Z + (v.Y - y + ro) * 0.75f) : v;
            k.Barrel(d.Tip, d.Muzzle + 0.006f, ro, 0.0052f, 0.045f, 0, y, 36, 0.0010f);
            k.Warp = null;
            k.Tube(d.Muzzle + 0.0055f, d.Muzzle + 0.0085f, 0.0104f, 0.006f, 0, y, 32);
            k.Rod(new Vector3(0, y - br - 0.0055f, d.Muzzle + 0.010f), new Vector3(0, y - br - 0.0055f, -0.4000f), 0.0024f, 12);     // cleaning rod
        }
        else
        {
            // fluted heavy barrel
            float z0 = d.Muzzle, z1 = d.PostZ + 0.0350f;
            k.Mat(WeaponMat.Gunmetal).Radial((a, z) =>
            {
                float edge = Mathf.Min(L(z, -0.5000f + 0.040f, -0.5000f + 0.034f), 1f);
                float f = Mathf.PosMod(a, Mathf.Tau / 8f) - Mathf.Tau / 16f;
                return br - 0.0022f * edge * Mathf.Max(0, 1f - Mathf.Pow(f / 0.24f, 2f));
            }, z1, d.Front - 0.02f, 0, y, 120, 44);
            k.Mat(steel).Cyl(z0, z1 + 0.001f, br + 0.0008f, 0, y, 40);
            // three-baffle brake with open sides
            float len = d.Muzzle - d.Tip;
            for (int i = 0; i < 4; i++)
            {
                float z = d.Tip + i * (len - 0.013f) / 3f, g = i == 3 ? 0.0f : 0.0030f - i * 0.0008f;
                k.Extrude(MeshKit.Plane.Front, Octo(0.0235f + g, 0.0172f, y, 0.0065f), z, z + 0.0125f, 0.0014f, 1, -1, true, true, 0.0012f);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                k.Span(-0.0100f, 0.0100f, y + s * 0.0105f, y + s * 0.0168f, d.Tip + 0.003f, d.Muzzle - 0.002f, 0.0012f);
                for (int i = 0; i < 3; i++) k.Beam(new Vector3(s * 0.0150f, y, d.Tip + 0.006f + i * (len - 0.013f) / 3f), new Vector3(s * 0.0205f, y, d.Tip + 0.0200f + i * (len - 0.013f) / 3f), 0.0040f, 0.0290f, 0.0008f);
            }
            k.Barrel(d.Tip - 0.0010f, d.Muzzle, 0.0118f, 0.0074f, 0.06f, 0, y, 36, 0.0008f);
            k.Mat(WeaponMat.PaintRed).Span(-0.0036f, 0.0036f, y + 0.0165f, y + 0.0171f, d.Tip + 0.0500f, d.Tip + 0.0640f, 0.0001f);
        }
        k.Mat(steel);
        // gas block and tube
        float gz = h ? -0.4700f : -0.4550f, gw = h ? 0.0140f : 0.0098f;
        k.Extrude(MeshKit.Plane.Side, P(gz - 0.0150f, y - br - 0.002f, gz - 0.0150f, y + br + 0.004f, gz + 0.0010f, d.GasY + 0.0105f, gz + 0.0250f, d.GasY + 0.0105f, gz + 0.0250f, d.GasY - 0.0060f, gz + 0.0120f, y + 0.002f, gz + 0.0120f, y - br - 0.002f), -gw, gw, 0.0018f, 2);
        k.Cyl(gz + 0.0200f, d.Front - 0.020f, d.GasR, 0, d.GasY, 28);
        for (int i = 0; i < 4; i++) for (int s = -1; s <= 1; s += 2) k.Mat(WeaponMat.Dark).Screw(s * d.GasR * 0.92f, d.GasY + 0.0020f, gz + 0.0330f + i * 0.0085f, 0.0016f, 0.0010f, s);
        k.Mat(steel).Cyl(gz - 0.0190f, gz - 0.0120f, br + 0.0030f, 0, y, 28);
        // front sight: base, tower, protective ears, post
        float pz = d.PostZ, ring = h ? 0.0125f : 0.0112f, cy = d.SightY - 0.0010f;
        k.Cyl(pz - 0.0160f, pz + 0.0170f, br + 0.0044f, 0, y, 32, 0.0012f);
        k.Extrude(MeshKit.Plane.Side, P(pz - 0.0145f, y + br, pz + 0.0150f, y + br, pz + 0.0080f, cy - ring - 0.0010f, pz + 0.0065f, cy - ring + 0.0035f, pz - 0.0065f, cy - ring + 0.0035f, pz - 0.0080f, cy - ring - 0.0010f), h ? -0.0080f : -0.0064f, h ? 0.0080f : 0.0064f, 0.0014f, 2);
        k.Tube(pz - 0.0070f, pz + 0.0070f, ring, ring - 0.0020f, 0, cy, 18, 0.0005f, -78, 62);
        k.Tube(pz - 0.0070f, pz + 0.0070f, ring, ring - 0.0020f, 0, cy, 18, 0.0005f, 118, 258);
        k.Rod(new Vector3(0, cy - ring, pz), new Vector3(0, d.SightY - 0.0065f, pz), 0.0026f, 16);
        k.Rod(new Vector3(0, cy - ring, pz), new Vector3(0, d.SightY, pz), h ? 0.0013f : 0.0011f, 16, 0.0002f);
        k.Mat(WeaponMat.DotRed).Span(-0.0006f, 0.0006f, d.SightY - 0.0036f, d.SightY - 0.0010f, pz + 0.0008f, pz + (h ? 0.00145f : 0.00125f), 0);
        // sling loop
        k.Mat(steel).Ribbon(MeshKit.Plane.Front, P(-gw, y - br + 0.004f, -gw - 0.007f, y - br - 0.001f, -gw - 0.007f, y - br - 0.010f, -gw, y - br - 0.013f), 0.0022f, gz - 0.0020f, gz + 0.0010f, 0.0006f, 4);
    }

    static Vector2[] Octo(float hw, float hh, float y, float c) => P(-hw, y - hh + c, -hw, y + hh - c, -hw + c, y + hh, hw - c, y + hh, hw, y + hh - c, hw, y - hh + c, hw - c, y - hh, -hw + c, y - hh);

    static void Furniture(MeshKit k, Dim d, bool h)
    {
        var grain = h ? WeaponMat.Polymer : WeaponMat.Walnut;
        var steel = h ? WeaponMat.BlackSteel : WeaponMat.Park;
        if (!h)
        {
            k.Mat(grain);
            k.Loft(new MeshKit.Sec[] { new(0.0530f, 0, 0.0600f, 0.0150f, 0.0180f, 4f), new(0.0850f, 0, 0.0540f, 0.0156f, 0.0188f, 3.2f), new(0.1300f, 0, 0.0470f, 0.0168f, 0.0262f, 3f), new(0.2880f, 0, 0.0220f, 0.0195f, 0.0590f, 4f) }, 40, 48, 0.0020f);
            k.Loft(new MeshKit.Sec[] { new(-0.4040f, 0, 0.0680f, 0.0178f, 0.0185f, 3f), new(-0.3300f, 0, 0.0640f, 0.0222f, 0.0232f, 2.8f), new(-0.2500f, 0, 0.0625f, 0.0215f, 0.0232f, 3f), new(-0.2060f, 0, 0.0620f, 0.0176f, 0.0215f, 4f) }, 40, 48, 0.0022f);
            k.Loft(new MeshKit.Sec[] { new(-0.4000f, 0, 0.1010f, 0.0142f, 0.0132f, 2.4f), new(-0.3200f, 0, 0.1020f, 0.0158f, 0.0146f, 2.4f), new(-0.2420f, 0, 0.1020f, 0.0152f, 0.0140f, 2.4f) }, 24, 40, 0.0020f);
            // steel butt plate, ferrules
            k.Mat(steel).Loft(new MeshKit.Sec[] { new(0.2870f, 0, 0.0220f, 0.0198f, 0.0595f, 4f), new(0.2925f, 0, 0.0215f, 0.0196f, 0.0592f, 4f) }, 3, 48, 0.0014f);
            k.Loft(new MeshKit.Sec[] { new(-0.4110f, 0, 0.0690f, 0.0172f, 0.0180f, 3f), new(-0.4010f, 0, 0.0690f, 0.0188f, 0.0196f, 3f) }, 3, 40, 0.0010f);
            k.Loft(new MeshKit.Sec[] { new(-0.4060f, 0, 0.1010f, 0.0150f, 0.0140f, 2.4f), new(-0.3990f, 0, 0.1010f, 0.0152f, 0.0142f, 2.4f) }, 3, 36, 0.0008f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Screw(s * 0.0152f, 0.0560f, 0.0700f, 0.0032f, 0.0009f, s, WeaponMat.Dark);
                k.Mat(WeaponMat.Dark); // cooling slots between the two wooden halves
                for (int i = 0; i < 2; i++) k.Loft(new MeshKit.Sec[] { new(-0.3560f + i * 0.0560f, s * 0.0195f, 0.0800f, 0.0022f, 0.0022f, 2f), new(-0.3260f + i * 0.0560f, s * 0.0195f, 0.0800f, 0.0022f, 0.0022f, 2f) }, 4, 14, 0.0020f);
                k.Mat(steel);
            }
            k.Ribbon(MeshKit.Plane.Side, P(0.2200f, -0.0130f, 0.2200f, -0.0220f, 0.2480f, -0.0290f, 0.2480f, -0.0200f), 0.0026f, -0.0100f, 0.0100f, 0.0006f, 4);
        }
        else
        {
            k.Mat(grain);
            // straight-line stock with raised comb and rubber pad
            var stock = P(0.0530f, d.Top - 0.002f, 0.0900f, d.Top + 0.001f, 0.1300f, d.Top + 0.010f, 0.2700f, d.Top + 0.008f, 0.2760f, -0.0480f, 0.2500f, -0.0500f, 0.1750f, -0.0080f, 0.1050f, 0.0300f, 0.0530f, 0.0400f);
            k.Extrude(MeshKit.Plane.Side, stock, -0.0205f, 0.0205f, 0.0085f, 4, 0.0060f, true, true, 0.0040f);
            k.Mat(WeaponMat.Rubber).Extrude(MeshKit.Plane.Side, P(0.2700f, d.Top + 0.0085f, 0.2920f, d.Top + 0.0060f, 0.2980f, -0.0480f, 0.2750f, -0.0510f), -0.0208f, 0.0208f, 0.0080f, 4, 0.0050f, true, true, 0.0030f);
            k.Mat(WeaponMat.Stipple);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Extrude(MeshKit.Plane.Side, P(0.1400f, d.Top - 0.006f, 0.2560f, d.Top - 0.007f, 0.2600f, -0.0300f, 0.2460f, -0.0340f, 0.1650f, 0.0130f, 0.1300f, 0.0330f), s * 0.0200f, s * 0.0214f, 0.0008f, 1, -1, true, true, 0.0030f);
                k.Mat(WeaponMat.BlackSteel).Screw(s * 0.0202f, 0.0600f, 0.0740f, 0.0042f, 0.0010f, s, WeaponMat.Dark).Mat(WeaponMat.Stipple);
            }
            // broad handguard with rails and cooling slots
            k.Mat(grain);
            k.Extrude(MeshKit.Plane.Front, P(-0.0215f, 0.0360f, -0.0262f, 0.0460f, -0.0262f, 0.0820f, -0.0225f, 0.0900f, 0.0225f, 0.0900f, 0.0262f, 0.0820f, 0.0262f, 0.0460f, 0.0215f, 0.0360f, 0.0120f, 0.0300f, -0.0120f, 0.0300f), -0.4460f, d.Front - 0.001f, 0.0030f, 3, -1, true, true, 0.0022f);
            k.Extrude(MeshKit.Plane.Front, P(-0.0200f, 0.0880f, -0.0212f, 0.1060f, -0.0140f, 0.1240f, 0.0140f, 0.1240f, 0.0212f, 0.1060f, 0.0200f, 0.0880f), -0.4400f, d.Front - 0.0400f, 0.0030f, 3, -1, true, true, 0.0022f);
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 6; i++)
                {
                    float z = -0.4240f + i * 0.0290f;
                    k.Mat(WeaponMat.Dark).Extrude(MeshKit.Plane.Side, P(z, 0.0700f, z + 0.0170f, 0.0700f, z + 0.0220f, 0.0780f, z + 0.0050f, 0.0780f), s * 0.0250f, s * 0.0264f, 0.0002f);
                    k.Mat(grain).Span(s * 0.0255f, s * 0.0278f, 0.0480f, 0.0620f, z, z + 0.0165f, 0.0010f);
                    if (i < 5) k.Mat(WeaponMat.Dark).Extrude(MeshKit.Plane.Side, P(z, 0.1000f, z + 0.0170f, 0.1000f, z + 0.0200f, 0.1050f, z + 0.0030f, 0.1050f), s * 0.0200f, s * 0.0213f, 0.0002f);
                }
            k.Mat(steel).Span(-0.0106f, 0.0106f, 0.0262f, 0.0310f, -0.4400f, -0.2600f, 0.0010f);
            for (int i = 0; i < 17; i++) k.Span(-0.0106f, 0.0106f, 0.0235f, 0.0270f, -0.4390f + i * 0.0104f, -0.4335f + i * 0.0104f, 0.0007f);
        }
        // pistol grip
        k.Push(GripFrame(Rake, 0.000f, -0.001f));
        float gw = h ? 0.0168f : 0.0152f;
        k.Mat(h ? WeaponMat.Stipple : WeaponMat.WalnutGrip).Loft(new MeshKit.Sec[] { new(-0.0420f, 0, 0.0010f, gw * 0.88f, 0.0215f, 3f), new(-0.0220f, 0, 0.0005f, gw * 0.93f, 0.0205f, 2.6f), new(0.0080f, 0, 0.0014f, gw, 0.0222f, 2.5f),
            new(0.0400f, 0, 0.0010f, gw * 0.97f, 0.0215f, 2.6f), new(0.0620f, 0, 0.0026f, gw * 1.02f, 0.0232f, 2.8f) }, 34, 44, 0.0026f);
        k.Pop();
        k.Mat(steel).Span(-d.W * 0.86f, d.W * 0.86f, d.Bot - 0.0045f, d.Bot + 0.001f, -0.0300f, 0.0200f, 0.0012f);
    }

    static void Bolt(MeshKit k, Dim d)
    {
        float y = d.Top + 0.0120f, z0 = d.Front + 0.0150f, z1 = -0.0760f, hz = z0 + 0.0250f;
        k.Mat(WeaponMat.BareSteel);
        k.Cyl(z0, z1, 0.0104f, 0, y, 28, 0.0012f);
        k.Extrude(MeshKit.Plane.Side, P(z0 + 0.002f, d.Top + 0.0012f, z0 + 0.002f, d.Top + 0.0145f, z1 - 0.020f, d.Top + 0.0145f, z1 + 0.004f, d.Top + 0.0085f, z1 + 0.004f, d.Top + 0.0012f), -d.W + 0.0040f, d.W - 0.0022f, 0.0012f, 1);
        k.Mat(WeaponMat.Nitride).Span(d.W - 0.0040f, d.W - 0.0016f, d.Top + 0.0050f, d.Top + 0.0085f, z0 + 0.045f, z1 - 0.018f, 0.0006f);
        k.Mat(WeaponMat.BareSteel);
        k.Rod(new Vector3(d.W - 0.006f, d.Top + 0.0070f, hz), new Vector3(d.W + 0.0170f, d.Top + 0.0085f, hz + 0.0010f), 0.0046f, 20, 0.0008f, 0.0040f);
        k.Push(new Transform3D(new Basis(new Vector3(0, 0, -1), Vector3.Up, new Vector3(1, 0, 0)), new Vector3(d.W + 0.0150f, d.Top + 0.0085f, hz + 0.0010f)));
        k.Lathe(P(0, 0, 0, 0.0040f, 0.0040f, 0.0058f, 0.0115f, 0.0064f, 0.0140f, 0.0052f, 0.0150f, 0), 0, 0, 24, 0.0010f, false, 50f);
        k.Pop();
    }

    static void Magazine(MeshKit k, Dim d, bool h)
    {
        // outline built from an arc: the AK magazine sweeps forward, the .50 box is nearly straight
        float R = h ? 1.6f : 0.300f, len = h ? 0.1450f : 0.2050f, hd = d.MagHalf, top = d.Bot + 0.020f;
        Vector2 At(float s, float off)
        {
            float a = s / R; // direction of travel (0,-1) turning towards -z
            return new Vector2(d.MagZ - R * (1 - Mathf.Cos(a)) + off * Mathf.Cos(a), top - R * Mathf.Sin(a) - off * Mathf.Sin(a));
        }
        List<Vector2> Band(float s0, float s1, float o0, float o1, int n)
        {
            var l = new List<Vector2>();
            for (int i = 0; i <= n; i++) l.Add(At(Mathf.Lerp(s0, s1, i / (float)n), o0));
            for (int i = n; i >= 0; i--) l.Add(At(Mathf.Lerp(s0, s1, i / (float)n), o1));
            return l;
        }
        float w = d.MagW;
        k.Mat(h ? WeaponMat.BlackSteel : WeaponMat.Blued);
        k.Extrude(MeshKit.Plane.Side, Band(0.004f, len, -hd, hd, 22), -w, w, 0.0030f, 3, 0.0026f, true, true, 0.0012f);
        // pressed ribs
        for (int s = -1; s <= 1; s += 2)
        {
            foreach (float o in h ? new[] { -0.55f, 0f, 0.55f } : new[] { -0.50f, 0.42f })
                k.Extrude(MeshKit.Plane.Side, Band(0.034f, len - 0.012f, hd * o - 0.0032f, hd * o + 0.0032f, 20), s * (w - 0.001f), s * (w + 0.0013f), 0.0011f, 2, 0.0014f, s < 0, s > 0, 0.0016f);
            for (int i = 0; i < (h ? 2 : 4); i++)
                k.Extrude(MeshKit.Plane.Side, Band(len - 0.030f - i * 0.0120f, len - 0.025f - i * 0.0120f, -hd * 0.84f, hd * 0.80f, 2), s * (w - 0.001f), s * (w + 0.0009f), 0.0009f, 2, 0.0010f, s < 0, s > 0, 0.0012f);
        }
        // reinforced spine, floor plate, lugs
        k.Extrude(MeshKit.Plane.Side, Band(0.030f, len, hd - 0.002f, hd + 0.0024f, 20), -w * 0.42f, w * 0.42f, 0.0012f);
        k.Extrude(MeshKit.Plane.Side, Band(len - 0.0010f, len + 0.0040f, -hd - 0.0022f, hd + 0.0022f, 2), -w - 0.0014f, w + 0.0014f, 0.0012f);
        k.Extrude(MeshKit.Plane.Side, Band(0.0120f, 0.0210f, -hd - 0.0030f, -hd + 0.002f, 1), -w * 0.6f, w * 0.6f, 0.0008f);
        k.Extrude(MeshKit.Plane.Side, Band(0.0160f, 0.0240f, hd - 0.002f, hd + 0.0040f, 1), -w * 0.5f, w * 0.5f, 0.0008f);
        if (h) { k.Mat(WeaponMat.Paint); k.SideText("12", -w - 0.0002f, d.Bot - 0.1085f, d.MagZ - 0.0176f, -1, 0.0080f, 0.0012f, 0.0002f); }
    }

    // ------------------------------------------------------------------------------- animation

    Transform3D Rock(float deg, Vector3 offset = default) =>
        new Transform3D(Basis.Identity, _lug + offset) * new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(deg)), Vector3.Zero) * new Transform3D(Basis.Identity, -_lug);

    public override WeaponPose Pose(in WeaponAnim a)
    {
        float r = a.Reload;
        bool reloading = r >= 0f;
        float back = Cycle(a);
        _trigger.Rotation = new Vector3(-0.26f * a.Trigger, 0, 0);
        var pose = new WeaponPose { RightHand = _right, RightCurl = 0.74f, LeftHand = _left, LeftCurl = 0.60f, RootOffset = Transform3D.Identity };
        if (!reloading)
        {
            _bolt.Position = new Vector3(0, 0, back * _d.Travel);
            _mag.Transform = Transform3D.Identity;
            _top.Visible = a.Rounds > 0;
            return pose;
        }

        // bolt worked by the right hand after the magazine is in
        float pull = S(r, 0.69f, 0.755f) * (1f - EaseIn(r, 0.785f, 0.808f));
        _bolt.Position = new Vector3(0, 0, pull * _d.Travel);

        bool fresh = r >= 0.335f;
        Transform3D mag;
        if (!fresh)
        {
            Span<PoseKey> outKeys = stackalloc PoseKey[]
            {
                new(0.125f, Transform3D.Identity), new(0.185f, Rock(27f, new Vector3(0, -0.004f, -0.002f))), new(0.225f, Rock(34f, new Vector3(-0.012f, -0.055f, 0.000f))),
                new(0.330f, TR(-0.17f, -0.36f, 0.10f, 40f, 0, -20f)),
            };
            mag = Track(r, outKeys);
        }
        else
        {
            Span<PoseKey> inKeys = stackalloc PoseKey[]
            {
                new(0.335f, TR(-0.16f, -0.36f, 0.10f, 40f, 0, -16f)), new(0.445f, Rock(33f, new Vector3(-0.004f, -0.042f, 0.002f))), new(0.480f, Rock(28f, new Vector3(0, -0.004f, 0))), new(0.530f, Transform3D.Identity),
            };
            mag = Track(r, inKeys);
        }
        _mag.Transform = mag;
        _top.Visible = fresh || !a.ReloadFromEmpty;

        Transform3D hold = mag * _magHold;
        Span<PoseKey> left = stackalloc PoseKey[]
        {
            new(0f, _left, 0.60f), new(0.03f, _left, 0.55f), new(0.115f, hold, 0.58f), new(0.555f, hold, 0.58f), new(0.575f, hold, 0.45f), new(0.690f, _left, 0.60f), new(1f, _left, 0.60f),
        };
        pose.LeftHand = Track(r, left, out pose.LeftCurl);

        Transform3D onHandle = new Transform3D(Basis.Identity, new Vector3(0, 0, pull * _d.Travel)) * _handleHold;
        Transform3D clear = new Transform3D(Basis.Identity, new Vector3(0.030f, 0.012f, _d.Travel * 0.95f)) * _handleHold;
        Span<PoseKey> right = stackalloc PoseKey[]
        {
            new(0f, _right, 0.74f), new(0.565f, _right, 0.74f), new(0.675f, onHandle, 0.62f), new(0.765f, onHandle, 0.66f), new(0.795f, clear, 0.45f), new(0.905f, _right, 0.74f), new(1f, _right, 0.74f),
        };
        pose.RightHand = Track(r, right, out pose.RightCurl);

        Span<PoseKey> root = stackalloc PoseKey[]
        {
            new(0f, Transform3D.Identity), new(0.13f, TR(-0.020f, 0.050f, 0.020f, 13f, 6f, -20f)), new(0.19f, TR(-0.022f, 0.056f, 0.020f, 15f, 7f, -23f)), new(0.44f, TR(-0.024f, 0.052f, 0.026f, 14f, 8f, -25f)),
            new(0.515f, TR(-0.022f, 0.058f, 0.024f, 16f, 7f, -22f)), new(0.60f, TR(-0.020f, 0.044f, 0.016f, 10f, 6f, -4f)), new(0.69f, TR(-0.050f, 0.040f, -0.020f, 5f, 9f, 24f)), new(0.76f, TR(-0.050f, 0.038f, 0.004f, 7f, 9f, 26f)),
            new(0.81f, TR(-0.050f, 0.038f, -0.012f, 5f, 9f, 23f)), new(1f, Transform3D.Identity),
        };
        pose.RootOffset = Track(r, root);
        return pose;
    }
}
