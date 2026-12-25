using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Flat-shaded convex pieces and smooth tubes gathered into one mesh. Shared by the reference room builder and by the
/// rooms generated during a run, so it allocates nothing per piece.
/// </summary>
public sealed class ServerCoreGeometry
{
    private readonly List<Vector3> _vertices = new List<Vector3>(), _normals = new List<Vector3>();
    private readonly List<int> _triangles = new List<int>();
    private readonly Vector3[] _corners = new Vector3[16];

    public int VertexCount => _vertices.Count;

    /// <summary>Box with chamfered edges.</summary>
    public void Box(Vector3 centre, Vector3 size, float bevel, Quaternion turn)
    {
        Vector3 h = size * .5f; bevel = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * .9f);
        // Corner (sx, sy, sz) keeps one vertex per face direction.
        Vector3 V(int axis, int sx, int sy, int sz) => new Vector3(sx * (h.x - (axis == 0 ? 0 : bevel)), sy * (h.y - (axis == 1 ? 0 : bevel)), sz * (h.z - (axis == 2 ? 0 : bevel)));
        for (int s = -1; s <= 1; s += 2)
        {
            Quad(centre, turn, V(0, s, -1, -1), V(0, s, 1, -1), V(0, s, 1, 1), V(0, s, -1, 1));
            Quad(centre, turn, V(1, -1, s, -1), V(1, 1, s, -1), V(1, 1, s, 1), V(1, -1, s, 1));
            Quad(centre, turn, V(2, -1, -1, s), V(2, 1, -1, s), V(2, 1, 1, s), V(2, -1, 1, s));
            for (int t = -1; t <= 1; t += 2)
            {
                Quad(centre, turn, V(0, s, t, -1), V(0, s, t, 1), V(1, s, t, 1), V(1, s, t, -1));
                Quad(centre, turn, V(0, s, -1, t), V(0, s, 1, t), V(2, s, 1, t), V(2, s, -1, t));
                Quad(centre, turn, V(1, -1, s, t), V(1, 1, s, t), V(2, 1, s, t), V(2, -1, s, t));
                for (int u = -1; u <= 1; u += 2)
                {
                    _corners[0] = V(0, s, t, u); _corners[1] = V(1, s, t, u); _corners[2] = V(2, s, t, u);
                    Face(centre, turn, 3);
                }
            }
        }
    }

    /// <summary>Plain box, a quarter of the cost: for small lights and for what is far away.</summary>
    public void Block(Vector3 centre, Vector3 size, Quaternion turn)
    {
        Vector3 h = size * .5f;
        for (int s = -1; s <= 1; s += 2)
        {
            Quad(centre, turn, new Vector3(s * h.x, -h.y, -h.z), new Vector3(s * h.x, h.y, -h.z), new Vector3(s * h.x, h.y, h.z), new Vector3(s * h.x, -h.y, h.z));
            Quad(centre, turn, new Vector3(-h.x, s * h.y, -h.z), new Vector3(h.x, s * h.y, -h.z), new Vector3(h.x, s * h.y, h.z), new Vector3(-h.x, s * h.y, h.z));
            Quad(centre, turn, new Vector3(-h.x, -h.y, s * h.z), new Vector3(h.x, -h.y, s * h.z), new Vector3(h.x, h.y, s * h.z), new Vector3(-h.x, h.y, s * h.z));
        }
    }

    /// <summary>Convex solid through horizontal rings of <paramref name="sides"/> corners (at most 16).</summary>
    public void Loft(Vector3 centre, Quaternion turn, int sides, params (float y, float radius)[] rings)
    {
        float middle = 0; foreach (var ring in rings) middle += ring.y; middle /= rings.Length;
        Vector3 P(int ring, int side)
        { float a = side * Mathf.PI * 2 / sides; return new Vector3(Mathf.Sin(a) * rings[ring].radius, rings[ring].y - middle, Mathf.Cos(a) * rings[ring].radius); }
        Vector3 origin = centre + turn * Vector3.up * middle;
        for (int r = 0; r + 1 < rings.Length; r++) for (int s = 0; s < sides; s++) Quad(origin, turn, P(r, s), P(r, s + 1), P(r + 1, s + 1), P(r + 1, s));
        for (int s = 0; s < sides; s++) _corners[s] = P(0, s);
        Face(origin, turn, sides);
        for (int s = 0; s < sides; s++) _corners[s] = P(rings.Length - 1, s);
        Face(origin, turn, sides);
    }

    /// <summary>Convex flat plate over a contour (x, z), chamfered at the top. A sliver too thin for the chamfer stays square.</summary>
    public void Plate(IReadOnlyList<Vector2> contour, float top, float bottom, float bevel)
    {
        int n = contour.Count; if (n < 3 || n > 16) return;
        Vector2 middle = Vector2.zero; float area = 0;
        for (int i = 0; i < n; i++) { Vector2 a = contour[i], b = contour[(i + 1) % n]; middle += a; area += a.x * b.y - a.y * b.x; }
        middle /= n; float turn = Mathf.Sign(area); var origin = new Vector3(middle.x, (top + bottom) * .5f, middle.y); float half = (top - bottom) * .5f;
        for (int i = 0; i < n; i++)
        {
            Vector2 p = contour[i], u = (p - contour[(i + n - 1) % n]).normalized, v = (contour[(i + 1) % n] - p).normalized;
            Vector2 a = new Vector2(-u.y, u.x) * turn, b = new Vector2(-v.y, v.x) * turn; _inset[i] = p + (a + b) / Mathf.Max(1f + Vector2.Dot(a, b), .2f) * bevel;
        }
        for (int i = 0; i < n && bevel > 0; i++)
            if (Vector2.Dot(_inset[(i + 1) % n] - _inset[i], contour[(i + 1) % n] - contour[i]) <= 0f) bevel = 0f;
        Vector3 Low(int i) { var p = contour[i % n] - middle; return new Vector3(p.x, -half, p.y); }
        Vector3 Edge(int i) { var p = contour[i % n] - middle; return new Vector3(p.x, half - bevel, p.y); }
        Vector3 High(int i) { var p = (bevel > 0 ? _inset[i % n] : contour[i % n]) - middle; return new Vector3(p.x, half, p.y); }
        for (int i = 0; i < n; i++)
        {
            if ((contour[(i + 1) % n] - contour[i]).sqrMagnitude < 1e-6f) continue;
            Quad(origin, Quaternion.identity, Low(i), Low(i + 1), Edge(i + 1), Edge(i));
            if (bevel > 0) Quad(origin, Quaternion.identity, Edge(i), Edge(i + 1), High(i + 1), High(i));
        }
        // Drawn with a given normal: three first corners almost on one line would spoil it.
        int first = _vertices.Count;
        for (int i = 0; i < n; i++) { _vertices.Add(origin + High(turn > 0 ? n - 1 - i : i)); _normals.Add(Vector3.up); }
        for (int i = 1; i + 1 < n; i++) Triangle(first, first + i, first + i + 1);
    }
    private readonly Vector2[] _inset = new Vector2[16];

    /// <summary>
    /// Convex section (x = distance from the line, y = height) swept from <paramref name="a"/> to <paramref name="b"/>. Each end has its own
    /// outward direction, longer than 1 at a corner, so neighbouring pieces meet in a mitre.
    /// </summary>
    public void Sweep(Vector3 a, Vector3 outA, Vector3 b, Vector3 outB, params Vector2[] section)
    {
        int n = section.Length; Vector3 middle = Vector3.zero;
        Vector3 A(int i) { var s = section[i % n]; return a + outA * s.x + Vector3.up * s.y; }
        Vector3 B(int i) { var s = section[i % n]; return b + outB * s.x + Vector3.up * s.y; }
        for (int i = 0; i < n; i++) middle += A(i) + B(i);
        middle /= n * 2;
        for (int i = 0; i < n; i++) Quad(middle, Quaternion.identity, A(i) - middle, A(i + 1) - middle, B(i + 1) - middle, B(i) - middle);
        for (int i = 0; i < n; i++) _corners[i] = A(i) - middle;
        Face(middle, Quaternion.identity, n);
        for (int i = 0; i < n; i++) _corners[i] = B(i) - middle;
        Face(middle, Quaternion.identity, n);
    }

    public void Tube(IReadOnlyList<Vector3> points, float radius, int sides)
    {
        int start = _vertices.Count; Vector3 side = Vector3.right;
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 along = (points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)]).normalized;
            side = Vector3.ProjectOnPlane(side, along).normalized; if (side.sqrMagnitude < .1f) side = Vector3.ProjectOnPlane(Vector3.forward, along).normalized;
            Vector3 up = Vector3.Cross(along, side);
            for (int s = 0; s < sides; s++)
            { float a = s * Mathf.PI * 2 / sides; Vector3 n = side * Mathf.Cos(a) + up * Mathf.Sin(a); _vertices.Add(points[i] + n * radius); _normals.Add(n); }
        }
        for (int i = 0; i + 1 < points.Count; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = start + i * sides + s, b = start + i * sides + (s + 1) % sides;
                Triangle(a, b, a + sides); Triangle(b, b + sides, a + sides);
            }
    }

    private void Quad(Vector3 centre, Quaternion turn, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    { _corners[0] = a; _corners[1] = b; _corners[2] = c; _corners[3] = d; Face(centre, turn, 4); }

    /// <summary>Convex face; the winding is fixed so it always looks away from the piece's own centre.</summary>
    private void Face(Vector3 centre, Quaternion turn, int count)
    {
        Vector3 normal = Vector3.Cross(_corners[1] - _corners[0], _corners[2] - _corners[0]).normalized;
        Vector3 middle = Vector3.zero; for (int i = 0; i < count; i++) middle += _corners[i];
        bool reverse = Vector3.Dot(normal, middle) < 0; if (reverse) normal = -normal;
        int first = _vertices.Count; normal = turn * normal;
        for (int i = 0; i < count; i++) { _vertices.Add(centre + turn * _corners[reverse ? count - 1 - i : i]); _normals.Add(normal); }
        for (int i = 1; i + 1 < count; i++) Triangle(first, first + i, first + i + 1);
    }

    private void Triangle(int a, int b, int c) { _triangles.Add(a); _triangles.Add(b); _triangles.Add(c); }

    public Mesh ToMesh(string name)
    {
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(_vertices); mesh.SetNormals(_normals); mesh.SetUVs(0, new Vector2[_vertices.Count]); mesh.SetTriangles(_triangles, 0); mesh.RecalculateBounds(); return mesh;
    }
}
