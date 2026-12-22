using System;
using System.Collections.Generic;
using Godot;

namespace Nightglass;

/// <summary>Flat vector side views of the firearms (muzzle to the right), used in the shop list and as the preview fallback.</summary>
internal static class GunArt
{
    private sealed class Shape { public Vector2[][] Parts; public Rect2 Box; }
    private static readonly Dictionary<WeaponId, Shape> Shapes = Build();

    public static void Draw(CanvasItem c, WeaponId id, Rect2 area, Color fill, Color line)
    {
        if (!Shapes.TryGetValue(id, out var s)) return;
        float k = Mathf.Min(area.Size.X / s.Box.Size.X, area.Size.Y / s.Box.Size.Y);
        Vector2 off = area.GetCenter() - s.Box.GetCenter() * k;
        foreach (var part in s.Parts)
        {
            var p = new Vector2[part.Length + 1];
            for (int i = 0; i < part.Length; i++) p[i] = off + part[i] * k;
            p[^1] = p[0];
            c.DrawColoredPolygon(p.AsSpan(0, part.Length).ToArray(), fill);
            c.DrawPolyline(p, line, 1.6f, true);
        }
    }

    private static Vector2[] P(params float[] v)
    {
        var p = new Vector2[v.Length / 2];
        for (int i = 0; i < p.Length; i++) p[i] = new Vector2(v[2 * i], v[2 * i + 1]);
        return p;
    }

    private static Vector2[] R(float x0, float y0, float x1, float y1) => P(x0, y0, x1, y0, x1, y1, x0, y1);

    private static Vector2[] Guard(float x0, float x1, float y0, float y1) =>
        P(x0, y0, x0 + 0.5f, y1 - 0.4f, x0 + 1.2f, y1, x1 - 1f, y1, x1, y1 - 1f, x1, y0, x1 - 0.7f, y0, x1 - 0.7f, y1 - 1.2f, x1 - 1.3f, y1 - 0.7f, x0 + 1.4f, y1 - 0.7f, x0 + 0.8f, y0);

    private static Dictionary<WeaponId, Shape> Build()
    {
        var d = new Dictionary<WeaponId, Vector2[][]>
        {
            [WeaponId.Pistol9] = new[]
            {
                P(0, 0.4f, 0.5f, 0, 18.6f, 0, 19.2f, 0.7f, 19.2f, 3.1f, 0, 3.1f),
                P(1, 3.1f, 17.6f, 3.1f, 17.2f, 4.9f, 6.4f, 4.9f, 1.4f, 5.2f),
                P(1.2f, 5f, 6.6f, 5f, 5f, 13.6f, -0.6f, 13.6f),
                Guard(6.4f, 11f, 4.9f, 8.4f),
                R(17.4f, -0.7f, 18.2f, 0), R(0.6f, -0.7f, 1.8f, 0),
            },
            [WeaponId.Magnum500] = new[]
            {
                P(9.6f, 0, 26, 0, 26.4f, 0.5f, 26.4f, 4.4f, 25.4f, 5f, 9.6f, 5f),
                P(1, -0.2f, 9.8f, -0.2f, 9.8f, 0.8f, 4, 0.8f, 4, 6.3f, 9.8f, 6.3f, 9.8f, 7.2f, 2, 7.2f, 0.2f, 3),
                R(4.2f, 0.9f, 9.5f, 6.2f),
                P(0.4f, 3.2f, 3.6f, 7.2f, 2.4f, 15.2f, -3f, 15, -1.6f, 8),
                Guard(4.2f, 9.2f, 7.2f, 10.8f),
                P(-1.2f, -1.4f, 0.8f, -0.4f, 1.6f, 1.6f, 0.2f, 2), P(23.6f, -1.3f, 25.4f, -1.1f, 25.6f, 0, 22.8f, 0),
            },
            [WeaponId.Magnum5000] = new[]
            {
                P(10.4f, -0.4f, 31.5f, -0.4f, 32, 0.2f, 32, 5.8f, 30.6f, 6.6f, 10.4f, 6.6f),
                R(11, -1.7f, 30.4f, -0.8f),
                P(1, -0.8f, 10.6f, -0.8f, 10.6f, 0.4f, 4, 0.4f, 4, 7.4f, 10.6f, 7.4f, 10.6f, 8.6f, 2, 8.6f, 0, 3),
                R(4.2f, 0.5f, 10.3f, 7.3f),
                P(0.2f, 3.6f, 3.6f, 8.6f, 2.4f, 17, -3.8f, 16.8f, -2f, 8.8f),
                Guard(4.4f, 9.8f, 8.6f, 12.6f),
                P(-1.8f, -2.4f, 0.8f, -1f, 1.6f, 1.6f, 0, 2),
            },
            [WeaponId.Ak47] = new[]
            {
                P(0, 4.6f, 20, 3.4f, 20, 7.6f, 3, 12.4f, 0, 12),
                P(20, 1.6f, 44, 1.6f, 46, 3, 46, 7.6f, 20, 7.6f),
                P(23, 7.6f, 27.2f, 7.6f, 25.6f, 15.4f, 21.4f, 15),
                Guard(27.4f, 32, 7.6f, 11),
                P(32.4f, 7.6f, 38.6f, 7.6f, 40, 13, 43, 18.4f, 46.6f, 22.2f, 42.2f, 25.6f, 37.6f, 21, 34, 14.6f),
                P(46, 3.8f, 61, 4.2f, 61, 7.4f, 46, 7.6f), R(46, 1.4f, 62, 3.2f),
                R(61, 4.6f, 86, 5.8f), P(77, 0.4f, 78.6f, 0.4f, 79.6f, 4.6f, 76, 4.6f), R(43, 0.2f, 46, 1.6f),
            },
            [WeaponId.Ak50] = new[]
            {
                P(0, 4.2f, 19, 2.8f, 19, 8, 3, 13.2f, 0, 12.8f),
                P(19, 0.8f, 45, 0.8f, 47, 2.4f, 47, 8, 19, 8),
                P(22, 8, 26.6f, 8, 25, 16.2f, 20.4f, 15.8f),
                Guard(27, 32, 8, 11.6f),
                P(32.4f, 8, 41, 8, 42, 13.4f, 44.4f, 18.4f, 37.4f, 21, 34, 14.6f),
                P(47, 3, 65, 3.4f, 65, 8.2f, 47, 8.4f), R(47, 0.4f, 66, 2.4f),
                R(65, 3.8f, 88, 5.8f), R(88, 2.8f, 95, 6.8f), P(80, -0.8f, 81.8f, -0.8f, 83, 3.8f, 79, 3.8f), R(43.6f, -0.8f, 47, 0.8f),
            },
            [WeaponId.M249] = new[]
            {
                P(0, 3.2f, 5, 2.2f, 21, 2.6f, 21, 7, 9, 8, 4, 13, 0, 12.6f),
                P(21, 0.8f, 57, 0.8f, 57, 8.6f, 21, 8.6f), P(24, -1.4f, 45, -1.4f, 47, 0.8f, 22, 0.8f),
                P(25, 8.6f, 29.4f, 8.6f, 27.8f, 16.6f, 23.4f, 16.2f),
                Guard(29.8f, 34.4f, 8.6f, 12),
                P(36, 9, 51, 9, 51, 21.6f, 49, 23, 38, 23, 36, 21.6f),
                P(57, 2.4f, 73, 2.8f, 73, 8, 57, 8.4f), R(73, 3.4f, 100, 5), R(100, 2.6f, 105, 5.8f),
                P(74, 5, 76, 5, 71, 21, 69, 21), P(76, 5, 78, 5, 83, 21, 81, 21), P(90, -0.6f, 91.6f, -0.6f, 92.4f, 3.4f, 89, 3.4f),
                P(52, -3.4f, 61, -3.4f, 61, -2.4f, 54, -2.4f, 54, 0.8f, 52.6f, 0.8f),
            },
        };
        var o = new Dictionary<WeaponId, Shape>();
        foreach (var (id, parts) in d)
        {
            var box = new Rect2(parts[0][0], Vector2.Zero);
            foreach (var part in parts) foreach (var p in part) box = box.Expand(p);
            o[id] = new Shape { Parts = parts, Box = box };
        }
        return o;
    }
}

/// <summary>Shop preview: a small lit 3D stage with its own world, or a vector drawing when no model provider is set.</summary>
internal partial class GunStage : Control
{
    public GameUi Ui;
    private SubViewport _view;
    private Node3D _pivot;
    private Camera3D _cam;
    private readonly Dictionary<WeaponId, Node3D> _models = new();
    private WeaponId _id;
    private bool _live;
    private float _yaw, _fade;

    public GunStage() { MouseFilter = MouseFilterEnum.Ignore; }

    private void Build()
    {
        _view = new SubViewport
        {
            OwnWorld3D = true,
            TransparentBg = true,
            Msaa3D = Viewport.Msaa.Msaa4X,
            HandleInputLocally = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            Size = new Vector2I(1350, 636),
        };
        AddChild(_view);
        var sky = new ShaderMaterial { Shader = new Shader { Code = UiShaders.Studio } };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.ClearColor,
            Sky = new Sky { SkyMaterial = sky, RadianceSize = Sky.RadianceSizeEnum.Size128 },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = 1.0f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 1.15f,
        };
        _view.AddChild(new WorldEnvironment { Environment = env });
        Lamp(new Vector3(-34, 24, 0), new Color(1f, 0.92f, 0.80f), 2.0f);
        Lamp(new Vector3(-14, -128, 0), new Color(0.40f, 0.88f, 1f), 1.5f);
        Lamp(new Vector3(22, 165, 0), new Color(1f, 0.66f, 0.30f), 0.7f);
        _cam = new Camera3D { Fov = 18f, Near = 0.02f, Far = 40f };
        _view.AddChild(_cam);
        _pivot = new Node3D();
        _view.AddChild(_pivot);
    }

    private void Lamp(Vector3 degrees, Color col, float energy) =>
        _view.AddChild(new DirectionalLight3D { RotationDegrees = degrees, LightColor = col, LightEnergy = energy, ShadowEnabled = false });

    public void Show(WeaponId id, WeaponState state)
    {
        _id = id;
        _yaw = -0.35f;
        _fade = 0f;
        _live = false;
        if (Ui.WeaponPreview != null)
        {
            if (_view == null) Build();
            if (!_models.TryGetValue(id, out var m) || !IsInstanceValid(m))
            {
                try { m = Ui.WeaponPreview(id); }
                catch (Exception e) { GD.PushWarning("Weapon preview failed: " + e.Message); m = null; }
                if (m != null && m.GetParent() != null) m = m.Duplicate() as Node3D;
                if (m != null) _pivot.AddChild(m);
                _models[id] = m;
            }
            foreach (var (k, v) in _models) if (v != null && IsInstanceValid(v)) v.Visible = k == id;
            _live = m != null;
            if (_live)
            {
                PoseIdle(m, state);
                Frame3D(m);
            }
        }
        if (_view != null) _view.RenderTargetUpdateMode = _live ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        QueueRedraw();
    }

    public void Stop()
    {
        // The picture stays on screen while the shop fades out; only the rendering stops.
        if (_view != null) _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
    }

    private static void PoseIdle(Node3D m, WeaponState state)
    {
        if (m is not WeaponRig rig) return;
        try { rig.Pose(new WeaponAnim { SinceShot = 99f, ShotInterval = 1f / Mathf.Max(0.1f, state.Rate), Reload = -1f, Stroke = -1f, Rounds = state.Rounds }); }
        catch (Exception e) { GD.PushWarning("Weapon preview pose failed: " + e.Message); }
    }

    private void Frame3D(Node3D m)
    {
        m.Transform = Transform3D.Identity;
        Aabb box = default;
        bool any = false;
        Collect(m, Transform3D.Identity, ref box, ref any);
        if (!any) box = new Aabb(new Vector3(-0.05f, -0.1f, -0.3f), new Vector3(0.1f, 0.2f, 0.5f));
        Vector3 mid = box.GetCenter();
        m.Position = -mid;
        float halfW = new Vector2(box.Size.X, box.Size.Z).Length() / 2f, halfH = box.Size.Y / 2f;
        float tan = Mathf.Tan(Mathf.DegToRad(_cam.Fov) / 2f), aspect = (float)_view.Size.X / _view.Size.Y;
        float dist = Mathf.Max(halfW * 1.10f / (tan * aspect), halfH * 1.55f / tan) + halfW * 0.4f;
        _cam.Position = new Vector3(0, dist * 0.12f, dist);
        _cam.LookAt(new Vector3(0, -halfH * 0.05f, 0), Vector3.Up);
    }

    private static void Collect(Node n, Transform3D x, ref Aabb box, ref bool any)
    {
        foreach (var child in n.GetChildren())
        {
            var cx = x;
            if (child is Node3D n3)
            {
                if (!n3.Visible) continue;
                cx = x * n3.Transform;
                if (n3 is GeometryInstance3D g and not GpuParticles3D and not CpuParticles3D)
                {
                    var b = cx * g.GetAabb();
                    if (b.Size.LengthSquared() > 1e-8f) { box = any ? box.Merge(b) : b; any = true; }
                }
            }
            Collect(child, cx, ref box, ref any);
        }
    }

    public void Tick(float dt, WeaponState state)
    {
        _yaw += dt * 0.42f;
        _fade = Mathf.MoveToward(_fade, 1f, dt * 6f);
        // -90 degrees turns the muzzle (-Z) to the right of the screen.
        if (_live) _pivot.Rotation = new Vector3(0, -Mathf.Pi / 2f + _yaw, 0);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size);
        if (r.Size.X < 10) return;
        float cx = r.Size.X / 2f, floor = r.Size.Y * 0.765f;
        // turntable rings
        for (int i = 0; i < 3; i++)
        {
            float rx = 370 - i * 95, ry = rx * 0.115f;
            Ng.Ellipse(this, new Vector2(cx, floor), rx, ry, Ng.A(Ng.Cyan, 0.13f + 0.06f * i), 1.6f);
        }
        for (int i = 0; i < 24; i++)
        {
            var v = Vector2.FromAngle(i * Mathf.Tau / 24f + _yaw);
            DrawLine(new Vector2(cx + v.X * 370, floor + v.Y * 42.5f), new Vector2(cx + v.X * 386, floor + v.Y * 44.4f), Ng.A(Ng.Cyan, 0.28f), 1.6f, true);
        }
        if (_live) DrawTextureRect(_view.GetTexture(), r, false, new Color(1, 1, 1, _fade));
        else
        {
            float sway = Mathf.Sin(_yaw * 1.6f) * 6f;
            var area = new Rect2(r.Size.X * 0.13f + (1f - Ng.Ease(_fade)) * 40f, r.Size.Y * 0.17f + sway, r.Size.X * 0.74f, r.Size.Y * 0.56f);
            GunArt.Draw(this, _id, area, Ng.A(Ng.Soft, 0.30f * _fade), Ng.A(Ng.Cyan, 0.85f * _fade));
        }
    }
}
