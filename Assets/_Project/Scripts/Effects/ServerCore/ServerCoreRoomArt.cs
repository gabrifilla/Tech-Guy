using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dresses the generated rooms of a run in the "Núcleo do Servidor" language. It only reads the finished geometry (after the
/// navigation bake), hides the old renderers without disabling them and never creates a collider. Built once per run, when the
/// environment first reports its session: only then are the shop and the serene room known.
/// </summary>
public sealed partial class ServerCoreRoomArt : MonoBehaviour
{
    private const ulong Stream = 0x5EC0_4E00_A47E_0001UL;
    /// <summary>The scenery meshes live here so the rim light can skip them and only outline characters.</summary>
    private const int SceneryLayer = 2; // Ignore Raycast
    private const float VisibleDistance = 62f, LitDistance = 17f;

    private sealed class Room
    {
        public ManualNodeDefinition Node;
        public RoomShape Shape;
        public Transform Arena, Art;
        /// <summary>The floor in world coordinates.</summary>
        public Area Floor;
        public Rect Bounds => Floor.Bounds;
        public Vector3 Centre => Node.Center;
        public ServerCoreLandmark Landmark;
        public Vector3 LandmarkPoint; public float LandmarkScale; public bool HasLandmark;
        public float Corruption;
        public readonly List<Light> Lights = new List<Light>();
        /// <summary>Floors near enough to matter when something is placed around this room, its own included.</summary>
        public List<Area> Near;
    }

    /// <summary>A walkable polygon with holes, in world coordinates (x and z).</summary>
    private sealed class Area
    {
        private readonly Vector2[][] _loops; public readonly Rect Bounds;
        public Area(params Vector2[][] loops)
        {
            _loops = loops; Vector2 min = loops[0][0], max = min;
            foreach (var p in loops[0]) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            Bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        public bool Contains(float x, float z)
        {
            if (x < Bounds.xMin || x > Bounds.xMax || z < Bounds.yMin || z > Bounds.yMax) return false;
            bool inside = false;
            foreach (var loop in _loops)
                for (int i = 0, j = loop.Length - 1; i < loop.Length; j = i++)
                    if (loop[i].y > z != loop[j].y > z && x < (loop[j].x - loop[i].x) * (z - loop[i].y) / (loop[j].y - loop[i].y) + loop[i].x) inside = !inside;
            return inside;
        }

        /// <summary>Nearest point of the edge.</summary>
        public Vector2 Edge(float x, float z)
        {
            var p = new Vector2(x, z); Vector2 best = p; float distance = float.PositiveInfinity;
            foreach (var loop in _loops)
                for (int i = 0, j = loop.Length - 1; i < loop.Length; j = i++)
                {
                    Vector2 a = loop[j], along = loop[i] - a; var q = a + along * Mathf.Clamp01(Vector2.Dot(p - a, along) / Mathf.Max(along.sqrMagnitude, 1e-6f));
                    float d = (q - p).sqrMagnitude; if (d < distance) { distance = d; best = q; }
                }
            return best;
        }

        /// <summary>Zero on the floor.</summary>
        public float Distance(float x, float z) => Contains(x, z) ? 0f : (Edge(x, z) - new Vector2(x, z)).magnitude;
    }

    private sealed class Chunk { public GameObject Root; public Rect Area; public List<Light> Lights; }

    private readonly List<Room> _rooms = new List<Room>();
    private readonly List<Chunk> _chunks = new List<Chunk>();
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private ManualStageEnvironment _environment;
    private ServerCoreStyle _style;
    private ServerCoreKit _kit;
    private Transform _viewer;
    private int _tick;

    public ServerCoreStyle Style => _style;
    public bool IsBuilt { get; private set; }
    public double LastBuildMilliseconds { get; private set; }
    public int VertexCount { get; private set; }
    /// <summary>Visual root of a room: parent for hazards placed later. It is switched off far from the camera.</summary>
    public Transform RoomRoot(int nodeId) => _rooms.Find(r => r.Node.Id == nodeId)?.Art;
    public ServerCoreLandmark? LandmarkOf(int nodeId) => _rooms.Find(r => r.Node.Id == nodeId && r.HasLandmark)?.Landmark;
    /// <summary>New kit with this run's materials, for pieces added after the build. Meshes are released with the run.</summary>
    public ServerCoreKit CreateKit(int seed) => new ServerCoreKit(_style.Materials, new System.Random(seed), true, Keep) { Layer = SceneryLayer };

    public static ServerCoreRoomArt Create(ManualStageEnvironment environment, ServerCoreStyle style)
    {
        if (!style) return null;
        if (!style.IsComplete) { Debug.LogWarning("Room style has missing materials; the rooms keep the old look.", style); return null; }
        var art = new GameObject("Arte do Núcleo do Servidor").AddComponent<ServerCoreRoomArt>();
        art.transform.SetParent(environment.GeometryRoot.transform, false);
        art._environment = environment; art._style = style;
        return art;
    }

    /// <summary>Builds everything the first time; later calls do nothing.</summary>
    public void Dress(ManualRouteSnapshot route)
    {
        if (IsBuilt || route == null) return;
        foreach (var node in route.Nodes) if (_environment.NodeShape(node.Id) == null) return; // only drawn rooms have a contour to follow
        var timer = System.Diagnostics.Stopwatch.StartNew();
        IsBuilt = true;
        ulong seed = SeedDerivation.SplitMix64((route.RewardSeed ?? 0UL) ^ Stream);
        _kit = new ServerCoreKit(_style.Materials, new System.Random(unchecked((int)seed)), true, Keep) { Layer = SceneryLayer };
        HideOldRenderers();
        ReadFootprints(route);
        PlanLandmarks(route, new System.Random(unchecked((int)(seed >> 32))));
        foreach (var room in _rooms)
        {
            room.Art = NewRoot("Arte — " + room.Node.Label);
            BuildFloor(room); BuildLimits(room); BuildWells(room); BuildLooseBlocks(room); BuildSolids(room);
            _kit.Flush(room.Art); QuietShadows(room.Art);
            if (room.HasLandmark) BuildLandmark(room);
            BuildLights(room);
            _chunks.Add(new Chunk { Root = room.Art.gameObject, Area = room.Bounds, Lights = room.Lights });
        }
        BuildBridges();
        BuildVoid();
        BuildAtmosphere();
        timer.Stop(); LastBuildMilliseconds = timer.Elapsed.TotalMilliseconds;
        Cull();
    }

    private Mesh Keep(Mesh mesh) { VertexCount += mesh.vertexCount; mesh.UploadMeshData(true); _meshes.Add(mesh); return mesh; }

    private Transform NewRoot(string label) { var root = new GameObject(label).transform; root.SetParent(transform, false); return root; }

    private void HideOldRenderers()
    {
        foreach (var renderer in _environment.GeometryRoot.GetComponentsInChildren<Renderer>(true))
            if (!renderer.transform.IsChildOf(transform)) renderer.forceRenderingOff = true;
    }

    /// <summary>The floor itself is flat and lit: only what stands on it needs to cast a shadow.</summary>
    private void QuietShadows(Transform root)
    {
        var m = _style.Materials;
        foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
        {
            var material = renderer.sharedMaterial;
            if (material == m.FloorA || material == m.FloorB || material == m.FloorC || material == m.FloorFight || material == m.Cyan || material == m.CyanDim || material == m.Magenta || material == m.CoreInner)
                renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    // ---------------------------------------------------------------- footprints
    private void ReadFootprints(ManualRouteSnapshot route)
    {
        foreach (var node in route.Nodes.OrderBy(n => n.Center.z).ThenBy(n => n.Id))
        {
            var room = new Room { Node = node, Shape = _environment.NodeShape(node.Id), Arena = _environment.Node(node.Id).Arena };
            room.Floor = new Area(new[] { room.Shape.Outline }.Concat(room.Shape.Holes).Select(loop => loop.Select(p => p + Flat(node.Center)).ToArray()).ToArray());
            room.Corruption = node.Kind == ManualNodeKind.Boss ? .32f : node.Kind == ManualNodeKind.Elite ? .14f : node.IsShop ? .1f : .03f;
            _rooms.Add(room);
        }
        var bridges = _environment.Corridors.Select(corridor =>
        {
            Vector2 from = Flat(corridor.From), to = Flat(corridor.To), side = Flat(Vector3.Cross(Vector3.up, corridor.Direction)) * corridor.Width * .5f;
            return new Area(new[] { from - side, from + side, to + side, to - side });
        }).ToList();
        foreach (var room in _rooms)
        {
            var reach = Expand(room.Bounds, 26f);
            room.Near = _rooms.Select(r => r.Floor).Concat(bridges).Where(area => area.Bounds.Overlaps(reach)).ToList();
        }
    }

    private static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
    private static Vector3 Ground(Vector2 p) => new Vector3(p.x, 0f, p.y);
    private static Rect Union(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
    private static Rect Expand(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + by * 2, r.height + by * 2);

    private static bool Inside(List<Area> areas, float x, float z)
    { foreach (var area in areas) if (area.Contains(x, z)) return true; return false; }

    private static float Distance(Rect r, float x, float z)
    { float dx = Mathf.Max(r.xMin - x, 0, x - r.xMax), dz = Mathf.Max(r.yMin - z, 0, z - r.yMax); return Mathf.Sqrt(dx * dx + dz * dz); }

    private static float Distance(List<Area> areas, float x, float z)
    {
        float best = float.PositiveInfinity;
        foreach (var area in areas) if (Distance(area.Bounds, x, z) < best) best = Mathf.Min(best, area.Distance(x, z));
        return best;
    }

    // ---------------------------------------------------------------- landmarks
    private void PlanLandmarks(ManualRouteSnapshot route, System.Random random)
    {
        var bag = new List<ServerCoreLandmark>(); var planned = new HashSet<Room>();
        foreach (var room in _rooms)
        {
            var node = room.Node;
            if (node.Id == route.StartNode) room.Landmark = ServerCoreLandmark.Gateway;
            else if (node.Kind == ManualNodeKind.Boss) room.Landmark = ServerCoreLandmark.CorruptedCore;
            else if (node.IsShop) room.Landmark = ServerCoreLandmark.ShopFront;
            else if (node.IsSerene) room.Landmark = ServerCoreLandmark.DataFall;
            else
            {
                if (bag.Count == 0) bag.AddRange(ServerCoreLandmarks.Drawn);
                // Not the one of a room next door, when the bag still has another.
                var near = route.Connections.Where(c => c.From == node.Id || c.To == node.Id).Select(c => _rooms.Find(r => r.Node.Id == (c.From == node.Id ? c.To : c.From))).Where(r => planned.Contains(r)).Select(r => r.Landmark).ToList();
                var free = bag.Where(kind => !near.Contains(kind)).ToList(); if (free.Count == 0) free = bag;
                room.Landmark = free[random.Next(free.Count)]; bag.Remove(room.Landmark);
            }
            planned.Add(room);
            if (room.Landmark == ServerCoreLandmark.CorruptionBreach) room.Corruption = Mathf.Max(room.Corruption, .16f);
            room.HasLandmark = PlaceLandmark(room, node.Kind == ManualNodeKind.Boss ? 1.45f : 1f);
        }
    }

    /// <summary>Nearest free spot beside or behind the room, seen from its middle, that hides no floor and touches no neighbour.</summary>
    private bool PlaceLandmark(Room room, float wanted)
    {
        Vector2 middle = room.Bounds.center; float w = room.Bounds.width, h = room.Bounds.height;
        // Where the player usually is; the landmark should be on screen from as many of these as possible.
        var viewers = new[] { middle, middle + new Vector2(-w * .22f, 0), middle + new Vector2(w * .22f, 0), middle + new Vector2(0, h * .22f), middle + new Vector2(-w * .22f, h * .2f), middle + new Vector2(w * .22f, h * .2f) };
        foreach (float scale in new[] { wanted, wanted * .82f, wanted * .66f })
        {
            float radius = 2.9f * scale, best = float.PositiveInfinity;
            var area = Expand(room.Bounds, 9f);
            for (float x = area.xMin; x <= area.xMax; x += 1f)
                for (float z = middle.y - 3f; z <= area.yMax; z += 1f)
                {
                    float score = (new Vector2(x, z) - middle).magnitude * .05f; float low = z > room.Bounds.yMax ? -1.2f : .6f;
                    foreach (var viewer in viewers) score += (OnScreen(viewer, x, low * scale, z) ? 0 : 1) + (OnScreen(viewer, x, (low + 2.6f) * scale, z) ? 0 : 1);
                    if (score >= best || Distance(room.Near, x, z) < radius + .4f || HidesFloor(room, x, z, radius, 5f * scale)) continue;
                    best = score; room.LandmarkPoint = new Vector3(x, 0, z);
                }
            if (float.IsPositiveInfinity(best)) continue;
            room.LandmarkScale = scale; return true;
        }
        return false;
    }

    /// <summary>Would the gameplay camera (16 m up, 16 m back, 40 degrees) following <paramref name="viewer"/> see this point?</summary>
    private static bool OnScreen(Vector2 viewer, float x, float y, float z)
    {
        const float half = .70710678f, tangent = .364f, aspect = 1.6f, margin = .94f;
        float dy = y - 16f, dz = z - viewer.y + 16f, depth = (dz - dy) * half, up = (dy + dz) * half;
        return depth > 1f && Mathf.Abs(up) < depth * tangent * margin && Mathf.Abs(x - viewer.x) < depth * tangent * aspect * margin;
    }

    private static bool HidesFloor(Room room, float x, float z, float radius, float height)
    {
        for (float dz = radius; dz <= height + radius; dz += 1f)
            for (float dx = -radius; dx <= radius; dx += radius) if (Inside(room.Near, x + dx, z + dz)) return true;
        return false;
    }

    private void BuildLandmark(Room room)
    {
        var root = new GameObject("Marco — " + room.Landmark).transform; root.SetParent(room.Art, false);
        // Behind the back wall the camera only sees what is low: there the piece rises out of the void.
        root.position = room.LandmarkPoint + Vector3.down * (room.LandmarkPoint.z > room.Bounds.yMax ? 2.7f * room.LandmarkScale : .7f); root.localScale = Vector3.one * room.LandmarkScale;
        // Faces the fight a little, so side pieces are not seen edge-on.
        float side = room.LandmarkPoint.x - room.Bounds.center.x; root.rotation = Quaternion.Euler(0, Mathf.Clamp(side * 2.2f, -32, 32), 0);
        ServerCoreLandmarks.Build(room.Landmark, _kit, root);
        // Cables tie it to the edge of the floor.
        var m = _style.Materials; Vector3 to = room.LandmarkPoint, from = Ground(room.Floor.Edge(to.x, to.z)); Vector3 along = to - from; along.y = 0;
        if (along.sqrMagnitude > .1f)
        {
            Vector3 across = Vector3.Cross(Vector3.up, along.normalized);
            for (int i = -1; i <= 1; i++)
            {
                Vector3 a = from + along.normalized * .3f + across * i * .9f + Vector3.up * -.1f, b = to + across * i * .7f - along.normalized * 1.6f * room.LandmarkScale + Vector3.down * .7f;
                _kit.Tube(i == 0 && room.Landmark == ServerCoreLandmark.CorruptionBreach ? m.MagentaDark : m.Cable, .12f, a, a + along * .25f + Vector3.down * 1.3f, b - along * .2f + Vector3.down * 1.4f, b);
            }
            _kit.Flush(room.Art, false); // drawn in world coordinates, so not under the landmark's own transform
        }
    }

    // ---------------------------------------------------------------- light and atmosphere
    private void BuildLights(Room room)
    {
        var color = ServerCoreLandmarks.LightColor(room.Landmark);
        if (room.HasLandmark)
        {
            Vector3 toRoom = Ground(room.Floor.Edge(room.LandmarkPoint.x, room.LandmarkPoint.z)) - room.LandmarkPoint;
            room.Lights.Add(ServerCoreKit.PointLight(room.Art, "Luz do marco", room.LandmarkPoint + toRoom * .75f + Vector3.up * 3f, color, room.Node.Kind == ManualNodeKind.Boss ? 30f : 18f, 14f * room.LandmarkScale));
        }
        bool calm = room.Node.Kind == ManualNodeKind.Repair || room.Landmark == ServerCoreLandmark.Gateway;
        if (calm) room.Lights.Add(ServerCoreKit.PointLight(room.Art, "Luz da sala", room.Centre + Vector3.up * 5f, color, 26f, 14f));
        foreach (var light in room.Lights) light.enabled = false;
    }

    private RenderState _before; private bool _applied;
    private readonly List<(Light light, bool enabled)> _sceneLights = new List<(Light, bool)>();

    private void BuildAtmosphere()
    {
        var root = NewRoot("Atmosfera"); Instantiate(_style.Atmosphere, root); // the global volume leaves with the run
        Directional(root, "Luz principal", _style.KeyAngles, _style.KeyColor, _style.KeyIntensity, _style.KeyShadow);
        Directional(root, "Luz de recorte", _style.RimAngles, _style.RimColor, _style.RimIntensity, 0f).cullingMask = ~(1 << SceneryLayer);
        foreach (var go in gameObject.scene.GetRootGameObjects())
            foreach (var light in go.GetComponentsInChildren<Light>(true))
                if (light.type == LightType.Directional && !light.transform.IsChildOf(transform)) _sceneLights.Add((light, light.enabled));
        ApplyAtmosphere();
    }

    private static Light Directional(Transform root, string label, Vector3 angles, Color color, float intensity, float shadow)
    {
        var light = new GameObject(label).AddComponent<Light>(); light.transform.SetParent(root, false); light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(angles); light.color = color; light.intensity = intensity;
        light.shadows = shadow > 0 ? LightShadows.Soft : LightShadows.None; light.shadowStrength = shadow;
        return light;
    }

    private void OnEnable() { if (IsBuilt) ApplyAtmosphere(); }
    private void OnDisable() => RestoreAtmosphere();

    private void ApplyAtmosphere()
    {
        if (_applied) return;
        _applied = true; _before = RenderState.Read();
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = _style.Sky; RenderSettings.ambientEquatorColor = _style.Equator; RenderSettings.ambientGroundColor = _style.Ground;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = _style.Fog;
        RenderSettings.fogStartDistance = _style.FogRange.x; RenderSettings.fogEndDistance = _style.FogRange.y;
        foreach (var (light, _) in _sceneLights) if (light) light.enabled = false;
    }

    private void RestoreAtmosphere()
    {
        if (!_applied) return;
        _applied = false;
        foreach (var (light, enabled) in _sceneLights) if (light) light.enabled = enabled;
        // RenderSettings belong to the active scene: once another scene took over they are not ours to touch.
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene() == gameObject.scene) _before.Write();
    }

    private struct RenderState
    {
        private AmbientMode _mode; private Color _sky, _equator, _ground, _fogColor; private bool _fog; private FogMode _fogMode; private float _start, _end;
        public static RenderState Read() => new RenderState
        {
            _mode = RenderSettings.ambientMode, _sky = RenderSettings.ambientSkyColor, _equator = RenderSettings.ambientEquatorColor, _ground = RenderSettings.ambientGroundColor,
            _fog = RenderSettings.fog, _fogMode = RenderSettings.fogMode, _fogColor = RenderSettings.fogColor, _start = RenderSettings.fogStartDistance, _end = RenderSettings.fogEndDistance
        };
        public void Write()
        {
            RenderSettings.ambientMode = _mode; RenderSettings.ambientSkyColor = _sky; RenderSettings.ambientEquatorColor = _equator; RenderSettings.ambientGroundColor = _ground;
            RenderSettings.fog = _fog; RenderSettings.fogMode = _fogMode; RenderSettings.fogColor = _fogColor; RenderSettings.fogStartDistance = _start; RenderSettings.fogEndDistance = _end;
        }
    }

    // ---------------------------------------------------------------- run time
    private void Update() { if (IsBuilt && ++_tick % 12 == 0) Cull(); }

    /// <summary>Only the rooms around the camera are drawn and only the nearest ones keep their lights.</summary>
    private void Cull()
    {
        if (!_viewer) { var camera = Camera.main; if (!camera) return; _viewer = camera.transform; }
        Vector3 p = _viewer.position + Vector3.forward * 16f;
        foreach (var chunk in _chunks)
        {
            float distance = Distance(chunk.Area, p.x, p.z); bool visible = distance < VisibleDistance;
            if (chunk.Root.activeSelf != visible) chunk.Root.SetActive(visible);
            if (chunk.Lights != null) foreach (var light in chunk.Lights) light.enabled = distance < LitDistance;
        }
    }

    private void OnDestroy() { foreach (var mesh in _meshes) if (mesh) Destroy(mesh); _meshes.Clear(); }
}
