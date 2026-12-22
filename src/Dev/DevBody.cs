using System;
using System.Diagnostics;
using Godot;

namespace Nightglass;

/// <summary>Developer-only viewer: godot --path . -- --dev-body</summary>
public partial class DevBody : Node3D
{
    int _frame;
    public override void _Ready()
    {
        var sw = Stopwatch.StartNew();
        BodyMaterials.Prepare();
        BodyModel.PreloadAll();
        GD.Print("bodies built in ", sw.ElapsedMilliseconds, " ms");
        var env = new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.10f, 0.12f, 0.14f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.5f, 0.6f, 0.7f), AmbientLightEnergy = 0.55f, TonemapMode = Godot.Environment.ToneMapper.Aces, SsaoEnabled = true } };
        AddChild(env);
        var key = new DirectionalLight3D { RotationDegrees = new Vector3(-38, 150, 0), LightEnergy = 1.6f, ShadowEnabled = true }; AddChild(key);
        var rim = new DirectionalLight3D { RotationDegrees = new Vector3(-20, -30, 0), LightEnergy = 0.7f, LightColor = new Color(0.6f, 0.8f, 1f) }; AddChild(rim);
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(20, 20) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.22f, 0.24f), Roughness = 0.6f } });
        var cam = new Camera3D { Fov = 40 }; AddChild(cam);
        cam.LookAtFromPosition(new Vector3(0, 1.25f, -5.2f), new Vector3(0, 0.95f, 0));
        cam.Current = true;
        int tris = 0;
        for (int i = 0; i < 5; i++)
        {
            var m = BodyModel.Get((BodyStyle)i); m.Upload();
            foreach (var c in m.Chunks) tris += c.Intact.Index.Length / 3;
            GD.Print((BodyStyle)i, " tris so far ", tris, " verts ", m.Whole.SurfaceGetArrayLen(0));
            AddChild(new MeshInstance3D { Mesh = m.Whole, MaterialOverride = BodyMaterials.Get((BodyStyle)i), Position = new Vector3(-2.6f + i * 1.3f, 0, 0) });
        }
        // damage sample
        var bm = BodyModel.Get(BodyStyle.Standard);
        var st = new ChunkState[Rig.N];
        sw.Restart(); int ops = 0;
        for (int s = 0; s < Rig.N; s++)
        {
            st[s] = new ChunkState(bm.Chunks[s]);
            st[s].Carve(new CapsuleCarve { A = new(0.05f, 1.33f, -0.3f), B = new(0.03f, 1.30f, 0.3f), R = 0.013f, Rough = 0.003f }); ops++;
            st[s].Carve(new CapsuleCarve { A = new(-0.05f, 1.12f, -0.3f), B = new(-0.05f, 1.12f, 0.3f), R = 0.022f, Rough = 0.003f }); ops++;
            st[s].Carve(new SphereCarve { C = new(-0.06f, 1.38f, -0.10f), R = 0.065f, Rough = 0.02f }); ops++;
            st[s].Carve(new SphereCarve { C = new(0.10f, 0.72f, -0.06f), R = 0.075f, Rough = 0.02f }); ops++;
            st[s].Carve(new SphereCarve { C = new(0.40f, 1.16f, 0f), R = 0.085f, Rough = 0.02f }); ops++;
            st[s].Dent(new(-0.02f, 1.74f, -0.085f), new(0, 0, 1), 0.03f, 0.014f);
            st[s].Dent(new(0.02f, 1.24f, -0.115f), new(0, 0, 1), 0.035f, 0.014f);
            st[s].Stain(new(0.02f, 1.24f, -0.115f), 0.02f, 1f, Vector3.Down, 0.12f, 0.8f);
            st[s].Stain(new(-0.02f, 1.74f, -0.085f), 0.02f, 1f, Vector3.Down, 0.1f, 0.8f);
            st[s].Stain(new(-0.06f, 1.38f, -0.10f), 0.09f, 1f, Vector3.Down, 0.2f, 0.5f);
            st[s].Stain(new(0.05f, 1.33f, -0.1f), 0.03f, 1f, Vector3.Down, 0.15f, 0.5f);
        }
        GD.Print("carve ops: ", sw.Elapsed.TotalMilliseconds, " ms"); sw.Restart();
        for (int s = 0; s < Rig.N; s++)
        {
            var md = Mesher.Build(bm.Chunks[s], st[s]);
            AddChild(new MeshInstance3D { Mesh = md.ToMesh(), MaterialOverride = BodyMaterials.Get(BodyStyle.Standard), Position = new Vector3(0, 0, -1.9f), RotationDegrees = new Vector3(0, 12, 0) });
        }
        GD.Print("remesh 16 chunks: ", sw.Elapsed.TotalMilliseconds, " ms");
        _cam = cam;
    }
    Camera3D _cam;
    public override void _Process(double delta)
    {
        _frame++;
        if (_frame == 10) { Dev.Shot(this, "body_front"); _cam.LookAtFromPosition(new Vector3(0.1f, 1.45f, -3.3f), new Vector3(0, 1.2f, -1.9f)); }
        if (_frame == 20) { Dev.Shot(this, "body_wounds"); _cam.LookAtFromPosition(new Vector3(-2.0f, 1.65f, 2.2f), new Vector3(-0.6f, 1.05f, 0)); }
        if (_frame == 30) { Dev.Shot(this, "body_back"); GetTree().Quit(); }
    }
}

public static class Dev
{
    static string _dir;
    /// <summary>Capture folder, created on first use: the project's shots folder, or the user folder in an exported game.</summary>
    public static string Dir
    {
        get
        {
            if (_dir != null) return _dir;
            _dir = OS.HasFeature("template") ? OS.GetUserDataDir() + "/shots/" : ProjectSettings.GlobalizePath("res://shots/");
            System.IO.Directory.CreateDirectory(_dir);
            if (!System.IO.File.Exists(_dir + ".gdignore")) System.IO.File.WriteAllText(_dir + ".gdignore", "");
            return _dir;
        }
    }
    public static void Shot(Node n, string name) => n.GetViewport().GetTexture().GetImage().SavePng(Dir + name + ".png");
    public static bool Has(string arg) => Array.IndexOf(OS.GetCmdlineUserArgs(), arg) >= 0;
    public static string Value(string key)
    {
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith(key + "=")) return a[(key.Length + 1)..];
        return null;
    }
}

