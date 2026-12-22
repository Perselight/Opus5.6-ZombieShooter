using System;
using System.Collections.Generic;
using Godot;

namespace Nightglass;

/// <summary>
/// Accumulates bevelled primitives and merges them into one ArrayMesh with one surface per material.
/// Triangle winding is derived from the normals, so mirrored transforms are safe.
/// Vertex colour: R = edge wear mask (1 on small bevels), G = ambient occlusion.
/// </summary>
public sealed class MeshKit
{
    public enum Plane
    {
        /// <summary>u = z, v = y, extruded along x (side profiles).</summary>
        Side,
        /// <summary>u = x, v = y, extruded along z (cross sections).</summary>
        Front,
        /// <summary>u = x, v = z, extruded along y (top profiles).</summary>
        Top
    }

    /// <summary>Superellipse section of a loft along local Z.</summary>
    public readonly record struct Sec(float Z, float Cx, float Cy, float Hw, float Hh, float Pow = 2f);

    sealed class Surface
    {
        public Material Mat;
        public readonly List<Vector3> V = new(), N = new();
        public readonly List<Color> C = new();
        public readonly List<int> I = new();
    }

    readonly struct PV
    {
        public readonly Vector2 P, N;
        public readonly bool Chamfer;       // the segment from this vertex to the next one is a bevel
        public PV(Vector2 p, Vector2 n, bool chamfer) { P = p; N = n; Chamfer = chamfer; }
    }

    readonly List<Surface> _surfaces = new();
    readonly Stack<Transform3D> _stack = new();
    Surface _cur;
    Transform3D _x = Transform3D.Identity;

    /// <summary>Optional deformation applied to positions in local space before the current transform.</summary>
    public Func<Vector3, Vector3> Warp;
    public float Ao = 1f;
    public float EdgeWear = 1f;

    // ----------------------------------------------------------------------------------- state

    public MeshKit Mat(Material m)
    {
        foreach (var s in _surfaces) if (ReferenceEquals(s.Mat, m)) { _cur = s; return this; }
        _cur = new Surface { Mat = m };
        _surfaces.Add(_cur);
        return this;
    }

    public MeshKit Push(in Transform3D t) { _stack.Push(_x); _x *= t; return this; }
    public MeshKit Push(float x, float y, float z) => Push(new Transform3D(Basis.Identity, new Vector3(x, y, z)));
    public MeshKit Push(float x, float y, float z, float pitch, float yaw, float roll) =>
        Push(new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(pitch), Mathf.DegToRad(yaw), Mathf.DegToRad(roll))), new Vector3(x, y, z)));
    public MeshKit Pop() { _x = _stack.Pop(); return this; }

    // ----------------------------------------------------------------------------------- raw emission

    int Vtx(Vector3 p, Vector3 n, float wear)
    {
        if (Warp != null) p = Warp(p);
        _cur.V.Add(_x * p);
        _cur.N.Add((_x.Basis * n).Normalized());
        _cur.C.Add(new Color(wear * EdgeWear, Ao, 0f, 1f));
        return _cur.V.Count - 1;
    }

    void Tri(int a, int b, int c)
    {
        Vector3 va = _cur.V[a], cr = (_cur.V[b] - va).Cross(_cur.V[c] - va);
        if (cr.LengthSquared() < 1e-22f) return;
        // Godot front faces wind clockwise.
        if (cr.Dot(_cur.N[a] + _cur.N[b] + _cur.N[c]) > 0f) (b, c) = (c, b);
        _cur.I.Add(a); _cur.I.Add(b); _cur.I.Add(c);
    }

    void Quad(int a, int b, int c, int d)
    {
        if ((_cur.V[a] - _cur.V[c]).LengthSquared() <= (_cur.V[b] - _cur.V[d]).LengthSquared()) { Tri(a, b, c); Tri(a, c, d); }
        else { Tri(a, b, d); Tri(b, c, d); }
    }

    // ----------------------------------------------------------------------------------- boxes

    public MeshKit Box(float cx, float cy, float cz, float sx, float sy, float sz, float bevel = 0.0008f) =>
        Box(new Vector3(cx, cy, cz), new Vector3(sx, sy, sz), bevel);

    /// <summary>Box given by its min / max corners.</summary>
    public MeshKit Span(float x0, float x1, float y0, float y1, float z0, float z1, float bevel = 0.0008f) =>
        Box(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
            new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)), bevel);

    /// <summary>Box with softly shaded chamfers on all edges.</summary>
    public MeshKit Box(Vector3 c, Vector3 size, float bevel = 0.0008f)
    {
        Vector3 h = size * 0.5f;
        float b = Mathf.Min(bevel, Mathf.Min(h.X, Mathf.Min(h.Y, h.Z)) * 0.95f);
        float worn = Mathf.Min(1f, 0.0013f / Mathf.Max(b, 1e-5f));
        Vector3 s = default;

        Vector3 P(int axis, Vector3 sg)
        {
            Vector3 v = default;
            for (int k = 0; k < 3; k++) v[k] = c[k] + sg[k] * (k == axis ? h[k] : h[k] - b);
            return v;
        }
        static Vector3 N(int axis, float sg) { Vector3 n = default; n[axis] = sg; return n; }

        for (int a = 0; a < 3; a++)
        {
            int u = (a + 1) % 3, w = (a + 2) % 3;
            for (int sa = -1; sa <= 1; sa += 2)
            {
                var n = N(a, sa);
                s[a] = sa;
                s[u] = -1; s[w] = -1; int i0 = Vtx(P(a, s), n, 0);
                s[u] = 1; int i1 = Vtx(P(a, s), n, 0);
                s[w] = 1; int i2 = Vtx(P(a, s), n, 0);
                s[u] = -1; int i3 = Vtx(P(a, s), n, 0);
                Quad(i0, i1, i2, i3);
            }
        }
        if (b <= 1e-6f) return this;
        for (int a = 0; a < 3; a++)
        {
            int u = (a + 1) % 3, w = (a + 2) % 3;
            for (int su = -1; su <= 1; su += 2)
                for (int sw = -1; sw <= 1; sw += 2)
                {
                    s[u] = su; s[w] = sw;
                    s[a] = -1;
                    int i0 = Vtx(P(u, s), N(u, su), worn), i1 = Vtx(P(w, s), N(w, sw), worn);
                    s[a] = 1;
                    int i2 = Vtx(P(w, s), N(w, sw), worn), i3 = Vtx(P(u, s), N(u, su), worn);
                    Quad(i0, i1, i2, i3);
                }
        }
        for (int k = 0; k < 8; k++)
        {
            s = new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1);
            Tri(Vtx(P(0, s), N(0, s.X), worn), Vtx(P(1, s), N(1, s.Y), worn), Vtx(P(2, s), N(2, s.Z), worn));
        }
        return this;
    }

    /// <summary>Bevelled beam between two points; w is its width along the horizontal side axis, h the other one.</summary>
    public MeshKit Beam(Vector3 a, Vector3 b, float w, float h, float bevel = 0.0006f)
    {
        Push(Aim(a, b, 0.5f));
        Box(Vector3.Zero, new Vector3(w, h, (b - a).Length()), bevel);
        return Pop();
    }

    static Transform3D Aim(Vector3 a, Vector3 b, float at)
    {
        Vector3 z = (b - a).Normalized();
        Vector3 up = Mathf.Abs(z.Y) > 0.98f ? Vector3.Back : Vector3.Up;
        Vector3 x = up.Cross(z).Normalized(), y = z.Cross(x);
        return new Transform3D(new Basis(x, y, z), a.Lerp(b, at));
    }

    // ----------------------------------------------------------------------------------- profiles

    static float SignedArea(IReadOnlyList<Vector2> p)
    {
        float a = 0;
        for (int i = 0; i < p.Count; i++) { var q = p[(i + 1) % p.Count]; a += p[i].X * q.Y - q.X * p[i].Y; }
        return a * 0.5f;
    }

    /// <summary>Assigns left-hand normals to a path; sharp corners become two vertices (a chamfer), shallow ones are smoothed.</summary>
    static List<PV> Process(IReadOnlyList<Vector2> src, bool closed, float bevel, float smoothDeg)
    {
        var p = new List<Vector2>(src.Count);
        foreach (var q in src) if (p.Count == 0 || (p[^1] - q).Length() > 1e-6f) p.Add(q);
        if (closed && p.Count > 1 && (p[0] - p[^1]).Length() < 1e-6f) p.RemoveAt(p.Count - 1);
        int n = p.Count;
        float cs = Mathf.Cos(Mathf.DegToRad(smoothDeg));
        var o = new List<PV>(n * 2);
        for (int i = 0; i < n; i++)
        {
            bool hasPrev = closed || i > 0, hasNext = closed || i < n - 1;
            Vector2 a = p[(i - 1 + n) % n], b = p[i], c = p[(i + 1) % n];
            Vector2 d0 = hasPrev ? (b - a) : (c - b), d1 = hasNext ? (c - b) : (b - a);
            float l0 = d0.Length(), l1 = d1.Length();
            d0 /= l0; d1 /= l1;
            Vector2 n0 = new(-d0.Y, d0.X), n1 = new(-d1.Y, d1.X);
            if (!hasPrev || !hasNext) { o.Add(new PV(b, n0, false)); continue; }
            if (n0.Dot(n1) > cs) { o.Add(new PV(b, (n0 + n1).Normalized(), false)); continue; }
            float ch = Mathf.Min(bevel, Mathf.Min(l0, l1) * 0.45f);
            o.Add(new PV(b - d0 * ch, n0, true));
            o.Add(new PV(b + d1 * ch, n1, false));
        }
        return o;
    }

    static Vector3 Map(Plane pl, float u, float v, float w) => pl switch
    {
        Plane.Side => new Vector3(w, v, u),
        Plane.Front => new Vector3(u, v, w),
        _ => new Vector3(u, w, v)
    };

    /// <summary>
    /// Extrudes a closed 2D polygon from w0 to w1. The rim between caps and walls is bevelled: 'bevel' is the depth along the
    /// extrusion axis, 'inset' the shrink of the cap (defaults to bevel), segs > 1 rounds it.
    /// </summary>
    public MeshKit Extrude(Plane pl, IReadOnlyList<Vector2> poly, float w0, float w1, float bevel = 0.0008f, int segs = 1,
        float inset = -1f, bool bevelStart = true, bool bevelEnd = true, float corner = -1f, float smoothDeg = 34f)
    {
        if (w0 > w1) { (w0, w1) = (w1, w0); (bevelStart, bevelEnd) = (bevelEnd, bevelStart); }
        var pts = new List<Vector2>(poly);
        if (SignedArea(pts) > 0) pts.Reverse();
        var pv = Process(pts, true, corner < 0 ? Mathf.Min(bevel, 0.0012f) : corner, smoothDeg);
        float bd = Mathf.Min(bevel, (w1 - w0) * 0.49f), bi = inset < 0 ? bd : inset;

        var rings = new List<(float inset, float w, float nw, float np, bool bev)>();
        if (bevelStart && bd > 0)
            for (int k = 0; k <= segs; k++)
            {
                float th = k / (float)segs * Mathf.Pi * 0.5f, s = Mathf.Sin(th), c = Mathf.Cos(th);
                rings.Add((bi * (1 - s), w0 + bd * (1 - c), -c, s, k < segs));
            }
        else rings.Add((0, w0, 0, 1, false));
        if (bevelEnd && bd > 0)
            for (int k = segs; k >= 0; k--)
            {
                float th = k / (float)segs * Mathf.Pi * 0.5f, s = Mathf.Sin(th), c = Mathf.Cos(th);
                rings.Add((bi * (1 - s), w1 - bd * (1 - c), c, s, k > 0));
            }
        else rings.Add((0, w1, 0, 1, false));

        int m = pv.Count;
        for (int r = 0; r + 1 < rings.Count; r++)
        {
            var A = rings[r]; var B = rings[r + 1];
            for (int i = 0; i < m; i++)
            {
                PV p = pv[i], q = pv[(i + 1) % m];
                float wear = p.Chamfer || (A.bev && segs == 1) ? Mathf.Min(1f, 0.0013f / Mathf.Max(bd, 1e-5f)) : 0f;
                Vector2 pa = p.P - p.N * A.inset, qa = q.P - q.N * A.inset, pb = p.P - p.N * B.inset, qb = q.P - q.N * B.inset;
                int i0 = Vtx(Map(pl, pa.X, pa.Y, A.w), Map(pl, p.N.X * A.np, p.N.Y * A.np, A.nw), wear);
                int i1 = Vtx(Map(pl, qa.X, qa.Y, A.w), Map(pl, q.N.X * A.np, q.N.Y * A.np, A.nw), wear);
                int i2 = Vtx(Map(pl, qb.X, qb.Y, B.w), Map(pl, q.N.X * B.np, q.N.Y * B.np, B.nw), wear);
                int i3 = Vtx(Map(pl, pb.X, pb.Y, B.w), Map(pl, p.N.X * B.np, p.N.Y * B.np, B.nw), wear);
                Quad(i0, i1, i2, i3);
            }
        }

        var flat = new Vector2[m];
        // Scaled up: the triangulator uses absolute epsilons that are too coarse for millimetre-sized shapes.
        for (int i = 0; i < m; i++) flat[i] = pv[i].P * 1000f;
        int[] idx = Geometry2D.TriangulatePolygon(flat);
        if (idx == null || idx.Length == 0)
        {
            idx = new int[(m - 2) * 3];
            for (int i = 0; i < m - 2; i++) { idx[i * 3] = 0; idx[i * 3 + 1] = i + 1; idx[i * 3 + 2] = i + 2; }
            GD.PushWarning("MeshKit: polygon triangulation failed, using a fan");
        }
        Cap(rings[0], -1); Cap(rings[^1], 1);
        return this;

        void Cap((float inset, float w, float nw, float np, bool bev) ring, float sign)
        {
            int first = _cur.V.Count;
            var nrm = Map(pl, 0, 0, sign);
            for (int i = 0; i < m; i++) { var q = pv[i].P - pv[i].N * ring.inset; Vtx(Map(pl, q.X, q.Y, ring.w), nrm, 0); }
            for (int i = 0; i + 2 < idx.Length; i += 3) Tri(first + idx[i], first + idx[i + 1], first + idx[i + 2]);
        }
    }

    /// <summary>Band of constant thickness following a path (trigger guards, clips, swivels).</summary>
    public MeshKit Ribbon(Plane pl, IReadOnlyList<Vector2> path, float thickness, float w0, float w1, float bevel = 0.0008f, int smooth = 0)
    {
        var p = smooth > 0 ? Spline(path, smooth) : new List<Vector2>(path);
        int n = p.Count;
        var a = new List<Vector2>(n * 2); var b = new List<Vector2>(n);
        for (int i = 0; i < n; i++)
        {
            Vector2 d0 = i > 0 ? (p[i] - p[i - 1]).Normalized() : (p[1] - p[0]).Normalized();
            Vector2 d1 = i < n - 1 ? (p[i + 1] - p[i]).Normalized() : d0;
            Vector2 nn = new Vector2(-(d0.Y + d1.Y), d0.X + d1.X).Normalized();
            float k = 1f / Mathf.Max(0.5f, nn.Dot(new Vector2(-d0.Y, d0.X)));
            a.Add(p[i] + nn * thickness * 0.5f * k);
            b.Add(p[i] - nn * thickness * 0.5f * k);
        }
        b.Reverse(); a.AddRange(b);
        return Extrude(pl, a, w0, w1, bevel, 1, -1, true, true, bevel, 40f);
    }

    /// <summary>Catmull-Rom subdivision of a 2D path.</summary>
    public static List<Vector2> Spline(IReadOnlyList<Vector2> p, int sub, bool closed = false)
    {
        int n = p.Count; var o = new List<Vector2>();
        int segs = closed ? n : n - 1;
        for (int i = 0; i < segs; i++)
        {
            Vector2 p1 = p[i], p2 = p[(i + 1) % n];
            Vector2 p0 = closed || i > 0 ? p[(i - 1 + n) % n] : p1 * 2 - p2;
            Vector2 p3 = closed || i + 2 < n ? p[(i + 2) % n] : p2 * 2 - p1;
            float t1 = (p2 - p1).Length() + 1e-6f;
            for (int k = 0; k < sub; k++)
                o.Add(p1.CubicInterpolateInTime(p2, p0, p3, k / (float)sub, t1, -((p1 - p0).Length() + 1e-6f), t1 + (p3 - p2).Length() + 1e-6f));
        }
        if (!closed) o.Add(p[^1]);
        return o;
    }

    // ----------------------------------------------------------------------------------- solids of revolution

    /// <summary>
    /// Revolves a profile of (z, radius) points around the local Z axis shifted to (cx, cy). Walk the profile so that the
    /// outside lies to its left: (z0,0) (z0,r) (z1,r) (z1,0) with z0 &lt; z1 is a solid cylinder.
    /// </summary>
    public MeshKit Lathe(IReadOnlyList<Vector2> prof, float cx = 0, float cy = 0, int seg = 32, float bevel = 0.0006f,
        bool closed = false, float smoothDeg = 34f, float deg0 = 0f, float deg1 = 360f)
    {
        var src = prof;
        if (closed && SignedArea(prof) > 0) { var l = new List<Vector2>(prof); l.Reverse(); src = l; }
        var pv = Process(src, closed, bevel, smoothDeg);
        int m = pv.Count, cnt = closed ? m : m - 1;
        float a0 = Mathf.DegToRad(deg0), a1 = Mathf.DegToRad(deg1);
        for (int i = 0; i < cnt; i++)
        {
            PV p = pv[i], q = pv[(i + 1) % m];
            float wear = p.Chamfer ? 1f : 0f;
            int first = _cur.V.Count;
            for (int k = 0; k <= seg; k++)
            {
                float a = Mathf.Lerp(a0, a1, k / (float)seg), c = Mathf.Cos(a), s = Mathf.Sin(a);
                Vtx(new Vector3(cx + p.P.Y * c, cy + p.P.Y * s, p.P.X), new Vector3(p.N.Y * c, p.N.Y * s, p.N.X), wear);
                Vtx(new Vector3(cx + q.P.Y * c, cy + q.P.Y * s, q.P.X), new Vector3(q.N.Y * c, q.N.Y * s, q.N.X), wear);
            }
            for (int k = 0; k < seg; k++) { int j = first + k * 2; Quad(j, j + 1, j + 3, j + 2); }
        }
        if (closed && deg1 - deg0 < 359.9f)
        {
            var flat = new Vector2[m];
            for (int i = 0; i < m; i++) flat[i] = pv[i].P * 1000f;
            int[] idx = Geometry2D.TriangulatePolygon(flat);
            for (int e = 0; e < 2; e++)
            {
                float a = e == 0 ? a0 : a1, c = Mathf.Cos(a), s = Mathf.Sin(a), sg = e == 0 ? 1 : -1;
                int first = _cur.V.Count;
                for (int i = 0; i < m; i++) Vtx(new Vector3(cx + pv[i].P.Y * c, cy + pv[i].P.Y * s, pv[i].P.X), new Vector3(s * sg, -c * sg, 0), 0);
                for (int i = 0; i + 2 < idx.Length; i += 3) Tri(first + idx[i], first + idx[i + 1], first + idx[i + 2]);
            }
        }
        return this;
    }

    static Vector2 V2(float a, float b) => new(a, b);

    public MeshKit Cyl(float z0, float z1, float r, float cx = 0, float cy = 0, int seg = 28, float bevel = 0.0006f) =>
        Lathe(new[] { V2(z0, 0), V2(z0, r), V2(z1, r), V2(z1, 0) }, cx, cy, seg, bevel);

    public MeshKit Cone(float z0, float r0, float z1, float r1, float cx = 0, float cy = 0, int seg = 28, float bevel = 0.0006f) =>
        Lathe(new[] { V2(z0, 0), V2(z0, r0), V2(z1, r1), V2(z1, 0) }, cx, cy, seg, bevel);

    public MeshKit Tube(float z0, float z1, float ro, float ri, float cx = 0, float cy = 0, int seg = 32, float bevel = 0.0006f, float deg0 = 0, float deg1 = 360) =>
        Lathe(new[] { V2(z0, ri), V2(z0, ro), V2(z1, ro), V2(z1, ri) }, cx, cy, seg, bevel, true, 34f, deg0, deg1);

    /// <summary>Barrel with its muzzle at z0 and an open bore of the given depth.</summary>
    public MeshKit Barrel(float z0, float z1, float ro, float bore, float depth, float cx = 0, float cy = 0, int seg = 32, float bevel = 0.0008f)
    {
        Lathe(new[] { V2(z0 + bore * 0.25f, bore), V2(z0, bore * 1.25f), V2(z0, ro), V2(z1, ro), V2(z1, 0) }, cx, cy, seg, bevel);
        return Bore(z0 + bore * 0.25f, depth, bore, cx, cy, seg);
    }

    /// <summary>Dark blind hole opening towards -Z.</summary>
    public MeshKit Bore(float z0, float depth, float r, float cx = 0, float cy = 0, int seg = 32)
    {
        float ao = Ao; Ao = 0.12f * ao;
        Lathe(new[] { V2(z0 + depth, 0), V2(z0 + depth, r), V2(z0, r) }, cx, cy, seg, 0);
        Ao = ao;
        return this;
    }

    /// <summary>Cylinder between two arbitrary points.</summary>
    public MeshKit Rod(Vector3 a, Vector3 b, float r, int seg = 14, float bevel = 0.0004f, float r1 = -1f)
    {
        Push(Aim(a, b, 0));
        Cone(0, r, (b - a).Length(), r1 < 0 ? r : r1, 0, 0, seg, bevel);
        return Pop();
    }

    static Transform3D FaceX(float x, float y, float z, int side) =>
        new(new Basis(new Vector3(0, 0, -side), Vector3.Up, new Vector3(side, 0, 0)), new Vector3(x, y, z));

    /// <summary>Slotted screw head / pin / button facing +-X.</summary>
    public MeshKit Screw(float x, float y, float z, float r, float height, int side, Material slot = null)
    {
        Push(FaceX(x, y, z, side));
        Lathe(new[] { V2(-0.001f, r), V2(height * 0.55f, r), V2(height, r * 0.72f), V2(height, 0) }, 0, 0, 16, 0.0002f);
        if (slot != null) { var c = _cur; Mat(slot); Box(0, 0, height, r * 1.35f, r * 0.26f, 0.0003f, 0); _cur = c; }
        return Pop();
    }

    /// <summary>Domed rivet facing +-X.</summary>
    public MeshKit Rivet(float x, float y, float z, float r, int side, float h = 0.0014f)
    {
        Push(FaceX(x, y, z, side));
        Lathe(new[] { V2(-0.0006f, r), V2(h * 0.45f, r * 0.9f), V2(h * 0.82f, r * 0.6f), V2(h, r * 0.25f), V2(h, 0) }, 0, 0, 12, 0, false, 80f);
        return Pop();
    }

    // ----------------------------------------------------------------------------------- lofts

    static float SPow(float x, float e) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), e);

    static Sec Lerp(in Sec a, in Sec b, float t) => new(Mathf.Lerp(a.Z, b.Z, t), Mathf.Lerp(a.Cx, b.Cx, t), Mathf.Lerp(a.Cy, b.Cy, t),
        Mathf.Lerp(a.Hw, b.Hw, t), Mathf.Lerp(a.Hh, b.Hh, t), Mathf.Lerp(a.Pow, b.Pow, t));

    static Sec Sample(Sec[] k, float z, bool smooth)
    {
        int i = 0;
        while (i < k.Length - 2 && z > k[i + 1].Z) i++;
        Sec a = k[i], b = k[i + 1];
        float h = b.Z - a.Z, t = Mathf.Clamp((z - a.Z) / h, 0, 1);
        if (!smooth) return Lerp(a, b, t) with { Z = z };
        Sec p = k[Mathf.Max(i - 1, 0)], n = k[Mathf.Min(i + 2, k.Length - 1)];
        float H(float p0, float v0, float v1, float n1)
        {
            float d = (v1 - v0) / h;
            float m0 = i > 0 ? Tan((v0 - p0) / (a.Z - p.Z), d) : d, m1 = i + 2 < k.Length ? Tan(d, (n1 - v1) / (n.Z - b.Z)) : d;
            float t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * v0 + (t3 - 2 * t2 + t) * h * m0 + (-2 * t3 + 3 * t2) * v1 + (t3 - t2) * h * m1;
        }
        // monotone tangents: no overshoot between keys
        static float Tan(float d0, float d1) => d0 * d1 <= 0 ? 0 : 2 * d0 * d1 / (d0 + d1);
        return new Sec(z, H(p.Cx, a.Cx, b.Cx, n.Cx), H(p.Cy, a.Cy, b.Cy, n.Cy), H(p.Hw, a.Hw, b.Hw, n.Hw), H(p.Hh, a.Hh, b.Hh, n.Hh), H(p.Pow, a.Pow, b.Pow, n.Pow));
    }

    /// <summary>
    /// Smooth body through superellipse sections along +Z. 'relief' (z, angle) -> radial scale adds grooves and wraps.
    /// </summary>
    public MeshKit Loft(Sec[] keys, int rings = 28, int seg = 40, float round = 0.002f, bool smooth = true, Func<float, float, float> relief = null)
    {
        float z0 = keys[0].Z, z1 = keys[^1].Z;
        const int R = 3;
        var secs = new List<Sec>();
        for (int k = 0; k <= R; k++)
        {
            float th = k / (float)R * Mathf.Pi * 0.5f; var s = Sample(keys, z0, smooth);
            float d = round * (1 - Mathf.Sin(th));
            secs.Add(s with { Z = z0 + round * (1 - Mathf.Cos(th)), Hw = s.Hw - d, Hh = s.Hh - d });
        }
        for (int k = 1; k < rings; k++) secs.Add(Sample(keys, Mathf.Lerp(z0 + round, z1 - round, k / (float)rings), smooth));
        for (int k = R; k >= 0; k--)
        {
            float th = k / (float)R * Mathf.Pi * 0.5f; var s = Sample(keys, z1, smooth);
            float d = round * (1 - Mathf.Sin(th));
            secs.Add(s with { Z = z1 - round * (1 - Mathf.Cos(th)), Hw = s.Hw - d, Hh = s.Hh - d });
        }

        int m = secs.Count;
        var pos = new Vector3[m, seg];
        for (int r = 0; r < m; r++)
            for (int k = 0; k < seg; k++)
            {
                float a = (k + 0.5f) / seg * Mathf.Tau; var s = secs[r]; float e = 2f / s.Pow;
                float f = relief != null ? relief(s.Z, a) : 1f;
                pos[r, k] = new Vector3(s.Cx + s.Hw * SPow(Mathf.Cos(a), e) * f, s.Cy + s.Hh * SPow(Mathf.Sin(a), e) * f, s.Z);
            }
        int first = _cur.V.Count;
        for (int r = 0; r < m; r++)
            for (int k = 0; k < seg; k++)
            {
                Vector3 du = pos[r, (k + 1) % seg] - pos[r, (k - 1 + seg) % seg];
                Vector3 dz = pos[Mathf.Min(r + 1, m - 1), k] - pos[Mathf.Max(r - 1, 0), k];
                Vector3 n = du.Cross(dz);
                if (r == 0) n += new Vector3(0, 0, -n.Length()); else if (r == m - 1) n += new Vector3(0, 0, n.Length());
                Vtx(pos[r, k], n.LengthSquared() > 0 ? n.Normalized() : Vector3.Up, 0);
            }
        for (int r = 0; r + 1 < m; r++)
            for (int k = 0; k < seg; k++)
                Quad(first + r * seg + k, first + r * seg + (k + 1) % seg, first + (r + 1) * seg + (k + 1) % seg, first + (r + 1) * seg + k);
        for (int e = 0; e < 2; e++)
        {
            int r = e == 0 ? 0 : m - 1; var n = new Vector3(0, 0, e == 0 ? -1 : 1); var s = secs[r];
            int c = Vtx(new Vector3(s.Cx, s.Cy, s.Z), n, 0), f = _cur.V.Count;
            for (int k = 0; k < seg; k++) Vtx(pos[r, k], n, 0);
            for (int k = 0; k < seg; k++) Tri(c, f + k, f + (k + 1) % seg);
        }
        return this;
    }

    /// <summary>
    /// Surface r(angle, z) around the Z axis at (cx, cy) without caps; cells for which 'alt' is true go to altMat (inlays).
    /// </summary>
    public MeshKit Radial(Func<float, float, float> r, float z0, float z1, float cx, float cy, int nA, int nZ, Func<float, float, bool> alt = null, Material altMat = null)
    {
        Vector3 P(float a, float z) { float q = r(a, z); return new Vector3(cx + q * Mathf.Cos(a), cy + q * Mathf.Sin(a), z); }
        Surface main = _cur, other = main;
        if (altMat != null) { Mat(altMat); other = _cur; _cur = main; }
        float da = Mathf.Tau / nA, dz = (z1 - z0) / nZ;
        for (int i = 0; i < nZ; i++)
            for (int k = 0; k < nA; k++)
            {
                float a = k * da, z = z0 + i * dz;
                _cur = alt != null && alt(a + da * 0.5f, z + dz * 0.5f) ? other : main;
                Quad(E(a, z), E(a + da, z), E(a + da, z + dz), E(a, z + dz));
            }
        _cur = main;
        return this;

        int E(float a, float z)
        {
            Vector3 du = P(a + da * 0.4f, z) - P(a - da * 0.4f, z), dv = P(a, Mathf.Min(z + dz * 0.4f, z1)) - P(a, Mathf.Max(z - dz * 0.4f, z0));
            return Vtx(P(a, z), du.Cross(dv).Normalized(), 0);
        }
    }

    /// <summary>
    /// Flat disc at z facing nz with n round holes on a circle; the outline may be any star-shaped rOuter(angle).
    /// </summary>
    public MeshKit HoleDisc(float z, float nz, Func<float, float> rOuter, int n, float holeCircle, float holeR, float cx, float cy, float phaseDeg = 90f, int seg = 48)
    {
        float wedge = Mathf.Tau / n, half = wedge * 0.5f;
        var nrm = new Vector3(0, 0, nz);
        for (int h = 0; h < n; h++)
        {
            float mid = Mathf.DegToRad(phaseDeg) + h * wedge;
            var C = new Vector2(Mathf.Cos(mid), Mathf.Sin(mid)) * holeCircle;
            var angs = new List<float>();
            for (int k = 0; k < seg; k++) angs.Add(k / (float)seg * Mathf.Tau);
            void Corner(Vector2 p) { float a = (p - C).Angle(); if (a < 0) a += Mathf.Tau; angs.Add(a); }
            Corner(Vector2.Zero);
            for (int sd = -1; sd <= 1; sd += 2) { float a = mid + sd * half; Corner(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rOuter(a)); }
            angs.Sort();
            int first = _cur.V.Count, cnt = angs.Count;
            foreach (float a in angs)
            {
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float lo = holeR, hi = holeCircle * 4f;
                for (int it = 0; it < 26; it++)
                {
                    float t = (lo + hi) * 0.5f; var p = C + d * t;
                    bool inside = p.Length() < rOuter(p.Angle()) && Mathf.Abs(Mathf.AngleDifference(mid, p.Angle())) <= half;
                    if (inside) lo = t; else hi = t;
                }
                var q = C + d * holeR; var o = C + d * lo;
                Vtx(new Vector3(cx + q.X, cy + q.Y, z), nrm, 0);
                Vtx(new Vector3(cx + o.X, cy + o.Y, z), nrm, 0);
            }
            for (int k = 0; k < cnt; k++) { int a = first + k * 2, b = first + (k + 1) % cnt * 2; Quad(a, a + 1, b + 1, b); }
        }
        return this;
    }

    /// <summary>Symmetric blade-like body: y in [bot(z), top(z)], half thickness from thick(z, v) with v = 0 at the top edge, 1 at the bottom.</summary>
    public MeshKit Blade(float z0, float z1, Func<float, float> top, Func<float, float> bot, Func<float, float, float> thick, int nz, int nv, Func<float, float, bool> alt = null, Material altMat = null)
    {
        Surface main = _cur, other = main;
        if (altMat != null) { Mat(altMat); other = _cur; _cur = main; }
        float dz = (z1 - z0) / nz, dv = 1f / nv;
        for (int side = -1; side <= 1; side += 2)
        {
            int sd = side;
            Vector3 P(float z, float v)
            {
                z = Mathf.Clamp(z, Mathf.Min(z0, z1), Mathf.Max(z0, z1)); v = Mathf.Clamp(v, 0, 1);
                return new Vector3(sd * thick(z, v), Mathf.Lerp(top(z), bot(z), v), z);
            }
            int E(float z, float v)
            {
                Vector3 a = P(z + dz * 0.45f, v) - P(z - dz * 0.45f, v), b = P(z, v + dv * 0.45f) - P(z, v - dv * 0.45f);
                Vector3 n = a.Cross(b);
                n = n.LengthSquared() < 1e-24f ? new Vector3(sd, 0, 0) : n.Normalized();
                if (n.X * sd < 0) n = -n;
                return Vtx(P(z, v), n, 0);
            }
            for (int i = 0; i < nz; i++)
                for (int k = 0; k < nv; k++)
                {
                    float z = z0 + i * dz, v = k * dv;
                    _cur = alt != null && alt(z + dz * 0.5f, v + dv * 0.5f) ? other : main;
                    Quad(E(z, v), E(z + dz, v), E(z + dz, v + dv), E(z, v + dv));
                }
        }
        _cur = main;
        for (int i = 0; i < nz; i++)
        {
            float a = z0 + i * dz, b = a + dz;
            Vector3 l0 = new(-thick(a, 0), top(a), a), r0 = new(thick(a, 0), top(a), a), l1 = new(-thick(b, 0), top(b), b), r1 = new(thick(b, 0), top(b), b);
            Vector3 n = (r0 - l0).Cross(l1 - l0).Normalized(); if (n.Y < 0) n = -n;
            Quad(Vtx(l0, n, 0.6f), Vtx(r0, n, 0.6f), Vtx(r1, n, 0.6f), Vtx(l1, n, 0.6f));
        }
        return this;
    }

    // ----------------------------------------------------------------------------------- lettering (stroke font)

    static readonly Dictionary<char, string> Glyphs = new()
    {
        // strokes on a 4 x 4 grid: x0 y0 x1 y1
        ['0'] = "0004 0444 4440 4000", ['1'] = "1324 2420 1030", ['2'] = "0444 4442 4202 0200 0040", ['3'] = "0444 4440 4000 1242",
        ['4'] = "0402 0242 4440", ['5'] = "4404 0402 0242 4240 4000", ['6'] = "4404 0400 0040 4042 4202", ['7'] = "0444 4410",
        ['8'] = "0444 4440 4000 0004 0242", ['9'] = "0040 4044 4404 0402 0242", ['.'] = "1020", ['-'] = "0242", ['/'] = "0044",
        ['A'] = "0003 0324 2443 4340 0141", ['B'] = "0004 0434 3442 4202 4230 3000", ['C'] = "4404 0400 0040", ['D'] = "0004 0434 3443 4341 4130 3000",
        ['E'] = "4404 0400 0040 0232", ['F'] = "4404 0400 0232", ['G'] = "4404 0400 0040 4042 4222", ['H'] = "0004 4044 0242", ['I'] = "2024",
        ['K'] = "0004 4402 0240", ['L'] = "0400 0040", ['M'] = "0004 0422 2244 4440", ['N'] = "0004 0440 4044", ['O'] = "0004 0444 4440 4000",
        ['P'] = "0004 0444 4442 4202", ['R'] = "0004 0444 4442 4202 2240", ['S'] = "4404 0402 0242 4240 4000", ['T'] = "0444 2420",
        ['U'] = "0400 0040 4044", ['V'] = "0420 2044", ['W'] = "0410 1022 2230 3044", ['X'] = "0044 0440", ['Y'] = "0422 4422 2220", ['Z'] = "0444 4400 0040",
    };

    /// <summary>Raised stroke lettering on a side face: side = +1 reads from the right, -1 from the left.</summary>
    public MeshKit SideText(string s, float x, float y, float z, int side, float height, float stroke, float depth = 0.0003f) =>
        Text(s, new Vector3(x, y, z), new Vector3(0, 0, -side), Vector3.Up, height, stroke, depth);

    public MeshKit Text(string s, Vector3 origin, Vector3 right, Vector3 up, float height, float stroke, float depth = 0.0003f)
    {
        float u = height / 4f, adv = u * 2.5f + stroke * 2.4f;
        Push(new Transform3D(new Basis(right, up, right.Cross(up)), origin));
        float x = 0;
        foreach (char ch in s)
        {
            if (Glyphs.TryGetValue(ch, out var g))
                foreach (var st in g.Split(' '))
                {
                    Vector2 a = new(x + (st[0] - '0') * u * 0.62f, (st[1] - '0') * u), b = new(x + (st[2] - '0') * u * 0.62f, (st[3] - '0') * u);
                    Vector2 d = b - a, m = (a + b) * 0.5f;
                    Push(new Transform3D(new Basis(new Vector3(0, 0, 1), d.Angle()), new Vector3(m.X, m.Y, 0)));
                    Box(0, 0, 0, d.Length() + stroke, stroke, depth * 2f, 0);
                    Pop();
                }
            x += ch == ' ' ? adv * 0.6f : ch == '.' ? adv * 0.6f : adv;
        }
        return Pop();
    }

    // ----------------------------------------------------------------------------------- output

    public ArrayMesh Build()
    {
        var mesh = new ArrayMesh();
        foreach (var s in _surfaces)
        {
            if (s.I.Count == 0) continue;
            var arr = new Godot.Collections.Array();
            arr.Resize((int)Mesh.ArrayType.Max);
            arr[(int)Mesh.ArrayType.Vertex] = s.V.ToArray();
            arr[(int)Mesh.ArrayType.Normal] = s.N.ToArray();
            arr[(int)Mesh.ArrayType.Color] = s.C.ToArray();
            arr[(int)Mesh.ArrayType.Index] = s.I.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, s.Mat);
        }
        return mesh;
    }
}
