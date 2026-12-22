using System;
using Godot;
using static Nightglass.RigMath;

namespace Nightglass;

/// <summary>Modern polymer-frame 9 mm striker pistol.</summary>
public sealed partial class Pistol9Rig : BuiltRig
{
    const float Rake = 20f, BoreY = 0.0625f, Travel = 0.040f, SightY = 0.0832f;
    static readonly Transform3D Grip = GripFrame(Rake);
    static readonly Transform3D RightHold = RightGrip(0.0155f, Rake);
    static readonly Transform3D LeftHold = LeftSupport(0.0155f);
    static readonly Vector3 Down = Grip.Basis.Z;
    // palm under the base plate, fingers up along the front of the magazine
    static readonly Transform3D MagHold = Hand(new Vector3(-0.004f, 0, 0) + Down * 0.071f, new Vector3(0.42f, 0.25f, -0.86f), new Vector3(-0.35f, -0.9f, 0.2f));

    readonly MeshInstance3D _slide, _trigger, _mag, _top;

    public Pistol9Rig()
    {
        Id = WeaponId.Pistol9;
        Part(this, "Frame", Cached("p9.frame", Frame));
        _slide = Part(this, "Slide", Cached("p9.slide", Slide));
        _trigger = Part(this, "Trigger", Cached("p9.trigger", k => { k.Mat(WeaponMat.Polymer); TriggerBlade(k, 0.024f, 0.0072f); k.Mat(WeaponMat.Park).Box(0, -0.012f, -0.0022f, 0.0022f, 0.014f, 0.003f, 0.0006f); }), new Vector3(0, 0.0285f, -0.047f), false);
        _mag = Part(this, "Magazine", Cached("p9.mag", Magazine));
        _top = Part(_mag, "TopRounds", Cached("p9.top", TopRounds), default, false);
        MuzzlePoint = new Vector3(0, BoreY, -0.154f);
        SightPoint = new Vector3(0, SightY, 0.026f);
        EyeRelief = 0.38f;
        EjectPoint = new Vector3(0.010f, 0.071f, -0.042f);
        EjectsCases = true;
        HipOffset = new Vector3(0.112f, -0.138f, -0.335f);
    }

    static void Frame(MeshKit k)
    {
        k.Mat(WeaponMat.Polymer);
        k.Extrude(MeshKit.Plane.Side, P(-0.139f, 0.0470f, -0.139f, 0.0350f, -0.134f, 0.0310f, -0.080f, 0.0305f, -0.036f, 0.0290f, 0.000f, 0.0290f,
            0.020f, 0.0345f, 0.0335f, 0.0395f, 0.0350f, 0.0425f, 0.0290f, 0.0470f), -0.0135f, 0.0135f, 0.0028f, 3, 0.0022f);
        // trigger guard
        k.Ribbon(MeshKit.Plane.Side, P(-0.079f, 0.0315f, -0.0845f, 0.0240f, -0.0865f, 0.0090f, -0.0820f, -0.0010f, -0.0660f, -0.0048f, -0.0480f, -0.0040f, -0.0330f, 0.0010f, -0.0220f, 0.0100f), 0.0052f, -0.0062f, 0.0062f, 0.0014f, 5);
        for (int i = 0; i < 5; i++) k.Box(0, 0.0215f - i * 0.0042f, -0.0882f - 0.0004f * i, 0.011f, 0.0018f, 0.0016f, 0.0005f);
        // accessory rail
        for (int i = 0; i < 4; i++) k.Span(-0.0112f, 0.0112f, 0.0272f, 0.0316f, -0.1320f + i * 0.0125f, -0.1252f + i * 0.0125f, 0.0009f);
        k.Push(Grip);
        k.Mat(WeaponMat.Polymer).Loft(new MeshKit.Sec[] { new(-0.040f, 0, -0.002f, 0.0132f, 0.0255f, 3.2f), new(-0.022f, 0, 0, 0.0142f, 0.0246f, 2.9f), new(0.006f, 0, 0.0006f, 0.0154f, 0.0252f, 2.8f),
            new(0.036f, 0, 0, 0.0153f, 0.0246f, 2.9f), new(0.0560f, 0, 0.0004f, 0.0160f, 0.0262f, 3.2f), new(0.0610f, 0, 0.0006f, 0.0164f, 0.0268f, 3.2f) }, 26, 44, 0.0015f);
        // stippled panels follow the grip slightly proud of it
        k.Mat(WeaponMat.Stipple).Loft(new MeshKit.Sec[] { new(-0.012f, 0, -0.0012f, 0.0151f, 0.0238f, 2.9f), new(0.008f, 0, 0.0002f, 0.01585f, 0.0246f, 2.85f), new(0.034f, 0, 0, 0.01575f, 0.0240f, 2.9f),
            new(0.0500f, 0, 0, 0.0159f, 0.0240f, 3.0f) }, 14, 44, 0.0012f);
        k.Pop();
        // metal parts showing through the frame
        k.Mat(WeaponMat.Park);
        k.Span(-0.0144f, -0.0125f, 0.0378f, 0.0432f, -0.0420f, -0.0140f, 0.0007f);      // slide stop
        k.Span(-0.0152f, -0.0135f, 0.0390f, 0.0432f, -0.0215f, -0.0140f, 0.0006f);
        k.Span(-0.0142f, 0.0142f, 0.0385f, 0.0430f, -0.0700f, -0.0630f, 0.0008f);       // take-down bar
        k.Screw(-0.0135f, 0.0330f, -0.0400f, 0.0021f, 0.0005f, -1); k.Screw(0.0135f, 0.0330f, -0.0400f, 0.0021f, 0.0005f, 1);
        k.Screw(-0.0135f, 0.0350f, 0.0120f, 0.0018f, 0.0005f, -1); k.Screw(0.0135f, 0.0350f, 0.0120f, 0.0018f, 0.0005f, 1);
        k.Mat(WeaponMat.Polymer).Screw(-0.0142f, 0.0165f, -0.0205f, 0.0044f, 0.0016f, -1);   // magazine catch
        k.Mat(WeaponMat.StainlessMatte).Span(-0.0032f, 0.0032f, 0.0308f, 0.0316f, -0.118f, -0.100f, 0.0002f);
        // barrel and recoil spring guide
        k.Mat(WeaponMat.BareSteel).Barrel(-0.1535f, -0.060f, 0.0072f, 0.0045f, 0.05f, 0, BoreY, 32, 0.0008f);
        k.Mat(WeaponMat.Nitride).Span(-0.0058f, 0.0112f, 0.0600f, 0.0748f, -0.0610f, -0.0262f, 0.0008f);
        k.Mat(WeaponMat.BareSteel).Cyl(-0.1475f, -0.060f, 0.0030f, 0, 0.0516f, 16, 0.0005f);
        k.Mat(WeaponMat.Dark).Span(-0.0095f, 0.0095f, 0.0465f, 0.0490f, -0.100f, 0.020f, 0);
        k.Mat(WeaponMat.Paint).SideText("9MM", 0.0113f, 0.0688f, -0.0385f, 1, 0.0026f, 0.0004f, 0.0001f);
    }

    static void Slide(MeshKit k)
    {
        const float hw = 0.0128f, y0 = 0.0476f, y1 = 0.0758f, z0 = -0.1500f, zp0 = -0.0615f, zp1 = -0.0240f, z1 = 0.0360f;
        k.Mat(WeaponMat.Nitride);
        var full = P(-hw, y0, -hw, 0.0688f, -0.0092f, y1, 0.0092f, y1, hw, 0.0688f, hw, y0);
        k.Extrude(MeshKit.Plane.Front, full, z0 + 0.004f, zp0, 0.0008f, 1, -1, false, false, 0.0009f);
        // nose with a long front bevel
        k.Extrude(MeshKit.Plane.Front, full, z0, z0 + 0.004f, 0.0039f, 2, 0.0020f, true, false, 0.0009f);
        k.Extrude(MeshKit.Plane.Front, P(-hw, y0, -hw, 0.0688f, -0.0092f, y1, -0.0052f, y1, -0.0052f, 0.0598f, hw, 0.0598f, hw, y0), zp0, zp1, 0.0008f, 1, -1, false, false, 0.0008f);
        k.Extrude(MeshKit.Plane.Front, full, zp1, z1, 0.0012f, 1, -1, false, true, 0.0009f);
        for (int s = -1; s <= 1; s += 2)
        {
            for (int i = 0; i < 8; i++) Rib(s, 0.0315f - i * 0.0036f);
            for (int i = 0; i < 6; i++) Rib(s, -0.1360f + i * 0.0036f);
        }
        void Rib(int s, float z)
        {
            k.Push(s * hw, 0.0585f, z, 14f, 0, 0);
            k.Box(0, 0, 0, 0.0013f, 0.0185f, 0.0017f, 0.0006f);
            k.Pop();
        }
        k.Mat(WeaponMat.Park);
        k.Span(hw - 0.001f, hw + 0.0007f, 0.0640f, 0.0676f, -0.0238f, -0.0060f, 0.0006f);    // extractor
        k.Span(-0.0062f, 0.0062f, 0.0520f, 0.0720f, z1 - 0.001f, z1 + 0.0007f, 0.0006f);     // striker plate
        // sights
        k.Mat(WeaponMat.BlackSteel);
        k.Span(-0.0100f, 0.0100f, y1 - 0.0008f, y1 + 0.0026f, 0.0190f, 0.0275f, 0.0007f);
        k.Span(-0.0098f, -0.00235f, y1, SightY, 0.0205f, 0.0270f, 0.0005f);
        k.Span(0.00235f, 0.0098f, y1, SightY, 0.0205f, 0.0270f, 0.0005f);
        k.Extrude(MeshKit.Plane.Side, P(-0.1440f, y1 - 0.0005f, -0.1300f, y1 - 0.0005f, -0.1318f, SightY, -0.1410f, SightY), -0.0018f, 0.0018f, 0.0003f);
        k.Mat(WeaponMat.Dot);
        k.Cyl(0.0268f, 0.02712f, 0.0011f, -0.0052f, SightY - 0.0026f, 16, 0);
        k.Cyl(0.0268f, 0.02712f, 0.0011f, 0.0052f, SightY - 0.0026f, 16, 0);
        k.Cyl(-0.1318f, -0.13115f, 0.00125f, 0, SightY - 0.0021f, 16, 0);
        k.Mat(WeaponMat.Paint).SideText("NG-9  9X19", -hw, 0.0560f, -0.1090f, -1, 0.0042f, 0.00055f, 0.0001f);
        k.SideText("A 04719", hw, 0.0520f, -0.0550f, 1, 0.0030f, 0.0004f, 0.0001f);
    }

    static void Magazine(MeshKit k)
    {
        k.Push(Grip);
        k.Mat(WeaponMat.Blued).Loft(new MeshKit.Sec[] { new(-0.0500f, 0, 0.001f, 0.0080f, 0.0162f, 5f), new(-0.036f, 0, 0.001f, 0.0106f, 0.0168f, 6f), new(0.0600f, 0, 0.001f, 0.0106f, 0.0168f, 6f) }, 6, 36, 0.0008f, false);
        k.Mat(WeaponMat.Polymer).Loft(new MeshKit.Sec[] { new(0.0595f, 0, 0, 0.0152f, 0.0262f, 4f), new(0.0640f, 0, -0.0006f, 0.0158f, 0.0276f, 4f), new(0.0705f, 0, -0.0004f, 0.0148f, 0.0262f, 4f) }, 8, 40, 0.0016f);
        k.Mat(WeaponMat.Dark);
        for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 5; i++) k.Screw(s * 0.0106f, 0.010f, -0.020f + i * 0.0145f, 0.0013f, 0.0003f, s);
        k.Pop();
    }

    static void TopRounds(MeshKit k)
    {
        // the two uppermost rounds between the feed lips
        k.Push(Grip);
        for (int i = 0; i < 2; i++)
        {
            k.Push(i == 0 ? 0.0012f : -0.0026f, 0.0140f, -0.0520f + i * 0.0072f, -90f, 0, 0);
            Cartridge.Round(k, Cartridge.Of(WeaponId.Pistol9), 16);
            k.Pop();
        }
        k.Pop();
    }

    static Transform3D Offset(float along, float x = 0, float pitch = 0, float roll = 0) =>
        new(Basis.FromEuler(new Vector3(Mathf.DegToRad(pitch), 0, Mathf.DegToRad(roll))), Down * along + new Vector3(x, 0, 0));

    public override WeaponPose Pose(in WeaponAnim a)
    {
        float r = a.Reload;
        bool reloading = r >= 0f;
        float back = Cycle(a);
        if (reloading) back = a.ReloadFromEmpty ? 0.93f * (1f - EaseIn(r, 0.715f, 0.745f)) : 0f;
        else if (a.Rounds == 0) back = a.SinceShot < 0.031f ? back : 0.93f;
        _slide.Position = new Vector3(0, 0, back * Travel);
        _trigger.Rotation = new Vector3(-0.24f * a.Trigger, 0, 0);

        var pose = new WeaponPose { RightHand = RightHold, RightCurl = 0.72f, LeftHand = LeftHold, LeftCurl = 0.66f, RootOffset = Transform3D.Identity };
        if (!reloading)
        {
            _mag.Transform = Transform3D.Identity;
            _mag.Visible = true;
            _top.Visible = a.Rounds > 0;
            return pose;
        }

        // the old magazine drops free, the new one comes up from below the view
        bool fresh = r >= 0.25f;
        Transform3D mag;
        if (!fresh)
        {
            float u = L(r, 0.10f, 0.25f);
            mag = Offset(0.30f * u * u + 0.03f * u, 0, 14f * u * u, -6f * u);
        }
        else
        {
            Span<PoseKey> mk = stackalloc PoseKey[]
            {
                new(0.25f, new Transform3D(TR(0, 0, 0, 28f, 0, -24f).Basis, new Vector3(-0.115f, -0.30f, 0.07f))),
                new(0.44f, Offset(0.128f, -0.006f, 3f, -5f)),
                new(0.48f, Offset(0.108f)),
                new(0.545f, Offset(0f)),
            };
            mag = Track(r, mk);
        }
        _mag.Transform = mag;
        _mag.Visible = r < 0.24f || fresh;
        _top.Visible = fresh || !a.ReloadFromEmpty;

        Transform3D hold = mag * MagHold;
        Transform3D away = Hand(new Vector3(-0.10f, -0.26f, 0.06f), new Vector3(0.4f, 0.4f, -0.8f), new Vector3(-0.4f, -0.8f, 0.1f));
        Transform3D press = Hand(new Vector3(-0.030f, 0.012f, 0.000f), new Vector3(0.32f, 0.10f, -0.94f), new Vector3(-0.92f, -0.30f, 0.05f));
        Span<PoseKey> hands = stackalloc PoseKey[]
        {
            new(0.00f, LeftHold, 0.66f), new(0.07f, LeftHold, 0.62f), new(0.245f, away, 0.45f), new(0.262f, hold, 0.62f), new(0.575f, hold, 0.62f),
            new(0.60f, hold, 0.5f), new(0.705f, press, 0.45f), new(0.755f, press, 0.45f), new(0.90f, LeftHold, 0.66f), new(1f, LeftHold, 0.66f),
        };
        pose.LeftHand = Track(r, hands, out pose.LeftCurl);

        Span<PoseKey> root = stackalloc PoseKey[]
        {
            new(0f, Transform3D.Identity), new(0.15f, TR(-0.040f, 0.055f, 0.030f, 20f, 12f, -22f)), new(0.42f, TR(-0.045f, 0.062f, 0.040f, 24f, 16f, -26f)),
            new(0.535f, TR(-0.045f, 0.058f, 0.040f, 22f, 15f, -25f)), new(0.565f, TR(-0.045f, 0.069f, 0.038f, 25f, 15f, -24f)),
            new(0.70f, TR(-0.030f, 0.045f, 0.030f, 12f, 8f, -14f)), new(0.75f, TR(-0.030f, 0.043f, 0.022f, 9f, 8f, -13f)), new(1f, Transform3D.Identity),
        };
        pose.RootOffset = Track(r, root);
        return pose;
    }
}
