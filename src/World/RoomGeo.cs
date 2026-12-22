using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;

namespace Nightglass;

/// <summary>Which way a flat sign, quad or decal faces.</summary>
internal enum RoomFace { South, North, East, West, Up, Down }

/// <summary>Accumulates many small primitives into one mesh. World space, metres.</summary>
internal sealed class RoomGeo
{
    private readonly List<Vector3> _p = new(4096), _n = new(4096);
    private readonly List<Color> _c = new(4096);
    private readonly List<Vector2> _u = new(4096), _u2 = new(4096);
    private readonly List<int> _i = new(8192);

    public static readonly Vector2 NoEdge = new(100f, 100f);
    /// <summary>UV2 for non-emissive, fully worn paint on concrete.</summary>
    public static readonly Vector2 Worn = new(0f, 1f);
    private static readonly Vector2 MidFace = new(50f, 50f);

    public bool Empty => _i.Count == 0;
    public int Vertices => _p.Count;

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int V(Vector3 p, Vector3 n, Color c, Vector2 u, Vector2 u2)
    {
        _p.Add(p); _n.Add(n); _c.Add(c); _u.Add(u); _u2.Add(u2);
        return _p.Count - 1;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Tri(int a, int b, int c)
    {
        // Godot front faces are clockwise; orient by the vertex normals so callers never have to care.
        Vector3 g = (_p[b] - _p[a]).Cross(_p[c] - _p[a]);
        if (g.Dot(_n[a] + _n[b] + _n[c]) > 0f) (b, c) = (c, b);
        _i.Add(a); _i.Add(b); _i.Add(c);
    }

    private void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

    public static Basis Facing(RoomFace f) => f switch
    {
        RoomFace.South => Basis.Identity,
        RoomFace.North => new Basis(Vector3.Up, Mathf.Pi),
        RoomFace.East => new Basis(Vector3.Up, Mathf.Pi * 0.5f),
        RoomFace.West => new Basis(Vector3.Up, -Mathf.Pi * 0.5f),
        RoomFace.Up => new Basis(Vector3.Right, -Mathf.Pi * 0.5f),
        _ => new Basis(Vector3.Right, Mathf.Pi * 0.5f),
    };

    /// <summary>Flat rectangle centred at c; w and h are full sizes in the plane of the facing direction.</summary>
    public void Rect(Vector3 c, float w, float h, RoomFace f, Color col, Vector2? uv2 = null, bool unitUv = false)
        => Rect(new Transform3D(Facing(f), c), w, h, col, uv2, unitUv);

    public void Rect(in Transform3D t, float w, float h, Color col, Vector2? uv2 = null, bool unitUv = false)
    {
        Vector3 u = t.Basis.X * (w * 0.5f), v = t.Basis.Y * (h * 0.5f), n = t.Basis.Z;
        Vector2 s = uv2 ?? new Vector2(w, h);
        float us = unitUv ? 1f : w, v0 = unitUv ? 1f : 0f, v1 = unitUv ? 0f : h;
        int a = V(t.Origin - u - v, n, col, new(0f, v0), s);
        V(t.Origin + u - v, n, col, new(us, v0), s);
        V(t.Origin + u + v, n, col, new(us, v1), s);
        V(t.Origin - u + v, n, col, new(0f, v1), s);
        Quad(a, a + 1, a + 2, a + 3);
    }

    /// <summary>Rectangle whose UV is metric with the origin at (originX, originY) relative to its centre.</summary>
    public void RectMetric(in Transform3D t, float w, float h, Vector2 origin, Color col)
    {
        Vector3 u = t.Basis.X * (w * 0.5f), v = t.Basis.Y * (h * 0.5f), n = t.Basis.Z;
        float x = w * 0.5f, y = h * 0.5f;
        int a = V(t.Origin - u - v, n, col, new Vector2(-x, -y) - origin, NoEdge);
        V(t.Origin + u - v, n, col, new Vector2(x, -y) - origin, NoEdge);
        V(t.Origin + u + v, n, col, new Vector2(x, y) - origin, NoEdge);
        V(t.Origin - u + v, n, col, new Vector2(-x, y) - origin, NoEdge);
        Quad(a, a + 1, a + 2, a + 3);
    }

    /// <summary>Flat regular polygon facing +Z of t.</summary>
    public void Fan(in Transform3D t, float r, int sides, float phase, Color col)
    {
        int m = V(t.Origin, t.Basis.Z, col, MidFace, NoEdge);
        for (int i = 0; i <= sides; i++)
        {
            float a = phase + Mathf.Tau * i / sides;
            V(t.Origin + (t.Basis.X * Mathf.Cos(a) + t.Basis.Y * Mathf.Sin(a)) * r, t.Basis.Z, col, MidFace, NoEdge);
            if (i > 0) Tri(m, m + i, m + i + 1);
        }
    }

    public void Box(Vector3 c, Vector3 half, Color col, float bevel = 0.01f, bool worn = true)
        => Box(new Transform3D(Basis.Identity, c), half, col, bevel, worn);

    /// <summary>Chamfered box; normals blend across the chamfer so edges catch highlights.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Box(in Transform3D t, Vector3 h, Color col, float bevel = 0.01f, bool worn = true)
    {
        Span<Vector3> ax = stackalloc Vector3[3];
        ax[0] = t.Basis.X; ax[1] = t.Basis.Y; ax[2] = t.Basis.Z;
        Vector3 o = t.Origin;
        int first = _p.Count;
        float b = Mathf.Min(bevel, 0.45f * Mathf.Min(h.X, Mathf.Min(h.Y, h.Z)));
        for (int i = 0; i < 3; i++)
        {
            int j = i == 0 ? 2 : 0, k = i == 1 ? 2 : 1;
            float hu = h[j] - b, hv = h[k] - b;
            var sz = new Vector2(2f * hu, 2f * hv);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 n = ax[i] * s, c = o + n * h[i], u = ax[j] * hu, v = ax[k] * hv;
                int a = V(c - u - v, n, col, Vector2.Zero, sz);
                V(c + u - v, n, col, new(sz.X, 0f), sz);
                V(c + u + v, n, col, sz, sz);
                V(c - u + v, n, col, new(0f, sz.Y), sz);
                Quad(a, a + 1, a + 2, a + 3);
            }
        }
        if (b > 0f) Chamfers(ax, o, h, b, col);
        if (worn) return;
        for (int i = first; i < _p.Count; i++) { _u[i] = MidFace; _u2[i] = NoEdge; }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Chamfers(ReadOnlySpan<Vector3> ax, Vector3 o, Vector3 h, float b, Color col)
    {
        for (int k = 0; k < 3; k++)
        {
            int i = (k + 1) % 3, j = (k + 2) % 3;
            Vector3 w = ax[k] * (h[k] - b);
            for (int si = -1; si <= 1; si += 2)
                for (int sj = -1; sj <= 1; sj += 2)
                {
                    Vector3 ni = ax[i] * si, nj = ax[j] * sj;
                    Vector3 pi = o + ni * h[i] + nj * (h[j] - b), pj = o + ni * (h[i] - b) + nj * h[j];
                    int a = V(pi - w, ni, col, Vector2.Zero, Vector2.One);
                    V(pi + w, ni, col, Vector2.Zero, Vector2.One);
                    V(pj + w, nj, col, Vector2.Zero, Vector2.One);
                    V(pj - w, nj, col, Vector2.Zero, Vector2.One);
                    Quad(a, a + 1, a + 2, a + 3);
                }
        }
        for (int m = 0; m < 8; m++)
        {
            Vector3 nx = ax[0] * ((m & 1) * 2 - 1), ny = ax[1] * ((m >> 1 & 1) * 2 - 1), nz = ax[2] * ((m >> 2 & 1) * 2 - 1);
            int a = V(o + nx * h.X + ny * (h.Y - b) + nz * (h.Z - b), nx, col, Vector2.Zero, Vector2.One);
            V(o + nx * (h.X - b) + ny * h.Y + nz * (h.Z - b), ny, col, Vector2.Zero, Vector2.One);
            V(o + nx * (h.X - b) + ny * (h.Y - b) + nz * h.Z, nz, col, Vector2.Zero, Vector2.One);
            Tri(a, a + 1, a + 2);
        }
    }

    public void Cylinder(Vector3 a, Vector3 b, float r, Color col, int seg = 12, bool caps = true, float r2 = -1f)
    {
        if (r2 < 0f) r2 = r;
        Vector3 d = (b - a).Normalized();
        Vector3 u = Mathf.Abs(d.Y) > 0.9f ? Vector3.Right : Vector3.Up;
        u = (u - d * u.Dot(d)).Normalized();
        Vector3 v = d.Cross(u);
        int first = _p.Count;
        for (int i = 0; i <= seg; i++)
        {
            float an = Mathf.Tau * i / seg;
            Vector3 n = u * Mathf.Cos(an) + v * Mathf.Sin(an);
            V(a + n * r, n, col, MidFace, NoEdge);
            V(b + n * r2, n, col, MidFace, NoEdge);
        }
        for (int i = 0; i < seg; i++) Quad(first + i * 2, first + i * 2 + 1, first + i * 2 + 3, first + i * 2 + 2);
        if (!caps) return;
        Disc(b, d, r2, col, seg);
        Disc(a, -d, r, col, seg);
    }

    public void Disc(Vector3 c, Vector3 n, float r, Color col, int seg = 16)
    {
        if (r <= 0f) return;
        Vector3 u = Mathf.Abs(n.Y) > 0.9f ? Vector3.Right : Vector3.Up;
        u = (u - n * u.Dot(n)).Normalized();
        Fan(new Transform3D(new Basis(u, n.Cross(u), n), c), r, seg, 0f, col);
    }

    /// <summary>Dome bulging along <paramref name="up"/>.</summary>
    public void Dome(Vector3 c, Vector3 up, float r, float height, Color col, int seg = 14, int rings = 5)
    {
        Vector3 u = Mathf.Abs(up.Y) > 0.9f ? Vector3.Right : Vector3.Up;
        u = (u - up * u.Dot(up)).Normalized();
        Vector3 v = up.Cross(u);
        int first = _p.Count;
        for (int j = 0; j <= rings; j++)
        {
            float el = Mathf.Pi * 0.5f * j / rings, cr = Mathf.Cos(el), sr = Mathf.Sin(el);
            for (int i = 0; i <= seg; i++)
            {
                float an = Mathf.Tau * i / seg;
                Vector3 h = u * Mathf.Cos(an) + v * Mathf.Sin(an);
                V(c + h * (r * cr) + up * (height * sr), (h * cr + up * sr).Normalized(), col, MidFace, NoEdge);
            }
        }
        int w = seg + 1;
        for (int j = 0; j < rings; j++)
            for (int i = 0; i < seg; i++)
                Quad(first + j * w + i, first + j * w + i + 1, first + (j + 1) * w + i + 1, first + (j + 1) * w + i);
    }

    /// <summary>Rolling-shutter curtain facing +Z: horizontal slats with a rounded profile.</summary>
    public void Curtain(float x0, float x1, float y0, float y1, float z, float pitch, float depth, Color col)
    {
        const int sub = 6;
        int rows = Mathf.RoundToInt((y1 - y0) / pitch) * sub;
        int first = _p.Count;
        for (int r = 0; r <= rows; r++)
        {
            float y = y0 + (y1 - y0) * r / rows, ph = Mathf.Tau * r / sub;
            float dz = depth * 0.5f * Mathf.Cos(ph), slope = -depth * 0.5f * Mathf.Sin(ph) * Mathf.Tau / pitch;
            Vector3 n = new Vector3(0f, -slope, 1f).Normalized();
            float shade = 0.70f + 0.30f * (0.5f + 0.5f * Mathf.Cos(ph));
            var c = new Color(col.R * shade, col.G * shade, col.B * shade, col.A);
            V(new(x0, y, z + dz), n, c, MidFace, NoEdge);
            V(new(x1, y, z + dz), n, c, MidFace, NoEdge);
        }
        for (int r = 0; r < rows; r++) Quad(first + r * 2, first + r * 2 + 1, first + r * 2 + 3, first + r * 2 + 2);
    }

    // --- floor markings (UV2 = emission, wear) ----------------------------------------------------

    public void FloorRect(float x0, float z0, float x1, float z1, Color col, float emit = 0f, float wear = 1f, float y = 0.003f)
    {
        var s = new Vector2(emit, wear);
        int a = V(new(x0, y, z0), Vector3.Up, col, Vector2.Zero, s);
        V(new(x1, y, z0), Vector3.Up, col, Vector2.Zero, s);
        V(new(x1, y, z1), Vector3.Up, col, Vector2.Zero, s);
        V(new(x0, y, z1), Vector3.Up, col, Vector2.Zero, s);
        Quad(a, a + 1, a + 2, a + 3);
    }

    public void FloorQuad(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color col, float emit = 0f, float wear = 1f, float y = 0.003f)
    {
        var s = new Vector2(emit, wear);
        int a = V(new(p0.X, y, p0.Y), Vector3.Up, col, Vector2.Zero, s);
        V(new(p1.X, y, p1.Y), Vector3.Up, col, Vector2.Zero, s);
        V(new(p2.X, y, p2.Y), Vector3.Up, col, Vector2.Zero, s);
        V(new(p3.X, y, p3.Y), Vector3.Up, col, Vector2.Zero, s);
        Quad(a, a + 1, a + 2, a + 3);
    }

    /// <summary>Mitred polyline on the floor; points are (x, z).</summary>
    public void FloorPath(ReadOnlySpan<Vector2> pts, float width, Color col, float emit = 0f, float wear = 1f, float y = 0.004f)
    {
        var s = new Vector2(emit, wear);
        int prev = -1;
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 d0 = i > 0 ? (pts[i] - pts[i - 1]).Normalized() : (pts[1] - pts[0]).Normalized();
            Vector2 d1 = i < pts.Length - 1 ? (pts[i + 1] - pts[i]).Normalized() : d0;
            Vector2 n0 = new(-d0.Y, d0.X), m = (n0 + new Vector2(-d1.Y, d1.X)).Normalized();
            Vector2 o = m * (width * 0.5f / Mathf.Max(0.3f, m.Dot(n0)));
            int a = V(new(pts[i].X - o.X, y, pts[i].Y - o.Y), Vector3.Up, col, Vector2.Zero, s);
            V(new(pts[i].X + o.X, y, pts[i].Y + o.Y), Vector3.Up, col, Vector2.Zero, s);
            if (prev >= 0) Quad(prev, prev + 1, a + 1, a);
            prev = a;
        }
    }

    public void FloorArc(Vector2 c, float r0, float r1, Color col, float emit = 0f, float wear = 1f, float from = 0f, float to = Mathf.Tau, int seg = 96, float y = 0.005f)
    {
        var s = new Vector2(emit, wear);
        int first = _p.Count;
        for (int i = 0; i <= seg; i++)
        {
            float a = Mathf.Lerp(from, to, (float)i / seg), ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            V(new(c.X + ca * r0, y, c.Y + sa * r0), Vector3.Up, col, Vector2.Zero, s);
            V(new(c.X + ca * r1, y, c.Y + sa * r1), Vector3.Up, col, Vector2.Zero, s);
            if (i > 0) Quad(first + i * 2 - 2, first + i * 2 - 1, first + i * 2 + 1, first + i * 2);
        }
    }

    // --- lettering --------------------------------------------------------------------------------

    /// <summary>Flat lettering whose capitals are <paramref name="cap"/> metres tall. align: -1 left, 0 centre, 1 right.</summary>
    public void Text(string s, Vector3 pos, RoomFace f, float cap, Color col, Vector2? uv2 = null, float squash = 0.9f, int align = 0)
        => Text(s, new Transform3D(Facing(f), pos), cap, col, uv2, squash, align);

    public void Text(string s, in Transform3D t, float cap, Color col, Vector2? uv2 = null, float squash = 0.9f, int align = 0)
    {
        RoomGlyphs.Shape sh = RoomGlyphs.Get(s);
        Vector2 u2 = uv2 ?? NoEdge, u1 = uv2.HasValue ? Vector2.Zero : MidFace;
        float off = align * -0.5f * sh.Width;
        int first = _p.Count;
        foreach (Vector2 v in sh.Points)
            V(t.Origin + t.Basis.X * ((v.X + off) * cap * squash) + t.Basis.Y * (v.Y * cap), t.Basis.Z, col, u1, u2);
        for (int i = 0; i < sh.Index.Length; i += 3) Tri(first + sh.Index[i], first + sh.Index[i + 1], first + sh.Index[i + 2]);
    }

    public MeshInstance3D Commit(Node3D parent, string name, Material mat, bool shadows)
    {
        if (Empty) return null;
        var arr = new Godot.Collections.Array();
        arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = _p.ToArray();
        arr[(int)Mesh.ArrayType.Normal] = _n.ToArray();
        arr[(int)Mesh.ArrayType.Color] = _c.ToArray();
        arr[(int)Mesh.ArrayType.TexUV] = _u.ToArray();
        arr[(int)Mesh.ArrayType.TexUV2] = _u2.ToArray();
        arr[(int)Mesh.ArrayType.Index] = _i.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        mesh.SurfaceSetMaterial(0, mat);
        var mi = new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled,
        };
        parent.AddChild(mi);
        return mi;
    }
}

/// <summary>
/// Triangulated lettering from the engine's built-in font, cached per string composed from cached, emboldened glyphs.
/// Capital height = 1, vertical origin = middle of the capitals.
/// </summary>
internal static class RoomGlyphs
{
    internal sealed class Shape { public Vector2[] Points; public int[] Index; public float Width; }

    private sealed class Glyph { public Vector2[] Points = Array.Empty<Vector2>(); public int[] Index = Array.Empty<int>(); public float Advance; }

    private const float Bold = 0.028f, Tracking = 0.07f;
    private static readonly Dictionary<string, Shape> Cache = new();
    private static readonly Dictionary<char, Glyph> Letters = new();
    private static float _mid, _scale;

    public static Shape Get(string s)
    {
        if (Cache.TryGetValue(s, out Shape hit)) return hit;
        if (_scale == 0f)
        {
            Raw('H', out Vector3[] hv, out _);
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (Vector3 v in hv) { lo = Mathf.Min(lo, v.Y); hi = Mathf.Max(hi, v.Y); }
            _mid = (lo + hi) * 0.5f;
            _scale = 1f / Mathf.Max(0.001f, hi - lo);
        }
        var pts = new List<Vector2>();
        var idx = new List<int>();
        float pen = 0f, x0 = float.MaxValue, x1 = float.MinValue;
        foreach (char ch in s)
        {
            Glyph g = Letter(ch);
            int first = pts.Count;
            foreach (Vector2 v in g.Points)
            {
                float x = v.X + pen;
                x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                pts.Add(new Vector2(x, v.Y));
            }
            foreach (int i in g.Index) idx.Add(first + i);
            pen += g.Advance + Tracking;
        }
        float cx = (x0 + x1) * 0.5f;
        for (int i = 0; i < pts.Count; i++) pts[i] -= new Vector2(cx, 0f);
        return Cache[s] = new Shape { Points = pts.ToArray(), Index = idx.ToArray(), Width = Mathf.Max(0f, x1 - x0) };
    }

    private static Glyph Letter(char ch)
    {
        if (Letters.TryGetValue(ch, out Glyph hit)) return hit;
        var g = new Glyph { Advance = ThemeDB.FallbackFont.GetStringSize(ch.ToString(), HorizontalAlignment.Left, -1f, 64).X / 64f * _scale };
        if (!char.IsWhiteSpace(ch))
        {
            Raw(ch, out Vector3[] raw, out int[] idx);
            g.Points = new Vector2[raw.Length];
            for (int i = 0; i < raw.Length; i++) g.Points[i] = new Vector2(raw[i].X * _scale, (raw[i].Y - _mid) * _scale);
            g.Index = idx;
            Embolden(g.Points, idx, Bold);
        }
        return Letters[ch] = g;
    }
    /// <summary>Moves every outline vertex outwards along its mitred normal. The triangulation keeps its topology.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Embolden(Vector2[] pts, int[] idx, float amount)
    {
        var weld = new Dictionary<Vector2I, int>();
        var id = new int[pts.Length];
        for (int i = 0; i < pts.Length; i++)
        {
            var key = new Vector2I(Mathf.RoundToInt(pts[i].X * 4096f), Mathf.RoundToInt(pts[i].Y * 4096f));
            if (!weld.TryGetValue(key, out id[i])) weld[key] = id[i] = weld.Count;
        }
        var edges = new Dictionary<(int, int), Vector2>();
        for (int t = 0; t < idx.Length; t += 3)
        {
            int a = idx[t], b = idx[t + 1], c = idx[t + 2];
            if ((pts[b] - pts[a]).Cross(pts[c] - pts[a]) < 0f) (b, c) = (c, b);
            foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) })
            {
                if (id[p] == id[q] || edges.Remove((id[q], id[p]))) continue;
                Vector2 d = (pts[q] - pts[p]).Normalized();
                edges[(id[p], id[q])] = new Vector2(d.Y, -d.X);
            }
        }
        var sum = new Vector2[weld.Count];
        foreach (var e in edges) { sum[e.Key.Item1] += e.Value; sum[e.Key.Item2] += e.Value; }
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 m = sum[id[i]];
            float l = m.Length();
            if (l > 0.05f) pts[i] += m / l * (amount * Mathf.Min(1.8f, 2f / l));
        }
    }

    private static void Raw(char ch, out Vector3[] v, out int[] idx)
    {
        using var tm = new TextMesh
        {
            Text = ch.ToString(), Font = ThemeDB.FallbackFont, FontSize = 64, PixelSize = 1f / 64f, Depth = 0f, CurveStep = 1.2f,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
        };
        Godot.Collections.Array a = tm.GetMeshArrays();
        v = a[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        idx = a[(int)Mesh.ArrayType.Index].AsInt32Array();
    }
}