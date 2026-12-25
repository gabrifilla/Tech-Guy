using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dresses a rectangular room of the noir: wet paving, buildings with blinds, rain and the two states of the city. The room
/// is centred on its root, x to the sides and z towards the exit, and the camera always looks along +z, so the near side stays
/// low. Nothing here has a collider. The static methods work in the editor and in play; the component animates the blackout.
/// </summary>
[DisallowMultipleComponent]
public sealed partial class NoirRoomArt : MonoBehaviour
{
    private const float DefaultDoor = 5f, WindowWidth = 1.35f, WindowHeight = 1.75f, Storey = 2.85f;
    private static readonly int BlackoutId = Shader.PropertyToID("_NoirBlackout"), ArenaId = Shader.PropertyToID("_NoirArena");

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), TrackId = Shader.PropertyToID("_Track");
    private static readonly Color HazardIdle = new Color(.1f, .15f, .19f), HazardWarning = new Color(.9f, .55f, .12f);
    private static MaterialPropertyBlock _hazardBlock;
    private static NoirRoomArt _lead; // the city has one light: only the last room that changed it animates

    private float _value, _from, _to, _age, _seconds, _flare;
    private bool _moving, _dark;
    private INoirLight _light;
    private PlayerActor _player;
    private NoirLampVisual[] _lamps = System.Array.Empty<NoirLampVisual>();

    /// <summary>0 = lit city, 1 = blackout.</summary>
    public float Blackout => _value;

    private void OnEnable() => NoirPalette.Enter();
    private void OnDisable()
    {
        _dark = false; WatchLamps();
        NoirPalette.Exit(); _moving = false; _value = _flare = 0f;
        if (_lead == this) _lead = null;
        if (NoirPalette.Active) return;
        Shader.SetGlobalFloat(BlackoutId, 0f); Shader.SetGlobalVector(ArenaId, Vector4.zero); Shader.SetGlobalVector(ContourAreaId, Vector4.zero);
    }

    /// <summary>
    /// The windows go out, or light up, one by one during <paramref name="seconds"/> of game time while the street darkens or
    /// clears. The state belongs to the whole city: with several rooms, call it on the room where the fight is.
    /// </summary>
    public void SetBlackout(bool on, float seconds)
    {
        _value = Shader.GetGlobalFloat(BlackoutId); _flare = 0f; _from = _value; _to = on ? 1f : 0f; _age = 0f; _seconds = seconds; _moving = true; _lead = this;
        if (seconds <= 0f) Advance(0f);
        _dark = on;
        if (on) { var room = GetComponentInParent<NoirRoomEncounter>(); _light = room ? room.Light : null; _lamps = NoirLampVisual.InRoomOf(transform); }
        WatchLamps();
    }

    // Each lamp learns whether blows count on it and how far Dante is; it shows its life by itself.
    private void WatchLamps()
    {
        foreach (var lamp in _lamps)
        {
            if (!lamp || lamp.Lamp == null) continue;
            Vector3 away = _player ? _player.transform.position - lamp.transform.position : Vector3.right * 1000f; away.y = 0f;
            lamp.SetBreakable(_dark && _light != null && _light.CanBurst(lamp.Lamp), away.magnitude);
        }
    }

    /// <summary>The fight is in this room: red warnings are cut at its edge and Dante gets the light that only he receives.</summary>
    public void BeginFight(PlayerActor player, Vector2 size)
    {
        _player = player;
        Vector3 c = transform.position; Vector2 h = size * .5f + Vector2.one * .1f;
        Shader.SetGlobalVector(ArenaId, new Vector4(c.x - h.x, c.z - h.y, c.x + h.x, c.z + h.y)); CutAtContour(); NoirDanteLook.On(player);
    }

    /// <summary>The windows of the whole city answer a flash that covers the arena, for a moment: the blackout lifts by half and falls back.</summary>
    public void Flare() { if (_value > 0f) _flare = 1f; }

    private void Update()
    {
        if (_dark) WatchLamps();
        if (_lead != this || !_moving && _flare <= 0f) return;
        _flare = Mathf.MoveTowards(_flare, 0f, Time.deltaTime / .7f);
        if (_moving) Advance(Time.deltaTime); else Shade();
    }

    private void Advance(float delta)
    {
        _age += delta; float t = _seconds <= 0f ? 1f : Mathf.Clamp01(_age / _seconds);
        _value = Mathf.Lerp(_from, _to, t); _moving = t < 1f;
        Shade();
    }

    private void Shade() => Shader.SetGlobalFloat(BlackoutId, _value * (1f - _flare * _flare * .55f));

    // ------------------------------------------------------------------ room

    public static NoirRoomArt Dress(Transform root, Vector2 size) => Dress(root, size, DefaultDoor, DefaultDoor);

    /// <param name="southDoor">Width of the opening at the centre of the near side; 0 closes it.</param>
    /// <param name="northDoor">The same at the far side.</param>
    public static NoirRoomArt Dress(Transform root, Vector2 size, float southDoor, float northDoor)
    {
        var style = NoirStyle.Load(); if (!style) return null;
        var art = new GameObject("Arte da sala noir").AddComponent<NoirRoomArt>(); art.transform.SetParent(root, false);
        var draw = new Batch(style, size); Vector2 half = size * .5f;
        draw.Floor(Vector3.zero, size + Vector2.one * 1.2f);
        // The street goes on past the kerb, so half of the screen is not void near it. Short when another room lies there.
        float beyond = southDoor <= 0f ? 14f : 4.6f; draw.Floor(new Vector3(0f, -.03f, -half.y - .6f - beyond * .5f), new Vector2(size.x + 16f, beyond));

        // Far side: a thin set, low enough not to cover the next room from the camera behind it.
        float side = (size.x + 1.2f - northDoor) * .5f;
        if (northDoor <= 0f) draw.Street(new Vector3(0f, 0f, half.y + .3f), Quaternion.identity, size.x + 1.2f, 4.9f, 5.9f, .5f);
        else
            for (int s = -1; s <= 1; s += 2) draw.Street(new Vector3(s * (northDoor + side) * .5f, 0f, half.y + .3f), Quaternion.identity, side, 4.9f, 5.9f, .5f);
        // The sides may be tall: the camera looks along them. Behind, darker blocks close the horizon.
        for (int s = -1; s <= 1; s += 2)
        {
            var turn = Quaternion.Euler(0f, s * 90f, 0f);
            draw.Street(new Vector3(s * (half.x + .3f), 0f, 0f), turn, size.y + 1.2f, 6.5f, 11.5f, 5f);
            draw.Street(new Vector3(s * (half.x + 9f), 0f, 1.5f), turn, size.y + 6f, 12.5f, 17f, 5f, false);
        }
        // Near side: only a kerb with bollards.
        side = (size.x - southDoor) * .5f;
        for (int s = -1; s <= 1; s += 2)
        {
            float middle = southDoor <= 0f ? s * size.x * .25f : s * (southDoor + side) * .5f, length = southDoor <= 0f ? size.x * .5f : side;
            draw.Kerb(new Vector3(middle, 0f, -half.y - .25f), length);
        }
        draw.Flush(art.transform);
        return art;
    }

    /// <summary>Floor and low walls of the way between two rooms, centred on <paramref name="root"/>; x is the width of the door.</summary>
    public static GameObject Passage(Transform root, Vector2 size)
    {
        var style = NoirStyle.Load(); if (!style) return null;
        var art = new GameObject("Arte da passagem"); art.transform.SetParent(root, false);
        var draw = new Batch(style, size);
        draw.Floor(Vector3.zero, new Vector2(size.x + .4f, size.y));
        for (int s = -1; s <= 1; s += 2) draw.Solid(new Vector3(s * (size.x * .5f + .2f), .55f, 0f), new Vector3(.4f, 1.1f, size.y));
        draw.Flush(art.transform); return art;
    }

    /// <summary>
    /// Look of a solid block, in the space of <paramref name="parent"/>. As a child of its collider the camera can fade it.
    /// </summary>
    public static GameObject Cover(Transform parent, Vector3 centre, Vector3 size)
    {
        var style = NoirStyle.Load(); if (!style) return null;
        var art = new GameObject("Arte do bloco"); art.transform.SetParent(parent, false);
        var draw = new Batch(style, new Vector2(centre.x + size.x, centre.z + size.z));
        draw.Solid(centre, size); draw.Flush(art.transform, true); return art;
    }

    /// <summary>Closed door: a rolling shutter with its slats, facing the camera. Child of the object that opens.</summary>
    public static GameObject Gate(Transform parent, Vector3 centre, Vector3 size)
    {
        var style = NoirStyle.Load(); if (!style) return null;
        var art = new GameObject("Arte do portão"); art.transform.SetParent(parent, false);
        var draw = new Batch(style, new Vector2(size.x, size.y));
        draw.Shutter(centre, size); draw.Flush(art.transform, true); return art;
    }

    /// <summary>Rain over the room. Static mesh that falls in the shader: one draw call and no work on the CPU.</summary>
    public static GameObject Rain(Transform root, Vector2 size)
    {
        var style = NoirStyle.Load(); if (!style) return null;
        var area = size + new Vector2(8f, 8f); int count = Mathf.Clamp(Mathf.RoundToInt(area.x * area.y * .7f), 50, 1500);
        var random = Seeded(size, 71); float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
        var vertices = new List<Vector3>(count * 4); var uv = new List<Vector2>(count * 4); var kind = new List<Vector2>(count * 4); var triangles = new List<int>(count * 6);
        for (int i = 0; i < count; i++)
        {
            var at = new Vector3(Next(-.5f, .5f) * area.x, Next(0f, 1f), Next(-.5f, .5f) * area.y); var how = new Vector2(Next(11f, 17f), Next(.6f, 1.3f)); int first = vertices.Count;
            for (int corner = 0; corner < 4; corner++) { vertices.Add(at); uv.Add(new Vector2(corner % 2 == 0 ? -1f : 1f, corner / 2)); kind.Add(how); }
            triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2); triangles.Add(first + 1); triangles.Add(first + 3); triangles.Add(first + 2);
        }
        var mesh = new Mesh { name = "Chuva" }; mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetUVs(1, kind); mesh.SetTriangles(triangles, 0);
        mesh.bounds = new Bounds(Vector3.up * 5f, new Vector3(area.x + 6f, 12f, area.y));
        var rain = new GameObject("Chuva"); rain.transform.SetParent(root, false); rain.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = rain.AddComponent<MeshRenderer>(); renderer.sharedMaterial = style.materials.rain;
        renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; return rain;
    }

    /// <summary>Wire in a puddle: the existing <see cref="ElectricFloorStrip"/> with stripes instead of amber. <paramref name="length"/> runs along local z.</summary>
    public static ElectricFloorStrip Puddle(Transform parent, Vector3 point, float yaw, float width, float length, float startOffset)
    {
        var style = NoirStyle.Load(); if (!style) return null;
        var root = new GameObject("Fio na poça"); root.SetActive(false); // Awake reads the arcs and the offset
        root.transform.SetParent(parent, false); root.transform.localPosition = point; root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var surface = HazardArea(root.transform, new Vector3(0f, .022f, 0f), new Vector2(width, length), style);
        var arcs = new LineRenderer[4];
        for (int i = 0; i < arcs.Length; i++)
        {
            var arc = new GameObject("Arco " + i).AddComponent<LineRenderer>(); arc.transform.SetParent(root.transform, false); arcs[i] = arc;
            arc.useWorldSpace = false; arc.positionCount = Mathf.Max(3, Mathf.CeilToInt(length * 1.6f)); arc.widthMultiplier = .07f; arc.sharedMaterial = style.materials.arc;
            arc.shadowCastingMode = ShadowCastingMode.Off; arc.enabled = false;
        }
        var strip = root.AddComponent<ElectricFloorStrip>(); strip.Configure(new Vector2(width, length), startOffset, surface, arcs);
        root.SetActive(true); return strip;
    }

    /// <summary>Rectangle of blinking black and white stripes: danger of the scenery about to happen (tram, sign).</summary>
    public static Renderer HazardArea(Transform parent, Vector3 centre, Vector2 size) { var style = NoirStyle.Load(); return style ? HazardArea(parent, centre, size, style) : null; }

    /// <summary>The same stripes cut to the exact circle of the damage.</summary>
    public static Renderer HazardDisc(Transform parent, Vector3 centre, float radius)
    {
        var style = NoirStyle.Load(); if (!style) return null;
        const int sides = 64; var points = new Vector3[sides + 1]; var uv = new Vector2[sides + 1]; var extent = new Vector2[sides + 1]; var normals = new Vector3[sides + 1]; var triangles = new int[sides * 3];
        for (int i = 0; i <= sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides; if (i > 0) points[i] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
            uv[i] = new Vector2(points[i].x, points[i].z); extent[i] = Vector2.one * -radius; normals[i] = Vector3.up; // negative: the shader reads a circle
            if (i == 0) continue;
            triangles[i * 3 - 3] = 0; triangles[i * 3 - 2] = i; triangles[i * 3 - 1] = i % sides + 1;
        }
        var mesh = new Mesh { name = "Área redonda de perigo", vertices = points, uv = uv, uv2 = extent, normals = normals, triangles = triangles }; mesh.RecalculateBounds();
        return Surface(parent, centre, mesh, style);
    }

    /// <summary>
    /// Blinking stripes, or the quiet floor of a danger that waits. In the colours that the shader already reads.
    /// <paramref name="track"/> draws the bed of the tram under them, local z along the rails.
    /// </summary>
    public static void SetHazard(Renderer area, bool warning, bool track = false)
    {
        _hazardBlock ??= new MaterialPropertyBlock(); _hazardBlock.SetColor(BaseColorId, warning ? HazardWarning : HazardIdle); _hazardBlock.SetFloat(TrackId, track ? 1f : 0f); area.SetPropertyBlock(_hazardBlock);
    }

    private static Renderer HazardArea(Transform parent, Vector3 centre, Vector2 size, NoirStyle style)
    {
        Vector2 h = size * .5f; var extent = new[] { h, h, h, h };
        var mesh = new Mesh { name = "Área de perigo" };
        mesh.vertices = new[] { new Vector3(-h.x, 0f, -h.y), new Vector3(-h.x, 0f, h.y), new Vector3(h.x, 0f, h.y), new Vector3(h.x, 0f, -h.y) };
        mesh.uv = new[] { new Vector2(-h.x, -h.y), new Vector2(-h.x, h.y), new Vector2(h.x, h.y), new Vector2(h.x, -h.y) };
        mesh.uv2 = extent; mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }; mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 }; mesh.RecalculateBounds();
        return Surface(parent, centre, mesh, style);
    }

    private static Renderer Surface(Transform parent, Vector3 centre, Mesh mesh, NoirStyle style)
    {
        var area = new GameObject("Superfície"); area.transform.SetParent(parent, false); area.transform.localPosition = centre;
        area.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = area.AddComponent<MeshRenderer>(); renderer.sharedMaterial = style.materials.hazard; renderer.shadowCastingMode = ShadowCastingMode.Off; return renderer;
    }

    /// <summary>
    /// Once per scene: black sky, moonlight from the side (long shadows, and enough light for Dante to keep his colours) and the
    /// global volume. The camera also needs post-processing on in its URP data, which this code cannot reach.
    /// </summary>
    public static GameObject Atmosphere(Transform parent, Camera camera)
    {
        var style = NoirStyle.Load(); if (!style) return null;
        RenderSettings.skybox = null; RenderSettings.fog = false; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.4f, .4f, .42f);
        if (camera) { camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black; }
        var root = new GameObject("Atmosfera do noir"); root.transform.SetParent(parent, false);
        var moon = new GameObject("Lua").AddComponent<Light>(); moon.transform.SetParent(root.transform, false); moon.transform.rotation = Quaternion.Euler(33f, 58f, 0f);
        moon.type = LightType.Directional; moon.color = Color.white; moon.intensity = 1.05f; moon.shadows = LightShadows.Soft; moon.shadowStrength = 1f;
        RenderSettings.sun = moon;
        if (style.atmosphere) Instantiate(style.atmosphere, root.transform).name = "Volume do noir";
        return root;
    }

    private static System.Random Seeded(Vector2 size, int salt) => new System.Random(unchecked(Mathf.RoundToInt(size.x * 100f) * 397 ^ Mathf.RoundToInt(size.y * 100f) * 31 ^ salt));

    // ------------------------------------------------------------------ pieces

    /// <summary>Pieces gathered per material, so a whole room costs a handful of draw calls.</summary>
    private sealed partial class Batch
    {
        private const float Line = .055f;
        private readonly NoirStyle _style;
        private readonly System.Random _random;
        private readonly ServerCoreGeometry _walls = new ServerCoreGeometry(), _iron = new ServerCoreGeometry(), _edges = new ServerCoreGeometry();
        private readonly Flat _floor = new Flat(), _windows = new Flat(), _light = new Flat();

        private sealed class Flat
        {
            public readonly List<Vector3> Points = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>(), _order = new List<Vector2>();
            private readonly List<int> _triangles = new List<int>();

            /// <summary>Corners in the order of uv (0,0) (0,1) (1,1) (1,0).</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float order)
            {
                int first = Points.Count; Points.Add(a); Points.Add(b); Points.Add(c); Points.Add(d);
                _uv.Add(new Vector2(0, 0)); _uv.Add(new Vector2(0, 1)); _uv.Add(new Vector2(1, 1)); _uv.Add(new Vector2(1, 0));
                for (int i = 0; i < 4; i++) _order.Add(new Vector2(order, 0));
                _triangles.Add(first); _triangles.Add(first + 1); _triangles.Add(first + 2); _triangles.Add(first); _triangles.Add(first + 2); _triangles.Add(first + 3);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name }; mesh.SetVertices(Points); mesh.SetUVs(0, _uv); mesh.SetUVs(1, _order);
                mesh.SetTriangles(_triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
            }
        }

        public Batch(NoirStyle style, Vector2 size) { _style = style; _random = Seeded(size, 5); }

        public float Range(float a, float b) => a + (float)_random.NextDouble() * (b - a);

        public void Floor(Vector3 centre, Vector2 size)
        {
            float x = size.x * .5f, z = size.y * .5f;
            _floor.Quad(centre + new Vector3(-x, 0f, -z), centre + new Vector3(-x, 0f, z), centre + new Vector3(x, 0f, z), centre + new Vector3(x, 0f, -z), 0f);
        }

        /// <summary>Row of buildings whose front stands at <paramref name="foot"/> and faces local -z.</summary>
        public void Street(Vector3 foot, Quaternion turn, float length, float lowest, float highest, float depth, bool near = true)
        {
            for (float at = -length * .5f; at < length * .5f - .5f;)
            {
                float width = Mathf.Min(Range(5f, 8f), length * .5f - at); if (length * .5f - at - width < 2.5f) width = length * .5f - at;
                Building(foot + turn * new Vector3(at + width * .5f, 0f, 0f), turn, width, Range(lowest, highest), depth, near);
                at += width;
            }
        }

        public void Building(Vector3 foot, Quaternion turn, float width, float height, float depth, bool near)
        {
            Vector3 P(float x, float y, float z) => foot + turn * new Vector3(x, y, z);
            _walls.Block(P(0f, height * .5f, depth * .5f), new Vector3(width, height, depth), turn);
            // Contour: roof line, corners and the line of the pavement.
            _edges.Block(P(0f, height, 0f), new Vector3(width, Line, Line), turn);
            _edges.Block(P(-width * .5f + Line * .5f, height * .5f, 0f), new Vector3(Line, height, Line), turn);
            _edges.Block(P(0f, .02f, -.02f), new Vector3(width, Line, Line), turn);
            if (depth > 1f) for (int s = -1; s <= 1; s += 2) _edges.Block(P(s * (width * .5f - Line * .5f), height, depth * .5f), new Vector3(Line, Line, depth), turn);
            _iron.Block(P(0f, height + .16f, depth * .5f), new Vector3(width * .96f, .3f, depth * .9f), turn);

            int columns = Mathf.Max(1, Mathf.FloorToInt((width - .5f) / 2.05f)), storeys = Mathf.Max(1, Mathf.FloorToInt((height - .7f) / Storey));
            float gap = width / columns; int door = _random.Next(0, columns);
            for (int storey = 0; storey < storeys; storey++)
                for (int column = 0; column < columns; column++)
                {
                    float x = -width * .5f + gap * (column + .5f), y = 1.05f + storey * Storey, order = Range(0f, 1f);
                    if (near && storey == 0 && column == door) { Entrance(P, turn, x); continue; }
                    Vector3 Corner(float u, float v) => P(x + (u - .5f) * WindowWidth, y + v * WindowHeight, -.025f);
                    _windows.Quad(Corner(0, 0), Corner(0, 1), Corner(1, 1), Corner(1, 0), order);
                    if (!near) continue;
                    _edges.Block(P(x, y - .08f, -.09f), new Vector3(WindowWidth + .25f, .05f, .18f), turn);
                    if (storey > 0) continue;
                    // The same blinds on the wet floor, stretched away from the wall.
                    Vector3 Ground(float u, float v) => P(x + (u - .5f) * WindowWidth * (1f + v * .35f) + v * 1.1f, .012f, -.7f - v * 3.4f);
                    _light.Quad(Ground(0, 0), Ground(0, 1), Ground(1, 1), Ground(1, 0), order);
                }
            if (near && storeys > 2 && width > 5.5f) FireEscape(P, turn, width * .5f - 1.6f, storeys);
        }

        private void Entrance(System.Func<float, float, float, Vector3> at, Quaternion turn, float x)
        {
            _iron.Block(at(x, 1.15f, -.03f), new Vector3(1.15f, 2.3f, .08f), turn);
            for (int s = -1; s <= 1; s += 2) _edges.Block(at(x + s * .62f, 1.15f, -.05f), new Vector3(.05f, 2.3f, .06f), turn);
            var slope = turn * Quaternion.Euler(-24f, 0f, 0f);
            _iron.Block(at(x, 2.55f, -.42f), new Vector3(1.7f, .06f, .95f), slope);
            _edges.Block(at(x, 2.36f, -.85f), new Vector3(1.7f, .07f, .05f), turn);
        }

        private void FireEscape(System.Func<float, float, float, Vector3> at, Quaternion turn, float x, int storeys)
        {
            for (int storey = 1; storey < storeys; storey++)
            {
                float y = storey * Storey + .72f;
                _iron.Block(at(x, y, -.5f), new Vector3(2.3f, .06f, 1f), turn);
                _edges.Block(at(x, y + .85f, -1f), new Vector3(2.3f, .035f, .035f), turn);
                for (int i = 0; i <= 4; i++) _edges.Block(at(x - 1.13f + i * .565f, y + .43f, -1f), new Vector3(.025f, .85f, .025f), turn);
                if (storey + 1 < storeys)
                    _edges.Block(at(x, y + Storey * .5f, -.62f), new Vector3(.05f, Storey * 1.16f, .05f), turn * Quaternion.Euler(0f, 0f, storey % 2 == 0 ? 32f : -32f));
            }
        }

        public void Kerb(Vector3 centre, float length)
        {
            _walls.Block(centre + Vector3.up * .11f, new Vector3(length, .22f, .5f), Quaternion.identity);
            _edges.Block(centre + new Vector3(0f, .22f, .25f), new Vector3(length, .04f, .04f), Quaternion.identity);
            int posts = Mathf.Max(1, Mathf.RoundToInt(length / 2.6f));
            for (int i = 0; i < posts; i++)
            {
                Vector3 at = centre + Vector3.right * ((i + .5f) / posts - .5f) * length;
                _iron.Loft(at, Quaternion.identity, 8, (.22f, .11f), (.62f, .09f), (.7f, .05f)); _edges.Loft(at, Quaternion.identity, 8, (.5f, .105f), (.56f, .105f));
            }
        }

        /// <summary>Black block with its contour in white.</summary>
        public void Solid(Vector3 centre, Vector3 size)
        {
            _walls.Block(centre, size, Quaternion.identity); Vector3 h = size * .5f;
            for (int a = -1; a <= 1; a += 2)
            {
                _edges.Block(centre + new Vector3(0f, h.y, a * h.z), new Vector3(size.x + Line, Line, Line), Quaternion.identity);
                _edges.Block(centre + new Vector3(a * h.x, h.y, 0f), new Vector3(Line, Line, size.z + Line), Quaternion.identity);
                for (int b = -1; b <= 1; b += 2) _edges.Block(centre + new Vector3(a * h.x, 0f, b * h.z), new Vector3(Line, size.y, Line), Quaternion.identity);
            }
        }

        public void Shutter(Vector3 centre, Vector3 size)
        {
            Solid(centre, size); int slats = Mathf.Max(2, Mathf.RoundToInt(size.y / .32f));
            for (int i = 1; i < slats; i++)
                for (int s = -1; s <= 1; s += 2)
                    _edges.Block(centre + new Vector3(0f, (i / (float)slats - .5f) * size.y, s * (size.z * .5f + .01f)), new Vector3(size.x * .97f, .09f, .03f), Quaternion.identity);
        }

        public void Flush(Transform parent, bool castShadow = false)
        {
            var m = _style.materials;
            if (_floor.Points.Count > 0) Add(parent, "Piso", _floor.ToMesh("Piso noir"), m.floor, false);
            if (_outside.Points.Count > 0) Add(parent, "Rua além do meio-fio", _outside.ToMesh("Rua noir"), m.outside ? m.outside : m.floor, false);
            if (_light.Points.Count > 0) Add(parent, "Luz das persianas", _light.ToMesh("Luz das persianas"), m.windowLight, false);
            if (_windows.Points.Count > 0) Add(parent, "Janelas", _windows.ToMesh("Janelas"), m.window, false);
            if (_walls.VertexCount > 0) Add(parent, "Paredes", _walls.ToMesh("Paredes noir"), m.wall, castShadow);
            if (_iron.VertexCount > 0) Add(parent, "Ferragens", _iron.ToMesh("Ferragens noir"), m.iron, false);
            if (_edges.VertexCount > 0) Add(parent, "Contorno", _edges.ToMesh("Contorno noir"), m.edge, false);
        }

        // Buildings cast no shadow: tall walls beside the moon would leave the whole street without the shadows of the fight.
        private static void Add(Transform parent, string label, Mesh mesh, Material material, bool shadow)
        {
            var piece = new GameObject(label); piece.transform.SetParent(parent, false); piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = piece.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material; renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
    }
}
