using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What a room with a drawn contour adds to the noir: the same buildings, kerbs and gates following walls of any angle, and the
/// marks on the floor cut along those walls. <see cref="NoirRunArt"/> decides what stands where.
/// </summary>
public sealed partial class NoirRoomArt
{
    internal static readonly int ContourId = Shader.PropertyToID("_NoirContour"), ContourAreaId = Shader.PropertyToID("_NoirContourArea");
    private const float ContourReach = 1.2f, ContourCell = .3f; // the reach is also written in NoirContour.hlsl

    private Texture2D _contour;
    private Vector4 _contourArea;
    /// <summary>Null in the rectangular rooms, whose box is enough.</summary>
    public Texture Contour => _contour;

    /// <summary>From now on the marks of this room end at the walls of <paramref name="shape"/>: red warnings and the light of its lamps.</summary>
    internal void SetContour(RoomShape shape)
    {
        Vector2 min = shape.Bounds.min - Vector2.one * 1.5f, size = shape.Bounds.size + Vector2.one * 3f; int w = Mathf.CeilToInt(size.x / ContourCell), h = Mathf.CeilToInt(size.y / ContourCell);
        size = new Vector2(w, h) * ContourCell; var distance = new float[w * h]; var inside = new bool[w * h]; for (int i = 0; i < distance.Length; i++) distance[i] = ContourReach;
        void Loop(IReadOnlyList<Vector2> points)
        {
            for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
            {
                Vector2 a = (points[j] - min) / ContourCell - Vector2.one * .5f, b = (points[i] - min) / ContourCell - Vector2.one * .5f, along = b - a; float reach = ContourReach / ContourCell, square = Mathf.Max(along.sqrMagnitude, 1e-6f);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - reach)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + reach)), y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - reach)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + reach));
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x - a.x, py = y - a.y, t = Mathf.Clamp01((px * along.x + py * along.y) / square); px -= along.x * t; py -= along.y * t;
                        float d = Mathf.Sqrt(px * px + py * py) * ContourCell; if (d < distance[x + y * w]) distance[x + y * w] = d;
                    }
                    if (a.y > y == b.y > y) continue;
                    for (int x = Mathf.Max(0, Mathf.FloorToInt(a.x + along.x * (y - a.y) / along.y) + 1); x < w; x++) inside[x + y * w] = !inside[x + y * w];
                }
            }
        }
        Loop(shape.Outline); foreach (var hole in shape.Holes) Loop(hole);
        var pixels = new byte[w * h]; for (int i = 0; i < pixels.Length; i++) pixels[i] = (byte)Mathf.RoundToInt(255f * (.5f + (inside[i] ? distance[i] : -distance[i]) / (ContourReach * 2f)));
        _contour = new Texture2D(w, h, TextureFormat.R8, false, true) { name = "Contorno da sala", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        _contour.SetPixelData(pixels, 0); _contour.Apply(false, true);
        Vector3 at = transform.position; _contourArea = new Vector4(at.x + min.x, at.z + min.y, 1f / size.x, 1f / size.y);
        foreach (var lamp in NoirLampVisual.InRoomOf(transform)) lamp.CutAt(_contour, _contourArea);
    }

    private void CutAtContour() { if (_contour) Shader.SetGlobalTexture(ContourId, _contour); Shader.SetGlobalVector(ContourAreaId, _contour ? _contourArea : Vector4.zero); }

    private void OnDestroy() { if (_contour) Destroy(_contour); }

    // ------------------------------------------------------------------ drawing

    /// <summary>One straight stretch of a front. The outward directions at its ends are longer than 1 at a corner, so neighbours meet in a mitre.</summary>
    internal readonly struct Stretch
    {
        public readonly Vector2 A, B, OutA, OutB, Normal;
        public Stretch(Vector2 a, Vector2 b, Vector2 outA, Vector2 outB, Vector2 normal) { A = a; B = b; OutA = outA; OutB = outB; Normal = normal; }
        public float Length => (B - A).magnitude;
        public Vector2 Middle => (A + B) * .5f;
    }

    internal struct BuildingLook
    {
        public float Depth, Height;
        /// <summary>No other building beside this end: its side wall is seen.</summary>
        public bool FirstOpen, LastOpen;
        /// <summary>The front ends at this side with an upright line; between two buildings one line is enough.</summary>
        public bool LastLine;
        /// <summary>A building of the second row, without doors, ledges or light on the floor.</summary>
        public bool Plain;
        /// <summary>There is height to spare for a chimney or a water tank.</summary>
        public bool Roof;
        public int FirstStorey;
    }

    /// <summary>Pieces of one place in world coordinates, gathered per material.</summary>
    internal sealed class City
    {
        private readonly Batch _draw;
        public City(NoirStyle style, Vector2 seed) { _draw = new Batch(style, seed); }
        public float Range(float a, float b) => _draw.Range(a, b);
        /// <summary>Street where nobody walks.</summary>
        public void Ground(Vector2 middle, Vector2 size) => _draw.Ground(V3(middle, -.03f), size);
        public void Building(IReadOnlyList<Stretch> front, in BuildingLook look) => _draw.Building(front, look);
        public void Kerb(Stretch s, ref float walked) => _draw.Kerb(s, ref walked);
        public void Tunnel(Vector2 mouth, Vector2 outward, float width, float height, float depth) => _draw.Tunnel(mouth, outward, width, height, depth);
        public void Cutting(Vector2 mouth, Vector2 outward, float width, float length) => _draw.Cutting(mouth, outward, width, length);
        public void Fountain(Vector2 centre, float radius, float height) => _draw.Fountain(V3(centre), radius, height);

        public void Flush(Transform parent, string label)
        {
            var root = new GameObject(label).transform; root.SetParent(parent, false); root.SetPositionAndRotation(Vector3.zero, Quaternion.identity); _draw.Flush(root);
        }
    }

    private static Vector3 V3(Vector2 p, float y = 0f) => new Vector3(p.x, y, p.y);

    private sealed partial class Batch
    {
        private const float Setback = .05f, KerbWidth = .5f, KerbHeight = .22f, PostGap = 2.6f;

        private void Bar(Vector3 a, Vector3 b, float thickness = Line)
        { Vector3 along = b - a; _edges.Block((a + b) * .5f, new Vector3(thickness, thickness, along.magnitude + thickness), Quaternion.LookRotation(along, Mathf.Abs(along.normalized.y) > .9f ? Vector3.right : Vector3.up)); }

        private static void Prism(ServerCoreGeometry into, in Stretch s, float near, float far, float bottom, float top)
            => into.Sweep(V3(s.A), V3(s.OutA), V3(s.B), V3(s.OutB), new Vector2(near, bottom), new Vector2(far, bottom), new Vector2(far, top), new Vector2(near, top));

        private readonly Flat _outside = new Flat();
        public void Ground(Vector3 centre, Vector2 size)
        {
            float x = size.x * .5f, z = size.y * .5f;
            _outside.Quad(centre + new Vector3(-x, 0f, -z), centre + new Vector3(-x, 0f, z), centre + new Vector3(x, 0f, z), centre + new Vector3(x, 0f, -z), 0f);
        }

        /// <summary>One building whose front follows the wall, however it bends.</summary>
        public void Building(IReadOnlyList<Stretch> front, in BuildingLook look)
        {
            float depth = look.Depth, height = look.Height; bool ledges = !look.Plain; int storeys = Mathf.Max(1, Mathf.FloorToInt((height - .7f) / Storey)), entrance = -1; float widest = 0f;
            for (int i = 0; i < front.Count; i++) if (front[i].Length > widest) { widest = front[i].Length; entrance = i; }
            if (look.Plain || look.FirstStorey > 0 || front[entrance].Normal.y < .1f || widest < 1.9f || front.Count > 1 && widest < 3.6f && _random.NextDouble() < .5) entrance = -1;
            for (int i = 0; i < front.Count; i++)
            {
                var s = front[i]; Vector2 a = s.A + s.OutA * Setback, b = s.B + s.OutB * Setback;
                Prism(_walls, s, Setback, depth, 0f, height); Prism(_iron, s, depth * .08f + Setback, depth * .95f, height, height + .3f);
                Bar(V3(a, height), V3(b, height)); Bar(V3(a, .02f), V3(b, .02f));
                if (depth > 1f) Bar(V3(s.A + s.OutA * depth, height), V3(s.B + s.OutB * depth, height));
                Vector3 foot = V3((a + b) * .5f); var turn = Quaternion.LookRotation(V3(s.Normal)); float width = (b - a).magnitude;
                Windows((x, y, z) => foot + turn * new Vector3(x, y, z), turn, width, storeys, look.FirstStorey, i == entrance, !look.Plain, !look.Plain);
                // Only at the back: on a side wall the platforms would hang over the floor where people fight.
                if (!look.Plain && look.FirstStorey == 0 && storeys > 2 && width > 5.5f && s.Normal.y > .6f) FireEscape((x, y, z) => foot + turn * new Vector3(x, y, z), turn, width * .5f - 1.6f, storeys);
            }
            var first = front[0]; var last = front[front.Count - 1]; Side(first.A, first.OutA, first.A - first.B, look.FirstOpen, true); Side(last.B, last.OutB, last.B - last.A, look.LastOpen, look.LastLine || look.LastOpen);
            if (look.Roof && depth >= 3f) RoofPiece(front[front.Count / 2], depth, height + .3f);

            void Side(Vector2 at, Vector2 outward, Vector2 away, bool open, bool upright)
            {
                Vector2 near = at + outward * Setback, far = at + outward * depth; if (upright) Bar(V3(near), V3(near, height));
                if (depth <= 1f) return;
                Bar(V3(near, height), V3(far, height)); if (!open) return;
                Bar(V3(far), V3(far, height)); Bar(V3(near, .02f), V3(far, .02f));
                Vector2 normal = new Vector2(outward.y, -outward.x).normalized; if (Vector2.Dot(normal, away) < 0f) normal = -normal;
                Vector3 foot = V3((near + far) * .5f); var turn = Quaternion.LookRotation(V3(-normal));
                Windows((x, y, z) => foot + turn * new Vector3(x, y, z), turn, (far - near).magnitude, Mathf.Max(1, Mathf.FloorToInt((height - .7f) / Storey)), 0, false, ledges, false);
            }
        }

        private void RoofPiece(in Stretch s, float depth, float y)
        {
            Vector2 at = s.Middle + s.Normal * depth * .6f + (s.B - s.A).normalized * Range(-.2f, .2f) * s.Length; Vector3 foot = V3(at, y); var turn = Quaternion.LookRotation(V3(s.Normal));
            if (_random.NextDouble() < .45)
            {
                // Water tank on its legs.
                for (int i = 0; i < 4; i++) _edges.Block(foot + turn * new Vector3(i % 2 == 0 ? -.45f : .45f, .25f, i < 2 ? -.45f : .45f), new Vector3(.05f, .5f, .05f), turn);
                _walls.Loft(foot, turn, 10, (.45f, .75f), (1.15f, .72f)); _iron.Loft(foot, turn, 10, (1.15f, .8f), (1.45f, .05f)); _edges.Loft(foot, turn, 10, (.62f, .76f), (.67f, .76f)); _edges.Loft(foot, turn, 10, (1.12f, .81f), (1.17f, .81f));
                return;
            }
            var size = new Vector3(.8f, 1.1f, .6f); _walls.Block(foot + Vector3.up * size.y * .5f, size, turn);
            for (int a = -1; a <= 1; a += 2)
            {
                _edges.Block(foot + turn * new Vector3(0f, size.y, a * size.z * .5f), new Vector3(size.x + Line, Line, Line), turn); _edges.Block(foot + turn * new Vector3(a * size.x * .5f, size.y, 0f), new Vector3(Line, Line, size.z), turn);
                _iron.Loft(foot + turn * new Vector3(a * .2f, 0f, 0f), turn, 8, (size.y, .12f), (size.y + .3f, .1f));
            }
        }

        private void Windows(System.Func<float, float, float, Vector3> at, Quaternion turn, float width, int storeys, int firstStorey, bool entrance, bool ledges, bool shine)
        {
            // A short stretch of a curve still gets its column, a little narrower.
            float pane = Mathf.Min(WindowWidth, width - .4f); if (pane < .8f) return;
            int columns = Mathf.Max(1, Mathf.FloorToInt((width - .5f) / 2.05f)), door = entrance ? _random.Next(0, columns) : -1; float gap = width / columns;
            for (int storey = firstStorey; storey < storeys; storey++)
                for (int column = 0; column < columns; column++)
                {
                    float x = -width * .5f + gap * (column + .5f), y = 1.05f + storey * Storey, order = Range(0f, 1f);
                    if (storey == 0 && column == door) { Entrance(at, turn, x); continue; }
                    Vector3 Pane(float u, float v) => at(x + (u - .5f) * pane, y + v * WindowHeight, -.025f);
                    _windows.Quad(Pane(0, 0), Pane(0, 1), Pane(1, 1), Pane(1, 0), order);
                    if (ledges) _edges.Block(at(x, y - .08f, -.09f), new Vector3(pane + .25f, .05f, .18f), turn);
                    if (storey > 0 || !shine) continue;
                    // The same blinds on the wet floor, stretched away from the wall.
                    Vector3 Shine(float u, float v) => at(x + (u - .5f) * pane * (1f + v * .35f) + v * 1.1f, .012f, -.7f - v * 3.4f);
                    _light.Quad(Shine(0, 0), Shine(0, 1), Shine(1, 1), Shine(1, 0), order);
                }
        }

        /// <summary>Kerb with bollards along the wall. <paramref name="walked"/> keeps their distance from one stretch to the next.</summary>
        public void Kerb(in Stretch s, ref float walked)
        {
            Prism(_walls, s, 0f, KerbWidth, -.05f, KerbHeight); Bar(V3(s.A, KerbHeight), V3(s.B, KerbHeight), .04f);
            float length = s.Length; Vector2 along = (s.B - s.A) / Mathf.Max(length, .001f);
            for (; walked < length; walked += PostGap)
            {
                Vector3 at = V3(s.A + along * walked + s.Normal * KerbWidth * .5f);
                _iron.Loft(at, Quaternion.identity, 8, (.22f, .11f), (.62f, .09f), (.7f, .05f)); _edges.Loft(at, Quaternion.identity, 8, (.5f, .105f), (.56f, .105f));
            }
            walked -= length;
        }

        /// <summary>Vault over the rails beyond the wall, low because the camera looks over it. The mouth itself belongs to the tram.</summary>
        public void Tunnel(Vector2 mouth, Vector2 outward, float width, float height, float depth)
        {
            var across = V3(new Vector2(outward.y, -outward.x)); float half = width * .5f; Vector3 way = V3(outward);
            Vector2[] Section(float grow) => new[] { new Vector2(-half - grow, 0f), new Vector2(-half - grow, height * .76f + grow * .5f), new Vector2(-half * .55f - grow * .4f, height + grow), new Vector2(half * .55f + grow * .4f, height + grow), new Vector2(half + grow, height * .76f + grow * .5f), new Vector2(half + grow, 0f) };
            _walls.Sweep(V3(mouth + outward * .1f), across, V3(mouth + outward * depth), across, Section(0f));
            int ribs = Mathf.Max(2, Mathf.RoundToInt(depth / 2.2f));
            for (int i = 1; i <= ribs; i++) { Vector3 at = V3(mouth) + way * (depth * i / ribs - .1f); _edges.Sweep(at, across, at + way * .07f, across, Section(.035f)); }
            var crown = Section(0f);
            for (int i = 1; i <= 4; i += 3) Bar(V3(mouth + outward * .1f) + across * crown[i].x + Vector3.up * crown[i].y, V3(mouth + outward * depth) + across * crown[i].x + Vector3.up * crown[i].y, .04f);
        }

        /// <summary>The rails in the open between the mouth and a vault that starts further out, with a low wall on each side.</summary>
        public void Cutting(Vector2 mouth, Vector2 outward, float width, float length)
        {
            Vector2 across = new Vector2(outward.y, -outward.x), middle = mouth + outward * (length * .5f + .1f); var turn = Quaternion.LookRotation(V3(outward)); const float high = .7f, thick = .3f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 wall = across * side * (width - thick) * .5f, edge = across * side * width * .5f, rail = across * side * width * .3f;
                _walls.Block(V3(middle + wall, high * .5f), new Vector3(thick, high, length), turn);
                Bar(V3(mouth + outward * .1f + edge, high), V3(mouth + outward * length + edge, high), .04f); Bar(V3(mouth + outward * .1f + edge - across * side * thick, high), V3(mouth + outward * length + edge - across * side * thick, high), .04f);
                Bar(V3(mouth + outward * .1f + rail, .03f), V3(mouth + outward * length + rail, .03f), .07f);
            }
        }

        /// <summary>Two basins and a jet in the middle of a small island.</summary>
        public void Fountain(Vector3 centre, float radius, float height)
        {
            float s = height / 1.9f, basin = radius * .72f; var none = Quaternion.identity;
            _walls.Loft(centre, none, 16, (-.03f, basin + .12f), (.5f, basin)); Ring(basin + .01f, .5f); Ring(basin + .13f, .02f); Ring(basin - .28f, .5f);
            _iron.Loft(centre, none, 10, (.4f, .42f), (.62f, .24f), (1.2f * s, .2f)); _walls.Loft(centre, none, 16, (1.02f * s, .3f), (1.28f * s, basin * .5f), (1.36f * s, basin * .5f)); Ring(basin * .5f + .01f, 1.36f * s);
            _iron.Loft(centre, none, 8, (1.36f * s, .14f), (1.7f * s, .1f), (height, .2f)); Ring(.2f, height);
            // Threads of water from the upper basin to the lower one.
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * .25f + .2f; var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); var thread = new List<Vector3>();
                for (int k = 0; k <= 4; k++) { float t = k * .25f; thread.Add(centre + way * Mathf.Lerp(basin * .5f, basin * .72f, t) + Vector3.up * Mathf.Lerp(1.34f * s, .5f, t * t)); }
                _edges.Tube(thread, .022f, 4);
            }

            void Ring(float r, float y)
            {
                const int sides = 24; Vector3 P(int i) { float a = i * Mathf.PI * 2f / sides; return centre + new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r); }
                for (int i = 0; i < sides; i++) Bar(P(i), P(i + 1), .04f);
            }
        }
    }
}
