using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plan of a drawn noir map, read once from the finished colliders: where every room and passage is, where the buildings already stand
/// and how tall one may be before the game camera loses floor behind it. Only for the art; it never changes what it reads.
/// </summary>
[DisallowMultipleComponent]
public sealed class NoirCityMap : MonoBehaviour
{
    // The camera of the game: 16 m up and 16 m back, looking down at 45 degrees with a field of view of 40.
    private const float Eye = 16f, HalfScreen = .67f, Ahead = 19f, Behind = 9f, Cell = .5f, HeightStep = .5f, ViewerStep = 3.5f;

    private byte[] _region = System.Array.Empty<byte>(); // 0 = no floor; rooms first, then passages
    private bool[] _taken = System.Array.Empty<bool>(), _built = System.Array.Empty<bool>();
    private float[] _far = System.Array.Empty<float>(), _fromBuilt; // metres to the nearest floor and building
    private int _wide, _deep, _rooms;
    private Vector2 _min;
    private readonly List<(Vector2 at, int region)> _viewers = new List<(Vector2, int)>();

    /// <summary>One passage, decided before the rooms are drawn, so its gates and its neighbours agree with it.</summary>
    public sealed class Way
    {
        public Vector2 Middle, Along; public float Length; public bool Crossing;
        /// <summary>To which side the car of each gate drives off, at the beginning and at the end; 1 is the right of <see cref="Along"/>.</summary>
        public int[] Exits = { 1, 1 };
    }
    public readonly List<Way> Ways = new List<Way>();
    /// <summary>Contours of the rooms in the world, for the lines painted on the street around them.</summary>
    public readonly List<Vector2[]> Contours = new List<Vector2[]>();
    /// <summary>The ones of <see cref="Contours"/> that have a roof: no rain in them, and a pavement of their own around.</summary>
    public readonly List<Vector2[]> Indoor = new List<Vector2[]>();
    public readonly List<Renderer> Rains = new List<Renderer>();
    /// <summary>Metres from a house to its kerb.</summary>
    public const float HousePavement = 2.4f;
    private float[] _indoor;
    public Rect Area => new Rect(_min, new Vector2(_wide, _deep) * Cell);

    private void Start() => NoirRunArt.DressStreet(this); // every room already stands

    /// <summary>The plan of the map that holds <paramref name="inside"/>. Without a map around it, an empty one: nothing is in the way.</summary>
    public static NoirCityMap Of(Transform inside)
    {
        int ground = LayerMask.NameToLayer("Ground"); Transform top = inside;
        for (var t = inside; t; t = t.parent)
        {
            if (t.TryGetComponent(out NoirCityMap known)) return known;
            top = t; if (System.Array.Exists(t.GetComponentsInChildren<MeshCollider>(true), c => c.gameObject.layer == ground)) break;
        }
        var map = top.gameObject.AddComponent<NoirCityMap>(); map.Read(ground); return map;
    }

    private void Read(int ground)
    {
        var floors = new List<Vector2[]>(); var regions = new List<int>(); Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity; int count = 0;
        void Add(int region, params Vector2[] corners) { floors.Add(corners); regions.Add(region); foreach (var p in corners) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); } }
        foreach (var floor in GetComponentsInChildren<MeshCollider>(true))
        {
            if (floor.gameObject.layer != ground || !floor.sharedMesh) continue;
            var points = System.Array.ConvertAll(floor.sharedMesh.vertices, p => Flat(floor.transform.TransformPoint(p))); var triangles = floor.sharedMesh.triangles; count++;
            for (int i = 0; i < triangles.Length; i += 3) Add(count, points[triangles[i]], points[triangles[i + 1]], points[triangles[i + 2]]);
        }
        _rooms = count;
        foreach (var deck in GetComponentsInChildren<BoxCollider>(true))
        {
            if (deck.gameObject.layer != ground) continue;
            Vector2 P(float x, float z) => Flat(deck.transform.TransformPoint(deck.center + new Vector3(x * deck.size.x, 0f, z * deck.size.z) * .5f)); count++;
            Add(count, P(-1, -1), P(-1, 1), P(1, 1), P(1, -1));
        }
        if (count == 0) return;
        const float around = 24f; _min = min - Vector2.one * around; _wide = Mathf.CeilToInt((max.x - min.x + around * 2f) / Cell); _deep = Mathf.CeilToInt((max.y - min.y + around * 2f) / Cell);
        _region = new byte[_wide * _deep]; _taken = new bool[_wide * _deep]; _built = new bool[_wide * _deep];
        for (int i = 0; i < floors.Count; i++) { byte region = (byte)regions[i]; Fill(floors[i], cell => { if (_region[cell] == 0) _region[cell] = region; }); }
        _far = Distances(cell => _region[cell] != 0);
        int step = Mathf.RoundToInt(ViewerStep / Cell);
        for (int z = 0; z < _deep; z += step) for (int x = 0; x < _wide; x += step)
        { var at = _min + new Vector2(x + .5f, z + .5f) * Cell; if (OnFloor(at)) _viewers.Add((at, _region[x + z * _wide])); }
    }

    private static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

    /// <summary>Every cell whose middle is inside a convex contour.</summary>
    private void Fill(Vector2[] contour, System.Action<int> put)
    {
        Vector2 min = contour[0], max = min; foreach (var p in contour) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        int x0 = Mathf.Max(0, Mathf.FloorToInt((min.x - _min.x) / Cell)), x1 = Mathf.Min(_wide - 1, Mathf.CeilToInt((max.x - _min.x) / Cell)), z0 = Mathf.Max(0, Mathf.FloorToInt((min.y - _min.y) / Cell)), z1 = Mathf.Min(_deep - 1, Mathf.CeilToInt((max.y - _min.y) / Cell));
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
        {
            Vector2 at = _min + new Vector2(x + .5f, z + .5f) * Cell; bool left = false, right = false;
            for (int i = 0, j = contour.Length - 1; i < contour.Length; j = i++)
            { float side = (contour[i].x - contour[j].x) * (at.y - contour[j].y) - (contour[i].y - contour[j].y) * (at.x - contour[j].x); left |= side > 0f; right |= side < 0f; }
            if (!left || !right) put(x + z * _wide);
        }
    }

    /// <summary>Metres from the middle of each cell to the edge of the nearest marked one. Two sweeps that hand on the nearest cell.</summary>
    private float[] Distances(System.Func<int, bool> marked)
    {
        int count = _wide * _deep; var source = new int[count]; var square = new int[count];
        for (int i = 0; i < count; i++) { bool on = marked(i); source[i] = on ? i : -1; square[i] = on ? 0 : int.MaxValue; }
        void Ask(int cell, int x, int z, int other)
        {
            int from = source[other]; if (from < 0) return;
            int dx = x - from % _wide, dz = z - from / _wide, d = dx * dx + dz * dz; if (d < square[cell]) { square[cell] = d; source[cell] = from; }
        }
        for (int z = 1; z < _deep; z++)
        {
            int row = z * _wide; for (int x = 1; x < _wide - 1; x++) { int c = row + x; Ask(c, x, z, c - 1); Ask(c, x, z, c - _wide); Ask(c, x, z, c - _wide - 1); Ask(c, x, z, c - _wide + 1); }
            for (int x = _wide - 2; x >= 0; x--) Ask(row + x, x, z, row + x + 1);
        }
        for (int z = _deep - 2; z >= 0; z--)
        {
            int row = z * _wide; for (int x = _wide - 2; x > 0; x--) { int c = row + x; Ask(c, x, z, c + 1); Ask(c, x, z, c + _wide); Ask(c, x, z, c + _wide - 1); Ask(c, x, z, c + _wide + 1); }
            for (int x = 1; x < _wide; x++) Ask(row + x, x, z, row + x - 1);
        }
        var result = new float[count]; for (int i = 0; i < count; i++) result[i] = square[i] == int.MaxValue ? 99f : Mathf.Max(0f, Mathf.Sqrt(square[i]) * Cell - Cell * .5f); return result;
    }

    /// <summary>Metres to the wall of the nearest house, positive inside it; -99 far away. Null without houses.</summary>
    private float[] Houses()
    {
        if (_indoor != null || Indoor.Count == 0 || _wide == 0) return _indoor;
        _indoor = new float[_wide * _deep]; for (int i = 0; i < _indoor.Length; i++) _indoor[i] = -99f;
        const float reach = HousePavement + 3.5f;
        foreach (var house in Indoor)
        {
            Vector2 min = house[0], max = min; foreach (var p in house) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            int x0 = Mathf.Max(0, Mathf.FloorToInt((min.x - reach - _min.x) / Cell)), x1 = Mathf.Min(_wide - 1, Mathf.CeilToInt((max.x + reach - _min.x) / Cell)), z0 = Mathf.Max(0, Mathf.FloorToInt((min.y - reach - _min.y) / Cell)), z1 = Mathf.Min(_deep - 1, Mathf.CeilToInt((max.y + reach - _min.y) / Cell));
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
            {
                Vector2 at = _min + new Vector2(x + .5f, z + .5f) * Cell; bool inside = false; float near = float.MaxValue;
                for (int i = 0, j = house.Length - 1; i < house.Length; j = i++)
                {
                    Vector2 a = house[j], b = house[i], along = b - a, off = at - a; if (a.y > at.y != b.y > at.y && at.x < a.x + along.x * (at.y - a.y) / along.y) inside = !inside;
                    near = Mathf.Min(near, (off - along * Mathf.Clamp01(Vector2.Dot(off, along) / Mathf.Max(along.sqrMagnitude, 1e-6f))).sqrMagnitude);
                }
                int cell = z * _wide + x; near = Mathf.Sqrt(near); _indoor[cell] = Mathf.Max(_indoor[cell], inside ? near : -near);
            }
        }
        return _indoor;
    }

    /// <summary>Plan of the houses for the rain: .5 on the wall line, 1 three metres inside. Null without houses. The caller owns it.</summary>
    public Texture2D HousePlan()
    {
        var houses = Houses(); if (houses == null) return null;
        var pixels = new byte[houses.Length]; for (int i = 0; i < pixels.Length; i++) pixels[i] = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(.5f + houses[i] / 6f));
        var plan = new Texture2D(_wide, _deep, TextureFormat.R8, false, true) { name = "Casas da cidade", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; plan.SetPixelData(pixels, 0); plan.Apply(false, true); return plan;
    }

    /// <summary>Metres to the nearest floor, to about a quarter of a metre; far away outside the plan.</summary>
    public float ToFloor(Vector2 p) { int cell = CellAt(p); return cell < 0 || _far.Length == 0 ? 99f : _far[cell]; }

    /// <summary>
    /// Metres to the edge of the pavement across the street, positive on it: past <paramref name="street"/> from every floor, or within
    /// <paramref name="around"/> of a building. Softened, so slanted walls give straight kerbs.
    /// </summary>
    public float[] Pavement(float street, float around, out int wide, out int deep)
    {
        wide = _wide; deep = _deep; if (_far.Length == 0) return null;
        var built = _fromBuilt = Distances(cell => _built[cell]); var value = new float[_far.Length]; for (int i = 0; i < value.Length; i++) value[i] = Mathf.Max(Mathf.Min(_far[i], street + 3f) - street, around - Mathf.Min(built[i], around + 3f));
        var houses = Houses(); if (houses != null) for (int i = 0; i < value.Length; i++) value[i] = Mathf.Max(value[i], Mathf.Min(3f, HousePavement + houses[i]));
        var next = new float[value.Length];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int z = 0; z < _deep; z++) for (int x = 0; x < _wide; x++) { int c = z * _wide + x; next[c] = (value[x > 0 ? c - 1 : c] + value[c] * 2f + value[x < _wide - 1 ? c + 1 : c]) * .25f; }
            for (int z = 0; z < _deep; z++) for (int x = 0; x < _wide; x++) { int c = z * _wide + x; value[c] = (next[z > 0 ? c - _wide : c] + next[c] * 2f + next[z < _deep - 1 ? c + _wide : c]) * .25f; }
        }
        return value;
    }
    /// <summary>Metres to the nearest building, once <see cref="Pavement"/> was asked.</summary>
    public float ToBuilding(Vector2 p) { int cell = CellAt(p); return cell < 0 || _fromBuilt == null ? 99f : _fromBuilt[cell]; }
    public bool IsTaken(Vector2 p) { int cell = CellAt(p); return cell >= 0 && _taken[cell]; }

    private int CellAt(Vector2 p)
    { int x = Mathf.FloorToInt((p.x - _min.x) / Cell), z = Mathf.FloorToInt((p.y - _min.y) / Cell); return x < 0 || z < 0 || x >= _wide || z >= _deep ? -1 : x + z * _wide; }
    private int Region(Vector2 p) { int cell = CellAt(p); return cell < 0 ? 0 : _region[cell]; }

    /// <summary>Floor with floor all around: the row of cells along a wall does not count, so the wall itself hides nothing.</summary>
    private bool OnFloor(Vector2 p)
    {
        int cell = CellAt(p); if (cell < 0 || _region[cell] == 0) return false;
        int x = cell % _wide, z = cell / _wide; return x > 0 && z > 0 && x < _wide - 1 && z < _deep - 1 && _region[cell - 1] != 0 && _region[cell + 1] != 0 && _region[cell - _wide] != 0 && _region[cell + _wide] != 0;
    }

    /// <summary>No floor and no other building on this ground plan, whose first and last corners are the front. <paramref name="away"/>: metres to keep from every floor.</summary>
    public bool IsFree(Vector2 frontA, Vector2 frontB, Vector2 backB, Vector2 backA, float away = 0f)
    {
        float depth = (backA - frontA).magnitude, length = Mathf.Max((frontB - frontA).magnitude, (backB - backA).magnitude); int across = Mathf.Max(2, Mathf.CeilToInt(length / Cell)), into = Mathf.Max(1, Mathf.CeilToInt(depth / Cell));
        for (int j = 1; j <= into; j++) for (int i = 0; i <= across; i++)
        {
            // Neighbours share their side line, so the last cell beside it is not asked.
            float u = Mathf.Lerp(Mathf.Min(.45f, .7f / length), 1f - Mathf.Min(.45f, .7f / length), i / (float)across), v = j / (float)into; var p = Vector2.Lerp(Vector2.Lerp(frontA, frontB, u), Vector2.Lerp(backA, backB, u), v);
            int cell = CellAt(p); if (cell >= 0 && (_taken[cell] || _region[cell] != 0)) return false;
            if (away <= 0f || i % 3 != 0 || j % 3 != 0) continue;
            for (int k = 0; k < 8; k++) { float a = k * Mathf.PI * .25f; if (Region(p + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * away) != 0) return false; }
        }
        return true;
    }

    /// <summary>No floor in the next <paramref name="ahead"/> metres up the screen, nor a little to the sides of it: whoever stands there would have this roof at his feet.</summary>
    public bool IsBehindAll(IReadOnlyList<Vector2> points, float ahead)
    { foreach (var p in points) for (float z = 1f; z <= ahead; z += 1f) for (int side = -1; side <= 1; side++) if (Region(p + new Vector2(side * 5f, z)) != 0) return false; return true; }

    /// <summary>Nothing else stands here. <paramref name="building"/>: with a pavement around it.</summary>
    public void Take(Vector2 a, Vector2 b, Vector2 c, Vector2 d, bool building = false) { if (_wide > 0) Fill(new[] { a, b, c, d }, cell => { _taken[cell] = true; if (building) _built[cell] = true; }); }

    /// <summary>
    /// Tallest solid over these points that hides no floor of the place where Dante is, wherever he stands, up to <paramref name="limit"/>.
    /// <paramref name="onlyRooms"/>: whoever walks in a passage does not count.
    /// </summary>
    public float TallestOver(IReadOnlyList<Vector2> points, float limit, bool onlyRooms = false)
    {
        float allowed = limit;
        foreach (var (viewer, region) in _viewers)
        {
            if (onlyRooms && region > _rooms || (viewer - points[0]).sqrMagnitude > 1100f) continue;
            for (int i = 0; i < points.Count; i++)
            {
                float wayX = points[i].x - viewer.x, wayZ = points[i].y - viewer.y + Eye; if (wayZ <= 0f) continue; // behind the camera
                for (float y = HeightStep; y <= allowed; y += HeightStep)
                {
                    // Where the ray over the top of the point meets the ground.
                    float reach = Eye / (Eye - y), x = wayX * reach, z = wayZ * reach; // from under the camera
                    if (z > Eye + Ahead) break;
                    if (z < Eye - Behind || Mathf.Abs(x) > (z + Eye) * .70710678f * HalfScreen) continue;
                    var ground = new Vector2(viewer.x + x, viewer.y - Eye + z);
                    if (Region(ground) != region || !OnFloor(ground)) continue;
                    allowed = y - HeightStep; break;
                }
            }
            if (allowed <= 0f) return 0f;
        }
        return allowed;
    }
}
