using System;
using System.Collections.Generic;
using Godot;

namespace Nightglass;

/// <summary>Allocation-free ray and circle queries against the room's boxes and outer shell.</summary>
public sealed class WorldQuery
{
    readonly List<SolidBox> _s;
    readonly Vector3 _lo, _hi;
    public Aabb Playable;

    public WorldQuery(RoomLayout l)
    {
        _s = l.Solids; Playable = l.Playable; _lo = Playable.Position; _hi = Playable.End;
        if (_lo.Y != 0) _lo.Y = 0;
    }

    /// <summary>Nearest scenery hit along a normalized direction.</summary>
    public bool Ray(Vector3 o, Vector3 d, float max, out float t, out Vector3 n)
    {
        t = max; n = Vector3.Up; bool hit = false;
        for (int k = 0; k < 3; k++)
        {
            float dd = d[k];
            if (MathF.Abs(dd) < 1e-7f) continue;
            float w = dd > 0 ? _hi[k] : _lo[k];
            float tt = (w - o[k]) / dd;
            if (tt >= 0 && tt < t) { t = tt; n = Vector3.Zero; n[k] = dd > 0 ? -1 : 1; hit = true; }
        }
        foreach (var b in _s)
        {
            Vector3 lo = b.Xform.Basis.Transposed() * (o - b.Xform.Origin), ld = b.Xform.Basis.Transposed() * d;
            float ta = 0, tb = t; int ax = -1; float sg = 0; bool miss = false;
            for (int k = 0; k < 3; k++)
            {
                if (MathF.Abs(ld[k]) < 1e-7f) { if (MathF.Abs(lo[k]) > b.Half[k]) { miss = true; break; } continue; }
                float inv = 1f / ld[k], a = (-b.Half[k] - lo[k]) * inv, c = (b.Half[k] - lo[k]) * inv; float s = -1;
                if (a > c) { (a, c) = (c, a); s = 1; }
                if (a > ta) { ta = a; ax = k; sg = s; }
                tb = MathF.Min(tb, c);
                if (ta > tb) { miss = true; break; }
            }
            if (miss || ax < 0 || ta >= t) continue;
            t = ta; hit = true;
            Vector3 ln = Vector3.Zero; ln[ax] = sg; n = b.Xform.Basis * ln;
        }
        return hit;
    }

    public bool Blocked(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a; float l = d.Length();
        if (l < 1e-4f) return false;
        d /= l;
        foreach (var s in _s)
        {
            Vector3 lo = s.Xform.Basis.Transposed() * (a - s.Xform.Origin), ld = s.Xform.Basis.Transposed() * d;
            float ta = 0, tb = l; bool miss = false;
            for (int k = 0; k < 3; k++)
            {
                if (MathF.Abs(ld[k]) < 1e-7f) { if (MathF.Abs(lo[k]) > s.Half[k]) { miss = true; break; } continue; }
                float inv = 1f / ld[k], u = (-s.Half[k] - lo[k]) * inv, v = (s.Half[k] - lo[k]) * inv;
                if (u > v) (u, v) = (v, u);
                ta = MathF.Max(ta, u); tb = MathF.Min(tb, v);
                if (ta > tb) { miss = true; break; }
            }
            if (!miss) return true;
        }
        return false;
    }

    /// <summary>Push a vertical cylinder out of walls and boxes. Returns the corrected position.</summary>
    public Vector3 Resolve(Vector3 p, float r, float y0, float y1)
    {
        for (int it = 0; it < 3; it++)
        {
            foreach (var b in _s)
            {
                float by0 = b.Xform.Origin.Y - b.Half.Y, by1 = b.Xform.Origin.Y + b.Half.Y;
                if (p.Y + y1 <= by0 || p.Y + y0 >= by1) continue;
                Vector3 q = b.Xform.Basis.Transposed() * (p - b.Xform.Origin);
                float cx = Math.Clamp(q.X, -b.Half.X, b.Half.X), cz = Math.Clamp(q.Z, -b.Half.Z, b.Half.Z);
                float dx = q.X - cx, dz = q.Z - cz, d2 = dx * dx + dz * dz;
                if (d2 >= r * r) continue;
                if (d2 > 1e-8f) { float d = MathF.Sqrt(d2), k = r / d; q.X = cx + dx * k; q.Z = cz + dz * k; }
                else
                {
                    float px = b.Half.X - MathF.Abs(q.X), pz = b.Half.Z - MathF.Abs(q.Z);
                    if (px < pz) q.X = MathF.Sign(q.X == 0 ? 1 : q.X) * (b.Half.X + r); else q.Z = MathF.Sign(q.Z == 0 ? 1 : q.Z) * (b.Half.Z + r);
                }
                Vector3 w = b.Xform.Basis * q + b.Xform.Origin;
                p.X = w.X; p.Z = w.Z;
            }
            p.X = Math.Clamp(p.X, _lo.X + r, _hi.X - r); p.Z = Math.Clamp(p.Z, _lo.Z + r, _hi.Z - r);
        }
        return p;
    }

    /// <summary>True when a standing cylinder at p would intersect something between two heights.</summary>
    public bool Occupied(Vector3 p, float r, float y0, float y1)
    {
        foreach (var b in _s)
        {
            float by0 = b.Xform.Origin.Y - b.Half.Y, by1 = b.Xform.Origin.Y + b.Half.Y;
            if (p.Y + y1 <= by0 || p.Y + y0 >= by1) continue;
            Vector3 q = b.Xform.Basis.Transposed() * (p - b.Xform.Origin);
            float cx = Math.Clamp(q.X, -b.Half.X, b.Half.X), cz = Math.Clamp(q.Z, -b.Half.Z, b.Half.Z);
            float dx = q.X - cx, dz = q.Z - cz;
            if (dx * dx + dz * dz < r * r) return true;
        }
        return p.X < _lo.X + r || p.X > _hi.X - r || p.Z < _lo.Z + r || p.Z > _hi.Z - r;
    }
}

/// <summary>Distance field towards the player so that walkers can walk around cover.</summary>
public sealed class FlowField
{
    const float Cell = 0.5f;
    readonly int _w, _h; readonly Vector3 _o; readonly bool[] _solid; readonly float[] _dist; readonly PriorityQueue<int, float> _q = new();

    public FlowField(WorldQuery w, float radius)
    {
        _o = w.Playable.Position; _w = (int)MathF.Ceiling(w.Playable.Size.X / Cell); _h = (int)MathF.Ceiling(w.Playable.Size.Z / Cell);
        _solid = new bool[_w * _h]; _dist = new float[_w * _h];
        for (int z = 0; z < _h; z++) for (int x = 0; x < _w; x++) _solid[x + z * _w] = w.Occupied(Center(x, z), radius * 0.8f, 0.1f, 1.8f);
    }

    Vector3 Center(int x, int z) => new(_o.X + (x + 0.5f) * Cell, 0, _o.Z + (z + 0.5f) * Cell);

    public void Update(Vector3 target)
    {
        Array.Fill(_dist, 1e6f); _q.Clear();
        int tx = Math.Clamp((int)((target.X - _o.X) / Cell), 0, _w - 1), tz = Math.Clamp((int)((target.Z - _o.Z) / Cell), 0, _h - 1);
        int s = tx + tz * _w; _dist[s] = 0; _q.Enqueue(s, 0);
        while (_q.TryDequeue(out int i, out float d))
        {
            if (d > _dist[i]) continue;
            int x = i % _w, z = i / _w;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx | dz) == 0) continue;
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= _w || nz >= _h) continue;
                    int j = nx + nz * _w;
                    if (_solid[j]) continue;
                    if (dx != 0 && dz != 0 && (_solid[x + nz * _w] || _solid[nx + z * _w])) continue;
                    float nd = d + (dx != 0 && dz != 0 ? 1.414f : 1f);
                    if (nd < _dist[j]) { _dist[j] = nd; _q.Enqueue(j, nd); }
                }
        }
    }

    public Vector3 Dir(Vector3 p)
    {
        int x = Math.Clamp((int)((p.X - _o.X) / Cell), 0, _w - 1), z = Math.Clamp((int)((p.Z - _o.Z) / Cell), 0, _h - 1);
        float best = _dist[x + z * _w]; Vector3 dir = Vector3.Zero;
        for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
            {
                int nx = x + dx, nz = z + dz;
                if (nx < 0 || nz < 0 || nx >= _w || nz >= _h) continue;
                float d = _dist[nx + nz * _w];
                if (d >= 1e6f) continue;
                float gain = (best >= 1e6f ? 50 : best) - d;
                if (gain > 0) dir += new Vector3(dx, 0, dz).Normalized() * gain;
            }
        return dir.LengthSquared() > 1e-6f ? dir.Normalized() : Vector3.Zero;
    }
}
