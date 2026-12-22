using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Nightglass;

/// <summary>Game flow: area selector, play, pause and shop. Owns everything that outlives an encounter.</summary>
public partial class Main : Node, IGameHost
{
    public enum Mode { Menu, Play, Paused, Shop }
    public Mode State { get; private set; } = Mode.Menu;

    public Loadout Loadout { get; } = new();
    public HudData Hud { get; } = new();
    public AreaId LastArea { get; private set; } = AreaId.Condition;

    public Room Room; public WalkerManager Mgr; public Fx FxNode; public Player Player; public GameUi Ui;
    Node3D _world; ColorRect _fade, _lens; float _fadeT; Task _load; int _warm; bool _warmDone;
    bool _firePress, _aimPress, _fireBlock, _aimBlock, _reload, _care; int _select; Vector2 _look;
    float _fpsT, _noticeT; int _fpsN; string _notice; Color _noticeCol; public bool FocusPause = true;
    static readonly Vector2I WinSize = new(2560, 1440);

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        if (Dev.Has("--boot-test")) { GD.Print("boot ok"); GetTree().Quit(); return; }
        _load = Task.Run(() => { Task a = Task.Run(SoundBank.Generate), b = Task.Run(BodyMaterials.Prepare); BodyModel.PreloadAll(); Task.WaitAll(a, b); });
        if (Dev.Has("--dev-body")) { _load.Wait(); AddChild(new DevBody()); SetProcess(false); SetPhysicsProcess(false); return; }
        AddChild(new Sfx { Name = "Sfx" });
        if (Dev.Value("--dev-walk") != null) { _load.Wait(); AddChild(new DevWalk()); SetProcess(false); SetPhysicsProcess(false); return; }
        FocusPause = !Dev.Has("--no-focus-pause"); if (Dev.Has("--mute")) Sfx.Muted = true;

        SetupWindow();
        _world = new Node3D { Name = "World" }; AddChild(_world);
        var lens = new CanvasLayer { Layer = -5, Name = "Lens" }; AddChild(lens); _lens = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false, Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/lens.gdshader") } }; _lens.SetAnchorsPreset(Control.LayoutPreset.FullRect); lens.AddChild(_lens);
        Ui = new GameUi { Name = "Ui" }; AddChild(Ui); Ui.WeaponPreview = id => WeaponRigFactory.Create(id);
        Ui.CardApproach = Still("approach"); Ui.CardCondition = Still("condition"); Ui.Init(this);
        var fl = new CanvasLayer { Layer = 90 }; AddChild(fl); _fade = new ColorRect { Color = new Color(0.006f, 0.010f, 0.012f, 0), MouseFilter = Control.MouseFilterEnum.Ignore }; _fade.SetAnchorsPreset(Control.LayoutPreset.FullRect); fl.AddChild(_fade);
        RoomSelect();
        if (Dev.Value("--auto") != null) AddChild(new AutoTest { Game = this });
    }

    static Texture2D Still(string n)
    {
        string p = $"res://art/card_{n}.png"; string abs = ProjectSettings.GlobalizePath(p); if (!System.IO.File.Exists(abs)) return null;
        var im = Image.LoadFromFile(abs); if (im == null) return null; im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
    }

    // ---- window ------------------------------------------------------------------------------

    void SetupWindow()
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 0; GetWindow().Title = "Nightglass"; Callable.From(() => DisplayServer.WindowSetTitle("Nightglass")).CallDeferred();
        if (DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed) Windowed();
    }

    static void Windowed()
    {
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, false); DisplayServer.WindowSetSize(WinSize);
        int s = DisplayServer.WindowGetCurrentScreen(); var r = DisplayServer.ScreenGetUsableRect(s); var p = r.Position + (r.Size - WinSize) / 2; p.Y = Math.Max(p.Y, r.Position.Y + 32); DisplayServer.WindowSetPosition(p);
    }

    public bool Fullscreen => DisplayServer.WindowGetMode() is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
    void ToggleFullscreen() { if (Fullscreen) Windowed(); else DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen); }
    static bool VSyncOn => DisplayServer.WindowGetVsyncMode() != DisplayServer.VSyncMode.Disabled;

    // ---- IGameHost ---------------------------------------------------------------------------

    void Enter(Mode m)
    {
        State = m; bool play = m == Mode.Play; GetTree().Paused = !play;
        Input.MouseMode = play && FocusPause ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        if (play) { _fireBlock = Input.IsMouseButtonPressed(MouseButton.Left); _aimBlock = Input.IsMouseButtonPressed(MouseButton.Right); _firePress = _aimPress = _reload = _care = false; _select = 0; _look = Vector2.Zero; }
        Sfx.LoopDuck(!play && m != Mode.Menu);
    }

    void EnsureLoaded()
    {
        _load.Wait(); Sfx.Ready_ = true;
        while (!_warmDone) WarmStep();
    }

    void WarmStep()
    {
        if (_warm < 5) BodyModel.Get((BodyStyle)_warm).Upload();
        else if (_warm < 10) BodyMaterials.Get((BodyStyle)(_warm - 5));
        else if (_warm < 10 + Weapons.Count) WeaponRigFactory.Create((WeaponId)(_warm - 10)).Free();
        else _warmDone = true;
        _warm++;
    }

    public void EnterArea(AreaId area)
    {
        EnsureLoaded();
        LastArea = area; Hud.Instruments = false; Hud.Group = GroupKind.Mixed; Hud.GroupCount = 3;
        Fresh(area, true);
        Sfx.Loop(area == AreaId.Approach ? Snd.AmbienceHall : Snd.AmbienceLab);
    }

    /// <summary>Start a fresh encounter. Weapon settings and ammunition choices survive.</summary>
    void Fresh(AreaId area, bool rebuild)
    {
        Mgr?.Clear();
        if (rebuild || Room == null || Room.Pads.Count > 0)
        {
            if (Room != null) { _world.RemoveChild(Room); Room.Free(); Room = null; }
            Room = RoomFactory.Create(area); _world.AddChild(Room);
        }
        if (Mgr == null) { Mgr = new WalkerManager { Name = "Walkers" }; _world.AddChild(Mgr); Mgr.PlayerStruck = (w, d, a) => Player.TakeBlow(w, d, a); Mgr.Shake = (at, amp) => Player?.Trauma(amp / (1f + 0.35f * (at - Player.Pos).Length())); }
        if (FxNode == null) { FxNode = new Fx { Name = "Fx" }; _world.AddChild(FxNode); }
        Mgr.Setup(Room); FxNode.Setup(Mgr.World);
        Loadout.Refill();
        if (Player == null) { Player = new Player { Name = "Player", Loadout = Loadout }; _world.AddChild(Player); }
        Player.Visible = true; Player.SetBodyVisible(true); Player.Cam.Current = true; Player.Reset(Room, Mgr);
        Mgr.SpawnOpening(Room.Layout, Player.Pos); Mgr.Selected = Mgr.Walkers.Count > 0 ? Mgr.Walkers[0] : null;
        Hud.RoomName = Room.Layout.Title; Hud.Area = area; Hud.RoomIntro = 0; _notice = null; _noticeT = 0; _fadeT = 1f;
        Ui.HideAll(); Enter(Mode.Play);
        Player.Update(0.0001f, default);
    }

    public void Resume() { if (State is Mode.Paused or Mode.Shop) { Ui.HideAll(); Enter(Mode.Play); } }
    public void RestartRoom() { if (Room != null && State != Mode.Menu) Fresh(LastArea, false); }

    public void RoomSelect()
    {
        Mgr?.Clear(); FxNode?.ClearAll();
        if (Room != null) { _world.RemoveChild(Room); Room.Free(); Room = null; }
        if (Player != null) { Player.Visible = false; Player.SetBodyVisible(false); }
        Enter(Mode.Menu); Ui.ShowAreaSelect(LastArea); Sfx.Loop(Snd.MenuDrone); Hud.ShowDot = false; Hud.WeaponLine = Hud.Prompt = null; Hud.ShowGroup = false;
    }

    public void QuitGame() => GetTree().Quit();
    public void CycleGroupKind() => Hud.Group = (GroupKind)(((int)Hud.Group + 1) % 5);
    public void ChangeGroupCount(int d) => Hud.GroupCount = Math.Clamp(Hud.GroupCount + d, 1, 40);

    public void SpawnGroup()
    {
        if (Room == null || !Room.Layout.HasShop) return;
        Mgr.SpawnGroup(Hud.Group, Hud.GroupCount, Player.Pos, Room.Layout); Mgr.Selected = Mgr.Walkers.Count > 0 ? Mgr.Walkers[0] : null;
        if (State == Mode.Paused) Resume();
    }

    public void ShopEquip(WeaponId gun) { if (State != Mode.Shop) return; if (!Player.ArmsLost && gun != Loadout.Held) Player.Select(gun); Resume(); }
    public void ShopLeave() { if (State == Mode.Shop) Resume(); }

    public void UiSfx(UiSound s)
    {
        if (!Sfx.Ready_) return;
        Sfx.Ui(s switch { UiSound.Move => Snd.UiMove, UiSound.Select => Snd.UiSelect, UiSound.Back => Snd.UiBack, UiSound.Adjust => Snd.UiAdjust, UiSound.Denied => Snd.UiDenied, _ => Snd.UiEquip });
    }

    void Pause() { if (State != Mode.Play) return; Enter(Mode.Paused); Ui.ShowPause(Room.Layout.HasShop); }

    public bool ShopNear => Room != null && Room.Layout.HasShop && (Player.Pos - Room.Layout.ShopCounter).Flat().Length() <= 3.7f;

    void OpenShop()
    {
        if (!ShopNear) return;
        Enter(Mode.Shop); Ui.ShowShop(Loadout.Current.Def.IsGun ? Loadout.Held : WeaponId.Pistol9); Sfx.Ui(Snd.ShopOpen);
    }

    // ---- input -------------------------------------------------------------------------------

    public override void _Notification(int what)
    {
        if ((what == NotificationApplicationFocusOut || what == NotificationWMWindowFocusOut) && FocusPause && State == Mode.Play) Pause();
    }

    public override void _Input(InputEvent e)
    {
        if (Ui == null) return;
        if (e is InputEventMouseMotion mm) { if (State == Mode.Play) _look += mm.ScreenRelative; return; }
        if (e is InputEventMouseButton mb && mb.Pressed && State == Mode.Play)
        {
            if (mb.ButtonIndex == MouseButton.Left) _firePress = true; else if (mb.ButtonIndex == MouseButton.Right) _aimPress = true;
            return;
        }
        if (e is not InputEventKey k || !k.Pressed || k.Echo) { if (e is InputEventKey r && r.Pressed && r.Echo && State == Mode.Play) CountKeys(r); return; }
        Key c = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
        switch (c)
        {
            case Key.F10: DisplayServer.WindowSetVsyncMode(VSyncOn ? DisplayServer.VSyncMode.Disabled : DisplayServer.VSyncMode.Enabled); GetViewport().SetInputAsHandled(); return;
            case Key.F11: ToggleFullscreen(); GetViewport().SetInputAsHandled(); return;
            case Key.F5: if (State is Mode.Play or Mode.Paused) { RestartRoom(); GetViewport().SetInputAsHandled(); } return;
        }
        if (State != Mode.Play) return;
        GetViewport().SetInputAsHandled();
        if (c >= Key.Key1 && c <= Key.Key7) { _select = (int)(c - Key.Key0); return; }
        switch (c)
        {
            case Key.Escape: Pause(); return;
            case Key.F1: Hud.Instruments = !Hud.Instruments; return;
            case Key.R: _reload = true; return;
            case Key.F: _care = true; return;
            case Key.E: OpenShop(); return;
        }
        if (!Room.Layout.HasShop) return;
        if (c == Key.V) CycleGroupKind(); else if (c == Key.Z) SpawnGroup(); else CountKeys(k);
    }

    void CountKeys(InputEventKey k)
    {
        if (Room == null || !Room.Layout.HasShop) return;
        Key c = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
        if (c is Key.Minus or Key.KpSubtract || k.Keycode is Key.Minus or Key.KpSubtract) ChangeGroupCount(-1);
        else if (c is Key.Equal or Key.Plus or Key.KpAdd || k.Keycode is Key.Plus or Key.Equal or Key.KpAdd) ChangeGroupCount(1);
    }

    static bool Down(Key k) => Input.IsPhysicalKeyPressed(k);

    PlayerInput Gather()
    {
        bool lmb = Input.IsMouseButtonPressed(MouseButton.Left), rmb = Input.IsMouseButtonPressed(MouseButton.Right); if (!lmb) _fireBlock = false; if (!rmb) _aimBlock = false;
        var p = new PlayerInput
        {
            Move = new Vector2((Down(Key.D) ? 1 : 0) - (Down(Key.A) ? 1 : 0), (Down(Key.W) ? 1 : 0) - (Down(Key.S) ? 1 : 0)), Look = _look, Sprint = Down(Key.Shift), Crouch = Down(Key.Ctrl),
            Fire = lmb && !_fireBlock, Aim = rmb && !_aimBlock, FirePressed = _firePress && !_fireBlock, AimPressed = _aimPress && !_aimBlock, Reload = _reload, Care = _care, Select = _select,
            Flex = Hud.Instruments && Down(Key.Space), Curl = Hud.Instruments && Down(Key.G)
        };
        _look = Vector2.Zero; _firePress = _aimPress = _reload = _care = false; _select = 0; return p;
    }

    // ---- frame -------------------------------------------------------------------------------

    bool _flex, _curl;

    public override void _PhysicsProcess(double delta)
    {
        if (State != Mode.Play || Room == null) return;
        float dt = (float)delta; foreach (var p in Room.Pads) p.Tick(dt);
        var pv = new PlayerView { Pos = Player.Pos, Eye = Player.EyePos, Vel = Player.Vel, Radius = Player.Radius, Flex = _flex, Curl = _curl };
        Mgr.Tick(dt, pv); FxNode.Tick(dt);
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, 0.1);
        _fpsT += (float)delta; _fpsN++; if (_fpsT >= 0.25f) { Hud.Fps = _fpsN / _fpsT; _fpsT = 0; _fpsN = 0; }
        if (_load.IsCompleted && !_warmDone) { if (!Sfx.Ready_) Sfx.Ready_ = true; WarmStep(); }
        if (_fadeT > 0) { _fadeT = MathF.Max(0, _fadeT - dt * 2.4f); _fade.Color = _fade.Color with { A = _fadeT * _fadeT }; }
        if (State == Mode.Play && Room != null)
        {
            var inp = Gather(); _flex = inp.Flex; _curl = inp.Curl;
            Player.Update(dt, inp); Hud.RoomIntro += dt; _noticeT = MathF.Max(0, _noticeT - dt);
            if (Player.Condition <= 0) { Fresh(LastArea, false); Notice("Condition depleted - encounter restarted", new Color(1f, 0.42f, 0.36f), 3.5f); }
            else if (!Room.Layout.Playable.Grow(1.5f).HasPoint(Player.Pos + Vector3.Up * 0.5f)) Fresh(LastArea, false);
        }
        if (Room != null && State != Mode.Menu)
        {
            Room.Animate(State == Mode.Play ? dt : 0);
            Mgr.Render(State == Mode.Play ? (float)Engine.GetPhysicsInterpolationFraction() : 1f); FxNode.Render(State == Mode.Play ? dt : 0);
        }
        _lens.Visible = Room != null && State != Mode.Menu;
        FillHud();
    }

    void Notice(string s, Color c, float t) { _notice = s; _noticeCol = c; _noticeT = t; }

    void FillHud()
    {
        var h = Hud; h.Resolution = DisplayServer.WindowGetSize(); h.VSync = VSyncOn;
        if (Room == null || State == Mode.Menu) return;
        var g = Loadout.Current; bool gun = g.Def.IsGun; var p = Player;
        h.ShowGroup = Room.Layout.HasShop; h.ShowDot = !p.ArmsLost && !p.Reloading && p.Aim < 0.5f && State == Mode.Play;
        h.WeaponLine = p.ArmsLost ? "Both arms impaired   Weapon unusable" : gun ? $"{g.Def.Name}   {g.Rounds} / {g.Def.Capacity}   {g.Ammo}" : "Knife   Left click  Slash   Right click  Stab";
        if (p.ArmorWarn > 0) { h.Prompt = "ARMOR  Stopped by the vest"; h.PromptColor = new Color(1f, 0.80f, 0.25f); }
        else if (_noticeT > 0) { h.Prompt = _notice; h.PromptColor = _noticeCol; }
        else if (p.CareFlash > 0) { h.Prompt = "Emergency care applied"; h.PromptColor = new Color(0.45f, 1f, 0.75f); }
        else if (gun && p.Reloading) { h.Prompt = "Reloading"; h.PromptColor = new Color(0.75f, 0.85f, 0.88f); }
        else if (gun && g.Rounds == 0 && !p.ArmsLost) { h.Prompt = "R  Empty - reload"; h.PromptColor = new Color(1f, 0.50f, 0.38f); }
        else if (p.Loss > 0.0001f && !p.CareUsed) { h.Prompt = "F  Emergency care"; h.PromptColor = new Color(0.45f, 1f, 0.75f); }
        else if (ShopNear) { h.Prompt = "E  Open weapon shop"; h.PromptColor = new Color(0.55f, 0.92f, 1f); }
        else h.Prompt = null;
        h.Condition = p.Condition; h.Loss = p.Loss; h.CareUsed = p.CareUsed; h.HurtFlash = p.HurtFlash; h.LowCondition = Math.Clamp((45 - p.Condition) / 45f, 0, 1); h.HurtDir = p.HurtDir;
        if (!h.Instruments) return;
        h.Restrictions = p.Restrictions();
        h.WeaponDetail = p.ArmsLost ? "None usable" : gun ? $"{g.Def.Name}   {g.Rounds} / {g.Def.Capacity}   {g.Ammo}   {g.Rate:0.##} shots/s" : "Knife";
        while (h.Walkers.Count < Mgr.Walkers.Count) h.Walkers.Add(new WalkerInfo()); while (h.Walkers.Count > Mgr.Walkers.Count) h.Walkers.RemoveAt(h.Walkers.Count - 1);
        h.SelectedWalker = -1;
        for (int i = 0; i < Mgr.Walkers.Count; i++)
        {
            var w = Mgr.Walkers[i]; var o = h.Walkers[i]; o.Number = w.Number; o.Type = w.Spec.Type; o.Status = w.Status; o.Condition = w.Condition; o.MaxCondition = w.MaxCondition; o.KnockoutLeft = w.KnockoutLeft; o.ProjectileExits = w.Exits;
            if (w == Mgr.Selected) h.SelectedWalker = i;
        }
        if (Mgr.Selected != null) { h.Subject ??= new SubjectReadout(); Mgr.Selected.Fill(h.Subject); } else h.Subject = null;
        h.BloodMoving = Fx.Moving; h.BloodSettled = Fx.Settled;
    }
}

