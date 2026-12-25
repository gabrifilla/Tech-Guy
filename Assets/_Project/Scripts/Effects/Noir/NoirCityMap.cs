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
    private bool[] _taken = System.Array.Empty<bool>();
    private int _wide, _deep, _rooms;
    private Vector2 _min;
    private readonly List<(Vector2 at, int region)> _viewers = new List<(Vector2, int)>();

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
        _region = new byte[_wide * _deep]; _taken = new bool[_wide * _deep];
        for (int i = 0; i < floors.Count; i++) { byte region = (byte)regions[i]; Fill(floors[i], cell => { if (_region[cell] == 0) _region[cell] = region; }); }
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

    public void Take(Vector2 a, Vector2 b, Vector2 c, Vector2 d) { if (_wide > 0) Fill(new[] { a, b, c, d }, cell => _taken[cell] = true); }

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
