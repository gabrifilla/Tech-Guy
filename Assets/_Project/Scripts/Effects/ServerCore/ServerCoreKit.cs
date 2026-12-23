using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Pieces of the "Núcleo do Servidor" language, batched per material until <see cref="Flush"/>. Same pieces for the
/// reference room (saved in assets) and for the rooms generated in a run. Never creates colliders.
/// </summary>
public sealed class ServerCoreKit
{
    public readonly ServerCorePalette M;
    private readonly System.Random _random;
    private readonly bool _economy;
    private readonly Func<Mesh, Mesh> _store;
    private readonly Dictionary<Material, ServerCoreGeometry> _batches = new Dictionary<Material, ServerCoreGeometry>();
    private readonly List<Vector3> _curve = new List<Vector3>();

    /// <param name="economy">Plain boxes for the small pieces: for rooms generated at load.</param>
    /// <param name="store">Receives every mesh created (the editor builder saves them in an asset; a run destroys them at the end).</param>
    public ServerCoreKit(ServerCorePalette materials, System.Random random, bool economy, Func<Mesh, Mesh> store)
    { M = materials; _random = random; _economy = economy; _store = store; }

    /// <summary>Layer of the meshes created. They have no collider, so it only decides which lights reach them.</summary>
    public int Layer { get; set; }
    public IReadOnlyDictionary<Material, ServerCoreGeometry> Batches => _batches;
    public float Range(float a, float b) => a + (float)_random.NextDouble() * (b - a);
    public bool Chance(float p) => _random.NextDouble() < p;
    public int Next(int from, int to) => _random.Next(from, to);

    public ServerCoreGeometry Batch(Material material)
    { if (!_batches.TryGetValue(material, out var g)) _batches[material] = g = new ServerCoreGeometry(); return g; }

    public void Box(Material material, Vector3 centre, Vector3 size, float bevel, Quaternion? turn = null)
    {
        if (_economy && bevel <= .021f) Batch(material).Block(centre, size, turn ?? Quaternion.identity);
        else Batch(material).Box(centre, size, bevel, turn ?? Quaternion.identity);
    }

    public void Ring(Material material, Vector3 centre, float radius, int segments, float width, float fill)
    {
        for (int i = 0; i < segments; i++)
        {
            if (fill < 1f && i % 4 == 3) continue;
            float angle = i * 360f / segments; var turn = Quaternion.Euler(0, angle, 0);
            Box(material, centre + turn * Vector3.forward * radius, new Vector3(2 * Mathf.PI * radius / segments * (fill < 1f ? .92f : 1.02f), .03f, width), .008f, turn);
        }
    }

    public void Prism(Material material, Vector3 centre, float bottom, float top, float height, int sides)
        => Batch(material).Loft(centre, Quaternion.identity, sides, (-height * .5f, bottom), (height * .5f, top));

    public static void Crystal(ServerCoreGeometry g, float bottom, float middle, float top, float tip, float height)
    {
        if (tip <= 0f && top > 0f) g.Loft(Vector3.zero, Quaternion.identity, 6, (0, bottom), (height * .55f, middle), (height, top));
        else g.Loft(Vector3.zero, Quaternion.identity, 6, (0, bottom), (height * .3f, middle), (height * .72f, Mathf.Max(tip, .01f)), (height, .02f));
    }

    /// <summary>Tube along a cubic Bézier.</summary>
    public void Tube(Material material, float radius, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int steps = _economy ? 14 : 26; _curve.Clear();
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps, u = 1 - t;
            _curve.Add(u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * d);
        }
        Batch(material).Tube(_curve, radius, _economy ? 6 : 7);
    }

    /// <summary>Reference rack standing at <paramref name="foot"/> (or lying, by rotation), front facing local -z. Returns its box.</summary>
    public (Vector3 centre, Vector3 size, Quaternion turn) Rack(Vector3 foot, Quaternion turn, float height, float corrupted)
    {
        // A lying rack pivots on its centre so it rests on the floor.
        bool lying = Mathf.Abs((turn * Vector3.up).y) < .5f;
        var size = new Vector3(2.15f, height, 1.35f); var centre = lying ? foot : foot + turn * Vector3.up * height * .5f;
        RackBody(centre, size, turn, corrupted);
        return (centre, size, turn);
    }

    /// <summary>Rack filling exactly the box given, front facing local -z.</summary>
    public void RackBody(Vector3 centre, Vector3 size, Quaternion turn, float corrupted)
    {
        float width = size.x, height = size.y, depth = size.z;
        Vector3 P(float x, float y, float z) => centre + turn * new Vector3(x, y - height * .5f, z);
        Box(M.Rack, centre, new Vector3(width, height, depth), .07f, turn);
        for (int side = -1; side <= 1; side += 2) Box(M.Trim, P(side * (width * .5f - .06f), height * .5f, -depth * .5f), new Vector3(.1f, height - .1f, .12f), .02f, turn);
        Box(M.Trim, P(0, height - .06f, -depth * .5f), new Vector3(width, .1f, .12f), .02f, turn);
        for (float y = .3f; y < height - .35f; y += .42f)
        {
            bool broken = Chance(corrupted), open = Chance(.12f);
            float forward = open ? .32f : .03f;
            Box(broken ? M.MagentaDark : M.Blade, P(0, y, -depth * .5f - forward + .05f), new Vector3(width - .34f, .32f, .16f + (open ? .3f : 0)), .03f, turn);
            float face = -depth * .5f - forward - (open ? .2f : .05f) + .01f;
            var led = broken ? M.Magenta : Chance(.78f) ? M.Cyan : M.CyanDim;
            float left = -width * .5f + .455f;
            Box(led, P(left, y, face), new Vector3(.34f, .07f, .05f), .01f, turn);
            if (Chance(.6f)) Box(led, P(left + .37f, y, face), new Vector3(.12f, .07f, .05f), .01f, turn);
            for (int i = 0; i < 4 && left + .82f + i * .15f < width * .5f - .2f; i++)
                Box(M.Rack, P(left + .82f + i * .15f, y, face + .01f), new Vector3(.07f, .2f, .04f), .008f, turn);
        }
    }

    /// <summary>One moving or separately shaded piece.</summary>
    public MeshRenderer Part(string name, Transform parent, Material material, Action<ServerCoreGeometry> draw, Vector3 local, Quaternion turn)
    {
        var geometry = new ServerCoreGeometry(); draw(geometry);
        var part = new GameObject(name) { layer = Layer }; part.transform.SetParent(parent, false); part.transform.localPosition = local; part.transform.localRotation = turn;
        part.AddComponent<MeshFilter>().sharedMesh = _store(geometry.ToMesh(name));
        var renderer = part.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material; return renderer;
    }

    /// <summary>One renderer per material under <paramref name="parent"/>; then the kit is empty again.</summary>
    public void Flush(Transform parent, bool castShadows = true)
    {
        foreach (var pair in _batches)
        {
            var part = new GameObject(pair.Key.name) { layer = Layer }; part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = _store(pair.Value.ToMesh(pair.Key.name));
            var renderer = part.AddComponent<MeshRenderer>(); renderer.sharedMaterial = pair.Key;
            if (!castShadows) renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
        _batches.Clear();
    }

    public static Light PointLight(Transform parent, string name, Vector3 local, Color color, float intensity, float range)
    {
        var light = new GameObject(name).AddComponent<Light>(); light.transform.SetParent(parent, false); light.transform.localPosition = local;
        light.type = LightType.Point; light.color = color; light.intensity = intensity; light.range = range; return light;
    }

    /// <summary>
    /// Electric floor strip with its hazard, ready to run: 1.5 m wide by default, <paramref name="length"/> along local z.
    /// Keep the 1 s amber warning of <see cref="ElectricFloorStrip"/>.
    /// </summary>
    public ElectricFloorStrip ElectricStrip(Transform parent, Vector3 point, float yaw, float length, float offset, float width = 1.5f)
    {
        var root = new GameObject("Faixa elétrica").transform; root.SetParent(parent, false); root.SetPositionAndRotation(point, Quaternion.Euler(0, yaw, 0));
        var surface = Part("Superfície", root, M.Strip, g =>
        { for (float z = -length * .5f + .25f; z < length * .5f; z += .5f) g.Box(new Vector3(0, .02f, z), new Vector3(width - .3f, .035f, .34f), .012f, Quaternion.identity); }, Vector3.zero, Quaternion.identity);
        Part("Trilhos", root, M.Trim, g =>
        {
            for (int side = -1; side <= 1; side += 2) g.Box(new Vector3(side * width * .5f, .03f, 0), new Vector3(.1f, .06f, length), .015f, Quaternion.identity);
            for (int end = -1; end <= 1; end += 2) g.Box(new Vector3(0, .04f, end * length * .5f), new Vector3(width + .1f, .08f, .16f), .02f, Quaternion.identity);
        }, Vector3.zero, Quaternion.identity);
        var arcs = new LineRenderer[4];
        for (int i = 0; i < arcs.Length; i++)
        {
            var arc = new GameObject("Arco " + i).AddComponent<LineRenderer>(); arc.transform.SetParent(root, false); arcs[i] = arc;
            arc.useWorldSpace = false; arc.positionCount = Mathf.CeilToInt(length * 1.6f); arc.widthMultiplier = .07f; arc.sharedMaterial = M.Arc;
            arc.shadowCastingMode = ShadowCastingMode.Off; arc.enabled = false;
        }
        // Configured while inactive: Awake reads the arcs and the start offset.
        root.gameObject.SetActive(false);
        var strip = root.gameObject.AddComponent<ElectricFloorStrip>(); strip.Configure(new Vector2(width, length), offset, surface, arcs);
        root.gameObject.SetActive(true);
        return strip;
    }

    /// <summary>Round plate that shocks whoever stays on it (<see cref="FloorCapacitor"/>), ready to run. Its cyan ring means it is loaded.</summary>
    public FloorCapacitor Capacitor(Transform parent, Vector3 point, float radius)
    {
        var root = new GameObject("Capacitor").transform; root.SetParent(parent, false); root.position = point;
        MeshRenderer Flat(string name, Material material, Action<ServerCoreGeometry> draw)
        { var part = Part(name, root, material, draw, Vector3.zero, Quaternion.identity); part.shadowCastingMode = ShadowCastingMode.Off; return part; }
        void Circle(ServerCoreGeometry g, float at, float y, float width, int segments, float gap)
        {
            for (int i = 0; i < segments; i++)
            {
                var turn = Quaternion.Euler(0, i * 360f / segments, 0);
                g.Block(turn * Vector3.forward * at + Vector3.up * y, new Vector3(2 * Mathf.PI * at / segments * gap, .03f, width), turn);
            }
        }
        Flat("Placa", M.Slab, g => g.Loft(Vector3.zero, Quaternion.identity, 16, (-.02f, radius), (.02f, radius)));
        Flat("Aro", M.Trim, g => Circle(g, radius - .06f, .035f, .12f, 32, 1.03f));
        var ring = Flat("Carga", M.Strip, g => { Circle(g, radius - .26f, .04f, .14f, 24, .8f); Circle(g, .3f, .06f, .16f, 8, 1.05f); });
        var fill = Flat("Aviso", M.Strip, g => g.Loft(Vector3.zero, Quaternion.identity, 16, (.025f, radius - .36f), (.045f, radius - .36f)));
        var arcs = new LineRenderer[7];
        for (int i = 0; i < arcs.Length; i++)
        {
            var arc = new GameObject("Arco " + i).AddComponent<LineRenderer>(); arc.transform.SetParent(root, false); arcs[i] = arc;
            arc.useWorldSpace = false; arc.positionCount = 9; arc.widthMultiplier = .07f; arc.sharedMaterial = M.Arc;
            arc.shadowCastingMode = ShadowCastingMode.Off; arc.enabled = false;
        }
        var light = PointLight(root, "Luz", Vector3.up * 1.4f, Color.white, 0f, radius * 2.6f); light.enabled = false;
        root.gameObject.SetActive(false);
        var capacitor = root.gameObject.AddComponent<FloorCapacitor>(); capacitor.Configure(radius, ring, fill, light, arcs);
        root.gameObject.SetActive(true);
        return capacitor;
    }
}
