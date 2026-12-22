using System;
using Godot;

namespace Nightglass;

/// <summary>
/// The complete interface: area selector, controls page, pause menu, weapon shop, HUD and live instruments.
/// Reads <see cref="IGameHost.Hud"/> every frame and issues commands through <see cref="IGameHost"/>.
/// </summary>
public partial class GameUi : CanvasLayer
{
    public enum Screen { None, AreaSelect, Controls, Pause, Shop }

    public Screen Active { get; private set; } = Screen.None;

    /// <summary>Optional weapon model provider for the shop preview.</summary>
    public Func<WeaponId, Node3D> WeaponPreview;
    /// <summary>Optional card illustrations (16:10).</summary>
    public Texture2D CardApproach, CardCondition;

    internal IGameHost Host;

    private const float FadeTime = 0.12f;

    private ColorRect _hurt, _veil, _back;
    private ShaderMaterial _hurtMat, _veilMat, _backMat;
    private HudView _hud;
    private InstrumentsView _instruments;
    private AreaSelectScreen _area;
    private ControlsScreen _controls;
    private PauseScreen _pause;
    private ShopScreen _shop;
    private FpsView _fps;

    private float _veilFade, _backFade, _veilMode;
    private ulong _lastUsec;
    private Vector2 _pointer;
    private bool _pointerLive, _pointerKnown;
    private float _sinceOpen, _travel;

    public GameUi()
    {
        ProcessMode = ProcessModeEnum.Always;
        Layer = 20;
    }

    public void Init(IGameHost host)
    {
        bool first = Host == null;
        Host = host;
        if (!first) return;
        Ng.Ensure();

        (_hurt, _hurtMat) = Overlay(UiShaders.Hurt);
        AddChild(_hud = new HudView { Ui = this });
        AddChild(_instruments = new InstrumentsView { Ui = this });
        (_veil, _veilMat) = Overlay(UiShaders.Veil);
        (_back, _backMat) = Overlay(UiShaders.Backdrop);
        AddScreen(_area = new AreaSelectScreen());
        AddScreen(_controls = new ControlsScreen());
        AddScreen(_pause = new PauseScreen());
        AddScreen(_shop = new ShopScreen());
        AddChild(_fps = new FpsView { Ui = this });
        _lastUsec = Time.GetTicksUsec();
    }

    private (ColorRect, ShaderMaterial) Overlay(string code)
    {
        var mat = new ShaderMaterial { Shader = new Shader { Code = code } };
        var rect = new ColorRect { Material = mat, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(rect);
        return (rect, mat);
    }

    private void AddScreen(UiScreen s)
    {
        AddChild(s);
        s.Setup(this);
    }

    public override void _EnterTree() { if (Host != null) Ng.Ensure(); }
    public override void _ExitTree() => Ng.Release();

    // ---- public commands ---------------------------------------------------------------------

    public void ShowAreaSelect(AreaId highlight)
    {
        _area.Focus = (int)highlight;
        Switch(Screen.AreaSelect);
    }

    public void ShowPause(bool approach)
    {
        _pause.Configure(approach);
        Switch(Screen.Pause);
    }

    public void ShowShop(WeaponId gun)
    {
        _shop.Open(gun);
        Switch(Screen.Shop);
    }

    public void HideAll() => Switch(Screen.None);

    internal void OpenControls() => Switch(Screen.Controls);
    internal void CloseControls() => Switch(Screen.AreaSelect);

    private UiScreen Of(Screen s) => s switch
    {
        Screen.AreaSelect => _area,
        Screen.Controls => _controls,
        Screen.Pause => _pause,
        Screen.Shop => _shop,
        _ => null,
    };

    private void Switch(Screen s)
    {
        var old = Of(Active);
        var next = Of(s);
        if (old != null && old != next) old.Closed();
        bool boot = Active == Screen.None && s == Screen.AreaSelect && Time.GetTicksMsec() < 8000 && _backFade <= 0f;
        Active = s;
        if (next == null) return;
        if (boot) _backFade = 1f;
        next.Visible = true;
        next.Opened();
        _pointerLive = _pointerKnown = false;
        _travel = 0f;
        _sinceOpen = 0f;
        if (s == Screen.Pause) _veilMode = 0f;
        if (s == Screen.Shop) _veilMode = 1f;
    }

    // ---- frame -------------------------------------------------------------------------------

    public override void _Process(double delta)
    {
        if (Host == null) return;
        // Real time, so that menus animate even when the engine time scale is zero.
        ulong now = Time.GetTicksUsec();
        float dt = Mathf.Clamp((now - _lastUsec) / 1e6f, 0f, 0.1f);
        _lastUsec = now;
        _sinceOpen += dt;

        bool opaque = Active is Screen.AreaSelect or Screen.Controls;
        bool over = Active is Screen.Pause or Screen.Shop;
        float step = dt / FadeTime;

        Vector2 size = GetViewport().GetVisibleRect().Size;
        _backFade = Mathf.MoveToward(_backFade, opaque ? 1f : 0f, step);
        _veilFade = Mathf.MoveToward(_veilFade, over ? 1f : 0f, step);
        _back.Visible = _backFade > 0f;
        if (_back.Visible)
        {
            _backMat.SetShaderParameter("fade", Ng.Ease(_backFade));
            _backMat.SetShaderParameter("res", size);
        }
        _veil.Visible = _veilFade > 0f;
        if (_veil.Visible)
        {
            _veilMat.SetShaderParameter("fade", Ng.Ease(_veilFade));
            _veilMat.SetShaderParameter("mode", _veilMode);
        }

        for (Screen s = Screen.AreaSelect; s <= Screen.Shop; s++)
        {
            var v = Of(s);
            v.Fade = Mathf.MoveToward(v.Fade, Active == s ? 1f : 0f, step);
            bool show = v.Fade > 0f || Active == s;
            if (v.Visible != show) v.Visible = show;
            if (!show) continue;
            v.Modulate = new Color(1, 1, 1, Ng.Ease(v.Fade));
            v.Tick(dt);
        }

        var hud = Host.Hud;
        bool playView = _backFade < 1f;
        _hud.Visible = playView;
        if (playView) _hud.Tick(hud, dt);
        _instruments.Tick(hud, dt, playView);
        _fps.Tick(hud, dt);

        float flash = Mathf.Clamp(hud.HurtFlash, 0f, 1f), low = Mathf.Clamp(hud.LowCondition, 0f, 1f);
        _hurt.Visible = playView && (flash > 0.003f || low > 0.003f);
        if (_hurt.Visible)
        {
            _hurtMat.SetShaderParameter("flash", flash);
            _hurtMat.SetShaderParameter("low", low);
            _hurtMat.SetShaderParameter("dir", hud.HurtDir);
        }
    }

    // ---- input -------------------------------------------------------------------------------

    public override void _Input(InputEvent e)
    {
        if (Active == Screen.None || Host == null) return;
        var cur = Of(Active);
        var vp = GetViewport();
        switch (e)
        {
            case InputEventMouseMotion m:
                vp.SetInputAsHandled();
                // The highlight follows the pointer only once it has really moved: the first report after the
                // window opens or the mouse is released carries a position but no motion, and must not
                // take the highlight away from the intended initial choice.
                float moved = m.Relative.Length();
                if (moved < 0.01f && _pointerKnown) moved = m.Position.DistanceTo(_pointer);
                _pointerKnown = true;
                _pointer = m.Position;
                if (!_pointerLive)
                {
                    if (_sinceOpen < 0.05f) return;
                    _travel += moved;
                    if (_travel < 5f) return;
                    _pointerLive = true;
                }
                cur.Hover(m.Position);
                break;

            case InputEventMouseButton b when b.Pressed:
                vp.SetInputAsHandled();
                if (b.ButtonIndex != MouseButton.Left) return;
                _pointerLive = true;
                _pointer = b.Position;
                cur.Click(b.Position);
                break;

            case InputEventKey k when k.Pressed:
                Key phys = k.PhysicalKeycode, label = k.Keycode;
                if (phys == Key.None) phys = label;
                if (IsGlobal(phys) || IsGlobal(label) || k.AltPressed || k.MetaPressed) return;
                vp.SetInputAsHandled();
                // Physical position first (WASD on any layout), then the printed letter.
                if (!cur.OnKey(phys, k.Echo, k.ShiftPressed) && label != Key.None && label != phys)
                    cur.OnKey(label, k.Echo, k.ShiftPressed);
                break;
        }
    }

    private static bool IsGlobal(Key k) => k is >= Key.F1 and <= Key.F35 or Key.Print or Key.Pause;
}
