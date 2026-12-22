using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;

namespace Nightglass;

/// <summary>Triangle data ready for upload. Bones are logical ids: 0..15 sections, 16..21 finger bones.</summary>
public sealed class MeshData
{
    public Vector3[] Pos, Nrm;
    public Color[] Col;
    public float[] Rest;        // CUSTOM0: rest position xyz, tissue id in w
    public int[] Bones;
    public float[] Weights;
    public int[] Index;

    public static readonly Mesh.ArrayFormat Format =
        (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);

    public ArrayMesh ToMesh(ArrayMesh reuse = null)
    {
        var m = reuse ?? new ArrayMesh();
        m.ClearSurfaces();
        if (Pos.Length == 0 || Index.Length == 0) return m;
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = Pos;
        a[(int)Mesh.ArrayType.Normal] = Nrm;
        a[(int)Mesh.ArrayType.Color] = Col;
        a[(int)Mesh.ArrayType.Custom0] = Rest;
        a[(int)Mesh.ArrayType.Bones] = Bones;
        a[(int)Mesh.ArrayType.Weights] = Weights;
        a[(int)Mesh.ArrayType.Index] = Index;
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a, null, null, Format);
        return m;
    }

    public static MeshData Merge(IReadOnlyList<MeshData> parts)
    {
        int nv = 0, ni = 0;
        foreach (var p in parts) { nv += p.Pos.Length; ni += p.Index.Length; }
        var r = new MeshData
        {
            Pos = new Vector3[nv], Nrm = new Vector3[nv], Col = new Color[nv], Rest = new float[nv * 4],
            Bones = new int[nv * 4], Weights = new float[nv * 4], Index = new int[ni]
        };
        int v = 0, k = 0;
        foreach (var p in parts)
        {
            p.Pos.CopyTo(r.Pos, v); p.Nrm.CopyTo(r.Nrm, v); p.Col.CopyTo(r.Col, v);
            p.Rest.CopyTo(r.Rest, v * 4); p.Bones.CopyTo(r.Bones, v * 4); p.Weights.CopyTo(r.Weights, v * 4);
            for (int i = 0; i < p.Index.Length; i++) r.Index[k + i] = p.Index[i] + v;
            v += p.Pos.Length; k += p.Index.Length;
        }
        return r;
    }
}

/// <summary>Immutable voxel field of one section, shared by every walker of the same style.</summary>
public sealed class ChunkBase
{
    public const float SliceH = 0.0135f;          // must exceed the voxel pitch
    public const int MaxSlices = 64;

    public BodyShape Shape;
    public int S;
    public float H, Inv;
    public int Nx, Ny, Nz, Nxy, Count;
    public Vector3 Origin;
    public float[] D;           // original distance field (includes neighbours, so patches join seamlessly)
    public byte[] Label;        // Tis.*, Out for voxels owned by another section
    public byte[] Slice;        // axial slice of each voxel
    public bool[] CellIn;       // cells this chunk emits geometry for (indexed by the cell's minimum corner)
    public int[] CellVert;      // base vertex per cell or -1
    public Vector3[] VPos, VNrm;
    public float[] VAo;
    public int[] VB1, VB2;
    public float[] VW1, VW2;
    public int[] SolidPerSlice = new int[MaxSlices];
    public int[][] MusPerSlice = { new int[MaxSlices], new int[MaxSlices] };
    public int[] LabelCount = new int[Tis.Count];
    public int Volume, MaxSolid, FirstSlice, LastSlice;
    public MeshData Intact;
    /// <summary>Origin and direction used for axial slices.</summary>
    public Vector3 AxO, Ax;

    static readonly (Vector3 lo, Vector3 hi)[] Ext =
    {
        (new(-0.215f, 0.79f, -0.18f), new(0.215f, 1.11f, 0.18f)),
        (new(-0.215f, 0.94f, -0.20f), new(0.215f, 1.31f, 0.18f)),
        (new(-0.285f, 1.11f, -0.20f), new(0.285f, 1.57f, 0.20f)),
        (new(-0.115f, 1.42f, -0.14f), new(0.115f, 1.84f, 0.15f)),
        default, default, default,
        (new(0.075f, 1.10f, -0.105f), new(0.47f, 1.545f, 0.125f)),
        (new(0.275f, 0.935f, -0.095f), new(0.625f, 1.31f, 0.115f)),
        (new(0.485f, 0.84f, -0.10f), new(0.715f, 1.085f, 0.07f)),
        default, default, default,
        (new(-0.025f, 0.41f, -0.145f), new(0.25f, 1.03f, 0.155f)),
        (new(0.005f, 0.05f, -0.125f), new(0.205f, 0.59f, 0.13f)),
        (new(0.03f, -0.025f, -0.235f), new(0.19f, 0.205f, 0.115f)),
    };

    public static ChunkBase Build(BodyShape shape, int s, float h)
    {
        var c = new ChunkBase { Shape = shape, S = s, H = h, Inv = 1f / h };
        bool left = Rig.IsLeft(s);
        var (lo, hi) = Ext[left ? s + 3 : s];
        if (left) { float a = lo.X, b = hi.X; lo.X = -b; hi.X = -a; }
        c.Origin = lo;
        c.Nx = (int)MathF.Ceiling((hi.X - lo.X) / h) + 1;
        c.Ny = (int)MathF.Ceiling((hi.Y - lo.Y) / h) + 1;
        c.Nz = (int)MathF.Ceiling((hi.Z - lo.Z) / h) + 1;
        c.Nxy = c.Nx * c.Ny; c.Count = c.Nxy * c.Nz;
        c.D = new float[c.Count]; c.Label = new byte[c.Count]; c.Slice = new byte[c.Count];
        c.CellIn = new bool[c.Count]; c.CellVert = new int[c.Count];
        Vector3 jo = Rig.Joint[s], ax = Rig.Axis[s];
        if (s == 0) jo = new Vector3(0, 1.10f, 0);
        if (s == 1) jo = new Vector3(0, 0.95f, 0);
        if (s == 2) jo = new Vector3(0, 1.10f, 0);
        if (s == 3) jo = new Vector3(0, 1.43f, 0);
        c.AxO = jo; c.Ax = ax;
        float band = 1.7f * h;

        Parallel.For(0, c.Nz, z =>
        {
            Span<float> own = stackalloc float[Rig.N];
            int i = z * c.Nxy;
            for (int y = 0; y < c.Ny; y++)
                for (int x = 0; x < c.Nx; x++, i++)
                {
                    var p = new Vector3(lo.X + x * h, lo.Y + y * h, lo.Z + z * h);
                    float d = shape.Body(p, own);
                    float mo = 1e3f;
                    for (int k = 0; k < Rig.N; k++) if (k != s && own[k] < mo) mo = own[k];
                    c.D[i] = d;
                    float m = own[s] - mo;
                    c.CellIn[i] = m < band && x < c.Nx - 1 && y < c.Ny - 1 && z < c.Nz - 1;
                    c.Label[i] = m <= 0f && d < 0f ? BodyShape.Tissue(s, p, -d) : Tis.Out;
                    c.Slice[i] = (byte)Math.Clamp((int)((p - jo).Dot(ax) / SliceH), 0, MaxSlices - 1);
                }
        });

        for (int i = 0; i < c.Count; i++)
        {
            byte l = c.Label[i];
            if (l == Tis.Out) continue;
            c.Volume++; c.LabelCount[l]++;
            c.SolidPerSlice[c.Slice[i]]++;
            if (l == Tis.MusA) c.MusPerSlice[0][c.Slice[i]]++;
            else if (l == Tis.MusB) c.MusPerSlice[1][c.Slice[i]]++;
        }
        foreach (int n in c.SolidPerSlice) c.MaxSolid = Math.Max(c.MaxSolid, n);
        c.FirstSlice = 0; c.LastSlice = MaxSlices - 1;
        while (c.FirstSlice < MaxSlices - 1 && c.SolidPerSlice[c.FirstSlice] < c.MaxSolid * 0.30f) c.FirstSlice++;
        while (c.LastSlice > 0 && c.SolidPerSlice[c.LastSlice] < c.MaxSolid * 0.30f) c.LastSlice--;

        c.BuildVertices();
        c.Intact = Mesher.Build(c, null);
        return c;
    }

    void BuildVertices()
    {
        var pos = new List<Vector3>(4096); var nrm = new List<Vector3>(4096); var ao = new List<float>(4096);
        var b1 = new List<int>(4096); var b2 = new List<int>(4096); var w1 = new List<float>(4096); var w2 = new List<float>(4096);
        Span<float> own = stackalloc float[Rig.N];
        for (int i = 0; i < Count; i++)
        {
            CellVert[i] = -1;
            if (!CellIn[i]) continue;
            if (!Mesher.Crossing(D, i, Nx, Nxy, out Vector3 f)) continue;
            int z = i / Nxy, y = (i - z * Nxy) / Nx, x = i - z * Nxy - y * Nx;
            Vector3 p0 = Origin + new Vector3(x + f.X, y + f.Y, z + f.Z) * H, p = p0;
            for (int k = 0; k < 3; k++)
            {
                float d = Shape.Body(p, own);
                Vector3 g = Shape.Gradient(p, H * 0.3f, own);
                float gg = MathF.Max(g.LengthSquared(), 0.2f);
                p -= g * (d / gg);
                Vector3 off = p - p0;
                float ol = off.Length();
                if (ol > H * 0.9f) p = p0 + off * (H * 0.9f / ol);
            }
            Vector3 n = Shape.Gradient(p, 0.0035f, own).Normalized();
            float a = Math.Clamp(Shape.Body(p + n * 0.045f, own) / 0.045f, 0f, 1f);
            Shape.Body(p, own);
            Shape.Weights(S, p, own, out int j1, out float x1, out int j2, out float x2);
            CellVert[i] = pos.Count;
            pos.Add(p); nrm.Add(n); ao.Add(a); b1.Add(j1); b2.Add(j2); w1.Add(x1); w2.Add(x2);
        }
        VPos = pos.ToArray(); VNrm = nrm.ToArray(); VAo = ao.ToArray();
        VB1 = b1.ToArray(); VB2 = b2.ToArray(); VW1 = w1.ToArray(); VW2 = w2.ToArray();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector3 P(int x, int y, int z) => new(Origin.X + x * H, Origin.Y + y * H, Origin.Z + z * H);

    public float Tri(float[] f, Vector3 p)
    {
        float gx = Math.Clamp((p.X - Origin.X) * Inv, 0, Nx - 1.001f), gy = Math.Clamp((p.Y - Origin.Y) * Inv, 0, Ny - 1.001f), gz = Math.Clamp((p.Z - Origin.Z) * Inv, 0, Nz - 1.001f);
        int x = (int)gx, y = (int)gy, z = (int)gz;
        float fx = gx - x, fy = gy - y, fz = gz - z;
        int i = x + y * Nx + z * Nxy;
        float a = f[i] + (f[i + 1] - f[i]) * fx, b = f[i + Nx] + (f[i + Nx + 1] - f[i + Nx]) * fx;
        float c = f[i + Nxy] + (f[i + Nxy + 1] - f[i + Nxy]) * fx, d = f[i + Nxy + Nx] + (f[i + Nxy + Nx + 1] - f[i + Nxy + Nx]) * fx;
        a += (b - a) * fy; c += (d - c) * fy;
        return a + (c - a) * fz;
    }

    public int Nearest(Vector3 p)
    {
        int x = (int)((p.X - Origin.X) * Inv + 0.5f), y = (int)((p.Y - Origin.Y) * Inv + 0.5f), z = (int)((p.Z - Origin.Z) * Inv + 0.5f);
        if (x < 0 || y < 0 || z < 0 || x >= Nx || y >= Ny || z >= Nz) return -1;
        return x + y * Nx + z * Nxy;
    }
}

public interface ICarve { float Sd(Vector3 p); void Bounds(out Vector3 lo, out Vector3 hi); }

public struct CapsuleCarve : ICarve
{
    public Vector3 A, B; public float R, Rough, Seed;
    public float Sd(Vector3 p)
    {
        Vector3 ab = B - A, ap = p - A;
        float t = Math.Clamp(ap.Dot(ab) / MathF.Max(ab.LengthSquared(), 1e-8f), 0f, 1f);
        float d = (ap - ab * t).Length() - R;
        return Rough > 0 && MathF.Abs(d) < 0.03f ? d + (Noise3.Value(p * 70f, Seed) - 0.5f) * Rough : d;
    }
    public void Bounds(out Vector3 lo, out Vector3 hi)
    {
        var r = new Vector3(R + Rough, R + Rough, R + Rough);
        lo = new Vector3(MathF.Min(A.X, B.X), MathF.Min(A.Y, B.Y), MathF.Min(A.Z, B.Z)) - r;
        hi = new Vector3(MathF.Max(A.X, B.X), MathF.Max(A.Y, B.Y), MathF.Max(A.Z, B.Z)) + r;
    }
}

public struct SphereCarve : ICarve
{
    public Vector3 C; public float R, Rough, Seed;
    public float Sd(Vector3 p)
    {
        float d = (p - C).Length() - R;
        if (Rough > 0 && MathF.Abs(d) < Rough * 1.2f + 0.026f) d += (Noise3.Value(p * 34f, Seed) - 0.5f) * Rough * 1.5f + (Noise3.Value(p * 85f, Seed + 7) - 0.5f) * Rough * 0.7f;
        return d;
    }
    public void Bounds(out Vector3 lo, out Vector3 hi) { var r = Vector3.One * (R + Rough * 1.2f); lo = C - r; hi = C + r; }
}

/// <summary>Removes everything beyond a ragged plane.</summary>
public struct PlaneCarve : ICarve
{
    public Vector3 O, N; public float Rough, Seed, Limit;
    public float Sd(Vector3 p)
    {
        float d = -(p - O).Dot(N) + (Noise3.Value(p * 55f, Seed) - 0.5f) * Rough * 2f + (Noise3.Value(p * 130f, Seed + 3) - 0.5f) * Rough;
        return Limit > 0 ? MathF.Max(d, (p - O).Length() - Limit) : d;
    }
    public void Bounds(out Vector3 lo, out Vector3 hi) { lo = new(-9, -9, -9); hi = new(9, 9, 9); }
}

public static class Noise3
{
    static float Hash(int x, int y, int z, int s)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + s * 1274126177);
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
    }

    public static float Value(Vector3 p, float seed)
    {
        int s = (int)(seed * 131f);
        int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z);
        float fx = p.X - x, fy = p.Y - y, fz = p.Z - z;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
        float a = Mathf.Lerp(Hash(x, y, z, s), Hash(x + 1, y, z, s), fx), b = Mathf.Lerp(Hash(x, y + 1, z, s), Hash(x + 1, y + 1, z, s), fx);
        float c = Mathf.Lerp(Hash(x, y, z + 1, s), Hash(x + 1, y, z + 1, s), fx), d = Mathf.Lerp(Hash(x, y + 1, z + 1, s), Hash(x + 1, y + 1, z + 1, s), fx);
        return Mathf.Lerp(Mathf.Lerp(a, b, fy), Mathf.Lerp(c, d, fy), fz);
    }
}

/// <summary>Damage of one section of one walker. Allocated on first injury.</summary>
public sealed class ChunkState
{
    public readonly ChunkBase B;
    public readonly float[] Outer;      // exterior surface including dents
    public readonly float[] Cut;        // > 0 where material has been removed
    public readonly byte[] Mark;        // surface blood
    public readonly byte[] Bruise;
    public readonly bool[] Hurt;        // voxel already damaged (repeat damage to the same patch counts once)
    public readonly bool[] Dirty;       // cells that no longer match the base mesh
    public readonly int[] Solid = new int[ChunkBase.MaxSlices];
    public readonly int[][] MusHurt = { new int[ChunkBase.MaxSlices], new int[ChunkBase.MaxSlices] };
    public readonly int[] LabelHurt = new int[Tis.Count];
    public int Volume;
    public float DentMm;
    public bool HasCut, MeshDirty = true;

    public ChunkState(ChunkBase b)
    {
        B = b;
        Outer = (float[])b.D.Clone();
        Cut = new float[b.Count]; Array.Fill(Cut, -1f);
        Mark = new byte[b.Count]; Bruise = new byte[b.Count]; Hurt = new bool[b.Count]; Dirty = new bool[b.Count];
        b.SolidPerSlice.CopyTo(Solid, 0);
        Volume = b.Volume;
    }

    public ChunkState(ChunkState o)
    {
        B = o.B;
        Outer = (float[])o.Outer.Clone(); Cut = (float[])o.Cut.Clone(); Mark = (byte[])o.Mark.Clone(); Bruise = (byte[])o.Bruise.Clone();
        Hurt = (bool[])o.Hurt.Clone(); Dirty = (bool[])o.Dirty.Clone();
        o.Solid.CopyTo(Solid, 0); o.MusHurt[0].CopyTo(MusHurt[0], 0); o.MusHurt[1].CopyTo(MusHurt[1], 0); o.LabelHurt.CopyTo(LabelHurt, 0);
        Volume = o.Volume; DentMm = o.DentMm; HasCut = o.HasCut;
    }

    bool Range(Vector3 lo, Vector3 hi, float pad, out int x0, out int x1, out int y0, out int y1, out int z0, out int z1)
    {
        x0 = Math.Max(0, (int)MathF.Floor((lo.X - pad - B.Origin.X) * B.Inv)); x1 = Math.Min(B.Nx - 1, (int)MathF.Ceiling((hi.X + pad - B.Origin.X) * B.Inv));
        y0 = Math.Max(0, (int)MathF.Floor((lo.Y - pad - B.Origin.Y) * B.Inv)); y1 = Math.Min(B.Ny - 1, (int)MathF.Ceiling((hi.Y + pad - B.Origin.Y) * B.Inv));
        z0 = Math.Max(0, (int)MathF.Floor((lo.Z - pad - B.Origin.Z) * B.Inv)); z1 = Math.Min(B.Nz - 1, (int)MathF.Ceiling((hi.Z + pad - B.Origin.Z) * B.Inv));
        return x0 <= x1 && y0 <= y1 && z0 <= z1;
    }

    void Touch(int x, int y, int z, int i)
    {
        Dirty[i] = true;
        if (x > 0) Dirty[i - 1] = true;
        if (y > 0) { Dirty[i - B.Nx] = true; if (x > 0) Dirty[i - B.Nx - 1] = true; }
        if (z > 0)
        {
            Dirty[i - B.Nxy] = true;
            if (x > 0) Dirty[i - B.Nxy - 1] = true;
            if (y > 0) { Dirty[i - B.Nxy - B.Nx] = true; if (x > 0) Dirty[i - B.Nxy - B.Nx - 1] = true; }
        }
    }

    void HurtVoxel(int i)
    {
        if (Hurt[i]) return;
        Hurt[i] = true;
        byte l = B.Label[i];
        if (l == Tis.Out) return;
        LabelHurt[l]++;
        if (l == Tis.MusA) MusHurt[0][B.Slice[i]]++;
        else if (l == Tis.MusB) MusHurt[1][B.Slice[i]]++;
    }

    /// <summary>Remove a volume. Returns the number of voxels removed.</summary>
    public int Carve<T>(in T c) where T : struct, ICarve
    {
        c.Bounds(out var lo, out var hi);
        if (!Range(lo, hi, B.H * 2.2f, out int x0, out int x1, out int y0, out int y1, out int z0, out int z1)) return 0;
        int removed = 0;
        float near = -1.9f * B.H;
        for (int z = z0; z <= z1; z++)
            for (int y = y0; y <= y1; y++)
            {
                int i = x0 + y * B.Nx + z * B.Nxy;
                for (int x = x0; x <= x1; x++, i++)
                {
                    if (Outer[i] > B.H * 2.5f) continue;
                    float v = -c.Sd(B.P(x, y, z));
                    if (v <= Cut[i] || v < near * 2f) continue;
                    bool was = Cut[i] <= 0f && Outer[i] < 0f && B.Label[i] != Tis.Out;
                    Cut[i] = v;
                    if (v > near) { Touch(x, y, z, i); HasCut = true; MeshDirty = true; }
                    if (v > 0f)
                    {
                        if (was) { removed++; Volume--; Solid[B.Slice[i]]--; }
                        HurtVoxel(i);
                    }
                }
            }
        return removed;
    }

    /// <summary>Close the section with a plain cap at a plane (no wound). claim: also emit the cells next to the plane that belong to a neighbour.</summary>
    public void Trim(Vector3 o, Vector3 n, bool claim)
    {
        for (int z = 0, i = 0; z < B.Nz; z++)
            for (int y = 0; y < B.Ny; y++)
                for (int x = 0; x < B.Nx; x++, i++)
                {
                    float d = (B.P(x, y, z) - o).Dot(n);
                    if (d < -3f * B.H) continue;
                    Outer[i] = BodyShape.Smax(Outer[i], d, 0.012f);
                    Dirty[i] = true;
                }
        Claim = claim; MeshDirty = true; DentMm = MathF.Max(DentMm, 0.01f);
    }
    public bool Claim;

    /// <summary>Press a shallow depression into the surface without opening it.</summary>
    public void Dent(Vector3 at, Vector3 inward, float radius, float depth)
    {
        // sphere cap of the requested width and depth
        float R = (radius * radius + depth * depth) / (2f * depth);
        Vector3 c = at - inward * (R - depth);
        var ext = Vector3.One * (radius * 1.5f + depth);
        if (!Range(at - ext, at + ext, B.H, out int x0, out int x1, out int y0, out int y1, out int z0, out int z1)) return;
        for (int z = z0; z <= z1; z++)
            for (int y = y0; y <= y1; y++)
            {
                int i = x0 + y * B.Nx + z * B.Nxy;
                for (int x = x0; x <= x1; x++, i++)
                {
                    Vector3 p = B.P(x, y, z);
                    float v = R - (p - c).Length();
                    float o = Outer[i];
                    float n = BodyShape.Smax(o, v, 0.012f);
                    if (n <= o + 1e-5f) continue;
                    if (o < 0f && n >= 0f && Cut[i] <= 0f && B.Label[i] != Tis.Out) { Volume--; Solid[B.Slice[i]]--; }
                    Outer[i] = n;
                    Touch(x, y, z, i);
                    MeshDirty = true;
                }
            }
        DentMm = MathF.Max(DentMm, MathF.Min((B.Tri(Outer, at) - B.Tri(B.D, at)) * 1000f, 60f));
    }

    /// <summary>Damage tissue along a path without removing it.</summary>
    public int Trauma(Vector3 a, Vector3 b, float r)
    {
        var c = new CapsuleCarve { A = a, B = b, R = r };
        c.Bounds(out var lo, out var hi);
        if (!Range(lo, hi, 0, out int x0, out int x1, out int y0, out int y1, out int z0, out int z1)) return 0;
        int n = 0;
        for (int z = z0; z <= z1; z++)
            for (int y = y0; y <= y1; y++)
            {
                int i = x0 + y * B.Nx + z * B.Nxy;
                for (int x = x0; x <= x1; x++, i++)
                {
                    if (B.Label[i] == Tis.Out || Hurt[i]) continue;
                    if (c.Sd(B.P(x, y, z)) < 0f) { HurtVoxel(i); n++; }
                }
            }
        return n;
    }

    /// <summary>Blood and bruising on the surface around a wound; blood runs along <paramref name="down"/>.</summary>
    public void Stain(Vector3 at, float r, float amount, Vector3 down, float run, float bruise)
    {
        var ext = Vector3.One * (r * 1.6f + run);
        if (!Range(at - ext, at + ext, B.H, out int x0, out int x1, out int y0, out int y1, out int z0, out int z1)) return;
        for (int z = z0; z <= z1; z++)
            for (int y = y0; y <= y1; y++)
            {
                int i = x0 + y * B.Nx + z * B.Nxy;
                for (int x = x0; x <= x1; x++, i++)
                {
                    if (MathF.Abs(B.D[i]) > B.H * 2.2f && Cut[i] < -B.H * 2.2f) continue;
                    Vector3 p = B.P(x, y, z), q = p - at;
                    float along = q.Dot(down);
                    float d;
                    if (along > 0) { Vector3 side = q - down * along; d = MathF.Sqrt(side.LengthSquared() * 2.2f) + MathF.Max(0f, along - run * (0.4f + Noise3.Value(new Vector3(side.X, side.Z, side.Y) * 90f, at.X * 17f))) * 1.3f; }
                    else d = q.Length();
                    float n = Noise3.Value(p * 62f, at.Y * 13f);
                    float v = Math.Clamp((r * (0.65f + 0.8f * n) - d) / (r * 0.45f) + 0.5f, 0f, 1f) * amount;
                    int m = (int)(v * 255f);
                    bool t = false;
                    if (m > Mark[i]) { Mark[i] = (byte)m; t = true; }
                    if (bruise > 0)
                    {
                        int bv = (int)(Math.Clamp(1.2f - q.Length() / (r * 1.5f), 0f, 1f) * bruise * 255f);
                        if (bv > Bruise[i]) { Bruise[i] = (byte)bv; t = true; }
                    }
                    if (t) { Touch(x, y, z, i); MeshDirty = true; }
                }
            }
    }

    /// <summary>Weakest remaining cross-section between two axial positions (1 = untouched).</summary>
    public float WeakestSlice(out int at)
    {
        at = -1; float w = 1f;
        for (int k = B.FirstSlice; k <= B.LastSlice; k++)
        {
            if (B.SolidPerSlice[k] < 8) continue;
            float f = Solid[k] / (float)B.SolidPerSlice[k];
            if (f < w) { w = f; at = k; }
        }
        return w;
    }

    public float MusclePeak(int m, out int slice)
    {
        int max = 0;
        foreach (int n in B.MusPerSlice[m]) max = Math.Max(max, n);
        float best = 0; slice = -1;
        for (int k = 0; k < ChunkBase.MaxSlices; k++)
        {
            int n = B.MusPerSlice[m][k];
            if (n < max * 0.4f || n < 6) continue;
            float f = MusHurt[m][k] / (float)n;
            if (f > best) { best = f; slice = k; }
        }
        return best;
    }

    public float MuscleAt(int m, int slice)
    {
        int n = B.MusPerSlice[m][slice];
        return n == 0 ? 0f : Math.Min(1f, MusHurt[m][slice] / (float)n);
    }

    public bool IsSolid(int i) => i >= 0 && B.Label[i] != Tis.Out && Outer[i] < 0f && Cut[i] <= 0f;

    /// <summary>Fraction of the original material still present within r of a point.</summary>
    public float SupportNear(Vector3 at, float r)
    {
        if (!Range(at - Vector3.One * r, at + Vector3.One * r, 0, out int x0, out int x1, out int y0, out int y1, out int z0, out int z1)) return 1f;
        int all = 0, now = 0; float rr = r * r;
        for (int z = z0; z <= z1; z++)
            for (int y = y0; y <= y1; y++)
            {
                int i = x0 + y * B.Nx + z * B.Nxy;
                for (int x = x0; x <= x1; x++, i++)
                {
                    if (B.Label[i] == Tis.Out || (B.P(x, y, z) - at).LengthSquared() > rr) continue;
                    all++;
                    if (Outer[i] < 0f && Cut[i] <= 0f) now++;
                }
            }
        return all < 12 ? 1f : now / (float)all;
    }

    [ThreadStatic] static int[] _comp;
    [ThreadStatic] static int[] _queue;

    /// <summary>Drops pieces that a blast has cut off from the main body of the section. Returns their centroids and sizes.</summary>
    public List<(Vector3 at, int size)> RemoveIslands()
    {
        var res = new List<(Vector3, int)>();
        int n = B.Count;
        if (_comp == null || _comp.Length < n) { _comp = new int[n]; _queue = new int[n]; }
        var comp = _comp; var queue = _queue;
        Array.Clear(comp, 0, n);
        int id = 0, bestId = 0, bestSize = 0;
        var sizes = new List<int> { 0 }; var cents = new List<Vector3> { Vector3.Zero };
        for (int s = 0; s < n; s++)
        {
            if (comp[s] != 0 || !IsSolid(s)) continue;
            id++; int qh = 0, qt = 0; queue[qt++] = s; comp[s] = id;
            Vector3 sum = Vector3.Zero;
            while (qh < qt)
            {
                int i = queue[qh++];
                int z = i / B.Nxy, y = (i - z * B.Nxy) / B.Nx, x = i - z * B.Nxy - y * B.Nx;
                sum += new Vector3(x, y, z);
                if (x > 0) Try(i - 1); if (x < B.Nx - 1) Try(i + 1);
                if (y > 0) Try(i - B.Nx); if (y < B.Ny - 1) Try(i + B.Nx);
                if (z > 0) Try(i - B.Nxy); if (z < B.Nz - 1) Try(i + B.Nxy);
                void Try(int j) { if (comp[j] == 0 && IsSolid(j)) { comp[j] = id; queue[qt++] = j; } }
            }
            sizes.Add(qt); cents.Add(B.Origin + sum / qt * B.H);
            if (qt > bestSize) { bestSize = qt; bestId = id; }
        }
        if (id <= 1) return res;
        for (int i = 0; i < n; i++)
        {
            int c = comp[i];
            if (c == 0 || c == bestId) continue;
            Cut[i] = B.H * 0.8f; Volume--; Solid[B.Slice[i]]--; HurtVoxel(i);
            int z = i / B.Nxy, y = (i - z * B.Nxy) / B.Nx, x = i - z * B.Nxy - y * B.Nx;
            Touch(x, y, z, i);
            MeshDirty = true;
        }
        for (int c = 1; c <= id; c++) if (c != bestId && sizes[c] > 3) res.Add((cents[c], sizes[c]));
        return res;
    }

    /// <summary>Recount after the piece has been split so that pieces only answer for their own material.</summary>
    public void DropSlices(bool distal, float cut)
    {
        // nothing extra: Carve() with a PlaneCarve already keeps the counters in step
    }

    /// <summary>March a ray (rest space) through the section. Appends solid intervals.</summary>
    public static void March(ChunkBase b, ChunkState st, Vector3 o, Vector3 d, float t0, float t1, List<(float a, float b)> hits)
    {
        // clip against the chunk bounds
        Vector3 lo = b.Origin, hi = b.Origin + new Vector3(b.Nx - 1, b.Ny - 1, b.Nz - 1) * b.H;
        for (int k = 0; k < 3; k++)
        {
            float dd = d[k];
            if (MathF.Abs(dd) < 1e-7f) { if (o[k] < lo[k] || o[k] > hi[k]) return; continue; }
            float ta = (lo[k] - o[k]) / dd, tb = (hi[k] - o[k]) / dd;
            if (ta > tb) (ta, tb) = (tb, ta);
            t0 = MathF.Max(t0, ta); t1 = MathF.Min(t1, tb);
        }
        if (t0 >= t1) return;
        float step = b.H * 0.45f; bool inside = false; float start = 0;
        float[] outer = st?.Outer ?? b.D;
        for (float t = t0; t <= t1 + step; t += step)
        {
            bool s = false;
            if (t <= t1)
            {
                Vector3 p = o + d * t;
                int i = b.Nearest(p);
                if (i >= 0 && b.Label[i] != Tis.Out)
                {
                    float v = b.Tri(outer, p);
                    if (v < 0f && st != null) v = MathF.Max(v, b.Tri(st.Cut, p));
                    s = v < 0f;
                }
            }
            if (s && !inside) { inside = true; start = t; }
            else if (!s && inside) { inside = false; hits.Add((start - step * 0.5f, t - step * 0.5f)); }
        }
    }
}

/// <summary>Surface-nets extraction. Untouched cells reuse the exact base vertices so that seams never open.</summary>
public static class Mesher
{
    static readonly int[] EdgeA = { 0, 2, 4, 6, 0, 1, 4, 5, 0, 1, 2, 3 };
    static readonly int[] EdgeB = { 1, 3, 5, 7, 2, 3, 6, 7, 4, 5, 6, 7 };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Crossing(float[] D, int i, int nx, int nxy, out Vector3 f)
    {
        Span<float> c = stackalloc float[8];
        c[0] = D[i]; c[1] = D[i + 1]; c[2] = D[i + nx]; c[3] = D[i + nx + 1];
        c[4] = D[i + nxy]; c[5] = D[i + nxy + 1]; c[6] = D[i + nxy + nx]; c[7] = D[i + nxy + nx + 1];
        return Average(c, out f);
    }

    static bool Average(ReadOnlySpan<float> c, out Vector3 f)
    {
        f = default;
        int m = 0;
        for (int k = 0; k < 8; k++) if (c[k] < 0f) m |= 1 << k;
        if (m == 0 || m == 255) return false;
        float sx = 0, sy = 0, sz = 0; int n = 0;
        for (int e = 0; e < 12; e++)
        {
            int a = EdgeA[e], b = EdgeB[e];
            float va = c[a], vb = c[b];
            if ((va < 0f) == (vb < 0f)) continue;
            float t = va / (va - vb);
            sx += (a & 1) + ((b & 1) - (a & 1)) * t;
            sy += ((a >> 1) & 1) + (((b >> 1) & 1) - ((a >> 1) & 1)) * t;
            sz += ((a >> 2) & 1) + (((b >> 2) & 1) - ((a >> 2) & 1)) * t;
            n++;
        }
        f = new Vector3(sx, sy, sz) / n;
        return true;
    }

    [ThreadStatic] static float[] _d;
    [ThreadStatic] static int[] _vi;
    [ThreadStatic] static List<Vector3> _pos, _nrm;
    [ThreadStatic] static List<Color> _col;
    [ThreadStatic] static List<float> _rest, _wt;
    [ThreadStatic] static List<int> _bn, _ix;

    /// <summary>Build geometry. A null state gives the intact section.</summary>
    public static MeshData Build(ChunkBase b, ChunkState st)
    {
        int n = b.Count, nx = b.Nx, nxy = b.Nxy, ny = b.Ny;
        if (_vi == null || _vi.Length < n) { _vi = new int[n]; _d = new float[n]; }
        _pos ??= new(8192); _nrm ??= new(8192); _col ??= new(8192); _rest ??= new(32768); _wt ??= new(32768); _bn ??= new(32768); _ix ??= new(49152);
        _pos.Clear(); _nrm.Clear(); _col.Clear(); _rest.Clear(); _wt.Clear(); _bn.Clear(); _ix.Clear();
        var vi = _vi; float[] D;
        if (st == null || (!st.HasCut && st.DentMm <= 0)) D = st?.Outer ?? b.D;
        else
        {
            D = _d;
            float[] o = st.Outer, c = st.Cut;
            int w = System.Numerics.Vector<float>.Count, k = 0;
            for (; k <= n - w; k += w) System.Numerics.Vector.Max(new System.Numerics.Vector<float>(o, k), new System.Numerics.Vector<float>(c, k)).CopyTo(D, k);
            for (; k < n; k++) D[k] = MathF.Max(o[k], c[k]);
        }

        Span<float> own = stackalloc float[Rig.N];
        Span<float> cc = stackalloc float[8];
        for (int i = 0; i < n; i++)
        {
            vi[i] = -1;
            if (!b.CellIn[i] && !(st != null && st.Claim && st.Dirty[i] && i + nxy + nx + 1 < n && i % nx < nx - 1 && (i / nx) % ny < ny - 1)) continue;
            if (st == null || !st.Dirty[i])
            {
                int v = b.CellVert[i];
                if (v < 0) continue;
                vi[i] = _pos.Count;
                Add(b, b.VPos[v], b.VNrm[v], new Color(0, 0, 0, b.VAo[v]), 0, b.VB1[v], b.VW1[v], b.VB2[v], b.VW2[v]);
                continue;
            }
            cc[0] = D[i]; cc[1] = D[i + 1]; cc[2] = D[i + nx]; cc[3] = D[i + nx + 1];
            cc[4] = D[i + nxy]; cc[5] = D[i + nxy + 1]; cc[6] = D[i + nxy + nx]; cc[7] = D[i + nxy + nx + 1];
            if (!Average(cc, out Vector3 f)) continue;
            {
                int z = i / nxy, y = (i - z * nxy) / nx, x = i - z * nxy - y * nx;
                Vector3 p = b.Origin + new Vector3(x + f.X, y + f.Y, z + f.Z) * b.H;
                Vector3 g = Grad(D, b, x, y, z, f);
                float gl = g.Length();
                Vector3 nn = gl > 1e-6f ? g / gl : Vector3.Up;
                float cut = b.Tri(st.Cut, p), outr = b.Tri(st.Outer, p), orig = b.Tri(b.D, p);
                // pull onto the interpolated surface
                p -= nn * Math.Clamp(b.Tri(D, p) / MathF.Max(gl * b.Inv, 0.6f), -b.H * 0.45f, b.H * 0.45f);
                float flesh = Math.Clamp(0.5f + (cut - outr) / (b.H * 1.1f), 0f, 1f);
                float depth = -orig;
                float mark = (st.Mark[i] + st.Mark[i + 1] + st.Mark[i + nx] + st.Mark[i + nxy] + st.Mark[i + nxy + nx + 1]) / 1275f;
                float br = (st.Bruise[i] + st.Bruise[i + nxy + nx + 1]) / 510f;
                float dent = Math.Clamp((outr - orig) / 0.012f, 0f, 1f);
                byte ti = depth > 0.004f ? BodyShape.Tissue(b.S, p, depth) : Tis.Out;
                float ao = b.CellVert[i] >= 0 && flesh < 0.4f ? b.VAo[b.CellVert[i]] : Math.Clamp(1f - depth * 5f, 0.35f, 1f);
                int bi1, bi2; float w1, w2;
                int bv = b.CellVert[i];
                if (bv >= 0) { bi1 = b.VB1[bv]; w1 = b.VW1[bv]; bi2 = b.VB2[bv]; w2 = b.VW2[bv]; }
                else { b.Shape.Body(p, own); b.Shape.Weights(b.S, p, own, out bi1, out w1, out bi2, out w2); }
                vi[i] = _pos.Count;
                Add(b, p, nn, new Color(flesh, mark, MathF.Max(br, dent * 0.8f), ao), ti == Tis.Out ? 1 : ti, bi1, w1, bi2, w2);
            }
        }

        // quads around every crossed lattice edge
        for (int i = 0; i < n; i++)
        {
            if (vi[i] < 0) continue;
            float d0 = D[i];
            int a = vi[i];
            // +x edge: cells (y-1,z-1) (y,z-1) (y,z) (y-1,z)
            int iy = i - nx, iz = i - nxy, ix = i - 1;
            if (iz >= 0 && iy >= 0 && iz - nx >= 0 && (d0 < 0f) != (D[i + 1] < 0f)) Quad(vi[iz - nx], vi[iz], a, vi[iy], d0 < 0f);
            if (iz >= 0 && ix >= 0 && iz - 1 >= 0 && (d0 < 0f) != (D[i + nx] < 0f)) Quad(vi[iz - 1], vi[ix], a, vi[iz], d0 < 0f);
            if (iy >= 0 && ix >= 0 && iy - 1 >= 0 && (d0 < 0f) != (D[i + nxy] < 0f)) Quad(vi[iy - 1], vi[iy], a, vi[ix], d0 < 0f);
        }

        return new MeshData
        {
            Pos = _pos.ToArray(), Nrm = _nrm.ToArray(), Col = _col.ToArray(), Rest = _rest.ToArray(),
            Bones = _bn.ToArray(), Weights = _wt.ToArray(), Index = _ix.ToArray()
        };
    }

    static void Quad(int c0, int c1, int c2, int c3, bool outward)
    {
        if (c0 < 0 || c1 < 0 || c2 < 0 || c3 < 0) return;
        // split along the shorter diagonal
        bool alt = _pos[c0].DistanceSquaredTo(_pos[c2]) > _pos[c1].DistanceSquaredTo(_pos[c3]);
        var ix = _ix;
        if (outward)
        {
            if (!alt) { ix.Add(c0); ix.Add(c3); ix.Add(c2); ix.Add(c0); ix.Add(c2); ix.Add(c1); }
            else { ix.Add(c0); ix.Add(c3); ix.Add(c1); ix.Add(c1); ix.Add(c3); ix.Add(c2); }
        }
        else
        {
            if (!alt) { ix.Add(c0); ix.Add(c2); ix.Add(c3); ix.Add(c0); ix.Add(c1); ix.Add(c2); }
            else { ix.Add(c0); ix.Add(c1); ix.Add(c3); ix.Add(c1); ix.Add(c2); ix.Add(c3); }
        }
    }

    static Vector3 Grad(float[] D, ChunkBase b, int x, int y, int z, Vector3 f)
    {
        Vector3 g = default;
        for (int k = 0; k < 8; k++)
        {
            int dx = k & 1, dy = (k >> 1) & 1, dz = k >> 2;
            float w = (dx == 1 ? f.X : 1 - f.X) * (dy == 1 ? f.Y : 1 - f.Y) * (dz == 1 ? f.Z : 1 - f.Z);
            int X = x + dx, Y = y + dy, Z = z + dz, i = X + Y * b.Nx + Z * b.Nxy;
            g.X += w * (D[X < b.Nx - 1 ? i + 1 : i] - D[X > 0 ? i - 1 : i]);
            g.Y += w * (D[Y < b.Ny - 1 ? i + b.Nx : i] - D[Y > 0 ? i - b.Nx : i]);
            g.Z += w * (D[Z < b.Nz - 1 ? i + b.Nxy : i] - D[Z > 0 ? i - b.Nxy : i]);
        }
        return g * 0.5f;
    }

    static void Add(ChunkBase b, Vector3 p, Vector3 n, Color c, float tissue, int b1, float w1, int b2, float w2)
    {
        _pos.Add(p); _nrm.Add(n); _col.Add(c);
        _rest.Add(p.X); _rest.Add(p.Y); _rest.Add(p.Z); _rest.Add(tissue);
        _bn.Add(b.S); _bn.Add(b1 < 0 ? b.S : b1); _bn.Add(b2 < 0 ? b.S : b2); _bn.Add(b.S);
        _wt.Add(1f - w1 - w2); _wt.Add(b1 < 0 ? 0 : w1); _wt.Add(b2 < 0 ? 0 : w2); _wt.Add(0);
    }

    /// <summary>Redirect logical bones to actual ones; influences of disconnected neighbours (-1) fall back to the owner.</summary>
    public static void Remap(MeshData m, int owner, ReadOnlySpan<int> map)
    {
        int o = map[owner];
        for (int i = 0; i < m.Bones.Length; i++)
        {
            int t = map[m.Bones[i]];
            m.Bones[i] = t < 0 ? o : t;
        }
    }
}

/// <summary>All shared geometry for one body style.</summary>
public sealed class BodyModel
{
    public readonly BodyShape Shape;
    public readonly ChunkBase[] Chunks = new ChunkBase[Rig.N];
    public readonly ArrayMesh[] Meshes = new ArrayMesh[Rig.N];
    public ArrayMesh Whole;

    static readonly BodyModel[] Cache = new BodyModel[5];

    BodyModel(BodyStyle style) { Shape = new BodyShape(style); }

    public static BodyModel Get(BodyStyle style) => Cache[(int)style] ??= Create(style);

    static BodyModel Create(BodyStyle style)
    {
        var m = new BodyModel(style);
        bool pl = style == BodyStyle.Player;
        Parallel.For(0, Rig.N, s =>
        {
            float h = s switch { 3 => 0.0095f, 6 or 9 => pl ? 0.0036f : 0.0056f, 12 or 15 => 0.0098f, 0 or 1 or 2 => 0.0118f, _ => 0.0108f };
            if (pl && s is 5 or 8) h = pl ? 0.0075f : h;
            m.Chunks[s] = ChunkBase.Build(m.Shape, s, h);
        });
        return m;
    }

    /// <summary>GPU upload; call on the main thread.</summary>
    public void Upload()
    {
        if (Whole != null) return;
        var all = new List<MeshData>();
        for (int s = 0; s < Rig.N; s++) { Meshes[s] = Chunks[s].Intact.ToMesh(); all.Add(Chunks[s].Intact); }
        Whole = MeshData.Merge(all).ToMesh();
    }

    public static void PreloadAll() => Parallel.For(0, 5, i => Get((BodyStyle)i));
}



