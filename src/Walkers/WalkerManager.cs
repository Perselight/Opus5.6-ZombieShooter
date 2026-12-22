using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Nightglass;

public struct ShotReport
{
    public bool HitWalker, ArmorBlocked, Exploded; public Vector3 End; public int Struck;
}

/// <summary>Owns the walkers of the current encounter, moves them and resolves every attack against them.</summary>
public partial class WalkerManager : Node3D
{
    public readonly List<Walker> Walkers = new();
    public WorldQuery World; public Walker Selected;
    public Action<Walker, Vector3, int> PlayerStruck; public Action<Vector3, float> Shake;
    FlowField _flowS, _flowL; float _flowT; int _next = 1, _seed = 1234; Vector3 _playerPos;
    readonly List<Part> _dirty = new(); readonly List<PartHit> _hits = new(), _run = new(); readonly HashSet<(Walker, Walker)> _bumped = new();
    public const float Range = 40f;

    public void Setup(Room room) { World = new WorldQuery(room.Layout); _flowS = new FlowField(World, 0.30f); _flowL = new FlowField(World, 0.58f); _flowT = 0; }

    public FlowField Flow(float scale) => scale > 1.5f ? _flowL : _flowS;
    public void StrikePlayer(Walker w, Vector3 dir, int arm) => PlayerStruck?.Invoke(w, dir, arm);
    public void Quake(Vector3 at, float amp) => Shake?.Invoke(at, amp);

    // ---- population --------------------------------------------------------------------------

    public void Clear()
    {
        foreach (var w in Walkers) { Fx.RemoveOwned(w); w.Free(); }
        Fx.RemoveOwned(null); Walkers.Clear(); Selected = null; _next = 1; _bumped.Clear();
    }

    public Walker Add(WalkerType type, Vector3 pos, float yaw, bool passive = false)
    {
        var w = new Walker(this, WalkerSpec.All[(int)type], _next++, pos, yaw, _seed++ * 7919) { Passive = passive };
        Walkers.Add(w); return w;
    }

    static readonly WalkerType[] MixOrder = { WalkerType.Armored, WalkerType.Giant, WalkerType.Runner, WalkerType.Standard };

    public void SpawnOpening(RoomLayout l, Vector3 player)
    {
        Clear();
        if (l.Area == AreaId.Condition) { Add(WalkerType.Standard, l.OpeningSpawns[0], MathF.PI, true); return; }
        for (int i = 0; i < 3; i++) Add(MixOrder[i], l.OpeningSpawns[i], Face(l.OpeningSpawns[i], player));
    }

    static float Face(Vector3 p, Vector3 t) { Vector3 d = (t - p).Flat(); return d.LengthSquared() < 1e-4f ? 0 : MathF.Atan2(-d.X, -d.Z); }

    /// <summary>Replace everyone with a new group at the end of the hall farthest from the player.</summary>
    public void SpawnGroup(GroupKind kind, int count, Vector3 player, RoomLayout l)
    {
        Clear();
        var a = l.Playable; float midZ = a.Position.Z + a.Size.Z * 0.5f; bool north = player.Z > midZ;
        var types = new WalkerType[count];
        for (int i = 0; i < count; i++) types[i] = kind == GroupKind.Mixed ? MixOrder[i % 4] : (WalkerType)((int)kind - 1);
        bool big = kind is GroupKind.Giant or GroupKind.Mixed; float sx = big ? 2.15f : 1.75f, sz = big ? 1.95f : 1.6f, r = big ? 0.60f : 0.34f;
        int cols = Math.Min(count, Math.Max(1, (int)((a.Size.X - 1.6f) / sx) + 1)); if (count is > 3 and < 9) cols = Math.Min(cols, (count + 1) / 2 + 1);
        if (count <= 3) sx = 4.6f;
        var spots = new List<Vector3>(); int row = 0;
        while (spots.Count < count && row < 24)
        {
            int left = count - spots.Count, n = Math.Min(cols, left);
            float z = north ? a.Position.Z + (count <= 8 ? 4.5f : 1.3f) + row * sz : a.End.Z - (count <= 8 ? 3.0f : 1.3f) - row * sz;
            for (int c = 0; c < n; c++)
            {
                float x = (c - (n - 1) * 0.5f) * sx + (row % 2 == 1 && n == cols && cols > 3 ? 0.12f : 0);
                var p = new Vector3(x, 0, z);
                if (World.Occupied(p, r, 0.05f, 3.3f) || (p - player).Flat().Length() < 3.5f) continue;
                spots.Add(p); if (spots.Count >= count) break;
            }
            row++;
        }
        for (int i = 0; i < count; i++)
        {
            Vector3 p = i < spots.Count ? spots[i] : new Vector3((float)GD.RandRange(-8.0, 8.0), 0, north ? -10 : 8);
            Add(types[i], p, Face(p, player));
        }
        _flowT = 0;
    }

    // ---- simulation --------------------------------------------------------------------------

    public void Tick(float dt, in PlayerView pl)
    {
        _playerPos = pl.Pos;
        _flowT -= dt; if (_flowT <= 0 && World != null) { _flowT = 0.25f; _flowS.Update(pl.Pos); _flowL.Update(pl.Pos); }
        foreach (var w in Walkers) w.ReadBodies();
        Collide();
        foreach (var w in Walkers) w.Tick(dt, pl);
    }

    /// <summary>Bodies thrown across the room knock standing walkers off balance.</summary>
    void Collide()
    {
        foreach (var a in Walkers)
        {
            if (a.State != Walker.Mode.Down || a.Main[2].Gone) continue;
            Vector3 v = a.Main[2].St.LinearVelocity; float sp = v.Length(); if (sp < 1.4f) { _bumped.RemoveWhere(x => x.Item1 == a); continue; }
            Vector3 p = a.ChestPos;
            foreach (var b in Walkers)
            {
                if (b == a || b.State == Walker.Mode.Down || _bumped.Contains((a, b))) continue;
                Vector3 d = (b.Pos - p).Flat(); float l = d.Length(); if (l > (a.BodyRadius + b.BodyRadius) * 1.25f + 0.12f || p.Y > 1.9f * b.Scale) continue;
                if (l > 1e-3f && v.Flat().Dot(d / l) < 0.6f) continue;
                _bumped.Add((a, b)); b.Bump(v, a.TotalMass); a.Main[2].St.LinearVelocity = v * 0.72f;
                Sfx.At(Snd.FleshThud, p, -2, 1f);
            }
        }
    }

    public void Render(float alpha)
    {
        foreach (var w in Walkers) w.Render(alpha);
        _dirty.Clear(); foreach (var w in Walkers) w.CollectDirty(_dirty);
        if (_dirty.Count == 0) return;
        if (_dirty.Count == 1) { var p = _dirty[0]; p.W.Upload(p, p.W.BuildPart(p)); return; }
        var res = new MeshData[_dirty.Count];
        Parallel.For(0, res.Length, i => res[i] = _dirty[i].W.BuildPart(_dirty[i]));
        for (int i = 0; i < res.Length; i++) _dirty[i].W.Upload(_dirty[i], res[i]);
        foreach (var p in _dirty) p.W.Render(alpha);
    }

    // ---- attacks -----------------------------------------------------------------------------

    void Gather(Vector3 o, Vector3 d, float max)
    {
        _hits.Clear(); foreach (var w in Walkers) w.Ray(o, d, max, _hits);
        _hits.Sort((a, b) => a.In.CompareTo(b.In));
    }

    /// <summary>Collect one uninterrupted stretch of the same connected body starting at index i.</summary>
    int Run(int i)
    {
        _run.Clear(); var h = _hits[i]; _run.Add(h); float end = h.Out; float gap = 0.020f * h.Part.W.Scale; int j = i + 1;
        while (j < _hits.Count)
        {
            var n = _hits[j]; if (n.In > end + gap) break;
            if (n.Part.W == h.Part.W && n.Part.Island == h.Part.Island) { _run.Add(n); end = MathF.Max(end, n.Out); }
            else if (n.In < end) { }        // interpenetrating bodies: the other one is handled as its own stretch below
            else break;
            j++;
        }
        return j;
    }

    public ShotReport Shoot(Vector3 o, Vector3 d, WeaponState g)
    {
        var rep = new ShotReport(); d = d.Normalized();
        bool wall = World.Ray(o, d, Range, out float tw, out Vector3 wn);
        Gather(o, d, tw);
        float J = g.Impact, dmg = g.Damage; WeaponId id = g.Def.Id; float reach = tw;
        rep.End = o + d * tw;
        bool heavy = id is WeaponId.Magnum500 or WeaponId.Magnum5000 or WeaponId.Ak50;

        if (g.Ammo == AmmoType.Explosive)
        {
            Walker direct = null; Vector3 at = rep.End, n = wn; bool boom = wall;
            if (_hits.Count > 0 && _hits[0].In < tw)
            {
                var h = _hits[0]; var w = h.Part.W; at = o + d * h.In; n = -d; direct = w; boom = true; rep.HitWalker = true; rep.Struck = 1; Selected = w;
                if (w.VestStops(h.Part, id)) { Armor(w, h.Part, at, d, J * 5f); rep.ArmorBlocked = true; }
                else
                {
                    if (h.Part.S == 3 && heavy) Fx.HeadSpray(at, d, id == WeaponId.Magnum5000 ? 1.6f : 1f);
                    w.Cavity(h.Part, at, d, id, J * 5f, dmg);
                }
            }
            rep.End = at;
            if (boom) { rep.Exploded = true; Explode(at, n, g, direct, direct == null, d); }
            return rep;
        }

        int passes = g.Ammo == AmmoType.Piercing ? g.Passes : 0, i = 0;
        while (i < _hits.Count)
        {
            i = Run(i); var h = _run[0]; var w = h.Part.W; Vector3 at = o + d * h.In; rep.HitWalker = true; rep.Struck++; Selected = w;
            if (h.Part.S == 3 && h.Part.Island == 0 && heavy) Fx.HeadSpray(o + d * _run[^1].Out, d, id == WeaponId.Magnum5000 ? 1.6f : 1f);
            // armor anywhere along the stretch stops the round there
            int v = -1; for (int k = 0; k < _run.Count; k++) if (w.VestStops(_run[k].Part, id)) { v = k; break; }
            if (v == 0) { Armor(w, h.Part, at, d, J); rep.ArmorBlocked = true; rep.End = at; return rep; }
            if (v > 0) { w.HitNormal(h.Part, at, d, id, J * 0.6f, dmg * 0.7f, 0.02f); if (!_run[v].Part.Gone) Armor(w, _run[v].Part, o + d * _run[v].In, d, J * 0.4f); rep.ArmorBlocked = true; rep.End = o + d * _run[v].In; return rep; }
            if (passes > 0)
            {
                w.PierceThrough(new List<PartHit>(_run), o, d, id, J, dmg);
                passes--; J *= 0.6f; dmg *= 0.74f; reach = tw; continue;
            }
            w.HitNormal(h.Part, at, d, id, J, dmg, g.Ammo == AmmoType.Piercing ? 0.035f + 0.008f * MathF.Cbrt(J) : 0);
            rep.End = at; return rep;
        }
        if (wall) { Fx.WorldHit(o + d * tw, wn, J); Sfx.At(Snd.HitConcrete, o + d * tw, J > 60 ? 2 : -3, (float)GD.RandRange(0.9, 1.12)); if (GD.Randf() < 0.25f) Sfx.At(Snd.Ricochet, o + d * tw, -8, (float)GD.RandRange(0.85, 1.2)); }
        return rep;
    }

    void Armor(Walker w, Part p, Vector3 at, Vector3 d, float J)
    {
        w.Hits++; w.Shove(p, at, d, J * 0.9f);
        Fx.Sparks(at - d * 0.02f, -d, 16 + (int)MathF.Cbrt(J) * 3, 6.5f, new Color(1f, 0.80f, 0.42f)); Fx.Light(at - d * 0.1f, new Color(1f, 0.8f, 0.5f), 1.6f, 2.2f, 0.06f);
        Sfx.At(Snd.ArmorPing, at, 0, (float)GD.RandRange(0.92, 1.12));
    }

    /// <summary>Area effect. The direct target already received its cavity.</summary>
    public void Explode(Vector3 at, Vector3 n, WeaponState g, Walker direct, bool onWorld, Vector3 dir)
    {
        float R = g.BlastRadius, J = g.Impact * 5f; Vector3 c = at + n * 0.04f;
        Fx.Explosion(at, n, R, J, onWorld); Sfx.At(R > 1.3f ? Snd.ExplosionBig : Snd.Explosion, at, R > 0.8f ? 2 : 0, (float)GD.RandRange(0.93, 1.07)); Shake?.Invoke(at, 0.15f + R * 0.35f);
        foreach (var w in Walkers.ToArray())
        {
            Part best = null; float bd = 1e9f;
            foreach (var p in w.Parts)
            {
                if (p.Gone) continue;
                float d = MathF.Max(0, (p.P - c).Length() - p.Radius * 0.45f);
                if (p.Island != 0) { if (d < R && !World.Blocked(c, p.P)) { float f = 1 - d / R; Vector3 dv = (p.P - c).Normalized() + Vector3.Up * 0.4f; w.Shove(p, p.P, dv.Normalized(), J * f * 0.25f); } continue; }
                if (d < bd) { bd = d; best = p; }
            }
            if (w == direct || best == null || bd >= R || World.Blocked(c, best.P)) continue;
            if (w.VestStops(best, WeaponId.Knife))
            {
                // the vest only covers the torso: the nearest exposed section takes the blast
                Part ex = null; float ed = R;
                foreach (var p in w.Parts)
                {
                    if (p.Gone || p.Island != 0 || Rig.IsTorso(p.S)) continue;
                    float d = MathF.Max(0, (p.P - c).Length() - p.Radius * 0.45f); if (d < ed) { ed = d; ex = p; }
                }
                if (ex != null) { best = ex; bd = ed; }
            }
            w.Splash(best, c, 1f - bd / R, J * 0.55f, g.Damage * 1.25f);
        }
    }

    /// <summary>One sample of a knife stroke. Returns true when the blade met something.</summary>
    public bool Knife(Vector3 o, Vector3 d, float reach, Vector3 along, bool stab, WeaponDef def, out bool armor, out bool wallHit, out Vector3 at)
    {
        armor = false; wallHit = false; at = o + d * reach;
        bool wall = World.Ray(o, d, reach, out float tw, out Vector3 wn); Gather(o, d, tw);
        float J = stab ? 11f : 7f;
        if (_hits.Count > 0)
        {
            var h = _hits[0]; var w = h.Part.W; at = o + d * h.In; Selected = w;
            if (w.VestStops(h.Part, WeaponId.Knife)) { armor = true; Armor(w, h.Part, at, d, J); return true; }
            w.Blade(h.Part, at, d, along, stab, J, def.BaseDamage); Sfx.At(Snd.KnifeFlesh, at, 0, (float)GD.RandRange(0.92, 1.1)); return true;
        }
        if (wall) { wallHit = true; at = o + d * tw; Fx.WorldHit(at, wn, 2f, true); Sfx.At(Snd.KnifeHard, at, -2, (float)GD.RandRange(0.95, 1.1)); return true; }
        return false;
    }

    /// <summary>Walking over fallen bodies slows the player down; loose sections are nudged aside.</summary>
    public float WadeFactor(Vector3 pos, float r)
    {
        float k = 1f;
        foreach (var w in Walkers)
        {
            if (w.State == Walker.Mode.Up && w.Separations == 0) continue;
            foreach (var p in w.Parts)
            {
                if (p.Gone || (p.Island == 0 && w.State != Walker.Mode.Down)) continue;
                Vector3 d = (p.P1 - pos).Flat(); float l = d.Length(); if (l > r + p.Radius * 0.55f || p.P1.Y > 0.7f * w.Scale) continue;
                k = MathF.Min(k, p.Mass > 4f ? 0.52f : 0.80f);
                if (p.Island != 0 && l > 1e-3f) { p.St.Sleeping = false; p.St.LinearVelocity += d / l * 0.22f; }
            }
        }
        return k;
    }

    /// <summary>Standing walkers are solid.</summary>
    public Vector3 PushOut(Vector3 p, float r)
    {
        foreach (var w in Walkers)
        {
            if (w.State == Walker.Mode.Down) continue;
            Vector3 d = (p - w.Pos).Flat(); float l = d.Length(), m = r + w.BodyRadius * 0.78f; if (l < m && l > 1e-4f) p += d * ((m - l) / l);
        }
        return p;
    }

    public int BodiesTotal { get { int n = 0; foreach (var w in Walkers) n += w.Parts.Count; return n; } }

    public override void _ExitTree() { foreach (var w in Walkers) w.Free(); Walkers.Clear(); Walker.FreeShapes(); }
}


