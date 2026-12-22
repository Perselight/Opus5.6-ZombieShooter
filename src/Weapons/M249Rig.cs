using System;
using System.Collections.Generic;
using Godot;
using static Nightglass.RigMath;

namespace Nightglass;

/// <summary>M249 light machine gun: 200-round box, linked belt feeding from the left, folding feed cover.</summary>
public sealed partial class M249Rig : BuiltRig
{
    const float BoreY = 0.0720f, W = 0.0220f, Bot = 0.0380f, Tray = 0.0850f, SightY = 0.1480f, RearZ = -0.0420f, PostZ = -0.5150f, Tip = -0.7050f, Rake = 20f;
    const float BoxX0 = -0.0700f, BoxX1 = 0.0420f, BoxTop = 0.0350f, BoxBottom = -0.0880f, BoxZ0 = -0.2320f, BoxZ1 = -0.1050f;
    const int BeltCount = 15;
    const float Pitch = 0.0108f, BeltZ = -0.1450f;
    static readonly Vector3 Hinge = new(0, 0.0980f, -0.2440f);

    static readonly Transform3D RightHold = RightGrip(0.0158f, Rake, 0.000f, 0.010f);
    static readonly Transform3D LeftHold = Hand(new Vector3(-0.0130f, 0.0145f, -0.3500f), new Vector3(0.72f, -0.336f, -0.61f), new Vector3(-0.42f, -0.90f, 0.0f));
    static readonly Transform3D BoxHold = Hand(new Vector3(BoxX0 - 0.001f, -0.0300f, -0.1700f), new Vector3(0.10f, -0.20f, -0.97f), new Vector3(-0.98f, -0.18f, -0.05f));
    static readonly Transform3D CoverHold = Hand(new Vector3(-0.0120f, 0.1330f, -0.0900f), new Vector3(0.55f, -0.18f, -0.80f), new Vector3(-0.30f, 0.95f, -0.05f));
    static readonly Transform3D HandleHold = Hand(new Vector3(W + 0.0300f, 0.0720f, -0.1720f), new Vector3(-0.60f, -0.05f, -0.80f), new Vector3(0.52f, 0.74f, -0.42f));

    readonly MeshInstance3D _cover, _box, _handle, _trigger;
    readonly MultiMeshInstance3D _belt;
    readonly Vector2[] _path;       // arc-length table of the belt path, tray first

    public M249Rig()
    {
        Id = WeaponId.M249;
        Part(this, "Body", Cached("m249.body", k => { Receiver(k); Front(k); Furniture(k); }));
        _cover = Part(this, "FeedCover", Cached("m249.cover", Cover), Hinge);
        _box = Part(this, "AmmoBox", Cached("m249.box", Box));
        _handle = Part(this, "ChargingHandle", Cached("m249.handle", Handle), default, false);
        _trigger = Part(this, "Trigger", Cached("m249.trigger", k => { k.Mat(WeaponMat.Park); TriggerBlade(k, 0.0260f, 0.0076f); }), new Vector3(0, Bot - 0.001f, -0.0480f), false);
        _belt = Multi(this, "Belt", Cached("m249.link", Link), BeltCount);
        _path = BeltPath();
        MuzzlePoint = new Vector3(0, BoreY, Tip - 0.001f);
        SightPoint = new Vector3(0, SightY, RearZ);
        EyeRelief = 0.17f;
        EjectPoint = new Vector3(W + 0.003f, 0.0560f, -0.1500f);
        EjectsCases = true;
        HipOffset = new Vector3(0.150f, -0.215f, -0.290f);
    }

    // ------------------------------------------------------------------------------- geometry

    static void Receiver(MeshKit k)
    {
        k.Mat(WeaponMat.Park);
        k.Extrude(MeshKit.Plane.Side, P(-0.2850f, Bot, -0.2850f, 0.0850f, 0.0500f, 0.0850f, 0.0560f, 0.0790f, 0.0560f, Bot + 0.004f, 0.0500f, Bot), -W, W, 0.0018f, 2, -1, true, true, 0.0016f);
        // feed tray and side walls; the left wall leaves the belt mouth open
        k.Span(-W - 0.0060f, W + 0.0008f, Tray - 0.0020f, Tray + 0.0003f, BeltZ - 0.0600f, BeltZ + 0.0080f, 0.0006f);
        k.Span(-W, W, Tray - 0.001f, 0.0965f, -0.2560f, BeltZ - 0.0610f, 0.0012f);
        k.Span(-W, W, Tray - 0.001f, 0.0965f, BeltZ + 0.0080f, -0.0620f, 0.0012f);
        k.Span(0.0110f, W, Tray - 0.001f, 0.0965f, BeltZ - 0.0615f, BeltZ + 0.0085f, 0.0010f);
        k.Span(-W + 0.0010f, W - 0.0010f, 0.0830f, 0.1010f, -0.0630f, 0.0500f, 0.0030f);                 // rear cap
        k.Extrude(MeshKit.Plane.Front, P(-W - 0.0085f, 0.0700f, -W - 0.0085f, 0.0745f, -W + 0.001f, 0.0850f, -W + 0.001f, 0.0650f), BeltZ - 0.0570f, BeltZ + 0.0060f, 0.0010f);
        k.Mat(WeaponMat.Dark).Span(-W + 0.001f, 0.0112f, Tray, Tray + 0.0007f, BeltZ - 0.0590f, BeltZ + 0.0070f, 0);
        k.Mat(WeaponMat.BareSteel);
        for (int i = 0; i < 2; i++) k.Span(-W + 0.004f, 0.0080f, Tray, Tray + 0.0012f, BeltZ - 0.0520f + i * 0.0440f, BeltZ - 0.0490f + i * 0.0440f, 0.0004f);
        k.Mat(WeaponMat.Park);
        for (int s = -1; s <= 1; s += 2)
        {
            float x = s * W;
            k.Span(x - s * 0.001f, x + s * 0.0018f, 0.0730f, 0.0790f, -0.2800f, 0.0480f, 0.0008f);
            k.Span(x - s * 0.001f, x + s * 0.0016f, Bot + 0.001f, Bot + 0.0070f, -0.2800f, 0.0300f, 0.0008f);
            k.Mat(WeaponMat.Blued);
            foreach (var (z, y) in new[] { (-0.2700f, 0.0560f), (-0.2550f, 0.0660f), (-0.0920f, 0.0520f), (-0.0920f, 0.0660f), (0.0380f, 0.0560f), (0.0250f, 0.0670f), (-0.0150f, 0.0520f) }) k.Rivet(x, y, z, 0.0029f, s, 0.0015f);
            k.Screw(x, 0.0470f, -0.0300f, 0.0038f, 0.0014f, s, WeaponMat.Dark); k.Screw(x, 0.0470f, 0.0300f, 0.0042f, 0.0016f, s, WeaponMat.Dark);
            k.Mat(WeaponMat.Park);
        }
        // ejection port with deflector, charging handle track
        k.Mat(WeaponMat.Dark).Span(W - 0.001f, W + 0.0004f, 0.0480f, 0.0640f, -0.1900f, -0.1200f, 0);
        k.Mat(WeaponMat.Park).Ribbon(MeshKit.Plane.Side, P(-0.1940f, 0.0460f, -0.1940f, 0.0665f, -0.1160f, 0.0665f, -0.1160f, 0.0460f), 0.0030f, W - 0.001f, W + 0.0030f, 0.0007f);
        k.Extrude(MeshKit.Plane.Top, P(W - 0.001f, -0.1180f, W + 0.0110f, -0.1060f, W + 0.0110f, -0.1010f, W - 0.001f, -0.1010f), 0.0470f, 0.0660f, 0.0010f);
        k.Mat(WeaponMat.Paint).SideText("M249 SAW", -W - 0.0002f, 0.0600f, -0.0760f, -1, 0.0056f, 0.0007f, 0.0002f);
        k.SideText("5.56 MM", -W - 0.0002f, 0.0515f, -0.0760f, -1, 0.0040f, 0.0005f, 0.0002f);
        // trigger housing, guard, safety
        k.Mat(WeaponMat.Polymer).Extrude(MeshKit.Plane.Side, P(-0.0980f, Bot + 0.001f, -0.0980f, Bot - 0.0080f, -0.0300f, Bot - 0.0080f, 0.0180f, Bot - 0.0060f, 0.0420f, Bot + 0.001f), -0.0135f, 0.0135f, 0.0022f, 2);
        k.Ribbon(MeshKit.Plane.Side, P(-0.0930f, Bot - 0.0060f, -0.0930f, Bot - 0.0240f, -0.0840f, Bot - 0.0340f, -0.0560f, Bot - 0.0360f, -0.0340f, Bot - 0.0340f, -0.0240f, Bot - 0.0240f), 0.0046f, -0.0072f, 0.0072f, 0.0014f, 5);
        k.Mat(WeaponMat.Park).Screw(0.0135f, Bot - 0.003f, -0.0260f, 0.0040f, 0.0034f, 1); k.Screw(-0.0135f, Bot - 0.003f, -0.0260f, 0.0040f, 0.0034f, -1);
        // rear sight: base, windage knobs, aperture between two wings
        k.Mat(WeaponMat.Blued);
        k.Extrude(MeshKit.Plane.Side, P(RearZ - 0.0220f, 0.1000f, RearZ - 0.0160f, 0.1200f, RearZ - 0.0050f, SightY - 0.0110f, RearZ + 0.0050f, SightY - 0.0110f, RearZ + 0.0170f, 0.1160f, RearZ + 0.0200f, 0.1000f), -0.0085f, 0.0085f, 0.0014f, 2);
        k.Tube(RearZ - 0.0020f, RearZ + 0.0020f, 0.0088f, 0.0047f, 0, SightY, 36, 0.0007f);
        for (int s = -1; s <= 1; s += 2)
        {
            k.Extrude(MeshKit.Plane.Side, P(RearZ - 0.0090f, SightY - 0.0160f, RearZ - 0.0070f, SightY + 0.0090f, RearZ + 0.0030f, SightY + 0.0090f, RearZ + 0.0080f, SightY - 0.0160f), s * 0.0098f, s * 0.0122f, 0.0008f);
            k.Rod(new Vector3(s * 0.0080f, 0.1240f, RearZ), new Vector3(s * 0.0170f, 0.1240f, RearZ), 0.0060f, 18, 0.0008f);
        }
    }

    static void Front(MeshKit k)
    {
        k.Mat(WeaponMat.Park);
        // barrel with chamber swell, collar, flash hider
        k.Lathe(P(Tip + 0.030f, 0, Tip + 0.030f, 0.0092f, PostZ - 0.03f, 0.0095f, PostZ, 0.0112f, -0.3400f, 0.0125f, -0.3380f, 0.0165f, -0.2840f, 0.0165f, -0.2840f, 0), 0, BoreY, 32, 0.0006f);
        k.Barrel(Tip, Tip + 0.0070f, 0.0122f, 0.0062f, 0.0069f, 0, BoreY, 36, 0.0010f);
        for (int i = 0; i < 6; i++)
        {
            k.Push(new Transform3D(new Basis(new Vector3(0, 0, 1), i * Mathf.Tau / 6f), new Vector3(0, BoreY, 0)));
            k.Span(0.0068f, 0.0120f, -0.0036f, 0.0036f, Tip + 0.004f, Tip + 0.0330f, 0.0008f);
            k.Pop();
        }
        k.Cyl(Tip + 0.0300f, Tip + 0.0430f, 0.0120f, 0, BoreY, 32, 0.0012f);
        k.Mat(WeaponMat.Dark).Cyl(Tip + 0.0068f, Tip + 0.0310f, 0.0058f, 0, BoreY, 20, 0);
        // perforated heat shield over the barrel
        k.Mat(WeaponMat.BlackSteel);
        const float s0 = -0.4900f, s1 = -0.2900f, ro = 0.0232f, ri = 0.0216f;
        for (int i = 0; i <= 11; i++) { float z = Mathf.Lerp(s0, s1 - 0.0070f, i / 11f); k.Tube(z, z + 0.0070f, ro, ri, 0, BoreY + 0.0010f, 26, 0.0004f, -12, 192); }
        foreach (float a in new[] { -12f, 24f, 60f, 98f, 136f, 172f }) k.Tube(s0, s1, ro - 0.0001f, ri + 0.0001f, 0, BoreY + 0.0010f, 6, 0.0004f, a, a + (a is -12f or 172f ? 20f : 14f));
        // gas system below
        k.Mat(WeaponMat.Park);
        k.Cyl(-0.5200f, -0.2850f, 0.0100f, 0, BoreY - 0.0300f, 28);
        k.Extrude(MeshKit.Plane.Side, P(PostZ - 0.0180f, BoreY - 0.0420f, PostZ - 0.0180f, BoreY + 0.0060f, PostZ - 0.0120f, BoreY + 0.0150f, PostZ + 0.0120f, BoreY + 0.0150f, PostZ + 0.0180f, BoreY + 0.0060f, PostZ + 0.0180f, BoreY - 0.0420f), -0.0145f, 0.0145f, 0.0024f, 2);
        k.Cyl(PostZ - 0.0300f, PostZ - 0.0170f, 0.0112f, 0, BoreY - 0.0300f, 12, 0.0014f);
        // front sight tower, hood and post
        k.Extrude(MeshKit.Plane.Side, P(PostZ - 0.0120f, BoreY + 0.0140f, PostZ - 0.0060f, SightY - 0.0120f, PostZ + 0.0060f, SightY - 0.0120f, PostZ + 0.0140f, BoreY + 0.0140f), -0.0050f, 0.0050f, 0.0012f);
        k.Tube(PostZ - 0.0070f, PostZ + 0.0070f, 0.0138f, 0.0118f, 0, SightY - 0.0005f, 18, 0.0005f, -80, 58);
        k.Tube(PostZ - 0.0070f, PostZ + 0.0070f, 0.0138f, 0.0118f, 0, SightY - 0.0005f, 18, 0.0005f, 122, 260);
        k.Rod(new Vector3(0, SightY - 0.0135f, PostZ), new Vector3(0, SightY - 0.0065f, PostZ), 0.0028f, 16);
        k.Rod(new Vector3(0, SightY - 0.0130f, PostZ), new Vector3(0, SightY, PostZ), 0.0013f, 16, 0.0002f);
        k.Mat(WeaponMat.Dot).Span(-0.0006f, 0.0006f, SightY - 0.0036f, SightY - 0.0010f, PostZ + 0.0008f, PostZ + 0.00145f, 0);
        // carrying handle folded to the right, clear of the sight line
        k.Mat(WeaponMat.Park).Push(0, BoreY, 0, 0, 0, -52f);
        k.Span(-0.0055f, 0.0055f, 0.0150f, 0.0440f, -0.3300f, -0.3180f, 0.0014f);
        k.Beam(new Vector3(0, 0.0400f, -0.3240f), new Vector3(0, 0.0560f, -0.3000f), 0.0090f, 0.0080f, 0.0014f);
        k.Beam(new Vector3(0, 0.0560f, -0.3020f), new Vector3(0, 0.0560f, -0.1980f), 0.0070f, 0.0070f, 0.0014f);
        k.Mat(WeaponMat.Polymer).Loft(new MeshKit.Sec[] { new(-0.2940f, 0, 0.0560f, 0.0082f, 0.0098f, 2.6f), new(-0.2450f, 0, 0.0560f, 0.0094f, 0.0112f, 2.6f), new(-0.1960f, 0, 0.0560f, 0.0082f, 0.0098f, 2.6f) }, 40, 28, 0.0022f, true, (z, a) => 1f - 0.05f * Mathf.Max(0, Mathf.Sin(z * 780f)));
        k.Pop();
        // folded bipod
        k.Mat(WeaponMat.Park);
        k.Span(-0.0210f, 0.0210f, BoreY - 0.0500f, BoreY - 0.0390f, PostZ + 0.0060f, PostZ + 0.0240f, 0.0020f);
        for (int s = -1; s <= 1; s += 2)
        {
            var a = new Vector3(s * 0.0200f, BoreY - 0.0440f, PostZ + 0.0150f);
            var m = new Vector3(s * 0.0285f, BoreY - 0.0520f, -0.3900f);
            var b = new Vector3(s * 0.0315f, BoreY - 0.0560f, -0.2700f);
            k.Rod(a, m, 0.0066f, 16, 0.0008f); k.Rod(m, b, 0.0050f, 16, 0.0008f);
            k.Rod(m - (b - m).Normalized() * 0.006f, m + (b - m).Normalized() * 0.004f, 0.0080f, 16, 0.0010f);
            k.Rod(new Vector3(s * 0.0180f, a.Y, a.Z), new Vector3(s * 0.0270f, a.Y, a.Z), 0.0074f, 18, 0.0010f);
            k.Push(b.X, b.Y, b.Z, 6f, 0, 0).Span(-0.0075f, 0.0075f, -0.0110f, 0.0055f, -0.0030f, 0.0110f, 0.0022f); k.Pop();
        }
    }

    static void Furniture(MeshKit k)
    {
        k.Mat(WeaponMat.Polymer);
        // handguard under the barrel, ribbed
        k.Extrude(MeshKit.Plane.Front, P(-0.0215f, 0.0230f, -0.0262f, 0.0340f, -0.0262f, 0.0640f, -0.0225f, 0.0690f, 0.0225f, 0.0690f, 0.0262f, 0.0640f, 0.0262f, 0.0340f, 0.0215f, 0.0230f, 0.0120f, 0.0165f, -0.0120f, 0.0165f), -0.4500f, -0.2850f, 0.0034f, 3, -1, true, true, 0.0026f);
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 12; i++) k.Span(s * 0.0255f, s * 0.0276f, 0.0360f, 0.0610f, -0.4400f + i * 0.0125f, -0.4335f + i * 0.0125f, 0.0009f);
        // stock
        k.Extrude(MeshKit.Plane.Side, P(0.0540f, 0.0880f, 0.0960f, 0.0890f, 0.1400f, 0.1000f, 0.2900f, 0.0960f, 0.2960f, -0.0360f, 0.2620f, -0.0400f, 0.2300f, -0.0220f, 0.1500f, 0.0240f, 0.1000f, 0.0380f, 0.0540f, 0.0420f), -0.0210f, 0.0210f, 0.0085f, 4, 0.0060f, true, true, 0.0045f);
        for (int s = -1; s <= 1; s += 2)
        {
            k.Extrude(MeshKit.Plane.Side, P(0.1300f, 0.0780f, 0.2700f, 0.0760f, 0.2740f, -0.0180f, 0.2600f, -0.0200f, 0.1640f, 0.0340f, 0.1300f, 0.0460f), s * 0.0205f, s * 0.0222f, 0.0010f, 1, -1, true, true, 0.0030f);
            for (int i = 0; i < 5; i++) k.Span(s * 0.0215f, s * 0.0230f, 0.0520f, 0.0560f, 0.1500f + i * 0.0220f, 0.1650f + i * 0.0220f, 0.0008f);
        }
        k.Mat(WeaponMat.Rubber).Extrude(MeshKit.Plane.Side, P(0.2900f, 0.0970f, 0.3060f, 0.0940f, 0.3120f, -0.0350f, 0.2950f, -0.0380f), -0.0212f, 0.0212f, 0.0080f, 4, 0.0045f, true, true, 0.0030f);
        k.Mat(WeaponMat.Park).Span(-0.0165f, 0.0165f, 0.0440f, 0.0840f, 0.0500f, 0.0640f, 0.0020f);
        // pistol grip
        k.Push(GripFrame(Rake, 0, -0.001f));
        k.Mat(WeaponMat.Stipple).Loft(new MeshKit.Sec[] { new(-0.0400f, 0, 0.0010f, 0.0138f, 0.0230f, 3f), new(-0.0220f, 0, 0.0005f, 0.0146f, 0.0212f, 2.6f), new(0.0080f, 0, 0.0014f, 0.0160f, 0.0226f, 2.5f),
            new(0.0400f, 0, 0.0010f, 0.0155f, 0.0218f, 2.6f), new(0.0640f, 0, 0.0030f, 0.0164f, 0.0246f, 2.8f) }, 34, 44, 0.0026f);
        k.Pop();
        // box bracket
        k.Mat(WeaponMat.Park).Span(-0.0190f, 0.0190f, Bot - 0.0040f, Bot + 0.001f, BoxZ0 + 0.004f, BoxZ1 - 0.004f, 0.0010f);
    }

    static void Cover(MeshKit k)
    {
        // local origin at the hinge; closed position
        float y0 = 0.0970f - Hinge.Y, y1 = 0.1190f - Hinge.Y, z0 = -0.0080f, z1 = -0.0640f - Hinge.Z;
        k.Mat(WeaponMat.Park);
        k.Extrude(MeshKit.Plane.Side, P(z0, y0, z0, y1 - 0.007f, z0 + 0.010f, y1, z1 - 0.040f, y1, z1 - 0.008f, y1 - 0.0080f, z1, y1 - 0.0120f, z1, y0), -W - 0.0015f, W + 0.0015f, 0.0030f, 3, -1, true, true, 0.0020f);
        for (int i = 0; i < 4; i++) k.Span(-W + 0.002f, W - 0.002f, y1 - 0.001f, y1 + 0.0014f, z0 + 0.026f + i * 0.0230f, z0 + 0.0380f + i * 0.0230f, 0.0011f);
        k.Span(-W - 0.0010f, W + 0.0010f, y1 - 0.0100f, y1 - 0.0055f, z1 - 0.006f, z1 + 0.0050f, 0.0014f);
        k.Rod(new Vector3(-W - 0.0040f, 0.0010f, 0), new Vector3(W + 0.0040f, 0.0010f, 0), 0.0052f, 18, 0.0008f);
        // latches
        for (int s = -1; s <= 1; s += 2) k.Span(s * (W + 0.0005f), s * (W + 0.0060f), y0 + 0.0030f, y0 + 0.0120f, z1 - 0.0240f, z1 - 0.0060f, 0.0014f);
        // feed pawls on the underside
        k.Mat(WeaponMat.BareSteel);
        k.Span(-0.0150f, 0.0120f, y0 - 0.0016f, y0 + 0.001f, 0.0600f, 0.0660f, 0.0005f); k.Span(-0.0150f, 0.0120f, y0 - 0.0016f, y0 + 0.001f, 0.0880f, 0.0940f, 0.0005f);
        k.Span(-0.0035f, 0.0035f, y0 - 0.0014f, y0 + 0.001f, 0.0300f, 0.1500f, 0.0005f);
    }

    static void Box(MeshKit k)
    {
        k.Mat(WeaponMat.Olive);
        k.Extrude(MeshKit.Plane.Front, P(BoxX0, BoxBottom, BoxX0, BoxTop - 0.012f, BoxX0 + 0.010f, BoxTop - 0.002f, BoxX1 - 0.004f, BoxTop - 0.002f, BoxX1, BoxTop - 0.008f, BoxX1, BoxBottom), BoxZ0, BoxZ1, 0.0050f, 3, 0.0040f, true, true, 0.0045f);
        // lid with a mouth for the belt
        k.Extrude(MeshKit.Plane.Front, P(BoxX0 - 0.0025f, BoxTop - 0.0190f, BoxX0 - 0.0025f, BoxTop - 0.0060f, BoxX0 + 0.008f, BoxTop + 0.0012f, BoxX1 - 0.002f, BoxTop + 0.0012f, BoxX1 + 0.0025f, BoxTop - 0.0060f, BoxX1 + 0.0025f, BoxTop - 0.0190f), BoxZ0 - 0.0025f, BoxZ1 + 0.0025f, 0.0030f, 2, -1, true, true, 0.0030f);
        k.Extrude(MeshKit.Plane.Front, P(BoxX0 + 0.0020f, BoxTop - 0.004f, BoxX0 + 0.0060f, BoxTop + 0.0115f, BoxX0 + 0.0095f, BoxTop + 0.0115f, BoxX0 + 0.0095f, BoxTop - 0.004f), BeltZ - 0.0620f, BeltZ + 0.0100f, 0.0012f);
        k.Mat(WeaponMat.Dark).Span(BoxX0 + 0.0095f, -0.0400f, BoxTop, BoxTop + 0.0018f, BeltZ - 0.0590f, BeltZ + 0.0050f, 0);
        k.Mat(WeaponMat.Olive);
        // stiffening ribs, latch, stencil
        for (int i = 0; i < 4; i++)
        {
            float z = BoxZ0 + 0.0180f + i * 0.0290f;
            k.Span(BoxX0 - 0.0018f, BoxX0 + 0.002f, BoxBottom + 0.010f, BoxTop - 0.026f, z, z + 0.0065f, 0.0014f);
            k.Span(BoxX1 - 0.002f, BoxX1 + 0.0018f, BoxBottom + 0.010f, BoxTop - 0.026f, z, z + 0.0065f, 0.0014f);
        }
        for (int i = 0; i < 3; i++) k.Span(BoxX0 + 0.0160f + i * 0.0300f, BoxX0 + 0.0230f + i * 0.0300f, BoxBottom + 0.010f, BoxTop - 0.026f, BoxZ1 - 0.002f, BoxZ1 + 0.0018f, 0.0014f);
        k.Mat(WeaponMat.Park).Span(-0.0230f, -0.0050f, BoxTop - 0.0230f, BoxTop - 0.0010f, BoxZ1 + 0.001f, BoxZ1 + 0.0055f, 0.0014f);
        k.Mat(WeaponMat.Paint).Text("200 5.56", new Vector3(BoxX0 + 0.0120f, BoxBottom + 0.0250f, BoxZ1 + 0.0020f), Vector3.Right, Vector3.Up, 0.0100f, 0.0014f, 0.0002f);
        k.SideText("200 RDS", BoxX0 - 0.0019f, BoxBottom + 0.0480f, BoxZ0 + 0.0300f, -1, 0.0110f, 0.0015f, 0.0002f);
        k.SideText("5.56 MM LINKED", BoxX0 - 0.0019f, BoxBottom + 0.0360f, BoxZ0 + 0.0300f, -1, 0.0060f, 0.0009f, 0.0002f);
    }

    static void Handle(MeshKit k)
    {
        k.Mat(WeaponMat.Park).Span(W - 0.001f, W + 0.0040f, 0.0655f, 0.0725f, -0.2000f, -0.1660f, 0.0010f);
        k.Rod(new Vector3(W + 0.002f, 0.0690f, -0.1860f), new Vector3(W + 0.0230f, 0.0690f, -0.1860f), 0.0048f, 18, 0.0010f);
        k.Mat(WeaponMat.Polymer).Rod(new Vector3(W + 0.0120f, 0.0690f, -0.1860f), new Vector3(W + 0.0310f, 0.0690f, -0.1860f), 0.0072f, 20, 0.0020f);
    }

    static void Link(MeshKit k)
    {
        // cartridge centred on the belt line, head at +Z; the link hooks over it and the next one along +X
        k.Push(0, 0, 0.0005f);
        Cartridge.Round(k, Cartridge.Of(WeaponId.M249), 16);
        k.Pop();
        k.Mat(WeaponMat.Blued);
        k.Tube(-0.0300f, -0.0200f, 0.00555f, 0.0049f, 0, 0, 16, 0.0002f, 20, 340);
        k.Tube(-0.0180f, -0.0125f, 0.00555f, 0.0049f, 0, 0, 16, 0.0002f, 200, 520);
        k.Span(-0.0060f, 0.0062f, 0.0046f, 0.0054f, -0.0290f, -0.0135f, 0.0002f);
    }

    // ------------------------------------------------------------------------------- belt

    /// <summary>Belt centre line in the XY plane, from the chamber side of the tray down into the box, resampled by arc length.</summary>
    static Vector2[] BeltPath()
    {
        float y = Tray + 0.0056f;
        var c = MeshKit.Spline(P(0.0030f, y, -0.0100f, y, -0.0230f, y - 0.0004f, -0.0350f, y - 0.0050f, -0.0445f, 0.0745f, -0.0505f, 0.0610f, -0.0535f, 0.0470f, -0.0540f, 0.0330f, -0.0530f, 0.0140f), 14);
        const int n = 160; const float step = Pitch / 8f;
        var o = new Vector2[n];
        o[0] = c[0];
        int seg = 0; Vector2 at = c[0];
        for (int i = 1; i < n; i++)
        {
            float left = step;
            while (seg < c.Count - 1)
            {
                float l = (c[seg + 1] - at).Length();
                if (l > left) { at = at.MoveToward(c[seg + 1], left); left = 0; break; }
                left -= l; at = c[++seg];
            }
            if (left > 0) at += new Vector2(0, -left);
            o[i] = at;
        }
        return o;
    }

    Transform3D OnBelt(float s, float lift = 0f)
    {
        float f = Mathf.Clamp(s / (Pitch / 8f), 0, _path.Length - 2); int i = (int)f; f -= i;
        Vector2 p = _path[i].Lerp(_path[i + 1], f), t = (_path[Mathf.Min(i + 3, _path.Length - 1)] - _path[Mathf.Max(i - 3, 0)]).Normalized();
        // local +X follows the belt towards the tray so that the links face outwards
        return new Transform3D(new Basis(new Vector3(0, 0, 1), (-t).Angle()), new Vector3(p.X, p.Y + lift, BeltZ));
    }

    // ------------------------------------------------------------------------------- animation

    public override WeaponPose Pose(in WeaponAnim a)
    {
        float r = a.Reload;
        bool reloading = r >= 0f;
        float T = Mathf.Min(0.075f, a.ShotInterval > 0 ? a.ShotInterval * 0.9f : 0.075f);
        float feed = a.ShotCount > 0 ? S(a.SinceShot, T * 0.12f, T) : 1f;
        float kick = a.SinceShot < T ? Mathf.Sin(a.SinceShot / T * Mathf.Pi) : 0f;
        _trigger.Rotation = new Vector3(-0.26f * a.Trigger, 0, 0);

        var pose = new WeaponPose { RightHand = RightHold, RightCurl = 0.74f, LeftHand = LeftHold, LeftCurl = 0.58f, RootOffset = Transform3D.Identity };
        if (!reloading)
        {
            _cover.Rotation = new Vector3(-0.006f * kick, 0, 0);
            _handle.Position = Vector3.Zero;
            _box.Transform = Transform3D.Identity;
            _box.Visible = true;
            Belt((1f - feed) * Pitch, a.Rounds, 0f, Transform3D.Identity);
            return pose;
        }

        float open = S(r, 0.095f, 0.165f) * (1f - EaseIn(r, 0.675f, 0.735f));
        _cover.Rotation = new Vector3(-Mathf.DegToRad(74f) * open, 0, 0);
        float pull = S(r, 0.815f, 0.855f) * (1f - EaseIn(r, 0.878f, 0.898f));
        _handle.Position = new Vector3(0, 0, 0.082f * pull);

        bool fresh = r >= 0.365f;
        Transform3D box;
        if (!fresh)
        {
            Span<PoseKey> ok = stackalloc PoseKey[] { new(0.215f, Transform3D.Identity), new(0.250f, TR(-0.004f, -0.022f, 0, 0, 0, -3f)), new(0.355f, TR(-0.160f, -0.330f, 0.080f, 10f, 0, -24f)) };
            box = Track(r, ok);
        }
        else
        {
            Span<PoseKey> nk = stackalloc PoseKey[] { new(0.365f, TR(-0.160f, -0.330f, 0.080f, 10f, 0, -20f)), new(0.440f, TR(-0.006f, -0.040f, 0.002f, 1f, 0, -4f)), new(0.480f, Transform3D.Identity) };
            box = Track(r, nk);
        }
        _box.Transform = box;
        _box.Visible = true;

        // The remaining old belt leaves with its box; the new one is drawn from the box mouth and laid across the tray.
        const float mouth = 0.0800f;
        float lead = Mathf.Lerp(mouth, 0f, S(r, 0.530f, 0.630f));
        if (!fresh) Belt(Mathf.Lerp(0f, 0.055f, S(r, 0.17f, 0.215f)), a.Rounds, 0f, box);
        else Belt(lead, 200, 0.010f * Hump(r, 0.53f, 0.58f, 0.60f, 0.65f), box);

        Transform3D onBox = box * BoxHold;
        Transform3D onCover = _cover.Transform * new Transform3D(Basis.Identity, -Hinge) * CoverHold;
        Vector3 tip = OnBelt(lead).Origin;
        Transform3D onBelt = Hand(tip + new Vector3(-0.012f, 0.012f, 0.020f), new Vector3(0.62f, -0.22f, -0.75f), new Vector3(-0.35f, 0.90f, -0.20f));
        Transform3D pat = Hand(new Vector3(-0.016f, Tray + 0.0135f, BeltZ - 0.004f), new Vector3(0.66f, -0.12f, -0.74f), new Vector3(-0.10f, 0.99f, 0.0f));
        Span<PoseKey> left = stackalloc PoseKey[]
        {
            new(0f, LeftHold, 0.58f), new(0.085f, onCover, 0.45f), new(0.160f, onCover, 0.45f), new(0.210f, onBox, 0.35f), new(0.490f, onBox, 0.35f), new(0.530f, onBelt, 0.62f), new(0.625f, onBelt, 0.62f),
            new(0.638f, pat, 0.22f), new(0.646f, pat, 0.22f), new(0.690f, onCover, 0.25f), new(0.745f, onCover, 0.25f), new(0.830f, LeftHold, 0.58f), new(1f, LeftHold, 0.58f),
        };
        pose.LeftHand = Track(r, left, out pose.LeftCurl);

        Transform3D onHandle = new Transform3D(Basis.Identity, _handle.Position) * HandleHold;
        Transform3D clear = new Transform3D(Basis.Identity, new Vector3(0.030f, 0.010f, 0.080f)) * HandleHold;
        Span<PoseKey> right = stackalloc PoseKey[]
        {
            new(0f, RightHold, 0.74f), new(0.730f, RightHold, 0.74f), new(0.808f, onHandle, 0.62f), new(0.865f, onHandle, 0.66f), new(0.890f, clear, 0.45f), new(0.955f, RightHold, 0.74f), new(1f, RightHold, 0.74f),
        };
        pose.RightHand = Track(r, right, out pose.RightCurl);

        Span<PoseKey> root = stackalloc PoseKey[]
        {
            new(0f, Transform3D.Identity), new(0.09f, TR(-0.030f, 0.026f, 0.030f, 6f, -3f, -3f)), new(0.17f, TR(-0.042f, 0.034f, 0.045f, 10f, -5f, -5f)), new(0.24f, TR(-0.042f, 0.056f, 0.040f, 13f, -5f, -12f)),
            new(0.44f, TR(-0.042f, 0.058f, 0.040f, 13f, -5f, -13f)), new(0.485f, TR(-0.042f, 0.067f, 0.038f, 14f, -5f, -12f)), new(0.56f, TR(-0.052f, 0.040f, 0.050f, 9f, -7f, -7f)), new(0.66f, TR(-0.052f, 0.038f, 0.050f, 8f, -7f, -6f)),
            new(0.735f, TR(-0.046f, 0.030f, 0.045f, 6f, -5f, -3f)), new(0.80f, TR(-0.055f, 0.036f, -0.030f, 3f, 6f, 22f)), new(0.86f, TR(-0.055f, 0.034f, -0.008f, 4f, 6f, 24f)), new(0.90f, TR(-0.050f, 0.032f, -0.022f, 3f, 5f, 20f)), new(1f, Transform3D.Identity),
        };
        pose.RootOffset = Track(r, root);
        return pose;
    }

    /// <summary>Lays out the belt: 'offset' is how far the leading round still is from the feed position.</summary>
    void Belt(float offset, int rounds, float lift, in Transform3D follow)
    {
        var mm = _belt.Multimesh;
        int n = Mathf.Min(BeltCount, rounds), shown = 0;
        for (int i = 0; i < n; i++)
        {
            float s = offset + i * Pitch;
            if (s > 0.128f) break;
            var x = OnBelt(s, lift * Mathf.Exp(-i * 0.35f));
            mm.SetInstanceTransform(shown++, follow * x);
        }
        mm.VisibleInstanceCount = shown;
        _belt.Visible = shown > 0;
    }
}
