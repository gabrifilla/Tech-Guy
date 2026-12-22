using System.Collections.Generic;
using UnityEngine;

/// <summary>What makes each room of Universe 1 recognisable. Start, Serene, Shop and Boss are fixed; the rest are drawn without repetition.</summary>
public enum ServerCoreLandmark { CrackedCore, BrokenTower, CableKnot, CorruptionBreach, BlockCascade, Monolith, Gateway, DataFall, ShopFront, CorruptedCore }

/// <summary>Large pieces built around their own origin, outside the walkable floor. No colliders.</summary>
public static class ServerCoreLandmarks
{
    public static readonly ServerCoreLandmark[] Drawn =
    {
        ServerCoreLandmark.CrackedCore, ServerCoreLandmark.BrokenTower, ServerCoreLandmark.CableKnot,
        ServerCoreLandmark.CorruptionBreach, ServerCoreLandmark.BlockCascade, ServerCoreLandmark.Monolith
    };

    public static Color LightColor(ServerCoreLandmark kind)
    {
        switch (kind)
        {
            case ServerCoreLandmark.CorruptionBreach: case ServerCoreLandmark.CorruptedCore: return new Color(1f, .2f, .72f);
            case ServerCoreLandmark.ShopFront: return new Color(.72f, .5f, 1f);
            case ServerCoreLandmark.DataFall: return new Color(.35f, 1f, .82f);
            case ServerCoreLandmark.BrokenTower: case ServerCoreLandmark.Monolith: return new Color(.4f, .65f, 1f);
            default: return new Color(.35f, .9f, 1f);
        }
    }

    /// <summary>Builds the piece at <paramref name="parent"/>'s origin. The kit must be empty; it is flushed here.</summary>
    public static void Build(ServerCoreLandmark kind, ServerCoreKit kit, Transform parent)
    {
        var m = kit.M;
        // The broken ground it stands on, going down into the void.
        if (kind != ServerCoreLandmark.DataFall)
        {
            kit.Prism(m.Slab, new Vector3(0, -2.6f, 0), .9f, 2.7f, 4.4f, 8); kit.Prism(m.FloorB, new Vector3(0, -.25f, 0), 2.7f, 2.6f, .3f, 8);
            for (int i = 0; i < 9; i++)
            {
                float a = kit.Range(0, 360), r = kit.Range(2.4f, 3.3f), s = kit.Range(.35f, .9f);
                kit.Box(kit.Chance(.5f) ? m.FloorB : m.Slab, Quaternion.Euler(0, a, 0) * new Vector3(0, 0, r) + Vector3.down * kit.Range(.4f, 1.8f), new Vector3(s, s * .7f, s), .05f, Quaternion.Euler(kit.Range(-20, 20), a, kit.Range(-20, 20)));
            }
        }
        switch (kind)
        {
            case ServerCoreLandmark.CrackedCore: Core(kit, parent, Vector3.zero, false); break;
            case ServerCoreLandmark.CorruptedCore: Core(kit, parent, Vector3.zero, true); break;
            case ServerCoreLandmark.BrokenTower: BrokenTower(kit, parent); break;
            case ServerCoreLandmark.CableKnot: CableKnot(kit, parent); break;
            case ServerCoreLandmark.CorruptionBreach: Breach(kit, parent); break;
            case ServerCoreLandmark.BlockCascade: Cascade(kit, parent); break;
            case ServerCoreLandmark.Monolith: Monolith(kit, parent); break;
            case ServerCoreLandmark.Gateway: Gateway(kit, parent); break;
            case ServerCoreLandmark.DataFall: DataFall(kit, parent); break;
            case ServerCoreLandmark.ShopFront: ShopFront(kit, parent); break;
        }
        kit.Flush(parent, false);
    }

    /// <summary>
    /// The cracked data core of the reference room. The base goes into the kit's batch; the moving parts become children of
    /// the returned root, which carries <see cref="ServerCoreVisual"/>.
    /// </summary>
    public static Transform Core(ServerCoreKit kit, Transform room, Vector3 at, bool corrupted, bool withLight = false)
    {
        var m = kit.M;
        var root = new GameObject("Núcleo de dados rachado").transform; root.SetParent(room, false); root.localPosition = at;
        root.gameObject.SetActive(false); // the motion component reads its parts when it wakes
        kit.Prism(m.Slab, at + Vector3.up * .2f, 2.1f, 1.95f, .4f, 8); kit.Prism(m.Rack, at + Vector3.up * .62f, 1.6f, 1.3f, .5f, 8);
        kit.Prism(m.Trim, at + Vector3.up * .9f, 1.36f, 1.3f, .1f, 8);
        for (int i = 0; i < 4; i++)
        {
            var turn = Quaternion.Euler(0, 45 + i * 90, 0);
            kit.Box(m.Rack, at + turn * new Vector3(0, .9f, 1.65f), new Vector3(.5f, 1.8f, .5f), .08f, turn * Quaternion.Euler(-14, 0, 0));
            kit.Box(corrupted ? m.Magenta : m.Cyan, at + turn * new Vector3(0, 1.2f, 1.86f), new Vector3(.12f, .8f, .06f), .01f, turn * Quaternion.Euler(-14, 0, 0));
        }
        // Two halves of one crystal, pulled apart along a slanted crack.
        var lower = kit.Part("Metade inferior", root, m.Core, g => ServerCoreKit.Crystal(g, .5f, 1.35f, 1.15f, 0f, 1.9f), new Vector3(0, 1.1f, 0), Quaternion.Euler(4, 10, -3));
        var upper = kit.Part("Metade superior", root, corrupted ? m.MagentaDark : m.Core, g => ServerCoreKit.Crystal(g, 1.25f, 1.05f, 0f, .9f, 2.6f), new Vector3(.3f, 3.85f, -.05f), Quaternion.Euler(-5, 24, 12));
        kit.Part("Luz interna", root, m.CoreInner, g => ServerCoreKit.Crystal(g, .3f, .5f, .3f, 0f, 3.2f), new Vector3(.06f, 1.9f, 0), Quaternion.identity);
        kit.Part("Rachadura corrompida", root, m.Magenta, g =>
        {
            for (int i = 0; i < (corrupted ? 27 : 9); i++)
            { float a = i * 40f * Mathf.Deg2Rad; g.Box(new Vector3(Mathf.Cos(a) * kit.Range(.6f, 1.1f), kit.Range(-.2f, .3f), Mathf.Sin(a) * kit.Range(.6f, 1.1f)), Vector3.one * kit.Range(.14f, .34f), .02f, Quaternion.Euler(0, kit.Range(0, 90), 0)); }
        }, new Vector3(.12f, 3.3f, 0), Quaternion.Euler(0, 0, 10));

        var rings = new List<Transform>();
        for (int r = 0; r < 2; r++)
        {
            float radius = r == 0 ? 2.35f : 1.9f; int index = r;
            var tilt = new GameObject("Eixo do anel " + r).transform; tilt.SetParent(root, false);
            tilt.localPosition = new Vector3(0, r == 0 ? 2.7f : 4.4f, 0); tilt.localRotation = Quaternion.Euler(r == 0 ? 12 : -18, 0, r == 0 ? 8 : 14);
            rings.Add(kit.Part("Anel " + r, tilt, r == 0 ? m.Trim : corrupted ? m.Magenta : m.Cyan, g => BrokenRing(g, radius, index == 0 ? .2f : .08f, index == 0 ? .16f : .08f), Vector3.zero, Quaternion.identity).transform);
        }
        var shards = new List<Transform>();
        for (int i = 0; i < 9; i++)
        {
            float a = i * 40f + kit.Range(-12, 12), size = kit.Range(.16f, .4f);
            shards.Add(kit.Part("Fragmento " + i, root, i % 4 == 3 || corrupted && i % 2 == 0 ? m.Magenta : m.Core, g => ServerCoreKit.Crystal(g, size * .7f, size, size * .5f, 0f, size * 2.4f),
                Quaternion.Euler(0, a, 0) * new Vector3(0, kit.Range(3.2f, 6.2f), kit.Range(1.6f, 2.7f)), Quaternion.Euler(kit.Range(0, 90), kit.Range(0, 90), 0)).transform);
        }
        var glow = withLight ? ServerCoreKit.PointLight(root, "Luz do núcleo", new Vector3(0, 3.2f, -2.4f), new Color(.35f, .9f, 1f), 26f, 17f) : null;
        root.gameObject.AddComponent<ServerCoreVisual>().Configure(rings.ToArray(), shards.ToArray(), corrupted ? new Renderer[] { lower } : new Renderer[] { lower, upper },
            m.Core.GetColor("_EmissionColor"), glow);
        root.gameObject.SetActive(true);
        return root;
    }

    private static void BrokenRing(ServerCoreGeometry g, float radius, float height, float width)
    {
        for (int i = 0; i < 30; i++)
        {
            if (i % 10 > 6) continue;
            float a = i * 12f; g.Box(Quaternion.Euler(0, a, 0) * Vector3.forward * radius, new Vector3(radius * .205f, height, width), .02f, Quaternion.Euler(0, a, 0));
        }
    }

    private static void Animate(Transform parent, List<Transform> rings, List<Transform> shards)
    {
        var root = parent.gameObject; root.SetActive(false);
        root.AddComponent<ServerCoreVisual>().Configure(rings.ToArray(), shards.ToArray(), System.Array.Empty<Renderer>(), Color.black, null);
        root.SetActive(true);
    }

    private static List<Transform> Shards(ServerCoreKit kit, Transform parent, Material material, Material other, int count, Vector3 centre, Vector3 spread)
    {
        var shards = new List<Transform>();
        for (int i = 0; i < count; i++)
        {
            float size = kit.Range(.18f, .5f);
            shards.Add(kit.Part("Fragmento " + i, parent, i % 3 == 1 ? other : material, g => g.Box(Vector3.zero, Vector3.one * size, .03f, Quaternion.identity),
                centre + new Vector3(kit.Range(-spread.x, spread.x), kit.Range(-spread.y, spread.y), kit.Range(-spread.z, spread.z)), Quaternion.Euler(kit.Range(0, 90), kit.Range(0, 90), 0)).transform);
        }
        return shards;
    }

    private static void Windows(ServerCoreKit kit, Vector3 centre, Vector3 size, Quaternion turn)
    {
        for (float y = -size.y * .5f + .5f; y < size.y * .5f - .3f; y += .5f)
            for (int i = 0; i < 3; i++)
            {
                if (kit.Chance(.3f)) continue;
                var lit = kit.Chance(.45f) ? kit.M.Cyan : kit.M.CyanDim; float x = (i - 1) * size.x * .28f, w = kit.Range(.25f, .55f);
                kit.Box(lit, centre + turn * new Vector3(x, y, -size.z * .5f), new Vector3(w, .1f, .06f), .01f, turn);
                if (kit.Chance(.5f)) kit.Box(lit, centre + turn * new Vector3(size.x * .5f, y, x), new Vector3(.06f, .1f, w), .01f, turn);
                if (kit.Chance(.5f)) kit.Box(lit, centre + turn * new Vector3(-size.x * .5f, y, x), new Vector3(.06f, .1f, w), .01f, turn);
            }
    }

    private static void BrokenTower(ServerCoreKit kit, Transform parent)
    {
        var m = kit.M; var stump = new Vector3(2.7f, 3.2f, 2.7f);
        kit.Box(m.Rack, new Vector3(0, 1.4f, 0), stump, .1f); Windows(kit, new Vector3(0, 1.4f, 0), stump, Quaternion.identity);
        for (int i = 0; i < 10; i++) // torn edge
            kit.Box(i % 3 == 0 ? m.Trim : m.Rack, new Vector3(kit.Range(-1.1f, 1.1f), 3f + kit.Range(0, .5f), kit.Range(-1.1f, 1.1f)), new Vector3(kit.Range(.3f, .7f), kit.Range(.4f, 1.3f), kit.Range(.3f, .7f)), .04f, Quaternion.Euler(kit.Range(-12, 12), 0, kit.Range(-12, 12)));
        kit.Box(m.CoreInner, new Vector3(0, 3.1f, 0), new Vector3(1.1f, .5f, 1.1f), .05f);
        var turn = Quaternion.Euler(8, 18, -34); var top = new Vector3(1.5f, 6.1f, .3f); var size = new Vector3(2.5f, 4.2f, 2.5f);
        kit.Box(m.Rack, top, size, .1f, turn); Windows(kit, top, size, turn);
        kit.Box(m.Trim, top + turn * Vector3.up * 2.15f, new Vector3(2.7f, .16f, 2.7f), .04f, turn);
        for (int i = 0; i < 4; i++)
        {
            float x = -.8f + i * .5f; var a = new Vector3(x, 3f, -.6f); var b = top + turn * new Vector3(x, -2.1f, -.8f);
            kit.Tube(m.Cable, .08f, a, a + new Vector3(-.3f, -.4f, -.9f), b + new Vector3(-.5f, -.9f, -.5f), b);
        }
        Animate(parent, new List<Transform>(), Shards(kit, parent, m.Rack, m.Cyan, 7, new Vector3(-.4f, 4.6f, -.4f), new Vector3(1.6f, 1.2f, 1.2f)));
    }

    private static void CableKnot(ServerCoreKit kit, Transform parent)
    {
        var m = kit.M; var points = new List<Vector3>(); const int steps = 96; var centre = new Vector3(0, 2.5f, 0);
        for (int strand = 0; strand < 2; strand++)
        {
            points.Clear(); var turn = Quaternion.Euler(strand * 55, strand * 70, strand * 20); float size = strand == 0 ? .82f : .66f;
            for (int i = 0; i <= steps; i++) // trefoil
            {
                float t = i * Mathf.PI * 2 / steps;
                points.Add(centre + turn * new Vector3(Mathf.Sin(t) + 2 * Mathf.Sin(2 * t), Mathf.Cos(t) - 2 * Mathf.Cos(2 * t), -Mathf.Sin(3 * t) * 1.2f) * size);
            }
            kit.Batch(strand == 0 ? m.Blade : m.Trim).Tube(points, strand == 0 ? .3f : .22f, 8);
            for (int i = 0; i < steps; i += 6) // light travelling along the strand
                kit.Box(i % 18 == 0 ? m.Cyan : m.Rack, points[i], new Vector3(.68f, .14f, .68f) * (strand == 0 ? 1f : .76f), .03f, Quaternion.FromToRotation(Vector3.up, points[i + 1] - points[i]));
        }
        var heart = kit.Part("Coração do nó", parent, m.CoreInner, g => ServerCoreKit.Crystal(g, .35f, .75f, 0, .4f, 1.7f), centre + Vector3.down * .6f, Quaternion.identity).transform;
        for (int i = 0; i < 7; i++)
        {
            float a = i * 51f; Vector3 out1 = Quaternion.Euler(0, a, 0) * Vector3.forward;
            kit.Tube(m.Cable, kit.Range(.1f, .18f), centre + out1 * 1.1f, centre + out1 * 2.4f + Vector3.down * .4f, out1 * 2.8f + Vector3.down * .5f, out1 * 3f + Vector3.down * 5f);
        }
        Animate(parent, new List<Transform> { heart }, Shards(kit, parent, m.Trim, m.Cyan, 5, centre, new Vector3(2.4f, 1.8f, 2f)));
    }

    private static void Breach(ServerCoreKit kit, Transform parent)
    {
        var m = kit.M; float x = -.5f;
        for (int i = 0; i < 13; i++) // the tear itself
        {
            float y = -.2f + i * .52f, w = Mathf.Lerp(.35f, 1.15f, Mathf.Sin(i / 12f * Mathf.PI));
            x += (i % 4 < 2 ? .28f : -.26f) + kit.Range(-.06f, .06f);
            kit.Box(m.Magenta, new Vector3(x, y, 0), new Vector3(w, .56f, .22f), .03f, Quaternion.Euler(0, 0, i % 4 < 2 ? -24 : 22));
            kit.Box(m.MagentaDark, new Vector3(x, y, .22f), new Vector3(w + .7f, .62f, .24f), .04f, Quaternion.Euler(0, 0, i % 4 < 2 ? -24 : 22));
        }
        for (int i = 0; i < 80; i++) // reality breaking into pixels around it
        {
            float a = kit.Range(0, Mathf.PI * 2), r = Mathf.Pow(kit.Range(0, 1), .7f), size = Mathf.Lerp(.75f, .18f, r) * kit.Range(.7f, 1.2f);
            var p = new Vector3(Mathf.Cos(a) * (1f + r * 2f), 2.9f + Mathf.Sin(a) * (1.4f + r * 2.4f), kit.Range(-.5f, .9f));
            if (p.y < .1f) p.y = kit.Range(.1f, .5f);
            p = new Vector3(Mathf.Round(p.x * 4) * .25f, Mathf.Round(p.y * 4) * .25f, Mathf.Round(p.z * 4) * .25f);
            kit.Box(kit.Chance(.24f) ? m.Magenta : kit.Chance(.35f) ? m.Rack : m.MagentaDark, p, Vector3.one * size, .02f);
        }
        Animate(parent, new List<Transform>(), Shards(kit, parent, m.MagentaDark, m.Magenta, 9, new Vector3(0, 3.4f, -.6f), new Vector3(2.6f, 2.2f, .6f)));
    }

    private static void Cascade(ServerCoreKit kit, Transform parent)
    {
        var m = kit.M;
        // A tipped rack pouring its blocks over the edge.
        kit.RackBody(new Vector3(-1.1f, 3.6f, .5f), new Vector3(2.4f, 3.6f, 1.6f), Quaternion.Euler(0, 0, -58), .05f);
        kit.Box(m.Rack, new Vector3(-1.6f, 1f, .6f), new Vector3(1.6f, 2.6f, 1.6f), .1f); kit.Box(m.Trim, new Vector3(-1.6f, 2.35f, .6f), new Vector3(1.9f, .14f, 1.9f), .04f);
        for (int i = 0; i < 62; i++)
        {
            float t = i / 61f, size = kit.Range(.3f, .78f) * Mathf.Lerp(.8f, 1.15f, t);
            var p = new Vector3(.6f + t * 2.1f, 3.5f + t * .8f - t * t * 10f, -.5f - t * 1.2f) + new Vector3(kit.Range(-.6f, .6f), kit.Range(-.4f, .4f), kit.Range(-.7f, .7f));
            var turn = Quaternion.Euler(kit.Range(-40, 40), kit.Range(0, 90), kit.Range(-40, 40));
            kit.Box(i % 5 == 0 ? m.Core : i % 3 == 0 ? m.FloorC : m.Blade, p, Vector3.one * size, .05f, turn);
            if (i % 2 == 0) kit.Box(m.Cyan, p + turn * Vector3.up * size * .5f, new Vector3(size * .6f, .05f, .1f), .01f, turn);
        }
        for (int i = 0; i < 12; i++)
        {
            float s = kit.Range(.3f, .7f);
            kit.Box(i % 4 == 0 ? m.Core : m.Blade, new Vector3(kit.Range(-1.8f, 2f), s * .4f - .1f, kit.Range(-2f, -.3f)), Vector3.one * s, .05f, Quaternion.Euler(kit.Range(-20, 20), kit.Range(0, 90), kit.Range(-20, 20)));
        }
        Animate(parent, new List<Transform>(), Shards(kit, parent, m.Core, m.Cyan, 8, new Vector3(1.6f, 3.6f, -.6f), new Vector3(1.3f, 1.1f, .9f)));
    }

    private static void Monolith(ServerCoreKit kit, Transform parent)
    {
        var m = kit.M; float y = 0f;
        for (int i = 0; i < 7; i++) // memory slabs that no longer touch each other
        {
            float h = kit.Range(.55f, 1.05f), w = 2.9f - i * .2f; var turn = Quaternion.Euler(kit.Range(-4, 4), i * 9f + kit.Range(-6, 6), kit.Range(-4, 4));
            var p = new Vector3(kit.Range(-.25f, .25f) * i * .5f, y + h * .5f, 0);
            kit.Box(i % 2 == 0 ? m.Blade : m.Rack, p, new Vector3(w, h, w * .62f), .08f, turn);
            kit.Box(i == 4 ? m.Magenta : m.Cyan, p + turn * new Vector3(0, 0, -w * .31f), new Vector3(w * .72f, .1f, .06f), .01f, turn);
            kit.Box(m.CoreInner, p + Vector3.up * (h * .5f + .1f), new Vector3(w * .3f, .16f, w * .18f), .02f, turn);
            y += h + .22f;
        }
        var tilt = new GameObject("Eixo do anel").transform; tilt.SetParent(parent, false); tilt.localPosition = new Vector3(0, 2.8f, 0); tilt.localRotation = Quaternion.Euler(14, 0, -10);
        var ring = kit.Part("Anel", tilt, m.Trim, g => BrokenRing(g, 2.4f, .12f, .2f), Vector3.zero, Quaternion.identity).transform;
        Animate(parent, new List<Transform> { ring }, Shards(kit, parent, m.Blade, m.Cyan, 6, new Vector3(0, 4f, 0), new Vector3(2.4f, 1.8f, 1.4f)));
    }

    private static void Gateway(ServerCoreKit kit, Transform parent)
    {
        // The door the run came through: two broken rings standing over the edge.
        var m = kit.M; var rings = new List<Transform>();
        for (int r = 0; r < 2; r++)
        {
            float radius = r == 0 ? 2.9f : 2.35f; int index = r;
            var axis = new GameObject("Eixo do anel " + r).transform; axis.SetParent(parent, false); axis.localPosition = new Vector3(0, 2.9f, 0); axis.localRotation = Quaternion.Euler(80, 0, 0);
            rings.Add(kit.Part("Anel " + r, axis, r == 0 ? m.Trim : m.Cyan, g => BrokenRing(g, radius, index == 0 ? .6f : .16f, index == 0 ? .42f : .12f), Vector3.zero, Quaternion.identity).transform);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            kit.Box(m.Rack, new Vector3(side * 2.5f, .7f, 0), new Vector3(1.1f, 2f, 1.5f), .1f, Quaternion.Euler(0, 0, side * 14));
            kit.Box(m.Cyan, new Vector3(side * 2.4f, .8f, -.78f), new Vector3(.14f, 1.2f, .06f), .01f, Quaternion.Euler(0, 0, side * 14));
        }
        for (int i = 0; i < 26; i++) // what is left of the picture on the other side
        {
            float a = kit.Range(0, Mathf.PI * 2), d = Mathf.Sqrt(kit.Range(0, 1)) * 2f, s = kit.Range(.16f, .5f);
            kit.Box(kit.Chance(.3f) ? m.CoreInner : m.Core, new Vector3(Mathf.Cos(a) * d, 2.9f + Mathf.Sin(a) * d, kit.Range(-.1f, .3f)), new Vector3(s, s, .06f), .015f);
        }
        Animate(parent, rings, Shards(kit, parent, m.Core, m.Cyan, 6, new Vector3(0, 3f, -.8f), new Vector3(2.4f, 2f, .5f)));
    }

    private static void DataFall(ServerCoreKit kit, Transform parent)
    {
        // Calm: thin threads of light falling into the void from a quiet ledge.
        var m = kit.M;
        kit.Box(m.Slab, new Vector3(0, 3.6f, .9f), new Vector3(6f, .7f, 1.6f), .12f); kit.Box(m.Trim, new Vector3(0, 3.98f, .15f), new Vector3(6f, .1f, .16f), .03f);
        for (int side = -1; side <= 1; side += 2) kit.Box(m.Rack, new Vector3(side * 2.7f, -1f, 1f), new Vector3(.8f, 9f, 1f), .1f);
        for (int i = 0; i < 46; i++)
        {
            float x = -2.9f + i * .129f, top = 3.7f - kit.Range(0, .5f), length = kit.Range(3.5f, 9f);
            kit.Box(i % 7 == 0 ? m.CoreInner : i % 3 == 0 ? m.Cyan : m.CyanDim, new Vector3(x, top - length * .5f, kit.Range(-.05f, .2f)), new Vector3(kit.Range(.03f, .08f), length, .04f), .01f);
        }
        Animate(parent, new List<Transform>(), Shards(kit, parent, m.Cyan, m.Core, 8, new Vector3(0, .6f, -.7f), new Vector3(2.6f, 1.6f, .5f)));
    }

    private static void ShopFront(ServerCoreKit kit, Transform parent)
    {
        var m = kit.M;
        for (int i = -1; i <= 1; i++) kit.RackBody(new Vector3(i * 1.75f, 1.7f + (i == 0 ? .3f : 0), .4f + Mathf.Abs(i) * -.25f), new Vector3(1.65f, i == 0 ? 4f : 3.4f, 1.2f), Quaternion.Euler(0, i * -14, 0), .3f);
        kit.Box(m.Rack, new Vector3(0, 4.3f, -.4f), new Vector3(3.6f, .9f, .3f), .06f, Quaternion.Euler(0, 0, -3));
        for (int i = 0; i < 9; i++) // a sign nobody can read any more
            if (i != 4) kit.Box(i % 3 == 1 ? m.Cyan : m.Magenta, new Vector3(-1.45f + i * .36f, 4.3f + kit.Range(-.12f, .12f), -.6f), new Vector3(.22f, kit.Range(.2f, .5f), .06f), .01f, Quaternion.Euler(0, 0, -3));
        for (int i = 0; i < 5; i++)
        {
            var a = new Vector3(-2.2f + i * 1.1f, 3.9f, -.8f); float drop = kit.Range(.7f, 1.5f);
            kit.Tube(m.Cable, .03f, a, a + Vector3.down * drop * .3f, a + Vector3.down * drop * .6f, a + Vector3.down * drop);
            kit.Box(i % 2 == 0 ? m.CoreInner : m.Magenta, a + Vector3.down * (drop + .16f), new Vector3(.26f, .34f, .26f), .05f);
        }
        Animate(parent, new List<Transform>(), Shards(kit, parent, m.MagentaDark, m.Magenta, 5, new Vector3(0, 5.2f, 0), new Vector3(2f, .6f, .6f)));
    }
}
