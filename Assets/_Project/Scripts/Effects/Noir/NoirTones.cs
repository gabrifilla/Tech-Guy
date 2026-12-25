using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Flat greys of the noir city gathered into one mesh for the Tone shader: every piece carries its own tone (0 black, 1 white) and how
/// much of it is left in a blackout.
/// </summary>
public sealed class NoirTones
{
    /// <summary>What a blackout leaves of paint and stone, and of a light.</summary>
    public const float Paint = .4f, Light = .1f;

    private readonly List<Vector3> _points = new List<Vector3>(); private readonly List<Vector2> _tones = new List<Vector2>(); private readonly List<int> _triangles = new List<int>();
    public bool IsEmpty => _points.Count == 0;

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float tone, float left = Paint)
    {
        int first = _points.Count; _points.Add(a); _points.Add(b); _points.Add(c); _points.Add(d); var how = new Vector2(tone, left); for (int i = 0; i < 4; i++) _tones.Add(how);
        _triangles.Add(first); _triangles.Add(first + 1); _triangles.Add(first + 2); _triangles.Add(first); _triangles.Add(first + 2); _triangles.Add(first + 3);
    }

    /// <summary>Square bar from end to end.</summary>
    public void Bar(Vector3 a, Vector3 b, float thickness, float tone, float left = Paint)
    {
        Vector3 along = b - a; if (along.sqrMagnitude < 1e-8f) return;
        along.Normalize(); Vector3 x = Vector3.Cross(along, Mathf.Abs(along.y) > .9f ? Vector3.right : Vector3.up).normalized * thickness * .5f, y = Vector3.Cross(along, x); a -= along * thickness * .5f; b += along * thickness * .5f;
        Quad(a + x + y, b + x + y, b - x + y, a - x + y, tone, left); Quad(a + x - y, b + x - y, b - x - y, a - x - y, tone, left);
        Quad(a + x + y, b + x + y, b + x - y, a + x - y, tone, left); Quad(a - x + y, b - x + y, b - x - y, a - x - y, tone, left);
    }

    /// <summary>Twelve edges of a box standing at <paramref name="foot"/>.</summary>
    public void Edges(Vector3 foot, Vector3 size, Quaternion turn, float thickness, float tone)
    {
        Vector3 P(int x, int y, int z) => foot + turn * new Vector3(x * size.x * .5f, y * size.y, z * size.z * .5f);
        for (int a = -1; a <= 1; a += 2)
        {
            for (int y = 0; y <= 1; y++) { Bar(P(-1, y, a), P(1, y, a), thickness, tone); Bar(P(a, y, -1), P(a, y, 1), thickness, tone); }
            for (int b = -1; b <= 1; b += 2) Bar(P(a, 0, b), P(a, 1, b), thickness, tone);
        }
    }

    /// <summary>Disc, or a ring when <paramref name="hole"/> is not zero.</summary>
    public void Disc(Vector3 centre, Vector3 right, Vector3 up, float radius, float tone, float left = Paint, float hole = 0f, int sides = 20)
    {
        Vector3 P(int i, float r) { float a = i * Mathf.PI * 2f / sides; return centre + (right * Mathf.Sin(a) + up * Mathf.Cos(a)) * r; }
        for (int i = 0; i < sides; i++) Quad(P(i, hole), P(i, radius), P(i + 1, radius), P(i + 1, hole), tone, left);
    }

    /// <summary>Loop of bars, such as the rim of a bin.</summary>
    public void Ring(Vector3 centre, float radius, float thickness, float tone, int sides = 12)
    {
        Vector3 P(int i) { float a = i * Mathf.PI * 2f / sides; return centre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius; }
        for (int i = 0; i < sides; i++) Bar(P(i), P(i + 1), thickness, tone);
    }

    // ------------------------------------------------------------------ letters

    // Seven rows of five points per letter, as in the sign that falls: lamps, not type.
    private const string Alphabet = "ABCDEFGHIJLMNOPQRSTUVXZ";
    private static readonly string[] Rows =
    {
        "0E11111F111111", "1E11111E11111E", "0E11101010110E", "1E11111111111E", "1F10101E10101F", "1F10101E101010", "0E11101711110F", "1111111F111111", "0E04040404040E", "0702020202120C", "1010101010101F",
        "111B1515111111", "11191915131311", "0E11111111110E", "1E11111E101010", "0E11111115120D", "1E11111E141211", "0F10100E01011E", "1F040404040404", "1111111111110E", "11111111110A04", "11110A040A1111", "1F01020408101F"
    };
    private const string Accented = "ÁÉÍÓÚÔÊÃÇ", Plain = "AEIOUOEAC";

    /// <summary>Width of the word in units of its height.</summary>
    public static float WidthOf(string word) => (word.Length * 6 - 1) / 7f;

    /// <summary>Word centred at <paramref name="centre"/>, read along <paramref name="right"/>. Seen from both sides, right only from the front.</summary>
    public void Text(string word, Vector3 centre, Vector3 right, Vector3 up, float height, float tone, float left)
    {
        float unit = height / 7f; Vector3 corner = centre - right * WidthOf(word) * height * .5f + up * height * .5f;
        void Run(float x, float width, float row) { Vector3 a = corner + right * x * unit - up * (row + 1.12f) * unit, u = up * unit * 1.24f, r = right * (width + .12f) * unit; Quad(a, a + u, a + u + r, a + r, tone, left); }
        for (int i = 0; i < word.Length; i++)
        {
            char letter = word[i]; int accent = Accented.IndexOf(letter); if (accent >= 0) letter = Plain[accent];
            int index = Alphabet.IndexOf(letter); if (index < 0) continue;
            for (int row = 0; row < 7; row++)
            {
                int bits = System.Convert.ToInt32(Rows[index].Substring(row * 2, 2), 16);
                for (int x = 0; x < 5;)
                {
                    if ((bits >> 4 - x & 1) == 0) { x++; continue; }
                    int first = x; while (x < 5 && (bits >> 4 - x & 1) != 0) x++;
                    Run(i * 6 + first, x - first, row);
                }
            }
            if (accent < 0) continue;
            if (accent == 8) Run(i * 6 + 2, 1f, 7f);
            else if (accent < 5) { Run(i * 6 + 2, 1f, -1.6f); Run(i * 6 + 3, 1f, -2.5f); }
            else if (accent == 7) Run(i * 6 + 1, 3f, -1.8f);
            else { Run(i * 6 + 1, 1f, -1.5f); Run(i * 6 + 2, 1f, -2.3f); Run(i * 6 + 3, 1f, -1.5f); }
        }
    }

    public Mesh ToMesh(string name)
    {
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; mesh.SetVertices(_points); mesh.SetUVs(0, _tones); mesh.SetTriangles(_triangles, 0); mesh.RecalculateBounds(); return mesh;
    }
}
