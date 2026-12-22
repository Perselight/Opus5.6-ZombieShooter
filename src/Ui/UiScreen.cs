using System;
using System.Collections.Generic;
using Godot;

namespace Nightglass;

/// <summary>A control whose drawing is supplied as a delegate; used for layers above other children.</summary>
internal sealed partial class UiSurface : Control
{
    public Action<CanvasItem> Paint;
    public UiSurface() { MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw() => Paint?.Invoke(this);
}

internal sealed class UiItem
{
    public string Id = "";
    public Rect2 R;
    public int Row, Col;
    public Action Go;
    public float Hot;
}

/// <summary>Base of the menu screens: focus list, spatial navigation, hover, easing and fading.</summary>
internal abstract partial class UiScreen : Control
{
    public const float DesignW = 2560, DesignH = 1440;

    public GameUi Ui;
    public readonly List<UiItem> Items = new();
    public int Focus;
    public float Fade;
    public double Clock;
    protected Vector2 Org, Canvas = new(DesignW, DesignH);
    protected bool WrapRows = true;

    protected IGameHost Host => Ui.Host;

    public void Setup(GameUi ui)
    {
        Ui = ui;
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        OnSetup();
    }

    protected virtual void OnSetup() { }
    protected abstract void Arrange();

    /// <summary>Refresh the layout so that input works before the first drawn frame.</summary>
    public void Relayout()
    {
        Canvas = GetViewport().GetVisibleRect().Size;
        Org = ((Canvas - new Vector2(DesignW, DesignH)) / 2f).Floor();
        Arrange();
    }

    public virtual void Opened()
    {
        Relayout();
        for (int i = 0; i < Items.Count; i++) Items[i].Hot = i == Focus ? 1f : 0f;
    }

    public virtual void Closed() { }

    public virtual void Tick(float dt)
    {
        Clock += dt;
        Relayout();
        for (int i = 0; i < Items.Count; i++) Items[i].Hot = Ng.Toward(Items[i].Hot, i == Focus ? 1f : 0f, dt * 16f);
        QueueRedraw();
    }

    protected UiItem Add(string id, int row, int col, Action go)
    {
        var it = new UiItem { Id = id, Row = row, Col = col, Go = go };
        Items.Add(it);
        return it;
    }

    protected int Hit(Vector2 p)
    {
        for (int i = 0; i < Items.Count; i++) if (Items[i].R.HasPoint(p)) return i;
        return -1;
    }

    protected void SetFocus(int i)
    {
        if (i < 0 || i >= Items.Count || i == Focus) return;
        Focus = i;
        Host.UiSfx(UiSound.Move);
    }

    public virtual void Hover(Vector2 p) => SetFocus(Hit(p));

    public virtual void Click(Vector2 p)
    {
        int i = Hit(p);
        if (i < 0) return;
        Focus = i;
        Activate();
    }

    protected virtual void Activate()
    {
        if (Focus < 0 || Focus >= Items.Count) return;
        Items[Focus].Go?.Invoke();
    }

    protected void MoveRow(int d)
    {
        int max = 0;
        foreach (var it in Items) max = Math.Max(max, it.Row);
        int next = Items[Focus].Row + d;
        if (WrapRows) next = (next + max + 1) % (max + 1);
        if (next < 0 || next > max) return;
        int best = -1, col = Items[Focus].Col;
        for (int i = 0; i < Items.Count; i++)
            if (Items[i].Row == next && (best < 0 || Math.Abs(Items[i].Col - col) < Math.Abs(Items[best].Col - col))) best = i;
        SetFocus(best);
    }

    protected void MoveCol(int d)
    {
        for (int i = 0; i < Items.Count; i++)
            if (Items[i].Row == Items[Focus].Row && Items[i].Col == Items[Focus].Col + d) { SetFocus(i); return; }
    }

    protected virtual void Advance(int d) => SetFocus((Focus + d + Items.Count) % Items.Count);

    /// <summary>Common navigation. Returns true when the key was used.</summary>
    public virtual bool OnKey(Key key, bool echo, bool shift)
    {
        switch (key)
        {
            case Key.Up or Key.W: MoveRow(-1); return true;
            case Key.Down or Key.S: MoveRow(1); return true;
            case Key.Left or Key.A: MoveCol(-1); return true;
            case Key.Right or Key.D: MoveCol(1); return true;
            case Key.Tab: Advance(shift ? -1 : 1); return true;
            case Key.Enter or Key.KpEnter or Key.Space: if (!echo) Activate(); return true;
        }
        return false;
    }
}
